"""テレビ中継の画面: 塗りの太いテロップ、時計、両選手の顔の窓、LIVE と REPLAY の札、場面の変わり目の全画面のワイプ、対戦カード、結果。

look.py が解析の図（通り道・線の図・透視の札）で、こちらは中継の枠。どの関数も (絵, 区間の中の秒, 区間の長さ) に描く。値は記録からだけ取る。
"""
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from edit import FPS, H, W, Image, ImageDraw, blend, box, decode, dim, ease  # noqa: E402, F401
from PIL import ImageFont  # noqa: E402
import english as EN  # noqa: E402
from skins import of, skinned  # noqa: E402

REPO = os.path.abspath(os.path.dirname(os.path.abspath(__file__)) + "/../../..")
FONTS = "C:/Windows/Fonts/"
GOTHIC, MINCHO, BRUSH, SPEED, PLAIN, DIGIT = "HGRSGU.TTC", "HGRME.TTC", "HGRGY.TTC", "HGRPP1.TTC", "BIZ-UDGothicB.ttc", "bahnschrift.ttf"
WHITE, BLACK = (255, 255, 255), (12, 12, 14)
CORNER = {"red": (206, 20, 32), "blue": (18, 78, 196)}
# main: 札の地 / deep: 濃い方 / hi: 目立たせる字 / face: 見出しの字体 / slant: 傾き
STYLE = {
    "vfc": {"main": (196, 16, 24), "deep": (24, 22, 24), "hi": (255, 222, 0), "face": GOTHIC, "slant": .2, "clock": "left", "corner": ("赤コーナー", "青コーナー")},
    "wvc": {"main": (245, 122, 56), "deep": (40, 31, 27), "hi": (255, 150, 60), "face": SPEED, "slant": 0, "clock": "middle", "corner": ("赤コーナー", "青コーナー")},
    "ivf": {"main": (183, 130, 89), "deep": (18, 19, 21), "hi": (236, 190, 146), "face": PLAIN, "slant": 0, "clock": "left", "corner": ("赤コーナー", "青コーナー")},
    "vkf": {"main": (26, 44, 104), "deep": (18, 26, 58), "hi": (255, 226, 120), "face": MINCHO, "slant": 0, "clock": "middle", "corner": ("赤方", "白方")},
}
_fonts, _patches = {}, {}


def font(face, size):
    if (face, size) not in _fonts:
        f = ImageFont.truetype(FONTS + face, size, index=1 if face.startswith("HG") else 0)
        if face == DIGIT:
            f.set_variation_by_axes([700, 100])
        _fonts[face, size] = f
    return _fonts[face, size]


def letters(s, size, face=GOTHIC, fill=WHITE, stroke=0, edge=BLACK, shadow=0, slant=0.0, low=None):
    """太い字の板。low があれば、下へ行くほどその色になる。slant は右への傾き。"""
    s = EN.screen(s)
    key = (s, size, face, fill, stroke, edge, shadow, slant, low)
    if key in _patches:
        return _patches[key]
    f, m = font(face, size), stroke + shadow + 4
    x0, y0, x1, y1 = f.getbbox(s, stroke_width=stroke)
    asc, desc = f.getmetrics()
    lean = int((asc + desc) * abs(slant)) + 1
    w, h = int(x1 - min(0, x0)) + 2 * m + lean, asc + desc + 2 * m
    im = Image.new("RGBA", (w, h), edge + (0,))
    d = ImageDraw.Draw(im)
    if stroke or shadow:
        if shadow:
            d.text((m + shadow, m + shadow), s, font=f, fill=(0, 0, 0, 170), stroke_width=stroke, stroke_fill=(0, 0, 0, 170))
        d.text((m, m), s, font=f, fill=edge + (255,), stroke_width=stroke, stroke_fill=edge + (255,))
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).text((m, m), s, font=f, fill=255)
    ink = np.empty((h, w, 4), np.uint8)
    k = np.clip((np.arange(h) - m - asc * .25) / (asc * .75), 0, 1)[:, None]
    ink[..., :3] = (np.array(fill) * (1 - k) + np.array(low or fill) * k)[:, None, :]
    ink[..., 3] = 255
    im.paste(Image.fromarray(ink), (0, 0), mask)
    if slant:
        im = im.transform((w, h), Image.AFFINE, (1, slant, -slant * h * .5 - lean / 2 + slant * h * .0, 0, 1, 0), Image.BICUBIC)
    a = np.asarray(im)
    _patches[key] = a
    return a


