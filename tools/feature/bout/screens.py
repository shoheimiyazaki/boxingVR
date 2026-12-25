"""試合の番組の画面: 生で流す間の得点板・当たった技と場所の札・数え、選手の比較、当てた場所の図。言葉は試合の記録から作る。"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from edit import H, SANS, SERIF, W, Image, ImageDraw, blend, box, dim, ease, text  # noqa: E402
from record import COUNT, STRONG, gap  # noqa: E402

BACK, WHITE, SOFT, GOLD = (15, 17, 21), (244, 242, 236), (176, 180, 188), (232, 188, 92)
SIDE = {"red": (222, 66, 52), "blue": (66, 128, 232)}
LOOK = "eq=contrast=1.05:gamma=1.06:saturation=1.05"
CLEAR = 1.7  # 当たりの札を出しておく秒


def clock(x):
    return f"{int(x // 60)}:{int(x % 60):02d}"


def board(b, seg):
    """上の得点板: 名前・ラウンド・時間。"""
    n = seg["round"]
    r0, r1 = b.rounds[n - 1]

    def over(f, t, dur):
        now = min(max(seg["a"] + t * seg["speed"], r0), r1)
        box(f, W / 2 - 92, 34, W / 2 + 92, 96, BACK, .82)
        blend(f, text(clock(now - r0), 40, WHITE, SANS, 700), W / 2, 60, 1, "mm")
        if b.counted:
            blend(f, text(f"ラウンド {n}", 21, SOFT, SANS, 600), W / 2, 112, 1, "mm")
        for side, d in (("red", -1), ("blue", 1)):
            p = text(b.names[side], 36, WHITE, SANS, 700)
            w = p.shape[1] + 34
            x0, x1 = (W / 2 - 98 - w, W / 2 - 98) if d < 0 else (W / 2 + 98, W / 2 + 98 + w)
            box(f, x0, 34, x1, 96, BACK, .82)
            box(f, x0, 92, x1, 96, SIDE[side])
            blend(f, p, (x0 + x1) / 2, 60, 1, "mm")
            for i in range(sum(1 for d_ in b.downs if d_["who"] == side and d_["t"] <= now)):  # 倒れた回数の印
                blend(f, text("ダウン", 20, GOLD, SANS, 700), (x0 + 16 + i * 74) if d < 0 else (x1 - 16 - i * 74), 114, 1, "lm" if d < 0 else "rm")
    return over


def calls(b, seg):
    """当たった技と場所の札（当てた側の色、当てた側の端に）。同じ場所に何発目か、相手が打っている最中だったかも出す。守った側にも、外した距離と武器で受けたことを出す（技は、当てた側だけの物ではない）。"""
    rows = []
    for t, who, note in b.near:
        g = gap(note)
        if g and seg["a"] - CLEAR <= t < seg["b"]:
            rows.append(({"t": t, "by": who, "clean": True, "where": "かわした", "move": f"{g[0]}まで {g[1]} cm", "head": 0, "damage": 0, "cut": 0}, 0))
    for t, who, _ in b.parries:
        if seg["a"] - CLEAR <= t < seg["b"]:
            rows.append(({"t": t, "by": who, "clean": True, "where": "受けた", "move": "相手の武器を", "head": 0, "damage": 0, "cut": 0}, 0))
    for h in b.between(seg["a"] - CLEAR, seg["b"]):
        nth = sum(1 for x in b.hits if x["t"] <= h["t"] and x["by"] == h["by"] and x["where"] == h["where"] and x["clean"])
        rows.append((h, nth))
    met = {id(h) for h, n in rows if n and any(abs(t - h["t"]) < .03 and who == h["by"] for t, who in b.counters)}
    rows.sort(key=lambda r: r[0]["t"])

    def over(f, t, dur):
        now = seg["a"] + t * seg["speed"]
        for side in ("red", "blue"):
            live = [(h, n) for h, n in rows if h["by"] == side and 0 <= now - h["t"] < CLEAR][-3:]
            for i, (h, n) in enumerate(reversed(live)):
                age = now - h["t"]
                k = min(1, age / .06, (CLEAR - age) / .3) * (1 if h["clean"] else .55)
                y = 236 + i * 84
                strong = b.big(h) >= STRONG
                p = text(h["where"] if h["clean"] else "受けた", 52 if strong else 42, GOLD if strong else WHITE, SANS, 800, shadow=4)
                q = text(h["move"] + (f"　{n} 発目" if h["clean"] and n > 1 else "") + ("　カウンター" if id(h) in met else ""), 25, SOFT, SANS, 600, shadow=3)
                x = 70 if side == "red" else W - 70
                a = "l" if side == "red" else "r"
                w = max(p.shape[1], q.shape[1]) + 34
                box(f, *((x - 18, y - 32, x + w, y + 46) if a == "l" else (x - w, y - 32, x + 18, y + 46)), BACK, .6 * k)
                box(f, *((x - 18, y - 32, x - 12, y + 46) if a == "l" else (x + 12, y - 32, x + 18, y + 46)), SIDE[side], k)
                blend(f, p, x, y, k, a + "m")
                blend(f, q, x, y + 32, k, a + "m")
    return over


def count(b, seg):
    """倒れている間の数え。"""
    def over(f, t, dur):
        now = seg["a"] + t * seg["speed"]
        for d in b.downs if b.counted else ():
            n = int((now - d["t"]) / COUNT)
            if 1 <= n <= 10 and now < (d["up"] or b.end + .5):
                p = ((now - d["t"]) / COUNT) % 1
                blend(f, text("〇一二三四五六七八九十"[n], 230, WHITE, SERIF, 900, stroke=8, stroke_color=(150, 30, 22), shadow=8), W - 240, 600 - 26 * (1 - min(1, p * 6)), .35 + .65 * min(1, p * 6), "mm")
    return over


def slow(b, seg):
    """見直しの映像の札: 左上に「もう一度」、当たった瞬間から技と場所。"""
    h = next((x for x in b.hits if x["t"] == seg.get("hit")), None)

    def over(f, t, dur):
        box(f, 64, 62, 70, 112, GOLD)
        blend(f, text("もう一度", 38, WHITE, SANS, 700, shadow=3), 80, 87, 1, "lm")
        now = seg["a"] + t * seg["speed"]
        if h and now >= h["t"]:
            k = ease((now - h["t"]) / seg["speed"] / .15)
            p, q = text(h["where"], 92, GOLD, SANS, 800, shadow=6), text(f"{b.names[h['by']]}の{h['move']}", 36, WHITE, SANS, 600, shadow=4)
            blend(f, p, 72, 250 - 14 * (1 - k), k, "lm")
            blend(f, q, 76, 322, k, "lm")
    return over


def tape(p, other, side):
    """選手の姿の横の表。二人目では、一人目の数も並べて比べる。"""
    f0, r = p["profile"], p["profile"]["fightRecord"]
    rows = [("身長", f"{f0['heightCm']}", "cm"), ("体重", f"{f0['weightKg']}", "kg"), ("戦績", f"{r['wins']}勝 {r['losses']}敗", ""), ("K.O.", f"{r['kos']}", "")]
    old = None
    if other:
        g = other["profile"]
        old = [str(g["heightCm"]), str(g["weightKg"]), f"{g['fightRecord']['wins']}勝 {g['fightRecord']['losses']}敗", str(g["fightRecord"]["kos"])]
    left = side == "blue"  # 顔が向く側を空ける

    def over(f, t, dur):
        x0, x1 = (90, 820) if left else (W - 820, W - 90)
        a = ease(t / .4)
        box(f, x0, 170, x1, 860, BACK, .74 * a)
        box(f, x0, 170, x0 + 8, 860, SIDE[side], a)
        blend(f, text(p["tagline"], 34, GOLD, SANS, 600), x0 + 50, 232, a, "lm")
        blend(f, text(p["hudName"], 92 if len(p["hudName"]) <= 6 else 72, WHITE, SERIF, 900), x0 + 46, 312, a, "lm")
        for i, (label, v, unit) in enumerate(rows):
            k, y = ease((t - .5 - i * .35) / .35), 446 + i * 100
            blend(f, text(label, 32, SOFT, SANS, 600), x0 + 50, y, k, "lm")
            blend(f, text(v + unit, 60, WHITE, SANS, 700), x1 - 46, y, k, "rm")
            if old:
                blend(f, text(old[i] + unit, 30, SOFT, SANS, 600), x0 + 170, y, k * .9, "lm")
            box(f, x0 + 50, y + 48, x1 - 46, y + 50, (70, 74, 82), .8 * k)
    return over


# 体の図の上の場所（体の幅・高さを 1 とした位置。向かって左が本人の右）
SPOTS = {"あご": (0, -.80), "こめかみ": (.07, -.90), "頭": (0, -.94), "鼻": (0, -.86), "目": (.03, -.89), "首": (0, -.73), "胸": (.09, -.56), "みぞおち": (0, -.43), "腹": (0, -.28), "右の脇腹": (-.13, -.36), "左の脇腹": (.13, -.36), "腰の横": (.15, -.16),
         "肩": (.24, -.62), "肘": (.33, -.38), "構えた腕": (-.31, -.44), "前腕": (-.31, -.26), "腕": (-.33, -.36), "手": (.36, -.16), "太もも": (.09, .10), "膝": (.09, .32), "すね": (.09, .52), "脚": (.09, .2), "足": (.09, .72), "股": (0, -.06), "背中": (.05, -.5)}


def figure(size, color):
    """正面を向いて立つ人の形（四角の部位だけ）。"""
    im = Image.new("RGBA", (int(size * 1.1), int(size * 1.95)), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = im.width / 2, size * 1.06

    def part(x, y, w, h):
        d.rounded_rectangle((cx + (x - w / 2) * size, cy + y * size, cx + (x + w / 2) * size, cy + (y + h) * size), size * .035, fill=color + (255,))
    part(0, -1.0, .19, .24), part(0, -.70, .42, .36), part(0, -.33, .36, .30)
    for s in (-1, 1):
        part(s * .275, -.69, .115, .34), part(s * .305, -.34, .10, .30), part(s * .10, -.02, .165, .38), part(s * .10, .37, .14, .38)
    return np.asarray(im), cx, cy


def body_map(b, until=1e9):
    """当てた場所の図: 2 人の体に、試合を通して（until があればその時刻まで）当たった所を点で打つ（大きいほど重い当たり、薄い点は腕や肩で受けた分）。"""
    all_hits = [h for h in b.hits if h["t"] <= until]
    size = 400
    fig, cx, cy = figure(size, (58, 64, 74))
    marks = {"red": [], "blue": []}
    seen = {}
    for h in all_hits:
        k = (h["to"], h["where"])
        i = seen[k] = seen.get(k, -1) + 1
        x, y = SPOTS.get(h["where"], (0, -.3))
        r, a = .034 * math.sqrt(i), i * 2.4  # 同じ場所の点は渦に並べる
        marks[h["to"]].append((h, x + r * math.cos(a), y + r * math.sin(a)))
    order = {id(h): i for i, h in enumerate(all_hits)}

    def draw(f, t, dur):
        f[:] = BACK
        blend(f, text("当たった場所", 40, SOFT, SANS, 600), W / 2, 74, 1, "mm")
        for side, x0 in (("red", W * .27), ("blue", W * .73)):
            foe = "blue" if side == "red" else "red"
            blend(f, text(b.names[side], 50, WHITE, SANS, 700), x0, 136, 1, "mm")
            box(f, x0 - 70, 170, x0 + 70, 175, SIDE[side])
            blend(f, fig, x0 - cx, 578 - cy + 40, 1, "lt")
            shown = 0
            for h, x, y in marks[side]:
                when = .6 + order[id(h)] / max(1, len(all_hits)) * min(5.0, dur - 3)
                k = ease((t - when) / .15)
                if k <= 0:
                    continue
                shown += h["clean"]
                r = int(6 + min(13, b.big(h) * .8))
                blend(f, dot(r, GOLD if b.big(h) >= STRONG else SIDE[foe]), x0 + x * size, 618 + y * size, k * (1 if h["clean"] else .4), "mm")
            blend(f, text(f"{shown} 発", 74, WHITE, SANS, 800), x0 + (250 if side == "red" else -250), 420, 1, "mm")
            blend(f, text("もらった", 26, SOFT, SANS, 600), x0 + (250 if side == "red" else -250), 482, 1, "mm")
    return draw


_dots = {}


def dot(r, color):
    if (r, color) not in _dots:
        im = Image.new("RGBA", (8 * r + 16, 8 * r + 16), color + (0,))
        ImageDraw.Draw(im).ellipse((8, 8, 8 * r + 8, 8 * r + 8), fill=color + (255,), outline=BACK + (255,), width=6)
        _dots[r, color] = np.asarray(im.resize((2 * r + 4, 2 * r + 4), Image.LANCZOS))
    return _dots[r, color]


def verdict(b):
    """決着の画面: K.O. の字と、勝った側の名前。"""
    how = "K.O." if "K.O" in b.finish else "判定" if b.winner else "引き分け"
    name = f"勝者　{b.names[b.winner]}" if b.winner else ""

    def over(f, t, dur):
        k, q = ease((t - .15) / .25), ease((t - .7) / .35)
        dim(f, 1 - .35 * k)
        blend(f, text(how, 250, GOLD, SERIF, 900, stroke=6, stroke_color=BACK, shadow=10), W / 2, 460 - 30 * (1 - k), k, "mm")
        if name:
            blend(f, text(name, 78, WHITE, SANS, 800, shadow=6), W / 2, 660, q, "mm")
            box(f, W / 2 - 300 * q, 722, W / 2 + 300 * q, 730, SIDE[b.winner], q)
    return over


def title(name, still_, sub):
    base = still_.copy()
    dim(base, .3)

    def draw(f, t, dur):
        f[:] = base
        a = ease(t / .5)
        blend(f, text(name, 132 if len(name) <= 9 else 104, WHITE, SERIF, 900, spacing=.06, shadow=8), W / 2, H / 2 - 20, a, "mm")
        box(f, W / 2 - 170 * a, H / 2 + 84, W / 2 + 170 * a, H / 2 + 88, GOLD)
        blend(f, text(sub, 38, SOFT, SANS, 600, shadow=4), W / 2, H / 2 + 136, ease((t - .5) / .4), "mm")
    return draw
