"""対で比べる: pair.py <基準の案> <案> <jsonl ...>。同じ相手・種・席の試合どうし、試合を単位に引き直した 95 % 区間（4000 回）。"""
import json, random, sys, seek
b, c, *F = sys.argv[1:]; G = {b: {}, c: {}}
for p in F:
    for l in open(p, encoding='utf8'):
        r = json.loads(l); v = [t for t in r['techs'] if t['me'] and t['name'] == seek.N]; w = [t for t in v if t.get('clashPhase') is not None and t['clashPhase'] <= .21]; P = lambda me: sum(bool(t.get('point')) for t in r['techs'] if t['me'] == me)
        G.setdefault(r['cand'], {})[r['opp'], r['seed'], r['red']] = (len(v), len(w), sum((t.get('turned') or 0) >= 30 for t in w), P(True), P(False), sum(not t['me'] for t in r['techs']), r['win'] > 0)
K = [k for k in G[b] if k in G[c]]; Z = [(G[b][k], G[c][k]) for k in K]; s = lambda v, i: sum(x[i] for x in v); n = random.Random(1)
M = {'触れた %': lambda v: 100 * s(v, 1) / max(1, s(v, 0)), 'はじけた %': lambda v: 100 * s(v, 2) / max(1, s(v, 0)), 'はじけた/試合': lambda v: s(v, 2) / len(v), '払い面/試合': lambda v: s(v, 0) / len(v), '得点': lambda v: s(v, 3) / len(v), '失点': lambda v: s(v, 4) / len(v),
     '一本差': lambda v: (s(v, 3) - s(v, 4)) / len(v), '取られ率 %': lambda v: 100 * s(v, 4) / max(1, s(v, 5)), '勝率 %': lambda v: 100 * s(v, 6) / len(v)}
Q = [n.choices(Z, k=len(Z)) for _ in range(4000)]; print(f'{b} → {c}、{len(K)} 試合の対')
for m, f in M.items():
    d = sorted(f([y for _, y in q]) - f([x for x, _ in q]) for q in Q); print(f'{m:12}{f([x for x, _ in Z]):8.2f} → {f([y for _, y in Z]):6.2f}  {f([y for _, y in Z]) - f([x for x, _ in Z]):+6.2f}（{d[100]:+.2f}〜{d[3899]:+.2f}）')
