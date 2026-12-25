"""『檻の五本立て』: VFC の本物の試合 5 本を、五つの別の映画として見せる（無声映画・損害査定・絵本・講談・ことばの無い一本）。

一本ごとに決まりを一つ覚え、五本目はことば無しで分かる、という作り。秒はすべて試合の秒で書く（撮りの始まりと速さから素材の秒へ直す）。
usage: py -3 -X utf8 tools/feature/shows/gohon.py voice | plan [x] | chapter <章,章|all> [--preview] | mix | join <出力>
"""
import csv
import functools
import json
import math
import os
import sys
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), HERE]
import edit  # noqa: E402
from cli import main  # noqa: E402
from edit import FPS, H, SERIF, SANS, W, blend, box, decode, ease  # noqa: E402
from gohon_lines import LINES  # noqa: E402

ROOT = "F:/vgv-media/gohondate"
SHOTS = json.load(open(f"{HERE}/gohon_shots.json", encoding="utf-8"))["fights"]
TAKES = {f"{k}/{t['name']}": t for k, v in SHOTS.items() for t in v["takes"]}
FONTS = "C:/Windows/Fonts"
GYOSHO, KYOKASHO, MARU, KAISHO = (f"{FONTS}/{n}" for n in ("HGRGY.TTC", "HGRKK.TTC", "HGRSMP.TTF", "HGRSKP.TTF"))
COUNT = 1.678     # 数え 1 つの長さ [s]
HORN = (50.35, 67.35, 117.7, 134.7, 185.05, 202.05, 252.4, 269.4, 319.75)
KANJI, KANA = "一二三四五六七八九十", ("ひとつ", "ふたつ", "みっつ", "よっつ", "いつつ", "むっつ", "ななつ", "やっつ", "ここのつ", "とお")


# ---- 字 ----

@functools.lru_cache(None)
def face(path, size, weight=700):
    f = ImageFont.truetype(path, size)
    if "-VF" in path:
        f.set_variation_by_axes([weight])
    return f


@functools.lru_cache(None)
def yoko(s, size, color, path=SERIF, weight=700, stroke=0, edge=(0, 0, 0)):
    f = face(path, size, weight)
    im = Image.new("RGBA", (int(f.getlength(s)) + 2 * stroke + 12, int(size * 1.5) + 2 * stroke), color + (0,))
    ImageDraw.Draw(im).text((stroke + 6, stroke), s, font=f, fill=color + (255,), stroke_width=stroke, stroke_fill=edge + (255,))
    return np.asarray(im)


@functools.lru_cache(None)
def tate(s, size, color, path=KYOKASHO, rows=99, stroke=0, edge=(0, 0, 0), lead=1.5):
    """縦書き。rows 字ごとに左の行へ折る（句読点は行の頭に置かない）。"""
    lines, now = [], ""
    if rows < len(s) <= 2 * rows:  # 2 行なら、真ん中に近い句読点で折る
        cut = min((i + 1 for i, c in enumerate(s[:-1]) if c in "、。！？　" and s[i + 1] not in "、。！？」…" and max(i + 1, len(s) - i - 1) <= rows + 2), key=lambda i: abs(i - len(s) / 2), default=0)
        if cut:
            lines, s, rows = [s[:cut]], s[cut:].strip("　"), 99
    for c in s:
        if len(now) >= rows and c not in "、。！？」…":
            lines.append(now)
            now = ""
        now += c
    lines.append(now)
    f, step = face(path, size), size * 1.06
    w, h = int(size * lead * len(lines)) + 2 * stroke + 12, int(step * max(map(len, lines)) + size * .4) + 2 * stroke
    im = Image.new("RGBA", (w, h), color + (0,))
    for i, line in enumerate(lines):
        cx = w - stroke - 6 - size * lead * (i + .5)
        for j, c in enumerate(line):
            cy = stroke + step * (j + .5)
            g = Image.new("RGBA", (2 * size, 2 * size), color + (0,))
            ImageDraw.Draw(g).text((size, size), c, font=f, fill=color + (255,), anchor="mm", stroke_width=stroke, stroke_fill=edge + (255,))
            if c in "ー―…「」『』（）":
                g = g.rotate(-90)
            dx, dy = (size * .58, -size * .55) if c in "、。" else (0, 0)
            x, y = int(cx + dx - size), int(cy + dy - size)
            im.alpha_composite(g, (max(0, x), max(0, y)), (max(0, -x), max(0, -y)))
    return np.asarray(im)


# ---- 番組の並べ方 ----

class Film(edit.Show):
    subtitles = {}  # 章 → 字幕の描き方

    def render(self, chapter, out, preview=False):
        edit.subtitle = self.subtitles.get(chapter) or self.subtitles.get(chapter.split("_")[0], sub_hall)
        super().render(chapter, out, preview)

    def pick(self, take, a):
        """撮り take のうち、試合の a 秒を写した物（長い撮りは要る所だけ「A@83」のように分けて撮ってある）。"""
        for k, t in TAKES.items():
            if (k == take or k.startswith(take + "@")) and t["from"] - .02 <= a <= t["to"] + .02:
                return k
        raise SystemExit(f"{take}: {a} 秒を写した撮りがありません")

    def length(self, take):
        if not os.path.exists(f"{self.root}/clips/{take}.track.csv"):
            self.missing.add(take)
            t = TAKES[take]
            return (t["to"] - t["from"]) / t.get("speed", 1)
        return super().length(take)

    def roll(self, take, a, b=None, say=None, look=None, over=(), gain=None, pad=.4, fill=False):
        """撮り take（試合/名前）の、試合の a 秒から b 秒。over は (絵, 区間の秒, 試合の秒) を受ける。b を省けば語りの長さ。"""
        take = self.pick(take, a)
        t = TAKES[take]
        speed = t.get("speed", 1)
        full, at = self.length(take), (a - t["from"]) / speed
        self._voice(say)
        dur = (b - a) / speed if b is not None else max(1.0, self.v + pad - self.t)
        if at + dur > full + .05 and not fill:
            if b is None:
                self.warnings.append(f"{take} {a:.1f}秒から: 素材が {at + dur - full:.1f} 秒足りない")
            dur = full - at
        path = f"{self.root}/clips/{take}"
        end = a + (full - at) * speed
        return self.put(dur, lambda show, it: (look or plain)(decode(path + ".mp4", at, it.dur)), audio=path + ".wav" if gain is not None else None, audio_from=at, gain=gain or 0,
                        over=[lambda f, u, d, o=o: o(f, u, min(end, a + u * speed)) for o in over], name=f"{take} {a:.1f}")

    def hold(self, take, a, dur=None, say=None, look=None, over=(), pad=.4, zoom=.04):
        """試合の a 秒の 1 コマを止めて、ゆっくり寄る。"""
        take = self.pick(take, a)
        t = TAKES[take]
        at = max(0, (a - t["from"]) / t.get("speed", 1))
        path = f"{self.root}/clips/{take}.mp4"
        return self.put(dur, lambda show, it: (look or plain)(edit.hold(path, at, it.dur, "", zoom)), say=say, pad=pad, over=[lambda f, u, d, o=o: o(f, u, a) for o in over], name=f"{take} {a:.1f} 止め")

    def song(self, track, start, end, gain=-13.0, fade=1.0):
        """曲を start から end まで。足りなければ頭から繰り返す。"""
        with wave.open(f"{self.root}/music/{track}.wav") as w:
            n = w.getnframes() / w.getframerate() - .4
        while start < end - .3:
            stop = min(end, start + n)
            self.songs.append([track, start, stop, 0.0, gain, .05, fade if stop >= end - 1e-6 else .4])
            start = stop

    def hum(self, name, start, end, every, gain):
        while start < end - .1:
            self.sounds.append((name, start, gain))
            start += every


