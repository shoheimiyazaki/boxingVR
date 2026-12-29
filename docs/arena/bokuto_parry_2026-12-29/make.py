"""守りだけの比べの案: make.py <出力>。now = 今の置く受け。止める stop・流す flow・その間 mid に、振ってはじく角 sNN（Sweep、×0.1 rad）を足す。tip = 刀の先寄りで当てる。
どれも道の途中で刀を当てに行く受け（Meet）で、置く受けとの違いは守りの値だけ（体・威力は同じ）。"""
import json, pathlib, sys
O = pathlib.Path(sys.argv[1]); B = {'Meet': .3, 'Out': 3, 'BlockStay': 0, 'BlockWhenExposed': False, 'Margin': .7}
V = {'now': {}}
for n, d in {'stop': 0, 'mid': .6, 'flow': 1.2}.items():
    V[n] = {**B, 'Deflect': d}
    for s in (8, 15): V[f'{n}-s{s:02}'] = {**B, 'Deflect': d, 'Sweep': s / 10}
V['mid-s08-tip'] = {**V['mid-s08'], 'Contact': .45}; V['flow-s08-tip'] = {**V['flow-s08'], 'Contact': .45}
for w in ('ren-kazama', 'daichi-domon', 'toru-nagase', 'shun-nikaido'):
    c = O / w; c.mkdir(parents=True, exist_ok=True)
    for k, v in V.items(): (c / f'{k}.json').write_text(json.dumps({'weaponBot': {'Defense': v}} if v else {'weaponBot': {}}), encoding='utf8')
