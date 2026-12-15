"""离线自检：不碰摄像头，只验证 MediaPipe 手部模型能加载、能对一帧图像推理。

为什么要这一步：模型能不能跑和摄像头能不能开是两件事，分开验证才能定位问题。
"""

import numpy as np
import mediapipe as mp

print("mediapipe", mp.__version__)
has_solutions = hasattr(mp, "solutions")
print("has mp.solutions:", has_solutions)

frame = np.full((480, 640, 3), 128, dtype=np.uint8)   # 纯灰图，不会有手

if has_solutions:
    hands_mod = mp.solutions.hands
    with hands_mod.Hands(static_image_mode=True, max_num_hands=1,
                         model_complexity=0, min_detection_confidence=0.5) as hands:
        res = hands.process(frame[:, :, ::-1])
    print("inference ok, hands detected:", res.multi_hand_landmarks is None and "none" or len(res.multi_hand_landmarks))
else:
    print("!! 这个版本没有 solutions API，需要改用 tasks API")
