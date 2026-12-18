# 確かめ方の道具（全部）

CLAUDE.md §5 にはよく使う物だけを置き、ここに全部を書く。

**症状から道具を選ぶ（調べる前に該当のスキルを読む）**: 体の支え・立つ・歩く・脚 → diagnose-body ／ ボットの判断・技・教育 → diagnose-bot ／ 当たり・武器・壊れ方・K.O. → diagnose-hits ／ 速さ・重いフレーム → diagnose-perf ／ 試合・チェックサムが思わぬ所で変わった → diagnose-divergence ／ 見た目 → verify-visual。
どの道具も試合を変えない（読むだけ）。同じ場面・種・引数なら同じ試合なので、1 つの道具で見つけた時刻を別の道具でそのまま見られる（道具が「次に見る」コマンドを出す）。

| 分野 | スキル | 中心の道具 |
|---|---|---|
| 体の支えと動き | diagnose-body | `balance`・`motionaudit`・`motioncard`・`balancecard.py --compare` |
| ボットと技 | diagnose-bot | `bottrace`・ドリル（`attacklab`・`drill`・`basics`…）・`league`・`rosterleague` |
| 当たりと壊れ方 | diagnose-hits | `hitlog`・`bladecut`・`selfcuts`・`jointlab`・Probe |
| 速さ | diagnose-perf | `perf`（重いフレームと出来事）・`remote-perf.sh`・`ladder` |
| 試合のずれ | diagnose-divergence | `statedump`・`statediff.py`・`CharacterSamenessProbe`・`run.cmd verify` |
| 見た目 | verify-visual | `video`・`sheet.py`・visual テスト |
Arena のコマンドの一覧と引数は `games/MiniRing.Arena/Program.cs` の先頭のコメントにもある。

2026-11-17 に CLAUDE.md §5 から移した（文は元のまま）。

