"""相手の刀を狙う払い面の案を書く（土門）: seek.py <出力>。old = 今の払い、wide = 横へ大きく払い抜く形、sNN = 刀を狙う割合（Seek、×0.1）。"""
import json, pathlib, sys, harai
from harai import K, cut, move, LEFT, DOWN
N = 'harai-migi-daichi'
def wide(x=.14, t=.125): return move(N, cut([K(.08, (-.34, -.06, .68), -.90, .40, LEFT), K(.17, (x, .02, .80), .85, .45, LEFT), K(.25, (.06, .56, .60), .35, 1.35, (-.2, -.2, 1)), K(.32, (-.10, .06, 1.02), -.08, .38, DOWN), K(.43, (-.05, -.35, .90), .0, -.30, DOWN)],
    [t, .32], [(.08, .04, -.40), (.17, .08, .20), (.25, .12, .15), (.32, .42, .10), (.43, .36, .08)], [(.08, .06, .1), (.17, .05, .4), (.32, .05, .85), (.43, .08, .6)], hip=.06))
T = {'Reach': .139, 'Lift': -.243, 'Tilt': .255, 'Yaw': -.105, 'Follow': 1, 'Tempo': 1.153, 'Twist': .769}   # 狙う前の払い面の差分（今の tuned.json は狙う形）
def old(t=.15, x=.02, az=.45):
    """今の経路。t = 刀に当てる型の時刻（払いの途中ほど手が速い）、x・az = 払い終わりの手の横と刀の向き。"""
    return move(N, cut([K(.09, (-.32, -.08, .68), -.85, .40, LEFT), K(.16, (x, .04, .82), az, .50, LEFT), K(.24, (.02, .56, .60), .30, 1.35, (-.2, -.2, 1)), K(.31, (-.10, .06, 1.02), -.08, .38, DOWN), K(.42, (-.05, -.35, .90), .0, -.30, DOWN)],
        [t, .31], [(.09, .04, -.35), (.16, .08, .15), (.24, .12, .15), (.31, .42, .10), (.42, .36, .08)], [(.09, .06, .1), (.16, .05, .4), (.31, .05, .85), (.42, .08, .6)], hip=.06))
def write(d, name, seek, m=None, form=None):
    x = {'weaponBot': {'Forms': {N: {**T, **(form or {}), 'Seek': seek}}}}
    if m: x['flows'] = [m]
    d.mkdir(parents=True, exist_ok=True); (d / f'{name}.json').write_text(json.dumps(x), encoding='utf8')
if __name__ == '__main__':
    O = pathlib.Path(sys.argv[1])
    for s in (0, 5, 10): write(O, f'old-s{s:02}', s / 10)
    write(O, 'mid-s10', 1, old(.125)); write(O, 'wide-s10', 1, wide()); write(O, 'cross-s10', 1, old(.125, .10, .85))
