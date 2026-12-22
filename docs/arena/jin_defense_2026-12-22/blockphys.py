"""守りの 1 本ごとに、読めた時間・命令・実際の刀・結果を並べて、どこで外れるかを割る。
py -3 blockphys.py <案の場所> ..."""
import collections, glob, json, os, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom'))
import intent as it, swinggeom as sg
from concurrent.futures import ProcessPoolExecutor
sys.stdout.reconfigure(encoding='utf-8')


def one(p):
    m, fr, ev = sg.load(p); s = 0 if m['red'] == 'jin' else 1; out = []
    Q = {sg.at(fr, q['t']): q for q in map(json.loads, open(p.replace('.geom.', '.defense.'), encoding='utf-8')) if q.get('kind') == 'sample' and q['side'] == s}
    for r in map(json.loads, open(p.replace('.geom.', '.survey.'), encoding='utf-8')):
        if r.get('kind') == 'bout' or r['victim'] != 'jin' or not r['victim_ok'] or r['tool'] != 'blade' or r['tech'] == '-' or not (r['part'] or r['touch']): continue
        i1 = sg.at(fr, r['t'])
        # 体に当たった時（受けてから入った打ちは、当たりの時刻まで）
        n = fr[i1]['f'][s]['w']
        if n is None: continue
        # 受けの枠が続いて出ていた始まり
        i = i1; first = None
        while i > 0 and fr[i1]['t'] - fr[i]['t'] < 1.0:
            q = Q.get(i)
            if q and q.get('path') == '受けの枠': first = i
            elif q and first is not None: break
            i -= 1
        lead = None if first is None else fr[i1]['t'] - fr[first]['t']
        W = [f['f'][1 - s]['w'] for f in fr[max(0, i1 - 8):i1 + 1]]; O = [f['f'][s]['w'] for f in fr[max(0, i1 - 8):i1 + 1]]
        real = min((sg.seg_seg(o['grip'], o['tip'], w['guard'], w['tip'])[0] for w, o in zip(W, O) if w is not None and o is not None), default=9)
        q = Q.get(i1) or Q.get(i1 - 1); cmd = 9
        if q and 'cmdTip' in q:
            pose = fr[i1]['f'][s]['pose']; g, t = it.to_world(q['cmdGrip'], pose), it.to_world(q['cmdTip'], pose); cmd = min((sg.seg_seg(g, t, w['guard'], w['tip'])[0] for w in W if w is not None), default=9)
        out.append((lead, cmd, real, bool(r['part']), bool(r['touch']), r['part'], r['peak_mps'], r['speed']))
    return out


def main():
    for d in sys.argv[1:]:
        with ProcessPoolExecutor(8) as ex: X = [y for z in ex.map(one, glob.glob(d + '/*.geom.jsonl')) for y in z]
        print(f'\n== {os.path.basename(d)}: 打ち {len(X)}')
        def row(name, S):
            if S: print(f"{name}: {len(S)} 本、入った {np.mean([x[3] for x in S]):.0%}、刃に触れた {np.mean([x[4] for x in S]):.0%}、命令の離れ {np.median([x[1] for x in S]):.2f} m、実際の刃の離れ {np.median([x[2] for x in S]):.2f} m")
        row('受けの枠なし', [x for x in X if x[0] is None])
        for a, b in ((0, .1), (.1, .2), (.2, .35), (.35, 1.1)): row(f'受けを出して {a}〜{b} s', [x for x in X if x[0] is not None and a <= x[0] < b])
        for a, b in ((0, .04), (.04, .1), (.1, .2), (.2, .5), (.5, 99)): row(f'実際の刃の離れ {a}〜{b} m', [x for x in X if a <= x[2] < b])


if __name__ == '__main__': main()
