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
    /// アプリぜんたいを うごかす テスト（牧場・書く・もじっこ・ことば・がったい・ダンス・おやつ・保存）。
    /// 保存先は テストごとの一時フォルダ。時間は はやおくり（timeScale）で。
    /// </summary>
    public class AppPlayTests
    {
        string _root;
        MojiApp _app;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = Path.Combine(Application.temporaryCachePath, "mojitest_" + System.Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_root);
            yield return Boot();
        }

        IEnumerator Boot()
        {
            var camGo = new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            var appGo = new GameObject("App");
            appGo.SetActive(false);
            _app = appGo.AddComponent<MojiApp>();
            _app.StoreRootOverride = _root;
            _app.ShowTitleOnBoot = false;
            appGo.SetActive(true);
            _app.Boot();
            yield return null;
            Assert.IsTrue(_app.Ready);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null) Object.Destroy(go);
            yield return null;
            try { Directory.Delete(_root, true); } catch { }
        }

        MojiRecord MakeRecord(string ch, Drawing d = null)
        {
            var e = MojiCatalog.Find(ch);
            d = d ?? TestDrawings.Ideal(ch);
            var r = MojiRecord.Create(ch, e.Category, e.Reading, d, 0.9f, _app.Settings.authors[0].id, _app.Settings.authors[0].name);
            _app.Store.Save(r);
            _app.ReplaceRecord(r);
            return r;
        }

        MojiCreature SpawnAt(string ch, Vector3 at)
        {
            var r = MakeRecord(ch);
            return _app.Director.Spawn(r, at);
        }

        static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        // ------------------------------------------------------------------
        [UnityTest]
        public IEnumerator RanchIsBuiltFromTheLayout()
        {
            var f = _app.Field;
            Assert.IsNotNull(f);
            Assert.AreEqual("ranch", f.Id);
            Assert.Greater(f.Obstacles.Count, 15, "納屋・木・干し草などを よける");
            Assert.IsTrue(f.Pois.Any(p => p.type == "eat"));
            Assert.IsTrue(f.Pois.Any(p => p.type == "dance"));
            Assert.IsNotNull(f.GroundCollider);
            Assert.IsTrue(f.transform.Find("Barn") != null);
            Assert.Greater(f.transform.Find("Fence").childCount, 40, "さくが まわりを かこむ");
            Assert.AreEqual(1, f.Spinners.Count, "風車の羽根");
            Assert.Greater(f.Clouds.Count, 3);
            // 行き先は、物にめりこんでいない
            foreach (var p in f.Pois.Where(p => p.type != "nap" && p.type != "dance"))
                Assert.IsTrue(f.IsFree(f.PoiSpot(p, 1f, 0.3f), 0.25f), p.type);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryFieldHasItsOwnSkyMusicAndWater()
        {
            MakeRecord("ね");
            MakeRecord("こ");
            _app.Director.SyncWithRecords(_app.Records, 40);
            yield return null;
            Color ranchSky = RenderSettings.skybox.GetColor("_Top");
            Assert.AreEqual("bgm_ranch", _app.Audio.CurrentBgm);
            foreach (var id in new[] { "beach", "forest", "snow", "space" })
            {
                _app.ChangeField(id);
                yield return null;
                var f = _app.Field;
                Assert.AreEqual(id, f.Id);
                Assert.AreEqual(id, _app.Settings.fieldId);
                Assert.IsNotNull(f.GroundCollider, id + ": 地面の 当たり判定");
                Assert.IsNull(f.transform.Find("Fence"), id + ": さくは ない");
                Assert.Greater(f.Obstacles.Count, 10, id + ": 物を よける");
                Assert.AreEqual("bgm_" + id, _app.Audio.CurrentBgm, id + ": フィールドの BGM");
                Assert.AreNotEqual(ranchSky, RenderSettings.skybox.GetColor("_Top"), id + ": 空の色");
                Assert.AreEqual(2, _app.Director.Creatures.Count, id + ": もじっこ も おひっこし");
                // 木・草・花は 海や小川の中に 生えていない
                foreach (Transform t in f.transform)
                {
                    if (!(t.name.StartsWith("Tree_") || t.name.StartsWith("Bush") || t.name == "Fern")) continue;
                    Assert.IsFalse(f.Layout.InWater(new Vector2(t.position.x, t.position.z)), $"{id}: {t.name} が 水の中 {t.position}");
                }
                foreach (var p in f.Pois.Where(p => p.type != "nap" && p.type != "dance"))
                    Assert.IsTrue(f.IsFree(f.PoiSpot(p, 1f, 0.3f), 0.25f), id + ": " + p.type);
                yield return Wait(2f);
                foreach (var c in _app.Director.Creatures)
                {
                    var xz = new Vector2(c.transform.position.x, c.transform.position.z);
                    Assert.IsTrue(f.IsInside(c.transform.position, -0.6f), $"{id}: {c.Record.ch} が 外に でた {xz}");
                    Assert.IsFalse(f.Layout.InWater(xz), $"{id}: {c.Record.ch} が 水の中");
                }
            }
            _app.ChangeField("ranch");
            yield return null;
            Assert.AreEqual("ranch", _app.Field.Id);
            Assert.AreEqual("bgm_ranch", _app.Audio.CurrentBgm);
            Assert.AreEqual(ranchSky, RenderSettings.skybox.GetColor("_Top"), "牧場の空に もどる");
            Assert.IsNotNull(_app.Field.transform.Find("Fence"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WritingAPassingCharacterDropsItIntoTheRanch()
        {
            _app.UI.Write.Open(MojiCategory.Hiragana);
            yield return null;
            _app.UI.Write.ShowDraw(MojiCatalog.Find("い"));
            yield return null;
            var canvas = _app.UI.Write.Canvas;
            foreach (var s in TestDrawings.Ideal("い").Strokes) canvas.AddStrokeForTest(s);
            _app.UI.Write.Submit();
            Assert.GreaterOrEqual(_app.UI.Write.LastResult.Score, 0.3f, _app.UI.Write.LastResult.ToString());
            var rec = _app.UI.Write.LastRecord;
            Assert.IsNotNull(rec);
            Assert.IsTrue(File.Exists(Path.Combine(_root, "chars", rec.id + ".json")), "すぐに保存される");
            _app.UI.CloseModal();
            _app.UI.Write.Release();
            yield return null;
            var c = _app.Director.Find(rec.id);
            Assert.IsNotNull(c, "牧場に出てくる");
            Assert.AreEqual(Act.Falling, c.Current);
            Assert.AreSame(c, _app.Director.Selected);
            Time.timeScale = 3f;
            yield return Wait(5f);
            Assert.AreNotEqual(Act.Falling, c.Current, "地面について ふくらんだ " + c.DebugState);
            Assert.Less(c.transform.position.y, 0.3f);
            Assert.IsFalse(_app.UI.Write.IsOpen);
        }

        [UnityTest]
        public IEnumerator FailingCharacterCanBeRewritten()
        {
            _app.UI.Write.Open(MojiCategory.Kanji1);
            _app.UI.Write.ShowDraw(MojiCatalog.Find("木"));
            yield return null;
            _app.UI.Write.Canvas.AddStrokeForTest(TestDrawings.Line(new Vector2(0.1f, 0.9f), new Vector2(0.9f, 0.85f)));
            _app.UI.Write.Submit();
            Assert.Less(_app.UI.Write.LastResult.Score, 0.3f);
            Assert.IsNull(_app.UI.Write.LastRecord, "立体にならない");
            Assert.AreEqual(0, _app.Records.Count);
            _app.UI.CloseModal();
            Assert.IsTrue(_app.UI.Write.IsDrawing, "書く画面のまま（線ものこる）");
            Assert.AreEqual(1, _app.UI.Write.Canvas.History.Current.Strokes.Count);
            Assert.IsTrue(_app.UI.Write.Canvas.Undo());
            Assert.IsTrue(_app.UI.Write.Canvas.History.Current.IsEmpty);
            _app.UI.Write.Close();
        }

        [UnityTest]
        public IEnumerator CreaturesWanderInsideTheFenceAndAvoidTheBarn()
        {
            var list = new List<MojiCreature>();
            string[] chars = { "あ", "の", "1", "S", "十", "ー", "ふ", "A", "Z", "き" };
            for (int i = 0; i < chars.Length; i++)
                list.Add(SpawnAt(chars[i], new Vector3(Mathf.Sin(i) * 6f, 0, Mathf.Cos(i) * 6f)));
            Time.timeScale = 4f;
            var styles = new HashSet<MoveStyle>(list.Select(c => c.Traits.Style));
            Assert.GreaterOrEqual(styles.Count, 6, "いろいろな うごきかた");
            var start = list.Select(c => c.transform.position).ToList();
            var barn = _app.Field.Obstacles.First(o => o.Kit == "Barn");
            for (int k = 0; k < 40; k++)
            {
                yield return Wait(0.5f);
                foreach (var c in list)
                {
                    var p = c.transform.position;
                    Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.z), c.name);
                    Assert.Less(new Vector2(p.x, p.z).magnitude, _app.Field.PlayRadius + 0.3f, c.name + " がさくの外");
                    Assert.Greater((new Vector2(p.x, p.z) - barn.Center).magnitude, barn.Radius * 0.8f, c.name + " が納屋の中");
                }
            }
            int moved = list.Count(c => Vector3.Distance(c.transform.position, start[list.IndexOf(c)]) > 1f);
            Assert.Greater(moved, 5, "もじっこ が うごきまわる");
        }

        [UnityTest]
        public IEnumerator NearbyCreaturesGreetAndBecomeFriends()
        {
            var a = SpawnAt("あ", new Vector3(-1.5f, 0, -5f));
            var b = SpawnAt("い", new Vector3(1.5f, 0, -5f));
            yield return null;
            Assert.IsTrue(_app.Director.RequestSocial(a, "greet"));
            Assert.AreEqual("greet", a.Run.Def.Id);
            Assert.AreEqual("greet", b.Run.Def.Id);
            Assert.IsTrue(a.Run.Leader);
            Assert.IsFalse(b.Run.Leader);
            Assert.IsTrue(a.Busy, "ふたりの わざ の あいだは、ほかのことに よばれない");
            Time.timeScale = 3f;
            for (int i = 0; i < 16; i++)
            {
                yield return Wait(0.5f);
                Debug.Log($"greet {Time.time:0.0} {a.DebugState} | {b.DebugState} dt={Time.deltaTime:0.000}");
            }
            Assert.AreEqual(1, a.Record.FriendCount(b.Record.id), "なかよし が ふえる");
            Assert.AreEqual(b.Record.id, a.Record.BestFriend());
            _app.Director.FlushSaves();
            var saved = _app.Store.Load(a.Record.id);
            Assert.AreEqual(1, saved.FriendCount(b.Record.id), "なかよし も保存される");
        }

        [UnityTest]
        public IEnumerator LettersLineUpIntoAWord()
        {
            var i1 = SpawnAt("い", new Vector3(-4f, 0, -6f));
            var n = SpawnAt("ぬ", new Vector3(4f, 0, -8f));
            yield return null;
            Assert.IsTrue(_app.Director.TryWord("いぬ"));
            Assert.AreEqual(Act.Gather, i1.Current);
            Time.timeScale = 3f;
            float end = Time.time + 25f;
            while (_app.Director.EventRunning && Time.time < end) yield return null;
            Assert.IsFalse(_app.Director.EventRunning, "ことばあそびが おわる");
            // 画面の左から い・ぬ の順にならんだ（カメラの右向きに）
            var right = Vector3.ProjectOnPlane(_app.Cam.transform.right, Vector3.up);
            Assert.Less(Vector3.Dot(i1.transform.position, right), Vector3.Dot(n.transform.position, right) + 0.5f);
        }

        [UnityTest]
        public IEnumerator TwoTreesMergeIntoAWoodAndSplitBack()
        {
            var a = SpawnAt("木", new Vector3(-2f, 0, -6f));
            var b = SpawnAt("木", new Vector3(2f, 0, -6f));
            yield return null;
            Assert.IsTrue(_app.Director.TryMerge(a));
            Time.timeScale = 3f;
            float end = Time.time + 30f;
            while (_app.Director.EventRunning && Time.time < end) yield return null;
            var wood = _app.Director.Creatures.FirstOrDefault(c => c.Char == "林");
            Assert.IsNotNull(wood, "林 がうまれた");
            Assert.IsTrue(wood.Record.IsCombined);
            Assert.AreEqual(2, wood.Record.parts.Count);
            Assert.AreEqual("はやし", wood.Record.reading);
            Assert.IsNull(_app.Director.Find(a.Record.id), "もとの 木 は しまわれる");
            Assert.AreEqual(wood.Record.id, _app.Store.Load(a.Record.id).mergedInto);
            Assert.IsTrue(_app.Records.Any(r => r.id == wood.Record.id));

            _app.Director.Split(wood);
            yield return null;
            Assert.IsNull(_app.Director.Creatures.FirstOrDefault(c => c.Char == "林"));
            Assert.AreEqual(2, _app.Director.Creatures.Count(c => c.Char == "木"), "わかれて もどる");
            Assert.IsNull(_app.Store.Load(wood.Record.id), "林 の記録は けされる");
            Assert.IsTrue(_app.Store.Load(a.Record.id).IsActive);
        }

        [UnityTest]
        public IEnumerator SnowAndSpaceHaveTheirOwnWeather()
        {
            _app.ChangeField("snow");
            yield return null;
            var snow = _app.Field.GetComponentInChildren<FieldParticles>();
            Assert.IsNotNull(snow, "ゆきやま は 雪が ふる");
            Assert.AreEqual("snow", snow.Kind);
            Assert.AreEqual(0f, RenderSettings.skybox.GetFloat("_Stars"), 1e-4f, "昼の 空に 星は ない");
            var spring = _app.Field.transform.Find("Spring_Water").GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Assert.AreNotSame(_app.Assets.water, spring, "温泉の お湯は 池と ちがう 色");
            Assert.IsTrue(_app.Assets.IsWater(spring));
            Assert.AreSame(_app.Assets.glow, _app.Field.transform.Find("Snow_Lamp").GetComponentInChildren<MeshRenderer>().sharedMaterial, "街灯は 光る");
            yield return Wait(1f);
            Assert.Greater(snow.System.particleCount, 20, "雪が ふっている");

            _app.ChangeField("space");
            yield return null;
            var motes = _app.Field.GetComponentInChildren<FieldParticles>();
            Assert.IsNotNull(motes);
            Assert.AreEqual("motes", motes.Kind, "うちゅう は 光の つぶ");
            Assert.Greater(RenderSettings.skybox.GetFloat("_Stars"), 0.5f, "うちゅう は 星空");
            Assert.AreEqual(0, _app.Field.Clouds.Count, "うちゅう に 雲は ない");
            Assert.AreSame(_app.Assets.glow, _app.Field.transform.Find("Rocket").GetComponentInChildren<MeshRenderer>().sharedMaterial, "ロケットの 窓は 光る");
            Assert.IsTrue(_app.Assets.glow.IsKeywordEnabled("_GLOW"));
            Assert.IsFalse(_app.Assets.toon.IsKeywordEnabled("_GLOW"), "ふつうの 物は 光らない");
            Assert.AreNotSame(spring, _app.Field.transform.Find("Star_Water").GetComponentInChildren<MeshRenderer>().sharedMaterial, "星の いずみは むらさき");

            _app.ChangeField("ranch");
            yield return null;
            Assert.IsNull(_app.Field.GetComponentInChildren<FieldParticles>(), "牧場は なにも ふらない");
            Assert.AreEqual(0f, RenderSettings.skybox.GetFloat("_Stars"), 1e-4f);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TwoHundredCreaturesFitOnTheFieldAndDance()
        {
            _app.SeedDemo(200);
            Assert.AreEqual(200, _app.Records.Count);
            Assert.AreEqual(200, _app.Settings.maxOnField, "見本を 200 入れたら、200 ぴき でる");
            _app.Director.SyncWithRecords(_app.Records, _app.Settings.maxOnField);
            yield return null;
            Assert.AreEqual(200, _app.Director.Creatures.Count);
            var f = _app.Field;
            Time.timeScale = 3f;
            yield return Wait(4f);
            foreach (var c in _app.Director.Creatures)
                Assert.IsTrue(f.IsInside(c.transform.position, -0.6f), $"{c.Record.ch} が 外に でた {c.transform.position}");
            _app.Director.StartParty();
            Assert.IsTrue(_app.Director.Party.Active);
            yield return Wait(14f);
            // 8・12・16… 人の 輪が 9 つ。いちばん 外の 輪 + よゆう
            float outer = f.Layout.stage.r + 0.6f + 8 * 1.4f + 2f;
            int near = _app.Director.Creatures.Count(c => Vector3.Distance(c.transform.position, f.StageCenter) < outer);
            Assert.Greater(near, 185, "みんな ステージの まわりに あつまる");
            Assert.Less(outer, f.PlayRadius, "ダンスの 輪が 遊ぶ所に おさまる");
            Time.timeScale = 1f;
            _app.Director.SyncWithRecords(_app.Records, 50);
            yield return null;
            Assert.AreEqual(50, _app.Director.Creatures.Count, "へらすと こやで おやすみ");
        }

        [UnityTest]
        public IEnumerator DanceGathersEveryoneAroundTheStage()
        {
            var list = new List<MojiCreature>();
            for (int i = 0; i < 6; i++) list.Add(SpawnAt("あいうえおか"[i].ToString(), new Vector3(-8 + i * 3f, 0, -10f)));
            yield return null;
            _app.Director.StartParty();
            Assert.IsTrue(_app.Director.Party.Active);
            Assert.AreEqual("bgm_dance", _app.Audio.CurrentBgm);
            Assert.IsTrue(list.All(c => c.Current == Act.Dance));
            Time.timeScale = 4f;
            yield return Wait(10f);
            var stage = _app.Field.StageCenter;
            foreach (var c in list)
                Assert.Less(Vector3.Distance(c.transform.position, stage), 7f, c.name + " が ステージのまわりに");
            float end = Time.time + 40f;
            while (_app.Director.Party.Active && Time.time < end) yield return null;
            Assert.IsFalse(_app.Director.Party.Active, "ダンスは 64 拍で おわる");
            Assert.AreEqual("bgm_ranch", _app.Audio.CurrentBgm);
        }

        [UnityTest]
        public IEnumerator SnackAttractsAHungryCreature()
        {
            var c = SpawnAt("く", new Vector3(3f, 0, -4f));
            yield return Wait(0.2f);
            _app.Director.DropSnack(new Vector3(5f, 0, -6f));
            Assert.AreEqual(Act.Snack, c.Current);
            Time.timeScale = 3f;
            yield return Wait(4f);
            Assert.Less(Vector3.Distance(c.transform.position, new Vector3(5f, 0, -6f)), 1.5f, "りんごのところへ");
            Assert.AreEqual(1, c.Record.snacks);
        }

        [UnityTest]
        public IEnumerator RecordsSurviveARestart()
        {
            var r = MakeRecord("ア");
            _app.Store.SaveVoice(r.id, Enumerable.Range(0, 8000).Select(i => Mathf.Sin(i * 0.1f) * 0.5f).ToArray(), 16000);
            r.hasVoice = true;
            _app.Store.Save(r);
            _app.Settings.kanjiLevel = 2;
            _app.Settings.authors.Add(new AuthorInfo { id = "a2", name = "ゆい", color = 1 });
            _app.SaveSettings();
            _app.ChangeField("forest");
            // もういちど起動
            foreach (var go in Object.FindObjectsByType<GameObject>())
                if (go != null && go.transform.parent == null) Object.Destroy(go);
            yield return null;
            yield return Boot();
            Assert.AreEqual(1, _app.Records.Count);
            Assert.AreEqual("ア", _app.Records[0].ch);
            Assert.AreEqual(2, _app.Settings.kanjiLevel);
            Assert.AreEqual(2, _app.Settings.authors.Count);
            var clip = _app.Store.LoadVoice(r.id);
            Assert.IsNotNull(clip);
            Assert.AreEqual(8000, clip.samples);
            Assert.IsNotNull(_app.Director.Find(r.id), "牧場に もどってくる");
            Assert.AreEqual("forest", _app.Field.Id, "おわりに あそんだ フィールドで はじまる");
            Assert.AreEqual("bgm_forest", _app.Audio.CurrentBgm);
            Assert.IsTrue(_app.UI.Root.Query<Label>().ToList().Any(l => l.text == "もり"), "左上の ボタンも「もり」");
            Assert.IsFalse(_app.UI.Root.Query<Label>().ToList().Any(l => l.text == "ぼくじょう"));
        }

        [UnityTest]
        public IEnumerator ScreensOpenAndCloseWithoutErrors()
        {
            MakeRecord("ね");
            MakeRecord("こ");
            _app.Director.SyncWithRecords(_app.Records, 40);
            yield return null;
            _app.UI.Album.Open();
            yield return null;
            _app.UI.Profile.ShowRecord(_app.Records[0]);
            yield return null;
            _app.UI.CloseModal();
            _app.UI.CloseScreen();
            _app.UI.Settings.Open();
            yield return null;
            _app.UI.CloseScreen();
            _app.UI.OpenFieldSelect();
            yield return null;
            _app.UI.CloseModal();
            _app.ChangeField("nowhere");
            Assert.AreEqual("ranch", _app.Field.Id, "ない フィールドには いけない");
            var c = _app.Director.Creatures[0];
            _app.Director.Select(c);
            yield return null;
            Assert.AreSame(c.Record, _app.UI.Profile.Shown);
            _app.Director.Select(null);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator CreaturesHaveNoFaceOrLimbsAndDoNotSpeak()
        {
            var c = SpawnAt("あ", new Vector3(0, 0, -5));
            yield return null;
            var renderers = c.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(1, renderers.Length, "体（書いた線）だけ");
            Assert.AreEqual(MojiMeshBuilder.GroundLift, c.Shape.Bounds.min.y, 0.01f);
            foreach (var t in c.GetComponentsInChildren<Transform>())
                StringAssert.DoesNotContain("Eye", t.name);
            c.OnTapped();
            Assert.AreEqual(Act.Action, c.Current);
            yield return null;
            Assert.IsFalse(_app.Audio.VoiceBusy, "タップしても しゃべらない");
            Assert.Greater(_app.Director.Fx.ActiveEmotes, 0, "きらきら（しるし）が出る");
        }

        [UnityTest]
        public IEnumerator EveryActionRunsWithoutBreaking()
        {
            var a = SpawnAt("あ", new Vector3(-1.5f, 0, -4f));
            var b = SpawnAt("の", new Vector3(1.5f, 0, -4f));
            yield return null;
            Time.timeScale = 8f;
            var failures = new List<string>();
            foreach (var def in MojiActions.All)
            {
                a.Release(99f);
                b.Release(99f);
                a.Teleport(new Vector3(-1.5f, 0, -4f));
                b.Teleport(new Vector3(1.5f, 0, -4f));
                bool ok = def.Social ? a.StartAction(def, b, true, def.MinDur) && b.StartAction(def, a, false, def.MinDur) : a.StartAction(def);
                if (!ok)
                {
                    failures.Add(def.Id + ": はじめられない");
                    continue;
                }
                float end = Time.time + def.MaxDur + 30f;
                while (a.Current == Act.Action && a.Run != null && a.Run.Def == def && Time.time < end)
                {
                    yield return null;
                    foreach (var c in new[] { a, b })
                    {
                        var p = c.transform.position;
                        if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) failures.Add(def.Id + ": NaN");
                        if (new Vector2(p.x, p.z).magnitude > _app.Field.PlayRadius + 1f) failures.Add(def.Id + ": さくの外 " + p);
                        if (p.y < -0.1f || p.y > 4f) failures.Add(def.Id + ": 高さ " + p.y);
                    }
                }
                if (a.Current == Act.Action && a.Run != null && a.Run.Def == def) failures.Add(def.Id + ": おわらない " + a.DebugState);
            }
            Assert.IsEmpty(failures.Distinct().ToList(), string.Join(" / ", failures.Distinct().Take(20)));
            Assert.Greater(a.Record.moves.Count, 100, "おぼえた わざ が記録される");
        }

        [UnityTest]
        public IEnumerator TitleScreenShowsLettersAndStartsTheRanch()
        {
            _app.ShowTitle();
            yield return null;
            Assert.IsTrue(_app.TitleShowing);
            var stage = GameObject.Find("TitleStage");
            Assert.IsNotNull(stage, "立体の もじもじ");
            Assert.AreEqual(4, stage.transform.childCount);
            Assert.AreEqual(DisplayStyle.None, _app.UI.HudLayer.resolvedStyle.display);
            Assert.IsFalse(_app.Cam.InputEnabled, "タイトルの あいだは カメラを うごかさない");
            yield return new WaitForSeconds(0.5f);
            _app.StartFromTitle();
            yield return null;
            Assert.IsFalse(_app.TitleShowing);
            Assert.IsTrue(_app.Cam.InputEnabled);
            Assert.AreEqual(DisplayStyle.Flex, _app.UI.HudLayer.resolvedStyle.display);
            yield return null;
            Assert.IsNull(GameObject.Find("TitleStage"));
        }

        [UnityTest]
        public IEnumerator AlbumThumbnailsAre3DRendersOfTheStrokes()
        {
            var r = MakeRecord("あ");
            var tex = _app.Thumbs.Render(r);
            Assert.AreEqual(Thumbnails.Size, tex.width);
            var px = tex.GetPixels32();
            int opaque = px.Count(p => p.a > 128);
            Assert.Greater(opaque, px.Length / 20, "文字が 写っている");
            Assert.Less(px[0].a, 10, "背景は とうめい");
            // ずかんでは あとから 入る
            Texture2D got = null;
            Assert.IsNull(_app.Thumbs.Get(MakeRecord("い"), t => got = t));
            yield return null;
            yield return null;
            Assert.IsNotNull(got);
            _app.UI.Album.Open();
            yield return null;
            yield return null;
            yield return null;
            var pics = _app.UI.Album.Screen.Query<VisualElement>("album-thumb").ToList();
            Assert.GreaterOrEqual(pics.Count, 2);
            Assert.IsTrue(pics.All(p => p.resolvedStyle.backgroundImage.texture != null), "ずかんの タイルに 立体の サムネイル");
            _app.UI.CloseScreen();
        }

        [UnityTest]
        public IEnumerator DeletingACharacterRemovesItsFiles()
        {
            var r = MakeRecord("め");
            _app.Director.SyncWithRecords(_app.Records, 40);
            _app.Store.SaveVoice(r.id, new float[1600], 16000);
            yield return null;
            _app.DeleteRecord(r, true);
            Assert.IsNull(_app.Director.Find(r.id));
            Assert.IsFalse(File.Exists(Path.Combine(_root, "chars", r.id + ".json")));
            Assert.IsFalse(_app.Store.HasVoice(r.id));
            Assert.AreEqual(0, _app.Records.Count);
        }
    }
}
