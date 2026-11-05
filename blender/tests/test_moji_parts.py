"""
もじっこ の かざり・きもちの しるし のテスト（Blender の中で動かす）
  blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_moji_parts.py
もじっこ には 顔や手足を つけない（部品は おうかん と、きもちの しるし だけ）。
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
EXPECTED = ("Moji_Crown", "Moji_Star", "Moji_Heart", "Moji_Note", "Moji_Drop", "Moji_Zz")


def check(cond, msg):
    if not cond:
        FAILS.append(msg)
        print("FAIL:", msg)


def main():
    out = tempfile.mkdtemp()
    obs = mc.run(parts.MAKERS, "moji_parts_test.blend", out, os.path.join(out, "moji_parts_test.blend"))
    by = {o.name: o for o in obs}
    check(set(by) == set(EXPECTED), f"部品は {EXPECTED} だけ（顔・手足はない）: {sorted(by)}")
    for n in EXPECTED:
        check(os.path.exists(os.path.join(out, n + ".fbx")), f"{n}.fbx がない")
    for ob in obs:
        check("Col" in ob.data.color_attributes, f"{ob.name} に頂点カラーがない")
        check(all(not math.isnan(v.co.x) for v in ob.data.vertices), f"{ob.name} に NaN")
        # 1 m の もじっこ の上に うかぶ大きさ
        size = max(ob.dimensions)
        check(0.08 < size < 0.4, f"{ob.name} の大きさ {size:.2f}")
    # しるし は うすい板（正面＝書き出した Blender の -Y から見る）
    for n in ("Moji_Star", "Moji_Heart", "Moji_Zz"):
        d = by[n].dimensions
        check(d.y < min(d.x, d.z), f"{n} は正面を向いた うすい形")
    # Zz の大きい Z は、見る人の左下（Unity の +x = 書き出した Blender の -X）にある
    zz = by["Moji_Zz"]
    xs = [v.co.x for v in zz.data.vertices]
    zs = [v.co.z for v in zz.data.vertices]
    low = [x for x, z in zip(xs, zs) if z < (min(zs) + max(zs)) / 2]
    high = [x for x, z in zip(xs, zs) if z >= (min(zs) + max(zs)) / 2]
    check(sum(low) / len(low) < sum(high) / len(high), "Zz が かがみうつし になっていない")


try:
    main()
except Exception:
    traceback.print_exc()
    FAILS.append("例外")
print(f"moji parts tests: {'FAILED ' + str(len(FAILS)) if FAILS else 'OK'}")
sys.exit(1 if FAILS else 0)
