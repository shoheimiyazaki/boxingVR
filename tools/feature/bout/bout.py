"""1 試合を、1 本の番組にする（撮影 → 計画 → 語り → 実況と解説 → 組み立て）。必要なのは札 1 枚だけ。

  py -3 -X utf8 tools/feature/bout/bout.py <場所> [段 ...]     場所には card.json（{"fighters": ["dmitri", "yoandry"], "org": "wvc", "rounds": 6, "seconds": 700, "referee": true, "seed": 15}）

段（省けば全部、上から順）: record 試合の記録 / words 番組の語り（演出役が、冒頭の場面・題名・問い・答えを決める）/ shoot 計画と本撮り / picture 絵だけの下見（話し手が見る画面）/
talk 実況と解説（tools/tvshow/prospective/run.js）/ build 本書き出し。できあがりは <場所>/<場所の名前>.mp4。
環境変数 ARENA で撮りに使う exe、TALK_MODEL で実況と解説を書く LLM（既定 sonnet）。説明は docs/commentary/BOUT_SHOW.md。
"""
import json
import os
import re
import subprocess
import sys
import time
import urllib.request
import wave

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(f"{HERE}/../../..")
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import cli  # noqa: E402
import director  # noqa: E402
import feed  # noqa: E402
import plan  # noqa: E402
import record  # noqa: E402
import screens as S  # noqa: E402
from edit import Show, still  # noqa: E402

EXE = os.environ.get("ARENA", f"{REPO}/games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.exe")
PORT = 47811
URL = f"http://127.0.0.1:{PORT}"
STAGES = ("record", "words", "shoot", "picture", "talk", "build")
HOOK, ANSWER = 6.7, 12.0  # 番組の語りが使える秒（冒頭・最後）
TRACKS = ("hush", "toro_thin", "maai", "maai_drive", "count", "adios")
NAMES = {"announcer": (255, 253, 247), "commentator": (255, 226, 158)}  # 字幕の色: 実況は白、解説は黄


def read(path):
    return json.load(open(path, encoding="utf-8"))


