"""ジンの守りの案を tower32 でまとめて比べる（案 = 教育に重ねる値。cand/<名>.json、base は重ねない）。

py -3 docs/arena/jin_defense_2026-12-22/sweep.py <組の名> <案,案,...> [--bouts 16] [--seed 6001] [--seconds 60] [--opp konrad,edgar,sean,daichi] [--build]
生の記録は vgv-media/jin-defense/<組>/<案>/。表は基準（最初の案）との差の 95% 区間（試合を単位に引き直し）。--build で今のコミットを送り直してビルドする。
"""
import argparse, json, os, subprocess, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
sys.path.insert(0, os.path.join(ROOT, 'tools', 'swinggeom'))
import survey, tally
sys.stdout.reconfigure(encoding='utf-8')
HOST = 'tower32'; TREE = os.path.basename(ROOT); BASE = f'repos\\rt-arena-{TREE}'; MEDIA = 'E:/repos/ClaudeProjects/vgv-media/jin-defense'
SHOW = ['自分: 入った打ち / 分', '自分: 出した技 / 分', '相手: 入った打ち / 分', '相手: 頭・首へ入った打ち / 分', '相手: 倒した回数 / 試合', '自分: 倒した回数 / 試合', '自分の勝ち']


def ssh(c, **k): return subprocess.run(['ssh', HOST, c], stdin=subprocess.DEVNULL, **k)


def record(o, name):
    out = f'{MEDIA}/{o.group}/{name}'
    if os.path.isdir(out) and any(f.endswith('.geom.jsonl') for f in os.listdir(out)): return out
    os.makedirs(out, exist_ok=True)
    rem = f'{BASE}\\sw'; ssh(f'if exist {rem} rmdir /s /q {rem}'); ssh(f'mkdir {rem}')
    over = ''
    if name != 'base':
        subprocess.run(['scp', '-q', f'cand/{name}.json', f'{HOST}:repos/rt-arena-{TREE}/sw/over.json'], cwd=HERE, check=True); over = '--overlay ..\\sw\\over.json'
    procs = []
    for p in o.opp.split(','):
        cmd = (f'cd {BASE}\\src && dotnet games\\MiniRing.Arena\\bin\\Release\\net10.0\\miniring-arena.dll weaponexcitement --only jin:{p} --bouts {o.bouts} --seconds {o.seconds} --seed {o.seed}'
               f' --parallel 8 {over} --ledger ..\\sw\\{p} --geom ..\\sw\\{p} --out ..\\sw\\{p}\\{p}.wex.md > ..\\sw\\{p}.log 2>&1')
        ssh(f'mkdir {rem}\\{p}'); procs.append((p, subprocess.Popen(['ssh', HOST, cmd], stdin=subprocess.DEVNULL)))
    for p, x in procs:
        if x.wait(): ssh(f'type {rem}\\{p}.log | findstr /n "." | findstr /b "1: 2: 3:"'); raise SystemExit(f'{name} {p} 失敗')
    ssh(f'cd {BASE} && tar -czf sw.tgz sw', check=True)
    subprocess.run(['scp', '-q', f'{HOST}:repos/rt-arena-{TREE}/sw.tgz', 'sw.tgz'], cwd=out, check=True)
    subprocess.run(['tar', '-xzf', 'sw.tgz', '--strip-components', '2'], cwd=out); os.remove(os.path.join(out, 'sw.tgz'))
    return out


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('group'); ap.add_argument('cands'); ap.add_argument('--bouts', type=int, default=16); ap.add_argument('--seed', type=int, default=6001)
    ap.add_argument('--seconds', type=int, default=60); ap.add_argument('--opp', default='konrad,edgar,sean,daichi'); ap.add_argument('--build', action='store_true')
    o = ap.parse_args()
    if o.build:
        subprocess.run(['bash', 'tools/remote-arena.sh', '/tmp/jd-build.md', '--host', HOST, '--', 'version'], cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    ref = None
    print('| 案 | 試合 | ' + ' | '.join(x.replace('自分: ', 'ジン ').replace('相手: ', '受けた: ') for x in SHOW) + ' |\n|---|---:|' + '---|' * len(SHOW), flush=True)
    for n in o.cands.split(','):
        out = record(o, n); G = [f'{out}/{f}' for f in sorted(os.listdir(out)) if f.endswith('.geom.jsonl')]
        todo = [g for g in G if not os.path.exists(g.replace('.geom.', '.survey.'))]
        if todo: survey.survey_all(todo, 6)
        rows, bouts = tally.split(tally.read(out)); T = {a: (f, v, s) for a, f, v, s in tally.rate_table(rows, bouts, 'jin', 1)}
        if ref is None: ref = T
        cells = []
        for k in SHOW:
            f, v, s = T[k]
            if T is ref: cells.append(f.format(v)); continue
            # 同じ種の組なので、同じ試合の並びで引き直した標本どうしを引く
            lo, hi = np.percentile(s - ref[k][2], [2.5, 97.5]); cells.append(f'{f.format(v)} ({f.format(lo)}〜{f.format(hi)}){"★" if lo > 0 or hi < 0 else ""}')
        print(f'| {n} | {len(bouts)} | ' + ' | '.join(cells) + ' |', flush=True)


if __name__ == '__main__': main()
