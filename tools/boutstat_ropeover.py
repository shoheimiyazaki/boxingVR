import sys, re
for f in sys.argv[1:]:
    rows = []
    for line in open(f, encoding='utf-8'):
        if not line.startswith('| pair'):
            continue
        c = [x.strip() for x in line.strip().strip('|').split('|')]
        if len(c) < 10 or not c[2].isdigit():
            continue
        m = re.findall(r'-?\d+\.\d+', c[-1])
        if len(m) == 2:
            lo = min(float(x) for x in m)
            if lo < 0.0:
                rows.append((c[1], c[2], c[-1]))
    print(f, len(rows), rows)
