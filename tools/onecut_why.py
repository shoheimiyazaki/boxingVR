"""onecut の CSV から、首に速く届いた振りで断てた / 断てなかったの違いを並べる: py -3 tools/onecut_why.py a.csv [b.csv …]"""
import csv, re, sys
sys.path.insert(0, 'tools'); import onecut_path as p
sys.stdout.reconfigure(encoding='utf-8')
M = re.compile(r'd(\S+) u(\S+) r(\S+) f(\S+) v(\S+) e(\d+) x(\S+) @(\S+)')
T = re.compile(r'(\w+\*?)@(\S+) v(\S+) e(\d+) x(\S+) c(\d+) (\d+)ms')
num = lambda s: float(s.replace('+-', '-').replace('-+', '-'))
rows = []
for f in sys.argv[1:]:
    L = [l for l in open(f, encoding='utf-8') if not l.startswith('#')]
    for x in csv.DictReader(L):
        m = M.match(x['neckMiss'])
        if not m: continue
        d, u, r, fw, v, e, a, t = map(num, m.groups())
        touch = [(k[0], *map(float, k[1:])) for k in T.findall(x['touches'])]
        head = next((k for k in touch if k[0] == 'Head'), None); chest = next((k for k in touch if k[0] == 'Chest'), None)
        rows.append(dict(x=x, d=d, u=u, r=r, v=v, e=e, a=a, t=t, head=head, chest=chest, first=touch[0] if touch else None, off=p.happened(x, 'head')))
off = [r for r in rows if r['off']]; hit = [r for r in rows if not r['off'] and r['d'] < 0.06 and r['v'] >= 14 and r['e'] <= 15]
print(f'{len(rows)} 振り: 断てた {len(off)}、速く届いたが断てなかった（6 cm 以内・14 m/s 以上・15° 以内）{len(hit)}')
def show(r): 
    c = lambda k: f'{k[0]}@{k[1]-r["t"]:+.3f} v{k[2]:.0f} e{k[3]:.0f} x{k[4]:.2f} c{k[5]:.0f} {k[6]:.0f}ms' if k else '-'
    print(f"  {r['x']['victim'][:9]:9} d{r['d']:.2f} 高{r['u']:+.2f} 横{r['r']:+.2f} v{r['v']:.0f} e{r['e']:.0f} x{r['a']:.2f} 首残{r['x']['neckLeft']} | 頭 {c(r['head'])} | 胸 {c(r['chest'])}")
print('断てた'); [show(r) for r in off[:14]]
print('断てない'); [show(r) for r in sorted(hit, key=lambda r: -r['v'])[:22]]
