"""試合の記録（fight.Fight）から、番組が言ってよい事を番号つきの事実の文にする。解析の題材（どの場面を・どの順に見せるか）もここで選ぶ。

事実の文だけが、語りの根拠になる。語りの書き手（words.py）は番号を引いて話し、機械が数・部位・左右・名前を事実と照らす。
見えることは時刻つきの出来事（events）、体の中のことは題材（topics）の事実にする。推定は「推定」と書く。
"""
import re

import numpy as np
import cup  # noqa: E402

from fight import LIMITS, PARTS, SIDES, on_head, where  # noqa: F401
from record import MOVES, ZONES, gap

ORGANS = {"heart": "心臓", "lung": "肺", "liver": "肝臓", "gut": "腸"}
FOE = {"red": "blue", "blue": "red"}
ROOT_NAME = {"UpperArm": "肩", "Thigh": "腰", "Forearm": "ひじ", "Shin": "ひざ", "Hand": "手首", "Foot": "足首", "Head": "首"}   # 離れた部位の、つなぎ目の名
GAUGE = {"MEN": "面", "KOTE": "小手", "DO": "胴", "TSUKI": "突き", "HANSOKU": "反則"}  # HANSOKU は、相手の反則 2 回で入った一本
FOUL = {"DROP": "手の武器を落とした", "OUT": "白線の外に出た"}
BIG = 12.0       # weight がこの値から「大きな当たり」
SMALL = 3.0      # これより軽い当たりは、出来事の一覧に入れない


JOULES = ("ivf", "wvc")  # 当たりの数字を、速さでなくエネルギー（J）で見せる団体


def power(org, x):
    """当たり 1 発の数字 (値, 単位)。J は、当たった点に乗った重さと速さから出る、記録のエネルギー。"""
    return (round(x["energy"]), "J") if org in JOULES else (kmh(x["speed"]), "km/h")


def kmh(speed):
    return round(speed * 3.6)


def tenths(x):
    return "ほぼゼロ" if x < .03 else "1 割未満" if x < .095 else f"{round(x * 10)} 割"


def litres(ml):
    return f"{ml / 1000:.1f} リットル" if ml >= 950 else f"{round(ml / 10) * 10:.0f} ミリリットル"


def limb(q):
    """離れた手足の、見たままの呼び名。"""
    name, side = {"UpperArm": "腕", "Thigh": "脚", "Forearm": "前腕から先", "Shin": "すねから先", "Hand": "手", "Foot": "足", "Head": "頭"}[q["part"]], {"L": "左", "R": "右"}.get(q["side"], "")
    return side + ("の" if "から先" in name else "") + name


def lost(x):
    """当たりで断たれた手足の呼び名。"""
    part, side = x["severed"][0]
    return limb({"part": part, "side": side})


def culprits(m):
    """意識を下げている物（その時刻の体 m から）: 脳の酸素不足・脳しんとう・脳の損傷。"""
    return "と".join([k for k, v in (("脳の酸素不足", 1 - m["brain_work"]), ("脳しんとう", m["concussion"]), ("脳の損傷", 1 - m["brain_tissue"])) if v > .12]) or "測った値の中には無い"


CORE = "腹の働きが落ちると、意識があっても体を支える力（体の張り）が抜けて、膝が折れる。"


def spot(x):
    """当たった所の呼び名。急所の名前があればそれを、手足なら左右をつける。"""
    m = x["main"]
    if m["part"] in ("Head", "Face"):
        return {"Temple": "こめかみ", "Chin": "あご", "Nose": "鼻", "Eye": "目", "Neck": "首"}.get(m["zone"], "頭")
    if x["kind"] == "fist":
        return ZONES.get(m["zone"], where(m["part"], m["side"]))
    return where(m["part"], m["side"])


def source(f, side, part, x=None):
    """血の出ている所の呼び名。頭の部位の出血は首の頸動脈、胸の上の方の動脈は首の付け根の近く。"""
    if part[0] == "Head" and max(np.asarray(f.wounds[(side, *part)].v["bleed_ml_s"], float)) > 20:
        return "首"
    if part[0] == "Chest" and x and x["high"].get("Chest", 0) > .3:
        return "胸の上"
    return where(*part)


SHAFT = "柄での打ち"


def head_span(name, length):
    """武器の先から何 m までが、刃や金属の頭か。端から端まで同じ材質の武器（棒・バット・竹槍）や、形の分からない武器は None。"""
    from look import shape_of
    shape = shape_of(name)[0]
    if not shape or max(abs(p[1]) for _, q in shape for p in q) > .2:  # つるはしのように頭が横へ長い武器は、軸に沿った長さでは見分けられない
        return None
    parts = [(stuff, min(p[0] for p in q), max(p[0] for p in q)) for stuff, q in shape]
    a, z = min(p[1] for p in parts), max(p[2] for p in parts)
    heads = [p for p in parts if p[0] in ("iron", "light") and p[1] > a + .06 * (z - a)]  # 柄尻の金具と、柄の中の芯は数えない
    if not heads or all(p[0] == "iron" for p in parts):
        return None
    return (z - min(p[1] for p in heads)) * length / (z - a)


def on_shaft(f, x, at):
    """武器の先から at [m] の所は、柄か（刃や頭より手元か）。"""
    w = f.people[x["by"]]["weapon"]
    span = head_span(f.weapon_name(x["by"]), w["lengthM"]) if w else None
    return span is not None and at is not None and at > span + .05


def manner(f, x):
    """当たり方: 突き・斬り・平打ち・潰す打撃・柄での打ち。向きの角度は記録の値（刃筋のずれ・振りの向きと武器の軸の角）。"""
    m, w = x["main"], f.people[x["by"]]["weapon"]
    if x["kind"] == "fist" or not w or m["axis"] is None:
        return "打撃"
    if on_shaft(f, x, m["from_tip"]):
        return SHAFT
    along = min(m["axis"], 180 - m["axis"])
    if along < 30:
        return "突き"
    if w["blunt"]:
        return "潰す打撃"
    return "刃の立った斬り" if m["edge"] <= 30 else "刃の背での打ち" if m["edge"] >= 120 else "刃の寝た打ち" if m["edge"] >= 60 else "刃の少し寝た斬り"


# ---- 生の区間: 画面で見える出来事 ----
def events(f):
    """[(時刻, 重み, 文, 赤青)] を時刻の順に。重みは 3 決着や転倒・2 大きい・1 普通・0 小さい。"""
    n, out = f.names, []
    for x in f.blows:
        if x["weight"] < SMALL:
            continue
        extra = []
        if x["severed"]:
            extra.append(f"{n[x['to']]}の{lost(x)}が断たれた")
        snapped = list(dict.fromkeys(k["part"] for k in x["breaks"] if k["what"] == "骨" and k["part"]))
        if snapped:
            extra.append(f"{'と'.join(snapped)}が折れた")
        if x["disarmed"]:
            extra.append(f"{n[x['to']]}が武器を手放した")
        if x["bleed"] > 8:
            part = max(x["wounds"], key=x["wounds"].get)
            extra.append(f"{source(f, x['to'], part, x)}から血が噴き出した")
        elif x["kind"] == "weapon" and x["ml"] > 60:
            extra.append("深く入った")
        if x["mind"][0] - x["mind"][1] > .25 and x["shake"] > .05:
            extra.append(f"{n[x['to']]}の意識が大きく落ちた")
        out.append((x["t"], 3 if x["severed"] else 2 if x["weight"] > BIG else 1, f"{n[x['by']]}の{x['tool']}が{n[x['to']]}の{spot(x)}へ" + (f"（{manner(f, x)}・時速 {kmh(x['speed'])} キロ）" if x["kind"] == "weapon" else f"（時速 {kmh(x['speed'])} キロ）") + ("。" + "。".join(extra) if extra else ""), x["by"]))
    for i, (t, who, _) in enumerate(f.b.parries):
        if not any(w == who and 0 < t - s < .5 for s, w, _ in f.b.parries[:i]):
            out.append((t, 1, f"{n[who]}が相手の武器を受け止めた", who))
    for t, who, note in f.b.near:
        g = gap(note)
        if g and g[1] <= 12:
            out.append((t, 1, f"{n[who]}が外した。{g[0]}まで {g[1]} センチ", who))
    out += [(t + .01, 1, f"{n[who]}は、相手が打ちに来たところへ合わせて当てた", who) for t, who in f.b.counters]
    for q in f.losses:
        if q["blow"] is None:
            out.append((q["t"], 3, f"{n[q['who']]}の{limb(q)}が体から離れて落ちた" + ("。自分の武器の刃が、自分の体に当たっていた" if q["own"] else "。2 人の武器が激しくぶつかった瞬間だった" if q["clash"] else ""), FOE[q["who"]]))
    for x in f.broke:
        out.append((x["t"], 3, f"{n[x['who']]}の{f.people[x['who']]['gear']}が壊れて 2 つに分かれた。{x['was']:.1f} キロのうち、手に残ったのは {x['left']:.1f} キロ", FOE[x["who"]]))
    for d in f.b.downs:
        out.append((d["t"], 3, f"{n[d['who']]}が倒れた", d["who"]))
        if d["up"]:
            out.append((d["up"], 3, f"{n[d['who']]}が立ち上がった" + (f"（カウント {d['count']}）" if d["count"] else ""), d["who"]))
    for t, who, name, good in f.points():
        if who and name != "AIUCHI":
            out.append((t, 3, f"{n[FOE[who]]}の反則が 2 回になり、{n[who]}に一本" if good and name == "HANSOKU" else f"{n[who]}の{GAUGE.get(name, name)}に一本" if good else f"{n[who]}に反則。{FOUL.get(name, name)}", who))
    for i, (a, _) in enumerate(f.rounds):
        out.append((a, 2, "試合開始" if f.org == "vkf" else f"第 {i + 1} ラウンド開始", None))
    return sorted(out, key=lambda e: e[0])


