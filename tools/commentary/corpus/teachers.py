"""先生ごとの台詞の繰り返しと種類（同じ試合で比べる）。

    py -3 tools/commentary/corpus/teachers.py media_tmp/commentary-corpus/corpus-200 prospective-state prospective-state-gpt-6-luna

両方の先生が lines.json を書いた試合だけを使い、名前を {赤}/{青} にして、
- 試合の中の繰り返し（同じ 8 字が 2 度以上）
- 試合をまたいだ繰り返し（その先生の全台詞のうち、同じ 8 字が前に出ていた割合）
- 8 字の組の種類の数（先生を増やして言い回しが増えたか）
を、先生ごとと両方を合わせた物で出す。stats.py と同じ 8 字。
"""
import json
import sys
from pathlib import Path

NGRAM = 8


def delex(text, red, blue):
    return text.replace(red, "{赤}").replace(blue, "{青}")


def grams(t):
    return {t[i:i + NGRAM] for i in range(len(t) - NGRAM + 1)}


def measure(bouts):
    within = []
    seen, rep, tot, kinds = set(), 0, 0, set()
    n = 0
    for lines in bouts:
        s, r, t = set(), 0, 0
        for x in lines:
            g = grams(x)
            r += len(g & s); t += len(g); s |= g
            rep += len(g & seen); tot += len(g); seen |= g
            n += 1
        within.append(r / t if t else 0)
        kinds |= s
    return {"lines": n, "within": sum(within) / len(within), "across": rep / tot if tot else 0, "kinds": len(kinds)}


def main():
    root = Path(sys.argv[1])
    teachers = sys.argv[2:]
    common = sorted(set.intersection(*[{p.parent.name for p in (root / t).glob("*/lines.json")} for t in teachers]), key=lambda b: int(b[1:]))
    data = {t: [] for t in teachers}
    for b in common:
        ev = json.loads((root / f"{b}.events.json").read_text(encoding="utf-8"))
        for t in teachers:
            ls = json.loads((root / t / b / "lines.json").read_text(encoding="utf-8"))
            data[t].append([delex(x["text"], ev["red"], ev["blue"]) for x in ls])
    print(f"同じ {len(common)} 試合（{', '.join(common)}）")
    print("| 先生 | 台詞 | 試合の中の繰り返し | 試合をまたいだ繰り返し | 8 字の組の種類 |")
    print("|---|---|---|---|---|")
    rows = {t: measure(data[t]) for t in teachers}
    # 両方: 試合ごとに 2 人の台詞を並べる（試合をまたいだ繰り返しと種類を、先生を増やした物として見る）
    rows["両方"] = measure([sum((data[t][i] for t in teachers), []) for i in range(len(common))])
    for k, m in rows.items():
        print(f'| {k} | {m["lines"]} | {100 * m["within"]:.1f} % | {100 * m["across"]:.1f} % | {m["kinds"]:,} |')


if __name__ == "__main__":
    main()
