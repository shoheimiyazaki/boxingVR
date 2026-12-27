"""紋章の絵（白地の PNG）を、画面の四角形で描ける色の格子へ写す: '.' = 外、R = 朱、N = 藍、W = 白。輪の外は '.' にし、外を透明にした PNG も書く。

使い方（リポジトリの根で）: py -3 tools/emblem_grid.py docs/concept/bokuto/logo-source.png games/MiniRing.Arena/Emblems/vkf.txt docs/concept/bokuto/logo.png
"""
import pathlib, sys
from PIL import Image, ImageDraw

CELLS, PALETTE = 112, {"R": (208, 28, 4), "N": (0, 20, 72), "W": (255, 255, 255)}
near = lambda p: min(PALETTE, key=lambda k: sum((a - b) ** 2 for a, b in zip(PALETTE[k], p)))
source = Image.open(sys.argv[1]).convert("RGB")
box = source.convert("L").point(lambda v: 255 if v < 128 else 0).getbbox()  # 輪の外形
size = max(box[2] - box[0], box[3] - box[1])
left, top = (box[0] + box[2] - size) // 2, (box[1] + box[3] - size) // 2
logo = source.crop((left, top, left + size, top + size))
mask = Image.new("L", (4 * size, 4 * size), 0)
ImageDraw.Draw(mask).ellipse((4, 4, 4 * size - 5, 4 * size - 5), fill=255)
clear = logo.convert("RGBA")
clear.putalpha(mask.resize((size, size), Image.LANCZOS))
clear.save(sys.argv[3])
small = logo.resize((CELLS, CELLS), Image.BOX)
half = CELLS / 2
rows = ["".join("." if (x + .5 - half) ** 2 + (y + .5 - half) ** 2 > half ** 2 else near(small.getpixel((x, y))) for x in range(CELLS)) for y in range(CELLS)]
out = pathlib.Path(sys.argv[2])
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text("\n".join(rows) + "\n", encoding="ascii", newline="\n")
print(size, {k: sum(r.count(k) for r in rows) for k in ".RNW"})
