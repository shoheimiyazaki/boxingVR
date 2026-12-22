"""会場の飾りのうち、素材集に無い物（電車・駅名標・プレスの頭など）を、マスで直接組んで .vox にする。

  py -3 tools/stage-assets/make_props.py [--only name,...] [--sheet out.png]

どれもこの場で形を書いた自作（字は手元のフォントで描いてマスへ落とす）。座標は (x, y, z)、Y が上、+Z が前、マス単位。
"""
import argparse, pathlib, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from voxelize import FIRST_GLOW, FIRST_METAL, TARGET, picture, write_vox  # noqa: E402


class Prop:
    """マスの立体と色。色は名前で登録し、kind（matte・metal・glow）で番号の範囲が決まる。"""

    def __init__(self, name, cell, size):
        self.name, self.cell = name, cell
        self.grid = np.zeros(size, np.uint8)
        self.palette = np.zeros((256, 3))
        self.next = {'matte': 1, 'metal': FIRST_METAL, 'glow': FIRST_GLOW}

    def colour(self, rgb, kind='matte'):
        index = self.next[kind]
        self.next[kind] += 1
        self.palette[index] = rgb
        return index

    def box(self, a, b, colour):
        """[a, b) を塗る（はみ出しは切る）。"""
        s = tuple(slice(max(0, int(lo)), max(0, int(hi))) for lo, hi in zip(a, b))
        self.grid[s] = colour

    def where(self, test, colour, only=None):
        x, y, z = np.indices(self.grid.shape)
        mask = test(x + 0.5, y + 0.5, z + 0.5)
        if only is not None:
            mask &= np.isin(self.grid, only)
        self.grid[mask] = colour

    def cylinder(self, axis, centre, radius, lo, hi, colour, inner=0.0):
        u, v = [i for i in range(3) if i != axis]
        def test(*p):
            r = np.hypot(p[u] - centre[0], p[v] - centre[1])
            return (r <= radius) & (r >= inner) & (p[axis] >= lo) & (p[axis] < hi)
        self.where(test, colour)

    def text(self, words, at, height, colour, font='msgothic.ttc', depth=1, mirror=False):
        """前（+Z の面）に字を描く。at = (左端 x, 下端 y, z)。"""
        face = ImageFont.truetype(f'C:/Windows/Fonts/{font}', height)
        x0, y0, x1, y1 = face.getbbox(words)
        image = Image.new('L', (x1 - x0, y1 - y0))
        ImageDraw.Draw(image).text((-x0, -y0), words, fill=255, font=face)
        ink = np.asarray(image) > 110
        for row, column in zip(*np.nonzero(ink)):
            x, y = at[0] + column, at[1] + ink.shape[0] - 1 - row
            if 0 <= x < self.grid.shape[0] and 0 <= y < self.grid.shape[1]:
                self.grid[x, y, at[2]:at[2] + depth] = colour
        return ink.shape[1]


def noise(shape, seed):
    return np.random.default_rng(seed).random(shape)


