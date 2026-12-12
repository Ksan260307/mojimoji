using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Mojimoji
{
    /// <summary>
    /// フィールドを見るカメラ（自由にうごかせる）。
    ///  - 1 本指ドラッグ / マウスの左ドラッグ：まわす
    ///  - 2 本指：ひろげる・せばめる（ズーム）、いっしょに動かす（いどう）
    ///  - マウスの右・中ドラッグ：いどう / ホイール：ズーム
    ///  - タップ・クリック：Tapped（もじっこ をえらぶ、など）
    /// ボタン（＋ − おうち）からも、ZoomStep / Home で うごかせる。
    /// </summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        public Vector3 Target;
        public float Yaw;
        public float Pitch = 35f;
        public float Distance = 20f;

        public float MinDistance = 3.5f;
        public float MaxDistance = 48f;
        public float MinPitch = 8f;
        public float MaxPitch = 80f;
        public float TargetRadius = 22f;

        /// <summary>画面の点が UI の上か（UI の上で始まったドラッグでは、カメラを動かさない）</summary>
        public Func<Vector2, bool> IsOverUi;
        /// <summary>タップした（画面の座標、左下が 0,0）</summary>
        public event Action<Vector2> Tapped;
        /// <summary>カメラを動かしはじめた（ついていく をやめる、など）</summary>
        public event Action UserMoved;
        /// <summary>
        /// 牧場の操作を うけつけるか（ダイアログ・画面の あいだは false）。
        /// もどした フレームに 押された分は むし する（ダイアログの ボタンを 押して とじた 同じ指・クリックで、うしろの もじっこ を えらばない）
        /// </summary>
        public bool InputEnabled
        {
            get => _inputEnabled;
            set
            {
                if (value && !_inputEnabled) _enabledFrame = Time.frameCount;
                _inputEnabled = value;
            }
        }
        bool _inputEnabled = true;
        int _enabledFrame = -1;
        bool JustEnabled => Time.frameCount <= _enabledFrame + 1;

        public Transform Follow;

        Vector3 _homeTarget;
        float _homeYaw, _homePitch, _homeDist;
        Vector3 _target;
        float _yaw, _pitch, _dist;

        // 入力のあと
        bool _mouseDown;
        int _mouseButton;
        Vector2 _mouseStart, _mouseLast;
        float _mouseTime;
        bool _mouseDragged;
        float _lastTouchTime = -10f;

        int _touchCount;
        Vector2 _t0Start, _t0Last;
        float _t0Time;
        bool _touchDragged;
        bool _touchBlocked;
        float _pinchLast;
        Vector2 _midLast;

        Camera _cam;
        public Camera Cam => _cam != null ? _cam : (_cam = GetComponent<Camera>());

        public void SetHome(Vector3 target, float yaw, float pitch, float dist, bool snap = true)
        {
            _homeTarget = target;
            _homeYaw = yaw;
            _homePitch = pitch;
            _homeDist = dist;
            Target = target;
            Yaw = yaw;
            Pitch = pitch;
            Distance = dist;
            if (snap) Snap();
        }

        public void Home()
        {
            Follow = null;
            Target = _homeTarget;
            Yaw = _homeYaw;
            Pitch = _homePitch;
            Distance = _homeDist;
        }

        public void ZoomStep(float k)
        {
            Distance = Mathf.Clamp(Distance * k, MinDistance, MaxDistance);
        }

        /// <summary>フィールドの 大きさに あわせて、見る所の はんい と ひける きょり を きめる</summary>
        public void FitField(float playRadius)
        {
            TargetRadius = playRadius + 6f;
            MaxDistance = Mathf.Max(48f, playRadius * 2.6f);
        }

        public void Focus(Vector3 point, float distance)
        {
            Target = point;
            Distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        }

        public void Snap()
        {
            _target = Target;
            _yaw = Yaw;
            _pitch = Pitch;
            _dist = Distance;
            Apply();
        }

        void LateUpdate()
        {
            if (InputEnabled) HandleInput();
            if (Follow != null) Target = Follow.position + Vector3.up * 0.6f;
            Pitch = Mathf.Clamp(Pitch, MinPitch, MaxPitch);
            Distance = Mathf.Clamp(Distance, MinDistance, MaxDistance);
            var flat = new Vector2(Target.x, Target.z);
            if (flat.magnitude > TargetRadius) flat = flat.normalized * TargetRadius;
            Target = new Vector3(flat.x, Mathf.Clamp(Target.y, 0f, 6f), flat.y);
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f);
            _target = Vector3.Lerp(_target, Target, k);
            _yaw = Mathf.LerpAngle(_yaw, Yaw, k);
            _pitch = Mathf.Lerp(_pitch, Pitch, k);
            _dist = Mathf.Lerp(_dist, Distance, k);
            Apply();
        }

        void Apply()
        {
            var rot = Quaternion.Euler(_pitch, _yaw, 0);
            transform.position = _target - rot * Vector3.forward * _dist;
            transform.rotation = rot;
        }

        /// <summary>画面の動きの量を、画面の大きさで割る（端末の解像度で、うごき方がかわらないように）</summary>
        static float Px => 1f / Mathf.Max(400f, Mathf.Min(Screen.width, Screen.height));

        void HandleInput()
        {
            var ts = Touchscreen.current;
            int active = 0;
            TouchControl a = null, b = null;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (active == 0) a = t;
                    else if (active == 1) b = t;
                    active++;
                }
            }
            if (active > 0 || _touchCount > 0)
            {
                _lastTouchTime = Time.unscaledTime;
                HandleTouch(active, a, b);
                return;
            }
            // タッチのあと しばらくは、マウスのまねの入力を無視する
            if (Time.unscaledTime - _lastTouchTime < 0.6f) return;
            HandleMouse();
        }

        void HandleTouch(int count, TouchControl a, TouchControl b)
        {
            if (count == 0)
            {
                // 指がはなれた：タップ？
                if (_touchCount == 1 && !_touchDragged && !_touchBlocked && Time.unscaledTime - _t0Time < 0.45f)
                    Tapped?.Invoke(_t0Last);
                _touchCount = 0;
                return;
            }
            if (count == 1)
            {
                var p = a.position.ReadValue();
                if (_touchCount != 1)
                {
                    // 1 本め（または 2 本から 1 本にもどった）
                    if (_touchCount == 0)
                    {
                        _t0Start = p;
                        _t0Time = Time.unscaledTime;
                        _touchDragged = false;
                        _touchBlocked = JustEnabled || (IsOverUi != null && IsOverUi(p));
                    }
                    _t0Last = p;
                    _touchCount = 1;
                    return;
                }
                var delta = p - _t0Last;
                _t0Last = p;
                if (_touchBlocked) return;
                if (!_touchDragged && (p - _t0Start).magnitude > 14f)
                {
                    _touchDragged = true;
                    UserMoved?.Invoke();
                }
                if (_touchDragged) Orbit(delta);
                return;
            }
            // 2 本指
            var pa = a.position.ReadValue();
            var pb = b.position.ReadValue();
            float dist = Vector2.Distance(pa, pb);
            var mid = (pa + pb) * 0.5f;
            if (_touchCount != 2)
            {
                _pinchLast = dist;
                _midLast = mid;
                _touchCount = 2;
                _touchDragged = true;
                if (_touchBlocked) return;
                UserMoved?.Invoke();
                return;
            }
            if (_touchBlocked) return;
            if (_pinchLast > 1f && dist > 1f) Distance = Mathf.Clamp(Distance * (_pinchLast / dist), MinDistance, MaxDistance);
            Pan(mid - _midLast);
            _pinchLast = dist;
            _midLast = mid;
        }

        void HandleMouse()
        {
            var m = Mouse.current;
            if (m == null) return;
            var pos = m.position.ReadValue();
            float wheel = m.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f && (IsOverUi == null || !IsOverUi(pos)))
            {
                Distance = Mathf.Clamp(Distance * Mathf.Pow(0.9f, Mathf.Sign(wheel) * Mathf.Min(3f, Mathf.Abs(wheel) / 60f + 0.5f)), MinDistance, MaxDistance);
                UserMoved?.Invoke();
            }
            if (!_mouseDown)
            {
                int btn = m.leftButton.wasPressedThisFrame ? 0 : m.rightButton.wasPressedThisFrame ? 1 : m.middleButton.wasPressedThisFrame ? 2 : -1;
                if (btn >= 0 && !JustEnabled && (IsOverUi == null || !IsOverUi(pos)))
                {
                    _mouseDown = true;
                    _mouseButton = btn;
                    _mouseStart = _mouseLast = pos;
                    _mouseTime = Time.unscaledTime;
                    _mouseDragged = false;
                }
                return;
            }
            bool held = _mouseButton == 0 ? m.leftButton.isPressed : _mouseButton == 1 ? m.rightButton.isPressed : m.middleButton.isPressed;
            var delta = pos - _mouseLast;
            _mouseLast = pos;
            if (!_mouseDragged && (pos - _mouseStart).magnitude > 6f)
            {
                _mouseDragged = true;
                UserMoved?.Invoke();
            }
            if (_mouseDragged)
            {
                if (_mouseButton == 0) Orbit(delta);
                else Pan(delta);
            }
            if (!held)
            {
                if (!_mouseDragged && _mouseButton == 0 && Time.unscaledTime - _mouseTime < 0.6f) Tapped?.Invoke(pos);
                _mouseDown = false;
            }
        }

        void Orbit(Vector2 delta)
        {
            Yaw += delta.x * Px * 220f;
            Pitch -= delta.y * Px * 140f;
        }

        void Pan(Vector2 delta)
        {
            Follow = null;
            var rot = Quaternion.Euler(0, Yaw, 0);
            var right = rot * Vector3.right;
            var fwd = rot * Vector3.forward;
            float k = Distance * Px * 1.6f;
            Target -= right * delta.x * k + fwd * delta.y * k;
        }

        /// <summary>画面の点から地面（y = 0）への点</summary>
        public bool ScreenToGround(Vector2 screen, out Vector3 point)
        {
            var ray = Cam.ScreenPointToRay(screen);
            point = default;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return false;
            point = ray.origin + ray.direction * t;
            return true;
        }
    }
}
