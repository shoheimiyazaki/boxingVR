"""技を始めた時に相手がどの段にいたか（構え・振りかぶり・振っている・振り終わり）と、その後どちらの打ちが先に入ったかを数える。
相手の振りに合わせて始めた技がカウンターになっているかを見る。py -3 counter.py <場所> [選手]"""
import collections, glob, json, os, sys
from concurrent.futures import ProcessPoolExecutor
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom')); import swinggeom
sys.stdout.reconfigure(encoding='utf-8')
PHASES = ('構え', '振りかぶり', '振っている', '振り終わり')
AFTER = 0.25  # 技が終わった後も、出した打ちどうしの決着として数える時間 [s]


def one(a):
    p, who = a; L = swinggeom.lines(p); m = json.loads(next(L)); i = [m['red'], m['blue']].index(who); S = []
    for l in L:
        d = json.loads(l)
        if d.get('kind') == 'step':
            c = [np.array(next(q['c'] for q in f['parts'] if q['k'] == 'Chest')) for f in d['f']]
            S.append((d['t'], d['f'][i]['tech'], d['f'][1 - i]['tech'], float(np.hypot(*(c[0] - c[1])[[0, 2]]))))
    blows = [s for s in map(json.loads, open(p.replace('.geom.', '.survey.').replace('.gz', ''), encoding='utf-8')) if s.get('kind') != 'bout']
    mine = [s for s in blows if s['side'] == i]; foes = [s for s in blows if s['side'] != i and s['tech'] != '-']
    out = []
    for j in range(1, len(S)):
        if not S[j][1] or S[j][1] == S[j - 1][1]: continue
        k = j
        while k + 1 < len(S) and S[k + 1][1] == S[j][1]: k += 1
        t, end = S[j][0], S[k][0] + AFTER
        ahead = None; phase = '構え'
        if S[j][2]:
            q = j
            while q + 1 < len(S) and S[q + 1][2] == S[j][2]: q += 1
            ahead = next((s for s in foes if t < s['t'] <= S[q][0] + 0.1), None)
            phase = '振り終わり' if ahead is None else '振っている' if ahead['t'] - (ahead['swing_s'] or 0) <= t else '振りかぶり'
        a = next((s for s in mine if t < s['t'] <= end and s['part'] and s['tech'] == S[j][1] and s['victim_ok']), None)
        b = next((s for s in blows if s['side'] != i and t < s['t'] <= end and s['part'] and s['victim_ok']), None)
        r = 'どちらも無し' if not a and not b else '自分だけ' if not b else '相手だけ' if not a else '相打ち・自分が先' if a['t'] <= b['t'] else '相打ち・相手が先'
        out.append(dict(phase=phase, result=r, left=ahead and ahead['t'] - t, dist=S[j][3], tech=S[j][1], own=a and a['t'] - t,
                        aheadhit=bool(ahead and ahead['part']), myhead=bool(a and a['part'] in ('Head', 'Neck')), foehead=bool(b and b['part'] in ('Head', 'Neck')), bout=os.path.basename(p)))
    return out


def rate(rows, f): return sum(map(f, rows)) / max(1, len(rows))


def table(title, groups):
    print(f'\n{title}\n\n| | 技 | 自分だけ | 相打ち・自分が先 | 相打ち・相手が先 | 相手だけ | どちらも無し | 自分の当たり − 被弾（95%） | 頭: 与 / 被 |\n|---|---:|---:|---:|---:|---:|---:|---:|---:|')
    rng = np.random.default_rng(0)
    net = lambda x: (x['result'][:2] in ('自分', '相打')) - (x['result'][:2] in ('相手', '相打'))
    for g, rows in groups:
        if not rows: continue
        by = collections.defaultdict(list)
        for x in rows: by[x['bout']].append(net(x))
        S = np.array([(sum(v), len(v)) for v in by.values()]); w = S[rng.integers(0, len(S), (2000, len(S)))].sum(1); lo, hi = np.percentile(w[:, 0] / w[:, 1], [2.5, 97.5])
        c = [rate(rows, lambda x, r=r: x['result'] == r) for r in ('自分だけ', '相打ち・自分が先', '相打ち・相手が先', '相手だけ', 'どちらも無し')]
        print(f'| {g} | {len(rows)} | ' + ' | '.join(f'{v:.0%}' for v in c) + f' | {S[:, 0].sum() / S[:, 1].sum():+.2f}（{lo:+.2f}〜{hi:+.2f}） | {rate(rows, lambda x: x["myhead"]):.0%} / {rate(rows, lambda x: x["foehead"]):.0%} |')


if __name__ == '__main__':
    who = sys.argv[2] if len(sys.argv) > 2 else 'jin'
    P = [g.replace('.survey.', '.geom.') for g in glob.glob(sys.argv[1] + '/*.survey.jsonl')]
    with ProcessPoolExecutor(6) as e: R = [x for r in e.map(one, [(p, who) for p in P]) for x in r]
    print(f'{who}: {len(P)} 試合、技 {len(R)}')
    table('始めた時の相手の段', [(g, [x for x in R if x['phase'] == g]) for g in PHASES] + [('全部', R)])
    A = [x for x in R if x['left'] is not None]
    table('相手の刃が着くまでの残り（振りかぶり・振っている）', [(f'{lo}〜{hi} s', [x for x in A if lo <= x['left'] < hi]) for lo, hi in ((0, .15), (.15, .3), (.3, .45), (.45, .6), (.6, .9), (.9, 9))])
    table('その時の間合い（振りかぶり・振っている）', [(f'{lo}〜{hi} m', [x for x in A if lo <= x['dist'] < hi]) for lo, hi in ((0, 1.2), (1.2, 1.6), (1.6, 2), (2, 2.5), (2.5, 9))])
    table('技（振りかぶり・振っている、多い順）', [(t, [x for x in A if x['tech'] == t]) for t, _ in collections.Counter(x['tech'] for x in A).most_common(8)])
    own = [x['own'] for x in R if x['own']]; print('\n始めてから自分の打ちが入るまで s（四分位）', np.percentile(own, [25, 50, 75]).round(2))
    print('相手の段ごとの、その打ちが入った割合', {g: f"{rate([x for x in A if x['phase'] == g], lambda x: x['aheadhit']):.0%}" for g in PHASES[1:3]})
