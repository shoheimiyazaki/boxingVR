# S1 実装報告（Claude が実装。Codex は利用制限で停止中だったため）

- 枝: `claude/studio-s1`（土台 `codex/studio-s0`）。コミット: `4ba8fa7d`（窓・つなぎ・MCP の道具）、`465232aa`（fighter_edit の自動合わせ・テスト・文書）。
- やったこと: `games/MiniRing.Studio`（vgv-studio）。stand 場面（`StepStage` で構えて立つ。台は `RingLayout.BalanceStage`）・回せるカメラと 1/2/3 の向き・背丈の物差し・`fighter.json` の見張り（200 ms）と厳しい読み込み・変わった部位の黄色い枠（1.5 秒、描画だけ）・失敗時は前の体のまま赤で理由・活動の流れ（最大 8 行）・名前付きパイプ（`CurrentUserOnly`、起動ごとの合言葉、`session.json`）。MCP: `studio_open`・`studio_status`・`show`・`narrate`・`capture`、`--studio auto|always|never`、他の道具を呼ぶと窓へ自動 1 行。`fighter_edit` は体格の編集で紹介の身長・体重を自動で合わせる（S0 では同じ edits に書く必要があり、エージェントには不便だったため）。
- 完了の条件:
  - 窓で体格を 3 回変える動画（身長 1.08 → 腕 1.15 → 筋肉 1.2）を gdigrab で撮り、`tools/sheet.py` で並べて見た: 体が替わり、全身・腕の黄色い枠が出て 1.5 秒で消え、左に活動の流れが積まれる。範囲外の値（身長 99）は書かれず窓は変わらない。ファイルを壊すと赤い「読み込めません（前の体のまま）」が出て落ちない。動画: `%TEMP%\s1.mp4`（リポジトリの外）。
  - 配布の形: 両方を `-r win-x64 --self-contained true` で同じフォルダへ publish し、PATH を Windows システムだけにして `vgv-fighter mcp` から new → `studio_open`（vgv-studio が起動）→ show → edit ×3 → status が通った。
  - テスト: `StudioWindowTests` 7 件（合言葉・実パイプ・部位の比べ・枠・壊れたパッケージ・見張りの間引きと例外・活動の流れ）と、`FighterKit*` 既存を含め 45 成功・1 スキップ・失敗 0。速い段全部・全テストは未実行。版は上げていない。
- 残したこと・判断:
  - `capture` は窓の画素そのものではなく、表示中のファイターを画面外で描く（S0 の `fighter_render` と同じ）。窓の画素の取得は未実装。
  - stand には相手（組み込み 1 人）も向かい合って立つ（`BoxingGame` が 2 人を要るため）。S4 でダミーに替える。
  - 窓の相手との位置の関係で「正面」は斜め（相手が正面にいる）。
  - `show` の `scene` は stand だけ。`always` モードは未確認。
  - コードレビュー（別の目）は未実施。次の Codex か私が S2 の前に行う。
