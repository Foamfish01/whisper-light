# 光栖 · Whisper Light

《光栖》是一款第一人称探索游戏。守灯人从雾谷营地出发，收集木石、搭桥并修复灯塔。这个仓库包含自研 Unity 游戏代码、公开试玩地图和可选的体感输入源码。

## 试玩

1. 安装 Unity **2022.3.62f3c1**。需要打包时，在 Unity Hub 为该版本安装 Windows Build Support。
2. 在 Unity Hub 添加此仓库的根目录，等待首次导入完成。
3. 打开 `Assets/LastLight/Scenes/WhisperLightDemo.unity`，点击 **Play**。要重新生成地图，在编辑器中选择 **Last Light → Generate Open Source Demo**。
4. 在营地附近用 **F** 采集木料，与溪边的路牌交互修桥。也可以沿西侧绕行，去北岸采石并查看灯塔控制台。

| 操作 | 键鼠 |
| --- | --- |
| 移动与观察 | WASD、鼠标 |
| 交互 / 拾取 | F |
| 跳跃 / 蹲下 / 冲刺 | Space / Shift / R |
| 背包 / 地图 / 暂停 | E / Tab / Esc |
| 攻击 / 照光 / 光盾 | 鼠标左键 / G / Q |

键鼠可以独立运行。可选的北通精英 20 手柄、ESP32-C5 + BMI270 头姿和外接摄像头配置见 [硬件说明](Hardware/README.md)。

## 工程内容

- `Assets/LastLight/Scripts/` 包含玩法、场景交互、UI 和输入逻辑。
- `Assets/LastLight/Editor/LastLightBuilder.cs` 负责从 Kenney 素材与 Unity 基础几何体生成公开试玩地图。
- `Hardware/` 包含头姿与手势的桥接程序、固件源码及协议说明。

公开试玩地图涵盖营地、采集、过溪和修塔。赛事版正式地图基于 Lookout Tower，并使用了额外的环境素材、音频和美术资源。正式地图与需另行取得许可的资源包未收录，公开版的地图、画面和内容量与赛事版有差异。

## 许可证

自研代码使用 [MIT](LICENSE)。第三方素材、字体与 Bosch 驱动沿用各自的许可证，详见 [第三方许可与鸣谢](THIRD_PARTY_NOTICES.md)。
