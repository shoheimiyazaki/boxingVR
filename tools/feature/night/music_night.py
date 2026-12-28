"""大会の番組の音楽（すべて合成）: 団体ごとの主題（冒頭・紹介・数字の表）と、解析の下敷き。
  py -3 -X utf8 tools/feature/night/music_night.py <出力のフォルダ> [曲名,...]
生の試合の間は音楽を流さない（客席と打撃の音だけ）。解析に入ると下敷きが鳴るので、耳でも画面の切り替わりが分かる。
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import music as M  # noqa: E402
import music_more as MM  # noqa: E402
from music import R, Score, band, hz, low, pad, pluck, rim, taiko  # noqa: E402

MINOR, DORIAN, MAJOR, IN = [0, 2, 3, 5, 7, 8, 10], [0, 2, 3, 5, 7, 9, 10], [0, 2, 4, 5, 7, 9, 11], [0, 1, 5, 7, 8]


def blip(f, seconds=.22, bright=3.0):
    """計測の音: 短い電子音（倍音を足した波を、すばやく閉じる）。"""
    t = np.arange(int(seconds * R)) / R
    x = np.sin(2 * np.pi * f * t + bright * np.exp(-t * 26) * np.sin(2 * np.pi * 2 * f * t))
    return x * np.exp(-t * 17) * np.minimum(1, t * 900)


def kick(seconds=.34):
    t = np.arange(int(seconds * R)) / R
    return np.sin(2 * np.pi * (46 * t + 9 * (1 - np.exp(-t * 34)))) * np.exp(-t * 11) + .25 * band(M.rng.normal(size=t.size), 1500, 5000) * np.exp(-t * 160)


def snare(seconds=.24):
    t = np.arange(int(seconds * R)) / R
    return .55 * np.sin(2 * np.pi * 186 * t) * np.exp(-t * 26) + .8 * band(M.rng.normal(size=t.size), 1200, 7200) * np.exp(-t * 21)


def hat(seconds=.06):
    t = np.arange(int(seconds * R)) / R
    return band(M.rng.normal(size=t.size), 7000, 11000) * np.exp(-t * 70)


def saw(f, seconds, cut=1400, bite=5.0):
    """歪ませた低い弦: のこぎり波を 2 本重ね、頭だけ明るくする。"""
    t = np.arange(int(seconds * R)) / R
    x = sum(2 * ((f * d * t) % 1) - 1 for d in (1, 1.006, .994)) / 3
    return np.tanh(low(x, cut) * bite) * np.minimum(1, t * 220) * np.exp(-t * 1.6 / seconds) * .6


def brass(f, seconds, cut=1700):
    """金管ふう: 明るさがふくらんで閉じる。"""
    t = np.arange(int(seconds * R)) / R
    x = sum((2 * ((f * d * t) % 1) - 1) for d in (1, 1.004, .997)) / 3
    env = np.minimum(1, t / .05) * np.minimum(1, np.maximum(0, seconds - t) / .12)
    return (low(x, cut * .5) * .5 + low(x, cut) * .7 * np.minimum(1, t / .14)) * env


def lab(root, scale, bpm, bars=52, seed=1, wood=False, kickless=False):
    """解析の下敷き: 時計の刻み・計測の音の並び・ゆっくり動く低い和音。旋律は無い（語りの下に敷く）。"""
    s, local = Score(bpm, bars * 4 * 60 / bpm), np.random.default_rng(seed)
    walk = [0, 5, 3, 4]
    figure = [0, 2, 4, 7, 4, 2]
    for bar in range(bars):
        b0, c = bar * 4, walk[(bar // 2) % 4]
        if bar % 2 == 0:
            for d in (0, 2, 4):
                s.add(b0, pad(hz(root, scale, c + d), 8 * 60 / bpm + .6, 700), .12, -.4 + d * .2)
            s.add(b0, MM.bass(hz(root - 12, scale, c), 1.6), .42)
        for k in range(8):
            if local.random() < (.62 if bar % 8 < 4 else .8):
                f = hz(root + 24, scale, c + figure[(k + bar) % 6])
                s.add(b0 + k * .5, pluck(f, .6, .35, .985) if wood else blip(f), .13, (-1) ** k * .45)
        for k in range(4):
            s.add(b0 + k, rim() if wood else hat(), .09 if wood else .11, .3)
        if not kickless and bar >= 4:
            s.add(b0, kick(), .30)
            s.add(b0 + 2.5, kick(), .20)
    return s


def vfc_intro(bpm=92, bars=28, root=33):
    """VFC: 重い刻みと歪んだ低音。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    riff = [(0, 0), (.75, 0), (1.5, 1), (2, 0), (2.75, 4), (3.5, 3)]
    for bar in range(bars):
        b0 = bar * 4
        for b, d in riff:
            s.add(b0 + b, saw(hz(root, MINOR, d + (5 if bar % 8 >= 6 else 0)), .55), .34)
        for b in (0, 1.5, 2.25):
            s.add(b0 + b, kick(), .6)
        for b in (1, 3):
            s.add(b0 + b, snare(), .34)
        for k in range(8):
            s.add(b0 + k * .5, hat(), .10, .25)
        if bar % 4 == 0:
            s.add(b0, taiko(44, 1.8, 1.0), .6)
            s.add(b0, brass(hz(root + 12, MINOR, 0), 2.2, 900), .20, -.2)
            s.add(b0, brass(hz(root + 12, MINOR, 4), 2.2, 900), .16, .2)
    return s


