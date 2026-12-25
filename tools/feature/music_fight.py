"""試合の番組の音楽（すべて合成）: 闘牛場のギターと手拍子・カウントを待つ低音・剣の間合い。
  py -3 tools/feature/music_fight.py <出力のフォルダ> [曲名,...]
"""
import sys

import numpy as np

import music as M
import music_more as MM
from music import R, Score, band, hz, low, pad, pluck, rim, shaker, taiko

PHRYGIAN = [0, 1, 4, 5, 7, 8, 10]   # 闘牛場の音階（フリジアン・ドミナント）


def clap(seconds=.16):
    """手拍子: 少しずつずれた三つの破裂。"""
    t = np.arange(int(seconds * R)) / R
    x = band(M.rng.normal(size=t.size), 900, 4200)
    return x * sum(np.exp(-np.maximum(0, t - d) * 75) * (t >= d) for d in (0, .009, .017))


def cajon(low_hit=True):
    t = np.arange(int(.3 * R)) / R
    body = np.sin(2 * np.pi * (78 if low_hit else 190) * t * (1 + .5 * np.exp(-t * 60))) * np.exp(-t * (15 if low_hit else 32))
    return body + .35 * band(M.rng.normal(size=t.size), 1200, 6500) * np.exp(-t * 70)


def strum(s, beat, root, degrees, gain, up=False, length=1.1):
    """ギターのかき鳴らし: 弦ごとに 12 ms ずつ遅れて鳴る。"""
    for i, d in enumerate(reversed(degrees) if up else degrees):
        s.add_at(beat * s.beat + i * .012, pluck(hz(root, PHRYGIAN, d), length, .62, .990, .15), gain, -.3 + i * .14)


WALK = [(0, 2, 4, 7, 9), (1, 3, 5, 8, 10), (2, 4, 6, 9, 11), (1, 3, 5, 8, 10)]   # I - ♭II - III - ♭II


