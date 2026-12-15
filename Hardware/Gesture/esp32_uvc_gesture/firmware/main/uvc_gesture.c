/*
 * 板端手势识别（完全不连电脑）
 *
 *   摄像头(CAM12-720P-V2, USB UVC/MJPEG)
 *      -> ESP32-S3 USB Host (usb_host_uvc)
 *      -> esp_new_jpeg 软解成 RGB565
 *      -> 肤色分割(4x4 合并成一格) + 最大连通域
 *      -> 形态特征(填充率/凸度/指尖峰数)
 *      -> 五指张开 / 握拳 / 无手
 *      -> WS2812 灯 + 串口日志
 *
 * 说明：S3 没有硬件 JPEG 解码器，这里用软件解码；几 MB 的 MediaPipe 模型塞不进，
 * 所以用几何特征做二分类（张开 vs 握拳），不需要神经网络。
 *
 * 编译：idf.py set-target esp32s3 && idf.py build
 * 烧录：idf.py -p COMx flash monitor
 */

#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <stdbool.h>
#include <inttypes.h>
#include <math.h>
#include <assert.h>

#ifndef M_PI
#define M_PI 3.14159265358979323846f
#endif

#include "freertos/FreeRTOS.h"
#include "freertos/task.h"
#include "freertos/queue.h"
#include "esp_heap_caps.h"
#include "esp_timer.h"
#include "esp_intr_alloc.h"
#include "driver/rmt_tx.h"
#include "driver/rmt_encoder.h"
#include "usb/usb_host.h"
#include "usb/uvc_host.h"
#include "esp_jpeg_dec.h"

/* ======================= 可调参数 ======================= */

/* RGB 灯引脚：DevKitC-1 v1.1 是 38，v1.0 是 48。两个都驱动，哪个接对了哪个亮。 */
#define RGB_LED_GPIO      38
#define RGB_LED_GPIO_ALT  48

#define CELL              4        /* 4x4 像素合并成一个判定格 */
#define MAX_W             640
#define MAX_H             480
#define MASK_MAX_W        (MAX_W / CELL)
#define MASK_MAX_H        (MAX_H / CELL)
#define JPEG_MAX_BYTES    (256 * 1024)

/* 肤色阈值（YCbCr，整数近似）。背景发黄/发白时先调 Cr/Cb 上下限。 */
#define SKIN_Y_MIN        45
#define SKIN_Y_MAX        240
#define SKIN_CB_MIN       76
#define SKIN_CB_MAX       132
#define SKIN_CR_MIN       132
#define SKIN_CR_MAX       178
#define SKIN_CRCB_MIN     8        /* Cr-Cb 太小说明偏灰/偏白，不像皮肤 */

/* 形态阈值（都是相对值，和手离摄像头远近无关）
   判据说明：张开时五指之间有空隙 → fill / solidity 都低；
   握拳时手形既"满"又"圆" → 两个值都接近 1。中间留一条 UNKNOWN 带。 */
#define AREA_MIN_CELLS    120      /* 小于这个当没有手 */
#define AREA_MAX_CELLS    12000
#define FILL_OPEN_LT      0.60f    /* 张开：外接框里大量空隙（指缝） */
#define SOLID_OPEN_LT     0.85f    /* 张开：径向多边形远大于真实面积（细手指） */
#define RATIO_OPEN_GT     1.28f    /* 张开：最远半径 / 平均半径（手指让这个比值变大） */
#define FILL_FIST_GT      0.65f    /* 握拳：外接框基本被填满 */
#define SOLID_FIST_GT     0.90f    /* 握拳：几乎等于凸多边形 */
#define SECTORS           36       /* 径向剖面分多少个角度 */
#define CONFIRM_FRAMES    5        /* 连续几帧一致才确认（防抖） */
#define DUMP_MASK         0        /* 改成 1 会往串口打印 ASCII 手形图，用来调阈值 */

/* ======================= 手势类型 ======================= */

typedef enum {
    G_NONE = 0,
    G_OPEN,
    G_FIST,
    G_UNKNOWN,
} gesture_t;

