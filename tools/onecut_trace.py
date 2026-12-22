"""onecut --geom の 1 振りを、首から見た刃の道として時刻ごとに読む（命令 → 手 → 切っ先の順に、どこで首から外れたか）。

  py -3 tools/onecut_trace.py x.geom.jsonl [--from -0.6] [--to 0.2] [--every 0.03] [--peak 秒]

時刻 0 = 切っ先がいちばん速い瞬間。高さは相手の首（胸の上端と頭の下端の間）から [cm]。前後は首までの水平の残り [cm]。
命令の手 = 両手の目標の中ほど、手 = 握り。刃の傾き = 鍔から切っ先への上向きの角 [度]。
"""
import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'swinggeom'))
import numpy as np
import swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
args = sys.argv[1:]
opt = lambda n, d: float(args[args.index(n) + 1]) if n in args else d
meta, frames, events = sg.load(args[0])[:3]
raw = frames
def part(f, k): return next(p for p in f['parts'] if p['k'] == k)
def neck(f):
    c, h = part(f, 'Chest'), part(f, 'Head')
    return (c['c'] + c['R'] @ np.array([0, c['h'][1], 0]) + h['c'] - h['R'] @ np.array([0, h['h'][1], 0])) / 2
rows = []
for i in range(1, len(frames)):
    a, b = frames[i - 1]['f'][0]['w'], frames[i]['f'][0]['w']
    if a is None or b is None: continue
    dt = frames[i]['t'] - frames[i - 1]['t']
    rows.append((frames[i]['t'], np.linalg.norm(b['tip'] - a['tip']) / dt, i))
peak = opt('--peak', max(rows, key=lambda r: r[1])[0])
print(meta.get('command'), f'  切っ先の最速 {max(r[1] for r in rows):.1f} m/s（記録の {peak:.2f} s）')
print('時刻   切先m/s 切先高 切先横 切先残り | 鍔高  傾き（命令の傾き・向きのずれ 度） | 命令の手 高 残り | 手 高 残り | 胸の距離 首まで')
last = -9
for t, v, i in rows:
    if not (opt('--from', -0.6) <= t - peak <= opt('--to', 0.2)) or t - last < opt('--every', 0.03): continue
    last = t
    me, foe = frames[i]['f'][0], frames[i]['f'][1]
    n = neck(foe); w = me['w']
    fwd = part(foe, 'Chest')['c'] - part(me, 'Chest')['c']; gap = math.hypot(fwd[0], fwd[2]); fwd = np.array([fwd[0], 0, fwd[2]]) / gap
    right = np.cross(fwd, [0, 1, 0])
    cmd = me.get('cmd') or {}
    hands = [np.array(cmd[k]) for k in ('L', 'R') if cmd.get(k) is not None]
    c = sum(hands) / len(hands) if hands else np.full(3, np.nan)
    # 両手で握った刀の命令の向き = 後ろの手（左）→ 前の手（右）
    aim = hands[1] - hands[0] if len(hands) == 2 else np.full(3, np.nan)
    want = math.degrees(math.asin(np.clip(aim[1] / max(1e-6, np.linalg.norm(aim)), -1, 1)))
    dd = w['tip'] - w['guard']; off = math.degrees(math.acos(np.clip(aim @ dd / max(1e-6, np.linalg.norm(aim) * np.linalg.norm(dd)), -1, 1)))
    g = (w.get('grip') if w.get('grip') is not None else w['guard'])
    d = w['tip'] - w['guard']; tilt = math.degrees(math.asin(d[1] / np.linalg.norm(d)))
    s = np.clip((n - w['guard']) @ d / (d @ d), 0, 1); near = np.linalg.norm(w['guard'] + d * s - n)
    f = lambda p: (p[1] - n[1]) * 100
    left = lambda p: (n - p) @ fwd * 100
    print(f"{t-peak:+.3f} {v:6.1f} {f(w['tip']):+6.0f} {(w['tip']-n)@right*100:+6.0f} {left(w['tip']):+6.0f}   | {f(w['guard']):+5.0f} {tilt:+5.0f} 命令{want:+4.0f} ずれ{off:4.0f} | {f(c):+6.0f} {left(c):+5.0f}  | {f(g):+5.0f} {left(g):+5.0f} | {gap:5.2f} {near*100:5.0f}")
