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
| 組み立て（zig 0.17.1 の `zig c++`、Luau 0.705、`-ffp-contract=off`） | `native/luaubrain/build.sh`、出来た DLL は `native/luaubrain/prebuilt/win-x64/` |
| .NET の包み・操作元の包み | `games/MiniRing/Brains/LuauBrain.cs`（`LuauBrain`・`BrainControl`） |
| 試合へ差し込む口 | `BoxingCorners.Mind`（作った操作元を包む。無ければ今のまま） |
| 確かめ | `... luauprobe --red jin --blue konrad --seeds 3 --seconds 20`、`LuauBrainTests` |

砂場: `os`・`math.random`・`math.randomseed` を外す、`luaL_sandbox`（全局は読みだけ）、割り込みで 1 回の判断の命令の予算（既定 20 万回）、JIT なし。

## 試作の結果（2026-12-17、開発機）

- `return rules(sense)` の脳を両者に毎フレーム（240 Hz）呼んで、刀の jin 対 konrad の 20 秒 × 3 種: **チェックサムが 3/3 で一致**。
- 1 回の判断 **3.2 µs**（sense 13 欄の表を書いて呼ぶ）。物理の 1 歩（約 0.7 ms）に対して 2 人分で約 1%（完了の条件 5% 以内）。
- 砂場のテスト 6 本（時計・乱数が無い、無限ループが予算で止まる、全局を書き換えられない、関数を返さないスクリプトは理由つきで断る）。

## 段 2・3（2026-12-17）: 技の層・rand・パッケージから読む

スクリプトの書き方（パッケージの `mind/brain.luau`、目録に `"mind": { "scripts": ["mind/brain.luau"] }`）:

```lua
-- 突きだけの剣士: 間合いの外では構えて待ち、近づいたら突く
return function(s)
  if s.distance > 2.4 then return hold() end
  return strike("flow-tsuki")
end
```

| 返す物 | 意味 |
|---|---|
| `rules()` | 教科書と教育のボットにそのまま任せる（試合は脳なしと同じ） |
| `strike(name)` | 次の技をこれに（`techniques` の名前。間合いへの歩き・踏み込み・型・守りはボットのまま）。知らない名前は一覧つきで止まる |
| `hold()` | このフレームは新しく打たない（打っている技と守りは続く） |
| 数 12 個の配列 | 生の層（`BrainControl.RawFields`: 前・右への移動、顔の向き、両手の目標 [m] と握り、胴のひねり）。ボットを呼ばない |

- 全局: `techniques`（使える技の名前）、`rand()`（0〜1、ボットの種から splitmix64。整数だけなのでプラットフォームで同じ）。
- `sense` の欄: `distance`・`closing`・`armReach`・`opponentArmReach`・`stamina`・`faintness`・`injury`・`opponentInjury`・`opponentWinded`・`opponentDowned`・`downed`・`roundProgress`・`damageLead`・`time`（`BrainControl.SenseFields`）。
- 技の層を持つのは型で動く武器のボット（`SwordsmanBot`、`ITechniqueControl`）だけ。拳のボットは rules と生の層だけ。
- 読み込みのときにスクリプトを組んで確かめる（組めなければパッケージを読めない）。1 つの json のファイルではスクリプトを読めない（フォルダの mind/ に置く）。
- 記録: スクリプトはパッケージのハッシュに入る（`mind/*.luau` も数える）ので、記録の再生は同じ脳でだけ一致する。
- テスト: `LuauBrainTests`（砂場）・`LuauBrainPackageTests`（rules の脳 ≡ 脳なし、strike の脳は違う試合で同じ種なら同じ、知らない技・組めないスクリプトは理由つきで止まる）。動画: 突きだけの jin 対 konrad（種 5）で、間合いの外で構えて待ち、近づいたところで突いた。

## 段 4（2026-12-18）: 拳の技の層・判断の拍子・キット

- 拳のボット（`BoxerBot`）も `ITechniqueControl`: 技の名前 = 連打の表（と仕留めの表）の名前、`strike(name)` で次の連打を選ぶ（乱数を引かない）、`hold()` で新しく攻めに出ない。
- 判断の拍子: スクリプトが `{ decide = ..., interval = 0.15 }` を返すと、その間隔ごとに考え、間は前の判断を続ける（strike は計画に入ったので rules、hold・生の層は同じ物）。時計は試合の dt の和なので決定的。
- 外から入れる入力（プレイヤー・ホスト・`PassiveControl`・`StandGuard`）は脳で包まない。キットの立つドリル・人形の相手も脳を外す（`fighter check` の stand が脳の hold で止まった）。
- キット: スキーマの `mind.scripts` = `mind/*.luau` の 1 本、説明書 `FIGHTER_KIT.md` §3.1。`fighter check` は脳つきのパッケージで合格（突きだけの jin）。
- テスト: 拳の脳が連打を選び、拍子つきでも同じ種で同じ試合（`LuauBrainPackageTests`）、拍子の値と範囲（`LuauBrainTests`）。

## 段 5（2026-12-18）: 状況と行動を増やす・連続の関数の部品

