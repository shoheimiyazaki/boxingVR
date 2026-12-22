"""ジンの守りの案を tower32 で同時に回す。案 = 名=教育の JSON（cand/<..>.json、- なら重ねない）と、追加の引数。

py -3 par.py <組> [--mode drill|bout] [--n 24] [--seed 7001] [--opp konrad,edgar] [--slots 4] [--rev HEAD] <名>=<cand か ->[,+引数 値...] ...
例: par.py d1 base=- ora=-,--oracle,jin meet=seetrack,--oracle,jin
drill: ジンは打たず守るだけ（15 s）。bout: ふつうの試合（60 s）。版（コミット）ごとに実行ファイルを bin-<sha> へ置くので、版の違う実行も同時に回せる。
"""
import concurrent.futures as cf, os, subprocess, sys, threading
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..')); sys.path.insert(0, os.path.join(ROOT, 'tools', 'swinggeom'))
import survey, tally
sys.stdout.reconfigure(encoding='utf-8')
HOST = 'tower32'; HOME = 'C:\\Users\\Miyazaki\\repos'; W = f'{HOME}\\rt-par'; MEDIA = 'E:/repos/ClaudeProjects/vgv-media/jin-defense'; READ = threading.Lock()


def ssh(c, **k): return subprocess.run(['ssh', HOST, c], stdin=subprocess.DEVNULL, capture_output=True, text=True, encoding='utf-8', errors='replace', **k)


def deploy(rev):
    sha = subprocess.check_output(['git', 'rev-parse', '--short=10', rev], cwd=ROOT, text=True).strip(); d = f'{W}\\bin-{sha}'
    if 'ok' in ssh(f'if exist {d}\\miniring-arena.dll echo ok').stdout: return d
    r = subprocess.run(['bash', 'tools/remote-arena.sh', 'par-build.tmp', '--host', HOST, '--rev', rev, '--', 'version'], cwd=ROOT, capture_output=True, text=True, encoding='utf-8', errors='replace')
    src = f'{HOME}\\rt-arena-{os.path.basename(ROOT)}\\src\\games\\MiniRing.Arena\\bin\\Release\\net10.0'
    ssh(f'if not exist {W} mkdir {W}'); ssh(f'xcopy /e /i /q /y {src} {d}')
    if 'ok' not in ssh(f'if exist {d}\\miniring-arena.dll echo ok').stdout: raise SystemExit('ビルドに失敗: ' + r.stderr[-800:])
    return d


def run(o, bin_, name, cand, extra):
    out = f'{MEDIA}/{o["group"]}/{name}'
    if not (os.path.isdir(out) and any(f.endswith('.geom.jsonl') for f in os.listdir(out))):
        os.makedirs(out, exist_ok=True); rem = f'{W}\\{o["group"]}-{name}'; ssh(f'if exist {rem} rmdir /s /q {rem}'); ssh(f'mkdir {rem}'); over = ''
        if cand != '-':
            subprocess.run(['scp', '-q', f'cand/{cand}.json', f'{HOST}:repos/rt-par/{o["group"]}-{name}/over.json'], cwd=HERE, check=True); over = f'--overlay {rem}\\over.json'
        opp = o['opp'].split(','); secs = 15 if o['mode'] == 'drill' else 60; mode = '--passive jin' if o['mode'] == 'drill' else ''
        P = [subprocess.Popen(['ssh', HOST, f'cd {rem} && dotnet {bin_}\\miniring-arena.dll weaponexcitement --only jin:{p} --bouts {o["n"]} --seconds {secs} --seed {o["seed"]} --parallel 4 {mode} {over} {" ".join(extra)} --ledger {rem} --geom {rem} --out {rem}\\{p}.wex.md > {rem}\\{p}.log 2>&1'], stdin=subprocess.DEVNULL) for p in opp]
        if any([p.wait() for p in P]): return name, None, ssh(f'type {rem}\\{opp[0]}.log').stdout[:400]
        ssh(f'cd {W} && tar -czf {o["group"]}-{name}.tgz {o["group"]}-{name}')
        subprocess.run(['scp', '-q', f'{HOST}:repos/rt-par/{o["group"]}-{name}.tgz', 'x.tgz'], cwd=out, check=True); subprocess.run(['tar', '-xzf', 'x.tgz', '--strip-components', '1'], cwd=out); os.remove(f'{out}/x.tgz')
        ssh(f'rmdir /s /q {rem} & del {W}\\{o["group"]}-{name}.tgz')
    todo = [f'{out}/{f}' for f in sorted(os.listdir(out)) if f.endswith('.geom.jsonl') and not os.path.exists(f'{out}/{f}'.replace('.geom.', '.survey.'))]
    if todo:
        with READ: survey.survey_all(todo, 8)
    return name, measure(out, o), None


