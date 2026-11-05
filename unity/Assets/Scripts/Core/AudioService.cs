using UnityEngine;

namespace Mojimoji
{
    /// <summary>BGM（2 つの音源でクロスフェード）・効果音・声</summary>
    public sealed class AudioService : MonoBehaviour
    {
        MojiAssets _assets;
        AudioSource[] _bgm;
        int _bgmIndex;
        AudioSource[] _se;
        int _seNext;
        AudioSource _voice;
        string _bgmName;
        float _fadeT = 1f;
        float _duck = 1f;
        float _duckTarget = 1f;
        float _voiceCooldown;

        public bool BgmOn = true;
        public bool SeOn = true;
        public const float BgmVolume = 0.42f;

        public string CurrentBgm => _bgmName;
        /// <summary>今の BGM の再生位置（秒）。ダンスの拍に合わせるのに使う</summary>
        public float BgmTime => _bgm != null && _bgm[_bgmIndex].isPlaying ? _bgm[_bgmIndex].time : Time.time;
        public bool VoiceBusy => _voice != null && _voice.isPlaying;

        public void Init(MojiAssets assets)
        {
            _assets = assets;
            _bgm = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                _bgm[i] = gameObject.AddComponent<AudioSource>();
                _bgm[i].loop = true;
                _bgm[i].playOnAwake = false;
                _bgm[i].volume = 0f;
            }
            _se = new AudioSource[6];
            for (int i = 0; i < _se.Length; i++)
            {
                _se[i] = gameObject.AddComponent<AudioSource>();
                _se[i].playOnAwake = false;
            }
            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
        }

        public void PlayBgm(string name)
        {
            if (_bgm == null || name == _bgmName) return;
            _bgmName = name;
            var clip = _assets != null ? _assets.Clip(name) : null;
            _bgmIndex = 1 - _bgmIndex;
            var src = _bgm[_bgmIndex];
            src.clip = clip;
            src.volume = 0f;
            if (clip != null) src.Play();
            _fadeT = 0f;
        }

        public void PlaySe(string name, float pitch = 1f, float volume = 1f)
        {
            if (!SeOn || _se == null || _assets == null) return;
            var clip = _assets.Clip(name);
            if (clip == null) return;
            var src = _se[_seNext];
            _seNext = (_seNext + 1) % _se.Length;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }

        /// <summary>声（読みの録音）。かさならないように、前の声がおわってから</summary>
        public bool PlayVoice(AudioClip clip, float pitch = 1f, bool force = false)
        {
            if (clip == null || _voice == null) return false;
            if (!force && (_voice.isPlaying || _voiceCooldown > 0f)) return false;
            _voice.Stop();
            _voice.clip = clip;
            _voice.pitch = pitch;
            _voice.volume = 1f;
            _voice.Play();
            _voiceCooldown = 0.4f;
            return true;
        }

        /// <summary>読み上げ（ブラウザ）。声と同じく、かさならないように</summary>
        public bool Speak(string text, float pitch = 1.25f, bool force = false)
        {
            if (!force && (_voice.isPlaying || _voiceCooldown > 0f)) return false;
            WebBridge.Speak(text, pitch, 0.9f);
            _voiceCooldown = 1.2f;
            return true;
        }

        public void StopVoice()
        {
            if (_voice != null) _voice.Stop();
        }

        /// <summary>録音のあいだは、BGM を小さく</summary>
        public void Duck(bool on) => _duckTarget = on ? 0.15f : 1f;

        void Update()
        {
            if (_bgm == null) return;
            _voiceCooldown -= Time.unscaledDeltaTime;
            _fadeT = Mathf.Min(1f, _fadeT + Time.unscaledDeltaTime / 1.2f);
            float ducking = _voice != null && _voice.isPlaying ? 0.45f : 1f;
            _duck = Mathf.MoveTowards(_duck, _duckTarget * ducking, Time.unscaledDeltaTime * 2f);
            float vol = BgmOn ? BgmVolume * _duck : 0f;
            _bgm[_bgmIndex].volume = vol * _fadeT;
            var other = _bgm[1 - _bgmIndex];
            other.volume = vol * (1f - _fadeT);
            if (_fadeT >= 1f && other.isPlaying) other.Stop();
        }
    }
}
