"""構えの違う撲刀の選手 5 人（上段・脇構え・下段・霞・二刀）のファイルを、構えと技の鍵の表から書く。
    py -3 docs/arena/bokuto_styles_2026-12-29/make.py [--out フォルダ]
手の位置は肩の真ん中から、腕の長さ = 1（+X 左・+Y 上・+Z 前）。刀の向きは (方位角, 仰角) [rad]、刃は打つ向き (x, y, z)。
技の鍵はラボの枠 [m] に直して書く（FlowForms: 肩の高さ 0.07、腕の長さ 0.581）。"""
import json, math, pathlib, sys, copy
ROOT = pathlib.Path(__file__).resolve().parents[3]; F = ROOT / 'games/MiniRing.Arena/Ranking/fighters'
OUT = pathlib.Path(sys.argv[sys.argv.index('--out') + 1]) if '--out' in sys.argv else F
ARM, SH, PI = 0.581, 0.07, math.pi
def v(a): return {k: round(x, 5) for k, x in zip('xyz', a)}
def norm(a): n = math.sqrt(sum(x * x for x in a)); return [x / n for x in a]
def K(t, p, az, el, edge):
    b = [math.sin(az) * math.cos(el), math.sin(el), math.cos(az) * math.cos(el)]; d = sum(x * y for x, y in zip(b, edge))
    return {'time': t, 'fist': v((p[0] * ARM, p[1] * ARM + SH, p[2] * ARM)), 'axis': v(b), 'side': v(norm([e - d * x for e, x in zip(edge, b)]))}
def cut(hand, strike, torso, legs, left=None, hip=0.0):
    end = hand[-1]['time']; s = strike if isinstance(strike, list) else [strike]
    c = {'hand': hand, 'torso': [dict(time=t, lean=l, twist=w) for t, l, w in torso], 'hip': [{'time': s[-1], 'hip': hip}],
         'legs': [dict(time=t, drop=d, shift=h) for t, d, h in legs], 'strikes': s}
    if left: c['left'] = left
    assert all(k['time'] <= end for k in c['torso'] + c['legs'] + (left or []))
    return c
