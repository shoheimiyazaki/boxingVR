# 物理レイヤーの整理 — 立て直した計画（2026-12-08、master fc59a151・体の版 118・材料の版 3 の上、枝 `claude/physics-layers`）

ユーザーの指示（2026-12-08）: 「歩くブランチは撤廃した計画を新しく立てなおして、sonnet で物理レイヤーを整理するタスクを再開させて」。
上位の考え方は [憲法](../PHYSICS_CONSTITUTION.md)・[PHYSICS_LAYERS_MAP.md](PHYSICS_LAYERS_MAP.md)（V1〜V14 の違反の表）・[PHYSICS_FOUNDATION_PLAN.md](PHYSICS_FOUNDATION_PLAN.md)（段）。この文書はそれらの §5（順 1〜11）を、**立つ・歩くを外して**並べ直したもの。食い違えばこの文書が優先する。

---

## 0. 前提（何が変わったか）

- **立つ・歩く（支えの関節トルク化）はこの計画から外した**。本体の釣り合いの枝は凍結した（`docs/archive/balance_2026-12/`・判定 `docs/arena/balance_judge_2026-12-08.md`）。部品式に立つ体の研究は、ユーザーが将来のために枝 `claude/layers-boxing-1e2e27` で並行して続ける（**この計画とその枝は混ぜない**。この枝のコードを取り込まない・その枝のファイルを触らない）。動きの研究はラボ（RagdollBalanceVGV）。
- **試合の体はホバーで立つ体（`FighterTuning.Default`）のまま**。V1（外の力: ホバー・起こすねじり・体を運ぶ力）・V9（反作用の無い腕の力）・V13（起き上がりの近似の力）は DEBT の近道として**残す**。この計画では消さない。
- 済み（master）: 順 1〜3（物差し・L1 の試験片・材料の表の分離）、段 1 の一部（体重と慣性をボクセルの実測から、175 cm の基準の体、107）、段 2a（背骨 20 Hz・肩 45 Hz・肘 60 Hz の関節、110）。
- 済み（この枝、`claude/layers-boxing-1e2e27` から写した 3 コミット）: S2-1 体のグラフ（`games/MiniRing/Body/BodyGraph.cs`・`BodyGraphTests`、読むだけ）、S2-2 の移動（`HumanoidRagdoll` を `Aigis.Physics` から `games/MiniRing/Body/` へ。生成の順と数値は不変、古い `Ragdoll` を削除）。立つ体の試験（`BoxingOnStandingBodyTests`）と旧い計画書は写していない。

## 1. 順と完了の条件（上から。前が済むまで次へ進まない。各段は 1 つの区切り = 1 つのコミットの束）

