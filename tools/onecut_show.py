"""onecut の CSV を 1 振り 1 行で見る: py -3 tools/onecut_show.py x.csv [--sum]"""
import csv, sys, collections
sys.stdout.reconfigure(encoding='utf-8')
rows = list(csv.DictReader(l for l in open(sys.argv[1], encoding='utf-8') if not l.startswith('#')))
if '--sum' not in sys.argv:
    for x in rows: print(x['label'][:26].ljust(26), x['victim'][:8].ljust(8), 'H' + x['headOff'], 'A' + x['armOff'], 'D' + x['dead'], x['cause'], 'neck', x['neckLeft'], 'tip', x['tipPeak'], 'con', x['conEnd'], 'self', x['self'], 'early', x['early'], 'gap', x['startGap'], '[' + x['neckMiss'] + ']', '|', x['touches'][:260])
g = collections.defaultdict(list)
for x in rows: g[x['label']].append(x)
for k, v in sorted(g.items(), key=lambda kv: -sum(int(x['headOff']) + int(x['armOff']) + int(x['dead']) for x in kv[1])):
    s = lambda c: sum(int(x[c]) for x in v); print(f"{k:34} n{len(v)} 首{s('headOff')} 腕{s('armOff')} 死{s('dead')} 自傷{s('self')} 先触{sum(int(x['early']) > 0 for x in v)}")