static const char *gesture_name(gesture_t g)
{
    switch (g) {
    case G_OPEN:    return "OPEN";
    case G_FIST:    return "FIST";
    case G_UNKNOWN: return "UNKNOWN";
    default:        return "NONE";
    }
}

typedef struct {
    int   area;        /* 最大连通域格子数 */
    int   bw, bh;      /* 外接框宽高（格） */
    int   cx, cy;      /* 重心（格） */
    float fill;        /* area / (bw*bh) */
    float solidity;    /* area / 径向凸包面积 */
    int   peaks;       /* 指尖峰数 */
    float max_r;       /* 最远半径（格） */
    float ratio;       /* 最远半径 / 平均半径 */
} feat_t;

/* ======================= 全局缓冲（PSRAM） ======================= */

static uint8_t  *s_jpeg_new;      /* frame_cb 写这里 */
static uint8_t  *s_jpeg_work;     /* 解码任务从这里解 */
static volatile size_t s_jpeg_len;
static volatile bool   s_jpeg_ready;

static uint16_t *s_rgb;           /* JPEG 解码输出 RGB565 */
static size_t    s_rgb_cap;

static uint8_t  *s_mask;          /* 1 = 肤色 */
static uint8_t  *s_blob;          /* 连通域标号 */
static int32_t  *s_stack;         /* BFS 栈 */

static volatile bool s_streaming;
static volatile bool s_disconnected;
static portMUX_TYPE  s_lock = portMUX_INITIALIZER_UNLOCKED;

static uint32_t s_frames_ok, s_frames_bad;

/* ======================= WS2812（RMT） ======================= */

static rmt_channel_handle_t s_led_ch[2];
static rmt_encoder_handle_t s_led_enc;

static void led_init(void)
{
    rmt_tx_channel_config_t tx = {
        .clk_src           = RMT_CLK_SRC_DEFAULT,
        .resolution_hz     = 10 * 1000 * 1000,   /* 1 tick = 100ns */
        .mem_block_symbols = 64,
        .trans_queue_depth = 8,
        .gpio_num          = (gpio_num_t)RGB_LED_GPIO,
    };
    if (rmt_new_tx_channel(&tx, &s_led_ch[0]) == ESP_OK) {
        rmt_enable(s_led_ch[0]);
    } else {
        s_led_ch[0] = NULL;
    }
    tx.gpio_num = (gpio_num_t)RGB_LED_GPIO_ALT;
    if (rmt_new_tx_channel(&tx, &s_led_ch[1]) == ESP_OK) {
        rmt_enable(s_led_ch[1]);
    } else {
        s_led_ch[1] = NULL;
    }
    rmt_copy_encoder_config_t ccfg;
    ESP_ERROR_CHECK(rmt_new_copy_encoder(&ccfg, &s_led_enc));
}

static void led_send_one(rmt_channel_handle_t ch, uint8_t r, uint8_t g, uint8_t b)
{
    if (!ch) return;
    rmt_symbol_word_t sym[25];
    uint8_t grb[3] = { g, r, b };          /* WS2812 是 GRB 顺序 */
    for (int i = 0; i < 24; i++) {
        int bit = (grb[i / 8] >> (7 - (i % 8))) & 1;
        sym[i].level0    = 1;
        sym[i].duration0 = bit ? 9 : 3;    /* 0.9us / 0.3us */
        sym[i].level1    = 0;
        sym[i].duration1 = bit ? 3 : 9;
    }
    sym[24].level0    = 0;
    sym[24].duration0 = 600;               /* 60us 复位 */
    sym[24].level1    = 0;
    sym[24].duration1 = 0;

    rmt_transmit_config_t tc = { .loop_count = 0 };
    if (rmt_transmit(ch, s_led_enc, sym, sizeof(sym), &tc) == ESP_OK) {
        rmt_tx_wait_all_done(ch, 50);
    }
}

static void led_set(uint8_t r, uint8_t g, uint8_t b)
{
    led_send_one(s_led_ch[0], r, g, b);
    led_send_one(s_led_ch[1], r, g, b);
}

/* ======================= 摄像头回调 ======================= */

