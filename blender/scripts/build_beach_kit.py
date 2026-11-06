"""
もじもじ牧場 — 「うみべ」フィールドのアセット生成スクリプト

砂浜の物（ヤシの木・パラソル・砂のお城・海の家・ボート・とうだい・ビーチボール・ハイビスカス・ピクニックセット・
貝がら・ヒトデ・サーフボードのステージ）と、地面（砂浜。波うちぎわは ぬれた砂、南は 草の砂丘）・海・遠くの島を作り、FBX を書き出す。
配置は unity/Assets/Resources/Fields/beach.json（海は北。海岸線 z = shore + 2 sin(0.15 x) は Unity の FieldLayoutData.ShoreZ と同じ）。

使い方:
  blender -b --factory-startup --python blender/scripts/build_beach_kit.py -- [fbx_out_dir] [blend_out]
"""
import json
import math
import os
import random
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_ranch_kit as rk  # noqa: E402
import moji_common as mc  # noqa: E402
from moji_common import (MB, TAU, U, box, build, fbm, hexc, lathe, mixc, rod, rounded_box, scalec, sstep, tube,  # noqa: E402
                         uv_sphere, with_alpha)

LAYOUT_PATH = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", "beach.json")

SAND = hexc("#f2dca6")
SAND_LIGHT = hexc("#f8ebc6")
SAND_WET = hexc("#d6ba84")
SAND_DEEP = hexc("#c3a774")
DUNE_GRASS = hexc("#a7c86a")
SEA = hexc("#3fb3e6")
WOOD = hexc("#c99a5b")
WOOD_DARK = hexc("#9b6c3d")
PALM_TRUNK = hexc("#b48a58")
PALM_LEAF = hexc("#4fb055")
PALM_LEAF_LIGHT = hexc("#8fd66a")
WHITE = hexc("#ffffff")
RED = hexc("#ff5a5a")
BRIGHT = [hexc("#ff5a6e"), hexc("#ffb03c"), hexc("#ffe04a"), hexc("#4fcf7a"), hexc("#4fb8ff"), hexc("#9b7bff")]


def load_layout(path=LAYOUT_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def shore_z(layout, x):
    return layout["shore"] + 2.0 * math.sin(x * 0.15)


# ---------------------------------------------------------------------------
# 地面・海・遠くの景色
# ---------------------------------------------------------------------------
def make_ground(layout):
    flat = layout["flatRadius"]

    def height(x, z):
        s = shore_z(layout, x)
        if z > s:
            return -min(3.0, (z - s) * 0.2)
        r = math.hypot(x, z)
        if r <= flat:
            return 0.0
        # 南がわは 草の砂丘（海の近くは平ら）
        k = sstep(flat, flat + 12.0, r) * sstep(4.0, -8.0, z)
        dunes = (fbm(Vector((x, z, 0.0)), 0.05, 3, 3.0) * 0.5 + 0.5) * 4.0 + 0.6
        far = sstep(50.0, 95.0, r) * sstep(0.0, -30.0, z) * 8.0
        return k * dunes + far

    def color(x, z):
        n1 = fbm(Vector((x, z, 0.5)), 0.15, 3, 1.0)
        n2 = fbm(Vector((x, z, 2.5)), 0.6, 2, 5.0)
        c = mixc(SAND, SAND_LIGHT, sstep(-0.1, 0.4, n1))
        c = mixc(c, scalec(SAND, 0.94), sstep(0.2, 0.5, n2) * 0.5)
        s = shore_z(layout, x)
        c = mixc(c, SAND_WET, sstep(s - 3.0, s - 0.6, z))
        c = mixc(c, SAND_DEEP, sstep(s - 0.2, s + 3.0, z))
        r = math.hypot(x, z)
        grass = sstep(flat + 2.0, flat + 8.0, r) * sstep(2.0, -6.0, z) * sstep(-0.1, 0.25, n1 + 0.15)
        c = mixc(c, mixc(DUNE_GRASS, hexc("#c4d88a"), sstep(0.0, 0.6, n2)), grass)
        # 道（南の入り口から ステージへ）
        d = rk.path_dist(layout, x, z)
        pw = layout["pathWidth"] * 0.5
        c = mixc(c, SAND_LIGHT, sstep(pw + 0.3, pw - 0.2, d) * 0.8)
        return with_alpha(c, 0.0)

    return mc.polar_ground("Beach_Ground", layout["groundRadius"], flat, height, color)


def make_sea(layout):
    """海（波うちぎわから北へ）。頂点カラーのアルファ = 深さ"""
    mb = MB()
    nx, nz = 80, 30
    rows = []
    for i in range(nz + 1):
        t = (i / nz) ** 2
        row = []
        for j in range(nx + 1):
            x = mc.lerp(-220.0, 220.0, j / nx)
            s = shore_z(layout, x)
            z = mc.lerp(s - 0.7, 240.0, t)
            depth = sstep(0.0, 14.0, z - s)
            row.append(mb.v(U(x, 0.03, z), with_alpha(SEA, depth)))
        rows.append(row)
    for i in range(nz):
        for j in range(nx):
            mb.f(rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])
    ob = build(mb, "Beach_Sea")
    mc.faces_up(ob)
    return ob


