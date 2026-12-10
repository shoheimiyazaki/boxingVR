# ラボの武器などのモーションを本体へ（2026-12-10、枝 `claude/lab-weapon-motions`）

ユーザーの言葉:「ラボで作っている武器などのモーションを導入してください。」

**方針（同日、ユーザーの指示「本体のモーションは退避してラボを優先してください」）**: ラボの型を武器ごとに**既定へ置き換える**。本体の今の型は退避（既定で使わない。元は枝 `shelf/game-weapon-forms` = master 9867e377）。
使っていない種での比べ直しは採否の門にしない（測りは記録として残す）。試合が壊れない（技が出る・倒れて動かなくならない）ことだけは確かめる。W9（握り・手首の範囲）もラボに合わせる側で進める（体の変更なので `PhysicsVersion` を上げ、全テスト）。下の §3 の 5・§4 はこの方針で読み替える。

前の流れ（素手の拳・蹴り）は `claude/lab-motions` の `docs/plans/LAB_MOTIONS_PLAN.md`（master に未マージ）。やり方は同じ:
入力の経路（`FighterCommand` の目標の時間変化）で書ける物から足す → ドリルで当たる・崩れないを測る → 使っていない種で比べ直す（勝ちが落ちる物は仕組みだけ入れて既定にしない）→ 寄りの動画・motioncard を自分で見る → コミット。
体の物理（握り・手首の範囲・足運び）に触る物は、案をここに書いて統合役に聞いてから（`PhysicsVersion` が上がる）。

## 0. 出どころ

ラボ `E:/repos/ClaudeProjects/RagdollBalanceVGV` の枝 `claude/agitated-mestorf-c12da2` 14ebe57（2026-12-10、ラボの master に未マージ）。
コードは `games/MiniRing/Locomotion/Walker/Boxing/BoxingMoves.*.cs`・`BoxingPose.cs`・`Weapons.cs`・`WeaponGrip.cs`、記録は `docs/notes/2026-12-09-weapons.md`・`2026-12-10-*.md`。
ラボの体は walker（ホバーの支え・本体の腕とグローブの寸法）。ボクセル・試合・ボットは無い。**コードは写さず、鍵の表（データ）と式を本体の型（`Motion/`）へ移す**（ラボの CLAUDE.md §4: `Fighter` を使う層へはコードを写さない）。

## 1. 棚卸し（ラボにあって本体に無い・違う物）

| # | ラボの動き | 本体の今 | 種類 | 見込み |
|---|---|---|---|---|
| W1 | **流れる経路**（`BoxingTrack.Flow`: 鍵を止まらずに通る 3 次エルミート、端だけ止まる）と**部位ごとの時間差**（脚 → 腰 → 胴 → 手の別々の鍵） | `SwordForms.FromKeys` は鍵ごとに速さ 0（smoothstep）。手・胴・踏み込みが同じ鍵の時刻 | 経路（型の作り方） | 全武器の振りが大きく・速く見える土台。ラボで握りの道のり 1.0 → 2.2 m・握りの最高 6.3 → 7.0 m/s・切先 21.8 m/s |
| W2 | 刀の斬り 9（面・袈裟・逆袈裟・胴・逆胴・小手・突き・燕返し・切り返し）とつないだコンビネーション 8（面 → 突き、袈裟 → 逆袈裟 → 面…） | 刀の型 7 ＋ 追加 4（`SwordForms.Katana`・`.Additional`）。コンビネーションは型の連続でなく技ごと | 経路 | 刀のキャラ（jin など）。W1 の上に載せる |
| W3 | 刀の防御 7・防御からの反撃 8（受け → 刃が落ちたら受けを解いて返す） | 受けは読みから計算（`WeaponDefense.Parry`）、反撃は `CounterOpening` | 経路（守りの返しの型） | 剣士どうしの攻防。受けた後の返しを型にする |
| W4 | ロングソードの差（柄頭の重り・短い振り抜き・同時の返し）・剣と盾・こん棒が同じ技の表を倍率で回す | ロングソードはリヒテナウアーの型、剣と盾は `SwordShieldForms`、こん棒は `ClubBot`（型でない） | 経路 | こん棒を型で動かす口が要る |
| W5 | 片手の刀・片手のロングソード（空いた手を腰へ） | 片手は `IronSword` だけ | 経路（＋武器の持ち方） | 新しい持ち方。キャラの教育で使う |
| W6 | こん棒の片手 ↔ 両手の持ち替え（試合中）・両手のこん棒の技・バットの振り | `Bat` の型（`BatForms`）。持ち替えは無い | 経路（`LetGo`/握り直し） | 持ち替えは握りの物理に触るか確かめてから |
| W7 | 倒れた相手への武器の攻め（振り下ろし・斜め・低い薙ぎ・突き下ろし・コンビネーション・十字） | 退避中の枝 `shelf/ground-weapon-finish` | 経路 | 退避の文書（`GROUND_WEAPON_FINISH_SHELVED.md`）と合わせて再開 |
| W8 | 空手の急所の技 6（逆突き・貫手・手刀・鉄槌・金的蹴り・関節蹴り） | `HandShape` に貫手・手刀はある。karate.json の技の表 | 経路 | 空手のキャラ。打つ面の形は本体にある |
| W9 | 刀の握り（拳頭が刃の向き・柄を上から）と手首の範囲（45° の円錐）→ 拳を臍の下まで下ろす | 本体の握り・手首の筋肉（`HandCommand.Orientation`） | **体** | 統合役に聞いてから（`PhysicsVersion`） |
| — | 回避のコンビネーション・蹴り（フックキック・二連・前蹴りの押し） | `LAB_MOTIONS_PLAN.md` の #4〜#7 | 経路 | 前の流れのまま |

