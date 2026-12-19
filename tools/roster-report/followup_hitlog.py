"""名簿レポートの続き（docs/arena/roster_followup_2026-12-19.md）の集計。tvscout --hitlog の *.hits.csv を読むだけ。

  py -3 tools/roster-report/followup_hitlog.py victim <glob>   # 赤が受けた打撃: 数 / 頭 / ダメージ / 脳しんとう（1 試合あたり）
  py -3 tools/roster-report/followup_hitlog.py self <glob>     # 赤の握った武器が赤の体に触れた接触: 遅い（<5 m/s）と速い（>=5 m/s）、速い方のエピソード
"""
import csv, glob, re, sys, collections

HEAD = ("Head", "Chin", "Temple", "Jaw", "Face")


def rows(path):
    with open(path, encoding="utf-8-sig") as f:
        yield from csv.DictReader(f)


def removed_cells(text):
    return sum(int(x) for x in re.findall(r":(\d+)", text or ""))


def victim(files):
    n = len(files)
    hits = head = 0
    dmg = conc = head_conc = 0.0
    for path in files:
        for r in rows(path):
            if r["kind"] == "Hit" and r["victim"] == "red":
                hits += 1
                dmg += float(r["d_damage"] or 0)
                conc += float(r["d_concussion"] or 0)
                if r["zone"] in HEAD:
                    head += 1
                    head_conc += float(r["d_concussion"] or 0)
    print(f"bouts {n}  hits/bout {hits/n:.1f}  head/bout {head/n:.1f}  dmg/bout {dmg/n:.1f}  conc/bout {conc/n:.2f}  conc/head-hit {head_conc/max(head,1):.3f}")


def self_cuts(files):
    slow = fast_rows = 0
    cells_all = cells_fast = 0
    episodes = []
    for path in files:
        fast = []
        for r in rows(path):
            if r["attacker"] == "red" and r["victim"] == "red" and r["kind"] == "Cut":
                cells = removed_cells(r["removed_victim"])
                cells_all += cells
                if float(r["speed"] or 0) >= 5:
                    fast.append((float(r["time"]), cells, r["part"]))
                else:
                    slow += 1
        fast.sort()
        cur = None
        for t, cells, part in fast:
            if cur and t - cur["t1"] < 0.5:
                cur["t1"] = t; cur["cells"] += cells; cur["parts"][part] += 1
            else:
                if cur:
                    episodes.append(cur)
                cur = {"file": path, "t0": t, "t1": t, "cells": cells, "parts": collections.Counter([part])}
        if cur:
            episodes.append(cur)
        fast_rows += len(fast)
        cells_fast += sum(c for _, c, _ in fast)
    print(f"bouts {len(files)}  rows slow(<5m/s) {slow}  fast(>=5m/s) {fast_rows}  cells removed all {cells_all} fast {cells_fast}  fast episodes {len(episodes)}")
    for e in sorted(episodes, key=lambda e: -e["cells"])[:8]:
        print(f"  {e['file']}  {e['t0']:.2f}-{e['t1']:.2f}s  cells {e['cells']}  {dict(e['parts'])}")


if __name__ == "__main__":
    mode, pattern = sys.argv[1], sys.argv[2]
    files = sorted(glob.glob(pattern))
    {"victim": victim, "self": self_cuts}[mode](files)
