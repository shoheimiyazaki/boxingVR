"""『二十秒の検死』（一つの試合を、決着から原因へ逆にたどる）の組み立て。usage は cli.py。"""
import csv
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import kenshi_lines as T  # noqa: E402
import numpy as np  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
WHITE, GREY, FAINT = (232, 238, 240), (138, 150, 156), (58, 68, 74)
RED_, CYAN, GOLD = (232, 78, 66), (112, 204, 220), (236, 190, 96)
BLUE_, GREEN_ = (108, 150, 232), (120, 196, 110)
BACK = (12, 16, 19)
# 檻の床は白く飛ぶので、明るい側を抑えて少し冷たい色にする
LAB = "colorlevels=romax=0.74:gomax=0.79:bomax=0.83,eq=contrast=1.0:gamma=1.22:saturation=1.08,vignette=PI/7"
DIM = LAB + ",eq=brightness=-0.16:contrast=0.55:saturation=0.5"
BODY = list(csv.DictReader(open(f"{T.ROOT}/bout.body.csv", encoding="utf-8")))
JIN, EDGAR = ([{k: float(r[k]) for k in ("t", "heart", "consciousness", "tip_speed", "head_spin")} for r in BODY if r["seat"] == n] for n in "01")
END = 19.94


def lab(f, *_):
    f[:] = BACK
    f[::60] = (17, 23, 27)
    f[:, ::60] = (17, 23, 27)


def strip(f, now, k=1.0):
    """上の帯: 試合の二十秒と、今見ている時刻。"""
    x0, x1, y = 420, 1500, 58
    box(f, 0, 0, W, 124, BACK, .72 * k)
    px = lambda t: x0 + (x1 - x0) * t / 20
    box(f, x0, y - 1, x1, y + 2, GREY, .7 * k)
    for i in range(0, 21, 5):
        box(f, px(i) - 1, y - 9, px(i) + 1, y + 10, GREY, .8 * k)
        blend(f, text(str(i), 24, GREY, SANS, 500, shadow=2), px(i), y + 16, k, "mt")
    blend(f, disc(10, RED_), px(min(max(now, 0), 20)), y, k, "mm")
    blend(f, text(f"{max(now, 0):05.2f}", 46, WHITE, SANS, 500, spacing=.04, shadow=3), x1 + 50, y, k, "lm")
    blend(f, text("秒", 28, GREY, SANS, 500, shadow=2), x1 + 196, y + 4, k, "lm")


def clock(at, speed=1.0, stopped=False):
    return lambda f, t, dur: strip(f, at if stopped else at + t * speed)


def tag(name, color, x, y, at=0.0, size=40):
    def over(f, t, dur):
        a = ease((t - at) / .3)
        if a > 0:
            p = text(name, size, WHITE, SANS, 600, shadow=4)
            box(f, x - 14, y - 34, x + p.shape[1] + 34, y + 34, BACK, .6 * a)
            blend(f, p, x + 18, y, a, "lm")
            box(f, x, y - 22, x + 6, y + 22, color, a)
    return over


def caption(big_, small="", at=0.0, x=W - 90, y=250, color=WHITE, size=92):
    """右上の数と、その意味。"""
    def over(f, t, dur):
        a = ease((t - at) / .35)
        if a > 0:
            blend(f, text(big_, size, color, SANS, 600, shadow=6), x, y, a, "rm")
            if small:
                blend(f, text(small, 44, WHITE, SANS, 500, shadow=4), x, y + size * .5 + 36, a, "rm")
    return over


