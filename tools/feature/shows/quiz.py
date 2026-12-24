"""『見えましたか』の組み立て。usage は cli.py。"""
import csv
import json
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import quiz_lines as T  # noqa: E402

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))

from edit import *  # noqa: E402,F403
from edit import Image, blend, box, disc, ease, np, still, text  # noqa: E402

s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
HERE = os.path.dirname(os.path.abspath(__file__))
TAKES = {f"{n}/{t['name']}": t for n, f in json.load(open(f"{HERE}/quiz_shots.json", encoding="utf-8"))["fights"].items() for t in f["takes"]}
LOOK = "eq=contrast=1.06:gamma=1.12:saturation=1.08,vignette=PI/9"
DARK = LOOK + ",eq=brightness=-0.10:contrast=0.6:saturation=0.45"
CREAM, INK_, RED, BLUE, SUN, MUTE = (246, 239, 222), (30, 32, 40), (214, 62, 46), (46, 102, 190), (246, 188, 52), (190, 182, 164)
RIGHT, WRONG = (52, 150, 92), (120, 116, 112)
SCORE = []  # 解答者の成績（True / False）


# ---- 画面の部品 ----
def score(f, k=1.0, extra=None):
    """右上の十の丸: 済んだ問題の当たり外れ。"""
    for i in range(10):
        done = i < len(SCORE_NOW[0])
        x, c = W - 78 - (9 - i) * 54, (RIGHT if SCORE_NOW[0][i] else WRONG) if done else (226, 218, 200)
        blend(f, disc(20, c), x, 84, k, "mm")
        blend(f, text("○" if done and SCORE_NOW[0][i] else "×" if done else str(i + 1), 23, CREAM if done else MUTE, SANS, 900), x, 83, k, "mm")


SCORE_NOW = [[]]


def scored(marks):
    def over(f, t, dur):
        SCORE_NOW[0] = marks
        score(f)
    return over


def number(n, title_):
    """問題の扉。"""
    marks = list(SCORE)

    def draw(f, t, dur):
        f[:] = CREAM
        k, q = ease(t / .35), ease((t - .25) / .35)
        box(f, 0, H * .5 - 210, 640 * k, H * .5 + 210, SUN)
        blend(f, text(str(n), 380, INK_, SANS, 900), 320, H * .5 - 6, k, "mm")
        blend(f, text(title_, 104, INK_, SANS, 900), 740 - 40 * (1 - q), H * .5 - 8, q, "lm")
        scored(marks)(f, t, dur)
    return draw


def tag(s_, at=0.0, x=70, y=84, color=INK_, back=CREAM, size=50, hold=9e9):
    def over(f, t, dur):
        k = min(ease((t - at) / .2), 1 - ease((t - at - hold) / .2))
        if k > 0:
            p = text(s_, size, color, SANS, 900)
            box(f, x, y - size * .8, x + p.shape[1] + 48, y + size * .8, back, .94 * k)
            blend(f, p, x + 24, y, k, "lm")
    return over


slowmark = tag("スロー", size=34, y=70, back=SUN)


def pills(options, state, y=770, at=0.1):
    """選択肢の札。state(i, t) → (地の色, 字の色, 大きさの足し)。"""
    def over(f, t, dur):
        wide = [text(o, 62, INK_, SANS, 900).shape[1] + 130 for o in options]
        x = W / 2 - (sum(wide) + 50 * (len(wide) - 1)) / 2
        for i, (o, w) in enumerate(zip(options, wide)):
            k = ease((t - at - i * .08) / .22)
            back, front, grow = state(i, t)
            box(f, x - grow, y - 62 - grow, x + w + grow, y + 62 + grow, back, .97 * k)
            blend(f, text(o, 62, front, SANS, 900), x + w / 2, y - 2, k, "mm")
            x += w + 50
    return over


