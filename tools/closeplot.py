"""closelab の時系列（--series x.tsv）を 1 枚の絵にする: 試合ごとに、胸と胸の距離・剣先が触れる距離・両方の近づく速さと、ボットの状態の帯。

    py -3 tools/closeplot.py media_tmp/close/jk.tsv [out.png] [--bouts 4]
"""
import argparse
import csv
from collections import defaultdict

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

plt.rcParams["font.family"] = ["Yu Gothic", "Meiryo", "MS Gothic", "sans-serif"]

STATES = ["待つ", "詰める", "打つ", "踏み込んで打つ", "守る", "下がる", "間合いを保つ", "武器なし"]
COLORS = ["#d9d9d9", "#9ecae1", "#fdae6b", "#e6550d", "#74c476", "#9e9ac8", "#c51b8a", "#636363"]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("tsv")
    ap.add_argument("out", nargs="?")
    ap.add_argument("--bouts", type=int, default=4)
    a = ap.parse_args()
    rows = defaultdict(list)
    with open(a.tsv, encoding="utf-8-sig") as f:
        for r in csv.DictReader(f, delimiter="\t"):
            rows[r["bout"]].append(r)
    bouts = list(rows)[: a.bouts]
    fig, axes = plt.subplots(len(bouts), 1, figsize=(16, 3.2 * len(bouts)), squeeze=False)
    for ax, bout in zip(axes[:, 0], bouts):
        rs = rows[bout]
        t = [float(r["t"]) for r in rs]
        red, blue = bout.split("-")[0], bout.split("-")[1]
        ax.plot(t, [float(r["d"]) for r in rs], color="k", lw=1.2, label="胸と胸の距離 [m]")
        ax.plot(t, [float(r["touch"]) if r["touch"] not in ("NaN", "") else float("nan") for r in rs], color="#3182bd", lw=0.8, ls="--", label="剣先が触れる距離 [m]")
        ax.plot(t, [float(r["red_v"]) for r in rs], color="#de2d26", lw=0.6, alpha=0.7, label=f"{red} の近づく速さ [m/s]")
        ax.plot(t, [float(r["blue_v"]) for r in rs], color="#2c7fb8", lw=0.6, alpha=0.7, label=f"{blue} の近づく速さ [m/s]")
        for row_y, key in ((-1.4, "red_state"), (-1.8, "blue_state")):
            for i in range(1, len(rs)):
                s = rs[i][key]
                ax.plot([t[i - 1], t[i]], [row_y, row_y], color=COLORS[STATES.index(s)] if s in STATES else "#000", lw=6, solid_capstyle="butt")
        ax.text(t[0], -1.25, f"{red} の状態", fontsize=7)
        ax.text(t[0], -1.65, f"{blue} の状態", fontsize=7)
        ax.axhline(0, color="#999", lw=0.5)
        ax.set_ylim(-2.1, 3.5)
        ax.set_title(bout)
        ax.legend(loc="upper right", fontsize=7, ncol=4)
    handles = [plt.Line2D([0], [0], color=c, lw=6) for c in COLORS]
    fig.legend(handles, STATES, loc="lower center", ncol=len(STATES), fontsize=8)
    fig.tight_layout(rect=(0, 0.03, 1, 1))
    out = a.out or a.tsv.rsplit(".", 1)[0] + ".png"
    fig.savefig(out, dpi=90)
    print(out)


if __name__ == "__main__":
    main()
