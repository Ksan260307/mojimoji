"""
もじもじ牧場 — 「ゆきやま」フィールドのアセット生成スクリプト

雪の物（雪の つもった もみの木・ゆきだるま・かまくら（イグルー）・そり・雪玉の山・みかん箱・つばきの しげみ・雪の岩・
こおった池・街灯・温泉の ふちと お湯・氷の ステージ・雪の こんもり・雪から のぞく 草）と、
地面（白い 雪。ふみかためた 道）・遠くの 雪山 を作り、FBX を書き出す。
配置は unity/Assets/Resources/Fields/snow.json（温泉は pond の位置と大きさ）。

使い方:
  blender -b --factory-startup --python blender/scripts/build_snow_kit.py -- [fbx_out_dir] [blend_out]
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
from moji_common import (MB, TAU, U, box, build, disc, fbm, hexc, lathe, mixc, rod, scalec, sstep, tube,  # noqa: E402
                         uv_sphere, with_alpha)

LAYOUT_PATH = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", "snow.json")

SNOW = hexc("#f4f8fd")
SNOW_SHADE = hexc("#dce7f4")
SNOW_BLUE = hexc("#c7d8ee")
PATH = hexc("#cfdcec")
ICE = hexc("#b7e3f6")
ICE_LIGHT = hexc("#dff4fc")
ICE_DEEP = hexc("#86c4e4")
PINE = hexc("#3d8f6c")
PINE_DARK = hexc("#2c7158")
BARK = hexc("#8a5f3c")
WOOD = hexc("#c99a5b")
WOOD_DARK = hexc("#9b6c3d")
STONE = hexc("#8f97a3")
IRON = hexc("#4a4f63")
RED = hexc("#e8483f")
MIKAN = hexc("#ff9a2a")
LEAF = hexc("#3f9a58")
WARM = hexc("#ffd97a")
WHITE = hexc("#ffffff")
COAL = hexc("#3a3a44")
CARROT = hexc("#ff8a2a")


def load_layout(path=LAYOUT_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def solid(c):
    """光らない 所（Snow_Lamp は 頂点カラーのアルファ = 光の強さ）"""
    return with_alpha(c, 0.0)


def snowy(n, base=SNOW, shade=SNOW_SHADE):
    return mixc(shade, base, sstep(-0.5, 0.6, n.z))


# ---------------------------------------------------------------------------
# 地面・遠くの 雪山
# ---------------------------------------------------------------------------
def make_ground(layout):
    flat = layout["flatRadius"]
    pond = layout.get("pond")

    def height(x, z):
        r = math.hypot(x, z)
        if r <= flat:
            return 0.0
        k = sstep(flat, flat + 14.0, r)
        hills = (fbm(Vector((x, z, 0.0)), 0.035, 3, 21.0) * 0.5 + 0.5) * 8.0 + 0.5
        far = sstep(45.0, 100.0, r) * (fbm(Vector((x, z, 3.0)), 0.02, 3, 22.0) * 0.5 + 0.6) * 22.0
        gate = sstep(10.0, 3.0, abs(x)) * sstep(-flat, -flat - 30.0, z) * 0.6
        return k * hills * (1.0 - gate) + far

    def color(x, z):
        r = math.hypot(x, z)
        n1 = fbm(Vector((x, z, 0.5)), 0.12, 3, 23.0)
        n2 = fbm(Vector((x, z, 1.5)), 0.5, 2, 24.0)
        c = mixc(SNOW, SNOW_SHADE, sstep(0.0, 0.5, n1) * 0.7)
        c = mixc(c, SNOW_BLUE, sstep(0.3, 0.6, n2) * 0.35)
        c = mixc(c, hexc("#d6e4f6"), sstep(40.0, 90.0, r) * 0.5)
        # ふみかためた 道（すこし 青い）
        d = rk.path_dist(layout, x, z)
        pw = layout["pathWidth"] * 0.5
        c = mixc(c, PATH, sstep(pw + 0.3, pw - 0.2, d) * (0.85 + 0.15 * n2))
        # 温泉の まわりは 雪が とけて ぬれた 石の色
        if pond:
            dp = math.hypot(x - pond["x"], z - pond["z"])
            c = mixc(c, hexc("#a3adba"), sstep(pond["r"] + 1.2, pond["r"] + 0.4, dp))
        return with_alpha(c, 0.0)

    return mc.polar_ground("Snow_Ground", layout["groundRadius"], flat, height, color)


def make_backdrop():
    return mc.backdrop_ring("Snow_Backdrop", [
        (112.0, 22, 22.0, 40.0, hexc("#9fb6d4"), hexc("#e4edf8"), True),
        (168.0, 14, 40.0, 66.0, hexc("#b6c6de"), hexc("#f4f8fd"), True),
    ], seed=71)


# ---------------------------------------------------------------------------
# 木・しげみ・草
# ---------------------------------------------------------------------------
def make_tree_snowy(seed=21):
    """雪の つもった もみの木（だんの 上は 白、ふちから 緑が のぞく）"""
    rnd = random.Random(seed)
    mb = MB()
    rk.trunk(mb, 1.4, 0.24, 0.15, rnd, lean=0.03)
    z = 1.0
    tiers = [(1.9, 2.0), (1.55, 1.8), (1.2, 1.6), (0.85, 1.4), (0.5, 1.1)]
    for k, (r, h) in enumerate(tiers):
        ph = rnd.uniform(0, TAU)

        def colf(t, a, p, z0=z, h=h, ph=ph):
            rel = (p.z - z0) / h
            edge = 0.16 + 0.07 * math.sin(a * 6 + ph)
            snow = sstep(edge, edge + 0.07, rel)
            g = mixc(PINE_DARK, PINE, sstep(-0.1, 0.3, rel))
            return mixc(g, mixc(SNOW, SNOW_SHADE, 0.4 * (1.0 - rel)), snow)
        lathe(mb, [(0.0, z - 0.12), (r * 0.8, z - 0.06), (r, z), (r * 0.93, z + 0.16), (r * 0.55, z + h * 0.5), (0.0, z + h)], 18, colf,
              rfn=lambda t, a, ph=ph: 1.0 + 0.09 * math.sin(a * 7 + ph))
        z += h * 0.55
    return build(mb, "Tree_Snowy")


def make_bush_camellia(seed=23):
    """つばきの しげみ（こい緑の葉・赤い花・上に すこし 雪）。風でゆれる"""
    rnd = random.Random(seed)
    mb = MB()
    blobs = []
    for k in range(5):
        a = TAU * k / 5
        p = Vector((math.cos(a) * 0.45, math.sin(a) * 0.38, 0.5 + rnd.uniform(-0.1, 0.1)))
        blobs.append((p, rnd.uniform(0.5, 0.66)))
    blobs.append((Vector((0, 0, 0.82)), 0.66))
    for p, r in blobs:
        rk.canopy_blob(mb, p, r, rnd, light=hexc("#5fae6a"), base=hexc("#2f8650"), dark=hexc("#1f6a40"), seg=10)
        # 上の 雪（すこし だけ）
        uv_sphere(mb, p + Vector((0, 0, r * 0.62)), r * 0.62, lambda n: rk.wind(mixc(SNOW_SHADE, SNOW, sstep(-0.2, 0.7, n.z)), 0.45),
                  seg=10, rings=6, scale=(1.0, 1.0, 0.42))
    for k in range(16):
        a = rnd.uniform(0, TAU)
        p, r = blobs[k % len(blobs)]
        n = Vector((math.cos(a), math.sin(a), rnd.uniform(-0.2, 0.5))).normalized()
        c = p + n * (r * 0.96)
        for j in range(5):
            aa = TAU * j / 5
            uv_sphere(mb, c + Vector((math.cos(aa) * 0.06, math.sin(aa) * 0.06, 0)), 0.075, lambda nn: rk.wind(hexc("#e8343f"), 0.4),
                      seg=6, rings=4, scale=(1.3, 0.8, 0.6), rot=Matrix.Rotation(aa, 4, "Z"))
        uv_sphere(mb, c + Vector((0, 0, 0.03)), 0.04, lambda nn: rk.wind(hexc("#ffe066"), 0.4), seg=6, rings=4)
    return build(mb, "Bush_Camellia")


def make_grass_snow():
    """雪から のぞく かれ草（風でゆれる）"""
    rnd = random.Random(27)
    mb = MB()
    for k in range(6):
        a = TAU * k / 6 + rnd.uniform(-0.3, 0.3)
        h = rnd.uniform(0.25, 0.45)
        lean = rnd.uniform(0.05, 0.14)
        base = Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, -0.02))
        tip = base + Vector((math.cos(a) * lean, math.sin(a) * lean, h))
        mid = base.lerp(tip, 0.5) + Vector((0, 0, 0.02))
        side = Vector((-math.sin(a), math.cos(a), 0))
        ids = []
        for p, w, t in ((base, 0.03, 0.0), (mid, 0.02, 0.5), (tip, 0.0, 1.0)):
            c = rk.wind(mixc(hexc("#b49a62"), hexc("#e2cd8e"), t), t)
            ids.append((mb.v(p - side * w, c), mb.v(p + side * w, c)) if w > 0 else (mb.v(p, c),))
        mb.f(ids[0][0], ids[0][1], ids[1][1], ids[1][0])
        mb.f(ids[1][0], ids[1][1], ids[2][0])
        mb.f(ids[0][0], ids[1][0], ids[1][1], ids[0][1])
        mb.f(ids[1][0], ids[2][0], ids[1][1])
    # ねもとの 小さな 雪
    uv_sphere(mb, (0, 0, 0.0), 0.2, lambda n: rk.wind(snowy(n), 0.0), seg=8, rings=5, scale=(1.0, 1.0, 0.35))
    return build(mb, "Grass_Snow")


def make_snow_mound(seed=29):
    """雪の こんもり（地面に ちらす）"""
    rnd = random.Random(seed)
    mb = MB()
    s = rnd.random() * 10
    uv_sphere(mb, (0, 0, -0.05), 0.7, snowy, seg=14, rings=8, scale=(1.0, 0.8, 0.38),
              dent=lambda n: 1.0 + 0.08 * math.sin(n.x * 4 + s) * math.cos(n.y * 3 + s))
    uv_sphere(mb, (0.45, 0.2, -0.05), 0.4, snowy, seg=10, rings=6, scale=(1.0, 0.9, 0.4))
    return build(mb, "Snow_Mound")


def make_snow_rock(seed=31):
    rnd = random.Random(seed)
    mb = MB()
    s = rnd.random() * 10

    def colf(n):
        c = mixc(scalec(STONE, 0.85), scalec(STONE, 1.12), sstep(-0.3, 0.6, n.z))
        return mixc(c, snowy(n), sstep(0.5, 0.66, n.z + 0.15 * fbm(n, 3.0, 2, s)))
    uv_sphere(mb, (0, 0, 0.45), 1.0, colf, seg=16, rings=10, scale=(1.1, 0.9, 0.8), dent=lambda n: 1.0 + 0.12 * fbm(n, 1.4, 3, s))
    uv_sphere(mb, (0.9, 0.4, 0.15), 0.45, colf, seg=12, rings=8, scale=(1.0, 0.9, 0.8), dent=lambda n: 1.0 + 0.1 * fbm(n, 1.6, 3, s + 2))
    return build(mb, "Snow_Rock", sharp_deg=60)


# ---------------------------------------------------------------------------
# あそぶ物
# ---------------------------------------------------------------------------
def make_snowman():
    """ゆきだるま（毛糸の ぼうしと マフラー、木の枝の うで）"""
    mb = MB()
    uv_sphere(mb, (0, 0, 0.62), 0.72, snowy, seg=20, rings=12, scale=(1.0, 1.0, 0.92))
    uv_sphere(mb, (0, 0, 1.48), 0.52, snowy, seg=18, rings=10)
    uv_sphere(mb, (0, 0, 2.14), 0.38, snowy, seg=16, rings=10)
    # 炭の ボタン
    for zz in (1.32, 1.56):
        y = math.sqrt(max(0.0, 0.52 ** 2 - (zz - 1.48) ** 2))
        uv_sphere(mb, (0, y * 0.98, zz), 0.06, lambda n: COAL, seg=8, rings=5)
    # 目と にんじんの 鼻
    for sx in (-1, 1):
        x, zz = 0.13 * sx, 2.22
        y = math.sqrt(max(0.0, 0.38 ** 2 - x * x - (zz - 2.14) ** 2))
        uv_sphere(mb, (x, y * 0.97, zz), 0.045, lambda n: COAL, seg=8, rings=5)
    tube(mb, [Vector((0, 0.34, 2.12)), Vector((0, 0.56, 2.1)), Vector((0, 0.72, 2.08))], [0.07, 0.04, 0.0], 10, lambda t, a, p, d: CARROT)
    # マフラー（赤と白の しま）
    ring = [Vector((math.cos(TAU * i / 20) * 0.36, math.sin(TAU * i / 20) * 0.36, 1.9)) for i in range(21)]
    stripe = lambda t, a, p, d: RED if int(t * 10) % 2 == 0 else WHITE  # noqa: E731
    tube(mb, ring, [0.085] * 21, 8, stripe)
    tube(mb, [Vector((0.2, 0.3, 1.9)), Vector((0.26, 0.4, 1.7)), Vector((0.3, 0.46, 1.48))], [0.08, 0.08, 0.07], 8, stripe, oval=(1.0, 0.45))
    # 毛糸の ぼうし（青と 白い ふち、てっぺんに ぽんぽん）
    lathe(mb, [(0.39, 2.26), (0.4, 2.36), (0.35, 2.52), (0.22, 2.64), (0.0, 2.68)], 18,
          lambda t, a, p: WHITE if p.z < 2.37 else hexc("#4f8fe8"))
    uv_sphere(mb, (0, 0, 2.74), 0.1, lambda n: WHITE, seg=10, rings=6)
    # 木の枝の うで
    for sx in (-1, 1):
        a0 = Vector((0.46 * sx, 0.0, 1.6))
        a1 = Vector((0.85 * sx, 0.08, 1.86))
        a2 = Vector((1.05 * sx, 0.1, 2.06))
        tube(mb, [a0, a1, a2], [0.04, 0.03, 0.015], 6, lambda t, a, p, d: BARK)
        tube(mb, [a1, a1 + Vector((0.12 * sx, 0.02, -0.12))], [0.02, 0.01], 5, lambda t, a, p, d: BARK)
    return build(mb, "Snowman")


def make_igloo(R=2.2):
    """かまくら（雪の ブロックを つんだ ドーム。前（+y）に 入り口）"""
    mb = MB()
    rows = 6
    for i in range(rows):
        th0 = (math.pi / 2) * i / rows
        th1 = (math.pi / 2) * (i + 1) / rows
        n_blocks = max(4, int(16 * math.cos(th0)))
        ph = 0.5 * i

        def rfn(t, a, n_blocks=n_blocks, ph=ph):
            u = (a / TAU * n_blocks + ph) % 1.0
            return 1.0 - 0.035 * sstep(0.07, 0.0, min(u, 1.0 - u))

        def colf(t, a, p, n_blocks=n_blocks, ph=ph):
            u = (a / TAU * n_blocks + ph) % 1.0
            seam = sstep(0.07, 0.0, min(u, 1.0 - u))
            c = mixc(SNOW_SHADE, SNOW, 0.4 + 0.6 * math.sin(math.atan2(p.z, 1.0)))
            c = mixc(c, SNOW_BLUE, seam * 0.8)
            return mixc(c, SNOW_BLUE, 0.6 if t < 0.05 or t > 0.95 else 0.0)
        prof = []
        for j in range(5):
            th = mc.lerp(th0, th1, j / 4)
            inset = 0.96 if j in (0, 4) else 1.0
            prof.append((R * math.cos(th) * inset, R * math.sin(th) * inset))
        if i == rows - 1:
            prof.append((0.0, R * 0.99))
        lathe(mb, prof, 64, colf, rfn=rfn)
    # 入り口の トンネル（半分は 地面の下）と、くらい 入り口
    L = 1.0
    m = Matrix.Translation(Vector((0, R * 0.72, 0))) @ Matrix.Rotation(-math.pi / 2, 4, "X")

    def tcol(t, a, p):
        if p.z > L - 0.001 and math.hypot(p.x, p.y) < 0.615:
            return hexc("#34405c")
        return mixc(SNOW_SHADE, SNOW, sstep(-0.5, 0.9, math.sin(a)))
    lathe(mb, [(0.95, 0.0), (0.95, L), (0.62, L), (0.61, L + 0.002), (0.0, L + 0.002)], 24, tcol, m=m)
    # 入り口の まえの 雪の だんさ
    uv_sphere(mb, (0, R * 0.72 + L + 0.25, -0.06), 0.6, snowy, seg=12, rings=6, scale=(1.4, 0.6, 0.15))
    return build(mb, "Igloo")


def make_sled():
    """木の そり（赤い すべり木）"""
    mb = MB()
    for sx in (-1, 1):
        x = 0.42 * sx
        pts = [Vector((x, -0.85, 0.06)), Vector((x, 0.6, 0.06)), Vector((x, 0.92, 0.16)), Vector((x, 1.02, 0.36)), Vector((x, 0.9, 0.52))]
        tube(mb, pts, [0.045] * 5, 8, lambda t, a, p, d: RED)
        for y in (-0.55, 0.0, 0.5):
            rod(mb, (x, y, 0.06), (x, y, 0.3), 0.03, RED)
    for k in range(6):
        y = -0.72 + k * 0.27
        box(mb, (0, y, 0.33), (1.05, 0.22, 0.05), WOOD if k % 2 == 0 else hexc("#d9ad70"))
    box(mb, (0, 0.0, 0.29), (0.9, 1.6, 0.03), WOOD_DARK)
    # なわ
    tube(mb, [Vector((-0.42, 0.9, 0.5)), Vector((0, 1.25, 0.42)), Vector((0.42, 0.9, 0.5))], [0.02] * 3, 6, lambda t, a, p, d: hexc("#e8d6a8"))
    return build(mb, "Sled", sharp_deg=50)


def make_snowball_pile():
    mb = MB()
    pos = []
    for k in range(6):
        a = TAU * k / 6
        pos.append(((math.cos(a) * 0.42, math.sin(a) * 0.42, 0.2), 0.22))
    for k in range(3):
        a = TAU * k / 3 + 0.5
        pos.append(((math.cos(a) * 0.22, math.sin(a) * 0.22, 0.52), 0.22))
    pos.append(((0, 0, 0.82), 0.22))
    for c, r in pos:
        uv_sphere(mb, c, r, snowy, seg=12, rings=8)
    # 小さな バケツ
    lathe(mb, [(0.0, 0.0), (0.16, 0.0), (0.2, 0.3), (0.18, 0.3), (0.14, 0.04), (0.0, 0.04)], 14, lambda t, a, p: hexc("#4f8fe8"),
          center=Vector((0.85, 0.3, 0)))
    return build(mb, "Snowball_Pile")


def make_ice_pond(r=2.6):
    """こおった 池（つるつる。上を あるける）"""
    mb = MB()

    def colf(t, a, p):
        rr = math.hypot(p.x, p.y)
        if p.z < 0.035:
            return ICE_DEEP
        streak = sstep(0.6, 0.95, math.sin(p.x * 1.3 + p.y * 0.7) * math.sin(p.x * 0.4 - p.y * 1.1 + 1.0))
        c = mixc(ICE, ICE_LIGHT, streak * 0.8)
        return mixc(c, ICE_DEEP, sstep(r * 0.5, 0.0, rr) * 0.25)
    prof = [(0.0, 0.0), (r, 0.0), (r, 0.04)] + [(r * i / 8.0 if i > 0 else 0.0, 0.04) for i in range(8, -1, -1)]
    lathe(mb, prof, 48, colf, rfn=lambda t, a: 1.0 + 0.05 * math.sin(a * 3) + 0.03 * math.sin(a * 7))
    rnd = random.Random(33)
    for k in range(20):
        a = TAU * k / 20 + rnd.uniform(-0.05, 0.05)
        rr = r * (1.0 + 0.05 * math.sin(a * 3) + 0.03 * math.sin(a * 7)) + 0.12
        uv_sphere(mb, (math.cos(a) * rr, math.sin(a) * rr, 0.0), rnd.uniform(0.25, 0.4), snowy, seg=10, rings=6,
                  scale=(1.3, 1.0, 0.45), rot=Matrix.Rotation(a, 4, "Z"))
    return build(mb, "Ice_Pond", sharp_deg=60)


def make_mikan_box():
    """みかん箱（木の 箱に みかんが いっぱい）"""
    mb = MB()
    w, d, h = 1.0, 0.7, 0.45
    t = 0.05
    for sx in (-1, 1):
        box(mb, (sx * (w - t) / 2, 0, h / 2), (t, d, h), WOOD)
    for sy in (-1, 1):
        for k in range(2):
            box(mb, (0, sy * (d - t) / 2, h * (0.25 + 0.5 * k)), (w, t, h * 0.42), WOOD if k == 0 else hexc("#d9ad70"))
    box(mb, (0, 0, 0.03), (w - 0.02, d - 0.02, 0.06), WOOD_DARK)
    rnd = random.Random(35)
    for i in range(4):
        for j in range(3):
            x = -0.36 + i * 0.24 + rnd.uniform(-0.02, 0.02)
            y = -0.2 + j * 0.2 + rnd.uniform(-0.02, 0.02)
            uv_sphere(mb, (x, y, h - 0.04 + rnd.uniform(0, 0.05)), 0.12, lambda n: mixc(scalec(MIKAN, 0.9), hexc("#ffbb55"), sstep(0.2, 0.9, n.z)),
                      seg=10, rings=6, scale=(1.0, 1.0, 0.85))
    for k in range(3):
        x = -0.25 + k * 0.25
        uv_sphere(mb, (x, 0.05, h + 0.1), 0.07, lambda n: LEAF, seg=6, rings=4, scale=(1.4, 0.6, 0.25))
    # ふたの 上に つもった 雪
    uv_sphere(mb, (0.38, -0.24, h + 0.02), 0.18, snowy, seg=8, rings=5, scale=(1.2, 1.0, 0.45))
    return build(mb, "Mikan_Box", sharp_deg=50)


def make_lamp():
    """街灯（あたたかい 光。Snow_Lamp は ランプだけ 光る）"""
    mb = MB()
    lathe(mb, [(0.0, 0.0), (0.2, 0.0), (0.18, 0.15), (0.08, 0.25), (0.06, 2.3), (0.0, 2.3)], 12, lambda t, a, p: solid(IRON))
    box(mb, (0, 0, 2.55), (0.36, 0.36, 0.44), with_alpha(WARM, 1.0))
    for sx in (-1, 1):
        for sy in (-1, 1):
            rod(mb, (sx * 0.18, sy * 0.18, 2.32), (sx * 0.18, sy * 0.18, 2.78), 0.025, solid(IRON), seg=6)
    box(mb, (0, 0, 2.31), (0.44, 0.44, 0.05), solid(IRON))
    lathe(mb, [(0.0, 2.78), (0.36, 2.78), (0.0, 3.05)], 4, lambda t, a, p: solid(IRON), phase=math.pi / 4)
    uv_sphere(mb, (0, 0, 2.86), 0.24, lambda n: solid(snowy(n)), seg=10, rings=6, scale=(1.1, 1.1, 0.45))
    return build(mb, "Snow_Lamp", sharp_deg=50)


# ---------------------------------------------------------------------------
# 温泉・ステージ
# ---------------------------------------------------------------------------
def make_spring_rim(r=3.8):
    """温泉の ふち（雪を かぶった 石と、木の おけ）"""
    rnd = random.Random(37)
    mb = MB()
    n = 24
    for k in range(n):
        a = TAU * k / n + rnd.uniform(-0.05, 0.05)
        rr = r + rnd.uniform(0.05, 0.3)
        p = Vector((math.cos(a) * rr, math.sin(a) * rr, 0.06))
        sz = rnd.uniform(0.34, 0.5)

        def colf(nn):
            c = mixc(scalec(STONE, 0.88), scalec(STONE, 1.1), sstep(-0.2, 0.7, nn.z))
            return mixc(c, SNOW, sstep(0.55, 0.75, nn.z))
        uv_sphere(mb, p, sz, colf, seg=10, rings=6, scale=(1.3, 1.0, 0.6), rot=Matrix.Rotation(a, 4, "Z"))
    # 木の おけ
    c = Vector((math.cos(0.6) * (r + 0.9), math.sin(0.6) * (r + 0.9), 0))
    lathe(mb, [(0.0, 0.0), (0.26, 0.0), (0.3, 0.36), (0.27, 0.36), (0.23, 0.05), (0.0, 0.05)], 14,
          lambda t, a, p: WOOD if int(a / TAU * 14) % 2 == 0 else hexc("#d9ad70"), center=c)
    return build(mb, "Spring_Rim", sharp_deg=60)


def make_spring_water(r=3.95):
    """お湯の 面。アルファ = 深さ（Unity の 水シェーダーが 温泉の色に ぬる）"""
    mb = MB()
    rings = []
    nr, seg = 8, 48
    col = hexc("#8fe8e0")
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
    ob = build(mb, "Spring_Water")
    rk.fix_normals_up(ob)
    return ob


def make_stage(r=4.0, h=0.18):
    """氷の ステージ（まん中に 雪の 結晶、まわりに しまの 柱と 電球の かざり）"""
    mb = MB()
    prof = [(0.0, 0.0), (r, 0.0), (r, h)] + [(r * i / 8.0 if i > 0 else 0.0, h) for i in range(8, -1, -1)]

    def colf(t, a, p):
        if p.z < h - 0.01:
            return ICE_DEEP
        ring = int(math.hypot(p.x, p.y) / 0.5)
        return ICE if ring % 2 == 0 else ICE_LIGHT
    lathe(mb, prof, 48, colf)
    # 雪の 結晶
    for k in range(6):
        m = Matrix.Rotation(TAU * k / 6, 4, "Z")
        box(mb, (0.95, 0, h + 0.012), (1.9, 0.13, 0.02), WHITE, m=m)
        for s in (-1, 1):
            m2 = m @ Matrix.Translation(Vector((1.25, 0, 0))) @ Matrix.Rotation(s * 0.75, 4, "Z")
            box(mb, (0.25, 0, h + 0.012), (0.5, 0.1, 0.02), WHITE, m=m2)
    uv_sphere(mb, (0, 0, h + 0.01), 0.3, lambda n: WHITE, seg=12, rings=4, scale=(1, 1, 0.05))
    # ふちの 雪
    rnd = random.Random(39)
    for k in range(26):
        a = TAU * k / 26 + rnd.uniform(-0.04, 0.04)
        uv_sphere(mb, (math.cos(a) * (r + 0.1), math.sin(a) * (r + 0.1), 0.05), rnd.uniform(0.22, 0.32), snowy, seg=8, rings=5,
                  scale=(1.4, 1.0, 0.6), rot=Matrix.Rotation(a, 4, "Z"))
    # しまの 柱と、電球の かざり
    poles = 6
    tops = []
    for k in range(poles):
        a = TAU * k / poles + TAU / 12
        p = Vector((math.cos(a) * (r + 0.45), math.sin(a) * (r + 0.45), 0))
        lathe(mb, [(0.0, 0.0), (0.08, 0.0), (0.08, 2.2), (0.0, 2.25)], 8,
              lambda t, a2, pp: RED if int((pp.z + pp.x * 0.3) / 0.3) % 2 == 0 else WHITE, center=p)
        for j in range(3):
            m = Matrix.Translation(p + Vector((0, 0, 2.4))) @ Matrix.Rotation(TAU * j / 6, 4, "Y" if j % 2 else "X")
            box(mb, (0, 0, 0), (0.06, 0.06, 0.42), WHITE, m=m)
        tops.append(p + Vector((0, 0, 2.1)))
    bulbs = [hexc("#ff5a5a"), hexc("#ffd23f"), hexc("#5fd36a"), hexc("#4fb8ff")]
    for k in range(poles):
        a, b = tops[k], tops[(k + 1) % poles]
        pts = [a.lerp(b, i / 8) - Vector((0, 0, 0.4 * math.sin(math.pi * i / 8))) for i in range(9)]
        tube(mb, pts, [0.015] * 9, 4, lambda t, a2, p, d: hexc("#2f6a4a"))
        for i in range(1, 8):
            uv_sphere(mb, pts[i] - Vector((0, 0, 0.08)), 0.07, lambda n, c=bulbs[(i + k) % 4]: mixc(c, WHITE, sstep(0.4, 1.0, n.z) * 0.4),
                      seg=8, rings=5, scale=(1, 1, 1.3))
    return build(mb, "Snow_Stage", sharp_deg=50)


def makers(layout):
    pond = layout["pond"]
    return [
        lambda: make_ground(layout),
        make_backdrop,
        make_tree_snowy,
        make_bush_camellia,
        make_grass_snow,
        make_snow_mound,
        make_snow_rock,
        make_snowman,
        make_igloo,
        make_sled,
        make_snowball_pile,
        make_ice_pond,
        make_mikan_box,
        make_lamp,
        lambda: make_spring_rim(pond["r"]),
        lambda: make_spring_water(pond["r"] + 0.15),
        lambda: make_stage(layout["stage"]["r"], layout["stage"]["h"]),
    ]


def main():
    mc.run(makers(load_layout()), "snow_kit.blend")


if __name__ == "__main__":
    main()
