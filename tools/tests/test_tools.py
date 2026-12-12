"""tools/ の単体テスト（CI の tools-test でも実行する。フォントがない環境では、フォントを使うテストだけ とばす）"""
import json
import math
import os
import shutil
import sys
import tempfile
import unittest
import wave

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.abspath(os.path.join(HERE, ".."))
ROOT = os.path.abspath(os.path.join(TOOLS, ".."))
sys.path.insert(0, TOOLS)

import check_build  # noqa: E402
import make_audio  # noqa: E402
import make_fonts  # noqa: E402
import make_glyphs  # noqa: E402
import moji_catalog  # noqa: E402

FONT = next((p for p in make_glyphs.FONT_CANDIDATES if os.path.exists(p)), None)


class CatalogTests(unittest.TestCase):
    def setUp(self):
        self.entries = moji_catalog.load()

    def test_counts(self):
        by = {}
        for e in self.entries:
            by[e.category] = by.get(e.category, 0) + 1
        self.assertEqual(by["hiragana"], 73)
        self.assertEqual(by["katakana"], 72)
        self.assertEqual(by["upper"], 26)
        self.assertEqual(by["lower"], 26)
        self.assertEqual(by["number"], 10)
        self.assertEqual(by["kanji1"], 80)
        self.assertEqual(by["kanji2"], 160)

    def test_unique_and_readings(self):
        chars = [e.char for e in self.entries]
        self.assertEqual(len(chars), len(set(chars)))
        for e in self.entries:
            self.assertTrue(e.reading)
            # よみは ひらがな・カタカナ・ー だけ
            for c in e.reading:
                self.assertTrue(0x3040 <= ord(c) <= 0x30FF, f"{e.char} のよみ {e.reading}")

    def test_parse_rejects_bad_rows(self):
        with self.assertRaises(ValueError):
            moji_catalog.parse("あ\thiragana\tあ\n")
        with self.assertRaises(ValueError):
            moji_catalog.parse("あ\temoji\tあ\tx\n")
        with self.assertRaises(ValueError):
            moji_catalog.parse("ああ\thiragana\tあ\tx\n")


class GlyphTests(unittest.TestCase):
    def test_flatten_quad_ends_at_target(self):
        pts = make_glyphs.flatten_quad((0, 0), (50, 100), (100, 0))
        self.assertEqual(pts[-1], (100, 0))
        self.assertGreater(len(pts), 3)
        # 曲線のまん中は、制御点の半分の高さ
        mid = min(pts, key=lambda p: abs(p[0] - 50))
        self.assertAlmostEqual(mid[1], 50, delta=6)

    def test_flatten_cubic(self):
        pts = make_glyphs.flatten_cubic((0, 0), (0, 100), (100, 100), (100, 0))
        self.assertEqual(pts[-1], (100, 0))
        self.assertTrue(all(0 <= p[1] <= 76 for p in pts))

    def test_simplify_keeps_corners(self):
        sq = [(0, 0)] + [(i, 0) for i in range(1, 10)] + [(10, 0), (10, 10), (0, 10)]
        out = make_glyphs.simplify(sq, 0.5)
        self.assertLessEqual(len(out), 5)
        self.assertIn((10, 10), out)

    def test_encode_decode_roundtrip(self):
        data = make_glyphs.encode([(ord("あ"), [[(0.1, 0.2), (0.5, 0.9), (0.9, 0.1)]])])
        back = make_glyphs.decode(data)
        self.assertIn("あ", back)
        self.assertAlmostEqual(back["あ"][0][1][1], 0.9, places=3)

    def test_normalize_puts_cjk_in_cell(self):
        n = make_glyphs.normalize([[(0, 880), (1000, -120)]], 1000, 1000, False)
        self.assertEqual(n[0][0], (0.0, 0.0))
        self.assertEqual(n[0][1], (1.0, 1.0))

    def test_center_mark(self):
        out = make_glyphs.center_mark([[(0.0, 0.0), (0.2, 0.1)]], 0.5)
        us = [p[0] for p in out[0]]
        self.assertAlmostEqual((min(us) + max(us)) / 2, 0.5)
        self.assertAlmostEqual(max(us) - min(us), 0.5)

    def test_shipped_glyphs_cover_the_catalog(self):
        with open(make_glyphs.OUT, "rb") as f:
            glyphs = make_glyphs.decode(f.read())
        for e in moji_catalog.load():
            self.assertIn(e.char, glyphs, e.char)
            pts = [p for c in glyphs[e.char] for p in c]
            self.assertGreater(len(pts), 3, e.char)
            for u, v in pts:
                self.assertTrue(-0.05 <= u <= 1.05 and -0.05 <= v <= 1.05, f"{e.char} ({u}, {v})")

    @unittest.skipIf(FONT is None, "Noto Sans JP がない")
    def test_generate_from_font(self):
        font = make_glyphs.load_font(FONT, 500)
        contours, adv = make_glyphs.glyph_contours(font, "口")
        self.assertGreaterEqual(len(contours), 2, "口 は外と内の輪郭")
        self.assertGreater(adv, 900)


