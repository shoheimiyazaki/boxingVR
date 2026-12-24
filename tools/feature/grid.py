"""同じ組の試合を種ごとに小さく撮り、3x3 に並べた 1 本にする。 usage: py -3 tools/feature/grid.py <番組の場所> <札> <名前> <秒> 種,種,...（9 つ）"""
import json, os, subprocess, sys
root, card, name, seconds, seeds = sys.argv[1], sys.argv[2], sys.argv[3], float(sys.argv[4]), sys.argv[5].split(",")
exe, tmp = os.path.abspath("games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.exe"), f"{root}/work/grid_{name}"
os.makedirs(tmp, exist_ok=True)
for s in seeds:
    c = json.load(open(f"{root}/cards/f/{card}.json", encoding="utf-8")) | {"seed": int(s), "takes": [{"name": s, "from": 0, "to": seconds, "dist": 3.6, "el": 12, "az": 8, "shake": 0}]}
    json.dump(c, open(f"{tmp}/{s}.json", "w"))
    subprocess.run([exe, "feature", "--card", f"{tmp}/{s}.json", "--film", tmp, "--width", "640", "--height", "360"], check=True, capture_output=True)
ins = [a for s in seeds for a in ("-i", f"{tmp}/{s}.mp4")]
lay = "|".join(f"{(i % 3) * 640}_{i // 3 * 360}" for i in range(9))
f = "".join(f"[{i}:v]crop=636:356,pad=640:360:2:2:0x0e0d0c[v{i}];" for i in range(9)) + "".join(f"[v{i}]" for i in range(9)) + f"xstack=inputs=9:layout={lay}[v];" + "".join(f"[{i + 9}:a]" for i in range(9)) + "amix=inputs=9:normalize=0,volume=0.6[a]"
ins2 = [a for s in seeds for a in ("-i", f"{tmp}/{s}.wav")]
out = f"{root}/clips/{name}"
subprocess.run(["ffmpeg", "-y", "-v", "error", *ins, *ins2, "-filter_complex", f, "-map", "[v]", "-c:v", "libx264", "-crf", "15", "-preset", "veryfast", "-pix_fmt", "yuv420p", "-r", "60", out + ".mp4", "-map", "[a]", out + ".wav"], check=True)
open(out + ".track.csv", "w").writelines("\n" for _ in range(int(seconds * 60) + 1))
print(out)
