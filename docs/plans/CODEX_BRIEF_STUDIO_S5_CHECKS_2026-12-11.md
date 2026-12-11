# Codex への指示書: スタジオ S5 — 単体の確かめとドリルの一覧

先に共通の決まり [CODEX_BRIEF_STUDIO_2026-12-11.md](CODEX_BRIEF_STUDIO_2026-12-11.md) と計画 §3.7、`docs/FIGHTER_KIT.md` の `check` の節を読む。枝 `claude/studio-s5`（`claude/studio-s4` から）。

## 目的

ファイターの各機能（立つ・技が届く・自傷しない・決定的・短い試合・守り）を一覧で回し、駄目な所の場面へすぐ飛べるようにする。

## やること（優先順）

1. **`check` の結果に場面を持たせる**: 今の `check` の各項目（schema・load・stand・techniques・self-weapon・determinism・bout）の結果に、その項目を再現する場面（場面の種類・種・秒・相手・技）を足す（JSON の封筒の `result` の中。スキーマの版を上げるなら `vgv-fighter-kit/2` にせず、項目を足すだけで互換を保つ）。
2. **ドリル**: `check` に、1 つの技だけを同じ相手の同じ構えへ繰り返すドリル（今の attacklab の形）と、同じ拳に対して 1 つの守りだけを繰り返すドリル（guardlab の形）を足す。Arena にしか無い物は `games/MiniRing` へ移す（Arena は移した物を呼ぶ）。結果は技ごと / 守りごとの当たる率・J・避けた率。
3. **窓の一覧（場面 `checks`）**: 項目を緑 / 黄 / 赤で並べる。項目をクリックすると、その場面を窓で再生する（S3・S4 の場面を使う）。走らせている間は進みを出す。
4. **MCP の道具**: `fighter_check` に `scenes: true` を足す（場面を返す）。`studio_play_scene(scene)` で、エージェントが「この赤の場面を見せて」とできる。
5. **テスト**: 各項目の場面を頭なしで再生すると、同じ結果（同じ数）になる。ドリルの数が Arena の同じドリルの数と同じ（移す前と後で一致）。

## 完了の条件

- わざと壊したファイター（例: 腕を極端に短くして技が届かない）で一覧に赤が出て、クリックでその場面が流れる動画を撮って並べて見る。見えた物を報告に。
- 速い段のテストが通る。版は上げない。

## 触ってよい所

`games/MiniRing.Studio/**`・`games/MiniRing.FighterKit/**`・Arena から移すドリルの部品（`games/MiniRing` へ）と Arena の呼び出しの付け替え・テスト・文書。

## 報告

`docs/plans/CODEX_REPORT_STUDIO_S5.md`。
