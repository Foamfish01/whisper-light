# 掬月归山

> 提灯穿过浓雾，击败守卫，重新点亮山谷。

**[进入游戏官网](https://foamfish01.github.io/whisper-light/)**　·　**[下载 Windows 64 位免安装版（1.0.1）](https://github.com/Foamfish01/whisper-light/releases/download/v1.0.1/JuYueGuiShan-1.0.1-Windows-x64.zip)**　·　[版本说明与校验值](https://github.com/Foamfish01/whisper-light/releases/tag/v1.0.1)　·　[玩家手册](Docs/游戏说明书.md)　·　[可选体感设备](Hardware/README.md)

[![星夜山谷与守灯塔，点击进入游戏官网](Website/media/night.webp)](https://foamfish01.github.io/whisper-light/)

《掬月归山》是一款单人第一人称冒险游戏。你从瞭望塔出发，随身的提灯既能驱散近处的雾，也能蓄光发射灯矢。林间的缠灯兽和湖岸的沉钟守卫各占一座废塔。击败守卫，亲手点亮塔灯，周围的山雾就会退去。

林路和湖岸可以任选一处先去。沿途开箱收集辉光，采集木料和石料，回工坊做灯，给回程留一条亮着的路。用键鼠或手柄就能游玩。配上双目眼镜、头姿板和手势相机，还可以转头瞄准、握拳蓄光、张手施放。

新游戏会播放六幕序章。左键、空格、回车或手柄 A 翻页，右键、Esc 或手柄 B 跳过。主菜单可重温，读取已有存档会直接回到游戏。序章画面实时绘制，主题曲[《月下归山》](Assets/LastLight/Resources/MoonScore/MoonHome.wav)在进入塔屋时渐隐。

![序章里的灯塔](Docs/Images/moon.png)

## 开始游戏

下载 **Windows x64 ZIP**，完整解压到可写目录，保留 EXE 旁的所有文件和子目录。普通游玩无需安装 Unity、Python，也无需手柄、摄像头或眼镜。

| 设备 | 双击启动 | 画面 |
| --- | --- | --- |
| 普通显示器 | **Play-Desktop.cmd** | 单画面，不自动启动体感 |
| 左右分屏眼镜 | **掬月归山.exe** | 主菜单起显示双目，有配套程序时自动检测头姿 |

两种入口都能用 **F3** 切换画面。没有体感设备时用鼠标或右摇杆观察。按 **Alt + Enter** 切换窗口和全屏。首次游玩选「新存档」，再选一个空位。后续从「读取存档」继续。

「设置 → 分辨率」可以切换 1280 × 720、1600 × 900、1920 × 1080、2560 × 1440、3840 × 2160 和屏幕原生尺寸。只列出能放下的选项。鼠标点左右箭头，手柄用左摇杆左右切换，A 切到下一档。双目显示的是两眼合计的画面尺寸。

## 从塔屋出发

![瞭望塔里的第一天](Docs/Images/tower.png)

1. **听电台**　厨房里可以接取委托。想先走主线，按 K 让罗盘指向林路物资箱。
2. **击退雾灵**　主手提灯，按住 G 或手柄右扳机蓄光，松开发射。清掉物资箱旁的雾灵，开箱取走辉光。
3. **点亮废塔**　沿林路点燃结界火盆，再去挑战缠灯兽。也可以先去湖岸，躲过钟波，趁沉钟守卫露出破绽时进攻。清掉守卫后，靠近塔身互动点灯。
4. **走远一点**　在工坊制作灯具，寻访驿站和归火。买下舆图图页，标记藏箱与废塔，回访时就能找到自己点亮的地方。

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

[双目序章截图](Docs/Images/opening.png)　·　[分辨率设置截图](Docs/Images/settings.png)

## 开发中的山谷

当前 main 分支包含以两座塔灯为线索的新序章、星空、林间地标与环境声、手柄任务簿、舆图操作、制作灯具的手持造型、守卫消散及倒地过场。上方 Windows 试玩包仍为 1.0.1，保留发行时的序章和对白。要体验这些改动，请从源码运行。

- 暂停菜单的「任务簿」可预览十二项委托。手柄用左摇杆或十字键浏览，A 确认、B 返回。十字键左追踪主线，右恢复委托或切换。
- 十字键下展开舆图，左摇杆平移，右摇杆上下缩放，LB 和 RB 切换材料。空白图册按 A 购买首页，之后 A 放置灯标，X 购入下一页。
- 序章配乐为原创曲《月下归山》。山谷内轮播 Christina Kuong 的四首配乐，曲间留出风声与虫鸣。素材的非商业分发范围见[许可与鸣谢](THIRD_PARTY_NOTICES.md)。
- [游戏官网源码](Website/)位于本仓库，修改网页后自动发布。网页可以观看序章、试听原声、查看游戏画面并前往最新正式版。

## 从源码运行

工程使用 **Unity 2022.3.62f3c1**。克隆或完整解压源码，在 Unity Hub 添加仓库根目录。首次打开会导入场景、地形、声音与贴图，并解析 Unity 包，可能需要联网和几分钟时间。

1. 打开 [LastLight.unity](Assets/LastLight/Scenes/LastLight.unity)，点击 Play。正式场景已保存，无需运行旧版原型地图生成器。
2. [游戏逻辑](Assets/LastLight/Scripts/) 与 [资源](Assets/LastLight/Resources/) 位于 Assets/LastLight。地图及环境位于 Assets/LookoutTower 和 Assets/ANGRY MESH。
3. 安装 Windows Build Support 后，执行 **掬月归山 → Build Windows x64**。成品位于 Builds/JuYueGuiShan-Windows-x64/。启动脚本、说明和许可文件由构建步骤自动复制。

GitHub 自动生成的 Source code 压缩包用于开发。只想游玩时，请选择上方的 Windows 免安装包。

## 存档与许可

为兼容 1.0.0，Windows 存档和设置保留原来的内部标识。存档保存在 %USERPROFILE%\AppData\LocalLow\DefaultCompany\Whisper Light。升级时把新版本解压到独立目录，避免同时运行两个实例写入同一档位。

自研源码沿用 [MIT](LICENSE)。第三方文件保留[随附许可](THIRD_PARTY_NOTICES.md)，不随自研代码改用 MIT。
