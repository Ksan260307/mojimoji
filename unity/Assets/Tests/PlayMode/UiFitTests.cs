using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Mojimoji.Tests
{
    /// <summary>
    /// 画面の はみ出し・重なりの チェック（スマホ・iPad・PC の たて・よこ）。
    /// アプリの UI を、その画面の大きさ（みじかい辺 = 1000）の わくの中に 組み立てて、
    /// ボタン・タイル・パネル・紙 が わくの外に はみ出していないか、ボタンの文字が ボタンから はみ出していないか、
    /// 牧場の画面の ボタンどうしが 重なっていないか を 調べる。
    /// </summary>
    public class UiFitTests
    {
        string _root;
        MojiApp _app;

        static readonly (string name, Vector2 size)[] Screens =
        {
            ("スマホ たて", new Vector2(1000, 2164)),
            ("スマホ よこ", new Vector2(2164, 1000)),
            ("iPad たて", new Vector2(1000, 1333)),
            ("iPad よこ", new Vector2(1333, 1000)),
            ("PC 16:9", new Vector2(1778, 1000)),
            ("PC 16:10", new Vector2(1600, 1000)),
        };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = Path.Combine(Application.temporaryCachePath, "mojifit_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_root);
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var appGo = new GameObject("App");
            appGo.SetActive(false);
            _app = appGo.AddComponent<MojiApp>();
            _app.StoreRootOverride = _root;
            _app.ShowTitleOnBoot = false;
            appGo.SetActive(true);
            _app.Boot();
            // 書く人 2 人・漢字も あける（いちばん 多く ボタンが出る ようす）
            _app.Settings.authors.Add(new AuthorInfo { id = "a2", name = "ながいなまえの子", color = 1 });
            _app.Settings.kanjiLevel = 2;
            foreach (var ch in new[] { "木", "木", "あ", "い" })
            {
                var e = MojiCatalog.Find(ch);
                var r = MojiRecord.Create(ch, e.Category, e.Reading, SkeletonTracer.IdealDrawing(ch, 1), 0.8f, "a1", "わたし");
                r.hasVoice = true;
                _app.Store.Save(r);
                _app.ReplaceRecord(r);
            }
            _app.Director.SyncWithRecords(_app.Records, 40);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null) Object.Destroy(go);
            yield return null;
            try { Directory.Delete(_root, true); } catch { }
        }

        [UnityTest]
        public IEnumerator EveryScreenFitsOnPhonesTabletsAndPCs()
        {
            var problems = new List<string>();
            foreach (var (name, size) in Screens)
            {
                var frame = new VisualElement { name = "fit-frame" };
                frame.style.position = Position.Absolute;
                frame.style.left = 0;
                frame.style.top = 0;
                frame.style.width = size.x;
                frame.style.height = size.y;
                _app.Document.rootVisualElement.Add(frame);
                var ui = new MojiUI(_app, frame);
                yield return null;
                yield return null;

                IEnumerator Check(string scene, bool hud = false)
                {
                    yield return null;
                    yield return null;
                    yield return null;
                    problems.AddRange(Inspect(frame, $"{name} / {scene}", hud ? ui.HudLayer : null));
                }

                // 牧場
                yield return Check("まきば", true);
                ui.Profile.ShowCreature(_app.Director.Creatures[0]);
                yield return Check("まきば + プロフィール", true);
                ui.Profile.Hide();
                // タイトル
                ui.Title.Show();
                yield return Check("タイトル");
                ui.Title.Hide();
                // 書く
                ui.Write.Open();
                yield return Check("だれが かく？");
                ui.Write.ShowPick();
                yield return Check("どの もじ？");
                ui.Write.ShowDraw(MojiCatalog.Find("曜"));
                yield return Check("かく");
                foreach (var s in SkeletonTracer.IdealDrawing("曜", 1).Strokes) ui.Write.Canvas.AddStrokeForTest(s);
                ui.Write.Submit();
                yield return Check("できた（ごうかく）");
                ui.CloseModal();
                ui.Write.ShowVoice();
                yield return Check("こえ");
                ui.Write.Close();
                // ずかん・プロフィール
                ui.Album.Open();
                yield return Check("ずかん");
                ui.Profile.ShowRecord(_app.Records[0]);
                yield return Check("ずかん + プロフィール");
                ui.CloseModal();
                ui.CloseScreen();
                // せってい
                ui.Settings.Open();
                yield return Check("せってい");
                ui.CloseScreen();
                ui.OpenFieldSelect();
                yield return Check("フィールド えらび");
                ui.CloseModal();
                ui.Confirm("ぜんぶ けしても いい？ ながい ぶんしょうでも、ちゃんと おりかえして はみださないか たしかめる", () => { });
                yield return Check("かくにん");
                ui.CloseModal();
                ui.Toast("「いぬ」に なったよ！ ながい おしらせでも はみださない？", _app.Director.Creatures[0]);
                yield return Check("おしらせ");
                frame.RemoveFromHierarchy();
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.Take(40)));
        }

        static bool Visible(VisualElement e, VisualElement top)
        {
            for (var x = e; x != null && x != top.parent; x = x.parent)
            {
                if (x.resolvedStyle.display == DisplayStyle.None) return false;
                if (x.resolvedStyle.opacity < 0.01f) return false;
            }
            return true;
        }

        static bool InScroll(VisualElement e, VisualElement top)
        {
            for (var x = e.parent; x != null && x != top; x = x.parent)
                if (x is ScrollView) return true;
            return false;
        }

        static IEnumerable<string> Inspect(VisualElement frame, string where, VisualElement hudLayer)
        {
            var box = frame.worldBound;
            const float tol = 2f;
            var items = frame.Query<VisualElement>().Where(x =>
                (x.ClassListContains("btn") || x.ClassListContains("tile") || x.ClassListContains("panel") || x is DrawingCanvas || x.ClassListContains("toast"))
                && Visible(x, frame)).ToList();
            foreach (var x in items)
            {
                if (InScroll(x, frame)) continue;
                var b = x.worldBound;
                if (b.width < 1 || b.height < 1) continue;
                if (b.xMin < box.xMin - tol || b.yMin < box.yMin - tol || b.xMax > box.xMax + tol || b.yMax > box.yMax + tol)
                    yield return $"{where}: はみ出し {Describe(x)} {b} / 画面 {box}";
            }
            // パネル（プロフィールのカード・ダイアログ）の中の ボタン・タイルは、パネルから はみ出さない
            foreach (var panel in items.Where(x => x.ClassListContains("panel") && !InScroll(x, frame)))
            {
                var pb = panel.worldBound;
                foreach (var x in panel.Query<VisualElement>().Where(y => y != panel && (y.ClassListContains("btn") || y.ClassListContains("tile")) && Visible(y, frame)).ToList())
                {
                    if (InScroll(x, panel)) continue;
                    var b = x.worldBound;
                    if (b.width < 1 || b.height < 1) continue;
                    if (b.xMin < pb.xMin - tol || b.yMin < pb.yMin - tol || b.xMax > pb.xMax + tol || b.yMax > pb.yMax + tol)
                        yield return $"{where}: パネルから はみ出し {Describe(x)} {b} / パネル {Describe(panel)} {pb}";
                }
            }
            // ボタンの中の 文字
            foreach (var btn in items.Where(x => x.ClassListContains("btn")))
            {
                if (InScroll(btn, frame) && !btn.worldBound.Overlaps(box)) continue;
                foreach (var l in btn.Query<Label>().ToList())
                {
                    if (!Visible(l, frame) || string.IsNullOrEmpty(l.text)) continue;
                    var need = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                    var lb = l.worldBound;
                    var bb = btn.worldBound;
                    if (lb.xMin < bb.xMin - tol || lb.xMax > bb.xMax + tol || need.x > lb.width + 4f)
                        yield return $"{where}: 文字が はみ出し 「{l.text}」 {lb} / ボタン {bb} / ひつよう {need.x:0}";
                }
            }
            // 牧場の ボタンどうしの 重なり
            if (hudLayer != null)
            {
                var hudButtons = hudLayer.Query<VisualElement>(className: "btn").ToList().Where(x => Visible(x, frame)).ToList();
                var others = frame.Query<VisualElement>(className: "panel").ToList().Where(x => Visible(x, frame)).ToList();
                for (int i = 0; i < hudButtons.Count; i++)
                {
                    for (int j = i + 1; j < hudButtons.Count; j++)
                    {
                        var a = hudButtons[i].worldBound;
                        var c = hudButtons[j].worldBound;
                        if (hudButtons[i].Contains(hudButtons[j]) || hudButtons[j].Contains(hudButtons[i])) continue;
                        if (a.Overlaps(Shrink(c, 2f)))
                            yield return $"{where}: ボタンが 重なる {Describe(hudButtons[i])} と {Describe(hudButtons[j])}";
                    }
                    foreach (var p in others)
                        if (hudButtons[i].worldBound.Overlaps(Shrink(p.worldBound, 2f)))
                            yield return $"{where}: ボタンと パネルが 重なる {Describe(hudButtons[i])} と {Describe(p)}";
                }
            }
        }

        static Rect Shrink(Rect r, float d) => Rect.MinMaxRect(r.xMin + d, r.yMin + d, r.xMax - d, r.yMax - d);

        static string Describe(VisualElement e)
        {
            var l = e.Q<Label>();
            string text = l != null ? l.text : "";
            return $"[{e.GetType().Name} {e.name} {string.Join(".", e.GetClasses())} 「{text}」]";
        }
    }
}
