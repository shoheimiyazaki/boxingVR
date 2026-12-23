"""一太刀の経路そのもの（技ファイル MoveFile の鍵）を CMA-ES で作る。点と相手の体は onecut_evolve.py と同じ考え方。試合は変えない。

  py -3 tools/onecut_path.py [--form flow-kote] [--as-in-match] --goal head --gens 20 --pop 60 --rng 1 --out <dir> [--victims standard,konrad,dmitri] [--gap 2.4] [--start <前の best.json か 候補の列.txt#名前>] [--sigma 0.3]

--as-in-match は、踏み込み・技を捨てる届き（ほかの技にも効く値）を動かさず、名簿の値のまま、ボットが詰めて出せる間合いの技だけを探す（試合の教育に入れる候補はこちらで作る）。

経路 = 構え → 引き（wind）→ 途中（mid）→ 的（hit）→ 抜き（past）→ 止め（end）。各所の握りの位置 [m]（ラボの枠: +X 左・+Y 上・+Z 前、首は Y +0.2 ほど）と、
刃の向き（方位 az: 0 前・負 右、上下 el [度]）、刃の返り（roll [度]）、胴・腰・脚。種類で分ける値は無く、どれも目標の時間変化。
"""
import argparse, collections, csv, json, math, os, re, subprocess, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.stdout.reconfigure(encoding='utf-8')
# 名前: (始めの値, 揺らす幅, 下限, 上限)。始めの値は教科書の首斬り（SwordForms.KatanaKubi）
P = {
    't_wind': (0.30, 0.06, 0.16, 0.6), 't_mid': (0.07, 0.02, 0.03, 0.2), 't_hit': (0.06, 0.02, 0.03, 0.2), 't_past': (0.07, 0.02, 0.03, 0.2), 't_end': (0.15, 0.03, 0.08, 0.3),
    'wx': (-0.32, 0.08, -0.6, 0.3), 'wy': (0.22, 0.08, -0.2, 0.6), 'wz': (0.04, 0.08, -0.2, 0.4),
    'hx': (0.0, 0.08, -0.4, 0.4), 'hy': (0.24, 0.08, -0.2, 0.6), 'hz': (0.46, 0.06, 0.1, 0.62),
    'px': (0.14, 0.08, -0.4, 0.5), 'py': (0.22, 0.08, -0.3, 0.6), 'pz': (0.42, 0.06, 0.05, 0.6),
    'az_w': (-88, 25, -180, 60), 'az_m': (-40, 20, -120, 60), 'az_h': (5, 20, -60, 80), 'az_p': (55, 20, -20, 150), 'az_e': (75, 20, 0, 170),
    'el_w': (15, 15, -60, 85), 'el_m': (15, 15, -60, 70), 'el_h': (15, 15, -60, 60), 'el_p': (5, 15, -70, 50),
    'roll_m': (0, 12, -60, 60), 'roll_h': (0, 12, -60, 60),
    'tw_w': (-0.60, 0.2, -1.4, 0.8), 'tw_h': (0.20, 0.2, -0.8, 1.2), 'hip_w': (-0.25, 0.15, -0.9, 0.5), 'hip_h': (0.35, 0.15, -0.5, 0.9),
    'lean': (0.14, 0.08, -0.2, 0.5), 'drop': (0.10, 0.05, 0.0, 0.3), 'shift': (0.16, 0.2, -0.6, 1.0),
    'reach': (0.10, 0.10, -0.4, 0.4), 'follow': (1.0, 0.15, 0.0, 1.5), 'overrun': (0.7, 0.15, 0.2, 1.5), 'approach': (1.0, 0.2, 0.2, 1.6),
}
N = list(P)
ONE_CUT = 1.6
MISS = re.compile(r'd([\d.]+) u\S+ r\S+ f\S+ v([\d.]+) e(\d+) x([\d.]+) @([\d.]+)')
DEATH = 10.0
NECK_JOULES = 120.0   # 首を断つ接触のエネルギーの目安 [J]（計測台で腕の質量なし 97 J、docs/ONE_CUT.md）
BLADE_KG = 0.4   # 首のそばの刃の実効質量の目安 [kg]


def axis(az, el):
    a, e = math.radians(az), math.radians(el)
    return np.array([math.sin(a) * math.cos(e), math.sin(e), math.cos(a) * math.cos(e)])


