#!/usr/bin/env python3
"""釣り合いの帳簿（miniring-arena balance の .balance.json）を 1 枚の絵にする（docs/BALANCE_LEDGER.md）。

上: 時系列（誰が体重を支えたか・床だけで動きを出せるか・外から足す力の出どころ・脚の関節のモーメント）。
下: 目立つ瞬間の力の図（横から = 前後、後ろから = 左右）。体の棒・重心（黒丸）・圧力中心（▲）・要る作用点（×）・CMP（◆）・
    捕捉点（緑の○）・床の力の矢印（圧力中心から）・外から足す力の矢印（重心から、紫）・重心から (g − a) の向きの線（灰の破線: 動きと重力を合わせた
    向き。床と交わる点が、回りを考えないときに作用点が要る所）・支えの幅（床の太い灰）。

使い方: py -3 tools/balancecard.py media_tmp/balance/stand.balance.json [out.png] [--times 1.2,2.0]
前後の比べ: py -3 tools/balancecard.py --compare 前.balance.json,後.balance.json [--labels 前,後] [--from 0.5] [--out x.compare.png]
    主な数（平均と大きさの p95）の表を標準出力に、時系列の重ね描きを png に。体の力学を変える作業の報告に貼る。
"""

import json
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402

plt.rcParams["font.family"] = ["Yu Gothic", "Meiryo", "MS Gothic", "sans-serif"]
plt.rcParams["axes.unicode_minus"] = False

ARROW_PER_WEIGHT = 0.6  # 体重 1 つ分の力を 0.6 m の矢印で描く
PENETRATION_WARN_MM = 20  # これ以上の沈み込みは赤で出す。立った体でも接触のばねで足が沈む（両足で約 8 mm、片足 100% で約 13 mm。LOWER_BODY_COMPONENTS_PLAN の F0 の合格線は 15 mm 以下）。それを超える 2 cm からを、床と壁が相殺する歪みの疑いとして出す
GRAVITY = 9.81  # JSON の "gravity" で上書きする


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def series(data, name):
    i = data["columns"].index(name)
    return np.array([np.nan if fr["values"][i] is None else fr["values"][i] for fr in data["frames"]], dtype=float)


def v3(a):
    return np.array(a, dtype=float)


def project(frame, p, view):
    """床の上の重心の真下を原点に、横（前・上）か後ろ（右・上）の 2 次元へ。"""
    com = v3(frame["com"])
    origin = np.array([com[0], frame["floor"], com[2]])
    d = v3(p) - origin
    axis = v3(frame["forward"]) if view == "side" else -v3(frame["left"])
    return np.array([float(np.dot(d, axis)), float(d[1])])


def direction(frame, v, view):
    axis = v3(frame["forward"]) if view == "side" else -v3(frame["left"])
    return np.array([float(np.dot(v3(v), axis)), float(v3(v)[1])])


def draw_body(ax, frame, view):
    pts = frame["points"]

    def line(names, color, lw=2.0):
        xy = [project(frame, pts[n], view) for n in names if n in pts]
        if len(xy) >= 2:
            xy = np.array(xy)
            ax.plot(xy[:, 0], xy[:, 1], color=color, lw=lw, solid_capstyle="round")

    line(["head", "chest", "pelvis"], "#444444", 3.0)
    line(["shoulderL", "handL"], "#7aa6d8", 1.5)
    line(["shoulderR", "handR"], "#d88a7a", 1.5)
    line(["pelvis", "hipL", "kneeL", "ankleL", "heelL", "toeL", "ankleL"], "#2f6fb5")
    line(["pelvis", "hipR", "kneeR", "ankleR", "heelR", "toeR", "ankleR"], "#b5452f")


