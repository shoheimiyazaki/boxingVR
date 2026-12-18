import csv,collections,statistics as st
rows=list(csv.DictReader(open('docs/arena/bladeaudit_v145.csv',encoding='utf-8')))
for r in rows:
    for k in r:
        try: r[k]=float(r[k])
        except: pass
def q(xs,p):
    xs=sorted(xs); return xs[min(len(xs)-1,int(p*len(xs)))] if xs else float('nan')
kat=[r for r in rows if r['weapon']=='Katana' and r['first_part'] not in('Toe','Foot','Shin')]
removed=lambda r:r['skin']+r['muscle']+r['bone']+r['organ']
att=[r for r in kat if r['E0_J']>=3 and r['v0']>=3]
print('katana episodes (not feet):',len(kat),' attempts (E0>=3J,v0>=3):',len(att))
done=[r for r in att if r['sever']>0 or r['bone_cut']>0]
print('severed episodes:',sum(r['sever']>0 for r in att),'bone_cut:',sum(r['bone_cut']>0 for r in att))
def cls(r):
    if r['sever']>0 or r['bone_cut']>0: return '0 断った/骨を断った'
    E0=r['E0_J']; sp=r['spent_J']; ve=r['v_end_ratio']
    if r['tilt_deg']>=20: return '1 刃筋のずれ(傾き>=20°)'
    if sp<0.3*E0 and ve<0.3: return '2 相手に運動量を渡して逃げた(切りに使った<3割)'
    if r['last_face'] in ('bone',) or (r['bone']>0 and r['last_MPa']<r['last_strength_MPa']): return '3 骨で止まった'
    if sp>=0.6*E0 and ve<0.3: return '4 エネルギー切れ(使い切った)'
    if r['last_MPa']<r['last_strength_MPa']: return '5 圧力が材質の強さに届かない(押す力・面の広さ不足)'
    return '6 その他(まだ進んでいた)'
c=collections.Counter(cls(r) for r in att)
for k in sorted(c): print(k,c[k],'%.0f%%'%(100*c[k]/len(att)))
print()
by=collections.defaultdict(list)
for r in att: by[r['first_part']].append(r)
print('| 部位 | 打数 | v0 p50/p90/max | E0 p50/p90/max [J] | 傾き p50 | 引き切り(slide) p50 | 押す力 平均 p50/p90 [N] | 切った(断/骨断) | 刃筋 | 逃げ | 骨 | E切れ | 圧不足 | 他 |')
for k,s in sorted(by.items(),key=lambda x:-len(x[1])):
    cc=collections.Counter(cls(r)[0] for r in s)
    print('| %s | %d | %.1f/%.1f/%.1f | %.0f/%.0f/%.0f | %.0f° | %.2f | %.0f/%.0f | %d | %d | %d | %d | %d | %d | %d |'%(k,len(s),q([r['v0'] for r in s],.5),q([r['v0'] for r in s],.9),max(r['v0'] for r in s),q([r['E0_J'] for r in s],.5),q([r['E0_J'] for r in s],.9),max(r['E0_J'] for r in s),q([r['tilt_deg'] for r in s],.5),q([r['slide'] for r in s],.5),q([r['drive_mean_N'] for r in s],.5),q([r['drive_mean_N'] for r in s],.9),cc['0'],cc['1'],cc['2'],cc['3'],cc['4'],cc['5'],cc['6']))
print()
# episodes with sever
for r in att:
    if r['sever']>0 or r['bone_cut']>0: print('SEVER',r['tag'],r['first_part'],r['parts'],'v0',r['v0'],'E0',r['E0_J'],'tilt',r['tilt_deg'],'drive',r['drive_mean_N'],'spent',r['spent_J'],'bone',r['bone'])
# good edge, enough energy but stopped
print()
for part,E in [('UpperArm',19),('Forearm',28),('Thigh',63),('Head',100),('Chest',100)]:
    s=[r for r in att if r['first_part']==part and r['tilt_deg']<10]
    good=[r for r in s if r['E0_J']>=E]
    print(part,'edge-on(<10deg)',len(s),'E0>=%dJ'%E,len(good),'cut',sum(r['sever']>0 or r['bone_cut']>0 for r in good))
# torso spine
tor=[r for r in att if r['first_part'] in('Chest','Abdomen','Pelvis')]
print('torso attempts',len(tor),'with organ removed',sum(r['organ']>0 for r in tor),'with spine(torso_bone)>0',sum(r['torso_bone']>0 for r in tor),'sever',sum(r['sever']>0 for r in tor))
# slide effect
for lo,hi in [(0,.3),(.3,.6),(.6,1.01)]:
    s=[r for r in att if lo<=r['slide']<hi and r['tilt_deg']<20]
    print('slide %.1f-%.1f edge-on n=%d  removed cells per J of E0: %.2f'%(lo,hi,len(s),sum(removed(r) for r in s)/max(1,sum(r['E0_J'] for r in s))),'spent/E0 %.2f'%(sum(r['spent_J'] for r in s)/max(1,sum(r['E0_J'] for r in s))))
print('arm mass',q([r['arm_mass_kg'] for r in att],.5))
# other blades
for w in ['Longsword','IronSword']:
    s=[r for r in rows if r['weapon']==w and r['E0_J']>=3 and r['v0']>=3]
    print(w,len(s),'v0 p90 %.1f max %.1f E0 p90 %.0f max %.0f sever %d'%(q([r['v0'] for r in s],.9),max([r['v0'] for r in s] or [0]),q([r['E0_J'] for r in s],.9),max([r['E0_J'] for r in s] or [0]),sum(r['sever']>0 for r in s)))
print()
print('--- tilt<20 subset ---')
s=[r for r in att if r['tilt_deg']<20]
print(len(s))
c=collections.Counter(cls(r)[0] for r in s); print(c)
bound={'Forearm':28,'UpperArm':19,'Thigh':63,'Head':260,'Chest':1e9,'Abdomen':1e9,'Pelvis':1e9}
thick={'Forearm':.091,'UpperArm':.1,'Thigh':.19,'Head':.129}
for part in bound:
    p=[r for r in s if r['first_part']==part]
    if not p: continue
    ok=[r for r in p if r['E0_J']>=bound[part]]
    ok2=[r for r in p if r['E0_J']+r['drive_mean_N']*thick.get(part,.1)>=bound[part]]
    print(part,len(p),'E0>=boundary',len(ok),'E0+drive*thickness>=boundary',len(ok2),'cut',sum(r['sever']>0 for r in p),'E0 p90 %.0f'%q([r['E0_J'] for r in p],.9))
