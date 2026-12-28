"""番組を組み立てる道具: 撮った素材・語り・音楽を時間の上に並べ、章ごとの絵と音を書いて 1 本にする。

番組の中身は tools/feature/shows/*.py が Show に並べる。ここには番組の言葉を書かない。
絵は 1920x1080・60 fps。章ごとに別のプロセスで書けるので、直した章だけ作り直せる。
"""
import hashlib
import json
import math
import os
import subprocess
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H, FPS, SR = 1920, 1080, 60, 48000
INK, PAPER, RED, BLUE, GOLD, DIM = (14, 13, 12), (241, 236, 224), (216, 54, 42), (46, 104, 214), (214, 170, 86), (96, 90, 82)
SERIF, SANS = "C:/Windows/Fonts/NotoSerifJP-VF.ttf", "C:/Windows/Fonts/NotoSansJP-VF.ttf"
_fonts, _patches = {}, {}


def font(size, face=SERIF, weight=700):
    key = (size, face, weight)
    if key not in _fonts:
        f = ImageFont.truetype(face, size)
        if "-VF" in face:  # 太さを変えられる字だけ
            f.set_variation_by_axes([weight])
        elif "bahnschrift" in face.lower():  # 数字の字体: 太さと幅
            f.set_variation_by_axes([min(700, weight), 100])
        _fonts[key] = f
    return _fonts[key]


def ease(x):
    x = min(1.0, max(0.0, x))
    return 1 - (1 - x) ** 3


def text(s, size, color=PAPER, face=SERIF, weight=700, stroke=0, stroke_color=INK, spacing=0.0, vertical=False, shadow=0):
    """文字を透明な板に描く（同じ物は覚えておく）。spacing は字の間 [字の大きさの比]。"""
    key = (s, size, color, face, weight, stroke, stroke_color, spacing, vertical, shadow)
    if key in _patches:
        return _patches[key]
    f, m = font(size, face, weight), stroke + shadow + 6
    gap = size * spacing
    widths = [f.getlength(c) for c in s] if (spacing or vertical) else None
    if vertical:
        w, h = int(size * 1.3) + 2 * m, int(len(s) * (size * 1.08 + gap) + size * .45) + 2 * m
    else:
        w = int(sum(widths) + gap * (len(s) - 1) if widths else f.getlength(s)) + 2 * m
        h = int(size * 1.5) + 2 * m
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    def put(dx, dy, fill, st, sf):
        if vertical:
            y = m
            for c in s:
                if c in "ー―…":
                    g = Image.new("RGBA", (int(size * 1.5), int(size * 1.5)), (0, 0, 0, 0))
                    ImageDraw.Draw(g).text((size * .75, size * .75), c, font=f, fill=fill, anchor="mm")
                    im.alpha_composite(g.rotate(-90), (max(0, int(w / 2 - size * .75 + dx)), max(0, int(y + size * .92 - size * .75 + dy))))
                else:
                    small = size * .1 if c in "ぁぃぅぇぉっゃゅょァィゥェォッャュョ" else 0  # 縦書きの小さい仮名は、右上へ寄る
                    d.text((w / 2 + dx + small, y + dy - small), c, font=f, fill=fill, anchor="ma", stroke_width=st, stroke_fill=sf)
                y += size * 1.08 + gap
        elif widths:
            x = m
            for c, cw in zip(s, widths):
                d.text((x + dx, m + dy), c, font=f, fill=fill, stroke_width=st, stroke_fill=sf)
                x += cw + gap
        else:
            d.text((m + dx, m + dy), s, font=f, fill=fill, stroke_width=st, stroke_fill=sf)

    if shadow:
        put(shadow * .6, shadow * .6, (0, 0, 0, 150), stroke, (0, 0, 0, 150))
    put(0, 0, color + (255,), stroke, stroke_color + (255,))
    a = np.asarray(im)
    _patches[key] = a
    return a


