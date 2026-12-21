"""ラベルの組（tools/labelset の key.json）の打ちを、刃の軌道の幾何（swinggeom）で 1 本ずつ読み、人の目のラベルと並べる。

py -3 tools/swinggeom/labelset.py <key.json> <geom の場所（<bout>/<bout>.geom.jsonl）> <human.txt> <出力の場所>
出力: <出力>/<id>.geom.{json,md,png} と <出力>/table.md（人の Q1・Q3・一言 と、幾何の分け・狙い・触れ・そらし・受け手の刃の向き）。
"""
import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
import swinggeom as sg

key, gdir, human, out = sys.argv[1:5]
os.makedirs(out, exist_ok=True)
H = {}
for line in open(human, encoding='utf-8'):
    if line[:1] == 'L':
        f = line.split(maxsplit=6)
        H[f[0]] = f
cache = {}
rows = []
for k in json.load(open(key, encoding='utf-8')):
    b = k['bout']
    if b not in cache:
        cache[b] = sg.load(os.path.join(gdir, b, b + '.geom.jsonl'))
    meta, frames, events = cache[b]
    sg._events[:] = events
    r = sg.analyze(meta, frames, events, k['contact'], k['attacker'])
    sg.attach_intent(r, os.path.join(gdir, b, b + '.geom.jsonl'), frames, events)
    r['id'] = k['id']
    base = os.path.join(out, k['id'])
    json.dump(r, open(base + '.geom.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(base + '.geom.md', 'w', encoding='utf-8').write(sg.words(r))
    sg.draw(r, frames, base + '.geom.png')
    h = H.get(k['id'], [k['id'], '?', '?', '?', '?', '?', ''])
    a0 = r['aim'][0]
    aim = a0['part'] if a0['hit_t'] is not None else f"届かない {a0['gap_m']:.2f}m"
    late = ''.join('入' if f['hit_t'] is not None else '・' for f in r['aim'][1:])
    act = r['actual']
    hit = (f"{act['hit']['part']} {act['hit']['speed']:.1f}" + (f" 上{act['hit']['local'][1]:+.1f}" if act['hit'].get('local') else '')) if act['hit'] else '-'
    touch = (act['touch']['with'] + (f" {act['touch']['on_victim_blade_from_guard']:.0%}" if act['touch']['on_victim_blade_from_guard'] is not None else '')) if act['touch'] else '-'
    dfl = f"{r['deflect']['angle_deg']:.0f}° {r['deflect']['speed_before']:.0f}→{r['deflect']['speed_after']:.0f}" if r['deflect'] else '-'
    own = ','.join(f"{x['t']:+.2f}" for x in act['victim_own_hits']) or '-'
    tow = '-' if r['victim_tip_toward_attacker_mps'] is None else f"{r['victim_tip_toward_attacker_mps']:+.1f}"
    cov = '-' if r['first_cover'] is None else f"{r['first_cover'] - r['contact']:+.2f}"
    seqs = ' '.join(f"{x['t']:+.2f}{x['what']}" for x in r['sequence'][:4]) or '-'
    mv = '-' if r['aimed_part_moved_m'] is None else f"{r['aimed_part_moved_m']:.2f}"
    rows.append(f"| {k['id']} | {h[1]} | {h[3]} | {r['outcome']} | {seqs} | {aim} | {late} | {hit} | {touch} | {dfl} | {cov} | {mv} | {tow} | {own} | {r['consciousness']['victim']:.2f}/{r['consciousness']['attacker']:.2f} | {('-' if not r.get('closing') else str(r['closing']['blade_mps'])+'/'+str(r['closing']['victim_mps']))} | {h[6].strip() if len(h) > 6 else ''} |")
hdr = ("| id | 人Q1 | 人Q3 | 幾何の分け | 触れた順 | 狙い（振り始めの体） | 0.4/0.2/0.1/0 s 前の体で | 当たり 部位 m/s | 触れ（受け手の刃の鍔から） | そらし 角 速さ | 覆い始め（当たる時から s） | 狙いの部位の動き m | 受け手の切っ先→打ち手 m/s | 受け手の当たり | 意識 受/打 | 詰め 刃/受け手 m/s | 人の一言 |\n"
       "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|")
open(os.path.join(out, 'table.md'), 'w', encoding='utf-8').write(hdr + '\n' + '\n'.join(rows) + '\n')
print(hdr); print('\n'.join(rows))
