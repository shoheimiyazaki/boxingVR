"""試合の打ちを全部読み、攻めと受けがどの段で決まったかを 1 表にする（swinggeom + intent）。

py -3 tools/swinggeom/survey.py <x.geom.jsonl>... [--jobs 4]
出力（記録の隣）: x.survey.md（人が読む表と 1 本ずつの言葉）と x.survey.jsonl（1 行 1 本。tally.py が集計する）。
当たり（刃・拳・蹴り・肘）、受け手の刃・盾・手の物に触れた打ち、空振りを読む（組んだ手が乗っているだけの接触は数えない）。
"""
import concurrent.futures, glob, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import intent as it
import numpy as np
import swinggeom as sg

HEAD = "| 時刻 s | 打ち手 | 打つ物 | 技 | 分け | 狙い（振りの始まりの体） | 命令の届き | 速さ | 攻めの段 | 受けの段 |\n|---|---|---|---|---|---|---|---|---|---|\n"


def is_strike(what):
    return any(w.startswith(('刃の当たり', '拳', '蹴り', '肘', '空振り')) or any(k in w for k in ('→w', '→s', '→f', '→h')) for w in what)


def defense_name(r, V):
    """当たる時に受け手が出していた守りの名前（ボクサー: Block・StepBack…、剣士: 受けの枠・外し・構え）。出していなければ None。"""
    d = [x[4:] for x in r['tech']['victim'].split() if x.startswith('def:')]
    if d: return d[-1]
    path = V['brain'][-1]['path'] if V.get('brain') else '-'
    return path if path in it.DEFENSE_PATHS else None


def bout_row(meta, frames):
    """試合ごとの 1 行: 長さ、両者の立っていた時間・倒れた回数・守りを出していた時間（ボクサーだけ。剣士の守りは技の名前に出ない）。"""
    names = (meta.get('red'), meta.get('blue'))
    downs = [sum(1 for k in range(1, len(frames)) if frames[k]['f'][s]['down'] and not frames[k - 1]['f'][s]['down']) for s in (0, 1)]
    up = [sum(not f['f'][s]['down'] and f['f'][s]['con'] > 0 for f in frames) for s in (0, 1)]
    guard = [sum('def:' in f['f'][s].get('tech', '') for f in frames) for s in (0, 1)]
    dt = (frames[-1]['t'] - frames[0]['t']) / max(1, len(frames) - 1)
    return {'kind': 'bout', 'bout': f"{names[0]}-{names[1]}-{meta.get('seed')}", 'names': names, 'seconds': round(frames[-1]['t'], 2), 'up_s': [round(u * dt, 2) for u in up],
            'downs': downs, 'boxer_guard_s': [round(g * dt, 2) for g in guard]}


def blow(r, frames):
    """来る刃の向き（技の名前に頼らない）: 触れる直前の先の速度が刃の軸に沿えば 突き、そうでなければ縦と横の大きい方で 上から・下から・横から。"""
    fr = sg.with_tool(frames, r['attacker'], r['tool']); f = fr[max(0, sg.at(fr, r['contact']) - 1)]['f']; w = f[r['attacker']]['w']
    if w is None: return None
    v, u = w['tipv'], w['tip'] - w['guard']; n = np.linalg.norm(v) * np.linalg.norm(u)
    if n < 1e-6: return None
    if float(v @ u) / n > 0.8: return '突き'
    return ('上から' if v[1] < 0 else '下から') if abs(v[1]) >= np.hypot(v[0], v[2]) * 0.7 else '横から'


def flat(meta, r, frames=None, samples=None):
    """1 本の打ちを、集計に使う平らな行へ。"""
    o = r['intent']; A, V = o['attacker'], o['victim']; q = A.get('quality') or {}
    names = (meta.get('red'), meta.get('blue')); t = r['contact']
    cmd = A.get('target_reaches') or A.get('command_reaches') or {}
    layers = it.guard_layers(r, frames, samples) if frames is not None else {}
    rope = sg.rope_behind(meta, frames, r['victim'], t) if frames is not None else None
    before = lambda x: None if x is None else round(t - x, 3)
    hit, touch = r['actual']['hit'], r['actual']['touch']
    return {'bout': f"{names[0]}-{names[1]}-{meta.get('seed')}", 't': t, 'side': r['attacker'], 'attacker': names[r['attacker']], 'victim': names[r['victim']],
            'tool': r['tool'], 'tech': (r['tech'].get('attacker') or '-').split(' ')[-1],   # 振りの間に技が替わったら、当たる時の技
            'outcome': r['outcome'],
            'attack_stage': it.attack_stage(r, o)[0], 'defense_stage': it.defense_stage(r, o)[0],
            'victim_ok': not r['down']['victim'] and r['consciousness']['victim'] > 0, 'attacker_ok': not r['down']['attacker'] and r['consciousness']['attacker'] > 0,
            'aim': r['aim'][0]['part'] if r['aim'][0]['hit_t'] is not None else None, 'part': hit and hit['part'], 'speed': hit and hit['speed'], 'on_tool': hit and hit.get('on_tool'),
            'defense': defense_name(r, V), 'victim_tech': ' '.join(x for x in r['tech']['victim'].split() if not x.startswith('def:')) or None,
            'victim_con': r['consciousness']['victim'],
            'touch': touch and touch['with'], 'command_gap_m': None if not cmd or cmd['gap_m'] >= 1e8 else cmd['gap_m'],
            'peak_mps': q.get('peak_mps'), 'contact_mps': q.get('speed_at_contact_mps'), 'chest_dist_m': q.get('chest_dist_m'), 'swing_s': round(t - r['swing_start'], 3),
            'seen_s': before(V['threat_seen']), 'decided_s': before(V.get('decided_active') if V.get('decided_active') is not None else V['decided_defense']), 'need_s': V.get('need_s'),
            'blow': None if frames is None else blow(r, frames), **layers, 'broken_layer': it.broken_layer(layers) if hit and layers else None, 'rope_behind_m': None if rope is None else round(rope, 2)}


