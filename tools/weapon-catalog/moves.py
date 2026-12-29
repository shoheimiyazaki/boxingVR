#!/usr/bin/env python3
"""武器の種類ごとの技（games/MiniRing/Weapons/moves/<id>.move.json）と、どの武器がどの技を使うか（Weapons/movesets.json）を書き出す。

    py -3 tools/weapon-catalog/moves.py

技は目標の経路だけ（握りの位置・武器の軸・刃の向き・胴・腰・脚の鍵）。威力の値は書かない: 強さは武器の形と材質と、体が追えた速さから物理で出る（CLAUDE.md §1）。
鍵はラボの構えの枠（原点 = 上半身の質点、+X = 左、+Y = 上、+Z = 前、m）。FlowForms.Build が武器の構え・両手の間隔で型にする。
届くか・当たるかは `miniring-arena weapons --moves` で測る。
"""
import json
import math
import pathlib
import shutil

ROOT = pathlib.Path(__file__).resolve().parents[2] / "games/MiniRing/Weapons"
OUT = ROOT / "moves"
DOWN, UP = (0, -1, 0), (0, 1, 0)
LEAN0, TWIST0, ARM, SHOULDER, TORSO = 0.04, -0.25, 0.581, 0.07, 1.0951  # FlowForms と同じ値


def norm(v):
    n = math.sqrt(sum(c * c for c in v))
    return tuple(c / n for c in v)


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def k(t, x, y, z, ax, ay, az):
    return [t, (x, y, z), (ax, ay, az), None]


def planar(keys, a, b):
    """斬りの面の中で、刃を斬る向きの前に立てる（FlowForms.Planar）。a・b は面を決める鍵の番号。"""
    n = norm(cross(norm(keys[a][2]), norm(keys[b][2])))
    return [[t, f, ax, cross(n, norm(ax))] for t, f, ax, _ in keys]


def facing(keys, side):
    """刃の向きを決めた向きのままにする（突き・引っ掛け）。軸とほぼ平行な鍵が無いように使う。"""
    return [[t, f, ax, side] for t, f, ax, _ in keys]


def cut(hand, torso, hip, legs, strikes):
    return dict(hand=hand, torso=torso, hip=hip, legs=legs, strikes=strikes)


def shift(c, dt):
    return dict(hand=[[h[0] + dt, *h[1:]] for h in c["hand"]], torso=[(t + dt, *r) for t, *r in c["torso"]], hip=[(t + dt, r) for t, r in c["hip"]],
                legs=[(t + dt, *r) for t, *r in c["legs"]], strikes=[s + dt for s in c["strikes"]])


def tempo(c, f):
    """全部の時刻を f 倍（重い・片手の武器ほど遅く）。"""
    return dict(hand=[[h[0] * f, *h[1:]] for h in c["hand"]], torso=[(t * f, *r) for t, *r in c["torso"]], hip=[(t * f, r) for t, r in c["hip"]],
                legs=[(t * f, *r) for t, *r in c["legs"]], strikes=[s * f for s in c["strikes"]])


def hold(c, at, wait):
    """時刻 at の姿勢のまま wait 秒溜めてから続ける（拍子を外す）。at は手の鍵の時刻。"""
    key = next(h for h in c["hand"] if abs(h[0] - at) < 1e-6)
    late = lambda t: t + wait if t > at + 1e-6 else t
    hand = [h for h in c["hand"] if h[0] <= at + 1e-6] + [[at + wait, *key[1:]]] + [[late(h[0]), *h[1:]] for h in c["hand"] if h[0] > at + 1e-6]
    return dict(hand=hand, torso=[(late(t), *r) for t, *r in c["torso"]], hip=[(late(t), r) for t, r in c["hip"]], legs=[(late(t), *r) for t, *r in c["legs"]],
                strikes=[late(s) for s in c["strikes"]])


def feint(show, until, real, skip, gap):
    """見せ技 show の振りかぶり（時刻 until まで）から、打たずに real（最初の skip 個の手の鍵を飛ばす）へ変える。"""
    first = real["hand"][skip][0]
    r = shift(real, until + gap - first)
    start = until + gap - 1e-6
    keep = lambda xs, ys: [x for x in xs if x[0] <= until + 1e-6] + [y for y in ys if y[0] >= start]
    return dict(hand=[h for h in show["hand"] if h[0] <= until + 1e-6] + r["hand"][skip:], torso=keep(show["torso"], r["torso"]), hip=keep(show["hip"], r["hip"]),
                legs=keep(show["legs"], r["legs"]), strikes=r["strikes"])


# ── 両手・片手の刀剣、斧、こん棒の斬りの材料 ──（面・袈裟・逆袈裟・胴・逆胴・突きは SwordForms.KatanaFlow.cs の鍵と同じ）
MEN = cut(planar([k(.12, -.05, .22, .28, 0, .9, .5), k(.24, -.05, .42, .12, 0, 1, -.35), k(.32, -.05, .40, .04, 0, .6, -.9), k(.40, -.04, .38, .26, 0, 1, .2),
                  k(.46, -.04, .29, .46, 0, .2, 1), k(.52, -.04, .08, .52, 0, -.1, 1), k(.70, -.04, -.16, .50, 0, -.45, 1)], 3, 5),
          [(.12, -.15, 0), (.28, -.30, 0), (.46, .45, 0), (.70, .45, 0)], [(.70, 0)], [(.24, 0, -.05), (.46, .12, .15), (.70, .12, .15)], [.5])
KESA = cut(planar([k(.12, -.14, .24, .22, -.15, .9, .35), k(.24, -.26, .40, .05, -.55, .85, -.25), k(.31, -.28, .40, 0, -.8, .45, -.55), k(.40, -.16, .30, .30, -.40, .85, .25),
                   k(.46, .02, .08, .48, .25, .30, 1), k(.52, .18, -.08, .54, .75, -.25, .7), k(.70, .22, -.10, .50, .8, -.30, .55)], 3, 5),
           [(.31, -.20, -.55), (.50, .38, .10), (.70, .38, .10)], [(.31, -.25), (.50, .35), (.70, .35)], [(.31, 0, -.03), (.50, .10, .12), (.70, .10, .12)], [.5])
GYAKU_KESA = cut(planar([k(.12, .04, 0, .32, .45, .4, .8), k(.26, .16, -.15, .18, .7, -.6, .2), k(.33, .18, -.17, .15, .75, -.55, .05), k(.41, .02, -.10, .42, .35, -.2, .9),
                         k(.48, -.24, .12, .58, -.3, .35, .95), k(.55, -.32, .32, .48, -.6, .75, .4), k(.72, -.28, .34, .40, -.65, .8, .2)], 3, 5),
                 [(.33, .15, .15), (.53, .10, -.55), (.72, .10, -.55)], [(.33, .30), (.53, -.30), (.72, -.30)], [(.33, .10, 0), (.53, 0, .10), (.72, 0, .10)], [.52])
