"""会場の飾りのモデル（Poly Haven の glTF、CC0）を、マスの立体（.vox）へ直す。

  py -3 -I tools/stage-assets/voxelize.py [--only name,name] [--sheet out.png]
  py -3 -I tools/stage-assets/voxelize.py --skies

stage_models.json の 1 行 = 1 モデル: id（assets-src/polyhaven/models/<id>）、cell（マスの大きさ [m]）、
nodes（使う節の名前の一部。書かなければ全部）、without（使わない節）、glow（光らせる材料の名前の一部）、scale、box（使う範囲 [x0,y0,z0,x1,y1,z1]、m）、colours（つや消しの色の数）。
面を細かく打点してマスに集め、マスの色は打点の平均、似た色をまとめて少ない色にする。中の空洞は埋める（見えない面を作らない）。
色番号: 1〜127 つや消し、128〜223 金属、224〜255 光る（games/MiniRing/Venues/StageAssets.cs と同じ）。.vox は Vengi・MagicaVoxel で直せる。
"""
import argparse, json, pathlib, struct
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.cluster.vq import kmeans2

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent.parent
SOURCE = ROOT / 'assets-src' / 'polyhaven'
TARGET = ROOT / 'games' / 'MiniRing' / 'Assets'
FIRST_METAL, FIRST_GLOW = 128, 224
TYPES = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


class Gltf:
    def __init__(self, folder):
        self.folder = folder
        self.doc = json.loads(next(folder.glob('*.gltf')).read_text('utf-8'))
        self.buffers = [(folder / b['uri']).read_bytes() for b in self.doc['buffers']]
        self.pictures = {}

    def accessor(self, index):
        a = self.doc['accessors'][index]
        view = self.doc['bufferViews'][a['bufferView']]
        kind, n = np.dtype(TYPES[a['componentType']]), WIDTH[a['type']]
        start = view.get('byteOffset', 0) + a.get('byteOffset', 0)
        stride = view.get('byteStride', kind.itemsize * n)
        raw = np.frombuffer(self.buffers[view['buffer']], np.uint8, stride * (a['count'] - 1) + kind.itemsize * n, start)
        rows = np.lib.stride_tricks.as_strided(raw, (a['count'], kind.itemsize * n), (stride, 1))
        return np.ascontiguousarray(rows).view(kind).reshape(a['count'], n)

    def picture(self, reference):
        if reference is None:
            return None
        image = self.doc['images'][self.doc['textures'][reference['index']]['source']]['uri']
        if image not in self.pictures:
            path = self.folder / image
            self.pictures[image] = np.asarray(Image.open(path).convert('RGBA'), np.float32) / 255 if path.exists() else None
        return self.pictures[image]

    def parts(self, wanted):
        """(名前, 三角形の頂点 [n,3,3], uv [n,3,2], 材料) を、世界の位置で。"""
        def walk(index, parent, inherited):
            node = self.doc['nodes'][index]
            m = np.array(node['matrix'], float).reshape(4, 4).T if 'matrix' in node else compose(node)
            m = parent @ m
            name = node.get('name', '')
            chosen = inherited or not wanted or any(w in name for w in wanted)
            if 'mesh' in node and chosen:
                for p in self.doc['meshes'][node['mesh']]['primitives']:
                    at = self.accessor(p['attributes']['POSITION']).astype(float)
                    at = at @ m[:3, :3].T + m[:3, 3]
                    uv = self.accessor(p['attributes']['TEXCOORD_0']).astype(float) if 'TEXCOORD_0' in p['attributes'] else np.zeros((len(at), 2))
                    i = self.accessor(p['indices']).ravel().astype(int).reshape(-1, 3) if 'indices' in p else np.arange(len(at)).reshape(-1, 3)
                    yield name, at[i], uv[i], self.doc['materials'][p['material']] if 'material' in p else {}
            for child in node.get('children', []):
                yield from walk(child, m, chosen and bool(wanted))

        for root in self.doc['scenes'][self.doc.get('scene', 0)]['nodes']:
            yield from walk(root, np.eye(4), False)