def move(v):
    """値 → 技ファイル（1 行の JSON）。刃の向きは、引き → 的の軸の動く面に立て、返り roll だけ軸のまわりに回す。"""
    t = np.cumsum([v['t_wind'], v['t_mid'], v['t_hit'], v['t_past'], v['t_end']])
    w, h, p = (np.array([v[k + c] for c in 'xyz']) for k in 'whp')
    m = w + (h - w) * 0.45
    ax = [axis(v['az_w'], v['el_w']), axis(v['az_m'], v['el_m']), axis(v['az_h'], v['el_h']), axis(v['az_p'], v['el_p']), axis(v['az_e'], v['el_p'])]
    n = np.cross(ax[1], ax[2]); n = n / np.linalg.norm(n) if np.linalg.norm(n) > 1e-4 else np.array([0, 1.0, 0])
    rolls = [v['roll_m'], v['roll_m'], v['roll_h'], v['roll_h'], 0]
    xyz = lambda a: {'x': round(float(a[0]), 4), 'y': round(float(a[1]), 4), 'z': round(float(a[2]), 4)}
    hand = []
    for ti, fist, a, r in zip(t, [w, m, h, p, p + (p - h) * 0.3], ax, rolls):
        s = np.cross(n, a); s = s / max(1e-6, np.linalg.norm(s))
        c, k = math.cos(math.radians(r)), math.sin(math.radians(r))
        s = s * c + np.cross(a, s) * k
        hand.append({'time': round(float(ti), 4), 'fist': xyz(fist), 'axis': xyz(a), 'side': xyz(s)})
    tw, th, te = (round(float(x), 4) for x in (t[0], t[2], t[4]))
    three = lambda f: [f(tw, 0), f(th, 1), f(te, 1)]
    cut = {'hand': hand, 'torso': three(lambda s, i: {'time': s, 'lean': round(0.04 + i * (v['lean'] - 0.04), 4), 'twist': round(v['tw_h' if i else 'tw_w'], 4)}),
           'hip': three(lambda s, i: {'time': s, 'hip': round(v['hip_h' if i else 'hip_w'], 4)}),
           'legs': three(lambda s, i: {'time': s, 'drop': round(v['drop'] if i else 0.03, 4), 'shift': round(v['shift'] if i else -0.03, 4)}), 'strikes': [th]}
    return {'id': FORM, 'kind': 'flow', 'cuts': [cut], 'gaps': []}


def unmove(row):
    """候補の 1 行（onecut --jobs）→ 値。move と tune の逆（前の探索の途中の候補から始めるため）。"""
    f = row.rstrip('\n').split('|'); c = json.loads(f[6])['cuts'][0]; H = c['hand']; a3 = lambda q: np.array([q[k] for k in 'xyz'])
    v = dict(zip(['t_wind', 't_mid', 't_hit', 't_past', 't_end'], np.diff([0] + [q['time'] for q in H])))
    for k, i in (('w', 0), ('h', 2), ('p', 3)): v |= {k + a: H[i]['fist'][a] for a in 'xyz'}
    ax = [a3(q['axis']) for q in H]
    for k, i in (('w', 0), ('m', 1), ('h', 2), ('p', 3), ('e', 4)):
        v['az_' + k] = math.degrees(math.atan2(ax[i][0], ax[i][2]))
        if k != 'e': v['el_' + k] = math.degrees(math.asin(np.clip(ax[i][1], -1, 1)))
    n = np.cross(ax[1], ax[2]); n = n / np.linalg.norm(n)
    for k, i in (('roll_m', 1), ('roll_h', 2)):
        s = np.cross(n, ax[i]); s = s / np.linalg.norm(s); v[k] = math.degrees(math.atan2(a3(H[i]['side']) @ np.cross(ax[i], s), a3(H[i]['side']) @ s))
    v |= {'tw_w': c['torso'][0]['twist'], 'tw_h': c['torso'][1]['twist'], 'lean': c['torso'][1]['lean'], 'hip_w': c['hip'][0]['hip'], 'hip_h': c['hip'][1]['hip'], 'drop': c['legs'][1]['drop'], 'shift': c['legs'][1]['shift']}
    return v | {k: float(x) for k, x in (q.split('=') for q in f[2].split(','))}