def blend(frame, patch, x, y, alpha=1.0, anchor="lt"):
    """透明な板を絵へ重ねる。anchor は横 l/m/r と縦 t/m/b。"""
    if alpha <= 0.003:
        return
    h, w = patch.shape[:2]
    x = int(round(x - {"l": 0, "m": w / 2, "r": w}[anchor[0]]))
    y = int(round(y - {"t": 0, "m": h / 2, "b": h}[anchor[1]]))
    x0, y0, x1, y1 = max(0, x), max(0, y), min(frame.shape[1], x + w), min(frame.shape[0], y + h)
    if x0 >= x1 or y0 >= y1:
        return
    p = patch[y0 - y:y1 - y, x0 - x:x1 - x]
    a = (p[..., 3:4].astype(np.uint16) * int(alpha * 256)) >> 8
    r = frame[y0:y1, x0:x1]
    r[:] = ((r.astype(np.uint16) * (255 - a) + p[..., :3].astype(np.uint16) * a) // 255).astype(np.uint8)


def box(frame, x0, y0, x1, y1, color, alpha=1.0):
    x0, y0, x1, y1 = max(0, int(x0)), max(0, int(y0)), min(W, int(x1)), min(H, int(y1))
    if x0 >= x1 or y0 >= y1 or alpha <= 0:
        return
    r = frame[y0:y1, x0:x1]
    if alpha >= 1:
        r[:] = color
    else:
        a = int(alpha * 256)
        r[:] = ((r.astype(np.uint16) * (256 - a) + np.array(color, np.uint16) * a) >> 8).astype(np.uint8)


def dim(frame, k):
    frame[:] = ((frame.astype(np.uint16) * int(max(0, min(1, k)) * 256)) >> 8).astype(np.uint8)


def disc(r, color):
    key = ("disc", r, color)
    if key not in _patches:
        s = 4
        im = Image.new("RGBA", (2 * r * s + 2 * s, 2 * r * s + 2 * s), color + (0,))
        ImageDraw.Draw(im).ellipse((s, s, 2 * r * s + s, 2 * r * s + s), fill=color + (255,))
        _patches[key] = np.asarray(im.resize((2 * r + 2, 2 * r + 2), Image.LANCZOS))
    return _patches[key]


# ---- 音 ----

def load(path):
    """音のファイルを 48 kHz・ステレオの float で読む。"""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, 2).copy()


def _noise(n, seed):
    return np.random.default_rng(seed).standard_normal(n)


def _low(x, hz):
    from scipy.signal import butter, sosfilt
    return sosfilt(butter(2, hz, fs=SR, output="sos"), x)


def _band(x, lo, hi):
    from scipy.signal import butter, sosfilt
    return sosfilt(butter(2, [lo, hi], "band", fs=SR, output="sos"), x)


