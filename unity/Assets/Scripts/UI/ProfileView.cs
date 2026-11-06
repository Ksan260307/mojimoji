using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// もじっこ の プロフィール（書いた日・書いた人・じょうずさ・せいかく・とくいわざ・いま していること・おぼえた わざ・なかよし・がったい）。
    /// 牧場では、よこ長の画面は左がわ、たて長の画面は下に カード。ずかんでは まん中にダイアログ。
    /// </summary>
    public sealed class ProfileView
    {
        readonly MojiUI _ui;
        MojiApp App => _ui.App;
        VisualElement _card;
        Label _now, _moves;
        MojiRecord _record;
        MojiCreature _creature;
        bool _modal;

        public MojiRecord Shown => _record;

        public ProfileView(MojiUI ui)
        {
            _ui = ui;
        }

        /// <summary>牧場で えらんだ もじっこ を出す（null で とじる）</summary>
        public void ShowCreature(MojiCreature c)
        {
            _creature = c;
            if (c == null)
            {
                Hide();
                return;
            }
            _record = c.Record;
            Build(false);
        }

        /// <summary>ずかんから（牧場にいない もじっこ も）</summary>
        public void ShowRecord(MojiRecord r)
        {
            _record = r;
            _creature = App.Director.Find(r.id);
            Build(true);
        }

        public void Hide()
        {
            _card?.RemoveFromHierarchy();
            _card = null;
            _record = null;
            _creature = null;
            _ui.Hud.SetCompact(false);
        }

        public void Tick()
        {
            if (_card == null) return;
            // 牧場の もじっこ が いなくなったら（がったい・おわかれ）、とじる
            if (!_modal && (_creature == null || !App.Director.Creatures.Contains(_creature)))
            {
                Hide();
                App.Director.Select(null);
                return;
            }
            if (_creature != null && _now != null)
            {
                string s = _creature.ActivityLabel;
                if (_now.text != s) _now.text = s;
                string m = MovesLabel(_record);
                if (_moves.text != m) _moves.text = m;
            }
        }

        static string MovesLabel(MojiRecord r) => $"{(r.moves != null ? r.moves.Count(id => MojiActions.Get(id) != null && !MojiActions.Get(id).Manual) : 0)} / {MojiActions.All.Count(d => !d.Manual)}";

        public void Relayout()
        {
            if (_card == null || _modal) return;
            Place(_card);
        }

        void Place(VisualElement card)
        {
            if (_ui.Portrait)
            {
                card.style.left = 20;
                card.style.right = 20;
                card.style.width = StyleKeyword.Auto;
                card.style.top = StyleKeyword.Auto;
                card.style.bottom = 30;
                card.style.maxHeight = Length.Percent(56);
            }
            else
            {
                card.style.left = 26;
                card.style.right = StyleKeyword.Auto;
                card.style.width = Mathf.Min(620, _ui.Size.x * 0.46f);
                card.style.top = 210;
                card.style.bottom = 30;
                card.style.maxHeight = StyleKeyword.None;
            }
        }

        void Build(bool modal)
        {
            _card?.RemoveFromHierarchy();
            _modal = modal;
            var r = _record;
            var traits = Personality.For(r);
            var card = Ui.Box("panel");
            card.name = "profile-card";
            _card = card;
            if (modal) card.style.width = Mathf.Min(900, _ui.Size.x * 0.92f);
            else
            {
                card.style.position = Position.Absolute;
                Place(card);
            }

            // 見出し：文字・よみ・声
            var head = Ui.Row();
            var tile = Ui.Box("tile");
            tile.style.width = 150;
            tile.style.height = 150;
            tile.style.marginLeft = 0;
            tile.style.flexShrink = 0;
            var drawing = r.ToDrawing();
            Color ink = drawing.Strokes.Count > 0 ? (Color)drawing.Strokes[0].ColorAtPoint(0) : Ui.Ink;
            var fallback = Ui.Text(r.ch, 104, ink, "tile-char");
            tile.Add(fallback);
            var thumb = new VisualElement { name = "profile-thumb", pickingMode = PickingMode.Ignore };
            Ui.Fill(thumb);
            thumb.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            tile.Add(thumb);
            App.Thumbs?.Fill(thumb, r, fallback);
            if (r.IsCombined)
            {
                var crown = new Icon(IconKind.Star, new Color32(255, 196, 0, 255));
                crown.style.position = Position.Absolute;
                crown.style.right = 6;
                crown.style.top = 6;
                crown.style.width = 36;
                crown.style.height = 36;
                tile.Add(crown);
            }
            head.Add(tile);
            var names = Ui.Column();
            names.style.alignItems = Align.FlexStart;
            names.style.flexGrow = 1;
            names.style.flexShrink = 1;
            names.style.minWidth = 0;
            names.style.overflow = Overflow.Hidden;
            names.style.marginLeft = 16;
            var reading = Ui.Text("「" + r.reading + "」", 46, Ui.Ink);
            reading.style.whiteSpace = WhiteSpace.Normal;
            names.Add(reading);
            var temper = Ui.Text(Personality.TemperLabel(traits.Temper), 28, new Color32(255, 128, 168, 255));
            temper.style.whiteSpace = WhiteSpace.Normal;
            names.Add(temper);
            if (r.hasVoice)
            {
                // こどもが いれた よみの こえ（もじっこ は しゃべらない。きくのは このボタンだけ）。
                // せまいカード（iPad の よこ）でも はみ出さないよう、よみの下に
                var voice = Ui.Button("こえ", IconKind.Speaker, Ui.Red, () =>
                {
                    var clip = App.Store.LoadVoice(r.id, App.Settings.VoiceGain);
                    if (clip != null) App.Audio.PlayVoice(clip, 1f, true);
                }, 72, 38, Color.white);
                voice.name = "profile-voice";
                voice.style.marginTop = 6;
                names.Add(voice);
            }
            head.Add(names);
            var close = Ui.Round(IconKind.Close, Ui.Gray, () =>
            {
                if (modal) _ui.CloseModal();
                Hide();
                App.Director.Select(null);
            }, 80);
            close.style.marginLeft = 12;
            close.style.flexShrink = 0;
            close.style.alignSelf = Align.FlexStart;
            head.Add(close);
            card.Add(head);

            // くわしく
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            scroll.style.marginTop = 10;
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            if (modal) scroll.style.maxHeight = 460;
            Label Line(IconKind icon, Color color, string label, string value)
            {
                var row = Ui.Row();
                row.style.marginTop = 6;
                row.style.marginBottom = 6;
                var ic = new Icon(icon, color);
                ic.style.width = 42;
                ic.style.height = 42;
                row.Add(ic);
                var l = Ui.Text(label, 24, new Color32(140, 120, 150, 255));
                l.style.width = 170;
                l.style.marginLeft = 10;
                l.style.flexShrink = 0;
                row.Add(l);
                var v = Ui.Text(value, 28, Ui.Ink);
                v.style.flexShrink = 1;
                v.style.whiteSpace = WhiteSpace.Normal;
                row.Add(v);
                scroll.Add(row);
                return v;
            }
            Line(IconKind.Person, Ui.Blue, "かいたひと", string.IsNullOrEmpty(r.authorName) ? "？" : r.authorName);
            Line(IconKind.Pencil, Ui.Orange, "かいたひ", r.DateLabel());
            var starsRow = Ui.Row();
            starsRow.style.marginTop = 6;
            var si = new Icon(IconKind.Star, Ui.Yellow);
            si.style.width = 42;
            si.style.height = 42;
            starsRow.Add(si);
            var sl = Ui.Text("じょうずさ", 24, new Color32(140, 120, 150, 255));
            sl.style.width = 170;
            sl.style.marginLeft = 10;
            starsRow.Add(sl);
            var res = new SimilarityScorer.Result { Score = r.score };
            starsRow.Add(Ui.Stars(Mathf.Max(1, res.Stars(App.Settings.threshold)), 3, 40));
            if (App.Settings.showPercent) starsRow.Add(Ui.Text($"  {res.Percent}%", 26, Ui.Ink));
            scroll.Add(starsRow);
            Line(IconKind.Heart, Ui.Pink, "せいかく", Personality.TemperDescription(traits.Temper));
            Line(IconKind.Note, Ui.Purple, "とくいわざ", Personality.StyleLabel(traits.Style));
            _now = _creature != null ? Line(IconKind.Play, Ui.Green, "いま", _creature.ActivityLabel) : null;
            _moves = Line(IconKind.Book, Ui.Blue, "おぼえた わざ", MovesLabel(r));
            string friendId = r.BestFriend();
            if (friendId != null)
            {
                var f = App.Records.FirstOrDefault(x => x.id == friendId);
                if (f != null) Line(IconKind.Group, Ui.Orange, "なかよし", $"「{f.ch}」（{r.FriendCount(friendId)}かい いっしょに あそんだ）");
            }
            if (r.IsCombined)
            {
                var parts = r.parts.Select(id => App.Store.Load(id)).Where(x => x != null).Select(x => x.ch).ToList();
                Line(IconKind.Merge, Ui.Yellow, "がったい", string.Join(" + ", parts) + " = " + r.ch);
            }
            if (!r.IsActive) Line(IconKind.Home, Ui.Gray, "いまは", "がったいして ほかの もじの なか");
            else if (_creature == null) Line(IconKind.Home, Ui.Gray, "いまは", "こやで おやすみちゅう");
            card.Add(scroll);

            // ボタン
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            buttons.style.marginTop = 8;
            buttons.style.flexShrink = 0;
            void Add(VisualElement b)
            {
                Ui.Margin(b, 5);
                buttons.Add(b);
            }
            if (_creature != null)
            {
                var c = _creature;
                Add(Ui.Button("ついていく", IconKind.Follow, Ui.Blue, () =>
                {
                    if (modal) { _ui.CloseModal(); _ui.CloseScreen(); }
                    App.Director.Select(c);
                    App.Cam.Follow = c.transform;
                    App.Cam.Distance = Mathf.Min(App.Cam.Distance, 9f);
                }, 88, 42));
                Add(Ui.Button("よぶ", IconKind.Group, Ui.Orange, () =>
                {
                    if (modal) { _ui.CloseModal(); _ui.CloseScreen(); }
                    App.Director.Call(c);
                }, 88, 42));
                var opts = App.Director.MergeOptions(c);
                if (opts.Count > 0)
                {
                    Add(Ui.Button($"がったい→{opts[0].combo.Result}", IconKind.Merge, Ui.Yellow, () =>
                    {
                        if (modal) { _ui.CloseModal(); _ui.CloseScreen(); }
                        if (!App.Director.TryMerge(c)) _ui.Toast("いまは がったい できないみたい");
                    }, 88, 42, Ui.Ink));
                }
                if (r.IsCombined)
                    Add(Ui.Button("わかれる", IconKind.Split, Ui.Purple, () =>
                    {
                        if (modal) _ui.CloseModal();
                        App.Director.Split(c);
                        Hide();
                    }, 88, 42));
            }
            else if (r.IsActive)
            {
                Add(Ui.Button("まきばに よぶ", IconKind.Home, Ui.Green, () =>
                {
                    _ui.CloseModal();
                    _ui.CloseScreen();
                    App.BringToField(r);
                }, 88, 42));
            }
            if (r.IsActive)
            {
                var del = Ui.HoldButton("ながおしで おわかれ", IconKind.Trash, Ui.Red, 2f, () =>
                {
                    _ui.Confirm($"「{r.ch}」と おわかれ しますか？\n（もとに もどせません）", () =>
                    {
                        if (modal) _ui.CloseModal();
                        Hide();
                        App.DeleteRecord(r, true);
                    }, "おわかれ", "やめる");
                }, 84);
                Add(del);
            }
            card.Add(buttons);

            if (modal) _ui.ShowModal(card);
            else
            {
                _ui.ProfileLayer.Add(card);
                _ui.Hud.SetCompact(true);
            }
        }
    }
}
