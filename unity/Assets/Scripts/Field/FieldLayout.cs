using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// フィールドの配置（Resources/Fields/{id}.json）。Blender（地面の色ぬり）と Unity の両方が読む。
    /// 座標は Unity の x（東）・z（北）、単位は m。
    /// </summary>
    [Serializable]
    public class FieldLayoutData
    {
        public string id;
        public string name;
        public float playRadius = 16f;
        public float fenceRadius = 18f;
        public float fenceSegment = 2f;
        /// <summary>さくの物の名前（"" なら さくは 作らない。うみべ・もり は 木や海が まわりを かこむ）</summary>
        public string fenceKit = "Fence_Section";
        public string gateKit = "Fence_Gate";
        public float gateAngle = 180f;
        public float gateWidth = 3f;
        public float groundRadius = 90f;
        public float flatRadius = 21f;
        public float pathWidth = 2f;
        /// <summary>浜の線（z）。0 なら 海はない。なみうちぎわ は ShoreZ(x)</summary>
        public float shore;
        /// <summary>小川の線（z）。0 なら 小川はない。まん中は StreamZ(x)</summary>
        public float stream;
        public string bgm = "bgm_ranch";
        public EnvData env = new EnvData();
        public List<PathData> paths = new List<PathData>();
        public CircleData plaza;
        public StageData stage;
        public CircleData pond;
        public PointData spawn;
        public CameraData camera;
        public List<KitData> kits = new List<KitData>();
        public List<PropData> props = new List<PropData>();
        public List<ScatterData> scatter = new List<ScatterData>();
        public List<PoiData> pois = new List<PoiData>();
        public CloudData clouds;

        public static FieldLayoutData Parse(string json)
        {
            var d = JsonUtility.FromJson<FieldLayoutData>(json);
            if (d == null || string.IsNullOrEmpty(d.id)) throw new FormatException("フィールドの配置ファイルの形がちがいます");
            return d;
        }

        public static FieldLayoutData Load(string id)
        {
            var ta = Resources.Load<TextAsset>("Fields/" + id);
            if (ta == null) throw new InvalidOperationException($"Resources/Fields/{id}.json がありません");
            return Parse(ta.text);
        }

        public bool HasFence => !string.IsNullOrEmpty(fenceKit);

        /// <summary>なみうちぎわ（blender/scripts/build_beach_kit.py の shore_z と同じ）</summary>
        public float ShoreZ(float x) => shore + 2f * Mathf.Sin(x * 0.15f);

        /// <summary>小川の まん中（blender/scripts/build_forest_kit.py の stream_z と同じ）</summary>
        public float StreamZ(float x) => stream + 2f * Mathf.Sin(x * 0.12f);

        /// <summary>海・小川の中か（margin だけ ひろく見る）。木や草は 水の中に 生やさない</summary>
        public bool InWater(Vector2 xz, float margin = 0f)
        {
            if (shore > 0f && xz.y > ShoreZ(xz.x) - margin) return true;
            if (stream > 0f && Mathf.Abs(xz.y - StreamZ(xz.x)) < 1.8f + margin) return true;
            return false;
        }

        public float ObstacleRadius(string kit)
        {
            foreach (var k in kits)
                if (k.name == kit) return k.obstacle;
            return 0f;
        }

        public List<Vector2[]> PathLines()
        {
            var list = new List<Vector2[]>();
            foreach (var p in paths)
            {
                var pts = new Vector2[p.pts.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2(p.pts[i * 2], p.pts[i * 2 + 1]);
                list.Add(pts);
            }
            return list;
        }

        public float DistanceToPath(Vector2 xz)
        {
            float best = float.MaxValue;
            foreach (var line in PathLines())
                for (int i = 0; i < line.Length - 1; i++)
                    best = Mathf.Min(best, Mathf.Sqrt(Drawing.SegDist2(xz, line[i], line[i + 1])));
            return best;
        }
    }

    [Serializable] public class PathData { public float[] pts = new float[0]; }
    [Serializable] public class PointData { public float x, z; public Vector3 V => new Vector3(x, 0, z); }
    [Serializable] public class CircleData { public float x, z, r; public Vector3 V => new Vector3(x, 0, z); }
    [Serializable] public class StageData { public float x, z, r, h; public Vector3 V => new Vector3(x, 0, z); }
    [Serializable] public class CameraData { public float x, z, yaw, pitch = 35f, dist = 20f; }
    [Serializable] public class KitData { public string name; public float obstacle; }

    [Serializable]
    public class PropData
    {
        public string kit;
        public float x, z, rot;
        public float s = 1f;
    }

    [Serializable]
    public class ScatterData
    {
        public string kit;
        public int count;
        public float rmin, rmax;
        public float smin = 1f, smax = 1f;
        public int seed;
        public bool inside;
        public bool combine;
        /// <summary>南がわ（カメラの手前と よこ）だけに ちらす。海の むこうには 置かない</summary>
        public bool south;
    }

    /// <summary>空・きり・光（色は "#rrggbb"）。フィールドごとに ちがう空気にする</summary>
    [Serializable]
    public class EnvData
    {
        public string skyTop = "#5cb3fa", skyHorizon = "#d4f0ff", skyBottom = "#b8dbf2";
        public string fog = "#cce6fa";
        public float fogStart = 60f, fogEnd = 260f;
        public string sun = "#fff2db";
        public float sunIntensity = 1.35f, sunPitch = 50f, sunYaw = -32f;
        public string ambientSky = "#b8d6fa", ambientEquator = "#b8cca8", ambientGround = "#6b7557";
        /// <summary>空の 星（0 = なし、1 = いっぱい）</summary>
        public float stars;
        /// <summary>空から ふる物："snow"（雪）・"motes"（ふわふわ 光のつぶ）・""（なし）</summary>
        public string particles = "";
        /// <summary>1 びょうに ふる 数（スマホでは はんぶん）</summary>
        public float particleRate;

        public static Color Hex(string h, Color fallback)
        {
            return !string.IsNullOrEmpty(h) && ColorUtility.TryParseHtmlString(h, out var c) ? c : fallback;
        }
    }

    [Serializable]
    public class PoiData
    {
        public string type;
        public float x, z, r;
        public Vector3 V => new Vector3(x, 0, z);
    }

    [Serializable]
    public class CloudData
    {
        public int count;
        public float height = 25f;
        public float radius = 60f;
        public float speed = 0.5f;
        public int seed;
    }

    /// <summary>ぶつからないようにする丸（xz 平面）</summary>
    public struct Obstacle
    {
        public Vector2 Center;
        public float Radius;
        public string Kit;
    }

    /// <summary>
    /// えらべるフィールドの一覧。「ぼくじょう」「うみべ」「もり」で遊べる。「うちゅう」は「じゅんびちゅう」。
    /// 新しいフィールドは、Resources/Fields/{id}.json（配置）と Blender のキット（build_{id}_kit.py）を足して、ここに 1 行足す。
    /// </summary>
    public static class FieldRegistry
    {
        public sealed class Info
        {
            public string Id;
            public string Name;
            public bool Ready;
            public Color Color;
            public string Emoji;
        }

        public static readonly List<Info> All = new List<Info>
        {
            new Info { Id = "ranch", Name = "ぼくじょう", Ready = true, Color = new Color32(0x8f, 0xd4, 0x5e, 0xff), Emoji = "牧" },
            new Info { Id = "beach", Name = "うみべ", Ready = true, Color = new Color32(0x5c, 0xc4, 0xf0, 0xff), Emoji = "海" },
            new Info { Id = "forest", Name = "もり", Ready = true, Color = new Color32(0x4f, 0xa8, 0x5c, 0xff), Emoji = "森" },
            new Info { Id = "snow", Name = "ゆきやま", Ready = true, Color = new Color32(0x7f, 0xa6, 0xe6, 0xff), Emoji = "雪" },
            new Info { Id = "space", Name = "うちゅう", Ready = true, Color = new Color32(0x6e, 0x5c, 0xc8, 0xff), Emoji = "星" },
        };

        public static Info Find(string id)
        {
            foreach (var f in All)
                if (f.Id == id) return f;
            return null;
        }
    }
}
