"""『八度目のカウント』（ボクシング。八回倒れて七回立った一戦を、一ラウンドずつ読む）の組み立て。usage は cli.py。"""
import csv
import json
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import toro_lines as T  # noqa: E402
from edit import *  # noqa: E402,F403
from edit import blend, box, disc, dim, ease, text  # noqa: E402

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
HERE = os.path.dirname(os.path.abspath(__file__))
TAKES = {t["name"]: t for f in json.load(open(f"{HERE}/toro_shots.json", encoding="utf-8"))["fights"].values() for t in f["takes"]}
LOOK = "colorlevels=romax=0.80:gomax=0.84:bomax=0.88,eq=contrast=1.02:gamma=1.2:saturation=1.1,vignette=PI/7"
DARK = LOOK + ",eq=brightness=-0.16:contrast=0.55:saturation=0.5"
BACK, CREAM, FAINT, GREY = (24, 17, 15), (246, 238, 222), (58, 44, 38), (170, 154, 138)
TORO, YOAN, GOLD = (226, 66, 48), (64, 128, 236), (232, 186, 92)
F = lambda n: ("main/" if n[0] in "AL" and n[1:].isdigit() else "add/" if n == "k4" else "slow/") + n

# ---- 試合の記録 ----
ROUNDS = [(0, 50.35), (60.36, 110.71), (120.72, 171.07), (181.08, 231.43), (241.43, 291.79), (301.79, 327.58)]
DOWNS = [(80.10, 80.10, 86.52), (130.64, 130.64, 138.26), (145.317, 145.317, 162.033), (189.383, 189.383, 194.31), (217.2, 217.2, 231.63), (246.95, 250.31, 253.36), (286.15, 289.51, 291.44), (310.80, 310.80, 999)]
ONE = 1.678  # 数えの一つの間 [s]
BREATH = {0: [], 1: []}
for r in csv.DictReader(open(f"{T.ROOT}/scout/ry1.body.csv", encoding="utf-8")):
    BREATH[int(r["seat"])].append(float(r["stamina"]))
HITS = [(float(r["time"]), r["attacker"] == "blue") for r in csv.DictReader(open(f"{T.ROOT}/scout/ry1.hits.csv", encoding="utf-8")) if r["kind"] == "Hit" and r["zone"] not in ("Guard", "Elbow")]
breath = lambda seat, t: BREATH[seat][min(len(BREATH[seat]) - 1, max(0, int(t * 60) - 1))]
landed = lambda seat, a, b: sum(1 for t, w in HITS if w == bool(seat) and a <= t < b)


def when(take, a):
    k = TAKES[take]
    return k["from"] + a * k.get("speed", 1.0), k.get("speed", 1.0)


# ---- 画面の部品 ----
def pill(f, x0, y0, x1, y1, v, color):
    box(f, x0, y0, x1, y1, (52, 44, 42), .9)
    box(f, x0, y0, x0 + (x1 - x0) * max(0.0, min(1.0, v)), y1, color)


def board(take, a, still=False):
    """上の帯: 名前・息・倒れた回数と、ラウンドの時計。"""
    start, speed = when(take, a)
    rnd = max(i for i, (b, _) in enumerate(ROUNDS) if start >= b - .4)

    def over(f, t, dur):
        g = start if still else start + t * speed
        for seat, (name, c) in enumerate((("エル・トロ", TORO), ("ヨアンドリ", YOAN))):
            x = 60 if seat == 0 else W - 60 - 560
            box(f, x, 36, x + 560, 122, BACK, .74)
            box(f, x if seat == 0 else x + 550, 36, x + 10 if seat == 0 else x + 560, 122, c)
            blend(f, text(name, 40, CREAM, SANS, 800), x + (32 if seat == 0 else 528), 66, 1, "lm" if seat == 0 else "rm")
            tx = x + 32 if seat == 0 else x + 208
            blend(f, text("息", 26, GREY, SANS, 700), tx, 101, 1, "lm")
            pill(f, tx + 38, 95, tx + 320, 107, breath(seat, g), c)
            for i in range(sum(1 for d in DOWNS if seat == 0 and g >= d[1])):
                blend(f, disc(8, GOLD), x + 290 + i * 30, 66, 1, "mm")
        left = max(0, ROUNDS[rnd][1] - g) if rnd < 5 else max(0, 352.15 - g)
        box(f, W / 2 - 150, 36, W / 2 + 150, 122, BACK, .74)
        blend(f, text(f"第{'一二三四五六'[rnd]}ラウンド", 34, CREAM, SANS, 700), W / 2, 62, 1, "mm")
        blend(f, text(f"{math.ceil(left)}", 38, GOLD, SANS, 800), W / 2, 100, 1, "mm")
    return over


