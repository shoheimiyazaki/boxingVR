"""『同じ夜を、もう一度』（推理もの）の組み立て。同じ種の試合から客を一人ずつ除いてやり直す。usage は cli.py。"""
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import onajiyoru_lines as T  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

if sys.argv[1] == "voice":
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
CREAM, AMBER, GREY = (230, 222, 204), (214, 160, 84), (128, 122, 116)
NOIR = "eq=contrast=1.10:saturation=0.82:gamma=1.04,vignette=PI/5.5"
MONO = "hue=s=0,eq=contrast=1.22:brightness=-0.01:gamma=1.05,vignette=PI/4.6"
FLASH = "hue=s=0,eq=contrast=1.5:gamma=.9"


def clock(at, speed=1.0):
    """右上の時計。at は素材の頭の試合の時刻 [s]。"""
    def over(f, t, dur):
        a = fade(t, dur, .2, .15)
        box(f, W - 330, 56, W - 84, 134, (10, 9, 9), a * .55)
        blend(f, text(f"{at + t * speed:04.1f}", 60, AMBER, SANS, 700), W - 128, 95, a, "rm")
        blend(f, text("秒", 28, AMBER, SANS, 500), W - 122, 101, a, "lm")
    return over


def tag(small, big_):
    """左上の札。"""
    def over(f, t, dur):
        a = fade(t, dur, .3, .2)
        box(f, 84, 60, 90, 60 + 92 * a, AMBER, a)
        blend(f, text(small, 26, AMBER, SANS, 600, spacing=.2, shadow=3), 112, 54, a)
        blend(f, text(big_, 48, CREAM, weight=800, spacing=.05, shadow=4), 110, 94, a)
    return over


def paper(f):
    f[:] = (13, 12, 13)


def night(n, who):
    """やり直しの夜の札。"""
    def draw(f, t, dur):
        paper(f)
        k = fade(t, dur, .02, .25)
        blend(f, text(f"やり直し　{n}", 36, AMBER, SANS, 500, spacing=.35), W / 2, 400, k, "mm")
        blend(f, text(who, 92, CREAM, weight=900, spacing=.06), W / 2, 520, k * ease((t - .1) / .4), "mm")
        blend(f, text("が、いない夜", 58, GREY, weight=700, spacing=.12), W / 2, 640, k * ease((t - .5) / .4), "mm")
    return draw


def nightcard(n, who, dur=2.4, say=None):
    s.sound("clack", .02, -3)
    s.card(dur, night(n, who), say=say)


ROWS = [("黒い背広の男", "三発", "負け"), ("白い背広の男", "なし", "引き分け"), ("給仕の男", "三発", "負け"), ("白い髪の老紳士", "二発", "負け"), ("縞のセーターの客", "六発", "負け"), ("赤い前掛けの給仕", "なし", "勝ち")]


def board(f, t, dur):
    paper(f)
    k = fade(t, dur, .2, .3)
    for x, c in ((210, "いない人"), (1010, "銃声"), (1420, "ダイチ")):
        blend(f, text(c, 32, GREY, SANS, 500, spacing=.2), x, 130, k, "lm")
    box(f, 200, 172, 1720, 174, GREY, k * .6)
    for i, (who, shots, end) in enumerate(ROWS):
        a = ease((t - .3 - i * .42) / .3) * k
        y = 244 + i * 118
        hot = i == 5 and t > 5.0
        c = AMBER if hot else CREAM
        blend(f, text(who, 54, c, weight=900 if hot else 700), 210, y, a, "lm")
        blend(f, text(shots, 54, c if shots == "なし" else (196, 74, 58), weight=800), 1010, y, a, "lm")
        blend(f, text(end, 54, c if end != "負け" else GREY, weight=800), 1420, y, a, "lm")
        if hot:
            z = ease((t - 5.0) / .4)
            box(f, 200, y + 48, 200 + 1520 * z, y + 52, AMBER, k)


