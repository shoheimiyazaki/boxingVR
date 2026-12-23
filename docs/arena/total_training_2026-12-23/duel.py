"""教育の案を、名簿の総当たりの行列だけで軽く比べる（記録を持ち帰らないので、geom を撮る strikes.py・par.py の 10 倍ほど速い）。
同じ種・同じ相手の試合どうしを引き、試合を単位に取り直した 95 % 区間を付ける。使っていない種での確かめもこれで回す。

py -3 duel.py <選手> [--opp konrad,edgar,sean,daichi,hikaru] [--n 24] [--seed 11001] [--seconds 60] [--rev HEAD] [--slots 2] <名>=<cand/の名前 か ->[+<cand>...] ...
レフェリーは試合の既定と同じ「あり」（--referee off は倒れた相手も打つ試合。倒れた後の分がダメージに入るので、技の比べには使わない）。
例: py -3 duel.py jin base=- beat=beat05 both=beat05+head
最初の案が基準。案は {"<選手>": {"weaponBot": {...}} か {"style": {...}}, "flows": [...]} の JSON で、+ で重ねられる。結果は vgv-media/total-training/duel/ に CSV で残り、同じ引数なら読み直すだけ。
"""
import concurrent.futures as cf, csv, hashlib, json, os, random, subprocess, sys, time
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
HOST = os.environ.get('DUEL_HOST', 'tower32'); MEDIA = 'E:/repos/ClaudeProjects/vgv-media/total-training/duel'
sys.stdout.reconfigure(encoding='utf-8')


def ssh(c):
    for i in range(5):
        r = subprocess.run(['ssh', '-o', 'ServerAliveInterval=30', HOST, c], stdin=subprocess.DEVNULL, capture_output=True, text=True, encoding='utf-8', errors='replace')
        if r.returncode != 255: return r
        time.sleep(3 * (i + 1))
    return r


def deploy(home, rev):
    full = subprocess.check_output(['git', 'rev-parse', rev], cwd=ROOT, text=True).strip(); sha = full[:10]; d = f'{home}\\repos\\rt-duel\\bin-{sha}'
    built = lambda: 'dll' in ssh(f'findstr /m /c:{full} {d}\\miniring-arena.dll').stdout   # dll に埋まったコミットの印で確かめる（ビルドに失敗すると前のコミットの dll が残っている）
    if built(): return d, sha
    r = subprocess.run(['bash', 'tools/remote-arena.sh', 'duel-build.tmp', '--host', HOST, '--rev', rev, '--', 'version'], cwd=ROOT, capture_output=True, text=True, encoding='utf-8', errors='replace')
    src = f'{home}\\repos\\rt-arena-{os.path.basename(ROOT)}\\src\\games\\MiniRing.Arena\\bin\\Release\\net10.0'
    ssh(f'if not exist {home}\\repos\\rt-duel mkdir {home}\\repos\\rt-duel'); ssh(f'xcopy /e /i /q /y {src} {d}')
    if not built(): raise SystemExit('ビルドに失敗: ' + (r.stdout + r.stderr)[-1200:])
    return d, sha


def merge(a, b):
    for k, v in b.items(): a[k] = merge(a[k], v) if isinstance(v, dict) and isinstance(a.get(k), dict) else v
    return a


def overlay(who, spec):
    d = {}
    for name in [] if spec == '-' else spec.split('+'):
        c = json.load(open(f'{HERE}/cand/{name}.json', encoding='utf-8')); merge(d, {who if k == '*' else k: v for k, v in c.items()})   # * = 鍛える選手
    return d


def run(o, home, bin_, sha, name, spec):
    d = spec if isinstance(spec, dict) else overlay(o['who'], spec); key = hashlib.sha1(json.dumps([sha, d, o['who'], o['opp'], o['n'], o['seed'], o['seconds'], o.get('referee', 'on')], sort_keys=True).encode()).hexdigest()[:12]; out = f'{MEDIA}/{o["who"]}-{key}.csv'
    if not os.path.exists(out):
        over = ''; rem = f'{home}\\repos\\rt-duel'
        if d:
            p = f'{MEDIA}/{o["who"]}-{key}.json'; json.dump(d, open(p, 'w', encoding='utf-8'), ensure_ascii=False)
            subprocess.run(['scp', '-q', os.path.basename(p), f'{HOST}:repos/rt-duel/{key}.json'], cwd=MEDIA, check=True); over = f'--overlay {rem}\\{key}.json'
        r = ssh(f'cd /d {rem} && dotnet {bin_}\\miniring-arena.dll rosterleague --chars {o["who"]},{o["opp"]} --who {o["who"]} {over} --bouts {o["n"]} --seconds {o["seconds"]} --seed {o["seed"]} --referee {o.get('referee', 'on')} --parallel {o["parallel"]} --matrix {rem}\\{key}.csv --out {rem}\\{key}.md > {rem}\\{key}.log 2>&1')
        if r.returncode: return name, None, ssh(f'type {rem}\\{key}.log').stdout[-600:]
        subprocess.run(['scp', '-q', f'{HOST}:repos/rt-duel/{key}.csv', os.path.basename(out) + '.part'], cwd=MEDIA, check=True); os.replace(out + '.part', out)   # 途中で切れた写しを結果として読まない
        ssh(f'del {rem}\\{key}.csv {rem}\\{key}.md {rem}\\{key}.log {rem}\\{key}.json 2>nul')
    return name, {(r['red'], r['blue'], r['seed']): r for r in csv.DictReader(open(out, encoding='utf-8-sig'))}, None


