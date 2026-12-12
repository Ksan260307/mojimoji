"""
もじもじ牧場 — 「うちゅう」フィールドのアセット生成スクリプト

うちゅうの物（ロケット・空とぶ円ばん・星の実の なる木・光る結晶・光る花・パラボラアンテナ・ランプ・ジャンプ台・
むらさきの岩・小石・光る芽・星の いずみ・光る ステージ）と、地面（月の ような クレーター）・遠くの 岩山・空の 惑星 を作り、FBX を書き出す。
配置は unity/Assets/Resources/Fields/space.json（星の いずみは pond の位置と大きさ）。

光る物（Unity の MojiAssets.GlowKits）は、頂点カラーのアルファ = 光の強さ。光らない所は かならず アルファ 0 にする（solid()）。

使い方:
  blender -b --factory-startup --python blender/scripts/build_space_kit.py -- [fbx_out_dir] [blend_out]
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
from moji_common import (MB, TAU, U, box, build, extrude_profile, fbm, hexc, lathe, mixc, rod, scalec, sstep, tube,  # noqa: E402
                         uv_sphere, with_alpha)

LAYOUT_PATH = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", "space.json")


def S(h):
    """光らない色"""
    return with_alpha(hexc(h), 0.0)


def solid(c):
    return with_alpha(c, 0.0)


def glow(c, w=1.0):
    """光る色（アルファ = 光の強さ）"""
    return with_alpha(c, w)


MOON = S("#b3a3e6")
MOON_DARK = S("#9483d2")
MOON_LIGHT = S("#cbbdf3")
PATH = S("#e6dcff")
METAL = S("#dcd8ee")
METAL_DARK = S("#9a94b8")
RED = S("#ef4f5f")
WHITE = S("#ffffff")
ROCK = S("#7d6cb8")
TEAL = S("#3fb8b0")
STEM = S("#4fa89a")
CYAN = hexc("#7ff0ff")
PINK = hexc("#ff8fd8")
YELLOW = hexc("#ffe066")
LILAC = hexc("#c8a8ff")
GLOWS = [CYAN, PINK, YELLOW, LILAC]


def load_layout(path=LAYOUT_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def craters(layout, seed=91):
    """外の 地面の クレーター（x, z, 半径）"""
    rnd = random.Random(seed)
    flat = layout["flatRadius"]
    out = []
    while len(out) < 26:
        a = rnd.uniform(0, TAU)
        r = rnd.uniform(flat + 4.0, 85.0)
        cr = rnd.uniform(3.0, 9.0)
        x, z = math.sin(a) * r, math.cos(a) * r
        if abs(x) < 8 and z < 0:
            continue  # 入り口の 道は あける
        out.append((x, z, cr))
    return out


def painted_craters(layout, seed=92):
    """あそぶ所の 地面に ぬる クレーターの もよう（平らなまま）"""
    rnd = random.Random(seed)
    out = []
    R = layout["playRadius"]
    while len(out) < 14:
        a = rnd.uniform(0, TAU)
        r = rnd.uniform(6.5, R - 1.0)
        out.append((math.sin(a) * r, math.cos(a) * r, rnd.uniform(0.6, 1.6)))
    return out


# ---------------------------------------------------------------------------
# 地面・遠くの 岩山・惑星
# ---------------------------------------------------------------------------
def make_ground(layout):
    flat = layout["flatRadius"]
    cs = craters(layout)
    pcs = painted_craters(layout)
    pond = layout.get("pond")

    def height(x, z):
        r = math.hypot(x, z)
        if r <= flat:
            return 0.0
        k = sstep(flat, flat + 12.0, r)
        h = k * ((fbm(Vector((x, z, 0.0)), 0.04, 3, 31.0) * 0.5 + 0.5) * 5.0 + 0.3)
        for cx, cz, cr in cs:
            d = math.hypot(x - cx, z - cz) / cr
            if d < 1.8:
                bowl = -0.55 * max(0.0, 1.0 - d * d)
                rim = 0.32 * math.exp(-((d - 1.0) / 0.28) ** 2)
                h += k * cr * (bowl + rim)
        far = sstep(50.0, 100.0, r) * (fbm(Vector((x, z, 3.0)), 0.02, 3, 32.0) * 0.5 + 0.6) * 18.0
        return h + far

    def color(x, z):
        n1 = fbm(Vector((x, z, 0.5)), 0.13, 3, 33.0)
        n2 = fbm(Vector((x, z, 1.5)), 0.5, 2, 34.0)
        c = mixc(MOON, MOON_DARK, sstep(-0.1, 0.45, n1) * 0.8)
        c = mixc(c, MOON_LIGHT, sstep(0.2, 0.5, n2) * 0.5)
        for cx, cz, cr in pcs:
            d = math.hypot(x - cx, z - cz) / cr
            if d < 1.3:
                c = mixc(c, MOON_DARK, sstep(1.0, 0.7, d) * 0.6)
                c = mixc(c, MOON_LIGHT, math.exp(-((d - 1.05) / 0.12) ** 2) * 0.8)
        for cx, cz, cr in cs:
            d = math.hypot(x - cx, z - cz) / cr
            if d < 1.3:
                c = mixc(c, MOON_DARK, sstep(1.0, 0.5, d) * 0.5)
        d = rk.path_dist(layout, x, z)
        pw = layout["pathWidth"] * 0.5
        c = mixc(c, PATH, sstep(pw + 0.3, pw - 0.2, d) * 0.9)
        if pond:
            dp = math.hypot(x - pond["x"], z - pond["z"])
            c = mixc(c, S("#8a76d6"), sstep(pond["r"] + 1.2, pond["r"] + 0.3, dp))
        return solid(c)

    return mc.polar_ground("Space_Ground", layout["groundRadius"], flat, height, color)


def make_backdrop():
    return mc.backdrop_ring("Space_Backdrop", [
        (110.0, 20, 14.0, 30.0, hexc("#6b5bb0"), hexc("#a291e2"), False),
        (168.0, 14, 26.0, 50.0, hexc("#4c4194"), hexc("#7f70c8"), False),
    ], seed=93)


def make_planets():
    """空に うかぶ 惑星（わっかの ある 大きな星と、小さな 月 2 つ）"""
    mb = MB()
    c = U(-110.0, 78.0, 170.0)
    R = 34.0

    def band(n):
        s = math.sin(n.z * 9.0 + math.sin(n.x * 3.0) * 0.6)
        col = mixc(hexc("#ffb38a"), hexc("#ffd9a6"), sstep(-0.4, 0.4, s))
        return mixc(col, hexc("#f08aa8"), sstep(0.7, 0.95, abs(math.sin(n.z * 4.0))) * 0.7)
    uv_sphere(mb, c, R, band, seg=40, rings=24)
    tilt = Matrix.Translation(c) @ Matrix.Rotation(0.38, 4, "X") @ Matrix.Rotation(-0.25, 4, "Y")

    def ring_col(t, a, p):
        rr = math.hypot(p.x, p.y)
        return mixc(hexc("#f6e2c4"), hexc("#d8b8f0"), 0.5 + 0.5 * math.sin(rr * 0.55))
    radii = [R * 1.3, R * 1.45, R * 1.6, R * 1.75, R * 1.95]
    lathe(mb, [(r, 0.0) for r in radii], 72, ring_col, m=tilt)            # 下むき
    lathe(mb, [(r, 0.0) for r in reversed(radii)], 72, ring_col, m=tilt)  # 上むき
    # 小さな 月
    uv_sphere(mb, U(150.0, 52.0, 110.0), 11.0, lambda n: mixc(hexc("#5fd0c0"), hexc("#b8f4e8"), sstep(-0.3, 0.8, n.z + 0.3 * math.sin(n.x * 7))),
              seg=24, rings=14)
    uv_sphere(mb, U(60.0, 98.0, -190.0), 7.0, lambda n: mixc(hexc("#ff9ac8"), hexc("#ffd6ea"), sstep(-0.2, 0.8, n.z)), seg=20, rings=12)
    return build(mb, "Space_Planets")


def lit_disc(mb, r, h, bands, side_col, top_col, seg=48):
    """円い 台。上の面に 光る わ（bands = [(外の半径, 内の半径, 色), ...]）。色の さかいめは くっきり"""
    prof = [(0.0, 0.0), (r, 0.0), (r, h), (r - 0.01, h)]
    cols = [side_col, side_col, side_col, top_col]
    for ro, ri, c in sorted(bands, key=lambda b: -b[0]):
        prof += [(ro + 0.01, h), (ro, h), (ri, h), (ri - 0.01, h)]
        cols += [top_col, glow(c), glow(c), top_col]
    prof.append((0.0, h))
    cols.append(top_col)
    n = len(prof)
    lathe(mb, prof, seg, lambda t, a, p: cols[round(t * (n - 1))])


# ---------------------------------------------------------------------------
# ロケット・円ばん・アンテナ・ランプ・ジャンプ台
# ---------------------------------------------------------------------------
def make_rocket():
    """ロケット（白と赤。まるい 窓が 光る。前 = +y）"""
    mb = MB()
    z0 = 0.9

    def body(t, a, p):
        z = p.z
        if z > 5.2:
            return RED
        if 1.6 < z < 1.9 or 3.9 < z < 4.15:
            return RED
        return mixc(METAL, WHITE, 0.6 + 0.4 * math.sin(a))
    prof = [(0.0, z0 - 0.2), (0.55, z0 - 0.15), (0.85, z0 + 0.3), (1.0, 1.6), (1.02, 3.0), (0.95, 4.2), (0.78, 5.0), (0.52, 5.6),
            (0.25, 6.1), (0.0, 6.4)]
    lathe(mb, prof, 28, body)
    # 窓（光る）
    for zz, rr in ((3.3, 0.36), (2.3, 0.24)):
        y = 1.02
        lathe(mb, [(0.0, -0.02), (rr + 0.08, -0.02), (rr + 0.08, 0.06), (rr, 0.06), (0.0, 0.06)], 20, lambda t, a, p: METAL_DARK,
              m=Matrix.Translation(Vector((0, y - 0.04, zz))) @ Matrix.Rotation(-math.pi / 2, 4, "X"))
        uv_sphere(mb, (0, y + 0.02, zz), rr, lambda n: glow(mixc(CYAN, hexc("#ffffff"), sstep(0.3, 0.9, n.z) * 0.5), 1.0), seg=14, rings=8,
                  scale=(1.0, 0.25, 1.0))
    # はね（3 まい）と 足
    for k in range(3):
        a = TAU * k / 3 + math.pi / 2 + math.pi / 3
        m = Matrix.Rotation(a, 4, "Z")
        extrude_profile(mb, [(0.8, 0.0), (1.85, -0.1), (1.75, 0.5), (0.95, 2.4), (0.8, 2.4)], 0.16, RED, scalec(RED, 0.85),
                        m=m @ Matrix.Translation(Vector((0, 0, 0.1))))
        foot = m @ Vector((1.9, 0, 0.0))
        lathe(mb, [(0.0, 0.0), (0.28, 0.0), (0.22, 0.14), (0.0, 0.16)], 12, lambda t, a2, p: METAL_DARK, center=foot)
    # ふん射口（中が 光る）
    lathe(mb, [(0.0, z0 - 0.45), (0.5, z0 - 0.75), (0.62, z0 - 0.75), (0.42, z0 - 0.25), (0.0, z0 - 0.25)], 18,
          lambda t, a, p: glow(hexc("#ffb03c"), 1.0) if t < 0.3 else METAL_DARK)
    return build(mb, "Rocket", sharp_deg=50)


def make_saucer():
    """空とぶ 円ばん（すわって ひるね できる。ふちの ライトが 光る）"""
    mb = MB()
    z = 1.1
    prof = [(0.0, z - 0.35), (1.0, z - 0.3), (2.1, z - 0.05), (2.3, z + 0.05), (2.05, z + 0.25), (1.2, z + 0.45), (0.0, z + 0.5)]
    lathe(mb, prof, 40, lambda t, a, p: mixc(METAL_DARK, METAL, sstep(z - 0.2, z + 0.4, p.z)))
    uv_sphere(mb, (0, 0, z + 0.45), 1.0, lambda n: glow(mixc(hexc("#9fe8ff"), hexc("#e8fbff"), sstep(0.2, 0.9, n.z)), 0.55), seg=20, rings=10,
              scale=(1.0, 1.0, 0.75))
    for k in range(12):
        a = TAU * k / 12
        uv_sphere(mb, (math.cos(a) * 2.22, math.sin(a) * 2.22, z + 0.07), 0.11, lambda n, c=GLOWS[k % 4]: glow(c, 1.0), seg=8, rings=5)
    for k in range(3):
        a = TAU * k / 3 + 0.4
        top = Vector((math.cos(a) * 1.0, math.sin(a) * 1.0, z - 0.3))
        foot = Vector((math.cos(a) * 1.6, math.sin(a) * 1.6, 0.05))
        rod(mb, top, foot, 0.06, METAL_DARK, seg=8)
        lathe(mb, [(0.0, 0.0), (0.24, 0.0), (0.18, 0.1), (0.0, 0.12)], 10, lambda t, a2, p: METAL_DARK, center=foot - Vector((0, 0, 0.05)))
    return build(mb, "Saucer", sharp_deg=50)


def make_dish():
    """パラボラアンテナ（先っぽが 光る）"""
    mb = MB()
    box(mb, (0, 0, 0.3), (1.0, 1.0, 0.6), METAL_DARK)
    lathe(mb, [(0.0, 0.6), (0.12, 0.6), (0.1, 1.6), (0.0, 1.6)], 10, lambda t, a, p: METAL)
    m = Matrix.Translation(Vector((0, 0.15, 1.65))) @ Matrix.Rotation(-0.75, 4, "X")
    lathe(mb, [(0.0, 0.0), (0.7, 0.22), (1.35, 0.62), (1.3, 0.66), (0.68, 0.3), (0.0, 0.1)], 28,
          lambda t, a, p: WHITE if t < 0.5 else mixc(METAL, WHITE, 0.5), m=m)
    for k in range(3):
        a = TAU * k / 3
        rod(mb, m @ Vector((math.cos(a) * 1.2, math.sin(a) * 1.2, 0.6)), m @ Vector((0, 0, 1.3)), 0.025, METAL_DARK, seg=6)
    uv_sphere(mb, m @ Vector((0, 0, 1.36)), 0.13, lambda n: glow(hexc("#ff5a7a"), 1.0), seg=10, rings=6)
    return build(mb, "Space_Dish", sharp_deg=50)


def make_lamp():
    mb = MB()
    lathe(mb, [(0.0, 0.0), (0.22, 0.0), (0.2, 0.12), (0.07, 0.2), (0.05, 1.9), (0.12, 2.0), (0.0, 2.0)], 12, lambda t, a, p: METAL_DARK)
    uv_sphere(mb, (0, 0, 2.25), 0.26, lambda n: glow(mixc(CYAN, hexc("#ffffff"), sstep(0.2, 1.0, n.z) * 0.5), 1.0), seg=14, rings=8)
    lathe(mb, [(0.0, 2.48), (0.18, 2.48), (0.0, 2.6)], 12, lambda t, a, p: METAL_DARK)
    return build(mb, "Space_Lamp")


def make_pad():
    """ジャンプ台（光る わの もよう）"""
    mb = MB()
    lit_disc(mb, 1.5, 0.16, [(1.25, 1.08, CYAN), (0.7, 0.5, PINK)], METAL_DARK, METAL, seg=36)
    return build(mb, "Space_Pad", sharp_deg=50)


# ---------------------------------------------------------------------------
# 木・結晶・花・岩・芽
# ---------------------------------------------------------------------------
def make_tree_star(seed=41):
    """星の実の なる木（ねじれた みき と、ふわふわの 葉。光る 実が ぶらさがる）"""
    rnd = random.Random(seed)
    mb = MB()
    pts = []
    for i in range(9):
        t = i / 8
        pts.append(Vector((math.sin(t * 5.0) * 0.25 * t, math.cos(t * 4.0) * 0.2 * t - 0.2 * t, -0.1 + 3.0 * t)))
    tube(mb, pts, [mc.lerp(0.32, 0.14, i / 8) for i in range(9)], 10,
         lambda t, a, p, d: S("#5a4fa8") if math.sin(a * 2 + p.z * 4) > 0.3 else S("#7464c4"))
    top = pts[-1]
    blobs = [(top + Vector((0, 0, 0.7)), 1.3)]
    for k in range(5):
        a = TAU * k / 5 + rnd.uniform(-0.3, 0.3)
        blobs.append((top + Vector((math.cos(a) * 1.1, math.sin(a) * 1.1, rnd.uniform(-0.1, 0.6))), rnd.uniform(0.8, 1.0)))
    for p, r in blobs:
        uv_sphere(mb, p, r, lambda n: solid(mixc(hexc("#e07ac8"), hexc("#ffc4ec"), sstep(-0.4, 0.8, n.z))), seg=14, rings=8,
                  dent=lambda n: 1.0 + 0.06 * math.sin(n.x * 6) * math.sin(n.y * 5))
    for k in range(14):
        p, r = blobs[1 + k % 5]
        a = rnd.uniform(0, TAU)
        hang = p + Vector((math.cos(a) * r * 0.92, math.sin(a) * r * 0.92, -r * 0.45))
        rod(mb, hang, hang - Vector((0, 0, 0.3)), 0.015, S("#5a4fa8"), seg=4)
        c = hang - Vector((0, 0, 0.42))
        col = YELLOW if k % 2 == 0 else hexc("#ffb3e6")
        for j in range(5):
            aa = TAU * j / 5
            uv_sphere(mb, c + Vector((math.cos(aa) * 0.09, 0, math.sin(aa) * 0.09)), 0.09, lambda n, col=col: glow(col, 1.0), seg=6, rings=4,
                      scale=(1.3, 0.6, 0.6), rot=Matrix.Rotation(-aa, 4, "Y"))
        uv_sphere(mb, c, 0.08, lambda n, col=col: glow(col, 1.0), seg=8, rings=5)
    return build(mb, "Tree_Star")


def crystal(mb, base, direction, w, h, col, glow_w=0.85):
    """六角の 結晶 1 本"""
    d = Vector(direction).normalized()
    m = Matrix.Translation(Vector(base)) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
    lathe(mb, [(0.0, -0.2), (w, -0.2), (w, h), (0.0, h + w * 1.3)], 6,
          lambda t, a, p: glow(mixc(scalec(col, 0.75), mixc(col, hexc("#ffffff"), 0.35), t), glow_w * (0.4 + 0.6 * t)), m=m, phase=0.3)


def make_crystal(seed=43):
    rnd = random.Random(seed)
    mb = MB()
    cols = [CYAN, LILAC, PINK]
    crystal(mb, (0, 0, 0), (0, 0, 1), 0.3, 1.7, cols[0])
    for k in range(6):
        a = TAU * k / 6 + rnd.uniform(-0.2, 0.2)
        d = (math.cos(a) * 0.5, math.sin(a) * 0.5, 1.0)
        crystal(mb, (math.cos(a) * 0.3, math.sin(a) * 0.3, 0), d, rnd.uniform(0.14, 0.22), rnd.uniform(0.6, 1.2), cols[k % 3])
    uv_sphere(mb, (0, 0, 0.0), 0.7, lambda n: solid(mixc(ROCK, scalec(ROCK, 1.2), sstep(-0.3, 0.8, n.z))), seg=12, rings=6,
              scale=(1.0, 1.0, 0.4))
    return build(mb, "Space_Crystal", sharp_deg=40)


def make_flowers(seed=45):
    """光る花（くるんと まがった くき と、まるい 光の つぼみ）"""
    rnd = random.Random(seed)
    mb = MB()
    for k in range(7):
        a = TAU * k / 7 + rnd.uniform(-0.3, 0.3)
        d = rnd.uniform(0.1, 0.55)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        h = rnd.uniform(0.55, 1.05)
        bend = Vector((math.cos(a) * 0.25, math.sin(a) * 0.25, 0))
        pts = [base, base + Vector((0, 0, h * 0.5)) + bend * 0.3, base + Vector((0, 0, h)) + bend, base + Vector((0, 0, h * 1.05)) + bend * 1.3]
        tube(mb, pts, [0.035, 0.03, 0.025, 0.02], 6, lambda t, aa, p, dd: STEM)
        col = GLOWS[k % 4]
        uv_sphere(mb, pts[-1] + Vector((0, 0, 0.08)), 0.13, lambda n, col=col: glow(mixc(col, hexc("#ffffff"), sstep(0.3, 1.0, n.z) * 0.4), 1.0),
                  seg=10, rings=6)
        leaf = base + Vector((0, 0, h * 0.3))
        uv_sphere(mb, leaf + bend * 0.5, 0.14, lambda n: solid(mixc(STEM, S("#7fd8c0"), sstep(0.0, 1.0, n.z))), seg=8, rings=4,
                  scale=(1.4, 0.5, 0.2), rot=Matrix.Rotation(a, 4, "Z"))
    return build(mb, "Space_Flowers")


def make_rock(seed=47):
    rnd = random.Random(seed)
    mb = MB()
    s = rnd.random() * 10

    def colf(n):
        c = mixc(scalec(ROCK, 0.85), scalec(ROCK, 1.2), sstep(-0.3, 0.7, n.z))
        return mixc(c, S("#5a4b98"), sstep(0.55, 0.7, fbm(n, 2.5, 2, s) + 0.4) * 0.6)
    uv_sphere(mb, (0, 0, 0.5), 1.0, colf, seg=16, rings=10, scale=(1.2, 0.95, 0.9), dent=lambda n: 1.0 + 0.14 * fbm(n, 1.3, 3, s))
    uv_sphere(mb, (0.95, -0.3, 0.2), 0.5, colf, seg=12, rings=8, dent=lambda n: 1.0 + 0.12 * fbm(n, 1.6, 3, s + 3))
    return build(mb, "Space_Rock", sharp_deg=60)


def make_pebbles(seed=49):
    rnd = random.Random(seed)
    mb = MB()
    for k in range(4):
        a = rnd.uniform(0, TAU)
        d = rnd.uniform(0.0, 0.4)
        r = rnd.uniform(0.12, 0.26)
        uv_sphere(mb, (math.cos(a) * d, math.sin(a) * d, r * 0.3), r, lambda n: mixc(scalec(ROCK, 1.1), scalec(ROCK, 1.35), sstep(-0.3, 0.8, n.z)),
                  seg=8, rings=5, scale=(1.2, 1.0, 0.7))
    return build(mb, "Space_Pebbles", sharp_deg=60)


def make_sprout(seed=51):
    """光る 芽（地面に ちらす）"""
    rnd = random.Random(seed)
    mb = MB()
    for k in range(3):
        a = TAU * k / 3 + rnd.uniform(-0.4, 0.4)
        base = Vector((math.cos(a) * 0.06, math.sin(a) * 0.06, -0.02))
        tip = base + Vector((math.cos(a) * 0.08, math.sin(a) * 0.08, rnd.uniform(0.18, 0.32)))
        tube(mb, [base, tip], [0.025, 0.015], 5, lambda t, aa, p, d: STEM)
        col = GLOWS[(k + seed) % 4]
        uv_sphere(mb, tip, 0.045, lambda n, col=col: glow(col, 1.0), seg=6, rings=4)
    return build(mb, "Space_Sprout")


# ---------------------------------------------------------------------------
# 星の いずみ・ステージ
# ---------------------------------------------------------------------------
def make_star_rim(r=3.6):
    """星の いずみの ふち（岩と 小さな 光る結晶）"""
    rnd = random.Random(53)
    mb = MB()
    n = 22
    for k in range(n):
        a = TAU * k / n + rnd.uniform(-0.05, 0.05)
        rr = r + rnd.uniform(0.05, 0.3)
        p = Vector((math.cos(a) * rr, math.sin(a) * rr, 0.05))
        uv_sphere(mb, p, rnd.uniform(0.32, 0.48), lambda nn: solid(mixc(scalec(ROCK, 0.9), scalec(ROCK, 1.25), sstep(-0.2, 0.7, nn.z))),
                  seg=10, rings=6, scale=(1.3, 1.0, 0.55), rot=Matrix.Rotation(a, 4, "Z"))
        if k % 3 == 0:
            out = Vector((math.cos(a), math.sin(a), 0))
            crystal(mb, p + out * 0.15, out * 0.4 + Vector((0, 0, 1)), rnd.uniform(0.1, 0.16), rnd.uniform(0.35, 0.7), GLOWS[k % 4])
    return build(mb, "Star_Rim", sharp_deg=60)


def make_star_water(r=3.75):
    """星の いずみの 水面（アルファ = 深さ。Unity の 水シェーダーが むらさきに ぬる）"""
    mb = MB()
    col = hexc("#c8a8ff")
    rings = []
    nr, seg = 8, 48
    for i in range(nr + 1):
        t = i / nr
        if i == 0:
            rings.append([mb.v((0, 0, 0.03), with_alpha(col, 1.0))])
            continue
        ring = []
        for j in range(seg):
            a = TAU * j / seg
            w = 1.0 + 0.04 * math.sin(a * 5)
            ring.append(mb.v((math.cos(a) * r * t * w, math.sin(a) * r * t * w, 0.03), with_alpha(col, 1.0 - t ** 1.5)))
        rings.append(ring)
    for i in range(nr):
        A, B = rings[i], rings[i + 1]
        if len(A) == 1:
            for j in range(seg):
                mb.f(A[0], B[j], B[(j + 1) % seg])
        else:
            for j in range(seg):
                mb.f(A[j], B[j], B[(j + 1) % seg], A[(j + 1) % seg])
    ob = build(mb, "Star_Water")
    rk.fix_normals_up(ob)
    return ob


def make_stage(r=4.0, h=0.22):
    """光る ステージ（光の わ・まん中の 星・まわりの 光る たま）"""
    mb = MB()
    lit_disc(mb, r, h, [(r - 0.25, r - 0.42, CYAN), (r * 0.72, r * 0.68, PINK), (r * 0.5, r * 0.46, LILAC)], METAL_DARK, METAL)
    # まん中の 星（光る）
    for k in range(5):
        a = TAU * k / 5 + math.pi / 2
        uv_sphere(mb, (math.cos(a) * 0.45, math.sin(a) * 0.45, h + 0.005), 0.38, lambda n: glow(YELLOW, 1.0), seg=8, rings=4,
                  scale=(1.0, 0.35, 0.03), rot=Matrix.Rotation(a, 4, "Z"))
    uv_sphere(mb, (0, 0, h + 0.006), 0.42, lambda n: glow(YELLOW, 1.0), seg=12, rings=4, scale=(1, 1, 0.03))
    # まわりの 柱と 光る たま
    for k in range(6):
        a = TAU * k / 6 + TAU / 12
        p = Vector((math.cos(a) * (r + 0.4), math.sin(a) * (r + 0.4), 0))
        lathe(mb, [(0.0, 0.0), (0.18, 0.0), (0.12, 0.2), (0.07, 2.0), (0.14, 2.1), (0.0, 2.12)], 10, lambda t, a2, pp: METAL_DARK, center=p)
        uv_sphere(mb, p + Vector((0, 0, 2.38)), 0.26, lambda n, c=GLOWS[k % 4]: glow(mixc(c, hexc("#ffffff"), sstep(0.3, 1.0, n.z) * 0.4), 1.0),
                  seg=12, rings=8)
        for j in range(3):
            aa = TAU * j / 3
            uv_sphere(mb, p + Vector((0, 0, 2.38)), 0.42, lambda n: solid(METAL), seg=12, rings=3, scale=(1.0, 1.0, 0.05),
                      rot=Matrix.Rotation(aa, 4, "Z") @ Matrix.Rotation(0.9, 4, "X"))
    return build(mb, "Space_Stage", sharp_deg=50)


def makers(layout):
    pond = layout["pond"]
    return [
        lambda: make_ground(layout),
        make_backdrop,
        make_planets,
        make_rocket,
        make_saucer,
        make_dish,
        make_lamp,
        make_pad,
        make_tree_star,
        make_crystal,
        make_flowers,
        make_rock,
        make_pebbles,
        make_sprout,
        lambda: make_star_rim(pond["r"]),
        lambda: make_star_water(pond["r"] + 0.15),
        lambda: make_stage(layout["stage"]["r"], layout["stage"]["h"]),
    ]


def main():
    mc.run(makers(load_layout()), "space_kit.blend")


if __name__ == "__main__":
    main()
