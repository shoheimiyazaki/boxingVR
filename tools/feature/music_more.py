"""番組ごとの音楽（すべて合成。music.py の楽器に、マリンバ・鉄琴・低い弦・ウッドベース・ブラシを足す）。
  py -3 tools/feature/music_more.py <出力のフォルダ> [曲名,...]
"""
import sys

import numpy as np

import music as M
from music import R, Score, band, flute, gong, hz, low, pad, pluck, rim, shaker, taiko

LYDIAN = [0, 2, 4, 6, 7, 9, 11]
DORIAN = [0, 2, 3, 5, 7, 9, 10]
MINOR = [0, 2, 3, 5, 7, 8, 10]
MAJOR = [0, 2, 4, 5, 7, 9, 11]


def T(seconds):
    return np.arange(int(seconds * R)) / R


def marimba(f, seconds=1.0):
    t = T(seconds)
    return (np.sin(2 * np.pi * f * t) * np.exp(-t * 6) + .35 * np.sin(2 * np.pi * 3.93 * f * t) * np.exp(-t * 16) + .12 * np.sin(2 * np.pi * 9.2 * f * t) * np.exp(-t * 40)) * (1 - np.exp(-t * 900))


def vibes(f, seconds=3.0):
    t = T(seconds)
    return (np.sin(2 * np.pi * f * t) + .3 * np.sin(2 * np.pi * 4 * f * t) * np.exp(-t * 5)) * np.exp(-t * 1.5) * (1 + .25 * np.sin(2 * np.pi * 5.2 * t)) * (1 - np.exp(-t * 500))


def bass(f, seconds=.7):
    x = pluck(f, seconds + .3, .12, .996)
    t = np.arange(x.size) / R
    return low(x, 700) * np.exp(-t * 1.6) + .5 * np.sin(2 * np.pi * f * t) * np.exp(-t * 4)


def brush(seconds=.28, hard=1.0):
    t = T(seconds)
    return band(M.rng.normal(size=t.size), 2500, 9500) * np.sin(np.pi * np.minimum(1, t / seconds) ** .5) ** 2 * hard


def strings(f, seconds, cut=1500, bite=.05):
    """低い弦の合奏: のこぎり波を少しずつずらして重ね、弓の立ち上がりを付ける。"""
    t = T(seconds)
    x = sum(2 * ((f * d * t + k * .37) % 1) - 1 for k, d in enumerate((.996, .999, 1.0, 1.002, 1.005)))
    return low(x, cut) * np.minimum(1, t / bite) * np.minimum(1, (seconds - t) / min(.12, seconds / 2)) / 5


def bell(f, seconds=5.0):
    t = T(seconds)
    return sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t * d) for r, a, d in ((1, 1, .9), (2.0, .5, 1.3), (2.99, .3, 2.0), (4.1, .16, 3.4))) * (1 - np.exp(-t * 300))


def chord(s, beat, root, scale, degrees, beats, gain, cut=900, rise=1.4):
    for i, d in enumerate(degrees):
        s.add(beat, pad(hz(root, scale, d), beats * s.beat + 1.0, cut, rise), gain, (i - 1) * .35)


# ---- 自然番組 ----

