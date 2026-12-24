"""番組の語りを Kitten TTS 2 Mini で作る（エンジンの Python で動かす）。

  <engine>/python/python.exe -s -X utf8 tools/feature/say.py <engine> <lines.json> <出力のフォルダ>

lines.json: [{"id": "a01", "text": "字幕の文", "say": "読みを直した文（無ければ text）", "voice": "Haruto", "speed": 1.0}, ...]
"parts"（字幕の区切りごとの、読みの文の並び [["文。", "文。"], ["文。"]]）があれば、文ごとに声を作り、間（ま）を入れてつなぐ
（一度に読ませると文の間に息継ぎが無い）。区切りごとの始まりの秒を "cuts" に書く。
同じ文・声・速さの WAV があれば作り直さない。読み（音素）と長さを <出力>/voices.json に書く（読み間違いは音素で確かめる）。
"""
import hashlib
import json
import os
import sys

os.environ["HF_HUB_OFFLINE"] = "1"
os.environ["TRANSFORMERS_OFFLINE"] = "1"
import numpy as np
import soundfile as sf
from kittenml.kittentts2_tiny import KittenTTS2Tiny
from kittenml.kittentts2_tiny.frontend import phonemize_v2


def trimmed(audio, rate):
    """前後の無音を落とす（語り始めの 20 ms と、終わりの 60 ms は残す）。"""
    loud = np.flatnonzero(np.abs(audio) > 0.01)
    if loud.size == 0:
        raise ValueError("声が出ていません")
    return audio[max(0, loud[0] - int(0.02 * rate)):loud[-1] + int(0.06 * rate)]


BREATH, COMMA = 0.3, 0.16  # 文の終わり・読点の後の間（秒）


def joined(speak, parts, rate):
    """文ごとに作った声を間を入れてつなぐ。(音, 区切りごとの始まりの秒)。"""
    pieces, cuts, at = [], [], 0
    for part in parts:
        cuts.append(round(at / rate, 3))
        for sentence in part:
            piece = trimmed(speak(sentence), rate)
            quiet = np.zeros(int(rate * (COMMA if sentence.endswith("、") else BREATH)) - int(.08 * rate), piece.dtype)
            pieces += [piece, quiet]
            at += len(piece) + len(quiet)
    return np.concatenate(pieces[:-1]), cuts


def main(engine, lines_path, out):
    os.makedirs(out, exist_ok=True)
    model = KittenTTS2Tiny(os.path.join(engine, "models", "kitten-tts-2-mini"), threads=4)
    made = {}
    g2p = phonemize_v2.get_g2p("ja")
    for line in json.load(open(lines_path, encoding="utf-8")):
        say, voice, speed = line.get("say") or line["text"], line.get("voice", "Haruto"), line.get("speed", 1.0)
        parts = line.get("parts") or [[say]]
        key = hashlib.sha1(f"{parts}|{BREATH}|{COMMA}|{voice}|{speed}".encode()).hexdigest()[:10]
        path = os.path.join(out, f"{line['id']}_{key}.wav")
        if not os.path.exists(path):
            audio, cuts = joined(lambda x: np.clip(model.generate(x, voice=voice, language="ja", speed=speed), -1, 1), parts, model.sample_rate)
            sf.write(path, audio, model.sample_rate, subtype="PCM_16")
            json.dump(cuts, open(path + ".cuts", "w"))
        info = sf.info(path)
        made[line["id"]] = {"wav": path.replace("\\", "/"), "seconds": round(info.duration, 3), "say": say, "cuts": json.load(open(path + ".cuts")),
                            "phonemes": " | ".join(phonemize_v2.phonemize_lang(g2p, x, "ja") for part in parts for x in part)}
        print(line["id"], made[line["id"]]["seconds"], made[line["id"]]["phonemes"], flush=True)
    json.dump(made, open(os.path.join(out, "voices.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main(*sys.argv[1:4])