DO = cut(planar([k(.12, -.16, -.01, .34, -.5, .05, .85), k(.24, -.28, .02, .30, -.9, 0, .4), k(.30, -.30, .02, .28, -.95, 0, .25), k(.37, -.20, -.06, .26, -.7, 0, .75),
                 k(.43, 0, -.06, .46, 0, 0, 1), k(.50, .14, -.06, .42, .6, 0, .8), k(.65, .20, -.06, .32, .95, 0, .3)], 3, 5),
         [(.30, .04, -.60), (.46, .14, .20), (.65, .14, .20)], [(.30, -.25), (.46, .35), (.65, .35)], [(.30, .02, -.02), (.46, .08, .10), (.65, .08, .10)], [.46])
GYAKU_DO = cut(planar([k(.12, .06, .06, .30, .4, .6, .7), k(.26, .16, 0, .28, .9, .1, 0), k(.32, .18, 0, .28, .95, .1, -.15), k(.40, .10, -.06, .36, .7, 0, .7),
                       k(.46, -.06, -.06, .54, 0, 0, 1), k(.53, -.18, -.06, .48, -.6, 0, .8), k(.70, -.26, -.06, .38, -1, 0, .2)], 3, 5),
               [(.30, .04, .25), (.50, .12, -.60), (.70, .12, -.60)], [(.30, .35), (.50, -.30), (.70, -.30)], [(.30, .02, -.02), (.50, .08, .10), (.70, .08, .10)], [.49])
TSUKI = cut(facing([k(.14, -.06, -.20, .38, .05, .35, 1), k(.26, -.08, -.26, .30, .10, .28, 1), k(.31, -.07, -.22, .36, .07, .28, 1), k(.38, -.04, -.05, .60, .03, .09, 1),
                    k(.44, -.03, -.01, .66, .02, .05, 1), k(.55, -.03, -.01, .66, .02, .05, 1)], DOWN),
            [(.26, -.12, -.30), (.38, .45, 0), (.55, .45, 0)], [(.26, -.20), (.38, .20), (.55, .20)], [(.26, .04, -.06), (.37, .10, .15), (.55, .10, .15)], [.37])
# 脚払い（右 → 左）と、その返し（左 → 右）: 胴の薙ぎより手と武器を低く、膝を深く折って腿から脛の高さを薙ぐ。
SUNE = cut(planar([k(.12, -.16, -.04, .34, -.5, -.05, .85), k(.26, -.28, -.08, .30, -.9, -.2, .4), k(.33, -.30, -.10, .28, -.92, -.3, .25), k(.41, -.18, -.16, .32, -.65, -.45, .65),
                   k(.48, .02, -.18, .47, 0, -.55, .85), k(.55, .14, -.16, .43, .6, -.45, .65), k(.72, .20, -.12, .34, .92, -.3, .25)], 3, 5),
           [(.33, .12, -.60), (.50, .34, .20), (.72, .30, .20)], [(.33, -.25), (.50, .35), (.72, .35)], [(.33, .10, -.02), (.50, .20, .15), (.72, .16, .15)], [.49])
SUNE_BACK = cut(planar([k(.12, .08, -.04, .32, .5, 0, .8), k(.26, .18, -.08, .28, .9, -.2, .2), k(.33, .19, -.10, .27, .93, -.3, .05), k(.41, .10, -.16, .36, .65, -.45, .65),
                        k(.48, -.06, -.18, .48, 0, -.55, .85), k(.55, -.18, -.16, .44, -.6, -.45, .65), k(.72, -.26, -.10, .36, -.95, -.25, .2)], 3, 5),
                [(.33, .12, .25), (.50, .34, -.60), (.72, .28, -.60)], [(.33, .30), (.50, -.30), (.72, -.30)], [(.33, .10, -.02), (.50, .20, .12), (.72, .15, .12)], [.49])
# 左肩からの袈裟（右利きの逆側の振り下ろし）。
HIDARI_KESA = cut(planar([k(.12, .06, .22, .28, .2, .9, .4), k(.26, .13, .38, .16, .5, .85, -.15), k(.33, .15, .38, .13, .6, .75, -.3), k(.42, .06, .28, .36, .25, .6, .75),
                          k(.49, -.06, .06, .50, -.15, .15, 1), k(.56, -.20, -.10, .48, -.6, -.3, .75), k(.74, -.24, -.12, .43, -.7, -.35, .6)], 3, 5),
                  [(.33, -.18, .20), (.52, .36, -.50), (.74, .36, -.50)], [(.33, .28), (.52, -.28), (.74, -.28)], [(.33, 0, -.03), (.52, .10, .12), (.74, .10, .12)], [.52])
# すくい上げ: 低く引いた頭（刃・鉤・先）を、真下から前へ、あごの高さへ跳ね上げる。
SUKUI = cut(facing([k(.14, -.06, -.12, .38, 0, -.1, 1), k(.28, -.06, -.22, .28, 0, -.7, .7), k(.36, -.05, -.18, .36, 0, -.6, .8), k(.43, -.04, -.02, .54, 0, -.05, 1),
                    k(.50, -.04, .18, .54, 0, .5, .86), k(.58, -.05, .32, .42, 0, .85, .5), k(.74, -.05, .32, .38, 0, .85, .5)], UP),
            [(.28, .32, -.10), (.48, .05, .10), (.74, -.05, .10)], [(.28, -.05), (.48, .05), (.74, .05)], [(.28, .18, -.05), (.48, .02, .20), (.74, 0, .20)], [.47])
# 引っ掛け: 頭を相手の向こう（首・肩の後ろ）へ伸ばして落とし、足ごと後ろへ引いて手前へ掻き取る。
HIKKAKE = cut(facing([k(.14, -.10, .16, .36, -.2, .6, .8), k(.28, -.08, .32, .50, -.08, .45, 1), k(.36, -.05, .26, .62, 0, .1, 1), k(.42, -.04, .16, .60, .02, -.08, 1),
                      k(.54, -.08, .02, .38, .05, -.05, 1), k(.66, -.12, -.08, .26, .08, .05, 1), k(.80, -.12, -.08, .28, .08, .1, 1)], DOWN),
              [(.28, .10, .05), (.40, .38, .05), (.66, -.10, -.35), (.80, -.05, -.30)], [(.28, .10), (.40, .15), (.66, -.20), (.80, -.10)],
              [(.28, 0, 0), (.40, .08, .30), (.66, .14, -.25), (.80, .12, -.25)], [.41, .54])
# 割り: 膝まで落として体ごと叩き割る。
WARI = cut(planar([k(.22, -.05, .22, .28, 0, .9, .5), k(.34, -.05, .50, .12, 0, 1, -.35), k(.42, -.05, .42, .04, 0, .6, -.9), k(.50, -.04, .40, .26, 0, 1, .2),
                   k(.56, -.04, .29, .46, 0, .2, 1), k(.62, -.04, .06, .52, 0, -.15, 1), k(.82, -.04, -.18, .48, 0, -.6, .9)], 3, 5),
           [(.22, -.15, 0), (.38, -.32, 0), (.56, .50, 0), (.82, .50, 0)], [(.82, 0)], [(.34, 0, -.10), (.56, .20, .35), (.82, .24, .35)], [.6])
# 小さく速い刺し（短い刃）: 引きを短く、手だけでなく腰で押す。
SASHI = cut(facing([k(.08, -.08, -.06, .34, .05, .15, 1), k(.15, -.09, -.08, .30, .06, .12, 1), k(.24, -.04, .02, .62, .02, .03, 1), k(.34, -.05, 0, .52, .03, .05, 1)], DOWN),
            [(.15, 0, -.40), (.24, .30, .15), (.34, .25, .05)], [(.15, -.12), (.24, .22), (.34, .15)], [(.15, .03, -.05), (.24, .08, .30), (.34, .08, .30)], [.24])
