# 指示書: オフラインの実況 B0「句を並べる（モデルなし）」（Codex luna 向け）

計画: [OFFLINE_COMMENTARY_PLAN.md](OFFLINE_COMMENTARY_PLAN.md) §4 の B0。ここに書いたことだけをする。触るのは新しいフォルダ `tools/commentary/b0/` だけ（`tools/commentary/bench/`・`chunks/` は読むだけ。直したい所があれば報告に書く）。

## 目的

先生の台詞を丸ごと引く A1 と違い、**句（息の区切り）をつないで新しい台詞を作る**。句の並びは数え上げ（n-gram）だけで決め、学習したモデルは使わない。言語モデル無しでどこまで滑らかに、場面に合った台詞が作れるかを測る。

## 試験台との口

`tools/commentary/bench/bench.py` の `Context` と `--engine 名=パス:クラス`（ファイルの中の説明を読む）。

```
py -3 tools/commentary/bench/bench.py --library media_tmp/commentary-corpus/pilot-20 --heldout media_tmp/commentary-corpus/pilot-20 \
   --heldout-bouts b3,b12,b18 --engines a1 --engine b0=tools/commentary/b0/b0.py:B0Engine --out media_tmp/commentary-bench/b0
```

- `B0Engine(library_items)`: `library_items` は試験台の引く元（`bench.Library.items`。各項目は `seat`・`org`・`text`（名前を `{red}`/`{blue}` にした台詞）・`f`（場面の特徴: `phase`・`types`・`down`・`busy`・`round`）・`actor`・`down`・`winner`・`pair`・`dossier`・`parts`・`techs`）。**試験台が引く元から外した試合（heldout）は入っていない**ので、これだけで学ぶ。
- `say(cx)` → `{"text": 空欄つきの台詞, "current": True}`。空欄の `{red}`/`{blue}` は**いまの試合のコーナー**で書く（`current: True`）。

## 作り方（最初の版）

1. **役で空欄を書き直す**: 引く元の台詞の `{red}`/`{blue}` を、その台詞の場面の**主**（`actor`。倒れている選手が 1 人なら倒れている側、試合後は勝者 — `bench.swap_corners` と同じ考え）を `{A}`、もう一方を `{B}` に置き換える。句をつなぐときは役のまま扱い、`say` の最後に、いまの場面の主のコーナーで `{A}`/`{B}` を `{red}`/`{blue}` に戻す。主が分からないときは A = red。
2. **句に切る**: K2 と同じ切り方（`tools/commentary/chunks/build.py` の `split_phrases` を import して使ってよい）。
3. **数え上げ**: 席ごと・団体ごとに、場面の段階（`f["phase"]`）と「直前の出来事の型」（`f["types"]` のうち 1 つ。代表の決め方は自分で決めて報告に書く）で条件をつけた
   - 最初の句の分布 P(句₁ | 席, 段階, 型)
   - 次の句の分布 P(句ₖ₊₁ | 句ₖ, 席, 段階)（句の 2-gram。数が少なければ段階を外した分布へ戻る。文末の印も句として持つ）
4. **作る**: `cx.rng` で最初の句を引き、文末の印が出るか 3 句になるまで次の句を引く。`cx.used`（この試合で言った台詞）と同じ文になったら引き直す（10 回まで。だめなら最後の物）。
5. **場面と食い違う句を避ける**: 部位（`bench.parts_in`）・技（`bench.techs_in`）を言う句は、`cx.parts`・`cx.techs` に無ければ選ばない。資料の事実（`bench.DOSSIER`）を含む句は使わない（A1 の結果で、資料の取り違えが誤りの多くを占めた）。
6. **決定的**: 乱数は `cx.rng` だけ。辞書やセットを回すときは並びを決めてから（同じ入力・同じ種なら同じ台詞）。

## 確かめ方と完了の条件

- `tools/commentary/b0/test_b0.py`（`py -3 tools/commentary/b0/test_b0.py` で直に走る形。pytest は無い）: 役の書き直しと戻し・2-gram のつなぎ・used の引き直し・食い違う句を避けること・同じ種で同じ台詞、を手作りの小さな項目で確かめる。
- 上の bench のコマンドが走り、表が出る（`--judge` は付けない。採点はこちらでする）。
- 報告（最後のメッセージ）に: 作ったファイル・表・作った台詞の例 15 個（場面の段階と一緒に）・決めたこと・できなかったこと。コミットはしない。
- Python が箱の中で動かないときは、そう報告に書く（こちらで走らせる）。
