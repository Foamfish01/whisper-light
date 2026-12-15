#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
任务C：摄像头手势识别 —— PC 端桥接程序

数据流：
    USB 摄像头 -> OpenCV 取帧 -> MediaPipe 手部关键点模型（ML 推理，21 个点）
        -> 归一化坐标打包成一行文本 -> 串口 115200 -> ESP32
    ESP32 从关键点算几何特征、判定“五指张开/握拳”，执行指令并回 "ACK,..."
    本程序把 ACK 显示在画面上，方便录演示视频。

为什么这么分工：
    MediaPipe 的模型是几个 MB 的神经网络，ESP32-S3 的 RAM/算力跑不动；
    而“由 21 个关键点判断手指伸直与否”只是几行几何运算，放在 ESP32 上毫无压力。
    于是 ML 留在 PC，判定与指令放在 ESP32 —— 这正是任务文档推荐的“摄像头直连电脑”方案。

用法（新手只看前两条就够）：
    python gesture_bridge.py                     # ① 只识别：窗口底部显示“五指张开 / 握拳”
    python gesture_bridge.py --port COM13        # ② 联调：再把结论发给 ESP32
    python gesture_bridge.py --list-cameras      # 摄像头打不开时，先跑这个看设备
    python gesture_bridge.py --list-ports        # 找板子的 COM 号
    python gesture_bridge.py --port COM13 --replay cycle   # 没摄像头也能测 ESP32 判定
    python gesture_bridge.py --still hand.jpg --port COM13 # 用一张照片做一次识别
    python gesture_bridge.py --no-show           # 只打印文字、不开窗口
    python gesture_bridge.py --port COM13 --hz 8 # 降帧率，串口更稳

摄像头打不开时按顺序试：
    1) --list-cameras 看名字和索引；
    2) --camera N 换索引；
    3) 换一个 USB 口（USB2 口更容易出问题），或换 --backend msmf；
    4) 关掉正在占用摄像头的软件（腾讯会议/微信/OBS/相机 App）。
