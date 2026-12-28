"""受けてから返す案（技の重みは d1 の w、守りは早く解かない）。py -3 make.py"""
import copy,json,os
H=os.path.dirname(os.path.abspath(__file__));B=json.load(open(H+'/../d1/w.json',encoding='utf8'))
A={'CounterEvaded':True,'CounterByArrival':True};K={'KnowForms':True,'SeePoint':True,'Track':True}
def put(n,d=None,**o):
    x=copy.deepcopy(B)
    if d:x['weaponBot']['Defense']=d
    x['weaponBot'].update(o);json.dump(x,open(f'{H}/{n}.json','w',encoding='utf8'),ensure_ascii=False)
put('w');put('h',A);put('h-rel',{**A,'CounterRelease':True});put('h-long',{**A,'HoldTime':.7});put('h-meet',{**A,**K,'Meet':.3,'Out':3})
put('h-beat',{**A,**K,'Beat':.05});put('h-open',{**A,**K,'Opening':.3});put('h-pre15',{**A,'Preempt':.15});put('h-near',A,Lunge={'Approach':.6})
put('h-blade',{**A,'BlockMargin':.6,'BlockStay':1});put('h-flow',{**A,'CounterOverlap':.6})
json.dump(json.load(open(H+'/../d1/wc-pre.json',encoding='utf8')),open(H+'/now.json','w',encoding='utf8'),ensure_ascii=False)
