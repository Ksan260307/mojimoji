using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// 書く画面のながれ：
    ///   だれが かく？ → どの もじ？ → かく（お手本を見ながら）→ できた！（近似率）→ こえで よみを いれる → まきばへ
    /// 近似率が Settings.threshold（ふつう 30%）以上なら、立体になって牧場へ。たりなければ「おしい！」で、かきなおせる。
    /// </summary>
    public sealed class WriteFlow
    {
        readonly MojiUI _ui;
        MojiApp App => _ui.App;
        readonly VisualElement _screen;
        readonly VisualElement _body;
        readonly Label _title;
        readonly VisualElement _back;
        readonly VisualElement _authorChip;

        enum Step { Author, Pick, Draw, Voice }
        Step _step;
        MojiCategory _category = MojiCategory.Hiragana;
        CatalogEntry _entry;
        string _authorId;

        // かく
        public DrawingCanvas Canvas { get; private set; }
        readonly List<VisualElement> _swatches = new List<VisualElement>();
        readonly List<VisualElement> _widthBtns = new List<VisualElement>();
        VisualElement _eraserBtn, _undoBtn, _redoBtn, _clearBtn, _eyeBtn;
        public SimilarityScorer.Result LastResult { get; private set; }
        public MojiRecord LastRecord { get; private set; }

        // こえ
        VoiceRecorder _recorder;
        VisualElement _micBtn, _micRing, _playBtn, _okBtn;
        Label _micHint;
        float[] _voice;
        int _voiceRate;
        float _lastTick;

        public bool IsOpen => _screen.parent != null;
        public bool IsDrawing => IsOpen && _step == Step.Draw;
        public VisualElement Screen => _screen;

        /// <summary>いまの画面の ならびを、画面の形（たて長・よこ長）に あわせる</summary>
        System.Action _relayout;

        public void Relayout() => _relayout?.Invoke();

        bool Portrait => _ui.Portrait;

        public WriteFlow(MojiUI ui)
        {
            _ui = ui;
            _screen = Ui.Box("screen");
            _screen.style.backgroundColor = (Color)new Color32(255, 244, 214, 255);
            var top = Ui.Row();
            top.style.height = 130;
            top.style.paddingLeft = 26;
            top.style.paddingRight = 26;
            top.style.paddingTop = 18;
            _back = Ui.Round(IconKind.Back, Color.white, Back, 100);
            top.Add(_back);
            _title = Ui.Text("", 48, Ui.Ink, "title");
            _title.style.flexGrow = 1;
            top.Add(_title);
            _authorChip = Ui.Button("だれ", IconKind.Person, Ui.Blue, () => ShowAuthor(), 90, 46);
            top.Add(_authorChip);
            _screen.Add(top);
            _body = new VisualElement();
            _body.style.flexGrow = 1;
            _screen.Add(_body);
        }

        public void Open(MojiCategory? category = null)
        {
            if (category.HasValue) _category = category.Value;
            _authorId = App.Settings.lastAuthorId;
            _ui.OpenScreen(_screen);
            App.Audio.PlayBgm("bgm_write");
            if (App.Settings.authors.Count > 1) ShowAuthor();
            else ShowPick();
        }

        public void Close()
        {
            _recorder?.Cancel();
            _recorder = null;
            App.Audio.Duck(false);
            _ui.CloseScreen();
            App.Audio.PlayBgm(App.FieldBgm);
        }

        void Back()
        {
            switch (_step)
            {
                case Step.Draw: ShowPick(); break;
                case Step.Voice: Release(); break;
                default: Close(); break;
            }
        }

        void UpdateAuthorChip()
        {
            var a = App.Settings.FindAuthor(_authorId) ?? App.Settings.authors[0];
            Ui.ButtonLabel(_authorChip).text = a.name;
            _authorChip.style.backgroundColor = AuthorColor(a.color);
        }

        public static Color AuthorColor(int i)
        {
            Color[] c = { Ui.Blue, Ui.Pink, Ui.Green, Ui.Orange, Ui.Purple, new Color32(64, 196, 196, 255) };
            return c[Mathf.Abs(i) % c.Length];
        }

        // ------------------------------------------------------------------
        // だれが かく？
        // ------------------------------------------------------------------
        void ShowAuthor()
        {
            _relayout = null;
            _step = Step.Author;
            _title.text = "だれが かく？";
            _authorChip.style.display = DisplayStyle.None;
            _body.Clear();
            var center = new VisualElement();
            center.style.flexGrow = 1;
            center.style.justifyContent = Justify.Center;
            var wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.flexWrap = Wrap.Wrap;
            wrap.style.justifyContent = Justify.Center;
            center.Add(wrap);
            foreach (var a in App.Settings.authors)
            {
                var author = a;
                var b = Ui.Button(a.name, IconKind.Person, AuthorColor(a.color), () =>
                {
                    _authorId = author.id;
                    App.Settings.lastAuthorId = author.id;
                    App.SaveSettings();
                    ShowPick();
                }, 160, 80, null, "se_select");
                b.style.minWidth = 340;
                Ui.Margin(b, 18);
                Ui.ButtonLabel(b).style.fontSize = 48;
                wrap.Add(b);
            }
            _body.Add(center);
            var hint = Ui.Text("なまえは、おうちのひとが「せってい」で ふやせます", 26, new Color32(140, 120, 150, 255));
            hint.style.alignSelf = Align.Center;
            hint.style.marginBottom = 30;
            _body.Add(hint);
        }

        // ------------------------------------------------------------------
        // どの もじ？
        // ------------------------------------------------------------------
        public void ShowPick()
        {
            _relayout = null;
            _step = Step.Pick;
            _title.text = "どの もじを かく？";
            _authorChip.style.display = DisplayStyle.Flex;
            UpdateAuthorChip();
            _body.Clear();

            var tabs = Ui.Row();
            tabs.style.justifyContent = Justify.Center;
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.marginTop = 6;
            foreach (var cat in MojiCatalog.WritableCategories)
            {
                var c = cat;
                bool unlocked = MojiCatalog.IsUnlocked(c, App.Settings.kanjiLevel);
                var color = MojiCatalog.CategoryColor(c);
                var tab = Ui.Button(MojiCatalog.CategoryLabel(c), unlocked ? (IconKind?)null : IconKind.Lock, unlocked ? color : Ui.Gray, () =>
                {
                    if (!unlocked)
                    {
                        App.Audio.PlaySe("se_lock");
                        _ui.Toast("かんじは、おうちのひとに「せってい」で あけてもらってね");
                        return;
                    }
                    _category = c;
                    ShowPick();
                }, 92, 40, Color.white, unlocked ? "se_tap" : null);
                tab.AddToClassList("tab");
                if (c == _category)
                {
                    tab.style.height = 104;
                    tab.style.borderBottomWidth = 0;
                }
                else tab.style.opacity = 0.75f;
                tabs.Add(tab);
            }
            _body.Add(tabs);

            var sheet = new VisualElement();
            sheet.style.flexGrow = 1;
            sheet.style.backgroundColor = Ui.Lighter(MojiCatalog.CategoryColor(_category), 0.65f);
            sheet.style.marginLeft = 26;
            sheet.style.marginRight = 26;
            sheet.style.marginBottom = 24;
            Ui.Radius(sheet, 36);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            scroll.style.flexGrow = 1;
            scroll.touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic;
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.paddingTop = 14;
            grid.style.paddingBottom = 30;
            var written = new Dictionary<string, int>();
            foreach (var r in App.Records)
            {
                written.TryGetValue(r.ch, out int n);
                written[r.ch] = n + 1;
            }
            string group = null;
            foreach (var e in MojiCatalog.InCategory(_category))
            {
                // ぎょう（あ行・か行…）がかわったら、つめずに改行の目じるし（すきま）
                if (group != null && e.Group != group && !e.IsKanji)
                {
                    var br = new VisualElement();
                    br.style.width = Length.Percent(100);
                    br.style.height = 6;
                    grid.Add(br);
                }
                group = e.Group;
                var entry = e;
                var tile = Ui.Box("tile");
                var l = Ui.Text(e.Char, 78, Ui.Ink, "tile-char");
                tile.Add(l);
                if (written.TryGetValue(e.Char, out int count))
                {
                    var star = new Icon(IconKind.Star, new Color32(255, 196, 0, 255));
                    star.style.position = Position.Absolute;
                    star.style.right = 4;
                    star.style.top = 4;
                    star.style.width = 34;
                    star.style.height = 34;
                    tile.Add(star);
                    if (count > 1)
                    {
                        var cl = Ui.Text(count.ToString(), 20, Ui.Ink);
                        cl.style.position = Position.Absolute;
                        cl.style.right = 40;
                        cl.style.top = 6;
                        tile.Add(cl);
                    }
                }
                tile.AddManipulator(new Clickable(() =>
                {
                    App.Audio.PlaySe("se_select");
                    ShowDraw(entry);
                }));
                grid.Add(tile);
            }
            scroll.Add(grid);
            sheet.Add(scroll);
            _body.Add(sheet);
        }

        // ------------------------------------------------------------------
        // かく
        // ------------------------------------------------------------------
        public void ShowDraw(CatalogEntry entry, bool keepDrawing = false)
        {
            _step = Step.Draw;
            _entry = entry;
            _title.text = $"「{entry.Char}」を かこう";
            _authorChip.style.display = DisplayStyle.Flex;
            _body.Clear();
            var prev = keepDrawing && Canvas != null ? Canvas.History.Current : null;

            var main = new VisualElement();
            main.style.flexGrow = 1;
            main.style.flexDirection = FlexDirection.Row;
            main.style.paddingLeft = 26;
            main.style.paddingRight = 26;
            main.style.paddingBottom = 26;

            // 紙
            var paperArea = new VisualElement();
            paperArea.style.flexGrow = 1;
            paperArea.style.alignItems = Align.Center;
            paperArea.style.justifyContent = Justify.Center;
            Canvas = new DrawingCanvas();
            Canvas.style.width = 600;
            Canvas.style.height = 600;
            paperArea.Add(Canvas);
            main.Add(paperArea);
            Canvas.SetTemplate(GlyphLibrary.Get(entry.Char), entry.IsLatin, App.Settings.templateAlpha, true);
            if (prev != null) Canvas.ResetDrawing(prev);
            Canvas.Changed += RefreshTools;

            // 道具
            var tools = Ui.Box("panel");
            tools.style.width = 470;
            tools.style.marginLeft = 22;
            tools.style.alignItems = Align.Center;
            tools.style.justifyContent = Justify.SpaceBetween;

            // お手本・よみ
            var info = Ui.Row();
            var sample = Ui.Box("tile");
            sample.style.width = 120;
            sample.style.height = 120;
            sample.style.marginLeft = 0;
            sample.Add(Ui.Text(entry.Char, 76, Ui.Ink, "tile-char"));
            info.Add(sample);
            var speak = Ui.Round(IconKind.Speaker, Ui.Blue, () => App.Audio.Speak(entry.Reading, 1.15f, true), 96);
            speak.style.marginLeft = 12;
            info.Add(speak);
            _eyeBtn = Ui.Round(IconKind.Eye, Ui.Purple, () =>
            {
                Canvas.ShowTemplate = !Canvas.ShowTemplate;
                RefreshTools();
            }, 96);
            _eyeBtn.style.marginLeft = 12;
            info.Add(_eyeBtn);
            tools.Add(info);

            // 色
            var palette = new VisualElement();
            palette.style.flexDirection = FlexDirection.Row;
            palette.style.flexWrap = Wrap.Wrap;
            palette.style.justifyContent = Justify.Center;
            palette.style.width = 440;
            _swatches.Clear();
            for (int i = 0; i < PenPalette.Count; i++)
            {
                int ci = i;
                var sw = new VisualElement();
                sw.style.width = 74;
                sw.style.height = 74;
                Ui.Margin(sw, 6);
                Ui.Radius(sw, 37);
                if (i == PenPalette.Rainbow)
                {
                    // にじいろ：色のわ
                    sw.style.backgroundColor = Color.white;
                    sw.generateVisualContent += mgc =>
                    {
                        var r = sw.contentRect;
                        var p = mgc.painter2D;
                        var c = r.center;
                        float rad = Mathf.Min(r.width, r.height) * 0.5f - 2;
                        for (int k = 0; k < 12; k++)
                        {
                            p.fillColor = Color.HSVToRGB(k / 12f, 0.75f, 1f);
                            p.BeginPath();
                            p.MoveTo(c);
                            p.Arc(c, rad, Angle.Degrees(k * 30f - 90f), Angle.Degrees((k + 1) * 30f - 90f + 1f));
                            p.ClosePath();
                            p.Fill();
                        }
                    };
                }
                else sw.style.backgroundColor = (Color)PenPalette.Colors[i];
                sw.AddManipulator(new Clickable(() =>
                {
                    App.Audio.PlaySe("se_tap");
                    Canvas.ColorIndex = ci;
                    Canvas.Eraser = false;
                    RefreshTools();
                }));
                _swatches.Add(sw);
                palette.Add(sw);
            }
            tools.Add(palette);

            // 太さ
            var widths = Ui.Row();
            _widthBtns.Clear();
            for (int i = 0; i < PenPalette.Widths.Length; i++)
            {
                int wi = i;
                var b = Ui.Box("btn");
                b.style.width = 120;
                b.style.height = 96;
                Ui.Margin(b, 6);
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                float d = 16 + i * 16;
                dot.style.width = d;
                dot.style.height = d;
                Ui.Radius(dot, d / 2);
                dot.style.backgroundColor = Ui.Ink;
                b.Add(dot);
                b.AddManipulator(new Clickable(() =>
                {
                    App.Audio.PlaySe("se_tap");
                    Canvas.WidthIndex = wi;
                    RefreshTools();
                }));
                _widthBtns.Add(b);
                widths.Add(b);
            }
            tools.Add(widths);

            // 消しゴム・もどす・やりなおす・ぜんぶけす
            var ops = Ui.Row();
            _eraserBtn = Ui.Round(IconKind.Eraser, Color.white, () =>
            {
                Canvas.Eraser = !Canvas.Eraser;
                RefreshTools();
            }, 92);
            _undoBtn = Ui.Round(IconKind.Undo, Color.white, () => { if (Canvas.Undo()) App.Audio.PlaySe("se_undo"); }, 92, null, null);
            _redoBtn = Ui.Round(IconKind.Redo, Color.white, () => { if (Canvas.Redo()) App.Audio.PlaySe("se_redo"); }, 92, null, null);
            _clearBtn = Ui.Round(IconKind.Trash, Color.white, () =>
            {
                if (Canvas.History.Current.IsEmpty) return;
                _ui.Confirm("ぜんぶ けしても いい？", () =>
                {
                    Canvas.ClearAll();
                    App.Audio.PlaySe("se_clear");
                }, "けす", "やめる");
            }, 92);
            foreach (var b in new[] { _eraserBtn, _undoBtn, _redoBtn, _clearBtn })
            {
                Ui.Margin(b, 7);
                ops.Add(b);
            }
            tools.Add(ops);

            var done = Ui.Button("できた！", IconKind.Check, Ui.Green, Submit, 130, 70, Color.white, "se_select");
            done.style.width = 400;
            Ui.ButtonLabel(done).style.fontSize = 52;
            tools.Add(done);
            main.Add(tools);
            _body.Add(main);

            // たてながの画面（スマホ）では、道具を下に
            _relayout = () =>
            {
                bool portrait = Portrait;
                main.style.flexDirection = portrait ? FlexDirection.Column : FlexDirection.Row;
                tools.style.width = portrait ? Length.Percent(100) : 470;
                tools.style.flexShrink = 0;
                tools.style.marginLeft = portrait ? 0 : 22;
                tools.style.marginTop = portrait ? 18 : 0;
                tools.style.flexDirection = portrait ? FlexDirection.Row : FlexDirection.Column;
                tools.style.flexWrap = portrait ? Wrap.Wrap : Wrap.NoWrap;
                tools.style.justifyContent = portrait ? Justify.SpaceAround : Justify.SpaceBetween;
                tools.style.alignContent = portrait ? Align.Center : Align.Stretch;
                // たて長では 色を 6 こ ずつ 2 だん
                palette.style.width = portrait ? 6 * 86 : 440;
                done.style.width = portrait ? 360 : 400;
                Canvas.schedule.Execute(() => Canvas.MarkDirtyRepaint()).ExecuteLater(30);
            };
            _relayout();
            RefreshTools();
            if (App.Settings.speech) App.Audio.Speak(entry.Reading, 1.15f, true);
        }

        void RefreshTools()
        {
            if (Canvas == null) return;
            for (int i = 0; i < _swatches.Count; i++)
            {
                bool on = !Canvas.Eraser && Canvas.ColorIndex == i;
                var s = _swatches[i];
                float bw = on ? 8 : 0;
                s.style.borderTopWidth = s.style.borderBottomWidth = s.style.borderLeftWidth = s.style.borderRightWidth = bw;
                var c = new Color32(255, 196, 0, 255);
                s.style.borderTopColor = s.style.borderBottomColor = s.style.borderLeftColor = s.style.borderRightColor = (Color)c;
                s.style.scale = new Scale(on ? new Vector3(1.12f, 1.12f, 1) : Vector3.one);
            }
            for (int i = 0; i < _widthBtns.Count; i++) Ui.SetSelected(_widthBtns[i], Canvas.WidthIndex == i);
            Ui.SetSelected(_eraserBtn, Canvas.Eraser);
            Ui.SetEnabled(_undoBtn, Canvas.History.CanUndo);
            Ui.SetEnabled(_redoBtn, Canvas.History.CanRedo);
            Ui.SetEnabled(_clearBtn, !Canvas.History.Current.IsEmpty);
            var eye = _eyeBtn.Q<Icon>();
            if (eye != null) eye.Kind = Canvas.ShowTemplate ? IconKind.Eye : IconKind.EyeOff;
        }

        /// <summary>できた！：近似率をはかる</summary>
        public void Submit()
        {
            if (Canvas == null || _entry == null) return;
            var d = Canvas.History.Current;
            if (d.IsEmpty)
            {
                _ui.Toast("なにか かいてみてね");
                return;
            }
            LastResult = SimilarityScorer.Score(d, _entry.Char);
            float th = App.Settings.threshold;
            bool pass = LastResult.Score >= th;
            if (pass)
            {
                var author = App.Settings.FindAuthor(_authorId) ?? App.Settings.authors[0];
                LastRecord = MojiRecord.Create(_entry.Char, _entry.Category, _entry.Reading, d, LastResult.Score, author.id, author.name);
                App.Store.Save(LastRecord);
                App.Audio.PlaySe("se_success");
            }
            else
            {
                LastRecord = null;
                App.Audio.PlaySe("se_tryagain");
            }
            ShowResult(pass);
        }

        void ShowResult(bool pass)
        {
            var panel = Ui.Box("panel");
            panel.style.alignItems = Align.Center;
            panel.style.minWidth = 760;
            int stars = LastResult.Stars(App.Settings.threshold);
            var title = Ui.Text(pass ? (stars >= 3 ? "すごーい！" : stars == 2 ? "じょうず！" : "できたね！") : "おしい！", 72, pass ? new Color32(255, 140, 0, 255) : new Color32(120, 104, 160, 255));
            panel.Add(title);
            var st = Ui.Stars(stars, 3, 110);
            st.style.marginTop = 10;
            st.style.marginBottom = 10;
            // ★ が ぽん ぽん と出る
            int k = 0;
            foreach (var child in st.Children())
            {
                var c = child;
                c.style.scale = new Scale(Vector3.zero);
                c.style.transitionProperty = new List<StylePropertyName> { new StylePropertyName("scale") };
                c.style.transitionDuration = new List<TimeValue> { new TimeValue(0.25f, TimeUnit.Second) };
                int idx = k;
                c.schedule.Execute(() =>
                {
                    c.style.scale = new Scale(Vector3.one);
                    App.Audio.PlaySe("se_pop", 1f + 0.12f * idx);
                }).ExecuteLater(150 + idx * 220);
                k++;
            }
            panel.Add(st);
            if (App.Settings.showPercent)
            {
                var pct = Ui.Text($"おてほんに にているのは {LastResult.Percent}%", 30, new Color32(120, 104, 130, 255));
                pct.style.marginBottom = 18;
                panel.Add(pct);
            }
            var msg = Ui.Text(pass ? "まきばで うごきだすよ！" : "もういちど かいてみよう", 38, Ui.Ink);
            msg.style.marginBottom = 26;
            panel.Add(msg);
            var row = Ui.Row();
            if (pass)
            {
                var voice = Ui.Button("こえを いれる", IconKind.Mic, Ui.Red, () => { _ui.CloseModal(); ShowVoice(); }, 120, 60, Color.white, "se_select");
                voice.style.minWidth = 320;
                voice.style.marginRight = 24;
                row.Add(voice);
                var go = Ui.Button("まきばへ", IconKind.Home, Ui.Green, () => { _ui.CloseModal(); Release(); }, 120, 60, Color.white, "se_select");
                go.style.minWidth = 300;
                row.Add(go);
            }
            else
            {
                var again = Ui.Button("かきなおす", IconKind.Pencil, Ui.Yellow, () => _ui.CloseModal(), 120, 60, Ui.Ink);
                again.style.minWidth = 320;
                again.style.marginRight = 24;
                row.Add(again);
                var fresh = Ui.Button("さいしょから", IconKind.Trash, Ui.Gray, () =>
                {
                    _ui.CloseModal();
                    Canvas.ClearAll();
                    if (!Canvas.ShowTemplate) Canvas.ShowTemplate = true;
                    RefreshTools();
                }, 120, 60);
                fresh.style.minWidth = 300;
                row.Add(fresh);
            }
            panel.Add(row);
            _ui.ShowModal(panel, false);
        }

        // ------------------------------------------------------------------
        // こえ
        // ------------------------------------------------------------------
        /// <summary>こえの画面（テストからも よぶ）</summary>
        public void ShowVoice()
        {
            _relayout = null;
            _step = Step.Voice;
            _title.text = "なんて よむのかな？";
            _authorChip.style.display = DisplayStyle.None;
            _body.Clear();
            _voice = null;
            var col = Ui.Column();
            col.style.flexGrow = 1;
            col.style.justifyContent = Justify.Center;

            var row = Ui.Row();
            var tile = Ui.Box("tile");
            tile.style.width = 170;
            tile.style.height = 170;
            tile.Add(Ui.Text(_entry.Char, 116, Ui.Ink, "tile-char"));
            row.Add(tile);
            var reading = Ui.Text("「" + _entry.Reading + "」", 64, Ui.Ink);
            reading.style.whiteSpace = WhiteSpace.Normal;
            reading.style.flexShrink = 1;
            reading.style.marginLeft = 30;
            row.Add(reading);
            var hear = Ui.Round(IconKind.Speaker, Ui.Blue, () => App.Audio.Speak(_entry.Reading, 1.15f, true), 100);
            hear.style.marginLeft = 20;
            row.Add(hear);
            col.Add(row);

            var micWrap = new VisualElement();
            micWrap.style.width = 220;
            micWrap.style.height = 220;
            micWrap.style.marginTop = 16;
            micWrap.style.alignItems = Align.Center;
            micWrap.style.justifyContent = Justify.Center;
            _micRing = new VisualElement { pickingMode = PickingMode.Ignore };
            _micRing.style.position = Position.Absolute;
            _micRing.style.width = 200;
            _micRing.style.height = 200;
            Ui.Radius(_micRing, 100);
            _micRing.style.backgroundColor = new Color(1f, 0.4f, 0.4f, 0.3f);
            micWrap.Add(_micRing);
            _micBtn = Ui.Round(IconKind.Mic, Ui.Red, ToggleRecord, 170, Color.white, null);
            micWrap.Add(_micBtn);
            col.Add(micWrap);
            _micHint = Ui.Text("マイクを おして、こえで いってみよう", 34, Ui.Ink);
            _micHint.style.marginTop = 10;
            col.Add(_micHint);

            var actions = Ui.Row();
            actions.style.marginTop = 26;
            _playBtn = Ui.Button("きく", IconKind.Play, Ui.Blue, PlayRecorded, 110, 56);
            _playBtn.style.minWidth = 220;
            _playBtn.style.marginRight = 20;
            _okBtn = Ui.Button("これで いい！", IconKind.Check, Ui.Green, SaveVoiceAndRelease, 110, 56, Color.white, "se_select");
            _okBtn.style.minWidth = 320;
            actions.Add(_playBtn);
            actions.Add(_okBtn);
            col.Add(actions);
            var skip = Ui.Button("こえなしで まきばへ", IconKind.Home, Ui.Gray, Release, 84, 44);
            skip.style.marginTop = 22;
            col.Add(skip);
            _body.Add(col);
            RefreshVoice();
        }

        void ToggleRecord()
        {
            if (_recorder != null && (_recorder.Current == VoiceRecorder.State.Recording || _recorder.Current == VoiceRecorder.State.Waiting))
            {
                StopRecord();
                return;
            }
            _recorder = new VoiceRecorder();
            App.Audio.StopVoice();
            App.Audio.PlaySe("se_rec_start");
            App.Audio.Duck(true);
            _recorder.Start();
            _lastTick = Time.unscaledTime;
            RefreshVoice();
        }

        void StopRecord()
        {
            if (_recorder == null) return;
            _recorder.Stop();
            App.Audio.Duck(false);
            App.Audio.PlaySe("se_rec_stop");
            if (_recorder.Current == VoiceRecorder.State.Done)
            {
                _voice = _recorder.Samples;
                _voiceRate = _recorder.SampleRate;
                PlayRecorded();
            }
            RefreshVoice();
        }

        void PlayRecorded()
        {
            if (_voice == null || _voice.Length == 0) return;
            var s = VoiceRecorder.WithGain(_voice, App.Settings.VoiceGain);
            var clip = AudioClip.Create("preview", s.Length, 1, _voiceRate, false);
            clip.SetData(s, 0);
            App.Audio.PlayVoice(clip, 1f, true);
        }

        void RefreshVoice()
        {
            if (_micBtn == null) return;
            var st = _recorder?.Current ?? VoiceRecorder.State.Idle;
            bool rec = st == VoiceRecorder.State.Recording;
            var icon = _micBtn.Q<Icon>();
            if (icon != null) icon.Kind = rec || st == VoiceRecorder.State.Waiting ? IconKind.Stop : IconKind.Mic;
            if (st == VoiceRecorder.State.Unavailable)
                _micHint.text = "マイクが つかえないみたい（こえなしでも だいじょうぶ）";
            else if (st == VoiceRecorder.State.Waiting)
                _micHint.text = "マイクを つかっても いいか きいているよ";
            else if (rec)
                _micHint.text = $"「{_entry.Reading}」って いってね";
            else if (_voice != null)
                _micHint.text = "とれたよ！ きいてみる？";
            else
                _micHint.text = "マイクを おして、こえで いってみよう";
            Ui.SetEnabled(_playBtn, _voice != null && !rec);
            Ui.SetEnabled(_okBtn, _voice != null && !rec);
        }

        public void Tick(float dt)
        {
            if (_recorder == null || _step != Step.Voice) return;
            float now = Time.unscaledTime;
            float d = now - _lastTick;
            _lastTick = now;
            var before = _recorder.Current;
            _recorder.Tick(d);
            if (_recorder.Current == VoiceRecorder.State.Recording)
            {
                float s = 1f + Mathf.Clamp01(_recorder.Level * 6f) * 0.35f + Mathf.Sin(now * 6f) * 0.03f;
                _micRing.style.scale = new Scale(new Vector3(s, s, 1));
            }
            else _micRing.style.scale = new Scale(Vector3.one);
            if (before == VoiceRecorder.State.Recording && _recorder.Current != VoiceRecorder.State.Recording)
            {
                // じかんで とまった
                App.Audio.Duck(false);
                App.Audio.PlaySe("se_rec_stop");
                if (_recorder.Current == VoiceRecorder.State.Done)
                {
                    _voice = _recorder.Samples;
                    _voiceRate = _recorder.SampleRate;
                    PlayRecorded();
                }
            }
            if (before != _recorder.Current) RefreshVoice();
        }

        void SaveVoiceAndRelease()
        {
            if (LastRecord != null && _voice != null && _voice.Length > 0)
            {
                App.Store.SaveVoice(LastRecord.id, _voice, _voiceRate);
                LastRecord.hasVoice = true;
                App.Store.Save(LastRecord);
            }
            Release();
        }

        /// <summary>まきばへ：画面をとじて、空から もじっこ がおりてくる</summary>
        public void Release()
        {
            _recorder?.Cancel();
            _recorder = null;
            var r = LastRecord;
            LastRecord = null;
            Close();
            if (r != null) App.OnRecordAdded(r, true);
        }
    }
}