順番: **W1 → W2**（この枝の第 1 段）→ W3 → W4 → W5 → W8 → W6 → W7。W9 は案だけ書いて聞く。

## 2. 写し方（ラボの鍵 → 本体の型）

ラボの「構えの枠」: 原点 = 上半身の質点、向き = 胸の剛体からねじれの指令だけを戻した枠（腰の回り `Hip` と前傾は含む）、+X = 左（前の手の側、オーソドックス）、+Y = 上、+Z = 前、単位 m。肩は質点から (±0.20, +0.07, 0)。
本体の体フレーム（`HandCommand.TargetLocal`）: 原点 = 肩の中心、向き = ヨーだけ（+X = 左）、単位 m。型（`SwordKey`・`MotionFrame`）は腕の長さ = 1。

| ラボ | 本体の `MotionFrame` | 式 |
|---|---|---|
| 握り（後ろの手 = 右）`Fist` | `Right` | 枠のヨー `Hip` で回してから、肩の中心へ寄せ（−0.07 m 上）、腕の長さで割る: `RotY(Hip)·(Fist − (0, 0.07, 0)) / L`。前傾の回りは近似で無視してよいか測る（前傾 0.45 rad の面の振り下ろしで拳がどれだけずれるか） |
| 軸 `Axis`（柄 → 先） | `Blade` | `RotY(Hip)·normalize(Axis)` |
| 刃の向き `Side`（`Planar` で斬りの面の法線 × 軸） | `Edge` | 同じ回し。`FollowCut` の自動でなく、鍵の刃の向きを使う（ラボで自動の向きの返りが切先を 19 cm 横へずらした） |
| 前の手（左） | `Left` | 両手持ちは本体の握りの間隔（`KatanaSpacing`）で `Right − Blade·spacing`（ラボの 0.17 m と本体の柄 0.2436 m は武器の形の違い。本体の値を使う） |
| `Twist`（胸 − 腰）と `Hip`（腰 − 進む向き） | `Twist`（胸 − 腰、正 = 右肩が前。符号はラボと同じ） | 本体は腰が顔の向きに付く。`Twist = Hip + Twist` で胸の向きを合わせるのが第 1 案。腰の回り（脚のバネ）が物理として乗らない分は記録する（DEBT「腰の回りが拳に乗らない」と同じ所） |
| `LeanForward` [rad]・`Drop` [m] | `Head`（頭のずれ: 前 = 前傾、下 = 沈む） | `Head = (0, −Drop, h·sin Lean) / L`（h = 肩から頭までの高さ。`Head` の Z が前傾の量になる向きを本体の既存の型で確かめる） |
| `ShiftForward` [m]（重心の寄せ） | `Velocity`（踏み込みの速さ、腕の長さ / s） | 寄せの時間微分 / L。前へ 0.15 m 寄せる鍵は小さい踏み込みになる |
| 部位ごとの鍵（手・胴・腰・脚の別の時刻） | 1 フレームずつ別々に引く | 新しい組み立て（下）が部位ごとにラボと同じエルミートで引き、同じフレームへ書く |
| サウスポー | `Mirror` | 本体の型は右利き。サウスポーの扱いは本体の既存の型と同じ（今の剣士の持ち方） |

**組み立て**: `games/MiniRing/Motion/FlowForms.cs`（新規）に、部位ごとの鍵の列（手: 時刻・握り・軸・刃の向き / 胴: 時刻・前傾・ねじれ / 腰: 時刻・回り / 脚: 時刻・沈み・寄せ）を、ラボと同じ「端だけ止まる 3 次エルミート」で 60 フレーム / s に引いて `SwordMotion` を作る。
`SwordForms.FromKeys`（鍵ごとに止まる）は変えない（既存の型はビット単位で同じ）。刀の新しい型の表は `SwordForms.KatanaFlow()`（ラボの鍵の表を本体の単位で写したデータ。値の横に出どころ `lab 14ebe57 BoxingMoves.Katana.cs` と写し方）。

**選び方**: 新しい型は教科書の値で選ぶ（`WeaponStyle` の型の集合を選ぶ値、既定は今の型）。比べ直しで勝ちが落ちなければ katana.json の既定を新しい型へ。§1.8: 型の経路は教育で変えてよい側（入力）。

## 3. 第 1 段（W1 + W2）の完了の条件