static bool on_frame(const uvc_host_frame_t *f, void *ctx)
{
    if (f->data_len < 4 || f->data_len > JPEG_MAX_BYTES) return true;
    if (f->data[0] != 0xFF || f->data[1] != 0xD8) return true;   /* 必须是 JPEG */
    if (s_jpeg_ready) return true;                                /* 上一帧还没解完，丢弃 */
    memcpy(s_jpeg_new, f->data, f->data_len);
    s_jpeg_len   = f->data_len;
    s_jpeg_ready = true;
    return true;
}

static void on_stream(const uvc_host_stream_event_data_t *e, void *ctx)
{
    if (e->type == UVC_HOST_DEVICE_DISCONNECTED) {
        portENTER_CRITICAL(&s_lock);
        s_disconnected = true;
        s_streaming = false;
        portEXIT_CRITICAL(&s_lock);
        printf("[usb] 摄像头断开\n");
    } else if (e->type == UVC_HOST_TRANSFER_ERROR) {
        printf("[usb] 传输错误 %d\n", e->transfer_error.error);
    } else if (e->type == UVC_HOST_FRAME_BUFFER_OVERFLOW) {
        printf("[usb] 单帧超过缓冲（%d 字节上限）\n", JPEG_MAX_BYTES);
    }
}

typedef struct {
    uint8_t addr;
    uvc_host_frame_info_t mode;
} camera_info_t;

static QueueHandle_t s_connections;

static void on_driver(const uvc_host_driver_event_data_t *e, void *ctx)
{
    if (e->type != UVC_HOST_DRIVER_EVENT_DEVICE_CONNECTED) return;
    if (e->device_connected.uvc_stream_index != 0) return;

    size_t n = e->device_connected.frame_info_num;
    if (!n) return;
    uvc_host_frame_info_t *list = calloc(n, sizeof(*list));
    if (!list) { printf("[usb] 没内存读模式列表\n"); return; }

    esp_err_t err = uvc_host_get_frame_list(e->device_connected.dev_addr, 0,
                                            (uvc_host_frame_info_t (*)[])list, &n);
    int best = -1;
    if (err == ESP_OK) {
        for (size_t i = 0; i < n; i++) {
            printf("[usb] 模式 format=%d %ux%u interval=%" PRIu32 "\n",
                   list[i].format, list[i].h_res, list[i].v_res, list[i].default_interval);
            if (list[i].format != UVC_VS_FORMAT_MJPEG) continue;
            if (best < 0 || list[i].h_res * list[i].v_res < list[best].h_res * list[best].v_res) {
                best = (int)i;
            }
        }
    }
    if (best >= 0) {
        camera_info_t info = { .addr = e->device_connected.dev_addr, .mode = list[best] };
        if (xQueueSend(s_connections, &info, 0) != pdPASS) printf("[usb] 连接队列满\n");
    } else {
        printf("[usb] 这个摄像头没有 MJPEG 模式\n");
    }
    free(list);
}

static void usb_events_task(void *arg)
{
    while (true) {
        uint32_t flags = 0;
        ESP_ERROR_CHECK(usb_host_lib_handle_events(portMAX_DELAY, &flags));
        if (flags & USB_HOST_LIB_EVENT_FLAGS_NO_CLIENTS) usb_host_device_free_all();
    }
}

/* ======================= 图像分析 ======================= */

static bool decode_jpeg(jpeg_dec_handle_t dec, const uint8_t *jpg, size_t len, int *w, int *h)
{
    jpeg_dec_io_t io = { 0 };
    jpeg_dec_header_info_t info = { 0 };

    io.inbuf     = (uint8_t *)jpg;
    io.inbuf_len = (int)len;

    if (jpeg_dec_parse_header(dec, &io, &info) != JPEG_ERR_OK) return false;
    int out_len = 0;
    if (jpeg_dec_get_outbuf_len(dec, &out_len) != JPEG_ERR_OK) return false;
    if ((size_t)out_len > s_rgb_cap) return false;

    io.outbuf   = (uint8_t *)s_rgb;
    io.out_size = (int)s_rgb_cap;
    if (jpeg_dec_process(dec, &io) != JPEG_ERR_OK) return false;

    *w = info.width;
    *h = info.height;
    return (*w > 0 && *h > 0 && *w <= MAX_W && *h <= MAX_H);
}

