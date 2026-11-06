using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// ずかん・プロフィールの サムネイル：書いた線から作った 立体の もじっこ を、べつのカメラで 写した絵。
    /// 牧場の空の上（見えない レイヤー）に 1 つずつ 置いて写し、Texture2D にして おぼえておく（1 フレームに 3 つまで）。
    /// 背景は とうめい（タイルの色が見える）。
    /// </summary>
    public sealed class Thumbnails : MonoBehaviour
    {
        public const int Size = 192;
        public const int Layer = 31;
        static readonly Vector3 StagePos = new Vector3(0f, 400f, 0f);

        MojiAssets _assets;
        Camera _cam;
        RenderTexture _rt;
        Material _mat;
        readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, List<Action<Texture2D>>> _waiting = new Dictionary<string, List<Action<Texture2D>>>();
        readonly Queue<MojiRecord> _queue = new Queue<MojiRecord>();

        public int Cached => _cache.Count;
        public int Pending => _queue.Count;

        public static Thumbnails Create(MojiAssets assets, Transform parent)
        {
            var go = new GameObject("Thumbnails");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Thumbnails>();
            t._assets = assets;
            t.Setup();
            return t;
        }

        void Setup()
        {
            _rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "ThumbRT" };
            var camGo = new GameObject("ThumbCamera");
            camGo.transform.SetParent(transform, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.enabled = false;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = 26f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 50f;
            _cam.allowHDR = false;
            _cam.allowMSAA = true;
            _cam.targetTexture = _rt;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            _mat = _assets.creature != null ? new Material(_assets.creature) : null;
        }

        /// <summary>サムネイル（まだなら null をかえし、できたら ready をよぶ）</summary>
        public Texture2D Get(MojiRecord r, Action<Texture2D> ready = null)
        {
            if (r == null) return null;
            if (_cache.TryGetValue(r.id, out var tex) && tex != null) return tex;
            if (!_waiting.TryGetValue(r.id, out var list))
            {
                _waiting[r.id] = list = new List<Action<Texture2D>>();
                _queue.Enqueue(r);
            }
            if (ready != null) list.Add(ready);
            return null;
        }

        /// <summary>タイルの背景に サムネイルを入れる（できるまでは fallback の文字を出しておく）</summary>
        public void Fill(VisualElement image, MojiRecord r, VisualElement fallback = null)
        {
            void Apply(Texture2D t)
            {
                if (t == null) return;
                image.style.backgroundImage = new StyleBackground(t);
                if (fallback != null) fallback.style.display = DisplayStyle.None;
            }
            var tex = Get(r, Apply);
            if (tex != null) Apply(tex);
        }

        public void Forget(string id)
        {
            if (_cache.TryGetValue(id, out var t) && t != null) Destroy(t);
            _cache.Remove(id);
        }

        void LateUpdate()
        {
            for (int i = 0; i < 3 && _queue.Count > 0; i++)
            {
                var r = _queue.Dequeue();
                Texture2D tex = null;
                try
                {
                    tex = Render(r);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Thumb] " + e.Message);
                }
                _cache[r.id] = tex;
                if (_waiting.TryGetValue(r.id, out var list))
                {
                    _waiting.Remove(r.id);
                    foreach (var cb in list) cb?.Invoke(tex);
                }
            }
        }

        /// <summary>1 つ写す（テストからも よぶ）</summary>
        public Texture2D Render(MojiRecord r)
        {
            var shape = MojiMeshBuilder.Build(r.ToDrawing(), "Thumb_" + r.ch);
            var go = new GameObject("ThumbSubject") { layer = Layer };
            go.transform.SetParent(transform, false);
            go.transform.position = StagePos;
            // すこし右から見る（立体だと わかるように）
            go.transform.rotation = Quaternion.Euler(0, -22f, 0);
            go.AddComponent<MeshFilter>().sharedMesh = shape.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (r.IsCombined)
            {
                var crown = _assets.Model("Moji_Crown");
                if (crown != null)
                {
                    var c = Instantiate(crown, go.transform);
                    c.transform.localPosition = shape.Top;
                    foreach (var cr in c.GetComponentsInChildren<MeshRenderer>())
                    {
                        cr.sharedMaterial = _assets.parts;
                        cr.gameObject.layer = Layer;
                    }
                    c.layer = Layer;
                }
            }

            // 文字ぜんたいが入るように カメラを置く（すこし上から）
            var b = shape.Bounds;
            var center = go.transform.TransformPoint(b.center);
            float radius = Mathf.Max(0.3f, b.extents.magnitude);
            float dist = radius / Mathf.Sin(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.98f;
            _cam.transform.position = center + Quaternion.Euler(-12f, 0f, 0f) * Vector3.forward * dist;
            _cam.transform.LookAt(center);

            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = _rt };
            if (RenderPipeline.SupportsRenderRequest(_cam, req)) RenderPipeline.SubmitRenderRequest(_cam, req);
            else _cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Thumb_" + r.id, wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
            tex.Apply(false, false);
            RenderTexture.active = prev;

            go.SetActive(false);
            Destroy(go);
            Destroy(shape.Mesh);
            return tex;
        }

        void OnDestroy()
        {
            foreach (var t in _cache.Values)
                if (t != null) Destroy(t);
            if (_rt != null) _rt.Release();
            if (_mat != null) Destroy(_mat);
        }
    }
}
