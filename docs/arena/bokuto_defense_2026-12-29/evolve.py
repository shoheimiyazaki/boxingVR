"""技ごとに、差分（間合い・時計・高さ・刃の起こし・横の回し・ひねり）を世代で選ぶ。相手は構えるだけ（orgduel --still）、2 台で同時に回す。
py -3 evolve.py <作業の場所> [--gens 3] [--n 24] [--who a,b]   良かった案を積み上げて測り直し（種は毎回新しい）、最後の値を tuned.json へ書く。"""
import copy, collections, importlib, json, pathlib, random, subprocess, sys
def arg(n, d): return sys.argv[sys.argv.index(n) + 1] if n in sys.argv else d
# --table <表の .py>: 技の表（FIGHTERS・cand・fighter を持つ）。tuned.json は表の隣。既定は隣の cover.py
T = pathlib.Path(arg('--table', pathlib.Path(__file__).with_name('cover.py'))).resolve(); sys.path.insert(0, str(T.parent)); make = importlib.import_module(T.stem)
W = pathlib.Path(sys.argv[1]); W.mkdir(parents=True, exist_ok=True); G = int(arg('--gens', 3)); N = int(arg('--n', 24)); D = T.parent; RUNS = pathlib.Path('F:/vgv-media/bokuto-gonosen/runs')
S = {'Reach': (.18, -.4, .4), 'Tempo': (.13, .6, 1.4), 'Lift': (.13, -.5, .5), 'Tilt': (.13, -.5, .5), 'Yaw': (.13, -.5, .5), 'Twist': (.2, .5, 2)}
# 得意技の見せ場の的（この的の一本を 1、ほかの的を 0.4 と数える）
AIM = {'uke-men': 'MEN', 'moguri-uke-men': 'MEN', 'kasumi-uke-men': 'MEN', 'kasa-men': 'MEN', 'raiko-men': 'MEN', 'oi-men': 'MEN', 'raiko-kote': 'KOTE', 'kuruma-do': 'DO', 'waki-men': 'MEN', 'suriage-men': 'MEN', 'moguri-do': 'DO', 'shita-tsuki': 'TSUKI', 'kasumi-tsuki': 'TSUKI', 'tsuki-men': 'MEN', 'kasumi-men': 'MEN', 'harai-men': 'MEN', 'juji-men': 'MEN', 'nito-renda': 'MEN'}
DESK = arg('--desk', 'ren-kazama').split(','); sf = W / 'state.json'; state = json.load(open(sf, encoding='utf8')) if sf.exists() else {}
ONLY = [x for x in arg('--moves', '').split(',') if x]
who = [f for f in make.FIGHTERS if f['id'] in arg('--who', ','.join(f['id'] for f in make.FIGHTERS)).split(',')]
# 突きは一本がまれなので、喉・あごに軸 40° 以内・3 m/s 以上で触れた分（near）も 0.3 と数える（選ぶ手がかりだけ。採否は一本で決める）
def score(e, m): return (.3 * e.get('near', 0) + sum(v * (1 if k == AIM.get(m, 'MEN' if m.startswith('harai') else k) else .4) for k, v in e['pts'].items() if k != 'HANSOKU')) / (e['n'] + 8)
def rank(m): return sorted(state[m], key=lambda e: -score(e, m))
def seed(): return 400000 + 1000 * len([1 for _ in W.glob('g*')])
for g in range(G):
    sd = seed(); rnd = random.Random(sd); cur = {}
    for f in who:
        c = W / f'g{sd}' / f['id']; c.mkdir(parents=True); b = make.cand(make.fighter(f, 0))
        for mv in b['flows']:
            m = mv['id']
            if ONLY and m not in ONLY: continue
            base = {'Reach': 0, 'Lift': 0, 'Tilt': 0, 'Yaw': 0, 'Follow': 1, 'Tempo': 1, 'Twist': 1, **b['weaponBot']['Forms'][m]}
            pool = state.setdefault(m, [{'p': base, 'n': 0, 'pts': {}}]); elite = [e for e in rank(m)[:max(1, N // 4)] if e['n'] < 160]; todo = list(elite)
            while len(todo) < N:
                q = dict(rnd.choice(rank(m)[:4])['p']); k = 1.3 if len(pool) < 5 else rnd.choice([.4, .9])
                for a, (s, lo, hi) in S.items(): q[a] = round(min(hi, max(lo, q[a] + rnd.gauss(0, s * k))), 3)
                e = {'p': q, 'n': 0, 'pts': {}}; pool.append(e); todo.append(e)
            for i, e in enumerate(todo):
                x = copy.deepcopy(b); w = x['weaponBot']; w['TechniqueWeights'] = {t: int(t == m) for t in w['TechniqueWeights']}; w['Forms'][m] = e['p']
                (c / f'{m}_{i:02}.json').write_text(json.dumps(x), encoding='utf8'); cur[f['id'], m, f'{m}_{i:02}'] = e
    def go(host, ids, workers): return [subprocess.Popen(['bash', '-c', ' ; '.join(f'py -3 docs/arena/bokuto_styles_2026-12-29/run.py run {(W / f"g{sd}" / i).as_posix()} gv{sd}-{i} --host {host} --workers {workers} --bin {arg('--bin', 'bin-def')} --still --who {i} --opp dongwook-park,emiliano-villegas,haruki-miyagi --bouts 1 --seed {sd}' for i in ids) + ' ; true'], stdout=subprocess.DEVNULL)] if ids else []
    ids = [f['id'] for f in who]; a = [] if '--tower' in sys.argv else [i for i in ids if i in DESK] or ids[:1]
    for p in go('desktop071', a, 15) + go('tower32', [i for i in ids if i not in a], 28): p.wait()
    for i in ids:
        for l in open(RUNS / f'gv{sd}-{i}.jsonl', encoding='utf8'):
            r = json.loads(l); m = r['cand'].rsplit('_', 1)[0]; e = cur[i, m, r['cand']]
            for t in r['techs']:
                if t['me'] and t['name'] == m:
                    e['n'] += 1
                    h = t.get('hit')
                    if AIM.get(m) == 'TSUKI' and h and not t.get('point') and h['zone'] in ('Neck', 'Chin') and h['axis'] <= 40 and h['speed'] >= 3: e['near'] = e.get('near', 0) + 1
                    if t.get('point'): e['pts'][t['point']] = e['pts'].get(t['point'], 0) + 1
    state.update({m: [e for e in rank(m) if e['n']][:12] for m in state}); sf.write_text(json.dumps(state), encoding='utf8')
    print('== 世代', sd, flush=True)
    for f in who:
        for mv in f['moves']:
            m = mv[2]['id']; (not ONLY or m in ONLY) and print(' ', m.ljust(14), ' | '.join(f"{score(e, m):.2f} {e['pts']}+{e.get('near', 0)}/{e['n']}" for e in rank(m)[:3]), flush=True)
tf = D / 'tuned.json'; t = json.load(open(tf, encoding='utf8')) if tf.exists() else {}; t.update({m: rank(m)[0]['p'] for f in who for m in [x[2]['id'] for x in f['moves']] if not ONLY or m in ONLY})
(D / 'tuned.json').write_text(json.dumps(t, indent=1) + '\n', encoding='utf8')
