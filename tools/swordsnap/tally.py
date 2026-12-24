#!/usr/bin/env python3
"""剣の折れの測定（remote-sweep.sh が持ち帰った *.snaps.tsv）を表にする。

    py -3 tools/swordsnap/tally.py <フォルダ> [<もう 1 つのフォルダ> ...]

握られている武器の折れだけを数える。組 × 種の群（21〜28 = 前から使っている種、101〜108 = 使っていない種）ごとの折れた回数と、
折れた 1 回ごとの所・力・限界比・断面の残り・折れて落ちた側の質量を出す。"""
import csv, glob, os, re, statistics as st, sys
from collections import Counter, defaultdict

sys.stdout.reconfigure(encoding="utf-8")


def load(folder):
    bouts = {}
    for path in glob.glob(os.path.join(folder, "*.snaps.tsv")):
        m = re.match(r"(\w+?)_(\w+)_seed(\d+)\.snaps\.tsv$", os.path.basename(path))
        if m:
            with open(path, encoding="utf-8-sig", newline="") as f:
                bouts[(f"{m[1]}–{m[2]}", int(m[3]))] = list(csv.DictReader(f, delimiter="\t"))
    return bouts


def main(folders):
    for folder in folders:
        bouts = load(folder)
        print(f"\n## {folder}（{len(bouts)} 試合）\n")
        table, snaps, ratios = defaultdict(lambda: [0, 0, 0]), [], defaultdict(list)
        for (pair, seed), rows in sorted(bouts.items()):
            broke = [r for r in rows if r["snapped"] == "1"]
            for key in ((pair, "使った種" if seed < 100 else "使っていない種"), ("計", "使った種" if seed < 100 else "使っていない種")):
                t = table[key]
                t[0] += 1
                t[1] += len(broke)
                t[2] += bool(broke)
            snaps += [(pair, seed, r) for r in broke]
            for r in rows:
                ratios[r["kind"], r["region"]].append(float(r["ratio"]))
        print("| 組 | 種 | 試合 | 折れた回数 | 1 試合あたり | 折れた試合 |\n|---|---|---:|---:|---:|---:|")
        for (pair, group), (n, k, b) in sorted(table.items(), key=lambda x: (x[0][0] == "計", x[0])):
            print(f"| {pair} | {group} | {n} | {k} | {k / n:.2f} | {b} |")
        print("\n折れた所: " + ("、".join(f"{k} {w} {n}" for (k, w), n in Counter((r["kind"], r["region"]) for _, _, r in snaps).most_common()) or "なし"))
        print("\n| 組 | 種 | 時刻 | 持ち手・武器 | 所 | 断面 x [m] | 打点 x [m] | 平たい面の割合 | 接触 [N] | 梁 [N] | 限界比 | 断面の残り | 落ちた側 [kg] |\n|---|---:|---:|---|---|---:|---:|---:|---:|---:|---:|---:|---:|")
        for pair, seed, r in snaps:
            print(f"| {pair} | {seed} | {r['time']} | {r['holder']} {r['kind']} | {r['region']} | {r['section_x']} | {r['point_x']} | {r['flatwise']} | {r['contact_n']} | {r['beam_n']} | {r['ratio']} | {r['cells_left']} | {r['piece_kg']} |")
        print("\n曲げた打撃（比 0.1 以上）の限界比: 武器・いちばん厳しい所ごと\n\n| 武器 | 所 | 件 | 中央値 | p95 | 最大 | 0.5 以上 |\n|---|---|---:|---:|---:|---:|---:|")
        for (kind, region), v in sorted(ratios.items()):
            v.sort()
            print(f"| {kind} | {region} | {len(v)} | {st.median(v):.2f} | {v[int(0.95 * (len(v) - 1))]:.2f} | {v[-1]:.2f} | {sum(x >= 0.5 for x in v)} |")


main(sys.argv[1:] or sys.exit(__doc__))
