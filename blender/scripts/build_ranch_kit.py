"""
もじもじ牧場 — 「牧場」フィールドのアセット生成スクリプト

牧場の物（赤い納屋・サイロ・風車・さく・門・えさ箱・干し草・木・花だん・池・ステージ・トラクター・看板・雲）と、
地面（牧場の配置 ranch.json に合わせて、道と広場を色ぬり）・遠くの山を作り、FBX を書き出します。
1 単位 = 1 m。書いた文字（もじっこ）は 1 m くらいの高さ。物は、絵本のように丸く、やさしい色に。

使い方:
  blender -b --factory-startup --python blender/scripts/build_ranch_kit.py -- [fbx_out_dir] [blend_out]
"""
import json
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moji_common as mc  # noqa: E402
from moji_common import (MB, TAU, U, box, build, disc, fbm, hexc, lathe, mixc, rod, rounded_box, scalec, sstep,  # noqa: E402
                         tube, uv_sphere, with_alpha)

LAYOUT_PATH = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", "ranch.json")

GRASS = hexc("#98d65e")
GRASS_DARK = hexc("#79c04c")
GRASS_LIGHT = hexc("#b9e672")
DIRT = hexc("#e0c089")
DIRT_EDGE = hexc("#c7a46c")
PLAZA = hexc("#ecd7a2")
WOOD = hexc("#c99a5b")
WOOD_DARK = hexc("#9b6c3d")
WOOD_LIGHT = hexc("#e5be82")
BARN_RED = hexc("#de4b3e")
BARN_RED_DARK = hexc("#bf3a31")
TRIM = hexc("#fff8ec")
ROOF = hexc("#4f8a92")
ROOF_EDGE = hexc("#3e7179")
STONE = hexc("#a9a39b")
HAY = hexc("#f2cf63")
HAY_DARK = hexc("#d9ad44")
LEAF = hexc("#6fc04f")
LEAF_LIGHT = hexc("#a8e070")
LEAF_DARK = hexc("#4f9e3e")
PINE = hexc("#3f9a58")
PINE_LIGHT = hexc("#66be6e")
BARK = hexc("#9a6a43")
APPLE = hexc("#ee3b3b")
WHITE = hexc("#ffffff")
FLOWER_COLORS = [hexc("#ff5a6e"), hexc("#ffd23f"), hexc("#ff8fc8"), hexc("#b38bff"), hexc("#ff9a3c"), hexc("#ffffff")]
RAINBOW = [hexc("#ff5a5a"), hexc("#ffa53c"), hexc("#ffe04a"), hexc("#5fd36a"), hexc("#4fb8ff"), hexc("#9b7bff")]


def load_layout(path=LAYOUT_PATH):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 4, "Z")


def wind(c, w):
    """頂点カラーのアルファに、風でゆれる重みを入れる"""
    return with_alpha(c, w)


# ---------------------------------------------------------------------------
# 地面（配置ファイルに合わせて、道・広場をぬる。さくの外は、なだらかな丘）
# ---------------------------------------------------------------------------
def seg_dist(p, a, b):
    ax, az = a
    bx, bz = b
    px, pz = p
    dx, dz = bx - ax, bz - az
    L2 = dx * dx + dz * dz
    t = 0.0 if L2 < 1e-9 else max(0.0, min(1.0, ((px - ax) * dx + (pz - az) * dz) / L2))
    qx, qz = ax + dx * t, az + dz * t
    return math.hypot(px - qx, pz - qz)


def path_lines(layout):
    """道の折れ線（[(x, z), ...] のならび）。ranch.json では {"pts": [x, z, x, z, ...]}"""
    out = []
    for p in layout["paths"]:
        f = p["pts"]
        out.append([(f[i], f[i + 1]) for i in range(0, len(f) - 1, 2)])
    return out


def path_dist(layout, x, z):
    best = 1e9
    for line in path_lines(layout):
        for i in range(len(line) - 1):
            best = min(best, seg_dist((x, z), line[i], line[i + 1]))
    return best


def ground_height(layout, x, z):
    """地面の高さ（Unity の y）。さくの内側は平ら（0）。外は丘"""
    r = math.hypot(x, z)
    flat = layout["flatRadius"]
    if r <= flat:
        return 0.0
    k = sstep(flat, flat + 14.0, r)
    hills = (fbm(Vector((x, z, 0.0)), 0.035, 3, 1.0) * 0.5 + 0.5) * 6.5 + 1.0
    far = sstep(45.0, 95.0, r) * (fbm(Vector((x, z, 3.0)), 0.02, 3, 2.0) * 0.5 + 0.6) * 14.0
    # 門から外へのびる道のあたりは、低くしておく（道が丘にのぼっていくように見える）
    gate = sstep(14.0, 3.0, abs(x)) * sstep(-flat, -flat - 30.0, z) * 0.6
    return k * hills * (1.0 - gate) + far


def ground_color(layout, x, z):
    r = math.hypot(x, z)
    n1 = fbm(Vector((x, z, 0.5)), 0.12, 3, 4.0)
    n2 = fbm(Vector((x, z, 1.5)), 0.5, 2, 7.0)
    c = mixc(GRASS, GRASS_DARK, sstep(-0.1, 0.4, n1))
    c = mixc(c, GRASS_LIGHT, sstep(0.15, 0.5, n2) * 0.6)
    # 遠くの丘は、すこし黄みどりに
    c = mixc(c, hexc("#b4d86a"), sstep(30.0, 80.0, r) * 0.5)
    # 道（ふちは少しこく）
    pw = layout["pathWidth"] * 0.5
    d = path_dist(layout, x, z)
    edge = sstep(pw + 0.35, pw, d)
    c = mixc(c, DIRT_EDGE, edge)
    c = mixc(c, DIRT, sstep(pw, pw - 0.35, d) * (0.85 + 0.15 * n2))
    # 広場
    pl = layout["plaza"]
    dp = math.hypot(x - pl["x"], z - pl["z"])
    c = mixc(c, PLAZA, sstep(pl["r"] + 0.3, pl["r"] - 0.2, dp))
    # 池のまわりは、こい草
    po = layout["pond"]
    dpo = math.hypot(x - po["x"], z - po["z"])
    c = mixc(c, GRASS_DARK, sstep(po["r"] + 1.6, po["r"] + 0.4, dpo) * 0.7)
    return with_alpha(c, 0.0)


