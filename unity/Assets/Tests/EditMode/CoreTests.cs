using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Mojimoji.Tests
{
    public class CatalogTests
    {
        [Test]
        public void CatalogHasAllCategoriesWithExpectedCounts()
        {
            Assert.AreEqual(73, MojiCatalog.InCategory(MojiCategory.Hiragana).Count, "ひらがな 46 + だくおん 25 + ゛゜");
            Assert.AreEqual(72, MojiCatalog.InCategory(MojiCategory.Katakana).Count, "カタカナ 46 + だくおん 25 + ー");
            Assert.AreEqual(26, MojiCatalog.InCategory(MojiCategory.Upper).Count);
            Assert.AreEqual(26, MojiCatalog.InCategory(MojiCategory.Lower).Count);
            Assert.AreEqual(10, MojiCatalog.InCategory(MojiCategory.Number).Count);
            Assert.AreEqual(80, MojiCatalog.InCategory(MojiCategory.Kanji1).Count);
            Assert.AreEqual(160, MojiCatalog.InCategory(MojiCategory.Kanji2).Count);
        }

        [Test]
        public void EveryEntryHasAReadingAndAGlyph()
        {
            var seen = new HashSet<string>();
            foreach (var e in MojiCatalog.All)
            {
                Assert.IsTrue(seen.Add(e.Char), "ふたつある: " + e.Char);
                Assert.IsFalse(string.IsNullOrEmpty(e.Reading), e.Char);
                var g = GlyphLibrary.Get(e.Char);
                Assert.IsNotNull(g, "お手本がない: " + e.Char);
                Assert.Greater(g.Contours.Count, 0, e.Char);
                var b = g.Bounds();
                Assert.GreaterOrEqual(b.xMin, -0.05f, e.Char);
                Assert.LessOrEqual(b.xMax, 1.05f, e.Char);
                Assert.GreaterOrEqual(b.yMin, -0.05f, e.Char);
                Assert.LessOrEqual(b.yMax, 1.05f, e.Char);
            }
        }

        [Test]
        public void KanjiNeedsUnlocking()
        {
            Assert.IsTrue(MojiCatalog.IsUnlocked(MojiCategory.Hiragana, 0));
            Assert.IsFalse(MojiCatalog.IsUnlocked(MojiCategory.Kanji1, 0));
            Assert.IsTrue(MojiCatalog.IsUnlocked(MojiCategory.Kanji1, 1));
            Assert.IsFalse(MojiCatalog.IsUnlocked(MojiCategory.Kanji2, 1));
            Assert.IsTrue(MojiCatalog.IsUnlocked(MojiCategory.Kanji2, 2));
        }

        [Test]
        public void ReadingsAreHiraganaOrKatakanaNames()
        {
            Assert.AreEqual("あ", MojiCatalog.Find("ア").Reading);
            Assert.AreEqual("やま", MojiCatalog.Find("山").Reading);
            Assert.AreEqual("エー", MojiCatalog.Find("A").Reading);
            Assert.AreEqual("はやし", MojiCatalog.ReadingOf("林"));
        }

        [Test]
        public void ParseRejectsBrokenLines()
        {
            Assert.Throws<System.FormatException>(() => MojiCatalog.ParseCategory("emoji"));
        }
    }

    public class GlyphTests
    {
        [Test]
        public void RasterizeSquareCoversItsArea()
        {
            var sq = new List<Vector2[]> { new[] { new Vector2(0.25f, 0.25f), new Vector2(0.75f, 0.25f), new Vector2(0.75f, 0.75f), new Vector2(0.25f, 0.75f) } };
            var cov = GlyphLibrary.Rasterize(sq, 64);
            float sum = cov.Sum();
            Assert.AreEqual(64 * 64 * 0.25f, sum, 64 * 64 * 0.01f);
            Assert.AreEqual(1f, cov[32 * 64 + 32], 1e-4f);
            Assert.AreEqual(0f, cov[2 * 64 + 2], 1e-4f);
        }

        [Test]
        public void HolesStayEmpty()
        {
            // 「口」の中は、ぬらない（巻き数がゼロ）
            var g = GlyphLibrary.Get("口");
            var cov = GlyphLibrary.Rasterize(g.Contours, 64);
            Assert.Less(cov[32 * 64 + 32], 0.01f);
            Assert.Greater(cov.Sum(), 64 * 64 * 0.05f);
        }

        [Test]
        public void LatinGlyphsSitOnTheBaseline()
        {
            var b = GlyphLibrary.Get("A").Bounds();
            Assert.AreEqual(CanvasRaster.LatinLines[2], b.yMax, 0.02f);
            Assert.AreEqual(CanvasRaster.LatinLines[0], b.yMin, 0.02f);
            var g = GlyphLibrary.Get("g").Bounds();
            Assert.Greater(g.yMax, CanvasRaster.LatinLines[2] + 0.1f, "g は下の線までのびる");
        }
    }

    public class StrokeTests
    {
        [Test]
        public void BuilderFillsGaps()
        {
            var b = new StrokeBuilder(0, 0.05f);
            b.Add(new Vector2(0.1f, 0.1f));
            b.Add(new Vector2(0.5f, 0.1f));
            Assert.Greater(b.Points.Count, 60);
            for (int i = 1; i < b.Points.Count; i++)
                Assert.LessOrEqual(Vector2.Distance(b.Points[i - 1], b.Points[i]), StrokeBuilder.MaxSpacing + 1e-5f);
        }

        [Test]
        public void BuilderIgnoresTinyMovesAndClampsToCell()
        {
            var b = new StrokeBuilder(0, 0.05f);
            b.Add(new Vector2(0.5f, 0.5f));
            Assert.AreEqual(0, b.Add(new Vector2(0.5001f, 0.5f)));
            b.Add(new Vector2(1.4f, 0.5f));
            Assert.LessOrEqual(b.Points[b.Points.Count - 1].x, 1f);
        }

        [Test]
        public void EraserSplitsAStrokeInTwo()
        {
            var d = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), 0.04f) });
            var e = d.Erase(new List<Vector2> { new Vector2(0.5f, 0.3f), new Vector2(0.5f, 0.7f) }, 0.05f);
            Assert.AreEqual(2, e.Strokes.Count);
            Assert.Less(e.Strokes[0].Points.Last().x, 0.46f);
            Assert.Greater(e.Strokes[1].Points[0].x, 0.54f);
            // 消すものがないと、同じもの
            Assert.AreSame(e, e.Erase(new List<Vector2> { new Vector2(0.5f, 0.05f) }, 0.02f));
        }

        [Test]
        public void EraserRemovesWholeStroke()
        {
            var d = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.4f, 0.5f), new Vector2(0.6f, 0.5f)) });
            var e = d.Erase(new List<Vector2> { new Vector2(0.3f, 0.5f), new Vector2(0.7f, 0.5f) }, 0.05f);
            Assert.IsTrue(e.IsEmpty);
        }

        [Test]
        public void UndoRedoWalksThroughStates()
        {
            var h = new DrawingHistory();
            var a = Drawing.Empty.With(TestDrawings.Line(new Vector2(0.1f, 0.1f), new Vector2(0.2f, 0.2f)));
            var b = a.With(TestDrawings.Line(new Vector2(0.3f, 0.1f), new Vector2(0.4f, 0.2f)));
            Assert.IsFalse(h.CanUndo);
            h.Push(a);
            h.Push(b);
            Assert.AreSame(b, h.Current);
            Assert.IsTrue(h.Undo());
            Assert.AreSame(a, h.Current);
            Assert.IsTrue(h.CanRedo);
            Assert.IsTrue(h.Redo());
            Assert.AreSame(b, h.Current);
            h.Undo();
            h.Push(Drawing.Empty);
            Assert.IsFalse(h.CanRedo, "新しく書いたら、やりなおしの先は消える");
            h.Undo();
            h.Undo();
            Assert.IsFalse(h.Undo());
        }

        [Test]
        public void RainbowColorChangesAlongTheStroke()
        {
            var c0 = PenPalette.ColorAt(PenPalette.Rainbow, 0f);
            var c1 = PenPalette.ColorAt(PenPalette.Rainbow, 0.3f);
            Assert.AreNotEqual(c0, c1);
            Assert.AreEqual(PenPalette.Colors[1], PenPalette.ColorAt(1, 0.3f));
        }

        [Test]
        public void SavedStrokesRoundTrip()
        {
            var s = TestDrawings.Densify(new List<Vector2> { new Vector2(0.1f, 0.1f), new Vector2(0.5f, 0.5f), new Vector2(0.9f, 0.2f) }, 0.084f, PenPalette.Rainbow);
            var save = StrokeSave.From(s);
            Assert.Less(save.q.Length / 2, s.Points.Length, "まっすぐな所の点はへる");
            var back = save.ToStroke();
            Assert.AreEqual(PenPalette.Rainbow, back.Color);
            Assert.AreEqual(0.084f, back.Width, 1e-4f);
            Assert.AreEqual(s.Points[0].x, back.Points[0].x, 1e-3f);
            Assert.AreEqual(s.Points.Last().y, back.Points.Last().y, 1e-3f);
            Assert.AreEqual(s.Length, back.Length, 0.01f);
        }

        [Test]
        public void RecordSerializesToJson()
        {
            var d = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.8f)) });
            var r = MojiRecord.Create("あ", MojiCategory.Hiragana, "あ", d, 0.72f, "a1", "けん");
            r.AddFriend("x");
            r.AddFriend("x");
            r.AddFriend("y");
            var json = JsonUtility.ToJson(r);
            var back = JsonUtility.FromJson<MojiRecord>(json);
            Assert.AreEqual("あ", back.ch);
            Assert.AreEqual(MojiCategory.Hiragana, back.Category);
            Assert.AreEqual("けん", back.authorName);
            Assert.AreEqual(1, back.ToDrawing().Strokes.Count);
            Assert.AreEqual("x", back.BestFriend());
            Assert.AreEqual(2, back.FriendCount("x"));
            Assert.IsTrue(back.IsActive);
            StringAssert.Contains("ねん", back.DateLabel());
        }

        [Test]
        public void SettingsDefaultsAreSane()
        {
            var s = new AppSettings();
            s.EnsureDefaults();
            Assert.AreEqual(0.3f, s.threshold, 1e-5f, "立体になるのは 30% から");
            Assert.AreEqual(0, s.kanjiLevel, "漢字は、はじめはロック");
            Assert.AreEqual(1, s.authors.Count);
            Assert.AreEqual(s.authors[0].id, s.lastAuthorId);
            Assert.AreEqual("a2", s.NewAuthorId());
        }
    }

    public class CanvasTests
    {
        [Test]
        public void SegmentPaintsInkAndKeepsPaperElsewhere()
        {
            var c = new CanvasRaster(64);
            c.Segment(new Vector2(0.2f, 0.5f), new Vector2(0.8f, 0.5f), 3f, PenPalette.Colors[1], PenPalette.Colors[1]);
            // y は下向き、テクスチャは下から：0.5 は 32 行目
            Assert.AreEqual(PenPalette.Colors[1], c.Pixels[(64 - 1 - 32) * 64 + 32]);
            Assert.AreEqual(CanvasRaster.Paper.r, c.Pixels[5 * 64 + 5].r);
        }

        [Test]
        public void TemplateShowsUnderInkAndRedrawRestoresIt()
        {
            var c = new CanvasRaster(96);
            c.BuildBase(GlyphLibrary.Get("一"), false, 0.8f);
            var before = (Color32[])c.Pixels.Clone();
            int changed = 0;
            for (int i = 0; i < before.Length; i++)
                if (before[i].r != CanvasRaster.Paper.r) changed++;
            Assert.Greater(changed, 200, "お手本とマス目が見える");
            c.Redraw(new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f)) }));
            c.Redraw(Drawing.Empty);
            CollectionAssert.AreEqual(before, c.Pixels);
        }
    }

    public class PersonalityTests
    {
        [Test]
        public void SameSeedGivesSameTraits()
        {
            var a = Personality.For("あ", 42, Drawing.Empty);
            var b = Personality.For("あ", 42, Drawing.Empty);
            Assert.AreEqual(a.Temper, b.Temper);
            Assert.AreEqual(a.Energy, b.Energy);
            Assert.AreEqual(a.Style, b.Style);
        }

        [Test]
        public void ShapesPickSignatureMoves()
        {
            var rnd = new System.Random(1);
            Assert.AreEqual(MoveStyle.Roll, Personality.StyleFor("の", null, rnd));
            Assert.AreEqual(MoveStyle.Roll, Personality.StyleFor("O", null, rnd));
            Assert.AreEqual(MoveStyle.Pogo, Personality.StyleFor("1", null, rnd));
            Assert.AreEqual(MoveStyle.Slither, Personality.StyleFor("S", null, rnd));
            Assert.AreEqual(MoveStyle.Spin, Personality.StyleFor("十", null, rnd));
            Assert.AreEqual(MoveStyle.Inch, Personality.StyleFor("ー", null, rnd));
            // 表にない文字は、形から
            var wide = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.55f)) });
            Assert.AreEqual(MoveStyle.Inch, Personality.StyleFor("曜", wide, rnd));
        }

        [Test]
        public void EveryTemperAndStyleHasJapaneseLabels()
        {
            foreach (Temper t in System.Enum.GetValues(typeof(Temper)))
            {
                Assert.IsNotEmpty(Personality.TemperLabel(t));
                Assert.IsNotEmpty(Personality.TemperDescription(t));
            }
            foreach (MoveStyle s in System.Enum.GetValues(typeof(MoveStyle)))
                Assert.IsNotEmpty(Personality.StyleLabel(s));
        }
    }

    public class ComboTests
    {
        [Test]
        public void TwoTreesMakeAWood()
        {
            var list = Combos.Possible(new[] { "木", "木", "あ" });
            Assert.IsTrue(list.Any(c => c.Result == "林"));
            Assert.IsFalse(list.Any(c => c.Result == "森"), "木が 2 つでは 森 にならない");
            var three = Combos.Possible(new[] { "木", "木", "木" });
            Assert.AreEqual("森", three[0].Result, "3 つの がったいを さきに");
        }

        [Test]
        public void DakutenMakesVoicedKana()
        {
            var list = Combos.Possible(new[] { "か", "゛" });
            Assert.AreEqual("が", list.Single().Result);
            Assert.AreEqual("が", list[0].Reading);
            Assert.AreEqual("ぱ", Combos.Possible(new[] { "は", "゜" }).Single().Result);
            Assert.AreEqual("ば", Combos.FindResult("ば").Reading);
            Assert.AreEqual("ぶ", Combos.FindResult("ブ").Reading);
        }

        [Test]
        public void ComposePutsPartsIntoTheirSlots()
        {
            var combo = Combos.All.First(c => c.Result == "明");
            var full = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.05f, 0.5f), new Vector2(0.95f, 0.5f)) });
            var d = Combos.Compose(combo, new[] { full, full });
            Assert.AreEqual(2, d.Strokes.Count);
            Assert.Less(d.Strokes[0].Bounds().xMax, 0.5f, "日 は左");
            Assert.Greater(d.Strokes[1].Bounds().xMin, 0.35f, "月 は右");
            foreach (var s in d.Strokes)
                foreach (var p in s.Points)
                {
                    Assert.That(p.x, Is.InRange(0f, 1f));
                    Assert.That(p.y, Is.InRange(0f, 1f));
                }
        }

        [Test]
        public void ComposeMovesDakutenToTheTopRight()
        {
            var combo = Combos.Possible(new[] { "か", "゛" })[0];
            var ka = TestDrawings.Ideal("か");
            var mark = new Drawing(new List<Stroke>
            {
                TestDrawings.Line(new Vector2(0.4f, 0.4f), new Vector2(0.45f, 0.55f)),
                TestDrawings.Line(new Vector2(0.55f, 0.4f), new Vector2(0.6f, 0.55f)),
            });
            var d = Combos.Compose(combo, new[] { ka, mark });
            var last = d.Strokes[d.Strokes.Count - 1].Bounds();
            Assert.Greater(last.xMin, 0.7f);
            Assert.Less(last.yMax, 0.3f);
        }

        [Test]
        public void EveryComboResultIsAUniqueRecipeWithReading()
        {
            foreach (var c in Combos.All)
            {
                Assert.IsNotEmpty(c.Reading, c.Result);
                Assert.GreaterOrEqual(c.Parts.Length, 2, c.Result);
                for (int i = 0; i < c.Parts.Length; i++)
                {
                    var slot = Combos.Slot(c, i);
                    Assert.Greater(slot.width, 0.2f, c.Result);
                }
            }
        }

        [Test]
        public void WordsNeedEveryLetter()
        {
            var w = Words.Possible(new[] { "い", "ぬ", "ね" });
            CollectionAssert.Contains(w, "いぬ");
            CollectionAssert.DoesNotContain(w, "ねこ");
            CollectionAssert.DoesNotContain(Words.Possible(new[] { "も" }), "もも", "おなじ文字が 2 つ いる");
            CollectionAssert.Contains(Words.Possible(new[] { "も", "も" }), "もも");
            Assert.AreEqual("はなび", Words.ReadingOf("花火"));
        }
    }

    public class MeshTests
    {
        [Test]
        public void TubeMeshIsValidAndStandsOnFeet()
        {
            var d = TestDrawings.Ideal("あ");
            var shape = MojiMeshBuilder.Build(new Drawing(new List<Stroke>
            {
                TestDrawings.Line(new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.2f)),
                TestDrawings.Line(new Vector2(0.5f, 0.1f), new Vector2(0.5f, 0.9f), 0.084f),
            }));
            var m = shape.Mesh;
            Assert.Greater(m.vertexCount, 100);
            foreach (var v in m.vertices) Assert.IsFalse(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z));
            Assert.AreEqual(MojiMeshBuilder.GroundLift, m.bounds.min.y, 0.01f, "いちばん下は地面にすわる（足はない）");
            Assert.Greater(shape.Height, 0.7f);
            Assert.AreEqual(shape.Height, shape.Top.y, 0.02f, "おうかん は いちばん上");
            Assert.AreEqual(m.bounds.center.y, shape.Center.y, 1e-4f);
            _ = d;
        }

        [Test]
        public void TrianglesFaceOutward()
        {
            var shape = MojiMeshBuilder.Build(new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.2f, 0.5f), new Vector2(0.8f, 0.5f)) }));
            var v = shape.Mesh.vertices;
            var n = shape.Mesh.normals;
            var t = shape.Mesh.triangles;
            int good = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                var avg = n[t[i]] + n[t[i + 1]] + n[t[i + 2]];
                if (Vector3.Dot(face, avg) > 0) good++;
            }
            Assert.Greater(good, t.Length / 3 * 0.98f, "面は外向き（Unity は時計回りが表）");
        }

        [Test]
        public void TextReadsCorrectlyFromTheFront()
        {
            // 書いた紙の右は、正面から見て右（= -x）
            Assert.Less(MojiMeshBuilder.ToLocal(new Vector2(0.9f, 0.5f)).x, MojiMeshBuilder.ToLocal(new Vector2(0.1f, 0.5f)).x);
            Assert.Greater(MojiMeshBuilder.ToLocal(new Vector2(0.5f, 0.1f)).y, MojiMeshBuilder.ToLocal(new Vector2(0.5f, 0.9f)).y);
        }

        [Test]
        public void DotsBecomeSpheres()
        {
            var shape = MojiMeshBuilder.Build(new Drawing(new List<Stroke> { new Stroke(1, 0.06f, new[] { new Vector2(0.5f, 0.5f) }) }));
            Assert.Greater(shape.Mesh.vertexCount, 50);
            Assert.AreEqual(PenPalette.Colors[1], shape.Mesh.colors32[0]);
        }
    }
}

