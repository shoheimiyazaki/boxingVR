# Studio S7b: P1b〜S7a のレビュー指摘の修正

枝 `claude/studio-s7b`（S7a2 の上）。別の目のレビュー（Claude）の指摘。1 項目ごとにテストを足してコミット。動き・版は変えない。

1. **黙って捨てられる値（最優先）**: `PunchBook.Validated` は `Lead`・`ToBody` を既定へ戻し、フェイント以外の `Extend` を 1 に固定する。だが `MoveFile.Validate` はこれらを通し、ハッシュも変わり、Studio の move 場面は `Lead` をそのまま使って別の手を描く。→ `MoveFile.Validate`（または `FighterCharacter.WithMoves` の読み込み）で、`Validated` が書き換える値（Lead・ToBody が技の既定と違う、非フェイントで Extend≠1）を `InvalidDataException`（どの値が既定と違うかを文に入れる）にする。Studio の `HandOf` は技の既定の Lead を使い、ファイルの Lead を使わない。`movesexport` の出力はこの検証を通ること。
2. **`RequestMoveDrag` の待ち**: `StudioGame.Step` のドラッグ消化の catch を `Exception` にして `TrySetException`、待つ側にタイムアウト（例 10 秒）を付け「窓が応答しません」を返す。窓が閉じたときも完了させる。
3. **保存が作り直しを起こす・誤った体へ保存する競合**: `_punchScene` を `Current` と同じ読み込み結果（Loaded）に持たせて一緒に差し替える（`_punchScene` を別フィールドで先に代入しない）。`MoveHandle`/`DragMove` は Current と同じ参照から読む。自分の保存では `FighterWatcher` の再読み込みを走らせない（保存直後の自分の書き込みを無視する、または保存後に Watcher へ「この書き込みは済み」を知らせる）。他の編集（エージェント・外部）による変更は今までどおり再読み込み。
4. **一時ファイル**: `StudioMoveEditor.Save` は `moves/` の中に `.tmp` を作らない（パッケージ外の一時フォルダか、同じ階層でも読む側が `.tmp` を無視）。強制終了で `.tmp` が残ってもパッケージが読めること。
5. **`WeaponStyle` の `IncludeFields = true`**: 必要な型だけに限定する。既存のスタイル JSON の往復（読み → 書き → 読みで同じ）を既存の全スタイルに対してテスト。理由が不要なら外す。
6. **使われない flow**: 刀でない武器・`WeaponStyle` なしのキャラに flow の技ファイルがあるとき、読み込みで分かる誤りにする（「この武器では使われません」）。
7. **`ComboStepsJsonConverter`**: エラー文に不正な値とパス（何番目か）を入れる。名前は大文字小文字を区別しないで受ける。書き出しは数値のままで良いが、方針（名前で書かない理由）を `docs/MOVES.md` に 1 行。

完了: Studio / Move / FighterKit / Replay を分けて `--no-build` で通す。報告 `docs/plans/CODEX_REPORT_STUDIO_S7B.md`。途中で報告だけ書いて止まらない。
