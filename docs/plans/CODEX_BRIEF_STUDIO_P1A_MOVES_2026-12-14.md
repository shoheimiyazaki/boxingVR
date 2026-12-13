# Codex への指示書: P1a — 技の経路をファイルに（`*.move.json` の形式・検証・パッケージ統合）

先に [CODEX_BRIEF_STUDIO_2026-12-11.md](CODEX_BRIEF_STUDIO_2026-12-11.md)（共通の決まり）、`CLAUDE.md` の軸（§1.1〜§1.3・§1.6・§1.8）、[FIGHTER_PACKAGE_DESIGN.md](FIGHTER_PACKAGE_DESIGN.md) §3.2・§8.3、[FIGHTER_STUDIO_PLAN.md](FIGHTER_STUDIO_PLAN.md) §3.8 を読む。枝 `claude/studio-p1a`（`claude/studio-s5w` から）。

## 目的

窓の S7（経路のキーをギズモで調整）とエージェントによる技づくりの前提として、技の経路をファイルで持てるようにする。**今回は P1 の前半（P1a）**: 形式・読み書き・検証・パッケージへの統合・今の技との往復一致まで。技の列挙 `Technique` を名前引きに替える実行部の置き換え（P1b）は触らない。

## 方針（Claude が決めたこと。変えたい理由があれば報告に書く）

- ファイルは 2 種類（`kind`）: **`punch`**（`PunchSpec` の値。既存の `PunchMove`・`PunchRanges` と同じ項目と範囲。新しい式を作らない）と **`flow`**（手・胴・腰・脚の鍵の列。`FlowForms` の `HandKey`/`TorsoKey`/`HipKey`/`LegKey` と同じ項目）。座標は体の枠（腕の長さ = 1）、威力の倍率の欄は作らない（§1.3）。
- 読む時点で**厳密に検証**する: 未知の項目・有限でない数・範囲外・時刻が増えない鍵・空の鎖はエラー（ファイル名と項目名を出す）。範囲は `PunchRanges` と同じ表を参照し、二重に書かない（§1.5）。
- 決定的（§1.6）: 読み込みで乱数・時計を使わない。同じファイル → 同じ `SwordMotion` のフレーム列。

## やること（優先順）

1. **形式と読み書き**: `games/MiniRing/Motion/MoveFile.cs`（新規）に `MoveFile`（id・kind・extends 無し（今回は作らない）・tunable の範囲・中身）と `MoveFile.Load/Save/Validate`。JSON の例と項目の意味を `docs/MOVES.md`（新規）に書く。
2. **今の技との往復一致**: (a) 既定の `PunchBook` の拳 12 種を `punch` ファイルへ書き出し、読み戻した `PunchSpec` が元と等しい。(b) `FlowForms` で作っている型のうち、表（鍵の列）だけで書けているもの（`KatanaForms` など。補助の関数・共有の構えの式でキーを作る型は C# のまま残し、残した型と理由を `docs/MOVES.md` に一覧する）を `flow` ファイルへ書き出し、読み戻して作った `SwordMotion` のフレーム列が元とビット単位で一致する。書き出しの道具は `tools/` か Arena の小さなコマンド（`movesexport`）にする。
3. **パッケージ統合**: `fighter.json` と同じパッケージの `moves/*.move.json` を読み（`FighterPackage` の既存の読み書き・ハッシュの仕組みに載せる。`moves/` の中身もパッケージのハッシュに入る。`docs/CHARACTERS.md` の「予約: 段 P1」の記述を更新）、MCP に `fighter_moves`（一覧）と `fighter_move_validate(id, file)` を足す。`vgv-fighter check` に、`moves/` の全ファイルが検証を通る項目 `moves` を足す。**この段階ではファイターの動きは変えない**（読んで検証するだけ。実行部への接続は P1b）。
4. **テスト**: 往復一致（上の (a)(b)）、検証のエラー（範囲外・NaN・時刻が戻る・未知の項目・空）、パッケージのハッシュが `moves/` の変更で変わる、`check` の `moves`、MCP の 2 ツール。固定チェックサムは書かない（CLAUDE.md §4.5）。

## 完了の条件

- 速い段のテストが通る（`dotnet test tests/MiniRing.Tests --filter "TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe" -p:NuGetAudit=false`）。体・材料・ボットの版は上げない（動きを変えないので）。`ExpectedTools` の一覧（`FighterKitMcpTests`）を更新。
- 報告 `docs/plans/CODEX_REPORT_STUDIO_P1A.md`: やったこと・確かめたこと・C# のまま残した型と理由・P1b（`Technique` の名前引き化・実行部）への申し送り。途中で報告だけ書いて止まらず、テストが通るまで続ける。

## 触ってよい所

`games/MiniRing/Motion/**`（読み書きの追加のみ。既存の鍵の値・式は変えない）・`games/MiniRing/Characters/**`（パッケージ。`FighterPackage.cs` が今 `moves/` を予約領域として拒否しているので、許して読むように変える）・`games/MiniRing.FighterKit/**`・Arena の小さな書き出しコマンド・テスト・文書。`Technique`・`PunchBook`・`TechniqueExecution`・`BoxerBot` の判断は触らない（並行の `claude/boxer-training` が変えている）。
