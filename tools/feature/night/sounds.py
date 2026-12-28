"""中継の合図と客席の音を WAV にする: py -3 -X utf8 tools/feature/night/sounds.py <番組の置き場>/sounds

- bell1 / bell3: ゴング 1 打・3 打。部分音は実物の鐘の録音から測った GongSound（games/MiniRing/Audio/GongSound.cs）の値で、テレビ中継と同じく最後の 1 打を長く鳴らす。
- clapper: 残り 10 秒の拍子木。whistle_short / whistle_long: 主審の笛。
- wipe: 場面の変わり目（リプレイの出入り）。
- applause: 拍手。wail: 総立ちの歓声が続く音（反応の歓声を重ねて長くした物）。
素材の客の声は crowdsound（games/MiniRing.Arena/CrowdSoundCommand.cs）が書いた物を使う。
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from edit import SR, load, write  # noqa: E402

PARTIALS = [(870, .12, 3.1), (1628, .30, 3.0), (1645, .15, 1.2), (2552, .25, .75), (2571, .60, 2.5), (3612, .80, 1.0), (4770, .35, .24), (4802, .40, .46), (6067, .10, .08)]


def bell(strikes, gap=.32, ring=3.2):
    n = int((gap * (strikes - 1) + ring) * SR)
    out = np.zeros(n)
    for i in range(strikes):
        a = int(i * gap * SR)
        t = np.arange(n - a) / SR
        x = sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / min(1.5, d)) for f, g, d in PARTIALS)
        x += np.random.default_rng(i).standard_normal(len(t)) * np.exp(-t / .004) * .5  # 打った瞬間の当たり
        out[a:] = out[a:] * (.55 if i else 1) + x
    out *= np.minimum(1, (n - np.arange(n)) / (.5 * SR))
    return hall(out / np.abs(out).max() * .8, .16)


def hall(x, wet, seconds=1.6, seed=5):
    """会場の響き（だんだん消える雑音との畳み込み）を左右別に足す。"""
    n = len(x) + int(seconds * SR)
    size = 1 << (n - 1).bit_length()
    t = np.arange(int(seconds * SR)) / SR
    out = []
    for ch in range(2):
        r = np.random.default_rng(seed + ch).standard_normal(len(t)) * np.exp(-t / .38)
        r[:int(.018 * SR)] = 0
        r = np.convolve(r, np.ones(9) / 9, "same")
        w = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(r, size), size)[:n]
        w *= np.sqrt((x ** 2).mean() / max(1e-12, (w[:len(x)] ** 2).mean()))
        out.append(np.pad(x, (0, n - len(x))) * (1 - wet) + w * wet * 1.6)
    return np.stack(out, 1).astype(np.float32)


def clapper():
    """拍子木 2 打。"""
    t = np.arange(int(.5 * SR)) / SR
    one = sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, g, d in ((1180, 1, .035), (2360, .7, .02), (3710, .5, .012))) + np.random.default_rng(3).standard_normal(len(t)) * np.exp(-t / .003) * .6
    x = np.zeros(int(1.0 * SR))
    for a in (0, .28):
        i = int(a * SR)
        x[i:i + len(one)] += one[:len(x) - i]
    return hall(x / np.abs(x).max() * .75, .22)


def whistle(seconds):
    t = np.arange(int(seconds * SR)) / SR
    trill = .72 + .28 * np.sin(2 * np.pi * 38 * t)
    x = (np.sin(2 * np.pi * 2920 * t + 1.6 * np.sin(2 * np.pi * 38 * t)) + .5 * np.sin(2 * np.pi * 3110 * t)) * trill + .12 * np.random.default_rng(2).standard_normal(len(t))
    x *= np.minimum(1, t / .015) * np.minimum(1, (seconds - t) / .05)
    return hall(x / np.abs(x).max() * .6, .3)


def wipe():
    """空を切る音が左から右へ流れ、真ん中で低い一発。"""
    n = int(1.3 * SR)
    t = np.arange(n) / SR
    noise = np.random.default_rng(11).standard_normal(n)
    spec = np.fft.rfft(noise)
    f = np.fft.rfftfreq(n, 1 / SR)
    x = np.zeros(n)
    for k, (lo, hi) in enumerate(((300, 900), (900, 2400), (2400, 6000))):  # 高い所ほど遅れて膨らむ
        b = np.fft.irfft(spec * ((f > lo) & (f < hi)), n)
        x += b / b.std() * np.exp(-((t - (.34 + .06 * k)) / .16) ** 2) * (.5, .4, .25)[k]
    hit = np.sin(2 * np.pi * (52 * t + 3.2 * (1 - np.exp(-t * 26)))) * np.exp(-t / .22)
    x += np.concatenate([np.zeros(int(.5 * SR)), hit])[:n] * 1.7
    pan = np.clip(t / 1.0, 0, 1)
    out = np.stack([x * np.sqrt(1 - pan * .7), x * np.sqrt(.3 + pan * .7)], 1)
    return (out / np.abs(out).max() * .8).astype(np.float32)


def applause(seconds, seed, hands=260):
    """拍手: 一人ひとりが自分の速さで叩く短い音の重なり。"""
    r = np.random.default_rng(seed)
    n = int(seconds * SR)
    out = np.zeros((n, 2), np.float32)
    k = int(.03 * SR)
    t = np.arange(k) / SR
    claps = []
    for _ in range(24):
        f = r.uniform(800, 2100)
        c = (r.standard_normal(k) * .6 + np.sin(2 * np.pi * f * t)) * np.exp(-t / r.uniform(.003, .008))
        claps.append(c / np.abs(c).max())
    for _ in range(hands):
        at, every, stop = r.uniform(0, .6), r.uniform(.19, .32), seconds * r.uniform(.55, 1.0)
        g, pan = r.uniform(.2, 1) ** 2, r.uniform(.1, .9)
        while at < stop - .05:
            c = claps[r.integers(24)] * g
            i = int(at * SR)
            m = min(k, n - i)
            out[i:i + m, 0] += c[:m] * np.sqrt(1 - pan)
            out[i:i + m, 1] += c[:m] * np.sqrt(pan)
            at += every * r.uniform(.9, 1.1)
    env = np.minimum(1, np.arange(n) / (.5 * SR)) * np.minimum(1, (n - np.arange(n)) / (1.2 * SR))
    out *= env[:, None]
    return out / np.abs(out).max() * .5


def wail(crowd, seconds=9.0):
    """総立ちの歓声: 反応の歓声を時間をずらして左右へ重ね、長く続くようにする。"""
    n = int(seconds * SR)
    out = np.zeros((n, 2), np.float32)
    r = np.random.default_rng(8)
    srcs = [load(f"{crowd}/{k}{i}.wav") for k in ("eruption", "roar", "cheer") for i in (1, 2)]
    for j in range(16):
        x = srcs[j % len(srcs)]
        a = int((0 if j < 4 else r.uniform(.2, seconds - 2.5)) * SR)
        m = min(len(x), n - a)
        pan = r.uniform(.15, .85)
        out[a:a + m] += x[:m] * np.array([np.sqrt(1 - pan), np.sqrt(pan)], np.float32) * r.uniform(.5, 1)
    t = np.arange(n) / SR
    out *= (np.minimum(1, t / .12) * np.exp(-np.maximum(0, t - 3.0) / 3.2) * np.minimum(1, (seconds - t) / 1.0))[:, None].astype(np.float32)
    return out / np.abs(out).max() * .8


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    crowd = f"{out}/../crowd"
    for name, x in {"bell1": bell(1), "bell3": bell(3), "clapper": clapper(), "whistle_short": whistle(.35), "whistle_long": whistle(1.3), "wipe": wipe(), "applause0": applause(6, 1), "applause1": applause(9, 2, 420), "wail": wail(crowd)}.items():
        write(f"{out}/{name}.wav", x)
        print(name, f"{len(x) / SR:.1f} 秒", f"山 {np.abs(x).max():.2f}")


if __name__ == "__main__":
    main()
