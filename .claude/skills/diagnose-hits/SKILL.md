---
name: diagnose-hits
description: 当たり・武器・ボクセルの壊れ方・意識を調べるときの道具の使い分けと順番（hitlog・bladecut・tunnel・bladeprobe・selfcuts・selfpath・jointlab・necklab・splitlab・guardlab・throwlab・groundlab・Probe）。刃が通り抜ける・斬れない・自分を斬る、拳が弱い・K.O. が早すぎる / 遅すぎる、骨が折れない・折れすぎる、投げが決まらない、受けが効かない、材料や当たりの式を変える前と後に使う。
---

# 当たりと壊れ方を調べる

順番は **試合の年表（hitlog）でその瞬間を特定 → 1 つの当たりを場面から切り出して測る（lab）→ 試合で比べ直す**。材料の値と式（CLAUDE.md §1.4）で説明できるかを言葉にする。Arena は `dotnet run --project games/MiniRing.Arena -c Release --`（以下 `...`）。Probe は `bash tools/remote-test.sh probe:<名前>`。

## 1. 症状から

| 症状・問い | 最初に | 次に |
|---|---|---|
| 時刻 t の当たりで何が起きたか（誰が・どこへ・何で・削れた材質・止まった材質・脳しんとうの増え） | `... hitlog --scene bout\|fist\|katana\|replay [--seed N] --from t-1 --to t+1 --out media_tmp/hitlog/<名前>` | 何も壊さない接触も見るなら `--kinds hits,cuts,bones,ko,touches`。動きは案内の `motioncard`、刀は `perf --trace` |
| なぜ倒れたか（K.O.） | `hitlog` の「倒れ・死: 直前 2.5 秒の打撃と脳しんとうの増え方」 | KoTimingProbe・ConcussionCalibrationProbe・KnockoutPaceProbe |
| 拳が弱い / 強すぎる | `hitlog` のエネルギーの大きい打撃 | `punchlab`・`attacklab`、ImpactProbe（1 発ごとの質量・速さ・エネルギー） |
| 刃が通り抜ける | `... tunnel` | `bladeprobe` → `ladder` |
| 当たるのに斬れない | `hitlog` の「止まった接触」（止まった材質・圧力） | `bladecut --mode one`（同じ速さ・部位を切り出す）→ `bladecut --mode ingame`（試合の刃の速さ）→ SwordProbe |
| 関節・首だけ斬れない | `jointlab` / `necklab --mode slash` | `splitlab` |
| 自分の武器で自分を斬る | `hitlog` の SelfWeaponHit の時刻 | `selfcuts` → `selfpath` → SwordSelfCutProbe → `motioncard`（自傷のセル数） |
| 骨が折れない・折れすぎる | `hitlog` の骨折と原因の見込み（直前 0.1 s の当たり） | BoneBreakProbe / NeckBreakProbe → NeckBoutProbe（曲げの比）→ FractureRateProbe |
| 投げが決まらない | `throwlab --trace yes` | `balance --scene push`（崩しの力の釣り合い、diagnose-body）、`balancelab`・`swaylab` |
| 倒れた相手を攻められない | `groundlab` | GroundStrikeProbe（`GROUND_TRACE=1`） |
| 受けが効かない | diagnose-strikes スキル（受けの段: 決めていない / 遅い / 置き所 / ふさいだが入った） | `guardlab`、`guardspar`、`hitlog` の WeaponHit と刃どうしの接触 |
| 重い（当たりの計算） | diagnose-perf スキル（`perf` の重いフレームの出来事） | `ladder` |

## 2. 材料・当たりの式を変えるとき

1. 前: 関わる場面の `hitlog`（数・止まった接触・骨折・倒れ）と、その lab を撮る。
2. 変える（材料の値は MaterialTable、版は bump-version）。
3. 後: 同じ引数で撮り、出来事の数・エネルギーの大きい打撃・止まった材質・倒れるまでの時間を並べる。試合の面白さ（`excitement`）も壊れていないか。
4. 見た目は verify-visual（刃の跡・破片）。近道を入れたら docs/DEBT.md。

## 3. 限り（docs/HIT_LOG.md）

- `hitlog` は試合がすでに出している量だけ（当たりの事件・接触の結果）。接触の中の層ごとの圧力・どの深さで止まったか・武器の当たりの有効質量は出ない（止まった材質は「最後に削れた材質」で代用）。脳しんとう・ダメージの増えはその歩でまとめて（同じ歩の 2 つの当たりは同じ値）。