def shot(n, a=0.0, b=None, say=None, over=(), pad=.3, gain=0, fill=None, look=LOOK, at=None):
    """試合の秒で切る（at があれば、撮りの中の秒ではなく試合の秒）。"""
    k = TAKES[n]
    if at is not None:
        a, b = (at[0] - k["from"]) / k.get("speed", 1.0), None if at[1] is None else (at[1] - k["from"]) / k.get("speed", 1.0)
    s.clip(n, a, b, look=look, over=[*([slowmark] if k.get("speed", 1) < .5 else []), *over], say=say, pad=pad, gain=gain, fill=(b is None) if fill is None else fill)


def held(n, t, say=None, over=(), pad=.4, look=LOOK, zoom=.04, dur=None):
    k = TAKES[n]
    s.freeze(n, (t - k["from"]) / k.get("speed", 1.0), dur, look=look, over=list(over), say=say, pad=pad, zoom=zoom)


def ask(n, title_, line, take=None, at=0.0):
    """扉（短く）→ 始まる前の絵の上で、問いを読む。take が無ければ扉のまま読む。"""
    s.sound("whoosh", gain=-6)
    s.music("quiz", skip=(n * 8.28) % 40, gain=-15)
    if take is None:
        s.card(None, number(n, title_), say=[(line, .5)], pad=.5)
    else:
        s.card(1.35, number(n, title_))
        held(take, at, [(line, .15)], over=[tag(title_, -1, back=SUN), scored(list(SCORE))], pad=.45, zoom=.07)
    s.stop(-.4, .5)


def think(_n, n, t, options, colors, guess, right, say, seconds=4.0):
    """考える時間（時計の音と減る帯）→ 解答者の答え → 当たり外れ。options が無ければ札は出さない。"""
    marks = list(SCORE)

    def clock(f, tt, dur):
        k = max(0.0, 1 - tt / seconds)
        box(f, W / 2 - 420, 880, W / 2 + 420, 892, INK_, .6), box(f, W / 2 - 420, 880, W / 2 - 420 + 840 * k, 892, SUN)
    base = pills(options, lambda i, tt: (colors[i], INK_ if colors[i] == SUN else CREAM, 0)) if options else (lambda *_: None)
    for i in range(int(seconds)):
        s.sound("tick" if i % 2 == 0 else "tock", at=i, gain=2)
    held(n, t, look=DARK, over=[base, clock, scored(marks)], dur=seconds, zoom=.03)
    picked = pills(options, lambda i, tt: (colors[i], INK_ if colors[i] == SUN else CREAM, 14 if i == guess else 0) if i == guess else (MUTE, INK_, 0), at=-1) if options else (lambda *_: None)
    held(n, t, [(say, .25)], look=DARK, over=[picked, scored(marks)], pad=.55, zoom=.0)
    SCORE.append(guess == right)


def answer(ok, dt=0.0):
    s.sound("ding" if ok else "buzz", at=dt, gain=-3)


def flash(marks=None):
    m = list(SCORE) if marks is None else marks
    return scored(m)


# ==== 冒頭 ====
s.chapter("0open")
shot("es22/A", at=(6.2, 7.75), gain=2)
held("es22/A", 7.75, ["o1", ("o2", 1.75), "o3", "o4", "o5"], look=DARK, pad=.4, zoom=.05)
shot("es22/A", at=(6.2, 7.75), gain=2)
held("es22/A", 7.75, [("o6", .5), ("o7", 1.8)], look=DARK, pad=.5, zoom=.05)
s.sound("stamp", gain=0)
s.music("quiz", gain=-9)


def opening(f, t, dur):
    f[:] = SUN
    k = ease(t / .25)
    blend(f, text("見えましたか", 220 + int(30 * (1 - k)), INK_, SANS, 900), W / 2, 500, k, "mm")
    box(f, W / 2 - 700 * ease((t - .3) / .5), 660, W / 2 + 700 * ease((t - .3) / .5), 672, RED)
    if t > 3.0:
        SCORE_NOW[0] = []
        score(f, ease((t - 3.0) / .4))


s.card(None, opening, say=[("o8", 2.6), ("o9", 7.2)], pad=.7)
s.stop(-.6, .7)

