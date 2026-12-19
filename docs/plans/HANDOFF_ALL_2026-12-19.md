# 全体の引き継ぎ（2026-12-19）— まとめセッション＋サブセッションで再開する

最初に読む順: この文書 → [HANDOFF_INTEGRATOR_2026-12-19.md](HANDOFF_INTEGRATOR_2026-12-19.md)（統合役の経緯・決めごと）→ 作業ごとの引き継ぎ（下の表）→ [CONFIRM_2026-12-19.md](CONFIRM_2026-12-19.md)（ユーザーが確認する物・動画）。

## 0. 新しい体制（ユーザーの指定）

- **まとめセッション（統合役）**: master の根にいて、枝の取り込み・版の番号の振り直し・全テスト（tower32）・README と `CLAUDE.md` §7 の更新・片付けだけをする。実装は書かない。
- **サブセッション**: 作業ごとに 1 本（1 作業 = 1 セッション = 1 ワークツリー、`docs/WORKFLOW.md`）。**Sonnet 5.5・effort medium**（ユーザーの指定）。まとめセッションが指示書（目的・触る範囲・完了の条件・動画の出力先・版の扱い）を書いて起動する。
- 動画・撮影物は `E:/repos/ClaudeProjects/vgv-media/<題>/`（ワークツリーの外）。報告にそのパスを書かせる。
- 重いテストは tower32（`bash tools/remote-test.sh`、20〜35 分）。この PC（RAM 小）ではローカルの全テスト・長いビルドをしない。raytrek は頼まれたときだけ。
- 全部のセッションは 2026-12-19 に止めてアーカイブした。**どの枝も master に未マージ**（下の表。`claude/flat-tang` の平たい芯だけ master に入っている）。

## 1. master の今

- 先頭は `git log` で確かめる。版: 体 **148**（`29d1fab4` 長剣・片手剣の柄の芯を平たい板に）・LogicVersion **126**・リプレイ形式 **20**・MaterialTable 5。
- 全テストの最後の合格は `a3fa5b25`（2337 件・失敗 0）。**体 148 を取り込んだ後の全テストは未実行**（`DebrisLookTests` の火花の判定を緩めた分も含む）。まとめセッションが最初に `bash tools/remote-test.sh` を回す。

## 2. 作業の一覧（枝・状態・文書・動画）

| # | 作業 | 枝（先頭）/ 場所 | 引き継ぎ文書 | 動画 | マージ前にやること |
|---|---|---|---|---|---|
| 1 | 刀の握りと手首 | `claude/katana-grip-body-4ce172`（73819363） | `docs/plans/HANDOFF_katana_grip_body_2026-12-19.md`（枝内） | `vgv-media/katana-grip-body/` | 体の版を **149 に振り直す**（master が 148）。全テスト（手首トルク 20→30 で期待を直した 3 件含む）。他の武器の動画 |
| 2 | 試し斬り（竹） | `claude/tameshigiri-879da2`（fc1b5f7a） | `docs/plans/HANDOFF_tameshigiri_2026-12-19.md`・`docs/TAMESHIGIRI.md`（枝内） | `vgv-media/tameshigiri/v3.mp4` | 体 148 の使用を **150 などに振り直す**。全テスト。峰打ちも断つ近道の判断 |
| 3 | ライトセーバー | `claude/lightsaber-weapon-767292`（ae84bec9） | `docs/plans/HANDOFF_LIGHTSABER_2026-12-19.md`・`docs/LIGHTSABER.md`（枝内） | `vgv-media/lightsaber/` | 版は上げていない。README の人数・件数、`CLAUDE.md` §7。ユーザーの 5 つの判断（確認リスト 8） |
| 4 | 刀の一本勝負の脳の進化 | `worktree-ladder`（1fb2a79c、master との差 19） | `docs/plans/HANDOFF_KATANA_IPPON_EVOLUTION_2026-12-19.md`（枝内） | `vgv-media/katana-ippon/` | 全テスト未実行。差が大きいので master を取り込んでから |
| 5 | 会場・掴み（stages、S1c 解体現場まで） | `claude/stages-plan`（d1aaad38、差 6） | `docs/plans/HANDOFF_stages_2026-12-19.md`・`STAGES_S1C_HANDOFF.md`（枝内） | `vgv-media/stages/` | 判断 127・リプレイ形式 22。master が 126 / 20 / 体 148 なので、番号を確かめて合わせる。全テスト（2436 件中 2404 通過・落ち 0 は旧 master 上） |
| 5b | S1c の小道具 | `claude/practical-allen-bc45b3`（589d24dc、差 6） | `docs/plans/HANDOFF_stages-s1c-props_2026-12-19.md`（枝内） | `vgv-media/stages-s1c-props/` | stages-plan と重なる可能性。5 を先に入れてから差分を見る |
| 6 | 見込みの守りを Luau の脳が決める（brain-guess） | `claude/brain-guess`（4b7c8453、worktree `maai-entry`、差 6） | `docs/plans/HANDOFF_BRAIN_GUESS_2026-12-19.md`（枝内） | `vgv-media/brain-guess/` | 判断の版は上げていない。DLL（`native/luaubrain`）の組み直し手順が文書にある |
| 7 | 剣の折れ（柄の芯） | master に入った（29d1fab4）。引き継ぎ・探りの道具は `claude/flat-tang`（e706dd7e） | `docs/plans/HANDOFF_SWORD_SNAP_2026-12-19.md`・`SwordSnapProbe.cs`・番組の札（枝内） | 動画なし（`media_tmp/tv/vfc-master-1219/`） | 引き継ぎ文書だけ取り込む。刃側の折れと手の支え（案 A・C）は未着手。初撃で手放す場面の動画確認 |
| 8 | TV ボクシング番組 | `worktree-tv-boxing-shows`（15ea2a2f） | `docs/plans/HANDOFF_TV_BOXING_SHOWS_2026-12-19.md`（枝内） | `vgv-media/tv-boxing-shows-1219/` | テクニシャン b2 の語り（言わない言葉の違反 2・ずれ 1）を直してから公開 |
| 9 | 打撃音（Woosh）の傷の層・刃の音 | `worktree-hit-sound-refs`（537e8aa3） | `docs/plans/HANDOFF_HIT_SOUND_2026-12-19.md`（この文書と同時に master に追加） | 場面の動画は前の会話で送信済み（パスなし） | master にまだ無い。耳で聞いての確認が要る |
| 10 | オフライン軽量 TTS・実況 | `claude/offline-commentary-plan`（f2184bab） | `docs/plans/HANDOFF_OFFLINE_COMMENTARY_2026-12-19.md`（同上）・`docs/plans/OFFLINE_COMMENTARY_PLAN.md` | なし | 次は 200 試合の収集（約 $67）。ユーザーの判断 |
| 11 | ラボ（RagdollBalanceVGV）の武器の技 | リポジトリ `E:/repos/ClaudeProjects/RagdollBalanceVGV`、枝 `lab/weapon-forms`（cdd8c91） | 同リポジトリの `docs/HANDOFF_weapon-forms_2026-12-19.md` | `vgv-media/weapon-forms/` | バット 12 技はコミット済み。次は剣と盾（突き・斬り下ろし・横払い・盾打ち）。本体へ移すのは `tools/upstream.sh` |
| 12 | CFD 社の研究説明スライド（本プロジェクトとは別） | `E:\repos\ClaudeProjects\myvrgame1` で作業していたが成果物の場所は未確認 | `docs/plans/HANDOFF_CFD_SLIDES_2026-12-19.md`（同上。情報が少ない） | なし | ユーザーの入力待ち（質問の中身は文書） |
| 13 | 守りの調査の続き（§20.4 の 6'） | 枝 `claude/gallant-kirch-5b73fb`（aa9bea34、未マージ。**捨ててよい**）。記録は `docs/arena/forecast_reach_2026-12-19/` | `HANDOFF_INTEGRATOR` §3 項目 3 | なし | `turned` 条件を予測とのずれで決め直す案から |

