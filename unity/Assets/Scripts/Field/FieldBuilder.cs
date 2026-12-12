using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 配置ファイル（FieldLayoutData）と Blender のモデル（MojiAssets）から、フィールドを組み立てる。
    ///  - 置く物（props）・さく（fenceRadius の円に fenceKit をならべ、gateAngle に gateKit。fenceKit が "" なら さくなし）
    ///  - ちらす物（scatter：草・花・木。combine の物は 1 つのメッシュにまとめて軽く。海・小川の中には 置かない）
    ///  - 地面（名前が _Ground の物）には 当たり判定をつけて、外の丘に 木を のせる
    ///  - 雲・風車の羽根
    /// </summary>
    public static class FieldBuilder
    {
        // 風車の羽根の軸（Windmill のローカル座標。blender/scripts/build_ranch_kit.py の make_windmill と合わせる）
        static readonly Vector3 WindmillHub = new Vector3(0f, 6.6f, 1.45f);

        public static Field Build(FieldLayoutData layout, MojiAssets assets, Transform parent)
        {
            var root = new GameObject("Field_" + layout.id);
            root.transform.SetParent(parent, false);
            var field = root.AddComponent<Field>();
            field.Layout = layout;
            foreach (var p in layout.pois) field.Pois.Add(p);

            foreach (var p in layout.props) PlaceProp(field, assets, p, root.transform);
            BuildFence(field, assets, root.transform);
            Physics.SyncTransforms();
            foreach (var s in layout.scatter) Scatter(field, assets, s, root.transform);
            BuildClouds(field, assets, root.transform);
            if (layout.env != null && !string.IsNullOrEmpty(layout.env.particles) && layout.env.particleRate > 0)
                FieldParticles.Create(root.transform, assets, layout.env.particles, layout.env.particleRate);
            return field;
        }

        static GameObject Instance(MojiAssets assets, string kit, Transform parent)
        {
            var prefab = assets.Model(kit);
            if (prefab == null)
            {
                Debug.LogWarning("[Field] モデルがありません: " + kit);
                return null;
            }
            var go = Object.Instantiate(prefab, parent);
            go.name = kit;
            var mat = assets.MaterialFor(kit);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = MojiAssets.IsScenery(kit) || assets.IsWater(mat) || kit.StartsWith("Cloud")
                    ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = !kit.StartsWith("Cloud") && !MojiAssets.IsFarScenery(kit);
            }
            return go;
        }

        static void PlaceProp(Field field, MojiAssets assets, PropData p, Transform parent)
        {
            var go = Instance(assets, p.kit, parent);
            if (go == null) return;
            go.transform.localPosition = new Vector3(p.x, 0, p.z);
            go.transform.localRotation = Quaternion.Euler(0, p.rot, 0);
            go.transform.localScale = Vector3.one * (p.s > 0 ? p.s : 1f);
            float r = field.Layout.ObstacleRadius(p.kit) * (p.s > 0 ? p.s : 1f);
            if (r > 0) field.Obstacles.Add(new Obstacle { Center = new Vector2(p.x, p.z), Radius = r, Kit = p.kit });
            if (MojiAssets.IsGround(p.kit))
            {
                var mf = go.GetComponentInChildren<MeshFilter>();
                if (mf != null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    field.GroundCollider = mc;
                }
            }
            if (p.kit == "Windmill")
            {
                var blades = Instance(assets, "Windmill_Blades", go.transform);
                if (blades != null)
                {
                    blades.transform.localPosition = WindmillHub;
                    field.Spinners.Add(blades.transform);
                }
            }
        }

        static void BuildFence(Field field, MojiAssets assets, Transform parent)
        {
            var L = field.Layout;
            if (!L.HasFence || assets.Model(L.fenceKit) == null) return;
            float R = L.fenceRadius;
            int n = Mathf.Max(8, Mathf.RoundToInt(2 * Mathf.PI * R / L.fenceSegment));
            float step = 2 * Mathf.PI / n;
            float gate = L.gateAngle * Mathf.Deg2Rad;
            float gateHalf = (L.gateWidth * 0.5f + 0.3f) / R;
            var fence = new GameObject("Fence").transform;
            fence.SetParent(parent, false);
            for (int i = 0; i < n; i++)
            {
                float a0 = i * step, a1 = (i + 1) * step;
                float mid = (a0 + a1) * 0.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(mid * Mathf.Rad2Deg, L.gateAngle)) * Mathf.Deg2Rad < gateHalf + step * 0.5f) continue;
                var p0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * R;
                var p1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1)) * R;
                var go = Instance(assets, L.fenceKit, fence);
                go.transform.localPosition = (p0 + p1) * 0.5f;
                go.transform.localRotation = Quaternion.Euler(0, mid * Mathf.Rad2Deg, 0);
                go.transform.localScale = new Vector3(Vector3.Distance(p0, p1) / L.fenceSegment, 1, 1);
            }
            var g = string.IsNullOrEmpty(L.gateKit) ? null : Instance(assets, L.gateKit, fence);
            if (g != null)
            {
                g.transform.localPosition = new Vector3(Mathf.Sin(gate), 0, Mathf.Cos(gate)) * R;
                g.transform.localRotation = Quaternion.Euler(0, L.gateAngle, 0);
            }
        }

        static void Scatter(Field field, MojiAssets assets, ScatterData s, Transform parent)
        {
            var prefab = assets.Model(s.kit);
            if (prefab == null) return;
            var L = field.Layout;
            var rnd = new System.Random(s.seed);
            var mf = prefab.GetComponentInChildren<MeshFilter>();
            var combine = new List<CombineInstance>();
            int placed = 0;
            for (int tries = 0; placed < s.count && tries < s.count * 30; tries++)
            {
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2);
                float r = Mathf.Sqrt(Mathf.Lerp(s.rmin * s.rmin, s.rmax * s.rmax, (float)rnd.NextDouble()));
                var p = new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r);
                float scale = Mathf.Lerp(s.smin, s.smax, (float)rnd.NextDouble());
                float rot = (float)(rnd.NextDouble() * 360);
                if (!Allowed(field, p, s, scale)) continue;
                p.y = HeightAt(field, p);
                placed++;
                if (s.combine && mf != null)
                {
                    combine.Add(new CombineInstance
                    {
                        mesh = mf.sharedMesh,
                        transform = Matrix4x4.TRS(p, Quaternion.Euler(0, rot, 0), Vector3.one * scale),
                    });
                }
                else
                {
                    var go = Instance(assets, s.kit, parent);
                    go.transform.localPosition = p;
                    go.transform.localRotation = Quaternion.Euler(0, rot, 0);
                    go.transform.localScale = Vector3.one * scale;
                    if (s.inside)
                    {
                        float ob = L.ObstacleRadius(s.kit) * scale;
                        if (ob > 0) field.Obstacles.Add(new Obstacle { Center = new Vector2(p.x, p.z), Radius = ob, Kit = s.kit });
                    }
                }
            }
            if (combine.Count > 0)
            {
                var mesh = new Mesh { name = s.kit + "_Combined", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(combine.ToArray(), true, true);
                var go = new GameObject(s.kit + "_Combined");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = assets.MaterialFor(s.kit);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static bool Allowed(Field field, Vector3 p, ScatterData s, float scale)
        {
            var L = field.Layout;
            var xz = new Vector2(p.x, p.z);
            float r = xz.magnitude;
            // さくの線の上はさける
            if (L.HasFence && Mathf.Abs(r - L.fenceRadius) < 0.8f) return false;
            // 海・小川の中には 生やさない
            if (L.InWater(xz, 1.4f)) return false;
            if (s.south && p.z > 2f) return false;
            if (L.DistanceToPath(xz) < L.pathWidth * 0.75f) return false;
            if (L.plaza != null && (xz - new Vector2(L.plaza.x, L.plaza.z)).magnitude < L.plaza.r + 0.5f) return false;
            if (L.pond != null && L.pond.r > 0 && (xz - new Vector2(L.pond.x, L.pond.z)).magnitude < L.pond.r + 0.9f) return false;
            float self = Mathf.Max(0.3f, L.ObstacleRadius(s.kit) * scale);
            foreach (var o in field.Obstacles)
                if ((xz - o.Center).magnitude < o.Radius + self + 0.2f) return false;
            // 門の前の道は、外もあける
            if (r > L.fenceRadius && Mathf.Abs(p.x) < 4f && p.z < 0) return false;
            // さくの ない フィールドは、遊ぶ所の ふちを あける（木の かげで もじっこ が かくれないように）
            if (!s.inside && !L.HasFence && r < L.playRadius + 1.5f) return false;
            return true;
        }

        static float HeightAt(Field field, Vector3 p)
        {
            if (new Vector2(p.x, p.z).magnitude < field.Layout.flatRadius) return 0f;
            if (field.GroundCollider != null && field.GroundCollider.Raycast(new Ray(p + Vector3.up * 200f, Vector3.down), out var hit, 400f))
                return hit.point.y;
            return 0f;
        }

        static void BuildClouds(Field field, MojiAssets assets, Transform parent)
        {
            var c = field.Layout.clouds;
            if (c == null || c.count <= 0) return;
            var rnd = new System.Random(c.seed);
            for (int i = 0; i < c.count; i++)
            {
                var go = Instance(assets, i % 2 == 0 ? "Cloud_A" : "Cloud_B", parent);
                if (go == null) continue;
                float a = (float)(rnd.NextDouble() * Mathf.PI * 2);
                float d = Mathf.Lerp(c.radius * 0.25f, c.radius, (float)rnd.NextDouble());
                go.transform.localPosition = new Vector3(Mathf.Sin(a) * d, c.height + (float)rnd.NextDouble() * 8f, Mathf.Cos(a) * d);
                go.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360, 0);
                go.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 2.4f, (float)rnd.NextDouble());
                field.Clouds.Add(go.transform);
            }
        }
    }
}
