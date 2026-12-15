"""任务B 自检：只读检查当前完成度，不修改任何 TODO 文件。

用法（在 vr_imu 目录下）：
    .venv\\Scripts\\python.exe selftest.py
    .venv\\Scripts\\python.exe selftest.py --forward +Z --up +Y --port COM5

退出码 0 表示“任务 2/3/5 与数据链路”全部通过；串口与视角偏好只报告不判失败。
"""
import argparse
import math
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT))

results = []          # (分组, 项目, 是否通过, 说明)


def report(group, item, passed, detail="", core=True):
    if not core:
        group = "提示"
    results.append((group, item, passed, detail))
    mark = "PASS" if passed else ("WARN" if not core else "FAIL")
    print(f"  [{mark}] {group} · {item}" + (f"  —  {detail}" if detail else ""))


# ---------------------------------------------------------------- 环境
def check_env():
    print("\n== 1. 运行环境 ==")
    v = sys.version_info
    report("环境", "Python 版本", v >= (3, 10), f"{v.major}.{v.minor}.{v.micro} @ {sys.executable}")
    for mod in ("serial", "tkinter"):
        try:
            __import__(mod)
            report("环境", f"import {mod}", True)
        except Exception as exc:                      # noqa: BLE001
            report("环境", f"import {mod}", False, repr(exc))
    venv = (ROOT / ".venv").resolve()
    inside = Path(sys.prefix).resolve() == venv
    report("环境", "正在使用本目录 .venv", inside,
           "" if inside else f"sys.prefix={sys.prefix}（建议用 start_*.cmd 或 .venv 里的解释器）", core=False)


# ---------------------------------------------------------------- 任务2/3
def check_quaternion():
    print("\n== 2. 任务2/3：轴角转四元数（test_quaternion.py）==")
    try:
        proc = subprocess.run([sys.executable, "-m", "unittest", "test_quaternion", "-v"],
                              cwd=ROOT, capture_output=True, text=True, timeout=120,
                              encoding="utf-8", errors="replace")
    except Exception as exc:                          # noqa: BLE001
        report("任务2", "运行 test_quaternion", False, repr(exc))
        return False
    tail = (proc.stderr or proc.stdout or "").strip().splitlines()
    for line in tail[-12:]:
        print("      " + line)
    passed = proc.returncode == 0
    report("任务2", "test_quaternion 全部用例", passed,
           "5 个用例通过" if passed else "存在失败或用例未实现")
    return passed


# ---------------------------------------------------------------- 任务5
def check_scene():
    print("\n== 3. 任务5：TODO_scene.make_objects() ==")
    import TODO_scene
    try:
        objs = TODO_scene.make_objects()
    except Exception as exc:                          # noqa: BLE001
        report("任务5", "调用 make_objects()", False, repr(exc))
        return False
    if not objs:
        report("任务5", "返回六个物体", False, "返回空列表，场景会退回灰色占位立方体")
        return False

    ok_count = len(objs) == 6
    report("任务5", "数量为 6", ok_count, f"实际 {len(objs)}")
    names = [o.get("name") for o in objs]
    report("任务5", "六个方向齐备", set(names) == set(TODO_scene.POSITIONS), f"{names}")
    colors = [o.get("color") for o in objs]
    report("任务5", "六种不同颜色", len(set(colors)) == 6, f"{colors}")

    shapes, problems = [], []
    for o in objs:
        verts, faces = o.get("vertices") or [], o.get("faces") or []
        if len(verts) < 4 or len(faces) < 4:
            problems.append(f"{o.get('name')}: 顶点{len(verts)}/面{len(faces)} 过少")
        if any(len(v) != 3 or any(abs(c) > 0.7 + 1e-9 for c in v) for v in verts):
            problems.append(f"{o.get('name')}: 顶点越界或不是三元组")
        if any(not (0 <= i < len(verts)) for f in faces for i in f):
            problems.append(f"{o.get('name')}: 面引用了不存在的顶点")
        shapes.append((len(verts), len(faces)))
    distinct = len(set(shapes)) >= 6 or len({s[0] for s in shapes}) >= 4
    report("任务5", "形状彼此不同（顶点/面数不完全相同）", distinct, f"{shapes}")
    report("任务5", "网格结构合法", not problems, "; ".join(problems[:3]))
    return ok_count and not problems and distinct


# ---------------------------------------------------------------- 数据链路
def check_pipeline():
    print("\n== 4. 数据链路：demo 数据 → 姿态融合 ==")
    try:
        import read_imu
        import viewer_3d
    except NotImplementedError as exc:
        report("链路", "导入融合模块", False, str(exc))
        return False
    att = read_imu.Attitude(calibration=True)
    states, error = [], None
    try:
        for i in range(1400):
            states.append(att.update(viewer_3d.demo_sample(i)))
    except NotImplementedError as exc:
        error = str(exc)
    except Exception as exc:                          # noqa: BLE001
        error = repr(exc)
    if error:
        report("链路", "姿态融合可运行", False, error)
        return False
    cal = next((i for i, s in enumerate(states) if s["calibrated"]), None)
    report("链路", "静止 3 s 内完成零偏校准", cal is not None, f"第 {cal} 个样本（{(cal + 1) / 200:.2f} s）" if cal is not None else "未校准")
    if cal is None:
        return False
    norms = [math.sqrt(sum(s[k] ** 2 for k in ("qw", "qx", "qy", "qz"))) for s in states[cal:]]
    report("链路", "四元数保持单位模长", max(abs(n - 1) for n in norms) < 1e-6,
           f"模长 {min(norms):.6f}~{max(norms):.6f}")
    moved = abs(states[-1]["yaw_deg"] - states[cal]["yaw_deg"]) > 5
    report("链路", "转动后 yaw 有变化", moved,
           f"{states[cal]['yaw_deg']:.1f}° → {states[-1]['yaw_deg']:.1f}°")
    return True