def compose(node):
    m = np.eye(4)
    x, y, z, w = node.get('rotation', [0, 0, 0, 1])
    m[:3, :3] = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                          [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                          [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * np.array(node.get('scale', [1, 1, 1]))
    m[:3, 3] = node.get('translation', [0, 0, 0])
    return m


def sample(picture, uv, factor):
    if picture is None:
        return np.broadcast_to(np.asarray(factor, np.float32), (len(uv), 4))
    h, w = picture.shape[:2]
    x = np.floor((uv[:, 0] % 1) * w).astype(int).clip(0, w - 1)
    y = np.floor((uv[:, 1] % 1) * h).astype(int).clip(0, h - 1)
    return picture[y, x]


def points(triangles, uv, spacing):
    """三角形の上へ、間隔 spacing 以下で打点する。"""
    a, b, c = triangles[:, 0], triangles[:, 1], triangles[:, 2]
    longest = np.max([np.linalg.norm(a - b, axis=1), np.linalg.norm(b - c, axis=1), np.linalg.norm(c - a, axis=1)], axis=0)
    steps = np.ceil(longest / spacing).astype(int).clip(1, 400)
    for n in np.unique(steps):
        pick = steps == n
        i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1))
        keep = i + j <= n
        u, v = (i[keep] / n), (j[keep] / n)
        weights = np.stack([1 - u - v, u, v], 1)
        weights = weights * 0.98 + 0.02 / 3  # 縁の点が隣のマスへこぼれないように
        yield np.einsum('kw,nwd->nkd', weights, triangles[pick]).reshape(-1, 3), np.einsum('kw,nwd->nkd', weights, uv[pick]).reshape(-1, 2)


def quantise(colours, count):
    if len(colours) == 0:
        return np.zeros((0, 3)), np.zeros(0, int)
    unique = np.unique((colours * 32).astype(int), axis=0)
    count = min(count, len(unique))
    centres, label = kmeans2(colours.astype(float), count, iter=20, minit='++', seed=7)
    return centres, label


def voxelize(name, spec):
    gltf = Gltf(SOURCE / 'models' / spec['id'])
    cell = spec['cell']
    chunks = []
    for part, triangles, uv, material in gltf.parts(spec.get('nodes', [])):
        pbr = material.get('pbrMetallicRoughness', {})
        see_through = material.get('alphaMode') == 'BLEND' and 'glass' in material.get('name', '')
        emissive = gltf.picture(material.get('emissiveTexture'))
        if any(w in part for w in spec.get('without', [])):
            continue
        if see_through and not any(w in material['name'] for w in spec.get('glow', [])):
            continue
        triangles = triangles * spec.get('scale', 1.0)
        for at, st in points(triangles, uv, cell * 0.45):
            base = sample(gltf.picture(pbr.get('baseColorTexture')), st, [0.0, 0.0, 0.0, 1.0] if pbr.get('baseColorTexture') else pbr.get('baseColorFactor', [0.6, 0.6, 0.6, 1.0]))
            rough = sample(gltf.picture(pbr.get('metallicRoughnessTexture')), st, [0, pbr.get('roughnessFactor', 1), pbr.get('metallicFactor', 0) if 'metallicRoughnessTexture' not in pbr else 0, 1])
            lit = any(w in material.get('name', '') for w in spec.get('glow', []))
            glow = np.ones(len(at)) if lit else sample(emissive, st, [0, 0, 0, 1])[:, :3].max(1) if emissive is not None else np.full(len(at), max(material.get('emissiveFactor', [0])))
            keep = base[:, 3] > 0.5
            if material.get('alphaMode') == 'MASK':
                keep &= base[:, :3].max(1) > 0.04  # 色の絵が jpg のものは、抜く所が黒で塗られている
            chunks.append(np.concatenate([at[keep], base[keep, :3], rough[keep, 2:3], glow[keep, None]], 1))
    data = np.concatenate(chunks)
    if 'box' in spec:
        b = np.array(spec['box'])
        data = data[np.all((data[:, :3] >= b[:3]) & (data[:, :3] <= b[3:]), 1)]
    low, high = data[:, :3].min(0), data[:, :3].max(0)
    middle = (low + high) / 2
    size = np.ceil((high - low) / cell - 0.05).astype(int).clip(1, 256)
    start = np.array([middle[0] - size[0] * cell / 2, low[1] - 1e-4, middle[2] - size[2] * cell / 2])
    at = np.floor((data[:, :3] - start) / cell).astype(int).clip(0, size - 1)
    flat = np.ravel_multi_index(at.T, size)
    hits = np.bincount(flat, minlength=size.prod())
    mean = np.stack([np.bincount(flat, data[:, k], size.prod()) for k in range(3, 8)], 1)
    filled = np.nonzero(hits)[0]
    mean = mean[filled] / hits[filled, None]
    glows, metal = mean[:, 4] > 0.35, mean[:, 3] > 0.5
    index = np.zeros(len(filled), int)
    palette = np.zeros((256, 3))
    for first, pick, count in ((1, ~glows & ~metal, spec.get('colours', 12)), (FIRST_METAL, ~glows & metal, 8), (FIRST_GLOW, glows, 2)):
        centres, label = quantise(mean[pick, :3], count)
        palette[first:first + len(centres)] = centres
        index[pick] = first + label
    grid = np.zeros(size.prod(), np.uint8)
    grid[filled] = index
    grid = grid.reshape(size)
    # 外とつながらない空きを埋める（見えない内側の面を無くす）。
    outside, _ = ndimage.label(np.pad(grid == 0, 1, constant_values=True))
    hollow = (outside[1:-1, 1:-1, 1:-1] != outside[0, 0, 0]) & (grid == 0)
    grid[hollow] = index[np.argmax(~glows)] if (~glows).any() else index[0]
    return grid, palette


