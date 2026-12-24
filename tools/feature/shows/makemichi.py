"""『負け道』（負けた方が進む剣道大会）の組み立て。usage は cli.py。"""
import json
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import makemichi_lines as T  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
SHOTS = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "makemichi_shots.json"), encoding="utf-8"))["fights"]
CREAM, NAVY, AKA, GREY = (246, 240, 226), (38, 52, 84), (198, 62, 48), (150, 144, 134)
DAY = "eq=contrast=1.05:saturation=1.08:gamma=1.28"
KIND = {"MEN": "面", "KOTE": "小手", "DO": "胴"}


def at(take, t):
    """試合の時刻 [s] を、撮りの中の秒へ。"""
    n, k = take.split("/")
    x = next(x for x in SHOTS[n]["takes"] if x["name"] == k)
    return (t - x["from"]) / x.get("speed", 1.0)


def when(take, a):
    n, k = take.split("/")
    x = next(x for x in SHOTS[n]["takes"] if x["name"] == k)
    return x["from"] + a * x.get("speed", 1.0), x.get("speed", 1.0)


def points(left, right, marks, take, a):
    """下の得点の札。marks は (試合の秒, 0 左・1 右, 技)。一本が入った時に丸が付く。"""
    start, speed = when(take, a)

    def over(f, t, dur):
        g, k = start + t * speed, fade(t, dur, .15, .1) if a < .3 else 1
        for side, (name, c) in enumerate(((left, AKA), (right, NAVY))):
            x0 = 84 if side == 0 else W - 84 - 470
            box(f, x0, 52, x0 + 470, 124, (14, 13, 14), k * .62)
            box(f, x0 if side == 0 else x0 + 462, 52, x0 + 8 if side == 0 else x0 + 470, 124, c, k)
            blend(f, text(name, 38 if len(name) < 7 else 28, CREAM, weight=800), x0 + (30 if side == 0 else 440), 88, k, "lm" if side == 0 else "rm")
            for i, (w, who, kind) in enumerate([m for m in marks if m[1] == side and g >= m[0]]):
                x = x0 + (330 + i * 76 if side == 0 else 140 - i * 76)
                blend(f, disc(31, CREAM), x, 88, k * min(1, (g - w) / speed / .15 + .2), "mm")
                blend(f, text(KIND[kind], 40 if len(KIND[kind]) == 1 else 27, AKA, weight=900), x, 87, k, "mm")
        for w, who, kind in marks:
            z = (g - w) / speed
            if 0 <= z < 1.5:
                p = ease(z / .16) * max(0, min(1, (1.5 - z) / .3))
                blend(f, text(KIND[kind], 230, CREAM, weight=900, stroke=10, stroke_color=AKA if who == 0 else NAVY), W / 2, 770, p, "mm")
    return over


LIFT = 11  # 竹刀と足の音は、拳や刃の試合より小さい


def seg(b, take, a, z=None, say=None, pad=.6, gain=0, over=(), **k):
    """試合の a 秒から z 秒（試合の時刻）。"""
    t = f"{b[0]}/{take}"
    i = at(t, a)
    s.clip(t, i, None if z is None else at(t, z), look=DAY, say=say, pad=pad, gain=gain + LIFT, over=[points(b[1], b[2], b[3], t, i), *over], **k)


def replay(b, i, say=None, pad=.3):
    """一本の瞬間をゆっくり。"""
    t = f"{b[0]}/p{i}"
    s.clip(t, 1.2, None if say else 4.6, look=DAY, say=say, pad=pad, gain=LIFT - 4, fill=bool(say), over=[points(b[1], b[2], b[3], t, 1.2), corner("もう一度")])


def flat(f, c=CREAM):
    f[:] = c


def roundcard(n, left, right, note="", colors=(AKA, NAVY)):
    def draw(f, t, dur):
        flat(f)
        k = fade(t, dur, .02, .15)
        box(f, 0, 0, W / 2 * ease(t / .3), 16, colors[0])
        box(f, W - W / 2 * ease(t / .3), H - 16, W, H, colors[1])
        blend(f, text(n, 58, GREY, weight=700, spacing=.3), W / 2, 290, k, "mm")
        blend(f, text(left, 104 if len(left) < 7 else 84, colors[0], weight=900), W / 2 - 110, 500, k * ease((t - .1) / .3), "rm")
        blend(f, text("対", 50, GREY, weight=700), W / 2, 505, k, "mm")
        blend(f, text(right, 104 if len(right) < 7 else 78, colors[1], weight=900), W / 2 + 110, 500, k * ease((t - .1) / .3), "lm")
        if note:
            blend(f, text(note, 40, INK, SANS, 500, spacing=.1), W / 2, 720, k * ease((t - .4) / .3), "mm")
    return draw


