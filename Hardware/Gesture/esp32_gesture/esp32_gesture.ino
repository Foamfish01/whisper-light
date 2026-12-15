/*
 * 任务C：摄像头手势识别 —— ESP32-S3 固件（Arduino 版）
 * ---------------------------------------------------------------
 * 分工（重要，报告里要讲清楚）：
 *   PC 端 : 摄像头采集 + MediaPipe 手部关键点模型推理  -> 21 个关键点坐标
 *   本固件 : 关键点 -> 几何特征 -> 手势判定 -> 生成并执行指令 -> 反馈
 * 也就是说：机器学习模型跑在 PC（MediaPipe 预训练模型），
 *           ESP32 负责“判定 + 指令”，全部是确定性几何运算，不需要训练、不占算力。
 *
 * 两种手势与两条指令（可自行改成你项目里真正要用的动作）：
 *   五指张开 OPEN_PALM -> CMD 1：进入“抓取/加速”模式（RGB 绿灯）
 *   握拳     FIST      -> CMD 2：进入“停止/释放”模式（RGB 红灯）
 *
 * 串口协议（与 pc_bridge/gesture_bridge.py 一致，详见 ../PROTOCOL.md）：
 *   PC -> ESP32 : $<seq>,<hand>,x0,y0,x1,y1,...,x20,y20*<XX>\n
 *                 seq=0..65535 递增；hand=1 有手 / 0 无手；
 *                 x,y 为 0..1000 的整数（以图像长边为 1000 的等比坐标）；
 *                 XX 为 '$' 与 '*' 之间所有字符的异或校验（2 位大写十六进制）。
 *   ESP32 -> PC : "ACK,OPEN" / "ACK,FIST"（指令已执行）
 *                 "#..." 开头的行是人看的日志，PC 端可直接显示
 *   本地调试    : 直接在串口监视器输入 o / c / s / ? （见 printHelp）
 *
 * 编译：Arduino IDE 选择 ESP32S3 Dev Module（esp32:esp32:esp32s3）
 *       板卡：ESP32-S3-DevKitC-1（v1.1 RGB 灯在 GPIO38；初版板为 GPIO48）
 *       用板上 UART 口（CP210x）连电脑时，USB CDC On Boot 保持 Disabled；
 *       若改用原生 USB 口，请把 USB CDC On Boot 设为 Enabled。
 */

#include <Arduino.h>

// ============================== 1. 配置 ==============================

// 板载 RGB 灯引脚：默认用开发板变体自带的引脚（S3 DevKitC-1 = 38/48，C5 = 27），
// 想手动指定就编译时加 -DRGB_LED_PIN=48，或在下面直接改。
#ifndef RGB_LED_PIN
#  if defined(RGB_BUILTIN)          // 变体头文件里有板载 RGB 灯的板子走这里
#    define RGB_LED_PIN RGB_BUILTIN // 形如 SOC_GPIO_PIN_COUNT+pin，rgbLedWrite 认得
#  else
#    define RGB_LED_PIN 38          // DevKitC-1 v1.1；初版板卡改成 48
#  endif
#endif
#define USE_RGB_LED      1       // 没有 RGB 灯时置 0
#define ENABLE_BUZZER    0       // 有源蜂鸣器接 BUZZER_PIN 时置 1
#define BUZZER_PIN       4
#define SERIAL_BAUD      115200

constexpr uint32_t LINK_TIMEOUT_MS = 2000;  // 多久没收到合法帧就判定“链路断开”
constexpr uint8_t  CONFIRM_FRAMES  = 5;     // 连续几帧同一结论才确认（约 0.4~0.5s）
constexpr uint16_t PALM_MIN_SIZE   = 40;    // 掌宽下限（0..1000），过滤“远处的小手”

// MediaPipe Hands 关键点编号（固定定义，不要改）
enum : uint8_t {
  LM_WRIST      = 0,
  LM_THUMB_MCP  = 2,
  LM_THUMB_TIP  = 4,
  LM_INDEX_PIP  = 6,
  LM_INDEX_TIP  = 8,
  LM_MIDDLE_MCP = 9,
  LM_MIDDLE_PIP = 10,
  LM_MIDDLE_TIP = 12,
  LM_RING_PIP   = 14,
  LM_RING_TIP   = 16,
  LM_PINKY_PIP  = 18,
  LM_PINKY_TIP  = 20,
  LM_COUNT      = 21
};

// ============================== 2. 数据结构 ==============================

struct Landmark {
  int16_t x;  // 0..1000，图像宽度归一化
  int16_t y;  // 0..1000，图像高度归一化
};

struct Frame {
  uint16_t seq;
  bool     hand;             // PC 侧是否检测到手
  Landmark lm[LM_COUNT];
};

