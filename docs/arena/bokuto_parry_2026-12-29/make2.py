"""試合の選抜の案: make2.py <出力>。migi / hidari = 払って打つ技（harai.py）を今の技の合計と同じ重みで足す、only = 払う技だけ、sweep / flow = 受けだけを「振ってはじく」/「流す」に替える、all = hidari・migi と sweep。"""
import json, pathlib, sys, harai
O = pathlib.Path(sys.argv[1]); B = {'Meet': .3, 'Out': 3, 'BlockStay': 0, 'BlockWhenExposed': False, 'Margin': .7}; SW = {**B, 'Deflect': .6, 'Sweep': .8}; FL = {**B, 'Deflect': 1.2}
for f in harai.FIGHTERS:
    a, b = [m[2]['id'] for m in f['moves'][-2:]]; own = {m['id']: k for k, _, m in f['moves'][:-2]}; T = sum(own.values()); g = harai.cand(harai.fighter(f, 0)); W = g['weaponBot']
    def out(name, w=None, d=None):
        x = {'weaponBot': {}}
        if w: x['weaponBot'].update(TechniqueWeights=w, Forms={m: W['Forms'][m] for m in (a, b) if m in w}); x['flows'] = [v for v in g['flows'][-2:] if v['id'] in w]
        if d: x['weaponBot']['Defense'] = d
        c = O / f['id']; c.mkdir(parents=True, exist_ok=True); (c / f'{name}.json').write_text(json.dumps(x, ensure_ascii=False), encoding='utf8')
    out('now'); out('migi', {**own, a: T}); out('hidari', {**own, b: T}); out('only', {**{k: .05 for k in own}, a: T, b: T}); out('sweep', d=SW); out('flow', d=FL); out('all', {**own, a: T / 2, b: T / 2}, SW)
