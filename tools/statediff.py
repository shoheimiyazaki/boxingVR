#!/usr/bin/env python3
"""2 本の statedump（miniring-arena statedump の .tsv）を比べ、試合が最初に分かれた歩と、ずれた体・欄を出す（docs/STATE_DIFF.md）。

使い方: py -3 tools/statediff.py a.tsv b.tsv [--spread 240]
  - 最初にチェックサムがずれた歩（時刻）と、その歩でずれた組（体・選手・顔・手・試合）。体は世界の名前つき（例 red_pelvis#3）。
  - その後 --spread 歩の間に、ずれた組の数がどう広がったか（1 つの体から全体へ広がる速さ）。
  - その歩の全部の欄（--full-from/--full-to で撮った V 行）があれば、ずれた欄と値・ビットの差。無ければ撮り直すコマンドを出す。
"""

import struct
import sys

DT = 1.0 / 240.0


def load(path):
    steps, groups, values, header = {}, {}, {}, []
    with open(path, encoding="utf-8") as f:
        for line in f:
            if line.startswith("#"):
                header.append(line.strip())
                continue
            parts = line.rstrip("\n").split("\t")
            if parts[0] == "S":
                steps[int(parts[1])] = parts[2]
            elif parts[0] == "H":
                groups.setdefault(int(parts[1]), {})[parts[2]] = parts[3]
            elif parts[0] == "V":
                values.setdefault(int(parts[1]), {})[parts[2]] = (float(parts[3]), int(parts[4], 16))
    return header, steps, groups, values


def ulps(a, b):
    def key(bits):
        return bits if bits < 0x80000000 else 0x80000000 - bits
    return abs(key(a) - key(b))


def main():
    args = []
    skip = False
    for a in sys.argv[1:]:
        if skip:
            skip = False
        elif a.startswith("--"):
            skip = True
        else:
            args.append(a)
    if len(args) != 2:
        sys.exit(__doc__)
    spread = int(sys.argv[sys.argv.index("--spread") + 1]) if "--spread" in sys.argv else 240
    ha, sa, ga, va = load(args[0])
    hb, sb, gb, vb = load(args[1])
    print("A:", " | ".join(ha))
    print("B:", " | ".join(hb))
    if max(sa, default=0) != max(sb, default=0):
        print(f"注意: 歩の数が違う（A {max(sa, default=0)} 歩、B {max(sb, default=0)} 歩）。同じ長さ・同じ --every で撮る。")
    common = sorted(set(sa) & set(sb))
    if not common:
        sys.exit("同じ歩の記録がありません（--every を合わせる）。")
    first = next((s for s in common if sa[s] != sb[s]), None)
    if first is None:
        print(f"同じ: {len(common)} 歩（{common[-1] * DT:.3f} s まで）すべてチェックサムが一致。")
        return
    before = [s for s in common if s < first]
    print(f"最初のずれ: 歩 {first}（{first * DT:.4f} s）。その前に一致を確かめた最後の歩: {before[-1] if before else 'なし'}")
    a, b = ga.get(first, {}), gb.get(first, {})
    only_a = sorted(set(a) - set(b))
    only_b = sorted(set(b) - set(a))
    differ = [k for k in a if k in b and a[k] != b[k]]
    print(f"  ずれた組 {len(differ)} / {len(set(a) & set(b))}: {', '.join(differ[:20])}{' …' if len(differ) > 20 else ''}")
    if only_a or only_b:
        print(f"  片方にしか無い組: A だけ {only_a[:10]}  B だけ {only_b[:10]}（体の数が違う: 生まれた・外れた剛体）")
    print("  広がり（歩: ずれた組の数）:", ", ".join(
        f"{s}:{sum(1 for k in ga.get(s, {}) if k in gb.get(s, {}) and ga[s][k] != gb[s][k])}"
        for s in common if first <= s < first + spread and (s - first) % max(1, spread // 8) == 0))
    if first in va and first in vb:
        print("  ずれた欄（A / B / ULP）:")
        for name in sorted(set(va[first]) & set(vb[first])):
            (fa, ba), (fb, bb) = va[first][name], vb[first][name]
            if ba != bb:
                print(f"    {name:32} {fa!r:>16} {fb!r:>16} {ulps(ba, bb):>10}")
    else:
        last_same = before[-1] if before else 0
        if first - last_same > 1:
            print(f"  間引いて撮っている: 歩 {last_same + 1}〜{first} のどこかで分かれた。両方を --every 1 --full-from {last_same + 1} --full-to {first} で撮り直して比べる。")
        else:
            print(f"  欄の値を見る: 両方を同じ引数に --full-from {first} --full-to {first} を足して撮り直し、もう一度比べる。")
    print("  読み方: 最初にずれた体が、その歩でどの処理に触られたかを考える（ずれが 1 つの体から始まれば、その体に力を足す・当てる処理。全部が同時なら入力・種・設定の違い）。docs/STATE_DIFF.md")


if __name__ == "__main__":
    main()
