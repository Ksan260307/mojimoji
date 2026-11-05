"""
アプリのアイコン（読みこみ画面・ホーム画面に追加・ファビコン）を作る。

  python tools/make_icons.py

みどりの まきばの上に、目と ほっぺのついた「も」の もじっこ。
フォントは tools/make_fonts.py が作った MojiSans-Black.ttf（なければ Noto Sans JP）を使う。
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, ".."))
OUT = os.path.join(ROOT, "unity", "Assets", "WebGLTemplates", "Mojimoji")
FONT_CANDIDATES = [
    os.path.join(ROOT, "unity", "Assets", "Fonts", "MojiSans-Black.ttf"),
    r"C:\Windows\Fonts\NotoSansJP-VF.ttf",
    "/usr/share/fonts/truetype/noto/NotoSansJP-VF.ttf",
]


def find_font():
    for p in FONT_CANDIDATES:
        if os.path.exists(p):
            return p
    return None


def rounded_mask(size, radius):
    m = Image.new("L", (size, size), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    return m


def make_icon(size=512, font_path=None):
    s = size / 512.0
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    bg = Image.new("RGBA", (size, size), (143, 211, 255, 255))
    d = ImageDraw.Draw(bg)
    # 空と まきば
    for y in range(size):
        t = y / size
        if t < 0.66:
            c = (int(143 + (216 - 143) * t / 0.66), int(211 + (241 - 211) * t / 0.66), 255, 255)
        else:
            k = (t - 0.66) / 0.34
            c = (int(154 - 30 * k), int(214 - 22 * k), int(94 - 18 * k), 255)
        d.line([(0, y), (size, y)], fill=c)
    # 雲
    for cx, cy, r in ((110, 120, 36), (150, 110, 46), (195, 122, 34), (380, 80, 28), (412, 72, 36), (445, 84, 26)):
        d.ellipse(((cx - r) * s, (cy - r) * s, (cx + r) * s, (cy + r) * s), fill=(255, 255, 255, 235))
    # もじっこ（「も」）
    letter = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ld = ImageDraw.Draw(letter)
    if font_path:
        font = ImageFont.truetype(font_path, int(330 * s))
        box = ld.textbbox((0, 0), "も", font=font)
        w, h = box[2] - box[0], box[3] - box[1]
        x = (size - w) / 2 - box[0]
        y = 300 * s - h / 2 - box[1]
        # かげ と ふち
        shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        ImageDraw.Draw(shadow).text((x + 8 * s, y + 14 * s), "も", font=font, fill=(40, 90, 40, 110))
        letter.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(6 * s)))
        ld.text((x, y), "も", font=font, fill=(255, 92, 120, 255), stroke_width=int(10 * s), stroke_fill=(150, 40, 70, 255))
    # 目・ほっぺ
    for ex in (215, 300):
        ld.ellipse(((ex - 26) * s, 238 * s, (ex + 26) * s, 300 * s), fill=(255, 255, 255, 255), outline=(60, 40, 60, 255), width=int(4 * s))
        ld.ellipse(((ex - 13) * s, 256 * s, (ex + 13) * s, 290 * s), fill=(43, 34, 51, 255))
        ld.ellipse(((ex - 5) * s, 258 * s, (ex + 5) * s, 270 * s), fill=(255, 255, 255, 255))
    for cx in (180, 336):
        ld.ellipse(((cx - 20) * s, 310 * s, (cx + 20) * s, 330 * s), fill=(255, 160, 185, 200))
    ld.arc((232 * s, 300 * s, 284 * s, 344 * s), 20, 160, fill=(90, 42, 50, 255), width=int(7 * s))
    # 足
    for fx in (205, 310):
        ld.ellipse(((fx - 34) * s, 438 * s, (fx + 34) * s, 470 * s), fill=(255, 138, 61, 255), outline=(170, 80, 30, 255), width=int(4 * s))
    bg.alpha_composite(letter)
    img.paste(bg, (0, 0), rounded_mask(size, int(110 * s)))
    return img


def main():
    os.makedirs(OUT, exist_ok=True)
    font = find_font()
    if font is None:
        print("フォントが見つからないので、文字なしで作ります", file=sys.stderr)
    icon = make_icon(512, font)
    icon.save(os.path.join(OUT, "icon.png"))
    icon.resize((64, 64), Image.LANCZOS).save(os.path.join(OUT, "favicon.png"))
    print("wrote", os.path.join(OUT, "icon.png"), os.path.join(OUT, "favicon.png"))


if __name__ == "__main__":
    main()