namespace Mojimoji.Tests
{
    public class ActionLibraryTests
    {
        [Test]
        public void ThereAreAboutAHundredActionsWithUniqueIdsAndJapaneseNames()
        {
            var all = MojiActions.All;
            Assert.GreaterOrEqual(all.Count(d => !d.Manual), 100, "わざ は 100 しゅるい いじょう");
            Assert.AreEqual(all.Count, all.Select(d => d.Id).Distinct().Count(), "id は ひとつずつ");
            foreach (var d in all)
            {
                Assert.IsNotNull(d.Tick, d.Id);
                Assert.IsNotEmpty(d.Name, d.Id);
                Assert.IsTrue(d.Name.Any(ch => ch >= 0x3040 && ch <= 0x30FF), d.Id + " の名前は かな");
                Assert.Greater(d.MinDur, 0f, d.Id);
                Assert.GreaterOrEqual(d.MaxDur, d.MinDur, d.Id);
                Assert.Greater(d.Weight(new Traits { Energy = 0.5f, Social = 0.5f, Curiosity = 0.5f, Sleepy = 0.5f, Hungry = 0.5f, Rhythm = 0.5f }), 0f, d.Id);
            }
        }

        [Test]
        public void EveryKindHasSeveralActions()
        {
            foreach (ActionKind k in System.Enum.GetValues(typeof(ActionKind)))
            {
                if (k == ActionKind.Special) continue;
                Assert.GreaterOrEqual(MojiActions.All.Count(d => d.Kind == k), 8, k.ToString());
            }
            Assert.GreaterOrEqual(MojiActions.All.Count(d => d.Social), 12, "ふたりで する わざ");
            Assert.IsNotNull(MojiActions.Get("greet"));
            Assert.IsNull(MojiActions.Get("nope"));
        }
    }

