# 引き継ぎ: ボクシングの TV 番組を作る（2026-12-19）

## 目的
最新の master（f31bd64e 系）で、団体・語りの型を変えたボクシング番組を複数作る。コードは変えない（札と動画だけ）。

## やったこと
札 3 枚を `tools/tvshow/cards/` に追加し、`tvshow.ps1 -Card <札>` で全段（下見 → 撮影 → 台本 → 声入れ → 結合）を回した。1 試合の撮影〜結合に約 10 分、1 番組 30〜35 分（この PC、直列）。
| 札 | 内容 | 語り | 結果 |
|---|---|---|---|
| `ivf-boxing-night-1219.json` | IVF 3 試合（軽量・中量・ヘビー級タイトル、belt） | prospective | 点検の警告なし |
| `wvc-boxing-tournament-1219.json` | WVC 準決勝 2 ＋ 決勝（belt） | llm（haiku） | b2 に「ずれ」1 件（1.5 秒） |
| `wvc-technicians-1219.json` | WVC 2 試合（albert–yoandry、marcus–dmitri） | prospective | b2 に警告 3 件（下記） |

## 採否・未解決
- テクニシャン b2: 解説が「打撲」（165 s）と「85%」（201 s）を言っている（言わない言葉の違反）。台詞のずれ 1 件（177 s）。公開前に直す。
- 映像は各番組のコマを目で確認済み。音声は聞いていない。

## 次にやること / 再開の順
1. b2 の語りを書き直す: `powershell -File tools\tvshow\tvshow.ps1 -Card tools\tvshow\cards\wvc-technicians-1219.json -Stage write`（新テイク。prospective の場合は prospective-b2 を作り直す）→ `-Stage dub` → `-Stage package`。
2. 音を聞いて確かめる（書き起こし or 再生）。
3. 版が変わったら `-Force` で撮り直し（種は版つきで card.resolved.json にある）。

## 場所
- 元データ: `media_tmp/tv/<札の名前>/`（git の外）。確認用のコピー: `E:/repos/ClaudeProjects/vgv-media/tv-boxing-shows-1219/<番組>/`（broadcast_part*.mp4 と b*.sheet.png）。
- 枝: `worktree-tv-boxing-shows`（master f31bd64e から。コミットは札と本書だけ）。

## 追記: テクニシャン b2 の語りを直した（2026-12-19）
- 原因は入力: 解説に渡す生の情報の見出しが「臓器の打撲 …%」「意識 85%」で、解説がそのまま口にした。`prospective/run.js` で「臓器の内側の傷み」「/100」へ言い換えた（言ってはいけない言葉を入力にも置かない）。
- b2 を新しいテイクで書き直し（`run.js --fresh`）→ dub → package。`tvlint`（声入れ後のずれの検査つき）は「点検 OK」（違反 0・ずれ 0）。動画は `vgv-media/tv-boxing-shows-1219/wvc-technicians-1219/`。音声は聞いていない（コマと台詞の書き起こしで確認）。