def sfx(name):
    """画面の効果音（すべて合成。素材は使わない）。"""
    if name == "tick":
        t = np.arange(int(.07 * SR)) / SR
        x = (np.sin(2 * np.pi * 1900 * t) * .5 + _band(_noise(len(t), 1), 2500, 6000) * .4) * np.exp(-t * 90) * .3
    elif name == "tock":
        t = np.arange(int(.12 * SR)) / SR
        x = (np.sin(2 * np.pi * 760 * t) * .6 + _band(_noise(len(t), 2), 800, 2600) * .5) * np.exp(-t * 55) * .45
    elif name == "clack":  # 拍子木
        t = np.arange(int(.5 * SR)) / SR
        x = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-t * d) for f, a, d in [(1180, .6, 26), (2430, .5, 34), (3960, .3, 60)]) * .6 + _band(_noise(len(t), 3), 1500, 7000) * np.exp(-t * 200) * .5
    elif name == "boom":
        t = np.arange(int(2.6 * SR)) / SR
        x = np.sin(2 * np.pi * (46 * t + 34 * (1 - np.exp(-t * 14)) / 14)) * np.exp(-t * 2.2) * .9 + _low(_noise(len(t), 4), 420) * np.exp(-t * 13) * 1.2
    elif name == "whoosh":
        t = np.arange(int(.55 * SR)) / SR
        x = _band(_noise(len(t), 5), 350, 2600) * np.sin(np.pi * t / t[-1]) ** 3 * .5
    elif name == "stamp":
        t = np.arange(int(.6 * SR)) / SR
        x = np.sin(2 * np.pi * 92 * t) * np.exp(-t * 17) * .9 + _band(_noise(len(t), 6), 200, 1800) * np.exp(-t * 48) * .7
    elif name == "static":  # 録画のつなぎ目の乱れ
        t = np.arange(int(.32 * SR)) / SR
        x = _band(_noise(len(t), 8), 400, 7000) * (np.sin(2 * np.pi * 37 * t) > -.3) * .22 * np.exp(-t * 3)
    elif name == "beep":
        t = np.arange(int(.16 * SR)) / SR
        x = np.sin(2 * np.pi * 1000 * t) * .16
    elif name == "sting":  # 気づいた瞬間の、低い一打と不協和な弦
        t = np.arange(int(3.2 * SR)) / SR
        x = np.sin(2 * np.pi * (38 * t + 20 * (1 - np.exp(-t * 9)) / 9)) * np.exp(-t * 1.6) * .8 + sum(np.sin(2 * np.pi * f * t + f) for f in (207, 220, 233, 311, 329)) * np.minimum(1, t / .02) * np.exp(-t * 1.9) * .07
    elif name == "ding":  # 正解（二つの鈴）
        t = np.arange(int(1.4 * SR)) / SR
        x = sum(np.where(t >= d, np.sin(2 * np.pi * f * (t - d)) + .3 * np.sin(2 * np.pi * 2.76 * f * (t - d)), 0) * np.exp(-np.maximum(0, t - d) * 5) for d, f in ((0, 1319), (.13, 1760))) * .22
    elif name == "buzz":  # 外れ（濁った低い二つ）
        t = np.arange(int(.62 * SR)) / SR
        x = _low(sum(np.sign(np.sin(2 * np.pi * f * t)) for f in (147, 156)), 1400) * (np.abs(t - .29) > .035) * np.minimum(1, (.62 - t) / .05) * .11
    elif name == "tape_stop":  # 時計を止めた音: 回っていた物が、短く落ちて止まる
        t = np.arange(int(.5 * SR)) / SR
        fall = np.cumsum(420 * np.exp(-t * 6.5)) / SR
        x = (np.sin(2 * np.pi * fall) * .5 + np.sin(2 * np.pi * fall * 2.01) * .2 + _low(_noise(len(t), 9), 900) * .25 * np.exp(-t * 9)) * np.exp(-t * 5) * .8
    elif name == "projector":
        t = np.arange(int(2.0 * SR)) / SR
        x = _band(_noise(len(t), 7), 900, 5000) * (.25 + .75 * (np.sin(2 * np.pi * 18 * t) > .55)) * .05
    elif name == "buzzer":  # 開演のブザー
        t = np.arange(int(2.2 * SR)) / SR
        x = _low(sum(np.sign(np.sin(2 * np.pi * f * t)) for f in (196, 198.5, 392)), 1800) * np.minimum(1, t / .02) * np.minimum(1, (2.2 - t) / .08) * .09
    elif name == "hariogi":  # 張り扇: 乾いた紙が板を打つ
        t = np.arange(int(.35 * SR)) / SR
        x = _band(_noise(len(t), 11), 700, 9000) * (np.exp(-t * 130) + .5 * np.exp(-np.maximum(0, t - .011) * 90) * (t > .011)) * .9 + np.sin(2 * np.pi * 210 * t) * np.exp(-t * 60) * .6
    elif name == "page":  # 絵本をめくる
        t = np.arange(int(.6 * SR)) / SR
        x = _band(_noise(len(t), 12), 1200, 8000) * (np.sin(np.pi * np.minimum(1, t / .5)) ** 2 * .10 + np.exp(-((t - .47) / .02) ** 2) * .22)
    elif name == "print":  # 書類に字が入る
        t = np.arange(int(.22 * SR)) / SR
        x = _band(_noise(len(t), 13), 1500, 6000) * (np.sin(2 * np.pi * 26 * t) > .2) * .12 * np.exp(-t * 5)
    else:
        raise KeyError(name)
    f = min(200, len(x) // 4)
    x[-f:] *= np.linspace(1, 0, f)
    return np.repeat(x[:, None], 2, 1).astype(np.float32)


def add(bus, x, at, gain=1.0):
    i = int(round(at * SR))
    if i < 0:
        x, i = x[-i:], 0
    n = min(len(x), len(bus) - i)
    if n > 0:
        bus[i:i + n] += x[:n] * gain


def db(v):
    return 10 ** (v / 20)


# ---- 番組 ----

class Item:
    """絵の 1 区間。make(show, item) が 1 コマずつ返す生成器、audio は素材の音のファイル（無ければ None）。"""

    def __init__(self, start, dur, make, audio=None, audio_from=0.0, gain=0.0, over=(), name=""):
        self.start, self.dur, self.make, self.audio, self.audio_from, self.gain, self.over, self.name = start, dur, make, audio, audio_from, gain, list(over), name


class Show:
    def __init__(self, root):
        self.root = root
        self.voices = json.load(open(f"{root}/voice/voices.json", encoding="utf-8")) if os.path.exists(f"{root}/voice/voices.json") else {}
        self.lines = {}
        self.items, self.says, self.sounds, self.songs = [], [], [], []
        self.t = 0.0  # 次の区間の始まり
        self.v = 0.0  # 次の語りを置ける時刻
        self.missing, self.warnings = set(), []
        self.radio = set()  # 無線ごしの声にする行
        self.marks = []  # 章（名前, 始まり）
        self.crowd_duck = None  # 長い音を試合の音と別に、語りの間だけこの dB 下げる（None なら試合の音と一緒）
        self.beds = []  # 試合の音と一緒に下げる長い音（ファイル, 始まり, 大きさ dB）: 客席など

    def chapter(self, name):
        self.marks.append((name, self.t))

    # --- 語り ---
    def seconds(self, line):
        return self.voices[line]["seconds"]

    def say(self, line, at=None, gap=.35, sub=True):
        """語りを置く。at は今の区間の始まりからの秒（省けば前の語りの後）。置いた終わりの時刻を返す。"""
        start = self.v + gap if at is None else self.t + at
        if start < self.v + .1 and self.says:
            start = self.v + .1
        self.says.append((line, start, sub))
        self.v = start + self.seconds(line)
        return self.v

    def _voice(self, say):
        self.v = max(self.v, self.t - .2)
        for s in say or []:
            if isinstance(s, tuple):
                self.say(*s)
            else:
                self.say(s)

    # --- 絵 ---
    def put(self, dur, make, say=None, pad=.6, **k):
        """区間を足す。dur が None なら語りの終わり + pad まで。"""
        self._voice(say)
        if dur is None:
            dur = max(.5, self.v + pad - self.t)
        dur = round(dur * FPS) / FPS
        self.items.append(Item(self.t, dur, make, **k))
        self.t += dur
        return self.items[-1]

    def length(self, take):
        """素材の長さ [s]（コマの数から）。"""
        p = f"{self.root}/clips/{take}.track.csv"
        if not os.path.exists(p):  # まだ撮っていない素材（plan で一覧に出す）
            self.missing.add(take)
            return 8.0
        with open(p, encoding="utf-8") as f:
            return sum(1 for _ in f) / FPS - 1 / FPS

    def clip(self, take, a=0.0, b=None, say=None, look="", over=(), gain=0.0, pad=.6, fill=False):
        """素材の a 秒から b 秒まで。b を省けば語りの長さ（素材の終わりまで）。fill なら足りない分を最後のコマで止める。"""
        full = self.length(take)
        self._voice(say)
        dur = (b - a) if b is not None else max(1.0, self.v + pad - self.t) if fill else min(full - a, max(1.0, self.v + pad - self.t))
        if not fill and dur < self.v - self.t - .05 and b is None:
            self.warnings.append(f"{take} {a:.1f}秒から: 語りが {self.v - self.t - dur:.1f} 秒はみ出す（素材が足りない）")
        dur = min(dur, full - a) if not fill else dur
        path = f"{self.root}/clips/{take}"
        return self.put(dur, lambda show, it: decode(path + ".mp4", a, it.dur, look), audio=path + ".wav", audio_from=a, gain=gain, over=over, name=take)

    def freeze(self, take, at, dur, say=None, look="", over=(), pad=.6, zoom=.03):
        """1 コマを止めて、ゆっくり寄る。"""
        path = f"{self.root}/clips/{take}.mp4"
        return self.put(dur, lambda show, it: hold(path, at, it.dur, look, zoom), say=say, over=over, pad=pad, name=take + " (止め)")

    def card(self, dur, draw, say=None, over=(), pad=.6, back=INK):
        """描いた画面。draw(frame, t, dur)。"""
        def make(show, it):
            for i in range(int(round(it.dur * FPS))):
                f = np.empty((H, W, 3), np.uint8)
                f[:] = back
                draw(f, i / FPS, it.dur)
                yield f
        return self.put(dur, make, say=say, over=over, pad=pad, name="画面")

    # --- 音 ---
    def sound(self, name, at=0.0, gain=0.0, last=False):
        """画面の効果音。at は今（次の区間の始まり）からの秒。last なら直前の区間の始まりから。"""
        self.sounds.append((name, (self.items[-1].start if last else self.t) + at, gain))

    def music(self, track, at=0.0, skip=0.0, gain=-13.0, fade_in=.05, last=False):
        """今から曲を始める（前の曲は stop で止めるか、次の曲の頭で消える）。"""
        self.songs.append([track, (self.items[-1].start if last else self.t) + at, None, skip, gain, fade_in, 1.2])

    def stop(self, at=0.0, fade=1.2, last=False):
        s = self.songs[-1]
        s[2], s[6] = (self.items[-1].start if last else self.t) + at, fade

    # --- 書き出し ---
    def range(self, chapter):
        names = [m[0] for m in self.marks]
        i = names.index(chapter)
        return self.marks[i][1], self.marks[i + 1][1] if i + 1 < len(self.marks) else self.t

    size = (W, H)

    def finished(self, f, now):
        """書き出す直前のコマ（now は番組の秒）。縦長の動画は、ここで置き直す。大きさは size に合わせる。"""
        return f

    def render(self, chapter, out, preview=False):
        a, b = self.range(chapter)
        subs = [c for c in self.captions() if c[0] < b and c[1] > a]
        size = ["-vf", "scale=960:-2"] if preview else []
        codec = ["-c:v", "h264_nvenc", "-preset", "p5", "-rc", "vbr", "-cq", "20", "-b:v", "0", "-maxrate", "40M", "-bufsize", "80M"] if os.environ.get("FEATURE_ENC") == "nvenc" else ["-c:v", "libx264", "-crf", "18", "-preset", "veryfast"]
        enc = subprocess.Popen(["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", "{}x{}".format(*self.size), "-r", str(FPS), "-i", "-", *size, *codec, "-pix_fmt", "yuv420p",
                                "-g", "120", "-video_track_timescale", "15360", out], stdin=subprocess.PIPE)
        for it in self.items:
            if it.start + 1e-6 < a or it.start >= b - 1e-6:
                continue
            n = int(round(it.dur * FPS))
            last, count = None, 0
            src = it.make(self, it)
            ahead = next(src, None)
            for i in range(n):
                f, ahead = ahead, next(src, None) if ahead is not None else None
                if f is None:
                    f = last.copy()
                elif ahead is None:
                    last = f.copy()  # 字を重ねる前の絵（素材が先に尽きたら、これを出し続ける）
                t = i / FPS
                for o in it.over:
                    o(f, t, it.dur)
                now = it.start + t
                for s0, s1, s in subs:
                    if s0 <= now < s1:
                        subtitle(f, s, min(1, (now - s0) / .08, (s1 - now) / .08))
                enc.stdin.write(memoryview(self.finished(f, now)).cast("B"))
                count += 1
            src.close()
        enc.stdin.close()
        if enc.wait():
            raise SystemExit("ffmpeg が失敗しました")

    def captions(self):
        """語りの字幕。文の中の「／」で切り、切り替えは声の区切りの始まり（say.py の cuts）に合わせる。"""
        out = []
        for line, start, sub in self.says:
            if not sub:
                continue
            parts = [p for p in self.lines[line].split("／") if p]
            dur, cuts = self.seconds(line), self.voices[line]["cuts"]
            for p, t0, t1 in zip(parts, cuts, cuts[1:] + [dur + .3]):
                out.append((start + t0, start + t1 - .03, p))
        return [(t0, min(t1, out[i + 1][0] - .03) if i + 1 < len(out) else t1, p) for i, (t0, t1, p) in enumerate(out)]

    def mix(self, out):
        n = int((self.t + .1) * SR)
        voice, fight, music, fx, crowd = (np.zeros((n, 2), np.float32) for _ in range(5))
        cache = {}
        for line, start, _ in self.says:
            x = load(self.voices[line]["wav"])
            x = level_voice(x)
            if line in self.radio:  # 録画の中の声: 電話の帯域にして、少し割れさせる
                x = np.tanh(_band(x.T, 380, 3100).T * 5).astype(np.float32) * .3
            add(voice, x * (db(-14.5) / max(1e-6, rms(x))), start)
        voice = limit(voice, .8)
        for it in self.items:
            if it.audio and os.path.exists(it.audio):
                if it.audio not in cache:
                    cache[it.audio] = load(it.audio)
                x = cache[it.audio][int(it.audio_from * SR):int((it.audio_from + it.dur) * SR)].copy()
                k = min(int(.012 * SR), len(x) // 3)
                if k:
                    x[:k] *= np.linspace(0, 1, k)[:, None]
                    x[-k:] *= np.linspace(1, 0, k)[:, None]
                add(fight, x, it.start, db(it.gain))
        for path, at, gain in self.beds:
            add(fight if self.crowd_duck is None else crowd, load(path), at, db(gain))
        for i, (track, a, b, skip, gain, fade_in, fade_out) in enumerate(self.songs):
            following = self.songs[i + 1][1] if i + 1 < len(self.songs) else self.t
            b = min(b if b is not None else following, self.t)
            x = load(f"{self.root}/music/{track}.wav")[int(skip * SR):][:int((b - a + fade_out) * SR)].copy()
            env = np.minimum(1, np.arange(len(x)) / max(1, fade_in * SR)) * np.clip(1 - (np.arange(len(x)) / SR - (b - a)) / fade_out, 0, 1)
            add(music, x * env[:, None].astype(np.float32), a, db(gain))
        for name, at, gain in self.sounds:
            add(fx, load(name) if name.endswith(".wav") else sfx(name), at, db(gain))
        # 語りの間は音楽と試合の音を下げる（0.12 s で下げ、0.5 s で戻す）
        speaking = np.zeros(n // 480 + 1, np.float32)
        for line, start, _ in self.says:
            speaking[int((start - .08) * 100):int((start + self.seconds(line) + .1) * 100)] = 1
        level, duck = 0.0, np.empty_like(speaking)
        for i, s in enumerate(speaking):
            level += (s - level) * (.22 if s > level else .035)
            duck[i] = level
        duck = np.repeat(duck, 480)[:n, None]
        fight, music, fx = limit(fight * db(2.5), .6), music * db(2.5), fx * db(2)
        bed = fight * (1 - duck * (1 - db(-9))) + music * (1 - duck * (1 - db(-6))) + fx
        if self.crowd_duck is not None:
            bed += limit(crowd * db(2.5), .5) * (1 - duck * (1 - db(-self.crowd_duck)))
        margins = []
        for line, start, _ in self.says:  # 語りが後ろの音よりどれだけ大きいか
            i, j = int(start * SR), int((start + self.seconds(line)) * SR)
            margins.append((20 * math.log10(rms(voice[i:j]) / max(1e-5, float(np.sqrt((bed[i:j] ** 2).mean())))), line))
        print("語りと後ろの音の差（小さい順、dB）", *(f"{k}:{m:.0f}" for m, k in sorted(margins)[:10]))
        total = limit(voice + bed, .76)  # AAC にすると山が 1〜2 dB 伸びる
        for k, v in dict(voice=voice, fight=fight, music=music, total=total).items():
            print(f"{k}: peak {20 * math.log10(max(1e-6, np.abs(v).max())):.1f} dB, rms {20 * math.log10(max(1e-6, rms(v))):.1f} dB")
        write(out, total)


def write(path, x):
    """48 kHz・ステレオの音を WAV にする。"""
    with wave.open(path, "wb") as w:
        w.setnchannels(2), w.setsampwidth(2), w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())


def level_voice(x, ratio=3.0):
    """語りの大きすぎる音節（文の頭に多い）だけを抑える。20 ms の大きさが平均を超えた分を 1/ratio にする。"""
    k = SR // 100
    e = np.sqrt((x[:len(x) // k * k].reshape(-1, k * x.shape[1]) ** 2).mean(1))
    e = np.maximum.reduce([np.pad(e, 1)[i:i + len(e)] for i in range(3)])
    g = np.minimum(1, (np.maximum(e, 1e-6) / rms(x)) ** (1 / ratio - 1))
    g = np.convolve(np.pad(g, 1, mode="edge"), [.25, .5, .25], "valid")
    return x * np.interp(np.arange(len(x)) / k, np.arange(len(g)) + .5, g).astype(np.float32)[:, None]


def rms(x):
    """鳴っている所だけの大きさ（20 ms ごとに測り、静かな所を除く）。"""
    k = SR // 50
    e = np.sqrt((x[:len(x) // k * k].reshape(-1, k * x.shape[1]) ** 2).mean(1)) if len(x) > k else np.array([np.sqrt((x ** 2).mean())])
    loud = e[e > e.max() * .05]
    return float(np.sqrt((loud ** 2).mean())) if len(loud) else 0.0


def limit(x, ceiling):
    """先読み 5 ms・戻り 120 ms の頭押さえ。"""
    k = SR // 1000
    p = np.abs(x).max(1)
    m = len(p) // k + 1
    peak = np.zeros(m, np.float32)
    peak[:len(p) // k] = p[:len(p) // k * k].reshape(-1, k).max(1)
    want = np.minimum(1, ceiling / np.maximum(peak, 1e-6))
    ahead = np.minimum.reduce([np.concatenate([want[j:], np.ones(j, np.float32)]) for j in range(6)])
    g, out = 1.0, np.empty(m, np.float32)
    for i, w in enumerate(ahead):
        g = min(w, g + (1 - g) * .0085)
        out[i] = g
    gain = np.interp(np.arange(len(x)) / k, np.arange(m) + .5, out).astype(np.float32)
    return np.clip(x * gain[:, None], -ceiling, ceiling)


def settled(frames):
    """先頭の 1 コマを、次のコマで置き換える。撮りの先頭のコマは、床の血の描き込み（1 コマに直すタイルに上限がある）がまだ追いついていないことがある。"""
    first = next(frames, None)
    if first is None:
        return
    second = next(frames, None)
    yield first if second is None else second.copy()
    if second is not None:
        yield second
        yield from frames


def decode(path, a, dur, look=""):
    """動画の a 秒から dur 秒を 1 コマずつ。look は ffmpeg の絵の調整。"""
    frames = decoded(path, a, dur, look)
    return settled(frames) if a < 1 / FPS else frames


def decoded(path, a, dur, look):
    vf = ",".join(v for v in [look, f"scale={W}:{H}:flags=bicubic", f"fps={FPS}"] if v)
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-ss", f"{a:.4f}", "-i", path, "-t", f"{dur + .1:.4f}", "-vf", vf, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE, bufsize=W * H * 3)
    try:
        while True:
            f = np.empty((H, W, 3), np.uint8)
            if p.stdout.readinto(memoryview(f).cast("B")) < W * H * 3:
                return
            yield f
    finally:
        p.stdout.close()
        p.kill()
        p.wait()


def still(path, at, look=""):
    return next(decode(path, at, .1, look))


def hold(path, at, dur, look, zoom):
    im = Image.fromarray(still(path, at, look))
    n = int(round(dur * FPS))
    for i in range(n):
        k = 1 + zoom * ease(i / n)
        w, h = W / k, H / k
        yield np.asarray(im.resize((W, H), Image.BILINEAR, ((W - w) / 2, (H - h) / 2, (W + w) / 2, (H + h) / 2))).copy()


def subtitle(f, s, alpha):
    size = 46 if len(s) <= 34 else 40
    blend(f, text(s, size, (255, 253, 247), SANS, 700, stroke=5, stroke_color=(12, 11, 10), shadow=4), W / 2, H - 62, alpha, "mb")


def key_of(*parts):
    return hashlib.sha1("|".join(map(str, parts)).encode()).hexdigest()[:8]