class FontTests(unittest.TestCase):
    def test_collect_text_has_catalog_and_ui(self):
        text = make_fonts.collect_text()
        for c in "あア山曜ABCabc0123もじっこ":
            self.assertIn(c, text)
        self.assertIn("林", text, "がったいの文字（Combos.cs）もふくむ")


class AudioTests(unittest.TestCase):
    def test_dance_loop_is_whole_beats(self):
        x = make_audio.dance_bgm()
        beats = len(x) / make_audio.SR * make_audio.DANCE_BPM / 60.0
        self.assertAlmostEqual(beats, make_audio.DANCE_BARS * 4, delta=0.01)

    def test_field_loops_are_whole_bars(self):
        for fn, bpm, per_bar in ((make_audio.beach_bgm, make_audio.BEACH_BPM, 4), (make_audio.forest_bgm, make_audio.FOREST_BPM, 3),
                                 (make_audio.snow_bgm, make_audio.SNOW_BPM, 4), (make_audio.space_bgm, make_audio.SPACE_BPM, 4)):
            x = fn()
            beats = len(x) / make_audio.SR * bpm / 60.0
            self.assertAlmostEqual(beats / per_bar, round(beats / per_bar), delta=0.01, msg=fn.__name__)
            self.assertLessEqual(float(abs(x).max()), 1.0)
            self.assertGreater(float(abs(x).max()), 0.3)

    def test_every_field_has_its_bgm(self):
        for name in FIELDS:
            with open(os.path.join(ROOT, "unity", "Assets", "Resources", "Fields", name + ".json"), encoding="utf-8") as f:
                lay = json.load(f)
            self.assertIn(lay["bgm"], make_audio.BGM, name)

    def test_sounds_do_not_clip(self):
        for name, fn in make_audio.SE.items():
            x = fn()
            self.assertGreater(len(x), 100, name)
            self.assertLessEqual(float(abs(x).max()), 1.0, name)
            self.assertGreater(float(abs(x).max()), 0.05, name)

    def test_loop_wraps_tail_to_head(self):
        import numpy as np
        buf = np.zeros(1000)
        make_audio.mix_into(buf, np.ones(300), (900) / make_audio.SR)
        self.assertEqual(buf[950], 1.0)
        self.assertEqual(buf[100], 1.0, "はみ出た分は頭にたたみこむ")
        self.assertEqual(buf[300], 0.0)

    def test_write_wav(self):
        d = tempfile.mkdtemp()
        try:
            p = os.path.join(d, "t.wav")
            make_audio.write_wav(p, make_audio.se_tap())
            with wave.open(p) as w:
                self.assertEqual(w.getframerate(), make_audio.SR)
                self.assertEqual(w.getnchannels(), 1)
                self.assertEqual(w.getsampwidth(), 2)
        finally:
            shutil.rmtree(d)


FIELDS = ("ranch", "beach", "forest", "snow", "space")


def load_field(name):
    with open(os.path.join(ROOT, "unity", "Assets", "Resources", "Fields", name + ".json"), encoding="utf-8") as f:
        return json.load(f)


