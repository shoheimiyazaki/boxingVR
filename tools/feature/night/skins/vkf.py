"""撲刀の画面: 公共放送の武道中継。生成りの紙・藍・朱、明朝の縦書き、細い罫。飛び出す字も、光る札も使わない。

- 生中継: 画面の上に小さな時計だけ。両端に、顔と、名を縦に書いた短冊。取った技は、丸に「メ」「コ」「ド」「ツ」。
- リプレイ: 絵を紙の額に入れ、左上に「リプレイ」の縦の札。生中継には額が無い。
- 場面の変わり目: 障子のように、左右から紙が閉じて、開く。
"""
import os

import numpy as np

import tv as TV
from edit import H, SANS, SERIF, W, Image, blend, box, ease, text

PAPER, INK, NAVY, RED, GREY, RULE = (246, 243, 234), (34, 36, 44), (26, 44, 88), (178, 48, 34), (112, 110, 106), (196, 190, 176)
WHITE = (255, 255, 255)
MARK = {"MEN": "メ", "KOTE": "コ", "DO": "ド", "TSUKI": "ツ"}
_cache = {}


# ---- 字と紙 ----
def ink(f, s, size, x, y, anchor="lm", color=INK, alpha=1.0, face=SERIF, weight=600, spacing=.04, shadow=0, most=None, vertical=False):
    """字を置き、幅（縦書きなら高さ）を返す。most を超えるなら小さくする。"""
    pad = 2 * (shadow + 6)
    p = text(s, size, color, face, weight, spacing=spacing, shadow=shadow, vertical=vertical)
    axis = 0 if vertical else 1
    while most and p.shape[axis] - pad > most and size > 18:
        size -= 2
        p = text(s, size, color, face, weight, spacing=spacing, shadow=shadow, vertical=vertical)
    if vertical:  # 板の余りを引いて、字の並びの端で合わせる
        h = len(s) * size * (1.08 + spacing) - size * spacing
        y += {"t": -shadow - 6 - size * .12, "m": size * .1, "b": p.shape[0] - h - shadow - 6 - size * .16}[anchor[1]]
        blend(f, p, x, y, alpha, anchor)
        return h
    blend(f, p, x + (-(shadow + 6) if anchor[0] == "l" else shadow + 6 if anchor[0] == "r" else 0), y + (nudge(face, size, weight) if anchor[1] == "m" else 0), alpha, anchor)
    return p.shape[1] - pad


def nudge(face, size, weight):
    """字の真ん中と、板の真ん中のずれ。"""
    if (face, size, weight) not in _cache:
        ys = np.nonzero(text("田", size, INK, face, weight)[..., 3].max(axis=1) > 60)[0]
        _cache[face, size, weight] = text("田", size, INK, face, weight).shape[0] / 2 - (ys[0] + ys[-1]) / 2
    return _cache[face, size, weight]


def sheet_of(f, x0, y0, x1, y1, alpha=1.0, color=PAPER):
    """紙の札: 塗りと、上下の細い藍の罫。"""
    box(f, x0, y0, x1, y1, color, alpha)
    for y in (y0, y1 - 3):
        box(f, x0, y, x1, y + 3, NAVY, alpha)


def crest(height, color):
    """連盟の印（丸に 2 本の木の刀）を、その色で。"""
    if ("crest", height, color) not in _cache:
        a = np.asarray(Image.open(f"{TV.REPO}/docs/concept/bokuto/logo.png").convert("RGBA").resize((height, height), Image.LANCZOS)).copy()
        dark = np.clip((235 - a[..., :3].mean(axis=2)) / 180, 0, 1) * (a[..., 3] / 255)
        a[..., :3], a[..., 3] = color, (dark * 255).astype(np.uint8)
        _cache["crest", height, color] = a
    return _cache["crest", height, color]


def side_color(side):
    return RED if side == "red" else WHITE


