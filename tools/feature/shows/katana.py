"""『刀が勝つとき』の組み立て。usage は cli.py。"""
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import katana_lines as T  # noqa: E402

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))

import csv  # noqa: E402
import json  # noqa: E402

from edit import *  # noqa: E402,F403
from edit import blend, box, disc, dim, ease, text  # noqa: E402

s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
HERE = os.path.dirname(os.path.abspath(__file__))
TAKES = {f"{n}/{t['name']}": t for n, f in json.load(open(f"{HERE}/katana_shots.json", encoding="utf-8"))["fights"].items() for t in f["takes"]}
LOOK = "colorbalance=rm=-.10:gm=-.01:bm=.10:rh=-.10:bh=.10,eq=contrast=1.05:gamma=1.22:saturation=0.78,vignette=PI/6"
DARK = LOOK + ",eq=brightness=-0.14:contrast=0.6:saturation=0.5"
BACK, PAPER, FAINT, GREY = (14, 17, 24), (238, 236, 228), (44, 50, 62), (150, 156, 168)
BLADE, BLOOD, LONG, SHIELD = (240, 240, 236), (206, 52, 44), (220, 184, 96), (96, 168, 112)
BOUTS = json.load(open(f"{T.ROOT}/scout/bouts.json"))  # 長い剣 72 番、盾 72 番の順
BLOODS = {0: [], 1: []}
for r in csv.DictReader(open(f"{T.ROOT}/scout/edgar33.body.csv", encoding="utf-8")):
    BLOODS[int(r["seat"])].append(float(r["blood_lost"]))


def ground(f):
    f[:] = BACK


