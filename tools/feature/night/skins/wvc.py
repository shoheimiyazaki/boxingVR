"""WVC の画面: 年末の大型特番。温白と橙の明るい面、真ん中が一段高い「舞台」の札、二重縁の極太の字。設計は Codex Astra。

- 生中継: 左上に大きさの違う字で組んだラウンドと時計。名札が顔の上、意識と血液は顔の両わきの縦の柱。
- リプレイ: 上と左右の白い枠と、橙の「リプレイ」。
- 場面の変わり目: 橙の舞台が下からせり上がり、上へ抜ける。
"""
import numpy as np

import english as EN
import tv as TV
from edit import H, W, blend, box, ease
from skins import _draw as D

ORANGE, PAPER, INK, WHITE, MUTED = (245, 122, 56), (255, 246, 230), (40, 31, 27), (255, 255, 255), (110, 105, 99)
TRACK, CORNER = (76, 72, 69), {"red": (206, 20, 32), "blue": (18, 78, 196)}
POP, LABEL = ("HGRPP1.TTC", 1, None), ("HGRPRE.TTC", 1, None)
EDGE, HERO, GIANT = ((6, INK),), ((8, INK), (5, WHITE)), ((12, WHITE), (12, ORANGE))  # 色の面の上の白い字 / 顔や絵の上の白い字 / 画面いっぱいの字
D.LATIN |= {POP: ("ariblk.ttf", 0, None), LABEL: ("framd.ttf", 0, None)}
_cache = {}


def word(f, s, size, x, y, anchor="mm", color=INK, k=1.0, edges=(), most=None, face=POP):
    return D.put(f, s, size, face, x, y, anchor, color, k, edges, most=most)


def stage(f, x0, y0, x1, y1, color=PAPER, accent=None, k=1.0):
    """舞台の形の札: 真ん中が一段高い。"""
    z, w = min(22, (y1 - y0) * .16), x1 - x0
    box(f, x0, y0 + z, x1, y1, color, k)
    box(f, x0 + w * .22, y0, x0 + w * .78, y0 + z, accent or color, k)


def mark(f, x, y, h, k=1.0):
    """WVC の印（左上の角が x, y）。"""
    if h not in _cache:
        u = h / 100
        p = np.zeros((h, int(280 * u), 4), np.uint8)
        p[int(20 * u):, :, :] = ORANGE + (255,)
        p[:int(20 * u) + 1, int(70 * u):int(210 * u)] = ORANGE + (255,)
        rgb = p[..., :3].copy()
        word(rgb, "WVC", 72 * u, 140 * u, 58 * u, color=WHITE, edges=((max(2, round(6 * u)), INK),))
        p[..., :3] = rgb
        _cache[h] = p
    blend(f, _cache[h], x, y, k)


# ---- 場面の変わり目 ----
def wipe(org, q):
    """橙の舞台が、真ん中から先にせり上がって画面を覆い、上へ抜ける。"""
    rise = lambda x: 1 - (1 - min(1, max(0, x))) ** 3

    def over(f, t, dur):
        u = q(t)
        if not -TV.WIPE < u < TV.WIPE:
            return
        for x0, x1, late in ((0, 640, .08), (1280, W, .08), (640, 1280, 0)):
            if u < 0:
                y0, y1 = H * (1 - rise((u + TV.WIPE - late) / .38)), H
            else:
                y0, y1 = 0, H * (1 - rise((u - late) / (TV.WIPE - .08)))
            box(f, x0, y0, x1, y1, ORANGE)
            edge = y0 if u < 0 else y1
            if 0 < edge < H:
                box(f, x0, edge - 7, x1, edge + 7, PAPER)
        if abs(u) < .12:
            word(f, "WVC", 340, W / 2, H / 2, color=WHITE, k=min(1, (.12 - abs(u)) / .05), edges=((20, INK),))
    return over


def frame(org, q=None):
    def over(f, t, dur):
        for a in ((0, 0, W, 20), (0, 0, 20, H - 20), (W - 20, 0, W, H - 20)):
            box(f, *a, PAPER)
        box(f, 0, H - 20, W, H, ORANGE)
        stage(f, 1480, 20, 1876, 132, ORANGE)
        word(f, "リプレイ", 66, 1678, 82, color=WHITE, edges=EDGE)
    return over


