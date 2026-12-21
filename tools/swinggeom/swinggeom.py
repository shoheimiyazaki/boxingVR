"""刃の軌道の幾何で 1 本の打ちを読む（SwingGeometryLedger の記録 *.geom.jsonl から。試合は変えない）。

py -3 tools/swinggeom/swinggeom.py <x.geom.jsonl> --list                       打ちの一覧（刃が体・刃・盾に触れた所をまとめたもの）
py -3 tools/swinggeom/swinggeom.py <x.geom.jsonl> --at 7.05 --attacker 0 [--out <接頭辞>] [--pre 1.2] [--post 0.25]

出すもの: <接頭辞>.geom.json（数）・<接頭辞>.geom.md（言葉）・<接頭辞>.geom.png（エージェント用の図）。
問いと定義（どれも世界の幾何と時刻だけから。脳の状態は使わない）:
- 振りの始まり ts: 当たる前で、打ち手の切っ先の速さが --still（既定 2.5 m/s）を下回っていた最後の時。
- 狙い: 受け手の体を ts の形のまま止め、打ち手の刃が実際に通った道（触れた後は、触れる直前の速度で 0.12 s 延ばす）を通したとき、最初に入る部位。
  入らなければ「道が体に届かない」（最も近づいた部位と隙間）。止める時刻は ts のほか、当たる 0.4・0.2・0.1 s 前も出す（いつから当たる道だったか）。
- 実際: その打ちで刃が体へ当たった部位（hit）、受け手の刃・盾に触れた時刻と、刃のどこで触れたか（鍔からの割合）。
- 受けの覆い: 受け手の刃・盾を時刻 tf の形のまま止めたとき、打ち手の残りの道が、体に入る前にそれに当たるか（tf ごと）。
- そらし: 触れる前後 0.05 s の打ち手の切っ先の向きの変わり [度] と、速さの落ち [%]。
- 分け: 入った / 受けて入った（触れた後に体へ）/ 刃・盾で止めた（触れて、向きが変わるか止まり、体へ入らない）/ 触れて外れた（触れたが向きは変わらず、体が道から出た）/
  かわした（止めた体なら入る道だったが、体が動いて外れた）/ 道が外れていた（止めた体にも入らない）。
- 受け手の刃の向き: 当たる 0.2 s 前からの受け手の切っ先の動きが打ち手の体へ向かう速さ（打ち返していたか）。
"""
import json, math, sys, os
import numpy as np

PAD_BODY = 0.012   # 刃の太さの半分ほど [m]
PAD_BLADE = 0.025  # 刃どうしの近さ（両方の刃の太さ）[m]
NSEG = 14          # 刃の線分を見る点の数
SUB = 4            # 歩の間を割る数（刃が速いので）


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def load(path):
    frames, events, meta = [], [], {}
    for line in open(path, encoding='utf-8'):
        r = json.loads(line)
        if r['kind'] == 'meta':
            meta = r; continue
        t = r['t']
        for e in r.get('ev', []):
            e['t'] = t; events.append(e)
        if 'f' in r:
            fr = {'t': t, 'f': []}
            for f in r['f']:
                parts = [{'k': p['k'], 's': p['s'], 'd': p['d'], 'c': np.array(p['c']), 'R': quat(p['q']), 'h': np.array(p['h']), 'v': np.array(p['v'])} for p in f['parts']]
                w = f.get('w')
                if w:
                    w = {k: (np.array(v) if isinstance(v, list) else v) for k, v in w.items() if k != 'box'}
                sh = f.get('shield')
                if sh:
                    sh = {'c': np.array(sh['c']), 'n': np.array(sh['n']), 'r': sh['r']}
                fr['f'].append({'con': f['con'], 'down': f['down'], 'parts': parts, 'w': w, 'shield': sh})
            frames.append(fr)
    return meta, frames, events


def at(frames, t):
    return min(range(len(frames)), key=lambda i: abs(frames[i]['t'] - t))


def blade_pts(w, lo='guard'):
    a, b = w[lo], w['tip']
    return [a + (b - a) * (i / (NSEG - 1)) for i in range(NSEG)]


def in_box(p, part, pad):
    loc = part['R'].T @ (p - part['c'])
    return bool(np.all(np.abs(loc) <= part['h'] + pad))


