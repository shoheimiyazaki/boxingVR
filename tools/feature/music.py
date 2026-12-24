"""番組の音楽を合成する（素材を使わない。弦は Karplus–Strong、太鼓と鳴り物は減衰する正弦と雑音、持続音は倍音の足し合わせ）。

  py -3 tools/feature/music.py <出力のフォルダ> [曲名,...]

曲は区間の並びで書く（始まり → 盛り上がり → 山場 → 終わり）。音階は都節（D E♭ G A B♭）が基本。同じ種なので同じ曲になる。
"""
import sys
import wave

import numpy as np
from scipy.signal import butter, fftconvolve, lfilter, sosfilt

R = 48000
MIYAKO = [0, 1, 5, 7, 8]          # 都節
RITSU = [0, 2, 5, 7, 9]           # 律（明るい）
rng = np.random.default_rng(7)


def hz(root, scale, degree):
    octave, step = divmod(degree, len(scale))
    return 440.0 * 2 ** ((root - 69 + 12 * octave + scale[step]) / 12)


def band(x, low, high, order=2):
    return sosfilt(butter(order, [low, high], "bandpass", fs=R, output="sos"), x)


def low(x, cut, order=2):
    return sosfilt(butter(order, cut, "lowpass", fs=R, output="sos"), x)


def pluck(f, seconds, bright=0.5, damp=0.996, attack=0.0):
    """弦を弾く（Karplus–Strong）。attack は撥が皮を打つ音（三味線）。"""
    n, period = int(seconds * R), R / f
    size = int(period)
    burst = low(rng.uniform(-1, 1, size), 1500 + 9000 * bright, 1)
    burst -= burst.mean()
    x = np.zeros(n)
    x[:size] = burst
    a = np.zeros(size + 2)
    fraction = period - size
    a[0], a[size], a[size + 1] = 1.0, -damp * (1 - 0.5 * fraction), -damp * 0.5 * fraction
    a[size], a[size + 1] = -damp * (0.5 + 0.5 * (1 - fraction)) , -damp * (0.5 * fraction)
    y = lfilter([1.0], a, x)
    y = y / (np.abs(y).max() + 1e-9)
    if attack:
        t = np.arange(int(0.05 * R)) / R
        y[:t.size] += attack * band(rng.normal(size=t.size), 700, 3500) * np.exp(-t * 110)
    fade = min(n, int(0.03 * R))
    y[-fade:] *= np.linspace(1, 0, fade)
    return y


def taiko(f=62, seconds=1.4, hard=1.0):
    t = np.arange(int(seconds * R)) / R
    phase = 2 * np.pi * np.cumsum(f * (1 + 0.9 * hard * np.exp(-t * 28))) / R
    body = np.sin(phase) * np.exp(-t * 4.2) + 0.45 * np.sin(1.59 * phase) * np.exp(-t * 8) + 0.2 * np.sin(2.14 * phase) * np.exp(-t * 12)
    return np.tanh(1.5 * (body + hard * 0.5 * band(rng.normal(size=t.size), 200, 2600) * np.exp(-t * 60)))


def rim(seconds=0.12):
    t = np.arange(int(seconds * R)) / R
    return (np.sin(2 * np.pi * 820 * t) + 0.6 * np.sin(2 * np.pi * 1370 * t) + 0.5 * band(rng.normal(size=t.size), 1500, 6000)) * np.exp(-t * 70)


def shaker(seconds=0.09):
    t = np.arange(int(seconds * R)) / R
    return band(rng.normal(size=t.size), 5000, 14000) * np.exp(-t * 55)


def gong(seconds=7.0, f=98):
    t = np.arange(int(seconds * R)) / R
    return sum(a * np.sin(2 * np.pi * f * r * t + p) * np.exp(-t * d) for r, a, d, p in
               ((1, 1, .5, 0), (1.007, .7, .5, 1), (2.03, .5, .8, 2), (2.74, .45, 1.1, 0), (3.6, .3, 1.7, 1), (5.4, .2, 2.6, 2), (7.1, .12, 4, 0))) * (1 - np.exp(-t * 60))


