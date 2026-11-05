using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    public enum IconKind
    {
        Pencil, Eraser, Undo, Redo, Trash, Check, Speaker, Mic, Stop, Play, Home, Gear, Plus, Minus, Eye, EyeOff,
        Star, StarOutline, Lock, Note, Book, Map, Back, Close, Heart, Group, Apple, Split, Merge, Person, Retry, Follow,
    }

    /// <summary>
    /// ベクターのアイコン（Painter2D で描く。画像を使わないので、どんな大きさでも くっきり）。
    /// 100 × 100 の箱で描いて、要素の大きさにあわせる。
    /// </summary>
    public sealed class Icon : VisualElement
    {
        IconKind _kind;
        Color _color;

        public Icon(IconKind kind, Color color)
        {
            _kind = kind;
            _color = color;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            AddToClassList("icon");
        }

        public IconKind Kind
        {
            get => _kind;
            set { _kind = value; MarkDirtyRepaint(); }
        }

        public Color Color
        {
            get => _color;
            set { _color = value; MarkDirtyRepaint(); }
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width < 1 || r.height < 1) return;
            float s = Mathf.Min(r.width, r.height) / 100f;
            var o = new Vector2(r.x + (r.width - 100 * s) * 0.5f, r.y + (r.height - 100 * s) * 0.5f);
            var p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            p.strokeColor = _color;
            p.fillColor = _color;
            p.lineWidth = 9f * s;
            Vector2 P(float x, float y) => o + new Vector2(x, y) * s;
            void Line(params Vector2[] pts)
            {
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
                p.Stroke();
            }
            void Poly(bool fill, params Vector2[] pts)
            {
                p.BeginPath();
                p.MoveTo(pts[0]);
                for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
                p.ClosePath();
                if (fill) p.Fill(); else p.Stroke();
            }
            void Circle(Vector2 c, float rad, bool fill)
            {
                p.BeginPath();
                p.Arc(c, rad * s, Angle.Degrees(0), Angle.Degrees(360));
                p.ClosePath();
                if (fill) p.Fill(); else p.Stroke();
            }
            void ArcPath(Vector2 c, float rad, float a0, float a1, ArcDirection dir = ArcDirection.Clockwise)
            {
                p.BeginPath();
                p.Arc(c, rad * s, Angle.Degrees(a0), Angle.Degrees(a1), dir);
                p.Stroke();
            }

            switch (_kind)
            {
                case IconKind.Pencil:
                    Poly(true, P(22, 70), P(64, 28), P(78, 42), P(36, 84));
                    Poly(true, P(22, 70), P(36, 84), P(14, 90), P(16, 88));
                    Poly(true, P(68, 24), P(76, 16), P(90, 30), P(82, 38));
                    break;
                case IconKind.Eraser:
                    Poly(false, P(18, 64), P(54, 28), P(82, 56), P(46, 92));
                    Poly(true, P(54, 28), P(82, 56), P(66, 72), P(38, 44));
                    Line(P(46, 92), P(88, 92));
                    break;
                case IconKind.Undo:
                    ArcPath(P(54, 56), 28, 200, 20, ArcDirection.Clockwise);
                    Poly(true, P(10, 40), P(34, 30), P(34, 58));
                    break;
                case IconKind.Redo:
                    ArcPath(P(46, 56), 28, 340, 160, ArcDirection.CounterClockwise);
                    Poly(true, P(90, 40), P(66, 30), P(66, 58));
                    break;
                case IconKind.Trash:
                    Line(P(16, 26), P(84, 26));
                    Line(P(40, 26), P(42, 14), P(58, 14), P(60, 26));
                    Poly(false, P(24, 34), P(30, 88), P(70, 88), P(76, 34));
                    Line(P(42, 46), P(43, 76));
                    Line(P(58, 46), P(57, 76));
                    break;
                case IconKind.Check:
                    p.lineWidth = 14f * s;
                    Line(P(16, 52), P(40, 76), P(86, 26));
                    break;
                case IconKind.Speaker:
                    Poly(true, P(12, 38), P(30, 38), P(52, 18), P(52, 82), P(30, 62), P(12, 62));
                    ArcPath(P(56, 50), 16, -50, 50);
                    ArcPath(P(56, 50), 32, -50, 50);
                    break;
                case IconKind.Mic:
                    p.BeginPath();
                    p.MoveTo(P(36, 30));
                    p.Arc(P(50, 30), 14 * s, Angle.Degrees(180), Angle.Degrees(360));
                    p.LineTo(P(64, 54));
                    p.Arc(P(50, 54), 14 * s, Angle.Degrees(0), Angle.Degrees(180));
                    p.ClosePath();
                    p.Fill();
                    ArcPath(P(50, 52), 26, 0, 180);
                    Line(P(50, 78), P(50, 90));
                    Line(P(36, 90), P(64, 90));
                    break;
                case IconKind.Stop:
                    Poly(true, P(24, 24), P(76, 24), P(76, 76), P(24, 76));
                    break;
                case IconKind.Play:
                    Poly(true, P(28, 16), P(84, 50), P(28, 84));
                    break;
                case IconKind.Home:
                    Poly(true, P(50, 12), P(90, 48), P(78, 48), P(78, 88), P(58, 88), P(58, 64), P(42, 64), P(42, 88), P(22, 88), P(22, 48), P(10, 48));
                    break;
                case IconKind.Gear:
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        p.lineWidth = 15f * s;
                        Line(P(50 + d.x * 28, 50 + d.y * 28), P(50 + d.x * 40, 50 + d.y * 40));
                    }
                    p.lineWidth = 11f * s;
                    Circle(P(50, 50), 26, false);
                    Circle(P(50, 50), 9, true);
                    break;
                case IconKind.Plus:
                    p.lineWidth = 14f * s;
                    Line(P(50, 18), P(50, 82));
                    Line(P(18, 50), P(82, 50));
                    break;
                case IconKind.Minus:
                    p.lineWidth = 14f * s;
                    Line(P(18, 50), P(82, 50));
                    break;
                case IconKind.Eye:
                case IconKind.EyeOff:
                    p.BeginPath();
                    p.MoveTo(P(8, 50));
                    p.BezierCurveTo(P(26, 22), P(74, 22), P(92, 50));
                    p.BezierCurveTo(P(74, 78), P(26, 78), P(8, 50));
                    p.ClosePath();
                    p.Stroke();
                    Circle(P(50, 50), 13, true);
                    if (_kind == IconKind.EyeOff) Line(P(16, 86), P(84, 14));
                    break;
                case IconKind.Star:
                case IconKind.StarOutline:
                {
                    var pts = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                        float rad = i % 2 == 0 ? 44 : 19;
                        pts[i] = P(50 + Mathf.Cos(a) * rad, 54 + Mathf.Sin(a) * rad);
                    }
                    p.lineWidth = 7f * s;
                    Poly(_kind == IconKind.Star, pts);
                    break;
                }
                case IconKind.Lock:
                    ArcPath(P(50, 42), 20, 180, 360);
                    Line(P(30, 42), P(30, 48));
                    Line(P(70, 42), P(70, 48));
                    Poly(true, P(20, 48), P(80, 48), P(80, 90), P(20, 90));
                    break;
                case IconKind.Note:
                    Circle(P(30, 76), 14, true);
                    Circle(P(72, 66), 14, true);
                    p.lineWidth = 8f * s;
                    Line(P(42, 76), P(42, 22), P(84, 12), P(84, 66));
                    break;
                case IconKind.Book:
                    Poly(true, P(10, 20), P(46, 26), P(46, 88), P(10, 82));
                    Poly(true, P(90, 20), P(54, 26), P(54, 88), P(90, 82));
                    break;
                case IconKind.Map:
                    Poly(false, P(10, 22), P(36, 12), P(64, 22), P(90, 12), P(90, 78), P(64, 88), P(36, 78), P(10, 88));
                    Line(P(36, 12), P(36, 78));
                    Line(P(64, 22), P(64, 88));
                    break;
                case IconKind.Back:
                    p.lineWidth = 13f * s;
                    Line(P(84, 50), P(20, 50));
                    Line(P(44, 24), P(18, 50), P(44, 76));
                    break;
                case IconKind.Close:
                    p.lineWidth = 13f * s;
                    Line(P(22, 22), P(78, 78));
                    Line(P(78, 22), P(22, 78));
                    break;
                case IconKind.Heart:
                    p.BeginPath();
                    p.MoveTo(P(50, 88));
                    p.BezierCurveTo(P(10, 60), P(6, 22), P(32, 16));
                    p.BezierCurveTo(P(44, 14), P(50, 26), P(50, 30));
                    p.BezierCurveTo(P(50, 26), P(56, 14), P(68, 16));
                    p.BezierCurveTo(P(94, 22), P(90, 60), P(50, 88));
                    p.ClosePath();
                    p.Fill();
                    break;
                case IconKind.Group:
                    Circle(P(50, 30), 14, true);
                    Circle(P(20, 40), 11, true);
                    Circle(P(80, 40), 11, true);
                    ArcPath(P(50, 84), 24, 180, 360);
                    ArcPath(P(20, 82), 16, 180, 360);
                    ArcPath(P(80, 82), 16, 180, 360);
                    break;
                case IconKind.Apple:
                    p.BeginPath();
                    p.MoveTo(P(50, 34));
                    p.BezierCurveTo(P(30, 22), P(8, 38), P(16, 62));
                    p.BezierCurveTo(P(22, 84), P(40, 94), P(50, 86));
                    p.BezierCurveTo(P(60, 94), P(78, 84), P(84, 62));
                    p.BezierCurveTo(P(92, 38), P(70, 22), P(50, 34));
                    p.ClosePath();
                    p.Fill();
                    p.lineWidth = 7f * s;
                    Line(P(50, 32), P(54, 12));
                    break;
                case IconKind.Split:
                    p.lineWidth = 10f * s;
                    Line(P(50, 50), P(16, 50));
                    Line(P(30, 34), P(14, 50), P(30, 66));
                    Line(P(50, 50), P(84, 50));
                    Line(P(70, 34), P(86, 50), P(70, 66));
                    break;
                case IconKind.Merge:
                    Circle(P(34, 50), 22, false);
                    Circle(P(66, 50), 22, false);
                    break;
                case IconKind.Person:
                    Circle(P(50, 30), 18, true);
                    p.BeginPath();
                    p.MoveTo(P(14, 92));
                    p.BezierCurveTo(P(14, 52), P(86, 52), P(86, 92));
                    p.ClosePath();
                    p.Fill();
                    break;
                case IconKind.Retry:
                    ArcPath(P(50, 52), 30, 300, 240, ArcDirection.Clockwise);
                    Poly(true, P(66, 8), P(82, 30), P(56, 34));
                    break;
                case IconKind.Follow:
                    Poly(false, P(14, 30), P(66, 30), P(66, 76), P(14, 76));
                    Poly(true, P(66, 44), P(90, 30), P(90, 76), P(66, 62));
                    break;
            }
        }
    }
}
