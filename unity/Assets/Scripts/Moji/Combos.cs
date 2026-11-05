using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>がったいの ならべかた</summary>
    public enum ComboLayout
    {
        LeftRight,  // 左右（明 = 日 + 月）
        TopBottom,  // 上下（男 = 田 + 力）
        Triangle,   // 上に 1 つ、下に 2 つ（森 = 木 + 木 + 木）
        Enclose,    // かこむ（間 = 門 + 日）
        Mark,       // 右上に てんてん・まる（が = か + ゛）
    }

    /// <summary>がったいの組み合わせ。parts の文字のもじっこが あつまると、result がうまれる</summary>
    public sealed class Combo
    {
        public readonly string Result;
        public readonly string[] Parts;
        public readonly ComboLayout Layout;
        /// <summary>LeftRight / TopBottom で、1 つめの文字がしめる割合</summary>
        public readonly float Split;
        public readonly string Reading;

        public Combo(string result, string[] parts, ComboLayout layout, float split, string reading)
        {
            Result = result;
            Parts = parts;
            Layout = layout;
            Split = split;
            Reading = reading;
        }

        public string Recipe => string.Join(" + ", Parts) + " = " + Result;
    }

    public static class Combos
    {
        static List<Combo> _all;

        // 漢字のがったい（小学 1・2 年の漢字を中心に、こどもが「へえ！」となるもの）
        static readonly (string r, string a, string b, string c, ComboLayout lay, float split, string read)[] KanjiTable =
        {
            ("林", "木", "木", null, ComboLayout.LeftRight, 0.5f, "はやし"),
            ("森", "木", "木", "木", ComboLayout.Triangle, 0.5f, "もり"),
            ("森", "木", "林", null, ComboLayout.TopBottom, 0.48f, "もり"),
            ("明", "日", "月", null, ComboLayout.LeftRight, 0.4f, "あかるい"),
            ("休", "人", "木", null, ComboLayout.LeftRight, 0.36f, "やすむ"),
            ("体", "人", "本", null, ComboLayout.LeftRight, 0.36f, "からだ"),
            ("男", "田", "力", null, ComboLayout.TopBottom, 0.5f, "おとこ"),
            ("思", "田", "心", null, ComboLayout.TopBottom, 0.52f, "おもう"),
            ("鳴", "口", "鳥", null, ComboLayout.LeftRight, 0.32f, "なく"),
            ("好", "女", "子", null, ComboLayout.LeftRight, 0.48f, "すき"),
            ("姉", "女", "市", null, ComboLayout.LeftRight, 0.44f, "あね"),
            ("岩", "山", "石", null, ComboLayout.TopBottom, 0.42f, "いわ"),
            ("音", "立", "日", null, ComboLayout.TopBottom, 0.52f, "おと"),
            ("星", "日", "生", null, ComboLayout.TopBottom, 0.45f, "ほし"),
            ("早", "日", "十", null, ComboLayout.TopBottom, 0.5f, "はやい"),
            ("古", "十", "口", null, ComboLayout.TopBottom, 0.5f, "ふるい"),
            ("旦", "日", "一", null, ComboLayout.TopBottom, 0.75f, "たん"),
            ("晴", "日", "青", null, ComboLayout.LeftRight, 0.38f, "はれ"),
            ("時", "日", "寺", null, ComboLayout.LeftRight, 0.38f, "とき"),
            ("計", "言", "十", null, ComboLayout.LeftRight, 0.48f, "けい"),
            ("読", "言", "売", null, ComboLayout.LeftRight, 0.42f, "よむ"),
            ("信", "人", "言", null, ComboLayout.LeftRight, 0.34f, "しん"),
            ("仙", "人", "山", null, ComboLayout.LeftRight, 0.36f, "せん"),
            ("位", "人", "立", null, ComboLayout.LeftRight, 0.36f, "くらい"),
            ("伯", "人", "白", null, ComboLayout.LeftRight, 0.36f, "はく"),
            ("相", "木", "目", null, ComboLayout.LeftRight, 0.48f, "あい"),
            ("松", "木", "公", null, ComboLayout.LeftRight, 0.44f, "まつ"),
            ("柿", "木", "市", null, ComboLayout.LeftRight, 0.44f, "かき"),
            ("李", "木", "子", null, ComboLayout.TopBottom, 0.5f, "すもも"),
            ("杏", "木", "口", null, ComboLayout.TopBottom, 0.55f, "あんず"),
            ("細", "糸", "田", null, ComboLayout.LeftRight, 0.44f, "ほそい"),
            ("紅", "糸", "工", null, ComboLayout.LeftRight, 0.46f, "べに"),
            ("功", "工", "力", null, ComboLayout.LeftRight, 0.48f, "こう"),
            ("加", "力", "口", null, ComboLayout.LeftRight, 0.55f, "くわえる"),
            ("知", "矢", "口", null, ComboLayout.LeftRight, 0.52f, "しる"),
            ("鳩", "九", "鳥", null, ComboLayout.LeftRight, 0.4f, "はと"),
            ("唄", "口", "貝", null, ComboLayout.LeftRight, 0.36f, "うた"),
            ("雷", "雨", "田", null, ComboLayout.TopBottom, 0.5f, "かみなり"),
            ("嵐", "山", "風", null, ComboLayout.TopBottom, 0.38f, "あらし"),
            ("泉", "白", "水", null, ComboLayout.TopBottom, 0.45f, "いずみ"),
            ("畠", "白", "田", null, ComboLayout.TopBottom, 0.48f, "はたけ"),
            ("畑", "火", "田", null, ComboLayout.LeftRight, 0.45f, "はたけ"),
            ("炎", "火", "火", null, ComboLayout.TopBottom, 0.5f, "ほのお"),
            ("多", "夕", "夕", null, ComboLayout.TopBottom, 0.5f, "おおい"),
            ("圭", "土", "土", null, ComboLayout.TopBottom, 0.5f, "けい"),
            ("出", "山", "山", null, ComboLayout.TopBottom, 0.5f, "でる"),
            ("朋", "月", "月", null, ComboLayout.LeftRight, 0.5f, "とも"),
            ("昌", "日", "日", null, ComboLayout.TopBottom, 0.5f, "しょう"),
            ("呂", "口", "口", null, ComboLayout.TopBottom, 0.5f, "ろ"),
            ("回", "口", "口", null, ComboLayout.Enclose, 0.5f, "まわる"),
            ("国", "口", "玉", null, ComboLayout.Enclose, 0.5f, "くに"),
            ("間", "門", "日", null, ComboLayout.Enclose, 0.5f, "あいだ"),
            ("聞", "門", "耳", null, ComboLayout.Enclose, 0.5f, "きく"),
            ("問", "門", "口", null, ComboLayout.Enclose, 0.5f, "とう"),
            ("閑", "門", "木", null, ComboLayout.Enclose, 0.5f, "かん"),
            ("閃", "門", "人", null, ComboLayout.Enclose, 0.5f, "ひらめく"),
            ("品", "口", "口", "口", ComboLayout.Triangle, 0.5f, "しな"),
            ("晶", "日", "日", "日", ComboLayout.Triangle, 0.5f, "しょう"),
            ("轟", "車", "車", "車", ComboLayout.Triangle, 0.5f, "ごう"),
            ("犇", "牛", "牛", "牛", ComboLayout.Triangle, 0.5f, "ひしめく"),
            ("淼", "水", "水", "水", ComboLayout.Triangle, 0.5f, "びょう"),
            ("焱", "火", "火", "火", ComboLayout.Triangle, 0.5f, "えん"),
            ("鑫", "金", "金", "金", ComboLayout.Triangle, 0.5f, "きん"),
            ("磊", "石", "石", "石", ComboLayout.Triangle, 0.5f, "らい"),
        };

        const string DakuBase = "かきくけこさしすせそたちつてとはひふへほカキクケコサシスセソタチツテトハヒフヘホウ";
        const string DakuResult = "がぎぐげござじずぜぞだぢづでどばびぶべぼガギグゲゴザジズゼゾダヂヅデドバビブベボヴ";
        const string HandaBase = "はひふへほハヒフヘホ";
        const string HandaResult = "ぱぴぷぺぽパピプペポ";

        public static IReadOnlyList<Combo> All
        {
            get
            {
                if (_all == null) Build();
                return _all;
            }
        }

        static void Build()
        {
            _all = new List<Combo>();
            foreach (var k in KanjiTable)
            {
                var parts = k.c != null ? new[] { k.a, k.b, k.c } : new[] { k.a, k.b };
                _all.Add(new Combo(k.r, parts, k.lay, k.split, k.read));
            }
            for (int i = 0; i < DakuBase.Length; i++)
            {
                string r = DakuResult[i].ToString();
                _all.Add(new Combo(r, new[] { DakuBase[i].ToString(), "゛" }, ComboLayout.Mark, 0.5f, ReadingOfKana(r)));
            }
            for (int i = 0; i < HandaBase.Length; i++)
            {
                string r = HandaResult[i].ToString();
                _all.Add(new Combo(r, new[] { HandaBase[i].ToString(), "゜" }, ComboLayout.Mark, 0.5f, ReadingOfKana(r)));
            }
        }

        static string ReadingOfKana(string r)
        {
            char c = r[0];
            if (c >= 'ァ' && c <= 'ヶ' && c != 'ヴ') return ((char)(c - 0x60)).ToString();
            if (c == 'ヴ') return "ゔ";
            return r;
        }

        public static Combo FindResult(string ch)
        {
            foreach (var c in All)
                if (c.Result == ch) return c;
            return null;
        }

        /// <summary>
        /// 牧場にいる文字（重なりあり）で作れる組み合わせ。文字の数が多いもの（3 つ）を先に。
        /// </summary>
        public static List<Combo> Possible(IEnumerable<string> chars)
        {
            var count = new Dictionary<string, int>();
            foreach (var c in chars)
            {
                if (string.IsNullOrEmpty(c)) continue;
                count.TryGetValue(c, out int n);
                count[c] = n + 1;
            }
            var list = new List<Combo>();
            foreach (var combo in All)
            {
                var need = new Dictionary<string, int>();
                foreach (var p in combo.Parts)
                {
                    need.TryGetValue(p, out int n);
                    need[p] = n + 1;
                }
                bool ok = true;
                foreach (var kv in need)
                    if (!count.TryGetValue(kv.Key, out int have) || have < kv.Value) { ok = false; break; }
                if (ok) list.Add(combo);
            }
            list.Sort((a, b) => b.Parts.Length.CompareTo(a.Parts.Length));
            return list;
        }

        /// <summary>
        /// がったいした文字の線を作る。parts[i] は Combo.Parts[i] の文字の線（マス目 0〜1）。
        /// 線をそれぞれの場所にちぢめて置く（てんてん・まるは、書いた大きさに合わせて右上へ）。
        /// </summary>
        public static Drawing Compose(Combo combo, IReadOnlyList<Drawing> parts)
        {
            var list = new List<Stroke>();
            for (int i = 0; i < parts.Count && i < combo.Parts.Length; i++)
            {
                Rect dst = Slot(combo, i);
                Rect src = new Rect(0, 0, 1, 1);
                if (combo.Layout == ComboLayout.Mark && i == 1)
                {
                    // てんてん・まるは、書いた所だけを使う
                    src = parts[i].Bounds();
                    src = Square(src, 0.05f);
                }
                float sx = dst.width / src.width, sy = dst.height / src.height;
                float wk = Mathf.Sqrt(Mathf.Min(sx, sy) * Mathf.Max(sx, sy));
                wk = Mathf.Clamp(wk, 0.55f, 1f);
                foreach (var s in parts[i].Strokes)
                {
                    var r = src;
                    var d = dst;
                    list.Add(s.Transformed(p => new Vector2(d.x + (p.x - r.x) / r.width * d.width, d.y + (p.y - r.y) / r.height * d.height), wk));
                }
            }
            return new Drawing(list);
        }

        static Rect Square(Rect r, float minSize)
        {
            float s = Mathf.Max(minSize, Mathf.Max(r.width, r.height));
            var c = r.center;
            return new Rect(c.x - s / 2, c.y - s / 2, s, s);
        }

        /// <summary>i 番めの文字を置く場所（マス目 0〜1、y は下向き）</summary>
        public static Rect Slot(Combo combo, int i)
        {
            const float m = 0.02f;
            float s = combo.Split;
            switch (combo.Layout)
            {
                case ComboLayout.LeftRight:
                    return i == 0 ? Rect.MinMaxRect(m, m * 2, s + 0.04f, 1 - m * 2) : Rect.MinMaxRect(s - 0.04f, m * 2, 1 - m, 1 - m * 2);
                case ComboLayout.TopBottom:
                    return i == 0 ? Rect.MinMaxRect(m * 3, m, 1 - m * 3, s + 0.03f) : Rect.MinMaxRect(m * 3, s - 0.03f, 1 - m * 3, 1 - m);
                case ComboLayout.Triangle:
                    if (i == 0) return Rect.MinMaxRect(0.25f, 0.02f, 0.75f, 0.52f);
                    return i == 1 ? Rect.MinMaxRect(0.02f, 0.48f, 0.52f, 0.98f) : Rect.MinMaxRect(0.48f, 0.48f, 0.98f, 0.98f);
                case ComboLayout.Enclose:
                    return i == 0 ? new Rect(0, 0, 1, 1) : Rect.MinMaxRect(0.3f, 0.36f, 0.7f, 0.86f);
                default:
                    return i == 0 ? Rect.MinMaxRect(0.0f, 0.1f, 0.86f, 0.96f) : Rect.MinMaxRect(0.74f, 0.0f, 1.0f, 0.26f);
            }
        }
    }

    /// <summary>ことばあそび：牧場の文字がならぶと、ことばになる</summary>
    public static class Words
    {
        public static readonly string[] All =
        {
            // ひらがな
            "いぬ", "ねこ", "とり", "さる", "くま", "うし", "うま", "かに", "たこ", "いか", "あり", "はち", "かめ", "へび", "りす", "しか",
            "あめ", "そら", "うみ", "やま", "はな", "くも", "ほし", "つき", "かぜ", "ゆき", "かさ", "くつ", "いえ", "みみ", "あし", "くち",
            "て", "め", "き", "ひ", "け", "か",
            "いちご", "りんご", "みかん", "すいか", "さかな", "うさぎ", "きりん", "ぞう", "ぱんだ", "らいおん", "ありがとう", "おはよう",
            "すし", "もち", "おにぎり", "たまご", "とけい", "えほん", "おかし", "あさ", "よる", "にじ", "もも", "なし", "かき", "まめ",
            // カタカナ
            "パン", "バス", "ペン", "ゾウ", "トマト", "ピアノ", "ケーキ", "バナナ", "ライオン", "ロボット", "カメラ", "メロン",
            // アルファベット
            "CAT", "DOG", "SUN", "SKY", "BUS", "PEN", "CAR", "BOX", "CUP", "EGG", "RED", "HAT", "PIG", "COW", "ZOO",
            "cat", "dog", "sun", "sky", "bus", "pen", "car", "box", "cup", "egg", "red", "hat", "pig", "cow", "zoo",
            // かんじ
            "山川", "日本", "大人", "子犬", "花火", "青空", "雨水", "月日", "金魚", "火山", "人気",
        };

        /// <summary>牧場の文字（重なりあり）で作れることば（2 文字以上）</summary>
        public static List<string> Possible(IEnumerable<string> chars)
        {
            var count = new Dictionary<string, int>();
            foreach (var c in chars)
            {
                if (string.IsNullOrEmpty(c)) continue;
                count.TryGetValue(c, out int n);
                count[c] = n + 1;
            }
            var list = new List<string>();
            foreach (var w in All)
            {
                var letters = Letters(w);
                if (letters.Count < 2) continue;
                var need = new Dictionary<string, int>();
                foreach (var l in letters)
                {
                    need.TryGetValue(l, out int n);
                    need[l] = n + 1;
                }
                bool ok = true;
                foreach (var kv in need)
                    if (!count.TryGetValue(kv.Key, out int have) || have < kv.Value) { ok = false; break; }
                if (ok) list.Add(w);
            }
            return list;
        }

        public static List<string> Letters(string w)
        {
            var list = new List<string>();
            for (int i = 0; i < w.Length; i++)
            {
                if (char.IsHighSurrogate(w[i]) && i + 1 < w.Length)
                {
                    list.Add(w.Substring(i, 2));
                    i++;
                }
                else list.Add(w[i].ToString());
            }
            return list;
        }

        public static string ReadingOf(string w)
        {
            switch (w)
            {
                case "山川": return "やまかわ";
                case "日本": return "にほん";
                case "大人": return "おとな";
                case "子犬": return "こいぬ";
                case "花火": return "はなび";
                case "青空": return "あおぞら";
                case "雨水": return "あまみず";
                case "月日": return "つきひ";
                case "金魚": return "きんぎょ";
                case "火山": return "かざん";
                case "人気": return "にんき";
            }
            return w;
        }
    }
}