def tissues(at0):
    """刃が通った順。at0 は区間の始まりの試合の時刻（十倍に伸ばした素材）。"""
    rows = (("皮膚", 19.867), ("筋肉", 19.870), ("あばら骨", 19.873), ("動脈", 19.876), ("肺", 19.900), ("心臓", 19.942))

    def over(f, t, dur):
        now = at0 + t * .1
        box(f, W - 330, 196, W - 50, 700, BACK, .7)
        for i, (n, when) in enumerate(rows):
            on = ease((now - when) / .003)
            y = 250 + i * 78
            blend(f, text(n, 48, tuple(int(a + (b - a) * on) for a, b in zip((120, 128, 132), RED_ if n == "心臓" else WHITE)), SANS, 700 if on > .5 else 400, shadow=5), W - 90, y, .35 + .65 * on, "rm")
            if on > 0:
                box(f, W - 76, y - 24, W - 70, y + 24, RED_, on)
    return over


def plot(rows, key, a, b, lo, hi, x0, y0, x1, y1, color, upto, width=5):
    """折れ線を f に描く関数。upto まで。"""
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    from PIL import ImageDraw
    d = ImageDraw.Draw(im)
    pts = [(x0 + (x1 - x0) * (r["t"] - a) / (b - a), y1 - (y1 - y0) * (min(max(r[key], lo), hi) - lo) / (hi - lo)) for r in rows if a <= r["t"] <= min(b, upto)]
    if len(pts) > 1:
        d.line(pts, fill=color + (255,), width=width, joint="curve")
        d.ellipse([pts[-1][0] - 9, pts[-1][1] - 9, pts[-1][0] + 9, pts[-1][1] + 9], fill=color + (255,))
    return np.asarray(im), pts


def paste(f, rgba):
    a = rgba[..., 3:4].astype(np.float32) / 255
    f[:] = (f * (1 - a) + rgba[..., :3] * a).astype(np.uint8)


def value(rows, key, t):
    return min(rows, key=lambda r: abs(r["t"] - t))[key]


def vitals(a, b, t0, t1, stop=99.0):
    """脈と意識の二本の線。t0〜t1 秒で a から b まで描く。"""
    x0, x1 = 300, 1620

    def draw(f, t, dur):
        lab(f)
        now = min(a + (b - a) * min(max((t - t0) / (t1 - t0), 0), 1), stop)
        for y0, y1, name, key, lo, hi, color, unit in ((190, 480, "脈", "heart", 50, 130, RED_, "回／分"), (590, 860, "意識", "consciousness", 0, 1, WHITE, "％")):
            box(f, x0, y1, x1, y1 + 2, FAINT)
            box(f, x0, y0, x1, y0 + 1, FAINT)
            blend(f, text(name, 48, color, SANS, 600), x0 - 60, (y0 + y1) / 2, 1, "rm")
            im, pts = plot(JIN, key, a, b, lo, hi, x0, y0, x1, y1, color, now)
            paste(f, im)
            v = value(JIN, key, now)
            blend(f, text(f"{v * (100 if key == 'consciousness' else 1):.0f}", 84, color, SANS, 600), x1 + 60, (y0 + y1) / 2 - 10, 1, "lm")
            blend(f, text(unit, 28, GREY, SANS, 500), x1 + 60, (y0 + y1) / 2 + 58, 1, "lm")
        strip(f, now)
    return draw


