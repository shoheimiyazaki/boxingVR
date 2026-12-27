"""団体の画面が共通に使う描き方: 縁を重ねた太い字、横に縮めた長体、顔の窓の読み出し。団体の色と形はここに置かない。"""
import os
import re

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import english as EN
import tv as TV
from edit import H, W, blend

_cache = {}
LATIN = {}  # 英語の画面で、日本語の書体の代わりに使う書体 {書体: 書体}（団体の側が足す）
FONTS = "C:/Windows/Fonts/"


def font(face, size):
    """face は (ファイル, 番号, 可変書体の軸の値 か None)。"""
    if (face, size) not in _cache:
        f = ImageFont.truetype(FONTS + face[0], size, index=face[1])
        if face[2]:
            f.set_variation_by_axes(list(face[2]))
        _cache[face, size] = f
    return _cache[face, size]


def middle(face, size):
    """字の真ん中の高さ（漢字の無い数字の書体は 0 で測る）。"""
    if ("mid", face, size) not in _cache:
        b = font(face, size).getbbox("0" if "bahn" in face[0] else "H" if face in LATIN.values() else "国")
        _cache["mid", face, size] = (b[1] + b[3]) / 2
    return _cache["mid", face, size]


def glyphs(s, size, face, color, edges=(), squeeze=1.0, track=0.0):
    """字の板。左右は字のきわまで、上下は字の真ん中が板の真ん中。edges は内から (太さ, 色)。"""
    s = EN.screen(s)
    if EN.on and s.isascii():
        face = LATIN.get(face, face)
    key = (s, size, face, color, edges, squeeze, track)
    if key in _cache:
        return _cache[key]
    f, grow = font(face, size), sum(w for w, _ in edges)
    m = grow + 6
    xs, x = [], float(m)
    for i, c in enumerate(s):
        xs.append(x)
        x += (f.getlength(s[i:i + 2]) - f.getlength(s[i + 1]) if i + 1 < len(s) else f.getlength(c)) + track * size
    w, half = int(x) + m + size // 4, int(size * .75) + m
    im = Image.new("RGBA", (w, 2 * half), (edges[-1][1] if edges else color) + (0,))
    d, y = ImageDraw.Draw(im), half - middle(face, size)
    layers, out = [], grow
    for width, edge in reversed(edges):
        layers.append((out, edge))
        out -= width
    for stroke, c in layers + [(0, color)]:
        for ch, cx in zip(s, xs):
            d.text((cx, y), ch, font=f, fill=c + (255,), stroke_width=stroke, stroke_fill=c + (255,))
    b = im.getbbox() or (0, 0, 1, 1)
    im = im.crop((b[0], 0, b[2], 2 * half))
    if squeeze != 1:
        im = im.resize((max(1, round(im.width * squeeze)), im.height), Image.LANCZOS)
    _cache[key] = np.asarray(im)
    return _cache[key]


def put(f, s, size, face, x, y, anchor="mm", color=(255, 255, 255), alpha=1.0, edges=(), squeeze=1.0, track=0.0, most=None, tight=.8):
    """字を置き、幅を返す。most を超えるなら、まず横に縮め（元の幅の tight 倍まで）、まだ超えるなら小さくする。"""
    if not s or alpha <= 0:
        return 0
    size = int(size)
    p = glyphs(s, size, face, color, edges, squeeze, track)
    if most and p.shape[1] > most:
        k = most / p.shape[1]
        if k < tight:
            size = max(14, int(size * k / tight))
        p = glyphs(s, size, face, color, edges, round(squeeze * max(k, tight), 3), track)
    blend(f, p, x, y, alpha, anchor)
    return p.shape[1]


def width(s, size, face, edges=(), squeeze=1.0, track=0.0):
    return glyphs(s, int(size), face, (0, 0, 0), edges, squeeze, track).shape[1]


def pop(x):
    """少し行き過ぎて収まる大きさ（0〜1 の間）。"""
    e = lambda q: 1 - (1 - min(1, max(0, q))) ** 3
    return .88 + .16 * e(x / .7) if x <= .7 else 1.04 - .04 * e((x - .7) / .3)


def flat(f, color):
    """字幕の後ろが、その色の一面の地か。"""
    return all(tuple(f[y, x]) == color for y in (H - 160, H - 40) for x in (420, W // 2, W - 420))


def halves(name):
    """長い名を、区切りで 2 行に。"""
    cuts = [i for i, c in enumerate(name) if c in "・ 　"]
    if not cuts:
        return [name]
    i = min(cuts, key=lambda c: abs(c - len(name) / 2))
    return [name[:i], name[i + 1:]]


def parts(label):
    """「第2ラウンド終了」→ ("2", "終了")。ラウンドの札でなければ None。"""
    m = re.match(r"第\s*(\d+)\s*ラウンド(.*)", label)
    return m and (m[1], m[2])


def feed(path, look, size):
    """顔の撮りを 1 コマずつ返す関数。尽きたら最後の絵のまま。"""
    now = {}

    def step():
        if "g" not in now:
            now["g"] = TV.small(path, 0, look, size) if os.path.exists(path) else iter(())
        g = next(now["g"], None)
        now["last"] = g if g is not None else now.get("last")
        return now["last"]
    return step


def portraits(faces, look, size):
    """対戦の画面の、両選手の顔。"""
    g = next(TV.decode_raw(faces, 1.0, look), None)
    return {s: np.asarray((Image.fromarray(g[i * 360:(i + 1) * 360]) if g is not None else Image.new("RGB", (360, 360))).resize((size, size), Image.LANCZOS)) for i, s in enumerate(("red", "blue"))}


def about(p):
    return "　".join(v for v in (p["country"], f"{p['age']}歳" if p["age"] else "", f"身長 {p['heightCm']}cm", f"体重 {p['weightKg']}kg", TV.record(p)) if v)


def leader(f, th, cam, i, point, edge, y, bend, k, under, over_, color):
    """札から傷までの線と、傷の印。"""
    import look as L
    x, py = cam.see(i, [point(float(cam.t[min(i, len(cam.t) - 1)])) if callable(point) else point])[0]
    if x != x:
        return
    path = [(edge, y), (edge + bend, y), (edge + bend + (x - edge - bend) * k, y + (py - y) * k)]
    L.lines(f, path, under, 10, .95)
    L.lines(f, path, over_, 5, 1)
    blend(f, L.ring(16, color, 6), x, py, k, "mm")
