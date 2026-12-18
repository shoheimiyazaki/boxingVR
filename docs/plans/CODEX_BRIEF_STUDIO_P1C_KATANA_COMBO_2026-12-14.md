# Studio P1c: 刀の流れる型を技ファイルから読む ＋ コンボを名前で持つ

前提: P1a/P1b（`docs/plans/CODEX_REPORT_STUDIO_P1A.md`・`_P1B.md`、`docs/MOVES.md`）。枝 `claude/studio-p1c`（P1b の上）。2 段に分け、段ごとにコミット。

## 段 1: 刀（katana）の flow 型をパッケージの moves から読む
- `SwordForms.KatanaFlow.cs` の型（P1a で `tools/movesexport` が出した 17 種）を、ファイターのパッケージに同名の `*.move.json`（kind=flow）があればそのキー（ラボ座標・時刻）で置き換えて `FlowForms.Build` に通す。構え・握り間隔・片刃かは今までどおり呼び出し側（P1a 報告の申し送り）。無ければ C# の値のまま。
- 反映の場所は P1b で拳をつなげた所（スタイル解決の最後）にそろえる。`FormSwordsman` が表を引く所に差し込み、ほかの武器（Longsword・SwordShield・Club・Bat）には触らない。
- 未知の名前・不正な鍵は読み込み時の誤り（P1a と同じ検証）。試合中は固定。

## 段 2: コンボを名前で持てるように
- `Combo.Steps` は `Technique` の列。技名（P1b の名前表）の列でも書けるようにし、JSON（スタイルの `Combos` 相当があればそれ、無ければ新設せず既存の読み込みに名前形式を足す）で名前の列を受ける。内部は今の `Technique` へ解決（列挙は廃止しない）。未知の名前は誤り。
- 既存のコンボ表（`Combo.Defaults`）を名前の列に書き換えても結果が同じであることをテストにする。

## 守ること
- **動きを変えない**: 既定値の moves を置いた刀ファイターは置かないものとビット一致（同じ種で全チェックサム一致のテスト。固定期待値は書かない）。版は上げない。
- 種類での分岐を書かない（CLAUDE.md §1.3）。`BoxerBot` の判断・`TechniqueExecution` は触らない。
- 値を変えたファイルで経路が実際に変わる物理量のテストを段 1 に 1 つ（例: 面の振りの到達点を変えると拳でなく刃先の位置が変わる）。
- MCP `fighter_move_validate` の `diff` が flow でも返ること。

## 完了
関連テスト（Move / FighterKit / Replay / Sword 系）を分けて `--no-build` で。報告 `docs/plans/CODEX_REPORT_STUDIO_P1C.md`（やったこと・確かめたこと・残し）。途中で報告だけ書いて止まらない。
