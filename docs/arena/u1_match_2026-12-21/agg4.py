import re,glob,math,collections,sys
# 頭から見た刃の位置と向きで構え（u1）ができているかを判定する（wex3_*）。基準は holdpose の静止の構え（Studio の u1）:
REF_G=(0.26,0.03,0.46); REF_T=(-0.53,0.90,0.30)
GT,TT=0.20,0.30   # 握りの差・切っ先の差の許容（腕の長さ。腕 0.6 m ほどなので 約 12 cm・18 cm）
def d(a,b): return math.dist(a,b)
def parse(l):
    out=[]
    for m in re.finditer(r'-(0\.\d)\[握り\((-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\) 切っ先\((-?[\d.]+),(-?[\d.]+),(-?[\d.]+)\)\]',l):
        v=list(map(float,m.groups())); out.append((float(v[0]),tuple(v[1:4]),tuple(v[4:7])))
    return out
for tag in ('off','u1'):
    c=collections.Counter(); rows=[]
    for f in sorted(glob.glob(f'wex3_{tag}_*.md')):
        t=open(f,encoding='utf-8').read()
        for b in re.split(r'### ',t)[1:]:
            head=b.split('\n')[0].strip()
            ls=[x for x in b.split('\n') if '決着の打ち' in x]
            if not ls: continue
            x=ls[-1]
            m=re.search(r'^\s*([\d.]+)s\s+決着の打ち\s+(\S+)\s+部位 (\S+) 上から (-?[\d.]+) .*?受けの構え (\d).*?上段の構え 重み ([\d.]+) ',x)
            if not m or not(m.group(3) in('Head','Neck') and float(m.group(4))>0.5): continue
            bl=parse(x)
            if len(bl)<3: continue
            res=[]
            for ago,g,tp in bl:
                res.append((ago,d(g,REF_G),d(tp,REF_T)))
            formed=[(ge<=GT and te<=TT) for _,ge,te in res]
            c['頭へ上から']+=1
            for (ago,ge,te),fm in zip(res,formed): c[f'  できている（{ago:.1f} 秒前）']+=fm
            c['  0.3 秒前〜打たれた時の全部でできている']+=all(formed)
            c['  できていない（打たれた時）']+= not formed[0]
            rows.append((f[5:],head,m.group(1),m.group(2),m.group(5),float(m.group(6)),res[0][1],res[0][2],formed[0]))
    print(tag,dict(c))
    import statistics
    if rows:
        print('   打たれた時の握りの差 中央値 %.2f 切っ先の差 中央値 %.2f'%(statistics.median(r[6] for r in rows),statistics.median(r[7] for r in rows)))
    open(f'agg4_{tag}.tsv','w',encoding='utf-8').write('\n'.join('\t'.join(map(str,r)) for r in rows))
