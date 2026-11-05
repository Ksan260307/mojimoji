using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 組み立てたフィールド（牧場など）。もじっこ が歩ける所・よける物・行き先（えさば・池・花だん…）を答える。
    /// </summary>
    public sealed class Field : MonoBehaviour
    {
        public FieldLayoutData Layout;
        public readonly List<Obstacle> Obstacles = new List<Obstacle>();
        public readonly List<PoiData> Pois = new List<PoiData>();
        public readonly List<Transform> Spinners = new List<Transform>();
        public readonly List<Transform> Clouds = new List<Transform>();
        public Collider GroundCollider;

        public string Id => Layout != null ? Layout.id : "";
        public float PlayRadius => Layout != null ? Layout.playRadius : 15f;
        public Vector3 Spawn => Layout != null && Layout.spawn != null ? Layout.spawn.V : Vector3.zero;
        public Vector3 StageCenter => Layout != null && Layout.stage != null ? Layout.stage.V : Vector3.zero;

        float _cloudPhase;

        /// <summary>地面の高さ（ステージの上だけ、すこし高い）</summary>
        public float GroundHeight(Vector3 p)
        {
            var st = Layout != null ? Layout.stage : null;
            if (st != null && st.r > 0 && new Vector2(p.x - st.x, p.z - st.z).sqrMagnitude < st.r * st.r) return st.h;
            return 0f;
        }

        public bool IsInside(Vector3 p, float margin = 0f) => new Vector2(p.x, p.z).magnitude <= PlayRadius - margin;

        public bool IsFree(Vector3 p, float radius)
        {
            if (!IsInside(p, radius)) return false;
            var xz = new Vector2(p.x, p.z);
            foreach (var o in Obstacles)
                if ((xz - o.Center).sqrMagnitude < (o.Radius + radius) * (o.Radius + radius)) return false;
            return true;
        }

        /// <summary>物や さくに めりこんだ点を、外へおしだす</summary>
        public Vector3 Resolve(Vector3 p, float radius)
        {
            var xz = new Vector2(p.x, p.z);
            for (int iter = 0; iter < 3; iter++)
            {
                foreach (var o in Obstacles)
                {
                    var d = xz - o.Center;
                    float min = o.Radius + radius;
                    float m = d.magnitude;
                    if (m < min)
                    {
                        if (m < 1e-4f) d = Vector2.right;
                        xz = o.Center + d.normalized * min;
                    }
                }
                float lim = PlayRadius - radius;
                if (xz.magnitude > lim) xz = xz.normalized * lim;
            }
            return new Vector3(xz.x, p.y, xz.y);
        }

        /// <summary>よける物から、おしかえす向き（近いほど強い）</summary>
        public Vector3 Avoidance(Vector3 p, Vector3 heading, float radius)
        {
            var xz = new Vector2(p.x, p.z);
            var push = Vector2.zero;
            foreach (var o in Obstacles)
            {
                var d = xz - o.Center;
                float m = d.magnitude;
                float reach = o.Radius + radius + 1.2f;
                if (m > reach || m < 1e-4f) continue;
                float k = 1f - (m - o.Radius - radius) / 1.2f;
                var n = d / m;
                // まっすぐぶつかりそうなら、横にそれる
                var h = new Vector2(heading.x, heading.z);
                var side = new Vector2(-n.y, n.x);
                if (Vector2.Dot(side, h) < 0) side = -side;
                push += (n * 0.7f + side * 0.6f) * Mathf.Clamp01(k);
            }
            float r = xz.magnitude;
            float edge = PlayRadius - radius - 1.5f;
            if (r > edge) push -= xz.normalized * Mathf.Clamp01((r - edge) / 1.5f) * 1.5f;
            return new Vector3(push.x, 0, push.y);
        }

        public Vector3 RandomPoint(System.Random rnd, float margin = 0.8f, Vector3? near = null, float nearRadius = 6f)
        {
            for (int i = 0; i < 40; i++)
            {
                Vector3 p;
                if (near.HasValue)
                {
                    float a = (float)(rnd.NextDouble() * Mathf.PI * 2);
                    float d = (float)(rnd.NextDouble() * nearRadius);
                    p = near.Value + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                }
                else
                {
                    float a = (float)(rnd.NextDouble() * Mathf.PI * 2);
                    float d = Mathf.Sqrt((float)rnd.NextDouble()) * (PlayRadius - margin);
                    p = new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                }
                if (IsFree(p, margin)) return p;
            }
            return Resolve(near ?? Vector3.zero, margin);
        }

        public PoiData NearestPoi(string type, Vector3 from, System.Random rnd = null)
        {
            PoiData best = null;
            float bd = float.MaxValue;
            foreach (var p in Pois)
            {
                if (p.type != type) continue;
                float d = (p.V - from).sqrMagnitude * (rnd != null ? 0.6f + (float)rnd.NextDouble() * 0.8f : 1f);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>行き先のまわりの、立つ場所（輪の上。物にめりこまない所）</summary>
        public Vector3 PoiSpot(PoiData poi, float angle, float radius = 0.35f)
        {
            var p = poi.V + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * poi.r;
            return Resolve(p, radius);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var s in Spinners)
                if (s != null) s.Rotate(0, 0, -40f * dt, Space.Self);
            if (Layout != null && Layout.clouds != null)
            {
                _cloudPhase += dt;
                float R = Layout.clouds.radius;
                foreach (var c in Clouds)
                {
                    if (c == null) continue;
                    var p = c.position + new Vector3(Layout.clouds.speed * dt, 0, Layout.clouds.speed * 0.3f * dt);
                    if (p.x > R) p.x -= 2 * R;
                    if (p.z > R) p.z -= 2 * R;
                    c.position = p;
                }
            }
        }
    }
}