def slow(speed):
    def over(f, t, dur):
        box(f, 1196, 42, 1464, 122, INK, .94)
        word(f, "スロー" if speed > .02 else "静止画", 46, 1330, 82, color=PAPER, face=LABEL)
    return over


# ---- 生中継 ----
def live(org, on=True):
    def over(f, t, dur):
        stage(f, 1580, 40, 1876, 128, PAPER, ORANGE)
        word(f, "生中継", 54, 1728, 90)
    return over


def bug(org, label, digits, warn=None, right=False):
    """左上: 印と、ラウンド・時計の舞台。最後の 10 秒は、時計の地が墨になる。"""
    def over(f, t, dur):
        a, b = label(t), digits(t)
        mark(f, 44, 40, 88)
        stage(f, 306, 40, 306 + (620 if b else 460), 142, PAPER, ORANGE)
        n = D.parts(a)
        if n and EN.on:
            word(f, "ROUND", 50, 430, 100)
            word(f, n[0], 82, 600, 98)
        elif n:
            word(f, "第", 46, 350, 104)
            word(f, n[0], 98, 412, 90)
            word(f, "ラウンド", 46, 552, 104)
        else:
            word(f, "休憩" if b else a, 60, 506 if b else 536, 98, most=420)
        if b:
            hot = warn and warn(t)
            if hot:
                box(f, 690, 62, 926, 142, INK)
            word(f, b, 78, 808, 100, color=PAPER if hot else INK)
    return over


FACE = 250


def corners(org, fight, path, now_of, look=""):
    """両端: コーナーの色の名札、その下に顔、顔の両わきに意識と血液の柱。"""
    step = D.feed(path, look, FACE)

    def over(f, t, dur):
        g, now = step(), now_of(t)
        for i, s in enumerate(("red", "blue")):
            x0, c = (W - 44 - 370 if s == "blue" else 44), CORNER[s]
            y1 = H - 44
            y0 = y1 - FACE
            box(f, x0, y0, x0 + 370, y1, INK, .94)
            box(f, x0 + 54, y0, x0 + 316, y1, c)
            if g is not None:
                f[y0:y0 + FACE - 6, x0 + 60:x0 + 60 + FACE] = g[i * FACE:(i + 1) * FACE - 6]
            stage(f, x0, y0 - 86, x0 + 370, y0, c)
            word(f, fight.names[s], 60, x0 + 185, y0 - 38, color=WHITE, edges=EDGE, most=350)
            v = fight.mind(s, now)
            for x, name, value, color in ((x0 + 27, "意識", v["consciousness"], PAPER), (x0 + 343, "血液", 1 - v["blood_lost"] / .55, ORANGE)):
                name = EN.screen(name)
                size, drop = (24, 21) if EN.on else (30, 32)
                for j, ch in enumerate(name):
                    word(f, ch, size, x, y0 + 24 + j * drop, color=PAPER, face=LABEL)
                a, z = y0 + 24 + len(name) * drop, y1 - 10
                box(f, x - 14, a, x + 14, z, TRACK)
                box(f, x - 14, z - (z - a) * max(0, min(1, value)), x + 14, z, color)
    return over


def hits(org, rows, now_of):
    """強い当たり: 当てた側の名札の上に、舞台ごと飛び出す。"""
    def over(f, t, dur):
        now, hold = now_of(t), 1.5
        for side in ("red", "blue"):
            for at, _, part, speed in [r for r in rows if r[1] == side and 0 <= now - r[0] < hold][-1:]:
                u = now - at
                k, x = min(1, u / .06, (hold - u) / .2), (W - 44 - 185 if side == "blue" else 44 + 185)
                stage(f, x - 185, 520, x + 185, 684, PAPER, ORANGE, k)
                word(f, part, 74 * D.pop(u / .16), x, 584, k=k, most=344)
                if speed:
                    word(f, f"時速{speed}キロ", 44, x, 652, k=k, most=340)
    return over


