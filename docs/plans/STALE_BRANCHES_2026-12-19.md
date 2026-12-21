# 止まっている枝・使われていない worktree の棚卸し（2026-12-19）

前回は [STALE_BRANCHES_2026-12-12.md](STALE_BRANCHES_2026-12-12.md)。今回は master（LogicVersion 125・体 145、`a8850e48`）に対して、固有コミット（`git log master..<枝>`・`git cherry`）と、変更が master に既にあるかを調べて分類した。
**このファイルを書いた時点では、枝も worktree も何も消していない。** 削除はユーザーの確認後。

## 1. 枝

| 枝（後ろ / 固有） | 中身 | 分類 | 根拠・再開の手がかり |
|---|---|---|---|
| `claude/severed-fist-diag`（159 / 1）＝ `wip/severed-fist-merge-142` と同じ `f5a91e4b` | 固有の 1 つは「severed-fist-b8b3f9 を古い master へ入れた merge（体 142）」 | **取り込み済み** | 2 親（`03af4799`・`a51dfb58`）はどちらも master の祖先。master には同じ枝の自前の merge `51f99b3f`（体 143）がある。`SeveredHandProbe`・`SeveredHandVisualTests` も master にある |
| `claude/parry-solver-456e76`（209 / 1） | wip 1 つ: `BestStep` で縁までの距離を連続の量にする下書き（`Reachable`・`RingLayout.EdgeNormals`、テスト未実行） | **取り込み済み** | master の `WeaponDefense.BestStep` が `Reachable(ring, …, ropeMargin)` と `depth += ropeMargin - ring.EdgeDistance(...)` を持つ（同じ着想が別の形で完成して入った）。`EdgeNormals` も master の `RingLayout` にある。下書きの 52 行のテストだけが無いが、master 側のテストが同じ振る舞いを見る |
| `claude/studio-s3`（398 / 1、`deb77a78`） | スタジオのつなぎのレビュー指摘（同時接続の上限 16・エラーの報告・待ちの空回り防止ほか 5 ファイル） | **取り込み済み** | master の `StudioLink.cs` に `_busy`・`MaxAllowedServerInstances`・`studio handler error` がある。diff の残りは master が S4〜S7 で先へ進んだ分 |
| `claude/studio-s3b`・`studio-s7a`・`studio-s7b`・`studio-p1a`・`studio-p1b`・`studio-p1c` | ワークツリー無しの枝 | **取り込み済み** | `wt-status.sh` が「master に入っている」と出す。S7 の merge（`51d096b2`）は `wip/studio-s7-merge-on-severed` の先端 |
| `wip/severed-fist-merge-142` | 上の `severed-fist-diag` と同じ commit | **取り込み済み** | 同上 |
| `wip/studio-s7-merge-on-severed` | `51d096b2`: S7（s3b・s7a・s7b・s7c・p1c）を severed-fist-merge-142 の上へ merge した物 | **取り込み済み**（扱いは注意） | 1 つ前の merge と同じく、中身の枝（S7 系・b8b3f9）は master にある。この merge コミット自体は master の祖先ではない（別の merge で入った）。枝を消しても中身は残る |
| `claude/offline-commentary-plan`（92〜119 / 2） | 試験の 20 試合の教師データの測定（`docs/arena/offline_commentary_pilot_2026-12-18.md`）・計画の追記・`collect.js` の修正・カード b20 の組 | **まだ価値あり（閉じない）** | 計画の続きの枝。コードの衝突は無い（docs と `tools/commentary/corpus` だけ）。**追従は要る**: 次に続けるとき master を merge する（後ろ 119）。続けないなら、2 コミット（`de991f37`・`f2184bab`）だけ先に master へ cherry-pick してよい（docs＋ツールで版に響かない）。再開は `docs/plans/OFFLINE_COMMENTARY_PLAN.md` から |
| `claude/modest-swanson-f195ca`（0 / 1） | WEAPON_DEFENSE 20.4b（回避の足の原因の切り分け、docs のみ）。今日 | **まだ価値あり**（未マージ） | 作業中の可能性がある（今日の枝）。触らない。docs 1 ファイルなので持ち主の判断で master へ |
| `claude/stage-g-grab-ecc446`（11 / 2） | 掴み・投げの改善（`ThrowDrill`・`PropSense`・`PropGrabTests`、18 ファイル）。今日 | **まだ価値あり**（作業中） | 生きているセッションの枝の可能性が高い。触らない |
| `claude/maai-tune`（23 / 1）・`worktree-viscous-bleeding`・`worktree-hit-sound-refs`・`worktree-ladder` | — | **触らない**（指示） | |
| `shelf/*`（`lite-voxel-codex`・`game-weapon-forms`・`ground-weapon-finish`・`rhythm-layer`） | 退避中 | **消さない**（棚） | CLAUDE.md §7 |