enum Gesture : uint8_t {
  GESTURE_NONE    = 0,       // 画面里没有手
  GESTURE_OPEN    = 1,       // 五指张开
  GESTURE_FIST    = 2,       // 握拳
  GESTURE_UNKNOWN = 3        // 有手，但既不像张开也不像握拳（过渡态）
};

enum LinkState : uint8_t {
  LINK_IDLE = 0,             // 还没收到过任何帧
  LINK_LIVE = 1,             // 正在持续收帧
  LINK_LOST = 2              // 曾经通过，现在超时
};

struct HandMetrics {
  uint8_t  fingers4;         // 食指/中指/无名指/小指中“伸直”的根数（0..4）
  bool     thumb;            // 拇指是否伸直（仅记录，不参与判定）
  uint16_t palm;             // 掌宽 = 腕点(0) 到 中指根(9) 的距离
};

struct Runtime {
  LinkState link;
  uint32_t  lastFrameMs;
  uint32_t  frames;
  uint32_t  badFrames;
  uint16_t  lastSeq;
  Gesture   pending;         // 正在累计的候选结论
  uint8_t   pendingCount;    // 候选结论连续出现的帧数
  Gesture   active;          // 已经执行过的指令对应的手势
  uint8_t   lastFingers4;
  uint8_t   lastThumb;
  uint16_t  lastPalm;
};

static Runtime rt = {LINK_IDLE, 0, 0, 0, 0, GESTURE_NONE, 0, GESTURE_NONE, 0, 0, 0};

// 显式前置声明：不依赖 Arduino 自动生成原型，任何编译器/文件顺序都能过
static void printStatus();
static void printHelp();

// ============================== 3. 输出/执行 ==============================

static void ledSet(uint8_t r, uint8_t g, uint8_t b) {
#if USE_RGB_LED
  rgbLedWrite(RGB_LED_PIN, r, g, b);
#else
  (void)r; (void)g; (void)b;
#endif
}

static void beep(uint8_t times) {
#if ENABLE_BUZZER
  for (uint8_t i = 0; i < times; ++i) {
    tone(BUZZER_PIN, 2200, 70);
    delay(120);
  }
#else
  (void)times;
#endif
}

/* 指令执行：两种手势对应两条不同指令，并且有可见/可听的反馈。
 * 后面做游戏时，把这两个分支换成你的真实动作（控制角色、发网络包……）即可。 */
static void executeCommand(Gesture g) {
  if (g == GESTURE_OPEN) {
    Serial.println("ACK,OPEN");                                     // 给 PC 的回执
    Serial.println("#CMD 1: OPEN_PALM -> mode=ACCELERATE");
    ledSet(0, 24, 0);                                               // 绿灯
    beep(1);
  } else if (g == GESTURE_FIST) {
    Serial.println("ACK,FIST");
    Serial.println("#CMD 2: FIST -> mode=STOP");
    ledSet(24, 0, 0);                                               // 红灯
    beep(2);
  }
}

// ============================== 4. 手势判定 ==============================

static inline float distLm(const Landmark& a, const Landmark& b) {
  const float dx = (float)a.x - (float)b.x;
  const float dy = (float)a.y - (float)b.y;
  return sqrtf(dx * dx + dy * dy);
}

/* 单指“伸直”判据：
 *   指尖到腕点的距离 > 指根(掌指关节/PIP)到腕点的距离 * 1.08
 * 手指伸直时指尖必然比指根离腕点更远；弯曲时两者接近甚至更近。
 * 用比值而不是绝对距离，所以手离镜头远近不影响结果（尺度不变）。 */
static inline bool isFingerExtended(const Landmark* lm, uint8_t tipIdx, uint8_t rootIdx) {
  const float dTip  = distLm(lm[LM_WRIST], lm[tipIdx]);
  const float dRoot = distLm(lm[LM_WRIST], lm[rootIdx]);
  return dTip > dRoot * 1.08f;
}

/* 提取特征；返回 false 表示这帧数据不可用于判定（手太远/关键点退化） */
static bool extractMetrics(const Frame& f, HandMetrics& m) {
  const Landmark* lm = f.lm;
  m.palm = (uint16_t)distLm(lm[LM_WRIST], lm[LM_MIDDLE_MCP]);
  if (m.palm < PALM_MIN_SIZE) {
    return false;                       // 掌宽太小：手太远或关键点抖动，丢弃这一帧
  }
  uint8_t n = 0;
  n += isFingerExtended(lm, LM_INDEX_TIP,  LM_INDEX_PIP)  ? 1 : 0;
  n += isFingerExtended(lm, LM_MIDDLE_TIP, LM_MIDDLE_PIP) ? 1 : 0;
  n += isFingerExtended(lm, LM_RING_TIP,   LM_RING_PIP)   ? 1 : 0;
  n += isFingerExtended(lm, LM_PINKY_TIP,  LM_PINKY_PIP)  ? 1 : 0;
  m.fingers4 = n;
  m.thumb    = isFingerExtended(lm, LM_THUMB_TIP, LM_THUMB_MCP);
  return true;
}

