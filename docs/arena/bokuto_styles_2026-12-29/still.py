"""構えるだけの相手に出した技の、案ごとの成績（1 回あたりの一本）を良い順に。 py -3 still.py a.jsonl ... [--top 4]"""
import json, sys, collections, statistics as st
A = sys.argv[1:]; top = 4
if '--top' in A: i = A.index('--top'); top = int(A[i+1]); del A[i:i+2]
for f in A:
    T = collections.defaultdict(list); ko = collections.Counter()
    for l in open(f, encoding='utf8'):
        r = json.loads(l); m = r['cand'].split('_')[0]; ko[r['cand']] += r['win'] < 0
        T[m, r['cand']] += [t for t in r['techs'] if t['me'] and t['name'] == m]
    for m in dict.fromkeys(k[0] for k in T):
        R = []
        for (mm, c), x in T.items():
            if mm != m or not x: continue
            h = [t['hit'] for t in x if t.get('hit')]; p = collections.Counter(t['point'] for t in x if t.get('point')); g = lambda k: st.median(q[k] for q in h) if h else 0
            R.append((sum(p.values()) / (len(x) + 3), c, len(x), dict(p), len(h) / len(x), dict(collections.Counter(q['zone'] for q in h).most_common(5)), g('speed'), g('edge'), g('at'), ko[c]))
        print('==', m)
        for r in sorted(R, reverse=True, key=lambda r: (r[0], r[4]))[:top]: print(f'  {r[0]:.2f} {r[1]:26} {r[2]:3} 回 {r[3]} 触 {r[4]:.0%} {r[5]} 速 {r[6]:.1f} 刃 {r[7]:.0f} 時 {r[8]:.2f} 負 {r[9]}')
