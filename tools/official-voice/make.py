"""主審の声（games/MiniRing/Assets/Official/<言葉>.wav）を、say.py が作った候補から仕上げる。

声は Qwen3-TTS（Apache-2.0）。手順（リポジトリの根で）:
 1. tower32 の D:/LegacyCFDWork/miyazaki の下に say.py と words.json を送って動かし（環境は D:/qwen3tts。引数は say.py の先頭）、
    出力フォルダを手元へ持って来る。
 2. 候補の表を見る:      py -3 tools/official-voice/make.py <出力フォルダ>
 3. 選んで仕上げる:      py -3 tools/official-voice/make.py <出力フォルダをまとめた所> --write
選んだ物は picks.json（言葉 → <出力フォルダ>/<話者>/<回>）。今の候補は F:/vgv-media/bokuto/voice の r2・r3。
面・小手・胴・突き・反則は、続けて「勝負あり」が来るので 1.1 秒までの候補を選ぶ（主審は 1.05 秒ごとに次を言う）。44.1 kHz・16 bit・モノラルにし、前後の無音を切り、大きさをそろえる。ffmpeg と numpy が要る。
"""
import json, pathlib, subprocess, sys, wave

import numpy as np

RATE, PEAK, LEVEL, FLOOR = 44100, 0.89, 0.3, 0.02  # LEVEL = 声の出ている所の実効値の目標、FLOOR = 無音とみなす山との比
here = pathlib.Path(__file__).resolve().parent
takes = pathlib.Path(sys.argv[1]).resolve()
words = json.loads((here / "words.json").read_text(encoding="utf-8"))
if "--write" not in sys.argv:
    for r in sorted(json.loads((takes / "takes.json").read_text(encoding="utf-8")), key=lambda r: (r["speaker"], list(words).index(r["word"]), r["take"])):
        print(f"{r['speaker']}/{r['take']:<2} {r['word']:9} {r['seconds']:5.2f} s {r['pitch']:6.1f} Hz  {r['text']} → {r['heard']}")
    sys.exit()

picks = json.loads((here / "picks.json").read_text(encoding="utf-8"))
assert picks.keys() == words.keys(), set(picks) ^ set(words)
for word, pick in picks.items():
    folder, take = pick.rsplit("/", 1)
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(takes / folder / f"{word}_{take}.wav"), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                         check=True, capture_output=True).stdout
    x = np.frombuffer(raw, np.float32).astype(np.float64)
    loud = np.flatnonzero(np.abs(x) > FLOOR * np.abs(x).max())
    # 頭は 40 ms 残す（「突き」の息の子音は小さく、詰めると「隙」に聞こえる）
    x = x[max(0, loud[0] - RATE // 25): loud[-1] + RATE // 20].copy()
    fade = RATE // 100
    x[-fade:] *= np.linspace(1, 0, fade)
    voiced = x[np.abs(x) > 0.1 * np.abs(x).max()]
    x *= min(LEVEL / np.sqrt((voiced ** 2).mean()), PEAK / np.abs(x).max())
    with wave.open(str(here.parent.parent / f"games/MiniRing/Assets/Official/{word}.wav"), "wb") as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(RATE)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    print(f"{word:9} {pick:16} {len(x) / RATE:.2f} s  山 {np.abs(x).max():.2f}")