def write_vox(path, name, cell, grid, palette):
    """MagicaVoxel（Z が上）: x = x、y = −z、z = y。中に埋もれたマスは書かない代わりに、面を作らないよう残す。"""
    turned = np.flip(np.transpose(grid, (0, 2, 1)), 1)
    x, y, z = np.nonzero(turned)
    cells = np.stack([x, y, z, turned[x, y, z]], 1).astype(np.uint8)

    def chunk(tag, body, children=b''):
        return tag + struct.pack('<ii', len(body), len(children)) + body + children

    def text(s):
        return struct.pack('<i', len(s)) + s.encode('ascii')

    def pairs(d):
        return struct.pack('<i', len(d)) + b''.join(text(k) + text(v) for k, v in d.items())

    colours = np.zeros((256, 4), np.uint8)
    colours[:255, :3] = np.round(palette[1:] * 255).clip(0, 255)
    colours[:, 3] = 255
    body = chunk(b'SIZE', struct.pack('<iii', *turned.shape)) + chunk(b'XYZI', struct.pack('<i', len(cells)) + cells.tobytes())
    body += chunk(b'nTRN', struct.pack('<i', 0) + pairs({}) + struct.pack('<iiii', 1, -1, -1, 1) + pairs({}))
    body += chunk(b'nGRP', struct.pack('<i', 1) + pairs({}) + struct.pack('<ii', 1, 2))
    body += chunk(b'nTRN', struct.pack('<i', 2) + pairs({'_name': f'{name}@{cell:g}'}) + struct.pack('<iiii', 3, -1, 0, 1) + pairs({'_t': f'0 0 {turned.shape[2] // 2}'}))
    body += chunk(b'nSHP', struct.pack('<i', 3) + pairs({}) + struct.pack('<i', 1) + struct.pack('<i', 0) + pairs({}))
    body += chunk(b'RGBA', colours.tobytes())
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(b'VOX ' + struct.pack('<i', 200) + chunk(b'MAIN', b'', body))


