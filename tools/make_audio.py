"""
もじもじ牧場の BGM・効果音を、numpy で合成して unity/Assets/Audio に書き出す。

  python tools/make_audio.py            # すべて
  python tools/make_audio.py se         # 効果音だけ
  python tools/make_audio.py bgm        # BGM だけ

音はすべてこのスクリプトで作る（外の素材は使わない）。22050 Hz・モノラル・16 bit の WAV。
BGM はループさせるので、長さを拍にそろえ、終わりの音が頭につながるように、のこった響きを頭にたたみこむ。
"""
import math
import os
import sys
import wave

import numpy as np

SR = 22050
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, ".."))
OUT = os.path.join(ROOT, "unity", "Assets", "Audio")

# ダンスの BGM の速さ（Unity のダンスの振り付けも、この速さに合わせる：DanceParty.Bpm）
DANCE_BPM = 124
DANCE_BARS = 16
RANCH_BPM = 108
WRITE_BPM = 84
BEACH_BPM = 96
FOREST_BPM = 92
SNOW_BPM = 88
SPACE_BPM = 76


# ---------------------------------------------------------------------------
# 基本の部品
# ---------------------------------------------------------------------------
def note_hz(n):
    """MIDI ノート番号 -> 周波数"""
    return 440.0 * 2.0 ** ((n - 69) / 12.0)


def t_axis(dur):
    return np.arange(int(SR * dur)) / SR


def env_ad(n, attack, decay_tau):
    """立ち上がり attack 秒、そのあと decay_tau 秒で 1/e に減る"""
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / max(decay_tau, 1e-4))


def fade_tail(x, dur=0.01):
    n = min(len(x), int(SR * dur))
    if n > 0:
        x[-n:] *= np.linspace(1, 0, n)
    return x


def marimba(freq, dur=0.6, vel=1.0):
    t = t_axis(dur)
    x = np.sin(2 * math.pi * freq * t) * env_ad(len(t), 0.002, 0.22)
    x += 0.35 * np.sin(2 * math.pi * freq * 4.0 * t) * env_ad(len(t), 0.001, 0.035)
    x += 0.12 * np.sin(2 * math.pi * freq * 9.9 * t) * env_ad(len(t), 0.001, 0.012)
    return fade_tail(x * vel)


def music_box(freq, dur=1.4, vel=1.0):
    t = t_axis(dur)
    x = np.sin(2 * math.pi * freq * t) * env_ad(len(t), 0.002, 0.55)
    x += 0.4 * np.sin(2 * math.pi * freq * 2.0 * t) * env_ad(len(t), 0.002, 0.25)
    x += 0.18 * np.sin(2 * math.pi * freq * 5.4 * t) * env_ad(len(t), 0.001, 0.06)
    return fade_tail(x * vel)


def pluck_bass(freq, dur=0.45, vel=1.0):
    t = t_axis(dur)
    ph = 2 * math.pi * freq * t
    x = (np.sin(ph) + 0.3 * np.sin(2 * ph) + 0.12 * np.sin(3 * ph)) * env_ad(len(t), 0.004, 0.16)
    return fade_tail(x * vel)


def pad(freqs, dur, vel=1.0):
    t = t_axis(dur)
    x = np.zeros_like(t)
    for f in freqs:
        for det in (-0.004, 0.004):
            ph = 2 * math.pi * f * (1 + det) * t
            x += np.sin(ph) + 0.25 * np.sin(2 * ph)
    x /= max(1, len(freqs) * 2)
    a = np.clip(t / 0.25, 0, 1) * np.clip((dur - t) / 0.3, 0, 1)
    return x * a * vel


def noise_burst(dur, tau, vel=1.0, seed=0, hp=0.0):
    rng = np.random.default_rng(seed)
    n = int(SR * dur)
    x = rng.standard_normal(n)
    if hp > 0:
        # 1 次のハイパス（高い音だけのこす）
        y = np.empty_like(x)
        prev_x = prev_y = 0.0
        a = hp
        for i in range(n):
            prev_y = a * (prev_y + x[i] - prev_x)
            prev_x = x[i]
            y[i] = prev_y
        x = y
    return fade_tail(x * env_ad(n, 0.001, tau) * vel)


def kick(vel=1.0):
    t = t_axis(0.3)
    f = 50 + 110 * np.exp(-t / 0.03)
    ph = 2 * math.pi * np.cumsum(f) / SR
    return fade_tail(np.sin(ph) * env_ad(len(t), 0.001, 0.09) * vel)