def tips(a, b, t0, t1):
    """切っ先の速さ（時速）の二本の線。"""
    x0, x1, y0, y1 = 300, 1560, 220, 820

    def draw(f, t, dur):
        lab(f)
        now = a + (b - a) * min(max((t - t0) / (t1 - t0), 0), 1)
        for v in (0, 40, 80, 120):
            y = y1 - (y1 - y0) * v / 120
            box(f, x0, y, x1, y + 1, FAINT)
            blend(f, text(str(v), 28, GREY, SANS, 500), x0 - 20, y, 1, "rm")
        blend(f, text("切っ先の速さ（時速・キロ）", 34, GREY, SANS, 500), x0, y0 - 40, 1, "lm")
        for rows, color, name, peak in ((JIN, BLUE_, "ジン", 71), (EDGAR, GREEN_, "エドガー", 116)):
            kmh = [dict(t=r["t"], v=r["tip_speed"] * 3.6) for r in rows]
            im, pts = plot(kmh, "v", a, b, 0, 120, x0, y0, x1, y1, color, now, 6)
            paste(f, im)
            top = max((r for r in kmh if a <= r["t"] <= b), key=lambda r: r["v"])
            if now >= top["t"]:
                x, y = x0 + (x1 - x0) * (top["t"] - a) / (b - a), y1 - (y1 - y0) * top["v"] / 120
                blend(f, text(f"{name}  {peak}", 48, color, SANS, 700), x, y - 34, 1, "mb")
        hit = x0 + (x1 - x0) * (8.55 - a) / (b - a)
        if now > 8.55:
            box(f, hit - 1, y0, hit + 2, y1, RED_, .8)
            blend(f, text("頭に当たる", 32, RED_, SANS, 600), hit + 14, y1 - 30, 1, "lm")
        strip(f, now)
    return draw


def gap(first, second, ms, colors, names_, note_):
    """二つの出来事の間の、わずかな時間。"""
    def draw(f, t, dur):
        lab(f)
        x0, x1 = 520, 1400
        k = ease((t - .3) / 1.0)
        box(f, x0, 520, x0 + (x1 - x0) * k, 524, WHITE)
        for x, name, what, c, at in ((x0, names_[0], first, colors[0], .0), (x1, names_[1], second, colors[1], 1.2)):
            a = ease((t - at) / .3)
            blend(f, disc(16, c), x, 522, a, "mm")
            blend(f, text(name, 56, c, SANS, 700), x, 420, a, "mm")
            blend(f, text(what, 36, WHITE, SANS, 500), x, 600, a, "mm")
        blend(f, text(ms, 120, GOLD, SANS, 600), (x0 + x1) / 2, 400, ease((t - 1.5) / .4), "mm")
        blend(f, text(note_, 34, GREY, SANS, 500), (x0 + x1) / 2, 760, ease((t - 1.9) / .4), "mm")
    return draw


