using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// もじもじ牧場のはじまり（シーンの「App」）。保存・音・フィールド・カメラ・もじっこ・画面をつなぐ。
    /// ブラウザの jslib からは SendMessage("App", "OnPageHidden") がとどく。
    /// </summary>
    public sealed class MojiApp : MonoBehaviour
    {
        public static MojiApp Instance { get; private set; }

        [Tooltip("UI を出す UIDocument（なければ、つくる）")]
        public UIDocument Document;
        [Tooltip("テスト用：保存先（空なら persistentDataPath/mojimoji）")]
        public string StoreRootOverride;
        [Tooltip("はじめに タイトル画面を出す（テストでは けす）")]
        public bool ShowTitleOnBoot = true;

        public MojiAssets Assets { get; private set; }
        public SaveStore Store { get; private set; }
        public AppSettings Settings { get; private set; }
        public AudioService Audio { get; private set; }
        public List<MojiRecord> Records { get; private set; } = new List<MojiRecord>();
        public Field Field { get; private set; }
        public CreatureDirector Director { get; private set; }
        public OrbitCamera Cam { get; private set; }
        public MojiUI UI { get; private set; }
        public Thumbnails Thumbs { get; private set; }
        public bool Ready { get; private set; }
        /// <summary>?demo つきで ひらいた（見本の もじっこ がいる、べつの保存先）</summary>
        public bool Demo { get; private set; }

        Transform _world;
        float _windPhase;
        TitleStage _titleStage;
        PanelSettings _panel;
        Vector2Int _panelFor;
        Rect _safeFor;

        void Awake()
        {
            Instance = this;
            gameObject.name = "App";
            Application.targetFrameRate = 60;
        }

        void Start()
        {
            if (!Ready) Boot();
        }

        public void Boot()
        {
            Assets = MojiAssets.Load();
            Demo = string.IsNullOrEmpty(StoreRootOverride) && IsDemoUrl(Application.absoluteURL);
            string root = !string.IsNullOrEmpty(StoreRootOverride) ? StoreRootOverride
                : Demo ? System.IO.Path.Combine(Application.persistentDataPath, DemoFolder(DemoCount(Application.absoluteURL))) : null;
            Store = new SaveStore(root);
            Settings = Store.LoadSettings();
            Records = Store.LoadAll();
            MojiCatalog.EnsureLoaded();
            GlyphLibrary.EnsureLoaded();
            if (Demo && Records.Count == 0) SeedDemo(DemoCount(Application.absoluteURL));

            Audio = gameObject.GetComponent<AudioService>() ?? gameObject.AddComponent<AudioService>();
            Audio.Init(Assets);
            ApplyAudioSettings();

            var camGo = Camera.main != null ? Camera.main.gameObject : new GameObject("Main Camera", typeof(Camera));
            if (camGo.tag != "MainCamera") camGo.tag = "MainCamera";
            if (camGo.GetComponent<AudioListener>() == null && FindAnyObjectByType<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            Cam = camGo.GetComponent<OrbitCamera>() ?? camGo.AddComponent<OrbitCamera>();

            _world = new GameObject("World").transform;
            var dirGo = new GameObject("Creatures");
            dirGo.transform.SetParent(_world, false);
            Director = dirGo.AddComponent<CreatureDirector>();

            BuildField(Settings.fieldId);
            Director.Init(this, Field, Cam, Assets);
            Thumbs = Thumbnails.Create(Assets, transform);
            // サムネイルを写す レイヤーは、牧場のカメラには 写さない
            Cam.Cam.cullingMask &= ~(1 << Thumbnails.Layer);

            if (Document == null) Document = FindAnyObjectByType<UIDocument>();
            if (Document == null)
            {
                var uiGo = new GameObject("UI");
                Document = uiGo.AddComponent<UIDocument>();
            }
            // 画面のむきで 大きさを かえるので、パネルの設定は 複製して使う（アセットを かきかえない）
            if (Assets.panelSettings != null)
            {
                _panel = Instantiate(Assets.panelSettings);
                _panel.name = "MojiPanel (runtime)";
                Document.panelSettings = _panel;
            }
            UpdatePanelScale(true);
            ApplyQuality();
            UI = new MojiUI(this, Document.rootVisualElement);
            // 牧場の おしらせは、牧場を見ているときだけ（書く・ずかん・せってい・タイトルの上には出さない）
            Director.Toast += (t, c) => { if (!UI.ScreenOpen) UI.Toast(t, c); };
            Director.SelectionChanged += c => UI.Profile.ShowCreature(c);
            Cam.IsOverUi = UI.IsOverUi;
            Cam.Tapped += OnTap;
            Cam.UserMoved += () => { if (Cam.Follow != null && Director.Selected == null) Cam.Follow = null; };

            Director.SyncWithRecords(Records, Settings.maxOnField);
            Audio.PlayBgm(FieldBgm);
            WebBridge.RegisterPage();
            Ready = true;
            if (ShowTitleOnBoot) ShowTitle();
            else if (Records.Count == 0) UI.Toast("「かく」を おして、もじを かいてみよう！", null, 6f);
        }

        // ------------------------------------------------------------------
        // タイトル
        // ------------------------------------------------------------------
        public bool TitleShowing => UI != null && UI.Title.IsOpen;

        public void ShowTitle()
        {
            Director.Select(null);
            UI.Title.Show();
            if (_titleStage == null) _titleStage = TitleStage.Create(this);
            SetFieldInput(false);
        }

        /// <summary>タイトルの「はじめる」</summary>
        public void StartFromTitle()
        {
            if (!TitleShowing) return;
            if (_titleStage != null)
            {
                _titleStage.Finish();
                _titleStage = null;
            }
            UI.Title.Hide();
            Audio.PlaySe("se_sparkle");
            Cam.Home();
            SetFieldInput(true);
            if (Records.Count == 0) UI.Toast("「かく」を おして、もじを かいてみよう！", null, 6f);
        }

        // ------------------------------------------------------------------
        // スマホ・iPad
        // ------------------------------------------------------------------
        /// <summary>画面の みじかい辺が 1000 になるように、UI の大きさを きめる（よこ長は 高さ、たて長は はば）</summary>
        void UpdatePanelScale(bool force = false)
        {
            if (_panel == null) return;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (!force && size == _panelFor) return;
            _panelFor = size;
            bool portrait = size.y > size.x;
            _panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panel.referenceResolution = portrait ? new Vector2Int(1000, 1600) : new Vector2Int(1600, 1000);
            _panel.match = portrait ? 0f : 1f;
        }

        /// <summary>ノッチ・ホームバーをよける（WebGL はブラウザの env(safe-area-inset-*)、ほかは Screen.safeArea）</summary>
        void UpdateSafeArea()
        {
            if (UI == null) return;
            Rect key;
            float l, t, r, b;
#if UNITY_WEBGL && !UNITY_EDITOR
            l = WebBridge.SafeInset(0);
            t = WebBridge.SafeInset(1);
            r = WebBridge.SafeInset(2);
            b = WebBridge.SafeInset(3);
            key = new Rect(l + Screen.width * 10, t + Screen.height * 10, r, b);
#else
            var sa = Screen.safeArea;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            l = sa.xMin / w;
            r = (w - sa.xMax) / w;
            b = sa.yMin / h;
            t = (h - sa.yMax) / h;
            key = new Rect(sa.x + w * 10000, sa.y + h * 10000, sa.width, sa.height);
#endif
            if (key == _safeFor) return;
            _safeFor = key;
            UI.SetSafeArea(l, t, r, b);
        }

        /// <summary>スマホ・タブレットでは、すこし かるく（アンチエイリアス・かげの距離・解像度）</summary>
        void ApplyQuality()
        {
            if (!Application.isMobilePlatform) return;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.msaaSampleCount = 2;
                urp.shadowDistance = 52f;
                urp.renderScale = 0.9f;
            }
        }

        /// <summary>URL に ?demo（?demo=1 など）がついているか</summary>
        public static bool IsDemoUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            int q = url.IndexOf('?');
            if (q < 0) return false;
            foreach (var part in url.Substring(q + 1).Split('&', '#'))
                if (part == "demo" || part.StartsWith("demo=")) return true;
            return false;
        }

        public const int DemoDefault = 20;
        public const int DemoMax = 300;

        /// <summary>?demo=150 のように 数を かくと、その数の 見本を 入れる（ためしに いっぱい ならべる）。数が ないときは 20</summary>
        public static int DemoCount(string url)
        {
            if (string.IsNullOrEmpty(url)) return DemoDefault;
            int q = url.IndexOf('?');
            if (q < 0) return DemoDefault;
            foreach (var part in url.Substring(q + 1).Split('&', '#'))
                if (part.StartsWith("demo=") && int.TryParse(part.Substring(5), out int n) && n > 1)
                    return Mathf.Clamp(n, 1, DemoMax);
            return DemoDefault;
        }

        /// <summary>見本の数ごとに、べつの 保存先（ふつうの 20 は いままでと おなじ）</summary>
        public static string DemoFolder(int count) => count == DemoDefault ? "mojimoji_demo" : "mojimoji_demo_" + count;

        /// <summary>見本の もじっこ（お手本をなぞった線で）。デモの保存先にだけ入れる</summary>
        public void SeedDemo(int count = DemoDefault)
        {
            var demoAuthors = new[] { new AuthorInfo { id = "a1", name = "けんた", color = 0 }, new AuthorInfo { id = "a2", name = "ゆい", color = 1 } };
            Settings.authors = new List<AuthorInfo>(demoAuthors);
            Settings.kanjiLevel = 2;
            Settings.EnsureDefaults();
            SaveSettings();
            var chars = new List<string> { "あ", "い", "ぬ", "ね", "こ", "の", "ふ", "し", "木", "木", "日", "月", "山", "A", "S", "1", "8", "ー", "か", "゛" };
            // もっと ほしいときは、カタログから じゅんばんに（ひらがな・カタカナ・ABC・数字・漢字）
            var more = MojiCatalog.All.Where(e => MojiCatalog.IsUnlocked(e.Category, 2) && !chars.Contains(e.Char)).ToList();
            for (int k = 0; chars.Count < count && more.Count > 0; k++) chars.Add(more[(k * 7) % more.Count].Char);
            if (chars.Count > count) chars.RemoveRange(count, chars.Count - count);
            if (count > DemoDefault) Settings.maxOnField = AppSettings.SnapFieldCount(count);
            SaveSettings();
            var rnd = new System.Random(7);
            long now = MojiRecord.NowMs();
            for (int i = 0; i < chars.Count; i++)
            {
                var e = MojiCatalog.Find(chars[i]);
                if (e == null) continue;
                int color = i % 3 == 2 ? PenPalette.Rainbow : 1 + rnd.Next(PenPalette.Colors.Length - 1);
                var d = SkeletonTracer.IdealDrawing(e.Char, color, PenPalette.Widths[rnd.Next(3)]);
                var a = demoAuthors[i % 2];
                var r = MojiRecord.Create(e.Char, e.Category, e.Reading, d, 0.6f + (float)rnd.NextDouble() * 0.38f, a.id, a.name);
                r.createdAt = now - (chars.Count - i) * 3600000L * 7;
                r.seed = rnd.Next(1, int.MaxValue);
                Store.Save(r);
                Records.Add(r);
            }
        }

        void BuildField(string id)
        {
            var info = FieldRegistry.Find(id);
            if (info == null || !info.Ready) id = "ranch";
            if (Field != null) Destroy(Field.gameObject);
            var layout = FieldLayoutData.Load(id);
            Field = FieldBuilder.Build(layout, Assets, _world);
            FieldEnvironment.Apply(layout.env, Assets.sky);
            var c = layout.camera;
            Cam.FitField(layout.playRadius);
            Cam.SetHome(new Vector3(c.x, 0.5f, c.z), c.yaw, c.pitch, c.dist);
            if (Director != null) Director.Field = Field;
        }

        /// <summary>今の フィールドの BGM（ない時は 牧場の BGM）</summary>
        public string FieldBgm
        {
            get
            {
                string b = Field != null && Field.Layout != null ? Field.Layout.bgm : null;
                return !string.IsNullOrEmpty(b) && Assets != null && Assets.Clip(b) != null ? b : "bgm_ranch";
            }
        }

        /// <summary>フィールドをかえる（もじっこ は、あたらしいフィールドに おひっこし）</summary>
        public void ChangeField(string id)
        {
            var info = FieldRegistry.Find(id);
            if (info == null || !info.Ready) return;
            if (id == Settings.fieldId && Field != null && Field.Id == id) return;
            Settings.fieldId = id;
            SaveSettings();
            Director.Clear();
            BuildField(id);
            Director.SyncWithRecords(Records, Settings.maxOnField);
            Audio.PlayBgm(FieldBgm);
            UI.Hud.Refresh();
        }

        public void SetFieldInput(bool on)
        {
            if (Cam != null) Cam.InputEnabled = on && !TitleShowing;
        }

        void OnTap(Vector2 screen)
        {
            if (UI == null || UI.ScreenOpen) return;
            if (TitleShowing) return;
            if (UI.SnackMode)
            {
                if (Cam.ScreenToGround(screen, out var p) && Field.IsInside(p, 0.3f))
                {
                    Director.DropSnack(p);
                    UI.Hud.EndSnack();
                }
                return;
            }
            var c = Director.Pick(Cam.Cam.ScreenPointToRay(screen));
            if (c != null)
            {
                Director.Select(c);
                c.OnTapped();
                Audio.PlaySe("se_select");
            }
            else Director.Select(null);
        }

        void Update()
        {
            if (!Ready) return;
            _windPhase += Time.deltaTime * (0.9f + Mathf.Sin(Time.time * 0.13f) * 0.3f);
            Shader.SetGlobalVector("_MojiWind", new Vector4(0.8f, 0.6f, 0.6f + Mathf.Sin(Time.time * 0.21f) * 0.25f, _windPhase));
            UpdatePanelScale();
            UpdateSafeArea();
            UI?.Tick(Time.deltaTime);
        }

        // ------------------------------------------------------------------
        public void SaveSettings() => Store.SaveSettings(Settings);

        public void ApplyAudioSettings()
        {
            if (Audio == null || Settings == null) return;
            Audio.BgmOn = Settings.bgm;
            Audio.SeOn = Settings.se;
        }

        /// <summary>あたらしい記録（書いた文字・がったい）。welcome なら、空からおりてくる</summary>
        public void OnRecordAdded(MojiRecord r, bool welcome)
        {
            ReplaceRecord(r);
            if (welcome)
            {
                var c = Director.Welcome(r);
                Director.Select(c);
            }
            UI?.Hud.Refresh();
        }

        public void ReplaceRecord(MojiRecord r)
        {
            int i = Records.FindIndex(x => x.id == r.id);
            if (i >= 0) Records[i] = r;
            else Records.Add(r);
        }

        public void OnRecordsChanged()
        {
            UI?.Hud.Refresh();
        }

        /// <summary>こやで やすんでいる もじっこ を、牧場によぶ（いちばん古い子が かわりに やすむ）</summary>
        public void BringToField(MojiRecord r)
        {
            var c = Director.Find(r.id);
            if (c == null)
            {
                c = Director.Welcome(r);
            }
            Director.Select(c);
        }

        /// <summary>おわかれ（記録と声をけす。がったいした文字なら、もとの文字も）</summary>
        public void DeleteRecord(MojiRecord r, bool alsoParts)
        {
            var c = Director.Find(r.id);
            if (c != null) Director.Despawn(c);
            if (alsoParts && r.parts != null)
            {
                foreach (var pid in r.parts)
                {
                    var p = Records.FirstOrDefault(x => x.id == pid) ?? Store.Load(pid);
                    if (p != null) DeleteRecord(p, true);
                }
            }
            Store.Delete(r.id);
            Thumbs?.Forget(r.id);
            Records.RemoveAll(x => x.id == r.id);
            OnRecordsChanged();
        }

        public void DeleteAll()
        {
            Director.Clear();
            Store.DeleteAll();
            Records.Clear();
            OnRecordsChanged();
        }

        // ---- ブラウザから（jslib の SendMessage）
        public void OnPageHidden()
        {
            if (!Ready) return;
            Director.FlushSaves();
            SaveSettings();
        }

        public void OnPageVisible() { }

        void OnApplicationPause(bool paused)
        {
            if (paused) OnPageHidden();
        }

        void OnApplicationQuit()
        {
            if (Ready) OnPageHidden();
        }
    }
}
