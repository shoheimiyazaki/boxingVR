"""『百番勝負 ― いちばん強い武器は、何か』の組み立て。
usage: py -3 -X utf8 tools/feature/shows/hyakuban.py plan | chapter <章> [--preview] | mix | join <出力> | captions <srt>
"""
import collections
import json
import os
import subprocess
import sys

sys.path[:0] = [os.path.dirname(os.path.dirname(os.path.abspath(__file__))), os.path.dirname(os.path.abspath(__file__))]
import hyakuban_lines as T  # noqa: E402
from draw import *  # noqa: E402,F403
from edit import *  # noqa: E402,F403

s = Show(T.ROOT)
s.lines = {k: v[0] for k, v in T.LINES.items()}
WARM = "eq=contrast=1.05:saturation=1.08:gamma=1.14"
seat = lambda rows: [r["seat"] if "seat" in r else (-1 if r["winner"] == "draw" else None) for r in rows]


def marks(rows, red, blue):
    return [r["seat"] if r.get("seat") is not None else {red: 0, blue: 1}.get(r["winner"], -1) for r in rows]


def ask(lines, small, dur=3.0, say=None):
    s.sound("clack", .02)
    s.card(dur, question(lines, small), say=say)


def tally(rows, red, blue, items, title, words, dur=None, say=None, mark=None, span=4.0, start=.5, colors=(RED, BLUE), names_=None, sound="tick"):
    """100 の点。語りは点が埋まってから。"""
    d = dots(marks(rows, red, blue), colors, [((names_ or (red, blue))[0], items[0]), ((names_ or (red, blue))[1], items[1])], title, words, start=start, span=span, mark=mark)
    for i, at in enumerate(d.ticks):
        s.sound(sound, at, -9 if i % 10 else -4)
    s.sound("stamp", d.end + .32, -5)
    after = d.end + .9
    says = [(x, after) if i == 0 else x for i, x in enumerate(say or [])]
    s.card(dur or (None if say else d.end + 2.6), d, say=says, pad=1.0)


SLOW = "setpts={}*PTS"  # 絵だけをゆっくりにする（音は消して使う）


def notice(start):
    """流血の断り書き（番組の頭の 4 秒。カットをまたいで出し続ける）。start は、このカットの始まりの番組の時刻。"""
    def draw_notice(f, t, dur):
        k = fade(start + t - .5, 4.0, .2, .4)
        if k > 0:
            blend(f, text("この番組には、出血や、体の欠ける表現があります。", 34, (225, 218, 206), SANS, 500), W / 2, H - 76, k, "mm")
    return draw_notice


# ==== 冒頭 ====
s.chapter("0open")
s.card(.5, lambda f, t, d: f.fill(0))
s.clip("a1/B", 11.6, 14.0, look=WARM, over=[notice(s.t)])
s.clip("a1/arm", 1.6, 13.0, look=WARM, say=[("o1", 9.3)], over=[notice(s.t)])
s.music("title", at=0, gain=-9)
s.songs[-1][1] = 0  # 後で題字に合わせる
s.clip("a1/A", 18.8, 23.9, look=WARM, say=[("o2", .5), ("o3", 3.0)])
s.clip("a1/ko", 0, 7.6, look=WARM)
s.clip("a1/hero", 1.2, 6.1, look=WARM, say=[("o4", .5), "o5"])
s.clip("a1h/h2", .2, None, look=WARM, pad=.3)
s.clip("a1/B", 26.6, None, look=WARM, say=["o6"], pad=.9)
TITLE = s.t


def title(f, t, dur):
    ground(f)
    if t < .04:
        f[:] = 235
    a = ease(t / .5) * fade(t, dur, .01, .35)
    blend(f, text("百番勝負", 230, weight=900, spacing=.12), W / 2 - 40, H / 2 - 50, a, "mm")
    stamp(f, W / 2 + 690, H / 2 + 40, 150, t - .55, fade(t, dur, .01, .35))
    blend(f, text("いちばん強い武器は、何か", 50, GOLD, weight=600, spacing=.35), W / 2, H / 2 + 165, ease((t - 1.1) / .8) * fade(t, dur, .01, .35), "mm")


s.sound("boom", 0, -3)
s.sound("stamp", .55, -4)
s.card(4.6, title)
s.songs[-1][1] = TITLE - 20.0

