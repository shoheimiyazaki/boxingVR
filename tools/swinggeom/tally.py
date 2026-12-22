"""*.survey.jsonl を選手ごとに数える: 攻めがどの段で決まったか、受けがどの段で決まったか、技ごとの数。前後の比べもする。

py -3 tools/swinggeom/tally.py <場所> [--out tally.md] [--who jin]
py -3 tools/swinggeom/tally.py <前の場所> --compare <後の場所> [--out compare.md]
<場所> は *.survey.jsonl のある場所（下の階層も見る）。
割合の区間は 95%。同じ試合の打ちは似るので、打ちでなく試合を単位に引き直す（ブートストラップ、種は固定）。
受けの集計は、受け手に意識があり倒れていない打ちだけ。
剣士の脳はいつも「技・構え・受けの枠・外し」のどれかなので、剣士の「決めていない」は「自分の技の最中」と同じ意味（288 試合で技は時間の 66%）。
"""
import collections, glob, json, os, sys
import numpy as np

ATTACK = ['入った', '受けられた', 'かわされた', '命令が届かない', '体が命令どおり行かない', '道が外れた（命令は不明）', '削れない当たり', '振れていない']
DEFENSE = ['受けた', 'かわした', '相手が外した', '触れただけ', 'ふさいだが入った', '置き所', '命令が別', '体が届かない', '決めるのが遅い', '決めていない', '見えない']
AREA = {'頭・首': ['Head', 'Chin', 'Temple', 'Neck'], '胴': ['Body', 'Chest', 'Abdomen', 'Pelvis', 'Heart', 'Liver', 'SolarPlexus'],
        '腕': ['Shoulder', 'UpperArm', 'Elbow', 'Forearm', 'Guard', 'Hand'], '脚': ['Thigh', 'Knee', 'Shin', 'Leg', 'Foot']}
MIN_N = 5    # 技の表に出す打ちの数の下限（少ない技は「ほか」にまとめず、数だけ末尾に書く）


def read(place):
    files = sorted(glob.glob(os.path.join(place, '**', '*.survey.jsonl'), recursive=True)) if os.path.isdir(place) else [place]
    rows = [json.loads(l) for f in files for l in open(f, encoding='utf-8')]
    if not files: raise SystemExit(f'{place}: *.survey.jsonl がありません（先に survey.py か strikes.py）')
    return rows


def split(rows):
    """(打ちの行, 試合の行)。"""
    return [r for r in rows if r.get('kind') != 'bout'], [r for r in rows if r.get('kind') == 'bout']


def volume(rows, bouts, f):
    """手数・当たった所・倒し倒されを、相手の側と並べる（段の割合が良くても、手数が少ない・頭へ行かないことがある）。"""
    mine = [(b, b['names'].index(f)) for b in bouts if f in b['names']]
    if not mine: return []
    L = ['| | 自分 | 相手 |', '|---|---:|---:|']
    minutes = [sum(b['up_s'][s if own else 1 - s] for b, s in mine) / 60 for own in (True, False)]
    A = [attacks([r for r in rows if r['attacker'] == f]), attacks([r for r in rows if r['victim'] == f])]
    L.append('| 出した技 / 立っている 1 分 | ' + ' | '.join(f'{len(x) / max(m, 1e-9):.0f}' for x, m in zip(A, minutes)) + ' |')
    L.append('| 入った打ち / 立っている 1 分 | ' + ' | '.join(f"{sum(bool(r['part']) for r in x) / max(m, 1e-9):.0f}" for x, m in zip(A, minutes)) + ' |')
    for k, parts in AREA.items():
        L.append(f'| 入った打ちのうち {k} | ' + ' | '.join(f"{sum(r['part'] in parts for r in x) / max(1, sum(bool(r['part']) for r in x)):.0%}" for x in A) + ' |')
    L.append('| 倒した回数 | ' + ' | '.join(str(sum(b['downs'][1 - s if own else s] for b, s in mine)) for own in (True, False)) + ' |')
    if any(sum(b['boxer_guard_s']) for b, _ in mine):
        L.append('| 守りを出していた時間（ボクサーだけ） | ' + ' | '.join(f"{sum(b['boxer_guard_s'][s if own else 1 - s] for b, s in mine) / 60 / max(m, 1e-9):.0%}" for own, m in zip((True, False), minutes)) + ' |')
    return L + ['']