def me(r, who):
    a, b = ('red', 'blue') if r['red'] == who else ('blue', 'red'); g = lambda s, c: float(r[f'{s}_{c}']); w = int(r['winner']) * (1 if a == 'red' else -1)
    return {'勝ち': float(w > 0), '負け': float(w < 0), '当てた': g(a, 'hits'), '当てられた': g(b, 'hits'), '与ダメ': g(a, 'damage'), '被ダメ': g(b, 'damage'),
            '倒した': g(a, 'knockdowns'), '倒された': g(b, 'knockdowns'), '断った': g(a, 'severs'), '断たれた': g(b, 'severs'), '点の差': g(a, 'score') - g(b, 'score')}


def table(o, V, R):
    names = [n for n, _ in V if R.get(n)]; ref = {k: me(r, o['who']) for k, r in R[V[0][0]].items()}; K = sorted(ref); cols = list(ref[K[0]])
    rnd = random.Random(1); idx = [[rnd.randrange(len(K)) for _ in K] for _ in range(1500)]
    print(f"{o['who']} 対 {o['opp']}、種 {o['seed']}〜、{o['seconds']} 秒、{len(K)} 試合ずつ（★ = 差の 95 % 区間が 0 をまたがない）\n\n| 案 | " + ' | '.join(cols) + ' |\n|---|' + '---:|' * len(cols))
    for n in names:
        x = {k: me(r, o['who']) for k, r in R[n].items()}; cells = []
        for c in cols:
            m = sum(x[k][c] for k in K) / len(K); f = (lambda v: f'{100 * v:.0f}%') if c in ('勝ち', '負け') else (lambda v: f'{v:.2f}')
            if n == V[0][0]: cells.append(f(m)); continue
            d = [x[k][c] - ref[k][c] for k in K]; s = sorted(sum(d[i] for i in q) / len(K) for q in idx); lo, hi = s[37], s[1462]; cells.append(f'{f(m)} ({f(lo)}〜{f(hi)}){"★" if lo > 0 or hi < 0 else ""}')
        print(f'| {n} | ' + ' | '.join(cells) + ' |')
    opps = o['opp'].split(','); print('\n相手ごとの勝ち\n\n| 案 | ' + ' | '.join(opps) + ' |\n|---|' + '---:|' * len(opps))
    for n in names: print(f'| {n} | ' + ' | '.join('{:.0%}'.format(sum(me(r, o['who'])['勝ち'] for r in q) / max(1, len(q))) for q in ([r for k, r in R[n].items() if p in k[:2]] for p in opps)) + ' |')


def main():
    a = sys.argv[1:]; o = {'who': a.pop(0), 'opp': 'konrad,edgar,sean,daichi,hikaru', 'n': '24', 'seed': '11001', 'seconds': '60', 'rev': 'HEAD', 'slots': '2', 'parallel': '12'}; V = []
    while a:
        x = a.pop(0)
        if x.startswith('--'): o[x[2:]] = a.pop(0)
        else: V.append(tuple(x.split('=', 1)))
    os.makedirs(MEDIA, exist_ok=True); home = ssh('echo %USERPROFILE%').stdout.strip(); bin_, sha = deploy(home, o['rev']); R = {}
    with cf.ThreadPoolExecutor(int(o['slots'])) as ex:
        for f in cf.as_completed([ex.submit(run, o, home, bin_, sha, *v) for v in V]):
            n, r, err = f.result(); R[n] = r
            if err: print(n, '失敗', err)
    if R.get(V[0][0]): table(o, V, R)


if __name__ == '__main__': main()