1. `FlowForms` と刀の流れる型（斬り 9 ＋ つないだ 8）が本体にあり、既存の型・既定の試合は変わらない（`ReplayTests`・`FixedSimulationTests` が通る。`LogicVersion` は既定を変えるまで上げない）。
2. 測り（本体の体で、同じ相手・同じ種）: 面・袈裟・胴で、今の型と流れる型の、切先の最高の速さ・握りの道のり・握りの最高の速さ・武器の運動量（motioncard / `StrikeDrill`）。流れる型が握りの道のりと運動量で上回ること（ラボ: 握りの道のり 2 倍）。物打ちの届き（`StrikeDrill.ReachOf`）が `MinReach` 以上で、自分の体を切らない（`SelfClearance`）。
3. テスト: エルミートが端で止まり途中の鍵を止まらずに通る・写し方の式（軸の回し・腕の長さで割る）・流れる面が今の面より握りの道のりが長い。
4. 目で見る: motioncard の並べ比べ（今の型 / 流れる型、面・袈裟）と、刀どうしの試合の動画のコマ。振りが「前腕と手首だけ」に見えないこと。
5. 比べ直し: 刀のキャラ（流れる型の教科書）対 今の教科書を、使っていない種 2 つで。下がらなければ既定へ、下がれば仕組みだけ残す。結果は `docs/arena/confirm.jsonl` と §5 の記録。

## 4. 統合役に聞く物

- W9（握り・手首の範囲）: 本体の握りの向き（`Weapon` の握りの軸と拳の向き）と手首の筋肉の範囲を変える。`PhysicsVersion` が上がり、全武器の試合が変わる。
- W6 の持ち替え: 握り直しが今の `LetGo`・握りの物理で書けるか（書けなければ体の変更）。

## 5. 記録

（1 つ入れるごとに: 仮説 → 測った結果 → 採否。生の記録は `docs/arena/labweapons/`）

### 第 1 段（W1 + W2）の記録（2026-12-10）

**方針の変更（ユーザーの指示「本体のモーションは退避してラボを優先」）**: 刀の既定の型をラボから写した流れる型にした（比べ直しの門は無し）。`FormSwordsman.Forms(Katana)` / `Guard(Katana)` が流れる型（斬り 9 + つないだ 8、名前は `flow-…`）と、ラボの `KatanaGuard` を写した中段 `SwordForms.KatanaFlowGuard` を返す。`LogicVersion` 83（仮）。旧型（`SwordForms.Katana`・`KatanaAdditional`）は `FormSwordsman.LegacyKatanaForms` へ退避（既定で使わない）。

**作ったもの**: `Motion/FlowForms.cs`（エルミート・Planar/LocalPlanar/Stretch・Join 相当の `Build`・写し方 `ToFrame`）、`Motion/SwordForms.KatanaFlow.cs`（ラボ 14ebe57 `BoxingMoves.Katana.cs` の鍵の表をラボの値のまま）、`tests/.../FlowFormsTests.cs`、測りの Probe `FlowFormsMeasureProbe`。

**写し方で決めたこと**
- 鍵はラボの値のままで持ち、フレームごとに `R = RotY(Hip) · RotX(前傾 − 構えの前傾 0.04)` を掛けて `(Fist − (0, 0.07, 0)) / 0.581` へ。**前傾の回りは入れた**: 面の斬りの接触（前傾 0.45 rad、拳 (−0.04, 0.08, 0.52) m）で、入れないと拳が 0.23 m 高く出る（目標が顔の高さまで上がる）ので無視できない。`FlowForms.Build(..., leanTilt: false)` で外せる（テストが差を確かめる）。
- `Twist = Hip + ねじれ − 構えの胸の向き (−0.25)`: 本体の構えはねじれ 0 なので、ラボの構えの胸の向きを基準に引いた（計画の第 1 案 `Hip + Twist` は構えで −0.25 の段差が出る）。本体は腰が顔に付くので、腰の回りは物理としては乗らない（胸のねじれの指令で代用。DEBT「腰の回りが拳に乗らない」と同じ所）。
- `Head = (0, −沈み/L, 胴の長さ/L · tan(前傾 − 0.04))`: `Fighter` は前傾 = atan2(頭のずれ, 胴の長さ) なので、`h·sin` でなくこの式。胴の長さ（頭 − 骨盤）/ 腕の長さ = 1.095（基準の体で測り、テストが確かめる）。
- `Velocity = d(寄せ × 0.25)/dt / L`（ラボの `PowerShiftScale` 0.25 込み）。ラボの寄せは小さく（最大 0.0375 m）、本体の型の `Step`（0.93 m/s）よりずっと弱い。
- 腕の長さ 0.581 m は `FlowForms.BaseArmReach`（`KatanaSpacing` などと同じ割り算の値。`FlowFormsTests` が基準の体の `ArmReach` と一致を確かめる）。
- 構え（始め・終わり）はラボの構えを写した中段。型の最初のフレームの `Velocity` は微分が付くので、`Guard` は型のフレームでなく純粋な構えを返す。

**測り**（本体の体・同じ相手（構えて立つ青）・種 1。`docs/arena/labweapons/katana_flow.tsv`、全 17 型は `katana_flow_all.tsv`。旧型は面 = shomen・袈裟 = kesa・胴 = nuki-do）

