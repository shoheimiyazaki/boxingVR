"""払えているかを数える: clash.py <orgduel の jsonl ...> [--name 技]。案ごとに、払いの間（型の時刻が最初の打ちの後まで、--until 型の秒）に相手の刀へ触れた割合、0.1 秒で相手の刀の向きが 30° 以上変わった割合（全部の技に対する）、
触れた技・触れない技の一本の割合、相手の技 1 回あたりの一本、一本差。"""
import collections, json, statistics as st, sys
A = sys.argv[1:]; opt = lambda n, d: A.pop(A.index(n) + 1) if n in A else d
N = opt('--name', 'harai-migi-daichi'); U = float(opt('--until', '.21')); C = collections.defaultdict(list)
for p in [a for a in A if not a.startswith('--')]:
    for l in open(p, encoding='utf8'): r = json.loads(l); C[r['cand']].append(r)
print('案              試合   技  払い中に触% はじき% 向き中央  一本%:触/触れず   一本%  取られ%  得/試  失/試  一本差 勝%')
for c, R in sorted(C.items()):
    v = [t for r in R for t in r['techs'] if t['me'] and t['name'] == N]; foe = [t for r in R for t in r['techs'] if not t['me']]
    a = [t for t in v if t.get('clashPhase') is not None and t['clashPhase'] <= U]; b = [t for t in v if t not in a]; u = [t['turned'] for t in a if t.get('turned') is not None]; k = [x for x in u if x >= 30]
    P = lambda x: 100 * sum(bool(t.get('point')) for t in x) / max(1, len(x)); G = sum(bool(t.get('point')) for r in R for t in r['techs'] if t['me']) / len(R); L = sum(bool(t.get('point')) for t in foe) / len(R)
    print(f"{c:15}{len(R):5}{len(v):6}{100*len(a)/max(1,len(v)):9.0f}{100*len(k)/max(1,len(v)):10.0f}{st.median(u) if u else 0:8.0f}°{P(a):9.1f}/{P(b):4.1f}{P(v):9.1f}{P(foe):8.1f}{G:8.2f}{L:7.2f}{G-L:+8.2f}{100*sum(r['win']>0 for r in R)/len(R):5.0f}")
