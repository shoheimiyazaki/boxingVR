"""『六台目』（一人称ホラー・見つかった録画）の組み立て。usage は cli.py。"""
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import numpy as np  # noqa: E402
import rokuga_lines as T  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
s.radio = {k for k in T.LINES if k.startswith("r")}
WHITE, REC, GREY = (228, 232, 226), (222, 46, 38), (120, 124, 122)
CAM = "eq=contrast=1.12:brightness=0.035:saturation=0.86:gamma=1.22,rgbashift=rh=2:bh=-2,noise=alls=13:allf=t,vignette=PI/4.4"
CCTV = "eq=contrast=1.1:brightness=0.03:gamma=1.2:saturation=0.25,noise=alls=16:allf=t,vignette=PI/5"
BRIGHT = "eq=contrast=1.05:brightness=0.09:gamma=1.75:saturation=0.8,noise=alls=8:allf=t,vignette=PI/4.4"  # 暗がりを持ち上げた絵
FEET = "eq=contrast=1.06:brightness=0.03:gamma=1.3:saturation=0.9,noise=alls=12:allf=t,vignette=PI/4.6"
DARK = (5, 6, 6)
_rng = np.random.default_rng(6)


def tear(f, k):
    """横にずれる乱れ。k は強さ 0..1。"""
    for _ in range(int(3 + 9 * k)):
        y, h = int(_rng.integers(0, H - 60)), int(_rng.integers(6, 60))
        f[y:y + h] = np.roll(f[y:y + h], int(_rng.normal(0, 160 * k)), axis=1)
    if k > .5:
        y = int(_rng.integers(0, H - 24))
        f[y:y + 20] = _rng.integers(20, 210, (20, W, 1), np.uint8)


def hud(n, clock, at=0.0, speed=1.0, bat=60, hits=(), dead=None):
    """録画の画面の字: 番号・時刻・電池。hits は乱れる時刻、dead はそこから先が途切れ途切れになる時刻（どちらも素材の秒）。"""
    h0, m0, s0 = clock

    def over(f, t, dur):
        now = at + t * speed
        for x in (*hits, *((dead + i * .37 for i in range(12)) if dead is not None else ())):
            if 0 <= now - x < .16:
                tear(f, 1 - (now - x) / .22)
        if t < .14:
            tear(f, .8)
        sec = h0 * 3600 + m0 * 60 + s0 + now
        if int(t * 1.6) % 2 == 0:
            blend(f, disc(13, REC), 92, 88, 1, "mm")
        blend(f, text("REC", 38, WHITE, SANS, 700, spacing=.12, shadow=2), 118, 84, .92, "lm")
        blend(f, text(n, 38, WHITE, SANS, 500, spacing=.08, shadow=2), 232, 84, .92, "lm")
        blend(f, text(f"{int(sec // 3600) % 24:02d}:{int(sec // 60) % 60:02d}:{sec % 60:05.2f}", 38, WHITE, SANS, 500, spacing=.06, shadow=2), W - 84, 84, .92, "rm")
        box(f, W - 176, 122, W - 88, 124, WHITE, .8), box(f, W - 176, 156, W - 88, 158, WHITE, .8), box(f, W - 178, 122, W - 176, 158, WHITE, .8), box(f, W - 90, 122, W - 88, 158, WHITE, .8)
        box(f, W - 172, 127, W - 172 + 80 * bat / 100, 153, WHITE if bat > 15 else REC, .75)
        for x, y, dx, dy in ((64, 56, 1, 1), (W - 64, 56, -1, 1), (64, H - 56, 1, -1), (W - 64, H - 56, -1, -1)):
            box(f, min(x, x + 46 * dx), min(y, y + 3 * dy), max(x, x + 46 * dx), max(y, y + 3 * dy), WHITE, .5)
            box(f, min(x, x + 3 * dx), min(y, y + 46 * dy), max(x, x + 3 * dx), max(y, y + 46 * dy), WHITE, .5)
    return over


def cctv(place, clock, at=0.0):
    h0, m0, s0 = clock

    def over(f, t, dur):
        f[::3] = (f[::3] * .72).astype(np.uint8)
        if t < .1:
            tear(f, .6)
        sec = h0 * 3600 + m0 * 60 + s0 + at + t
        blend(f, text(place, 34, WHITE, SANS, 500, spacing=.1, shadow=2), 74, 70, .9)
        blend(f, text(f"{int(sec // 3600) % 24:02d}:{int(sec // 60) % 60:02d}:{int(sec % 60):02d}", 34, WHITE, SANS, 500, spacing=.08, shadow=2), W - 74, 70, .9, "rt")
    return over


