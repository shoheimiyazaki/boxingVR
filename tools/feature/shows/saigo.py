"""『最後に立っていた男』（五人の乱戦。最後の一人を倒したのはだれかを、体の記録からたどる）の組み立て。usage は cli.py。"""
import csv
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import saigo_lines as T  # noqa: E402
from lab import *  # noqa: E402,F403

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
JIN, EDGAR, KONRAD, SEAN, DAICHI = range(5)
NAME = {JIN: "ジン", EDGAR: "エドガー", KONRAD: "コンラート", SEAN: "ショーン", DAICHI: "ダイチ"}
TINT = {JIN: (96, 140, 236), EDGAR: (112, 190, 100), KONRAD: (176, 184, 196), SEAN: (150, 120, 214), DAICHI: (240, 146, 52)}
ALL = {k: (NAME[k], TINT[k]) for k in NAME}
END = 75
LOOK = "colorlevels=romax=0.78:gomax=0.82:bomax=0.86,eq=contrast=1.0:gamma=1.24:saturation=1.08,vignette=PI/7"
DIM = LOOK + ",eq=brightness=-0.16:contrast=0.55:saturation=0.5"
BODY = {}
for r in csv.DictReader(open(f"{T.ROOT}/scout/long.body.csv", encoding="utf-8")):
    BODY.setdefault(int(r["seat"]), []).append({k: float(r[k]) for k in ("t", "heart", "blood_lost", "brain_perfusion", "consciousness")})
P = lambda take: f"{T.ROOT}/clips/shot/{take}.track.csv"
F = lambda take: f"shot/{take}"


def clock(at, speed=1.0, stopped=False, end=END, step=15):
    return lambda f, t, dur: strip(f, at if stopped else at + t * speed, end, step)


def names(take, seats, a=0.0, **k):
    return follow(P(take), {i: ALL[i] for i in seats}, a, **k)


def loss_rate(t, half=.35):
    """血液がなくなる速さ [%/秒]。"""
    rows = BODY[DAICHI]
    i, j = (min(range(len(rows)), key=lambda n: abs(rows[n]["t"] - x)) for x in (t - half, t + half))
    return (rows[j]["blood_lost"] - rows[i]["blood_lost"]) / max(1e-6, rows[j]["t"] - rows[i]["t"]) * 100


RATE = [(t / 5, loss_rate(t / 5)) for t in range(2, 48 * 5)]


def rate_graph(marks, t0, t1, a=0.0, b=48.0, glow=(), hold=None):
    """失血の速さの線。marks は (試合の秒, 名前, 色, 出る時刻)、glow は強調する段の試合の秒。"""
    x0, x1, y0, y1 = 300, 1640, 240, 830

    def draw(f, t, dur):
        lab(f)
        now = b if hold else a + (b - a) * min(max((t - t0) / (t1 - t0), 0), 1)
        px, py = lambda v: x0 + (x1 - x0) * v / 48, lambda v: y1 - (y1 - y0) * v / 1.1
        blend(f, text("ダイチの血液が、なくなる速さ（一秒あたり）", 38, GREY, SANS, 500), x0, y0 - 104, 1, "lm")
        for v in (0, .5, 1.0):
            box(f, x0, py(v), x1, py(v) + 1, FAINT)
            blend(f, text(f"{v:.1f}%" if v else "0", 28, GREY, SANS, 500), x0 - 20, py(v), 1, "rm")
        for v in range(0, 49, 10):
            blend(f, text(f"{v}秒", 28, GREY, SANS, 500), px(v), y1 + 16, 1, "mt")
        line(f, [(px(x), py(max(0, y))) for x, y in RATE if x <= now], ALERT, 7)
        for i, (sec, name, color, at) in enumerate(marks):
            k = ease((t - at) / .35)
            if k > 0:
                box(f, px(sec) - 1, y0 + 20, px(sec) + 2, y1, color, .9 * k)
                blend(f, text(name, 42, color, SANS, 700, shadow=4), px(sec), y0 - 4, k, "mm" if len(marks) == 1 else ("rm", "lm")[i])
        for sec, at in glow:
            k = ease((t - at) / .3)
            if k > 0:
                X, Y = px(sec), py(loss_rate(sec + .8) - .12)
                for q in range(4):
                    box(f, X - 62 - q, Y - 76 - q, X + 62 + q, Y - 75 - q, GOLD, k), box(f, X - 62 - q, Y + 76 + q, X + 62 + q, Y + 77 + q, GOLD, k)
                    box(f, X - 62 - q, Y - 76 - q, X - 61 - q, Y + 77 + q, GOLD, k), box(f, X + 61 + q, Y - 76 - q, X + 62 + q, Y + 77 + q, GOLD, k)
    return draw