def measure(out, o):
    rows, b = tally.split(tally.read(out)); H = tally.AREA['頭・首']; J = [x['names'].index('jin') for x in b]; ix = {x['bout']: i for i, x in enumerate(b)}; z = lambda: np.zeros(len(b))
    U = np.array([x['up_s'][j] for x, j in zip(b, J)]); K, L, HH, D, M = z(), z(), z(), np.array([float(x['downs'][j] > 0) for x, j in zip(b, J)]), z()
    for r in rows:
        i = ix[r['bout']]
        if r['attacker'] == 'jin': M[i] += bool(r['part']) and r['tech'] != '-'; continue
        if not r['victim_ok']: continue
        if r['tech'] != '-' or o['mode'] == 'drill': K[i] += 1; L[i] += bool(r['part']); HH[i] += r['part'] in H
    win = np.array([float(x.get('winner') == 'jin') for x in b]); one = np.ones(len(b)); pk = np.random.default_rng(1).integers(0, len(b), (2000, len(b)))
    T = {}
    for k, f, a, d in (('打ち', '{:.0f}', K, one), ('入った割合', '{:.0%}', L, K), ('入/分', '{:.1f}', L * 60, U), ('頭/分', '{:.1f}', HH * 60, U), ('立つ秒', '{:.1f}', U, one), ('倒れた', '{:.0%}', D, one), ('自分の当て/分', '{:.1f}', M * 60, U), ('勝ち', '{:.0%}', win, one)):
        T[k] = (f, a.sum() / max(1e-9, d.sum()), a[pk].sum(1) / np.maximum(1e-9, d[pk].sum(1)))
    return T, len(b)


def main():
    a = sys.argv[1:]; o = {'group': a.pop(0), 'mode': 'drill', 'n': '24', 'seed': '7001', 'opp': 'konrad,edgar', 'slots': '4', 'rev': 'HEAD'}
    V = []
    while a:
        x = a.pop(0)
        if x.startswith('--'): o[x[2:]] = a.pop(0)
        else: n, r = x.split('=', 1); r = r.split(','); V.append((n, r[0], r[1:]))
    bin_ = deploy(o['rev']); R = {}
    with cf.ThreadPoolExecutor(int(o['slots'])) as ex:
        for f in cf.as_completed([ex.submit(run, o, bin_, *v) for v in V]):
            n, m, err = f.result(); R[n] = m
            if err: print(n, '失敗', err)
    ref = R[V[0][0]][0]; keys = [k for k in ref if o['mode'] == 'bout' or k not in ('自分の当て/分', '勝ち')]
    print('| 案 | 試合 | ' + ' | '.join(keys) + ' |\n|---|---:|' + '---|' * len(keys))
    for n, _, _ in V:
        if R.get(n) is None: continue
        T, c = R[n]; cells = []
        for k in keys:
            f, v, s = T[k]; lo, hi = np.percentile(s - ref[k][2], [2.5, 97.5]); cells.append(f.format(v) if T is ref else f'{f.format(v)} ({f.format(lo)}〜{f.format(hi)}){"★" if lo > 0 or hi < 0 else ""}')
        print(f'| {n} | {c} | ' + ' | '.join(cells) + ' |')


if __name__ == '__main__': main()
