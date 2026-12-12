using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// 画面ぜんたい（UI Toolkit。UXML は使わず、コードで組み立てる）。
    /// 重ね順：牧場のボタン（HUD）→ プロフィール → 書く・ずかん・せってい の画面 → タイトル → おしらせ → ダイアログ
    ///
    /// 大きさ：画面の みじかい辺が 1000 になるように かける（MojiApp.UpdatePanelScale）。
    /// よこ長（PC・タブレット・スマホのよこ）は 高さ 1000、たて長（スマホ・iPad のたて）は はば 1000。
    /// それぞれの画面は、Root の大きさ（Layout）を見て、ならびを かえる。
    /// </summary>
    public sealed class MojiUI
    {
        public readonly MojiApp App;
        public readonly VisualElement Root;
        public readonly VisualElement HudLayer;
        public readonly VisualElement ProfileLayer;
        public readonly VisualElement ScreenLayer;
        public readonly VisualElement TitleLayer;
        public readonly VisualElement ToastLayer;
        public readonly VisualElement ModalLayer;
        readonly VisualElement[] _layers;

        public HudView Hud;
        public WriteFlow Write;
        public ProfileView Profile;
        public AlbumView Album;
        public SettingsView Settings;
        public TitleView Title;
        VisualElement _toast;
        IVisualElementScheduledItem _toastHide;

        public bool SnackMode;
        public bool ScreenOpen => ScreenLayer.childCount > 0 || ModalLayer.childCount > 0 || (Title != null && Title.IsOpen);

        /// <summary>たて長の画面か（はば < 高さ）</summary>
        public bool Portrait => Size.y > Size.x * 1.05f;

        /// <summary>よこが せまい（4:3 のタブレット・たて長）</summary>
        public bool Narrow => Portrait || Size.x < 1750f;

        public Vector2 Size
        {
            get
            {
                var r = Root.contentRect;
                return float.IsNaN(r.width) || r.width < 1 ? new Vector2(1600, 1000) : new Vector2(r.width, r.height);
            }
        }

        public MojiUI(MojiApp app, VisualElement root)
        {
            App = app;
            Root = root;
            Root.Clear();
            Root.AddToClassList("root");
            if (app.Assets.styleSheet != null) Root.styleSheets.Add(app.Assets.styleSheet);
            if (app.Assets.fontBlack != null) Root.style.unityFontDefinition = FontDefinition.FromFont(app.Assets.fontBlack);
            Root.pickingMode = PickingMode.Ignore;
            Ui.PlaySe = name => App.Audio.PlaySe(name);

            HudLayer = Layer("hud");
            ProfileLayer = Layer("profile");
            ScreenLayer = Layer("screens");
            TitleLayer = Layer("title");
            ToastLayer = Layer("toast");
            ModalLayer = Layer("modal");
            _layers = new[] { HudLayer, ProfileLayer, ScreenLayer, TitleLayer, ToastLayer, ModalLayer };

            Hud = new HudView(this);
            Hud.Refresh();
            HudLayer.Add(Hud.Root);
            Profile = new ProfileView(this);
            Write = new WriteFlow(this);
            Album = new AlbumView(this);
            Settings = new SettingsView(this);
            Title = new TitleView(this);
            Root.RegisterCallback<GeometryChangedEvent>(e => Relayout());
        }

        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.AddToClassList("layer");
            Root.Add(e);
            return e;
        }

        /// <summary>
        /// スマホのノッチ・角の丸み・ホームバー（セーフエリア）の分だけ、内がわに よせる。
        /// left / top / right / bottom は、画面に対する割合（0〜1）
        /// </summary>
        public void SetSafeArea(float left, float top, float right, float bottom)
        {
            var s = Size;
            foreach (var l in _layers)
            {
                l.style.left = left * s.x;
                l.style.top = top * s.y;
                l.style.right = right * s.x;
                l.style.bottom = bottom * s.y;
            }
        }

        void Relayout()
        {
            Hud.Relayout();
            Profile.Relayout();
            Write.Relayout();
            Title.Relayout();
        }

        public void Tick(float dt)
        {
            Hud.Tick();
            Write.Tick(dt);
            Profile.Tick();
            Title.Tick(dt);
        }

        /// <summary>画面の点（左下が 0,0）が、ボタンなどの UI の上か</summary>
        public bool IsOverUi(Vector2 screen)
        {
            var panel = Root.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            var picked = panel.Pick(p);
            return picked != null && picked != Root;
        }

        // ------------------------------------------------------------------
        public void OpenScreen(VisualElement screen)
        {
            ScreenLayer.Clear();
            ScreenLayer.Add(screen);
            HudLayer.style.display = DisplayStyle.None;
            ProfileLayer.style.display = DisplayStyle.None;
            App.SetFieldInput(false);
        }

        public void CloseScreen()
        {
            ScreenLayer.Clear();
            HudLayer.style.display = DisplayStyle.Flex;
            ProfileLayer.style.display = DisplayStyle.Flex;
            App.SetFieldInput(!ScreenOpen);
            Hud.Refresh();
        }

        public void ShowModal(VisualElement content, bool closeOnDim = true)
        {
            var dim = Ui.Box("dim");
            content.style.maxWidth = Length.Percent(94);
            content.style.maxHeight = Length.Percent(94);
            dim.Add(content);
            content.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            if (closeOnDim) dim.RegisterCallback<PointerDownEvent>(e => CloseModal());
            ModalLayer.Clear();
            ModalLayer.Add(dim);
            App.SetFieldInput(false);
        }

        public void CloseModal()
        {
            ModalLayer.Clear();
            App.SetFieldInput(!ScreenOpen);
        }

        /// <summary>はい・いいえ（○ ×）のダイアログ</summary>
        public void Confirm(string message, System.Action yes, string yesLabel = "はい", string noLabel = "やめる")
        {
            var panel = Ui.Box("panel");
            panel.style.alignItems = Align.Center;
            panel.style.width = Mathf.Min(760, Size.x * 0.9f);
            var t = Ui.Text(message, 40, Ui.Ink);
            t.style.whiteSpace = WhiteSpace.Normal;
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            t.style.marginBottom = 30;
            panel.Add(t);
            var row = Ui.Row();
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.Center;
            var no = Ui.Button(noLabel, IconKind.Close, Ui.Gray, CloseModal, 110);
            Ui.Margin(no, 10);
            no.style.minWidth = 240;
            var ok = Ui.Button(yesLabel, IconKind.Check, Ui.Red, () => { CloseModal(); yes?.Invoke(); }, 110);
            Ui.Margin(ok, 10);
            ok.style.minWidth = 240;
            row.Add(no);
            row.Add(ok);
            panel.Add(row);
            ShowModal(panel);
        }

        public void Toast(string text, MojiCreature focus = null, float seconds = 4.5f)
        {
            if (_toast != null) _toast.RemoveFromHierarchy();
            _toast = Ui.Box("toast");
            _toast.style.maxWidth = Length.Percent(92);
            var l = Ui.Text(text, 30, Ui.Ink, "toast-text");
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.flexShrink = 1;
            _toast.Add(l);
            if (focus != null)
            {
                var go = Ui.Button("みにいく", IconKind.Eye, Ui.Blue, () =>
                {
                    App.Director.Select(focus);
                    App.Cam.Follow = focus.transform;
                    App.Cam.Distance = 8f;
                    _toast?.RemoveFromHierarchy();
                }, 72, 40);
                go.style.flexShrink = 0;
                _toast.Add(go);
            }
            else _toast.style.paddingRight = 30;
            _toast.style.opacity = 0;
            _toast.style.translate = new Translate(0, -30);
            ToastLayer.Add(_toast);
            var me = _toast;
            me.schedule.Execute(() =>
            {
                me.style.opacity = 1;
                me.style.translate = new Translate(0, 0);
            }).ExecuteLater(20);
            _toastHide?.Pause();
            _toastHide = me.schedule.Execute(() =>
            {
                me.style.opacity = 0;
                me.schedule.Execute(() => me.RemoveFromHierarchy()).ExecuteLater(300);
            });
            _toastHide.ExecuteLater((long)(seconds * 1000));
        }

        // ------------------------------------------------------------------
        public void OpenFieldSelect()
        {
            var panel = Ui.Box("panel");
            panel.style.alignItems = Align.Center;
            panel.Add(Ui.Text("どこで あそぶ？", 48, Ui.Ink, "title"));
            var row = Ui.Row();
            row.style.marginTop = 20;
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.Center;
            // ひろい よこ長は 1 れつ。せまい画面（たて長・4:3・正方形）は 3 こ ずつ（名前が きれない 大きさの まま）
            int count = FieldRegistry.All.Count;
            float oneRow = (Size.x * 0.9f - 100f) / count - 20f;
            bool rows = Portrait || oneRow < 240f;
            float cardW = rows ? 250f : Mathf.Min(250f, oneRow);
            float cardH = rows ? 220f : 280f;
            if (rows) row.style.maxWidth = 3 * (cardW + 20f) + 4f;
            foreach (var f in FieldRegistry.All)
            {
                var info = f;
                var card = Ui.Box("btn");
                card.style.width = cardW;
                card.style.height = cardH;
                Ui.Margin(card, 10);
                card.style.flexDirection = FlexDirection.Column;
                card.style.backgroundColor = info.Ready ? info.Color : Ui.Lighter(info.Color, 0.55f);
                Ui.SetSelected(card, info.Id == App.Settings.fieldId);
                var big = Ui.Text(info.Emoji, rows ? 84 : 100, Color.white);
                big.style.unityTextAlign = TextAnchor.MiddleCenter;
                card.Add(big);
                card.Add(Ui.Text(info.Name, 34, Color.white));
                if (!info.Ready)
                {
                    var soon = Ui.Text("じゅんびちゅう", 24, Color.white);
                    soon.style.marginTop = 6;
                    card.Add(soon);
                    var lk = new Icon(IconKind.Lock, new Color(1, 1, 1, 0.9f));
                    lk.style.position = Position.Absolute;
                    lk.style.right = 14;
                    lk.style.top = 14;
                    lk.style.width = 40;
                    lk.style.height = 40;
                    card.Add(lk);
                }
                card.AddManipulator(new Clickable(() =>
                {
                    if (!info.Ready)
                    {
                        App.Audio.PlaySe("se_lock");
                        Toast($"「{info.Name}」は もうすこし まってね");
                        return;
                    }
                    App.Audio.PlaySe("se_select");
                    CloseModal();
                    App.ChangeField(info.Id);
                }));
                row.Add(card);
            }
            panel.Add(row);
            var close = Ui.Button("とじる", IconKind.Close, Ui.Gray, CloseModal, 90);
            close.style.marginTop = 20;
            close.style.minWidth = 220;
            panel.Add(close);
            ShowModal(panel);
        }
    }

    /// <summary>牧場の画面のボタン</summary>
    public sealed class HudView
    {
        readonly MojiUI _ui;
        public readonly VisualElement Root;
        readonly Label _fieldName, _count, _snackHint;
        readonly VisualElement _snackBtn, _bl, _br, _album, _write, _tl;
        bool _compact;

        public HudView(MojiUI ui)
        {
            _ui = ui;
            Root = new VisualElement { pickingMode = PickingMode.Ignore };
            Ui.Fill(Root);
            var app = ui.App;

            // 左上：フィールド・もじっこ の数（たてに）
            _tl = Ui.Column();
            _tl.pickingMode = PickingMode.Ignore;
            _tl.style.alignItems = Align.FlexStart;
            _tl.style.position = Position.Absolute;
            _tl.style.left = 26;
            _tl.style.top = 22;
            var field = Ui.Button("ぼくじょう", IconKind.Map, Ui.Green, ui.OpenFieldSelect, 96, 50);
            _fieldName = Ui.ButtonLabel(field);
            _tl.Add(field);
            var countBox = Ui.Box("btn");
            countBox.pickingMode = PickingMode.Ignore;
            countBox.style.height = 64;
            countBox.style.marginTop = 12;
            countBox.style.backgroundColor = new Color(1, 1, 1, 0.85f);
            countBox.style.borderBottomWidth = 5;
            _count = Ui.Text("もじっこ 0", 28, Ui.Ink);
            countBox.Add(_count);
            _tl.Add(countBox);
            Root.Add(_tl);

            // 右上：ずかん・せってい（せっていは ながおし）
            var tr = Ui.Row();
            tr.pickingMode = PickingMode.Ignore;
            tr.style.position = Position.Absolute;
            tr.style.right = 26;
            tr.style.top = 22;
            _album = Ui.Button("ずかん", IconKind.Book, Ui.Purple, () => ui.Album.Open(), 96, 50);
            tr.Add(_album);
            var gear = Ui.HoldButton("", IconKind.Gear, new Color32(150, 150, 170, 255), 1.5f, () => ui.Settings.Open(), 96);
            gear.style.marginLeft = 16;
            gear.name = "settings-hold";
            tr.Add(gear);
            Root.Add(tr);

            // 下のまん中：かく
            _write = Ui.Button("かく", IconKind.Pencil, Ui.Yellow, () => ui.Write.Open(), 150, 80, Ui.Ink, "se_select");
            _write.style.position = Position.Absolute;
            _write.style.bottom = 30;
            _write.style.left = Length.Percent(50);
            _write.style.translate = new Translate(Length.Percent(-50), 0);
            _write.style.minWidth = 300;
            Ui.ButtonLabel(_write).style.fontSize = 56;
            Root.Add(_write);

            // 左下：ダンス・あつまれ・おやつ
            _bl = Ui.Row();
            _bl.pickingMode = PickingMode.Ignore;
            _bl.style.position = Position.Absolute;
            _bl.style.left = 26;
            _bl.style.bottom = 30;
            _bl.Add(Ui.Button("おどる", IconKind.Note, Ui.Pink, () => app.Director.StartParty(), 110, 56));
            _bl.Add(Ui.Button("あつまれ", IconKind.Group, Ui.Orange, () => app.Director.CallAll(), 110, 56));
            _snackBtn = Ui.Button("おやつ", IconKind.Apple, Ui.Red, ToggleSnack, 110, 56);
            _bl.Add(_snackBtn);
            Root.Add(_bl);

            _snackHint = Ui.Text("じめんを タッチして りんごを おいてね", 32, Ui.Ink);
            _snackHint.style.position = Position.Absolute;
            _snackHint.style.top = 150;
            _snackHint.style.alignSelf = Align.Center;
            _snackHint.style.backgroundColor = new Color(1, 1, 1, 0.9f);
            _snackHint.style.whiteSpace = WhiteSpace.Normal;
            _snackHint.style.maxWidth = Length.Percent(70);
            Ui.Radius(_snackHint, 24);
            Ui.Pad(_snackHint, 14);
            _snackHint.style.display = DisplayStyle.None;
            Root.Add(_snackHint);

            // 右下：カメラ
            _br = Ui.Column();
            _br.pickingMode = PickingMode.Ignore;
            _br.style.position = Position.Absolute;
            _br.style.right = 26;
            _br.style.bottom = 30;
            var zin = Ui.Round(IconKind.Plus, Color.white, () => app.Cam.ZoomStep(0.75f), 96);
            var zout = Ui.Round(IconKind.Minus, Color.white, () => app.Cam.ZoomStep(1.33f), 96);
            var home = Ui.Round(IconKind.Home, Ui.Blue, () => { app.Cam.Home(); app.Director.Select(null); }, 96);
            zout.style.marginTop = 12;
            home.style.marginTop = 12;
            _br.Add(zin);
            _br.Add(zout);
            _br.Add(home);
            Root.Add(_br);
        }

        void ToggleSnack()
        {
            _ui.SnackMode = !_ui.SnackMode;
            Ui.SetSelected(_snackBtn, _ui.SnackMode);
            _snackHint.style.display = _ui.SnackMode ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void EndSnack()
        {
            if (_ui.SnackMode) ToggleSnack();
        }

        /// <summary>プロフィールを出しているあいだは、すみのボタンを かくす（重ならないように）</summary>
        public void SetCompact(bool on)
        {
            _compact = on;
            Relayout();
        }

        /// <summary>画面の形で、ボタンのならびを かえる</summary>
        public void Relayout()
        {
            bool narrow = _ui.Narrow;
            bool portrait = _ui.Portrait;
            _bl.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            _bl.style.alignItems = narrow ? Align.FlexStart : Align.Center;
            foreach (var b in _bl.Children())
            {
                b.style.marginLeft = narrow ? 0 : 14;
                b.style.marginTop = narrow ? 12 : 0;
            }
            var albumLabel = Ui.ButtonLabel(_album);
            if (albumLabel != null) albumLabel.style.display = portrait ? DisplayStyle.None : DisplayStyle.Flex;
            _bl.style.display = _compact ? DisplayStyle.None : DisplayStyle.Flex;
            _br.style.display = _compact ? DisplayStyle.None : DisplayStyle.Flex;
            _write.style.display = _compact && narrow ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void Refresh()
        {
            // 今 いる フィールド（おわりに あそんだ フィールドで はじまる）
            var app = _ui.App;
            var info = FieldRegistry.Find(app.Field != null ? app.Field.Id : app.Settings.fieldId);
            if (info != null && _fieldName != null) _fieldName.text = info.Name;
        }

        public void Tick()
        {
            int n = _ui.App.Director != null ? _ui.App.Director.Creatures.Count : 0;
            string s = "もじっこ " + n;
            if (_count.text != s) _count.text = s;
        }
    }
}
