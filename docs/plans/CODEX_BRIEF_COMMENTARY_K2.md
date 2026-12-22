# 指示書: オフラインの実況 K2「句と空欄」（Codex luna 向け）

計画: [OFFLINE_COMMENTARY_PLAN.md](OFFLINE_COMMENTARY_PLAN.md) §3.3。ここに書いたことだけをする。ゲームの C#・`tools/tvshow/`・`tools/commentary/corpus/` は触らない。

## 目的

LLM の先生が言った台詞（学習のデータ）を、**息の区切りの句**に切り、**状態から分かる名前・部位を空欄**にして、同じ句をまとめた辞書を作る。この辞書を、後の案（A1 引き出し・B0 句の並び・B1 句の番号）が共通で使う。

## 入力（読むだけ）

コーパスのフォルダ（例 `media_tmp/commentary-corpus/pilot-20/`。作業中に `corpus-200/` も増えていく）:

- `corpus-state.voiced.jsonl`: 声に出た台詞。1 行 = `{seat, start, end, text, said, cutBy, excited, bout}`。`cutBy` が空でない台詞は途中で切れている（`said` が断片）。
- `corpus-state.jsonl`: 呼び出しごとの `{bout, n, t, seat, kind, reply, cost, state}`。`state.hits[]` に当たった部位（`region`・`zone`）、`state.events[]` に出来事。
- `bN.events.json`: 試合ごとの `red`・`blue`（呼び名）・`redDossier`・`blueDossier`（1 行目の「—」の前に本名、括弧の中に呼び名）。
- 部位の言い方: `games/MiniRing/Commentary/BodyWords.cs` の文字列（`{side}` は「左」「右」）。

## 作るもの

`tools/commentary/chunks/`（新しいフォルダ）に:

1. `build.py <コーパスのフォルダ>... --out <出力のフォルダ>`
   - 使う台詞: `cutBy` が空の台詞の `text`。切れた台詞は数えるだけで使わない。
   - **空欄**: 赤・青の呼び名と本名（姓・名それぞれも）を `{red}`・`{blue}` に。部位（BodyWords の言い方。`{side}` を左右に展開して長い順に当てる）を `{part}` に。数（「二十四勝」「24センチ」の数字・漢数字）は空欄にしない（決まった値の句として残す）。
   - **句に切る**: 「、」「。」「！」「？」「…」の後ろで切る（記号は句に含める）。空白は句の前後から外す。1 字だけの句（「あ、」など）も句として残す。
   - **まとめる**: 空欄を入れた後の文字が同じ句を 1 つにする（全角半角・空白の違いは揃えてから比べる）。
   - 出力:
     - `chunks.jsonl`: 1 行 = `{id, text, slots: ["red", ...], count, seats: {announcer: n, commentator: n}, phases: {round: n, ...}, excited: n, bouts: n}`（`phases` は、その句を含む台詞を言ったときの状態の段階。台詞の `start` に一番近い前の呼び出しの `state.phase` を同じ試合・同じ席から引く）。`id` は数の多い順に 0 から。
     - `lines.jsonl`: 1 行 = `{bout, seat, start, excited, text, chunks: [id...], values: {red: "...", part: "..."}}`（`values` は空欄に入っていた元の文字）。
     - `summary.md`: 台詞の数・切れて外した数・句の種類の数・延べの数・上位 20 句・「上位何種類で延べの 50 / 80 / 90 % になるか」・空欄を 1 つ以上含む句の割合・1 回しか出ない句の割合。
2. `test_build.py`（`py -3 -m pytest tools/commentary/chunks`）: 名前の空欄（呼び名・本名・姓だけ）・部位の空欄（左右つき）・句の切り方・まとめ（全角半角）・切れた台詞を外すこと・`phases` の引き方を、小さな手作りの入力で確かめる。

## 決まり

- Python 3 の標準ライブラリだけ（pytest は可）。乱数を使わない（同じ入力なら同じ出力。出力の並びも決める）。
- コードの注釈と出力の見出しは日本語。調整値（例: 句を切る記号）はファイルの先頭の定数に、意味を添えて置く。
- 入力が欠けていたら（ファイルが無い・行が読めない）、何がどこで欠けたかを言って止まる。黙って飛ばさない。

## 完了の条件

- `py -3 -m pytest tools/commentary/chunks` が通る。
- `py -3 tools/commentary/chunks/build.py media_tmp/commentary-corpus/pilot-20 --out media_tmp/commentary-chunks/pilot-20` が走り、`summary.md` ができる。
- 報告（最後のメッセージ）に: 作ったファイル・summary.md の数字・迷って決めたこと・できなかったこと。コミットはしない（こちらで確かめて取り込む）。

## 直し 1（2026-12-19、最初の版を見て）

最初の版の出力で、次の誤りがあった。直して、同じ完了の条件で確かめる。pytest はこの PC に無いので、`test_build.py` を `py -3 tools/commentary/chunks/test_build.py` で直に走らせて全部のテスト関数を呼べるようにする（末尾に `if __name__ == "__main__":` で test_ で始まる関数を全部呼び、通った数を出す）。

1. **呼び名の短縮**: 「ザ・ハンマー」は台詞では「ハンマー」と呼ばれる。呼び名と本名を「・」と空白で区切った各部分（2 字以上）も名前として空欄にする。ただし「ザ」「エル」「デ」のような冠詞・前置詞だけの部分は外す（先頭の定数に並べる）。`"ザ・ハンマー"` のような引用符も外して比べる。
2. **部位の誤り**: 「2度目」の「目」、「決め手」の「手」が `{part}` になった。部位は、**その台詞の前 5 秒にその試合で当たった部位**（`corpus-state.jsonl` の同じ試合の `state.hits[].region` と `zone`）に出てくる言い方だけを空欄にする。当たりが無ければ部位の空欄は作らない。加えて 1 字の部位（目・口・鼻・腰・骨など）は、直前が「の」のときだけ空欄にする。
3. 「背中の右」が `{part}`＝「背中」になった: BodyWords の `{side}` が後ろに来る形（「背中の{side}」）も展開する。長い言い方を先に当てる。
4. 句の文字は元の台詞の文字のまま出す（比べるときだけ揃える。「ダウン！」が「ダウン!」になった）。
5. 上の 1〜3 のそれぞれにテストを足す。
