"""ライブの版の画面: 時計を止めた印・頭の上の名前・巻き戻し・2 人の読みの札と、最後の一覧。"""
import csv

import numpy as np

import screens as S
from edit import FPS, H, W, Image, blend, box, decode, dim, ease, text
from screens import BACK, GOLD, SANS, SERIF, SIDE, SOFT, WHITE

VOICE = {"実況": (255, 253, 247), "解説": (255, 226, 158)}  # 字幕の色と同じ
SHOWN = 2.6  # 答えの出た読みを残す秒


def reads(rows, names, start):
    """左下の、2 人の読みの札。start は区間の始まり（番組の秒）。"""
    def over(f, t, dur):
        p = start + t
        for i, who in enumerate(("実況", "解説")):
            live = [r for r in rows if r["who"] == who and r["at"] <= p and (r["end"] is None or p < r["end"] + SHOWN)]
            if not live:
                continue
            done = next((x for x in live if x["end"] is not None and p >= x["end"]), None)  # 答えの出た読みを、新しい読みより先に見せる
            r = done or live[-1]
            k = ease((p - r["at"]) / .3)
            y = 742 + i * 88
            a = text(f"{names['announcer' if who == '実況' else 'commentator']}の読み", 22, SOFT, SANS, 600)
            q = text(r["text"], 34, VOICE[who], SANS, 700)
            w = max(a.shape[1], q.shape[1]) + 40
            x = 52 - 60 * (1 - k)
            box(f, x, y, x + w, y + 78, BACK, .8 * k)
            box(f, x, y, x + 6, y + 78, VOICE[who], k)
            blend(f, a, x + 20, y + 20, k, "lm")
            blend(f, q, x + 20, y + 52, k, "lm")
            if done:
                z = ease((p - r["end"]) / .18)
                stamp(f, x + w + 70, y + 40, r["hit"], z, 44)
    return over


def stamp(f, x, y, hit, k, size):
    s, color = ("的中", GOLD) if hit else ("はずれ", (150, 158, 172))
    p = text(s, int(size * (1 + .5 * (1 - k))), color, SERIF, 900, stroke=3, stroke_color=BACK, shadow=4)
    blend(f, p, x, y, k, "mm")


def halted(label="時計を止めています"):
    """上の中央の、止めた印。"""
    def over(f, t, dur):
        k = ease(t / .2)
        p = text(label, 26, BACK, SANS, 700)
        w = p.shape[1] + 62
        x0, y0 = W / 2 - w / 2, 142
        box(f, x0, y0, x0 + w, y0 + 44, GOLD, .95 * k)
        for i in (0, 1):
            box(f, x0 + 18 + i * 12, y0 + 11, x0 + 25 + i * 12, y0 + 33, BACK, k)
        blend(f, p, x0 + 48, y0 + 22, k, "lm")
    return over


def heads(track, at):
    """止めたコマでの、2 人の頭の位置 [(x, y)]（撮りの .track.csv。画面の外なら None）。"""
    rows = list(csv.reader(open(track, encoding="utf-8")))
    r = rows[max(0, min(len(rows) - 1, int(round(at * FPS))))]
    spots = [(float(r[2 + 6 * i]), float(r[3 + 6 * i])) for i in range(2)]
    return [p if 40 < p[0] < W - 40 and 40 < p[1] < H - 40 else None for p in spots]


def tags(b, spots, zoom, total):
    """頭の上の名前。絵が zoom まで寄るのに合わせて動く。"""
    def over(f, t, dur):
        k = ease((t - .15) / .25)
        s = 1 + zoom * ease(t / max(.01, total))
        for side, p in zip(("red", "blue"), spots):
            if not p:
                continue
            x, y = W / 2 + (p[0] - W / 2) * s, H / 2 + (p[1] - H / 2) * s - 46
            q = text(b.names[side], 30, WHITE, SANS, 700)
            y = max(212, y)
            box(f, x - q.shape[1] / 2 - 12, y - 24, x + q.shape[1] / 2 + 12, y + 22, SIDE[side], .92 * k)
            blend(f, q, x, y - 1, k, "mm")
            for j in range(9):
                box(f, x - 9 + j, y + 22 + j, x + 9 - j, y + 23 + j, SIDE[side], .92 * k)
    return over


