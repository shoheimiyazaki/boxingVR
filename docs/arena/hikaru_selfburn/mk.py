# 候補の教育ファイルを名簿の hikaru から作る（体・教科書は同じ。weaponBot だけ違う）。使い方: py -3 mk.py
import json, copy, pathlib
root = pathlib.Path(__file__).parent
base = json.load(open(root / '../../../games/MiniRing/Characters/roster/hikaru/fighter.json', encoding='utf8'))
kat = json.load(open(root / '../../../games/MiniRing/Bots/weapons/katana.json', encoding='utf8'))
def make(name, wb):
    d = copy.deepcopy(base); d['id'] = 'hikaru-' + name
    d['education']['weaponBot'].update(wb)
    json.dump(d, open(root / 'var' / f'hikaru-{name}.json', 'w', encoding='utf8'), ensure_ascii=False, indent=2)
def reach(delta):
    return {k: {'Reach': round(v['Reach'] + delta, 3)} for k, v in kat['Forms'].items()}
culprits = ['flow-gyaku-kesa', 'flow-do', 'flow-katate-tsuki', 'flow-tsubame']  # 自焼きの多い型（base の held-out 401-412 の内訳）
def reach_of(delta, names):
    return {k: {'Reach': round(kat['Forms'][k]['Reach'] + delta, 3)} for k in names}
W = {'flow-kote-men': 0.5, 'flow-kubi-giri': 0}
def weights(w):
    return {**W, **{k: w for k in culprits}}
for f in (root / 'var').glob('*.json'): f.unlink()
make('base', {})
make('f1', {'Forms': reach_of(0.15, culprits)})
make('f2', {'Forms': reach_of(0.15, culprits), 'TechniqueWeights': weights(0.3)})
make('f3', {'Forms': reach_of(0.30, culprits)})

def tune(**kw):
    return {k: {kk: round(vv, 3) for kk, vv in kw.items()} | {'Reach': round(kat['Forms'][k]['Reach'], 3)} for k in culprits}
make('l10', {'Forms': tune(Lift=0.10)})
make('l20', {'Forms': tune(Lift=0.20)})
make('t60', {'Forms': tune(Twist=0.6)})
make('n10', {'Forms': tune(Lean=-0.10)})

def stance(**kw):
    return {'Stance': {kk: vv for kk, vv in kw.items()}}
make('s0', stance(Tilt=0.0))
make('s2', stance(Tilt=0.2))
make('s3', stance(Forward=0.15))
make('s4', stance(Raise=0.15))

make('a0', {'Lunge': {'Approach': 0.0}})
make('a6', {'Lunge': {'Approach': 0.6}})
make('a0r', {'Lunge': {'Approach': 0.0, 'Ready': 0.6}})
