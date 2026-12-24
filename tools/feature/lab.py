"""記録をたどる番組（検死・犯人捜し）の画面の部品: 方眼の地・時刻の帯・人の名札・数の見出し・折れ線・粒の数。
番組の言葉と数は書かない（shows/*.py が渡す）。
"""
import csv

import numpy as np
from PIL import Image, ImageDraw

from draw import *  # noqa: F403
from edit import *  # noqa: F403

WHITE, GREY, FAINT = (232, 238, 240), (138, 150, 156), (58, 68, 74)
ALERT, CYAN, GOLD = (232, 78, 66), (112, 204, 220), (236, 190, 96)
BACK = (12, 16, 19)


def lab(f, *_):
    f[:] = BACK
    f[::60] = (17, 23, 27)
    f[:, ::60] = (17, 23, 27)


def run(draw, it, extra=None):
    """描く関数だけの画面を 1 コマずつ返す。"""
    for i in range(int(round(it.dur * FPS))):
        f = np.empty((H, W, 3), np.uint8)
        draw(f, i / FPS, it.dur)
        if extra:
            extra(f, i / FPS, it.dur)
        yield f


def strip(f, now, end, step, k=1.0, marks=()):
    """上の帯: 試合の全体と、今見ている時刻。marks は (秒, 色)。"""
    x0, x1, y = 380, 1500, 58
    box(f, 0, 0, W, 124, BACK, .72 * k)
    px = lambda t: x0 + (x1 - x0) * t / end
    box(f, x0, y - 1, x1, y + 2, GREY, .7 * k)
    for i in range(0, int(end) + 1, step):
        box(f, px(i) - 1, y - 9, px(i) + 1, y + 10, GREY, .8 * k)
        blend(f, text(str(i), 24, GREY, SANS, 500, shadow=2), px(i), y + 16, k, "mt")
    for t, c in marks:
        if now >= t:
            blend(f, disc(7, c), px(t), y, k, "mm")
    blend(f, disc(10, ALERT), px(min(max(now, 0), end)), y, k, "mm")
    blend(f, text(f"{max(now, 0):05.2f}", 46, WHITE, SANS, 500, spacing=.04, shadow=3), x1 + 50, y, k, "lm")
    blend(f, text("秒", 28, GREY, SANS, 500, shadow=2), x1 + (196 if now < 100 else 224), y + 4, k, "lm")


def tag(name, color, x, y, at=0.0, size=40, until=1e9):
    def over(f, t, dur):
        a = min(ease((t - at) / .3), 1 - ease((t - until) / .3))
        if a > 0:
            p = text(name, size, WHITE, SANS, 600, shadow=4)
            box(f, x - 14, y - 34, x + p.shape[1] + 34, y + 34, BACK, .6 * a)
            blend(f, p, x + 18, y, a, "lm")
            box(f, x, y - 22, x + 6, y + 22, color, a)
    return over


def caption(big_, small="", at=0.0, x=W - 90, y=250, color=WHITE, size=92):
    """大きな数と、その意味（右寄せ）。"""
    def over(f, t, dur):
        a = ease((t - at) / .35)
        if a > 0:
            p, q = text(big_, size, color, SANS, 600, shadow=6), text(small or " ", 44, WHITE, SANS, 500, shadow=4)
            box(f, x - max(p.shape[1], q.shape[1]) - 36, y - size * .62, x + 36, y + size * .5 + (80 if small else 10), BACK, .72 * a)
            blend(f, p, x, y, a, "rm")
            if small:
                blend(f, q, x, y + size * .5 + 36, a, "rm")
    return over


def heads(path):
    """撮りの記録（track.csv）から、コマごとの各席の頭の画面の位置 [(x, y), ...]。"""
    with open(path, encoding="utf-8") as f:
        rows = [r for r in csv.reader(f) if r and r[0].isdigit()]
    return [[(float(r[2 + 6 * k]), float(r[3 + 6 * k])) for k in range((len(r) - 2) // 6)] for r in rows]


def follow(path, labels, a=0.0, at=0.0, until=1e9, size=34):
    """頭の上に付いて動く名札。labels は {席: (名前, 色)}。"""
    cache = []

    def over(f, t, dur):
        k = min(ease((t - at) / .3), 1 - ease((t - until) / .3))
        if k <= 0:
            return
        if not cache:
            cache.append(heads(path))
        now = cache[0][min(len(cache[0]) - 1, int((a + t) * FPS))]
        for seat, (name, color) in labels.items():
            x, y = now[seat]
            if 0 < x < W and 140 < y < H:
                p = text(name, size, WHITE, SANS, 700, shadow=4)
                box(f, x - p.shape[1] / 2 - 6, y - 62, x + p.shape[1] / 2 + 6, y - 16, BACK, .62 * k)
                box(f, x - p.shape[1] / 2 - 6, y - 16, x + p.shape[1] / 2 + 6, y - 12, color, k)
                blend(f, p, x, y - 40, k, "mm")
    return over


def line(f, pts, color, width=5, dot=True):
    """折れ線を f に重ねる。pts は画面の点。"""
    if len(pts) < 2:
        return
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.line(pts, fill=color + (255,), width=width, joint="curve")
    if dot:
        x, y = pts[-1]
        d.ellipse([x - 9, y - 9, x + 9, y + 9], fill=color + (255,))
    p = np.asarray(im)
    a = p[..., 3:4].astype(np.float32) / 255
    f[:] = (f * (1 - a) + p[..., :3] * a).astype(np.uint8)


def grains(title, rows, at, unit=31):
    """なくなった粒を数える画面。rows は (名前, 数, 色, 字の色)、at は行ごとの出る時刻。"""
    def draw(f, t, dur):
        lab(f)
        blend(f, text(title, 40, GREY, SANS, 500), 300, 180, 1, "lm")
        y = 270
        for (n, c, col, ink), when in zip(rows, at):
            a = ease((t - when) / .3)
            lines = max(1, -(-c // unit))
            mid = y + (lines - 1) * 17
            blend(f, text(n, 54, WHITE, SANS, 600), 420, mid, a, "rm")
            for j in range(int(min(c, max(0, (t - when) / .9 * c + 1)))):
                X, Y = 480 + (j % unit) * 33, y - 14 + (j // unit) * 33
                box(f, X, Y, X + 27, Y + 27, col, a)
            blend(f, text(str(c), 76, ink, SANS, 700), 1700, mid, a, "rm")
            y += lines * 33 + 86
    return draw
