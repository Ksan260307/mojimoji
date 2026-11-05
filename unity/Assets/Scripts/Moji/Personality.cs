using UnityEngine;

namespace Mojimoji
{
    /// <summary>うごきかた（文字の形からきまる「とくいわざ」）</summary>
    public enum MoveStyle
    {
        Hop,      // ぴょんぴょん
        Waddle,   // よちよち
        Roll,     // ころころ（まるい文字）
        Slither,  // にょろにょろ（くねくねの文字）
        Pogo,     // ぴょーん（たてに長い文字）
        Spin,     // くるくる（十字の文字）
        Zigzag,   // ジグザグ
        Float,    // ふわふわ
        Inch,     // のびちぢみ（横に長い文字）
        Tumble,   // でんぐりがえし
    }

    /// <summary>せいかく</summary>
    public enum Temper { Genki, Nonbiri, Kuishinbo, Hitonatsukko, Boukenka, Hazukashigari, Odorizuki, Nebosuke }

    /// <summary>せいかくの強さ（0〜1）。たね（seed）と文字からきまる</summary>
    public struct Traits
    {
        public float Energy;
        public float Social;
        public float Curiosity;
        public float Sleepy;
        public float Hungry;
        public float Rhythm;
        public Temper Temper;
        public MoveStyle Style;
        /// <summary>声の高さ（再生のピッチ）</summary>
        public float Pitch;
    }

    public static class Personality
    {
        public static Traits For(MojiRecord r) => For(r.ch, r.seed, r.ToDrawing());

        public static Traits For(string ch, int seed, Drawing d)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var t = new Traits
            {
                Energy = 0.25f + R() * 0.75f,
                Social = 0.2f + R() * 0.8f,
                Curiosity = 0.2f + R() * 0.8f,
                Sleepy = R(),
                Hungry = R(),
                Rhythm = 0.3f + R() * 0.7f,
                Pitch = 0.95f + R() * 0.4f,
            };
            int temper = rnd.Next(8);
            t.Temper = (Temper)temper;
            // せいかくを、強さにもあらわす
            switch (t.Temper)
            {
                case Temper.Genki: t.Energy = Mathf.Max(t.Energy, 0.85f); break;
                case Temper.Nonbiri: t.Energy = Mathf.Min(t.Energy, 0.4f); break;
                case Temper.Kuishinbo: t.Hungry = Mathf.Max(t.Hungry, 0.9f); break;
                case Temper.Hitonatsukko: t.Social = Mathf.Max(t.Social, 0.9f); break;
                case Temper.Boukenka: t.Curiosity = Mathf.Max(t.Curiosity, 0.9f); break;
                case Temper.Hazukashigari: t.Social = Mathf.Min(t.Social, 0.3f); break;
                case Temper.Odorizuki: t.Rhythm = Mathf.Max(t.Rhythm, 0.9f); break;
                case Temper.Nebosuke: t.Sleepy = Mathf.Max(t.Sleepy, 0.9f); break;
            }
            t.Style = StyleFor(ch, d, rnd);
            return t;
        }

        /// <summary>文字の形から、うごきかたをきめる（知っている文字は表で、ほかは形のたてよこ比から）</summary>
        public static MoveStyle StyleFor(string ch, Drawing d, System.Random rnd)
        {
            if (!string.IsNullOrEmpty(ch))
            {
                if ("のろるO0oQCcGDdbpq6965ぬめ回口".Contains(ch)) return MoveStyle.Roll;
                if ("しつそんSsJjUuへくれ乙Ss2".Contains(ch)) return MoveStyle.Slither;
                if ("1lIi!|リりトト川小上下".Contains(ch)) return MoveStyle.Pogo;
                if ("+十X×xメ米木本大火水ナサ".Contains(ch)) return MoveStyle.Spin;
                if ("ZzNnWwMmVvAKkヅシツミ".Contains(ch)) return MoveStyle.Zigzag;
                if ("ふはほもこやゆよフハ雲雨空羽風星".Contains(ch)) return MoveStyle.Float;
                if ("ー一二三-=_LT工土正".Contains(ch)) return MoveStyle.Inch;
                if ("あおえきさちなHYEFRP".Contains(ch)) return MoveStyle.Tumble;
            }
            if (d != null && !d.IsEmpty)
            {
                var b = d.Bounds();
                float aspect = b.height > 1e-4f ? b.width / b.height : 3f;
                if (aspect > 2.2f) return MoveStyle.Inch;
                if (aspect < 0.45f) return MoveStyle.Pogo;
            }
            var common = new[] { MoveStyle.Hop, MoveStyle.Waddle, MoveStyle.Hop, MoveStyle.Waddle, MoveStyle.Tumble, MoveStyle.Float };
            return common[rnd.Next(common.Length)];
        }

        public static string TemperLabel(Temper t)
        {
            switch (t)
            {
                case Temper.Genki: return "げんき いっぱい";
                case Temper.Nonbiri: return "のんびりや";
                case Temper.Kuishinbo: return "くいしんぼう";
                case Temper.Hitonatsukko: return "ひとなつっこい";
                case Temper.Boukenka: return "ぼうけんずき";
                case Temper.Hazukashigari: return "はずかしがりや";
                case Temper.Odorizuki: return "おどりが だいすき";
                default: return "ねぼすけ";
            }
        }

        public static string TemperDescription(Temper t)
        {
            switch (t)
            {
                case Temper.Genki: return "いつも はしりまわって いるよ";
                case Temper.Nonbiri: return "ゆっくり おさんぽ するのが すき";
                case Temper.Kuishinbo: return "えさばと りんごが だいすき";
                case Temper.Hitonatsukko: return "だれにでも あいさつ するよ";
                case Temper.Boukenka: return "まきばの すみずみまで たんけん";
                case Temper.Hazukashigari: return "きのかげに かくれるのが すき";
                case Temper.Odorizuki: return "ひとりでも おどりだしちゃう";
                default: return "すぐに おひるね しちゃう";
            }
        }

        public static string StyleLabel(MoveStyle s)
        {
            switch (s)
            {
                case MoveStyle.Hop: return "ぴょんぴょん ジャンプ";
                case MoveStyle.Waddle: return "よちよち あるき";
                case MoveStyle.Roll: return "ころころ ころがる";
                case MoveStyle.Slither: return "にょろにょろ すすむ";
                case MoveStyle.Pogo: return "ぴょーんと たかとび";
                case MoveStyle.Spin: return "くるくる まわる";
                case MoveStyle.Zigzag: return "ジグザグ ダッシュ";
                case MoveStyle.Float: return "ふわふわ うかぶ";
                case MoveStyle.Inch: return "のびて ちぢんで";
                default: return "でんぐりがえし";
            }
        }
    }
}
