"""二宮 航の戦い方の案を書く: junte_edu.py <出力>。made = 作ったまま、ほかは evolve.py で選んだ技の差分（tuned.json）を入れた物。
選び（使う相手 8 人）→ 確かめ（使っていない 12 人・別の種）で、read.py の一本差を同じ相手・同じ種の対で比べる。"""
import copy, json, pathlib, subprocess, sys, make
O = pathlib.Path(sys.argv[1]) / 'wataru-ninomiya'; O.mkdir(parents=True, exist_ok=True)
FIRST = 'c617daa30:games/MiniRing.Arena/Ranking/fighters/wataru-ninomiya.json'
READ = {'KnowForms': True, 'SeePoint': True, 'Track': True, 'Opening': .3}   # 宮城の読む守り
f = next(x for x in make.FIGHTERS if x['id'] == 'wataru-ninomiya')
now = make.cand(make.fighter(f, 0)); made = make.cand(json.loads(subprocess.run(['git', 'show', FIRST], capture_output=True, check=True).stdout.decode('utf8')))
def edit(defense=None, away=None, weights=None, **k):
    x = copy.deepcopy(now); w = x['weaponBot']; w['Defense'].update(defense or {}); w['HitAndAway'].update(away or {}); w['TechniqueWeights'].update(weights or {}); w.update(k); return x
V = {'made': made, 'now': now, 'read': edit(READ)}
for m in (0, .5, .75): V[f'm{int(m * 100):02}'] = edit(READ, {'Margin': m})
V['wait'] = edit(READ, {'Patience': 3, 'Debana': True})
V['m50-wait'] = edit(READ, {'Margin': .5, 'Patience': 3, 'Debana': True})
for i in ('osae-men', 'sayu-men', 'sen-kote'): V['more-' + i] = edit(READ, weights={i: 10})
for n in (sys.argv[2].split(',') if len(sys.argv) > 2 else V): (O / f'{n}.json').write_text(json.dumps(V[n], ensure_ascii=False), encoding='utf8')
print(len(V))
