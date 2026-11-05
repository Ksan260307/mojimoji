"""
お手本の形（文字の輪郭）を作る。

Noto Sans JP（SIL Open Font License 1.1）の輪郭を折れ線にして、マス目（0〜1 の正方形、左上が 0,0）に合わせ、
unity/Assets/Resources/Moji/glyphs.bytes に書き出す。Unity はこれを
  - 書くときのお手本（うすい文字）を描く
  - 書いた文字が、お手本にどれだけ近いか（近似率）を計算する
のに使う。

  python tools/make_glyphs.py [path/to/NotoSansJP-VF.ttf] [--weight 500]

ファイルの形（すべてリトルエンディアン）:
  "MOJG" / uint16 版(1) / uint16 文字の数
  文字ごとに: uint32 コードポイント / uint16 輪郭の数 / 輪郭ごとに uint16 点の数 + 点(int16 u, int16 v)×点の数
  u, v は 1/16384 単位（1.0 = マスのはば）
"""
import argparse
import io
import math
import os
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moji_catalog  # noqa: E402

OUT = os.path.join(moji_catalog.ROOT, "unity", "Assets", "Resources", "Moji", "glyphs.bytes")
FONT_CANDIDATES = [
    r"C:\Windows\Fonts\NotoSansJP-VF.ttf",
    os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\Windows\Fonts\NotoSansJP-VF.ttf"),
    "/usr/share/fonts/truetype/noto/NotoSansJP-VF.ttf",
]
MAGIC = b"MOJG"
VERSION = 1
FIXED = 16384.0

# 日本語の文字の「仮想ボディ」（Noto Sans JP / 源ノ角ゴシックは 1000 単位の上 880・下 -120）
CJK_ASCENT = 880.0
# アルファベット・数字：大文字の高さがマスの 0.6 くらいになるように、すこし小さくして、下の線（ベースライン）を 0.78 に置く
LATIN_SCALE = 0.82
LATIN_BASELINE = 0.78
# 単独で書く「てんてん」「まる」は、フォントでは右上に小さくあるので、マスのまん中に大きく置きなおす
CENTERED_MARKS = "゛゜"
MARK_SIZE = 0.46


# ---------------------------------------------------------------------------
# 曲線を折れ線にする
# ---------------------------------------------------------------------------
def _steps(length, seg_len):
    return max(2, min(24, int(math.ceil(length / seg_len))))


def flatten_quad(p0, p1, p2, seg_len=30.0):
    """2 次ベジェを折れ線に（p0 はふくめない）"""
    length = math.dist(p0, p1) + math.dist(p1, p2)
    n = _steps(length, seg_len)
    out = []
    for i in range(1, n + 1):
        t = i / n
        a = (1 - t) * (1 - t)
        b = 2 * (1 - t) * t
        c = t * t
        out.append((a * p0[0] + b * p1[0] + c * p2[0], a * p0[1] + b * p1[1] + c * p2[1]))
    return out


def flatten_cubic(p0, p1, p2, p3, seg_len=30.0):
    """3 次ベジェを折れ線に（p0 はふくめない）"""
    length = math.dist(p0, p1) + math.dist(p1, p2) + math.dist(p2, p3)
    n = _steps(length, seg_len)
    out = []
    for i in range(1, n + 1):
        t = i / n
        mt = 1 - t
        a, b, c, d = mt ** 3, 3 * mt * mt * t, 3 * mt * t * t, t ** 3
        out.append((a * p0[0] + b * p1[0] + c * p2[0] + d * p3[0], a * p0[1] + b * p1[1] + c * p2[1] + d * p3[1]))
    return out


