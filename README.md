# 光栖 · Whisper Light

**[下载 Windows 64 位免安装版（1.0.0）](https://github.com/Foamfish01/whisper-light/releases/download/v1.0.0/Whisper-Light-1.0.0-Windows-x64.zip)**　·　[版本说明与校验值](https://github.com/Foamfish01/whisper-light/releases/tag/v1.0.0)　·　[玩家手册](Docs/游戏说明书.md)　·　[可选体感设备](Hardware/README.md)

在瞭望塔醒来时，窗外的雾把山谷分成了几座孤岛。带上提灯下楼，循着路边的冷光找回物资，或先听听厨房电台里的来信。雾散之后，点亮的灯会留在原地，照亮下一次回家的路。

![瞭望塔里的第一天](Docs/Images/tower.png)

## 开始游戏

下载 **Windows x64 ZIP**，完整解压到可写目录，保留 EXE 旁的所有文件和子目录。普通游玩无需安装 Unity、Python，也无需手柄、摄像头或眼镜。

| 设备 | 双击启动 | 画面 |
| --- | --- | --- |
| 普通显示器 | **Play-Desktop.cmd** | 单画面，不自动启动体感 |
| 左右分屏眼镜 | **Whisper Light.exe** | 主菜单起显示双目，有配套程序时自动检测头姿 |

两种入口都能用 **F3** 切换画面。没有体感设备时用鼠标或右摇杆观察。按 **Alt + Enter** 切换窗口和全屏。首次游玩选「新存档」，再选一个空位。后续从「读取存档」继续。

## 从塔屋出发

1. **听电台**　厨房里可以接取委托。想先走主线，按 K 让罗盘指向林路物资箱。
2. **点亮小路**　主手提灯时按住右扳机，听到蓄满提示后松开。蓄光会在落点留下余辉。把灯换到副手，主手就能采集木材和石料。
3. **走远一点**　在工坊制作灯具，寻访驿站和归火。买下舆图图页，标记藏箱与废塔，回访时就能找到自己点亮的地方。

| 操作 | 键鼠 | XInput 手柄 |
| --- | --- | --- |
| 移动、观察 | WASD、鼠标 | 左、右摇杆 |
| 互动、采集 | F、鼠标右键 | A、RT（主手持工具） |
| 灯矢 | 按住 G，松开发射 | 主手提灯用 RT，主副手均可用 X |
| 近战、光盾 | 左键、Q | LT、B |
| 切换物品 | 滚轮、1–8 | LB、RB |
| 背包、地图 | E、Tab | Y、十字键下 |
| 暂停、视角回中 | Esc、Home | Menu、View |

罗盘默认开启，在「设置 → 任务罗盘」下关闭。视角偏斜时面朝正前方，按 Home、View，或点击暂停页的「视角回中」。

![左右双目模式的暂停页](Docs/Images/recenter.png)

## 从源码运行

工程使用 **Unity 2022.3.62f3c1**。克隆或完整解压源码，在 Unity Hub 添加仓库根目录。首次打开会导入场景、地形、声音与贴图，并解析 Unity 包，可能需要联网和几分钟时间。

1. 打开 [LastLight.unity](Assets/LastLight/Scenes/LastLight.unity)，点击 Play。正式场景已保存，无需运行旧版原型地图生成器。
2. [游戏逻辑](Assets/LastLight/Scripts/) 与 [资源](Assets/LastLight/Resources/) 位于 Assets/LastLight。地图及环境位于 Assets/LookoutTower 和 Assets/ANGRY MESH。
3. 安装 Windows Build Support 后，执行 **Whisper Light → Build Windows x64**。成品位于 Builds/Whisper-Light-Windows-x64/。启动脚本、说明和许可文件由构建步骤自动复制。

GitHub 自动生成的 Source code 压缩包用于开发。只想游玩时，请选择上方的 Windows 免安装包。

## 存档与许可

Windows 存档保存在 %USERPROFILE%\AppData\LocalLow\DefaultCompany\Whisper Light。升级时把新版本解压到独立目录，避免同时运行两个实例写入同一档位。

自研源码沿用 [MIT](LICENSE)。第三方文件保留[随附许可](THIRD_PARTY_NOTICES.md)，不随自研代码改用 MIT。
