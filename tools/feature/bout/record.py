"""1 試合の記録を読み、語りと絵の材料になる事実を出す（試合は変えない・映像も要らない）。

  <場所>/record/bout.jsonl      feature --seeds の 1 行（決着・ラウンド・技の始まり・倒れた / 立った時刻）
  <場所>/record/bout.hits.csv   feature --clinic の当たり 1 つごとの記録
  <場所>/record/bout.body.csv   同じく 60 分の 1 秒ごとの体の中

いちばん大事な部品は cause(): **倒れた理由を、直前の当たりではなく体の記録から決める**。直前の当たりを理由にすると、
腹を打たれ続けて息が尽きた選手を「ジャブ一発で倒れた」と語ってしまう（2026-12-25、ドミトリー対ヨアンドリの種 15）。
"""
import csv
import json
import os
import re

SIDES = ("red", "blue")
MOVES = {"Jab": "左ジャブ", "Cross": "右ストレート", "LeadHook": "左フック", "RearHook": "右フック", "LeadUppercut": "左アッパー", "RearUppercut": "右アッパー", "Overhand": "上から落とす右",
         "BodyJab": "腹へのジャブ", "BodyCross": "腹への右ストレート", "LeadBodyHook": "左のボディブロー", "RearBodyHook": "右のボディブロー"}
DEFENSES = {"Block": "腕で受ける", "Sway": "上体を反らす", "Slip": "頭を横へ外す", "Duck": "沈む", "Weave": "くぐる", "StepBack": "下がる", "Parry": "はじく", "Evade": "かわす"}
ZONES = {"Chin": "あご", "Temple": "こめかみ", "Head": "頭", "Nose": "鼻", "Eye": "目", "Neck": "首", "Body": "腹", "Heart": "胸", "Liver": "右の脇腹", "SolarPlexus": "みぞおち", "Spleen": "左の脇腹", "Kidney": "腰の横",
         "Guard": "構えた腕", "Elbow": "肘", "Shoulder": "肩", "Arm": "腕", "Hand": "手", "Leg": "脚", "Thigh": "太もも", "Knee": "膝", "Shin": "すね", "Foot": "足", "Groin": "股", "Back": "背中"}
TOOLS = {"ironsword": "剣", "katana": "刀", "longsword": "長い剣", "staff": "棒", "club": "棍棒", "bat": "バット", "shield": "盾", "tonfa": "トンファー", "sickle": "鎌", "lightsaber": "光る刃"}
ARMS, LEGS = {"Guard", "Elbow", "Shoulder", "Arm", "Hand"}, {"Leg", "Thigh", "Knee", "Shin", "Foot"}
FLESH = {"Skin": "皮膚", "Muscle": "肉", "Bone": "骨", "Organ": "内臓", "Hair": "髪", "Eye": "目"}
BONES = {"Head": "頭の骨", "Chest": "胸の骨", "Pelvis": "腰の骨", "UpperArm": "上腕の骨", "Forearm": "前腕の骨", "Thigh": "太ももの骨", "Shin": "すねの骨"}
HEAD, BODY = {"Chin", "Temple", "Head", "Nose", "Eye", "Neck"}, {"Body", "Heart", "Liver", "SolarPlexus", "Spleen", "Kidney"}
STRONG = 6  # big() がこの値から「強い当たり」: 画面で金色にし、実況のマイクを動かす。軽い当たりまでマイクを動かすと、1 発ずつの読み上げになった（2026-12-25）
COUNT = 1.678  # 数え 1 つの長さ [s]（10 で 16.78 s。試合の決まり）



def punch(move, hand):
    """拳の技の、出した手に合わせた名（hand は 0 が左）。MOVES は右利きの構えの名なので、サウスポーの選手は左右が入れ替わる。"""
    name = MOVES.get(move)
    if name and ("左" in name and hand == 1 or "右" in name and hand == 0):
        return name.translate(str.maketrans("左右", "右左"))
    return name


def _num(x):
    try:
        return float(x)
    except (TypeError, ValueError):
        return 0.0


def carved(r):
    """1 行の記録で削れた物 {材質: セル}。"""
    return {FLESH[k]: int(n) for k, n in re.findall(r"(\w+):(\d+)", r.get("removed_victim") or "") if k in FLESH}


