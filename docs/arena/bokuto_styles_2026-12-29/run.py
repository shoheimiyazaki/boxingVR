"""撲刀（vkf）の決まりのまま、1 人の教育の案を同じ相手・同じ種で比べる。ビルドを desktop071 へ送り、子のプロセスで並べて回し、JSONL を持ち帰る。
py -3 run.py deploy                      # 手元の Release ビルドを送る（名前 = コミット + 変更の印）
py -3 run.py run <案のフォルダ> <名前> --opp a,b --bouts 10 --seed 51001 [--who haruki-miyagi]
"""
import argparse, os, subprocess, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
HOST = 'desktop071'; BASE = 'C:/Users/cfd/claude-work/bokuto-gonosen'; OUT = 'F:/vgv-media/bokuto-gonosen/runs'
def ssh(c): return subprocess.run(['ssh', '-o', 'ServerAliveInterval=30', HOST, c], stdin=subprocess.DEVNULL, capture_output=True, text=True, encoding='utf-8', errors='replace')
def scp(a, b, cwd=None): subprocess.run(['scp', '-q', '-r', a, b], check=True, cwd=cwd)
p = argparse.ArgumentParser(); p.add_argument('do'); p.add_argument('cands', nargs='?'); p.add_argument('name', nargs='?')
p.add_argument('--opp'); p.add_argument('--bouts', default='10'); p.add_argument('--seed', default='51001'); p.add_argument('--who', default='haruki-miyagi'); p.add_argument('--workers', default='15'); p.add_argument('--division', default='open'); p.add_argument('--bin', default='bin'); p.add_argument('--still', action='store_true'); p.add_argument('--passive', action='store_true')
p.add_argument('--host', default='desktop071', choices=['desktop071', 'tower32']); a = p.parse_args(); HOST = a.host; BASE = {'desktop071': 'C:/Users/cfd/claude-work', 'tower32': 'D:/LegacyCFDWork/miyazaki'}[HOST] + '/bokuto-gonosen'; os.makedirs(OUT, exist_ok=True); w = BASE.replace('/', '\\')
if a.do == 'deploy':
    ssh(f'mkdir {w}'); ssh(f'rmdir /s /q {w}\\{a.bin}')
    scp('games/MiniRing.Arena/bin/Release/net10.0', f'{HOST}:{BASE}/{a.bin}', ROOT); print(ssh(f'dotnet {w}\\{a.bin}\\miniring-arena.dll version').stdout)
else:
    ssh(f'rmdir /s /q {w}\\c-{a.name}'); scp(os.path.basename(a.cands.rstrip('/')), f'{HOST}:{BASE}/c-{a.name}', os.path.dirname(os.path.abspath(a.cands)))
    r = ssh(f'cd /d {w} && dotnet {a.bin}\\miniring-arena.dll orgduel --org vkf --division {a.division} --who {a.who} --opponents {a.opp} --cands c-{a.name} --bouts {a.bouts} --seed {a.seed} --workers {a.workers} --out {a.name}.jsonl' + (' --still yes' if a.still else '') + (' --passive yes' if a.passive else ''))
    if r.returncode: sys.exit(r.stdout[-1500:] + r.stderr[-1500:])
    scp(f'{HOST}:{BASE}/{a.name}.jsonl', f'{a.name}.jsonl', OUT); print(f'{OUT}/{a.name}.jsonl')
