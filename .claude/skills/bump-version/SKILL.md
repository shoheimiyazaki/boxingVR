---
name: bump-version
description: Fighter.BodyVersion（体の版: 体の物理・当たり・静的な形）・MaterialTable.Version（材料の版: 材料の値と局所の式）か BoxerBot.LogicVersion（ボットの判断）を上げる。物理・判断を変えたとき、枝をマージして版がぶつかったとき、チェックサムのテストが変わったときに使う。
---

# 版を上げる

1. **上げるかを決める**: 同じ種・同じ入力で試合の結果が変わるなら上げる。変わるか分からなければ `bash tools/remote-same.sh`（枝分かれの点と比べる。0 = 同じ、1 = 違うのに版が同じ、3 = 違って版も上がっている）。体・当たり・リングと部屋の当たり判定 → `BodyVersion`（`games/MiniRing/Fighter.cs`。旧名 `PhysicsVersion` は同じ値の別名）。材料の値・材料の局所の式（`Aigis.Physics.Voxels`）→ `MaterialTable.Version`（`games/MiniRing/Materials/MaterialTable.cs`、docs/VERSIONS.md「MaterialVersion」）。ボットの判断・教科書の既定の判断 → `LogicVersion`（`games/MiniRing/Bots/BoxerBot.cs`）。描画・音・HUD だけなら上げない。
2. **今の値を見る**: `dotnet run --project games/MiniRing.Arena -c Release -- version`。master と並行の枝の値も見る（`git show master:games/MiniRing/Fighter.cs | grep "BodyVersion ="`）。ぶつかるなら両方より大きい番号にする。
3. **定数を書き換える**: 注釈は今の版の 1 行だけ（`// N: 何を変えたか。履歴は docs/VERSIONS.md`）。前の版の文はコードに残さない。
4. **履歴を足す**: `docs/VERSIONS.md` の該当の節の**先頭**に `- **N**: 何を変えたか（なぜ・測った結果・関わる docs）。` を 1 行。作業の枝では番号の代わりに `- **次の版（枝 `claude/<題>`）**: …` と書く（番号は統合役が付ける）。`DocsRulesTests` が、先頭の行と定数の番号が合うかを見る。マージなら合わせた枝の名前と番号を書く。
5. **チェックサム**: テストは版ごとに取り直す固定のチェックサム（金型）を持たない（2026-11-20 から。`CharacterSamenessTests` は同じビルドの中の比較、`StepCostRegressionTests` は割り当ての上限だけ）。版を上げても取り直すテストは無い。記録の再生・同じビルドでの比較（`ReplayTests`・`BotExecutionBaselineTests`・`CharacterSamenessTests`）が落ちたら、それは決定性か教育の届き方が壊れた印なので原因を調べる（期待値を書き換えて合わせない）。どの場面の試合が変わったかは `bash tools/remote-same.sh` が名前と最初にずれた行を出す。
6. **確かめる**: `bash tools/remote-test.sh fast`（速い段）→ 完了前に `bash tools/remote-test.sh`（全部）。
