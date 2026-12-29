"""戦い方の案（技の重み・間合い・休み・守り）を書く: edu.py <出力> [--who a,b]。made = 最初の版（4e7f42bfb の選手ファイル）、now = 技の差分だけ選んだ今。
read.py（../bokuto_gonosen_2026-12-28/read.py --base made）で、一本差を同じ相手・同じ種の対で比べる。"""
import copy, json, pathlib, subprocess, sys, make
O = pathlib.Path(sys.argv[1]); W = sys.argv[sys.argv.index('--who') + 1].split(',') if '--who' in sys.argv else None
MIYAGI = {'KnowForms': True, 'SeePoint': True, 'Track': True, 'Opening': .3}; OUT = 'games/MiniRing.Arena/Ranking/fighters/'
def edit(b, **k):
    x = copy.deepcopy(b); w = x['weaponBot']; w['Defense'].update(k.pop('Defense', {})); w['HitAndAway'].update(k.pop('Away', {})); w['TechniqueWeights'].update(k.pop('Weights', {})); w.update(k); return x
for f in make.FIGHTERS:
    if W and f['id'] not in W: continue
    c = O / f['id']; c.mkdir(parents=True, exist_ok=True); now = make.cand(make.fighter(f, 0)); w = now['weaponBot']
    made = make.cand(json.loads(subprocess.run(['git', 'show', '4e7f42bfb:' + OUT + f['id'] + '.json'], capture_output=True, check=True).stdout.decode('utf8')))
    ids = [m['id'] for _, _, m in f['moves']]; p = w['HitAndAway']['Patience']
    V = {'made': made, 'now': now, 'read': edit(now, Defense=MIYAGI), 'wait': edit(now, Defense=MIYAGI, Away={'Patience': max(3, p * 3), 'Debana': True}),
         'rush': edit(now, Away={'Patience': .3}, Rest=.25), 'rushread': edit(now, Defense=MIYAGI, Away={'Patience': .3}, Rest=.25), 'nopre': edit(now, Defense={**MIYAGI, 'Preempt': None}),
         'far': edit(now, Away={'Margin': round(w['HitAndAway'].get('Margin', 0) + .25, 2)}, Defense=MIYAGI)}
    V['nopre']['weaponBot']['Defense'].pop('Preempt')
    for i in ids: V['more-' + i] = edit(now, Defense=MIYAGI, Weights={i: 10})
    for n, x in V.items(): (c / f'{n}.json').write_text(json.dumps(x, ensure_ascii=False), encoding='utf8')
    print(f['id'], len(V))
if '--round2' in sys.argv:   # 1 回目（e1）の結果から絞った案。間合い（Margin）と重みだけを振る
    FULL = {'Reach': 0, 'Lift': 0, 'Tilt': 0, 'Yaw': 0, 'Lean': 0, 'Follow': 1, 'Tempo': 1, 'Twist': 1}
    SETS = {
     'tsuyoshi-iwaki': {'read': {}, 'm25': dict(Away={'Margin': .25}), 'oi': dict(Weights={'oi-men': 5}), 'm25-oi': dict(Away={'Margin': .25}, Weights={'oi-men': 5})},
     'ren-kazama': {'m25': dict(Away={'Margin': .25}), 'm50': dict(Away={'Margin': .5}), 'm75': dict(Away={'Margin': .75}), 'm50-wide': dict(Away={'Margin': .5}, Weights={'waki-men': 1, 'gyaku-kesa': 5}), 'm25-only': dict(Away={'Margin': .25}, Weights={'waki-men': 1, 'gyaku-kesa': 5})},
     'daichi-domon': {'k1': dict(Weights={'kiriage-kote': 1}), 'k1-m0': dict(Weights={'kiriage-kote': 1}, Away={'Margin': 0}), 'k1-m25': dict(Weights={'kiriage-kote': 1}, Away={'Margin': .25}), 'k1-m50': dict(Weights={'kiriage-kote': 1}, Away={'Margin': .5}), 'm0': dict(Away={'Margin': 0})},
     'toru-nagase': {'t': dict(Weights={'tsuki-men': 8, 'kasumi-men': 2}), 't-m0': dict(Weights={'tsuki-men': 8, 'kasumi-men': 2}, Away={'Margin': 0}), 't-m20': dict(Weights={'tsuki-men': 8, 'kasumi-men': 2}, Away={'Margin': .2}), 't-m65': dict(Weights={'tsuki-men': 8, 'kasumi-men': 2}, Away={'Margin': .65}), 't-only': dict(Weights={'tsuki-men': 10, 'kasumi-men': 1, 'kasumi-tsuki': .5})},
     'shun-nikaido': {'read': {}, 'm25': dict(Away={'Margin': .25}), 'm50': dict(Away={'Margin': .5}), 'harai': dict(Weights={'harai-men': 10}), 'm25-harai': dict(Away={'Margin': .25}, Weights={'harai-men': 10})}}
    for f in make.FIGHTERS:
        c = O / f['id']
        if not c.exists(): continue
        made = json.load(open(c / 'made.json', encoding='utf8')); now = json.load(open(c / 'now.json', encoding='utf8'))
        for p in c.glob('*.json'): p.unlink()
        for m, t in made['weaponBot']['Forms'].items(): made['weaponBot']['Forms'][m] = {**FULL, **t}   # 送った版の差分が残らないように全部書く
        for n, k in SETS[f['id']].items():
            k = copy.deepcopy(k); x = edit(now, Defense=MIYAGI, **k)
            for m in made['weaponBot']['Forms']: x['weaponBot']['TechniqueWeights'].setdefault(m, 0)
            (c / f'{n}.json').write_text(json.dumps(x, ensure_ascii=False), encoding='utf8')
        (c / 'made.json').write_text(json.dumps(made, ensure_ascii=False), encoding='utf8')