def state(f, t):
    """その時刻の 2 人の様子（見て分かる範囲と、中継が測っている値）。"""
    rows = []
    for s in SIDES:
        v = f.mind(s, t)
        parts = [where(p, k) for (who, p, k), w in f.wounds.items() if who == s and w.at(t)["attached"] == 0 and w.t[0] <= t]
        rows.append(f"{f.names[s]}: 意識 {tenths(v['consciousness'])}・失った血 {litres(v['blood_lost_ml'])}（全体の {tenths(v['blood_lost'])}）" + (f"・失った部位 {'と'.join(parts)}" if parts else "") + ("" if v["armed"] or not f.people[s]["weapon"] else "・武器を持っていない") + ("・倒れている" if any(d["who"] == s and d["t"] <= t and (d["up"] or 1e9) > t for d in f.b.downs) else ""))
    return " / ".join(rows)


# ---- 解析の題材 ----
class Facts:
    def __init__(self):
        self.rows = []

    def add(self, text, **values):
        self.rows.append({"id": len(self.rows) + 1, "text": text} | values)
        return len(self.rows)


def organs_hit(f, x):
    """当たりで落ちた、臓器の働き {名前: (前, 後)}。働きは、神経の反射・傷み・削られた量を合わせた値（1 = いつもどおり）。壊れた割合ではない。"""
    v, out = f.vitals[x["to"]], {}
    if x["kind"] == "fist" and on_head(x):
        return out  # 頭への拳では、腹や胸の働きは変わらない（前の当たりの反射が、続いているだけ）
    a = v.at(x["t"] - .05)
    for k, name in ORGANS.items():
        z = float(v.span(k, x["t"], x["last"] + .6).min())
        if a[k] - z > .04:
            out[name] = (float(a[k]), z)
    return dict(sorted(out.items(), key=lambda r: r[1][1] - r[1][0]))


def shares(f, x):
    """部位ごとに失った皮膚・筋肉・骨の割合 [(部位, 側, {皮膚: .., 筋肉: .., 骨: ..})]。量の多い順。"""
    out = []
    for (part, side), g in x["cut"].items():
        w = f.wounds.get((x["to"], "Head" if part == "Face" else part, side))
        if w is None or part == "Face":
            continue
        first = w.at(0)
        cell = first["cell_ml"]
        s = {name: g[name] / cell / first[k + "0"] for name, k in (("皮膚", "skin"), ("筋肉", "muscle"), ("骨", "bone")) if g.get(name) and first[k + "0"] > 0}
        out.append((part, side, s, sum(g.values())))
    return sorted(out, key=lambda r: -r[3])


TORN_ML = 15.0  # 働きが残っていても、札に出す臓器の削れた量 [mL]


def chain_now(f, x, chain, org=""):
    """J で見せる団体は、「当たり」の時速も J に替える。組み立ての時の「つながりの帯」。words.json に残した帯のうち「組織」は、台詞を書いた時の式の値なので、今の記録から出し直す。"""
    n, unit = power(org, x) if org in JOULES else (0, "")
    return [("組織", *tissue(x, organs_hit(f, x))) if row[0] == "組織" else (row[0], f"{n} {unit}", row[2]) if unit and row[1].startswith("時速") else tuple(row) for row in chain]


def tissue(x, organs):
    """つながりの帯の「組織」: (壊れた・働きの落ちた物を 3 つまで, それがあった部位を 2 つまで)。organs は働きの落ちた臓器。"""
    parts = {}
    lost = {n: sum(g.get(n, 0) for g in x["cut"].values()) for n in ORGANS.values()}
    torn = sorted((n for n in lost if n not in organs and lost[n] >= TORN_ML), key=lambda n: -lost[n])
    for names in (("骨", "頭蓋骨"), ("動脈",), *((k,) for k in (*organs, *torn))):
        cut = {k: sum(g.get(n, 0) for n in names) for k, g in x["cut"].items()}
        most = max(cut, key=cut.get, default=None)
        if most and cut[most] > 0:
            parts[names[0]] = where(*most)
        elif names[0] in organs:  # 削られずに、伝わった圧力で働きが落ちた臓器は、それのある部位
            parts[names[0]] = "胸" if names[0] in ("肺", "心臓") else "腹"
    if parts:
        shown = list(parts)[:3]
        return "・".join(shown), "・".join(list(dict.fromkeys(parts[k] for k in shown))[:2])
    if x["ml"] <= 40 or not x["cut"]:
        return "ほぼ無傷", spot(x)
    return "皮膚と筋肉", where(*max(x["cut"], key=lambda k: sum(x["cut"][k].values())))


