"""Markdown table of the first speed (and contact energy) at which each outcome is reached, from bladecut --mode plan CSVs.
Usage: py -3 tools/bladecut_plan_table.py label=file.csv[:behind] ... [--tilts 0,10,20]  (behind picks rows of that behind_kg; default all rows of the file's first behind)"""
import csv, sys, collections

def load(path):
    text = open(path, encoding="utf-8").read().splitlines()
    start = next(i for i, l in enumerate(text) if l.startswith("weapon,target"))
    return list(csv.DictReader(text[start:]))

def first(rows, pred):
    for r in sorted(rows, key=lambda r: float(r["speed_set"])):
        if pred(r):
            return f"{float(r['speed_set']):g} ({float(r['energy_J']):.0f} J)"
    return "-"

def truthy(v):
    return v not in ("0", "False", "", None)

OUT = [("骨傷", lambda r: int(r["bone"]) > 0), ("骨断", lambda r: truthy(r["bone_cut"])), ("落ちる", lambda r: truthy(r["fell"]) or r["outcome"].startswith("落"))]

args = [a for a in sys.argv[1:] if not a.startswith("--")]
tilts = ["0", "10", "20"]
if "--tilts" in sys.argv:
    tilts = sys.argv[sys.argv.index("--tilts") + 1].split(",")
    args = [a for a in args if a != sys.argv[sys.argv.index("--tilts") + 1]]
cols = []
for a in args:
    label, _, spec = a.partition("=")
    path, _, behind = spec.partition(":")
    rows = load(path)
    cols.append((label, rows, behind or None))
print("| 部位 | 刃筋[°] | " + " | ".join(f"{l}: {o}" for l, _, _ in cols for o, _ in OUT) + " |")
print("|---|---|" + "---|" * (len(cols) * len(OUT)))
for target in ["Forearm", "UpperArm", "Thigh", "Neck"]:
    for t in tilts:
        cells = []
        for label, rows, behind in cols:
            sel = [r for r in rows if r["target"] == target and r["tilt_deg"] == t and r["drive_N"] == "0" and r["mass_scale"] == "1" and (behind is None or r.get("behind_kg", "0") == behind)]
            for _, p in OUT:
                cells.append(first(sel, p))
        print(f"| {target} | {t} | " + " | ".join(cells) + " |")