def crowd(stages, hero=True):
    """128 の点。stages は (秒, 残りの人数)。勝った人から消え、負けた人が残る。"""
    order = np.random.default_rng(7).permutation(128)
    rank = {int(p): i for i, p in enumerate(order)}

    def draw(f, t, dur):
        flat(f)
        k = fade(t, dur, .2, .2)
        left = 128
        for w, n in stages:
            if t >= w:
                left = n
        for i in range(128):
            x, y = W / 2 + (i % 16 - 7.5) * 92, 110 + (i // 16) * 82
            gone = [w for w, n in stages if rank[i] >= n]
            a = 1 - ease((t - min(gone)) / .5) if gone else 1
            me = hero and rank[i] == 0
            if a > 0:
                blend(f, disc(27, AKA if me and t > stages[-1][0] else NAVY), x, y + (1 - a) * -40, k * a, "mm")
        blend(f, text(f"残り　{left}人", 64, INK, weight=800, spacing=.08), W / 2, 800, k, "mm")
    return draw


def stat(f, t, dur):
    flat(f)
    k = fade(t, dur, .2, .3)
    blend(f, text("ヘンリックが、取られた一本", 50, GREY, weight=700, spacing=.12), W / 2, 200, k, "mm")
    for i, c in enumerate("面小胴小面小面小小小胴小面小"[:0] or ["面", "小手", "面", "小手", "面", "胴", "小手", "小手", "小手", "面", "小手", "胴", "面", "小手"]):
        a = ease((t - .5 - i * .16) / .25) * k
        x, y = W / 2 + (i % 7 - 3) * 200, 430 + (i // 7) * 210
        hot = c == "小手" and t > 4.2
        blend(f, disc(78, AKA if hot else (222, 214, 198)), x, y, a, "mm")
        blend(f, text(c, 74 if len(c) == 1 else 58, CREAM if hot else INK, weight=900), x, y - 2, a, "mm")
    blend(f, text("十四本のうち、七本が小手", 60, AKA, weight=900), W / 2, 850, k * ease((t - 4.6) / .4), "mm")


H1 = ("h1", "ヘンリック", "ツェポ", [(5.74, 1, "MEN"), (11.22, 1, "KOTE")])
H2 = ("h2", "ヘンリック", "倉田 健太", [(15.95, 0, "KOTE"), (30.46, 1, "MEN"), (41.84, 1, "KOTE")])
H3 = ("h3", "水島 健太", "ヘンリック", [(26.1, 0, "MEN"), (36.22, 0, "DO")])
H4 = ("h4", "ロメオ", "ヘンリック", [(2.08, 1, "MEN"), (23.74, 0, "KOTE"), (30.77, 0, "KOTE")])
H5 = ("h5", "ヘンリック", "アイゼイア", [(7.13, 1, "KOTE"), (14.67, 1, "MEN")])
H6 = ("h6", "ヘンリック", "コンスタンティン", [(18.71, 1, "KOTE"), (43.47, 1, "DO")])
H7 = ("h7", "ロドリゴ", "ヘンリック", [(15.9, 0, "MEN"), (24.0, 0, "KOTE")])
SEMI = ("semi", "バウルジャン", "ロドリゴ", [(11.01, 1, "MEN"), (16.63, 0, "KOTE"), (25.56, 0, "DO")])
R1 = ("rm1", "ヘンリック", "ツェポ", [(1.9, 1, "MEN"), (15.05, 0, "MEN"), (24.3, 1, "MEN")])
R2 = ("rm2", "ヘンリック", "ツェポ", [(3.96, 1, "MEN"), (11.63, 1, "KOTE")])
R3 = ("rm3", "ヘンリック", "ツェポ", [(3.92, 0, "DO"), (13.87, 0, "DO")])
CH = ("champ", "水島 真司", "マーロン", [(3.17, 1, "MEN"), (10.08, 1, "KOTE")])

# ==== 冒頭 ====
s.chapter("0open")
s.clip("h7/face", 0, None, look=DAY, say=[("o1", .6)], pad=.5, gain=-6)
s.clip("h7/p1", 1.6, None, look=DAY, say=[("o2", .5)], pad=1.2)


def title(f, t, dur):
    flat(f)
    k = fade(t, dur, .01, .4)
    blend(f, text("負け道", 270, INK, weight=900, spacing=.16), W / 2, H / 2 - 60, k * ease(t / .25), "mm")
    if t > .6:
        stamp(f, W / 2 + 560, H / 2 - 170, 130, t - .7, k, s="負")
    blend(f, text("いちばん弱い人を決める、剣道大会", 50, AKA, weight=700, spacing=.2), W / 2, H / 2 + 170, k * ease((t - 1.1) / .5), "mm")


s.sound("boom", 0, -4)
s.sound("stamp", .7, -3)
s.card(4.4, title)
s.music("march", at=0, gain=-14, fade_in=.05, last=True)

# ==== 決まり ====
s.chapter("1rule")
s.card(None, crowd([(4.6, 64), (6.0, 32), (7.2, 16), (8.2, 8), (9.0, 4), (9.7, 2), (10.4, 1)]), say=[("r1", .4), "r2", "r3", "r4"], pad=1.0)
s.card(1.9, roundcard("一回戦", "水島 真司", "マーロン", "世界王者、登場"))
seg(CH, "A", 0, 5.4, say=[("c1", .3)])
seg(CH, "A", 5.4, 10.9)
replay(CH, 1, say=[("c2", .6)])
seg(CH, "A", 10.6, None, say=[("c3", .3)], pad=.6, fill=True)
s.clip("out/A", 4.0, None, look=DAY, say=[("x1", 1.8)], pad=1.0)
s.clip("short/A", 5.2, None, look=DAY, say=[("x2", 1.6)], pad=.5, fill=True)
s.stop(-.6, .9)

# ==== 主役 ====
s.chapter("2hero")
s.clip("h1/face", 0, None, look=DAY, say=[("h1", .5)], pad=.3, over=[corner("主役", "ヘンリック・ハルトマン　二十一歳")], gain=-8)
s.music("alone", at=0, gain=-15, fade_in=.8, last=True)
s.clip("h2/p0", .8, None, look=DAY, say=[("h2", .3)], pad=.5, gain=-6, fill=True)
s.card(1.8, roundcard("一回戦", "ヘンリック", "ツェポ"))
seg(H1, "A", 0, 6.8, say=[("a1", .2)])
replay(H1, 0, say=[("a2", 1.6)])
seg(H1, "A", 6.8, 12.0)
replay(H1, 1, say=[("a3", .8)])
seg(H1, "A", 11.6, None, say=[("a4", .3)], pad=.6, fill=True)

s.card(1.8, roundcard("二回戦", "ヘンリック", "倉田 健太", "残り　六十四人"))
seg(H2, "B", 0, 4.6, say=[("b1", .2)])
seg(H2, "A", 11.4, 17.0)
replay(H2, 0, say=[("b2", .9)])
seg(H2, "A", 24.6, 31.4, say=[("b3", .5)])
s.music("clock", at=0, skip=10, gain=-16, fade_in=.5, last=True)
seg(H2, "B", 36.6, 42.6)
seg(H2, "A", 41.9, None, say=[("b4", .2)], pad=.6, fill=True)

s.card(1.8, roundcard("三回戦", "水島 健太", "ヘンリック", "残り　三十二人"))
s.music("march", at=0, skip=40, gain=-17, fade_in=.8, last=True)
seg(H3, "A", 0, 4.4, say=[("d1", .2)])
seg(H3, "B", 21.8, 27.0)
replay(H3, 0)
seg(H3, "A", 32.0, 37.0)
replay(H3, 1, say=[("d2", .4)])
s.stop(-.6, .8)

# ==== 四回戦 ====
s.chapter("3wind")
s.card(1.8, roundcard("四回戦", "ロメオ", "ヘンリック", "残り　十六人"))
seg(H4, "A", 0, 3.4, say=[("e1", .0)])
s.music("march", at=0, skip=8, gain=-15, fade_in=.05)
replay(H4, 0, say=[("e2", .7)])
seg(H4, "A", 8.6, None, say=[("e3", 3.2)], pad=.6)
seg(H4, "B", 20.4, 23.7)
s.stop(0, .1)
seg(H4, "B", 23.7, None, say=[("e4", .5)], pad=1.0)
seg(H4, "A", 27.6, None, say=[("e5", 3.6)], pad=.3)
s.freeze("h4/A", at("h4/A", 32.0), None, look=DAY, say=[("e6", .5)], pad=.9)

s.card(1.6, roundcard("五回戦", "ヘンリック", "アイゼイア", "残り　八人"))
s.music("march", at=0, skip=20, gain=-16, fade_in=.3, last=True)
seg(H5, "A", 3.0, 8.0)
replay(H5, 0)
seg(H5, "B", 12.0, None, say=[("f1", 3.0)], pad=.5, fill=True)

# ==== もう一人 ====
def stamped(at, x):
    """負けた側に押す「負」の判。"""
    return lambda f, t, dur: stamp(f, x, 420, 150, t - at, 1, s="負") if t > at else None


def who(side):
    """ロドリゴの側にだけ出す名札（0 左・1 右）。"""
    def over(f, t, dur):
        k, x0 = fade(t, dur, .15, .1), 84 if side == 0 else W - 84 - 400
        box(f, x0, 52, x0 + 400, 132, (14, 13, 14), k * .7)
        box(f, x0 if side == 0 else x0 + 390, 52, x0 + 10 if side == 0 else x0 + 400, 132, AKA if side == 0 else NAVY, k)
        blend(f, text("ロドリゴ　世界三位", 36, CREAM, weight=800), x0 + (34 if side == 0 else 366), 92, k, "lm" if side == 0 else "rm")
    return over


s.chapter("4third")
s.clip("semi/A", 0, None, look=DAY, say=[("g0", .3), "g1"], pad=.4, gain=-8, over=[who(1)])
s.music("march", at=0, skip=30, gain=-15, fade_in=.6, last=True)
s.clip("rod1/A", 0, 4.3, look=DAY, say=[("g2", .1)], over=[who(1)])
for i, g, side in ((1, "g3", 1), (2, "g4", 0), (3, "g5", 1), (4, "g6", 0), (5, "g7", 0)):
    s.sound("clack", 0, -6)
    s.clip(f"rod{i}/A", 1.4 if i > 1 else 2.6, None, look=DAY, say=[(g, 1.6 if i > 1 else .4)], pad=.5, fill=True, over=[who(side), stamped(.5 if i == 1 else 1.7, 640 if side == 0 else W - 640)])
s.freeze("rod5/A", 4.0, None, look=DAY + ",hue=s=0.4", say=[("g8", .3)], pad=.8, over=[who(0)])
s.stop(-.6, .9)

# ==== 準決勝 ====
s.chapter("5semi")
s.card(1.8, roundcard("準決勝", "バウルジャン", "ロドリゴ", "残り　四人"))
s.music("alone", at=0, skip=4, gain=-15, fade_in=.8, last=True)
seg(SEMI, "A", 7.6, 12.4, say=[("i1", 1.6)])
seg(SEMI, "B", 14.4, 17.6)
seg(SEMI, "A", 21.0, 26.4)
replay(SEMI, 2)
seg(SEMI, "A", 26.0, None, say=[("i2", .1)], pad=.4, fill=True)
s.card(1.8, roundcard("準決勝", "ヘンリック", "コンスタンティン", "残り　四人"))
seg(H6, "A", 14.4, 20.0)
replay(H6, 0)
seg(H6, "B", 28.0, 34.0)
seg(H6, "A", 38.6, 44.2)
replay(H6, 1, say=[("i3", .4)])

# ==== 決勝 ====
s.chapter("6final")
s.sound("boom", 0, -6)
s.card(None, roundcard("決勝", "ロドリゴ", "ヘンリック", "勝てば、帰れる"), say=[("j1", .5), "j2"], pad=.8)
s.music("clock", at=0, gain=-16, fade_in=.6, last=True)
seg(H7, "A", 0, 9.0)
seg(H7, "B", 9.0, 15.4)
s.stop(0, .1)
seg(H7, "A", 15.4, 17.0)
replay(H7, 0, say=[("j3", 1.6)], pad=.9)
seg(H7, "A", 17.0, 25.0)
s.music("clock", at=0, skip=20, gain=-17, fade_in=.4, last=True)
s.stop(-1.0, .1)
replay(H7, 1, say=[("j4", 1.6)], pad=.9)
seg(H7, "A", 24.6, None, say=[("j5", .4)], pad=.7, fill=True)

# ==== 表彰 ====
s.chapter("7award")


def award(f, t, dur):
    flat(f)
    k = fade(t, dur, .2, .3)
    for m, w in ((70, 6), (88, 2)):
        for x0, y0, x1, y1 in ((m, m, W - m, m + w), (m, H - m - w, W - m, H - m), (m, m, m + w, H - m), (W - m - w, m, W - m, H - m)):
            box(f, x0, y0, x1, y1, (184, 148, 84), k)
    blend(f, text("賞状", 96, INK, weight=900, spacing=.6), W / 2 + 28, 220, k, "mm")
    blend(f, text("優勝　ヘンリック・ハルトマン", 82, INK, weight=900), W / 2, 420, k * ease((t - .4) / .5), "mm")
    for i, x in enumerate(("あなたは、百二十八人の剣士の中で、", "ただ一人、最後まで負け続けました。", "よって、ここに、これを賞します。")):
        blend(f, text(x, 46, INK, weight=600, spacing=.05), W / 2, 570 + i * 78, k * ease((t - 1.2 - i * .6) / .5), "mm")
    stamp(f, W / 2 + 590, 700, 150, t - 3.4, k, s="負")


s.sound("stamp", 3.4, -4)
s.card(None, award, say=[("k1", .8)], pad=1.6)
s.music("dawn", at=0, gain=-15, fade_in=1.0, last=True)
s.card(None, stat, say=[("k2", .4), "k3"], pad=1.0)
s.stop(-.8, 1.2)

# ==== その後 ====
s.chapter("8again")
s.clip("rm1/face", 0, None, look=DAY, say=[("l1", .5), "l2"], pad=.4, gain=-8, fill=True)
s.music("alone", at=0, skip=12, gain=-16, fade_in=.8, last=True)
s.card(1.5, roundcard("一度目", "ヘンリック", "ツェポ"))
seg(R1, "A", 11.4, 16.4)
seg(R1, "B", 20.6, None, say=[("l3", .2)], pad=.5, fill=True)
s.card(1.5, roundcard("二度目", "ヘンリック", "ツェポ"))
seg(R2, "A", 8.4, None, say=[("l4", 2.2)], pad=.4, fill=True)
s.stop(-.2, .6)
s.card(None, roundcard("三度目", "ヘンリック", "ツェポ"), say=[("l5", .4)], pad=.7)
seg(R3, "A", 0, 5.0)
replay(R3, 0, say=[("l6", 1.7), ("l7", None, .5)], pad=.5)
seg(R3, "B", 5.4, 12.6)
s.music("clock", at=0, skip=30, gain=-16, fade_in=.5, last=True)
seg(R3, "A", 12.6, 15.2)
s.stop(-.8, .3)
replay(R3, 1, say=[("l8", 1.7)], pad=.8)
s.clip("rm3/last", 2.8, None, look=DAY, say=[("l9", .5)], pad=2.0)
s.music("dawn", at=0, skip=10, gain=-13, fade_in=1.2, last=True)
s.freeze("rm3/last", 8.0, None, look=DAY, say=[("m1", .3), "m2"], pad=.8)


def credit(f, t, dur):
    flat(f)
    k = fade(t, dur, .4, 1.0)
    blend(f, text("負け道", 120, INK, weight=900, spacing=.2), W / 2, 330, k, "mm")
    for i, x in enumerate(("百二十七試合は、すべて本当に戦った結果です。", "ヘンリックの現在の成績　　大会　〇勝七敗　　再戦　一勝二敗", "ご自宅まで、お気をつけて。")):
        blend(f, text(x, 38, INK, SANS, 500, spacing=.06), W / 2, 540 + i * 84, k * ease((t - .5 - i * .5) / .6), "mm")


s.card(None, credit, say=[("m3", .5)], pad=3.0)
s.stop(0, 2.0)

if __name__ == "__main__":
    cli.main(s, T.LINES)
