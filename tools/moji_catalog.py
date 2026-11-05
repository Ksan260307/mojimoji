"""
もじもじ牧場：文字カタログ（unity/Assets/Resources/Moji/catalog.txt）を読む。tools/ の共通部品。

catalog.txt は 1 行 1 文字の TSV：もじ / しゅるい / よみ / グループ。
Unity（MojiCatalog.cs）と、このフォルダのツール（お手本の形・フォントのサブセット）の両方が読む。
"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, ".."))
CATALOG = os.path.join(ROOT, "unity", "Assets", "Resources", "Moji", "catalog.txt")

# アルファベット・数字は、ひらがなより小さく作られているので、お手本のマスに合わせて置きなおす
LATIN_CATEGORIES = ("upper", "lower", "number")
CATEGORIES = ("hiragana", "katakana", "upper", "lower", "number", "kanji1", "kanji2")


class Entry:
    __slots__ = ("char", "category", "reading", "group")

    def __init__(self, char, category, reading, group):
        self.char = char
        self.category = category
        self.reading = reading
        self.group = group

    @property
    def is_latin(self):
        return self.category in LATIN_CATEGORIES


def parse(text):
    entries = []
    for n, line in enumerate(text.splitlines(), 1):
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) != 4:
            raise ValueError(f"catalog.txt {n} 行目：列の数が 4 ではありません: {line!r}")
        ch, cat, reading, group = cols
        if len(ch) != 1:
            raise ValueError(f"catalog.txt {n} 行目：もじは 1 文字にしてください: {ch!r}")
        if cat not in CATEGORIES:
            raise ValueError(f"catalog.txt {n} 行目：しらない しゅるい {cat!r}")
        entries.append(Entry(ch, cat, reading, group))
    return entries


def load(path=CATALOG):
    with open(path, encoding="utf-8") as f:
        return parse(f.read())
