
import ctypes as c
from ctypes import wintypes as wt
import time
import struct
import os
import sys
import threading
from pathlib import Path

os.environ["OPENBLAS_NUM_THREADS"] = "1"
os.environ["OMP_NUM_THREADS"] = "1"

P = c.c_void_p
Ole = c.WinDLL("ole32")


def check(result, step):
    if result < 0:
        raise OSError(f"{step}: HRESULT 0x{result & 0xffffffff:08X}")


class Format(c.Structure):
    _fields_ = [(k, wt.DWORD) for k in ("width", "height", "num", "den", "code")]

    @property
    def mode(self):
        return self.code.to_bytes(4, "little").decode("ascii")

    def __str__(self):
        return f"{self.mode} {self.width}x{self.height} {self.num/self.den:.2f}fps"


def load_native():
    dll = c.WinDLL(str(Path(__file__).resolve().parent / "native" / "ExternalUvc.dll"))
    dll.OpenExternal.argtypes = [c.POINTER(P), c.POINTER(Format), c.POINTER(wt.DWORD)]
    dll.NextFrame.argtypes = [P, P, wt.DWORD, c.POINTER(wt.DWORD)]
    dll.CloseExternal.argtypes = [P]
    dll.CloseExternal.restype = None
    dll.OfflineCheck.argtypes = []
    if dll.OfflineCheck() != 1:
        raise RuntimeError("USB capture module self-test failed")
    return dll