# ---- 場面の変わり目 ----
def wipe(org, q):
    """障子: 左右から紙が閉じ、真ん中に印が出て、また開く。"""
    def over(f, t, dur):
        u = q(t)
        if not -TV.WIPE < u < TV.WIPE:
            return
        shut = int(round(W / 2 * TV.ease_io(min(1, (TV.WIPE - abs(u)) / TV.WIPE * 2))))
        for x0, x1, edge in ((0, shut, shut - 10), (W - shut, W, W - shut)):
            box(f, x0, 0, x1, H, PAPER)
            box(f, edge, 0, edge + 10, H, NAVY)
        if abs(u) < .24:  # 閉じ切ってから
            k = min(1, (.24 - abs(u)) / .08)
            box(f, W / 2 - 12, 0, W / 2 + 12, H, PAPER, k)
            blend(f, crest(300, NAVY), W / 2, H / 2, k, "mm")
    return over


def frame(org, q=None):
    """リプレイの間の、紙の額と、左上の縦の札。"""
    def over(f, t, dur):
        n = 28
        for x0, y0, x1, y1 in ((0, 0, W, n), (0, H - n, W, H), (0, 0, n, H), (W - n, 0, W, H)):
            box(f, x0, y0, x1, y1, PAPER)
        for x0, y0, x1, y1 in ((n, n, W - n, n + 3), (n, H - n - 3, W - n, H - n), (n, n, n + 3, H - n), (W - n - 3, n, W - n, H - n)):
            box(f, x0, y0, x1, y1, NAVY)
        box(f, 64, n, 140, 300, NAVY)
        ink(f, "リプレイ", 48, 102, 164, "mm", WHITE, vertical=True, weight=700)
    return over


def slow(speed):
    def over(f, t, dur):
        ink(f, "スロー" if speed > .02 else "静止画", 36, 172, 66, "lm", WHITE, shadow=3, face=SANS, weight=600)
    return over


# ---- 生中継 ----
def live(org, on=True):
    def over(f, t, dur):
        x0, x1 = W - 188, W - 44
        box(f, x0, 44, x1, 94, NAVY, .88)  # 明るい障子の前でも読めるように
        for a in ((x0, 44, x1, 46), (x0, 92, x1, 94), (x0, 44, x0 + 2, 94), (x1 - 2, 44, x1, 94)):
            box(f, *a, WHITE)
        ink(f, "生中継", 34, (x0 + x1) / 2, 69, "mm", WHITE, face=SANS, weight=600)
    return over


def bug(org, label, digits, warn=None, right=False):
    """左上の小さな時計。リプレイの間は、右上の額に付く。"""
    def over(f, t, dur):
        a, b = label(t), digits(t)
        if right:
            sheet_of(f, W - 364, 28, W - 64, 92)
            ink(f, "試合時計　停止中" if a == "時計ストップ" else f"{a}　{b}".strip(), 30, W - 214, 60, "mm", NAVY, face=SANS, weight=600, spacing=0)
            return
        box(f, 44, 40, 398, 98, NAVY, .88)
        blend(f, crest(44, WHITE), 74, 69, 1, "mm")
        ink(f, a, 32, 112, 69, "lm", WHITE, face=SANS, weight=500)
        ink(f, b, 40, 382, 69, "rm", WHITE, face=SANS, weight=600, spacing=0)
    return over


FACE = 196