SASHI_LOW = cut(facing([k(.08, -.10, -.12, .34, .05, 0, 1), k(.15, -.12, -.16, .28, .08, -.05, 1), k(.24, -.04, -.14, .58, .02, .02, 1), k(.34, -.06, -.12, .48, .03, .02, 1)], DOWN),
                [(.15, .10, -.40), (.24, .32, .15), (.34, .28, .05)], [(.15, -.12), (.24, .22), (.34, .15)], [(.15, .10, -.05), (.24, .16, .30), (.34, .14, .30)], [.24])
# 押し込み: 先を当てたまま足で押し続ける。
OSHI = cut(facing([k(.16, -.07, -.10, .36, .05, .15, 1), k(.28, -.08, -.12, .30, .06, .12, 1), k(.42, -.04, 0, .60, .02, .03, 1), k(.62, -.04, 0, .64, .02, .03, 1), k(.90, -.04, 0, .62, .02, .03, 1)], DOWN),
           [(.28, 0, -.30), (.42, .35, .05), (.90, .42, .05)], [(.28, -.15), (.42, .18), (.90, .18)], [(.28, .06, -.05), (.42, .14, .40), (.90, .16, 1.6)], [.42])


# ── 長柄（右手が柄の後ろの端、左手がその 52 cm 前: 六尺棒の基本の構え、StaffForms.BoChudan）──
# 打つのは前の端だけ。右手は右の腰のわきで支点になり、左手が柄を上下左右へ運ぶ。左手は左の肩から腕の長さまでなので、柄を右へ大きく倒すときは先を立てる。
def sample(keys, t):
    xs = [(0.0, LEAN0)] + [(a, b) for a, b, *_ in keys]
    if t >= xs[-1][0]:
        return xs[-1][1]
    i = next(i for i in range(1, len(xs)) if xs[i][0] >= t)
    slope = lambda j: 0.0 if j in (0, len(xs) - 1) else (xs[j + 1][1] - xs[j - 1][1]) / (xs[j + 1][0] - xs[j - 1][0])
    (t0, a), (t1, b) = xs[i - 1], xs[i]
    s = t1 - t0
    u = (t - t0) / s
    return a * (2 * u**3 - 3 * u**2 + 1) + slope(i - 1) * s * (u**3 - 2 * u**2 + u) + b * (3 * u**2 - 2 * u**3) + slope(i) * s * (u**3 - u**2)


def pole(keys, strikes, edge=None):
    """keys: (時刻, 右手 (x, y, z) [腕の長さ、肩の中心から], 方位角（左が正）, 仰角, 前傾 [頭のずれ], ねじれ, 足 [m]（構えからの進み）, 沈み [m])。"""
    torso = [(t, LEAN0 + math.atan(lean / TORSO), TWIST0 + twist) for t, _, _, _, lean, twist, _, _ in keys]
    hand = []
    for t, (x, y, z), az, el, *_ in keys:
        a = sample(torso, t) - LEAN0  # 枠は前傾と一緒に傾くので、書いた通りの所へ来るように逆へ回しておく
        ca, sa = math.cos(a), math.sin(a)
        f = (x * ARM, y * ARM, z * ARM)
        ax = (math.sin(az) * math.cos(el), math.sin(el), math.cos(az) * math.cos(el))
        turn = lambda v: (v[0], v[1] * ca + v[2] * sa, -v[1] * sa + v[2] * ca)
        f, ax = turn(f), turn(ax)
        hand.append([t, (f[0], f[1] + SHOULDER, f[2]), ax, None])
    for i, h in enumerate(hand):  # 刃は、軸が動いていく向きの前（動かない突きは下）
        a, b = norm(hand[max(0, i - 1)][2]), norm(hand[min(len(hand) - 1, i + 1)][2])
        d = tuple(q - p for p, q in zip(a, b))
        ax = norm(h[2])
        along = sum(p * q for p, q in zip(d, ax))
        d = tuple(p - along * q for p, q in zip(d, ax))
        h[3] = norm(d) if math.sqrt(sum(c * c for c in d)) > .25 else DOWN
    if edge:  # 刃の向きを決めた技（突き・引き斬り・引っ掛け）: 軸に直交する分だけ使う
        for h in hand:
            h[3] = edge
    return cut(hand, torso, [(keys[-1][0], 0.0)], [(t, sink, step / .25) for t, _, _, _, _, _, step, sink in keys], strikes)


P_TSUKI = pole([(.29, (-.427, -.521, -.509), .093, .227, .016, -.294, -.089, .014), (.561, (-.302, -.44, .022), .193, .283, .154, .167, .175, .111),
                (.733, (-.288, -.355, -.084), .14, .244, .05, .086, .097, .117)], [.513], DOWN)
P_TSUKI2 = pole([(.201, (-.415, -.481, -.429), .089, .158, .057, .066, .046, .046), (.417, (-.297, -.368, -.058), .24, .213, .154, -.099, .166, .06),
                 (.619, (-.294, -.396, -.085), .279, .299, .096, -.038, .232, .058)], [.47], DOWN)
P_LONG = pole([(.444, (-.438, -.539, -.575), .005, .158, -.088, -.264, -.098, .048), (.663, (-.367, -.437, -.081), .178, .341, .229, .31, .382, .122),
               (.858, (-.335, -.319, -.015), .409, .282, .281, .312, .39, .128)], [.712], DOWN)
P_PRESS = pole([(.30, (-.42, -.52, -.40), .14, .28, 0, -.2, -.04, .04), (.52, (-.32, -.42, -.06), .16, .24, .18, .2, .14, .10), (.80, (-.32, -.42, -.05), .16, .24, .22, .2, .34, .12),
                (1.15, (-.32, -.42, -.06), .16, .24, .22, .15, .60, .12)], [.52], DOWN)
# 引っ掛け: 先を首・肩の向こうへ上から落とし、右手を腰の後ろへ引き、足ごと下がる。
P_HOOK = pole([(.34, (-.34, -.44, -.08), .10, .62, .05, .1, 0, 0), (.54, (-.32, -.42, -.03), .14, .36, .24, .2, .22, .06), (.66, (-.36, -.48, -.18), .16, .28, .14, 0, .16, .10),
               (.90, (-.46, -.56, -.52), .16, .30, -.12, -.35, -.14, .12), (1.05, (-.44, -.56, -.46), .14, .31, -.08, -.3, -.14, .10)], [.56, .72], DOWN)
# 右上から左への薙ぎと、左上から右への返し。左手の届きのため、右へ引くときは先を立て、斜め上から回し込む。
P_NAGI = pole([(.493, (-.512, -.242, -.248), -.032, 1.229, .003, -.28, .025, .018), (.736, (-.369, -.597, -.154), -.196, .892, .019, -.35, .012, .026),
               (.936, (-.489, -.422, -.049), .661, -.109, .077, -.112, .152, .058), (1.123, (-.529, -.413, .022), .768, -.024, -.019, -.114, .25, .038)], [.796])