def center(face, size):
    """字の真ん中と板の真ん中のずれ（字体ごと）。"""
    key = ("mid", face, size)
    if key not in _patches:
        a = letters("回" if face != DIGIT else "0", size, face)[..., 3]
        ys = np.nonzero(a.max(axis=1) > 60)[0]
        _patches[key] = a.shape[0] / 2 - (ys[0] + ys[-1]) / 2
    return _patches[key]


def put(f, s, size, x, y, anchor="lm", alpha=1.0, face=GOTHIC, most=None, **k):
    """字を置き、幅を返す。most を超えるなら字を小さくする。"""
    p = letters(s, size, face, **k)
    while most and p.shape[1] > most + 16 and size > 16:
        size -= 2
        p = letters(s, size, face, **k)
    blend(f, p, x, y + (center(face, size) if anchor[1] == "m" else 0), alpha, anchor)
    return p.shape[1] - 8


def slab(w, h, color, slant=0.0, shine=.22, low=None):
    """塗りの札: 上が明るく下が暗い。slant は両端の傾き。"""
    w, h = max(1, int(w)), max(1, int(h))
    key = ("slab", w, h, color, slant, shine, low)
    if key not in _patches:
        n = 3
        lean = h * slant
        mask = Image.new("L", (w * n, h * n), 0)
        ImageDraw.Draw(mask).polygon([(lean * n, 0), (w * n, 0), ((w - lean) * n, h * n), (0, h * n)], fill=255)
        c, k = np.array(color, np.float32), np.linspace(1, 0, h)[:, None]
        rows = c * (1 - k) * (1 - shine * .6) + (c + (255 - c) * shine) * k if low is None else c * k + np.array(low, np.float32) * (1 - k)
        out = np.empty((h, w, 4), np.uint8)
        out[..., :3] = np.clip(rows, 0, 255)[:, None, :]
        out[..., 3] = np.asarray(mask.resize((w, h), Image.LANCZOS))
        _patches[key] = out
    return _patches[key]


def plate(f, x0, y0, x1, y1, color, alpha=1.0, slant=0.0, **k):
    blend(f, slab(x1 - x0, y1 - y0, color, slant, **k), x0, y0, alpha)


def picture(path, height):
    key = ("pic", path, height)
    if key not in _patches:
        im = Image.open(path).convert("RGBA")
        a = np.asarray(im).copy()
        if a[..., 3].min() == 255:  # 地の黒を抜く
            a[..., 3] = np.clip((a[..., :3].max(axis=2).astype(int) - 10) * 12, 0, 255)
        box_ = Image.fromarray(a).getbbox() if a[..., 3].any() else None
        im = Image.fromarray(a).crop(Image.fromarray(a[..., 3]).getbbox() or box_)
        _patches[key] = np.asarray(im.resize((int(im.width * height / im.height), height), Image.LANCZOS))
    return _patches[key]


LOGOS = {"vfc": f"{REPO}/docs/images/vfc_logo_reference.png", "vkf": f"{REPO}/docs/concept/bokuto/logo.png"}