def gap(note):
    """かわした記録の文から、当たるまでの距離（部位、cm）。無ければ None。"""
    m = re.search(r"(頭|体)の (\d+) cm", note)
    return (m[1], int(m[2])) if m else None


class Bout:
    def __init__(self, line, hits, body, names, counted=True):
        self.names, self.end, self.finish = names, line["time"], line["finish"]
        self.counted = counted  # 倒れたら 10 まで数える決まりか（武器の試合は、数えずに動けなくなったら終わる）
        self.armed = any(r["kind"] == "WeaponHit" for r in hits)
        self.shield = {r["attacker"] for r in hits if r["tool"] == "Shield"}
        self.checksum = line.get("checksum", "")
        self.winner = SIDES[line["seat"]] if line.get("seat") in (0, 1) and line.get("winner") else None
        side = {n: s for s, n in names.items()}
        ev = sorted(line["events"], key=lambda e: e[0])
        self.moves = [(e[0], side[e[2]], int(e[3]), e[4]) for e in ev if e[1] == "move" and e[2] in side]
        self.defends = [(e[0], side[e[2]], e[4]) for e in ev if e[1] == "defend" and e[2] in side]
        self.near = [(e[0], side[e[2]], e[4]) for e in ev if e[1] in ("*NearMiss", "*Evade") and e[2] in side and e[3] >= .8]  # かわした側
        self.near = [x for i, x in enumerate(self.near) if (gap(x[2]) or ("", 9))[1] >= 1 and not any(y[1] == x[1] and 0 <= x[0] - y[0] < .4 for y in self.near[:i])]  # 0 cm は触れている。同じ振りは 1 回だけ
        self.parries = [(e[0], side[e[2]], _num(e[4].split(" ")[0])) for e in ev if e[1] == "*Parry" and e[2] in side]  # 武器で受けた側と、受けた振りの速さ [m/s]
        self.counters = [(e[0], side[e[2]]) for e in ev if e[1] == "*Counter" and e[2] in side]  # 相手が打っている最中に当てた側
        self.ripostes = [(e[0], side[e[2]]) for e in ev if e[1] == "*Riposte" and e[2] in side]  # 外してすぐ打ち返した側
        starts, stops = [e[0] for e in ev if e[1] == "round"], [e[0] for e in ev if e[1] == "break"]
        self.rounds = [(a, min([b for b in stops if b > a] + [self.end])) for a in starts if a < self.end]
        self.body = {s: [] for s in SIDES}
        for r in body:
            if int(r["seat"]) < 2:
                self.body[SIDES[int(r["seat"])]].append({k: (v if k == "state" else _num(v)) for k, v in r.items()})
        self.hits = [h for h in (self._hit(r) for r in hits) if h]
        self._carve(hits)
        self._join()
        self.breaks = [{"t": _num(r["time"]), "who": r["victim"], "what": "骨" if r["kind"] == "Bone" else "切断", "part": BONES.get(r["part"], r["part"])}
                       for r in hits if r["kind"] in ("Bone", "Sever") and r["victim"] in SIDES]
        self.downs = []
        for e in ev:
            if e[1] == "down" and e[2] in side:
                up = next((u[0] for u in ev if u[1] == "up" and u[2] == e[2] and u[0] > e[0]), None)
                self.downs.append({"t": e[0], "who": side[e[2]], "up": up, "count": min(9, int((up - e[0]) / COUNT)) if up and counted else None})
        for d in self.downs:
            d["cause"] = self.cause(d)

    # ---- 当たり ----
    def _hit(self, r):
        if r["kind"] not in ("Hit", "WeaponHit") or r["attacker"] not in SIDES or r["victim"] not in SIDES or r["attacker"] == r["victim"]:
            return None
        t, tool = _num(r["time"]), r["tool"]
        hand = 0 if "Left" in tool else 1 if "Right" in tool else None
        name = None
        if tool.startswith("fist"):
            near = [m for m in self.moves if m[1] == r["attacker"] and m[2] == hand and -.05 < t - m[0] < .7]
            name = punch(near[-1][3], hand) if near else None
            name = name or ("盾を持つ手" if hand == 0 and r["attacker"] in self.shield else "左の拳" if hand == 0 else "右の拳")
        name = name or next((v for k, v in TOOLS.items() if k in tool.lower()), "足" if "kick" in tool.lower() or "foot" in tool.lower() else "武器")
        zone = r["zone"]
        blade = r["kind"] == "WeaponHit"  # 刃や棒が腕に当たったのは、受けたのではなく腕を打たれた
        where = "前腕" if blade and zone == "Guard" else ZONES.get(zone, "体")
        return {"t": t, "by": r["attacker"], "to": r["victim"], "move": name, "zone": zone, "where": where, "blade": blade, "speed": _num(r["speed"]), "energy": _num(r["energy"]),
                "head": _num(r["d_concussion"]), "damage": _num(r["d_damage"]), "clean": blade or zone not in ARMS, "area": "head" if zone in HEAD else "body" if zone in BODY else "arm" if zone in ARMS else "leg" if zone in LEGS else "other",
                "cut": sum(carved(r).values()), "carved": carved(r)}

    def _carve(self, rows):
        """刃が当たってから通り抜けるまでに斬った量は、別の行（Cut）に細かく入っている。始まりの当たりに足す。"""
        blades = [h for h in self.hits if h["blade"]]
        for r in rows:
            if r["kind"] != "Cut" or r["attacker"] == r["victim"]:
                continue
            t = _num(r["time"])
            h = next((h for h in reversed(blades) if h["by"] == r["attacker"] and h["to"] == r["victim"] and -.03 <= t - h["t"] < .5), None)
            if h:
                for k, n in carved(r).items():
                    h["carved"][k] = h["carved"].get(k, 0) + n
                    h["cut"] += n

    def _join(self):
        """1 回の振りの中で、刃が同じ所に触れ直した分（.35 秒以内）は 1 つの当たりにまとめる。"""
        out = []
        for h in self.hits:
            old = next((x for x in reversed(out) if h["blade"] and x["blade"] and x["by"] == h["by"] and x["area"] == h["area"] and h["t"] - x["last"] < .35), None)
            if old:
                old["last"] = h["t"]
                old["head"], old["damage"], old["cut"] = old["head"] + h["head"], old["damage"] + h["damage"], old["cut"] + h["cut"]
                old["carved"] = {k: old["carved"].get(k, 0) + h["carved"].get(k, 0) for k in {**old["carved"], **h["carved"]}}
            else:
                out.append(h | {"last": h["t"]})
        self.hits = out

    def at(self, side, t):
        rows = self.body[side]
        return rows[max(0, min(len(rows) - 1, int(round(t * 60)) - 1))]

    def between(self, a, b, **want):
        return [h for h in self.hits if a <= h["t"] <= b and all(h[k] == v for k, v in want.items())]

    def big(self, h):
        """1 つの当たりの大きさ（再生に選ぶ順・画面に名前を出すかどうか）。意識を飛ばした分と、体を壊した分。"""
        return h["head"] * 20 + h["damage"] + min(6, h["cut"] / 20)

    # ---- 倒れた理由 ----
    def cause(self, d):
        """倒れた理由: head（頭を打たれた）・breath（息が尽きた）・blood（血を失った）・balance（意識はあるまま崩れた）。"""
        who, t = d["who"], d["t"]
        now = self.at(who, t)
        begin = t
        while begin > max(0, t - 30) and self.at(who, begin)["consciousness"] < .97:
            begin -= 1 / 60
        shake = max(self.at(who, begin + i / 60)["concussion"] for i in range(int((t - begin) * 60) + 2))
        dry = 1 - now["brain_perfusion"]
        last = self.between(t - 1.5, t + .05, to=who)
        blow = max(last, key=self.big, default=None)
        if now["consciousness"] > .6:
            return {"kind": "balance", "from": begin, "hit": blow}
        if dry > shake:
            kind = "blood" if now["blood_lost"] > .12 else "breath"
            return {"kind": kind, "from": begin, "blood": now["blood_lost"], "hits": self.between(t - 25, t, to=who, area="body")}
        window = self.between(max(begin - .1, t - 4), t + .05, to=who)
        return {"kind": "head", "from": begin, "hit": max(window, key=lambda h: h["head"], default=blow)}

    # ---- その時点までの集計（未来は入れない） ----
    def ledger(self, t, since=0.0):
        out = {}
        for s in SIDES:
            mine = self.between(since, t, by=s)
            out[s] = {"swings": sum(1 for m in self.moves if m[1] == s and since <= m[0] <= t), "head": sum(h["clean"] and h["area"] == "head" for h in mine), "body": sum(h["clean"] and h["area"] == "body" for h in mine),
                      "limbs": sum(h["clean"] and h["area"] in ("arm", "leg") for h in mine), "blocked": sum(not h["clean"] for h in mine), "parried": sum(1 for p in self.parries if p[1] == s and since <= p[0] <= t), "downs": sum(1 for d in self.downs if d["who"] == s and since <= d["t"] <= t)}
        return out

    def quiet(self, a, b, least=4.0):
        """a〜b 秒の中で、当たりも振りも倒れた選手も無い長い間（切って短くしてよい所）。"""
        busy = sorted([a] + [h["t"] for h in self.hits] + [m[0] for m in self.moves] + [b])
        busy = [x for x in busy if a <= x <= b]
        gaps = [(x + 1.0, y - 1.2) for x, y in zip(busy, busy[1:]) if y - x > least]
        return [(x, y) for x, y in gaps if y - x > 1.5 and not any(d["t"] < y and (d["up"] or self.end) > x for d in self.downs)]

    # ---- 言葉 ----
    def say_hit(self, h):
        return f"{self.names[h['by']]}の{h['move']}が{self.names[h['to']]}の{h['where']}へ" + ("" if h["clean"] else "（受けられた）")

    def say_cause(self, d):
        c, who = d["cause"], self.names[d["who"]]
        if c["kind"] == "head" and c["hit"]:
            return f"{self.say_hit(c['hit'])}。{d['t'] - c['hit']['t']:.1f} 秒後に倒れた。頭を揺らされて意識が落ちた"
        if c["kind"] == "breath":
            where = {}
            for h in c["hits"]:
                where[h["where"]] = where.get(h["where"], 0) + 1
            return f"頭への一発ではない。倒れる前の 25 秒で{'・'.join(f'{k} {v} 発' for k, v in sorted(where.items(), key=lambda x: -x[1]))}を打たれて息が詰まり、頭へ行く酸素が足りなくなった。倒れる {d['t'] - c['from']:.1f} 秒前から意識が落ち始めていた"
        if c["kind"] == "blood":
            return f"血を失って意識が落ちた（失った血は体の {c['blood'] * 100:.0f} %）"
        return f"{who}は意識があるまま、体勢を崩して倒れた" + (f"（直前に{self.say_hit(c['hit'])}）" if c.get("hit") else "")


