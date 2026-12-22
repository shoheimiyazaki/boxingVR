"""刃の軌道の幾何で 1 本の打ちを読む（SwingGeometryLedger の記録 *.geom.jsonl から。試合は変えない）。

py -3 tools/swinggeom/swinggeom.py <x.geom.jsonl> --list                       打ちの一覧（刃が体・刃・盾に触れた所をまとめたもの）
py -3 tools/swinggeom/swinggeom.py <x.geom.jsonl> --at 7.05 --attacker 0 [--out <接頭辞>] [--pre 1.2] [--post 0.25]

出すもの: <接頭辞>.geom.json（数）・<接頭辞>.geom.md（言葉）・<接頭辞>.geom.png（エージェント用の図）。
問いと定義（どれも世界の幾何と時刻だけから。脳の状態は使わない）:
- 振りの始まり ts: 当たる前で、打ち手の切っ先の速さが STILL（体の大きさの速さの物差し √(g × 腕の長さ) の倍数、基準の体で約 2.4 m/s）を下回っていた最後の時。
- 狙い: 受け手の体を ts の形のまま止め、打ち手の刃が実際に通った道（触れた後は、触れる直前の速度で 0.12 s 延ばす）を通したとき、最初に入る部位。
  入らなければ「道が体に届かない」（最も近づいた部位と隙間）。止める時刻は ts のほか、当たる 0.4・0.2・0.1 s 前も出す（いつから当たる道だったか）。
- 実際: その打ちで刃が体へ当たった部位（hit）、受け手の刃・盾に触れた時刻と、刃のどこで触れたか（鍔からの割合）。
- 受けの覆い: 受け手の刃・盾を時刻 tf の形のまま止めたとき、打ち手の残りの道が、体に入る前にそれに当たるか（tf ごと）。
- そらし: 触れる前後 0.05 s の打ち手の切っ先の向きの変わり [度] と、速さの落ち [%]。
- 分け: 入った / 受けて入った（触れた後に体へ）/ 刃・盾で止めた（触れて、向きが変わるか止まり、体へ入らない）/ 触れて外れた（触れたが向きは変わらず、体が道から出た）/
  かわした（止めた体なら入る道だったが、体が動いて外れた）/ 道が外れていた（止めた体にも入らない）。
- 受け手の刃の向き: 当たる 0.2 s 前からの受け手の切っ先の動きが打ち手の体へ向かう速さ（打ち返していたか）。
"""
import bisect, gzip, hashlib, json, math, sys, os
import numpy as np

PAD_BODY = 0.012   # 刃の太さの半分ほど [m]
PAD_BLADE = 0.025  # 刃どうしの近さ（両方の刃の太さ）[m]
NSEG = 14          # 刃の線分を見る点の数
SUB = 4            # 歩の間を割る数（刃が速いので）
GLOVE_R = 0.06     # 受けに使う手にはめた物の太さ（半径）[m]: グローブの球の半径ほど
# 速さと距離の区切りは打ち手の体の大きさで割った量（大きい体も小さい体も同じ定義）。速さの物差しは √(g × 腕の長さ)
# = 腕を重さだけで振り下ろしたときに出る速さの桁（基準の体で約 2.4 m/s）
G = 9.81
STILL = 1.0        # 振りの始まり: 打つ先がこれより遅ければ止まっている
REST = 0.4         # これより遅く触れたのは打ちでなく、組んで乗せている・押し合い
WHIFF = 2.5        # 空振りと数える振りの、速さの山の下限
HELD = 0.5         # 武器を握っている: 握りから自分の前腕までがこれ以内（腕の長さの倍数）。落とすと 1 m 以上離れ、間はほとんど無い
WHIFF_NEAR = 1.0   # 空振りと数える、打つ物が相手の体へ最も近づいた距離の上限（腕の長さの倍数）


def quat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


class Frames(list):
    """歩の列。時刻の表（二分探索）と、打つ物を差し替えた写し（with_tool）の控えを持つ。"""
    def __init__(self, it=()):
        super().__init__(it)
        self._ts, self.cache = None, {}

    @property
    def ts(self):
        if self._ts is None or len(self._ts) != len(self): self._ts = [f['t'] for f in self]
        return self._ts


OTHER = {'L': 'R', 'R': 'L'}


def fix_hands(r):
    """形式 3 までの記録は、手の左右だけが体（部位）の左右と逆。体の左右へそろえる（形式 4 からは記録がそろっている）。"""
    for e in r.get('ev', []):
        if 'hand' in e: e['hand'] = OTHER[e['hand']]
        for k in ('A', 'B'):
            if e.get(k, '')[:1] == 'f' and e[k][1:2] in ('0', '1'): e[k] = e[k][:-1] + OTHER[e[k][-1]]
    for f in r.get('f', []):
        if 'hands' in f: f['hands'] = {OTHER[k]: v for k, v in f['hands'].items()}
        if 'cmd' in f: f['cmd'] = {(k[:-1] + OTHER[k[-1]]): v for k, v in f['cmd'].items()}
        if f.get('w') and f['w'].get('hand') in OTHER: f['w']['hand'] = OTHER[f['w']['hand']]
        if f.get('tech'): f['tech'] = ' '.join(OTHER[x[0]] + x[1:] if x[:2] in ('L:', 'R:') else x for x in f['tech'].split(' '))


def lines(path):
    """記録を 1 行ずつ。path が無く path.gz があれば、圧縮のまま読む（1 試合 20〜60 MB が 10 分の 1 ほどになる）。"""
    if not os.path.exists(path) and os.path.exists(path + '.gz'): return gzip.open(path + '.gz', 'rt', encoding='utf-8')
    return open(path, encoding='utf-8')


