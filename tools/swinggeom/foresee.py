"""先読みの模型を比べる: 今までの動きだけから打つ物の道を HORIZON 秒延ばし、体に入るかを言う。答えは実際に通った道（受け手の体は今の形で止める）。

py -3 tools/swinggeom/foresee.py <x.geom.jsonl>...
歩ごとに 予測 × 答え を数える。適合率（入ると言って本当に入った割合）と再現率（入る道のうち言えた割合）、F1、入った打ちで最後まで続けて言えた始まり（当たる何秒前）。
どれか 1 つの模型を選ぶのは適合率と再現率の両方を見て（早く言うだけなら誤りを増やせばできる）。選んだ物は MODEL に置き、intent.threat_seen が使う。
"""
import glob, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(__file__))
import swinggeom as sg

HORIZON = 0.25
STEPS = 16
MODEL = 'grip+a'   # 手元はまっすぐ、刃は手元のまわりに角加速度つきで回る（docs/WEAPON_DEFENSE.md §35.1 の比べ）


def rot(axis_angle):
    """回転ベクトルの列 (n, 3) → 行列 (n, 3, 3)。"""
    th = np.linalg.norm(axis_angle, axis=1)
    k = axis_angle / np.where(th > 1e-9, th, 1)[:, None]
    K = np.zeros((len(th), 3, 3))
    K[:, 0, 1], K[:, 0, 2], K[:, 1, 0], K[:, 1, 2], K[:, 2, 0], K[:, 2, 1] = -k[:, 2], k[:, 1], k[:, 2], -k[:, 0], -k[:, 1], k[:, 0]
    return np.eye(3) + np.sin(th)[:, None, None] * K + (1 - np.cos(th))[:, None, None] * (K @ K)


def omega(w0, w1, dt):
    """線分の軸の角速度（軸まわりの回りは見えないので 0）。"""
    u0, u1 = w0['tip'] - w0['guard'], w1['tip'] - w1['guard']
    u0, u1 = u0 / (np.linalg.norm(u0) + 1e-9), u1 / (np.linalg.norm(u1) + 1e-9)
    c = np.cross(u0, u1); s = np.linalg.norm(c)
    return c / (s + 1e-12) * np.arctan2(s, float(u0 @ u1)) / dt


def predict(model, ws, dt, horizon=HORIZON):
    """ws: 直近の線分（古い → 新しい、3 つ以上）。返すのは (秒, 鍔, 先) の列。"""
    w0, wa, wb = ws[-3], ws[-2], ws[-1]
    s = np.linspace(0, horizon, STEPS)[:, None]
    vg, vt = (wb['guard'] - wa['guard']) / dt, (wb['tip'] - wa['tip']) / dt
    if model == 'lin':
        g, t = wb['guard'] + vg * s, wb['tip'] + vt * s
    elif model == 'acc':
        ag, at = (wb['guard'] - 2 * wa['guard'] + w0['guard']) / dt ** 2, (wb['tip'] - 2 * wa['tip'] + w0['tip']) / dt ** 2
        g, t = wb['guard'] + vg * s + ag * s * s / 2, wb['tip'] + vt * s + at * s * s / 2
    else:
        om, om0 = omega(wa, wb, dt), omega(w0, wa, dt)
        r = wb['tip'] - wb['guard']
        prog = s
        if model.endswith('+a'):    # 角速度の変わり（軸の向きの成分）も続くとする。止まった後に戻りはしない
            al = float((om - om0) @ om) / (float(om @ om) + 1e-9) / dt
            prog = s + al * s * s / 2
            if al < 0: prog = np.where(s < -1 / al, prog, -1 / al / 2)
        R = rot(om[None] * prog)
        if model.startswith('grip'):     # 手元はまっすぐ、刃は手元のまわりに回り続ける
            g = wb['guard'] + vg * s
        else:                            # screw: 手元の速度も同じ角速度で回る（腕ごとの弧）
            ds = np.diff(prog, axis=0, prepend=np.zeros((1, 1)))
            g = wb['guard'] + np.cumsum(np.einsum('nij,j->ni', R, vg) * ds, axis=0)
        t = g + np.einsum('nij,j->ni', R, r)
    return [(float(s[i, 0]), g[i], t[i]) for i in range(STEPS)]


MODELS = ['lin', 'acc', 'grip', 'grip+a', 'screw', 'screw+a']


def truth_path(fr, a, i, t_end, extend):
    """歩 i から実際に通った道（触れた後は触れる直前の速度で延ばす）。HORIZON 秒まで。"""
    t = fr[i]['t']
    return [x for x in sg.path(fr, a, t, t_end, extend=extend) if x[0] <= t + HORIZON + 1e-6]


def main(paths):
    n = {m: np.zeros((2, 2), int) for m in MODELS}
    lead = {m: [] for m in MODELS}
    by_tool = {}
    for p in paths:
        meta, frames, events = sg.load(p)
        for T, a, end, _, tool in sg.strikes(frames, events):
            r = sg.analyze(meta, frames, events, T, a, tool=tool, until=end)
            if '押し当て' in r['outcome'] or '引けない' in r['outcome']: continue
            fr = sg.with_tool(frames, a, r['tool']); v = 1 - a
            i1 = sg.at(fr, r['contact']); i0 = max(2, sg.at(fr, r['contact'] - 0.5))
            said = {m: [] for m in MODELS}
            for i in range(i0, i1):
                ws = [fr[j]['f'][a]['w'] for j in (i - 2, i - 1, i)]
                if None in ws: continue
                parts = fr[i]['f'][v]['parts']
                true = sg.first_body_hit(truth_path(fr, a, i, r['contact'], 0.12), parts)[0] is not None
                for m in MODELS:
                    ok = sg.first_body_hit(predict(m, ws, fr[i]['t'] - fr[i - 1]['t']), parts)[0] is not None
                    n[m][int(ok), int(true)] += 1; said[m].append((fr[i]['t'], ok))
                    by_tool.setdefault(sg.noun(r), {}).setdefault(m, np.zeros((2, 2), int))[int(ok), int(true)] += 1
            if r['actual']['hit'] is not None:
                for m in MODELS:
                    st = None
                    for t, ok in said[m]: st = (st if st is not None else t) if ok else None
                    lead[m].append(0.0 if st is None else r['contact'] - st)
    def line(m, c, l=None):
        pr, rc = c[1, 1] / max(1, c[1].sum()), c[1, 1] / max(1, c[:, 1].sum())
        return f"| {m} | {pr:.0%} | {rc:.0%} | {2 * pr * rc / max(1e-9, pr + rc):.2f} |" + (f" {np.median(l):.3f} | {np.mean(np.array(l) == 0):.0%} |" if l else '')
    print(f"歩 {n['lin'].sum()}、入った打ち {len(lead['lin'])}\n\n| 模型 | 適合率 | 再現率 | F1 | 続けて言えた始まりの中央値 s 前 | 最後まで言えない |\n|---|---:|---:|---:|---:|---:|")
    for m in MODELS: print(line(m, n[m], lead[m]))
    for k, d in by_tool.items():
        print(f"\n{k}（歩 {d['lin'].sum()}）\n| 模型 | 適合率 | 再現率 | F1 |\n|---|---:|---:|---:|")
        for m in MODELS: print(line(m, d[m]))


if __name__ == '__main__':
    main([q for p in sys.argv[1:] for q in glob.glob(p)])