def simplify(points, tol=1.5):
    """ほとんどまっすぐにならぶ点をへらす（Ramer–Douglas–Peucker、閉じた輪郭）"""
    if len(points) < 4:
        return points

    def rdp(pts):
        if len(pts) < 3:
            return pts
        a, b = pts[0], pts[-1]
        ax, ay = a
        dx, dy = b[0] - ax, b[1] - ay
        L = math.hypot(dx, dy)
        best, idx = -1.0, 0
        for i in range(1, len(pts) - 1):
            px, py = pts[i]
            if L < 1e-9:
                d = math.hypot(px - ax, py - ay)
            else:
                d = abs(dy * (px - ax) - dx * (py - ay)) / L
            if d > best:
                best, idx = d, i
        if best <= tol:
            return [a, b]
        left = rdp(pts[: idx + 1])
        right = rdp(pts[idx:])
        return left[:-1] + right

    # いちばん遠い 2 点で 2 つに分けて、それぞれを単純化する
    far = max(range(len(points)), key=lambda i: math.dist(points[0], points[i]))
    a = rdp(points[: far + 1])
    b = rdp(points[far:] + [points[0]])
    out = a[:-1] + b[:-1]
    return out if len(out) >= 3 else points


def signed_area(points):
    s = 0.0
    for i in range(len(points)):
        x0, y0 = points[i]
        x1, y1 = points[(i + 1) % len(points)]
        s += x0 * y1 - x1 * y0
    return s * 0.5


class FlatPen:
    """fontTools のペン（moveTo/lineTo/curveTo/qCurveTo）を受けて、輪郭を折れ線で集める"""

    def __init__(self, seg_len=30.0):
        self.contours = []
        self.cur = None
        self.seg_len = seg_len

    def moveTo(self, p):
        self._flush()
        self.cur = [tuple(p)]

    def lineTo(self, p):
        self.cur.append(tuple(p))

    def curveTo(self, *pts):
        # 3 次（点が 3 つより多いときは、TrueType のように中点をはさむ）
        p0 = self.cur[-1]
        if len(pts) == 3:
            self.cur.extend(flatten_cubic(p0, pts[0], pts[1], pts[2], self.seg_len))
            return
        # まれな形：まとめて 2 次として扱う
        self.qCurveTo(*pts)

    def qCurveTo(self, *pts):
        p0 = self.cur[-1] if self.cur else None
        if pts[-1] is None:
            # すべてオフカーブの閉じた輪郭（めずらしい）
            pts = pts[:-1]
            impl = ((pts[-1][0] + pts[0][0]) / 2, (pts[-1][1] + pts[0][1]) / 2)
            self.cur = [impl]
            p0 = impl
            pts = list(pts) + [impl]
        ctrl = list(pts[:-1])
        end = pts[-1]
        for i, c in enumerate(ctrl):
            if i < len(ctrl) - 1:
                n = ctrl[i + 1]
                mid = ((c[0] + n[0]) / 2, (c[1] + n[1]) / 2)
            else:
                mid = end
            self.cur.extend(flatten_quad(p0, c, mid, self.seg_len))
            p0 = mid

    def closePath(self):
        self._flush()

    def endPath(self):
        self._flush()

    def addComponent(self, glyphName, transformation):
        raise RuntimeError("addComponent はデコンポーズ用のペンで処理してください")

    def _flush(self):
        if self.cur and len(self.cur) >= 3:
            pts = self.cur
            if math.dist(pts[0], pts[-1]) < 1e-6:
                pts = pts[:-1]
            if len(pts) >= 3:
                self.contours.append(pts)
        self.cur = None


def normalize(contours, advance, upm, latin):
    """フォントの座標（y 上向き）を、マス目の座標（0〜1、y 下向き）に"""
    out = []
    for c in contours:
        pts = []
        for x, y in c:
            if latin:
                u = 0.5 + (x - advance * 0.5) * LATIN_SCALE / upm
                v = LATIN_BASELINE - y * LATIN_SCALE / upm
            else:
                u = x / upm + (1.0 - advance / upm) * 0.5
                v = (CJK_ASCENT - y) / upm
            pts.append((u, v))
        out.append(pts)
    return out