def load(root):
    r = f"{root}/record/bout"
    card = json.load(open(f"{root}/card.json", encoding="utf-8"))
    line = json.loads(open(r + ".jsonl", encoding="utf-8").readline())
    people = {s: person(i) for s, i in zip(SIDES, card["fighters"])}
    names = {s: p["hudName"] for s, p in people.items()}
    read = lambda p: list(csv.DictReader(open(p, encoding="utf-8")))
    return Bout(line, read(r + ".hits.csv"), read(r + ".body.csv"), names, counted=card.get("rules") != "death"), card, people


def person(key):
    here = os.path.dirname(os.path.abspath(__file__))
    path = f"{here}/../../../games/MiniRing/Characters/roster/{key}/fighter.json"
    return json.load(open(path, encoding="utf-8-sig"))


if __name__ == "__main__":
    import sys
    b, _, _ = load(sys.argv[1])
    print(b.names, b.finish, b.end, "回", b.rounds)
    for d in b.downs:
        print(f"{d['t']:.2f} {b.names[d['who']]} 倒れる → {d['up']} ({d['count']}) {b.say_cause(d)}")
    print(b.ledger(b.end))
    print("静かな所", b.quiet(0, b.end))
    for h in sorted(b.hits, key=lambda h: -b.big(h))[:6]:
        print(f"{h['t']:.2f} {b.say_hit(h)} {b.big(h):.1f}")