def train(name, cab):
    """通勤電車 1 両（10 m × 3.65 m × 2.8 m）。長さは X、先頭は +X。窓の中は灯りと乗客の影。"""
    L, H, W = 200, 73, 56
    p = Prop(name, 0.05, (L, H, W))
    silver = p.colour((0.72, 0.74, 0.78), 'metal')
    silver2 = p.colour((0.62, 0.64, 0.69), 'metal')
    roof = p.colour((0.42, 0.44, 0.49))
    dark = p.colour((0.09, 0.09, 0.11))
    grey = p.colour((0.27, 0.28, 0.31))
    steel = p.colour((0.45, 0.42, 0.40), 'metal')
    blue = p.colour((0.05, 0.20, 0.72))
    frame = p.colour((0.16, 0.17, 0.20))
    people = p.colour((0.20, 0.11, 0.07))
    glass = p.colour((0.04, 0.05, 0.08))
    red = p.colour((0.75, 0.08, 0.06))
    warm = p.colour((1.0, 0.72, 0.36), 'glow')
    dim = p.colour((0.80, 0.46, 0.18), 'glow')
    lamp = p.colour((1.0, 0.97, 0.88), 'glow')
    sign = p.colour((1.0, 0.55, 0.12), 'glow')
    floor, top = 14, 62
    # 車体（角を落とした箱）
    p.box((0, floor, 1), (L, top, W - 1), silver)
    p.box((0, top, 3), (L, top + 2, W - 3), roof)
    p.box((0, top + 2, 7), (L, top + 3, W - 7), roof)
    p.box((0, floor, 0), (L, top - 3, 1), silver2)
    p.box((0, floor, W - 1), (L, top - 3, W), silver2)
    body = [silver, silver2, roof]
    for side in (0, W - 1):
        inner = 1 if side == 0 else W - 2
        def paint(x0, y0, x1, y1, colour, deep=False):
            z0, z1 = (0, 2) if side == 0 else (W - 2, W)
            if deep:  # 奥まった所: 外の 1 マスを抜いて、その内側を塗る
                p.box((x0, y0, side), (x1, y1, side + 1), 0)
                p.box((x0, y0, inner), (x1, y1, inner + 1), colour)
            else:
                p.box((x0, y0, z0), (x1, y1, z1), colour)
        paint(0, 25, L, 30, blue)
        paint(0, 31, L, 32, blue)
        paint(0, 57, L, 58, blue)
        rng = np.random.default_rng(11 if cab else 23)
        doors = [18, 78, 138] if cab else [16, 78, 140, ]
        ends = 172 if cab else 192
        for d in doors:
            paint(d, floor + 1, d + 26, 55, frame)
            for k in (1, 14):
                paint(d + k, floor + 2, d + k + 11, 54, silver)
                paint(d + k, 25, d + k + 11, 30, blue)
                paint(d + k + 2, 33, d + k + 9, 50, warm, True)
        for a, b in zip([d + 30 for d in [doors[0] - 60] + doors], [d - 4 for d in doors] + [ends]):
            a = max(a, 4)
            if b - a < 10:
                continue
            paint(a, 34, b, 53, frame)
            for x0 in range(a + 1, b - 6, 15):
                x1 = min(x0 + 14, b - 1)
                paint(x0, 35, x1, 52, warm, True)
                z = inner
                p.box((x0, 49, z), (x1, 52, z + 1), dim)  # 荷物棚の陰
                if rng.random() < 0.75:  # 座った・立った人の影
                    c = int(rng.integers(x0 + 3, max(x0 + 4, x1 - 4)))
                    h = int(rng.integers(38, 45))
                    p.box((c - 3, 35, z), (c + 4, h - 3, z + 1), people)
                    p.box((c - 2, h - 3, z), (c + 2, h + 2, z + 1), people)
        for x in range(0, L, 50):  # 外板の継ぎ目
            p.box((x, floor, side), (x + 1, 25, side + 1), frame)
    # 屋根の上: 冷房の箱・通風口・（中間車）パンタグラフの台
    for a in (30, 118):
        p.box((a, top + 3, 12), (a + 44, top + 9, W - 12), grey)
        p.box((a + 2, top + 9, 14), (a + 42, top + 10, W - 14), roof)
        for x in range(a + 4, a + 40, 4):
            p.box((x, top + 4, 11), (x + 2, top + 8, 12), dark)
            p.box((x, top + 4, W - 12), (x + 2, top + 8, W - 11), dark)
    # 床下: 機器箱と台車
    p.box((0, 11, 4), (L, floor, W - 4), dark)
    for a, b in ((66, 92), (96, 132)):
        p.box((a, 5, 5), (b, 11, W - 5), grey)
        for x in range(a + 2, b - 2, 5):
            p.box((x, 6, 4), (x + 3, 10, W - 4), dark)
    for centre in (30, 164 if cab else 170):
        p.box((centre - 22, 6, 6), (centre + 22, 10, W - 6), grey)
        for x in (centre - 13, centre + 13):
            for z0, z1 in ((9, 13), (W - 13, W - 9)):
                p.cylinder(2, (x, 7), 7, z0, z1, steel)
            p.box((x - 3, 5, 5), (x + 3, 10, 8), dark)
            p.box((x - 3, 5, W - 8), (x + 3, 10, W - 5), dark)
    # 連結の幌
    p.box((0, floor, 0), (2, 73, W), 0)
    p.box((0, floor + 2, 16), (2, top - 4, W - 16), dark)
    if not cab:
        p.box((L - 2, floor, 0), (L, 73, W), 0)
        p.box((L - 2, floor + 2, 16), (L, top - 4, W - 16), dark)
        return p
    # 先頭: 上ほど後ろへ傾いた顔
    def nose(y):
        return np.where(y < 32, 199.0 - np.maximum(0, 18 - y) * 0.4, 199.0 - (y - 32) * 0.62)
    p.where(lambda x, y, z: (x > nose(y) - np.maximum(0, np.abs(z - W / 2) - 20) * 0.9) & (y > 10), 0)
    shell = lambda x, y, z: x > nose(y) - np.maximum(0, np.abs(z - W / 2) - 20) * 0.9 - 2.2
    body = [silver, silver2, roof, blue, frame, warm, dim, people, dark, silver]
    p.where(lambda x, y, z: shell(x, y, z) & (y > floor), silver, body)
    p.where(lambda x, y, z: shell(x, y, z) & (y > 23) & (y < 30), blue, [silver])
    p.where(lambda x, y, z: shell(x, y, z) & (y > 35) & (y < 56) & (np.abs(z - W / 2) < 24), frame, [silver, blue])
    p.where(lambda x, y, z: shell(x, y, z) & (y > 37) & (y < 54) & (np.abs(z - W / 2) < 22) & (np.abs(z - W / 2) > 1.2), glass, [frame])
    p.where(lambda x, y, z: shell(x, y, z) & (y > 38) & (y < 46) & (z > W / 2 + 5) & (z < W / 2 + 18), dim, [glass])
    p.where(lambda x, y, z: shell(x, y, z) & (y > 57) & (y < 61) & (np.abs(z - W / 2) < 11), sign, [silver, roof, blue])
    p.where(lambda x, y, z: shell(x, y, z) & (y > 30) & (y < 34.5) & (np.abs(np.abs(z - W / 2) - 17) < 4.5), lamp)
    p.where(lambda x, y, z: shell(x, y, z) & (y > 30) & (y < 34.5) & (np.abs(np.abs(z - W / 2) - 10) < 1.6), red)
    p.where(lambda x, y, z: (x > 176) & (x < 196) & (y > 4) & (y < 15) & (np.abs(z - W / 2) < 24 - (x - 176) * 0.3), grey, [0, dark, grey])
    return p


