"""意識の内訳の時系列（video --vitals x.csv）を 1 枚の絵にする: 意識が何で落ち、立ち直りの線へ戻るのに何が足りないか。

    py -3 tools/consciousplot.py media_tmp/x.csv [out.png] [--corner blue|red|both] [--from 0] [--to 150]

意識 = clamp(脳の組織 × 脳の酸素の働き − 脳しんとう)（Fighter.Consciousness）。段は 4 つ:
  1. 意識の式: 意識・脳しんとうが抜けたら届く上限（組織 × 酸素の働き）・脳しんとう。背景の色は今の足かせ
     （橙 = 脳しんとう: 待てば抜ける、青 = 酸素: 脳へ届く酸素が足りない、灰 = 脳の組織が削れた: 戻らない）。
  2. 待てば戻るか: 脳しんとうが抜けて立ち直りの線へ届くまでの秒。酸素か組織が足かせなら「待っても戻らない」。
  3. 酸素の鎖: 脳へ届く酸素と、蓄えを減らさないのに要る量（上なら緑 = 蓄えが増える、下なら赤 = 減る）、0 から立ち直りの線まで戻すのに要る量（点線）、
     それを決める圧・首の通り・血の酸素・残りの血、脳の酸素の蓄え。
  4. 死までの残り: 脳の酸素の借り（300 s で死ぬ）と心臓の酸素の蓄え（0 で心停止）。
"""
import argparse
import csv
import math
from collections import defaultdict

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

plt.rcParams["font.family"] = ["Yu Gothic", "Meiryo", "MS Gothic", "sans-serif"]

LIMITER_COLORS = {"concussion": "#fdd0a2", "oxygen": "#c6dbef", "tissue": "#d9d9d9"}
LIMITER_NAMES = {"concussion": "足かせ: 脳しんとう（待てば抜ける）", "oxygen": "足かせ: 脳へ届く酸素", "tissue": "足かせ: 脳の組織（戻らない）"}
DEBT_LIMIT = 300.0  # FighterTuning.BrainDebtSeconds
WAIT_CAP = 90.0


def num(v):
    return math.inf if v == "inf" else float(v)


def spans(ts, keys):
    """同じ値が続く区間 [(start, end, key)]。"""
    out = []
    start = 0
    for i in range(1, len(ts) + 1):
        if i == len(ts) or keys[i] != keys[start]:
            out.append((ts[start], ts[i - 1], keys[start]))
            start = i
    return out