def water_z(layout, x):
    """海（なみうちぎわ）・小川（まん中）の z。Unity の FieldLayoutData.ShoreZ / StreamZ と同じ"""
    if layout.get("shore", 0) > 0:
        return layout["shore"] + 2.0 * math.sin(x * 0.15)
    if layout.get("stream", 0) > 0:
        return layout["stream"] + 2.0 * math.sin(x * 0.12)
    return None


class LayoutTests(unittest.TestCase):
    def setUp(self):
        self.layouts = {n: load_field(n) for n in FIELDS}
        self.models = os.path.join(ROOT, "unity", "Assets", "Art", "Models")

    def test_every_kit_has_a_model(self):
        for name, lay in self.layouts.items():
            kits = {p["kit"] for p in lay["props"]} | {s["kit"] for s in lay["scatter"]} | {k["name"] for k in lay["kits"]}
            kits |= {"Cloud_A", "Cloud_B", "Apple"}
            for key in ("fenceKit", "gateKit"):
                kits |= {lay[key]} if lay.get(key, "x") else set()
            if name == "ranch":
                kits |= {"Fence_Section", "Fence_Gate", "Windmill_Blades"}
            for k in kits:
                self.assertTrue(os.path.exists(os.path.join(self.models, k + ".fbx")), f"{name}: {k}")

    def test_points_of_interest_are_inside_the_fence(self):
        for name, lay in self.layouts.items():
            R = lay["playRadius"]
            for p in lay["pois"]:
                d = math.hypot(p["x"], p["z"])
                if p["type"] == "drink" and water_z(lay, p["x"]) is not None:
                    # 海・小川の 水のみ場は 水べ。輪の 手前は 遊ぶ所の中
                    self.assertLess(d - p["r"], R, f"{name}: {p}")
                    self.assertLess(abs(p["z"] - water_z(lay, p["x"])), 2.0, f"{name}: 水のみ場が 水べに ない")
                else:
                    self.assertLess(d, R, f"{name}: {p}")
            types = {p["type"] for p in lay["pois"]}
            for t in ("eat", "drink", "nap", "flowers", "play", "dance"):
                self.assertIn(t, types, name)

    def test_play_area_stays_out_of_the_water(self):
        for name, lay in self.layouts.items():
            if water_z(lay, 0.0) is None:
                continue
            R = lay["playRadius"]
            for i in range(73):
                a = 2 * math.pi * i / 72
                x, z = math.sin(a) * R, math.cos(a) * R
                self.assertLess(z, water_z(lay, x) - 1.0, f"{name}: 遊ぶ所の ふち ({x:.1f}, {z:.1f}) が 水に はいる")

    def test_props_inside_do_not_overlap(self):
        for name, lay in self.layouts.items():
            obst = {k["name"]: k["obstacle"] for k in lay["kits"]}
            props = [p for p in lay["props"] if p["kit"] in obst and p["kit"] != "Pond_Rim"]
            for i, a in enumerate(props):
                for b in props[i + 1:]:
                    d = math.hypot(a["x"] - b["x"], a["z"] - b["z"])
                    ra = obst[a["kit"]] * a.get("s", 1)
                    rb = obst[b["kit"]] * b.get("s", 1)
                    self.assertGreater(d, (ra + rb) * 0.6, f"{name}: {a['kit']} と {b['kit']} が かさなる")

    def test_paths_are_flat_pairs(self):
        for name, lay in self.layouts.items():
            for p in lay["paths"]:
                self.assertEqual(len(p["pts"]) % 2, 0, name)
                self.assertGreaterEqual(len(p["pts"]), 4, name)

    def test_environment_colors(self):
        for name, lay in self.layouts.items():
            env = lay["env"]
            for k in ("skyTop", "skyHorizon", "skyBottom", "fog", "sun", "ambientSky", "ambientEquator", "ambientGround"):
                self.assertRegex(env[k], r"^#[0-9a-fA-F]{6}$", f"{name}: {k}")
            self.assertLess(env["fogStart"], env["fogEnd"], name)
            self.assertIn(env.get("particles", ""), ("", "snow", "motes"), name)
            self.assertGreaterEqual(env.get("particleRate", 0), 0, name)
            self.assertLessEqual(env.get("particleRate", 0), 300, f"{name}: ふる物が おおすぎる（おもくなる）")
            self.assertTrue(0 <= env.get("stars", 0) <= 1, name)

    def test_pond_drinks_ring_the_pond(self):
        """池・温泉・星の いずみ の 水のみ場は、水の ふちを かこむ 輪"""
        for name, lay in self.layouts.items():
            pond = lay.get("pond")
            if not pond or pond.get("r", 0) <= 0 or water_z(lay, 0.0) is not None:
                continue
            drinks = [p for p in lay["pois"] if p["type"] == "drink"]
            self.assertTrue(any(math.hypot(p["x"] - pond["x"], p["z"] - pond["z"]) < 0.5 and pond["r"] < p["r"] < pond["r"] + 1.6 for p in drinks),
                            f"{name}: 池の まわりに 水のみ場が ない")

    def test_fields_are_big_enough_for_many_creatures(self):
        """200 ぴき でも ゆったり（遊ぶ所の 広さ と、ダンスの 輪が おさまる）"""
        for name, lay in self.layouts.items():
            R = lay["playRadius"]
            self.assertGreaterEqual(R, 20.0, name)
            self.assertGreaterEqual(math.pi * R * R / 200, 6.0, f"{name}: 1 ぴき あたりの 広さが せまい")
            st = lay["stage"]
            # ダンスの 輪（CreatureDirector.DanceParty：さいしょ 8、つぎから 4 ずつ ふえる、輪の はば 1.4）
            left, ring, inner = 200, 0, st["r"] + 0.6
            while left > 0:
                left -= 8 + ring * 4
                ring += 1
            self.assertLess(inner + (ring - 1) * 1.4, R, f"{name}: ダンスの 輪が 遊ぶ所から はみ出る")