def make_backdrop():
    """南と よこの 緑の丘（海の向きには 置かない）"""
    return mc.backdrop_ring("Beach_Backdrop", [
        (120.0, 14, 12.0, 24.0, hexc("#7fc46e"), hexc("#b4dc86"), False),
        (175.0, 12, 26.0, 40.0, hexc("#93bcd6"), hexc("#d2e6f0"), False),
    ], seed=51, skip=lambda a: math.cos(a) > -0.15)


def make_islands():
    """沖の 小さな島（海の向き）"""
    return mc.backdrop_ring("Beach_Islands", [
        (130.0, 7, 6.0, 14.0, hexc("#6fb46a"), hexc("#a6d48a"), False),
        (190.0, 6, 10.0, 22.0, hexc("#8fb6cf"), hexc("#c6dcea"), False),
    ], seed=52, skip=lambda a: math.cos(a) < 0.55)


# ---------------------------------------------------------------------------
# 木・花
# ---------------------------------------------------------------------------
def frond(mb, base, direction, length, width, droop, rnd):
    """ヤシの葉 1 まい（たれさがる、うすい葉）"""
    pts = []
    radii = []
    n = 9
    d = Vector(direction).normalized()
    for i in range(n + 1):
        t = i / n
        p = base + d * (length * t) - Vector((0, 0, droop * t * t))
        pts.append(p)
        radii.append(width * math.sin(math.pi * min(1.0, t * 1.15 + 0.08)) if i < n else 0.0)
    tube(mb, pts, radii, 6, lambda t, a, p, dd: rk.wind(mixc(PALM_LEAF, PALM_LEAF_LIGHT, t * 0.7 + 0.15 * math.cos(a)), 0.3 + 0.7 * t),
         oval=(1.0, 0.18))


def make_palm(seed=3):
    rnd = random.Random(seed)
    mb = MB()
    h = 5.2
    pts = []
    radii = []
    n = 10
    lean = rnd.uniform(0.6, 1.2)
    for i in range(n + 1):
        t = i / n
        pts.append(Vector((lean * t * t, 0.0, h * t)))
        radii.append(mc.lerp(0.26, 0.16, t))
    tube(mb, pts, radii, 10, lambda t, a, p, d: with_alpha(PALM_TRUNK if int(t * 22) % 2 == 0 else scalec(PALM_TRUNK, 0.85), 0.0))
    top = pts[-1]
    uv_sphere(mb, top, 0.26, lambda nn: rk.wind(scalec(PALM_TRUNK, 0.8), 0.2), seg=10, rings=6)
    for k in range(9):
        a = TAU * k / 9 + rnd.uniform(-0.2, 0.2)
        dirv = (math.cos(a), math.sin(a), rnd.uniform(0.15, 0.45))
        frond(mb, top, dirv, rnd.uniform(2.0, 2.6), 0.32, rnd.uniform(1.0, 1.6), rnd)
    for k in range(3):
        a = TAU * k / 3 + 0.4
        uv_sphere(mb, top + Vector((math.cos(a) * 0.22, math.sin(a) * 0.22, -0.25)), 0.15, lambda nn: rk.wind(hexc("#7a5532"), 0.2), seg=10, rings=6)
    return build(mb, "Tree_Palm")


