# 技ファイル（P1b）

`*.move.json` は `id`（小文字・数字・`-`・`_`）と `kind` を持つ。継承は未対応。威力の倍率は持たない。

```json
{"id":"jab","kind":"punch","punch":{"lead":true,"lateral":0,"low":0,"overshoot":0.334,"duration":0.5035,"toBody":false,"headShiftX":0.05,"headShiftY":0,"headShiftZ":0.08,"stepIn":0.6,"extend":1,"sweep":0}}
```

拳の各欄は `PunchMove` と同じ。範囲は `PunchRanges` が唯一の定義。`tunable` は欄名をキー、`min` と `max` を値とする任意の調整範囲。

パッケージの `moves/` 内の拳は `id` で技を指定し、教科書と教育（相手別を含む）の後に重ねる。未指定の技はそのまま。拳の id は `jab`、`cross`、`leadhook`、`rearhook`、`leaduppercut`、`rearuppercut`、`bodyjab`、`bodycross`、`leadbodyhook`、`rearbodyhook`、`overhand`、`feint`。未知の拳の id や拳の id と flow の組み合わせは拒否する。値は読み込み時に固定し、試合開始時の技表をリプレイに保存する。`fighter_move_validate` は教育後の値と反映後の差分を返す。刀の既定 flow 17 種も同名ファイルで置き換え、構え・握り間隔・片刃の設定は既定のまま使う。未知の flow 名は拒否し、変更後の値は武器スタイルとともにリプレイへ保存する。flow の差分も `fighter_move_validate` で確認できる。

`flow` は `cuts`（手 `hand`、胴 `torso`、腰 `hip`、脚 `legs`、的 `strikes` の鍵）と斬り間の秒数 `gaps` を持つ。鍵の時刻は正で増加する。鍵の座標は既存 `FlowForms` のラボの枠（メートル）であり、`Build` が体の枠へ変換する。

`dotnet run --project tools/movesexport -- <出力先>` は既定の拳12種と刀の鍵の表17種を書き出す。flow の構えと握り間隔は呼び出し側から `FlowForms.Build` に渡す。刀以外の武器の流れる型は刀の鍵を武器別の時間・振り抜き・体の動きで変換し、リヒテナウアーや刀の近間の型も補助関数や共有の構えを使うため、現時点では C# に残す。蹴り・杖などの別の構築方式も C# のまま。

最小の flow 例:

```json
{"id":"flow-men","kind":"flow","cuts":[{"hand":[{"time":0.2,"fist":{"x":0,"y":0,"z":0.4},"axis":{"x":0,"y":0,"z":1},"side":{"x":0,"y":-1,"z":0}}],"torso":[{"time":0.2,"lean":0,"twist":0}],"hip":[{"time":0.2,"hip":0}],"legs":[{"time":0.2,"drop":0,"shift":0}],"strikes":[0.2]}],"gaps":[]}
```

コンボの `Steps` は既存の数値形式に加え、`["jab", "cross"]` のような技名の列も JSON から読み込める。コードでは `Combo.FromNames` を使う。名前は上記の拳の id と同じで、未知の名前はエラーになる。

???????????????????????????????????????????????