P_NAGI_BACK = pole([(.24, (-.42, -.42, .02), .80, .72, .02, .35, .04, .04), (.44, (-.38, -.42, -.05), .40, .44, .12, .05, .14, .06), (.58, (-.34, -.44, -.12), .10, .24, .10, -.25, .16, .06),
                    (.76, (-.34, -.48, -.20), -.02, .10, .02, -.35, .14, .04)], [.52])
# 脛の払い: 右手を胸の高さへ上げて柄を立て下ろし、先で膝から下を右から左へ払う。
P_LOW = pole([(.40, (-.44, -.02, -.16), .12, -.55, .10, -.3, 0, .06), (.62, (-.46, -.08, -.02), .40, -.60, .20, .15, .10, .12), (.80, (-.48, -.12, .08), .74, -.52, .16, .35, .12, .10)], [.58])
P_OROSHI = pole([(.41, (-.375, -.434, .097), .29, 1.381, -.033, .044, .003, .063), (.628, (-.396, -.258, -.03), -.02, .613, .074, -.174, .086, .034),
                 (.742, (-.31, -.643, -.087), .503, .271, .203, .014, .139, .095), (.893, (-.322, -.358, -.176), .23, -.089, .32, .305, .164, .132)], [.765])
# 下からの斬り上げ: 先を右下へ下げ、刃を返して左上へ跳ね上げる。
P_AGE = pole([(.425, (-.387, -.034, -.064), -.02, -.452, .157, -.465, .077, .091), (.707, (-.356, -.332, -.127), .302, .011, .166, .269, .075, .047),
              (.881, (-.393, -.377, -.132), .147, .007, .052, -.5, .153, .004), (.993, (-.383, -.252, .037), .745, .83, .062, .409, .268, .015)], [.886])
# P_KESA・P_HIDARI・P_KUBI・P_NAGI・P_AGE・P_OROSHI・P_HIKI・P_HOSAKI の鍵は、立つ相手へのドリル（weapons --moves yes --dir）で候補から選んだ値: 体は経路を横に約 0.1 s、縦に
# 約 0.2 s 遅れて追うので、手で書いた横薙ぎは先が下りる前に相手の頭の上を通り過ぎ、戻りの平で触れていた（docs/BOJUTSU.md「長柄も左手前」）。
# ── 刃のある長柄だけの斬り ── 刃は、いつも先が進む向きの前。斬り終わりは右手を腰の後ろへ引いて、刃を滑らせて抜く（引き斬り）。
P_KESA = pole([(.378, (-.338, -.326, -.047), -.479, 1.496, -.138, -.052, -.1, 0), (.545, (-.335, -.402, .081), .131, 1.049, .167, -.267, .128, .009),
               (.691, (-.391, -.537, -.244), .116, .17, .141, .061, .097, .105), (.906, (-.457, -.376, -.343), .194, -.11, .113, -.183, .25, .16)], [.712])
P_HIDARI = pole([(.304, (-.441, -.515, .111), .984, 1.037, .036, -.052, .041, .013), (.517, (-.386, -.498, .041), .605, 1.007, .065, .178, .089, .051),
                 (.658, (-.333, -.485, -.094), .054, .078, .181, -.5, .253, .087), (.923, (-.366, -.562, -.315), .189, .279, .121, -.465, .288, .095)], [.622])
# 首の高さの薙ぎ: 腰と胴のひねりで、先を水平に近く回す。
P_KUBI = pole([(.366, (-.29, -.384, .1), -.478, .636, -.011, -.5, 0, 0), (.507, (-.355, -.351, -.217), .136, -.235, .287, -.04, .031, .046),
               (.612, (-.322, -.284, .157), .611, .308, .249, .181, .181, .142), (.841, (-.402, -.417, -.04), .662, -.293, .007, -.069, .154, .103)], [.509])
# 突いた先を、刃を下にしたまま腰の後ろへ引いて斬り抜く。
P_HIKI = pole([(.264, (-.41, -.498, -.407), .055, .177, -.049, -.226, -.029, .042), (.475, (-.296, -.451, -.031), .141, .58, .196, .5, .162, .064),
               (.616, (-.338, -.422, -.209), .182, .207, .181, -.027, .221, .093), (.897, (-.474, -.583, -.484), .2, .092, -.013, -.241, .048, .132)], [.481, .641], DOWN)
# 穂先の斬り: 刃が先の 30 cm だけなので、遠くから先を大きく振り下ろして穂先で当てる。
P_HOSAKI = pole([(.357, (-.292, -.276, .004), -.38, 1.652, -.119, .039, -.059, .017), (.479, (-.383, -.339, .057), .068, .878, .178, -.17, .086, .016),
                 (.606, (-.32, -.525, -.413), .139, .169, .116, .036, .08, .078), (.8, (-.445, -.373, -.355), .196, .191, .186, -.157, .249, .133)], [.658])


# ── 技の表 ── (id, 日本語の名前, 英語の名前, 斬りの列, つなぎの間)
MOVES = {}


def move(id, ja, en, cuts, gaps=None, t=1.0):
    assert id not in MOVES, id
    gaps = [.12] * (len(cuts) - 1) if gaps is None else gaps
    MOVES[id] = dict(ja=ja, en=en, cuts=[tempo(c, t) for c in cuts], gaps=[g * t for g in gaps])


