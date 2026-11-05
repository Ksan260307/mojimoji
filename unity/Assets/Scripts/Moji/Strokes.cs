using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>ペンの色と太さ。色は、小さな子が見分けやすい 10 色 + にじいろ。</summary>
    public static class PenPalette
    {
        public static readonly Color32[] Colors =
        {
            new Color32(0x3a, 0x34, 0x40, 0xff), // くろ
            new Color32(0xff, 0x4d, 0x4d, 0xff), // あか
            new Color32(0xff, 0x96, 0x2e, 0xff), // だいだい
            new Color32(0xff, 0xd0, 0x2e, 0xff), // きいろ
            new Color32(0x3f, 0xc4, 0x5e, 0xff), // みどり
            new Color32(0x36, 0xb8, 0xff, 0xff), // みずいろ
            new Color32(0x3d, 0x63, 0xff, 0xff), // あお
            new Color32(0xa2, 0x5a, 0xff, 0xff), // むらさき
            new Color32(0xff, 0x6f, 0xc3, 0xff), // ピンク
            new Color32(0x9b, 0x66, 0x3e, 0xff), // ちゃいろ
        };

        public static readonly string[] Names = { "くろ", "あか", "だいだい", "きいろ", "みどり", "みずいろ", "あお", "むらさき", "ピンク", "ちゃいろ", "にじいろ" };

        /// <summary>にじいろ（線の長さにそって色がかわる）</summary>
        public const int Rainbow = 10;
        public const int Count = 11;

        /// <summary>太さ（マスのはばに対する、線のはば）</summary>
        public static readonly float[] Widths = { 0.036f, 0.056f, 0.084f };
        public const int DefaultWidth = 1;

        public static Color32 ColorAt(int colorIndex, float arcLength)
        {
            if (colorIndex == Rainbow)
            {
                float h = Mathf.Repeat(arcLength * 1.6f, 1f);
                var c = Color.HSVToRGB(h, 0.72f, 1f);
                return c;
            }
            return Colors[Mathf.Clamp(colorIndex, 0, Colors.Length - 1)];
        }
    }

    /// <summary>1 本の線（書き終わったら変えない）。座標はマス目の 0〜1（左上が 0,0、y は下向き）。</summary>
    public sealed class Stroke
    {
        public readonly int Color;
        public readonly float Width;
        public readonly Vector2[] Points;
        /// <summary>にじいろの色を決める、線のはじめからの長さ（Points と同じ数）</summary>
        public readonly float[] Arc;

        public Stroke(int color, float width, IList<Vector2> points, float arcStart = 0f)
        {
            Color = color;
            Width = width;
            Points = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++) Points[i] = points[i];
            Arc = new float[Points.Length];
            float s = arcStart;
            for (int i = 0; i < Points.Length; i++)
            {
                if (i > 0) s += Vector2.Distance(Points[i - 1], Points[i]);
                Arc[i] = s;
            }
        }

        Stroke(int color, float width, Vector2[] pts, float[] arc)
        {
            Color = color;
            Width = width;
            Points = pts;
            Arc = arc;
        }

        public float Length => Arc.Length > 0 ? Arc[Arc.Length - 1] - Arc[0] : 0f;
        public bool IsDot => Points.Length <= 1 || Length < Width * 0.5f;

        public Color32 ColorAtPoint(int i) => PenPalette.ColorAt(Color, Arc[Mathf.Clamp(i, 0, Arc.Length - 1)]);

        public Stroke Slice(int from, int toExclusive)
        {
            int n = toExclusive - from;
            var pts = new Vector2[n];
            var arc = new float[n];
            Array.Copy(Points, from, pts, 0, n);
            Array.Copy(Arc, from, arc, 0, n);
            return new Stroke(Color, Width, pts, arc);
        }

        /// <summary>点を写した線（がったいのときの配置がえ）。太さも scale にあわせる</summary>
        public Stroke Transformed(Func<Vector2, Vector2> map, float widthScale)
        {
            var pts = new Vector2[Points.Length];
            for (int i = 0; i < pts.Length; i++) pts[i] = map(Points[i]);
            return new Stroke(Color, Width * widthScale, pts, (float[])Arc.Clone());
        }

        public Rect Bounds()
        {
            if (Points.Length == 0) return Rect.zero;
            Vector2 lo = Points[0], hi = Points[0];
            foreach (var p in Points)
            {
                lo = Vector2.Min(lo, p);
                hi = Vector2.Max(hi, p);
            }
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }

    /// <summary>書いているとちゅうの線。点のあいだがあきすぎないように、間をうめる。</summary>
    public sealed class StrokeBuilder
    {
        public const float MaxSpacing = 0.006f;
        public const float MinSpacing = 0.0025f;

        public readonly int Color;
        public readonly float Width;
        public readonly List<Vector2> Points = new List<Vector2>();

        public StrokeBuilder(int color, float width)
        {
            Color = color;
            Width = width;
        }

        /// <summary>点を足す。足した点の数を返す（間をうめた点もふくむ）</summary>
        public int Add(Vector2 p)
        {
            p = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
            if (Points.Count == 0)
            {
                Points.Add(p);
                return 1;
            }
            var last = Points[Points.Count - 1];
            float d = Vector2.Distance(last, p);
            if (d < MinSpacing) return 0;
            int n = Mathf.CeilToInt(d / MaxSpacing);
            for (int i = 1; i <= n; i++) Points.Add(Vector2.Lerp(last, p, i / (float)n));
            return n;
        }

        public Stroke Build() => new Stroke(Color, Width, Points);
    }

    /// <summary>書いた文字ぜんたい（線のならび）。変えるときは新しい Drawing を作る（アンドゥのため）。</summary>
    public sealed class Drawing
    {
        public static readonly Drawing Empty = new Drawing(Array.Empty<Stroke>());

        public readonly IReadOnlyList<Stroke> Strokes;

        public Drawing(IReadOnlyList<Stroke> strokes)
        {
            Strokes = strokes;
        }

        public bool IsEmpty => Strokes.Count == 0;

        public int PointCount
        {
            get
            {
                int n = 0;
                foreach (var s in Strokes) n += s.Points.Length;
                return n;
            }
        }

        public float TotalLength
        {
            get
            {
                float n = 0;
                foreach (var s in Strokes) n += s.Length;
                return n;
            }
        }

        public Drawing With(Stroke s)
        {
            var list = new List<Stroke>(Strokes) { s };
            return new Drawing(list);
        }

        /// <summary>
        /// 消しゴム：path（消しゴムが通った点）から radius 以内の点を消し、線を切りわける。
        /// 消すものがなければ、同じ Drawing を返す。
        /// </summary>
        public Drawing Erase(IReadOnlyList<Vector2> path, float radius)
        {
            if (path == null || path.Count == 0) return this;
            var result = new List<Stroke>();
            bool changed = false;
            foreach (var s in Strokes)
            {
                float r = radius + s.Width * 0.35f;
                float r2 = r * r;
                int runStart = -1;
                bool any = false;
                for (int i = 0; i <= s.Points.Length; i++)
                {
                    bool erased = i < s.Points.Length && NearPath(s.Points[i], path, r2);
                    bool end = i == s.Points.Length;
                    if (erased) any = true;
                    if (!erased && !end)
                    {
                        if (runStart < 0) runStart = i;
                        continue;
                    }
                    if (runStart >= 0)
                    {
                        result.Add(runStart == 0 && i == s.Points.Length ? s : s.Slice(runStart, i));
                        runStart = -1;
                    }
                }
                if (any) changed = true;
            }
            return changed ? new Drawing(result) : this;
        }

        static bool NearPath(Vector2 p, IReadOnlyList<Vector2> path, float r2)
        {
            if (path.Count == 1) return (p - path[0]).sqrMagnitude <= r2;
            for (int i = 0; i < path.Count - 1; i++)
                if (SegDist2(p, path[i], path[i + 1]) <= r2) return true;
            return false;
        }

        public static float SegDist2(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float l2 = ab.sqrMagnitude;
            float t = l2 < 1e-12f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
            return (a + ab * t - p).sqrMagnitude;
        }

        public Rect Bounds()
        {
            bool first = true;
            Rect r = Rect.zero;
            foreach (var s in Strokes)
            {
                if (s.Points.Length == 0) continue;
                var b = s.Bounds();
                if (first) { r = b; first = false; }
                else r = Rect.MinMaxRect(Mathf.Min(r.xMin, b.xMin), Mathf.Min(r.yMin, b.yMin), Mathf.Max(r.xMax, b.xMax), Mathf.Max(r.yMax, b.yMax));
            }
            return r;
        }
    }

    /// <summary>アンドゥ・リドゥ（書いた文字の状態をならべておく）。</summary>
    public sealed class DrawingHistory
    {
        public const int MaxSteps = 80;
        readonly List<Drawing> _states = new List<Drawing> { Drawing.Empty };
        int _index;

        public Drawing Current => _states[_index];
        public bool CanUndo => _index > 0;
        public bool CanRedo => _index < _states.Count - 1;

        public void Push(Drawing d)
        {
            if (ReferenceEquals(d, Current)) return;
            if (_index < _states.Count - 1) _states.RemoveRange(_index + 1, _states.Count - _index - 1);
            _states.Add(d);
            if (_states.Count > MaxSteps)
                _states.RemoveAt(0);
            _index = _states.Count - 1;
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            _index--;
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo) return false;
            _index++;
            return true;
        }

        public void Reset(Drawing d = null)
        {
            _states.Clear();
            _states.Add(d ?? Drawing.Empty);
            _index = 0;
        }
    }

    /// <summary>保存用の線（座標は 0〜4095 の整数にして、点をへらす）</summary>
    [Serializable]
    public class StrokeSave
    {
        public int c;
        public int w;
        public float a;
        public int[] q;

        const float Q = 4095f;

        public static StrokeSave From(Stroke s, float simplifyTolerance = 0.0012f)
        {
            var keep = Simplify(s.Points, simplifyTolerance);
            var q = new int[keep.Count * 2];
            for (int i = 0; i < keep.Count; i++)
            {
                q[i * 2] = Mathf.RoundToInt(Mathf.Clamp(keep[i].x, -1f, 2f) * Q);
                q[i * 2 + 1] = Mathf.RoundToInt(Mathf.Clamp(keep[i].y, -1f, 2f) * Q);
            }
            return new StrokeSave { c = s.Color, w = Mathf.RoundToInt(s.Width * 10000f), a = s.Arc.Length > 0 ? s.Arc[0] : 0f, q = q };
        }

        public Stroke ToStroke()
        {
            int n = q != null ? q.Length / 2 : 0;
            var pts = new List<Vector2>(n);
            for (int i = 0; i < n; i++) pts.Add(new Vector2(q[i * 2] / Q, q[i * 2 + 1] / Q));
            return new Stroke(c, w / 10000f, pts, a);
        }

        /// <summary>Ramer–Douglas–Peucker でほぼまっすぐな点をへらす（はしの点はのこす）</summary>
        public static List<Vector2> Simplify(IReadOnlyList<Vector2> pts, float tol)
        {
            var keep = new bool[pts.Count];
            if (pts.Count > 0) keep[0] = true;
            if (pts.Count > 1) keep[pts.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            if (pts.Count > 2) stack.Push((0, pts.Count - 1));
            float tol2 = tol * tol;
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                float best = -1;
                int idx = -1;
                for (int i = a + 1; i < b; i++)
                {
                    float d = Drawing.SegDist2(pts[i], pts[a], pts[b]);
                    if (d > best) { best = d; idx = i; }
                }
                if (idx >= 0 && best > tol2)
                {
                    keep[idx] = true;
                    stack.Push((a, idx));
                    stack.Push((idx, b));
                }
            }
            var outp = new List<Vector2>();
            for (int i = 0; i < pts.Count; i++)
                if (keep[i]) outp.Add(pts[i]);
            return outp;
        }
    }
}
