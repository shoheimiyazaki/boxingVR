"""中継の画面: 団体ごとの色と字体、得点板、当たりの札、解析室の重ね描き（通り道・計器・線の図・つながりの帯）、選手と武器の計測、結果。

どの関数も (絵, 区間の中の秒, 区間の長さ) に描く。値は fight.py の記録からだけ取り、ここでは作らない。
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from edit import FPS, H, SANS, SERIF, W, Image, ImageDraw, blend, box, dim, ease, text  # noqa: E402, F401

NUM = "C:/Windows/Fonts/bahnschrift.ttf"
REPO = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + "/../../..")
RED, BLUE = (228, 62, 48), (62, 132, 240)
SIDE = {"red": RED, "blue": BLUE}
WHITE = (250, 250, 248)
THEMES = {
    "vfc": {"panel": (11, 11, 13), "ink": (246, 240, 226), "soft": (166, 162, 154), "accent": (232, 44, 34), "second": (240, 214, 150), "head": SANS, "weight": 900, "lab": "損傷解析", "lab_en": "TRAUMA LAB", "org": "VFC", "alpha": .84, "calls": 342,
            "look": "eq=contrast=1.08:gamma=1.04:saturation=1.02", "say": {"announcer": (255, 253, 247), "commentator": (255, 214, 140)}},
    "wvc": {"panel": (13, 21, 52), "ink": (250, 248, 240), "soft": (178, 188, 216), "accent": (232, 188, 88), "second": (150, 190, 255), "head": SERIF, "weight": 900, "lab": "一撃の科学", "lab_en": "IMPACT SCIENCE", "org": "WVC", "alpha": .86, "calls": 216,
            "look": "eq=contrast=1.05:gamma=1.05:saturation=1.08", "say": {"announcer": (255, 253, 247), "commentator": (255, 224, 150)}},
    "ivf": {"panel": (7, 24, 32), "ink": (240, 250, 250), "soft": (150, 186, 190), "accent": (64, 226, 156), "second": (120, 214, 255), "head": SANS, "weight": 800, "lab": "データルーム", "lab_en": "FIGHT DATA ROOM", "org": "IVF", "alpha": .86, "calls": 190,
            "look": "eq=contrast=1.05:gamma=1.05:saturation=1.05", "say": {"announcer": (240, 252, 255), "commentator": (170, 255, 214)}},
    "vkf": {"panel": (248, 245, 236), "ink": (30, 27, 24), "soft": (112, 104, 94), "accent": (200, 44, 30), "second": (30, 52, 110), "head": SERIF, "weight": 900, "lab": "一本の検証", "lab_en": "", "org": "VKF", "alpha": .93, "calls": 540,
            "look": "eq=contrast=1.04:gamma=.98:saturation=.92", "say": {"announcer": (28, 25, 22), "commentator": (24, 46, 108)}},
}


def clock(x):
    x = max(0, x)
    return f"{int(x // 60)}:{int(x % 60):02d}"


def light(th):
    return sum(th["panel"]) > 400


def plate(f, th, x0, y0, x1, y1, alpha=1.0):
    box(f, x0, y0, x1, y1, th["panel"], th["alpha"] * alpha)


_middles = {}


def middle(face, size):
    """字の真ん中が、板の真ん中からどれだけ上にあるか（字体ごとに違うので、数字の 0 で測る）。"""
    if (face, size) not in _middles:
        a = text("0" if face == NUM else "回", size, WHITE, face, 700)[..., 3]
        ys = np.nonzero(a.max(axis=1) > 40)[0]
        _middles[face, size] = a.shape[0] / 2 - (ys[0] + ys[-1]) / 2
    return _middles[face, size]


def word(f, th, s, size, x, y, anchor="lm", color=None, alpha=1.0, weight=None, face=None, shadow=0, spacing=0.0):
    p = text(s, size, color or th["ink"], face or SANS, weight or 700, shadow=shadow, spacing=spacing)
    blend(f, p, x, y + (middle(face or SANS, size) if anchor[1] == "m" else 0), alpha, anchor)
    return p.shape[1] - 12 - 2 * shadow


def figure(f, th, s, size, x, y, anchor="lm", color=None, alpha=1.0, weight=700, shadow=0):
    return word(f, th, s, size, x, y, anchor, color, alpha, weight, NUM, shadow)


def lines(f, points, color, width, alpha=1.0, glow=0):
    """折れ線をなめらかに描く（2 倍の大きさで描いて縮める）。"""
    pts = [(float(x), float(y)) for x, y in points if -W < x < 2 * W and -H < y < 2 * H]
    if len(pts) < 2 or alpha <= 0:
        return
    m = width + glow + 4
    x0, y0 = max(0, int(min(p[0] for p in pts) - m)), max(0, int(min(p[1] for p in pts) - m))
    x1, y1 = min(W, int(max(p[0] for p in pts) + m)), min(H, int(max(p[1] for p in pts) + m))
    if x1 - x0 < 2 or y1 - y0 < 2:
        return
    im = Image.new("L", ((x1 - x0) * 2, (y1 - y0) * 2), 0)
    d = ImageDraw.Draw(im)
    q = [((x - x0) * 2, (y - y0) * 2) for x, y in pts]
    if glow:
        d.line(q, fill=70, width=int((width + glow * 2) * 2), joint="curve")
    d.line(q, fill=255, width=max(1, int(width * 2)), joint="curve")
    a = (np.asarray(im.resize((x1 - x0, y1 - y0), Image.BOX), np.float32) * alpha / 255)[..., None]
    r = f[y0:y1, x0:x1]
    r[:] = (r * (1 - a) + np.array(color, np.float32) * a).astype(np.uint8)


_rings = {}


def ring(r, color, width=5):
    key = (r, color, width)
    if key not in _rings:
        s = 3
        im = Image.new("RGBA", ((2 * r + 8) * s,) * 2, color + (0,))
        ImageDraw.Draw(im).ellipse((4 * s, 4 * s, (2 * r + 4) * s, (2 * r + 4) * s), outline=color + (255,), width=width * s)
        _rings[key] = np.asarray(im.resize((2 * r + 8,) * 2, Image.LANCZOS))
    return _rings[key]


def sub(f, th, row, alpha):
    """字幕: 話し手の色。団体ごとに、字の下の板を変える。"""
    s, who = row
    size = 46 if len(s) <= 34 else 40
    color = th["say"].get(who, th["ink"])
    if light(th):
        p = text(s, size, color, SANS, 700)
        w = p.shape[1] / 2 + 14
        box(f, W / 2 - w, H - 124, W / 2 + w, H - 52, th["panel"], .94 * alpha)
        blend(f, p, W / 2, H - 87, alpha, "mm")
    else:
        blend(f, text(s, size, color, SANS, 700, stroke=5, stroke_color=(10, 10, 12), shadow=4), W / 2, H - 62, alpha, "mb")


# ---- 生の区間 ----
def bar(f, x, y, w, h, v, color, back, alpha=1.0, right=False):
    box(f, x, y, x + w, y + h, back, .55 * alpha)
    v = max(0.0, min(1.0, v))
    box(f, *((x + w * (1 - v), y, x + w, y + h) if right else (x, y, x + w * v, y + h)), color, alpha)


def board(th, fight, now_of):
    """得点板。名前・ラウンド・時計のほかに、中継が測っている意識と血の残りを細い帯で出す（剣道は一本の数）。"""
    f_ = fight
    org = th["org"]

    def over(f, t, dur):
        now = now_of(t)
        n, sec = f_.clock(now)
        left = clock(sec if org == "VKF" else f_.info["roundSeconds"] - sec)
        v = {s: f_.mind(s, now) for s in ("red", "blue")}
        life = {s: 1 - v[s]["blood_lost"] / .55 for s in v}  # 失血で意識が無くなる辺り（5 割半）を空とする
        if org == "VFC":
            plate(f, th, 60, 48, 530, 196)
            box(f, 60, 48, 66, 196, th["accent"])
            for i, s in enumerate(("red", "blue")):
                y = 82 + i * 56
                box(f, 78, y - 18, 86, y + 22, SIDE[s])
                word(f, th, f_.names[s], 32, 96, y - 2, weight=800)
                for j, (label, x) in enumerate((("意識", v[s]["consciousness"]), ("血", life[s]))):
                    word(f, th, label, 15, 338, y - 9 + j * 20, "rm", th["soft"], weight=600)
                    bar(f, 342, y - 14 + j * 20, 174, 9, x, th["ink"] if j == 0 else th["accent"], (70, 70, 74))
            plate(f, th, 60, 200, 258, 244)
            figure(f, th, f"R{n}", 30, 76, 223, color=th["accent"])
            figure(f, th, left, 34, 244, 223, "rm")
        elif org == "WVC":
            plate(f, th, W / 2 - 88, 34, W / 2 + 88, 104)
            figure(f, th, left, 46, W / 2, 66, "mm")
            plate(f, th, W / 2 - 88, 106, W / 2 + 88, 136)
            word(f, th, f"第 {n} ラウンド", 20, W / 2, 121, "mm", th["accent"])
            for s, d in (("red", -1), ("blue", 1)):
                x0, x1 = (W / 2 - 500, W / 2 - 92) if d < 0 else (W / 2 + 92, W / 2 + 500)
                plate(f, th, x0, 34, x1, 104)
                box(f, x0, 100, x1, 104, SIDE[s])
                word(f, th, f_.names[s], 38, x1 - 24 if d < 0 else x0 + 24, 62, "rm" if d < 0 else "lm", weight=800, face=SERIF)
                bar(f, x0 + 24, 88, x1 - x0 - 48, 7, v[s]["consciousness"], th["accent"], (60, 70, 110), right=d < 0)
                falls(f, th, f_, s, now, x1 - 14 if d < 0 else x0 + 14, 122, d)
        elif org == "IVF":
            plate(f, th, 0, 0, W, 78)
            box(f, 0, 76, W, 79, th["accent"])
            figure(f, th, f"R{n}", 34, W / 2 - 62, 38, "mm", th["accent"])
            figure(f, th, left, 44, W / 2 + 40, 40, "mm")
            for s, d in (("red", -1), ("blue", 1)):
                a = "lm" if d < 0 else "rm"
                x = 70 if d < 0 else W - 70
                box(f, x - 22 if d < 0 else x + 12, 16, x - 12 if d < 0 else x + 22, 62, SIDE[s])
                word(f, th, f_.names[s], 36, x, 38, a, weight=800)
                bx = 420 if d < 0 else W - 420 - 300
                for j, (label, value) in enumerate((("意識", v[s]["consciousness"]), ("体力", f_.b.at(s, now)["stamina"]))):
                    word(f, th, label, 17, bx - 10 if d < 0 else bx + 310, 26 + j * 26, "rm" if d < 0 else "lm", th["soft"], weight=600)
                    bar(f, bx, 22 + j * 26, 300, 9, value, th["accent"] if j == 0 else th["second"], (40, 66, 74), right=d > 0)
                falls(f, th, f_, s, now, 760 if d < 0 else W - 760, 98, d, per_round=True)
        else:
            for s, d in (("red", -1), ("blue", 1)):
                x0 = 56 if d < 0 else W - 56 - 92
                name = f_.names[s]
                h = 96 + len(name) * 46
                plate(f, th, x0, 48, x0 + 92, 48 + h)
                box(f, x0, 48, x0 + 92, 56, SIDE[s])
                blend(f, text(name, 40, th["ink"], SERIF, 800, vertical=True), x0 + 46, 62, 1, "mt")
                won = sum(1 for pt, who, _, good in f_.points() if who == s and good and pt <= now)
                for i in range(2):
                    p = _dot(15, th["accent"]) if i < won else ring(13, th["soft"], 3)
                    blend(f, p, x0 + 26 + i * 40, 48 + h - 28, 1, "mm")
            plate(f, th, W / 2 - 78, 40, W / 2 + 78, 100)
            figure(f, th, left, 42, W / 2, 72, "mm")
    return over


def falls(f, th, fight, s, now, x, y, d, per_round=False):
    """倒れた回数の印（IVF はそのラウンドの分だけ: 3 つで終わり）。"""
    if not fight.counted:
        return
    n = fight.round_of(now)
    mine = [q for q in fight.b.downs if q["who"] == s and q["t"] <= now and (not per_round or fight.round_of(q["t"]) == n)]
    for i in range(3 if per_round else len(mine)):
        on = i < len(mine)
        w = 54 if per_round else 66
        x0 = x - (i + 1) * (w + 6) if d < 0 else x + i * (w + 6)
        box(f, x0, y - 12, x0 + w, y + 12, th["accent"] if on else (50, 60, 66), .95 if on else .5)
        word(f, th, "ダウン", 16, x0 + w / 2, y, "mm", th["panel"] if on else (110, 124, 130), weight=800)


_dots = {}


def _dot(r, color):
    if (r, color) not in _dots:
        im = Image.new("RGBA", (8 * r + 16,) * 2, color + (0,))
        ImageDraw.Draw(im).ellipse((8, 8, 8 * r + 8, 8 * r + 8), fill=color + (255,))
        _dots[r, color] = np.asarray(im.resize((2 * r + 4,) * 2, Image.LANCZOS))
    return _dots[r, color]


def calls(th, rows, now_of):
    """当たりの札。rows は [(時刻, 側, 大きい字, 小さい字, 強いか)]。当てた側の端に、一度に 2 枚まで。"""
    clear, top = 1.9, th["calls"]

    def over(f, t, dur):
        now = now_of(t)
        for side in ("red", "blue"):
            live = [r for r in rows if r[1] == side and 0 <= now - r[0] < clear][-2:]
            for i, (at, _, big, small, strong) in enumerate(reversed(live)):
                age = now - at
                k = min(1, age / .07, (clear - age) / .3)
                y = top + i * 104
                p, q = text(big, 50 if strong else 40, th["accent"] if strong else th["ink"], th["head"], 900), text(small, 25, th["soft"], SANS, 600)
                w = max(p.shape[1], q.shape[1]) + 30
                left = side == "red"
                x0 = 60 - 40 * (1 - k) if left else W - 60 - w + 40 * (1 - k)
                box(f, x0, y - 42, x0 + w, y + 46, th["panel"], th["alpha"] * .9 * k)
                box(f, *((x0, y - 42, x0 + 6, y + 46) if left else (x0 + w - 6, y - 42, x0 + w, y + 46)), SIDE[side], k)
                blend(f, p, x0 + 16 if left else x0 + w - 16, y - 12, k, "lm" if left else "rm")
                blend(f, q, x0 + 16 if left else x0 + w - 16, y + 26, k, "lm" if left else "rm")
    return over


def count(th, fight, now_of, step=1.678):
    """カウント: 倒れて数えている間（VFC は意識を失って倒れている間）の数字。"""
    def over(f, t, dur):
        now = now_of(t)
        for d in fight.b.downs:
            if not d["t"] <= now < (d["up"] or fight.end + .3):
                continue
            if fight.counted:
                since = d["t"]
            else:
                v = fight.vitals[d["who"]]
                out = [i for i in range(v.index(d["t"]), v.index(now) + 1) if v.v["consciousness"][i] > .02 or v.v["state"][i] not in ("Down", "Dead", "KnockedOut", "Fallen")]
                since = float(v.t[out[-1]]) if out else d["t"]
                if v.at(now)["consciousness"] > .02:
                    continue
            # 休みの間は数えない
            passed = sum(max(0.0, min(now, z) - max(since, a)) for a, z in fight.rounds)
            n = int(passed / step)
            if 1 <= n <= 10:
                p = (passed / step) % 1
                size = 210
                figure(f, th, str(n), size, W - 210, 560 - 20 * (1 - min(1, p * 6)), "mm", th["accent"], .3 + .7 * min(1, p * 6), shadow=8)
                word(f, th, "カウント", 26, W - 210, 690, "mm", WHITE, weight=800, shadow=4)
    return over


def tag(th, big, small=None):
    """左上の札（スロー・処置など）。"""
    def over(f, t, dur):
        k = ease(t / .25)
        p = text(big, 34, th["ink"], th["head"], 900)
        w = p.shape[1] + 34
        plate(f, th, 60, 48, 60 + w, 108, k)
        box(f, 60, 48, 66, 108, th["accent"], k)
        blend(f, p, 80, 78, k, "lm")
        if small:
            word(f, th, small, 25, 80, 132, "lm", WHITE, k, shadow=4)
    return over


# ---- 解析室 ----
def lab(th, title, beat_no, chain, left_of=None, round_name=""):
    """解析の画面の枠: 見出し・試合時計の状態・つながりの帯。left_of(t) は休みの残り秒（None なら時計の表示なし）。"""
    def over(f, t, dur):
        k = ease(t / .3) if beat_no == 0 else 1
        c = th["accent"]
        for x0, y0, dx, dy in ((28, 28, 1, 1), (W - 28, 28, -1, 1), (28, H - 28, 1, -1), (W - 28, H - 28, -1, -1)):  # 角の印
            box(f, min(x0, x0 + dx * 54), min(y0, y0 + dy * 4), max(x0, x0 + dx * 54), max(y0, y0 + dy * 4), c, .9 * k)
            box(f, min(x0, x0 + dx * 4), min(y0, y0 + dy * 54), max(x0, x0 + dx * 4), max(y0, y0 + dy * 54), c, .9 * k)
        p = text(th["lab"], 36, th["panel"], th["head"], 900)
        w = p.shape[1] + 28
        box(f, 60, 48, 60 + w, 108, c, k)
        blend(f, p, 74, 78, k, "lm")
        q = text(title, 34, th["ink"], th["head"], 800)
        plate(f, th, 60 + w, 48, 60 + w + q.shape[1] + 36, 108, k)
        blend(f, q, 60 + w + 18, 78, k, "lm")
        if left_of is not None:
            rest = left_of(t)
            if rest > 0:
                plate(f, th, W - 330, 48, W - 60, 108, k)
                word(f, th, "休み 残り", 24, W - 314, 79, "lm", th["soft"], k)
                figure(f, th, clock(rest + .99), 38, W - 76, 79, "rm", alpha=k)
            else:
                on = .55 + .45 * (math.sin(t * 5) > -.2)
                box(f, W - 400, 48, W - 60, 108, th["accent"], .92 * k)
                word(f, th, "試合時計 停止中", 32, W - 230, 78, "mm", th["panel"], k * on, 900)
        if chain:
            strip(f, th, chain, beat_no, t, k)
    return over


def strip(f, th, chain, beat_no, t, k=1.0):
    """つながりの帯: 当たり → 組織 → 体の中 → 結果。今の段までが灯る（最後の段は、体の中の途中で灯る）。"""
    lit = [i < beat_no or (i == beat_no and t > .8) or (i == 3 and beat_no == 2 and t > 5.0) for i in range(4)]
    w, gap, y0, y1 = 410, 30, 806, 924
    x = (W - 4 * w - 3 * gap) / 2
    for i, (head, big, small) in enumerate(chain):
        on = lit[i]
        a = k * (1 if on else .42)
        box(f, x, y0, x + w, y1, th["panel"], th["alpha"] * a)
        box(f, x, y0, x + w, y0 + 4, th["accent"] if on else th["soft"], a)
        word(f, th, head, 22, x + 18, y0 + 26, "lm", th["accent"] if on else th["soft"], a, 800)
        if on:
            size = 38 if len(big) <= 9 else 31 if len(big) <= 12 else 26
            word(f, th, big, size, x + 18, y0 + 64, "lm", th["ink"], k, 900)
            word(f, th, small, 20, x + 18, y0 + 98, "lm", th["soft"], k, 600)
        if i < 3:
            cx = x + w + gap / 2
            lines(f, [(cx - 7, 852), (cx + 7, 865), (cx - 7, 878)], th["accent"] if lit[i + 1] else th["soft"], 5, a)
        x += w + gap


class Camera:
    """撮りのカメラ（.cam.csv）: 物理の点が、その撮りの何コマ目でどこに写るか。"""

    def __init__(self, path):
        d = np.loadtxt(path, delimiter=",", skiprows=1, ndmin=2)
        self.t, self.m = d[:, 1], d[:, 2:].reshape(-1, 4, 4)

    def frame(self, t):
        return max(0, min(len(self.t) - 1, int(np.searchsorted(self.t, t - 1e-6))))

    def see(self, i, points):
        """点（n×3）→ 画面の場所（n×2）。カメラの後ろの点は NaN。"""
        p = np.atleast_2d(np.asarray(points, float))
        q = np.c_[p, np.ones(len(p))] @ self.m[max(0, min(len(self.m) - 1, i))]
        w = np.where(q[:, 3] > 1e-4, q[:, 3], np.nan)
        return np.c_[(q[:, 0] / w + 1) / 2 * W, (q[:, 1] / w + 1) / 2 * H]


def trail(th, cam, fight, side, spot, t0, frame_of, color=None, back=.32, label=True):
    """武器の先（拳）の通り道: 速いほど太く明るい。今の先に、その瞬間の速さを出す。"""
    ts, ps = fight.path(side, spot, t0 - back, t0 + .3)
    v = np.zeros(len(ps))
    v[2:-2] = np.linalg.norm(ps[4:] - ps[:-4], axis=1) * 60
    v[:2], v[-2:] = v[2:3], v[-3:-2]
    color = color or th["second"]

    def over(f, t, dur):
        i = frame_of(t)
        now = cam.t[max(0, min(len(cam.t) - 1, i))]
        n = int(np.searchsorted(ts, now + 1e-6))
        if n < 4:
            return
        xy = cam.see(i, ps[:n])
        ok = ~np.isnan(xy[:, 0])
        for a in range(max(0, n - 78), n - 3, 6):
            if ok[a:a + 8].all():
                q = min(1.0, v[min(n - 1, a + 3)] / 16)
                lines(f, xy[a:min(n, a + 8)], tuple(int(c * (.55 + .45 * q)) for c in color), 2 + 6 * q, .35 + .6 * q, glow=4 if q > .5 else 0)
        x, y = xy[n - 1]
        if label and ok[n - 1] and 0 < x < W and 120 < y < H - 300:
            blend(f, ring(13, WHITE, 4), x, y, 1, "mm")
            s = f"{round(v[n - 1] * 3.6)}"
            left = x > W - 260
            w = figure(f, th, s, 50, x - 28 if left else x + 28, y - 34, "rm" if left else "lm", WHITE, shadow=5)
            word(f, th, "km/h", 22, x - 34 - w if left else x + 34 + w, y - 26, "rm" if left else "lm", WHITE, shadow=4)
    return over


def readouts(th, rows, start=.2, x=None, y0=300):
    """右側の計器: [(見出し, 値, 単位, 一言, 帯の割合 0〜1 か None)]。値は 0 から数え上がる。"""
    def over(f, t, dur):
        x0, w = x if x is not None else W - 60 - 430, 430
        for i, (head, value, unit, note, share) in enumerate(rows):
            k = ease((t - start - i * .28) / .35)
            if k <= 0:
                continue
            y = y0 + i * 158
            box(f, x0 + 40 * (1 - k), y, x0 + w, y + 148, th["panel"], th["alpha"] * k)
            box(f, x0 + 40 * (1 - k), y, x0 + 5 + 40 * (1 - k), y + 148, th["accent"], k)
            word(f, th, head, 24, x0 + 24, y + 26, "lm", th["soft"], k, 700)
            if isinstance(value, str):
                word(f, th, value, 44, x0 + 24, y + 72, "lm", th["ink"], k, 900)
            else:
                q = ease((t - start - i * .28) / .8)
                digits = 0 if abs(value) >= 20 or float(value).is_integer() else 1
                a = figure(f, th, f"{value * q:.{digits}f}", 62, x0 + 24, y + 76, "lm", th["ink"], k)
                word(f, th, unit, 26, x0 + 34 + a, y + 84, "lm", th["ink"], k, 700)
            if share is not None:
                bar(f, x0 + 24, y + 134, w - 48, 6, share * ease((t - start - i * .28) / .8), th["accent"], th["soft"], k)
            if note:
                word(f, th, note, 21, x0 + 24, y + 112, "lm", th["soft"], k, 600)
    return over


def impact(th, cam, fight, point, frame_of, hit_frame, name):
    """当たった点の印: 触れたコマから輪が広がり、場所の名前が出る。"""
    def over(f, t, dur):
        i = frame_of(t)
        if i < hit_frame:
            return
        x, y = cam.see(i, [point])[0]
        if x != x:
            return
        k = ease((i - hit_frame) / 14) if t < 1e9 else 1
        blend(f, ring(int(18 + 34 * k), th["accent"], 5), x, y, 1, "mm")
        lines(f, [(x - 74, y), (x - 24, y)], th["accent"], 3, k)
        lines(f, [(x + 24, y), (x + 74, y)], th["accent"], 3, k)
        p = text(name, 34, WHITE, th["head"], 900, shadow=5)
        blend(f, p, x, y + 92, k, "mm")
    return over


def scan(th, layers, holds):
    """透視: 同じカメラの 3 つの撮り（服のまま・皮膚を外した・筋肉も外した）を、走る線で切り替える生成器。holds は切り替えを始める秒。"""
    def make(show, it):
        import edit
        srcs = [edit.decode(p + ".mp4", 0, it.dur, th["look"]) for p in layers]
        last = [None] * len(srcs)
        for i in range(int(round(it.dur * FPS))):
            t = i / FPS
            for j, s in enumerate(srcs):
                g = next(s, None)
                last[j] = g if g is not None else last[j]
            frame = last[0].copy()
            for j, at in enumerate(holds, 1):
                q = (t - at) / .9
                if q <= 0:
                    break
                x = int(W * min(1, q))
                frame[:, :x] = last[j][:, :x]
                if q < 1:
                    box(frame, x - 3, 0, x + 3, H, th["accent"])
                    box(frame, x - 60, 0, x, H, th["accent"], .14)
            yield frame
        for s in srcs:
            s.close()
    return make


def wound_labels(th, cam, rows, start):
    """透視の体の、傷と臓器の札: rows は [(点か、時刻から点を返す関数, 見出し, 一言, 左右 -1/1)]。線で結ぶ。"""
    def over(f, t, dur):
        i = int(t * FPS)
        used = {-1: 0, 1: 0}
        for n, (point, head, note, side) in enumerate(rows):
            k = ease((t - start - n * .5) / .4)
            y = 236 + used[side] * 128
            used[side] += 1
            if k <= 0:
                continue
            x, py = cam.see(i, [point(float(cam.t[min(i, len(cam.t) - 1)])) if callable(point) else point])[0]
            w = 410
            x0 = 60 if side < 0 else W - 60 - w
            edge = x0 + w if side < 0 else x0
            if x == x:
                bend = edge + (60 if side < 0 else -60)
                lines(f, [(edge, y + 48), (bend, y + 48), (bend + (x - bend) * k, y + 48 + (py - y - 48) * k)], th["accent"], 3, .95)
                blend(f, ring(16, th["accent"], 4), x, py, k, "mm")
            box(f, x0, y, x0 + w, y + 104, th["panel"], th["alpha"] * k)
            box(f, *((x0 + w - 5, y, x0 + w, y + 104) if side < 0 else (x0, y, x0 + 5, y + 104)), th["accent"], k)
            word(f, th, head, 33 if len(head) < 11 else 27, x0 + 22, y + 34, "lm", th["ink"], k, 900)
            word(f, th, note, 23, x0 + 22, y + 76, "lm", th["soft"], k, 600)
    return over


CURVES = {"consciousness": "意識", "brain_oxygen": "脳の酸素", "pressure": "血圧", "blood": "体に残る血", "winded": "息の詰まり", "blood_oxygen": "血の酸素", "core": "腹の働き", "tone": "体の張り", "bleed": "出血の速さ"}


def curve_rows(fight, side, keys, a, z, points=400):
    v = fight.vitals[side]
    ts = np.linspace(a, z, points)
    out = {}
    for k in keys:
        raw = 1 - v.v["blood_lost"] if k == "blood" else np.minimum(1, v.v["bleed_ml_s"] / max(40, v.v["bleed_ml_s"].max())) if k == "bleed" else np.minimum(1, v.v[k])
        out[k] = np.interp(ts, v.t, raw)
    return ts, out


def graph(th, fight, side, keys, a, z, area, now_of, marks=(), title="", back=True):
    """線の図: 0〜100% の線が now_of(t) の時刻まで伸びる。marks は [(時刻, 一言)]。休みの間は薄い帯。"""
    x0, y0, x1, y1 = area
    colors = [th["ink"], th["accent"], th["second"], th["soft"]]
    ts, rows = curve_rows(fight, side, keys, a, z)
    X = lambda t: x0 + (np.asarray(t) - a) / (z - a) * (x1 - x0)
    Y = lambda v: y1 - np.asarray(v) * (y1 - y0)
    tall = y1 - y0

    def over(f, t, dur):
        k = ease(t / .35)
        now = min(z, now_of(t))
        if back:
            box(f, x0 - 74, y0 - 78, x1 + 190, y1 + 56, th["panel"], th["alpha"] * k)
        if title:
            word(f, th, title, 30, x0 - 50, y0 - 46, "lm", th["ink"], k, 800)
        for r0, r1 in zip([r[1] for r in fight.rounds], [r[0] for r in fight.rounds[1:]]):
            if r1 > a and r0 < z:
                box(f, X(max(a, r0)), y0, X(min(z, r1)), y1, th["soft"], .13 * k)
                if X(min(z, r1)) - X(max(a, r0)) > 70:
                    word(f, th, "休み", 20, (X(max(a, r0)) + X(min(z, r1))) / 2, y0 + 18, "mm", th["soft"], k, 600)
        for v in (0, .5, 1):
            box(f, x0, Y(v) - 1, x1, Y(v) + 1, th["soft"], .45 * k)
            figure(f, th, f"{int(v * 100)}", 20, x0 - 12, Y(v), "rm", th["soft"], k)
        n = int(np.searchsorted(ts, now))
        ends = []
        for j, key in enumerate(keys):
            if n > 1:
                step = max(1, n // 240)
                lines(f, np.c_[X(ts[:n:step]), Y(rows[key][:n:step])], colors[j], 5, k)
                ends.append([float(Y(rows[key][n - 1])), key, colors[j], float(rows[key][n - 1])])
        ends.sort()
        for i in range(1, len(ends)):
            ends[i][0] = max(ends[i][0], ends[i - 1][0] + min(34, tall / len(ends)))
        over_by = ends[-1][0] - y1 if ends else 0
        for e in ends:
            y = e[0] - max(0, over_by)
            word(f, th, CURVES[e[1]], 24, x1 + 12, y, "lm", e[2], k, 800)
        ends = [-1e9, x0 - 50 + (text(title, 30, th["ink"], SANS, 800).shape[1] if title else 0)]  # 前に出した札の右端（段ごと。2 段目には見出しがある）。重なる札は上の段へ
        for at, note in sorted(marks):
            if at <= now and a <= at <= z:
                q = ease((now - at) / max(1e-3, (z - a) * .03))
                box(f, X(at) - 1.5, y0 - 8, X(at) + 1.5, y1, th["accent"], .8 * q)
                p = text(note, 22, th["ink"], SANS, 700)
                right = X(at) + p.shape[1] + 12 > x1 + 180
                left = X(at) - 6 - p.shape[1] if right else X(at) + 6
                row = next((n for n, end in enumerate(ends) if left > end + 8), len(ends))
                ends[row:row + 1] = [left + p.shape[1]]
                blend(f, p, left, y0 - 14 - 26 * row, q, "lm")
        if n > 1 and now < z:
            box(f, X(now) - 1, y0, X(now) + 1, y1, th["ink"], .5 * k)
    return over


def gauges(th, g, start=.2):
    """剣道の一本の 3 つの計器: 速さ・当たった所（切っ先から）・刃筋。線を越えたかどうかも出す。"""
    rows = [("速さ", f"{round(g['speed'] * 3.6)}", "km/h", f"一本の線 {round(g['need'] * 3.6)} km/h 以上", min(1, g["speed"] / 16), g["need"] / 16, g["speed"] >= g["need"]),
            ("切っ先からの距離", f"{max(0, g['tip']) * 100:.0f}", "cm", "一本の線 45 cm まで", min(1, max(0, g["tip"]) / .9), .5, g["tip"] <= .45)]
    if g["edge"] is not None:
        rows.append(("刃筋のずれ", f"{g['edge']:.0f}", "度", "一本の線 45 度まで", min(1, g["edge"] / 90), .5, g["edge"] <= 45))

    def over(f, t, dur):
        x0, w = W - 60 - 460, 460
        for i, (head, value, unit, note, v, mark, good) in enumerate(rows):
            k = ease((t - start - i * .4) / .35)
            if k <= 0:
                continue
            y = 210 + i * 168
            box(f, x0, y, x0 + w, y + 154, th["panel"], th["alpha"] * k)
            box(f, x0, y, x0 + 5, y + 154, th["accent"], k)
            word(f, th, head, 26, x0 + 24, y + 28, "lm", th["soft"], k, 700, SERIF)
            a = figure(f, th, value, 62, x0 + 24, y + 80, "lm", th["ink"], k)
            word(f, th, unit, 26, x0 + 36 + a, y + 90, "lm", th["ink"], k)
            q = ease((t - start - i * .4 - .5) / .3)
            word(f, th, "○" if good else "×", 58, x0 + w - 44, y + 66, "mm", th["accent"] if good else th["soft"], q, 900, SERIF)
            bar(f, x0 + 24, y + 116, w - 48, 8, v * ease((t - start - i * .4) / .8), th["second"], (200, 194, 184), k)
            box(f, x0 + 24 + (w - 48) * mark - 2, y + 110, x0 + 24 + (w - 48) * mark + 2, y + 130, th["accent"], k)
            word(f, th, note, 19, x0 + 24, y + 140, "lm", th["soft"], k, 600)
    return over


# ---- 選手と武器の計測 ----
BASIC = {  # 既定の武器の形（計測図のための見取り図。数字は記録の値を使う）: 柄の始まりを 0 とした [m]
    "刀": {"parts": [("rod", "wood", 0, .27, .016), ("plate", "iron", [(.28, .016), (.9, .004), (.97, -.022), (.9, -.02), (.28, -.014)]), ("box", "iron", .275, 0, .012, .075)]},
    "ロングソード": {"parts": [("rod", "wood", 0, .25, .015), ("plate", "iron", [(.27, .025), (1.0, .015), (1.07, 0), (1.0, -.015), (.27, -.025)]), ("box", "iron", .26, 0, .022, .22), ("box", "iron", -.02, 0, .045, .045)]},
    "片手剣": {"parts": [("rod", "wood", 0, .12, .016), ("plate", "iron", [(.14, .025), (.74, .018), (.82, 0), (.74, -.018), (.14, -.025)]), ("box", "iron", .13, 0, .022, .16)]},
    "こん棒": {"parts": [("plate", "wood", [(0, .018), (.3, .02), (.62, .045), (.76, .045), (.76, -.045), (.62, -.045), (.3, -.02), (0, -.018)])]},
    "バット": {"parts": [("plate", "wood", [(0, .022), (.03, .014), (.35, .016), (.6, .033), (.84, .033), (.84, -.033), (.6, -.033), (.35, -.016), (.03, -.014), (0, -.022)])]},
    "六尺棒": {"parts": [("rod", "wood", 0, 1.8, .015)]},
    "光の刃": {"parts": [("rod", "iron", 0, .28, .018), ("rod", "light", .28, 1.1, .015)]},
}
STUFF = {"iron": (206, 212, 220), "wood": (170, 118, 66), "bamboo": (186, 170, 92), "light": (120, 220, 255)}


def shape_of(name):
    """武器の形 [(材質, 点の並び)]。カタログの武器はそのファイルから、既定の武器は見取り図から。"""
    folder = f"{REPO}/games/MiniRing/Weapons/Catalog"
    out = []
    for p in os.listdir(folder):
        d = json.load(open(f"{folder}/{p}", encoding="utf-8-sig"))
        if d.get("name") != name:
            continue
        for q in d["parts"]:
            if q["shape"] == "rod":
                (ax, ay, _), (bx, by, _), r, e = q["from"], q["to"], q["radius"], q.get("endRadius", q["radius"])
                n = math.hypot(bx - ax, by - ay) or 1
                ux, uy = -(by - ay) / n, (bx - ax) / n
                out.append((q["material"], [(ax + ux * r, ay + uy * r), (bx + ux * e, by + uy * e), (bx - ux * e, by - uy * e), (ax - ux * r, ay - uy * r)]))
            elif q["shape"] == "plate":
                out.append((q["material"], [tuple(v) for v in q["points"]]))
            elif q["shape"] == "box":
                (cx, cy, _), (sx, sy, _) = q["center"], q["size"]
                out.append((q["material"], [(cx - sx / 2, cy - sy / 2), (cx + sx / 2, cy - sy / 2), (cx + sx / 2, cy + sy / 2), (cx - sx / 2, cy + sy / 2)]))
        return out, d.get("grip", 0)
    for q in BASIC.get(name, {"parts": []})["parts"]:
        if q[0] == "rod":
            out.append((q[1], [(q[2], q[4]), (q[3], q[4]), (q[3], -q[4]), (q[2], -q[4])]))
        elif q[0] == "plate":
            out.append((q[1], q[2]))
        else:
            out.append((q[1], [(q[2] - q[4] / 2, q[3] - q[5] / 2), (q[2] + q[4] / 2, q[3] - q[5] / 2), (q[2] + q[4] / 2, q[3] + q[5] / 2), (q[2] - q[4] / 2, q[3] + q[5] / 2)]))
    return out, .08


_drawings = {}


def drawing(name, width, height, scale=None):
    """武器の計測図（透明な板）。scale は 1 m あたりの点の数。返り値は (板, 1 m の点の数, 左端の x [m], 中心線の y)。"""
    key = (name, width, height, scale)
    if key not in _drawings:
        shape, grip = shape_of(name)
        if not shape:
            _drawings[key] = None
            return None
        xs, ys = [p[0] for _, q in shape for p in q], [p[1] for _, q in shape for p in q]
        s = scale or min((width - 20) / (max(xs) - min(xs)), (height - 20) / max(.06, max(ys) - min(ys)))
        n = 3
        im = Image.new("RGBA", (width * n, height * n), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        mid = height / 2 + (max(ys) + min(ys)) / 2 * s
        for stuff, q in shape:
            pts = [((10 + (x - min(xs)) * s) * n, (mid - y * s) * n) for x, y in q]
            c = STUFF.get(stuff, STUFF["iron"])
            d.polygon(pts, fill=c + (255,), outline=tuple(int(v * .55) for v in c) + (255,), width=2 * n)
        _drawings[key] = (np.asarray(im.resize((width, height), Image.LANCZOS)), s, min(xs), mid, grip)
    return _drawings[key]


def tale(th, fight, side, facts, flip):
    """選手の札と、武器の計測図。映像の空いた側に出す。"""
    p, w = fight.people[side], fight.people[side]["weapon"]
    record = f"{p['wins']}勝 {p['losses']}敗  K.O. {p['kos']}" if p["wins"] is not None else ""
    tagline = p["tagline"].split("。")[0]
    habit = p["tagline"].split("。", 1)[1] if "。" in p["tagline"] else ""

    def over(f, t, dur):
        x0, wide = (70, 900) if flip else (W - 970, 900)
        k = ease(t / .35)
        plate(f, th, x0, 150, x0 + wide, 420, k)
        box(f, x0, 150, x0 + 10, 420, SIDE[side], k)
        word(f, th, tagline, 27, x0 + 42, 192, "lm", th["accent"], k, 700)
        word(f, th, p["name"].replace("・", "・"), 58 if len(p["name"]) <= 12 else 46, x0 + 42, 258, "lm", th["ink"], k, 900, th["head"])
        word(f, th, "　".join(v for v in (p["country"], f"{p['age']}歳" if p["age"] else "", f"{p['heightCm']} cm", f"{p['weightKg']} kg", record) if v), 30, x0 + 42, 330, "lm", th["ink"], k, 600)
        if habit:
            word(f, th, habit, 23, x0 + 42, 382, "lm", th["soft"], k, 600)
        q = ease((t - 1.3) / .4)
        if w and q > 0:
            y0 = 440
            plate(f, th, x0, y0, x0 + wide, y0 + 404, q)
            word(f, th, "使用武器", 22, x0 + 42, y0 + 34, "lm", th["soft"], q)
            word(f, th, p["gear"], 44, x0 + 42, y0 + 80, "lm", th["ink"], q, 900, th["head"])
            d = drawing(p["gear"], wide - 84, 190)
            if d:
                im, s, left, mid, grip = d
                shown = im.copy()
                cut = int(im.shape[1] * ease((t - 1.5) / .9))
                shown[:, cut:, 3] = 0
                blend(f, shown, x0 + 42, y0 + 114, q)
                g = ease((t - 2.5) / .3)
                cx = x0 + 52 + (grip + w["balanceM"] - left) * s
                if cx < x0 + wide - 20:
                    box(f, cx - 2, y0 + 118, cx + 2, y0 + 306, th["accent"], g)
                    word(f, th, "重心", 20, cx, y0 + 320, "mm", th["accent"], g, 800)
            for i, (label, value, unit) in enumerate((("重さ", w["massKg"], "kg"), ("長さ", w["lengthM"] * 100, "cm"), ("握りから重心", w["balanceM"] * 100, "cm"))):
                g = ease((t - 2.0 - i * .25) / .3)
                xx = x0 + 42 + i * 290
                word(f, th, label, 21, xx, y0 + 370, "lm", th["soft"], g)
                n = text(label, 21, th["soft"], SANS, 700).shape[1]
                a = figure(f, th, f"{value:.1f}" if unit == "kg" else f"{value:.0f}", 42, xx + n, y0 + 366, "lm", th["ink"], g)
                word(f, th, unit, 22, xx + n + a + 8, y0 + 372, "lm", th["ink"], g)
    return over


def versus(th, fight, label):
    """2 人の名前を並べる始まりの札。"""
    def over(f, t, dur):
        k = ease(t / .3)
        plate(f, th, 0, 742, W, 902, k)
        box(f, 0, 742, W, 747, th["accent"], k)
        word(f, th, label, 28, W / 2, 780, "mm", th["accent"], k, 800)
        for s, d in (("red", -1), ("blue", 1)):
            word(f, th, fight.names[s], 66, W / 2 + d * 90, 838, "rm" if d < 0 else "lm", th["ink"], k, 900, th["head"])
            box(f, W / 2 + d * 76 - 4, 806, W / 2 + d * 76 + 4, 870, SIDE[s], k)
        word(f, th, "対", 34, W / 2, 840, "mm", th["soft"], k, 700, SERIF)
    return over


# ---- 結果 ----
def verdict(th, fight, how, detail):
    def over(f, t, dur):
        k, q = ease((t - .1) / .25), ease((t - .8) / .35)
        dim(f, 1 - .35 * k)
        word(f, th, how, 190 if len(how) <= 5 else 130, W / 2, 420 - 24 * (1 - k), "mm", th["accent"] if not light(th) else th["accent"], k, 900, th["head"], shadow=10)
        name = f"勝者　{fight.names[fight.winner]}" if fight.winner else "引き分け"
        p = text(name, 76, th["ink"], th["head"], 900)
        plate(f, th, W / 2 - p.shape[1] / 2 - 50, 560, W / 2 + p.shape[1] / 2 + 50, 680, q)
        box(f, W / 2 - p.shape[1] / 2 - 50, 674, W / 2 + p.shape[1] / 2 + 50, 680, SIDE.get(fight.winner, th["soft"]), q)
        blend(f, p, W / 2, 618, q, "mm")
        word(f, th, detail, 34, W / 2, 724, "mm", WHITE, q, 700, shadow=5)
    return over


def stats(th, fight, rows):
    """試合の数字の表: rows は [(見出し, 赤の値, 青の値, 単位)]。長い方の帯が伸びる。"""
    def draw(f, t, dur):
        x0, x1 = 170, W - 170
        plate(f, th, x0, 130, x1, 900)
        box(f, x0, 130, x1, 136, th["accent"])
        word(f, th, "試合の数字", 34, W / 2, 178, "mm", th["accent"], 1, 800)
        for s, d in (("red", -1), ("blue", 1)):
            word(f, th, fight.names[s], 54, W / 2 + d * 390, 248, "mm", th["ink"], 1, 900, th["head"])
            box(f, W / 2 + d * 390 - 80, 286, W / 2 + d * 390 + 80, 291, SIDE[s])
            if fight.winner == s:
                word(f, th, "勝ち", 26, W / 2 + d * 390, 206, "mm", th["accent"], 1, 800)
        gap = min(108, 580 / max(1, len(rows)))
        for i, (label, a, b, unit) in enumerate(rows):
            y = 346 + i * gap
            k = ease((t - .3 - i * .22) / .5)
            word(f, th, label, 28, W / 2, y, "mm", th["soft"], min(1, k * 2), 700)
            top = max(a, b, 1e-6)
            for v, s, d in ((a, "red", -1), (b, "blue", 1)):
                w = 400 * v / top * k
                x = W / 2 + d * 170
                box(f, *((x - w, y - 13, x, y + 13) if d < 0 else (x, y - 13, x + w, y + 13)), SIDE[s], .9)
                n = f"{v * k:.0f}" if unit != "L" else f"{v * k:.1f}"
                figure(f, th, n + (" " + unit if unit else ""), 34, W / 2 + d * 590, y, "rm" if d < 0 else "lm", th["ink"], min(1, k * 2))
    return draw


def fight_list(th, title, rows, upto=None):
    """今夜のカードの一覧。rows は [(番号の呼び名, 赤, 青, 一言, 結果か None)]。upto があれば、その番号を強く出す。"""
    def draw(f, t, dur):
        word(f, th, title, 60, 150, 120, "lm", th["ink"] if not light(th) else th["ink"], 1, 900, th["head"])
        box(f, 150, 172, 150 + 520 * ease(t / .5), 178, th["accent"])
        gap = min(150, 712 / len(rows))  # 字幕（下から 180）に掛からない高さまで
        for i, (label, a, b, note, result) in enumerate(rows):
            k = ease((t - .3 - i * .28) / .35)
            y = 196 + (i + .5) * gap
            on = upto is None or i == upto
            al = k * (1 if on else .45)
            box(f, 150 - 30 * (1 - k), y - gap * .42, W - 150, y + gap * .42, th["panel"] if light(th) else (28, 28, 34), .9 * al)
            box(f, 150 - 30 * (1 - k), y - gap * .42, 158 - 30 * (1 - k), y + gap * .42, th["accent"] if on else th["soft"], al)
            word(f, th, label, 26, 190, y, "lm", th["accent"], al, 800)
            word(f, th, a, 46, 800, y - 12, "rm", th["ink"], al, 900, th["head"])
            word(f, th, "対", 26, 850, y - 10, "mm", th["soft"], al, 700, SERIF)
            word(f, th, b, 46, 900, y - 12, "lm", th["ink"], al, 900, th["head"])
            word(f, th, note, 24, 850, y + gap * .28, "mm", th["soft"], al, 600)
            if result:
                word(f, th, result, 30, W - 190, y, "rm", th["accent"], al, 800)
    return draw


def title_card(th, lead, name, note):
    def draw(f, t, dur):
        k = ease(t / .4)
        word(f, th, lead, 40, W / 2, 330, "mm", th["accent"], k, 800, spacing=.12)
        size = 128 if len(name) <= 9 else 100 if len(name) <= 12 else 78
        word(f, th, name, size, W / 2, 470 - 20 * (1 - k), "mm", th["ink"], k, 900, th["head"], shadow=0 if light(th) else 8)
        box(f, W / 2 - 330 * k, 572, W / 2 + 330 * k, 579, th["accent"])
        word(f, th, note, 36, W / 2, 636, "mm", th["soft"], ease((t - .5) / .4), 600)
    return draw


def weapon_plot(th, rows, picks):
    """今夜の武器の分布: 横が当たった点の速さ、縦が乗っていた重さ。点の大きさは、失わせた組織の量。rows は [(武器, 速さ km/h, 重さ kg, ml)]、picks は強く出す武器の順。"""
    names = list(picks)
    palette = [(232, 70, 54), (92, 170, 250), (250, 200, 90), (120, 220, 150), (214, 130, 240), (250, 150, 90), (120, 230, 230), (230, 230, 220), (170, 140, 110), (250, 120, 170), (150, 150, 255), (190, 240, 60)]
    color = {n: palette[i % len(palette)] for i, n in enumerate(names)}
    x0, y0, x1, y1 = 190, 210, 1330, 850
    top_v, top_m = max(60, max(r[1] for r in rows) * 1.05), max(3, min(8, max(r[2] for r in rows) * 1.08))

    def draw(f, t, dur):
        word(f, th, "今夜の武器　当たりの 1 つ 1 つ", 44, 150, 96, "lm", th["ink"], 1, 900, th["head"])
        for i in range(5):
            y = y1 - (y1 - y0) * i / 4
            box(f, x0, y - 1, x1, y + 1, th["soft"], .3)
            figure(f, th, f"{top_m * i / 4:.1f}", 22, x0 - 14, y, "rm", th["soft"])
            figure(f, th, f"{top_v * i / 4:.0f}", 22, x0 + (x1 - x0) * i / 4, y1 + 26, "mm", th["soft"])
        word(f, th, "当たった点の速さ [km/h]", 24, (x0 + x1) / 2, y1 + 62, "mm", th["soft"])
        word(f, th, "乗った重さ [kg]", 24, x0 - 60, y0 - 34, "lm", th["soft"])
        each = max(.4, (dur - 3) / max(1, len(names)))
        for i, n in enumerate(names):
            k = ease((t - .4 - i * each) / .4)
            mine = [r for r in rows if r[0] == n]
            now = .4 + i * each <= t < .4 + (i + 1) * each
            for j, (_, v, m, ml) in enumerate(mine):
                q = ease((t - .4 - i * each - j * .4 / max(1, len(mine))) / .2)
                if q > 0:
                    blend(f, _dot(int(5 + min(16, math.sqrt(ml) * .6)), color[n]), x0 + (x1 - x0) * min(1, v / top_v), y1 - (y1 - y0) * min(1, m / top_m), q * (.9 if now or t > .4 + len(names) * each else .28), "mm")
            y = 226 + i * min(66, 640 / len(names))
            blend(f, _dot(11, color[n]), 1400, y, k, "mm")
            word(f, th, n, 30, 1424, y, "lm", th["ink"], k * (1 if now or t > .4 + len(names) * each else .5), 800)
            if mine:
                mid = float(np.median([r[2] for r in mine]))
                figure(f, th, f"{mid:.1f} kg", 28, W - 90, y, "rm", th["soft"], k)
    return draw


def sheet(th, title, heads, rows):
    """番組の終わりの表。heads は [(見出し, x, 揃え, 単位か None, 小数の桁)]。列ごとの最大を強く出す（文字の列は除く）。"""
    def draw(f, t, dur):
        word(f, th, title, 50, 150, 96, "lm", th["ink"], 1, 900, th["head"])
        box(f, 150, 140, W - 150, 146, th["accent"])
        for h, x, a, _, _ in heads:
            word(f, th, h, 25, x, 186, a, th["soft"], 1, 700)
        gap = min(74, 690 / max(1, len(rows)))  # 字幕に掛からない高さまで
        size = 34 if gap > 55 else 28
        for i, r in enumerate(rows):
            k = ease((t - .3 - i * .16) / .3)
            y = 210 + gap / 2 + i * gap
            if i % 2 == 0:
                box(f, 150, y - gap / 2, W - 150, y + gap / 2, th["soft"], .10 * k)
            for j, ((_, x, a, unit, digits), v) in enumerate(zip(heads, r)):
                if unit is None:
                    word(f, th, v, size if j == 0 else size - 8, x, y, a, th["ink"] if j == 0 else th["soft"], k, 800 if j == 0 else 600)
                    continue
                if isinstance(v, str):  # 数の無い欄（はめる武器の重さなど）
                    word(f, th, v, size - 10, x, y, "rm", th["soft"], k, 600)
                    continue
                hot = v >= max(q[j] for q in rows if not isinstance(q[j], str)) * .999
                word(f, th, unit, 20, x, y + 4, "rm", th["soft"], k, 600)
                figure(f, th, f"{v:.{digits}f}", size + 2, x - text(unit, 20, th["soft"], SANS, 600).shape[1] + 4, y, "rm", th["accent"] if hot else th["ink"], k)
    return draw


def dressing(th, fight, x, now_of):
    """休みの処置: 誰の・どこに・何を。出血の速さを、映像と同じ時刻で出す。"""
    from fight import where
    w = fight.wounds.get((x["who"], x["part"], x["side"]))

    def over(f, t, dur):
        k = ease((t - .2) / .3)
        now = now_of(t)
        x0, y0 = 60, 590
        plate(f, th, x0, y0, x0 + 560, y0 + 210, k)
        box(f, x0, y0, x0 + 6, y0 + 210, SIDE[x["who"]], k)
        word(f, th, f"{fight.names[x['who']]}　{where(x['part'], x['side'])}", 34, x0 + 28, y0 + 38, "lm", th["ink"], k, 900)
        word(f, th, "添え木" if x["kind"] == "splint" else "包帯", 27, x0 + 28, y0 + 84, "lm", th["accent"], k * ease((now - x["t"]) / .3 + .35), 800)
        if w is not None:
            v = float(w.at(now)["bleed_ml_s"])
            word(f, th, "この傷の出血", 23, x0 + 28, y0 + 130, "lm", th["soft"], k, 600)
            a = figure(f, th, f"{v:.0f}", 54, x0 + 330, y0 + 128, "lm", th["ink"], k)
            word(f, th, "mL/秒", 24, x0 + 340 + a, y0 + 136, "lm", th["ink"], k)
            top = max(1.0, float(w.at(x["t"] - .1)["bleed_ml_s"]))
            bar(f, x0 + 28, y0 + 174, 500, 12, v / top, th["accent"], th["soft"], k)
    return over


def skipped(th, seconds):
    """間を抜いた印: 時計が飛んだことが分かるように。"""
    def over(f, t, dur):
        k = ease(t / .15) * (1 - ease((t - 1.5) / .3))
        p = text(f"早送り　{seconds:.0f} 秒", 30, th["ink"], SANS, 800)
        w = p.shape[1] + 50
        box(f, W / 2 - w / 2, 868, W / 2 + w / 2, 920, th["panel"], th["alpha"] * k)
        blend(f, p, W / 2 + 10, 894, k, "mm")
    return over


def resting(th, left_of):
    """休みの残り時間（右上）。"""
    def over(f, t, dur):
        plate(f, th, W - 330, 48, W - 60, 108)
        word(f, th, "休み 残り", 24, W - 314, 79, "lm", th["soft"])
        figure(f, th, clock(max(0, left_of(t)) + .99), 38, W - 76, 79, "rm")
    return over


def slow_tag(th, speed):
    """スローの倍率（左上の見出しの下）。"""
    def over(f, t, dur):
        k = ease(t / .2)
        n = round(1 / speed)
        word(f, th, f"スロー 1/{n}" if speed > .02 else "時間停止", 26, 76, 136, "lm", WHITE, k, 800, shadow=5)
    return over


def layer_tag(th, holds):
    """透視の層の名前。"""
    names = ("体の表面", "皮膚の下: 筋肉・血管", "筋肉の下: 骨・臓器・動脈")

    def over(f, t, dur):
        i = sum(t >= h + .4 for h in holds)
        since = t - (holds[i - 1] + .4 if i else 0)
        word(f, th, f"時間停止　{names[i]}", 28, 76, 138, "lm", WHITE, ease(since / .3), 800, shadow=5)
    return over


def source_tag(th, src, fight):
    def over(f, t, dur):
        k = ease((t - .5) / .35)
        x0, y0 = W - 60 - 470, 420
        plate(f, th, x0, y0, x0 + 470, y0 + 230, k)
        box(f, x0, y0, x0 + 6, y0 + 230, th["accent"], k)
        word(f, th, fight.when(src["t"]), 25, x0 + 28, y0 + 32, "lm", th["soft"], k, 700)
        word(f, th, src["name"], 46, x0 + 28, y0 + 84, "lm", th["ink"], k, 900)
        word(f, th, "流れた血の", 24, x0 + 28, y0 + 148, "lm", th["soft"], k, 600)
        a = figure(f, th, f"{src['share'] * 100 * ease((t - .5) / .9):.0f}", 60, x0 + 176, y0 + 146, "lm", th["accent"], k)
        word(f, th, "%", 32, x0 + 184 + a, y0 + 152, "lm", th["accent"], k, 800)
        bar(f, x0 + 28, y0 + 198, 414, 10, src["share"] * ease((t - .5) / .9), th["accent"], th["soft"], k)
    return over


def short(fight, topic, i):
    """線の図の印の一言。"""
    src = next((q for q in topic["sources"] if abs(q["t"] - topic["opened"][i][0]) < 1), None)
    if src:
        return src["name"] + "の傷"
    return "胴への当たり"