def wild_open(bpm=66, bars=20):
    """夜明けの広い和音。鐘と笛がゆっくり重なる。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    local = np.random.default_rng(4)
    for k in range(0, bars, 2):
        chord(s, k * 4, 41, LYDIAN, ((0, 4, 9), (1, 5, 8), (-2, 4, 8), (0, 4, 9))[k // 2 % 4], 8, .17)
        s.add(k * 4, pad(hz(29, LYDIAN, (0, 1, -2, 0)[k // 2 % 4]), 8 * s.beat + 1, 260, 1.5), .30)
        for b in (0, 1.5, 3, 5, 6.5):
            s.add(k * 4 + b, bell(hz(77, LYDIAN, int(local.choice([0, 2, 4, 5, 7])))), .035 + .004 * k, local.uniform(-.7, .7))
        if k >= 6:
            for b, d, n in ((0, 4, 2.5), (3, 5, 1), (4, 2, 3.5)):
                s.add(k * 4 + b, flute(hz(65, LYDIAN, d + (k // 2 % 3)), n * s.beat), .055, .2)
        if k >= 10:
            s.add(k * 4, taiko(44, 2.4, .3), .55)
            s.add(k * 4 + 7, taiko(56, 1.6, .3), .3)
    return s, bars * 4 * s.beat, .36


def wild_walk(bpm=116, bars=28):
    """脚の行進: 六つずつの刻みのマリンバ。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    tune = [0, 4, 2, 5, 4, 2]
    for bar in range(bars):
        root = (0, 0, 3, 1)[bar // 2 % 4]
        for k in range(12):
            d = tune[k % 6] + root + (7 if k >= 6 and bar % 4 == 3 else 0)
            s.add(bar * 4 + k / 3, marimba(hz(57, DORIAN, d)), .30 if k % 3 == 0 else .17, -.35 + .06 * k)
        for b in (0, 2):
            s.add(bar * 4 + b, bass(hz(33, DORIAN, root), .5), .55)
        s.add(bar * 4 + 2.67, bass(hz(33, DORIAN, root + 4), .3), .3)
        if bar >= 4:
            for k in range(12):
                s.add(bar * 4 + k / 3, shaker(), .035 + .035 * (k % 3 == 0), .4)
        if bar >= 8 and bar % 4 in (0, 1):
            for b, d in ((0, 7), (1.33, 9), (2, 8), (3.33, 5)):
                s.add(bar * 4 + b, vibes(hz(57, DORIAN, d + root), 1.6), .12, .3)
        if bar >= 12:
            s.add(bar * 4, taiko(60, 1, .4), .35)
            s.add(bar * 4 + 2, rim(), .10, -.3)
    return s, bars * 4 * s.beat, .20


def wild_hunt(bpm=128, bars=36, root=38, seed=5):
    """狩り: 低い弦の刻みが、8 小節ごとに詰まっていく。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    local = np.random.default_rng(seed)
    for bar in range(bars):
        block, d = min(3, bar // 8), (0, 0, 5, 1)[bar // 2 % 4]
        step = 1.0 if block == 0 else .5
        for b in np.arange(0, 4, step):
            s.add(bar * 4 + b, strings(hz(root, MINOR, d), step * s.beat * .82, 800 + 350 * block, .012), .42 if b % 2 == 0 else .28, -.2)
        if block >= 1:
            for b in (.75, 2.75, 3.5):
                s.add(bar * 4 + b, strings(hz(root + 12, MINOR, d + 4), .3 * s.beat, 1600, .01), .2, .3)
        if block >= 1:
            for b, g in ((0, .8), (1.5, .45), (2.5, .5), (3.25, .35)):
                s.add(bar * 4 + b, taiko(50 if b == 0 else 74, 1.1, .7), g, 0 if b == 0 else .3)
        if block >= 2 and bar % 4 == 0:
            chord(s, bar * 4, root + 12, MINOR, (d, d + 2, d + 4), 14, .10, 1500, .8)
        if block >= 2:
            for b in local.choice(np.arange(0, 4, .25), 5, replace=False):
                s.add(bar * 4 + b, rim(), .05, local.uniform(-.7, .7))
        if bar % 8 == 7:
            for k in range(8):
                s.add(bar * 4 + 2 + k / 4, taiko(84 - 3 * k, .6, 1), .25 + .06 * k, (-.4, .4)[k % 2])
    s.add(bars * 4, taiko(44, 2.6, 1), 1.2)
    return s, bars * 4 * s.beat + 3, .20


def wild_elegy(bpm=58, bars=18):
    """静かな一節: 笛ひとつ、遅れて弦。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    line = [(0, 4, 3), (3, 5, 1), (4, 2, 3.5), (8, 1, 2), (10, 2, 2), (12, 0, 3.5)]
    for k in range(0, bars, 4):
        for i, d in enumerate((0, 5, 3, 4)):
            chord(s, (k + i) * 4, 38, MINOR, (d, d + 2, d + 4), 4, .11 + .012 * k, 700, 1.2)
        for b, d, n in line:
            s.add(k * 4 + b, flute(hz(62, MINOR, d + (2 if k % 8 else 0)), n * s.beat), .10, .1)
            if k >= 8:
                s.add(k * 4 + b, strings(hz(50, MINOR, d), n * s.beat, 1100, .3), .16, -.3)
        s.add(k * 4, taiko(42, 2.6, .2), .3)
    return s, bars * 4 * s.beat, .38


# ---- 推理もの ----

def noir(bpm=92, bars=32, root=36, lead=True, seed=2, drums=True):
    """夜の店のジャズ: 歩くベース・ブラシ・鉄琴。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    local = np.random.default_rng(seed)
    walk = [(0, 2, 4, 5), (6, 4, 2, 1), (3, 5, 7, 5), (4, 3, 2, 1)]
    for bar in range(bars):
        w = walk[bar % 4]
        for k in range(4):
            s.add(bar * 4 + k + (.02 if k % 2 else 0), bass(hz(root, DORIAN, w[k]), .62), .62)
        if drums:
            for b, g in ((0, .10), (1, .20), (1.67, .10), (2, .10), (3, .20), (3.67, .11)):
                s.add(bar * 4 + b, brush(.24), g, .3)
        if bar % 2 == 0:
            for i, d in enumerate((w[0] + 2, w[0] + 6, w[0] + 8)):
                s.add(bar * 4 + .67, vibes(hz(root + 24, DORIAN, d), 3.4), .10, -.3 + .3 * i)
        if lead and bar >= 4 and bar % 4 != 3:
            b = 0.0
            while b < 4:
                n = float(local.choice([.67, 1, 1.33, 2]))
                if local.random() < .68:
                    s.add(bar * 4 + b, vibes(hz(root + 24, DORIAN, int(local.integers(5, 13))), 1.8), .15, .2)
                b += n
    return s, bars * 4 * s.beat, .22


def clock(bpm=60, bars=16):
    """やり直しの時間: 時計の刻みと、逆さに膨らむ和音。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    for bar in range(bars):
        for k in range(8):
            s.add(bar * 4 + k / 2, rim(.05), .10 if k % 2 == 0 else .05, (-.3, .3)[k % 2])
        if bar % 2 == 0:
            x = pad(hz(36, MINOR, (0, 5, 3, 4)[bar // 2 % 4]), 8 * s.beat, 520, 6.5)
            s.add(bar * 4, x, .30)
            s.add(bar * 4, pad(hz(60, MINOR, (4, 2, 7, 6)[bar // 2 % 4]), 8 * s.beat, 1500, 6.5), .08, .4)
        if bar >= 4 and bar % 2:
            s.add(bar * 4 + 2, vibes(hz(72, MINOR, (4, 2, 7, 5)[bar // 2 % 4]), 3), .10, -.4)
    return s, bars * 4 * s.beat, .32


# ---- 負けた方が進む大会 ----

def march(bpm=104, bars=28):
    """小さな町の大会: とぼけた行進。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    tune = [(0, 4), (1, 4), (1.5, 5), (2, 4), (3, 2), (4, 1), (5, 2), (6, 0), (7, None)]
    for bar in range(0, bars, 2):
        d0 = (0, 3, 4, 0)[bar // 2 % 4]
        for b, d in tune:
            if d is not None and bar >= 2:
                s.add(bar * 4 + b, marimba(hz(69, MAJOR, d + d0)), .30, -.2)
                if bar >= 10:
                    s.add(bar * 4 + b, flute(hz(69, MAJOR, d + d0 + 2), .45), .05, .3)
        for k in range(8):
            s.add(bar * 4 + k, bass(hz(41, MAJOR, d0 + (0, 4)[k % 2]), .35), .5)
            s.add(bar * 4 + k + .5, marimba(hz(57, MAJOR, d0 + 2), .3), .16, .25)
            s.add(bar * 4 + k + .5, marimba(hz(57, MAJOR, d0 + 4), .3), .16, .35)
            s.add(bar * 4 + k, brush(.12), .10 if k % 2 else .05, .4)
        s.add(bar * 4, taiko(70, .7, .3), .35)
        s.add(bar * 4 + 4, taiko(70, .7, .3), .30)
        s.add(bar * 4 + 7.5, rim(), .12)
    return s, bars * 4 * s.beat, .14


def alone(bpm=62, bars=16):
    """一人の道場: 途切れがちな鉄琴と、低い和音。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    for bar in range(0, bars, 2):
        d = (0, 5, 3, 4)[bar // 2 % 4]
        chord(s, bar * 4, 45, MAJOR, (d, d + 2, d + 4), 8, .12, 800)
        for b, n in ((0, 4), (1.5, 2), (2.5, 4), (4, 7), (6, 5)):
            s.add(bar * 4 + b, vibes(hz(69, MAJOR, d + n - 2), 3.2), .13, -.2)
    return s, bars * 4 * s.beat, .34


def dawn(bpm=76, bars=24):
    """結び: 和音が開いていく。後半で太鼓。"""
    s = Score(bpm, bars * 4 * 60 / bpm + 3)
    for bar in range(0, bars, 2):
        d, up = (0, 4, 5, 3)[bar // 2 % 4], bar / bars
        chord(s, bar * 4, 41, MAJOR, (d, d + 2, d + 4), 8, .12 + .08 * up, 900 + 1200 * up)
        s.add(bar * 4, strings(hz(29, MAJOR, d), 8 * s.beat, 500, .4), .3 + .2 * up)
        for k in range(16):
            s.add(bar * 4 + k / 2, marimba(hz(65, MAJOR, d + (0, 2, 4, 7, 4, 2, 4, 2)[k % 8]), .9), .10 + .12 * up, (-.4, .4)[k % 2])
        for b, n, q in ((0, 4, 2.5), (3, 5, 1), (4, 7, 3)):
            if bar >= 4:
                s.add(bar * 4 + b, flute(hz(65, MAJOR, d + n), q * s.beat), .05 + .03 * up, .15)
        if bar >= 12:
            for b, g in ((0, .7), (3, .3), (4, .55), (6.5, .3), (7, .4)):
                s.add(bar * 4 + b, taiko(54 if b in (0, 4) else 72, 1.3, .5), g)
    s.add(bars * 4, gong(7), .14)
    s.add(bars * 4, taiko(46, 3, .7), .9)
    chord(s, bars * 4, 41, MAJOR, (0, 4, 9), 6, .2, 1800, .2)
    return s, bars * 4 * s.beat + 7, .30


def sleuth(bpm=92, bars=32, root=38, seed=4, pulse=False):
    """謎解き: 忍び足の弦の爪弾き・時計の刻み・ときどき問いかける鉄琴。8 小節ごとに一声ずつ増える。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    local = np.random.default_rng(seed)
    steps = [(0, 2, 4, 3), (0, 4, 5, 4), (-2, 0, 2, 1), (-3, -1, 1, -1)]
    for bar in range(bars):
        w, layer = steps[bar % 4], bar // 8
        for k, d in enumerate(w):
            s.add(bar * 4 + k, pluck(hz(root, MINOR, d), .55, .22, .985), .5 if k == 0 else .34, -.12)
            if layer >= 1 and k % 2:
                s.add(bar * 4 + k + .5, pluck(hz(root + 12, MINOR, d + 2), .35, .35, .975), .2, .25)
        for b in range(4):
            s.add(bar * 4 + b, rim(), .07 if b % 2 else .11, .35)
        if bar % 4 == 3:  # 問いかけ: 上がって、解けない
            for i, d in enumerate((7, 9, 11, int(local.choice([10, 12])))):
                s.add(bar * 4 + .5 + i * .75, vibes(hz(root + 12, MINOR, d), 2.6), .17, .3)
        if bar % 2 == 0:
            chord(s, bar * 4, root, MINOR, (w[0], w[0] + 4, w[0] + 9), 8, .07 + .02 * layer, 620)
        if pulse or layer >= 2:
            for b in (0, 2.5):
                s.add(bar * 4 + b, taiko(48, .9, .3), .4)
    return s, bars * 4 * s.beat, .26


CUES = {"sleuth": sleuth, "sleuth2": lambda: sleuth(104, 32, 36, 11, True), "wild_open": wild_open, "wild_walk": wild_walk, "wild_hunt": wild_hunt, "wild_hunt2": lambda: wild_hunt(142, 40, 36, 9), "wild_elegy": wild_elegy,
        "noir": noir, "noir_slow": lambda: noir(70, 24, 34, True, 6), "noir_bass": lambda: noir(84, 28, 36, False, 3, True), "clock": clock,
        "march": march, "alone": alone, "dawn": dawn}

if __name__ == "__main__":
    for name in sys.argv[2].split(",") if len(sys.argv) > 2 else CUES:
        M.rng = np.random.default_rng(7)
        score, seconds, wet = CUES[name]()
        score.write(f"{sys.argv[1]}/{name}.wav", seconds, wet)