/* 把 RGB565 缩小成肤色掩码 */
static void build_mask(int w, int h, int mw, int mh)
{
    const int n = CELL * CELL;
    for (int my = 0; my < mh; my++) {
        for (int mx = 0; mx < mw; mx++) {
            int r = 0, g = 0, b = 0;
            for (int y = 0; y < CELL; y++) {
                const uint16_t *row = s_rgb + (size_t)(my * CELL + y) * w + mx * CELL;
                for (int x = 0; x < CELL; x++) {
                    uint16_t p = row[x];
                    r += (p >> 11) & 0x1F;
                    g += (p >> 5) & 0x3F;
                    b += p & 0x1F;
                }
            }
            int R = (r * 255) / (n * 31);
            int G = (g * 255) / (n * 63);
            int B = (b * 255) / (n * 31);

            int Y  = (77 * R + 150 * G + 29 * B) >> 8;
            int Cb = ((-43 * R - 85 * G + 128 * B) >> 8) + 128;
            int Cr = ((128 * R - 107 * G - 21 * B) >> 8) + 128;

            uint8_t skin = 0;
            if (Y >= SKIN_Y_MIN && Y <= SKIN_Y_MAX &&
                Cb >= SKIN_CB_MIN && Cb <= SKIN_CB_MAX &&
                Cr >= SKIN_CR_MIN && Cr <= SKIN_CR_MAX &&
                (Cr - Cb) >= SKIN_CRCB_MIN) {
                skin = 1;
            }
            s_mask[my * mw + mx] = skin;
        }
    }
}

/* 找最大连通域（4 邻域），返回标号；顺手给出面积/外接框/重心 */
static int largest_blob(int mw, int mh, int *out_area, int *out_bw, int *out_bh, int *out_cx, int *out_cy)
{
    memset(s_blob, 0, (size_t)mw * mh);
    int id = 0, best_id = 0, best_area = 0;
    int best_x0 = 0, best_y0 = 0, best_x1 = 0, best_y1 = 0;
    long best_sx = 0, best_sy = 0;

    for (int i = 0; i < mw * mh; i++) {
        if (!s_mask[i] || s_blob[i]) continue;
        id++;
        int sp = 0;
        s_stack[sp++] = i;
        s_blob[i] = (uint8_t)id;
        int area = 0, x0 = mw, y0 = mh, x1 = -1, y1 = -1;
        long sx = 0, sy = 0;

        while (sp) {
            int c = s_stack[--sp];
            int cy = c / mw, cx = c % mw;
            area++;
            sx += cx;
            sy += cy;
            if (cx < x0) x0 = cx;
            if (cx > x1) x1 = cx;
            if (cy < y0) y0 = cy;
            if (cy > y1) y1 = cy;

            const int nb[4][2] = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
            for (int k = 0; k < 4; k++) {
                int nx = cx + nb[k][0], ny = cy + nb[k][1];
                if (nx < 0 || ny < 0 || nx >= mw || ny >= mh) continue;
                int ni = ny * mw + nx;
                if (s_mask[ni] && !s_blob[ni]) {
                    s_blob[ni] = (uint8_t)id;
                    s_stack[sp++] = ni;
                }
            }
        }
        if (area > best_area) {
            best_area = area;
            best_id = id;
            best_x0 = x0; best_y0 = y0; best_x1 = x1; best_y1 = y1;
            best_sx = sx; best_sy = sy;
        }
    }

    if (best_area <= 0) return 0;
    *out_area = best_area;
    *out_bw = best_x1 - best_x0 + 1;
    *out_bh = best_y1 - best_y0 + 1;
    *out_cx = (int)(best_sx / best_area);
    *out_cy = (int)(best_sy / best_area);
    return best_id;
}