| 型 | 目標の切先 最高 m/s | 目標の握り 道のり m | 実際の切先 最高 m/s | 実際の握り 道のり m | 実際の握り 最高 m/s | 武器の運動量 最高 kg·m/s | 斬ったセル | 自分を斬った |
|---|---|---|---|---|---|---|---|---|
| shomen（旧）| 7.5 | 1.43 | 7.6 | 2.00 | 2.7 | 4.0 | 2 | 0 |
| flow-men | 32.3 | 2.22 | 23.8 | 3.30 | 21.8 | 11.9 | 170 | 0 |
| kesa（旧）| 18.1 | 1.58 | 27.3 | 3.93 | 26.8 | 8.7 | 129 | 0 |
| flow-kesa | 37.1 | 2.65 | 18.4 | 2.85 | 7.6 | 11.5 | 21 | 0 |
| nuki-do（旧）| 12.6 | 1.78 | 12.7 | 2.34 | 4.6 | 7.2 | 20 | 0 |
| flow-do | 24.7 | 2.09 | 21.3 | 2.64 | 21.1 | 7.9 | 213 | 0 |

- 目標の経路は 3 つとも、流れる型が切先の速さ（2〜4 倍）・握りの道のり（1.2〜1.7 倍）・握りの最高の速さで上回る。武器の運動量（実際）は面 3 倍・胴 1.1 倍・袈裟 1.3 倍。
- 袈裟だけは、実際の握りの道のり・最高の速さが旧型を下回る（旧型の袈裟は実際の握りが 26.8 m/s で出る。体の遅れ・打ち合いの当たり方で数字が荒れる）。1 回・1 種の測りなので過信しない（比べ直しは次の段）。
- 物打ちの届き（`StrikeDrill.ReachOf`）: 17 型中 15 型が `MinReach` 0.93 m 以上（0.975〜1.093 m）。**flow-gyaku-do・flow-do-gyaku-do は 0.630 m で `MinReach` 未満 = 試合の技の集まりに入らない**（`Techniques` が除く）。
- 自分の体: ドリルで自分を斬ったのは `flow-kesa-gyaku-kesa-men` の 119 セルだけ（ほか 16 型は 0）。目標の刃の線と体の箱（`SelfClearance.Nearest`）の最小の距離が負の型: `flow-kesa-gyaku-kesa`（−0.003）・`flow-tsuki-gyaku-kesa`（−0.047）。教科書の `Clearance` は null（技のまま）なので、剣士の自傷対策（`Clearance`）の調整が次の課題。
- 切先の最高の速さは振りかぶりでなく斬りの所（面: 振りかぶり 13.6 m/s、斬り 27.7 m/s）。

**刀どうしの短い試合 1 本**（`FlowFormsTests.TwoKatanaFightersWithTheFlowForms_...`、種 3、30 秒）: 技が出て 5685 セルが削れ、どちらも死なず、最後の 15 秒も赤が 12 m 動いている（止まらない）。

**退避したものと影響**（旧型を既定から外した範囲）: 刀の内側の技（柄頭打ち・前蹴り・押し斬り・引き胴・片手突き）はラボの型に無いので、刀の剣士は内側の技を出さない（`InnerMinReach` の値は残るが対象が無い）。`SwordFormSkills.json`（旧型の狙いの命中割合）は流れる型の名前に無いので `Skill` は null（狙う部位で技を選ぶ処理は命中割合 0 扱い）。（第 2 段で `aimlab --forms yes --quick yes` を撮り直し、5 武器の流れる型 84 の命中割合を足した。下の記録）jin の `weaponBot.Forms`（旧型 shomen・harai-men の教育）は外した（記録 `record` は残す）。


### 第 2 段（W4: ロングソード・片手剣と盾・こん棒・バット）の記録（2026-12-10）

**仮説**: ラボと同じく、刀の技の表（`KatanaFlowCuts`）を武器ごとの倍率（ラボ `WeaponSpec`: Tempo・FollowThrough・BodyDrive、切り返しは刀だけ）で回せば、どの武器も流れる振り（握りの道のりが長く、武器の運動量が大きい）になる。ラボの武器の寸法は本体と違う（ラボのロングソード 1.25 m・片手剣 0.95 m・こん棒 0.85 m。本体のこん棒・バットは 0.59 m）ので、届きは本体で測り直す。

**作ったもの**: `Motion/SwordForms.LabWeapons.cs`（武器ごとの倍率の表 `LabBladeSpec` とラボの値の出どころ、`BladeFlow` = ラボ `BladePlans` の Stretch・Follow・Drive・つなぎの間 × Tempo、ラボの構え `ShieldGuard`・`ClubGuard` の前の手、ラボ `BuildBatBook` の鍵の表）。`FlowForms` に片手の武器の前の手（`LeadGuard`・`Cut.Lead`・`ToFrame` の lead: 握りと同じ回しで写す、盾は表の向き `LeftFacing`）・`Follow`・`Drive` を足した。刀の `KatanaFlow` も同じ `BladeFlow`（倍率が全部 1 = 前と同じ鍵・同じ時刻。`katana_flow.tsv` を撮り直して同じ値）。

