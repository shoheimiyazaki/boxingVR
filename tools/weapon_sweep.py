#!/usr/bin/env python3
"""武器戦の面白さ（weaponexcitement）で、教育の候補（education.weaponBot の差分）を比べる掃引。
使い方: py -3 tools/weapon_sweep.py <候補の JSON> [--chars jin,konrad,edgar] [--bouts 8] [--seed 1] [--out 表.md]
候補の JSON: {"名前": {"キャラ id": {weaponBot の差分}, ...}, ...}（空の {} は教育を変えない基準）。
各候補を Arena の weaponexcitement で回し、平均の面白さ・各小点・決着率・平均の秒を 1 行の表にする。"""
import argparse, json, os, re, subprocess, sys, tempfile

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("candidates")
    ap.add_argument("--chars", default="jin,konrad,edgar")
    ap.add_argument("--bouts", default="8")
    ap.add_argument("--seed", default="1")
    ap.add_argument("--seconds", default="90")
    ap.add_argument("--parallel", default="10")
    ap.add_argument("--out")
    a = ap.parse_args()
    cands = json.load(open(a.candidates, encoding="utf-8"))
    rows = []
    for name, overlay in cands.items():
        with tempfile.NamedTemporaryFile("w", suffix=".json", delete=False, encoding="utf-8") as f:
            json.dump(overlay, f)
            ov = f.name
        cmd = ["dotnet", "run", "--no-build", "--project", "games/MiniRing.Arena", "-c", "Release", "--", "weaponexcitement",
               "--chars", a.chars, "--bouts", a.bouts, "--seed", a.seed, "--seconds", a.seconds, "--parallel", a.parallel]
        if overlay:
            cmd += ["--overlay", ov]
        out = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8").stdout
        os.unlink(ov)
        m = re.search(r"\*\*平均\*\*: 面白さ ([\d.]+)（技 (\d+)・守り (\d+)・間合い (\d+)・緩急 (\d+)・ドラマ (\d+)・長さ ([\d.]+)・無謀 ([\d.]+)）、決着 (\d+)%、平均 ([\d.]+) 秒.*?守りなしの被弾 (\d+)/(\d+)、相打ち (\d+)", out)
        if not m:
            print(name, "解析できず", out[-300:], file=sys.stderr)
            continue
        rows.append((name,) + m.groups())
        print(name, m.groups(), flush=True)
    head = "| 候補 | 面白さ | 技 | 守り | 間合い | 緩急 | ドラマ | 長さ | 無謀 | 決着% | 秒 | 守りなし | 当たり | 相打ち |\n|---|---|---|---|---|---|---|---|---|---|---|---|---|---|\n"
    text = head + "\n".join("| " + " | ".join(r) + " |" for r in rows) + "\n"
    print(text)
    if a.out:
        open(a.out, "w", encoding="utf-8").write(text)

main()