def note(s_, x, y, w=0, h=0, at=.0):
    """係の書き込み: 四角と短い字。"""
    def over(f, t, dur):
        a = ease((t - at) / .25)
        if a <= 0:
            return
        if w:
            for x0, y0, x1, y1 in ((x - w, y - h, x + w, y - h + 3), (x - w, y + h - 3, x + w, y + h), (x - w, y - h, x - w + 3, y + h), (x + w - 3, y - h, x + w, y + h)):
                box(f, x0, y0, x1, y1, REC, a)
        blend(f, text(s_, 34, WHITE, SANS, 600, shadow=3, spacing=.05), x, y + h + 14, a, "mt")
    return over


def zoomed(take, at, dur, cx, cy, k0, k1, look, over=(), say=None, pad=.6):
    """1 コマを止めて、ある所へ寄る。"""
    path = f"{s.root}/clips/{take}.mp4"

    def make(show, it):
        im = Image.fromarray(still(path, at, look))
        n = int(round(it.dur * FPS))
        for i in range(n):
            k = k0 * (k1 / k0) ** ease(i / n * 1.2)
            w, h = W / k, H / k
            x, y = min(max(cx - w / 2, 0), W - w), min(max(cy - h / 2, 0), H - h)
            yield np.asarray(im.resize((W, H), Image.BICUBIC, (x, y, x + w, y + h))).copy()
    return s.put(dur, make, say=say, over=over, pad=pad, name=take + " (寄り)")


def black(f, t=0, dur=0):
    f[:] = DARK


def shelf(on):
    """六台のカメラの一覧。on は点いている番号。"""
    def draw(f, t, dur):
        black(f)
        k = fade(t, dur, .4, .3)
        for i in range(6):
            x, y = 330 + i * 252, 500
            lit = i in on
            box(f, x - 88, y - 60, x + 88, y + 60, (30, 32, 32) if lit else (12, 13, 13), k)
            blend(f, disc(30, (70, 78, 80) if lit else (24, 26, 26)), x, y, k, "mm")
            blend(f, disc(15, (10, 12, 14)), x, y, k, "mm")
            if lit and int(t * 1.6 + i) % 2 == 0:
                blend(f, disc(6, REC), x + 66, y - 40, k, "mm")
            blend(f, text(f"{i + 1}番", 40, WHITE if lit else (70, 74, 74), SANS, 600), x, y + 112, k, "mm")
    return draw


def tape(n, place, clock):
    def draw(f, t, dur):
        black(f)
        if t < .2 or dur - t < .12:
            tear(f, .5)
        k = fade(t, dur, .05, .1)
        blend(f, text(f"{n}", 210, WHITE, SANS, 300), W / 2 - 40, 470, k, "rm")
        blend(f, text("番", 92, GREY, SANS, 400), W / 2 - 16, 510, k, "lm")
        blend(f, text(place, 46, WHITE, SANS, 500, spacing=.24), W / 2, 670, k * ease((t - .4) / .4), "mm")
        blend(f, text(clock, 36, GREY, SANS, 400, spacing=.2), W / 2, 740, k * ease((t - .7) / .4), "mm")
    return draw


def cut_to_tape(n, place, clock, say):
    s.stop(-.1, .3)
    s.sound("static", 0, -8)
    s.card(None, tape(n, place, clock), say=[(say, .5)], pad=.5)


# ==== 冒頭 ====
s.chapter("0open")
s.card(1.0, black)
s.music("dread", at=0, gain=-11, fade_in=2.5, last=True)
s.card(None, shelf(range(6)), say=[("o1", .5)], pad=.5)
s.sound("tock", 0, -6)
s.card(None, shelf(range(5)), say=[("o2", .5)], pad=1.0)
s.sound("static", 0, -10)
s.clip("press/r", .3, 1.4, look=CAM, over=[hud("二番", (1, 12, 40), .3, bat=48)], gain=-3)
s.clip("diner/low", 5.0, 6.6, look=FEET, over=[cctv("", (2, 40, 5))], gain=-3)
s.clip("demo2/r", 1.0, 2.2, look=CAM, over=[hud("三番", (1, 47, 3), 1.0, bat=71)], gain=-3)
s.sound("sting", 0, -6)


