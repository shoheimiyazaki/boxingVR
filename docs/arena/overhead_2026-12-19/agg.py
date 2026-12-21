import re,sys,collections
t=open(sys.argv[1],encoding='utf-8').read()
bouts=re.split(r'### ',t)[1:]
n=0;stats=collections.Counter();vict=collections.Counter()
for b in bouts:
    lines=[l for l in b.split('\n') if '決着の打ち' in l]
    if not lines: continue
    n+=1
    last=lines[-1]
    m=re.search(r'決着の打ち\s+(\S+)\s+部位 (\S+) 上から (-?[\d.]+) 速さ ([\d.]+) 守り中 (\d) 受けの試み (\d+) 被弾の番号 (\d+) 受けの構え (\d)',last)
    if not m: stats['打ち無し']+=1; continue
    who,part,down,sp,df,bl,idx,hb=m.groups()
    vict[who]+=1
    head=part in('Head','Neck')
    over=float(down)>0.5
    stats['head']+=head; stats['head&over']+=head and over
    stats['first']+= idx=='1'
    stats['first&head&over']+= idx=='1' and head and over
    stats['defending']+= df=='1'
    stats['noattempt']+= bl=='0'
    stats['head&over&hasblock']+= head and over and hb=='1'
    stats['head&over&defending']+= head and over and df=='1'
    stats['head&over&notdefending']+= head and over and df=='0'
print('決着',n,dict(stats),dict(vict))
