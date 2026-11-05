"""
もじもじ牧場 — もじっこ の かざり・きもちの しるし の生成スクリプト

もじっこ の体は、子どもが書いた線から Unity で作る（MojiMeshBuilder）。顔や手足はつけない（文字そのものが うごく）。
ここでは、
  - がったいした もじっこ の おうかん
  - きもちを あらわす 立体の しるし（ことばの かわりに、もじっこ の上に うかんで きえる）
    きらきら星・ハート・おんぷ・しずく・Zz
を作り、FBX を書き出す。大きさは、もじっこ の高さ 1 m に合わせる。しるしは正面（Unity の +z）を向く。

使い方:
  blender -b --factory-startup --python blender/scripts/build_moji_parts.py -- [fbx_out_dir] [blend_out]
"""
import math
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moji_common as mc  # noqa: E402
from moji_common import MB, TAU, U, build, hexc, lathe, mixc, sstep, tube, uv_sphere  # noqa: E402

GOLD = hexc("#ffcf3f")
GOLD_DARK = hexc("#e2a91e")
HEART = hexc("#ff5c86")
NOTE = hexc("#7a5cff")
DROP = hexc("#56c2ff")
ZZ = hexc("#8fa8ff")


def extrude_outline(mb, pts2d, depth, col_front, col_side):
    """Unity の x-y 平面の 凸でない輪郭（反時計回り）を、+z と -z に depth/2 ずつ厚みをつける。
    ふたは まん中の点からの扇形（星・ハートのような、まん中から見える形だけ）"""
    n = len(pts2d)
    cx = sum(p[0] for p in pts2d) / n
    cy = sum(p[1] for p in pts2d) / n
    front = [mb.v(U(x, y, depth / 2), col_front) for x, y in pts2d]
    back = [mb.v(U(x, y, -depth / 2), col_front) for x, y in pts2d]
    fc = mb.v(U(cx, cy, depth / 2 + depth * 0.4), col_front)
    bc = mb.v(U(cx, cy, -depth / 2 - depth * 0.4), col_front)
    for i in range(n):
        j = (i + 1) % n
        mb.f(fc, front[j], front[i])
        mb.f(bc, back[i], back[j])
        a0 = U(pts2d[i][0], pts2d[i][1], depth / 2)
        a1 = U(pts2d[j][0], pts2d[j][1], depth / 2)
        b0 = U(pts2d[i][0], pts2d[i][1], -depth / 2)
        b1 = U(pts2d[j][0], pts2d[j][1], -depth / 2)
        # 横の面は、うら表どちらからも見えるように（頂点は べつにして、法線がまざらないように）
        ids = [mb.v(p, col_side) for p in (a0, a1, b1, b0)]
        mb.f(*ids)
        ids = [mb.v(p, col_side) for p in (b0, b1, a1, a0)]
        mb.f(*ids)


def make_crown():
    """がったいした もじっこ の おうかん"""
    mb = MB()
    r, h = 0.11, 0.07
    lathe(mb, [(0.0, 0.0), (r, 0.0), (r, h), (r * 0.9, h), (r * 0.9, 0.01), (0.0, 0.01)], 20,
          lambda t, a, p: GOLD if p.z > 0.005 else GOLD_DARK)
    for k in range(5):
        a = TAU * k / 5
        base = Vector((math.cos(a) * r * 0.95, math.sin(a) * r * 0.95, h))
        tip = base + Vector((0, 0, 0.07))
        tube(mb, [base, tip, tip + Vector((0, 0, 0.0001))], [0.03, 0.006, 0.0], 8, lambda t, a2, p, d: GOLD)
        uv_sphere(mb, tip + Vector((0, 0, 0.012)), 0.017, lambda n, k=k: hexc("#ff5a7a") if k % 2 else hexc("#5ac8ff"), seg=8, rings=5)
    for k in range(5):
        a = TAU * (k + 0.5) / 5
        uv_sphere(mb, (math.cos(a) * r * 1.0, math.sin(a) * r * 1.0, h * 0.5), 0.016, lambda n: hexc("#ff5a7a"), seg=8, rings=5)
    return build(mb, "Moji_Crown")


def make_star():
    """きらきら（うまれる・がったい・よろこぶ）"""
    mb = MB()
    pts = []
    for k in range(10):
        a = math.pi / 2 + TAU * k / 10
        rr = 0.1 if k % 2 == 0 else 0.045
        pts.append((math.cos(a) * rr, math.sin(a) * rr))
    extrude_outline(mb, pts, 0.03, hexc("#fff2a0"), GOLD)
    return build(mb, "Moji_Star", smooth=False)


def make_heart():
    """ハート（なかよし・あいさつ）"""
    mb = MB()
    pts = []
    for k in range(40):
        t = TAU * k / 40
        # ハートの曲線（上下をさかさにならないように、y を上に）
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((x * 0.0062, y * 0.0062))
    pts.reverse()  # 反時計回りに
    extrude_outline(mb, pts, 0.045, HEART, mixc(HEART, hexc("#c23060"), 0.5))
    return build(mb, "Moji_Heart")


def make_note():
    """おんぷ（おどる・うれしい）"""
    mb = MB()
    uv_sphere(mb, U(0, 0, 0), 0.045, lambda n: NOTE, seg=12, rings=8, scale=(1.3, 0.6, 1.0))
    # 正面から見る人の右は Unity の -x
    stem = [U(-0.05, 0.0, 0), U(-0.05, 0.2, 0)]
    tube(mb, [stem[0], stem[0].lerp(stem[1], 0.5), stem[1]], [0.012, 0.012, 0.012], 8, lambda t, a, p, d: NOTE)
    flag = [U(-0.05, 0.2, 0), U(-0.1, 0.16, 0), U(-0.12, 0.1, 0), U(-0.1, 0.06, 0)]
    tube(mb, flag + [flag[-1]], [0.014, 0.014, 0.012, 0.008, 0.0], 8, lambda t, a, p, d: NOTE)
    return build(mb, "Moji_Note")


def make_drop():
    """しずく（みずあそび・あせ）"""
    mb = MB()
    prof = [(0.0, -0.06)]
    for i in range(1, 12):
        t = i / 11
        a = math.pi * t
        r = 0.05 * math.sin(a) ** 0.9 * (1.0 - 0.4 * t)
        prof.append((r, -0.06 + 0.15 * t ** 1.3))
    prof.append((0.0, 0.1))
    lathe(mb, prof, 14, lambda t, a, p: mixc(DROP, hexc("#e6f8ff"), sstep(0.4, 1.0, t) * 0.5 + 0.3 * sstep(0.3, 0.9, math.cos(a))))
    return build(mb, "Moji_Drop")


def make_zz():
    """Zz（ねむい・おひるね）。Z の字を 2 つ"""
    mb = MB()
    # 正面から見る人の左上 → 右上 → 左下 → 右下（見る人の右は Unity の -x）
    for (cx, cy, s) in ((0.0, 0.0, 0.1), (-0.1, 0.09, 0.065)):
        pts = [U(cx + s / 2, cy + s / 2, 0), U(cx - s / 2, cy + s / 2, 0), U(cx + s / 2, cy - s / 2, 0), U(cx - s / 2, cy - s / 2, 0)]
        for a, b in ((0, 1), (1, 2), (2, 3)):
            mc.rod(mb, pts[a], pts[b], s * 0.13, ZZ, seg=8)
    return build(mb, "Moji_Zz")


MAKERS = [make_crown, make_star, make_heart, make_note, make_drop, make_zz]


def main():
    mc.run(MAKERS, "moji_parts.blend")


if __name__ == "__main__":
    main()