def title(f, t, dur):
    black(f)
    if t < .18 or abs(t - 2.1) < .06:
        tear(f, .7)
    k = fade(t, dur, .02, .5)
    blend(f, text("六台目", 190, WHITE, weight=900, spacing=.22), W / 2, 480, k, "mm")
    blend(f, text("その夜の、録画について", 42, GREY, weight=600, spacing=.35), W / 2, 670, ease((t - 1.2) / .8) * k, "mm")


s.card(4.6, title)
s.card(None, black, say=[("o3", .3)], pad=.6)

# ==== 一番 駅 ====
s.chapter("1station")
C1 = (0, 21, 14)
cut_to_tape(1, "駅のホーム", "0:21", "a1")
s.music("rain", at=0, gain=-16, fade_in=.6)
s.clip("station_q/q", 0, 11.8, look=CAM, over=[hud("一番", C1, 0, bat=82)], say=[("ra1", .9), ("ra2", 7.0)], gain=-2)
s.clip("station_q/q", 11.0, 11.9, look=CAM, over=[hud("一番", C1, 11.0, bat=82)], gain=-2, fill=True)
s.freeze("station_q/q", 11.8, None, look=CAM, over=[hud("一番", C1, 11.8, 0, bat=82)], say=[("ra3", .1)], pad=.5, zoom=.015)
s.stop(-.1, .2)
s.freeze("station_q/q", 11.8, None, look=CAM + ",hue=s=0", say=[("a2", .5)], pad=.4, zoom=0)
s.sound("tock", 0, -6)
zoomed("station_q/q", 10.6, None, 1001, 505, 1, 6, BRIGHT, say=[("a3", .1)], pad=1.2)
s.music("dread2", at=-2.2, gain=-10, fade_in=1.5)
zoomed("station_q/q", 4.0, None, 1784, 555, 1.2, 4.5, BRIGHT, over=[], say=[("a4", .3)], pad=.7)
s.music("chase", at=0, gain=-11, fade_in=.2)
s.clip("station/r", 0, 7.9, look=CAM, over=[hud("一番", (0, 21, 29), 0, bat=81, hits=(3.0, 3.97, 4.58, 5.5))], say=[("ra4", .5)], gain=3)
s.clip("station/r", 7.9, 10.6, look=CAM, over=[hud("一番", (0, 21, 29), 7.9, bat=80, dead=9.1)], gain=3)
s.stop(-.3, .3)
s.sound("static", 0, -6)
s.card(1.2, black)
s.music("tape", at=0, gain=-24, fade_in=.3)
s.clip("station2/cc", 0, None, look=CCTV, over=[cctv("ホーム　東", (0, 21, 29))], say=[("a6", .2), ("a5", 2.9)], gain=-8, pad=.4)
s.clip("station2/cc", 5.6, None, look=CCTV, over=[cctv("ホーム　東", (0, 21, 29), 5.6)], say=[("a7", .2)], gain=-4, pad=1.8)
s.card(None, black, say=[("a8", .2)], pad=.5)

# ==== 二番 工場 ====
s.chapter("2press")
C2 = (1, 12, 20)
cut_to_tape(2, "夜の工場", "1:12", "b1")
s.music("dread3", at=0, gain=-11, fade_in=1.0)
s.clip("press_q/q", 0, 11.8, look=CAM, over=[hud("二番", C2, 0, bat=49)], say=[("rb1", .7), ("rb2", 6.2)], gain=1)
s.clip("press_q/close", 0, None, look=CAM, over=[hud("二番", C2, 12, bat=49)], say=[("rb3", .5)], pad=1.2, gain=1)
s.stop(-1.0, .4)
s.freeze("press_q/close", 4.4, None, look=CAM, over=[hud("二番", C2, 16.4, 0, bat=49)], say=[("b2", .5)], pad=.6, zoom=.05)
s.clip("press/r", 0, 3.6, look=CAM, over=[hud("二番", (1, 12, 40), 0, bat=48, hits=(1.31, 1.68, 2.48))], gain=5)
zoomed("press/r", 1.24, None, 900, 480, 1, 1.5, CAM, over=[hud("二番", (1, 12, 40), 1.24, 0, bat=48)], say=[("b3", .4)], pad=.5)
s.music("dread2", at=-1.5, skip=10, gain=-10, fade_in=1.5)
s.clip("press/r", 7.4, None, look=CAM, over=[hud("二番", (1, 12, 40), 7.4, bat=48)], say=[("b4", .2)], pad=.5, gain=6)
s.sound("static", 0, -14)
s.clip("press/cc", 3.0, None, look=CCTV, over=[cctv("プレス　搬送", (1, 12, 41), 3.0)], say=[("b5", .3), ("b6", 3.4)], pad=.7, gain=-3)
s.clip("press/end", .4, 4.6, look=CCTV, over=[cctv("プレス　出口", (1, 12, 52), .4)], gain=3)
s.stop(-1.2, .2)
s.card(None, black, say=[("b7", .8)], pad=.8)

