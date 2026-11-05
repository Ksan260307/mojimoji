"""
日本語 UI フォントを用意する。
Noto Sans JP（SIL Open Font License 1.1）の可変フォントから太字(700)と極太(900)を取り出し、
アプリで使う文字だけにサブセット化して unity/Assets/Fonts に置く。

  python tools/make_fonts.py [path/to/NotoSansJP-VF.ttf]

使う文字は、文字カタログ（catalog.txt）と、.cs / .uss / .uxml / .html から集める。
アプリのテキストや文字を増やしたら、もう一度実行してください。
"""
import glob
import io
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moji_catalog  # noqa: E402

ROOT = moji_catalog.ROOT
OUT = os.path.join(ROOT, "unity", "Assets", "Fonts")
FONT_CANDIDATES = [
    r"C:\Windows\Fonts\NotoSansJP-VF.ttf",
    os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\Windows\Fonts\NotoSansJP-VF.ttf"),
    "/usr/share/fonts/truetype/noto/NotoSansJP-VF.ttf",
]
EXTRA = "◆◇○●■□▲△▼▽★☆♪♫♥♡→←↑↓・…—–「」『』（）【】〜ー！？、。＋－×÷＝％"


def collect_text(root=ROOT):
    chars = set()
    for i in range(0x20, 0x7F):
        chars.add(chr(i))
    for start, end in ((0x3000, 0x303F), (0x3040, 0x309F), (0x30A0, 0x30FF), (0xFF01, 0xFF5E)):
        for c in range(start, end + 1):
            chars.add(chr(c))
    chars.update(EXTRA)
    for e in moji_catalog.load(os.path.join(root, "unity", "Assets", "Resources", "Moji", "catalog.txt")):
        chars.add(e.char)
        chars.update(e.reading)
        chars.update(e.group)
    for pat in ("**/*.cs", "**/*.uxml", "**/*.uss", "**/*.html", "**/*.json"):
        for path in glob.glob(os.path.join(root, "unity", "Assets", pat), recursive=True):
            with open(path, encoding="utf-8", errors="ignore") as f:
                chars.update(f.read())
    return "".join(sorted(c for c in chars if ord(c) >= 0x20 and not (0xD800 <= ord(c) <= 0xDFFF)))


def make(src, weight, name, text):
    from fontTools import subset
    from fontTools.ttLib import TTFont
    from fontTools.varLib import instancer

    font = TTFont(src)
    inst = instancer.instantiateVariableFont(font, {"wght": weight}, inplace=False)
    buf = io.BytesIO()
    inst.save(buf)
    buf.seek(0)
    opts = subset.Options()
    opts.layout_features = ["*"]
    opts.name_IDs = ["*"]
    opts.name_languages = ["*"]
    opts.notdef_outline = True
    opts.glyph_names = False
    f = subset.load_font(buf, opts)
    s = subset.Subsetter(opts)
    s.populate(text=text)
    s.subset(f)
    out = os.path.join(OUT, name + ".ttf")
    subset.save_font(f, out, opts)
    print("wrote", out, os.path.getsize(out) // 1024, "KB")


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else next((p for p in FONT_CANDIDATES if os.path.exists(p)), None)
    if not src:
        sys.exit("NotoSansJP-VF.ttf が見つかりません。https://fonts.google.com/noto/specimen/Noto+Sans+JP から入手して引数で指定してください。")
    os.makedirs(OUT, exist_ok=True)
    text = collect_text()
    print(len(text), "chars")
    make(src, 700, "MojiSans-Bold", text)
    make(src, 900, "MojiSans-Black", text)
    with open(os.path.join(OUT, "LICENSE-NotoSansJP.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("MojiSans-Bold.ttf / MojiSans-Black.ttf and Resources/Moji/glyphs.bytes are derived from Noto Sans JP.\n"
                "Copyright 2014-2021 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source'.\n"
                "Noto is a trademark of Google LLC.\n\n"
                "This Font Software is licensed under the SIL Open Font License, Version 1.1.\n"
                "https://openfontlicense.org\n")


if __name__ == "__main__":
    main()