def share_boot(rows, key, names, n=1000, seed=1):
    """試合を単位に引き直した、区分ごとの割合の標本 (n, 区分)。"""
    bouts = sorted({r['bout'] for r in rows})
    M = np.zeros((len(bouts), len(names)))
    ix = {b: i for i, b in enumerate(bouts)}; jx = {k: j for j, k in enumerate(names)}
    for r in rows: M[ix[r['bout']], jx[r[key]]] += 1
    pick = np.random.default_rng(seed).integers(0, len(bouts), (n, len(bouts)))
    s = M[pick].sum(axis=1)
    return s / np.maximum(1, s.sum(axis=1, keepdims=True))


def med(rows, key):
    x = [r[key] for r in rows if r.get(key) is not None]
    return '-' if not x else f'{np.median(x):.2f}'


def shares(rows, key, names):
    n = len(rows); c = collections.Counter(r[key] for r in rows)
    if not n: return ['（打ちなし）']
    b = np.percentile(share_boot(rows, key, names), [2.5, 97.5], axis=0)
    return ['| 段 | 本 | 割合 | 95% 区間 |', '|---|---:|---:|---|'] + [f'| {k} | {c[k]} | {c[k] / n:.0%} | {b[0, j]:.0%}〜{b[1, j]:.0%} |' for j, k in enumerate(names) if c[k]]


def attacks(rows): return [r for r in rows if r['tech'] != '-']


def defended(rows): return [r for r in rows if r['victim_ok']]


def report(rows, who=None):
    rows, bouts = split(rows)
    L = [f"# 打ちの集計: {len({r['bout'] for r in rows})} 試合・{len(rows)} 本", '', '段の意味は docs/WEAPON_DEFENSE.md §34〜35。1 本ずつは *.survey.md、図は swinggeom.py。', '']
    for f in sorted({r['attacker'] for r in rows} | {r['victim'] for r in rows}):
        if who and f not in who: continue
        every = [r for r in rows if r['attacker'] == f]; A = attacks(every); D = defended([r for r in rows if r['victim'] == f])
        landed = [r for r in A if r['part']]; got = [r for r in D if r['part']]
        L += [f'## {f}', ''] + volume(rows, bouts, f) + [f'### 攻め（{len(A)} 本、{len({r["bout"] for r in A})} 試合）', ''] + shares(A, 'attack_stage', ATTACK)
        L += ['', f"当たった打ち {len(landed)} 本の中央値: 速さの山 {med(landed, 'peak_mps')} m/s、当てた速さ {med(landed, 'contact_mps')} m/s、打つ物の当てた所 {med(landed, 'on_tool')}（0 = 根元、1 = 先）。命令が届かない打ちの足りない距離 {med([r for r in A if r['attack_stage'] == '命令が届かない'], 'command_gap_m')} m", '']
        loose = [r for r in every if r['tech'] == '-']
        L += [f"技でない動き（組み・守りの手・技の終わりの流れ）で触れた・振ったもの {len(loose)} 本（うち入った {sum(bool(r['part']) for r in loose)}）は、上の表に入れていない。", '']
        tech = collections.defaultdict(list)
        for r in A: tech[r['tech']].append(r)
        many = sorted((k for k in tech if len(tech[k]) >= MIN_N), key=lambda k: -len(tech[k]))
        if many:
            L += ['| 技 | 本 | 入った | 受けられた | かわされた | 命令が届かない | 体が行かない | ほか（削れない・振れていない） | 当てた速さ m/s |', '|---|---:|---:|---:|---:|---:|---:|---:|---:|']
            for k in many:
                c = collections.Counter(r['attack_stage'] for r in tech[k]); n = len(tech[k])
                L.append(f'| {k} | {n} | ' + ' | '.join(f'{c[x] / n:.0%}' for x in ATTACK[:5]) + f" | {sum(c[x] for x in ATTACK[5:]) / n:.0%} | {med([r for r in tech[k] if r['part']], 'contact_mps')} |")
            few = [k for k in tech if len(tech[k]) < MIN_N]
            if few: L.append(f'\n{MIN_N} 本未満の技（割合は出さない）: ' + '、'.join(f'{k} {len(tech[k])}' for k in few))
        L += ['', f'### 受け（意識があり立っている時に打たれた {len(D)} 本。相手の技でない動きの触れも含む）', ''] + shares(D, 'defense_stage', DEFENSE)
        kinds = collections.defaultdict(list)
        for r in D: kinds[r.get('defense') or '守りを出していない'].append(r)
        L += ['', '| 当たる時に出していた守り | 打たれた本 | 体へ入った |', '|---|---:|---:|'] + [f"| {k} | {len(x)} | {sum(bool(r['part']) for r in x) / len(x):.0%} |" for k, x in sorted(kinds.items(), key=lambda kv: -len(kv[1]))]
        L += ['', f"入った打ち {len(got)} 本の中央値: 振りの長さ {med(got, 'swing_s')} s、見えた {med(got, 'seen_s')} s 前、守りを決めた {med(got, 'decided_s')} s 前、要る時間 {med(got, 'need_s')} s（刃を持つ受け手だけ）", '']
    return '\n'.join(L) + '\n'


