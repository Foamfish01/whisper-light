"""练习：把轴角 theta, u_x, u_y, u_z 转换成四元数 q。

theta 使用弧度；返回 (w,x,y,z)，不可改成 (x,y,z,w)。
命令行可离线自查；真实姿态估计也调用此函数，未补全时无法观察方位。
"""
import argparse
import math


def axis_angle_to_quaternion(theta, u_x, u_y, u_z):
    """输入旋转角和非零旋转轴，返回长度为 1 的四元数。

    轴的检查与归一化已经提供。请根据讲义公式填写 q 的四个分量。
    """
    if not all(math.isfinite(v) for v in (theta, u_x, u_y, u_z)):
        raise ValueError("输入必须为有限数")
    length = math.hypot(u_x, u_y, u_z)
    if length == 0:
        raise ValueError("旋转轴不能为零向量")
    u_x, u_y, u_z = u_x/length, u_y/length, u_z/length
    # 讲义公式（半角）：
    #   w = cos(θ/2)
    #   x = u_x · sin(θ/2),  y = u_y · sin(θ/2),  z = u_z · sin(θ/2)
    # 其中 (u_x, u_y, u_z) 是上面的单位轴。返回顺序固定为 (w, x, y, z)。
    half = theta/2
    s = math.sin(half)
    q = (math.cos(half), u_x*s, u_y*s, u_z*s)
    return q


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--theta-deg", type=float, default=90, help="命令行输入角度，程序转换为弧度")
    parser.add_argument("--axis", nargs=3, type=float, default=[0,0,1])
    args = parser.parse_args()
    try:
        q = axis_angle_to_quaternion(math.radians(args.theta_deg), *args.axis)
        print("q (w,x,y,z) =", q)
    except NotImplementedError as exc:
        parser.exit(1, str(exc) + "\n")
