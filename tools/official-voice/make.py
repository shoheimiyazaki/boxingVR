"""主審の声（games/MiniRing/Assets/Official/<言葉>.wav）を words.json から作る。

声は Windows の OneCore（Ichiro、tools/commentary/Synthesize.ps1 と同じ）。外部のサービスへは何も送らない。44.1 kHz・16 bit・モノラル、前後の無音を切り、山を揃える。
使い方（リポジトリの根で）: py -3 tools/official-voice/make.py <作業用の空のフォルダ>
"""
import array, json, pathlib, subprocess, sys, wave

RATE, PEAK, FLOOR = 44100, 0.89, 0.012
here = pathlib.Path(__file__).resolve().parent
root = here.parent.parent
work = pathlib.Path(sys.argv[1]).resolve()
work.mkdir(parents=True, exist_ok=True)
words = json.loads((here / "words.json").read_text(encoding="utf-8"))
prosody = {"rate": "-4%", "pitch": "-8%", "volume": "+20%"}
script = {"speakers": {"official": {"voice": ["IchiroM", "Ichiro"], **prosody, "excited": prosody}},
          "lines": [{"at": 5 * i, "speaker": "official", "text": t} for i, t in enumerate(words.values())]}
(work / "script.json").write_text(json.dumps(script, ensure_ascii=False), encoding="utf-8")
subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(root / "tools/commentary/Synthesize.ps1"),
                "-Script", str(work / "script.json"), "-OutDir", str(work / "out")], check=True)
wavs = sorted((work / "out").glob("*.wav"))
assert len(wavs) == len(words), (len(wavs), len(words))
out = root / "games/MiniRing/Assets/Official"
for word, path in zip(words, wavs):
    with wave.open(str(path)) as w:
        assert w.getsampwidth() == 2, path
        rate, channels = w.getframerate(), w.getnchannels()
        data = array.array("h", w.readframes(w.getnframes()))[::channels]
    x = [v / 32768 for v in data]
    top = max(map(abs, x))
    loud = [i for i, v in enumerate(x) if abs(v) > FLOOR * top]
    x = x[max(0, loud[0] - rate // 200): loud[-1] + rate // 20]
    n = int(len(x) * RATE / rate)
    y = []
    for i in range(n):
        p = i * rate / RATE
        k = min(int(p), len(x) - 2)
        y.append((x[k] + (p - k) * (x[k + 1] - x[k])) * PEAK / top)
    with wave.open(str(out / f"{word}.wav"), "wb") as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(RATE)
        w.writeframes(array.array("h", [int(32767 * v) for v in y]).tobytes())
    print(f"{word:10} {n / RATE:.2f} s")