# ==== 決まり ====
s.chapter("1rule")
s.clip("a36/B", 2.6, None, look=WARM, say=[("r1", .5)], pad=.2)
s.clip("b26/end", 1.6, None, look=WARM, say=["r2"], pad=.5)
s.clip("nine", 0, None, say=[("r3", .3), "r4"], pad=.8, gain=-3)
s.clip("nine", s.items[-1].dur, None, say=["r5"], pad=.6, gain=-3)
s.stop(-1.0, 1.5)
s.card(None, question(["いちばん強い武器は、", "何か。"]), say=[("r6", .1)], pad=1.6)
s.sound("clack", .02, last=True)

# ==== 第一問 拳と刀 ====
s.chapter("2fist")
ask(["拳は、", "刀に勝てるか。"], "第一問")
s.music("tension", gain=-15, fade_in=.6)
s.clip("a36/A", 0, 1.0, look=WARM)
s.sound("whoosh", -.1, -8)
s.freeze("a36/A", 1.0, None, look=WARM, say=[("a1", .35), "a2"], over=[names("ザ・ハンマー", "ジン", "拳", "刀")], pad=.5)
s.clip("a36/A", 1.0, 5.4, look=WARM, say=[("a3", .2)])
s.clip("a36/B", 5.4, 11.0, look=WARM)
s.clip("a36/A", 11.0, None, look=WARM, say=[("a4", .4)], pad=.8)
tally(T.A, "ザ・ハンマー", "ジン", ("拳", "刀"), "第一問　拳は、刀に勝てるか", None, say=["a6"], mark=1)
s.stop(-.6, 1.2)

# ==== 第二問 刀とロングソード ====
s.chapter("3sword")
ask(["刀と、ロングソード。", "強いのは、どちらか。"], "第二問")
s.music("tension2", gain=-15, fade_in=.6)
s.clip("b26/A", 0, 1.2, look=WARM)
s.sound("whoosh", -.1, -8)
s.freeze("b26/A", 1.2, None, look=WARM, say=[("b1", .3), "b2"], over=[names("ジン", "コンラート", "刀", "ロングソード")], pad=.5)
s.clip("b26/B", 1.2, 5.6, look=WARM)
s.clip("b26/A", 5.6, 9.6, look=WARM)
s.clip("b26/parry", .2, 5.6, look=WARM, say=[("b2b", .2)])
s.clip("b26/A", 11.0, 13.2, look=WARM)
s.clip("b26/end", .6, 6.0, look=WARM)
tally(T.B, "ジン", "コンラート", ("刀", "ロングソード"), "第二問　刀と、ロングソード", None, say=["b3"], mark=26, span=3.2)
s.stop(-1.2, .4)
s.freeze("b26/A", 16.2, None, look=WARM + ",hue=s=0.25", say=[("b4", .5)], pad=1.2)
s.clip("m5/A", 0, None, look=WARM, say=[("b5", .4)], over=[corner("武器を、取り替えて")], pad=-.6)
s.music("battle3", gain=-15, last=True)
x = s.items[-1].dur
s.clip("m5/B", x, 9.9, look=WARM)
tally(T.M, "ジン", "コンラート", ("ロングソード", "刀"), "武器を、取り替えて", None, say=["b6"], mark=5, span=2.6)
s.stop(-.8, .8)
ask(["それなら、", "体も、同じにする。"], "", None, say=[("b7", .3, .35, False)])
s.clip("n58/A", 0, .9, look=WARM)
s.freeze("n58/A", .9, None, look=WARM, say=[("b8", .5), "b9"], over=[names("ジン", "ジン", "刀", "ロングソード")], pad=.6)
s.sound("stamp", .15, -6, last=True)
s.sound("stamp", .5, -6, last=True)
s.clip("n58/A", .9, 4.4, look=WARM)
s.music("battle3", gain=-15, skip=30.5, last=True)
s.clip("n58/B", 10.0, 16.2, look=WARM)
s.clip("n58/end", 0, 6.0, look=WARM)
tally(T.N, "ジン", "ジン", ("刀", "ロングソード"), "同じ体で、もう一度", None, say=["b10", "b11"], mark=58, span=2.6)
s.stop(-1.0, 1.2)