- sense を 24 欄に: 足したのは `weaponReach`・`weaponLost`（自分の武器の長さと折れて失った長さ）、`opponentArmed`・`bladeDistance`・`bladeSpeed`・`bladeApproach`（相手の刃の先の位置と速さから。刃が無ければ 0 / 99 m）、`opponentSpeed`、`edge`・`opponentEdge`（場の縁まで [m]）、`busy`（技の途中か）。
- 行動 `move(forward, right)`（−1〜1、相手へ向かう前と右）と、その近道 `approach()`・`retreat()`・`circle(side)`。新しく打たず、技を出していない間だけ足を脳の向きへ（手・顔・守りはボットのまま。技の途中は足を上書きしない）。
- 全局 `ranges`（技の間合い [m]、刀などの型の技だけ）、`params`（目録の `mind.params`: 名前 → 数。殿堂の練習で鍛える係数の置き場所）。
- 連続の関数の部品: `linear(sense, w)`（重み × 欄の和 + bias）、`pick(scores, temperature)`（softmax の確率で 1 つ引く。名前の順で数えるので決定的。温度 0 は最高点）。
- 見本 `games/MiniRing/Brains/examples/policy.luau`: 技ごとに打つ・構える・詰める・下がる・回るの点数を `linear` で出し、`pick` で引く（if で場合分けしない）。係数は全部 `params` から（既定は手で置いた値）。
- 測定（`luauprobe --red jin --blue jin --red-only 1 --script …/policy.luau --seeds 8 --seconds 30`、赤だけ脳）: 赤 − 青の重みつきの点の平均は、脳なし −21.0、見本の脳 −38.0（同じ組でも赤が不利な鏡の組）。**係数を鍛えていない見本は教科書より弱い**。種ごとに違う試合になる（8/8 で別）。判断 1 回 47 µs（0.15 s ごと）。
- テスト: move・linear・params・pick の確率（温度 1 で点の差 log 3 → 約 3 : 1、温度 0 は最高点）、見本の脳は種が違えば違う試合・同じ種で同じ試合。

## 段 6（2026-12-18）: 殿堂で脳の数を鍛える

- `hall train --brain <spec.json>`: 遺伝子を脳の数（`mind.params`）にする。仕様のファイル = `{ "script": 脳のスクリプト（仕様からの相対パス）, "params": [{ name, low, high, start }] }`（1〜30 個）。候補は脳つきのパッケージ（`train/<id>/candidates/<候補>/`）で、終わりの候補は `train/<id>/<id>/`（`hall challenge --fighter` にそのフォルダを渡す）。殿堂に入れると `mind/*.luau` も一緒に凍結する。
- 刀の殿堂の仕様: `docs/arena/ladder/katana-first/brain/policy-spec.json`（見本 `policy.luau` の係数 19 個。技ごとの好み w.* は次元の上限のため外した）。
- 練習 jin-b1（親 jin-f1-t2 の体と教育、脳は見本、30 世代 × λ 12 × 8 種 × 上位 4 人）を tower32 で回している。

## 段 7（2026-12-19）: 見込みの守りを脳が決める（ユーザーの指定「見込みを使うかどうかはファイターの luau の脳に任せる」）

- 行動に添える `guess(action, on)`: 剣士のボットの見込みの守り（docs/WEAPON_DEFENSE.md §20.6）を、この判断から次の判断まで脳の決めにする（`SwordsmanBot.GuessThisFrame`、口は `IGuessControl`）。添えなければ教育の `SwordDefense.Guess` のまま。`true` のときは、読みが打ちを見つけていない間、いちばん早く着く見込みの打ちを守る（出る時間との比べは脳がした）。
- sense を 26 欄に: `guessTime`（今から振られたらいちばん早く着く時間 [s]）・`escapeTime`（その線の届く範囲の外へ止まった所から歩いて出る時間 [s]）。届く範囲の外・拳のファイターは 99。判断のときだけ求める（`WeaponDefense.ReadGuess`。線ごとに予備動作の読みを回すので拍子の間は求めない）。読むだけで試合は変えないので判断の版は上げない（脳を使わないファイターの試合は同じ）。
- C の層: `brain_decide` が `*guess`（1 / 0 / −1 = 添えていない）を返す。DLL を zig 0.17.1・Luau 0.705 で組み直した（`build.sh` のまま。前の DLL とハッシュは違うが、脳のテスト 29 件は入れ替えただけで同じに通った）。
- テスト: `LuauBrainTests.Guess_AddsTheGuessChoiceToAnAction`、`GuessGuardTests.ReadGuess_*`・`TheBrainDecidesTheGuess_OverTheEducation`（教育で切でも脳の true で見込む、教育で入でも脳の false で見込まない）。

## 残り

1. Android（arm64、VR）の DLL（zig には Android の C ライブラリが無い。NDK か別の道）と、Windows と同じ判断の数になるか。
2. 殿堂の練習（CMA-ES）で `mind.params` を鍛える（殿堂の道具は枝 `worktree-ladder` にある。この枝を入れてから）。
4. リリースのキットに DLL を同梱する手順（発行の §7）。`pack` で脳つきのパッケージが zip に入るかを確かめる。
