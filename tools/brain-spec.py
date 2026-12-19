"""脳のスクリプトから CMA-ES の仕様（hall train --brain）を作る。

使い方: py -3 tools/brain-spec.py <脳.luau> <出力の spec.json> [--params 既定の上書き.json]
スクリプトの p("名前", 既定) を全部拾い、範囲を 既定 ± max(|既定| × 1.5, 1) にする（間隔・温度・時定数・尺度のように正でなければならない数は下限を小さな正の値に）。
script は出力のファイルからの相対パス。--params があれば、その値を start にする（磨いた結果から続けるとき）。
"""
import json
import os
import re
import sys

POSITIVE = re.compile(r"(interval|temperature|tau|scale|speed|soft|window|ref|period|time)", re.IGNORECASE)


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    script, out = argv[1], argv[2]
    start = {}
    if "--params" in argv:
        with open(argv[argv.index("--params") + 1], encoding="utf-8") as f:
            start = json.load(f)
    with open(script, encoding="utf-8") as f:
        text = f.read()
    seen = {}
    for name, default in re.findall(r'p\(\s*"([^"]+)"\s*,\s*(-?[0-9.]+)\s*\)', text):
        seen.setdefault(name, float(default))
    params = []
    for name, default in seen.items():
        width = max(abs(default) * 1.5, 1.0)
        low, high = default - width, default + width
        if POSITIVE.search(name.split(".")[-1]):
            low = max(low, min(default, 1.0) * 0.1 if default > 0 else 0.01)
        value = start.get(name, default)
        value = min(max(value, low), high)
        params.append({"name": name, "low": round(low, 4), "high": round(high, 4), "start": round(value, 4)})
    rel = os.path.relpath(os.path.abspath(script), os.path.dirname(os.path.abspath(out))).replace("\\", "/")
    with open(out, "w", encoding="utf-8") as f:
        json.dump({"script": rel, "params": params}, f, ensure_ascii=False, indent=2)
    print(f"{out}: {len(params)} params")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
