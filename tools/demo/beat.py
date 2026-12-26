# Лоуфай-бит для ролика, целиком посчитан здесь: чужих записей и сэмплов нет.
# python beat.py <куда.wav> <секунд>. Нужны numpy и imageio-ffmpeg.
import subprocess, sys, wave
import numpy as np
import imageio_ffmpeg

SR, BPM = 44100, 76
STEP = 60 / BPM / 4                # шестнадцатая
SWING = 0.32                       # чётные шестнадцатые опаздывают на треть своей длины
rng = np.random.default_rng(7)

hz = lambda n: 440 * 2 ** ((n - 69) / 12)
line = lambda sec: np.arange(int(sec * SR)) / SR

def put(mix, t, s, left=1.0, right=1.0):
    a = int(t * SR); s = s[:max(0, mix.shape[1] - a)]
    mix[0, a:a + len(s)] += s * left; mix[1, a:a + len(s)] += s * right

def band(s, low, high):
    """Плавный полосовой фильтр через спектр."""
    f = np.fft.rfftfreq(len(s), 1 / SR); k = 1 / np.sqrt(1 + (f / high) ** 6)
    if low: k = k * (f / low) ** 3 / np.sqrt(1 + (f / low) ** 6)
    return np.fft.irfft(np.fft.rfft(s) * k, len(s))

def keys(note, sec, force):
    """Электропиано: синус, который качает другой синус, и звон в начале."""
    t = line(sec + 0.6); f = hz(note)
    ring = np.sin(2 * np.pi * 14 * f * t) * np.exp(-t * 22) * 0.10
    body = np.sin(2 * np.pi * f * t + (1.7 * force * np.exp(-t * 2.6) + 0.25) * np.sin(2 * np.pi * f * t) + ring)
    env = np.minimum(1, t / 0.006) * np.exp(-t * 0.95) * np.clip((sec + 0.6 - t) / 0.6, 0, 1)
    return body * env * force

def bass(note, sec):
    t = line(sec); f = hz(note)
    return (np.sin(2 * np.pi * f * t) + 0.25 * np.sin(4 * np.pi * f * t)) * np.minimum(1, t / 0.012) * np.clip((sec - t) / 0.08, 0, 1) * np.exp(-t * 0.7)

def kick():
    t = line(0.34); return np.sin(2 * np.pi * (46 * t + 75 * (1 - np.exp(-t * 32)) / 32)) * np.exp(-t * 11)

def snare():
    t = line(0.26); n = band(rng.standard_normal(len(t)), 500, 5200)
    return 0.55 * n * np.exp(-t * 19) + 0.45 * np.sin(2 * np.pi * 185 * t) * np.exp(-t * 26)

def hat(open_=False):
    t = line(0.22 if open_ else 0.06); return band(rng.standard_normal(len(t)), 6000, 11000) * np.exp(-t * (16 if open_ else 70))

# Dm9, G13, Cmaj9, Am9 и ещё раз с подходом через E7. Бас отдельно.
CHORDS = [(38, (53, 57, 60, 64)), (43, (53, 57, 59, 64)), (36, (52, 55, 59, 62)), (33, (52, 55, 59, 60)),
          (38, (53, 57, 60, 64)), (43, (53, 59, 64, 69)), (36, (52, 55, 59, 62)), (40, (52, 56, 62, 67))]
# Мелодия: такт, шестнадцатая, нота, длина в шестнадцатых.
TUNE = [(0, 6, 76, 3), (0, 10, 74, 2), (0, 12, 72, 6), (1, 7, 71, 2), (1, 10, 74, 6), (2, 4, 79, 3), (2, 8, 76, 3), (2, 11, 74, 8),
        (4, 6, 76, 2), (4, 8, 77, 2), (4, 10, 76, 2), (4, 12, 72, 6), (5, 6, 69, 3), (5, 10, 71, 6), (6, 4, 67, 3), (6, 8, 74, 8), (7, 8, 71, 3), (7, 11, 68, 5)]

