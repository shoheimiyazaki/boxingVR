# Studio S5 作業報告

- 枝: `claude/studio-s5`。窓・`games/MiniRing.Studio/**` は変更していない。
- `AttackLab` を `games/MiniRing/Training` へ移し、Arena の呼び出しを付け替えた。ドリルの計測ロジックは変更していない。
- 守りの 1 試行の計測を `Training/GuardTrial` に切り出し、Arena の `GuardLab` から呼ぶ。打ち手・受け手の組み立てと集計は引き続き Arena にある。
- `check` の試合に由来する bout・techniques・self-weapon・determinism に、ID 指定かつ 300 秒以下のとき S4 の spar の引数を持つ `scene` を追加した。`fighter_check` は `scenes` 引数を受け付ける。場面は引数の有無にかかわらず利用可能な場合に返る。
- `check` に `drill-attack`・`drill-guard` を追加。対象の Build・解決済み Style を用い、既存ドリルの標準の相手で測る。守りは刀の kesa の頭・胸への試行で、既存の方向別ドリルと打ち手の生成を共有する。`scene` の引数は MCP `drill_scene` で頭なし再生できる。詳細と固定条件は `docs/FIGHTER_KIT.md` に記載。

## 確かめたこと

- (b) の追加後、指定の高速テストは 1145 合格・3 スキップ・失敗 0。ドリルの scene を頭なしの内部再生と MCP `drill_scene` で再生し、check の数値との一致を確認した。攻撃は対象の体格変更による差と同条件の再現も確認した。守りの共通打ち手は移行前の 2 試行の数値と一致した。
- 移動前、種 1・4 秒・技 1・溜め 0.08・間合い 1.05 で、出した 1、当たった 1、頭 1、平均 32.570713 J。移動後の単独テストで一致した。
- 守りの移動前、型 kesa の頭・胸への 2 試行（守らない・種 1・各 4 秒）は被打撃 8、損失 140 セル（胴 93、腕 47）、武器接触 0。移動後の `GuardTrialMigrationTests` で一致した。
- 今回の速い段は 1143 合格・3 スキップ・失敗 0。
- 速い段の最初の実行は、移動先 `Bots` に対する構造テストの失敗を検出。`Training` へ移し直し、指定コマンドを再実行して 1142 合格・3 スキップ・失敗 0。`CheckSceneTests` で試合由来の場面のチェックサム一致も確認した。

## 残したこと

- stand の場面は未対応。S3 は固定種 1 の `StepStage` と BalanceStage で、check は指定の種・相手を使う受動操作の試合なので、同じ結果として再生できない。schema は目録の静的な検証、load は読み込みの成否であり、どちらも物理場面がない。300 秒超・パス指定の試合場面も未対応。
- 窓の一覧・`studio_play_scene`・動画は今回の指定対象外。