def make_hibiscus(seed=5):
    rnd = random.Random(seed)
    mb = MB()
    dark = hexc("#2f8a45")
    for k in range(6):
        a = TAU * k / 6
        rk.canopy_blob(mb, Vector((math.cos(a) * 0.45, math.sin(a) * 0.4, 0.5 + rnd.uniform(-0.1, 0.15))), rnd.uniform(0.45, 0.6), rnd,
                       light=hexc("#6fcf6a"), base=hexc("#3fa955"), dark=dark, seg=10)
    rk.canopy_blob(mb, Vector((0, 0, 0.85)), 0.55, rnd, light=hexc("#6fcf6a"), base=hexc("#3fa955"), dark=dark, seg=10)
    for k in range(11):
        a = TAU * k / 11 + rnd.uniform(-0.2, 0.2)
        up = rnd.uniform(0.0, 1.0)
        p = Vector((math.cos(a) * mc.lerp(0.98, 0.5, up), math.sin(a) * mc.lerp(0.9, 0.45, up), mc.lerp(0.55, 1.35, up)))
        col = [hexc("#ff4d6d"), hexc("#ff8fb1"), hexc("#ffb03c")][k % 3]
        for j in range(5):
            b = TAU * j / 5
            uv_sphere(mb, p + Vector((math.cos(b) * 0.11, math.sin(b) * 0.11, 0)), 0.11, lambda nn, c=col: rk.wind(c, 0.5), seg=6, rings=4,
                      scale=(1.3, 0.8, 0.35), rot=Matrix.Rotation(b, 4, "Z"))
        uv_sphere(mb, p + Vector((0, 0, 0.03)), 0.035, lambda nn: rk.wind(hexc("#ffe066"), 0.5), seg=6, rings=4)
    return build(mb, "Bush_Hibiscus")


# ---------------------------------------------------------------------------
# 砂浜の物
# ---------------------------------------------------------------------------
def torus(mb, R, r, colfn, seg=28, rseg=12):
    """設計の Z 軸まわりの ドーナツ。colfn(u, v, p)"""
    rings = []
    for i in range(seg):
        u = TAU * i / seg
        ring = []
        for j in range(rseg):
            v = TAU * j / rseg
            p = Vector(((R + r * math.cos(v)) * math.cos(u), (R + r * math.cos(v)) * math.sin(u), r * math.sin(v)))
            ring.append(mb.v(p, colfn(u, v, p)))
        rings.append(ring)
    mc.connect_rings(mb, rings, closed=True)
def make_umbrella():
    mb = MB()
    rod(mb, (0, 0, -0.1), (0, 0, 2.2), 0.04, WHITE)
    prof = [(0.0, 1.85), (1.35, 1.85), (1.3, 1.9), (0.0, 2.35)]

    def colf(t, a, p):
        seg = int((math.atan2(p.y, p.x) % TAU) / (TAU / 10))
        return RED if seg % 2 == 0 else WHITE
    lathe(mb, prof, 40, colf)
    uv_sphere(mb, (0, 0, 2.38), 0.06, lambda n: RED, seg=8, rings=5)
    # タオル（しま）
    for i in range(6):
        box(mb, (0.9, -0.55 + i * 0.22, 0.01), (0.9, 0.22, 0.02), [hexc("#4fb8ff"), WHITE][i % 2])
    return build(mb, "Beach_Umbrella", sharp_deg=40)


