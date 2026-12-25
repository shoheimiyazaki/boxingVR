"""『檻の五本立て』の音楽（すべて合成）。映画館の客入れ・無声映画のピアノ・待合の軽音楽・絵本のオルゴール・寄席の囃子。

  py -3 tools/feature/music_gohon.py <出力のフォルダ> [曲名,...]
"""
import sys

import numpy as np

import music as M
from music import R, Score, band, gong, hz, low, pad, pluck, rim, shaker, taiko
from music_more import MAJOR, T, bass, brush, vibes


def piano(f, seconds=1.2, hard=.6):
    """たて型ピアノ: 弦の倍音（少し上へずれる）を 2 本ずらして重ね、槌の当たりを付ける。"""
    t, x = T(seconds), 0
    for k in range(1, 10):
        fk = f * k * (1 + .00035 * k * k) ** .5
        if fk > 9000:
            break
        amp = k ** (-1.55 + .7 * hard) * (1 if k != 7 else .3)
        x = x + amp * (np.sin(2 * np.pi * fk * t) + .7 * np.sin(2 * np.pi * fk * 1.0021 * t + k)) * np.exp(-t * (1.1 + .45 * k + f / 420))
    x = x + hard * .5 * band(M.rng.normal(size=t.size), 300, 2600) * np.exp(-t * 130)
    end = min(t.size, int(.05 * R))
    x[-end:] *= np.linspace(1, 0, end)
    return x * (1 - np.exp(-t * 1500)) / 2.2


def note(midi):
    return 440 * 2 ** ((midi - 69) / 12)


def keys(s, beat, midis, gain, seconds=1.0, hard=.6, pan=0.0):
    for i, m in enumerate(midis):
        s.add(beat + i * .006, piano(note(m), seconds, hard), gain, pan + (m - 60) / 60)


# 和音（ハ短調の活劇）: 低音, 上の三つ
MINOR = {"i": (36, (60, 63, 67)), "iv": (41, (60, 65, 68)), "V": (43, (59, 62, 65)), "VI": (44, (60, 63, 68)), "dim": (42, (60, 63, 66)), "bII": (37, (61, 65, 68))}


def rag(bars=12, bpm=104):
    """幕開け: 跳ねるピアノ。左は低音と和音、右は裏へずれる節。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    prog = [(43, (59, 62, 67)), (43, (59, 62, 67)), (40, (59, 64, 68)), (40, (59, 64, 68)), (45, (57, 61, 67)), (45, (57, 61, 67)), (38, (57, 60, 66)), (43, (59, 62, 67))]
    line = [(0, 71), (.5, 74), (1.5, 79), (2, 78), (2.5, 76), (3.5, 74)], [(0, 71), (.5, 72), (1, 73), (1.5, 74), (2.5, 71), (3, 67)]
    for bar in range(bars):
        root, up = prog[bar % 8]
        for k in range(4):
            keys(s, bar * 4 + k, (root - 12, root) if k % 2 == 0 else up, .34 if k % 2 == 0 else .2, .5, .5)
        shift = up[1] - 62
        for b, m in line[bar % 2]:
            keys(s, bar * 4 + b, (m + shift, m + shift - 12) if b in (0, 1.5) else (m + shift,), .36, .7, .75)
    return s, bars * 4 * s.beat, .1


def hurry(bars=24, bpm=150):
    """立ち回り: 左が走り、右が短い叫びを刻む。4 小節ごとに半音の駆け上がり。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    prog = ["i", "i", "iv", "V", "i", "VI", "dim", "V"]
    for bar in range(bars):
        root, up = MINOR[prog[bar % 8]]
        for k in range(8):
            keys(s, bar * 4 + k / 2, (root,) if k % 2 == 0 else (root + 12,), .33, .32, .6)
        if bar % 4 == 3:
            for k in range(16):
                keys(s, bar * 4 + k / 4, (67 + k,), .24 + .012 * k, .3, .7)
        else:
            for b in ((0, .75, 1.5, 2.5, 3) if bar % 2 == 0 else (0, .5, 1, 2, 2.75, 3.5)):
                keys(s, bar * 4 + b, tuple(m + 12 for m in up), .22, .3, .85)
    return s, bars * 4 * s.beat, .08


