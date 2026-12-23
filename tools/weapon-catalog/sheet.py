#!/usr/bin/env python3
"""`miniring-arena weapons --cards <dir>` の絵を、名前・長さ・重さつきの 1 枚に並べる。

    py -3 tools/weapon-catalog/sheet.py <dir> <out.png> [--from 0] [--count 120] [--columns 4]
"""
import argparse
import json
import pathlib
from PIL import Image, ImageDraw, ImageFont

a = argparse.ArgumentParser()
a.add_argument("dir", type=pathlib.Path)
a.add_argument("out", type=pathlib.Path)
a.add_argument("--from", dest="first", type=int, default=0)
a.add_argument("--count", type=int, default=200)
a.add_argument("--columns", type=int, default=4)
o = a.parse_args()
font = ImageFont.truetype(str(next(pathlib.Path(__file__).resolve().parents[2].glob("games/MiniRing/Assets/Fonts/*.ttf"))), 18)
ws = json.loads((o.dir / "weapons.json").read_text(encoding="utf-8"))[o.first:o.first + o.count]
W, H = 560, 150
rows = -(-len(ws) // o.columns)
sheet = Image.new("RGB", (W * o.columns, H * rows), (22, 34, 48))
d = ImageDraw.Draw(sheet)
for i, w in enumerate(ws):
    x, y = i % o.columns * W, i // o.columns * H
    im = Image.open(o.dir / f"{w['id']}.png").convert("RGBA")
    k = min(1.0, (W - 20) / im.width, (H - 34) / im.height)  # 大きい物だけ縮める（ほかは同じ縮尺）
    im = im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))))
    sheet.paste(im, (x + 10, y + 28 + (H - 34 - im.height) // 2), im)
    d.text((x + 10, y + 4), f"{w['name']}  {w['length']:.2f}m {w['mass']:.2f}kg {w['handling']}", font=font, fill=(240, 220, 150))
sheet.save(o.out)