def station_sign():
    p = Prop('station-sign', 0.02, (124, 36, 4))
    edge = p.colour((0.25, 0.26, 0.30))
    ink = p.colour((0.03, 0.03, 0.05))
    white = p.colour((0.94, 0.96, 1.0), 'glow')
    blue = p.colour((0.04, 0.16, 0.80), 'glow')
    p.box((0, 0, 0), (124, 36, 3), edge)
    p.box((2, 2, 2), (122, 34, 3), white)
    p.box((2, 3, 2), (122, 14, 3), blue)
    p.text('ボクセル町', (24, 17, 2), 14, ink)
    p.text('<', (6, 18, 2), 12, ink)
    p.text('Voxelcho', (30, 4, 2), 12, white)
    p.text('4', (106, 16, 2), 16, ink)
    return p

def rough_noise(n, seed, smooth=6):
    """なめらかに揺れる 1 次元の乱れ 0〜1（崩れた縁の形）。"""
    rng = np.random.default_rng(seed)
    knots = rng.random(n // smooth + 3)
    base = np.interp(np.arange(n) / smooth, np.arange(len(knots)), knots)
    return np.clip(base * 0.75 + rng.random(n) * 0.25, 0, 1)


def concrete(p, tone=0.55):
    return [p.colour((tone * k, tone * k * 0.985, tone * k * 0.95)) for k in (0.86, 0.95, 1.04, 1.12)]


def speckle(p, only, colours, seed):
    """決まった色のマスを、近い色で少しずらす（コンクリートのむら）。"""
    where = np.isin(p.grid, only)
    pick = np.random.default_rng(seed).integers(0, len(colours), p.grid.shape)
    p.grid[where] = np.asarray(colours, np.uint8)[pick][where]


def broken_slab(name, size, seed, beams=True):
    """上の階の崩れた床: −Z の側と ±X の端がぎざぎざ、鉄筋が突き出る。下に梁。"""
    L, T, W = size
    p = Prop(name, 0.06, (L + 24, T + 8, W + 24))
    tones = concrete(p)
    rust = p.colour((0.42, 0.20, 0.11))
    front = rough_noise(L + 24, seed, 9) * 14
    left, right = rough_noise(W + 24, seed + 1, 8) * 9, rough_noise(W + 24, seed + 2, 8) * 16
    def body(x, y, z):
        i, k = np.clip(x.astype(int), 0, L + 23), np.clip(z.astype(int), 0, W + 23)
        ragged = 1.2 * np.sin(y * 2.1 + x * 0.7)
        return (y > 8) & (z > 10 + front[i] + ragged) & (z < W + 12) & (x > 12 + left[k] + ragged) & (x < L + 12 - right[k] + ragged)
    p.where(body, tones[1])
    if beams:
        for x in range(30, L, 34):
            p.where(lambda a, b, c: (a > x) & (a < x + 6) & (b <= 8.5) & (c > 22) & (c < W + 12) , tones[0])
    speckle(p, [tones[1]], tones, seed)
    rng = np.random.default_rng(seed + 5)
    for x in range(16, L + 8, 6):
        start = int(10 + front[x])
        length = int(rng.integers(3, 12))
        drop = rng.random() * 0.7
        for k in range(length):
            y = int(10 + (T // 3) * (x % 2) - drop * k)
            if start - k >= 0 and 0 <= y < p.grid.shape[1]:
                p.grid[x, y, start - k] = rust
    return p


def broken_wall():
    L, H, W = 84, 56, 5
    p = Prop('broken-wall', 0.05, (L, H, W))
    tones = concrete(p, 0.58)
    crack = p.colour((0.22, 0.21, 0.20))
    top = 30 + rough_noise(L, 5, 10) * 24
    hole = np.random.default_rng(3)
    p.where(lambda x, y, z: (y < top[x.astype(int)]), tones[1])
    p.where(lambda x, y, z: np.hypot((x - 46) / 1.15, y - 22) + 2.2 * np.sin(np.arctan2(y - 22, x - 46) * 7) < 13, 0)
    speckle(p, [tones[1]], tones, 8)
    for a in np.linspace(0, 6.28, 9)[:-1]:
        x, y = 46 + 16 * np.cos(a), 22 + 14 * np.sin(a)
        for _ in range(12):
            i, j = int(x), int(y)
            if 0 <= i < L and 0 <= j < H and p.grid[i, j, 0]:
                p.grid[i, j, 0] = p.grid[i, j, W - 1] = crack
            a += hole.normal(0, 0.35)
            x, y = x + np.cos(a), y + np.sin(a)
    return p


def excavator():
    p = Prop('excavator', 0.06, (130, 84, 46))
    yellow = p.colour((0.95, 0.63, 0.06))
    shade = p.colour((0.72, 0.45, 0.04))
    dark = p.colour((0.10, 0.10, 0.11))
    grey = p.colour((0.28, 0.28, 0.30))
    steel = p.colour((0.55, 0.55, 0.58), 'metal')
    glass = p.colour((0.10, 0.14, 0.19))
    lamp = p.colour((1.0, 0.82, 0.45), 'glow')
    for z0 in (2, 34):  # 履帯
        p.where(lambda x, y, z: (z > z0) & (z < z0 + 10) & (np.hypot(np.clip(np.abs(x - 34) - 22, 0, None), y - 7) < 7), dark)
        p.where(lambda x, y, z: (z > z0 + 1) & (z < z0 + 9) & (np.hypot(np.clip(np.abs(x - 34) - 22, 0, None), y - 7) < 5), grey)
        for x in range(10, 58, 4):
            p.box((x, 0, z0), (x + 2, 1, z0 + 10), grey)
            p.box((x, 13, z0), (x + 2, 14, z0 + 10), grey)
    p.box((24, 10, 14), (44, 17, 32), grey)
    p.box((6, 17, 4), (60, 32, 42), yellow)
    p.box((6, 17, 4), (12, 34, 42), shade)
    for y in range(20, 30, 3):
        p.box((14, y, 4), (28, y + 1, 5), dark)
        p.box((14, y, 41), (28, y + 1, 42), dark)
    p.box((38, 32, 5), (60, 54, 24), yellow)
    for a, b in (((40, 34, 4), (58, 51, 25)), ((59, 34, 7), (61, 51, 22))):
        p.box(a, b, glass)
    p.box((37, 32, 4), (40, 54, 25), shade)
    p.box((48, 34, 4), (50, 51, 25), yellow)
    p.box((60, 28, 6), (61, 31, 10), lamp)
    p.box((52, 54, 8), (56, 57, 20), lamp)
    # 腕（2 本の折れ線）と油圧の筒
    def limb(a, b, half, zc, zh, colour):
        a, b = np.array(a, float), np.array(b, float)
        d = b - a
        n = float(d @ d)
        def test(x, y, z):
            t = np.clip(((x - a[0]) * d[0] + (y - a[1]) * d[1]) / n, 0, 1)
            return (np.hypot(x - a[0] - t * d[0], y - a[1] - t * d[1]) < half[0] + (half[1] - half[0]) * t) & (np.abs(z - zc) < zh)
        p.where(test, colour)
    limb((56, 26), (76, 70), (5, 6), 32, 3.2, yellow)
    limb((76, 70), (104, 72), (6, 4), 32, 3.2, yellow)
    limb((102, 74), (114, 32), (5, 3), 32, 2.6, yellow)
    limb((60, 20), (74, 54), (1.6, 1.4), 27, 1.2, steel)
    limb((84, 78), (106, 77), (1.8, 1.4), 32, 1.4, steel)
    limb((62, 24), (70, 44), (2.6, 2.6), 27, 2.0, dark)
    for q in ((56, 26), (76, 70), (103, 73), (114, 32)):
        p.cylinder(2, q, 2.4, 27, 37, dark)
    p.where(lambda x, y, z: (np.hypot(x - 112, y - 22) < 12) & (np.hypot(x - 116, y - 27) > 10) & (np.abs(z - 32) < 9), grey)
    for z in range(24, 41, 4):
        p.box((101, 24, z), (104, 27, z + 2), steel)
    return p


def pallet(p, L, W, wood, dark):
    for z in range(0, W, 5):
        p.box((0, 3, z), (L, 4, z + 4), wood)
    for z in (0, W // 2 - 2, W - 4):
        p.box((0, 0, z), (L, 3, z + 4), dark)


def block_pallet():
    p = Prop('block-pallet', 0.05, (26, 22, 20))
    pallet(p, 26, 20, p.colour((0.62, 0.42, 0.22)), p.colour((0.42, 0.27, 0.13)))
    tones = concrete(p, 0.62)
    line = p.colour((0.26, 0.26, 0.26))
    p.box((1, 4, 1), (25, 22, 19), tones[1])
    speckle(p, [tones[1]], tones, 2)
    for y in range(9, 22, 6):
        p.box((1, y, 1), (25, y + 1, 19), line)
    for x in (9, 17):
        p.box((x, 4, 1), (x + 1, 22, 19), line)
    p.box((2, 5, 2), (24, 21, 18), tones[1])
    p.box((12, 4, 0), (14, 22, 20), p.colour((0.85, 0.62, 0.08)))
    return p


def steel_beams():
    p = Prop('steel-beams', 0.05, (76, 26, 40))
    red = p.colour((0.50, 0.13, 0.08))
    edge = p.colour((0.64, 0.20, 0.12))
    dark = p.colour((0.32, 0.08, 0.05))
    wood = p.colour((0.62, 0.42, 0.22))
    strap = p.colour((0.90, 0.68, 0.10))
    for x in (8, 60):
        p.box((x, 0, 0), (x + 6, 3, 40), wood)
    def beam(y, z, shift):
        p.box((shift, y, z), (72 + shift, y + 2, z + 10), edge)
        p.box((shift, y + 9, z), (72 + shift, y + 11, z + 10), edge)
        p.box((shift, y + 2, z + 4), (72 + shift, y + 9, z + 6), red)
        p.box((shift, y + 2, z + 3), (72 + shift, y + 3, z + 7), dark)
    for i, z in enumerate((1, 14, 27)):
        beam(3, z, i % 3)
    for i, z in enumerate((7, 20)):
        beam(15, z, 2 + i)
    for x in (20, 52):
        p.where(lambda a, b, c: (a > x) & (a < x + 2) & (b > 25) & (c > 6) & (c < 31), strap)
    return p


def rebar_column():
    p = Prop('rebar-column', 0.03, (15, 56, 15))
    rust = p.colour((0.46, 0.21, 0.11))
    dark = p.colour((0.30, 0.13, 0.08))
    rng = np.random.default_rng(4)
    for x in (1, 7, 13):
        for z in (1, 7, 13):
            if (x, z) != (7, 7):
                p.box((x, 0, z), (x + 1, 44 + int(rng.integers(0, 12)), z + 1), rust)
    for y in range(4, 42, 7):
        p.box((0, y, 0), (15, y + 1, 15), dark)
        p.box((2, y, 2), (13, y + 1, 13), 0)
    return p


def crane_hook():
    p = Prop('crane-hook', 0.04, (16, 34, 10))
    yellow, black = p.colour((0.95, 0.68, 0.06)), p.colour((0.05, 0.05, 0.05))
    steel = p.colour((0.16, 0.16, 0.18), 'metal')
    p.where(lambda x, y, z: (y > 18) & (np.hypot((x - 8) * 0.9, np.clip(np.abs(y - 26) - 2, 0, None)) < 7), yellow)
    p.where(lambda x, y, z: (y > 18) & (((x + y) % 8) < 4), black, [yellow])
    p.box((7, 14, 4), (9, 20, 6), steel)
    p.where(lambda x, y, z: (np.abs(np.hypot(x - 8, y - 8) - 5) < 1.6) & ~((x < 7) & (y > 7)) & (np.abs(z - 5) < 1.5), steel)
    return p


def coil():
    p = Prop('steel-coil', 0.05, (32, 32, 26))
    rng = np.random.default_rng(6)
    tones = [p.colour((t, t, t * 1.03), 'metal') for t in (0.42, 0.55, 0.68, 0.80)]
    wood, dark = p.colour((0.42, 0.22, 0.11)), p.colour((0.28, 0.14, 0.07))
    p.box((0, 0, 0), (32, 4, 26), wood)
    p.box((0, 4, 2), (6, 9, 24), dark)
    p.box((26, 4, 2), (32, 9, 24), dark)
    p.cylinder(2, (16, 18), 14, 2, 24, tones[1], inner=5)
    x, y, z = np.indices(p.grid.shape)
    r = np.hypot(x + .5 - 16, y + .5 - 18).astype(int)
    ring = rng.integers(0, 4, 20)
    side = np.isin(p.grid, tones)
    p.grid[side] = np.asarray(tones, np.uint8)[ring[np.clip(r, 0, 19)]][side]
    for a in (8, 16):
        p.where(lambda x, y, z: (np.hypot(x - 16, y - 18) > 13) & (np.hypot(x - 16, y - 18) <= 14.2) & (z > a) & (z < a + 2), dark)
    return p


def gear():
    p = Prop('gear', 0.04, (44, 44, 7))
    iron = [p.colour((0.30 * k, 0.21 * k, 0.17 * k)) for k in (0.8, 1.0, 1.2)]
    def disc(x, y, z):
        r, a = np.hypot(x - 22, y - 22), np.arctan2(y - 22, x - 22)
        rim = (r > 14) & (r < 18.5 + 3 * (np.sin(a * 16) > 0))
        spokes = (r < 15) & (np.abs(np.sin(a * 3)) * r < 1.9)
        return rim | spokes | ((r < 6) & (r > 2))
    p.where(disc, iron[1])
    speckle(p, [iron[1]], iron, 9)
    p.grid[:, :, 0] = np.where(np.hypot(*np.meshgrid(np.arange(44) - 21.5, np.arange(44) - 21.5, indexing='ij')) < 15, 0, p.grid[:, :, 0])
    return p


def furnace():
    """煉瓦の炉。焚き口は −Z でなく +Z を向く。"""
    p = Prop('furnace', 0.06, (64, 76, 30))
    bricks = [p.colour(c) for c in ((0.42, 0.14, 0.09), (0.33, 0.11, 0.08), (0.50, 0.19, 0.11), (0.24, 0.10, 0.08))]
    soot, iron = p.colour((0.09, 0.07, 0.07)), p.colour((0.20, 0.19, 0.20))
    fire = [p.colour(c, 'glow') for c in ((1.0, 0.80, 0.30), (1.0, 0.45, 0.08), (0.9, 0.18, 0.03))]
    p.where(lambda x, y, z: (y < 52 - np.maximum(0, np.abs(x - 32) - 18) * 1.6) & (np.abs(x - 32) < 31), bricks[0])
    p.box((22, 50, 4), (42, 76, 24), bricks[0])
    x, y, z = np.indices(p.grid.shape)
    course = y // 2
    brick = ((x + (course % 2) * 3) // 6 * 7 + course * 13 + z // 6 * 5)
    pick = np.random.default_rng(5).integers(0, 4, 4096)[brick % 4096]
    solid = p.grid == bricks[0]
    p.grid[solid] = np.asarray(bricks, np.uint8)[pick][solid]
    arch = lambda r: (lambda x, y, z: (np.where(y > 22, np.hypot(x - 32, y - 22), np.abs(x - 32)) < r) & (y > 8))
    p.where(lambda x, y, z: arch(19)(x, y, z) & (z > 24), soot)
    p.where(lambda x, y, z: arch(15)(x, y, z) & (z > 8), 0)
    p.where(lambda x, y, z: arch(15)(x, y, z) & (z > 7) & (z <= 9), fire[1])
    p.where(lambda x, y, z: arch(10)(x, y, z) & (z > 7) & (z <= 9), fire[0])
    bed = 10 + rough_noise(64, 7, 4) * 6
    p.where(lambda x, y, z: (np.abs(x - 32) < 15) & (y < bed[x.astype(int)]) & (y > 8) & (z > 8) & (z < 27), fire[2])
    p.where(lambda x, y, z: (np.abs(x - 32) < 15) & (y < bed[(x.astype(int) * 7) % 64] - 1) & (y > 8) & (z > 8) & (z < 26), fire[1])
    p.box((10, 6, 24), (54, 9, 30), iron)
    return p


def valve_wheel():
    p = Prop('valve-wheel', 0.03, (20, 20, 6))
    red, steel = p.colour((0.70, 0.07, 0.05)), p.colour((0.40, 0.40, 0.42), 'metal')
    p.where(lambda x, y, z: (np.abs(np.hypot(x - 10, y - 10) - 8) < 1.5) & (z > 3), red)
    p.where(lambda x, y, z: (np.hypot(x - 10, y - 10) < 8) & (np.minimum(np.abs(x - 10), np.abs(y - 10)) < 1.1) & (z > 3), red)
    p.cylinder(2, (10, 10), 2.4, 0, 6, steel)
    return p


def control_panel():
    p = Prop('control-panel', 0.04, (44, 50, 14))
    body, edge = p.colour((0.27, 0.33, 0.29)), p.colour((0.17, 0.21, 0.19))
    dark = p.colour((0.06, 0.07, 0.07))
    green, amber = p.colour((0.25, 1.0, 0.35), 'glow'), p.colour((1.0, 0.62, 0.12), 'glow')
    for x in (0, 22):
        p.box((x, 0, 0), (x + 22, 50, 13), edge)
        p.box((x + 1, 2, 12), (x + 21, 49, 14), body)
        p.box((x + 4, 36, 13), (x + 18, 44, 14), dark)
        p.box((x + 6, 38, 13), (x + 10, 42, 14), green)
        p.box((x + 12, 38, 13), (x + 16, 42, 14), amber if x else green)
        p.box((x + 18, 20, 13), (x + 19, 28, 14), dark)
        for y in range(6, 14, 2):
            p.box((x + 5, y, 13), (x + 17, y + 1, 14), dark)
    return p


def plate_stack():
    p = Prop('plate-stack', 0.04, (34, 26, 24))
    pallet(p, 34, 24, p.colour((0.55, 0.36, 0.18)), p.colour((0.36, 0.22, 0.11)))
    tones = [p.colour((t, t, t * 1.04), 'metal') for t in (0.50, 0.64, 0.78)]
    rng = np.random.default_rng(3)
    for y in range(4, 26, 2):
        a, b = rng.integers(0, 3, 2)
        p.box((a, y, b), (32 + a, y + 1, 22 + b), tones[int(rng.integers(0, 3))])
        p.box((a + 1, y + 1, b + 1), (31 + a, y + 2, 21 + b), tones[0])
    return p


BOTTLES = ((0.16, 0.36, 0.14), (0.52, 0.27, 0.06), (0.62, 0.52, 0.18), (0.35, 0.06, 0.07), (0.60, 0.66, 0.64), (0.10, 0.22, 0.34))


def bottle_shelf():
    """酒瓶の棚: 真鍮の枠に 3 段、奥の板が灯りで光る。"""
    p = Prop('bottle-shelf', 0.03, (120, 76, 11))
    wood, dark = p.colour((0.24, 0.12, 0.06)), p.colour((0.14, 0.07, 0.04))
    brass = p.colour((0.86, 0.60, 0.22), 'metal')
    back = p.colour((0.95, 0.55, 0.20), 'glow')
    glassy = [p.colour(c) for c in BOTTLES]
    label = p.colour((0.88, 0.82, 0.66))
    p.box((0, 0, 0), (120, 76, 1), dark)
    p.box((3, 4, 1), (117, 60, 2), back)
    for y in (0, 20, 40, 60):
        p.box((0, y, 0), (120, y + 2, 10), wood)
        p.box((0, y, 10), (120, y + 2, 11), brass)
    for x in (0, 38, 80, 117):
        p.box((x, 0, 0), (x + 3, 62, 10), wood)
        p.box((x, 0, 10), (x + 3, 62, 11), brass)
    for centre in (20.5, 60.5, 100.0):  # 上の丸い飾り
        p.where(lambda x, y, z: (y > 61) & (np.hypot(x - centre, (y - 60) * 1.35) < 19) & (z < 4), wood)
        p.where(lambda x, y, z: (y > 61) & (np.abs(np.hypot(x - centre, (y - 60) * 1.35) - 18.5) < 1.2) & (z < 6), brass)
    rng = np.random.default_rng(8)
    for y in (2, 22, 42):
        x = 5
        while x < 113:
            if any(a - 4 < x < a + 3 for a in (38, 80)):
                x += 4
                continue
            c = glassy[int(rng.integers(0, len(glassy)))]
            h, w = int(rng.integers(8, 12)), int(rng.integers(3, 5))
            p.box((x, y, 4), (x + w, y + h, 4 + w), c)
            p.box((x + w // 2 - (w > 3), y + h, 5), (x + w // 2 + 1, y + h + 4, 6 + (w > 3)), c)
            if rng.random() < 0.6:
                p.box((x, y + 3, 3 + w), (x + w, y + 6, 4 + w), label)
            x += w + int(rng.integers(1, 3))
    return p


def curtain():
    p = Prop('curtain', 0.04, (40, 78, 8))
    reds = [p.colour(c) for c in ((0.30, 0.02, 0.03), (0.45, 0.03, 0.04), (0.60, 0.05, 0.06))]
    gold = p.colour((0.90, 0.62, 0.20))
    def cloth(x, y, z):
        gather = 1 - 0.55 * np.exp(-((y - 30) / 10) ** 2)  # 腰の高さで束ねる
        u = x / np.maximum(gather, 0.1)
        return (u < 38) & (np.abs(z - 4 - 2.4 * np.sin(u * 0.75)) < 1.4)
    p.where(cloth, reds[1])
    x, y, z = np.indices(p.grid.shape)
    on = p.grid > 0
    p.grid[on & (z >= 5)] = reds[2]
    p.grid[on & (z <= 2)] = reds[0]
    p.grid[on & (y >= 29) & (y < 32)] = gold
    p.grid[on & (y < 2)] = gold
    p.box((0, 76, 2), (40, 78, 6), gold)
    return p


def flowers():
    p = Prop('flowers', 0.03, (13, 16, 13))
    pot, leaf, leaf2 = p.colour((0.80, 0.80, 0.78)), p.colour((0.15, 0.36, 0.10)), p.colour((0.22, 0.46, 0.13))
    red, pink = p.colour((0.80, 0.07, 0.10)), p.colour((0.95, 0.30, 0.36))
    p.cylinder(1, (6.5, 6.5), 2.6, 0, 6, pot)
    rng = np.random.default_rng(12)
    for _ in range(46):
        a, r, y = rng.random() * 6.28, rng.random() ** 0.5 * 5.5, rng.integers(5, 13)
        i, k = int(6.5 + np.cos(a) * r), int(6.5 + np.sin(a) * r)
        p.grid[i, y, k] = leaf if rng.random() < 0.5 else leaf2
    for _ in range(16):
        a, r = rng.random() * 6.28, rng.random() ** 0.5 * 5
        i, k, y = int(6.5 + np.cos(a) * r), int(6.5 + np.sin(a) * r), int(rng.integers(10, 15))
        p.box((i, y, k), (i + 2, y + 2, k + 2), red if rng.random() < 0.7 else pink)
    return p


def neon():
    p = Prop('neon-diner', 0.03, (92, 34, 3))
    frame = p.colour((0.05, 0.05, 0.07))
    pink, blue = p.colour((1.0, 0.12, 0.45), 'glow'), p.colour((0.15, 0.55, 1.0), 'glow')
    p.box((0, 0, 0), (92, 34, 1), frame)
    p.text('DINER', (7, 8, 1), 26, pink, font='arialbd.ttf')
    for a, b in (((1, 1, 1), (91, 2, 2)), ((1, 32, 1), (91, 33, 2)), ((1, 1, 1), (2, 33, 2)), ((90, 1, 1), (91, 33, 2))):
        p.box(a, b, blue)
    return p


def landscape():
    p = Prop('painting', 0.03, (46, 34, 3))
    gold = p.colour((0.80, 0.55, 0.18), 'metal')
    sky, sun, hill, field, tree, house, roof = [p.colour(c) for c in ((0.38, 0.46, 0.55), (0.80, 0.62, 0.42), (0.22, 0.28, 0.30), (0.25, 0.30, 0.14), (0.10, 0.17, 0.09), (0.66, 0.55, 0.40), (0.42, 0.18, 0.10))]
    p.box((0, 0, 0), (46, 34, 3), gold)
    p.box((3, 3, 1), (43, 31, 3), 0)
    p.box((3, 3, 1), (43, 31, 2), sky)
    ridge = 14 + rough_noise(46, 3, 7) * 7
    face = lambda x, y, z: (z > 1) & (z < 2) & (x > 3) & (x < 43) & (y > 3) & (y < 31)
    p.where(lambda x, y, z: face(x, y, z) & (y < 21), sun)
    p.where(lambda x, y, z: face(x, y, z) & (y < ridge[x.astype(int)]), hill)
    p.where(lambda x, y, z: face(x, y, z) & (y < 12), field)
    p.box((22, 10, 1), (31, 17, 2), house)
    p.box((21, 17, 1), (32, 20, 2), roof)
    for x in (8, 13, 37):
        p.where(lambda a, b, c: face(a, b, c) & (np.hypot(a - x, (b - 14) * 0.7) < 3.4), tree)
    return p


PROPS = [
    lambda: train('train-cab', True), lambda: train('train-car', False), station_sign,
    lambda: broken_slab('broken-slab', (150, 6, 78), 21), broken_wall, excavator, block_pallet, steel_beams, rebar_column, crane_hook,
    coil, gear, furnace, valve_wheel, control_panel, plate_stack, bottle_shelf, curtain, flowers, neon, landscape,
]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--only')
    parser.add_argument('--sheet')
    options = parser.parse_args()
    shots = []
    for make in PROPS:
        p = make()
        if options.only and p.name not in options.only.split(','):
            continue
        write_vox(TARGET / 'StageVox' / f'{p.name}.vox', p.name, p.cell, p.grid, p.palette)
        print(p.name, p.grid.shape, int((p.grid > 0).sum()))
        shots.append(picture(p.grid, p.palette, 400))
    if options.sheet and shots:
        columns = min(5, len(shots))
        sheet = Image.new('RGB', (400 * columns, 400 * -(-len(shots) // columns)))
        for i, s in enumerate(shots):
            sheet.paste(s, (i % columns * 400, i // columns * 400))
        sheet.save(options.sheet)


if __name__ == '__main__':
    main()