def make_sand_castle():
    mb = MB()
    sand = lambda n: mixc(hexc("#e8cc8e"), hexc("#f3dda8"), sstep(-0.3, 0.6, n.z))  # noqa: E731
    rounded_box(mb, (0, 0, 0.2), (1.6, 1.4, 0.4), 0.06, sand)
    for sx in (-1, 1):
        for sy in (-1, 1):
            c = Vector((sx * 0.68, sy * 0.58, 0))
            lathe(mb, [(0.0, 0.0), (0.24, 0.0), (0.22, 0.75), (0.26, 0.78), (0.26, 0.86), (0.0, 0.86)], 14,
                  lambda t, a, p: mixc(hexc("#e2c487"), hexc("#f3dda8"), t), center=c)
    lathe(mb, [(0.0, 0.3), (0.38, 0.3), (0.34, 1.25), (0.4, 1.3), (0.4, 1.38), (0.0, 1.38)], 16,
          lambda t, a, p: mixc(hexc("#e2c487"), hexc("#f3dda8"), t))
    rod(mb, (0, 0, 1.38), (0, 0, 1.85), 0.015, WOOD_DARK)
    ids = [mb.v((0, 0, 1.85), RED), mb.v((0, 0, 1.68), RED), mb.v((0.3, 0, 1.76), RED)]
    mb.f(*ids)
    mb.f(ids[0], ids[2], ids[1])
    # バケツ
    lathe(mb, [(0.0, 0.0), (0.16, 0.0), (0.2, 0.26), (0.18, 0.26), (0.14, 0.03), (0.0, 0.03)], 14, lambda t, a, p: hexc("#4fb8ff"),
          center=Vector((1.05, 0.5, 0)))
    return build(mb, "Sand_Castle", sharp_deg=50)


def make_hut():
    """海の家（正面 = Unity の +z。床の上に 柱と かべ、わらの屋根）"""
    mb = MB()
    W, D = 3.4, 2.8
    box(mb, (0, 0, 0.3), (W + 0.4, D + 0.4, 0.2), lambda n: WOOD if n.z > 0.5 else WOOD_DARK)
    for sx in (-1, 1):
        for sy in (-1, 1):
            rod(mb, (sx * W / 2, sy * D / 2, 0), (sx * W / 2, sy * D / 2, 2.4), 0.09, WOOD_DARK, caps=False)
    bamboo = hexc("#d9c27a")
    for i in range(14):
        x = -W / 2 + W * (i + 0.5) / 14
        rod(mb, (x, -D / 2, 0.4), (x, -D / 2, 2.2), 0.075, bamboo if i % 2 else scalec(bamboo, 0.9), caps=False)
    for sx in (-1, 1):
        for i in range(11):
            y = -D / 2 + D * (i + 0.5) / 11
            rod(mb, (sx * W / 2, y, 0.4), (sx * W / 2, y, 2.2), 0.075, bamboo if i % 2 else scalec(bamboo, 0.9), caps=False)
    # 正面は ひらいていて、カウンター
    box(mb, (0, D / 2, 1.0), (W, 0.25, 0.12), WOOD)
    # わらの屋根
    straw = lambda t, a, p: mixc(hexc("#c9a95e"), hexc("#e8d08a"), t + 0.15 * math.sin(a * 12))  # noqa: E731
    lathe(mb, [(0.0, 2.2), (2.7, 2.1), (2.5, 2.25), (0.0, 3.6)], 4, straw, phase=math.pi / 4,
          m=Matrix.Diagonal((1.0, D / W + 0.1, 1.0, 1.0)))
    # 浮き輪
    ring = MB()
    torus(ring, 0.32, 0.1, lambda u, v, p: RED if int(u / (TAU / 8)) % 2 == 0 else WHITE, seg=24, rseg=8)
    mb.add(ring, Matrix.Translation(Vector((W / 2 + 0.12, 0.6, 1.4))) @ Matrix.Rotation(math.pi / 2, 4, "Y"))
    return build(mb, "Beach_Hut", sharp_deg=45)


def make_boat():
    mb = MB()
    hull = hexc("#4fb8ff")
    rounded_box(mb, (0, 0, 0.32), (1.2, 2.8, 0.6), 0.3, lambda n: hull if n.z < 0.6 else WHITE)
    rounded_box(mb, (0, 0, 0.5), (0.95, 2.5, 0.35), 0.2, lambda n: hexc("#8a5a3a"))
    box(mb, (0, 0.2, 0.62), (1.0, 0.25, 0.06), WOOD)
    for s in (-1, 1):
        rod(mb, (s * 0.35, -0.6, 0.66), (s * 0.95, 0.9, 0.2), 0.035, WOOD_DARK)
        uv_sphere(mb, (s * 0.97, 0.98, 0.18), 0.12, lambda n: WOOD, seg=8, rings=5, scale=(0.4, 1.2, 0.15))
    return build(mb, "Boat", sharp_deg=50)


