"""ジンの守りの案を tower32 で同時に回す。案 = 名=教育の JSON（cand/<..>.json、- なら重ねない）と、追加の引数。

py -3 par.py <組> [--mode drill|bout] [--n 24] [--seed 7001] [--opp konrad,edgar] [--slots 4] [--rev HEAD] <名>=<cand か ->[,+引数 値...] ...
例: par.py d1 base=- ora=-,--oracle,jin meet=seetrack,--oracle,jin
drill: ジンは打たず守るだけ（15 s）。bout: ふつうの試合（60 s）。版（コミット）ごとに実行ファイルを bin-<sha> へ置くので、版の違う実行も同時に回せる。
"""
import concurrent.futures as cf, json, os, shutil, subprocess, sys, threading, time
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..')); sys.path.insert(0, os.path.join(ROOT, 'tools', 'swinggeom'))
import survey, tally, swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
HOST = 'tower32'; HOME = 'C:\\Users\\Miyazaki\\repos'; W = f'{HOME}\\rt-par'; MEDIA = os.environ.get('JIN_MEDIA', 'E:/repos/ClaudeProjects/vgv-media/jin-defense'); FORMS = ['flow-' + x for x in 'men,kesa,gyaku-kesa,do,gyaku-do,kote,tsuki,tsubame,men-tsuki,kesa-gyaku-kesa,men-do,kote-men,do-gyaku-do,men-do-tsuki,kesa-gyaku-kesa-men,tsuki-gyaku-kesa'.split(',')]
LONG = ['flow-' + x for x in 'oberhau,zornhau,scheitelhau,zwerchhau,zwerchhau-left,unterhau,stich,stich-low,krumphau,schielhau'.split(',')]
READ = threading.Lock(); WEAPON = {'konrad': 'longsword', 'edgar': 'swordshield', 'sean': 'club', 'daichi': 'staff', 'jin': 'katana'}


def ssh(c, **k):
    for i in range(4):
        r = subprocess.run(['ssh', HOST, c], stdin=subprocess.DEVNULL, capture_output=True, text=True, encoding='utf-8', errors='replace', **k)
        if r.returncode != 255: return r
        time.sleep(3 * (i + 1))
    return r


def scp(*a, **k):
    for i in range(4):
        if subprocess.run(['scp', '-q', *a], **k).returncode == 0: return
        time.sleep(3 * (i + 1))
    raise RuntimeError('scp に失敗: ' + ' '.join(a))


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
    if not (os.path.isdir(out) and any(f.endswith(('.geom.jsonl', '.geom.jsonl.gz')) for f in os.listdir(out))):
        os.makedirs(out, exist_ok=True); rem = f'{W}\\{o["group"]}-{name}'; opp_ = o['opp'].split(','); ssh(f'if exist {rem} rmdir /s /q {rem}'); ssh(f'mkdir {rem}'); over = ''
        if cand != '-' or 'tech' in o:
            os.makedirs(f'{out}', exist_ok=True); d = {} if cand == '-' else json.load(open(f'{HERE}/cand/{cand}.json', encoding='utf-8'))
            if 'tech' in o:   # 相手の技を 1 つだけにする（名の @ の後ろ）
                t = name.split('@')[1]; names = FORMS + (LONG if WEAPON[opp_[0]] == 'longsword' else []); d[opp_[0]] = {'weaponBot': {'TechniqueWeights': {k: float(k == t) for k in dict.fromkeys(names + [t])}}}
            json.dump(d, open(f'{out}/over.json', 'w', encoding='utf-8'), ensure_ascii=False)
            scp('over.json', f'{HOST}:repos/rt-par/{o["group"]}-{name}/over.json', cwd=out); over = f'--overlay {rem}\\over.json'
        opp = o['opp'].split(','); secs = 15 if o['mode'] == 'drill' else 60; mode = '--passive jin' if o['mode'] == 'drill' else ''
        start = lambda p: subprocess.Popen(['ssh', HOST, f'cd {rem} && dotnet {bin_}\\miniring-arena.dll weaponexcitement --only jin:{p} --bouts {o["n"]} --seconds {secs} --seed {o["seed"]} --parallel 4 {mode} {over} {" ".join(extra)} --ledger {rem} --geom {rem} --out {rem}\\{p}.wex.md > {rem}\\{p}.log 2>&1'], stdin=subprocess.DEVNULL)
        P = {}
        for p in opp: P[p] = start(p); time.sleep(0.7)   # 一度につなぐと sshd に切られる
        for _ in range(3):
            for p in [p for p in opp if P[p].wait() == 255]: time.sleep(5); P[p] = start(p)   # 255 = 接続が切れた
        if any(p.wait() for p in P.values()): return name, None, ssh(f'type {rem}\\{opp[0]}.log').stdout[:400]
        ssh(f'cd {W} && tar -czf {o["group"]}-{name}.tgz {o["group"]}-{name}')
        scp(f'{HOST}:repos/rt-par/{o["group"]}-{name}.tgz', 'x.tgz', cwd=out); subprocess.run(['tar', '-xzf', 'x.tgz', '--strip-components', '1'], cwd=out, check=True); os.remove(f'{out}/x.tgz')
        ssh(f'rmdir /s /q {rem} & del {W}\\{o["group"]}-{name}.tgz')
    todo = [f'{out}/{f}' for f in sorted(os.listdir(out)) if f.endswith('.geom.jsonl') and not os.path.exists(f'{out}/{f}'.replace('.geom.', '.survey.'))]
    if todo:
        with READ:
            survey.survey_all(todo, 8)
            with cf.ThreadPoolExecutor(6) as e: list(e.map(sg.pack, todo))   # 1 組で数十 GB になるので、読んだら圧縮する
    return name, measure(out, o), None