def sides(f, t, dur):
    """左右に並べた絵の境と札。"""
    a = fade(t, dur, .3, .2)
    box(f, W / 2 - 3, 0, W / 2 + 3, H, (8, 8, 8), 1)
    box(f, 44, 66, 232, 146, (10, 9, 9), a * .82)
    box(f, W / 2 + 34, 66, W / 2 + 452, 146, (10, 9, 9), a * .82)
    blend(f, text("あの晩", 42, CREAM, weight=800, spacing=.1, shadow=4), 70, 64, a)
    blend(f, text("彼女の、いない夜", 42, AMBER, weight=800, spacing=.1, shadow=4), W / 2 + 60, 64, a)


# ==== 冒頭 ====
s.chapter("0open")
s.card(.8, lambda f, t, d: paper(f))
s.clip("base/room", 0, None, look=MONO, say=[("o1", .6)], pad=.6, gain=-6)
s.music("noir", at=0, gain=-13, fade_in=1.2, last=True)
s.clip("base/shot1", 2.0, None, look=MONO, say=[("o2", .8)], pad=.5, gain=0)
s.clip("base/wound", 6.6, None, look=MONO, say=[("o3", .4)], pad=.3, fill=True, gain=-6)


def title(f, t, dur):
    paper(f)
    k = fade(t, dur, .02, .5)
    for i, c in enumerate(("同じ夜を、", "もう一度")):
        blend(f, text(c, 150, CREAM, weight=900, spacing=.1), W / 2 + (-120 if i == 0 else 140), 430 + i * 200, ease((t - .1 - i * .7) / .6) * k, "mm")
    blend(f, text("食堂の銃声と、六人の客", 40, AMBER, weight=600, spacing=.35), W / 2, 800, ease((t - 1.6) / .7) * k, "mm")


s.sound("boom", 0, -4)
s.card(4.8, title)

# ==== 記録 ====
s.chapter("1record")
s.clip("base/room", 0, None, look=NOIR, say=[("n1", .4)], over=[clock(0)], pad=0, gain=-4, fill=True)
s.stop(-.4, 1.2)
s.clip("base/A", 0, 4.4, look=NOIR, say=[("n2", .1)], over=[clock(0)])
s.clip("base/B", 4.4, 8.6, look=NOIR, over=[clock(4.4)], gain=2)
s.clip("base/A", 8.6, 21.4, look=NOIR, over=[clock(8.6)])
s.freeze("base/A", 21.6, None, look=NOIR + ",hue=s=0.3", say=[("n3", .4), "n4"], over=[tag("記録", "勝者　テユン　　決まり手　蹴り")], pad=.9)
s.freeze("base/A", 21.6, None, look=MONO, say=[("n5", .4)], pad=.8, zoom=.08)
s.music("noir_bass", at=0, gain=-13, fade_in=.6, last=True)

# ==== 傷を見る ====
s.chapter("2wound")
s.clip("base/shot1", 0, None, look=NOIR, say=[("s1", .4)], over=[clock(4.3, .15)], pad=1.6, gain=2)
s.clip("base/wound", .5, None, look=NOIR, say=[("s2", .3)], over=[clock(4.57, .35)], pad=.2)
s.clip("base/B", 6.2, 7.0, look=NOIR, over=[clock(6.2)], gain=2)
s.clip("base/A", 6.6, None, look=NOIR, say=[("s3", .5)], over=[clock(6.6)], pad=.5)
s.clip("base/kick", 1.9, None, look=NOIR, say=[("s4", .2)], over=[clock(14.14, .6)], pad=.3, fill=True)
s.freeze("base/B", 4.72, None, look=NOIR, say=[("s5", .3)], pad=.7)
s.stop(-.8, .8)


def rule(f, t, dur):
    paper(f)
    k = fade(t, dur, .3, .3)
    for i in range(8):
        x, y = W / 2 + (i - 3.5) * 150, 470
        gone = i == 5 and t > 9.4
        a = ease((t - .3 - i * .12) / .3) * k
        c = GREY if i < 6 else AMBER
        al = a * (1 - .92 * ease((t - 9.4) / .6) if gone else 1)
        blend(f, disc(30, c), x, y - 70, al, "mm")
        box(f, x - 34, y - 28, x + 34, y + 70, c, al)
    blend(f, text("客　六人", 30, GREY, SANS, 500, spacing=.2), W / 2 - 150, 610, k * ease((t - 1.4) / .4), "mm")
    blend(f, text("戦う二人", 30, AMBER, SANS, 500, spacing=.2), W / 2 + 450, 610, k * ease((t - 1.4) / .4), "mm")


