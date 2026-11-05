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
        public float gateAngle = 180f;
        public float gateWidth = 3f;
        public float groundRadius = 90f;
        public float flatRadius = 21f;
        public float pathWidth = 2f;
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
    /// えらべるフィールドの一覧。いまは「ぼくじょう」だけが遊べて、ほかは「じゅんびちゅう」。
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
            new Info { Id = "beach", Name = "うみべ", Ready = false, Color = new Color32(0x5c, 0xc4, 0xf0, 0xff), Emoji = "海" },
            new Info { Id = "forest", Name = "もり", Ready = false, Color = new Color32(0x4f, 0xa8, 0x5c, 0xff), Emoji = "森" },
            new Info { Id = "space", Name = "うちゅう", Ready = false, Color = new Color32(0x6e, 0x5c, 0xc8, 0xff), Emoji = "星" },
        };

        public static Info Find(string id)
        {
            foreach (var f in All)
                if (f.Id == id) return f;
            return null;
        }
    }
}
