#!/usr/bin/env python3
"""Compare two `boutstat` tables (md files) on the same (pair, seed) matches: paired difference of the unprovoked falls.

    py -3 tools/boutstat_paired.py base.md variant.md [more.md ...]

The first file is the base; every other file is compared with it. A match is a row of the per-match table
(pair, seed). Per match we take red + blue: unprovoked falls (打たれず倒れた), all falls, the walked distance, punches thrown.
Output per variant: sums, paired difference (variant - base) of the unprovoked falls per match (mean, standard error, t),
a sign count, and the walked distance ratio (variant / base: a setting that only walks less shows up here).
Matches that exist in only one file are ignored (the count is printed).
"""
import math
import re
import sys


def parse(path):
    rows = {}
    for line in open(path, encoding="utf-8"):
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) < 9 or not re.fullmatch(r"\d+", cells[2]):
            continue
        try:
            ru, rf = (int(x) for x in cells[3].split("/"))
            bu, bf = (int(x) for x in cells[4].split("/"))
            pr, pb = (int(x) for x in cells[7].split("/"))
            dr, db = (float(x) for x in cells[8].split("/"))
        except ValueError:
            continue
        rows[(cells[1], int(cells[2]))] = (ru + bu, rf + bf, dr + db, pr + pb)
    return rows


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    base = parse(argv[1])
    print(f"base {argv[1]}: {len(base)} matches, unprovoked {sum(v[0] for v in base.values())}, falls {sum(v[1] for v in base.values())}")
    for path in argv[2:]:
        other = parse(path)
        keys = sorted(set(base) & set(other))
        diffs = [other[k][0] - base[k][0] for k in keys]
        n = len(diffs)
        if n < 2:
            print(f"{path}: fewer than 2 common matches")
            continue
        mean = sum(diffs) / n
        sd = math.sqrt(sum((d - mean) ** 2 for d in diffs) / (n - 1))
        se = sd / math.sqrt(n)
        t = mean / se if se > 0 else float("inf")
        less = sum(1 for d in diffs if d < 0)
        more = sum(1 for d in diffs if d > 0)
        # two-sided sign test (exact, ties dropped)
        m = less + more
        k = min(less, more)
        p = min(1.0, 2 * sum(math.comb(m, i) for i in range(k + 1)) / 2 ** m) if m else 1.0
        sb = sum(base[k2][0] for k2 in keys)
        so = sum(other[k2][0] for k2 in keys)
        db = sum(base[k2][2] for k2 in keys)
        do = sum(other[k2][2] for k2 in keys)
        pb_ = sum(base[k2][3] for k2 in keys)
        po = sum(other[k2][3] for k2 in keys)
        print(f"{path}: {n} matches (only in one file: {len(set(base) ^ set(other))})")
        print(f"  unprovoked falls: base {sb} -> {so}  (per match {sb / n:.2f} -> {so / n:.2f})")
        print(f"  paired difference per match: mean {mean:+.2f}, se {se:.2f}, t {t:+.2f}; fewer in {less}, more in {more} (sign test p = {p:.3f})")
        print(f"  all falls: {sum(base[k2][1] for k2 in keys)} -> {sum(other[k2][1] for k2 in keys)}; walked distance {db:.0f} -> {do:.0f} m (x{do / db:.2f}); punches {pb_} -> {po}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
