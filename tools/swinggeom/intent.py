"""脳 → 命令 → 体 → 結果 を、攻め手・受け手の両方について 1 本の打ちでつなぐ（swinggeom の記録 + 守りの台帳 DefenseLedger）。

swinggeom.analyze の結果 r に 'intent' を足す。どの段で外れたかを数で切り分ける:
- 脳: 台帳の経路（技・受けの枠・外し・構え）と技の名前の区間。
- 命令: 台帳の命令の刃（握り・切っ先、頭から見た位置）を世界へ戻した線分。
- 体: 記録の実際の刃。命令とのずれ（平均・最大）と、命令を何秒遅れて追っているか（遅れ）。
- 結果: swinggeom の分け。
攻め手: 命令の刃がその時の受け手の体に触れる道だったか（命令の道が外れていたのか、体が命令どおりに行かなかったのか）、間合い・速さの山・減速・自分の体への接触。
受け手: 打ちが体へ向かうと見えた時（今までの動きから foresee.MODEL で 0.25 s 先まで延ばすと体に入る）・守りを決めた時・命令の刃 / 構えの目標が道をふさいだ時・実際の刃がふさいだ時。
刃どうしで触れた打ち: 交わる角・触れた点が受け手の刃を滑った向き・受け手の刃が押し込まれた距離。
"""
import json, math
import numpy as np
import foresee
import swinggeom as sg

DEFENSE_PATHS = ('受けの枠', '外し', '構え')


def load_ledger(path):
    samples = {0: [], 1: []}
    for line in open(path, encoding='utf-8'):
        r = json.loads(line)
        if r.get('kind') == 'sample':
            samples[r['side']].append(r)
    return samples


def to_world(hv, pose):
    head, yaw, reach = pose
    x, y, z = -hv[0] * reach, hv[1] * reach, hv[2] * reach
    c, s = math.cos(yaw), math.sin(yaw)
    return head + np.array([x * c + z * s, y, -x * s + z * c])


def series(samples, side, poses, t0, t1, gk, tk):
    out = []
    for s in samples[side]:
        if not (t0 - 1e-6 <= s['t'] <= t1 + 1e-6) or s.get(gk) is None or s.get(tk) is None: continue
        pose = poses.get(round(s['t'], 4))
        if pose is None or pose[side] is None: continue
        out.append((s['t'], to_world(s[gk], pose[side]), to_world(s[tk], pose[side])))
    return out


def segments(samples, side, t0, t1):
    segs = []
    for s in samples[side]:
        if not (t0 - 1e-6 <= s['t'] <= t1 + 1e-6): continue
        key = (s.get('path', '-'), s.get('technique') or s.get('tech') or '')
        if segs and segs[-1][0] == key: segs[-1][2] = s['t']
        else: segs.append([key, s['t'], s['t']])
    return [{'path': k[0], 'tech': k[1], 'from': round(a, 3), 'to': round(b, 3)} for k, a, b in segs]


def tracking(frames, side, cmd, t0, t1):
    """実際の切っ先と命令の切っ先のずれ [m]（平均・最大）と、命令を何秒遅れて追っているか（ずれが最小になる遅れ 0〜0.3 s）。"""
    def actual_tip(t):
        w = frames[sg.at(frames, t)]['f'][side]['w']
        return None if w is None else w['tip']
    errs = [np.linalg.norm(actual_tip(t) - ct) for t, _, ct in cmd if t0 <= t <= t1 and actual_tip(t) is not None]
    if not errs: return None
    best = (1e9, 0.0)
    for k in range(0, 31):
        d = k / 60
        e = [np.linalg.norm(actual_tip(t + d) - ct) for t, _, ct in cmd if t0 <= t <= t1 and actual_tip(t + d) is not None]
        if e and np.mean(e) < best[0]: best = (float(np.mean(e)), d)
    return {'mean_m': round(float(np.mean(errs)), 2), 'max_m': round(float(np.max(errs)), 2), 'lag_s': round(best[1], 3), 'mean_at_lag_m': round(best[0], 2),
            'lag_at_edge': best[1] >= 30 / 60 - 1e-9}