def count(org, fight, now_of, step=1.678):
    """カウント: 右上の「生中継」の下。倒れた選手は画面の真ん中に写るので、そこへは何も置かない。"""
    def over(f, t, dur):
        c = TV.counted(fight, now_of(t), step)
        if c:
            stage(f, 1580, 148, 1876, 420, INK, ORANGE)
            word(f, str(c[0]), 230 * D.pop(c[1] * step / .16), 1728, 288, color=PAPER, k=min(1, (1 - c[1]) / .1), most=270)
    return over


def big(org, s, sub="", at=0.0, hold=2.0, y=430, back=True):
    """ラウンドの舞台。「第」「2」「ラウンド」の大きさを変える。"""
    def over(f, t, dur):
        u = t - at
        if not 0 <= u < hold:
            return
        k, p, n = min(1, u / .12, (hold - u) / .2), D.pop(u / .3), D.parts(s)
        stage(f, 260, 290, 1660, 594, PAPER, ORANGE, k)
        if n and EN.on:
            word(f, "END OF ROUND" if n[1] else "ROUND", (110 if n[1] else 190) * p, 830, 452, k=k, most=1000)
            word(f, n[0], 300 * p, 1480, 440, color=ORANGE, k=k, edges=HERO)
        elif n:
            word(f, "第", 150 * p, 470, 474, k=k)
            word(f, n[0], 320 * p, 670, 440, color=ORANGE, k=k, edges=HERO)
            word(f, "ラウンド", 150 * p, 1140, 474, k=k, most=760)
            if n[1]:
                stage(f, 710, 606, 1210, 726, ORANGE, None, k)
                word(f, n[1], 88, 960, 672, color=WHITE, k=k, edges=EDGE)
        else:
            word(f, s, 200 * p, W / 2, 452, k=k, most=1240)
        if sub:
            word(f, sub, 56, W / 2, 660, color=WHITE, k=k, edges=EDGE, most=1300)
    return over


def third(org, head, main, note="", start=.3, side="left", y=None):
    """下の舞台: 橙の見出しと、温白の本文。"""
    def over(f, t, dur):
        k = ease((t - start) / .3)
        if k <= 0:
            return
        y0 = y if y is not None else 752
        a = min(980, D.width(main, 80, POP))
        b = min(560, D.width(note, 42, LABEL)) if note else 0
        w = max(520, a + b + (110 if note else 64))
        d = 24 * (1 - k)
        stage(f, 44, y0 + d, 44 + w, y0 + 132 + d, PAPER, None, k)
        hw = max(260, D.width(head, 46, POP, EDGE) + 56)
        box(f, 44, y0 - 50 + d, 44 + hw, y0 + 20 + d, ORANGE, k)
        word(f, head, 46, 44 + hw / 2, y0 - 15 + d, color=WHITE, k=k, edges=EDGE)
        word(f, main, 80, 76, y0 + 78 + d, "lm", k=k, most=980)
        if note:
            word(f, note, 42, 76 + a + 40, y0 + 86 + d, "lm", k=k, face=LABEL, most=560)
    return over


def meter(org, rows, start=0.2):
    def over(f, t, dur):
        for i, (head, value, unit) in enumerate(rows):
            u = t - start - i * .35
            k = ease(u / .25)
            if k <= 0:
                continue
            y0 = 240 + i * 226
            stage(f, 1300, y0, 1860, y0 + 214, PAPER, ORANGE, k)
            word(f, head, 44, 1580, y0 + 58, k=k, face=LABEL)
            s = value if isinstance(value, str) else f"{value:.{0 if float(value).is_integer() else 1}f}"
            word(f, s, 132 * D.pop((u - .08) / .3), 1510, y0 + 148, k=k, most=330)
            word(f, unit, 48, 1760, y0 + 168, k=k, face=LABEL)
    return over


def subtitle(org, colors):
    """字幕: 丸みのある太い字。明るい画面では縁を付けない。"""
    def draw(f, row, alpha):
        s, who = row
        with EN.japanese():
            lines_(f, s, who, alpha)

    def lines_(f, s, who, alpha):
        lit = D.flat(f, PAPER)
        for i, line in enumerate(TV.split_line(s, lambda q: D.width(q, 46, LABEL), 990)[::-1]):
            if lit:
                word(f, line, 46, W / 2, H - 66 - i * 60, color=INK if who == "announcer" else (176, 66, 8), k=alpha, face=LABEL, most=1200)
            else:
                word(f, line, 46, W / 2, H - 66 - i * 60, color=colors.get(who, WHITE), k=alpha, edges=((6, INK),), face=LABEL, most=1000)
    return draw


