# 体の組織の状態（骨粗鬆症・心不全・鍛えた心臓…）（2026-12-09、枝 `claude/body-condition`）

ユーザーの指定（整理のセッションから）:「材料の物性、ボクセルあたりの力や肺活量や心機能は係数をファイターごとに調整できる値として作ってください。骨粗鬆症、心不全みたいなデバフ、またはバフとして使えるベースとしてください。レイヤーが一方向に保たれるように仕組みを入れて。」

## 1. 決め（軸との整合）

- **係数は能力値ではなく、体を作る組織の値**（CLAUDE.md §1.7・§1.8）。組織ごとに、人の基準に対する倍率。省略 = 1。
  - 機械の値（材質）: 皮膚・筋肉・骨・臓器・神経のそれぞれに 密度・強さ（潰れ）・たわみ・引張（曲げで折れる・紐の応力）・ヤング率・摩擦。
  - 働きの値: 筋の断面あたりの力（ボクセルあたりの力）・縮む速さ・1 kg あたりの酸素の蓄え・血管、心臓の送る速さ（心機能）、肺の取り込む速さと血の酸素の蓄え（肺活量）。
- **状態の束はデータ**: `games/MiniRing/Characters/conditions/<id>.json`（名前・物理として何が変わるか・出典・係数）。コードに病名の分岐は無い（§1.3）。複数の束は掛け合わさる。
- **試合の中では変わらない**（§1.6）。記録（`ReplayMatchSettings` の体格）は状態を持ち、再生はビット単位で同じ。状態の無い古い記録は状態なしで読める（形式の版は変えない）。
- **状態が無い体は今の体と同じ**: 状態が無ければ材質の表・働きの値は今の物そのもの（同じ参照）。係数 1 の道（人の値 × 1 × 相似の倍率）も今の材質とビット単位で同じ（`BodyConditionTests.NoCondition_IsTheCurrentBody`）。版は上げない。

## 2. 流れ（入口は 1 か所、層は一方向）

```
キャラクターファイル body.conditions・body.tissues
  └ CharacterRoster（入力の境界: 範囲 0.1〜10 の有限値・知らない組織と係数・掛け合わせた値を検証して理由付きで落とす）
      └ BodyBuild.Condition（TissueCondition: 不変の値。寸法ではないので形の選び方 SameShape に入らない）
          ├ 材質: BoxerAnatomy.Conditioned（係数を材質へ入れる唯一の所。生きた組織の材質の番号ごとに
          │        MaterialTable.Conditioned = Doll(人の値 × 係数) で作り直した表。部位の格子を作った直後に掛ける）
          ├ 働き: TissuePhysiology.Of(build) = 体の作りの値（AnatomyStyle.Work: 人 = 1、エイリアン = 仮の極端な値）× 状態の係数
          │        → FighterTuning.Tissue（筋の力・速さ・酸素・血管・心臓・肺・血の酸素の蓄え BloodStore）
          └ 感覚: Fighter.SeenBuild（状態を消した体格）だけが FighterSense.SelfBuild・OpponentBuild へ出る
```

- **L1（`games/MiniRing/Materials`）**: 係数の型 `MaterialFactors`・`TissueCondition` と純粋な関数（`Apply`・`Times`・`Validate`・`MaterialTable.Conditioned`）だけ。誰の体か・状態の名前・キャラ・ファイターを知らない。書き換えられる static の値を置かない。
- **質量**: 骨粗鬆症の骨は軽い。質量の表（`BodyMassTable`）の鍵に状態を入れ、生成の前の質量も状態の密度で数える。
- **エイリアン**: 働きの値を材質の名前の表から体の作り（`AlienAnatomyStyle.Work`）のデータへ移した。値は同じ（4・1000・1000・1000・1000・3）。

## 3. 層の決まり（`ArchitectureRulesTests`、速い段）

| テスト | 何を止めるか |
|---|---|
| `TheMaterialTable_KnowsNothingAboveIt`（既存） | L1 が体・試合・キャラ・ボットを参照する |
| `TissueFactors_BecomeMaterials_InOnePlace` | 係数から材質を作る所が `MaterialTable` と `BoxerAnatomy.Conditioned` の外に増える |
| `TheMaterialLayer_HasNoMutableStaticValues` | L1 に書き換えられる static の値 |
| `Bots_DoNotReadTheBodyCondition` | L5 が組織の状態・係数の型を読む（自分の弱さは息・疲れ・傷みの感覚の欄からだけ） |
| `TheSense_CarriesOnlyTheSeenBuild` | 感覚へ状態の付いた体格を渡す |
| `TheBodyCondition_IsSetOnlyBeforeTheMatch` | 状態を書く所が、試合の前の入口（読み込み・質量の表の鍵・見える体・調べもの）の外に増える（L6 は試合の中で変えない） |

## 4. 状態の束（出典は各ファイル）

