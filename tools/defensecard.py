"""Draw one strike of a defense ledger (`miniring-arena weaponexcitement --ledger DIR`) as one card (PNG).

usage: py -3 tools/defensecard.py <x.defense.jsonl> [--strike N | --at T] [--before 1.0] [--after 0.15] [--out card.png]
       py -3 tools/defensecard.py <x.defense.jsonl> --list

The card shows, for the defending side of one strike (default: the last strike that landed on the head from above):
  * three views in the defender's head frame (right / up / forward, arm lengths; front, side, top) with the opponent's
    blade tip path coloured by time, the opponent's blade and the defender's own blade every 0.1 s, the commanded blade
    and the stance target at contact, the hit point, and the head-cover cylinder (tolerances from the ledger's meta);
  * time strips (time relative to contact): which path decided the command (technique / block frame / evade / stance)
    for both sides, read / guess / defending / block flags, the stance weight (a proxy) against "formed" (measured),
    the errors to the command and to the stance target with the tolerances, the opponent tip height / forward / downward
    speed, and the head-cover distance and blade gap;
  * the strike's numbers and the command / seed / versions / checksum the ledger was written with.
The judgements (formed, tracking, covered, leads) are read from the ledger: this script never re-defines them
(they live in games/MiniRing/Training/DefenseJudge.cs). Needs matplotlib and numpy. docs/WEAPON_DEFENSE.md §31.
"""
import json
import math
import os
import sys

import matplotlib

matplotlib.use('Agg')
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
from matplotlib.patches import Circle, Rectangle  # noqa: E402

plt.rcParams['font.family'] = ['Yu Gothic', 'Meiryo', 'MS Gothic', 'DejaVu Sans']
plt.rcParams['axes.unicode_minus'] = False

PATH_COLORS = {'技': '#ff7f0e', '受けの枠': '#1f77b4', '外し': '#2ca02c', '構え': '#c7c7c7', '-': '#ffffff'}
HEAD_R = 0.15  # 頭の半径の目安 [腕の長さ]（描くだけ。判定には使わない）
LIMITS = {0: (-1.4, 1.4), 1: (-0.9, 2.7), 2: (-1.3, 2.3)}  # 3 面の範囲 [腕]: 右・上・前（頭の周りだけ。外の軌跡は切れる）


def load(path):
    meta, samples, events, strikes = None, [], [], []
    with open(path, encoding='utf-8') as f:
        for line in f:
            r = json.loads(line)
            k = r['kind']
            if k == 'meta':
                meta = r
            elif k == 'sample':
                samples.append(r)
            elif k == 'event':
                events.append(r)
            elif k == 'strike':
                strikes.append(r)
    return meta, samples, events, strikes


def arg(name, default=None):
    if name in sys.argv:
        return sys.argv[sys.argv.index(name) + 1]
    return default


def pick(strikes):
    if not strikes:
        sys.exit('台帳に打ちがありません')
    if arg('--strike') is not None:
        n = int(arg('--strike'))
        if not 0 <= n < len(strikes):
            sys.exit(f'--strike は 0..{len(strikes) - 1}（--list で一覧）')
        return strikes[n]
    if arg('--at') is not None:
        t = float(arg('--at'))
        return min(strikes, key=lambda s: abs(s.get('contact', s['end']) - t))
    head = [s for s in strikes if s.get('toHead') and s.get('fromAbove')]
    if head:
        return head[-1]
    hits = [s for s in strikes if 'hit' in s]
    return hits[-1] if hits else strikes[-1]


def v(r, key):
    x = r.get(key)
    return None if x is None else np.array(x, dtype=float)


def num(r, key):
    x = r.get(key)
    return float('nan') if x is None else float(x)


def segment(ax, a, b, i, j, **kw):
    if a is None or b is None:
        return
    ax.plot([a[i], b[i]], [a[j], b[j]], **kw)


