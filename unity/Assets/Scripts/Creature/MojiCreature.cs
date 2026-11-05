using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>もじっこ の いまの ようす（わざ ではない、牧場のできごと）</summary>
    public enum Act { Idle, Action, Gather, Called, Celebrate, Falling, Snack, Merging, Dance }

    /// <summary>
    /// 1 フレームぶんのポーズ（わざ が きめる。毎フレーム はじめにもどす）。
    /// Spin / Roll / Flip は角度をそのままつかう（null なら 0 へ ゆっくりもどる）。
    /// </summary>
    public struct Pose
    {
        public float HopY;     // 体を上へ（m）
        public float Lift;     // 体と足もとを まるごと上へ（ほしくさの上・ういている）
        public float TiltX;    // まえ（+）・うしろ（-）へ かたむく（度）
        public float TiltZ;    // よこへ かたむく（度）
        public float Sx, Sy, Sz;
        public Vector3 Shift;  // 体をずらす（ローカル）
        public float? Spin;    // 体のまん中で、たてじく まわり（度）
        public float? Roll;    // 正面のじく まわり（ころがる・そくてん）
        public float? Flip;    // よこのじく まわり（でんぐりがえし）

        public static Pose Neutral => new Pose { Sx = 1, Sy = 1, Sz = 1 };
    }

    /// <summary>
    /// 書いた文字から生まれた いきもの（もじっこ）。顔も手足もない、書いた線そのものの体が うごく。
    /// うごきかた（MoveStyle）と せいかく（Traits）で、牧場を歩き、100 いじょうの わざ（MojiActions）をする。
    /// ことばは しゃべらない（きもちは、ハート・おんぷ などの 立体の しるし で あらわす）。
    ///
    /// 形の組み方: root（地面の位置と向き）→ Body（はねる・つぶれる・かたむく。原点は足もと）
    ///            → Spin（体のまん中。ころがる・まわる・でんぐりがえる）→ Visual（体）
    /// </summary>
    public sealed partial class MojiCreature : MonoBehaviour
    {
        public MojiRecord Record { get; private set; }
        public Traits Traits { get; private set; }
        public MojiShape Shape { get; private set; }
        public CreatureDirector Director { get; private set; }
        public Field Field { get; private set; }

        public Act Current => _act;
        public string Char => Record != null ? Record.ch : "";
        public Vector3 Position => transform.position;
        public Vector3 HeadPoint => transform.position + Vector3.up * (Shape.Height * _body.localScale.y + 0.2f + _body.localPosition.y);
        public float Radius => Mathf.Clamp(Shape.Bounds.extents.x, 0.3f, 0.6f);
        public float Height => Shape.Height;
        public string DebugState => $"{Record?.ch} {_act} {Run?.Def?.Id} stage={Run?.Stage} t={Run?.T:0.00} pos={transform.position:F2}";

        /// <summary>だれかにたのまれた ようす（ことば・がったい・ダンスなど）や、ふたりの わざ のとちゅう</summary>
        public bool Busy => _act == Act.Gather || _act == Act.Called || _act == Act.Falling || _act == Act.Merging || _act == Act.Dance
                            || _act == Act.Snack || (_act == Act.Action && Run != null && Run.Def.Social);

        public bool Available => !Busy && _act != Act.Celebrate && !(_act == Act.Action && Run != null && Run.Def.Id == "nap");

        Transform _body, _spin, _visual;
        Material _material;
        BoxCollider _collider;
        internal System.Random Rnd;

        Act _act = Act.Idle;
        float _actTime, _actDur;
        int _stage;
        Vector3 _goal, _faceTarget;
        bool _hasFace;

        /// <summary>いま している わざ</summary>
        public ActionRun Run { get; private set; }

        // うごき
        float _yaw;
        Vector3 _vel;
        float _gait, _hopPhase, _zigTimer;
        int _zigSign = 1;

        // ポーズ（わざ が書く）
        internal Pose P = Pose.Neutral;
        float _spinY, _rollZ, _flipX;
        float _inflate = 1f;
        float _shrink = 1f;

        // ほしいもの（0〜1）
        internal float Hunger, Tired, Social, Bored;

        readonly List<string> _recent = new List<string>();

        public void Init(MojiRecord record, MojiShape shape, MojiAssets assets, CreatureDirector director, Field field)
        {
            Record = record;
            Shape = shape;
            Director = director;
            Field = field;
            Traits = Personality.For(record);
            Rnd = new System.Random(record.seed ^ (int)(DateTime.UtcNow.Ticks & 0xffff));
            Hunger = (float)Rnd.NextDouble() * 0.5f;
            Tired = (float)Rnd.NextDouble() * 0.4f;
            Social = (float)Rnd.NextDouble() * 0.6f;
            _yaw = (float)Rnd.NextDouble() * 360f;
            BuildRig(assets);
            BeginIdle(1f + (float)Rnd.NextDouble() * 2f);
        }

        void BuildRig(MojiAssets assets)
        {
            gameObject.name = "Moji_" + Record.ch + "_" + Record.id;
            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            _spin = new GameObject("Spin").transform;
            _spin.SetParent(_body, false);
            _spin.localPosition = new Vector3(0, Shape.Center.y, 0);
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(_spin, false);
            _visual.localPosition = new Vector3(0, -Shape.Center.y, 0);

            _visual.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape.Mesh;
            var mr = _visual.gameObject.AddComponent<MeshRenderer>();
            _material = assets.creature != null ? new Material(assets.creature) : null;
            mr.sharedMaterial = _material;

            if (Record.IsCombined)
            {
                var prefab = assets.Model("Moji_Crown");
                if (prefab != null)
                {
                    var go = Instantiate(prefab, _visual);
                    go.name = "Crown";
                    go.transform.localPosition = Shape.Top;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.sharedMaterial = assets.parts;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }

            _collider = gameObject.AddComponent<BoxCollider>();
            var b = Shape.Bounds;
            _collider.center = new Vector3(b.center.x, b.center.y, 0);
            _collider.size = new Vector3(Mathf.Max(0.5f, b.size.x + 0.2f), Mathf.Max(0.6f, b.size.y + 0.1f), 0.5f);
        }

        public void Teleport(Vector3 p)
        {
            transform.position = new Vector3(p.x, Field != null ? Field.GroundHeight(p) : 0f, p.z);
            _vel = Vector3.zero;
        }

        public void SetOutline(Color c, float width)
        {
            if (_material == null) return;
            _material.SetColor("_OutlineColor", c);
            _material.SetFloat("_OutlineWidth", width);
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        // ------------------------------------------------------------------
        void Update()
        {
            // 重いフレームでも、わざ の時間が ゆっくりにならないように、50 ms ずつに分けてすすめる（さいだい 0.3 秒）
            float total = Mathf.Min(Time.deltaTime, 0.3f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(total / 0.05f - 1e-4f));
            float dt = total / steps;
            for (int i = 0; i < steps; i++)
            {
                _actTime += dt;
                Hunger = Mathf.Clamp01(Hunger + dt / 140f * (0.4f + Traits.Hungry));
                Tired = Mathf.Clamp01(Tired + dt / 200f * (0.4f + Traits.Sleepy));
                Social = Mathf.Clamp01(Social + dt / 80f * (0.3f + Traits.Social));
                Bored = Mathf.Clamp01(Bored + dt / 60f);
                P = Pose.Neutral;
                UpdateAct(dt);
            }
            ApplyPose(total);
        }

        void ApplyPose(float dt)
        {
            float k = 1f - Mathf.Exp(-dt * 14f);
            var p = transform.position;
            float ground = Field != null ? Field.GroundHeight(p) : 0f;
            transform.position = new Vector3(p.x, ground + P.Lift, p.z);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);

            var targetPos = new Vector3(P.Shift.x, P.HopY + P.Shift.y, P.Shift.z);
            _body.localPosition = P.HopY > 0.001f ? targetPos : Vector3.Lerp(_body.localPosition, targetPos, k);
            var targetScale = new Vector3(P.Sx, P.Sy, P.Sz) * _shrink;
            _body.localScale = Vector3.Lerp(_body.localScale, targetScale, k);
            _body.localRotation = Quaternion.Slerp(_body.localRotation, Quaternion.Euler(P.TiltX, 0, P.TiltZ), k);

            float back = 1f - Mathf.Exp(-dt * 6f);
            _spinY = P.Spin.HasValue ? P.Spin.Value : Mathf.LerpAngle(_spinY, 0f, back);
            _rollZ = P.Roll.HasValue ? P.Roll.Value : Mathf.LerpAngle(_rollZ, 0f, back);
            _flipX = P.Flip.HasValue ? P.Flip.Value : Mathf.LerpAngle(_flipX, 0f, back);
            _spin.localRotation = Quaternion.Euler(_flipX, _spinY, _rollZ);
            _visual.localScale = new Vector3(1f, 1f, _inflate);
        }

        // ------------------------------------------------------------------
        // うごき（わざ からも使う）
        // ------------------------------------------------------------------
        public float Yaw
        {
            get => _yaw;
            internal set => _yaw = value;
        }

        /// <summary>いまの角度（わざ で、そこから まわしはじめる）</summary>
        internal float SpinAngle => _spinY;
        internal float RollAngle => _rollZ;
        internal float FlipAngle => _flipX;

        float BaseSpeed
        {
            get
            {
                float b;
                switch (Traits.Style)
                {
                    case MoveStyle.Roll: b = 1.6f; break;
                    case MoveStyle.Zigzag: b = 1.7f; break;
                    case MoveStyle.Pogo: b = 1.4f; break;
                    case MoveStyle.Float: b = 0.9f; break;
                    case MoveStyle.Inch: b = 0.8f; break;
                    case MoveStyle.Waddle: b = 1.0f; break;
                    default: b = 1.2f; break;
                }
                return b * (0.6f + 0.8f * Traits.Energy);
            }
        }

        /// <summary>goal へ むかう（うごきかた で）。ついたら true</summary>
        internal bool MoveTo(Vector3 goal, float dt, float speedMul = 1f, float arrive = 0.35f, MoveStyle? styleOverride = null, bool faceMove = true)
        {
            var style = styleOverride ?? Traits.Style;
            var pos = transform.position;
            var to = new Vector3(goal.x - pos.x, 0, goal.z - pos.z);
            float dist = to.magnitude;
            if (dist <= arrive)
            {
                _vel = Vector3.Lerp(_vel, Vector3.zero, 1f - Mathf.Exp(-dt * 8f));
                return true;
            }
            var dir = to / dist;
            float speed = BaseSpeed * speedMul * Mathf.Clamp01(dist / 0.8f + 0.3f);
            float gaitRate = 1.6f + speed * 0.8f;
            float moveK = 1f;
            bool sideways = false;

            switch (style)
            {
                case MoveStyle.Hop:
                case MoveStyle.Pogo:
                case MoveStyle.Tumble:
                {
                    float rate = style == MoveStyle.Pogo ? 1.3f : 1.9f;
                    _hopPhase += dt * rate * (0.7f + Traits.Energy * 0.6f) * Mathf.Max(0.6f, speedMul);
                    if (_hopPhase >= 1f)
                    {
                        _hopPhase -= 1f;
                        Director?.Sfx(this, "se_hop", 0.22f, 0.9f + (float)Rnd.NextDouble() * 0.4f);
                    }
                    const float air = 0.62f;
                    float h = style == MoveStyle.Pogo ? 0.6f : style == MoveStyle.Tumble ? 0.4f : 0.24f;
                    if (_hopPhase < air)
                    {
                        float t = _hopPhase / air;
                        P.HopY = Mathf.Sin(t * Mathf.PI) * h;
                        P.Sy = 1f + 0.12f * Mathf.Sin(t * Mathf.PI);
                        P.Sx = 1f - 0.06f * Mathf.Sin(t * Mathf.PI);
                        moveK = 1.6f;
                        if (style == MoveStyle.Tumble) P.Flip = -t * 360f;
                    }
                    else
                    {
                        float t = (_hopPhase - air) / (1f - air);
                        P.Sy = 1f - 0.18f * Mathf.Sin(t * Mathf.PI);
                        P.Sx = 1f + 0.12f * Mathf.Sin(t * Mathf.PI);
                        moveK = 0f;
                    }
                    break;
                }
                case MoveStyle.Waddle:
                    _gait += dt * gaitRate;
                    P.TiltZ = Mathf.Sin(_gait * Mathf.PI * 2f) * 11f;
                    P.HopY = Mathf.Abs(Mathf.Sin(_gait * Mathf.PI * 2f)) * 0.04f;
                    break;
                case MoveStyle.Roll:
                {
                    sideways = true;
                    float r = Mathf.Max(0.35f, Shape.Height * 0.5f);
                    _rollZ -= speed * dt / r * Mathf.Rad2Deg;
                    P.Roll = _rollZ;
                    P.Lift = Mathf.Max(0f, r - Shape.Center.y) * 0.5f;
                    break;
                }
                case MoveStyle.Slither:
                {
                    _gait += dt * 1.4f;
                    float s = Mathf.Sin(_gait * Mathf.PI * 2f);
                    var side = new Vector3(dir.z, 0, -dir.x);
                    dir = (dir + side * s * 0.8f).normalized;
                    P.TiltZ = s * 14f;
                    P.Sx = 1f + 0.1f * s;
                    P.Sy = 1f - 0.06f * s;
                    break;
                }
                case MoveStyle.Spin:
                    _gait += dt * gaitRate;
                    _spinY += dt * 420f;
                    P.Spin = _spinY;
                    P.HopY = Mathf.Abs(Mathf.Sin(_gait * Mathf.PI * 2f)) * 0.05f;
                    break;
                case MoveStyle.Zigzag:
                    _gait += dt * gaitRate * 1.4f;
                    _zigTimer -= dt;
                    if (_zigTimer <= 0)
                    {
                        _zigTimer = 0.4f;
                        _zigSign = -_zigSign;
                    }
                    dir = Quaternion.Euler(0, 42f * _zigSign, 0) * dir;
                    P.TiltZ = -_zigSign * 10f;
                    break;
                case MoveStyle.Float:
                    _gait += dt;
                    P.Lift = 0.3f + Mathf.Sin(_actTime * 2.2f) * 0.1f;
                    P.TiltZ = Mathf.Sin(_actTime * 1.7f) * 8f;
                    break;
                case MoveStyle.Inch:
                {
                    sideways = true;
                    _gait += dt * 1.1f;
                    float ph = Mathf.Repeat(_gait, 1f);
                    float st = ph < 0.5f ? Mathf.Sin(ph * Mathf.PI) : Mathf.Cos((ph - 0.5f) * Mathf.PI);
                    P.Sx = 1f + 0.3f * st;
                    P.Sy = 1f - 0.18f * st;
                    moveK = ph < 0.5f ? 1.8f : 0.2f;
                    break;
                }
            }

            var avoid = Field != null ? Field.Avoidance(pos, dir, Radius) : Vector3.zero;
            var sep = Director != null ? Director.Separation(this) : Vector3.zero;
            var want = (dir + avoid * 1.2f + sep).normalized * speed * moveK;
            _vel = Vector3.Lerp(_vel, want, 1f - Mathf.Exp(-dt * 6f));
            var next = pos + _vel * dt;
            if (Field != null) next = Field.Resolve(next, Radius * 0.8f);
            transform.position = next;

            if (faceMove && _vel.sqrMagnitude > 0.01f)
            {
                float moveYaw = Mathf.Atan2(_vel.x, _vel.z) * Mathf.Rad2Deg;
                _yaw = Mathf.MoveTowardsAngle(_yaw, sideways ? moveYaw - 90f : moveYaw, dt * 360f);
            }
            return false;
        }

        /// <summary>すべるように すすむ（わざ の中の、こまかい うごき。向きは かえない）</summary>
        internal void Slide(Vector3 velocity, float dt)
        {
            var next = transform.position + velocity * dt;
            if (Field != null) next = Field.Resolve(next, Radius * 0.8f);
            transform.position = next;
            _vel = velocity;
        }

        internal void Stand(float dt)
        {
            _vel = Vector3.Lerp(_vel, Vector3.zero, 1f - Mathf.Exp(-dt * 8f));
            var next = transform.position + _vel * dt;
            if (Field != null) next = Field.Resolve(next, Radius * 0.8f);
            transform.position = next;
        }

        internal void Face(Vector3 point, float dt, float speed = 300f)
        {
            var d = point - transform.position;
            if (new Vector2(d.x, d.z).sqrMagnitude < 1e-4f) return;
            _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, dt * speed);
        }

        internal void FaceCamera(float dt, float speed = 300f)
        {
            if (Director != null) Face(Director.CameraPosition, dt, speed);
        }

        public float DistanceTo(MojiCreature o)
        {
            var d = o.transform.position - transform.position;
            return new Vector2(d.x, d.z).magnitude;
        }

        /// <summary>きもちの しるし（ハート・おんぷ…）を 頭の上に</summary>
        internal void Emote(EmoteKind kind) => Director?.Fx?.Emote(kind, HeadPoint);

        internal void Sfx(string name, float volume, float pitch = 1f) => Director?.Sfx(this, name, volume, pitch);
    }
}
