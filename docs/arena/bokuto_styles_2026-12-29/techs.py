"""orgduel の JSONL から、選手の技ごとに 始めた回数・触れた割合・一本（部位）・当たりの中央値を数える。 py -3 techs.py a.jsonl ..."""
import json, sys, collections, statistics as st
for f in sys.argv[1:]:
    R = [json.loads(l) for l in open(f, encoding='utf8')]
    for c in sorted({r['cand'] for r in R}):
        rs = [r for r in R if r['cand'] == c]; T = collections.defaultdict(list); lost = 0; n = len(rs)
        for r in rs:
            for t in r['techs']:
                if t['me']: T[t['name']].append(t)
                elif t.get('point'): lost += 1
        pts = sum(bool(t.get('point')) for x in T.values() for t in x)
        foul = sum(any(w in str(k) for w in ('OUT', 'DROP')) for r in rs for k in r['calls'])
        print(f"{f.split('/')[-1]} {c}: {n} 試合 勝 {sum(r['win']>0 for r in rs)} 負 {sum(r['win']<0 for r in rs)} KO {sum(r['ko'] for r in rs)} 取 {pts/n:.2f} 失 {lost/n:.2f} 反則 {foul/n:.2f} 秒 {st.mean(r['total'] for r in rs):.0f}")
        for name, x in sorted(T.items(), key=lambda a: -len(a[1]))[:7]:
            h = [t['hit'] for t in x if t.get('hit')]; m = lambda k: st.median(q[k] for q in h) if h else 0
            print(f"    {name:15} {len(x):3} 回 間合 {st.median(t['dist'] for t in x):.2f} 触 {len(h)/len(x):4.0%} 本 {dict(collections.Counter(t['point'] for t in x if t.get('point')))} 部位 {dict(collections.Counter(q['zone'] for q in h).most_common(4))} 速 {m('speed'):.1f} 先 {m('fromTip'):.2f} 刃 {m('edge'):.0f} 軸 {m('axis'):.0f} 時 {m('at'):.2f}")
