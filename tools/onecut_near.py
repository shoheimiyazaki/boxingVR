"""首（頭と胸の継ぎ目）へ刃が近づく前後の数コマを読む: py -3 tools/onecut_near.py <geom.jsonl …>
刃の点は首にいちばん近い所。上下 = 首から [cm]、進 = その点の進む向きの上下 [度]、傾 = 刃の根元 → 切っ先の上下 [度]、刃筋 = 進む向きと刃の向きのずれ [度]、
引 = 刃の長さに沿った速さの割合、頭 / 胸 = その部位の速さ [m/s]、箱 = 頭・胸の箱の中を通る刃の長さ [cm]"""
import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'swinggeom'))
import numpy as np, swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
part = lambda f, k: next(p for p in f['parts'] if p['k'] == k)
def neck(f):
    c, h = part(f, 'Chest'), part(f, 'Head')
    return (c['c'] + c['R'] @ np.array([0, c['h'][1], 0]) + h['c'] - h['R'] @ np.array([0, h['h'][1], 0])) / 2
def inside(p, a, b):
    q = (a + np.linspace(0, 1, 200)[:, None] * (b - a) - p['c']) @ p['R']
    return (np.abs(q) <= p['h']).all(1).mean() * np.linalg.norm(b - a) * 100
def point(w, n):
    d = w['tip'] - w['guard']; s = float(np.clip((n - w['guard']) @ d / (d @ d), 0, 1)); return s, w['guard'] + d * s
for path in sys.argv[1:]:
    _, F, _ = sg.load(path)[:3]
    D = [(np.linalg.norm(point(f['f'][0]['w'], neck(f['f'][1]))[1] - neck(f['f'][1])), i) for i, f in enumerate(F) if f['f'][0]['w'] and f['t'] > 0.5]
    first = next((i for d, i in D if d < 0.12), min(D)[1])
    print(os.path.basename(path))
    for i in range(first - 3, min(first + 7, len(F))):
        a, b = F[i - 1], F[i]; dt = b['t'] - a['t']; w0, w = a['f'][0]['w'], b['f'][0]['w']; foe = b['f'][1]; n = neck(foe)
        if not (w and w0): break
        s, p = point(w, n); p0 = w0['guard'] + s * (w0['tip'] - w0['guard']); v = (p - p0) / dt; sp = np.linalg.norm(v) + 1e-9
        ax = (w['tip'] - w['guard']); ax /= np.linalg.norm(ax); e = w['edge']; flat = np.cross(ax, e)
        off = math.degrees(math.atan2(abs(v @ flat), v @ e))
        sv = lambda k: np.linalg.norm(part(foe, k)['c'] - part(a['f'][1], k)['c']) / dt
        print(f"  {(i-first)*dt*1000:+4.0f}ms 距{np.linalg.norm(p-n)*100:4.0f} 上下{(p[1]-n[1])*100:+4.0f} x{s:.2f} v{sp:5.1f} 進{math.degrees(math.asin(v[1]/sp)):+4.0f} 傾{math.degrees(math.asin(ax[1])):+4.0f} 刃筋{off:4.0f} 引{abs(v@ax)/sp:.2f} 頭{sv('Head'):4.1f} 胸{sv('Chest'):4.1f} 箱 頭{inside(part(foe,'Head'),w['guard'],w['tip']):3.0f} 胸{inside(part(foe,'Chest'),w['guard'],w['tip']):3.0f} 上腕{sum(inside(q,w['guard'],w['tip']) for q in foe['parts'] if q['k']=='UpperArm'):3.0f}")