def grid(steps, title=None, split=False):
    """百四十四番の並び（左が長い剣、右が盾。種の順）。steps は (時刻, 条件, 色): その時刻に、条件に合う番の色が変わる。"""
    def draw(f, t, dur):
        ground(f)
        if title:
            blend(f, text(title, 50, PAPER, SERIF, 700), W / 2, 130, 1, "mm")
        for i, b in enumerate(BOUTS):
            side, j = i // 72, i % 72
            x, y = 250 + side * 760 + (j % 9) * 82, 300 + (j // 9) * 72
            c, a = FAINT, ease((t - .1 - i * .006) / .2)
            for at, cond, color in steps:
                k = ease((t - at - j * .004) / .25)
                if k > 0 and cond(b):
                    c = tuple(int(p + (q - p) * k) for p, q in zip(c, color))
            blend(f, disc(22, c), x, y, a, "mm")
        if split:
            for x, n, c in ((578, "長い剣", LONG), (1338, "剣と盾", SHIELD)):
                blend(f, text(n, 42, c, SERIF, 700), x, 228, 1, "mm")
    return draw


def number(big, small, at=0.0, x=W / 2, y=930, color=PAPER, size=84, until=9e9):
    def over(f, t, dur):
        k = min(ease((t - at) / .3), 1 - ease((t - until) / .25))
        if k > 0:
            p, q = text(big, size, color, SERIF, 900), text(small, 40, GREY, SERIF, 600)
            w = p.shape[1] + q.shape[1] + 24
            blend(f, p, x - w / 2, y, k, "lm"), blend(f, q, x + w / 2, y + 10, k, "rm")
    return over


def both(*fs):
    def draw(f, t, dur):
        for g in fs:
            g(f, t, dur)
    return draw


def tag(s_, at=0.0, x=96, y=96, color=PAPER, size=54, hold=9e9):
    """画面の札（左上）。"""
    def over(f, t, dur):
        k = min(ease((t - at) / .25), 1 - ease((t - at - hold) / .25))
        if k > 0:
            p = text(s_, size, color, SERIF, 800, shadow=5)
            box(f, x - 26, y - size * .85, x + p.shape[1] + 26, y + size * .85, BACK, .7 * k)
            box(f, x - 26, y - size * .85, x - 18, y + size * .85, color, k)
            blend(f, p, x + 6, y, k, "lm")
    return over


slowmark = tag("ゆっくり", color=GREY, size=38, y=80)


def plate(name, sub, color, left=True):
    def over(f, t, dur):
        k, x, an = ease((t - .3) / .4), 120 if left else W - 120, "l" if left else "r"
        blend(f, text(name, 100, PAPER, SERIF, 900, stroke=5, stroke_color=BACK, shadow=6), x, 690, k, an + "m")
        blend(f, text(sub, 44, color, SERIF, 700, stroke=4, stroke_color=BACK, shadow=4), x, 800, k, an + "m")
    return over


def lengths(f, t, dur):
    """三本の長さ（刀 90 cm、長い剣 107 cm、片手の剣 93 cm と盾 45 cm）。"""
    ground(f)
    for i, (n, cm, c, at) in enumerate((("刀", 90, BLADE, .2), ("長い剣", 107, LONG, .7), ("剣", 93, SHIELD, 1.2))):
        y, k = 300 + i * 200, ease((t - at) / .5)
        blend(f, text(n, 60, PAPER, SERIF, 800), 420, y, ease((t - at + .1) / .3), "rm")
        x1 = 480 + cm * 7.6 * k
        box(f, 480, y - 7, x1, y + 7, c), box(f, 480 + 180, y - 34, 480 + 190, y + 34, c, k)
        blend(f, text(f"{cm} cm", 52, c, SERIF, 800), x1 + 30, y, k, "lm")
        if i == 2:
            blend(f, disc(171, tuple(int(v * .4) for v in SHIELD)), 1650, y - 40, ease((t - 1.7) / .4), "mm")
            blend(f, text("盾 45 cm", 46, PAPER, SERIF, 800), 1650, y - 40, ease((t - 1.9) / .4), "mm")


def sums(f, t, dur):
    """受けた 227 回の点。強く斬り返せた 5 回だけが白く残る。"""
    ground(f)
    for i in range(227):
        k = ease((t - .2 - i * .01) / .15)
        hit = i in (31, 78, 120, 169, 204)
        c = BLADE if hit else tuple(int(p + (q - p) * ease((t - 4.4) / .5)) for p, q in zip(GREY, FAINT))
        blend(f, disc(20 if hit and t > 4.6 else 15, c), 270 + (i % 24) * 60, 200 + (i // 24) * 62, k, "mm")
    number("227 回", "受けた", .4, y=860, until=4.2)(f, t, dur)
    number("5 回", "すぐ斬り返せた", 4.8, y=860)(f, t, dur)


def title(f, t, dur):
    ground(f)
    k = min(1, t / .3, (dur - t) / .5)
    blend(f, text("刀が勝つとき", 190, PAPER, SERIF, 900, spacing=.08), W / 2, 510, k, "mm")
    w = 900 * ease((t - .3) / .7)
    box(f, W / 2 - w / 2, 660, W / 2 + w / 2, 664, BLOOD, k)


def bloodbar(take, a):
    """一番まるごとの帯: 二人に残っている血と、時計。"""
    k0 = TAKES[take]

    def over(f, t, dur):
        g = k0["from"] + (a + t) * k0.get("speed", 1.0)
        for seat, n, c in ((0, "刀", BLADE), (1, "剣と盾", SHIELD)):
            left = 1 - BLOODS[seat][min(len(BLOODS[seat]) - 1, max(0, int(g * 60) - 1))]
            x = 70 if seat == 0 else W - 70 - 480
            box(f, x, 40, x + 480, 122, BACK, .7)
            blend(f, text(n, 38, c, SERIF, 800), x + 20, 68, 1, "lm")
            blend(f, text(f"血 {left * 100:.0f}%", 34, PAPER if left > .8 else BLOOD, SERIF, 700), x + 460, 68, 1, "rm")
            box(f, x + 20, 98, x + 460, 108, (60, 54, 56)), box(f, x + 20, 98, x + 20 + 440 * left, 108, BLOOD)
        box(f, W / 2 - 90, 40, W / 2 + 90, 122, BACK, .7)
        blend(f, text(f"{int(g)}", 60, PAPER, SERIF, 800), W / 2, 80, 1, "mm")
    return over


def shot(n, a=0.0, b=None, say=None, over=(), pad=.3, gain=0, fill=None, look=LOOK, at=None):
    """試合の秒で切る（at があれば、撮りの中の秒ではなく試合の秒）。"""
    k = TAKES[n]
    if at is not None:
        a, b = (at[0] - k["from"]) / k.get("speed", 1.0), None if at[1] is None else (at[1] - k["from"]) / k.get("speed", 1.0)
    s.clip(n, a, b, look=look, over=[*([slowmark] if k.get("speed", 1) < .2 else []), *over], say=say, pad=pad, gain=gain, fill=(b is None) if fill is None else fill)


def held(n, t, say, over=(), pad=.4, look=LOOK, zoom=.05):
    k = TAKES[n]
    s.freeze(n, (t - k["from"]) / k.get("speed", 1.0), None, look=look, over=list(over), say=say, pad=pad, zoom=zoom)


jin, lost, drawn = (lambda b: b["w"] == "jin"), (lambda b: b["w"] == "opp"), (lambda b: b["w"] == "draw")
LOST, WON = (92, 40, 40), BLADE

# ==== 冒頭 ====
s.chapter("0open")
shot("k68/A", at=(5.0, 7.6), gain=2)
s.music("maai", gain=-10, fade_in=1.0)
held("k68/A", 7.6, [("o1", .3)], look=DARK, pad=.6)
s.card(None, grid([(3.4, lost, LOST), (4.6, drawn, GREY), (6.2, jin, WON)]), say=[("o2", .3), ("o3", 3.6), ("o4", 7.0), ("o5", 8.8)], pad=.6)
s.card(3.6, title)
s.sound("boom", 0, -8, last=True)

# ==== 一 三本の剣 ====
s.chapter("1swords")
shot("k68/pj", say=[("p1", .3)], over=[plate("ジン", "刀", BLADE)], gain=-8)
s.card(None, lengths, say=[("p2", .6)], pad=1.4)
shot("k68/pk", say=[("p3", .3)], over=[plate("コンラート", "長い剣", LONG, False)], gain=-8)
shot("e52/pe", say=[("p4", .3)], over=[plate("エドガー", "剣と盾", SHIELD, False)], gain=-8)
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON)], split=True), say=[("p5", .8)], pad=.8)

