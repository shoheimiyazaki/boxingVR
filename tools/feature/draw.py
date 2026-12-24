"""番組の画面: 題字・問い・名札・100 の点・棒の表。どれも draw(frame, t, dur) か over(frame, t, dur) を返す。"""
import math

import numpy as np
from PIL import Image, ImageDraw

from edit import BLUE, DIM, GOLD, H, INK, PAPER, RED, SANS, SERIF, W, blend, box, dim, disc, ease, font, text

_paper = None


def ground(f):
    """墨の地。中央がわずかに明るい、粗い紙のむら。"""
    global _paper
    if _paper is None:
        y, x = np.mgrid[0:H, 0:W].astype(np.float32)
        r = np.sqrt(((x - W / 2) / W) ** 2 + ((y - H / 2) / H) ** 2)
        g = np.random.default_rng(3).standard_normal((H // 3 + 1, W // 3 + 1)).astype(np.float32).repeat(3, 0).repeat(3, 1)[:H, :W]
        v = 24 - 22 * r + g * 1.3
        _paper = np.clip(np.stack([v * 1.06, v, v * .95], -1), 0, 255).astype(np.uint8)
    f[:] = _paper


def fade(t, dur, a=.25, b=.25):
    return min(1, t / a if a else 1, (dur - t) / b if b else 1)


def question(lines, small="", hit=.0):
    """問いだけの画面。字が 1 行ずつ現れる。"""
    def draw(f, t, dur):
        ground(f)
        n, k = len(lines), fade(t, dur, .01, .3)
        for i, s in enumerate(lines):
            a = ease((t - hit - i * .55) / .5)
            blend(f, text(s, 104, spacing=.10, weight=800), W / 2, H / 2 + (i - (n - 1) / 2) * 172 + 14 * (1 - a), a * k, "mm")
        if small:
            blend(f, text(small, 34, GOLD, SANS, 500, spacing=.3), W / 2, H / 2 - n * 86 - 74, ease((t - hit) / .6) * k, "mm")
    return draw


def seal(size, s="百"):
    """朱の判。"""
    im = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((3, 3, size - 4, size - 4), size // 9, fill=RED + (255,))
    d.rounded_rectangle((size * .07, size * .07, size * .93, size * .93), size // 13, outline=PAPER + (235,), width=max(2, size // 46))
    d.text((size / 2, size * .47), s, font=font(int(size * .66), SERIF, 900), fill=PAPER + (255,), anchor="mm")
    return np.asarray(im)


_seals = {}


def stamp(f, x, y, size, t, alpha=1.0, s="百"):
    """判を押す（t = 0 で当たる）。"""
    if t < -.12:
        return
    k = 1 + .55 * max(0, -t / .12) if t < 0 else 1
    key = (int(size * k), s)
    if key not in _seals:
        _seals[key] = seal(*key)
    blend(f, _seals[key], x, y, alpha * min(1, (t + .12) / .1), "mm")


def names(red, blue, red_item, blue_item, when=.15, colors=(RED, BLUE)):
    """止めた絵の上の名札: 左に赤、右に青。縦書き。"""
    def over(f, t, dur):
        k = fade(t, dur, .01, .18)
        dim(f, 1 - .38 * k)
        for side, name, item, color in (("l", red, red_item, colors[0]), ("r", blue, blue_item, colors[1])):
            a = ease((t - when - (.35 if side == "r" else 0)) / .35) * k
            x = 150 if side == "l" else W - 150
            slide = (1 - a) * (-60 if side == "l" else 60)
            size = 108 if len(name) <= 5 else 88
            h = len(name) * size * 1.12
            y = 120
            box(f, x - 78 + slide, y - 4, x - 70 + slide, y + h, color, a) if side == "l" else box(f, x + 70 + slide, y - 4, x + 78 + slide, y + h, color, a)
            blend(f, text(name, size, vertical=True, weight=900, shadow=5), x + slide, y, a, "mt")
            blend(f, text(item, 46, GOLD, vertical=True, weight=700, shadow=4), x + (118 if side == "l" else -118) + slide, y + 10, a, "mt")
    return over


def corner(s, sub=""):
    """左上の小さな札（第何戦か）。"""
    def over(f, t, dur):
        a = fade(t, dur, .25, .25)
        w = text(s, 38, weight=700, shadow=3)
        box(f, 64, 62, 70, 62 + (92 if sub else 50), RED, a)
        blend(f, w, 80, 50, a)
        if sub:
            blend(f, text(sub, 28, (214, 208, 196), SANS, 500, shadow=3), 80, 102, a)
    return over


def big(s, at=.0, y=H * .5, size=150, color=PAPER, hold=9e9, anchor="mm", x=W / 2, weight=900, face=SERIF):
    """絵の上の大きな字。"""
    def over(f, t, dur):
        if at <= t < at + hold:
            a = min(ease((t - at) / .18), (min(dur, at + hold) - t) / .15)
            blend(f, text(s, size, color, face, weight, spacing=.06, shadow=8), x, y, max(0, a), anchor)
    return over


def dots(marks, colors, labels, title, tally, start=.5, span=4.2, mark=None, note="", cols=10, step=74):
    """100 の点が順に埋まる。marks は試合ごとの勝ち（0 赤・1 青・-1 引き分け）、tally は最後に出す言葉。mark は印を付ける試合の番号。"""
    n = len(marks)

    def when(i):
        x = i / max(1, n - 1)
        return start + span * (x ** .82)

    def draw(f, t, dur):
        ground(f)
        k = fade(t, dur, .2, .3)
        blend(f, text(title, 44, GOLD, weight=700, spacing=.12), 150, 92, k, "lm")
        shown = sum(1 for i in range(n) if t >= when(i))
        x0, y0, r = 200, 205, max(6, int(step * .35))
        for i in range(n):
            x, y = x0 + (i % cols) * step, y0 + (i // cols) * step
            if i >= shown:
                blend(f, disc(max(3, r // 4), (70, 65, 60)), x, y, k, "mm")
                continue
            pop = 1 - ease((t - when(i)) / .22)
            c = colors[marks[i]] if marks[i] >= 0 else DIM
            blend(f, disc(r + int(r * .33 * pop), c), x, y, k, "mm")
            if mark is not None and i == mark - 1 and t > when(n - 1) + .35:
                blend(f, ring(int(r * 1.4)), x, y, k * ease((t - when(n - 1) - .35) / .3), "mm")
        done = t - when(n - 1)
        for j, (name, item) in enumerate(labels):
            y = 285 + j * (285 if len(labels) < 3 else 218)
            c = sum(1 for m in marks[:shown] if m == j)
            box(f, 1130, y - 92, 1138, y + (118 if len(labels) < 3 else 62), colors[j], k)
            blend(f, text(item, 40, GOLD, weight=700), 1166, y - 66, k, "lm")
            blend(f, text(name, 58 if len(labels) < 3 else 46, weight=800), 1166, y - 2, k, "lm")
            blend(f, text(str(c), 168 if len(labels) < 3 else 130, weight=900), 1780, y + (14 if len(labels) < 3 else -8), k, "rm")
        d = sum(1 for m in marks[:shown] if m < 0)
        if any(m < 0 for m in marks):
            blend(f, text(f"決着つかず　{d}", 36, (170, 163, 152), SANS, 500), 1166, 765 if len(labels) < 3 else 850, k, "lm")
        if tally and done > .3:
            blend(f, text(tally, 50, weight=800), 1166, 880 if len(labels) < 3 else 940, k * ease((done - .3) / .4), "lm")
        if note:
            blend(f, text(note, 28, (150, 144, 134), SANS, 400), 150, H - 58, k, "lm")
    draw.ticks = [when(i) for i in range(n)]
    draw.end = when(n - 1)
    return draw


def ring(r):
    s = 4
    im = Image.new("RGBA", (r * 2 * s + 8, r * 2 * s + 8), GOLD + (0,))
    ImageDraw.Draw(im).ellipse((6, 6, r * 2 * s, r * 2 * s), outline=GOLD + (255,), width=5 * s)
    return np.asarray(im.resize((r * 2 + 2, r * 2 + 2), Image.LANCZOS))


def bars(rows, title, start=.4, each=.5, unit="", top=None, note=""):
    """横棒。rows は (名前, 持ち物, 値, 色)。上から順に伸びる。"""
    top = top or max(r[2] for r in rows)

    def draw(f, t, dur):
        ground(f)
        k = fade(t, dur, .2, .3)
        blend(f, text(title, 48, GOLD, weight=700, spacing=.1), 150, 92, k, "lm")
        few = len(rows) <= 4  # 少ない棒は、画面の中ほどに広く置く
        gap = 200 if few else min(128, 800 / len(rows))
        for i, (name, item, v, c) in enumerate(rows):
            a = ease((t - start - i * each) / .7)
            y = (330 if few else 210) + i * gap
            if a <= 0:
                continue
            blend(f, text(name, 46, weight=800), 520, y - 4, k * a, "rm")
            blend(f, text(item, 26, GOLD, SANS, 500), 520, y + 47, k * a, "rm")
            w = 1080 * v / top * a
            box(f, 560, y - 24, 560 + max(4, w), y + 26, c, k)
            blend(f, text(f"{round(v * a)}{unit}", 52, weight=900), 590 + w, y, k * a, "lm")
        if note:
            blend(f, text(note, 28, (150, 144, 134), SANS, 400), 150, H - 58, k, "lm")
    return draw


def intertitle(lines, small=""):
    """無声映画の字幕の札。"""
    def draw(f, t, dur):
        f[:] = (10, 10, 10)
        j = int(t * 18)
        flick = .93 + .07 * math.sin(j * 12.9898)
        k = fade(t, dur, .2, .2) * flick
        c = (232, 232, 226)
        for m, w in ((90, 5), (108, 2)):
            for x0, y0, x1, y1 in ((m + 150, m, W - m - 150, m + w), (m + 150, H - m - w, W - m - 150, H - m), (m + 150, m, m + 150 + w, H - m), (W - m - 150 - w, m, W - m - 150, H - m)):
                box(f, x0, y0, x1, y1, c, k * .8)
        for i, s in enumerate(lines):
            blend(f, text(s, 76, c, weight=700, spacing=.08), W / 2 + math.sin(j * 7.1) * .8, H / 2 + (i - (len(lines) - 1) / 2) * 128 + math.cos(j * 5.3) * .8, k, "mm")
        if small:
            blend(f, text(small, 34, c, spacing=.2, weight=500), W / 2, H - 200, k, "mm")
    return draw


SILENT = "fps=20,hue=s=0,eq=contrast=1.22:brightness=0.03:gamma=1.05,scale=1280:960:force_original_aspect_ratio=increase,crop=1280:960,noise=alls=16:allf=t,vignette=PI/4.2,pad=1920:1080:320:60:black"


def ranking(rows, title, times, notes=None, top=None, unit="勝"):
    """順位表。rows は 1 位から (名, 値, 色)、times は同じ並びの現れる時刻（下位から見せるなら後ろほど早くする）。"""
    top = top or rows[0][1]

    def draw(f, t, dur):
        ground(f)
        k = fade(t, dur, .2, .4)
        blend(f, text(title, 44, GOLD, weight=700, spacing=.12), 150, 84, k, "lm")
        gap = 770 / len(rows)
        for i, (name, v, c) in enumerate(rows):
            a = ease((t - times[i]) / .45)
            if a <= 0:
                continue
            y, first = 178 + i * gap, i == 0
            blend(f, text(f"{[r[1] for r in rows].index(v) + 1}", 50 if not first else 72, GOLD if first else (150, 144, 134), weight=900), 190, y, k * a, "mm")
            blend(f, text(name, 50 if not first else 66, weight=900 if first else 700), 250, y, k * a, "lm")
            w = 940 * v / top * a
            box(f, 640, y - gap * .3, 640 + max(4, w), y + gap * .3, c, k)
            blend(f, text(f"{round(v * a)}{unit}", 44 if not first else 60, weight=900), 660 + w, y, k * a, "lm")
    return draw
