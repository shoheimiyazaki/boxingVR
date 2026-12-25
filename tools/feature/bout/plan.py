"""試合の記録から、番組の計画（どこを・どの順で・どのカメラで見せるか）と撮りの一覧を決める。決まりだけで決め、LLM は使わない。

番組の形（1 本の問いで通す）:
  つかみ     誰かが倒れる直前で映像を止める（結末は見せない）。どの場面かは演出役が選び、語りが問いを置く
  題名・比較  2 人の体と戦績
  試合       ラウンドごと。カメラは手の止まった所で切り替え、倒れたら倒れた選手へ寄る。何も起きない長い間は切る
  決着       最後の 1 コマを止めて、勝った側を出す
  見直し     ラウンドの終わりと決着の後に、倒れた理由になった当たりをスローで（理由は record.cause）
  答え       当てた場所の図と、問いの答え

segments: {"kind": clip|title|map|answer, "at", "dur", "part", "take", "from"（撮りの中の秒）, "a", "b"（試合の秒）, "speed", ...}
"""
import json

LIGHT = {"ambient": .42, "key": .4, "lamp": .55, "window": .12, "cageSpotIntensity": 1.0, "cageSpotColor": [1, .95, .88], "vignette": .55, "exposure": .95}  # 部屋を落とし、リングの上だけを照らす（昼の部屋のままだと、床と壁が白く飛んで字と選手が沈む）
SLOW, FALL = .2, .5  # 見直しの速さ: 当たり / 倒れる所
ROUND_LEAD, ROUND_TAIL = .4, 1.0


def openings(b):
    """つかみに使える場面 [{"a", "b", "what"}]: 倒れる一人ひとりの、倒れる直前まで。頭への一発なら当たる直前で、体が崩れて倒れたなら崩れ始めた所で止める。"""
    out = []
    for d in b.downs:
        h = d["cause"].get("hit") if d["cause"]["kind"] != "balance" else None
        z = h["t"] - .06 if h else d["t"] - .2
        what = f"{b.say_hit(h)}、その直前で止まる" if h else f"{b.names[d['who']]}が崩れていき、倒れる直前で止まる"
        out.append({"a": max(0, z - 3.35), "b": z, "what": what})
    # 倒れなかった大きい当たりも候補にする（倒れた所しか無いと、問いが「なぜ倒れたか」だけになる）
    for h in sorted((h for h in b.hits if h["clean"] and not any(-1 < d["t"] - h["t"] < 2 for d in b.downs)), key=lambda h: -b.big(h))[:2]:
        if h["t"] > 3.4:
            out.append({"a": h["t"] - 3.4, "b": h["t"] - .06, "what": f"{b.say_hit(h)}、その直前で止まる（この当たりでは倒れない）"})
    return out


def program(bout, opening=0, tall=180):
    """番組の計画と撮り。opening は openings の番号。返り値は (segments, takes)。"""
    b, segs, takes = bout, [], {}

    def plain(name, a, z, **k):
        return takes.setdefault(name, {"name": name, "from": round(max(0, a), 3), "to": round(z, 3)} | k)
    take = framed(plain, tall)

    def clip(part, name, a, z, **k):
        t = takes[name]
        v = t.get("speed", 1.0)
        a, z = max(a, t["from"]), min(z, t["to"])
        segs.append({"kind": "clip", "part": part, "take": name, "from": (a - t["from"]) / v, "dur": (z - a) / v, "a": a, "b": z, "speed": v} | k)

    def screen(kind, part, dur, **k):
        segs.append({"kind": kind, "part": part, "dur": dur} | k)

    # --- つかみ: 倒れる直前まで ---
    o = openings(b)[opening]
    take("open", o["a"], o["b"] + .05, on="pair", el=5, zoom=.72, speed=.5)
    clip("open", "open", o["a"], o["b"], role="hook")
    screen("title", "title", 4.2)
    for who in ("red", "blue"):  # 比較: 構えて向き合うまでの姿に、体と戦績の表を重ねる
        take(f"tape{who}", 0, 1.95, on=who, az=20 if who == "red" else -20, el=5, dist=2.3, distTo=2.0, fov=38, speed=.3)
        clip("tape", f"tape{who}", 0, 1.95, role="tape", who=who)

    # --- 試合 ---
    shown = set()
    for n, (start, stop) in enumerate(b.rounds):
        for name, c0, c1 in round_shots(b, n, take):
            clip(f"round{n + 1}", name, c0, c1, role="live", round=n + 1)
        if n + 1 < len(b.rounds):
            again(b, f"rest{n + 1}", [d for d in b.downs if start <= d["t"] <= stop][-1:], (start, stop), shown, take, clip)
    # --- 決着: 最後の 1 コマを止めて、勝った側の名前を出す。すぐに見直しへ移ると、実況が結果を言う間が無く、見る側にも終わったことが伝わらない ---
    screen("verdict", "verdict", 4.0)
    # --- 決着の後: まだ見直していない倒れ方と、大きかった当たり ---
    again(b, "after", [d for d in b.downs if d["t"] not in shown], (0, b.end), shown, take, clip)
    screen("map", "map", 11.0)
    screen("answer", "answer", 12.0)  # bout.ANSWER と同じ
    t = 0.0
    for s in segs:
        s["dur"] = round(s["dur"] * 60) / 60
        s["at"], t = round(t, 4), t + s["dur"]
    return segs, list(takes.values())


