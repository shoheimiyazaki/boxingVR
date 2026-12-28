"""Kitten TTS を起動したままにして、1 文ずつ声にする小さな口（この PC の中だけ、127.0.0.1）。

  <engine>/python/python.exe -s -X utf8 tools/feature/say_server.py <engine> <出力のフォルダ> <port>

POST {"text": "...", "voice": "Haruto", "speed": 1.2} → {"wav", "seconds", "cuts"（文ごとの始まりの秒）, "phonemes"}
同じ文・声・速さは作り直さない。実況の台本を書く間に、台詞の長さを実際の声で測るために使う（測った声をそのまま番組に入れる）。
"""
import hashlib
import json
import os
import re
import sys
from http.server import BaseHTTPRequestHandler, HTTPServer

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # 同梱の Python はスクリプトの場所を探さない
from say import KittenTTS2Tiny, joined, phonemize_v2, sf

DIGITS = "〇一二三四五六七八九"
UNIT = {"発": ("ぱつ", {1: "いっぱつ", 2: "にはつ", 3: "さんぱつ", 4: "よんぱつ", 5: "ごはつ", 6: "ろっぱつ", 7: "ななはつ", 8: "はっぱつ", 9: "きゅうはつ", 10: "じゅっぱつ"}),
        "回": ("かい", {1: "いっかい", 6: "ろっかい", 8: "はっかい", 10: "じゅっかい"}), "秒": ("びょう", {}), "度": ("ど", {}), "本": ("ほん", {1: "いっぽん", 3: "さんぼん", 6: "ろっぽん", 8: "はっぽん", 10: "じゅっぽん"}),
        "歳": ("さい", {1: "いっさい", 8: "はっさい", 10: "じゅっさい", 20: "はたち"}), "センチ": ("センチ", {}), "キロ": ("キロ", {}), "勝": ("しょう", {1: "いっしょう", 8: "はっしょう", 10: "じゅっしょう"}),
        "敗": ("はい", {1: "いっぱい", 3: "さんぱい", 4: "よんぱい", 6: "ろっぱい", 8: "はっぱい", 10: "じゅっぱい"}), "戦": ("せん", {}), "年": ("ねん", {4: "よねん", 7: "ななねん", 9: "きゅうねん"}), "ラウンド": ("ラウンド", {}),
        "つ": ("つ", {1: "ひとつ", 2: "ふたつ", 3: "みっつ", 4: "よっつ", 5: "いつつ", 6: "むっつ", 7: "ななつ", 8: "やっつ", 9: "ここのつ"}), "人": ("にん", {1: "ひとり", 2: "ふたり", 4: "よにん"}), "割": ("わり", {4: "よんわり", 7: "ななわり", 9: "きゅうわり"}),
        "分": ("ふん", {1: "いっぷん", 3: "さんぷん", 4: "よんぷん", 6: "ろっぷん", 8: "はっぷん", 10: "じゅっぷん"}), "歩": ("ほ", {1: "いっぽ", 3: "さんぽ"}), "": ("", {})}
ONES = ["", "いち", "に", "さん", "よん", "ご", "ろく", "なな", "はち", "きゅう"]


def kana(n):
    """整数の読み（0〜9999）。"""
    if n == 0:
        return "ゼロ"
    out, rest = "", n
    for size, name, odd in ((1000, "せん", {1: "せん", 3: "さんぜん", 8: "はっせん"}), (100, "ひゃく", {1: "ひゃく", 3: "さんびゃく", 6: "ろっぴゃく", 8: "はっぴゃく"}), (10, "じゅう", {1: "じゅう"})):
        d, rest = divmod(rest, size)
        if d:
            out += odd.get(d, ONES[d] + name)
    return out + ONES[rest]


def number(m):
    n, unit = int(m[1]), m[3] or ""
    if m[2]:  # 小数
        return kana(n) + "てん" + "".join("ゼロ" if c == "0" else ONES[int(c)] for c in m[2][1:]) + UNIT.get(unit, (unit,))[0]
    name, odd = UNIT.get(unit, (unit, {}))
    if n in odd:
        return odd[n]
    tail = n % 10 or 10
    if n > 10 and tail in odd and unit not in ("つ", "人", "歳"):
        return (kana(n - tail) if tail < 10 else kana(n - 10) if n > 10 else "") + odd[tail]
    return kana(n) + name


LETTERS = dict(zip("ABCDEFGHIJKLMNOPQRSTUVWXYZ", "エー ビー シー ディー イー エフ ジー エイチ アイ ジェー ケー エル エム エヌ オー ピー キュー アール エス ティー ユー ブイ ダブリュー エックス ワイ ゼット".split()))


