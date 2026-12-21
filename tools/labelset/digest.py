"""台帳から、1 本ごとの「体と物理の出来事の要約」を作る（ラベル・選んだ型・脳の経路・技の名前は入れない）。
目隠しの読み手（サブエージェント）に、コマの画像と一緒に渡すためのもの。
py -3 tools/labelset/digest.py <ラベルの場所>  →  <ラベルの場所>/digest/<id>.md

数の意味:
- 腕 = その選手の腕の長さ。位置は受け手の頭から見た（右・上・前）。
- 切っ先の速さ・前への速さ: 受け手自身の刀の切っ先の 0.1 s の動き [腕/s]。前 = 頭の向く方（ふつうは相手の方）。
- 構えの形との差: 切っ先・握りが「頭の上で刀を横にする受けの構え」の完成形からどれだけ離れているか [腕]。
  形が同じなら袈裟の振りかぶりでも小さくなる（守りの印ではない）。2 腕を超える握りは、腕が届かない = 剣が手に無い。
- 迫る速さ: 相手の切っ先が受け手の頭か胸へ近づく速さ [m/s]。
- 意識: 1 = はっきり、0 = 失っている。頭の高さ: 試合の始めとの差 [m]。
"""
import json, math, sys, os

COLORS = {0: '赤', 1: '青'}
WEAPONS = {'jin': '刀', 'konrad': 'ロングソード', 'edgar': '片手剣と盾'}


def load(path):
    return [json.loads(l) for l in open(path, encoding='utf-8')]


def digest(M, k):
    R = load(f"{M}{k['bout']}/{k['bout']}.defense.jsonl")
    a = k['attacker']; v = 1 - a
    st = next(r for r in R if r['kind'] == 'strike' and r.get('contact') and abs(r['contact'] - k['contact']) < 1e-3 and r['attacker'] == a)
    c = st['contact']
    names = {a: k['attackerName'], v: k['victim']}
    out = [f"受け手（打たれた側）: {COLORS[v]}のパンツ・{names[v]}（{WEAPONS.get(names[v], '?')}）",
           f"打ち手: {COLORS[a]}のパンツ・{names[a]}（{WEAPONS.get(names[a], '?')}）",
           f"問いの打ちが当たる・触れる時刻: {c:.2f} s（細かいコマの一覧の 10 枚目、粗い一覧の 10 枚目）", '']
    out.append('## 物理の出来事（当たる 1.5 s 前〜0.3 s 後。誰の刃が誰のどこへ・速さ）')
    clash = []
    for r in R:
        if r['kind'] != 'event' or not (c - 1.5 <= r['t'] <= c + 0.3): continue
        dt = r['t'] - c
        if r['event'] == '刃どうし':
            clash.append(dt); continue
        if r['event'] == '当たり':
            out.append(f"- {dt:+.2f} s: {names[r['attacker']]} の刃が {names[r['victim']]} の {r['part']} に当たった（{r['speed']:.1f} m/s）")
        else:
            who = r.get('victim'); out.append(f"- {dt:+.2f} s: {r['event']}（{names.get(who, who)}）")
    if clash:
        runs = []; s0 = p = clash[0]
        for x in clash[1:]:
            if x - p > 0.05: runs.append((s0, p)); s0 = x
            p = x
        runs.append((s0, p))
        for s0, p in runs:
            out.append(f"- {s0:+.2f}〜{p:+.2f} s: 刃どうし（武器と武器・盾）が触れていた")
    if len(out) and out[-1].startswith('##'): out.append('- なし')
    out += ['', '## 受け手の体（0.1 s ごと、最後の行は当たる直前の歩）',
            '| 当たるまで [s] | 意識 | 頭の高さ [m] | 切っ先の速さ [腕/s] | 切っ先の前への速さ | 構えの形との差 握り/切っ先 [腕] | 相手の切っ先が迫る速さ [m/s] |',
            '|---|---|---|---|---|---|---|']
    ss = [r for r in R if r['kind'] == 'sample' and r['side'] == v and 'consciousness' in r]
    h0 = ss[0]['headHeight']
    before = [s for s in ss if s['t'] < c - 1e-4]
    def near(t): return min(before, key=lambda s: abs(s['t'] - t))
    times = [c - 1.0 + 0.1 * i for i in range(10)] + [before[-1]['t']]
    for t in times:
        s = near(t); b = near(s['t'] - 0.1); dt = max(1e-3, s['t'] - b['t'])
        sp = math.dist(s['tip'], b['tip']) / dt; fw = (s['tip'][2] - b['tip'][2]) / dt
        eg = s.get('raisedErrGrip'); et = s.get('raisedErrTip')
        out.append(f"| {s['t'] - c:+.2f} | {s['consciousness']:.2f} | {s['headHeight'] - h0:+.2f} | {sp:.1f} | {fw:+.1f} | "
                   f"{'-' if eg is None else f'{eg:.2f}'}/{'-' if et is None else f'{et:.2f}'} | {s.get('closing', 0):.1f} |")
    sa = [r for r in R if r['kind'] == 'sample' and r['side'] == a and 'consciousness' in r and r['t'] < c - 1e-4]
    if sa:
        out.append(f"\n打ち手の意識（当たる直前）: {sa[-1]['consciousness']:.2f}、頭の高さ {sa[-1]['headHeight'] - sa[0]['headHeight']:+.2f} m")
    return '\n'.join(out) + '\n'


if __name__ == '__main__':
    M = sys.argv[1].rstrip('/') + '/'
    os.makedirs(M + 'digest', exist_ok=True)
    for k in json.load(open(M + 'key.json', encoding='utf-8')):
        open(f"{M}digest/{k['id']}.md", 'w', encoding='utf-8').write(digest(M, k))
        print(k['id'])
