"""walkcard: 簡略の二足（Arena の walker が書く <名前>.walker.json）を、横・前・上の 3 面の動画にする。

使い方:
    py -3 tools/walkcard.py media_tmp/walker/walk.walker.json [--out walk.mp4] [--fps 30] [--slow 1]

絵の中身:
    箱 = 剛体の当たりの箱。左脚は青、右脚は赤。上半身の質点（walker.upper）は小さな箱と、腰の点（骨盤の箱の上の面の中心）から
    質点への線（茶）で描く（腰の戦略で上半身の重心が骨盤の外へ出るのが見える）。
    × = 接地アンカー、○ = 振り出しの着地点、▲ = 指令の圧力中心（体全体）、◆ = 捕捉点（DCM、上の図）、● = 重心。
    左上の文字 = 時刻・状態・前進の入力・着地の歩数・足ごとの荷重（体重の割合）。左下に撮ったコマンドを焼き込む。
動画ができたら `py -3 tools/sheet.py <動画> --count 12` で 1 枚にして読む。
"""

import argparse
import json
import math
import pathlib
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.animation import FFMpegWriter  # noqa: E402
from matplotlib.patches import Polygon  # noqa: E402

LEFT = "#3b6fd8"
RIGHT = "#d84b3b"
PELVIS = "#7a7a7a"


def rotate(q, v):
    x, y, z, w = q
    vx, vy, vz = v
    # v' = v + 2w (q × v) + 2 q × (q × v)
    cx = y * vz - z * vy
    cy = z * vx - x * vz
    cz = x * vy - y * vx
    ccx = y * cz - z * cy
    ccy = z * cx - x * cz
    ccz = x * cy - y * cx
    return (vx + 2 * (w * cx + ccx), vy + 2 * (w * cy + ccy), vz + 2 * (w * cz + ccz))


def corners(pose, center, half):
    pos = pose[:3]
    q = pose[3:]
    out = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                local = (center[0] + sx * half[0], center[1] + sy * half[1], center[2] + sz * half[2])
                r = rotate(q, local)
                out.append((pos[0] + r[0], pos[1] + r[1], pos[2] + r[2]))
    return out


def hull(points):
    pts = sorted(set(points))
    if len(pts) <= 2:
        return pts

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    lower, upper = [], []
    for p in pts:
        while len(lower) >= 2 and cross(lower[-2], lower[-1], p) <= 0:
            lower.pop()
        lower.append(p)
    for p in reversed(pts):
        while len(upper) >= 2 and cross(upper[-2], upper[-1], p) <= 0:
            upper.pop()
        upper.append(p)
    return lower[:-1] + upper[:-1]


def color_of(name):
    if "_" in name:
        side = name.split(".")[-1].split("_")[0]
        return LEFT if side == "l" else RIGHT
    return PELVIS


# 3 面: (題, 横軸の成分, 縦軸の成分, 横軸の名前, 縦軸の名前, 横軸を反転するか)
VIEWS = [
    ("横（右から、前 = +Z が右）", 2, 1, "Z [m]", "Y [m]", False),
    ("前（前から、左 = +X が右）", 0, 1, "X [m]", "Y [m]", False),
    ("上（前 = +Z が上）", 0, 2, "X [m]", "Z [m]", False),
]


def rotate(q, v):
    x, y, z, w = q
    tx, ty, tz = 2 * (y * v[2] - z * v[1]), 2 * (z * v[0] - x * v[2]), 2 * (x * v[1] - y * v[0])
    return (v[0] + w * tx + y * tz - z * ty, v[1] + w * ty + z * tx - x * tz, v[2] + w * tz + x * ty - y * tx)


def add(a, b):
    return (a[0] + b[0], a[1] + b[1], a[2] + b[2])