# ==== 一問目 ====
s.chapter("1hand")
ask(1, "右手か、左手か", "a1", "yr39/A", 41.2)
shot("yr39/A", at=(41.2, 43.4), gain=2, over=[flash([])])
think(1, "yr39/A", 42.0, ["右手", "左手"], [SUN, SUN], 1, 0, "a2")
answer(False)
s.music("quiz_thin", gain=-15)
shot("yr39/s", at=(42.18, 42.62), say=[("a3", .3)], over=[flash()], fill=True, pad=.5)
held("yr39/sb", 42.47, [("a4", .2)], over=[flash()])
shot("yr39/sb", at=(42.2, 42.65), say=[("a5", .2)], over=[flash()], fill=True, pad=.5)
s.stop(-.5, .6)

# ==== 二問目 ====
s.chapter("2miss")
ask(2, "当たったか、外れたか", "b1", "yr34/A", 270.9)
shot("yr34/A", at=(270.9, 272.7), gain=2, over=[flash()])
think(2, "yr34/A", 271.5, ["当たった", "外れた"], [SUN, SUN], 0, 1, "b2")
answer(False)
s.music("quiz_thin", skip=20, gain=-15)
shot("yr34/s", at=(271.65, 272.0), say=[("b3", .3)], over=[flash()], fill=True, pad=.6)
shot("yr34/st", at=(271.7, 272.12), say=[("b4", .2)], over=[flash()], fill=True, pad=.5)
held("yr34/s", 271.95, [("b5", .2)], over=[flash()])
s.stop(-.5, .6)

# ==== 三問目: 音だけ ====
s.chapter("3ears")
ask(3, "音だけで、数える", "c1")
PUNCHES = [(28.083, 0), (28.5, 0), (29.346, 0), (29.75, 1), (30.45, 0), (30.95, 1), (31.775, 0)]


def ears(f, t, dur):
    f[:] = INK_
    blend(f, text("音だけ", 120, CREAM, SANS, 900), W / 2, H / 2 - 20, 1, "mm")
    box(f, W / 2 - 400, 700, W / 2 - 400 + 800 * min(1, t / dur), 708, SUN)


def count(f, t, dur):
    """遅い再生（0.4 倍）に合わせて、当たるたびに数える。肘で受けられた分は灰色。"""
    g = 27.8 + t * .4
    hit = [(p, e) for p, e in PUNCHES if p <= g]
    for i, (p, e) in enumerate(hit):
        blend(f, disc(44, MUTE if e else RED), 130 + i * 112, 900, ease((g - p) / .06), "mm")
        blend(f, text(str(i + 1), 48, INK_ if e else CREAM, SANS, 900), 130 + i * 112, 898, ease((g - p) / .06), "mm")


shot("ry13/A", at=(27.7, 32.4), gain=6, over=[ears])
marks3 = list(SCORE)
for i in range(3):
    s.sound("tick" if i % 2 == 0 else "tock", at=i, gain=2)
s.card(None, lambda f, t, dur: (f.__setitem__(slice(None), INK_), blend(f, text("何発？", 150, CREAM, SANS, 900), W / 2, H / 2 - 20, 1, "mm"), scored(marks3)(f, t, dur)), say=[("c2", 3.0)], pad=.5)
SCORE.append(False)
answer(False)
s.music("quiz_thin", skip=40, gain=-17)
shot("ry13/h", at=(27.8, 32.15), say=[("c3", .1)], over=[count, flash()], gain=2)
held("ry13/h", 31.8, [("c5", .1)], over=[lambda f, t, dur: count(f, 11, dur), flash()])
s.stop(-.5, .6)

# ==== 四問目 ====
s.chapter("4where")
ask(4, "どこに、当たった", "d1", "ed4/A", 6.5)
shot("ed4/A", at=(6.5, 8.5), gain=2, over=[flash()])
think(4, "ed4/A", 7.2, ["剣", "盾", "腕"], [SUN, SUN, SUN], 0, 2, "d2")
answer(False)
s.music("quiz_thin", skip=60, gain=-15)
shot("ed4/s", at=(7.3, 7.6), say=[("d3", .8)], over=[flash()], fill=True, pad=.5)
held("ed4/s", 7.525, [("d4", .1)], over=[flash()])
shot("ed4/s", at=(7.53, 7.93), say=[("d5", .2)], over=[flash()], fill=True, pad=.4)
s.stop(-.5, .6)