def beat(seconds):
    bar = 16 * STEP; bars = int(np.ceil(seconds / bar)) + 1; size = int((bars * bar + 2) * SR)
    music, drums = np.zeros((2, size)), np.zeros((2, size)); duck = np.ones(size)
    at = lambda b, s: b * bar + s * STEP + (SWING * STEP if s % 2 else 0)
    k, sn, h, o = kick(), snare(), hat(), hat(True)
    for b in range(bars):
        root, notes = CHORDS[b % 8]; calm = b < 2 or b >= bars - 3   # вступление и конец без ударных
        for i, n in enumerate(notes):
            pan = 0.25 * (i / 3 - 0.5)
            put(music, at(b, 0) + i * 0.014 + rng.uniform(0, 0.008), keys(n, 9 * STEP, 0.62) * 0.20, 1 - pan, 1 + pan)
            put(music, at(b, 10) + i * 0.010 + rng.uniform(0, 0.008), keys(n, 5 * STEP, 0.42) * 0.17, 1 - pan, 1 + pan)
        for s, n, d in ((0, root, 6), (7, root, 2), (10, root + 7 if root < 40 else root, 4)):
            if b: put(music, at(b, s), bass(n, d * STEP) * 0.17)
        if b >= 4 and b < bars - 1:
            for tb, s, n, d in TUNE:
                if tb == b % 8 and not (b // 8 % 2 and s == 10): put(music, at(b, s) + rng.uniform(0, 0.012), keys(n, d * STEP, 0.5) * 0.17, 0.85, 1.15)
        if calm: continue
        for s in (0, 7, 10) if b % 2 else (0, 10):
            t = at(b, s); put(drums, t, k * 0.50); a = int(t * SR); d = line(0.22); duck[a:a + len(d)] = np.minimum(duck[a:a + len(d)], 1 - 0.38 * np.exp(-d * 14))
        for s in (4, 12): put(drums, at(b, s) + 0.012, sn * 0.62)
        if b % 4 == 3: put(drums, at(b, 15), sn * 0.2)
        for s in range(0, 16, 2): put(drums, at(b, s) + rng.uniform(0, 0.006), h * rng.uniform(0.28, 0.44), 0.8, 1.1)
        for s in (3, 11): put(drums, at(b, s), h * 0.18, 0.8, 1.1)
        if b % 2: put(drums, at(b, 14), o * 0.2, 0.8, 1.1)
    mix = music * duck + drums
    # Пластинка: ровный шорох и редкие щелчки.
    hiss = band(rng.standard_normal(size), 700, 6500) * 0.0045; mix += hiss
    for p in rng.integers(0, size - 200, int(size / SR * 7)): put(mix, p / SR, band(rng.standard_normal(200), 1200, 7000) * np.exp(-np.arange(200) / 22) * rng.uniform(0.01, 0.05), rng.uniform(0.5, 1), rng.uniform(0.5, 1))
    # Плёнка плывёт: скорость гуляет на доли процента.
    t = np.arange(size); wow = t + SR * (0.0009 * np.sin(2 * np.pi * 0.55 * t / SR) + 0.00012 * np.sin(2 * np.pi * 5.3 * t / SR))
    mix = np.stack([np.interp(wow, t, band(c, 30, 9500)) for c in mix]); mix = np.tanh(1.5 * mix)
    n = int(seconds * SR); mix = mix[:, :n]
    end = min(n, int(3.0 * SR)); mix[:, -end:] *= np.cos(np.linspace(0, np.pi / 2, end)) ** 1.5; mix[:, :2000] *= np.linspace(0, 1, 2000)
    return mix / np.abs(mix).max() * 0.85

if __name__ == '__main__':
    out, seconds = sys.argv[1], float(sys.argv[2]); s = (beat(seconds).T * 32767).astype('<i2')
    raw = out + '.dry.wav'
    with wave.open(raw, 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(s.tobytes())
    # Немного комнаты и ровная громкость.
    subprocess.run([imageio_ffmpeg.get_ffmpeg_exe(), '-loglevel', 'error', '-y', '-i', raw, '-af', 'aecho=0.9:0.5:43|71|113:0.16|0.11|0.07,loudnorm=I=-18:TP=-2:LRA=9', '-ar', str(SR), out], check=True)
    import os; os.remove(raw)