def pack(path):
    """読み終わった記録を .gz にする（可逆。書いた物を読み返して同じことを確かめてから元を消す）。"""
    h, k = hashlib.md5(), hashlib.md5()
    with open(path, 'rb') as f, gzip.open(path + '.gz.part', 'wb', compresslevel=5) as g:
        while b := f.read(1 << 22): h.update(b); g.write(b)
    with gzip.open(path + '.gz.part', 'rb') as g:
        while b := g.read(1 << 22): k.update(b)
    if h.digest() != k.digest(): raise IOError('圧縮した記録が元と違う: ' + path)
    os.replace(path + '.gz.part', path + '.gz'); os.remove(path)


def load(path):
    frames, events, meta = Frames(), [], {}
    for line in lines(path):
        r = json.loads(line)
        if r['kind'] == 'meta':
            meta = r; continue
        if meta.get('format', 1) < 4: fix_hands(r)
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
                hands = {k: {'kind': h['kind'], 'grip': np.array(h['grip']), 'guard': np.array(h['grip']), 'tip': np.array(h['tip']), 'tipv': np.array(h['tipv'])} for k, h in f.get('hands', {}).items()}
                cmd = {k: np.array(f['cmd'][k]) for k in ('L', 'R')} if 'cmd' in f else None
                fr['f'].append({'con': f['con'], 'down': f['down'], 'parts': parts, 'w': w, 'shield': sh, 'hands': hands, 'cmd': cmd, 'tech': f.get('tech', ''),
                                'move': np.array(f['move']) if 'move' in f else None, 'step': np.array(f['step']) if 'step' in f else None,
                                'pose': (np.array(f['head']), f['yaw'], f['reach']) if 'head' in f else None})
            frames.append(fr)
    drop_lost_weapons(frames, events)
    mark_clashes(frames, events)
    return meta, frames, events


def drop_lost_weapons(frames, events):
    """落とした武器は、記録にはその体の武器として残る。握っていない歩の 'w' を消し（受けの刃・打つ物に数えない）、その間の刃の出来事も除く。"""
    lost = set()
    for i, fr in enumerate(frames):
        for s in (0, 1):
            f = fr['f'][s]; w = f['w']
            if w is None: continue
            arms = [q for q in f['parts'] if q['k'] == 'Forearm' and not q['d']]
            if min((box_dist(w['grip'], q) for q in arms), default=1e9) > HELD * reach_of(frames, s):
                f['w'] = None; lost.add((i, s))
    if lost:
        def dead(e):
            i = at(frames, e['t'])
            if e['e'] == 'hit': return (i, e['a']) in lost
            return e['e'] == 'touch' and any(x[:1] == 'w' and x[1:2] in ('0', '1') and (i, int(x[1])) in lost for x in (e['A'], e['B']))
        events[:] = [e for e in events if not dead(e)]


def mark_clashes(frames, events):
    """拳どうしの衝突は、先に当てた側の「Guard への当たり」としてだけ記録される。受けた手も打っていた（振っていた）なら、
    その手の名前と速さを e['clash'] に残す（受けた側の打ちも「手の物に触れた」と読めるように）。"""
    for e in events:
        if e['e'] != 'punch' or e['zone'] != 'Guard' or not frames: continue
        f = frames[max(0, at(frames, e['t']) - 1)]['f'][e['v']]; p = np.array(e['p'])
        if not f['hands']: continue
        hand = min(f['hands'], key=lambda k: np.linalg.norm(f['hands'][k]['tip'] - p))
        if np.linalg.norm(f['hands'][hand]['tipv']) >= STILL * speed_scale(frames, e['v']): e['clash'] = hand


def rope_behind(meta, frames, side, t):
    """背中側（相手と逆の向き）のロープまでの距離 [m]。形式 4 までの記録（リングの寸法が無い）は None。"""
    ring = meta.get('ring')
    if not ring: return None
    f = frames[at(frames, t)]['f']
    c = [next(p['c'] for p in f[k]['parts'] if p['k'] == 'Chest') for k in (side, 1 - side)]
    back = c[0] - c[1]; back[1] = 0; back = back / (np.linalg.norm(back) + 1e-9)
    p = c[0] - np.array(ring['c'])
    return float(min((math.copysign(ring['half'], back[k]) - p[k]) / back[k] for k in (0, 2) if abs(back[k]) > 1e-4))


def reach_of(frames, side):
    pose = frames[0]['f'][side].get('pose') if frames else None
    return pose[2] if pose else 0.6   # 形式 1 の記録（腕の長さが無い）は基準の体


def speed_scale(frames, side):
    return math.sqrt(G * reach_of(frames, side))