def count(take, a):
    """倒れている間の数え。"""
    start, speed = when(take, a)

    def over(f, t, dur):
        g = start + t * speed
        for floor, called, up in DOWNS:
            n = int((g - floor) / ONE)
            if called <= g < up and 1 <= n <= 10:
                p = ease((g - floor - n * ONE) / .18)
                blend(f, text("〇一二三四五六七八九十"[n], int(250), CREAM, SERIF, 900, stroke=8, stroke_color=(150, 30, 22), shadow=8), W - 250, 560 - 30 * (1 - p), .35 + .65 * p, "mm")
    return over


def slowmark(f, t, dur):
    box(f, 60, 40, 316, 106, BACK, .74)
    box(f, 60, 40, 70, 106, GOLD)
    blend(f, text("もう一度", 40, CREAM, SANS, 800), 194, 72, 1, "mm")


def note(s_, at=0.0, x=W / 2, y=190, size=72, color=CREAM, hold=9e9):
    def over(f, t, dur):
        k = min(ease((t - at) / .25), 1 - ease((t - at - hold) / .25))
        if k > 0:
            blend(f, text(s_, size, color, SANS, 800, stroke=6, stroke_color=BACK, shadow=5), x, y, k, "mm")
    return over


def paper(f):
    f[:] = BACK
    box(f, 0, 0, W, 10, TORO), box(f, 0, H - 10, W, H, YOAN)


def tally(upto, reveal=.4, total=False):
    """きれいに当てた数を、ラウンドごとの柱で（左へ赤、右へ青）。"""
    def draw(f, t, dur):
        paper(f)
        blend(f, text("きれいに当てた数", 54, CREAM, SANS, 800), W / 2, 100, 1, "mm")
        blend(f, text("エル・トロ", 44, TORO, SANS, 800), W / 2 - 130, 180, 1, "rm")
        blend(f, text("ヨアンドリ", 44, YOAN, SANS, 800), W / 2 + 130, 180, 1, "lm")
        for i in range(upto + 1):
            y, k = 262 + i * 100, ease((t - reveal) / .6) if i == upto else 1
            blend(f, text(f"{i + 1}", 40, GREY, SANS, 700), W / 2, y, 1, "mm")
            for seat, c in ((0, TORO), (1, YOAN)):
                n, d = landed(seat, *ROUNDS[i]), -1 if seat == 0 else 1
                x0, x1 = W / 2 + d * 60, W / 2 + d * (60 + n * 26 * k)
                box(f, min(x0, x1), y - 30, max(x0, x1), y + 30, c)
                blend(f, text(f"{round(n * k)}", 50, CREAM, SANS, 800), x1 + d * 24, y, k, "rm" if seat == 0 else "lm")
        if total:
            k = ease((t - reveal - .8) / .4)
            for seat, x in ((0, W / 2 - 130), (1, W / 2 + 130)):
                blend(f, text(f"{landed(seat, 0, 400)}", 110, TORO if seat == 0 else YOAN, SANS, 900), x, 905, k, "rm" if seat == 0 else "lm")
    return draw


def breaths(t0, t1, begin=.3, span=3.0):
    """息の残りの線。t0 までは引いてあり、そこから t1 まで伸びる。"""
    x0, x1, y0, y1 = 240, 1560, 250, 860
    px, py = lambda v: x0 + (x1 - x0) * v / 328, lambda v: y1 - (y1 - y0) * v

    def draw(f, t, dur):
        paper(f)
        now = t0 + (t1 - t0) * min(1, max(0, (t - begin) / span))
        blend(f, text("残っている息", 54, CREAM, SANS, 800), x0, 130, 1, "lm")
        for i, (a, b) in enumerate(ROUNDS):
            box(f, px(a), y0, px(b), y1, (36, 26, 23))
            blend(f, text(f"{i + 1}", 34, GREY, SANS, 700), (px(a) + px(b)) / 2, y1 + 34, 1, "mm")
        for v, w in ((0, "空"), (1, "満")):
            box(f, x0, py(v), x1, py(v) + 2, FAINT)
            blend(f, text(w, 32, GREY, SANS, 600), x0 - 24, py(v), 1, "rm")
        for seat, c, n in ((1, YOAN, "ヨアンドリ"), (0, TORO, "エル・トロ")):
            pts = [(px(q), py(breath(seat, q))) for q in np.arange(0, now, .8)] + [(px(now), py(breath(seat, now)))]
            stroke(f, pts, c, 8)
            y = py(breath(seat, now))
            other = py(breath(1 - seat, now))
            y = y + (34 if y > other else -34) * (abs(y - other) < 80)
            blend(f, text(n, 38, c, SANS, 800), pts[-1][0] + 26, y, 1, "lm")
    return draw


