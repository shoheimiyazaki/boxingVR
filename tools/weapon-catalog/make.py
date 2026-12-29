#!/usr/bin/env python3
"""武器カタログ（games/MiniRing/Weapons/catalog/<id>.json）を寸法の表から書き出す。

    py -3 tools/weapon-catalog/make.py

1 本 = 形（部品）・材質・握る所・打つ端・借りる振り方。強さの値は書かない: 重さ・切れ味・壊れやすさは形と材質から物理で出る（CLAUDE.md §1.4・§1.7）。
座標は X = 長い向き（打つ端が +X）、片刃の刃は −Y、柄の芯が Y = Z = 0。書いた後の検査は WeaponCatalogFilesTests と `miniring-arena weapons`。
"""
import json
import math
import pathlib

OUT = pathlib.Path(__file__).resolve().parents[2] / "games/MiniRing/Weapons/catalog"
ALL = {}
GAP = 0.004  # 部品どうしを確かに面で接させる重なり [m]


def r4(v):
    return round(v, 4)


def rod(mat, x0, x1, r, r1=None, hollow=None, y0=0.0, y1=None, z=0.0):
    p = {"shape": "rod", "material": mat, "from": [r4(x0), r4(y0), r4(z)], "to": [r4(x1), r4(y0 if y1 is None else y1), r4(z)], "radius": r4(r)}
    if r1 is not None:
        p["endRadius"] = r4(r1)
    if hollow is not None:
        p["hollow"] = r4(hollow)
    return p


def box(mat, cx, cy, sx, sy, sz, cz=0.0):
    return {"shape": "box", "material": mat, "center": [r4(cx), r4(cy), r4(cz)], "size": [r4(sx), r4(sy), r4(sz)]}


def ball(mat, x, r, y=0.0, z=0.0):
    return {"shape": "ball", "material": mat, "center": [r4(x), r4(y), r4(z)], "radius": r4(r)}


def plate(mat, pts, t, bevel=None, z=None):
    p = {"shape": "plate", "material": mat, "points": [[r4(x), r4(y)] for x, y in pts], "thickness": r4(t)}
    if z is not None:
        p["z"] = r4(z)
    if bevel is not None:
        p["bevel"] = r4(bevel)
    return p


def add(id, name, handling, grip, handle, tip, *parts, cell=None, flex=None):
    assert id not in ALL, id
    w = {"format": 1, "name": name, "handling": handling}
    if cell:
        w["cell"] = cell
    if flex:
        w["flex"] = flex  # しなりの固さ [N/m]（WeaponFile.Flex）
    w |= {"grip": r4(grip), "handle": {"from": r4(handle[0]), "to": r4(handle[1])}}
    if tip:
        w["tip"] = [r4(tip[0]), r4(tip[1])]
    w["parts"] = list(parts)
    ALL[id] = w


def arc(x0, length, bend, n=12, power=2.0):
    """刀身の芯の点の列: 先へ行くほど Y へ bend だけ反る。"""
    return [(x0 + length * i / n, bend * (i / n) ** power) for i in range(n + 1)]


def saber(x0, length, wide, narrow, bend, point=0.05, clip=0.5, power=2.0, belly=0.0):
    """片刃の刀身（刃は −Y）。bend > 0 は峰の側へ反る（刀・サーベル）、< 0 は刃の側へ曲がる（ククリ・鎌剣）。belly = 先の近くの刃の膨らみ。"""
    core = arc(x0, length - point, bend, power=power)
    back, edge = [], []
    for i, (x, y) in enumerate(core):
        t = i / (len(core) - 1)
        w = wide + (narrow - wide) * t
        back.append((x, y + w / 2))
        edge.append((x, y - w / 2 - belly * math.sin(math.pi * min(1.0, t * 1.0)) * t * 1.6))
    tip = (x0 + length, bend + narrow * (0.5 - clip))
    return back + [tip] + edge[::-1], tip


def double(x0, length, wide, narrow, point=0.07, wave=0.0, leaf=0.0):
    """両刃の刀身。wave = 波打つ刃の振れ、leaf = 木の葉の形の膨らみ。"""
    n = 24 if wave else 12
    up, down = [], []
    for i in range(n + 1):
        t = i / n
        w = (wide + (narrow - wide) * t) / 2 + leaf * math.sin(math.pi * t) ** 2
        s = wave * math.sin(t * math.pi * 7)
        x = x0 + (length - point) * t
        up.append((x, w + s))
        down.append((x, -w + s))
    return up + [(x0 + length, 0.0)] + down[::-1], (x0 + length, 0.0)


# ── 剣・刀 ─────────────────────────────────────────────────────────────
def sword(id, name, handling, hilt, blade, t, bevel, guard=0.0, guard_thick=0.009, pommel=0.0, grip_r=0.0127, core="leather", disc=0.0, mat="iron", cell=None, basket=False):
    """柄（中の鉄の茎まで通す）＋鍔＋刀身。hilt = 柄の長さ。"""
    pts, tip = blade
    parts = [rod(core, 0, hilt, grip_r), box("iron", hilt / 2 + 0.01, 0, hilt - 0.01, 0.0107, 0.0107)]
    parts.append(box(mat, hilt + 0.012, 0, 0.05, 0.0179, 0.0107))
    parts.append(plate(mat, pts, t, bevel))
    if guard:
        parts.append(box("iron", hilt + 0.006, 0, guard_thick, guard, 0.0179))
    if disc:
        parts.append(rod("iron", hilt + 0.002, hilt + 0.0092, disc))
    if pommel:
        parts.append(ball("iron", 0.006, pommel))
    if basket:  # 手を守る椀（柄に沿う護拳は、拳が柄を巻けないので付けない）
        parts.append(rod("iron", hilt + 0.002, hilt + 0.0127, 0.044))
    two = handling in ("katana", "longsword")
    add(id, name, handling, hilt - 0.034 if two else hilt / 2, (0, hilt - 0.002), tip, *parts, cell=cell)


