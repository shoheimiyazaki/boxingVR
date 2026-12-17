# ファイターの脳を Luau のスクリプトに（試作の記録と計画）

2026-12-17 開始。枝 `claude/luau-brain`。ユーザーの指定: ファイターは「自分と周囲の状況を入れ、行動を出す」ブラックボックスで、中身（ルール・連続の関数・何でも）を自由に入れられる。言語は Luau（`FIGHTER_PACKAGE_DESIGN.md` の段 P4。Jint/JavaScript は採らない）。

## 形

- 脳 = 1 本の Luau。`return function(sense) ... end` を返す。判断のたびに `sense`（名前つきの数の表）を受け、
  - `rules(sense)` を返す → ホストの教科書と教育のボット（今の `SwordsmanBot` / `BoxerBot`）の行動を使う
  - 数の配列を返す → 生の層（`FighterCommand` の数。**試作ではまだ行動にしない**）
- 今後: 技の層の部品（`strike("flow-men")`・`approach(d)`・`block()`）、種付きの乱数 `rand()`、連続の関数（`POLICY_FIELD_DESIGN.md`）を部品として渡す。

## 作り

| 部品 | 場所 |
|---|---|
| C の層（4 関数: `brain_new`・`brain_decide`・`brain_free`、スクリプトへ `rules`） | `native/luaubrain/luaubrain.cpp` |
| 組み立て（zig 0.17.1 の `zig c++`、Luau 0.705、`-ffp-contract=off`） | `native/luaubrain/build.sh`、出来た DLL は `native/luaubrain/bin/win-x64/` |
| .NET の包み・操作元の包み | `games/MiniRing/Brains/LuauBrain.cs`（`LuauBrain`・`BrainControl`） |
| 試合へ差し込む口 | `BoxingCorners.Mind`（作った操作元を包む。無ければ今のまま） |
| 確かめ | `... luauprobe --red jin --blue konrad --seeds 3 --seconds 20`、`LuauBrainTests` |

砂場: `os`・`math.random`・`math.randomseed` を外す、`luaL_sandbox`（全局は読みだけ）、割り込みで 1 回の判断の命令の予算（既定 20 万回）、JIT なし。

## 試作の結果（2026-12-17、開発機）

- `return rules(sense)` の脳を両者に毎フレーム（240 Hz）呼んで、刀の jin 対 konrad の 20 秒 × 3 種: **チェックサムが 3/3 で一致**。
- 1 回の判断 **3.2 µs**（sense 13 欄の表を書いて呼ぶ）。物理の 1 歩（約 0.7 ms）に対して 2 人分で約 1%（完了の条件 5% 以内）。
- 砂場のテスト 6 本（時計・乱数が無い、無限ループが予算で止まる、全局を書き換えられない、関数を返さないスクリプトは理由つきで断る）。

## 残り

1. Android（arm64、VR）の DLL を同じ build.sh で組み、Windows と同じ判断の数になるかを確かめる。
2. 技の層の部品と `rand()`（ボットの種付きの乱数）を渡す。生の層を `FighterCommand` にする。
3. パッケージの `mind/*.luau` を読む（今は「scripts not supported yet」で断る）。記録にスクリプトの中身を持つ（再生の一致）。
4. sense の欄を増やす（相手の刃・自分の傷など。感覚を通る値だけ）。
5. `POLICY_FIELD_DESIGN.md` の連続の関数を、Luau の部品として書く。
