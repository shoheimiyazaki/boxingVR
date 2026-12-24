"""『六つ足の隣人』（多足の生きものの自然番組）の組み立て。usage は cli.py。"""
import os
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import cli  # noqa: E402
import rokuashi_lines as T  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

if sys.argv[1] == "voice":  # 声が無いと並べられないので、先に作る
    sys.exit(cli.voice(T.ROOT, T.LINES))
s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
NIGHT = "eq=contrast=1.04:saturation=1.04:gamma=1.10"
CREAM = (232, 226, 210)
GREEN = (126, 166, 140)


def note(head, body):
    """観察の見出し: 左下に細い線と、小さな字。"""
    def over(f, t, dur):
        a = min(ease((t - .3) / .6), max(0, min(1, (4.6 - t) / .5)), max(0, (dur - t) / .25))
        if a <= 0:
            return
        box(f, 96, H - 268, 99, H - 268 + 96 * a, CREAM, a)
        blend(f, text(head, 27, GREEN, SANS, 600, spacing=.3, shadow=3), 122, H - 274, a)
        blend(f, text(body, 50, CREAM, weight=700, spacing=.08, shadow=4), 120, H - 232, a)
    return over


def label(lines, x, y, at, tick=(0, 0)):
    """絵の中の寸法の札。"""
    def over(f, t, dur):
        a = min(ease((t - at) / .4), max(0, (dur - t) / .25))
        if a > 0:
            box(f, x - 40, y - 24, x + 400, y + 150, (10, 12, 18), a * .55)
            box(f, x - 22, y - 6, x - 19, y - 6 + (30 + 62 * len(lines)) * a, GREEN, a)
            for i, (c, size) in enumerate(lines):
                blend(f, text(c, size, CREAM, weight=800 if i else 600, shadow=5), x, y + i * 46, a)
    return over


def notice(f, t, dur):
    k = fade(t - .3, 4.2, .3, .5) if .3 < t < 4.5 else 0
    if k > 0:
        blend(f, text("この番組には、出血や、体の欠ける表現があります。", 32, (225, 218, 206), SANS, 500, shadow=3), W / 2, 70, k, "mm")


# ==== 冒頭 ====
s.chapter("0open")
s.card(.6, lambda f, t, d: f.fill(0))
s.clip("run_o/far", 0, 1.9, look=NIGHT, over=[notice], gain=-2)
s.music("wild_open", at=0, gain=-13, fade_in=2.0, last=True)
s.clip("run_o/legs", .4, None, look=NIGHT, say=[("o1", .4), ("o2", 5.0)], pad=.8, gain=-3)
s.clip("run_o/eyes", 0, 2.15, look=NIGHT)


def title(f, t, dur):
    f[:] = (8, 10, 13)
    k = fade(t, dur, .01, .5)
    for i in range(6):
        a = ease((t - .15 - i * .13) / .3) * k
        x = W / 2 + (i - 2.5) * 92
        box(f, x - 2, 300 - 74 * a, x + 2, 300, GREEN, a)
    blend(f, text("六つ足の隣人", 176, CREAM, weight=900, spacing=.14), W / 2, H / 2 + 6, ease((t - .9) / .7) * k, "mm")
    blend(f, text("雨の町の、大きな生きもの", 44, GREEN, weight=600, spacing=.4), W / 2, H / 2 + 158, ease((t - 1.6) / .8) * k, "mm")


for i in range(6):
    s.sound("tock", .15 + i * .13, -6)
s.card(5.0, title)

# ==== 体 ====
s.chapter("1body")
s.clip("run_o/front", 0, None, look=NIGHT, say=[("b1", .8)], over=[note("観察　一", "体")], pad=.3)
s.freeze("run_o/front", 2.6, None, look=NIGHT, say=[("b2", .4)], over=[label([("高さ", 34), ("二・二七メートル", 62)], 1380, 300, .8), label([("重さ", 34), ("四百十キロ", 62)], 1380, 520, 4.0)], pad=.7)
s.clip("run_o/after", 0, None, look=NIGHT, say=[("b3", .3), "b4"], pad=.9, gain=-6)
s.stop(-.8, 1.6)

# ==== 走る ====
s.chapter("2run")
s.clip("run_h/far", 0, None, look=NIGHT, say=[("r1", .5)], over=[note("観察　二", "足の速さ")], pad=.1, gain=-3)
s.music("wild_walk", at=0, gain=-15, fade_in=1.0, last=True)
s.clip("run_h/far", s.items[-1].dur, None, look=NIGHT, say=[("r2", .3)], pad=.9, gain=-6)
s.clip("run_g/far", .8, 3.5, look=NIGHT, say=[("r3", .2)], gain=-3)
s.clip("run_o/far", 0, 3.0, look=NIGHT, say=[("r4", .3)], gain=-1)
s.sound("whoosh", -.1, -8)
s.card(None, bars([("人", "二本足", 64, (150, 140, 128)), ("ガルヴァ", "四つ足", 212, (96, 128, 150)), ("オルグド", "六つ足", 347, GREEN)], "〇・九秒のあいだに進む距離", start=.5, each=.7, unit=" cm"), say=[("r5", 3.0)], pad=1.4)
s.clip("run_o/legs", .2, None, look=NIGHT, say=[("r6", .3)], pad=.2, gain=-6)
s.clip("run_g/legs", .6, None, look=NIGHT, say=[("r7", .2)], pad=.4, gain=-6, fill=True)
s.clip("run_o/front", 0, None, look=NIGHT, say=[("r8", .3)], pad=.5, gain=-8)
s.clip("run_o/eyes", 0, 3.3, look=NIGHT, gain=2)
s.clip("run_o/eyes_slow", 0, None, look=NIGHT, say=[("r9", .5)], pad=1.0, gain=-3)
s.stop(-.6, 1.0)