def picture(grid, palette, view=220):
    """見比べのための簡単な絵: 斜め前（+Z・+X の側）から平行に映す。"""
    x, y, z = np.nonzero(grid)
    colour = palette[grid[x, y, z]].copy()
    glow = grid[x, y, z] >= FIRST_GLOW
    px = (x - grid.shape[0] / 2) * 0.87 - (z - grid.shape[2] / 2) * 0.5
    py = -(y - grid.shape[1] / 2) * 0.94 + (z - grid.shape[2] / 2) * 0.3 + (x - grid.shape[0] / 2) * 0.17
    order = np.argsort((z * 0.82 + x * 0.47) + y * 0.33)
    scale = view * 0.9 / max(np.ptp(px), np.ptp(py), 1)
    out = np.full((view, view, 3), 0.42)
    s = max(1, int(np.ceil(scale)))
    top = np.pad(grid, 1)[x + 1, y + 2, z + 1] == 0
    colour *= np.where(top, 1.0, 0.72)[:, None]
    colour[glow] = [1, 0.95, 0.5]
    for i in order:
        a, b = int(view / 2 + px[i] * scale), int(view / 2 + py[i] * scale)
        out[max(b, 0):b + s, max(a, 0):a + s] = colour[i]
    return Image.fromarray((out.clip(0, 1) * 255).astype(np.uint8))


def read_hdr(path):
    """Radiance の .hdr（RGBE、新しい RLE）を線形の RGB へ。"""
    data = path.read_bytes()
    head, rest = data.split(b'\n\n', 1)
    line, body = rest.split(b'\n', 1)
    height, width = int(line.split()[1]), int(line.split()[3])
    raw = np.frombuffer(body, np.uint8)
    out = np.zeros((height, 4, width), np.uint8)
    p = 0
    for row in range(height):
        p += 4
        for channel in range(4):
            x = 0
            while x < width:
                n = int(raw[p]); p += 1
                if n > 128:
                    out[row, channel, x:x + n - 128] = raw[p]; p += 1; x += n - 128
                else:
                    out[row, channel, x:x + n] = raw[p:p + n]; p += n; x += n
    rgbe = out.transpose(0, 2, 1).astype(np.float32)
    return rgbe[..., :3] * np.exp2(rgbe[..., 3:] - 136)


def skies():
    """空: 太陽の強い点も残るよう、値を (x / (1 + x))^(1/2.2) にして 8 ビットの PNG へ（Aigis.Render の SkyPanorama と同じ式）。"""
    for path in sorted((SOURCE / 'skies').glob('*.hdr')):
        x = read_hdr(path)
        x = x / np.median(x[: x.shape[0] // 2].max(-1))  # 上半分の中ほどの明るさを 1 に
        out = TARGET / 'Sky' / f'{path.stem.replace("_puresky", "")}.png'
        out.parent.mkdir(parents=True, exist_ok=True)
        Image.fromarray(np.round((x / (1 + x)) ** (1 / 2.2) * 255).astype(np.uint8)).save(out, optimize=True)
        print(out.name, x.shape, 'max', x.max())


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--only')
    parser.add_argument('--sheet')
    parser.add_argument('--skies', action='store_true')
    options = parser.parse_args()
    if options.skies:
        return skies()
    specs = json.loads((HERE / 'stage_models.json').read_text('utf-8'))
    only = options.only.split(',') if options.only else list(specs)
    shots = []
    for name in only:
        spec = specs[name]
        grid, palette = voxelize(name, spec)
        write_vox(TARGET / 'StageVox' / f'{name}.vox', name, spec['cell'], grid, palette)
        colours = [int(((np.unique(grid) >= a) & (np.unique(grid) < b)).sum()) for a, b in ((1, 128), (128, 224), (224, 256))]
        print(f'{name:18s} {"x".join(map(str, grid.shape)):12s} マス {int((grid > 0).sum()):7d} 色 {colours} 大きさ {tuple(round(s * spec["cell"], 2) for s in grid.shape)}', flush=True)
        if options.sheet:
            shots.append((name, picture(grid, palette)))
    if shots:
        columns, view = 9, 220
        sheet = Image.new('RGB', (columns * view, -(-len(shots) // columns) * (view + 14)))
        draw = ImageDraw.Draw(sheet)
        for i, (name, shot) in enumerate(shots):
            at = (i % columns * view, i // columns * (view + 14))
            sheet.paste(shot, at)
            draw.text((at[0] + 3, at[1] + view + 1), name, fill='white')
        sheet.save(options.sheet)


if __name__ == '__main__':
    main()
