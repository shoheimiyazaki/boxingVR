# ランキング戦の記録

`rankleague run --org all` が書く、4 団体（`wvc/`・`vfc/`・`ivf/`・`vkf/`）のランキング戦の全試合。仕組みと決まりは [docs/RANKING.md](../../docs/RANKING.md)。

- `bouts.jsonl`: 1 行 1 試合（種・両者のファイルとハッシュ・結果・チェックサム）。`rankleague verify --org <団体> --bout <id>` で同じ試合を再現できる。
  剣道（`vkf/`）の行には、審判の宣告（`calls`。面・小手・胴・突き・反則・相打ち）も付く。
- `before.jsonl`（軽い更新をした団体だけ）: 下敷きにした、前までのランキング戦の試合（古い順。版が違うので再現はできない）。
- `start.json`: 始める前の席、`standings.json`: 終わった後の席、`report.md`: 順位表。
- `files/`: 名簿の選手の、試合のときのファイルの写し。
