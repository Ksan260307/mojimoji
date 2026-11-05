using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mojimoji.EditorTools
{
    /// <summary>
    /// Blender から出力した FBX の取り込み設定（しゃくとりの森と同じ方式）。
    /// 輪郭線（裏面法）を角のある形でも とぎれさせないよう、位置ごとに平均した法線を UV3 に書きこむ。
    /// 草をまとめる（CombineMeshes）・地面の当たり判定（MeshCollider）のため、読めるようにしておく。
    /// </summary>
    public class ModelImportSettings : AssetPostprocessor
    {
        const string ModelFolder = "Assets/Art/Models";

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.isReadable = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.generateSecondaryUV = false;
            mi.weldVertices = true;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelFolder)) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) WriteSmoothNormals(mf.sharedMesh);
        }

        public static void WriteSmoothNormals(Mesh mesh)
        {
            var verts = mesh.vertices;
            var norms = mesh.normals;
            if (norms == null || norms.Length != verts.Length) return;
            var sum = new Dictionary<Vector3Int, Vector3>();
            const float q = 10000f;
            var keys = new Vector3Int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(verts[i].x * q), Mathf.RoundToInt(verts[i].y * q), Mathf.RoundToInt(verts[i].z * q));
                keys[i] = k;
                sum.TryGetValue(k, out var s);
                sum[k] = s + norms[i];
            }
            var smooth = new List<Vector3>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 n = sum[keys[i]];
                smooth.Add(n.sqrMagnitude > 1e-8f ? n.normalized : norms[i]);
            }
            mesh.SetUVs(3, smooth);
        }
    }
}