sword("tachi", "太刀", "katana", 0.25, saber(0.25, 0.76, 0.032, 0.021, 0.034), 0.0075, 0.018, disc=0.037)
sword("nodachi", "野太刀", "katana", 0.33, saber(0.33, 1.02, 0.036, 0.024, 0.045), 0.0078, 0.02, disc=0.041)
sword("odachi", "大太刀", "katana", 0.42, saber(0.42, 1.28, 0.040, 0.027, 0.055), 0.0079, 0.022, disc=0.044)
sword("nagamaki", "長巻", "katana", 0.62, saber(0.62, 0.72, 0.035, 0.025, 0.03), 0.0078, 0.02, disc=0.039)
sword("shinobi", "忍者刀", "katana", 0.25, saber(0.25, 0.56, 0.030, 0.024, 0.002), 0.0075, 0.016, guard=0.058)
sword("kodachi", "小太刀", "ironSword", 0.15, saber(0.15, 0.50, 0.030, 0.021, 0.013), 0.0075, 0.016, disc=0.034)
sword("wakizashi", "脇差", "ironSword", 0.14, saber(0.14, 0.42, 0.029, 0.021, 0.010), 0.0075, 0.016, disc=0.032)
sword("tanto", "短刀", "ironSword", 0.12, saber(0.12, 0.27, 0.027, 0.020, 0.003), 0.0075, 0.015)
sword("saber", "サーベル", "ironSword", 0.13, saber(0.13, 0.80, 0.029, 0.019, 0.045), 0.0075, 0.016, basket=True)
sword("shamshir", "シャムシール", "ironSword", 0.13, saber(0.13, 0.78, 0.030, 0.015, 0.11), 0.0075, 0.016, guard=0.13)
sword("talwar", "タルワール", "ironSword", 0.13, saber(0.13, 0.76, 0.033, 0.026, 0.07), 0.0075, 0.018, guard=0.11, disc=0.0, pommel=0.022)
sword("kilij", "キリジ", "ironSword", 0.13, saber(0.13, 0.74, 0.030, 0.040, 0.06, power=3), 0.0075, 0.018, guard=0.12)
sword("falchion", "ファルシオン", "ironSword", 0.13, saber(0.13, 0.70, 0.040, 0.062, 0.0, point=0.09, clip=0.9), 0.0075, 0.02, guard=0.15, pommel=0.022)
sword("cutlass", "カットラス", "ironSword", 0.12, saber(0.12, 0.62, 0.040, 0.034, 0.03), 0.0075, 0.018, basket=True)
sword("machete", "マチェーテ", "ironSword", 0.13, saber(0.13, 0.50, 0.044, 0.062, 0.004, point=0.06, clip=0.1), 0.0045, 0.015, core="wood", grip_r=0.0145)
sword("kukri", "ククリ", "ironSword", 0.13, saber(0.13, 0.36, 0.036, 0.046, -0.055, point=0.08, clip=0.7, belly=0.014), 0.0105, 0.024, core="wood")
sword("falcata", "ファルカタ", "ironSword", 0.12, saber(0.12, 0.54, 0.042, 0.040, -0.030, point=0.10, clip=0.5, belly=0.016), 0.0078, 0.02, basket=True)
sword("yatagan", "ヤタガン", "ironSword", 0.12, saber(0.12, 0.60, 0.034, 0.026, -0.025, point=0.07), 0.0075, 0.018)
sword("dao", "柳葉刀", "ironSword", 0.14, saber(0.14, 0.72, 0.036, 0.056, 0.05, point=0.10, clip=0.2), 0.0075, 0.018, disc=0.045)
sword("dadao", "大刀", "katana", 0.28, saber(0.28, 0.66, 0.050, 0.080, 0.02, point=0.09, clip=0.2), 0.0078, 0.022, disc=0.042, core="wood")
sword("zhanmadao", "斬馬刀", "katana", 0.44, saber(0.44, 1.05, 0.046, 0.052, 0.03, point=0.10), 0.0085, 0.024, disc=0.046)
sword("grosse-messer", "グロスメッサー", "longsword", 0.24, saber(0.24, 0.82, 0.040, 0.030, 0.025, point=0.09), 0.0075, 0.02, guard=0.20)
sword("shotel", "ショーテル", "ironSword", 0.13, saber(0.13, 0.66, 0.032, 0.022, -0.22, point=0.07), 0.0078, 0.016, core="wood")
sword("khopesh", "ケペシュ", "ironSword", 0.16, ([(0.16, .014), (0.34, .014), (0.40, .045), (0.50, .072), (0.60, .066), (0.68, .035), (0.70, -.005), (0.64, .008), (0.56, .016), (0.48, .012), (0.42, -.012), (0.36, -.014), (0.16, -.014)], (0.70, -.005)), 0.0085, 0.02)
sword("nata", "鉈", "ironSword", 0.15, ([(0.15, .026), (0.40, .026), (0.40, -.030), (0.15, -.024)], (0.40, -.012)), 0.0078, 0.02, core="wood", grip_r=0.0145)
sword("cleaver", "肉切り包丁", "ironSword", 0.13, ([(0.13, .030), (0.36, .034), (0.36, -.062), (0.16, -.058), (0.13, -.020)], (0.36, -.030)), 0.0075, 0.022, core="wood", grip_r=0.0145)
sword("maguro", "鮪包丁", "katana", 0.27, saber(0.27, 0.95, 0.042, 0.022, 0.006, point=0.12), 0.0055, 0.02, core="wood", grip_r=0.0145)
sword("bokken-kodachi", "小太刀の木刀", "ironSword", 0.15, saber(0.13, 0.42, 0.028, 0.022, 0.012, point=0.03), 0.022, None, mat="wood", core="wood")
sword("bokken", "木刀", "katana", 0.25, saber(0.23, 0.78, 0.030, 0.024, 0.018, point=0.03), 0.024, None, mat="wood", core="wood")

