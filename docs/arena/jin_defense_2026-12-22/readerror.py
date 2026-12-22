"""守りの読みの誤差: 守りが信じている打ち（台帳の threatIn・threatGrip・threatTip）を、着くはずの時刻の実際の刃（幾何の記録）と比べる。

py -3 docs/arena/jin_defense_2026-12-22/readerror.py <x.geom.jsonl の glob> [選手]
体へ入った / 刃に触れた打ちの前だけを、当たるまでの残り時間ごとに。離れ = 予測の線と実際の線の最も近い距離 [m]、先 = 予測の先と実際の先の距離、時刻 = 予測の着く時刻 − 実際（正 = 遅く読む）。
"""
import glob, json, os, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom'))
import swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
who = sys.argv[2] if len(sys.argv) > 2 else 'jin'
out = {}
for p in glob.glob(sys.argv[1]):
    m, fr, ev = sg.load(p)
    if who not in (m['red'], m['blue']): continue
    s = 0 if m['red'] == who else 1
    S = [r for r in map(json.loads, open(p.replace('.geom.', '.defense.'), encoding='utf-8')) if r.get('kind') == 'sample' and r['side'] == s and 'threatTip' in r and np.linalg.norm(np.array(r['threatTip']) - r['threatGrip']) > 0.1]
    R = [r for r in map(json.loads, open(p.replace('.geom.', '.survey.'), encoding='utf-8')) if r.get('kind') != 'bout' and r['side'] != s and r['tool'] == 'blade' and (r['part'] or r['touch'])]
    for r in R:
        for q in S:
            left = r['t'] - q['t']
            if not 0 < left <= 0.5: continue
            w = fr[sg.at(fr, r['t'])]['f'][1 - s]['w']
            if w is None or fr[sg.at(fr, q['t'])]['f'][s]['w'] is None: continue   # 武器を落とした後は剣士の脳が止まり、最後の読みが残る
            g, t = np.array(q['threatGrip']), np.array(q['threatTip'])
            out.setdefault(int(left / 0.1), []).append((sg.seg_seg(g, t, w['guard'], w['tip'])[0], np.linalg.norm(t - w['tip']), q['t'] + q['threatIn'] - r['t']))
print('| 当たる何秒前 | 歩 | 線の離れ 中央値 m | 先の離れ 中央値 m | 着く時刻の誤差 中央値（四分位） s |\n|---|---:|---:|---:|---|')
for k in sorted(out):
    a = np.array(out[k]); print(f'| {k / 10:.1f}〜{k / 10 + .1:.1f} | {len(a)} | {np.median(a[:, 0]):.2f} | {np.median(a[:, 1]):.2f} | {np.median(a[:, 2]):+.2f}（{np.percentile(a[:, 2], 25):+.2f}〜{np.percentile(a[:, 2], 75):+.2f}） |')

path = {}
for p in glob.glob(sys.argv[1]):
    m, fr, ev = sg.load(p)
    if who not in (m['red'], m['blue']): continue
    s = 0 if m['red'] == who else 1
    for q in map(json.loads, open(p.replace('.geom.', '.defense.'), encoding='utf-8')):
        if q.get('kind') != 'sample' or q['side'] != s or 'tip1' not in q or np.linalg.norm(np.array(q['threatTip']) - q['threatGrip']) <= 0.1: continue
        for k in range(1, 5):
            i = sg.at(fr, q['t'] + 0.1 * k); w = fr[i]['f'][1 - s]['w']
            if w is None or fr[sg.at(fr, q['t'])]['f'][s]['w'] is None or abs(fr[i]['t'] - q['t'] - 0.1 * k) > 0.02: continue
            path.setdefault(k, []).append((np.linalg.norm(np.array(q[f'grip{k}']) - w['guard']), np.linalg.norm(np.array(q[f'tip{k}']) - w['tip'])))
print('\n軌道の誤差（守りの全部の歩）: ' + ' / '.join(f"{k / 10:.1f} s 後 握り {np.median([a for a, _ in v]):.2f}・先 {np.median([b for _, b in v]):.2f} m" for k, v in sorted(path.items())))