def decode(payload, fmt):
    import numpy as np
    w, h = fmt.width, fmt.height
    raw = np.frombuffer(payload, dtype=np.uint8)
    if fmt.mode == "MJPG":
        frame = cv2.imdecode(raw, cv2.IMREAD_COLOR)
    elif fmt.mode == "YUY2" and raw.size == w*h*2:
        frame = cv2.cvtColor(raw.reshape(h, w, 2), cv2.COLOR_YUV2BGR_YUY2)
    elif fmt.mode == "NV12" and raw.size == w*h*3//2:
        frame = cv2.cvtColor(raw.reshape(h*3//2, w), cv2.COLOR_YUV2BGR_NV12)
    else:
        raise RuntimeError("Unexpected native frame layout")
    if frame is None or frame.shape[:2] != (h,w):
        raise RuntimeError("Invalid camera image")
    return frame


# Session-local signals carry no commands or camera data. A Unity-owned camera
# stops when its game session disappears, including an editor crash.
kernel = c.WinDLL("kernel32", use_last_error=True)
kernel.CreateEventW.argtypes = [P, wt.BOOL, wt.BOOL, wt.LPCWSTR]
kernel.CreateEventW.restype = wt.HANDLE
kernel.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
kernel.OpenEventW.restype = wt.HANDLE
kernel.CloseHandle.argtypes = [wt.HANDLE]
kernel.WaitForSingleObject.argtypes = [wt.HANDLE, wt.DWORD]
ACTIVE = r"Local\LXB.Gesture.Active.v2"
OWNER = r"Local\LXB.Gesture.Unity.v2"
STOP = r"Local\LXB.Gesture.Stop.v2"
PAUSE = r"Local\LXB.Gesture.Pause.v3"


def signal_state(name):
    handle = kernel.OpenEventW(0x00100000, False, name)
    if not handle:
        return None
    try:
        return kernel.WaitForSingleObject(handle, 0) == 0
    finally:
        kernel.CloseHandle(handle)


def requested_stop(owned):
    return signal_state(STOP) is True or (owned and signal_state(OWNER) is not False)


active_handle = None
owned_by_game = False
if __name__ == "__main__" and sys.argv[1:] != ["--self-test"]:
    if sys.argv[1:]:
        raise SystemExit(2)
    active_handle = kernel.CreateEventW(None, True, False, ACTIVE)
    if not active_handle or c.get_last_error() == 183:
        raise SystemExit(3)
    owned_by_game = signal_state(OWNER) is not None
    if requested_stop(owned_by_game):
        raise SystemExit(0)

import cv2
import mediapipe as mp

MAX_COORD = 1000
LANDMARK_COUNT = 21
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


# Classify one hand locally. Unity owns gesture confirmation and casting.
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



LABELS = {"五指张开": "OPEN", "握拳": "FIST", "过渡中": "TRANSITION"}

class GestureFrames:
    """Local Unity input. Frame time and continuity prevent stale releases."""
    def __init__(self, path):
        self.stream = path.open("wb", buffering=0)
        self.generation = time.time_ns() & 0xffffffff
        self.previous = 0
        self.tracking = False

    def publish(self, label, captured_ms):
        present = label in ("OPEN", "FIST", "TRANSITION")
        if self.tracking and (not present or captured_ms - self.previous > 350):
            self.generation = (self.generation + 1) & 0xffffffff
        self.tracking = present
        self.previous = captured_ms
        value = {"FIST": 1, "OPEN": 2, "TRANSITION": 3}.get(label, 0)
        self.stream.seek(0)
        # Mirrored timestamps let the reader reject a partial write.
        self.stream.write(struct.pack("<qIIq", captured_ms, value, self.generation, captured_ms))

    def invalidate(self):
        self.tracking = False
        self.generation = (self.generation + 1) & 0xffffffff
        self.stream.seek(0)
        self.stream.write(bytes(24))

    def close(self):
        self.invalidate()
        self.stream.close()


STATUS = Path(__file__).with_name("camera-status.txt")
FRAME = Path(__file__).with_name("gesture-frame.bin")
MAX_HZ = 18
MAX_FRAME_AGE = .20



def status(message):
    try:
        STATUS.write_text(message + "\n", encoding="utf-8")
    except OSError:
        pass


class Camera:
    """Keep at most one frame. Hardware calls run on the capture thread only."""
    def __init__(self):
        self.lock = threading.Lock()
        self.changed = threading.Event()
        self.stop = threading.Event()
        self.frame = None
        self.error = None
        self.stage = wt.DWORD()
        self.format = Format()
        self.count = self.byte_count = self.discarded = self.inferences = 0
        self.suspended = False
        self.connected = False
        self.epoch = 0
        self.last_progress = time.monotonic()
        self.thread = threading.Thread(target=self.capture, daemon=True)

    def capture(self):
        try:
            check(Ole.CoInitializeEx(None, 0), "Initialize camera thread")
            try:
                self.capture_loop()
            finally:
                Ole.CoUninitialize()
        except Exception as exc:
            self.error = f"{type(exc).__name__}: {str(exc)[:140]}"
        finally:
            self.changed.set()

    def capture_loop(self):
        # Only the capture thread owns COM and the reader. No camera index,
        # default media type, software conversion, or open/close retry loop.
        dll = load_native()
        handle = P()
        data = c.create_string_buffer(1024 * 1024)
        used = wt.DWORD()
        try:
            if self.stop.is_set():
                return
            result = dll.OpenExternal(c.byref(handle), c.byref(self.format), c.byref(self.stage))
            check(result, f"OpenExternal stage {self.stage.value}")
            status(f"USB 349C:3307 selected {self.format}, waiting for first sample")
            while not self.stop.is_set():
                result = dll.NextFrame(handle, data, len(data), c.byref(used))
                check(result, "ReadSample")
                if not used.value:
                    self.stop.wait(.005)
                    continue
                now = time.monotonic()
                skip = signal_state(PAUSE) is True
                with self.lock:
                    self.last_progress = now
                    # Keep draining the open USB stream, never queue or decode while paused.
                    if skip or self.suspended:
                        self.frame = None
                        self.discarded += 1
                        c.memset(data, 0, used.value)
                    else:
                        self.frame = (data[:used.value], now, time.time_ns() // 1_000_000, self.epoch)
                    self.connected = True
                    self.count += 1
                    self.byte_count += used.value
                self.changed.set()
        except Exception as exc:
            self.error = f"{type(exc).__name__}: {str(exc)[:140]}"
            raise
        finally:
            with self.lock:
                self.frame = None
                self.connected = False
                self.epoch += 1
            self.changed.set()
            if handle.value:
                self.stage.value = 6
                dll.CloseExternal(handle)

    def pause(self, value):
        with self.lock:
            self.suspended = value
            self.frame = None
            self.changed.clear()

    def latest(self):
        with self.lock:
            self.changed.clear()
            result = self.frame
            self.frame = None
            return result


def recognize(model, frame):
    height, width = frame.shape[:2]
    if width > 384:
        height = max(1, round(height * 384 / width))
        width = 384
        frame = cv2.resize(frame, (width, height), interpolation=cv2.INTER_AREA)
    rgb = cv2.cvtColor(cv2.flip(frame, 1), cv2.COLOR_BGR2RGB)
    rgb.flags.writeable = False
    result = model.process(rgb)
    if not result.multi_hand_landmarks:
        return "NO HAND"
    points = to_square_coords(result.multi_hand_landmarks[0].landmark, width, height)
    estimate = estimate_gesture(points)
    return LABELS[estimate[0]] if estimate else "HAND TOO SMALL"


def run(model, camera, frames):
    started = time.monotonic()
    next_inference = started
    last_good = None
    last_epoch = None
    if requested_stop(owned_by_game):
        return
    camera.last_progress = started
    camera.thread.start()
    while time.monotonic() - started < 3600:
        now = time.monotonic()
        if requested_stop(owned_by_game):
            return
        if not camera.thread.is_alive() or camera.epoch:
            raise RuntimeError(camera.error or "Capture ended. No automatic restart.")
        if now - camera.last_progress > (2.0 if camera.connected else 25.0):
            raise RuntimeError("USB capture stalled. No automatic restart.")
        held = signal_state(PAUSE) is True
        if held != camera.suspended:
            camera.pause(held)
            frames.invalidate()
            last_good = None
            next_inference = now
            if held:
                status(f"Paused. Capture active, inference stopped. processed={camera.inferences}")
        if held:
            camera.stop.wait(.03)
            continue
        if last_good is not None and (now - last_good > .3 or not camera.connected):
            frames.invalidate()
            last_good = None
        if not camera.changed.wait(.1):
            continue
        time.sleep(max(0, next_inference - time.monotonic()))
        item = camera.latest()
        if not item:
            continue
        image, sampled, wall_ms, epoch = item
        item = None
        if signal_state(PAUSE) is True or time.monotonic() - sampled > MAX_FRAME_AGE:
            image = None
            continue
        if last_epoch != epoch:
            frames.invalidate()
            last_epoch = epoch
            last_good = None
        next_inference = time.monotonic() + 1 / MAX_HZ
        image = decode(image, camera.format)
        if signal_state(PAUSE) is True:
            image = None
            continue
        label = recognize(model, image)
        camera.inferences += 1
        image = None
        if requested_stop(owned_by_game):
            return
        if signal_state(PAUSE) is True or camera.epoch != epoch or time.monotonic() - sampled > MAX_FRAME_AGE:
            continue
        if last_good is None:
            status(f"Live USB 349C:3307, {camera.format}, background, max {MAX_HZ} Hz")
        last_good = sampled
        frames.publish(label, wall_ms)


def main():
    cv2.setNumThreads(1)
    cv2.ocl.setUseOpenCL(False)
    if sys.argv[1:] == ["--self-test"]:
        import numpy as np
        load_native()
        blank = np.zeros((240,320,3), dtype=np.uint8)
        for name, payload in (("MJPG", cv2.imencode(".jpg", blank)[1].tobytes()),
                              ("NV12",bytes(320*240*3//2)),("YUY2",bytes(320*240*2))):
            fmt = Format(320,240,15,1,int.from_bytes(name.encode("ascii"),"little"))
            assert decode(payload,fmt).shape == blank.shape
        with mp.solutions.hands.Hands(max_num_hands=1, model_complexity=0) as model:
            assert recognize(model, np.zeros((480, 640, 3), dtype=np.uint8)) == "NO HAND"
        print("Headless model test passed.")
        return
    camera = Camera()
    frames = GestureFrames(FRAME)
    frames.invalidate()
    status("Starting external HD video in native mode.")
    try:
        with mp.solutions.hands.Hands(max_num_hands=1, model_complexity=0,
                                     min_detection_confidence=.55, min_tracking_confidence=.55) as model:
            run(model, camera, frames)
        status(f"Closing. frames={camera.count} discarded={camera.discarded}")
    except Exception as exc:
        status(f"Camera error: {type(exc).__name__}: {str(exc)[:160]}")
        return 4
    finally:
        camera.stop.set()
        frames.close()
        if camera.thread.is_alive():
            camera.thread.join(timeout=8)
            if camera.thread.is_alive():
                # Only this isolated provider exits if the OS blocks release.
                status(f"Native capture blocked at stage {camera.stage.value}, frames={camera.count}. Stopped.")
                os._exit(4)
    status(f"Stopped. frames={camera.count} bytes={camera.byte_count} discarded={camera.discarded} processed={camera.inferences}")


if __name__ == "__main__":
    raise SystemExit(main())