def wvc_intro(bpm=112, bars=32, root=46):
    """WVC: 金管の主題と大太鼓。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    tune = [(0, 0, 1.5), (1.5, 2, .5), (2, 4, 2), (4, 5, 1), (5, 4, 1), (6, 2, 2), (8, 3, 1.5), (9.5, 4, .5), (10, 5, 2), (12, 4, 1), (13, 2, 1), (14, 1, 2)]
    chords = [0, 3, 4, 0]
    for bar in range(bars):
        b0, c = bar * 4, chords[bar % 4]
        for d in (0, 2, 4):
            for b in (0, 1.5, 2):
                s.add(b0 + b, MM.strings(hz(root, MAJOR, c + d), .5, 1800), .13, -.3 + d * .15)
        s.add(b0, taiko(56, 1.3, .8), .5)
        s.add(b0 + 2, taiko(62, 1.0, .5), .34)
        for k in range(8):
            s.add(b0 + k * .5, snare(.12), .06 + .05 * (k % 4 == 3), .15)
        if bar % 4 == 0:
            for b, d, n in tune:
                s.add(b0 + b, brass(hz(root + 12, MAJOR, d), n * 60 / bpm), .26, -.1)
                if bar % 8 >= 4:
                    s.add(b0 + b, brass(hz(root + 12, MAJOR, d + 2), n * 60 / bpm), .16, .25)
    return s


def ivf_intro(bpm=124, bars=36, root=45):
    """IVF: 速い電子音の並びと、はっきりした四つ打ち。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    chords = [0, 5, 2, 6]
    for bar in range(bars):
        b0, c = bar * 4, chords[(bar // 2) % 4]
        for k in range(16):
            s.add(b0 + k * .25, blip(hz(root + 12, DORIAN, c + [0, 2, 4, 7, 9, 7, 4, 2][k % 8]), .18, 2), .16, (-1) ** k * .4)
        for b in range(4):
            s.add(b0 + b, kick(), .5)
            s.add(b0 + b + .5, hat(), .16)
        for b in (1, 3):
            s.add(b0 + b, snare(.18), .22)
        for b in (0, .75, 1.5, 2.5, 3.25):
            s.add(b0 + b, saw(hz(root - 12, DORIAN, c), .3, 700, 2), .26)
        if bar % 2 == 0:
            for d in (0, 2, 4, 6):
                s.add(b0, pad(hz(root, DORIAN, c + d), 8 * 60 / bpm, 1500, .3), .09, -.4 + d * .13)
    return s


def vkf_intro(bpm=66, bars=20, root=50):
    """VKF: 箏と笛、間を置いた太鼓。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    phrase = [(0, 4), (1, 5), (1.5, 4), (2, 2), (3, 1), (4, 0), (6, 2), (7, 1)]
    for bar in range(0, bars, 2):
        b0 = bar * 4
        for b, d in phrase:
            s.add(b0 + b, pluck(hz(root + 12, IN, d + (2 if bar % 8 >= 4 else 0)), 2.4, .5, .9955), .34, .2)
        for b, d in ((0, 0), (2, 2), (4, 0), (6, 3)):
            s.add(b0 + b, pluck(hz(root - 12, IN, d), 2.8, .4, .996), .30, -.2)
        s.add(b0, taiko(58, 1.8, .6), .42)
        if bar % 4 == 2:
            s.add(b0 + 6.5, taiko(64, 1.2, .4), .25)
            s.add(b0 + 7, taiko(64, 1.2, .5), .32)
        if bar % 8 >= 4:
            s.add(b0, M.flute(hz(root + 12, IN, 4), 3.4), .12, -.35)
            s.add(b0 + 4, M.flute(hz(root + 12, IN, 2), 3.2), .12, -.35)
    return s


TRACKS = {
    "vfc_intro": vfc_intro, "wvc_intro": wvc_intro, "ivf_intro": ivf_intro, "vkf_intro": vkf_intro,
    "vfc_lab": lambda: lab(38, MINOR, 84, seed=3), "wvc_lab": lambda: lab(43, DORIAN, 92, seed=5), "ivf_lab": lambda: lab(45, DORIAN, 104, seed=7), "vkf_lab": lambda: lab(50, IN, 60, 32, 9, wood=True, kickless=True),
}


if __name__ == "__main__":
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    for name in sys.argv[2].split(",") if len(sys.argv) > 2 else TRACKS:
        M.rng = MM.rng = np.random.default_rng(7)
        score = TRACKS[name]()
        score.write(f"{out}/{name}.wav", len(score.mix) / R - 6, .34 if name.startswith("vkf") else .16)
