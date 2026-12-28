"""組み立てる前に、画面だけを 1 枚で見る: 1 試合の区間ごとに、途中の 1 コマ（枠・札・字幕つき）を並べる。書き出しの 1/50 くらいの時間で、字の重なりや図の間違いが分かる。

  py -3 -X utf8 tools/feature/night/peek.py <番組>/<id> <出力.png> [始まりの番号 [終わりの番号]]
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "bout")]
import edit  # noqa: E402
import look as L  # noqa: E402
import night as N  # noqa: E402

AT = .72  # 区間のどの辺りを見るか（割合）


def keep_draw(self, dur, draw, back=edit.INK, real=edit.Show.card, **k):
    """描いた画面は、好きな時刻をすぐ描けるように、描く関数を区間に残す。"""
    item = real(self, dur, draw, back=back, **k)
    item.draw, item.back = draw, back
    return item


def frame_at(show, item, t):
    """区間の t 秒目のコマ。撮りは t 秒へ飛んで読む。透視の 3 枚重ねは、始めの層だけになる。"""
    real = edit.decode

    def jump(path, a, dur, look=""):
        for shift in (t, t / 2, 0):  # 伸ばして流す撮りは、素材が t 秒より短い
            got = next(real(path, a + shift, .1, look), None)
            if got is not None:
                yield got
                return

    if hasattr(item, "draw"):
        f = np.empty((edit.H, edit.W, 3), np.uint8)
        f[:] = item.back
        item.draw(f, t, item.dur)
    else:
        edit.decode = N.decode = jump
        try:
            f = next(item.make(show, item)).copy()
        finally:
            edit.decode = N.decode = real
    for over in item.over:
        over(f, t, item.dur)
    now = item.start + t
    for a, z, row in show.captions():
        if a <= now < z:
            edit.subtitle(f, row, 1)
    return f


def main():
    root, out = os.path.abspath(sys.argv[1]).replace("\\", "/"), sys.argv[2]
    parent = os.path.dirname(root)
    spec = N.read(f"{parent}/show.json")
    N.themed(L.THEMES[spec["org"]])
    edit.Show.card = keep_draw
    show = N.compose(root, spec, next(x for x in spec["fights"] if x["id"] == os.path.basename(root)))
    a, z = (int(sys.argv[3]) if len(sys.argv) > 3 else 0), (int(sys.argv[4]) if len(sys.argv) > 4 else len(show.items))
    items = show.items[a:z]
    w, h, cols = 640, 360, 4
    sheet = Image.new("RGB", (w * cols, h * -(-len(items) // cols)))
    for i, it in enumerate(items):
        im = Image.fromarray(np.ascontiguousarray(frame_at(show, it, it.dur * AT))).resize((w, h))
        ImageDraw.Draw(im).text((8, h - 22), f"{a + i}  {it.start + it.dur * AT:.1f}s", fill=(255, 255, 0), font_size=18)
        sheet.paste(im, (i % cols * w, i // cols * h))
    sheet.save(out)
    print(out, len(show.items), "区間", f"{show.t:.1f} 秒", show.warnings, show.missing)


if __name__ == "__main__":
    main()