    public class VoiceTests
    {
        static float Rms(float[] s) => Mathf.Sqrt(s.Sum(x => x * x) / Mathf.Max(1, s.Length));

        [Test]
        public void QuietRecordingsBecomeLoud()
        {
            int rate = 16000;
            var quiet = Enumerable.Range(0, rate).Select(i => Mathf.Sin(i * 0.06f) * 0.03f * (i > 2000 && i < 14000 ? 1f : 0f)).ToArray();
            var o = VoiceRecorder.Clean(quiet, rate);
            Assert.Greater(o.Length, rate / 2, "しずかな所だけ 切る");
            Assert.Greater(Rms(o), 0.15f, "小さい声も よく聞こえる大きさに");
            Assert.LessOrEqual(o.Max(Mathf.Abs), 1f);
        }

        [Test]
        public void LoudRecordingsDoNotClip()
        {
            var loud = Enumerable.Range(0, 16000).Select(i => Mathf.Sin(i * 0.05f) * 0.99f).ToArray();
            var o = VoiceRecorder.Clean(loud, 16000);
            Assert.LessOrEqual(o.Max(Mathf.Abs), 1f);
        }

        [Test]
        public void PlaybackGainFollowsTheSetting()
        {
            var s = Enumerable.Range(0, 8000).Select(i => Mathf.Sin(i * 0.05f) * 0.3f).ToArray();
            var big = VoiceRecorder.WithGain(s, 2.4f);
            var small = VoiceRecorder.WithGain(s, 0.6f);
            Assert.Greater(Rms(big), Rms(s) * 1.5f);
            Assert.Less(Rms(small), Rms(s));
            Assert.LessOrEqual(big.Max(Mathf.Abs), 1f, "大きくしても われない");
            Assert.AreEqual(s[100], VoiceRecorder.WithGain(s, 1f)[100], "ふつう は そのまま");
            var st = new AppSettings();
            st.EnsureDefaults();
            Assert.AreEqual(1.6f, st.VoiceGain, 1e-4f, "はじめは「おおきい」");
            st.voiceVolume = 9;
            st.EnsureDefaults();
            Assert.AreEqual(AppSettings.VoiceGains.Length - 1, st.voiceVolume);
        }
    }

