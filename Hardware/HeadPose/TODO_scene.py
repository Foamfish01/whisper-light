"""学生填写区。每个方向提供一个局部三角网格和一种颜色。
vertices: [(x,y,z), ...]，中心在原点，建议大小不超过正负 0.7。
faces: [(i,j,k), ...]，每组是三个顶点的下标。
color: Tk 支持的颜色，例如 "#ff8844"。
不要修改六个物体的中心，形状不同不能只靠缩放同一个立方体。
"""
import math

POSITIONS = {"前": (0,0,4), "后": (0,0,-4), "左": (-4,0,0),
             "右": (4,0,0), "上": (0,4,0), "下": (0,-4,0)}


def _cube(h=0.55):
    """立方体：8 个顶点，12 个三角面。"""
    v = [(-h,-h,-h), (h,-h,-h), (h,h,-h), (-h,h,-h),
         (-h,-h, h), (h,-h, h), (h,h, h), (-h,h, h)]
    f = [(0,1,2),(0,2,3),  (4,6,5),(4,7,6),
         (0,4,5),(0,5,1),  (1,5,6),(1,6,2),
         (2,6,7),(2,7,3),  (3,7,4),(3,4,0)]
    return v, f


def _tetrahedron(r=0.404):
    """正四面体：4 个顶点，4 个三角面。"""
    v = [(r,r,r), (r,-r,-r), (-r,r,-r), (-r,-r,r)]
    f = [(0,1,2), (0,3,1), (0,2,3), (1,3,2)]
    return v, f


def _octahedron(r=0.7):
    """正八面体：6 个顶点，8 个三角面。"""
    v = [(r,0,0), (-r,0,0), (0,r,0), (0,-r,0), (0,0,r), (0,0,-r)]
    f = [(0,4,2), (4,1,2), (1,5,2), (5,0,2),
         (4,0,3), (1,4,3), (5,1,3), (0,5,3)]
    return v, f


def _hex_prism(r=0.6, hz=0.45):
    """六棱柱：12 个顶点，侧面 12 个三角面 + 上下盖各 4 个。"""
    v = []
    for y in (-hz, hz):
        for i in range(6):
            a = math.radians(60*i)
            v.append((r*math.cos(a), y, r*math.sin(a)))
    f = []
    for i in range(6):
        a, b = i, (i+1) % 6
        f += [(a, b, b+6), (a, b+6, a+6)]
    f += [(6,7,8), (6,8,9), (6,9,10), (6,10,11)]          # 上盖扇形
    f += [(0,2,1), (0,3,2), (0,4,3), (0,5,4)]             # 下盖扇形（反向）
    return v, f


def _pyramid(s=0.6, bottom=-0.45, top=0.7):
    """四棱锥：5 个顶点（4 底 + 1 顶），4 侧面 + 2 底面三角面。"""
    v = [(s,bottom, s), (s,bottom,-s), (-s,bottom,-s), (-s,bottom, s), (0,top,0)]
    f = [(0,1,4), (1,2,4), (2,3,4), (3,0,4), (0,2,1), (0,3,2)]
    return v, f


def _sphere(r=0.65):
    """低面数球：正八面体细分一次并归一化到球面，18 个顶点、32 个三角面。"""
    v = [(r,0,0), (-r,0,0), (0,r,0), (0,-r,0), (0,0,r), (0,0,-r)]
    base = [(0,4,2), (4,1,2), (1,5,2), (5,0,2),
            (4,0,3), (1,4,3), (5,1,3), (0,5,3)]
    mid_cache = {}

    def mid(i, j):
        key = (min(i,j), max(i,j))
        if key in mid_cache:
            return mid_cache[key]
        a, b = v[i], v[j]
        m = tuple((a[t]+b[t])/2 for t in range(3))
        n = math.sqrt(m[0]**2 + m[1]**2 + m[2]**2) or 1.0
        v.append(tuple(c*r/n for c in m))
        mid_cache[key] = len(v)-1
        return mid_cache[key]

    faces = []
    for i, j, k in base:
        a, b, c = mid(i,j), mid(j,k), mid(k,i)
        faces += [(i,a,c), (a,j,b), (c,b,k), (a,b,c)]
    return v, faces


_SHAPES = {
    "前": (_cube,     "#ff8844"),   # 立方体    橙
    "后": (_tetrahedron, "#c86bff"),# 四面体    紫
    "左": (_octahedron, "#33dd88"), # 八面体    绿
    "右": (_hex_prism,  "#ffd23f"), # 六棱柱    黄
    "上": (_pyramid,   "#ff5566"),  # 四棱锥    红
    "下": (_sphere,    "#3fa9ff"),  # 低面数球  蓝
}


def make_objects():
    objects = []
    for name, center in POSITIONS.items():
        build, color = _SHAPES[name]
        vertices, faces = build()
        objects.append({"name": name, "center": center,
                        "vertices": vertices, "faces": faces, "color": color})
    return objects