def make_ground(layout):
    mb = MB()
    R = layout["groundRadius"]
    flat = layout["flatRadius"]
    radii = [0.0]
    r = 0.45
    while r < flat + 1.0:
        radii.append(r)
        r += 0.45
    while r < R:
        radii.append(r)
        r += max(0.6, r * 0.07)
    radii.append(R)
    seg = 168
    rings = []
    for ri, rr in enumerate(radii):
        if rr == 0.0:
            p = U(0, ground_height(layout, 0, 0), 0)
            rings.append([mb.v(p, ground_color(layout, 0, 0))])
            continue
        ring = []
        for j in range(seg):
            a = TAU * j / seg + (0.5 * TAU / seg if ri % 2 else 0.0)
            x, z = math.sin(a) * rr, math.cos(a) * rr
            ring.append(mb.v(U(x, ground_height(layout, x, z), z), ground_color(layout, x, z)))
        rings.append(ring)
    # 法線が上を向くように（Blender の座標で反時計回り）
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i + 1]
        if len(A) == 1:
            for j in range(seg):
                mb.f(A[0], B[j], B[(j + 1) % seg])
        else:
            for j in range(seg):
                mb.f(A[j], B[j], B[(j + 1) % seg], A[(j + 1) % seg])
    ob = build(mb, "Ranch_Ground")
    fix_normals_up(ob)
    return ob


def fix_normals_up(ob):
    """面の向きを、上（Blender の +Z）にそろえる"""
    me = ob.data
    flip = 0
    for poly in me.polygons:
        if poly.normal.z < 0:
            flip += 1
    if flip > len(me.polygons) / 2:
        for poly in me.polygons:
            poly.flip()
        me.update()


def make_backdrop():
    """遠くの山なみ（2 列：手前は緑の丘、奥は青くかすんだ山）"""
    mb = MB()
    rnd = random.Random(42)
    for layer, (dist, count, hmin, hmax, c0, c1) in enumerate([
        (125.0, 16, 14.0, 26.0, hexc("#7cc26a"), hexc("#a6d77a")),
        (175.0, 14, 28.0, 46.0, hexc("#8fb9d4"), hexc("#cfe3ef")),
    ]):
        for k in range(count):
            a = TAU * (k + rnd.uniform(-0.25, 0.25)) / count
            d = dist + rnd.uniform(-10, 10)
            h = rnd.uniform(hmin, hmax)
            w = h * rnd.uniform(1.4, 2.0)
            cx, cz = math.sin(a) * d, math.cos(a) * d
            prof = []
            n = 9
            for i in range(n + 1):
                t = i / n
                rr = w * (1.0 - t) ** 0.9 if i < n else 0.0
                zz = h * (1.0 - (1.0 - t) ** 2.2) - 4.0
                prof.append((rr, zz))
            prof[0] = (w * 1.05, -6.0)

            def colf(t, ang, p, c0=c0, c1=c1, layer=layer):
                c = mixc(c0, c1, t * 0.8)
                if layer == 1 and t > 0.78:
                    c = mixc(c, WHITE, 0.6)
                return with_alpha(c, 0.0)
            lathe(mb, prof, 14, colf, center=U(cx, 0, cz), rfn=lambda t, ang, s=rnd.random(): 1.0 + 0.12 * math.sin(ang * 3 + s * 9))
    return build(mb, "Ranch_Backdrop")


# ---------------------------------------------------------------------------
# 納屋（赤い大きなバーン）
# ---------------------------------------------------------------------------
def slab(mb, a, b, y0, y1, th, col):
    """Blender の XZ 平面の線分 a→b に厚み th、Y 方向に y0..y1 の板"""
    ax, az = a
    bx, bz = b
    dx, dz = bx - ax, bz - az
    L = math.hypot(dx, dz)
    nx, nz = -dz / L * th * 0.5, dx / L * th * 0.5
    quad = [(ax - nx, az - nz), (bx - nx, bz - nz), (bx + nx, bz + nz), (ax + nx, az + nz)]
    mc.extrude_profile(mb, quad, y1 - y0, col, col, m=Matrix.Translation(Vector((0, (y0 + y1) * 0.5, 0))))


def make_barn():
    mb = MB()
    W, D, H = 7.0, 6.0, 4.0     # Unity: はば x, おくゆき z, 壁の高さ y
    hw, hd = W / 2, D / 2
    # 土台の石
    box(mb, (0, 0, 0.2), (W + 0.2, D + 0.2, 0.4), lambda n: STONE if n.z < 0.5 else scalec(STONE, 1.08))
    # 壁（たて板のしま）
    planks = 14
    for i in range(planks):
        x0 = -hw + W * i / planks
        col = BARN_RED if i % 2 == 0 else BARN_RED_DARK
        box(mb, (x0 + W / planks / 2, 0, 0.4 + (H - 0.4) / 2), (W / planks, D, H - 0.4), col)
    # 切妻（ギャンブレル屋根の形の、前とうしろの壁）
    gable = [(-hw, H), (hw, H), (hw - 1.05, H + 2.0), (0, H + 3.1), (-hw + 1.05, H + 2.0)]
    for side in (-1, 1):
        mc.extrude_profile(mb, gable, 0.2, BARN_RED, BARN_RED_DARK, m=Matrix.Translation(Vector((0, side * (hd - 0.1), 0))))
    # 屋根（4 枚の板 + 前後のふち）
    roof_pts = [(-hw - 0.45, H - 0.25), (-hw + 0.9, H + 2.15), (0, H + 3.3), (hw - 0.9, H + 2.15), (hw + 0.45, H - 0.25)]
    for i in range(len(roof_pts) - 1):
        slab(mb, roof_pts[i], roof_pts[i + 1], -hd - 0.45, hd + 0.45, 0.28, ROOF)
    for side in (-1, 1):
        for i in range(len(roof_pts) - 1):
            a, b = roof_pts[i], roof_pts[i + 1]
            slab(mb, (a[0], a[1] + 0.05), (b[0], b[1] + 0.05), side * (hd + 0.45) - 0.12, side * (hd + 0.45) + 0.12, 0.34, ROOF_EDGE)
    # 白いふちどり：かど・壁の上・切妻のふち
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(mb, (sx * (hw - 0.02), sy * (hd - 0.02), 0.4 + (H - 0.4) / 2), (0.3, 0.3, H - 0.4), TRIM)
    for sy in (-1, 1):
        box(mb, (0, sy * (hd + 0.02), H - 0.08), (W + 0.3, 0.16, 0.22), TRIM)
        pts = [(hw, H), (hw - 1.05, H + 2.0), (0, H + 3.1), (-hw + 1.05, H + 2.0), (-hw, H)]
        for i in range(len(pts) - 1):
            slab(mb, pts[i], pts[i + 1], sy * (hd + 0.03) - 0.08, sy * (hd + 0.03) + 0.08, 0.22, TRIM)
    # 正面（Unity の +z = Blender の +Y）の大きな戸
    fy = hd + 0.06
    dw, dh = 3.0, 3.0
    box(mb, (0, fy - 0.03, 0.4 + dh / 2), (dw, 0.08, dh), hexc("#c23b31"))
    for x0 in (-dw / 2, 0, dw / 2):
        box(mb, (x0, fy + 0.02, 0.4 + dh / 2), (0.2, 0.1, dh + 0.1), TRIM)
    box(mb, (0, fy + 0.02, 0.4 + dh), (dw + 0.2, 0.1, 0.2), TRIM)
    box(mb, (0, fy + 0.02, 0.45), (dw + 0.2, 0.1, 0.16), TRIM)
    # 戸の × のすじかい
    for cx in (-dw / 4, dw / 4):
        for s in (-1, 1):
            a = (cx - s * dw / 4 + s * 0.12, 0.55)
            b = (cx + s * dw / 4 - s * 0.12, 0.4 + dh - 0.15)
            slab(mb, a, b, fy - 0.0, fy + 0.07, 0.16, TRIM)
    # 干し草の窓（屋根うら）
    wz = H + 1.35
    box(mb, (0, fy - 0.02, wz), (1.3, 0.06, 1.1), hexc("#4a2a20"))
    box(mb, (0, fy - 0.0, wz - 0.42), (1.2, 0.08, 0.26), HAY)
    for dx, dz, sx, sz in ((0, 0.6, 1.55, 0.16), (0, -0.6, 1.55, 0.16), (0.72, 0, 0.16, 1.3), (-0.72, 0, 0.16, 1.3)):
        box(mb, (dx, fy + 0.03, wz + dz), (sx, 0.1, sz), TRIM)
    # 横の窓
    for sx in (-1, 1):
        for wy in (-1.4, 1.4):
            x = sx * (hw + 0.04)
            box(mb, (x, wy, 2.6), (0.06, 1.0, 0.9), hexc("#5b88a8"))
            for dy, dz, sy2, sz2 in ((0, 0.5, 1.2, 0.14), (0, -0.5, 1.2, 0.14), (0.55, 0, 0.14, 1.1), (-0.55, 0, 0.14, 1.1), (0, 0, 0.1, 1.0), (0, 0, 1.0, 0.1)):
                box(mb, (x + sx * 0.02, wy + dy, 2.6 + dz), (0.08, sy2, sz2), TRIM)
    # 屋根の上の小屋（キューポラ）と、風見どり
    top = H + 3.3
    box(mb, (0, 0, top + 0.35), (1.0, 1.0, 0.9), TRIM)
    for s in (-1, 1):
        box(mb, (0, s * 0.51, top + 0.4), (0.6, 0.04, 0.5), hexc("#4a2a20"))
    lathe(mb, [(0.85, top + 0.8), (0.0, top + 1.5)], 4, lambda t, a, p: ROOF, phase=math.pi / 4)
    rod(mb, (0, 0, top + 1.45), (0, 0, top + 2.1), 0.03, hexc("#555555"))
    rod(mb, (-0.35, 0, top + 1.95), (0.35, 0, top + 1.95), 0.025, hexc("#555555"))
    lathe(mb, [(0.0, top + 1.9), (0.09, top + 1.93), (0.0, top + 2.0)], 6, lambda t, a, p: hexc("#f2c94c"), center=Vector((-0.42, 0, 0)))
    return build(mb, "Barn", sharp_deg=40)