def move(i, *cuts, gaps=None): return {'id': i, 'kind': 'flow', 'cuts': list(cuts), 'gaps': gaps if gaps is not None else [0.06] * (len(cuts) - 1)}
def pose(x, y, z, az, el, roll=0.0): return dict(X=x, Y=y, Z=z, Azimuth=az, Elevation=el, Roll=roll, RollWeight=1)
DOWN, LEFT, RIGHT, UP = (0, -1, .3), (1, 0, .3), (-1, 0, .3), (0, 1, .3)
FWDUP = (0, .7, .7)
# 教科書の技はほとんど出さず、自分の構えの技で戦う
TEXT = ['flow-men', 'flow-kesa', 'flow-gyaku-kesa', 'flow-do', 'flow-gyaku-do', 'flow-kote', 'flow-tsuki', 'flow-tsubame', 'flow-kirikaeshi', 'flow-men-tsuki', 'flow-kesa-gyaku-kesa', 'flow-men-do', 'flow-kote-men', 'flow-do-gyaku-do', 'flow-men-do-tsuki', 'flow-kesa-gyaku-kesa-men', 'flow-tsuki-gyaku-kesa', 'flow-tsuka-ate', 'flow-oshi-giri', 'flow-hiki-do', 'flow-mae-geri', 'flow-katate-tsuki', 'flow-kubi-giri', 'katana-damashi', 'katana-ma', 'katana-nidan', 'katana-sune-men', 'katana-x']
FIGHTERS = [
 dict(id='tsuyoshi-iwaki', name='岩城 剛', reading='イワキ ツヨシ', hud='ツヨシ', age=34, tagline='上段の構え。癖「一振り入魂」振った後に長く休む。そこを攻めろ・得意技「雷落とし」',
  skin=(.70, .52, .38), hair=(.07, .07, .08), style='Bald', hairPart='hair.3', beard='beard.2', jaw=1.12, faceWidth=1.10, noseWidth=1.12, height=1.075, arms=1.02, legs=1.01, muscle=1.42, textbook='slugger',
  stance=dict(Pose=pose(-.05, .74, .42, PI, .85, PI), Turn=.1), base={'Rest': 1.4, 'HitAndAway': {'Patience': 2.0, 'Margin': 0}},
  moves=[
   (5, .0, move('raiko-men', cut([K(.09, (-.05, .85, .30), PI, .70, FWDUP), K(.17, (-.08, .62, .72), 0, 1.35, (0, -.2, 1)), K(.24, (-.12, .06, 1.02), -.10, .38, DOWN), K(.36, (-.08, -.35, .92), -.05, -.30, DOWN)],
      .24, [(.09, -.12, 0), (.24, .50, .10), (.36, .42, .06)], [(.09, .0, -.3), (.24, .06, .75), (.36, .10, .6)]))),
   (3, .1, move('raiko-kote', cut([K(.08, (-.05, .80, .34), PI, .75, FWDUP), K(.16, (.02, .50, .78), .10, 1.30, (.1, -.2, 1)), K(.22, (.10, -.12, .98), .20, .18, DOWN), K(.32, (.10, -.30, .92), .20, -.10, DOWN)],
      .22, [(.08, -.06, 0), (.22, .30, 0), (.32, .26, 0)], [(.08, 0, -.2), (.22, .06, .6), (.32, .06, .5)]))),
   (2, .15, move('oi-men', cut([K(.08, (-.05, .82, .34), PI, .75, FWDUP), K(.22, (-.10, .10, 1.0), -.08, .40, DOWN), K(.28, (-.08, -.02, .95), -.05, .25, DOWN)],
      .22, [(.08, -.08, 0), (.22, .35, .08), (.28, .32, .06)], [(.08, 0, -.2), (.22, .04, .6), (.28, .04, .6)]),
      cut([K(.10, (-.05, .82, .40), PI, .75, FWDUP), K(.25, (-.12, .06, 1.02), -.10, .38, DOWN), K(.36, (-.08, -.35, .92), -.05, -.30, DOWN)],
      .25, [(.10, .0, 0), (.25, .50, .10), (.36, .42, .06)], [(.10, .02, .3), (.25, .06, .8), (.36, .08, .6)]))),
  ]),
 dict(id='ren-kazama', name='風間 蓮', reading='カザマ レン', hud='レン', age=24, tagline='脇構え。癖「回り込み」横へ回り続ける。行く先へ振れ・得意技「車斬り」',
  skin=(.80, .64, .50), hair=(.32, .20, .12), style='Full', hairPart='hair.7', beard=None, jaw=.90, faceWidth=.95, noseWidth=.90, height=1.02, arms=1.05, legs=1.06, muscle=.90, textbook='outboxer',
  stance=dict(Pose=pose(-.42, -.72, .12, -2.75, -.40, 0), Turn=-.55, Sink=.08), base={'Rest': 0.35, 'HitAndAway': {'Patience': 0.8, 'Margin': 0.5, 'Circle': 1}},
  moves=[
   (5, .0, move('kuruma-do', cut([K(.08, (-.55, -.45, .10), -2.5, -.15, RIGHT), K(.17, (-.38, -.28, .66), -1.35, .0, (.3, 0, 1)), K(.24, (.02, -.30, .96), -.05, -.05, LEFT), K(.36, (.48, -.22, .62), 1.35, .05, (.4, 0, -1))],
      .24, [(.08, .06, -.65), (.24, .16, .30), (.36, .14, .45)], [(.08, .08, -.3), (.24, .12, .7), (.36, .10, .5)], hip=.15))),
   (3, .05, move('waki-men', cut([K(.10, (-.42, .30, .05), -2.8, .30, (-.3, .9, .3)), K(.18, (-.25, .66, .55), -1.2, 1.25, (.4, 0, 1)), K(.26, (-.12, .06, 1.02), -.08, .36, DOWN), K(.37, (.05, -.35, .88), .15, -.30, DOWN)],
      .26, [(.10, -.02, -.55), (.26, .42, .22), (.37, .36, .25)], [(.10, .02, -.3), (.26, .05, .7), (.37, .08, .5)], hip=.10))),
   (3, .1, move('gyaku-kesa', cut([K(.09, (-.50, -.62, .20), -2.3, -.35, (-.2, -1, .2)), K(.19, (-.28, -.35, .74), -.90, -.15, (.6, .4, .7)), K(.26, (-.02, -.02, .98), .0, .25, (.8, .6, 0)), K(.37, (.25, .45, .72), .75, 1.05, (.4, .6, -.5))],
      .26, [(.09, .06, -.6), (.26, .12, .25), (.37, -.02, .35)], [(.09, .08, -.2), (.26, .04, .9), (.37, 0, .7)], hip=.10))),
  ]),
 dict(id='daichi-domon', name='土門 大地', reading='ドモン ダイチ', hud='ダイチ', age=28, tagline='下段の構え。癖「懐好き」近くへもぐる。近づく前に止めろ・得意技「払い面」',
  skin=(.66, .47, .33), hair=(.09, .08, .08), style='Crop', hairPart='hair.1', beard='beard.1', jaw=1.10, faceWidth=1.14, noseWidth=1.15, height=.935, arms=.98, legs=.95, muscle=1.32, textbook='boxer',
  stance=dict(Pose=pose(-.08, -.58, .56, .02, -.70, 0), Sink=.26, Turn=.05), base={'Rest': 0.35, 'HitAndAway': {'Patience': 0.5, 'Margin': -0.3}},
  moves=[
   (8, .0, move('suriage-men', cut([K(.09, (-.10, .02, .78), .10, .55, (.2, .6, -.5)), K(.17, (-.06, .74, .52), PI, 1.15, FWDUP), K(.26, (-.12, .10, 1.02), -.10, .42, DOWN), K(.37, (-.08, -.40, .90), -.05, -.45, DOWN)],
      .26, [(.09, -.02, -.1), (.17, -.12, 0), (.26, .45, .10), (.37, .40, .06)], [(.09, .10, .2), (.17, .0, .3), (.26, .04, .8), (.37, .14, .6)]))),
   (1, .1, move('shita-tsuki', cut([K(.11, (-.10, -.18, .44), -.13, .26, DOWN), K(.25, (-.07, -.04, .97), -.18, .24, DOWN), K(.34, (-.07, -.04, .97), -.18, .24, DOWN), K(.44, (-.08, -.30, .60), .0, -.10, DOWN)],
      .25, [(.11, .06, -.08), (.25, .14, .02), (.34, .10, .02), (.44, .08, .05)], [(.09, .16, .2), (.25, .06, 1.5), (.34, .06, 1.5), (.44, .10, 1.2)]))),
   (2, .05, move('moguri-do', cut([K(.09, (-.42, -.42, .22), -2.0, -.10, RIGHT), K(.17, (-.32, -.30, .68), -1.2, .0, (.3, 0, 1)), K(.24, (.02, -.26, .98), -.05, .05, LEFT), K(.36, (.46, -.20, .62), 1.30, .10, (.4, 0, -1))],
      .24, [(.09, .12, -.50), (.24, .22, .28), (.36, .18, .42)], [(.09, .22, -.2), (.24, .20, .9), (.36, .18, .7)], hip=.15))),
   # 相手の刀を右から左へ払い、空いた真ん中へ面（docs/arena/bokuto_parry_2026-12-29）
   (11, .0, move('harai-migi-daichi', cut([K(.09, (-0.2915, -.08, .68), -0.8318, .40, LEFT), K(.16, (0.0294, 0.0707, 0.7648), 0.6891, 0.3829, LEFT), K(.3192 - .07, (.02, .56, .60), .30, 1.35, (-.2, -.2, 1)), K(0.3192, (-.10, .06, 0.7735), -.08, .38, DOWN), K(.3192 + .11, (-.05, -.35, .90), .0, -.30, DOWN)],
      [0.1134, 0.3192], [(.09, .04, -0.4437), (.16, .08, .15), (.3192 - .07, .12, .15), (0.3192, 0.3081, .10), (.3192 + .11, .86 * .3081, .08)], [(.09, .06, .1), (.16, .05, .4), (0.3192, .05, .85), (.3192 + .11, .08, .6)], hip=.06))),
  ]),
 dict(id='toru-nagase', name='長瀬 透', reading='ナガセ トオル', hud='トオル', age=27, tagline='霞の構え。癖「遠間」遠くに立ちたがる。ロープへ追い込め・得意技「突き面」',
  skin=(.84, .69, .56), hair=(.62, .60, .60), style='Full', hairPart='hair.5', beard=None, jaw=.94, faceWidth=.92, noseWidth=.90, height=1.08, arms=1.09, legs=1.07, muscle=.95, textbook='outboxer',
  stance=dict(Pose=pose(-.36, .24, .66, .16, -.05, 2.3), Turn=-.35), base={'Rest': 0.4, 'HitAndAway': {'Patience': 0.8, 'Margin': 0.4}},
  moves=[
   (.5, .0, move('kasumi-tsuki', cut([K(.12, (-.12, .02, .48), -.13, .09, UP), K(.26, (-.07, .06, .98), -.18, .09, UP), K(.35, (-.07, .06, .98), -.18, .09, UP), K(.45, (-.24, .14, .62), .12, .04, UP)],
      .26, [(.12, .02, -.15), (.26, .14, .0), (.35, .10, .0), (.45, .05, -.1)], [(.10, .04, .2), (.26, .08, 1.5), (.35, .08, 1.5), (.45, .03, 1.2)], hip=.10))),
   (10, .0, move('tsuki-men', cut([K(.10, (-.12, .02, .48), -.13, .09, UP), K(.21, (-.07, .06, .92), -.17, .09, UP), K(.25, (-.08, .10, .86), -.15, .20, UP)],
      .21, [(.10, .02, -.12), (.21, .10, .0), (.25, .06, -.05)], [(.08, .04, .2), (.21, .06, .55), (.25, .05, .55)]),
      cut([K(.09, (-.10, .68, .50), PI, 1.15, FWDUP), K(.21, (-.12, .06, 1.02), -.08, .38, DOWN), K(.32, (-.08, -.35, .92), -.05, -.30, DOWN)],
      .21, [(.09, -.06, 0), (.21, .44, .10), (.32, .38, .06)], [(.09, .0, .4), (.21, .05, .9), (.32, .08, .7)]), gaps=[.04])),
   (1, .05, move('kasumi-men', cut([K(.09, (-.30, .62, .30), -2.4, .70, (-.5, .7, .5)), K(.17, (-.22, .55, .72), -.7, 1.1, (.4, -.2, 1)), K(.24, (-.12, .08, 1.03), -.05, .38, (.35, -1, .3)), K(.35, (.05, -.32, .90), .15, -.30, DOWN)],
      .24, [(.09, -.04, -.4), (.24, .40, .22), (.35, .34, .18)], [(.09, .0, -.2), (.24, .05, .75), (.35, .06, .5)], hip=.08))),
  ]),
 dict(id='shun-nikaido', name='二階堂 隼', reading='ニカイドウ シュン', hud='シュン', age=25, two=True, tagline='二刀流。癖「受け太刀」何でも受ける。だまし技と二の太刀で崩せ・得意技「払い面」',
  skin=(.76, .58, .44), hair=(.55, .16, .12), style='Mohawk', hairPart='hair.4', beard=None, jaw=1.0, faceWidth=1.0, noseWidth=1.0, height=.99, arms=1.03, legs=1.02, muscle=1.12, textbook='swarmer',
  stance=dict(Pose=pose(-.30, .50, .42, .15, 1.15, 0), Left=pose(.22, -.10, .78, -.22, .35, 0), Turn=.12), base={'Rest': 0.4, 'HitAndAway': {'Patience': 0.6, 'Margin': 0.5}},
  moves=[
   (4, .0, move('harai-men', cut([K(.10, (-.30, .72, .30), -2.9, .95, FWDUP), K(.17, (-.22, .52, .72), -.3, 1.1, (0, -.2, 1)), K(.24, (-.12, .06, 1.04), .05, .32, DOWN), K(.35, (-.02, -.40, .86), .15, -.40, DOWN)],
      .24, [(.10, -.02, -.20), (.24, .34, .42), (.35, .30, .35)], [(.10, .02, -.1), (.24, .05, .8), (.35, .08, .5)],
      left=[K(.05, (.36, .0, .72), .55, .50, RIGHT), K(.13, (-.02, -.10, .82), -.75, .35, RIGHT), K(.24, (.10, -.35, .50), -.60, .20, RIGHT), K(.35, (.20, -.20, .60), -.30, .30, DOWN)]))),
   (3, .05, move('juji-men', cut([K(.10, (-.10, .42, .66), .55, .75, DOWN), K(.17, (-.28, .72, .35), -2.9, 1.0, FWDUP), K(.28, (-.12, .06, 1.04), .05, .32, DOWN), K(.39, (.05, -.40, .84), .25, -.40, DOWN)],
      .28, [(.10, .04, 0), (.17, -.04, -.20), (.28, .36, .42), (.39, .30, .35)], [(.10, .08, .0), (.17, .03, .2), (.28, .05, .8), (.39, .08, .5)],
      left=[K(.10, (.10, .42, .70), -.55, .75, DOWN), K(.17, (.05, .30, .80), -.80, .40, DOWN), K(.28, (.18, -.25, .55), -.40, .30, DOWN), K(.39, (.20, -.20, .60), -.30, .30, DOWN)]))),
   (3, -.15, move('nito-renda', cut([K(.07, (-.34, .55, .28), -2.6, .95, FWDUP), K(.15, (-.36, .50, .30), -2.5, 1.0, FWDUP), K(.22, (-.25, .48, .72), -.5, 1.1, (0, -.2, 1)), K(.28, (-.08, -.10, 1.02), .10, .15, DOWN), K(.36, (.02, -.40, .84), .20, -.35, DOWN)],
      [.14, .28], [(.05, .0, .25), (.14, .20, -.45), (.28, .30, .45), (.36, .26, .35)], [(.05, 0, -.1), (.14, .04, .5), (.28, .05, .8), (.36, .06, .5)],
      left=[K(.06, (.18, .50, .48), .10, 1.45, (0, -.1, 1)), K(.14, (.04, .08, 1.03), -.08, .30, DOWN), K(.22, (.14, -.20, .70), -.25, .20, DOWN), K(.36, (.20, -.18, .66), -.22, .30, DOWN)]))),
  ]),
]
import junte
FIGHTERS.append(junte.fighter(K, cut, move, pose, DOWN, LEFT, RIGHT, FWDUP))
TUNED = json.load(open(pathlib.Path(__file__).with_name('tuned.json'), encoding='utf8')) if pathlib.Path(__file__).with_name('tuned.json').exists() else {}
def tune(name, reach): return {'Reach': reach, 'Lift': 0, 'Tilt': 0, 'Yaw': 0, 'Follow': 1, **TUNED.get(name, {})}   # 掃引で決めた差分（tuned.json）
TRAINED = {
 "tsuyoshi-iwaki": "作ったまま。技の間合いと守りを選び直した 2 案は、使っていない 12 人ずつの確かめで一本差が上がらず、採らなかった",
 "ren-kazama": "技の間合い・間の広さ・守りを選んだ。使っていない 12 人 × 8 試合で、作ったままに対して一本差 +0.71（95 % 区間 +0.40〜+1.02）、勝率 9 → 31 %",
 "daichi-domon": "切り上げ小手を潜り胴に替え、擦り上げ面を中心にした。使っていない 12 人 × 24 試合で一本差 +0.23（97.5 % 区間 +0.03〜+0.44）、勝率は 44 → 42 % で変わらず。その後、相手の刀を払って打つ払い面を足した。使っていない 12 人 × 24 試合で一本差 +0.61（95 % 区間 +0.39〜+0.83）、勝率 36 → 55 %。さらに、払い面を近い間合いから相手の刀を狙って払う形（Seek）に替えた。別の 12 人 × 24 試合で、相手の刀をはじけた割合 3 → 7 %、一本差 +0.16（95 % 区間 −0.07〜+0.40）、勝率 50 → 57 %",
 "toru-nagase": "二段突きを突き面に替えて中心にした。使っていない 12 人 × 8 試合で一本差 +0.92（+0.57〜+1.26）、勝率 4 → 33 %",
 "wataru-ninomiya": "技の間合い・時計・ひねりと間の広さを選んだ。使っていない 12 人 × 8 試合で一本差 +1.90（95 % 区間 +1.51〜+2.26）、勝率 22 → 76 %",
 "shun-nikaido": "技の間合い・間の広さ・守りを選んだ。使っていない 12 人 × 8 試合で一本差 +0.76（+0.38〜+1.16）、勝率 26 → 46 %"
}
def fighter(f, order):
    d = json.load(open(F / 'ryo-nishikawa.json', encoding='utf8')); d = copy.deepcopy(d)
    two = f.get('two'); look = d['look']; face = d['face']
    d.update(format=3 if two else 1, id=f['id'], order=order, name=f['name'], reading=f['reading'], hudName=f['hud'], tagline='木刀の使い手。' + f['tagline'], textbook=f['textbook'])
    vals = {k: f[k] for k in ('jaw', 'faceWidth', 'noseWidth')}
    look.update(skin=list(f['skin']), hair=list(f['hair']), hairstyle=f['style'], beard=bool(f['beard'])); look['parts'].update(vals); face['values'].update(vals)
    face.update(skin=list(f['skin']), hair=list(f['hair'])); face['parts']['hair'] = {f['hairPart']: 1}; face['parts']['beard'] = {f['beard']: 1} if f['beard'] else {}
    d['body'] = {'build': {k: f[k] for k in ('height', 'arms', 'legs', 'muscle')}, 'wear': 'none', 'weapon': 'catalog:bokken', **({'oneHanded': True, 'offWeapon': 'catalog:bokken-kodachi'} if two else {})}
    text = TEXT
    d['education']['weaponBot'] = {**f['base'], 'MovesFromStance': True,
        'TechniqueWeights': {**{m['id']: w for w, _, m in f['moves']}, **{t: .05 for t in text}},
        'Forms': {m['id']: tune(m['id'], r) for _, r, m in f['moves']},
        'Stance': f['stance'], 'Defense': {'CounterEvaded': True, 'CounterRelease': True, 'CounterByArrival': True, 'HoldTime': .2, 'Preempt': 0, **({} if f['id'] == 'tsuyoshi-iwaki' else {'KnowForms': True, 'SeePoint': True, 'Track': True, 'Opening': .3}), **({'BlockShare': 1} if two else {})}}
    d['moves'] = [m for _, _, m in f['moves']]
    d['record'] = [{'kind': 'made', 'league': 'vkf', 'age': f['age'], 'note': '構えの違う撲刀の選手として、体・構え・技を docs/arena/bokuto_styles_2026-12-29/make.py で作った'}, {'kind': 'education', 'date': f.get('trained', '2026-12-29'), 'physicsVersion': f.get('versions', (180, 141))[0], 'logicVersion': f.get('versions', (180, 141))[1], 'note': TRAINED[f['id']]}]
    return d
def cand(d): return {'weaponBot': d['education']['weaponBot'], 'flows': d['moves']}
if __name__ == '__main__':
    if '--cands' in sys.argv:   # orgduel の案（now.json）として書く。ビルドし直さずに技を試す
        for f in FIGHTERS:
            c = OUT / f['id']; c.mkdir(parents=True, exist_ok=True); (c / 'now.json').write_text(json.dumps(cand(fighter(f, 0)), ensure_ascii=False), encoding='utf8')
        sys.exit()
    OUT.mkdir(parents=True, exist_ok=True)
    for i, f in enumerate(FIGHTERS):
        (OUT / (f['id'] + '.json')).write_text(json.dumps(fighter(f, 5142 + i), ensure_ascii=False, indent=2) + '\n', encoding='utf8')
        print(f['id'])
