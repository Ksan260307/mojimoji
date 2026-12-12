using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Mojimoji.EditorTools
{
    /// <summary>
    /// プロジェクトを一発で組み立てるセットアップ（しゃくとりの森と同じ方式）。
    /// URP の設定・マテリアル・音とフォントの取りこみ・UI のパネル・アセット一覧（Resources/MojiAssets）・シーン（Main.unity）を作る。
    ///   メニュー: Mojimoji/Setup Project
    ///   バッチ  : Unity -batchmode -executeMethod Mojimoji.EditorTools.ProjectSetup.RunBatch
    /// 何度実行しても同じ結果になる（既存のアセットは GUID を保ったまま更新）。
    /// </summary>
    public static class ProjectSetup
    {
        const string Settings = "Assets/Settings";
        const string Materials = "Assets/Art/Materials";
        const string Models = "Assets/Art/Models";
        const string AudioFolder = "Assets/Audio";
        const string Fonts = "Assets/Fonts";

        [MenuItem("Mojimoji/Setup Project", priority = 0)]
        public static void Run()
        {
            EnsureFolder(Settings);
            EnsureFolder(Materials);
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Resources");
            SetupPlayerSettings();
            SetupURP();
            SetupAudioImport();
            SetupFonts();
            ReimportModels();
            var assets = SetupAssets();
            var profile = SetupVolumeProfile();
            BuildScene(assets, profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Setup] 完了しました: " + BuildScript.ScenePath);
        }

        public static void RunBatch()
        {
            try
            {
                Run();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static T LoadOrCreate<T>(string path, Func<T> create) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = create();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        // ------------------------------------------------------------------
        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "Ksan";
            PlayerSettings.productName = "Mojimoji Bokujo";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.template = "PROJECT:Mojimoji";
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.showDiagnostics = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 800;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
            // マイク（エディタ・PC 版）
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_Standard);

            // 新しい Input System のみを使う
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = ps.FindProperty("activeInputHandler");
            if (input != null) input.intValue = 1;
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetupURP()
        {
            var postData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            var rd = LoadOrCreate($"{Settings}/MojiRenderer.asset", () =>
            {
                var r = ScriptableObject.CreateInstance<UniversalRendererData>();
                r.postProcessData = postData;
                return r;
            });
            if (rd.postProcessData == null) rd.postProcessData = postData;
            rd.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(rd);

            var urp = LoadOrCreate($"{Settings}/MojiURP.asset", () => UniversalRenderPipelineAsset.Create(rd));
            var so = new SerializedObject(urp);
            void B(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; else Debug.LogWarning("URP field not found: " + n); }
            void I(string n, int v) { var p = so.FindProperty(n); if (p != null) { if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = v; else p.intValue = v; } else Debug.LogWarning("URP field not found: " + n); }
            void F(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; else Debug.LogWarning("URP field not found: " + n); }
            B("m_RequireDepthTexture", false);
            B("m_RequireOpaqueTexture", false);
            B("m_SupportsHDR", true);
            I("m_MSAA", 4);
            F("m_RenderScale", 1f);
            B("m_MainLightShadowsSupported", true);
            I("m_MainLightShadowmapResolution", 2048);
            I("m_AdditionalLightsRenderingMode", 0);
            B("m_AdditionalLightShadowsSupported", false);
            F("m_ShadowDistance", 72f);
            I("m_ShadowCascadeCount", 1);
            F("m_ShadowDepthBias", 1.0f);
            F("m_ShadowNormalBias", 0.8f);
            B("m_SoftShadowsSupported", true);
            B("m_UseSRPBatcher", true);
            B("m_SupportsDynamicBatching", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetupAudioImport()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is AudioImporter imp)) continue;
                bool bgm = Path.GetFileName(p).StartsWith("bgm_");
                var s = imp.defaultSampleSettings;
                s.loadType = bgm ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = bgm ? 0.6f : 0.75f;
                imp.defaultSampleSettings = s;
                imp.forceToMono = true;
                imp.loadInBackground = bgm;
                imp.SaveAndReimport();
            }
        }

        static void SetupFonts()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Font", new[] { Fonts }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(p) is TrueTypeFontImporter imp)
                {
                    imp.fontTextureCase = FontTextureCase.Dynamic;
                    imp.includeFontData = true;
                    imp.SaveAndReimport();
                }
            }
        }

        static void ReimportModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }

        // ------------------------------------------------------------------
        static Material Mat(string name, string shader, Action<Material> setup)
        {
            string path = $"{Materials}/{name}.mat";
            var sh = Shader.Find(shader);
            if (sh == null) throw new Exception("Shader not found: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Keyword(Material m, string kw, string prop, bool on)
        {
            m.SetFloat(prop, on ? 1 : 0);
            if (on) m.EnableKeyword(kw);
            else m.DisableKeyword(kw);
        }

        static MojiAssets SetupAssets()
        {
            var a = LoadOrCreate("Assets/Resources/MojiAssets.asset", () => ScriptableObject.CreateInstance<MojiAssets>());
            a.toon = Mat("M_Toon", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0.55f);
                m.SetFloat("_RimStrength", 0.28f);
                Keyword(m, "_WIND", "_Wind", false);
            });
            a.toonWind = Mat("M_ToonWind", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0.45f);
                m.SetFloat("_WindStrength", 0.35f);
                m.SetFloat("_Cull", (float)CullMode.Off);
                Keyword(m, "_WIND", "_Wind", true);
            });
            a.toonFlat = Mat("M_ToonFlat", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0f);
                m.SetFloat("_RimStrength", 0f);
                m.SetFloat("_ShadowThreshold", 0.4f);
                m.SetColor("_ShadowTint", new Color(0.78f, 0.8f, 0.95f));
                Keyword(m, "_WIND", "_Wind", false);
            });
            a.cloud = Mat("M_Cloud", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0f);
                m.SetFloat("_RimStrength", 0.4f);
                m.SetColor("_EmissionColor", new Color(0.35f, 0.37f, 0.42f));
                m.SetColor("_ShadowTint", new Color(0.85f, 0.88f, 1f));
                Keyword(m, "_WIND", "_Wind", false);
            });
            a.creature = Mat("M_Creature", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0.5f);
                m.SetFloat("_RimStrength", 0.45f);
                m.SetFloat("_SpecularStrength", 0.55f);
                m.SetFloat("_SpecularSize", 0.06f);
                m.SetFloat("_OutlineSmoothNormals", 0f);
                m.SetColor("_ShadowTint", new Color(0.8f, 0.76f, 0.95f));
                Keyword(m, "_WIND", "_Wind", false);
            });
            a.parts = Mat("M_Parts", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0.25f);
                m.SetFloat("_RimStrength", 0.2f);
                m.SetFloat("_SpecularStrength", 0.4f);
                m.SetFloat("_ShadowThreshold", 0.35f);
                Keyword(m, "_WIND", "_Wind", false);
            });
            a.glow = Mat("M_Glow", "Mojimoji/Toon", m =>
            {
                m.SetFloat("_OutlineWidth", 0.4f);
                m.SetFloat("_RimStrength", 0.35f);
                Keyword(m, "_WIND", "_Wind", false);
                Keyword(m, "_GLOW", "_Glow", true);
            });
            a.water = Mat("M_Water", "Mojimoji/Water", m => { });
            a.unlit = Mat("M_Unlit", "Mojimoji/Unlit", m => { });
            a.sky = Mat("M_Sky", "Mojimoji/Sky", m => { });
            foreach (var mat in new[] { a.toon, a.toonWind, a.toonFlat, a.cloud, a.creature, a.parts, a.glow }) mat.enableInstancing = true;

            a.models.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null) a.models.Add(new MojiAssets.NamedModel { name = Path.GetFileNameWithoutExtension(p), prefab = go });
            }
            a.models = a.models.OrderBy(m => m.name).ToList();
            a.clips.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
                a.clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid)));
            a.clips = a.clips.Where(c => c != null).OrderBy(c => c.name).ToList();
            a.fontBold = AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/MojiSans-Bold.ttf");
            a.fontBlack = AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/MojiSans-Black.ttf");
            a.styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/UI/Mojimoji.uss");
            a.panelSettings = SetupPanelSettings();
            EditorUtility.SetDirty(a);
            Debug.Log($"[Setup] models={a.models.Count} clips={a.clips.Count}");
            return a;
        }

        static PanelSettings SetupPanelSettings()
        {
            EnsureFolder("Assets/UI");
            string tssPath = "Assets/UI/MojiTheme.tss";
            if (!File.Exists(tssPath))
            {
                File.WriteAllText(tssPath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(tssPath);
            }
            var panel = LoadOrCreate("Assets/UI/MojiPanel.asset", () => ScriptableObject.CreateInstance<PanelSettings>());
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tssPath);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1600, 1000);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.sortingOrder = 0;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        static VolumeProfile SetupVolumeProfile()
        {
            string path = $"{Settings}/MojiPost.asset";
            var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.6f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.2f);
            ca.contrast.Override(4f);
            ca.saturation.Override(16f);
            foreach (var c in profile.components)
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        // ------------------------------------------------------------------
        static void BuildScene(MojiAssets assets, VolumeProfile profile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sunGo.transform.rotation = Quaternion.Euler(50f, -32f, 0f);

            RenderSettings.skybox = assets.sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.84f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.8f, 0.66f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.46f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.8f, 0.9f, 0.98f);
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 260f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<OrbitCamera>();
            camGo.transform.position = new Vector3(0f, 12f, -18f);
            camGo.transform.rotation = Quaternion.Euler(35f, 0f, 0f);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            var appGo = new GameObject("App");
            var doc = appGo.AddComponent<UIDocument>();
            doc.panelSettings = assets.panelSettings;
            var app = appGo.AddComponent<MojiApp>();
            app.Document = doc;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EditorSceneManager.SaveScene(scene, BuildScript.ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BuildScript.ScenePath, true) };
        }
    }
}