def make_silo():
    mb = MB()
    r, h = 1.45, 6.4
    prof = [(0.0, 0.0), (r + 0.12, 0.0), (r + 0.12, 0.35)]
    bands = 6
    for i in range(bands + 1):
        prof.append((r, 0.35 + (h - 0.35) * i / bands))
    prof.append((r + 0.06, h))
    for i in range(1, 8):
        th = (math.pi / 2) * i / 8
        prof.append(((r + 0.06) * math.cos(th), h + (r + 0.06) * 0.85 * math.sin(th)))
    prof.append((0.0, h + (r + 0.06) * 0.85))

    def colf(t, a, p):
        z = p.z
        if z < 0.4:
            return STONE
        if z >= h - 0.02:
            return hexc("#d6463a") if z < h + 1.0 else hexc("#e15b4c")
        band = int((z - 0.35) / ((h - 0.35) / bands))
        return hexc("#dfe7ee") if band % 2 == 0 else hexc("#c7d3de")
    lathe(mb, prof, 28, colf)
    # はしご（正面の右がわ）
    lx = -0.6
    y = r + 0.12
    for s in (-0.22, 0.22):
        rod(mb, (lx + s, y * 0.92, 0.3), (lx + s, y * 0.92, h), 0.03, hexc("#8a8f96"))
    for i in range(14):
        z = 0.6 + i * (h - 0.8) / 13
        rod(mb, (lx - 0.22, y * 0.92, z), (lx + 0.22, y * 0.92, z), 0.022, hexc("#8a8f96"))
    return build(mb, "Silo", sharp_deg=50)


def make_windmill():
    mb = MB()
    h = 6.2
    prof = [(0.0, 0.0), (1.55, 0.0), (1.5, 0.3), (1.2, h * 0.5), (0.92, h), (1.02, h), (0.0, h + 0.02)]

    def colf(t, a, p):
        if p.z < 0.3:
            return STONE
        b = int(p.z / 1.3)
        return hexc("#fdfaf2") if b % 2 == 0 else hexc("#f1ece0")
    lathe(mb, prof, 8, colf, phase=math.pi / 8)
    # 青いおび
    for z in (2.1, 4.2):
        rr = 1.55 + (z / h) * (0.92 - 1.55) * 1.0 + 0.04
        lathe(mb, [(0.0, z - 0.1), (rr, z - 0.1), (rr, z + 0.1), (0.0, z + 0.1)], 8, lambda t, a, p: hexc("#5aa7e0"), phase=math.pi / 8)
    # 頭（とんがり屋根）
    lathe(mb, [(0.0, h), (1.15, h), (1.1, h + 0.3), (0.0, h + 1.6)], 8, lambda t, a, p: hexc("#e0574a") if p.z < h + 0.31 else hexc("#ea6b5c"), phase=math.pi / 8)
    # 戸と窓（正面 = Blender の +Y）
    box(mb, (0, 1.42, 0.95), (0.9, 0.12, 1.4), hexc("#8a5a34"))
    box(mb, (0, 1.47, 1.68), (1.05, 0.08, 0.14), hexc("#5aa7e0"))
    for z in (3.2, 5.0):
        rr = 1.55 + (z / h) * (0.92 - 1.55)
        box(mb, (0, rr - 0.02, z), (0.5, 0.08, 0.6), hexc("#5b88a8"))
        box(mb, (0, rr + 0.02, z), (0.6, 0.06, 0.08), TRIM)
    # 羽根の軸
    rod(mb, (0, 0.6, h + 0.4), (0, 1.35, h + 0.4), 0.13, hexc("#7a5532"))
    return build(mb, "Windmill", sharp_deg=50)