def clap(vel=1.0, seed=3):
    x = noise_burst(0.18, 0.04, vel, seed, hp=0.82)
    return x


def woodblock(freq=1200, vel=1.0):
    t = t_axis(0.12)
    return fade_tail(np.sin(2 * math.pi * freq * t) * env_ad(len(t), 0.0005, 0.018) * vel)


def steel_drum(freq, dur=0.8, vel=1.0):
    """スチールパン（うみべ のメロディ）"""
    t = t_axis(dur)
    n = len(t)
    x = np.sin(2 * math.pi * freq * t) * env_ad(n, 0.003, 0.32)
    x += 0.45 * np.sin(2 * math.pi * freq * 2.0 * t) * env_ad(n, 0.002, 0.14)
    x += 0.22 * np.sin(2 * math.pi * freq * 3.01 * t) * env_ad(n, 0.001, 0.06)
    x += 0.12 * np.sin(2 * math.pi * freq * 1.5 * t) * env_ad(n, 0.004, 0.09)
    return fade_tail(x * vel)


def uke(freq, dur=0.5, vel=1.0):
    """ウクレレの 1 本の弦"""
    t = t_axis(dur)
    x = np.zeros_like(t)
    for h in range(1, 6):
        x += np.sin(2 * math.pi * freq * h * t) * env_ad(len(t), 0.002, 0.28 / math.sqrt(h)) / h ** 1.3
    return fade_tail(x * vel)


def strum(freqs, down=True, vel=1.0, dur=0.5):
    """和音を じゃらん と ならす（弦ごとに すこし ずらす）"""
    order = freqs if down else list(reversed(freqs))
    out = np.zeros(int(SR * (dur + 0.06)))
    for i, f in enumerate(order):
        x = uke(f, dur, vel * (1.0 if i == 0 else 0.8))
        k = int(SR * 0.012 * i)
        m = min(len(x), len(out) - k)
        out[k:k + m] += x[:m]
    return out


def harp(freq, dur=1.3, vel=1.0):
    """ハープ（もり の アルペジオ）"""
    t = t_axis(dur)
    ph = 2 * math.pi * freq * t
    x = (np.sin(ph) + 0.28 * np.sin(2 * ph) + 0.08 * np.sin(3 * ph)) * env_ad(len(t), 0.002, 0.5)
    return fade_tail(x * vel)


def flute(freq, dur, vel=1.0, seed=0):
    """やわらかい 笛（ビブラートと 息の音）"""
    t = t_axis(dur)
    vib = 1.0 + 0.006 * np.sin(2 * math.pi * 5.2 * t) * np.clip((t - 0.15) / 0.3, 0, 1)
    ph = 2 * math.pi * np.cumsum(freq * vib) / SR
    x = np.sin(ph) + 0.18 * np.sin(2 * ph) + 0.05 * np.sin(3 * ph)
    rng = np.random.default_rng(seed)
    breath = np.convolve(rng.standard_normal(len(t)), np.ones(6) / 6, "same") * 0.05
    a = np.clip(t / 0.07, 0, 1) * np.clip((dur - t) / 0.14, 0, 1)
    return (x + breath) * a * vel


def bird(vel=1.0):
    """小鳥の さえずり（ピピッ）"""
    out = np.zeros(int(SR * 0.42))
    for k, (f0, f1) in enumerate(((2600, 3900), (2900, 4300), (2500, 3600))):
        t = t_axis(0.075)
        f = f0 + (f1 - f0) * (t / 0.075) ** 0.6
        ph = 2 * math.pi * np.cumsum(f) / SR
        x = np.sin(ph) * np.sin(np.pi * t / 0.075) ** 2
        i = int(SR * 0.12 * k)
        out[i:i + len(x)] += x
    return out * vel


def ocean(dur, swell_sec, seed=0, vel=1.0):
    """波の音（ひくい ざあ… が swell_sec ごとに 寄せては かえす）"""
    rng = np.random.default_rng(seed)
    n = int(round(SR * dur))
    x = rng.standard_normal(n)
    for k in (24, 12):
        x = np.convolve(x, np.ones(k) / k, "same")
    t = np.arange(n) / SR
    env = (0.5 - 0.5 * np.cos(2 * math.pi * t / swell_sec)) ** 1.5
    return x / (np.max(np.abs(x)) + 1e-9) * env * vel