def creep(bars=16, bpm=76):
    """にらみ合い: 低い所をつま先で歩き、ときどき高い所で一つ鳴る。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    walk = [36, 39, 38, 42, 43, 42, 41, 38]
    for bar in range(bars):
        for k in range(4):
            keys(s, bar * 4 + k, (walk[(bar * 4 + k) % 8] - 0,), .4, .35, .4)
        if bar % 2:
            keys(s, bar * 4 + 2.5, (75, 78) if bar % 4 == 1 else (74, 77), .16, 1.2, .5)
    return s, bars * 4 * s.beat, .14


def lament(bars=14, bpm=60):
    """倒れた男: 分散した和音の上で、節がゆっくり下りる。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    prog, tune = ["i", "VI", "iv", "V", "i", "bII", "V", "i"], [75, 72, 77, 74, 79, 77, 71, 72]
    for bar in range(bars):
        root, up = MINOR[prog[bar % 8]]
        keys(s, bar * 4, (root,), .36, 3.5, .35)
        for k, m in enumerate((*up, up[1] + 12, up[2], up[1], up[2])):
            keys(s, bar * 4 + .5 + k * .5, (m,), .15, 1.6, .25)
        m = tune[bar % 8]
        keys(s, bar * 4, (m,), .34, 3.0, .5)
        keys(s, bar * 4 + 3, (m - 1 if bar % 2 else m + 1,), .24, 1.2, .4)
    return s, bars * 4 * s.beat, .2


def lounge(bars=48, bpm=118):
    """待合の軽音楽: 気の抜けた、明るい、誰も聴いていない曲。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    prog = [(38, (60, 64, 65, 69)), (43, (59, 62, 65, 69)), (36, (59, 62, 64, 67)), (45, (57, 61, 64, 67))]
    tune = [(0, 76), (1.5, 74), (2, 72), (3, 69)], [(0, 71), (1, 72), (2.5, 74)], [(0, 76), (.5, 74), (1.5, 71), (3, 67)], [(1, 69), (2, 73), (3, 76)]
    for bar in range(bars):
        root, up = prog[bar % 4]
        for b, m in ((0, root), (1.5, root + 7), (2, root + 7), (3.5, root)):
            s.add(bar * 4 + b, bass(note(m), .5), .5)
        for k in range(8):
            s.add(bar * 4 + k / 2, shaker(), .10 if k % 2 else .06, .35)
        for b in ((0, 1.5, 3) if bar % 2 == 0 else (1, 2.5)):
            s.add(bar * 4 + b, rim(), .12, -.35)
        for i, m in enumerate(up):
            for b in (0, 2.5):
                s.add(bar * 4 + b, vibes(note(m), 1.6), .07, -.3 + .2 * i)
        if bar % 8 < 6:
            for b, m in tune[bar % 4]:
                s.add(bar * 4 + b, vibes(note(m), 1.8), .17, .15)
    return s, bars * 4 * s.beat, .2


def comb(f, seconds=3.2):
    """オルゴールの歯: 高い基音と、すぐ消える金属の倍音。"""
    t = T(seconds)
    return (np.sin(2 * np.pi * f * t) * np.exp(-t * 2.1) + .28 * np.sin(2 * np.pi * 3.01 * f * t) * np.exp(-t * 7) + .12 * np.sin(2 * np.pi * 6.3 * f * t) * np.exp(-t * 22)) * (1 - np.exp(-t * 1200))


LULLABY = [(0, 81), (1, 77), (2, 72), (3, 74), (4, 77), (6, 79), (7, 76), (8, 72), (9, 77), (12, 81), (13, 84), (14, 81), (15, 79), (16, 77), (18, 76), (19, 79), (20, 74), (21, 72)]


def box(bars=32, bpm=96, slow=False):
    """絵本のオルゴール: 三拍子の子守歌。slow は、ねじが切れかけている。"""
    s = Score(bpm, bars * 3 * 60 / bpm * (1.5 if slow else 1))
    harmony = [(53, 57, 60), (50, 57, 62), (55, 58, 62), (48, 55, 60)] * 2
    clock = lambda b: b * s.beat * (1 + (b / (bars * 3)) * .9 if slow else 1)
    for bar in range(bars):
        low_, a, c = harmony[bar % 8]
        for b, m in ((0, low_), (1, a), (2, c)):
            s.add_at(clock(bar * 3 + b), comb(note(m + 12), 2.2), .16, -.2)
    for turn in range(bars // 8):
        for b, m in LULLABY:
            s.add_at(clock(turn * 24 + b), comb(note(m + 12)), .3, .15)
    return s, clock(bars * 3), .22


def yose(bars=10, bpm=132):
    """出囃子: 三味線と締太鼓。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    line = [7, 8, 7, 5, 4, 5, 7, 5, 4, 3, 2, 3, 4, 3, 2, 0]
    for bar in range(bars):
        for k in range(8):
            d = line[(bar * 8 + k) % 16]
            if (bar + k) % 7 != 5:
                s.add(bar * 4 + k / 2, pluck(hz(50, M.RITSU, d), .5, .75, .994, .5), .42, -.1)
        for b in (0, 1, 1.5, 2, 3, 3.25, 3.5):
            s.add(bar * 4 + b, taiko(190, .3, .5), .2 if b % 1 else .3, .3)
        s.add(bar * 4, taiko(66, 1.2, .8), .4)
    return s, bars * 4 * s.beat, .14