| 目的 | コマンド（リポジトリの根で） |
|---|---|
| 全テスト | `dotnet test tests/MiniRing.Tests --filter "TestCategory!=visual&TestCategory!=Probe"`（= `run.cmd test all`。tower32 で: `bash tools/remote-test.sh`） |
| ワークツリーと枝の状態（片付けの前） | `bash tools/wt-status.sh [--dirty] [--ignored]`（状態・master との先 / 後・最後のコミット・未コミット・無視されたファイル・ロック。読むだけ。`docs/WORKFLOW.md` §5） |
| 調査用の Probe | `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~<名前>" --logger "console;verbosity=detailed"`（tower32 で: `bash tools/remote-test.sh probe:<名前>`。Probe は `[TestCategory("Probe")]` で通常の実行から外れる） |
| 名簿の組の試合のチェックサムを並べる（ある変更で変わる組・変わらない組を調べる） | `bash tools/remote-test.sh probe:CharacterSamenessProbe`（変更の前後で回して比べる。`CharacterSamenessTests` は 2026-11-20 から金型を持たないので、版を上げても取り直しは要らない） |
| デスクトップのメニューを実際のウィンドウで動かす（画面の確かめ） | `games/MiniRing.Desktop/bin/Release/net10.0/miniring-desktop.exe --no-record --menu-script "wait,enter,down,enter,..."`（ゲームの中で 0.5 秒に 1 つ操作を渡す: left/right/up/down/enter/back/wait/scroll-up/scroll-down。外からキーを送らない。撮るのはウィンドウの矩形の画面写し。ページの PNG は `MenuPagesVisualTests`（フリーバトル `menu_03b`・キャンペーン `menu_15`〜`menu_20`）。キャンペーンのボクサーは設定と同じ場所の `campaign/<id>.json`） |
| 武器の目標姿勢をその場で生成する | `dotnet run --project games/MiniRing.Desktop -c Release -- --blade-plan`。シングルで刀・ロングソード・剣と盾・ガルヴァを選び、届く間合いで強（K または左クリック）。通常は斜め、左 Ctrl を押している間は横。ガルヴァは弱（J または右クリック）でも左の鎌を振れる。計画が作れない間合いでは既存の技を使う |
| リプレイで見られる記録を作る（ボットどうし、今のビルド） | `... recordbout --red champion --blue swarmer --seconds 100 [--tv 1] [--seed 3] --out replays/<名前>.mrrep` → `run.cmd replay replays/<名前>.mrrep`（操作は docs/REPLAY.md「リプレイを見る」） |
| オフラインの実況の学習のデータ（LLM の中継を画像なしで回し、呼び出しとその時の状態を組にする。`docs/plans/OFFLINE_COMMENTARY_PLAN.md`） | `node tools/commentary/corpus/collect.js --card tools/commentary/corpus/cards/pilot-20.json [--parallel 3] [--driver cli\|mock]`（描かずに試合 → `run.js --vision state` → `commentarycorpus`）→ `py -3 tools/commentary/corpus/stats.py <札の out> [--md x.md]`（台詞の数・字数・費用・状態の偏り・繰り返し）。部品は `... commentarycorpus --dir <札の out> [--vision state\|full]`（`corpus-state.jsonl`: 1 行 = 1 回の呼び出し ＋ `CommentaryState`） |
| 総当たり | `dotnet run --project games/MiniRing.Arena -c Release -- league --bouts 4 --seconds 60 --out docs/arena/<名前>.md` |
| 試合の面白さ（見どころ・ドラマ・緩急、docs/EXCITEMENT.md） | `... excitement --red champion --blue swarmer --seconds 40 --seeds 4 [--curve <接頭辞>]`（出来事の一覧とまとめ。`--curve` で曲線の CSV → `py -3 tools/excitement_curve.py <csv>... --out <png>`）・`... excitementleague [--pairs a:b,c:d] --seeds 2 --seconds 40 --out docs/arena/excitement_<日付>.md --label <名前>`（組ごとの表）・`... excitementfit --seeds 8 --out docs/arena/winmodel_<日付>.json`（観客の見込みのモデルを当てはめ直す。係数は `WinModel.Default` へ写す）。`video` は `<out>.highlights.txt`（映像の秒つきの一覧）も書く |
| 面白さの A/B（調整値・ボットのスタイルを差し替えて比べる） | `... excitementleague --tune "Preset=Legacy,TrunkRotatorTorque=240,Footwork.StepPushTime=0.03" --style "Aggression*1.4,counter.CounterRate=0.8" --pairs … --seeds 8 --seed 1`（`--tune` は `FighterTuning` の float / int / bool と `Preset=<DynamicPunch など>`、`--style` は `BotStyle` の float。`キー*倍率` は各スタイルの値の倍率。`excitement` にも同じ引数。出力に出来事の点の内訳・打たれずに倒れた回数・試合が止まっている時間。採否は 48 試合以上で、使っていない種でも比べる: docs/arena/excitement_generations_2026-11-22.md） |
| 名簿の総当たりと間合いのレポート（勝率・技ごとの間合い・得意 / 不得意の距離・画像入り） | `bash tools/roster-report/run-raytrek.sh media_tmp/roster-<日付>`（raytrek で約 2 時間）→ `shots.sh` → `build-data.mjs` → `analyze.mjs` → `build-images.mjs` → `build-page.mjs` → `preview.mjs` → 公開。手順は `docs/ROSTER_REPORT.md`。部品は `rosterleague --matrix <csv>`（1 試合 1 行）・`maailab [--ranges <接頭辞>]`（1 打ずつの間合いとダメージ、距離の帯ごとの与えた / 受けた）・`portraits --out <dir>`（肖像の PNG） |
| キャラの教育の 2 案を比べ直す（§1.8: 使っていない種・相手で。対にした比べ・`confirm.jsonl` へ 1 行） | `... -- educonfirm --a <案 A のファイル> --b <案 B のファイル> --opponents id,... --seeds 301,302,... [--label-a w --label-b base] [--log no]`。案は名簿の `fighter.json` を写して id を `<id>-<案>`・ファイル名を `<id>-<案>.json` にしたもの（組み込みの id は読めない）。点は種ごとに相手全員との試合（案は赤）の平均の重みつきの点（与えた − 0.5 × 受けた）と勝ち点。`maailab --chars` も案のファイルを読める（技ごとの打ち・当たり・自傷）。記録は `docs/plans/LAB_WEAPON_MOTIONS_PLAN.md` §5 第 7 段 |
| 剣士が試合で受けた打ちを、予備動作で読めたか・動きで読めたか・読めなかったかに分ける（読むだけ。試合は同じ） | `... -- forecastaudit --who <名簿の id か案のフォルダ> --opponents id,... --seeds 101,... [--seconds 40] [--strike-speed 10]`。受けた打ちごとに、当たる前に予備動作の読み（`Forecast` = true）と今の読みが何秒前から途切れずに読めていたか・当たった時の間合い（腕の長さ倍）・守っていたか。区分は windup（予備動作の読みが 0.05 s 以上早い）・motion・unread。守っている最中（受け・外し）に受けた打ちは、ボットの守りの計画から hopeless（見積もりでも外せない）・misread（計画どおりでも刃の道に残る）・lagged（体が計画ほど動かない）に分ける。`--video out.mp4 [--fps 60]` で最初の相手・種の試合を監査と同じまま撮り、近くの受けた打ちの区分を画面に書く。`docs/WEAPON_DEFENSE.md` §20 |
| 殿堂のランキングで教育を磨く（自己対戦・王座の交代。`docs/plans/LADDER_PLAN.md`） | `... -- hall init --dir docs/arena/ladder/<名> --name <名>`・`hall add --dir D --fighter <id>.json --id <殿堂の id>`（創設者）・`hall fill --dir D --bouts 8`（総当たり → `D/table.md` に Bradley–Terry の Elo）・`hall train --dir D --parent <親> --id <候補> [--gens 20 --lambda 12 --seeds 4 --top 4]`（殿堂の上位を相手に CMA-ES、候補 = 分布の平均 → `D/train/<候補>/`）・`hall challenge --dir D --fighter <候補のファイル> --id <候補> [--top 3 --seeds 40]`（上位 K 人に使っていない種で有意に勝ち越せば凍結して入る。`confirm.jsonl` へ）。重いので tower32 で: `bash tools/remote-hall.sh D -- <サブコマンドと引数>`（殿堂のフォルダはコミットしてから。結果のフォルダを持ち帰る） |
| 攻撃のドリル | `... -- attacklab --combos 1,2,1-2 --telegraphs 0,0.1,0.2` |
| 構えのリズムの当たりの比べ | `... -- rhythmhits --style champion --variants "off=0/0/0;side=0.12/0/0.03" [--opponents champion,swarmer,...] [--bouts 8] [--seconds 60] [--seed 11] [--out docs/arena/<名前>.md]`（組 = 名前=横/前後/沈み[/速さ[/遅れ]]。同じ相手・種・コーナーで、相手の拳が頭へきれいに当たった数と割合・胴・腕脚・ガード・外れ・勝ち・頭の揺れ。`docs/plans/LAB_BOXER_MOVES_PLAN.md` §6） |
| 体の重さを乗せる順のドリル | `... -- combolab --combos 1-2,1-2-3 --style champion --variants "off=0/0/0;drive=0/0/0.5;style" [--bouts N] [--seconds S] [--range 1.05] [--out docs/arena/<名前>.md]`（変種 = 名前=BodyLead/Hikite/PunchDrive。立った相手へ連打を打ち、拳ごとに後ろ足・腰・胸・拳の速さの山の時刻と、当たりの運動量・エネルギー。`docs/plans/LAB_BOXER_MOVES_PLAN.md`） |
| 拳の経路の実験（右ストレート 1 本: 今の経路 / 打ち出しの瞬間にあごへ目標を置く / 打ち抜く点へ置く。守らない・ガードの相手 × 届く・半歩遠い。拳の速さの時系列・当たるまでの時間・乗る質量・エネルギー・ダメージ・頭の回転・脳しんとう・光・あざ・倒れたか） | `... -- punchlab [--paths standard,instant,instantthrough] [--defenders still,guard] [--reach 1.05 --far 1.3] [--seeds 1,2,3] [--nocap true] --log docs/arena/<名前>.md`、左右に並べた動画は `--video docs/video/<名前>.mp4 [--slow 8]`（docs/BOXING.md「拳の経路」）。`--study beyond [--depths 0.05,0.1,0.2,0.4]` は伸びきりであごの間合いで目標を頭の向こう側へ置き、拳を引くバネの中身（縮める前と後の距離・欲しい力・力の上限）と、縮めない反事実を測る（BOXING.md 1-8） |
| 詰めのドリル（弱った相手の顔に当たるか） | `... -- finishlab [--attackers ramon,yoandry,marcus] [--victims dmitri,joao,ramon] [--levels 0.45,0.6] [--bouts 2] [--seconds 20] [--set AimLead=0] [--log docs/arena/<名前>.md]`（相手の意識を決まった深さで止め、拳ごとに顔・胴・ガード・空振りと外れた向き、技ごとの当たり・狙いのずれ。`docs/BOT_PDCA.md`「詰めのドリル」） |
| 空手のドリル | `... -- karatelab [--only shapes,parry,kicks] [--cues 0,0.06] [--bouts N] [--seconds S] [--log docs/arena/<名前>.md]`（手形 × 急所・パリー・5 種の蹴り。`docs/KARATE.md`） |
| 防御・回避のドリル | `... -- drill` / `drilltune` / `basics --punch 2 --slot Duck --style swarmer` / `counterlab` |
| CMA-ES で拳・守りの技を磨く | `... -- cmatune --target punch:2 [--defenses Block,Slip] [--gens 40] [--samples N] [--seconds S] [--resume state.json] [--out docs/arena/cma_<名前>.md] [--json docs/arena/cma/<名前>.json]`（結果はデータとして出すだけ。最後に使わなかった種で始めの値と分布の平均 m を比べ、試合でも確かめる。`docs/BOTS.md` §3） |
| サンドバッグで拳を育てる（練習。試合の外） | `... -- trainlab --style champion\|--char <id> [--sets 16] [--evals 12] [--heldout 24] [--seconds 15] [--seed 1] [--out docs/arena/trainlab_<名前>.md] [--json x.json] [--video media_tmp/training/<名前>.mp4]`（袋に入った 1 発のエネルギー・力積を測り、個性（スタイルの `Training`）に従って拳の経路の値を 1 歩ずつ動かし、同じ種の前後の差で採る。最後に使わなかった種で比べ直す（`confirm.jsonl`）。`--probe noise` で種ごとのばらつき、`--probe 1 --video x.mp4` で 1 セットの動画。一歩ごとに新しい種で測り、採った一歩はそれぞれ使わなかった種で比べ直す（持ちこたえた数を出す）。`docs/plans/BOXER_TRAINING_PLAN.md`） |
| ミット打ちで拳と守りを育てる（練習） | `... -- trainlab --drill mitts --style champion\|--char <id> [--sets 24] [--evals 12] [--heldout 24] [--seconds 12] [--out docs/arena/mittlab_<名前>.md] [--video media_tmp/training/<名前>_mitts.mp4]`（トレーナーが構えたミットへ打たせ、周期ごとにゆっくり返す。拳の値はミットに入るエネルギーへ、守りの値は返しをかわす割合へ、個性の `DefenseShare` の割合で交互に一歩。`--probe 1 [--video x.mp4]` で 1 セット） |
| 剣の守りのドリル（武器を選ばない） | `... -- guardlab [--only kesa,棍棒] [--variants 0,7] [--try "ParryAndStep:0.2:0.52:0.35:0.3:0.25:0.3"] [--video out.mp4]`（`docs/WEAPON_DEFENSE.md`） |
| 剣士の間合い（待つ距離・打ち出しの距離と剣先の触れる距離・踏み込み） | `... -- maaiwait --chars jin,konrad --seconds 40 --seed 1 --out media_tmp/lunge/x.md`（打ちの時の余りは型の時計が最初の打ちの時刻へ来た歩で測る。`--verbose 1` で 1 打ちずつ）、1 技の歩き / 踏み込みの比べと動画は `... -- lungelab --weapon Katana --forms flow-men,flow-kote --video out.mp4 --slow 4`、技の間合いの表を物打ちが斬る距離へ寄せる掃き（書く `Forms.<技>.Reach` を出す）は `... -- lungelab --weapon Katana --forms flow-men,flow-kesa --sweep 0.3,1.4,0.025`（技の一覧は `--forms list`）、体だけの踏み込みの釣り合いは `... -- balance --scene lunge`（`docs/plans/SWORD_LUNGE_PLAN.md`） |
| 剣士どうしが近づく理由（胸と胸の距離の時系列・間合いの内側 / 近間の時間の割合・近間へ入る前にどちらが詰めたか・ボットの状態・武器を失った理由・相手だけが武器を握っていない間に握っている側が相手の拳の届く内にいた割合と斬った距離。--series の列に剣士の技と型の進み・自分の届く距離 / 相手の遠間） | `... -- closelab --chars jin,konrad --bouts 4 --seconds 60 --seed 8401 --out x.md --series x.tsv [--close 0.7]`、絵は `py -3 tools/closeplot.py x.tsv [out.png] --bouts 8` |
| 武器の扱いの物差し・棒術の型の動画 | `... -- handlelab --pairs daichi:jin,daichi:konrad --bouts 4 --seconds 40 [--style-staff x.json] --out docs/arena/<名前>.md`（振りの質・自傷・勝敗。棒の後ろの端で当たった割合も）/ `... -- imitate --weapon staff [--only tsuki] [--slow 4] [--measure yes] --out x.mp4`（棒の型を構えて立つ相手へ。目標とのずれの測定は `--measure yes`。`docs/BOJUTSU.md`） |
| 剣士の守り・間合いを試合で育てる | `... -- guardspar --gens 5 --lambda 3 --bouts 4` / `awaylab`（どちらも世代ごとに種を変え、使わなかった種で比べ直して良いときだけ採る。1 回 3 時間ほど） |
| 剣士の型を練習する（無防備に立つ相手を 1 振りで無力化する型の経路の差分: 時計の速さ・ひねり・手の高さ・頭の前・間合い） | `... -- swordpractice --who jin --forms harai-men --gens 25 --victims standard,heavy --held-victims ramon,dmitri [--write]` / 教科書との前後の動画 `... -- swordpractice --who jin,konrad,edgar --forms harai-men,oberhau,kiri-oroshi --victim konrad --seeds 11 --video out.mp4`（採った差分は名簿の `education.weaponBot.Forms`。tower32 では `probe:SwordPracticeProbe.FinalCheck` が名簿の全部の体で比べる。`docs/BOT_PDCA.md` の「剣士 3 人の 1 振り」） |
| 首・関節の隙間と首の切断の物差し | `... -- jointlab [--joints LeftKnee,Neck] [--bend 40] [--speeds 3.4,9] --out docs/arena/jointlab_bend40.md`（どの関節でも、隙間を開けた姿勢の的を日本刀が通る表: つなぎの有無で、関節のそばで削れたセルと関節で断たれた本数を比べる。`--dims 1` で部位の格子とつなぎの箱の大きさ、`--video x.mp4 --joint LeftKnee --bend 40 --dir front --offset -0.005 --speed 3.4 [--bridges off]` で動画）、`... -- necklab --mode geom`（つながった部位の格子の距離）/ `--mode slash [--bridges off] [--tilt 35] [--arms down]`（静止した的の首の高さを日本刀が通る表）/ `--mode slash --video x.mp4 --offset -0.003`（首の寄りの動画）/ 既定（日本刀の薙ぎを高さを振って）。`docs/VOXEL_DAMAGE.md`「関節のつなぎ」 |
| つながりで分かれる体 | `... -- splitlab --at hip\|waist\|chest\|neck [--dir side\|back] [--offset 0.05] [--speed 25] [--seconds 4]`（その場で打ち続ける青の選んだ高さを日本刀が横から通る: 時刻ごとの状態・破片・外れた部位、最後に関節の接し目の残りとつながっていない格子）、`--video x.mp4 --slow 4` で動画（刃が通る始めの 0.5 秒をスロー、音なし）、`splitlab --scan jin,konrad --seeds 3 --seconds 60`（名簿の 2 人の試合を描かずに回し、胴・首・頭が分かれた時刻）。`video ...` は終わりに両者の体（胴・頭の破片の数・外れた部位）を出す。`docs/VOXEL_DAMAGE.md`「つながりで分かれる体」 |
| 武器の当たりの種類ごとの費用（相手の体・自傷・刃どうしを 1 種類ずつ起こす系と、その組み合わせ） | `... -- ladder --mode run --weapon longsword --speed 14 --repeats 5 --series on [--align peak] [--rungs cut,clash,self-through,all ...] --out x.md`（接触の始まりを揃える `contact`、最も重いフレームを揃える `peak`）、`--mode probe`（自傷だけが起きる手の姿勢の総当たり）。足し算になるか・最悪の重なり。`docs/PERFORMANCE.md` §12.10、表 `docs/perf/ladder_longsword_*.md` |
| 刀の振りを腕と手首に分ける（握りと手首の可動域） | `... -- wristcard --char jin --form flow-men,flow-kesa,flow-tsuki [--tune textbook\|trained] [--seed 1] [--victim standard] --out media_tmp/wrist/<名前>`（剣士の型の練習の 1 振りごとに、刃先の最速と、その速さの肩と胴・肘・手首の分（刃先の速さの向きへの射影、速い区間の v² の重み付き平均）・刃と前腕の角・肘の角・切ったセル・自分を切ったセル・当たる直前の刃先の速さ。`<名前>.<型>.tsv` に毎歩の時系列（手首の背屈・橈屈・回内外・肘の向き θ・自分の体のセル数を含む）。要約の最後の 2 列は肘が体の内へ向いた最大の角と、45° を越えた時間の割合。docs/VOXEL_WEAPONS.md §4.1.1） |
| 柄を握った肘の向き（試合の中） | `... -- elbowcard --red jin --blue jin [--seeds 3,5] [--seconds 25] --out media_tmp/elbow/<名前>`（名簿のキャラ同士の試合で、柄を握った手ごとに、肘が自然な向き（腕の IK の既定の極: 肩から下・外・やや後ろ）から肩 → 拳の軸の周りにどれだけ回っているか θ を毎歩測る。正 = 体の内へ。要約: 内へ 45° を越えた時間の割合・外へ 45° を越えた割合・最大・p90・拳が胸の近く（腕の長さの 0.6 未満）にある間の内の割合と、内へ最も入った瞬間。docs/VOXEL_WEAPONS.md §4.1.1） |
| 刃の切れ味（ラグドールを使わない 1 関節の円弧の振り） | `... -- bladecut`（刃物 3 種 × 前腕・上腕・首・胴・腿 × 刃の速さ 2〜50 m/s と、質量・打つ点・押す手・角速度保持の比べ。表 `docs/arena/bladecut.md` と生の数字 `.csv`）、`--mode one --weapon katana --target neck --speed 18 [--drive 300] [--mass 2] [--fromtip 0.3] [--imposed on]`（1 振り）、`--mode film ... --out x.mp4 [--slow 20]`（動画）、`--mode ingame`（名簿の刃物の使い手どうしの試合で、刃の速さ・押す手の力を集める）。`--mode perf --weapons katana,sword --speeds 8,14,22 --everys 1,2 [--series on] [--imposed off --drive 300]`（胴を 1 本の腕の剣で斬り抜く 1 振りの、物理 1 フレームごとの時間と枠の内訳。`docs/PERFORMANCE.md` §12.9）。`docs/BLADE_CUT_STUDY.md` |
| 剣の自傷・すり抜けの物差し | `... -- selfcuts [--seeds 8 --seconds 30] [--passes 1] [--clearance on] [--pacing on]`（握った武器が自分の体を削った回数を原因別に）/ `tunnel`（刃が体のセルの中にあるのに接触が無かった歩）/ `selfpath`（技の目標の刃の線が自分の体を通るか）。`docs/VOXEL_WEAPONS.md` §5.5。`--passes 1` で掃き直し前の解き方 |
| ファイターのパッケージを確かめる（段 P0 の最初の版: 形・値の範囲・教科書・教育・入力元を読み、短い試合を 1 本描かずに回し、まとめを出す。ドリルの確かめは後の段） | `... -- fighter check <id \| パッケージのフォルダ \| <id>.json> [--vs <id>（既定は名簿の並びで最初の別の人）] [--seconds 10] [--seed 1]`（id なら、リポジトリの根ではディスクの `roster/<id>/` を読み、組み込みの物と違えば知らせる。docs/CHARACTERS.md §5「パッケージ」） |
| ファイターを作る・確かめる・戦わせる・調べる・共有する（AI エージェント向けの CLI。リリースに同梱し、SDK もリポジトリも要らない） | `dotnet run --project games/MiniRing.FighterKit -c Release -- new\|check\|bout\|debug\|fit-profile\|pack\|import\|train\|list --json`（説明書 docs/FIGHTER_KIT.md、スキル make-fighter） |
| ボクサーを作る（キャラメイク: 体重・身長・体型・ルーツ・顔・写真・教科書 → 名簿の形の 1 ファイル） | `... -- maker [--port 5180] [--save-dir DIR] [--open no]`（localhost の Web 画面。保存したファイルは `video --red-char <id か f.json>` にそのまま渡せる。docs/CHARACTERS.md §12） |
| 試合の動画 | `... -- video --red champion --blue swarmer --seconds 40 --out docs/video/<名前>.mp4`（ffmpeg が要る。**画面**（中継・顔の窓でない動画とドリルの動画、2026-12-16、docs/plans/TEST_VIDEO_HUD_DESIGN.md）: タイトルの札（両コーナーの名前・国・教科書・持つ物・身長、決まり・種・体と判断の版・速さ）→ 試合中は左上・右上の選手の札（与えたダメージ = 判定と同じ量・当てた数・ダウン、意識・スタミナのバー、出血のモデルがある体なら血・脳の酸素、見えている傷 2 つ）・上の真ん中の時計と試合の秒 `t = 12.3 s`（hitlog・bottrace にそのまま渡せる）・右の出来事の帯（重い当たり・骨折・切断・ダウン・致命・K.O.）・当たった点の輪 → 結果の札（勝敗は判定と同じ量で、決まり方・試合の秒・左右の数・傷の一覧・終わりのチェックサム）。終わりのチェックサムはログにも `final checksum` で出る。左下の撮った物の 1 行には暗い下地。描くだけで試合は変えない（`TestVideoHudTests`）。`--facecam on` で両コーナーの顔の窓を両脇に出す。`--until-ko yes` で K.O. まで続け、`--seconds` は上限になる。`--speed 0.5 / 0.75 / 1`（既定 0.75）は試合そのものを遅く進めて撮る。`--tv on` はテレビ中継風: 5 ラウンド・歓声・*.events.json。`--facecam on` の練習試合は WVC の中継と同じ配置（上の真ん中に SPARRING と時計、顔の窓は左下・右下で窓の下に名札とスタミナ、窓の内側に部位ごとの酸素の体の図: 左腕・右腕・脚・胴を緑・黄・赤で下から満たし、減ると上から色が抜け、空なら枠だけ）。`--ring cage|weaponscage|boxing|weapons` で団体・武器から決まる既定の場の代わりにその場で撮る（例: `--org vfc --ring cage` で武器どうしを狭い檻に）。`--camera-scale 0.7` で寄る（既定 1。`intentvideo` も同じ）。疲れ方の確認用に `--red rush`（その場で弱・強を交互に打ち続ける）と `--blue stand`（構えて立つだけの的）、歩き方の確認用に `--red walk`（進む向きが 12 秒で 1 周するただの歩き。6 秒ごとに 1.5 秒止まる。体は `--red-char` で渡す。多足は `py -3 tools/gait-spike/make_legs.py media_tmp/gait` が作る hexa.json・octo.json）、`--camera-focus red`（赤だけを写す）。同じ体を真横から近く撮って時刻ごとに並べる visual テストは `FatigueLookVisualTests`（`.visualcheck/fatigue_look_timeline.png`）。顔と体の肌の比べは `SkinToneVisualTests`） |
| 実況・解説を入れる | `powershell -ExecutionPolicy Bypass -File tools\commentary\dub.ps1 -Video in.mp4 -Script script.json -Out out.mp4`（台本は *.events.json を見て書く。`tools/commentary/README.md`） |
| WVC のテレビ中継（撮影〜結合を札 1 枚で） | `powershell -ExecutionPolicy Bypass -File tools\tvshow\tvshow.ps1 -Card tools\tvshow\cards\wvc-ishu.json`（種の下見・撮影・資料・実況の下書き・声入れ・点検・結合。台詞は札の `"commentary": { "writer": "llm" }` で LLM（Haiku）がテイクとして書く（`-Stage write`・`tools	vshowwrite-commentary.ps1`、テイクは `<out>	akesbN`）か、エージェントが `bN.extras.json` を書く: スキル `tv-commentary`。札に `"autoCommentary": true` なら下書きだけで作る。`docs/TV_BROADCAST.md`） |
| WVC のテレビ中継を生で流す（OBS へ） | `powershell -ExecutionPolicy Bypass -File tools\tvshow\tvshow.ps1 -Card tools\tvshow\cards\live-test.json -Stage liveprep`（準備: 種 → 描かない下回し `video --render off` → 台本 → 声）→ `-Stage live`（試合ごとに `video --tv on --facecam on ... --live srt://127.0.0.1:9000?mode=listener --voices bN_live_voices\manifest.json` で実時間に描いて流す。受け方・遅延・鍵は `docs/TV_BROADCAST.md`「生配信」） |
| 掴みの段 G（倒れた相手・床の物） | `... -- grablab --scene ground\|props\|shapes [--seed 1] [--ratios 0.6,1,1.5] [--props pipe,chair,bottle,plank] [--video out.mp4]`（倒れた相手を掴んで持ち上げる・引きずる距離、床の物を拾う・振りの先の速さ・投げた距離と右下に技の名前、物の形の量といちばん近い武器。`docs/GRAB.md`） |
| 組み技のドリル（投げ・関節技） | `... -- throwlab [--only sasae-tsurikomi-ashi] [--victims stand,champion] [--bouts N] [--seconds S] [--trace yes] [--video out.mp4] [--log docs/arena/<名前>.md]`（柔術家が 1 技だけをかけ続け、投げ・掴めず・取りの転倒・受けの肘の荷重と靭帯・崩れの最大を数える。`docs/GRAPPLING.md` §6） |
| 軸足に乗って蹴る（蹴った側が倒れないか） | `... -- kickbalance [--style karate] [--kicks Front,Side] [--teachings 0:0:0,0.35:0.3:0] [--bouts N] [--seconds S] [--seed X] [--confirm Y] [--video out.mp4]`（教育の値 = 体重を移す間:頭を前へ:頭を前足の側へ。蹴り 1 本ごとの倒れた・当たり・J。`docs/TAEKWONDO.md`「軸足に乗って蹴る」） |
| VFC の倒れてから決着まで（名簿の組の試合） | `... -- groundtime --seeds 1,2 --out a.jsonl [--chars id,...] [--shard k/n]`、比べ: `--compare 前.jsonl,後.jsonl [--confirm yes] [--log out.md]`（倒れてから死・起き上がり・ゴングまでの秒・死の割合・打ち始め・攻め手も倒れていた割合。同じ組・同じ種で対に比べる。`docs/BOT_PDCA.md`「VFC の倒れた相手への攻めを短く」） |
| VFC のバトルロイヤル（N 人、既定 6 人） | `... -- royale [--fighters jin,konrad,sean,edgar,joao,vikram] [--count 3] [--teams 0,0,1,1,1,1] [--team-names エイリアン,人間] [--seed 1] [--seconds 300] [--rounds 5] [--break 15] [--trace 5] [--replay r.mrrep] [--out docs/video/royale.mp4]`、記録の再現 `... -- royale --verify r.mrrep`（脱落の順・とどめと、とどめを刺した人が受けたダメージのうち与えた割合・席ごとの手数・背中からの打撃・静止の時間・狙われた割合・1 秒あたりの計算時間。`--trace` は全員の様子（立つ / 倒れ・中心からの距離・狙い・速さ・倒れた相手への攻め）を何秒ごとに 1 行で。`docs/plans/VFC_ROYALE_PLAN.md`） |
| 試合がどこで分かれたか（2 つの枝・設定・記録で、最初にずれた歩と体・欄。docs/STATE_DIFF.md、diagnose-divergence スキル） | `... -- statedump --scene bout\|replay\|fist\|katana\|vfc2\|royale [--seed N] [--seconds S] [--replay x.mrrep] [--full-from N --full-to M] --out a.tsv` を 2 本 → `py -3 tools/statediff.py a.tsv b.tsv` |
| 物理の 1 フレームの時間を処理ごとに（docs/PERFORMANCE.md。重い上位のフレームにその時の試合の出来事が付く。diagnose-perf スキル） | `... -- perf --scene fist\|katana\|vfc2\|royale [--seconds 60] [--seeds 1] [--render 1] [--alloc 1] [--check 0] [--reference 1] [--frames-csv x.csv] [--self 0] [--out docs/perf/x.md]`（`Step(1/60)` ごとの合計と `StepProfile` の枠の平均・重い 1%・最大、数える量、GC。既定で計測を切った同じ試合を先に回し、チェックサムが同じか確かめる。`--frames-csv` でフレームごとの全枠・全数量を CSV に（重いフレームの調べ用）、`--reference 1` で近道なしの参照の道（掃きの内訳の枠が出る。docs/PERFORMANCE.md §11）。`--self 0` で握った刃が自分の体に当たらない（天井の測り用。結果は変わる）。表に「重い上位 24 の平均」と組の種類ごとの内訳（自傷・相手の体・掃き直し・武器どうし。docs/PERFORMANCE.md §12.0）、環境変数 `MINIRING_PASSES`・`MINIRING_SAMPLE`・`MINIRING_HZ`・`MINIRING_SELF_EVERY`（自分の体との当たりを何歩に 1 度調べるか。既定 4、docs/PERFORMANCE.md §12.1）・`MINIRING_CONTACT_EVERY`（武器の当たり全体を何歩に 1 度調べるか。既定 1 = 毎歩、§12.2）・`MINIRING_SAMPLE_BASE`（`min`（既定）か `field`。掃きの標本の間隔の基準、§12.5）・`MINIRING_HOLDER_PUSH=0`（握った腕の押す力を自分の体との当たりでは数えない、§12.7）・`MINIRING_NO_WARMUP=1`（ホストの起動の暖機 `GameWarmup` を切る、§12.6）も効く。`simplify` の案には `selfevery=N`・`contactevery=N`・`sbase=min|field`・`holderpush=0`。`perf` には `--warm game`（ホストの起動の暖機を試合の前に回す）と `--trace 種:始め-終わり`（その間の毎フレーム、握った武器と持ち主の体の位置関係・自傷・腕の押す力を標準出力へ。重いフレームの原因を見る）。`perf` の表は、ラウンドの作り直しがあれば「物理（隠した切り替えを除く）」と「隠した切り替え」の行も出す。`--render 1` で描画の詰め（`BoxingRenderer.Fill`・`FillVoxels`）も）。空いた tower32 で前後を比べる: `bash tools/remote-perf.sh docs/perf/<名前>.md [--rev <コミット>]`（1 種 1 プロセス） |
| GPU との往復の待ち・回転とセル引きのビット一致・1 歩を GPU の 1 回の送信で解く見積もり（docs/plans/GPU_VOXEL_PLAN.md §6） | `dotnet run --project tools/gpu-probe -c Release -- latency [--iters 1000] [--load vulkan --busy-ms 8]`・`-- bits [--count 2000000] [--ptx <頭>]`・`-- serial [--iters 200] [--samples 45] [--cells 4000]`（ILGPU の CUDA・CPU と Vulkan の計算。GPU が無ければ CPU の行だけ） |
| 武器の組の列を GPU で解く（段 B-2。どの Arena のコマンドにも・デスクトップのゲームにも。GPU が無ければ CPU で解いて理由を出す） | `... perf --scene vfc2 --seconds 90 --gpu-contact`（`MINIRING_GPU_TRACE=1` で装置の時間の内訳、`=2` で候補・箱・走査・面の用意・打撃本体の位相ごとの時間（診断の追加起動つき。docs/plans/GPU_VOXEL_PLAN.md §7.2h））・`miniring-desktop --profile-katana --gpu-contact`。CPU と同じチェックサムになる（docs/plans/GPU_VOXEL_PLAN.md §7.2g）。今は CPU の約 3.6 倍遅い（§7.2h で 2.2 倍速くした） |
| とどめのドリル・練習（名簿のキャラ） | `... -- groundtime --drill id,... --victims id,... --seeds 1 --seconds 12 [--video out.mp4]`（受け手を気絶させて倒したまま、死ぬまでの秒）、`--practice id [--gens 6 --lambda 8 --parallel 2 --out id.json --log id.md]`（CMA-ES で教育を練習し、使わなかった受け手・種で比べ直す）→ `py -3 tools/ground-education.py id.json` で名簿の教育へ |
| フィニッシュ（立っている相手のチャンス） | `... -- groundtime --org wvc --chars ... --seeds 1,2 --out a.jsonl`（チャンスから倒すまで。`--compare` が表と対の比べを出す）、ドリル `--finish id,... --victims ... --seeds 2,3`、練習 `--finish-practice id [--gens --lambda --parallel --out --log]` |
| 狩りのドリル（四足の galva が素手で抵抗しない人間を倒す・首を断つまで） | `... -- huntlab [--goal kill\|neck\|form] [--victims jin,marcus,daichi] [--seeds 1,2] [--seconds 30] [--set K=V,...] [--trace 1]`（死ぬ・首を断つまでの秒、最初のダウン、死への近さ・首の断ち具合）、`--tune 1 --knobs 名前:下限:上限,... [--gens --lambda --parallel]`（CMA-ES）、`--confirm 1 --set ...`（練習に使わなかった相手 ramon・konrad・sean で比べ直し、`confirm.jsonl` に残す）、`--video out.mp4 --victim id --seed n`。受け手は `PassiveControl`（立って腕を下ろすだけ） |
| 倒れた相手への攻め（立ったまま真下へ突く・踏みつけ） | `... -- groundlab [--moves hammer,thrust,stomp,heel] [--bouts N] [--seconds S] [--practice yes --candidates 40] [--video out.mp4]`（受け手を気絶させて倒したまま。技ごとの打ち始め・当たり・J・攻め手の転倒。`docs/BOT_PDCA.md`「倒れた相手への攻め」） |
| 姿勢のモデルを比べる・揺さぶりで崩す | `... -- balancelab [--only old,cop,soft-poly,soft-disk,softcop]`（立つ・引く・歩く・蹴る・投げ・試合で、倒れた回数・浮いた時間）/ `... -- swaylab [--hz 0,1,2] [--ki 0,3] [--cycles 3] [--push 0.25]`（周波数ごとに揺さぶってから支え釣り込み足。`docs/GRAPPLING.md` §7・§9） |
| フォームの忠実さ（型・蹴りが目標の経路をどれだけ追えているか） | `bash tools/remote-test.sh probe:FormFidelityProbe`（剣の手・刃の向き・刃筋・体幹・スタミナを体の候補ごとに、回し蹴りの練習の前 / 後、鎌の格子。`docs/plans/FORM_DECAY_STUDY.md`）/ 回し蹴りの練習の前後の動画 `... -- kickshin --video out.mp4 --compare yes --heights mid,high` |
| 動きの 1 枚（3 面の残像・軌跡・時系列の帯・動きの言葉・自然さ）と、不自然な瞬間の一覧（足の引っかかり・滑り・関節の隙間・震え・急な加速・自傷・支えの外の重心・浮き・目標を追えない・左右の取り違え） | `... -- motioncard --scene jab\|sword\|kick\|claw\|bout [--style champion] [--weapon katana --form kesa] [--kick roundhouse_mid] [--red-char a --blue-char b] [--from S --to S \| --hit N --hand Left] --out media_tmp/motion/<名前>` / `... -- motionaudit` に同じ引数（一覧 + 見つけた瞬間ごとの絵 `--audit-cards 6`）/ `... -- motionaudit --replay x.mrrep [--who blue]`。絵だけ描き直す: `py -3 tools/motioncard.py <名前>.motion.json [--from --to]`。言葉の辞書 `docs/MOTION_WORDS.md`、計画と定義 `docs/plans/MOTION_TOOLS_PLAN.md` |
| 並べ比べ（教科書 / 練習の後 / 手本を当たりの瞬間でそろえて 3 面に重ね、末端の速さと自然さの数の差・人の幅の中外を表に） | 名簿のキャラの剣: `... -- motioncard --scene sword --char jin --form shomen --tune textbook\|trained --card no --out media_tmp/motion/a`、手本の蹴り: `... -- motionhuman --export S03-T01_01`、重ねる: `py -3 tools/motioncard.py --compare a.motion.json,b.motion.json[,c] --labels 教科書,教育 [--before 0.5 --after 0.3] --out x.compare.png`（そろえる時刻 = 区間の最初の当たり、無ければ末端の最高速: `alignTime`） |
| 釣り合い（立つ・歩く）の絵・動画を撮る舞台（ロープ・ポスト・金網が脚を隠さない。面の高さは今までのリングと同じ `RingLayout.BalanceStage`: 1 辺 8 m・中央で 3 m 離れて始める・床に 10 cm / 50 cm の目盛り。全身を真横から水平に撮るカメラが被写体の水平のずれを追う: 被写体は青、`--camera-focus red` で赤。ほかの動画の撮り方・チェックサムは変わらない） | `... -- video --stage balance --red <A> --blue <B> --seconds S --out media_tmp/stage/<名前>.mp4`、同じ引数 `--stage balance` を `motioncard`（jab・bout）・`balance`・`statedump`（bout）にも。立つ・歩く・足の運びを撮る道具（`standdemo` など）は `BalanceStage.Layout(o)` と `BalanceStageCamera` を使う（`games/MiniRing.Arena/BalanceStage.cs`）。`--drill`・`--ring` とは一緒に使えない。対応しない場面（`motioncard` の sword・kick・claw・replay、`statedump` の bout 以外）では誤りにする。縁に柵は無い（ロープ・金網の当たりも無い）ので、試合（bout）を長く撮ると縁から落ちることがある。`standdemo` 系は `--stage balance` で青を真横から撮る |
| 会場（街のステージ、`docs/plans/STAGES_PLAN.md`）の試合を撮る・比べる: リングの後に静的な箱の部品を置く（`games/MiniRing/Venues/<id>.json`。位置はリングの面の中心から m。組み込みは `living-room`（部品なし = 会場を指定しない試合と同じ）・`crates`（木箱 2 つの見本）） | `... -- video --venue crates --red <A> --blue <B> --seconds S --out media_tmp/venue/<名前>.mp4`、`statedump --scene bout --venue <id>`。会場のファイルの道（`x.json`、Id はファイルの名前と同じ）も渡せる。会場の定義は記録（リプレイの版 18）に丸ごと入る（`games/MiniRing.Arena/VenueOption.cs`） |
| プレス工場（`press-factory`: 動くベルトコンベアと周期で下りるプレス、段 S1b）を撮る。コンベアの上から始める版は `press-factory.json` を写して `Id` と `Starts` を変えた物（`--venue x.json`）。潰れは `BoxingGame.PressCrushes`（応力・潰れた材質の最大の強さ）、板の様子は `BoxingGame.Presses` | `... -- video --venue press-factory --red champion --blue swarmer --seconds 14 --out media_tmp/venue/press.mp4`（`games/MiniRing/BoxingGame.Machines.cs`・`Venues/VenuePress.cs`） |
| 足場の会場（リングの無い会場、`building`）でボットが自分から落ちるか・押し出されて落ちるかを数える（段 S1 の完了の条件 ②）。`--blind 1` で地形の読みを外した比べ。`--verbose 1` で落ちた時刻・場所・体の状態と落ちる前 5 秒の様子、`--frames 4.8,5.6,blue` で区間の 1 歩ごと | `... -- venuebout --venue building --red champion --blue swarmer --bouts 10 --seconds 60 [--blind 1] [--verbose 1] --out docs/arena/venuebout.md`（`games/MiniRing.Arena/VenueBout.cs`） |
| 落ちる高さ × 床の材質で体がどう壊れるか（台の端から歩いて落ちる。死んだか・死因・意識・立てるか・傷み・床の衝撃のエネルギー） | `... -- falllab --heights 1,2,3,5,10,20,30 --materials concrete,wood,sand,net --seeds 1,2,3 [--after 5] [--rupture 0.2] [--verbose 1] --out docs/arena/falllab.md`（`games/MiniRing.Arena/FallLab.cs`） |
| 釣り合いの帳簿（`--scene replay --replay x.mrrep` で記録も。変更の前後は `py -3 tools/balancecard.py --compare 前.balance.json,後.balance.json --labels 前,後`。使い分けと順番は diagnose-body スキル。重心の運動量の変化を、床（足ごと・圧力中心）・外から足す近道（"型.メソッド" の名前つき）・相手の当たり・減衰に分け、残りで数え漏れを確かめる。外の力が無いとして要る床の力と作用点・支えの凸包からのはみ出し・CMP・捕捉点・脚の関節（足首・膝・股）が伝えたモーメント） | `... -- balance --scene stand\|walk\|push\|bout [--style champion] [--push 0.6 --push-at 1.5 --push-dir back] [--red --blue --who] [--from --to] --out media_tmp/balance/<名前>` → `.balance.txt`（要約）・`.csv`・`.json`、絵: `py -3 tools/balancecard.py <名前>.balance.json [--times 1.2,2.0]`。読み方と「何を変えるか」の表は `docs/BALANCE_LEDGER.md` |
| 試合の出来事の年表（いつ・誰が誰のどこへ・何で当たり、何が削れて、止まったか・倒れたか。打撃・武器の打撃・接触（切った・止まった。圧力・力・削れた材質・曲がり・通った力）・骨折・断絶・倒れ・死を、物理の量と被害者の脳しんとう・ダメージの変化つきで 1 行ずつ。読むだけで試合は変わらない） | `... -- hitlog [--scene bout\|fist\|katana\|replay] [--replay x.mrrep] [--red --blue --who red\|blue\|both] [--seed] [--seconds 20] [--from --to] [--kinds hits,cuts,bones,ko] --out media_tmp/hitlog/<名前>` → `.hits.csv`（1 行 1 出来事）・`.hits.txt`（要約・倒れる前 2.5 秒の打撃・骨折の原因の見込み・止まった接触・「次に見る」の motioncard / balance のコマンド）。読み方と「分からない量」は `docs/HIT_LOG.md` |
| 試合をテストの HUD（意識・スタミナ・血・脳の酸素・傷）のまま VFC の決まり（ダウンを数えず死まで）で撮る | `... -- video --red-char A --blue-char B --seed X --org vfc --rules vfc --out <名前>.mp4`（`--org vfc` は檻と団体の見せ方、`--rules vfc` は試合の決まり。中継の `--tv on` とは一緒に使えない） |
| 意識が何で落ち、戻るのに何が足りないか（脳しんとう・脳へ届く酸素・脳の組織、酸素の鎖、死までの残り）を時系列の絵に | `... -- video <試合の引数> --render off --vitals media_tmp/x.csv` → `py -3 tools/consciousplot.py media_tmp/x.csv [--corner blue\|red\|both] [--from S --to S]`（docs/VOXEL_DAMAGE.md「意識が戻る条件」） |
| 出血で弱っていく体を寄って撮る（構えて立つ体に傷を入れ、失った血・動脈の圧・脳の働き・意識・心臓の酸素を画面に。docs/VOXEL_DAMAGE.md「出血と脳の酸素」） | `... -- bleedvideo --wound heart\|liver\|carotid\|arm [--seconds 30] [--speed 1] [--camera follow\|fixed\|floor] [--style restrained\|dramatic] [--jet 係数] [--pulse 倍率] [--splash 倍率] [--from side\|front] [--dry 秒] [--fps 30] [--dist m] --out media_tmp/bleedvideo/<名前>.mp4`。傷ごとの倒れる・死ぬ時刻の表は Probe `BleedingProbe.TimeCourse`（`BLEED_WOUNDS` で行を選ぶ） |
| ボットがなぜそう選んだか（1 歩ごとの間合い・目指す間合い・休む度合い・危険度・開き・戦略・相手の読みと、乱数で選んだ所の候補・重み・引いた乱数・結果。読むだけ: 付けても試合は同じ。`balance`・`motionaudit` と同じ試合なので時刻をそのまま他の道具で見られる） | `... -- bottrace [--red champion --blue swarmer --who red\|blue --seed --seconds] [--replay x.mrrep] [--from --to] --out media_tmp/bottrace/<名前>` → `.bottrace.jsonl`・`.bottrace.txt`、絵: `py -3 tools/bottrace.py <名前>.bottrace.jsonl`。`docs/BOT_TRACE.md` |
| 人の幅（mocap: 極真の蹴り 18 本を motioncard と同じ式で測る。躍度・運動連鎖の順・床に着いた足の速さ・骨の長さのぶれ） | `... -- motionhuman [--dir data/mocap/kyokushin] [--out data/mocap/kyokushin/human_ranges.json] [--export <名前>]`。カードの「人の幅」の行と並べ比べの ○ ↓ ↑ が読む |
| 練習の共通の枠（練習の条件で選ぶ → 使わなかった条件で基準と対で比べ直す → `docs/arena/confirm.jsonl` → 前後の motioncard） | `PracticeFrame<TCandidate, TCase>`（games/MiniRing.Arena/PracticeFrame.cs）。移し替え済み: `... -- clawlab [--natural yes] [--cards yes]`（`--natural` は点から自然さの代価 `FormCost.OfNaturalness` も引く） |
| 回避の形を体の動きで測る | `... -- formlab --punch 3 --slot Weave --style swarmer [--set "HeadY=-0.8,Step=0.8"] [--cue 0] [--bouts 3]`（頭の横・上下・前の軌跡、腰の沈み、拳と頭の距離。`docs/BOT_PDCA.md`） |
| 団体の計量・ランキング・王座（docs/ORGS.md） | `... -- weighin --org ivf` / `rankings --org ivf --seeds 1,2,3 --report docs/arena/ivf_rankings.md` / `title --org ivf --winner a --loser b` |
| IVF の新人リーグ（docs/plans/IVF_PROSPECTS_PLAN.md） | `... -- circuit season --workers 24`（種から新人を作り興行を回す。tower32 で）/ `circuit register` / `circuit challenge --workers 5` / `circuit profiles` / `circuit report` / `circuit verify --bout s1-c02-heavy` |
| ボクセルの書き出し・確かめ | `... -- voxexport --out boxer.vox` / `voxcheck --in boxer.vox [--install yes]`（武器・はめる物は `weaponexport --out weapons.vox` / `weaponcheck --in weapons.vox [--install yes]`） |
| CT から体のボクセルを作る | `py -3 -I tools/ct-body/fetch.py survey`・`fetch.py subject s1029`（TotalSegmentator を範囲指定で 1 人ぶん、リポジトリの外 `../ct-data/` へ）→ `build.py s1029 --out ../ct-data/out`（部位の .vox）→ `render.py <今.vox> <CT.vox> --out compare.png`（正面・横・上・断面）。計画は `docs/plans/CT_BODY_PLAN.md` |

