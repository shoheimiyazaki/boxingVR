"""Paired comparison of two versions of a style that played in the same league(s).

    py -3 tools/league_pair.py <league.md>... --pair new:old [--pair new2:old2 ...] [--exclude a,b] [--confirm <question>]

Each league markdown is the output of `league` (the 行 vs 列 matrix). For every pair new:old, the common field is
every bot in the league except new, old and --exclude (the other styles, old and new, are opponents of both). For each
(league, opponent) the score is (wins + draws / 2) / bouts; the difference new - old is averaged over those cells,
with a t interval (95 %) and a sign count. The direct record new vs old is summed too.
Cells of one league share the same two bots, so they are not fully independent (the interval is a guide).
--confirm appends one line per pair to docs/arena/confirm.jsonl (tool "league", the question with {style}).
"""
import argparse, json, math, re, sys, datetime, pathlib

T95 = {1: 12.71, 2: 4.30, 3: 3.18, 4: 2.78, 5: 2.57, 6: 2.45, 7: 2.36, 8: 2.31, 9: 2.26, 10: 2.23, 12: 2.18, 15: 2.13,
       20: 2.09, 25: 2.06, 30: 2.04, 40: 2.02, 60: 2.00, 120: 1.98}


def t95(df):
    # the largest tabled df not above df (a slightly wider interval, never narrower)
    below = [k for k in T95 if k <= df]
    return T95[max(below)] if below else T95[1]


def matrix(path):
    text = pathlib.Path(path).read_text(encoding='utf-8')
    seed = re.search(r'種 (\d+)', text)
    lines = [l for l in text.splitlines() if l.startswith('| 行 vs 列')]
    if not lines:
        raise SystemExit(f'{path}: no matrix')
    start = text.splitlines().index(lines[0])
    rows = text.splitlines()[start:]
    cols = [c.strip() for c in rows[0].strip('|').split('|')][1:]
    m = {}
    for row in rows[2:]:
        if not row.startswith('|'):
            break
        cells = [c.strip() for c in row.strip('|').split('|')]
        name = cells[0]
        for col, cell in zip(cols, cells[1:]):
            if cell == '—':
                continue
            w, d, l = (int(x) for x in cell.split('-'))
            m[(name, col)] = (w, d, l)
    return (seed.group(1) if seed else path), m


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('leagues', nargs='+')
    ap.add_argument('--pair', action='append', required=True)
    ap.add_argument('--exclude', default='')
    ap.add_argument('--confirm')
    ap.add_argument('--label', default='')
    a = ap.parse_args()
    pairs = [p.split(':') for p in a.pair]
    excluded = {x for x in a.exclude.split(",") if x}
    data = [matrix(p) for p in a.leagues]
    out = []
    print('| style | new vs field | old vs field | diff [pp] | 95 % CI [pp] | cells + / − / = | new vs old (W-D-L) | verdict |')
    print("|---|---|---|---|---|---|---|---|")
    for new, old in pairs:
        diffs, sn, so = [], [], []
        h2h = [0, 0, 0]
        for _, m in data:
            names = {r for r, _ in m}
            for opp in sorted(names - excluded - {new, old}):
                if (new, opp) not in m or (old, opp) not in m:
                    continue
                w, d, l = m[(new, opp)]
                n1 = (w + d / 2) / (w + d + l)
                w, d, l = m[(old, opp)]
                n0 = (w + d / 2) / (w + d + l)
                diffs.append(n1 - n0)
                sn.append(n1)
                so.append(n0)
            if (new, old) in m:
                h2h = [x + y for x, y in zip(h2h, m[(new, old)])]
        n = len(diffs)
        if n < 2:
            raise SystemExit(f'{new}:{old}: fewer than 2 common opponents (names spelled as in the league?)')
        mean = sum(diffs) / n
        sd = math.sqrt(sum((x - mean) ** 2 for x in diffs) / (n - 1)) if n > 1 else 0
        se = sd / math.sqrt(n) if n else 0
        lo, hi = mean - t95(n - 1) * se, mean + t95(n - 1) * se
        plus, minus = sum(x > 0 for x in diffs), sum(x < 0 for x in diffs)
        verdict = 'new is better' if lo > 0 else ('new is worse' if hi < 0 else 'no difference')
        print(f'| {new} | {100 * sum(sn) / n:.0f} % | {100 * sum(so) / n:.0f} % | {100 * mean:+.1f} | {100 * lo:+.1f} .. {100 * hi:+.1f} | '
              f'{plus} / {minus} / {n - plus - minus} | {h2h[0]}-{h2h[1]}-{h2h[2]} | {verdict}')
        out.append(dict(new=new, old=old, N=n, MeanA=sum(sn) / n, MeanB=sum(so) / n, MeanDiff=mean, SdDiff=sd, StdErr=se,
                        CiLow=lo, CiHigh=hi, Plus=plus, Minus=minus, Ties=n - plus - minus, HeadToHead='-'.join(map(str, h2h)),
                        Verdict=verdict))
    if a.confirm:
        log = pathlib.Path(__file__).resolve().parent.parent / 'docs' / 'arena' / 'confirm.jsonl'
        seeds = ','.join(s for s, _ in data)
        with log.open('a', encoding='utf-8', newline='\n') as f:
            for r in out:
                line = {'date': datetime.datetime.now().strftime('%Y-%m-%d %H:%M'), 'tool': 'league',
                        'question': a.confirm.replace('{style}', r['new']), 'a': r['new'], 'b': r['old'],
                        'versions': a.label, 'seeds': seeds,
                        'result': {k: r[k] for k in ('N', 'MeanA', 'MeanB', 'MeanDiff', 'SdDiff', 'StdErr', 'CiLow', 'CiHigh', 'Plus', 'Minus', 'Ties', 'Verdict')},
                        'detail': {'unit': 'score per (league, opponent) cell', 'headToHead': r['HeadToHead']}}
                f.write(json.dumps(line, ensure_ascii=False) + '\n')


if __name__ == '__main__':
    main()