def box_dist(p, part):
    loc = part['R'].T @ (p - part['c'])
    d = np.maximum(np.abs(loc) - part['h'], 0)
    return float(np.linalg.norm(d))


def seg_seg(p1, q1, p2, q2):
    d1, d2, r = q1 - p1, q2 - p2, p1 - p2
    a, e, f = d1 @ d1, d2 @ d2, d2 @ r
    c, b = d1 @ r, d1 @ d2
    den = a * e - b * b
    s = np.clip((b * f - c * e) / den, 0, 1) if den > 1e-12 else 0.0
    t = np.clip((b * s + f) / e, 0, 1) if e > 1e-12 else 0.0
    s = np.clip((b * t - c) / a, 0, 1) if a > 1e-12 else 0.0
    return float(np.linalg.norm((p1 + d1 * s) - (p2 + d2 * t))), float(s), float(t)


def near_disk(p, sh, pad):
    v = p - sh['c']; n = sh['n'] / np.linalg.norm(sh['n'])
    off = v @ n; rad = np.linalg.norm(v - off * n)
    return abs(off) <= 0.02 + pad and rad <= sh['r'] + pad


def path(frames, side, t0, t1, extend=0.0):
    """打ち手の刃（鍔・切っ先）の道。歩の間を SUB に割る。extend > 0 なら最後の速度で延ばす。"""
    i0, i1 = at(frames, t0), at(frames, t1)
    out = []
    for i in range(i0, i1):
        wa, wb = frames[i]['f'][side]['w'], frames[i + 1]['f'][side]['w']
        if wa is None or wb is None: continue
        for k in range(SUB):
            u = k / SUB
            out.append((frames[i]['t'] + u * (frames[i + 1]['t'] - frames[i]['t']), wa['guard'] * (1 - u) + wb['guard'] * u, wa['tip'] * (1 - u) + wb['tip'] * u))
    if extend > 0 and i1 > i0 and frames[i1]['f'][side]['w'] is not None and frames[i1 - 1]['f'][side]['w'] is not None:
        wa, wb = frames[i1 - 1]['f'][side]['w'], frames[i1]['f'][side]['w']
        dt = frames[i1]['t'] - frames[i1 - 1]['t']
        vg, vt = (wb['guard'] - wa['guard']) / dt, (wb['tip'] - wa['tip']) / dt
        for k in range(1, int(extend / dt * SUB) + 1):
            s = k * dt / SUB
            out.append((frames[i1]['t'] + s, wb['guard'] + vg * s, wb['tip'] + vt * s))
    return out


def first_body_hit(steps, parts, pad=PAD_BODY):
    """道の中で、止めた体（parts）に最初に入る (時刻, 部位, 点)。無ければ (None, 最も近い部位, 隙間)。"""
    best = (1e9, None)
    for t, g, tp in steps:
        for p in [g + (tp - g) * (i / (NSEG - 1)) for i in range(NSEG)]:
            for part in parts:
                if part['d']: continue
                if in_box(p, part, pad):
                    return t, part, p
                d = box_dist(p, part)
                if d < best[0]: best = (d, part)
    return None, best[1], best[0]


def first_guard_contact(steps, w, sh):
    """止めた受けの刃（握り〜切っ先）・盾に、道の刃が最初に触れる時刻。"""
    for t, g, tp in steps:
        if w is not None:
            d, s, u = seg_seg(g, tp, w['grip'], w['tip'])
            if d < PAD_BLADE: return t, 'blade', u
        if sh is not None:
            for p in [g + (tp - g) * (i / (NSEG - 1)) for i in range(NSEG)]:
                if near_disk(p, sh, PAD_BODY): return t, 'shield', None
    return None, None, None


def pname(part):
    if part is None: return '-'
    return part['k'] + ('' if part['s'] == '-' else f"({'左' if part['s'] == 'L' else '右'})")