# ==== 狩り ====
s.chapter("3hunt")
s.clip("hunt/A", 0, 2.1, look=NIGHT, over=[note("観察　三", "狩り")])
s.music("wild_hunt", at=0, gain=-13, fade_in=.3, last=True)
s.clip("hunt/eyes", 0, 1.6, look=NIGHT, say=[("h1", .0)])
s.clip("hunt/A", 1.4, 3.0, look=NIGHT)
s.clip("hunt/slow", 1.0, None, look=NIGHT, say=[("h3", 3.8)], pad=.4)
s.clip("hunt/A", 3.9, 6.5, look=NIGHT)
s.clip("saber/A", 0, .8, say=[("h4", .1)])
s.clip("saber/slow", .6, 5.4)
s.clip("saber/A", 1.7, None, say=[("h5", .3)], pad=.3, fill=True)
s.freeze("saber/A", 5.9, None, look="hue=s=0.35", say=[("h6", .3)], pad=.9)
s.stop(-1.4, 1.4)

# ==== 小さい仲間 ====
s.chapter("4small")
s.clip("run_g/front", 0, None, look=NIGHT, say=[("g1", .8)], over=[note("観察　四", "小さい仲間")], pad=.2, fill=True)
s.music("wild_walk", at=0, skip=22, gain=-15, fade_in=.8, last=True)
s.clip("run_g/A", 0, 2.0, look=NIGHT, say=[("g5", .1)])
s.clip("run_g/cut", 0, 6.6, look=NIGHT)
s.clip("run_g/A", 5.6, 10.6, look=NIGHT)
s.clip("size/A", 0, 2.0, look=NIGHT, say=[("g2", .2)])
s.clip("size/slow", .4, 6.6, look=NIGHT)
s.clip("size/A", 4.2, None, look=NIGHT, say=[("g3", .4)], pad=1.2)
s.stop(-1.0, 1.4)

# ==== 町の人たち ====
s.chapter("4town")
s.clip("k_kasa/A", 0, .7, look=NIGHT)
s.music("wild_hunt2", at=0, skip=20, gain=-15, fade_in=.4, last=True)
s.freeze("k_kasa/A", .7, None, look=NIGHT, say=[("k1", .1)], over=[note("観察　五", "町の人たち")], pad=.3)
for name, a, b in (("kasa", .7, 4.4), ("golf", 0, 2.9), ("bin", .2, 5.0), ("chochin", 0, 2.9), ("guitar", 0, 4.0), ("sign", .9, 5.6), ("ikari", 0, 2.9), ("pan", .9, 5.4), ("sasumata", 0, 6.4)):
    s.clip(f"k_{name}/A", a, b, look=NIGHT, say=[(f"k_{name}", .1)])
s.stop(-.5, .8)
s.clip("maguro/A", .9, 3.6, look=NIGHT, say=[("k2", .1)])
s.clip("maguro/low", .1, 1.4, look=NIGHT)
s.clip("maguro/low", 2.2, 4.5, look=NIGHT, say=[("k3", .1)])
s.clip("maguro/A", 6.4, 8.0, look=NIGHT)
s.clip("maguro/slow", 2.8, 7.0, look=NIGHT)
s.clip("maguro/end", 2.6, None, look="eq=gamma=1.35:contrast=1.05", say=[("k4", .6)], pad=.8, fill=True)

# ==== 鎌のない生きもの ====
s.chapter("5armless")
s.clip("armless/a", 0, 1.05, say=[("a1", .2)], over=[note("観察　六", "鎌のない生きもの")])
s.freeze("armless/a", 1.05, None, say=["a2"], pad=.5)
s.clip("armless/a_slow", .4, None, say=[("a3", .5)], pad=.4)
s.music("wild_hunt2", at=0, gain=-15, fade_in=.8, last=True)
s.clip("armless/a", 2.6, None, say=[("a4", 1.6)], pad=1.0)
s.clip("armless/a", s.items[-1].dur + 2.6, 8.0)
s.clip("armless/b", 0, 2.2, say=[("a5", .1)])
s.clip("armless/c", 0, None, say=[("a6", 1.2), ("a7", 5.0)], pad=.8)
s.stop(-.6, 1.2)
s.clip("armless/d", 5.4, 11.6)
s.music("wild_elegy", at=0, gain=-13, fade_in=1.5, last=True)
s.clip("armless/d", 11.6, None, say=[("a8", .4)], pad=.4)
s.clip("armless/d", 14.8, None, say=[("a9", 1.0)], pad=.7, fill=True)
s.stop(0, 2.0)