def begin(path):
    """始めの値: 値の JSON か、候補の列#名前。"""
    file, _, label = path.partition('#')
    if not label: return json.load(open(file, encoding='utf-8'))
    return unmove(next(l for l in open(file, encoding='utf-8') if l.startswith(label + '|')))


FORM = 'flow-kubi-giri'
PLANNED = 0.93   # 型の形の間合い [m] がこれより短い技は「内側の技」で、試合のボットが歩いて詰めて出す候補に入らない（weapons/katana.json の MinReach）
SHARED = ('overrun', 'approach')   # 型ごとでなく、使い手のどの技にも効く値
tune = lambda v: ','.join(f"{k}={v[k]:.3f}" for k in ('reach', 'follow') + SHARED if k in N)


def when(x, k):
    try: return float(x[k])
    except ValueError: return 1e9


def happened(x, goal):
    if goal == 'head': return x['headOff'] == '1' and when(x, 'headAt') <= ONE_CUT
    if goal == 'arm': return x['armOff'] == '1' and when(x, 'armAt') <= ONE_CUT
    return x['dead'] == '1' and when(x, 'deathAt') <= DEATH


PASS = re.compile(r'h(\S+) p\S+ v(\S+) e(\S+) x\S+ d\S+ @\S+ m(\S+)')


def near(x):
    """触れる直前の刃が首をどう通るか（onecut の neckPass）への点 0〜0.6: 面の高さ（首の付け根 = 脊髄の真ん中の 3 cm 下）・刃筋・接触のエネルギー ½ (刃 + 腕) v²。2639 振りの割合から（docs/ONE_CUT.md）。"""
    m = PASS.match(x['neckPass'])
    if not m: return 0.0
    h, v, e, behind = map(float, m.groups())
    energy = 0.5 * (BLADE_KG + behind) * v * v
    return 0.6 / (1 + ((h + 0.03) / 0.03) ** 2) * (0.1 + 0.9 * min(1, energy / NECK_JOULES) / (1 + (e / 15) ** 2))


def score(x, goal):
    s = 1.0 if happened(x, goal) else 0.0
    if goal == 'head' and not s: s = near(x) + 0.4 * (1 - float(x['neckLeft']))
    if goal == 'fatal' and not s: s = 0.3 * near(x) + 0.2 * (1 - float(x['neckLeft'])) + 0.2 * min(1, int(x['cells']) / 1500) + 0.25 * (x['armOff'] == '1')
    if goal == 'arm' and not s: s = 0.4 * min(1, sum(int(c) for c in re.findall(r'(?:Upper|Fore)arm\w*@\S+ \S+ \S+ \S+ c(\d+)', x['touches'], re.I)) / 60)
    s -= min(0.3, int(x['self']) / 200) + 0.2 * int(x['selfDown'])
    short = PLANNED + 0.01 - float(x['formRange']) if 'overrun' not in N else 0   # --as-in-match: 試合で出せない技は、いくら斬れても使えない
    return s if short <= 0 else 0.3 * s - short


def evaluate(pop, victims, gaps, folder, name):
    jobs, out = os.path.join(folder, name + '.txt'), os.path.join(folder, name + '.csv')
    rows = collections.defaultdict(list)
    for gap in gaps:
        with open(jobs, 'w', encoding='utf-8', newline='\n') as f:
            for i, v in enumerate(pop):
                for w in victims: f.write(f'{i:03}|{FORM}|{tune(v)}|none|{w}|1|{json.dumps(move(v), separators=(",", ":"))}\n')
        subprocess.run(['bash', 'tools/onecut_remote.sh', jobs, out, '--gap', str(gap), '--tune', 'textbook'], check=True, stdout=subprocess.DEVNULL)
        for x in csv.DictReader(l for l in open(out, encoding='utf-8') if not l.startswith('#')): rows[int(x['label'])].append(x)
    return [rows[i] for i in range(len(pop))]


