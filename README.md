# 掬月归山

> 接下十五份委托，沿路点灯，驱散山雾。

**[进入游戏官网](https://foamfish01.github.io/whisper-light/)**　·　**[下载 Windows 64 位免安装版（1.1.0）](https://github.com/Foamfish01/whisper-light/releases/download/v1.1.0/JuYueGuiShan-1.1.0-Windows-x64.zip)**　·　[版本说明与校验值](https://github.com/Foamfish01/whisper-light/releases/tag/v1.1.0)　·　[玩家手册](Docs/游戏说明书.md)　·　[可选体感设备](Hardware/README.md)

[![星夜山谷与守灯塔，点击进入游戏官网](Website/media/night.webp)](https://foamfish01.github.io/whisper-light/)

《掬月归山》是一款单人第一人称冒险游戏。瞭望塔的电台里，十五份委托等着回音。你可以先替山下的人找回一段钟声，也可以修好栈桥，给西岸送去一盏灯。每驱散一片雾，舆图上就多一段看得清的路。

林路和湖岸可以任选一处先去。沿途开箱收集辉光，采集木料和石料，回工坊做灯，给回程留一条亮着的路。用键鼠或手柄就能游玩。配上双目眼镜、头姿板和手势相机，还可以转头瞄准、握拳蓄光、张手施放。

新游戏会播放六幕序章。左键、空格、回车或手柄 A 翻页，右键、Esc 或手柄 B 跳过。主菜单可重温，读取已有存档会直接回到游戏。序章画面实时绘制，主题曲[《月下归山》](Assets/LastLight/Resources/MoonScore/MoonHome.wav)在进入塔屋时渐隐。

![序章里的巡灯来信](Docs/Images/moon.png)

## 开始游戏

下载 **Windows x64 ZIP**，完整解压到可写目录，保留 EXE 旁的所有文件和子目录。普通游玩无需安装 Unity、Python，也无需手柄、摄像头或眼镜。

| 设备 | 双击启动 | 画面 |
| --- | --- | --- |
| 普通显示器 | **Play-Desktop.cmd** | 单画面，不自动启动体感 |
| 左右分屏眼镜 | **掬月归山.exe** | 主菜单起显示双目，有配套程序时自动检测头姿 |

两种入口都能用 **F3** 切换画面。没有体感设备时用鼠标或右摇杆观察。按 **Alt + Enter** 切换窗口和全屏。首次游玩选「新存档」，再选一个空位。后续从「读取存档」继续。

「设置 → 分辨率」可以切换 1280 × 720、1600 × 900、1920 × 1080、2560 × 1440、3840 × 2160 和屏幕原生尺寸。只列出能放下的选项。鼠标点左右箭头，手柄用左摇杆左右切换，A 切到下一档。双目显示的是两眼合计的画面尺寸。

## 从塔屋出发

Windows 版与源码均为 **v1.1.0**。查看[完整手册](Docs/游戏说明书.md)。

![瞭望塔里的第一天](Docs/Images/tower.png)

1. **听电台**　在厨房登记，按 J 自选委托，按 K 让罗盘自动找下一步。
2. **击退雾灵**　主手提灯，按住 G 或手柄右扳机蓄光，松开发射。清掉物资箱旁的雾灵，开箱取走辉光。
3. **为山谷送灯**　把曲谱和钟舌带回塔下，按灯色重奏钟声。沿途也可挑战缠灯兽和沉钟守卫，分别学会引光与光盾。
4. **走远一点**　在工坊制作灯具，寻访驿站和归火。已清雾的地方会自动入图。身在陌生的山林，可以就地买一页图，提前看清雾里的据点。

| 操作 | 键鼠 | XInput 手柄 |
| --- | --- | --- |
| 移动、观察 | WASD、鼠标 | 左、右摇杆 |
| 互动、采集 | F、鼠标右键 | A、RT（主手持工具） |
| 灯矢 | 按住 G，松开发射 | 主手提灯用 RT，主副手均可用 X |
| 近战、光盾 | 左键、Q | LT、B |
| 切换物品 | 滚轮、1–8 | LB、RB |
| 背包、属性、地图 | E、P、Tab | Y、短按十字键下、长按十字键下 |
| 任务簿、自动指引 | J、K | 十字键右、十字键左 |
| 暂停、视角回中 | Esc、Home | Menu、View |

罗盘默认开启，在「设置 → 任务罗盘」下关闭。视角偏斜时面朝正前方，按 Home、View，或点击暂停页的「视角回中」。

![左右双目模式的暂停页](Docs/Images/recenter.png)

[双目序章截图](Docs/Images/opening.png)　·　[分辨率设置截图](Docs/Images/settings.png)

## 山谷远行与终章

六座野外瞭望塔可以落脚。木梯尽头有床、有电台，也有灯火工坊。去远山时记得带上灯具。雾钟堂的冰要用灯矢融开，风大的苍晶塔则要先在火盆旁生一堆火。

- **接取委托**　按 J 或十字键右打开任务簿。翻阅不会更换罗盘目标，按回车或 A 确认追踪。完成后回巡灯电台领取报酬。
- **绘制舆图**　按 Tab 或长按十字键下约 0.36 秒。左摇杆平移，右摇杆上下缩放，LB 和 RB 切换材料。A 放置灯标，X 购买图页。
- **提升属性**　按 P 或短按十字键下，把辉光用于提升生命、光能或耐力。离塔越远，守卫越强。已清雾的林地也会遇到较弱的游荡者。

![巡灯任务簿](Docs/Images/ledger.png)

[![烬天与守灯人](Website/media/blaze.webp)](https://foamfish01.github.io/whisper-light/#dawn)

任务簿里的 15 项委托构成整条主线。到巡灯电台领取报酬后，「待领」才变为「已结」。领完最后一份，火凤凰随即在初始塔西北坡现身。凤凰有 1380 点生命，你若倒下或离开战圈超过 6 秒，它会回满。胜利后全谷放晴，舆图全开，可以继续探索。

倒下时随身提灯、斧和锤留在原格。快捷栏、背包、副手中的其余物品，包括辉光和未放置的灯具，都留在倒下处的遗物箱。循骷髅和距离靠近，瞄准箱子按 F、右键或手柄 A。背包满时余物仍在箱中，取空后箱子和标记消失。多次倒下各留一箱，没有可掉物时不留箱。塔内库存和已经布好的灯不受影响。每次倒下还会暂失 15 点光能上限，最多三次。在工坊所在的归火菜单选择「补缀灯芯」，每次花 1 辉光修复一层。

![循罗盘上的骷髅标记找回遗物](Docs/Images/retrieve.png)

[![终章之后，雪峰和林海](Website/media/sky-day.webp)](https://foamfish01.github.io/whisper-light/#dawn)

[游戏官网](https://foamfish01.github.io/whisper-light/)可试听原创序曲《月下归山》、翻阅[三封远行委托](https://foamfish01.github.io/whisper-light/#trails)和拖动终章天光。网页随 [Website](Website/) 自动发布。山谷内轮播 Christina Kuong 创作的四首配乐，曲间留出风声与虫鸣。[素材许可与鸣谢](THIRD_PARTY_NOTICES.md)

## 从源码运行

工程使用 **Unity 2022.3.62f3c1**。克隆或完整解压源码，在 Unity Hub 添加仓库根目录。首次打开会导入场景、地形、声音与贴图，并解析 Unity 包，可能需要联网和几分钟时间。

1. 打开 [LastLight.unity](Assets/LastLight/Scenes/LastLight.unity)，点击 Play。正式场景已保存，无需运行旧版原型地图生成器。
2. [游戏逻辑](Assets/LastLight/Scripts/) 与 [资源](Assets/LastLight/Resources/) 位于 Assets/LastLight。地图及环境位于 Assets/LookoutTower 和 Assets/ANGRY MESH。
3. 安装 Windows Build Support 后，执行 **掬月归山 → Build Windows x64**。成品位于 Builds/JuYueGuiShan-Windows-x64/。启动脚本、说明和许可文件由构建步骤自动复制。

GitHub 自动生成的 Source code 压缩包用于开发。只想游玩时，请选择上方的 Windows 免安装包。

## 存档与许可

为兼容 1.0.0，Windows 存档和设置保留原来的内部标识。存档保存在 %USERPROFILE%\AppData\LocalLow\DefaultCompany\Whisper Light。新版存档使用第 4 版格式。请保留升级前的备份，升级时把新版本解压到独立目录，避免同时运行两个实例写入同一档位。

自研源码沿用 [MIT](LICENSE)。第三方文件保留[随附许可](THIRD_PARTY_NOTICES.md)，不随自研代码改用 MIT。
