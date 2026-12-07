# 釣り合い（関節トルクで立つ・歩く）の記録の回収（2026-12-08 に凍結）

2026-12-01〜06 の「外の補助（ホバー）を抜いて、関節トルクだけで立つ・歩く」作業の枝の記録。区切りの判定は [docs/arena/balance_judge_2026-12-08.md](../../arena/balance_judge_2026-12-08.md)（対の道 SupportPairFight は採らない。試合の既定はホバーの体のまま）。

- 続けるもの: 本体の枝 `claude/layers-boxing-1e2e27`（master へは入れない。物理レイヤー整理と、ラボのボクシングの動きの取り込み）と、ラボ `E:/repos/ClaudeProjects/RagdollBalanceVGV`（動きの研究）。
- 枝そのもの（コード）: `media/balance_1208/frozen_balance_branches_2026-12-08.zip`（git bundle と未コミットの差分。戻し方は zip の中の README）。
- 動画・測りの生データ: `media/balance_1208/worktrees/<ワークツリー>/media_tmp/`（docs/MEDIA.md）。

## 中身

フォルダ = 枝（`claude/` を外した名前）。`docs/...` はその枝での文書の全文（master に無い文書と、計画書 `docs/plans/*`）。`patches/` は master にもある文書（DEBT・VERSIONS・TOOLS・PERFORMANCE・arena の表など）への、その枝の差分（その枝のコードと対の記述なので、master へは当てない）。

| 枝 | 何の流れか | 主な記録 |
|---|---|---|
| `balance-stage` | 統括（バランス: 統括）。採否の一覧 | `docs/plans/BALANCE_CAMPAIGN.md` |
| `rise-b8` | 起き上がり B8・股の円錐 125/30・支えの対 S2 の合流 | `docs/plans/GAIT_SPIKE.md` §16・`SUPPORT_PAIR_PLAN.md` |
| `support-pair-s2-4ba5a2` | 支えの対 S2（手足の接点の配り・試合の体） | `docs/plans/SUPPORT_PAIR_PLAN.md`・`docs/arena/boutstat_*` |
| `fix-pair-lift` | 支えの対の持ち上げを床の衝撃に数えない・股 100° の比べ | `docs/plans/GAIT_SPIKE.md` |
| `limb-support`・`gait-pair-try` | 手足で支える・六足と四足に対の足の駆動 | `docs/plans/GAIT_SPIKE.md`・`SUPPORT_PAIR_PLAN.md` |
| `worktree-gait-spike` | SIMBICON と CPG の試し | `docs/plans/GAIT_SPIKE.md` |
| `ragdoll-walking-model-6425d0` | 簡略の二足（歩行器）・全身制御・関節の角度の止め（版 115 の候補は未コミット）。ラボの元 | `WALKING_CONTROLLER_PLAN.md`・`WALKER_WHOLE_BODY_DYNAMICS.md`・`FIGHTER_WHOLE_BODY_INTEGRATION.md` |

master に入った分（重心と足裏の層・部品の積み・支えの対・摩擦）の計画書は master の `docs/plans/LOCOMOTION_LAYER_PLAN.md`・`LOWER_BODY_COMPONENTS_PLAN.md`・`SUPPORT_PAIR_PLAN.md` にある。