# ==== 五問目 ====
s.chapter("5read")
ask(5, "次の拳は、どっち", "i1", "yr14/A", 26.7)
shot("yr14/A", at=(26.7, 28.1), gain=2, over=[flash()])
think(5, "yr14/A", 28.1, ["右手", "左手"], [SUN, SUN], 0, 0, "i2")
shot("yr14/A", at=(28.1, 29.9), gain=3, over=[flash()])
answer(True, -1.4)
s.music("quiz_thin", skip=50, gain=-15)
shot("yr14/s", at=(28.0, 28.45), say=[("i3", .2), ("i4", 1.4)], over=[flash()], fill=True, pad=.6)
s.stop(-.5, .6)

# ==== 六問目 ====
s.chapter("6rise")
ask(6, "立てるか、立てないか", "j1", "md14/A", 5.8)
shot("md14/A", at=(5.8, 9.3), gain=2, over=[flash()])
think(6, "md14/G", 9.4, ["立てる", "立てない"], [SUN, SUN], 1, 0, "j2")
KNOCK, ONE = 7.508, 1.678


def tally(at):
    """数え（一つ 1.678 秒）を大きく。"""
    def over(f, t, dur):
        g = at + t - KNOCK
        n = int(g / ONE)
        if 1 <= n <= 9:
            k = g / ONE - n
            blend(f, text("一二三四五六七八九"[n - 1], 300 - int(40 * ease(k * 4)), SUN, SERIF, 900, stroke=8, stroke_color=INK_), W - 260, 420, 1 if g < 15.6 else 0, "mm")
    return over


s.music("hush", gain=-13, fade_in=.8)
for n in range(2, 10):
    at = KNOCK + n * ONE
    if at > 10.2:
        s.sound("tock", at=at - 10.2, gain=3)
shot("md14/G", at=(10.2, 23.8), gain=0, over=[flash(), tally(10.2)])
s.stop(-1.0, .8)
answer(False)
held("md14/G", 23.8, [("j3", .5), ("j4", 1.7), ("j5", 3.6)], over=[flash()], pad=.6)

# ==== 七問目 ====
s.chapter("7next")
ask(7, "このあと、どうなる", "e1", "sd16/A", 9.4)
shot("sd16/A", at=(9.4, 10.79), gain=2, over=[flash()])
held("sd16/A", 10.79, [("e2", .3), "e3"], over=[flash()], zoom=.12, pad=.2)
think(7, "sd16/A", 10.79, ["赤", "青"], [RED, BLUE], 1, 0, "e4")
answer(False, 1.0)
shot("sd16/A", at=(10.79, 12.9), say=[("e5", 1.0)], gain=2, over=[flash()], pad=.4)
s.music("quiz_thin", skip=10, gain=-15)
shot("sd16/s", at=(10.68, 11.2), say=[("e6", .3)], over=[flash()], fill=True, pad=.5)
s.stop(-.5, .6)

# ==== 八問目 ====
s.chapter("8more")
ask(8, "多く当てたのは、どっち", "k1", "ry13/C", 16.5)
shot("ry13/C", at=(16.5, 23.0), gain=4, over=[flash()])
think(8, "ry13/C", 16.6, ["赤", "青"], [RED, BLUE], 0, 1, "k2")
answer(False)
EIGHT = [(16.875, 1, 1), (17.229, 1, 1), (19.146, 0, 0), (19.150, 0, 0), (19.375, 1, 1), (19.654, 1, 1), (20.421, 0, 0), (20.817, 0, 1), (21.35, 0, 0), (21.792, 0, 1), (21.913, 1, 1), (22.271, 0, 0)]


def marks8(f, t, dur, at=16.8, speed=.5):
    """当たるたびに、赤と青の列へ丸を足す。塗りはきれいに入った物、灰色は肘と肩で受けられた物。"""
    g = at + t * speed
    for seat, c, y in ((0, RED, 760), (1, BLUE, 840)):
        box(f, 60, y - 36, 60 + 110 + 7 * 72, y + 36, CREAM, .92)
        blend(f, text("赤" if seat == 0 else "青", 44, c, SANS, 900), 110, y - 2, 1, "mm")
        for i, (p, _, ok) in enumerate([h for h in EIGHT if h[1] == seat and h[0] <= g]):
            blend(f, disc(28, c if ok else MUTE), 190 + i * 72, y, ease((g - p) / .06), "mm")