### 参考: ワークツリー無しで master に入っている枝（`wt-status.sh` の一覧）

`claude/angry-babbage-517e47`・`friendly-euler-4a6747`・`gallant-darwin-c66329`・`katana-lethal`・`lab-boxer-moves`・`lab-weapon-motions`・`luau-brain`・`mystifying-dhawan-eaa77f`・`severed-fist-b8b3f9`・`stale-intake`・`upbeat-perlman-be07e7`・`vfc-count-out`・`vibrant-bhabha-c874f8`・`weapon-combat-gameplay-e8a08b`、`worktree-agent-a44e41098e324e655`・`a5f584b29a2dffabb`・`aa39f16958bcf8700`。いずれも master の祖先なので、消しても失うコミットは無い（**削除候補**。`claude/maai-entry` は指示により除く）。

## 2. worktree

### 2.1 `.claude/worktrees` の detached（7 本）

| worktree | HEAD | 固有 / 未コミット | 分類 |
|---|---|---|---|
| `elated-lamport-1c31e9` | `c364b234` | 0 / なし | **捨ててよい** |
| `elbow-base` | `373efec1` | 0 / 変更 2 ファイル（`Arena/Program.cs`・`TvScout.cs`: `tvscout --hitlog`、107 行）＋ `TmpFistProbe.cs` | **捨ててよい**。`--hitlog` は master の `Program.cs`（`hitlogPrefix`）に既にある。`TmpFistProbe.cs` は一時のプローブ（ワークツリーを見ると実体が無い、削除済み） |
| `sf-master` | `acaa8f58` | 0 / 未追跡 `tests/MiniRing.Tests/TmpFistProbe.cs` | **捨ててよい**（一時のプローブ） |
| `merge-1209` / `merge-1209b` | `d170a7d7` / `9867e377` | 0 / なし | **捨ててよい** |
| `tmp124` | `dabc4873` | 0 / なし | **捨ててよい** |
| `video-1209` | `680ecbc3` | 0 / なし | **捨ててよい** |

全部 master の祖先（`git merge-base --is-ancestor` で確認）。

### 2.2 Temp の scratchpad の detached（7 本）

未コミットの「変更」の数千件は、どれも追跡ファイルの**削除**（作業木が空にされている。`diff --ignore-cr-at-eol` でも 2000〜3000 ファイルの削除）で、書き足した内容は無い。

