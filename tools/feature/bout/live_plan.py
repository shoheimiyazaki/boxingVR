"""ライブの版の計画: 試合を頭から流し、どこで時計を止めるか・止めた間に何を見せるかを決める（決まりだけで決め、LLM は使わない）。

今の版（plan.py）は、先に結末を知った演出が問いを置く。こちらは映像も言葉も、試合の順のまま進む。時計を止めるのは次の所:
  opening  最初の大きな出来事の直前。題名・2 人の紹介・最初の読み
  before   大きな当たりの、打ち始めの直前。次に何が起きるかを読み合う
  hit      大きな当たりの直後。巻き戻してスローで見る
  down     倒れて 2 つ数えた所。巻き戻して、立てるかを読む
  rest     ラウンドの終わり。ここまでに当てた場所の図
  end      決着の後。決め手をもう一度見て、読みの答え合わせ
どこで止めるかには先の事が入っているが、話し手（live_talk.py）に渡すのは、止めた瞬間までの記録だけ。

blocks: [{"kind": "play", "clips": [(撮り, 始まり, 終わり, ラウンド)]} か {"kind": "stop", "why", "t", "scenes": [...]}]
scenes: {"kind": title|tape|still|slow|map|verdict|board, "least": 最短の秒, "what": 話し手に渡す説明, ...}。長さは、話した言葉に合わせて伸びる。
"""
import plan
from record import COUNT, STRONG

GAP = 5.0  # 時計を止める所どうしの間 [s]。これより詰まると、試合が流れない
MOST, HITS = 9, 3  # 止める回数の上限と、そのうち「当たりの直後」の上限（同じ形が続くと単調になる）
LEAD = .12  # 打ち始めのどれだけ前で止めるか


def attack(b, h):
    """当たり h の打ち始め。"""
    return max((m[0] for m in b.moves if m[1] == h["by"] and 0 < h["t"] - m[0] < .9), default=h["t"] - .5)


def pauses(b):
    """時計を止める所 [{"t", "why", "hit", "down", "round"}]（時刻の順）。"""
    out = []

    def add(t, why, gap=GAP, **k):
        if len(out) < MOST and .5 < t < b.end - .8 and all(abs(t - x["t"]) >= gap for x in out):
            out.append({"t": t, "why": why} | k)

    first = next((h for h in b.hits if h["clean"] and h["t"] > 3), None)
    add(min(12.0, attack(b, first) - LEAD) if first else 6.0, "opening")
    begin = out[0]["t"]
    for d in b.downs:
        add(min(d["t"] + (2.4 * COUNT if b.counted else 1.5), (d["up"] or b.end) - .9), "down", 2.5, down=d)
    for n, (_, stop) in enumerate(b.rounds[:-1]):
        add(stop + .7, "rest", 3.0, round=n + 1)
    big = sorted((h for h in b.hits if h["clean"] and h["t"] > begin + GAP), key=lambda h: -b.big(h))
    deciding = [d["cause"]["hit"] for d in b.downs[-1:] if d["cause"].get("hit")]
    for h in (deciding + [h for h in big if b.big(h) >= STRONG])[:2]:
        add(attack(b, h) - LEAD, "before", 3.0, hit=h)
    for h in big:
        if b.big(h) >= STRONG and sum(x["why"] == "hit" for x in out) < HITS:
            add(h["t"] + .6, "hit", 6.0, hit=h)
    return sorted((x for x in out if x["t"] >= begin), key=lambda x: x["t"])


def program(b, tall):
    """(blocks, takes)。"""
    takes = {}

    def plain(name, a, z, **k):
        return takes.setdefault(name, {"name": name, "from": round(max(0, a), 3), "to": round(z, 3)} | k)
    take = plan.framed(plain, tall)
    shots = [(name, c0, c1, n + 1) for n in range(len(b.rounds)) for name, c0, c1 in plan.round_shots(b, n, take)]
    seen, blocks = set(), []
    for x in pauses(b) + [{"t": 1e9, "why": "end"}]:
        clips = []
        while shots and shots[0][1] < x["t"] - .02:
            name, c0, c1, n = shots.pop(0)
            if c1 > x["t"] + .02:
                shots.insert(0, (name, x["t"], c1, n))
                c1 = x["t"]
            clips.append((name, c0, c1, n))
        if clips:
            blocks.append({"kind": "play", "clips": clips})
        last = next(k["clips"][-1] for k in reversed(blocks) if k["kind"] == "play")
        t = min(x["t"], last[2])
        blocks.append({"kind": "stop", "why": x["why"], "t": t, "take": last[0], "round": last[3], "scenes": scenes(b, x | {"t": t}, seen, take)})
    return blocks, list(takes.values())


