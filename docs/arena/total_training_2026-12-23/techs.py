"""剣士の技 1 回ごとの収支（rosterleague --techs）を撮って、選手ごとに「得な技・損な技」「得な始めどき」を出し、技の重みの案を作る。

py -3 techs.py run  [--seed 15001] [--n 32] [--chars jin,konrad,edgar,sean,daichi,hikaru]   tower32 で総当たり → vgv-media/total-training/techs/<seed>.tsv
py -3 techs.py read <tsv> [--who jin] [--weights cand/tw]                                    表。--weights で重みの案 cand/tw-<選手>.json を書く

重みの案（結果を見る前に決めた式）: 技の収支の平均を、選手の全体の平均へ縮める（縮める強さ = 技の間の本当の散らばり / 測りの誤差）。重み = 今の重み × exp(縮めた差 / 全体の技 1 回の収支の標準偏差 × 4)、0.1〜4 で止める。
良し悪しはこの記録では決めない。使っていない種の試合（duel.py）で、教科書の重みと比べて決める。
"""
import collections, csv, json, math, os, random, statistics as st, subprocess, sys
import duel
OUT = 'E:/repos/ClaudeProjects/vgv-media/total-training/techs'; NUM = ('t', 'dist', 'range', 'lunge', 'lead', 'dealt', 'taken', 'head', 'down', 'downed', 'secs')


def read(path):
    R = list(csv.DictReader(open(path, encoding='utf-8'), delimiter='\t'))
    for r in R:
        for k in NUM: r[k] = float(r[k])
        r['net'] = r['dealt'] - r['taken']; r['bout'] = (r['seed'], *sorted((r['me'], r['opp'])), r['side'] if r['me'] < r['opp'] else {'red': 'blue', 'blue': 'red'}[r['side']])
    return R


def mean_se(rows, key='net'):
    """平均と、試合を単位にした標準誤差（同じ試合の技は独立でない）。"""
    m = st.mean(r[key] for r in rows); g = collections.defaultdict(float)
    for r in rows: g[r['bout']] += r[key] - m
    k = len(g); return m, (math.sqrt(sum(v * v for v in g.values()) * k / max(1, k - 1)) / len(rows) if k > 1 else float('inf'))


def table(rows, by, title, least=12):
    g = collections.defaultdict(list)
    for r in rows: g[by(r)].append(r)
    print(f'\n| {title} | 回 | 収支 | ± | 与えた | 受けた | 頭へ | 倒した | 倒された |\n|---|' + '---:|' * 8)
    for k, q in sorted(g.items(), key=lambda x: -st.mean(r['net'] for r in x[1])):
        if len(q) < least: continue
        m, e = mean_se(q); print(f"| {k} | {len(q)} | {m:+.1f} | {1.96 * e:.1f} | " + ' | '.join(f"{st.mean(r[c] for r in q):.1f}" for c in ('dealt', 'taken', 'head')) + ' | ' + ' | '.join(f"{st.mean(r[c] for r in q):.0%}" for c in ('down', 'downed')) + ' |')


def weights(rows, who):
    f = duel.ROOT + '/games/MiniRing/'; ch = json.load(open(f'{f}Characters/roster/{who}/fighter.json', encoding='utf-8-sig')); arm = {'katana': 'katana', 'lightsaber': 'katana', 'longsword': 'longsword', 'ironSword': 'swordshield', 'club': 'club', 'staff': 'staff'}[ch['body']['weapon']]
    now = dict(json.load(open(f'{f}Bots/weapons/{arm}.json', encoding='utf-8-sig')).get('TechniqueWeights') or {}); now.update((ch['education'].get('weaponBot') or {}).get('TechniqueWeights') or {})
    g = collections.defaultdict(list)
    for r in rows: g[r['tech']].append(r)
    s = {k: (*mean_se(q), len(q)) for k, q in g.items() if len(q) >= 8}; w = {k: 1 / max(e, 1e-3) ** 2 for k, (m, e, n) in s.items()}; mu = sum(w[k] * s[k][0] for k in s) / sum(w.values())
    Q = sum(w[k] * (s[k][0] - mu) ** 2 for k in s); c = sum(w.values()) - sum(v * v for v in w.values()) / sum(w.values()); tau2 = max(0, (Q - (len(s) - 1)) / c); sd = st.pstdev(r['net'] for r in rows)
    print(f'\n{who}: 全体の平均 {mu:+.1f}、技の間の本当の散らばり {math.sqrt(tau2):.1f}、1 回の標準偏差 {sd:.1f}')
    return {k: round(min(4, max(.1, now.get(k, 1) * math.exp(4 * (tau2 / (tau2 + e * e)) * (m - mu) / sd))), 2) for k, (m, e, n) in s.items() if now.get(k, 1) > 0} if tau2 > 0 else {}


def main():
    mode, a = sys.argv[1], sys.argv[2:]; path = a.pop(0) if mode == 'read' else None; o = {a[i][2:]: a[i + 1] for i in range(0, len(a), 2)}; os.makedirs(OUT, exist_ok=True)
    if mode == 'run':
        home = duel.ssh('echo %USERPROFILE%').stdout.strip(); bin_, sha = duel.deploy(home, o.get('rev', 'HEAD')); seed = o.get('seed', '15001'); rem = f'{home}\\repos\\rt-duel\\techs-{seed}'; path = f'{OUT}/{seed}.tsv'
        r = duel.ssh(f'cd /d {home}\\repos\\rt-duel && dotnet {bin_}\\miniring-arena.dll rosterleague --chars {o.get("chars", "jin,konrad,edgar,sean,daichi,hikaru")} --bouts {o.get("n", "32")} --seconds 60 --seed {seed} --referee on --parallel {o.get("parallel", "24")} --techs {rem}.tsv --matrix {rem}.csv --out {rem}.md > {rem}.log 2>&1')
        if r.returncode: raise SystemExit(duel.ssh(f'type {rem}.log').stdout[-800:])
        for x in ('tsv', 'csv', 'md'): subprocess.run(['scp', '-q', f'{duel.HOST}:repos/rt-duel/techs-{seed}.{x}', f'{seed}.{x}'], cwd=OUT, check=True)
    R = read(path); who = o['who'].split(',') if 'who' in o else sorted({r['me'] for r in R}); print(f'{len(R)} 回、{len({r["bout"] for r in R})} 試合')
    for w in who:
        q = [r for r in R if r['me'] == w]; print(f'\n## {w}'); table(q, lambda r: r['tech'].removeprefix('flow-'), '技'); table(q, lambda r: r['foe'], '始めた時の相手'); table(q, lambda r: r['opp'], '相手')
        table(q, lambda r: f"{math.floor(r['dist'] / .3) * .3:.1f}〜 m", '始めた距離')
        if 'weights' in o:
            d = weights(q, w); print(json.dumps(d, ensure_ascii=False)); json.dump({w: {'weaponBot': {'TechniqueWeights': d}}}, open(f"{duel.HERE}/{o['weights']}-{w}.json", 'w', encoding='utf-8'), ensure_ascii=False)


if __name__ == '__main__': main()