def rewind(path, a, b, dur, look):
    """a〜b 秒を、dur 秒で逆向きに流す。ビデオの巻き戻しのように、横の乱れを入れる。"""
    n = int(round(dur * FPS))
    span = b - a
    frames = []
    for i, f in enumerate(decode(path, a, span, look)):
        if len(frames) <= i * n / max(1, span * FPS):  # 要るコマだけを、小さくして持つ
            frames.append(np.asarray(Image.fromarray(f).resize((W // 2, H // 2), Image.BILINEAR)))
    rng = np.random.default_rng(3)
    for i in range(n):
        f = np.asarray(Image.fromarray(frames[max(0, len(frames) - 1 - i * len(frames) // n)]).resize((W, H), Image.BILINEAR)).copy()
        for _ in range(5):
            y, h = int(rng.integers(0, H - 60)), int(rng.integers(6, 46))
            f[y:y + h] = np.roll(f[y:y + h], int(rng.integers(-70, 70)), 1)
        f[::4] = (f[::4] * .72).astype(np.uint8)
        yield f


def rewinding(b, seg):
    """巻き戻しの印と、戻っていく時計。"""
    r0, _ = b.rounds[seg["round"] - 1]

    def over(f, t, dur):
        now = seg["b"] - (seg["b"] - seg["a"]) * t / dur
        for i in range(3):
            on = .35 + .65 * (int(t * 14) % 3 == 2 - i)
            for j in range(34):
                box(f, W / 2 - 190 + i * 62 + j, H / 2 - j, W / 2 - 189 + i * 62 + j, H / 2 + j, WHITE, on)
        blend(f, text(S.clock(max(0, now - r0)), 92, WHITE, SANS, 800, shadow=6), W / 2 + 130, H / 2, 1, "mm")
    return over


def resumed(f, t, dur):
    """再び動き出した印。"""
    k = 1 - ease((t - .25) / .4)
    if k > 0:
        for j in range(60):
            box(f, W / 2 - 40 + j * 1.4, H / 2 - 60 + j, W / 2 - 38 + j * 1.4, H / 2 + 60 - j, WHITE, .8 * k)


def title(b, frame, note):
    """題名: 2 人の名前だけ。"""
    base = frame.copy()
    dim(base, .26)

    def draw(f, t, dur):
        f[:] = base
        a, c = ease(t / .35), ease((t - .25) / .35)
        for side, x, k in (("red", W * .27, a), ("blue", W * .73, c)):
            n = b.names[side]
            d = -80 if side == "red" else 80
            blend(f, text(n, 138 if len(n) <= 4 else 112 if len(n) <= 6 else 92, WHITE, SERIF, 900, spacing=.04, shadow=8), x + d * (1 - k), H / 2 - 30, k, "mm")
            box(f, x - 150 * k, H / 2 + 66, x + 150 * k, H / 2 + 74, SIDE[side], k)
        blend(f, text("対", 74, GOLD, SERIF, 900, shadow=6), W / 2, H / 2 - 30, ease((t - .5) / .3), "mm")
        blend(f, text(note, 34, SOFT, SANS, 600, shadow=4), W / 2, H / 2 + 190, ease((t - .8) / .4), "mm")
    return draw


def board(rows, names, base):
    """最後の一覧: 2 人の読みと、当たり外れ。"""
    back = base.copy()
    dim(back, .2)
    rows = [r for r in rows if r["hit"] is not None]
    step = min(88, 528 / max([1] + [sum(r["who"] == w for r in rows) for w in ("実況", "解説")]))  # 全部の読みを出す（多ければ行を詰める）
    tall = min(36, step / 2 - 4)

    def draw(f, t, dur):
        f[:] = back
        blend(f, text("2 人の読み", 44, SOFT, SANS, 600), W / 2, 96, ease(t / .3), "mm")
        for who, x in (("実況", W * .27), ("解説", W * .73)):
            mine = [r for r in rows if r["who"] == who]
            blend(f, text(names["announcer" if who == "実況" else "commentator"], 58, VOICE[who], SANS, 800), x, 176, ease(t / .3), "mm")
            for i, r in enumerate(mine):
                k, y = ease((t - .5 - i * .35) / .25), 272 + i * step
                box(f, x - 400, y - tall, x + 400, y + tall, BACK, .85 * k)
                blend(f, text(r["text"], 32, WHITE if r["hit"] else SOFT, SANS, 700), x - 376, y, k, "lm")
                stamp(f, x + 318, y, r["hit"], k, 40)
            won = sum(r["hit"] for r in mine)
            blend(f, text(f"{won} / {len(mine)}", 84, GOLD, SANS, 800), x, 272 + 6 * 88 + 30, ease((t - 1 - len(mine) * .35) / .4), "mm")
    return draw
