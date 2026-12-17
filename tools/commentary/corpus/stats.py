"""オフラインの実況の学習のデータの物差し（docs/plans/OFFLINE_COMMENTARY_PLAN.md §3.2）。

    py -3 tools/commentary/corpus/stats.py <札の out> [--md out.md]

読むもの: <out>/corpus-state.jsonl（呼び出し × 状態）・<out>/corpus-state.voiced.jsonl（声に出た台詞）・<out>/bN.events.json（番組の長さ・呼び名）。
出すもの: 試合ごとの呼び出し・台詞・字数・費用、席ごとの割合、台詞を言った時の状態の偏り（段階・出来事の種類）、繰り返し
（同じ 8 字が 2 度以上出た割合を、1 試合の中と、試合をまたいで）、呼び名を空欄にした後の重なり。
"""
import argparse
import collections
import glob
import json
import os
import statistics


def load_jsonl(path):
    with open(path, encoding="utf-8") as f:
        return [json.loads(line) for line in f if line.strip()]


def grams(text, n=8):
    t = "".join(ch for ch in text if not ch.isspace())
    return [t[i:i + n] for i in range(len(t) - n + 1)]


def repeat_rate(texts, n=8):
    """同じ n 字が 2 度以上出た割合（n 字の窓のうち、ほかの所にも出るものの割合）。LLM_CONTENT.md §2 の物差し。"""
    count = collections.Counter(g for t in texts for g in grams(t, n))
    total = sum(count.values())
    return 0.0 if total == 0 else sum(c for c in count.values() if c >= 2) / total


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("dir")
    ap.add_argument("--md")
    a = ap.parse_args()

    calls = load_jsonl(os.path.join(a.dir, "corpus-state.jsonl"))
    voiced = load_jsonl(os.path.join(a.dir, "corpus-state.voiced.jsonl"))
    names = {}
    length = {}
    for p in glob.glob(os.path.join(a.dir, "b*.events.json")):
        key = os.path.basename(p).split(".")[0]
        with open(p, encoding="utf-8") as f:
            ev = json.load(f)
        names[key] = (ev["red"], ev["blue"], ev.get("org", "wvc"))
        end = [e["t"] for e in ev["events"] if e["type"] == "end"]
        length[key] = end[0] if end else ev["events"][-1]["t"]

    bouts = sorted({c["bout"] for c in calls}, key=lambda b: int(b[1:]))
    out = []
    w = out.append
    w(f"# オフラインの実況: 学習のデータの物差し（{a.dir}）\n")

    # 試合ごと
    w("| 試合 | 団体 | 番組 [s] | 呼び出し | 台詞（声） | 字（声） | 実況 / 解説 | 費用 [$] |")
    w("|---|---|---|---|---|---|---|---|")
    per = []
    for b in bouts:
        cs = [c for c in calls if c["bout"] == b]
        vs = [v for v in voiced if v["bout"] == b and v.get("said", "").strip()]
        cost = sum(c.get("cost") or 0 for c in cs)
        chars = sum(len(v["said"]) for v in vs)
        ann = sum(1 for v in vs if v["seat"] == "announcer")
        per.append(dict(calls=len(cs), lines=len(vs), chars=chars, cost=cost, secs=length.get(b, 0)))
        red, blue, org = names.get(b, ("?", "?", "?"))
        w(f"| {b} {red} 対 {blue} | {org} | {length.get(b, 0):.0f} | {len(cs)} | {len(vs)} | {chars} | {ann} / {len(vs) - ann} | {cost:.3f} |")
    n = len(per)
    if n == 0:
        print("試合がありません")
        return
    tot = {k: sum(p[k] for p in per) for k in per[0]}
    w("")
    w(f"- 試合 {n}、番組 平均 {tot['secs'] / n:.0f} 秒")
    w(f"- 1 試合: 呼び出し {tot['calls'] / n:.0f}・声に出た台詞 {tot['lines'] / n:.0f}（中央値 {statistics.median(p['lines'] for p in per):.0f}）・字 {tot['chars'] / n:.0f}")
    w(f"- 1 分あたり 台詞 {tot['lines'] / tot['secs'] * 60:.1f}・字 {tot['chars'] / tot['secs'] * 60:.0f}")
    w(f"- 費用: 合計 ${tot['cost']:.2f}・1 試合 ${tot['cost'] / n:.3f}（2,000 試合で約 ${tot['cost'] / n * 2000:.0f}）")
    kinds = collections.Counter(c["kind"] for c in calls)
    w(f"- 呼び出しの種類: {', '.join(f'{k} {v}' for k, v in kinds.most_common())}")
    lens = [len(v["said"]) for v in voiced if v.get("said", "").strip()]
    if not lens:
        print("\n".join(out) + "\n- 声に出た台詞がありません")
        return
    w(f"- 台詞の長さ（字）: 中央値 {statistics.median(lens):.0f}・90 % 点 {sorted(lens)[int(len(lens) * 0.9)]}・最長 {max(lens)}")
    excited = sum(1 for v in voiced if v.get("excited"))
    cut = sum(1 for v in voiced if v.get("cutBy"))
    w(f"- 興奮の台詞 {excited}・途中で切れた台詞 {cut}（声に出た台詞 {len(lens)} のうち）")

    # 状態の偏り（話した呼び出しの、その時の状態）
    w("\n## 話したときの状態\n")
    spoke = [c for c in calls if isinstance(c.get("reply"), dict) and c["reply"].get("action") in ("speak", "interrupt", "reply")]
    phase = collections.Counter(c["state"]["phase"] for c in spoke)
    w(f"- 段階: {', '.join(f'{k} {v}' for k, v in phase.most_common())}")
    ev = collections.Counter(e["type"] for c in spoke for e in c["state"]["events"])
    w(f"- 直前に届いた出来事の種類（上位 15）: {', '.join(f'{k} {v}' for k, v in ev.most_common(15))}")
    none = sum(1 for c in spoke if not c["state"]["events"] and not c["state"]["hits"])
    w(f"- 新しい出来事も当たりも無い所で話した: {none} / {len(spoke)}（間を埋める台詞）")
    down = sum(1 for c in spoke if c["state"]["down"])
    w(f"- 倒れている選手がいる所で話した: {down}")

    # 繰り返し
    w("\n## 繰り返し（同じ 8 字が 2 度以上出た割合）\n")
    within = []
    for b in bouts:
        within.append(repeat_rate([v["said"] for v in voiced if v["bout"] == b]))
    w(f"- 1 試合の中: 平均 {statistics.mean(within) * 100:.1f} %（最大 {max(within) * 100:.1f} %）")

    def delex(v):
        red, blue, _ = names.get(v["bout"], ("", "", ""))
        s = v["said"]
        for name, slot in ((red, "{赤}"), (blue, "{青}")):
            if name:
                s = s.replace(name, slot)
        return s

    all_said = [delex(v) for v in voiced if v.get("said", "").strip()]
    w(f"- 試合をまたいで（呼び名を空欄にして、全 {len(all_said)} 台詞）: {repeat_rate(all_said) * 100:.1f} %")
    exact = collections.Counter(all_said)
    dup = sum(c for c in exact.values() if c >= 2)
    w(f"- まったく同じ台詞が 2 度以上: {dup} 台詞（{len([1 for c in exact.values() if c >= 2])} 種）")
    w("- よく出る台詞（呼び名を空欄にして、上位 10）:")
    for s, c in exact.most_common(10):
        if c < 2:
            break
        w(f"  - {c} 回: 「{s}」")
    ann = [delex(v) for v in voiced if v.get("said", "").strip() and v["seat"] == "announcer"]
    com = [delex(v) for v in voiced if v.get("said", "").strip() and v["seat"] == "commentator"]
    w(f"- 席ごと（試合をまたいで）: 実況 {repeat_rate(ann) * 100:.1f} %・解説 {repeat_rate(com) * 100:.1f} %")

    text = "\n".join(out) + "\n"
    print(text)
    if a.md:
        with open(a.md, "w", encoding="utf-8") as f:
            f.write(text)


if __name__ == "__main__":
    main()
