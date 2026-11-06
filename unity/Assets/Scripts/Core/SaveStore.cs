using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mojimoji
{
    /// <summary>
    /// 保存（persistentDataPath/mojimoji/）。WebGL ではブラウザの IndexedDB に入る（読みこみ画面の autoSyncPersistentDataPath と、
    /// 念のため書いたあとに FS.syncfs）。
    ///   settings.json   設定・書く人
    ///   chars/{id}.json 書いた文字（もじっこ）
    ///   voices/{id}.wav 読みの声
    /// </summary>
    public sealed class SaveStore
    {
        public readonly string Root;
        readonly string _chars;
        readonly string _voices;
        readonly Dictionary<string, AudioClip> _voiceCache = new Dictionary<string, AudioClip>();

        public SaveStore(string root = null)
        {
            Root = root ?? Path.Combine(Application.persistentDataPath, "mojimoji");
            _chars = Path.Combine(Root, "chars");
            _voices = Path.Combine(Root, "voices");
            Directory.CreateDirectory(_chars);
            Directory.CreateDirectory(_voices);
        }

        string SettingsPath => Path.Combine(Root, "settings.json");

        public AppSettings LoadSettings()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(SettingsPath)) s = JsonUtility.FromJson<AppSettings>(File.ReadAllText(SettingsPath));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 設定をよめませんでした: " + e.Message);
            }
            s = s ?? new AppSettings();
            s.EnsureDefaults();
            return s;
        }

        public void SaveSettings(AppSettings s)
        {
            WriteAtomic(SettingsPath, JsonUtility.ToJson(s, true));
            WebBridge.SyncFs();
        }

        public List<MojiRecord> LoadAll()
        {
            var list = new List<MojiRecord>();
            foreach (var f in Directory.GetFiles(_chars, "*.json"))
            {
                try
                {
                    var r = JsonUtility.FromJson<MojiRecord>(File.ReadAllText(f));
                    if (r != null && !string.IsNullOrEmpty(r.id) && !string.IsNullOrEmpty(r.ch)) list.Add(r);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Save] {Path.GetFileName(f)} をよめませんでした: {e.Message}");
                }
            }
            list.Sort((a, b) => a.createdAt.CompareTo(b.createdAt));
            return list;
        }

        public MojiRecord Load(string id)
        {
            string p = Path.Combine(_chars, id + ".json");
            if (!File.Exists(p)) return null;
            try { return JsonUtility.FromJson<MojiRecord>(File.ReadAllText(p)); }
            catch { return null; }
        }

        public void Save(MojiRecord r)
        {
            WriteAtomic(Path.Combine(_chars, r.id + ".json"), JsonUtility.ToJson(r));
            WebBridge.SyncFs();
        }

        public void Delete(string id)
        {
            TryDelete(Path.Combine(_chars, id + ".json"));
            TryDelete(Path.Combine(_voices, id + ".wav"));
            ForgetVoice(id);
            WebBridge.SyncFs();
        }

        void ForgetVoice(string id)
        {
            var keys = new List<string>();
            foreach (var k in _voiceCache.Keys)
                if (k.StartsWith(id + "@")) keys.Add(k);
            foreach (var k in keys) _voiceCache.Remove(k);
        }

        public void DeleteAll()
        {
            foreach (var f in Directory.GetFiles(_chars)) TryDelete(f);
            foreach (var f in Directory.GetFiles(_voices)) TryDelete(f);
            _voiceCache.Clear();
            WebBridge.SyncFs();
        }

        public void SaveVoice(string id, float[] samples, int rate)
        {
            File.WriteAllBytes(Path.Combine(_voices, id + ".wav"), WavCodec.Encode(samples, rate));
            ForgetVoice(id);
            WebBridge.SyncFs();
        }

        public bool HasVoice(string id) => File.Exists(Path.Combine(_voices, id + ".wav"));

        /// <summary>読みの声（なければ null）。gain は せっていの「こえの おおきさ」。一度よんだら、おぼえておく</summary>
        public AudioClip LoadVoice(string id, float gain = 1f)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string key = id + "@" + gain.ToString("0.00");
            if (_voiceCache.TryGetValue(key, out var c) && c != null) return c;
            string p = Path.Combine(_voices, id + ".wav");
            if (!File.Exists(p)) return null;
            try
            {
                var (samples, rate) = WavCodec.Decode(File.ReadAllBytes(p));
                if (samples.Length == 0) return null;
                samples = VoiceRecorder.WithGain(samples, gain);
                var clip = AudioClip.Create("voice_" + id, samples.Length, 1, rate, false);
                clip.SetData(samples, 0);
                _voiceCache[key] = clip;
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 声をよめませんでした: " + e.Message);
                return null;
            }
        }

        static void WriteAtomic(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static void TryDelete(string p)
        {
            try
            {
                if (File.Exists(p)) File.Delete(p);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] けせませんでした: " + e.Message);
            }
        }
    }

    /// <summary>16 bit モノラルの WAV</summary>
    public static class WavCodec
    {
        public static byte[] Encode(float[] samples, int rate)
        {
            int dataLen = samples.Length * 2;
            var b = new byte[44 + dataLen];
            void W4(int off, int v) { b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); b[off + 2] = (byte)(v >> 16); b[off + 3] = (byte)(v >> 24); }
            void W2(int off, int v) { b[off] = (byte)v; b[off + 1] = (byte)(v >> 8); }
            void S(int off, string s) { for (int i = 0; i < 4; i++) b[off + i] = (byte)s[i]; }
            S(0, "RIFF"); W4(4, 36 + dataLen); S(8, "WAVE");
            S(12, "fmt "); W4(16, 16); W2(20, 1); W2(22, 1); W4(24, rate); W4(28, rate * 2); W2(32, 2); W2(34, 16);
            S(36, "data"); W4(40, dataLen);
            for (int i = 0; i < samples.Length; i++)
            {
                int v = Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767);
                W2(44 + i * 2, v);
            }
            return b;
        }

        public static (float[] samples, int rate) Decode(byte[] b)
        {
            if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F') throw new FormatException("WAV ではありません");
            int R4(int off) => b[off] | (b[off + 1] << 8) | (b[off + 2] << 16) | (b[off + 3] << 24);
            int channels = b[22] | (b[23] << 8);
            int rate = R4(24);
            int bits = b[34] | (b[35] << 8);
            if (bits != 16) throw new FormatException("16 bit の WAV だけ よめます");
            // data チャンクをさがす
            int off = 12;
            while (off + 8 <= b.Length)
            {
                int len = R4(off + 4);
                if (b[off] == 'd' && b[off + 1] == 'a' && b[off + 2] == 't' && b[off + 3] == 'a')
                {
                    int n = Mathf.Min(len, b.Length - off - 8) / (2 * channels);
                    var s = new float[n];
                    for (int i = 0; i < n; i++)
                    {
                        short v = (short)(b[off + 8 + i * 2 * channels] | (b[off + 9 + i * 2 * channels] << 8));
                        s[i] = v / 32768f;
                    }
                    return (s, rate);
                }
                off += 8 + len;
            }
            throw new FormatException("WAV に data がありません");
        }
    }
}