| 武器 | ラボの値 | 本体の既定の型 | 構え | 退避した型 |
|---|---|---|---|---|
| ロングソード | Tempo 1.45・振り抜き 0.6 | 斬り 8 + つないだ 8（`SwordForms.LongswordFlow`） | 刀の中段（握りの間隔は本体のロングソード 0.2919） | `FormSwordsman.LegacyLongswordForms`（リヒテナウアーの 14）・`LegacyLongswordGuard` |
| 片手剣と盾 | Tempo 1.3 | 斬り 8 + つないだ 8（右手だけ、盾は構えのまま。`SwordShieldFlow`） | 剣は刀の中段、盾は顔の前 (0.12, 0.05, 0.28) m・表は前 | `LegacySwordShieldForms`（tsuki・kiri-oroshi・yoko-barai） |
| こん棒 | Tempo 1.5 | 斬り 8 + つないだ 8（右手だけ、左の拳は腹の前。`ClubFlow`） | こん棒は刀の中段、拳は (0.14, −0.10, 0.18) m | ボットごと `ClubBot`（試合では使わない。ドリル・研究の道具は使い続ける） |
| バット（= ラボの両手のこん棒） | Tempo 1.25・体の倍率 1.3 | 斬り 8 + つないだ 8 + バットの振り 3（`flow-bat-swing`・`-high`・`-combo`。`BatFlow`） | 刀の中段（握りの間隔は本体のバット 0.136） | `LegacyBatForms`（手作りの 14） |

こん棒は `FormSwordsman.HasForms` に入れ（片手。`Handles` は両手の組のまま）、試合のボット（`BoxingGame.WeaponBot`）を `ClubBot` から型の剣士（片手剣と同じ口、左手の物の見える大きさを守りの広さに）へ替えた。`StrikeDrill` もこん棒を片手で持たせる。VR の稽古（`SwordTraining.FormsWeapon`）はバットの型を借りるのをやめ、こん棒の型を使う（DEBT「VR の稽古のこんぼう」(1) を解消）。

**入れなかったもの**: ラボの盾の技（盾を上げる・盾で押し出す、盾 → 袈裟 / 突きのつなぎ）。盾を上げるのは守りで（本体は `WeaponDefense` の `Cover` が盾を来る線へ出す）、押し出しの間合いは物打ちの届き（`MotionAim` は武器の打つ端だけを見る）で決まってしまうので、盾の押し出しの間合いを測る口が無いと剣の間合いで盾を出すだけになる。ラボの盾の経路は止まる鍵（流れでない）でもある。片手の刀・ロングソード（W5）と試合中の持ち替え（W6）・防御と反撃（W3）・倒れた相手への技（W7）は次の段。

**測り**（本体の体・同じ相手（構えて立つ青）・種 1、`FlowFormsMeasureProbe.MeasureWeaponLegacyVersusFlow`。生の表 `docs/arena/labweapons/<weapon>_flow.tsv`。列は刀と同じ + 自分の武器が自分の体を削ったセル `selfCut`（`selfCells` は自分の体の減りの全部で、相手との接触も入る）。中央値）:

| 武器 | 組 | 目標の切先 最高 m/s | 目標の握り 道のり m | 実際の握り 道のり m | 武器の運動量 最高 kg·m/s | 斬った / 潰したセル | 物打ちの届き m | `MinReach` 0.93 未満 |
|---|---|---|---|---|---|---|---|---|
| ロングソード | 旧 14 | 6.9 | 1.11 | 2.92 | 7.1 | 5 | 0.41〜1.57 | 4（zwerchhau・knaufschlag・schnitt・tritt） |
| ロングソード | 流れ 16 | 20.6 | 2.89 | 5.50 | 14.3 | 115 | 0.79〜1.24 | 3: flow-do 0.846・flow-gyaku-do 0.786・flow-do-gyaku-do 0.883（`InnerMinReach` 0.2817 で内側の技） |
| 片手剣と盾 | 旧 3 | 5.6 | 0.92 | 2.94 | 5.7 | 305 | 1.20〜1.47 | 0 |
| 片手剣と盾 | 流れ 16 | 22.1 | 2.90 | 4.35 | 11.2 | 77 | 0.81〜1.21 | 3（剣と盾の `MinReach` は 0.5634 なので全部が技） |
| こん棒 | 流れ 16（旧は ClubBot） | 13.3 | 2.91 | 3.94 | 8.8 | 381 | 0.62〜0.96 | 9: kesa・gyaku-kesa・do・gyaku-do・kote・tsuki・kesa-gyaku-kesa・do-gyaku-do・tsuki-gyaku-kesa（`InnerMinReach` を足して内側の技） |
| バット | 旧 14 | 4.6 | 1.23 | 3.23 | 3.7 | 77 | 0.53〜1.23 | 2（butt・front-kick） |
| バット | 流れ 19 | 14.5 | 2.99 | 4.36 | 7.8 | 518 | 0.55〜0.90 | **19 全部**（本体のバット 0.59 m がラボの両手のこん棒 0.85 m より短い。`InnerMinReach` 0.2817 で全部を計画の候補に残した） |