def draw(fig, axes, doc, frame, follow):
    bodies = doc["bodies"]
    upper = next((i for i, b in enumerate(bodies) if b["name"] == "walker.upper"), None)
    for ax, (title, h, v, hn, vn, _) in zip(axes, VIEWS):
        ax.clear()
        ax.set_title(title, fontsize=9)
        ax.set_aspect("equal")
        cx = frame["com"][h]
        cy = frame["com"][v] if v != 1 else 0.6
        span = 0.75
        ax.set_xlim(cx - span, cx + span)
        if v == 1:
            ax.set_ylim(-0.05, 1.45)
            ax.axhline(0.0, color="#444", lw=1)
        else:
            ax.set_ylim(frame["com"][v] - span, frame["com"][v] + span)
        ax.grid(True, lw=0.3, alpha=0.5)
        ax.tick_params(labelsize=7)
        # 奥から描く: 横の図（右 = −X から見る）は X の大きい（左脚）から、前の図（+Z から見る）は Z の小さい方から、上の図は Y の低い方から。
        depth_axis = 3 - h - v
        toward_viewer = -1.0 if depth_axis == 0 else 1.0
        order = sorted(range(len(bodies)), key=lambda i: toward_viewer * frame["poses"][i][depth_axis])
        for i in order:
            b = bodies[i]
            pts = [(c[h], c[v]) for c in corners(frame["poses"][i], b["center"], b["half"])]
            poly = Polygon(hull(pts), closed=True, facecolor=color_of(b["name"]), edgecolor="black", lw=0.6, alpha=0.55)
            ax.add_patch(poly)
        # 上半身の質点: 腰の点から質点への線
        if upper is not None:
            pelvis = frame["poses"][0]
            lumbar = add(pelvis[:3], rotate(pelvis[3:7], (0.0, bodies[0]["half"][1], 0.0)))
            mass = frame["poses"][upper][:3]
            ax.plot([lumbar[h], mass[h]], [lumbar[v], mass[v]], "-", color="#8b4513", lw=3)
            ax.plot(mass[h], mass[v], "o", color="#8b4513", ms=9)
        # 重心
        ax.plot(frame["com"][h], frame["com"][v], "o", color="black", ms=5)
        if v == 1:
            continue
        # 上の図: アンカー・着地点・圧力中心・捕捉点
        for leg, col in ((0, LEFT), (1, RIGHT)):
            a = frame["anchors"][leg]
            ax.plot(a[0], a[2], "x", color=col, ms=8, mew=2)
        if frame.get("landing"):
            ld = frame["landing"]
            ax.plot(ld[0], ld[2], "o", mfc="none", color="green", ms=10, mew=2)
        ax.plot(frame["cop"][0], frame["cop"][1], "^", color="#a020f0", ms=7)
        ax.plot(frame["dcm"][0], frame["dcm"][1], "D", color="#f08000", ms=6)
    loads = frame["loads"]
    text = (f"t={frame['t']:5.2f}s  {frame['state']:<13}  入力={'前進' if frame['forward'] else '停止'}  "
            f"着地 {frame['steps']} 歩  荷重 左 {loads[0]:.2f} / 右 {loads[1]:.2f}  傾き {math.degrees(frame['tilt']):4.1f}°")
    fig.suptitle(text, fontsize=10, x=0.01, ha="left")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("json")
    parser.add_argument("--out")
    parser.add_argument("--fps", type=float)
    parser.add_argument("--slow", type=float, default=1.0, help="遅くする倍率（2 なら半分の速さ）")
    args = parser.parse_args()
    path = pathlib.Path(args.json)
    doc = json.loads(path.read_text(encoding="utf-8"))
    out = pathlib.Path(args.out) if args.out else path.with_suffix("").with_suffix(".mp4")
    fps = args.fps or (1.0 / doc["dt"]) / args.slow
    plt.rcParams["font.family"] = ["Yu Gothic", "Meiryo", "MS Gothic", "sans-serif"]
    fig, axes = plt.subplots(1, 3, figsize=(15, 6), gridspec_kw={"width_ratios": [1, 1, 1]})
    fig.subplots_adjust(left=0.04, right=0.99, bottom=0.1, top=0.88, wspace=0.18)
    fig.text(0.01, 0.01, f"{doc.get('command', '')}  （{doc['scene']}、記録 {doc['dt'] * 1000:.1f} ms ごと）", fontsize=8, color="#555")
    writer = FFMpegWriter(fps=fps, codec="libx264", extra_args=["-pix_fmt", "yuv420p", "-crf", "23"])
    with writer.saving(fig, str(out), dpi=96):
        for frame in doc["frames"]:
            draw(fig, axes, doc, frame, follow=True)
            writer.grab_frame()
    print(out)


if __name__ == "__main__":
    sys.exit(main())