# ==== 幕あい 食堂 ====
s.chapter("4diner")
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "hyakuban_diner.py"), encoding="utf-8").read())

# ==== 第三問 棒と刀 ====
s.chapter("4stick")
ask(["木の棒は、", "刀に勝てるか。"], "第三問")
s.music("tension2", gain=-15, skip=10, fade_in=.6)
s.clip("o61/A", 0, 1.0, look=WARM)
s.sound("whoosh", -.1, -8)
s.freeze("o61/A", 1.0, None, look=WARM, say=[("s1", .3), "s2"], over=[names("ダイチ", "ジン", "棒", "刀")], pad=.5)
s.clip("o61/B", 1.0, 4.8, look=WARM)
s.clip("o61/A", 4.8, None, look=WARM, say=[("s3", .1)], pad=-1.6)
s.clip("o61/parry", .5, 6.2, look=WARM, say=[("s4", .2)])
s.clip("o61/B", 9.2, 13.9, look=WARM)
s.clip("o61/end", 0, 6.2, look=WARM)
tally(T.O, "ダイチ", "ジン", ("棒", "刀"), "第三問　木の棒は、刀に勝てるか", None, say=["s5"], mark=61, span=3.0)
s.stop(-.8, .8)

# ==== 第四問 場所 ====
s.chapter("5place")
ask(["場所が変われば、", "強さも、変わるか。"], "第四問")
s.music("battle", gain=-16, fade_in=.4)
s.clip("c79/C", 0, None, look=WARM, say=[("c1", .3), "c2"], pad=.1)
s.freeze("c79/A", 1.2, None, look=WARM, say=[("c3", .3)], over=[names("エドガー", "ダイチ", "剣と盾", "棒", colors=(BLUE, RED))], pad=.5)
s.clip("c79/A", 1.2, 5.6, look=WARM)
s.clip("c79/B", 5.6, 11.0, look=WARM)
s.clip("c79/blow", 0, None, look=WARM, say=[("c4", 2.7)], pad=.1, fill=True)
s.stop(-.3, .35)
s.clip("c79/fall", 0.6, 6.0, look=WARM, say=[("c5", 2.7)])
s.freeze("c79/A", 14.0, None, look=WARM, say=[("c6", .3)], over=[big("勝者　ダイチ", .15, 250, 120)], pad=.8)
s.sound("stamp", .15, -4, last=True)
daichi = [0 if r["winner"] == "ダイチ" and "FELL" in r["finish"] else 1 if r["winner"] == "ダイチ" else 2 if r["winner"] == "エドガー" else -1 for r in T.C]
d = dots(daichi, (GOLD, RED, BLUE), [("相手が落ちて勝ち", "ダイチ・棒"), ("打ち倒して勝ち", "ダイチ・棒"), ("エドガーの勝ち", "剣と盾")], "第四問　ビルの上", None, span=2.6, mark=79)
for i, at in enumerate(d.ticks):
    s.sound("tick", at, -9 if i % 10 else -4)
s.card(None, d, say=[("c7", d.end + .5)], pad=.8)
s.clip("e2/A", 0, None, look=WARM, say=[("e1", .4)], over=[corner("解体現場", "こん棒　対　鉄の籠手")], pad=.1)
s.music("battle", gain=-16, skip=28, last=True)
x = s.items[-1].dur
s.clip("e2/B", x, 11.6, look=WARM)
s.clip("e2/A", 15.6, 18.6, look=WARM)
s.clip("e2/B", 18.6, None, look=WARM, say=[("e2", 2.0)], pad=.5)
s.clip("d23/A", 0, None, look=WARM, say=[("d1", .4), "d2"], over=[corner("製鉄工場", "トンファー 対 短剣")], pad=.3)
s.music("battle2", gain=-16, last=True)
x = s.items[-1].dur
s.clip("d23/B", 18.6, 26.8, look=WARM)
s.clip("d23/A", 32.6, None, look=WARM, say=[("d3", .8)], pad=.6)
s.clip("d23/C", 11.0, 14.2, look=WARM)
s.stop(-.4, .3)
s.clip("d23/press", 0, 10.2, look=WARM)
s.freeze("d23/A", 42.6, None, look=WARM, say=[("d4", .5)], over=[big("勝者　ツヨシ", .15, 250, 120)], pad=1.0)
s.sound("stamp", .15, -4, last=True)

