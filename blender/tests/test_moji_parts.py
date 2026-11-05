"""
もじっこ の部品のテスト（Blender の中で動かす）
  blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_moji_parts.py
"""
import math
import os
import sys
import tempfile
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "scripts"))

import bpy  # noqa: E402,F401

import build_moji_parts as parts  # noqa: E402
import moji_common as mc  # noqa: E402

FAILS = []


def check(cond, msg):
    if not cond:
        FAILS.append(msg)
        print("FAIL:", msg)


def main():
    out = tempfile.mkdtemp()
    obs = mc.run(parts.MAKERS, "moji_parts_test.blend", out, os.path.join(out, "moji_parts_test.blend"))
    by = {o.name: o for o in obs}
    for n in ("Moji_Eye", "Moji_Mouth_Smile", "Moji_Mouth_Open", "Moji_Cheek", "Moji_Hand", "Moji_Foot", "Moji_Crown", "Moji_Star"):
        check(n in by, f"{n} がない")
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"{n}.fbx がない")
    # 大きさ：1 m の もじっこ に あう
    eye = by["Moji_Eye"]
    w = eye.dimensions.x
    check(0.1 < w < 0.2, f"目のはば {w:.3f}")
    foot = by["Moji_Foot"]
    zs = [v.co.z for v in foot.data.vertices]
    check(abs(min(zs)) < 0.005, "くつ底は地面（原点）")
    # 目の黒目は、正面（Unity の +z = 書き出した Blender の -Y）がわ
    col = eye.data.color_attributes["Col"]
    dark = set()
    for li, loop in enumerate(eye.data.loops):
        c = col.data[li].color
        if c[0] < 0.1 and c[1] < 0.1:
            dark.add(loop.vertex_index)
    ys = [eye.data.vertices[i].co.y for i in dark]
    check(len(ys) > 0 and sum(ys) / len(ys) < -0.01, "黒目が正面を向いていない")
    # くつの つま先も正面
    ys = [v.co.y for v in foot.data.vertices]
    check(abs(min(ys)) > abs(max(ys)) - 0.01, "くつが前を向いていない")
    for ob in obs:
        check(all(not math.isnan(v.co.x) for v in ob.data.vertices), f"{ob.name} に NaN")


try:
    main()
except Exception:
    traceback.print_exc()
    FAILS.append("例外")
print(f"moji parts tests: {'FAILED ' + str(len(FAILS)) if FAILS else 'OK'}")
sys.exit(1 if FAILS else 0)
