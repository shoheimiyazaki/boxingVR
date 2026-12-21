# 受けの研究: 情報の拾い方と読み取りの根本改善（指示書、Opus 向け）

ユーザーの指示（2026-12-21）: 「受けの研究をする上で、Claude の情報収集と、集めた情報の認識力が不足している。システムごと根本的に改善して。Opus で新しいセッションを作って研究して」。
先に `CLAUDE.md`（開発の軸）・`docs/WEAPON_DEFENSE.md` §22〜§29・`docs/WORKFLOW.md` を読む。日本語で答える。master へのマージ・プッシュはしない。長い測りは tower32（`bash tools/remote-arena.sh <out.md> --host tower32 -- <引数>`、`bash tools/remote-test.sh all`）。動画・大きな記録は `E:/repos/ClaudeProjects/vgv-media/defense-observability/`。
ボットの判断（`SwordsmanBot`・`WeaponDefense`）・教育・体・材料は変えない（読むだけの道具の改善。判断を変える作業は別のセッションが進めている）。

## これまでの取り違え（材料）
1. **「発動」と「構えができている」の混同**: 上段の構え（`RaisedStance`、`SwordsmanBot.ReadCore` で `_guardNow` に重ねる）の重み 0.5 以上を「発動中 86%」と報告したが、体はその形になっていなかった。頭に対する刃の位置と向きで判定し直すと、頭へ上から決まった 74 件のうち構えができていたのは 5 件（7%）。技の最中 55 件（`Guard` が呼ばれない）・受けの枠 `_block` が出ている 13 件（枠が `_guardNow` を上書き）。
2. **別の展開の動画を同じ試合として出した**: `video` と `weaponexcitement` の `RunBout` は同じ試合を再現しない。後から `weaponexcitement --video` を足して直した。
3. **粗い代理の数字を事実のように報告**: 「発動は約 1 割」（手の位置だけの目安）→ 86%（重み）→ 7%（形）と二転三転した。
4. 判定の許容値（握り 0.20・切っ先 0.30）を決めたまま、緩めると件数が変わることを最初に言わなかった。
5. 9005（jin 対 konrad、`weaponexcitement --only jin:konrad --bouts 1 --seed 9005 --overlay docs/arena/u1_match_2026-12-21/u1_only.json`、5.90 s）では jin の構えができていたのに頭へ入った。原因は konrad が背が高く、構えの刃の手前（頭の真上）から振り下ろす点と見られるが、**測って確かめる道具が無く、動画を見て推測しただけ**。

## 今ある道具
`WeaponExcitementLab.cs`（`--events 1 --trace-stance a,b --video path --only a:b`）・`StrikeLedger`・`stancelab`・`holdpose`・`guardlab`・`bottrace`・`hitlog`・`motionaudit`・`motioncard`・`docs/arena/u1_match_2026-12-21/agg2〜4.py`、`SwordsmanBot` の読むだけの口（`HasBlock`・`BlockFrame`・`Blocking`・`Defending`・`Striking`・`RaisedWeightNow`・`GuardTarget`・`LastRead`・`LastGuess`・`LastInside`）。

## やること（順に。どれも読むだけ・試合を変えない）
1. **棚卸し**: どの情報が、どの粒度で、どこに残っていなかったかの表。受けの 1 回の打ちについて知りたい問い（読んだ時刻・読みの確かさ・受けの枠を出した時刻・目標と実際の刃の差・技を捨てなかった理由・足で外せたか・当たった点と刃の離れ・相手の刃の経路（上から・後ろ・外側）・体格差による打つ角度）を洗い出す。
2. **受けの台帳**: 被弾・受け・外れの全ての打ちについて、毎歩の脳の状態（技・守り・受けの枠・`_guardNow` の目標と実際の差・どの経路が命令を決めたか）と相手の刃の経路（頭から見た位置・速度・予告の長さ）を、同じ時刻軸で 1 ファイル（JSON か TSV）に。`weaponexcitement`・`stancelab`・`guardlab` から同じ形式で出す（`StrikeLedger` の流れに合わせる）。
3. **判定の定義を 1 か所に**: 「構えができている」「受けられた」「頭の上を覆えている」「読めていた」を、許容値つきで 1 つの型に定義し、全道具が引く。許容値は測って決め（静止の構え・成功した受けの分布から）、報告に**許容値と、変えたときの件数の変化**を添える。代理の量（重み）と実測の量（体の位置）は名前で区別する。
4. **見せ方**: 打ち 1 回を時刻入りの 1 枚（3 面の刃の軌跡・頭から見た位置・脳の状態の帯）に（`motioncard`・`tools/sheet.py` と揃える）。動画は**数字を出した試合そのもの**（同じ `RunBout` から `--video`）。左下に種・版・コマンドを焼き込む。
5. **再現の保証**: 同じ種・コマンドで数字・画像が一致するテスト（同じビルド内の比較。金型を持たない）と、道具が試合を変えないことのテスト。
6. **検証**: 5 つの取り違えそれぞれが、新しい道具なら間違った結論を出さずに済んだかを再現して確かめる。特に 9005: 頭に入った打ちの経路と、jin の受けの枠・構え・技が各時刻に何だったかを 1 枚で出す。
7. **文書**: `docs/WEAPON_DEFENSE.md` に新しい節、必要なら `docs/TOOLS.md`・`CLAUDE.md` §5 の表・`games/MiniRing.Arena/Usage.txt`（`ArenaUsageTests` が見る）。検討して採らなかった案も短く残す。

## 完了の条件
- 速いテスト（`run.cmd test`）と必要なら全テストが通る。
- 9005 の頭への打ちを新しい道具で 1 枚の図と数字の表にして置き、**画像を自分で見て**読み取った内容を書く。
- 報告に、分かるようになったこと・まだ分からないこと・許容値とその感度・コミットの ID。枝にコミット（`<type>: <description>`）。版は上げない。