s.card(None, rule, say=[("s6", .4), "s7", "s8"], pad=1.0)
s.music("clock", at=0, gain=-15, fade_in=.8, last=True)

# ==== 容疑者 ====
s.chapter("3six")
for i, name in enumerate(("給仕の男", "赤い前掛けの給仕", "白い髪の老紳士", "縞のセーターの客", "白い背広の男", "黒い背広の男")):
    s.sound("clack", 0, -6)
    label, say = [tag(f"{'一二三四五六'[i]}人目", name)], [(f"p{i}", .3)] + ([(f"q{i}", None, .25)] if i < 4 else [])
    if i == 4:  # 手前の二人に隠れる前の一瞬を止めて使う
        s.freeze("base/p4", 1.2, None, look=NOIR, say=say, over=label, pad=.5, zoom=.08)
    elif i == 5:
        s.clip("base/shot1", 3.2, None, look=NOIR, say=say, over=label, pad=.5, gain=-10, fill=True)
    else:
        s.clip(f"base/p{i}", 0, None, look=NOIR, say=say, over=label, pad=.5, gain=-10, fill=True)
s.stop(-.6, .8)

# ==== やり直し ====
s.chapter("4again")
nightcard("一", "黒い背広の男", None, say=[("a1", .5)])
s.music("noir_slow", at=0, gain=-15, fade_in=.6, last=True)
s.clip("no5/A", 0, 2.4, look=NOIR, over=[clock(0)])
s.clip("no5/B", 2.4, 5.6, look=NOIR, over=[clock(2.4)], gain=2)
s.clip("no5/A", 5.6, None, look=NOIR, say=[("a2", .1)], over=[clock(5.6)], pad=2.0)
s.clip("no5/A", 28.4, None, look=NOIR, say=[("a3", .8), "a4"], over=[clock(28.4)], pad=.7, fill=True)
nightcard("二", "白い背広の男", None, say=[("b1", .4)])
s.clip("no4/A", 0, 6.0, look=NOIR, over=[clock(0)])
s.clip("no4/A", 10.4, None, look=NOIR, say=[("b2", .2)], over=[clock(10.4)], pad=2.4)
s.clip("no4/late", 5.0, None, look=NOIR, say=[("b3", .4), "b4"], over=[clock(53.0)], pad=.6, fill=True)
nightcard("三", "給仕の男")
s.clip("no0/B", 1.2, 5.9, look=NOIR, over=[clock(1.2)], gain=2)
s.clip("no0/A", 13.0, None, look=NOIR, say=[("c2", .2)], over=[clock(13.0)], pad=.6)
nightcard("四", "白い髪の老紳士")
s.clip("no2/A", 11.4, None, look=NOIR, say=[("d2", .3)], over=[clock(11.4)], pad=1.0)
s.clip("no2/A", 17.2, 21.0, look=NOIR, over=[clock(17.2)], gain=2)
s.clip("no2/A", 29.6, None, look=NOIR, say=[("d3", .3)], over=[clock(29.6)], pad=1.0)
nightcard("五", "縞のセーターの客")
s.clip("no3/B", 1.6, 7.6, look=NOIR, over=[clock(1.6)], gain=2)
s.clip("no3/A", 9.0, None, look=NOIR, say=[("e2", .1)], over=[clock(9.0)], pad=.5)
s.stop(-.8, .8)
s.freeze("base/p1", 2.0, None, look=MONO, say=[("f1", .5)], pad=.8)
nightcard("六", "赤い前掛けの給仕", 2.8)
s.clip("no1/A", 0, 3.7, look=NOIR, over=[clock(0)])
s.clip("no1/hit", .4, 5.4, look=NOIR, over=[clock(3.68, .2)])
s.clip("no1/A", 4.7, None, look=NOIR, say=[("f2", 3.4)], over=[clock(4.7)], pad=1.0)

# ==== 並べる ====
s.chapter("5board")
for i in range(6):
    s.sound("tick", .35 + i * .42, -4)