def stroke(f, pts, color, width):
    im = Image.fromarray(f)
    d = ImageDraw.Draw(im)
    d.line(pts, fill=color, width=width, joint="curve")
    x, y = pts[-1]
    d.ellipse((x - 13, y - 13, x + 13, y + 13), fill=color)
    f[:] = np.asarray(im)


def plate(name, sub, color, left):
    def over(f, t, dur):
        k = ease((t - .25) / .35)
        x = 110 if left else W - 110
        an = "l" if left else "r"
        box(f, x if left else x - 760 * k, 760, x + 760 * k if left else x, 764, color)
        blend(f, text(name, 92, CREAM, SANS, 900, stroke=5, stroke_color=BACK, shadow=6), x, 690, k, an + "m")
        blend(f, text(sub, 44, CREAM, SANS, 700, stroke=4, stroke_color=BACK, shadow=4), x, 812, k, an + "m")
    return over


def tall(f, t, dur):
    """身長の差。"""
    paper(f)
    base, k = 780, ease((t - .1) / .7)
    for x, cm, kg, c, n in ((620, 160, 69, TORO, "エル・トロ"), (1300, 179, 80, YOAN, "ヨアンドリ")):
        h_ = cm * 3.6 * k
        box(f, x - 90, base - h_, x + 90, base, c)
        blend(f, text(f"{cm} cm", 72, CREAM, SANS, 900), x, base - h_ - 54, k, "mm")
        blend(f, text(f"{kg} kg", 52, BACK, SANS, 900), x, base - 60, k, "mm")
        blend(f, text(n, 46, c, SANS, 800), x, base + 46, 1, "mm")
    a, b = base - 160 * 3.6, base - 179 * 3.6
    g = ease((t - .9) / .4)
    box(f, 710, a - 2, 1210, a + 2, GREY, g)
    box(f, 900, b, 904, a, GOLD, g), box(f, 870, b - 2, 1210, b + 2, GREY, g)
    blend(f, text("19 cm", 64, GOLD, SANS, 900), 1010, (a + b) / 2, g, "mm")


def title(f, t, dur):
    paper(f)
    k = min(1, t / .25, (dur - t) / .4)
    blend(f, text("八度目のカウント", 170, CREAM, SERIF, 900, spacing=.05), W / 2, 500, k, "mm")
    blend(f, text("ラモン・“エル・トロ”・カスティージョ　対　ヨアンドリ・モラレス", 42, GOLD, SANS, 600), W / 2, 680, k * ease((t - .6) / .4), "mm")


# ---- 並べ方 ----
def fight(cuts, end, says=()):
    """本編のラウンド。cuts は (試合の秒, 撮り)、says は (台詞, 試合の秒)。"""
    t0 = cuts[0][0]
    for line, at in says:
        want = s.t + at - t0
        s.say(line, at=at - t0)
        if s.says[-1][1] > want + .35:
            s.warnings.append(f"{line} が {s.says[-1][1] - want:.1f} 秒遅れる")
    for (a, take), b in zip(cuts, [c[0] for c in cuts[1:]] + [end]):
        x = a - TAKES[take]["from"]
        s.clip(F(take), x, x + b - a, look=LOOK, over=[board(take, x), count(take, x)], gain=2)


def replay(take, a=0.0, b=None, say=None, over=(), pad=.3, gain=1, fill=True):
    s.clip(F(take), a, b, look=LOOK, over=[slowmark, *over], say=say, pad=pad, gain=gain, fill=fill and b is None)


def held(take, at, say, over=(), pad=.4, look=LOOK, mark=True):
    s.freeze(F(take), at, None, look=look, over=[*([slowmark] if mark else []), *over], say=say, pad=pad, zoom=.05)


# ==== 冒頭 ====
s.chapter("0open")
s.music("count", gain=-9, fade_in=.3)
K = lambda t: t - TAKES["kr"]["from"]
s.say("o1", at=.3), s.say("o2", at=158.75 - 156.6), s.say("o3", at=160.43 - 156.6), s.say("o4", at=162.0 - 156.6)
s.clip(F("kr"), K(156.6), K(162.9), look=LOOK, over=[count("kr", K(156.6))], gain=0)
s.stop(-.2, .8)
s.freeze(F("kr"), K(162.9), None, look=LOOK, say=[("o5", .3)], pad=.5, zoom=.06)
s.clip(F("krw"), 6.0, None, look=DARK, say=[("o6", .3)], pad=.4, gain=-6, fill=True)
s.clip(F("A1"), 35.0, None, look=LOOK, say=[("o7", .3)], pad=.7, gain=1, fill=True)
s.music("toro", gain=-9)
s.card(4.0, title)
s.sound("boom", 0, -6, last=True)