def drums(bars=20, bpm=92, heavy=.7):
    """講釈の下: 腹に来る太鼓と、途切れ途切れの撥。"""
    s = Score(bpm, bars * 4 * 60 / bpm)
    local = np.random.default_rng(12)
    for bar in range(bars):
        s.add(bar * 4, taiko(56, 1.6, heavy), .6)
        for b, g in ((1.5, .25), (2, .4), (3, .22), (3.5, .28)):
            if bar % 4 == 3 or b in (2, 3.5):
                s.add(bar * 4 + b, taiko(72, 1, heavy), g * (1 + bar / bars * .6))
        if bar % 2 == 0:
            for k in range(3):
                s.add(bar * 4 + .5 + k * float(local.choice([.25, .5])), pluck(hz(50, M.MIYAKO, int(local.integers(0, 6))), .9, .7, .996, .5), .26, -.25)
        s.add(bar * 4, pad(note(38), 4 * s.beat + 1, 420, 1.0), .16)
    return s, bars * 4 * s.beat, .22


def foyer(bars=24, bpm=84):
    """客入れ・客出し: ピアノと鉄琴のゆっくりしたワルツ。"""
    s = Score(bpm, bars * 3 * 60 / bpm)
    prog = [(41, (57, 60, 64)), (38, (57, 60, 65)), (43, (58, 62, 65)), (36, (58, 60, 64)), (45, (60, 64, 67)), (38, (57, 60, 66)), (43, (58, 62, 65)), (36, (58, 60, 64))]
    tune = [(0, 76), (2, 72), (0, 74), (1, 69), (0, 77), (2, 74), (0, 72), (0, 76), (1, 79), (0, 78), (2, 74), (0, 77), (1, 74), (0, 72)]
    at = [0, 0, 1, 1, 2, 2, 3, 4, 4, 5, 5, 6, 6, 7]
    for bar in range(bars):
        root, up = prog[bar % 8]
        keys(s, bar * 3, (root,), .34, 2.2, .3)
        for b in (1, 2):
            keys(s, bar * 3 + b, up, .11, 1.0, .25)
    for turn in range(bars // 8):
        for (b, m), bar in zip(tune, at):
            s.add((turn * 8 + bar) * 3 + b, vibes(note(m), 2.6), .24, .2)
    return s, bars * 3 * s.beat, .26


TRACKS = {"rag": rag, "hurry": hurry, "creep": creep, "lament": lament, "lounge": lounge, "box": box, "box_slow": lambda: box(16, 88, True), "yose": yose, "drums": drums, "foyer": foyer}


if __name__ == "__main__":
    for name in (sys.argv[2].split(",") if len(sys.argv) > 2 else TRACKS):
        score, seconds, wet = TRACKS[name]()
        score.write(f"{sys.argv[1]}/{name}.wav", seconds, wet=wet, fade=.4 if name in ("rag", "hurry", "yose") else 2.0)