def jingle(vel=1.0, seed=0):
    """そりの すず（シャン）"""
    rng = np.random.default_rng(seed)
    t = t_axis(0.35)
    x = np.zeros_like(t)
    for k in range(5):
        f = 2400 * (1.0 + 0.37 * k) * (1.0 + rng.uniform(-0.02, 0.02))
        x += np.sin(2 * math.pi * f * t + rng.uniform(0, 6)) * env_ad(len(t), 0.001, 0.05 + 0.02 * k) / (1 + k * 0.4)
    x += noise_burst(0.35, 0.04, 0.5, seed=seed + 1, hp=0.9)[: len(t)]
    return fade_tail(x * vel * 0.4)


def bell(freq, dur=2.2, vel=1.0):
    """やわらかい ベル（うちゅう の きらきら。ゆっくり 消える）"""
    t = t_axis(dur)
    x = np.sin(2 * math.pi * freq * t) * env_ad(len(t), 0.004, 0.9)
    x += 0.3 * np.sin(2 * math.pi * freq * 2.76 * t) * env_ad(len(t), 0.002, 0.3)
    x += 0.12 * np.sin(2 * math.pi * freq * 5.4 * t) * env_ad(len(t), 0.001, 0.08)
    return fade_tail(x * vel)


def warm_pad(freqs, dur, vel=1.0, rate=0.25):
    """ゆっくり ゆれる パッド（うちゅう）"""
    t = t_axis(dur)
    x = np.zeros_like(t)
    for i, f in enumerate(freqs):
        for det in (-0.006, 0.0, 0.006):
            ph = 2 * math.pi * f * (1 + det) * t
            x += np.sin(ph + 0.4 * np.sin(2 * math.pi * rate * t + i))
    x /= max(1, len(freqs) * 3)
    a = np.clip(t / 0.6, 0, 1) * np.clip((dur - t) / 0.6, 0, 1)
    return x * a * vel


def mix_into(buf, x, at_sec, gain=1.0):
    """buf の at_sec 秒の所に x を足す。はみ出た分は、ループするように頭にたたみこむ"""
    i = int(round(at_sec * SR))
    n = len(buf)
    i %= n
    end = i + len(x)
    if end <= n:
        buf[i:end] += x * gain
    else:
        first = n - i
        buf[i:] += x[:first] * gain
        rest = x[first:] * gain
        # 長い響きでも、何周ぶんでもたたみこむ
        while len(rest) > 0:
            m = min(n, len(rest))
            buf[:m] += rest[:m]
            rest = rest[m:]


def mix_once(buf, x, at_sec, gain=1.0):
    """ループしない音（効果音）用：はみ出た分は捨てる"""
    i = int(round(at_sec * SR))
    end = min(len(buf), i + len(x))
    if i < len(buf):
        buf[i:end] += x[: end - i] * gain


def normalize(x, peak=0.85):
    m = float(np.max(np.abs(x))) if len(x) else 0.0
    if m < 1e-9:
        return x
    return x * (peak / m)


def soft_clip(x):
    return np.tanh(x * 1.1) / math.tanh(1.1)


def write_wav(path, x):
    x = np.clip(x, -1.0, 1.0)
    data = (x * 32767.0).astype("<i2").tobytes()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data)
    print(f"wrote {os.path.relpath(path, ROOT)} ({len(x) / SR:.2f}s)")


# ---------------------------------------------------------------------------
# 和音と、メロディ
# ---------------------------------------------------------------------------
C, D, E, F, G, A, B = 60, 62, 64, 65, 67, 69, 71
CHORDS = {
    "C": (48, [C, E, G]),
    "Am": (45, [A - 12, C, E]),
    "F": (41, [F - 12, A - 12, C]),
    "G": (43, [G - 12, B - 12, D]),
    "Dm": (50, [D, F, A]),
    "Em": (52, [E, G, B]),
    "Bb": (46, [58 - 12, D, F]),
}


