# ラボのボクサーの見本を本体の技へ（2026-12-08、枝 `claude/lab-boxer-moves`）

お手本: ラボ（`E:/repos/ClaudeProjects/RagdollBalanceVGV`、master `e73db38`）の `docs/notes/2026-12-08-boxing-samples.md` と `games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.Power.cs`、動画 `media_tmp/walker/s_*.mp4`（ラボのワークツリー `agitated-mestorf-c12da2` の下）。
ラボの体（ホバーの歩く体）と本体の体は違うので、移すのは**目標の経路と時刻の考え方**だけ（コードは移さない）。体の物理（`Fighter.cs`・`FighterTuning` の体の値・`BoxingGame` の当たり）は触らない（`claude/physics-layers` が並行して変えている）。

## 1. 本体の仕組みとラボの違い（棚卸しの前提）

| 層 | ラボ（`BoxingTrack`） | 本体（`TechniqueExecution`・`FighterCommand`） |
|---|---|---|
| 脚（後ろ足の蹴り・沈み・重心の前への寄せ） | 部位ごとの鍵（`Legs`: `Drop`・`ShiftForward`） | `Step`（脚のバネを前へ放つ、`GroundDrive`）・`HeadOffset` の下げ。**溜めた拳（連打の 1 発目）だけ**が蹴っていた |
| 腰の回り | `BoxingPose.Hip`（骨盤の向きのずれ）を胴より先に | 標準の体（分割胴）は**両手の目標の前後・左右の差から**腰 → 腹 → 胸の順に回る（`PunchMechanics.TorsoTwist`・`AdvanceTorsoChain`）。`TwistBias` は分割胴では肘打ちにしか効かない |
| 胴のひねりの溜め | 腰が回る間は胴を逆へ（0.10 秒） | 溜めた拳は溜めの間に打つ手の肩を引く（`LoadCock`）。溜めない拳は無し |
| 引き手 | 打たない手をあご（後ろの手の構え）へ | 無し（打たない手は構えのまま） |
| 拳 | 腰・胴が回りきる手前から伸ばし、最後に着く | 拳の目標は技の始めから動く（溜めた拳は `HandPhase` で 0.02 秒先へ） |

体重の乗せ方（後ろ足の蹴り → 腰 → 胴 → 拳の順にピークが遅れる）が本体で欠けていたのは、**溜めの無い拳**（連打の 2 発目以降・カウンター・ストップジャブ・意図操作の素早い拳）。
本体では腰・胴は手の目標の差から回るので、「腰を先に」は**引き手（打たない手を先に引く）と拳の目標を遅らせること**で入力から書ける。

## 2. 棚卸し（ラボの 19 種・場面のコンビネーション ↔ 本体）