撮った動画・記録は、世代を区切るとき（`PhysicsVersion` を上げたマージ・大きな機能が master に入った）にワークツリーの分も含めて `media/<世代>/` へ移し、`docs/MEDIA.md` に足す。

動画を縮めるときは**音を残す**: `ffmpeg -i in.mp4 -vcodec libx264 -crf 30 -preset slow -vf scale=960:-2 -c:a aac -b:a 96k out_small.mp4`（`-an` は音を消す。過去にこれで音が消えた）。

## 警告にとどめるテスト（`Soft.Check`）

蹴りのように未成熟な所のテストは、`Soft.Check(bool ok, string what)`（tests/MiniRing.Tests/Soft.cs）で書く。条件が成り立たなければ `⚠ WARNING: <what>` をコンソールに出し、`Assert.Inconclusive` でそのテストを「結果なし」にする（失敗に数えない）。数の目安は書いたまま残るので、蹴りを磨いて目安に戻れば自然に通る。いまは KickShinTests と KickContactTests の、当たった本数・当たり先・転倒・足の部位に使っている。
### ガルヴァの骨格モーション

`dotnet run --project games/MiniRing.Arena -c Release -- galva-motion` で、7 本の BVH と見本動画を `.visualcheck/galva-motion` に出す。BVH は +Y が上、+Z が前、単位は m。ルートの前進を含み、足・腕・鎌まで 29 本のボーンがある。

