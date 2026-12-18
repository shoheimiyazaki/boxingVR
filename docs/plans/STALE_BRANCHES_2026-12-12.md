# 止まっていた枝の棚卸し（2026-12-12）

ユーザーの指示で、12-08 以前から止まっていた枝の中身を見て、必要なものを master へ取り込んだ。枝は消していない（参照できる）。ワークツリーのディレクトリだけ片付けた。

| 枝 | 中身 | 判断 |
|---|---|---|
| `claude/lite-voxel-codex` → **`shelf/lite-voxel-codex`** | Lite（16 人対戦用の軽いボクセル破壊）の L0〜L6 ＋最適化。24 コミット | 棚へ。引き継ぎ・記録は `LITE_VOXEL_ONLINE_HANDOFF_2026-12-12.md` ほか |
| `claude/lite-voxel` | Lite の指示書だけ（2 コミット） | 指示書を `SONNET_BRIEF_LITE_VOXEL_2026-12-01.md` として取り込み済み |
| `claude/lab-motions` | ラボの動きの棚卸し・遠いジャブ・斜めの膝・踏み込みの遅れ。**採用はゼロ**（斜めの膝は種 20・21 で負け、踏み込みの遅れは種 22 で不採用） | 棚卸し `LAB_MOTIONS_PLAN.md`・リーグの記録 `docs/arena/labmotions/`・`confirm.jsonl` の 3 行だけ取り込んだ。コード（`BotStyle.LungeThrowDelay`・`KneeDiagonal`・プローブ 3 本）は使われないので入れない |
| `worktree-agent-a0de9bd99533419bb` | 段 3: 基準の体 175 cm・75 kg・ボクセルの実測質量（wip 31 コミット） | **別経路で master に入っている**（`claude/base-body-v2`、体の版 107。`FighterTuning` の 175 cm・`StandardBodyStrength`・`BASE_BODY_PLAN.md`）。この枝は古い版で入れない |
| `worktree-agent-a7936be89d20ad9d3` → `a512ff65…` → `a1db0015…` | 段 5 の腕: 関節トルク（J^T F）・腕と首の共収縮・腕の酸素・サーボと筋の上限（体の版 112・判断の版 79、3 本の連なり。最後は「全テスト 4 件落ち」で止まった） | 入れない。master の physics-layers（体の版 128、`ArticulatedStrike`・撃力の配り方）が同じ領域を別の作りで置き換えた。**考え方の記録は枝の `docs/plans/PHYSICS_FOUNDATION_PLAN.md` §10〜10.3 と DEBT にある**（段 5 を再開するときに読む） |
| `claude/bold-snyder-da9713` | 後ろ回し蹴りの教育を物理 105（硬いつま先）で取り直し（判断 76） | 入れない。物理が 105 → 128 に変わり、教育の値は取り直しが要る。取り直しの手順と記録は枝の BOT_PDCA・`docs/arena/` にある |
| `worktree-agent-a673ba400064cee0a` | 転倒のプローブとテスト（`FallProbe`・`FallTests`、エネルギーは立っている間に入れる） | 入れない。物理が 112 → 128 に変わり、テストの期待値を取り直さないと緑かどうか分からない。取るなら 1 コミット（`426acabc`）を cherry-pick して全テストで確かめる |
| `worktree-agent-a8cbe495502a05f2a` | `CampaignBoxerProbe`（調査用 1 本） | 入れない。調べた結果は `BASE_BODY_PLAN.md` に反映済み |
| `codex/section-74`（ルートのワークツリーの枝） | `.spike_out.txt` 1 個だけ | 中身なし |
