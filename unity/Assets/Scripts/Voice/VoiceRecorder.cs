using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 読みの声をマイクでとる（さいだい MaxSeconds 秒）。WebGL はブラウザのマイク（jslib）、エディタは Unity の Microphone。
    /// とれた声は、前後の しずかな所を切って、大きさをそろえる。
    /// </summary>
    public sealed class VoiceRecorder
    {
        public enum State { Idle, Waiting, Recording, Done, Unavailable }

        public const float MaxSeconds = 3f;
        public const int Rate = 16000;

        public State Current { get; private set; } = State.Idle;
        public float Elapsed { get; private set; }
        public float[] Samples { get; private set; }
        public int SampleRate { get; private set; } = Rate;
        public float Level { get; private set; }

#if !(UNITY_WEBGL && !UNITY_EDITOR)
        AudioClip _clip;
        string _device;
#endif

        public void Start()
        {
            Samples = null;
            Elapsed = 0f;
            Level = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebBridge.MicStart();
            Current = State.Waiting;
#else
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                Current = State.Unavailable;
                return;
            }
            _device = Microphone.devices[0];
            _clip = Microphone.Start(_device, false, Mathf.CeilToInt(MaxSeconds) + 1, Rate);
            Current = _clip != null ? State.Recording : State.Unavailable;
#endif
        }

        /// <summary>毎フレーム呼ぶ。じかんがたつと、自動でとめる</summary>
        public void Tick(float dt)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int st = WebBridge.MicState();
            if (Current == State.Waiting)
            {
                if (st == 2) Current = State.Recording;
                else if (st == -1) Current = State.Unavailable;
            }
            if (Current == State.Recording)
            {
                Level = WebBridge.MicLevel();
                Elapsed += dt;
                if (Elapsed >= MaxSeconds) Stop();
            }
#else
            if (Current == State.Recording)
            {
                Elapsed += dt;
                int pos = Microphone.GetPosition(_device);
                if (_clip != null && pos > 256)
                {
                    var tmp = new float[256];
                    _clip.GetData(tmp, pos - 256);
                    float s = 0;
                    foreach (var v in tmp) s += v * v;
                    Level = Mathf.Sqrt(s / tmp.Length);
                }
                if (Elapsed >= MaxSeconds) Stop();
            }
#endif
        }

        public void Stop()
        {
            if (Current != State.Recording && Current != State.Waiting) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            WebBridge.MicStop();
            var raw = WebBridge.MicTake(out int rate);
            SampleRate = rate;
#else
            int pos = Microphone.GetPosition(_device);
            Microphone.End(_device);
            float[] raw = new float[0];
            if (_clip != null)
            {
                int n = pos > 0 ? pos : Mathf.Min(_clip.samples, Mathf.RoundToInt(Elapsed * Rate));
                raw = new float[Mathf.Max(0, n)];
                if (n > 0) _clip.GetData(raw, 0);
            }
            SampleRate = Rate;
#endif
            Samples = Clean(raw, SampleRate);
            Level = 0f;
            Current = Samples != null && Samples.Length > SampleRate / 10 ? State.Done : State.Idle;
        }

        public void Cancel()
        {
            if (Current == State.Recording || Current == State.Waiting)
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                WebBridge.MicStop();
                WebBridge.MicTake(out _);
#else
                Microphone.End(_device);
#endif
            }
            Current = State.Idle;
            Samples = null;
        }

        /// <summary>声の大きさの めやす（RMS）。0.22 で、スマホ・タブレットの スピーカーでも よく聞こえる</summary>
        public const float TargetRms = 0.22f;

        /// <summary>
        /// 前後のしずかな所を切り、大きさをそろえ、はしを なめらかに。
        /// ピークで そろえると、声の小さい子・マイクの遠い端末で 小さく聞こえるので、
        /// 声のある所の RMS を TargetRms に そろえ（さいだい 12 倍）、こえすぎた所は やわらかく おさえる（リミッター）。
        /// </summary>
        public static float[] Clean(float[] raw, int rate)
        {
            if (raw == null || raw.Length == 0) return raw;
            int win = Mathf.Max(1, rate / 100);
            float peak = 0;
            foreach (var v in raw) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak < 1e-4f) return new float[0];
            float th = Mathf.Max(0.01f, peak * 0.08f);
            int start = 0, end = raw.Length;
            for (int i = 0; i + win <= raw.Length; i += win)
            {
                if (WindowPeak(raw, i, win) > th) { start = Mathf.Max(0, i - win * 8); break; }
            }
            for (int i = raw.Length - win; i >= 0; i -= win)
            {
                if (WindowPeak(raw, i, win) > th) { end = Mathf.Min(raw.Length, i + win * 16); break; }
            }
            if (end <= start) return new float[0];
            var o = new float[end - start];
            System.Array.Copy(raw, start, o, 0, o.Length);
            // 声のある所（ピークの 15% をこえる 10 ms のまど）の RMS
            double sum = 0;
            int n = 0;
            for (int i = 0; i + win <= o.Length; i += win)
            {
                if (WindowPeak(o, i, win) < peak * 0.15f) continue;
                for (int k = i; k < i + win; k++) sum += o[k] * o[k];
                n += win;
            }
            float rms = n > 0 ? Mathf.Sqrt((float)(sum / n)) : peak * 0.3f;
            float gain = Mathf.Clamp(TargetRms / Mathf.Max(1e-4f, rms), 0.5f, 12f);
            ApplyGain(o, gain);
            int fade = Mathf.Min(o.Length / 4, rate / 100);
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                o[i] *= k;
                o[o.Length - 1 - i] *= k;
            }
            return o;
        }

        /// <summary>大きくして、1 をこえないように やわらかく おさえる（0.8 までは そのまま）</summary>
        public static void ApplyGain(float[] s, float gain)
        {
            const float knee = 0.8f;
            for (int i = 0; i < s.Length; i++)
            {
                float x = s[i] * gain;
                float a = Mathf.Abs(x);
                if (a > knee)
                {
                    // knee から上は、1 に ちかづくように まるめる
                    float over = a - knee;
                    a = knee + (1f - knee) * (1f - Mathf.Exp(-over / (1f - knee)));
                    x = Mathf.Sign(x) * a;
                }
                s[i] = x;
            }
        }

        /// <summary>せっていの「こえの おおきさ」をかけた、再生用の コピー</summary>
        public static float[] WithGain(float[] s, float gain)
        {
            var o = (float[])s.Clone();
            if (Mathf.Abs(gain - 1f) > 1e-3f) ApplyGain(o, gain);
            return o;
        }

        static float WindowPeak(float[] a, int from, int n)
        {
            float p = 0;
            for (int i = from; i < from + n && i < a.Length; i++) p = Mathf.Max(p, Mathf.Abs(a[i]));
            return p;
        }
    }
}
