"""课程提供：姿态几何与数据新鲜度检查。基础任务不要求重写。"""
import math

AXES = {"+X": (1, 0, 0), "-X": (-1, 0, 0),
        "+Y": (0, 1, 0), "-Y": (0, -1, 0),
        "+Z": (0, 0, 1), "-Z": (0, 0, -1)}


def unit_q(q):
    if len(q) != 4 or not all(math.isfinite(x) for x in q):
        raise ValueError("四元数必须是四个有限数值")
    norm = math.sqrt(sum(x*x for x in q))
    if norm < 1e-9:
        raise ValueError("四元数长度为零")
    return tuple(x/norm for x in q)


def mul(a, b):
    w, x, y, z = a
    v, i, j, k = b
    return (w*v-x*i-y*j-z*k, w*i+x*v+y*k-z*j,
            w*j-x*k+y*v+z*i, w*k+x*j-y*i+z*v)


def conjugate(q):
    return (q[0], -q[1], -q[2], -q[3])


def dot(a, b):
    return sum(x*y for x, y in zip(a, b))


def cross(a, b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])


def pointer_angles(q, reference, forward="-Z", up="+X"):
    """返回相对于归中姿态的 yaw/pitch 度数和是否指向前半球。

    q: 传感器 -> 世界，wxyz。forward/up 是传感器坐标中的安装方向。
    不直接相减欧拉角，从而避开 ±180 度接缝。不是绝对航向测量。
    """
    f, u = AXES[forward], AXES[up]
    if dot(f, u) != 0:
        raise ValueError("朝前轴和朝上轴必须互相垂直")
    right = cross(f, u)
    rel = mul(conjugate(unit_q(reference)), unit_q(q))
    direction = mul(mul(rel, (0, *f)), conjugate(rel))[1:]
    x, y, z = dot(direction, right), dot(direction, u), dot(direction, f)
    return (math.degrees(math.atan2(x, z)),
            math.degrees(math.atan2(y, math.hypot(x, z))), z > 0)


def source_ready(state, request_started_s, now_s, allow_simulated=False):
    """把服务端数据年龄与本地请求后的经过时间相加，保守判断 250ms 超时。"""
    if not state or state.get("state") != "streaming":
        return False
    if state.get("mode") not in (("live", "demo", "replay") if allow_simulated else ("live",)):
        return False
    sample = state.get("sample")
    age = state.get("age_ms")
    if not sample or not sample.get("calibrated") or not isinstance(age, (int, float)):
        return False
    if not math.isfinite(age) or age < 0 or now_s < request_started_s:
        return False
    return age + (now_s-request_started_s)*1000 <= 250
