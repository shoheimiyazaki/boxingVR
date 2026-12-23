#!/usr/bin/env python3
"""刃こぼれの数え上げ: *.hits.csv の Cut 行から、武器の鉄が 1 打で何セル削れたか（刃の側・相手の側）を、相手の物ごとに数える。

    py -3 tools/swordsnap/chips.py <フォルダ> ..."""
import csv, glob, os, re, sys
from collections import defaultdict

sys.stdout.reconfigure(encoding="utf-8")
WEAPONS = {"Katana", "Longsword", "IronSword"}
iron = lambda s: sum(int(n) for n in re.findall(r"Iron:(\d+)", s or ""))
for folder in sys.argv[1:]:
    rows, big = defaultdict(lambda: [0, 0, 0, 0, 0]), []
    files = glob.glob(os.path.join(folder, "*.hits.csv"))
    for path in files:
        with open(path, encoding="utf-8-sig", newline="") as f:
            for r in csv.DictReader(f):
                if r["kind"] != "Cut" or r["tool"] not in WEAPONS:
                    continue
                own, other = iron(r["removed_tool"]), iron(r["removed_victim"])
                part = r["part"] if r["part"] in WEAPONS | {"Shield", "WoodenClub", "Staff"} else "体・床など"
                t = rows[r["tool"], part]
                t[0] += 1; t[1] += own > 0; t[2] += own; t[3] = max(t[3], own); t[4] += other
                if own >= 6 or other >= 6:
                    big.append((os.path.basename(path)[:-9], r["time"], r["tool"], part, own, other, r["speed"], r["force"], r["energy_spent"], "折れ" if "snapped=" in r["note"] else ""))
    print(f"\n## {folder}（{len(files)} 試合）\n\n| 刃 | 当たった物 | 接触 | 刃が欠けた接触 | 刃の鉄の損 [セル] | 1 打の最大 | 相手の鉄の損 |\n|---|---|---:|---:|---:|---:|---:|")
    for k, t in sorted(rows.items()):
        print(f"| {k[0]} | {k[1]} | " + " | ".join(map(str, t)) + " |")
    print("\n1 打で 6 セル以上:\n\n| 試合 | 時刻 | 刃 | 相手 | 刃の損 | 相手の損 | 速さ | 力 [N] | 仕事 [J] | |\n|---|---:|---|---|---:|---:|---:|---:|---:|---|")
    for b in sorted(big, key=lambda b: -max(b[4], b[5])):
        print("| " + " | ".join(map(str, b)) + " |")