def blow(f, x, name, until=None):
    """1 回の当たりが、体の中の何を変え、どうなったか。until までに起きたことしか書かない。"""
    until = until or f.end
    F, n, to, by, m = Facts(), f.names, x["to"], x["by"], x["main"]
    w = f.people[by]["weapon"] if x["kind"] == "weapon" else None
    w = w and w | {"massKg": f.gear_kg(by, x["t"])}
    v = f.vitals[to]
    rd, sec = f.clock(x["t"])
    hit = [F.add(f"{f.when(x['t'], '、開始から')}。{n[by]}の{x['tool']}が、{n[to]}の{spot(x)}に当たった。当たり方は{manner(f, x)}")]
    if x["swing"] > x["speed"] * 1.15:
        hit.append(F.add(f"武器の先は、当たる直前に時速 {kmh(x['swing'])} キロまで出ていた。当たった点の速さは時速 {kmh(x['speed'])} キロ", speed=x["speed"]))
    else:
        hit.append(F.add(f"当たった点の速さは時速 {kmh(x['speed'])} キロ（相手の動きも合わせた、ぶつかる速さ）", speed=x["speed"]))
    if x["kind"] == "weapon" and len(x["order"]) > 1:
        hit.append(F.add(f"{x['tool']}は 1 回の振りで、{'、'.join(dict.fromkeys(where(*k) for k in x['order']))}の順に当たっている"))
    if x["mass"] > .05:
        if w and x["mass"] < w["massKg"] * .9:
            hit.append(F.add(f"当たった点に乗っていた重さは {x['mass']:.1f} キロ。{x['tool']}全体は {w['massKg']:.1f} キロで、振った武器の先では、全体の重さの一部しか乗らない", mass=x["mass"]))
        elif w:
            hit.append(F.add(f"当たった点に乗っていた重さは {x['mass']:.1f} キロ。{x['tool']}だけなら {w['massKg']:.1f} キロなので、握った腕と体の重さが加わっている", mass=x["mass"]))
        else:
            hit.append(F.add(f"当たった点に乗っていた重さは {x['mass']:.1f} キロ" + (f"。そのうち {round(x['share'] * 100)} パーセントが、{'脚' if x['tool'] == '蹴り' else '腕'}より内側の体の分" if x.get("share", 0) > .05 else f"。{'脚' if x['tool'] == '蹴り' else '腕'}の分だけで、体の重さはほとんど乗っていない"), mass=x["mass"]))
    if w and m["from_tip"] is not None:
        hit.append(F.add(f"当たったのは武器の先から {m['from_tip'] * 100:.0f} センチの所（武器の長さは {w['lengthM'] * 100:.0f} センチ）" if m["from_tip"] > .03 else f"当たったのは武器のいちばん先（武器の長さは {w['lengthM'] * 100:.0f} センチ）"))
        head = "金属の頭" if w["blunt"] else "刃"
        shaft, bitten = on_shaft(f, x, m["from_tip"]), on_shaft(f, x, x["bite"])
        if shaft:
            hit.append(F.add(f"そこは{head}でなく、柄。{head}があるのは、先の {head_span(x['tool'], w['lengthM']) * 100:.0f} センチだけ"))
        if x["bite"] is not None and x["ml"] > 40 and (shaft or bitten):
            hit.append(F.add("失われた組織の多くも、その柄の所で潰されて無くなった" if shaft and bitten else f"失われた組織の多くは、柄でなく{head}の所で削られた" if shaft else f"失われた組織の多くは、{head}に続いて入った柄の所で無くなった"))
        if not w["blunt"] and m["edge"] is not None and manner(f, x) not in ("突き", SHAFT):
            hit.append(F.add(f"刃の向きと振りの向きのずれは {m['edge']:.0f} 度（0 度なら刃がまっすぐ立っている。大きいほど刃が寝て、斬れずに叩く）" if m["edge"] <= 90 else "刃でなく、刃の背の側が前を向いて当たっている"))
    inside, organs = [], organs_hit(f, x)
    for part, side, s, ml in shares(f, x)[:3]:
        if ml > 15 and any(p > .003 for p in s.values()):
            inside.append(F.add(f"{where(part, side)}で失った組織: " + "・".join(f"{k}の {max(1, round(p * 100))} パーセント" for k, p in s.items() if p > .003)))
    if "動脈" in x["deep"]:
        arms = [where(*k) for k, g in x["cut"].items() if g.get("動脈")]
        inside.append(F.add(f"{'と'.join(arms)}の動脈が切れた。動脈は心臓の圧がかかっている太い血管"))
        if x["high"].get("Chest", 0) > .3:
            inside.append(F.add("胸の中でも、上の方の、首の付け根に近い所の動脈"))
    if x["wounds"].get(("Head", ""), 0) > 20:
        inside.append(F.add("首の頸動脈が切れた。頸動脈は、脳へ血を送る太い血管"))
    for k, (old, new) in organs.items():
        ml = sum(g.get(k, 0) for g in x["cut"].values())
        inside.append(F.add(f"{k}の働きは {round(old * 100)} パーセントから {round(new * 100)} パーセントへ落ちた" + (f"。{k}そのものも {ml:.0f} ミリリットル削られた" if ml >= 1 else f"。{k}は削られていない。体の表面から伝わった圧力で、神経の反射と傷みが起きた")))
    for k in sorted({k for g in x["cut"].values() for k in g} & set(ORGANS.values()) - set(organs)):
        inside.append(F.add(f"{k}も {sum(g.get(k, 0) for g in x['cut'].values()):.0f} ミリリットル削られた。働きはほとんど落ちていない"))
    if "脳" in x["deep"]:
        inside.append(F.add("刃は頭蓋骨を越えて、脳の表面まで届いた"))
    for k in x["breaks"]:
        if k["part"] and (k["what"] == "骨" or not x["severed"]):
            inside.append(F.add(f"{k['part']}が" + ("折れた" if k["what"] == "骨" else "断たれた")))
    if x["severed"]:
        inside.append(F.add(f"{lost(x)}が断たれ、体から離れた"))
    if not inside and x["kind"] == "weapon":
        inside.append(F.add("皮膚の下まで届いた傷は、ほとんど無い。皮膚と服の上で止まった"))
    body, z = [], min(until, x["last"] + 8)
    if x["bleed"] > 1.5:
        total = f.people[to]["bloodMl"]
        body.append(F.add(f"この当たりで、出血が毎秒 {x['bleed']:.0f} ミリリットル増えた。体の血は全部で {total / 1000:.1f} リットル", bleed=x["bleed"]))
        drained = v.at(z)["blood_lost_ml"] - v.at(x["t"])["blood_lost_ml"]
        if z - x["last"] > 3 and drained > 30:
            body.append(F.add(f"当たってから {z - x['t']:.0f} 秒で、{litres(drained)}の血を失った"))
    elif x["kind"] == "weapon" and x["ml"] > 40 and x["bleed"] < .5:
        body.append(F.add("大きく削られたのに、新しい出血はほとんど無い。太い血管を外れていた"))
    if x["shake"] > .04:
        if x["spin"] > .5:
            body.append(F.add(f"頭は、1 秒に {x['spin']:.1f} 回転する速さで回された。脳は、頭が急に回されると中で遅れて揺れる"))
        body.append(F.add(f"意識は {tenths(x['mind'][0])}から {tenths(x['mind'][1])}まで落ちた（脳しんとう）"))
    elif x["mind"][0] - x["mind"][1] > .15:
        i = v.index(x["t"]) + int(np.argmin(v.span("consciousness", x["t"], x["last"] + 1.2)))
        body.append(F.add(f"意識は {tenths(x['mind'][0])}から {tenths(x['mind'][1])}まで落ちた。落としたのは{culprits({k: float(v.v[k][min(i, len(v.t) - 1)]) for k in ('brain_work', 'concussion', 'brain_tissue')})}"))
    if x["winded"] > .15:
        low = float(v.span("pressure", x["t"], min(until, x["last"] + 4)).min())
        body.append(F.add(f"腹や胸への衝撃の反射で息が詰まった（詰まり具合は最大 10 のうち {min(10, round(float(v.span('winded', x['t'], x['last'] + .8).max()) * 10))}）" + (f"。血圧も、いつもの {tenths(low)}まで下がった" if low < .85 else "")))
    if x["core"][0] - x["core"][1] > .12:
        body.append(F.add(f"腹の働き（肝臓と腸の、低い方）は {tenths(x['core'][0])}から {tenths(x['core'][1])}へ落ちた。{CORE[:-1]}"))
    move = []
    if x["disarmed"]:
        move.append(F.add(f"{n[to]}は武器を手放した"))
    slow = None if x["down"] or x["grounded"] else next((d for d in f.b.downs if d["who"] == to and x["last"] < d["t"] <= min(until, x["t"] + 6)), None)
    if slow:
        q = f.mind(to, slow["t"])
        move.append(F.add(f"当たった後もしばらく立っていたが、{slow['t'] - x['t']:.0f} 秒後に{n[to]}は倒れた。倒れた時の意識は {tenths(q['consciousness'])}、腹の働きは {tenths(q['core'])}、体を支える力（体の張り）は {tenths(q['tone'])}"))
    if x["down"] and x["down"]["t"] <= until:
        d = x["down"]
        move.append(F.add(f"当たってから {max(.1, d['t'] - x['t']):.1f} 秒後に、{n[to]}は倒れた" + (f"。{d['up'] - d['t']:.0f} 秒後に立ち上がった" if d["up"] and d["up"] <= until else "")))
    out = x["down"] if name.startswith("end") and x["down"] and x["down"]["up"] is None and "COUNT" in f.finish else None
    if out and out["t"] + 12 < until:  # 意識はあるのに、数えられる間に立ち上がれなかった
        awake = float(v.span("consciousness", out["t"], until).min())
        states = [str(q) for q in v.span("state", out["t"], until)]
        tries = sum(1 for a, b in zip(states, states[1:]) if b == "GettingUp" and a != b)
        if awake > .6:
            move.append(F.add(f"倒れている間も、意識は {tenths(awake)}を下回っていない。体を起こそうとする動きは {tries} 回あったが、10 カウントの間に立ち上がれなかった"))
    if not body:
        body.append(F.add(f"当たった後も、意識は {tenths(x['mind'][1])}、出血もほとんど増えていない"))
    if not move:
        move.append(F.add(f"当たった時、{n[to]}はもう倒れていた。倒れている相手への当たり" if x["grounded"] else f"{n[to]}は倒れずに、試合を続けた"))
    chain = [("当たり", f"時速 {kmh(x['speed'])} km", f"{manner(f, x)}・乗った重さ {x['mass']:.1f} kg"),
             ("組織", *tissue(x, organs)),
             ("体の中", f"出血 毎秒 {x['bleed']:.0f} mL" if x["bleed"] > 1.5 else f"意識 {round(x['mind'][1] * 100)}%" if x["mind"][0] - x["mind"][1] > .08 else "息が詰まる" if x["winded"] > .15 else "変化は小さい", "脳しんとう" if x["shake"] > .04 else "動脈からの出血" if "動脈" in x["deep"] else ""),
             ("結果", (f"{lost(x)}を失う" if x["severed"] else "武器を手放す" if x["disarmed"] else "倒れる" if x["down"] else f"{slow['t'] - x['t']:.0f} 秒後に倒れる" if slow else "倒れたまま" if x["grounded"] else "立ち続ける"), "")]
    return {"name": name, "kind": "blow", "t": x["t"], "last": x["last"], "by": by, "to": to, "facts": F.rows, "chain": chain, "until": until,
            "beats": [{"name": "hit", "facts": hit, "shows": "当たる瞬間を、まず何も重ねずにスローで 1 回。続けてもう 1 回、武器の先の通り道と、速さ・乗った重さの数字を重ね、当たった所で止める"},
                      {"name": "inside", "facts": inside, "shows": f"当たった直後で時間を止め、{n[to]}の体のまわりをカメラが回る。皮膚、筋肉の順に透かして、骨と臓器と傷を見せる"},
                      {"name": "body", "facts": body + move, "shows": f"当たった後の{n[to]}の姿。横に、意識・脳の酸素・出血の線が、映像と同じ時刻で伸びていく"}]}


