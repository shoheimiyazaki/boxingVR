import json,collections,sys
D='F:/vgv-media/bokuto-gonosen/runs/'
who={'ren-kazama':'m50','daichi-domon':'men','toru-nagase':'t-only','shun-nikaido':'m50'}
f={'ren-kazama':['c1-ren-kazama'],'daichi-domon':['c3d-daichi-domon','c3t-daichi-domon'],'toru-nagase':['c1-toru-nagase'],'shun-nikaido':['c1-shun-nikaido']}
for w,c in who.items():
    n=lost=0;st=collections.Counter();tot=collections.Counter();by=collections.Counter();bt=collections.Counter();z=collections.Counter();ds=collections.Counter();dt=collections.Counter()
    for x in f[w]:
        for l in open(D+x+'.jsonl',encoding='utf8'):
            r=json.loads(l)
            if r['cand']!=c: continue
            n+=1
            for t in r['techs']:
                if t['me']: continue
                s=t['foeStrike']; e=t['foeEnd']   # foe = この選手
                k='技の打ちが来る前' if s is not None and s>0 else '技の振り終わり' if s is not None else '技の直後0.8s' if e is not None and 0<=e<=.8 else '構え・守り'
                tot[k]+=1; bt[t['name']]+=1; q=int(t['dist']*2)/2; dt[q]+=1
                if t.get('point'): st[k]+=1;by[t['name']]+=1;z[(t.get('hit') or {}).get('zone')]+=1;lost+=1;ds[q]+=1
    a=sum(tot.values());print(f'\n{w} [{c}] {n}試合 取られ率 {100*lost/a:.1f}% 1試合 {lost/n:.2f} 相手の技/試合 {a/n:.1f}')
    for k in tot: print(f'  {k}: 技の {100*tot[k]/a:.0f}% 取られ率 {100*st[k]/tot[k]:.1f}% 失点の {100*st[k]/lost:.0f}%')
    print('  部位',z.most_common(5)); print('  技',[(k,v,bt[k],f'{100*v/bt[k]:.0f}%') for k,v in by.most_common(6)]); print('  距離',[(k,f'{100*ds[k]/dt[k]:.0f}%/{dt[k]}') for k in sorted(dt)])
print('\n案ごと (e1/e2)')
for w in who:
    for e in ('e1','e2','e4'):
        P=D+(e if e=='e4' else f'{e}-{w}')+'.jsonl'
        if e=='e4' and w!='daichi-domon': continue
        try: R=[json.loads(l) for l in open(P,encoding='utf8')]
        except OSError: continue
        g=collections.defaultdict(list)
        for r in R: g[r['cand']].append(r)
        for c,v in g.items():
            o=[t for r in v for t in r['techs'] if not t['me']]; m=[t for r in v for t in r['techs'] if t['me']]
            L=sum(1 for t in o if t.get('point'));G=sum(1 for t in m if t.get('point'))
            print(w,e,c.ljust(18),len(v),f'取られ率 {100*L/len(o):.1f}% 失 {L/len(v):.2f} 得 {G/len(v):.2f} 差 {(G-L)/len(v):+.2f} 守 {sum(r["fun"]["defense"] for r in v)/len(v):.0f}')
