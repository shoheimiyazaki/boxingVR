# Codex への指示書: スタジオ S4 — スパーリング

先に共通の決まり [CODEX_BRIEF_STUDIO_2026-12-11.md](CODEX_BRIEF_STUDIO_2026-12-11.md) と計画 §3.6 を読む。操作は CLAUDE.md §2 と `docs/INTENT_CONTROL.md`。枝 `claude/studio-s4`（`claude/studio-s3` から）。

## 目的

作ったファイターを、名簿のキャラ・自分の他のキャラ・無抵抗のダミーと戦わせて見る。ユーザーが自分で操作して相手をすることもできる。

## やること（優先順）

1. **場面 `spar`**: 試合と同じ `BoxingGame`（リング・ラウンド・判定）で 2 人。赤 = 作っているファイター、青 = 相手。
2. **ダミーの段階**（入力元だけが違う。体は普通。§1.5）: `still`（構えて立つだけ）・`guard`（ガードを上げ続ける）・`evade`（今の回避の表で避けるだけ、打たない）。`games/MiniRing` に入力元として置き、S3 の dummy もこれを使う形にまとめる。
3. **ユーザーの操作**: 窓の中で片方（既定は青）をキーボード / パッドで動かせる。デスクトップ版の意図操作（`IntentKeyboardControl`・`GamepadIntent`）をそのまま使う（Desktop にしか無ければ `games/MiniRing` へ移す。振る舞いは変えない）。操作の切り替えキーと案内を画面に。
4. **MCP の道具 `spar(red, blue, seconds=30, seed=1, dummy?)`**: 窓では生で流し、結果（勝敗・得点・ダウン・部位の損傷の要約・チェックサム）を返す。ユーザーが操作した試合は記録（`.mrrep`）をユーザーのフォルダの `studio/spars/` に残し、エージェントが `fighter_debug`（bottrace / hitlog）でその記録を読めるようにする（今の `fighter_debug` に `--replay <file>` を足す）。
5. **板**: 試合中、S2 の呼吸と循環の鎖と S3 の J のポップアップ・力の色がそのまま効く。
6. **テスト**: ダミーの 3 段階がそれぞれの振る舞い（`still` は打たない・`guard` は手が頭の前・`evade` は打たない）・ユーザーの操作の記録が再生でビット単位に同じ（`ReplayTests` と同じ形）・頭なしの `spar` と窓の `spar`（同じ種・入力なし）が同じチェックサム。

## 完了の条件

- 作ったファイター vs 名簿のキャラ、vs ダミー（3 段階）の動画を撮って並べて見る。キーボードで操作した試合を 1 本撮る（自動の入力を流してもよい。その場合は記録から再生した物）。見えた物を報告に。
- 速い段のテストが通る。版は上げない。

## 触ってよい所

`games/MiniRing.Studio/**`・`games/MiniRing.FighterKit/**`・ダミーの入力元（`games/MiniRing` の新しいファイル）・Desktop から移す操作の部品・テスト・文書。

## 報告

`docs/plans/CODEX_REPORT_STUDIO_S4.md`。