# ==== 落ちる ====
s.chapter("6fall")
s.clip("fall/head", 0, None, say=[("f0", .7)], over=[note("観察　七", "負ける理由")], pad=.8)
s.music("wild_open", at=0, skip=24, gain=-15, fade_in=1.0, last=True)
s.clip("ropes/A", .4, 4.0, say=[("p1", .2)])
s.clip("ropes/slow", 1.2, None, say=[("p2", .3)], pad=.3)
s.clip("ropes/A", 5.2, None, say=[("p3", .9)], pad=.6)
s.clip("fall/head", 3.2, None, say=[("f1", .2)], pad=.3)
s.clip("fall/A", 0, 4.4, say=[("f2", .3)])
s.clip("fall/A", 4.4, None, say=[("f3", 1.4)], pad=.6)
s.stop(-.8, .8)
s.clip("fall/slip", 2.6, None, say=[("f4", .3)], pad=3.6, gain=-3)
s.clip("fall/high", 5.4, 10.4, gain=2)
s.card(None, dots([0 if r["winner"] == "オルグド" else 1 for r in T.FLAT], (GREEN, (190, 84, 60)), [("オルグド", "平らな駅"), ("ジン", "刀")], "同じ二人で、四十回", "", start=.4, span=2.0, cols=8, step=92), say=[("f5", .3)], pad=.7)
s.card(None, dots([0 if r["winner"] == "オルグド" else 1 for r in T.HIGH], (GREEN, (190, 84, 60)), [("オルグド", "高いビル"), ("ジン", "刀")], "同じ二人で、四十回", "五回とも、落下", start=.4, span=2.0, cols=8, step=92), say=[("f6", .3)], pad=.9)
s.clip("fall3/A", .8, None, say=[("f7", 1.4)], pad=.6, fill=True)

# ==== 食堂 ====
s.chapter("7diner")
s.clip("diner/A", 0, .55, say=[("d1", .0)], over=[note("観察　八", "町の食堂")])
s.freeze("diner/A", .55, None, say=["d2"], over=[note("観察　八", "町の食堂")], pad=.4)
s.clip("diner/guns", 1.6, None, say=[("d3", 1.2)], pad=.8)
s.clip("diner/A", 1.6, 5.6)
s.clip("diner/A", 12.2, None, say=[("d4", 1.2)], pad=2.6)
s.clip("diner/A", 25.4, None, look="eq=gamma=1.35:contrast=1.05", say=[("d5", 2.0), "d6"], pad=.6, fill=True)

# ==== 二匹 ====
s.chapter("8twins")
s.clip("twins/B", 0, 1.2, look=NIGHT, say=[("t1", .1)], over=[note("観察　九", "二匹")])
s.music("wild_elegy", at=0, gain=-12, fade_in=1.5, last=True)
s.clip("twins/meet", .8, None, look=NIGHT, say=[("t2", .1), "t3"], pad=.3, fill=True)
s.clip("twins/A", 2.6, None, look=NIGHT, say=[("t4", 1.4)], pad=.7)
s.clip("twins/B", s.items[-1].dur + 2.6, 17.4, look=NIGHT)
s.clip("twins/A", 19.0, 27.6, look=NIGHT)
s.stop(-.6, .9)
s.clip("twins/train", 0, None, look=NIGHT, pad=0)
s.clip("twins/A", 28.9, None, look=NIGHT, say=[("t5", .3)], pad=.3, fill=True)
s.freeze("twins/A", 30.3, None, look=NIGHT + ",hue=s=0.4", say=[("t6", .5)], pad=1.6)

# ==== 結び ====
s.chapter("9end")
s.clip("run_o/far", 0, 3.0, look=NIGHT + ",reverse", gain=-60)
s.music("dawn", at=0, gain=-13, fade_in=1.5, last=True)
s.clip("run_o/after", 3.0, None, look=NIGHT, say=[("e1", .2)], pad=.5, gain=-8)
s.clip("run_o/front", 0, None, look=NIGHT, say=[("e2", .5)], pad=.6, gain=-8, fill=True)


def credit(f, t, dur):
    f[:] = (8, 10, 13)
    k = fade(t, dur, .6, 1.2)
    blend(f, text("六つ足の隣人", 84, CREAM, weight=900, spacing=.14), W / 2, 400, k, "mm")
    for i, x in enumerate(("出演　　オルグド　　ガルヴァ　　コンラート　　ヒカル　　ナウエル　　ジン", "ザ・ハンマー　　ダイチ　　ラウデル　　町のみなさん", "戦いに、台本はありません。")):
        blend(f, text(x, 30, (190, 186, 174), SANS, 400, spacing=.05), W / 2, 560 + i * 62, k * ease((t - .6 - i * .3) / .6), "mm")


s.card(7.0, credit)
s.stop(0, 2.5)

if __name__ == "__main__":
    cli.main(s, T.LINES)
