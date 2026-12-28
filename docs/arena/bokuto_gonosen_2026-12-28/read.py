"""orgduel の JSONL を読み、案ごとに勝敗・一本・後の先を数え、基準との対の差に 95 % 区間（試合の取り直し）を付ける。
後の先の技 = 相手が先に技を始めた後の自分の技。そのうち
  kaeshi（返し・抜き）: 相手の打ちがもう残っていない（振り終わりの戻り・技が終わって 0.8 s 以内）に始めた。
  awase（合わせ）: 相手の打ちがまだ来る間に始めた（始まって 0.15 s 以後）。sen（先）: それ以外。
py -3 read.py <x.jsonl> [y.jsonl ...] [--base base]"""
import json, sys, random, collections
A = sys.argv[1:]; base = 'base'
if '--base' in A: i = A.index('--base'); base = A[i+1]; del A[i:i+2]
rows = [json.loads(l) for f in A for l in open(f, encoding='utf-8')]
def kind(t):
    if t.get('foeStrike') is not None:                       # 相手が技の途中（同時に始めた 0.15 s は先とみなす）
        if t['foeStrike'] < 0: return 'kaeshi'
        return 'awase' if (t.get('foeStart') or 0) >= 0.15 else 'sen'
    return 'kaeshi' if t.get('foeEnd') is not None and 0 <= t['foeEnd'] <= 0.8 else 'sen'
def stat(r):
    m = [t for t in r['techs'] if t['me']]; o = [t for t in r['techs'] if not t['me']]
    k = [kind(t) for t in m]; p = [kind(t) for t in m if t.get('point')]
    d = dict(net=r['win'], win=r['win'] > 0, loss=r['win'] < 0, pts=len(p), lost=sum(1 for t in o if t.get('point')), gono=sum(x != 'sen' for x in p), kaeshi=p.count('kaeshi'), awase=p.count('awase'),
        sen=p.count('sen'), tech=len(m), tkaeshi=k.count('kaeshi'), tawase=k.count('awase'), tsen=k.count('sen'), counter=sum(t['counter'] for t in m), dd=r['dealt']-r['taken'], sec=r['time'],
        ko=r['ko'] and r['win'] > 0, koed=r['ko'] and r['win'] < 0)
    d['lostown'] = sum(1 for t in o if t.get('point') and kind(t) != 'sen')
    return {a: float(b) for a, b in d.items()}
by = collections.defaultdict(dict)
for r in rows: by[r['cand']][(r['opp'], r['seed'], r['red'])] = stat(r)
def mean(x): return sum(x) / max(1, len(x))
cols = ['win', 'loss', 'pts', 'lost', 'gono', 'kaeshi', 'awase', 'sen', 'tech', 'tkaeshi', 'tawase', 'tsen', 'counter', 'ko', 'koed', 'dd', 'sec']
print('案'.ljust(14), 'n'.rjust(4), *(c.rjust(7) for c in cols))
for c in by: v = list(by[c].values()); print(c.ljust(14), str(len(v)).rjust(4), *(f'{mean([x[k] for x in v]):7.2f}' for k in cols))
if base in by:
    print('\n基準との対の差（95 % 区間）: 勝ち−負け / 一本差（取−取られ）/ 後の先の一本 / 与−被ダメ / 同じ試合')
    rnd = random.Random(1)
    for c in by:
        if c == base: continue
        K = [k for k in by[c] if k in by[base]]
        def ci(f):
            d = [f(by[c][k]) - f(by[base][k]) for k in K]; b = sorted(mean(rnd.choices(d, k=len(d))) for _ in range(2000)); return f'{mean(d):+.2f} ({b[50]:+.2f}..{b[1949]:+.2f})'
        same = sum(by[c][k] == by[base][k] for k in K)
        print(c.ljust(14), len(K), ci(lambda s: s['net']), ' ', ci(lambda s: s['pts']-s['lost']), ' ', ci(lambda s: s['gono']), ' ', ci(lambda s: s['dd']), ' ', same)