s.music("quiz_thin", skip=25, gain=-16)
shot("ry13/ch", at=(16.8, 22.9), over=[marks8, flash()], say=[("k3", 7.2)], gain=2, fill=True, pad=.1)
held("ry13/ch", 22.9, ["k4", "k5"], over=[lambda f, t, dur: marks8(f, 99, dur), flash()], pad=.5)
s.stop(-.5, .6)

# ==== 九問目 ====
s.chapter("9first")
ask(9, "どちらが、先", "f1", "es22/A", 6.2)
shot("es22/A", at=(6.2, 7.75), gain=2, over=[flash()])
think(9, "es22/A", 6.9, ["赤", "青"], [RED, BLUE], 1, 1, "f2")
answer(True)
s.music("quiz_thin", skip=30, gain=-15)
shot("es22/sb", at=(7.16, 7.30), say=[("f3", .2)], over=[flash(), tag("青が、先", .115 * 16, x=70, y=170, color=CREAM, back=BLUE), tag("赤", .14 * 16 - .1, x=370, y=170, color=CREAM, back=RED)], pad=.2, b=None, fill=True)
held("es22/sb", 7.302, [("f4", .1)], over=[flash(), tag("青が、先", -1, x=70, y=170, color=CREAM, back=BLUE)], pad=.1)
shot("es22/A", at=(7.3, 9.6), over=[flash()], gain=2)
s.stop(-.5, .6)
shot("ks23/A", at=(13.5, 15.3), say=[("f5", .1)], over=[flash()], gain=2, fill=False)
held("ks23/A", 14.4, [("f6", .5)], look=DARK, over=[flash()], pad=.5)
shot("ks23/sb", at=(14.48, 14.68), say=[("f7", .3)], over=[flash()], fill=True, pad=.6)

# ==== 十問目 ====
s.chapter("10last")
s.music("hush", gain=-10, fade_in=1.0)
s.card(None, number(10, "決め手は、どれ"), say=[("g1", .6)], pad=.6)
shot("ed4/A", at=(7.4, 9.6), look=LOOK, say=[("g2", .3)], gain=-4, over=[flash()], fill=True)
held("ed4/B", 10.02, [("g3", .2)], look=DARK, over=[flash()], pad=.5)
shot("ed4/B", at=(10.0, 14.0), gain=3, over=[flash()])
STILLS = [10.29, 11.746, 12.95]


def three(f, t, dur, picked=None):
    """三つのコマを並べて選ばせる。"""
    f[:] = CREAM
    for i, p in enumerate(PICTURES()):
        k, x = ease((t - .15 - i * .15) / .25) if picked is None else 1.0, 70 + i * 600
        h, w = p.shape[:2]
        if picked is not None and i != picked:
            p = (p * .35 + np.array(CREAM) * .65).astype(np.uint8)
        if k > 0:
            f[300:300 + h, x:x + w] = (f[300:300 + h, x:x + w] * (1 - k) + p * k).astype(np.uint8)
            blend(f, disc(54, SUN if picked in (None, i) else MUTE), x + w / 2, 300 + h + 70, k, "mm")
            blend(f, text(str(i + 1), 60, INK_, SANS, 900), x + w / 2, 300 + h + 67, k, "mm")
    scored(marks10)(f, t, dur)


_pictures = []
marks10 = list(SCORE)


def PICTURES():
    if not _pictures:
        k = TAKES["ed4/B"]
        for g in STILLS:
            p = still(f"{T.ROOT}/clips/ed4/B.mp4", g - k["from"], LOOK)
            _pictures.append(np.asarray(Image.fromarray(p[90:990, 260:1660]).resize((580, 373), Image.LANCZOS)))
    return _pictures