s.card(None, board, say=[("g1", 3.0)], pad=1.3)
s.music("noir_bass", at=0, gain=-15, fade_in=.6, last=True)
s.clip("empty/room", 0, 2.6, look=NOIR, say=[("g2", .3)])
s.clip("empty/A", 4.2, None, look=NOIR, over=[clock(28.2)], pad=1.4)
s.stop(-.6, .8)

# ==== 何をしたか ====
s.chapter("6girl")
s.freeze("girl/fall", 6.6, None, look=NOIR, say=[("h1", .4)], pad=.5)
s.music("clock", at=0, gain=-16, fade_in=.6, last=True)
s.clip("girl/fall", 0, 6.0, look=NOIR, say=[("h2", .7), ("h3", 3.0)], over=[clock(0, .4)])
s.clip("girl/beyond", 2.4, None, look=NOIR, say=[("h4", .5)], over=[clock(2.4)], pad=.4)
s.stop(-.4, .5)
s.clip("split/AB", 0, .3, look=NOIR, over=[sides])
s.freeze("split/AB", .3, None, look=NOIR, say=[("i1", .3)], over=[sides], pad=.5, zoom=0)
s.clip("split/AB", .3, 1.0, look=NOIR, over=[sides, clock(.3)])
s.freeze("split/AB", 1.0, None, look=NOIR, say=[("i2", .2)], over=[sides, clock(1.0, 0)], pad=.4, zoom=0)
s.clip("split/AB", 1.0, 3.2, look=NOIR, over=[sides, clock(1.0)])
s.freeze("split/AB", 3.2, None, look=NOIR, say=[("i3", .2)], over=[sides, clock(3.2, 0)], pad=.4, zoom=0)
s.clip("split/AB", 3.2, 4.15, look=NOIR, over=[sides, clock(3.2)])
s.freeze("split/AB", 4.15, None, look=NOIR, say=[("i4", .4)], over=[sides, clock(4.15, 0)], pad=.4, zoom=0)
s.clip("split/AB", 4.15, 4.74, look=NOIR, over=[sides, clock(4.15)], gain=3)
s.freeze("split/AB", 4.74, None, look=NOIR, say=[("i5", .5), "i6"], over=[sides, clock(4.74, 0)], pad=1.0, zoom=0)
s.clip("split/AB", 4.74, 8.6, look=NOIR, over=[sides, clock(4.74)])

# ==== 結び ====
s.chapter("7end")
s.clip("base/top", 0, None, look=MONO, say=[("z1", .5)], pad=.4, gain=-14, fill=True)
s.music("noir", at=0, skip=30, gain=-14, fade_in=1.0, last=True)
s.clip("base/B", 0, None, look=MONO, say=[("z2", .4)], pad=.6, gain=-14, fill=True)
s.card(None, lambda f, t, d: (paper(f), blend(f, text("調書　終わり", 60, CREAM, weight=800, spacing=.3), W / 2, H / 2, fade(t, d, .3, .4), "mm")), say=[("z3", .3)], pad=1.0)
s.stop(-.6, .6)
s.card(1.4, lambda f, t, d: paper(f))
s.freeze("girl/fall", .1, None, look=NOIR, say=[("z4", .2), "z5"], over=[clock(0, 0)], pad=.6, zoom=.10)
s.freeze("girl/fall", .1, None, look=MONO, say=[("z6", .4)], pad=1.2, zoom=.0)


def credit(f, t, dur):
    paper(f)
    k = fade(t, dur, .5, 1.2)
    blend(f, text("同じ夜を、もう一度", 80, CREAM, weight=900, spacing=.1), W / 2, 390, k, "mm")
    for i, x in enumerate(("出演　　ダイチ　　テユン　　食堂のみなさん", "八つの夜は、どれも同じ始まりから、本当にやり直したものです。", "映像も、結果も、作り替えていません。")):
        blend(f, text(x, 32, (186, 180, 168), SANS, 400, spacing=.05), W / 2, 560 + i * 64, k * ease((t - .5 - i * .3) / .6), "mm")


s.card(6.5, credit)
s.music("noir", at=0, skip=52, gain=-13, fade_in=.8, last=True)
s.stop(0, 1.8)

if __name__ == "__main__":
    cli.main(s, T.LINES)