CLUB_T, SWORD_T, GREAT_T, AXE_T, BAT_T = 1.4, 1.25, 1.4, 1.2, 1.3
# 斧・鍬・つるはし（両手）
move("axe-wari", "薪割り", "Wood Splitter", [WARI], t=AXE_T)
move("axe-tame", "溜め割り", "Held Cleave", [hold(WARI, .42, .35)], t=AXE_T)
move("axe-hook", "斧の引っ掛け", "Axe Hook", [HIKKAKE], t=AXE_T)
move("axe-sune", "すね刈り", "Shin Chop", [SUNE], t=AXE_T)
move("axe-sukui", "すくい上げ", "Rising Scoop", [SUKUI], t=AXE_T)
move("axe-hook-wari", "引っ掛けて割り", "Hook and Split", [HIKKAKE, MEN], [.10], t=AXE_T)
# 大鎌
move("scythe-kari", "草刈り", "Reap", [SUNE, SUNE_BACK], [.14], t=1.25)
move("scythe-kubi", "首刈り", "Neck Reap", [hold(DO, .30, .12), HIKKAKE], [.12], t=1.2)
move("scythe-hiki", "鎌の引き", "Scythe Drag", [HIKKAKE], t=1.25)
move("scythe-kaeshi", "刈り返し", "Reaping Return", [SUNE, GYAKU_KESA], [.14], t=1.2)
# 大太刀・斬馬刀・大剣
move("great-mawashi", "大車", "Great Wheel", [DO, GYAKU_DO], [.16], t=1.2)
move("great-hachi", "八の字斬り", "Figure Eight", [KESA, HIDARI_KESA, KESA], [.16, .16], t=1.15)
move("great-tame", "溜め袈裟", "Held Diagonal", [hold(KESA, .31, .32)], t=1.15)
move("great-ashi", "馬の脚斬り", "Horse Cutter", [SUNE], t=1.15)
move("great-damashi", "上段の誘い", "High Feint", [feint(MEN, .32, SUNE, 1, .16)], t=1.15)
# 忍者刀・太刀・木刀（軽い両手の刀）
move("katana-sune-men", "脛から面", "Shin to Crown", [SUNE, MEN], [.14])
move("katana-damashi", "面の誘い胴", "Feint Men, Strike Do", [feint(MEN, .24, DO, 1, .14)])
move("katana-nidan", "二段突き", "Double Thrust", [TSUKI, TSUKI], [.08])
move("katana-ma", "ひと呼吸の面", "Off-beat Men", [hold(MEN, .32, .28)])
move("katana-x", "十文字", "Cross Cut", [KESA, HIDARI_KESA], [.16])
# 刺突の剣（エストック）
move("estoc-tsuki2", "連ね突き", "Chain Thrust", [TSUKI, TSUKI, TSUKI], [.08, .10], t=1.2)
move("estoc-low", "下から上の突き", "Low-High Thrust", [SASHI_LOW, TSUKI], [.10], t=1.3)
move("estoc-damashi", "斬ると見せて突き", "Cut Feint Thrust", [feint(KESA, .24, TSUKI, 1, .16)], t=1.2)
move("estoc-oshi", "突き押し", "Driving Point", [OSHI], t=1.2)
# 短い刃（ダガー・短刀・ナイフ）
move("knife-sashi3", "三連刺し", "Triple Stab", [SASHI, SASHI_LOW, SASHI], [.06, .06], t=1.15)
move("knife-low", "もぐり刺し", "Ducking Stab", [SASHI_LOW], t=1.15)
move("knife-kiri-sashi", "切って刺し", "Slash and Stab", [KESA, SASHI], [.10], t=1.05)
move("knife-kaeshi", "返し刃", "Backhand Slash", [GYAKU_DO, SASHI], [.10], t=1.05)
move("knife-damashi", "上の誘い下刺し", "High Feint, Low Stab", [feint(MEN, .24, SASHI_LOW, 1, .14)], t=1.1)
# 細剣（レイピア・スモールソード）
move("rapier-fendu", "踏み込み突き", "Lunge", [OSHI], t=.95)
move("rapier-nidan", "二段の突き", "One-Two Thrust", [SASHI, TSUKI], [.08], t=1.1)
move("rapier-degage", "外し突き", "Disengage", [feint(TSUKI, .31, SASHI_LOW, 1, .12)], t=1.1)
move("rapier-ma", "待ち突き", "Broken-time Thrust", [hold(TSUKI, .26, .30)], t=1.1)
move("rapier-hiji", "手首斬りから突き", "Wrist Cut Thrust", [GYAKU_DO, TSUKI], [.12], t=1.1)
# 曲刀（シャムシール・サーベル・キリジ）
move("saber-mawashi", "回し斬り", "Moulinet", [KESA, HIDARI_KESA, GYAKU_KESA], [.14, .14], t=1.2)
move("saber-nagashi", "流し斬り", "Drawing Cut", [DO, GYAKU_KESA], [.14], t=1.2)
move("saber-ashi", "脚の払い斬り", "Leg Slice", [SUNE_BACK], t=1.2)
move("saber-damashi", "頭と見せて脚", "Head Feint, Leg Cut", [feint(KESA, .31, SUNE_BACK, 1, .18)], t=1.2)
# 鉤の剣（ショーテル・ケペシュ）と十手
move("hook-hiki", "引っ掛け斬り", "Hooking Cut", [HIKKAKE], t=1.2)
move("hook-hiki-sashi", "引っ掛けて刺し", "Hook and Stab", [HIKKAKE, SASHI], [.08], t=1.15)
move("hook-ashi", "脚掛け", "Leg Hook", [SUNE_BACK, SUNE], [.14], t=1.2)
move("hook-ue", "すくい斬り", "Upward Hook", [SUKUI], t=1.2)
# 肉厚の刃（ファルシオン・鉈・肉切り包丁）
move("chop-tataki", "叩き切り", "Chop", [WARI], t=1.15)
move("chop-renda", "めった切り", "Hacking Flurry", [MEN, HIDARI_KESA, KESA], [.12, .12], t=1.15)
move("chop-tame", "溜め叩き切り", "Held Chop", [hold(MEN, .32, .30)], t=1.25)
move("chop-sune", "すね切り", "Shin Hack", [SUNE], t=1.2)
# まっすぐな片手剣
move("sword-ue-shita", "上下斬り", "High-Low", [MEN, SUNE_BACK], [.16], t=SWORD_T)
move("sword-shita-ue", "下上斬り", "Low-High", [SUNE, KESA], [.16], t=SWORD_T)
move("sword-damashi", "斬ると見せて突き", "Feint and Thrust", [feint(MEN, .24, TSUKI, 1, .16)], t=SWORD_T)
move("sword-ma", "遅れ袈裟", "Delayed Diagonal", [hold(KESA, .31, .28)], t=SWORD_T)
move("sword-x", "十字斬り", "X Cut", [KESA, HIDARI_KESA], [.16], t=SWORD_T)
# 片手の斧・鎌
move("hatchet-hook", "手斧の引っ掛け", "Hatchet Hook", [HIKKAKE], t=CLUB_T)
move("hatchet-hook-wari", "引いて割り", "Pull and Chop", [HIKKAKE, MEN], [.08], t=1.25)
move("hatchet-sune", "脚刈り", "Leg Reap", [SUNE], t=CLUB_T)
move("hatchet-x", "袈裟の往復", "Crossing Chops", [KESA, HIDARI_KESA], [.14], t=1.3)
# メイス・鎚
move("mace-tame", "溜め殴り", "Held Smash", [hold(MEN, .32, .35)], t=CLUB_T)
move("mace-ashi-atama", "脚から頭", "Knee then Crown", [SUNE, MEN], [.14], t=CLUB_T)
move("mace-kachiage", "かち上げ", "Rising Smash", [SUKUI], t=CLUB_T)
move("mace-yoko", "横殴りの往復", "Side to Side", [DO, GYAKU_DO], [.16], t=CLUB_T)
# 身近な鈍器（フライパン・瓶・麺棒）と警棒
move("brawl-renda", "滅多打ち", "Wild Flurry", [KESA, HIDARI_KESA, KESA, HIDARI_KESA], [.08, .08, .08], t=1.2)
move("brawl-kachi", "あご打ち", "Chin Popper", [SUKUI], t=1.25)
move("brawl-tsuki", "先突き", "End Jab", [SASHI, SASHI], [.06], t=1.25)
move("brawl-damashi", "振り上げのふり", "Fake Overhead", [feint(MEN, .32, GYAKU_DO, 1, .16)], t=1.25)
# 重い両手の鈍器（錨・大槌・金砕棒）
move("heavy-tame", "大溜めの一撃", "Mountain Breaker", [hold(WARI, .42, .45)], t=BAT_T)
move("heavy-ashi", "地をはう一撃", "Ground Sweep", [SUNE], t=BAT_T)
move("heavy-kachiage", "突き上げ槌", "Rising Hammer", [SUKUI], t=BAT_T)
move("heavy-oufuku", "往復の大振り", "Pendulum", [DO, GYAKU_DO], [.20], t=BAT_T)
# 軽い両手の棒（ゴルフクラブ・スティック・バット）
move("swing-golf", "ゴルフスイング", "Tee Shot", [hold(SUKUI, .28, .14)], t=1.15)
move("swing-ashi", "低いスイング", "Low Swing", [SUNE], t=1.15)
move("swing-oufuku", "振って返して", "Swing and Return", [DO, GYAKU_DO], [.14], t=1.15)
move("swing-ma", "一本足", "Leg-kick Swing", [hold(DO, .30, .32)], t=1.15)
move("swing-damashi", "バントの構えから", "Fake Bunt", [feint(TSUKI, .31, KESA, 1, .16)], t=1.15)
# 槍
move("spear-nidan", "二段突き", "Double Thrust", [P_TSUKI, P_TSUKI2], [.10])
move("spear-sandan", "三段突き", "Triple Thrust", [P_TSUKI, P_TSUKI2, P_TSUKI2], [.08, .08])
move("spear-naga", "大身の突き", "Long Lunge", [P_LONG])
move("spear-harai-tsuki", "払って突き", "Sweep and Thrust", [P_LOW, P_TSUKI2], [.14])
move("spear-ma", "待ち突き", "Broken-time Thrust", [hold(P_TSUKI, P_TSUKI["hand"][0][0], .32)])
move("spear-kiri", "穂先の払い斬り", "Spearhead Slash", [P_HOSAKI])
move("spear-tsuki-kiri", "突いて引き斬り", "Thrust and Draw", [P_HIKI])
# 薙刀・偃月刀
move("glaive-nagi", "大薙ぎ", "Great Sweep", [P_NAGI])
move("glaive-oufuku", "往復の袈裟", "Crossing Cuts", [P_KESA, P_HIDARI], [.12])
move("glaive-ashi-men", "脛から面", "Shin to Crown", [P_LOW, P_OROSHI], [.16])
move("glaive-age", "斬り上げ", "Rising Cut", [P_AGE])
move("glaive-damashi", "上段の誘い脛", "High Feint, Shin Cut", [feint(P_OROSHI, P_OROSHI["hand"][0][0], P_LOW, 0, .34)])
move("glaive-kubi", "首薙ぎ", "Neck Sweep", [P_KUBI])
move("glaive-kesa-hiki", "袈裟から突いて引き斬り", "Diagonal, Thrust and Draw", [P_KESA, P_HIKI], [.14])
move("glaive-wari", "面から脛", "Crown to Shin", [P_OROSHI, P_LOW], [.18])
# 鉤・斧の付いた長柄
move("polehook-hiki", "引き倒し", "Drag Down", [P_HOOK])
move("polehook-hiki-tsuki", "引いて突き", "Pull and Thrust", [P_HOOK, P_TSUKI2], [.10])
move("polehook-oroshi", "溜め打ち下ろし", "Held Overhead", [hold(P_OROSHI, P_OROSHI["hand"][0][0], .34)])
move("polehook-ashi", "脚を刈る", "Leg Reap", [P_LOW])
move("polehook-ono", "斧の袈裟割り", "Axe Diagonal", [P_KESA])
move("polehook-tsuki-ono", "突いて斧の打ち割り", "Thrust and Axe", [P_TSUKI, P_OROSHI], [.14])
move("polehook-hiki-kiri", "引き倒して斬り下ろし", "Drag and Cleave", [P_HOOK, P_OROSHI], [.14])
# 刺又・熊手・ピッチフォーク
move("fork-osae", "押さえ込み", "Pin and Drive", [P_PRESS])
move("fork-ashi-osae", "脚を払って押さえ", "Sweep and Pin", [P_LOW, P_PRESS], [.16])
move("fork-age", "すくい投げ", "Pitch Up", [P_AGE])
move("fork-nidan", "上下の突き", "High-Low Fork", [P_TSUKI, P_TSUKI2], [.12])
# 棒・杖・丸太
move("pole-oufuku", "棒の往復", "Side to Side", [P_NAGI, P_NAGI_BACK], [.12])
move("pole-tsuki-uchi", "突いて打ち下ろし", "Thrust and Smash", [P_TSUKI, P_OROSHI], [.14])
move("pole-tame", "溜め打ち", "Held Smash", [hold(P_OROSHI, P_OROSHI["hand"][0][0], .30)])
move("pole-oshi", "棒の押し込み", "Battering Drive", [P_PRESS])

