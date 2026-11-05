using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 書く画面の絵（CPU で描いて Texture2D に入れる）。
    /// 下じき（紙・マス目・うすいお手本）を作っておき、その上に線をかさねる。
    /// 座標はマス目の 0〜1（y は下向き）。Pixels はテクスチャの順（0 行目が下）。
    /// </summary>
    public sealed class CanvasRaster
    {
        public readonly int Size;
        public readonly Color32[] Pixels;
        readonly Color32[] _base;

        public static readonly Color32 Paper = new Color32(0xff, 0xfd, 0xf6, 0xff);
        public static readonly Color32 GuideColor = new Color32(0xff, 0xb4, 0xb4, 0xff);
        public static readonly Color32 TemplateFill = new Color32(0xb9, 0xc6, 0xdc, 0xff);
        public static readonly Color32 TemplateEdge = new Color32(0x8e, 0x9f, 0xbd, 0xff);

        // アルファベットの 4 本線（tools/make_glyphs.py の LATIN_* とそろえる）
        public static readonly float[] LatinLines = { 0.18f, 0.335f, 0.78f, 0.975f };

        public CanvasRaster(int size)
        {
            Size = size;
            Pixels = new Color32[size * size];
            _base = new Color32[size * size];
            BuildBase(null, false, 0f);
        }

        /// <summary>下じきを作る（紙・マス目・お手本）。お手本は glyph が null ならなし</summary>
        public void BuildBase(Glyph glyph, bool latinGuide, float templateAlpha)
        {
            for (int i = 0; i < _base.Length; i++) _base[i] = Paper;
            if (latinGuide)
            {
                for (int k = 0; k < LatinLines.Length; k++)
                    HLine(LatinLines[k], k == 2 ? 3f : 1.6f, k == 2 ? new Color32(0xff, 0x8f, 0x8f, 0xff) : GuideColor, k == 1 || k == 3);
            }
            else
            {
                HLine(0.5f, 2f, GuideColor, true);
                VLine(0.5f, 2f, GuideColor, true);
            }
            if (glyph != null && templateAlpha > 0.001f)
            {
                var cov = GlyphLibrary.Rasterize(glyph.Contours, Size, 4);
                for (int y = 0; y < Size; y++)
                {
                    int src = y * Size;
                    int dst = (Size - 1 - y) * Size;
                    for (int x = 0; x < Size; x++)
                    {
                        float c = cov[src + x];
                        if (c <= 0.001f) continue;
                        float edge = Mathf.Clamp01(c * (1f - c) * 4f);
                        var col = Color32.Lerp(TemplateFill, TemplateEdge, edge);
                        _base[dst + x] = Color32.Lerp(_base[dst + x], col, c * templateAlpha);
                    }
                }
            }
            ResetToBase();
        }

        void HLine(float v, float widthPx, Color32 col, bool dashed)
        {
            float cy = v * Size;
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - widthPx)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(cy + widthPx));
            float dash = Size / 40f;
            for (int y = y0; y <= y1; y++)
            {
                float a = Mathf.Clamp01(widthPx * 0.5f + 0.5f - Mathf.Abs(y + 0.5f - cy));
                if (a <= 0) continue;
                int row = (Size - 1 - y) * Size;
                for (int x = 0; x < Size; x++)
                {
                    if (dashed && ((int)(x / dash) & 1) == 1) continue;
                    _base[row + x] = Color32.Lerp(_base[row + x], col, a);
                }
            }
        }

        void VLine(float u, float widthPx, Color32 col, bool dashed)
        {
            float cx = u * Size;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - widthPx)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(cx + widthPx));
            float dash = Size / 40f;
            for (int y = 0; y < Size; y++)
            {
                if (dashed && ((int)(y / dash) & 1) == 1) continue;
                int row = (Size - 1 - y) * Size;
                for (int x = x0; x <= x1; x++)
                {
                    float a = Mathf.Clamp01(widthPx * 0.5f + 0.5f - Mathf.Abs(x + 0.5f - cx));
                    if (a > 0) _base[row + x] = Color32.Lerp(_base[row + x], col, a);
                }
            }
        }

        public void ResetToBase()
        {
            System.Array.Copy(_base, Pixels, Pixels.Length);
        }

        public void Redraw(Drawing d)
        {
            ResetToBase();
            if (d == null) return;
            foreach (var s in d.Strokes) DrawStroke(s, 0);
        }

        /// <summary>線を描く。from より前の点までは描いてあるとき、続きだけを描く</summary>
        public void DrawStroke(Stroke s, int from)
        {
            DrawPoints(s.Points, s.Width, i => s.ColorAtPoint(i), from);
        }

        public void DrawPoints(System.Collections.Generic.IReadOnlyList<Vector2> pts, float width, System.Func<int, Color32> color, int from)
        {
            float r = width * 0.5f * Size;
            if (pts.Count == 0) return;
            if (pts.Count == 1)
            {
                if (from <= 0) Segment(pts[0], pts[0], r, color(0), color(0));
                return;
            }
            for (int i = Mathf.Max(1, from); i < pts.Count; i++)
                Segment(pts[i - 1], pts[i], r, color(i - 1), color(i));
        }

        /// <summary>丸いはしの線分（ふちはなめらかに）</summary>
        public void Segment(Vector2 a, Vector2 b, float r, Color32 ca, Color32 cb)
        {
            float ax = a.x * Size, ay = a.y * Size, bx = b.x * Size, by = b.y * Size;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 1));
            int x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 1));
            int y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 1));
            float dx = bx - ax, dy = by - ay;
            float l2 = dx * dx + dy * dy;
            bool same = ca.r == cb.r && ca.g == cb.g && ca.b == cb.b;
            for (int y = y0; y <= y1; y++)
            {
                float py = y + 0.5f;
                int row = (Size - 1 - y) * Size;
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f;
                    float t = l2 < 1e-6f ? 0f : Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2);
                    float qx = ax + dx * t - px, qy = ay + dy * t - py;
                    float d = Mathf.Sqrt(qx * qx + qy * qy);
                    float alpha = r + 0.5f - d;
                    if (alpha <= 0f) continue;
                    if (alpha > 1f) alpha = 1f;
                    var c = same ? ca : Color32.Lerp(ca, cb, t);
                    int i = row + x;
                    Pixels[i] = alpha >= 1f ? c : Color32.Lerp(Pixels[i], c, alpha);
                }
            }
        }
    }
}
