"""IVF の画面: ボクシングの世界戦。墨と銅と象牙、横に縮めた極太の長体、電光の得点板のような大きな数字。設計は Codex Astra。

- 生中継: 左上に印と得点板（2R・0:37）を縦に積む。両端は、銅の名札・顔・当てた数・「この回のダウン」の 3 枠（3 回で終わる決まり）。
- リプレイ: 上下に銅のレール、右上に「REPLAY」。
- 場面の変わり目: 墨の幕が、銅の柱を先頭に左から右へ横切る。
"""
import numpy as np

import tv as TV
from edit import H, W, blend, box, ease
from skins import _draw as D

DEEP, PANEL, PAPER, COPPER, LIGHT = (18, 19, 21), (29, 30, 31), (224, 216, 201), (183, 130, 89), (211, 166, 126)
MUTED, RULE, TRACK, CORNER = (164, 162, 154), (98, 96, 89), (66, 66, 64), {"red": (206, 20, 32), "blue": (18, 78, 196)}
TALL, NOTE, DIGIT = ("NotoSansJP-VF.ttf", 0, (900,)), ("NotoSansJP-VF.ttf", 0, (600,)), ("bahnschrift.ttf", 0, (700, 75))
_cache = {}


def word(f, s, size, x, y, anchor="mm", color=PAPER, k=1.0, most=None, edges=()):
    """長体の極太。"""
    return D.put(f, s, size, TALL, x, y, anchor, color, k, edges, .66, -.03, most, .86)


def note_(f, s, size, x, y, anchor="mm", color=PAPER, k=1.0, most=None):
    return D.put(f, s, size, NOTE, x, y, anchor, color, k, most=most)


def digits_(f, s, tall, x, y, anchor="mm", color=PAPER, k=1.0, most=None, edges=()):
    """数字。tall は字の見える高さ。"""
    return D.put(f, s, tall / .7, DIGIT, x, y, anchor, color, k, edges, most=most)


def value(f, n, unit, tall, x, y, color=PAPER, k=1.0):
    """数字と単位を、x を真ん中に。"""
    a = D.width(n, int(tall / .7), DIGIT)
    b = D.width(unit, int(tall * .6), NOTE) + 12 if unit else 0
    digits_(f, n, tall, x - (a + b) / 2, y, "lm", color, k)
    if unit:
        note_(f, unit, tall * .6, x + (a + b) / 2, y + tall * .2, "rm", color, k)


def mark(f, x, y, h, k=1.0):
    box(f, x, y, x + h * 1.8, y + h, COPPER, k)
    word(f, "IVF", h * 1.12, x + h * .9, y + h / 2, color=DEEP, k=k)


# ---- 場面の変わり目 ----
def wipe(org, q):
    def over(f, t, dur):
        u = q(t)
        if not -TV.WIPE < u < TV.WIPE:
            return
        lead = 150
        if u < 0:
            x = (W + lead) * TV.ease_io((u + TV.WIPE) / TV.WIPE * 1.15)
            box(f, 0, 0, x - lead, H, DEEP)
            box(f, max(0, x - lead), 0, x, H, COPPER)
        else:
            x = (W + lead) * TV.ease_io((u - .06) / (TV.WIPE - .06)) - lead
            box(f, max(0, x + lead), 0, W, H, DEEP)
            box(f, max(0, x), 0, max(0, x + lead), H, COPPER)
        if abs(u) < .16:
            mark(f, W / 2 - 297, H / 2 - 165, 330, min(1, (.16 - abs(u)) / .08))
    return over


def frame(org, q=None):
    def over(f, t, dur):
        box(f, 0, 0, W, 26, COPPER)
        box(f, 0, H - 26, W, H, COPPER)
        box(f, 1536, 26, W, 128, COPPER)
        word(f, "REPLAY", 84, 1728, 76, color=DEEP)
    return over


def slow(speed):
    def over(f, t, dur):
        box(f, 1276, 26, 1536, 128, DEEP)
        word(f, "スロー" if speed > .02 else "静止画", 60, 1406, 76)
    return over


# ---- 生中継 ----
def live(org, on=True):
    def over(f, t, dur):
        box(f, 1676, 44, 1876, 116, COPPER)
        word(f, "LIVE", 66, 1776, 80, color=DEEP)
    return over