def pad(f, seconds, cut=900, rise=1.2):
    t = np.arange(int(seconds * R)) / R
    x = sum(np.sin(2 * np.pi * f * k * d * t + k) / k ** 1.3 for k in range(1, 9) for d in (0.9972, 1.0, 1.0031))
    env = np.minimum(1, t / rise) * np.minimum(1, (seconds - t) / min(rise, seconds / 2))
    return low(x, cut) * env / 3


def flute(f, seconds):
    """尺八ふうの笛: 息の雑音と、遅れてかかる揺れ。"""
    t = np.arange(int(seconds * R)) / R
    sway = 0.012 * np.sin(2 * np.pi * 4.7 * t) * np.clip((t - 0.35) / 0.6, 0, 1)
    phase = 2 * np.pi * np.cumsum(f * (1 + sway - 0.05 * np.exp(-t * 14))) / R
    env = np.minimum(1, t / 0.09) * np.minimum(1, (seconds - t) / 0.18)
    tone = np.sin(phase) + 0.35 * np.sin(2 * phase) + 0.12 * np.sin(3 * phase)
    return env * (tone + 0.5 * band(rng.normal(size=t.size), f * 0.9, f * 3.2))


class Score:
    def __init__(self, bpm, seconds):
        self.beat, self.mix = 60 / bpm, np.zeros((int((seconds + 6) * R), 2))

    def add(self, beat, sound, gain, pan=0.0):
        self.add_at(beat * self.beat, sound, gain, pan)

    def add_at(self, second, sound, gain, pan=0.0):
        i = int(second * R)
        if i < 0 or i >= len(self.mix):
            return
        sound = sound[:len(self.mix) - i]
        self.mix[i:i + len(sound), 0] += sound * gain * np.cos((pan + 1) * np.pi / 4)
        self.mix[i:i + len(sound), 1] += sound * gain * np.sin((pan + 1) * np.pi / 4)

    def write(self, path, seconds, wet=0.2, room=2.2, fade=2.0, peak=0.8):
        n = int(room * R)
        t = np.arange(n) / R
        for c in range(2):
            tail = low(rng.normal(size=n), 5200) * np.exp(-t * 6.9 / room)
            self.mix[:, c] += wet * fftconvolve(self.mix[:, c], tail / np.sqrt((tail ** 2).sum()))[:len(self.mix)]
        x = self.mix[:int(seconds * R)]
        x = x / (np.percentile(np.abs(x), 99.9) + 1e-9) * peak
        x = np.tanh(x * 1.1) / np.tanh(1.1)
        k = int(fade * R)
        x[-k:] *= np.linspace(1, 0, k)[:, None] ** 1.5
        with wave.open(path, "wb") as w:
            w.setnchannels(2), w.setsampwidth(2), w.setframerate(R)
            w.writeframes((np.clip(x, -1, 1) * 32000).astype("<i2").tobytes())
        print(path, f"{seconds:.1f} s", flush=True)


def shami(s, beat, degree, gain=0.5, root=50, scale=MIYAKO, length=1.0, pan=-0.15):
    s.add(beat, pluck(hz(root, scale, degree), length, 0.75, 0.990, 0.5), gain, pan)


def koto(s, beat, degree, gain=0.4, root=62, scale=MIYAKO, length=2.6, pan=0.25):
    s.add(beat, pluck(hz(root, scale, degree), length, 0.45, 0.9965), gain, pan)


# 主題（題名と結びで戻ってくる 8 拍の節）: 拍, 音, 長さ
THEME = [(0, 5), (0.75, 6), (1.5, 5), (2, 3), (3, 4), (3.5, 3), (4, 2), (4.75, 3), (5.5, 1), (6, 0)]


def theme(s, at, gain=0.5, octave=0, root=50, scale=MIYAKO):
    for b, d in THEME:
        shami(s, at + b, d + 5 * octave, gain, root, scale, 1.3)