class CheckBuildTests(unittest.TestCase):
    def make_site(self, d, jslib=True, autosync=True):
        os.makedirs(os.path.join(d, "Build"))
        for n in ("x.loader.js", "x.data.gz", "x.wasm.gz"):
            open(os.path.join(d, "Build", n), "wb").write(b"0")
        import gzip
        code = "function MojiMicStart(){} function MojiSpeak(){} function MojiSyncFs(){}" if jslib else "nothing"
        open(os.path.join(d, "Build", "x.framework.js.gz"), "wb").write(gzip.compress(code.encode()))
        html = 'const loaderUrl = buildUrl + "/x.loader.js";\n' + ("autoSyncPersistentDataPath: true," if autosync else "")
        open(os.path.join(d, "index.html"), "w", encoding="utf-8").write(html)

    def test_ok(self):
        d = tempfile.mkdtemp()
        try:
            self.make_site(os.path.join(d, "site"))
            total, loader = check_build.check(os.path.join(d, "site"))
            self.assertEqual(loader, "x.loader.js")
        finally:
            shutil.rmtree(d)

    def test_missing_jslib_fails(self):
        d = tempfile.mkdtemp()
        try:
            self.make_site(os.path.join(d, "site"), jslib=False)
            with self.assertRaises(SystemExit):
                check_build.check(os.path.join(d, "site"))
        finally:
            shutil.rmtree(d)

    def test_missing_autosync_fails(self):
        d = tempfile.mkdtemp()
        try:
            self.make_site(os.path.join(d, "site"), autosync=False)
            with self.assertRaises(SystemExit):
                check_build.check(os.path.join(d, "site"))
        finally:
            shutil.rmtree(d)


class IconTests(unittest.TestCase):
    def test_icon_has_round_corners(self):
        import make_icons
        img = make_icons.make_icon(128, make_icons.find_font())
        self.assertEqual(img.size, (128, 128))
        self.assertEqual(img.getpixel((0, 0))[3], 0, "かどは とうめい")
        self.assertEqual(img.getpixel((64, 64))[3], 255)


if __name__ == "__main__":
    unittest.main()
