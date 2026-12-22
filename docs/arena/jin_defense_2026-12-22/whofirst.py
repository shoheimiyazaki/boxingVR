"""自分の技の最中に打たれた打ちについて、技を始めた時・相手の技が始まった時・打たれた時の並びと、始めた時の間合いを読む。py -3 whofirst.py <場所> [選手]"""
import collections, glob, json, os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom')); import swinggeom
sys.stdout.reconfigure(encoding='utf-8')


def one(a):
    p, who = a; L = swinggeom.lines(p); m = json.loads(next(L)); i = [m['red'], m['blue']].index(who); S = []
    for l in L:
        d = json.loads(l)
        if d.get('kind') == 'step': S.append((d['t'], d['f'][0]['tech'], d['f'][1]['tech'], np.hypot(*(np.array(next(q['c'] for q in d['f'][0]['parts'] if q['k'] == 'Chest')) - next(q['c'] for q in d['f'][1]['parts'] if q['k'] == 'Chest'))[[0, 2]])))
    T = np.array([s[0] for s in S]); run = lambda k, t: next((j for j in range(k, -1, -1) if S[j][1 + t] != S[k][1 + t]), -1) + 1
    out = []; tech = []
    for j in range(1, len(S)):
        if S[j][1 + i] and S[j][1 + i] != S[j - 1][1 + i]: tech.append(j)
    hits = [s for s in map(json.loads, open(p.replace('.geom.', '.survey.'), encoding='utf-8')) if s.get('kind') != 'bout']
    for s in hits:
        if s['side'] == i or not s['part'] or not s['victim_ok']: continue
        k = min(int(np.searchsorted(T, s['t'] - 0.02)), len(S) - 1)
        if not S[k][1 + i]: continue
        a0 = run(k, i); foe = bool(S[k][2 - i]); b0 = run(k, 1 - i) if foe else None
        out.append((s['t'] - T[a0], s['t'] - T[b0] if foe else None, S[a0][3], bool(S[a0][2 - i]), S[a0][1 + i], s['attacker']))
    return out, [(S[j][3], bool(S[j][2 - i]), S[j][1 + i]) for j in tech]


if __name__ == '__main__':
    who = sys.argv[2] if len(sys.argv) > 2 else 'jin'
    with ProcessPoolExecutor(6) as e: R = list(e.map(one, [(p, who) for p in [g.replace('.survey.', '.geom.') for g in glob.glob(sys.argv[1] + '/*.survey.jsonl')]]))
    H = [x for r in R for x in r[0]]; N = [x for r in R for x in r[1]]
    print(f'技を始めた {len(N)}、そのうち相手がもう技の最中 {np.mean([n[1] for n in N]):.0%}。技の最中に打たれた {len(H)}')
    c = collections.Counter('相手は技でない動き' if h[1] is None else '相手が先に始めていた' if h[1] > h[0] else '自分が先' for h in H); print({k: f'{v / len(H):.0%}' for k, v in c.items()})
    print('自分の技の開始から打たれるまで s（四分位）', np.percentile([h[0] for h in H], [25, 50, 75]).round(2), ' 相手の技の開始から', np.percentile([h[1] for h in H if h[1] is not None], [25, 50, 75]).round(2))
    for lab, f in (('始めた時、相手が技の最中', lambda x, k: x[k]), ('始めた時、相手は構え', lambda x, k: not x[k])):
        n = sum(f(x, 1) for x in N); h = sum(f(x, 3) for x in H); print(f'{lab}: 技 {n}、技 1 つあたり打たれた {h / max(1, n):.2f}')
    for lo, hi in ((0, 1.2), (1.2, 1.6), (1.6, 2), (2, 2.5), (2.5, 9)):
        n = sum(lo <= x[0] < hi for x in N); h = sum(lo <= x[2] < hi for x in H); print(f'間合い {lo}〜{hi} m: 技 {n}、1 つあたり {h / max(1, n):.2f}')