    public class TracerTests
    {
        [Test]
        public void TracedTemplateIsAFewLongStrokesThatScoreHigh()
        {
            foreach (var ch in new[] { "あ", "木", "の", "A", "8", "ー" })
            {
                var d = SkeletonTracer.IdealDrawing(ch, 1);
                Assert.Greater(d.Strokes.Count, 0, ch);
                Assert.Less(d.Strokes.Count, 25, ch + " は ながい線に まとまる");
                var r = SimilarityScorer.Score(d, ch);
                Assert.Greater(r.Score, 0.85f, ch + " " + r);
                var shape = MojiMeshBuilder.Build(d);
                Assert.Less(shape.Mesh.vertexCount, 20000, ch + " の体が おもすぎない");
            }
        }

        [Test]
        public void DemoCountComesFromTheUrl()
        {
            Assert.AreEqual(MojiApp.DemoDefault, MojiApp.DemoCount("https://example.com/?demo"));
            Assert.AreEqual(150, MojiApp.DemoCount("https://example.com/?x=1&demo=150"));
            Assert.AreEqual(MojiApp.DemoMax, MojiApp.DemoCount("https://example.com/?demo=99999"));
            Assert.AreEqual(MojiApp.DemoDefault, MojiApp.DemoCount("https://example.com/?demo=abc"));
            Assert.AreEqual("mojimoji_demo", MojiApp.DemoFolder(MojiApp.DemoDefault), "いままでの デモの 保存先は そのまま");
            Assert.AreNotEqual(MojiApp.DemoFolder(20), MojiApp.DemoFolder(150));
        }