## 3. 取り込みの順の案（まとめセッションが決める）

1. master の全テストを tower32 で（体 148 込み）。
2. 文書・道具だけの物（7 の引き継ぎ、8、9・10 の文書、確認リスト）。
3. 版が上がる物を 1 本ずつ: 5（stages-plan、リプレイ 22）→ 5b → 1（体 149）→ 2（体 150）。1 本入れるごとに全テスト。`docs/VERSIONS.md` の先頭に枝の名前を書く。
4. 3 ライトセーバー（版なし）・4 ラダー（差が大きい。最後）・6 brain-guess（DLL を含む）。
5. 取り込んだ枝・worktree は片付ける。残りの worktree の掃除は §5。

## 4. 次に新しく始められるサブセッション（案。指示書はまとめセッションが書く）

- 刀の切れ味（`docs/BLADE_CUT_STUDY.md` §9 の推薦順）: 腕の質量を接触に入れ `drive` を外す → 刃先の幅を刃の形から出す（最も効く）→ 胴の背骨 → 引き切り。grip-body の取り込み後に、型の経路の掃引（`docs/arena/katana_roll_scan_2026-12-19.tsv`）をやり直す。
- 踏みつけの体重（軸足を折って体を落とす脚の力学）。立っている相手への蹴りの影響をリーグで確かめる。
- 名簿レポートの続き（蹴りの選手 akira が最下位な理由、武器の自傷）。
- 試し斬りの続き（竹を試合に入れるか）。
- 剣の折れの案 A・C、ライトセーバーの 5 つの判断、S1c の床抜け。

## 5. 片付け・注意

- worktree が残っている物: `roster-report-0a8745`（削除が Permission denied、掴んでいるプロセスが終わったら `git worktree remove --force`）・`elastic-engelbart-2c11c1`・`wfb-0`（`Fighter.JointDrive.cs` 未コミット）・`tv-newphysics-6e9eb2`・`hit-sound-refs`・`ladder`・`lightsaber-weapon-767292`・`stages-plan`・`practical-allen-bc45b3`・`tameshigiri-879da2`・`katana-grip-body-4ce172`・`maai-entry`・`tv-boxing-shows`・`flat-tang`・`vfc-tv-master`（旧実験の未コミットあり、捨てて良い）・`integrate-1219`・`stage-look`・`stage-s1-building-21058f` など。枝を取り込む前に消さない（動画は `vgv-media` に回収済み。ただし各 worktree の `media_tmp/` の生の記録は回収していない物がある）。
- 枝・worktree の一括削除は、自動判定で拒否された経緯がある。ユーザーに確かめる。
- プッシュはユーザーが頼んだときだけ。コミットの付記は `CLAUDE.md` §9 に従う。
- 別リポジトリ・別の話の作業（engine の指示整理・Visual Go・pictureSorter・Claude.md 確認・使用量の削減）は、この引き継ぎの対象外。
