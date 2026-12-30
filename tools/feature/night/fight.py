"""1 試合の記録（feature --seeds の 1 行と --clinic の表）を、番組の解析に使える形に読む。試合は変えない。

言葉も絵もここには無い。出すのは、測った値と、そのつながりだけ:
  blows      1 回の振り（または 1 発の拳）ごとの、速さ・乗った重さ・壊した組織の量・出血の増え方・意識の落ち方・折れた骨・落ちた部位
  bleeding   どの傷から、いつまでに、何 ml 流れたか（傷ごとの出血の速さを時間で足した物）
  mind       意識を下げていた物（脳しんとう・脳の酸素・脳の組織）と、脳へ酸素が届かなかった理由（血圧・血の中の酸素）

  py -3 -X utf8 tools/feature/night/fight.py <試合の場所>      読んだ物の一覧
"""
import csv
import json
import os
import re
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "bout")]
import record  # noqa: E402

SIDES = ("red", "blue")
WEAPONS = {"Katana": "刀", "Longsword": "ロングソード", "IronSword": "片手剣", "Shield": "盾", "WoodenClub": "こん棒", "Bat": "バット", "Staff": "六尺棒", "Tonfa": "トンファー", "Lightsaber": "光の刃", "Bokuto": "木の刀", "Shinai": "竹刀", "木刀": "木の刀"}  # 撲刀と同じ音なので、語りでは「木の刀」（docs/BOKUTO.md §4）
PARTS = {"Head": "頭", "Face": "顔", "Chest": "胸", "Abdomen": "腹", "Pelvis": "腰", "UpperArm": "上腕", "Forearm": "前腕", "Thigh": "太もも", "Shin": "すね", "Foot": "足", "Toe": "つま先", "Neck": "首", "Hand": "手", "Shield": "盾"}
FLESH = {"Skin": "皮膚", "HandSkin": "皮膚", "Muscle": "筋肉", "HandMuscle": "筋肉", "Bone": "骨", "Skull": "頭蓋骨", "Artery": "動脈", "Heart": "心臓", "Lung": "肺", "Liver": "肝臓", "Gut": "腸", "Stomach": "胃", "Kidney": "腎臓", "Spleen": "脾臓", "Brain": "脳", "Eye": "目", "Spine": "背骨"}
SHALLOW = {"皮膚", "筋肉", "骨", "頭蓋骨"}  # これ以外は血の通り道か臓器
LIMBS = {"UpperArm", "Forearm", "Hand", "Thigh", "Shin", "Foot"}
DOUBLE = {"IronSword", "Longsword", "クレイモア", "猪槍"}  # 両刃: どちらの縁が先でも刃（刃の向きのずれは 90 度まで）
LIMITS = {"concussion": "脳しんとう", "oxygen": "脳の酸素不足", "tissue": "脳の損傷", "none": "なし"}
SWING = .35      # これより短い間の、同じ人の当たりは 1 回の振り [s]
LONGEST = .9     # 刃が離れずに触れ続けても、これより後は別の 1 回とする [s]
AFTER = 1.5      # 当たりの後、体の反応を見る長さ [s]


def middle(pairs):
    """重み付きの真ん中 [(値, 重み)]。無ければ None。"""
    total, run = sum(w for _, w in pairs), 0.0
    for v, w in sorted(pairs):
        run += w
        if run >= total / 2:
            return v
    return None


def removed(x, spot):
    """その当たりが、その部位（部位, 側）から取り去った組織 [mL]。"""
    return sum(sum(g.values()) for (part, side), g in x["cut"].items() if ("Head" if part == "Face" else part, side) == spot)


def share_wounds(blows):
    """続けて当たった 2 つの当たりの両方に同じ傷を数えないように、その部位の組織を取り去った方だけに残す。"""
    for x in blows:
        for spot in [k for k in x["wounds"] if removed(x, k) == 0]:
            if any(y is not x and y["to"] == x["to"] and spot in y["wounds"] and removed(y, spot) > 0 and y["t"] < x["last"] + 1.0 and x["t"] < y["last"] + 1.0 for y in blows):
                x["bleed"] -= x["wounds"].pop(spot)


