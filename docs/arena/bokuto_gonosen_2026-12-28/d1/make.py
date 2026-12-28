"""守りと返しの案（基準は m4/naoshi.json）。py -3 make.py"""
import copy,json,os
H=os.path.dirname(os.path.abspath(__file__));B=json.load(open(H+'/../m4/naoshi.json',encoding='utf8'))
W={'flow-men':4,'flow-kote':3,'flow-gyaku-do':3.2,'flow-men-do':1.5,'flow-kirikaeshi':1.5,'katana-x':1.5,**{k:.05 for k in('katana-damashi','katana-sune-men','katana-ma','katana-nidan','flow-tsubame','flow-kesa','flow-tsuki','flow-men-tsuki','flow-hiki-do')}}
C={'CounterEvaded':True,'CounterRelease':True,'CounterByArrival':True,'HoldTime':.2}
K={'KnowForms':True,'SeePoint':True,'Track':True}
L={'Hop':.6,'Room':True,'Leave':.5}
J={**K,**L,'Out':3,'BlockStay':0,'BlockWhenExposed':False,'Margin':.7,'Meet':.3,'Deflect':1.2}
O={'OpeningTime':1.0}
def put(n,w=None,d=None,h=None,l=None):
    x=copy.deepcopy(B);b=x['weaponBot']
    if w:b['TechniqueWeights']=w
    if d:b['Defense']=d
    if h:b['HitAndAway']=h
    if l:b['Lunge']=l
    json.dump(x,open(f'{H}/{n}.json','w',encoding='utf8'),ensure_ascii=False)
put('base');put('w',W);put('wc',W,C);put('wc-open',W,C,O);put('wc-beat',W,{**C,**K,'Beat':.05});put('wc-leave',W,{**C,**L})
put('wc-jin',W,{**C,**J});put('wc-jin-beat',W,{**C,**J,'Beat':.05});put('wc-pre',W,{**C,'Preempt':0});put('wc-open-leave',W,{**C,**L},O)
