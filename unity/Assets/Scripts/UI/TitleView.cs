using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// タイトル画面：うしろに 牧場（カメラが ゆっくり ゆれる）と 立体の「もじもじ」（TitleStage）。
    /// 上に ロゴ（1 文字ずつ はねる タイル）、下に 大きな「はじめる」。
    /// </summary>
    public sealed class TitleView
    {
        readonly MojiUI _ui;
        readonly VisualElement _root;
        readonly VisualElement _logo;
        readonly VisualElement _logoRow1, _logoRow2;
        readonly VisualElement _start;
        readonly System.Collections.Generic.List<VisualElement> _tiles = new System.Collections.Generic.List<VisualElement>();
        float _t;
        bool _open;

        static readonly Color[] TileColors =
        {
            new Color32(255, 90, 110, 255), new Color32(255, 165, 60, 255), new Color32(255, 196, 0, 255), new Color32(95, 200, 106, 255),
            new Color32(79, 168, 255, 255), new Color32(155, 123, 255, 255), new Color32(255, 128, 200, 255), new Color32(64, 196, 196, 255),
            new Color32(255, 120, 80, 255),
        };

        public bool IsOpen => _open;
        public VisualElement Root => _root;

        public TitleView(MojiUI ui)
        {
            _ui = ui;
            _root = new VisualElement { name = "title-screen" };
            Ui.Fill(_root);
            _root.style.alignItems = Align.Center;
            _root.style.justifyContent = Justify.SpaceBetween;
            _root.style.paddingTop = 50;
            _root.style.paddingBottom = 60;
            _root.pickingMode = PickingMode.Ignore;

            _logo = Ui.Column();
            _logo.pickingMode = PickingMode.Ignore;
            _logoRow1 = Ui.Row();
            _logoRow2 = Ui.Row();
            _logoRow1.pickingMode = PickingMode.Ignore;
            _logoRow2.pickingMode = PickingMode.Ignore;
            int ci = 0;
            foreach (var ch in "もじもじ") _logoRow1.Add(Tile(ch.ToString(), TileColors[ci++ % TileColors.Length], 170));
            foreach (var ch in "ぼくじょう") _logoRow2.Add(Tile(ch.ToString(), TileColors[ci++ % TileColors.Length], 104));
            _logoRow2.style.marginTop = 10;
            _logo.Add(_logoRow1);
            _logo.Add(_logoRow2);
            _root.Add(_logo);

            var bottom = Ui.Column();
            bottom.pickingMode = PickingMode.Ignore;
            _start = Ui.Button("はじめる", IconKind.Play, Ui.Green, () => _ui.App.StartFromTitle(), 160, 80, Color.white, "se_select");
            _start.name = "title-start";
            _start.style.minWidth = 440;
            Ui.ButtonLabel(_start).style.fontSize = 64;
            bottom.Add(_start);
            var note = Ui.Text("かいた もじが、まきばで うごきだすよ", 30, Color.white);
            note.style.marginTop = 18;
            note.style.backgroundColor = new Color(0.2f, 0.15f, 0.3f, 0.45f);
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.unityTextAlign = TextAnchor.MiddleCenter;
            Ui.Radius(note, 24);
            Ui.Pad(note, 12);
            bottom.Add(note);
            _root.Add(bottom);
        }

        VisualElement Tile(string ch, Color color, float size)
        {
            var t = new VisualElement { pickingMode = PickingMode.Ignore };
            t.style.width = size;
            t.style.height = size;
            t.style.marginLeft = size * 0.06f;
            t.style.marginRight = size * 0.06f;
            t.style.backgroundColor = Color.white;
            Ui.Radius(t, size * 0.26f);
            t.style.borderBottomWidth = size * 0.07f;
            t.style.borderBottomColor = Ui.Darker(color, 0.75f);
            t.style.borderTopWidth = t.style.borderLeftWidth = t.style.borderRightWidth = size * 0.035f;
            t.style.borderTopColor = t.style.borderLeftColor = t.style.borderRightColor = color;
            t.style.alignItems = Align.Center;
            t.style.justifyContent = Justify.Center;
            var l = Ui.Text(ch, size * 0.66f, color);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            t.Add(l);
            t.userData = size;
            _tiles.Add(t);
            return t;
        }

        public void Show()
        {
            if (_open) return;
            _open = true;
            _t = 0f;
            _root.style.opacity = 1;
            _ui.TitleLayer.Add(_root);
            _ui.HudLayer.style.display = DisplayStyle.None;
            _ui.ProfileLayer.style.display = DisplayStyle.None;
            Relayout();
        }

        public void Hide()
        {
            if (!_open) return;
            _open = false;
            _root.RemoveFromHierarchy();
            if (_ui.ScreenLayer.childCount == 0)
            {
                _ui.HudLayer.style.display = DisplayStyle.Flex;
                _ui.ProfileLayer.style.display = DisplayStyle.Flex;
            }
        }

        /// <summary>たて長では、ロゴを すこし小さく</summary>
        public void Relayout()
        {
            var s = _ui.Size;
            // ロゴの横はばが 画面の 9 わり に おさまるように
            float k = Mathf.Min(1f, s.x * 0.9f / (4 * 170 * 1.12f));
            foreach (var t in _tiles)
            {
                float size = (float)t.userData * k;
                t.style.width = size;
                t.style.height = size;
                t.style.marginLeft = size * 0.06f;
                t.style.marginRight = size * 0.06f;
                Ui.Radius(t, size * 0.26f);
                var l = t.Q<Label>();
                if (l != null) l.style.fontSize = size * 0.66f;
            }
            _root.style.paddingTop = _ui.Portrait ? 160 : 50;
            _root.style.paddingBottom = _ui.Portrait ? 160 : 60;
        }

        public void Tick(float dt)
        {
            if (!_open) return;
            _t += dt;
            // タイルが じゅんばんに ぴょこぴょこ
            for (int i = 0; i < _tiles.Count; i++)
            {
                float ph = Mathf.Repeat(_t * 1.1f - i * 0.12f, 1.6f);
                float hop = ph < 0.5f ? Mathf.Sin(ph / 0.5f * Mathf.PI) : 0f;
                float size = (float)_tiles[i].userData;
                _tiles[i].style.translate = new Translate(0, -hop * size * 0.18f);
                _tiles[i].style.rotate = new Rotate(Angle.Degrees(Mathf.Sin(_t * 1.3f + i) * 4f));
            }
            float pulse = 1f + Mathf.Sin(_t * 3f) * 0.03f;
            _start.style.scale = new Scale(new Vector3(pulse, pulse, 1));
        }
    }
}
