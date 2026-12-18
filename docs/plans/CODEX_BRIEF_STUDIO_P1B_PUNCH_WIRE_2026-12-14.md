# Studio P1b: 拳の技ファイルを実行部へつなぐ（拳だけ）

前提: P1a（`MoveFile`、`moves/*.move.json`、`docs/MOVES.md`、`docs/plans/CODEX_REPORT_STUDIO_P1A.md`）。枝 `claude/studio-p1b`（P1a の上）。

## 目的
パッケージの `moves/<名前>.move.json`（kind=punch）を、そのファイターの技表（`BotStyle.Punches` = `PunchBook`）へ**技の名前で**反映する。これでファイルを書き換えるとその人の拳の経路が変わり、窓・MCP・ボットが同じ値を使う。拳だけ。flow（刀など）・`Technique` 列挙の廃止・`Combo` の名前化は**やらない**（次の段）。

## 内容
1. 技の名前 ↔ `Technique`（拳 12 種）の対応表を 1 か所に置く（`PunchBook` の隣）。`movesexport` の名前と一致させる。
2. ファイターの読み込み（`CharacterRoster` / `FighterPackage` → スタイル解決。`EducationResolver` の流れを読んで、教科書 → 教育の差分 → moves の順で最後に重ねる場所を決める）で、`moves/` の punch ファイルを `Punches` に上書きとして反映。`PunchBook.Validated()` を通す。無いファイルは教科書のまま。
3. 未知の名前・kind 不一致・範囲外は読み込み時に分かる誤り（P1a の検証と同じメッセージ）。黙って無視しない。
4. 試合中は固定（§1.8）。記録の「試合開始時の教育」に moves の内容が入ること（ハッシュ・再生）を確認。

## 守ること
- **動きを変えない**: 既定の値を書き出したファイル（`tools/movesexport` の出力）を置いたファイターは、置かないファイターと**ビット単位で同じ試合**になる（同じ種で `ReplayTests` 流のチェックサム一致をテストにする。固定の期待値は書かない）。版は上げない。
- 種類での分岐を書かない。`Technique`・`TechniqueExecution`・`BoxerBot` の判断には触らない（`Punches` の値が入る経路だけ使う）。
- 別の値のファイルを置くと拳の経路が変わる（例: Duration を変えた jab が実際に遅くなる）ことを物理量で確かめるテストを 1 つ。
- MCP `fighter_move_validate` に、反映後の値（技表のどの値が変わるか）を返す `diff` を足す。

## 完了の条件
- 関連テスト（Move / FighterKit / Replay 系）が通る。広い filter は host が落ちるので分けて `--no-build` で。
- 報告 `docs/plans/CODEX_REPORT_STUDIO_P1B.md`: やったこと・確かめたこと・残し（flow・Combo 名前化・Technique 廃止）。段ごとにコミット。途中で報告だけ書いて止まらない。