/* 判定规则：
 *   >=4 根伸直 -> 张开（留 1 根容错：拇指被遮挡时食指..小指仍全部伸直）
 *   <=1 根伸直 -> 握拳（留 1 根容错：握拳时小指常略微伸出）
 *   2~3 根     -> 过渡态，不下结论（避免挥手过程中误触发指令） */
static Gesture gestureFromMetrics(const HandMetrics& m) {
  if (m.fingers4 >= 4) return GESTURE_OPEN;
  if (m.fingers4 <= 1) return GESTURE_FIST;
  return GESTURE_UNKNOWN;
}

/* 防抖 / 去抖确认机：
 * 只有连续 CONFIRM_FRAMES 帧给出同一个结论才认为“手势成立”；
 * 并且只有结论发生变化时才执行一次指令（边沿触发），避免一秒钟发几十条指令。 */
static void advanceConfirm(Gesture g) {
  if (g == rt.pending) {
    if (rt.pendingCount < 255) rt.pendingCount++;
  } else {
    rt.pending = g;
    rt.pendingCount = 1;
  }
  if (rt.pendingCount >= CONFIRM_FRAMES &&
      (rt.pending == GESTURE_OPEN || rt.pending == GESTURE_FIST) &&
      rt.pending != rt.active) {
    rt.active = rt.pending;
    executeCommand(rt.active);
  }
}

// ============================== 5. 收帧与协议解析 ==============================

static void printHelp() {
  Serial.println("#---- ESP32 手势识别固件 ----");
  Serial.println("# 等待 PC 发帧: $seq,hand,x0,y0,...,x20,y20*XX");
  Serial.println("# 本地测试: o=模拟张开  c=模拟握拳  s=状态  ?=帮助");
}

static int8_t hexNibble(char c) {
  if (c >= '0' && c <= '9') return (int8_t)(c - '0');
  if (c >= 'a' && c <= 'f') return (int8_t)(c - 'a' + 10);
  if (c >= 'A' && c <= 'F') return (int8_t)(c - 'A' + 10);
  return -1;
}

static inline int16_t clampI16(long v, int16_t lo, int16_t hi) {
  if (v < lo) return lo;
  if (v > hi) return hi;
  return (int16_t)v;
}

/* 解析一行 '$...*XX'。全部为定长栈上操作，不 malloc。 */
static bool parseFrame(char* line, Frame& f) {
  char* star = strchr(line, '*');
  if (star == nullptr) return false;
  const int8_t hi = hexNibble(star[1]);
  const int8_t lo = hexNibble(star[2]);
  if (hi < 0 || lo < 0 || star[3] != '\0') return false;

  uint8_t want = (uint8_t)((hi << 4) | lo);
  uint8_t got  = 0;
  for (char* p = line + 1; p < star; ++p) got ^= (uint8_t)*p;
  if (got != want) return false;                 // 校验失败：整帧丢弃

  *star = '\0';                                  // 截断为纯 payload

  long seq = -1, hand = -1;
  int16_t xs[LM_COUNT], ys[LM_COUNT];
  int idx = 0;
  char* save = nullptr;
  for (char* tok = strtok_r(line + 1, ",", &save); tok != nullptr;
       tok = strtok_r(nullptr, ",", &save)) {
    char* endp = nullptr;
    const long v = strtol(tok, &endp, 10);
    if (endp == tok) return false;               // 不是数字
    if (idx == 0) {
      seq = v;
    } else if (idx == 1) {
      hand = v;
    } else {
      const int k = (idx - 2) / 2;
      if (k >= LM_COUNT) return false;
      if ((idx - 2) % 2 == 0) xs[k] = (int16_t)v;
      else                    ys[k] = (int16_t)v;
    }
    ++idx;
  }
  if (idx != 2 + 2 * LM_COUNT) return false;     // 字段数不对
  if (seq < 0 || seq > 65535 || (hand != 0 && hand != 1)) return false;

  f.seq  = (uint16_t)seq;
  f.hand = (hand == 1);
  for (int k = 0; k < LM_COUNT; ++k) {
    f.lm[k].x = clampI16(xs[k], 0, 1000);
    f.lm[k].y = clampI16(ys[k], 0, 1000);
  }
  return true;
}

