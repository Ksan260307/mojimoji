using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// アプリで使うアセットの一覧（Resources/MojiAssets.asset）。エディタのセットアップ（ProjectSetup）が中身をうめる。
    /// コードからは名前で引く（モデルは FBX の名前、音は wav の名前）。
    /// </summary>
    public class MojiAssets : ScriptableObject
    {
        [Serializable]
        public class NamedModel
        {
            public string name;
            public GameObject prefab;
        }

        public List<NamedModel> models = new List<NamedModel>();
        public List<AudioClip> clips = new List<AudioClip>();

        [Header("Materials")]
        public Material toon;          // ふつうの物（輪郭線あり）
        public Material toonWind;      // 風でゆれる物（木の葉・花・草・旗）
        public Material toonFlat;      // 地面・遠くの山（輪郭線なし）
        public Material cloud;         // 雲（明るく、輪郭線なし）
        public Material creature;      // もじっこ の体（1 体ずつ複製して使う）
        public Material parts;         // 目・口・手・足
        public Material water;
        public Material glow;          // 光る物（頂点カラーのアルファ = 光の強さ。うちゅう の 結晶・ランプ）
        public Material unlit;         // 足もとの輪・かげ
        public Material sky;

        [Header("UI")]
        public Font fontBold;
        public Font fontBlack;
        public StyleSheet styleSheet;
        public PanelSettings panelSettings;

        Dictionary<string, GameObject> _modelMap;
        Dictionary<string, AudioClip> _clipMap;

        static MojiAssets _instance;

        public static MojiAssets Load()
        {
            if (_instance == null) _instance = Resources.Load<MojiAssets>("MojiAssets");
            if (_instance == null) throw new InvalidOperationException("Resources/MojiAssets.asset がありません（メニュー Mojimoji > Setup Project）");
            return _instance;
        }

        public GameObject Model(string name)
        {
            if (_modelMap == null)
            {
                _modelMap = new Dictionary<string, GameObject>();
                foreach (var m in models)
                    if (m.prefab != null) _modelMap[m.name] = m.prefab;
            }
            return _modelMap.TryGetValue(name, out var go) ? go : null;
        }

        public Mesh ModelMesh(string name)
        {
            var go = Model(name);
            if (go == null) return null;
            var mf = go.GetComponentInChildren<MeshFilter>();
            return mf != null ? mf.sharedMesh : null;
        }

        public AudioClip Clip(string name)
        {
            if (_clipMap == null)
            {
                _clipMap = new Dictionary<string, AudioClip>();
                foreach (var c in clips)
                    if (c != null) _clipMap[c.name] = c;
            }
            return _clipMap.TryGetValue(name, out var clip) ? clip : null;
        }

        /// <summary>地面（当たり判定をつけて、外の丘に 木を のせる）</summary>
        public static bool IsGround(string kit) => kit.EndsWith("_Ground");

        /// <summary>遠くの 山なみ・島（かげを うけない）</summary>
        public static bool IsFarScenery(string kit) => kit.EndsWith("_Backdrop") || kit.EndsWith("_Islands") || kit.EndsWith("_Planets");

        /// <summary>地面と 遠くの景色（輪郭線なし・かげを 落とさない）</summary>
        public static bool IsScenery(string kit) => IsGround(kit) || IsFarScenery(kit);

        // 水（頂点カラーのアルファ = 深さ）
        static readonly HashSet<string> WaterKits = new HashSet<string> { "Pond_Water", "Beach_Sea", "Forest_Stream", "Spring_Water", "Star_Water" };

        // 水の色を かえる物（あさい所・ふかい所）。マテリアルは 1 回だけ 複製
        static readonly Dictionary<string, (Color shallow, Color deep)> WaterTints = new Dictionary<string, (Color, Color)>
        {
            { "Spring_Water", (new Color(0.62f, 0.93f, 0.88f), new Color(0.25f, 0.72f, 0.78f)) },
            { "Star_Water", (new Color(0.86f, 0.74f, 1f), new Color(0.45f, 0.33f, 0.88f)) },
        };

        [NonSerialized] Dictionary<string, Material> _tinted;

        // 光る物（頂点カラーのアルファ = 光の強さ。Blender で glow() を つけた物だけ）
        static readonly HashSet<string> GlowKits = new HashSet<string>
        {
            "Space_Crystal", "Space_Flowers", "Space_Lamp", "Space_Stage", "Rocket", "Tree_Star", "Star_Rim", "Space_Dish", "Saucer",
            "Space_Pad", "Space_Sprout", "Snow_Lamp",
        };

        public static bool IsGlowing(string kit) => GlowKits.Contains(kit);

        // 風でゆれる物（頂点カラーのアルファ = ゆれの重み。Blender で wind() を つけた物だけ）
        static readonly HashSet<string> WindKits = new HashSet<string>
        {
            "Tree_Round", "Tree_Apple", "Tree_Pine", "Bush", "Flower_Bed", "Flowers_Wild", "Grass_Tuft", "Stage", "Pond_Rim",
            "Tree_Palm", "Bush_Hibiscus", "Beach_Stage",
            "Tree_Oak", "Tree_Birch", "Bush_Berry", "Forest_Flowers", "Fern", "Mushroom_Small",
            "Bush_Camellia", "Grass_Snow",
        };

        public static bool IsWindy(string kit) => WindKits.Contains(kit);

        /// <summary>物の名前から、使うマテリアルをきめる</summary>
        public Material MaterialFor(string kit)
        {
            if (IsScenery(kit)) return toonFlat;
            if (WaterKits.Contains(kit)) return WaterFor(kit);
            if (kit.StartsWith("Cloud")) return cloud;
            if (IsGlowing(kit) && glow != null) return glow;
            if (IsWindy(kit)) return toonWind;
            return toon;
        }

        Material WaterFor(string kit)
        {
            if (water == null || !WaterTints.TryGetValue(kit, out var tint)) return water;
            if (_tinted == null) _tinted = new Dictionary<string, Material>();
            if (!_tinted.TryGetValue(kit, out var m) || m == null)
            {
                m = new Material(water) { name = water.name + " " + kit };
                m.SetColor("_Shallow", tint.shallow);
                m.SetColor("_Deep", tint.deep);
                _tinted[kit] = m;
            }
            return m;
        }

        /// <summary>水の マテリアル か（ふつうの水・色を かえた水）</summary>
        public bool IsWater(Material m) => m != null && (m == water || (_tinted != null && _tinted.ContainsValue(m)));
    }
}