# ==== 二 負け方 ====
s.chapter("2lose")
s.stop(-.2, 1.0)
shot("k68/A", at=(4.9, 7.4), say=[("a1", .1)], gain=2)
s.music("maai", skip=30, gain=-13, fade_in=.6)
shot("k68/s", at=(6.05, 6.46), say=[("a2", .4)])
held("k68/s", 6.46, [("a3", .1)], [tag("剣が先に、0.03秒", color=LONG)])
shot("k68/s", at=(6.46, 6.61), say=[("a4", .1)], fill=True)
shot("e52/A", at=(22.0, 25.2), say=[("a5", .2)], gain=2)
shot("e52/s", at=(23.05, 23.46), say=[("a6", 1.6)])
held("e52/s", 23.5, [("a7", .1)], [tag("止めて、0.04秒", color=SHIELD)])
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (.8, lambda b: not b["got"], BACK)], split=True), say=[("a8", .5)], pad=.5)

# ==== 二の続き 受ければいいのか ====
s.chapter("2uke")
held("k48/d", 6.1, [("u1", .4)], look=DARK, pad=.5)
s.card(None, sums, say=[("u2", .3), ("u3", None)], pad=1.0)
s.stop(-.3, .8)
shot("k48/d", at=(5.5, 7.0), gain=2)
s.music("maai", skip=44, gain=-13, fade_in=.6)
shot("k48/s", at=(6.1, 6.36), say=[("u4", .5)], fill=True)
held("k48/s", 6.365, [("u5", .1)], [tag("受けて、0.03秒", color=LONG)])
shot("k48/s", at=(6.36, 6.58), gain=2)
shot("e65/d", at=(9.3, 10.75), gain=2)
shot("e65/s", at=(9.88, 10.15), gain=2)
shot("e7/A", at=(5.3, 8.4), say=[("u6", .2)], gain=2)
shot("e7/s", at=(6.95, 7.18), gain=0)
held("e7/s", 7.185, [("u7", .1)], [tag("受けて、0.01秒", color=BLADE)])
shot("e7/s", at=(6.98, 7.38), say=[("u8", .1)], fill=True, pad=.5)
s.freeze("e7/s", (7.38 - 6.9) * 8, 2.9, look=LOOK, zoom=.05)
held("k68/pj", 4.0, [("a9", .3)], look=DARK, pad=.7)