def at(frames, t):
    ts = frames.ts
    i = bisect.bisect_left(ts, t)
    if i == 0: return 0
    if i == len(ts): return len(ts) - 1
    return i - 1 if t - ts[i - 1] <= ts[i] - t else i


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
    if not steps: return None, None, 1e9
    live = [q for q in parts if not q['d']]
    if not live: return None, None, 1e9
    pts = blade_grid(steps)                                        # (歩, 点, 3)
    loc = local(pts.reshape(-1, 3), live)                          # (歩 x 点, 部位, 3)
    over = np.abs(loc) - np.stack([q['h'] for q in live])
    inside = np.all(over <= pad, axis=2)
    flat = inside.reshape(-1)
    if flat.any():
        n = int(np.argmax(flat)); i, k = divmod(n, len(live))
        return steps[i // NSEG][0], live[k], pts.reshape(-1, 3)[i]
    d = np.linalg.norm(np.maximum(over, 0), axis=2).reshape(-1)
    n = int(np.argmin(d))
    return None, live[n % len(live)], float(d[n])


def blade_grid(steps):
    g, tp = np.stack([x[1] for x in steps]), np.stack([x[2] for x in steps])
    u = (np.arange(NSEG) / (NSEG - 1))[None, :, None]
    return g[:, None] + (tp - g)[:, None] * u


def local(pts, parts):
    """点（n, 3）を、部位ごとの箱の座標へ（n, 部位, 3）。"""
    c, R = np.stack([q['c'] for q in parts]), np.stack([q['R'] for q in parts])
    return np.einsum('kji,nkj->nki', R, pts[:, None] - c[None])


def body_gap(w, parts):
    """線分 w（鍔 → 先）と体（箱）の最も近い距離。"""
    live = [q for q in parts if not q['d']]
    if not live: return 1e9
    over = np.maximum(np.abs(local(np.stack(blade_pts(w)), live)) - np.stack([q['h'] for q in live]), 0)
    return float(np.linalg.norm(over, axis=2).min())


def guard_segments(fv):
    """受けに使える線分: 握る刃。刃が無ければ両手にはめた物（グローブ・拳…、手首 → 打つ所）。"""
    if fv.get('w') is not None and 'grip' in fv['w']: return [fv['w']]
    # 手にはめた物は太い（グローブの半径およそ 6 cm、拳・カタールはもっと細いが同じ値で近づける）
    return [dict(h, r=GLOVE_R) for h in fv.get('hands', {}).values() if h.get('kind') != 'Shield']


def first_guard_contact(steps, w, sh):
    """止めた受けの刃（握り〜切っ先。線分の並びでもよい）・盾に、道の刃が最初に触れる時刻。"""
    segs = [] if w is None else (w if isinstance(w, list) else [w])
    if not steps or (not segs and sh is None): return None, None, None
    best = None   # (歩, 順, 種類, 割合): 同じ歩なら刃 → 盾の順
    g, tp = np.stack([x[1] for x in steps]), np.stack([x[2] for x in steps])
    for k, seg in enumerate(segs):
        d, u = seg_seg_many(g, tp, seg['grip'], seg['tip'])
        ok = d < PAD_BLADE + seg.get('r', 0.0)
        if ok.any():
            i = int(np.argmax(ok))
            if best is None or (i, k) < best[:2]: best = (i, k, 'blade', float(u[i]))
    if sh is not None:
        x = blade_grid(steps) - sh['c']; n = sh['n'] / np.linalg.norm(sh['n'])
        off = x @ n; rad = np.linalg.norm(x - off[..., None] * n, axis=2)
        ok = ((np.abs(off) <= 0.02 + PAD_BODY) & (rad <= sh['r'] + PAD_BODY)).any(axis=1)
        if ok.any():
            i = int(np.argmax(ok))
            if best is None or (i, len(segs)) < best[:2]: best = (i, len(segs), 'shield', None)
    return (None, None, None) if best is None else (steps[best[0]][0], best[2], best[3])


def seg_seg_many(p1, q1, p2, q2):
    """seg_seg を、線分の列 (p1, q1) と 1 本の線分について。返すのは距離と、2 本目の割合。"""
    d1, d2, r = q1 - p1, q2 - p2, p1 - p2
    a, e, f = (d1 * d1).sum(1), d2 @ d2, r @ d2
    c, b = (d1 * r).sum(1), d1 @ d2
    den = a * e - b * b
    s = np.where(den > 1e-12, np.clip((b * f - c * e) / np.where(den > 1e-12, den, 1), 0, 1), 0.0)
    t = np.clip((b * s + f) / e, 0, 1) if e > 1e-12 else np.zeros_like(s)
    s = np.where(a > 1e-12, np.clip((b * t - c) / np.where(a > 1e-12, a, 1), 0, 1), 0.0)
    return np.linalg.norm((p1 + d1 * s[:, None]) - (p2 + d2 * t[:, None]), axis=1), t


def pname(part):
    if part is None: return '-'
    return part['k'] + ('' if part['s'] == '-' else f"({'左' if part['s'] == 'L' else '右'})")


def tool_ids(a, tool):
    """打つ物の接触の名前: blade = 握る武器、L / R = その手にはめた物（グローブ・拳・カタール…）、kickL / kickR = 脚、elbowL / elbowR = 肘。"""
    if tool == 'blade': return {f'w{a}'}
    if tool in ('L', 'R'): return {f'f{a}{tool}'}
    if tool.startswith('elbow'): return {f'b{a}:Forearm', f'b{a}:UpperArm'}
    return {f'b{a}:Foot', f'b{a}:Shin', f'b{a}:Toe'}


def with_tool(frames, a, tool):
    """打ち手 a の 'w'（打つ線分）を、手にはめた物（手首 → 打つ所）か脚（脛の上 → 足）に差し替えた写し。blade ならそのまま。"""
    if tool == 'blade': return frames
    if (a, tool) in frames.cache: return frames.cache[(a, tool)]
    out = Frames()
    for fr in frames:
        fs = [dict(f) for f in fr['f']]
        f = fs[a]
        if tool in ('L', 'R'):
            f['w'] = f['hands'].get(tool)
        elif tool.startswith('elbow'):
            # 肘: 前腕の手首の端 → 肘の端
            arm = next((p for p in f['parts'] if p['k'] == 'Forearm' and p['s'] == tool[-1] and not p['d']), None)
            up = next((p for p in f['parts'] if p['k'] == 'UpperArm' and p['s'] == tool[-1]), None)
            if arm is None or up is None: f['w'] = None
            else:
                ax = int(np.argmax(arm['h'])); e = arm['R'][:, ax] * arm['h'][ax]
                wrist, elbow = sorted((arm['c'] + e, arm['c'] - e), key=lambda q: -np.linalg.norm(q - up['c']))
                f['w'] = {'guard': wrist, 'grip': wrist, 'tip': elbow, 'tipv': arm['v']}
        else:
            side = tool[-1]
            shin = next((p for p in f['parts'] if p['k'] == 'Shin' and p['s'] == side and not p['d']), None)
            foot = next((p for p in f['parts'] if p['k'] == 'Foot' and p['s'] == side and not p['d']), None)
            if shin is None or foot is None: f['w'] = None
            else:
                ax = int(np.argmax(shin['h'])); e = shin['R'][:, ax] * shin['h'][ax]
                ends = [shin['c'] + e, shin['c'] - e]
                top = max(ends, key=lambda q: np.linalg.norm(q - foot['c']))
                f['w'] = {'guard': top, 'grip': top, 'tip': foot['c'], 'tipv': foot['v']}
        out.append({'t': fr['t'], 'f': fs})
    if tool not in ('L', 'R'):
        # 脚の速さは部位の中心の速さでは足りない（脛で当たる回し蹴り）: 線分の両端の位置の差から、速い方の端の速さを打つ先の速さにする
        for k in range(1, len(out)):
            w0, w1 = out[k - 1]['f'][a]['w'], out[k]['f'][a]['w']
            if w0 is None or w1 is None: continue
            dt = out[k]['t'] - out[k - 1]['t']
            vt, vg = (w1['tip'] - w0['tip']) / dt, (w1['guard'] - w0['guard']) / dt
            w1['tipv'] = vt if np.linalg.norm(vt) >= np.linalg.norm(vg) else vg
    frames.cache[(a, tool)] = out
    return out


def event_tool(e):
    """拳・蹴り・肘の当たりの出来事の、打つ物。"""
    return ('kick' if e['kick'] else 'elbow' if e['elbow'] else '') + e['hand']


def guess_tool(frames, events, a, T):
    """T の近くの打ち手 a の当たり・接触から、打った物を決める（拳・蹴りの当たりがあればそれ、無ければ握る武器、無ければ速い方の手）。"""
    near = sorted((e for e in events if abs(e['t'] - T) <= 0.15), key=lambda e: abs(e['t'] - T))
    # 当たりの出来事（拳・蹴り・刃）を先に: 近くの接触は組んだ手が乗っているだけのことがある
    for e in near:
        if e['e'] == 'punch' and e['a'] == a:
            return event_tool(e)
        if e['e'] == 'hit' and e['a'] == a:
            return 'blade'
    for e in near:
        if e['e'] == 'touch' and e['approach'] >= REST * speed_scale(frames, a):
            for me in (e['A'], e['B']):
                if me == f'w{a}': return 'blade'
                if me.startswith(f'f{a}'): return me[-1]
    f = frames[at(frames, T)]['f'][a]
    if 'kick' in f.get('tech', '') or 'kick' in frames[at(frames, T - 0.2)]['f'][a].get('tech', ''):
        # 蹴りの技の最中: 速い方の足
        sp = {s_: float(np.linalg.norm(p['v'])) for p in f['parts'] if p['k'] == 'Foot' for s_ in [p['s']]}
        return 'kick' + max(sp, key=sp.get) if sp else 'kickL'
    if f['w'] is not None: return 'blade'
    hs = {k: float(np.linalg.norm(h['tipv'])) for k, h in f['hands'].items()}
    return max(hs, key=hs.get) if hs else 'R'


TOOL_NAME = {'w': '刃', 'f': '手'}


def technique_whiffs(frames, out):
    """ボクサーの技（拳・肘・蹴り）が出ていたのに、その打つ物の触れも空振りも一覧に無い区間を 1 本ずつ。
    遅くて振れていない技・遠くで空を切った技も載る（載せないと「出した技のうち入った割合」が高く出る）。フェイントは打ちでない。
    剣士の型は途中でやめて守りに替わるので、ここでは数えない（速さの山のある振りだけ）。"""
    found = []
    for side in (0, 1):
        for prefix, tools in (('L:', ['L']), ('R:', ['R']), ('kick:', ['kickL', 'kickR']), ('elbow:', ['elbowL', 'elbowR'])):
            run, name = [], None
            for fr in list(frames) + [None]:
                now = None if fr is None else next((x for x in fr['f'][side].get('tech', '').split() if x.startswith(prefix) and 'Feint' not in x), None)
                if run and now != name:
                    if not any(a == side and x in tools and run[0] - 0.02 <= t <= run[-1] + 0.2 for t, a, _, x in out):
                        best = None
                        for tool in tools:
                            own = with_tool(frames, side, tool)
                            for i in range(at(own, run[0]), at(own, run[-1]) + 1):
                                w = own[i]['f'][side]['w']
                                sp = 0.0 if w is None else float(np.linalg.norm(w['tipv']))
                                if w is not None and (best is None or sp > best[0]): best = (sp, own[i]['t'], tool)
                        if best:
                            limb = '足' if prefix == 'kick:' else '肘' if prefix == 'elbow:' else '手'
                            found.append((best[1], side, f"空振り（{limb}{'左' if best[2][-1] == 'L' else '右'}、山 {best[0]:.0f} m/s）", best[2]))
                    run = []
                name = now
                if now is not None: run.append(fr['t'])
    return found


def strikes(frames, events, gap=0.3):
    """打ちの一覧: 打つ物（刃・手にはめた物・脚）が相手の体・刃・盾・手に触れた出来事と、拳・蹴りの当たりを、打ち手と打つ物ごとに gap で区切る [始まり, 打ち手, 終わり, 出来事, 打つ物]。
    近づく速さが REST より遅い接触（組んで乗せているだけ・押し合い）は数えない。"""
    out = []
    scale = [speed_scale(frames, s) for s in (0, 1)]
    for e in events:
        if e['e'] == 'hit': out.append((e['t'], e['a'], '刃の当たり ' + e['part'], 'blade'))
        elif e['e'] == 'punch': out.append((e['t'], e['a'], ('蹴り' if e['kick'] else '肘' if e['elbow'] else '拳') + ('左' if e['hand'] == 'L' else '右') + ' ' + e['zone'] + f" {e['speed']:.1f} m/s", event_tool(e)))
        if e.get('clash'): out.append((e['t'], e['v'], f"手{'左' if e['clash'] == 'L' else '右'}→f{e['a']}{e['hand']}", e['clash']))
        elif e['e'] == 'touch':
            for me, other in ((e['A'], e['B']), (e['B'], e['A'])):
                if me[:1] in 'wf' and me[1:2] in ('0', '1') and other[:1] in 'wsbhf' and other[1:2] in ('0', '1') and other[1:2] != me[1:2] and e['approach'] >= REST * scale[int(me[1])]:
                    who = TOOL_NAME[me[0]] + ('' if me[0] == 'w' else ('左' if me[-1] == 'L' else '右'))
                    out.append((e['t'], int(me[1]), f"{who}→{other}", 'blade' if me[0] == 'w' else me[-1])); break
    # 空振り: 打つ物（刃、無ければ両手））の速さの山が WHIFF 以上の振りで、相手の何にも触れなかったもの（山の時刻で並べる）
    for side in (0, 1):
        tools = ['blade'] if frames[0]['f'][side]['w'] is not None else sorted(frames[0]['f'][side]['hands'].keys())
        for tool in tools:
            run = []
            for fr in with_tool(frames, side, tool):
                f = fr['f'][side]
                w = f['w']
                sp = 0.0 if w is None else float(np.linalg.norm(w['tipv']))
                if sp >= STILL * scale[side]: run.append((fr['t'], sp)); continue
                if run and max(x[1] for x in run) >= WHIFF * scale[side]:
                    t0, t1 = run[0][0], run[-1][0]
                    tp = max(run, key=lambda x: x[1])[0]
                    own = with_tool(frames, side, tool)
                    fp = own[at(own, tp)]['f']
                    near_body = fp[side]['w'] is not None and body_gap(fp[side]['w'], fp[1 - side]['parts']) <= WHIFF_NEAR * reach_of(frames, side)
                    if near_body and not any(t0 - 0.02 <= t <= t1 + 0.1 and a == side for t, a, _, x in out if x == tool):
                        out.append((tp, side, f"空振り（{'刃' if tool == 'blade' else '手' + ('左' if tool[-1] == 'L' else '右')}、山 {max(x[1] for x in run):.0f} m/s）", tool))
                run = []
    out += technique_whiffs(frames, out)
    merged = []
    for side, tool in sorted({(x[1], x[3]) for x in out}):   # 打つ物ごと: ワンツー（左 → 右）は 2 本
        last = None
        for t, a, what, _ in sorted(x for x in out if (x[1], x[3]) == (side, tool)):
            if last is not None and t - last[2] < gap:
                last[3].append(what); last[2] = t
            else:
                last = [t, a, t, [what], tool]; merged.append(last)
    merged.sort()
    return merged


def contacts_of(events, a, v, t0, t1, tool='blade'):
    """打ち手 a の打つ物（tool）が受け手 v の何かに触れた出来事（時刻順）: (t, 種類, 出来事)。
    種類は 体:<部位>・当たり:<部位 / 区分>・刃・拳（柄を握る拳）・盾・手の物（受け手の手にはめた物: グローブ・カタール・トンファー…）。"""
    me = tool_ids(a, tool)
    out = []
    for e in events:
        if not (t0 - 1e-6 <= e['t'] <= t1 + 1e-6): continue
        if e['e'] == 'hit' and e['a'] == a and e['v'] == v and tool == 'blade':
            out.append((e['t'], '当たり:' + e['part'], e))
        elif e['e'] == 'punch' and e['a'] == a and e['v'] == v and tool != 'blade':
            # 拳・蹴りの Guard = 相手の手で受けられた（体へは入っていない）。刃の Guard は腕を斬った当たりなので上の hit のまま
            if event_tool(e) == tool: out.append((e['t'], '手の物', dict(e, approach=e['speed'])) if e['zone'] == 'Guard' else (e['t'], '当たり:' + e['zone'], e))
        elif e.get('clash') == tool and e['v'] == a and e['a'] == v:
            out.append((e['t'], '手の物', dict(e, approach=e['speed'])))
        elif e['e'] == 'touch':
            pair = {e['A'], e['B']}
            mine = pair & me
            if not mine: continue
            rest = pair - mine
            if not rest: continue
            o = next(iter(rest))
            if o == f'w{v}': out.append((e['t'], '刃', e))
            elif o == f'h{v}': out.append((e['t'], '拳', e))
            elif o == f's{v}': out.append((e['t'], '盾', e))
            elif o.startswith(f'f{v}'): out.append((e['t'], '手の物', e))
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


def attack_tech(frames, a, t0, t1, tool='blade'):
    """振りの間に出ていた攻めの技の名前（守り def: を除く）。"""
    seen = []
    for i in range(at(frames, t0), at(frames, t1) + 1):
        for x in frames[i]['f'][a].get('tech', '').split():
            if x not in seen: seen.append(x)
    # 打つ物の技だけ（左の打ちに右手の技の名前を付けない）。無ければ空: 技でない動き（組み・守り・よろけ）で触れた打ち
    own = {'L': 'L:', 'R': 'R:'}.get(tool, tool[:-1] if tool[-1] in 'LR' else '')
    return ' '.join(x for x in seen if not x.startswith('def:') and x.startswith(own))


def closest_approach(frames, a, v, t0, t1):
    """空振り: 打ち手の刃が受け手の体へ最も近づいた時刻。"""
    best = (1e9, t0)
    for i in range(at(frames, t0), at(frames, t1) + 1):
        w = frames[i]['f'][a]['w']
        if w is None: continue
        d = body_gap(w, frames[i]['f'][v]['parts'])
        if d < best[0]: best = (d, frames[i]['t'])
    return best[1]


def along(seg_a, seg_b, p):
    """点 p の、線分 a→b に沿った割合（0 = a、1 = b。範囲の外もそのまま）。"""
    d = seg_b - seg_a
    return float((p - seg_a) @ d / (d @ d + 1e-12))


def analyze(meta, frames, events, T, a, pre=1.2, post=0.25, still=None, tool=None, until=None):
    """T の打ちを読む。until を渡すと、T は strikes() が決めた打ちの始まり（最初に触れた時・空振りの山）、until はその終わりで、前の触れへは戻らない。"""
    v = 1 - a
    still = still or STILL * speed_scale(frames, a)
    tool = tool or guess_tool(frames, events, a, T)
    frames = with_tool(frames, a, tool)
    near = contacts_of(events, a, v, T - (0.15 if until is None else 0), T + 0.15 if until is None else max(T + 0.15, until), tool)
    # 触れていない打ち（空振り）は、与えた時刻（速さの山）の後ろだけで最も近づいた時を取る（前の打ちへ戻らない）
    anchor = near[0][0] if near else closest_approach(frames, a, v, T, T + 0.3)
    ts, peak = swing_start(frames, a, anchor, pre, still)
    ts = min(ts, anchor - 0.1)  # 道を引けるよう、少なくとも 0.1 s 前から
    seq = contacts_of(events, a, v, ts if until is None else T, anchor + post if until is None else max(anchor + post, until), tool)
    if until is not None and not near: seq = []   # 一覧が空振りと決めた打ち: 後の別の触れを取らない
    first = seq[0] if seq else None
    t_end = first[0] if first else anchor  # 触れていない打ちは最も近づいた時
    ts = min(ts, t_end - 0.1)  # 振りの始まりの直後から触れている（乗せたまま）打ちも、道を 0.1 s は引く
    hits = [x for x in seq if x[1].startswith('当たり:')]
    t_hit = hits[0][0] if hits else None
    guards = [x for x in seq if x[1] in ('刃', '拳', '盾', '手の物')]
    t_touch = guards[0][0] if guards else None
    touches = [guards[0][2]] if guards else []
    own_hits = [e for e in events if e['e'] in ('hit', 'punch') and e['a'] == v and ts - 0.02 <= e['t'] <= anchor + post]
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
        tg, what, u = first_guard_contact(steps, guard_segments(fv), fv['shield'])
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
    hit_local = hit_on_tool = None
    if hits:
        e = hits[0][2]; p = np.array(e['p'])
        fr_h = frames[at(frames, hits[0][0])]
        wh = fr_h['f'][a]['w']
        if wh is not None: hit_on_tool = round(along(wh['guard'], wh['tip'], p), 2)  # 打つ物のどこで当てたか（刃 = 鍔 → 切っ先、脚 = 膝 → 足）
        cands = [q for q in fr_h['f'][v]['parts'] if q['k'] == e.get('part')]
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
            if first[1] in ('刃', '拳', '盾', '手の物'):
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
    if not full:
        outcome = '道が引けない（打つ物を持っていなかった）'
    elif first is not None and peak < still:
        outcome = f"押し当て（振っていない: 速さの山 {peak:.1f} m/s）で{first[1].replace('当たり:', '当たり ')}"
    elif first is None:
        outcome = 'かわした（止めた体なら入る道）' if aim['hit_t'] is not None else '道が外れていた（止めた体にも入らない）'
    elif first[1].startswith('当たり:') or first[1].startswith('体:'):
        outcome = '入った' if t_hit is not None else '体に触れた（削らず）'
    elif t_hit is not None:
        outcome = f'受けて入った（{first[1]}に触れてから体へ）'
    else:
        outcome = f'{first[1]}で止めた（向きが変わった）' if turned else f'{first[1]}に触れて外れた（向きは変わらず）'
    first_cover = next((c['freeze'] for c in cover if c['covers']), None)
    return {
        'meta': {k: meta.get(k) for k in ('red', 'blue', 'seed')}, 'attacker': a, 'victim': v, 'tool': tool,
        'tech': {'attacker': attack_tech(frames, a, ts, t_end, tool), 'victim': frames[at(frames, t_end)]['f'][v].get('tech', '')},
        'swing_start': round(ts, 3), 'contact': round(t_end, 3), 'outcome': outcome,
        'swing_peak_mps': round(peak, 1), 'sequence': [{'t': round(x[0] - t_end, 3), 'what': x[1]} for x in seq[:12]],
        'actual': {'hit': None if t_hit is None else {'t': round(t_hit, 3), 'part': hits[0][2].get('part', hits[0][2]['zone']), 'zone': hits[0][2]['zone'], 'speed': hits[0][2]['speed'], 'local': hit_local, 'on_tool': hit_on_tool},
                   'touch': None if t_touch is None else {'t': round(t_touch, 3), 'with': guards[0][1],
                                                         'approach': touches[0]['approach'], 'p': touches[0]['p'], 'on_victim_blade_from_guard': touch_at, 'on_attacker_blade_from_guard': touch_on_attacker},
                   'victim_own_hits': [{'t': round(e['t'] - t_end, 3), 'part': e.get('part', e['zone'])} for e in own_hits]},
        'aim': frozen, 'guard_cover': cover, 'first_cover': first_cover,
        'deflect': deflect, 'victim_tip_toward_attacker_mps': toward, 'aimed_part_moved_m': moved,
        'consciousness': {'victim': frames[at(frames, t_end - 0.02)]['f'][v]['con'], 'attacker': frames[at(frames, t_end - 0.02)]['f'][a]['con']},
        'down': {'victim': bool(frames[at(frames, t_end - 0.02)]['f'][v]['down']), 'attacker': bool(frames[at(frames, t_end - 0.02)]['f'][a]['down'])},
        'closing': closing,
        'victim_lost_weapon': frames[0]['f'][v]['w'] is not None and frames[at(frames, t_end - 0.02)]['f'][v]['w'] is None,
    }


def noun(r):
    t = r.get('tool', 'blade')
    return '刃' if t == 'blade' else ('拳' if t in ('L', 'R') else '肘' if t.startswith('elbow') else '足')


def words(r):
    a = r['aim'][0]
    n = noun(r)
    L = [f"## {r['meta']['red']}（赤）- {r['meta']['blue']}（青） 種 {r['meta']['seed']}: {'赤' if r['attacker'] == 0 else '青'}の打ち",
         f"- 打つ物: {n}（{r.get('tool','blade')}）　技: 攻め {r.get('tech',{}).get('attacker','') or '-'}\n- 分け: **{r['outcome']}**（振りの始まり {r['swing_start']:.2f} s → 触れる・当たる {r['contact']:.2f} s、打つ先の速さの山 {r.get('swing_peak_mps', 0):.1f} m/s）",
         f"- 狙い（受け手を振りの始まりの形で止めたとき）: " + (f"{a['part']} に {a['hit_t']:.2f} s に入る道" if a['hit_t'] is not None else ("道が引けない（打つ物の位置が無い）" if a['gap_m'] >= 1e8 else f"体に届かない道（最も近い {a['part']} まで {a['gap_m']:.2f} m）"))]
    for f in r['aim'][1:]:
        L.append(f"  - 当たる {f['lead']:.1f} s 前の形で止めると: " + (f"{f['part']} に入る" if f['hit_t'] is not None else f"入らない（{f['part']} まで {f['gap_m']:.2f} m）"))
    act = r['actual']
    if act['hit']:
        h = act['hit']; loc = h.get('local')
        where = ''
        if loc is not None:
            where = f"、部位の箱の中の位置 右{loc[0]:+.1f} 上{loc[1]:+.1f} 前{loc[2]:+.1f}（±1 が箱の面）"
        if h.get('on_tool') is not None: where += f"、打つ物の{'膝' if n == '足' else '根元'}から {h['on_tool']:.0%} の所"
        L.append(f"- 実際の当たり: {h['part']}（{h['zone']}）{h['t']:.2f} s、{h['speed']:.1f} m/s{where}")
    if act['touch']:
        t = act['touch']
        pos = '' if t['on_victim_blade_from_guard'] is None else f"、受け手の刃の鍔から {t['on_victim_blade_from_guard']:.0%}（負 = 柄・拳の側）"
        pa = '' if t.get('on_attacker_blade_from_guard') is None else f"、打ち手の{n}の根元から {t['on_attacker_blade_from_guard']:.0%}"
        L.append(f"- 受け手の{t['with']}に触れた: {t['t']:.2f} s、近づく速さ {t['approach']:.1f} m/s{pos}{pa}")
    if r.get('sequence'):
        L.append(f"- 打ち手の{n}が触れた順（触れる時から s）: " + '、'.join(f"{x['t']:+.2f} {x['what']}" for x in r['sequence']))
    if r['deflect']: L.append(f"- 触れる前後の打ち手の打つ先: 向きが {r['deflect']['angle_deg']:.0f}° 変わり、速さ {r['deflect']['speed_before']:.1f} → {r['deflect']['speed_after']:.1f} m/s")
    L.append(f"- 受けの覆い（受け手の刃・盾をその時刻の形で止めたら、体より先に道に当たるか）: " + (f"{r['first_cover']:.2f} s の形から覆う" if r['first_cover'] is not None else "どの時刻の形でも覆わない"))
    if act['victim_own_hits']: L.append(f"- 受け手自身の刃も相手に当たった: " + ', '.join(f"{h['t']:+.2f} s {h['part']}" for h in act['victim_own_hits']))
    if r['victim_tip_toward_attacker_mps'] is not None: L.append(f"- 受け手の切っ先が打ち手の胸へ向かう速さ（当たる 0.2 s 前から）: {r['victim_tip_toward_attacker_mps']:+.1f} m/s")
    if r['aimed_part_moved_m'] is not None: L.append(f"- 狙われた部位が振りの間に動いた距離: {r['aimed_part_moved_m']:.2f} m")
    if r.get('closing'): c = r['closing']; L.append(f"- 触れた点で近づく速さ {c['total_mps']:.1f} m/s = 打ち手の{n} {c['blade_mps']:+.1f} + 受け手（体・刃）が寄った分 {c['victim_mps']:+.1f}")
    L.append(f"- 意識（触れる直前）: 受け手 {r['consciousness']['victim']:.2f}、打ち手 {r['consciousness']['attacker']:.2f}")
    if r.get('intent'):
        import intent as it
        L.append("### 脳 → 命令 → 体 → 結果")
        L.extend('- ' + x for x in it.brain_text(r['intent']))
        L.extend('- ' + x for x in r['intent']['diagnosis'])
    return '\n'.join(L) + '\n'


def draw(r, frames, out):
    frames = with_tool(frames, r['attacker'], r.get('tool', 'blade'))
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
        if r.get('intent') and r['intent']['attacker'].get('command_trail'):
            for n, (t_, g_, tp_) in enumerate(r['intent']['attacker']['command_trail']):
                if n % 3: continue
                g, t = L(np.array(g_)), L(np.array(tp_)); ax.plot([g[i], t[i]], [g[j], t[j]], color='gray', lw=0.8, ls=':', alpha=0.8)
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
    if r.get('intent'):
        V = r['intent']['victim']
        for key, lab, col in (('threat_seen', '見えた', 'red'), ('decided_defense', '守りを決めた', 'black'), ('command_covers', '命令がふさぐ', 'gray'), ('actual_covers', '刃がふさぐ', 'green')):
            if V.get(key) is not None:
                ax.axvline(V[key] - tc, color=col, lw=1.2, ls='-.'); ax.text(V[key] - tc, ax.get_ylim()[1] * 0.95, lab, color=col, fontsize=8, rotation=90, va='top')
    ax.set_xlabel('当たる・触れる時から [s]（点線 = 振りの始まり）'); ax.set_ylabel('距離 [m]'); ax.grid(alpha=0.3)
    ax2 = ax.twinx(); ax2.plot(T, sa, color='purple', ls='--', lw=0.8, label='打ち手の切っ先の速さ [m/s]'); ax2.plot(T, sv, color='blue', ls='--', lw=0.8, label='受け手の切っ先の速さ [m/s]')
    ax2.set_ylabel('速さ [m/s]')
    h1, l1 = ax.get_legend_handles_labels(); h2, l2 = ax2.get_legend_handles_labels(); ax.legend(h1 + h2, l1 + l2, fontsize=8, loc='upper left')
    axt = fig.add_subplot(gs[1, 2]); axt.axis('off')
    axt.text(0, 1, words(r).replace('## ', '').replace('**', ''), va='top', fontsize=8, wrap=True)
    fig.suptitle('刃の軌道（打ち手 = 太線、色は時刻: 紫 → 黄、灰の点線 = 打ち手の命令の刃、受け手の刃 = 青緑系、盾 = 緑の輪）  受け手の体: 実線 = 当たる時、破線 = 振りの始まり  × = 体への当たり、★ = 刃・盾に触れた所', fontsize=10)
    fig.tight_layout(); fig.savefig(out, dpi=80); plt.close(fig)


_events = []


def attach_intent(r, geom_path, frames, events, ledger=None):
    """守りの台帳（既定は記録の隣の <名前>.defense.jsonl）があれば、脳 → 命令 → 体 → 結果 の読みを r['intent'] に足す。"""
    import intent as it
    ledger = ledger or geom_path.replace('.geom.jsonl', '.defense.jsonl')
    if not os.path.exists(ledger): return r
    poses = {round(f['t'], 4): [x['pose'] for x in f['f']] for f in frames} if 'poses' not in frames.cache else frames.cache['poses']
    frames.cache['poses'] = poses
    if not any(p is not None and p[0] is not None for p in list(poses.values())[:1]): return r
    if ledger not in frames.cache: frames.cache[ledger] = it.load_ledger(ledger)
    r['intent'] = it.analyze(r, with_tool(frames, r['attacker'], r.get('tool', 'blade')), events, frames.cache[ledger], poses)
    return r

if __name__ == '__main__':
    args = sys.argv[1:]
    meta, frames, events = load(args[0]); _events[:] = events
    if '--list' in args:
        for t0, a, t1, what, _ in strikes(frames, events):
            print(f"{t0:7.2f}〜{t1:6.2f} s  {'赤' if a == 0 else '青'}: {', '.join(dict.fromkeys(what))}")
        sys.exit(0)
    def opt(n, d=None): return args[args.index(n) + 1] if n in args else d
    T, a = float(opt('--at')), int(opt('--attacker'))
    r = analyze(meta, frames, events, T, a, float(opt('--pre', 1.2)), float(opt('--post', 0.25)), tool=opt('--tool'))
    attach_intent(r, args[0], frames, events, opt('--ledger'))
    figs = os.path.join(os.path.dirname(os.path.abspath(args[0])), 'figs')
    out = opt('--out', os.path.join(figs, os.path.basename(args[0]).replace('.geom.jsonl', '') + f'.{T:.2f}'))
    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    json.dump(r, open(out + '.geom.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(out + '.geom.md', 'w', encoding='utf-8').write(words(r))
    draw(r, frames, out + '.geom.png')
    print(words(r)); print(out + '.geom.png')