def bug(org, label, digits, warn=None, right=False):
    """得点板: 印の下に、ラウンドの数字と残り時間。最後の 10 秒は、時間の地が銅になる。"""
    def over(f, t, dur):
        a, b = label(t), digits(t)
        x, y = 44, 44
        mark(f, x, y, 84)
        y += 94
        if not b:
            box(f, x, y, x + 400, y + 96, COPPER)
            word(f, a, 74, x + 200, y + 48, color=DEEP, most=370)
            return
        n, hot = D.parts(a), warn and warn(t)
        rest = not n
        box(f, x, y, x + 424, y + 136, COPPER)
        if n:
            digits_(f, n[0], 92, x + 20, y + 68, "lm", DEEP)
            word(f, "R", 84, x + 146, y + 78, "rm", DEEP)
        else:
            word(f, "休憩", 84, x + 80, y + 68, color=DEEP, most=140)
        box(f, x + 164, y + 9, x + 415, y + 127, PAPER if rest else LIGHT if hot else DEEP)
        digits_(f, b, 92, x + 290, y + 68, color=DEEP if rest or hot else PAPER)
    return over


FACE = 256


def corners(org, fight, path, now_of, look=""):
    """両端: 名札・顔・当てた数・この回のダウン。"""
    step = D.feed(path, look, FACE)

    def over(f, t, dur):
        g, now = step(), now_of(t)
        since = max((a for a, _ in fight.rounds if a <= now), default=0)
        for i, s in enumerate(("red", "blue")):
            w = 340
            x0, c = (W - 44 - w if s == "blue" else 44), CORNER[s]
            y = H - 44 - 56 - 84 - FACE - 88
            box(f, x0, y, x0 + w, y + 88, COPPER)
            word(f, fight.names[s], 72, x0 + w / 2, y + 44, color=DEEP, most=w - 24)
            y += 88
            box(f, x0, y, x0 + w, H - 44, DEEP)
            box(f, x0, y, x0 + w, y + FACE, c)
            fx = x0 + (w - FACE) // 2
            if g is not None:
                f[y:y + FACE, fx:fx + FACE] = g[i * FACE:(i + 1) * FACE]
            y += FACE
            landed = sum(1 for x in fight.blows if x["by"] == s and x["t"] <= now)
            word(f, "当てた数", 44, x0 + 12, y + 44, "lm", most=190)
            digits_(f, str(landed), 56, x0 + w - 16, y + 44, "rm", LIGHT)
            y += 84
            word(f, "この回のダウン", 36, x0 + 12, y + 26, "lm", most=180)
            fell = sum(1 for d in fight.b.downs if d["who"] == s and since <= d["t"] <= now)
            for j in range(3):
                x = x0 + w - 12 - 38 - (2 - j) * 46
                box(f, x, y + 7, x + 38, y + 45, MUTED)
                box(f, x + 3, y + 10, x + 35, y + 42, c if j < fell else DEEP)
    return over


def hits(org, rows, now_of):
    """強い当たり: 名札の横に、部位の銅の札と、速さの大きな数字。"""
    def over(f, t, dur):
        now, hold = now_of(t), 1.5
        for side in ("red", "blue"):
            for at, _, part, speed in [r for r in rows if r[1] == side and 0 <= now - r[0] < hold][-1:]:
                u = now - at
                k = min(1, u / .1, (hold - u) / .2)
                x0, y0 = (W - 44 - 340 - 12 - 340 if side == "blue" else 44 + 340 + 12), 708 + 12 * (1 - ease(u / .15))
                box(f, x0, y0, x0 + 340, y0 + 64, COPPER, k)
                word(f, part, 56, x0 + 16, y0 + 32, "lm", DEEP, k, most=308)
                if speed:
                    box(f, x0, y0 + 64, x0 + 340, y0 + 176, DEEP, .94 * k)
                    word(f, "時速", 42, x0 + 16, y0 + 120, "lm", k=k)
                    digits_(f, str(speed), 80, x0 + 170, y0 + 120, k=k)
                    word(f, "キロ", 42, x0 + 324, y0 + 120, "rm", k=k)
    return over


def count(org, fight, now_of, step=1.678):
    """カウント: 右上の「LIVE」の下。倒れた選手は画面の真ん中に写るので、そこへは何も置かない。"""
    def over(f, t, dur):
        c = TV.counted(fight, now_of(t), step)
        if c:
            who = next((d["who"] for d in reversed(fight.b.downs) if d["t"] <= now_of(t)), "red")
            box(f, 1676, 128, 1876, 186, COPPER)
            word(f, "ダウン", 50, 1776, 157, color=DEEP)
            box(f, 1676, 186, 1876, 376, DEEP, .94)
            digits_(f, str(c[0]), 130, 1776, 278 + 6 * (1 - ease(c[1] * step / .12)), k=min(1, c[1] * step / .08), most=180)
            box(f, 1676, 364, 1876, 376, CORNER[who])
    return over