static gesture_t analyze(int w, int h, feat_t *ft)
{
    int mw = w / CELL, mh = h / CELL;
    if (mw > MASK_MAX_W) mw = MASK_MAX_W;
    if (mh > MASK_MAX_H) mh = MASK_MAX_H;

    memset(ft, 0, sizeof(*ft));
    build_mask(w, h, mw, mh);

    int area, bw, bh, cx, cy;
    int id = largest_blob(mw, mh, &area, &bw, &bh, &cx, &cy);
    if (!id || area < AREA_MIN_CELLS) return G_NONE;

    ft->area = area;
    ft->bw = bw;
    ft->bh = bh;
    ft->cx = cx;
    ft->cy = cy;
    ft->fill = (float)area / (float)(bw * bh);

    /* 径向剖面：每个角度扇区里最远的半径 */
    float maxr[SECTORS];
    for (int i = 0; i < SECTORS; i++) maxr[i] = 0;
    for (int i = 0; i < mw * mh; i++) {
        if (s_blob[i] != (uint8_t)id) continue;
        int x = i % mw, y = i / mw;
        float dx = (float)(x - cx), dy = (float)(y - cy);
        float r = sqrtf(dx * dx + dy * dy);
        float a = atan2f(dy, dx);                     /* -pi..pi */
        int s = (int)((a + (float)M_PI) / (2.0f * (float)M_PI) * SECTORS);
        if (s < 0) s = 0;
        if (s >= SECTORS) s = SECTORS - 1;
        if (r > maxr[s]) maxr[s] = r;
    }

    float mean_r = 0, max_r = 0;
    for (int i = 0; i < SECTORS; i++) {
        mean_r += maxr[i];
        if (maxr[i] > max_r) max_r = maxr[i];
    }
    mean_r /= SECTORS;
    ft->max_r = max_r;
    ft->ratio = (mean_r > 0.5f) ? (max_r / mean_r) : 0.0f;

    /* 数“突出的窄弧段”，而不是数局部极值。
       形状圆润（握拳）时径向剖面只有缓坡，不会超过 1.30 倍均值；
       有手指时每根手指是一段明显高于均值的弧，段数≈伸出的手指数。
       这样圆角方块的对角凸起不会伪造出 4 个“峰”。 */
    const float arc_thr = mean_r * 1.30f;
    const float arc_min = max_r * 0.45f;
    int arcs = 0;
    bool prev_over = false;
    for (int i = 0; i < SECTORS; i++) {
        bool over = (maxr[i] > arc_thr) && (maxr[i] > arc_min);
        if (over && !prev_over) arcs++;
        prev_over = over;
    }
    /* 首尾都算同一个弧（环绕相接） */
    if (prev_over && maxr[0] > arc_thr && maxr[0] > arc_min && arcs > 0) arcs--;
    ft->peaks = arcs;

    /* 凸包面积（径向多边形）→ 凸度 */
    const float dtheta = 2.0f * (float)M_PI / SECTORS;
    float poly = 0;
    for (int i = 0; i < SECTORS; i++) {
        poly += maxr[i] * maxr[(i + 1) % SECTORS] * sinf(dtheta);
    }
    poly *= 0.5f;
    ft->solidity = (poly > 1.0f) ? ((float)area / poly) : 0.0f;
    if (ft->solidity > 1.5f) ft->solidity = 1.5f;

    if (area > AREA_MAX_CELLS) return G_UNKNOWN;

    /* 张开：既有指缝（fill 低）又有细长凸起（solidity 低） */
    if (ft->fill < FILL_OPEN_LT && (ft->ratio > RATIO_OPEN_GT || ft->solidity < SOLID_OPEN_LT)) return G_OPEN;
    /* 握拳：既满又圆 */
    if (ft->fill > FILL_FIST_GT && ft->solidity > SOLID_FIST_GT) return G_FIST;
    return G_UNKNOWN;
}

#if DUMP_MASK
static void dump_mask(int w, int h)
{
    int mw = w / CELL, mh = h / CELL;
    if (mw > MASK_MAX_W) mw = MASK_MAX_W;
    if (mh > MASK_MAX_H) mh = MASK_MAX_H;
    printf("+");
    for (int x = 0; x < mw; x++) printf("-");
    printf("+\n");
    for (int y = 0; y < mh; y++) {
        printf("|");
        for (int x = 0; x < mw; x++) printf("%c", s_mask[y * mw + x] ? '#' : ' ');
        printf("|\n");
    }
    printf("+");
    for (int x = 0; x < mw; x++) printf("-");
    printf("+\n");
}
#endif

/* ======================= 识别任务 ======================= */

