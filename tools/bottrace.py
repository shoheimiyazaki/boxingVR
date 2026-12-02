#!/usr/bin/env python3
"""ボットの判断の記録（miniring-arena bottrace の .bottrace.jsonl）を 1 枚の絵にする（docs/BOT_TRACE.md）。

上から: 間合い（実際の距離と目指した距離、腕の長さ倍。守り・攻めの区間を薄く塗る）・危険度/開き/休む度合い/スタミナ・
        選択の帯（種類ごとに色、結果の文字つき。重みつきの選択は ○、確率の関門は △）・相手の読み（次の拳の確からしさ）。

使い方: py -3 tools/bottrace.py media_tmp/bottrace/demo.bottrace.jsonl [out.png] [--from 3 --to 6]
"""

import json
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402

plt.rcParams["font.family"] = ["Yu Gothic", "Meiryo", "MS Gothic", "sans-serif"]
plt.rcParams["axes.unicode_minus"] = False

KIND_COLORS = {
    "defense": "tab:blue",
    "combo": "tab:red",
    "kick": "tab:orange",
    "elbow": "tab:purple",
}
GATE_COLOR = "tab:gray"


def load(path):
    steps, choices = [], []
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            row = json.loads(line)
            (steps if row["type"] == "step" else choices).append(row)
    return steps, choices


def runs(steps, key):
    """key が真の連続区間 [(t0, t1)]。"""
    out, start = [], None
    for s in steps:
        if s[key] and start is None:
            start = s["t"]
        elif not s[key] and start is not None:
            out.append((start, s["t"]))
            start = None
    if start is not None:
        out.append((start, steps[-1]["t"]))
    return out


def arg(name, default=None):
    if name in sys.argv:
        return float(sys.argv[sys.argv.index(name) + 1])
    return default


def main():
    positional = [a for i, a in enumerate(sys.argv[1:], 1) if not a.startswith("--") and not sys.argv[i - 1].startswith("--")]
    if not positional:
        print(__doc__)
        return 1
    path = positional[0]
    out = positional[1] if len(positional) > 1 else path.replace(".jsonl", "") + ".png"
    steps, choices = load(path)
    lo, hi = arg("--from"), arg("--to")
    if lo is not None:
        steps = [s for s in steps if s["t"] >= lo]
        choices = [c for c in choices if c["t"] >= lo]
    if hi is not None:
        steps = [s for s in steps if s["t"] <= hi]
        choices = [c for c in choices if c["t"] <= hi]
    if not steps:
        print("歩がありません")
        return 1

    t = [s["t"] for s in steps]
    fig, axes = plt.subplots(4, 1, figsize=(14, 10), sharex=True, gridspec_kw={"height_ratios": [3, 2, 2.4, 1.6]})
    ax = axes[0]
    ax.plot(t, [s["distR"] for s in steps], color="black", lw=1.2, label="実際の距離")
    ax.plot(t, [s["desired"] for s in steps], color="tab:green", lw=1.2, label="目指した距離")
    for a, b in runs(steps, "defending"):
        ax.axvspan(a, b, color="tab:blue", alpha=0.15, lw=0)
    for a, b in runs(steps, "attacking"):
        ax.axvspan(a, b, ymin=0, ymax=0.06, color="tab:red", alpha=0.5, lw=0)
    ax.set_ylabel("間合い（腕の長さ倍）")
    ax.set_title(path.split("/")[-1] + "  青の塗り = 守り、下の赤 = 攻め")
    ax.legend(loc="upper right", ncol=2)
    ax.grid(alpha=0.3)

    ax = axes[1]
    ax.plot(t, [s["danger"] for s in steps], label="危険度", color="tab:red")
    ax.plot(t, [s["opening"] for s in steps], label="開き", color="tab:purple")
    ax.plot(t, [s["rest"] for s in steps], label="休む度合い", color="tab:gray")
    ax.plot(t, [s["stamina"] for s in steps], label="スタミナ", color="tab:olive", ls="--")
    if any(s["plan"] for s in steps):
        ax.plot(t, [s["plan"]["urgency"] if s["plan"] else float("nan") for s in steps], label="戦略の急ぎ", color="tab:cyan")
    ax.set_ylabel("0..1")
    ax.legend(loc="upper right", ncol=5)
    ax.grid(alpha=0.3)

    ax = axes[2]
    ax.set_ylim(-0.5, 4.5)
    rows = {"defense": 4, "combo": 3, "kick": 2, "elbow": 1}
    ax.set_yticks([0, 1, 2, 3, 4])
    ax.set_yticklabels(["関門", "elbow", "kick", "combo", "defense"])
    for k, c in enumerate(choices):
        kind = c["kind"]
        if kind.startswith("gate:"):
            y, color, marker = 0, GATE_COLOR, "^"
            label = f'{kind[5:]} {c["chosen"]}'
        else:
            y, color, marker = rows.get(kind, 0), KIND_COLORS.get(kind, "black"), "o"
            label = f'{c["chosen"]}' + (f' [{c["context"]}]' if c["context"] else "")
        ax.scatter([c["t"]], [y], color=color, marker=marker, s=40, zorder=3)
        if len(choices) <= 60 or not kind.startswith("gate:"):
            ax.annotate(label, (c["t"], y), xytext=(2, 6 + 7 * (k % 2)), textcoords="offset points", fontsize=7, rotation=20)
    ax.set_ylabel("選択")
    ax.grid(alpha=0.3)

    ax = axes[3]
    ax.plot(t, [s["forecast"]["likelihood"] for s in steps], color="tab:brown")
    ax.set_ylabel("相手の読み")
    ax.set_xlabel("時間 [s]")
    ax.set_ylim(0, 1)
    ax.grid(alpha=0.3)

    fig.tight_layout()
    fig.savefig(out, dpi=110)
    print("書いた:", out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
