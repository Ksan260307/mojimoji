using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>
    /// 書く紙（正方形）。指・マウス・ペンで線をひく。絵は CanvasRaster で CPU 描画して Texture2D に入れる。
    ///  - ペン：色（PenPalette）と太さ（3 つ）。にじいろ は、線にそって色がかわる
    ///  - 消しゴム：通った所の線を消す（線は切りわけられる）
    ///  - アンドゥ・リドゥ・ぜんぶけす は History で
    /// ひとつめの指だけで書く（2 本めの指は むし）。
    /// </summary>
    public sealed class DrawingCanvas : VisualElement
    {
        public const int Resolution = 640;

        public readonly CanvasRaster Raster = new CanvasRaster(Resolution);
        public readonly DrawingHistory History = new DrawingHistory();
        public int ColorIndex = 0;
        public int WidthIndex = PenPalette.DefaultWidth;
        public bool Eraser;

        /// <summary>線を書きおえた・消した・もどした（History がかわった）</summary>
        public event Action Changed;
        public event Action StrokeStarted;

        readonly Texture2D _tex;
        readonly VisualElement _cursor;
        StrokeBuilder _builder;
        readonly List<float> _arc = new List<float>();
        List<Vector2> _erasePath;
        Drawing _eraseWorking;
        int _pointer = -1;
        bool _dirty = true;
        Glyph _template;
        bool _latin;
        float _templateAlpha = 0.5f;
        bool _showTemplate = true;

        public float EraserRadius => PenPalette.Widths[WidthIndex] * 1.1f;

        public DrawingCanvas()
        {
            _tex = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Canvas" };
            style.backgroundImage = new StyleBackground(_tex);
            Ui.Radius(this, 28);
            style.overflow = Overflow.Hidden;
            style.borderBottomWidth = 10;
            style.borderBottomColor = new Color(0.24f, 0.16f, 0.27f, 0.18f);
            _cursor = new VisualElement { pickingMode = PickingMode.Ignore };
            _cursor.style.position = Position.Absolute;
            _cursor.style.borderTopWidth = _cursor.style.borderBottomWidth = _cursor.style.borderLeftWidth = _cursor.style.borderRightWidth = 4;
            var cc = new Color(0.5f, 0.45f, 0.6f, 0.8f);
            _cursor.style.borderTopColor = _cursor.style.borderBottomColor = _cursor.style.borderLeftColor = _cursor.style.borderRightColor = cc;
            _cursor.style.backgroundColor = new Color(1, 1, 1, 0.35f);
            _cursor.style.display = DisplayStyle.None;
            Add(_cursor);

            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCancelEvent>(e => Finish(e.pointerId, true));
            // つかみ（キャプチャ）がはずれても、すぐには おわらない：指・ボタンが はなれたかを Tick で見る
            RegisterCallback<PointerCaptureOutEvent>(e => _captureLost = e.pointerId == _pointer);
            RegisterCallback<GeometryChangedEvent>(e => KeepSquare());
            RegisterCallback<DetachFromPanelEvent>(e => _pointer = -1);
            schedule.Execute(Tick).Every(16);
            Raster.ResetToBase();
        }

        public Drawing Current => _eraseWorking ?? History.Current;

        public void SetTemplate(Glyph g, bool latin, float alpha, bool show)
        {
            _template = g;
            _latin = latin;
            _templateAlpha = alpha;
            _showTemplate = show;
            Raster.BuildBase(show ? g : null, latin, alpha);
            Redraw();
        }

        public bool ShowTemplate
        {
            get => _showTemplate;
            set => SetTemplate(_template, _latin, _templateAlpha, value);
        }

        public void ResetDrawing(Drawing d = null)
        {
            History.Reset(d);
            Redraw();
        }

        public void Redraw()
        {
            Raster.Redraw(Current);
            _dirty = true;
        }

        public bool Undo()
        {
            if (!History.Undo()) return false;
            Redraw();
            Changed?.Invoke();
            return true;
        }

        public bool Redo()
        {
            if (!History.Redo()) return false;
            Redraw();
            Changed?.Invoke();
            return true;
        }

        public void ClearAll()
        {
            if (History.Current.IsEmpty) return;
            History.Push(Drawing.Empty);
            Redraw();
            Changed?.Invoke();
        }

        void KeepSquare()
        {
            // 親の中で、正方形にする（たてと横の小さいほうにあわせる）
            var p = parent;
            if (p == null) return;
            float s = Mathf.Min(p.contentRect.width, p.contentRect.height);
            if (s <= 0 || float.IsNaN(s)) return;
            if (Mathf.Abs(resolvedStyle.width - s) > 1f || Mathf.Abs(resolvedStyle.height - s) > 1f)
            {
                style.width = s;
                style.height = s;
            }
        }

        bool _captureLost;
        int _releasedTicks;

        /// <summary>つかみが はずれたまま（PointerUp がとどかない）か</summary>
        public bool CaptureLost => _captureLost;

        void Tick()
        {
            // 書いているのに、どの指・ボタンもおされていない（PointerUp がとどかなかった）なら、線をおえる
            if (_pointer >= 0)
            {
                if (AnyPressed()) _releasedTicks = 0;
                else if (++_releasedTicks >= 3) Finish(_pointer, false);
            }
            Upload();
        }

        static bool AnyPressed()
        {
            bool any = false, known = false;
            if (Mouse.current != null) { known = true; any |= Mouse.current.leftButton.isPressed; }
            if (Pen.current != null) { known = true; any |= Pen.current.tip.isPressed; }
            if (Touchscreen.current != null)
            {
                known = true;
                foreach (var t in Touchscreen.current.touches)
                    if (t.press.isPressed) { any = true; break; }
            }
            return any || !known;
        }

        void Upload()
        {
            if (!_dirty) return;
            _dirty = false;
            _tex.SetPixels32(Raster.Pixels);
            _tex.Apply(false);
            MarkDirtyRepaint();
        }

        Vector2 ToUv(Vector2 local)
        {
            var r = contentRect;
            return new Vector2(local.x / Mathf.Max(1f, r.width), local.y / Mathf.Max(1f, r.height));
        }

        void OnDown(PointerDownEvent e)
        {
            if (_pointer >= 0) return;
            _pointer = e.pointerId;
            _captureLost = false;
            _releasedTicks = 0;
            this.CapturePointer(_pointer);
            var uv = ToUv(e.localPosition);
            if (Eraser)
            {
                _erasePath = new List<Vector2> { uv };
                _eraseWorking = History.Current;
                EraseStep();
                ShowCursor(e.localPosition);
            }
            else
            {
                _builder = new StrokeBuilder(ColorIndex, PenPalette.Widths[WidthIndex]);
                _arc.Clear();
                AddPoint(uv);
            }
            StrokeStarted?.Invoke();
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (Eraser) ShowCursor(e.localPosition);
            if (e.pointerId != _pointer) return;
            var uv = ToUv(e.localPosition);
            if (Eraser && _erasePath != null)
            {
                var last = _erasePath[_erasePath.Count - 1];
                if ((uv - last).sqrMagnitude > 0.00002f)
                {
                    _erasePath.Clear();
                    _erasePath.Add(last);
                    _erasePath.Add(uv);
                    EraseStep();
                }
            }
            else if (_builder != null) AddPoint(uv);
            e.StopPropagation();
        }

        void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointer) return;
            Finish(e.pointerId, false);
            e.StopPropagation();
        }

        void Finish(int pointerId, bool cancel)
        {
            if (pointerId != _pointer) return;
            if (this.HasPointerCapture(_pointer)) this.ReleasePointer(_pointer);
            _pointer = -1;
            if (_builder != null)
            {
                var s = _builder.Build();
                _builder = null;
                if (!cancel && s.Points.Length > 0)
                {
                    History.Push(History.Current.With(s));
                    Changed?.Invoke();
                }
                else Redraw();
            }
            if (_eraseWorking != null)
            {
                var d = _eraseWorking;
                _eraseWorking = null;
                _erasePath = null;
                if (!cancel && !ReferenceEquals(d, History.Current))
                {
                    History.Push(d);
                    Changed?.Invoke();
                }
                Redraw();
            }
            _cursor.style.display = DisplayStyle.None;
        }

        void AddPoint(Vector2 uv)
        {
            int before = _builder.Points.Count;
            int added = _builder.Add(uv);
            if (added == 0) return;
            for (int i = before; i < _builder.Points.Count; i++)
                _arc.Add(i == 0 ? 0f : _arc[i - 1] + Vector2.Distance(_builder.Points[i - 1], _builder.Points[i]));
            int color = _builder.Color;
            Raster.DrawPoints(_builder.Points, _builder.Width, i => PenPalette.ColorAt(color, _arc[Mathf.Min(i, _arc.Count - 1)]), before);
            _dirty = true;
        }

        void EraseStep()
        {
            var next = _eraseWorking.Erase(_erasePath, EraserRadius);
            if (!ReferenceEquals(next, _eraseWorking))
            {
                _eraseWorking = next;
                Raster.Redraw(_eraseWorking);
                _dirty = true;
            }
        }

        void ShowCursor(Vector2 local)
        {
            float d = EraserRadius * 2f * contentRect.width;
            _cursor.style.display = DisplayStyle.Flex;
            _cursor.style.width = d;
            _cursor.style.height = d;
            _cursor.style.left = local.x - d * 0.5f;
            _cursor.style.top = local.y - d * 0.5f;
            Ui.Radius(_cursor, d * 0.5f);
        }

        /// <summary>テスト用：線をそのまま足す</summary>
        public void AddStrokeForTest(Stroke s)
        {
            History.Push(History.Current.With(s));
            Redraw();
            Changed?.Invoke();
        }
    }
}