HEADS = {"Chin", "Temple", "Head", "Nose", "Eye", "Neck"}


def share_severed(blows, wounds):
    """続けて当たった 2 回の振りの両方の窓に、同じ部位が離れた瞬間が入ることがある。離れた時刻のすぐ前に当たっていた方だけに数える。"""
    for spot in {(x["to"], *k) for x in blows for k in x["severed"]}:
        w = wounds[spot]
        gone = float(w.t[int(np.flatnonzero(np.asarray(w.v["attached"]) == 0)[0])])
        near = [x for x in blows if x["to"] == spot[0] and spot[1:] in x["severed"]]
        own = max((x for x in near if x["t"] <= gone + .05), key=lambda x: x["t"], default=near[0])
        for x in near:
            if x is not own:
                x["severed"].remove(spot[1:])


def on_head(x):
    return x["main"]["part"] in ("Head", "Face") or x["kind"] == "fist" and x["main"]["zone"] in HEADS


def share_head(blows):
    """同じ時に当たった 2 発の拳: 頭の揺れは頭に当たった方、息と腹の働きは胴に当たった方だけに数える。"""
    for x in blows:
        others = [y for y in blows if y is not x and y["to"] == x["to"] and abs(y["t"] - x["t"]) < .15]
        if x["kind"] != "fist":
            continue
        if on_head(x):
            x["winded"], x["core"] = 0.0, (x["core"][0], x["core"][0])
        elif any(on_head(y) for y in others):
            x["mind"], x["shake"], x["spin"] = (x["mind"][0], x["mind"][0]), 0.0, 0.0


def weight(x):
    """その当たりが試合をどれだけ動かしたか。切断・骨折・失った組織・出血・意識・息・腹の働きを足した、見せる順のための点。"""
    return 30 * len(x["severed"]) + 8 * len(x["breaks"]) + min(15, x["ml"] / 12) + 4 * len(x["deep"]) + min(12, x["bleed"] / 3) + 30 * (x["mind"][0] - x["mind"][1]) * (x["shake"] > .02) + 12 * x["winded"] + 20 * max(0.0, x["core"][0] - x["core"][1]) * (x["kind"] == "fist") + 6 * x["disarmed"] + 5 * bool(x["down"]) + 2 * x["main"]["damage"]


def rows(path):
    return list(csv.DictReader(open(path, encoding="utf-8"))) if os.path.exists(path) else []


def num(x, other=0.0):
    try:
        v = float(x)
        return v if v == v else other
    except (TypeError, ValueError):
        return other


def side_name(side):
    return {"L": "左", "R": "右"}.get(side, "")


ROOTS = ("Head", "UpperArm", "Thigh", "Forearm", "Shin", "Hand", "Foot")   # 体に近い順

LOOSE = .03  # 握る点から最も近い柄までの隙間 [m]。無事な武器は 1 センチに届かない。これより離れると、武器が手から浮いて見える


def broken(path):
    """握った武器が壊れて分かれた所: [{t, who, was, left, gap}]。1 度に 7 % 以上軽くなったら、分かれたとみなす（削れは 1 度に 1 % に届かない）。"""
    if not os.path.exists(path):  # この欄を持たない、前に撮った記録
        return []
    last, out = {}, []
    for x in rows(path):
        if x["seat"] not in "01":
            continue
        who, kg, gap = SIDES[int(x["seat"])], num(x["mass_kg"]), num(x["grip_gap_m"])
        was = last.get(who)
        if was and was[0] == x["kind"] and kg < was[1] * .93:
            out.append({"t": num(x["t"]), "who": who, "was": was[1], "left": kg, "gap": gap})
        last[who] = (x["kind"], kg) if x["kind"] else None
    return out


def awake(parries, mind):
    """受けのうち、意識のある選手の物だけ（倒れて動かない選手の武器に、相手の武器が触れただけの物は、受けと呼ばない）。"""
    return [p for p in parries if mind(p[1], p[0]) > .05]