# ==== 紹介 ====
s.chapter("1intro")
s.clip(F("pr"), 0, None, look=LOOK, say=[("p1", .3)], pad=.4, gain=-6, fill=True, over=[plate("エル・トロ", "メキシコ　160 cm　69 kg", TORO, True)])
s.clip(F("pb"), 0, None, look=LOOK, say=[("p2", .3)], pad=.4, gain=-6, fill=True, over=[plate("ヨアンドリ", "キューバ　179 cm　80 kg", YOAN, False)])
s.card(None, tall, say=[("p3", .4)], pad=.6)
s.clip(F("both"), 0, None, look=LOOK, say=[("p4", .2)], pad=.3, gain=-6, fill=True)
s.clip(F("A1"), 0, None, look=LOOK, say=[("p5", .1), ("a0", None)], pad=.3, gain=-4, fill=True)
s.stop(-1.0, 1.4)

# ==== 第一ラウンド ====
s.chapter("2r1")
fight([(2.6, "A1"), (9.0, "L1"), (15.0, "A1"), (24.0, "L1"), (33.0, "A1"), (41.0, "L1")], 50.5,
      [("a1", 3.8), ("a2", 10.9), ("a3", 16.5), ("a4", 27.2), ("a5", 35.45), ("a6", 45.9)])
held("L1", 50.4, [("a7", .2)], mark=False)
s.music("toro_thin", gain=-14, fade_in=.5)
replay("a1", 0, 2.7)
s.say("a8", at=-2.5)
held("a1", 2.7, None)
replay("a1", 2.7, None, say=[("a9", .2)], pad=.5)
s.card(None, tally(0), say=[("a10", .2)], pad=.6)
s.card(None, breaths(6, 50.3, .3, 4.0), say=[("a11", .2), ("a12", None)], pad=.8)

# ==== 第二ラウンド ====
s.chapter("3r2")
s.stop(.5, 1.5)
s.say("b0", at=.4)
fight([(60.5, "L2"), (69.0, "A2"), (77.0, "L2"), (87.6, "A2"), (96.0, "L2"), (104.0, "A2")], 110.8,
      [("b1", 70.2), ("b2", 74.6), ("b3", 80.2), ("b3b", 82.9), ("b4", 86.6), ("b4b", 90.0), ("b5", 100.1)])
s.music("toro_thin", skip=24, gain=-14, fade_in=.5)
replay("b2", 0, None, say=[("b6", .3)], pad=.2)
held("b2", 5.4, [("b7", .1)], pad=.4)
replay("b1", 0, None, say=[("b8", .2)], pad=.0, fill=False)
s.clip(F("b1"), s.items[-1].dur, None, look=LOOK, over=[slowmark], say=[("b9", .1)], pad=.3, fill=True, gain=1)
replay("b1c", 0, None, say=[("b10", .2)], pad=.3)
held("b1c", 3.0, [("b11", .2)], pad=.8)
s.card(3.0, tally(1))

# ==== 第三ラウンド ====
s.chapter("4r3")
s.card(None, breaths(50.3, 120.6, .3, 4.5), say=[("c0", .2), ("c1", None)], pad=.6)
s.stop(-.4, 1.2)
fight([(120.6, "A3"), (128.2, "L3"), (139.0, "A3"), (143.4, "L3")], 149.5, [("c2", 121.0), ("c3", 130.0), ("c4", 139.4), ("c5", 144.95), ("c6", 147.4)])
s.music("count", at=-4.0, gain=-10, fade_in=1.0)
s.clip(F("kr"), K(149.5), K(158.6), look=LOOK, over=[board("kr", K(149.5)), count("kr", K(149.5))], gain=0)
s.stop(3.6, .8)
fight([(158.6, "A3"), (165.0, "L3")], 171.2, [("c7", 160.5), ("c8", 168.3)])
s.music("toro_thin", skip=48, gain=-14, fade_in=.5)
replay("c2", 0, None, say=[("c9", .2)], pad=.0)
replay("c2", 5.0, None, say=[("c10", .1)], pad=.4)
held("c2", 5.4, [("c11", .2), ("c12", None)], pad=.8)

