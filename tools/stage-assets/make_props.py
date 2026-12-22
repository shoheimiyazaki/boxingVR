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


PROPS = [lambda: train('train-cab', True), lambda: train('train-car', False), station_sign]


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
        shots.append(picture(p.grid, p.palette, 700))
    if options.sheet and shots:
        columns = min(3, len(shots))
        sheet = Image.new('RGB', (700 * columns, 700 * -(-len(shots) // columns)))
        for i, s in enumerate(shots):
            sheet.paste(s, (i % columns * 700, i // columns * 700))
        sheet.save(options.sheet)


if __name__ == '__main__':
    main()