def ranch_bgm():
    """牧場：ゆったり楽しいマリンバと、はじくベース、ウッドブロック"""
    bpm = RANCH_BPM
    beat = 60.0 / bpm
    prog = ["C", "Am", "F", "G", "C", "Am", "Dm", "G", "F", "G", "Em", "Am", "F", "G", "C", "C"]
    bars = len(prog)
    buf = np.zeros(int(round(SR * beat * 4 * bars)))
    # メロディ（1 小節 8 分音符 8 つ。0 は休み）。ドレミの 5 音でかわいく
    mel = [
        [E + 12, 0, G + 12, E + 12, D + 12, 0, C + 12, 0],
        [C + 12, 0, E + 12, 0, A, 0, 0, 0],
        [A, C + 12, F + 12, 0, E + 12, D + 12, C + 12, 0],
        [D + 12, 0, B, 0, G, 0, 0, 0],
        [E + 12, 0, G + 12, E + 12, A + 12, 0, G + 12, 0],
        [E + 12, D + 12, C + 12, 0, A, 0, 0, 0],
        [D + 12, 0, F + 12, 0, A + 12, G + 12, F + 12, 0],
        [E + 12, 0, D + 12, 0, B, 0, G, 0],
        [A, 0, C + 12, 0, F + 12, 0, E + 12, 0],
        [D + 12, 0, B, 0, D + 12, 0, G + 12, 0],
        [G + 12, 0, E + 12, 0, B, 0, E + 12, 0],
        [C + 12, 0, A, 0, E + 12, 0, 0, 0],
        [F + 12, E + 12, F + 12, A + 12, G + 12, 0, F + 12, 0],
        [E + 12, 0, D + 12, 0, B, 0, D + 12, 0],
        [C + 12, 0, E + 12, 0, G + 12, 0, E + 12, 0],
        [C + 12, 0, 0, 0, G, 0, C + 12, 0],
    ]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        mix_into(buf, pad([note_hz(n) for n in tri], beat * 4 + 0.2, 0.18), t0)
        for k, step in enumerate((0, 1.5, 2, 3.5)):
            mix_into(buf, pluck_bass(note_hz(root + (7 if k == 2 else 0)), 0.4, 0.55), t0 + step * beat)
        for k in range(8):
            n = mel[b][k]
            if n:
                mix_into(buf, marimba(note_hz(n), 0.55, 0.5), t0 + k * beat * 0.5)
        for k in range(4):
            mix_into(buf, woodblock(1500 if k % 2 == 0 else 1150, 0.12), t0 + k * beat + beat * 0.5)
        # 2 拍目と 4 拍目の、うすいシェイカー
        for k in (1, 3):
            mix_into(buf, noise_burst(0.08, 0.02, 0.06, seed=b * 7 + k, hp=0.9), t0 + k * beat)
    return soft_clip(normalize(buf, 0.8)) * 0.85


def write_bgm():
    """書く画面：しずかなオルゴール"""
    bpm = WRITE_BPM
    beat = 60.0 / bpm
    prog = ["F", "C", "Dm", "Bb", "F", "C", "Bb", "C"]
    buf = np.zeros(int(round(SR * beat * 4 * len(prog))))
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        arp = [tri[0] + 12, tri[1] + 12, tri[2] + 12, tri[1] + 12, tri[0] + 24, tri[2] + 12, tri[1] + 12, tri[2] + 12]
        for k, n in enumerate(arp):
            mix_into(buf, music_box(note_hz(n), 1.4, 0.35 if k % 2 else 0.45), t0 + k * beat * 0.5)
        mix_into(buf, music_box(note_hz(root), 2.0, 0.3), t0)
        mix_into(buf, pad([note_hz(n) for n in tri], beat * 4 + 0.2, 0.08), t0)
    return soft_clip(normalize(buf, 0.75)) * 0.8