# ── 武器の種類 ── moves は新しい技の重み、base は残す組み込みの型の重み（書かない組み込みの型は使わない = 種類ごとに手が違って見える）。style は武器の教科書への差分（間・間合い）。
catalog = {p.stem: json.loads(p.read_text(encoding="utf-8"))["handling"] for p in (ROOT / "catalog").glob("*.json")}
HOLD = {  # 種類ごとの間合いの取り方（HitAndAway: 余裕 [m]・踏み込み・隙と見る長さ [s]・我慢 [s]・回り・出端を打つか）。技と同じく入力の側だけの値
    "great-axe": (0.22, 0.35, 0.9, 2.6, 0.2, False),
    "digging-tool": (0.1, 0.35, 0.7, 1.8, 0.3, False),
    "scythe": (0.3, 0.35, 0.7, 2.0, 0.7, True),
    "great-blade": (0.25, 0.35, 0.8, 2.4, 0.3, True),
    "light-blade": (0.12, 0.35, 0.5, 1.2, 0.6, True),
    "great-sword": (0.25, 0.35, 0.8, 2.2, 0.4, False),
    "bastard": (0.17, 0.35, 0.67, 2.0, 0.4, True),
    "estoc": (0.28, 0.35, 0.5, 1.6, 0.3, True),
    "hatchet": (0.05, 0.35, 0.6, 1.2, 0.6, False),
    "mace": (0.1, 0.35, 0.8, 2.2, 0.2, False),
    "household": (-0.1, 0.35, 0.4, 0.7, 0.7, False),
    "heavy": (0.2, 0.35, 1.0, 3.0, 0.1, False),
    "swinger": (0.15, 0.35, 0.7, 1.8, 0.4, True),
    "knife": (-0.15, 0.35, 0.4, 0.9, 0.8, True),
    "rapier": (0.3, 0.35, 0.5, 2.2, 0.5, True),
    "saber": (0.15, 0.35, 0.6, 1.4, 0.8, False),
    "hook-sword": (0.12, 0.35, 0.7, 1.8, 0.6, True),
    "cleaver": (0, 0.35, 0.6, 1.1, 0.2, False),
    "arming": (0.17, 0.35, 0.67, 2.0, 0.35, True),
    "spear": (0.35, 0.35, 0.6, 2.2, 0.3, True),
    "glaive": (0.25, 0.35, 0.7, 2.0, 0.6, False),
    "polehook": (0.25, 0.35, 0.8, 2.4, 0.3, False),
    "fork": (0.2, 0.35, 0.6, 1.8, 0.2, True),
    "pole": (0.17, 0.35, 0.6, 2.2, 0.5, True),
    "cane": (0.17, 0.35, 0.6, 2.2, 0.5, True),
}
POLE_TEMPO = 1.3  # 長柄の技の時計（棒の教科書 weapons/staff.json の型と同じ倍率）: 先の速さが上がり、試合の当たりが速くなる。1.6 倍からは狙いが外れ自傷が増える（docs/BOJUTSU.md「長柄の振り」）
INNER = {"InnerMinReach": 0.4}  # 棒の教科書は遠い技だけを残す。薙ぎ・脚刈り・引き倒しは近い間合いの技として残す
NO_OVERRUN = {"Overrun": None}  # 刀の教科書の「近すぎれば技を捨てる」を外す（連続技の 2 本目を捨てない）
F = {}