sword("arming-sword", "アーミングソード", "ironSword", 0.12, double(0.12, 0.78, 0.048, 0.024), 0.0075, 0.018, guard=0.18, pommel=0.022)
sword("bastard-sword", "バスタードソード", "longsword", 0.21, double(0.21, 0.88, 0.046, 0.024), 0.0075, 0.018, guard=0.20, pommel=0.022)
sword("claymore", "クレイモア", "longsword", 0.33, double(0.33, 1.04, 0.050, 0.030), 0.0078, 0.02, guard=0.26, pommel=0.023)
sword("zweihander", "ツヴァイヘンダー", "longsword", 0.42, double(0.42, 1.28, 0.046, 0.030, point=0.06), 0.0085, 0.02, guard=0.34, pommel=0.026)
sword("flamberge", "フランベルジュ", "longsword", 0.40, double(0.40, 1.15, 0.046, 0.032, wave=0.007), 0.0085, 0.018, guard=0.30, pommel=0.025)
sword("executioner", "処刑人の剣", "longsword", 0.23, double(0.23, 0.82, 0.064, 0.058, point=0.012), 0.0075, 0.022, guard=0.20, pommel=0.024)
sword("estoc", "エストック", "longsword", 0.24, double(0.24, 1.00, 0.024, 0.014, point=0.10), 0.0115, 0.011, guard=0.20, pommel=0.022)
sword("viking-sword", "ヴァイキングソード", "ironSword", 0.11, double(0.11, 0.76, 0.054, 0.034, point=0.05), 0.0075, 0.02, guard=0.10, pommel=0.024)
sword("spatha", "スパタ", "ironSword", 0.12, double(0.12, 0.72, 0.046, 0.040, point=0.06), 0.0075, 0.018, guard=0.07, pommel=0.023, core="wood")
sword("gladius", "グラディウス", "ironSword", 0.12, double(0.12, 0.52, 0.054, 0.050, point=0.12), 0.0075, 0.02, guard=0.08, pommel=0.025, core="wood")
sword("xiphos", "クシポス", "ironSword", 0.11, double(0.11, 0.50, 0.034, 0.028, point=0.10, leaf=0.013), 0.0078, 0.018, guard=0.08, pommel=0.018)
sword("katzbalger", "カッツバルゲル", "ironSword", 0.12, double(0.12, 0.62, 0.050, 0.044, point=0.03), 0.0075, 0.018, guard=0.13, pommel=0.022)
sword("rapier", "レイピア", "ironSword", 0.12, double(0.12, 0.98, 0.021, 0.013, point=0.07), 0.0110, 0.0105, guard=0.16, pommel=0.021, basket=True)
sword("smallsword", "スモールソード", "ironSword", 0.12, double(0.12, 0.78, 0.018, 0.011, point=0.06), 0.0110, 0.0095, disc=0.038, pommel=0.016)
sword("jian", "直剣（中国）", "ironSword", 0.14, double(0.14, 0.76, 0.036, 0.026, point=0.05), 0.0075, 0.017, guard=0.075, pommel=0.018, core="wood")
sword("shuangshou-jian", "双手剣", "longsword", 0.30, double(0.30, 0.98, 0.040, 0.028), 0.0078, 0.018, guard=0.09, pommel=0.019, core="wood")
sword("tsurugi", "剣（つるぎ）", "ironSword", 0.14, double(0.14, 0.62, 0.044, 0.038, point=0.09, leaf=0.005), 0.0078, 0.02, guard=0.09)
sword("dagger", "ダガー", "ironSword", 0.11, double(0.11, 0.28, 0.034, 0.022, point=0.08), 0.0075, 0.016, guard=0.11, pommel=0.017)
sword("stiletto", "スティレット", "ironSword", 0.11, double(0.11, 0.26, 0.014, 0.011, point=0.05), 0.0110, 0.0065, guard=0.08, pommel=0.015)
sword("combat-knife", "コンバットナイフ", "ironSword", 0.125, saber(0.125, 0.18, 0.032, 0.030, 0.0, point=0.06, clip=0.6), 0.0075, 0.016, guard=0.058)

# 七支刀: 幹の左右に 3 本ずつ枝。
_b, _t = double(0.18, 0.60, 0.030, 0.024)
_br = []
for i, x in enumerate((0.27, 0.36, 0.45, 0.54, 0.63)):
    s = 1 if i % 2 == 0 else -1
    _br.append(plate("iron", [(x, 0), (x + .03, 0), (x + .055, s * .045), (x + .10, s * .065), (x + .035, s * .062)], 0.0075, 0.014))