def draw_forces(ax, frame, view):
    w = frame["weight"]
    com = project(frame, frame["com"], view)
    # 支えの幅（凸包を軸へ写した範囲）
    hull = frame["hull"]
    if hull:
        xs = [project(frame, [h[0], frame["floor"], h[1]], view)[0] for h in hull]
        ax.plot([min(xs), max(xs)], [0, 0], color="#999999", lw=7, alpha=0.6, solid_capstyle="butt")
    ax.axhline(0, color="#cccccc", lw=0.8)
    # 重力と動きを合わせた向き g − a の線（重心から床まで）
    g = np.array([0.0, -GRAVITY, 0.0])
    ga = g - v3(frame["accel"])
    d = direction(frame, ga, view)
    if d[1] < -1e-3:
        s = -com[1] / d[1]
        hit = com + d * s
        ax.plot([com[0], hit[0]], [com[1], hit[1]], ls="--", color="#888888", lw=1)
    # 床の力（足ごと、圧力中心から）
    for key, cop_key, color in (("footL", "copL", "#2f6fb5"), ("footR", "copR", "#b5452f")):
        if frame.get(cop_key):
            c = project(frame, frame[cop_key], view)
            f = direction(frame, frame[key], view) / w * ARROW_PER_WEIGHT
            if np.hypot(*f) > 0.01:
                ax.annotate("", xy=c + f, xytext=c, arrowprops=dict(arrowstyle="->", color=color, lw=1.5))
    if frame.get("cop"):
        c = project(frame, frame["cop"], view)
        f = direction(frame, frame["ground"], view) / w * ARROW_PER_WEIGHT
        ax.annotate("", xy=c + f, xytext=c, arrowprops=dict(arrowstyle="-|>", color="black", lw=2))
        ax.plot(*c, marker="^", color="black", ms=8)
    if frame.get("cmp"):
        ax.plot(*project(frame, frame["cmp"], view), marker="D", color="#e0a000", ms=6)
    if frame.get("neededPoint"):
        ax.plot(*project(frame, frame["neededPoint"], view), marker="x", color="#e05000", ms=10, mew=2.5)
    if frame.get("capture"):
        ax.plot(*project(frame, frame["capture"], view), marker="o", mfc="none", color="#1a9a3a", ms=9, mew=2)
    # 外から足す力（重心から）
    f = direction(frame, frame["ghost"], view) / w * ARROW_PER_WEIGHT
    if np.hypot(*f) > 0.01:
        ax.annotate("", xy=com + f, xytext=com, arrowprops=dict(arrowstyle="-|>", color="#8a2be2", lw=2.5))
    ax.plot(*com, marker="o", color="black", ms=7)


