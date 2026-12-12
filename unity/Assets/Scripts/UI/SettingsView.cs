using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// せってい（おうちのひと用。牧場の はぐるまを ながおしで ひらく）。
    /// かくひと・かんじ・はんてい・お手本のこさ・おと・がったい・牧場の数・データをけす
    /// </summary>
    public sealed class SettingsView
    {
        readonly MojiUI _ui;
        MojiApp App => _ui.App;
        readonly VisualElement _screen;
        readonly VisualElement _body;

        public SettingsView(MojiUI ui)
        {
            _ui = ui;
            _screen = Ui.Box("screen");
            _screen.style.backgroundColor = (Color)new Color32(232, 244, 255, 255);
            var top = Ui.Row();
            top.style.height = 130;
            top.style.paddingLeft = 26;
            top.style.paddingRight = 26;
            top.style.paddingTop = 18;
            top.Add(Ui.Round(IconKind.Back, Color.white, Close, 100));
            var title = Ui.Text("せってい（おうちのひと）", 48, Ui.Ink, "title");
            title.style.flexGrow = 1;
            top.Add(title);
            _screen.Add(top);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            scroll.style.flexGrow = 1;
            _body = new VisualElement();
            _body.style.paddingLeft = 60;
            _body.style.paddingRight = 60;
            _body.style.paddingBottom = 60;
            scroll.Add(_body);
            _screen.Add(scroll);
        }

        public void Open()
        {
            _ui.OpenScreen(_screen);
            Refresh();
        }

        void Close()
        {
            App.SaveSettings();
            _ui.CloseScreen();
        }

        void Refresh()
        {
            var s = App.Settings;
            _body.Clear();

            // かくひと
            Section("かくひと");
            foreach (var a in s.authors.ToList())
            {
                var author = a;
                var row = Ui.Row();
                row.AddToClassList("row");
                var chip = Ui.Button(a.name, IconKind.Person, WriteFlow.AuthorColor(a.color), () =>
                {
                    author.color = (author.color + 1) % 6;
                    App.SaveSettings();
                    Refresh();
                }, 84, 42);
                chip.style.minWidth = 260;
                row.Add(chip);
                var field = new TextField { value = a.name, maxLength = 10 };
                field.AddToClassList("text-field");
                field.style.marginLeft = 16;
                field.RegisterValueChangedCallback(e =>
                {
                    var name = e.newValue.Trim();
                    if (name.Length == 0) return;
                    author.name = name;
                    App.SaveSettings();
                });
                field.RegisterCallback<FocusOutEvent>(e => Refresh());
                row.Add(field);
                if (s.authors.Count > 1)
                {
                    var del = Ui.Round(IconKind.Trash, Ui.Red, () =>
                    {
                        _ui.Confirm($"「{author.name}」を けしますか？\n（かいた もじは のこります）", () =>
                        {
                            s.authors.Remove(author);
                            s.EnsureDefaults();
                            App.SaveSettings();
                            Refresh();
                        }, "けす");
                    }, 72);
                    del.style.marginLeft = 16;
                    row.Add(del);
                }
                _body.Add(row);
            }
            var add = Ui.Button("ひとを ふやす", IconKind.Plus, Ui.Green, () =>
            {
                string id = s.NewAuthorId();
                s.authors.Add(new AuthorInfo { id = id, name = "なまえ" + s.authors.Count, color = s.authors.Count % 6 });
                App.SaveSettings();
                Refresh();
            }, 84, 42);
            add.style.alignSelf = Align.FlexStart;
            add.style.marginTop = 8;
            _body.Add(add);

            // かんじ
            Section("かんじ");
            Segments("かんじを かく", new[] { "ロック", "1ねんせい", "2ねんせいまで" }, s.kanjiLevel, i => { s.kanjiLevel = i; });
            // はんてい
            Section("もじの はんてい");
            int th = System.Array.FindIndex(AppSettings.ThresholdChoices, v => Mathf.Abs(v - s.threshold) < 0.01f);
            Segments("うごきだす めやす", new[]
            {
                $"{AppSettings.ThresholdLabels[0]}（{Mathf.RoundToInt(AppSettings.ThresholdChoices[0] * 100)}%）",
                $"{AppSettings.ThresholdLabels[1]}（{Mathf.RoundToInt(AppSettings.ThresholdChoices[1] * 100)}%）",
                $"{AppSettings.ThresholdLabels[2]}（{Mathf.RoundToInt(AppSettings.ThresholdChoices[2] * 100)}%）",
            }, th < 0 ? 1 : th, i => { s.threshold = AppSettings.ThresholdChoices[i]; });
            float[] alphas = { 0.3f, 0.5f, 0.75f };
            int ai = System.Array.FindIndex(alphas, v => Mathf.Abs(v - s.templateAlpha) < 0.05f);
            Segments("おてほんの こさ", new[] { "うすい", "ふつう", "こい" }, ai < 0 ? 1 : ai, i => { s.templateAlpha = alphas[i]; });
            Toggle("てんすう（%）を みせる", s.showPercent, v => s.showPercent = v);

            // おと
            Section("おと");
            Toggle("おんがく", s.bgm, v => { s.bgm = v; App.ApplyAudioSettings(); });
            Toggle("こうかおん", s.se, v => { s.se = v; App.ApplyAudioSettings(); });
            Toggle("おてほんの よみあげ", s.speech, v => s.speech = v);
            Segments("こえの おおきさ（ろくおん）", AppSettings.VoiceLabels, s.voiceVolume, i =>
            {
                s.voiceVolume = i;
                // ためしに ならす（いちばん あたらしい こえ）
                for (int k = App.Records.Count - 1; k >= 0; k--)
                {
                    if (!App.Records[k].hasVoice) continue;
                    var clip = App.Store.LoadVoice(App.Records[k].id, s.VoiceGain);
                    if (clip != null) App.Audio.PlayVoice(clip, 1f, true);
                    break;
                }
            });

            // まきば
            Section("まきば");
            Toggle("もじが じぶんで がったいする", s.autoMerge, v => s.autoMerge = v);
            int[] counts = AppSettings.FieldCounts;
            int ci = System.Array.IndexOf(counts, s.maxOnField);
            Segments("まきばに でる かず", counts.Select(c => c.ToString()).ToArray(), ci < 0 ? 1 : ci, i =>
            {
                s.maxOnField = counts[i];
                App.Director.SyncWithRecords(App.Records, s.maxOnField);
            });

            // データ
            Section("データ");
            var info = Ui.Text($"かいた もじ：{App.Records.Count} こ", 28, Ui.Ink);
            _body.Add(info);
            var wipe = Ui.HoldButton("ながおしで ぜんぶ けす", IconKind.Trash, Ui.Red, 2.5f, () =>
            {
                _ui.Confirm("かいた もじ と こえを、ぜんぶ けしますか？\n（もとに もどせません）", () =>
                {
                    App.DeleteAll();
                    Refresh();
                }, "ぜんぶ けす");
            }, 90);
            wipe.style.alignSelf = Align.FlexStart;
            wipe.style.marginTop = 12;
            _body.Add(wipe);
            var about = Ui.Text("もじもじ牧場 — 書いた文字が 3D になって、まきばで うごきだす。\nフォント：Noto Sans JP（SIL Open Font License）。モデル・音は、すべてこのアプリのスクリプトで作っています。", 22, new Color32(120, 110, 140, 255));
            about.style.whiteSpace = WhiteSpace.Normal;
            about.style.marginTop = 30;
            _body.Add(about);
        }

        void Section(string title)
        {
            var t = Ui.Text(title, 40, new Color32(80, 120, 200, 255));
            t.style.marginTop = 34;
            t.style.marginBottom = 6;
            _body.Add(t);
        }

        void Segments(string label, string[] options, int selected, System.Action<int> pick)
        {
            var row = Ui.Row();
            row.AddToClassList("row");
            row.style.flexWrap = Wrap.Wrap;
            var l = Ui.Text(label, 30, Ui.Ink, "row-label");
            row.Add(l);
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                bool on = i == selected;
                var b = Ui.Button(options[i], null, on ? Ui.Blue : Color.white, () =>
                {
                    pick(idx);
                    App.SaveSettings();
                    Refresh();
                }, 76, 0, on ? Color.white : Ui.Ink);
                b.AddToClassList("seg");
                row.Add(b);
            }
            _body.Add(row);
        }

        void Toggle(string label, bool value, System.Action<bool> set)
        {
            var row = Ui.Row();
            row.AddToClassList("row");
            var l = Ui.Text(label, 30, Ui.Ink, "row-label");
            l.style.width = 560;
            row.Add(l);
            var b = Ui.Button(value ? "オン" : "オフ", value ? IconKind.Check : IconKind.Close, value ? Ui.Green : Ui.Gray, () =>
            {
                set(!value);
                App.SaveSettings();
                Refresh();
            }, 76, 40);
            b.style.minWidth = 180;
            row.Add(b);
            _body.Add(row);
        }
    }
}