def command_reaches(frames, cmd, a, v):
    """命令の刃が、その時の受け手の体に入っていたか（最初の時刻と部位）と、命令の刃と体の最も近い距離。"""
    best = (1e9, None, None)
    for step in cmd:
        th, part, gap = sg.first_body_hit([step], frames[sg.at(frames, step[0])]['f'][v]['parts'])
        if th is not None: return {'t': round(th, 3), 'part': sg.pname(part), 'gap_m': 0.0}
        if gap < best[0]: best = (gap, part, step[0])
    return {'t': None, 'part': sg.pname(best[1]), 'gap_m': round(best[0], 3), 'closest_t': None if best[2] is None else round(best[2], 3)}


def cover_run(times_ok):
    """(t, ok) の列で、最後まで続く ok の区間の始まり（無ければ None）。"""
    start = None
    for t, ok in times_ok:
        if ok and start is None: start = t
        elif not ok: start = None
    return start


def threat_seen(frames, a, v, ts, t_end):
    """各歩で打つ物を今までの動きだけから HORIZON 秒先まで延ばし（foresee.MODEL）、その時の受け手の体に入るか。最後まで続く区間の始まり。"""
    res = []
    for i in range(max(2, sg.at(frames, ts)), sg.at(frames, t_end) + 1):
        ws = [frames[j]['f'][a]['w'] for j in (i - 2, i - 1, i)]
        if any(w is None for w in ws): res.append((frames[i]['t'], False)); continue
        steps = foresee.predict(foresee.MODEL, ws, frames[i]['t'] - frames[i - 1]['t'])
        res.append((frames[i]['t'], sg.first_body_hit(steps, frames[i]['f'][v]['parts'])[0] is not None))
    return cover_run(res)


def blade_on_blade(frames, events, r, a, v):
    """刃どうしで触れた所の力学: 交わる角（打ち手の切っ先の動きと受け手の刃の軸）、触れた点が受け手の刃をどちらへ滑ったか、受け手の刃が頭へ押し込まれた距離。"""
    t = r['actual']['touch']['t'] if r['actual']['touch'] else None
    if t is None: return None
    f0, f1 = frames[sg.at(frames, t - 1 / 60)], frames[sg.at(frames, t + 0.05)]
    wa0, wv0, wv1, wa1 = f0['f'][a]['w'], f0['f'][v]['w'], f1['f'][v]['w'], f1['f'][a]['w']
    if None in (wa0, wv0, wv1, wa1): return None
    axis_v = wv0['tip'] - wv0['guard']; axis_v /= np.linalg.norm(axis_v)
    vel = wa0['tipv']; sp = np.linalg.norm(vel)
    cross = math.degrees(math.acos(min(1.0, abs(float(vel @ axis_v)) / (sp + 1e-9))))
    axis_a = wa0['tip'] - wa0['guard']; axis_a /= np.linalg.norm(axis_a)
    blades = math.degrees(math.acos(min(1.0, abs(float(axis_a @ axis_v)))))
    # 触れた点（打ち手の刃と受け手の刃の最も近い所）の、受け手の刃に沿った割合の変わり
    _, _, u0 = sg.seg_seg(wa0['guard'], wa0['tip'], wv0['guard'], wv0['tip'])
    _, _, u1 = sg.seg_seg(wa1['guard'], wa1['tip'], wv1['guard'], wv1['tip'])
    p0 = wv0['guard'] + (wv0['tip'] - wv0['guard']) * u0
    p1 = wv1['guard'] + (wv1['tip'] - wv1['guard']) * u0
    head0 = next(p['c'] for p in f0['f'][v]['parts'] if p['k'] == 'Head')
    push = float(np.linalg.norm(p0 - head0) - np.linalg.norm(p1 - head0))
    return {'cross_deg': round(cross, 0), 'blades_deg': round(blades, 0), 'slide_from_guard': [round(u0, 2), round(u1, 2)],
            'pushed_toward_head_m': round(push, 3), 'victim_contact_dist_to_head_m': round(float(np.linalg.norm(p0 - head0)), 2)}