def view(ax, title, i, j, xlabel, ylabel, rows, contact, strike, tol, hit):
    ax.set_title(title, fontsize=10)
    ax.set_xlabel(xlabel)
    ax.set_ylabel(ylabel)
    ax.set_aspect('equal')
    ax.grid(alpha=0.25)
    # 頭（目安）と、頭の上の覆いの範囲（許容値）
    ax.add_patch(Circle((0, 0), HEAD_R, fill=False, ls='--', color='#888'))
    ax.plot([0], [0], marker='+', color='#444')
    if j == 1:  # 縦が上: 覆いの筒は (半径, 高さ) の帯
        ax.add_patch(Rectangle((-tol['CoverRadius'], tol['CoverHeight']), 2 * tol['CoverRadius'], 1.6, color='#9467bd', alpha=0.08, lw=0))
    else:  # 上から見た図: 覆いの円
        ax.add_patch(Circle((0, 0), tol['CoverRadius'], color='#9467bd', alpha=0.08, lw=0))
    if not rows:  # 窓に歩の行が無い（--ledger-every が大きい・--before が小さい）
        ax.text(0, 0, '歩の行なし', ha='center')
        return
    ts = np.array([r['t'] for r in rows])
    rel = ts - contact
    cmap = plt.get_cmap('viridis')
    span = max(1e-3, rel.max() - rel.min())
    tips = [(r['t'] - contact, v(r, 'oppTip')) for r in rows if r.get('oppTip') is not None]
    if tips:
        pts = np.array([p for _, p in tips])
        cs = [cmap((t - rel.min()) / span) for t, _ in tips]
        ax.plot(pts[:, i], pts[:, j], color='#bbb', lw=0.8, zorder=1)
        ax.scatter(pts[:, i], pts[:, j], c=cs, s=9, zorder=2)
    # 0.1 秒ごとの刃（相手は灰色、自分は橙の濃さで時刻）
    last = None
    for r in rows:
        k = round((r['t'] - contact) * 10)
        if abs((r['t'] - contact) * 10 - k) > 0.26 or k == last:
            continue
        last = k
        shade = 0.25 + 0.75 * (1 - min(1.0, abs(r['t'] - contact) / max(1e-3, -rel.min())))
        segment(ax, v(r, 'oppGrip'), v(r, 'oppTip'), i, j, color=(0.3, 0.3, 0.3, 0.25 + 0.5 * shade), lw=1.2, zorder=3)
        segment(ax, v(r, 'grip'), v(r, 'tip'), i, j, color=(1.0, 0.45, 0.05, shade), lw=2.2, zorder=4)
    at = strike['_at']
    if at is not None:
        segment(ax, v(at, 'cmdGrip'), v(at, 'cmdTip'), i, j, color='#d62728', lw=1.5, ls='--', zorder=5, label='命令の刃（当たった時）')
        segment(ax, v(at, 'guardGrip'), v(at, 'guardTip'), i, j, color='#9467bd', lw=1.5, ls=':', zorder=5, label='構えの目標の刃')
        segment(ax, v(at, 'grip'), v(at, 'tip'), i, j, color='#ff7f0e', lw=3.0, zorder=6, label='自分の刃（当たった時）')
        segment(ax, v(at, 'oppGrip'), v(at, 'oppTip'), i, j, color='#111', lw=2.0, zorder=6, label='相手の刃（当たった時）')
    if hit is not None:
        p = np.array(hit['point'])
        ax.plot([p[i]], [p[j]], marker='X', color='red', ms=11, zorder=7, label='当たった点')
    ax.set_xlim(*LIMITS[i])
    ax.set_ylim(*LIMITS[j])


def bands(ax, rows, key, y, height, label, colors=None, text_key=None):
    prev = None
    start = None
    for r in rows + [None]:
        val = None if r is None else r.get(key)
        if r is None or val != prev:
            if prev is not None and start is not None:
                end = r['_rel'] if r is not None else rows[-1]['_rel']
                color = (colors or {}).get(prev, '#999') if colors else '#444'
                ax.add_patch(Rectangle((start['_rel'], y), end - start['_rel'], height, color=color, lw=0))
                if text_key and start.get(text_key) and end - start['_rel'] > 0.08:
                    ax.text(start['_rel'] + 0.005, y + height / 2, start.get(text_key), fontsize=7, va='center')
            prev, start = val, r
    ax.text(ax.get_xlim()[0], y + height / 2, label + ' ', ha='right', va='center', fontsize=8)


