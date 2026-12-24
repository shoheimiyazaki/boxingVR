"""番組の計画と試合の記録から、2 人の話し手（tools/tvshow/prospective/run.js）へ渡す記録を作る。

時刻は番組の時間。話すのは選手の比較から当てた場所の図まで（つかみと答えは番組の語りが話す）で、その頭を 0 秒にする。
スローで見直している所は replay の印を付ける（集計に数えない）。倒れた理由（record.cause）は、体の中が見える解説にだけ渡す。
"""
import json

from record import COUNT, SIDES, STRONG, gap as distance


def talk_span(segs):
    a = next(s["at"] for s in segs if s["part"] == "tape")
    z = next(s["at"] for s in segs if s["part"] == "answer")
    return a, z


def dossier(p):
    f, r = p["profile"], p["profile"]["fightRecord"]
    rows = [f"{p['name']}（{p['hudName']}）— {p['tagline']}", f"- {f['age']}歳・{f['heightCm']} cm・{f['weightKg']} kg・{f['stance']}。出身 {f['birthplace']}、拠点 {f['hometown']}",
            f"- 戦績 {r['wins']}勝（{r['kos']} K.O.）{r['losses']}敗。トレーナー: {f['trainer']}", f"- リングネームの由来: {f['nicknameStory']}", f"- 戦い方: {f['fightingStyle']}", f"- 人柄: {f['personality']} 家族: {f['family']}", f"- 決め台詞: {f['quote']}"]
    for title, key in (("強み", "strengths"), ("弱み", "weaknesses"), ("経歴", "career"), ("逸話", "episodes")):
        rows += [f"- {title}:"] + [f"  - {x}" for x in f.get(key, [])]
    return "\n".join(rows)


def program(bout, segs, card, people):
    b, names = bout, bout.names
    start, stop = talk_span(segs)
    out, hits, breaks, samples = [], [], [], []

    def ev(t, who_sees, kind, text, who="", **k):
        out.append({"t": round(t - start, 2), "for": who_sees, "type": kind, "who": who, "text": text} | k)

    done = set()
    parts = [s["part"] for s in segs]
    for i, s in enumerate(segs):
        if not start <= s["at"] < stop:
            continue
        first = parts.index(s["part"]) == i
        whole = sum(x["dur"] for x in segs if x["part"] == s["part"])
        now = lambda t, s=s: s["at"] + (t - s["a"]) / s["speed"]
        if s["part"] == "tape":
            ev(s["at"], "実況", "tape", f"選手の比較（{s['dur']:.0f} 秒）: {names[s['who']]}の姿と、体と戦績の表", names[s["who"]], prefight=True)
        elif s["kind"] == "verdict":
            ev(s["at"], "実況", "verdict", f"決着の画面（{s['dur']:.0f} 秒）: 止めた映像に、勝った側の名前が出る")
        elif s["kind"] == "map":
            ev(s["at"], "実況", "result", f"当てた場所の図（{s['dur']:.0f} 秒）: 2 人の体の図に、試合を通して当たった所が点で出る")
        elif s.get("role") == "live":
            n = s["round"]
            if first:
                lying = [names[d["who"]] for d in b.downs if d["t"] < b.rounds[n - 1][0] < (d["up"] or 1e9)]
                ev(s["at"], "実況", "round_start", (f"第{n}ラウンド開始" if b.counted else "試合開始") + (f"（{lying[0]}はまだ倒れたままで、数えが続いている）" if lying else ""))
            elif s["a"] - segs[i - 1].get("b", s["a"]) > 1:
                ev(s["at"], "実況", "cut", f"{s['a'] - segs[i - 1]['b']:.0f} 秒後の場面（何も起きなかった間は映さない）")
            events(b, s, now, ev, done, hits, breaks, start)
        elif s.get("role") == "again":
            what = "倒れる所" if s.get("down") and not s.get("hit") else next(b.say_hit(h) for h in b.hits if h["t"] == s["hit"]) + "入る所"
            if first:
                ev(s["at"], "実況", "replay", f"見直しの映像（スロー、続けて {whole:.0f} 秒）: {what}")
            else:
                ev(s["at"], "実況", "cut", f"見直しの映像の続き（スロー、{s['dur']:.1f} 秒）: {what}")
            if s.get("hit"):
                h = next(h for h in b.hits if h["t"] == s["hit"])
                ev(now(h["t"]), "実況", "shown", f"映像の中で、いま当たった: {b.say_hit(h)}")
                hits.append(hit_row(b, h, now(h["t"]) - start) | {"replay": True})
            if s.get("down") and s["down"] not in done:
                done.add(s["down"])
            if s.get("down") and not s.get("hit"):
                d = next(d for d in b.downs if d["t"] == s["down"])
                ev(s["at"] + .1, "解説", "cause", f"{names[d['who']]}が倒れた理由（体の記録）: {b.say_cause(d)}", names[d["who"]])
        if s["kind"] == "clip" and s.get("role") != "tape":
            samples += sense(b, s, now, start)
    ev(stop, "実況", "end", "2 人の時間の終わり")
    org = card.get("org") or ("wvc" if b.counted else "vfc")
    events_file = {"red": names["red"], "blue": names["blue"], "event": "", "bout": f"{names['red']} 対 {names['blue']}", "org": org,
                   "rules": ["倒れたら 10 まで数える。数え終わるまでに立てなければ K.O." if b.counted else "ラウンドも数えも無い。倒れて動けないまま 6 秒たつと決着。",
                             "視聴者は、この 2 人の選手を今日初めて見る。",
                             "画面には、当たった技と場所の名前、かわした距離、時間" + ("、ラウンド、数えた数" if b.counted else "") + "が字で出ている。スローと図は視聴者にも見える。体の中のことは、画面には出ない。"],
                   "redDossier": dossier(people["red"]), "blueDossier": dossier(people["blue"]), "events": sorted(out, key=lambda e: e["t"])}
    return events_file, {"units": "距離は cm", "red": names["red"], "blue": names["blue"], "hits": sorted(hits, key=lambda h: h["t"]), "breaks": breaks, "samples": samples}