def blood(f, side, until, name):
    """血を失って意識が落ちるまで: どの傷から、どれだけ、いつ。"""
    F, n, v, p = Facts(), f.names, f.vitals[side], f.people[side]
    parts = f.bleeding(side, until)
    whole = sum(parts.values())
    lost = v.at(until)["blood_lost_ml"]
    sources, opened = [], []
    a = [F.add(f"{n[side]}がこの試合で失った血は {litres(lost)}。体の血 {p['bloodMl'] / 1000:.1f} リットルの {tenths(lost / p['bloodMl'])}")]
    for part, ml in list(parts.items())[:3]:
        o = f.opener(side, part, until)
        share = ml / whole
        if share < .08 or o is None:
            continue
        rd, sec = f.clock(o["t"])
        x = o["blow"]
        rate = float(f.wounds[(side, *part)].at((x["last"] if x else o["t"]) + 1.0)["bleed_ml_s"])
        cause = f"{n[x['by']]}の{x['tool']}（{manner(f, x)}・時速 {kmh(x['speed'])} キロ）" if x else f"{n[side]}自身の武器の刃が当たった" if o["own"] else "傷んだ所が動きで裂けた（この時に大きな当たりは無い）"
        a.append(F.add(f"流れた血の{'ほとんど全部' if share > .94 else ' ' + tenths(share)}は、{source(f, side, part, x)}の傷から。開いたのは{f.when(o['t'])}、{cause}。毎秒 {rate:.0f} ミリリットル"))
        sources.append({"part": part, "name": source(f, side, part, x), "ml": ml, "share": share, "rate": rate, "t": o["t"]})
        if x and all(abs(x["t"] - y["t"]) > 1 for y in opened):
            opened.append(x)
    b, t = [], v.t
    span = [i for i, s in enumerate(t) if s <= until]

    def last_above(key, level):
        """それより後はずっと level を下回っている時刻（until まで）。"""
        hold = [i for i in span if v.v[key][i] >= level]
        return float(t[hold[-1]]) if hold and hold[-1] < span[-1] - 6 else None
    ox = last_above("brain_oxygen", .9)
    if ox:
        r = v.at(ox)
        b.append(F.add(f"失った血が {litres(r['blood_lost_ml'])}（{tenths(r['blood_lost'])}）になった所で、脳の酸素が下がり始めた。血圧はいつもの {tenths(r['pressure'])}だった"))
    mind = last_above("consciousness", .7)
    if mind and (not ox or mind >= ox):
        b.append(F.add((f"脳の酸素が下がり始めてから {mind - ox:.0f} 秒後に、" if ox and mind - ox >= 1 else "その後、") + f"意識が 7 割を切った"))
    down = next((d for d in reversed(f.b.downs) if d["who"] == side and d["t"] <= until and not (d["up"] and d["up"] < until)), None)
    out = next((float(s) for s, c in zip(t, v.v["consciousness"]) if down and down["t"] <= s <= until and c < .3), None)  # 意識を失った時刻
    late = down is not None and out is not None and out - down["t"] > 3
    e = f.mind(side, min(until, (out if late else down["t"]) + 1.0) if down else until)
    b.append(F.add((f"倒れてから {out - down['t']:.0f} 秒後に意識を失った。その時、" if late else "倒れた時、" if down else "この時点で、") + f"血圧はいつもの {tenths(e['pressure'])}、脳の酸素は {tenths(e['brain_oxygen'])}、意識は {tenths(e['consciousness'])}" + (f"。意識を下げていたのは{culprits(e)}" if e["limiter"] != "none" else "")))
    c = []
    if down:
        c.append(F.add(f"{n[side]}が倒れたのは{f.when(down['t'])}。そのまま立てなかった"))
        rd, last = f.clock(down["t"])[0], f.clock(until)
        if last[0] > rd and until >= f.end - .1:
            c.append(F.add(f"倒れたまま休みに入り、休みが終わっても意識は戻らなかった。第 {last[0]} ラウンドの {last[1]:.0f} 秒で、失神の 10 カウントが数え終わった"))
        blows = [x for x in f.blows if x["to"] == side and down["t"] - 3 < x["t"] <= down["t"] and x["shake"] > .1]
        c.append(F.add("倒れる前の 3 秒に、意識を大きく落とすような頭への当たりは無い。最後の一撃で倒れたのではない" if not blows else f"倒れる {down['t'] - blows[-1]['t']:.1f} 秒前に、{n[blows[-1]['by']]}の{blows[-1]['tool']}が頭に当たっている"))
    chain = [("傷", sources[0]["name"] if sources else "全身", f"毎秒 {sources[0]['rate']:.0f} mL" if sources else ""), ("失血", f"{lost / 1000:.1f} L", f"体の血の {round(100 * lost / p['bloodMl'])}%"),
             ("脳の酸素", f"{round(100 * e['brain_oxygen'])}%", f"血圧 {round(100 * e['pressure'])}%"), ("結果", "意識を失う" if e["consciousness"] < .3 else f"意識 {round(100 * e['consciousness'])}%", "")]
    return {"name": name, "kind": "blood", "t": until, "to": side, "by": {"red": "blue", "blue": "red"}[side], "facts": F.rows, "chain": chain, "until": until, "sources": sources, "opened": [(x["t"], x["last"]) for x in opened], "down": down and down["t"],
            "beats": [{"name": "open", "facts": a, "shows": f"血を多く失わせた傷が開いた場面を、短いスローで順に見せる（{len(opened)} つ）。傷ごとに、流れた血の割合が出る"},
                      {"name": "curve", "facts": b, "shows": "試合を通した線の図。失った血・血圧・脳の酸素・意識の 4 本が、時間の順に伸びていく"},
                      {"name": "inside", "facts": c + a[1:], "shows": f"倒れた時の{n[side]}の体を透かして回り、血の出ている傷に印を付ける"}]}