| クリップ | 動き |
|---|---|
| `stalk` | 四拍の忍び足 |
| `trot` | 対角の二脚を組にした速歩 |
| `sweep` | 肩・肘から遅れて鎌が走る右横薙ぎ |
| `kesa` | 右上から左下に振り抜く右鎌の袈裟斬り |
| `cleave` | 両鎌の振り下ろし |
| `claw-thrust` | 踏み込んで左鎌で突く |
| `foreleg-thrust` | 三脚で支えて右前脚を突き出す |

`--only stalk,sweep` でクリップを選び、`--bones on` で骨格表示、`--render off` で BVH だけを書き出す。試合から独立した確認用ツールで、名簿のモデルから骨と形を読み、キーフレームと幾何 IK で姿勢を直接計算する。攻撃キーは前後の区間で速度をつなぎ、鎌の刃元から刃先までの軸と刃の内側の向きを個別に指定する。骨格動画の橙色の線が刃の内側を示す。

可動域付きガルヴァの Blender ファイルから、肩を支える胴体を固定した右鎌の軌道を生成できる。

```powershell
blender --background Galva-Attacks-Stable-Edge.blend --python-exit-code 1 --python tools/galva_analytic_cut.py -- --output Galva-Analytic-Target-Cut.blend
```

`--point X Y Z` はアーマチュア座標の刃先目標 [m]、`--direction X Y Z` は目標での進行方向、`--normal X Y Z` は切断面の法線。`--radius` で円弧の半径、`--rake` で刃の弦と半径のなす角を指定する。各関節の角速度上限 [deg/s] は `--rates` に肩の X・Y・Z、前腕のねじり、肘の屈伸、手首の順で渡す。`--runup` と `--follow` は目標前後の弧長 [m]、`--acceleration` は円弧に沿った加減速の上限 [m/s²]。これらはアニメーション用の設定値。

