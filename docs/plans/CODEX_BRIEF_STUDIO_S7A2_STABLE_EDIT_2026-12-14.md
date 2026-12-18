# Studio S7a2: 経路編集の安定化（動かない体・操作の自動確認・ハンドルのずれ）

前提: S7a（`docs/plans/CODEX_REPORT_STUDIO_S7A.md`、`StudioPunchScene.cs`、`StudioGame.MoveHandle`）。枝 `claude/studio-s7a` の上にそのまま積む。

実窓での確認（Claude）で分かったこと:
1. `move` scene で体が自分で歩いて画面を横切り、ハンドルも体に付いて動くので、マウスで掴めない。編集中は体が**その場に立ったまま**で、拳だけが経路を追う（プレビューの周期の再生）ようにする。足を固定する・位置を書き換える方法は軸（§1.1: 位置を直接書かない）に反するので、`StandGuard` 相当の指令（足を踏みしめる・移動指令ゼロ）で立たせる。体が流れる原因（踏み込み指令 StepIn の移動成分が体を押している可能性）を調べ、編集中はプレビューの移動指令を 0 にするなど、**指令側**で止める。
2. 打ち抜きのハンドルが経路の終点とずれて見えた。`PunchHandles.Through` は `Sweep`（反対側へ振り抜く量）を含まない一方、`PunchSpec.Evaluate` の終点は `Sweep` を引く。ハンドルと線の終点が**同じ点**になるよう直し（ハンドル ↔ Overshoot の換算も Sweep を考えて往復一致）、テストにする。
3. マウス操作の自動確認ができない（実窓の操作は承認が要る）。パイプ命令 `move_drag`（handle=windup|through|duration、to=体フレームの点か割合）を足し、窓の MoveHandle と**同じ関数**（Begin/Drag/End/保存）を通す。MCP `studio_edit_move` はすでにあるので、それと重ならないよう、`move_drag` は「ドラッグの経路全体をなぞる」テスト・診断用で良い（保存は End で 1 回）。
4. 保存が書かれることの確認: テストで、ドラッグ → ファイルが `moves/jab.move.json` に出来る・値が `PunchRanges` に収まる・`FighterWatcher` の再読み込みが 1 回だけ（ループしない）を確かめる。

## 守ること
- 試合の計算・版・ボットは触らない。種類での分岐を書かない。
- 変更は段ごとにコミット。報告 `docs/plans/CODEX_REPORT_STUDIO_S7A2.md`（やったこと・確かめたこと・残し）。途中で報告だけ書いて止まらない。テストは Studio / Move / FighterKit を分けて `--no-build`。
