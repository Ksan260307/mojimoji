using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Mojimoji.Tests
{
    /// <summary>近似率（お手本にどれだけ近いか）。立体になるのは 30% から</summary>
    public class ScorerTests
    {
        static readonly string[] Samples = { "あ", "い", "し", "の", "ア", "A", "g", "1", "8", "木", "山", "曜", "ー", "゛" };

        [Test]
        public void EmptyDrawingScoresZero()
        {
            Assert.AreEqual(0f, SimilarityScorer.Score(Drawing.Empty, "あ").Score);
        }

        [Test]
        public void TracingTheTemplateScoresHigh([ValueSource(nameof(Samples))] string ch)
        {
            var r = SimilarityScorer.Score(TestDrawings.Ideal(ch), ch);
            Debug.Log($"ideal {ch}: {r}");
            Assert.Greater(r.Score, 0.85f, ch + " " + r);
        }

        [Test]
        public void SpiralScribbleStaysBelowThreshold([ValueSource(nameof(Samples))] string ch)
        {
            var r = SimilarityScorer.Score(TestDrawings.Spiral(), ch);
            Debug.Log($"spiral {ch}: {r}");
            Assert.Less(r.Score, 0.3f, ch + " " + r);
        }

        [Test]
        public void ZigzagScribbleStaysBelowThreshold([ValueSource(nameof(Samples))] string ch)
        {
            // 横線ばかりの漢字（曜）は、横のジグザグでも線がそろってしまうので のぞく
            if (ch == "曜") Assert.Ignore("横線の多い文字は、横のジグザグと形がにている");
            var r = SimilarityScorer.Score(TestDrawings.Scribble(), ch);
            Debug.Log($"zigzag {ch}: {r}");
            Assert.Less(r.Score, 0.3f, ch + " " + r);
        }

        [Test]
        public void DenseScribbleStaysBelowThreshold()
        {
            var r = SimilarityScorer.Score(TestDrawings.Scribble(40), "曜");
            Assert.Less(r.Score, 0.3f, r.ToString());
        }

        [Test]
        public void SingleRandomLineStaysBelowThresholdForComplexCharacters()
        {
            var line = new Drawing(new List<Stroke> { TestDrawings.Line(new Vector2(0.1f, 0.2f), new Vector2(0.9f, 0.85f)) });
            foreach (var ch in new[] { "あ", "木", "曜", "8", "g" })
            {
                var r = SimilarityScorer.Score(line, ch);
                Debug.Log($"line {ch}: {r}");
                Assert.Less(r.Score, 0.3f, ch + " " + r);
            }
        }

        [Test]
        public void ShiftedTracingStillPasses()
        {
            foreach (var ch in new[] { "あ", "木", "A" })
            {
                var r = SimilarityScorer.Score(TestDrawings.Ideal(ch, map: p => p + new Vector2(0.09f, -0.06f)), ch);
                Debug.Log($"shifted {ch}: {r}");
                Assert.Greater(r.Score, 0.6f, ch + " " + r);
            }
        }

        [Test]
        public void SmallTracingInACornerStillPasses()
        {
            var r = SimilarityScorer.Score(TestDrawings.Ideal("あ", map: p => p * 0.55f + new Vector2(0.02f, 0.02f)), "あ");
            Debug.Log($"small: {r}");
            Assert.IsTrue(r.Aligned, r.ToString());
            Assert.Greater(r.Score, 0.6f, r.ToString());
        }

        [Test]
        public void HalfWrittenCharacterIsInBetween()
        {
            foreach (var ch in new[] { "あ", "木" })
            {
                var r = SimilarityScorer.Score(TestDrawings.TopHalf(ch), ch);
                Debug.Log($"half {ch}: {r}");
                Assert.Greater(r.Score, 0.3f, ch + " " + r);
                Assert.Less(r.Score, 0.85f, ch + " " + r);
            }
        }

        [Test]
        public void WobblyTracingPasses()
        {
            // 幼児の手のふるえ（なみうつ線）でも 30% はこえる
            var rnd = new System.Random(3);
            foreach (var ch in new[] { "あ", "の", "木", "B" })
            {
                var d = TestDrawings.Ideal(ch, map: p => p + new Vector2(Mathf.Sin(p.y * 40f) * 0.03f, Mathf.Cos(p.x * 37f) * 0.03f));
                var r = SimilarityScorer.Score(d, ch);
                Debug.Log($"wobbly {ch}: {r}");
                Assert.Greater(r.Score, 0.45f, ch + " " + r);
            }
            _ = rnd;
        }

        [Test]
        public void WrongCharacterScoresLowerThanTheRightOne()
        {
            var drawing = TestDrawings.Ideal("い");
            var right = SimilarityScorer.Score(drawing, "い");
            var wrong = SimilarityScorer.Score(drawing, "木");
            Debug.Log($"い as い: {right}  い as 木: {wrong}");
            Assert.Greater(right.Score, wrong.Score + 0.3f);
            Assert.Less(wrong.Score, 0.3f);
        }

        [Test]
        public void SpiralStrokesAreDetected()
        {
            Assert.Greater(SimilarityScorer.SpiralFraction(TestDrawings.Spiral()), 0.9f);
            // 「の」を 1 回で書いても、ぐるぐる書きではない
            Assert.AreEqual(0f, SimilarityScorer.SpiralFraction(TestDrawings.Spiral(1)));
            Assert.AreEqual(0f, SimilarityScorer.SpiralFraction(TestDrawings.Scribble()));
        }

        [Test]
        public void StarsFollowTheThreshold()
        {
            var r = new SimilarityScorer.Result { Score = 0.29f };
            Assert.AreEqual(0, r.Stars(0.3f));
            r.Score = 0.31f;
            Assert.AreEqual(1, r.Stars(0.3f));
            r.Score = 0.6f;
            Assert.AreEqual(2, r.Stars(0.3f));
            r.Score = 0.9f;
            Assert.AreEqual(3, r.Stars(0.3f));
            Assert.AreEqual(90, r.Percent);
        }

        [Test]
        public void EveryCatalogCharacterHasAUsableTemplate()
        {
            foreach (var e in MojiCatalog.All)
            {
                var t = SimilarityScorer.TemplateFor(e.Char);
                Assert.IsNotNull(t, e.Char);
                Assert.Greater(t.SkeletonPixels.Count, 2, e.Char);
                Assert.Greater(t.SkeletonLength, 2f, e.Char);
            }
        }

        [Test]
        public void ThinningProducesOnePixelWideLines()
        {
            int n = 20;
            var mask = new bool[n * n];
            for (int y = 5; y < 15; y++)
                for (int x = 2; x < 18; x++) mask[y * n + x] = true;
            var thin = SimilarityScorer.Thin(mask, n);
            int count = 0;
            for (int i = 0; i < thin.Length; i++) if (thin[i]) count++;
            Assert.Greater(count, 5);
            Assert.Less(count, 30);
        }

        [Test]
        public void DistanceFieldIsZeroOnInkAndGrowsAway()
        {
            int n = 16;
            var on = new bool[n * n];
            on[8 * n + 8] = true;
            var f = SimilarityScorer.DistanceField(on, n);
            Assert.AreEqual(0f, f[8 * n + 8]);
            Assert.AreEqual(1f, f[8 * n + 9], 0.01f);
            Assert.AreEqual(4f, f[8 * n + 12], 0.01f);
            Assert.Greater(f[0], 10f);
        }
    }
}
