# S7c 指示書: 経路を直した結果の手応え（J の変化）と元に戻す

前提: 枝 `claude/studio-s3b` の上に新しい枝 `claude/studio-s7c`（ワークツリー `.claude/worktrees/studio-p1a` のまま、枝だけ切る）。必ず先に `docs/plans/FIGHTER_STUDIO_PLAN.md` の S7 行、`CODEX_REPORT_STUDIO_S7A*.md`、`S7B` を読む。CLAUDE.md の軸（§1.1〜1.8、場合分けしない・物理から出す）を守る。Physics/Logic/Body の版は上げない。`Bots/` の判断は変えない。

## 完了の条件
1. `studio_edit_move`（と窓の `move_drag`）の返事に、**直す前と後のジャブの測定**（サンドバッグ 1 発: 拳の最高速さ・当たりの運動量 J・有効質量。S3b で入った `impact mass` を使う）と差を入れる。測りは同じ種・同じ体・同じ場面で 2 回（`play` の測定を再利用。新しい測り方を作らない）。
2. 窓の move 場面に、直近の編集の前後の J を 1 行で出す（例「J 12.3 → 13.1 (+0.8)」）。
3. `studio_undo_move`（MCP）と窓のキー（Ctrl+Z）で直前の経路の保存を元に戻す（moves/<名>.move.json を前の内容へ、無かったなら削除）。履歴は窓の中の最大 20 件、ファイルに履歴を足さない。
4. テスト: 測定の前後が返る・差が符号つきで正しい・undo で内容がバイト単位で元に戻る・無かったファイルは消える・履歴 20 件を超えると古いものが落ちる。`Studio` / `Move` / `FighterKit` を分けて回し、失敗 0。

## 決まり
- 窓を起動する確認は `--root C:/Users/smiya/AppData/Local/Temp/s6v/roster` を付ける（付けないと古い session.json を見る）。キー入力の自動送出（SendKeys / AppActivate）は使わない。
- テストは重いので dotnet を同時に何本も回さない。`--no-build` で分けて回す。
- 終わったらコミットし、`docs/plans/CODEX_REPORT_STUDIO_S7C.md` を書いてそれもコミットする（untracked のまま終えない）。プッシュ・master への操作はしない。