add("shichishito", "七支刀", "ironSword", 0.08, (0, 0.16), _t, rod("leather", 0, 0.16, 0.0127), box("iron", 0.09, 0, 0.17, 0.0107, 0.0107), box("iron", 0.18, 0, 0.05, 0.0179, 0.0107), plate("iron", _b, 0.0075, 0.014), *_br)
# 竹刀・木の剣・鋸・チェーンの無い身近な刃物。
add("shinai", "竹刀", "katana", 0.236, (0, 0.27), (1.15, 0), rod("bamboo", 0, 1.15, 0.0145, 0.0115), rod("leather", 0.0, 0.27, 0.0145, 0.0142), rod("leather", 1.10, 1.15, 0.0142), rod("leather", 0.272, 0.279, 0.037), rod("leather", 0.86, 0.89, 0.0142), flex=250)  # 割り竹 4 枚: 曲げ剛性 ≈ 40 N·m²、握りから物打ちまで 0.8 m の片持ち 3EI/L³ ≈ 230 N/m
sword("nokogiri", "大鋸（のこ）", "ironSword", 0.15, ([(0.15, .020)] + [(0.20, .028), (0.62, .055), (0.62, -.030)] + [(0.62 - .03 * k, -.030 + (.012 if k % 2 else 0)) for k in range(1, 14)] + [(0.15, -.018)], (0.62, 0.0)), 0.0040, None, core="wood", grip_r=0.0145)


# ── 斧・鎚・棍棒（片手・両手） ────────────────────────────────────────────
def hafted(id, name, handling, length, grip, tip, *head, r=0.0145, wrap=0.0, handle_to=None, haft="wood", cell=None):
    parts = [rod(haft, 0, length, r)]
    if wrap:
        parts.append(rod("leather", 0.0, wrap, r + 0.003))
    add(id, name, handling, grip, (0, handle_to or length * 0.6), tip, *parts, *head, cell=cell)


def bit(x, reach, w0, w1, up=0.03, t=0.009, bevel=0.03, s=-1, drop=0.0):
    """斧の刃: x の所から s の側（−1 = 刃の側）へ reach 出て、縁の幅 w1。drop = 下（手元）へ伸びる顎。"""
    n = 6
    edge = [(x + w1 / 2 - (w1 + drop) * i / n, s * (reach - 0.012 * (2 * i / n - 1) ** 2)) for i in range(n + 1)]
    return plate("iron", [(x + w0 / 2, -s * up), (x + w0 / 2, s * 0.02)] + edge + [(x - w0 / 2, s * 0.02), (x - w0 / 2, -s * up)], t, bevel)


def socket(x, sx=0.06, sy=0.042, sz=0.034):
    return box("iron", x, 0, sx, sy, sz)


hafted("hatchet", "手斧", "club", 0.42, 0.05, (0.38, -0.085), bit(0.38, 0.09, 0.05, 0.085, t=0.0085), socket(0.38, 0.05, 0.036, 0.030), handle_to=0.26)
hafted("tomahawk", "トマホーク", "club", 0.50, 0.05, (0.46, -0.085), bit(0.46, 0.09, 0.04, 0.07, t=0.008), socket(0.46, 0.045), plate("iron", [(0.475, .015), (0.445, .015), (0.455, .085)], 0.0115), handle_to=0.30)
hafted("francisca", "フランキスカ", "club", 0.44, 0.05, (0.42, -0.10), plate("iron", [(0.40, .028), (0.435, .028), (0.445, -.02), (0.485, -.10), (0.44, -.112), (0.385, -.098), (0.395, -.02)], 0.009, 0.03), socket(0.418, 0.04), handle_to=0.26)
hafted("bearded-axe", "髭斧", "club", 0.60, 0.05, (0.54, -0.115), bit(0.55, 0.12, 0.05, 0.08, drop=0.05, t=0.008), socket(0.55, 0.05), handle_to=0.32)
hafted("dane-axe", "デーンアックス", "katana", 1.30, 0.44, (1.22, -0.165), bit(1.22, 0.17, 0.05, 0.22, t=0.0075), socket(1.22, 0.055), handle_to=0.9)
hafted("battle-axe", "バトルアックス", "katana", 0.95, 0.34, (0.86, -0.125), bit(0.86, 0.13, 0.06, 0.17), bit(0.86, 0.13, 0.06, 0.17, s=1), socket(0.86, 0.075), wrap=0.42, handle_to=0.66)
hafted("masakari", "鉞（まさかり）", "katana", 1.00, 0.36, (0.90, -0.165), bit(0.90, 0.17, 0.06, 0.20, t=0.0095), socket(0.90, 0.07), handle_to=0.7)
hafted("fire-axe", "消防斧", "katana", 0.92, 0.34, (0.84, -0.115), bit(0.84, 0.12, 0.05, 0.11, t=0.0115), socket(0.84, 0.055), plate("iron", [(0.865, .015), (0.815, .015), (0.825, .12), (0.842, .13)], 0.0125), handle_to=0.66)
hafted("bardiche", "バルディッシュ", "katana", 1.36, 0.55, (1.30, -0.09), plate("iron", [(0.86, -.012), (0.90, -.055), (1.00, -.088), (1.15, -.10), (1.30, -.092), (1.44, -.045), (1.52, .02), (1.40, -.004), (1.32, -.012)], 0.0085, 0.024), socket(0.92, 0.05, 0.036, 0.034), socket(1.30, 0.05, 0.036, 0.034), handle_to=0.80)
hafted("ono-splitter", "薪割り斧", "katana", 0.90, 0.34, (0.82, -0.105), bit(0.82, 0.11, 0.06, 0.09, t=0.032, bevel=0.07), socket(0.82, 0.065, 0.06, 0.036), handle_to=0.62)