static void onFrame(const Frame& f) {
  rt.frames++;
  rt.lastSeq     = f.seq;
  rt.lastFrameMs = millis();
  if (rt.link != LINK_LIVE) {
    rt.link = LINK_LIVE;
    Serial.println("#LINK OK");
  }

  Gesture g = GESTURE_UNKNOWN;
  if (f.hand) {
    HandMetrics m = {0, false, 0};
    if (extractMetrics(f, m)) {
      rt.lastFingers4 = m.fingers4;
      rt.lastThumb    = m.thumb ? 1 : 0;
      rt.lastPalm     = m.palm;
      g = gestureFromMetrics(m);
    }
  } else {
    g = GESTURE_NONE;             // 手离开画面：只更新 pending，不改变已执行的指令
  }
  advanceConfirm(g);
}

/* 本地单字符指令：不经过防抖，直接执行，用来在没有 PC 时验证硬件（B.2 录视频很有用） */
static void handleLocal(char c) {
  switch (c) {
    case 'o': case 'O':
      Serial.println("#local: simulate OPEN_PALM");
      rt.active = GESTURE_OPEN;
      rt.pending = GESTURE_OPEN;
      rt.pendingCount = CONFIRM_FRAMES;
      executeCommand(GESTURE_OPEN);
      break;
    case 'c': case 'C':
      Serial.println("#local: simulate FIST");
      rt.active = GESTURE_FIST;
      rt.pending = GESTURE_FIST;
      rt.pendingCount = CONFIRM_FRAMES;
      executeCommand(GESTURE_FIST);
      break;
    case '?': printHelp(); break;
    case 's': printStatus(); break;
    default:
      Serial.println("#? unknown key, type ? for help");
      break;
  }
}

static void handleLine(char* line) {
  if (line[0] == '$') {
    Frame f;
    if (parseFrame(line, f)) {
      onFrame(f);
    } else {
      rt.badFrames++;
      if (rt.badFrames <= 5 || (rt.badFrames % 50) == 0) {
        Serial.printf("#BAD_FRAME (total %lu)\n", (unsigned long)rt.badFrames);
      }
    }
    return;
  }
  if (line[1] == '\0') {
    handleLocal(line[0]);
    return;
  }
  Serial.println("#UNKNOWN_LINE (want $... or single key)");
}

// 串口接收：逐字符累积到行缓冲，'\n' 触发解析；超长行整体丢弃，避免越界
static char     s_line[320];
static uint16_t s_len = 0;
static bool     s_overflow = false;

static void pollSerial() {
  while (Serial.available() > 0) {
    const char c = (char)Serial.read();
    if (c == '\r') continue;
    if (c == '\n') {
      if (s_overflow) {
        rt.badFrames++;
        s_overflow = false;
      } else if (s_len > 0) {
        s_line[s_len] = '\0';
        handleLine(s_line);
      }
      s_len = 0;
      continue;
    }
    if (s_len < sizeof(s_line) - 1) {
      s_line[s_len++] = c;
    } else {
      s_overflow = true;
    }
  }
}

// ============================== 6. 链路监管与诊断 ==============================

static void printStatus() {
  const char* linkStr = (rt.link == LINK_LIVE) ? "LIVE"
                      : (rt.link == LINK_LOST) ? "LOST" : "IDLE";
  const char* actStr  = (rt.active == GESTURE_OPEN) ? "OPEN_PALM"
                      : (rt.active == GESTURE_FIST) ? "FIST" : "-";
  Serial.printf("#status link=%s active=%s seq=%u frames=%lu bad=%lu "
                "fingers4=%u thumb=%u palm=%u\n",
                linkStr, actStr, (unsigned)rt.lastSeq,
                (unsigned long)rt.frames, (unsigned long)rt.badFrames,
                (unsigned)rt.lastFingers4, (unsigned)rt.lastThumb,
                (unsigned)rt.lastPalm);
}

/* 链路超时：只有在“曾经通过”的状态下才检查，IDLE 不触发（避免上电就报错） */
static void checkLink() {
  if (rt.link == LINK_LIVE && (millis() - rt.lastFrameMs) > LINK_TIMEOUT_MS) {
    rt.link         = LINK_LOST;
    rt.active       = GESTURE_NONE;
    rt.pending      = GESTURE_NONE;
    rt.pendingCount = 0;
    Serial.println("#LINK LOST (no frame > 2s) -> reset, waiting for PC");
    ledSet(0, 0, 6);                     // 暗蓝：等待
  }
}

static void printDiag() {
  static uint32_t last = 0;
  if (millis() - last < 1000) return;
  last = millis();
  printStatus();
}

// ============================== 7. 入口 ==============================

void setup() {
  Serial.begin(SERIAL_BAUD);
  delay(300);                            // 等 USB 串口枚举完成，避免前几行日志丢失
  ledSet(0, 0, 0);
  Serial.println();
  printHelp();
  printStatus();
}

void loop() {
  pollSerial();   // 1) 收帧 / 本地按键
  checkLink();    // 2) 链路超时
  printDiag();    // 3) 1Hz 状态输出（录视频时方便看清发生了什么）
}
