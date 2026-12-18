# S7c 報告（Claude が実装。Codex は着手せず終了）

- `studio_edit_move` の返事に `measure`（直す前・後の袋 8 秒・seed 1 の J・エネルギー・近づく速さ・有効質量・当たり数と `deltaImpulseNs`）を追加。測りは `play` と同じ `BagSession`。武器持ち・袋の型が無い技は `measure: null`。
- 元に戻す: `StudioMoveEditor.Undo`（履歴 20 件、メモリのみ、無かったファイルは削除）と MCP `studio_undo_move`。履歴は `Save` の中で積むので、窓の保存も同じ履歴に入る。
- 未実装: 窓の move 場面の J 1 行表示と Ctrl+Z（窓は `Undo` を呼ぶだけで足せる）。実機確認なし。
- テスト: StudioMoveEditor 3 / FighterKitMcp 5（スキップ 1）、失敗 0。版定数の変更なし。