def strikes(frames, events, gap=0.3):
    """打ちの一覧: 刃が相手の体・刃・盾に触れた出来事を、打ち手ごとに gap で区切る。"""
    out = []
    for e in events:
        if e['e'] == 'hit': out.append((e['t'], e['a'], 'hit ' + e['part']))
        elif e['e'] == 'touch':
            for me, other in ((e['A'], e['B']), (e['B'], e['A'])):
                if me[:1] == 'w' and other[:1] in 'wsb' and other[1:2] != me[1:2]:
                    out.append((e['t'], int(me[1]), 'touch ' + other)); break
    out.sort()
    merged = []
    for t, a, what in out:
        if merged and merged[-1][1] == a and t - merged[-1][2] < gap:
            merged[-1][3].append(what); merged[-1][2] = t
        else:
            merged.append([t, a, t, [what]])
    return merged


def contacts_of(events, a, v, t0, t1):
    """打ち手 a の刃が受け手 v の何かに触れた出来事（時刻順）: (t, 種類, 出来事)。種類は 体:<部位>・当たり:<部位>・刃・拳・盾。"""
    out = []
    for e in events:
        if not (t0 - 1e-6 <= e['t'] <= t1 + 1e-6): continue
        if e['e'] == 'hit' and e['a'] == a and e['v'] == v:
            out.append((e['t'], '当たり:' + e['part'], e))
        elif e['e'] == 'touch':
            pair = {e['A'], e['B']}
            if f'w{a}' not in pair: continue
            other = (pair - {f'w{a}'}) or {f'w{a}'}
            o = next(iter(other))
            if o == f'w{v}': out.append((e['t'], '刃', e))
            elif o == f'h{v}': out.append((e['t'], '拳', e))
            elif o == f's{v}': out.append((e['t'], '盾', e))
            elif o.startswith(f'b{v}:'): out.append((e['t'], '体:' + o.split(':')[1], e))
    out.sort(key=lambda x: x[0])
    return out


def swing_start(frames, a, anchor, pre, still, lull=0.15):
    """触れる時から戻って、その打ちの速い区間（切っ先 >= still）の始まり。触れる直前の遅い区間は lull 秒まで飛ばす（触れて減速した分）。
    触れる前 lull 秒より前に速い区間が無ければ、遅い押し込み・寄りかかりとして anchor - 0.4 を返す。返す 2 つ目はその区間の速さの山。"""
    i0, i = at(frames, anchor - pre), at(frames, anchor)
    def sp(j):
        w = frames[j]['f'][a]['w']
        return 0.0 if w is None else float(np.linalg.norm(w['tipv']))
    j = i
    while j > i0 and sp(j) < still and frames[i]['t'] - frames[j]['t'] < lull: j -= 1
    if sp(j) < still:
        k = i0 + int(np.argmax([sp(x) for x in range(i0, i + 1)])) if i > i0 else i
        return max(frames[i0]['t'], anchor - 0.4), sp(k)
    peak = sp(j)
    while j > i0 and sp(j - 1) >= still:
        j -= 1; peak = max(peak, sp(j))
    return frames[j]['t'], peak


def along(seg_a, seg_b, p):
    """点 p の、線分 a→b に沿った割合（0 = a、1 = b。範囲の外もそのまま）。"""
    d = seg_b - seg_a
    return float((p - seg_a) @ d / (d @ d + 1e-12))


