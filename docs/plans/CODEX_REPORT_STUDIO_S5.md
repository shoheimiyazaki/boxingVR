# Studio S5 作業報告（未完了）

- 枝: `claude/studio-s5`。窓・`games/MiniRing.Studio/**` は変更していない。
- `AttackLab` を `games/MiniRing/Training` へ移し、Arena の呼び出しを付け替えた。ドリルの計測ロジックは変更していない。
- `check` の試合に由来する bout・techniques・self-weapon・determinism に、ID 指定かつ 300 秒以下のとき S4 の spar の引数を持つ `scene` を追加した。`fighter_check` は `scenes` 引数を受け付ける。場面は引数の有無にかかわらず利用可能な場合に返る。

## 確かめたこと

- 移動前、種 1・4 秒・技 1・溜め 0.08・間合い 1.05 で、出した 1、当たった 1、頭 1、平均 32.570713 J。移動後の単独テストで一致した。
- 速い段の最初の実行は、移動先 `Bots` に対する構造テストの失敗を検出。`Training` へ移し直し、指定コマンドを再実行して 1142 合格・3 スキップ・失敗 0。`CheckSceneTests` で試合由来の場面のチェックサム一致も確認した。

## 残したこと

- stand・schema・load の場面、および 300 秒超・パス指定の試合場面は未対応。既存の stand と check の受動操作は同じ条件ではない。
- 攻撃・防御ドリルを対象ファイターに適用して `check` に追加すること、守りの移動前後の数の比較は未実装。
- 窓の一覧・`studio_play_scene`・動画は今回の指定対象外。
