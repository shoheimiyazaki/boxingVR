"""人・Claude の目・台帳 v1・v2 の答えの一致を問いごとに出す。py -3 tools/labelset/compare.py <ラベルの場所> [人の答え.txt]
答えの書式は 1 行 1 本: `L01 b × c c a 一言`（? は「分からない」で数えない。'a?' のような迷いは文字だけ取る）。"""
import json, re, sys, os, itertools
M = sys.argv[1].rstrip('/') + '/'
Q = ['Q1 何をしていた', 'Q2 構えの完成', 'Q3 刃どうし', 'Q4 反応', 'Q5 意識']

def parse_line(line):
    t = line.split()
    if len(t) < 6 or not re.fullmatch(r'L\d\d', t[0]): return None
    return t[0], t[1:6]

def read_txt(path):
    d = {}
    for line in open(path, encoding='utf-8'):
        if line.startswith('#'): continue
        p = parse_line(line)
        if p: d[p[0]] = p[1]
    return d

def read_txt_any(path):
    d = {}
    for line in open(path, encoding='utf-8'):
        t = line.split()
        if len(t) >= 6 and re.fullmatch(r'[A-Z]\d\d', t[0]): d[t[0]] = t[1:6]
    return d

def norm(q, a):
    a = a.strip()
    if q == 1:  # 構えの完成: × か 時刻
        a = a.rstrip('?')
        if a in ('', '?'): return None
        if a.startswith('×'): return '×'
        try: return float(a)
        except ValueError: return None
    a = a.rstrip('?')
    return a[0] if a and a[0] in 'abcd' else None

def agree(q, x, y):
    if x is None or y is None: return None
    if q == 1:
        if x == '×' or y == '×': return x == y
        return abs(x - y) <= 0.2   # 完成の時刻は 0.2 s の内なら一致
    return x == y

src = {'Claude の目': read_txt(M + 'claude_blind.txt')}
v1 = {}
for line in open(M + 'ledger.md', encoding='utf-8'):
    c = [x.strip() for x in line.split('|')]
    if len(c) > 16 and re.fullmatch(r'L\d\d', c[1]) and len(c[16].split()) == 5: v1[c[1]] = c[16].split()
src['台帳 v1（脳）'] = v1
src['台帳 v2（体）'] = {r['id']: r['v2'].split() for r in json.load(open(M + 'v2.json', encoding='utf-8'))}
if len(sys.argv) > 2: src = {'人': read_txt(sys.argv[2]), **src}
for extra in sys.argv[3:]:  # 名前=答え.txt@対応.json（目隠しの読み手の答えを L の番号へ戻して足す）
    name, rest = extra.split('=', 1); ans, mp = rest.split('@')
    back = json.load(open(mp, encoding='utf-8'))
    src[name] = {back[k]: v for k, v in read_txt_any(ans).items() if k in back}

names = list(src)
print('| 比べ | ' + ' | '.join(Q) + ' |')
print('|---|' + '---|' * len(Q))
for a, b in itertools.combinations(names, 2):
    cells = []
    for q in range(5):
        r = [agree(q, norm(q, src[a][i][q]), norm(q, src[b][i][q])) for i in src[a] if i in src[b]]
        r = [x for x in r if x is not None]
        cells.append(f"{sum(r)}/{len(r)}" + (f"（{100*sum(r)/len(r):.0f}%）" if r else ''))
    print(f"| {a} ↔ {b} | " + ' | '.join(cells) + ' |')
print()
print('| 動画 | ' + ' | '.join(names) + ' |')
print('|---|' + '---|' * len(names))
for i in sorted(src[names[0]]):
    print(f"| {i} | " + ' | '.join(' '.join(src[n].get(i, ['-'] * 5)) for n in names) + ' |')
