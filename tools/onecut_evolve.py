"""onecut の条件を世代ごとに良くする（首をはねる・腕をはねる・致命傷）。1 条件を全部の相手で振り、平均の点で選ぶ。

  py -3 tools/onecut_evolve.py --goal head --forms flow-kubi-giri,flow-kesa --aims -,Head --victims standard,konrad,dmitri --gens 8 --pop 72 --rng 1 --out <dir> [--gap 2.4] [--seed-from x.csv]

点（1 振り）: 目的が起きたら 1。起きなくても、刃が首へ近づいた分だけ小さい点（近さ × 速さ × 刃筋 × 切っ先すぎない所、最大 0.5）と首の脊髄が削れた分を足すので、
0 と 1 の間に坂ができる。振りの外で起きた事（倒れてから刺さる等）と、自分を斬った振りは引く。試合は変えない（計測だけ）。
"""
import argparse, collections, csv, math, os, random, re, subprocess, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.stdout.reconfigure(encoding='utf-8')
RANGE = {'tempo': (0.7, 2.0), 'twist': (0.4, 2.4), 'lift': (-0.4, 0.4), 'lean': (-0.25, 0.25), 'reach': (-0.4, 0.4), 'follow': (0.0, 1.0),
         'pitch': (-0.4, 0.9), 'gain': (0.4, 1.4), 'inset': (0.0, 1.0), 'extend': (0.0, 0.6)}
MISS = re.compile(r'd([\d.]+) u\S+ r\S+ f\S+ v([\d.]+) e(\d+) x([\d.]+) @([\d.]+)')
ONE_CUT = 1.6   # 振りの始まりからこの秒までに起きた物だけを「一太刀」と数える


def near(x):
    m = MISS.match(x['neckMiss'])
    if not m: return 0.0
    d, v, e, along, _ = map(float, m.groups())
    return math.exp(-(d / 0.10) ** 2 / 2 if d < 0.1 else -0.5 - (d - 0.1) / 0.2) * min(1, v / 14) * math.exp(-(e / 25) ** 2) * (1 if 0.5 <= along <= 0.97 else 0.6)


def when(x, k):
    try: return float(x[k])
    except ValueError: return 1e9


def happened(x, goal):
    if goal == 'head': return x['headOff'] == '1' and when(x, 'headAt') <= ONE_CUT
    if goal == 'arm': return x['armOff'] == '1' and when(x, 'armAt') <= ONE_CUT
    return x['dead'] == '1' and when(x, 'deathAt') <= 10


def score(x, goal):
    s = 1.0 if happened(x, goal) else 0.0
    if goal == 'head' and not s: s = 0.5 * near(x) + 0.4 * (1 - float(x['neckLeft']))
    if goal == 'fatal' and not s: s = 0.3 * near(x) + 0.3 * (1 - float(x['neckLeft'])) + 0.2 * (1 - float(x['conEnd'])) + 0.2 * min(1, int(x['cells']) / 1500)
    if goal == 'arm' and not s: s = 0.3 * min(1, sum(int(c) for c in re.findall(r'(?:Upper|Fore)arm\w*@\S+ \S+ \S+ \S+ c(\d+)', x['touches'], re.I)) / 60)
    return s - min(0.3, int(x['self']) / 200) - 0.2 * int(x['selfDown'])


def text(v): return ','.join(f'{k}={x:.3g}' for k, x in v.items())


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--goal', default='head'); p.add_argument('--forms', required=True); p.add_argument('--aims', default='-')
    p.add_argument('--victims', default='standard,konrad,dmitri'); p.add_argument('--gens', type=int, default=8); p.add_argument('--pop', type=int, default=72)
    p.add_argument('--elite', type=int, default=10); p.add_argument('--rng', type=int, default=1); p.add_argument('--gap', type=float, default=2.4); p.add_argument('--out', required=True)
    a = p.parse_args()
    r = random.Random(a.rng); os.makedirs(a.out, exist_ok=True)
    forms, aims, victims = a.forms.split(','), a.aims.split(','), a.victims.split(',')
    seen = {}   # 名前 → (点, 起きた数, form, aim, 値)
    for g in range(a.gens):
        pop = []
        best = sorted(seen.values(), key=lambda v: -v[0])[:a.elite]
        for i in range(a.pop):
            if g == 0 or r.random() < 0.12:
                pop.append((forms[i % len(forms)], aims[(i // len(forms)) % len(aims)], {k: r.uniform(*x) for k, x in RANGE.items()}))
                continue
            _, _, form, aim, v = r.choice(best)
            mates = [b[4] for b in best if b[2] == form]
            mate = r.choice(mates)
            wide = 0.12 * (0.8 ** (g - 1)) + 0.02
            pop.append((form, aim, {k: min(hi, max(lo, (mate[k] if r.random() < 0.25 else v[k]) + r.gauss(0, wide) * (hi - lo))) for k, (lo, hi) in RANGE.items()}))
        jobs, out = os.path.join(a.out, f'g{g}.txt'), os.path.join(a.out, f'g{g}.csv')
        with open(jobs, 'w', encoding='utf-8', newline='\n') as f:
            for i, (form, aim, v) in enumerate(pop):
                for w in victims: f.write(f'{a.rng}.{g}-{i:03}|{form}|{text(v)}|{aim}|{w}|1\n')
        subprocess.run(['bash', 'tools/onecut_remote.sh', jobs, out, '--gap', str(a.gap)], check=True, stdout=subprocess.DEVNULL)
        rows = collections.defaultdict(list)
        for x in csv.DictReader(l for l in open(out, encoding='utf-8') if not l.startswith('#')): rows[x['label']].append(x)
        for i, (form, aim, v) in enumerate(pop):
            xs = rows[f'{a.rng}.{g}-{i:03}']
            seen[xs[0]['label']] = (sum(score(x, a.goal) for x in xs) / len(xs), sum(happened(x, a.goal) for x in xs), form, aim, v)
        top = sorted(seen.items(), key=lambda kv: -kv[1][0])[:3]
        print(f'g{g}: ' + ' / '.join(f'{k} {s[0]:.2f} 起{s[1]} {s[2][5:]} {s[3]}' for k, s in top), f'| この世代で起きた振り {sum(happened(x, a.goal) for xs in rows.values() for x in xs)}/{sum(len(v) for v in rows.values())}', flush=True)
    with open(os.path.join(a.out, 'best.txt'), 'w', encoding='utf-8', newline='\n') as f:
        for k, s in sorted(seen.items(), key=lambda kv: -kv[1][0])[:20]:
            f.write(f'{k}|{s[2]}|{text(s[4])}|{s[3]}|{s[0]:.3f}|{s[1]}\n'); print(k, f'{s[0]:.2f} 起{s[1]}', s[2], s[3], text(s[4]))


main()
