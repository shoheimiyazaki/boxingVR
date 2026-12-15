# S4 窓に依存しない中核の報告

- 枝: `claude/studio-s4`。入力 `57dd1289`、窓なし試合 `2608fd0b`、テスト `19ccdd01`、入力境界と道具一覧の修正 `1389b17d`。
- `DummyControl` は普通の体に付ける入力元。still は構え、guard は高い構え、evade は既存の意図操作と `DefenseBook` の回避経路を使い、攻撃しない。
- MCP `spar` は `BoxingGame` を窓なしで回し、名簿・ユーザーファイター・3 種のダミーに対応する。既存の試合集計による勝敗・ラウンド・損傷点・ダウンと、被弾イベントの部位別損傷点・チェックサムを返す。部位別の数値はボクセル欠損量ではない。勝敗は既存の bout 集計の判定。
- 対象テスト: 6 件合格。構えの指令、回避経路と攻撃しない指令、実際の体の両手が頭の前にあること、名簿と 3 ダミーの同種再現、ユーザーの 2 キャラ、入力エラーを確認。固定チェックサムは使っていない。
- 速い段: `dotnet test tests/MiniRing.Tests --filter "TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe" -p:NuGetAudit=false` は 1,140 合格・3 スキップ・失敗 0。最初は新しい道具が既存 MCP 一覧テストの期待値になく失敗したため、一覧を更新して再実行した。
- 体・材料・ボットの版と既存の物理・ボットの判断は変更していない。
- 配布確認: `dotnet publish -c Release -r win-x64 --self-contained true -p:NuGetAudit=false` に成功。SDK を PATH から外し、一時ユーザーフォルダと `--studio never` で配布版の stdio MCP を起動し、`spar(red=akira, blue=dummy, dummy=guard, seconds=0.1, seed=1)` が成功（チェックサム `2f0add9a74d54572`）。最初の復元はネットワーク制限で失敗し、許可された環境で再試行した。
- 今回は窓でのスパーリング表示・キーボード / パッド操作、試合記録・再生との照合、動画と目視を実施していない。S3 の窓のダミー統合も未着手。
- ECC `tdd-workflow` とリポジトリの `code-reviewer` はこの環境の公開スキル・ロール一覧に見当たらず、独立レビューは未実施。実装後に自分で差分を確認した。