# ---- 図だけの画面 ----
def ground(org):
    if "ground" not in _cache:
        g = np.empty((H, W, 3), np.uint8)
        g[:] = PAPER
        g[:20] = ORANGE
        g[-20:] = ORANGE
        _cache["ground"] = g
    return _cache["ground"]


def heading(f, s, k=1.0):
    mark(f, 44, 44, 88, k)
    word(f, s, 100, W / 2, 94, k=k, most=1240)


def title(org, lead, name, note):
    def draw(f, t, dur):
        k, u = ease(t / .36), t - .16
        mark(f, W / 2 - 560, 110, 400, k)
        word(f, name, 150 * D.pop(u / .36), W / 2, 700, k=min(1, max(0, u / .12)), most=1640)
        stage(f, 44, 830, W - 44, 900, ORANGE, None, k)
        word(f, "　".join(v for v in (lead if lead != "WVC" else "", note) if v), 50, W / 2, 868, k=ease((t - .4) / .3), face=LABEL, most=1500)
    return draw


def versus(org, fight, label, faces, look=""):
    """対戦: 赤と青の面いっぱいの顔に、名を重ねる。"""
    shot = {}

    def draw(f, t, dur):
        if not shot:
            shot.update(D.portraits(faces, look, 756))
        k = ease(t / .3)
        for s, x0 in (("red", 44), ("blue", 960)):
            box(f, x0, 140, x0 + 916, 896, CORNER[s], k)
            blend(f, np.dstack([shot[s], np.full((756, 756), 255, np.uint8)]), x0 + (16 if s == "red" else 144), 140, k)
            u, mid = t - .15, x0 + (374 if s == "red" else 542)
            rows = D.halves(EN.screen(fight.people[s]["name"]))
            for i, line in enumerate(rows):
                word(f, line, 104 * D.pop(u / .3), mid, (650 if len(rows) > 1 else 730) + i * 116, color=WHITE, k=min(1, max(0, u / .1)), edges=((9, INK), (5, CORNER[s])), most=700)
            word(f, D.about(fight.people[s]).replace("　身長", "　").replace("　体重", "　"), 36, mid, 862, color=WHITE, k=ease((t - .3) / .2), edges=((5, INK),), face=LABEL, most=700)
        u = t - .4
        word(f, "VS", 380 * D.pop(u / .2), W / 2, 420, color=ORANGE, k=min(1, max(0, u / .08)), edges=((8, WHITE), (8, INK)))
        heading(f, label, k)
    return draw


def entrance(org, fight, side):
    p = fight.people[side]

    def over(f, t, dur):
        k, u = ease((t - .15) / .3), t - .3
        stage(f, 300, 610, 1620, 890, PAPER, None, k)
        box(f, 300, 632, 1620, 700, CORNER[side], k)
        box(f, 300 + 1320 * .22, 610, 300 + 1320 * .78, 634, CORNER[side], k)
        word(f, "赤コーナー" if side == "red" else "青コーナー", 50, W / 2, 660, color=WHITE, k=k, face=LABEL)
        word(f, p["name"], 104 * D.pop(u / .3), W / 2, 770, k=min(1, max(0, u / .1)), most=1240)
        word(f, D.about(p), 40, W / 2, 856, k=ease((t - .5) / .2), face=LABEL, most=1240)
    return over


def verdict(org, fight, how, detail):
    """決着: 画面いっぱいの結果。下の舞台に勝者。"""
    def over(f, t, dur):
        size = 460 if EN.screen(how).isascii() else 330
        word(f, how, size * D.pop(t / .3), W / 2, 350, k=min(1, t / .08), edges=GIANT, most=1640)
        k, s, u = ease((t - .9) / .3), fight.winner, t - 1.0
        if k <= 0:
            return
        stage(f, 300, 610, 1620, 890, PAPER, CORNER.get(s, ORANGE), k)
        if s:
            box(f, 300, 632, 324, 890, CORNER[s], k)
            box(f, 1596, 632, 1620, 890, CORNER[s], k)
        word(f, f"勝者　{fight.people[s]['name']}" if s else "引き分け", 96 * D.pop(u / .3), W / 2, 722, k=min(1, max(0, u / .1)), most=1220)
        word(f, detail, 50, W / 2, 836, k=k, face=LABEL, most=1200)
    return over


