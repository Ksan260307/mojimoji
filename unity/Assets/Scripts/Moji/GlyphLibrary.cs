using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>お手本の 1 文字（輪郭の折れ線。座標はマス目の 0〜1、y は下向き）</summary>
    public sealed class Glyph
    {
        public readonly string Char;
        public readonly List<Vector2[]> Contours;

        public Glyph(string ch, List<Vector2[]> contours)
        {
            Char = ch;
            Contours = contours;
        }

        public Rect Bounds()
        {
            Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
            foreach (var c in Contours)
                foreach (var p in c)
                {
                    lo = Vector2.Min(lo, p);
                    hi = Vector2.Max(hi, p);
                }
            return lo.x > hi.x ? Rect.zero : Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }
    }

    /// <summary>
    /// お手本の形（Resources/Moji/glyphs.bytes。tools/make_glyphs.py が Noto Sans JP から作る）。
    /// 輪郭をぬりつぶして、お手本の絵と、近似率の計算に使う。
    /// </summary>
    public static class GlyphLibrary
    {
        static Dictionary<string, Glyph> _glyphs;
        const float Fixed = 16384f;

        public static void EnsureLoaded()
        {
            if (_glyphs != null) return;
            var ta = Resources.Load<TextAsset>("Moji/glyphs");
            if (ta == null) throw new InvalidOperationException("Resources/Moji/glyphs.bytes がありません（tools/make_glyphs.py）");
            _glyphs = Decode(ta.bytes);
        }

        public static int Count
        {
            get { EnsureLoaded(); return _glyphs.Count; }
        }

        public static Glyph Get(string ch)
        {
            EnsureLoaded();
            return ch != null && _glyphs.TryGetValue(ch, out var g) ? g : null;
        }

        public static Dictionary<string, Glyph> Decode(byte[] data)
        {
            if (data.Length < 8 || data[0] != 'M' || data[1] != 'O' || data[2] != 'J' || data[3] != 'G')
                throw new FormatException("glyphs.bytes の形がちがいます");
            int off = 4;
            int ver = ReadU16(data, ref off);
            if (ver != 1) throw new FormatException("glyphs.bytes の版がちがいます: " + ver);
            int count = ReadU16(data, ref off);
            var map = new Dictionary<string, Glyph>(count);
            for (int g = 0; g < count; g++)
            {
                int cp = (int)ReadU32(data, ref off);
                int nc = ReadU16(data, ref off);
                var contours = new List<Vector2[]>(nc);
                for (int c = 0; c < nc; c++)
                {
                    int n = ReadU16(data, ref off);
                    var pts = new Vector2[n];
                    for (int i = 0; i < n; i++)
                    {
                        short u = (short)ReadU16(data, ref off);
                        short v = (short)ReadU16(data, ref off);
                        pts[i] = new Vector2(u / Fixed, v / Fixed);
                    }
                    contours.Add(pts);
                }
                string ch = char.ConvertFromUtf32(cp);
                map[ch] = new Glyph(ch, contours);
            }
            return map;
        }

        static int ReadU16(byte[] d, ref int off)
        {
            int v = d[off] | (d[off + 1] << 8);
            off += 2;
            return v;
        }

        static uint ReadU32(byte[] d, ref int off)
        {
            uint v = (uint)(d[off] | (d[off + 1] << 8) | (d[off + 2] << 16) | (d[off + 3] << 24));
            off += 4;
            return v;
        }

        /// <summary>
        /// 輪郭をぬりつぶす（ゼロでない巻き数）。size × size のおおいかた（0〜1）を返す。行は上から（y 下向き）。
        /// 横は端の割合を計算し、たては sub 本の線でサンプルする（なめらかな縁）。
        /// </summary>
        public static float[] Rasterize(IReadOnlyList<Vector2[]> contours, int size, int sub = 4)
        {
            var cov = new float[size * size];
            var xs = new List<(float x, int dir)>(64);
            float w = 1f / sub;
            for (int py = 0; py < size; py++)
            {
                for (int s = 0; s < sub; s++)
                {
                    float y = (py + (s + 0.5f) / sub) / size;
                    xs.Clear();
                    foreach (var c in contours)
                    {
                        int n = c.Length;
                        for (int i = 0; i < n; i++)
                        {
                            var a = c[i];
                            var b = c[(i + 1) % n];
                            if ((a.y <= y && b.y > y) || (b.y <= y && a.y > y))
                            {
                                float t = (y - a.y) / (b.y - a.y);
                                xs.Add((a.x + t * (b.x - a.x), b.y > a.y ? 1 : -1));
                            }
                        }
                    }
                    if (xs.Count < 2) continue;
                    xs.Sort((p, q) => p.x.CompareTo(q.x));
                    int wind = 0;
                    float start = 0;
                    int row = py * size;
                    foreach (var (x, dir) in xs)
                    {
                        int before = wind;
                        wind += dir;
                        if (before == 0 && wind != 0) start = x;
                        else if (before != 0 && wind == 0) AddSpan(cov, row, size, start * size, x * size, w);
                    }
                }
            }
            for (int i = 0; i < cov.Length; i++) if (cov[i] > 1f) cov[i] = 1f;
            return cov;
        }

        static void AddSpan(float[] cov, int row, int size, float x0, float x1, float w)
        {
            if (x1 <= 0 || x0 >= size || x1 <= x0) return;
            x0 = Mathf.Max(0, x0);
            x1 = Mathf.Min(size, x1);
            int i0 = (int)x0, i1 = (int)x1;
            if (i0 == i1)
            {
                cov[row + Mathf.Min(i0, size - 1)] += (x1 - x0) * w;
                return;
            }
            cov[row + i0] += (i0 + 1 - x0) * w;
            for (int i = i0 + 1; i < i1; i++) cov[row + i] += w;
            if (i1 < size) cov[row + i1] += (x1 - i1) * w;
        }
    }
}