def two_lines(t0, t1, a, b, wait=()):
    """なくした血液（赤）と、頭に届く血液（白）。wait は (試合の秒, その秒に着く時刻) の並び。"""
    x0, x1, y0, y1 = 300, 1560, 230, 830
    stops = [(t0, a), *((at, sec) for sec, at in wait), (t1, b)]

    def draw(f, t, dur):
        lab(f)
        now = float(np.interp(t, [q[0] for q in stops], [q[1] for q in stops]))
        px, py = lambda v: x0 + (x1 - x0) * v / 75, lambda v: y1 - (y1 - y0) * v
        for v in (0, .5, 1.0):
            box(f, x0, py(v), x1, py(v) + 1, FAINT)
            blend(f, text(f"{v * 100:.0f}%", 28, GREY, SANS, 500), x0 - 20, py(v), 1, "rm")
        for v in range(0, 76, 15):
            blend(f, text(f"{v}秒", 28, GREY, SANS, 500), px(v), y1 + 16, 1, "mt")
        rows = [r for r in BODY[DAICHI][::6] if r["t"] <= now]
        for key, color, name, dy in (("brain_perfusion", WHITE, "頭に届く血液", -34), ("blood_lost", ALERT, "なくした血液", -34)):
            line(f, [(px(r["t"]), py(r[key])) for r in rows], color, 7)
            if rows:
                blend(f, text(f"{rows[-1][key] * 100:.0f}%", 76, color, SANS, 700, shadow=5), x1 + 270, y0 + 90 if key == "brain_perfusion" else y1 - 130, 1, "rm")
                blend(f, text(name, 34, color, SANS, 600), x1 + 270, y0 + 30 if key == "brain_perfusion" else y1 - 190, 1, "rm")
        strip(f, now, END, 15)
    return draw