def dance_bgm():
    """ダンス：はずむキック・手びょうし・明るいマリンバ（速さは DANCE_BPM）"""
    bpm = DANCE_BPM
    beat = 60.0 / bpm
    prog = ["C", "G", "Am", "F"] * (DANCE_BARS // 4)
    buf = np.zeros(int(round(SR * beat * 4 * len(prog))))
    hook = [G + 12, E + 12, G + 12, A + 12, G + 12, E + 12, C + 12, D + 12]
    hook2 = [E + 12, D + 12, C + 12, D + 12, E + 12, G + 12, E + 12, 0]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        for k in range(4):
            mix_into(buf, kick(0.9), t0 + k * beat)
            mix_into(buf, pluck_bass(note_hz(root + 12 if k % 2 else root), 0.25, 0.6), t0 + k * beat + beat * 0.5)
        for k in (1, 3):
            mix_into(buf, clap(0.45, seed=b * 4 + k), t0 + k * beat)
        for k in range(8):
            mix_into(buf, noise_burst(0.05, 0.012, 0.08, seed=100 + b * 8 + k, hp=0.92), t0 + k * beat * 0.5)
        line = hook if (b // 4) % 2 == 0 else hook2
        for k, n in enumerate(line):
            if n:
                mix_into(buf, marimba(note_hz(n), 0.4, 0.55), t0 + k * beat * 0.5)
        mix_into(buf, pad([note_hz(n) for n in tri], beat * 4 + 0.1, 0.12), t0)
    return soft_clip(normalize(buf, 0.85)) * 0.88


def beach_bgm():
    """うみべ：ウクレレの じゃらん と スチールパン、うしろで 波の音"""
    bpm = BEACH_BPM
    beat = 60.0 / bpm
    prog = ["C", "F", "G", "C", "Am", "F", "G", "G", "C", "F", "G", "C", "Am", "F", "G", "C"]
    buf = np.zeros(int(round(SR * beat * 4 * len(prog))))
    mel = [
        [G, 0, C + 12, 0, E + 12, 0, D + 12, C + 12],
        [A, 0, C + 12, 0, F + 12, 0, E + 12, 0],
        [D + 12, 0, B, 0, G, 0, A, B],
        [C + 12, 0, 0, 0, G, 0, 0, 0],
        [E + 12, 0, E + 12, D + 12, C + 12, 0, A, 0],
        [C + 12, 0, A, 0, F, 0, A, C + 12],
        [D + 12, 0, D + 12, 0, B, 0, G, 0],
        [D + 12, 0, 0, 0, B, 0, D + 12, 0],
        [E + 12, 0, G + 12, 0, E + 12, 0, C + 12, 0],
        [F + 12, 0, E + 12, 0, C + 12, 0, A, 0],
        [B, 0, D + 12, 0, G + 12, 0, F + 12, 0],
        [E + 12, 0, 0, 0, C + 12, 0, 0, 0],
        [A, C + 12, E + 12, 0, A + 12, 0, G + 12, 0],
        [F + 12, 0, E + 12, 0, C + 12, 0, A, 0],
        [G, 0, A, 0, B, 0, D + 12, 0],
        [C + 12, 0, 0, 0, 0, 0, 0, 0],
    ]
    # ウクレレの きざみ（拍, 下ろす？）：D - D U - U D U
    pattern = [(0, True), (1, True), (1.5, False), (2.5, False), (3, True), (3.5, False)]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        chord = [note_hz(n) for n in sorted(tri + [tri[0] + 12])]
        for step, down in pattern:
            mix_into(buf, strum(chord, down, 0.32 if down else 0.22, 0.45), t0 + step * beat)
        for k, step in enumerate((0, 2, 3.5)):
            mix_into(buf, pluck_bass(note_hz(root + (7 if k == 1 else 0)), 0.42, 0.5), t0 + step * beat)
        for k in range(8):
            n = mel[b][k]
            if n:
                mix_into(buf, steel_drum(note_hz(n), 0.8, 0.5), t0 + k * beat * 0.5)
        for k in (1, 3):
            mix_into(buf, noise_burst(0.07, 0.02, 0.05, seed=200 + b * 4 + k, hp=0.9), t0 + k * beat + beat * 0.5)
    buf += ocean(len(buf) / SR, beat * 8, seed=5, vel=0.08)
    return soft_clip(normalize(buf, 0.8)) * 0.85


def forest_bgm():
    """もり：3 拍子。ハープの アルペジオ と 笛、ときどき 小鳥"""
    bpm = FOREST_BPM
    beat = 60.0 / bpm
    Bb = 70
    prog = ["F", "Dm", "Bb", "C", "F", "Am", "Bb", "C", "F", "Dm", "Bb", "C", "Dm", "Bb", "C", "F"]
    buf = np.zeros(int(round(SR * beat * 3 * len(prog))))
    # 笛のメロディ（拍, 長さ（拍）, 音）
    mel = [
        [(0, 2, A), (2, 1, C + 12)],
        [(0, 2, D + 12), (2, 1, C + 12)],
        [(0, 2, D + 12), (2, 1, Bb)],
        [(0, 3, C + 12)],
        [(0, 1, A), (1, 1, Bb), (2, 1, C + 12)],
        [(0, 2, E + 12), (2, 1, C + 12)],
        [(0, 1, D + 12), (1, 1, C + 12), (2, 1, Bb)],
        [(0, 3, G)],
        [(0, 2, F + 12), (2, 1, E + 12)],
        [(0, 2, D + 12), (2, 1, A)],
        [(0, 1, Bb), (1, 1, D + 12), (2, 1, F + 12)],
        [(0, 2, E + 12), (2, 1, C + 12)],
        [(0, 2, D + 12), (2, 1, F + 12)],
        [(0, 1, D + 12), (1, 1, C + 12), (2, 1, Bb)],
        [(0, 2, G), (2, 1, E + 12)],
        [(0, 3, F + 12)],
    ]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 3 * beat
        mix_into(buf, pluck_bass(note_hz(root), 0.9, 0.45), t0)
        arp = [tri[0] + 12, tri[1] + 12, tri[2] + 12, tri[0] + 24, tri[2] + 12, tri[1] + 12]
        for k, n in enumerate(arp):
            mix_into(buf, harp(note_hz(n), 1.3, 0.3 if k else 0.38), t0 + k * beat * 0.5)
        mix_into(buf, pad([note_hz(n) for n in tri], beat * 3 + 0.2, 0.07), t0)
        for at, ln, n in mel[b]:
            mix_into(buf, flute(note_hz(n), ln * beat * 0.95, 0.42, seed=b * 5 + at), t0 + at * beat)
        if b in (2, 6, 11, 14):
            mix_into(buf, bird(0.1), t0 + beat * 1.5)
    return soft_clip(normalize(buf, 0.78)) * 0.58


def snow_bgm():
    """ゆきやま：オルゴールの メロディ と そりの すず、はじく ベース"""
    bpm = SNOW_BPM
    beat = 60.0 / bpm
    prog = ["C", "Am", "F", "G", "C", "Em", "F", "G", "Am", "Em", "F", "C", "Dm", "G", "C", "C"]
    buf = np.zeros(int(round(SR * beat * 4 * len(prog))))
    # オルゴールの メロディ（拍, 音）
    mel = [
        [(0, E + 12), (1, G + 12), (2, C + 24), (3, G + 12)],
        [(0, A + 12), (2, E + 12)],
        [(0, F + 12), (1, A + 12), (2, C + 24), (3, A + 12)],
        [(0, G + 12), (1.5, B + 12), (3, D + 24)],
        [(0, C + 24), (1, E + 24), (2, D + 24), (3, C + 24)],
        [(0, B + 12), (2, G + 12)],
        [(0, A + 12), (1, C + 24), (2, F + 24), (3, E + 24)],
        [(0, D + 24), (2, B + 12)],
        [(0, C + 24), (1, A + 12), (2, E + 12), (3, A + 12)],
        [(0, B + 12), (1, G + 12), (2, E + 12)],
        [(0, A + 12), (1, C + 24), (2, F + 24)],
        [(0, E + 24), (2, C + 24)],
        [(0, D + 24), (1, F + 24), (2, A + 24), (3, F + 24)],
        [(0, D + 24), (1.5, B + 12), (3, G + 12)],
        [(0, C + 24), (2, G + 12)],
        [(0, C + 24)],
    ]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        mix_into(buf, pluck_bass(note_hz(root), 0.7, 0.5), t0)
        mix_into(buf, pluck_bass(note_hz(root + 7), 0.5, 0.32), t0 + 2 * beat)
        mix_into(buf, pad([note_hz(n) for n in tri], beat * 4 + 0.2, 0.08), t0)
        for k in range(4):
            mix_into(buf, music_box(note_hz(tri[k % 3] + 12), 0.9, 0.16), t0 + (k + 0.5) * beat)
        for at, n in mel[b]:
            mix_into(buf, music_box(note_hz(n), 1.6, 0.5), t0 + at * beat)
        for k in (1, 3):
            mix_into(buf, jingle(0.55 if k == 1 else 0.4, seed=b * 4 + k), t0 + k * beat)
        if b % 4 == 3:
            mix_into(buf, jingle(0.3, seed=99 + b), t0 + 3.5 * beat)
    return soft_clip(normalize(buf, 0.78)) * 0.87


def space_bgm():
    """うちゅう：ゆっくり ゆれる パッド と、きらきらの ベル、ひくい ベース"""
    bpm = SPACE_BPM
    beat = 60.0 / bpm
    Bb_ = 70
    prog = ["F", "Am", "Bb", "C", "F", "Am", "Bb", "Bb", "Dm", "C", "Bb", "F", "Dm", "C", "Bb", "C"]
    buf = np.zeros(int(round(SR * beat * 4 * len(prog))))
    rng = np.random.default_rng(5)
    penta = [F + 12, G + 12, A + 12, C + 24, D + 24, F + 24, G + 24]
    mel = [
        [(0, 2, A + 12), (2, 2, C + 24)],
        [(0, 3, E + 12), (3, 1, G + 12)],
        [(0, 2, F + 12), (2, 2, D + 24)],
        [(0, 4, C + 24)],
        [(0, 2, A + 12), (2, 1, C + 24), (3, 1, F + 24)],
        [(0, 3, E + 24), (3, 1, C + 24)],
        [(0, 2, D + 24), (2, 2, F + 24)],
        [(0, 4, D + 24)],
        [(0, 2, F + 24), (2, 2, D + 24)],
        [(0, 2, E + 24), (2, 2, C + 24)],
        [(0, 2, D + 24), (2, 2, Bb_ + 12)],
        [(0, 4, A + 12)],
        [(0, 2, F + 12), (2, 2, A + 12)],
        [(0, 2, G + 12), (2, 2, C + 24)],
        [(0, 2, D + 24), (2, 2, F + 24)],
        [(0, 4, E + 24)],
    ]
    for b, name in enumerate(prog):
        root, tri = CHORDS[name]
        t0 = b * 4 * beat
        mix_into(buf, pluck_bass(note_hz(root - 12), 1.6, 0.55), t0)
        mix_into(buf, pluck_bass(note_hz(root - 12), 0.9, 0.3), t0 + 2.5 * beat)
        mix_into(buf, warm_pad([note_hz(n) for n in tri] + [note_hz(tri[0] + 12)], beat * 4 + 0.6, 0.16), t0)
        # ゆっくりの アルペジオ
        arp = [tri[0] + 12, tri[2] + 12, tri[1] + 24, tri[2] + 12]
        for k, n in enumerate(arp):
            mix_into(buf, bell(note_hz(n), 1.8, 0.16), t0 + k * beat)
        for at, ln, n in mel[b]:
            mix_into(buf, bell(note_hz(n), max(2.0, ln * beat), 0.42), t0 + at * beat)
        # ときどき 高い きらきら
        for k in range(2):
            if rng.random() < 0.6:
                n = penta[int(rng.integers(len(penta)))] + 12
                mix_into(buf, bell(note_hz(n), 1.2, 0.12), t0 + (rng.integers(8) * 0.5) * beat)
    return soft_clip(normalize(buf, 0.78)) * 0.95


# ---------------------------------------------------------------------------
# 効果音
# ---------------------------------------------------------------------------
def sweep(f0, f1, dur, tau=None, shape=1.0, harmonics=(1.0,)):
    t = t_axis(dur)
    k = (t / dur) ** shape
    f = f0 * (f1 / f0) ** k
    ph = 2 * math.pi * np.cumsum(f) / SR
    x = np.zeros_like(t)
    for i, h in enumerate(harmonics):
        x += h * np.sin(ph * (i + 1))
    e = env_ad(len(t), 0.003, tau if tau else dur * 0.5)
    return fade_tail(x * e)


def se_tap():
    return normalize(marimba(note_hz(84), 0.18, 1.0), 0.6)


def se_select():
    buf = np.zeros(int(SR * 0.35))
    mix_once(buf, marimba(note_hz(79), 0.3), 0.0)
    mix_once(buf, marimba(note_hz(84), 0.3), 0.07)
    return normalize(buf, 0.65)


def se_pop():
    return normalize(sweep(420, 1300, 0.16, 0.06, 0.6, (1.0, 0.25)), 0.75)


def se_success():
    buf = np.zeros(int(SR * 1.6))
    for i, n in enumerate((C + 12, E + 12, G + 12, C + 24)):
        mix_once(buf, marimba(note_hz(n), 0.6, 0.9), i * 0.11)
        mix_once(buf, music_box(note_hz(n + 12), 1.0, 0.35), i * 0.11)
    mix_once(buf, pad([note_hz(C + 12), note_hz(E + 12), note_hz(G + 12)], 1.1, 0.5), 0.44)
    return soft_clip(normalize(buf, 0.85))


def se_tryagain():
    buf = np.zeros(int(SR * 0.8))
    mix_once(buf, music_box(note_hz(A + 12), 0.6, 0.8), 0.0)
    mix_once(buf, music_box(note_hz(F + 12), 0.7, 0.8), 0.18)
    return normalize(buf, 0.6)


def se_erase():
    x = noise_burst(0.16, 0.06, 1.0, seed=11, hp=0.6)
    return normalize(x, 0.35)


def se_undo():
    return normalize(sweep(900, 520, 0.14, 0.07, 1.0, (1.0, 0.3)), 0.55)


def se_redo():
    return normalize(sweep(520, 900, 0.14, 0.07, 1.0, (1.0, 0.3)), 0.55)


def se_clear():
    n = int(SR * 0.45)
    rng = np.random.default_rng(5)
    x = rng.standard_normal(n)
    t = np.arange(n) / SR
    # だんだん高い音になる「シュワッ」
    y = np.zeros(n)
    a = 0.0
    for i in range(n):
        c = 0.15 + 0.8 * (t[i] / 0.45)
        a += c * (x[i] - a)
        y[i] = x[i] - a
    y *= np.sin(np.pi * np.clip(t / 0.45, 0, 1)) ** 1.5
    return normalize(y, 0.4)


def se_sparkle():
    buf = np.zeros(int(SR * 1.0))
    rng = np.random.default_rng(7)
    for i in range(9):
        n = rng.choice([C + 24, E + 24, G + 24, A + 24, C + 36])
        mix_once(buf, music_box(note_hz(n), 0.5, 0.5 + 0.5 * rng.random()), i * 0.06 + rng.random() * 0.02)
    return normalize(buf, 0.6)


def se_boing():
    t = t_axis(0.42)
    f = 180 + 260 * (1 - np.exp(-t / 0.08)) + 30 * np.sin(2 * math.pi * 14 * t) * np.exp(-t / 0.2)
    ph = 2 * math.pi * np.cumsum(f) / SR
    return normalize(fade_tail(np.sin(ph) * env_ad(len(t), 0.003, 0.15)), 0.6)


def se_hop():
    return normalize(sweep(300, 620, 0.09, 0.04, 0.8), 0.35)


def se_merge():
    buf = np.zeros(int(SR * 1.8))
    for i in range(14):
        n = [C, E, G, B, D + 12, E + 12, G + 12][i % 7] + 12 * (i // 7) + 12
        mix_once(buf, music_box(note_hz(n), 0.8, 0.5), i * 0.07)
    mix_once(buf, sweep(200, 1600, 1.0, 0.5, 1.4, (1.0, 0.4, 0.2)) * 0.4, 0.0)
    mix_once(buf, se_success() * 0.7, 0.95)
    return soft_clip(normalize(buf, 0.85))


def se_greet():
    buf = np.zeros(int(SR * 0.4))
    mix_once(buf, sweep(700, 1400, 0.1, 0.05), 0.0)
    mix_once(buf, sweep(900, 1800, 0.1, 0.05), 0.13)
    return normalize(buf, 0.5)


def se_rec_start():
    buf = np.zeros(int(SR * 0.35))
    mix_once(buf, marimba(note_hz(72), 0.25), 0)
    mix_once(buf, marimba(note_hz(79), 0.25), 0.09)
    return normalize(buf, 0.6)


def se_rec_stop():
    buf = np.zeros(int(SR * 0.35))
    mix_once(buf, marimba(note_hz(79), 0.25), 0)
    mix_once(buf, marimba(note_hz(72), 0.25), 0.09)
    return normalize(buf, 0.6)


def se_munch():
    buf = np.zeros(int(SR * 0.5))
    for i in range(3):
        mix_once(buf, noise_burst(0.07, 0.02, 1.0, seed=20 + i, hp=0.5), i * 0.14)
    return normalize(buf, 0.45)


def se_lock():
    buf = np.zeros(int(SR * 0.3))
    mix_once(buf, woodblock(500, 1.0), 0)
    mix_once(buf, woodblock(380, 0.8), 0.06)
    return normalize(buf, 0.55)


def se_snore():
    t = t_axis(1.2)
    f = 90 + 20 * np.sin(2 * math.pi * 0.8 * t)
    ph = 2 * math.pi * np.cumsum(f) / SR
    rng = np.random.default_rng(9)
    x = (np.sin(ph) * 0.5 + rng.standard_normal(len(t)) * 0.2) * np.sin(np.pi * t / 1.2) ** 2
    return normalize(x, 0.25)


SE = {
    "se_tap": se_tap, "se_select": se_select, "se_pop": se_pop, "se_success": se_success, "se_tryagain": se_tryagain,
    "se_erase": se_erase, "se_undo": se_undo, "se_redo": se_redo, "se_clear": se_clear, "se_sparkle": se_sparkle,
    "se_boing": se_boing, "se_hop": se_hop, "se_merge": se_merge, "se_greet": se_greet, "se_rec_start": se_rec_start,
    "se_rec_stop": se_rec_stop, "se_munch": se_munch, "se_lock": se_lock, "se_snore": se_snore,
}
BGM = {"bgm_ranch": ranch_bgm, "bgm_write": write_bgm, "bgm_dance": dance_bgm, "bgm_beach": beach_bgm, "bgm_forest": forest_bgm,
       "bgm_snow": snow_bgm, "bgm_space": space_bgm}


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    what = argv[0] if argv else "all"
    if what in ("all", "se"):
        for name, fn in SE.items():
            write_wav(os.path.join(OUT, name + ".wav"), fn())
    if what in ("all", "bgm"):
        for name, fn in BGM.items():
            write_wav(os.path.join(OUT, name + ".wav"), fn())


if __name__ == "__main__":
    main()