def spoken(text):
    """字幕の文 → 読ませる文: 数を読みに直し、名前の中の「・」と記号を落とす。"""
    text = re.sub(r"[〇一二三四五六七八九]{3,4}(?=年)", lambda m: "".join(str(DIGITS.index(c)) for c in m[0]), text)  # 二〇二四年
    text = text.replace("目のあたり", "めのあたり")  # 「まのあたり」と読まれる
    text = re.sub(r"[一二三四五六七八九]{1}(?=[発回秒度本歳勝敗戦つ割分歩])", lambda m: str(DIGITS.index(m[0])), text)
    text = text.replace("十", "10") if re.search(r"十(?=[発回秒度本歳勝敗戦割])", text) else text
    text = re.sub(r"K\.?O\.?", "ケーオー", text)
    text = re.sub(r"Voxing", "ボクシング", text)
    text = re.sub(r"[A-Z]{2,}", lambda m: "".join(LETTERS[c] for c in m[0]), text)  # 団体の略称。英字のままだと声にならない
    text = re.sub(r"(\d+)(\.\d+)?\s*(発|回|秒|度|本|歳|センチ|キロ|勝|敗|戦|年|ラウンド|つ|人|割|分|歩)?", number, text)
    return re.sub(r"[・「」『』（）()]", "", text).replace("……", "、").replace("…", "、").replace("—", "、")


def sentences(s):
    return [x for x in re.split(r"(?<=[。？！?!])", s) if re.search(r"\w", x)]


def raised(x, pitch):
    if pitch == 1.0:
        return x
    x = np.asarray(x).reshape(-1)
    return np.interp(np.arange(0, len(x) - 1, pitch), np.arange(len(x)), x)


class Voice:
    def __init__(self, engine, out):
        self.model, self.out, self.g2p = KittenTTS2Tiny(os.path.join(engine, "models", "kitten-tts-2-mini"), threads=4), out, phonemize_v2.get_g2p("ja")
        os.makedirs(out, exist_ok=True)

    def make(self, text, voice="Haruto", speed=1.0, pitch=1.0):
        """pitch は声の高さの倍率: その分ゆっくり話した声を縮めて、速さ speed のまま高くする（熱の入った声）。"""
        parts = [[x] for x in sentences(spoken(text))] or [[spoken(text)]]
        path = f"{self.out}/{hashlib.sha1(f'{parts}|{voice}|{speed}|{pitch}'.encode()).hexdigest()[:14]}.wav".replace("\\", "/")
        if not os.path.exists(path + ".json"):
            made = {x: raised(np.clip(self.model.generate(x, voice=voice, language="ja", speed=speed / pitch), -1, 1), pitch) for p in parts for x in p}
            loud = [[x] for p in parts for x in p if np.abs(made[x]).max(initial=0) > .01]  # 声にならない文（1 文字だけ・記号だけの切れ端）は飛ばす
            audio, cuts = joined(made.get, loud, self.model.sample_rate) if loud else (np.zeros(int(.1 * self.model.sample_rate)), [0])
            sf.write(path, audio, self.model.sample_rate, subtype="PCM_16")
            json.dump({"wav": path, "seconds": round(len(audio) / self.model.sample_rate, 3), "cuts": cuts, "silent": len(loud) < len(parts), "phonemes": " | ".join(phonemize_v2.phonemize_lang(self.g2p, x, "ja") for p in parts for x in p)},
                      open(path + ".json", "w", encoding="utf-8"), ensure_ascii=False)
        return json.load(open(path + ".json", encoding="utf-8"))


def serve(engine, out, port):
    voice = Voice(engine, out)

    class Handler(BaseHTTPRequestHandler):
        def do_POST(self):
            try:
                body, code = voice.make(**json.loads(self.rfile.read(int(self.headers["Content-Length"])))), 200
            except Exception as e:  # noqa: BLE001 — 呼んだ側へ理由を返す（1 文の失敗で口を閉じない）
                body, code = {"error": f"{type(e).__name__}: {e}"}, 500
            data = json.dumps(body, ensure_ascii=False).encode()
            self.send_response(code)
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)

        def log_message(self, *a):
            pass

    print("ready", flush=True)
    HTTPServer.request_queue_size = 64  # 何本もの試合が並んで頼む
    HTTPServer(("127.0.0.1", int(port)), Handler).serve_forever()


if __name__ == "__main__":
    if sys.argv[3].isdigit():
        serve(*sys.argv[1:4])
    else:  # 読みの確かめ: 文を渡すと長さと音素を出す
        v = Voice(*sys.argv[1:3])
        for x in sys.argv[3:]:
            for speed in (1.0, 1.25):
                r = v.make(x, "Haruto", speed)
                print(speed, r["seconds"], spoken(x), r["phonemes"])