def corners(org, fight, path, now_of, look=""):
    """両端: 顔、名の短冊（赤方は朱、白方は白）、取った技の丸。"""
    feed = {}

    def over(f, t, dur):
        if "g" not in feed:
            feed["g"] = TV.small(path, 0, look, FACE) if os.path.exists(path) else iter(())
        g = next(feed["g"], None)
        feed["last"] = g if g is not None else feed.get("last")
        now = now_of(t)
        for i, s in enumerate(("red", "blue")):
            right = s == "blue"
            x0, y1 = (W - 44 - FACE if right else 44), H - 44
            box(f, x0 - 3, y1 - FACE - 3, x0 + FACE + 3, y1 + 3, PAPER)
            if feed["last"] is not None:
                f[y1 - FACE:y1, x0:x0 + FACE] = feed["last"][i * FACE:(i + 1) * FACE]
            sx = x0 - 15 - 72 if right else x0 + FACE + 15
            top = y1 + 3 - 300
            box(f, sx, top, sx + 72, y1 + 3, PAPER if right else RED)
            if right:
                box(f, sx, top, sx + 72, top + 10, NAVY)
            ink(f, "白方" if right else "赤方", 26, sx + 36, top + 32, "mm", NAVY if right else WHITE, face=SANS, weight=600, spacing=0)
            ink(f, fight.names[s], 42, sx + 36, top + 178, "mm", INK if right else WHITE, vertical=True, weight=700, spacing=.0, most=224)
            for j, code in enumerate([c for at, who, c, good in fight.points() if who == s and good and at <= now][:3]):
                blend(f, medal(MARK.get(code, "反"), s), sx - 44 if right else sx + 72 + 44, y1 - 32 - j * 72, 1, "mm")
    return over


def medal(letter, side):
    """取った技の丸（剣の道の掲示と同じ、片仮名 1 字）。"""
    key = ("medal", letter, side)
    if key not in _cache:
        n = 64
        a = Image.fromarray(TV.dot(n * 2 - 2, side_color(side))).resize((n, n), Image.LANCZOS)
        a = np.asarray(a).copy()
        ink4 = np.zeros((n, n, 3), np.uint8)
        ink4[:] = a[..., :3]
        ink(ink4, letter, 38, n / 2, n / 2, "mm", WHITE if side == "red" else INK, weight=800, spacing=0)
        a[..., :3] = ink4
        _cache[key] = a
    return _cache[key]


def hits(org, rows, now_of):
    """取った一本と反則だけを、紙の札で静かに出す。当たった所と速さは、リプレイで見せる。"""
    calls = [r for r in rows if r[3] is None]

    def over(f, t, dur):
        now, hold = now_of(t), 2.6
        for at, side, word, _ in [r for r in calls if 0 <= now - r[0] < hold][-1:]:
            u = now - at
            k = min(1, u / .25, (hold - u) / .35)
            w = 470
            x0, y0 = W / 2 - w / 2, 730
            sheet_of(f, x0, y0, x0 + w, y0 + 104, .96 * k)
            box(f, x0, y0, x0 + 18, y0 + 104, side_color(side) if side == "red" else NAVY, k)
            ink(f, "赤方" if side == "red" else "白方", 32, x0 + 48, y0 + 53, "lm", GREY, k, SANS, 600)
            ink(f, word, 58, x0 + w - 36, y0 + 52, "rm", INK, k, weight=700)
    return over


def count(org, fight, now_of, step=1.678):
    def over(f, t, dur):
        c = TV.counted(fight, now_of(t), step)
        if c:
            ink(f, "一二三四五六七八九十"[min(9, c[0] - 1)], 150, W / 2, 300, "mm", WHITE, 1 if c[1] < .8 else (1 - c[1]) / .2, shadow=5, weight=600)
    return over


def big(org, s, sub="", at=0.0, hold=2.0, y=430, back=True):
    def over(f, t, dur):
        u = t - at
        if 0 <= u < hold:
            k = min(1, u / .35, (hold - u) / .35)
            ink(f, s, 124, W / 2, y, "mm", WHITE, k, weight=600, spacing=.3, shadow=5)
            if sub:
                ink(f, sub, 44, W / 2, y + 120, "mm", WHITE, k, shadow=4)
    return over


