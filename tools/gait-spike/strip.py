#!/usr/bin/env python3
"""gait-spike の記録（JSON）を、横から（Z-Y）と前から（X-Y）の連続した絵にする。

使い方: py -3 tools/gait-spike/strip.py in.json out.png [--count 10] [--from 0] [--to 99] [--top]
横の絵は前へ進むほど右へ。箱を面へ射影して凸包を塗る。
"""
import json
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
from matplotlib.patches import Polygon

COLORS = {"l": "#d9534f", "r": "#337ab7"}


def quat_to_mat(q):
    x, y, z, w = q
    return np.array([
        [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
        [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
        [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)],
    ])


def hull(points):
    pts = sorted(set(map(tuple, points)))
    if len(pts) <= 2:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower = []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    upper = []
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


def draw(ax, doc, frame, axes, shift, alpha=1.0):
    data = frame[1:]
    for i, body in enumerate(doc["bodies"]):
        o = i * 7
        pos = np.array(data[o:o + 3])
        rot = quat_to_mat(data[o + 3:o + 7])
        half = np.array(body["half"])
        corners = []
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    c = pos + rot @ (np.array([sx, sy, sz]) * half)
                    corners.append((c[axes[0]] + shift, c[axes[1]]))
        poly = hull(corners)
        side = body["name"][0] if body["name"][1] == "_" else "m"
        color = COLORS.get(side, "#555555")
        ax.add_patch(Polygon(poly, closed=True, facecolor=color, edgecolor="black", linewidth=0.5, alpha=alpha))


def main():
    args = sys.argv[1:]
    src, dst = args[0], args[1]
    count = int(args[args.index("--count") + 1]) if "--count" in args else 10
    t0 = float(args[args.index("--from") + 1]) if "--from" in args else 0.0
    t1 = float(args[args.index("--to") + 1]) if "--to" in args else 1e9
    top = "--top" in args
    doc = json.load(open(src))
    frames = [f for f in doc["frames"] if t0 <= f[0] <= t1]
    if not frames:
        print("no frames")
        return
    pick = np.linspace(0, len(frames) - 1, count).astype(int)
    rows = 2 if not top else 3
    fig, axs = plt.subplots(rows, count, figsize=(1.6 * count, 2.6 * rows), squeeze=False)
    for k, idx in enumerate(pick):
        f = frames[idx]
        # 骨盤（最初の箱）の位置を中心に。
        pelvis = f[1:4]
        for row, (axes, label) in enumerate([((2, 1), "side (Z→)"), ((0, 1), "front (X→)")] + ([((0, 2), "top (X→,Z↑)")] if top else [])):
            ax = axs[row][k]
            cx = pelvis[axes[0]]
            draw(ax, doc, f, axes, -cx)
            ax.axhline(0, color="#2a6", linewidth=1)
            if axes == (0, 2):
                ax.set_xlim(-1.0, 1.0)
                ax.set_ylim(pelvis[2] - 1.0, pelvis[2] + 1.0)
            else:
                ax.set_xlim(-1.0, 1.0)
                ax.set_ylim(-0.1, 1.9)
            ax.set_aspect("equal")
            ax.set_xticks([])
            ax.set_yticks([])
            if row == 0:
                ax.set_title(f"t={f[0]:.2f}s z={pelvis[2]:.2f}", fontsize=7)
            if k == 0:
                ax.set_ylabel(label, fontsize=7)
    fig.suptitle(doc.get("title", ""), fontsize=9)
    fig.tight_layout()
    fig.savefig(dst, dpi=110)
    print("saved", dst)


main()