def title():
    """冒頭と題名: 静けさ → 太鼓が詰まっていく → 一打 → 主題。"""
    s = Score(96, 40)
    s.add(0, pad(hz(38, MIYAKO, 0), 26, 500, 3), .16)
    for b, d in ((0, 5), (3, 4), (6, 3), (10, 6), (12.5, 5), (16, 3), (18, 1), (20, 0)):
        koto(s, b, d, .34, length=4)
    at, gap = 20.0, 2.0
    while at < 31.4:
        s.add(at, taiko(66, 1.0, .5), .25 + .5 * (at - 20) / 12, (-.3, .3)[int(at * 4) % 2])
        gap = max(.25, gap * .84)
        at += gap
    s.add(32, taiko(48, 2.4, 1), 1.3)
    s.add(32, gong(8), .22)
    theme(s, 34, .62)
    theme(s, 42, .62)
    for bar in range(5):
        for b, g in ((0, .9), (1.5, .5), (2, .7), (3, .5), (3.5, .6)):
            s.add(34 + 4 * bar + b, taiko(58 if b == 0 else 78, 1.0, .8), g, .15 if b else 0)
        for k in range(8):
            s.add(34 + 4 * bar + k / 2, shaker(), .10 + .06 * (k % 2), .4)
    s.add(54, taiko(48, 2.4, 1), 1.2)
    s.add(54, gong(6), .18)
    return s, 39.0, .24


