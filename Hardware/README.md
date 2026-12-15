# 可选体感输入

普通显示器直接使用发行包里的 Play-Desktop.cmd。鼠标、键盘和 XInput 手柄由 Unity 读取，不需要安装下列设备或程序。

## 头姿

配套板是 ESP32-C5 与 BMI270，Unity 只匹配唯一的 USB 303A:1001。固件源码位于 [HeadPose/firmware](HeadPose/firmware/)。已装配套固件的板无需重新烧录。

在 Windows 的 PowerShell 里进入仓库根目录，为头姿桥创建独立环境。使用 Python 3.12 和 pyserial 3.5 即可接收姿态。

    $bridge = (Resolve-Path -LiteralPath './Hardware/HeadPose').Path
    py -3.12 -m venv (Join-Path $bridge '.venv')
    $python = Join-Path $bridge '.venv/Scripts/python.exe'
    & $python -m pip install pyserial==3.5
    $env:WHISPER_LIGHT_POSE_BRIDGE = $bridge

在同一个环境下启动游戏或 Unity，使进程继承这个变量。它只指向你已经检查过的桥接源码目录。使用普通屏幕入口后可按 F2 手动启用头姿。双目入口会在后台启动 [viewer_3d.py](HeadPose/viewer_3d.py)，接入后直接跟踪，无需静止。已部署比赛环境也可以沿用原目录。请避免多个串口读取器争用同一设备。

- Home 或手柄 View 立即回中。F3 切换单目与双目，F4 暂停或恢复体感。暂停时串口保持连接。
- Shift + F4 释放游戏启动的体感设备。退出游戏也会释放它们。
- 同时出现两路设备中断或频繁 USB 断连提示时，先退出采集，检查供电、连接及设备状态，不要反复启动。
- 若需自己编译配套板固件，在 ESP-IDF 环境下进入 HeadPose/firmware，用 idf.py set-target esp32c5、idf.py build。构建只生成固件，不自动刷写设备。

## 外接手势摄像头

[HeadPose/gesture_camera.py](HeadPose/gesture_camera.py) 和 [ExternalUvc.cpp](HeadPose/native/ExternalUvc.cpp) 服务于指定的外接 UVC 摄像头（349C:3307，MI_00）。外接手势采集依赖适配的 Windows 环境，未配置时可直接用 G、RT 或 X 施法。

- 原生采集模块需以 x64 MSVC 和 Windows SDK 构建。核对 [build.ps1](HeadPose/native/build.ps1) 中的工具链版本。手势识别使用 MediaPipe 0.10.21 和 OpenCV，见 [Python 依赖](Gesture/pc_bridge/requirements.txt)。
- 正式版通过本机已有的 **LXB External USB Camera** 任务启动采集，读取 %ProgramFiles%\LXB USB Camera\gesture-frame.bin。独立部署时，采集程序应由具备该目录写入权限的本机环境运行。发行包不会创建系统任务、配置驱动或索取管理员权限。没有这套部署时相机启动失败不会阻塞游戏。
- H 或十字键上切换手势。主手或副手提灯时握拳蓄力，张手释放。F4 暂停时停止识别，保留采集并丢弃图像。
- Gesture 下另保留前期实验固件与通信协议，与正式外接相机桥分开。普通试玩不需要运行实验脚本。