def main():
    global FORM
    p = argparse.ArgumentParser()
    p.add_argument('--goal', default='head'); p.add_argument('--gens', type=int, default=20); p.add_argument('--pop', type=int, default=60); p.add_argument('--rng', type=int, default=1)
    p.add_argument('--victims', default='standard:2.4,konrad:2.2,dmitri:2.6,abel-navarrete:2.3,tsuyoshi:2.5,albert:2.4'); p.add_argument('--gaps', default='2.4'); p.add_argument('--start'); p.add_argument('--sigma', type=float, default=1.0); p.add_argument('--out', required=True)
    p.add_argument('--form', default=FORM); p.add_argument('--as-in-match', action='store_true')
    a = p.parse_args(); os.makedirs(a.out, exist_ok=True); FORM = a.form
    if a.as_in_match: N[:] = [k for k in N if k not in SHARED]
    r = np.random.default_rng(a.rng)
    start = {k: P[k][0] for k in N} | (begin(a.start) if a.start else {})
    scale, lo, hi = (np.array([P[k][i] for k in N], float) for i in (1, 2, 3))
    n, lam = len(N), a.pop; mu = lam // 2
    w = np.log(mu + 0.5) - np.log(np.arange(1, mu + 1)); w /= w.sum(); mue = 1 / (w ** 2).sum()
    cs, cc = (mue + 2) / (n + mue + 5), (4 + mue / n) / (n + 4 + 2 * mue / n)
    c1 = 2 / ((n + 1.3) ** 2 + mue); cmu = min(1 - c1, 2 * (mue - 2 + 1 / mue) / ((n + 2) ** 2 + mue)); damp = 1 + cs + 2 * max(0, math.sqrt((mue - 1) / (n + 1)) - 1)
    chi = math.sqrt(n) * (1 - 1 / (4 * n) + 1 / (21 * n * n))
    mean, sigma, C, ps, pc = np.array([start[k] for k in N], float) / scale, a.sigma, np.eye(n), np.zeros(n), np.zeros(n)
    best = (-9, None, 0)
    for g in range(a.gens):
        D, B = np.linalg.eigh(C); D = np.sqrt(np.maximum(D, 1e-12))
        Y = [B @ (D * r.standard_normal(n)) for _ in range(lam)]
        if g == 0: Y[0] = np.zeros(n)
        X = [np.clip((mean + sigma * y) * scale, lo, hi) for y in Y]
        pop = [dict(zip(N, map(float, x))) for x in X]
        rows = evaluate(pop, a.victims.split(','), [float(k) for k in a.gaps.split(',')], a.out, f'g{g}')
        S = np.array([np.mean([score(x, a.goal) for x in xs]) for xs in rows]); hits = [sum(happened(x, a.goal) for x in xs) for xs in rows]
        o = np.argsort(-S)
        if S[o[0]] > best[0]:
            best = (float(S[o[0]]), pop[o[0]], hits[o[0]])
            json.dump(best[1], open(os.path.join(a.out, 'best.json'), 'w'), indent=1)
        Ys = np.array([(X[i] / scale - mean) / sigma for i in o[:mu]]); y = w @ Ys; mean = mean + sigma * y
        ps = (1 - cs) * ps + math.sqrt(cs * (2 - cs) * mue) * (B @ ((B.T @ y) / D))
        hs = np.linalg.norm(ps) / math.sqrt(1 - (1 - cs) ** (2 * (g + 1))) < (1.4 + 2 / (n + 1)) * chi
        pc = (1 - cc) * pc + hs * math.sqrt(cc * (2 - cc) * mue) * y
        C = (1 - c1 - cmu) * C + c1 * np.outer(pc, pc) + cmu * (Ys.T * w) @ Ys; C = (C + C.T) / 2
        sigma *= math.exp(min(0.3, (cs / damp) * (np.linalg.norm(ps) / chi - 1)))
        x = rows[o[0]][0]
        print(f'g{g} 最良 {S[o[0]]:.3f}（起 {hits[o[0]]}/{len(rows[0])}）平均 {S.mean():.3f} 起きた条件 {sum(h > 0 for h in hits)} 全部で起 {sum(h == len(rows[0]) for h in hits)} σ{sigma:.2f} | これまで {best[0]:.3f} 起{best[2]} | '
              + ' / '.join(q['victim'][:4] + ' ' + q['neckMiss'] for q in rows[o[0]][:2]), flush=True)
    json.dump(dict(zip(N, map(float, np.clip(mean * scale, lo, hi)))), open(os.path.join(a.out, 'mean.json'), 'w'), indent=1)
    json.dump(move(best[1]), open(os.path.join(a.out, 'best.move.json'), 'w'), indent=1); print('最良', tune(best[1]))


if __name__ == '__main__': main()