def stats(org, fight, rows):
    def draw(f, t, dur):
        heading(f, "試合データ")
        for s, x0 in (("red", 60), ("blue", 1290)):
            stage(f, x0, 170, x0 + 570, 296, CORNER[s])
            word(f, fight.names[s] + ("　勝ち" if fight.winner == s else ""), 70, x0 + 285, 240, color=WHITE, edges=EDGE, most=530)
        gap = min(112, 590 / max(1, len(rows)))
        for i, (label, a, b, unit) in enumerate(rows):
            k, y = ease((t - .3 - i * .18) / .25), 304 + i * gap
            for v, x0 in ((a, 60), (b, 1290)):
                box(f, x0, y, x0 + 570, y + gap - 8, WHITE, k)
                n = f"{v:.0f}" if unit != "L" else f"{v:.1f}"
                best = v == max(a, b) and a != b
                if best:
                    box(f, x0, y + gap - 16, x0 + 570, y + gap - 8, ORANGE, k)
                w = D.width(n, 82, POP) + (D.width(unit, 42, LABEL) + 12 if unit else 0)
                word(f, n, 82, x0 + 285 - w / 2, y + gap / 2 - 6, "lm", INK if best else MUTED, k)
                word(f, unit, 42, x0 + 285 + w / 2, y + gap / 2 + 8, "rm", INK if best else MUTED, k, face=LABEL)
            word(f, label, 48, W / 2, y + gap / 2 - 4, k=k, face=LABEL, most=620)
    return draw


def bill(org, title, rows, upto=None):
    def draw(f, t, dur):
        heading(f, title)
        gap = min(118, 700 / len(rows))
        for i, (label, a, b, note, result) in enumerate(rows):
            k = ease((t - .25 - i * .16) / .25) * (1 if upto is None or i == upto else .4)
            y, h = 176 + i * gap, gap - 12
            box(f, 60, y, 1860, y + h, WHITE, k)
            box(f, 60, y, 330, y + h, ORANGE, k)
            word(f, label.replace(" ", ""), 46, 195, y + h / 2, color=WHITE, k=k, edges=((5, INK),), most=244)
            mid = 850 if result else 1090
            box(f, 330, y, 342, y + h, CORNER["red"], k)
            box(f, 1848, y, 1860, y + h, CORNER["blue"], k)
            top = y + h * (.38 if note else .5)
            word(f, a, 54, mid - 50, top, "rm", k=k, most=430)
            word(f, "×", 44, mid, top, color=ORANGE, k=k)
            word(f, b, 54, mid + 50, top, "lm", k=k, most=430)
            if note:
                word(f, note, 28, mid, y + h * .82, color=MUTED, k=k, face=LABEL, most=860)
            if result:
                word(f, result, 46, 1826, y + h / 2, "rm", (196, 74, 10), k, most=470)
    return draw


# ---- 解説の図（look.py の部品）----
def wound_labels(th, cam, rows, start):
    def over(f, t, dur):
        i, used = int(t * TV.FPS), {-1: 0, 1: 0}
        for n, (point, head, note, side) in enumerate(rows):
            k, y = ease((t - start - n * .5) / .3), 230 + used[side] * 176
            used[side] += 1
            if k <= 0:
                continue
            x0 = 60 if side < 0 else 1360
            D.leader(f, th, cam, i, point, x0 + (500 if side < 0 else 0), y + 80, -40 * side, k, INK, WHITE, ORANGE)
            stage(f, x0, y, x0 + 500, y + 154, PAPER, ORANGE, k)
            word(f, head, 52, x0 + 250, y + 62, k=k, most=470)
            word(f, note, 40, x0 + 250, y + 122, k=k, face=LABEL, most=470)
    return over


GRAPH = {"title": lambda f, s, x0, x1, y, k: (box(f, x0, y - 34, x1, y + 34, ORANGE, k), word(f, s, 44, (x0 + x1) / 2, y, color=WHITE, k=k, edges=((5, INK),), most=x1 - x0 - 30))}
