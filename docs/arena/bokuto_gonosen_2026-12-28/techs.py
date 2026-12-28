"""自分の技を、始めた時の相手の状態と技の名前で割り、一本になった割合・次の技までに取られた割合を出す。 py -3 techs.py x.jsonl [案]"""
import json,sys,collections
sys.argv,F,C=[sys.argv[0]],sys.argv[1],(sys.argv[2:] or [None])[0]
src=open(__file__.replace('techs.py','read.py'),encoding='utf-8').read();exec(src[src.index('def kind'):src.index('def stat')])
def tab(key,title,least=8):
    d=collections.defaultdict(lambda:[0,0,0])
    for l in open(F,encoding='utf-8'):
        r=json.loads(l)
        if C and r['cand']!=C: continue
        T=r['techs']
        for i,t in enumerate(T):
            if not t['me']: continue
            nxt=next((u['t'] for u in T[i+1:] if u['me']),1e9)
            k=key(t); d[k][0]+=1; d[k][1]+=bool(t.get('point'))
            d[k][2]+=any((not u['me']) and u.get('point') and t['t']<u['t']+u['pointAt']<nxt for u in T)
    print(title); [print(f'  {str(k):34} n {n:4}  取 {a/n:5.1%}  取られ {b/n:5.1%}  差 {(a-b)/n:+.3f}') for k,(n,a,b) in sorted(d.items(),key=lambda x:-(x[1][1]-x[1][2])/x[1][0]) if n>=least]
tab(kind,'状態')
tab(lambda t:(kind(t),'返し' if t['counter'] else '-'),'状態 × 受け/抜きの後か')
def b(t):
    s=t.get('foeStrike'); return 'なし' if s is None else '振り終わり' if s<0 else f'打ちまで {min(1.2,int(s/0.3)*0.3):.1f}s'
tab(b,'相手の次の打ちまで')
tab(lambda t:t['name'],'技'); tab(lambda t:(kind(t),t['name']),'状態 × 技',15)
tab(lambda t:(kind(t),round(t['dist']/0.3)*0.3.__round__(1)),'状態 × 間合い',15)
