"""
牧場のキットのテスト（Blender の中で動かす）
  blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_ranch_kit.py
一時フォルダに書き出して、形・色・大きさ・向きを確かめる。
"""
import math
import os
import sys
import tempfile
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "scripts"))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import build_ranch_kit as kit  # noqa: E402
import moji_common as mc  # noqa: E402

FAILS = []


def check(cond, msg):
    if not cond:
        FAILS.append(msg)
        print("FAIL:", msg)


def bounds(ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return lo, hi


def main():
    layout = kit.load_layout()
    out = tempfile.mkdtemp()
    obs = mc.run(kit.makers(layout), "ranch_kit_test.blend", out, os.path.join(out, "ranch_kit_test.blend"))
    names = {o.name for o in obs}
    for n in ("Ranch_Ground", "Ranch_Backdrop", "Barn", "Silo", "Windmill", "Windmill_Blades", "Fence_Section", "Fence_Gate", "Sign",
              "Trough", "Hay_Round", "Hay_Square", "Tractor", "Tree_Round", "Tree_Apple", "Tree_Pine", "Bush", "Flower_Bed",
              "Flowers_Wild", "Grass_Tuft", "Rock_A", "Rock_B", "Pond_Rim", "Pond_Water", "Stage", "Cloud_A", "Cloud_B", "Apple"):
        check(n in names, f"{n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"{n}.fbx がない")
    for ob in obs:
        check("Col" in ob.data.color_attributes, f"{ob.name} に頂点カラーがない")
        check(len(ob.data.polygons) > 0, f"{ob.name} に面がない")
        lo, hi = bounds(ob)
        check(all(not math.isnan(c) for c in (*lo, *hi)), f"{ob.name} に NaN")
        if ob.name not in ("Ranch_Backdrop", "Pond_Water", "Ranch_Ground", "Cloud_A", "Cloud_B", "Windmill_Blades"):
            # 岩・しげみ・池のふちの石は、わざと地面にうめている（うかないように）
            sink = 0.5 if ob.name in ("Bush", "Rock_A", "Rock_B", "Pond_Rim") else 0.2
            check(lo.z > -sink, f"{ob.name} が地面より下にある ({lo.z:.2f})")
    by = {o.name: o for o in obs}
    # 大きさ（1 m の もじっこ にあわせた、おもちゃのような牧場）
    lo, hi = bounds(by["Barn"])
    check(8.5 < hi.z < 10.0, f"納屋の高さ（風見どりまで） {hi.z:.2f}")
    lo, hi = bounds(by["Fence_Section"])
    check(0.9 < hi.z < 1.4, f"さくの高さ {hi.z:.2f}")
    check(abs((hi.x - lo.x) - layout["fenceSegment"]) < 0.3, "さく 1 区間の長さ")
    # 地面：さくの内側は平ら、外は丘
    ground = by["Ranch_Ground"]
    inside = [v.co.z for v in ground.data.vertices if math.hypot(v.co.x, v.co.y) < layout["flatRadius"] - 0.5]
    outside = [v.co.z for v in ground.data.vertices if math.hypot(v.co.x, v.co.y) > layout["flatRadius"] + 20]
    check(max(abs(z) for z in inside) < 1e-4, "さくの内側は平ら")
    check(max(outside) > 3.0, "さくの外は丘")
    # 地面の面は上向き
    up = sum(1 for p in ground.data.polygons if p.normal.z > 0)
    check(up > len(ground.data.polygons) * 0.95, "地面の面が上を向いていない")
    # 正面（Unity の +z = 書き出した Blender の -Y）に 納屋の戸 と 看板の文字
    for name in ("Barn", "Sign"):
        lo, hi = bounds(by[name])
        check(-lo.y > hi.y - 0.05, f"{name} の正面が Unity の +z（Blender の -Y）を向いていない")
    # 風でゆれる重み（頂点カラーのアルファ）：木の葉はゆれる、幹はゆれない
    tree = by["Tree_Round"]
    col = tree.data.color_attributes["Col"]
    alphas = [col.data[i].color[3] for i in range(len(col.data))]
    check(max(alphas) > 0.5 and min(alphas) < 0.05, "木の葉だけ ゆれる重み")
    # 池の水：アルファは深さ（まん中 1、ふち 0）
    water = by["Pond_Water"]
    wcol = water.data.color_attributes["Col"]
    wa = [wcol.data[i].color[3] for i in range(len(wcol.data))]
    check(max(wa) > 0.9 and min(wa) < 0.1, "池の深さ")
    # 地面の道の色：門から広場へ
    for x, z in ((0.0, -25.0), (0.4, -8.0)):
        check(kit.path_dist(layout, x, z) < 0.5, f"道が門から広場へ のびている ({x}, {z})")
    # 座標：Unity の座標 -> 設計の座標
    check(tuple(mc.U(1, 2, 3)) == (1, 3, 2), "U()")


try:
    main()
except Exception:
    traceback.print_exc()
    FAILS.append("例外")
print(f"ranch kit tests: {'FAILED ' + str(len(FAILS)) if FAILS else 'OK'}")
sys.exit(1 if FAILS else 0)
