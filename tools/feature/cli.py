"""番組の命令の口（どの番組も同じ）。番組のファイルは Show を並べてから main(s, 台本) を呼ぶ。
usage: py -3 -X utf8 tools/feature/shows/<番組>.py voice | plan [x] | chapter <章,章|all> [--preview] | mix | join <出力>
"""
import json
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

KIT = "C:/Users/smiya/KittenTTSKit/engine"
HERE = os.path.dirname(os.path.abspath(__file__))


def sentences(s):
    return [x for x in re.split(r"(?<=[。？！])", s) if x.strip()]


def voice(root, lines):
    """台本（id → (字幕, 読み, 声, 速さ)。読みは None なら字幕のまま）から声を作る。変わっていない文は作り直さない。"""
    os.makedirs(f"{root}/voice", exist_ok=True)
    rows = []
    for k, v in lines.items():
        text, say, who, speed = (tuple(v) + (None, None, None))[:4]
        shown, spoken = text.split("／"), (say or text).replace("……", "").split("／")
        if len(shown) != len(spoken):
            raise SystemExit(f"{k}: 字幕と読みの「／」の数が違います")
        rows.append(dict(id=k, text=text, say="".join(spoken), parts=[sentences(x) for x in spoken], voice=who or "Yuki", speed=speed or 1.0))
    json.dump(rows, open(f"{root}/voice/lines.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    subprocess.run([f"{KIT}/python/python.exe", "-s", "-X", "utf8", f"{HERE}/say.py", KIT, f"{root}/voice/lines.json", f"{root}/voice"], check=True)


def main(s, lines, trim="-0.8dB"):
    cmd, root = sys.argv[1], s.root
    if cmd == "voice":
        return voice(root, lines)
    build, preview = f"{root}/build", "--preview" in sys.argv
    os.makedirs(build, exist_ok=True)
    if cmd == "plan":
        for n, a in s.marks:
            print(f"{n:10s} {int(a // 60)}:{a % 60:04.1f}  ({s.range(n)[1] - a:.1f}s)")
        print(f"全体 {int(s.t // 60)}:{s.t % 60:04.1f}")
        print(*s.warnings, sep="\n")
        if s.missing:
            print("まだ無い素材:", sorted(s.missing))
        unused = set(lines) - {x[0] for x in s.says}
        if unused:
            print("使っていない台詞:", sorted(unused))
        if len(sys.argv) > 2:
            for it in s.items:
                print(f"{it.start:7.2f} {it.dur:5.2f} {it.name}")
    elif cmd == "chapter":
        names = [n for n, _ in s.marks] if sys.argv[2] == "all" else sys.argv[2].split(",")
        # 章ごとに別のプロセスで書く（同時に 3 本まで。メモリの少ない PC で 1 本 0.5 GB ほど）
        if len(names) == 1:
            s.render(names[0], f"{build}/{names[0]}{'.preview' if preview else ''}.mp4", preview)
            return
        with ThreadPoolExecutor(int(os.environ.get("JOBS", 3))) as pool:
            for n, r in zip(names, pool.map(lambda n: subprocess.run([sys.executable, "-X", "utf8", sys.argv[0], "chapter", n, *(["--preview"] if preview else [])], capture_output=True, text=True, encoding="utf-8", errors="replace"), names)):
                print(n, "ok" if r.returncode == 0 else r.stderr[-500:], flush=True)
    elif cmd == "mix":
        s.mix(f"{build}/mix.wav")
    elif cmd == "join":
        open(f"{build}/list.txt", "w").writelines(f"file '{n}{'.preview' if preview else ''}.mp4'\n" for n, _ in s.marks)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", f"{build}/list.txt", "-i", f"{build}/mix.wav", "-map", "0:v", "-map", "1:a", "-c:v", "copy",
                        "-af", f"volume={trim}", "-c:a", "aac", "-aac_coder", "fast", "-b:a", "256k", "-movflags", "+faststart", sys.argv[2]], check=True)
        print(sys.argv[2])
