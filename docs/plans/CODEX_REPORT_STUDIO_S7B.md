# Studio S7b 実装報告

## 変更

- 拳の技ファイルで、実行時に既定へ戻される Lead・ToBody と非フェイントの Extend を検証し、Studio の手も技の既定から選ぶ。
- ドラッグ要求にタイムアウトと終了時の完了処理を設け、処理例外を通信元へ返す。
- 表示中の体と編集場面を同じ読み込み結果で保持し、自分の保存と外部編集をファイル内容で区別する。一時ファイルはパッケージの外に置く。
- 武器スタイルでは Vector3 にだけフィールドの読み書きを限定し、既存の教科書の往復を検証する。
- 刀以外で使われない flow を読み込み時に拒否し、コンボの不正値と位置を報告する。コンボ名は大文字小文字を区別しない。

物理・材質・技の実行モデルや版番号は変更していない。

## 検証

- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Studio'`: 成功 43、失敗 0。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Move'`: 成功 93、失敗 0。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~FighterKit'`: 成功 48、スキップ 1、失敗 0。リンクの作成条件による既存スキップ。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Replay'`: 成功 73、スキップ 1、失敗 0。既存の計測用 Probe がスキップ。
- 武器の全教科書の往復、flow の Vector3 を含む往復、保存と監視、ドラッグ終了・通信エラーの回帰テストも確認した。

NuGet の脆弱性情報取得はネットワーク制限で失敗したため、復元時に `-p:NuGetAudit=false` を指定し、キャッシュ済み依存関係でビルドした。ECC の tdd-workflow とリポジトリ code-reviewer はこの環境で利用できず、差分の自己レビューを行った。