hafted("war-hammer", "ウォーハンマー", "club", 0.62, 0.05, (0.57, -0.06), box("iron", 0.57, -0.035, 0.038, 0.06, 0.038), plate("iron", [(0.588, .01), (0.552, .01), (0.560, .10), (0.566, .11)], 0.0125), socket(0.57, 0.045, 0.036, 0.036), rod("iron", 0.60, 0.68, 0.0075, 0.003), handle_to=0.34)
hafted("great-hammer", "両手鎚", "bat", 0.95, 0.30, (0.88, -0.075), box("iron", 0.88, -0.01, 0.055, 0.14, 0.055), wrap=0.36, handle_to=0.62)
hafted("sledgehammer", "大ハンマー", "bat", 0.90, 0.28, (0.85, -0.08), box("iron", 0.85, 0, 0.055, 0.17, 0.055), handle_to=0.62)
hafted("kizuchi", "大木槌", "bat", 0.95, 0.30, (0.86, -0.13), {"shape": "rod", "material": "wood", "from": [0.86, -0.13, 0], "to": [0.86, 0.13, 0], "radius": 0.066}, handle_to=0.62, cell=0.0052)
hafted("kine", "杵", "bat", 1.05, 0.32, (0.92, -0.20), {"shape": "rod", "material": "wood", "from": [0.92, -0.21, 0], "to": [0.92, 0.17, 0], "radius": 0.046}, handle_to=0.66, cell=0.0052)
hafted("hammer", "金槌", "club", 0.34, 0.05, (0.31, -0.05), box("iron", 0.31, -0.012, 0.030, 0.085, 0.030), handle_to=0.22, r=0.0135)
hafted("mace", "メイス", "club", 0.62, 0.05, (0.57, -0.045), *[plate("iron", [(0.49, s * .008), (0.53, s * .048), (0.60, s * .048), (0.64, s * .008)], 0.0075) for s in (1, -1)], *[box("iron", 0.565, 0, 0.09, 0.0107, 0.085)], rod("iron", 0.47, 0.65, 0.0165), haft="iron", r=0.0095, wrap=0.16, handle_to=0.34)
hafted("morningstar", "モーニングスター", "club", 0.66, 0.05, (0.60, -0.045), ball("iron", 0.60, 0.042), *[{"shape": "rod", "material": "iron", "from": [0.60, 0, 0], "to": [r4(0.60 + dx), r4(dy), r4(dz)], "radius": 0.010, "endRadius": 0.003} for dx, dy, dz in ((0.075, 0, 0), (0, .075, 0), (0, -.075, 0), (0, 0, .075), (0, 0, -.075), (.052, .052, 0), (.052, -.052, 0), (-.05, .05, 0), (-.05, -.05, 0))], handle_to=0.34)
hafted("kanabo", "金砕棒", "bat", 1.15, 0.36, (1.10, -0.04), rod("wood", 0.40, 1.15, 0.018, 0.040), *[rod("iron", x, x + 0.018, r) for x, r in ((0.62, .034), (0.76, .038), (0.90, .041), (1.04, .044))], rod("iron", 1.13, 1.15, 0.041), r=0.017, handle_to=0.48)
hafted("tetsubo", "鉄棒", "bat", 1.00, 0.32, (0.95, -0.012), rod("iron", 0.36, 1.00, 0.013, 0.021), haft="iron", r=0.0125, wrap=0.38, handle_to=0.5)
hafted("shillelagh", "シレイラ", "club", 0.72, 0.06, (0.68, -0.04), ball("wood", 0.68, 0.046), rod("wood", 0.3, 0.68, 0.0145, 0.021), handle_to=0.36)
hafted("nail-bat", "釘バット", "bat", 0.86, 0.12, (0.82, -0.033), rod("wood", 0.30, 0.86, 0.015, 0.034), ball("wood", 0.012, 0.024), *[{"shape": "rod", "material": "iron", "from": [r4(x), 0, 0], "to": [r4(x), r4(dy), r4(dz)], "radius": 0.0045} for x, dy, dz in ((.62, .055, 0), (.62, -.055, 0), (.67, 0, .056), (.67, 0, -.056), (.72, .058, 0), (.72, -.058, 0), (.77, 0, .06), (.77, 0, -.06), (.82, .062, 0), (.82, -.062, 0))], r=0.0148, handle_to=0.30)
hafted("metal-bat", "鋼鉄バット", "bat", 0.84, 0.12, (0.80, -0.026), rod("iron", 0.30, 0.84, 0.0125, 0.033, hollow=0.0066), rod("iron", 0.832, 0.84, 0.031), ball("iron", 0.010, 0.0215), haft="iron", r=0.0125, wrap=0.26, handle_to=0.29)
add("cricket-bat", "クリケットバット", "bat", 0.13, (0, 0.27), (0.85, -0.05), rod("wood", 0, 0.32, 0.0165), box("wood", 0.58, 0, 0.56, 0.108, 0.034), cell=0.0045)
hafted("golf-club", "ゴルフクラブ", "bat", 1.02, 0.15, (1.005, -0.07), box("iron", 1.00, -0.035, 0.040, 0.085, 0.028), haft="iron", r=0.0068, wrap=0.28, handle_to=0.27)
hafted("hockey-stick", "ホッケースティック", "bat", 1.10, 0.30, (1.12, -0.17), plate("wood", [(1.06, .014), (1.10, .014), (1.16, -.20), (1.10, -.21)], 0.0178), r=0.0145, handle_to=0.6)
add("iron-pipe", "鉄パイプ", "bat", 0.13, (0, 0.40), (0.88, -0.013), rod("iron", 0, 0.88, 0.0165, hollow=0.0066))
add("crowbar", "バール", "club", 0.06, (0, 0.36), (0.716, -0.05), rod("iron", 0, 0.70, 0.0095), rod("iron", 0.69, 0.715, 0.0095, 0.007, y1=-0.065), box("iron", 0.70, -0.02, 0.0179, 0.05, 0.0179))
add("wrench", "大型レンチ", "club", 0.06, (0, 0.30), (0.56, -0.02), rod("iron", 0, 0.48, 0.0115), plate("iron", [(0.45, .014), (0.50, .042), (0.585, .042), (0.585, .016), (0.53, .014), (0.53, -.014), (0.585, -.016), (0.585, -.042), (0.50, -.042), (0.45, -.014)], 0.0180))
add("frying-pan", "フライパン", "club", 0.05, (0, 0.17), (0.40, -0.11), rod("wood", 0, 0.17, 0.0135), box("iron", 0.15, 0, 0.24, 0.0179, 0.0107), plate("iron", [(0.36 + .125 * math.cos(a * math.pi / 8), .125 * math.sin(a * math.pi / 8)) for a in range(16)], 0.0060))
add("shovel", "スコップ", "katana", 0.36, (0.03, 0.62), (0.98, 0), rod("wood", 0, 0.74, 0.0145), box("wood", 0.012, 0, 0.024, 0.11, 0.024), rod("iron", 0.62, 0.80, 0.017), plate("iron", [(0.74, .10), (0.90, .10), (0.96, .06), (0.985, 0), (0.96, -.06), (0.90, -.10), (0.74, -.10)], 0.0060, 0.012))
hafted("pickaxe", "つるはし", "katana", 0.90, 0.34, (0.84, -0.26), plate("iron", [(0.88, 0), (0.86, .15), (0.815, .28), (0.835, .14), (0.84, 0), (0.835, -.14), (0.815, -.28), (0.86, -.15)], 0.0179), socket(0.86, 0.05, 0.05, 0.036), handle_to=0.62)
hafted("hoe", "鍬", "katana", 1.10, 0.42, (1.06, -0.24), plate("iron", [(1.09, .01), (1.065, .01), (1.035, -.24), (1.055, -.245)], 0.07), socket(1.07, 0.05, 0.04, 0.05), handle_to=0.75, cell=0.0045)
add("oar", "櫂", "bat", 0.42, (0, 0.80), (1.52, -0.05), rod("wood", 0, 1.15, 0.0175), plate("wood", [(1.05, .02), (1.16, .062), (1.50, .068), (1.56, .04), (1.56, -.04), (1.50, -.068), (1.16, -.062), (1.05, -.02)], 0.0235), cell=0.0047)
add("rolling-pin", "麺棒", "club", 0.05, (0, 0.10), (0.44, 0), rod("wood", 0, 0.46, 0.0135), rod("wood", 0.09, 0.44, 0.027))
add("glass-bottle", "一升瓶", "club", 0.05, (0, 0.10), (0.38, -0.045), rod("glass", 0, 0.14, 0.0135), rod("glass", 0.10, 0.18, 0.0135, 0.050, hollow=0.0085), rod("glass", 0.178, 0.40, 0.050, hollow=0.0085), rod("glass", 0.391, 0.40, 0.050), cell=0.0045)
add("baton", "警棒", "club", 0.06, (0, 0.16), (0.60, 0), rod("leather", 0, 0.16, 0.0145), rod("iron", 0.0, 0.60, 0.0085), ball("iron", 0.602, 0.0125))
add("jitte", "十手", "club", 0.07, (0, 0.13), (0.46, 0), rod("leather", 0, 0.13, 0.0135), rod("iron", 0, 0.46, 0.0085), box("iron", 0.16, -0.018, 0.0143, 0.04, 0.0143), rod("iron", 0.155, 0.22, 0.0068, y0=-0.034))
add("steel-whip", "鉄鞭", "club", 0.07, (0, 0.14), (0.86, 0), rod("leather", 0, 0.14, 0.0145), rod("iron", 0, 0.88, 0.0095), *[rod("iron", 0.18 + .06 * i, 0.192 + .06 * i, 0.0145) for i in range(12)])
add("electric-guitar", "エレキギター", "bat", 0.13, (0, 0.44), (0.86, -0.12), rod("wood", 0, 0.56, 0.0175), box("wood", -0.05, 0, 0.12, 0.06, 0.018), plate("wood", [(0.52, .03), (0.50, .11), (0.58, .15), (0.68, .12), (0.80, .16), (0.90, .13), (0.93, 0), (0.90, -.14), (0.80, -.17), (0.68, -.12), (0.58, -.13), (0.54, -.03)], 0.036), box("iron", 0.78, 0, 0.05, 0.08, 0.044), cell=0.0060)
add("anchor", "錨", "bat", 0.24, (0.03, 0.50), (0.78, -0.17), rod("iron", 0, 0.80, 0.0125), box("iron", 0.012, 0, 0.018, 0.09, 0.018), plate("iron", [(0.82, .02), (0.80, .10), (0.72, .19), (0.66, .215), (0.70, .16), (0.755, .08), (0.765, 0), (0.755, -.08), (0.70, -.16), (0.66, -.215), (0.72, -.19), (0.80, -.10), (0.82, -.02)], 0.0179), cell=0.0045)
add("street-sign", "道路標識", "katana", 0.40, (0, 0.75), (1.20, -0.13), rod("iron", 0, 1.18, 0.0145, hollow=0.0066), plate("iron", [(1.10 + .16 * math.cos((a + .5) * math.pi / 4), .16 * math.sin((a + .5) * math.pi / 4)) for a in range(8)], 0.0060), box("iron", 1.10, 0, 0.16, 0.030, 0.018))
add("kama", "鎌", "club", 0.05, (0, 0.30), (0.43, -0.20), rod("wood", 0, 0.46, 0.0135), socket(0.435, 0.036, 0.034, 0.030), plate("iron", [(0.450, .012), (0.455, -.06), (0.435, -.14), (0.385, -.215), (0.405, -.14), (0.418, -.06), (0.418, .012)], 0.0078, 0.014))
hafted("scythe", "大鎌", "katana", 1.45, 0.55, (1.36, -0.36), plate("iron", [(1.43, .02), (1.445, -.10), (1.42, -.22), (1.36, -.33), (1.27, -.395), (1.335, -.30), (1.375, -.20), (1.39, -.10), (1.375, .02)], 0.0085, 0.02), socket(1.40, 0.075, 0.042, 0.036), r=0.0155, handle_to=0.95)
add("umbrella", "鉄骨の傘", "ironSword", 0.08, (0, 0.16), (0.92, 0), rod("wood", 0, 0.16, 0.0145), rod("iron", 0, 0.92, 0.0068), rod("leather", 0.20, 0.80, 0.022, 0.0115))