def third(org, head, main, note="", start=.3, side="left", y=None):
    """下の札: 紙に藍の罫。見出しは小さく上、本文は明朝。"""
    def over(f, t, dur):
        k = ease((t - start) / .4)
        if k <= 0:
            return
        y0 = y if y is not None else 762
        size = 50
        a = text(main, size, INK, SERIF, 700, spacing=.04).shape[1]
        b = text(note, 32, INK, SANS, 500).shape[1] + 20 if note else 0
        w = min(1180, max(a + b + 70, 380))
        sheet_of(f, 84, y0, 84 + w, y0 + 128, .96 * k)
        ink(f, head, 32, 116, y0 + 31, "lm", NAVY, k, SANS, 700)
        used = ink(f, main, size, 116, y0 + 84, "lm", INK, k, weight=700, most=w - b - 60)
        if note:
            ink(f, note, 32, 116 + used + 30, y0 + 88, "lm", GREY, k, SANS, 500, 0, most=w - used - 90)
    return over


def meter(org, rows, start=0.2):
    """計った数: 右の紙に、罫で区切って並べる。"""
    def over(f, t, dur):
        k0 = ease((t - start) / .4)
        if k0 <= 0:
            return
        x0, x1, y0 = W - 484, W - 84, 220
        sheet_of(f, x0, y0, x1, y0 + 150 * len(rows) + 6, .96 * k0)
        for i, (head, value, unit) in enumerate(rows):
            k = ease((t - start - i * .5) / .4)
            y = y0 + 3 + i * 150
            if i:
                box(f, x0 + 24, y, x1 - 24, y + 2, RULE, k0)
            ink(f, head, 32, x0 + 30, y + 34, "lm", NAVY, k, SANS, 600)
            s = value if isinstance(value, str) else f"{value:.{0 if float(value).is_integer() else 1}f}"
            b = ink(f, unit, 36, x1 - 30, y + 106, "rm", GREY, k, SANS, 500, 0)
            ink(f, s, 78, x1 - 44 - b, y + 96, "rm", INK, k, weight=600, spacing=0)
    return over


