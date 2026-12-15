"""摄像头诊断：把 OpenCV 能看到的后端、每个后端的打开结果都打出来。

排查顺序：后端是否编译进来 → 每个索引能否打开 → 打不开的具体原因。
"""

import cv2

print("cv2", cv2.__version__)
try:
    reg = cv2.videoio_registry
    print("camera backends:", [reg.getBackendName(b) for b in reg.getCameraBackends()])
    print("stream backends:", [reg.getBackendName(b) for b in reg.getStreamBackends()])
except Exception as exc:                     # noqa: BLE001
    print("registry 不可用:", exc)

info = cv2.getBuildInformation()
for line in info.splitlines():
    if any(k in line for k in ("Video I/O", "DSHOW", "MSMF", "FFMPEG", "GStreamer")):
        print(line.strip())

for name, api in (("DSHOW", cv2.CAP_DSHOW), ("MSMF", cv2.CAP_MSMF), ("ANY", cv2.CAP_ANY)):
    for idx in range(4):
        cap = cv2.VideoCapture(idx, api)
        opened = cap.isOpened()
        detail = ""
        if opened:
            ok, frame = cap.read()
            detail = "read=%s shape=%s" % (ok, None if frame is None else frame.shape)
        cap.release()
        print("%-6s idx=%d opened=%-5s %s" % (name, idx, opened, detail))
