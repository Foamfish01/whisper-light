// Headless ESP-SensairShuttle BMI270 acquisition. No LCD, network or BLE needed.
#include <stdio.h>
#include <string.h>
#include <inttypes.h>
#include "freertos/FreeRTOS.h"
#include "freertos/task.h"
#include "driver/gpio.h"
#include "driver/i2c_master.h"
#include "esp_timer.h"
#include "esp_rom_sys.h"
#include "bmi270.h"

static i2c_master_dev_handle_t imu;
static BMI2_INTF_RETURN_TYPE read_reg(uint8_t reg, uint8_t *data, uint32_t len, void *ctx)
{
    (void)ctx;
    return i2c_master_transmit_receive(imu, &reg, 1, data, len, 100) == ESP_OK ? 0 : -1;
}
static BMI2_INTF_RETURN_TYPE write_reg(uint8_t reg, const uint8_t *data, uint32_t len, void *ctx)
{
    (void)ctx;
    uint8_t buf[129];
    if (len > sizeof(buf)-1) return -1;
    buf[0] = reg;
    memcpy(buf+1, data, len);
    return i2c_master_transmit(imu, buf, len+1, 100) == ESP_OK ? 0 : -1;
}
static void delay_us(uint32_t us, void *ctx)
{
    (void)ctx;
    if (us >= 2000) vTaskDelay(pdMS_TO_TICKS((us + 999)/1000));
    else esp_rom_delay_us(us);
}
static void check_bmi(int8_t result, const char *step)
{
    if (result == BMI2_OK) return;
    while (1) {
        printf("# ERROR BMI270 %s code=%d; check daughterboard and 3.3V jumper\n", step, result);
        vTaskDelay(pdMS_TO_TICKS(2000));
    }
}