def breath(f, side, until, name):
    """胴への当たりが重なって息が尽きるまで。"""
    F, n, v = Facts(), f.names, f.vitals[side]
    foe = {"red": "blue", "blue": "red"}[side]
    since = max(0, until - 30)
    body = [x for x in f.blows if x["to"] == side and since <= x["t"] <= until and x["main"]["zone"] in ("Body", "Heart", "Liver", "SolarPlexus", "Spleen", "Kidney")]
    count = {}
    for x in body:
        count[spot(x)] = count.get(spot(x), 0) + 1
    a = [F.add(f"倒れるまでの {until - since:.0f} 秒で、{n[foe]}は{n[side]}の胴に {len(body)} 発当てた。" + "・".join(f"{k} {c} 発" for k, c in sorted(count.items(), key=lambda r: -r[1])))]
    for x in sorted(sorted(body, key=lambda x: -x["winded"])[:2], key=lambda x: x["t"]):
        a.append(F.add(f"効いた 1 発: {f.when(x['t'])}、{x['tool']}が{spot(x)}へ。時速 {kmh(x['speed'])} キロ、乗った重さ {x['mass']:.1f} キロ"))
    low, wind, e = float(v.span("pressure", since, until).min()), float(v.span("winded", since, until).max()), f.mind(side, until)
    ts, air, brain = (v.t[v.index(since):v.index(until) + 1], v.span("blood_oxygen", since, until), v.span("brain_oxygen", since, until))
    near = v.index(until) - v.index(max(since, until - 15))
    peak = float(brain[-near - 1:].max())
    i0 = len(brain) - 1 - int(np.argmax(brain[::-1] >= peak - .02))  # 倒れる前の 15 秒で、いちばん高かった所の終わり
    last = lambda row, line: next((float(until - ts[i]) for i in range(len(ts) - 1, -1, -1) if row[i] >= line), float(until - since))  # 最後にその線を上回っていたのは、倒れる何秒前か
    b = [F.add(f"胴への衝撃の反射で、横隔膜（息を吸う筋肉）が動かなくなった。息が詰まる具合は最大 10 のうち {min(10, round(wind * 10))}。肺の働きは、いちばん低い時で {tenths(float(v.span('lung', since, until).min()))}"),
         F.add(f"息が入らないので、血の酸素が減った。いつもの半分を切ったのは、倒れる {last(air, .5):.0f} 秒前。倒れた時は {tenths(e['blood_oxygen'])}"),
         F.add(f"脳の酸素は、倒れる {float(until - ts[i0]):.0f} 秒前の {tenths(float(brain[i0]))}から下がり続け、倒れた時は {tenths(e['brain_oxygen'])}。血圧は{'落ちていない' if low > .9 else f'いつもの {tenths(low)}まで下がった'}ので、足りないのは{'血の量でなく、血の中の酸素' if low > .9 else '血の流れと、血の中の酸素'}"),
         F.add(f"脳の酸素が 4 割ほどになるまでは、意識は保たれている。そこを切ると急に落ちる。倒れた時の意識は {tenths(e['consciousness'])}。意識を下げたのは{culprits(e)}"),
         F.add(f"頭の揺れ（脳しんとう）の度合いは 10 のうち {round(e['concussion'] * 10)}")]
    opened = sorted(sorted(body, key=lambda x: -x["winded"])[:3], key=lambda x: x["t"])
    return {"name": name, "kind": "breath", "t": until, "to": side, "by": foe, "facts": F.rows, "until": until, "sources": [], "opened": [(x["t"], x["last"]) for x in opened], "down": until, "since": since,
            "chain": [("当たり", f"胴へ {len(body)} 発", "30 秒の間に"), ("息", "止まる", "横隔膜の反射"), ("血の酸素", f"{round(100 * e['blood_oxygen'])}%", f"脳の酸素 {round(100 * e['brain_oxygen'])}%"), ("結果", "意識が落ちる" if e["consciousness"] < .4 else "倒れる", "頭への一発ではない" if e["concussion"] < .15 else "")],
            "beats": [{"name": "open", "facts": a, "shows": f"効いた胴への当たりを、短いスローで順に見せる（{len(opened)} 発）"}, {"name": "curve", "facts": b, "shows": "倒れるまでの線の図。息の詰まり・血の酸素・脳の酸素・意識の 4 本が、時間の順に伸びていく"}]}


def fold(f, side, down, name, until=None):
    """腹が効いて倒れるまで: 腹の働きが落ち、意識があっても体を支える力が抜ける。down は倒れた時刻。"""
    F, n, v, until = Facts(), f.names, f.vitals[side], until or f.end
    foe, d = FOE[side], min((d for d in f.b.downs if d["who"] == side), key=lambda d: abs(d["t"] - down))
    down = d["t"]
    since = max(f.rounds[f.round_of(down) - 1][0], down - 20)
    body = [x for x in f.blows if x["to"] == side and since <= x["t"] <= down and x["core"][0] - x["core"][1] > .01]
    whole = sum(x["core"][0] - x["core"][1] for x in body) < .15  # 倒れる前の当たりでは落ちていない: 試合の始めからの積み重ね
    if whole:
        since = f.rounds[0][0]
        body = [x for x in f.blows if x["to"] == side and x["t"] <= down and x["core"][0] - x["core"][1] > .01]
    best = sorted(body, key=lambda x: x["core"][1] - x["core"][0])[:3]
    best = sorted([x for i, x in enumerate(best) if not i or x["core"][0] - x["core"][1] > .08], key=lambda x: x["t"])
    rd, sec = f.clock(down)
    a = [F.add(f"{f.when(down)}に{n[side]}が倒れる" + (f"まで、試合の始めから腹の働きを落とした当たりは {len(body)} 発。倒れる直前に、腹の働きを大きく落とした当たりは無い" if whole else f"までの {down - since:.0f} 秒で、腹の働きを落とした当たりは {len(body)} 発"))]
    for x in best:
        a.append(F.add(f"{f.when(x['t'])}、{n[foe]}の{x['tool']}が{spot(x)}へ。時速 {kmh(x['speed'])} キロ、乗った重さ {x['mass']:.1f} キロ。腹の働きは {tenths(x['core'][0])}から {tenths(x['core'][1])}へ"))
    low = {k: float(v.span(k, down - 1.5, min(until, down + 1)).min()) for k in ("core", "tone", "liver", "gut", "consciousness", "pressure")}
    was = v.at(since)
    b = [F.add(f"腹の働き（肝臓と腸の、低い方）は {tenths(was['core'])}から {tenths(low['core'])}へ。落ちた時の肝臓は {tenths(low['liver'])}、腸は {tenths(low['gut'])}。働きを落とすのは、圧力による神経の反射と、臓器の傷み"),
         F.add(f"{CORE}体の張りは {tenths(was['tone'])}から {tenths(low['tone'])}へ落ちた"),
         F.add(f"意識は、いちばん低い時で {tenths(low['consciousness'])}。血圧はいつもの {tenths(low['pressure'])}")]
    states = [str(q) for q in v.span("state", down, until)]
    lost_count = d["up"] is None and "COUNT" in f.finish
    if d["up"] and d["up"] <= until:
        b.append(F.add(f"{d['up'] - down:.0f} 秒後に立ち上がった。その時の体の張りは {tenths(v.at(d['up'])['tone'])}"))
    elif lost_count:
        ten = v.at(min(f.end, down + 10))
        b.append(F.add(f"倒れて 10 秒後でも、腹の働きは {tenths(ten['core'])}、体の張りは {tenths(ten['tone'])}。意識は {tenths(ten['consciousness'])}" + ("。体を起こそうとする動きはあったが、10 カウントの間に立ち上がれなかった" if "GettingUp" in states else "。10 カウントの間に立ち上がれなかった")))
    end = min(until, (d["up"] or down + 14) + 1, f.end)
    return {"name": name, "kind": "fold", "t": down, "to": side, "by": foe, "facts": F.rows, "until": end, "sources": [], "opened": [(x["t"], x["last"]) for x in best], "down": down, "since": since,
            "chain": [("当たり", f"腹へ {len(body)} 発", "試合の始めから" if whole else f"倒れるまでの {down - since:.0f} 秒"), ("腹の働き", f"{round(low['core'] * 100)}%", "神経の反射と傷み"), ("体の張り", f"{round(low['tone'] * 100)}%", f"意識は {round(low['consciousness'] * 100)}%"), ("結果", "立てない" if lost_count else "倒れる", "")],
            "beats": [{"name": "open", "facts": a, "shows": f"効いた腹への当たりを、短いスローで順に見せる（{len(best)} 発）"}, {"name": "curve", "facts": b, "shows": "線の図。腹の働き・体の張り・血圧・意識の 4 本が、時間の順に伸びていく"}]}


