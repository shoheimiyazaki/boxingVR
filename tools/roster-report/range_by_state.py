import json,sys,statistics as st
for f in sys.argv[1:]:
    S=[json.loads(l) for l in open(f) if '"type":"step"' in l[:20]]
    first=next(i for i,s in enumerate(S) if s['distR']<2.0)
    S2=S[first:]
    print(f, 'engage t=%.1f'%S[first]['t'], 'steps',len(S2))
    def grp(name,fl):
        g=[s for s in S2 if fl(s)]
        if not g: return
        d=[s['distR']-s['desired'] for s in g]
        print('  %-10s %4.0f%% distR mean %.2f med %.2f desired %.2f diff %+.2f'%(name,100*len(g)/len(S2),st.mean(s['distR'] for s in g),st.median(s['distR'] for s in g),st.mean(s['desired'] for s in g),st.mean(d)))
    grp('attacking',lambda s:s['attacking'])
    grp('defending',lambda s:s['defending'] and not s['attacking'])
    grp('neutral',lambda s:not s['attacking'] and not s['defending'])
    grp('wantAtk',lambda s:s['wantAttack'] and not s['attacking'])
    # time-in-bin of distR
    bins=[(0,0.8),(0.8,1.2),(1.2,1.8),(1.8,2.5)]
    print('  bins',[ '%.1f-%.1f:%.0f%%'%(a,b,100*sum(a<=s['distR']<b for s in S2)/len(S2)) for a,b in bins], 'cm_med %.0f'%(100*st.median(s['dist'] for s in S2)))