def make_windmill_blades():
    """風車の羽根。原点が軸の中心。Unity の z 軸（前）まわりに回す"""
    mb = MB()
    lathe(mb, [(0.0, -0.18), (0.26, -0.18), (0.26, 0.18), (0.0, 0.2)], 12, lambda t, a, p: hexc("#e0574a"),
          m=Matrix.Rotation(math.radians(-90), 4, "X"))
    for k in range(4):
        m = Matrix.Rotation(TAU * k / 4 + math.pi / 4, 4, "Y")
        arm = MB()
        box(arm, (0, 0, 1.75), (0.14, 0.12, 3.5), hexc("#8a5a34"))
        # 帆（白い布の格子）
        box(arm, (0.36, 0.03, 2.15), (0.62, 0.04, 2.6), hexc("#fffdf6"))
        for i in range(6):
            box(arm, (0.36, 0.06, 0.95 + i * 0.48), (0.66, 0.04, 0.05), hexc("#c9b18e"))
        box(arm, (0.68, 0.06, 2.15), (0.05, 0.04, 2.6), hexc("#c9b18e"))
        mb.add(arm, m)
    return build(mb, "Windmill_Blades", sharp_deg=50)


# ---------------------------------------------------------------------------
# さく・門・看板
# ---------------------------------------------------------------------------
def make_fence_section(length=2.0):
    """さく 1 区間。くいは片はし（Unity の x = -length/2）だけ。横木は x = -length/2..+length/2"""
    mb = MB()
    hl = length / 2
    px = U(-hl, 0, 0).x
    lathe(mb, [(0.0, 0.0), (0.09, 0.0), (0.09, 1.0), (0.0, 1.18)], 8, lambda t, a, p: WOOD if p.z < 1.0 else WOOD_LIGHT,
          center=Vector((px, 0, 0)))
    for z in (0.42, 0.8):
        box(mb, (0, 0, z), (length + 0.02, 0.07, 0.13), lambda n: WOOD_LIGHT if n.z > 0.5 else WOOD)
    return build(mb, "Fence_Section", sharp_deg=40)


def make_fence_gate():
    mb = MB()
    for s in (-1, 1):
        lathe(mb, [(0.0, 0.0), (0.17, 0.0), (0.17, 2.7), (0.2, 2.75), (0.0, 2.95)], 10, lambda t, a, p: WOOD_DARK if p.z < 2.7 else hexc("#f2c94c"),
              center=Vector((s * 1.7, 0, 0)))
    # アーチ
    pts = [Vector((-1.85, 0, 2.45)), Vector((-1.0, 0, 2.95)), Vector((0, 0, 3.1)), Vector((1.0, 0, 2.95)), Vector((1.85, 0, 2.45))]
    tube(mb, pts, [0.13] * len(pts), 10, lambda t, a, p, d: WOOD)
    # つり下げた看板（花の絵）
    for s in (-1, 1):
        rod(mb, (s * 0.6, 0, 3.05), (s * 0.6, 0, 2.55), 0.02, hexc("#7a5532"))
    rounded_box(mb, (0, 0, 2.3), (1.7, 0.12, 0.62), 0.1, lambda n: hexc("#fff3d6") if abs(n.y) > 0.5 else WOOD_DARK)
    for i, c in enumerate(RAINBOW):
        x = -0.62 + i * 0.25
        uv_sphere(mb, (x, 0.08, 2.3), 0.085, lambda n, c=c: c, seg=10, rings=6, scale=(1, 0.4, 1))
        uv_sphere(mb, (x, -0.08, 2.3), 0.085, lambda n, c=c: c, seg=10, rings=6, scale=(1, 0.4, 1))
    return build(mb, "Fence_Gate", sharp_deg=50)


def make_text_mesh(text, size, colors, extrude=0.04, font_path=None):
    """Blender の文字オブジェクトから、文字の形のメッシュ（1 文字ずつ色ちがい）を作る。フォントがなければ None"""
    cands = [font_path] if font_path else []
    cands += [os.path.join(mc.repo_root(), "unity", "Assets", "Fonts", "MojiSans-Black.ttf"), r"C:\Windows\Fonts\NotoSansJP-VF.ttf"]
    path = next((p for p in cands if p and os.path.exists(p)), None)
    if path is None:
        print("  (看板の文字のフォントがないので、文字なしで作ります)")
        return None
    font = bpy.data.fonts.load(path, check_existing=True)
    mb = MB()
    x = 0.0
    for i, ch in enumerate(text):
        if ch == " ":
            x += size * 0.5
            continue
        cu = bpy.data.curves.new("txt", type="FONT")
        cu.body = ch
        cu.font = font
        cu.size = size
        cu.extrude = extrude
        cu.align_x = "LEFT"
        ob = bpy.data.objects.new("txt", cu)
        bpy.context.scene.collection.objects.link(ob)
        dg = bpy.context.evaluated_depsgraph_get()
        me = ob.evaluated_get(dg).to_mesh()
        col = colors[i % len(colors)]
        if len(me.vertices) == 0:
            x += size * 0.6
        else:
            # フォントによって大きさがちがうので、形の高さを size にそろえて、左からならべる
            xs = [v.co.x for v in me.vertices]
            ys = [v.co.y for v in me.vertices]
            h = max(max(ys) - min(ys), 1e-6)
            k = size / h if ch not in "ょゃゅっ" else size * 0.7 / h
            k = min(k, size * 1.4 / max(max(xs) - min(xs), 1e-6))
            x0, y0 = min(xs), min(ys)
            base = len(mb.V)
            for v in me.vertices:
                mb.V.append(Vector(((v.co.x - x0) * k + x, (v.co.y - y0) * k, v.co.z)))
                mb.C.append(col)
            for poly in me.polygons:
                mb.F.append(tuple(base + i2 for i2 in poly.vertices))
            x += (max(xs) - x0) * k + size * 0.12
        ob.evaluated_get(dg).to_mesh_clear()
        bpy.data.objects.remove(ob)
        bpy.data.curves.remove(cu)
    return mb, x


def make_sign():
    mb = MB()
    for s in (-1, 1):
        lathe(mb, [(0.0, 0.0), (0.08, 0.0), (0.08, 1.9), (0.0, 2.0)], 8, lambda t, a, p: WOOD_DARK, center=Vector((s * 1.05, 0, 0)))
    rounded_box(mb, (0, 0, 1.45), (2.5, 0.14, 1.05), 0.12, lambda n: hexc("#fff3d6") if n.y > 0.5 else WOOD)
    res = make_text_mesh("もじもじ", 0.42, RAINBOW[:4])
    res2 = make_text_mesh("ぼくじょう", 0.3, RAINBOW[2:] + RAINBOW[:2])
    for r, z in ((res, 1.52), (res2, 1.06)):
        if r is None:
            continue
        tm, width = r
        # Blender の文字（XY 平面、+X へ読む、+Z が表）を、正面（Unity の +z）を向いて立てる。
        # 正面から見る人の右（Unity の -x）へ読み、上は Unity の +y
        m = Matrix.Translation(Vector((0, 0.075, z))) @ mc.frame_matrix(U(-1, 0, 0), U(0, 1, 0), U(0, 0, 1)) @ Matrix.Translation(Vector((-width / 2, 0, 0)))
        mb.add(tm, m)
    return build(mb, "Sign", sharp_deg=35)


