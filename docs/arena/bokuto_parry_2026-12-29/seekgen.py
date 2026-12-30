"""狙う払いの経路を乱数で振って案を書く: seekgen.py <出力の親> <接頭辞> <種> <数> [親の案.json ...]。出力は親/desk・親/tower に半分ずつ。経路の値は案の JSON の "_p" に残す。"""
import json, pathlib, random, sys
from seek import K, cut, move, write, LEFT, DOWN, N, T
RANGE = {'t': (.105, .155), 'x': (-.12, .20), 'az': (.25, 1.05), 'y': (-.12, .12), 'z': (.70, .92), 'sx': (-.42, -.20), 'saz': (-1.3, -.6), 'el': (.25, .75), 'tw': (-.5, -.2),
         'men': (.29, .34), 'mz': (.60, 1.05), 'step': (.0, .45), 'Reach': (-.35, .20), 'Tempo': (1.0, 1.4), 'Lift': (-.32, -.12), 'Yaw': (-.25, .05), 'Seek': (.7, 1.0)}
BASE = {'t': .125, 'x': .02, 'az': .45, 'y': .04, 'z': .82, 'sx': -.32, 'saz': -.85, 'el': .50, 'tw': -.35, 'men': .31, 'mz': 1.02, 'step': .42, 'Reach': T['Reach'], 'Tempo': T['Tempo'], 'Lift': T['Lift'], 'Yaw': T['Yaw'], 'Seek': 1.}
def path(p):
    m = p['men']; return move(N, cut([K(.09, (p['sx'], -.08, .68), p['saz'], .40, LEFT), K(.16, (p['x'], p['y'], p['z']), p['az'], p['el'], LEFT), K(m - .07, (.02, .56, .60), .30, 1.35, (-.2, -.2, 1)), K(m, (-.10, .06, p['mz']), -.08, .38, DOWN), K(m + .11, (-.05, -.35, .90), .0, -.30, DOWN)],
        [p['t'], m], [(.09, .04, p['tw']), (.16, .08, .15), (m - .07, .12, .15), (m, p['step'], .10), (m + .11, .86 * p['step'], .08)], [(.09, .06, .1), (.16, .05, .4), (m, .05, .85), (m + .11, .08, .6)], hip=.06))
def put(d, name, p):
    write(d, name, p['Seek'], path(p), {k: p[k] for k in ('Reach', 'Tempo', 'Lift', 'Yaw')}); (d / 'params').mkdir(exist_ok=True); (d / 'params' / f'{name}.json').write_text(json.dumps(p))
if __name__ == '__main__':
    O, pre, seed, n = pathlib.Path(sys.argv[1]), sys.argv[2], int(sys.argv[3]), int(sys.argv[4]); parents = [json.load(open(x)) for x in sys.argv[5:]] or [BASE]; r = random.Random(seed); w = .22 if len(sys.argv) <= 5 else .12
    H = [O / 'desk', O / 'tower']; near = {**BASE, 'Reach': -.12, 'mz': .82, 'step': .2, 'x': .08}; parents = parents if len(sys.argv) > 5 else [BASE, near, near]
    for h in H: put(h, f'{pre}-base', BASE)
    put(H[0], f'{pre}-near', near); put(H[1], f'{pre}-near2', {**near, 'Reach': -.22, 'mz': .7, 'step': .1})
    for i in range(n):
        a, b = r.choice(parents), r.choice(parents); p = {}
        for k, (lo, hi) in RANGE.items(): p[k] = round(min(hi, max(lo, r.choice((a, b))[k] + r.gauss(0, w * (hi - lo)))), 4)
        put(H[i % 2], f'{pre}-{i:02}', p)
