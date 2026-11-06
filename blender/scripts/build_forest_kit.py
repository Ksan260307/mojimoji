"""
もじもじ牧場 — 「もり」フィールドのアセット生成スクリプト

森の物（大きな かしの木・しらかば・赤いキノコ・切りかぶ・たおれた丸太・木いちごの しげみ・森の花・シダ・小さなキノコ・
丸太小屋・小川の橋・切りかぶのステージ）と、地面（こけと 落ち葉・土の道。北のはしに 小川の みぞ）・小川・遠くの山を作り、FBX を書き出す。
配置は unity/Assets/Resources/Fields/forest.json（小川 z = stream + 2 sin(0.12 x) は Unity の FieldLayoutData.StreamZ と同じ）。
松の木・岩・野の花・草は、牧場のキット（build_ranch_kit.py）のものを使う。

使い方:
  blender -b --factory-startup --python blender/scripts/build_forest_kit.py -- [fbx_out_dir] [blend_out]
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

LAYOUT_PATH = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", "forest.json")

MOSS = hexc("#6fb04c")
MOSS_DARK = hexc("#4f9640")
MOSS_LIGHT = hexc("#9ccd5e")
DIRT = hexc("#b48a5a")
LEAF_ORANGE = hexc("#d98a3c")
BARK = hexc("#8a5f3c")
BARK_DARK = hexc("#6b4a2e")
WOOD_LIGHT = hexc("#e2bc84")
LOG = hexc("#a0703f")
STREAM = hexc("#4fb6e0")
RED_CAP = hexc("#e8433c")
WHITE = hexc("#ffffff")


def load_layout(path=LAYOUT_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def stream_z(layout, x):
    return layout["stream"] + 2.0 * math.sin(x * 0.12)


# ---------------------------------------------------------------------------
# 地面・小川・遠くの景色
# ---------------------------------------------------------------------------
def make_ground(layout):
    flat = layout["flatRadius"]

    def height(x, z):
        r = math.hypot(x, z)
        d = abs(z - stream_z(layout, x))
        bed = -0.55 * sstep(2.4, 0.6, d)
        if r <= flat:
            return bed
        hills = sstep(flat, flat + 14.0, r) * (fbm(Vector((x, z, 0.0)), 0.04, 3, 2.0) * 0.5 + 0.5) * 7.0
        far = sstep(45.0, 95.0, r) * (fbm(Vector((x, z, 3.0)), 0.02, 3, 4.0) * 0.5 + 0.6) * 16.0
        # 小川のあたりは 丘を ひくく
        return bed + (hills + far) * sstep(0.5, 5.0, d)

    def color(x, z):
        n1 = fbm(Vector((x, z, 0.5)), 0.14, 3, 6.0)
        n2 = fbm(Vector((x, z, 1.5)), 0.55, 2, 9.0)
        c = mixc(MOSS, MOSS_DARK, sstep(-0.1, 0.4, n1))
        c = mixc(c, MOSS_LIGHT, sstep(0.2, 0.5, n2) * 0.5)
        # 落ち葉の まだら
        c = mixc(c, mixc(LEAF_ORANGE, hexc("#b8763a"), sstep(0.0, 0.5, n2)), sstep(0.32, 0.5, n1) * 0.65)
        pw = layout["pathWidth"] * 0.5
        d = rk.path_dist(layout, x, z)
        c = mixc(c, DIRT, sstep(pw + 0.3, pw - 0.2, d) * (0.85 + 0.15 * n2))
        ds = abs(z - stream_z(layout, x))
        c = mixc(c, hexc("#8a7a5a"), sstep(2.6, 1.2, ds))
        return with_alpha(c, 0.0)

    return mc.polar_ground("Forest_Ground", layout["groundRadius"], flat, height, color)


def make_stream(layout):
    """小川（x にそって 東西へ）。アルファ = 深さ（まん中 1、ふち 0）"""
    mb = MB()
    nx, nw = 120, 6
    rows = []
    for i in range(nx + 1):
        x = mc.lerp(-85.0, 85.0, i / nx)
        z0 = stream_z(layout, x)
        row = []
        for j in range(nw + 1):
            t = j / nw
            off = (t - 0.5) * 3.4
            row.append(mb.v(U(x, -0.2, z0 + off), with_alpha(STREAM, 1.0 - abs(t - 0.5) * 2.0)))
        rows.append(row)
    for i in range(nx):
        for j in range(nw):
            mb.f(rows[i][j], rows[i + 1][j], rows[i + 1][j + 1], rows[i][j + 1])
    ob = build(mb, "Forest_Stream")
    mc.faces_up(ob)
    return ob


def make_backdrop():
    return mc.backdrop_ring("Forest_Backdrop", [
        (110.0, 26, 16.0, 28.0, hexc("#3f7f4a"), hexc("#5f9f5a"), False),
        (165.0, 16, 30.0, 50.0, hexc("#7fa8c0"), hexc("#c4dae6"), True),
    ], seed=61)


# ---------------------------------------------------------------------------
# 木・しげみ・草花
# ---------------------------------------------------------------------------
def make_oak(seed=7):
    rnd = random.Random(seed)
    mb = MB()
    top = rk.trunk(mb, 3.2, 0.5, 0.3, rnd, lean=0.08)
    for k in range(3):
        a = TAU * k / 3 + rnd.uniform(-0.3, 0.3)
        b0 = Vector((top.x * 0.6, top.y * 0.6, 2.2 + k * 0.3))
        b1 = b0 + Vector((math.cos(a) * 1.3, math.sin(a) * 1.3, 1.0))
        tube(mb, [b0, b1], [0.16, 0.08], 8, lambda t, a2, p, d: with_alpha(BARK, 0.0))
    c = Vector((top.x, top.y, 4.6))
    blobs = [(c, 2.2)]
    for k in range(6):
        a = TAU * k / 6 + rnd.uniform(-0.3, 0.3)
        d = rnd.uniform(1.5, 1.9)
        blobs.append((c + Vector((math.cos(a) * d, math.sin(a) * d, rnd.uniform(-0.6, 0.4))), rnd.uniform(1.2, 1.6)))
    blobs.append((c + Vector((0, 0, 1.5)), 1.5))
    for p, r in blobs:
        rk.canopy_blob(mb, p, r, rnd, light=hexc("#9fd065"), base=hexc("#5fae48"), dark=hexc("#3c8a3c"))
    # 根もと
    for k in range(5):
        a = TAU * k / 5 + rnd.uniform(-0.2, 0.2)
        tube(mb, [Vector((0, 0, 0.5)), Vector((math.cos(a) * 0.7, math.sin(a) * 0.7, 0.05)), Vector((math.cos(a) * 0.9, math.sin(a) * 0.9, -0.05))],
             [0.22, 0.12, 0.0], 8, lambda t, a2, p, d: with_alpha(BARK_DARK, 0.0))
    return build(mb, "Tree_Oak")


def make_birch(seed=9):
    rnd = random.Random(seed)
    mb = MB()
    h = 4.2
    pts = [Vector((0, 0, -0.1 + (h + 0.1) * i / 8)) for i in range(9)]
    pts.append(pts[-1] + Vector((0, 0, 0.01)))
    radii = [mc.lerp(0.2, 0.11, i / 8) for i in range(9)] + [0.0]

    def bark(t, a, p, d):
        mark = math.sin(p.z * 9.0 + a * 2.0) > 0.86 or (math.sin(p.z * 23.0) > 0.93 and math.cos(a * 3) > 0.2)
        return with_alpha(hexc("#3a3436") if mark else hexc("#f2efe6"), 0.0)
    tube(mb, pts, radii, 10, bark)
    c = Vector((0, 0, 4.4))
    blobs = [(c, 1.1)]
    for k in range(5):
        a = TAU * k / 5 + rnd.uniform(-0.3, 0.3)
        blobs.append((c + Vector((math.cos(a) * 0.8, math.sin(a) * 0.8, rnd.uniform(-0.9, 0.5))), rnd.uniform(0.6, 0.85)))
    for p, r in blobs:
        rk.canopy_blob(mb, p, r, rnd, light=hexc("#e2e870"), base=hexc("#a6d256"), dark=hexc("#6fae46"), seg=12)
    return build(mb, "Tree_Birch")


def make_mushroom_red():
    mb = MB()
    lathe(mb, [(0.0, 0.0), (0.24, 0.0), (0.2, 0.3), (0.17, 0.8), (0.0, 0.82)], 14, lambda t, a, p: hexc("#f7efe0"))
    lathe(mb, [(0.0, 0.7), (0.72, 0.72), (0.74, 0.8), (0.6, 1.02), (0.3, 1.18), (0.0, 1.22)], 24,
          lambda t, a, p: hexc("#f5e7cf") if p.z < 0.75 else RED_CAP)
    rnd = random.Random(3)
    for k in range(9):
        a = rnd.uniform(0, TAU)
        tt = rnd.uniform(0.25, 0.85)
        r = mc.lerp(0.12, 0.66, tt)
        # かさの 表面の 高さ（外形を 直線で つなぐ）
        z = 1.22 - 0.04 * r / 0.3 if r < 0.3 else (1.18 - 0.16 * (r - 0.3) / 0.3 if r < 0.6 else 1.02 - 0.22 * (r - 0.6) / 0.14)
        uv_sphere(mb, (math.cos(a) * r, math.sin(a) * r, z + 0.01), rnd.uniform(0.07, 0.1), lambda n: WHITE, seg=8, rings=4, scale=(1, 1, 0.5))
    return build(mb, "Mushroom_Red")


def make_mushroom_small(seed=11):
    rnd = random.Random(seed)
    mb = MB()
    for k in range(3):
        a = TAU * k / 3
        c = Vector((math.cos(a) * 0.12, math.sin(a) * 0.12, 0))
        h = rnd.uniform(0.14, 0.26)
        cap = [hexc("#c8743c"), hexc("#e8433c"), hexc("#d9a55a")][k]
        lathe(mb, [(0.0, 0.0), (0.035, 0.0), (0.03, h), (0.0, h + 0.01)], 8, lambda t, aa, p: rk.wind(hexc("#f5ecd8"), 0.0), center=c)
        lathe(mb, [(0.0, h - 0.02), (0.1, h - 0.01), (0.07, h + 0.06), (0.0, h + 0.08)], 12, lambda t, aa, p, cap=cap: rk.wind(cap, 0.0), center=c)
    return build(mb, "Mushroom_Small")


def make_berry_bush(seed=13):
    rnd = random.Random(seed)
    mb = MB()
    for k in range(5):
        a = TAU * k / 5
        rk.canopy_blob(mb, Vector((math.cos(a) * 0.45, math.sin(a) * 0.38, 0.45 + rnd.uniform(-0.1, 0.1))), rnd.uniform(0.48, 0.62), rnd, seg=10,
                       light=hexc("#7fc85a"), base=hexc("#4f9e44"), dark=hexc("#2f7a3a"))
    rk.canopy_blob(mb, Vector((0, 0, 0.8)), 0.6, rnd, seg=10, light=hexc("#7fc85a"), base=hexc("#4f9e44"), dark=hexc("#2f7a3a"))
    for k in range(22):
        a = rnd.uniform(0, TAU)
        up = rnd.uniform(0, 1)
        p = Vector((math.cos(a) * mc.lerp(0.95, 0.5, up), math.sin(a) * mc.lerp(0.85, 0.45, up), mc.lerp(0.35, 1.25, up)))
        col = [hexc("#e8334c"), hexc("#5a4adf"), hexc("#ff6a8a")][k % 3]
        uv_sphere(mb, p, 0.07, lambda n, c=col: rk.wind(mixc(c, WHITE, sstep(0.5, 1.0, n.z) * 0.4), 0.4), seg=8, rings=5)
    return build(mb, "Bush_Berry")


def make_forest_flowers(seed=15):
    rnd = random.Random(seed)
    mb = MB()
    blue = hexc("#7a8cff")
    for k in range(9):
        a = rnd.uniform(0, TAU)
        d = rnd.uniform(0.0, 0.6)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        if k % 3 == 2:
            rk.daisy(mb, base, rnd.uniform(0.22, 0.3), WHITE, hexc("#ffcc33"), rnd)
            continue
        h = rnd.uniform(0.3, 0.42)
        top = base + Vector((0.06, 0, h))
        tube(mb, [base, base + Vector((0, 0, h * 0.7)), top], [0.014, 0.012, 0.01], 5, lambda t, aa, p, d: rk.wind(hexc("#3f8a3c"), t))
        for j in range(3):
            bp = top - Vector((0, 0, 0.07 * j)) + Vector((0.03 * j, 0, 0))
            lathe(mb, [(0.0, 0.0), (0.045, -0.01), (0.03, -0.06), (0.0, -0.065)], 8, lambda t, aa, p: rk.wind(blue, 0.9), center=bp)
    return build(mb, "Forest_Flowers")


def make_fern(seed=17):
    rnd = random.Random(seed)
    mb = MB()
    for k in range(7):
        a = TAU * k / 7 + rnd.uniform(-0.2, 0.2)
        L = rnd.uniform(0.5, 0.75)
        d = Vector((math.cos(a), math.sin(a), 0))
        pts = [Vector((0, 0, 0.02)) + d * (L * t) + Vector((0, 0, math.sin(t * math.pi * 0.8) * 0.35)) for t in [i / 7 for i in range(8)]]
        radii = [0.11 * math.sin(math.pi * min(1.0, (i / 7) * 1.1 + 0.05)) if i < 7 else 0.0 for i in range(8)]
        tube(mb, pts, radii, 6, lambda t, aa, p, dd: rk.wind(mixc(hexc("#3f9a45"), hexc("#8fd06a"), t), 0.2 + 0.8 * t), oval=(0.15, 1.0))
    return build(mb, "Fern")


# ---------------------------------------------------------------------------
# 森の物
# ---------------------------------------------------------------------------
def make_stump():
    mb = MB()

    def side(t, a, p):
        if p.z > 0.58:
            rr = math.hypot(p.x, p.y)
            return WOOD_LIGHT if int(rr / 0.08) % 2 == 0 else hexc("#cfa36a")
        return mixc(BARK_DARK, BARK, 0.5 + 0.5 * math.sin(a * 9))
    prof = [(0.0, 0.0), (0.82, 0.0), (0.72, 0.12), (0.68, 0.57), (0.66, 0.6)] + [(0.66 * i / 5 if i > 0 else 0.0, 0.6) for i in range(4, -1, -1)]
    lathe(mb, prof, 20, side)
    for k in range(5):
        a = TAU * k / 5 + 0.3
        tube(mb, [Vector((math.cos(a) * 0.5, math.sin(a) * 0.5, 0.25)), Vector((math.cos(a) * 0.95, math.sin(a) * 0.95, 0.02))],
             [0.14, 0.05], 8, lambda t, aa, p, d: BARK_DARK)
    return build(mb, "Tree_Stump")


def make_log():
    """たおれた丸太（Unity の x 方向に ねる）。切り口は 年輪、上は こけ"""
    mb = MB()
    L, r = 2.6, 0.35
    e = 0.04

    def colf(t, a, p):
        if p.z < 0.005 or p.z > L - 0.005:
            rr = math.hypot(p.x, p.y) / r
            return WOOD_LIGHT if rr < 0.2 or 0.55 < rr < 0.8 else hexc("#c99a5e") if rr < 0.95 else BARK_DARK
        c = mixc(LOG, BARK_DARK, 0.5 + 0.5 * math.sin(a * 7 + p.z * 3))
        # 上（ローカルの -x）は こけ
        return mixc(c, MOSS, sstep(-0.45, -0.85, p.x / r) * 0.85)
    prof = [(0.0, 0.0), (0.35 * r, 0.0), (0.7 * r, 0.0), (r * 0.97, 0.0), (r, e), (r, L - e), (r * 0.97, L), (0.7 * r, L), (0.35 * r, L), (0.0, L)]
    m = Matrix.Translation(Vector((-L / 2, 0, r))) @ Matrix.Rotation(math.pi / 2, 4, "Y")
    lathe(mb, prof, 16, colf, m=m)
    sm = MB()
    lathe(sm, [(0.0, 0.0), (0.04, 0.0), (0.03, 0.16), (0.0, 0.17)], 8, lambda t, a, p: hexc("#f5ecd8"))
    lathe(sm, [(0.0, 0.14), (0.11, 0.15), (0.08, 0.22), (0.0, 0.24)], 12, lambda t, a, p: hexc("#c8743c"))
    mb.add(sm, Matrix.Translation(Vector((0.4, 0.0, 2 * r - 0.03))))
    return build(mb, "Log_Fallen")


def make_cabin():
    """丸太小屋（正面 = Unity の +z。配置で 広場を向ける）"""
    mb = MB()
    W, D, H = 4.6, 3.6, 2.4
    box(mb, (0, 0, 0.12), (W + 0.3, D + 0.3, 0.24), hexc("#8f8a84"))
    n = 8
    for i in range(n):
        z = 0.24 + (i + 0.5) * H / n
        rr = H / n * 0.55
        for sy in (-1, 1):
            tube(mb, [Vector((-W / 2 - 0.25, sy * D / 2, z)), Vector((W / 2 + 0.25, sy * D / 2, z))], [rr, rr], 10, lambda t, a, p, d: mixc(LOG, BARK, 0.5 + 0.5 * math.sin(a * 5)))
        for sx in (-1, 1):
            tube(mb, [Vector((sx * W / 2, -D / 2 - 0.25, z + rr * 0.5)), Vector((sx * W / 2, D / 2 + 0.25, z + rr * 0.5))], [rr, rr], 10,
                 lambda t, a, p, d: mixc(LOG, BARK, 0.5 + 0.5 * math.sin(a * 5)))
    # 切妻
    gable = [(-W / 2, H + 0.24), (W / 2, H + 0.24), (0, H + 1.8)]
    for sy in (-1, 1):
        mc.extrude_profile(mb, gable, 0.2, LOG, BARK, m=Matrix.Translation(Vector((0, sy * (D / 2), 0))))
    # 屋根
    roof = hexc("#5a7a4a")
    rk.slab(mb, (-W / 2 - 0.5, H + 0.05), (0, H + 1.95), -D / 2 - 0.4, D / 2 + 0.4, 0.2, roof)
    rk.slab(mb, (0, H + 1.95), (W / 2 + 0.5, H + 0.05), -D / 2 - 0.4, D / 2 + 0.4, 0.2, roof)
    # 戸・窓（正面 = 設計の +Y）
    fy = D / 2 + 0.2
    box(mb, (0, fy, 1.1), (1.0, 0.1, 1.7), hexc("#8a5a34"))
    uv_sphere(mb, (0.35, fy + 0.06, 1.05), 0.06, lambda n: hexc("#ffcf3f"), seg=8, rings=5)
    for sx in (-1, 1):
        box(mb, (sx * 1.5, fy, 1.5), (0.8, 0.08, 0.7), hexc("#ffe9a8"))
        box(mb, (sx * 1.5, fy + 0.03, 1.5), (0.9, 0.06, 0.08), WOOD_LIGHT)
        box(mb, (sx * 1.5, fy + 0.03, 1.5), (0.08, 0.06, 0.8), WOOD_LIGHT)
    # えんとつ
    box(mb, (-1.3, -0.6, H + 1.6), (0.5, 0.5, 1.3), hexc("#9a8a7a"))
    # 小屋の前の まき
    for k in range(3):
        rod(mb, (1.9 + k * 0.05, fy + 0.3, 0.12 + k * 0.2), (2.5 + k * 0.05, fy + 0.3, 0.12 + k * 0.2), 0.09, LOG)
    return build(mb, "Forest_Cabin", sharp_deg=45)


def make_bridge():
    """小川の 木の橋（Unity の z 方向に わたる）"""
    mb = MB()
    L, Wd = 5.6, 1.5
    n = 14
    for i in range(n):
        t = (i + 0.5) / n
        y = (t - 0.5) * L
        z = 0.15 + math.sin(t * math.pi) * 0.6
        box(mb, (0, y, z), (Wd, L / n * 0.92, 0.1), WOOD_LIGHT if i % 2 else hexc("#cfa36a"))
    for sx in (-1, 1):
        pts = [Vector((sx * Wd / 2, (t - 0.5) * L, 0.95 + math.sin(t * math.pi) * 0.6)) for t in [i / 10 for i in range(11)]]
        tube(mb, pts, [0.05] * len(pts), 8, lambda t, a, p, d: LOG)
        for i in range(6):
            t = i / 5
            p = Vector((sx * Wd / 2, (t - 0.5) * L, 0.15 + math.sin(t * math.pi) * 0.6))
            rod(mb, p - Vector((0, 0, 0.3)), p + Vector((0, 0, 0.8)), 0.06, BARK)
    return build(mb, "Forest_Bridge", sharp_deg=45)


def make_stage(r=3.0, h=0.16):
    """大きな 切りかぶの ステージ（年輪）と、まわりの キノコと ちょうちん"""
    mb = MB()

    def colf(t, a, p):
        if p.z < h - 0.01:
            return mixc(BARK_DARK, BARK, 0.5 + 0.5 * math.sin(a * 14))
        rr = math.hypot(p.x, p.y)
        return WOOD_LIGHT if int(rr / 0.3) % 2 == 0 else hexc("#d9ae74")
    prof = [(0.0, 0.0), (r, 0.0), (r, h)] + [(r * i / 8.0 if i > 0 else 0.0, h) for i in range(8, -1, -1)]
    lathe(mb, prof, 48, colf)
    rnd = random.Random(21)
    for k in range(8):
        a = TAU * k / 8 + TAU / 16
        c = Vector((math.cos(a) * (r + 0.45), math.sin(a) * (r + 0.45), 0))
        if k % 2 == 0:
            cap = [RED_CAP, hexc("#ffb03c"), hexc("#b38bff"), hexc("#ff7ac8")][(k // 2) % 4]
            hgt = rnd.uniform(0.45, 0.7)
            lathe(mb, [(0.0, 0.0), (0.12, 0.0), (0.1, hgt), (0.0, hgt + 0.01)], 10, lambda t, aa, p: hexc("#f5ecd8"), center=c)
            lathe(mb, [(0.0, hgt - 0.05), (0.32, hgt - 0.02), (0.22, hgt + 0.16), (0.0, hgt + 0.2)], 14, lambda t, aa, p, cap=cap: cap, center=c)
        else:
            rod(mb, c, c + Vector((0, 0, 1.3)), 0.04, BARK_DARK)
            uv_sphere(mb, c + Vector((0, 0, 1.42)), 0.16, lambda n: mixc(hexc("#ffe066"), hexc("#fff7c0"), sstep(-0.3, 0.8, n.z)), seg=10, rings=6,
                      scale=(1, 1, 1.25))
    return build(mb, "Forest_Stage", sharp_deg=50)


def makers(layout):
    return [
        lambda: make_ground(layout),
        lambda: make_stream(layout),
        make_backdrop,
        make_oak,
        make_birch,
        make_mushroom_red,
        make_mushroom_small,
        make_berry_bush,
        make_forest_flowers,
        make_fern,
        make_stump,
        make_log,
        make_cabin,
        make_bridge,
        lambda: make_stage(layout["stage"]["r"], layout["stage"]["h"]),
    ]


def main():
    mc.run(makers(load_layout()), "forest_kit.blend")


if __name__ == "__main__":
    main()
