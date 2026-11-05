using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji.Tests
{
    /// <summary>テスト用の「書いた文字」を作る</summary>
    public static class TestDrawings
    {
        /// <summary>お手本の線のまん中を、そのままなぞった文字（いちばんじょうずに書いた文字）</summary>
        public static Drawing Ideal(string ch, float width = 0.056f, System.Func<Vector2, Vector2> map = null, float keep = 1f)
        {
            var t = SimilarityScorer.TemplateFor(ch);
            int n = SimilarityScorer.Grid;
            var strokes = new List<Stroke>();
            var rnd = new System.Random(5);
            foreach (var p in t.SkeletonPixels)
            {
                // 右・下・右下・左下のとなりと、短い線でつなぐ
                foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(-1, 1) })
                {
                    var q = p + d;
                    if (q.x < 0 || q.y < 0 || q.x >= n || q.y >= n || !t.Skeleton[q.y * n + q.x]) continue;
                    if (keep < 1f && rnd.NextDouble() > keep) continue;
                    var a = new Vector2((p.x + 0.5f) / n, (p.y + 0.5f) / n);
                    var b = new Vector2((q.x + 0.5f) / n, (q.y + 0.5f) / n);
                    if (map != null) { a = map(a); b = map(b); }
                    strokes.Add(new Stroke(0, width, new[] { a, b }));
                }
            }
            return new Drawing(strokes);
        }

        /// <summary>お手本の上半分だけをなぞった文字（かきかけ）</summary>
        public static Drawing TopHalf(string ch)
        {
            var full = Ideal(ch);
            var list = new List<Stroke>();
            foreach (var s in full.Strokes)
                if (s.Points[0].y < 0.5f) list.Add(s);
            return new Drawing(list);
        }

        /// <summary>マスいっぱいの ぐるぐる・ジグザグ書き</summary>
        public static Drawing Scribble(int lines = 14, float from = 0.1f, float to = 0.9f)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= lines; i++)
            {
                float y = Mathf.Lerp(from, to, i / (float)lines);
                pts.Add(new Vector2(i % 2 == 0 ? from : to, y));
            }
            return new Drawing(new List<Stroke> { Densify(pts, 0.056f) });
        }

        /// <summary>幼児の「ぐるぐる」書き（マスの中を、うずまきで何周も）</summary>
        public static Drawing Spiral(int turns = 6, float radius = 0.4f)
        {
            var pts = new List<Vector2>();
            int n = turns * 36;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = t * turns * Mathf.PI * 2f;
                float r = radius * (0.25f + 0.75f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 1.5f)));
                pts.Add(new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r * 0.9f));
            }
            return new Drawing(new List<Stroke> { Densify(pts, 0.056f) });
        }

        public static Stroke Line(Vector2 a, Vector2 b, float width = 0.056f) => Densify(new List<Vector2> { a, b }, width);

        public static Stroke Densify(List<Vector2> pts, float width, int color = 0)
        {
            var sb = new StrokeBuilder(color, width);
            foreach (var p in pts) sb.Add(p);
            return sb.Build();
        }
    }
}