static void gesture_task(void *arg)
{
    jpeg_dec_config_t cfg = DEFAULT_JPEG_DEC_CONFIG();
    cfg.output_type = JPEG_PIXEL_FORMAT_RGB565_LE;

    jpeg_dec_handle_t dec = NULL;
    jpeg_error_t jerr = jpeg_dec_open(&cfg, &dec);
    if (jerr != JPEG_ERR_OK) {
        printf("[err] JPEG 解码器初始化失败 %d\n", (int)jerr);
        vTaskDelete(NULL);
        return;
    }
    printf("[ok] JPEG 解码器就绪（RGB565）\n");

    gesture_t confirmed = G_NONE;
    gesture_t pending   = G_NONE;
    int streak = 0;
    uint32_t frames = 0;
    int64_t last_stat = esp_timer_get_time();

    while (true) {
        if (!s_jpeg_ready) {
            vTaskDelay(pdMS_TO_TICKS(5));
            continue;
        }

        size_t len = s_jpeg_len;
        memcpy(s_jpeg_work, s_jpeg_new, len);
        s_jpeg_ready = false;

        int64_t t0 = esp_timer_get_time();
        int w = 0, h = 0;
        if (!decode_jpeg(dec, s_jpeg_work, len, &w, &h)) {
            s_frames_bad++;
            if (s_frames_bad % 20 == 1) printf("[warn] JPEG 解码失败（累计 %" PRIu32 "）\n", s_frames_bad);
            continue;
        }
        int64_t t1 = esp_timer_get_time();

        feat_t ft;
        gesture_t g = analyze(w, h, &ft);
        frames++;
        s_frames_ok++;

        /* 5 帧防抖 */
        if (g == pending) {
            if (streak < CONFIRM_FRAMES) streak++;
        } else {
            pending = g;
            streak = 1;
        }
        if (streak >= CONFIRM_FRAMES && pending != confirmed) {
            confirmed = pending;
            printf("GESTURE %s\n", gesture_name(confirmed));
            /* 状态切换时亮一下再转常亮，视频里更明显 */
            switch (confirmed) {
            case G_OPEN:  led_set(200, 255, 0); vTaskDelay(pdMS_TO_TICKS(120)); led_set(0, 60, 0);   break;
            case G_FIST:  led_set(255, 0, 0);   vTaskDelay(pdMS_TO_TICKS(120)); led_set(60, 0, 0);   break;
            default:      led_set(0, 0, 40);                                                        break;
            }
        }

        /* 每 1 秒打一行诊断，方便调阈值 */
        int64_t now = esp_timer_get_time();
        if (now - last_stat > 1000000) {
            double fps = frames * 1e6 / (double)(now - last_stat);
            printf("[stat] %.1f fps  解码 %.0f ms  area=%d bbox=%dx%d fill=%.2f solid=%.2f ratio=%.2f peaks=%d -> %s\n",
                   fps, (t1 - t0) / 1000.0,
                   ft.area, ft.bw, ft.bh, ft.fill, ft.solidity, ft.ratio, ft.peaks,
                   gesture_name(confirmed));
            frames = 0;
            last_stat = now;
#if DUMP_MASK
            dump_mask(w, h);
#endif
        }
    }
}

/* ======================= 入口 ======================= */

