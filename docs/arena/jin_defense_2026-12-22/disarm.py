"""刀を失った瞬間に何があったか（直前 0.35 s に入った打ちの部位・自分の技・守り）。py -3 disarm.py <場所> [選手]"""
import collections, glob, json, os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom')); import swinggeom
from concurrent.futures import ProcessPoolExecutor
sys.stdout.reconfigure(encoding='utf-8')


def one(a):
    p, who = a; m, F, _ = swinggeom.load(p); i = [m['red'], m['blue']].index(who); last = None; end = F[-1]['t']; prev = None
    for fr in F:
        f = fr['f'][i]
        if f['con'] <= 0: break
        if f['w'] is None and prev is not None: last = prev; break
        if f['w'] is not None: arm = {q['s']: q['d'] for q in f['parts'] if q['k'] == 'Forearm'}; prev = (fr['t'], f['tech'], f['con'], f['down'], any(arm.values()))
    S = [json.loads(x) for x in open(p.replace('.geom.', '.survey.'), encoding='utf-8')]; S = [s for s in S if s.get('kind') != 'bout' and s['side'] == 1 - i]
    if not last: return p, end, None
    t = last[0]; near = [s for s in S if s['part'] and t - 0.35 <= s['t'] <= t + 0.05]
    return p, end, dict(t=t, tech=last[1], con=last[2], down=last[3], off=last[4], parts=[s['part'] for s in near], touch=any(t - 0.2 <= s['t'] <= t + 0.05 and s['touch'] == '刃' for s in S), foe=m['red'] if i else m['blue'])


if __name__ == '__main__':
    who = sys.argv[2] if len(sys.argv) > 2 else 'jin'
    with ProcessPoolExecutor(6) as e: R = list(e.map(one, [(p, who) for p in [g.replace('.survey.', '.geom.') for g in glob.glob(sys.argv[1] + '/*.survey.jsonl')]]))
    X = [r[2] for r in R if r[2]]; print(f'{len(R)} 試合、刀を失った {len(X)}、中央値 {sorted(x["t"] for x in X)[len(X) // 2]:.1f} s、技の最中 {sum(bool(x["tech"]) for x in X)}、倒れていた {sum(bool(x["down"]) for x in X)}、腕が落ちていた {sum(x["off"] for x in X)}、意識 0.3 未満 {sum(x["con"] < .3 for x in X)}')
    for r in sorted(R):
        x = r[2]
        if x and not x['parts']: print(os.path.basename(r[0])[:-12], x['t'], x['tech'] or '-', '腕が落ちた' if x['off'] else '', '刃どうし' if x['touch'] else '')
    print('直前に入った部位', collections.Counter('+'.join(sorted(set(x['parts']))) or ('刃どうしだけ' if x['touch'] else '何も無し') for x in X).most_common(12)); print('相手', collections.Counter(x['foe'] for x in X))