# ---------------------------------------------------------------------------
# えさ箱・干し草・トラクター
# ---------------------------------------------------------------------------
def make_trough():
    mb = MB()
    L, Wd, Hh = 2.0, 0.75, 0.55
    # Unity の x がながい向き -> Blender の x
    box(mb, (0, 0, 0.12), (L, Wd, 0.08), WOOD_DARK)
    for s in (-1, 1):
        box(mb, (0, s * (Wd / 2 - 0.04), 0.35), (L, 0.08, Hh - 0.1), lambda n: WOOD_LIGHT if n.z > 0.5 else WOOD)
        box(mb, (s * (L / 2 - 0.04), 0, 0.35), (0.08, Wd, Hh - 0.1), lambda n: WOOD_LIGHT if n.z > 0.5 else WOOD)
        for t in (-1, 1):
            box(mb, (s * (L / 2 - 0.12), t * (Wd / 2 - 0.1), 0.06), (0.12, 0.12, 0.12), WOOD_DARK)
    # 中の干し草と、にんじん
    rnd = random.Random(3)
    for i in range(10):
        uv_sphere(mb, (rnd.uniform(-0.8, 0.8), rnd.uniform(-0.18, 0.18), 0.45), rnd.uniform(0.16, 0.24),
                  lambda n: mixc(HAY, HAY_DARK, 0.5 - n.z * 0.5), seg=8, rings=5, scale=(1.3, 1, 0.55))
    for i in range(4):
        x = -0.6 + i * 0.4
        m = Matrix.Translation(Vector((x, rnd.uniform(-0.1, 0.1), 0.55))) @ Matrix.Rotation(rnd.uniform(-0.6, 0.6), 4, "Z") @ Matrix.Rotation(math.pi / 2.4, 4, "Y")
        car = MB()
        lathe(car, [(0.0, -0.18), (0.055, -0.12), (0.045, 0.1), (0.0, 0.14)], 8, lambda t, a, p: hexc("#ff8a2a"))
        for k in range(3):
            rod(car, (0, 0, 0.12), (math.cos(k * 2.1) * 0.05, math.sin(k * 2.1) * 0.05, 0.24), 0.015, LEAF)
        mb.add(car, m)
    return build(mb, "Trough", sharp_deg=40)


def make_hay_round():
    mb = MB()
    r, L = 0.72, 1.1

    def colf(t, a, p, d):
        rr = math.hypot(p.y, p.z - r)
        k = abs(d.x)
        c = mixc(HAY, HAY_DARK, 0.25 + 0.25 * math.sin(a * 9.0) * (1 - k))
        if k > 0.7:
            c = mixc(HAY, HAY_DARK, 0.5 + 0.5 * math.sin(rr * 28.0))
        return c
    # 横たおしの円柱（Blender の X 軸 = Unity の x 軸）
    pts = [Vector((-L / 2 - 0.01, 0, r)), Vector((-L / 2, 0, r)), Vector((-L / 2 + 0.12, 0, r)), Vector((L / 2 - 0.12, 0, r)), Vector((L / 2, 0, r)), Vector((L / 2 + 0.01, 0, r))]
    tube(mb, pts, [0.0, r * 0.93, r, r, r * 0.93, 0.0], 20, colf, up_hint=Vector((0, 0, 1)))
    return build(mb, "Hay_Round")


def make_hay_square():
    mb = MB()
    rounded_box(mb, (0, 0, 0.33), (1.25, 0.7, 0.66), 0.1, lambda n: mixc(HAY, HAY_DARK, 0.15 + 0.3 * abs(n.y)))
    for x in (-0.3, 0.3):
        box(mb, (x, 0, 0.33), (0.07, 0.73, 0.69), hexc("#b5763a"))
    return build(mb, "Hay_Square")


def wheel(mb, center, r, w, hub_col, seg=20):
    """Blender の X 軸を向いた車輪"""
    m = Matrix.Translation(Vector(center)) @ Matrix.Rotation(math.pi / 2, 4, "Y")
    lathe(mb, [(0.0, -w / 2), (r * 0.8, -w / 2), (r, -w * 0.35), (r, w * 0.35), (r * 0.8, w / 2), (0.0, w / 2)], seg,
          lambda t, a, p: hexc("#3a3a40") if math.hypot(p.x, p.y) > r * 0.62 else hub_col, m=m)


def make_tractor():
    mb = MB()
    green = hexc("#4cbf6a")
    # 本体（Unity の前 = Blender の +Y）
    rounded_box(mb, (0, 0.55, 0.95), (1.0, 1.5, 0.75), 0.2, lambda n: green if n.z > -0.5 else scalec(green, 0.8))
    rounded_box(mb, (0, -0.45, 1.05), (1.2, 0.9, 0.5), 0.15, lambda n: green)
    # 運転席の屋根と柱
    for sx in (-1, 1):
        for sy in (-1, 1):
            rod(mb, (sx * 0.5, -0.45 + sy * 0.38, 1.2), (sx * 0.5, -0.45 + sy * 0.38, 2.15), 0.04, hexc("#e8e8e8"))
    rounded_box(mb, (0, -0.45, 2.2), (1.3, 1.1, 0.12), 0.05, lambda n: hexc("#ffd23f"))
    rounded_box(mb, (0, -0.4, 1.35), (0.5, 0.45, 0.25), 0.1, lambda n: hexc("#6b4a2e"))
    # 煙突とライト
    rod(mb, (0.25, 0.95, 1.25), (0.25, 0.95, 1.85), 0.06, hexc("#555a60"))
    for sx in (-1, 1):
        uv_sphere(mb, (sx * 0.32, 1.3, 1.05), 0.1, lambda n: hexc("#fff4b8") if n.y > 0.3 else hexc("#cccccc"), seg=10, rings=6)
    # 車輪（うしろは大きい）
    for sx in (-1, 1):
        wheel(mb, (sx * 0.72, -0.5, 0.62), 0.62, 0.36, hexc("#ffd23f"))
        wheel(mb, (sx * 0.6, 0.85, 0.36), 0.36, 0.26, hexc("#ffd23f"))
    return build(mb, "Tractor", sharp_deg=45)


