"""技 1 つだけを出す案を、間合い（Reach）× 時計（Tempo）で並べる。 py -3 sweep.py <出力> [--reach a,b] [--tempo a,b] [--who id]"""
import copy, json, pathlib, sys, make
def arg(n, d): return sys.argv[sys.argv.index(n) + 1] if n in sys.argv else d
out = pathlib.Path(sys.argv[1]); R = [float(x) for x in arg('--reach', '-0.4,-0.25,-0.1,0.05,0.2,0.35').split(',')]; T = [float(x) for x in arg('--tempo', '0.75,1').split(',')]
for f in make.FIGHTERS:
    if arg('--who', f['id']) != f['id']: continue
    c = out / f['id']; c.mkdir(parents=True, exist_ok=True); b = make.cand(make.fighter(f, 0))
    for m in b['flows']:
        for r in R:
            for t in T:
                x = copy.deepcopy(b); w = x['weaponBot']; w['TechniqueWeights'] = {k: (1 if k == m['id'] else 0) for k in w['TechniqueWeights']}
                w['Forms'][m['id']].update(Reach=r, Tempo=t); (c / f"{m['id']}_{r}_{t}.json").write_text(json.dumps(x), encoding='utf8')
