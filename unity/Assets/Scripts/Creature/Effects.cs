using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// きらきら（Blender の星 Moji_Star がとびちる）・きもちの しるし（ハート・おんぷ・しずく・Zz が うかんで消える）・
    /// 物の ぽよん と出る・すっと消える うごき。
    /// パーティクルシステムを使わず、少ない数の物を動かす（WebGL でも かるく）。
    /// </summary>
    public sealed class Effects
    {
        struct Star
        {
            public Transform T;
            public Vector3 Vel;
            public float Life, Age, Spin, Size;
        }

        struct Float
        {
            public Transform T;
            public EmoteKind Kind;
            public Vector3 From;
            public float Age, Life, Phase;
        }

        struct Pop
        {
            public Transform T;
            public Vector3 Scale;
            public float Age, Duration;
            public bool Out;
            public GameObject Destroy;
        }

        public const int MaxEmotes = 40;

        readonly Transform _root;
        readonly MojiAssets _assets;
        readonly Func<Vector3> _camera;
        readonly List<Star> _stars = new List<Star>();
        readonly Stack<Transform> _starPool = new Stack<Transform>();
        readonly List<Float> _floats = new List<Float>();
        readonly Dictionary<EmoteKind, Stack<Transform>> _emotePool = new Dictionary<EmoteKind, Stack<Transform>>();
        readonly List<Pop> _pops = new List<Pop>();
        readonly List<(GameObject go, float at)> _later = new List<(GameObject, float)>();
        Material[] _starMats;
        static readonly Color[] StarColors =
        {
            new Color(1f, 0.85f, 0.3f), new Color(1f, 0.5f, 0.6f), new Color(0.5f, 0.85f, 1f), new Color(0.6f, 1f, 0.6f), new Color(0.85f, 0.65f, 1f),
        };

        public int ActiveEmotes => _floats.Count;

        public Effects(Transform parent, MojiAssets assets, Func<Vector3> camera = null)
        {
            _root = new GameObject("Effects").transform;
            _root.SetParent(parent, false);
            _assets = assets;
            _camera = camera;
        }

        Material StarMaterial(int i)
        {
            if (_starMats == null)
            {
                _starMats = new Material[StarColors.Length];
                for (int k = 0; k < StarColors.Length; k++)
                {
                    _starMats[k] = new Material(_assets.parts);
                    _starMats[k].SetColor("_BaseColor", StarColors[k] * 1.1f);
                    _starMats[k].SetColor("_EmissionColor", StarColors[k] * 0.4f);
                }
            }
            return _starMats[i % _starMats.Length];
        }

        static string ModelName(EmoteKind k)
        {
            switch (k)
            {
                case EmoteKind.Heart: return "Moji_Heart";
                case EmoteKind.Note: return "Moji_Note";
                case EmoteKind.Drop: return "Moji_Drop";
                case EmoteKind.Zz: return "Moji_Zz";
                default: return "Moji_Star";
            }
        }

        Transform Take(EmoteKind kind)
        {
            if (!_emotePool.TryGetValue(kind, out var pool)) _emotePool[kind] = pool = new Stack<Transform>();
            if (pool.Count > 0)
            {
                var t = pool.Pop();
                t.gameObject.SetActive(true);
                return t;
            }
            var prefab = _assets.Model(ModelName(kind));
            if (prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(prefab, _root);
            go.name = "Emote_" + kind;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = _assets.parts;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go.transform;
        }

        /// <summary>きもちの しるし を、at から ふわっと うかべて 消す</summary>
        public void Emote(EmoteKind kind, Vector3 at)
        {
            if (_floats.Count >= MaxEmotes) return;
            var t = Take(kind);
            if (t == null) return;
            t.position = at;
            t.localScale = Vector3.zero;
            _floats.Add(new Float
            {
                T = t,
                Kind = kind,
                From = at + new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), 0, UnityEngine.Random.Range(-0.15f, 0.15f)),
                Life = kind == EmoteKind.Zz ? 2.2f : 1.6f,
                Phase = UnityEngine.Random.value * 6f,
            });
        }

        public void Burst(Vector3 at, int count)
        {
            var prefab = _assets.Model("Moji_Star");
            if (prefab == null) return;
            for (int i = 0; i < count; i++)
            {
                Transform t;
                if (_starPool.Count > 0)
                {
                    t = _starPool.Pop();
                    t.gameObject.SetActive(true);
                }
                else
                {
                    t = UnityEngine.Object.Instantiate(prefab, _root).transform;
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = StarMaterial(i);
                var dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 1.4f + 0.3f;
                t.position = at;
                t.rotation = UnityEngine.Random.rotation;
                _stars.Add(new Star
                {
                    T = t,
                    Vel = dir.normalized * UnityEngine.Random.Range(2.5f, 5f),
                    Life = UnityEngine.Random.Range(0.8f, 1.4f),
                    Spin = UnityEngine.Random.Range(-540f, 540f),
                    Size = UnityEngine.Random.Range(0.8f, 1.6f),
                });
            }
        }

        /// <summary>ぽよん と出す</summary>
        public void Spawn(Transform t, float duration)
        {
            _pops.Add(new Pop { T = t, Scale = t.localScale, Duration = duration });
            t.localScale = Vector3.zero;
        }

        /// <summary>しばらくしたら、すっと小さくして消す</summary>
        public void RemoveLater(GameObject go, float seconds) => _later.Add((go, Time.time + seconds));

        public void Update(float dt)
        {
            for (int i = _stars.Count - 1; i >= 0; i--)
            {
                var s = _stars[i];
                s.Age += dt;
                if (s.T == null || s.Age >= s.Life)
                {
                    if (s.T != null)
                    {
                        s.T.gameObject.SetActive(false);
                        _starPool.Push(s.T);
                    }
                    _stars.RemoveAt(i);
                    continue;
                }
                s.Vel += Vector3.down * 6f * dt;
                s.Vel *= 1f - dt * 1.5f;
                s.T.position += s.Vel * dt;
                s.T.Rotate(0, s.Spin * dt, 0, Space.World);
                float k = s.Age / s.Life;
                s.T.localScale = Vector3.one * s.Size * (k < 0.15f ? k / 0.15f : 1f - Mathf.Max(0, k - 0.6f) / 0.4f);
                _stars[i] = s;
            }

            var cam = _camera != null ? _camera() : Vector3.zero;
            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                var f = _floats[i];
                f.Age += dt;
                if (f.T == null || f.Age >= f.Life)
                {
                    if (f.T != null)
                    {
                        f.T.gameObject.SetActive(false);
                        _emotePool[f.Kind].Push(f.T);
                    }
                    _floats.RemoveAt(i);
                    continue;
                }
                float k = f.Age / f.Life;
                float rise = f.Kind == EmoteKind.Drop ? 0.35f : 0.9f;
                var pos = f.From + new Vector3(Mathf.Sin(f.Age * 3f + f.Phase) * 0.12f, Mathf.Sqrt(k) * rise, 0);
                f.T.position = pos;
                // カメラのほうを むく（正面は +z）
                var to = cam - pos;
                to.y = 0;
                if (to.sqrMagnitude > 1e-4f) f.T.rotation = Quaternion.LookRotation(to.normalized) * Quaternion.Euler(0, 0, Mathf.Sin(f.Age * 4f + f.Phase) * 12f);
                float size = 1.6f * (k < 0.2f ? Mathf.Sin(k / 0.2f * Mathf.PI * 0.5f) * 1.15f : k > 0.7f ? (1f - k) / 0.3f : 1f);
                f.T.localScale = Vector3.one * size;
                _floats[i] = f;
            }

            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var p = _pops[i];
                p.Age += dt;
                if (p.T == null)
                {
                    _pops.RemoveAt(i);
                    continue;
                }
                float t = Mathf.Clamp01(p.Age / p.Duration);
                if (p.Out)
                {
                    p.T.localScale = p.Scale * (1f - t * t);
                    if (t >= 1f)
                    {
                        UnityEngine.Object.Destroy(p.Destroy != null ? p.Destroy : p.T.gameObject);
                        _pops.RemoveAt(i);
                        continue;
                    }
                }
                else
                {
                    float e = 1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * Mathf.Pow(t - 1f, 2f);
                    p.T.localScale = p.Scale * e;
                    if (t >= 1f)
                    {
                        p.T.localScale = p.Scale;
                        _pops.RemoveAt(i);
                        continue;
                    }
                }
                _pops[i] = p;
            }
            for (int i = _later.Count - 1; i >= 0; i--)
            {
                var (go, at) = _later[i];
                if (go == null)
                {
                    _later.RemoveAt(i);
                    continue;
                }
                if (Time.time >= at)
                {
                    _pops.Add(new Pop { T = go.transform, Scale = go.transform.localScale, Duration = 0.5f, Out = true, Destroy = go });
                    _later.RemoveAt(i);
                }
            }
        }
    }
}
