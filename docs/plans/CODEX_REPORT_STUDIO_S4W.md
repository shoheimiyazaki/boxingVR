# S4W 窓側の報告

- 枝 `claude/studio-s4w`。体・材料・ボットの版は変更していない。
- `--dummy still|guard|evade` と MCP `show` の `dummy` で、stand / bag / dummy の相手に S4 の `DummyControl` を使う。dummy 場面では省略時 still。審判なしの試合用ラッパーによって入力が包まれないようにしている。
- MCP `play` が成功すると、接続中の窓に技・秒・種・ファイターのフォルダを送り、bag の世界を作り直して再生する。窓がなければ従来どおり頭なしで結果を返す。窓と MCP のフォルダが異なる場合は窓で再生しない。窓側は `BagSession.Corners`・同じ `BagWorkControl`・240 Hz の歩・`BagMeter` を使い、終了後は最終状態で停止する。
- 頭なしテストで全場面・全ダミーの入力元、無効な名前、実際に命中する 6 秒の袋打ちの打撃記録と打数の `BagSession.Run` との一致、F の表示切り替えを確認した。既存の力表示テストは脚関節と直接支持の色・単位と非表示を確認する。
- 指定のフィルター `FullyQualifiedName~Studio|FullyQualifiedName~FighterKit` は 80 合格・1 スキップ・失敗 0（5 分 4 秒）。既定のビルド出力先は共有コンパイラの権限エラーで書けなかったため、同じテストを `-p:UseSharedCompilation=false --artifacts-path .artifacts-s4w` を追加して実行した。スキップは `RejectsExistingOutputAndPackageLinks`。
- 指定コマンドそのものも許可された環境で実行し、80 合格・1 スキップ・失敗 0（4 分 55 秒）。初回はダミーが追撃用の入力で包まれ 1 件失敗し、窓の場面を修正して再実行した。
- 窓の画面は自分で撮影できず、撮影・目視は実施していない。見た目や実際の窓での操作は未確認。配布版の起動確認も未実施。袋打ちの顔・装備は `BagSession` の練習生の既定表示で、キャラクターの外見を再現していない。
- 頭なし計算と窓の読込の間にファイターファイルが変わった場合は、異なる内容を再生し得る。再生中のファイル変更でも既存の見張りが場面を作り直す。
- ECC `tdd-workflow` とリポジトリ `code-reviewer` は利用可能な一覧になく、独立レビューは未実施。差分を自分で確認した。
