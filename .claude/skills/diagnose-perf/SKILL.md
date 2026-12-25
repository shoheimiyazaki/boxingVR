---
name: diagnose-perf
description: 物理・描画の速さを調べる・直すとき（perf・remote-perf.sh・StepProfile・--frames-csv・--trace・gpu-probe・ladder・simplify）。フレームが重い・カクつく・平均や p99 が予算を超えた、ある場面だけ遅い、最適化の前後を比べる、結果を変えない最適化を確かめるときに使う。
---

# 速さを調べる・直す

決まり（docs/PERFORMANCE.md §1）: 結果を変えない最適化は、計測の有無で同じ結果・前の版と同じ最終チェックサム・動画の PSNR が inf。速さの数は raytrek で取る（この PC は他の作業で揺れる）。Arena は `dotnet run --project games/MiniRing.Arena -c Release --`（以下 `...`）。

## 1. 症状から

| 症状・問い | 最初に | 次に |
|---|---|---|
| どの処理が重いか | `... perf --scene fist\|katana\|vfc2\|royale --seconds 40 --seeds 1,2 --out docs/perf/<名前>.md` | 表の「重い 1%」「重い上位 24」の列で、平均でなく山を見る |
| 山のフレームで何が起きていたか | 同じ表の「重い上位のフレームと、その時の試合」（出来事・いちばん重い枠・GC） | 出来事のある山 → その時刻を `hitlog`（当たりの中身）と `video --from` で。空の山 → 暖機（`--warm`）・GC（`--alloc 1`）・ラウンドの作り直し |
| 武器の自傷の山 | `... perf --scene katana --trace 種:始め-終わり`（握った刃と体の位置） | `selfcuts`・`selfpath`（diagnose-hits スキル） |
| 当たりの種類ごとの費用 | `... ladder --mode run --rungs cut,clash,self-through` | `perf` の「組の種類ごとの内訳」 |
| 最大だけ重い（1 周目は重く、同じフレームの 2 周目は軽い） | `perf` の「1 周目の重い上位 10」の表（既定で出る）→ `--jit 1` | 初めて通るコードの JIT。名前の道を `GameWarmup` の試合に足す（docs/PERFORMANCE.md §16 の 10） |
| 割り当て・GC | `... perf --alloc 1` | 枠ごとの KB/フレーム の多い所 |
| GPU | `dotnet run --project tools/gpu-probe -- latency\|bits\|serial`、`MINIRING_GPU_TRACE=1` | docs/PERFORMANCE.md §10 |
| フレームごとの生の数 | `--frames-csv x.csv`（枠・数える量・`time_s`・`events`） | 表計算・py で山の前後を見る |
| 遊ぶ画面の 1 フレーム（CPU・GPU の段と p99・場面の写し・試合が実時間から遅れた量） | `miniring-desktop --profile fist\|katana\|vfc2\|royale [--venue restaurant] [--seed 1] [--profile-seconds 40]`、VR の描画は `miniring-vr --profile-headless [--profile-katana] [--venue x] [--eye-size 2064x2208]`（HMD なし） | 「dropped behind real time」が 0 でなければ、画面は滑らかでも試合が遅く流れている。他の作業が動いている PC の値は使わない |

## 2. 最適化の手順

1. 前の版で `bash tools/remote-perf.sh docs/perf/<名前>.md --rev <前のコミット>`、今の枝で同じく（1 種 1 プロセス）。
   - 最大・p99 は `--warm game`（ホストの起動の暖機と同じ）で見る。付けないと、初めて通るコードの JIT（1 フレーム 10〜30 ms）が山に混ざる。`remote-perf.sh` の既定は付いている。
   - 手元で山を比べるときは、同じ試合を 3 回回して `--frames-csv` のフレームごとの最小を取る（割り込みの山が消える）。
   - 基準の PC は raytrek（i7-11700K、遊ぶ PC の下限。`remote-perf.sh` の既定）。上限は `docs/perf/budget.json`（`perf --budget`。超えたら終了コード 3。空くまで待ち、重なったら測り直す。それでも重なった場面があれば 4 で、時間は比べに使わない。`--rounds 3` で 3 回）。統合の前に見る。
   - 合否は「枠の計測なし、切り替えを除く」の行で見る（計測そのものの時間が、物の多い会場と 6 人では無視できない）。枠の表は、どこが重いかを探すためだけに使う。
   - 枠の表に出ない細かい無駄（lock・毎歩の写しや消去・検証のやり直し）は、`dotnet-stack report -p <自分の perf の PID>` を繰り返して呼び出し元を数えると見つかる（止まりやすい所に偏るので、直した後は必ず時間で確かめる）。
   - 描画の詰め（`--render 1`）だけの最適化は、描くデータの要約（セル・テクセルのハッシュ）を前後で比べる。試合のチェックサムは描画の違いを見ない。
2. `perf` の終了コードが 1（計測の有無でチェックサムが違う）なら、計測の枠が試合を変えている。前の版と最終チェックサムが違えば、結果を変えている: diagnose-divergence スキル（`statedump` を両方の版で撮って `statediff`）で最初にずれた歩と体を見る。
3. 結果を変える単純化を採るなら、版を上げ（bump-version）、試合が壊れていないこと（試合の面白さ・`motionaudit`・`hitlog` の数）を比べて、DEBT に書く。
4. 前後の表を docs/PERFORMANCE.md の節へ（日付と、山がどう変わったか）。