def analyze(meta, frames, events, T, a, pre=1.2, post=0.25, still=2.5):
    v = 1 - a
    near = contacts_of(events, a, v, T - 0.15, T + 0.15)
    anchor = near[0][0] if near else T
    ts, peak = swing_start(frames, a, anchor, pre, still)
    seq = contacts_of(events, a, v, ts, anchor + post)
    first = seq[0] if seq else None
    t_end = first[0] if first else T
    hits = [x for x in seq if x[1].startswith('当たり:')]
    t_hit = hits[0][0] if hits else None
    guards = [x for x in seq if x[1] in ('刃', '拳', '盾')]
    t_touch = guards[0][0] if guards else None
    touches = [guards[0][2]] if guards else []
    own_hits = [e for e in events if e['e'] == 'hit' and e['a'] == v and ts - 0.02 <= e['t'] <= anchor + post]
    full = path(frames, a, ts, t_end, extend=0.12)
    # 狙い: 受け手の体をいろいろな時刻で止めて通す
    frozen = []
    for lead in [None, 0.4, 0.2, 0.1, 0.0]:
        tf = ts if lead is None else max(ts, t_end - lead)
        parts = frames[at(frames, tf)]['f'][v]['parts']
        steps = [s for s in full if s[0] >= tf - 1e-6]
        th, part, x = first_body_hit(steps, parts)
        frozen.append({'freeze': round(tf, 3), 'lead': None if lead is None else lead, 'hit_t': None if th is None else round(th, 3),
                       'part': pname(part), 'gap_m': None if th is not None else round(x, 3)})
    # 受けの覆い: 受け手の刃・盾を tf で止めたとき、体に入る前に道に当たるか
    cover = []
    tf = ts
    while tf <= t_end + 1e-6:
        fv = frames[at(frames, tf)]['f'][v]
        steps = [s for s in full if s[0] >= tf - 1e-6]
        tg, what, u = first_guard_contact(steps, fv['w'], fv['shield'])
        tb, _, _ = first_body_hit(steps, frames[at(frames, tf)]['f'][v]['parts'])
        cover.append({'freeze': round(tf, 3), 'covers': bool(tg is not None and (tb is None or tg <= tb)), 'by': what})
        tf += 0.05
    # そらし
    deflect = None
    if t_touch is not None:
        b0, b1 = frames[at(frames, t_touch - 0.05)]['f'][a]['w'], frames[at(frames, t_touch + 0.05)]['f'][a]['w']
        if b0 is not None and b1 is not None:
            v0, v1 = b0['tipv'], b1['tipv']
            ang = math.degrees(math.acos(np.clip(v0 @ v1 / (np.linalg.norm(v0) * np.linalg.norm(v1) + 1e-9), -1, 1)))
            deflect = {'angle_deg': round(ang, 1), 'speed_before': round(float(np.linalg.norm(v0)), 2), 'speed_after': round(float(np.linalg.norm(v1)), 2)}
    # 触れた所: 受け手の刃の鍔 → 切っ先の割合（負 = 柄・拳の側）と、打ち手の刃の鍔 → 切っ先の割合
    touch_at = touch_on_attacker = None
    if t_touch is not None:
        fr_t = frames[at(frames, t_touch)]; p = np.array(touches[0]['p'])
        wv_, wa_ = fr_t['f'][v]['w'], fr_t['f'][a]['w']
        if wv_ is not None: touch_at = round(along(wv_['guard'], wv_['tip'], p), 2)
        if wa_ is not None: touch_on_attacker = round(along(wa_['guard'], wa_['tip'], p), 2)
    # 当たった所: 当たった部位の箱の中の位置（-1〜1、部位の右・上・前。頭の上 = y +1）
    hit_local = None
    if hits:
        e = hits[0][2]; p = np.array(e['p'])
        fr_h = frames[at(frames, hits[0][0])]
        cands = [q for q in fr_h['f'][v]['parts'] if q['k'] == e['part']]
        if cands:
            q = min(cands, key=lambda q: box_dist(p, q) + np.linalg.norm(p - q['c']) * 1e-3)
            loc = (q['R'].T @ (p - q['c'])) / q['h']
            hit_local = [round(float(x), 2) for x in loc]
    # 受け手の切っ先は打ち手の体へ向かっていたか（当たる 0.2 s 前から）
    fa = frames[at(frames, t_end)]['f'][a]
    toward = None
    w1, w0 = frames[at(frames, t_end)]['f'][v]['w'], frames[at(frames, t_end - 0.2)]['f'][v]['w']
    if w1 is not None and w0 is not None:
        chest = next(p['c'] for p in fa['parts'] if p['k'] == 'Chest')
        d = chest - w0['tip']; d /= np.linalg.norm(d)
        toward = round(float((w1['tip'] - w0['tip']) @ d / 0.2), 2)
    # 体が道からどれだけ出たか: 狙いの部位の、ts から当たる時までの動き
    aim = frozen[0]
    moved = None
    if aim['part'] != '-':
        k = aim['part'].split('(')[0]
        side = 'L' if '左' in aim['part'] else 'R' if '右' in aim['part'] else '-'
        def find(fr): return next((p for p in fr['f'][v]['parts'] if p['k'] == k and p['s'] == side), None)
        p0, p1 = find(frames[at(frames, ts)]), find(frames[at(frames, t_end)])
        if p0 is not None and p1 is not None:
            moved = round(float(np.linalg.norm(p1['c'] - p0['c'])), 3)
    # 詰め方: 最初に触れた点で、打ち手の刃の速さと受け手の部位（体なら当たった部位、刃なら受け手の刃）の速さを、近づく向きへ分ける
    closing = None
    if first is not None:
        e = first[2]; p = np.array(e['p'])
        fr_c = frames[at(frames, max(ts, t_end - 0.02))]
        wa_ = fr_c['f'][a]['w']
        if wa_ is not None:
            u = along(wa_['guard'], wa_['tip'], p)
            g0, t0_ = wa_['guard'], wa_['tip']
            fr_p = frames[at(frames, max(ts, t_end - 0.04))]['f'][a]['w']
            dt = fr_c['t'] - frames[at(frames, max(ts, t_end - 0.04))]['t']
            vb = ((g0 + (t0_ - g0) * u) - (fr_p['guard'] + (fr_p['tip'] - fr_p['guard']) * u)) / dt if fr_p is not None and dt > 0 else wa_['tipv']
            if first[1] in ('刃', '拳', '盾'):
                wv2 = fr_c['f'][v]['w']; wv1 = frames[at(frames, max(ts, t_end - 0.04))]['f'][v]['w']
                uv = along(wv2['guard'], wv2['tip'], p) if wv2 is not None else 0
                vv = ((wv2['guard'] + (wv2['tip'] - wv2['guard']) * uv) - (wv1['guard'] + (wv1['tip'] - wv1['guard']) * uv)) / dt if wv2 is not None and wv1 is not None and dt > 0 else np.zeros(3)
            else:
                kind = first[1].split(':')[1]
                q = min((q for q in fr_c['f'][v]['parts'] if q['k'] == kind), key=lambda q: box_dist(p, q), default=None)
                vv = q['v'] if q is not None else np.zeros(3)
            rel = vb - vv; n = np.linalg.norm(rel)
            if n > 1e-6:
                d = rel / n
                closing = {'total_mps': round(float(n), 1), 'blade_mps': round(float(vb @ d), 1), 'victim_mps': round(float(-vv @ d), 1)}
    # 分け: 打ち手の刃が最初に触れた物で決める
    turned = deflect is not None and (deflect['angle_deg'] >= 30 or deflect['speed_after'] < 0.5 * deflect['speed_before'])
    if first is None:
        outcome = 'かわした（止めた体なら入る道）' if aim['hit_t'] is not None else '道が外れていた（止めた体にも入らない）'
    elif first[1].startswith('当たり:') or first[1].startswith('体:'):
        outcome = '入った' if t_hit is not None else '体に触れた（削らず）'
    elif t_hit is not None:
        outcome = f'受けて入った（{first[1]}に触れてから体へ）'
    else:
        outcome = f'{first[1]}で止めた（向きが変わった）' if turned else f'{first[1]}に触れて外れた（向きは変わらず）'
    first_cover = next((c['freeze'] for c in cover if c['covers']), None)
    return {
        'meta': {k: meta.get(k) for k in ('red', 'blue', 'seed')}, 'attacker': a, 'victim': v,
        'swing_start': round(ts, 3), 'contact': round(t_end, 3), 'outcome': outcome,
        'swing_peak_mps': round(peak, 1), 'sequence': [{'t': round(x[0] - t_end, 3), 'what': x[1]} for x in seq[:12]],
        'actual': {'hit': None if t_hit is None else {'t': round(t_hit, 3), 'part': hits[0][2]['part'], 'zone': hits[0][2]['zone'], 'speed': hits[0][2]['speed'], 'local': hit_local},
                   'touch': None if t_touch is None else {'t': round(t_touch, 3), 'with': guards[0][1],
                                                         'approach': touches[0]['approach'], 'on_victim_blade_from_guard': touch_at, 'on_attacker_blade_from_guard': touch_on_attacker},
                   'victim_own_hits': [{'t': round(e['t'] - t_end, 3), 'part': e['part']} for e in own_hits]},
        'aim': frozen, 'guard_cover': cover, 'first_cover': first_cover,
        'deflect': deflect, 'victim_tip_toward_attacker_mps': toward, 'aimed_part_moved_m': moved,
        'consciousness': {'victim': frames[at(frames, t_end - 0.02)]['f'][v]['con'], 'attacker': frames[at(frames, t_end - 0.02)]['f'][a]['con']},
        'closing': closing,
    }


