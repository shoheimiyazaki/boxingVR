"""守りの層を、来る刃の向き × 相手で割る。py -3 bydir.py <場所> ..."""
import collections, os, sys
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..', 'tools', 'swinggeom')); import tally
sys.stdout.reconfigure(encoding='utf-8')
r = [x for d in sys.argv[1:] for x in tally.split(tally.read(d))[0]]
X = [x for x in r if x['attacker'] != 'jin' and x['victim_ok'] and x['tool'] == 'blade' and x['tech'] != '-' and x.get('blow') and x['defense_stage'] != '武器を失っていた' and x['outcome'][:4] not in ('道が外れ', 'かわした')]
m = lambda S, k: np.median([x[k] for x in S if x.get(k) is not None]) if any(x.get(k) is not None for x in S) else float('nan')
for b in ('上から', '横から', '下から'):
    for o in ('konrad', 'edgar', 'sean', 'daichi'):
        S = [x for x in X if x['blow'] == b and x['attacker'] == o]
        if len(S) < 8: continue
        c = collections.Counter((x['broken_layer'] or '守り無し')[:5] for x in S if x['part']); n = sum(c.values())
        print(f"{b} {o}: {len(S)} 本 入った {np.mean([bool(x['part']) for x in S]):.0%} 頭 {np.mean([x['part'] in tally.AREA['頭・首'] for x in S]):.0%} | " + ' '.join(f'{k} {v / max(1, n):.0%}' for k, v in c.most_common(5)) + f" | 読み 線 {m(S, 'read_gap_m'):.2f} 時刻 {m(S, 'read_time_s'):+.2f} 命令 {m(S, 'command_off_m'):.2f} 刀 {m(S, 'blade_off_m'):.2f} 触れ {np.mean([x['touch'] == '刃' for x in S]):.0%} 体から {m(S, 'touch_from_body_m'):.2f} 胸 {m(S, 'chest_dist_m'):.2f} 速さ {m(S, 'peak_mps'):.0f}")
