using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>もじずかん：これまでに書いた文字（もじっこ）の一覧。しゅるい・書いた人で しぼれる</summary>
    public sealed class AlbumView
    {
        readonly MojiUI _ui;
        MojiApp App => _ui.App;
        readonly VisualElement _screen;
        readonly VisualElement _body;
        MojiCategory? _category;
        string _author;

        public AlbumView(MojiUI ui)
        {
            _ui = ui;
            _screen = Ui.Box("screen");
            _screen.style.backgroundColor = (Color)new Color32(240, 232, 255, 255);
            var top = Ui.Row();
            top.style.height = 130;
            top.style.paddingLeft = 26;
            top.style.paddingRight = 26;
            top.style.paddingTop = 18;
            top.Add(Ui.Round(IconKind.Back, Color.white, () => _ui.CloseScreen(), 100));
            var title = Ui.Text("もじずかん", 52, Ui.Ink, "title");
            title.style.flexGrow = 1;
            top.Add(title);
            _screen.Add(top);
            _body = new VisualElement();
            _body.style.flexGrow = 1;
            _screen.Add(_body);
        }

        public VisualElement Screen => _screen;

        public void Open()
        {
            _ui.OpenScreen(_screen);
            Refresh();
        }

        public void Refresh()
        {
            _body.Clear();
            // 書いた人
            var authors = Ui.Row();
            authors.style.justifyContent = Justify.Center;
            authors.style.flexWrap = Wrap.Wrap;
            authors.Add(Chip("みんな", Ui.Gray, _author == null, () => { _author = null; Refresh(); }));
            foreach (var a in App.Settings.authors)
            {
                var id = a.id;
                authors.Add(Chip(a.name, WriteFlow.AuthorColor(a.color), _author == id, () => { _author = id; Refresh(); }));
            }
            _body.Add(authors);

            // しゅるい
            var tabs = Ui.Row();
            tabs.style.justifyContent = Justify.Center;
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.marginTop = 8;
            tabs.Add(Chip("ぜんぶ", Ui.Purple, _category == null, () => { _category = null; Refresh(); }));
            var cats = new List<MojiCategory>(MojiCatalog.WritableCategories) { MojiCategory.Combined };
            foreach (var c in cats)
            {
                var cat = c;
                tabs.Add(Chip(MojiCatalog.CategoryLabel(c), MojiCatalog.CategoryColor(c), _category == c, () => { _category = cat; Refresh(); }));
            }
            _body.Add(tabs);

            var list = App.Records.Where(r => (_author == null || r.authorId == _author) && (_category == null || r.Category == _category))
                .OrderByDescending(r => r.createdAt).ToList();

            // すすみぐあい（そのしゅるいの文字のうち、書いたことのある数）
            string progress;
            if (_category.HasValue && _category.Value != MojiCategory.Combined)
            {
                var all = MojiCatalog.InCategory(_category.Value);
                int done = all.Count(e => list.Any(r => r.ch == e.Char));
                progress = $"{MojiCatalog.CategoryLabel(_category.Value)}  {done} / {all.Count} もじ";
            }
            else progress = $"もじっこ  {list.Count} ひき";
            var pl = Ui.Text(progress, 34, Ui.Ink);
            pl.style.alignSelf = Align.Center;
            pl.style.marginTop = 10;
            _body.Add(pl);

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("scroll");
            scroll.style.flexGrow = 1;
            scroll.style.marginLeft = 26;
            scroll.style.marginRight = 26;
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.paddingBottom = 40;
            if (list.Count == 0)
            {
                var empty = Ui.Text("まだ ないよ。「かく」で もじを かいてみよう！", 34, new Color32(140, 120, 150, 255));
                empty.style.marginTop = 60;
                grid.Add(empty);
            }
            foreach (var r in list)
            {
                var rec = r;
                var tile = Ui.Box("tile");
                tile.name = "album-tile";
                tile.style.width = 160;
                tile.style.height = 190;
                var d = r.ToDrawing();
                Color ink = d.Strokes.Count > 0 ? (Color)d.Strokes[0].ColorAtPoint(0) : Ui.Ink;
                // 書いた文字の 立体（できるまでは 文字を出しておく）
                var pic = new VisualElement { name = "album-thumb", pickingMode = PickingMode.Ignore };
                pic.style.width = 142;
                pic.style.height = 142;
                pic.style.alignItems = Align.Center;
                pic.style.justifyContent = Justify.Center;
                pic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                var ch = Ui.Text(r.ch, 84, ink, "tile-char");
                pic.Add(ch);
                tile.Add(pic);
                App.Thumbs?.Fill(pic, r, ch);
                var t = r.CreatedLocal;
                var date = Ui.Text($"{t.Month}/{t.Day}", 20, new Color32(140, 120, 150, 255));
                tile.Add(date);
                if (!r.IsActive) tile.style.opacity = 0.45f;
                if (r.IsCombined)
                {
                    var star = new Icon(IconKind.Star, new Color32(255, 196, 0, 255));
                    star.style.position = Position.Absolute;
                    star.style.right = 4;
                    star.style.top = 4;
                    star.style.width = 32;
                    star.style.height = 32;
                    tile.Add(star);
                }
                if (r.hasVoice)
                {
                    var mic = new Icon(IconKind.Mic, Ui.Red);
                    mic.style.position = Position.Absolute;
                    mic.style.left = 6;
                    mic.style.top = 6;
                    mic.style.width = 28;
                    mic.style.height = 28;
                    tile.Add(mic);
                }
                tile.AddManipulator(new Clickable(() =>
                {
                    App.Audio.PlaySe("se_select");
                    _ui.Profile.ShowRecord(rec);
                }));
                grid.Add(tile);
            }
            scroll.Add(grid);
            _body.Add(scroll);
        }

        VisualElement Chip(string label, Color color, bool on, System.Action click)
        {
            var b = Ui.Button(label, null, on ? color : Ui.Lighter(color, 0.55f), click, 76, 0, on ? Color.white : Ui.Ink);
            Ui.Margin(b, 6);
            b.style.minWidth = 120;
            Ui.SetSelected(b, on);
            return b;
        }
    }
}