刃先の位置と刃面から肘の候補を幾何式で列挙し、ヤコビアンから各候補の速度上限を求める。円弧の全区間で可動域に収まる候補のうち、指定の助走と減速で目標を最も速く通過するものを `06 Analytic Target Sweep` に保存する。

同じ目標で腹（`Thorax`）と胸（`Chest`）のヨーを加える比較も生成できる。

```powershell
blender --background Galva-Analytic-Target-Cut.blend --python-exit-code 1 --python tools/galva_analytic_trunk_cut.py -- --output Galva-Analytic-Trunk-Cut.blend
```

両関節のひねり方を探索し、各候補について円弧全体の腕の可動域、角速度、足先の接地を確認する。腹と胸のヨーの上限はそれぞれ ±24°・±35°、角速度上限は 160°/s・200°/s。元の右鎌アクションと比較用の `07 Analytic Trunk Sweep` を出力ファイルの同じリグに収録する。

目標の位置・進行方向・切断面・刃の向きをまとめて試す場合は、同じリグから一括で生成できる。

```powershell
blender --background Galva-Attacks-Stable-Edge.blend --python-exit-code 1 --python tools/galva_analytic_cut_study.py -- --output Galva-Analytic-Target-Study.blend
```

生成できたアクションは、番号に続く `A` が腕のみ、`T` が胴体あり。同名の CSV に目標座標、角度、刃先の通過速度、全区間を生成できたかを記録する。腕で円弧全体を生成できない場合は、目標通過時の腹と胸の向きを変更する候補も試す。

