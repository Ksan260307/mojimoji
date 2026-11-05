using System.Runtime.InteropServices;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// ブラウザの機能（Plugins/WebGL/Mojimoji.jslib）：マイク・読み上げ・保存の同期・ページの出来事。
    /// WebGL 以外（エディタ）では、なにもしないか、Unity の機能でかわりをする。
    /// </summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void MojiRegisterPage();
        [DllImport("__Internal")] static extern void MojiSyncFs();
        [DllImport("__Internal")] static extern void MojiSpeak(string text, float pitch, float rate);
        [DllImport("__Internal")] static extern int MojiCanSpeak();
        [DllImport("__Internal")] static extern void MojiMicStart();
        [DllImport("__Internal")] static extern void MojiMicStop();
        [DllImport("__Internal")] static extern int MojiMicState();
        [DllImport("__Internal")] static extern float MojiMicLevel();
        [DllImport("__Internal")] static extern int MojiMicLength();
        [DllImport("__Internal")] static extern int MojiMicRate();
        [DllImport("__Internal")] static extern int MojiMicCopy(float[] buffer, int length);
        [DllImport("__Internal")] static extern void MojiVibrate(int ms);
        [DllImport("__Internal")] static extern float MojiSafeInset(int side);
        public const bool IsWeb = true;
#else
        public const bool IsWeb = false;
#endif

        public static void RegisterPage()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiRegisterPage();
#endif
        }

        public static void SyncFs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiSyncFs();
#endif
        }

        /// <summary>日本語で読み上げる（ブラウザの speechSynthesis）</summary>
        public static void Speak(string text, float pitch = 1.2f, float rate = 0.9f)
        {
            if (string.IsNullOrEmpty(text)) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiSpeak(text, pitch, rate);
#else
            Debug.Log("[Speak] " + text);
#endif
        }

        public static bool CanSpeak
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return MojiCanSpeak() != 0;
#else
                return false;
#endif
            }
        }

        /// <summary>ノッチなどで かくれる はばの、画面に対する割合。side: 0 左 1 上 2 右 3 下</summary>
        public static float SafeInset(int side)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Mathf.Clamp(MojiSafeInset(side), 0f, 0.3f);
#else
            return 0f;
#endif
        }

        public static void Vibrate(int ms)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiVibrate(ms);
#endif
        }

        // ---- マイク（WebGL）。状態: 0 なし / 1 ゆるしをまつ / 2 録音中 / 3 録音できた / -1 つかえない・ことわられた
        public static void MicStart()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiMicStart();
#endif
        }

        public static void MicStop()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            MojiMicStop();
#endif
        }

        public static int MicState()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return MojiMicState();
#else
            return 0;
#endif
        }

        public static float MicLevel()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return MojiMicLevel();
#else
            return 0f;
#endif
        }

        public static float[] MicTake(out int rate)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            int n = MojiMicLength();
            rate = MojiMicRate();
            var buf = new float[Mathf.Max(0, n)];
            if (n > 0) MojiMicCopy(buf, n);
            return buf;
#else
            rate = 16000;
            return new float[0];
#endif
        }
    }
}