def attack_quality(frames, events, r, a, v):
    ts, t_end = r['swing_start'], r['contact']
    sp = []
    for i in range(sg.at(frames, ts), sg.at(frames, t_end) + 1):
        w = frames[i]['f'][a]['w']
        if w is not None: sp.append((frames[i]['t'], float(np.linalg.norm(w['tipv']))))
    if not sp: return None
    tp, peak = max(sp, key=lambda x: x[1])
    end_speed = sp[-1][1]
    # 届き: 振りの始まりの打ち手の切っ先から、受け手の頭・胸の箱まで
    f0 = frames[sg.at(frames, ts)]
    wa = f0['f'][a]['w']
    head = next(p for p in f0['f'][v]['parts'] if p['k'] == 'Head'); chest = next(p for p in f0['f'][v]['parts'] if p['k'] == 'Chest')
    start_gap = None if wa is None else round(min(min(sg.box_dist(p, head), sg.box_dist(p, chest)) for p in sg.blade_pts(wa)), 2)
    # 打ち手の体と受け手の体（胸）の水平の距離
    ca = next(p['c'] for p in f0['f'][a]['parts'] if p['k'] == 'Chest')
    chest_dist = round(float(np.hypot(*(ca - chest['c'])[[0, 2]])), 2)
    # 道の長さ（切っ先）
    tips = [frames[i]['f'][a]['w']['tip'] for i in range(sg.at(frames, ts), sg.at(frames, t_end) + 1) if frames[i]['f'][a]['w'] is not None]
    length = float(sum(np.linalg.norm(tips[k + 1] - tips[k]) for k in range(len(tips) - 1)))
    st = {}
    for e in events:
        if e['e'] == 'touch' and ts - 0.3 <= e['t'] <= t_end + 0.05 and f'w{a}' in (e['A'], e['B']) and any(x.startswith(f'b{a}:') for x in (e['A'], e['B'])):
            part = (e['B'] if e['A'] == f'w{a}' else e['A']).split(':')[1]
            x = st.setdefault(part, [e['t'], e['t'], 0, 0.0])
            x[1] = e['t']; x[2] += e['rmA'] + e['rmB']; x[3] = max(x[3], e['approach'])
    selfs = [f"{k} {v[0] - t_end:+.2f}〜{v[1] - t_end:+.2f} s（近づく速さ最大 {v[3]:.1f} m/s、削った {v[2]} セル）" for k, v in st.items()]
    if r['actual']['hit'] is not None:
        end_speed = max(end_speed, float(r['actual']['hit']['speed']))  # 当たった点の速さ（脛・拳頭など、打つ先の中心でない所で当たる）
        peak = max(peak, end_speed)
    return {'peak_mps': round(peak, 1), 'peak_before_contact_s': round(t_end - tp, 3), 'speed_at_contact_mps': round(end_speed, 1),
            'kept_speed': round(end_speed / (peak + 1e-9), 2), 'start_gap_m': start_gap, 'chest_dist_m': chest_dist,
            'tip_path_m': round(length, 2), 'self_touch': selfs}


def geom_tech(frames, side, t0, t1):
    """記録の技の名前（どのボットでも）の区間。"""
    segs = []
    for fr in frames:
        if not (t0 <= fr['t'] <= t1): continue
        k = fr['f'][side].get('tech', '') or '-'
        if segs and segs[-1][0] == k: segs[-1][2] = fr['t']
        else: segs.append([k, fr['t'], fr['t']])
    return [{'tech': k, 'from': round(a, 3), 'to': round(b, 3)} for k, a, b in segs]


def hand_point(f, hand, tool):
    """命令の手の目標と比べる実際の手の位置: はめた物の手首、無ければ（武器を握る手）刃の握り。"""
    h = f['hands'].get(hand)
    if h is not None: return h['grip']
    if f['w'] is not None and 'grip' in f['w']: return f['w']['grip']
    return None


def hand_tracking(frames, side, hand, t0, t1):
    """入力の契約（FighterCommand）の手の目標と実際の手のずれ [m] と、目標を何秒遅れて追うか。どの入力元でも同じ。"""
    idx = [i for i in range(sg.at(frames, t0), sg.at(frames, t1) + 1) if frames[i]['f'][side].get('cmd') is not None]
    if not idx: return None
    def err(i, k):
        j = min(len(frames) - 1, i + k)
        p = hand_point(frames[j]['f'][side], hand, None)
        return None if p is None else float(np.linalg.norm(p - frames[i]['f'][side]['cmd'][hand]))
    e0 = [x for x in (err(i, 0) for i in idx) if x is not None]
    if not e0: return None
    best = (1e9, 0)
    for k in range(0, 31):
        e = [x for x in (err(i, k) for i in idx) if x is not None]
        if e and np.mean(e) < best[0]: best = (float(np.mean(e)), k)
    dt = frames[1]['t'] - frames[0]['t']
    return {'hand': hand, 'mean_m': round(float(np.mean(e0)), 2), 'max_m': round(float(np.max(e0)), 2), 'lag_s': round(best[1] * dt, 3), 'mean_at_lag_m': round(best[0], 2),
            'lag_at_edge': best[1] >= 30}