# ==== 三 長い剣に勝つ ====
s.chapter("3long")
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (.6, lambda b: b["opp"] == "edgar", BACK), (3.4, lambda b: b["drop"] and b["opp"] == "konrad", LONG)], split=True), say=[("b1", .5)], pad=.6)
s.stop(-.4, 1.0)
shot("k59/A", at=(4.9, 7.6), gain=2)
s.music("maai", skip=12, gain=-13, fade_in=.6)
shot("k59/s", at=(6.12, 6.44), say=[("b2", .2)])
held("k59/s", 6.45, [("b3", .1), ("b4", None)], [tag("剣が先に、頭へ", color=LONG)])
shot("k59/s", at=(6.45, 6.53))
held("k59/s", 6.533, [("b5", .1)], [tag("0.08秒後、刀が腕へ", color=BLADE)])
shot("k59/sb", say=[("b6", .3)], pad=.2)
shot("k59/A", at=(5.6, 8.2), say=[("b7", .1)], gain=1, fill=True)
s.stop(.2, .8)
MONTAGE = [("k59/A", 6.58), ("k35/d", 6.98), ("d26/d", 7.47), ("d9/d", 9.65), ("d23/d", 10.08), ("d72/d", 11.45), ("d27/d", 15.90), ("d69/d", 20.68), ("d24/d", 20.81), ("d71/d", 46.72)]
s.music("maai_drive", gain=-10, fade_in=.1)
s.say("b8", at=.3)
for i, (n, t) in enumerate(MONTAGE):
    def count(f, q, dur, i=i):
        if q >= .5:
            blend(f, text("一二三四五六七八九十"[i], 230, PAPER, SERIF, 900, stroke=8, stroke_color=BLOOD, shadow=8), W - 230, 260, .4 + .6 * ease((q - .5) / .15), "mm")
    shot(n, at=(t - .5, t + .6), over=[count], gain=2)
s.stop(.1, .8)
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (0, lambda b: b["opp"] == "edgar", BACK), (0, lambda b: b["drop"] and b["opp"] == "konrad", LONG), (.3, lambda b: not b["drop"], (26, 30, 40))], split=True), say=[("b9", .4)], pad=1.0)
shot("k35/B", at=(8.0, 9.4), say=[("b10", .2)], gain=1, fill=False)
s.items[-1].dur = max(s.items[-1].dur, 1.4)
shot("k35/B", at=(9.4, None), say=[("b11", .1)], gain=1, pad=.6)
s.music("maai", skip=40, gain=-13, fade_in=.6)
shot("k59/B", at=(22.2, 24.6), say=[("b12", .1)], gain=1, fill=True)

# ==== 三の続き のこりの三番 ====
s.chapter("3rest")
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (0, lambda b: b["opp"] == "edgar", BACK), (0, lambda b: b["w"] != "jin", (26, 30, 40)), (.5, lambda b: b["drop"], (26, 30, 40)), (3.2, lambda b: b["seed"] in (46, 58) and b["opp"] == "konrad", LONG)], split=True), say=[("x1", .8), ("x2", None)], pad=.6)
s.stop(-.4, .8)
shot("k58/d", at=(6.5, 7.75), gain=2)
shot("k58/B", at=(19.6, 23.4), say=[("x3", .8)], gain=2, fill=True)
s.music("comic", gain=-12, fade_in=.05)
shot("k46/B", at=(23.4, 25.6), gain=2)
shot("k58/B", at=(23.2, 25.3), say=[("x4", .6)], gain=2, fill=True)
held("k58/B", 25.0, [("x5", .4)], look=DARK, pad=.8)
s.stop(-.3, .6)
shot("k5/B", at=(50.6, 56.7), say=[("x6", .2)], gain=2)
s.music("maai", skip=40, gain=-13, fade_in=.6)

