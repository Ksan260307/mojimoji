using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// お手本の「線のまん中」（細線化したマス）を、つながった折れ線にする。
    /// デモ（?demo）の もじっこ や、テストの「じょうずに書いた文字」を作るのに使う。
    /// はし（となりが 1 つ）と、わかれ道（となりが 3 つ以上）から歩きはじめ、つぎの はし・わかれ道 まで たどる。
    /// </summary>
    public static class SkeletonTracer
    {
        static readonly Vector2Int[] N8 =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1),
        };

        public static List<List<Vector2>> Trace(SimilarityScorer.Template t, int minPixels = 3)
        {
            int n = SimilarityScorer.Grid;
            var on = t.Skeleton;
            bool On(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < n && p.y < n && on[p.y * n + p.x];
            int Degree(Vector2Int p)
            {
                int d = 0;
                foreach (var o in N8) if (On(p + o)) d++;
                return d;
            }
            var usedEdge = new HashSet<long>();
            long Key(Vector2Int a, Vector2Int b)
            {
                int ia = a.y * n + a.x, ib = b.y * n + b.x;
                return ia < ib ? ((long)ia << 32) | (uint)ib : ((long)ib << 32) | (uint)ia;
            }
            var paths = new List<List<Vector2Int>>();
            var starts = new List<Vector2Int>();
            foreach (var p in t.SkeletonPixels)
                if (Degree(p) != 2) starts.Add(p);
            // はしも わかれ道もない「わ」（〇）は、どこからでも
            starts.AddRange(t.SkeletonPixels);
            foreach (var s in starts)
            {
                foreach (var o in N8)
                {
                    var next = s + o;
                    if (!On(next) || usedEdge.Contains(Key(s, next))) continue;
                    var path = new List<Vector2Int> { s };
                    var prev = s;
                    var cur = next;
                    usedEdge.Add(Key(prev, cur));
                    while (true)
                    {
                        path.Add(cur);
                        if (Degree(cur) != 2 && cur != s) break;
                        Vector2Int? step = null;
                        // まっすぐ（上下左右）を さきに
                        foreach (var o2 in N8)
                        {
                            var c = cur + o2;
                            if (!On(c) || c == prev || usedEdge.Contains(Key(cur, c))) continue;
                            step = c;
                            break;
                        }
                        if (step == null) break;
                        usedEdge.Add(Key(cur, step.Value));
                        prev = cur;
                        cur = step.Value;
                        if (cur == s)
                        {
                            path.Add(cur);
                            break;
                        }
                    }
                    if (path.Count >= minPixels) paths.Add(path);
                }
            }
            var result = new List<List<Vector2>>();
            foreach (var p in paths)
            {
                var pts = new List<Vector2>();
                foreach (var q in p) pts.Add(new Vector2((q.x + 0.5f) / n, (q.y + 0.5f) / n));
                result.Add(pts);
            }
            return result;
        }

        /// <summary>お手本をなぞった Drawing（色はたね、太さは ふつう）</summary>
        public static Drawing IdealDrawing(string ch, int color, float width = 0.056f)
        {
            var t = SimilarityScorer.TemplateFor(ch);
            if (t == null) return Drawing.Empty;
            var strokes = new List<Stroke>();
            foreach (var path in Trace(t))
            {
                var b = new StrokeBuilder(color, width);
                foreach (var p in path) b.Add(p);
                if (b.Points.Count > 0) strokes.Add(b.Build());
            }
            return new Drawing(strokes);
        }
    }
}