| 順 | 段 | 中身 | 完了の条件 | 版 |
|---|---|---|---|---|
| P0 | 土台の確認 | この枝で速いテスト・全テスト（tower32）を回し、写した 3 コミットで何も変わっていないことを確かめる。`ReplayTests`・`FixedSimulationTests` 一致、`perf` の 1 フレームが ±20%。`ArchitectureRulesTests.KnownEngineBodyNames`（V3）の今の一覧を本書 §4 に書く | 全テストが master と同じ件数で通る。物理・チェックサム不変 | 不変 |
| P1 | S2-2 の残り（V3） | `Aigis.Physics` に残る人体の知識（`HumanoidRagdoll*` の残り・`ArmChain`・`LegChain`・`AddLegServos`・`ChestFrontPanel*` など、`KnownEngineBodyNames` が挙げる物）を `games/MiniRing/Body/` の「人型の作り方」へ移す。`Aigis.Physics` には剛体・関節・トルクの入口（`ArticulatedBody` 相当）だけ残す | `KnownEngineBodyNames` が空。`BodyGraph.Signature()` が移す前後で一致（同じビルドで比べる。固定値を写さない）。`ReplayTests` 一致 | 不変（崩れたら +1） |
| P2 | S2-3 `FourLegged` を生成から消す（V2 の生成側） | `BodyBuild`・`BodyMassTable`・`BodySizing`・生成（`Fighter.cs`・`Fighter.Joints.cs`）・`CharacterFile`/`CharacterMaker` の `FourLegged` の寸法の分岐を、体の記述の**寸法の値**へ。生成は体の記述から作る。`Fighter.Quadruped.cs`・`Footwork`（V8）・ボットの `FourLegged` は**残す**（足運びは立つ・歩くの側なので、この計画では触らない） | 生成の側に `FourLegged` が 0。ガルヴァ（四足）・人型・多肢（`AlienTests`）の既存テストが全部通る | +1 の見込み（119） |
| P3 | S2-4 関節を硬く（V11、DEBT「関節のつなぎ」） | 股・膝・足首・首の位置の拘束を段 2a と同じやり方で（`FighterTuning` の Hz・解法の反復・下位ステップ）。`perf` で決める | `LegJointGapTests` の開きの上限を今の 1/2 に締めて通る。`perf` ±20%。名簿の主なドリル（`attacklab`・`guardlab`）が崩れない | +1 |
| P4 | 段 1 の残り（V12） | 部位の重心をボクセルの重心へ（関節の付け根・当たりの箱もずらす。P1 で生成を持ち直した後なので安い）、慣性の非対角、手の質量（素手 0.16 kg の近道 → 実物 ≈0.45 kg。材料の版に響くなら材料の版も上げる） | 部位の質量・重心・慣性がボクセルの積分と一致する試験（`BodyGraph` の上で、体の種類の if 無し）。試合・ドリルの崩れを測って記録 | +1 |
| P5 | 打撃の一本化（V4） | 拳の重さを `PunchMechanics.ImpactMass`・`Fighter.ImpactMass` の有効質量の式でなく、接触の解の力積から出す。武器も同じ道 | 同じ現象に式が 1 つ（`ImpactMass` の消去）。右ストレートの渡った運動量が、腰の回り・踏み込みで物理として増える試験。名簿の総当たりで威力の分布を前後で比べて記録 | +1 |
| P6 | 層の口（V7・V5・V10） | (a) 感覚の出口（L3c）: 相手の位置・手・刃の位置を目の残りに応じて遅らせ・ぶらす（ユーザーの決定 B。傷み・体格・死角は真の値のまま、種付き）、(b) 団体の再生を L3a の生理の値として渡す口に（L6 は値を渡すだけ）、(c) `Fighter.cs`・`BoxingGame.cs` を層ごとのファイル・クラスへ分ける（振る舞い不変の移動から） | `ArchitectureRulesTests` に L5 が真の値を読まない・L6 が体へ書かない検査が足され、既知の一覧が空。`BoxerBot.LogicVersion` +1（感覚が変わる） | (a) 判断 +1、(b)(c) 不変 |
| P7 | 相似の倍率を消す（V6、DEBT 9） | `BoxerAnatomy.Doll` の倍率を外し、実物の材料の値で試験片と試合が成り立つかを測る | 試験片が実物の範囲、試合の壊れ方が崩れない（崩れたら記録して戻す） | 材料の版 +1 |

**入れない物**: 計画の旧い順 6（支えの関節トルク化）・7（N 本の足運び）・9（倒れる・起き上がる）。足運び（`Footwork`・`Fighter.Quadruped.cs`）・立つ制御（`StandController` ほか `Locomotion/`）・`SupportPairFight` 系の設定は触らない（壊さないことだけ確かめる）。

## 2. 進め方の決まり

- 実装は Sonnet のセッション（この枝 `claude/physics-layers`、ワークツリー `.claude/worktrees/physics-layers`）。判断・採否・結果の確かめは Opus（統括）。
- 1 つの段の中で 2 つ以上を同時に変えない（CLAUDE.md §6）。振る舞いを変えない移動と、物理を変える変更は別のコミットにする。
- 各段の終わりに: 速いテスト → 全テスト（`bash tools/remote-test.sh`、tower32）→ 本書 §4 に記録（何を・測った数・崩れたテストとその扱い）。テストの期待値を直すのは物理として間違っていたときだけで、理由を書く。
- 版: 体を変えたら `Fighter.BodyVersion`、材料なら `MaterialTable.Version`、判断なら `BoxerBot.LogicVersion` を仮の番号で上げ、`docs/VERSIONS.md` に「仮・physics-layers」と書く（確定は統合役）。
- 見た目に関わる段（P3・P4・P5）は、`video --red champion --blue swarmer --seed 1 --seconds 30` を前後で撮って `py -3 tools/sheet.py` で見る。
- 書いたら別のレビュー用エージェントで見て、指摘は直すか理由を書く。
- master へのマージ・プッシュはしない（統合役がする）。段ごとに「出せる」と報告する。