def framed(take, tall):
    """2 人を写す撮りを、背丈の分だけ引いて見る点を上げる take（大きい選手の頭が得点板の裏へ入らないように。tall は高いほうの身長 cm）。"""
    over = max(0, tall - 180) / 100
    lift, back = round(.1 + over * .5, 3), 1.04 + over * .5

    def make(name, a, z, **k):
        if k.get("on") == "pair":
            k |= {"rise": lift, "zoom": round(k["zoom"] * back, 3)}
        return take(name, a, z, **k)
    return make


def round_shots(b, n, take):
    """n 番目のラウンドを生で見せる撮りの並び [(撮りの名前, 始まり, 終わり)]。要る撮りは take で足す。"""
    start, stop = b.rounds[n]
    a, z = max(0, start - ROUND_LEAD), min(b.end + .8, stop + ROUND_TAIL)
    cams = {"A": dict(on="pair", el=9, zoom=.86), "L": dict(on="pair", el=4, az=-16, zoom=.7), "C": dict(on="pair", el=20, az=20, zoom=.82)}
    for c, k in cams.items():
        take(f"r{n}{c}", a, z, **k)
    out = []
    for c0, c1, cam in cuts(b, a, z, n):
        if cam in cams:
            out.append((f"r{n}{cam}", c0, c1))
        else:  # 倒れた選手（F）・立っている相手（O）
            who = cam[1:] if cam[0] == "F" else ("blue" if cam[1:] == "red" else "red")
            name = f"r{n}{cam[0]}{who}{int(c0 * 10)}"
            take(name, c0, c1, on=who, az=66 if cam[0] == "F" else -14, el=44 if cam[0] == "F" else 4, dist=3.3 if cam[0] == "F" else 2.4, distTo=2.7 if cam[0] == "F" else 2.2, fov=38)  # 倒れた選手はロープ越しに隠れるので、上から
            out.append((name, c0, c1))
    return out


def cuts(b, a, z, n):
    """ラウンドの中のカメラの切り替え [(始まり, 終わり, カメラ)]。打ち合いの最中には切らない。倒れている間は、倒れた選手と相手を行き来する。"""
    holds = []
    for d in b.downs:
        if a <= d["t"] < z:
            up = min(d["up"] or 1e9, z)
            stay, t = f"F{d['who']}", d["t"] + 1.3
            while t < up - .05:
                left = up - t
                part = min(left, 4.5 if stay[0] == "F" else 2.4)
                if left - part < 3.2:  # 立つ（数え終わる）所は、必ず倒れた選手を見せる
                    stay, part = f"F{d['who']}", left
                holds.append((t, t + part, stay))
                t, stay = t + part, (f"O{d['who']}" if stay[0] == "F" else f"F{d['who']}")
    for i, (h0, h1, _) in enumerate(holds):  # 前のラウンドから倒れたまま
        if h0 < a:
            holds[i] = (a, h1, holds[i][2])
    carried = [d for d in b.downs if d["t"] < a and (d["up"] or 1e9) > a]
    if carried:
        holds.append((a + 1.2, min(carried[0]["up"] or 1e9, z), f"F{carried[0]['who']}"))
    out, t, cam, order = [], a, "A", "ALCA"
    busy = [h["t"] for h in b.hits] + [m[0] for m in b.moves] + [m[0] + .3 for m in b.moves]
    while t < z - .01:
        held = next((h for h in holds if h[0] - .01 <= t < h[1] - .01), None)
        if held:
            out.append((t, min(held[1], z), held[2]))
            t, cam = held[1], "A"
            continue
        stop = min([h[0] for h in holds if h[0] > t] + [z])
        quiet = [(min([abs(x - c) for x in busy] or [9]), c) for c in (t + 3.6 + .1 * i for i in range(50)) if c < stop - 1.5]
        end = max(quiet)[1] if quiet and stop - t > 6.5 else stop
        out.append((t, end, cam))
        t, cam = end, {"A": "L", "L": "C", "C": "A"}[cam]
    return skip(b, out)