- 流れる型は 4 武器とも、目標の切先の速さ（3〜4 倍）・目標の握りの道のり（2.4〜3.2 倍）・武器の運動量（実際、1.6〜2.1 倍）で旧型を上回る（刀と同じ傾向）。片手剣のドリルの削れだけは旧型より少ない（中央値 77 対 305: 旧型は踏み込みが大きく刃が深く入る）。
- 自分の武器が自分の体を削った型（ラボで直してから取り込み直す一覧）: ロングソード flow-gyaku-do 291・flow-do-gyaku-do 79・flow-gyaku-kesa 59・flow-kesa-gyaku-kesa-men 37・flow-do 23・flow-tsuki-gyaku-kesa 18・flow-tsubame 14・flow-kesa 13・flow-kesa-gyaku-kesa 11・flow-men-do 7・flow-men-do-tsuki 7・flow-men-tsuki 1（旧型も unterhau 107・stich-low 117・knaufschlag 63・schnitt 66）。片手剣 flow-gyaku-do 158・flow-gyaku-kesa 41・flow-kesa-gyaku-kesa-men 40・flow-do 30・flow-kesa-gyaku-kesa 16・flow-kesa 11・flow-do-gyaku-do 7・flow-tsubame 5（旧型は 0）。こん棒・バットは 0（鈍器は削り取らない。旧型も 0）。目標の刃が体の箱に入る型（`targetMinClear` < 0）は刀と同じ flow-kesa-gyaku-kesa・flow-tsuki-gyaku-kesa（全武器）。刀と同じく、自傷の型は外さず記録だけ（教科書の `Clearance` は null）。
- 刀の記録の訂正: 第 1 段で刀の flow-gyaku-do・flow-do-gyaku-do（0.630 m）は「技の集まりに入らない」「刀の剣士は内側の技を出さない」と書いたが、katana.json の `InnerMinReach` 0.2817 で内側の技として入っている（計画の候補には入らず、近いときだけ選ばれる）。

**採否**: 方針どおり既定へ（比べ直しの門は無し）。`LogicVersion` 84（仮）。教科書: `longsword.json` の技の重み（旧型の名前）を空に、`bat.json`・`club.json` に `InnerMinReach` 0.2817。教育: konrad（ロングソード）の `weaponBot.Forms`（旧 oberhau の差分）・edgar（片手剣と盾）の `Forms`（旧 kiri-oroshi の差分）を外した（記録 `record` は残す。`AutoAim`・`Ground` は残る）。sean（こん棒）の教育は `Ground` だけで旧型の名前は無い。

**狙いの命中割合**（`SwordFormSkills.json`）: `... aimlab --forms yes --quick yes --library-out media_tmp/labweapons/aimlab_flow_library.json --out docs/arena/labweapons/aimlab_flow.md`（7.8 分）の技ごとの `Skill`（部位ごとの 5 回の狙いの命中割合）を、旧型の鍵はそのまま残して `<武器>/flow-…` で足した（刀 17・ロングソード 16・剣と盾 16・こん棒 16・バット 19 = 84）。部位ごとの合計: 刀 頭 8.2・腿 5.2、ロングソード 頭 2.6・腿 6.6、剣と盾 頭 1.6・腿 6.4、こん棒 頭 9.8・上腕 7.0、バット 頭 9.6・前腕 5.2・脛 0。変換は aimlab の出力の形（`Techniques[].Skill`、`Weapon` は列挙の番号）をそのまま写すだけ（道具は無く、一度きりの写し）。

**短い試合**（`FlowFormsTests.TwoFightersWithTheWeaponsFlowForms_…`、slow、種 3・30 秒、試合の口 `BoxingGame.WeaponBot` を通す）: 4 武器とも流れる型の技が出て当たる（ロングソード kote-men・tsuki-gyaku-kesa・kesa-gyaku-kesa-men、削れ 1779 / 剣と盾 men-do-tsuki・tsuki-gyaku-kesa・men-do・kote、965 / こん棒 men-do・men-do-tsuki・men-tsuki、4002 / バット men-tsuki・bat-swing・men-do・kote・do・gyaku-do、2987）。剣と盾では赤が倒れて意識 1.0・張り 0.98・脚は付いたまま最後の 15 秒起き上がらない（盾を持った体の起き上がりの問題の疑い。試すべき所として残す）。

**動画**（`video --red-char <c> --blue-char <c> --seconds 20 --seed 3`、バットは `--red champion --blue champion --red-weapon bat --blue-weapon bat`。`media_tmp/labweapons/<weapon>_flow_bout.mp4` と `.sheet.png`、git の外）: ロングソード（konrad どうし）は振りかぶりの面・刃の打ち合いの後 8 秒で赤が倒れて丸まったまま 9 まで数えられ引き分け。剣と盾（edgar どうし）は盾を前に剣を頭上へ振りかぶる面・刃の交差があり、15 秒で赤が倒れて起き上がらず青の勝ち。こん棒（sean どうし）は両者が頭上へ振りかぶる面が見え、8 秒で青が倒れ、赤も片膝をついた時間が長い。バット（カツミどうし）は倒れず、近い間合いでの押し合い・頭上へ振りかぶる面・胸の前で横にしたバットの組み合いが多い（バットの型は全部が内側の技なので、離れて振る場面が少ない）。

### 第 3 段（ラボ 4b90eaa・7fc752f: 刀の片刃・届き・自傷の道・近間の 5 技）の記録（2026-12-11）

**出どころ**: ラボ `lab/weapon-forms` の 2 つのコミット（ユーザーがラボで確かめた刀の分）。記録はラボの `docs/notes/2026-12-11-single-edge-and-reach.md`・`2026-12-11-katana-close.md`。ラボの作業ツリーの未コミットのロングソードは入れない。`LogicVersion` 85（仮）。

