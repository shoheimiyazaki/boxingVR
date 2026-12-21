import re,glob,collections,sys
# u1 の構えの発動の測り（wex2_*）: 決着の打ちのとき発動していたか、発動していた時間の割合
for tag in ('off','u1'):
    c=collections.Counter(); act=collections.Counter(); tot=collections.Counter()
    for f in sorted(glob.glob(f'wex2_{tag}_*.md')):
        t=open(f,encoding='utf-8').read()
        for l in t.split('\n'):
            m=re.search(r'守り\s+(\S+)\s+受けの試み \d+ 外し \d+ 上段の構えの発動 ([\d.]+) s / ([\d.]+) s',l)
            if m: act[m.group(1)]+=float(m.group(2)); tot[m.group(1)]+=float(m.group(3))
        for b in re.split(r'### ',t)[1:]:
            ls=[x for x in b.split('\n') if '決着の打ち' in x]
            if not ls: continue
            x=ls[-1]
            m=re.search(r'決着の打ち\s+(\S+)\s+部位 (\S+) 上から (-?[\d.]+) .*?受けの構え (\d).*?上段の構え 重み ([\d.]+) 続いた (-?[\d.]+) 最後の発動から (-?[\d.]+)',x)
            if not m: continue
            who,part,down,hb,w,fo,ago=m.groups(); w=float(w); fo=float(fo); ago=float(ago)
            ho=part in('Head','Neck') and float(down)>0.5
            c['決着の打ち']+=1
            if ho:
                c['頭へ上から']+=1
                c['  構えが発動中（重み≥0.5）']+= w>=0.5
                c['  重み>0']+= w>0.01
                c['  1 秒以内に発動していた']+= 0<=ago<=1.0
                c['  一度も発動していない']+= ago<0
                c['  受けの構えあり']+= hb=='1'
    print(tag,dict(c))
    print('   発動の時間の割合',{k:'%.1f%% (%.0f s / %.0f s)'%(100*act[k]/tot[k],act[k],tot[k]) for k in tot},'全体 %.1f%%'%(100*sum(act.values())/max(1,sum(tot.values()))))