def draw(axes, rows, title):
    t = [r["t"] for r in rows]
    a1, a2, a3, a4 = axes
    a1.set_title(title, loc="left", fontsize=12)

    # 背景: 足かせ・死・倒れている間。
    for ax in axes:
        for s, e, key in spans(t, [r["limiter"] if not r["dead"] else "dead" for r in rows]):
            if key == "dead":
                ax.axvspan(s, e, color="#404040", alpha=0.35, lw=0)
            elif key in LIMITER_COLORS:
                ax.axvspan(s, e, color=LIMITER_COLORS[key], alpha=0.7, lw=0)
    for s, e, key in spans(t, [r["state"] for r in rows]):
        if key != "Standing":
            a1.axvspan(s, e, ymin=0.96, ymax=1.0, color="#6a51a3", lw=0)
            a1.text(s, 1.93, key, fontsize=7, color="#6a51a3", va="top")

    # 1. 意識の式
    a1.plot(t, [r["consciousness"] for r in rows], color="black", lw=2.2, label="意識")
    a1.plot(t, [r["clear"] for r in rows], color="#2171b5", lw=1.4, ls="--", label="上限 = 脳の組織 × 酸素の働き（脳しんとうが抜けたら）")
    a1.plot(t, [r["brain_tissue"] for r in rows], color="#737373", lw=1, label="脳の組織")
    a1.plot(t, [min(r["concussion"], 1.95) for r in rows], color="#e6550d", lw=1.6, label="脳しんとう（引かれる量。2 で切る）")
    a1.axhline(rows[0]["recover_line"], color="#31a354", lw=1, ls=":")
    a1.text(t[0], rows[0]["recover_line"] + 0.03, "立ち直れる線", color="#31a354", fontsize=8)
    a1.set_ylim(0, 2.0)
    a1.set_ylabel("意識の式")
    handles, labels = a1.get_legend_handles_labels()
    for key, name in LIMITER_NAMES.items():
        handles.append(plt.Rectangle((0, 0), 1, 1, color=LIMITER_COLORS[key]))
        labels.append(name)
    a1.legend(handles, labels, fontsize=7, loc="upper right", ncol=2)

    # 2. 待てば戻るか
    wait = [r["wait_s"] for r in rows]
    a2.plot(t, [min(w, WAIT_CAP) for w in wait], color="#e6550d", lw=1.6)
    a2.fill_between(t, 0, WAIT_CAP, where=[math.isinf(w) for w in wait], color="#3182bd", alpha=0.25, lw=0, step="mid")
    a2.text(t[0], WAIT_CAP * 0.9, "青い帯 = 待っても戻らない（酸素か脳の組織が足かせ）", fontsize=8, color="#08519c", va="top")
    a2.set_ylim(0, WAIT_CAP)
    a2.set_ylabel("立ち直りの線まで\n待つ秒")

    # 3. 酸素の鎖
    supply = [r["brain_supply"] for r in rows]
    needed = [r["supply_needed"] for r in rows]
    a3.fill_between(t, supply, needed, where=[s >= n for s, n in zip(supply, needed)], color="#74c476", alpha=0.5, lw=0, step="mid", label="蓄えが増える")
    a3.fill_between(t, supply, needed, where=[s < n for s, n in zip(supply, needed)], color="#fb6a4a", alpha=0.5, lw=0, step="mid", label="蓄えが減る")
    a3.plot(t, supply, color="#08519c", lw=1.8, label="脳へ届く酸素")
    a3.plot(t, needed, color="#08519c", lw=0.8, ls="--", label="減らさないのに要る量")
    a3.axhline(rows[0]["supply_to_wake"], color="#31a354", lw=1.2, ls=":")
    a3.text(t[-1], rows[0]["supply_to_wake"] + 0.02, "0 から立ち直りの線まで戻すのに要る届く量", color="#31a354", fontsize=8, ha="right")
    a3.plot(t, [r["brain_oxygen"] for r in rows], color="#6a51a3", lw=1.4, label="脳の酸素の蓄え")
    a3.plot(t, [r["pressure"] for r in rows], color="#cb181d", lw=1, label="動脈の圧")
    a3.plot(t, [1 - r["blood_loss"] for r in rows], color="#a50f15", lw=1, ls="-.", label="残りの血")
    a3.plot(t, [r["neck_patency"] for r in rows], color="#fd8d3c", lw=1, ls=":", label="首の通り")
    a3.plot(t, [r["blood_oxygen"] for r in rows], color="#41ab5d", lw=1, ls=":", label="血の酸素（スタミナ）")
    a3.set_ylim(0, 1.25)
    a3.set_ylabel("酸素の鎖")
    a3.legend(fontsize=7, loc="lower left", ncol=3)

    # 4. 死までの残り
    a4.plot(t, [r["brain_debt"] / DEBT_LIMIT for r in rows], color="#252525", lw=1.6, label="脳の酸素の借り ÷ 300 s（1 で死ぬ）")
    a4.plot(t, [r["heart_oxygen"] for r in rows], color="#cb181d", lw=1.2, label="心臓の酸素の蓄え（0 で心停止）")
    a4.set_ylim(0, 1.05)
    a4.set_ylabel("死までの残り")
    a4.set_xlabel("試合の秒（動画の HUD と同じ）")
    a4.legend(fontsize=7, loc="upper left")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("csv")
    ap.add_argument("out", nargs="?")
    ap.add_argument("--corner", default="blue", choices=["blue", "red", "both"])
    ap.add_argument("--from", dest="t0", type=float, default=0.0)
    ap.add_argument("--to", dest="t1", type=float, default=math.inf)
    a = ap.parse_args()
    by = defaultdict(list)
    with open(a.csv, encoding="utf-8-sig") as f:
        raw = f.readlines()
    header = next((ln.strip("# \n") for ln in raw if ln.startswith("#")), "")
    lines = [ln for ln in raw if not ln.startswith("#")]
    for r in csv.DictReader(lines):
        t = float(r["t"])
        if t < a.t0 or t > a.t1:
            continue
        row = {k: (num(v) if k not in ("corner", "name", "state", "limiter") else v) for k, v in r.items()}
        row["dead"] = r["dead"] == "1"
        by[r["corner"]].append(row)
    corners = ["red", "blue"] if a.corner == "both" else [a.corner]
    fig, axes = plt.subplots(4, len(corners), figsize=(13 * len(corners), 12), sharex=True, squeeze=False,
                             gridspec_kw={"height_ratios": [3, 1.2, 3, 1.2]})
    for i, corner in enumerate(corners):
        if not by[corner]:
            raise SystemExit(f"{a.csv}: {corner} の行がありません")
        draw(axes[:, i], by[corner], f"{corner}（{header}）")
    fig.tight_layout()
    out = a.out or a.csv.rsplit(".", 1)[0] + f".{a.corner}.png"
    fig.savefig(out, dpi=90)
    print(out)


if __name__ == "__main__":
    main()