def subtitle(org, colors):
    """字幕: 細めのゴシックに、暗い縁。紙の画面では、縁の無い墨の字。"""
    def draw(f, row, alpha):
        s, who = row
        paper = all(tuple(f[y, x]) == PAPER for x, y in ((420, H - 160), (W // 2, H - 160), (W - 420, H - 160), (420, H - 40), (W // 2, H - 40), (W - 420, H - 40)))
        for i, line in enumerate(TV.split_line(s, lambda q: text(q, 42, WHITE, SANS, 600, 4, (16, 18, 26)).shape[1], 960)[::-1]):
            p = text(line, 42, INK if who == "announcer" else NAVY, SANS, 600) if paper else text(line, 42, colors.get(who, WHITE), SANS, 600, 4, (16, 18, 26))
            blend(f, p, W / 2, H - 70 - i * 58, alpha, "mm")
    return draw


# ---- 図だけの画面 ----
def ground(org):
    """紙の地。左の端に藍の帯。"""
    if "ground" not in _cache:
        g = np.empty((H, W, 3), np.uint8)
        g[:] = PAPER
        g[:, :22] = NAVY
        g[:, 30:33] = NAVY
        _cache["ground"] = g
    return _cache["ground"]


def heading(f, s, k=1.0):
    blend(f, crest(74, NAVY), 122, 84, k, "mm")
    ink(f, s, 54, 186, 84, "lm", INK, k, weight=700, spacing=.1)
    box(f, 84, 142, W - 84, 145, NAVY, k)


def title(org, lead, name, note):
    """題: 右に縦書きの大会名、左に印。"""
    def draw(f, t, dur):
        k, q = ease(t / .6), ease((t - .5) / .6)
        blend(f, crest(460, NAVY), 640, 440, k, "mm")
        ink(f, name, 82, 1420, 90, "mt", INK, q, weight=700, vertical=True, spacing=.06, most=880)
        ink(f, lead, 42, 1240, 100, "mt", NAVY, q, weight=600, vertical=True, spacing=.1, most=700)
        ink(f, note, 38, 640, 790, "mm", GREY, q, SANS, 500, most=1000)
    return draw


def versus(org, fight, label, faces, look=""):
    """対戦: 紙の上に、額に入れた顔と、縦書きの名。"""
    shot = {}

    def draw(f, t, dur):
        if not shot:
            g = next(TV.decode_raw(faces, 1.0, look), None)
            for i, s in enumerate(("red", "blue")):
                im = Image.fromarray(g[i * 360:(i + 1) * 360]) if g is not None else Image.new("RGB", (360, 360))
                shot[s] = np.asarray(im.resize((560, 560), Image.LANCZOS))
        k = ease(t / .5)
        heading(f, label, k)
        for s, d in (("red", -1), ("blue", 1)):
            q = ease((t - .25) / .5)
            x0 = 96 if d < 0 else W - 96 - 560
            box(f, x0 - 4, 196, x0 + 564, 764, NAVY, q)
            blend(f, np.dstack([shot[s], np.full((560, 560), 255, np.uint8)]), x0, 200, q)
            sx = x0 + 560 + 30 if d < 0 else x0 - 30 - 96
            box(f, sx, 196, sx + 96, 764, RED if d < 0 else WHITE, q)
            if d > 0:
                for a in ((sx, 196, sx + 96, 206), (sx, 761, sx + 96, 764), (sx, 196, sx + 3, 764), (sx + 93, 196, sx + 96, 764)):
                    box(f, *a, NAVY, q)
            ink(f, "赤方" if d < 0 else "白方", 32, sx + 48, 236, "mm", WHITE if d < 0 else NAVY, q, SANS, 600, 0)
            ink(f, fight.names[s], 62, sx + 48, 506, "mm", WHITE if d < 0 else INK, q, weight=700, vertical=True, spacing=.06, most=460)
            p = fight.people[s]
            ink(f, p["name"], 44, x0 + (0 if d < 0 else 560), 818, "lm" if d < 0 else "rm", INK, q, weight=700, most=700)
            ink(f, f"{p['country']}　身長 {p['heightCm']}cm　体重 {p['weightKg']}kg", 32, x0 + (0 if d < 0 else 560), 878, "lm" if d < 0 else "rm", GREY, q, SANS, 500, 0)
        ink(f, "対", 84, W / 2, 480, "mm", NAVY, ease((t - .6) / .4), weight=600)
    return draw


def entrance(org, fight, side):
    """入場: 下の紙に、名と所。"""
    p = fight.people[side]

    def over(f, t, dur):
        k = ease((t - .3) / .5)
        x0, y0, w = 84, 716, 1100
        sheet_of(f, x0, y0, x0 + w, y0 + 164, .96 * k)
        box(f, x0, y0, x0 + 96, y0 + 164, RED if side == "red" else WHITE, k)
        box(f, x0 + 94, y0, x0 + 97, y0 + 164, NAVY, k)
        ink(f, "赤方" if side == "red" else "白方", 44, x0 + 47, y0 + 82, "mm", WHITE if side == "red" else NAVY, k, weight=700, vertical=True)
        ink(f, p["name"], 62, x0 + 130, y0 + 58, "lm", INK, k, weight=700, most=w - 170)
        ink(f, "　　".join(v for v in (p["country"], f"{p['age']}歳" if p["age"] else "", f"身長 {p['heightCm']}cm", f"体重 {p['weightKg']}kg", TV.record(p)) if v), 34, x0 + 130, y0 + 126, "lm", GREY, k, SANS, 500, 0, most=w - 170)
    return over


def weapon(org, fight, side, drawing, start=1.4):
    """使う木の刀。"""
    p, w = fight.people[side], fight.people[side]["weapon"]

    def over(f, t, dur):
        k = ease((t - start) / .5)
        if not w or k <= 0:
            return
        x0, y0 = (84 if side == "blue" else W - 84 - 660), 150
        sheet_of(f, x0, y0, x0 + 660, y0 + 236, .96 * k)
        ink(f, p["gear"], 44, x0 + 30, y0 + 42, "lm", INK, k, weight=700)
        d = drawing(p["gear"], 600, 80)
        if d:
            blend(f, d[0], x0 + 30, y0 + 84, k)
        ink(f, f"長さ {w['lengthM'] * 100:.0f}cm　重さ {w['massKg'] * 1000:.0f}g", 34, x0 + 630, y0 + 200, "rm", GREY, k, SANS, 500, 0)
    return over


def verdict(org, fight, how, detail):
    """決着: 白い明朝で一言。下の紙に、勝った人。"""
    def over(f, t, dur):
        k, q = ease(t / .5), ease((t - 1.0) / .5)
        ink(f, how, 150, W / 2, 330, "mm", WHITE, k, weight=600, spacing=.16, shadow=6, most=W - 300)
        s = fight.winner
        w = 1160
        x0, y0 = W / 2 - w / 2, 600
        sheet_of(f, x0, y0, x0 + w, y0 + 176, .96 * q)
        if s:
            box(f, x0, y0, x0 + 96, y0 + 176, RED if s == "red" else WHITE, q)
            box(f, x0 + 94, y0, x0 + 97, y0 + 176, NAVY, q)
            ink(f, "赤方" if s == "red" else "白方", 44, x0 + 47, y0 + 88, "mm", WHITE if s == "red" else NAVY, q, weight=700, vertical=True)
        ink(f, fight.people[s]["name"] if s else "引き分け", 66, x0 + 136, y0 + 64, "lm", INK, q, weight=700, most=w - 180)
        ink(f, detail, 38, x0 + 136, y0 + 134, "lm", NAVY, q, SANS, 600, most=w - 180)
    return over


def stats(org, fight, rows):
    """記録の表: 罫だけの表。"""
    def draw(f, t, dur):
        heading(f, "試合の記録")
        for s, x in (("red", 440), ("blue", W - 440)):
            box(f, x - 250, 176, x + 250, 256, RED if s == "red" else WHITE)
            if s == "blue":
                for a in ((x - 250, 176, x + 250, 179), (x - 250, 253, x + 250, 256), (x - 250, 176, x - 247, 256), (x + 247, 176, x + 250, 256)):
                    box(f, *a, NAVY)
            ink(f, fight.names[s] + ("　勝ち" if fight.winner == s else ""), 46, x, 216, "mm", WHITE if s == "red" else INK, weight=700, most=450)
        gap = min(108, 610 / max(1, len(rows)))
        for i, (label, a, b, unit) in enumerate(rows):
            k = ease((t - .4 - i * .15) / .4)
            y = 274 + (i + .5) * gap
            box(f, 190, y + gap / 2 - 2, W - 190, y + gap / 2, RULE)
            ink(f, label, 38, W / 2, y, "mm", NAVY, k, SANS, 600, most=560)
            for v, x in ((a, 440), (b, W - 440)):
                ink(f, (f"{v:.0f}" if unit != "L" else f"{v:.1f}") + unit, 58, x, y, "mm", INK if v == max(a, b) else GREY, k, weight=700, spacing=0)
    return draw


def bill(org, title, rows, upto=None):
    """対戦表: 右から左へ、1 試合ずつ縦に。"""
    def draw(f, t, dur):
        heading(f, title)
        n = len(rows)
        gap = (W - 168) / n
        for i, (label, a, b, note, result) in enumerate(rows):
            k = ease((t - .3 - i * .2) / .5) * (1 if upto is None or i == upto else .4)
            x1 = W - 84 - i * gap
            mid = x1 - gap / 2
            if i:
                box(f, x1 - 1, 176, x1 + 1, 900, RULE)
            ink(f, label.replace(" ", ""), 34, mid, 194, "mm", NAVY, k, SANS, 700, 0, most=gap - 24)
            for name, x, red in ((a, mid + 58, True), (b, mid - 58, False)):
                box(f, x - 40, 232, x + 40, 244, RED if red else WHITE, k)
                if not red:
                    for y in (232, 242):
                        box(f, x - 40, y, x + 40, y + 2, NAVY, k)
                ink(f, name, 46, x, 262, "mt", INK, k, weight=700, vertical=True, spacing=.02, most=520 if result else 600)
            if result:
                ink(f, result, 32, mid, 850, "mm", RED, k, SANS, 700, 0, most=gap - 24)
    return draw


# ---- 解説の図（look.py の部品）----
def wound_labels(th, cam, rows, start):
    """傷の場所: 細い線と、紙の札。"""
    import look as L

    def over(f, t, dur):
        i, used = int(t * TV.FPS), {-1: 0, 1: 0}
        for n, (point, head, note, side) in enumerate(rows):
            k = ease((t - start - n * .6) / .5)
            y = (330 if side < 0 else 200) + used[side] * 144
            used[side] += 1
            if k <= 0:
                continue
            x, py = cam.see(i, [point(float(cam.t[min(i, len(cam.t) - 1)])) if callable(point) else point])[0]
            w = 440
            x0 = 84 if side < 0 else W - 84 - w
            edge = x0 + w if side < 0 else x0
            if x == x:
                bend = edge + (40 if side < 0 else -40)
                path = [(edge, y + 56), (bend, y + 56), (bend + (x - bend) * k, y + 56 + (py - y - 56) * k)]
                L.lines(f, path, NAVY, 7, .9)
                L.lines(f, path, WHITE, 3, 1)
                blend(f, L.ring(13, WHITE, 4), x, py, k, "mm")
            sheet_of(f, x0, y, x0 + w, y + 118, .96 * k)
            ink(f, head, 36, x0 + 22, y + 36, "lm", INK, k, weight=700, most=w - 44)
            ink(f, note, 32, x0 + 22, y + 86, "lm", RED if "出血" in note else GREY, k, SANS, 600, 0, most=w - 44)
    return over


def gauges(th, g, start=.2):
    """一本の 3 つの条件: 計った数と、届いたかどうかの丸。"""
    rows = [("打ちの速さ", f"{round(g['speed'] * 3.6)}", "km/h", f"{round(g['need'] * 3.6)} km/h 以上", g["speed"] >= g["need"]),
            ("切っ先から", f"{max(0, g['tip']) * 100:.0f}", "cm", "45 cm まで", g["tip"] <= .45)]
    if g["edge"] is not None:
        rows.append(("刃筋のずれ", f"{g['edge']:.0f}", "度", "45 度まで", g["edge"] <= 45))

    def over(f, t, dur):
        k0 = ease((t - start) / .4)
        if k0 <= 0:
            return
        x0, x1, y0, tall = W - 544, W - 64, 130, 168
        sheet_of(f, x0, y0, x1, y0 + tall * len(rows) + 6, .96 * k0)
        for i, (head, value, unit, need, good) in enumerate(rows):
            k, q = ease((t - start - i * .5) / .4), ease((t - start - i * .5 - .5) / .3)
            y = y0 + 3 + i * tall
            if i:
                box(f, x0 + 24, y, x1 - 24, y + 2, RULE, k0)
            ink(f, head, 34, x0 + 28, y + 36, "lm", NAVY, k, SANS, 600)
            ink(f, need, 30, x1 - 28, y + 36, "rm", GREY, k, SANS, 500, 0)
            a = ink(f, value, 80, x0 + 28, y + 108, "lm", INK, k, weight=600, spacing=0)
            ink(f, unit, 36, x0 + 42 + a, y + 122, "lm", GREY, k, SANS, 500, 0)
            ink(f, "○" if good else "×", 74, x1 - 72, y + 104, "mm", RED if good else GREY, q, weight=700, spacing=0)
    return over


GRAPH = {"title": lambda f, s, x0, x1, y, k: (box(f, x0, y - 30, x1, y + 30, PAPER, k), box(f, x0 + 24, y + 26, x1 - 24, y + 28, NAVY, k), ink(f, s, 36, x0 + 30, y, "lm", INK, k, weight=700))}