def guard(f, p, name, until=None):
    """受け: 当たるはずだった武器を、武器や盾で止めた。"""
    t, who, speed = p
    F, n, foe = Facts(), f.names, {"red": "blue", "blue": "red"}[p[1]]
    rd, sec = f.clock(t)
    tool = {k: f.people[k]["gear"] or "武器" for k in SIDES}
    a = [F.add(f"{f.when(t)}、{n[foe]}の{tool[foe]}を、{n[who]}が受け止めた")]
    if speed > .5:
        a.append(F.add(f"受けた時の{tool[foe]}の速さは時速 {kmh(speed)} キロ", speed=speed))
    a.append(F.add(f"{n[who]}がこの試合のここまでに受け止めた回数は {sum(1 for q in f.b.parries if q[1] == who and q[0] <= t + .01)} 回、{n[foe]}は {sum(1 for q in f.b.parries if q[1] == foe and q[0] <= t + .01)} 回"))
    b = []
    same = [x for x in f.blows if x["by"] == foe and x["to"] == who and x["t"] <= (until or f.end) and x["kind"] == "weapon" and abs(x["t"] - t) > .4]
    if same:
        x = max(same, key=lambda x: x["weight"])
        b.append(F.add(f"受けられずに通った{tool[foe]}では、{f.when(x['t'])}に時速 {kmh(x['speed'])} キロで{spot(x)}に入り、出血は毎秒 {x['bleed']:.0f} ミリリットル増えた"))
    back = next((x for x in f.blows if x["by"] == who and 0 < x["t"] - t < 1.6), None)
    if back:
        b.append(F.add(f"受けてから {back['t'] - t:.1f} 秒後に、{n[who]}の{back['tool']}が{n[foe]}の{spot(back)}に当たった（時速 {kmh(back['speed'])} キロ）"))
    v = f.vitals[who]
    b.append(F.add(f"受けた時、{n[who]}の体に新しい出血は" + ("無い" if v.at(t + .3)["bleed_ml_s"] - v.at(t - .05)["bleed_ml_s"] < .5 else "少しある")))
    return {"name": name, "kind": "guard", "t": t, "last": t, "to": who, "by": foe, "facts": F.rows, "until": until or f.end, "chain": [], "beats": [{"name": "hit", "facts": a + b, "shows": "受けの瞬間を、まず何も重ねずにスローで。もう 1 回、2 本の武器の先の通り道を重ね、触れた所で止める"}]}


def loss(f, q, name, until=None):
    """手足が、直接の当たりでなく離れた瞬間: その時に何がかかり、つなぎ目がそれまでにどう弱っていたか。"""
    until, to, by, t = until or f.end, q["who"], FOE[q["who"]], q["t"]
    F, n, v, what = Facts(), f.names, f.vitals[to], limb(q)
    rd, sec = f.clock(t)
    hit = [F.add(f"{f.when(t, '、開始から')}。{n[to]}の{what}が体から離れて落ちた")]
    tool = f.people[to]["gear"] or "武器"
    if q["own"]:
        hit.append(F.add(f"離れる直前、{n[to]}自身の{tool}の刃が、自分の{ROOT_NAME.get(q['part'], '体')}のまわりに当たっていた。速さは時速 {kmh(q['own'])} キロ。{n[by]}の当たりは、その瞬間には無い"))
    elif q["clash"]:
        hit.append(F.add(f"その瞬間、2 人の武器がぶつかっていた。ぶつかった速さは時速 {kmh(q['clash'][2])} キロ。{what}を直接打った当たりは、その瞬間には無い"))
    w = f.wounds[(to, q["part"], q["side"])]
    r, first = w.at(t - .1), w.at(0)
    left = {name: float(r[k] / first[k + "0"]) for name, k in (("筋肉", "muscle"), ("骨", "bone")) if first[k + "0"] > 0}
    inside = [F.add(f"離れた時、{where(q['part'], q['side'])}には" + "、".join(f"{k}の {round(p * 100)} パーセント" for k, p in left.items()) + "が残っていた")]
    whole = min(left.values(), default=0) > .75
    if whole and not q["own"]:
        inside.append(F.add(f"{what}そのものは大きく壊れていない。離れたのは、{ROOT_NAME.get(q['part'], '体')}とのつなぎ目"))
    near = {"UpperArm": "Chest", "Thigh": "Pelvis", "Head": "Neck", "Forearm": "UpperArm", "Shin": "Thigh", "Hand": "Forearm", "Foot": "Shin"}[q["part"]]
    before = [(sum(sum(g.values()) for (p, s), g in x["cut"].items() if p in (near, q["part"]) and s in ("", q["side"])), x) for x in f.blows if x["to"] == to and x["t"] < t - .02]
    for ml, x in sorted(sorted(before, key=lambda r: -r[0])[:2], key=lambda r: r[1]["t"]):
        if ml > 25:
            inside.append(F.add(f"その {t - x['t']:.0f} 秒前、{n[by]}の{x['tool']}が{spot(x)}に当たり、つなぎ目のまわりの組織を {ml:.0f} ミリリットル失っていた"))
    a, z = v.at(t - .1), v.at(min(until, t + 1.5))
    more = float(z["bleed_ml_s"] - a["bleed_ml_s"])
    body = [F.add(f"離れた所からの出血で、体全体の出血は毎秒 {a['bleed_ml_s']:.0f} から {z['bleed_ml_s']:.0f} ミリリットルになった" if more > 1 else f"離れた後の出血は、体全体で毎秒 {z['bleed_ml_s']:.0f} ミリリットル。大きくは増えていない")]
    mine = [x for x in f.blows if x["by"] == to and t < x["t"] <= until]
    if "Arm" in q["part"] or q["part"] in ("Forearm", "Hand"):
        body.append(F.add(f"{n[to]}は、残った 1 本の腕で" + ("武器を持ち続け、" if z["armed"] else "") + f"この後 {len(mine)} 発を当てた" if mine else f"{n[to]}は、この後 1 発も当てていない"))
    speed = q["own"] or (q["clash"][2] if q["clash"] else 0)
    chain = [("当たり", "自分の刃" if q["own"] else "武器どうし" if q["clash"] else "引く力", f"時速 {kmh(speed)} km" if speed else ""), ("組織", f"{ROOT_NAME.get(q['part'], '体')}のつなぎ目", f"{where(q['part'], q['side'])}の骨は {round(100 * left.get('骨', 0))}% 残る"),
             ("体の中", f"出血 毎秒 {z['bleed_ml_s']:.0f} mL", ""), ("結果", f"{what}を失う", "")]
    return {"name": name, "kind": "loss", "t": t, "last": t, "to": to, "by": by, "part": [q["part"], q["side"]], "what": what, "speed": speed, "own": bool(q["own"]), "facts": F.rows, "chain": chain, "until": until,
            "beats": [{"name": "hit", "facts": hit, "shows": f"{what}が離れる瞬間を、まず何も重ねずにスローで 1 回。もう 1 回、2 人の武器の通り道を重ね、離れた所で止める"},
                      {"name": "inside", "facts": inside, "shows": f"時間を止め、{n[to]}の体のまわりをカメラが回る。皮膚、筋肉の順に透かして、つなぎ目を見せる"},
                      {"name": "body", "facts": body, "shows": f"その後の{n[to]}の姿。横に、意識・脳の酸素・残った血の線が、映像と同じ時刻で伸びていく"}]}


def not_do(x, s):
    """胸か腹への当たりが胴にならないわけ（胴は脇を横へ払った打ちだけ。`Orgs/vkf.json` の MinFlankDegrees・MaxDownDegrees）。"""
    if spot(x) not in ("胸", "腹"):
        return []
    return ["当たったのが脇でなく正面"] * ((s["flank"] or 0) < 45) + ["横へ払ったのでなく、上から振り下ろした打ち"] * ((s["down"] or 0) > 45)


