"""縦長（1080x1920）のショート: 1 試合の決まり所を、生の場面 → スローのリプレイの順に 30〜50 秒で見せる。

  py -3 -X utf8 tools/feature/night/short.py <番組の場所> <試合の id>

show.json の "shorts": [{"id": 試合, "live": [始まり, 終わり], "topic": リプレイの題材, "beats": 使う画面（省けば最初の 1 つ）, "title": [上の行, 下の行]}]。
映像・声・客席は本編のために撮った物をそのまま使う（撮り直さない）。16:9 の画の真ん中を 5:4 で切り出し、上に題、下に大きい字幕を置く。出来上がりは <番組の親>/../shorts/<番組>-<id>.mp4。
"""
import os
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "bout")]
import english as EN  # noqa: E402
import facts as F  # noqa: E402
import look as L  # noqa: E402
import shots as SH  # noqa: E402
import tv as TV  # noqa: E402
import views as V  # noqa: E402
from bout import join  # noqa: E402
from edit import FPS  # noqa: E402
from fight import Fight  # noqa: E402
from night import CROWD, Part, held, react, read, root_of, themed  # noqa: E402

W, H = 1080, 1920
CUT, BOX = 1350, 864          # 元の画から切り出す幅（高さは 1080 の全部）と、置く時の高さ
TOP = 440                      # 四角の上の端
FACE = {"vfc": TV.GOTHIC, "wvc": TV.GOTHIC, "ivf": TV.PLAIN, "vkf": TV.MINCHO}


class Short(Part):
    script = os.path.abspath(__file__)
    size = (W, H)

    def __init__(self, root, th, org, title, names):
        super().__init__(root, th)
        self.org, self.title, self.names, self.tags = org, title, names, []
        self.back, self.rows = None, None

    def tag(self, a, z, text):
        """四角の左上の札（ライブ・リプレイ・スロー）。"""
        self.tags.append((a, z, text))

    def captions(self):
        self.rows = self.rows or super().captions()
        return []  # 字幕は、縦長に置き直した後で描く

    def ground(self):
        st = TV.STYLE[self.org]
        g = np.empty((H, W, 3), np.uint8)
        g[:] = st["deep"]
        g[TOP - 8:TOP + BOX + 8] = st["main"]
        TV.blend(g, TV.logo(self.org, 92), W / 2, 100, 1, "mm")
        with EN.japanese():
            TV.put(g, self.title[0], 74, W / 2, 230, "mm", 1, FACE[self.org], most=W - 70, fill=st["hi"])
            TV.put(g, self.title[1], 62, W / 2, 346, "mm", 1, FACE[self.org], most=W - 70)
        return g

    def finished(self, f, now):
        if self.back is None:
            self.back = self.ground()
        g = self.back.copy()
        x0 = (f.shape[1] - CUT) // 2
        g[TOP:TOP + BOX] = np.asarray(Image.fromarray(f[:, x0:x0 + CUT]).resize((W, BOX), Image.BILINEAR))
        for a, z, s in self.tags:
            if a <= now < z:
                TV.plate(g, 24, TOP + 24, 24 + 58 * max(3, len(s) * .72), TOP + 92, TV.STYLE[self.org]["main"], .95)
                with EN.japanese():
                    TV.put(g, s, 42, 24 + 29 * max(3, len(s) * .72), TOP + 58, "mm", 1, FACE[self.org])
        with EN.japanese():
            for a, z, (s, who) in self.rows:
                if a <= now < z:
                    lines = TV.split_line(s, lambda q: TV.letters(q, 60, FACE[self.org]).shape[1], W - 90)
                    for i, line in enumerate(lines):
                        TV.put(g, line, 60, W / 2, TOP + BOX + 120 + i * 88, "mm", 1, FACE[self.org], most=W - 60, fill=self.th["say"].get(who, TV.WHITE), stroke=5)
        return g


def make(show, spec, key):
    job = next(x for x in spec["shorts"] if x["id"] == key)
    one = next(x for x in spec["fights"] if x["id"] == key)
    root, org = root_of(show, one), spec["org"]
    f, w, p = Fight(root), read(f"{root}/words.json"), read(f"{root}/plan.json")
    th, (amb, cheer) = L.THEMES[org], CROWD[org]
    s = Short(root, th, org, job["title"], f.names)
    s.still = org == "vkf"
    s.chapter("short")
    look, (a, z) = th["look"], job["live"]
    events = F.events(f)
    # 生の場面
    for sp in p["spans"]:
        for c in sp["cuts"]:
            c0, c1 = max(a, c["a"]), min(z, c["z"])
            if c1 - c0 > .3:
                s.clip(c["take"], c0 - c["a"], round((c1 - c["a"]) * FPS) / FPS, look=look, gain=1)
        if sp["a"] < z and sp["z"] > a:
            for x in w["live"].get(sp["id"], []):
                at = sp["a"] + x["p"]
                if at >= a and at + x["voice"]["seconds"] <= z + .6:
                    s.n += 1
                    s.place(f"n{s.n}", x["say"], x["voice"], at - a, x["who"])
    react(s, f, events, lambda t: a <= t < z, lambda t: t - a, cheer, org)
    s.crowd.append((0, s.t, amb))
    s.tag(0, s.t, "ライブ")
    # スロー
    s.wipe()
    began = s.t
    t = next(t for rows in w["tops"].values() for t in rows if t["name"] == job["topic"])
    for beat in job.get("beats") or [t["beats"][0]["name"]]:
        item, lines, plan = s.t, w["topics"][t["name"]].get(beat, []), p["beats"][t["name"]][beat]
        want = max(3.0, sum(x["voice"]["seconds"] + .22 for x in lines) + .7)
        takes = plan["takes"]
        have = [s.length(k) - .02 for k in takes]
        if beat == "hit":  # 2 つ目は当たった所で止める
            last = L.Camera(f"{root}/clips/{takes[1]}.cam.csv").frame(t["t"])
            s.clip(takes[0], 0, have[0], look=look, gain=-2)
            skip = max(0, last - int(1.6 * FPS))
            s.put(max((last - skip) / FPS + 1.2, want - have[0]), held(takes[1], last, look, skip=skip), audio=f"{root}/clips/{takes[1]}.wav", audio_from=skip / FPS, gain=-2, name=takes[1])
        else:
            for i, k in enumerate(takes):
                s.clip(k, 0, min(have[i], want / len(takes)) if i + 1 < len(takes) else min(have[i], max(1.5, item + want - s.t)), look=look, over=[V.eyelid] if beat in ("eyes",) or k.endswith("f1") else [], gain=-2)
        s.talk(lines, item + .3)
    s.tag(began, s.t, "スロー")
    s.crowd.append((began, s.t, amb - 4))
    s.finish(org)
    return s


def main():
    show, key = sys.argv[1].rstrip("/\\"), sys.argv[2]
    spec = read(f"{show}/show.json")
    themed(spec)
    s = make(show, spec, key)
    folder = f"{os.path.dirname(os.path.dirname(show))}/shorts"
    os.makedirs(folder, exist_ok=True)
    out = f"{folder}/{os.path.basename(show)}-{key}"
    s.captions()
    s.render("short", out + ".v.mp4")
    s.mix(out + ".wav")
    join(out + ".v.mp4", out + ".wav", out + ".mp4")
    os.remove(out + ".v.mp4"), os.remove(out + ".wav")
    print(out + ".mp4", f"{s.t:.1f} 秒", "注意:", s.warnings, "無い素材:", s.missing)


if __name__ == "__main__":
    main()
