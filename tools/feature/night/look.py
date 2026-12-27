"""中継の画面: 団体ごとの色と字体、得点板、当たりの札、解析室の重ね描き（通り道・計器・線の図・つながりの帯）、選手と武器の計測、結果。

どの関数も (絵, 区間の中の秒, 区間の長さ) に描く。値は fight.py の記録からだけ取り、ここでは作らない。
"""
import json
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import english as EN  # noqa: E402
import tv as TV  # noqa: E402
from skins import of, skinned  # noqa: E402
from edit import FPS, H, SANS, SERIF, W, Image, ImageDraw, blend, box, dim, ease  # noqa: E402, F401
from edit import text as plain_text  # noqa: E402


def text(s, *a, **k):
    """字の板（画面の表示が英語の番組なら、訳してから）。"""
    return plain_text(EN.screen(s), *a, **k)

NUM = "C:/Windows/Fonts/bahnschrift.ttf"
REPO = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + "/../../..")
RED, BLUE = (228, 62, 48), (62, 132, 240)
SIDE = {"red": RED, "blue": BLUE}
WHITE = (250, 250, 248)
THEMES = {
    "vfc": {"panel": (11, 11, 13), "ink": (246, 240, 226), "soft": (166, 162, 154), "accent": (232, 44, 34), "second": (240, 214, 150), "head": SANS, "weight": 900, "lab": "損傷解析", "lab_en": "TRAUMA LAB", "org": "VFC", "alpha": .84, "calls": 342,
            "look": "eq=contrast=1.08:gamma=1.04:saturation=1.02", "say": {"announcer": (255, 253, 247), "commentator": (255, 214, 140)}},
    "wvc": {"panel": (255, 246, 230), "ink": (40, 31, 27), "soft": (110, 105, 99), "accent": (228, 88, 20), "second": (30, 110, 130), "head": SERIF, "weight": 900, "lab": "一撃の科学", "lab_en": "IMPACT SCIENCE", "org": "WVC", "alpha": .86, "calls": 216,
            "look": "eq=contrast=1.05:gamma=1.05:saturation=1.08", "say": {"announcer": (255, 253, 247), "commentator": (255, 206, 120)}},
    "ivf": {"panel": (18, 19, 21), "ink": (224, 216, 201), "soft": (164, 162, 154), "accent": (226, 150, 92), "second": (133, 190, 160), "head": SANS, "weight": 800, "lab": "データルーム", "lab_en": "FIGHT DATA ROOM", "org": "IVF", "alpha": .86, "calls": 190,
            "look": "eq=contrast=1.05:gamma=1.05:saturation=1.05", "say": {"announcer": (248, 245, 238), "commentator": (240, 196, 152)}},
    "vkf": {"panel": (246, 243, 234), "ink": (34, 36, 44), "soft": (112, 110, 106), "accent": (178, 48, 34), "second": (26, 84, 150), "head": SERIF, "weight": 900, "lab": "一本の検証", "lab_en": "", "org": "VKF", "alpha": .93, "calls": 540,
            "look": "eq=contrast=1.04:gamma=.98:saturation=.92", "say": {"announcer": (255, 255, 255), "commentator": (255, 232, 170)}},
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


# ---- 生の区間 ----
def bar(f, x, y, w, h, v, color, back, alpha=1.0, right=False):
    box(f, x, y, x + w, y + h, back, .55 * alpha)
    v = max(0.0, min(1.0, v))
    box(f, *((x + w * (1 - v), y, x + w, y + h) if right else (x, y, x + w * v, y + h)), color, alpha)


_dots = {}


def _dot(r, color):
    if (r, color) not in _dots:
        im = Image.new("RGBA", (8 * r + 16,) * 2, color + (0,))
        ImageDraw.Draw(im).ellipse((8, 8, 8 * r + 8, 8 * r + 8), fill=color + (255,))
        _dots[r, color] = np.asarray(im.resize((2 * r + 4,) * 2, Image.LANCZOS))
    return _dots[r, color]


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


@skinned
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
            w = 430
            x0 = 48 if side < 0 else W - 48 - w
            edge = x0 + w if side < 0 else x0
            hi = TV.STYLE[th["org"].lower()]["hi"]
            if x == x:
                bend = edge + (50 if side < 0 else -50)
                lines(f, [(edge, y + 28), (bend, y + 28), (bend + (x - bend) * k, y + 28 + (py - y - 28) * k)], (10, 10, 12), 9, .9)
                lines(f, [(edge, y + 28), (bend, y + 28), (bend + (x - bend) * k, y + 28 + (py - y - 28) * k)], hi, 5, 1)
                blend(f, ring(18, hi, 6), x, py, k, "mm")
            TV.plate(f, x0, y, x0 + w, y + 58, TV.STYLE[th["org"].lower()]["main"], k)
            TV.put(f, head, 34, x0 + w / 2, y + 29, "mm", k, TV.PLAIN, most=w - 24)
            TV.plate(f, x0, y + 58, x0 + w, y + 104, (250, 250, 252), .96 * k, shine=0, low=(216, 218, 226))
            TV.put(f, note, 29, x0 + w / 2, y + 81, "mm", k, TV.PLAIN, fill=(24, 24, 28), most=w - 24)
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
            box(f, x0 - 74, y0 - 30, x1 + 190, y1 + 40, th["panel"], th["alpha"] * k)
        if title and hasattr(of(th["org"].lower()), "GRAPH"):
            of(th["org"].lower()).GRAPH["title"](f, title, x0 - 74, x1 + 190, y0 - 60, k)
        elif title:
            TV.plate(f, x0 - 74, y0 - 90, x1 + 190, y0 - 30, TV.STYLE[th["org"].lower()]["main"], k)
            TV.put(f, title, 36, (x0 + x1) / 2 + 58, y0 - 60, "mm", k, TV.STYLE[th["org"].lower()]["face"])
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
        ends = [-1e9]  # 前に出した札の右端（段ごと）。重なる札は下の段へ
        for at, note in sorted(marks):
            if at <= now and a <= at <= z:
                q = ease((now - at) / max(1e-3, (z - a) * .03))
                box(f, X(at) - 1.5, y0 - 8, X(at) + 1.5, y1, th["accent"], .8 * q)
                p = text(note, 22, th["ink"], SANS, 700)
                right = X(at) + p.shape[1] + 12 > x1 + 180
                left = X(at) - 6 - p.shape[1] if right else X(at) + 6
                row = next((n for n, end in enumerate(ends) if left > end + 8), len(ends))
                ends[row:row + 1] = [left + p.shape[1]]
                blend(f, p, left, y1 + 26 + 28 * row, q, "lm")
        if n > 1 and now < z:
            box(f, X(now) - 1, y0, X(now) + 1, y1, th["ink"], .5 * k)
    return over


@skinned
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
    out, name = [], {"木の刀": "木刀"}.get(name, name)  # 語りと画面での呼び名（fight.WEAPONS）
    for p in os.listdir(folder):
        d = json.load(open(f"{folder}/{p}", encoding="utf-8-sig"))
        if d.get("name", "").split("（")[0] != name.split("（")[0]:  # 「大鋸（のこ）」のように読みの付いた名がある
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


def short(fight, topic, i):
    """線の図の印の一言。"""
    src = next((q for q in topic["sources"] if abs(q["t"] - topic["opened"][i][0]) < 1), None)
    if src:
        return src["name"] + "の傷"
    return "胴への当たり"
