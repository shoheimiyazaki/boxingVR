#!/usr/bin/env python3
"""メソッドの塊を partial の別ファイルへ移す（挙動は変えない）。
使い方: py -3 tools/move_lines.py <元のファイル> <新しいファイル> <始め行> <終わり行> "<新しいファイルの class の説明>" [class 宣言]
始め行・終わり行は 1 始まりで両端を含む。元の usings と namespace を写し、class 宣言は元のファイルの先頭の partial 宣言から取る。"""
import re, sys
src, dst, a, b, summary = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), sys.argv[5]
text = open(src, encoding='utf-8-sig', newline='').read()
bom = open(src, 'rb').read(3) == b'\xef\xbb\xbf'
nl = '\r\n' if '\r\n' in text else '\n'
lines = text.split(nl)
usings = [l for l in lines[:30] if l.startswith('using ')]
ns = next(l for l in lines if l.startswith('namespace '))
decl = next(l for l in lines if re.match(r'public (sealed )?(partial )?class \w+', l) or re.match(r'(public )?(sealed )?partial class \w+', l))
decl = sys.argv[6] if len(sys.argv) > 6 else decl
block = lines[a-1:b]
assert block[0].strip() != '' and block[-1].strip() in ('}', '=> ' ) or block[-1].strip().endswith(';') or block[-1].strip() == '}', 'check end line'
out = [*usings, '', ns, '', '/// <summary>' + summary + '</summary>', decl, '{', *block, '}', '']
open(dst, 'w', encoding='utf-8-sig' if bom else 'utf-8', newline='').write(nl.join(out))
rest = lines[:a-1] + lines[b:]
# 移した跡の連続した空行を 1 つに
cleaned = []
for l in rest:
    if l.strip() == '' and cleaned and cleaned[-1].strip() == '':
        continue
    cleaned.append(l)
open(src, 'w', encoding='utf-8-sig' if bom else 'utf-8', newline='').write(nl.join(cleaned))
print(f'moved {b-a+1} lines -> {dst}')