def toro(bpm=118, bars=36, root=40, seed=3, thin=False):
    """入場と打ち合い: ギターの刻み・手拍子・箱太鼓。8 小節ごとに厚くなる。thin なら語りの下に敷く薄い版。"""
    s, local = Score(bpm, bars * 4 * 60 / bpm), np.random.default_rng(seed)
    tune = [(0, 7), (.5, 8), (1, 9), (1.5, 8), (2, 7), (3, 5), (3.5, 6), (4, 7), (5, 8), (5.5, 7), (6, 5), (6.5, 4), (7, 3)]
    for bar in range(bars):
        c, layer, b0 = WALK[(bar // 2) % 4], bar // 8, bar * 4
        s.add(b0, MM.bass(hz(root - 12, PHRYGIAN, c[0]), .9), .5)
        s.add(b0 + 2.5, MM.bass(hz(root - 12, PHRYGIAN, c[0] + 4), .6), .34)
        if thin:
            for k, d in enumerate((0, 2, 3, 4, 3, 2)):
                s.add(b0 + k * 4 / 6, pluck(hz(root + 12, PHRYGIAN, c[d]), .8, .4, .988), .19, -.2 + k * .08)
        else:
            for b, up in ((0, False), (.75, True), (1.5, False), (2, False), (2.75, True), (3.5, True)):
                strum(s, b0 + b, root, c, .17 if b == 0 else .11, up, .8)
        for b in ((1, 3) if thin else (.5, 1, 2, 2.5, 3, 3.5)):
            s.add(b0 + b, clap(), .10 if thin else .15, local.uniform(-.5, .5))
        if layer >= 1 or not thin:
            for b, l in ((0, True), (1, False), (1.75, True), (2.5, True), (3, False)):
                s.add(b0 + b, cajon(l), .3 if thin else .5, .1)
        if layer >= 1 and bar % 4 < 2 and not (thin and layer % 2):
            for b, d in tune[:7] if bar % 4 == 0 else tune[7:]:
                s.add(b0 + b % 4, pluck(hz(root + 12, PHRYGIAN, d), 1.0, .7, .991, .2), .30 if not thin else .17, .2)
        if not thin and layer >= 2 and bar % 8 == 0:
            s.add(b0, taiko(46, 1.4, .8), .7)
    return s, bars * 4 * s.beat, .22


def count(bpm=36, bars=12):
    """倒れている間: 低い持続音と、ゆっくりの一打。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    for bar in range(bars):
        s.add(bar * 4, pad(hz(33, PHRYGIAN, 0), 4 * s.beat + 1.5, 420, 1.5), .22)
        s.add(bar * 4, pad(hz(33, PHRYGIAN, 1 if bar % 2 else 4), 4 * s.beat + 1.0, 700, 2.0), .10, .3)
        for b in range(4):
            s.add(bar * 4 + b, taiko(44, 1.2, .3), .5)
            s.add(bar * 4 + b + .5, rim(), .05, .4)
    return s, bars * 4 * s.beat, .4


def adios(bpm=70, bars=20, root=40):
    """結び: 一人のギター。ゆっくり下りて、最後は長三度で終わる。"""
    s = Score(bpm, bars * 4 * 60 / bpm + 3)
    line = [(0, 9), (1.5, 8), (2, 7), (4, 8), (5.5, 7), (6, 5), (8, 7), (9.5, 5), (10, 4), (12, 3), (13, 4), (14, 2)]
    for bar in range(bars):
        c = WALK[bar % 4]
        for k, d in enumerate((0, 2, 3, 4, 3, 2, 1, 2)):
            s.add(bar * 4 + k * .5, pluck(hz(root, PHRYGIAN, c[d]), 1.6, .32, .994), .22, -.2)
        if bar >= 4:
            s.add(bar * 4, pad(hz(root, PHRYGIAN, c[0]), 4 * s.beat + 1, 600, 1.4), .06, .2)
        if bar % 4 == 0 and 2 <= bar < bars - 2:
            for b, d in line:
                s.add(bar * 4 + b, pluck(hz(root + 12, PHRYGIAN, d), 2.4, .5, .995, .1), .32, .15)
    strum(s, bars * 4, root, (0, 2, 4, 7, 9), .3, length=4)
    return s, bars * 4 * s.beat + 3, .34


def maai(bpm=60, bars=20, root=38, seed=6, drive=False):
    """剣の間合い: 息を止めた持続音に、撥の一音と木の音。drive なら後ろで太鼓が刻む。"""
    s, local = Score(bpm, bars * 4 * 60 / bpm), np.random.default_rng(seed)
    for bar in range(bars):
        if bar % 2 == 0:
            s.add(bar * 4, pad(hz(root, M.MIYAKO, 0), 8 * s.beat + 1, 380 + 20 * bar, 2.5), .16)
            s.add(bar * 4, pad(hz(root + 12, M.MIYAKO, (0, 1, 3, 1)[bar // 2 % 4]), 8 * s.beat, 700, 3), .05, .4)
        for b in sorted(local.choice(8, 2 if bar < 6 else 3, replace=False)):
            M.koto(s, bar * 4 + b / 2, int(local.choice([0, 1, 2, 3, 5, 6])), .24, root + 24)
        M.shami(s, bar * 4, (0, 0, 1, 0)[bar % 4], .38, root + 12)
        s.add(bar * 4 + 2, rim(), .10, .4)
        if drive or bar % 4 == 3:
            for b in ((0, 1.5, 2, 3, 3.5) if drive else (3, 3.5)):
                s.add(bar * 4 + b, taiko(56, .9, .5), .42 if b else .6)
        if drive:
            for k in range(8):
                M.shami(s, bar * 4 + k / 2, (0, 1, 3, 1, 0, 1, 4, 3)[k] + (5 if bar % 8 > 3 else 0), .22, root + 12, length=.5)
    return s, bars * 4 * s.beat, .3


MAJOR = [0, 2, 4, 7, 9]   # クイズの明るい五音


def quiz(bpm=116, bars=32, root=36, seed=11, thin=False):
    """出題: 木琴と低音の跳ねる刻み。thin なら語りの下に敷く薄い版。"""
    s, local = Score(bpm, bars * 4 * 60 / bpm), np.random.default_rng(seed)
    riffs = [[(0, 5), (.75, 7), (1.5, 6), (2.5, 8), (3, 7)], [(0, 9), (.75, 8), (1.5, 7), (2, 5), (3.25, 6)], [(0, 7), (.5, 8), (1.5, 10), (2.5, 9), (3.5, 7)], [(0, 8), (.75, 6), (1.5, 5), (3, 5)]]
    for bar in range(bars):
        c, b0 = (0, 0, 3, 1)[bar // 2 % 4], bar * 4
        for b, d in ((0, 0), (1.5, 0), (2, 2), (3.5, 1)):
            s.add(b0 + b, MM.bass(hz(root, MAJOR, c + d), .5), .42 if not thin else .30)
        for b, d in riffs[(bar + bar // 8) % 4]:
            if not thin or b in (0, 1.5):
                s.add(b0 + b, MM.marimba(hz(root + 24, MAJOR, c % 2 + d), .9), .26 if not thin else .15, .25)
        for b in (1, 3):
            s.add(b0 + b, clap(), .12 if not thin else .05, local.uniform(-.3, .3))
        for k in range(8):
            s.add(b0 + k / 2 + (.06 if k % 2 else 0), shaker(), .10 if not thin else .06, -.4)
        if not thin and bar % 8 == 7:
            for k in range(4):
                s.add(b0 + 2 + k / 2, cajon(k % 2 == 0), .4)
    return s, bars * 4 * s.beat, .16


def hush(bpm=54, bars=16, root=33):
    """最後の問題: 明るさを消して、低い弦と遠い鐘だけ。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    for bar in range(bars):
        s.add(bar * 4, pad(hz(root, M.MIYAKO, (0, 0, 1, 0)[bar % 4]), 4 * s.beat + 1.5, 420, 1.6), .24)
        s.add(bar * 4 + 2, MM.vibes(hz(root + 36, M.MIYAKO, (4, 3, 6, 1)[bar % 4]), 3.2), .10, .35)
        if bar >= 4:
            for b in (0, .5):
                s.add(bar * 4 + b * 1.0, taiko(48, .8, .25), .5 if b == 0 else .3)
        if bar >= 8:
            s.add(bar * 4, pad(hz(root + 12, M.MIYAKO, (2, 3, 4, 2)[bar % 4]), 4 * s.beat + 1, 1200, 1.8), .09, -.3)
    return s, bars * 4 * s.beat, .4


CUES = {"quiz": quiz, "quiz_thin": lambda: quiz(100, 40, 36, 12, True), "hush": hush, "toro": toro, "toro_thin": lambda: toro(96, 40, 40, 5, True), "count": count, "adios": adios, "maai": maai, "maai_drive": lambda: maai(112, 40, 38, 9, True)}

if __name__ == "__main__":
    for name in sys.argv[2].split(",") if len(sys.argv) > 2 else CUES:
        M.rng = np.random.default_rng(7)
        score, seconds, wet = CUES[name]()
        score.write(f"{sys.argv[1]}/{name}.wav", seconds, wet)
