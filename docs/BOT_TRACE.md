# bottrace: ボットの判断の記録

`BoxerBot` が「なぜそう選んだか」を、1 歩ごとに残す道具。調べるたびに書いていた使い捨ての Probe（`FinishProbe`・`DrillCompareProbe` など。`ProbeState`・`Plan`・`Opening`・`Danger`・`PunchOf` や `_read` のリフレクション）の代わり。

## 軸との関係

- **読むだけ**（CLAUDE.md §1.6）: 付けても外しても、ボットの判断・乱数の消費の順・数値はビット単位で同じ。記録は、すでに求めた値を写すだけで、乱数は引いたあとに写す（`BoxerBot.Draw` は今までと同じ 1 回を引く）。`BotTraceTests` が、付けた試合と付けない試合の `StateChecksum`・胸の位置と速さが一致することを確かめる。版（`LogicVersion`・`PhysicsVersion`）は上げない。
- 受け口は `BoxerBot.Trace`（`IBotTraceSink`、既定 null）。null のときの追加の仕事は、記録の口ごとの null の確かめ（と守りの関門で 1 回の名前の文字列）だけ。
- 時刻は試合の時刻（その歩の終わり。`balance`・`motionaudit`・`hitlog` と同じ）。ボットの中の時計は、ダウンの数え・休み・ラウンドの作り直しで試合の時刻とずれるので、コマンドが歩ごとに試合の時刻を付け直す。
- 取り込みの前後で `statedump --scene bout` を 3 試合 × 30 秒撮って `statediff` で比べ、全部の歩のチェックサムが一致した（2026-12-02。記録の口を足しても試合は同じ）。

## 使い方

```
dotnet run --project games/MiniRing.Arena -c Release -- bottrace [--red champion] [--blue swarmer] [--who red|blue] [--seed 1] [--seconds 12] [--from 3 --to 6] [--replay x.mrrep] --out media_tmp/bottrace/<名前>
py -3 tools/bottrace.py media_tmp/bottrace/<名前>.bottrace.jsonl [out.png] [--from --to]
```

- `--red`・`--blue` は教科書の名前だけ。名簿のキャラは `vgv-fighter debug bottrace --red <id> --blue <id>`（docs/FIGHTER_KIT.md §5.4）。
- 場面は `balance --scene bout`・`motionaudit` と同じ作り（赤 = `--red` のスタイル、青 = `--blue` のカタログ、コーナーから）。同じ種・引数なら同じ試合なので、`bottrace` で見つけた時刻を、そのまま `motioncard`・`balance` で見られる（末尾の「次に見る」にコマンドが出る）。
- `--who` で、赤か青のどちらのボットを見るか。`--replay` なら記録をなぞりながら（`GroundStriker` に包まれていても中の `BoxerBot` を見る）。
- `--from`/`--to` は書き出す区間だけを絞る（試合は最初から回す。ボットの時計は Read の dt の和）。

## 何を記録するか

`.bottrace.jsonl`（1 行 1 件、時刻順）:

| `type` | 中身 |
|---|---|
| `step`（Read 1 回 = 物理の 1 歩） | `dist` 届く間合い [m]・`reach`・`distR` 腕の長さ倍・`desired` 足の運びが目指した距離（腕の長さ倍）・`rest`（休む度合い）・`danger`・`opening`・`plan`（戦略の層の距離・手数・得・脅威・急ぎ。層が無ければ null）・`defending`/`attacking`/`wantAttack`・`defense`（守りの技）・`combo`/`comboStep`・`kick`・`elbow`・`cooldown`・`stamina`・`faint`・`forecast`（相手の読み: 確からしさ・体の手がかり・来そうな手と種類。`OpponentRead.Predict` は読むだけの関数なのでそのまま） |
| `choice`（乱数で選んだ所 1 回） | `kind`・`t`・`context`・`candidates`/`weights`・`draw`（引いた乱数）・`chosen`・`likelihood`（選んだ結果の起きやすさ） |

`choice` の種類:

- 重みつきの選択: `defense`（context = 来る拳の種類。候補はすべての守りと、スタイルの好み × 効き目の重み）・`combo`（context = `table` か `finish-table`。重みは累積の表から戻したもの）・`kick`・`elbow`。`draw` は合計を掛ける前の 0..1。守りが全部 0 のときは引かず、`draw` は null・`chosen` は `None`（候補の外）。
- 確率の関門（`kind` が `gate:`）: `p` と `draw` を比べ、`draw < p` なら `pass`、そうでなければ `fail`（コードの `>=` で書かれた関門でも `pass`/`fail` は `draw < p` で統一）。`gate:defense-rate`・`counter-rate`・`throw-rate`・`kick-rate`・`elbow-rate`・`clinch-rate`・`stop-jab`・`range-guess`・`finish-table`。

`.bottrace.txt`（要約）: 選択の種類ごとの回数と結果の内訳、間合い（実際 − 目指した の平均と p95）、守り・攻め・蹴り・肘の時間の割合、休む度合い・危険度・開きの平均、**起きにくかった選択**（`likelihood` の低い順の上位 8）。

## 読み方

- 守らなかった、近づかなかった、など「なぜ」から入る: 時刻の近くの `gate:defense-rate` の `p` と `draw`、直前の `step` の `forecast`・`danger`・`desired` と `distR` の差を見る。
- 起きにくい選択が続くなら、乱数のめぐり。重みの表が偏っているなら、教育（BotStyle）の値を疑う。
- 絵（`tools/bottrace.py`）: 上から 間合い（青の塗り = 守り、下の赤 = 攻め）・危険度/開き/休む度合い/スタミナ・選択の帯・相手の読み。

## 限界

- 記録するのは `BoxerBot` の判断だけ。武器のボット（剣士・棒術など）・`IntentControl`・`GroundStrike` の判断は取らない。
- 乱数のうち、技の細部（狙う点・手の形・頭のゆらぎ・円を回る向き・ピボット・読みの当たり外れ `ReadGuard`・`ExitAfterCombo`）は記録しない（足すには `Draw` に通す）。
- `forecast` は最も来そうな 1 つの拳の見込み。拳ごと（左右・種類ごと）の確からしさの表ではない。
- 1 歩 1 件なので、長い試合では jsonl が大きい（12 s で数 MB）。`--from`/`--to` で絞る。
