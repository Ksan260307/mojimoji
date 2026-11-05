using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>文字のしゅるい。Combined は「がったい」でうまれた文字（カタログにはない）。</summary>
    public enum MojiCategory { Hiragana, Katakana, Upper, Lower, Number, Kanji1, Kanji2, Combined }

    public sealed class CatalogEntry
    {
        public string Char;
        public MojiCategory Category;
        public string Reading;
        public string Group;
        public int Index;

        public bool IsLatin => MojiCatalog.IsLatin(Category);
        public bool IsKanji => Category == MojiCategory.Kanji1 || Category == MojiCategory.Kanji2;
    }

    /// <summary>
    /// かける文字の一覧（Resources/Moji/catalog.txt）。tools/ の Python も同じファイルを読む。
    /// 1 行 1 文字の TSV：もじ / しゅるい / よみ / グループ。
    /// </summary>
    public static class MojiCatalog
    {
        static List<CatalogEntry> _all;
        static Dictionary<string, CatalogEntry> _byChar;

        public static readonly MojiCategory[] WritableCategories =
        {
            MojiCategory.Hiragana, MojiCategory.Katakana, MojiCategory.Upper, MojiCategory.Lower,
            MojiCategory.Number, MojiCategory.Kanji1, MojiCategory.Kanji2,
        };

        public static IReadOnlyList<CatalogEntry> All
        {
            get { EnsureLoaded(); return _all; }
        }

        public static void EnsureLoaded()
        {
            if (_all != null) return;
            var ta = Resources.Load<TextAsset>("Moji/catalog");
            if (ta == null) throw new InvalidOperationException("Resources/Moji/catalog.txt がありません");
            LoadFrom(ta.text);
        }

        public static void LoadFrom(string text)
        {
            var list = new List<CatalogEntry>();
            var map = new Dictionary<string, CatalogEntry>();
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                var cols = line.Split('\t');
                if (cols.Length != 4) throw new FormatException("catalog.txt の行の形がちがいます: " + line);
                var e = new CatalogEntry
                {
                    Char = cols[0],
                    Category = ParseCategory(cols[1]),
                    Reading = cols[2],
                    Group = cols[3],
                    Index = list.Count,
                };
                list.Add(e);
                map[e.Char] = e;
            }
            _all = list;
            _byChar = map;
        }

        public static MojiCategory ParseCategory(string s)
        {
            switch (s)
            {
                case "hiragana": return MojiCategory.Hiragana;
                case "katakana": return MojiCategory.Katakana;
                case "upper": return MojiCategory.Upper;
                case "lower": return MojiCategory.Lower;
                case "number": return MojiCategory.Number;
                case "kanji1": return MojiCategory.Kanji1;
                case "kanji2": return MojiCategory.Kanji2;
                case "combined": return MojiCategory.Combined;
            }
            throw new FormatException("しらない しゅるい: " + s);
        }

        public static string CategoryKey(MojiCategory c)
        {
            switch (c)
            {
                case MojiCategory.Hiragana: return "hiragana";
                case MojiCategory.Katakana: return "katakana";
                case MojiCategory.Upper: return "upper";
                case MojiCategory.Lower: return "lower";
                case MojiCategory.Number: return "number";
                case MojiCategory.Kanji1: return "kanji1";
                case MojiCategory.Kanji2: return "kanji2";
                default: return "combined";
            }
        }

        /// <summary>タブに出す名前（ひらがなで、小さな子にも読めるように）</summary>
        public static string CategoryLabel(MojiCategory c)
        {
            switch (c)
            {
                case MojiCategory.Hiragana: return "ひらがな";
                case MojiCategory.Katakana: return "カタカナ";
                case MojiCategory.Upper: return "ABC";
                case MojiCategory.Lower: return "abc";
                case MojiCategory.Number: return "123";
                case MojiCategory.Kanji1: return "かんじ①";
                case MojiCategory.Kanji2: return "かんじ②";
                default: return "がったい";
            }
        }

        /// <summary>タブの色（見分けやすいように、しゅるいごとに色をかえる）</summary>
        public static Color CategoryColor(MojiCategory c)
        {
            switch (c)
            {
                case MojiCategory.Hiragana: return new Color32(0xff, 0x8f, 0xab, 0xff);
                case MojiCategory.Katakana: return new Color32(0x6f, 0xc3, 0xff, 0xff);
                case MojiCategory.Upper: return new Color32(0xff, 0xb3, 0x47, 0xff);
                case MojiCategory.Lower: return new Color32(0xf7, 0xc9, 0x48, 0xff);
                case MojiCategory.Number: return new Color32(0x7d, 0xd8, 0x6b, 0xff);
                case MojiCategory.Kanji1: return new Color32(0xb3, 0x8b, 0xff, 0xff);
                case MojiCategory.Kanji2: return new Color32(0x96, 0x7b, 0xe8, 0xff);
                default: return new Color32(0xff, 0xcf, 0x3f, 0xff);
            }
        }

        public static bool IsLatin(MojiCategory c) => c == MojiCategory.Upper || c == MojiCategory.Lower || c == MojiCategory.Number;

        /// <summary>漢字は、設定（おうちのひと）でロックをはずしたときだけ書ける</summary>
        public static bool IsUnlocked(MojiCategory c, int kanjiLevel)
        {
            if (c == MojiCategory.Kanji1) return kanjiLevel >= 1;
            if (c == MojiCategory.Kanji2) return kanjiLevel >= 2;
            return true;
        }

        public static CatalogEntry Find(string ch)
        {
            EnsureLoaded();
            return ch != null && _byChar.TryGetValue(ch, out var e) ? e : null;
        }

        public static List<CatalogEntry> InCategory(MojiCategory c)
        {
            EnsureLoaded();
            var list = new List<CatalogEntry>();
            foreach (var e in _all)
                if (e.Category == c) list.Add(e);
            return list;
        }

        /// <summary>よみ（カタログにない文字は、そのまま）</summary>
        public static string ReadingOf(string ch)
        {
            var e = Find(ch);
            if (e != null) return e.Reading;
            var c = Combos.FindResult(ch);
            return c != null ? c.Reading : ch;
        }
    }
}
