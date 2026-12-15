# 可选体感硬件

Unity 试玩默认可用键鼠运行。手柄与键鼠通过项目的 Input Manager 映射，头姿与手势各自通过本机桥接程序接入。

## 北通精英 20

推荐使用 XInput 模式。左摇杆移动，右摇杆观察，A 交互，RT 攻击，LT 照光。Windows 识别为通用游戏手柄后，可在 Unity 的 **Project Settings → Input Manager** 中查看本工程的 `LL…` 轴配置。

## ESP32-C5 + BMI270

`HeadPose/firmware` 是 ESP-SensairShuttle 的 ESP-IDF 工程。已有相容固件时可跳过重烧。需要构建时，在 ESP-IDF 命令行中进入该目录，执行 `idf.py set-target esp32c5` 和 `idf.py build`。固件按 SDA 2、SCL 3、CS 10、SDO 9 的课程板连接定义采集 BMI270。

在 Windows 建议使用 Python 3.12。先在 `Hardware/HeadPose` 建立虚拟环境并安装依赖。

```powershell
py -3.12 -m venv .venv
& '.\.venv\Scripts\python.exe' -m pip install -r requirements.txt
& '.\.venv\Scripts\python.exe' viewer_3d.py --list-ports
```

让 Unity 自动启动头姿桥。在启动 Unity 或游戏前，把 `WHISPER_LIGHT_POSE_BRIDGE` 设置为 **`Hardware/HeadPose` 的绝对路径**，确保 Unity 进程继承该变量。进入游戏按 **F2** 开启头姿、**Home** 归中、**F3** 切换双目。桥接默认使用本机回环地址 `127.0.0.1:8765`。已经启动一个串口读取器时，先退出它再启用 Unity 头姿。

## 外接 USB 摄像头

集成桥为 `HeadPose/gesture_camera.py`。它需要 Windows、受支持的外接 UVC 摄像头、MediaPipe、OpenCV 和本目录中原生采集代码生成的 DLL。使用上面建立的虚拟环境，从 `Hardware/HeadPose` 安装依赖。

```powershell
& '.\.venv\Scripts\python.exe' -m pip install -r '../Gesture/pc_bridge/requirements.txt'
```

打开 Visual Studio 的 **x64 Native Tools Command Prompt**，进入 `Hardware\HeadPose\native` 后构建 DLL。

```bat
cl /nologo /LD /std:c++17 /EHsc /MT /utf-8 ExternalUvc.cpp /link mf.lib mfplat.lib mfreadwrite.lib mfuuid.lib ole32.lib
```

将 `WHISPER_LIGHT_GESTURE_FRAME` 设置为 `Hardware/HeadPose/gesture-frame.bin` 的绝对路径，再启动 Unity。另开终端，在 `Hardware/HeadPose` 里运行 `& '.\.venv\Scripts\python.exe' gesture_camera.py`。进游戏后按 **H** 开启手势输入。集成桥与 Unity 使用同一 Windows 用户会话，可以手动退出桥进程。

`Gesture/` 另含两种独立的赛题演示固件与 PC 桥。Arduino 草图位于 `esp32_gesture/`，ESP-IDF 板端独立版位于 `esp32_uvc_gesture/firmware/`，双方的 PC 串口演示格式见 [协议](Gesture/PROTOCOL.md)。
