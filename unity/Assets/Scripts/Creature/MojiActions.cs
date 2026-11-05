using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    public enum ActionKind { Jump, Spin, Body, Move, Feeling, Exercise, Place, Social, Special }

    /// <summary>きもちの しるし（ことばの かわりに、頭の上に うかぶ 立体）</summary>
    public enum EmoteKind { Star, Heart, Note, Drop, Zz }

    /// <summary>わざ の きまり</summary>
    public sealed class ActionDef
    {
        public string Id;
        public string Name;
        public ActionKind Kind;
        public float MinDur = 3f, MaxDur = 5f;
        /// <summary>せいかく での やりたさ（1 が ふつう）</summary>
        public Func<Traits, float> Weight = t => 1f;
        /// <summary>はじめる前の じゅんび（行き先・相手）。できないときは false</summary>
        public Func<MojiCreature, ActionRun, bool> Setup;
        /// <summary>まいフレーム（行き先についてから）</summary>
        public Action<MojiCreature, ActionRun, float> Tick;
        /// <summary>おわったとき（おなか・ねむけ などを へらす）</summary>
        public Action<MojiCreature> After;
        /// <summary>Setup が きめた Goal まで、まず あるいていく</summary>
        public bool WalkFirst;
        public float WalkSpeed = 1f;
        public float Arrive = 0.35f;
        /// <summary>ふたりで する わざ（CreatureDirector が 相手を さがす）</summary>
        public bool Social;
        /// <summary>じぶんでは えらばない（タップ・できごと から だけ）</summary>
        public bool Manual;
    }

    /// <summary>いま している わざ の ようす</summary>
    public sealed class ActionRun
    {
        public ActionDef Def;
        public float T;
        public float Duration;
        public int Stage;
        public bool Walking;
        public bool Done;
        public Vector3 Goal;
        public Vector3 Anchor;
        public PoiData Poi;
        public MojiCreature Partner;
        public bool Leader;
        public float A, B, C;
        public float Next;
    }

    /// <summary>
    /// もじっこ の わざ（110 しゅるい）。ジャンプ・まわる・からだ・あるきかた・きもち・たいそう・ばしょ・ふたりで。
    /// どれも、顔や手足を つかわず、文字の体の はね・つぶれ・かたむき・回転・いどう だけで あらわす。
    /// </summary>
    public static class MojiActions
    {
        static List<ActionDef> _all;
        static Dictionary<string, ActionDef> _byId;

        public static IReadOnlyList<ActionDef> All
        {
            get
            {
                if (_all == null) Build();
                return _all;
            }
        }

        public static ActionDef Get(string id)
        {
            if (_all == null) Build();
            return _byId.TryGetValue(id, out var d) ? d : null;
        }

        public static int Count => All.Count;

        // ---- ちいさな道具 ----
        const float Tau = Mathf.PI * 2f;
        static float Sin(float t, float hz) => Mathf.Sin(t * hz * Tau);
        static float Bounce(float t, float hz) => Mathf.Abs(Mathf.Sin(t * hz * Mathf.PI));
        static float Ease(float x) => x * x * (3f - 2f * x);
        static float K(ActionRun r) => Mathf.Clamp01(r.T / Mathf.Max(0.01f, r.Duration));
        /// <summary>はじめと おわりで 0、まん中で 1（ポーズに すっと入って、すっと もどる）</summary>
        static float Env(ActionRun r, float fade = 0.4f) => Mathf.Clamp01(Mathf.Min(r.T, r.Duration - r.T) / fade);

        /// <summary>ジャンプの 1 回（period 秒ごと。air の割合だけ空中、のこりは着地でつぶれる）</summary>
        static float HopCycle(MojiCreature c, float t, float period, float height, float air = 0.62f)
        {
            float ph = Mathf.Repeat(t, period) / period;
            if (ph < air)
            {
                float k = ph / air;
                c.P.HopY = Mathf.Sin(k * Mathf.PI) * height;
                c.P.Sy = 1f + 0.14f * Mathf.Sin(k * Mathf.PI);
                c.P.Sx = 1f - 0.07f * Mathf.Sin(k * Mathf.PI);
                return k;
            }
            float g = (ph - air) / (1f - air);
            c.P.Sy = 1f - 0.2f * Mathf.Sin(g * Mathf.PI);
            c.P.Sx = 1f + 0.13f * Mathf.Sin(g * Mathf.PI);
            return -1f;
        }

        static void Every(MojiCreature c, ActionRun r, float interval, Action act)
        {
            if (r.T >= r.Next)
            {
                r.Next = r.T + interval;
                act();
            }
        }

        static Vector3 Ring(Vector3 center, float radius, float angle) => center + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius;

        // ---- じゅんび ----
        static bool Here(MojiCreature c, ActionRun r)
        {
            r.Anchor = c.Position;
            r.A = c.Yaw;
            return true;
        }

        static Func<MojiCreature, ActionRun, bool> AtPoi(string type, bool inside = false)
        {
            return (c, r) =>
            {
                if (c.Field == null) return false;
                var poi = c.Field.NearestPoi(type, c.Position, c.Rnd);
                if (poi == null) return false;
                r.Poi = poi;
                r.Anchor = poi.V;
                float ang = (float)c.Rnd.NextDouble() * Tau;
                r.Goal = inside
                    ? c.Field.Resolve(poi.V + new Vector3(Mathf.Sin(ang), 0, Mathf.Cos(ang)) * poi.r * (float)c.Rnd.NextDouble(), c.Radius)
                    : c.Field.PoiSpot(poi, ang, c.Radius);
                return true;
            };
        }

        /// <summary>いちばん近い（すこし くじびき）物のそばへ。kits は名前の はじめ</summary>
        static Func<MojiCreature, ActionRun, bool> NearKit(float gap, params string[] kits)
        {
            return (c, r) =>
            {
                if (c.Field == null) return false;
                Obstacle? best = null;
                float bd = float.MaxValue;
                var me = new Vector2(c.Position.x, c.Position.z);
                foreach (var o in c.Field.Obstacles)
                {
                    bool ok = false;
                    foreach (var k in kits) if (o.Kit != null && o.Kit.StartsWith(k)) ok = true;
                    if (!ok || o.Center.magnitude > c.Field.PlayRadius) continue;
                    float d = (o.Center - me).magnitude * (0.6f + (float)c.Rnd.NextDouble() * 0.8f);
                    if (d < bd) { bd = d; best = o; }
                }
                if (best == null) return false;
                var b = best.Value;
                r.Anchor = new Vector3(b.Center.x, 0, b.Center.y);
                r.A = b.Radius;
                var dir = (me - b.Center).sqrMagnitude > 1e-4f ? (me - b.Center).normalized : Vector2.up;
                var p = b.Center + dir * (b.Radius + gap + c.Radius * 0.5f);
                r.Goal = c.Field.Resolve(new Vector3(p.x, 0, p.y), c.Radius);
                return true;
            };
        }

        static bool Somewhere(MojiCreature c, ActionRun r, float near)
        {
            r.Goal = c.Field.RandomPoint(c.Rnd, 1f, near > 0 ? c.Position : (Vector3?)null, near);
            return true;
        }

        /// <summary>ふたりで：まん中で むかいあう場所（リーダーは手前、相手は むこう）</summary>
        static bool Meet(MojiCreature c, ActionRun r, float gap)
        {
            if (r.Partner == null) return false;
            var a = c.Position;
            var b = r.Partner.Position;
            var mid = (a + b) * 0.5f;
            var dir = a - b;
            dir.y = 0;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.right;
            r.Anchor = mid;
            r.Goal = c.Field.Resolve(mid + dir * (gap * 0.5f), c.Radius);
            return true;
        }

        static bool PartnerGone(ActionRun r) => r.Partner == null || r.Partner.Run == null || r.Partner.Run.Def != r.Def;

        // ------------------------------------------------------------------
        static void Add(string id, string name, ActionKind kind, float min, float max, Action<MojiCreature, ActionRun, float> tick,
                        Func<Traits, float> weight = null, Func<MojiCreature, ActionRun, bool> setup = null, bool walk = false,
                        Action<MojiCreature> after = null, bool social = false, float walkSpeed = 1f, bool manual = false, float arrive = 0.35f)
        {
            var d = new ActionDef
            {
                Id = id, Name = name, Kind = kind, MinDur = min, MaxDur = max, Tick = tick,
                Weight = weight ?? (t => 1f), Setup = setup ?? Here, WalkFirst = walk, After = after,
                Social = social, WalkSpeed = walkSpeed, Manual = manual, Arrive = arrive,
            };
            _all.Add(d);
            _byId[id] = d;
        }

        static void Build()
        {
            _all = new List<ActionDef>();
            _byId = new Dictionary<string, ActionDef>();
            BuildJumps();
            BuildSpins();
            BuildBody();
            BuildMoves();
            BuildFeelings();
            BuildExercise();
            BuildPlaces();
            BuildSocial();
            BuildSpecial();
        }

        // ==================================================================
        // ジャンプ
        // ==================================================================
        static void BuildJumps()
        {
            Func<Traits, float> lively = t => 0.4f + t.Energy * 1.2f;
            Add("hop3", "ぴょんぴょん", ActionKind.Jump, 1.8f, 2.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (HopCycle(c, r.T, 0.6f, 0.3f) >= 0 && r.Stage == 0) { r.Stage = 1; c.Sfx("se_hop", 0.3f); }
                if (Mathf.Repeat(r.T, 0.6f) > 0.45f) r.Stage = 0;
            }, lively);
            Add("bigjump", "おおジャンプ", ActionKind.Jump, 2.2f, 2.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.T < 0.8f) { c.P.Sy = 1f - 0.35f * Ease(r.T / 0.8f); c.P.Sx = 1f + 0.25f * Ease(r.T / 0.8f); }
                else if (r.T < 1.8f)
                {
                    float k = (r.T - 0.8f) / 1.0f;
                    c.P.HopY = Mathf.Sin(k * Mathf.PI) * 1.4f;
                    c.P.Sy = 1.2f - 0.2f * k;
                    if (r.Stage == 0) { r.Stage = 1; c.Sfx("se_boing", 0.5f); }
                }
                else { float k = (r.T - 1.8f) / 0.4f; c.P.Sy = 1f - 0.25f * Mathf.Sin(k * Mathf.PI); c.P.Sx = 1f + 0.2f * Mathf.Sin(k * Mathf.PI); }
            }, lively);
            Add("jumpspin", "ジャンプで くるり", ActionKind.Jump, 1.2f, 1.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = r.T / 1.2f;
                c.P.HopY = Mathf.Sin(k * Mathf.PI) * 0.8f;
                c.P.Spin = Ease(k) * 360f;
            }, lively);
            Add("jumptwist", "ツイストジャンプ", ActionKind.Jump, 2.4f, 2.4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = HopCycle(c, r.T, 0.6f, 0.4f);
                c.P.Spin = k >= 0 ? Mathf.Sin(k * Mathf.PI) * (Mathf.Repeat(r.T, 1.2f) < 0.6f ? 80f : -80f) : 0f;
            }, lively);
            Add("trampoline", "トランポリン", ActionKind.Jump, 3.2f, 3.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                int n = Mathf.FloorToInt(r.T / 0.8f);
                HopCycle(c, r.T, 0.8f, 0.25f + n * 0.3f, 0.7f);
            }, lively);
            Add("ballbounce", "ボールみたいに", ActionKind.Jump, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float period = Mathf.Lerp(0.9f, 0.3f, K(r));
                r.A += dt / period;
                float ph = Mathf.Repeat(r.A, 1f);
                c.P.HopY = Mathf.Sin(ph * Mathf.PI) * Mathf.Lerp(1.2f, 0.05f, K(r));
                c.P.Sy = ph < 0.1f || ph > 0.9f ? 0.8f : 1.05f;
                c.P.Sx = ph < 0.1f || ph > 0.9f ? 1.18f : 0.97f;
            }, lively);
            Add("spring", "バネ", ActionKind.Jump, 2.4f, 2.4f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.T < 1.2f) { float k = r.T / 1.2f; c.P.Sy = 1f - 0.45f * k + Sin(r.T, 9f) * 0.03f * k; c.P.Sx = 1f + 0.3f * k; }
                else
                {
                    float k = Mathf.Clamp01((r.T - 1.2f) / 1.0f);
                    c.P.HopY = Mathf.Sin(k * Mathf.PI) * 1.7f;
                    c.P.Sy = 1.35f - 0.35f * k;
                    c.P.Sx = 0.8f + 0.2f * k;
                    if (r.Stage == 0) { r.Stage = 1; c.Sfx("se_boing", 0.6f, 1.2f); }
                }
            }, lively);
            Add("frogjump", "かえるとび", ActionKind.Jump, 3f, 4f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 4f); }
                float k = HopCycle(c, r.T, 0.7f, 0.45f, 0.55f);
                if (k >= 0) c.MoveTo(r.Goal, dt, 2f, 0.3f, MoveStyle.Waddle); else c.Stand(dt);
                c.P.TiltX = k >= 0 ? -15f + 30f * k : 10f;
            }, lively);
            Add("hopturn", "まわりとび", ActionKind.Jump, 2.8f, 2.8f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = HopCycle(c, r.T, 0.7f, 0.35f);
                int n = Mathf.FloorToInt(r.T / 0.7f);
                c.P.Spin = n * 90f + (k >= 0 ? Ease(k) * 90f : 90f);
            }, lively);
            Add("starjump", "スタージャンプ", ActionKind.Jump, 2.4f, 2.4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = HopCycle(c, r.T, 0.8f, 0.55f);
                if (k >= 0) { c.P.Sx = 1f + 0.35f * Mathf.Sin(k * Mathf.PI); c.P.Sy = 1f - 0.1f * Mathf.Sin(k * Mathf.PI); }
                Every(c, r, 0.8f, () => c.Emote(EmoteKind.Star));
            }, lively);
            Add("tinyhops", "ちょこちょこ", ActionKind.Jump, 2.5f, 3.5f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 2.5f); }
                HopCycle(c, r.T, 0.22f, 0.07f, 0.5f);
                c.MoveTo(r.Goal, dt, 0.6f, 0.2f, MoveStyle.Waddle);
            }, t => 0.5f + (1f - t.Energy));
            Add("pogo", "ホッピング", ActionKind.Jump, 4f, 5f, (c, r, dt) =>
            {
                float ang = r.T * 1.5f;
                c.MoveTo(Ring(r.Anchor, 1.3f, ang), dt, 1.1f, 0.05f, MoveStyle.Pogo);
            }, lively);
        }

        // ==================================================================
        // まわる
        // ==================================================================
        static void BuildSpins()
        {
            Func<Traits, float> playful = t => 0.5f + t.Energy * 0.8f + t.Rhythm * 0.3f;
            Add("spin1", "くるりん", ActionKind.Spin, 1f, 1f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.Spin = Ease(r.T) * 360f;
                c.P.HopY = Mathf.Sin(r.T * Mathf.PI) * 0.08f;
            }, playful);
            Add("spinfast", "くるくるスピン", ActionKind.Spin, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                r.A += dt * Mathf.Lerp(1100f, 100f, K(r));
                c.P.Spin = r.A;
                c.P.Sy = 1f + 0.08f * (1f - K(r));
            }, playful);
            Add("top", "こま", ActionKind.Spin, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = K(r);
                r.A += dt * Mathf.Lerp(900f, 120f, k);
                c.P.Spin = r.A;
                float wob = Mathf.Lerp(3f, 25f, k * k);
                c.P.TiltX = Mathf.Sin(r.T * 7f) * wob;
                c.P.TiltZ = Mathf.Cos(r.T * 7f) * wob;
                if (k > 0.9f) c.P.TiltZ = Mathf.Lerp(c.P.TiltZ, 70f, (k - 0.9f) * 10f);
            }, playful);
            Add("forwardroll", "まえまわり", ActionKind.Spin, 1.3f, 1.3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = r.T / 1.3f;
                c.P.HopY = Mathf.Sin(k * Mathf.PI) * 0.45f;
                c.P.Flip = Ease(k) * 360f;
            }, playful);
            Add("backflip", "バクてん", ActionKind.Spin, 1.4f, 1.4f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.T < 0.3f) { c.P.Sy = 0.75f; c.P.Sx = 1.15f; return; }
                float k = (r.T - 0.3f) / 1.1f;
                c.P.HopY = Mathf.Sin(k * Mathf.PI) * 1.1f;
                c.P.Flip = -Ease(Mathf.Clamp01(k)) * 360f;
                if (r.Stage == 0) { r.Stage = 1; c.Sfx("se_boing", 0.5f, 1.3f); }
            }, t => 0.2f + t.Energy * 1.2f);
            Add("cartwheel", "そくてん", ActionKind.Spin, 2.6f, 2.6f, (c, r, dt) =>
            {
                float k = r.T / 2.6f;
                var right = Quaternion.Euler(0, r.A, 0) * Vector3.right;
                c.Slide(right * 1.6f, dt);
                c.P.Roll = -k * 720f;
                c.P.Lift = Mathf.Abs(Mathf.Sin(k * 2f * Mathf.PI)) * c.Shape.Bounds.extents.x * 0.4f + 0.05f;
            }, playful);
            Add("handstand", "さかだち", ActionKind.Spin, 3.2f, 3.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                float up = Mathf.Clamp01(r.T / 0.6f) * Mathf.Clamp01((3.2f - r.T) / 0.6f);
                c.P.Roll = 180f * Ease(up);
                c.P.Lift = up * c.Shape.Center.y * 0.4f;
                c.P.TiltZ = Mathf.Sin(r.T * 5f) * 6f * up;
            }, t => 0.3f + t.Energy);
            Add("helicopter", "ヘリコプター", ActionKind.Spin, 3.6f, 3.6f, (c, r, dt) =>
            {
                c.Stand(dt);
                r.A += dt * 900f;
                c.P.Spin = r.A;
                c.P.Lift = Mathf.Sin(K(r) * Mathf.PI) * 1.5f;
                c.P.Sy = 0.9f;
                c.P.Sx = 1.12f;
            }, playful);
            Add("tornado", "たつまき", ActionKind.Spin, 4f, 4f, (c, r, dt) =>
            {
                r.A += dt * 720f;
                c.P.Spin = r.A;
                float ang = r.T * 3f;
                c.MoveTo(Ring(r.Anchor, 0.4f + r.T * 0.35f, ang), dt, 1.6f, 0.05f, MoveStyle.Waddle, false);
            }, playful);
            Add("pirouette", "バレエ", ActionKind.Spin, 3.5f, 3.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r);
                c.P.Sy = 1f + 0.25f * e;
                c.P.Sx = 1f - 0.12f * e;
                c.P.Spin = Ease(K(r)) * 720f;
                c.P.HopY = 0.05f * e;
                Every(c, r, 1.2f, () => c.Emote(EmoteKind.Note));
            }, t => 0.3f + t.Rhythm);
            Add("wheel", "くるまに なる", ActionKind.Spin, 3f, 3f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 5f); }
                c.MoveTo(r.Goal, dt, 1.4f, 0.2f, MoveStyle.Roll);
            }, playful);
            Add("rollover", "ねがえり", ActionKind.Spin, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.Flip = -80f * Env(r, 0.5f);
                c.P.Roll = Mathf.Sin(K(r) * Tau) * 60f;
                c.P.Lift = 0.05f;
                Every(c, r, 1.4f, () => c.Emote(EmoteKind.Zz));
            }, t => 0.3f + t.Sleepy);
        }

        // ==================================================================
        // からだ
        // ==================================================================
        static void BuildBody()
        {
            Func<Traits, float> calm = t => 0.4f + (1f - t.Energy);
            Add("sway", "ゆらゆら", ActionKind.Body, 3f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.TiltZ = Sin(r.T, 0.7f) * 14f * Env(r);
            }, calm);
            Add("shiver", "ぶるぶる", ActionKind.Body, 1.5f, 1.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.Shift = new Vector3(Sin(r.T, 18f) * 0.03f, 0, 0);
                c.P.TiltZ = Sin(r.T, 15f) * 4f;
            });
            Add("jelly", "ぷるぷる", ActionKind.Body, 2f, 2f, (c, r, dt) =>
            {
                c.Stand(dt);
                float d = Mathf.Exp(-r.T * 2f);
                c.P.Sy = 1f + Sin(r.T, 5f) * 0.25f * d;
                c.P.Sx = 1f - Sin(r.T, 5f) * 0.18f * d;
                c.P.Sz = c.P.Sx;
            });
            Add("stretch", "のびー", ActionKind.Body, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.8f);
                c.P.Sy = 1f + 0.4f * e;
                c.P.Sx = 1f - 0.15f * e;
            }, calm);
            Add("squash", "ぺちゃんこ", ActionKind.Body, 2.2f, 2.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.4f);
                c.P.Sy = 1f - 0.55f * e;
                c.P.Sx = 1f + 0.4f * e;
                c.P.Sz = 1f + 0.4f * e;
            });
            Add("bow", "おじぎ", ActionKind.Body, 2.2f, 2.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt);
                c.P.TiltX = 45f * Env(r, 0.6f);
            }, calm);
            Add("lookaround", "きょろきょろ", ActionKind.Body, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float turn = Mathf.Repeat(r.T, 1.5f) < 0.75f ? 50f : -50f;
                c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, r.A + turn, dt * 220f);
                c.P.TiltZ = turn * 0.08f;
            }, t => 0.5f + t.Curiosity);
            Add("lookback", "ふりかえる", ActionKind.Body, 2f, 2f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, r.A + (r.T < 1.3f ? 180f : 0f), dt * 300f);
                c.P.TiltX = -10f * Env(r);
            });
            Add("tiptoe", "せのび", ActionKind.Body, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.5f);
                c.P.Lift = 0.15f * e + Sin(r.T, 3f) * 0.02f * e;
                c.P.Sy = 1f + 0.12f * e;
                c.P.TiltX = Sin(r.T, 1.5f) * 5f * e;
            }, t => 0.4f + t.Curiosity);
            Add("crouch", "しゃがむ", ActionKind.Body, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.4f);
                c.P.Sy = 1f - 0.4f * e;
                c.P.Sx = 1f + 0.1f * e;
                c.P.TiltX = 12f * e;
            }, calm);
            Add("metronome", "メトロノーム", ActionKind.Body, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float ph = Mathf.Repeat(r.T, 1f);
                c.P.TiltZ = (ph < 0.5f ? 1 : -1) * 22f * Env(r);
            }, t => 0.3f + t.Rhythm);
            Add("wiper", "ワイパー", ActionKind.Body, 2f, 2f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.TiltZ = Sin(r.T, 2.5f) * 35f * Env(r, 0.3f);
            });
            Add("seesaw", "シーソー", ActionKind.Body, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.TiltX = Sin(r.T, 0.8f) * 25f * Env(r);
            }, calm);
            Add("swing", "ブランコ", ActionKind.Body, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float s = Sin(r.T, 0.6f);
                float e = Env(r, 0.8f);
                c.P.TiltX = s * 35f * e;
                c.P.Shift = new Vector3(0, (1f - Mathf.Cos(s * 0.6f)) * 0.8f * e, s * 0.35f * e);
            }, t => 0.4f + t.Rhythm * 0.6f);
        }

        // ==================================================================
        // あるきかた
        // ==================================================================
        static void BuildMoves()
        {
            Func<Traits, float> walker = t => 0.6f + t.Curiosity * 0.6f;
            Add("stroll", "おさんぽ", ActionKind.Move, 30f, 30f, (c, r, dt) =>
            {
                if (c.MoveTo(r.Goal, dt, 0.8f)) r.Done = true;
            }, t => 1.5f, (c, r) => Somewhere(c, r, 5f));
            Add("explore", "たんけん", ActionKind.Move, 30f, 30f, (c, r, dt) =>
            {
                if (c.MoveTo(r.Goal, dt, 1.1f)) r.Done = true;
            }, t => 0.4f + t.Curiosity * 1.4f, (c, r) => Somewhere(c, r, 0f));
            Add("circlerun", "ぐるぐる はしり", ActionKind.Move, 4f, 4f, (c, r, dt) =>
            {
                c.MoveTo(Ring(r.Anchor, 1.6f, r.T * 2f), dt, 1.6f, 0.05f);
            }, walker);
            Add("figure8", "8のじ はしり", ActionKind.Move, 6f, 6f, (c, r, dt) =>
            {
                float a = r.T * 1.6f;
                var off = new Vector3(Mathf.Sin(a) * 2f, 0, Mathf.Sin(a * 2f) * 1f);
                c.MoveTo(c.Field.Resolve(r.Anchor + off, c.Radius), dt, 1.5f, 0.05f);
            }, walker);
            Add("zigzag", "ジグザグ ダッシュ", ActionKind.Move, 3f, 3f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 6f); }
                if (c.MoveTo(r.Goal, dt, 1.6f, 0.3f, MoveStyle.Zigzag)) r.Done = true;
            }, t => 0.3f + t.Energy);
            Add("dashstop", "ダッシュ＆ストップ", ActionKind.Move, 3f, 3f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 5f); }
                if (r.Stage == 1)
                {
                    if (c.MoveTo(r.Goal, dt, 2.2f, 0.3f, MoveStyle.Waddle)) { r.Stage = 2; r.B = r.T; }
                    c.P.TiltX = 15f;
                    return;
                }
                float k = r.T - r.B;
                c.Stand(dt);
                c.P.TiltX = -25f * Mathf.Exp(-k * 4f) * Mathf.Cos(k * 12f);
                c.P.Sy = 1f - 0.2f * Mathf.Exp(-k * 5f);
            }, t => 0.3f + t.Energy);
            Add("skip", "スキップ", ActionKind.Move, 4f, 4f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 5f); }
                float ph = Mathf.Repeat(r.T, 0.5f) / 0.5f;
                c.P.HopY = Mathf.Sin(ph * Mathf.PI) * (Mathf.Repeat(r.T, 1f) < 0.5f ? 0.25f : 0.1f);
                c.P.TiltZ = Mathf.Repeat(r.T, 1f) < 0.5f ? 8f : -8f;
                if (c.MoveTo(r.Goal, dt, 1.2f, 0.3f, MoveStyle.Waddle)) r.Done = true;
                Every(c, r, 1.5f, () => c.Emote(EmoteKind.Note));
            }, t => 0.4f + t.Energy * 0.6f + t.Rhythm * 0.4f);
            Add("backwalk", "うしろ あるき", ActionKind.Move, 3f, 3f, (c, r, dt) =>
            {
                var back = Quaternion.Euler(0, r.A + 180f, 0) * Vector3.forward;
                c.Slide(back * 0.7f, dt);
                c.P.TiltZ = Sin(r.T, 1.6f) * 8f;
                c.P.TiltX = -6f;
            });
            Add("sidewalk", "かにあるき", ActionKind.Move, 3f, 3f, (c, r, dt) =>
            {
                var side = Quaternion.Euler(0, r.A + (r.T < 1.5f ? 90f : -90f), 0) * Vector3.forward;
                c.Slide(side * 0.9f, dt);
                c.P.HopY = Bounce(r.T, 3f) * 0.06f;
                c.P.Sx = 1f + Bounce(r.T, 3f) * 0.08f;
            });
            Add("sneak", "しのびあし", ActionKind.Move, 4f, 4f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 4f); }
                c.MoveTo(r.Goal, dt, 0.35f, 0.3f, MoveStyle.Waddle);
                c.P.Sy *= 0.8f;
                c.P.TiltX = 15f;
            }, t => 0.3f + (1f - t.Social));
            Add("tiptoewalk", "つまさき あるき", ActionKind.Move, 3.5f, 3.5f, (c, r, dt) =>
            {
                if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 4f); }
                c.MoveTo(r.Goal, dt, 0.6f, 0.3f, MoveStyle.Hop);
                c.P.Lift = 0.08f;
                c.P.HopY *= 0.4f;
            });
            Add("marathon", "マラソン", ActionKind.Move, 10f, 12f, (c, r, dt) =>
            {
                c.MoveTo(Ring(r.Anchor, 6.5f, r.A + r.T * 0.35f), dt, 1.3f, 0.05f, MoveStyle.Waddle);
                c.P.TiltX = 10f;
            }, t => 0.2f + t.Energy, (c, r) =>
            {
                r.Anchor = c.Field.StageCenter;
                var d = c.Position - r.Anchor;
                r.A = Mathf.Atan2(d.x, d.z);
                r.Goal = Ring(r.Anchor, 6.5f, r.A);
                return true;
            }, walk: true);
            Add("spiralwalk", "うずまき あるき", ActionKind.Move, 5f, 5f, (c, r, dt) =>
            {
                c.MoveTo(c.Field.Resolve(Ring(r.Anchor, 0.3f + r.T * 0.5f, r.T * 2.2f), c.Radius), dt, 1.2f, 0.05f);
            }, walker);
            Add("square", "しかく あるき", ActionKind.Move, 8f, 8f, (c, r, dt) =>
            {
                int side = Mathf.FloorToInt(r.T / 2f) % 4;
                var corners = new[] { new Vector3(1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, -1), new Vector3(-1, 0, 1) };
                c.MoveTo(c.Field.Resolve(r.Anchor + corners[side] * 1.5f, c.Radius), dt, 1f, 0.1f);
            }, walker);
            Add("signature", "とくいわざ", ActionKind.Move, 4.5f, 4.5f, Signature, t => 1.6f);
        }

        /// <summary>とくいわざ（うごきかた ごとに）</summary>
        static void Signature(MojiCreature c, ActionRun r, float dt)
        {
            float t = r.T;
            if (r.Stage == 0)
            {
                r.Stage = 1;
                c.Sfx("se_boing", 0.4f);
                c.Emote(EmoteKind.Star);
            }
            switch (c.Traits.Style)
            {
                case MoveStyle.Roll:
                    c.MoveTo(Ring(r.Anchor, 1.2f, t * 1.6f), dt, 1f, 0.05f);
                    break;
                case MoveStyle.Spin:
                    c.Stand(dt);
                    r.A += dt * 900f * Mathf.Clamp01(1.2f - t / 4.5f);
                    c.P.Spin = r.A;
                    break;
                case MoveStyle.Pogo:
                {
                    c.Stand(dt);
                    float ph = Mathf.Repeat(t * 1.2f, 1f);
                    c.P.HopY = Mathf.Sin(ph * Mathf.PI) * 1.2f;
                    c.P.Sy = 1f + Mathf.Sin(ph * Mathf.PI) * 0.25f;
                    break;
                }
                case MoveStyle.Slither:
                    c.Stand(dt);
                    c.P.TiltZ = Mathf.Sin(t * 7f) * 22f;
                    c.P.Sx = 1f + Mathf.Sin(t * 7f) * 0.15f;
                    break;
                case MoveStyle.Float:
                    c.Stand(dt);
                    c.P.Lift = Mathf.Sin(Mathf.Clamp01(t / 4.5f) * Mathf.PI) * 1.8f + 0.2f;
                    c.P.Spin = Mathf.Sin(t * 2f) * 30f;
                    break;
                case MoveStyle.Tumble:
                {
                    c.Stand(dt);
                    float ph = Mathf.Repeat(t * 0.9f, 1f);
                    c.P.HopY = Mathf.Sin(ph * Mathf.PI) * 0.5f;
                    c.P.Flip = -ph * 360f;
                    break;
                }
                case MoveStyle.Inch:
                    c.Stand(dt);
                    c.P.Sx = 1f + Mathf.Sin(t * 5f) * 0.35f;
                    c.P.Sy = 1f - Mathf.Sin(t * 5f) * 0.25f;
                    break;
                case MoveStyle.Zigzag:
                    c.MoveTo(c.Position + Quaternion.Euler(0, c.Yaw + (Mathf.Repeat(t, 0.8f) < 0.4f ? 60 : -60), 0) * Vector3.forward * 2f, dt, 1.4f, 0.05f);
                    break;
                case MoveStyle.Waddle:
                    c.Stand(dt);
                    c.P.TiltZ = Mathf.Sin(t * 9f) * 18f;
                    break;
                default:
                {
                    c.Stand(dt);
                    float ph = Mathf.Repeat(t * 2.2f, 1f);
                    c.P.HopY = Mathf.Sin(ph * Mathf.PI) * 0.4f;
                    break;
                }
            }
        }

        // ==================================================================
        // きもち（しるし が うかぶ）
        // ==================================================================
        static void BuildFeelings()
        {
            Add("happy", "うきうき", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                HopCycle(c, r.T, 0.5f, 0.15f);
                c.P.TiltZ = Sin(r.T, 1f) * 10f;
                Every(c, r, 1f, () => c.Emote(EmoteKind.Note));
            }, t => 0.6f + t.Energy * 0.5f);
            Add("joy", "よろこびの まい", ActionKind.Feeling, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                HopCycle(c, r.T, 0.55f, 0.4f);
                c.P.Spin = Mathf.Repeat(r.T, 1.1f) > 0.55f ? (Mathf.Repeat(r.T, 1.1f) - 0.55f) / 0.55f * 360f : 0f;
                Every(c, r, 0.8f, () => c.Emote(EmoteKind.Star));
            });
            Add("shy", "てれてれ", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r);
                c.P.Sy = 1f - 0.15f * e;
                c.P.TiltZ = Sin(r.T, 0.8f) * 10f * e;
                c.P.TiltX = 12f * e;
                c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, r.A + 60f, dt * 90f);
                Every(c, r, 1.5f, () => c.Emote(EmoteKind.Heart));
            }, t => 0.3f + (1f - t.Social));
            Add("surprise", "びっくり", ActionKind.Feeling, 1.6f, 1.6f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.Stage == 0) { r.Stage = 1; c.Emote(EmoteKind.Star); c.Sfx("se_boing", 0.4f, 1.5f); }
                float k = r.T / 1.6f;
                c.P.HopY = k < 0.4f ? Mathf.Sin(k / 0.4f * Mathf.PI) * 0.5f : 0f;
                c.P.TiltX = -25f * (1f - k);
                c.P.Sy = 1f + 0.2f * (1f - k);
            });
            Add("angry", "ぷんぷん", ActionKind.Feeling, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                HopCycle(c, r.T, 0.25f, 0.08f, 0.5f);
                c.P.TiltZ = Sin(r.T, 6f) * 6f;
                c.P.Sx = 1f + 0.08f;
                Every(c, r, 0.9f, () => c.Emote(EmoteKind.Drop));
            }, t => 0.3f + t.Energy * 0.4f);
            Add("sad", "しょんぼり", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.8f);
                c.P.TiltX = 30f * e;
                c.P.Sy = 1f - 0.15f * e;
                if (r.Stage == 0 && r.T > 1f) { r.Stage = 1; c.Emote(EmoteKind.Drop); }
            }, t => 0.3f);
            Add("sleepy", "うとうと", ActionKind.Feeling, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float nod = Mathf.Repeat(r.T, 1.6f) / 1.6f;
                c.P.TiltX = nod < 0.8f ? nod / 0.8f * 30f : (1f - nod) / 0.2f * 30f;
                c.P.TiltZ = Sin(r.T, 0.3f) * 6f;
                Every(c, r, 1.6f, () => c.Emote(EmoteKind.Zz));
            }, t => 0.3f + t.Sleepy, after: c => c.Tired *= 0.7f);
            Add("fidget", "そわそわ", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                Every(c, r, 0.45f, () => { r.B = (float)c.Rnd.NextDouble() * 120f - 60f; });
                c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, r.A + r.B, dt * 300f);
                c.P.HopY = Bounce(r.T, 2.2f) * 0.05f;
            });
            Add("sneeze", "くしゃみ", ActionKind.Feeling, 2.2f, 2.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.T < 1.2f) { c.P.TiltX = -20f * Ease(r.T / 1.2f); c.P.Sy = 1f + 0.12f * Ease(r.T / 1.2f); return; }
                if (r.Stage == 0) { r.Stage = 1; c.Emote(EmoteKind.Drop); }
                float k = r.T - 1.2f;
                c.P.TiltX = 35f * Mathf.Exp(-k * 4f);
                c.Slide(Quaternion.Euler(0, c.Yaw + 180f, 0) * Vector3.forward * 1.2f * Mathf.Exp(-k * 5f), dt);
            });
            Add("hiccup", "しゃっくり", ActionKind.Feeling, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float ph = Mathf.Repeat(r.T, 1.1f);
                if (ph < 0.18f) { c.P.HopY = Mathf.Sin(ph / 0.18f * Mathf.PI) * 0.2f; c.P.Sy = 1.12f; }
            });
            Add("ticklish", "くすぐったい", ActionKind.Feeling, 2.5f, 2.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.TiltZ = Sin(r.T, 7f) * 12f;
                c.P.Sx = 1f + Sin(r.T, 9f) * 0.08f;
                c.P.HopY = Bounce(r.T, 4f) * 0.05f;
                Every(c, r, 1.2f, () => c.Emote(EmoteKind.Note));
            });
            Add("proud", "えっへん", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt);
                float e = Env(r, 0.5f);
                c.P.Sx = 1f + 0.15f * e;
                c.P.Sy = 1f + 0.18f * e;
                c.P.TiltX = -15f * e;
                if (r.Stage == 0 && r.T > 0.5f) { r.Stage = 1; c.Emote(EmoteKind.Star); }
            }, t => 0.3f + t.Energy * 0.5f);
            Add("peekaboo", "いないいない ばあ", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt);
                if (r.T < 2f) { c.P.Sy = 0.35f; c.P.Sx = 1.2f; c.P.Sz = 1.2f; return; }
                float k = (r.T - 2f) / 1f;
                if (r.Stage == 0) { r.Stage = 1; c.Emote(EmoteKind.Star); c.Sfx("se_pop", 0.4f); }
                c.P.HopY = Mathf.Sin(k * Mathf.PI) * 0.5f;
                c.P.Sy = 1.25f - 0.25f * k;
            }, t => 0.3f + t.Social);
            Add("dizzy", "めが まわる", ActionKind.Feeling, 3.5f, 3.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                if (r.T < 1.2f) { r.A += dt * 1000f; c.P.Spin = r.A; return; }
                float k = r.T - 1.2f;
                c.P.TiltX = Mathf.Sin(k * 4f) * 18f * Mathf.Exp(-k * 0.5f);
                c.P.TiltZ = Mathf.Cos(k * 4f) * 18f * Mathf.Exp(-k * 0.5f);
                Every(c, r, 1f, () => c.Emote(EmoteKind.Star));
            });
            Add("love", "らぶらぶ", ActionKind.Feeling, 3f, 3f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt);
                c.P.TiltZ = Sin(r.T, 0.8f) * 12f;
                c.P.Sy = 1f + Sin(r.T, 1.6f) * 0.05f;
                Every(c, r, 0.7f, () => c.Emote(EmoteKind.Heart));
            }, t => 0.3f + t.Social);
            Add("yawn", "あくび", ActionKind.Feeling, 2.8f, 2.8f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 1f);
                c.P.Sy = 1f + 0.3f * e;
                c.P.TiltX = -15f * e;
                if (r.Stage == 0 && r.T > 1.2f) { r.Stage = 1; c.Emote(EmoteKind.Zz); }
            }, t => 0.3f + t.Sleepy);
        }

        // ==================================================================
        // たいそう
        // ==================================================================
        static void BuildExercise()
        {
            Func<Traits, float> sporty = t => 0.3f + t.Energy * 0.7f;
            Add("exstretch", "たいそう のび", ActionKind.Exercise, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float s = Sin(r.T, 0.5f);
                c.P.Sy = 1f + 0.25f * Mathf.Max(0, s) - 0.2f * Mathf.Max(0, -s);
                c.P.Sx = 1f - 0.1f * s;
            }, sporty);
            Add("exside", "たいそう よこまげ", ActionKind.Exercise, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.TiltZ = Sin(r.T, 0.5f) * 35f;
            }, sporty);
            Add("jumpingjack", "たいそう ジャンプ", ActionKind.Exercise, 3.2f, 3.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                float k = HopCycle(c, r.T, 0.8f, 0.3f);
                bool open = Mathf.Repeat(r.T, 1.6f) < 0.8f;
                c.P.Sx = open ? 1.3f : 0.85f;
            }, sporty);
            Add("squat", "スクワット", ActionKind.Exercise, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                float s = (Sin(r.T, 0.6f) + 1f) * 0.5f;
                c.P.Sy = 1f - 0.35f * s;
                c.P.Sx = 1f + 0.15f * s;
                c.P.TiltX = 10f * s;
            }, sporty);
            Add("twist", "たいそう ひねり", ActionKind.Exercise, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.P.Spin = Sin(r.T, 0.6f) * 70f;
            }, sporty);
            Add("situp", "ねころび たいそう", ActionKind.Exercise, 5f, 5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.6f);
                c.P.Flip = -70f * e + Mathf.Max(0, Sin(r.T, 0.7f)) * 40f * e;
                c.P.Lift = 0.05f * e;
            }, sporty);
            Add("warmup", "じゅんび うんどう", ActionKind.Exercise, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                HopCycle(c, r.T, 0.5f, 0.1f);
                c.P.TiltX = Sin(r.T, 0.5f) * 12f;
                c.P.TiltZ = Mathf.Cos(r.T * 0.5f * Tau) * 12f;
            }, sporty);
            Add("breathe", "しんこきゅう", ActionKind.Exercise, 5f, 5f, (c, r, dt) =>
            {
                c.Stand(dt);
                float s = (Sin(r.T, 0.25f) + 1f) * 0.5f;
                c.P.Sx = 1f + 0.12f * s;
                c.P.Sz = 1f + 0.12f * s;
                c.P.Sy = 1f + 0.08f * s;
            }, t => 0.5f + (1f - t.Energy) * 0.5f);
        }

        // ==================================================================
        // ばしょ（牧場の物を つかう）
        // ==================================================================
        static void BuildPlaces()
        {
            Add("eat", "えさを たべる", ActionKind.Place, 5f, 7f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = 18f + Sin(r.T, 1.4f) * 14f;
                if (r.Stage == 0 && r.T > 0.6f) { r.Stage = 1; c.Sfx("se_munch", 0.5f); }
                Every(c, r, 2f, () => c.Emote(EmoteKind.Heart));
            }, t => 0.3f + t.Hungry, AtPoi("eat"), true, c => c.Hunger = 0f);
            Add("drink", "みずを のむ", ActionKind.Place, 3.5f, 4.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = 30f + Sin(r.T, 1f) * 6f;
            }, t => 0.4f, AtPoi("drink"), true, c => c.Hunger = Mathf.Max(0f, c.Hunger - 0.2f));
            Add("splash", "みずあそび", ActionKind.Place, 4f, 5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                HopCycle(c, r.T, 0.45f, 0.2f);
                Every(c, r, 0.45f, () => c.Emote(EmoteKind.Drop));
            }, t => 0.2f + t.Energy * 0.6f, AtPoi("drink"), true, c => c.Bored = 0f);
            Add("smell", "はなの におい", ActionKind.Place, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = 16f + Sin(r.T, 0.6f) * 6f;
                if (r.Stage == 0 && r.T > 1f) { r.Stage = 1; c.Emote(EmoteKind.Heart); }
            }, t => 0.4f + t.Curiosity * 0.5f, AtPoi("flowers"), true);
            Add("hayplay", "ほしくさ あそび", ActionKind.Place, 6f, 6f, (c, r, dt) =>
            {
                float ang = r.T * 1.4f;
                c.MoveTo(c.Field.Resolve(Ring(r.Anchor, r.Poi != null ? r.Poi.r : 1.5f, ang), c.Radius), dt, 1.2f, 0.1f, MoveStyle.Hop);
                Every(c, r, 1.5f, () => c.Emote(EmoteKind.Note));
            }, t => 0.3f + t.Energy * 0.8f, AtPoi("play"), true, c => c.Bored = 0f);
            Add("haytop", "ほしくさの うえ", ActionKind.Place, 5f, 5f, OnTop(0.72f), t => 0.3f + t.Curiosity * 0.6f, NearKit(0.0f, "Hay_"), true, arrive: 0.25f);
            Add("rocktop", "いわの うえで ポーズ", ActionKind.Place, 4.5f, 4.5f, OnTop(0.5f), t => 0.3f + t.Energy * 0.5f, NearKit(0.0f, "Rock_"), true, arrive: 0.25f);
            Add("nap", "おひるね", ActionKind.Place, 10f, 16f, (c, r, dt) =>
            {
                c.Stand(dt);
                float lying = r.T < r.Duration - 0.7f ? 1f : 0f;
                c.P.Flip = -78f * Mathf.Clamp01(r.T / 0.6f) * lying;
                c.P.Lift = 0.05f * lying;
                c.P.Sy = 1f + Sin(r.T, 0.25f) * 0.03f;
                Every(c, r, 3f, () => { if (lying > 0) c.Emote(EmoteKind.Zz); });
            }, t => 0.2f + t.Sleepy, AtPoi("nap", true), true, c => c.Tired = 0f);
            Add("cloudwatch", "くもを ながめる", ActionKind.Place, 6f, 8f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.6f);
                c.P.Flip = -80f * e;
                c.P.Lift = 0.05f * e;
                c.P.Spin = Sin(r.T, 0.1f) * 20f * e;
            }, t => 0.2f + t.Sleepy * 0.5f + t.Curiosity * 0.3f, (c, r) => Somewhere(c, r, 4f), true, c => c.Tired *= 0.5f);
            Add("sunbath", "ひなたぼっこ", ActionKind.Place, 6f, 8f, (c, r, dt) =>
            {
                c.Stand(dt);
                float e = Env(r, 0.8f);
                c.P.Roll = 80f * e;
                c.P.Lift = 0.05f * e;
                c.P.Sy = 1f + Sin(r.T, 0.25f) * 0.04f;
            }, t => 0.2f + t.Sleepy * 0.6f, (c, r) => Somewhere(c, r, 4f), true, c => c.Tired *= 0.6f);
            Add("windmill", "ふうしゃを みる", ActionKind.Place, 4f, 5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = -20f;
                c.P.Spin = Sin(r.T, 0.4f) * 15f;
            }, t => 0.3f + t.Curiosity * 0.5f, NearKit(1.5f, "Windmill"), true);
            Add("stagepose", "ステージで ポーズ", ActionKind.Place, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt);
                int pose = Mathf.FloorToInt(r.T / 1f) % 4;
                c.P.TiltZ = pose == 0 ? 20f : pose == 2 ? -20f : 0f;
                c.P.TiltX = pose == 1 ? -15f : 0f;
                c.P.Sy = pose == 3 ? 1.2f : 1f;
                if (Mathf.Repeat(r.T, 1f) < dt * 1.5f) c.Emote(EmoteKind.Star);
            }, t => 0.2f + t.Rhythm * 0.6f, AtPoi("dance", true), true);
            Add("stagespin", "ステージで くるくる", ActionKind.Place, 3.5f, 3.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                r.A += dt * 540f;
                c.P.Spin = r.A;
                c.P.HopY = Bounce(r.T, 2f) * 0.12f;
                Every(c, r, 1f, () => c.Emote(EmoteKind.Note));
            }, t => 0.2f + t.Rhythm * 0.6f, AtPoi("dance", true), true);
            Add("barnpeek", "こやを のぞく", ActionKind.Place, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = 25f * Env(r);
                c.P.Lift = 0.08f * Env(r);
                if (r.Stage == 0 && r.T > 2f) { r.Stage = 1; c.Emote(EmoteKind.Star); }
            }, t => 0.2f + t.Curiosity * 0.6f, (c, r) =>
            {
                var barn = c.Field.NearestPoi("nap", new Vector3(0, 0, 10f));
                if (barn == null) return false;
                r.Anchor = barn.V + new Vector3(0, 0, 4f);
                r.Goal = c.Field.Resolve(barn.V + new Vector3(((float)c.Rnd.NextDouble() - 0.5f) * 2f, 0, 0.5f), c.Radius);
                return true;
            }, true);
            Add("tractor", "トラクター ごっこ", ActionKind.Place, 5f, 5f, (c, r, dt) =>
            {
                c.MoveTo(c.Field.Resolve(Ring(r.Anchor, r.A + 1.2f, r.T * 1.2f), c.Radius), dt, 1.2f, 0.05f, MoveStyle.Waddle);
                c.P.Shift = new Vector3(Sin(r.T, 14f) * 0.015f, Sin(r.T, 11f) * 0.015f, 0);
                c.P.TiltX = -8f;
            }, t => 0.2f + t.Energy * 0.6f, NearKit(1.2f, "Tractor"), true);
            Add("fence", "さくぞいに あるく", ActionKind.Place, 8f, 10f, (c, r, dt) =>
            {
                float R = c.Field.PlayRadius - 0.9f;
                c.MoveTo(Ring(Vector3.zero, R, r.A + r.T * 0.12f), dt, 0.9f, 0.05f);
            }, t => 0.3f + t.Curiosity * 0.5f, (c, r) =>
            {
                r.A = Mathf.Atan2(c.Position.x, c.Position.z);
                r.Goal = Ring(Vector3.zero, c.Field.PlayRadius - 0.9f, r.A);
                return true;
            }, true);
            Add("gate", "もんで まつ", ActionKind.Place, 4f, 5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.Lift = Mathf.Max(0, Sin(r.T, 0.7f)) * 0.1f;
                c.P.Sy = 1f + Mathf.Max(0, Sin(r.T, 0.7f)) * 0.1f;
            }, t => 0.2f + t.Social * 0.5f, (c, r) =>
            {
                float g = c.Field.Layout.gateAngle * Mathf.Deg2Rad;
                r.Anchor = Ring(Vector3.zero, c.Field.Layout.fenceRadius + 5f, g);
                r.Goal = c.Field.Resolve(Ring(Vector3.zero, c.Field.PlayRadius - 0.8f, g + ((float)c.Rnd.NextDouble() - 0.5f) * 0.15f), c.Radius);
                return true;
            }, true);
            Add("sign", "かんばんを みる", ActionKind.Place, 3.5f, 3.5f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = -15f;
                c.P.TiltZ = Sin(r.T, 0.5f) * 8f;
            }, t => 0.2f + t.Curiosity * 0.4f, NearKit(0.9f, "Sign"), true);
            Add("treecircle", "きの まわりを まわる", ActionKind.Place, 6f, 6f, (c, r, dt) =>
            {
                c.MoveTo(c.Field.Resolve(Ring(r.Anchor, r.A + 0.9f, r.B + r.T * 1.1f), c.Radius), dt, 1.1f, 0.05f);
            }, t => 0.3f + t.Energy * 0.4f, (c, r) =>
            {
                if (!NearKit(0.9f, "Tree")(c, r)) return false;
                var d = r.Goal - r.Anchor;
                r.B = Mathf.Atan2(d.x, d.z);
                return true;
            }, true);
            Add("hide", "かくれる", ActionKind.Place, 6f, 6f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt, 120f);
                float peek = Mathf.Repeat(r.T, 2f) < 1f ? 1f : 0f;
                c.P.Shift = new Vector3(peek * 0.25f, 0, 0);
                c.P.TiltZ = -peek * 18f;
                c.P.Sy = 0.9f;
            }, t => t.Social < 0.4f ? 1f : 0.15f, (c, r) =>
            {
                if (!NearKit(0.6f, "Tree", "Bush", "Hay")(c, r)) return false;
                var cam = c.Director != null ? c.Director.CameraPosition : Vector3.back * 20f;
                var away = r.Anchor - new Vector3(cam.x, 0, cam.z);
                away.y = 0;
                r.Goal = c.Field.Resolve(r.Anchor + away.normalized * (r.A + 0.6f + c.Radius * 0.5f), c.Radius);
                return true;
            }, true);
            Add("pondlook", "いけを のぞく", ActionKind.Place, 4f, 4f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.Face(r.Anchor, dt);
                c.P.TiltX = 35f * Env(r);
                c.P.Shift = new Vector3(0, 0, 0.1f * Env(r));
                if (r.Stage == 0 && r.T > 2f) { r.Stage = 1; c.Emote(EmoteKind.Drop); }
            }, t => 0.2f + t.Curiosity * 0.5f, AtPoi("drink"), true);
        }

        /// <summary>物の上に のぼって ポーズ</summary>
        static Action<MojiCreature, ActionRun, float> OnTop(float height)
        {
            return (c, r, dt) =>
            {
                if (r.Stage == 0)
                {
                    // ぴょんと とびのる
                    float k = Mathf.Clamp01(r.T / 0.6f);
                    var p = Vector3.Lerp(c.Position, new Vector3(r.Anchor.x, 0, r.Anchor.z), 1f - Mathf.Exp(-dt * 8f));
                    c.transform.position = p;
                    c.P.Lift = height * Ease(k) + Mathf.Sin(k * Mathf.PI) * 0.4f;
                    if (k >= 1f) { r.Stage = 1; c.Sfx("se_hop", 0.4f); }
                    return;
                }
                c.transform.position = Vector3.Lerp(c.Position, new Vector3(r.Anchor.x, 0, r.Anchor.z), 1f - Mathf.Exp(-dt * 8f));
                float down = Mathf.Clamp01((r.Duration - r.T) / 0.5f);
                c.P.Lift = height * down;
                c.FaceCamera(dt);
                c.P.Sy = 1f + 0.15f * Env(r);
                c.P.TiltX = -12f * Env(r);
                if (r.Stage == 1 && r.T > 1.2f) { r.Stage = 2; c.Emote(EmoteKind.Star); }
            };
        }

        // ==================================================================
        // ふたりで
        // ==================================================================
        static void BuildSocial()
        {
            Func<Traits, float> friendly = t => 0.3f + t.Social;
            Func<MojiCreature, ActionRun, bool> meet12 = (c, r) => Meet(c, r, 1.3f);
            Add("greet", "あいさつ", ActionKind.Social, 3f, 3f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Stand(dt);
                c.Face(r.Partner.Position, dt, 400f);
                float t = r.Leader ? r.T : r.T - 0.5f;
                if (t > 0) c.P.TiltX = Mathf.Sin(Mathf.Clamp01(t / 1.4f) * Mathf.PI) * 40f;
                if (r.Leader && r.Stage == 0 && r.T > 0.6f) { r.Stage = 1; c.Emote(EmoteKind.Heart); }
            }, friendly, meet12, true, c => c.Social = 0f, social: true);
            Add("highfive", "ハイタッチ", ActionKind.Social, 2f, 2f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Stand(dt);
                c.Face(r.Partner.Position, dt, 400f);
                if (r.T > 0.4f && r.T < 1.2f)
                {
                    float k = (r.T - 0.4f) / 0.8f;
                    c.P.HopY = Mathf.Sin(k * Mathf.PI) * 0.6f;
                    c.P.TiltX = Mathf.Sin(k * Mathf.PI) * 20f;
                    c.P.Shift = new Vector3(0, 0, Mathf.Sin(k * Mathf.PI) * 0.25f);
                    if (r.Leader && r.Stage == 0 && k > 0.5f) { r.Stage = 1; c.Director?.Fx?.Emote(EmoteKind.Star, (c.HeadPoint + r.Partner.HeadPoint) * 0.5f + Vector3.up * 0.3f); c.Sfx("se_pop", 0.5f); }
                }
            }, t => 0.2f + t.Social * 0.6f + t.Energy * 0.4f, meet12, true, c => c.Social = 0f, social: true);
            Add("pairdance", "ふたりで ダンス", ActionKind.Social, 6f, 6f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                float ang = (r.Leader ? 0f : Mathf.PI) + r.T * 1.6f;
                var p = c.Field.Resolve(Ring(r.Anchor, 0.8f, ang), c.Radius);
                c.transform.position = Vector3.Lerp(c.Position, new Vector3(p.x, c.Position.y, p.z), 1f - Mathf.Exp(-dt * 6f));
                c.Face(r.Anchor, dt, 500f);
                HopCycle(c, r.T, 0.5f, 0.15f);
                c.P.TiltZ = Sin(r.T, 1f) * 12f;
                if (r.Leader) Every(c, r, 1f, () => c.Emote(EmoteKind.Note));
            }, t => 0.2f + t.Rhythm * 0.6f + t.Social * 0.3f, meet12, true, c => c.Social = 0f, social: true);
            Add("walktogether", "ならんで おさんぽ", ActionKind.Social, 8f, 8f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                if (r.Leader)
                {
                    if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1.5f, c.Position, 7f); }
                    if (c.MoveTo(r.Goal, dt, 0.8f)) r.Stage = 0;
                    Every(c, r, 2.5f, () => c.Emote(EmoteKind.Heart));
                }
                else
                {
                    var leader = r.Partner;
                    var side = Quaternion.Euler(0, leader.Yaw, 0) * Vector3.right * 1.1f;
                    c.MoveTo(c.Field.Resolve(leader.Position + side, c.Radius), dt, 1.1f, 0.15f);
                }
            }, friendly, meet12, true, c => c.Social = 0f, social: true);
            Add("race", "かけっこ", ActionKind.Social, 6f, 6f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                if (r.Stage == 0) { r.Stage = 1; r.Goal = r.Leader ? c.Field.RandomPoint(new System.Random((int)(r.Anchor.x * 1000 + r.Anchor.z)), 1.5f, r.Anchor, 9f) : r.Partner.Run.Goal; }
                if (r.T < 0.8f) { c.Stand(dt); c.P.Sy = 0.85f; c.P.TiltX = 15f; return; }
                if (!r.Leader && r.Stage == 1) { r.Goal = r.Partner.Run.Goal; r.Stage = 2; }
                if (c.MoveTo(r.Goal, dt, 1.8f + (c.Traits.Energy - 0.5f) * 0.6f, 0.4f) && r.Stage < 3)
                {
                    r.Stage = 3;
                    c.Emote(EmoteKind.Star);
                }
                if (r.Stage == 3) HopCycle(c, r.T, 0.5f, 0.3f);
            }, t => 0.2f + t.Energy * 0.8f, meet12, true, c => { c.Social = 0f; c.Bored = 0f; }, social: true);
            Add("tag", "おにごっこ", ActionKind.Social, 6f, 7f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                var away = c.Position - r.Partner.Position;
                away.y = 0;
                if (r.Leader) c.MoveTo(r.Partner.Position, dt, 1.25f, 0.6f);
                else c.MoveTo(c.Field.Resolve(c.Position + away.normalized * 3f, c.Radius), dt, 1.15f, 0.2f);
                if (r.Leader && r.Stage == 0 && c.DistanceTo(r.Partner) < 0.9f) { r.Stage = 1; c.Emote(EmoteKind.Star); }
            }, t => 0.2f + t.Energy * 0.8f, (c, r) => { r.Goal = c.Position; return true; }, false, c => { c.Social = 0f; c.Bored = 0f; }, social: true);
            Add("hideseek", "かくれんぼ", ActionKind.Social, 9f, 9f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                if (r.Leader)
                {
                    // おに：はじめは 目を つむって（したを むいて）まつ
                    if (r.T < 3f) { c.Stand(dt); c.P.TiltX = 40f; return; }
                    if (r.Stage == 0) { r.Stage = 1; }
                    if (c.MoveTo(r.Partner.Position, dt, 1.1f, 1f) && r.Stage == 1) { r.Stage = 2; c.Emote(EmoteKind.Star); r.Partner.Emote(EmoteKind.Heart); }
                    return;
                }
                if (r.Stage == 0)
                {
                    r.Stage = 1;
                    var tmp = new ActionRun { Def = r.Def };
                    if (NearKit(0.6f, "Tree", "Bush", "Hay")(c, tmp)) r.Goal = tmp.Goal; else r.Goal = c.Field.RandomPoint(c.Rnd, 1f, c.Position, 6f);
                }
                if (c.MoveTo(r.Goal, dt, 1.3f, 0.3f)) { c.P.Sy = 0.7f; c.P.Sx = 1.1f; }
            }, t => 0.2f + t.Social * 0.5f + t.Curiosity * 0.3f, (c, r) => { r.Goal = c.Position; return true; }, false, c => { c.Social = 0f; c.Bored = 0f; }, social: true);
            Add("ride", "のっかる", ActionKind.Social, 5f, 5f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                if (!r.Leader)
                {
                    // 下になる方：ゆっくり歩く
                    if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1.5f, c.Position, 4f); }
                    if (r.T > 1f) c.MoveTo(r.Goal, dt, 0.5f, 0.3f, MoveStyle.Waddle); else c.Stand(dt);
                    c.P.Sy = 0.92f;
                    return;
                }
                // 上に のる方
                var under = r.Partner;
                float top = under.Height * 0.92f;
                float k = Mathf.Clamp01(r.T / 0.7f);
                float down = Mathf.Clamp01((r.Duration - r.T) / 0.6f);
                var target = new Vector3(under.Position.x, 0, under.Position.z);
                c.transform.position = Vector3.Lerp(c.Position, new Vector3(target.x, c.Position.y, target.z), 1f - Mathf.Exp(-dt * (k < 1 ? 6f : 14f)));
                c.Yaw = Mathf.MoveTowardsAngle(c.Yaw, under.Yaw, dt * 300f);
                c.P.Lift = top * Ease(k) * down + Mathf.Sin(k * Mathf.PI) * 0.4f;
                if (r.Stage == 0 && k >= 1f) { r.Stage = 1; c.Emote(EmoteKind.Star); c.Sfx("se_hop", 0.4f); }
                if (down < 1f) c.transform.position += Quaternion.Euler(0, c.Yaw + 90f, 0) * Vector3.forward * dt * 1.5f;
            }, t => 0.2f + t.Energy * 0.4f + t.Social * 0.4f, meet12, true, c => c.Social = 0f, social: true);
            Add("heightcmp", "せいくらべ", ActionKind.Social, 4f, 4f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Stand(dt);
                c.FaceCamera(dt);
                float e = Env(r, 0.8f);
                c.P.Sy = 1f + 0.25f * e;
                c.P.Lift = 0.1f * e;
                if (r.Leader && r.Stage == 0 && r.T > 2f)
                {
                    r.Stage = 1;
                    var taller = c.Height >= r.Partner.Height ? c : r.Partner;
                    taller.Emote(EmoteKind.Star);
                }
            }, friendly, (c, r) =>
            {
                if (!Meet(c, r, 1.0f)) return false;
                var cam = c.Director != null ? c.Director.CameraPosition : Vector3.back * 20f;
                var toCam = cam - r.Anchor;
                toCam.y = 0;
                var right = Vector3.Cross(Vector3.up, toCam.normalized);
                r.Goal = c.Field.Resolve(r.Anchor + right * (r.Leader ? 0.55f : -0.55f), c.Radius);
                return true;
            }, true, c => c.Social = 0f, social: true);
            Add("push", "おしくらまんじゅう", ActionKind.Social, 4f, 4f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Face(r.Partner.Position, dt, 400f);
                var toward = r.Partner.Position - c.Position;
                toward.y = 0;
                float s = Sin(r.T, 0.8f) * (r.Leader ? 1f : -1f);
                c.Slide(toward.normalized * s * 0.4f, dt);
                c.P.TiltX = 18f;
                c.P.Sx = 1.1f;
                if (r.Leader) Every(c, r, 1.3f, () => c.Emote(EmoteKind.Drop));
            }, t => 0.2f + t.Energy * 0.4f + t.Social * 0.4f, (c, r) => Meet(c, r, 0.9f), true, c => c.Social = 0f, social: true);
            Add("orbit", "ぐるぐる まわりっこ", ActionKind.Social, 5f, 5f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                float ang = (r.Leader ? 0f : Mathf.PI) + r.T * 2.4f;
                c.MoveTo(c.Field.Resolve(Ring(r.Anchor, 1.1f, ang), c.Radius), dt, 1.8f, 0.05f);
                if (r.Leader) Every(c, r, 1.2f, () => c.Emote(EmoteKind.Note));
            }, t => 0.2f + t.Energy * 0.5f + t.Social * 0.3f, meet12, true, c => c.Social = 0f, social: true);
            Add("mimic", "まねっこ", ActionKind.Social, 6f, 6f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Stand(dt);
                c.FaceCamera(dt);
                // 1 びょうずつ、おなじ ポーズを まねる（相手は すこし おくれて）
                float t = r.Leader ? r.T : r.T - 0.35f;
                int pose = Mathf.FloorToInt(Mathf.Max(0, t)) % 4;
                c.P.TiltZ = pose == 0 ? 25f : pose == 2 ? -25f : 0f;
                c.P.HopY = pose == 1 ? Bounce(t, 1f) * 0.3f : 0f;
                c.P.Sy = pose == 3 ? 0.7f : 1f;
            }, friendly, (c, r) =>
            {
                if (!Meet(c, r, 1.3f)) return false;
                var cam = c.Director != null ? c.Director.CameraPosition : Vector3.back * 20f;
                var toCam = cam - r.Anchor;
                toCam.y = 0;
                var right = Vector3.Cross(Vector3.up, toCam.normalized);
                r.Goal = c.Field.Resolve(r.Anchor + right * (r.Leader ? 0.7f : -0.7f), c.Radius);
                return true;
            }, true, c => c.Social = 0f, social: true);
            Add("follow", "ついていく", ActionKind.Social, 8f, 8f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                if (r.Leader)
                {
                    if (r.Stage == 0) { r.Stage = 1; r.Goal = c.Field.RandomPoint(c.Rnd, 1.5f, c.Position, 8f); }
                    if (c.MoveTo(r.Goal, dt, 0.9f)) r.Stage = 0;
                }
                else
                {
                    var behind = r.Partner.Position - Quaternion.Euler(0, r.Partner.Yaw, 0) * Vector3.forward * 1.3f;
                    c.MoveTo(c.Field.Resolve(behind, c.Radius), dt, 1.2f, 0.2f);
                    Every(c, r, 2.5f, () => c.Emote(EmoteKind.Heart));
                }
            }, friendly, (c, r) => { r.Goal = c.Position; return true; }, false, c => c.Social = 0f, social: true);
            Add("nuzzle", "すりすり", ActionKind.Social, 4f, 4f, (c, r, dt) =>
            {
                if (PartnerGone(r)) { r.Done = true; return; }
                c.Stand(dt);
                c.Face(r.Partner.Position, dt, 400f);
                c.P.TiltZ = Sin(r.T, 0.9f) * 14f * (r.Leader ? 1f : -1f);
                c.P.TiltX = 10f;
                if (r.Leader) Every(c, r, 1f, () => c.Emote(EmoteKind.Heart));
            }, t => 0.2f + t.Social * 0.8f, (c, r) => Meet(c, r, 0.85f), true, c => c.Social = 0f, social: true);
        }

        // ==================================================================
        // できごと（じぶんでは えらばない）
        // ==================================================================
        static void BuildSpecial()
        {
            Add("tapjump", "ぴょこん", ActionKind.Special, 1.2f, 1.2f, (c, r, dt) =>
            {
                c.Stand(dt);
                c.FaceCamera(dt, 500f);
                float k = r.T / 1.2f;
                c.P.HopY = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI) * 0.6f;
                c.P.Sy = k < 0.6f ? 1.15f : 1f - 0.15f * Mathf.Sin((k - 0.6f) / 0.4f * Mathf.PI);
            }, manual: true);
        }
    }
}