def eyes(name, side, role):
    """目線の札: 誰の目で見ているか。左下に大きく。"""
    def over(f, t, dur):
        k = ease((t - .1) / .2)
        box(f, 44, 800, 60, 944, CORNER[side], k)
        box(f, 60, 800, 420, 858, DEEP, .94 * k)
        word(f, role, 48, 80, 829, "lm", k=k, most=320)
        w = D.width(name + "の目線", 92, TALL, squeeze=.66, track=-.03) + 60
        box(f, 60, 858, 60 + w, 944, COPPER, k)
        word(f, name + "の目線", 92, 88, 901, "lm", DEEP, k)
    return over


def beside(old, new):
    """傷の前後: 真ん中の銅の柱と、左右の下の札。"""
    def draw(f):
        box(f, W / 2 - 6, 0, W / 2 + 6, H, COPPER)
        for s, x in ((old, W / 4), (new, W * 3 / 4)):
            box(f, x - 250, 846, x + 250, 926, COPPER)
            word(f, s, 68, x, 886, color=DEEP, most=460)
    return draw


def big(org, s, sub="", at=0.0, hold=2.0, y=430, back=True):
    """ラウンドの告知: 銅の見出しと、巨大な数字。"""
    def over(f, t, dur):
        u = t - at
        if not 0 <= u < hold:
            return
        k, n, d = min(1, u / .2, (hold - u) / .2), D.parts(s), 16 * (1 - ease(u / .3))
        box(f, 560, 250 + d, 1360, 340 + d, COPPER, k)
        box(f, 560, 340 + d, 1360, 640 + d, DEEP, .94 * k)
        word(f, ("ラウンド" + n[1] if n and n[1] else "ラウンド") if n else "ラウンド", 72, W / 2, 295 + d, color=DEEP, k=k)
        if n:
            digits_(f, n[0], 220, 900, 490 + d, k=k)
            word(f, "R", 210, 1050, 506 + d, k=k)
        else:
            word(f, s.replace("ラウンド", ""), 260, W / 2, 490 + d, k=k, most=760)
        if sub:
            word(f, sub, 60, W / 2, 690, k=k, most=1300, edges=((5, DEEP),))
    return over


def third(org, head, main, note="", start=.3, side="left", y=None):
    """下の帯: 左端から、銅の見出し・象牙の本文。"""
    def over(f, t, dur):
        k = ease((t - start) / .25)
        if k <= 0:
            return
        y0 = y if y is not None else 756
        hw = max(220, D.width(head, 68, TALL, (), .66, -.03) + 52)
        a = min(960, D.width(main, 84, TALL, (), .66, -.03))
        b = min(560, D.width(note, 42, NOTE)) if note else 0
        w = hw + a + b + (100 if note else 60)
        g = f[:, :max(1, int(w * k))]  # 左から開く
        box(g, 0, y0, hw, y0 + 122, COPPER)
        word(g, head, 68, hw / 2, y0 + 61, color=DEEP) if k > .99 else None
        box(g, hw, y0, w, y0 + 122, PAPER)
        if k > .99:
            word(g, main, 84, hw + 30, y0 + 61, "lm", DEEP, most=960)
            if note:
                note_(g, note, 42, hw + 66 + a, y0 + 72, "lm", DEEP, most=560)
    return over


def meter(org, rows, start=0.2):
    def over(f, t, dur):
        for i, (head, n, unit) in enumerate(rows):
            k = ease((t - start - i * .35) / .3)
            if k <= 0:
                continue
            x0, y0 = W - 44 - 480 + 20 * (1 - k), 230 + i * 236
            box(f, x0, y0, W - 44, y0 + 70, COPPER, k)
            word(f, head, 60, x0 + 24, y0 + 35, "lm", DEEP, k)
            box(f, x0, y0 + 70, W - 44, y0 + 224, DEEP, .95 * k)
            s = n if isinstance(n, str) else f"{n:.{0 if float(n).is_integer() else 1}f}"
            digits_(f, s, 112, x0 + 180, y0 + 147, k=k, most=300)
            note_(f, unit, 48, W - 44 - 24, y0 + 176, "rm", k=k)
    return over


