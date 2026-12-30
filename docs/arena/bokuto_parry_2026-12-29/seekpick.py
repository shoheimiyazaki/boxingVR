"""次の親を選ぶ: seekpick.py <案の親フォルダ> <数> <jsonl ...>。点 = 一本差（試合数で 0 へ縮める）+ はじき% / 10。親の値の JSON の場所を並べて書く。"""
import collections, json, glob, sys, seek
C = collections.defaultdict(list)
for p in sys.argv[3:]:
    for l in open(p, encoding='utf8'): r = json.loads(l); C[r['cand']].append(r)
S = {}
for c, R in C.items():
    f = glob.glob(f'{sys.argv[1]}/g*/*/params/{c}.json')
    if not f or 'mz' not in json.load(open(f[0])): continue
    v = [t for r in R for t in r['techs'] if t['me'] and t['name'] == seek.N]; k = sum((t.get('clashPhase') or 9) <= .21 and (t.get('turned') or 0) >= 30 for t in v)
    d = sum((1 if t['me'] else -1) for r in R for t in r['techs'] if t.get('point')) / len(R); S[c] = (d * len(R) / (len(R) + 24) + 10 * k / max(40, len(v)), f[0])
for c, (s, f) in sorted(S.items(), key=lambda x: -x[1][0])[:int(sys.argv[2])]: print(f); print(f'  {c} {s:.2f}', file=sys.stderr)
