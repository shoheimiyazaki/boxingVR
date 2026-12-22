# swinggeom: 刃の軌道を幾何で読む

試合を変えずに記録した刃と体の位置の時間変化（`weaponexcitement --geom <場所>`、`SwingGeometryLedger`）から、1 本の打ちを数で読む。定義と 22 本の結果は `docs/WEAPON_DEFENSE.md` §33。

```
dotnet run --project games/MiniRing.Arena -c Release -- weaponexcitement --only edgar:jin --bouts 1 --seed 9108 --seconds 9 --geom <場所> [--ledger <場所>] [--video <場所>/x.mp4]
py -3 tools/swinggeom/swinggeom.py <場所>/edgar-jin-9108.geom.jsonl --list                 # 打ちの一覧（刃が体・刃・拳・盾に触れた所）
py -3 tools/swinggeom/swinggeom.py <場所>/edgar-jin-9108.geom.jsonl --at 7.05 --attacker 0   # 1 本: .geom.md / .geom.json / .geom.png
py -3 tools/swinggeom/labelset.py <key.json> <geom の場所> <human.txt> <出力>               # ラベルの組をまとめて（table.md）
py -3 tools/swinggeom/survey.py "<場所>/*.geom.jsonl" [--jobs 4]                           # 試合の打ちを全部読んで表に（x.survey.md・x.survey.jsonl）
py -3 tools/swinggeom/tally.py <場所> [--compare <後の場所>]                                # 選手ごとに段を数える・前後を比べる
py -3 tools/swinggeom/strikes.py --pairs jin:konrad [--host tower32]                      # 撮る → 読む → 数えるを 1 つで（ふつうはこれ）
py -3 tools/swinggeom/foresee.py "<場所>/*.geom.jsonl"                                     # 先読みの模型の比べ（適合率・再現率）
```

答えること（脳の状態は使わない）:
- 分け: 入った / 受けて入った（刃・拳・盾に触れてから体へ）/ 刃・拳・盾で止めた（向きが変わった）/ 触れて外れた / かわした（止めた体なら入る道）/ 道が外れていた
- 狙い: 受け手を振りの始まり・当たる 0.4/0.2/0.1/0 s 前の形で止めたとき、道が最初に入る部位（いつから当たる道だったか）
- 触れた順・当たった部位の箱の中の位置・受け手の刃のどこで触れたか・向きの変わりと速さの落ち
- 受けの覆い: 受け手の刃・盾をいつの形で止めれば体より先に道を遮ったか
- 詰め方: 触れた点で近づく速さのうち、打ち手の刃の分と受け手が寄った分
- 意識（触れる直前）・受け手自身の当たり（相打ち）

図（エージェント用）: 受け手の腰を原点に、打ち手の方を前にした 3 面（上・横・打ち手の側）。打ち手の刃の残像は時刻で色（紫 → 黄）、受け手の刃は青緑、盾は緑の輪。受け手の体は当たる時（実線）と振りの始まり（破線）、打ち手の体は薄い赤。× = 体への当たり、★ = 刃・盾に触れた所。下は時系列（刃 → 頭・胸の距離、刃どうしの距離、両方の切っ先の速さ）と言葉の要約。

脳 → 命令 → 体 → 結果（`intent.py`、`docs/WEAPON_DEFENSE.md` §34）: 記録の隣に守りの台帳（`--ledger`）があれば剣士の脳の経路と命令の刃も使う。無くても、記録の技の名前（どのボットでも）と入力の契約の手の目標で同じ読みをする。打つ物は自動（刃・拳 L/R・蹴り kickL/kickR）、`--tool` で指定もできる。攻め: 命令の届き・命令を追う遅れ・速さの山と触れた時の速さ・自分の体への接触。受け: 見えた・決めた・ふさいだ時と、決めた時に要る時間と残り。
