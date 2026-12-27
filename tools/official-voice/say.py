"""主審の声の候補を Qwen3-TTS（CustomVoice、Apache-2.0）で作り、文字に起こして確かめる。tower32 の上で動かす。

使い方: python say.py <モデル> <文字起こしの lib> <文字起こしのモデル> <words.json> <出力フォルダ> <話者,話者…> <本数>
出力は <話者>/<言葉>_<回>.wav と takes.json（長さ・山・声の高さ・起こした文字）。外部のサービスへは何も送らない。
"""
import json, os, pathlib, sys, time

import numpy as np
import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel

BATCH = 24
STYLE = ("武道の試合の主審。五十代の男性。腹の底から出す太く低い声で、道場じゅうに響くように大きく張り上げ、"
         "迷いなく、きっぱりと短く宣告する。感情を込めず、厳格に。")

model, asr_lib, asr_model, words_file, out, speakers, takes = sys.argv[1:8]
words = json.loads(pathlib.Path(words_file).read_text(encoding="utf-8"))
out = pathlib.Path(out)


def pitch(x, sr):
    """声の高さ（Hz）の中央値。40 ms の窓の自己相関。"""
    n, found = int(0.04 * sr), []
    for i in range(0, len(x) - n, n // 2):
        w = x[i:i + n] - x[i:i + n].mean()
        if np.sqrt((w ** 2).mean()) < 0.15 * np.abs(x).max():
            continue
        a = np.correlate(w, w, "full")[n - 1:]
        lo, hi = int(sr / 400), int(sr / 65)
        k = lo + int(a[lo:hi].argmax())
        if a[k] > 0.4 * a[0]:
            found.append(sr / k)
    return round(float(np.median(found)), 1) if found else 0.0


tts = Qwen3TTSModel.from_pretrained(model, device_map="cuda:0", dtype=torch.bfloat16, attn_implementation="sdpa")
start, rows = time.time(), []
jobs = [(s, k, w) for s in speakers.split(",") for k in range(int(takes)) for w in words]
for i in range(0, len(jobs), BATCH):
    part = jobs[i:i + BATCH]
    torch.manual_seed(7000 + i)
    wavs, sr = tts.generate_custom_voice(text=[words[w] for _, _, w in part], language=["Japanese"] * len(part),
                                         speaker=[s for s, _, _ in part], instruct=[STYLE] * len(part), max_new_tokens=100)
    for (s, k, w), x in zip(part, wavs):
        (out / s).mkdir(parents=True, exist_ok=True)
        sf.write(out / s / f"{w}_{k}.wav", x, sr)
        loud = np.flatnonzero(np.abs(x) > 0.03 * np.abs(x).max())
        rows.append({"speaker": s, "word": w, "take": k, "text": words[w], "seconds": round((loud[-1] - loud[0]) / sr, 2),
                     "peak": round(float(np.abs(x).max()), 2), "pitch": pitch(x, sr)})
    print(i + len(part), "/", len(jobs), round(time.time() - start), "s", flush=True)
del tts
torch.cuda.empty_cache()

sys.path.insert(0, asr_lib)
os.add_dll_directory(os.path.join(os.path.dirname(torch.__file__), "lib"))
from faster_whisper import WhisperModel  # noqa: E402

asr = WhisperModel(asr_model, device="cuda", compute_type="int8_float16")
for r in rows:
    path = str(out / r["speaker"] / f"{r['word']}_{r['take']}.wav")
    r["heard"] = "".join(t.text for t in asr.transcribe(path, language="ja", beam_size=2, temperature=0.0, max_new_tokens=24, condition_on_previous_text=False)[0])
(out / "takes.json").write_text(json.dumps(rows, ensure_ascii=False, indent=0), encoding="utf-8")
print("done", round(time.time() - start), "s", flush=True)
