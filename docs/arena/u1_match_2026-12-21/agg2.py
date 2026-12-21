import re,sys,collections,statistics
def load(f):
    t=open(f,encoding='utf-8').read()
    rows=[]
    for l in t.split('\n'):
        m=re.match(r'\| (\w+) \| (\w+) \| (\d+) \| ([\d.]+) \|.*\| ([\d.]+) \| (○| ) \| (\w+) \|$',l)
        if m: rows.append((m.group(1),m.group(2),int(m.group(3)),float(m.group(4)),float(m.group(5)),m.group(6)=='○',m.group(7)))
    st=collections.Counter(); per=collections.defaultdict(collections.Counter)
    for b in re.split(r'### ',t)[1:]:
        ls=[l for l in b.split('\n') if '決着の打ち' in l]
        if not ls: continue
        m=re.search(r'決着の打ち\s+(\S+)\s+部位 (\S+) 上から (-?[\d.]+) 速さ ([\d.]+) 守り中 (\d) 受けの試み (\d+) 被弾の番号 (\d+)',ls[-1])
        if not m: continue
        who,part,down,sp,df,bl,idx=m.groups()
        head=part in('Head','Neck'); over=float(down)>0.5
        for k,c in ((who,per[who]),('all',st)):
            c['決着']+=1; c['頭']+=head; c['頭へ上から']+=head and over; c['初撃で頭へ上から']+=(idx=='1' and head and over)
    return rows,st,per
seeds=sys.argv[1:]
for tag in ('off','u1'):
    tot=collections.Counter(); per=collections.defaultdict(collections.Counter); exc=[]; win=collections.Counter(); n=0; fin=0
    for s in seeds:
        rows,st,p=load(f'wex_{tag}_{s}.md'); tot.update(st)
        for k,c in p.items(): per[k].update(c)
        exc+= [r[3] for r in rows]; n+=len(rows); fin+=sum(r[5] for r in rows)
        for r in rows: win[r[6]]+=1
    print(tag,'試合',n,'決着',fin,'面白さ平均 %.1f'%statistics.mean(exc),'全体',dict(tot))
    for k in ('jin','konrad','edgar'): print('   被害者',k,dict(per[k]))
    print('   勝ち',dict(win))
