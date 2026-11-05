using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Mojimoji
{
    /// <summary>画面づくりの道具（大きなボタン・ラベル・色）。見た目は Resources/UI/Mojimoji.uss</summary>
    public static class Ui
    {
        public static readonly Color Ink = new Color32(74, 59, 82, 255);
        public static readonly Color White = Color.white;
        public static readonly Color Yellow = new Color32(255, 211, 61, 255);
        public static readonly Color Green = new Color32(98, 205, 104, 255);
        public static readonly Color Blue = new Color32(92, 178, 255, 255);
        public static readonly Color Pink = new Color32(255, 128, 168, 255);
        public static readonly Color Orange = new Color32(255, 160, 64, 255);
        public static readonly Color Purple = new Color32(170, 128, 255, 255);
        public static readonly Color Red = new Color32(255, 98, 98, 255);
        public static readonly Color Cream = new Color32(255, 250, 235, 255);
        public static readonly Color Gray = new Color32(200, 196, 206, 255);

        /// <summary>ボタンをおしたときの音（MojiApp が入れる）</summary>
        public static Action<string> PlaySe;

        public static VisualElement Box(string cls = null, params string[] more)
        {
            var e = new VisualElement();
            if (cls != null) e.AddToClassList(cls);
            foreach (var m in more) e.AddToClassList(m);
            return e;
        }

        public static VisualElement Row(float gap = 0)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            return e;
        }

        public static VisualElement Column()
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Column;
            e.style.alignItems = Align.Center;
            return e;
        }

        public static Label Text(string text, float size = 30, Color? color = null, string cls = null)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            if (color.HasValue) l.style.color = color.Value;
            if (cls != null) l.AddToClassList(cls);
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        /// <summary>大きな ぷっくりボタン（アイコン + 文字）</summary>
        public static VisualElement Button(string label, IconKind? icon, Color bg, Action onClick, float height = 110, float iconSize = 60, Color? fg = null, string se = "se_tap")
        {
            var b = new VisualElement();
            b.AddToClassList("btn");
            b.style.backgroundColor = bg;
            b.style.height = height;
            b.style.minWidth = height;
            var ink = fg ?? (bg.grayscale > 0.75f ? Ink : White);
            if (icon.HasValue)
            {
                var ic = new Icon(icon.Value, ink);
                ic.style.width = iconSize;
                ic.style.height = iconSize;
                b.Add(ic);
            }
            if (!string.IsNullOrEmpty(label))
            {
                var l = new Label(label);
                l.AddToClassList("btn-label");
                l.style.color = ink;
                l.pickingMode = PickingMode.Ignore;
                b.Add(l);
            }
            b.AddManipulator(new Clickable(() =>
            {
                if (b.ClassListContains("disabled")) return;
                if (!string.IsNullOrEmpty(se)) PlaySe?.Invoke(se);
                onClick?.Invoke();
            }));
            return b;
        }

        /// <summary>まるいアイコンだけのボタン</summary>
        public static VisualElement Round(IconKind icon, Color bg, Action onClick, float size = 110, Color? fg = null, string se = "se_tap")
        {
            var b = Button(null, icon, bg, onClick, size, size * 0.55f, fg, se);
            b.style.width = size;
            b.style.paddingLeft = 0;
            b.style.paddingRight = 0;
            float r = size * 0.5f;
            b.style.borderTopLeftRadius = r;
            b.style.borderTopRightRadius = r;
            b.style.borderBottomLeftRadius = r;
            b.style.borderBottomRightRadius = r;
            return b;
        }

        public static void SetEnabled(VisualElement b, bool on)
        {
            b.EnableInClassList("disabled", !on);
        }

        public static void SetSelected(VisualElement b, bool on)
        {
            b.EnableInClassList("selected", on);
        }

        public static Label ButtonLabel(VisualElement b) => b.Q<Label>();

        public static void Pad(VisualElement e, float all)
        {
            e.style.paddingLeft = all;
            e.style.paddingRight = all;
            e.style.paddingTop = all;
            e.style.paddingBottom = all;
        }

        public static void Margin(VisualElement e, float all)
        {
            e.style.marginLeft = all;
            e.style.marginRight = all;
            e.style.marginTop = all;
            e.style.marginBottom = all;
        }

        public static void Radius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        public static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0;
            e.style.top = 0;
            e.style.right = 0;
            e.style.bottom = 0;
        }

        public static Color Darker(Color c, float k = 0.8f) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        public static Color Lighter(Color c, float k = 0.5f) => Color.Lerp(c, Color.white, k);

        /// <summary>★ の列（n こ ぬりつぶし / max こ）</summary>
        public static VisualElement Stars(int n, int max = 3, float size = 64)
        {
            var row = Row();
            for (int i = 0; i < max; i++)
            {
                var s = new Icon(i < n ? IconKind.Star : IconKind.StarOutline, i < n ? new Color32(255, 196, 0, 255) : new Color32(210, 200, 214, 255));
                s.style.width = size;
                s.style.height = size;
                row.Add(s);
            }
            return row;
        }

        /// <summary>ながおしボタン（おうちのひと用：まちがえて おさないように）。seconds 秒おしつづけると onDone</summary>
        public static VisualElement HoldButton(string label, IconKind icon, Color bg, float seconds, Action onDone, float height = 90)
        {
            var b = new VisualElement();
            b.AddToClassList("btn");
            b.style.backgroundColor = bg;
            b.style.height = height;
            b.style.minWidth = height;
            b.style.overflow = Overflow.Hidden;
            var bar = new VisualElement();
            bar.pickingMode = PickingMode.Ignore;
            bar.style.position = Position.Absolute;
            bar.style.left = 0;
            bar.style.top = 0;
            bar.style.bottom = 0;
            bar.style.width = Length.Percent(0);
            bar.style.backgroundColor = new Color(1, 1, 1, 0.45f);
            b.Add(bar);
            var ink = bg.grayscale > 0.75f ? Ink : White;
            var ic = new Icon(icon, ink);
            ic.style.width = height * 0.5f;
            ic.style.height = height * 0.5f;
            b.Add(ic);
            if (!string.IsNullOrEmpty(label))
            {
                var l = new Label(label);
                l.AddToClassList("btn-label");
                l.style.color = ink;
                l.style.fontSize = 24;
                l.pickingMode = PickingMode.Ignore;
                b.Add(l);
            }
            float start = -1f;
            int pointer = -1;
            IVisualElementScheduledItem tick = null;
            void Reset()
            {
                start = -1f;
                bar.style.width = Length.Percent(0);
                if (pointer >= 0 && b.HasPointerCapture(pointer)) b.ReleasePointer(pointer);
                pointer = -1;
                tick?.Pause();
            }
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                start = Time.unscaledTime;
                pointer = e.pointerId;
                b.CapturePointer(pointer);
                if (tick == null)
                {
                    tick = b.schedule.Execute(() =>
                    {
                        if (start < 0) return;
                        float k = (Time.unscaledTime - start) / seconds;
                        bar.style.width = Length.Percent(Mathf.Clamp01(k) * 100f);
                        if (k >= 1f)
                        {
                            Reset();
                            PlaySe?.Invoke("se_select");
                            onDone?.Invoke();
                        }
                    }).Every(30);
                }
                else tick.Resume();
            });
            b.RegisterCallback<PointerUpEvent>(e => Reset());
            b.RegisterCallback<PointerCancelEvent>(e => Reset());
            b.RegisterCallback<PointerCaptureOutEvent>(e => { if (start >= 0) Reset(); });
            return b;
        }
    }
}
