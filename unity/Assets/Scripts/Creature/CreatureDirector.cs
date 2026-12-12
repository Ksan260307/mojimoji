using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 牧場の もじっこ たちの まとめ役。
    ///  - 記録から もじっこ を出す・しまう（牧場に出るのは、あたらしい順に Settings.maxOnField まで）
    ///  - あいさつの相手さがし・なかよしの記録
    ///  - ことばあそび（文字がならんで、ことばになる）
    ///  - がったい（木 + 木 = 林 など。新しい文字がうまれる。わかれると もどる）
    ///  - みんなでダンス・おやつ（りんご）・よびよせ
    ///  - 効果音・きらきら・きもちの しるし（もじっこ は しゃべらない）
    /// </summary>
    public sealed class CreatureDirector : MonoBehaviour
    {
        public MojiApp App;
        public Field Field;
        public OrbitCamera Cam;
        public MojiAssets Assets;
        public readonly List<MojiCreature> Creatures = new List<MojiCreature>();
        public readonly DanceParty Party = new DanceParty();
        public Effects Fx;

        public MojiCreature Selected { get; private set; }

        /// <summary>画面の上に出すおしらせ（もじっこ を見にいくボタンつき）</summary>
        public event Action<string, MojiCreature> Toast;
        public event Action<MojiCreature> SelectionChanged;

        System.Random _rnd = new System.Random();
        float _nextWordTime = 25f;
        float _nextMergeTime = 40f;
        float _nextPartyTime = 200f;
        float _saveTimer;
        readonly HashSet<MojiRecord> _dirty = new HashSet<MojiRecord>();
        readonly Dictionary<string, float> _recentWords = new Dictionary<string, float>();
        GameObject _ring;
        EventRun _event;

        public bool EventRunning => _event != null || Party.Active;

        public Vector3 CameraPosition => Cam != null ? Cam.transform.position : Vector3.up * 10f;

        public float CameraDistance(MojiCreature c) => Vector3.Distance(CameraPosition, c.transform.position);

        public void Init(MojiApp app, Field field, OrbitCamera cam, MojiAssets assets)
        {
            App = app;
            Field = field;
            Cam = cam;
            Assets = assets;
            Fx = new Effects(transform, assets, () => CameraPosition);
            Party.Director = this;
            // じかんは、はじめた時から数える（Time.time は シーンをまたいで のびる）
            _nextWordTime = Time.time + 25f;
            _nextMergeTime = Time.time + 40f;
            _nextPartyTime = Time.time + 200f;
            _ring = BuildRing();
        }

        // ------------------------------------------------------------------
        // 出す・しまう
        // ------------------------------------------------------------------
        public MojiCreature Find(string id) => Creatures.FirstOrDefault(c => c.Record.id == id);

        public MojiCreature Spawn(MojiRecord r, Vector3? at = null, bool intro = false)
        {
            var existing = Find(r.id);
            if (existing != null) return existing;
            var shape = MojiMeshBuilder.Build(r.ToDrawing(), "Moji_" + r.ch);
            var go = new GameObject("Moji_" + r.ch);
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<MojiCreature>();
            c.Init(r, shape, Assets, this, Field);
            var p = at ?? Field.RandomPoint(_rnd, 0.9f);
            c.Teleport(Field.Resolve(p, c.Radius));
            if (intro) c.DropIn(c.transform.position);
            Creatures.Add(c);
            return c;
        }

        public void Despawn(MojiCreature c)
        {
            if (c == null) return;
            if (Selected == c) Select(null);
            Creatures.Remove(c);
            Party.Remove(c);
            Destroy(c.gameObject);
        }

        /// <summary>記録にあわせて、牧場の もじっこ をそろえる</summary>
        public void SyncWithRecords(IReadOnlyList<MojiRecord> records, int maxOnField)
        {
            var want = records.Where(r => r.IsActive).OrderByDescending(r => r.createdAt).Take(maxOnField).ToList();
            var ids = new HashSet<string>(want.Select(r => r.id));
            foreach (var c in Creatures.ToList())
                if (!ids.Contains(c.Record.id)) Despawn(c);
            foreach (var r in want)
                if (Find(r.id) == null) Spawn(r);
        }

        public void Clear()
        {
            foreach (var c in Creatures.ToList()) Despawn(c);
            _event = null;
            Party.Stop(false);
        }

        /// <summary>書いたばかりの文字を、空から牧場へ</summary>
        public MojiCreature Welcome(MojiRecord r)
        {
            var at = Field.Spawn;
            if (Cam != null)
            {
                var t = Cam.Target;
                at = Field.Resolve(new Vector3(t.x, 0, t.z), 0.6f);
            }
            var existing = Find(r.id);
            if (existing != null) Despawn(existing);
            var c = Spawn(r, at, true);
            if (Cam != null)
            {
                Cam.Follow = null;
                Cam.Focus(at + Vector3.up * 0.6f, 9f);
            }
            // 牧場がいっぱいなら、いちばん古い もじっこ は こやで やすむ
            int max = App != null ? App.Settings.maxOnField : 100;
            while (Creatures.Count > max)
            {
                var oldest = Creatures.Where(x => x != c).OrderBy(x => x.Record.createdAt).FirstOrDefault();
                if (oldest == null) break;
                Despawn(oldest);
            }
            return c;
        }

        public void Landed(MojiCreature c)
        {
            Fx?.Burst(c.transform.position + Vector3.up * 0.5f, 18);
            App?.Audio.PlaySe("se_pop");
            App?.Audio.PlaySe("se_sparkle", 1f, 0.7f);
        }

        // ------------------------------------------------------------------
        // えらぶ
        // ------------------------------------------------------------------
        public void Select(MojiCreature c)
        {
            if (Selected == c) return;
            if (Selected != null) Selected.SetOutline(new Color(0.35f, 0.27f, 0.3f), 0.5f);
            Selected = c;
            if (c != null) c.SetOutline(new Color(1.6f, 1.3f, 0.4f), 1.4f);
            SelectionChanged?.Invoke(c);
        }

        public MojiCreature Pick(Ray ray)
        {
            MojiCreature best = null;
            float bd = float.MaxValue;
            foreach (var c in Creatures)
            {
                var col = c.GetComponent<Collider>();
                if (col == null) continue;
                // すこし大きめに当たりをとる（小さな指でも えらびやすく）
                var b = col.bounds;
                b.Expand(0.35f);
                if (b.IntersectRay(ray, out float d) && d < bd)
                {
                    bd = d;
                    best = c;
                }
            }
            return best;
        }

        GameObject BuildRing()
        {
            var go = new GameObject("SelectRing");
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "Ring" };
            int seg = 40;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * 0.62f + Vector3.up * 0.02f);
                v.Add(d * 0.8f + Vector3.up * 0.02f);
                c.Add(new Color(1f, 0.85f, 0.3f, 0.95f));
                c.Add(new Color(1f, 0.85f, 0.3f, 0.0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2;
                t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
            }
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Assets.unlit;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go;
        }

        // ------------------------------------------------------------------
        // まいフレーム
        // ------------------------------------------------------------------
        void Update()
        {
            float now = Time.time;
            if (_ring != null)
            {
                bool on = Selected != null;
                if (_ring.activeSelf != on) _ring.SetActive(on);
                if (on)
                {
                    var p = Selected.transform.position;
                    _ring.transform.position = new Vector3(p.x, Field.GroundHeight(p), p.z);
                    float s = 1f + Mathf.Sin(now * 5f) * 0.08f;
                    _ring.transform.localScale = new Vector3(s, 1, s) * Mathf.Clamp(Selected.Shape.Bounds.size.x * 0.9f + 0.4f, 0.9f, 1.6f);
                }
            }
            Fx?.Update(Time.deltaTime);
            Party.Update();
            if (_event != null)
            {
                if (!_event.Step(Time.deltaTime)) _event = null;
            }
            else if (!Party.Active && Creatures.Count >= 2)
            {
                if (now > _nextWordTime)
                {
                    _nextWordTime = now + 25f + (float)_rnd.NextDouble() * 25f;
                    TryWord();
                }
                else if (now > _nextMergeTime)
                {
                    _nextMergeTime = now + 45f + (float)_rnd.NextDouble() * 35f;
                    if (App == null || App.Settings.autoMerge) TryMerge(null);
                }
                else if (now > _nextPartyTime && Creatures.Count >= 4)
                {
                    _nextPartyTime = now + 180f + (float)_rnd.NextDouble() * 120f;
                    if (_rnd.NextDouble() < 0.5) StartParty();
                }
            }
            _saveTimer += Time.deltaTime;
            if (_saveTimer > 8f) FlushSaves();
        }

        public void FlushSaves()
        {
            _saveTimer = 0f;
            if (_dirty.Count == 0 || App == null) return;
            foreach (var r in _dirty) App.Store.Save(r);
            _dirty.Clear();
        }

        // ------------------------------------------------------------------
        // 音
        // ------------------------------------------------------------------
        public void MarkDirty(MojiRecord r)
        {
            if (r != null) _dirty.Add(r);
        }

        public void Sfx(MojiCreature c, string name, float volume, float pitch = 1f)
        {
            if (App == null || c == null) return;
            float d = CameraDistance(c);
            if (d > 18f) return;
            App.Audio.PlaySe(name, pitch, volume * Mathf.Clamp01(1.2f - d / 18f));
        }

        public void Notify(string text, MojiCreature focus = null) => Toast?.Invoke(text, focus);

        // 場所の ひかえ（1 フレームに 1 回。200 ぴき でも transform を なんども よまない）
        Vector3[] _pos = new Vector3[0];
        float[] _rad = new float[0];
        int _posFrame = -1, _posCount = -1;

        void CachePositions()
        {
            int n = Creatures.Count;
            if (_posFrame == Time.frameCount && _posCount == n) return;
            _posFrame = Time.frameCount;
            _posCount = n;
            if (_pos.Length < n)
            {
                _pos = new Vector3[Mathf.NextPowerOfTwo(n)];
                _rad = new float[_pos.Length];
            }
            for (int i = 0; i < n; i++)
            {
                var c = Creatures[i];
                _pos[i] = c != null ? c.transform.position : new Vector3(1e6f, 0, 1e6f);
                _rad[i] = c != null ? c.Radius : 0f;
            }
        }

        public Vector3 Separation(MojiCreature me)
        {
            CachePositions();
            var push = Vector3.zero;
            var p = me.transform.position;
            for (int i = 0; i < _posCount; i++)
            {
                if (Creatures[i] == me) continue;
                float dx = p.x - _pos[i].x, dz = p.z - _pos[i].z;
                float min = me.Radius + _rad[i] + 0.15f;
                float m2 = dx * dx + dz * dz;
                if (m2 >= min * min || m2 < 1e-8f) continue;
                float m = Mathf.Sqrt(m2);
                push += new Vector3(dx, 0, dz) * ((1f - m / min) * 1.5f / m);
            }
            return push;
        }

        // ------------------------------------------------------------------
        // ふたりの わざ・なかよし
        // ------------------------------------------------------------------
        /// <summary>a と いっしょに あそぶ 相手と、ふたりの わざ を えらんで はじめる（id で わざ を きめることもできる）</summary>
        public bool RequestSocial(MojiCreature a, string id = null)
        {
            if (Party.Active) return false;
            MojiCreature best = null;
            float bestScore = float.MinValue;
            foreach (var b in Creatures)
            {
                if (b == a || !b.Available) continue;
                float d = a.DistanceTo(b);
                if (d > 9f) continue;
                float score = -d + a.Record.FriendCount(b.Record.id) * 0.3f + (float)_rnd.NextDouble() * 3f;
                if (score > bestScore) { bestScore = score; best = b; }
            }
            if (best == null) return false;
            ActionDef def = id != null ? MojiActions.Get(id) : null;
            if (def == null)
            {
                var socials = MojiActions.All.Where(x => x.Social).ToList();
                float sum = 0f;
                var w = socials.Select(x => (x.Weight(a.Traits) + x.Weight(best.Traits)) * (a.Record.moves != null && a.Record.moves.Contains(x.Id) ? 1f : 1.6f)).ToList();
                foreach (var v in w) sum += v;
                float pick = (float)_rnd.NextDouble() * sum;
                for (int i = 0; i < socials.Count; i++)
                {
                    pick -= w[i];
                    if (pick <= 0f) { def = socials[i]; break; }
                }
                def = def ?? socials[0];
            }
            float dur = Mathf.Lerp(def.MinDur, def.MaxDur, (float)_rnd.NextDouble());
            if (!a.StartAction(def, best, true, dur)) return false;
            if (!best.StartAction(def, a, false, dur))
            {
                a.Release(0.5f);
                return false;
            }
            return true;
        }

        /// <summary>ふたりの わざ が おわった：なかよし を 記録</summary>
        public void CompleteSocial(MojiCreature a, MojiCreature b)
        {
            if (a == null || b == null) return;
            a.Record.AddFriend(b.Record.id);
            b.Record.AddFriend(a.Record.id);
            _dirty.Add(a.Record);
            _dirty.Add(b.Record);
        }

        // ------------------------------------------------------------------
        // よぶ・おやつ・ダンス
        // ------------------------------------------------------------------
        public void Call(MojiCreature c)
        {
            if (c == null || c.Busy) return;
            var p = Cam != null ? Cam.Target : Vector3.zero;
            var toCam = CameraPosition - p;
            toCam.y = 0;
            c.CallTo(p + toCam.normalized * 1.5f);
        }

        public void CallAll()
        {
            var p = Cam != null ? new Vector3(Cam.Target.x, 0, Cam.Target.z) : Vector3.zero;
            int i = 0;
            foreach (var c in Creatures)
            {
                if (c.Busy) continue;
                float a = i * 2.4f;
                float r = 1.2f + 0.45f * Mathf.Sqrt(i);
                c.CallTo(p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r);
                i++;
            }
            App?.Audio.PlaySe("se_greet");
        }

        public void DropSnack(Vector3 point)
        {
            point = Field.Resolve(new Vector3(point.x, 0, point.z), 0.3f);
            var prefab = Assets.Model("Apple");
            if (prefab == null) return;
            var apple = Instantiate(prefab, transform);
            apple.name = "Snack";
            apple.transform.position = point;
            foreach (var r in apple.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = Assets.toon;
            Fx.Spawn(apple.transform, 0.6f);
            Fx.RemoveLater(apple, 7.5f);
            App?.Audio.PlaySe("se_pop");
            var eaters = Creatures.Where(c => c.Available).OrderBy(c => Vector3.Distance(c.transform.position, point))
                .Where(c => Vector3.Distance(c.transform.position, point) < 14f).ToList();
            var hungry = eaters.Where(c => c.WantsSnack).Take(2).ToList();
            if (hungry.Count == 0) hungry = eaters.Take(1).ToList();
            foreach (var c in hungry)
            {
                c.GoSnack(point);
                c.Record.snacks++;
                _dirty.Add(c.Record);
            }
        }

        /// <summary>すすめていた ことば・がったい を やめる（あつまっていた もじっこ は、もとにもどる）</summary>
        void ReleaseEvent()
        {
            if (_event == null) return;
            _event.Cancel();
            _event = null;
        }

        public void StartParty()
        {
            if (Party.Active || Creatures.Count == 0) return;
            ReleaseEvent();
            Party.Start(Creatures.Where(c => c.Current != Act.Falling && c.Current != Act.Merging).ToList(), Field.StageCenter);
            App?.Audio.PlayBgm("bgm_dance");
            Notify("みんなで おどろう！");
        }

        public void PartyEnded()
        {
            App?.Audio.PlayBgm(App.FieldBgm);
        }

        // ------------------------------------------------------------------
        // ことばあそび
        // ------------------------------------------------------------------
        public bool TryWord(string forced = null)
        {
            if (_event != null && forced == null) return false;
            var avail = Creatures.Where(c => c.Available).ToList();
            var words = Words.Possible(avail.Select(c => c.Char));
            if (forced != null) words = words.Contains(forced) ? new List<string> { forced } : new List<string>();
            else words.RemoveAll(w => _recentWords.TryGetValue(w, out float t) && Time.time - t < 300f);
            if (words.Count == 0) return false;
            string word = words[_rnd.Next(words.Count)];
            var letters = Words.Letters(word);
            var used = new List<MojiCreature>();
            foreach (var l in letters)
            {
                var c = avail.Where(x => x.Char == l && !used.Contains(x)).OrderBy(x => (float)_rnd.NextDouble()).FirstOrDefault();
                if (c == null) return false;
                used.Add(c);
            }
            _recentWords[word] = Time.time;
            ReleaseEvent();
            _event = new WordRun(this, word, used);
            return true;
        }

        // ------------------------------------------------------------------
        // がったい・わかれる
        // ------------------------------------------------------------------
        /// <summary>がったいできる組み合わせ（must がいるもの）</summary>
        public List<(Combo combo, List<MojiCreature> parts)> MergeOptions(MojiCreature must = null)
        {
            var avail = Creatures.Where(c => c.Available || c == must).ToList();
            var list = new List<(Combo, List<MojiCreature>)>();
            foreach (var combo in Combos.Possible(avail.Select(c => c.Char)))
            {
                if (must != null && !combo.Parts.Contains(must.Char)) continue;
                var used = new List<MojiCreature>();
                bool ok = true;
                foreach (var part in combo.Parts)
                {
                    MojiCreature c = null;
                    if (must != null && part == must.Char && !used.Contains(must)) c = must;
                    else c = avail.Where(x => x.Char == part && !used.Contains(x) && x != must).OrderBy(x => must != null ? x.DistanceTo(must) : 0f).FirstOrDefault();
                    if (c == null) { ok = false; break; }
                    used.Add(c);
                }
                if (ok) list.Add((combo, used));
            }
            return list;
        }

        public bool TryMerge(MojiCreature must)
        {
            if (Party.Active || (_event != null && must == null)) return false;
            var opts = MergeOptions(must);
            if (opts.Count == 0) return false;
            var pick = must != null ? opts[0] : opts[_rnd.Next(Mathf.Min(opts.Count, 3))];
            ReleaseEvent();
            _event = new MergeRun(this, pick.combo, pick.parts);
            return true;
        }

        /// <summary>がったいの記録を作り、保存し、もとの もじっこ をしまう</summary>
        public MojiCreature CompleteMerge(Combo combo, List<MojiCreature> parts, Vector3 center)
        {
            var drawings = parts.Select(p => p.Record.ToDrawing()).ToList();
            var d = Combos.Compose(combo, drawings);
            var authors = parts.Select(p => p.Record.authorName).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
            var r = MojiRecord.Create(combo.Result, MojiCategory.Combined, combo.Reading, d, parts.Average(p => p.Record.score),
                parts[0].Record.authorId, string.Join(" と ", authors));
            r.parts = parts.Select(p => p.Record.id).ToList();
            foreach (var p in parts)
            {
                p.Record.mergedInto = r.id;
                App?.Store.Save(p.Record);
                Despawn(p);
            }
            App?.Store.Save(r);
            App?.OnRecordAdded(r, false);
            var c = Spawn(r, center);
            c.Celebrate(2.5f, CameraPosition);
            Fx.Burst(center + Vector3.up * 0.6f, 30);
            App?.Audio.PlaySe("se_merge");
            Notify($"「{string.Join("」と「", combo.Parts)}」が がったいして「{combo.Result}」になったよ！", c);
            return c;
        }

        /// <summary>がったいした もじっこ を、もとの文字に わける</summary>
        public void Split(MojiCreature c)
        {
            if (c == null || !c.Record.IsCombined || App == null) return;
            var center = c.transform.position;
            var parts = c.Record.parts.Select(id => App.Store.Load(id)).Where(r => r != null).ToList();
            var merged = c.Record;
            Despawn(c);
            App.DeleteRecord(merged, false);
            int i = 0;
            foreach (var p in parts)
            {
                p.mergedInto = null;
                App.Store.Save(p);
                App.ReplaceRecord(p);
                float a = i * Mathf.PI * 2f / parts.Count;
                var nc = Spawn(p, Field.Resolve(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.2f, 0.5f));
                nc.Celebrate(1.5f);
                i++;
            }
            Fx.Burst(center + Vector3.up * 0.6f, 20);
            App.Audio.PlaySe("se_pop");
            App.OnRecordsChanged();
        }

        // ------------------------------------------------------------------
        // ことば・がったい の すすめかた
        // ------------------------------------------------------------------
        abstract class EventRun
        {
            protected readonly CreatureDirector D;
            protected readonly List<MojiCreature> Members;
            protected float T;
            protected int Stage;

            protected EventRun(CreatureDirector d, List<MojiCreature> members)
            {
                D = d;
                Members = members;
            }

            /// <summary>すすめる。おわったら false</summary>
            public abstract bool Step(float dt);

            protected bool AllAlive() => Members.All(m => m != null && D.Creatures.Contains(m));

            public void Cancel()
            {
                if (Stage < 2) ReleaseAll();
            }

            protected void ReleaseAll()
            {
                foreach (var m in Members)
                    if (m != null && D.Creatures.Contains(m) && m.Current == Act.Gather) m.Release(1f + (float)D._rnd.NextDouble());
            }
        }

        sealed class WordRun : EventRun
        {
            readonly string _word;
            int _voiceIndex;
            float _nextVoice;

            public WordRun(CreatureDirector d, string word, List<MojiCreature> members) : base(d, members)
            {
                _word = word;
                var cam = d.Cam != null ? d.Cam.transform : null;
                var center = cam != null ? new Vector3(d.Cam.Target.x, 0, d.Cam.Target.z) : Vector3.zero;
                center = d.Field.Resolve(center, 1.2f);
                // 画面の左から右へ ならぶ（カメラの右 = 画面の右）
                var right = cam != null ? Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized : Vector3.right;
                var toCam = cam != null ? Vector3.ProjectOnPlane(cam.position - center, Vector3.up).normalized : Vector3.back;
                float gap = 1.25f;
                for (int i = 0; i < members.Count; i++)
                {
                    var spot = center + right * ((i - (members.Count - 1) * 0.5f) * gap);
                    spot = d.Field.Resolve(spot, 0.4f);
                    members[i].GatherAt(spot, spot + toCam * 10f);
                    members[i].GatherCheer(false);
                }
            }

            public override bool Step(float dt)
            {
                T += dt;
                if (!AllAlive()) return false;
                switch (Stage)
                {
                    case 0:
                        if (Members.All(m => m.Gathered) || T > 12f)
                        {
                            Stage = 1;
                            T = 0;
                            _nextVoice = 0.3f;
                            foreach (var m in Members) m.GatherCheer(true);
                        }
                        return true;
                    case 1:
                        // ひとりずつ、じゅんばんに ぴょんと はねる（左から右へ。しゃべらない）
                        if (T > _nextVoice && _voiceIndex < Members.Count)
                        {
                            var m = Members[_voiceIndex];
                            m.Pulse();
                            D.App?.Audio.PlaySe("se_hop", 1f + _voiceIndex * 0.12f, 0.6f);
                            _voiceIndex++;
                            _nextVoice = T + 0.6f;
                        }
                        if (_voiceIndex >= Members.Count && T > _nextVoice + 0.2f)
                        {
                            Stage = 2;
                            T = 0;
                            var mid = Members[Members.Count / 2];
                            foreach (var m in Members) m.Emote(EmoteKind.Star);
                            D.App?.Audio.PlaySe("se_success", 1f, 0.8f);
                            D.Fx.Burst(mid.transform.position + Vector3.up * 1.2f, 16);
                            D.Notify($"「{_word}」に なったよ！", mid);
                        }
                        return true;
                    default:
                        if (T > 3.5f)
                        {
                            foreach (var m in Members) m.Celebrate(1.2f);
                            return false;
                        }
                        return true;
                }
            }
        }

        sealed class MergeRun : EventRun
        {
            readonly Combo _combo;
            Vector3 _center;
            int _done;

            public MergeRun(CreatureDirector d, Combo combo, List<MojiCreature> members) : base(d, members)
            {
                _combo = combo;
                var c = Vector3.zero;
                foreach (var m in members) c += m.transform.position;
                _center = d.Field.Resolve(c / members.Count, 1.5f);
                for (int i = 0; i < members.Count; i++)
                {
                    float a = i * Mathf.PI * 2f / members.Count;
                    var spot = d.Field.Resolve(_center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 1.1f, 0.4f);
                    members[i].GatherAt(spot, _center);
                }
            }

            public override bool Step(float dt)
            {
                T += dt;
                if (!AllAlive() && Stage < 2) return false;
                switch (Stage)
                {
                    case 0:
                        if (Members.All(m => m.Gathered) || T > 12f)
                        {
                            Stage = 1;
                            T = 0;
                            foreach (var m in Members)
                            {
                                m.GatherCheer(true);
                                m.Emote(EmoteKind.Heart);
                            }
                            D.App?.Audio.PlaySe("se_sparkle");
                        }
                        return true;
                    case 1:
                        if (T > 1.4f)
                        {
                            Stage = 2;
                            foreach (var m in Members) m.MergeInto(_center, () => _done++);
                        }
                        return true;
                    case 2:
                        if (_done >= Members.Count || T > 6f)
                        {
                            Stage = 3;
                            D.CompleteMerge(_combo, Members, _center);
                            return false;
                        }
                        return true;
                }
                return false;
            }
        }
    }

    /// <summary>みんなでダンス（ステージのまわりを、輪になって まわりながら おどる）</summary>
    public sealed class DanceParty
    {
        public const float Bpm = 124f;
        public const float Beats = 64f;
        public CreatureDirector Director;
        public bool Active { get; private set; }
        readonly List<MojiCreature> _members = new List<MojiCreature>();
        Vector3 _center;
        float _start;

        public float Beat => (Time.time - _start) * Bpm / 60f;

        public void Start(List<MojiCreature> members, Vector3 center)
        {
            _members.Clear();
            _members.AddRange(members);
            _center = center;
            _start = Time.time + 2.5f;
            Active = true;
            foreach (var m in _members) m.JoinDance();
        }

        public void Remove(MojiCreature c) => _members.Remove(c);

        public void Stop(bool cheer)
        {
            if (!Active) return;
            Active = false;
            foreach (var m in _members)
            {
                if (m == null) continue;
                if (cheer) m.Celebrate(1.6f);
                else m.Release();
            }
            _members.Clear();
            Director?.PartyEnded();
        }

        public void Update()
        {
            if (Active && Beat >= Beats) Stop(true);
        }

        /// <summary>もじっこ ひとりぶんの、場所とポーズ</summary>
        public void Drive(MojiCreature c, float dt)
        {
            int i = _members.IndexOf(c);
            if (!Active || i < 0)
            {
                c.Release();
                return;
            }
            // 内がわから 8・12・16… 人ずつの輪
            int ring = 0, idx = i, cap = 8;
            while (idx >= cap)
            {
                idx -= cap;
                ring++;
                cap += 4;
            }
            int inRing = Mathf.Min(cap, _members.Count - (i - idx));
            var st = Director.Field.Layout != null ? Director.Field.Layout.stage : null;
            float radius = (st != null && st.r > 0 ? st.r : 3f) + 0.6f + ring * 1.4f;
            float beat = Mathf.Max(0f, Beat);
            float angle = idx * Mathf.PI * 2f / Mathf.Max(1, inRing) + beat * 0.05f * (ring % 2 == 0 ? 1 : -1);
            var spot = _center + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;
            spot = Director.Field.Resolve(spot, 0.4f);
            var cam = Director.CameraPosition;
            float lag = (1f - c.Traits.Rhythm) * 0.15f;
            c.DriveDance(spot, cam, Beat - lag, dt);
        }
    }
}