def make_lighthouse():
    mb = MB()
    rnd = random.Random(8)
    for k in range(9):
        a = TAU * k / 9
        uv_sphere(mb, (math.cos(a) * 2.0, math.sin(a) * 2.0, 0.2), rnd.uniform(0.9, 1.3),
                  lambda n: mixc(hexc("#8f8a84"), hexc("#b8b2a8"), sstep(-0.2, 0.7, n.z)), seg=10, rings=6, scale=(1.2, 1.0, 0.7))
    h = 9.0
    prof = [(0.0, 0.0), (1.6, 0.0)]
    for i in range(1, 9):
        t = i / 8
        prof.append((mc.lerp(1.6, 1.05, t), h * t))
    prof.append((0.0, h))
    lathe(mb, prof, 20, lambda t, a, p: RED if int(p.z / 1.5) % 2 == 0 else WHITE)
    lathe(mb, [(0.0, h), (1.5, h), (1.5, h + 0.15), (0.0, h + 0.15)], 20, lambda t, a, p: hexc("#555a60"))
    lathe(mb, [(0.0, h + 0.1), (0.8, h + 0.1), (0.8, h + 1.2), (0.0, h + 1.2)], 12, lambda t, a, p: hexc("#fff3a0"))
    lathe(mb, [(0.0, h + 1.2), (1.0, h + 1.2), (0.0, h + 2.0)], 12, lambda t, a, p: RED)
    return build(mb, "Lighthouse", sharp_deg=50)


def make_ball():
    mb = MB()

    def colf(n):
        if abs(n.z) > 0.92:
            return WHITE
        seg = int((math.atan2(n.y, n.x) % TAU) / (TAU / 6))
        return BRIGHT[seg]
    uv_sphere(mb, (0, 0, 0.32), 0.32, colf, seg=24, rings=14)
    return build(mb, "Beach_Ball")


def make_picnic():
    mb = MB()
    for i in range(6):
        for j in range(6):
            c = RED if (i + j) % 2 == 0 else WHITE
            box(mb, (-0.9 + i * 0.36, -0.9 + j * 0.36, 0.01), (0.36, 0.36, 0.02), c)
    # かご
    box(mb, (0.3, 0.2, 0.2), (0.6, 0.42, 0.36), lambda n: hexc("#c8915a") if n.z < 0.5 else hexc("#a8743e"))
    tube(mb, [Vector((0.02, 0.2, 0.38)), Vector((0.3, 0.2, 0.68)), Vector((0.58, 0.2, 0.38))], [0.03, 0.03, 0.03], 6, lambda t, a, p, d: hexc("#a8743e"))
    # スイカ
    for k in range(3):
        a = -0.6 + k * 0.5
        m = Matrix.Translation(Vector((-0.45 + k * 0.08, -0.35 + k * 0.25, 0.03))) @ Matrix.Rotation(a, 4, "Z")
        w = MB()
        pts = [(0.0, 0.0)] + [(math.cos(math.pi * t / 8) * 0.22, math.sin(math.pi * t / 8) * 0.22) for t in range(9)]
        rind = hexc("#3fa955")
        fruit = hexc("#ff5a6e")
        base = [w.v((x, 0, z), fruit if math.hypot(x, z) < 0.18 else rind) for x, z in pts]
        for i in range(1, len(base) - 1):
            w.f(base[0], base[i], base[i + 1])
            w.f(base[0], base[i + 1], base[i])
        mb.add(w, m @ Matrix.Rotation(math.pi / 2, 4, "X") @ Matrix.Rotation(0, 4, "Z"))
    for k in range(3):
        uv_sphere(mb, (0.75 + k * 0.12, -0.5, 0.1), 0.1, lambda n: hexc("#ff7a3c"), seg=10, rings=6)
    return build(mb, "Picnic_Mat", sharp_deg=50)