# ==== 語りの無い一試合 駅 ====
s.chapter("6rain")
s.music("rain", gain=-15, fade_in=1.5)
s.card(3.4, question(["雨の駅。", "語りは、お休みします。"]))
s.clip("k18/A", 0, 5.6, over=[corner("テユン　対　ナロン", "蹴り　対　肘")])
s.clip("k18/B", 5.6, 13.0)
s.clip("k18/A", 13.0, 20.4)
s.clip("k18/drop", .6, 6.0)
s.clip("k18/A", 24.6, 26.2)
s.clip("k18/jump", 0, 7.5)
s.clip("k18/A", 29.2, 32.6)
s.card(2.6, question(["勝者、ナロン。"]))

# ==== 第五問 光の刃 ====
s.chapter("7light")
ask(["刀は、", "光の刃に勝てるか。"], "第五問")
s.music("eerie", gain=-13, fade_in=.8)
s.clip("g20/eyes", 0, None, look=SLOW.format(2.1), say=[("f1", .3), "f2"], pad=.1, fill=True, gain=-90)  # 3.6 秒より先は、相手の体がカメラを塞ぐ
s.clip("g20/A", 1.0, None, say=[("f3", .4)], over=[corner("ヒカル　対　ジン", "光の刃　対　刀")], pad=.2)
s.clip("g20/B", 1.0 + s.items[-1].dur, 7.7)
s.clip("g20/cut", 1.0, 6.0)
tally(T.G, "ヒカル", "ジン", ("光の刃", "刀"), "第五問　光の刃と、刀", None, say=["f4", "f5"], mark=5, span=3.0, colors=((120, 200, 255), BLUE))
s.stop(-1.5, 1.4)
s.clip("g5/B", 8.4, None, say=[("f6", .3)], pad=0, over=[corner("百回のうちの、五回目")])
s.clip("g5/A", 8.4 + s.items[-1].dur, 13.5)
s.clip("g5/cut", 1.2, 8.4)
s.clip("g5/after", .8, 4.6)

# ==== 第六問 六人 ====
s.chapter("8six")
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "hyakuban_six.py"), encoding="utf-8").read())

# ==== 第七問 人でないもの ====
s.chapter("9alien")
s.music("eerie", gain=-13, skip=8)
s.clip("h13/face", 0, None, look=SLOW.format(1.6) + ",eq=contrast=1.08", say=[("h1", .5)], pad=0, fill=True, gain=-90)
s.clip("h13/A", 0, None, look=SLOW.format(2.4), say=[("h2", .15)], pad=.1, fill=True, gain=-90)
s.clip("h13/B", 0, None, say=[("h3", .1)], pad=-.4)
s.stop(-.2, .3)
x = s.items[-1].dur
s.clip("h13/A", x, 5.6, say=[("h4", 5.0 - x)])
s.card(.8, lambda f, t, d: f.fill(0))
tally(T.X, "オルグド", "コンラート", ("六本足", "ロングソード"), "第七問　人間でない方", None, say=["h5"], mark=13, span=1.6, colors=((150, 160, 172), BLUE))
s.clip("h13/hit", 1.4, 6.6)

# ==== 最後の問い 全員ジン ====
s.chapter("Ajin")
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "hyakuban_jin.py"), encoding="utf-8").read())

# ==== 第八問 銃 ====
s.chapter("Bgun")
s.card(None, lambda f, t, d: f.fill(0), say=[("j1", .8)], pad=1.0)
s.clip("f47/G", .6, None, look=SILENT, gain=-90, say=[("j2", .2)], pad=0)
s.clip("f47/G", 2.75, 4.2, look=SILENT)
s.clip("i1/shot", 0, 5.6)
s.clip("i1/A", 4.2, 7.0)
gun = T.GUN
d = dots([0 if r["winner"] == "エル・トロ" else 1 for r in gun], ((225, 225, 220), RED), [("銃の勝ち", "拳銃"), ("それ以外の勝ち", "十七人")], "十七人が、二十回ずつ", None, span=3.4, cols=20, step=38)
for i, at in enumerate(d.ticks):
    if i % 3 == 0:
        s.sound("tick", at, -8)
