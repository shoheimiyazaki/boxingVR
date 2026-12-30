"""相手の刀を横へ払ってから、空いた真ん中へ小さく打つ技 2 つ（目標の経路だけ、体・威力は同じ）を 4 人に足す。座標は ../bokuto_styles_2026-12-29/make.py と同じ。
harai-migi = 右から左へ払って面、harai-hidari = 左から右へ払って面。払う所は、向かい合った相手の刀の先のあたり（自分の手の前、胸から頭の高さ）。"""
import importlib.util, json, pathlib
_p = pathlib.Path(__file__).resolve().parent; _s = importlib.util.spec_from_file_location('styles_make', _p.parent / 'bokuto_styles_2026-12-29' / 'make.py'); M = importlib.util.module_from_spec(_s); _s.loader.exec_module(M)
K, cut, move, cand, fighter = M.K, M.cut, M.move, M.cand, M.fighter; UP, DOWN, LEFT, RIGHT, FWDUP = M.UP, M.DOWN, M.LEFT, M.RIGHT, M.FWDUP
def migi(w): return move(f'harai-migi-{w}', cut([K(.09, (-.32, -.08, .68), -.85, .40, LEFT), K(.16, (.02, .04, .82), .45, .50, LEFT), K(.24, (.02, .56, .60), .30, 1.35, (-.2, -.2, 1)), K(.31, (-.10, .06, 1.02), -.08, .38, DOWN), K(.42, (-.05, -.35, .90), .0, -.30, DOWN)],
    [.15, .31], [(.09, .04, -.35), (.16, .08, .15), (.24, .12, .15), (.31, .42, .10), (.42, .36, .08)], [(.09, .06, .1), (.16, .05, .4), (.31, .05, .85), (.42, .08, .6)], hip=.06))
def hidari(w): return move(f'harai-hidari-{w}', cut([K(.09, (.14, -.08, .70), .85, .40, RIGHT), K(.16, (-.24, .04, .82), -.50, .50, RIGHT), K(.24, (-.22, .56, .60), -.30, 1.35, (.2, -.2, 1)), K(.31, (-.12, .06, 1.02), -.06, .38, DOWN), K(.42, (-.05, -.35, .90), .0, -.30, DOWN)],
    [.15, .31], [(.09, .04, .30), (.16, .08, -.15), (.24, .12, -.10), (.31, .42, .10), (.42, .36, .08)], [(.09, .06, .1), (.16, .05, .4), (.31, .05, .85), (.42, .08, .6)], hip=.06))
_t = _p / 'tuned.json'; M.TUNED.update(json.load(open(_t, encoding='utf8')) if _t.exists() else {})
WHO = {'ren-kazama': 'ren', 'daichi-domon': 'daichi', 'toru-nagase': 'toru', 'shun-nikaido': 'shun'}
FIGHTERS = [{**f, 'moves': [m for m in f['moves'] if not m[2]['id'].startswith('harai-migi')] + [(3, .0, migi(WHO[f['id']])), (3, .0, hidari(WHO[f['id']]))]} for f in M.FIGHTERS if f['id'] in WHO]
