"""weaponexcitement の出力（--events 1）を、案ごとに集計する。使い方: py -3 agg.py ラベル=ファイルの型（{s} が種）... （種は 9001・9101・9201）。
頭へ上から決まった決着の数・初撃・面白さの平均・被害者別を出す（u1_match_2026-12-21/agg2.py と同じ数え方）。"""
import re, sys, collections, statistics

SEEDS = ('9001', '9101', '9201')


def load(path):
    t = open(path, encoding='utf-8').read()
    rows = []
    for l in t.split('\n'):
        m = re.match(r'\| (\w+) \| (\w+) \| (\d+) \| ([\d.]+) \|.*\| ([\d.]+) \| (○| ) \| (\w+) \|$', l)
        if m:
            rows.append((m.group(1), m.group(2), int(m.group(3)), float(m.group(4)), float(m.group(5)), m.group(6) == '○', m.group(7)))
    st = collections.Counter()
    per = collections.defaultdict(collections.Counter)
    for b in re.split(r'### ', t)[1:]:
        ls = [l for l in b.split('\n') if '決着の打ち' in l]
        if not ls:
            continue
        m = re.search(r'決着の打ち\s+(\S+)\s+部位 (\S+) 上から (-?[\d.]+) 速さ ([\d.]+) 守り中 (\d) 受けの試み (\d+) 被弾の番号 (\d+)', ls[-1])
        if not m:
            continue
        who, part, down, sp, df, bl, idx = m.groups()
        head = part in ('Head', 'Neck')
        over = float(down) > 0.5
        for k, c in ((who, per[who]), ('all', st)):
            c['決着'] += 1
            c['頭'] += head
            c['頭へ上から'] += head and over
            c['初撃で頭へ上から'] += (idx == '1' and head and over)
            c['守り中'] += df == '1'
            c['受けの試み'] += int(bl) > 0
    return rows, st, per


for arg in sys.argv[1:]:
    label, pattern = arg.split('=', 1)
    tot = collections.Counter()
    per = collections.defaultdict(collections.Counter)
    exc = []
    n = fin = 0
    win = collections.Counter()
    for s in SEEDS:
        try:
            rows, st, p = load(pattern.format(s=s))
        except FileNotFoundError:
            continue
        tot.update(st)
        for k, c in p.items():
            per[k].update(c)
        exc += [r[3] for r in rows]
        n += len(rows)
        fin += sum(r[5] for r in rows)
        for r in rows:
            win[r[6]] += 1
    if not n:
        print(label, '（まだ無い）')
        continue
    print(f"{label}: 試合 {n} 決着 {fin} 頭へ上から {tot['頭へ上から']} 初撃 {tot['初撃で頭へ上から']} 守り中 {tot['守り中']} 面白さ {statistics.mean(exc):.1f}  被害者別 " +
          ' '.join(f"{k}={per[k]['頭へ上から']}" for k in ('jin', 'konrad', 'edgar')) + f"  勝ち {dict(win)}")