# ==== 第四ラウンド ====
s.chapter("5r4")
s.card(None, tally(2), say=[("d0", .5), ("d1", None)], pad=.5)
s.stop(-.4, 1.2)
fight([(181.0, "A4"), (187.0, "L4"), (198.0, "A4"), (206.0, "L4"), (212.0, "A4"), (219.4, "k4")], 231.6, [("d2", 189.6), ("d3", 194.3), ("d4", 206.6), ("d5", 217.3)])
s.music("toro_thin", skip=10, gain=-14, fade_in=.5)
s.say("d6", at=.2)
replay("d2", 0, 9.6, over=[note("左", .8, hold=1.0), note("左", 2.45, hold=1.2), note("右", 7.5, hold=1.4)])
replay("d2", 9.6, None, say=[("d7", .1)], over=[note("左　お腹", 2.6, color=GOLD)], pad=.2)
held("d2", 12.6, [("d8", .1), ("d9", None)], pad=.8)

# ==== 第五ラウンド ====
s.chapter("6r5")
s.card(None, breaths(120.6, 241.4, .3, 3.5), say=[("e0", .6), ("e1", None)], pad=.6)
s.stop(-.4, 1.2)
fight([(241.5, "A5"), (249.0, "L5"), (257.0, "A5")], 257.0 + .6, [("e2", 250.4)])
s.music("toro", skip=16.3, gain=-15, fade_in=.3)
fight([(257.6, "A5"), (266.5, "L5"), (272.0, "A5"), (280.0, "L5")], 292.0, [("e3", 257.8), ("e4", 269.0), ("e5", 274.8), ("e6", 280.6), ("e7", 286.4)])
s.stop(-6.0, 1.6)
replay("e6", 0, None, say=[("e8", .3)], pad=.2)
held("A1", 42.52 + .02, [("e9", .3)], pad=.4)
held("e6", 5.2, [("e10", .2)], pad=.6, look=DARK, mark=False)
s.card(None, tally(4), say=[("e11", .5)], pad=1.0)

# ==== 第六ラウンド ====
s.chapter("7r6")
fight([(301.8, "L6"), (307.0, "A6")], 312.6, [("f0", 302.0), ("f1", 304.0), ("f2", 310.55)])
s.music("count", at=-1.0, gain=-10, fade_in=1.0)
s.clip(F("kf"), 312.6 - 310.9, 327.3 - 310.9, look=LOOK, over=[board("kf", 1.7), count("kf", 1.7)], gain=0)
s.stop(-.1, .3)
s.say("f3", at=.25)
s.sound("boom", .2, -6)
s.freeze(F("kf"), 327.3 - 310.9, 2.6, look=DARK, zoom=.05, over=[note("十", 0.2, W / 2, 500, 420)])
replay("f1", 0, None, say=[("f4", .3)], pad=.1)
replay("f1c", 0, None, say=[("f5", .2)], pad=.2)
held("f1", 3.36, [("f6", .2)], pad=1.0)

# ==== 結び ====
s.chapter("8last")
s.music("adios", gain=-9, fade_in=.6)
s.card(None, tally(5, total=True), say=[("g1", .5)], pad=.8)


def heads(f, t, dur):
    paper(f)
    blend(f, text("頭に当てた数", 60, CREAM, SANS, 800), W / 2, 220, 1, "mm")
    for x, n, c, name, at in ((W / 2 - 340, "0", TORO, "エル・トロ", .6), (W / 2 + 340, "28", YOAN, "ヨアンドリ", 2.4)):
        k = ease((t - at) / .3)
        blend(f, text(n, 320, c, SANS, 900), x, 520, k, "mm")
        blend(f, text(name, 50, c, SANS, 800), x, 770, 1, "mm")


s.card(None, heads, say=[("g2", .3)], pad=.7)
s.clip(F("a1"), 1.0, None, look=DARK, say=[("g3", .3)], pad=.6, gain=-8, fill=True)
s.clip(F("e3"), 0, None, look=LOOK, say=[("g4", .5)], pad=.5, gain=-6, fill=True)
s.clip(F("wb"), 0, None, look=LOOK, say=[("g5", .4)], pad=.8, gain=-8, fill=True)
s.clip(F("kf"), 6.0, None, look=LOOK, say=[("g6", .4)], pad=.8, gain=-8, fill=True)
s.clip(F("wb"), 5.0, None, look=LOOK, say=[("g7", .4)], pad=2.8, gain=-8, fill=True, over=[lambda f, t, d: dim(f, 1 if t < d - 1.6 else max(0, d - t) / 1.6)])
s.stop(-1.8, 1.8)
cli.main(s, T.LINES)