同じ試験ファイルから、低い構え・鎌を引いた構え・前の技を振り終えた姿勢を横・縦・斜めの各目標につなげられる。

```powershell
blender --background Galva-Analytic-Target-Study.blend --python-exit-code 1 --python tools/galva_cut_starts.py -- --output Galva-Cut-Start-Study.blend
```

`S` で始まるアクションは各開始姿勢から目標を通るまでの比較、`C` は前の技も含む連続動作。準備区間は四足を接地させて関節の角速度と角加速度を制限し、いったん静止してから方向ごとの同一の解析円弧に合流する。CSV には準備時間、目標までの時間、開始時の手首と目標の座標を出す。

## 刃物の目標姿勢をコードから作る

`MiniRing.Motion.BladeCutPlan.TryCreate` に通過点、進行方向、平面法線、助走と振り抜きの距離を渡す。座標は計画開始時の体フレームで、距離は m。物打ちの位置、刃の傾き、構えと駆動に使う時間も指定できる。装備の寸法は `BladeCutGeometry.TryFromWeapon` で取得できる。

稽古では `Windup`、`Contact`、`FollowThrough` を個別の目標として使える。`Sample` は途中の握りの位置と武器の向きを返す。`ToCommand` はその姿勢を利き手と添え手の目標にする。実戦入力には `BladeCutPlayback.TryStart` と `TryRead` を使うと、現在の握りから計画し、計画開始時の座標を毎歩の体フレームへ変換する。