s.card(None, three, say=[("g4", .6)], pad=.2)
for i in range(5):
    s.sound("tick" if i % 2 == 0 else "tock", at=i, gain=2)


def wait(f, t, dur):
    three(f, 9, dur)
    box(f, W / 2 - 420, 880, W / 2 + 420, 892, MUTE), box(f, W / 2 - 420, 880, W / 2 - 420 + 840 * max(0, 1 - t / 5), 892, RED)


s.card(5.0, wait)
s.card(None, lambda f, t, dur: three(f, 9, dur, 0), say=[("g5", .2)], pad=.4)
SCORE.append(False)
answer(False)
s.card(None, lambda f, t, dur: three(f, 9, dur, 1), say=[("g6", .5), ("g7", 1.6)], pad=.4)
shot("ed4/r", at=(11.45, 11.74), say=[("g8", .8)], over=[flash()], fill=True, pad=.3)
s.sound("sting", gain=-5)
held("ed4/rh", 11.75, [("g9", .4)], over=[flash()], pad=.7, zoom=.12)

BLOODS = {0: [], 1: []}
for r in csv.DictReader(open(f"{os.path.dirname(T.ROOT)}/scout/cq/ed4.body.csv", encoding="utf-8")):
    BLOODS[int(r["seat"])].append(float(r["blood_lost"]))


def bloodbar(take, at):
    k0 = TAKES[take]

    def over(f, t, dur):
        g = at + t * k0.get("speed", 1.0)
        for seat, c in ((0, RED), (1, BLUE)):
            left = 1 - BLOODS[seat][min(len(BLOODS[seat]) - 1, max(0, int(g * 60) - 1))]
            x = 70 if seat == 0 else 700
            box(f, x, 40, x + 560, 116, CREAM, .94)
            blend(f, text("赤の血" if seat == 0 else "青の血", 34, c, SANS, 900), x + 20, 78, 1, "lm")
            box(f, x + 160, 66, x + 440, 90, MUTE), box(f, x + 160, 66, x + 160 + 280 * left, 90, c)
            blend(f, text(f"{left * 100:.0f}%", 38, INK_, SANS, 900), x + 545, 77, 1, "rm")
    return over


shot("ed4/w", at=(44.6, 47.0), say=[("g10", .1)], over=[bloodbar("ed4/w", 44.6)], fill=True, gain=0)
held("ed4/w", 46.0, [("g11", .1), "g12"], over=[bloodbar("ed4/w", 47.0)], pad=.4)
shot("ed4/F", at=(61.4, 67.6), over=[bloodbar("ed4/F", 61.4)], say=[("g13", 4.8)], gain=2)
s.stop(-.8, .8)
shot("ed4/Z", at=(68.4, 71.8), say=[("g14", .5)], over=[bloodbar("ed4/Z", 68.4)], pad=.6, gain=0)
held("ed4/Z", 71.0, [("g15", .3)], look=DARK, over=[flash()], pad=.6)

# ==== もう一度、全部 ====
s.chapter("11again")
s.music("quiz", gain=-10)
s.card(None, opening, say=[("h1", .4)], pad=.3)
for n, a_, b_, line, at in (("yr39/A", 41.6, 43.2, "h2", 42.46), ("yr34/A", 271.1, 272.8, "h3", 271.97), ("ry13/A", 28.0, 32.7, "h4", 31.8), ("ed4/A", 6.8, 8.3, "h5", 7.53), ("yr14/A", 27.4, 29.0, "h10", 28.3), ("sd16/A", 10.0, 11.6, "h6", 10.78), ("es22/A", 6.5, 7.9, "h7", 7.29), ("ed4/B", 10.7, 12.7, "h8", 11.76)):
    shot(n, at=(a_, b_), say=[(line, at - a_)], gain=2, fill=False)
s.stop(-.2, 1.6)
s.sound("ding", gain=-3)
s.card(None, lambda f, t, dur: (f.__setitem__(slice(None), CREAM), blend(f, text("見えました", 200, INK_, SANS, 900), W / 2, H / 2 - 30, ease(t / .3), "mm")), say=[("h9", .7)], pad=1.8)
cli.main(s, T.LINES)