void app_main(void)
{
    setvbuf(stdout, NULL, _IONBF, 0);
    // Keep CS high without an output-enable low glitch: a CS edge may select
    // SPI until the sensor is power-cycled. The board already pulls CS high.
    ESP_ERROR_CHECK(gpio_reset_pin(GPIO_NUM_10));
    ESP_ERROR_CHECK(gpio_set_direction(GPIO_NUM_10, GPIO_MODE_INPUT));
    ESP_ERROR_CHECK(gpio_set_pull_mode(GPIO_NUM_10, GPIO_PULLUP_ONLY));
    gpio_config_t out = {.pin_bit_mask=(1ULL<<9), .mode=GPIO_MODE_OUTPUT};
    ESP_ERROR_CHECK(gpio_config(&out));
    gpio_set_level(GPIO_NUM_9, 0);
    vTaskDelay(pdMS_TO_TICKS(100));
    i2c_master_bus_config_t bus_cfg = {
        .i2c_port=I2C_NUM_0, .sda_io_num=GPIO_NUM_2, .scl_io_num=GPIO_NUM_3,
        .clk_source=I2C_CLK_SRC_DEFAULT, .glitch_ignore_cnt=7,
        .flags.enable_internal_pullup=true
    };
    i2c_master_bus_handle_t bus;
    ESP_ERROR_CHECK(i2c_new_master_bus(&bus_cfg, &bus));
    printf("# sensair_usb_imu v1.1; SDA=2 SCL=3 CS=10(input pull-up) SDO=9; BMI270 200Hz\n");
    // Do not touch BMM350 configuration. Presence is useful for later 9-axis work.
    printf("# BMM350 probe 0x14: %s\n", i2c_master_probe(bus, 0x14, 50)==ESP_OK ? "present" : "absent");
    while (i2c_master_probe(bus, 0x68, 50) != ESP_OK) {
        printf("# ERROR BMI270 not found at 0x68; power off, reseat board, check 3.3V jumper\n");
        printf("# I2C scan:");
        for (uint8_t addr=0x08; addr<0x78; addr++) {
            if (i2c_master_probe(bus, addr, 10)==ESP_OK) printf(" 0x%02x",addr);
        }
        printf("; SDA=%d SCL=%d CS=%d SDO=%d\n",gpio_get_level(GPIO_NUM_2),gpio_get_level(GPIO_NUM_3),gpio_get_level(GPIO_NUM_10),gpio_get_level(GPIO_NUM_9));
        vTaskDelay(pdMS_TO_TICKS(2000));
    }
    i2c_device_config_t cfg = {.dev_addr_length=I2C_ADDR_BIT_LEN_7, .device_address=0x68, .scl_speed_hz=400000};
    ESP_ERROR_CHECK(i2c_master_bus_add_device(bus, &cfg, &imu));
    uint8_t address = 0x68;
    struct bmi2_dev dev = {0};
    dev.intf=BMI2_I2C_INTF;
    dev.intf_ptr=&address;
    dev.read=read_reg;
    dev.write=write_reg;
    dev.delay_us=delay_us;
    dev.read_write_len=128;
    check_bmi(bmi270_init(&dev), "init");
    check_bmi(bmi2_set_adv_power_save(BMI2_DISABLE, &dev), "disable APS");
    struct bmi2_sens_config sc[2] = {{.type=BMI2_ACCEL},{.type=BMI2_GYRO}};
    check_bmi(bmi2_get_sensor_config(sc, 2, &dev), "get config");
    sc[0].cfg.acc.odr=BMI2_ACC_ODR_200HZ;
    sc[0].cfg.acc.range=BMI2_ACC_RANGE_4G;
    sc[0].cfg.acc.bwp=BMI2_ACC_NORMAL_AVG4;
    sc[0].cfg.acc.filter_perf=BMI2_PERF_OPT_MODE;
    sc[1].cfg.gyr.odr=BMI2_GYR_ODR_200HZ;
    sc[1].cfg.gyr.range=BMI2_GYR_RANGE_2000;
    sc[1].cfg.gyr.bwp=BMI2_GYR_NORMAL_MODE;
    sc[1].cfg.gyr.noise_perf=BMI2_PERF_OPT_MODE;
    sc[1].cfg.gyr.filter_perf=BMI2_PERF_OPT_MODE;
    check_bmi(bmi2_set_sensor_config(sc, 2, &dev), "set config");
    uint8_t sensors[] = {BMI2_ACCEL, BMI2_GYRO};
    check_bmi(bmi2_sensor_enable(sensors, 2, &dev), "enable");
    vTaskDelay(pdMS_TO_TICKS(100));
    printf("# BMI270 chip_id=0x%02x; acc=+-4g; gyro=+-2000dps; units=m/s^2,rad/s\n", dev.chip_id);
    printf("# IMU,seq,t_us,sensor_ticks,ax,ay,az,gx,gy,gz,status\n");
    uint32_t seq=0, errors=0;
    int64_t last_sample=esp_timer_get_time();
    while (1) {
        uint8_t status=0;
        int8_t result=bmi2_get_status(&status, &dev);
        if (result==BMI2_OK && (status & (BMI2_DRDY_ACC|BMI2_DRDY_GYR))==(BMI2_DRDY_ACC|BMI2_DRDY_GYR)) {
            struct bmi2_sens_data data={0};
            int64_t t=esp_timer_get_time();
            result=bmi2_get_sensor_data(&data, &dev);
            if (result==BMI2_OK) {
                const float a=4.0f*9.80665f/32768.0f;
                const float g=2000.0f*0.017453292519943295f/32768.0f;
                printf("IMU,%"PRIu32",%"PRId64",%"PRIu32",%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%u\n",
                    seq++,t,data.sens_time,data.acc.x*a,data.acc.y*a,data.acc.z*a,
                    data.gyr.x*g,data.gyr.y*g,data.gyr.z*g,data.status);
                last_sample=t;
            }
        }
        if (result!=BMI2_OK && (++errors % 100)==1) printf("# ERROR read=%d total=%"PRIu32"\n", result, errors);
        if (esp_timer_get_time()-last_sample > 2000000) {
            printf("# ERROR no fresh samples for 2s; status=0x%02x\n",status);
            last_sample=esp_timer_get_time();
        }
        vTaskDelay(pdMS_TO_TICKS(1));
    }
}
