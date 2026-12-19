"""Compare blade-audit CSVs (bladecut --mode audit): strikes, edge alignment, and what the blade cut. Usage: py -3 tools/bladeaudit_compare.py label=a.csv label=b.csv [--weapon Katana]"""
import csv, sys, statistics as st

def load(path, weapon):
    rows = []
    with open(path, encoding="utf-8") as f:
        # the remote copy of the CSV may carry leading log lines; keep from the header on
        text = f.read().splitlines()
    start = next(i for i, l in enumerate(text) if l.startswith("tag,weapon"))
    for r in csv.DictReader(text[start:]):
        if r.get("weapon") != weapon:
            continue
        try:
            for k in r:
                if k not in ("tag", "weapon", "first_part", "parts", "last_face"):
                    r[k] = float(r[k])
        except (TypeError, ValueError):
            continue
        if r["first_part"] in ("Foot", "Toes", "Shin"):
            continue
        rows.append(r)
    return rows

def strikes(rows):
    return [r for r in rows if r["E0_J"] >= 3 and r["v0"] >= 3]

def q(xs, p):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(p * len(xs)))] if xs else float("nan")

def report(label, rows):
    s = strikes(rows)
    aligned = [r for r in s if r["tilt_deg"] < 20]
    cells = lambda r: r["skin"] + r["muscle"] + r["bone"] + r["organ"]
    print(f"== {label}: strikes {len(s)} (all rows {len(rows)})")
    print(f"   tilt>=20: {sum(r['tilt_deg'] >= 20 for r in s)}/{len(s)}  median tilt {st.median([r['tilt_deg'] for r in s]):.0f}")
    print(f"   hit speed p50/p90/max {q([r['v0'] for r in s],.5):.1f}/{q([r['v0'] for r in s],.9):.1f}/{max(r['v0'] for r in s):.1f}   E0 p50/p90/max {q([r['E0_J'] for r in s],.5):.0f}/{q([r['E0_J'] for r in s],.9):.0f}/{max(r['E0_J'] for r in s):.0f} J")
    print(f"   cut-cells p50/p90/mean {q([cells(r) for r in s],.5):.0f}/{q([cells(r) for r in s],.9):.0f}/{st.mean([cells(r) for r in s]):.1f}   bone-cells>0 {sum(r['bone']>0 for r in s)}  bone_cut {sum(r['bone_cut']>0 for r in s)}  sever {sum(r['sever']>0 for r in s)}  organ>0 {sum(r['organ']>0 for r in s)}")
    print(f"   aligned(<20) {len(aligned)}: bone>0 {sum(r['bone']>0 for r in aligned)} bone_cut {sum(r['bone_cut']>0 for r in aligned)} sever {sum(r['sever']>0 for r in aligned)} cells mean {st.mean([cells(r) for r in aligned]) if aligned else 0:.1f}")
    by = {}
    for r in s:
        by.setdefault(r["first_part"], []).append(r)
    for part in sorted(by, key=lambda p: -len(by[p])):
        rs = by[part]
        print(f"   {part:9s} n={len(rs):3d} cells mean {st.mean([cells(r) for r in rs]):6.1f}  bone>0 {sum(r['bone']>0 for r in rs):3d}  bone_cut {sum(r['bone_cut']>0 for r in rs):2d}  sever {sum(r['sever']>0 for r in rs):2d}")

if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    weapon = "Katana"
    if "--weapon" in sys.argv:
        weapon = sys.argv[sys.argv.index("--weapon") + 1]
        args = [a for a in args if a != weapon]
    for a in args:
        label, _, path = a.partition("=")
        report(label, load(path, weapon))