def main():
    path = sys.argv[1]
    meta, samples, events, strikes = load(path)
    if '--list' in sys.argv:
        names = meta['names']
        for s in strikes:
            print(f"{s['index']:3d} {names[s['attacker']]:>8}→ {s['tech']:<18} {s['start']:6.2f}–{s['end']:6.2f} {s['outcome']:<6} "
                  f"{s.get('hit', {}).get('part', ''):<8} 上から {int(bool(s.get('fromAbove')))} 経路 {s.get('path', '-')}")
        return
    strike = pick(strikes)
    tol = meta['tolerances']
    names = meta['names']
    attacker = strike['attacker']
    defender = 1 - attacker
    contact = strike.get('contact', strike['end'])
    before = float(arg('--before', 1.0))
    after = float(arg('--after', 0.15))
    rows = [r for r in samples if r['side'] == defender and contact - before - 1e-6 <= r['t'] <= contact + after + 1e-6]
    opp_rows = [r for r in samples if r['side'] == attacker and contact - before - 1e-6 <= r['t'] <= contact + after + 1e-6]
    for r in rows + opp_rows:
        r['_rel'] = r['t'] - contact
    at = None
    for r in rows:
        if r['t'] <= contact + 1e-4:
            at = r
    strike['_at'] = at
    hit = strike.get('hit')

    fig = plt.figure(figsize=(18, 15), dpi=100)
    dt = min((b['t'] - a['t'] for a, b in zip(rows, rows[1:])), default=1 / 60)
    gs = fig.add_gridspec(9, 4, height_ratios=[6, 0.9, 0.9, 2.0, 1.3, 1.3, 1.3, 0.1, 1.2], width_ratios=[1, 1, 1, 1.05], hspace=0.95, wspace=0.3)
    pre = [r for r in rows if r['_rel'] <= 1e-6]
    ax_front = fig.add_subplot(gs[0, 0])
    view(ax_front, '正面（相手の側から）: 右 → / 上 ↑', 0, 1, '右 [腕]', '上 [腕]', pre, contact, strike, tol, hit)
    view(fig.add_subplot(gs[0, 1]), '横（右から）: 前 → / 上 ↑', 2, 1, '前 [腕]', '上 [腕]', pre, contact, strike, tol, hit)
    ax_top = fig.add_subplot(gs[0, 2])
    view(ax_top, '上から: 右 → / 前 ↑', 0, 2, '右 [腕]', '前 [腕]', pre, contact, strike, tol, hit)

    # 数字の欄
    ax_txt = fig.add_subplot(gs[0, 3])
    ax_txt.axis('off')

    def f(x, d=2):
        return '-' if x is None else f'{x:.{d}f}'
    lines = [
        f"打ち #{strike['index']}  {names[attacker]} → {names[defender]}  技 {strike['tech']}",
        f"結果 {strike['outcome']}  部位 {hit['part'] if hit else '-'}  速さ {f(hit['speed'], 1) if hit else '-'} m/s  上から {int(bool(strike.get('fromAbove')))}",
        f"当たった・触れた時 {contact:.3f} s（技 {strike['start']:.2f}–{strike['end']:.2f} s）",
        f"受け手の経路 {strike.get('path', '-')}  {strike.get('defTech', '')}",
        f"上段の構えの重み（代理） {f(strike.get('raisedWeight'))}",
        f"意識 {f(strike.get('consciousness'))}  相手の切っ先が迫る速さ {f(strike.get('closing'), 1)} m/s  刃で止めた {int(bool(strike.get('stopped')))}",
        f"経路が続いていた時間 {f(strike.get('pathAge'))} s  上段ができている {int(bool(strike.get('raisedFormed')))}",
        f"できている {int(bool(strike.get('formed')))}  付いている {int(bool(strike.get('tracking')))}  覆えている {int(bool(strike.get('covered')))}",
        f"覆いの離れ {f(strike.get('cover'))} 腕  刃どうしの離れ {f(strike.get('bladeGap'))} 腕",
        f"続いた読みから {f(strike.get('readLead'))} s  見込みから {f(strike.get('guessLead'))} s",
        f"受けの枠から {f(strike.get('blockLead'))} s  守りから {f(strike.get('defendLead'))} s",
        f"一度でも読んでから {f(strike.get('readEver'))} s  守りを解いてから {f(strike.get('defendEnded'))} s",
        f"相手の刃が頭より上へ上がってから {f(strike.get('windupLead'))} s",
        f"相手の切っ先の頂き 上 {f(strike.get('peakUp'))} 腕（{f(strike.get('peakAgo'))} s 前）",
        f"頭の高さの差（相手 − 自分） {f(strike.get('heightDiff'))} m",
        '',
        f"許容値: 握り {tol['GripTolerance']}・切っ先 {tol['TipTolerance']} 腕、覆い 高さ {tol['CoverHeight']}・半径 {tol['CoverRadius']} 腕",
        f"         読みの先 {tol['ReadLead']} s、打ちの後の窓 {tol['StrikeTail']} s、迫る刃 {tol.get('ThreatSpeed', '-')} m/s",
        f"位置は {meta.get('axes', '')}",
    ]
    ax_txt.text(0, 1, '\n'.join(lines), va='top', fontsize=9, family=plt.rcParams['font.family'])
    handles, labels = ax_top.get_legend_handles_labels()
    ax_front.legend(handles, labels, loc='upper right', fontsize=7, framealpha=0.85)

    # 時間の帯
    strips = [fig.add_subplot(gs[k, :]) for k in range(1, 7)]
    for ax in strips[1:]:
        ax.sharex(strips[0])
    x0, x1 = -before, after
    for ax in strips:
        ax.set_xlim(x0, x1)
        ax.axvline(0, color='red', lw=1.2)
        ax.grid(axis='x', alpha=0.3)
        ax.set_xticks(np.arange(math.ceil(x0 * 10) / 10, x1 + 1e-6, 0.1))
        ax.tick_params(labelsize=7)
    # 1. 経路（命令を決めた所）
    ax = strips[0]
    ax.set_ylim(0, 2)
    ax.set_yticks([])
    bands(ax, opp_rows, 'path', 1.05, 0.9, f'{names[attacker]}（攻め）', PATH_COLORS, 'tech')
    bands(ax, rows, 'path', 0.05, 0.9, f'{names[defender]}（受け）', PATH_COLORS, 'tech')
    ax.set_title('命令を決めた経路（橙 技・青 受けの枠・緑 外し・灰 構え）。赤の縦線 = 当たった・触れた時', fontsize=9, loc='left')
    # 2. 読み・見込み・守り・受けの枠
    ax = strips[1]
    ax.set_ylim(0, 4)
    ax.set_yticks([])
    for y, key, color, label in [(3, 'read', '#000', '確かな読み'), (2, 'guess', '#7f7f7f', '見込みあり'), (1, 'defending', '#2ca02c', '守り中'), (0, 'block', '#1f77b4', '受けの枠')]:
        for r in rows:
            on = (r.get('guessTime', -1) >= 0) if key == 'guess' else bool(r.get(key))
            if on:
                ax.add_patch(Rectangle((r['_rel'] - dt / 2, y + 0.1), dt, 0.8, color=color, lw=0))
        ax.text(x0, y + 0.5, label + ' ', ha='right', va='center', fontsize=8)
    # 3. 重み（代理）とできている（実測）
    ax = strips[2]
    rel = [r['_rel'] for r in rows]
    ax.plot(rel, [num(r, 'raisedWeight') for r in rows], color='#9467bd', label='上段の構えの重み（脳の代理の量）')
    ax.plot(rel, [num(r, 'consciousness') for r in rows], color='#7f7f7f', ls='--', label='意識（1 = はっきり）')
    for r in rows:
        if r.get('raisedFormed'):
            ax.add_patch(Rectangle((r['_rel'] - dt / 2, 1.65), dt, 0.15, color='#bcbd22', lw=0))
        if r.get('formed'):
            ax.add_patch(Rectangle((r['_rel'] - dt / 2, 1.05), dt, 0.15, color='#2ca02c', lw=0))
        if r.get('tracking'):
            ax.add_patch(Rectangle((r['_rel'] - dt / 2, 1.25), dt, 0.15, color='#17becf', lw=0))
        if r.get('covered'):
            ax.add_patch(Rectangle((r['_rel'] - dt / 2, 1.45), dt, 0.15, color='#e377c2', lw=0))
    ax.set_ylim(0, 1.85)
    ax.set_yticks([0, 0.5, 1, 1.12, 1.32, 1.52, 1.72])
    ax.set_yticklabels(['0', '0.5', '1', 'できている', '付いている', '覆えている', '上段ができている'], fontsize=7)
    ax.legend(fontsize=7, loc='lower left')
    # 4. 差と許容値
    ax = strips[3]
    for key, color, label in [('raisedErrGrip', '#bcbd22', '上段の完成形との差 握り'), ('stanceGrip', '#2ca02c', '構えの目標との差 握り'), ('stanceTip', '#98df8a', '構えの目標との差 切っ先'),
                              ('trackGrip', '#17becf', '命令との差 握り'), ('trackTip', '#9edae5', '命令との差 切っ先')]:
        ax.plot(rel, [num(r, key) for r in rows], color=color, label=label)
    ax.axhline(tol['GripTolerance'], color='#555', ls='--', lw=0.8)
    ax.axhline(tol['TipTolerance'], color='#555', ls=':', lw=0.8)
    ax.set_ylim(0, 1.2)
    ax.set_ylabel('[腕]', fontsize=8)
    ax.legend(fontsize=7, loc='upper left', ncol=4)
    # 5. 相手の切っ先
    ax = strips[4]
    ax.plot(rel, [v(r, 'oppTip')[1] if r.get('oppTip') else np.nan for r in rows], color='#111', label='相手の切っ先 上 [腕]')
    ax.plot(rel, [v(r, 'oppTip')[2] if r.get('oppTip') else np.nan for r in rows], color='#888', label='相手の切っ先 前 [腕]')
    ax.plot(rel, [v(r, 'oppTip')[0] if r.get('oppTip') else np.nan for r in rows], color='#bbb', label='相手の切っ先 右 [腕]')
    ax.axhline(0, color='#ccc', lw=0.6)
    ax2 = ax.twinx()
    ax2.plot(rel, [-v(r, 'oppTipVel')[1] for r in rows], color='#d62728', lw=0.9, label='下向きの速さ [m/s]')
    ax2.plot(rel, [num(r, 'closing') for r in rows], color='#ff9896', lw=0.9, label='頭・胸へ迫る速さ [m/s]')
    ax2.axhline(tol.get('ThreatSpeed', 2.0), color='#ff9896', ls='--', lw=0.6)
    ax2.tick_params(labelsize=7)
    ax.legend(fontsize=7, loc='upper left', ncol=3)
    ax2.legend(fontsize=7, loc='upper right')
    # 6. 覆いと刃どうしの離れ
    ax = strips[5]
    ax.plot(rel, [min(3.0, num(r, 'cover')) if r.get('cover') is not None else np.nan for r in rows], color='#e377c2', label='頭の上の覆いの離れ [腕]（無いときは描かない）')
    ax.plot(rel, [num(r, 'bladeGap') for r in rows], color='#8c564b', label='自分の刃と相手の刃の離れ [腕]')
    ax.axhline(tol['CoverRadius'], color='#e377c2', ls='--', lw=0.8)
    ax.set_ylim(0, 2.0)
    ax.set_xlabel('当たった・触れた時からの時間 [s]', fontsize=8)
    ax.legend(fontsize=7, loc='upper left', ncol=2)

    ax_meta = fig.add_subplot(gs[8, :])
    ax_meta.axis('off')
    ax_meta.text(0, 0.9, f"{meta.get('command', '')}", fontsize=8, va='top', wrap=True)
    ax_meta.text(0, 0.35, f"種 {meta.get('seed')}  {meta.get('versions', '')}  終わり {meta.get('end') or '-'} s  状態のチェックサム {meta.get('checksum') or '-'}  動画 {meta.get('video') or '-'}  台帳 {os.path.basename(path)}",
                 fontsize=8, va='top')
    fig.suptitle(f"守りの台帳の 1 枚: {names[attacker]} の {strike['tech']} → {names[defender]}（{strike['outcome']}、{contact:.2f} s）", fontsize=13)
    out = arg('--out') or os.path.splitext(path)[0] + f".strike{strike['index']}.png"
    fig.savefig(out, bbox_inches='tight')
    print(out)


if __name__ == '__main__':
    main()
