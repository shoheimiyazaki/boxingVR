"""onecut の条件の列を作る（種つきの乱数の探索・決まった格子）。

  py -3 tools/onecut_jobs.py random --n 300 --rng 1 --forms flow-kesa,flow-men --aims Head --victims standard,konrad --out jobs.txt
  py -3 tools/onecut_jobs.py near <結果.csv> --top 8 --n 200 --rng 2 --goal headOff --victims … --out jobs.txt   # 良かった条件のまわり

1 条件（名前が同じ行）を全部の相手で振る。名前は条件の番号なので、結果は tools/onecut_show.py --sum で条件ごとに読める。
"""
import argparse, collections, csv, random

RANGE = {'tempo': (0.8, 1.9), 'twist': (0.6, 2.2), 'lift': (-0.3, 0.3), 'lean': (-0.2, 0.2), 'reach': (-0.4, 0.4),
         'follow': (0.0, 1.0), 'pitch': (-0.4, 0.9), 'gain': (0.5, 1.3), 'inset': (0.0, 1.0), 'extend': (0.0, 0.5)}


def text(v):
    return ','.join(f'{k}={x:.3g}' for k, x in v.items())


def main():
    p = argparse.ArgumentParser()
    p.add_argument('mode', choices=['random', 'near'])
    p.add_argument('source', nargs='?')
    p.add_argument('--n', type=int, default=200)
    p.add_argument('--rng', type=int, default=1)
    p.add_argument('--forms', default='flow-kesa')
    p.add_argument('--aims', default='Head')
    p.add_argument('--victims', default='standard,konrad,dmitri')
    p.add_argument('--goal', default='headOff')
    p.add_argument('--top', type=int, default=8)
    p.add_argument('--spread', type=float, default=0.15, help='near の揺らし幅（範囲に対する割合）')
    p.add_argument('--out', required=True)
    a = p.parse_args()
    r = random.Random(a.rng)
    found = []
    if a.mode == 'random':
        forms, aims = a.forms.split(','), a.aims.split(',')
        for i in range(a.n):
            found.append((forms[i % len(forms)], aims[(i // len(forms)) % len(aims)], {k: r.uniform(*x) for k, x in RANGE.items()}))
    else:
        rows = collections.defaultdict(list)
        for x in csv.DictReader(l for l in open(a.source, encoding='utf-8') if not l.startswith('#')):
            rows[x['label']].append(x)
        best = sorted(rows.values(), key=lambda v: -sum(int(x[a.goal]) - 0.3 * (int(x['self']) > 20) for x in v))[:a.top]
        for i in range(a.n):
            x = best[i % len(best)][0]
            v = {k: float(x[k] or 0) for k in RANGE}
            if i >= len(best):
                v = {k: min(RANGE[k][1], max(RANGE[k][0], v[k] + r.gauss(0, a.spread) * (RANGE[k][1] - RANGE[k][0]))) for k in v}
            found.append((x['form'], x['aim'], v))
    with open(a.out, 'w', encoding='utf-8', newline='\n') as f:
        for i, (form, aim, v) in enumerate(found):
            for victim in a.victims.split(','):
                f.write(f'{a.rng}-{i:03}|{form}|{text(v)}|{aim}|{victim}|1\n')


main()