def lost_hits(strikes, data, names):
    """見張り: 体への当たりの出来事があるのに、どの行も「当たった」と読んでいない打ち。0 本でなければ読み方の誤り。"""
    lost = []
    for t0, a, t1, what, tool in strikes:
        if not any(w.startswith(('拳', '蹴り', '肘', '刃の当たり')) and ' Guard ' not in w for w in what): continue
        if not any(r['attacker'] == names[a] and r['tool'] == tool and r['part'] and t0 - 0.02 <= r['t'] <= t1 + 0.02 for r in data): lost.append((t0, a, tool))
    return lost


def survey(path):
    """1 試合を読んで 2 つのファイルを書く。返すのは (名前, 行の列, 読めなかった数 + 読み落とした数)。"""
    if not os.path.exists(path.replace('.geom.jsonl', '.defense.jsonl')):
        raise SystemExit(f"{path}: 隣に .defense.jsonl がありません（記録は --ledger と --geom を同じ場所へ。tools/swinggeom/strikes.py が両方つける）")
    meta, frames, events = sg.load(path); sg._events[:] = events
    if not frames or frames[0]['f'][0]['pose'] is None:
        print(f'注意: {os.path.basename(path)}: 古い形式の記録（頭・体の向きが無い）なので飛ばします。撮り直してください', file=sys.stderr)
        return os.path.basename(path), [], 0
    rows, details, data, failed = [], [], [], 0
    found = sg.strikes(frames, events)
    for T, a, end, what, tool in found:
        if not is_strike(what): continue
        try:
            r = sg.analyze(meta, frames, events, T, a, tool=tool, until=end)
            sg.attach_intent(r, path, frames, events)
            row = flat(meta, r, frames, frames.cache.get(path.replace('.geom.jsonl', '.defense.jsonl')))
        except Exception as ex:  # 読めなかった打ちも表に残す（直す手がかり）
            failed += 1
            rows.append(f"| {T:.2f} | {'赤' if a == 0 else '青'} | ? | ? | 読めない: {type(ex).__name__} {ex} | | | | | |"); continue
        o = r['intent']; q = o['attacker'].get('quality') or {}
        aim = r['aim'][0]; gap = row['command_gap_m']
        aim_txt = aim['part'] if aim['hit_t'] is not None else ('-' if aim['gap_m'] >= 1e8 else f"届かない {aim['gap_m']:.2f} m")
        reach_txt = '-' if gap is None else ('入る' if gap == 0 else f"届かない {gap} m")
        rows.append(f"| {r['contact']:.2f} | {'赤' if a == 0 else '青'} | {sg.noun(r)}{r['tool'] if r['tool'] != 'blade' else ''} | {row['tech']} | {r['outcome']}"
                    + (f"（{row['part']} {row['speed']:.1f} m/s）" if row['part'] else '') + f" | {aim_txt} | {reach_txt} | 山 {q.get('peak_mps', '-')} → 触れ {q.get('speed_at_contact_mps', '-')} m/s"
                    + f" | {row['attack_stage']}: {it.attack_stage(r, o)[1]} | {row['defense_stage']}: {it.defense_stage(r, o)[1]} |")
        details.append(sg.words(r)); data.append(row)
    lost = lost_hits(found, data, (meta.get('red'), meta.get('blue')))
    if lost: print(f"注意: {os.path.basename(path)}: 当たったのに読み落とした打ち {len(lost)} 本 {lost[:3]}（読み方の誤り。数を使う前に直す）", file=sys.stderr)
    base = path.replace('.geom.jsonl', '.survey')
    open(base + '.md', 'w', encoding='utf-8').write(f"# {meta.get('red')}（赤）- {meta.get('blue')}（青） 種 {meta.get('seed')} の打ち（{len(rows)} 本）\n\n" + HEAD + '\n'.join(rows) + '\n\n## 1 本ずつ\n\n' + '\n'.join(details))
    with open(base + '.jsonl', 'w', encoding='utf-8') as f:
        f.write(json.dumps(bout_row(meta, frames), ensure_ascii=False) + '\n')
        f.writelines(json.dumps(x, ensure_ascii=False) + '\n' for x in data)
    return os.path.basename(base), data, failed + len(lost)


def survey_all(paths, jobs=4):
    """何試合も読む。返すのは全部の行と、読めなかった数。"""
    out, failed = [], 0
    with concurrent.futures.ProcessPoolExecutor(max_workers=min(jobs, max(1, len(paths)))) as ex:
        for _, data, bad in ex.map(survey, paths): out += data; failed += bad
    return out, failed


if __name__ == '__main__':
    args = sys.argv[1:]
    jobs = 4
    if '--jobs' in args: k = args.index('--jobs'); jobs = int(args[k + 1]); del args[k:k + 2]
    paths = sorted(q for p in args for q in glob.glob(p))
    if not paths: raise SystemExit(__doc__)
    data, bad = survey_all(paths, jobs)
    print(f"{len(paths)} 試合、打ち {len(data)} 本、読めない {bad} 本。表は記録の隣の *.survey.md、集計は py -3 tools/swinggeom/tally.py <場所>")
