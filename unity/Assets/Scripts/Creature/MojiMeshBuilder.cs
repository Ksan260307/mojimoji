using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mojimoji
{
    /// <summary>もじっこ の体の形と、部品（目・口・手・足）をつける場所</summary>
    public sealed class MojiShape
    {
        public Mesh Mesh;
        public Bounds Bounds;
        public float Height;
        public Vector3 EyeL, EyeR, Mouth, CheekL, CheekR, HandL, HandR, FootL, FootR, Top;
        /// <summary>体のまん中（ころがる・まわるときの中心）</summary>
        public Vector3 Center;
    }

    /// <summary>
    /// 書いた線から、もじっこ の体（ぷっくりしたチューブ）を作る。
    ///  - マス目（0〜1）を高さ Size（1 m）の正方形にして、文字を正面（+z）から読めるように置く
    ///    （正面から見ると、右は -x になるので、x = (0.5 - u) × Size）
    ///  - 線は Chaikin でなめらかにして、太さにあわせた丸いチューブにする。はしは半球
    ///  - 色は頂点カラー（にじいろの線は、線の長さにそって色がかわる）
    ///  - いちばん下の線が足の高さ（FootLift）にくるように、もちあげる
    /// </summary>
    public static class MojiMeshBuilder
    {
        public const float Size = 1.0f;
        public const float GroundLift = 0.005f;
        const int Sides = 10;
        const int CapRings = 3;

        public static float RadiusFor(float penWidth) => Mathf.Clamp(penWidth * 0.62f * Size, 0.03f * Size, 0.058f * Size);

        public static MojiShape Build(Drawing d, string name = "Moji")
        {
            var verts = new List<Vector3>(4096);
            var norms = new List<Vector3>(4096);
            var cols = new List<Color32>(4096);
            var tris = new List<int>(8192);
            float maxR = 0.03f;

            // 線をなめらかにして、3D の点にする
            var paths = new List<(List<Vector3> p, List<Color32> c, float r)>();
            foreach (var s in d.Strokes)
            {
                if (s.Points.Length == 0) continue;
                float r = RadiusFor(s.Width);
                maxR = Mathf.Max(maxR, r);
                var (pts, arc) = Smooth(s);
                var p3 = new List<Vector3>(pts.Count);
                var c3 = new List<Color32>(pts.Count);
                for (int i = 0; i < pts.Count; i++)
                {
                    p3.Add(ToLocal(pts[i]));
                    c3.Add(PenPalette.ColorAt(s.Color, arc[i]));
                }
                paths.Add((p3, c3, r));
            }
            if (paths.Count == 0)
            {
                // なにもない（ありえないが、こわれないように）：小さな玉
                paths.Add((new List<Vector3> { new Vector3(0, 0.5f, 0) }, new List<Color32> { PenPalette.Colors[0] }, 0.08f));
            }

            // いちばん下を足の高さに
            float minY = float.MaxValue;
            foreach (var (p, c, r) in paths)
                foreach (var q in p) minY = Mathf.Min(minY, q.y - r);
            float lift = GroundLift - minY;
            foreach (var (p, c, r) in paths)
                for (int i = 0; i < p.Count; i++) p[i] += new Vector3(0, lift, 0);

            foreach (var (p, c, r) in paths)
            {
                if (p.Count == 1 || PathLength(p) < r * 0.6f)
                    AddSphere(verts, norms, cols, tris, p[0], r * 1.15f, c[0]);
                else
                    AddTube(verts, norms, cols, tris, p, c, r);
            }

            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(3, norms);
            mesh.RecalculateBounds();

            var b = mesh.bounds;
            return new MojiShape
            {
                Mesh = mesh,
                Bounds = b,
                Height = b.max.y,
                Center = new Vector3(b.center.x, b.center.y, 0),
                Top = new Vector3(b.center.x, b.max.y + 0.01f, 0),
            };
        }

        public static Vector3 ToLocal(Vector2 uv) => new Vector3((0.5f - uv.x) * Size, (1f - uv.y) * Size, 0f);

        static float PathLength(List<Vector3> p)
        {
            float l = 0;
            for (int i = 1; i < p.Count; i++) l += Vector3.Distance(p[i - 1], p[i]);
            return l;
        }

        /// <summary>点をへらしてから Chaikin で 2 回なめらかに（はしの点はのこす）。arc は色用</summary>
        static (List<Vector2>, List<float>) Smooth(Stroke s)
        {
            var src = new List<Vector2>();
            var arc = new List<float>();
            const float step = 0.012f;
            src.Add(s.Points[0]);
            arc.Add(s.Arc[0]);
            for (int i = 1; i < s.Points.Length; i++)
            {
                if (Vector2.Distance(src[src.Count - 1], s.Points[i]) >= step || i == s.Points.Length - 1)
                {
                    src.Add(s.Points[i]);
                    arc.Add(s.Arc[i]);
                }
            }
            for (int iter = 0; iter < 2 && src.Count > 2; iter++)
            {
                var np = new List<Vector2> { src[0] };
                var na = new List<float> { arc[0] };
                for (int i = 0; i < src.Count - 1; i++)
                {
                    np.Add(Vector2.Lerp(src[i], src[i + 1], 0.25f));
                    na.Add(Mathf.Lerp(arc[i], arc[i + 1], 0.25f));
                    np.Add(Vector2.Lerp(src[i], src[i + 1], 0.75f));
                    na.Add(Mathf.Lerp(arc[i], arc[i + 1], 0.75f));
                }
                np.Add(src[src.Count - 1]);
                na.Add(arc[arc.Count - 1]);
                src = np;
                arc = na;
            }
            return (src, arc);
        }

        static void AddSphere(List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> t, Vector3 center, float r, Color32 col)
        {
            int rings = 8;
            int baseIndex = v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float th = Mathf.PI * i / rings;
                for (int j = 0; j <= Sides; j++)
                {
                    float ph = 2 * Mathf.PI * j / Sides;
                    var dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    v.Add(center + dir * r);
                    n.Add(dir);
                    c.Add(col);
                }
            }
            int row = Sides + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = baseIndex + i * row + j, b = a + 1, cc = a + row, dd = cc + 1;
                    t.Add(a); t.Add(b); t.Add(cc);
                    t.Add(b); t.Add(dd); t.Add(cc);
                }
        }

        /// <summary>丸いチューブ（はしは半球）</summary>
        static void AddTube(List<Vector3> v, List<Vector3> n, List<Color32> c, List<int> t, List<Vector3> pts, List<Color32> cols, float r)
        {
            // チューブの中心線を、半径にあわせた間かくでとりなおす
            var path = new List<Vector3>();
            var pc = new List<Color32>();
            float spacing = r * 0.75f;
            path.Add(pts[0]);
            pc.Add(cols[0]);
            float carry = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1];
                var b = pts[i];
                float seg = Vector3.Distance(a, b);
                float pos = spacing - carry;
                while (pos <= seg)
                {
                    float k = pos / seg;
                    path.Add(Vector3.Lerp(a, b, k));
                    pc.Add(Color32.Lerp(cols[i - 1], cols[i], k));
                    pos += spacing;
                }
                carry = seg - (pos - spacing);
            }
            if (Vector3.Distance(path[path.Count - 1], pts[pts.Count - 1]) > spacing * 0.3f)
            {
                path.Add(pts[pts.Count - 1]);
                pc.Add(cols[cols.Count - 1]);
            }
            else
            {
                path[path.Count - 1] = pts[pts.Count - 1];
            }
            if (path.Count < 2)
            {
                AddSphere(v, n, c, t, pts[0], r * 1.15f, cols[0]);
                return;
            }

            int count = path.Count;
            var tangents = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var d = path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)];
                tangents[i] = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.up;
            }
            // 線はすべて正面の平面（z = 0）にあるので、断面の基準は z 軸（ねじれない）
            var rings = new List<(Vector3 center, Vector3 tan, float radius, Color32 col)>();
            for (int k = CapRings; k >= 1; k--)
            {
                float a = 0.5f * Mathf.PI * k / (CapRings + 1);
                rings.Add((path[0] - tangents[0] * (r * Mathf.Sin(a)), tangents[0], r * Mathf.Cos(a), pc[0]));
            }
            for (int i = 0; i < count; i++) rings.Add((path[i], tangents[i], r, pc[i]));
            for (int k = 1; k <= CapRings; k++)
            {
                float a = 0.5f * Mathf.PI * k / (CapRings + 1);
                rings.Add((path[count - 1] + tangents[count - 1] * (r * Mathf.Sin(a)), tangents[count - 1], r * Mathf.Cos(a), pc[count - 1]));
            }

            int row = Sides + 1;
            // 先の点（極）
            int tip0 = v.Count;
            v.Add(path[0] - tangents[0] * r);
            n.Add(-tangents[0]);
            c.Add(pc[0]);
            int ringStart = v.Count;
            foreach (var (center, tan, radius, col) in rings)
            {
                var side = Vector3.Cross(Vector3.forward, tan);
                if (side.sqrMagnitude < 1e-8f) side = Vector3.right;
                side.Normalize();
                var up = Vector3.forward;
                for (int j = 0; j <= Sides; j++)
                {
                    float ph = 2 * Mathf.PI * j / Sides;
                    var dir = side * Mathf.Cos(ph) + up * Mathf.Sin(ph);
                    v.Add(center + dir * radius);
                    c.Add(col);
                    n.Add(dir);
                }
            }
            int tip1 = v.Count;
            v.Add(path[count - 1] + tangents[count - 1] * r);
            n.Add(tangents[count - 1]);
            c.Add(pc[count - 1]);

            // 端の法線を、半球の向きに
            for (int ri = 0; ri < rings.Count; ri++)
            {
                var (center, tan, radius, col) = rings[ri];
                Vector3 sphereCenter = ri < CapRings ? path[0] : (ri >= rings.Count - CapRings ? path[count - 1] : center);
                if (ri < CapRings || ri >= rings.Count - CapRings)
                    for (int j = 0; j <= Sides; j++)
                    {
                        int idx = ringStart + ri * row + j;
                        n[idx] = (v[idx] - sphereCenter).normalized;
                    }
            }

            int ringCount = rings.Count;
            for (int j = 0; j < Sides; j++)
            {
                t.Add(tip0);
                t.Add(ringStart + j + 1);
                t.Add(ringStart + j);
            }
            for (int ri = 0; ri < ringCount - 1; ri++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = ringStart + ri * row + j, b = a + 1, cc = a + row, dd = cc + 1;
                    t.Add(a); t.Add(b); t.Add(cc);
                    t.Add(b); t.Add(dd); t.Add(cc);
                }
            int last = ringStart + (ringCount - 1) * row;
            for (int j = 0; j < Sides; j++)
            {
                t.Add(tip1);
                t.Add(last + j);
                t.Add(last + j + 1);
            }
        }
    }
}