# ---------------------------------------------------------------------------
# 木・しげみ・花・草・岩
# ---------------------------------------------------------------------------
def canopy_blob(mb, center, r, rnd, light=LEAF_LIGHT, base=LEAF, dark=LEAF_DARK, seg=14):
    s = rnd.random() * 10

    def colf(n):
        c = mixc(dark, base, sstep(-0.6, 0.2, n.z))
        c = mixc(c, light, sstep(0.35, 0.9, n.z) * 0.8)
        return wind(c, 0.35 + 0.35 * sstep(-0.2, 0.8, n.z))

    def dent(n):
        return 1.0 + 0.08 * math.sin(n.x * 5 + s) * math.sin(n.y * 4 + s * 1.3) + 0.05 * math.sin(n.z * 7 + s)
    uv_sphere(mb, center, r, colf, seg=seg, rings=seg // 2 + 2, dent=dent)


def trunk(mb, h, r0, r1, rnd, lean=0.12):
    pts = []
    radii = []
    lx, ly = rnd.uniform(-lean, lean), rnd.uniform(-lean, lean)
    n = 6
    for i in range(n + 1):
        t = i / n
        pts.append(Vector((lx * t * t, ly * t * t, -0.1 + (h + 0.1) * t)))
        radii.append(mc.lerp(r0 * 1.25, r1, t ** 0.7) if i > 0 else r0 * 1.35)
    pts.append(pts[-1] + Vector((0, 0, 0.01)))
    radii.append(0.0)
    tube(mb, pts, radii, 10, lambda t, a, p, d: with_alpha(mixc(BARK, scalec(BARK, 0.8), 0.5 + 0.5 * math.sin(a * 4 + p.z * 3)), 0.0))
    return pts[-2]


def make_tree_round(name="Tree_Round", seed=1, apples=False):
    rnd = random.Random(seed)
    mb = MB()
    top = trunk(mb, 2.4, 0.28, 0.17, rnd)
    for k in range(2):
        a = rnd.uniform(0, TAU)
        b0 = Vector((top.x * 0.5, top.y * 0.5, 1.5 + k * 0.4))
        b1 = b0 + Vector((math.cos(a) * 0.7, math.sin(a) * 0.7, 0.8))
        tube(mb, [b0, b1], [0.09, 0.05], 8, lambda t, a2, p, d: BARK)
    c = Vector((top.x, top.y, 3.6))
    blobs = [(c, 1.55)]
    for k in range(5):
        a = TAU * k / 5 + rnd.uniform(-0.3, 0.3)
        d = rnd.uniform(0.9, 1.2)
        blobs.append((c + Vector((math.cos(a) * d, math.sin(a) * d, rnd.uniform(-0.5, 0.3))), rnd.uniform(0.85, 1.15)))
    blobs.append((c + Vector((0, 0, 1.0)), 1.05))
    for p, r in blobs:
        canopy_blob(mb, p, r, rnd)
    if apples:
        for k in range(16):
            p, r = blobs[k % len(blobs)]
            th = rnd.uniform(0.2, 1.2)
            ph = rnd.uniform(0, TAU)
            n = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th) * 0.4 - 0.1)).normalized()
            q = p + n * (r * 0.97)
            uv_sphere(mb, q, 0.15, lambda nn: wind(mixc(APPLE, hexc("#ff7a6a"), sstep(0.3, 0.9, nn.z)), 0.5), seg=10, rings=6)
    return build(mb, name)


def make_tree_pine(seed=4):
    rnd = random.Random(seed)
    mb = MB()
    trunk(mb, 1.6, 0.22, 0.14, rnd, lean=0.03)
    z = 1.1
    for k, (r, h) in enumerate([(1.6, 2.0), (1.3, 1.8), (1.0, 1.6), (0.7, 1.3)]):
        def colf(t, a, p, k=k):
            c = mixc(scalec(PINE, 0.85), PINE_LIGHT, t * 0.9)
            return wind(c, 0.2 + 0.4 * t)
        lathe(mb, [(0.0, z - 0.05), (r, z), (r * 0.9, z + 0.12), (0.0, z + h)], 14, colf,
              rfn=lambda t, a: 1.0 + 0.08 * math.sin(a * 7 + k))
        z += h * 0.55
    return build(mb, "Tree_Pine")


def make_bush(seed=6):
    rnd = random.Random(seed)
    mb = MB()
    for k in range(5):
        a = TAU * k / 5
        p = Vector((math.cos(a) * 0.45, math.sin(a) * 0.35, 0.45 + rnd.uniform(-0.1, 0.1)))
        canopy_blob(mb, p, rnd.uniform(0.5, 0.7), rnd, seg=10)
    canopy_blob(mb, Vector((0, 0, 0.75)), 0.65, rnd, seg=12)
    for k in range(6):
        a = rnd.uniform(0, TAU)
        p = Vector((math.cos(a) * 0.75, math.sin(a) * 0.62, rnd.uniform(0.55, 1.1)))
        c = FLOWER_COLORS[k % 3]
        uv_sphere(mb, p, 0.09, lambda n, c=c: wind(c, 0.4), seg=8, rings=5)
    return build(mb, "Bush")


def tulip(mb, base, h, col, rnd):
    top = base + Vector((rnd.uniform(-0.05, 0.05), rnd.uniform(-0.05, 0.05), h))
    tube(mb, [base, base.lerp(top, 0.5), top], [0.025, 0.022, 0.02], 6, lambda t, a, p, d: wind(LEAF_DARK, t * 0.8))
    for k in range(5):
        a = TAU * k / 5
        m = Matrix.Translation(top) @ Matrix.Rotation(a, 4, "Z") @ Matrix.Rotation(0.35, 4, "X")
        pet = MB()
        uv_sphere(pet, (0, 0.05, 0.11), 0.1, lambda n: wind(mixc(scalec(col, 0.85), col, sstep(-0.5, 0.6, n.z)), 1.0), seg=8, rings=6, scale=(0.75, 0.45, 1.25))
        mb.add(pet, m)
    # 葉
    for s in (-1, 1):
        tube(mb, [base + Vector((0, 0, 0.02)), base + Vector((s * 0.1, 0, 0.18)), base + Vector((s * 0.16, 0, 0.3))], [0.03, 0.035, 0.0], 6,
             lambda t, a, p, d: wind(LEAF, 0.2 + t * 0.6), oval=(1.0, 0.3))


def make_flower_bed():
    rnd = random.Random(8)
    mb = MB()
    L, Wd = 2.6, 1.3
    box(mb, (0, 0, 0.1), (L - 0.1, Wd - 0.1, 0.18), hexc("#8a5a3c"))
    for s in (-1, 1):
        box(mb, (0, s * Wd / 2, 0.14), (L + 0.14, 0.14, 0.28), lambda n: WOOD_LIGHT if n.z > 0.5 else WOOD)
        box(mb, (s * L / 2, 0, 0.14), (0.14, Wd + 0.14, 0.28), lambda n: WOOD_LIGHT if n.z > 0.5 else WOOD)
    for i in range(6):
        for j in range(3):
            base = Vector((-L / 2 + 0.3 + i * (L - 0.6) / 5 + rnd.uniform(-0.05, 0.05), -0.35 + j * 0.35 + rnd.uniform(-0.04, 0.04), 0.18))
            tulip(mb, base, rnd.uniform(0.35, 0.5), FLOWER_COLORS[(i + j * 2) % 5], rnd)
    return build(mb, "Flower_Bed")