# ==== 三番 解体現場 ====
s.chapter("3demo")
cut_to_tape(3, "解体中のビル", "1:46", "c1")
s.music("dread", at=0, skip=22, gain=-11, fade_in=1.0)
s.clip("demo_q2/q", 0, None, look=CAM, over=[hud("三番", (1, 46, 50), 0, bat=72)], say=[("rc1", .4), ("rc2", 4.4)], pad=.35, gain=0)
s.stop(-.2, .3)
s.music("chase", at=0, skip=6, gain=-12, fade_in=.05)
s.clip("demo2/r", 0, 7.4, look=CAM, over=[hud("三番", (1, 47, 2), 0, bat=71, hits=(2.1, 2.8, 5.63), dead=5.8)], gain=4)
s.stop(-.4, .3)
s.sound("static", 0, -10)
s.clip("demo/cc", 0, None, look=CCTV, over=[cctv("解体現場　二階", (1, 47, 2))], say=[("c2", 1.0)], pad=.7, gain=-4)
s.clip("demo2/slow", 0, None, look=CAM, over=[hud("三番", (1, 47, 2), 2.4, .25, bat=71)], say=[("c3", .1), ("c4", 1.5)], pad=.2, gain=2, fill=True)
s.clip("demo2/r", 6.2, 7.4, look=CAM, over=[hud("三番", (1, 47, 2), 6.2, bat=70)], gain=-3)
s.freeze("demo2/r", 7.35, None, look=CAM, over=[hud("三番", (1, 47, 2), 7.35, 0, bat=70)], say=[("c5", .2)], pad=1.0, zoom=.05)

# ==== 四番 食堂 ====
s.chapter("4diner")
C4 = (2, 40, 0)
cut_to_tape(4, "閉店した食堂", "2:40", "d1")
s.music("dread3", at=0, skip=14, gain=-14, fade_in=2)
s.clip("diner/r1", 0, None, look=CAM, over=[hud("四番", C4, 0, bat=33)], say=[("rd1", .5), ("rd2", 3.2)], pad=1.0, gain=1)
s.clip("diner/r1", 6.9, 7.9, look=CAM, over=[hud("四番", C4, 6.9, bat=33)], gain=1)
s.clip("diner/low", 0, None, look=FEET, over=[cctv("", (2, 40, 4))], say=[("d2", .3), ("d3", None)], pad=.6, gain=0)
s.clip("diner/r2", 0, 8.0, look=CAM, over=[hud("四番", C4, 10, bat=32, hits=(4.87,))], say=[("rd3", 5.6)], gain=2)
s.clip("diner/low2", .4, None, look=FEET, over=[cctv("", (2, 40, 13), .4)], say=[("d4", .3)], pad=.2, gain=0, fill=True)
s.clip("diner/r3", 0, 6.0, look=CAM, over=[hud("四番", C4, 25, bat=30)], say=[("rd4", 1.2)], gain=1)
s.stop(0, .3)
s.clip("diner/cc", 5.8, 8.4, look=CCTV, over=[cctv("食堂", (2, 40, 24), 5.8)], gain=2)
s.freeze("diner/cc", 8.3, None, look=CCTV, over=[], say=[("d5", .3)], pad=1.0, zoom=.05)

# ==== 五番 建設現場 ====
s.chapter("5build")
cut_to_tape(5, "建設中のビル", "3:05", "e1")
s.music("chase", at=0, gain=-13, fade_in=.3)
s.clip("surv/r", 0, 9.0, look=CAM, over=[hud("五番", (3, 5, 8), 0, bat=57, hits=(.64, 1.15))], say=[("re1", .25)], gain=2)
s.clip("surv/r", 9.0, None, look=CAM, over=[hud("五番", (3, 5, 8), 9.0, bat=57)], say=[("e2", .1)], pad=.1, gain=0)
s.clip("surv/r2", 3.8, 7.6, look=CAM, over=[hud("五番", (3, 5, 8), 21.8, bat=56)], gain=1)
s.stop(-.6, .8)
s.freeze("surv/r2", 7.6, None, look=CAM, over=[hud("五番", (3, 5, 8), 25.6, 0, bat=56)], say=[("e3", .4)], pad=.9)
s.music("tape", at=0, gain=-24, fade_in=.3)
s.card(None, shelf(range(5)), say=[("e4", .4)], pad=.5)
s.card(None, black, say=[("re2", .3)], pad=1.4)