計画では、開始時の肩と腕長から円弧の両端と距離の極値を調べる。必要なら助走と振り抜きを短くする。通過姿勢で速さが最大になる時間配分を目標経路に与える。実測の速度と到達位置は、物理サーボ、姿勢の変化、武器の重さや接触に依存する。

## 対の道（`SupportPairFight`）の足を使う試合（2026-12-04）

- `boutstat [--bodies pair,monolith,pairstay,standard] [--pairs champion:swarmer,champion:champion] [--seeds 1,2,3,4,5,6] [--seconds 60] [--jobs 4] [--set 名前=値] [--out file.md] [--diag dir]`: ボット同士を体ごと・種ごとに回し、打たれずに倒れた数（前 3 秒に当たりが無い転倒）・倒れた数・当たり（頭・胴）・出した拳・動いた距離・倒れた時の様子（時刻・意識・張り・指令・重心の速さ）の表を出す。`--set` は対の道の層の調整値の上書き。`--legacyfriction yes` は 115 までの世界の摩擦（BodyVersion 116 の前後を比べる。`balance --tuning <名前>+legacyfriction` も同じ）。環境変数 `BOUT_TRACE=誰(0 赤・1 青):始め:終わり` で、その選手の経過（骨盤の高さ・縁・相手までの距離・重心の速さ・指令・足の位置と荷重・踏み出しの位相）を 0.1 秒ごとに標準エラーへ出す。`--diag dir` は打たれずに倒れた件ごとに倒れる前 3 秒の帳簿つき記録（TSV）と、踏み出し 1 歩ごとの記録（`dir_steps.tsv`）・捕捉誤差などの区間ごとの倒れた割合の表を出す。試合は変えない。60 秒 × 36 試合で約 5 分（4 並び）。結果の読み方と記録: `docs/plans/SUPPORT_PAIR_PLAN.md`「B7 の準備」。
- `standfoot [--red champion] [--blue swarmer] [--seed 1] [--seconds 30] [--start corners|center] [--set Name=値,...] [--out file.mp4]`: 対の道の体で足を使うボット同士の試合の動画（普通のリング。赤 = 人の側）。`--start center` は `boutstat` と同じ始め（中央から。boutstat の種の試合をそのまま撮れる）、`--set` は層（LocomotionTuning）の値の上書き（例 `--set WalkAcceleration=10`。基準と変更を並べる動画用）。
- 指令の量と向きの掃引: `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~SupportPairProbe.CommandSpeedSweep" --logger "console;verbosity=detailed"`（`PAIR_SECONDS` で秒数）。