s.card(None, d, say=[("j3", .2), ("j4", max(d.end + .5, 6.0))], pad=.8)
s.clip("j12/shot", 0.4, 7.6, over=[corner("念のため、散弾銃でも", "六本足　対　散弾銃")])
s.clip("j12/A", 17.4, None, say=[("j5", .4)], pad=1.0)

# ==== 終わり ====
s.chapter("Cend")
s.card(1.0, lambda f, t, d: f.fill(0))
s.clip("a1h/h1", .6, 3.5, look=WARM + ",hue=s=0.35", say=[("k1", .4)])
s.clip("a1/hero", 1.4, None, look=WARM + ",hue=s=0.35", pad=.5)
s.music("ending", gain=-13, last=True, fade_in=1.0)
s.card(None, question(["あの、片腕の男です。"]), say=[("k2", .3, .35, False)], pad=1.0)
s.clip("a1/A", 0.4, 7.4, look=WARM, over=[corner("百回のうちの、一回目", "ザ・ハンマー　対　ジン")])
s.clip("a1/B", 7.4, 13.8, look=WARM, say=[("k3", 1.2)])
s.clip("a1/A", 13.8, 17.9, look=WARM)
s.clip("a1/B", 17.9, 23.9, look=WARM, say=[("k4", 1.0)])
s.clip("a1/ko", 0, 6.2, look=WARM)
s.clip("a1h/h2", 5.2, None, look=WARM, say=[("k5", 1.6)], pad=2.2, fill=True)
total = sum(1 for _ in T.all_bouts())
s.stop(4.6, 3.0)


def credits(f, t, dur):
    ground(f)
    k = fade(t, dur, .6, 1.0)
    blend(f, text("百番勝負", 120, weight=900, spacing=.12), W / 2, 300, k, "mm")
    stamp(f, W / 2 + 390, 330, 92, t - .8, k)
    for i, (a, b) in enumerate((("この番組のために行われた試合", f"{total:,} 試合"), ("語り", "Kitten TTS（Yuki）"), ("音楽・画面の音", "この番組のための自作"), ("書体", "Noto Serif JP ／ Noto Sans JP"))):
        y = 500 + i * 84
        blend(f, text(a, 34, GOLD, SANS, 500), W / 2 - 40, y, k * ease((t - .6 - i * .25) / .6), "rm")
        blend(f, text(b, 38, weight=700), W / 2 + 10, y, k * ease((t - .6 - i * .25) / .6), "lm")
    blend(f, text("試合はすべて、物理の計算の結果です。動きも勝敗も、作り替えていません。", 28, (150, 144, 134), SANS, 400), W / 2, 930, k * ease((t - 1.8) / .8), "mm")


s.card(8.0, credits)
s.sound("stamp", .8, -6, last=True)

if __name__ == "__main__":
    cmd = sys.argv[1]
    build = f"{T.ROOT}/build"
    os.makedirs(build, exist_ok=True)
    if cmd == "plan":
        for (n, a) in s.marks:
            print(f"{n:8s} {int(a // 60)}:{a % 60:04.1f}  ({s.range(n)[1] - a:.1f}s)")
        print(f"全体 {int(s.t // 60)}:{s.t % 60:04.1f}  題字 {TITLE:.2f}  試合 {total}")
        print(*s.warnings, sep="\n")
        if s.missing:
            print("まだ無い素材:", sorted(s.missing))
        if len(sys.argv) > 2:
            for it in s.items:
                print(f"{it.start:7.2f} {it.dur:5.2f} {it.name}")
    elif cmd == "chapter":
        for c in sys.argv[2].split(","):
            s.render(c, f"{build}/{c}{'.preview' if '--preview' in sys.argv else ''}.mp4", "--preview" in sys.argv)
            print(c, flush=True)
    elif cmd == "mix":
        s.mix(f"{build}/mix.wav")
    elif cmd == "join":
        pre = ".preview" if "--preview" in sys.argv else ""
        open(f"{build}/list.txt", "w").writelines(f"file '{n}{pre}.mp4'\n" for n, _ in s.marks)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", f"{build}/list.txt", "-i", f"{build}/mix.wav", "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-af", "volume=-0.8dB", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", sys.argv[2]], check=True)
        print(sys.argv[2])