def tension(bpm=84, bars=20, root=38, seed=1):
    """見合い: 低い持続音・縁打ち・途切れ途切れの撥。語りの下に敷く。"""
    local = np.random.default_rng(seed)
    s = Score(bpm, bars * 4 * 60 / bpm)
    for k in range(0, bars, 4):
        s.add(k * 4, pad(hz(root, MIYAKO, (0, 1, 0, 3, 0)[k // 4 % 5]), 17 * s.beat, 420, 2), .20)
    for bar in range(bars):
        s.add(bar * 4, taiko(52, 1.6, .4), .38)
        s.add(bar * 4 + 2.5, taiko(70, .8, .3), .18, .25)
        for b in (1, 3) if bar % 2 else (1, 2.5, 3):
            s.add(bar * 4 + b, rim(), .055, -.35)
        for b in np.arange(0, 4, .5):
            if local.random() < .22 + .012 * bar:
                shami(s, bar * 4 + b, int(local.choice([0, 1, 2, 3, 4, 5])), .22, 50, length=.8)
        if bar % 4 == 2:
            koto(s, bar * 4, int(local.choice([3, 5, 6])), .22, length=4)
    return s, bars * 4 * s.beat, .28


def battle(bpm=138, bars=32, root=50, scale=MIYAKO, seed=3, heavy=1.0):
    """合戦: 太鼓の刻みと三味線の反復。8 小節ごとに厚くなり、4 小節の抜きを挟む。"""
    local = np.random.default_rng(seed)
    s = Score(bpm, bars * 4 * 60 / bpm)
    riff = [int(x) for x in local.choice([0, 0, 1, 2, 3, 3, 4, 5], 16)]
    riff[0], riff[8] = 0, 3
    for bar in range(bars):
        block, thin = bar // 8, bar % 16 in (12, 13)
        for b, g in ((0, 1), (.75, .5), (1.5, .65), (2, .85), (2.75, .45), (3.25, .5), (3.5, .7)):
            if not thin or b == 0:
                s.add(bar * 4 + b, taiko(54 if b in (0, 2) else 80, .9, .9), g * .62 * heavy, 0 if b in (0, 2) else (-.4, .4)[int(b * 4) % 2])
        for k in range(16):
            if block >= 1 and not thin:
                s.add(bar * 4 + k / 4, shaker(), .05 + .05 * (k % 4 == 2), .45)
            if block >= 0 and (k % 2 == 0 or local.random() < .3):
                shami(s, bar * 4 + k / 4, riff[(k + (bar % 2) * 8) % 16] + (5 if block >= 2 and k % 8 == 0 else 0), .30, root, scale, .45)
        s.add(bar * 4, pluck(hz(root - 12, scale, (0, 0, 3, 1)[bar // 2 % 4]), 1.8, .3, .995), .42)
        if block >= 2 and bar % 2 == 0:
            s.add(bar * 4, flute(hz(root + 24, scale, int(local.choice([0, 2, 3, 5]))), 3.2 * s.beat), .085, .2)
        if bar % 8 == 7:
            for k in range(8):
                s.add(bar * 4 + 2 + k / 4, taiko(90 - 4 * k, .5, 1), .3 + .06 * k, (-.5, .5)[k % 2])
        if bar % 8 == 0:
            s.add(bar * 4, gong(4, 130), .07)
    s.add(bars * 4, taiko(46, 2.4, 1), 1.2)
    s.add(bars * 4, gong(5), .16)
    return s, bars * 4 * s.beat + 3.5, .17


def comic(bpm=112, bars=24):
    """とぼけた回（レストラン）: 律の音階・跳ねる撥・木の音。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    tune = [0, 2, 3, 2, 5, 3, 2, 0, 1, 3, 4, 3, 6, 5, 3, 1]
    for bar in range(bars):
        for k in range(4):
            shami(s, bar * 4 + k, tune[(bar * 4 + k) % 16], .34, 57, RITSU, .5)
            if (bar + k) % 3:
                shami(s, bar * 4 + k + .67, tune[(bar * 4 + k + 1) % 16], .20, 57, RITSU, .4)
            s.add(bar * 4 + k, pluck(hz(45, RITSU, (0, 3, 0, 2)[k]), .5, .25, .990), .42)
            s.add(bar * 4 + k + (.67 if k % 2 else .33), rim(), .07, .4)
        if bar % 4 == 3:
            koto(s, bar * 4 + 2, 5, .3, 69, RITSU, 2)
            koto(s, bar * 4 + 2.67, 6, .3, 69, RITSU, 2)
        s.add(bar * 4, taiko(72, .6, .4), .32)
        s.add(bar * 4 + 2, taiko(92, .5, .4), .20)
    return s, bars * 4 * s.beat, .14


def eerie(bpm=66, bars=14):
    """人でないもの: ずれた低音・遠い笛・不規則な打音。"""
    local = np.random.default_rng(11)
    s = Score(bpm, bars * 4 * 60 / bpm)
    for k in range(0, bars, 2):
        f = hz(33, MIYAKO, (0, 1, 0, 4)[k // 2 % 4])
        s.add(k * 4, pad(f, 9 * s.beat, 350, 2), .22)
        s.add(k * 4, pad(f * 1.0595, 9 * s.beat, 260, 3), .09, .5)
        s.add(k * 4 + 3, flute(hz(74, MIYAKO, int(local.choice([0, 1, 4]))), 4.5 * s.beat), .06, -.5)
    for bar in range(bars):
        for b in local.choice(np.arange(0, 4, .25), 3, replace=False):
            s.add(bar * 4 + b, rim(), .06, local.uniform(-.8, .8))
        s.add(bar * 4, taiko(42, 2.2, .3), .55)
        s.add(bar * 4 + .4, taiko(42, 2.2, .2), .35)
    return s, bars * 4 * s.beat, .34


def ending(bpm=80, bars=20):
    """結び: 主題を箏でゆっくり、だんだん重ね、最後に一打。"""
    s = Score(bpm, bars * 4 * 60 / bpm + 4)
    for k in range(0, bars, 4):
        s.add(k * 4, pad(hz(38, RITSU, (0, 3, 1, 0, 0)[k // 4 % 5]), 17 * s.beat, 700, 2.5), .20)
    for rep in range(bars // 2 - 1):
        for b, d in THEME:
            koto(s, rep * 8 + b, d, .30, 62, RITSU, 3)
            if rep >= 4:
                koto(s, rep * 8 + b, d + 5, .14, 62, RITSU, 2.4, -.35)
        if rep >= 2:
            for b, g in ((0, .55), (4, .4), (6.5, .22), (7, .3)):
                s.add(rep * 8 + b, taiko(56, 1.6, .5), g)
        if rep >= 3 and rep % 2:
            s.add(rep * 8, flute(hz(74, RITSU, 3), 6 * s.beat), .07)
    s.add(bars * 4 - 8, taiko(46, 3, .9), 1.1)
    s.add(bars * 4 - 8, gong(8), .22)
    koto(s, bars * 4 - 8, 0, .4, 62, RITSU, 5)
    return s, bars * 4 * s.beat, .30


def rain(seconds=52, trains=((2, 12), (30, 45))):
    """雨の駅の環境音: 雨の地の音・屋根のしずく・電車が近くにいる間の低い響き。"""
    s = Score(60, seconds)
    t = np.arange(int(seconds * R)) / R
    swell = 1 + .18 * np.sin(2 * np.pi * t / 11) + .1 * np.sin(2 * np.pi * t / 4.3 + 1)
    for pan in (-.8, .8):
        s.add(0, (band(rng.normal(size=t.size), 900, 9000, 1) * .5 + band(rng.normal(size=t.size), 250, 900, 1) * .3) * swell, .10, pan)
    for at in np.sort(rng.uniform(0, seconds - 1, int(seconds * 14))):
        u = np.arange(int(.05 * R)) / R
        s.add(at, np.sin(2 * np.pi * rng.uniform(1200, 3800) * u * (1 + 3 * u)) * np.exp(-u * rng.uniform(80, 160)), rng.uniform(.01, .05), rng.uniform(-.9, .9))
    for a, b in trains:
        u = np.arange(int((b - a) * R)) / R
        env = np.minimum(1, u / 3) * np.minimum(1, (b - a - u) / 3)
        s.add(a, (low(rng.normal(size=u.size), 110) * 2.2 + band(rng.normal(size=u.size), 180, 520) * .25) * env, .3)
        for k in np.arange(0, b - a - 1, 1.25):  # 継ぎ目の音
            for d in (0, .16):
                v = np.arange(int(.12 * R)) / R
                s.add(a + k + d, band(rng.normal(size=v.size), 120, 900) * np.exp(-v * 40), .3 * float(np.interp(k, [0, 3, b - a - 3, b - a], [0, 1, 1, 0])))
    return s, seconds - 1, .12


def heart(at_rate, seconds):
    """心音（ドクン）を、分あたりの速さ at_rate(秒) で並べる。"""
    s = Score(60, seconds)
    t = .3
    while t < seconds - .6:
        u = np.arange(int(.34 * R)) / R
        for d, f, g in ((0, 48, .9), (.27 * (60 / at_rate(t)) ** .5 * .9, 62, .55)):
            s.add_at(t + d, np.sin(2 * np.pi * np.cumsum(f * (1 + .7 * np.exp(-u * 40))) / R) * np.exp(-u * 15), g)
        t += 60 / at_rate(t)
    return s, seconds, .05


def dread(seconds=74, root=29, seed=4, bright=0.0):
    """暗がり: 半音ずれた低い唸りがゆっくり近づき離れ、遠くで金属が鳴る。旋律は無い。"""
    local = np.random.default_rng(seed)
    s = Score(60, seconds)
    for k in range(int(seconds // 9) + 1):
        f = hz(root, MIYAKO, int(local.choice([0, 0, 1, 3])))
        for ratio, g, p in ((1, .26, 0), (1.0595, .13, .6), (1.498, .07, -.6), (.5, .22, 0)):
            s.add_at(k * 9 + local.uniform(0, 2), pad(f * ratio, 13, 240 + 160 * local.random() + 300 * bright, 4.5), g, p)
    for at in np.arange(5, seconds - 9, 11.5) + local.uniform(-2, 2, len(np.arange(5, seconds - 9, 11.5))):
        g = gong(7, float(local.choice([233, 311, 415, 147])))
        s.add_at(at, (g[::-1] * np.linspace(0, 1, g.size) ** 2), .035, local.uniform(-.9, .9))  # 逆向きの金属音（ふくらんで切れる）
    t = np.arange(int(seconds * R)) / R
    s.add(0, band(rng.normal(size=t.size), 120, 420) * (1 + .7 * np.sin(2 * np.pi * t / 7.3)) * .03, 1)
    return s, seconds, .55


def chase(seconds=44, seed=8):
    """追われる: 速い低い脈と、上へずり上がる弦の束。"""
    s, _, _ = dread(seconds, 31, seed, .6)
    for k in np.arange(0, seconds - 1, .375):
        s.add_at(k, taiko(44, .5, .5), .42 if int(k / .375) % 4 == 0 else .22)
    for a in np.arange(2, seconds - 8, 10):
        u = np.arange(int(8 * R)) / R
        x = sum(np.sin(2 * np.pi * np.cumsum(f * 2 ** (u / 8 * .8) * (1 + .006 * np.sin(2 * np.pi * (5 + i) * u))) / R) for i, f in enumerate((311, 330, 349, 370, 392)))
        s.add_at(a, x * (u / 8) ** 2, .028)
    return s, seconds, .4


def tape(seconds=60):
    """記録装置の地の音: 雑音・50 Hz の唸り・たまの途切れ。"""
    s = Score(60, seconds)
    t = np.arange(int(seconds * R)) / R
    x = band(rng.normal(size=t.size), 2500, 9000, 1) * .05 + .05 * np.sin(2 * np.pi * 50 * t) + .025 * np.sin(2 * np.pi * 150 * t)
    for at in rng.uniform(1, seconds - 1, int(seconds / 5)):
        i = int(at * R)
        x[i:i + int(.05 * R)] += band(rng.normal(size=int(.05 * R)), 500, 6000) * .5
    s.add(0, x, 1)
    return s, seconds, .02


def rewind(bpm=72, bars=16, seed=5, drive=False):
    """時間をさかのぼる: 逆再生した箏（ふくらんで切れる）と、秒を刻む木の音。"""
    local = np.random.default_rng(seed)
    s = Score(bpm, bars * 4 * 60 / bpm)
    line = [7, 5, 4, 2, 3, 1, 0, 2]
    for bar in range(bars):
        s.add(bar * 4, pad(hz(38, MIYAKO, (0, 0, 3, 1)[bar // 2 % 4]), 4.4 * s.beat, 520, 1.2), .15)
        for b in range(4):
            s.add(bar * 4 + b, rim(), .13 if b % 2 == 0 else .08, .3 if b % 2 else -.3)
        for j in range(4 if bar % 4 != 3 else 2):
            note = pluck(hz(62, MIYAKO, line[(bar * 4 + j) % 8] + (5 if bar % 8 >= 4 and j % 2 else 0)), 1.9 * s.beat, .5, .9975)
            s.add(bar * 4 + j - .9, note[::-1], .22, local.uniform(-.5, .5))
        if drive:
            for b in (0, 1.5, 2.5):
                s.add(bar * 4 + b, taiko(52, .9, .4), .5)
            for b in np.arange(0, 4, .5):
                s.add(bar * 4 + b, shaker(), .1, .5)
    return s, bars * 4 * s.beat, .34


CUES = {
    "heart_slow": lambda: heart(lambda t: 76, 60), "heart_fast": lambda: heart(lambda t: 104 + 50 * min(1, t / 25), 60),
    "dread": dread, "dread2": lambda: dread(80, 26, 21), "dread3": lambda: dread(70, 33, 33, .3), "chase": chase, "tape": tape,
    "rewind": rewind, "rewind2": lambda: rewind(88, 20, 9, True), "rewind3": lambda: rewind(60, 14, 12),
    "rain": rain,
    "title": title, "tension": tension, "tension2": lambda: tension(76, 18, 36, 5), "battle": battle,
    "battle2": lambda: battle(150, 36, 52, MIYAKO, 9, 1.1), "battle3": lambda: battle(126, 32, 48, MIYAKO, 21, 1.2),
    "comic": comic, "eerie": eerie, "ending": ending,
}

if __name__ == "__main__":
    for name in sys.argv[2].split(",") if len(sys.argv) > 2 else CUES:
        rng = np.random.default_rng(7)
        score, seconds, wet = CUES[name]()
        score.write(f"{sys.argv[1]}/{name}.wav", seconds, wet)