| id | 係数 | 根拠 |
|---|---|---|
| `osteoporosis` | 骨: 密度 0.75、強さ・引張・ヤング率 0.5625（= 0.75²） | WHO の定義（T スコア −2.5 ≒ 密度 25 % 減）、強さ・ヤング率 ∝ 密度² （Carter & Hayes 1977、Rice 1988） |
| `heart-failure` | 心臓の送る速さ 0.45 | 心不全の最大酸素摂取量の区分 B〜C（Weber & Janicki 1985）÷ 健常の値。運動の上限は心拍出量 |
| `trained-heart` | 心臓の送る速さ 1.25 | 持久の選手の最大心拍出量（Ekblom & Hermansen 1968）。基準の体がもともと鍛えたボクサーなので控えめに |

キャラだけの差分は `body.tissues`（例: `{"lung": {"store": 0.8}, "muscle": {"force": 1.1}}`）。

## 5. 確かめ

- 不変量（`BodyConditionTests`・`BodyConditionStaminaTests`）: 同じ押しで骨粗鬆症の前腕の骨が先に折れる / 同じだけ疲れた体から、同じ連打と休みのあと、心不全の戻りは遅く・鍛えた心臓は速い / 状態なし ≡ 今の体（同じビルドの比較・明示の None とチェックサムが同じ） / 範囲の外・知らない名前・掛け合わせて外れる値は読み込みで落ちる / 記録の体格が状態を持つ。
- 比べの表: `boutstat --bodies default --pairs champion:swarmer,champion:champion --redconditions "none;heart-failure;trained-heart;osteoporosis"` → `docs/arena/body-condition-boutstat.md`（考察は §6）。
- 動画: `video --red-char <marcus に heart-failure を足したファイル> --blue-char daichi --seed 4`（と同じ種の状態なし）。§6。

## 6. 結果（2026-12-09）

### boutstat（赤 = champion の教科書のボットに状態を付けた体、60 秒 × 6 種、tower32、`docs/arena/body-condition-boutstat.md`）

| 赤の状態 | 組 | 赤のスタミナ 平均 / 最小 | 出した拳（両者） | 倒れた（両者） |
|---|---|---|---|---|
| なし | champion:swarmer | 0.630 / 0.175 | 342 | 29 |
| 心不全 | champion:swarmer | **0.234 / 0.000** | 696 | 11 |
| 鍛えた心臓 | champion:swarmer | 0.470 / 0.232 | 527 | 23 |
| 骨粗鬆症 | champion:swarmer | 0.570 / 0.241 | 430 | 27 |
| なし | champion:champion | 0.596 / 0.225 | 505 | 22 |
| 心不全 | champion:champion | **0.486 / 0.129** | 623 | 11 |
| 鍛えた心臓 | champion:champion | 0.531 / 0.151 | 723 | 27 |
| 骨粗鬆症 | champion:champion | 0.571 / 0.182 | 572 | 42 |

- 心不全ははっきり効く: 赤のスタミナの平均が swarmer 相手で 0.63 → 0.23（底を打つ）、champion 相手で 0.60 → 0.49。
- 鍛えた心臓は、試合の中のスタミナの平均では上がらない（0.47・0.53）。出した拳が増える（342 → 527、505 → 723）: ボットはスタミナを読んで打つ量を決めるので、心臓の余裕を手数に使う。戻りの速さそのものは不変量のテスト（同じだけ疲れた体から、同じ連打と休み）で確かめた（なし 0.284・心不全 0.234・鍛えた 0.290）。試合の平均のスタミナは行動に混ざるので、バフの効き目は手数・勝敗で見る。
- 骨粗鬆症: 骨の数え（被害者を赤・青に分けていない）は 6 種では差が読めない（数が少ない: 組ごとに 4〜7 本）。骨が折れやすいことは同じ押しの前腕のテスト（静的な曲げの破断）で確かめた。試合の中の差を見るには、被害者を分けた数えと種を増やすのが次。
- 6 種は少ない（区間なし）。採否を決める比べではなく、状態が試合へ通っていることの確かめ。

### 動画（`video --red-char <marcus に heart-failure を足したファイル> --blue-char ivan-escobedo --seed 4 --facecam on`、同じ種で状態なしも）

- 心不全のマーカスは 45 秒あたりから顔カメラの顔が灰白色（息切れの顔色）になり、口が開き、スタミナのバーが赤。状態なしの同じ種は褐色のまま、バーは緑。心肺の弱さは既存の顔色・息・`TiredLook` で見える（見た目を足していない）。
- 勝敗も変わった: 状態なしは 50 対 20 でマーカスの勝ち、心不全は 49 対 53 で負け。

## 7. 残り・近道

- 見えない状態（骨の弱さ・筋の力のバフ）は体の見た目に出ない（docs/DEBT.md「見えない体の状態」）。心肺の弱さは既存の息・顔色・`TiredLook` に出る。
- 状態はキャラクターファイルからだけ付く（試合の作成画面・キャラメイクの欄は無い）。キャラメイクで選べるようにするのは次。
- 手の組織（`HandSkin`・`HandMuscle`・`HandBone`）には状態が掛からない: 素手の拳・握る手の格子は武器の側（`BareHandState.Placed`・`HandSkeleton` の質量）が共通の表から作り、ファイターの体格を知らない（レビューで分かった。掛けるには手の格子を作る所へその体の材質の表を渡す）。強さはもともと木の値の近道（`MaterialTable.Hand`）。エイリアンの牙（骨の値の材質）も組織の状態の外。
