"""刃どうしが触れた打ちで、止まった / 押し切られたの違い（触れた時の幾何と速さ）。py -3 stopwhat.py <場所の glob> [選手|any]"""
import glob, json, os, sys
import numpy as np
from concurrent.futures import ProcessPoolExecutor
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom'))
import swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
N = ['受けの刀の所(0 鍔 1 先)', '来る刃の所(0 鍔 1 先)', '交わる角 deg', '来る先の速さ', '受けの点の速さ（来る点へ向かう）', '来る点の速さ（受けの刀に直角）', '触れた所から頭・胸まで m', '握りから触れた所まで m', '来る点の向きの下向き', '受けの刀の仰角 deg', '触れてから当たるまで s', '胸と胸 m', '握りの高さ（頭より上が正）', '切っ先の高さ（頭より上が正）', '受けの刀の横向き |x|', '触れた所の頭からの高さ', '受けの刀と来る速度の角 deg', '下がる速さ']


def extra(f, g, v, a_, wv, uv, P, va, dt):
    head = next(q['c'] for q in f[v]['parts'] if q['k'] == 'Head'); c = [next(q['c'] for q in f[k]['parts'] if q['k'] == 'Chest') for k in (a_, v)]; c0 = next(q['c'] for q in g[v]['parts'] if q['k'] == 'Chest')
    face = c[0] - c[1]; face[1] = 0; face = face / np.linalg.norm(face); lat = np.cross([0, 1, 0], face)
    return [wv['grip'][1] - head[1], wv['tip'][1] - head[1], abs(uv @ lat), P[1] - head[1], np.degrees(np.arccos(min(1, abs(uv @ va) / (np.linalg.norm(va) + 1e-9)))), -(c[1] - c0) @ face / dt]


def one(a):
    p, who = a; m, fr, ev = sg.load(p); out = []
    for r in map(json.loads, open(p.replace('.geom.', '.survey.'), encoding='utf-8')):
        if r.get('kind') == 'bout' or not r['victim_ok'] or r['tool'] != 'blade' or r['tech'] == '-' or r['touch'] not in ('刃', '盾'): continue
        if who != 'any' and r['victim'] != who: continue
        if r['touch'] != '刃': continue
        a_, v = r['side'], 1 - r['side']
        T = [e for e in ev if e['e'] == 'touch' and {e['A'], e['B']} == {f'w{a_}', f'w{v}'} and r['t'] - .05 <= e['t'] <= r['t'] + .25]
        if not T: continue
        e = T[0]; i = sg.at(fr, e['t'] - 1 / 60); f = fr[i]['f']; wa, wv = f[a_]['w'], f[v]['w']; g = fr[max(0, i - 2)]['f']
        if wa is None or wv is None or g[a_]['w'] is None or g[v]['w'] is None: continue
        P = np.array(e['p']); dt = fr[i]['t'] - fr[max(0, i - 2)]['t']
        sv, sa = sg.along(wv['guard'], wv['tip'], P), sg.along(wa['guard'], wa['tip'], P)
        pt = lambda w, s: w['guard'] + (w['tip'] - w['guard']) * s
        va = (pt(wa, sa) - pt(g[a_]['w'], sa)) / dt; vv = (pt(wv, sv) - pt(g[v]['w'], sv)) / dt
        ua, uv = wa['tip'] - wa['guard'], wv['tip'] - wv['guard']; ua, uv = ua / np.linalg.norm(ua), uv / np.linalg.norm(uv)
        n = np.cross(ua, uv); n = n / (np.linalg.norm(n) + 1e-9); n = n if va @ n > 0 else -n
        parts = f[v]['parts']; d = min(sg.box_dist(P, q) for q in parts if q['k'] in ('Head', 'Chest', 'Abdomen') and not q['d'])
        c = [next(q['c'] for q in f[k]['parts'] if q['k'] == 'Chest') for k in (0, 1)]
        hit = [x['t'] for x in ev if x['e'] == 'hit' and x['a'] == a_ and e['t'] - .02 <= x['t'] <= e['t'] + .3]
        # 押し切られた = 触れた後 0.3 s のうちに、同じ打ち手の刃が体へ当たった
        out.append((len(hit) > 0, [sv, sa, np.degrees(np.arccos(min(1, abs(ua @ uv)))), np.linalg.norm(wa['tipv']), -vv @ n, va @ n, d, np.linalg.norm(P - wv['grip']), -va[1] / (np.linalg.norm(va) + 1e-9), np.degrees(np.arcsin(np.clip(uv[1], -1, 1))), (hit[0] - e['t']) if hit else np.nan, np.hypot(*(c[0] - c[1])[[0, 2]])] + extra(f, g, v, a_, wv, uv, P, va, dt)))
    return out


if __name__ == '__main__':
    who = sys.argv[2] if len(sys.argv) > 2 else 'jin'; fast = len(sys.argv) > 3   # 3 つ目があれば、速い（9 m/s 以上）振り下ろしだけ
    with ProcessPoolExecutor(8) as ex: X = [y for z in ex.map(one, [(p, who) for q in sys.argv[1].split(',') for p in glob.glob(q)]) for y in z]
    if fast: X = [x for x in X if x[1][3] >= 9 and x[1][8] > 0.5]
    Y = np.array([x[0] for x in X]); A = np.array([x[1] for x in X], float); print(f'触れた打ち {len(Y)}、押し切られた {Y.mean():.0%}\n| 量 | 止まった 中央値 | 押し切られた 中央値 | 下 1/3 | 中 | 上 1/3 で押し切られた割合 |\n|---|---:|---:|---|---|---|')
    for k, name in enumerate(N):
        a = A[:, k]; ok = np.isfinite(a)
        if k == 10: print(f'| {name} | - | {np.nanmedian(a):.3f} | | | |'); continue
        q = np.quantile(a[ok], [1 / 3, 2 / 3]); b = np.digitize(a, q)
        print(f'| {name} | {np.median(a[~Y]):.2f} | {np.median(a[Y]):.2f} | ' + ' | '.join(f'{Y[b == j].mean():.0%}（{"<" + format(q[0], ".2f") if j == 0 else ">" + format(q[1], ".2f") if j == 2 else ""}）' for j in range(3)) + ' |')