def measure(out, o):
    rows, b = tally.split(tally.read(out)); H = tally.AREA['頭・首']; J = [x['names'].index('jin') for x in b]; ix = {x['bout']: i for i, x in enumerate(b)}; z = lambda: np.zeros(len(b))
    U = np.array([x['up_s'][j] for x, j in zip(b, J)]); K, L, HH, D, M = z(), z(), z(), np.array([float(x['downs'][j] > 0) for x, j in zip(b, J)]), z()
    W = {k: (z(), z(), z()) for k in ('上から', '横から', '下から', '突き')}
    for r in rows:
        i = ix[r['bout']]
        if r['attacker'] == 'jin': M[i] += bool(r['part']) and r['tech'] != '-'; continue
        if not r['victim_ok']: continue
        if r['tech'] != '-' or o['mode'] == 'drill': K[i] += 1; L[i] += bool(r['part']); HH[i] += r['part'] in H
        if r['tech'] != '-' and r.get('blow') in W: w = W[r['blow']]; w[0][i] += 1; w[1][i] += bool(r['part']); w[2][i] += r['part'] in H
    win = np.array([float(x.get('winner') == 'jin') for x in b]); one = np.ones(len(b)); pk = np.random.default_rng(1).integers(0, len(b), (2000, len(b)))
    T = {}
    for k, f, a, d in (('打ち', '{:.0f}', K, one), ('入った割合', '{:.0%}', L, K), ('入/分', '{:.1f}', L * 60, U), ('頭/分', '{:.1f}', HH * 60, U), ('立つ秒', '{:.1f}', U, one), ('倒れた', '{:.0%}', D, one), ('自分の当て/分', '{:.1f}', M * 60, U), ('勝ち', '{:.0%}', win, one)):
        T[k] = (f, a.sum() / max(1e-9, d.sum()), a[pk].sum(1) / np.maximum(1e-9, d[pk].sum(1)))
    for k, w in W.items(): T[k] = ('{:.0%}', w[1].sum() / max(1, w[0].sum()), w[1][pk].sum(1) / np.maximum(1, w[0][pk].sum(1)))
    return T, len(b)


def matrix(o, V, R):
    """技 × 守り方: 体へ入った割合（頭へ入った割合）、本数。最後に全技の平均（技を同じ重みで）。"""
    C = list(dict.fromkeys(n.split('@')[0] for n, _, _ in V)); T = o['tech'].split(','); mean = {c: [] for c in C}
    print('| 相手の技 | ' + ' | '.join(C) + ' |\n|---|' + '---|' * len(C))
    for t in T:
        cells = []
        for c in C:
            m = R.get(f'{c}@{t}')
            if m is None: cells.append('-'); continue
            q = {k: v[1] for k, v in m[0].items()}; n = q['打ち'] * m[1]; land = q['入った割合']; head = q['頭/分'] / max(1e-9, q['入/分']) * land; mean[c].append((land, head, q['倒れた'], q['入/分'])); cells.append(f'{land:.0%}（頭 {head:.0%}、{n:.0f} 本）')
        print(f'| {t} | ' + ' | '.join(cells) + ' |')
    print('| **平均** | ' + ' | '.join('{:.0%}（頭 {:.0%}、倒れた {:.0%}、入/分 {:.1f}）'.format(*np.mean(mean[c], 0)) if mean[c] else '-' for c in C) + ' |')


def main():
    a = sys.argv[1:]; o = {'group': a.pop(0), 'mode': 'drill', 'n': '24', 'seed': '7001', 'opp': 'konrad,edgar', 'slots': '4', 'rev': 'HEAD'}
    V = []
    while a:
        x = a.pop(0)
        if x.startswith('--'): o[x[2:]] = a.pop(0)
        else: n, r = x.split('=', 1); r = r.split(','); V.append((n, r[0], r[1:]))
    if 'tech' in o: V = [(f'{n}@{t}', c, e) for t in o['tech'].split(',') for n, c, e in V]
    if shutil.disk_usage(MEDIA).free < 30e9: raise SystemExit('E: の空きが 30 GB 未満。記録を片付けてから回す')
    bin_ = deploy(o['rev']); R = {}
    with cf.ThreadPoolExecutor(int(o['slots'])) as ex:
        for f in cf.as_completed([ex.submit(run, o, bin_, *v) for v in V]):
            n, m, err = f.result(); R[n] = m
            if err: print(n, '失敗', err)
    if 'tech' in o: return matrix(o, V, R)
    ref = R[V[0][0]][0]; keys = [k for k in ref if o['mode'] == 'bout' or k not in ('自分の当て/分', '勝ち')]
    print('| 案 | 試合 | ' + ' | '.join(keys) + ' |\n|---|---:|' + '---|' * len(keys))
    for n, _, _ in V:
        if R.get(n) is None: continue
        T, c = R[n]; cells = []
        for k in keys:
            f, v, s = T[k]; lo, hi = np.percentile(s - ref[k][2], [2.5, 97.5]); cells.append(f.format(v) if T is ref else f'{f.format(v)} ({f.format(lo)}〜{f.format(hi)}){"★" if lo > 0 or hi < 0 else ""}')
        print(f'| {n} | {c} | ' + ' | '.join(cells) + ' |')


if __name__ == '__main__': main()