def family(id, ja, en, weapons, moves, base, style=None):
    hold = {}
    if id in HOLD:  # 書いていない種類（竹刀）は武器の教科書の間合いのまま
        margin, lunge, opening, patience, circle, debana = HOLD[id]
        hold = {"HitAndAway": {"Margin": margin, "Lunge": lunge, "OpeningTime": opening, "Patience": patience, "Circle": circle, "Debana": debana}}
    katana = any(catalog[w] == "katana" for w in weapons.split())
    pole = any(catalog[w] == "staff" for w in weapons.split())
    F[id] = {"ja": ja, "en": en, "weapons": weapons.split(), "moves": moves, "base": base, "style": (style or {}) | hold | (NO_OVERRUN if katana else {}) | (INNER | {"Forms": {m: {"Tempo": POLE_TEMPO} for m in moves}} if pole else {})}


family("great-axe", "大斧", "Great axe", "battle-axe bardiche dane-axe fire-axe masakari ono-splitter", {"axe-wari": 2, "axe-tame": 1.5, "axe-hook": 1.5, "axe-sune": 1.5, "axe-hook-wari": 1.5}, {"flow-kesa": 1, "flow-do": 1}, {"Rest": 1.25})
family("digging-tool", "掘る道具", "Digging tool", "hoe pickaxe shovel street-sign", {"axe-wari": 1.5, "axe-sukui": 2.5, "axe-hook": 2, "axe-sune": 1.5}, {"flow-tsuki": 1, "flow-kesa": .7}, {"Rest": 1.2})
family("scythe", "大鎌", "Scythe", "scythe", {"scythe-kari": 3, "scythe-kubi": 2, "scythe-hiki": 2, "scythe-kaeshi": 2}, {"flow-do": 1}, {"Rest": 1.1})
family("great-blade", "大太刀", "Great blade", "nodachi odachi zhanmadao dadao nagamaki maguro", {"great-mawashi": 2, "great-hachi": 1.5, "great-tame": 1.5, "great-ashi": 1.5, "great-damashi": 1.5}, {"flow-kesa": 1, "flow-men": 1, "flow-gyaku-kesa": 1}, {"Rest": 1.15})
family("light-blade", "軽い両手刀", "Light two-hand blade", "tachi bokken shinobi", {"katana-sune-men": 1.5, "katana-damashi": 2, "katana-nidan": 1.5, "katana-ma": 1.5, "katana-x": 1.5}, {"flow-kesa": 1, "flow-kote-men": .5, "flow-tsuki": 1, "flow-tsubame": 1}, {"Rest": .8})
family("great-sword", "大剣", "Great sword", "claymore executioner flamberge zweihander", {"great-mawashi": 2, "great-hachi": 2, "great-tame": 1.5, "great-ashi": 1.5}, {"flow-men": 1, "flow-kesa": 1, "flow-tsuki": .7}, {"Rest": 1.15})
family("bastard", "片手半剣", "Hand-and-a-half sword", "bastard-sword grosse-messer shuangshou-jian", {"great-damashi": 1.5, "great-hachi": 1, "estoc-damashi": 1.5, "estoc-low": 1.5}, {"flow-kesa": 1, "flow-gyaku-kesa": 1, "flow-tsuki": 1, "flow-do": 1})
family("estoc", "突きの剣", "Thrusting sword", "estoc", {"estoc-tsuki2": 2.5, "estoc-low": 2, "estoc-damashi": 1.5, "estoc-oshi": 1.5}, {"flow-tsuki": 1.5}, {"Rest": .8})
family("knife", "短刀", "Knife", "combat-knife dagger stiletto tanto", {"knife-sashi3": 2.5, "knife-low": 2, "knife-kiri-sashi": 1.5, "knife-kaeshi": 1.5, "knife-damashi": 1.5}, {"flow-tsuki": .7}, {"Rest": .5})
family("rapier", "細剣", "Rapier", "rapier smallsword umbrella", {"rapier-fendu": 2, "rapier-nidan": 2, "rapier-degage": 1.5, "rapier-ma": 1.5, "rapier-hiji": 1}, {"flow-tsuki": 1.5}, {"Rest": .75})
family("saber", "曲刀", "Curved sword", "shamshir saber kilij talwar yatagan dao cutlass", {"saber-mawashi": 2, "saber-nagashi": 2, "saber-ashi": 1.5, "saber-damashi": 1.5}, {"flow-kesa": 1, "flow-gyaku-do": 1}, {"Rest": .85})
family("hook-sword", "鉤の剣", "Hook sword", "shotel khopesh shichishito", {"hook-hiki": 2, "hook-hiki-sashi": 2, "hook-ashi": 1.5, "hook-ue": 1.5}, {"flow-kesa": 1})
family("cleaver", "肉厚の刃", "Cleaver", "cleaver falchion falcata kukri machete nata nokogiri", {"chop-tataki": 2, "chop-renda": 2, "chop-tame": 1.5, "chop-sune": 1.5}, {"flow-do": 1, "flow-kesa": .7}, {"Rest": 1.05})
family("arming", "直剣", "Straight sword", "arming-sword gladius jian katzbalger spatha tsurugi viking-sword xiphos kodachi wakizashi bokken-kodachi", {"sword-ue-shita": 1.5, "sword-shita-ue": 1.5, "sword-damashi": 1.5, "sword-ma": 1.5, "sword-x": 1.5}, {"flow-tsuki": 1, "flow-do": 1, "flow-gyaku-kesa": 1})
family("hatchet", "片手斧と鎌", "Hatchet and sickle", "bearded-axe francisca hatchet tomahawk kama", {"hatchet-hook": 2, "hatchet-hook-wari": 2, "hatchet-sune": 1.5, "hatchet-x": 1.5}, {"flow-men": 1, "flow-gyaku-do": 1})
family("mace", "メイスと鎚", "Mace and hammer", "mace morningstar war-hammer hammer steel-whip shillelagh", {"mace-tame": 2, "mace-ashi-atama": 1.5, "mace-kachiage": 1.5, "mace-yoko": 1.5}, {"flow-men": 1, "flow-kesa": 1}, {"Rest": 1.15})
family("household", "身近な鈍器", "Household weapon", "frying-pan glass-bottle rolling-pin wrench crowbar baton jitte", {"brawl-renda": 2.5, "brawl-kachi": 1.5, "brawl-tsuki": 1.5, "brawl-damashi": 1.5}, {"flow-men": 1}, {"Rest": .7})
family("heavy", "重い鈍器", "Heavy bludgeon", "anchor great-hammer kanabo kizuchi sledgehammer tetsubo kine electric-guitar iron-pipe", {"heavy-tame": 1.5, "heavy-ashi": 1.5, "heavy-kachiage": 1.5, "heavy-oufuku": 1.5}, {"flow-bat-swing": 1, "flow-men": 1}, {"Rest": 1.35})
family("swinger", "振る棒", "Swinging stick", "cricket-bat golf-club hockey-stick metal-bat nail-bat oar", {"swing-golf": 2, "swing-ashi": 1.5, "swing-oufuku": 1.5, "swing-ma": 1.5, "swing-damashi": 1.5}, {"flow-bat-swing": 1.5, "flow-kesa": .7})
family("spear", "槍", "Spear", "bamboo-spear boar-spear su-yari partisan short-spear", {"spear-nidan": 2, "spear-sandan": 1.5, "spear-naga": 1.5, "spear-harai-tsuki": 1.5, "spear-ma": 1.5, "spear-kiri": 1.5, "spear-tsuki-kiri": 1.5}, {"tsuki": 1.5, "ashi-barai": .5}, {"Rest": .85})
family("glaive", "薙刀", "Glaive", "glaive guandao naginata", {"glaive-nagi": 1.5, "glaive-oufuku": 2, "glaive-ashi-men": 1.5, "glaive-age": 1.5, "glaive-damashi": 1.5, "glaive-kubi": 1.5, "glaive-kesa-hiki": 1.5, "glaive-wari": 1.5}, {"tsuki": .7, "uchi-oroshi": 1})
family("polehook", "鉤の長柄", "Hooked polearm", "bill-hook fangtian-ji halberd jumonji-yari lucerne-hammer yuegachan ankus", {"polehook-hiki": 2, "polehook-hiki-tsuki": 2, "polehook-oroshi": 1.5, "polehook-ashi": 1, "polehook-ono": 1.5, "polehook-tsuki-ono": 1.5, "polehook-hiki-kiri": 1.5}, {"tsuki": 1}, {"Rest": 1.1})
family("fork", "叉の長柄", "Fork", "sasumata pitchfork trident monk-spade-rake", {"fork-osae": 2.5, "fork-ashi-osae": 1.5, "fork-age": 1.5, "fork-nidan": 1.5}, {"tsuki": 1})
family("pole", "棒", "Pole", "iron-staff quarterstaff-iron battle-ram-pole torch-pole", {"pole-oufuku": 2, "pole-tsuki-uchi": 1.5, "pole-tame": 1.5, "pole-oshi": 1}, {"gaeshi": 1.5, "ashi-barai": 1, "yoko-uchi": 1})
# ステッキ: 棒の技から、長い棒で押す「押し込み」を除いた組。間合いは型の「柄から先まで 8 割の所が届く距離」から出すので、腕が型に遅れる分（10〜15 cm）を呑む余りが、2 m の棒で 20 cm・90 cm のステッキで 8 cm しか無く、
# 7 技のうち 4 技が胸の手前を通った。その分だけ近くから打つ（weapons --moves: 当たり 3 → 6 / 7、docs/BOJUTSU.md「長柄の振り」）。
CANE_MOVES = {m: w for m, w in F["pole"]["moves"].items() if m != "pole-oshi"}
family("cane", "ステッキ", "Cane", "cane", CANE_MOVES, dict(F["pole"]["base"]), INNER | {"Forms": {m: {"Reach": -.16} for m in F["pole"]["base"]} | {m: {"Tempo": POLE_TEMPO, "Reach": -.16} for m in CANE_MOVES}})

