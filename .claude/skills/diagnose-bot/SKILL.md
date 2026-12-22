---
name: diagnose-bot
description: ボット・技・教育を調べる・磨くときの道具の使い分けと順番（bottrace・league・rosterleague・attacklab・punchlab・finishlab・drill・basics・formlab・cmatune・fistmatch・noiselab・excitement・Probe）。ボットが技を出さない・当たらない・守りが効かない・相手の読みがおかしい・間合いが合わない、教育や BotStyle を変えても効かない、試合の流れ（戦略の層）を見るとき、ボットの判断を変える前と後に使う。
---

# ボットと技を調べる・磨く

順番は **1 つの判断（bottrace）→ 1 つの技（ドリル）→ 実戦（リーグ）**（CLAUDE.md §6「全部を同時に変えて原因が分からない」）。数で決め、最後に動画（verify-visual）。

**どこが悪いか分からないうちは、先に diagnose-strikes**（`py -3 tools/swinggeom/strikes.py --pairs A:B`: 全部の打ちを読み、攻め・受けがどの段で失敗したかを数える。武器のボットも読める）。段が分かってから下の道具で中を見る。

Arena は `dotnet run --project games/MiniRing.Arena -c Release --`（以下 `...`）。

## 1. 症状から

| 症状・問い | 最初に | 次に |
|---|---|---|
| 時刻 t になぜその手を選んだか（選ばなかったか） | `... bottrace --red A --blue B --seed N --from t-2 --to t+1 --out media_tmp/bottrace/<名前>` → 絵 `py -3 tools/bottrace.py <名前>.bottrace.jsonl` | 選択の候補と重み・引いた乱数・関門（rate）の通過。同じ試合の動きは案内の `motioncard`、体は `balance` |
| 技 X を出さない | `league` の技の表（手数が 0 か） | `bottrace` の選択の数（その技が候補に入っているか・重みが 0 か・関門で落ちているか） |
| 間合いが合わない・詰めない / 離れない | `bottrace` の「実際の距離 − 目指した距離」と戦略（d*・Tempo） | `rangelab`・`maailab`（技ごとの得意な距離） |
| 技が当たらない・遅い・弱い | diagnose-strikes の攻めの段（命令が届かない / 体が行かない / 受けられた）→ `attacklab` / `punchlab`（経路ごとの時間・エネルギー） | `finishlab`（外れた向き）、`motioncard --hit N`、当たりの中身は `hitlog`（diagnose-hits） |
| 守り・回避が効かない | diagnose-strikes の受けの段（決めていない / 遅い / 置き所）→ `drill`・`basics --punch 2 --slot Duck --cue 0,0.04` | `formlab`（回避の形）、`bottrace` の守りの選択と相手の読み（読めていたか・どの守りを選んだか） |
| 相手の読みがおかしい | `bottrace` の「相手の読み」の帯と、相手の実際の打ち始め（`hitlog` の時刻） | `PredictionProbe`・`AnticipationProbe` |
| 教育・BotStyle を変えても効かない | `rosterleague --ab on --set K=v`（使わなかった種で比べ直す） | `bottrace` を前後で撮り、選択の数・間合いの差を見る。`motioncard --tune textbook\|trained` |
| 拳の値・守りの値を磨く | `cmatune --target punch:2`（使わなかった種で比べ直す） | `fistmatch --compare`、`noiselab`（差を言うのに要る標本の数）、`defconfirm` |
| 試合の流れ・面白さ | `excitement`（出来事と見どころ） | `excitementleague` で A/B |
| 変えたら試合が思わぬ所で変わった | diagnose-divergence スキル（`statedump`・`statediff`） | 最初にずれたのが片方の選手の体全部なら、`bottrace` を前後で撮り、最初に違う選択を探す |

## 2. 判断を変えるときの手順

1. 前: `strikes.py`（段の数）と、関わる場面を `bottrace`（判断の数）と `league` / `rosterleague`（勝率・技の表）で撮る。種を 2〜3 つ。
2. 変える（値は BotStyle / キャラのファイル、判断の式は BoxerBot。版は bump-version で `LogicVersion`）。
3. 後: 同じ引数で撮り（`strikes.py --before <前の場所>` が差と区間を出す）、選択の数・間合いの差・勝率を並べる。1 つの種・1 つの相手だけで採らない（CLAUDE.md §1.8、`PairedEvaluation.Confirm` → `docs/arena/confirm.jsonl`）。
4. `docs/BOT_PDCA.md` に 仮説 → 測った結果 → 採否。動画は verify-visual。

## 3. 限り

- `bottrace` が記録するのは `BoxerBot` の判断（守り・コンボ・蹴り・肘・関門）。武器のボット（SwordBot）・意図の操作・倒れた相手への攻め・細かい乱数（狙い点・手の形・頭の揺れ）はまだ記録しない（docs/BOT_TRACE.md）。武器のボットの打ちは diagnose-strikes で読む。
