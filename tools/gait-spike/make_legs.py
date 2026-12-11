"""galva.json（四足の異星生物）から、足す脚の対を持つ六足 / 八足のキャラクターファイルを作る（名簿の外。動画・試験用）。

使い方: py -3 tools/gait-spike/make_legs.py <出力ディレクトリ>
"""
import json
import pathlib
import sys

source = pathlib.Path(__file__).resolve().parents[2] / "games/MiniRing/Characters/roster/galva/fighter.json"
out = pathlib.Path(sys.argv[1] if len(sys.argv) > 1 else "media_tmp/gait")
out.mkdir(parents=True, exist_ok=True)
# 名簿の読み込みは、紙の体重を見えている体（物理の質量）と照らす。脚の対が増えた分だけ重い。
for name, extra, weight in (("hexa", 1, 88), ("octo", 2, 103)):
    data = json.loads(source.read_text(encoding="utf-8"))
    data["id"] = name
    data["body"]["build"]["extraLegPairs"] = extra
    data["profile"]["weightKg"] = weight
    (out / f"{name}.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    print("wrote", out / f"{name}.json")