def tank(f, t, dur):
    """なくなった血液の割合を、粒の並びで。"""
    lab(f)
    k = ease((t - .5) / 2.0)
    gone = int(48 * k)
    for i in range(100):
        x, y = 640 + (i % 10) * 66, 210 + (i // 10) * 66
        left = i >= gone
        box(f, x, y, x + 56, y + 56, (176, 44, 44) if left else (40, 46, 50))
    blend(f, text(f"{gone}%", 150, WHITE, SANS, 700), 1420, 460, 1, "lm")
    blend(f, text("なくなった血液", 40, GREY, SANS, 500), 1424, 580, 1, "lm")
    strip(f, 73.57, END, 15)


def suspects(states, at=0.0):
    """容疑者の札。states は {席: (言葉, 出る時刻)}。"""
    def draw(f, t, dur):
        lab(f)
        for i, k in enumerate((JIN, EDGAR, KONRAD, SEAN, DAICHI)):
            x, a = 230 + i * 310, ease((t - at - i * .08) / .3)
            box(f, x, 300, x + 270, 720, (24, 31, 36), a)
            box(f, x, 300, x + 270, 312, TINT[k], a)
            blend(f, text(NAME[k], 52, WHITE, SANS, 700), x + 135, 420, a, "mm")
            blend(f, text({JIN: "刀", EDGAR: "剣と盾", KONRAD: "長い剣", SEAN: "棒", DAICHI: "棒"}[k], 34, GREY, SANS, 500), x + 135, 490, a, "mm")
            if k in states:
                word, when, color = states[k]
                b = ease((t - when) / .25)
                blend(f, text(word, 46, color, SANS, 700), x + 135, 620, b, "mm")
    return draw


def chain(pairs, times):
    """倒れた人の傷が、立っている人を倒す: 上の段は傷をつけた時、下は倒れた時。"""
    def draw(f, t, dur):
        lab(f)
        x0, x1 = 420, 1640
        px = lambda v: x0 + (x1 - x0) * v / 75
        for v in range(0, 76, 15):
            blend(f, text(f"{v}秒", 28, GREY, SANS, 500), px(v), 880, 1, "mt")
            box(f, px(v), 250, px(v) + 1, 860, FAINT)
        for i, (by, cut, fell_by, who, fell) in enumerate(pairs):
            y, k = 350 + i * 270, ease((t - times[i]) / .4)
            if k <= 0:
                continue
            g = ease((t - times[i] - .5) / 1.2)
            blend(f, text(NAME[by], 44, TINT[by], SANS, 700), x0 - 40, y, k, "rm")
            blend(f, text(NAME[who], 44, TINT[who], SANS, 700), x0 - 40, y + 120, k, "rm")
            box(f, x0, y - 3, px(fell_by), y + 3, TINT[by], k)
            box(f, px(fell_by), y - 1, px(75), y + 1, FAINT, k)
            blend(f, text("倒れる", 32, WHITE, SANS, 600), px(fell_by), y - 40, k, "mm")
            blend(f, disc(12, WHITE), px(fell_by), y, k, "mm")
            box(f, px(cut) - 2, y, px(cut) + 2, y + 120, ALERT, k)
            box(f, px(cut), y + 117, px(cut) + (px(fell) - px(cut)) * g, y + 123, ALERT)
            if g > .97:
                blend(f, disc(12, WHITE), px(fell), y + 120, 1, "mm")
                blend(f, text("倒れる", 32, WHITE, SANS, 600), px(fell), y + 162, 1, "mm")
    return draw


def flash(f, t, dur):
    if t < .12:
        dim(f, .35 + t * 5)


def end_clock(at, speed=1.0, stopped=False):
    return clock(at, speed, stopped, 165, 30)


# ==== 冒頭 ====
s.chapter("0open")
s.music("sleuth", at=0, gain=-13, fade_in=.6)
s.clip(F("w1"), 0, 5.2, look=LOOK, over=[clock(0), names("w1", NAME)], say=[("o1", .5)], gain=1)
s.clip(F("w2"), 0, 2.0, look=LOOK, over=[clock(5.2, 2.6), names("w2", NAME)], gain=0)
s.clip(F("fJ"), 0, 1.55, look=LOOK, over=[clock(10.35), names("fJ", [JIN])], say=[("o2", .3)], gain=2)
s.clip(F("w3"), 0, 4.0, look=LOOK, over=[clock(11.9, 7), names("w3", NAME)], gain=0)
s.clip(F("fS"), 0, 1.8, look=LOOK, over=[clock(40.1), names("fS", [SEAN])], say=[("o3", .5)], gain=2)
s.clip(F("fE"), 0, 1.5, look=LOOK, over=[clock(43.5), names("fE", [EDGAR])], say=[("o4", .4)], gain=2)
s.clip(F("w4"), 0, 1.45, look=LOOK, over=[clock(45, 1.5), names("w4", NAME)], gain=0)
s.clip(F("fK"), 0, 1.8, look=LOOK, over=[clock(47.2), names("fK", [KONRAD])], say=[("o5", .5)], gain=2)
s.stop(.3, 1.2)
s.clip(F("d1"), 0, 7.45, look=LOOK, over=[clock(49), names("d1", [DAICHI], until=4)], say=[("o6", 1.2)], gain=2)
s.clip(F("d2"), 0, 4.3, look=LOOK, over=[clock(56.5, 3)], gain=-4)
s.clip(F("d3"), 0, None, look=LOOK, over=[clock(69)], say=[("o7", 4.9)], pad=.5, gain=3, fill=True)
s.freeze(F("top"), 3.0, None, look=LOOK, over=[clock(75, stopped=True), names("top", NAME, 3.0)], say=[("o8", .4), ("o9", None), ("o10", None)], pad=.7, zoom=.06)
s.sound("boom", 0, -8, last=True)


def title(f, t, dur):
    lab(f)
    k = fade(t, dur, .3, .4)
    blend(f, text("最後に立っていた男", 150, WHITE, weight=900, spacing=.06), W / 2, 470, k, "mm")
    strip(f, 73.57, END, 15, k)


s.sound("boom", 0, -4)
s.card(3.6, title)

# ==== 一 死因 ====
s.chapter("1cause")
s.music("sleuth", at=0, gain=-14, fade_in=.4)
s.clip(F("hd"), 0, None, look=LOOK, over=[clock(74.4)], say=[("a1", .3)], pad=.2, gain=-4, fill=True)
s.clip(F("hd"), 2.4, None, look=LOOK, over=[clock(76.8), caption("0", "脳の傷", .5, W - 120, 330, WHITE, 170)], say=[("a2", .2)], pad=.4, gain=-6, fill=True)
s.sound("tock", 0, -8)
s.freeze(F("top"), 3.0, None, look=DIM, over=[clock(75, stopped=True)], say=[("a3", .3)], pad=.4, zoom=.2)
s.card(None, tank, say=[("a4", .2)], pad=.6)
s.card(None, suspects({}), say=[("a5", .2)], pad=.7)

# ==== 二 容疑者 ====
s.chapter("2suspects")
s.card(None, suspects({KONRAD: ("怪しい", 1.6, GOLD)}, -9), say=[("b1", .3)], pad=.5)
s.clip(F("kn"), 0, None, look=LOOK, over=[clock(33.5, .2), names("kn", [KONRAD, DAICHI], until=3)], say=[("b2", .3)], pad=.4, gain=1, fill=True)
s.clip(F("kp"), 0, None, look=LOOK, over=[clock(34.05, .05)], say=[("b3", .2)], pad=.3, gain=1, fill=True)
s.freeze(F("ko"), 2.2, None, look=LOOK, over=[clock(34.21, stopped=True)], say=[("b4", .2)], pad=1.0, zoom=.08)
s.card(None, rate_graph([], .4, 6.2), say=[("b5", .2), ("b6", None)], pad=.5)
s.card(None, rate_graph([(34.2, "コンラートの剣", TINT[KONRAD], .4)], 0, 1, hold=True), say=[("b7", .2)], pad=.6)
s.sound("tock", .4, -6, last=True)
s.freeze(F("ko"), 3.2, None, look=DIM, over=[clock(34.26, stopped=True)], say=[("b8", .2)], pad=.3, zoom=.08)
s.card(None, suspects({KONRAD: ("ちがう", .3, GREY)}, -9), say=[("b9", .2)], pad=.5)
s.clip(F("en"), 0, None, look=LOOK, over=[clock(39.4, .4), names("en", [EDGAR, DAICHI], until=4)], say=[("b10", .2)], pad=.3, gain=1, fill=True)
s.card(None, rate_graph([(34.2, "コンラートの剣", TINT[KONRAD], -9), (40.5, " エドガーの盾", TINT[EDGAR], .3)], 0, 1, hold=True), say=[("b11", .2)], pad=.8)
s.sound("tock", .3, -6, last=True)

# ==== 三 二つの段 ====
s.chapter("3steps")
s.stop(-.2, .6)
s.card(None, rate_graph([], 0, 1, hold=True, glow=((9.7, 1.6), (16.0, 2.1))), say=[("c1", .3)], pad=.7)
s.sound("tock", 1.6, -5, last=True)
s.sound("tock", 2.1, -5, last=True)
s.music("sleuth2", at=0, gain=-14, fade_in=.6)
s.clip(F("sn"), 0, None, look=LOOK, over=[clock(15.3, .2), names("sn", [SEAN, DAICHI], until=4.5)], say=[("c2", .3)], pad=.2, gain=1, fill=True)
s.clip(F("sp"), 0, None, look=LOOK, over=[clock(16.08, .05)], say=[("c3", .2), ("c4", 2.9)], pad=.5, gain=1, fill=True)
s.freeze(F("sp"), 2.4, None, look=DIM, over=[clock(16.2, stopped=True)], say=[("c5", .1)], pad=.4, zoom=.1)
s.card(None, rate_graph([(16.2, "自分の棒", TINT[DAICHI], .3)], 0, 1, hold=True), say=[("c6", .2)], pad=.3)
s.card(None, rate_graph([(16.2, "自分の棒", TINT[DAICHI], -9)], 0, 1, hold=True, glow=((9.7, .4),)), say=[("c7", .2)], pad=1.0)
s.sound("tock", .4, -5, last=True)

# ==== 四 一粒 ====
s.chapter("4grain")
s.clip(F("jw"), 0, None, look=LOOK, over=[clock(8.4, .5), names("jw", [JIN, SEAN, DAICHI])], say=[("d1", .3)], pad=.2, gain=1, fill=True)
s.clip(F("jn"), 0, 2.75, look=LOOK, over=[clock(9.6, .1), names("jn", [JIN, DAICHI], until=2.2)], say=[("d2", .3)], gain=1)
s.clip(F("jp"), 0, 1.8, look=LOOK, over=[clock(9.8, .05)], say=[("d3", .2)], gain=2)  # この後は、ちぎれた手袋がレンズの前を横切る
s.freeze(F("jp"), 1.4, None, look=LOOK, over=[clock(9.87, stopped=True)], pad=.4, zoom=.1)
s.freeze(F("jo"), .6, None, look=DIM, over=[clock(9.87, stopped=True)], say=[("d4", .2)], pad=.3, zoom=.06)
s.stop(3.4, 1.0)
ROWS = (("皮膚", 41, (232, 180, 146), WHITE), ("筋肉", 106, (214, 74, 70), WHITE), ("骨", 1, (236, 232, 214), WHITE), ("太い血管", 1, (255, 40, 40), GOLD))
s.card(None, grains("胸の傷で、なくなった粒", ROWS, (.3, 1.7, 3.1, 4.6)), say=[("d5", .2), ("d6", 4.3)], pad=.9)
s.sound("tock", 4.6, -3, last=True)
s.freeze(F("jo"), .6, None, look=LOOK, over=[clock(9.87, stopped=True)], say=[("d7", .5)], pad=.9, zoom=.05)
s.card(None, rate_graph([(9.87, "ジンの刀", TINT[JIN], .2)], 0, 1, hold=True), say=[("d8", .3)], pad=.9)

# ==== 五 六十三秒 ====
s.chapter("5long")
s.music("clock", at=0, gain=-13, fade_in=.8)
s.clip(F("d1"), 2.0, None, look=DIM, over=[clock(51)], say=[("e1", .4)], pad=.5, gain=-8, fill=True)
s.card(None, None, say=[("e2", .3), ("e3", None)], pad=.2)
s.items[-1].make = lambda show, it: run(two_lines(.4, it.dur, 0, 60, ((9.8, 3.6), (33.2, 5.6), (47.5, 7.0))), it)
s.card(None, two_lines(-1, 0, 60, 62), say=[("e4", .2)], pad=.3)
s.card(None, two_lines(.6, 3.9, 62, 73.5, ((69.5, 1.8),)), say=[("e5", .2)], pad=.6)
s.sound("boom", 2.2, -12, last=True)
s.clip(F("d3"), 1.4, None, look=LOOK, over=[clock(70.4), caption("181", "脈（一分間）", .4, W - 120, 300, ALERT, 150)], say=[("e6", .2)], pad=.4, gain=-2, fill=True)
s.freeze(F("d3"), 6.0, None, look=DIM, over=[clock(75, stopped=True)], say=[("e7", .3)], pad=1.0, zoom=.05)

# ==== 六 犯人 ====
s.chapter("6who")
s.stop(-.3, .4)
s.card(None, suspects({KONRAD: ("ちがう", -9, GREY), EDGAR: ("ちがう", -9, GREY), SEAN: ("ちがう", -9, GREY), DAICHI: ("四分の一", -9, GREY), JIN: ("四分の三", .5, ALERT)}, -9), say=[("f1", .5)], pad=.9)
s.sound("boom", 1.75, -7, last=True)
s.clip(F("d3"), 0, None, look=LOOK, over=[clock(69)], say=[("f2", .2)], pad=.2, gain=-2, fill=True)
s.clip(F("al"), 1.0, None, look=LOOK, over=[clock(71.5), names("al", [JIN, DAICHI], 1.0, at=.8)], say=[("f3", .6)], pad=2.0, gain=0, fill=True)
s.music("rewind3", at=0, gain=-13, fade_in=.5)
s.clip(F("hj"), 0, None, look=LOOK, over=[clock(10.2, .25), names("hj", [JIN, DAICHI], until=2)], say=[("f4", .3)], pad=.2, gain=1, fill=True)
s.clip(F("hk"), 0, 4.9, look=LOOK, over=[clock(10.45, .06)], say=[("f5", .3)], gain=2)
s.clip(F("fJ"), 0, None, look=LOOK, over=[clock(10.35), names("fJ", [JIN])], say=[("f6", .3)], pad=.5, gain=-2, fill=True)
s.clip(F("jy"), 0, None, look=LOOK, say=[("f7", .3)], pad=1.0, gain=-6, fill=True)

# ==== 七 もう一人 ====
s.chapter("7other")
s.stop(-.3, .8)
s.music("sleuth", at=0, skip=20, gain=-14, fade_in=.5)
s.clip(F("kc"), 0, None, look=LOOK, over=[clock(16.2, .2), names("kc", [EDGAR, KONRAD], until=6)], say=[("g1", .3)], pad=.2, gain=1, fill=True)
s.clip(F("kq"), 0, None, look=LOOK, over=[clock(16.55, .04)], say=[("g2", .2)], pad=.4, gain=1, fill=True)
s.card(None, chain(((EDGAR, 16.6, 44.3, KONRAD, 48.2),), (.2,)), say=[("g3", .2)], pad=.6)
s.card(None, chain(((EDGAR, 16.6, 44.3, KONRAD, 48.2), (JIN, 9.87, 11.0, DAICHI, 73.57)), (-9, .2)), say=[("g4", .4)], pad=1.6)

# ==== 結び ====
s.chapter("8last")
s.stop(-.3, 1.0)
s.music("alone", at=.3, gain=-11, fade_in=1.5)
s.clip(F("wz"), 0, None, look=LOOK, over=[names("wz", NAME)], say=[("h1", .4)], pad=.6, gain=-6, fill=True)
for take, line_, seat, at in (("xK", "h2", KONRAD, 119.4), ("xE", "h3", EDGAR, 126.6), ("xS", "h4", SEAN, 136.0), ("xD", "h5", DAICHI, 158.4)):
    s.clip(F(take), 0, None, look=LOOK, over=[end_clock(at), names(take, [seat])], say=[(line_, .4)], pad=.7, gain=-6, fill=True)
s.clip(F("jz"), 0, None, look=LOOK, say=[("h6", .9), ("h7", None)], pad=1.2, gain=-4, fill=True)
s.stop(-.3, 1.2)


def result(f, t, dur):
    lab(f)
    k = fade(t, dur, .2, .3)
    blend(f, text("勝者", 60, GREY, SANS, 600, spacing=.4), W / 2, 380, k, "mm")
    blend(f, text("ジン", 220, TINT[JIN], SANS, 800), W / 2, 540, k, "mm")
    blend(f, text("二分四十秒", 40, GREY, SANS, 500), W / 2, 720, k * ease((t - .8) / .4), "mm")


s.sound("boom", 0, -6)
s.card(None, result, say=[("h8", 1.5)], pad=1.6)
s.music("alone", at=0, skip=30, gain=-11, fade_in=1.0)
s.clip(F("jy"), 6.0, None, look=LOOK, say=[("h9", .5), ("h10", 3.6)], pad=2.6, gain=-6, fill=True, over=[lambda f, t, d: dim(f, 1 if t < d - 1.6 else (d - t) / 1.6)])
s.stop(-2.2, 2.2)
cli.main(s, T.LINES)