# ── 長柄（六尺棒・杖の振り方） ─────────────────────────────────────────────
def pole(id, name, length, tip, *head, r=0.0155, haft="wood", butt=True, handle_from=0.0, handle_to=None, cell=None):
    """長柄: 右手が柄の後ろの端（拳 1 つぶん内側）、左手はその 52 cm 前（六尺棒の基本の構えと同じ。WeaponDesign.TwoHandGrips）。"""
    parts = [rod(haft, 0, length, r)]
    if butt:
        parts.append(rod("iron", 0, 0.03, r + 0.002))
    add(id, name, "staff", handle_from + 0.03, (handle_from, handle_to or length - 0.14), tip, *parts, *head, cell=cell)


def spear(x, length, wide, t=0.0115, bevel=0.018):
    pts, tip = double(x, length, wide * 0.55, wide * 0.55, point=length * 0.45, leaf=wide * 0.22)
    return plate("iron", pts, t, bevel)


def ferrule(x, r=0.0185, n=0.09):
    return rod("iron", x - n, x + 0.02, r, 0.012)


pole("su-yari", "素槍", 1.72, (2.00, 0), ferrule(1.72), spear(1.72, 0.28, 0.034))
pole("jumonji-yari", "十文字槍", 1.66, (1.95, 0), ferrule(1.66), spear(1.66, 0.29, 0.032), plate("iron", [(1.745, 0), (1.77, .05), (1.815, .125), (1.775, .10), (1.715, 0), (1.775, -.10), (1.815, -.125), (1.77, -.05)], 0.0115, 0.014))
pole("naginata", "薙刀", 1.45, (1.96, 0.045), ferrule(1.45), plate("iron", saber(1.44, 0.52, 0.032, 0.040, 0.05, point=0.09, clip=0.2)[0], 0.0085, 0.02), rod("iron", 1.43, 1.44, 0.032))
pole("guandao", "青龍偃月刀", 1.35, (1.90, 0.02), ferrule(1.35, 0.021), plate("iron", [(1.34, .02), (1.44, .035), (1.50, .085), (1.55, .05), (1.75, .06), (1.92, .035), (1.86, -.055), (1.72, -.095), (1.56, -.09), (1.42, -.045), (1.34, -.02)], 0.0085, 0.024), rod("iron", 1.33, 1.342, 0.036), r=0.0165)
pole("fangtian-ji", "方天戟", 1.62, (1.95, 0), ferrule(1.62), spear(1.62, 0.33, 0.034), box("iron", 1.68, -0.035, 0.0179, 0.075, 0.0107), box("iron", 1.80, -0.03, 0.0179, 0.065, 0.0107), plate("iron", [(1.90, -.075), (1.84, -.095), (1.74, -.10), (1.64, -.095), (1.58, -.075), (1.65, -.062), (1.74, -.058), (1.83, -.062)], 0.0085, 0.018))
pole("halberd", "ハルバード", 1.65, (1.96, 0), ferrule(1.66), spear(1.66, 0.30, 0.032), bit(1.57, 0.15, 0.09, 0.17, t=0.0085), plate("iron", [(1.60, .01), (1.545, .01), (1.545, .09), (1.532, .125), (1.545, .125), (1.58, .09)], 0.0115), socket(1.57, 0.12, 0.036, 0.036), handle_to=1.40)
pole("glaive", "グレイヴ", 1.45, saber(1.44, 0.52, 0.045, 0.040, 0.01, point=0.13, clip=0.4, belly=0.012)[1], ferrule(1.45), plate("iron", saber(1.44, 0.52, 0.045, 0.040, 0.01, point=0.13, clip=0.4, belly=0.012)[0], 0.0085, 0.022))
pole("partisan", "パルチザン", 1.60, (1.98, 0), ferrule(1.60), spear(1.60, 0.38, 0.048), plate("iron", [(1.60, 0), (1.64, .035), (1.72, .085), (1.69, .02), (1.69, -.02), (1.72, -.085), (1.64, -.035)], 0.0115, 0.016))
pole("trident", "三叉槍", 1.62, (1.93, 0), ferrule(1.62), box("iron", 1.645, 0, 0.0285, 0.17, 0.0179), *[plate("iron", [(1.655, y - .009), (1.655, y + .009), (1.85, y + .014), (e, y + .004), (e, y - .004), (1.85, y - .014)], 0.0115, 0.012) for y, e in ((0, 1.93), (.072, 1.90), (-.072, 1.90))])
pole("bill-hook", "ビル", 1.55, (1.95, 0), ferrule(1.55), plate("iron", [(1.54, .018), (1.70, .022), (1.76, .07), (1.80, .024), (1.95, .0), (1.84, -.018), (1.86, -.075), (1.80, -.105), (1.795, -.055), (1.72, -.036), (1.54, -.018)], 0.0085, 0.018))
pole("lucerne-hammer", "ルツェルンハンマー", 1.60, (1.60, -0.10), ferrule(1.62), spear(1.62, 0.28, 0.022), box("iron", 1.60, -0.05, 0.043, 0.10, 0.043), plate("iron", [(1.625, .01), (1.575, .01), (1.590, .11), (1.60, .13)], 0.0125), socket(1.60, 0.06))
pole("sasumata", "刺又", 1.65, (1.86, 0.10), ferrule(1.65), plate("iron", [(1.65, .02), (1.69, .07), (1.77, .12), (1.88, .13), (1.88, .108), (1.78, .095), (1.72, .05), (1.70, 0), (1.72, -.05), (1.78, -.095), (1.88, -.108), (1.88, -.13), (1.77, -.12), (1.69, -.07), (1.65, -.02)], 0.0115))
pole("pitchfork", "ピッチフォーク", 1.48, (1.80, 0.03), ferrule(1.48), box("iron", 1.52, 0, 0.0179, 0.20, 0.0143), *[rod("iron", 1.515, 1.80, 0.0068, 0.0035, y0=y) for y in (-.09, -.03, .03, .09)], rod("iron", 1.47, 1.53, 0.012))
pole("yuegachan", "月牙杖", 1.62, (1.80, 0.10), ferrule(1.62), plate("iron", [(1.62, .02), (1.68, .06), (1.75, .105), (1.86, .13), (1.80, .085), (1.745, .04), (1.73, 0), (1.745, -.04), (1.80, -.085), (1.86, -.13), (1.75, -.105), (1.68, -.06), (1.62, -.02)], 0.0085, 0.02), plate("iron", [(0.12, .02), (0.05, .05), (-.05, .075), (-.05, -.075), (0.05, -.05), (0.12, -.02)], 0.0085, 0.018), butt=False, handle_from=0.14)
pole("iron-staff", "鉄の六尺棒", 1.70, (1.68, 0), haft="iron", r=0.0130, butt=False, handle_to=1.60)
add("bamboo-spear", "竹槍", "staff", 0.03, (0, 1.6), (1.95, 0), rod("bamboo", 0, 1.76, 0.0175), rod("bamboo", 1.75, 1.95, 0.0175, 0.004))
pole("battle-ram-pole", "丸太杭", 1.50, (1.48, 0), rod("wood", 0.95, 1.38, 0.018, 0.045), rod("wood", 1.38, 1.50, 0.045, 0.012), r=0.018, butt=False, handle_to=0.92, cell=0.0050)
pole("monk-spade-rake", "鉄の熊手", 1.52, (1.60, -0.10), ferrule(1.52), box("iron", 1.545, 0, 0.0215, 0.26, 0.0179), *[rod("iron", 1.545, 1.60, 0.0068, 0.004, y0=y, y1=y) for y in (-.12, -.072, -.024, .024, .072, .12)])
pole("short-spear", "手槍", 1.10, (1.36, 0), ferrule(1.10), spear(1.10, 0.26, 0.034))
pole("boar-spear", "猪槍", 1.42, (1.76, 0), ferrule(1.42), spear(1.42, 0.34, 0.046), box("iron", 1.40, 0, 0.0179, 0.15, 0.0179))
pole("cane", "鉄芯のステッキ", 0.95, (0.94, 0), rod("iron", 0, 0.95, 0.0068), rod("iron", 0.91, 0.95, 0.0145), ball("iron", 0.018, 0.028), r=0.0125, butt=False, handle_to=0.80)
pole("ankus", "象使いの鉤", 1.05, (1.24, 0), ferrule(1.05), spear(1.05, 0.19, 0.024), plate("iron", [(1.10, 0), (1.13, -.05), (1.09, -.095), (1.02, -.10), (1.065, -.078), (1.095, -.05), (1.07, 0)], 0.0115))
pole("torch-pole", "提灯竿", 1.60, (1.58, 0), rod("wood", 1.38, 1.58, 0.032, hollow=0.0085), rod("iron", 1.37, 1.385, 0.032), rod("iron", 1.57, 1.585, 0.032), haft="bamboo", r=0.0155, butt=False, handle_to=1.30)
pole("quarterstaff-iron", "鉄輪の長杖", 1.55, (1.53, 0), rod("iron", 1.46, 1.55, 0.0195), rod("iron", 0, 0.09, 0.0195), r=0.0165, butt=False, handle_to=1.44)

if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for old in OUT.glob("*.json"):
        if old.stem not in ALL:
            old.unlink()
    for id, w in ALL.items():
        head = {k: v for k, v in w.items() if k != "parts"}
        text = json.dumps(head, ensure_ascii=False)[:-1] + ',\n  "parts": [\n' + ",\n".join("    " + json.dumps(p, ensure_ascii=False) for p in w["parts"]) + "\n  ]\n}\n"
        (OUT / f"{id}.json").write_text(text, encoding="utf-8", newline="\n")
    print(len(ALL), "weapons")