def subtitle(org, colors):
    """字幕: 少し縮めた太い角ゴシック。"""
    def draw(f, row, alpha):
        s, who = row
        for i, line in enumerate(TV.split_line(s, lambda q: D.width(q, 50, TALL, (), .82), 980)[::-1]):
            D.put(f, line, 50, TALL, W / 2, H - 66 - i * 62, "mm", colors.get(who, PAPER), alpha, ((5, DEEP),), .82, most=1000)
    return draw


# ---- 図だけの画面 ----
def ground(org):
    if "ground" not in _cache:
        g = np.empty((H, W, 3), np.uint8)
        g[:] = DEEP
        _cache["ground"] = g
    return _cache["ground"]


def heading(f, s, k=1.0):
    box(f, 44, 44, W - 44, 160, COPPER, k)
    word(f, s, 104, 76, 102, "lm", DEEP, k, most=1300)
    word(f, "IVF", 104, W - 76, 102, "rm", DEEP, k)


def title(org, lead, name, note):
    def draw(f, t, dur):
        k = ease(t / .4)
        word(f, "IVF", 470, W / 2, 330, color=COPPER, k=k)
        w = 1700 * k
        box(f, W / 2 - w / 2, 620, W / 2 + w / 2, 830, COPPER)
        word(f, name, 180, W / 2, 725, color=DEEP, k=ease((t - .3) / .2), most=1640)
        word(f, "　".join(v for v in (lead if lead != "IVF" else "", note) if v), 60, W / 2, 905, k=ease((t - .4) / .3), most=1600)
    return draw


def versus(org, fight, label, faces, look=""):
    """対戦: 告知の貼り紙。大きな顔、その下に銅の名札、真ん中に縦の柱。"""
    shot = {}

    def draw(f, t, dur):
        if not shot:
            shot.update(D.portraits(faces, look, 600))
        k = ease(t / .3)
        for s, x0 in (("red", 44), ("blue", 1132)):
            d = 30 * (1 - k) * (-1 if s == "red" else 1)
            box(f, x0 + d, 44, x0 + 744 + d, 644, CORNER[s], k)
            blend(f, np.dstack([shot[s], np.full((600, 600), 255, np.uint8)]), x0 + 72 + d, 44, k)
            rows = D.halves(fight.people[s]["name"])
            box(f, x0 + d, 644, x0 + 744 + d, 826, COPPER, k)
            box(f, x0 + d, 826, x0 + 744 + d, 880, PANEL, k)
            if len(rows) > 1:
                word(f, rows[0], 58, x0 + 372 + d, 676, color=DEEP, k=k, most=700)
            word(f, rows[-1], 132 if len(rows) > 1 else 170, x0 + 372 + d, 764 if len(rows) > 1 else 736, color=DEEP, k=k, most=704)
            note_(f, D.about(fight.people[s]), 34, x0 + 372 + d, 853, k=ease((t - .3) / .2), most=710)
        q = ease((t - .25) / .25)
        box(f, 812, 44, 1108, 880, COPPER, q)
        for i, line in enumerate((label[:3], label[3:]) if label.startswith("メイン") else (label,)):
            word(f, line, 92, W / 2, 130 + i * 100, color=DEEP, k=q, most=270)
        word(f, "VS", 330, W / 2, 500, color=DEEP, k=q, most=280)
        word(f, "IVF", 120, W / 2, 790, color=DEEP, k=q)
    return draw


def entrance(org, fight, side):
    p = fight.people[side]

    def over(f, t, dur):
        k = ease((t - .15) / .3)
        x0, x1 = 300 - 20 * (1 - k), 1620
        box(f, x0, 590, x1, 662, DEEP, .95 * k)
        box(f, x0, 662, x1, 816, COPPER, k)
        box(f, x0, 816, x1, 886, DEEP, .95 * k)
        box(f, x0, 590, x0 + 20, 886, CORNER[side], k)
        word(f, "赤コーナー" if side == "red" else "青コーナー", 58, x0 + 50, 626, "lm", k=k)
        word(f, p["name"], 146, x0 + 50, 739, "lm", DEEP, k, most=1240)
        note_(f, D.about(p), 40, x0 + 50, 850, "lm", k=ease((t - .4) / .2), most=1240)
    return over