# ==== 四 盾に勝つ ====
s.chapter("4shield")
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (.4, lambda b: b["opp"] == "konrad", BACK)], split=True), say=[("c1", .5), ("c2", None)], pad=.5)
s.stop(-.4, 1.0)
shot("e53/A", at=(4.9, 8.6), gain=2)
s.music("maai", skip=20, gain=-13, fade_in=.6)
held("e53/A", 8.6, [("c3", .1)], look=DARK)
held("e53/s", 6.76, [("c4", .2)])
shot("e53/s", at=(6.76, 7.15), say=[("c5", .5)])
held("e53/s", 7.15, [("c6", .1)], [tag("盾が、横へ", color=SHIELD)])
shot("e53/s", at=(7.15, 7.5), say=[("c7", 1.0)])
shot("e53/sb", say=[("c8", .4)], pad=.5)
s.stop(-.2, .8)
shot("e54/A", at=(16.6, 18.7), say=[("c9", .1)], gain=2, fill=True)
s.music("maai", skip=50, gain=-13, fade_in=.6)
shot("e54/s", at=(17.5, 17.795))
held("e54/s", 17.796, [("c10", .1)], [tag("刀が先に、0.016秒", color=BLADE)])
shot("e56/A", at=(13.4, 15.6), gain=2)
shot("e56/s", at=(14.25, 14.518))
held("e56/s", 14.52, [("c11", .1)], [tag("剣が先に、0.016秒", color=SHIELD)])
shot("e56/s", at=(14.52, 14.74), say=[("c12", .2)], fill=True)
held("e54/s", 17.81, [("c13", .2)], look=DARK, pad=.9)

# ==== 五 一番まるごと ====
s.chapter("5whole")
s.stop(-.3, 1.0)
E33 = lambda n, a, b, **k: shot(f"e33/{n}", at=(a, b), over=[bloodbar(f"e33/{n}", a)], gain=3, **k)
s.say("d1", at=.2), s.say("d2", at=2.9)
E33("L", 2.4, 5.4)
for n, a, b in (("A", 5.4, 13.4), ("L", 13.4, 20.0)):
    E33(n, a, b)
s.music("maai_drive", at=-2.0, gain=-15, fade_in=4)
for n, a, b in (("A", 20.0, 28.6), ("L", 28.6, 36.6), ("A", 36.6, 41.2)):
    E33(n, a, b)
s.stop(-2.4, 1.6)
held("e33/A", 41.2, [("d3", .4)], look=DARK, pad=.3)
s.music("maai", skip=8, gain=-13, fade_in=.6)
shot("e33/s1", at=(11.02, 11.46), say=[("d4", .2)], fill=True)
shot("e33/s2", at=(13.75, 14.4), say=[("d5", .5)], fill=True)
shot("e33/j", at=(33.4, 38.9), say=[("d6", .2)], gain=-4, over=[bloodbar("e33/j", 0)])
shot("e33/s4", at=(39.22, 39.45), say=[("d7", .1)], fill=True)
shot("e33/s4", at=(39.45, 39.575), say=[("d8", .1)], fill=True)
held("e33/s4", 39.578, [("d9", .1)])
held("e33/s4", 39.66, [("d10", .1)], look=DARK, zoom=.08)
s.stop(-.6, .5)
shot("e33/s4", at=(39.66, 39.93), say=[("d11", .5)], gain=2)
shot("e33/s4b", pad=0, gain=2)

# ==== 結び ====
s.chapter("6last")
s.music("maai", skip=0, gain=-10, fade_in=1.0)
s.card(None, grid([(0, lost, LOST), (0, drawn, GREY), (0, jin, WON), (.7, lambda b: not b["head"], (26, 30, 40)), (5.6, lambda b: b["head"], (26, 30, 40)), (5.6, lambda b: not b["head"] and b["w"] == "opp", LOST), (5.6, lambda b: not b["head"] and b["w"] == "jin", WON)], split=True), say=[("e1", .5), ("e2", 6.0)], pad=.9)
shot("k59/sb", at=(6.42, 6.6), look=DARK, gain=-8, say=[("e3", .3)], fill=True)
shot("e53/s", at=(6.95, 7.4), look=DARK, gain=-8)
shot("e33/w", say=[("e4", .5)], gain=-6, pad=.8)
s.card(None, both(grid([(0, lambda b: True, (26, 30, 40)), (.8, jin, WON)])), say=[("e5", 1.0)], pad=2.6)
s.stop(-1.8, 1.8)
cli.main(s, T.LINES)