def ippon(f, t, name):
    """撲刀の一本: 何が決まりの線を越えたか。"""
    who, call = next((w, c) for s, w, c, good in f.points() if abs(s - t) < .01 and good)
    F, n, foe = Facts(), f.names, {"red": "blue", "blue": "red"}[who]
    x = min((x for x in f.blows if x["by"] == who and -.6 < t - x["t"] < 2.5), key=lambda x: abs(t - x["last"]), default=None)
    if x is None:
        return None
    s = next((s for s in x["touch"] if s["target"] == call), None) or max(x["touch"], key=lambda s: s["speed"])
    thrust = call == "TSUKI"
    a = [F.add(f"{n[who]}の{GAUGE.get(call, call)}に一本。試合開始から {f.clock(x['t'])[1]:.0f} 秒"),
         F.add(f"当たった時の{f.people[who]['gear']}の速さは時速 {kmh(s['speed'])} キロ。一本に要るのは時速 {14 if thrust else 29} キロ以上", speed=s["speed"]),
         F.add(("当たった所は切っ先のいちばん先" if (s["from_tip"] or 0) < .02 else f"当たった所は切っ先から {s['from_tip'] * 100:.0f} センチ") + "。一本になるのは切っ先から 45 センチまでで打った時だけ")]
    if call == "DO":
        a.append(F.add("当たったのは胸か腹の脇で、横へ払った打ち。胴はこの打ち方だけが一本になる"))
    if not thrust and s["edge"] is not None:
        a.append(F.add(f"刃筋（刃の向きと振りの向き）のずれは {s['edge']:.0f} 度。45 度までなら一本になる"))
    b = [F.add(f"乗っていた重さは {x['mass']:.1f} キロ" + (f"。頭は 1 秒に {x['spin']:.1f} 回転する速さで回された" if x["spin"] > .5 and spot(x) in ("頭", "こめかみ", "あご") else "")),
         F.add(f"打たれた{n[foe]}の意識は {tenths(x['mind'][0])}から {tenths(x['mind'][1])}へ" if tenths(x["mind"][0]) != tenths(x["mind"][1]) else f"打たれた{n[foe]}の意識は落ちていない")]
    fail = [(y, max(y["touch"], key=lambda q: q["speed"])) for y in f.blows if y["by"] == foe and x["t"] - 25 < y["t"] < x["t"] and spot(y) in ("頭", "こめかみ", "左前腕", "右前腕", "腹", "胸")]
    for y, q in fail[-1:]:
        why = [w for w in (f"速さが時速 {kmh(q['speed'])} キロで足りない" if q["speed"] < 8 else "", f"切っ先から {q['from_tip'] * 100:.0f} センチと、手元に近い" if (q["from_tip"] or 0) > .45 else "", f"刃筋が {q['edge']:.0f} 度ずれた" if (q["edge"] or 0) > 45 else "", *not_do(y, q)) if w]
        if why:
            b.append(F.add(("その直前、" if x["t"] - y["t"] < 1 else f"その {x['t'] - y['t']:.0f} 秒前、") + f"{n[foe]}の{f.people[foe]['gear']}も{spot(y)}に当たっていたが、一本にならなかった。{'。'.join(why)}"))
    return {"name": name, "kind": "ippon", "t": s["t"], "last": s["t"], "to": foe, "by": who, "call": GAUGE.get(call, call), "gauge": {"speed": s["speed"], "need": 4 if thrust else 8, "tip": s["from_tip"] or 0, "edge": None if thrust else s["edge"]}, "facts": F.rows, "until": t, "chain": [],
            "beats": [{"name": "hit", "facts": a + b, "shows": "打った瞬間を、まず何も重ねずにスローで。もう 1 回、切っ先の通り道と、速さ・当たった所・刃筋の 3 つの計器を重ね、当たった所で止める"}]}


def rest(f, k):
    """k 番目の休み（0 から）の処置と、休みの前後の体。"""
    a, z = f.rounds[k][1], f.rounds[k + 1][0]
    F = Facts()
    for s in SIDES:
        done = [x for x in f.aid if x["who"] == s and a <= x["t"] <= z]
        for x in done:
            w = f.wounds.get((s, x["part"], x["side"]))
            if w is None:
                continue
            old, new = float(w.at(x["t"] - .1)["bleed_ml_s"]), float(w.at(x["t"] + 4)["bleed_ml_s"])
            F.add(f"{f.names[s]}の{where(x['part'], x['side'])}に" + ("添え木を当てた" if x["kind"] == "splint" else "包帯を巻いた") + (f"。出血は毎秒 {old:.0f} ミリリットルから {new:.0f} ミリリットルへ" if old > 1 else ""), who=s)
        u, w = f.mind(s, a), f.mind(s, z - .2)
        F.add(f"{f.names[s]}: 休みに入った時の意識は {tenths(u['consciousness'])}、終わりは {tenths(w['consciousness'])}。ここまでに失った血は {litres(w['blood_lost_ml'])}（{tenths(w['blood_lost'])}）", who=s)
    return F.rows


# ---- どれを見せるか ----
def why(f):
    """決着の題材: 負けた側の意識を落とした物。"""
    side = f.loser
    if side is None:
        return None
    down = next((d for d in reversed(f.b.downs) if d["who"] == side), None)
    if down is None:
        x = max((x for x in f.blows if x["to"] == side and x["t"] > f.end - 3), key=lambda x: x["weight"], default=None)
        return blow(f, x, "end") if x else None
    return fall(f, down, "end", f.end)


def fall(f, down, name, until):
    """倒れたわけの題材: 失血・息・頭の揺れ・腹のどれが、体を支えられなくしたか。until は倒れてからどこまで見てよいか。"""
    side = down["who"]
    m, at = f.mind(side, min(until, down["t"] + 1.0)), f.mind(side, down["t"])
    starved = m["limiter"] == "oxygen" or at["brain_work"] < .6 and at["consciousness"] < .5
    late = [x for x in f.blows if x["to"] == side and down["t"] - 4 < x["t"] <= (until if name == "end" else down["t"]) and x["shake"] > .1]
    if name == "end" and "DESTROYED" in f.finish:
        killer = max((x for x in f.blows if x["to"] == side and x["t"] > f.end - 2), key=lambda x: x["weight"], default=None)
        if killer:
            return blow(f, killer, name, until)
    if starved and m["blood_lost"] > .15:
        return blood(f, side, until, name)
    if starved:
        return breath(f, side, down["t"], name)
    if late:
        return blow(f, max(late, key=lambda x: x["shake"]), name, until)
    if m["blood_lost"] > .15:
        return blood(f, side, until, name)
    if float(f.vitals[side].span("core", down["t"] - 1.5, down["t"] + 1).min()) < .55:
        return fold(f, side, down["t"], name)
    x = max((x for x in f.blows if x["to"] == side and down["t"] - 2.5 < x["t"] <= down["t"]), key=lambda x: x["weight"], default=None)  # 意識はあるまま倒れた: 倒した当たり
    return blow(f, x, name, until) if x else None


def pick(f, k, used, kinds=("weapon", "fist")):
    """k 番目のラウンドで、いちばん体を変えた当たり（まだ見せていない物）。"""
    a, z = f.rounds[k]
    fresh = [x for x in f.blows if a - .1 <= x["t"] < z - .3 and x["kind"] in kinds and all(abs(x["t"] - t) > .8 for t in used)]
    return max(fresh, key=lambda x: x["weight"], default=None)


def review(f):
    """講評で振り返る場面（番組の定義の "review": true）: 試合中は時計を止めず、決着の後にまとめて見せる。時刻の順に、すべての一本と、一本にならなかったが
    試合を左右した場面を 1 つ（手足を失った瞬間。無ければ、いちばん体を変えた当たり）。一本でなく決着したら、最後はその決着のわけ。"""
    goals = [p[0] for p in f.points() if p[3] and p[2] != "HANSOKU"]  # 反則の一本には、振り返る打ちが無い
    rows = [{"kind": "ippon", "t": t} for t in goals]
    apart = lambda t: all(abs(t - g) > 1.5 for g in goals)
    by_point = bool(goals) and not re.search("COUNT|OUT|K.O", f.finish)
    lost = next((q for q in f.losses if apart(q["t"])), None)
    hard = max((x for x in f.blows if apart(x["t"]) and (by_point or x["t"] < f.end - 4)), key=lambda x: x["weight"], default=None)
    if lost:
        rows.append({"kind": "loss", "t": lost["t"]})
    elif hard:
        rows.append({"kind": "blow", "t": hard["t"]})
    return {"stop": [], "end": sorted(rows, key=lambda r: r["t"]) + ([] if by_point else [{"kind": "auto"}])}