def center_mark(contours, size=MARK_SIZE):
    """輪郭ぜんたいを、マスのまん中の size × size に収める（たてよこの比はそのまま）"""
    us = [p[0] for c in contours for p in c]
    vs = [p[1] for c in contours for p in c]
    w, h = max(us) - min(us), max(vs) - min(vs)
    k = size / max(w, h, 1e-6)
    cu, cv = (max(us) + min(us)) * 0.5, (max(vs) + min(vs)) * 0.5
    return [[(0.5 + (u - cu) * k, 0.5 + (v - cv) * k) for u, v in c] for c in contours]


def glyph_contours(font, ch, seg_len=30.0):
    """1 文字の輪郭（フォントの座標）と送り幅"""
    from fontTools.pens.recordingPen import DecomposingRecordingPen

    cmap = font.getBestCmap()
    name = cmap.get(ord(ch))
    if name is None:
        raise KeyError(f"フォントに {ch!r} (U+{ord(ch):04X}) がありません")
    gs = font.getGlyphSet()
    rec = DecomposingRecordingPen(gs)
    gs[name].draw(rec)
    pen = FlatPen(seg_len)
    rec.replay(pen)
    advance = font["hmtx"][name][0]
    contours = [simplify(c) for c in pen.contours]
    return contours, advance


def encode(glyphs):
    """glyphs: [(codepoint, [[(u, v), ...], ...]), ...] -> bytes"""
    buf = io.BytesIO()
    buf.write(MAGIC)
    buf.write(struct.pack("<HH", VERSION, len(glyphs)))
    for cp, contours in glyphs:
        buf.write(struct.pack("<IH", cp, len(contours)))
        for c in contours:
            buf.write(struct.pack("<H", len(c)))
            for u, v in c:
                iu = max(-32768, min(32767, int(round(u * FIXED))))
                iv = max(-32768, min(32767, int(round(v * FIXED))))
                buf.write(struct.pack("<hh", iu, iv))
    return buf.getvalue()


def decode(data):
    if data[:4] != MAGIC:
        raise ValueError("glyphs.bytes の形がちがいます")
    ver, count = struct.unpack_from("<HH", data, 4)
    if ver != VERSION:
        raise ValueError(f"glyphs.bytes の版がちがいます: {ver}")
    off = 8
    out = {}
    for _ in range(count):
        cp, nc = struct.unpack_from("<IH", data, off)
        off += 6
        contours = []
        for _ in range(nc):
            (n,) = struct.unpack_from("<H", data, off)
            off += 2
            pts = []
            for _ in range(n):
                iu, iv = struct.unpack_from("<hh", data, off)
                off += 4
                pts.append((iu / FIXED, iv / FIXED))
            contours.append(pts)
        out[chr(cp)] = contours
    return out


def load_font(path, weight):
    from fontTools.ttLib import TTFont
    from fontTools.varLib import instancer

    font = TTFont(path)
    if "fvar" in font:
        font = instancer.instantiateVariableFont(font, {"wght": weight}, inplace=False)
    return font


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("font", nargs="?")
    ap.add_argument("--weight", type=float, default=500)
    ap.add_argument("--out", default=OUT)
    a = ap.parse_args(argv)
    src = a.font or next((p for p in FONT_CANDIDATES if os.path.exists(p)), None)
    if not src:
        sys.exit("NotoSansJP-VF.ttf が見つかりません。https://fonts.google.com/noto/specimen/Noto+Sans+JP から入手して引数で指定してください。")
    font = load_font(src, a.weight)
    upm = font["head"].unitsPerEm
    entries = moji_catalog.load()
    glyphs = []
    points = 0
    for e in entries:
        contours, adv = glyph_contours(font, e.char)
        norm = normalize(contours, adv, upm, e.is_latin)
        if e.char in CENTERED_MARKS:
            norm = center_mark(norm)
        points += sum(len(c) for c in norm)
        glyphs.append((ord(e.char), norm))
    data = encode(glyphs)
    os.makedirs(os.path.dirname(a.out), exist_ok=True)
    with open(a.out, "wb") as f:
        f.write(data)
    print(f"wrote {a.out}: {len(glyphs)} glyphs, {points} points, {len(data) // 1024} KB")


if __name__ == "__main__":
    main()
