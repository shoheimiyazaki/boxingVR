"""ラベルの打ちについて、台帳から答え（脳の経路で読む v1・体で読む v2）と体の記述量を出す。
py -3 tools/labelset/ledger_answers.py <ラベルの場所> > <ラベルの場所>/ledger.md（v2 の答えは <ラベルの場所>/v2.json にも書く）"""
import json, math, sys
M = sys.argv[1].rstrip('/') + '/'
key = json.load(open(M + 'key.json', encoding='utf-8'))
def load(f):
    S = {0: [], 1: []}; E = []; ST = []
    for l in open(f, encoding='utf-8'):
        r = json.loads(l)
        if r['kind'] == 'sample': S[r['side']].append(r)
        elif r['kind'] == 'event': E.append(r)
        elif r['kind'] == 'strike': ST.append(r)
    return S, E, ST
rows = []
for k in key:
    S, E, ST = load(f"{M}{k['bout']}/{k['bout']}.defense.jsonl")
    st = next(s for s in ST if s.get('contact') and abs(s['contact'] - k['contact']) < 1e-3 and s['attacker'] == k['attacker'])
    v = 1 - k['attacker']; c = st['contact']
    ss = [s for s in S[v] if s['t'] < c - 1e-4]
    pre = ss[-1]
    def at(dt):
        return min(ss, key=lambda s: abs(s['t'] - (c - dt)))
    b = at(0.05)
    sp = lambda key_: math.dist(pre[key_], b[key_]) / max(1e-3, pre['t'] - b['t'])
    # 上段の構えが完成した時刻（直前まで続いていた区間の始まり）
    t0 = None
    for s in reversed(ss):
        if s.get('raisedFormed'): t0 = s['t']
        else: break
    stand = S[v][0]['headHeight']
    p = pre['path']
    q1 = 'd' if pre['consciousness'] < 0.5 else {'技': 'b', '受けの枠': 'a', '構え': 'a', '外し': 'c'}.get(p, '?')
    q3 = 'a' if st.get('stopped') else ('b' if st['outcome'] in ('触れて入らず', '受けて入った') else 'c')
    rl = st.get('readLead'); dl = st.get('defendLead')
    q4 = 'a' if st.get('stopped') else ('b' if (dl or 0) > 0 or (rl or 0) > 0 else 'c')
    q5 = 'a' if pre['consciousness'] >= 0.7 else 'b'
    rows.append((k['id'], k['bout'], f"{c:.2f}", st['outcome'], p, f"{st.get('pathAge') or 0:.2f}", f"{sp('tip'):.1f}", f"{sp('grip'):.1f}",
                 f"{pre.get('raisedErrGrip') or float('nan'):.2f}/{pre.get('raisedErrTip') or float('nan'):.2f}", f"{t0:.2f}" if t0 else '×',
                 f"{pre['consciousness']:.2f}", f"{pre['headHeight'] - stand:+.2f}", f"{pre.get('closing', 0):.1f}", f"{rl:.2f}" if rl else '-', f"{dl:.2f}" if dl else '-',
                 f"{q1} {t0 and f'{t0:.2f}' or '×'} {q3} {q4} {q5}"))
print('| 動画 | 試合 | 時刻 | 結果 | 経路（脳） | 続いた [s] | 切っ先の速さ [腕/s] | 握りの速さ | 上段の完成形との差 握り/切っ先 | 上段の完成 | 意識 | 頭の高さ（始めとの差 m） | 迫る [m/s] | 読み [s] | 守り [s] | 台帳 v1 の答え |')
print('|' + '---|' * 16)
for r in rows: print('| ' + ' | '.join(r) + ' |')