def verdict(org, fight, how, detail):
    """決着: 墨の札に巨大な結果、勝者の名は銅の面。"""
    def over(f, t, dur):
        k, q, s = ease(t / .25), ease((t - .9) / .25), fight.winner
        box(f, 420, 170, 1500, 560, DEEP, .94 * k)
        word(f, how, 380 if how.isascii() else 290, W / 2, 365, k=k, color=LIGHT, most=1020)
        if q <= 0:
            return
        x1 = 420 + 1080 * q
        box(f, 420, 560, x1, 770, COPPER)
        if s:
            box(f, 420, 560, min(x1, 440), 770, CORNER[s])
        word(f, "勝者" if s else "", 56, 470, 604, "lm", DEEP, q)
        word(f, fight.people[s]["name"] if s else "引き分け", 136, 470, 696, "lm", DEEP, q, most=1000)
        box(f, 420, 770, x1, 850, DEEP, .94)
        word(f, detail, 60, 470, 810, "lm", k=q, most=1000)
    return over


def stats(org, fight, rows):
    def draw(f, t, dur):
        heading(f, "試合データ")
        for s, x0 in (("red", 44), ("blue", 1256)):
            won = fight.winner == s
            box(f, x0, 178, x0 + 620, 290, COPPER if won else PANEL)
            box(f, x0 if s == "red" else x0 + 600, 178, x0 + 20 if s == "red" else x0 + 620, 290, CORNER[s])
            word(f, fight.names[s] + ("　勝者" if won else ""), 88, x0 + 310, 234, color=DEEP if won else PAPER, most=540)
        gap = min(114, 590 / max(1, len(rows)))
        for i, (label, a, b, unit) in enumerate(rows):
            k, y = ease((t - .3 - i * .18) / .25), 304 + i * gap
            box(f, 44, y, W - 44, y + gap - 6, PANEL if i % 2 == 0 else DEEP, k)
            for v, x in ((a, 354), (b, 1566)):
                best = v == max(a, b) and a != b
                value(f, f"{v:.0f}" if unit != "L" else f"{v:.1f}", unit, 68, x, y + gap / 2 - 3, LIGHT if best else MUTED, k)
            word(f, label, 58, W / 2, y + gap / 2 - 3, k=k, most=560)
    return draw


def bill(org, title, rows, upto=None):
    def draw(f, t, dur):
        heading(f, title)
        gap = min(122, 710 / len(rows))
        for i, (label, a, b, note, result) in enumerate(rows):
            k = ease((t - .25 - i * .16) / .25) * (1 if upto is None or i == upto else .4)
            y, h = 180 + i * gap, gap - 10
            box(f, 44, y, W - 44, y + h, PANEL, k)
            box(f, 44, y, 300, y + h, COPPER, k)
            word(f, label.replace(" ", ""), 60, 172, y + h / 2, color=DEEP, k=k, most=236)
            box(f, 300, y, 314, y + h, CORNER["red"], k)
            box(f, W - 58, y, W - 44, y + h, CORNER["blue"], k)
            mid, top = 850 if result else 1080, y + h * (.38 if note else .5)
            word(f, a, 74, mid - 44, top, "rm", k=k, most=460)
            word(f, "対", 44, mid, top, color=COPPER, k=k)
            word(f, b, 74, mid + 44, top, "lm", k=k, most=460)
            if note:
                note_(f, note, 28, mid, y + h * .82, color=MUTED, k=k, most=900)
            if result:
                word(f, result, 60, W - 90, y + h / 2, "rm", LIGHT, k, most=460)
    return draw


# ---- 解説の図（look.py の部品）----
def wound_labels(th, cam, rows, start):
    def over(f, t, dur):
        i, used = int(t * TV.FPS), {-1: 0, 1: 0}
        for n, (point, head, note, side) in enumerate(rows):
            k, y = ease((t - start - n * .5) / .3), (264 if side < 0 else 220) + used[side] * 172
            used[side] += 1
            if k <= 0:
                continue
            x0 = 44 if side < 0 else W - 44 - 500
            D.leader(f, th, cam, i, point, x0 + (500 if side < 0 else 0), y + 38, -40 * side, k, DEEP, PAPER, LIGHT)
            box(f, x0, y, x0 + 500, y + 76, COPPER, k)
            word(f, head, 62, x0 + 20, y + 38, "lm", DEEP, k, most=460)
            box(f, x0, y + 76, x0 + 500, y + 146, DEEP, .95 * k)
            word(f, note, 52, x0 + 20, y + 111, "lm", k=k, most=460)
    return over


GRAPH = {"title": lambda f, s, x0, x1, y, k: (box(f, x0, y - 34, x1, y + 34, COPPER, k), word(f, s, 58, x0 + 24, y, "lm", DEEP, k, most=x1 - x0 - 48))}
