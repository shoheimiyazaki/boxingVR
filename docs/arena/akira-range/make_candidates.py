# akira の教育の候補を作る（名簿の fighter.json を写し、id を akira-<案>、教育の style を差し替える）。educonfirm は組み込みの id を読めないので写しで比べる。
import json,copy,sys,os
root=os.path.join(os.path.dirname(__file__),'..','..','..')
base=json.load(open(os.path.join(root,'games/MiniRing/Characters/roster/akira/fighter.json'),encoding='utf-8-sig'))
def make(name,style_patch):
    d=copy.deepcopy(base); d['id']='akira-'+name
    st=d['education']['style']
    for k,v in style_patch.items():
        if isinstance(v,dict) and isinstance(st.get(k),dict): st[k].update(v)
        else: st[k]=v
    json.dump(d,open(os.path.join(os.path.dirname(__file__),'akira-%s.json'%name),'w',encoding='utf-8'),ensure_ascii=False,indent=2)
CANDS={
 'base':{},
 'aggr':{'Aggression':1.0},
 'close':{'Aggression':1.0,'GamePlan':{'Boldness':1.5,'Pressure':2.0}},
 'head':{'Aggression':1.0,'GamePlan':{'Boldness':1.5,'Pressure':2.0},'SlipWeight':2.0,'SwayWeight':1.0,'ParryWeight':3.0},
}
for n,p in CANDS.items(): make(n,p)