def follow_lag(frames, side):
    """命令が手に出るまでの遅れ [s]: この試合を通して、手の目標と実際の手が最もよく合う遅れ（剣士で 0.03〜0.05 s）。"""
    if ('lag', side) not in frames.cache:
        w = next((f['f'][side]['w'] for f in frames if f['f'][side]['w'] is not None), None)
        ht = hand_tracking(frames, side, w['hand'], frames[0]['t'], frames[-1]['t']) if w and w.get('hand') in ('L', 'R') else None
        frames.cache[('lag', side)] = ht['lag_s'] if ht and not ht['lag_at_edge'] else 0.0
    return frames.cache[('lag', side)]


def target_reaches(frames, a, v, hand, t0, t1):
    """打ち手の手の目標（命令）が、その時の受け手の体に入っていたか（拳の打ちで命令が体まで届く道だったか）。"""
    best = (1e9, None)
    for i in range(sg.at(frames, t0), sg.at(frames, t1) + 1):
        c = frames[i]['f'][a].get('cmd')
        h = frames[i]['f'][a]['hands'].get(hand)
        if c is None: continue
        # 命令は手（手首）の目標。打つ所（拳頭・グローブの前）は手首から、はめた物の長さだけ前にある
        pad = 0.02 + (float(np.linalg.norm(h['tip'] - h['grip'])) if h is not None else 0.0)
        for part in frames[i]['f'][v]['parts']:
            if part['d']: continue
            d = sg.box_dist(c[hand], part)
            if d <= pad: return {'t': round(frames[i]['t'], 3), 'part': sg.pname(part), 'gap_m': 0.0}
            if d - pad < best[0]: best = (d - pad, part)
    return {'t': None, 'part': sg.pname(best[1]), 'gap_m': round(best[0], 3)}


