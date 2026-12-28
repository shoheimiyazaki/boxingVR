"""攻め・受けの問題を探す入口: 試合を撮り、全部の打ちを読み、選手ごとに「どの段で決まったか」を数える。1 つのコマンドで。

py -3 tools/swinggeom/strikes.py --pairs jin:konrad,narong:dmitri [--bouts 8] [--seed 1] [--seconds 30] [--name <題>] [--overlay x.json] [--host tower32]
py -3 tools/swinggeom/strikes.py ... --before <前の場所>      同じ引数の前の結果と比べる（compare.md も書く）

出力は vgv-media/strikes/<題>/（ワークツリーの外）: tally.md（まずこれを読む）、*.survey.md（1 試合の表と 1 本ずつ）、*.geom.jsonl・*.defense.jsonl（生の記録）。
--overlay は名簿の教育に重ねる値: {"narong":{"style":{"DefenseRate":0.45}}}（ボクサー）、{"jin":{"weaponBot":{...}}}（剣士）。ファイルを変えずに前後を比べられる。
記録は読むだけで試合を変えない。武器・素手・蹴り、どのキャラでも同じ。
--host を付けると記録だけをその PC で回す（コミット済みの HEAD。手元の未コミットの変更は入らない）。付けなければ手元で作業中の木をビルドして回す。
"""
import argparse, os, subprocess, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import survey, tally

ROOT = subprocess.check_output(['git', 'rev-parse', '--show-toplevel'], text=True, cwd=os.path.dirname(os.path.abspath(__file__))).strip()
MEDIA = os.environ.get('VGV_MEDIA', 'E:/repos/ClaudeProjects/vgv-media')


def run(cmd, **kw):
    r = subprocess.run(cmd, cwd=ROOT, **kw)
    if r.returncode: raise SystemExit(f"失敗（{r.returncode}）: {' '.join(cmd)}")


def record_local(pairs, o, out):
    run(['dotnet', 'build', 'games/MiniRing.Arena', '-c', 'Release', '-nologo', '-v', 'q'])
    for p in pairs:
        cmd = ['dotnet', 'run', '--project', 'games/MiniRing.Arena', '-c', 'Release', '--no-build', '--', 'weaponexcitement', '--only', p, '--bouts', str(o.bouts), '--seed', str(o.seed),
               '--seconds', str(o.seconds), '--ledger', out, '--geom', out, '--out', os.path.join(out, p.replace(':', '-') + '.wex.md')]
        if o.overlay: cmd += ['--overlay', o.overlay]
        with open(os.path.join(out, 'record.log'), 'a', encoding='utf-8') as log: run(cmd, stdout=log, stderr=log)


def record_remote(pairs, o, out):
    """remote-arena.sh で回し、記録を固めて持ち帰る。"""
    if subprocess.check_output(['git', 'status', '--porcelain', '--', 'src', 'games'], cwd=ROOT, text=True).strip():
        print(f'注意: src / games に未コミットの変更があります。{o.host} で回るのはコミット済みの HEAD です。', file=sys.stderr)
    tree = os.path.basename(ROOT); root = subprocess.check_output(['bash', 'tools/remote-root.sh', o.host], cwd=ROOT, text=True).strip()
    base, sub = f'{root}\\rt-arena-{tree}', 'strikes-' + os.path.basename(out)
    subprocess.run(['ssh', o.host, f'if exist {base}\\{sub} rmdir /s /q {base}\\{sub}'])   # この道具が前に作った同じ題の記録だけ
    overlay = f'{base}\\{sub}.overlay.json'
    if o.overlay:   # 重ねる値のファイルは手元にしか無いので送る
        subprocess.run(['ssh', o.host, f'if not exist {base} mkdir {base}'], check=True)
        subprocess.run(['scp', '-q', os.path.basename(o.overlay), '{}:{}'.format(o.host, overlay.replace('\\', '/'))], cwd=os.path.dirname(os.path.abspath(o.overlay)), check=True)
    for p in pairs:
        run(['bash', 'tools/remote-arena.sh', os.path.join(out, p.replace(':', '-') + '.wex.md').replace('\\', '/'), '--host', o.host, '--', 'weaponexcitement', '--only', p, '--bouts', str(o.bouts),
             '--seed', str(o.seed), '--seconds', str(o.seconds), '--parallel', '12', '--ledger', f'{base}\\{sub}', '--geom', f'{base}\\{sub}'] + (['--overlay', overlay] if o.overlay else []), stdout=subprocess.DEVNULL)
    run(['ssh', o.host, f'cd /d {base} && tar -czf {sub}.tgz {sub}'])
    subprocess.run(['scp', '-q', '{}:{}/{}.tgz'.format(o.host, base.replace('\\', '/'), sub), 'records.tgz'], cwd=out, check=True)
    subprocess.run(['tar', '-xzf', 'records.tgz', '--strip-components', '1'], cwd=out, check=True)
    os.remove(os.path.join(out, 'records.tgz'))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--pairs', required=True); ap.add_argument('--bouts', type=int, default=8); ap.add_argument('--seed', type=int, default=1); ap.add_argument('--seconds', type=int, default=30)
    ap.add_argument('--name'); ap.add_argument('--overlay'); ap.add_argument('--host'); ap.add_argument('--before'); ap.add_argument('--jobs', type=int, default=4)
    o = ap.parse_args(); pairs = o.pairs.split(',')
    out = os.path.join(MEDIA, 'strikes', o.name or f"{pairs[0].replace(':', '-')}{'-ほか' if len(pairs) > 1 else ''}-s{o.seed}")
    if os.path.isdir(out) and os.listdir(out): raise SystemExit(f'{out} に前の結果があります。--name で別の題を付けてください（前の結果は --before で比べられます）')
    os.makedirs(out, exist_ok=True)
    (record_remote if o.host else record_local)(pairs, o, out)
    paths = sorted(os.path.join(out, f) for f in os.listdir(out) if f.endswith('.geom.jsonl'))
    if not paths: raise SystemExit(f'記録がありません。{out} の record.log を見てください')
    rows, bad = survey.survey_all(paths, o.jobs)
    if len(rows) < 100: print(f'注意: 打ちが {len(rows)} 本と少なめです。段の割合は区間を見て読み、技ごとの差は言わないでください（--bouts を増やす）', file=sys.stderr)
    if bad: print(f'注意: 読めない打ちが {bad} 本（*.survey.md の「読めない」）', file=sys.stderr)
    lead = [pairs[0].split(':')[0]]   # 画面に出すのは調べている選手（--pairs の最初の名前）だけ。全員分はファイルに
    text = tally.report(tally.read(out)); open(os.path.join(out, 'tally.md'), 'w', encoding='utf-8').write(text)
    if o.before:
        c = tally.compare(tally.read(o.before), tally.read(out)); open(os.path.join(out, 'compare.md'), 'w', encoding='utf-8').write(c)
        text = tally.compare(tally.read(o.before), tally.read(out), lead)
    else: text = tally.report(tally.read(out), lead)
    sys.stdout.reconfigure(encoding='utf-8'); print(text); print(f'出力: {out}（tally.md = 全員、compare.md = 前後）\nある段の実例: py -3 tools/swinggeom/tally.py {out} --who {lead[0]} --examples 受け:置き所')


if __name__ == '__main__': main()