def daisy(mb, base, h, petal, center, rnd):
    top = base + Vector((rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), h))
    tube(mb, [base, top], [0.015, 0.012], 5, lambda t, a, p, d: wind(LEAF_DARK, t))
    for k in range(8):
        a = TAU * k / 8
        p = top + Vector((math.cos(a) * 0.055, math.sin(a) * 0.055, 0))
        uv_sphere(mb, p, 0.04, lambda n: wind(petal, 1.0), seg=6, rings=4, scale=(1.4, 0.7, 0.35),
                  rot=Matrix.Rotation(a, 4, "Z"))
    uv_sphere(mb, top + Vector((0, 0, 0.01)), 0.035, lambda n: wind(center, 1.0), seg=8, rings=5, scale=(1, 1, 0.6))


def make_flowers_wild():
    rnd = random.Random(9)
    mb = MB()
    for k in range(6):
        a = rnd.uniform(0, TAU)
        d = rnd.uniform(0, 0.35)
        base = Vector((math.cos(a) * d, math.sin(a) * d, 0))
        if k % 3 == 2:
            daisy(mb, base, rnd.uniform(0.18, 0.26), hexc("#9fc4ff"), hexc("#fff3a0"), rnd)
        else:
            daisy(mb, base, rnd.uniform(0.2, 0.32), WHITE, hexc("#ffcc33"), rnd)
    return build(mb, "Flowers_Wild")


def make_grass_tuft():
    rnd = random.Random(10)
    mb = MB()
    for k in range(7):
        a = TAU * k / 7 + rnd.uniform(-0.3, 0.3)
        h = rnd.uniform(0.18, 0.34)
        lean = rnd.uniform(0.04, 0.12)
        base = Vector((math.cos(a) * 0.05, math.sin(a) * 0.05, -0.01))
        tip = base + Vector((math.cos(a) * lean, math.sin(a) * lean, h))
        mid = base.lerp(tip, 0.5) + Vector((0, 0, 0.02))
        side = Vector((-math.sin(a), math.cos(a), 0))
        ids = []
        for p, w, t in ((base, 0.035, 0.0), (mid, 0.025, 0.5), (tip, 0.0, 1.0)):
            c = wind(mixc(GRASS_DARK, GRASS_LIGHT, t), t)
            if w > 0:
                ids.append((mb.v(p - side * w, c), mb.v(p + side * w, c)))
            else:
                ids.append((mb.v(p, c),))
        mb.f(ids[0][0], ids[0][1], ids[1][1], ids[1][0])
        mb.f(ids[1][0], ids[1][1], ids[2][0])
        # 裏面
        mb.f(ids[0][0], ids[1][0], ids[1][1], ids[0][1])
        mb.f(ids[1][0], ids[2][0], ids[1][1])
    return build(mb, "Grass_Tuft")


def make_rock(name, seed, scale):
    rnd = random.Random(seed)
    mb = MB()
    s = rnd.random() * 10

    def dent(n):
        return 1.0 + 0.12 * fbm(n * 1.0, 1.4, 3, s)

    def colf(n):
        c = mixc(scalec(STONE, 0.85), scalec(STONE, 1.1), sstep(-0.3, 0.6, n.z))
        return mixc(c, hexc("#8fbf5f"), sstep(0.55, 0.85, n.z + 0.2 * fbm(n, 3.0, 2, s)) * 0.8)
    uv_sphere(mb, (0, 0, scale[2] * 0.35), 1.0, colf, seg=16, rings=10, scale=scale, dent=dent)
    return build(mb, name, sharp_deg=60)


# ---------------------------------------------------------------------------
# 池・ステージ・雲・おやつ
# ---------------------------------------------------------------------------
def make_pond_rim(r=3.2):
    rnd = random.Random(12)
    mb = MB()
    n = 22
    for k in range(n):
        a = TAU * k / n + rnd.uniform(-0.05, 0.05)
        rr = r + rnd.uniform(0.05, 0.25)
        p = Vector((math.cos(a) * rr, math.sin(a) * rr, 0.05))
        sz = rnd.uniform(0.32, 0.48)
        uv_sphere(mb, p, sz, lambda nn: mixc(scalec(STONE, 0.9), scalec(STONE, 1.12), sstep(-0.2, 0.7, nn.z)), seg=10, rings=6,
                  scale=(1.3, 1.0, 0.55), rot=Matrix.Rotation(a, 4, "Z"))
    # がま（ふちの草）
    for k in range(7):
        a = rnd.uniform(0, TAU)
        base = Vector((math.cos(a) * (r - 0.2), math.sin(a) * (r - 0.2), 0.0))
        for j in range(3):
            tip = base + Vector((rnd.uniform(-0.12, 0.12), rnd.uniform(-0.12, 0.12), rnd.uniform(0.7, 1.1)))
            tube(mb, [base, tip], [0.02, 0.01], 5, lambda t, a2, p, d: wind(LEAF_DARK, t * 0.8))
            if j == 0:
                tube(mb, [tip - Vector((0, 0, 0.26)), tip - Vector((0, 0, 0.05))], [0.05, 0.05], 6, lambda t, a2, p, d: wind(hexc("#8a5a34"), 0.8))
    # はす の葉と花（水の上）
    for k in range(6):
        a = rnd.uniform(0, TAU)
        d = rnd.uniform(0.8, r - 0.7)
        c = Vector((math.cos(a) * d, math.sin(a) * d, 0.08))
        rad = rnd.uniform(0.3, 0.42)
        ids = []
        cut = rnd.uniform(0, TAU)
        for j in range(14):
            aa = cut + 0.35 + (TAU - 0.7) * j / 13
            ids.append(mb.v(c + Vector((math.cos(aa) * rad, math.sin(aa) * rad, 0)), hexc("#5fb85a")))
        cid = mb.v(c + Vector((0, 0, 0.01)), hexc("#7fd06a"))
        for j in range(13):
            mb.f(cid, ids[j], ids[j + 1])
        if k % 2 == 0:
            for j in range(6):
                aa = TAU * j / 6
                uv_sphere(mb, c + Vector((math.cos(aa) * 0.08, math.sin(aa) * 0.08, 0.08)), 0.07, lambda nn: hexc("#ffb3d1"), seg=6, rings=4,
                          scale=(1.4, 0.7, 0.8), rot=Matrix.Rotation(aa, 4, "Z"))
            uv_sphere(mb, c + Vector((0, 0, 0.1)), 0.05, lambda nn: hexc("#ffe066"), seg=6, rings=4)
    return build(mb, "Pond_Rim", sharp_deg=60)