# 竹刀: 新しい技は足さず、刀の型の間合い・高さ・刃の起こし・横向きを、長い竹刀に合わせ直す（`weapons --tune yes --org vkf`、docs/arena/kendo/tune.md。docs/KENDO.md「型を竹刀に合わせる」）。
# 突きは喉が小さく動かない相手にも決まらないので、出す割合を下げる。Follow = 相手の頭の高さに合わせて型を上げ下げする。


def fit(reach, lift, tilt, yaw):
    return {"Reach": reach, "Lift": lift, "Tilt": tilt, "Yaw": yaw, "Follow": 1}


SHINAI = {  # 型: (重み, 差分)
    "flow-men": (2, fit(0, 0, 0, .3)), "flow-kote": (2, fit(-.1, .4, .25, -.25)), "flow-do": (1.2, fit(-.1, .4, .5, 0)), "flow-gyaku-do": (.8, fit(.25, 0, .25, 0)),
    "flow-hiki-do": (.8, fit(.25, .4, .25, 0)), "flow-kote-men": (1, fit(0, 0, 0, .25)), "flow-men-do": (.8, fit(0, 0, 0, .25)), "flow-kirikaeshi": (.4, fit(-.1, 0, 0, .35)),
    "flow-do-gyaku-do": (.4, fit(-.1, .4, .5, 0)), "flow-men-tsuki": (.3, fit(.2, 0, 0, .25)), "flow-men-do-tsuki": (.3, fit(.2, 0, 0, .25)),
    "flow-tsuki": (.3, fit(.1, .4, .25, 0)), "flow-katate-tsuki": (.2, fit(.1, .4, 0, 0)),
}
family("shinai", "竹刀", "Bamboo sword", "shinai", {}, {n: w for n, (w, _) in SHINAI.items()}, {"Forms": {n: f for n, (_, f) in SHINAI.items()}})


def r(v):
    return round(v, 4) + 0.0


def vec(v):
    return {"x": r(v[0]), "y": r(v[1]), "z": r(v[2])}


def dump(c):
    return {"hand": [{"time": r(t), "fist": vec(f), "axis": vec(a), "side": vec(s)} for t, f, a, s in c["hand"]],
            "torso": [{"time": r(t), "lean": r(a), "twist": r(b)} for t, a, b in c["torso"]], "hip": [{"time": r(t), "hip": r(h)} for t, h in c["hip"]],
            "legs": [{"time": r(t), "drop": r(d), "shift": r(s)} for t, d, s in c["legs"]], "strikes": [r(s) for s in c["strikes"]]}


used = [w for f in F.values() for w in f["weapons"]]
assert len(used) == len(set(used)), sorted(w for w in used if used.count(w) > 1)
assert set(used) == set(catalog), (sorted(set(catalog) - set(used)), sorted(set(used) - set(catalog)))
assert {m for f in F.values() for m in f["moves"]} == set(MOVES), sorted(set(MOVES) ^ {m for f in F.values() for m in f["moves"]})
if OUT.exists():
    shutil.rmtree(OUT)
OUT.mkdir()
for id, m in MOVES.items():
    text = json.dumps({"id": id, "kind": "flow", "cuts": [dump(c) for c in m["cuts"]], "gaps": [r(g) for g in m["gaps"]]}, ensure_ascii=False, separators=(",", ":"))
    (OUT / f"{id}.move.json").write_text(text.replace('"cuts":', '\n"cuts":').replace('"torso":', '\n"torso":').replace('{"time"', '\n{"time"', 0) + "\n", encoding="utf-8", newline="\n")
sets = {"names": {id: {"ja": m["ja"], "en": m["en"]} for id, m in MOVES.items()}, "families": F}
body = ",\n".join(f'  {json.dumps(k)}: ' + "{\n" + ",\n".join(f"    {json.dumps(a)}: {json.dumps(b, ensure_ascii=False)}" for a, b in v.items()) + "\n  }" for k, v in sets.items())
(ROOT / "movesets.json").write_text("{\n" + body + "\n}\n", encoding="utf-8", newline="\n")
print(len(MOVES), "moves", len(F), "families", len(used), "weapons")