def logo(org, height):
    """団体のロゴ。絵の無い団体は、太い字の札。"""
    if org in LOGOS and os.path.exists(LOGOS[org]):
        return picture(LOGOS[org], height)
    key = ("logo", org, height)
    if key not in _patches:
        st = STYLE[org]
        t = letters({"vkf": "撲刀"}.get(org, org.upper()), int(height * .8), SPEED if org == "wvc" else st["face"], fill=WHITE, low=st["hi"], stroke=max(2, height // 24), edge=st["deep"])
        w = t.shape[1] + int(height * .5)
        im = Image.fromarray(slab(w, height, st["main"], .16))
        im.alpha_composite(Image.fromarray(t), ((w - t.shape[1]) // 2, max(0, (height - t.shape[0]) // 2)))
        _patches[key] = np.asarray(im)
    return _patches[key]


# ---- 場面の変わり目 ----
WIPE = .5  # 閉じるのにかかる秒（開くのも同じ）


@skinned
def wipe(org, q):
    """全画面のワイプ。q は切り替わりの瞬間からの秒（-WIPE〜WIPE）。色の帯が斜めに走って画面を覆い、真ん中でロゴが出る。"""
    st = STYLE[org]
    cover = st["deep"] if org == "vfc" else st["main"]  # 赤いロゴは、黒の上に出す
    bands = [(st["main"] if org == "vfc" else st["deep"], 0.0), (st["hi"], .07), (cover, .1)]

    def over(f, t, dur):
        u = q(t)
        if not -WIPE < u < WIPE:
            return
        lean, span = 420, W + 420
        full = min(1.0, (WIPE - abs(u)) / WIPE * 1.35)
        if u < 0:  # 左から覆う
            for color, late in bands:
                edge_ = -lean + (span + lean) * ease_io(max(0, (full - late) / (1 - late)))
                sweep(f, None, edge_, color)
        else:  # 右へ抜ける
            for color, late in ((st["hi"], 0.0), (cover, 26.0)):
                edge_ = -lean + (span + lean) * (1 - ease_io(max(0, min(1, full - .14))))
                sweep(f, edge_ + late, None, color)
        if abs(u) < .3:
            p = logo(org, 330)
            blend(f, p, W / 2 + u * 260, H / 2, min(1, (.3 - abs(u)) / .1), "mm")
    return over


def ease_io(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


_ramp = np.linspace(210, -210, H)[:, None]


def sweep(f, left, right, color):
    """斜めの縁までを塗る（left より右、right より左）。"""
    x = np.arange(W)[None, :]
    m = np.ones((H, W), bool)
    if left is not None:
        m &= x > left + _ramp
    if right is not None:
        m &= x < right + _ramp
    f[m] = color


@skinned
def frame(org, q=lambda t: 9.0):
    """リプレイの間の縁取りと、左上の REPLAY の札。"""
    st = STYLE[org]

    def over(f, t, dur):
        n = 12
        for x0, y0, x1, y1 in ((0, 0, W, n), (0, H - n, W, H), (0, 0, n, H), (W - n, 0, W, H)):
            box(f, x0, y0, x1, y1, st["main"])
        plate(f, 44, 40, 334, 112, st["hi"], 1, .2, shine=.35)
        put(f, "REPLAY", 52, 192, 77, "mm", face=SPEED, fill=(20, 20, 22))
    return over


def slow(speed, org="vfc"):
    """リプレイの速さ（REPLAY の札の横）。"""
    if hasattr(of(org), "slow"):
        return of(org).slow(speed)

    def over(f, t, dur):
        put(f, "スロー" if speed > .02 else "静止画", 34, 352, 78, "lm", stroke=5, shadow=2)
    return over


@skinned
def big(org, s, sub="", at=0.0, hold=2.0, y=430, back=True):
    """画面の真ん中の大きなテロップ（第 2 ラウンド、第 1 ラウンド終了）。"""
    st = STYLE[org]

    def over(f, t, dur):
        u = t - at
        if not 0 <= u < hold:
            return
        k = min(1, u / .16, (hold - u) / .2)
        if back:
            w = int(W * ease(u / .22))
            plate(f, W / 2 - w / 2, y - 92, W / 2 + w / 2, y + 92, st["main"], .94 * k, low=st["deep"])
            box(f, W / 2 - w / 2, y - 98, W / 2 + w / 2, y - 91, st["hi"], k)
            box(f, W / 2 - w / 2, y + 91, W / 2 + w / 2, y + 98, st["hi"], k)
        put(f, s, 132, W / 2 + 60 * (1 - ease(u / .25)), y, "mm", k, st["face"], fill=WHITE, stroke=7, edge=st["deep"], shadow=5, slant=st["slant"], most=W - 200)
        if sub:
            put(f, sub, 42, W / 2, y + 140, "mm", k, st["face"], stroke=6, shadow=2)
    return over


# ---- 生の区間 ----
def clock(x):
    x = max(0, x)
    return f"{int(x // 60)}:{int(x % 60):02d}"


@skinned
def live(org, on=True):
    def over(f, t, dur):
        plate(f, W - 196, 40, W - 44, 98, (222, 14, 26), 1, .12)
        put(f, "LIVE", 42, W - 120, 70, "mm", face=SPEED)
    return over


@skinned
def bug(org, label, digits, warn=None, right=False):
    """時計の札（ラウンド・残り時間、休みなら「インターバル」）。label と digits は区間の秒からの関数。"""
    st = STYLE[org]

    def over(f, t, dur):
        a, b = label(t), digits(t)
        lw = 40 + letters(a, 36, st["face"]).shape[1]
        dw = 34 + letters("0:00", 46, DIGIT).shape[1] if b else 0
        p = logo(org, 84 if org == "vfc" else 62)
        if right:  # リプレイの間は、右上に小さく
            x = W - 44 - lw - dw
        elif st["clock"] == "left":
            blend(f, p, 44, 34)
            x = 44 + p.shape[1] + 12
        else:
            x = W / 2 - (lw + dw) / 2
            blend(f, p, 44, 38)
        y0, y1 = 40, 102
        plate(f, x, y0, x + lw, y1, st["main"])
        put(f, a, 36, x + lw / 2, 71, "mm", face=st["face"])
        if b:
            hot = warn and warn(t)
            plate(f, x + lw, y0, x + lw + dw, y1, (222, 14, 26) if hot else WHITE, shine=0 if not hot else .2)
            put(f, b, 46, x + lw + dw / 2, 71, "mm", face=DIGIT, fill=WHITE if hot else (16, 16, 20))
    return over


def small(path, a, look="", size=0):
    """顔の撮り（360x720、上が赤・下が青）を 1 コマずつ。"""
    import subprocess
    size = size or FACE
    vf = ",".join(v for v in (look, f"scale={size}:{size * 2}:flags=area", f"fps={FPS}") if v)
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{a:.4f}", "-i", path, "-vf", vf, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    n = size * size * 6
    try:
        while len(raw := p.stdout.read(n)) == n:
            yield np.frombuffer(raw, np.uint8).reshape(size * 2, size, 3)
    finally:
        p.stdout.close()
        p.kill()
        p.wait()


FACE = 214
BASE = H - 34   # 顔の窓と名札の下端


@skinned
def corners(org, fight, path, now_of, look=""):
    """左下・右下: 選手の顔の窓・名札・意識と血の残り（撲刀は取った一本）。"""
    st, feed = STYLE[org], {}

    def over(f, t, dur):
        if "g" not in feed:
            feed["g"] = small(path, 0, look) if os.path.exists(path) else iter(())
        g = next(feed["g"], None)
        feed["last"] = g if g is not None else feed.get("last")
        now = now_of(t)
        for i, s in enumerate(("red", "blue")):
            white = org == "vkf" and s == "blue"
            color = (238, 236, 228) if white else CORNER[s]
            ink = (24, 24, 28) if white else WHITE
            right = s == "blue"
            x0 = W - 44 - FACE if right else 44
            y1 = BASE - 58
            y0 = y1 - FACE
            box(f, x0 - 5, y0 - 5, x0 + FACE + 5, y1, color)
            if feed["last"] is not None:
                f[y0:y0 + FACE, x0:x0 + FACE] = feed["last"][i * FACE:(i + 1) * FACE]
            nw = 390
            nx = W - 39 - nw if right else 39
            plate(f, nx, y1, nx + nw, BASE, color)
            put(f, fight.names[s], 40, nx + nw - 20 if right else nx + 20, (y1 + BASE) / 2, "rm" if right else "lm", face=st["face"], fill=ink, most=nw - 40)
            gx0, gx1 = (nx, x0 - 5) if right else (x0 + FACE + 5, nx + nw)
            if org == "vkf":
                won = sum(1 for pt, who, _, good in fight.points() if who == s and good and pt <= now)
                for j in range(2):
                    cx = (gx1 - 40 - j * 60) if right else (gx0 + 40 + j * 60)
                    disc_ = dot(22, (214, 26, 36) if s == "red" else (250, 250, 246)) if j < won else dot(22, (70, 74, 90))
                    blend(f, disc_, cx, y1 - 34, 1, "mm")
                continue
            box(f, gx0, y1 - 78, gx1, y1, (14, 14, 18), .82)
            v = fight.mind(s, now)
            for j, (name, value, c) in enumerate((("意識", v["consciousness"], (255, 214, 40)), ("血液", 1 - v["blood_lost"] / .55, (232, 40, 44)))):
                y = y1 - 56 + j * 34
                put(f, name, 22, gx0 + 10, y, "lm", face=PLAIN)
                a, z = gx0 + 62, gx1 - 10
                box(f, a, y - 9, z, y + 9, (64, 64, 72))
                box(f, a, y - 9, a + (z - a) * max(0, min(1, value)), y + 9, c)
    return over


def dot(r, color):
    key = ("dot", r, color)
    if key not in _patches:
        im = Image.new("RGBA", (8 * r + 16,) * 2, color + (0,))
        ImageDraw.Draw(im).ellipse((8, 8, 8 * r + 8, 8 * r + 8), fill=color + (255,), outline=(20, 20, 24, 255), width=8)
        _patches[key] = np.asarray(im.resize((2 * r + 4,) * 2, Image.LANCZOS))
    return _patches[key]


@skinned
def hits(org, rows, now_of):
    """強い当たりだけ: 当てた側の顔の窓の上に、当てた所と速さが飛び出す。rows は [(時刻, 側, 大きい字, 速さ km/h（IVF・WVC の絵では J）か None)]。"""
    st, hold = STYLE[org], 1.5

    def over(f, t, dur):
        now = now_of(t)
        for side in ("red", "blue"):
            mine = [r for r in rows if r[1] == side and 0 <= now - r[0] < hold][-1:]
            for at, _, word, speed in mine:
                u = now - at
                k = min(1, u / .06, (hold - u) / .25)
                right = side == "blue"
                x = W - 44 if right else 44
                y = BASE - 58 - FACE - (64 if speed else 44)
                grow = int(62 * (1 + .5 * max(0, 1 - u / .12)) // 2 * 2)
                put(f, word, grow, x, y - 26, "rm" if right else "lm", k, st["face"], fill=st["hi"], stroke=7, shadow=4, slant=st["slant"])
                if speed:
                    put(f, f"時速{speed}キロ", 36, x, y + 28, "rm" if right else "lm", k, st["face"], stroke=6, shadow=3, slant=st["slant"])
    return over


@skinned
def count(org, fight, now_of, step=1.678):
    """テンカウント: 数え始めの時刻から、1 つずつ大きく。"""
    st = STYLE[org]

    def over(f, t, dur):
        c = counted(fight, now_of(t), step)
        if c:
            n, p = c
            grow = int(300 * (1 + .35 * max(0, 1 - p * 5)) // 4 * 4)
            put(f, str(n), grow, W / 2, 400, "mm", 1 if p < .8 else (1 - p) / .2, SPEED, fill=st["hi"], low=(255, 150, 0), stroke=12, shadow=8)
    return over


def counted(fight, now, step=1.678):
    """今の数（数, その数になってからの割合）。数えていなければ None。VFC は意識を失って倒れている間だけ数える。"""
    for d in fight.b.downs:
        if not d["t"] <= now < (d["up"] or fight.end + .3):
            continue
        if fight.counted:
            since = d["t"]
        else:
            v = fight.vitals[d["who"]]
            if v.at(now)["consciousness"] > .02:
                continue
            out = [i for i in range(v.index(d["t"]), v.index(now) + 1) if v.v["consciousness"][i] > .02 or v.v["state"][i] not in ("Down", "Dead", "KnockedOut", "Fallen")]
            since = float(v.t[out[-1]]) if out else d["t"]
        passed = sum(max(0.0, min(now, z) - max(since, a)) for a, z in fight.rounds)  # 休みの間は数えない
        if 1 <= passed / step < 11:
            return int(passed / step), passed / step % 1
    return None


@skinned
def third(org, head, main, note="", start=.3, side="left", y=None):
    """下の帯のテロップ: 色の札の見出し + 白地に太い字。"""
    st = STYLE[org]

    def over(f, t, dur):
        k = ease((t - start) / .25)
        if k <= 0:
            return
        y0 = y if y is not None else 806
        hw = letters(head, 40, st["face"]).shape[1] + 44
        big_ = letters(main, 50, st["face"]).shape[1]
        nw = letters(note, 30, PLAIN).shape[1] + 16 if note else 0
        w = min(W - 120 - hw, big_ + nw + 56)
        x = 60 - 80 * (1 - k)
        plate(f, x, y0, x + hw, y0 + 78, st["main"], k)
        put(f, head, 40, x + hw / 2, y0 + 39, "mm", k, st["face"])
        plate(f, x + hw, y0, x + hw + w, y0 + 78, WHITE, .97 * k, shine=0, low=(222, 224, 230))
        a = put(f, main, 50, x + hw + 22, y0 + 39, "lm", k, st["face"], fill=(18, 18, 22), most=w - nw - 40)
        if note:
            put(f, note, 30, x + hw + 38 + a, y0 + 43, "lm", k, PLAIN, fill=(96, 20, 26) if org == "vfc" else st["main"], most=w - a - 50)
    return over


@skinned
def meter(org, rows, start=0.2):
    """計った数の札（右側）: [(見出し, 値, 単位)]。"""
    st = STYLE[org]

    def over(f, t, dur):
        for i, (head, value, unit) in enumerate(rows):
            k = ease((t - start - i * .35) / .22)
            if k <= 0:
                continue
            x1, y0 = W - 60 + 90 * (1 - k), 250 + i * 190
            x0 = x1 - 400
            plate(f, x0, y0, x1, y0 + 52, st["main"], k)
            put(f, head, 32, (x0 + x1) / 2, y0 + 26, "mm", k, st["face"])
            plate(f, x0, y0 + 52, x1, y0 + 164, (18, 18, 22), .9 * k, shine=.1)
            s = value if isinstance(value, str) else f"{value * ease((t - start - i * .35) / .5):.{0 if float(value).is_integer() else 1}f}"
            a = letters(s, 96, SPEED).shape[1]
            b = letters(unit, 40, st["face"]).shape[1]
            put(f, s, 96, (x0 + x1) / 2 - b / 2, y0 + 108, "mm", k, SPEED, fill=st["hi"])
            put(f, unit, 40, (x0 + x1) / 2 - b / 2 + a / 2 + 4, y0 + 124, "lm", k, st["face"])
    return over


def split_line(s, width, room):
    """幅 room を超える字幕を、句読点か助詞の後で 2 行に分ける。"""
    if width(s) <= room:
        return [s]
    cut = min((i + 1 for i in range(4, len(s) - 3)), key=lambda i: abs(i - len(s) / 2) - (6 if s[i - 1] in "、。！？" else 2 if s[i - 1] in "はがをにでもと" else 0))
    return [s[:cut], s[cut:]]


@skinned
def subtitle(org, colors):
    """字幕: 縁取りの字だけ。長ければ 2 行にする。"""
    def draw(f, row, alpha):
        s, who = row
        room, size = 1000, 44
        lines = split_line(s, lambda q: letters(q, size, PLAIN).shape[1], room)
        for i, line in enumerate(lines):
            put(f, line, size, W / 2, H - 62 - (len(lines) - 1 - i) * 60, "mm", alpha, PLAIN, most=room, fill=colors.get(who, WHITE), stroke=6, shadow=3)
    return draw


# ---- 対戦カード・紹介・結果 ----
@skinned
def ground(org):
    """図だけの画面の地: 団体の色の斜めの段。"""
    key = ("ground", org)
    if key not in _patches:
        st = STYLE[org]
        g = np.empty((H, W, 3), np.float32)
        g[:] = np.array(st["deep"]) + (np.array(st["main"], np.float32) * .55 - np.array(st["deep"])) * np.linspace(0, 1, H)[:, None, None]
        x = np.arange(W)[None, :] + np.linspace(300, 0, H)[:, None]
        g *= (1 + .10 * ((x % 480) < 240) + .06 * ((x % 180) < 60))[..., None]
        _patches[key] = np.clip(g, 0, 255).astype(np.uint8)
    return _patches[key]


def screen(org, draw):
    def make(f, t, dur):
        f[:] = ground(org)
        draw(f, t, dur)
    return make


@skinned
def versus(org, fight, label, faces, look=""):
    """対戦カード: 左右に両選手の顔、真ん中に VS。faces は顔の撮り。"""
    st, shot = STYLE[org], {}

    def draw(f, t, dur):
        if not shot:
            g = next(decode_raw(faces, 1.0, look), None)
            for i, s in enumerate(("red", "blue")):
                im = Image.fromarray(g[i * 360:(i + 1) * 360]) if g is not None else Image.new("RGB", (360, 360))
                shot[s] = np.asarray(im.resize((760, 760), Image.LANCZOS))
        k = ease(t / .35)
        for s, d in (("red", -1), ("blue", 1)):
            white = org == "vkf" and s == "blue"
            c = (226, 224, 216) if white else CORNER[s]
            x0 = int((0 if d < 0 else W / 2) + d * W / 2 * (1 - k))
            plate(f, x0, 150, x0 + W / 2, 880, c, low=tuple(int(v * .35) for v in c))
            px = x0 + (60 if d < 0 else W // 2 - 60 - 760)
            a, b = max(0, px), min(W, px + 760)
            if b > a:
                f[150:880, a:b] = shot[s][15:745, a - px:b - px]
            plate(f, x0, 712, x0 + W / 2, 880, c, .95, low=tuple(int(v * .55) for v in c))
            p = fight.people[s]
            ink = (24, 24, 28) if white else WHITE
            put(f, p["name"], 84, x0 + W / 4, 772, "mm", 1, st["face"], fill=ink, stroke=0 if white else 5, most=W / 2 - 80)
            put(f, "　".join(v for v in (p["country"], p["gear"] if fight.b.armed and org != "vkf" else "", record(p)) if v), 36, x0 + W / 4, 846, "mm", 1, PLAIN, fill=ink, most=W / 2 - 60)
        q = ease((t - .35) / .2)
        put(f, "VS" if org != "vkf" else "対", 200, W / 2, 440, "mm", q, SPEED if org != "vkf" else MINCHO, fill=st["hi"], low=(255, 140, 0) if org != "vkf" else None, stroke=14, shadow=8)
        put(f, label, 64, W / 2, 84, "mm", k, st["face"], stroke=6, shadow=3)
        blend(f, logo(org, 96), 60, 28, k)
    return draw


def decode_raw(path, at, look):
    """2 人の顔を縦に並べた 1 コマ。path を (道, (赤の秒, 白の秒)) にすれば、顔ごとに別の時刻から取る。"""
    import subprocess
    if isinstance(path, tuple):
        two = [next(decode_raw(path[0], t, look), None) for t in path[1]]
        if all(g is not None for g in two):
            yield np.concatenate([two[0][:360], two[1][360:]])
        return
    vf = ["-vf", look] if look else []
    raw = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{at:.3f}", "-i", path, *vf, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True).stdout
    if len(raw) >= 360 * 720 * 3:
        yield np.frombuffer(raw[:360 * 720 * 3], np.uint8).reshape(720, 360, 3)


def record(p):
    return f"{p['wins']}勝{p['losses']}敗（{p['kos']}KO）" if p["wins"] is not None else ""


@skinned
def entrance(org, fight, side):
    """入場の紹介: 下いっぱいの名前の帯。"""
    st = STYLE[org]
    p = fight.people[side]

    def over(f, t, dur):
        k = ease((t - .15) / .3)
        white = org == "vkf" and side == "blue"
        c = (232, 230, 222) if white else CORNER[side]
        ink = (24, 24, 28) if white else WHITE
        x = -W * (1 - k)
        plate(f, x, 730, x + W, 856, c, low=tuple(int(v * .6) for v in c))
        a = put(f, st["corner"][side == "blue"], 38, x + 70, 793, "lm", k, st["face"], fill=st["hi"] if not white else (120, 84, 0))
        put(f, p["name"], 88, x + 110 + a, 793, "lm", k, st["face"], fill=ink, stroke=0 if white else 5, most=W - 260 - a)
        q = ease((t - .4) / .3)
        plate(f, x, 856, x + W, 916, (16, 16, 20), .92 * q, shine=.08)
        put(f, "　　".join(v for v in (p["country"], f"{p['age']}歳" if p["age"] else "", f"身長 {p['heightCm']}cm", f"体重 {p['weightKg']}kg", record(p)) if v), 36, 70, 886, "lm", q, PLAIN, most=W - 140)
    return over


@skinned
def weapon(org, fight, side, drawing, start=1.4):
    """使う武器の札（空いた側の上）。"""
    st, p, w = STYLE[org], fight.people[side], fight.people[side]["weapon"]

    def over(f, t, dur):
        k = ease((t - start) / .3)
        if not w or k <= 0:
            return
        x0 = 70 if side == "blue" else W - 870
        y0 = 170
        plate(f, x0, y0, x0 + 800, y0 + 76, st["main"], k)
        put(f, p["gear"], 50, x0 + 30, y0 + 38, "lm", k, st["face"])
        put(f, f"{w['massKg']:.1f}kg", 50, x0 + 770, y0 + 38, "rm", k, st["face"], fill=st["hi"])
        plate(f, x0, y0 + 76, x0 + 800, y0 + 330, (238, 238, 240), .94 * k, shine=0, low=(206, 208, 214))
        d = drawing(p["gear"], 740, 180)
        if d:
            im, s, left, mid, grip = d
            blend(f, im, x0 + 30, y0 + 92, k)
        put(f, f"長さ {w['lengthM'] * 100:.0f}cm", 34, x0 + 400, y0 + 298, "mm", k, PLAIN, fill=(24, 24, 28))
    return over


@skinned
def verdict(org, fight, how, detail):
    st = STYLE[org]

    def over(f, t, dur):
        k, q = min(1, t / .1), ease((t - .9) / .3)
        grow = int(300 * (1 + .6 * max(0, 1 - t / .18)) // 4 * 4) if len(how) <= 4 else int(180 * (1 + .6 * max(0, 1 - t / .18)) // 4 * 4)
        put(f, how, grow, W / 2, 380, "mm", k, SPEED if org != "vkf" else MINCHO, fill=st["hi"], low=(255, 120, 0) if org != "vkf" else None, stroke=14, shadow=10, most=W - 200)
        s = fight.winner
        white = org == "vkf" and s == "blue"
        c = (232, 230, 222) if white else CORNER.get(s, st["deep"])
        w = W * q
        plate(f, W / 2 - w / 2, 640, W / 2 + w / 2 + 1, 780, c, q, low=tuple(int(v * .6) for v in c))
        put(f, f"勝者　{fight.people[s]['name']}" if s else "引き分け", 88, W / 2, 710, "mm", q, st["face"], fill=(24, 24, 28) if white else WHITE, stroke=0 if white else 5, most=W - 160)
        put(f, detail, 44, W / 2, 826, "mm", q, st["face"], stroke=6, shadow=3)
    return over


@skinned
def stats(org, fight, rows):
    """試合データ: rows は [(見出し, 赤, 青, 単位)]。"""
    st = STYLE[org]

    def draw(f, t, dur):
        put(f, "試合データ", 68, W / 2, 92, "mm", 1, st["face"], stroke=6, shadow=3)
        for s, d in (("red", -1), ("blue", 1)):
            white = org == "vkf" and s == "blue"
            c = (232, 230, 222) if white else CORNER[s]
            x0 = 120 if d < 0 else W / 2 + 10
            plate(f, x0, 160, x0 + W / 2 - 130, 262, c)
            put(f, fight.names[s] + ("　勝ち" if fight.winner == s else ""), 58, x0 + (W / 2 - 130) / 2, 211, "mm", 1, st["face"], fill=(24, 24, 28) if white else WHITE, most=W / 2 - 180)
        gap = min(112, 640 / max(1, len(rows)))
        for i, (label, a, b, unit) in enumerate(rows):
            k = ease((t - .3 - i * .18) / .25)
            y = 276 + i * gap
            box(f, 120, y, W - 120, y + gap - 8, (250, 250, 252), .95 * k)
            box(f, W / 2 - 260, y, W / 2 + 260, y + gap - 8, st["deep"], k)
            put(f, label, 38, W / 2, y + gap / 2 - 4, "mm", k, st["face"], most=490)
            for v, s, x in ((a, "red", 390), (b, "blue", W - 390)):
                n = (f"{v:.0f}" if unit != "L" else f"{v:.1f}") + unit
                best = v == max(a, b) and a != b
                put(f, n, 62 if best else 52, x, y + gap / 2 - 4, "mm", k, SPEED, fill=CORNER[s] if best else (70, 70, 78))
    return draw


@skinned
def bill(org, title, rows, upto=None):
    """対戦カードの一覧。rows は [(番号の呼び名, 赤, 青, 一言, 結果か None)]。"""
    st = STYLE[org]

    def draw(f, t, dur):
        blend(f, logo(org, 110), 90, 40)
        put(f, title, 66, W / 2 + 60, 96, "mm", 1, st["face"], stroke=6, shadow=3, most=1300)
        gap = min(132, 720 / len(rows))
        for i, (label, a, b, note, result) in enumerate(rows):
            k = ease((t - .25 - i * .16) / .25)
            al = k * (1 if upto is None or i == upto else .4)
            y = 180 + i * gap
            x = 90 - 160 * (1 - k)
            h = gap - 12
            plate(f, x, y, x + 230, y + h, st["main"], al)
            put(f, label.replace(" ", ""), 34, x + 115, y + h / 2, "mm", al, st["face"], most=214)
            plate(f, x + 230, y, W - 90, y + h, (250, 250, 252), .96 * al, shine=0, low=(216, 218, 226))
            box(f, x + 230, y, x + 244, y + h, CORNER["red"], al)
            box(f, W - 104, y, W - 90, y + h, CORNER["blue"] if org != "vkf" else (200, 198, 190), al)
            mid = 960 if not result else 830
            top = y + h * (.40 if note else .5)
            put(f, a, 48, mid - 60, top, "rm", al, st["face"], fill=(20, 20, 24), most=440)
            put(f, "×", 36, mid, top, "mm", al, st["face"], fill=(140, 20, 28))
            put(f, b, 48, mid + 60, top, "lm", al, st["face"], fill=(20, 20, 24), most=440)
            if note:
                put(f, note, 25, mid, y + h * .80, "mm", al, PLAIN, fill=(92, 92, 102), most=700)
            if result:
                put(f, result, 34, W - 130, y + h / 2, "rm", al, st["face"], fill=(180, 16, 26), most=430)
    return draw


@skinned
def title(org, lead, name, note):
    st = STYLE[org]

    def draw(f, t, dur):
        k = ease(t / .3)
        p = logo(org, 420)
        blend(f, p, W / 2, 330, k, "mm")
        y = 690
        w = W * ease((t - .25) / .25)
        plate(f, W / 2 - w / 2, y - 84, W / 2 + w / 2 + 1, y + 84, st["main"], low=st["deep"])
        q = ease((t - .4) / .25)
        put(f, name, 104, W / 2, y, "mm", q, st["face"], stroke=6, edge=st["deep"], shadow=4, slant=st["slant"], most=W - 240)
        put(f, lead, 46, W / 2, 566, "mm", q, st["face"], fill=st["hi"], stroke=5, shadow=2)
        put(f, note, 42, W / 2, 830, "mm", q, st["face"], stroke=5, shadow=2, most=W - 200)
    return draw
