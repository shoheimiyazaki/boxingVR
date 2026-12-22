"""腕・肩へ刃が入る前後のコマを読む: py -3 tools/onecut_arm.py <geom.jsonl …> [--side L]
部位ごとに、箱の中を通る刃の長さ [cm] と、上腕の長さのどこ（0 = 肩、1 = 肘）を通るか。v・刃筋 = 上腕にいちばん近い刃の点、相対 = 上腕の動きを引いた速さ [m/s]"""
import sys, os, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), 'swinggeom'))
import numpy as np, swinggeom as sg
sys.stdout.reconfigure(encoding='utf-8')
args = sys.argv[1:]; side = args[args.index('--side') + 1] if '--side' in args else 'L'; args = [a for a in args if a.endswith('.jsonl')]
def part(f, k, s=None): return next(p for p in f['parts'] if p['k'] == k and (s is None or p['s'] == s))
def inside(p, a, b):
    q = (a + np.linspace(0, 1, 300)[:, None] * (b - a) - p['c']) @ p['R']
    return (np.abs(q) <= p['h']).all(1).mean() * np.linalg.norm(b - a) * 100
def ends(f):
    u, c = part(f, 'UpperArm', side), part(f, 'Chest'); a = u['R'][:, 0] * u['h'][0]; e = [u['c'] - a, u['c'] + a]
    far = part(f, 'Forearm', side)['c']; return sorted(e, key=lambda p: -np.linalg.norm(p - far))
def nearest(a, b, c, d):
    s = a + np.linspace(0, 1, 120)[:, None] * (b - a); t = c + np.linspace(0, 1, 60)[:, None] * (d - c)
    D = np.linalg.norm(s[:, None] - t[None], axis=2); i, j = np.unravel_index(D.argmin(), D.shape); return D[i, j], i / 119, j / 59
for path in args:
    _, F, _ = sg.load(path)[:3]; print(os.path.basename(path))
    hot = [i for i in range(1, len(F)) if F[i]['f'][0]['w'] and any(inside(p, F[i]['f'][0]['w']['guard'], F[i]['f'][0]['w']['tip']) > 0 for p in F[i]['f'][1]['parts'] if p['k'] in ('UpperArm', 'Chest', 'Head'))]
    if not hot: print('  触れていない'); continue
    for i in range(hot[0] - 3, min(hot[0] + 22, len(F))):
        a, b = F[i - 1], F[i]; dt = b['t'] - a['t']; w0, w = a['f'][0]['w'], b['f'][0]['w']; foe, foe0 = b['f'][1], a['f'][1]
        s, e = ends(foe); d, x, y = nearest(w['guard'], w['tip'], s, e)
        v = (w['guard'] + x * (w['tip'] - w['guard']) - w0['guard'] - x * (w0['tip'] - w0['guard'])) / dt
        s0, e0 = ends(foe0); arm = ((s + y * (e - s)) - (s0 + y * (e0 - s0))) / dt
        ax = w['tip'] - w['guard']; ax /= np.linalg.norm(ax); flat = np.cross(ax, w['edge']); off = math.degrees(math.atan2(abs(v @ flat), v @ w['edge']))
        L = lambda k, q=None: inside(part(foe, k, q), w['guard'], w['tip'])
        print(f"  {(i-hot[0])*dt*1000:+4.0f}ms 腕から{d*100:4.0f}cm 刃{x:.2f} 上腕の{y:.2f} v{np.linalg.norm(v):5.1f} 相対{np.linalg.norm(v-arm):5.1f} 進む上下{math.degrees(math.asin(v[1]/(np.linalg.norm(v)+1e-9))):+4.0f} 刃筋{off:4.0f} | 箱 上腕{L('UpperArm',side):3.0f} 前腕{L('Forearm',side):3.0f} 胸{L('Chest'):3.0f} 頭{L('Head'):3.0f} 腹{L('Abdomen'):3.0f} | 腕の速さ{np.linalg.norm(arm):4.1f}")