def pick_times(data, extra):
    frames = data["frames"]
    t = np.array([fr["t"] for fr in frames])
    chosen = list(extra)
    start = t[0] + min(0.5, 0.25 * (t[-1] - t[0]))
    mask = t >= start
    if not mask.any():
        mask = np.ones_like(t, dtype=bool)
    for name in ("neededOutsideCm", "ghostTipCm", "captureOutsideCm"):
        s = series(data, name)
        s = np.where(mask, s, np.nan)
        if np.isfinite(s).any():
            chosen.append(float(t[int(np.nanargmax(s))]))
    if "pushAt" in data:
        chosen += [data["pushAt"] + 0.05, data["pushAt"] + 0.3]
    while len(chosen) < 4 and len(t[mask]) > 0:
        chosen.append(float(t[mask][len(t[mask]) * len(chosen) // 4]))
    unique = []
    for c in chosen:
        if all(abs(c - u) > 0.02 for u in unique):
            unique.append(c)
    return sorted(unique[:5])


COMPARE_ROWS = [
    # (列, 表の名前, 掛ける数, 単位)
    ("ground", "床の上向き", 100, "% W"),
    ("ghostLift", "外から足す上向き", 100, "% W"),
    ("ghostPush", "外から足す水平", 100, "% W"),
    ("ghostTipCm", "外から足す倒す回り", 1, "cm"),
    ("legsCarry", "脚が上体を支えた分", 100, "% 上体"),
    ("neededOutsideCm", "要る作用点のはみ出し", 1, "cm"),
    ("captureOutsideCm", "捕捉点のはみ出し", 1, "cm"),
    ("neededFriction", "要る摩擦係数", 1, ""),
    ("copCmpCm", "圧力中心と CMP のずれ", 1, "cm"),
    ("kneeLPitchCm", "左膝のモーメント（前）", 1, "cm"),
    ("kneeRPitchCm", "右膝のモーメント（前）", 1, "cm"),
    ("hipLPitchCm", "左股のモーメント（前）", 1, "cm"),
    ("hipRPitchCm", "右股のモーメント（前）", 1, "cm"),
    ("residual", "帳簿の残り", 100, "% W"),
]


def compare(paths, labels, start, out):
    datas = [load(p) for p in paths]
    stats = []
    for data in datas:
        t = np.array([fr["t"] for fr in data["frames"]])
        mask = t >= start
        row = {}
        for name, _, scale, _ in COMPARE_ROWS:
            if name not in data["columns"]:
                row[name] = (np.nan, np.nan)
                continue
            s = series(data, name)[mask] * scale
            s = s[np.isfinite(s)]
            row[name] = (float(np.mean(s)), float(np.percentile(np.abs(s), 95))) if len(s) else (np.nan, np.nan)
        stats.append(row)
    print(f"区間 {start:.2f} s から（平均 / 大きさの p95）")
    print(f"{'':24}" + "".join(f"{lab:>22}" for lab in labels))
    for name, title, _, unit in COMPARE_ROWS:
        cells = "".join(f"{s[name][0]:>11.1f} /{s[name][1]:>8.1f}  " for s in stats)
        print(f"{title + (' [' + unit + ']' if unit else ''):24}{cells}")
    fig, axes = plt.subplots(4, 1, figsize=(14, 12), sharex=True)
    panels = [("ghostLift", "外から足す上向き [% W]", 100), ("ground", "床の上向き [% W]", 100),
              ("neededOutsideCm", "要る作用点のはみ出し [cm]（+ = 足の外）", 1), ("legsCarry", "脚が上体を支えた分 [% 上体]", 100)]
    for ax, (name, title, scale) in zip(axes, panels):
        for data, lab in zip(datas, labels):
            t = np.array([fr["t"] for fr in data["frames"]])
            ax.plot(t, series(data, name) * scale, label=lab)
        ax.axhline(0, color="black", lw=0.8)
        ax.set_title(title)
        ax.grid(alpha=0.25)
        ax.legend(loc="upper right", fontsize=8)
    axes[2].set_ylim(-30, 60)
    axes[-1].set_xlabel("時刻 [s]")
    fig.suptitle(" ／ ".join(f"{lab}: {d['title'].splitlines()[0]}" for lab, d in zip(labels, datas)), fontsize=9)
    fig.tight_layout()
    fig.savefig(out, dpi=80)
    print(out)


def main():
    if "--compare" in sys.argv:
        usage = "使い方: py -3 tools/balancecard.py --compare 前.balance.json,後.balance.json [--labels 前,後] [--from 0.5] [--out x.png]"

        def opt(name, default):
            if name not in sys.argv:
                return default
            i = sys.argv.index(name) + 1
            if i >= len(sys.argv) or sys.argv[i].startswith("--"):
                sys.exit(f"{name} に値がありません。\n{usage}")
            return sys.argv[i]

        paths = [p for p in opt("--compare", "").split(",") if p]
        if len(paths) < 2:
            sys.exit(f"比べる .balance.json を 2 つ以上、コンマで区切って渡してください。\n{usage}")
        labels = opt("--labels", ",".join(f"#{i + 1}" for i in range(len(paths)))).split(",")
        if len(labels) != len(paths):
            sys.exit(f"--labels の数（{len(labels)}）と --compare の数（{len(paths)}）が違います。\n{usage}")
        out = opt("--out", paths[-1].replace(".balance.json", "") + ".compare.png")
        compare(paths, labels, float(opt("--from", "0.5")), out)
        return
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    extra = []
    if "--times" in sys.argv:
        extra = [float(x) for x in sys.argv[sys.argv.index("--times") + 1].split(",")]
        args = [a for a in args if a != sys.argv[sys.argv.index("--times") + 1]]
    path = args[0]
    out = args[1] if len(args) > 1 else path.replace(".balance.json", "") + ".balance.png"
    data = load(path)
    global GRAVITY
    GRAVITY = data.get("gravity", GRAVITY)
    # 床の無い歩（落ちている間）は力の図を描かない（時系列は描く）
    for fr in data["frames"]:
        if fr["floor"] is None:
            fr["floor"] = float("nan")
    frames = data["frames"]
    if not frames:
        sys.exit("歩がありません")
    t = np.array([fr["t"] for fr in frames])
    times = pick_times(data, extra)

    fig = plt.figure(figsize=(16, 15))
    grid = fig.add_gridspec(6, len(times), height_ratios=[1, 1, 1, 1, 1.6, 1.6], hspace=0.45, wspace=0.25)

    def mark(ax):
        for x in times:
            ax.axvline(x, color="#dddddd", lw=1, zorder=0)
        if "pushAt" in data:
            ax.axvline(data["pushAt"], color="#ff9999", lw=1.5, zorder=0)
        ax.grid(alpha=0.25)

    ax = fig.add_subplot(grid[0, :])
    ax.plot(t, series(data, "footL") * 100, label="左足", color="#2f6fb5")
    ax.plot(t, series(data, "footR") * 100, label="右足", color="#b5452f")
    ax.plot(t, series(data, "otherGround") * 100, label="足以外の床", color="#777777")
    ax.plot(t, series(data, "ghostLift") * 100, label="外から足す上向き", color="#8a2be2", lw=2)
    ax.plot(t, series(data, "legsCarry") * 100, label="脚が上体を支えた分（上体の重さに対して）", color="#1a9a3a", ls="--")
    if "wallsLift" in data["columns"]:
        ax.plot(t, series(data, "wallsLift") * 100, label="壁・物の上向き", color="#cc0000", ls="-.")
    ax.set_ylabel("体重に対する %")
    ax.set_title("誰が体重を支えたか")
    ax.legend(loc="upper right", fontsize=8, ncol=5)
    mark(ax)

    ax = fig.add_subplot(grid[1, :])
    ax.plot(t, series(data, "neededOutsideCm"), label="要る作用点のはみ出し（+ = 足の外）", color="#e05000", lw=2)
    ax.plot(t, series(data, "captureOutsideCm"), label="捕捉点のはみ出し", color="#1a9a3a")
    ax.plot(t, series(data, "copCmpCm"), label="圧力中心と CMP のずれ", color="#e0a000", alpha=0.7)
    ax.plot(t, series(data, "ghostTipCm"), label="外から足す倒す回り（W で割った長さ）", color="#8a2be2", alpha=0.8)
    ax.axhline(0, color="black", lw=0.8)
    ax.set_ylim(-30, 60)
    ax.set_ylabel("cm")
    ax.set_title("床だけで今の動きを出せるか")
    ax.legend(loc="upper right", fontsize=8, ncol=2)
    mark(ax)

    ax = fig.add_subplot(grid[2, :])
    totals = {}
    for fr in frames:
        for s in fr["sources"]:
            totals[s["name"]] = totals.get(s["name"], 0.0) + abs(s["force"][1]) / fr["weight"] + np.hypot(s["force"][0], s["force"][2]) / fr["weight"]
    top = [k for k, _ in sorted(totals.items(), key=lambda kv: -kv[1])[:6]]
    for name in top:
        up = []
        side = []
        for fr in frames:
            s = next((s for s in fr["sources"] if s["name"] == name), None)
            up.append(np.nan if s is None else s["force"][1] / fr["weight"] * 100)
            side.append(np.nan if s is None else np.dot(s["force"], fr["forward"]) / fr["weight"] * 100)
        line, = ax.plot(t, up, label=f"{name} 上")
        ax.plot(t, side, ls=":", color=line.get_color(), label=f"{name} 前")
    ax.set_ylabel("体重に対する %")
    ax.set_ylim(-60, 140)  # 当たりの瞬間は体重の数倍になるので切る（数は CSV と要約で読む）
    ax.set_title("外から足す力の出どころ（実線 = 上、点線 = 前。(Disturbance) は当たりの代わり）")
    ax.legend(loc="upper right", fontsize=7, ncol=3)
    mark(ax)

    ax = fig.add_subplot(grid[3, :])
    for joint, ls in (("ankle", ":"), ("knee", "-"), ("hip", "--")):
        for side, color in (("L", "#2f6fb5"), ("R", "#b5452f")):
            name = f"{joint}{side}PitchCm"
            if name in data["columns"]:
                ax.plot(t, series(data, name), ls=ls, color=color, label=f"{joint} {side}")
    ax.axhline(0, color="black", lw=0.8)
    ax.set_ylabel("cm（モーメント / W）")
    ax.set_title("脚の関節が足の側へ伝えた、前へ倒す向きのモーメント")
    ax.legend(loc="upper right", fontsize=8, ncol=6)
    ax.set_xlabel("時刻 [s]")
    mark(ax)

    for col, when in enumerate(times):
        drawable = [fr for fr in frames if np.isfinite(fr["floor"])] or frames
        frame = min(drawable, key=lambda fr: abs(fr["t"] - when))
        for row, view in ((4, "side"), (5, "front")):
            ax = fig.add_subplot(grid[row, col])
            draw_body(ax, frame, view)
            draw_forces(ax, frame, view)
            ax.set_aspect("equal")
            ax.set_xlim(-0.9, 0.9)
            ax.set_ylim(-0.1, 2.0)
            ax.tick_params(labelsize=7)
            if row == 4:
                ax.set_title(f"t = {frame['t']:.2f} s 横（右が前）", fontsize=9)
                vals = dict(zip(data["columns"], frame["values"]))

                def fmt(name, scale=1.0, unit=""):
                    v = vals.get(name)
                    return "—" if v is None else f"{v * scale:.0f}{unit}"

                ax.text(0.02, 0.98,
                        f"床 {fmt('ground', 100, '%')} 外 {fmt('ghostLift', 100, '%')}\n"
                        f"要る点 {fmt('neededOutsideCm', 1, 'cm')} 捕捉 {fmt('captureOutsideCm', 1, 'cm')}\n"
                        f"外の回り {fmt('ghostTipCm', 1, 'cm')}\n"
                        f"沈み {fmt('penetrationCm', 10, 'mm')} 壁・物 {fmt('wallsLift', 100, '%')}"
                        + ("\n!! 床と壁が相殺" if frame.get("cancel") else ""),
                        transform=ax.transAxes, fontsize=7, va="top", family=plt.rcParams["font.family"])
            else:
                ax.set_title("後ろから（右が右）", fontsize=9)

    fig.suptitle(data["title"].split("\n")[0] + "\n黒▲ 圧力中心と床の力 ／ × 要る作用点 ／ ◆ CMP ／ 緑○ 捕捉点 ／ 紫 外から足す力 ／ 破線 g−a ／ 灰の帯 支えの幅", fontsize=11)
    # 警告: 床と壁の打ち消し（合計が 1 W に見えても中身が歪む）と、足の箱の沈み込み
    flagged = [fr for fr in frames if fr.get("cancel")]
    if flagged:
        warn = f"!! 警告: 床と壁・物が打ち消し合った歩 {len(flagged)} / {len(frames)}（最初 {flagged[0]['t']:.2f} s）"
        print(warn)
        fig.text(0.5, 0.925, warn, ha="center", color="#cc0000", fontsize=11, family=plt.rcParams["font.family"])
    if "penetrationCm" in data["columns"]:
        pen = series(data, "penetrationCm")
        if np.isfinite(pen).any():
            k = int(np.nanargmax(pen))
            body = frames[k].get("penetrationBody") or "—"
            print(f"最深の沈み込み {pen[k] * 10:.1f} mm @ {frames[k]['t']:.2f} s ({body})")
            fig.text(0.5, 0.905, f"最深の沈み込み {pen[k] * 10:.1f} mm @ {frames[k]['t']:.2f} s（{body}）", ha="center", fontsize=9,
                     color="#cc0000" if pen[k] * 10 > PENETRATION_WARN_MM else "#444444", family=plt.rcParams["font.family"])
    fig.savefig(out, dpi=80)
    print(out)


if __name__ == "__main__":
    main()