def compare(before, after, who=None):
    (before, bb), (after, ba) = split(before), split(after)
    L = [f"# 前後の比べ: 前 {len({r['bout'] for r in before})} 試合 {len(before)} 本 → 後 {len({r['bout'] for r in after})} 試合 {len(after)} 本", '',
         '差の区間は 95%（試合を単位に引き直し）。★ = 区間が 0 をまたがない。見ている段が多いので、★ 1 つだけでは決めず、使っていない種で比べ直す（CLAUDE.md §1.8）。', '']
    for f in sorted({r['attacker'] for r in before} & {r['attacker'] for r in after}):
        if who and f not in who: continue
        L += [f'## {f}', '', '| 側 | 段 | 前 | 後 | 差 | 95% 区間 | |', '|---|---|---:|---:|---:|---|---|']
        for side, key, names, sel in (('攻め', 'attack_stage', ATTACK, lambda R: attacks([r for r in R if r['attacker'] == f])), ('受け', 'defense_stage', DEFENSE, lambda R: defended([r for r in R if r['victim'] == f]))):
            x, y = sel(before), sel(after)
            if not x or not y: continue
            bx, by = share_boot(x, key, names, seed=1), share_boot(y, key, names, seed=2)
            lo, hi = np.percentile(by - bx, [2.5, 97.5], axis=0)
            for j, k in enumerate(names):
                p, q = np.mean([r[key] == k for r in x]), np.mean([r[key] == k for r in y])
                if p or q: L.append(f"| {side} | {k} | {p:.0%} | {q:.0%} | {(q - p) * 100:+.0f} 点 | {lo[j] * 100:+.0f}〜{hi[j] * 100:+.0f} | {'★' if lo[j] > 0 or hi[j] < 0 else ''} |")
        L += ['', '前:', ''] + volume(before, bb, f) + ['後:', ''] + volume(after, ba, f)
    return '\n'.join(L) + '\n'


if __name__ == '__main__':
    args = sys.argv[1:]
    def opt(n):
        if n not in args: return None
        k = args.index(n); v = args[k + 1]; del args[k:k + 2]; return v
    out, who, other = opt('--out'), opt('--who'), opt('--compare')
    if not args: raise SystemExit(__doc__)
    who = who.split(',') if who else None
    text = compare(read(args[0]), read(other), who) if other else report(read(args[0]), who)
    if out: open(out, 'w', encoding='utf-8').write(text)
    sys.stdout.reconfigure(encoding='utf-8'); print(text)
