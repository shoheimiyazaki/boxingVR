# 名簿レポート 2026-12-19（体 145・LogicVersion 125、29 人）

- 測定: コミット a8850e48（`claude/roster-report-0a8745` の根）。総当たり = `rosterleague --bouts 20 --seconds 60 --matrix`（406 組 × 20 試合 = 8,120 試合、tower32、約 4.0 時間）、間合い = `maailab --bouts 4 --seconds 60 --ranges`（1,624 試合・158,641 打、raytrek、約 1.1 時間）。基準の種は 1（総当たりは組ごとに連続した 10 の種 × コーナー入れ替え）。測定は決定的なので、マシンの混み具合は結果に影響しない。
- レポート（Artifact、非公開）: https://claude.ai/artifact/8Vq4UL9ZinMquLDno5RQfD （Data 型ではなく、同じページを自己完結の 1 枚の HTML にした通常のページ。Data 型へ書く道具がこの回のセッションに無かったため）
- 考察: `tools/roster-report/examples/2026-12-19/findings.html`、前回（2026-11-18、PV43・LV42、17 人）との比較は同じ 17 人どうしの組だけで取り直した `compare_17.txt`（列: id・前回 %・今回 %・差）。
- 生の記録: `league_roster_pv145*`（総当たり）・`maai_roster_pv145*`（技ごとの間合い・得意 / 不得意の距離）・`roster_pv145_profiles.csv`。
- 距離の単位: 前回は人形の大きさ、今回は実物大（版 67 で長さ × 2.817）。値の直接比較は避ける。
- この回で直したツール: `build-page.mjs` が Windows の CRLF のテンプレートで画像と考察を差し込めなかったのを LF にそろえて直した。見出しの結びの 1 文は `RUN/lede.txt` で差し替えられるようにした（無ければ初回の文）。
