"""1 試合の打ちを全部読み、打つ物・技・分け・どの段で外れたか・数を 1 表にする（swinggeom + intent）。

py -3 tools/swinggeom/survey.py <x.geom.jsonl> [--out <表.md>] [--min-speed 4]
当たり（刃・拳・蹴り）か、受け手の刃・盾・グローブに触れた打ちか、山が 6 m/s 以上の空振りだけを読む（組んだ手が乗っているだけの接触は数えない）。
"""
import os, sys, json
sys.path.insert(0, os.path.dirname(__file__))
import swinggeom as sg

args = sys.argv[1:]
def opt(n, d=None): return args[args.index(n) + 1] if n in args else d
path = args[0]
out = opt('--out', path.replace('.geom.jsonl', '.survey.md'))
meta, frames, events = sg.load(path); sg._events[:] = events
rows, details, done = [], [], set()
for t0, a, t1, what in sg.strikes(frames, events):
    keep = any(w.startswith(('刃の当たり', '拳', '蹴り', '肘', '空振り')) or '→w' in w or '→s' in w or '→f' in w or '→h' in w for w in what)
    if not keep: continue
    T = t0
    try:
        r = sg.analyze(meta, frames, events, T, a)
        sg.attach_intent(r, path, frames, events)
    except Exception as ex:  # 読めなかった打ちも表に残す（直す手がかり）
        rows.append(f"| {T:.2f} | {'赤' if a == 0 else '青'} | ? | ? | 読めない: {type(ex).__name__} {ex} | | | |"); continue
    key = (a, r['contact'])
    if key in done: continue  # 同じ打ちを別の時刻から読み直した分
    done.add(key)
    it = r.get('intent') or {}
    q = (it.get('attacker') or {}).get('quality') or {}
    verdict = next((x for x in reversed(it.get('diagnosis', [])) if x.startswith('→')), '')
    reach = (it.get('attacker') or {}).get('target_reaches') or (it.get('attacker') or {}).get('command_reaches') or {}
    reach_txt = '-' if not reach or (reach.get('gap_m') or 0) >= 1e8 else (f"入る {reach['part']}" if reach.get('t') is not None else f"届かない {reach.get('gap_m')} m")
    aim = r['aim'][0]; aim_txt = aim['part'] if aim['hit_t'] is not None else ('-' if aim['gap_m'] >= 1e8 else f"届かない {aim['gap_m']:.2f} m")
    hit = r['actual']['hit']
    rows.append(f"| {T:.2f} | {'赤' if a == 0 else '青'} | {sg.noun(r)}{r['tool'] if r['tool'] != 'blade' else ''} | {r['tech'].get('attacker') or '-'} | {r['outcome']}"
                + (f"（{hit['part']} {hit['speed']:.1f} m/s）" if hit else '') + f" | {aim_txt} | {reach_txt} | 山 {q.get('peak_mps', '-')} → 触れ {q.get('speed_at_contact_mps', '-')} m/s | {verdict[2:] if verdict else '-'} |")
    details.append(sg.words(r))
hdr = f"# {meta.get('red')} - {meta.get('blue')} 種 {meta.get('seed')} の打ち（{len(rows)} 本）\n\n| 時刻 s | 打ち手 | 打つ物 | 技 | 分け | 狙い（振りの始まりの体） | 命令の届き | 速さ | 受けの段 |\n|---|---|---|---|---|---|---|---|---|\n"
open(out, 'w', encoding='utf-8').write(hdr + '\n'.join(rows) + '\n\n## 1 本ずつ\n\n' + '\n'.join(details))
print(hdr + '\n'.join(rows))