| worktree（scratchpad の下） | HEAD | master との差 | 分類 |
|---|---|---|---|
| `…/12a65067…/m106` | `7c9df3e0` | master の祖先 | **捨ててよい** |
| `…/12a65067…/master442` | `442cccb5` | 祖先 | **捨ててよい** |
| `…/d9ee5ae8…/master-wt` | `442cccb5` | 祖先（未追跡 2 個: ビルドの残り） | **捨ててよい** |
| `…/16a3bb6c…/old` | `a7c0dbed` | 祖先 | **捨ててよい** |
| `…/aca2121c…/before66` | `f9e057d8` | 祖先 | **捨ててよい** |
| `…/628234696419/scratchpad/headwt` | `6bdf571a` | 固有 6 コミット（歩行の研究: 歩行者の落下復帰・ボクシングの足さばき。12-04） | **まだ価値あり（凍結の研究）**: `origin/claude/ragdoll-walking-model-6425d0` が同じ先端を持つので消しても失わない。worktree だけなら捨ててよい |
| `…/4f2442bd…/scratchpad/hipbase` | `1a3ea509` | 固有 71 コミット（12-04、立ち上がり・LimbSupport の研究）。**どの枝・タグからも辿れない** | **まだ価値あり（凍結の研究）**: worktree を消すと HEAD が孤立する（reflog だけ）。消す前に `git branch shelf/hipbase-1204 1a3ea509`（または zip: balance 凍結のまとめ `media/balance_1208/frozen_balance_branches_2026-12-08.zip` に入っているか未確認）で残す |

### 2.3 そのほか（参考）

- `codex/studio-s0`（`C:/Users/smiya/.codex/worktrees/studio-s0/myvrgame1`）: master 済み（後ろ 496）。**捨ててよい**（Codex 側のワークツリー）。
- `vfc-count-out` の worktree（枝 `claude/graze-no-carve`）: git が prunable と出している。`git worktree prune` で消える（枝は master 済み）。
- master 済みで枝と worktree が残っている物（`claude/stages-plan`・`guard-miss`・`stage-s1-building-21058f`・`weapon-lunge-c4ed40`・`video-hud`・`elastic-engelbart-2c11c1`・`wfb-a`・`tv-newphysics-6e9eb2`）: すべて固有 0。生きているセッションが使っていなければ **捨ててよい**（`wt-status.sh` の「merged」）。

## 3. 件数

| 分類 | 枝 | worktree |
|---|---|---|
| 取り込み済み | 9（severed-fist-diag・parry-solver・studio-s3・studio-s3b・s7a・s7b・p1a・p1b・p1c）＋ wip 2 | — |
| まだ価値あり | 4（offline-commentary-plan・modest-swanson・stage-g-grab・shelf 系は消さない） | 2（hipbase・headwt） |
| 捨ててよい（固有なし・取り込み済み） | 上の「参考」の枝 16 ＋ master 済みの worktree 付き枝 8 | 14（`.claude/worktrees` の detached 7 ＋ Temp 5 ＋ codex 1 ＋ prunable 1） |

## 4. 削除する場合の手順（ユーザーの確認後に実行する）

```
git worktree remove --force <path>      # 上の「捨ててよい」の worktree（Temp の物は強制が要る: 作業木が空）
git worktree prune
git branch -d <枝>                       # -d は master に入っていない枝を拒む（安全弁）。-D は使わない
```
`hipbase` は先に `git branch shelf/hipbase-1204 1a3ea509` で枝にしてから。

## 5. 実行の記録（ユーザーの確認後、同じ日）

- 消した worktree: detached 14 本・`codex/studio-s0`・`guard-miss`・`stage-s1-building-21058f`・`weapon-lunge`・`video-hud`・`severed-fist-diag`・`studio-s3`・prunable の 1 本。`hipbase` は先に枝 `shelf/hipbase-1204`（`1a3ea509`）にした。
- 消した枝: §1 の「参考」の 17 本・`studio-*` 6 本・`guard-miss`・`stage-s1-building`・`weapon-lunge`・`studio-s3`。master の祖先でない 4 本（`severed-fist-diag` `f5a91e4b`・`parry-solver-456e76` `308ae31a`・`wip/severed-fist-merge-142` `f5a91e4b`・`wip/studio-s7-merge-on-severed` `51d096b2`）は、内容が master にあると確かめたうえで `-D` で消した（戻すときはこの SHA から `git branch <名> <sha>`）。
- **消さなかった**: `stages-plan`（セッションが使用中）、未コミットの変更がある `elastic-engelbart-2c11c1`（未追跡のカード）・`wfb-a`（`Fighter.JointDrive.cs` の変更）・`tv-newphysics-6e9eb2`（未追跡の文書）。持ち主が見てから。
