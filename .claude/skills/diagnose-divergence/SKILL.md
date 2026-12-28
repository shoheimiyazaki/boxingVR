---
name: diagnose-divergence
description: 試合の結果・チェックサムが思わぬ所で変わったときに、どこで・何が分かれたかを突き止める（statedump・statediff・CharacterSamenessProbe・run.cmd verify・ReplayTests）。結果を変えないはずの変更（最適化・整理・描画）で perf のチェックサムが変わったとき、マージや調整で勝敗が変わったとき、ReplayTests・BotExecutionBaselineTests が落ちたとき、記録の再生が「DIVERGED」になったとき、CPU と GPU で違うときに使う。
---

# 試合がどこで分かれたかを突き止める

試合は決定的（CLAUDE.md §1.6）なので、2 本の違いは「最初にずれた歩」と「最初にずれた体・欄」で言える。推測で説明しない。Arena は `dotnet run --project games/MiniRing.Arena -c Release --`（以下 `...`）。

## 1. どの道具から

| 起きたこと | 最初に | 次に |
|---|---|---|
| 結果を変えないはずの変更で `perf` が終了コード 1（計測の有無でチェックサムが違う） | 計測の枠の中で試合の値を変えている所（`StepProfile` の分岐）を探す | 同じ場面の `statedump` を計測の有無で… は取れないので、`--trace` の窓で読む |
| 前の版と今の版でチェックサムが違う（最適化・整理） | 前の版のワークツリー（master など）と今の枝で `... statedump --scene katana --seed 1 --seconds 20 --out <枝>.tsv` | `py -3 tools/statediff.py master.tsv branch.tsv` → 最初の歩に `--full-from N-1 --full-to N` で撮り直して欄の値 |
| マージ・調整で、どの組の試合が変わったか・結果を変えないはずの変更が本当に変えていないか | `bash tools/remote-same.sh`（2 つの版を tower32 で組み、名簿・武器・会場の 20 場面を比べて、違う場面の名前と最初にずれた行を出す） | 変わった組を `statedump --scene bout --red … --blue …`（キャラの組なら試合を記録して `--replay`）で前後に撮って比べる |
| `ReplayTests` が落ちる・記録の再生で「DIVERGED at step N」 | `run.cmd verify x.mrrep`（60 歩ごとの照合で分かれた辺り） | 記録を撮った版と今の版で `statedump --replay x.mrrep` を撮って歩の単位で比べる |
| `BotExecutionBaselineTests`（同じビルドで 2 回） が落ちる | 同じビルドで同じ引数の `statedump` を 2 回撮って比べる（ずれるなら試合の中に時計・スレッドの順・種なしの乱数がある） | ずれた体を触る処理の、静的な状態・辞書の列挙の順・並列を探す |

## 2. 読み方（docs/STATE_DIFF.md）

- 最初にずれた組が 1 つの体 → その歩でその体に力を足す・当てる・削る処理。片方の選手の体が全部 → その選手の入力（ボットの判断・乱数）: `bottrace` を両方で撮って最初に違う選択を探す。`fighter`・`face`・`hand` から → 当たり・材料: `hitlog` でその時刻を見る。
- 差が数 ULP → 計算の順序・融合の違い（最適化の多くはこれ）。数百万 ULP → 別の分岐を通った。
- 原因が分かったら: 結果を変える変更なら版を上げる（bump-version）。変えてはいけない変更なら直す（期待値を書き換えて合わせない）。

## 3. 注意

- 2 つの版を比べるときは、それぞれのワークツリーでビルドして撮る（他のセッションのワークツリーには書かない。自分の枝の前の版は `git worktree add` を自分のワークツリーの下に作るか、統合役に頼む）。
- `statedump` は 1 歩ごとに約 100 行。長い試合は `--every 60` で当たりを付けて、その辺りを `--every 1` で撮り直す。