class Table:
    """時刻の順の数の表を、列の名前と時刻で引く。"""

    def __init__(self, items, columns, text=()):
        self.t = np.array([num(r["t"]) for r in items])
        self.v = {c: np.array([num(r[c]) for r in items]) for c in columns}
        self.v |= {c: np.array([r[c] for r in items]) for c in text}

    def index(self, t):
        return max(0, min(len(self.t) - 1, int(np.searchsorted(self.t, t + 1e-6)) - 1))

    def at(self, t):
        i = self.index(t)
        return {c: v[i] for c, v in self.v.items()}

    def span(self, column, a, b):
        i, j = self.index(a), self.index(b) + 1
        return self.v[column][i:max(i + 1, j)]


class Fight:
    def __init__(self, root):
        self.root = root.replace("\\", "/")
        r = f"{root}/record/bout"
        self.card = json.load(open(f"{root}/card.json", encoding="utf-8"))
        self.org = self.card.get("org", "vfc")
        self.line = json.loads(open(r + ".jsonl", encoding="utf-8").readline())
        self.info = json.load(open(r + ".info.json", encoding="utf-8"))
        self.people = {s: f["person"] | {"weapon": f["weapon"], "massKg": f["massKg"], "bloodMl": f["bloodMl"], "headY": f["headY"]} for s, f in zip(SIDES, self.info["fighters"])}
        self.names = {s: p["hudName"] for s, p in self.people.items()}
        for s, region in zip(SIDES, self.card.get("region") or ()):  # 国内の大会は、国でなく地方の代表（regionWord が "" なら、構えなどをそのまま）
            self.people[s]["country"] = region + self.card.get("regionWord", "代表")
        for s, gear in zip(SIDES, self.card.get("gear") or (None, None)):  # 手にはめる武器（カタール・ナックル…）の名は札に書く
            self.people[s]["gear"] = gear or self.weapon_name(s)
        self.counted = bool(self.info["countsDowns"])
        hits = rows(r + ".hits.csv")
        self.b = record.Bout(self.line, hits, rows(r + ".body.csv"), {s: f["label"] for s, f in zip(SIDES, self.info["fighters"])}, counted=self.counted)
        self.end, self.finish, self.winner, self.rounds = self.b.end, self.b.finish, self.b.winner, list(self.b.rounds)
        self.rounds[0] = (min(self.rounds[0][0] + self.card.get("intro", 0), self.rounds[0][1]), self.rounds[0][1])  # 始まりの合図までは、名乗りの時間
        self.loser = {"red": "blue", "blue": "red", None: None}[self.winner]
        kinds = {f["weapon"]["kind"]: self.people[s]["gear"] for s, f in zip(SIDES, self.info["fighters"]) if f["weapon"]}
        for h, name in ((h, kinds.get(str(h.get("tool")))) for h in self.b.hits):
            if h["blade"]:
                h["move"] = name or self.people[h["by"]]["gear"] or h["move"]
        vit = rows(r + ".vitals.csv")
        columns = [c for c in vit[0] if c not in ("t", "seat", "limiter", "state")]
        self.vitals = {s: Table([x for x in vit if x["seat"] == str(i)], columns, ("limiter", "state")) for i, s in enumerate(SIDES)}
        body = rows(r + ".body.csv")
        for i, s in enumerate(SIDES):  # 腹の働き（core。肝臓と腸の働きの小さい方）と、体の張り（tone。体を支える力）を、同じ表で引けるようにする
            mine = [x for x in body if x["seat"] == str(i)]
            for c in ("core", "tone"):
                self.vitals[s].v[c] = np.interp(self.vitals[s].t, [num(x["t"]) for x in mine], [num(x[c]) for x in mine])
        self.wounds = {}
        for x in rows(r + ".wounds.csv"):
            if x["seat"] in "01":
                self.wounds.setdefault((SIDES[int(x["seat"])], x["part"], x["side"]), []).append(x)
        self.wounds = {k: Table(v, [c for c in v[0] if c not in ("t", "seat", "part", "side")]) for k, v in self.wounds.items()}
        self.aid = [{"t": num(x["t"]), "who": SIDES[int(x["seat"])], "part": x["part"], "side": x["side"], "kind": x["kind"]} for x in rows(r + ".aid.csv") if x["seat"] in "01"]
        self.broke = [x for x in broken(r + ".gear.csv") if x["t"] < self.end]
        self.cuts = [x for x in hits if x["kind"] == "Cut" and x["attacker"] in SIDES and x["victim"] in SIDES and x["attacker"] != x["victim"]]
        self.own = [{"t": num(x["time"]), "who": x["victim"], "part": x["part"], "speed": num(x["speed"])} for x in hits if x["kind"] == "Cut" and x["attacker"] in SIDES and x["attacker"] == x["victim"] and any(k + ":" in (x["removed_victim"] or "") for k in FLESH)]  # 自分の刃が自分の体を削った時
        raw = np.loadtxt(r + ".motion.csv", delimiter=",", skiprows=1)
        names = open(r + ".motion.csv", encoding="utf-8").readline().strip().split(",")
        spots = [c[:-2] for c in names if c.endswith("_x")]
        self.motion = {s: {"t": raw[raw[:, 1] == i, 0]} | {k: raw[raw[:, 1] == i][:, names.index(k + "_x"):names.index(k + "_x") + 3] for k in spots} for i, s in enumerate(SIDES)}  # 1/240 s ごとの場所 [m]
        self.blows = self._swings(rows(r + ".strikes.csv")) + self._punches(hits)
        self.blows.sort(key=lambda x: x["t"])
        for x in self.blows:
            x["tool"] = {"足": "蹴り", "脚": "蹴り"}.get(x["tool"], x["tool"])
        for x in self.blows:
            self._effect(x)
        share_severed(self.blows, self.wounds)
        share_wounds(self.blows)
        share_head(self.blows)
        for x in self.blows:
            x["weight"] = weight(x)
        self.losses = self._losses()
        self.b.parries = awake(self.b.parries, lambda who, t: self.mind(who, t)["consciousness"])

    def _losses(self):
        """手足が体から離れた瞬間 [{"t", "who", "part"（体に近い側の、離れた部位）, "side", "blow"（その当たり。無ければ None）, "clash"（その時の受け。無ければ None）}]。"""
        out = {}
        for (who, part, side), w in self.wounds.items():
            gone = np.flatnonzero(np.asarray(w.v["attached"]) == 0)
            if len(gone) and gone[0] and part in ROOTS:
                t = float(w.t[gone[0]])
                key = (who, side, round(t, 1))
                if key not in out or ROOTS.index(part) < ROOTS.index(out[key]["part"]):
                    out[key] = {"t": t, "who": who, "part": part, "side": side}
        for x in out.values():
            x["t"] = max((k["t"] for k in self.b.breaks if k["who"] == x["who"] and k["what"] == "切断" and x["t"] - 1.0 <= k["t"] <= x["t"] + .05), default=x["t"])
            x["blow"] = min((y for y in self.blows if (x["part"], x["side"]) in y["severed"] and y["t"] - .06 <= x["t"]), key=lambda y: abs(y["last"] - x["t"]), default=None)
            own = [c for c in self.own if c["who"] == x["who"] and x["t"] - .4 <= c["t"] <= x["t"] + .02]
            x["own"] = max(c["speed"] for c in own) if own and x["blow"] is None else 0.0  # 自分の武器の刃が当たって離れたなら、その速さ
            x["clash"] = min((p for p in self.b.parries if abs(p[0] - x["t"]) < .15), key=lambda p: abs(p[0] - x["t"]), default=None)
        return sorted(out.values(), key=lambda x: x["t"])

    def weapon_name(self, side):
        w = self.people[side]["weapon"]
        return None if not w else WEAPONS.get(w["name"], w["name"])

    # ---- 当たり ----
    def _swings(self, strikes):
        """武器の当たりを、1 回の振りごとにまとめる（刃が触れ直した分・続けて別の部位に当たった分）。"""
        out = []
        for x in strikes:
            if x["victim"] not in "01" or x["seat"] not in "01" or x["seat"] == x["victim"]:
                continue
            by, to, t = SIDES[int(x["seat"])], SIDES[int(x["victim"])], num(x["t"])
            s = {"t": t, "part": x["part"], "side": x["side"], "zone": x["zone"], "speed": num(x["speed"]), "momentum": num(x["momentum"]), "twist": num(x["head_twist"]), "damage": num(x["damage"]), "cells": num(x["cells"]),
                 "from_tip": num(x["from_tip"], None), "edge": num(x["edge_deg"], None), "axis": num(x["axis_deg"], None), "down": num(x["down_deg"], None), "flank": num(x["flank_deg"], None),
                 "swing": tuple(num(x[f"swing_{c}"]) for c in "xyz"), "at": tuple(num(x[c]) for c in "xyz"), "target": x["target"]}
            if s["edge"] is not None and self.people[by]["weapon"] and self.people[by]["weapon"]["name"] in DOUBLE:
                s["edge"] = min(s["edge"], 180 - s["edge"])
            old = next((y for y in reversed(out) if y["by"] == by), None)
            if old and t - old["last"] < SWING and t - old["t"] < LONGEST:
                old["touch"].append(s)
                old["last"] = t
            else:
                out.append({"by": by, "to": to, "t": t, "last": t, "touch": [s], "kind": "weapon"})
        for y in out:
            y["main"] = max(y["touch"], key=lambda s: s["momentum"] + 4 * s["damage"] + s["cells"])  # その振りの中心の当たり
            y["speed"] = max(s["speed"] for s in y["touch"])
            y["mass"] = y["main"]["momentum"] / max(.5, y["main"]["speed"])  # 運んだ運動量 ÷ 速さ = 当たった点に乗っていた重さ
            y["tool"] = self.people[y["by"]]["gear"] or "武器"
        return out

    def _punches(self, hits):
        """拳・蹴り・はめた武器の当たり。乗った質量と体の分は、当たりの記録の注に入っている。"""
        out = []
        for x in hits:
            if x["kind"] != "Hit" or x["attacker"] not in SIDES or x["victim"] not in SIDES or x["attacker"] == x["victim"]:
                continue
            note = dict(re.findall(r"(\w+)=(-?[\d.]+)", x["note"] or ""))
            t = num(x["time"])
            other = {"fist:Left": "右", "fist:Right": "左"}.get(x["tool"], "-")  # 両手が同時に当たったら、技の名の左右で見分ける
            near = min(self.b.hits, key=lambda h: abs(h["t"] - t) + (0 if h["by"] == x["attacker"] else 9) + .005 * (other in h["move"]), default=None)
            s = {"t": t, "part": x["part"], "side": "", "zone": x["zone"], "speed": num(x["speed"]), "momentum": num(note.get("mass")) * num(x["speed"]), "twist": 0.0, "damage": num(x["d_damage"]), "cells": 0, "from_tip": None, "edge": None, "axis": None,
                 "down": None, "flank": None, "swing": None, "at": (num(x["px"]), num(x["py"]), num(x["pz"])), "target": ""}
            out.append({"by": x["attacker"], "to": x["victim"], "t": t, "last": t, "touch": [s], "main": s, "kind": "fist", "speed": s["speed"], "mass": num(note.get("mass")), "share": num(note.get("bodyShare")), "energy": num(x["energy"]), "force": num(x["force"]),
                        "tool": near["move"] if near and near["by"] == x["attacker"] and abs(near["t"] - t) < .02 else "拳", "clean": near["clean"] if near else True})
        return out

    def _effect(self, x):
        """当たりの前と後で、受けた側の体がどう変わったか。"""
        to, a, z = x["to"], x["t"] - .02, x["last"] + .6
        v, i = self.vitals[to], None
        x["cut"], x["bleed"], x["wounds"], x["severed"] = {}, 0.0, {}, []
        for (who, part, side), w in self.wounds.items():
            if who != to:
                continue
            old, later = w.at(a), w.at(z + .4)
            more = max(0.0, later["bleed_ml_s"] - old["bleed_ml_s"])
            if more > .05:
                x["wounds"][part, side] = float(more)
            x["bleed"] += more
            if old["attached"] and not later["attached"]:
                x["severed"].append((part, side))
        first, bites = {}, []
        for s in x["touch"]:
            if s["part"] in PARTS and s["part"] != "Hand":
                first.setdefault(("Head" if s["part"] == "Face" else s["part"], s["side"]), s["t"])
        x["high"] = {}  # 切れた動脈の、胸の真ん中（0）から頭（1）までの高さ {部位: 高さ}
        for r in self.cuts:  # この振りの間に、刃（槌の頭）が取り去った組織。服と髪は数えない
            t = num(r["time"])
            if r["part"] in PARTS and r["part"] != "Hand" and r["attacker"] == x["by"] and x["t"] - .03 <= t <= min(x["last"] + .45, x["t"] + LONGEST + .3) and self.blade_of(r) == x["kind"]:
                key = (r["part"], self._side(to, r["part"], a, z))
                size = self._cell(to, r["part"])
                spot = ("Head" if r["part"] == "Face" else r["part"], key[1])
                first[spot] = min(first.get(spot, t), t)
                if "Artery:" in (r["removed_victim"] or ""):
                    c, h = self.place(to, "chest", t), self.place(to, "head", t)
                    x["high"].setdefault(r["part"], float((np.array([num(r[k]) for k in ("px", "py", "pz")]) - c) @ (h - c) / max(1e-6, float((h - c) @ (h - c)))))
                for name, n in re.findall(r"(\w+):(\d+)", r["removed_victim"] or ""):
                    if name in FLESH:
                        bites.append((self.along(x["by"], t, [num(r[k]) for k in ("px", "py", "pz")]), int(n) * size))
                        g = x["cut"].setdefault(key, {})
                        g[FLESH[name]] = g.get(FLESH[name], 0.0) + int(n) * size
        x["severed"].sort(key=lambda k: ROOTS.index(k[0]) if k[0] in ROOTS else 9)  # 体に近い側を先に
        x["order"] = [k for k, _ in sorted(first.items(), key=lambda kv: kv[1])]  # 1 回の振りで当たった部位の順
        x["ml"] = sum(sum(g.values()) for g in x["cut"].values())
        x["bite"] = middle(bites) if x["kind"] == "weapon" and self.people[x["by"]]["weapon"] else None  # 組織を取り去った所の、武器の先からの長さ [m]（量で重みを付けた真ん中）
        x["deep"] = sorted({m for g in x["cut"].values() for m in g} - SHALLOW)  # 届いた動脈・臓器
        old = v.at(a)
        x["spin"] = max((r["head_spin"] for r in self.b.body[to] if x["t"] - .02 <= r["t"] <= x["last"] + .12), default=0.0) / 6.2832  # 頭が回された速さ [回転/s]
        x["mind"] = (float(old["consciousness"]), float(v.span("consciousness", x["t"], x["last"] + AFTER).min()))
        x["shake"] = float(v.span("concussion", x["t"], x["last"] + .3).max() - old["concussion"])
        x["winded"] = float(v.span("winded", x["t"], x["last"] + .8).max() - old["winded"])
        after = min((y["t"] for y in self.blows if y["to"] == to and y["t"] > x["last"] + .03), default=1e9)  # 連打なら、次の当たりの前まで
        x["core"] = (float(old["core"]), float(v.span("core", x["t"], min(x["last"] + .4, after - .01)).min()))
        x["disarmed"] = bool(old["armed"] and not v.span("armed", x["t"], x["last"] + 1.0).min())
        x["breaks"] = [k for k in self.b.breaks if k["who"] == to and x["t"] - .05 <= k["t"] <= x["last"] + .5]
        x["down"] = next((d for d in self.b.downs if d["who"] == to and x["t"] - .05 <= d["t"] <= x["last"] + 2.5), None)
        x["grounded"] = any(d["who"] == to and d["t"] < x["t"] - .05 and (d["up"] or 1e9) > x["t"] for d in self.b.downs)  # もう倒れている相手への当たり
        x["swing"] = self.fastest(x["by"], "tip", x["t"] - .35, x["t"]) if x["kind"] == "weapon" and self.people[x["by"]]["weapon"] else 0.0  # 当たる前の、武器の先の最高の速さ

    def along(self, side, t, spot):
        """その場所は、武器の先から柄尻へ向かって何 m の所か。"""
        m = self.motion[side]
        i = min(int(np.searchsorted(m["t"], t)), len(m["t"]) - 1)
        tip, axis = m["tip"][i], m["butt"][i] - m["tip"][i]
        return float((np.asarray(spot) - tip) @ axis / max(1e-6, float(np.linalg.norm(axis))))

    def blade_of(self, r):
        return "weapon" if r["tool"] not in ("Hand", "Foot") and "fist" not in r["tool"].lower() else "fist"

    def _cell(self, side, part):
        size = next((float(w.v["cell_ml"][0]) for (who, p, _), w in self.wounds.items() if who == side and p == ("Head" if part == "Face" else part)), 4.4)
        return size / 8 if part == "Face" else size  # 顔の層は、1 つの辺が頭の半分

    def _side(self, who, part, a, z):
        """手足のどちらか: 組織か出血の変わった方。"""
        if part not in LIMBS:
            return ""
        change = {}
        for side in "LR":
            w = self.wounds.get((who, part, side))
            if w is not None:
                old, new = w.at(a), w.at(z)
                change[side] = sum(abs(old[k] - new[k]) for k in ("skin", "muscle", "bone")) + abs(old["bleed_ml_s"] - new["bleed_ml_s"])
        return max(change, key=change.get) if change and max(change.values()) > 0 else ""

    # ---- 動き ----
    def place(self, side, spot, t):
        """その時刻の、頭・胸・武器の先などの場所。"""
        m = self.motion[side]
        return m[spot][max(0, min(len(m["t"]) - 1, int(round(t * 240)) - 1))]

    def path(self, side, spot, a, z):
        m = self.motion[side]
        i, j = np.searchsorted(m["t"], (a, z))
        return m["t"][i:j], m[spot][i:j]

    def fastest(self, side, spot, a, z):
        """a〜z の間の、いちばん速かった瞬間 [m/s]。1/60 s の間の動きから。"""
        _, p = self.path(side, spot, a, z)
        return float((np.linalg.norm(p[4:] - p[:-4], axis=1) * 60).max()) if len(p) > 4 else 0.0

    # ---- 血 ----
    def bleeding(self, side, until=None, since=0.0):
        """傷ごとの、流れた血の量 [ml] {(部位, 側): ml}（多い順）。"""
        until, out = until or self.end, {}
        for (who, part, s), w in self.wounds.items():
            if who != side:
                continue
            t = np.clip(np.append(w.t, until), since, until)
            out[part, s] = float((w.v["bleed_ml_s"] * np.diff(t)).sum())
        whole = sum(out.values())
        return dict(sorted(((k, v) for k, v in out.items() if v > .01 * max(1, whole)), key=lambda kv: -kv[1]))

    def opener(self, side, part, until=None):
        """その傷を開いた物: (時刻, 相手の当たり)。その部位の出血がいちばん増えた時の当たり。相手の当たりでなければ、当たりは None（own に、自分の刃だったか）。"""
        w = self.wounds[(side, *part)]
        flow = np.asarray(w.v["bleed_ml_s"], float)
        rise = np.where(np.asarray(w.t)[1:] <= (until or self.end), np.diff(flow), 0) if len(flow) > 1 else np.zeros(1)
        if rise.max() <= .5:
            return None
        a, z = float(w.t[int(rise.argmax())]), float(w.t[int(rise.argmax()) + 1])
        near = [x for x in self.blows if x["to"] == side and x["t"] - .05 <= z and x["last"] + .9 >= z and part in x["wounds"]]
        blow = max(near, key=lambda x: (removed(x, part) > 0, x["wounds"][part]), default=None)
        own = any(c["who"] == side and max(a, z - .5) <= c["t"] <= z + .02 for c in self.own)
        return {"t": blow["t"] if blow else z, "blow": blow, "own": own and blow is None}

    # ---- 意識 ----
    def mind(self, side, t):
        """その時刻の意識と、それを下げていた物。"""
        v = self.vitals[side].at(t)
        return {k: (float(x) if not isinstance(x, str) and k not in ("limiter", "state") else str(x)) for k, x in v.items()}

    def gear_kg(self, side, t):
        """その時刻に握っている武器の重さ [kg]（途中で壊れて分かれていれば、手に残った分）。"""
        return next((x["left"] for x in reversed(self.broke) if x["who"] == side and x["t"] <= t), self.people[side]["weapon"]["massKg"])

    def round_of(self, t):
        return next((i + 1 for i, (a, z) in reversed(list(enumerate(self.rounds))) if t >= a - .01), 1)

    def clock(self, t):
        """ラウンドの時計: (ラウンド, 始まりからの秒)。"""
        n = self.round_of(t)
        a, z = self.rounds[n - 1]
        return n, min(max(0.0, t - a), z - a)

    def when(self, t, link=""):
        """時刻の言い方。撲刀はラウンドが無いので、試合の始まりから。"""
        n, sec = self.clock(t)
        return f"試合開始から {sec:.0f} 秒" if self.org == "vkf" else f"第 {n} ラウンド{link} {sec:.0f} 秒"

    def points(self, a=0.0, z=1e9):
        """撲刀の一本・反則 [(時刻, 取った側, 名前)]。"""
        side = {n: s for s, n in self.b.names.items()}
        return [(e[0], side[e[2]], e[4], bool(e[3])) for e in self.line["events"] if e[1] == "call" and e[2] in side and a <= e[0] <= z]

    def parries(self, a=0.0, z=1e9):
        return [p for p in self.b.parries if a <= p[0] <= z]