def words(r):
    a = r['aim'][0]
    L = [f"## {r['meta']['red']}（赤）- {r['meta']['blue']}（青） 種 {r['meta']['seed']}: {'赤' if r['attacker'] == 0 else '青'}の打ち",
         f"- 分け: **{r['outcome']}**（振りの始まり {r['swing_start']:.2f} s → 触れる・当たる {r['contact']:.2f} s、切っ先の速さの山 {r.get('swing_peak_mps', 0):.1f} m/s）",
         f"- 狙い（受け手を振りの始まりの形で止めたとき）: " + (f"{a['part']} に {a['hit_t']:.2f} s に入る道" if a['hit_t'] is not None else f"体に届かない道（最も近い {a['part']} まで {a['gap_m']:.2f} m）")]
    for f in r['aim'][1:]:
        L.append(f"  - 当たる {f['lead']:.1f} s 前の形で止めると: " + (f"{f['part']} に入る" if f['hit_t'] is not None else f"入らない（{f['part']} まで {f['gap_m']:.2f} m）"))
    act = r['actual']
    if act['hit']:
        h = act['hit']; loc = h.get('local')
        where = ''
        if loc is not None:
            where = f"、部位の箱の中の位置 右{loc[0]:+.1f} 上{loc[1]:+.1f} 前{loc[2]:+.1f}（±1 が箱の面）"
        L.append(f"- 実際の当たり: {h['part']}（{h['zone']}）{h['t']:.2f} s、{h['speed']:.1f} m/s{where}")
    if act['touch']:
        t = act['touch']
        pos = '' if t['on_victim_blade_from_guard'] is None else f"、受け手の刃の鍔から {t['on_victim_blade_from_guard']:.0%}（負 = 柄・拳の側）"
        pa = '' if t.get('on_attacker_blade_from_guard') is None else f"、打ち手の刃の鍔から {t['on_attacker_blade_from_guard']:.0%}"
        L.append(f"- 受け手の{t['with']}に触れた: {t['t']:.2f} s、近づく速さ {t['approach']:.1f} m/s{pos}{pa}")
    if r.get('sequence'):
        L.append("- 打ち手の刃が触れた順（触れる時から s）: " + '、'.join(f"{x['t']:+.2f} {x['what']}" for x in r['sequence']))
    if r['deflect']: L.append(f"- 触れる前後の打ち手の切っ先: 向きが {r['deflect']['angle_deg']:.0f}° 変わり、速さ {r['deflect']['speed_before']:.1f} → {r['deflect']['speed_after']:.1f} m/s")
    L.append(f"- 受けの覆い（受け手の刃・盾をその時刻の形で止めたら、体より先に道に当たるか）: " + (f"{r['first_cover']:.2f} s の形から覆う" if r['first_cover'] is not None else "どの時刻の形でも覆わない"))
    if act['victim_own_hits']: L.append(f"- 受け手自身の刃も相手に当たった: " + ', '.join(f"{h['t']:+.2f} s {h['part']}" for h in act['victim_own_hits']))
    if r['victim_tip_toward_attacker_mps'] is not None: L.append(f"- 受け手の切っ先が打ち手の胸へ向かう速さ（当たる 0.2 s 前から）: {r['victim_tip_toward_attacker_mps']:+.1f} m/s")
    if r['aimed_part_moved_m'] is not None: L.append(f"- 狙われた部位が振りの間に動いた距離: {r['aimed_part_moved_m']:.2f} m")
    if r.get('closing'): c = r['closing']; L.append(f"- 触れた点で近づく速さ {c['total_mps']:.1f} m/s = 打ち手の刃 {c['blade_mps']:+.1f} + 受け手（体・刃）が寄った分 {c['victim_mps']:+.1f}")
    L.append(f"- 意識（触れる直前）: 受け手 {r['consciousness']['victim']:.2f}、打ち手 {r['consciousness']['attacker']:.2f}")
    return '\n'.join(L) + '\n'


