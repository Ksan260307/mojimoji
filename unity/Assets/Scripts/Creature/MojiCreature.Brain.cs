using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>もじっこ の あたま：つぎの わざ を えらぶ ことと、牧場のできごと（ことば・がったい・ダンス・おやつ・うまれる）</summary>
    public sealed partial class MojiCreature
    {
        float R() => (float)Rnd.NextDouble();

        void BeginIdle(float dur)
        {
            _act = Act.Idle;
            _actTime = 0f;
            _actDur = dur;
            _stage = 0;
            Run = null;
        }

        void BeginAct(Act a, float dur)
        {
            _act = a;
            _actTime = 0f;
            _actDur = dur;
            _stage = 0;
            Run = null;
        }

        /// <summary>いま していること（プロフィールに出す）</summary>
        public string ActivityLabel
        {
            get
            {
                switch (_act)
                {
                    case Act.Action: return Run != null ? Run.Def.Name : "ひとやすみ";
                    case Act.Gather: return "みんなと あつまる";
                    case Act.Called: return "よばれて きた";
                    case Act.Celebrate: return "よろこんでいる";
                    case Act.Falling: return "うまれたて";
                    case Act.Snack: return "おやつ";
                    case Act.Merging: return "がったい";
                    case Act.Dance: return "みんなで ダンス";
                    default: return "ひとやすみ";
                }
            }
        }

        /// <summary>わざ を はじめる。じゅんびが できなければ false</summary>
        public bool StartAction(ActionDef def, MojiCreature partner = null, bool leader = true, float? duration = null)
        {
            if (def == null) return false;
            var run = new ActionRun
            {
                Def = def,
                Partner = partner,
                Leader = leader,
                Duration = duration ?? Mathf.Lerp(def.MinDur, def.MaxDur, R()),
            };
            if (def.Setup != null && !def.Setup(this, run)) return false;
            run.Walking = def.WalkFirst;
            Run = run;
            _act = Act.Action;
            _actTime = 0f;
            Learn(def.Id);
            _recent.Add(def.Id);
            if (_recent.Count > 6) _recent.RemoveAt(0);
            return true;
        }

        public bool StartAction(string id, MojiCreature partner = null, bool leader = true, float? duration = null) =>
            StartAction(MojiActions.Get(id), partner, leader, duration);

        void Learn(string id)
        {
            if (Record.moves == null) Record.moves = new List<string>();
            if (Record.moves.Contains(id)) return;
            Record.moves.Add(id);
            Director?.MarkDirty(Record);
        }

        void EndAction()
        {
            Run?.Def.After?.Invoke(this);
            if (Run != null && Run.Def.Social && Run.Leader && Run.Partner != null) Director?.CompleteSocial(this, Run.Partner);
            Run = null;
            BeginIdle(0.4f + R() * 1.4f);
        }

        /// <summary>つぎの わざ を、きもち と せいかく で えらぶ</summary>
        void Think()
        {
            // おなか・ねむけ が たまっていたら、まず それ
            if (Hunger > 0.55f && R() < Hunger && StartAction("eat")) return;
            if (Tired > 0.6f && R() < Tired)
            {
                string[] rest = { "nap", "nap", "sunbath", "cloudwatch", "sleepy" };
                if (StartAction(rest[Rnd.Next(rest.Length)])) return;
            }
            // だれかと あそびたい
            if (Social > 0.45f && R() < Social && Director != null && Director.RequestSocial(this)) return;

            // ひとりで する わざ（まだ したことのない わざ は、やってみたくなる。さっき した わざ は しばらく しない）
            var list = MojiActions.All;
            float sum = 0f;
            var weights = new float[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i];
                if (d.Social || d.Manual) continue;
                float w = d.Weight(Traits);
                if (Record.moves == null || !Record.moves.Contains(d.Id)) w *= 1.6f;
                if (_recent.Contains(d.Id)) w *= 0.1f;
                if (d.Id == "stroll" || d.Id == "explore") w *= 1f + Bored;
                weights[i] = Mathf.Max(0f, w);
                sum += weights[i];
            }
            for (int attempt = 0; attempt < 6 && sum > 0f; attempt++)
            {
                float pick = R() * sum;
                for (int i = 0; i < list.Count; i++)
                {
                    pick -= weights[i];
                    if (pick > 0f) continue;
                    if (StartAction(list[i])) return;
                    sum -= weights[i];
                    weights[i] = 0f;
                    break;
                }
            }
            StartAction("stroll");
        }

        // ------------------------------------------------------------------
        void UpdateAct(float dt)
        {
            switch (_act)
            {
                case Act.Idle:
                    Stand(dt);
                    P.TiltZ = Mathf.Sin(_actTime * 1.3f) * 3f;
                    if (_actTime >= _actDur) Think();
                    break;

                case Act.Action:
                {
                    var r = Run;
                    if (r == null)
                    {
                        BeginIdle(0.5f);
                        break;
                    }
                    if (r.Walking)
                    {
                        if (MoveTo(r.Goal, dt, r.Def.WalkSpeed, r.Def.Arrive))
                        {
                            r.Walking = false;
                            r.T = 0f;
                        }
                        else if (_actTime > 25f) EndAction();
                        break;
                    }
                    r.T += dt;
                    r.Def.Tick(this, r, dt);
                    if (Run == r && (r.Done || r.T >= r.Duration)) EndAction();
                    break;
                }

                case Act.Gather:
                    if (!MoveTo(_goal, dt, 1.3f, 0.12f)) break;
                    Face(_faceTarget, dt, 400f);
                    P.HopY = Mathf.Abs(Mathf.Sin(_actTime * 5f)) * (_stage == 1 ? 0.18f : 0.04f);
                    if (_pulse > 0f)
                    {
                        _pulse -= dt;
                        float pk = 1f - Mathf.Max(0f, _pulse) / 0.6f;
                        P.HopY = Mathf.Sin(pk * Mathf.PI) * 0.6f;
                        P.Sy = 1.12f;
                    }
                    if (_stage == 1 && Mathf.Repeat(_actTime, 1.2f) < dt * 1.5f) Emote(EmoteKind.Note);
                    break;

                case Act.Called:
                    if (_stage == 0)
                    {
                        if (MoveTo(_goal, dt, 1.4f, 0.4f) || _actTime > 15f)
                        {
                            _stage = 1;
                            _actTime = 0;
                            Emote(EmoteKind.Heart);
                        }
                        break;
                    }
                    Stand(dt);
                    FaceCamera(dt);
                    P.HopY = Mathf.Abs(Mathf.Sin(_actTime * 4f)) * 0.12f;
                    if (_actTime > 3.5f) BeginIdle(1f);
                    break;

                case Act.Celebrate:
                {
                    Stand(dt);
                    if (_hasFace) Face(_faceTarget, dt, 400f);
                    float ph = Mathf.Repeat(_actTime * 1.8f, 1f);
                    P.HopY = Mathf.Sin(ph * Mathf.PI) * 0.35f;
                    P.Sy = ph > 0.8f ? 0.85f : 1.08f;
                    if (_actTime >= _actDur)
                    {
                        _hasFace = false;
                        BeginIdle(1f);
                    }
                    break;
                }

                case Act.Falling:
                    UpdateFalling(dt);
                    break;

                case Act.Snack:
                    if (_stage == 0)
                    {
                        if (MoveTo(_goal, dt, 1.5f, 0.55f) || _actTime > 12f)
                        {
                            _stage = 1;
                            _actTime = 0;
                        }
                        break;
                    }
                    Stand(dt);
                    Face(_faceTarget, dt);
                    P.TiltX = 20f + Mathf.Sin(_actTime * 10f) * 14f;
                    Hunger = Mathf.Max(0, Hunger - dt * 0.4f);
                    if (_actTime > 3.5f)
                    {
                        Emote(EmoteKind.Heart);
                        Celebrate(1.5f);
                    }
                    break;

                case Act.Merging:
                    UpdateMerging(dt);
                    break;

                case Act.Dance:
                    if (Director != null) Director.Party.Drive(this, dt);
                    else BeginIdle(1f);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // CreatureDirector から たのまれること
        // ------------------------------------------------------------------
        /// <summary>ことば・がったいのために、決まった場所へ。そこで待つ</summary>
        public void GatherAt(Vector3 spot, Vector3 face)
        {
            _goal = spot;
            _faceTarget = face;
            BeginAct(Act.Gather, 30f);
        }

        public bool Gathered => _act == Act.Gather && new Vector2(transform.position.x - _goal.x, transform.position.z - _goal.z).magnitude < 0.3f;

        /// <summary>あつまったあと、よろこぶ（ことばになった！）</summary>
        public void GatherCheer(bool on) => _stage = on ? 1 : 0;

        float _pulse;

        /// <summary>あつまったまま、ぴょんと 1 回 はねる（ことばの じゅんばん）</summary>
        public void Pulse() => _pulse = 0.6f;

        public void Release(float idle = 1f) => BeginIdle(idle);

        public void CallTo(Vector3 point)
        {
            _goal = Field.Resolve(point, Radius);
            BeginAct(Act.Called, 20f);
        }

        public void Celebrate(float seconds, Vector3? face = null)
        {
            if (face.HasValue)
            {
                _faceTarget = face.Value;
                _hasFace = true;
            }
            BeginAct(Act.Celebrate, seconds);
            Emote(EmoteKind.Star);
        }

        public void GoSnack(Vector3 apple)
        {
            _faceTarget = apple;
            var d = transform.position - apple;
            d.y = 0;
            _goal = apple + (d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward) * 0.55f;
            BeginAct(Act.Snack, 20f);
        }

        public bool WantsSnack => Available && (Hunger > 0.15f || Traits.Hungry > 0.6f);

        /// <summary>タップされた：ぴょこんと はねて、きらきら</summary>
        public void OnTapped()
        {
            if (Busy) return;
            string[] react = { "tapjump", "tapjump", "surprise", "joy", "shy", "spin1", "hop3", "proud" };
            StartAction(react[Rnd.Next(react.Length)]);
            Emote(EmoteKind.Star);
        }

        public void JoinDance() => BeginAct(Act.Dance, 120f);

        /// <summary>ダンス：輪の上の自分の場所へ行き、カメラ（見ている人）のほうを向いて、拍にあわせて おどる</summary>
        public void DriveDance(Vector3 spot, Vector3 face, float beat, float dt)
        {
            var p = transform.position;
            float d = new Vector2(p.x - spot.x, p.z - spot.z).magnitude;
            if (beat < 0f || d > 0.7f)
            {
                if (!MoveTo(spot, dt, 1.6f, 0.08f)) return;
            }
            transform.position = Vector3.MoveTowards(p, new Vector3(spot.x, p.y, spot.z), dt * 2.5f);
            _vel = Vector3.zero;
            Face(face, dt, 360f);
            if (beat >= 0f) DancePose(beat);
        }

        /// <summary>おどりのポーズ（8 拍で ひとまわり：ゆれる ×4・とぶ ×2・まわる・のけぞる）</summary>
        public void DancePose(float beat)
        {
            int b = Mathf.FloorToInt(beat);
            float f = beat - b;
            int step = b % 8;
            float bounce = Mathf.Sin(f * Mathf.PI);
            switch (step)
            {
                case 0:
                case 1:
                case 2:
                case 3:
                    P.TiltZ = (step % 2 == 0 ? 1 : -1) * 16f * bounce;
                    P.HopY = bounce * 0.08f;
                    break;
                case 4:
                case 5:
                    P.HopY = bounce * 0.4f;
                    P.Sy = 1f + bounce * 0.12f;
                    break;
                case 6:
                    P.Spin = f * 360f;
                    break;
                default:
                    P.TiltX = -14f * bounce;
                    P.Sy = 1f + bounce * 0.1f;
                    break;
            }
            if (step == 4 && f < 0.1f && R() < 0.3f) Emote(EmoteKind.Note);
        }

        // ------------------------------------------------------------------
        // うまれる（空から おちてきて、ふくらむ）・がったい
        // ------------------------------------------------------------------
        float _fallVel, _fallHeight;

        public void DropIn(Vector3 at, float height = 7f)
        {
            Teleport(at);
            _fallHeight = height;
            _fallVel = 0f;
            _inflate = 0.12f;
            BeginAct(Act.Falling, 10f);
        }

        void UpdateFalling(float dt)
        {
            if (_stage == 0)
            {
                _fallVel += 14f * dt;
                _fallHeight -= _fallVel * dt;
                P.Lift = Mathf.Max(0f, _fallHeight);
                P.Spin = _actTime * 300f;
                if (_fallHeight <= 0f)
                {
                    _stage = 1;
                    _actTime = 0f;
                    Director?.Landed(this);
                }
                return;
            }
            float t = _actTime;
            _inflate = Mathf.Min(1f, 0.12f + ElasticOut(Mathf.Clamp01(t / 0.9f)) * 0.88f);
            P.Sy = 1f - 0.3f * Mathf.Exp(-t * 6f) * Mathf.Cos(t * 18f);
            P.Sx = 1f + 0.2f * Mathf.Exp(-t * 6f) * Mathf.Cos(t * 18f);
            if (t > 1.2f)
            {
                _inflate = 1f;
                Celebrate(2.2f, Director != null ? Director.CameraPosition : (Vector3?)null);
            }
        }

        static float ElasticOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * (2f * Mathf.PI / 3f)) + 1f;
        }

        Vector3 _mergeCenter;
        Action _mergeDone;

        /// <summary>がったい：まん中へとびこんで、ちいさくなって消える</summary>
        public void MergeInto(Vector3 center, Action done)
        {
            _mergeCenter = center;
            _mergeDone = done;
            BeginAct(Act.Merging, 3f);
        }

        void UpdateMerging(float dt)
        {
            float t = Mathf.Clamp01(_actTime / 1.2f);
            transform.position = Vector3.Lerp(transform.position, _mergeCenter, 1f - Mathf.Exp(-dt * 5f));
            P.HopY = Mathf.Sin(t * Mathf.PI) * 1.2f;
            P.Spin = t * 720f;
            _shrink = Mathf.Lerp(1f, 0.05f, t * t);
            if (_actTime >= 1.25f && _mergeDone != null)
            {
                var d = _mergeDone;
                _mergeDone = null;
                d();
            }
        }
    }
}
