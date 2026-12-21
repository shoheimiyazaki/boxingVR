"""守りの台帳の summary_*.md を種ごとに足し合わせる（数えの表と感度の表だけ。分布は種ごとの表を見る）。
py -3 merge.py off u1 > merged.md"""
import re, sys, collections
HEAD = {}
def tables(path):
    cur = None; out = collections.OrderedDict()
    for line in open(path, encoding='utf-8'):
        if line.startswith('| 組 | 数 |'):
            cur = '判定'; out[cur] = collections.OrderedDict()
            HEAD['cols'] = [c.strip() for c in line.strip().strip('|').split('|')][2:]
            continue
        m = re.match(r'\| ((?:頭へ上から|刃で止めた).*?): 許容値 \|', line)
        if m: cur = m.group(1); out[cur] = collections.OrderedDict(); continue
        if not line.startswith('|') or line.startswith('|---'):
            if not line.startswith('|'): cur = None if cur and not line.strip() == '' else cur
            continue
        if cur is None: continue
        cells = [c.strip() for c in line.strip().strip('|').split('|')]
        if cells[0] == '組' or '許容値' in cells[0]: continue
        nums = [int(re.match(r'-?\d+', c).group()) if re.match(r'-?\d+', c) else 0 for c in cells[1:]]
        if cur != '判定': nums = nums[1:]  # 今の値の欄を除く
        key = cells[0]
        if cur != '判定': key = f'{cells[0]} ({cells[1]})'
        out[cur][key] = nums
    return out
for case in sys.argv[1:]:
    tot = collections.OrderedDict()
    for seed in ('9001', '9101', '9201'):
        for t, rows in tables(f'summary_{case}_{seed}.md').items():
            dst = tot.setdefault(t, collections.OrderedDict())
            for k, v in rows.items():
                dst[k] = [a + b for a, b in zip(dst.get(k, [0] * len(v)), v)]
    print(f'## {case}（種 9001・9101・9201 の合計、144 試合）\n')
    cols = HEAD['cols']
    print('| 組 | 数 | ' + ' | '.join(cols) + ' |\n|---|---:|' + '---:|' * len(cols))
    for k, v in tot['判定'].items():
        n = v[0]
        print(f'| {k} | {n} | ' + ' | '.join(f'{x}（{100*x/n:.0f}%）' if n else '-' for x in v[1:]) + ' |')
    print()
    for t, rows in tot.items():
        if t == '判定': continue
        print(f'| {t} | ×0.5 | ×0.75 | ×1 | ×1.5 | ×2 |\n|---|---:|---:|---:|---:|---:|')
        for k, v in rows.items(): print(f'| {k} | ' + ' | '.join(map(str, v)) + ' |')
        print()