def scenes(b, x, seen, take):
    why, t = x["why"], x["t"]
    still = lambda what, least=2.0: {"kind": "still", "least": least, "what": what}
    if why == "opening":
        for who in ("red", "blue"):
            take(f"tape{who}", 0, 1.95, on=who, az=20 if who == "red" else -20, el=5, dist=2.3, distTo=2.0, fov=38, speed=.3)
        return [{"kind": "title", "least": 3.0, "what": "題名の画面: 2 人の名前だけが大きく出る"}] + \
            [{"kind": "tape", "who": who, "least": 5.0, "what": f"{b.names[who]}の姿と、体と戦績の表"} for who in ("red", "blue")] + [still("止めた瞬間の絵に戻る", 3.0)]
    if why == "before":
        return [still("止めた瞬間の絵", 4.0)]
    if why == "hit":
        return [still("止めた瞬間の絵", 1.2), slow(b, [x["hit"]], None, seen, take), still("止めた瞬間の絵に戻る", 1.5)]
    if why == "down":
        c = x["down"]["cause"]
        hits = sorted(sorted(c["hits"], key=lambda h: -b.big(h))[:2], key=lambda h: h["t"]) if c["kind"] in ("breath", "blood") else [c["hit"]] if c.get("hit") else []
        return [still("止めた瞬間の絵", 1.2), slow(b, hits, x["down"], seen, take), still("止めた瞬間の絵に戻る。数えはまだ途中" if b.counted else "止めた瞬間の絵に戻る", 1.5)]
    if why == "rest":
        a, z = b.rounds[x["round"] - 1]
        rows = sorted((h for h in b.between(a, z) if h["clean"] and h["t"] not in seen), key=lambda h: -b.big(h))[:1]
        return ([slow(b, rows, None, seen, take)] if rows else []) + [{"kind": "map", "until": t, "least": 6.0, "what": "体の図: ここまでに 2 人が当てた所が点で出る"}]
    rows = [h for d in b.downs[-1:] for h in ([d["cause"]["hit"]] if d["cause"].get("hit") else sorted(d["cause"].get("hits", []), key=lambda h: -b.big(h))[:2])]
    return [{"kind": "verdict", "least": 3.4, "what": "決着の画面: 止めた映像に、勝った側の名前が出る"}, slow(b, sorted(rows, key=lambda h: h["t"]), None, set(), take, az=-46),
            {"kind": "board", "least": 6.0, "what": "2 人の読みと、当たり外れの一覧"}]


def slow(b, hits, down, seen, take, az=18):
    """巻き戻して見るスロー: 当たり（あれば）と、倒れる所。"""
    clips = []
    for i, h in enumerate(hits):
        seen.add(h["t"])
        before, after = (.42, .5) if len(hits) == 1 else (.3, .3)
        name = f"slow{'E' if az < 0 else ''}{int(h['t'] * 100)}"
        take(name, h["t"] - before, h["t"] + after, on="pair", el=12, az=-az if i % 2 else az, zoom=.74, speed=plan.SLOW * .8)
        clips.append({"take": name, "a": max(0, h["t"] - before), "b": h["t"] + after, "speed": plan.SLOW * .8, "hit": h["t"]})
    if down:
        name, a = f"fall{int(down['t'] * 100)}", down["t"] - (.25 if hits and down["t"] - hits[-1]["t"] < 1 else 1.2)
        take(name, a, down["t"] + .9, on=down["who"], az=62, el=16, dist=3.3, distTo=2.8, speed=plan.FALL)
        clips.append({"take": name, "a": max(0, a), "b": down["t"] + .9, "speed": plan.FALL, "hit": None})
    what = "巻き戻して、スローで見る: " + "、続けて".join(f"{(c['b'] - c['a']) / c['speed']:.0f} 秒で" + (b.say_hit(next(h for h in hits if h["t"] == c["hit"])) + "入る所" if c["hit"] else f"{b.names[down['who']]}が倒れる所") for c in clips)
    return {"kind": "slow", "clips": clips, "least": sum((c["b"] - c["a"]) / c["speed"] for c in clips), "what": what}


if __name__ == "__main__":
    import sys

    from record import load
    bout, _, people = load(sys.argv[1])
    for k in program(bout, max(p["profile"]["heightCm"] for p in people.values()))[0]:
        print(f"流す {k['clips'][0][1]:6.2f}〜{k['clips'][-1][2]:6.2f}  {len(k['clips'])} カット" if k["kind"] == "play" else f"  止める {k['t']:6.2f} {k['why']:8s} " + " / ".join(s["what"] for s in k["scenes"]))