def analyze(r, frames, events, samples, poses):
    a, v = r['attacker'], r['victim']
    ts, t_end = r['swing_start'], r['contact']
    out = {}
    for role, side in (('attacker', a), ('victim', v)):
        cmd = series(samples, side, poses, ts - 0.3, t_end + 0.05, 'cmdGrip', 'cmdTip')
        out[role] = {'brain': segments(samples, side, ts - 0.5, t_end + 0.05), 'tracking': tracking(frames, side, cmd, ts, t_end)}
    # 入力の契約（どの入力元でも）の手の目標と体
    tool = r.get('tool', 'blade')
    def hand_of(side, is_attacker):
        if is_attacker and tool in ('L', 'R'): return tool
        w = frames[sg.at(frames, t_end)]['f'][side]['w']
        return (w or {}).get('hand') if isinstance((w or {}).get('hand'), str) else None
    for role, side in (('attacker', a), ('victim', v)):
        out[role]['tech_geom'] = geom_tech(frames, side, ts - 0.5, t_end + 0.05)
        hk = hand_of(side, role == 'attacker')
        out[role]['hand_tracking'] = hand_tracking(frames, side, hk, ts, t_end) if hk in ('L', 'R') else None
    if tool in ('L', 'R'):
        out['attacker']['target_reaches'] = target_reaches(frames, a, v, tool, ts, t_end)
    cmd_a = series(samples, a, poses, ts, t_end, 'cmdGrip', 'cmdTip')
    out['attacker']['command_reaches'] = command_reaches(frames, cmd_a, a, v) if cmd_a else None
    out['attacker']['command_trail'] = [[round(t, 3), g.round(3).tolist(), tp.round(3).tolist()] for t, g, tp in cmd_a]
    out['attacker']['quality'] = attack_quality(frames, events, r, a, v)
    # 受け手: 見えた・決めた・命令 / 目標 / 実際がふさいだ
    full = sg.path(frames, a, ts, t_end, extend=0.12)
    def covers(t, g, tp):
        steps = [s for s in full if s[0] >= t - 1e-6]
        tg, _, _ = sg.first_guard_contact(steps, {'grip': g, 'tip': tp}, None)
        tb, _, _ = sg.first_body_hit(steps, frames[sg.at(frames, t)]['f'][v]['parts'])
        return tg is not None and (tb is None or tg <= tb)
    cmd_v = series(samples, v, poses, ts, t_end, 'cmdGrip', 'cmdTip')
    guard_v = series(samples, v, poses, ts, t_end, 'guardGrip', 'guardTip')
    act = []
    for i in range(sg.at(frames, ts), sg.at(frames, t_end) + 1):
        fv = frames[i]['f'][v]
        if not sg.guard_segments(fv) and fv['shield'] is None: act.append((frames[i]['t'], False)); continue
        steps = [s for s in full if s[0] >= frames[i]['t'] - 1e-6]
        tg, _, _ = sg.first_guard_contact(steps, sg.guard_segments(fv), fv['shield'])
        tb, _, _ = sg.first_body_hit(steps, fv['parts'])
        act.append((frames[i]['t'], tg is not None and (tb is None or tg <= tb)))
    def last_run(paths):
        start = None
        for s_ in samples[v]:
            if ts - 0.5 <= s_['t'] <= t_end:
                if s_.get('path') in paths: start = start if start is not None else s_['t']
                else: start = None
        return start
    decided = last_run(DEFENSE_PATHS)
    active = last_run(('受けの枠', '外し'))
    if decided is None and not any(s_.get('path', '-') != '-' for s_ in samples[v] if ts - 0.5 <= s_['t'] <= t_end):
        # 剣士でないボット（ボクサー…）: 記録の技の名前の守り（def:Block・Duck・Weave・Slip…）を同じ意味で使う
        start = None
        for fr in frames:
            if not (ts - 0.5 <= fr['t'] <= t_end): continue
            if 'def:' in fr['f'][v].get('tech', ''): start = start if start is not None else fr['t']
            else: start = None
        decided = active = start
    # 要る時間: 決めた時の実際の切っ先から命令の切っ先までの距離を、この試合で受け手の切っ先が出した一番の速さで割る
    if ('vmax', v) not in frames.cache:
        frames.cache[('vmax', v)] = max((float(np.linalg.norm(f['f'][v]['w']['tipv'])) for f in frames if f['f'][v]['w'] is not None), default=0.0)
    vmax = frames.cache[('vmax', v)]
    need = None
    t_dec = active if active is not None else decided
    if t_dec is not None and vmax > 0:
        cs = [c for c in series(samples, v, poses, t_dec - 0.02, t_dec + 0.02, 'cmdGrip', 'cmdTip')]
        wv = frames[sg.at(frames, t_dec)]['f'][v]['w']
        if cs and wv is not None:
            need = float(np.linalg.norm(wv['tip'] - cs[0][2])) / vmax + follow_lag(frames, v)
    seen = threat_seen(frames, a, v, ts, t_end)
    out['victim'].update({
        'threat_seen': None if seen is None else round(seen, 3),
        'decided_defense': None if decided is None else round(decided, 3),
        'decided_active': None if active is None else round(active, 3),
        'need_s': None if need is None else round(need, 3), 'victim_tip_max_mps': round(vmax, 1),
        'command_covers': cover_run([(t, covers(t, g, tp)) for t, g, tp in cmd_v]),
        'guard_target_covers': cover_run([(t, covers(t, g, tp)) for t, g, tp in guard_v]),
        'actual_covers': cover_run(act),
    })
    for k in ('command_covers', 'guard_target_covers', 'actual_covers'):
        if out['victim'][k] is not None: out['victim'][k] = round(out['victim'][k], 3)
    out['blade_on_blade'] = blade_on_blade(frames, events, r, a, v) if r['actual']['touch'] and r['actual']['touch']['with'] in ('刃', '拳') else None
    out['diagnosis'] = diagnose(r, out)
    return out


def rel(x, t_end):
    return '-' if x is None else f"{x - t_end:+.2f} s"


