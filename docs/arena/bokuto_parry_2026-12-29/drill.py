"""守りだけの試技を読む: drill.py <x.jsonl ...> [--base now] [--per]。取 = 相手の技 1 回あたりの一本、入 = 体に当たった技、速 = 当たりの速さの平均 [m/s]。差は同じ相手・種・席の対で、試技を単位に 95 % 区間。"""
import collections, json, os, random, sys
A = sys.argv[1:]; per = '--per' in A; A = [a for a in A if a != '--per']; base = 'now'
if '--base' in A: i = A.index('--base'); base = A[i + 1]; del A[i:i + 2]
G = collections.defaultdict(dict)
for p in A:
    w = os.path.basename(p).split('-', 1)[1][:-6]
    for l in open(p, encoding='utf8'):
        r = json.loads(l); o = [t for t in r['techs'] if not t['me']]
        G[r['cand']][(w, r['opp'], r['seed'], r['red'])] = dict(t=len(o), pt=sum(bool(t.get('point')) for t in o), hit=sum(bool(t.get('hit')) for t in o), v=sum(t['hit']['speed'] for t in o if t.get('hit')), bl=r['blocks'], fd=r['foeDrops'], od=r['ownDrops'], mine=len(r['techs']) - len(o), sec=r['total'], taken=r['taken'])
S = lambda v, k: sum(x[k] for x in v)
def pt(v): return 100 * S(v, 'pt') / max(1, S(v, 't'))
def hit(v): return 100 * S(v, 'hit') / max(1, S(v, 't'))
def table(name, pick):
    b = {k: x for k, x in G[base].items() if pick(k)}; rnd = random.Random(1)
    print(f'\n{name}\n案               n  相手の技  取%   入%   速  受/試技 相手落 自分落  秒 | 取の差               入の差')
    for c, g in G.items():
        K = [k for k in g if k in b]; v = [g[k] for k in K]; n = len(v)
        if not n: continue
        s = f"{c:14}{n:4}{S(v,'t'):7}{pt(v):8.1f}{hit(v):6.1f}{S(v,'v')/max(1,S(v,'hit')):6.1f}{S(v,'bl')/n:7.1f}{S(v,'fd')/n:7.2f}{S(v,'od')/n:7.2f}{S(v,'sec')/n:6.0f} |"
        if c != base:
            P = [(g[k], b[k]) for k in K]; q = [rnd.choices(P, k=n) for _ in range(2000)]
            for f in (pt, hit):
                d = sorted(f([x for x, _ in z]) - f([y for _, y in z]) for z in q); s += f' {f(v)-f([y for _, y in P]):+5.1f} ({d[50]:+.1f}〜{d[1949]:+.1f})'
        print(s)
table('全員', lambda k: True)
if per: [table(w, lambda k, w=w: k[0] == w) for w in sorted({k[0] for k in G[base]})]
