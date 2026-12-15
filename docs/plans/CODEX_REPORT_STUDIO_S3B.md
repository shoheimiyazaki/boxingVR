# Studio S3b 作業報告（未完了）

## 実装済み

- 両拳の直近 0.5 秒の位置を黄色の線で表示する。袋の `play` では練習生、それ以外では表示対象の拳を使う。
- 袋への打撃は既存の BagMeter の力積と接近速度、ダミーへの打撃は既存の HitEvent の運動量と速度・部位を接触点付近に 3 秒表示する。袋の力積は接触の集計が閉じてから表示する。
- 袋の接触ステップ直後に接触点・向きで `ArticulatedMass` を読み、打撃記録と MCP `play` の `impactMassKg` に含める。物理への入力は変えていない。

実窓の見た目は未確認。`play` で袋に当てた際に数値と拳の軌跡が見えるはず。ダミーへの打撃でも数値が見えるはず。

## 未完了

- Space、`.`、`,`、`-`、`+` の再生操作、時刻・ステップ表示、入力再生による巻き戻し。
- F による体上の力の色表示。既存の F は脚の支持力の数値表示のみ。
- 実際の Studio 窓の再生経路とヘッドレス `play` の測定値の一致テスト。既存テストは `StudioBagPlayback` とヘッドレスの比較。
- 実窓の見た目の確認。

既存の再生は固定ステップのワーカーとスナップショットを使うため、巻き戻しではワーカーを安全に止め、初期状態から同じ入力を再生する必要がある。途中のフレームを書き換えるだけでは決定性を確認できない。

## 検証

- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Studio'`: 45 件成功。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~FighterKit'`: 48 件成功、1 件スキップ。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~HeavyBagTests'`: 4 件成功。
- 実窓の目視は未実施。コードレビュー役と ECC の tdd-workflow はこの環境で見つからなかった。
