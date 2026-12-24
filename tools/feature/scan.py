"""候補の試合を小さく通しで撮って、コマの一覧にする（下見）。 usage: py -3 -X utf8 tools/feature/scan.py <番組の場所> <札の名>:<種>[:始め:終わり[:撮り方の JSON]] ..."""
import json
import os
import subprocess
import sys

root = sys.argv[1]
exe = os.environ.get("ARENA", os.path.abspath("games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.exe"))
os.makedirs(f"{root}/scan", exist_ok=True)
for a in sys.argv[2:]:
    p = a.split(":", 4)
    name, seed = p[0], int(p[1])
    start, end = (float(p[2]), float(p[3])) if len(p) > 3 else (0, 30)
    card = json.load(open(f"{root}/cards/{name}.json", encoding="utf-8")) | {"seed": seed}
    out = f"{name}_{seed}" + (f"_{start:g}" if start else "")
    card["takes"] = [{"name": out, "from": start, "to": end, "el": 14, "dist": 4.2} | (json.loads(p[4]) if len(p) > 4 else {})]
    json.dump(card, open(f"{root}/scan/{out}.json", "w"))
    r = subprocess.run([exe, "feature", "--card", f"{root}/scan/{out}.json", "--film", f"{root}/scan", "--width", "640", "--height", "360", "--fps", "15", "--supersample", "1"], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if r.returncode:
        print(a, "NG", r.stderr[-300:])
        continue
    subprocess.run([sys.executable, "tools/sheet.py", f"{root}/scan/{out}.mp4", f"{root}/scan/{out}.png", "--count", "20", "--cols", "5", "--width", "380"], capture_output=True)
    print(a, "ok", flush=True)