def plain(frames):
    yield from frames


# ---- 館内（幕と、上映の板） ----

TITLES = ("あと二つ", "ツヨシ様の件", "おきなさい、ナロン", "五度の角笛", "　")
KINDS = ("無声映画", "損害査定", "絵本", "講談", "ことばなし")


@functools.lru_cache(None)
def curtain():
    x = np.arange(W // 2 + 60)
    fold = .56 + .30 * np.sin(x / 23.0 + 1.6 * np.sin(x / 140)) + .10 * np.sin(x / 9.0)
    y = np.linspace(1.08, .62, H)[:, None]
    base = np.stack([fold * y * c for c in (168, 22, 30)], 2)
    base += np.random.default_rng(3).normal(0, 3, base.shape)
    fringe = slice(H - 74, H - 34)
    base[fringe] = np.stack([(fold * .7 + .45) * c * np.ones((40, 1)) for c in (206, 160, 74)], 2)
    return base.clip(0, 255).astype(np.uint8)


def drape(f, k):
    """幕。k は開き具合（0 閉じ、1 開き切り）。"""
    if k >= 1:
        return
    c, half = curtain(), W // 2
    s = int(k * (half + 60))
    if half - s > 0:
        f[:, :half - s] = c[:, s:half][:, :half - s]
        f[:, W - (half - s):] = c[:, s:half][:, :half - s][:, ::-1]


def opens(delay=0.0, dur=1.7):
    return lambda f, u, *_: drape(f, 0 if u < delay else ease((u - delay) / dur) ** 1.4)


def closes(at, dur=1.5):
    """区間の at 秒から幕が閉まる。"""
    return lambda f, u, *_: drape(f, 1 - ease((u - at) / dur) if u > at else 1)


@functools.lru_cache(None)
def board(done):
    """本日の上映の板。done 本目まで済み。"""
    w, h = 1240, 760
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((10, 14, w - 1, h - 1), 16, fill=(0, 0, 0, 120))
    d.rounded_rectangle((0, 0, w - 12, h - 14), 16, fill=(38, 28, 22, 255), outline=(206, 162, 84, 255), width=6)
    d.rounded_rectangle((16, 16, w - 28, h - 30), 10, outline=(206, 162, 84, 150), width=2)
    d.text((w / 2 - 6, 42), "本日の上映", font=face(KAISHO, 64), fill=(240, 224, 190, 255), anchor="ma")
    for i, (t, k) in enumerate(zip(TITLES, KINDS)):
        y, on = 156 + i * 108, i == done
        ink = (120, 104, 84, 255) if i < done else (255, 240, 205, 255) if on else (206, 190, 160, 255)
        if on:
            d.rounded_rectangle((44, y - 10, w - 56, y + 88), 10, fill=(112, 28, 26, 255))
        d.text((82, y + 38), KANJI[i], font=face(KAISHO, 56), fill=ink, anchor="lm")
        d.text((190, y + 38), t if t.strip() else "――――――", font=face(KAISHO, 58), fill=ink, anchor="lm")
        d.text((w - 92, y + 40), "済" if i < done else k, font=face(KAISHO, 40), fill=(196, 74, 60, 255) if i < done else ink, anchor="rm")
    return np.asarray(im)


def hall(done, show_board=True, leave=False):
    def draw(f, t, dur):
        drape(f, 0)
        if show_board:
            blend(f, board(done), W / 2, 60 - 900 * (1 - ease(t / .9)) - (900 * ease((t - dur + .6) / .6) if leave else 0), 1, "mt")
    return draw


def sub_hall(f, s, alpha):
    blend(f, yoko(s, 46 if len(s) <= 34 else 40, (255, 250, 238), SANS, 700, 6, (24, 8, 8)), W / 2, H - 66, alpha, "mb")


# ---- 一本目: 無声映画 ----

@functools.lru_cache(None)
def _old():
    rng = np.random.default_rng(1)
    y, x = np.mgrid[-1:1:H * 1j, -1:1:1440j]
    vig = np.clip(1.12 - .55 * (x ** 2 + y ** 2) ** 1.3, .12, 1)
    grain = np.stack([np.asarray(Image.fromarray(rng.normal(128, 40, (H // 2, 720)).clip(0, 255).astype(np.uint8)).resize((1440, H), Image.BILINEAR), np.float32) - 128 for _ in range(6)]) * .32
    return vig.astype(np.float32), grain.astype(np.float32)


def silent(frames, seed=0, center=None):
    """1 秒 20 コマの白黒。4:3、ごみ・傷・揺れ・ちらつき。center（コマ → 二人の真ん中の x）があれば、そこを追って切り取る。"""
    vig, grain = _old()
    rng, out, scratch = np.random.default_rng(seed + 5), None, []
    for i, f in enumerate(frames):
        if i % 3 == 0:
            dx, dy = rng.integers(-2, 3), rng.integers(-2, 3) + (rng.random() < .02) * 14
            if center is None:
                f = f[:, 240:1680]
            else:  # 横 1640 を 1440 に。幅を少し詰めて、二人が端で切れないようにする
                x0 = int(np.clip(center(i) - 820, 0, W - 1640)) & ~1
                f = np.asarray(Image.fromarray(f[:, x0:x0 + 1640]).resize((1440, H), Image.BILINEAR))
            g = np.roll(f, dx, 1).astype(np.float32) @ np.array([.42, .43, .15], np.float32)
            g = np.roll(g, dy, 0)
            g = 255 * np.clip(g / 255, 0, 1) ** .82
            g = np.clip((g - 14) * 1.16, 0, 236) * vig * (1 + rng.normal(0, .028)) + grain[rng.integers(6)] * (.35 + g / 400)
            if rng.random() < .05:
                scratch.append([rng.integers(80, 1360), rng.integers(8, 40), rng.choice([-1, 1])])
            for s in scratch:
                s[0] = int(np.clip(s[0] + rng.integers(-1, 2), 2, 1437))
                s[1] -= 1
                g[:, s[0]:s[0] + 2] += 46 * s[2]
            scratch = [s for s in scratch if s[1] > 0]
            for _ in range(rng.poisson(1.6)):
                x, y, r = rng.integers(10, 1420), rng.integers(10, H - 20), rng.integers(1, 6)
                g[y:y + r * rng.integers(1, 3), x:x + r] = 235 if rng.random() < .6 else 10
            g = g.clip(0, 255)
            out = np.zeros((H, W, 3), np.uint8)
            out[:, 240:1680] = (g[..., None] * np.array([1.0, .97, .90], np.float32)).astype(np.uint8)
        yield out.copy()


def middle(take, at):
    """撮り take の at 秒からの、二人の真ん中の x（なめらかに）。"""
    @functools.lru_cache(None)
    def xs():
        rows = [r for r in csv.reader(open(f"{ROOT}/clips/{take}.track.csv", encoding="utf-8")) if len(r) > 9]
        x = np.array([np.clip((float(r[2]) + float(r[8])) / 2, 0, W) for r in rows])
        k = np.ones(61) / 61
        return np.convolve(np.pad(x, 30, mode="edge"), k, "valid")
    return lambda i: xs()[min(len(xs()) - 1, int(at * FPS) + i)]


def title_silent(lines, small=""):
    """字幕の札（黒地に白の縦書き、飾り枠）。"""
    def draw(f, t, dur):
        f[:] = 12
        for m, w in ((46, 5), (60, 2)):
            for x0, y0, x1, y1 in ((240 + m, m, 1680 - m, m + w), (240 + m, H - m - w, 1680 - m, H - m), (240 + m, m, 240 + m + w, H - m), (1680 - m - w, m, 1680 - m, H - m)):
                f[y0:y1, x0:x1] = 200
        n = len(lines)
        for i, s in enumerate(lines):
            blend(f, tate(s, 260 if len(s) == 1 else 128, (238, 238, 238), GYOSHO), 960 + (n / 2 - i - .5) * 210, H / 2, 1, "mm")
        if small:
            blend(f, tate(small, 44, (190, 190, 190), GYOSHO), 380, H - 130, 1, "mb")
    return draw


def framed(draw, look, seed=0):
    """描いた画面を、その映画の見た目に通す（put に渡す make）。"""
    def make(show, it):
        def raw():
            for i in range(int(round(it.dur * FPS))):
                f = np.empty((H, W, 3), np.uint8)
                f[:] = 0
                draw(f, i / FPS, it.dur)
                yield f
        yield from look(raw())
    return make


def sub_silent(f, s, alpha):
    p = tate(s, 50, (240, 236, 224), KYOKASHO, 18, lead=1.35)
    blend(f, p, 1804, 70, alpha, "mt")


def count_left(down, stops=HORN):
    """左の黒みに、数えを漢数字で出す。ホーンの間は止まる。"""
    def o(f, u, t):
        n = counted(t, down)
        if n >= 1:
            fresh = min(1, max(0, (elapsed(t, down) / COUNT - n) * 3))
            blend(f, tate(KANJI[min(n, 10) - 1], int(150), (240, 236, 224), GYOSHO), 120, H / 2 - 20, .55 + .45 * fresh if t < HORN[0] or t > HORN[1] else .5, "mm")
    return o


def elapsed(t, down):
    """倒れてから数えに入った秒（ホーンからホーンの間は進まない）。"""
    s = t - down
    for a, b in ((HORN[0], HORN[1]), (HORN[2], HORN[3])):
        if t > a > down:
            s -= min(t, b) - a
    return max(0.0, s)


def counted(t, down):
    return min(10, int(elapsed(t, down) / COUNT + 1e-3))


# ---- 二本目: 査定 ----

HITS = {}


def hits(by):
    if not HITS:
        for r in csv.DictReader(open(f"{ROOT}/clinic/satei.hits.csv", encoding="utf-8")):
            if r["kind"] in ("WeaponHit", "Hit"):
                HITS.setdefault(r["attacker"], []).append(float(r["time"]))
    return HITS.get(by, [])


DAMAGE = [(25.03, "0:25", "前腕", "切断", 62.0), (42.58, "0:42", "上腕", "切断", 64.0), (79.81, "1:19", "前腕", "切断", 131.0), (107.61, "1:47", "上腕", "骨折", 132.0), (111.78, "1:51", "頭部", "意識なし", None)]
SUMI, KEI, SHU = (44, 48, 56), (150, 160, 170), (196, 44, 36)


@functools.lru_cache(None)
def desk():
    """書類の地: 淡い紙・見出し・右の用紙。"""
    rng = np.random.default_rng(4)
    a = np.empty((H, W, 3), np.float32)
    a[:] = (226, 231, 232)
    a += rng.normal(0, 1.6, (H, W, 1))
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, W, 74), fill=(58, 92, 104))
    d.text((60, 37), "檻傷害保険　損害査定の記録", font=face(SANS, 36, 700), fill=(245, 248, 248), anchor="lm")
    d.text((W - 60, 37), "映像は証拠として保存されます", font=face(SANS, 24, 500), fill=(200, 216, 220), anchor="rm")
    d.rectangle((1312, 108, 1868, 1034), fill=(196, 202, 204))
    d.rectangle((1304, 100, 1860, 1026), fill=(252, 252, 248))
    d.text((1582, 146), "損 害 査 定 書", font=face(SERIF, 42, 700), fill=SUMI, anchor="mm")
    for y in (190, 250, 310, 400, 490, 536, 606, 676, 746, 816, 886, 996):
        d.line((1334, y, 1830, y), fill=KEI, width=2)
    d.line((1334, 190, 1334, 996), fill=KEI, width=2), d.line((1830, 190, 1830, 996), fill=KEI, width=2)
    d.line((1480, 190, 1480, 490), fill=KEI, width=2)
    for y, s in ((220, "契約者"), (280, "相手方"), (355, "被弾"), (445, "お返し")):
        d.text((1407, y), s, font=face(SANS, 28, 600), fill=(90, 100, 108), anchor="mm")
    d.text((1354, 513), "時刻", font=face(SANS, 22, 600), fill=(90, 100, 108), anchor="lm")
    d.text((1460, 513), "損害", font=face(SANS, 22, 600), fill=(90, 100, 108), anchor="lm")
    d.text((1354, 941), "数え", font=face(SANS, 28, 600), fill=(90, 100, 108), anchor="lm")
    return np.asarray(im)


@functools.lru_cache(None)
def hanko(s, size=34, color=SHU):
    f = face(SERIF, size, 800)
    w = int(f.getlength(s)) + 30
    im = Image.new("RGBA", (w + 8, size + 34), color + (0,))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((4, 4, w + 2, size + 28), 8, outline=color + (235,), width=4)
    d.text((w / 2 + 3, size / 2 + 15), s, font=f, fill=color + (235,), anchor="mm")
    return np.asarray(im.rotate(5, Image.BICUBIC, expand=True))


def satei(frames):
    d = desk()
    for f in frames:
        small = np.asarray(Image.fromarray(f).resize((1200, 675), Image.BILINEAR, reducing_gap=1.5))
        o = d.copy()
        o[118:797, 58:1262] = (120, 132, 138)
        o[120:795, 60:1260] = small
        yield o


def form(f, u, t):
    """右の用紙に、試合の t 秒までに分かったことを書く。"""
    blend(f, yoko("ツヨシ様（27）", 32, SUMI, SANS, 600), 1500, 200)
    if t > -5:
        blend(f, yoko("ダイチ様（31）", 32, SUMI, SANS, 600), 1500, 260)
    n, m = sum(x <= t for x in hits("blue")), sum(x <= t for x in hits("red"))
    blend(f, yoko(f"{n} 発", 58, SHU if n and t - max(x for x in hits("blue") if x <= t) < .12 else SUMI, SANS, 800), 1806, 356, 1, "rm")
    blend(f, yoko(f"{m} 発", 44, SUMI, SANS, 700), 1806, 446, 1, "rm")
    for i, (at, clock, part, what, back) in enumerate(DAMAGE):
        if t >= at:
            y, a = 571 + 70 * i, min(1, (t - at) * 6 + .2)
            blend(f, yoko(clock, 28, SUMI, SANS, 500), 1346, y, a, "lm")
            blend(f, yoko(f"{part}　{what}", 34, SUMI, SANS, 700), 1448, y, a, "lm")
            if back and t >= back:
                blend(f, hanko("対象外", 26), 1816, y, min(1, (t - back) * 5), "rm")
    c = counted(t, 112.17)
    if c >= 1:
        for k in range(10):
            box(f, 1450 + k * 36, 918, 1450 + k * 36 + 28, 964, SHU if k < c else (222, 226, 228))


def sub_satei(f, s, alpha):
    blend(f, yoko(s, 40 if len(s) <= 28 else 34, SUMI, SANS, 700, 5, (240, 243, 243)), 660, 916, alpha, "mm")


def sub_verdict(f, s, alpha):
    blend(f, yoko(s, 42 if len(s) <= 34 else 36, SUMI, SANS, 700, 5, (226, 231, 232)), W / 2, 1022, alpha, "mm")


def verdict(cues):
    """査定の結果の 1 枚。cues は行が入る秒。"""
    def draw(f, t, dur):
        f[:] = desk()[80, 40]
        box(f, 368, 42, 1568, 972, (190, 197, 200))
        box(f, 356, 30, 1556, 960, (252, 252, 248))
        blend(f, yoko("査 定 結 果", 60, SUMI, SERIF, 700), W / 2 - 4, 48, 1, "mt")
        rows = [("当たった数", "ダイチ様から 153 発 ／ ツヨシ様から 5 発"), ("損害", "前腕 2 本・上腕 1 本（また生えます）"), ("お支払い", "0 円"), ("過失の割合", "ツヨシ様 10 ： ダイチ様 0"), ("理由", "最後まで、お逃げにならなかったため")]
        for i, (k, v) in enumerate(rows):
            y = 180 + i * 122
            box(f, 420, y + 104, 1492, y + 106, KEI)
            blend(f, yoko(k, 34, (90, 100, 108), SANS, 600), 432, y + 54, 1, "lm")
            if t >= cues[i]:
                blend(f, yoko(v, 38 if i != 2 else 56, SUMI, SANS, 700), 700, y + 54, min(1, (t - cues[i]) * 5), "lm")
        if t >= cues[5]:
            k = 1 + .7 * max(0, 1 - (t - cues[5]) / .14)
            p = np.asarray(Image.fromarray(hanko("示 談", 92)).resize([int(x * k) for x in hanko("示 談", 92).shape[1::-1]], Image.BILINEAR))
            blend(f, p, 1360, 862, min(1, (t - cues[5]) * 9), "mm")
    return draw


# ---- 三本目: 絵本 ----

@functools.lru_cache(None)
def _book():
    rng = np.random.default_rng(9)
    def cloud(n, k):
        return np.asarray(Image.fromarray(rng.normal(128, 50, (H // n + 1, W // n + 1)).clip(0, 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255 - .5 if k is None else None
    tooth = cloud(2, None) * .10 + cloud(5, None) * .06 + cloud(40, None) * .05
    page = (np.array([250, 243, 226], np.float32) * (1 + tooth[..., None] * .5)).clip(0, 255)
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    edge = np.minimum.reduce([x - 190, 1730 - x, y - 56, 900 - y]) + cloud(24, None) * 46 + cloud(7, None) * 16  # 絵の具の、むらのある端
    mask = np.clip(edge / 10, 0, 1)[..., None]
    return page, (1 + tooth * 1.5)[..., None], mask


def ehon(frames, step=6):
    """水彩の絵: 小さくして同じ色を寄せ、明るい絵の具の色にして、紙の目を乗せる。1 秒 10 コマ。"""
    page, tooth, mask = _book()
    out = None
    for i, f in enumerate(frames):
        if i % step == 0:
            im = Image.fromarray(f).resize((640, 360), Image.BOX).filter(ImageFilter.ModeFilter(5)).filter(ImageFilter.MedianFilter(3))
            a = np.asarray(im, np.float32) / 255
            lum = a.max(2, keepdims=True)
            a = a / np.maximum(lum, .02) * np.clip(lum, 0, 1) ** .55            # 暗い所を起こす
            a = a.mean(2, keepdims=True) + (a - a.mean(2, keepdims=True)) * 1.25
            a = np.round(a.clip(0, 1) * 9) / 9 * .84 + .16                      # 絵の具の段と、紙の白
            g = a.mean(2)
            line = np.clip((np.abs(np.diff(g, axis=0, prepend=g[:1])) + np.abs(np.diff(g, axis=1, prepend=g[:, :1])) - .13) * 3.2, 0, .6)[..., None]
            a = a * (1 - line) + np.array([.30, .22, .20], np.float32) * line
            big = np.asarray(Image.fromarray((a.clip(0, 1) * 255).astype(np.uint8)).resize((1540, 866), Image.BICUBIC).filter(ImageFilter.GaussianBlur(1.1)), np.float32)
            o = page.copy()
            pic = o[46:912, 190:1730]
            m = mask[46:912, 190:1730]
            pic[:] = pic * (1 - m) + (big * tooth[46:912, 190:1730]) * m
            out = o.clip(0, 255).astype(np.uint8)
        yield out.copy()


CHA = (86, 62, 50)


def sub_ehon(f, s, alpha):
    blend(f, yoko(s, 60 if len(s) < 24 else 50, CHA, MARU), W / 2, 984, alpha, "mm")


@functools.lru_cache(None)
def sheep(r=44):
    im = Image.new("RGBA", (r * 12, r * 10), (255, 252, 244, 0))
    d, k = ImageDraw.Draw(im), r / 10
    for x in (38, 50, 70, 82):
        d.line((x * k, 60 * k, x * k, 84 * k), fill=CHA + (255,), width=int(4 * k))
    for x, y, q in ((40, 46, 18), (58, 36, 20), (78, 44, 18), (50, 56, 18), (70, 58, 18), (60, 48, 24)):
        d.ellipse(((x - q - 2) * k, (y - q - 2) * k, (x + q + 2) * k, (y + q + 2) * k), fill=CHA + (255,))
    for x, y, q in ((40, 46, 18), (58, 36, 20), (78, 44, 18), (50, 56, 18), (70, 58, 18), (60, 48, 24)):
        d.ellipse(((x - q) * k, (y - q) * k, (x + q) * k, (y + q) * k), fill=(255, 252, 244, 255))
    d.ellipse((12 * k, 36 * k, 38 * k, 64 * k), fill=CHA + (255,))
    d.arc((17 * k, 44 * k, 25 * k, 52 * k), 0, 180, fill=(255, 252, 244, 255), width=int(1.6 * k)), d.arc((27 * k, 44 * k, 34 * k, 52 * k), 0, 180, fill=(255, 252, 244, 255), width=int(1.6 * k))
    return np.asarray(im.resize((168, 140), Image.LANCZOS))


def flock(*downs):
    """数えを羊で出す。downs は (倒れた秒, 目が覚めた秒, 0 左 / 1 右)。"""
    def o(f, u, t):
        for down, wake, side in downs:
            if down < t < wake:
                for k in range(counted(t, down)):
                    fresh = max(0, 1 - (elapsed(t, down) - (k + 1) * COUNT) / .35)
                    x = 290 + k * 128 if side == 0 else W - 290 - k * 128
                    blend(f, sheep(), x, 128 - 60 * math.sin(math.pi * fresh) * (fresh > 0), 1, "mm")
    return o


def cover(draw):
    page, _, _ = _book()

    def d(f, t, dur):
        f[:] = page.astype(np.uint8)
        draw(f, t, dur)
    return d


# ---- 四本目: 講談 ----

@functools.lru_cache(None)
def _gold():
    rng = np.random.default_rng(12)
    leaf = np.asarray(Image.fromarray(rng.normal(150, 34, (12, 16)).clip(0, 255).astype(np.uint8)).resize((W, H), Image.NEAREST), np.float32) / 150
    fine = np.asarray(Image.fromarray(rng.normal(128, 40, (H // 6, W // 6)).clip(0, 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 128
    a = np.array([196, 152, 68], np.float32) * (leaf * .3 + fine * .25 + .45)[..., None]
    a[84:92] = a[H - 92:H - 84] = (60, 18, 14)
    return a.clip(0, 255).astype(np.uint8)


PAPER = 1642  # 詞書の紙の左の端


def scroll(frames):
    """金箔の巻物の中の絵。色は少し温かく、影は墨へ寄せる。絵は切らずに帯の内側へ縮め、空いた右側を詞書の紙にする。"""
    g = _gold().copy()
    box(g, 38, 92, W - 38, H - 92, (60, 18, 14))
    box(g, PAPER, 92, W - 44, H - 92, (244, 234, 206))
    lut = np.stack([np.clip((np.arange(256) / 255.0) ** p * 255 * k + b, 0, 255) for p, k, b in ((.92, 1.04, 5), (1.0, .98, 3), (1.12, .90, 4))], 1).astype(np.uint8)
    for f in frames:
        o = g.copy()
        c = np.asarray(Image.fromarray(f).resize((PAPER - 50, H - 184), Image.BILINEAR))
        o[92:H - 92, 44:PAPER - 6] = np.stack([lut[c[..., i], i] for i in range(3)], 2)
        yield o


def sub_kodan(f, s, alpha):
    size = 58
    while True:
        p = tate(s, size, (34, 24, 20), KAISHO, 14, lead=1.36)
        if p.shape[0] <= H - 184 - 60 and p.shape[1] <= W - 44 - PAPER - 24:
            break
        size -= 2
    if (f[600, W - 60] < 120).all():  # 題の札の上では、紙が無いので短冊を敷く
        box(f, PAPER, 92, W - 44, H - 92, (244, 234, 206), alpha)
    blend(f, p, (PAPER + W - 44) / 2 + p.shape[1] / 2, 128, alpha, "rt")


def brush(big, small="", dark=True):
    """墨の一筆の札（第○席）。"""
    def draw(f, t, dur):
        f[:] = _gold()
        box(f, 0, 92, W, H - 92, (28, 20, 18))
        k = ease(t / .25)
        blend(f, tate(big, 150, (244, 232, 200), GYOSHO), W / 2 + (70 if small else 0), H / 2 + 6, k, "mm")
        if small:
            blend(f, tate(small, 54, (206, 162, 84), GYOSHO), W / 2 - 130, H / 2 + 40, ease((t - .3) / .4), "mm")
    return draw


# ---- 五本目: ことばなし ----

@functools.lru_cache(None)
def _ring(color, n, size=190):
    s = 4
    im = Image.new("RGBA", (size * s, size * s), color + (0,))
    d = ImageDraw.Draw(im)
    for k in range(10):
        a0 = -90 + 36 * k + 3
        d.arc((8 * s, 8 * s, (size - 8) * s, (size - 8) * s), a0, a0 + 30, fill=color + (255 if k < n else 60,), width=(22 if k < n else 8) * s)
    return np.asarray(im.resize((size, size), Image.LANCZOS))


RINGS = ((48.12, (226, 66, 52), 170), (33.55, (74, 128, 232), W - 170))


def meters(f, u, t):
    """二人ぶんの数えの丸と、ホーンまでの線。ことばは使わない。"""
    left = max(0, 1 - t / HORN[0])
    box(f, W / 2 - 860 * left, 30, W / 2 + 860 * left, 36, (236, 232, 222), .85)
    for down, color, x in RINGS:
        if t >= down:
            blend(f, _ring(color, counted(t, down)), x, H - 160, min(1, (t - down) * 2), "mm")


# ---- 並べる ----

s = Film(ROOT)
s.lines = {k: v[0] for k, v in LINES.items()}
Film.subtitles = {"katsuben": sub_silent, "satei": sub_satei, "satei_c": sub_verdict, "ehon": sub_ehon, "kodan": sub_kodan}


def interlude(name, done, *lines, buzzer=True):
    """幕間: 板を出して、放送。最後にブザー。"""
    s.chapter(name)
    a = s.t
    s.sound("ding", .25, -10)
    s.card(None, hall(done, leave=True), say=[(lines[0], 1.3), *lines[1:]], pad=.9)
    s.song("foyer", a + .2, s.t + .2, -17)
    if buzzer:
        s.sound("buzzer", .1, -3)
        s.card(2.5, hall(done, False))


def opening():
    s.chapter("hall_open")
    a = s.t
    s.card(None, hall(0, False), say=[("a01", 1.2)], pad=.3)
    s.card(None, hall(0), say=["a02"], pad=.5)
    s.card(None, hall(0, False), say=["a03", "a04"], over=[rules], pad=.6)
    s.card(None, hall(0, leave=True), say=["a05", "a06"], pad=.9)
    s.song("foyer", a, s.t, -17)
    s.sound("buzzer", .1, -3)
    s.card(2.5, hall(0, False))


def rules(f, t, dur):
    a = ease(t / .4) * ease((dur - t) / .4)
    for i, (x, w) in enumerate((("気を失って　十", 0), ("死", 0))):
        if t > .5 + 3.4 * i:
            blend(f, yoko(x, 120, (255, 244, 214), KAISHO, 700, 8, (50, 8, 10)), W / 2, 330 + 230 * i, a * ease((t - .5 - 3.4 * i) / .3), "mm")


def katsuben():
    k = "katsuben/"

    def R(take, a, b=None, say=None, **kw):
        t = TAKES[k + take]
        s.roll(k + take, a, b, say, look=functools.partial(silent, seed=int(a * 10), center=middle(k + take, (a - t["from"]) / t.get("speed", 1)) if t["on"] == "pair" else None), **kw)
    s.chapter("katsuben_a")
    top = s.t
    s.put(4.2, framed(title_silent(["あと二つ"], "剣戟"), silent), over=[opens(.2)], name="題")
    R("tapeR", 0, None, ["b01"], fill=True)
    R("tapeB", 0, None, ["b02"], fill=True)
    s.song("rag", top + .6, s.t, -14)
    quiet = s.t
    R("A", 0, 4.75, [("b03", .9)])
    s.song("creep", quiet, s.t, -13, .3)
    fast = s.t
    R("A", 4.75, 10.4, [("b04", 0), ("b05", 1.0)])
    R("s5", 4.95, None, ["b06"], fill=True, pad=.5)
    s.put(2.6, framed(title_silent(["斬れども", "斬られども"]), silent), name="札")
    R("A", 14.5, 20.45)
    R("s20", 20.5, None, ["b07"], fill=True, pad=.4)
    R("B", 22.4, 27.2)
    R("A", 27.2, 34.6, [("b08", .9)])
    s.chapter("katsuben_b")
    s.song("hurry", fast, s.t, -13, .2)
    slow = s.t
    R("s35", 34.8, None, [("b09", .6), "b10"], fill=True, pad=.3)
    R("fallB", 35.6, 41.6, [("b11", .4)], over=[count_left(35.467)])
    s.song("creep", slow, s.t, -12, .3)
    rise = s.t
    R("Jin", 41.6, 47.9, [("b12", .1), ("b13", 3.9)], over=[count_left(35.467)])
    R("A", 47.9, 50.35, over=[count_left(35.467)])
    s.song("hurry", rise, s.t, -13, .2)
    rest = s.t
    R("restB", 50.35, 67.35, [("b14", .1), "b15", ("b16", 10.2), ("b17", 15.4)], over=[count_left(35.467)])
    s.song("lament", rest, s.t + 1.2, -12, .6)
    R("A", 67.35, 71.6, [("b18", -.9)], over=[count_left(35.467)])
    end = s.t
    s.put(None, framed(title_silent(["終"]), silent), say=[("b19", .5)], pad=1.6, over=[], name="終")
    s.items[-1].over.append(closes(s.items[-1].dur - 1.5))
    s.song("rag", end, s.t, -14)
    s.hum("projector", top, s.t, 1.99, -9)


def satei_film():
    k = "satei/"
    R = lambda take, a, b=None, say=None, gain=-9, **kw: s.roll(k + take, a, b, say, look=satei, over=[form], gain=gain, **kw)
    s.chapter("satei_a")
    top = s.t
    s.put(None, framed(lambda f, t, d: f.__setitem__(slice(None), 40), satei), say=[("s01", 1.4)], over=[lambda f, u, d: (blend(f, yoko("ツヨシ様の件", 76, (236, 240, 240), SERIF), 660, 400, ease(u / .6), "mm"), blend(f, yoko("事故の映像を読み込んでいます", 30, (170, 180, 184), SANS, 500), 660, 520, .6 + .4 * math.sin(u * 4), "mm")), opens(.1)], name="題")
    R("tapeR", 0, None, ["s02"], gain=None, fill=True)
    R("tapeB", 0, None, ["s03"], gain=None, fill=True)
    R("A", 0, 24.7, [("s04", 4.3), ("s05", 22.7 - 4.4)])
    R("s25", 24.7, None, ["s06"], fill=True)
    s.sound("print", .4, 0, last=True)
    R("A", 25.6, None, ["s07"], pad=1.2)
    R("R", 38.6, 42.2)
    R("s42", 42.2, None, ["s08"], fill=True)
    s.sound("print", .4, 0, last=True)
    R("A", 43.2, 50.4)
    R("rest1", 50.4, 67.55, [("s09", .8), ("s10", 9.0)])
    for x in (62.0, 64.0):
        s.sound("stamp", x - 50.4, -6, last=True)
    s.chapter("satei_b")
    R("A", 71.5, 79.4)
    R("s79", 79.4, None, ["s11"], fill=True)
    s.sound("print", .4, 0, last=True)
    R("A", 80.4, None, [("s12", 1.0)], pad=3.0)
    R("R2", 101.5, 107.2)
    R("s107", 107.2, None, [("s13", .8)], fill=True, pad=1.0)
    s.sound("print", .4, 0, last=True)
    R("s111", 111.5, None, [("s14", .6)], fill=True)
    s.sound("print", .4, 0, last=True)
    R("A", 112.7, 117.7)
    R("rest2", 117.8, 134.6, [("s15", .2), ("s16", 9.2)])
    for x in (131.0, 132.0):
        s.sound("stamp", x - 117.8, -6, last=True)
    R("A", 134.8, 146.6, [("s17", 7.6)])
    s.chapter("satei_c")
    s._voice([("s18", .8), "s19", "s20", "s21", "s22"])
    at = {n: a - s.t for n, a, _ in s.says[-5:]}
    cues = [at["s18"] + 1.8, at["s19"], at["s19"] + 4.6, at["s20"] + .2, at["s20"] + 3.6, at["s22"] + .3]
    s.card(s.v + 2.2 - s.t, verdict(cues))
    for c in cues[:5]:
        s.sound("print", c, -2, last=True)
    s.sound("stamp", cues[5], -5, last=True)
    s.items[-1].over.append(closes(s.items[-1].dur - 1.5))
    s.song("lounge", top + .8, s.t, -15)


def ehon_film():
    k = "ehon/"
    birds = flock((21.967, 36.77, 0), (48.567, 60.0, 0), (110.7, 126.2, 1), (113.45, 999, 0))
    R = lambda take, a, b=None, say=None, **kw: s.roll(k + take, a, b, say, look=ehon, over=[birds], gain=-14, **kw)
    P = lambda take, a, say, dur=None, **kw: s.hold(k + take, a, dur, say, look=lambda fr: ehon(fr, 12), over=[birds], **kw)
    page = lambda: s.sound("page", -.15, 0)
    s.chapter("ehon_a")
    top = s.t
    s.hold(k + "N1", 30, None, ["e01"], look=lambda fr: ehon(fr, 12), pad=2.0, over=[lambda f, u, t: (box(f, 0, 906, W, H, (250, 243, 226)), blend(f, yoko("さく・え　　おり", 34, CHA, MARU), W / 2, 60, 0, "mm")), opens(.1)])
    page(), R("tapeR", 0, None, [("e02", .8)], fill=True, pad=1.2)
    page(), R("A", 8.0, None, [("e03", .8)], pad=1.0)
    page(), R("A", 19.3, None, [("e04", 2.6)], pad=.3)
    R("N1", 25.0, 35.2, [("e05", .3)])
    R("N1", 35.2, 42.0, [("e06", .1), ("e07", 2.7)], fill=True)
    s.v = max(s.v, s.t - .4)
    page(), R("A", 42.6, 47.4, [("e08", .7)])
    page(), R("N2", 47.4, 50.3, [("e09", 1.2)])
    R("N2", 50.35, 59.2, [("e10", .1)])
    R("N2", 59.2, None, [("e11", 1.0)], pad=1.3)
    s.chapter("ehon_b")
    page(), R("A", 84.0, None, [("e12", .7)], pad=.5)
    page(), R("A", 108.4, 110.62, [("e13", 1.85)])
    R("V3", 110.62, 111.4)
    P("V3", 111.4, ["e14"], pad=.5)
    page(), P("A", 111.6, [("e15", .5)], pad=.1)
    R("A", 111.6, 113.35)
    R("N3", 113.35, 114.1, [("e16", .2)])
    P("N3", 114.1, [("e17", .5)], pad=.6)
    page(), R("T", 114.1, 117.7, [("e18", 1.2)])
    R("T", 117.7, 119.3, [("e19", .1)])
    page(), R("V3", 128.4, 132.4)
    page(), R("N3", 132.4, 147.3, [("e20", .2), *[(f"e{20 + i}", 134.7 + (i + 2) * COUNT - (117.7 - 113.45) - 132.4 - .05) for i in range(1, 9)]])
    s.song("box", top + 1.0, s.t - 1.5, -15, 2.5)
    calm = s.t
    P("N3", 147.4, [("e29", 1.0)], pad=1.6)
    s.chapter("ehon_c")
    page(), s.card(None, cover(lambda f, t, d: (blend(f, yoko("おしまい", 150, CHA, MARU), W / 2, 430, ease(t / .5), "mm"), blend(f, sheep(), W / 2, 640, 1, "mm"))), say=[("e30", .6), ("e31", 2.2)], pad=2.0)
    s.items[-1].over.append(closes(s.items[-1].dur - 1.5))
    s.song("box_slow", calm, s.t, -15)


def kodan_film():
    k = "kodan/"
    R = lambda take, a, b=None, say=None, gain=-6, **kw: s.roll(k + take, a, b, say, look=scroll, gain=gain, **kw)
    P = lambda take, a, say, dur=None, **kw: s.hold(k + take, a, dur, say, look=scroll, **kw)
    pan = lambda at=0.0: s.sound("hariogi", at, 0)

    def seat(n):
        pan(.05), pan(.32)
        s.card(1.7, brush(f"第{KANJI[n - 1]}席"))
    s.chapter("kodan_a")
    top = s.t
    pan(1.7), pan(2.0)
    s.card(None, brush("五度の角笛", "講談"), say=[("k01", 2.2)], over=[opens(.1)], pad=.5)
    pan(), R("tapeR", 0, None, ["k02"], gain=None, fill=True)
    pan(), R("tapeB", 0, None, ["k03"], gain=None, fill=True)
    P("A", .1, ["k04"], pad=.1)
    R("A", .1, 4.2, ["k05"])
    s.song("yose", top + 2.2, s.t, -15, .3)
    beat = s.t
    pan(), R("s4", 4.2, None, [("k06", .3)], fill=True)
    R("A", 5.1, 6.9)
    pan(), R("s7", 6.9, None, [("k07", .3)], fill=True, pad=.1)
    pan(.2), P("s7", 7.75, [("k08", .7)], pad=.5)
    R("A", 7.8, None, [("k09", .8)], pad=1.6)
    R("B", 28.6, 34.1)
    pan(), R("s34", 34.1, 34.9, [("k10", .2)])
    pan(), R("s40", 39.7, None, fill=True, pad=.4)
    R("A", 46.2, 50.35)
    R("rest1R", 50.4, None, [("k11", .5), "k12"], pad=.4)
    R("rest1K", 62.6, 66.4)
    s.chapter("kodan_b")
    seat(2)
    R("A", 84.0, None, [("k13", 1.2)], pad=2.6)
    R("B", 113.6, 117.7)
    R("A", 117.7, None, [("k14", .3)], pad=.8)
    seat(3)
    R("B", 146.0, None, [("k15", 1.2)], pad=1.6)
    R("A", 182.2, 185.05)
    R("A", 185.05, None, [("k16", .3)], pad=.8)
    seat(4)
    R("A", 214.0, None, [("k17", 1.2)], pad=2.2)
    R("B", 248.8, 252.4)
    s.song("drums", beat, s.t, -14, 1.5)
    R("rest4R", 253.9, 269.4, [("k18", .6), ("k19", 7.0)])
    s.chapter("kodan_c")
    seat(5)
    last = s.t
    R("A", 269.4, 275.2)
    pan(), R("s275", 275.2, 277.4, [("k20", .3), "k21"], fill=True)
    R("fallG", 277.4, 280.9, [("k22", .1), ("k23", 2.7)])
    R("A", 285.6, 299.2, [("k24", .4)])
    R("B", 299.2, 305.6, [("k25", 1.5)])
    R("A", 312.6, 319.75)
    s.song("drums", last, s.t, -12, .3)
    out = s.t
    pan(.1), R("endR", 319.75, 321.95, [("k26", .3)], fill=True)
    P("A", 321.0, ["k27"], pad=.5)
    P("endR", 321.9, [("k28", .4), ("k29", 8.6)], pad=1.9)
    pan(-.9)
    s.items[-1].over.append(closes(s.items[-1].dur - 1.5))
    s.song("yose", out + 2.0, s.t, -17)


def mugon():
    s.chapter("mugon")
    s.card(3.0, lambda f, t, d: None, back=(0, 0, 0), over=[opens(.1)])
    R = lambda take, a, b, gain=1.0: s.roll("mugon/" + take, a, b, over=[meters], gain=gain)
    R("M", 0, 40.0)
    R("T", 40.0, 50.33)
    s.hold("mugon/T", 50.33, 5.0, over=[meters], zoom=.05)
    s.card(2.6, lambda f, t, d: None, back=(0, 0, 0))


def closing():
    s.chapter("hall_close")
    a = s.t
    s.card(None, hall(5, False), say=[("z01", 1.6), "z02"], pad=.8)
    s.card(None, hall(5), say=["z03", "z04"], pad=2.4)
    s.song("foyer", a + 8.5, s.t, -16)
    s.card(1.2, lambda f, t, d: (drape(f, 0), edit.dim(f, 1 - t / 1.1)))


opening()
katsuben()
interlude("hall_1", 1, "m1", "m1b")
satei_film()
interlude("hall_2", 2, "m2", "m2b")
ehon_film()
interlude("hall_3", 3, "m3", "m3b")
kodan_film()
interlude("hall_4", 4, "m4", "m4b", "m4c")
mugon()
closing()

if __name__ == "__main__":
    main(s, LINES)
