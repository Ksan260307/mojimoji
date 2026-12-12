using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// タイトルの 3D：牧場のステージの前に、お手本をなぞった 立体の「もじもじ」が ならんで、じゅんばんに はねる。
    /// カメラは 牧場を うしろに、ゆっくり ゆれる。「はじめる」で 文字は きらきらになって 消え、カメラは いつもの場所へ。
    /// </summary>
    public sealed class TitleStage : MonoBehaviour
    {
        MojiApp _app;
        readonly List<Transform> _letters = new List<Transform>();
        readonly List<Material> _mats = new List<Material>();
        float _t;
        static readonly Vector3 Center = new Vector3(0f, 0f, -3.2f);
        const float Gap = 1.55f;
        const float Scale = 1.35f;

        public static TitleStage Create(MojiApp app)
        {
            var go = new GameObject("TitleStage");
            var ts = go.AddComponent<TitleStage>();
            ts._app = app;
            ts.Build();
            return ts;
        }

        void Build()
        {
            int[] colors = { 1, 3, 5, 8 };
            string word = "もじもじ";
            for (int i = 0; i < word.Length; i++)
            {
                var d = SkeletonTracer.IdealDrawing(word[i].ToString(), i == 1 || i == 3 ? PenPalette.Rainbow : colors[i], 0.07f);
                var shape = MojiMeshBuilder.Build(d, "Title_" + word[i]);
                var go = new GameObject("TitleLetter" + i);
                go.transform.SetParent(transform, false);
                var pivot = new GameObject("Body").transform;
                pivot.SetParent(go.transform, false);
                pivot.localPosition = new Vector3(-shape.Center.x, 0, 0);
                pivot.gameObject.AddComponent<MeshFilter>().sharedMesh = shape.Mesh;
                var mr = pivot.gameObject.AddComponent<MeshRenderer>();
                var mat = new Material(_app.Assets.creature);
                _mats.Add(mat);
                mr.sharedMaterial = mat;
                go.transform.localScale = Vector3.one * Scale;
                _letters.Add(go.transform);
            }
            Place(0f);
        }

        void Place(float dt)
        {
            var cam = _app.Cam;
            if (cam == null) return;
            var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            if (right.sqrMagnitude < 0.5f) right = Vector3.right;
            for (int i = 0; i < _letters.Count; i++)
            {
                var t = _letters[i];
                var basePos = Center + right * ((i - (_letters.Count - 1) * 0.5f) * Gap * Scale);
                float ph = Mathf.Repeat(_t * 0.9f - i * 0.18f, 1.4f);
                float hop = ph < 0.6f ? Mathf.Sin(ph / 0.6f * Mathf.PI) : 0f;
                float land = ph >= 0.6f && ph < 0.8f ? Mathf.Sin((ph - 0.6f) / 0.2f * Mathf.PI) : 0f;
                t.position = basePos + Vector3.up * hop * 0.9f;
                var to = cam.transform.position - t.position;
                to.y = 0;
                if (to.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(to.normalized) * Quaternion.Euler(0, 0, Mathf.Sin(_t * 2f + i) * 5f);
                t.localScale = new Vector3(Scale * (1f + land * 0.15f - hop * 0.05f), Scale * (1f - land * 0.2f + hop * 0.1f), Scale);
            }
        }

        void Update()
        {
            _t += Time.deltaTime;
            var cam = _app.Cam;
            if (cam != null)
            {
                cam.Follow = null;
                cam.Target = Center + new Vector3(0, 1.1f, 2.5f);
                cam.Yaw = Mathf.Sin(_t * 0.18f) * 18f;
                cam.Pitch = 9f + Mathf.Sin(_t * 0.13f) * 3f;
                // たて長の画面では、4 文字が おさまるように うしろへ
                float aspect = cam.Cam != null ? cam.Cam.aspect : 1.6f;
                cam.Distance = 12.5f * Mathf.Max(1f, 1.25f / Mathf.Max(0.3f, aspect));
                cam.MaxDistance = Mathf.Max(cam.MaxDistance, cam.Distance);
            }
            Place(Time.deltaTime);
        }

        /// <summary>おわり：文字は きらきらに なって消える</summary>
        public void Finish()
        {
            foreach (var t in _letters)
                if (t != null) _app.Director?.Fx?.Burst(t.position + Vector3.up * 0.8f, 10);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            foreach (var m in _mats)
                if (m != null) Destroy(m);
        }
    }
}
