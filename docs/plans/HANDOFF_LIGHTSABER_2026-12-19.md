# 引き継ぎ: ライトセーバー（プラズマの刃）とヒカル（2026-12-19）

- 枝: `claude/lightsaber-weapon-767292`（統合の枝 `claude/integrate-1219` = 8f047f6d から）。実装のコミット f5172918、この文書のコミットはその次。master には入っていない。
- 仕組みの説明: [docs/LIGHTSABER.md](../LIGHTSABER.md)。近道: [docs/DEBT.md](../DEBT.md)「ライトセーバーの刃」。
- 確認用の動画: `E:/repos/ClaudeProjects/vgv-media/lightsaber/`（`hikaru_konrad*.mp4`・`saber_duel*.mp4`・`*_small.mp4` は 960 幅・音あり、一覧 `hk_sheet.png`・`duel_sheet.png`・刃どうしの瞬間 `duel_clash.png`）。

## 目的（ユーザーの依頼）

新しい武器としてライトセーバーを作る: 触れたボクセルは消える・光源として光る・新しいプラズマの刃のボクセル・刃どうしが触れ合う音と切る音を専用に作る・ファイターはジンをベースに作り、防御を磨く枝の最新の知見を入れる。

## やったこと（全部 f5172918 に入っている）

| 項目 | 中身 | 主なファイル |
|---|---|---|
| 材質 | `plasma`（番号 35）、材質ごとの取り去る熱 `Ablation` [J/kg]（`VoxelMechanics` の末尾の任意の欄） | `MaterialTable.cs`・`BoxerAnatomy.cs`・`VoxelGrid.cs` |
| 武器 | `WeaponKind.Lightsaber`（鉄の柄 ＋ 描くだけの刃の格子 `PlasmaBlade`）。持ち方・型・ボットは `Weapon.HandlingOf` で刀 | `Weapon.cs`・`PlasmaBlade.cs`・`FormSwordsman.cs`・`WeaponStyle.cs` |
| 焼き切り | 掃いたカプセルの熱 = 1e11 W/m² × 面 × 触れていた時間 ≥ 密度 × 体積 × Ablation で消える・届かなければ傷む・押さない | `BoxingGame.Plasma.cs` |
| 刃どうし | 軸の距離 < 2r で反発 0.3 ＋ Baumgarte 0.2 の力積・火花 | 同上 |
| 焼灼 | 焼いたセルに動脈・臓器があれば、その口を塞ぐ（`Fighter.Cauterize`）。切り口のセルに見た目だけの印（`VoxelGrid.Seal`）→ 破片のにじみ・床の跡を出さない | `Fighter.Circulation.cs`・`BodyBlood.cs`・`BloodSpill.cs` |
| 光 | 刃のセルは W=0.5 の明るいセル、刃 1 本に点光源 3 つ | `BoxingGame.View.cs` |
| 音 | `PlasmaSound`（Clash・Burn・Hum の合成）、選び方 `PlasmaAudio`、動画（VideoMaker）とデスクトップ（HitSoundGame.CapturePlasma）に配線 | `Audio/*` |
| キャラ | `roster/hikaru/fighter.json`: ジンの体・教育 ＋ ライトセーバー ＋ 武器の守り Forecast・StrikeSpeed 10・Early・Guess（WEAPON_DEFENSE §20.6）。VFC | 名簿・スキーマ |
| テスト | `LightsaberTests`（7 件）、`CharacterBoutReplayTests` に hikaru 対 konrad、名簿の人数 19→20 / 29→30、`LightsaberDuelProbe`（Probe） | tests |

## 測った数字

- 全テスト（tower32、12 並び）: 2430 件・通った 2398・落ち 0・実行されない 32（焼灼の範囲を絞る最後の直しの前の版。直しの分は `LightsaberTests`・`CharacterBoutReplayTests` をこの PC で通した）。
- ライトセーバーの無い試合は変わらない（最初の全テストで ReplayTests 等が通り、焼灼・印は刃からしか呼ばれない）→ 版は上げていない。
- ヒカル同士 30 秒（`LightsaberDuelProbe`）: 種 5 = 刃の軸の最短 7.9 cm・触れ合い 0、種 6 = 1.4 cm・新しく触れた 1 回（20 歩）。相手を焼いたセル 2896 / 2668、自分を焼いたセル 119 / 442（脚・前腕）。
- 床の血の広がり（ヒカル同士・種 6）: 焼灼なし 2.16 m² → 動脈・臓器を塞ぐ 2.07 → 破片の切り口の印 0.91 m²。
- 音: 刃どうしが触れた動画の 32.3 s の RMS 10558（前後 1600〜1800）。

## 採否

- 採った: 上の表の全部。守りの組（§20.6）は差が有意でないので仮の採用（育ちの記録 `origin` に書いた）。`ForecastReach` は統合で採られていないので入れていない。
- 採らなかった: 焦げた色の描画（描画の差分の仕組みまで触るため）。

## ユーザーの判断（2026-12-19）

- (a) 刃が自分を焼く: 物理はそのまま、**教育**（ヒカルの型の経路）で減らす。
- (b) 刃で受けない: **刃で受ける動作を強化する**。武器でのブロックとパリーは見どころなので、ライトセーバーに限らず**他の武器も含めて積極的に使わせる**（守りの表・教科書の側。種類で分けない）。
- (c) 焼灼（切り口から血が出ない）: 今の仕様でよい。**焦げた色の描画も入れる**。
- (d) 刃の口のセルが無くなったら刃を消す。握りが離れて落ちたら刃を消す（推奨どおり）。
- (e) 守りの組（§20.6）は**仮の採用**のまま確定。

## 未実装・次にやること（優先順）

1. **刃どうしの受け**: ボットは刀の守りのままで刃で受けない（触れ合いがほぼ無い）。守りの表（WEAPON_DEFENSE）に刃で受ける・払うを足すか、ヒカルの教育で磨く（§1.8: 使っていない種で比べ直す）。
2. **自分を焼く経路**: 試合の焼いたセルの 4〜14% が自分。型の経路（教育）を磨く。拳の構え `StandGuard` で握ると胸を焼いて死ぬ（首のテストは `WeaponsHitHolder = false` で回すようにした）。
3. 柄の刃の口のセルが無くなったら刃を消す・床に落ちたら刃を消すかどうか決める（今は光ったまま、落ちた刃は焼かない）。
4. ボクセルの体に点光源を当てる（描画）、焼いた切り口を焦げた色で描く。
5. README のテスト件数・CLAUDE.md §7 は統合役が書く（この枝では触っていない）。

## 再開の順とコマンド

```
git switch claude/lightsaber-weapon-767292
dotnet test tests/MiniRing.Tests -c Release --filter "FullyQualifiedName~LightsaberTests|FullyQualifiedName~CharacterBoutReplayTests"
dotnet test tests/MiniRing.Tests -c Release --filter "FullyQualifiedName~LightsaberDuelProbe" --logger "console;verbosity=detailed"
dotnet run --project games/MiniRing.Arena -c Release -- video --red-char hikaru --blue-char konrad --org vfc --seconds 30 --seed 3 --out media_tmp/saber/hikaru_konrad.mp4
dotnet run --project games/MiniRing.Arena -c Release -- video --red-char hikaru --blue-char hikaru --org vfc --seconds 30 --seed 6 --out media_tmp/saber/saber_duel.mp4
py -3 tools/sheet.py media_tmp/saber/saber_duel.mp4 --count 12
bash tools/remote-test.sh all
```

動画の記録に `plasma clash at <時刻> s (video <時刻> s)` が出る（刃どうしが新しく触れた瞬間）。