def make_pond_water(r=3.35):
    """水面。頂点カラーのアルファ = 深さ（まん中 1、ふち 0）。Unity の水のシェーダーが色をつける"""
    mb = MB()
    rings = []
    nr, seg = 8, 48
    for i in range(nr + 1):
        t = i / nr
        rr = r * t
        if i == 0:
            rings.append([mb.v((0, 0, 0.03), with_alpha(hexc("#4fb6e8"), 1.0))])
            continue
        ring = []
        for j in range(seg):
            a = TAU * j / seg
            w = 1.0 + 0.04 * math.sin(a * 5)
            ring.append(mb.v((math.cos(a) * rr * w, math.sin(a) * rr * w, 0.03), with_alpha(hexc("#4fb6e8"), 1.0 - t ** 1.5)))
        rings.append(ring)
    for i in range(nr):
        A, B = rings[i], rings[i + 1]
        if len(A) == 1:
            for j in range(seg):
                mb.f(A[0], B[j], B[(j + 1) % seg])
        else:
            for j in range(seg):
                mb.f(A[j], B[j], B[(j + 1) % seg], A[(j + 1) % seg])
    ob = build(mb, "Pond_Water")
    fix_normals_up(ob)
    return ob


def make_stage(r=3.0, h=0.1):
    mb = MB()
    seg = 40

    def colf(t, a, p):
        rr = math.hypot(p.x, p.y)
        if p.z < h - 0.01:
            return WOOD_DARK
        ring = int(rr / 0.5)
        return WOOD_LIGHT if ring % 2 == 0 else hexc("#dcae70")
    prof = [(0.0, 0.0), (r, 0.0), (r, h)]
    for i in range(7, -1, -1):
        prof.append((r * i / 7.0 if i > 0 else 0.0, h))
    lathe(mb, prof, seg, colf)
    # まん中の星
    for k in range(5):
        a = TAU * k / 5
        uv_sphere(mb, (math.cos(a) * 0.38, math.sin(a) * 0.38, h + 0.005), 0.32, lambda n: hexc("#ffd23f"), seg=8, rings=4,
                  scale=(1.0, 0.35, 0.03), rot=Matrix.Rotation(a, 4, "Z"))
    uv_sphere(mb, (0, 0, h + 0.006), 0.36, lambda n: hexc("#ffd23f"), seg=12, rings=4, scale=(1, 1, 0.03))
    # まわりの柱と、三角の旗
    poles = 6
    tops = []
    for k in range(poles):
        a = TAU * k / poles + TAU / 12
        p = Vector((math.cos(a) * (r + 0.25), math.sin(a) * (r + 0.25), 0))
        lathe(mb, [(0.0, 0.0), (0.07, 0.0), (0.07, 2.1), (0.0, 2.15)], 8, lambda t, a2, pp: hexc("#ffffff") if int(pp.z / 0.35) % 2 == 0 else hexc("#ff7a8a"),
              center=p)
        uv_sphere(mb, p + Vector((0, 0, 2.2)), 0.13, lambda n, k=k: RAINBOW[k % len(RAINBOW)], seg=10, rings=6)
        tops.append(p + Vector((0, 0, 2.05)))
    for k in range(poles):
        a, b = tops[k], tops[(k + 1) % poles]
        nflag = 7
        pts = []
        for i in range(nflag + 1):
            t = i / nflag
            pts.append(a.lerp(b, t) - Vector((0, 0, 0.35 * math.sin(math.pi * t))))
        tube(mb, pts, [0.012] * len(pts), 4, lambda t, a2, p, d: with_alpha(hexc("#ffffff"), 0.3))
        for i in range(nflag):
            p0, p1 = pts[i], pts[i + 1]
            mid = p0.lerp(p1, 0.5)
            c = wind(RAINBOW[(i + k) % len(RAINBOW)], 1.0)
            tip = mid - Vector((0, 0, 0.32))
            i0 = mb.v(p0.lerp(p1, 0.1), c)
            i1 = mb.v(p0.lerp(p1, 0.9), c)
            i2 = mb.v(tip, c)
            mb.f(i0, i1, i2)
            mb.f(i0, i2, i1)
    return build(mb, "Stage", sharp_deg=50)


def make_cloud(name, seed):
    rnd = random.Random(seed)
    mb = MB()
    n = rnd.randint(5, 7)
    for k in range(n):
        x = (k - (n - 1) / 2) * 1.6 + rnd.uniform(-0.3, 0.3)
        r = rnd.uniform(1.4, 2.3) * (1.0 - abs(k - (n - 1) / 2) / n * 0.6)
        uv_sphere(mb, (x, rnd.uniform(-0.6, 0.6), rnd.uniform(-0.2, 0.5)), r,
                  lambda nn: mixc(hexc("#dbe8f7"), WHITE, sstep(-0.6, 0.3, nn.z)), seg=12, rings=8, scale=(1.0, 0.8, 0.7))
    return build(mb, name)


def make_apple():
    mb = MB()
    uv_sphere(mb, (0, 0, 0.13), 0.14, lambda n: mixc(APPLE, hexc("#ff8a7a"), sstep(0.2, 0.9, n.z + n.x * 0.3)), seg=14, rings=10,
              dent=lambda n: 1.0 - 0.18 * sstep(0.75, 1.0, n.z) - 0.1 * sstep(0.8, 1.0, -n.z))
    rod(mb, (0, 0, 0.22), (0.02, 0, 0.32), 0.012, hexc("#6b4a2e"))
    uv_sphere(mb, (0.06, 0, 0.3), 0.05, lambda n: LEAF, seg=8, rings=4, scale=(1.4, 0.6, 0.25), rot=Matrix.Rotation(0.5, 4, "Y"))
    return build(mb, "Apple")


def makers(layout):
    return [
        lambda: make_ground(layout),
        make_backdrop,
        make_barn,
        make_silo,
        make_windmill,
        make_windmill_blades,
        lambda: make_fence_section(layout["fenceSegment"]),
        make_fence_gate,
        make_sign,
        make_trough,
        make_hay_round,
        make_hay_square,
        make_tractor,
        lambda: make_tree_round("Tree_Round", 1),
        lambda: make_tree_round("Tree_Apple", 2, apples=True),
        make_tree_pine,
        make_bush,
        make_flower_bed,
        make_flowers_wild,
        make_grass_tuft,
        lambda: make_rock("Rock_A", 1, (1.0, 0.8, 0.7)),
        lambda: make_rock("Rock_B", 2, (0.6, 0.5, 0.5)),
        lambda: make_pond_rim(layout["pond"]["r"]),
        lambda: make_pond_water(layout["pond"]["r"] + 0.15),
        lambda: make_stage(layout["stage"]["r"], layout["stage"]["h"]),
        lambda: make_cloud("Cloud_A", 21),
        lambda: make_cloud("Cloud_B", 22),
        make_apple,
    ]


def main():
    layout = load_layout()
    mc.run(makers(layout), "ranch_kit.blend")


if __name__ == "__main__":
    main()
