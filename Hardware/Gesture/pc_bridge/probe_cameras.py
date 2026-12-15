"""探头：列出能被 OpenCV 打开的所有摄像头，各抓一帧存 PNG。

用途：确认 CAM12-720P-V2（或笔电自带摄像头）在 Windows 上到底对应哪个索引，
并把画面存下来，方便人眼核对“到底看到的是什么”。

    python probe_cameras.py --out .tmp_cam
"""

import argparse
import os
import sys

import cv2


def try_open(index, backend, warmup=8):
    cap = cv2.VideoCapture(index, backend)
    if not cap.isOpened():
        cap.release()
        return None
    frame = None
    for _ in range(warmup):          # 前几帧常是黑的/花的，多读几次
        ok, f = cap.read()
        if ok and f is not None and f.size:
            frame = f
    cap.release()
    return frame


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=".tmp_cam")
    ap.add_argument("--max-index", type=int, default=4)
    args = ap.parse_args()

    os.makedirs(args.out, exist_ok=True)
    backends = [("DSHOW", cv2.CAP_DSHOW), ("MSMF", cv2.CAP_MSMF), ("ANY", cv2.CAP_ANY)]
    found = []

    for idx in range(args.max_index):
        for name, be in backends:
            frame = try_open(idx, be)
            if frame is None:
                continue
            h, w = frame.shape[:2]
            path = os.path.join(args.out, "cam%d_%s.png" % (idx, name.lower()))
            cv2.imwrite(path, frame)
            print("OK  index=%d backend=%s  %dx%d  -> %s" % (idx, name, w, h, path))
            found.append((idx, name, w, h, path))
            break                      # 同一个索引只需一种后端成功
        else:
            print("--  index=%d 打不开" % idx)

    if not found:
        print("\n结论：没有可用的摄像头。检查是否被其它程序占用、或驱动未装。")
        return 1

    print("\n共 %d 个可用摄像头：" % len(found))
    for idx, name, w, h, path in found:
        print("  index=%d  %s  %dx%d  %s" % (idx, name, w, h, path))
    print("\n提示：USB 外接摄像头通常是 index 0 或 1，笔电内置摄像头是另一个。")
    return 0


if __name__ == "__main__":
    sys.exit(main())