**写したもの**（データと式だけ。コードは写さない）
- `FlowForms.Build(..., singleEdge)`: 片刃はつなぐとき刃の向きの符号を返さず、前の斬りの止めの鍵を `FlowForms.HalfTurn`（前と次の刃の向きの半分、ほぼ逆向きなら動く向きへ 90°）にする。両刃・鈍器は前のとおり。`LabBladeSpec.SingleEdge` は刀だけ。
- `FlowForms.Arcs`（弧ごとの `Planar`、境の鍵は `HalfTurn`）: 燕返し（下り / 戻り）と切り返し（3 つの弧）。前の `LocalPlanar` は消した。
- 刀の技の表の鍵: 胴・逆胴の当たりの鍵を前へ、逆袈裟の振りかぶりの 3 鍵を左・上へ、燕返しの下りの底、切り返しの中の鍵と全体の 1.25 倍。この表はロングソード・片手剣と盾・こん棒・バットも倍率で回すので、4 武器の型も変わる（ラボも同じ）。
- 近間の 5 技（刀だけ、`SwordForms.KatanaClose.cs`）: `flow-tsuka-ate`・`flow-oshi-giri`・`flow-hiki-do`（ラボ `KatanaHikiGiriDo`、名前は本体の旧型）・`flow-mae-geri`・`flow-katate-tsuki`。katana.json の `InnerMinReach` 0.2817 で内側の技に入る（届き: 柄当て 0.72・押し斬り 0.91・引き胴 0.86・前蹴り 0.53 m。片手突きは 1.20 m で普通の技）。
- `SwordMotion.Strikes`（的を通る時刻）: 刃の向きのテストと測りが使う。

**ラボと違えた所**（DEBT「刀の流れる型の写し」(3)）
- 片手突き: ラボは前の手を放して腰へ引き、後で握り直す（`OffHandFree`）。本体の AI の握りは放した手を握り直せない（握り直しは滑る握りの武器だけ）ので、両手のまま同じ経路。体の変更が要るので入れない。
- 前蹴り: 足はラボの専用の経路（`KickPaths.Through`）でなく本体の前蹴り（`KickSpec.Of(Front)`、退避した型 mae-geri と同じ口。型の長さ = 蹴りの長さ 1.594 s）で、腕と刀（額の前に立てる）の経路だけラボの鍵を蹴りの長さへ伸ばした。
- 柄当て・押し斬り・引き胴の間合いは物打ちの届き（本体の口）で決まる。ラボは技ごとに的を寄せる（`CloseAimOf`）。

**測り**（本体の体・構えて立つ青・種 1。`docs/arena/labweapons/katana_flow_v2.tsv`、前は `katana_flow_all.tsv`。列に `selfCut`（自分の刀が自分の体を削ったセル）・`targetEdgeMin`/`targetSpine`（目標の経路の当たりの時刻の刃の向きの最小と峰が先の数）・体が追った振りの刃の向き（`entries`: 6 m/s 以上で相手を削り始めた入り、`spineEntries`・`entryEdgeMin`）を足した）

| 型 | 物打ちの届き m（前 → 今） | 目標の刃と体の箱の最小 m | ドリルの自分の体の減り（selfCells） | 目標の経路の刃の向き（2 本目） | 武器の運動量 kg·m/s |
|---|---|---|---|---|---|
| flow-gyaku-do | 0.630 → 1.005 | 0.466 → 0.466 | 0 → 0 | — | 11.0 → 10.3 |
| flow-do-gyaku-do | 0.630 → 1.004 | 0.458 → 0.458 | 0 → 0 | −1 → +1.00 | 9.8 → 10.8 |
| flow-do | 0.985 → 1.001 | 0.548 | 0 → 0 | — | 7.9 → 10.8 |
| flow-gyaku-kesa | 1.014 | 0.016 → 0.206 | 0 → 0 | — | 12.2 → 12.4 |
| flow-kesa-gyaku-kesa | 1.011 | −0.003 → 0.189 | 0 → 0 | −1 → +0.99 | 13.1 → 13.0 |
| flow-kesa-gyaku-kesa-men | 1.087 | 0.012 → 0.190 | **119 → 50**（自分の刀の削り 6） | −1 → +0.99 / +1.00 | 13.5 → 13.5 |
| flow-tsuki-gyaku-kesa | 1.012 | −0.047 → 0.157 | 0 → 0 | −1 → +0.99 | 14.7 → 9.1 |
| flow-tsubame | 1.092 → 1.095 | 0.196 → 0.268 | 0 → 0 | −1 → +1.00 | 12.0 → 12.6 |
| flow-kirikaeshi | 1.000 → 1.014 | 0.314 | 0 → 0 | +0.64 / +0.59 / +1.00 | 11.4 → 13.7 |
| flow-men-do・men-do-tsuki | 1.09 | 0.23 | 0 → 0 | −1 → +1.00（胴） | 同じ |