def topics(f, plan=None):
    """{"rest1": [題材…], …, "end": [題材…], "stop": [題材…]}。plan（番組の定義）があれば、その指定（種類と時刻）を使う。
    stop は、ラウンドの途中で試合の時計を止めて見せる題材（"at" が止める時刻）。撲刀は休みが無いので、一本ごとに止める。"""
    def make(c, name, until):
        kind = c["kind"]
        if kind == "blow":
            return blow(f, min(f.blows, key=lambda x: (round(abs(x["t"] - c["t"]), 2), -x["weight"])), name, until)
        if kind == "blood":
            return blood(f, c["who"], c.get("t", until), name)
        if kind == "down":
            return fall(f, min((d for d in f.b.downs if d["who"] == c["who"]), key=lambda d: abs(d["t"] - c["t"])), name, until)
        if kind == "fold":
            return fold(f, c["who"], c["t"], name, until)
        if kind == "breath":
            return breath(f, c["who"], c["t"], name)
        if kind == "loss":
            return loss(f, min(f.losses, key=lambda q: abs(q["t"] - c["t"])), name, until)
        if kind == "guard":
            return guard(f, min(f.b.parries, key=lambda p: abs(p[0] - c["t"])), name, until)
        return ippon(f, min((p[0] for p in f.points() if p[3]), key=lambda t: abs(t - c["t"])), name)

    out, used = {}, []
    goals = [p[0] for p in f.points() if p[3] and p[2] != "HANSOKU"]
    by_point = bool(goals) and not re.search("COUNT|OUT|K.O", f.finish)  # 撲刀が一本で決まった
    end = ippon(f, goals[-1], "end") if by_point else why(f)
    stops = (plan or {}).get("stop", [{"kind": "ippon", "t": t} for t in (goals[:-1] if by_point else goals)])
    out["stop"] = []
    for i, c in enumerate(stops):
        x = make(c, f"p{i + 1}", f.rounds[f.round_of(c["t"]) - 1][1])
        if x:
            out["stop"].append(x | {"at": c.get("at", c["t"] + 1.3)})
            used.append(x["t"])
    if end and end["kind"] == "blow":
        used.append(end["t"])
    for k in range(len(f.rounds) - 1):
        chosen = (plan or {}).get(f"rest{k + 1}")
        until = f.rounds[k + 1][0]
        made = []
        for i, c in enumerate(chosen if chosen is not None else [{"kind": "auto"}]):
            name = f"r{k + 1}{'abc'[i]}"
            if c["kind"] == "auto":
                q = next((q for q in f.losses if q["blow"] is None and f.rounds[k][0] <= q["t"] < f.rounds[k][1] - .3 and all(abs(q["t"] - t) > .8 for t in used)), None)
                x = None if q else pick(f, k, used)
                made.append(loss(f, q, name, until) if q else blow(f, x, name, until) if x else None)
            else:
                made.append(make({"t": f.rounds[k][1]} | c if c["kind"] == "blood" else c, name, until))
            if made[-1]:
                used.append(made[-1]["t"])
        out[f"rest{k + 1}"] = [m for m in made if m]
    chosen = (plan or {}).get("end")
    if chosen is None:
        out["end"] = [end] if end else []
    else:
        made = []
        for i, c in enumerate(chosen):
            name = f"end{'abcdefgh'[i]}"
            made.append(end if c["kind"] == "auto" else make(c, name, f.end))
        same = lambda m: end and m is not end and end in made and m["kind"] == end["kind"] == "blow" and m["t"] == end["t"]  # 決着の一撃を 2 度見せない
        out["end"] = [m for m in made if m and not same(m)]
    if f.org == "ivf":  # 体の中の図でなく、選手の目線と外から見える傷で見せる団体
        import views
        out = {k: [views.retell(f, t) for t in rows] for k, rows in out.items()}
    return out


def tale(f):
    """試合前の比べ: 体と武器の事実。"""
    F = Facts()
    for s in SIDES:
        p, w = f.people[s], f.people[s]["weapon"]
        F.add(f"{f.names[s]}（{p['name']}・{p['country']}）: 身長 {p['heightCm']} センチ、体重 {p['weightKg']} キロ" + (f"、{p['age']} 歳" if p["age"] else "") + (f"、{p['wins']} 勝 {p['losses']} 敗（K.O. {p['kos']}）" if p["wins"] is not None else "") + f"。{p['tagline'].replace('木刀', '木の刀' if f.card.get('division') != 'shinken' else '刀').replace('ロープ', '白線')}", who=s)
        if w:
            F.add(f"{f.names[s]}の武器は{p['gear']}。重さ {w['massKg']:.1f} キロ、長さ {w['lengthM'] * 100:.0f} センチ、重心は握りから {w['balanceM'] * 100:.0f} センチ先。" + ("刃は無く、当てて潰す武器" if w["blunt"] else "刃で斬る武器"), who=s)
        elif p["gear"]:
            F.add(f"{f.names[s]}の武器は{p['gear']}（手にはめる）", who=s)
        if f.card.get("wounds"):
            old = cup.scars(f, s, where)
            F.add(f"{f.names[s]}は、前の試合までのけがを持ち越している。{cup.text(old)}（無傷の時に比べて）" if old else f"{f.names[s]}に、前の試合までの大きなけがは残っていない", who=s)
    a, b = (f.people[s] for s in SIDES)
    if a["weapon"] and b["weapon"]:
        F.add(f"武器の長さの差は {abs(a['weapon']['lengthM'] - b['weapon']['lengthM']) * 100:.0f} センチ、重さの差は {abs(a['weapon']['massKg'] - b['weapon']['massKg']):.1f} キロ")
    return F.rows


def totals(f, until=None):
    """結果の表: 当てた数・最速・失わせた血・受け。"""
    until = until or f.end
    out = {}
    for s in SIDES:
        foe = {"red": "blue", "blue": "red"}[s]
        mine = [x for x in f.blows if x["by"] == s and x["t"] <= until]
        k = f.b.ledger(until)[s]
        out[s] = {"swings": k["swings"], "landed": len(mine), "head": sum(spot(x) in ("頭", "こめかみ", "あご", "鼻", "目", "首") or any(k[0] in ("Head", "Face") for k in x.get("order", ())) for x in mine), "fastest": kmh(max((x["speed"] for x in mine), default=0)), "hardest": round(max((x.get("energy", 0) for x in mine), default=0)), "parried": k["parried"] - sum(1 for q in f.b.parries if q[1] == s and q[0] < f.rounds[0][0]), "downs": sum(1 for d in f.b.downs if d["who"] == foe and d["t"] <= until),
                  "bled": float(f.vitals[foe].at(until)["blood_lost_ml"]), "deepest": max((x["ml"] for x in mine), default=0), "points": sum(1 for t, w, _, good in f.points() if w == s and good)}
    return out


if __name__ == "__main__":
    import sys
    from fight import Fight
    fight = Fight(sys.argv[1])
    print("\n".join(r["text"] for r in tale(fight)))
    for t, w, s, _ in events(fight):
        if w >= 2:
            print(f"{t:7.2f} {w} {s}")
    for key, items in topics(fight).items():
        for topic in items:
            print(f"\n== {key} {topic['name']} {topic['kind']} t={topic['t']:.2f} {topic['chain']}")
            for beat in topic["beats"]:
                print("  [" + beat["name"] + "]", *(f"\n    {r['id']}. {r['text']}" for r in topic["facts"] if r["id"] in beat["facts"]))
    for k in range(len(fight.rounds) - 1):
        print("\n休み", *(f"\n    {r['text']}" for r in rest(fight, k)))
    print(totals(fight))