"""

import argparse
import os
import sys
import time

LANDMARK_COUNT = 21
MAX_COORD = 1000
CONFIRM_FRAMES = 5           # 与固件的 5 帧确认一致：连续 5 帧同一结论才承认，防抖
# 协议：$<seq>,<hand>,x0,y0,...,x20,y20*<XX>\n   XX = payload 全部字符异或（2 位十六进制）


# ---------------------------------------------------------------- 协议编码

def xor_checksum(payload: str) -> int:
    """payload 为 '$' 与 '*' 之间的 ASCII 串，逐字节异或。"""
    value = 0
    for byte in payload.encode("ascii"):
        value ^= byte
    return value


def build_frame(seq: int, hand: bool, points) -> bytes:
    """points: 21 个 (x, y) 整数，范围 0..1000。返回一整行（含换行）。"""
    fields = [str(seq), "1" if hand else "0"]
    for x, y in points:
        fields.append(str(x))
        fields.append(str(y))
    payload = ",".join(fields)
    return ("${}*{:02X}\n".format(payload, xor_checksum(payload))).encode("ascii")


def to_square_coords(landmarks, width: int, height: int):
    """把 MediaPipe 的 0..1 归一化坐标转成“以长边为 1000”的等比坐标。

    MediaPipe 的 x 按图像宽度归一化、y 按高度归一化，直接用会让距离在横竖方向上
    被不同程度拉伸（4:3 时 y 方向被压缩 25%）。这里统一除以长边，得到无畸变坐标，
    且数值天然落在 0..1000，正好塞进 ESP32 的协议范围。
    """
    long_side = max(width, height)
    scale_x = MAX_COORD * width / long_side
    scale_y = MAX_COORD * height / long_side
    out = []
    for lm in landmarks:
        x = int(round(lm.x * scale_x))
        y = int(round(lm.y * scale_y))
        out.append((min(max(x, 0), MAX_COORD), min(max(y, 0), MAX_COORD)))
    return out


# ---------------------------------------------------------------- 手势预览
# 这段是“照着 ESP32 固件抄一份同样的算法”，只用来在电脑窗口里提前看到结论。
# 真正执行指令的仍然是 ESP32（它回的 ACK 才算数）；这里的结论是给你自己看的预览。

PALM_MIN_SIZE = 40          # 与固件一致：掌宽小于这个值就认为手太远，丢弃
EXTEND_RATIO = 1.08         # 与固件一致：指尖到腕 > 指根到腕 × 1.08 才算伸直


def estimate_gesture(points):
    """返回 (中文名, 伸直的手指数, 掌宽)；手太小/没有手时返回 None。"""
    def dist(a, b):
        return ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2) ** 0.5

    if len(points) < LANDMARK_COUNT:
        return None
    palm = dist(points[0], points[9])            # 0=腕, 9=中指根
    if palm < PALM_MIN_SIZE:
        return None
    pairs = ((8, 6), (12, 10), (16, 14), (20, 18))   # (指尖, 指根)
    n = sum(1 for tip, root in pairs
            if dist(points[0], points[tip]) > dist(points[0], points[root]) * EXTEND_RATIO)
    if n >= 4:
        name = "五指张开"
    elif n <= 1:
        name = "握拳"
    else:
        name = "过渡中"
    return name, n, int(palm)


# ---------------------------------------------------------------- 合成手型
# 没有摄像头/没有手时，用这两组固定关键点直接喂给 ESP32，验证“判定 + 指令”这一段。
# 坐标约定与真实数据完全一致：以画面长边为 1000、y 向下。
# 已按固件规则验算：
#   掌宽 palm = dist(0,9)；手指伸直 = dist(0,tip) > dist(0,pip) * 1.08
#   OPEN_HAND -> 4 指伸直 -> fingers4=4 -> “五指张开”
#   FIST_HAND -> 4 指蜷曲 -> fingers4=0 -> “握拳”

_HAND_OPEN = [
    (500, 800),                                                   # 0  腕
    (430, 785), (360, 735), (315, 685), (245, 625),               # 1-4 拇指
    (430, 570), (420, 470), (415, 390), (410, 310),               # 5-8 食指
    (500, 560), (500, 455), (500, 370), (500, 285),               # 9-12 中指
    (570, 570), (580, 470), (585, 390), (590, 310),               # 13-16 无名指
    (635, 600), (645, 510), (650, 445), (655, 380),               # 17-20 小指
]

_HAND_FIST = [
    (500, 800),                                                   # 0  腕
    (430, 790), (370, 770), (400, 745), (430, 720),               # 1-4 拇指（收拢）
    (430, 600), (425, 520), (455, 585), (470, 640),               # 5-8 食指（蜷曲）
    (500, 590), (495, 510), (520, 575), (530, 630),               # 9-12 中指
    (570, 600), (575, 520), (590, 585), (600, 640),               # 13-16 无名指
    (635, 625), (640, 550), (650, 600), (660, 645),               # 17-20 小指
]

SYNTHETIC = {"open": _HAND_OPEN, "fist": _HAND_FIST}


def synthetic_points(kind: str):
    """kind: 'open' 或 'fist'。"""
    return list(SYNTHETIC[kind])


# ---------------------------------------------------------------- 串口

class Link:
    """串口连接 + 自动重连 + 接收 ESP32 回执。

    串口拔掉、板子复位都会让 write 抛异常；这里不退出程序，每 2 秒重试一次，
    保证演示过程中插拔线不会把程序搞挂。
    """

    def __init__(self, port: str, baud: int):
        self.port = port
        self.baud = baud
        self.ser = None
        self.ack = ""
        self.last_try = 0.0
        self.broken = 0
        self._open()

    def _open(self):
        try:
            import serial
            self.ser = serial.Serial(self.port, self.baud, timeout=0, write_timeout=0.2)
            self.ser.reset_input_buffer()
            print("[串口] 已连接 {} @ {}".format(self.port, self.baud))
            return True
        except Exception as exc:                      # noqa: BLE001 - 演示程序，打印原因即可
            self.ser = None
            print("[串口] 打开 {} 失败：{}".format(self.port, exc))
            return False

    def send(self, data: bytes) -> bool:
        if self.ser is None:
            if time.time() - self.last_try < 2.0:
                return False
            self.last_try = time.time()
            if not self._open():
                return False
        try:
            self.ser.write(data)
            return True
        except Exception as exc:                      # noqa: BLE001
            print("[串口] 写入失败：{}（2 秒后重连）".format(exc))
            try:
                self.ser.close()
            except Exception:                         # noqa: BLE001
                pass
            self.ser = None
            self.last_try = time.time()
            return False

    def poll(self):
        """非阻塞读取 ESP32 的输出；只记 ACK 和日志行，返回最新一行。"""
        if self.ser is None:
            return ""
        try:
            if not self.ser.in_waiting:
                return ""
            raw = self.ser.readline()
        except Exception:                             # noqa: BLE001
            return ""
        if not raw:
            return ""
        line = raw.decode("utf-8", errors="replace").strip()
        if line.startswith("ACK,"):
            self.ack = line[4:]
        return line

    def close(self):
        if self.ser is not None:
            try:
                self.ser.close()
            except Exception:                         # noqa: BLE001
                pass
            self.ser = None


# ---------------------------------------------------------------- 摄像头

def diagnose_access():
    """逐个摄像头试着打开一次，把“到底为什么打不开”说清楚。

    OpenCV 的报错很泛（`can't be used to capture by index`），看不出是没权限还是被占用。
    这里用 DirectShow 直接开设备，能拿到真正的错误码：
      -2147024891 = 0x80070005 = 拒绝访问 → Windows 隐私设置 / 安全软件（如电脑管家的“摄像头保护”）拦的
      其它错误 = 设备被别的程序占用，或驱动异常
    """
    try:
        from pygrabber.dshow_graph import FilterGraph
    except Exception:                                 # noqa: BLE001
        return None
    try:
        names = list(FilterGraph().get_input_devices())
    except Exception as exc:                          # noqa: BLE001
        print("[自检] DirectShow 枚举失败：{}".format(exc))
        return None

    denied, busy, usable = [], [], []
    for idx, name in enumerate(names):
        try:
            FilterGraph().add_video_input_device(idx)
            usable.append(name)
        except Exception as exc:                      # noqa: BLE001
            text = str(exc)
            if "-2147024891" in text or "拒绝访问" in text:
                denied.append(name)
            else:
                busy.append((name, text[:60]))
    return names, denied, busy, usable


def print_access_report():
    result = diagnose_access()
    if result is None:
        print("[自检] 没有 pygrabber，跳过权限自检（pip install pygrabber 可启用）")
        return
    names, denied, busy, usable = result
    print("[自检] 系统共 {} 个摄像头/虚拟摄像头".format(len(names)))
    if usable:
        print("[自检] 能直接打开：{}".format("、".join(repr(n) for n in usable)))
    if denied:
        print("[自检] 被“拒绝访问”的：{}".format("、".join(repr(n) for n in denied)))
        print("[自检]     这是 Windows 或安全软件拦的，不是你程序写错了。依次处理：")
        print("[自检]     ① 关掉小米电脑管家/360/火绒等安全软件的“摄像头保护”“隐私保护”，最好直接退出")
        print("[自检]     ② 设置 → 隐私和安全性 → 相机：打开“相机访问”，再打开“让桌面应用访问相机”")
        print("[自检]     ③ 右下角托盘看看有没有弹过“是否允许某程序使用摄像头”的提示，选允许")
        print("[自检]     ④ 如果“以管理员身份运行”就能打开、普通双击不行，说明本机把摄像头权限压到了管理员；"
              "直接用 1_只识别.bat / 0_检查摄像头.bat（它们会自动申请管理员）")
    for name, text in busy:
        print("[自检] 打不开但没被拒：{!r} → {}".format(name, text))
    if denied and not usable:
        print("[自检] 结论：当前登录用户没有任何程序能打开摄像头，先把上面的 ①② 处理掉再跑。")


    try:
        from serial.tools import list_ports as lp
    except ImportError:
        print("未安装 pyserial，先执行：pip install -r requirements.txt")
        return
    ports = list(lp.comports())
    if not ports:
        print("没有发现串口设备。检查 USB 线是否插好、CP210x 驱动是否安装。")
        return
    for p in ports:
        print("{}  {}  [{}]".format(p.device, p.description, p.hwid))


def camera_names():
    """用 DirectShow 枚举摄像头名字（需要 pygrabber，可选依赖）。"""
    try:
        from pygrabber.dshow_graph import FilterGraph
    except Exception:                                 # noqa: BLE001 - 没装就算了
        return None
    try:
        return list(FilterGraph().get_input_devices())
    except Exception:                                 # noqa: BLE001
        return None


VIRTUAL_HINTS = ("obs", "virtual", "webcastmate", "manycam", "xsplit", "虚拟")
CHOICE_FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "camera_choice.txt")
PICK_BOARD = os.path.join(os.path.dirname(os.path.abspath(__file__)), "pick_board.jpg")


def is_virtual_name(name):
    """纯软件摄像头（OBS 之类）没有真实画面，自动选择时要往后排。"""
    low = (name or "").lower()
    return any(hint in low for hint in VIRTUAL_HINTS)


def load_camera_choice():
    """读上次选好的摄像头编号（camera_choice.txt）。"""
    try:
        with open(CHOICE_FILE, "r", encoding="utf-8") as fp:
            return int(fp.read().strip().splitlines()[0])
    except Exception:                                 # noqa: BLE001 - 没有就返回 None
        return None


def save_camera_choice(index, name):
    try:
        with open(CHOICE_FILE, "w", encoding="utf-8") as fp:
            fp.write("{}\n{}\n".format(index, name))
    except Exception:                                 # noqa: BLE001
        pass


def preview_camera(cv2, index, width, height, backend="auto", seconds=30):
    """实时看一眼某个编号的画面，用来确认“这个编号到底是哪个摄像头”。按 q 退出。"""
    cap, frame, info = open_camera(cv2, index, width, height, backend)
    if cap is None:
        print("[预览] 编号 {} 打不开：{}".format(index, info))
        print_access_report()
        return 1
    h, w = frame.shape[:2]
    print("[预览] 编号 {} 已打开：{}，{}x{}".format(index, info, w, h))
    print("[预览] 窗口里是你自己的手 → 就用这个编号；是 OBS/黑屏 → 换一个编号。按 q 退出。")
    deadline = time.time() + seconds
    while time.time() < deadline:
        ok, frame = cap.read()
        if not ok:
            print("[预览] 读不到画面了")
            break
        cv2.imshow("camera {} - press q".format(index), frame)
        if cv2.waitKey(1) & 0xFF in (ord("q"), 27):
            break
    cap.release()
    cv2.destroyAllWindows()
    return 0


def imwrite_unicode(cv2, path, img, quality=95):
    """cv2.imwrite 遇到中文路径会静默失败，这里先编码再自己写文件。"""
    ext = os.path.splitext(path)[1].lower() or ".jpg"
    if ext in (".jpg", ".jpeg"):
        params = [cv2.IMWRITE_JPEG_QUALITY, quality]
    else:
        params = []
    try:
        ok, buf = cv2.imencode(ext, img, params)
        if not ok:
            return False
        with open(path, "wb") as fp:
            fp.write(buf.tobytes())
        return True
    except Exception:                                 # noqa: BLE001
        return False


def imread_unicode(cv2, path):
    """cv2.imread 同样不支持中文路径，用 numpy 读字节再解码。"""
    try:
        import numpy as np
        data = np.fromfile(path, dtype=np.uint8)
        if data.size == 0:
            return None
        return cv2.imdecode(data, cv2.IMREAD_COLOR)
    except Exception:                                 # noqa: BLE001
        return None


def _write_pick_board(cv2, tiles, path):
    """把每台摄像头抓到的第一帧拼成一张总览图，肉眼一看就知道哪个编号是自己。"""
    if not tiles:
        return None
    tw, th = 320, 240
    cols = min(3, len(tiles))
    rows = (len(tiles) + cols - 1) // cols
    import numpy as np
    board = np.full((rows * (th + 34), cols * tw, 3), 30, dtype=np.uint8)
    for i, (idx, name, frame) in enumerate(tiles):
        r, c = divmod(i, cols)
        x, y = c * tw, r * (th + 34)
        try:
            small = cv2.resize(frame, (tw, th))
        except Exception:                             # noqa: BLE001
            continue
        board[y:y + th, x:x + tw] = small
        cv2.putText(board, "idx {}".format(idx), (x + 8, y + th + 24),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 255, 0), 2)
        short = name if len(name) <= 22 else name[:21] + "…"
        cv2.putText(board, short.encode("ascii", "replace").decode("ascii"),
                    (x + 100, y + th + 24), cv2.FONT_HERSHEY_SIMPLEX, 0.5,
                    (200, 200, 200), 1)
    if not imwrite_unicode(cv2, path, board):
        return None
    return path


def advance_preview(preview, state):
    """预览防抖：连续 CONFIRM_FRAMES 帧同一结论才确认，和固件的行为一致。

    state = [pending, count, confirmed]；preview = estimate_gesture() 的结果或 None。
    返回新的 state（不改原列表，避免调用方踩坑）。
    """
    pending, count, confirmed = state
    if preview is None:
        return ["", 0, ""]
    name = preview[0]
    if name == pending:
        count += 1
        if count == CONFIRM_FRAMES and name != confirmed:
            confirmed = name
            print("[预览] {}（伸指 {}，掌宽 {}）".format(*preview))
    else:
        pending, count = name, 1
    return [pending, count, confirmed]


def pick_camera(cv2, width, height, backend="auto"):
    """把系统里的摄像头列成带编号的清单，让你自己挑一个，并记住这个选择。

    编号就是 OpenCV 的索引（也就是 --camera 后面要填的数字），所以以后再想手写命令也知道填几。
    """
    names = camera_names() or []
    saved = load_camera_choice()
    total = max(len(names) + 1, 9)
    print()
    print("[选摄像头] 逐个试一遍，请稍等……")
    rows, tiles = [], []
    for idx in range(total):
        cap, frame, info = open_camera(cv2, idx, width, height, backend)
        size = None
        if cap is not None:
            h, w = frame.shape[:2]
            size = "{}x{}".format(w, h)
            tiles.append((idx, names[idx] if idx < len(names) else "?", frame))
            cap.release()
        rows.append((idx, names[idx] if idx < len(names) else "（没给名字）",
                     cap is not None, info, size))
    print()
    print("  ===== 能直接用的摄像头（挑一个记住编号） =====")
    if tiles:
        for idx, name, ok, _info, size in rows:
            if ok:
                mark = "  ★虚拟(没有真实画面)" if is_virtual_name(name) else ""
                print("   编号 {:<3} {}  {!r}{}".format(idx, size, name, mark))
    else:
        print("   （一个都没有）")
    bad = [r for r in rows if not r[2]]
    if bad:
        print()
        print("  ===== 打不开的（暂时用不了） =====")
        for idx, name, ok, _info, size in bad:
            print("   编号 {:<3} {!r}".format(idx, name))
    print()

    board = _write_pick_board(cv2, tiles, PICK_BOARD)
    if board:
        print("[选摄像头] 上面每台都截了一张图，拼成总览：")
        print("           {}".format(board))
        print("[选摄像头] 打开这张图：哪一格是你的手/你的桌面，就选那一格的编号。")
        print("[选摄像头] （用系统“照片”打开就行；这一格下面写着 idx N）")
        print()

    usable = [r for r in rows if r[2]]
    real = [r for r in usable if not is_virtual_name(r[1])]
    if not usable:
        print("[选摄像头] 一台都开不了，先解决权限问题（见 README §10.1）。")
        print_access_report()
        return None
    if not real:
        print("[选摄像头] 只有虚拟摄像头能开：画面里不会有你的手，先解决权限问题（见 README §10.1）。")

    auto = real[0][0] if real else usable[0][0]
    if saved is not None:
        tip = "直接回车 = 用上次的 {}，输入 a = 自动".format(saved)
    else:
        tip = "直接回车 = 自动（{}），输入 a = 自动".format(auto)

    while True:
        try:
            text = input("[选摄像头] 输入编号（{}）：".format(tip)).strip()
        except (EOFError, KeyboardInterrupt):
            print()
            return None
        if text == "":
            chosen = next((r for r in rows if r[0] == saved and r[2]), None) if saved is not None else None
            if chosen is None:
                chosen = next(r for r in rows if r[0] == auto)
                if saved is not None:
                    print("  上次选的 {} 这次用不了，改用编号 {}。".format(saved, auto))
            break
        if text.lower() == "a":
            chosen = next(r for r in rows if r[0] == auto)
            break
        if text.isdigit():
            chosen = next((r for r in rows if r[0] == int(text)), None)
            if chosen is None:
                print("  没有编号 {}，请重新输入。".format(text))
                continue
            if not chosen[2]:
                print("  编号 {} 打不开（{}）。换一个；若所有硬件摄像头都“打不开”，"
                      "按 README §10.1 处理后重试。".format(text, chosen[3]))
                continue
            break
        print("  请输入数字编号，或直接回车。")

    save_camera_choice(chosen[0], chosen[1])
    print("[选摄像头] 已选用编号 {}：{!r}{}".format(
        chosen[0], chosen[1],
        "  ← 虚拟摄像头，画面里不会有手" if is_virtual_name(chosen[1]) else ""))
    print("[选摄像头] 已记住，下次直接回车就用它。")
    return chosen[0]


def _backend_order(cv2, backend: str):
    table = {
        "auto": [cv2.CAP_DSHOW, cv2.CAP_MSMF, cv2.CAP_ANY],
        "dshow": [cv2.CAP_DSHOW],
        "msmf": [cv2.CAP_MSMF],
        "any": [cv2.CAP_ANY],
    }
    return table.get(backend, table["auto"])


def _backend_name(cv2, be):
    return {cv2.CAP_DSHOW: "DSHOW", cv2.CAP_MSMF: "MSMF", cv2.CAP_ANY: "ANY"}.get(be, str(be))


def open_camera(cv2, index: int, width: int, height: int, backend: str = "auto"):
    """按后端顺序尝试打开摄像头，返回 (cap, first_frame, 后端名) 或 (None, None, 错误说明)。

    两个坑：
      1) Windows 上必须显式指定 DSHOW/MSMF，默认后端经常打不开 UVC 模块；
      2) 本任务的 CAM12 这类模块常常只出 MJPEG，不设 fourcc 会掉到 5 fps / 320x240。
    """
    last = "未知原因"
    for be in _backend_order(cv2, backend):
        cap = None
        try:
            cap = cv2.VideoCapture(index) if be == cv2.CAP_ANY else cv2.VideoCapture(index, be)
            if not cap.isOpened():
                last = "{} 打不开索引 {}".format(_backend_name(cv2, be), index)
                cap.release()
                continue
            try:
                cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))
            except Exception:                         # noqa: BLE001
                pass
            cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
            cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
            cap.set(cv2.CAP_PROP_FPS, 30)
            ok, frame = cap.read()
            if ok and frame is not None and getattr(frame, "size", 0) > 0:
                return cap, frame, _backend_name(cv2, be)
            last = "{} 已打开但读不到画面（被别的软件占用？）".format(_backend_name(cv2, be))
            cap.release()
        except Exception as exc:                      # noqa: BLE001
            last = "{} 异常：{}".format(_backend_name(cv2, be), exc)
            if cap is not None:
                try:
                    cap.release()
                except Exception:                     # noqa: BLE001
                    pass
    return None, None, last


def list_cameras(cv2):
    names = camera_names()
    if names is None:
        print("[摄像头] 没装 pygrabber，跳过“按名字枚举”（不影响后面的索引探测）")
    else:
        print("[摄像头] DirectShow 枚举到 {} 个设备：".format(len(names)))
        for i, name in enumerate(names):
            print("  [名字序 {}] {!r}".format(i, name))
        print("  提示：名字序与 OpenCV 索引不一定一致，以下面探测结果为准。")

    print("[摄像头] 逐一探测 OpenCV 索引 0..5：")
    found = []
    for idx in range(6):
        cap, frame, info = open_camera(cv2, idx, 640, 480, "auto")
        if cap is not None:
            h, w = frame.shape[:2]
            print("  idx {}  OK  {}  {}x{}".format(idx, info, w, h))
            found.append((idx, w, h))
            cap.release()
        else:
            print("  idx {}  --  {}".format(idx, info))
    if found:
        print("[摄像头] 可用索引：{}".format(", ".join(str(i) for i, _, _ in found)))
    else:
        print("[摄像头] 一个都打不开。依次检查："
              "①被会议/微信/相机 App 占用；②USB 线是充电线；③换 USB 口；"
              "④设备管理器的“摄像头”里是否有黄叹号")
    if len(found) < 6:
        print()
        print_access_report()


# ---------------------------------------------------------------- 主流程

def parse_args():
    parser = argparse.ArgumentParser(description="任务C：摄像头手势识别 PC 端桥接")
    parser.add_argument("--port", default="", help="ESP32 串口，例如 COM13；留空则不发串口")
    parser.add_argument("--baud", type=int, default=115200, help="与固件 SERIAL_BAUD 一致")
    parser.add_argument("--camera", type=int, default=None,
                        help="摄像头索引；不填就用上次选好的，没有就自动跳虚拟摄像头")
    parser.add_argument("--pick", action="store_true",
                        help="先列出所有摄像头让你输入编号挑选，并记住这个选择")
    parser.add_argument("--preview", type=int, default=None, metavar="编号",
                        help="实时看一眼某个编号的摄像头画面（确认它是哪一个）")
    parser.add_argument("--backend", default="auto", choices=["auto", "dshow", "msmf", "any"],
                        help="摄像头后端，默认 auto（DSHOW -> MSMF -> 默认）")
    parser.add_argument("--width", type=int, default=640)
    parser.add_argument("--height", type=int, default=480)
    parser.add_argument("--hz", type=float, default=12.0, help="向 ESP32 发帧的上限频率")
    parser.add_argument("--model-complexity", type=int, default=0, choices=[0, 1],
                        help="0=精简模型（快），1=完整模型（准）")
    parser.add_argument("--no-mirror", action="store_true", help="不做左右镜像（默认镜像，像照镜子）")
    parser.add_argument("--no-show", action="store_true",
                        help="不开画面窗口，只在命令行打印结论（默认会开窗口）")
    parser.add_argument("--save", default="", help="把带关键点的画面存到该目录（约 1 张/秒）")
    parser.add_argument("--still", default="", help="对一张图片做识别（不需要摄像头）")
    parser.add_argument("--video", default="", help="对一个视频文件做识别（不需要摄像头）")
    parser.add_argument("--replay", default="", choices=["open", "fist", "cycle"],
                        help="不接摄像头，直接发合成关键点给 ESP32（验证判定+指令）")
    parser.add_argument("--list-ports", action="store_true", help="只列出串口后退出")
    parser.add_argument("--list-cameras", action="store_true", help="列出摄像头后退出")
    parser.add_argument("--verbose", action="store_true",
                        help="保留 OpenCV 自己的底层告警，用于排查驱动问题")
    return parser.parse_args()


def run_still(args, cv2, mp):
    """对单张图片做识别：既能离线验证模型，也能直接给 ESP32 发一帧。"""
    path = args.still
    img = imread_unicode(cv2, path)
    if img is None:
        print("[图片] 读不到 {}（路径含中文/空格请加引号）".format(path))
        return 1
    rgb = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
    rgb.flags.writeable = False
    with mp.solutions.hands.Hands(
        static_image_mode=True,
        max_num_hands=1,
        model_complexity=args.model_complexity,
        min_detection_confidence=0.5,
    ) as hands:
        result = hands.process(rgb)
    rgb.flags.writeable = True

    h, w = img.shape[:2]
    if not result.multi_hand_landmarks:
        print("[图片] {}x{}：没检测到手".format(w, h))
        return 2

    landmarks = result.multi_hand_landmarks[0]
    points = to_square_coords(landmarks.landmark, w, h)
    frame_bytes = build_frame(1, True, points)
    print("[图片] {}x{}：检测到 1 只手，协议帧 {} 字节".format(w, h, len(frame_bytes)))
    print("       {}".format(frame_bytes.decode("ascii").strip()[:80] + " ..."))

    if args.save:
        os.makedirs(args.save, exist_ok=True)
        mp.solutions.drawing_utils.draw_landmarks(
            img, landmarks, mp.solutions.hands.HAND_CONNECTIONS)
        out = os.path.join(args.save, "still_result.jpg")
        if imwrite_unicode(cv2, out, img):
            print("[图片] 关键点图已保存 {}".format(out))
        else:
            print("[图片] 关键点图保存失败：{}".format(out))

    if args.port:
        link = Link(args.port, args.baud)
        for _ in range(10):                           # 重复发 10 帧，让固件的 5 帧防抖能确认
            link.send(frame_bytes)
            time.sleep(0.08)
        time.sleep(0.3)
        for _ in range(20):
            if link.ack:
                break
            link.poll()
            time.sleep(0.05)
        print("[串口] ESP32 回执：{}".format(link.ack or "（没收到，检查接线/波特率/固件是否在跑）"))
        link.close()
    return 0


def run_replay(args):
    """不接摄像头，把合成关键点当真人手发给 ESP32。

    用途：单独验证“ESP32 判定 + 指令 + ACK”这条链路，
    即使摄像头/模型都没接好，也能证明固件那半边是对的。
    """
    link = Link(args.port, args.baud) if args.port else None
    if link is None:
        print("[回放] 没给 --port，只打印协议帧，不发串口")
    period = 1.0 / max(args.hz, 1.0)
    order = ["open", "fist"] if args.replay == "cycle" else [args.replay]
    seq = 0
    last_change = time.time()
    index = 0
    print("[回放] 模式 {}，{} Hz，Ctrl+C 退出".format(args.replay, args.hz))
    try:
        while True:
            points = synthetic_points(order[index])
            seq = (seq + 1) & 0xFFFF
            data = build_frame(seq, True, points)
            if link is not None:
                link.send(data)
                for _ in range(2):
                    line = link.poll()
                    if not line:
                        break
                    if not line.startswith("#"):
                        print("  ESP32> {}".format(line))
            else:
                print(data.decode("ascii").strip()[:70] + " ...")

            # cycle 模式每 2 秒换一次手型：足够让 5 帧防抖确认
            if len(order) > 1 and time.time() - last_change > 2.0:
                index = (index + 1) % len(order)
                last_change = time.time()
                print("[回放] 切成 {}".format(order[index]))
            time.sleep(period)
    except KeyboardInterrupt:
        pass
    finally:
        if link is not None:
            link.close()
        print("\n[回放] 共发送 {} 帧".format(seq))
    return 0


def run_video(args, cv2, mp):
    """读一个视频文件（手机拍的、录屏的都行），跑和摄像头完全一样的识别链路。

    摄像头被系统拒绝时用这个：不需要任何摄像头权限。
      python gesture_bridge.py --video hand.mp4
      python gesture_bridge.py --video hand.mp4 --port COM13      # 边放边发给 ESP32
    """
    path = args.video
    cap = cv2.VideoCapture(path)
    if not cap.isOpened():
        print("[视频] 打不开 {}（路径含中文/空格请加引号）".format(path))
        return 1

    fps = cap.get(cv2.CAP_PROP_FPS) or 25.0
    total = int(cap.get(cv2.CAP_PROP_FRAME_COUNT) or 0)
    print("[视频] {}  约 {:.1f} fps，{} 帧".format(path, fps, total if total else -1))

    link = Link(args.port, args.baud) if args.port else None
    step = max(1, int(round(fps / max(args.hz, 1))))   # 按 --hz 抽帧，别每帧都推理
    pending, count, confirmed = None, 0, None
    stats = {}
    saved = 0
    index = 0
    seq = 0

    with mp.solutions.hands.Hands(
        static_image_mode=False,
        max_num_hands=1,
        model_complexity=args.model_complexity,
        min_detection_confidence=0.6,
        min_tracking_confidence=0.6,
    ) as hands:
        while True:
            ok, frame = cap.read()
            if not ok:
                break
            if index % step:
                index += 1
                continue
            index += 1

            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            rgb.flags.writeable = False
            result = hands.process(rgb)
            rgb.flags.writeable = True
            if not result.multi_hand_landmarks:
                continue

            h, w = frame.shape[:2]
            points = to_square_coords(result.multi_hand_landmarks[0].landmark, w, h)
            name, fingers, palm = estimate_gesture(points)
            stats[name] = stats.get(name, 0) + 1

            if name == pending:
                count += 1
            else:
                pending, count = name, 1
            if count >= 5 and name in ("五指张开", "握拳") and name != confirmed:
                confirmed = name
                seq += 1
                t = index / fps
                print("[视频] {:6.2f}s  →  {}（伸直 {} 指，掌宽 {}）".format(t, name, fingers, palm))
                if args.save and saved < 20:
                    os.makedirs(args.save, exist_ok=True)
                    out = os.path.join(args.save, "video_{:02d}_{}.jpg".format(saved, name))
                    cv2.putText(frame, "OPEN" if name == "五指张开" else "FIST",
                                (16, h - 22), cv2.FONT_HERSHEY_SIMPLEX, 1.5,
                                (0, 255, 0) if name == "五指张开" else (0, 0, 255), 3)
                    if imwrite_unicode(cv2, out, frame):
                        saved += 1
                    else:
                        print("[视频] 截图保存失败：{}".format(out))
                if link is not None:
                    frame_bytes = build_frame(seq, name == "五指张开", points)
                    for _ in range(8):                 # 补几帧，跨越固件的 5 帧确认窗口
                        link.send(frame_bytes)
                        time.sleep(0.03)
                    for _ in range(30):
                        if link.ack:
                            break
                        link.poll()
                        time.sleep(0.05)
                    print("[串口] ESP32 回执：{}".format(link.ack or "（没收到）"))

    cap.release()
    if link is not None:
        link.close()
    if not stats:
        print("[视频] 一帧都没检测到手：确认画面里手完整、别太暗、离镜头 40~80 厘米")
        return 2
    print("[视频] 统计：" + "，".join("{} {} 帧".format(k, v) for k, v in stats.items()))
    if confirmed is None:
        print("[视频] 没出现连续 5 帧稳定的手势，可把镜头拉近一点或换成 --still 单图试")
    return 0


def main():
    args = parse_args()
    if args.list_ports:
        list_ports()
        return 0

    # 关掉 OpenCV 自己的红色告警（探测每一路摄像头都会刷一堆 WARN，新手会被吓到）。
    # 必须在 import cv2 之前设环境变量才生效；要排查底层问题就加 --verbose。
    if not args.verbose:
        os.environ.setdefault("OPENCV_LOG_LEVEL", "SILENT")
        os.environ.setdefault("OPENCV_VIDEOIO_DEBUG", "0")

    try:
        import cv2
    except ImportError:
        print("缺少 opencv，请先执行：pip install -r requirements.txt")
        return 1

    try:
        cv2.utils.logging.setLogLevel(cv2.utils.logging.LOG_LEVEL_SILENT)
    except Exception:                                 # noqa: BLE001
        pass

    if args.list_cameras:
        list_cameras(cv2)
        return 0

    if args.preview is not None:
        return preview_camera(cv2, args.preview, args.width, args.height, args.backend)

    if args.pick:
        chosen = pick_camera(cv2, args.width, args.height, args.backend)
        if chosen is None:
            return 1
        args.camera = chosen

    if args.replay:
        return run_replay(args)

    try:
        import mediapipe as mp
    except ImportError:
        print("缺少 mediapipe，请先执行：pip install -r requirements.txt")
        print("注意：mediapipe 目前只提供 Python 3.10~3.12 的安装包，3.13 会装不上。")
        return 1

    if args.still:
        return run_still(args, cv2, mp)

    if args.video:
        return run_video(args, cv2, mp)

    link = Link(args.port, args.baud) if args.port else None
    if link is None:
        print("[串口] 未指定 --port：只做识别，不发送到 ESP32（用于先验证摄像头和模型）")

    if args.camera is None:
        remembered = load_camera_choice()
        if remembered is not None:
            print("[摄像头] 用上次选好的编号 {}（想换就重跑 1_只识别.bat 重新选）".format(remembered))
            args.camera = remembered

    if args.camera is None:
        print("[摄像头] 自动选择：跳过虚拟摄像头，从索引 0 试到 7 ……")
        names = camera_names() or []
        cap, first, info = None, None, ""
        fallback = None
        for idx in range(8):
            cand, cand_first, cand_info = open_camera(
                cv2, idx, args.width, args.height, args.backend)
            if cand is None:
                print("  idx {} 没成功：{}".format(idx, cand_info))
                continue
            name = names[idx] if idx < len(names) else ""
            if is_virtual_name(name):
                print("  idx {} 能开但是虚拟摄像头（{!r}），先跳过".format(idx, name))
                if fallback is None:
                    fallback = (idx, cand, cand_first, name)
                else:
                    cand.release()
                continue
            cap, first, info = cand, cand_first, "索引 {}（{!r}）".format(idx, name)
            print("[摄像头] 自动选中 {}".format(info))
            break
        if cap is None and fallback is not None:
            idx, cap, first, name = fallback
            info = "索引 {}（{!r}）".format(idx, name)
            print("[摄像头] 只有虚拟摄像头能开，先用它凑合：{}".format(info))
            print("[摄像头] 画面里不会有你的手——按 README §10.1 解决摄像头权限后再来")
    else:
        cap, first, info = open_camera(cv2, args.camera, args.width, args.height, args.backend)

    if cap is None:
        print("[摄像头] 打不开：{}".format(info))
        names = camera_names()
        if names:
            print("[摄像头] 系统里的摄像头：")
            for i, name in enumerate(names):
                print("  [名字序 {}] {!r}".format(i, name))
            print("[摄像头] 试试 --camera 1 / --camera 2，或用 --list-cameras 看哪个索引能开")
        else:
            print("[摄像头] 先跑 --list-cameras 看有哪些设备；再检查是否被会议软件占用")
        print()
        print_access_report()
        if link is not None:
            link.close()
        return 1

    height, width = first.shape[:2]
    if (width, height) != (args.width, args.height):
        print("[摄像头] 实际分辨率 {}x{}（请求 {}x{}）".format(
            width, height, args.width, args.height))

    mp_hands = mp.solutions.hands
    mp_draw = mp.solutions.drawing_utils
    hands = mp_hands.Hands(
        static_image_mode=False,
        max_num_hands=1,
        model_complexity=args.model_complexity,
        min_detection_confidence=0.6,
        min_tracking_confidence=0.6,
    )

    if args.save:
        os.makedirs(args.save, exist_ok=True)

    show = not args.no_show
    print("[就绪] 后端 {}，画面 {}x{}，发送上限 {} Hz。按 q 或 Ctrl+C 退出。".format(
        info, width, height, args.hz))
    print("[提示] 手离镜头 40~80 cm、手掌正对镜头；张开与握拳之间停留约 0.5 秒。")

    period = 1.0 / max(args.hz, 1.0)
    seq = 0
    last_send = 0.0
    last_save = 0.0
    saved = 0
    zero_points = [(0, 0)] * LANDMARK_COUNT
    preview_state = ["", 0, ""]
    mirror_confirmed = ""
    fps_t0, fps_n, fps = time.time(), 0, 0.0
    frame = first

    try:
        while True:
            if frame is None:
                ok, frame = cap.read()
                if not ok:
                    print("[摄像头] 读帧失败，1 秒后重试")
                    time.sleep(1.0)
                    continue
            current, frame = frame, None
            if not args.no_mirror:
                current = cv2.flip(current, 1)        # 镜像：抬右手，画面里也在右边
            rgb = cv2.cvtColor(current, cv2.COLOR_BGR2RGB)
            rgb.flags.writeable = False
            result = hands.process(rgb)
            rgb.flags.writeable = True

            hand = False
            points = zero_points
            if result.multi_hand_landmarks:
                hand = True
                landmarks = result.multi_hand_landmarks[0]
                points = to_square_coords(landmarks.landmark, width, height)

            # 预览：连续 CONFIRM_FRAMES 帧同一结论才更新，和固件的防抖一致
            preview = estimate_gesture(points) if hand else None
            preview_state = advance_preview(preview, preview_state)
            mirror_confirmed = preview_state[2]

            # 画面底部大字：这就是“我的程序认出这个手势了”的最直观证据
            # 注意：OpenCV 自带的字库只有英文，写中文会变成一串问号，所以这里用英文短标签，
            #       中文结论打在命令行里（终端能正常显示中文）。
            if mirror_confirmed:
                ascii_label = {"五指张开": "OPEN 5", "握拳": "FIST"}.get(mirror_confirmed, "...")
                color = (0, 255, 0) if mirror_confirmed == "五指张开" else (0, 0, 255)
                cv2.putText(current, ascii_label, (16, height - 22),
                            cv2.FONT_HERSHEY_SIMPLEX, 1.5, color, 3)

            now = time.time()
            sent = False
            if now - last_send >= period:
                last_send = now
                seq = (seq + 1) & 0xFFFF
                data = build_frame(seq, hand, points)
                if link is not None:
                    sent = link.send(data)
                else:
                    sent = True
                    # 没有板子时打印前 60 字节，确认数据格式；避免刷屏
                    if seq % 16 == 1:
                        print(data.decode("ascii").strip()[:60] + " ...")

            if link is not None:
                for _ in range(4):                    # 每轮最多读 4 行，避免卡住画面
                    if not link.poll():
                        break

            if result.multi_hand_landmarks:
                mp_draw.draw_landmarks(current, result.multi_hand_landmarks[0],
                                       mp_hands.HAND_CONNECTIONS,
                                       mp_draw.DrawingSpec(color=(0, 255, 0), thickness=2,
                                                          circle_radius=3),
                                       mp_draw.DrawingSpec(color=(0, 200, 255), thickness=2))

            if args.save and now - last_save >= 1.0 and saved < 300:
                last_save = now
                saved += 1
                imwrite_unicode(cv2, os.path.join(args.save, "frame_{:04d}.jpg".format(saved)), current)

            if show:
                fps_n += 1
                if now - fps_t0 >= 1.0:
                    fps = fps_n / (now - fps_t0)
                    fps_n, fps_t0 = 0, time.time()
                status = "SEND" if sent else "WAIT"
                ack = link.ack if link is not None else "-"
                cv2.putText(current, "{} {:.0f}fps  ESP32:{}".format(status, fps, ack),
                            (12, 32), cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 255, 0), 2)
                if not hand:
                    cv2.putText(current, "NO HAND", (12, 68),
                                cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 180, 255), 2)
                cv2.imshow("TaskC gesture bridge", current)
                if (cv2.waitKey(1) & 0xFF) == ord("q"):
                    break
    except KeyboardInterrupt:
        pass
    finally:
        cap.release()
        hands.close()
        if link is not None:
            link.close()
        if show:
            cv2.destroyAllWindows()
        print("\n[退出] 共发送 {} 帧。".format(seq))
    return 0


if __name__ == "__main__":
    sys.exit(main())