def grains(at):
    """頭の傷でなくなった粒。at は種類ごとの出る時刻。"""
    rows = (("髪", 93, (92, 104, 128)), ("皮膚", 6, (232, 180, 146)), ("筋肉", 1, (214, 74, 70)), ("骨", 0, WHITE), ("脳", 0, (236, 156, 170)))

    def draw(f, t, dur):
        if t < at[0] - .1:  # 粒の話の間は、体の粒を見せておく
            return
        lab(f)
        blend(f, text("頭の傷で、なくなった粒", 40, GREY, SANS, 500), 300, 180, 1, "lm")
        for i, (n, c, col) in enumerate(rows):
            a = ease((t - at[i]) / .3)
            y = 290 + i * 118
            blend(f, text(n, 54, WHITE, SANS, 600), 420, y, a, "rm")
            m = int(min(c, max(0, (t - at[i]) / .9 * c + 1))) if c else 0
            for j in range(m):
                X, Y = 480 + (j % 31) * 33, y - 33 + (j // 31) * 33 if c > 31 else y - 13
                box(f, X, Y, X + 27, Y + 27, col, a)
            blend(f, text(str(c), 76, WHITE if c else GOLD, SANS, 700), 1690, y, a, "rm")
    return draw


def spin(a, b, t0, t1):
    """頭の回る速さ。"""
    def over(f, t, dur):
        now = a + (b - a) * min(max((t - t0) / (t1 - t0), 0), 1)
        box(f, 1220, 200, 1830, 560, BACK, .78)
        blend(f, text("頭の回る速さ", 32, GREY, SANS, 500), 1250, 236, 1, "lm")
        im, _ = plot(JIN, "head_spin", a, b, 0, 48, 1250, 280, 1660, 520, GOLD, now, 5)
        paste(f, im)
        top = max((r["head_spin"] for r in JIN if a <= r["t"] <= now), default=0)
        blend(f, text(f"{min(top, 39.7) / 6.283:.0f}", 100, GOLD, SANS, 700), 1800, 380, 1, "rm")
        blend(f, text("回転／秒", 28, WHITE, SANS, 500), 1806, 460, 1, "rm")
    return over


def why(n, line, t_from, t_to):
    """章の問い。帯の時刻が戻る。"""
    def draw(f, t, dur):
        lab(f)
        k = fade(t, dur, .2, .25)
        blend(f, text(f"なぜ　{n}", 40, CYAN, SANS, 600, spacing=.3), W / 2, 380, k, "mm")
        blend(f, text(line, 104, WHITE, SANS, 700), W / 2, 520, k * ease((t - .15) / .35), "mm")
        strip(f, t_from + (t_to - t_from) * ease((t - .3) / 1.0))
    return draw


def rewind(a, b, dur, say=None):
    """試合を b から a へ、速く巻き戻す。"""
    def make(show, it):
        n = int(round(it.dur * FPS))
        ts = np.linspace(b, a, n)
        frames, want = {}, sorted({int(round(t * FPS)) for t in ts})
        for i, f in enumerate(decode(f"{show.root}/clips/full/A.mp4", a, b - a + .1, LAB)):
            q = int(round(a * FPS)) + i
            if q in want:
                frames[q] = f[::2, ::2].copy()
        keys = np.array(sorted(frames))
        for i, t in enumerate(ts):
            f = np.repeat(np.repeat(frames[int(keys[np.argmin(abs(keys - t * FPS))])], 2, 0), 2, 1)
            f[::4] = (f[::4] * .6).astype(np.uint8)
            y = int((i * 47) % H)
            f[y:y + 26] = np.roll(f[y:y + 26], 40, axis=1)
            yield f
    s.put(dur, make, say=say, over=[lambda f, t, d: strip(f, b + (a - b) * t / d), lambda f, t, d: blend(f, text("◀◀", 70, WHITE, SANS, 700, shadow=5), 120, 70, .9, "mm")], name="巻き戻し")
    s.sound("static", 0, -16)


def ask(n, line, voice, t_from, t_to, a, b):
    s.stop(-.2, .5)
    s.card(None, why(n, line, t_from, t_to), say=[(voice, .5)], pad=.6)
    s.sound("tock", 0, -5)
    rewind(a, b, 1.5)


NAMES = [tag("ジン　刀", BLUE_, 90, 860, .2), tag("エドガー　剣と盾", GREEN_, 1470, 860, .2)]

# ==== 冒頭: 一度だけ、ふつうの速さで ====
s.chapter("0open")
s.card(None, lab, say=[("o1", .5)], pad=.4)
s.music("rewind", at=0, gain=-13, fade_in=1.0)
s.clip("full/A", 0, 20.2, look=LAB, over=[clock(0), lambda f, t, d: [g(f, t, d) for g in NAMES] if t < 6 else None], say=[("o2", .3)], gain=1)
s.stop(-1.2, .3)
s.freeze("full/A", 20.2, None, look=DIM, over=[clock(20.0, stopped=True)], say=[("o3", .3), ("o4", None)], pad=1.6)
s.freeze("full/A", 20.2, None, look=DIM, over=[clock(19.94, stopped=True), caption("19.94 秒", "心臓が、止まる", .2, W / 2 + 230, 420, RED_, 120)], say=[("o5", .3)], pad=.8)


def title(f, t, dur):
    lab(f)
    k = fade(t, dur, .3, .4)
    blend(f, text("二十秒の検死", 170, WHITE, weight=900, spacing=.08), W / 2, 470, k, "mm")
    strip(f, END * (1 - ease((t - .6) / 2.2)), k)


s.music("rewind2", at=0, gain=-12, fade_in=.2)
s.sound("boom", 0, -4)
s.card(None, title, say=[("o6", 1.0)], pad=1.2)

# ==== 一 死因 ====
s.chapter("1heart")
s.clip("heart/n", 0, None, look=LAB, over=[clock(19.55, .1)], say=[("a1", .2)], pad=.0, gain=0, fill=True)
s.freeze("heart/m", 0, None, look=LAB, over=[clock(19.55, stopped=True)], say=[("a2", .2)], pad=.3, zoom=.02)
s.sound("tock", 0, -8)
s.clip("heart/m", 0, 4.45, look=LAB, over=[clock(19.55, .1)], say=[("a3", .2)], gain=0)
s.freeze("heart/o", 0, None, look=LAB, over=[clock(19.55, stopped=True)], say=[("a4", .2)], pad=.4, zoom=.05)
s.sound("tock", 0, -8)
s.clip("heart/o", 2.4, 4.45, look=LAB, over=[clock(19.79, .1), tissues(19.79)], gain=2)
s.freeze("heart/o", 4.4, None, look=LAB, over=[clock(19.94, stopped=True), tissues(20.2)], say=[("a5", .1)], pad=.5, zoom=.06)
s.freeze("heart/o", 3.2, None, look=DIM, over=[clock(19.87, stopped=True)], say=[("a6", .2)], pad=1.3, zoom=.02)
s.freeze("heart/n", 3.2, None, look=DIM, over=[clock(19.87, stopped=True), caption("40 kg", "刃を押した力（いちばん強い所）", .4, 900, 420, WHITE, 150), caption("18 km/h", "剣の速さ", 3.6, 1640, 420, WHITE, 150)], say=[("a7", .2)], pad=.4, zoom=.02)
s.freeze("heart/n", 3.2, None, look=DIM, over=[clock(19.87, stopped=True)], say=[("a8", .1)], pad=.3, zoom=.06)
s.freeze("heart/o", 3.4, None, look=DIM, over=[clock(19.94, stopped=True), caption("11 t ／ cm²", "刃先の、狭い所にかかった圧力", 1.6, W / 2 + 430, 430, GOLD, 170)], say=[("a9", .1)], pad=1.0, zoom=.04)
s.sound("boom", 1.6, -14, last=True)

# ==== 二 なぜ、よけなかった ====
s.chapter("2down")
ask("一", "なぜ、よけなかったのか", "b1", 19.94, 8.94, 9.0, 19.8)
s.music("rewind3", at=0, gain=-13, fade_in=.5)
s.clip("full/A", 9.0, None, look=LAB, over=[clock(9.0)], say=[("b2", .4)], pad=.8, gain=-3)
s.card(None, None, say=[("b3", .2)], pad=.3)
s.items[-1].make = lambda show, it: _run(vitals(8.0, 19.75, .3, 60, 8.5), it)
s.card(None, None, say=[("b4", .2), ("b5", None)], pad=.4)
s.items[-1].make = lambda show, it: _run(vitals(8.0, 19.75, -2.6, it.dur - 1.0), it)
s.card(None, None, say=[("b6", .2)], pad=.4)
s.items[-1].make = lambda show, it: _run(vitals(8.0, 19.75, -1, -.5), it, lambda f, t, d: box_around(f, t))
s.clip("heart/down", 7.0, None, look=LAB, over=[clock(16.0)], say=[("b7", .3)], pad=1.4, gain=-4)


def _run(draw, it, extra=None):
    for i in range(int(round(it.dur * FPS))):
        f = np.empty((H, W, 3), np.uint8)
        draw(f, i / FPS, it.dur)
        if extra:
            extra(f, i / FPS, it.dur)
        yield f


def box_around(f, t):
    a = ease((t - 1.2) / .4)
    for x0, y0, x1, y1 in ((1180, 800, 1640, 804), (1180, 876, 1640, 880), (1180, 800, 1184, 880), (1636, 800, 1640, 880)):
        box(f, x0, y0, x1, y1, GOLD, a)


# ==== 三 なぜ、気を失った ====
s.chapter("3head")
ask("二", "なぜ、気を失ったのか", "c1", 8.94, 8.0, 7.4, 9.6)
s.music("rewind", at=0, skip=8, gain=-13, fade_in=.5)
s.clip("head/fast", 0, 1.35, look=LAB, over=[clock(8.0)], gain=2)
s.clip("head/n", 0, 5.4, look=LAB, over=[clock(8.3, .1)], say=[("c2", .5)], gain=1)
s.clip("head/close", 0, None, look=LAB, over=[clock(8.5, .03)], say=[("c3", .3)], pad=.3, gain=-4, fill=True)
s.freeze("head/close", 5.2, None, look=LAB, over=[grains((3.0, 4.6, 5.9, 99, 99))], say=[("c4", .2)], pad=.2, zoom=1.2)
s.card(None, grains((-9, -9, -9, .2, 1.4)), say=[("c5", .2)], pad=.7)
s.card(None, None, say=[("c6", .2)], pad=.8)
s.items[-1].make = lambda show, it: _run(vitals(8.0, 9.2, .2, it.dur - 1.2), it)
s.sound("boom", 1.6, -15, last=True)
s.freeze("cuts/c", 1.8, None, look=LAB, over=[clock(8.53, stopped=True)], say=[("c7", .2)], pad=.3, zoom=.03)
s.clip("cuts/c", 1.0, None, look=LAB, over=[clock(8.48, .06), spin(8.48, 8.62, 0, 2.4)], say=[("c8", .3)], pad=.2, gain=0, fill=True)
s.clip("head/o", 2.0, None, look=LAB, over=[clock(8.5, .1), spin(8.5, 8.66, 0, 1.6)], say=[("c9", .2)], pad=.3, gain=0, fill=True)
s.freeze("head/n", 3.4, None, look=DIM, over=[clock(8.64, stopped=True)], say=[("c10", .3)], pad=1.0, zoom=.06)
s.freeze("cuts/fall", 0, None, look=LAB, over=[clock(8.45, stopped=True)], say=[("c11", .2)], pad=.2, zoom=.02)
s.clip("cuts/fall", 0, 4.15, look=LAB, over=[clock(8.45, .25)], say=[("c12", .8)], gain=0)
s.clip("cuts/falln", 0, None, look=LAB, over=[clock(8.45, .25)], say=[("c13", .3)], pad=.8, gain=-3, fill=True)

# ==== 四 なぜ、防げなかった ====
s.chapter("4race")
ask("三", "なぜ、防げなかったのか", "d1", 8.55, 8.2, 7.0, 8.6)
s.music("rewind2", at=0, skip=12, gain=-13, fade_in=.5)
s.freeze("race/side", 0, None, look=LAB, over=[clock(8.2, stopped=True)], say=[("d2", .3)], pad=.2, zoom=.04)
s.clip("race/side", 0, 4.75, look=LAB, over=[clock(8.2, .1)], say=[("d3", 1.2)], gain=1)
s.clip("race/top", 0, 4.75, look=LAB, over=[clock(8.2, .1)], gain=-2)
s.card(None, None, say=[("d4", .2), ("d5", None)], pad=.7)
s.items[-1].make = lambda show, it: _run(tips(8.36, 8.62, .3, it.dur * .72), it)
s.card(None, gap("剣が、頭に当たる", "刀が、剣に触れる", "0.03 秒", (GREEN_, BLUE_), ("エドガー", "ジン"), "まばたきの、およそ十分の一"), say=[("d6", .3)], pad=.6)
s.freeze("race/side", 3.5, None, look=LAB, over=[clock(8.55, stopped=True)], say=[("d7", .3)], pad=1.0, zoom=.12)

# ==== 五 なぜ、打ちに行った ====
s.chapter("5first")
ask("四", "なぜ、打ちに行ったのか", "e1", 8.55, 4.6, 4.6, 8.4)
s.music("rewind3", at=0, skip=10, gain=-13, fade_in=.5)
s.freeze("race/first", 0, None, look=LAB, over=[clock(4.6, stopped=True)], say=[("e2", .3)], pad=.3, zoom=.03)
s.clip("race/first", 0, 4.5, look=LAB, over=[clock(4.6, .5)], say=[("e3", .1)], gain=1)
s.clip("race/arm", 0, None, look=LAB, over=[clock(5.0, .12)], say=[("e4", .3)], pad=.4, gain=0, fill=True)
s.freeze("race/arm", 2.7, None, look=DIM, over=[clock(5.32, stopped=True)], say=[("e5", .2)], pad=.7, zoom=.05)
s.freeze("race/side", 3.5, None, look=DIM, over=[clock(8.55, stopped=True)], say=[("e6", .2)], pad=1.0, zoom=.08)

# ==== 結び ====
s.chapter("6again")
s.stop(-.2, .5)
rewind(0, 8.55, 4.7, say=[("f1", .4)])
s.music("rewind", at=0, gain=-12, fade_in=.5)


def beats(f, t, dur):
    strip(f, t)
    for at, line in ((5.12, "腕を打たれ、打ち返す"), (8.55, "頭を打たれる。ここで、終わっていた"), (19.87, "心臓が、止まる")):
        a = min(ease((t - at) / .2), 1 - ease((t - at - 2.6) / .4))
        if a > 0:
            box(f, 0, 836, W, 924, BACK, .62 * a)
            blend(f, text(line, 56, GOLD if at == 8.55 else WHITE, SANS, 700, shadow=6), W / 2, 880, a, "mm")


s.clip("full/B", 0, 20.2, look=LAB, over=[beats], gain=2)
s.stop(-.4, .4)
s.freeze("full/B", 20.2, None, look=DIM, over=[clock(19.94, stopped=True)], say=[("f2", .5)], pad=1.2)

s.chapter("7other")
s.music("ending", at=0, gain=-13, fade_in=1.0)
s.clip("other/A", 0, 2.6, look=LAB, over=NAMES, say=[("g1", .2)], gain=1)
s.clip("other/side", 0, 4.95, look=LAB, say=[("g2", .3)], gain=0)
s.card(None, gap("刀が、頭に当たる", "剣が、腕に触れる", "0.08 秒", (BLUE_, GREEN_), ("ジン", "エドガー"), "別の日の、二人"), say=[("g3", .2)], pad=.6)
s.clip("other/last", 0, None, look=LAB, say=[("g4", .3)], pad=.4, gain=-3, fill=True)


def end(f, t, dur):
    lab(f)
    for i, (first, second, ms, w) in enumerate((("エドガー", "ジン", "0.03 秒", 330), ("ジン", "エドガー", "0.08 秒", 880))):
        a, y, x0 = ease((t - .5 - i * 1.0) / .5), 400 + i * 220, 520
        c0, c1 = (GREEN_, BLUE_) if i == 0 else (BLUE_, GREEN_)
        box(f, x0, y - 1, x0 + w * a, y + 2, WHITE, a)
        blend(f, disc(14, c0), x0, y, a, "mm"), blend(f, disc(14, c1), x0 + w, y, a, "mm")
        blend(f, text(first, 44, c0, SANS, 700), x0 - 36, y, a, "rm")
        blend(f, text(second, 44, c1, SANS, 700), x0 + w + 36, y, a, "lm")
        blend(f, text(ms, 56, GOLD, SANS, 600), x0 + w / 2, y - 48, a, "mm")
    f[:] = (f * fade(t, dur, .4, 1.4)).astype(np.uint8)


s.card(None, end, say=[("g5", .5)], pad=3.4)
s.stop(-2.5, 2.5)
cli.main(s, T.LINES)