# ---------------------------------------------------------------- 视角约定
def check_camera(forward, up):
    print(f"\n== 5. 视角约定：朝前 {forward} / 朝上 {up} ==")
    import head_scene
    from controller_support import AXES, cross

    if forward not in AXES or up not in AXES:
        report("视角", "轴名合法", False, f"可选 {list(AXES)}")
        return False
    f, u = AXES[forward], AXES[up]
    if sum(a * b for a, b in zip(f, u)):
        report("视角", "朝前轴与朝上轴垂直", False, "两者不能是同一轴或反向")
        return False
    report("视角", "朝前轴与朝上轴垂直", True)

    from TODO_quaternion import axis_angle_to_quaternion as aa2q

    zero, front, deg = (1, 0, 0, 0), (0, 0, 4), 30.0
    th = math.radians(deg)
    try:
        base = head_scene.camera_point(front, zero, zero, forward, up)
        yaw = head_scene.camera_point(front, aa2q(th, *u), zero, forward, up)
        pit = head_scene.camera_point(front, aa2q(th, *cross(f, u)), zero, forward, up)
    except NotImplementedError as exc:
        report("视角", "调用 camera_point（需先完成任务2）", False, str(exc))
        return False
    report("视角", "归中时正前方物体在正中前方", abs(base[0]) < 1e-9 and abs(base[1]) < 1e-9 and base[2] > 0,
           f"({base[0]:+.2f},{base[1]:+.2f},{base[2]:+.2f})")
    report("视角", "绕朝上轴转 30° → 物体只水平移动", abs(yaw[1]) < 1e-9 and abs(abs(yaw[0]) - 4 * math.sin(th)) < 1e-6,
           f"x={yaw[0]:+.3f} y={yaw[1]:+.3f} z={yaw[2]:+.3f}")
    report("视角", "绕左右轴转 30° → 物体只上下移动", abs(pit[0]) < 1e-9 and abs(abs(pit[1]) - 4 * math.sin(th)) < 1e-6,
           f"x={pit[0]:+.3f} y={pit[1]:+.3f} z={pit[2]:+.3f}")
    print("      提示：哪一对轴正确，只能戴上板子实测（右转→物体左移；抬头→物体下移）。")
    return True


# ---------------------------------------------------------------- 串口
def check_ports(port):
    print("\n== 6. 串口 ==")
    try:
        from serial.tools import list_ports
    except Exception as exc:                          # noqa: BLE001
        report("串口", "pyserial 可用", False, repr(exc))
        return
    ports = list(list_ports.comports())
    if not ports:
        report("串口", "发现串口", False, "没有任何串口")
    for p in ports:
        vid = f"{p.vid:04X}" if p.vid is not None else "----"
        pid = f"{p.pid:04X}" if p.pid is not None else "----"
        flag = "  <== 疑似 Espressif" if vid in {"303A", "10C4", "1A86"} else ""
        print(f"      {p.device}  VID:PID={vid}:{pid}  {p.description}{flag}")
    if port:
        names = {p.device for p in ports}
        report("串口", f"指定端口 {port} 存在", port in names)


def main():
    ap = argparse.ArgumentParser(description="任务B 自检")
    ap.add_argument("--forward", default="-Z", help="场景窗口里的朝前轴，默认 -Z")
    ap.add_argument("--up", default="+X", help="场景窗口里的朝上轴，默认 +X")
    ap.add_argument("--port", help="顺便检查这个串口是否存在，例如 COM5")
    args = ap.parse_args()

    check_env()
    q_ok = check_quaternion()
    s_ok = check_scene()
    p_ok = check_pipeline()
    check_camera(args.forward, args.up)
    check_ports(args.port)

    core = [r for r in results if r[0] in ("环境", "任务2", "任务5", "链路")]
    bad = [r for r in core if not r[2]]
    print("\n== 汇总 ==")
    print(f"  检查项 {len(results)} 个，核心项失败 {len(bad)} 个")
    for group, item, passed, detail in bad:
        print(f"  ! {group} · {item}  —  {detail}")
    if not q_ok:
        print("  下一步：先补全 TODO_quaternion.py（任务2），再用 test_quaternion.py 验证。")
    elif not s_ok:
        print("  下一步：补全 TODO_scene.py 的六个物体（任务5）。")
    elif bad:
        print("  下一步：按上面失败项处理。")
    else:
        print("  核心项全部通过：填好 TODO 后可接板子做 task1 原始数据与最终录像。")
    return 0 if not bad else 1


if __name__ == "__main__":
    sys.exit(main())
