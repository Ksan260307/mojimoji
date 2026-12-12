using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 空から ふる物（配置ファイルの env.particles）。カメラの 見ている所の まわりにだけ ふらせる（軽く）。
    ///  - "snow"  : 白い 雪が ゆらゆら おちる
    ///  - "motes" : 光の つぶが ふわふわ のぼる（うちゅう）
    /// </summary>
    public sealed class FieldParticles : MonoBehaviour
    {
        public const float AreaSize = 56f;

        ParticleSystem _ps;
        Material _mat;
        Texture2D _tex;
        string _kind;

        public ParticleSystem System => _ps;
        public string Kind => _kind;

        public static FieldParticles Create(Transform parent, MojiAssets assets, string kind, float rate)
        {
            var go = new GameObject("Particles_" + kind);
            go.transform.SetParent(parent, false);
            var fp = go.AddComponent<FieldParticles>();
            fp.Build(assets, kind, Application.isMobilePlatform ? rate * 0.5f : rate);
            return fp;
        }

        void Build(MojiAssets assets, string kind, float rate)
        {
            _kind = kind;
            bool snow = kind == "snow";
            _ps = gameObject.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = snow ? 11f : 9f;
            main.startSpeed = 0f;
            main.startSize = snow ? new ParticleSystem.MinMaxCurve(0.09f, 0.2f) : new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.gravityModifier = 0f;
            main.maxParticles = Mathf.CeilToInt(rate * 12f);
            main.startColor = snow
                ? new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(0.88f, 0.94f, 1f, 0.9f))
                : new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.6f, 0.9f), new Color(0.7f, 0.85f, 1f, 0.9f));

            var em = _ps.emission;
            em.rateOverTime = rate;

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(AreaSize, snow ? 0.5f : 14f, AreaSize);

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            if (snow)
            {
                vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.45f);
                vel.y = new ParticleSystem.MinMaxCurve(-2.0f, -1.3f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            }
            else
            {
                vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
                vel.y = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            }

            // ゆらゆら（雪は よこに ゆれる、光は ふわふわ）
            var noise = _ps.noise;
            noise.enabled = true;
            noise.strength = snow ? 0.5f : 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            // 出てくる時・消える時は うすく
            var col = _ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _tex = DotTexture(32, snow ? 2.2f : 1.4f);
            _mat = new Material(assets.unlit) { name = "Particles_" + kind };
            _mat.SetTexture("_MainTex", _tex);
            if (!snow)
            {
                // 光の つぶは かさねるほど 明るく
                _mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            }
            r.sharedMaterial = _mat;

            Follow(true);
            _ps.Play();
            // さいしょから ふっている ように、すこし すすめておく
            _ps.Simulate(snow ? 8f : 6f, true, false, false);
            _ps.Play();
        }

        /// <summary>まるい ぼかしの つぶ（まん中が こい）</summary>
        static Texture2D DotTexture(int n, float sharp)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Dot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Pow(d, sharp));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        void LateUpdate() => Follow(false);

        /// <summary>カメラの 見ている所の 上に ついていく（ふる場所だけ うごかす。ふっている つぶは そのまま）</summary>
        void Follow(bool snap)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var orbit = cam.GetComponent<OrbitCamera>();
            Vector3 c = orbit != null ? orbit.Target : cam.transform.position + cam.transform.forward * 20f;
            // 見ている所と カメラの まん中あたり
            var mid = Vector3.Lerp(c, cam.transform.position, 0.35f);
            mid.y = _kind == "snow" ? Mathf.Max(c.y, 0f) + 16f : Mathf.Max(c.y, 0f) + 5f;
            transform.position = snap ? mid : Vector3.Lerp(transform.position, mid, 0.2f);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_tex != null) Destroy(_tex);
        }
    }
}