def draw(r, frames, out):
    import matplotlib; matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    from matplotlib import cm
    plt.rcParams['font.family'] = ['Yu Gothic', 'Meiryo', 'MS Gothic', 'DejaVu Sans']
    a, v, ts, tc = r['attacker'], r['victim'], r['swing_start'], r['contact']
    f0 = frames[at(frames, ts)]
    pel = next(p['c'] for p in f0['f'][v]['parts'] if p['k'] == 'Pelvis')
    oc = next(p['c'] for p in f0['f'][a]['parts'] if p['k'] == 'Chest'); vc = next(p['c'] for p in f0['f'][v]['parts'] if p['k'] == 'Chest')
    fwd = oc - vc; fwd[1] = 0; fwd /= np.linalg.norm(fwd); up = np.array([0, 1.0, 0]); right = np.cross(up, fwd)
    B = np.stack([right, up, fwd])
    def L(p): return B @ (np.asarray(p) - pel)
    views = [('上から（右→・前↑ = 打ち手の方）', 0, 2), ('横から（前→・上↑）', 2, 1), ('打ち手の側から（右→・上↑）', 0, 1)]
    fig = plt.figure(figsize=(18, 11))
    gs = fig.add_gridspec(2, 3, height_ratios=[3, 1.4])
    edges = [(0, 1), (0, 2), (0, 4), (1, 3), (1, 5), (2, 3), (2, 6), (3, 7), (4, 5), (4, 6), (5, 7), (6, 7)]
    def box(ax, part, i, j, **kw):
        cs = [part['c'] + part['R'] @ (part['h'] * np.array([sx, sy, sz])) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        P = [L(c) for c in cs]
        for e0, e1 in edges: ax.plot([P[e0][i], P[e1][i]], [P[e0][j], P[e1][j]], **kw)
    tw = [x for x in frames if ts - 0.05 <= x['t'] <= tc + 0.15]
    for k, (title, i, j) in enumerate(views):
        ax = fig.add_subplot(gs[0, k]); ax.set_title(title, fontsize=10); ax.set_aspect('equal')
        fc = frames[at(frames, tc)]
        for p in f0['f'][v]['parts']:
            if not p['d']: box(ax, p, i, j, color='#5b8fd9', lw=0.6, ls='--', alpha=0.6)
        for p in fc['f'][v]['parts']:
            if not p['d']: box(ax, p, i, j, color='#1f4fa0', lw=1.2)
        for p in fc['f'][a]['parts']:
            if not p['d']: box(ax, p, i, j, color='#d98080', lw=0.6, alpha=0.6)
        for n, x in enumerate(tw):
            c = cm.plasma((x['t'] - ts) / max(1e-3, tc + 0.15 - ts))
            wa, wv = x['f'][a]['w'], x['f'][v]['w']
            if wa is not None:
                g, t = L(wa['guard']), L(wa['tip']); ax.plot([g[i], t[i]], [g[j], t[j]], color=c, lw=1.6, alpha=0.9)
            if wv is not None and n % 2 == 0:
                g, t = L(wv['grip']), L(wv['tip']); ax.plot([g[i], t[i]], [g[j], t[j]], color=cm.winter((x['t'] - ts) / max(1e-3, tc + 0.15 - ts)), lw=1.0, alpha=0.7)
            sh = x['f'][v]['shield']
            if sh is not None and n % 4 == 0:
                n_ = sh['n'] / np.linalg.norm(sh['n']); u = np.cross(n_, [0, 1, 0]); u = u / (np.linalg.norm(u) + 1e-9); w_ = np.cross(n_, u)
                ring = [L(sh['c'] + sh['r'] * (math.cos(q) * u + math.sin(q) * w_)) for q in np.linspace(0, 2 * math.pi, 24)]
                ax.plot([p[i] for p in ring], [p[j] for p in ring], color='green', lw=0.6, alpha=0.5)
        act = r['actual']
        if act['hit']:
            e = next((e for e in _events if e['e'] == 'hit' and abs(e['t'] - act['hit']['t']) < 1e-4 and e['a'] == a), None)
            if e: p = L(e['p']); ax.plot(p[i], p[j], 'kx', ms=12, mew=2.5)
        if act['touch']:
            e = next((e for e in _events if e['e'] == 'touch' and abs(e['t'] - act['touch']['t']) < 1e-4), None)
            if e: p = L(e['p']); ax.plot(p[i], p[j], '*', color='lime', ms=16, mec='k')
        ax.grid(alpha=0.3)
    # 時系列: 打ち手の切っ先から受け手の頭・胸までの距離、受け手の刃と打ち手の刃の距離、切っ先の速さ
    ax = fig.add_subplot(gs[1, :2])
    T, dh, dc, db, sa, sv = [], [], [], [], [], []
    for x in frames:
        if not (ts - 0.3 <= x['t'] <= tc + 0.25): continue
        wa, wv = x['f'][a]['w'], x['f'][v]['w']
        if wa is None: continue
        head = next(p for p in x['f'][v]['parts'] if p['k'] == 'Head'); chest = next(p for p in x['f'][v]['parts'] if p['k'] == 'Chest')
        T.append(x['t'] - tc); dh.append(min(box_dist(p, head) for p in blade_pts(wa))); dc.append(min(box_dist(p, chest) for p in blade_pts(wa)))
        db.append(seg_seg(wa['guard'], wa['tip'], wv['grip'], wv['tip'])[0] if wv is not None else np.nan)
        sa.append(np.linalg.norm(wa['tipv'])); sv.append(np.linalg.norm(wv['tipv']) if wv is not None else np.nan)
    ax.plot(T, dh, label='打ち手の刃 → 受け手の頭 [m]', color='crimson'); ax.plot(T, dc, label='→ 受け手の胸 [m]', color='orange')
    ax.plot(T, db, label='打ち手の刃 ↔ 受け手の刃 [m]', color='teal'); ax.axvline(0, color='k', lw=0.8); ax.axvline(ts - tc, color='gray', ls=':')
    ax.set_xlabel('当たる・触れる時から [s]（点線 = 振りの始まり）'); ax.set_ylabel('距離 [m]'); ax.grid(alpha=0.3)
    ax2 = ax.twinx(); ax2.plot(T, sa, color='purple', ls='--', lw=0.8, label='打ち手の切っ先の速さ [m/s]'); ax2.plot(T, sv, color='blue', ls='--', lw=0.8, label='受け手の切っ先の速さ [m/s]')
    ax2.set_ylabel('速さ [m/s]')
    h1, l1 = ax.get_legend_handles_labels(); h2, l2 = ax2.get_legend_handles_labels(); ax.legend(h1 + h2, l1 + l2, fontsize=8, loc='upper left')
    axt = fig.add_subplot(gs[1, 2]); axt.axis('off')
    axt.text(0, 1, words(r).replace('## ', '').replace('**', ''), va='top', fontsize=8, wrap=True)
    fig.suptitle('刃の軌道（打ち手 = 太線、色は時刻: 紫 → 黄、受け手の刃 = 青緑系、盾 = 緑の輪）  受け手の体: 実線 = 当たる時、破線 = 振りの始まり  × = 体への当たり、★ = 刃・盾に触れた所', fontsize=10)
    fig.tight_layout(); fig.savefig(out, dpi=80); plt.close(fig)


_events = []

if __name__ == '__main__':
    args = sys.argv[1:]
    meta, frames, events = load(args[0]); _events[:] = events
    if '--list' in args:
        for t0, a, t1, what in strikes(frames, events):
            print(f"{t0:7.2f}〜{t1:6.2f} s  {'赤' if a == 0 else '青'}の刃: {', '.join(dict.fromkeys(what))}")
        sys.exit(0)
    def opt(n, d=None): return args[args.index(n) + 1] if n in args else d
    T, a = float(opt('--at')), int(opt('--attacker'))
    r = analyze(meta, frames, events, T, a, float(opt('--pre', 1.2)), float(opt('--post', 0.25)))
    out = opt('--out', os.path.splitext(args[0])[0] + f'.{T:.2f}')
    json.dump(r, open(out + '.geom.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(out + '.geom.md', 'w', encoding='utf-8').write(words(r))
    draw(r, frames, out + '.geom.png')
    print(words(r)); print(out + '.geom.png')