def where(part, side=""):
    return side_name(side) + PARTS.get(part, part)


def describe(f, x):
    lost = "、".join(f"{where(*k)} " + "+".join(f"{m}{v:.0f}" for m, v in g.items()) for k, g in x["cut"].items())
    return (f"{x['t']:7.2f} {f.names[x['by']]}→{f.names[x['to']]} {x['tool']} {where(x['main']['part'], x['main']['side'])}[{x['main']['zone']}] {x['speed']:.1f}m/s {x['mass']:.2f}kg 削{x['ml']:.0f}ml({lost}) 血+{x['bleed']:.1f}ml/s{({where(*k): round(v, 1) for k, v in x['wounds'].items()} or str())} "
            f"意識{x['mind'][0]:.2f}→{x['mind'][1]:.2f} 揺{x['shake']:.2f} 息{x['winded']:.2f} {'断'+str(x['severed']) if x['severed'] else ''}{'折'+str(len(x['breaks'])) if x['breaks'] else ''}{' 武器を落とす' if x['disarmed'] else ''}{' 倒' if x['down'] else ''} 重み{x['weight']:.1f}")


if __name__ == "__main__":
    f = Fight(sys.argv[1])
    print(f.names, f.finish, f"{f.end:.1f}", [(round(a, 1), round(z, 1)) for a, z in f.rounds], {s: (p["gear"], p["massKg"], p["bloodMl"]) for s, p in f.people.items()})
    for x in sorted(sorted(f.blows, key=lambda x: -x["weight"])[:14], key=lambda x: x["t"]):
        print(describe(f, x))
    for d in f.b.downs:
        m = f.mind(d["who"], d["t"])
        print(f"倒 {d['t']:.2f} {f.names[d['who']]} up={d['up']} 意識{m['consciousness']:.2f} {m['limiter']} 酸素{m['brain_oxygen']:.2f} 供給{m['brain_supply']:.2f} 圧{m['pressure']:.2f} 失血{m['blood_lost_ml']:.0f}({m['blood_lost']:.2f}) 息{m['winded']:.2f} 血の酸素{m['blood_oxygen']:.2f} 揺れ{m['concussion']:.2f}")
    for s in SIDES:
        total = f.bleeding(s)
        print("血", f.names[s], f"{f.vitals[s].at(f.end)['blood_lost_ml']:.0f}ml", {where(*k): round(v) for k, v in list(total.items())[:6]})