def save(path, x):
    json.dump(x, open(path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)


def voices(root):
    """読み上げの口（say_server.py）が無ければ起こす。"""
    def alive():
        try:
            director.say(URL, "はい。", voice="Yuki")
            return True
        except OSError:
            return False
    if alive():
        return
    subprocess.Popen([f"{cli.KIT}/python/python.exe", "-s", "-X", "utf8", f"{HERE}/../say_server.py", cli.KIT, f"{os.path.dirname(root)}/voice", str(PORT)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    for _ in range(60):
        time.sleep(1)
        if alive():
            return
    raise SystemExit("読み上げの口が起きません")


def do_record(root):
    os.makedirs(f"{root}/record", exist_ok=True)
    seed = read(f"{root}/card.json")["seed"]
    runs = [subprocess.Popen([EXE, "feature", "--card", f"{root}/card.json", *x], stdout=subprocess.DEVNULL) for x in (["--clinic", f"{root}/record/bout"], ["--seeds", f"{seed}-{seed}", "--out", f"{root}/record/bout.jsonl"])]
    if any(p.wait() for p in runs):
        raise SystemExit("試合の記録が失敗しました")


def do_shoot(root):
    b, card, people = record.load(root)
    segs, takes = plan.program(b, read(f"{root}/words.json")["scene"], max(p["profile"]["heightCm"] for p in people.values()))
    save(f"{root}/plan.json", segs)
    shoot(root, card, takes)


def shoot(root, card, takes):
    """足りない撮りだけを撮る。何を撮ったかは taken.json に残す（ライブの版 live.py も同じ所に足す）。"""
    os.makedirs(f"{root}/cards", exist_ok=True)
    save(f"{root}/cards/card.json", card)
    have = {f[:-4] for f in os.listdir(f"{root}/clips/bout")} if os.path.isdir(f"{root}/clips/bout") else set()
    old = {t["name"]: t for t in read(f"{root}/taken.json")} if os.path.exists(f"{root}/taken.json") else {}
    todo = [t for t in takes if t["name"] not in have or old.get(t["name"]) != t]  # 指定の変わっていない撮りは撮り直さない
    if todo:
        save(f"{root}/shots.json", plan.shots(card, todo))
        subprocess.run([sys.executable, "-X", "utf8", f"{HERE}/../shoot.py", root, f"{root}/shots.json", "bout"], check=True, env=os.environ | {"ARENA": EXE})
    if not all(os.path.exists(f"{root}/clips/bout/{t['name']}.mp4") for t in takes):
        raise SystemExit("撮れていない撮りがあります")
    save(f"{root}/taken.json", list((old | {t["name"]: t for t in takes}).values()))


def do_words(root):
    voices(root)
    b, _, people = record.load(root)
    w = director.write(b, people, {"question": HOOK, "answer": ANSWER}, [x["what"] for x in plan.openings(b)], URL)
    save(f"{root}/words.json", w)
    print(w["title"], "|", w["question"], "|", w["answer"])


def music(root):
    need = [t for t in TRACKS if not os.path.exists(f"{root}/music/{t}.wav")]
    if need:
        os.makedirs(f"{root}/music", exist_ok=True)
        subprocess.run([sys.executable, "-X", "utf8", f"{HERE}/../music_fight.py", f"{root}/music", ",".join(need)], check=True, stdout=subprocess.DEVNULL)


def do_picture(root):
    music(root)
    s = show(root)
    s.render_all(f"{root}/picture.mp4", preview=True)
    a, z = feed.talk_span(read(f"{root}/plan.json"))
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", f"{a:.3f}", "-i", f"{root}/picture.mp4", "-t", f"{z - a:.3f}", "-c:v", "libx264", "-preset", "veryfast", "-g", "15", f"{root}/b1.mp4"], check=True)


def do_talk(root):
    voices(root)
    b, card, people = record.load(root)
    feed.write(root, b, read(f"{root}/plan.json"), card, people)
    subprocess.run(["node", f"{REPO}/tools/tvshow/prospective/run.js", "--card", f"{root}/talk.card.json", "--bout", "b1", "--voice", URL, "--model", os.environ.get("TALK_MODEL", "sonnet")], check=True, cwd=REPO)


def do_build(root):
    s = show(root, talk=True)
    s.mix(f"{root}/mix.wav")
    s.render_all(f"{root}/final.silent.mp4")
    out = f"{root}/{os.path.basename(root)}.mp4"
    join(f"{root}/final.silent.mp4", f"{root}/mix.wav", out)
    print(out)


def join(picture, sound, out):
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", picture, "-i", sound, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-af", "volume=-0.8dB", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", out], check=True)


# ---- 組み立て ----
class BoutShow(Show):
    """話した時刻の決まった語り（実況・解説）を、そのまま置く番組。字幕は話し手の色で、長い文は読点で分ける。"""
    script = os.path.abspath(__file__)  # 章を書く別のプロセスで動かすファイル

    def place(self, key, text_, voice, at, who=None, sub=True):
        self.voices[key], self.lines[key] = voice, text_
        self.who[key] = who
        self.says.append((key, at, sub))

    def captions(self):
        out = []
        for key, start, sub in self.says:
            if not sub:
                continue
            v, rows = self.voices[key], []
            parts = [x for x in re.split(r"(?<=[。？！?!])", self.lines[key]) if re.search(r"\w", x)]
            times = [c for c in v["cuts"]][:len(parts)] + [v["seconds"] + .25]
            for p, t0, t1 in zip(parts, times, times[1:]):
                pieces = pack(p)
                whole = sum(map(len, pieces))
                for q in pieces:
                    d = (t1 - t0) * len(q) / whole
                    rows.append((start + t0, start + t0 + d - .03, q))
                    t0 += d
            out += [(a, z, q, self.who[key]) for a, z, q in rows]
        out.sort(key=lambda r: r[0])
        return [(a, min(z, out[i + 1][0] - .02) if i + 1 < len(out) else z, q, w) for i, (a, z, q, w) in enumerate(out)]

    def render_all(self, out, preview=False):
        """章に分けて並べて書き、1 本につなぐ。環境変数 CHAPTERS（rest1,stats など）があれば、その章だけを書き直し、残りは前に書いた物を使う。"""
        from concurrent.futures import ThreadPoolExecutor
        names = [m[0] for m in self.marks]
        folder = f"{self.root}/build"
        os.makedirs(folder, exist_ok=True)
        files = [f"{folder}/{n}{'.preview' if preview else ''}.mp4" for n in names]
        only = [c for c in os.environ.get("CHAPTERS", "").split(",") if c]
        todo = [(n, f) for n, f in zip(names, files) if not only or n in only or not os.path.exists(f)]
        with ThreadPoolExecutor(int(os.environ.get("JOBS", 3))) as pool:
            for r in pool.map(lambda x: subprocess.run([sys.executable, "-X", "utf8", self.script, self.root, "chapter", x[0], x[1], "1" if preview else ""], capture_output=True, text=True, encoding="utf-8", errors="replace"), todo):
                if r.returncode:
                    raise SystemExit(r.stderr[-800:])
        open(f"{folder}/list.txt", "w").writelines(f"file '{f}'\n" for f in files)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", f"{folder}/list.txt", "-c", "copy", out], check=True)


def pack(s, most=26):
    """長い文を、読点の所で most 字くらいずつに分ける。"""
    out = [""]
    for x in re.split(r"(?<=[、])", s):
        if out[-1] and len(out[-1]) + len(x) > most:
            out.append("")
        out[-1] += x
    return out


def subtitle(f, row, alpha):
    s, who = row
    color = NAMES.get(who, (255, 253, 247))
    S.blend(f, S.text(s, 46 if len(s) <= 34 else 40, color, S.SANS, 700, stroke=5, stroke_color=(12, 11, 10), shadow=4), S.W / 2, S.H - 62, alpha, "mb")


def show(root, talk=False):
    b, _, people = record.load(root)
    segs, words = read(f"{root}/plan.json"), read(f"{root}/words.json")
    s = BoutShow(root)
    s.voices, s.who = {}, {}
    take = lambda x: "bout/" + x["take"]
    hook = segs[0]
    names = f"{b.names['red']}　対　{b.names['blue']}"
    part = None
    for i, g in enumerate(segs):
        if g["part"] != part:
            part = g["part"]
            s.chapter(part)
        if g["part"] == "open":
            s.music("hush", gain=-9, fade_in=.6)
            s.clip(take(g), g["from"], g["from"] + g["dur"], look=S.LOOK + ",eq=saturation=.7")
            s.sound("boom", at=0, gain=-2)
        elif g["kind"] == "title":
            frame = still(f"{root}/clips/{take(hook)}.mp4", hook["from"] + hook["dur"] - .05, S.LOOK)
            s.card(g["dur"], S.title(words["title"], frame, names))
            s.music("toro_thin", at=-1.0, gain=-14, fade_in=.8)
        elif g.get("role") == "tape":
            other = people["red"] if g["who"] == "blue" else None
            s.clip(take(g), g["from"], g["from"] + g["dur"], look=S.LOOK, over=[S.tape(people[g["who"]], other, g["who"])], gain=-60)
        elif g.get("role") == "live":
            if segs[i - 1]["part"] != g["part"]:
                s.music("maai" if g["round"] == 1 else "maai_drive", skip=0 if g["round"] == 1 else 8, gain=-21, fade_in=1.5)
            lying = re.compile(r"r\d+[FO]")
            if lying.match(g["take"]) and not lying.match(segs[i - 1].get("take", "")):
                s.music("count", gain=-13, fade_in=.4)
            risen = next((d for d in b.downs if d["up"] and g["a"] <= d["up"] < g["b"] + .01), None)
            s.clip(take(g), g["from"], g["from"] + g["dur"], look=S.LOOK, over=[S.board(b, g), S.calls(b, g), S.count(b, g)], gain=2)
            if risen:
                s.music("maai_drive", gain=-19, fade_in=.8)
        elif g.get("role") == "again":
            if segs[i - 1]["part"] != g["part"]:
                s.sound("whoosh", gain=-4)
                s.music("hush", gain=-15, fade_in=.6)
            s.clip(take(g), g["from"], g["from"] + g["dur"], look=S.LOOK + ",eq=saturation=.82", over=[S.slow(b, g)], gain=0)
        elif g["kind"] == "verdict":
            back = segs[i - 1]
            s.stop(at=0, fade=.3)
            s.freeze(take(back), min(back["from"] + back["dur"] - .1, s.length(take(back)) - .1), g["dur"], look=S.LOOK, zoom=.05, over=[S.verdict(b)])
            s.sound("boom", at=0, gain=-3)
        elif g["kind"] == "map":
            s.music("toro_thin", skip=20, gain=-17, fade_in=.6)
            s.card(g["dur"], S.body_map(b))
        elif g["kind"] == "answer":
            back = next(x for x in reversed(segs) if x.get("role") == "again")
            s.music("adios", gain=-13, fade_in=1.0)
            s.freeze(take(back), min(back["from"] + back["dur"] - .1, s.length(take(back)) - .1), g["dur"], look=S.LOOK + ",eq=brightness=-.12:saturation=.5", zoom=.09, over=[closing(words["title"])])
    s.stop(at=-.2, fade=1.0)
    s.place("question", words["question"], words["voices"]["question"], .5)
    end = segs[-1]
    s.place("answer", words["answer"], words["voices"]["answer"], end["at"] + .4)
    if talk:
        a, _ = feed.talk_span(segs)
        lines = read(f"{root}/b1.extras.json")["lines"]
        if not re.search(r"[。！？!?]$", lines[-1]["text"]):  # 番組の終わりで切れた切れ端
            lines.pop()
        for i, x in enumerate(lines):
            voice, line = (stopped(root, x), x["text"].strip() + ("" if re.search(r"[。！？!?]$", x["text"].strip()) else "――")) if x.get("stopped") else (x["voice"], x["text"])
            s.place(f"t{i}", line, voice, a + x["at"], x["speaker"], sub=not x.get("overlap"))
    s.says.sort(key=lambda x: x[1])
    return s


def stopped(root, x):
    """遮られた台詞: 全文の声を、遮られた所で短く絞って終える。"""
    v, out = x["whole"], f"{root}/build/stopped_{int(x['at'] * 10):05d}.wav"
    with wave.open(v["wav"]) as f:  # 16 ビットの 1 本（say_server.py）
        rate = f.getframerate()
        audio = np.frombuffer(f.readframes(int((x["stopped"] + .06) * rate)), np.int16).astype(np.float64)
    end = len(audio)
    fade = min(end, int(.08 * rate))
    audio[end - fade:] *= np.linspace(1, 0, fade)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with wave.open(out, "wb") as f:
        f.setparams((1, 2, rate, 0, "NONE", ""))
        f.writeframes(audio.astype(np.int16).tobytes())
    return {"wav": out, "seconds": end / rate, "cuts": [c for c in v["cuts"] if c < end / rate - .1]}


def closing(name):
    def over(f, t, dur):
        k = S.ease((t - dur + 1.6) / .4)
        S.dim(f, 1 - .7 * k)
        S.blend(f, S.text(name, 104, S.WHITE, S.SERIF, 900, spacing=.06, shadow=8), S.W / 2, S.H / 2, k, "mm")
    return over


def chapter(sh, name, out, preview=False):
    """1 つの章だけを書く（render_all が、章ごとに別のプロセスで呼ぶ）。"""
    import edit
    rows = sh.captions()
    sh.captions = lambda: [(a, z, (q, w)) for a, z, q, w in rows]
    edit.subtitle = subtitle
    sh.render(name, out, preview)


if __name__ == "__main__":
    where, stages = os.path.abspath(sys.argv[1]).replace("\\", "/"), sys.argv[2:]
    if stages[:1] == ["chapter"]:
        talked = os.path.exists(f"{where}/b1.extras.json") and not stages[3:] == ["1"]
        chapter(show(where, talked), stages[1], stages[2], stages[3:] == ["1"])
        sys.exit()
    for stage in stages or STAGES:
        t0 = time.time()
        globals()[f"do_{stage}"](where)
        print(f"{stage}: {time.time() - t0:.0f} 秒", flush=True)