def guard_layers(r, frames, samples):
    """守りの 1 本を層に分けて測る（刃を持つ受け手・刃の打ちだけ。無ければ {}）:
    読み（当たる 0.1〜0.3 s 前に信じていた線と着く時刻の誤差）→ 命令（命令の刀と、この先実際に通る相手の刃の道の離れ）→ 体（実際の刀と道の離れ）→ 接触（触れた所と体の離れ・自分の刀のどこか）。
    武器を握っていない歩・拳の脅威（長さ 0 の線）・前の歩から残った読みは数えない。"""
    a, v, t_end = r['attacker'], r['victim'], r['contact']
    end = sg.at(frames, t_end); fv = frames[end]['f'][v]
    if r.get('tool') != 'blade' or fv['w'] is None: return {}
    S = {sg.at(frames, s['t']): s for s in samples[v] if t_end - 0.35 <= s['t'] <= t_end + 1e-6}
    out = {}; reads = []
    for i, s in S.items():
        left = t_end - s['t']
        if 'threatTip' in s and 0.1 <= left <= 0.3 and frames[i]['f'][v]['w'] is not None:
            g, tp = np.array(s['threatGrip']), np.array(s['threatTip']); w = frames[end]['f'][a]['w']
            if np.linalg.norm(tp - g) > 0.1 and w is not None: reads.append((sg.seg_seg(g, tp, w['guard'], w['tip'])[0], s['threatIn'] - left))
    if reads: out['read_gap_m'], out['read_time_s'] = (round(float(np.median([x[k] for x in reads])), 2) for k in (0, 1))
    i0 = sg.at(frames, t_end - 0.1); s = S.get(i0)
    W = [frames[j]['f'][a]['w'] for j in range(i0, end + 1)]; O = [frames[j]['f'][v]['w'] for j in range(i0, end + 1)]
    if None not in W and s is not None and 'cmdTip' in s and frames[i0]['f'][v].get('pose'):
        pose = frames[i0]['f'][v]['pose']; g, tp = to_world(s['cmdGrip'], pose), to_world(s['cmdTip'], pose)
        out['command_off_m'] = round(min(sg.seg_seg(g, tp, w['guard'], w['tip'])[0] for w in W), 2)
    if None not in W and None not in O: out['blade_off_m'] = round(min(sg.seg_seg(o['grip'], o['tip'], w['guard'], w['tip'])[0] for w, o in zip(W, O)), 2)
    tch = r['actual']['touch']
    if tch and tch['with'] == '刃' and tch.get('p'):
        P = np.array(tch['p']); out['touch_on_own_blade'] = tch['on_victim_blade_from_guard']
        out['touch_from_body_m'] = round(min(sg.box_dist(P, q) for q in frames[sg.at(frames, tch['t'])]['f'][v]['parts'] if q['k'] in ('Head', 'Chest', 'Abdomen') and not q['d']), 2)
    return out


# 層の区切り: 2 本の刃の幅と、刃を立てた時に受けられる幅（約 6 cm）
MEETS = 0.06


def broken_layer(g):
    """入った打ちの、最初に外れた層。測れなければ None。"""
    if g.get('blade_off_m') is not None and g['blade_off_m'] <= MEETS: return '止め切れない（刀は道にあった）'
    if g.get('command_off_m') is None: return None
    if g['command_off_m'] <= MEETS: return '体が遅れた（命令は道にあった）'
    if g.get('read_gap_m') is None: return '読めていない'
    return '読みが外れた' if g['read_gap_m'] > 2 * MEETS or abs(g['read_time_s']) > 0.1 else '置き所（読みは合っていた）'


