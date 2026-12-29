"""払えているかを数える: clash.py <orgduel の jsonl> <技の名前…>。打ち（面）が当たる前に相手の刀に触れた割合・0.1 秒で相手の刀の向きが変わった角の中央値・触れた技と触れない技の一本の割合。"""
import collections, json, statistics as st, sys
T = collections.defaultdict(list)
for l in open(sys.argv[1], encoding='utf8'):
    for t in json.loads(l)['techs']:
        if t['me'] and t['name'] in sys.argv[2:]: T[t['name']].append(t)
for n, v in T.items():
    hit = lambda t: t['hit']['at'] if t.get('hit') else 9
    a = [t for t in v if t.get('clash') is not None and t['clash'] < hit(t)]; b = [t for t in v if t not in a]; u = [t['turned'] for t in a if t.get('turned') is not None]; p = lambda x: f"{100 * sum(bool(t.get('point')) for t in x) / max(1, len(x)):.1f} % ({len(x)})"
    print(n, f'技 {len(v)}・先に刀に触れた {100 * len(a) / len(v):.0f} %・相手の刀の向き 中央 {st.median(u):.0f}°（30° 以上 {100 * sum(x >= 30 for x in u) / len(u):.0f} %）・一本: 触れた {p(a)} / 触れない {p(b)}')