| ラボ | 中身 | 本体 | 差 | 扱い |
|---|---|---|---|---|
| StepJab | 一歩を振り出しながらのジャブ、着地と拳を合わせる | `Jab`（`StepIn` 0.6 の歩き）＋ ステップ（`_step`、間合いを詰める時だけ） | 拳と足の着地を合わせない。溜めない 1 発目は蹴らない | 一部: 蹴り（`PunchDrive`）で拳と同時に脚のバネを放つ。着地に合わせる時刻は残す（§5） |
| PowerJab | 後ろ足の押し → 腰 → 胴 → 前の手 | `Jab` | 溜めない時は脚・腰の先行が無い | **足す**: 体を先に（`BodyLead`）・蹴り（`PunchDrive`） |
| PowerCross | 蹴り 0.07→0.16・腰 0.18・胴（逆へ溜めて）0.21・拳 0.21、前の手をあごへ | `Cross` | 溜めない時は先行・引き手が無い | **足す**: 体を先に・引き手（`Hikite`）・蹴り |
| PowerLeadHook / RearHook | 腰を逆へ溜めて回す、反対の手をあごへ | `LeadHook` / `RearHook` | 同上 | **足す**（同じ 3 つ。フックかどうかで分けない） |
| PowerLeadUppercut / RearUppercut | 沈んで伸び上がりながら腰を回す | `LeadUppercut` / `RearUppercut`（頭を下げる `HeadShift.Y` −0.15） | 伸び上がり（脚の伸展）は頭のずれの戻りで出る。先行・引き手が無い | **足す**（同じ 3 つ） |
| PowerLeadBodyHook / RearBodyHook / CrossBody | 沈んだまま腰を回す | `LeadBodyHook` / `RearBodyHook` / `BodyCross` | 同上 | **足す**（同じ 3 つ） |
| SlipLeadCross・SlipRearLeadHook・SlipLeadRearUppercut・SlipRearBodyHook | スリップと同時に打つ（重ね） | 回避しながらの返し（`DefenseMove.Counter*At` < 1、`CounterResponse` slip → 2-3 / 3-2） | 返しは溜めない拳なので先行・引き手・蹴りが無い | **足す**（返しの拳に同じ 3 つが効く） |
| DuckLeadBodyHook・DuckRearUppercut・DuckLeadUppercut | 沈んで、腰の持ち上がりで打つ | duck → 6-3 / 3b-3 | 同上 | **足す**（同上） |
| WeaveLeadHook | ウィービングの抜けでフック | weave → 3-2 / 4-3 | 同上 | **足す**（同上） |
| PullBackCross | 引きながらクロス | sway → 2（プルカウンター） | 同上 | **足す**（同上） |
| 1-2・1-2-3・1-1-2・2-3-2・1-2-3-2・6-3-2・3b-3 ほか | 3〜4 発 | `Combo.All` にある | 2 発目以降の体重 | **足す**（同じ 3 つ） |
| 1-2-upper・1-1-2-hook・1-1-2-upper・hook-cross-hook・1-2-body hook-hook・1-body 2-hook・2-hook-2 body・1-upper-hook-2・upper-upper | 3〜4 発 | 無い | 型が無い | **足す**: `1-2-5`・`1-1-2-3`・`1-1-2-5`・`3-2-3`・`1-2-3b-3`・`1-2b-3`・`2-3-4b`・`1-6-3-2`・`6-5` |
| rhythm（前後・左右のリズム） | 足運びのリズムの上で打つ | `FootworkRhythm`・頭の揺れ（`HeadMovement`） | ラボも既存の動きのまま（ノート §5.6） | 足さない |
| 頭だけのダッキング・スリップ | 首の分割が無いので胴ごと | 本体も頭のずれ（`HeadOffset`）で胴ごと | 同じ | 足さない（体の側の話） |
| 後ろ足のかかとを上げる | ラボにも無い | 本体にも無い（足は踏み替えで向きを逃がす） | — | 足さない（体の側。§5） |

## 3. 足したもの（入力の側だけ。`FighterCommand` で書く）

ボットと意図操作が共有する実行部 `TechniqueExecution` に、溜めの有無で分けない式として:

1. **体を先に（`BotStyle.BodyLead` [s]）**: 拳の目標を `BodyLead × (1 − 溜めの割合)` 秒だけ構えに置き、残りの時間に経路を詰める（技の時間・次の拳までの間は変えない）。その間に脚・引き手・頭が先に動く。溜めた拳は溜めの間に体が先に動いているので減る。
2. **引き手（`BotStyle.Hikite` 0..1）**: 拳を出す間、出していない手をあごを守る構え（後ろの手の構えをその手の側へ写した点）へ寄せる。体が手の目標の差から打つ手の側へ先にひねられ、空いた側のあごも覆う。
3. **溜めの無い拳の後ろ足の蹴り（`BotStyle.PunchDrive` 0..1）**: 打ち出しから 80 ms、脚のバネを前へ放つ（`Step`）。溜めた拳は溜めの割合との大きい方。放てる量は脚のバネの残り（体が決める）。
4. **型**: ラボの 3〜4 発のうち本体に無い 9 本を `Combo.All` に。

どれも値 0 で今までとビット単位で同じ。値は教科書（`champion.json`・`swarmer.json`）に書く（§1.8: 体の使い方は教育で変えてよい技の時刻）。

## 4. 測ったこと

（§4 は測定のあとに書く）

## 5. 残したこと

（§5 は測定のあとに書く）