def hit_row(b, h, t):
    after = b.at(h["to"], h["t"] + .1)
    return {"t": round(t, 2), "attacker": b.names[h["by"]], "technique": None if h["blade"] else h["move"], "limb": h["move"], "victim": b.names[h["to"]], "region": h["where"], "zone": h["where"], "blocked": not h["clean"], "speed": round(h["speed"], 1),
            "momentum": round(2 * h["energy"] / max(.5, h["speed"]), 1), "energy": round(h["energy"], 1), "carved": {f"{h['where']}の{k}": n for k, n in h["carved"].items()} or None, "victimAfter": {"stamina": round(after["stamina"] * 100), "consciousness": round(after["consciousness"] * 100), "bruise": {}}}


def events(b, s, now, ev, done, hits, breaks, start):
    """生で流している区間の出来事。"""
    a, z, names = s["a"], s["b"], b.names
    for h in b.between(a, z - 1e-6):
        ev(now(h["t"]), "実況", "hit" if b.big(h) >= STRONG else "touch", f"当たり: {b.say_hit(h)}", names[h["by"]])
        hits.append(hit_row(b, h, now(h["t"]) - start))
    for x in b.breaks:
        if a <= x["t"] < z:
            ev(now(x["t"]), "実況", "fracture" if x["what"] == "骨" else "severed", f"{names[x['who']]}の{x['part']}が" + ("折れた" if x["what"] == "骨" else "断たれた"), names[x["who"]])
            breaks.append({"t": round(now(x["t"]) - start, 2), "who": names[x["who"]], "part": x["part"], "kind": "折れた" if x["what"] == "骨" else "断たれた"})
    what = "振り" if b.armed else "拳"
    for t, who, note in b.near:
        if a <= t < z:
            g = distance(note)
            ev(now(t), "実況", "defense", f"{names[who]}が{what}を外す" + (f"（{g[0]}の {g[1]} cm 横を通った）" if g else ""), names[who])
    for t, who, speed in b.parries:
        if a <= t < z:
            ev(now(t), "実況", "defense", f"{names[who]}が、毎秒 {speed:.0f} m の振りを武器か盾で受けた", names[who])
    for rows, say in ((b.counters, "相手が打っている最中に当てた"), (b.ripostes, "外してすぐに打ち返した")):
        for t, who in rows:
            if a <= t < z:
                ev(now(t), "実況", "defense", f"{names[who]}は、{say}", names[who])
    for side in SIDES if b.armed else ():  # 血は、体の 5 % を失うごとに解説へ
        for part in range(5, 60, 5):
            t = next((r["t"] for r in b.body[side] if r["blood_lost"] * 100 >= part), None)
            if t is not None and a <= t < z:
                ev(now(t), "解説", "blood", f"{names[side]}が失った血: 体の {part} %", names[side])
    for d in b.downs:
        who = names[d["who"]]
        if a <= d["t"] < z:
            ev(now(d["t"]), "実況", "knockdown", f"{who}、ダウン", who)
            ev(now(d["t"]), "解説", "cause", f"{who}が倒れた理由（体の記録）: {b.say_cause(d)}", who)
        for n in range(1, 11) if b.counted else ():
            t = d["t"] + n * COUNT
            if a <= t < z and t < (d["up"] or b.end + .1):
                ev(now(t), "実況", "count", f"カウント {n}", who)
        if d["up"] and a <= d["up"] < z:
            ev(now(d["up"]), "実況", "get_up", f"{who}が立った" + (f"（{d['count']} まで数えた）" if b.counted else ""), who)
    for n, (r0, r1) in enumerate(b.rounds):
        if a <= r1 < z and r1 < b.end - .01:
            lying = [names[d["who"]] for d in b.downs if d["t"] < r1 and (d["up"] or 1e9) > r1]
            ev(now(r1), "実況", "round_end", f"第{n + 1}ラウンド終了のゴング" + (f"（{lying[0]}は倒れたまま）" if lying else ""))
    if a <= b.end < z:
        win = names[b.winner] if b.winner else None
        ev(now(b.end), "実況", "ko" if "K.O" in b.finish else "decision", f"試合終了。{'K.O. で' if 'K.O' in b.finish else ''}{win + 'の勝ち' if win else '引き分け'}", win or "")


def sense(b, s, now, start):
    rows = []
    t = s["a"]
    while t < s["b"]:
        row = {"t": round(now(t) - start, 3)}
        r, l = b.at("red", t), b.at("blue", t)
        gap = round(100 * ((r["head_x"] - l["head_x"]) ** 2 + (r["head_z"] - l["head_z"]) ** 2) ** .5)
        for side in SIDES:
            x = b.at(side, t)
            row[side] = {"distance": gap, "stamina": round(x["stamina"] * 100), "consciousness": round(x["consciousness"] * 100), "down": x["state"] != "Standing", "technique": None, "defense": None}
        rows.append(row)
        t += .1 * s["speed"]
    return rows


def write(root, bout, segs, card, people):
    e, t = program(bout, segs, card, people)
    json.dump(e, open(f"{root}/b1.events.json", "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    json.dump(t, open(f"{root}/b1.telemetry.json", "w", encoding="utf-8"), ensure_ascii=False)
    json.dump({"out": root, "org": e["org"], "event": "", "bouts": [{}]}, open(f"{root}/talk.card.json", "w", encoding="utf-8"), ensure_ascii=False)