## 3. 区切りの報告

P0・P1 が済んだら 1 回報告する（V3 が空になった区切り）。以後は段ごと。報告: やったこと・全テストの結果・版・崩れたテストと扱い・残り。

## 4. 記録（作業しながら足す）

### P0 土台の確認（2026-12-08、枝 `claude/physics-layers` 065b2581）

- 速いテスト（ローカル `dotnet test --filter "TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe"`）: 973 件合格・0 失敗・2 スキップ。
- 全テスト（`bash tools/remote-test.sh`、tower32、12 並び、6.1 分）: 実行 1884・合格 1884・失敗 0・未実行 29（合計 1913）。`ReplayTests`（24 件）・`FixedSimulationTests` を含め全部通る。README の「1883 件」は 2026-12-06 の古い数字で、master fc59a151 との差で枝が足したテストは `BodyGraphTests` の 2 件だけ（`git diff fc59a151 HEAD -- tests`。他は移動に伴う using の直し）。
- `perf --scene fist --seconds 20 --seeds 1`（ローカル、移動後・P1 の前）: チェックサム `96558cd36b54cca8`（計測あり・なし一致）、物理 1 フレーム平均 2.66 ms・p99 6.82 ms。master のビルドとの直接比較は撮っていない（移動は生成の順・数値を変えず、`ReplayTests` が一致しているので、固定値でなく同じビルドの前後で比べる方針）。
- `KnownEngineBodyNames` の P0 時点の一覧: **`src/Aigis.Foundation/Voxels/StepProfile.cs` の 1 件だけ**（計測の欄の名前 `Elbows`）。`HumanoidRagdoll`・`ArmChain`・`LegChain`・`AddLegServos`・`ChestFrontPanel*` は S2-2 の移動（e8917fe5）で `games/MiniRing/Body/` に出ており、`Aigis.Physics` には人体の名前が 0 件（`(Humanoid|Elbow|Knee|Pelvis|Shoulder|Forearm)` とコメント外の部位語を grep して確認。残るのは例示のコメントだけ）。

### P1 S2-2 の残り（V3）

- 計画の想定（`HumanoidRagdoll*` の残りを移す）は、移動の 3 コミットで済んでいた。残りは `StepProfile.Slot.Elbows`（肘の接触の計測枠）の名前だけだったので、`LimbContacts` に改名した（`BoxingGame.cs`・`PerfCommand.cs`・`StepProfile.cs`。意味は `ResolveElbows` を囲む枠のまま）。`KnownEngineBodyNames` を空に（`ArchitectureRulesTests`）。DEBT「L0 が人体を知る」の項目を消し、CLAUDE.md §8 の項目名からも外した。
- 版: 変更なし（`BodyVersion`・`MaterialTable.Version`・`LogicVersion` とも不変。改名は計測の枠名だけ）。`perf` のチェックサム `96558cd36b54cca8`（計測あり・なし一致）は前後で同じ。`BodyGraph.Signature()` は生成に触れていないので不変（`BodyGraphTests` 通る）。`perf` 平均 2.55 ms（誤差内）。
- レビュー（別のエージェント）: 移動 e8917fe5 は名前空間・using・コメント 1 行以外の差が無く、振る舞いは同じ。`Elbows` の旧名に頼るスクリプトは無い（旧い `docs/perf/*.md` の表に残るだけ）。指摘 1 件を**直さず記録**: `StepProfile`（`Aigis.Foundation`）には `FistHits`・`Kicks` の枠名と `Fighter`・`BoxerBody` を挙げるコメントも残り、`KnownEngineBodyNames` の正規表現（Humanoid|Elbow|Knee|Pelvis|Shoulder|Forearm）には見えない。つまり「V3 が空」はこの狭い正規表現の下での話で、`StepProfile` は実質ゲーム側の計測の道具が L0 にある形。直すなら `StepProfile` を `games/MiniRing` へ移す（`Aigis.Foundation` の他の計測が使っていないか要確認）別の整理で、P2 以降の対象ではない。地図の V3 の場所の列の古いパスは直した。
- テスト: `ArchitectureRulesTests`・`BodyGraphTests` 37 件合格。全テスト（tower32、ea6dc60e）: 実行 1884・合格 1884・失敗 0・未実行 29（合計 1913、P0 と同じ件数）。