        [Test]
        public void FieldCountSnapsToTheChoices()
        {
            Assert.AreEqual(50, AppSettings.SnapFieldCount(7));
            Assert.AreEqual(150, AppSettings.SnapFieldCount(120));
            Assert.AreEqual(200, AppSettings.SnapFieldCount(999));
            foreach (var (old, now) in new[] { (20, 50), (40, 100), (60, 150), (80, 100), (150, 150) })
            {
                var s = new AppSettings { maxOnField = old };
                s.EnsureDefaults();
                Assert.AreEqual(now, s.maxOnField, $"まえの {old} は {now} に");
            }
            Assert.AreEqual(100, new AppSettings().maxOnField, "はじめは 100 ぴき");
            CollectionAssert.Contains(AppSettings.FieldCounts, 200);
        }

        [Test]
        public void DemoUrlIsDetected()
        {
            Assert.IsTrue(MojiApp.IsDemoUrl("https://example.com/mojimoji/?demo"));
            Assert.IsTrue(MojiApp.IsDemoUrl("http://localhost:8777/?x=1&demo=1"));
            Assert.IsFalse(MojiApp.IsDemoUrl("https://example.com/mojimoji/"));
            Assert.IsFalse(MojiApp.IsDemoUrl("https://example.com/?demonstration"));
            Assert.IsFalse(MojiApp.IsDemoUrl(""));
        }
    }
}
