"""
うみべ・もり・ゆきやま・うちゅう のキットのテスト（Blender の中で動かす）
  blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_field_kits.py
一時フォルダに書き出して、そろっているか・地面にのっているか・地面と水の形・正面の向きを確かめる。
"""
import json
import math
import os
import sys
import tempfile
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "scripts"))

from mathutils import Vector  # noqa: E402

import build_beach_kit as beach  # noqa: E402
import build_forest_kit as forest  # noqa: E402
import build_snow_kit as snow  # noqa: E402
import build_space_kit as space  # noqa: E402
import moji_common as mc  # noqa: E402

FAILS = []
MODELS = os.path.join(mc.repo_root(), "unity", "Assets", "Art", "Models")


def check(cond, msg):
    if not cond:
        FAILS.append(msg)
        print("FAIL:", msg)


def bounds(ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return lo, hi


def unity_xz(v):
    """書き出した Blender の座標 -> Unity の (x, z)（Blender(X, Y, Z) -> Unity(-X, Z, -Y)）"""
    return -v.x, -v.y


def common_checks(obs, flat_kits, sink_kits):
    for ob in obs:
        check("Col" in ob.data.color_attributes, f"{ob.name} に頂点カラーがない")
        check(len(ob.data.polygons) > 0, f"{ob.name} に面がない")
        lo, hi = bounds(ob)
        check(all(not math.isnan(c) for c in (*lo, *hi)), f"{ob.name} に NaN")
        if ob.name not in flat_kits:
            sink = 0.5 if ob.name in sink_kits else 0.2
            check(lo.z > -sink, f"{ob.name} が地面より下にある ({lo.z:.2f})")
            check(hi.z < 14.0, f"{ob.name} が高すぎる ({hi.z:.2f})")


def layout_kits(layout):
    """配置ファイルが使う キットの名前（置く物・ちらす物）"""
    names = {p["kit"] for p in layout["props"]} | {s["kit"] for s in layout["scatter"]} | {k["name"] for k in layout["kits"]}
    return names


def test_beach():
    layout = beach.load_layout()
    out = tempfile.mkdtemp()
    obs = mc.run(beach.makers(layout), "beach_kit_test.blend", out, os.path.join(out, "beach_kit_test.blend"))
    by = {o.name: o for o in obs}
    for n in ("Beach_Ground", "Beach_Sea", "Beach_Backdrop", "Beach_Islands", "Tree_Palm", "Bush_Hibiscus", "Beach_Umbrella", "Sand_Castle",
              "Beach_Hut", "Boat", "Lighthouse", "Beach_Ball", "Picnic_Mat", "Shell_A", "Starfish", "Rock_Beach", "Beach_Stage"):
        check(n in by, f"うみべ: {n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"うみべ: {n}.fbx がない")
    common_checks(obs, {"Beach_Ground", "Beach_Sea", "Beach_Backdrop", "Beach_Islands", "Lighthouse"}, {"Rock_Beach", "Bush_Hibiscus"})
    # 配置ファイルの キットは すべて ある（うみべのキット か 牧場のキット）
    for n in layout_kits(layout):
        check(n in by or os.path.exists(os.path.join(MODELS, n + ".fbx")), f"うみべ: 配置の {n} の形がない")
    # 地面：遊ぶ所は平ら、海は北（浜より向こうは 水面より ひくい）
    ground = by["Beach_Ground"]
    inside, sea = [], []
    for v in ground.data.vertices:
        x, z = unity_xz(v.co)
        if math.hypot(x, z) < layout["playRadius"] and z < beach.shore_z(layout, x) - 2.0:
            inside.append(v.co.z)
        if z > beach.shore_z(layout, x) + 6.0 and abs(x) < 40:
            sea.append(v.co.z)
    check(inside and max(abs(h) for h in inside) < 0.06, "うみべ: 遊ぶ所は平ら")
    check(sea and max(sea) < -0.3, "うみべ: 浜の向こうは 海の底")
    up = sum(1 for p in ground.data.polygons if p.normal.z > 0)
    check(up > len(ground.data.polygons) * 0.95, "うみべ: 地面の面が上を向いていない")
    # 海の水面：浜より 北に ひろがる。アルファは深さ
    lo, hi = bounds(by["Beach_Sea"])
    check(-lo.y > layout["shore"] + 20, "うみべ: 海が 北に ひろがっていない")
    wcol = by["Beach_Sea"].data.color_attributes["Col"]
    wa = [wcol.data[i].color[3] for i in range(len(wcol.data))]
    check(max(wa) > 0.9 and min(wa) < 0.2, "うみべ: 海の深さ")
    # 正面（Unity の +z = 書き出した Blender の -Y）
    lo, hi = bounds(by["Beach_Hut"])
    check(-lo.y > hi.y - 0.05, "うみべ: 海の家の正面が Unity の +z を向いていない")


def test_forest():
    layout = forest.load_layout()
    out = tempfile.mkdtemp()
    obs = mc.run(forest.makers(layout), "forest_kit_test.blend", out, os.path.join(out, "forest_kit_test.blend"))
    by = {o.name: o for o in obs}
    for n in ("Forest_Ground", "Forest_Stream", "Forest_Backdrop", "Tree_Oak", "Tree_Birch", "Mushroom_Red", "Mushroom_Small", "Bush_Berry",
              "Forest_Flowers", "Fern", "Tree_Stump", "Log_Fallen", "Forest_Cabin", "Forest_Bridge", "Forest_Stage"):
        check(n in by, f"もり: {n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"もり: {n}.fbx がない")
    common_checks(obs, {"Forest_Ground", "Forest_Stream", "Forest_Backdrop", "Forest_Bridge"}, {"Bush_Berry", "Tree_Stump", "Tree_Oak"})
    for n in layout_kits(layout):
        check(n in by or os.path.exists(os.path.join(MODELS, n + ".fbx")), f"もり: 配置の {n} の形がない")
    # 地面：遊ぶ所は平ら、小川の みぞ は ひくい、外は丘
    ground = by["Forest_Ground"]
    inside, bed, outside = [], [], []
    for v in ground.data.vertices:
        x, z = unity_xz(v.co)
        r = math.hypot(x, z)
        d = abs(z - forest.stream_z(layout, x))
        if r < layout["playRadius"] and d > 3.0:
            inside.append(v.co.z)
        if d < 0.4 and abs(x) < 30:
            bed.append(v.co.z)
        if r > layout["flatRadius"] + 20 and d > 6:
            outside.append(v.co.z)
    check(inside and max(abs(h) for h in inside) < 0.02, "もり: 遊ぶ所は平ら")
    check(bed and max(bed) < -0.3, "もり: 小川の みぞ")
    check(outside and max(outside) > 3.0, "もり: 外は丘")
    up = sum(1 for p in ground.data.polygons if p.normal.z > 0)
    check(up > len(ground.data.polygons) * 0.95, "もり: 地面の面が上を向いていない")
    # 小川の水面は みぞの中（地面の 0 より下、底より上）
    lo, hi = bounds(by["Forest_Stream"])
    check(-0.5 < lo.z and hi.z < 0.0, "もり: 小川の水面の高さ")
    # 橋は 小川を わたる（Unity の z 方向に 長い）
    lo, hi = bounds(by["Forest_Bridge"])
    check(hi.y - lo.y > 4.0 and hi.x - lo.x < 2.5, "もり: 橋が 小川を わたる向きでない")
    # 正面
    lo, hi = bounds(by["Forest_Cabin"])
    check(-lo.y > hi.y - 0.05, "もり: 小屋の正面が Unity の +z を向いていない")
    # 木の葉は ゆれる、幹は ゆれない
    col = by["Tree_Oak"].data.color_attributes["Col"]
    alphas = [col.data[i].color[3] for i in range(len(col.data))]
    check(max(alphas) > 0.5 and min(alphas) < 0.05, "もり: 木の葉だけ ゆれる重み")


def alphas(ob):
    col = ob.data.color_attributes["Col"]
    return [col.data[i].color[3] for i in range(len(col.data))]


def flat_and_hills(name, ground, layout, tol=0.02):
    inside, outside = [], []
    for v in ground.data.vertices:
        x, z = unity_xz(v.co)
        r = math.hypot(x, z)
        if r < layout["playRadius"]:
            inside.append(v.co.z)
        if r > layout["flatRadius"] + 20:
            outside.append(v.co.z)
    check(inside and max(abs(h) for h in inside) < tol, f"{name}: 遊ぶ所は平ら")
    check(outside and max(outside) > 3.0, f"{name}: 外は丘")
    up = sum(1 for p in ground.data.polygons if p.normal.z > 0)
    check(up > len(ground.data.polygons) * 0.95, f"{name}: 地面の面が上を向いていない")
    return outside


def test_snow():
    layout = snow.load_layout()
    out = tempfile.mkdtemp()
    obs = mc.run(snow.makers(layout), "snow_kit_test.blend", out, os.path.join(out, "snow_kit_test.blend"))
    by = {o.name: o for o in obs}
    for n in ("Snow_Ground", "Snow_Backdrop", "Tree_Snowy", "Bush_Camellia", "Grass_Snow", "Snow_Mound", "Snow_Rock", "Snowman", "Igloo",
              "Sled", "Snowball_Pile", "Ice_Pond", "Mikan_Box", "Snow_Lamp", "Spring_Rim", "Spring_Water", "Snow_Stage"):
        check(n in by, f"ゆきやま: {n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"ゆきやま: {n}.fbx がない")
    # かまくらの 入り口の トンネルは 半分 地面の下
    common_checks(obs, {"Snow_Ground", "Snow_Backdrop", "Igloo"}, {"Snow_Mound", "Snow_Rock", "Spring_Rim"})
    for n in layout_kits(layout):
        check(n in by or os.path.exists(os.path.join(MODELS, n + ".fbx")), f"ゆきやま: 配置の {n} の形がない")
    flat_and_hills("ゆきやま", by["Snow_Ground"], layout)
    # 正面（Unity の +z = 書き出した Blender の -Y）：かまくらの 入り口・ゆきだるまの 鼻
    lo, hi = bounds(by["Igloo"])
    check(-lo.y > hi.y + 0.2, "ゆきやま: かまくらの 入り口が Unity の +z を向いていない")
    me = by["Snowman"].data
    col = me.color_attributes["Col"]
    nose = []
    for li, loop in enumerate(me.loops):
        c = col.data[li].color
        if c[0] > 0.8 and 0.15 < c[1] < 0.4 and c[2] < 0.1:
            nose.append(unity_xz(me.vertices[loop.vertex_index].co)[1])
    check(nose and min(nose) > 0.2, "ゆきやま: ゆきだるまの 鼻が 正面（Unity の +z）に ない")
    # 街灯は ランプだけ 光る。つばきは 葉が ゆれる。お湯は 深さ
    a = alphas(by["Snow_Lamp"])
    check(max(a) > 0.9 and min(a) < 0.05, "ゆきやま: 街灯の ランプだけ 光る")
    a = alphas(by["Bush_Camellia"])
    check(max(a) > 0.3, "ゆきやま: つばきの 葉が ゆれる重み")
    a = alphas(by["Spring_Water"])
    check(max(a) > 0.9 and min(a) < 0.2, "ゆきやま: お湯の 深さ")
    lo, hi = bounds(by["Spring_Water"])
    check(abs((hi.x - lo.x) / 2 - (layout["pond"]["r"] + 0.15)) < 0.3, "ゆきやま: お湯の 大きさが 配置と ちがう")


def test_space():
    layout = space.load_layout()
    out = tempfile.mkdtemp()
    obs = mc.run(space.makers(layout), "space_kit_test.blend", out, os.path.join(out, "space_kit_test.blend"))
    by = {o.name: o for o in obs}
    glow_kits = ("Rocket", "Saucer", "Space_Dish", "Space_Lamp", "Space_Pad", "Tree_Star", "Space_Crystal", "Space_Flowers", "Space_Sprout",
                 "Star_Rim", "Space_Stage")
    for n in ("Space_Ground", "Space_Backdrop", "Space_Planets", "Space_Rock", "Space_Pebbles", "Star_Water") + glow_kits:
        check(n in by, f"うちゅう: {n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"うちゅう: {n}.fbx がない")
    common_checks([o for o in obs if o.name != "Space_Planets"], {"Space_Ground", "Space_Backdrop"},
                  {"Space_Rock", "Space_Crystal", "Star_Rim", "Space_Pebbles"})
    for n in layout_kits(layout):
        check(n in by or os.path.exists(os.path.join(MODELS, n + ".fbx")), f"うちゅう: 配置の {n} の形がない")
    outside = flat_and_hills("うちゅう", by["Space_Ground"], layout)
    check(outside and min(outside) < -0.5, "うちゅう: 外に クレーターの くぼみ")
    # 惑星は 空の 高い所
    lo, hi = bounds(by["Space_Planets"])
    check(lo.z > 20.0, f"うちゅう: 惑星が ひくい ({lo.z:.1f})")
    # 光る物は、光る所（アルファ 1 近く）と 光らない所（アルファ 0）が ある
    for n in glow_kits:
        a = alphas(by[n])
        check(max(a) > 0.8 and min(a) < 0.05, f"うちゅう: {n} の 光る重み ({min(a):.2f}〜{max(a):.2f})")
    # ロケットの 窓（光る所）は 正面（Unity の +z）
    me = by["Rocket"].data
    col = me.color_attributes["Col"]
    zs = []
    for poly in me.polygons:
        for li in poly.loop_indices:
            if col.data[li].color[3] > 0.9:
                v = me.vertices[me.loops[li].vertex_index].co
                if v.z > 1.5:
                    zs.append(unity_xz(v)[1])
    check(zs and sum(zs) / len(zs) > 0.5, "うちゅう: ロケットの 窓が 正面に ない")
    a = alphas(by["Star_Water"])
    check(max(a) > 0.9 and min(a) < 0.2, "うちゅう: 星の いずみの 深さ")


def test_layout_files():
    for name in ("beach", "forest", "snow", "space"):
        path = os.path.join(mc.repo_root(), "unity", "Assets", "Resources", "Fields", name + ".json")
        with open(path, encoding="utf-8") as f:
            lay = json.load(f)
        check(lay["id"] == name, f"{name}.json の id")
        check(lay["fenceKit"] == "", f"{name}: さくは 使わない")
        check(lay["bgm"].startswith("bgm_"), f"{name}: BGM")


try:
    test_layout_files()
    test_beach()
    test_forest()
    test_snow()
    test_space()
except Exception:
    traceback.print_exc()
    FAILS.append("例外")
print(f"field kit tests: {'FAILED ' + str(len(FAILS)) if FAILS else 'OK'}")
sys.exit(1 if FAILS else 0)