- 目標の経路の刃の向き: 全 22 型・36 の当たりのうち、軸を横切る斬りの全部で刃が先（最小 +0.58、切り返しの 1 本目）。前（レビューの測り）は単独の斬り +1、つないだ型の 2 本目と燕返しの戻り −1。
- 自分の体: 目標の刃が体の箱に入る型 2 → 0（最小 +0.057 m、柄当て）。ドリルで自分の体が減った型は袈裟 → 逆袈裟 → 面だけ（119 → 50 セル、うち自分の刀の削り 6）。
- 体が追った振りの刃の向き（6 m/s 以上の入り）: 峰から入ったのは袈裟 → 逆袈裟（1 / 1）と小手 → 面（2 / 2）だけ。小手 → 面は、小手が当たった後の面への振りかぶりで刃が相手の前腕を峰から斬り上げる（ドリルの相手が近い。`FlowFormsMeasureProbe.PrintEdgeTrack`）。面そのものの当たりは +0.99。胴 → 逆胴・面 → 胴・面 → 胴 → 突きの 2 本目は刃から入った。前の作りの体の振りは測っていない（列が無かった）。
- 近間の 5 技（ドリル）: 柄当て 161 セル（胸）・押し斬り 23・引き胴 71・前蹴り 189（胸）・片手突き 9（腹）。自分を斬らない。

**刀以外の 4 武器**（同じ表の直しが効く。`<weapon>_flow_v2.tsv`、流れる型だけ測り直した）

| 武器 | 物打ちの届きが 0.93 m 未満の型 | 目標の刃が体の箱に入る型 | ドリルの自傷（selfCut の合計） |
|---|---|---|---|
| ロングソード | 3 → 0（胴 0.85 → 1.15・逆胴 0.79 → 1.15・胴 → 逆胴 0.88 → 1.15） | 2 → 0 | 560 → 583（逆胴 291 → 117、逆袈裟 59 → 224、袈裟 → 逆袈裟 → 面 37 → 85、燕返し 14 → 0） |
| 片手剣と盾 | 3 → 0 | 2 → 0 | 308 → 386（逆胴 158 → 2、胴 30 → 155、胴 → 逆胴 7 → 156、袈裟 → 逆袈裟 → 面 40 → 1） |
| こん棒 | 9 → 9（逆胴 0.68 → 0.87 など。本体のこん棒が短い） | 2 → 0 | 0 → 0 |
| バット | 19 → 19 | 1 → 0 | 0 → 1 |

- 目標の経路は 4 武器とも直ったが、ドリルの自傷の合計は減らない（型ごとに入れ替わる）。体が追った振りの遅れ・ふくらみが目標の余裕を越える（長く重い武器ほど）。ラボの物理の体でもロングソード・片手の長剣は 1〜3 cm のかすりが残る（ラボの記録）。ラボで武器ごとの鍵の表を作るまで記録だけ（DEBT「刀以外の武器の流れる型」(5)）。

**狙いの命中割合**: `... aimlab --forms yes --quick yes --only <流れる型の名前 25> --library-out media_tmp/labweapons/aimlab_flow_v2_library.json --tuning-out media_tmp/labweapons/aim_tuning_v2.json --out docs/arena/labweapons/aimlab_flow_v2.md`（7.1 分、5 武器の流れる型 89）を `SwordFormSkills.json` へ写した（84 を差し替え、刀の近間の 5 を足した）。鍵の変わらない型の値も少し変わる（同じ口でも 5 回の狙いの結果が前の回と同じにならない）。

**動画**（`video --red-char jin --blue-char jin --seconds 40 --camera-scale 0.8 --seed 4`、`media_tmp/labweapons/katana_flow_v2_bout.mp4`・`.sheet.png`・`katana_flow_v2_close.png`（18〜27 s）、git の外）: 前（`katana_flow_bout`）は青が 4 秒で倒れて 9 まで数えられ引き分け。今は 3 秒で青が倒れて起き上がり、18〜27 s に胸の付く近さの打ち合い、青が刀を落として拳で戦い、最後に青が倒れて赤の勝ち。**胸が付く近さの大きな振りかぶりは残っている**（19.9 s に両者が頭上へ振りかぶる）。`maailab --chars jin,jin --bouts 3 --seconds 40 --seed 4`（`media_tmp/labweapons/maai_jin_v2.csv`）で、近間の技が出たのは 3 試合で押し斬り 1 回（胸と胸 0.88 m、当たらず）だけ。ほかの刀の技は全部 1.02〜1.17 m で出し始めていて、振りかぶりの間に体が寄って胸が付く。近間の技を選ぶのは出し始めの間合いが近いときだけなので、ボットの間合いの選び（`CloseWindow`・計画の候補）を変えないと近間の技はほとんど出ない（この段では判断を変えていない）。2 本目の斬りの刃の向きは動画のコマでは見分けられない（上のドリルの測りで見た）。
**近間の技の寄り**（`motioncard --scene sword --form flow-<技>`、`media_tmp/labweapons/motion/*.card.png`）: 柄当ては刀を立てて手元を顔の前へ寄せて前へ押し出す（ラボの記録のとおり柄頭は手のすぐ下）。前蹴りは刀を頭上へ立てたまま右足で蹴り、相手の膝・脚に当たった（ラボは腹）。motioncard の相手の間合いでは柄当て・押し斬り・引き胴・片手突きは当たらない（間合いが近間の技に合っていない。ドリルの間合い（物打ちの届き）では当たる）。
