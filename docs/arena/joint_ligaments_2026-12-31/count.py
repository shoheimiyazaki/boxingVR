"""前後の試合を並べて数える: 腕を失った・折れた・勝ち・時間。使い方: count.py <out の場所>"""
import json,sys,re,glob,os,collections,random
D=sys.argv[1]; G=[('open','木刀'),('shinken','真剣'),('vfc','VFC（混ざった武器）'),('ivf','拳（IVF）')]
def load(v,g):
    bouts={}; dbg=collections.Counter(); left=[]
    for f in glob.glob(f'{D}/{v}-{g}*.jsonl'):
        name=os.path.basename(f)[len(v)+1:-6]
        for l in open(f,encoding='utf-8-sig'):
            if l.startswith('{'):
                r=json.loads(l); bouts[name.split('-')[0],r['seed']]=r
        for l in open(f[:-6]+'.log',encoding='utf-8',errors='replace'):
            if m:=re.match(r'DBG torn seat (\d) (\w+) load (\S+) hold (\S+) left (\S+)',l): dbg['ちぎれ '+m[2]]+=1; left.append((m[2],int(m[3]),int(m[4]),float(m[5])))
            if m:=re.match(r'DBG break seat \d (\w+) (\S+) hangs (\w+) bent (\w+)',l):
                if m[2]!='joint-torn': dbg[('折れ' if m[3]=='True' else '断ち ')+' '+m[1]]+=1
    return bouts,dbg,left
for g,j in G:
    a,b=load('before',g),load('after',g); K=sorted(set(a[0])&set(b[0])); print(f'\n## {j}: {len(K)} 試合ずつ（読めた {len(a[0])} / {len(b[0])}）')
    if not K: continue
    ev=lambda r,k:sum(e[1]==k for e in r['events'])
    rows={'腕・脚を失った（sever）':lambda r:ev(r,'sever'),'骨折（bone）':lambda r:ev(r,'bone'),'試合の秒':lambda r:r['time'],'当たり':lambda r:sum(r['hits']) if isinstance(r['hits'],list) else r['hits'],'赤の勝ち':lambda r:r['seat']==0,'引き分け':lambda r:r['seat']==-1}
    for n,f in rows.items():
        x=[f(a[0][k]) for k in K]; y=[f(b[0][k]) for k in K]; d=[q-p for p,q in zip(x,y)]
        rnd=random.Random(1); s=sorted(sum(rnd.choices(d,k=len(d)))/len(d) for _ in range(2000))
        print(f'{n:14} 前 {sum(x)/len(x):8.2f} 後 {sum(y)/len(y):8.2f}  差 {sum(d)/len(d):+.2f} [{s[50]:+.2f}, {s[1949]:+.2f}]  計 {sum(x):.0f} → {sum(y):.0f}')
    print('同じ試合', sum(a[0][k]['checksum']==b[0][k]['checksum'] for k in K), ' 勝者が変わった', sum(a[0][k]['seat']!=b[0][k]['seat'] for k in K))
    for k in sorted(set(a[1])|set(b[1])): print(f'   {k:20} {a[1][k]:4} → {b[1][k]:4}')
    print('   ちぎれた時（部位, 引き N, 保持力 N, 残り）前',a[2][:12]); print('   後',b[2][:12])
    fin=lambda t:collections.Counter(re.sub(r'[\d.:]+','#',str(r['finish']))[:22] for r in t[0].values()).most_common(6); print('   決着 前',fin(a),'\n   決着 後',fin(b))
