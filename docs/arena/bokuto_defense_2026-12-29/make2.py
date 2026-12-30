"""選抜 2 の案（今の選手ファイルに直接重ねる。守りの早解きと出ばなは今のまま）: make2.py <出力>。fNN = 型の時計を NN % 速く、one = 1 本打ったら技を終える、leave = 打ち終えたら脚で離れる、beat = 先に届く技だけ。"""
import json, pathlib, sys
from make import WHO
O = pathlib.Path(sys.argv[1]); L = {'Hop': .6, 'Room': True, 'Leave': .5}
V = {'now': (1, {}), 'f20': (1.2, {}), 'f40': (1.4, {}), 'one': (1, {'Strikes': 1}), 'leave': (1, L), 'beat-leave': (1, {**L, 'Beat': .05}), 'f20-one': (1.2, {'Strikes': 1}), 'f20-leave': (1.2, L),
     'f20-beat-leave': (1.2, {**L, 'Beat': .05}), 'f20-one-leave': (1.2, {**L, 'Strikes': 1}), 'f40-one-leave': (1.4, {**L, 'Strikes': 1})}
for w in WHO:
    c = O / w; c.mkdir(parents=True, exist_ok=True); own = json.load(open(f'games/MiniRing.Arena/Ranking/fighters/{w}.json', encoding='utf-8-sig'))['education']['weaponBot']
    for n, (k, d) in V.items():
        x = {'Defense': d}
        if k != 1: x['Forms'] = {m: {'Tempo': round(min(2.5, t.get('Tempo', 1) * k), 3)} for m, t in own['Forms'].items()}
        (c / f'{n}.json').write_text(json.dumps({'weaponBot': x}, ensure_ascii=False), encoding='utf8')
