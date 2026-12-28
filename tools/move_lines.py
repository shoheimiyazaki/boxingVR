#!/usr/bin/env python3
"""ファイルの行の塊を別のファイルへ移す（中身は 1 文字も変えない）。大きなクラスを partial に分けるときと、型を自分のファイルへ出すときに使う。

    py -3 tools/move_lines.py <元> <新しいファイル> <行,行-行,...> "<新しい側の説明>" [--type Outer[.Inner]]
    py -3 tools/move_lines.py <元> <新しいファイル> <行-行> --whole

行は 1 始まりで両端を含む（注釈の行も入れる）。複数の範囲は、その順に空行を 1 つ挟んで並べる。
--type  移す先を包む型（無ければ元のファイルの名前の型）。元の宣言に partial が無ければ足す。入れ子は Outer.Inner と書く。
--whole 型ごと移す（包む宣言を書かない）。説明は要らない。
書く前に、移す前と後の行が（包む宣言・using・partial を除いて）過不足なく同じことを確かめ、違えば何も書かずに止まる。
using は全部写す。要らない物は、ビルドが IDE0005 で名指しするので、その行を消す。"""
import argparse, io, os, re, sys
from collections import Counter

arguments = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
arguments.add_argument('source'); arguments.add_argument('target'); arguments.add_argument('ranges'); arguments.add_argument('summary', nargs='?')
arguments.add_argument('--type', dest='type_name'); arguments.add_argument('--whole', action='store_true')
args = arguments.parse_args()
if not args.whole and not args.summary:
    sys.exit('move_lines: 新しい側の説明が要ります（型ごと移すなら --whole）')

raw = io.open(args.source, 'rb').read()
bom = b'\xef\xbb\xbf' if raw.startswith(b'\xef\xbb\xbf') else b''
text = raw[len(bom):].decode('utf-8')
nl = '\r\n' if '\r\n' in text else '\n'
lines = text.split(nl)
ranges = [(int(r.split('-')[0]), int(r.split('-')[-1])) for r in args.ranges.split(',')]
if any(a > b or a < 1 or b > len(lines) for a, b in ranges) or any(p[1] >= q[0] for p, q in zip(sorted(ranges), sorted(ranges)[1:])):
    sys.exit(f'move_lines: 範囲が逆・重なり・ファイルの外です: {args.ranges}')

declaration = r'^(\s*)((?:(?:public|internal|private|protected|static|sealed|abstract|readonly|unsafe|partial|ref) )*)(class|struct|record struct|record|interface) {}\b'
moved = {i for a, b in ranges for i in range(a - 1, b)}
kept = [l for i, l in enumerate(lines) if i not in moved]
wrappers = []
if not args.whole:
    names = args.type_name.split('.') if args.type_name else [os.path.basename(args.source).split('.')[0]]
    at = 0
    for name in names:
        found = next(((i, m) for i, l in enumerate(kept[at:], at) if (m := re.match(declaration.format(re.escape(name)), l))), None)
        if found is None:
            sys.exit(f'move_lines: 型 {name} の宣言が {args.source} の残る側に見つかりません')
        at, match = found
        if 'partial ' not in match[2]:
            kept[at] = f'{match[1]}{match[2]}partial {match[3]}{kept[at][match.end(3):]}'
        wrappers.append(re.match(r'\s*(?:\w+ )*?(?:class|struct|interface|record(?: struct)?) \w+(?:<[^>]*>)?', kept[at])[0].strip())
        at += 1

def tidy(block):
    while block and not block[0].strip():
        block = block[1:]
    while block and not block[-1].strip():
        block = block[:-1]
    return block

body = []
for a, b in ranges:
    body += ([''] if body else []) + tidy(lines[a - 1:b])
usings = [l for l in lines[:next(i for i, l in enumerate(lines) if l.startswith('namespace '))] if l.startswith('using ')]
namespace = next(l for l in lines if l.startswith('namespace '))
head = [*usings, *([''] if usings else []), namespace, '']
if not args.whole:
    head += ['    ' * (len(wrappers) - 1) + f'/// <summary>{args.summary}</summary>'] if len(wrappers) == 1 else []
    for depth, wrapper in enumerate(wrappers):
        head += ['    ' * depth + wrapper, '    ' * depth + '{']
    tail = ['    ' * depth + '}' for depth in reversed(range(len(wrappers)))]
else:
    tail = []
target = [*head, *body, *tail, '']

def close_gaps():
    """移した跡の空行だけを詰める（ほかの所の空行には触らない）。"""
    out, k, cut = [], 0, False
    for i in range(len(lines)):
        if i in moved:
            cut = True
            continue
        line, k = kept[k], k + 1
        if cut and not line.strip() and (not out or not out[-1].strip() or out[-1].strip() == '{'):
            continue
        if cut and line.strip() == '}':
            while out and not out[-1].strip():
                out.pop()
        cut = False
        out.append(line)
    return out

seams = close_gaps()
before = Counter(l for l in lines if l.strip())
after = Counter(l for l in [*seams, *body] if l.strip())
lost, extra = before - after, after - before
if sum(lost.values()) != sum(extra.values()) or any('partial ' not in l for l in extra):
    sys.exit(f'move_lines: 移す前と後で行が合いません。消えた {list(lost)[:5]} / 増えた {list(extra)[:5]}')
if any(l.rstrip().endswith(('///', ',', '=')) or l.strip().startswith('///') for l in (body[-1],)):
    sys.exit(f'move_lines: 終わりの行が途中です: {body[-1].strip()}')

io.open(args.target, 'xb').write(bom + nl.join(target).encode('utf-8'))
io.open(args.source, 'wb').write(bom + nl.join(seams).encode('utf-8'))
print(f'{args.target}: {len(target)} 行、{args.source}: {len(lines)} → {len(seams)} 行。変わった宣言: {[l.strip() for l in extra] or "なし"}')
