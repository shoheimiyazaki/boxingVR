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
for f in (root / 'var').glob('*.json'): f.unlink()
make('base', {})
make('r10', {'Forms': reach(0.10)})
make('r20', {'Forms': reach(0.20)})
make('w30', {'TechniqueWeights': {'flow-kote-men': 0.5, 'flow-kubi-giri': 0, 'flow-tsubame': 0.3, 'flow-gyaku-kesa': 0.3}})
make('r10w30', {'Forms': reach(0.10), 'TechniqueWeights': {'flow-kote-men': 0.5, 'flow-kubi-giri': 0, 'flow-tsubame': 0.3, 'flow-gyaku-kesa': 0.3}})