# ==== 六番 ====
s.chapter("6sixth")
s.card(None, shelf(range(5)), say=[("f1", .3)], pad=.7)
s.sound("beep", 0, -4)
s.card(None, shelf(range(6)), say=[("f2", .6)], pad=.6)
s.stop(-.2, .3)
s.sound("static", 0, -6)
s.music("dread2", at=0, gain=-10, fade_in=1.5)
C6 = (0, 21, 29)
s.clip("station/b", 0, .9, look=CAM, over=[hud("六番", C6, 0, bat=99)], gain=-2)
s.freeze("station/b", .9, None, look=CAM, over=[hud("六番", C6, .9, 0, bat=99)], say=[("f3", .3), ("f4", None)], pad=.4, zoom=.3)
s.clip("station/b", .9, 2.1, look=CAM, over=[hud("六番", C6, .9, bat=99)], gain=-2)
zoomed("station/b", 2.1, None, 950, 560, 1, 2.6, BRIGHT, over=[hud("六番", C6, 2.1, 0, bat=99)], say=[("f5", .3)], pad=.5)
s.sound("sting", 0, -10)
s.freeze("station/b", 2.6, None, look=CAM, over=[hud("六番", C6, 2.6, 0, bat=99)], say=[("f6", .5)], pad=.6, zoom=.1)
s.clip("station/b", 2.6, 6.8, look=CAM, over=[hud("六番", C6, 2.6, bat=99, hits=(3.0, 3.97, 5.5))], gain=3)


def both(show, it):
    """左に一番、右に六番。同じ時刻。"""
    a, b = decode(f"{show.root}/clips/station/r.mp4", 0, it.dur, CAM), decode(f"{show.root}/clips/station/b.mp4", 0, it.dur, CAM)
    for x, y in zip(a, b):
        f = np.zeros_like(x)
        f[270:810, :954] = x[::2, ::2][:, :954]
        f[270:810, 966:] = y[::2, ::2][:, 6:]
        yield f


def pair_tags(f, t, dur):
    for n, x in (("一番", 40), ("六番", 1006)):
        blend(f, text(n, 40, WHITE, SANS, 600, spacing=.1), x, 200, 1)
    sec = 21 * 60 + 29 + min(t, 6.6)
    blend(f, text(f"00:{int(sec // 60):02d}:{sec % 60:05.2f}", 40, WHITE, SANS, 500, spacing=.08), W - 40, 200, 1, "rt")


s.put(6.4, both, over=[pair_tags], say=[("f7", .3)], audio=f"{T.ROOT}/clips/station/b.wav", gain=0, name="二つ並べ")
s.stop(-.2, .4)
s.card(None, black, say=[("f8", .6)], pad=1.6)

# ==== 終わり ====
s.chapter("7last")
s.music("tape", at=0, gain=-22, fade_in=.3)
s.card(None, black, say=[("g1", .2)], pad=.3)
s.card(None, shelf({5}), say=[("g2", .3)], pad=.9)
s.sound("static", 0, -8)
s.music("dread", at=0, skip=8, gain=-9, fade_in=.8)
C7 = (23, 48, 2)
s.clip("last/b", 0, .9, look=CAM, over=[hud("六番", C7, 0, bat=99)], gain=0)
s.freeze("last/b", .9, None, look=CAM, over=[hud("六番", C7, .9, 0, bat=99)], say=[("g3", .5), ("g4", .5 + 1.4 + 1.2)], pad=.9, zoom=.3)
s.clip("last/b", .9, 3.75, look=CAM, over=[hud("六番", C7, .9, bat=99, hits=(3.5,))], gain=5)
s.stop(0, .02)
s.sound("static", 0, -2)


def end(f, t, dur):
    black(f)
    if t < .12:
        tear(f, .9)
    if t < dur - 1.2:
        if int(t * 1.6) % 2 == 0:
            blend(f, disc(13, REC), 92, 88, 1, "mm")
        blend(f, text("REC", 38, WHITE, SANS, 700, spacing=.12), 118, 84, .92, "lm")
        blend(f, text("六番", 38, WHITE, SANS, 500, spacing=.08), 232, 84, .92, "lm")


s.card(6.0, end)
cli.main(s, T.LINES)
