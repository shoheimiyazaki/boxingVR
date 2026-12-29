"""守りの物差しで案を比べる: read.py <x.jsonl ...> [--base now] [--per]。取られ率 = 相手の技 1 回あたりの一本、失 / 得 = 1 試合の一本、差 = 得 − 失。
差は同じ選手・相手・種・席の試合どうしの対で、試合を単位に 95 % 区間（2000 回の引き直し）。選手はファイル名の終わりから読む。--per は選手ごとにも出す。"""
import collections, json, os, random, re, sys
A = sys.argv[1:]; per = '--per' in A; A = [a for a in A if a != '--per']; base = 'now'
if '--base' in A: i = A.index('--base'); base = A[i + 1]; del A[i:i + 2]
WHO = ('ren-kazama', 'daichi-domon', 'toru-nagase', 'shun-nikaido')
G = collections.defaultdict(dict)
def own(t):   # 相手の技が始まった時、この選手は
    s, e = t['foeStrike'], t['foeEnd']; return 'pre' if s is not None and s > 0 else 'post' if s is not None else 'after' if e is not None and 0 <= e <= .8 else 'guard'
for p in A:
    w = next(x for x in WHO if x in os.path.basename(p))
    for l in open(p, encoding='utf8'):
        r = json.loads(l); m = [t for t in r['techs'] if t['me']]; o = [t for t in r['techs'] if not t['me']]
        G[r['cand']][(w, r['opp'], r['seed'], r['red'])] = dict(t=len(o), lost=sum(bool(t.get('point')) for t in o), got=sum(bool(t.get('point')) for t in m), win=r['win'] > 0, mine=len(m), sec=r['time'], koed=r['ko'] and r['win'] < 0,
            guard=sum(own(t) == 'guard' for t in o), pre=sum(own(t) == 'pre' for t in o), fun=r['fun']['score'], taken=r['taken'])
def S(v, k): return sum(x[k] for x in v)
def rate(v): return 100 * S(v, 'lost') / max(1, S(v, 't'))
def net(v): return (S(v, 'got') - S(v, 'lost')) / len(v)
def lost(v): return S(v, 'lost') / len(v)
def table(title, pick):
    b = {k: v for k, v in G[base].items() if pick(k)}; print(f'\n{title}\n' + '案'.ljust(15) + '  n 取られ率 失/試合 得/試合  一本差 勝率 相手の技 自分の技  秒 守り中% 倒KO% 面白さ | 取られ率の差            失点の差               一本差の差')
    rnd = random.Random(1)
    for c, g in G.items():
        K = [k for k in g if k in b]; v = [g[k] for k in K]
        if not K: continue
        n = len(v); s = f'{c:15}{n:4}{rate(v):8.1f}{lost(v):8.2f}{S(v,"got")/n:8.2f}{net(v):+8.2f}{100*S(v,"win")/n:5.0f}{S(v,"t")/n:8.1f}{S(v,"mine")/n:8.1f}{S(v,"sec")/n:6.0f}{100*S(v,"guard")/max(1,S(v,"t")):7.0f}{100*S(v,"koed")/n:6.0f}{S(v,"fun")/n:7.1f} |'
        if c != base:
            P = [(g[k], b[k]) for k in K]; q = [rnd.choices(P, k=n) for _ in range(2000)]
            for f in (rate, lost, net):
                d = sorted(f([x for x, _ in z]) - f([y for _, y in z]) for z in q); s += f' {f(v) - f([y for _, y in P]):+6.2f} ({d[50]:+.2f}〜{d[1949]:+.2f})'
        print(s)
table('全員', lambda k: True)
if per:
    for w in WHO:
        if any(k[0] == w for k in G[base]): table(w, lambda k, w=w: k[0] == w)