### P2 S2-3 `FourLegged` を生成から消す（2026-12-08、コミット c20db9b7）

- **やったこと**: 体の種類の違いを値の記述 `BodyPlan`（`games/MiniRing/Body/BodyPlan.cs`: 部位ごとの寸法の基準 `PartDimension`（係数 × 身長 × 軸ごとの体格の比）・脚の基本の対の数・尖った足先・胴を分けられるか・胸と骨盤の溶接・関節の固さに `FighterTuning` を使うか・足の蝶番の取り方・体を作る材質 `AnatomyStyle`）に集め、生成が `BodyBuild.Plan` の値だけを読むようにした。`BodyBuild.ScaleOf` の `when FourLegged` の表は `BodyPlan` の値の表へ、`BoxerBody`（材質・衣装・頭と脚の自前の格子・板・顔の層）は `AnatomyStyle`（`HumanAnatomyStyle`・`AlienAnatomyStyle`）へ、`BodyMassTable` の鍵は `BodyPlan` へ、`Fighter.cs` の生成（`BuildDetachable` の分け胴・足先・後ろの脚の組・足底の高さ）、`Fighter.Joints.cs` の `JointHz`・溶接、`FighterTuning`（足の蝶番・つま先の質量）、`BodySizing`（基節の質量）、肖像・描画の目（`HasFaceLayer`）を同じ値から読むように。新しい種類は `BodyPlan` へ値の組を足すだけで作れる（生成に「四足なら」を書かない）。
- **残した物（この計画の外）**: `BodyBuild.FourLegged`（bool）は、体の記述を選ぶ入力の境界の印として残した（キャラクターファイル・キャラメイク・`BodySizing.Solve` の引数・既存テストの互換。`BodyBuild.Plan` が引く）。足の運び・歩き方・立つ制御・ボットの判断・操作・描画・武器の持ち方（`Fighter.cs` の制御と IK・`Fighter.Support/Balance/Crouch.cs`・`Locomotion/`・`BoxerBot`・`FrontLegStrike`・`VrPlayerMapper` ほか）はまだ `FourLegged` を読む（V8、DEBT）。新しく読むファイルが増えたら落ちる検査 `ArchitectureRulesTests.BodyGeneration_ReadsThePlan_NotTheSpeciesFlag`（一覧は境界 3 ファイル＋生成の外 16 ファイル。ファイル単位なので、一覧にある `Fighter.cs` の生成部分の新しい読みは拾えない）を足した。
- **振る舞いは不変（直接比べた）**: 書き換えの前後で、名簿の全 29 人と galva の六足・八足（計 31 体）の `BodyGraph.Signature()`・試合のチェックサム（開始時と 240 歩後）・全質量・骨盤と足の箱・`BodySizing.PhysicalMassKg`・脚の対の数を書き出して `cmp`（一時の Probe `ZzSpeciesSnapshotProbe`、コミットしていない）: **完全に一致**。浮動小数の掛ける順は元のまま（係数 × 身長 × 比）。よって**版は上げていない**（計画の見込み +1 = 119 は不要になった。体の物理は変わっていない）。
- **テスト**: 速い・全テスト（tower32）1922 件中 1893 合格・0 失敗・29 未実行（P1 の 1913 件から +9 = `BodyPlanTests` 8 件（全記述 × 全部位の寸法が身長に比例・体格の比が自分の軸にだけ効く・脚の対の数・記述の往復）と上の検査 1 件）。`AlienTests`・`MultiLegBodyTests`・`BodyGraphTests`・`Character*` を含む（ガルヴァ・人型・多足の既存テストは全部通る）。
- **レビュー（別のエージェント）**: 振る舞いの違い・取りこぼしは無し（`ScaleOf` の掛ける順・`lookPalette` の `ref`・衣装の null・`JointHz` の反転・鍵の等値・静的初期化の順・JSON の `[JsonIgnore]`）。指摘 1 件は検査の限界の明記（上）で扱った。
- **次の候補（P6(c)）**: `StepProfile`（`Aigis.Foundation`）の `FistHits`・`Kicks` の枠名と `Fighter`・`BoxerBody` を挙げるコメントは、P6(c)（層ごとにファイルを分ける）の候補として残す（P1 のレビュー指摘。`Fighter.cs` を層ごとに分けるとき、上の検査の限界も消える）。
