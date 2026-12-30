"""勝ち抜きの大会: けがの持ち越し・勝ち上がり・試合の間の治療（docs/KENDO.md「勝ち抜きの大会で、けがを持ち越す」）。

show.json に足す物:
- "bracket": [["q1", "q2", "q3", "q4"], ["s1", "s2"], ["f"]]（試合の id。並びは表の左から。次の段の n 番目は、前の段の 2n・2n+1 番目の勝者どうし）
- "regions": {選手の id: 地方}（入場などの国の欄に「○○代表」と出す。"regionWord": "" を足せば「代表」を付けず、構えなどをそのまま出す）
- 試合の "carry": [赤が前に戦った試合の id, 白の]（その試合の終わりの欠損を負って始まる）
- 試合の "before": [{"on": "bracket"|"treat", "who", "say"}]（対戦カードの前の画面と台詞）
"""
import json
import os

SIDES = ("red", "blue")


def waves(ones):
    """同時に記録してよい試合の組: 前の試合のけがを持ち越す試合は、その後の組。"""
    left, done, out = list(ones), set(), []
    known = {x["id"] for x in ones}
    while left:
        now = [x for x in left if all(c not in known or c in done for c in x.get("carry") or [])]
        if not now:
            raise SystemExit("carry が輪になっています")
        out.append(now)
        done |= {x["id"] for x in now}
        left = [x for x in left if x not in now]
    return out


def wounds(show, spec, one):
    """この試合の始めの欠損のファイル [赤, 白]（その選手が前の試合の終わりに負っていた物）。"""
    if not one.get("carry"):
        return None
    out = []
    for who, back in zip(one["card"]["fighters"], one["carry"]):
        old = next(x for x in spec["fights"] if x["id"] == back)
        path = f"{show}/{back}/record/next.{old['seed']}.{old['card']['fighters'].index(who)}.json"
        if not os.path.exists(path):
            raise SystemExit(f"{one['id']}: {who} の前の試合 {back} の欠損がありません（死んだ選手は次に出られません）")
        out.append(path)
    return out


def state(show, spec, fights, until=None):
    """勝ち上がり: 出場者 [(地方, 名)] と、段ごとの勝者の出場者の番号（まだなら None）。fights(id) は試合の記録、until はその試合の前まで。"""
    order = [x["id"] for x in spec["fights"]]
    past = set(order[:order.index(until)] if until else order)
    regions, slots, ids = spec.get("regions", {}), [], []
    for i in spec["bracket"][0]:
        f = fights(i)
        ids += [f.people[s]["id"] for s in SIDES]
        slots += [(regions.get(f.people[s]["id"], ""), f.names[s]) for s in SIDES]
    won = [[ids.index(fights(i).people[fights(i).winner]["id"]) if i in past and fights(i).winner else None for i in row] for row in spec["bracket"]]
    return slots, won


def scars(f, side, where, most=3):
    """始まる時に残っているけが [(部位, 失った物, 残りの割合)]。重い順。"""
    out = []
    for (who, part, lr), w in f.wounds.items():
        if who != side:
            continue
        x = w.at(0)
        if not x["attached"]:
            out.append((where(part, lr), "失った", 0.0))
            continue
        left = [(name, float(x[k] / x[k + "0"])) for name, k in (("筋肉", "muscle"), ("骨", "bone")) if x[k + "0"] > 0]
        name, share = min(left, key=lambda r: r[1], default=("", 1.0))
        if share < .93:
            out.append((where(part, lr), name, share))
    return sorted(out, key=lambda r: r[2])[:most]


def text(rows):
    return "、".join(f"{p}を{k}" if k == "失った" else f"{p}の{k}は {round(100 * s)} パーセント" for p, k, s in rows)