def make_shell():
    mb = MB()
    col = hexc("#ffd0c4")
    for k in range(7):
        a = math.pi * (0.15 + 0.7 * k / 6)
        tip = Vector((math.cos(a) * 0.14, math.sin(a) * 0.14, 0.02))
        tube(mb, [Vector((0, 0, 0.01)), tip * 0.6 + Vector((0, 0, 0.03)), tip], [0.012, 0.03, 0.02], 6,
             lambda t, aa, p, d, k=k: mixc(col, hexc("#ff9f8a"), (k % 2) * 0.4))
    return build(mb, "Shell_A")


def make_starfish():
    mb = MB()
    col = hexc("#ff8a3c")
    for k in range(5):
        a = TAU * k / 5
        tip = Vector((math.cos(a) * 0.17, math.sin(a) * 0.17, 0.015))
        tube(mb, [Vector((0, 0, 0.025)), tip * 0.5 + Vector((0, 0, 0.025)), tip], [0.045, 0.03, 0.0], 6, lambda t, aa, p, d: mixc(col, hexc("#ffb26a"), t))
    uv_sphere(mb, (0, 0, 0.025), 0.05, lambda n: col, seg=8, rings=4, scale=(1, 1, 0.5))
    return build(mb, "Starfish")


def make_rock():
    rnd = random.Random(19)
    mb = MB()
    s = rnd.random() * 10

    def colf(n):
        c = mixc(hexc("#8d8276"), hexc("#b5aa9a"), sstep(-0.3, 0.7, n.z))
        return mixc(c, hexc("#6f8f6a"), sstep(0.6, 0.9, n.z + 0.2 * fbm(n, 3.0, 2, s)) * 0.5)
    uv_sphere(mb, (0, 0, 0.35), 1.0, colf, seg=16, rings=10, scale=(1.0, 0.85, 0.7),
              dent=lambda n: 1.0 + 0.14 * fbm(n * 1.0, 1.4, 3, s))
    return build(mb, "Rock_Beach", sharp_deg=60)


def make_stage(r=3.0, h=0.12):
    """木の デッキと、まわりに立てた サーフボード"""
    mb = MB()

    def colf(t, a, p):
        if p.z < h - 0.01:
            return WOOD_DARK
        plank = int((p.x + 10) / 0.4)
        return hexc("#e2b77c") if plank % 2 == 0 else hexc("#d4a66a")
    prof = [(0.0, 0.0), (r, 0.0), (r, h)] + [(r * i / 6.0 if i > 0 else 0.0, h) for i in range(6, -1, -1)]
    lathe(mb, prof, 40, colf)
    for k in range(6):
        a = TAU * k / 6 + TAU / 12
        c = Vector((math.cos(a) * (r + 0.35), math.sin(a) * (r + 0.35), 0.9))
        col = BRIGHT[k % len(BRIGHT)]
        uv_sphere(mb, c, 1.0, lambda n, col=col: rk.wind(mixc(col, WHITE, sstep(0.75, 0.95, abs(n.x))), 0.0), seg=14, rings=10,
                  scale=(0.28, 0.06, 1.0), rot=Matrix.Rotation(a + math.pi / 2, 4, "Z"))
    for k in range(10):
        a = TAU * k / 10
        uv_sphere(mb, (math.cos(a) * (r - 0.35), math.sin(a) * (r - 0.35), h + 0.02), 0.07, lambda n: hexc("#ffd0c4"), seg=8, rings=4,
                  scale=(1.0, 1.0, 0.35))
    return build(mb, "Beach_Stage", sharp_deg=50)


def makers(layout):
    return [
        lambda: make_ground(layout),
        lambda: make_sea(layout),
        make_backdrop,
        make_islands,
        make_palm,
        make_hibiscus,
        make_umbrella,
        make_sand_castle,
        make_hut,
        make_boat,
        make_lighthouse,
        make_ball,
        make_picnic,
        make_shell,
        make_starfish,
        make_rock,
        lambda: make_stage(layout["stage"]["r"], layout["stage"]["h"]),
    ]


def main():
    mc.run(makers(load_layout()), "beach_kit.blend")


if __name__ == "__main__":
    main()