def attack_stage(r, o):
    """攻めがどの段で決まったか (名前, 言葉)。名前は集計の区分。"""
    out, A = r['outcome'], o['attacker']
    q = A.get('quality') or {}
    speed = f"速さの山 {q.get('peak_mps', '-')} m/s のうち {q['kept_speed']:.0%} で当てた" if q.get('kept_speed') is not None else ''
    if r['actual']['hit'] is not None:
        return ('入った', '入った（' + speed + '）')
    if out.startswith('押し当て'):
        return ('振れていない', '振らずに押し当てただけ')
    cmd = A.get('target_reaches') or A.get('command_reaches')
    short = f"。命令も体まで {cmd['gap_m']} m 足りない" if cmd and cmd['t'] is None and cmd['gap_m'] < 1e8 else ''
    if 'で止めた' in out or '触れて外れた' in out:
        return ('受けられた', out + short)
    if out.startswith('かわした'):
        return ('かわされた', f"振りの始まりの体には入る道だったが、相手が {r.get('aimed_part_moved_m') or 0:.2f} m 動いた" + short)
    if out.startswith('体に触れた'):
        return ('削れない当たり', '体に触れたが削れない（' + speed + '）' + short)
    if cmd is None:
        return ('道が外れた（命令は不明）', '実際の道が体に入らない（脚の命令は記録に無い）')
    if short:
        return ('命令が届かない', f"命令の目標が体（{cmd['part']}）まで {cmd['gap_m']} m 足りない（技の経路・間合いの段）")
    return ('体が命令どおり行かない', f"命令は体（{cmd['part']}）に入る道だったが、実際の道が外れた（体の追従・経路の速さの段）")


def defense_stage(r, o):
    """受けがどの段で決まったか (名前, 言葉)。入らなかった打ちは分けのまま。"""
    t_end, V = r['contact'], o['victim']
    if r['actual']['hit'] is None:
        out, moved = r['outcome'], r.get('aimed_part_moved_m')
        name = ('受けた' if 'で止めた' in out or '触れて外れた' in out else 'かわした' if out.startswith('かわした')
                else '相手が外した' if out.startswith('道が外れ') else '触れただけ')
        return (name, f"入らなかった: {out}" + (f"（狙われた部位は振りの間に {moved:.2f} m 動いた）" if moved is not None else ''))
    if r.get('victim_lost_weapon'):
        return ('武器を失っていた', '武器を落とした後に打たれた（守りの刃が無い）')
    t_dec = V.get('decided_active') if V.get('decided_active') is not None else V['decided_defense']
    if V['actual_covers'] is not None:
        return ('ふさいだが入った', f"刃・盾・手の物は {rel(V['actual_covers'], t_end)} から道をふさいでいたが入った")
    if t_dec is not None and V.get('need_s') is not None and t_end - t_dec < V['need_s']:
        return ('決めるのが遅い', '決めた時には、最速で動かしても間に合わない' + (f"。体へ向かうと見えたのは {rel(V['threat_seen'], t_end)}" if V['threat_seen'] is not None else ''))
    if V['command_covers'] is not None:
        return ('体が届かない', '命令はふさいでいたが、体（刃）が届かなかった')
    if V['guard_target_covers'] is not None:
        return ('命令が別', '構えの目標はふさぐ形だったが、命令がそこへ向いていなかった（技など別の命令を出していた）')
    if V['decided_defense'] is not None:
        return ('置き所', '守りを決めたが、命令も目標も道をふさがない置き所だった')
    if V['threat_seen'] is not None:
        return ('決めていない', f"体へ向かうと {rel(V['threat_seen'], t_end)} から見えていたが、守りを決めていない")
    return ('見えない', '当たるまで、動きの続きからは体へ入ると見えなかった（振り出しが急・受け手が寄った）')


