using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 書いた文字が、お手本にどれだけ近いか（近似率 0〜1）。
    ///
    ///  1. お手本の輪郭を 96×96 でぬりつぶし、細線化（Zhang–Suen）して「線のまん中」を出す
    ///  2. 書いた線の点が、お手本の線のまん中にどれだけ近いか（ていねいさ = precision）
    ///  3. お手本の線のまん中を、書いた線がどれだけなぞっているか（かきもれのなさ = recall）
    ///  4. 2 と 3 の調和平均。ぐるぐる書き（線が長すぎる）は、長さの比で下げる。なぞった量が少なすぎても下げる
    ///     （2 と 3 では、線の向きもくらべる：となりの線でも、向きがちがえば点は少ない）
    ///  5. 小さく書いた・ずれて書いた文字は、書いた文字の大きさをお手本に合わせても計算し、よいほうをとる（すこし割り引く）
    /// 幼児向けなので、ゆるめ（線から 1.5 マス以内は満点、10% はなれると 0 点）。
    /// </summary>
    public static class SimilarityScorer
    {
        public const int Grid = 96;
        const float FreeDist = 1.6f;
        const float DefaultMaxDist = Grid * 0.10f;
        const float LengthAllowance = 1.7f;
        const float AlignedDiscount = 0.92f;
        const float AngleFloor = 0.15f;
        const float MinRecall = 0.15f;
        const float MaxTurning = 3.5f * Mathf.PI;
        const float FullRecall = 0.42f;

        public struct Result
        {
            public float Score;
            public float Precision;
            public float Recall;
            public float LengthRatio;
            public bool Aligned;

            public int Percent => Mathf.RoundToInt(Mathf.Clamp01(Score) * 100f);

            /// <summary>★ の数（0〜3）。threshold 以上で 1 つ</summary>
            public int Stars(float threshold)
            {
                if (Score < threshold) return 0;
                if (Score >= 0.8f) return 3;
                if (Score >= Mathf.Max(0.55f, threshold + 0.15f)) return 2;
                return 1;
            }

            public override string ToString() => $"score={Score:0.000} P={Precision:0.000} R={Recall:0.000} L={LengthRatio:0.00} aligned={Aligned}";
        }

        /// <summary>お手本の「線のまん中」と、そこまでの距離の表（文字ごとに作って、使いまわす）</summary>
        public sealed class Template
        {
            public readonly bool[] Skeleton;
            public readonly float[] DistToSkeleton;
            /// <summary>グリッドの各マスから、いちばん近い線のまん中のマス（の番号）</summary>
            public readonly int[] NearestSkeleton;
            /// <summary>線のまん中のマスの、線の向き（0〜π。ほかのマスは使わない）</summary>
            public readonly float[] Angle;
            public readonly List<Vector2Int> SkeletonPixels;
            public readonly float SkeletonLength;
            public readonly Rect Bounds;
            /// <summary>この距離（グリッドのマス）で 0 点。線がこみいった文字ほど小さい</summary>
            public float MaxDist = DefaultMaxDist;

            public Template(bool[] skel, float[] dist, int[] nearest, float[] angle, List<Vector2Int> px, float len, Rect bounds)
            {
                Skeleton = skel;
                DistToSkeleton = dist;
                NearestSkeleton = nearest;
                Angle = angle;
                SkeletonPixels = px;
                SkeletonLength = len;
                Bounds = bounds;
            }
        }

        static readonly Dictionary<string, Template> Cache = new Dictionary<string, Template>();

        public static Template TemplateFor(string ch)
        {
            if (Cache.TryGetValue(ch, out var t)) return t;
            var g = GlyphLibrary.Get(ch);
            if (g == null) return null;
            t = BuildTemplate(g.Contours);
            Cache[ch] = t;
            return t;
        }

        public static Template BuildTemplate(IReadOnlyList<Vector2[]> contours)
        {
            var cov = GlyphLibrary.Rasterize(contours, Grid, 3);
            var mask = new bool[Grid * Grid];
            for (int i = 0; i < mask.Length; i++) mask[i] = cov[i] >= 0.5f;
            var skel = Thin(mask, Grid);
            var px = new List<Vector2Int>();
            for (int y = 0; y < Grid; y++)
                for (int x = 0; x < Grid; x++)
                    if (skel[y * Grid + x]) px.Add(new Vector2Int(x, y));
            // 細すぎて消えた（点だけの文字など）ときは、ぬりつぶしをそのまま使う
            if (px.Count < 3)
            {
                skel = mask;
                px.Clear();
                for (int y = 0; y < Grid; y++)
                    for (int x = 0; x < Grid; x++)
                        if (mask[y * Grid + x]) px.Add(new Vector2Int(x, y));
            }
            var dist = DistanceField(skel, Grid, out var nearest);
            float len = SkeletonLengthOf(skel, Grid);
            var b = BoundsOf(px);
            var angle = SkeletonAngles(skel, Grid);
            return new Template(skel, dist, nearest, angle, px, len, b) { MaxDist = MaxDistFor(dist, b) };
        }

        /// <summary>
        /// 線のこみぐあいで、ゆるさをかえる：文字のわくの中で、線のまん中までの距離の平均が小さい（線がこみいった）文字ほど、
        /// はなれた線には点をあげない（そうしないと、こみいった漢字は ぐるぐる書きでも点がとれてしまう）
        /// </summary>
        static float MaxDistFor(float[] dist, Rect b)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(b.xMin * Grid) - 2), x1 = Mathf.Min(Grid - 1, Mathf.CeilToInt(b.xMax * Grid) + 2);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(b.yMin * Grid) - 2), y1 = Mathf.Min(Grid - 1, Mathf.CeilToInt(b.yMax * Grid) + 2);
            float sum = 0;
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    sum += dist[y * Grid + x];
                    n++;
                }
            float mean = n > 0 ? sum / n : DefaultMaxDist;
            return Mathf.Clamp(mean * 2.4f, 4.5f, DefaultMaxDist);
        }

        /// <summary>線のまん中の各マスの向き（まわり 7×7 の線のマスの主成分）</summary>
        static float[] SkeletonAngles(bool[] skel, int n)
        {
            var a = new float[n * n];
            const int R = 3;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (!skel[y * n + x]) continue;
                    float sxx = 0, syy = 0, sxy = 0;
                    for (int dy = -R; dy <= R; dy++)
                        for (int dx = -R; dx <= R; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= n || yy >= n || !skel[yy * n + xx]) continue;
                            sxx += dx * dx;
                            syy += dy * dy;
                            sxy += dx * dy;
                        }
                    a[y * n + x] = Mathf.Repeat(0.5f * Mathf.Atan2(2f * sxy, sxx - syy), Mathf.PI);
                }
            return a;
        }

        static Rect BoundsOf(List<Vector2Int> px)
        {
            if (px.Count == 0) return Rect.zero;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var p in px)
            {
                x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y);
                x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
            }
            return Rect.MinMaxRect((x0 + 0.5f) / Grid, (y0 + 0.5f) / Grid, (x1 + 0.5f) / Grid, (y1 + 0.5f) / Grid);
        }

        /// <summary>細線化の長さ（となりの点とのつながりで、ななめは √2）</summary>
        static float SkeletonLengthOf(bool[] skel, int n)
        {
            float len = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (!skel[y * n + x]) continue;
                    // 右・下・右下・左下の 4 方向だけ数えて、二重に数えない
                    if (x + 1 < n && skel[y * n + x + 1]) len += 1f;
                    if (y + 1 < n && skel[(y + 1) * n + x]) len += 1f;
                    bool right = x + 1 < n && skel[y * n + x + 1];
                    bool down = y + 1 < n && skel[(y + 1) * n + x];
                    if (x + 1 < n && y + 1 < n && skel[(y + 1) * n + x + 1] && !right && !down) len += 1.414f;
                    bool left = x - 1 >= 0 && skel[y * n + x - 1];
                    if (x - 1 >= 0 && y + 1 < n && skel[(y + 1) * n + x - 1] && !left && !down) len += 1.414f;
                }
            return Mathf.Max(len, 1f);
        }

        public static Result Score(Drawing d, string ch)
        {
            var t = TemplateFor(ch);
            return t == null ? default : Score(d, t);
        }

        public static Result Score(Drawing d, Template t)
        {
            var r = ScoreInner(d, t);
            // ぐるぐる書きの線（同じ向きに 1.75 周より多くまわる線）は、文字の線にはないので、その分を下げる
            float k = 1f - 0.85f * SpiralFraction(d);
            r.Score *= k;
            return r;
        }

        /// <summary>ぐるぐる書きの線が、書いた線の長さのどれだけか（0〜1）</summary>
        public static float SpiralFraction(Drawing d)
        {
            if (d == null || d.IsEmpty) return 0f;
            float total = 0, spiral = 0;
            foreach (var s in d.Strokes)
            {
                float len = s.Length;
                total += len;
                if (Mathf.Abs(NetTurning(s)) > MaxTurning) spiral += len;
            }
            return total > 1e-6f ? spiral / total : 0f;
        }

        /// <summary>線の向きが、ぜんぶでどれだけまわったか（ラジアン。左まわりが +）。0.02 おきの点でみる</summary>
        public static float NetTurning(Stroke s)
        {
            var pts = new List<Vector2>();
            foreach (var p in s.Points)
                if (pts.Count == 0 || Vector2.Distance(pts[pts.Count - 1], p) >= 0.02f) pts.Add(p);
            float sum = 0;
            for (int i = 2; i < pts.Count; i++)
            {
                var a = pts[i - 1] - pts[i - 2];
                var b = pts[i] - pts[i - 1];
                sum += Vector2.SignedAngle(a, b) * Mathf.Deg2Rad;
            }
            return sum;
        }

        static Result ScoreInner(Drawing d, Template t)
        {
            if (d == null || d.IsEmpty || t == null) return default;
            var pts = Sample(d, null);
            if (pts.Count == 0) return default;
            var raw = ScorePoints(pts, d.TotalLength * Grid, t);
            // 大きさ・位置をお手本に合わせても計算する
            var ub = d.Bounds();
            var tb = t.Bounds;
            float us = Mathf.Max(ub.width, ub.height);
            float ts = Mathf.Max(tb.width, tb.height);
            if (us > 0.04f && ts > 0.04f)
            {
                float k = Mathf.Clamp(ts / us, 0.55f, 1.8f);
                Vector2 uc = ub.center, tc = tb.center;
                var aligned = Sample(d, p => tc + (p - uc) * k);
                var r2 = ScorePoints(aligned, d.TotalLength * Grid * k, t);
                r2.Score *= AlignedDiscount;
                if (r2.Score > raw.Score)
                {
                    r2.Aligned = true;
                    return r2;
                }
            }
            return raw;
        }

        /// <summary>書いた線の点（グリッドの単位）と、そこでの線の向き（0〜π。点だけの線は -1）</summary>
        struct Sampled
        {
            public Vector2 P;
            public float Angle;
        }

        /// <summary>書いた線を、グリッドの 0.5 マスおきの点にする</summary>
        static List<Sampled> Sample(Drawing d, System.Func<Vector2, Vector2> map)
        {
            var list = new List<Sampled>();
            var pts = new List<Vector2>();
            foreach (var s in d.Strokes)
            {
                if (s.Points.Length == 0) continue;
                pts.Clear();
                Vector2 prev = Map(s.Points[0], map);
                pts.Add(prev);
                for (int i = 1; i < s.Points.Length; i++)
                {
                    var p = Map(s.Points[i], map);
                    float len = Vector2.Distance(prev, p);
                    int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.5f));
                    for (int k = 1; k <= n; k++) pts.Add(Vector2.Lerp(prev, p, k / (float)n));
                    prev = p;
                }
                // 向きは、前後 2 マスぶんの点から（手のふるえで、ばらつかないように）
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[Mathf.Max(0, i - 4)];
                    var b = pts[Mathf.Min(pts.Count - 1, i + 4)];
                    var dir = b - a;
                    float ang = dir.sqrMagnitude > 0.04f ? Mathf.Repeat(Mathf.Atan2(dir.y, dir.x), Mathf.PI) : -1f;
                    list.Add(new Sampled { P = pts[i], Angle = ang });
                }
            }
            return list;
        }

        /// <summary>向きがそろっているほど 1（直角で AngleFloor）。どちらかの向きがないときは 1</summary>
        static float Agree(float a, float b)
        {
            if (a < 0f || b < 0f) return 1f;
            float c = Mathf.Abs(Mathf.Cos(a - b));
            return Mathf.Lerp(AngleFloor, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.85f, c)));
        }

        static Vector2 Map(Vector2 p, System.Func<Vector2, Vector2> map) => (map != null ? map(p) : p) * Grid;

        static float Credit(float d, float maxDist) => Mathf.Clamp01(1f - (d - FreeDist) / (maxDist - FreeDist));

        static Result ScorePoints(List<Sampled> pts, float drawnLength, Template t)
        {
            // ていねいさ：書いた点 -> お手本の線までの距離と、線の向き
            float p = 0;
            foreach (var q in pts)
            {
                float credit = Credit(SampleField(t.DistToSkeleton, q.P), t.MaxDist);
                if (credit > 0f)
                {
                    int near = t.NearestSkeleton[CellOf(q.P)];
                    if (near >= 0) credit *= Agree(q.Angle, t.Angle[near]);
                }
                p += credit;
            }
            p /= pts.Count;
            // かきもれのなさ：お手本の線 -> 書いた点までの距離と、線の向き
            var ink = new bool[Grid * Grid];
            var inkAngle = new float[Grid * Grid];
            foreach (var q in pts)
            {
                int x = Mathf.FloorToInt(q.P.x), y = Mathf.FloorToInt(q.P.y);
                if (x >= 0 && y >= 0 && x < Grid && y < Grid)
                {
                    ink[y * Grid + x] = true;
                    inkAngle[y * Grid + x] = q.Angle;
                }
            }
            var inkDist = DistanceField(ink, Grid, out var inkNear);
            float r = 0;
            foreach (var s in t.SkeletonPixels)
            {
                int i = s.y * Grid + s.x;
                float credit = Credit(inkDist[i], t.MaxDist);
                if (credit > 0f && inkNear[i] >= 0) credit *= Agree(t.Angle[i], inkAngle[inkNear[i]]);
                r += credit;
            }
            r /= Mathf.Max(1, t.SkeletonPixels.Count);
            float f = p + r > 1e-6f ? 2f * p * r / (p + r) : 0f;
            float ratio = drawnLength / t.SkeletonLength;
            float lenK = ratio > LengthAllowance ? Mathf.Pow(LengthAllowance / ratio, 1.5f) : 1f;
            // お手本の線の 4 わりもなぞっていないときは、下げる（1 本だけ線をひいた、など）
            float coverK = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MinRecall, FullRecall, r));
            return new Result { Score = Mathf.Clamp01(f * lenK * coverK), Precision = p, Recall = r, LengthRatio = ratio };
        }

        static int CellOf(Vector2 q)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(q.x), 0, Grid - 1), y = Mathf.Clamp(Mathf.FloorToInt(q.y), 0, Grid - 1);
            return y * Grid + x;
        }

        static float SampleField(float[] f, Vector2 q)
        {
            // グリッドの外は、いちばん近い所の値 + はみ出た距離
            float cx = Mathf.Clamp(q.x - 0.5f, 0, Grid - 1.001f);
            float cy = Mathf.Clamp(q.y - 0.5f, 0, Grid - 1.001f);
            int x = (int)cx, y = (int)cy;
            float fx = cx - x, fy = cy - y;
            float a = f[y * Grid + x], b = f[y * Grid + x + 1], c = f[(y + 1) * Grid + x], d = f[(y + 1) * Grid + x + 1];
            float v = Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
            float outside = Vector2.Distance(q, new Vector2(Mathf.Clamp(q.x, 0, Grid), Mathf.Clamp(q.y, 0, Grid)));
            return v + outside;
        }

        /// <summary>Zhang–Suen の細線化</summary>
        public static bool[] Thin(bool[] mask, int n)
        {
            var img = (bool[])mask.Clone();
            var del = new List<int>();
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 200)
            {
                changed = false;
                for (int step = 0; step < 2; step++)
                {
                    del.Clear();
                    for (int y = 1; y < n - 1; y++)
                        for (int x = 1; x < n - 1; x++)
                        {
                            int i = y * n + x;
                            if (!img[i]) continue;
                            bool p2 = img[i - n], p3 = img[i - n + 1], p4 = img[i + 1], p5 = img[i + n + 1];
                            bool p6 = img[i + n], p7 = img[i + n - 1], p8 = img[i - 1], p9 = img[i - n - 1];
                            int b = (p2 ? 1 : 0) + (p3 ? 1 : 0) + (p4 ? 1 : 0) + (p5 ? 1 : 0) + (p6 ? 1 : 0) + (p7 ? 1 : 0) + (p8 ? 1 : 0) + (p9 ? 1 : 0);
                            if (b < 2 || b > 6) continue;
                            int a = (!p2 && p3 ? 1 : 0) + (!p3 && p4 ? 1 : 0) + (!p4 && p5 ? 1 : 0) + (!p5 && p6 ? 1 : 0)
                                  + (!p6 && p7 ? 1 : 0) + (!p7 && p8 ? 1 : 0) + (!p8 && p9 ? 1 : 0) + (!p9 && p2 ? 1 : 0);
                            if (a != 1) continue;
                            if (step == 0)
                            {
                                if (p2 && p4 && p6) continue;
                                if (p4 && p6 && p8) continue;
                            }
                            else
                            {
                                if (p2 && p4 && p8) continue;
                                if (p2 && p6 && p8) continue;
                            }
                            del.Add(i);
                        }
                    if (del.Count > 0)
                    {
                        changed = true;
                        foreach (int i in del) img[i] = false;
                    }
                }
            }
            return img;
        }

        /// <summary>いちばん近い true のマスまでの距離（2 回なめる 3-4 チャンファー距離 ÷ 3）</summary>
        public static float[] DistanceField(bool[] on, int n) => DistanceField(on, n, out _);

        /// <summary>距離と、いちばん近い true のマスの番号（なければ -1）</summary>
        public static float[] DistanceField(bool[] on, int n, out int[] nearest)
        {
            const int Inf = 1 << 20;
            var d = new int[n * n];
            var near = new int[n * n];
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = on[i] ? 0 : Inf;
                near[i] = on[i] ? i : -1;
            }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    if (x > 0) Relax(d, near, i, i - 1, 3);
                    if (y > 0)
                    {
                        Relax(d, near, i, i - n, 3);
                        if (x > 0) Relax(d, near, i, i - n - 1, 4);
                        if (x < n - 1) Relax(d, near, i, i - n + 1, 4);
                    }
                }
            for (int y = n - 1; y >= 0; y--)
                for (int x = n - 1; x >= 0; x--)
                {
                    int i = y * n + x;
                    if (x < n - 1) Relax(d, near, i, i + 1, 3);
                    if (y < n - 1)
                    {
                        Relax(d, near, i, i + n, 3);
                        if (x < n - 1) Relax(d, near, i, i + n + 1, 4);
                        if (x > 0) Relax(d, near, i, i + n - 1, 4);
                    }
                }
            var f = new float[n * n];
            for (int i = 0; i < f.Length; i++) f[i] = d[i] >= Inf ? n * 2f : d[i] / 3f;
            nearest = near;
            return f;
        }

        static void Relax(int[] d, int[] near, int i, int j, int cost)
        {
            if (d[j] + cost < d[i])
            {
                d[i] = d[j] + cost;
                near[i] = near[j];
            }
        }
    }
}