# ---- v2（体で読む。人のラベルを見る前に決めた定義、2026-12-21） ----
# Q1: b = 受け手の刃が相手の体に当たったのが接触の 0.25 s 前から 0.03 s 後まで、または切っ先が前へ 6 腕/s 以上で動いていた（振り）
#     d = 意識 < 0.5、または握りが上段の構えの目標から 2 腕より遠い（腕が届かない = 剣を持っていない）
#     a = 上段の構えができている、または受けの枠・構えの経路が 0.1 s 以上続いた（サーボの遅れより長く）
#     c = 外しの経路が 0.1 s 以上続いた。どれでもなければ ?
# Q2: 上段の構えの完成（v1 と同じ）
# Q3: 接触の ±0.03 s に刃どうしの出来事 → 止めた（迫る刃 ≥ 2 m/s で入らず）なら a、他は b。無ければ c
# Q4: Q3 が a なら a。接触の 0.4 s 前から上段の完成形との差（切っ先）が 0.3 腕以上縮んだ、または読みが 0.1 s 以上前なら b。他は c
# Q5: 意識 < 0.7 なら b
import json as _j
out2 = []
print('\n## v2（体で読む）\n')
print('| 動画 | 自分の当たり（接触との差 s） | 切っ先の前への速さ [腕/s] | 剣を持つ | 守りの経路が続いた [s] | 上段の差の縮み（0.4 s） | 刃どうし（±0.03 s） | v2 の答え |')
print('|' + '---|' * 8)
for k in key:
    R = [_j.loads(l) for l in open(f"{M}{k['bout']}/{k['bout']}.defense.jsonl", encoding='utf-8')]
    c = k['contact']; v = 1 - k['attacker']; a_ = k['attacker']
    st = next(r for r in R if r['kind'] == 'strike' and r.get('contact') and abs(r['contact'] - c) < 1e-3 and r['attacker'] == a_)
    c = st['contact']  # 鍵の時刻は丸めてある。丸めた値だと接触の歩そのものが入る
    ss = [r for r in R if r['kind'] == 'sample' and r['side'] == v and r['t'] < c - 1e-4]
    pre = ss[-1]
    at = lambda dt: min(ss, key=lambda s: abs(s['t'] - (c - dt)))
    b1 = at(0.1)
    dtt = max(1e-3, pre['t'] - b1['t'])
    fwd = (pre['tip'][2] - b1['tip'][2]) / dtt
    sp = math.dist(pre['tip'], b1['tip']) / dtt
    ownhits = [r['t'] - c for r in R if r['kind'] == 'event' and r['event'] == '当たり' and r['attacker'] == v and c - 0.25 <= r['t'] <= c + 0.03]
    clash = [r for r in R if r['kind'] == 'event' and r['event'] == '刃どうし' and abs(r['t'] - c) <= 0.03]
    holding = (pre.get('raisedErrGrip') or 0) <= 2.0
    # 守りの経路がいつから続いているか
    g = 0.0
    for s in reversed(ss):
        if s['path'] == pre['path']: g = pre['t'] - s['t']
        else: break
    formed = bool(pre.get('raisedFormed'))
    e0 = at(0.4).get('raisedErrTip'); e1 = pre.get('raisedErrTip')
    shrink = (e0 - e1) if (e0 is not None and e1 is not None) else 0.0
    if pre['consciousness'] < 0.5 or not holding: q1 = 'd'
    elif ownhits or (sp >= 6 and fwd > 0): q1 = 'b'
    elif formed or (pre['path'] in ('受けの枠', '構え') and g >= 0.1): q1 = 'a'
    elif pre['path'] == '外し' and g >= 0.1: q1 = 'c'
    else: q1 = '?'
    t0 = None
    for s in reversed(ss):
        if s.get('raisedFormed'): t0 = s['t']
        else: break
    stopped = st['outcome'] == '触れて入らず' and pre.get('closing', 0) >= 2.0
    q3 = ('a' if stopped else 'b') if clash else 'c'
    rl = st.get('readLead') or 0
    q4 = 'a' if q3 == 'a' else ('b' if shrink >= 0.3 or rl >= 0.1 else 'c')
    q5 = 'a' if pre['consciousness'] >= 0.7 else 'b'
    ans = f"{q1} {t0 and f'{t0:.2f}' or '×'} {q3} {q4} {q5}"
    out2.append({'id': k['id'], 'v2': ans})
    print(f"| {k['id']} | {', '.join(f'{x:+.2f}' for x in ownhits) or '-'} | {fwd:+.1f}（速さ {sp:.1f}） | {'○' if holding else '×'} | {pre['path']} {g:.2f} | {shrink:+.2f} | {len(clash)} | {ans} |")
_j.dump(out2, open(M + 'v2.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