void app_main(void)
{
    setvbuf(stdout, NULL, _IOLBF, 0);
    printf("\n=== ESP32-S3 板端手势识别 ===\n");
    printf("摄像头: USB UVC(MJPEG) -> 软解 -> 肤色+形态判定 -> RGB 灯(GPIO%d/%d)\n",
           RGB_LED_GPIO, RGB_LED_GPIO_ALT);

    /* 1. 内存（全部放 PSRAM） */
    s_jpeg_new  = heap_caps_malloc(JPEG_MAX_BYTES, MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    s_jpeg_work = heap_caps_malloc(JPEG_MAX_BYTES, MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    s_rgb_cap   = (size_t)MAX_W * MAX_H * 2;
    s_rgb       = heap_caps_malloc(s_rgb_cap, MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    size_t mask_len = (size_t)MASK_MAX_W * MASK_MAX_H;
    s_mask  = heap_caps_malloc(mask_len, MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    s_blob  = heap_caps_malloc(mask_len, MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    s_stack = heap_caps_malloc(mask_len * sizeof(int32_t), MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
    if (!s_jpeg_new || !s_jpeg_work || !s_rgb || !s_mask || !s_blob || !s_stack) {
        printf("[err] PSRAM 分配失败，检查 sdkconfig 里 CONFIG_SPIRAM=y\n");
        return;
    }
    printf("[ok] PSRAM 就绪：JPEG 2x%u KB, RGB %u KB, 掩码 %dx%d\n",
           (unsigned)(JPEG_MAX_BYTES / 1024), (unsigned)(s_rgb_cap / 1024),
           MASK_MAX_W, MASK_MAX_H);

    /* 2. RGB 灯 */
    led_init();
    led_set(30, 30, 30);
    vTaskDelay(pdMS_TO_TICKS(150));
    led_set(0, 0, 0);

    /* 3. 摄像头 */
    s_connections = xQueueCreate(2, sizeof(camera_info_t));
    assert(s_connections);

    usb_host_config_t host = { .skip_phy_setup = false, .intr_flags = ESP_INTR_FLAG_LOWMED };
    ESP_ERROR_CHECK(usb_host_install(&host));
    assert(xTaskCreate(usb_events_task, "usb_events", 4096, NULL, 15, NULL) == pdPASS);

    uvc_host_driver_config_t driver = {
        .driver_task_stack_size = 6144,
        .driver_task_priority   = 16,
        .xCoreID                = tskNO_AFFINITY,
        .create_background_task = true,
        .event_cb               = on_driver,
    };
    ESP_ERROR_CHECK(uvc_host_install(&driver));

    assert(xTaskCreate(gesture_task, "gesture", 8192, NULL, 5, NULL) == pdPASS);

    printf("[..] 等摄像头插入（把 USB 摄像头插到板子原生 USB 口）\n");

    while (true) {
        camera_info_t info;
        xQueueReceive(s_connections, &info, portMAX_DELAY);
        portENTER_CRITICAL(&s_lock);
        s_disconnected = false;
        portEXIT_CRITICAL(&s_lock);

        uvc_host_stream_config_t sc = {
            .event_cb = on_stream,
            .frame_cb = on_frame,
            .usb = {
                .dev_addr         = info.addr,
                .vid              = UVC_HOST_ANY_VID,
                .pid              = UVC_HOST_ANY_PID,
                .uvc_stream_index = 0,
            },
            .vs_format = {
                .h_res  = info.mode.h_res,
                .v_res  = info.mode.v_res,
                .fps    = info.mode.default_interval ? 10000000.0f / info.mode.default_interval : 15.0f,
                .format = UVC_VS_FORMAT_MJPEG,
            },
            .advanced = {
                .number_of_frame_buffers = 3,
                .frame_size              = JPEG_MAX_BYTES,
                .frame_heap_caps         = MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT,
                .number_of_urbs          = 4,
                .urb_size                = 10 * 1024,
            },
        };

        uvc_host_stream_hdl_t stream = NULL;
        esp_err_t err = uvc_host_stream_open(&sc, pdMS_TO_TICKS(5000), &stream);
        if (err != ESP_OK) {
            printf("[err] 打开摄像头失败: %s（重新插拔试试）\n", esp_err_to_name(err));
            continue;
        }
        err = uvc_host_stream_start(stream);
        if (err != ESP_OK) {
            printf("[err] 启动取流失败: %s\n", esp_err_to_name(err));
            uvc_host_stream_close(stream);
            continue;
        }
        portENTER_CRITICAL(&s_lock);
        if (!s_disconnected) s_streaming = true;
        portEXIT_CRITICAL(&s_lock);

        printf("[ok] 摄像头就绪 %ux%u MJPEG，开始识别\n", info.mode.h_res, info.mode.v_res);
        led_set(0, 20, 40);

        while (true) {
            portENTER_CRITICAL(&s_lock);
            bool gone = s_disconnected;
            portEXIT_CRITICAL(&s_lock);
            if (gone) break;
            vTaskDelay(pdMS_TO_TICKS(100));
        }
        uvc_host_stream_close(stream);
        led_set(0, 0, 30);
        printf("[..] 等摄像头重新插入\n");
    }
}
