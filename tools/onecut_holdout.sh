#!/usr/bin/env bash
# 選んだ条件を、鍛えるのに使っていない体と開始距離で振り直す。 bash tools/onecut_holdout.sh <条件.txt（onecut の行。相手の欄は使わない）> <out の頭> [相手,…] [距離,…]
set -euo pipefail
V=${3:-ramon,akira,marcus,takumi-ishiguro,joao,narong,edgar,sean,jin,ren}; G=${4:-2.2,2.4,2.6}
py -3 - "$1" "$2.jobs.txt" "$V" <<'PY'
import sys
L=[l.rstrip('\n').split('|') for l in open(sys.argv[1],encoding='utf-8') if l.strip()]
with open(sys.argv[2],'w',encoding='utf-8',newline='\n') as f:
    for x in L:
        for v in sys.argv[3].split(','):
            y=x[:4]+[v,'1']+x[6:]; f.write('|'.join(y)+'\n')
PY
rm -f "$2.csv"
for g in ${G//,/ }; do
  bash tools/onecut_remote.sh "$2.jobs.txt" "$2.$g.csv" --gap $g --tune textbook
  cat "$2.$g.csv" >> "$2.csv"
done
py -3 - "$2.csv" <<'PY'
import sys; sys.path.insert(0,'tools')
import csv,collections,onecut_path as p
sys.stdout.reconfigure(encoding='utf-8')
L=[l for l in open(sys.argv[1],encoding='utf-8') if not l.startswith('#')]
rows=[x for x in csv.DictReader([L[0]]+[l for l in L if not l.startswith('label')])]
g=collections.defaultdict(list)
for x in rows: g[x['label']].append(x)
for k,v in g.items():
    n=len(v); h=lambda goal: sum(p.happened(x,goal) for x in v)
    print(f"{k:12} {v[0]['form']:16} n{n} 首 {h('head')} 腕 {h('arm')} 致命 {h('fatal')} | 首か腕 {sum(p.happened(x,'head') or p.happened(x,'arm') for x in v)} | 自分を斬った {sum(int(x['self'])>0 for x in v)}", {w: sum(p.happened(x,'head') or p.happened(x,'arm') for x in v if x['victim']==w) for w in sorted({x['victim'] for x in v})})
PY