def diagnose(r, o):
    """どの段で外れたかを言葉に（数の比べだけ。閾値は表示の区切りで、判定には使わない量を並べる）。"""
    t_end = r['contact']; A, V = o['attacker'], o['victim']
    lines = []
    q = A.get('quality'); cr = A.get('command_reaches')
    if q:
        lines.append(f"攻め: 振りの始まりで切っ先から頭・胸まで {q['start_gap_m']} m（胸どうし {q['chest_dist_m']} m）、切っ先の速さの山 {q['peak_mps']} m/s が触れる {q['peak_before_contact_s']:.2f} s 前、触れた時 {q['speed_at_contact_mps']} m/s（山の {q['kept_speed']:.0%}）、切っ先の道 {q['tip_path_m']} m"
                     + (f"、自分の体に触れた: {', '.join(q['self_touch'])}" if q['self_touch'] else ''))
    if cr:
        if cr['t'] is not None:
            lines.append(f"攻めの命令の刃はその時の受け手の体（{cr['part']}）に {rel(cr['t'], t_end)} に入る道だった")
        else:
            lines.append(f"攻めの命令の刃は受け手の体に入らない道だった（最も近い {cr['part']} まで {cr['gap_m']} m）→ 外れたのは命令（技の経路・狙い）の段")
    if A.get('target_reaches'):
        tr = A['target_reaches']
        lines.append(f"攻めの手の目標（命令）はその時の受け手の体（{tr['part']}）に {rel(tr['t'], t_end)} に入っていた" if tr['t'] is not None else f"攻めの手の目標（命令）は受け手の体に届かない（最も近い {tr['part']} まで {tr['gap_m']} m）→ 外れたのは命令（技の経路・間合い）の段")
    for role, name in (('attacker', '攻め'), ('victim', '受け')):
        ht = o[role].get('hand_tracking')
        if ht: lines.append(f"{name}の手（{'左' if ht['hand'] == 'L' else '右'}）は命令の目標を" + (f" 探した 0.5 s の遅れでも追えていない（命令の道と体の道の形が違う）" if ht.get('lag_at_edge') else f" {ht['lag_s']:.2f} s 遅れて追い") + f"、ずれ平均 {ht['mean_m']} m（最も合う遅れで {ht['mean_at_lag_m']} m）、最大 {ht['max_m']} m")
    if A.get('tracking'):
        tr = A['tracking']; lines.append(f"攻めの体は命令の刃を" + (" 探した 0.5 s の遅れでも追えていない（命令の道と体の道の形が違う）" if tr.get('lag_at_edge') else f" {tr['lag_s']:.2f} s 遅れて追い") + f"、切っ先のずれ平均 {tr['mean_m']} m（最も合う遅れで {tr['mean_at_lag_m']} m）、最大 {tr['max_m']} m")
    lines.append("受け: 見えた（今の動きの続きで 0.25 s 先に体へ入る）" + rel(V['threat_seen'], t_end) + "、守り（構え・受け・外し）に入った " + rel(V['decided_defense'], t_end) + "、受け・外しを決めた " + rel(V.get('decided_active'), t_end)
                 + "、命令の刃がふさいだ " + rel(V['command_covers'], t_end) + "、構えの目標がふさいだ " + rel(V['guard_target_covers'], t_end)
                 + "、実際の刃・盾がふさいだ " + rel(V['actual_covers'], t_end))
    if V.get('tracking'):
        tr = V['tracking']; lines.append(f"受けの体は命令を {tr['lag_s']:.2f} s 遅れて追い、切っ先のずれ平均 {tr['mean_m']} m、最大 {tr['max_m']} m")
    t_dec = V.get('decided_active') if V.get('decided_active') is not None else V['decided_defense']
    if V.get('need_s') is not None:
        lines.append(f"受けの刃を命令の所へ運ぶのに要る時間 {V['need_s']:.2f} s（この試合の受けの切っ先の最速 {V['victim_tip_max_mps']} m/s + 命令が手に出るまでの遅れ）、決めてから当たるまで {t_end - t_dec:.2f} s")
    lines.append('→ 攻め: ' + attack_stage(r, o)[1])
    lines.append('→ 受け: ' + defense_stage(r, o)[1])
    b = o.get('blade_on_blade')
    if b:
        lines.append(f"刃どうし: 打ちの動きと受けの刃の軸の角 {b['cross_deg']:.0f}°（90° = 真横から受けた）、刃と刃の角 {b['blades_deg']:.0f}°、触れた点は受けの刃の {b['slide_from_guard'][0]:.0%} → {b['slide_from_guard'][1]:.0%}（0.05 s 後、0 = 鍔）、受けの刃が頭へ押し込まれた {b['pushed_toward_head_m']:+.3f} m（触れた所は頭から {b['victim_contact_dist_to_head_m']} m）")
    return lines


def brain_text(o):
    out = []
    for role, name in (('attacker', '攻め手'), ('victim', '受け手')):
        segs = [x for x in o[role]['brain'] if x['path'] != '-']
        if segs:
            out.append(f"{name}の脳: " + ' → '.join(f"{s['path']}{('(' + s['tech'] + ')') if s['tech'] else ''} {s['from']:.2f}〜{s['to']:.2f}" for s in segs[-6:]))
        else:
            tg = o[role].get('tech_geom') or []
            out.append(f"{name}の技: " + ' → '.join(f"{s['tech']} {s['from']:.2f}〜{s['to']:.2f}" for s in tg[-6:]))
    return out
