idf_component_register(
    SRCS "uvc_gesture.c"
    INCLUDE_DIRS "."
    REQUIRES esp_driver_gpio esp_driver_rmt esp_psram esp_timer
)
