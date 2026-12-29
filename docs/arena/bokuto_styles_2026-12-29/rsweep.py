"""技 1 つだけを出す案を、差分（間合い・時計・高さ・刃の起こし・横の回し）の乱数で並べる。今の tuned.json の値のまわりから。
py -3 rsweep.py <出力> [--n 24] [--seed 1] [--spread 1] [--who id] [--moves a,b]"""
import copy, json, pathlib, random, sys, make
def arg(n, d): return sys.argv[sys.argv.index(n) + 1] if n in sys.argv else d
out = pathlib.Path(sys.argv[1]); n = int(arg('--n', 24)); k = float(arg('--spread', 1)); rnd = random.Random(int(arg('--seed', 1)))
S = {'Reach': (.25, -.6, .6), 'Tempo': (.15, .6, 1.4), 'Lift': (.15, -.5, .5), 'Tilt': (.15, -.5, .5), 'Yaw': (.15, -.5, .5), 'Twist': (.25, .5, 2)}
for f in make.FIGHTERS:
    if arg('--who', f['id']) != f['id']: continue
    c = out / f['id']; c.mkdir(parents=True, exist_ok=True); b = make.cand(make.fighter(f, 0))
    for m in b['flows']:
        if m['id'] not in arg('--moves', m['id']).split(','): continue
        for i in range(n):
            x = copy.deepcopy(b); w = x['weaponBot']; w['TechniqueWeights'] = {t: (1 if t == m['id'] else 0) for t in w['TechniqueWeights']}; t = w['Forms'][m['id']]
            if i: t.update({q: round(min(hi, max(lo, t.get(q, 1 if q in ('Tempo', 'Twist') else 0) + rnd.gauss(0, s * k))), 3) for q, (s, lo, hi) in S.items()})
            (c / f"{m['id']}_{i:02}.json").write_text(json.dumps(x), encoding='utf8')