def skip(b, shots):
    """何も起きない長い間（record.quiet）を抜く。"""
    out = []
    for c0, c1, cam in shots:
        t = c0
        for x, y in b.quiet(c0, c1):
            out.append((t, x, cam))
            t = y
        out.append((t, c1, cam))
    return [s for s in out if s[1] - s[0] > .3]


def again(b, part, downs, window, shown, take, clip):
    """見直し: 倒れた理由になった当たり（頭なら 1 発、腹で息が尽きたなら大きい順に 3 発）と、倒れる所。無ければその間の大きい当たり 2 つ。"""
    beats = []
    for d in downs:
        shown.add(d["t"])
        c = d["cause"]
        hits = sorted(sorted(c["hits"], key=lambda h: -b.big(h))[:3], key=lambda h: h["t"]) if c["kind"] in ("breath", "blood") else [c["hit"]] if c.get("hit") else []
        beats += [("hit", h, d) for h in hits] + [("fall", None, d)]
        shown.update(h["t"] for h in hits)
    if not beats:
        beats = [("hit", h, None) for h in sorted(sorted((h for h in b.between(*window) if h["t"] not in shown and h["clean"]), key=lambda h: -b.big(h))[:2], key=lambda h: h["t"])]
        shown.update(h["t"] for _, h, _ in beats)
    for i, (kind, h, d) in enumerate(beats):
        if kind == "hit":
            alone = sum(k == "hit" for k, _, _ in beats) == 1
            before, after = (.42, .5) if alone else (.3, .22)
            name = f"{part}H{int(h['t'] * 100)}"
            take(name, h["t"] - before, h["t"] + after, on="pair", el=12, az=-24 if i % 2 else 18, zoom=.74, speed=SLOW * .8)
            clip(part, name, h["t"] - before, h["t"] + after, role="again", hit=h["t"], down=d and d["t"])
        else:
            name = f"{part}D{int(d['t'] * 100)}"
            a = max(d["cause"]["from"], d["t"] - 1.6) if d["cause"]["kind"] in ("breath", "blood") else d["t"] - .25
            take(name, a, d["t"] + .9, on=d["who"], az=62, el=16, dist=3.3, distTo=2.8, speed=FALL)
            clip(part, name, a, d["t"] + .9, role="again", down=d["t"])


def shots(card, takes):
    return {"common": {}, "fights": {"bout": {"card": "card", "seed": card["seed"], "light": card.get("light", LIGHT), "takes": takes}}}


if __name__ == "__main__":
    import sys
    from record import load
    bout, card, people = load(sys.argv[1])
    segs, takes = program(bout, tall=max(p["profile"]["heightCm"] for p in people.values()))
    for s in segs:
        print(f"{s['at']:7.2f} {s['dur']:6.2f} {s['part']:8s} {s['kind']:6s} {s.get('take', ''):16s} {s.get('a', 0):6.2f}〜{s.get('b', 0):6.2f} x{s.get('speed', 1)}")
    print("撮り", len(takes), "本・", round(sum((t["to"] - t["from"]) / t.get("speed", 1) for t in takes)), "秒ぶん、番組", round(segs[-1]["at"] + segs[-1]["dur"], 1), "秒")
