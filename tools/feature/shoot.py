"""番組の本撮り: shows/<番組>_shots.json の試合を 1 本ずつ撮り、<場所>/clips/<試合>/<撮り>.mp4 に置く。GPU を使うので 1 本ずつ。
環境変数 DRAFT=1 なら、構成を確かめる粗い下撮り（480x270、布の服なし。done を置かないので、本撮りで上書きされる）。
usage: py -3 -X utf8 tools/feature/shoot.py <番組の場所> <shots.json> [試合 ...]   （試合を省くと、まだ撮っていない物を全部）
"""
import json
import os
import subprocess
import sys

root, shots, only = sys.argv[1], json.load(open(sys.argv[2], encoding="utf-8")), sys.argv[3:]
exe = os.environ.get("ARENA", os.path.abspath("games/MiniRing.Arena/bin/Release/net10.0/miniring-arena.exe"))
draft = bool(os.environ.get("DRAFT"))
common = shots["common"]
for name, s in shots["fights"].items():
    out = f"{root}/clips/{name}"
    if (only and name not in only) or (not only and os.path.exists(out + "/done")):
        continue
    os.makedirs(out, exist_ok=True)
    folder = "cards/f" if os.path.isdir(f"{root}/cards/f") else "cards"
    card = json.load(open(f"{root}/{folder}/{s['card']}.json", encoding="utf-8")) | {"seed": s["seed"]} | {k: s[k] for k in ("light", "mood") if k in s}
    if draft:
        card["attire"] = "none"
    card["takes"] = []
    for t in s.get("std", []):  # 通しの決まった撮り（A 横・B 低く近く・C 上から）
        card["takes"].append(common[t] | {"name": t, "from": 0, "to": s["end"]} | s.get("over", {}).get(t, {}))
    card["takes"] += s.get("takes", [])
    path = f"{out}/card.json"
    json.dump(card, open(path, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    r = subprocess.run([exe, "feature", "--card", path, "--film", out, *(["--width", "480", "--height", "270"] if draft else ["--supersample", "1.5"])], capture_output=True, text=True, encoding="utf-8", errors="replace")
    ok = r.returncode == 0
    print(name, "ok" if ok else "NG " + (r.stderr or r.stdout)[-300:], r.stdout.strip().splitlines()[-1] if ok else "", flush=True)
    if ok and not draft:
        open(out + "/done", "w").close()
