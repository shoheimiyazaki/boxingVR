"""4 人の守りの案（今の選手ファイルに重ねる差分）: make.py <出力>。外す値は null / false を明示する（重ねる時、書かない値は選手ファイルの物が残る）。"""
import json, pathlib, sys
O = pathlib.Path(sys.argv[1]); WHO = ['ren-kazama', 'daichi-domon', 'toru-nagase', 'shun-nikaido']
NP = {'Preempt': None}; H = {**NP, 'HoldTime': .5035, 'CounterRelease': False}; L = {'Hop': .6, 'Room': True, 'Leave': .5}
JIN = {**L, 'Out': 3, 'BlockStay': 0, 'BlockWhenExposed': False, 'Margin': .7, 'Meet': .3, 'Deflect': 1.2}
V = {'now': {}, 'np': NP, 'h': H, 'np-beat': {**NP, 'Beat': .05}, 'h-beat': {**H, 'Beat': .05}, 'h-leave': {**H, **L}, 'h-beat-leave': {**H, **L, 'Beat': .05},
     'h-race': {**H, 'Race': True}, 'h-meet': {**H, 'Meet': .3, 'Out': 3}, 'h-one': {**H, 'Strikes': 1}, 'h-jin': {**H, **JIN}, 'h-jin-beat': {**H, **JIN, 'Beat': .05}}
if __name__ == '__main__':
    for w in WHO:
        c = O / w; c.mkdir(parents=True, exist_ok=True); own = json.load(open(f'games/MiniRing.Arena/Ranking/fighters/{w}.json', encoding='utf-8-sig'))['education']['weaponBot']
        X = {n: {'Defense': d} for n, d in V.items()}
        X['h-rest'] = {'Defense': H, 'Rest': .9}; X['h-far'] = {'Defense': H, 'HitAndAway': {'Margin': round(own['HitAndAway'].get('Margin', 0) + .3, 2)}}
        X['h-fast'] = {'Defense': H, 'Forms': {n: {'Tempo': round(t.get('Tempo', 1) * 1.2, 3)} for n, t in own['Forms'].items()}}
        for n, x in X.items(): (c / f'{n}.json').write_text(json.dumps({'weaponBot': x}, ensure_ascii=False), encoding='utf8')
        print(w, len(X))
