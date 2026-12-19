# 引き継ぎ: 刀の一本勝負で「華麗に勝つ」ボットを育てる（脳の進化）2026-12-19

枝 `worktree-ladder`（ワークツリー `.claude/worktrees/ladder`）。master との差は 18 コミット（`git log master..HEAD`）、すべてコミット済み。
計画と判断の本体は [BRAIN_EVOLUTION_PLAN.md](BRAIN_EVOLUTION_PLAN.md)、殿堂は `docs/arena/ladder/katana-ippon/`。

## 1. 目的（ユーザーの言葉から）

- 「相手の攻撃を避けながら、華麗に勝つボット」。そのための剣の練習用の特殊ルール = **一本勝負**: 自分は有効打を受けず、相手に有効打を 1 本取れたら勝ち。同じ間（反応の時間 `BotStyle.MinReactionTime` 0.2014 s）の中で両方受けたら**相打ち**（引き分け）。
- 鍛え方は「進化的アルゴリズムで大枠を変え、PPO で最適化」。判断（BRAIN_EVOLUTION_PLAN §2）: PPO を先にせず、**形の進化（エージェントが Luau の脳を書く）→ 係数の CMA-ES → 頭打ちなら PPO**。

## 2. 今までにやったこと

| 物 | 中身 | 場所 |
|---|---|---|
| 一本勝負のルール | `MatchRules.Ippon(seconds)`（有効打 = 1 発のダメージ ≥ 3、相打ちの窓 0.2014 s、時間切れは「一本なし」で引き分け）。判定は純粋な状態機械 `IpponJudge` | `games/MiniRing/BoxingGame.Ippon.cs`・`BoxingGame.cs`・テスト `tests/MiniRing.Tests/IpponRuleTests.cs`（5 件、通る） |
| 殿堂を一本勝負で | `hall init --ippon 3`、殿堂の点・関門・練習が一本勝負で回る | `Hall/HallStore.cs`・`HallCommand.cs`・`HallTrain.cs`・`RosterLeague.cs` |
| 脳の群れの採点 | `hall pool --dir D --base B --scripts F [--top 4 --seeds 12 --seed-base N --parallel 12]`: フォルダの `*.luau`（と `<名前>.params.json`）を B の体と教育に載せ、上位の相手と戦わせる。**相手ごとの点の列**つき | `Hall/HallPool.cs`、結果は `F/pool.md`・`pool.json` |
| 脳の係数の仕様を作る | `py -3 tools/brain-spec.py <脳.luau> <spec.json> [--params start.json]`（`p("名前", 既定)` を全部拾って範囲を作る） | `tools/brain-spec.py` |
| 動画を殿堂と同じ試合に | `video ... --settle 0`（試合前の助走を 0 にすると同じ種で殿堂・リーグと同じ試合）、`--rules ippon` で一本勝負 | `VideoMaker.cs`・`Program.cs` |
| 遠隔で殿堂を回す | `bash tools/remote-hall.sh <殿堂> [--host raytrek] -- <hall の引数>`。返りは「送ったコミットから変わったファイルだけ」を上書き、confirm.jsonl は新しい行だけ足す。走らせる前に前回のログを消す | `tools/remote-hall.sh` |

## 3. 測った数字（殿堂 katana-ippon、45 秒、一本 = ダメージ 3）

殿堂の上位: 1 位 **jin-f1-t2**（Elo 1838、勝ち点 0.91）、2 位 jin-k1-t2、3 位 jin-k0-edgar-forms、4 位 jin-k0-busy。

**中心の事実**: 同じ教育（f1-t2 の教育）どうしは同じ距離（約 3 m）で同時に飛び込み、互いの首を同じ瞬間に斬る → **1 位との試合は全部相打ち**（関門 80 試合で 80 相打ち）。決着はほぼ 3.4 s の最初の交差で決まり、種を変えてもほぼ同じ試合になる。

| 試し | 何を | 1 位との点 | 2〜4 位 | 採否 |
|---|---|---|---|---|
| g0（9 本）/ g0f / g1（8 本） | 戦術の脳（先の先・後の先・様子見…） | — | 全体で rules-only（+0.51）以下 | 不採用（脳が教育の選びを壊す） |
| jin-i1 | 教育の CMA-ES（一本勝負で） | 0.0（全相打ち） | +0.94 / +0.88 | 関門落ち |
| jin-nt1 | 相打ちを避ける脳の CMA-ES | 0.0 | 上回る | 関門落ち |
| jin-gs1 / jin-gs2 | 後の先の脳の CMA-ES（gs2 は 1 位に重み 4） | 0.0 | +0.9 / +0.6 | 関門落ち |
| jin-ss1 | 先の先の脳（27 係数） | — | 平均 −0.4 のまま | 不採用（関門にかけず） |
| jin-lr1 | 飛び込みの外で待つ脳（lunge-read） | 磨くと rules へ戻った | — | 不採用（関門にかけず） |
| **g3 掃引** | 技 23 × 距離 4 の「間合いの外から先に打つ」 | **首切り（kubi-giri）2.8〜3.6 m・前蹴り 3.2 m で +1.00（全一本）** | — | 関門と同じ種で回した → g3b で比べ直し |
| **g3b（使っていない種 810000..、上位 4 × 12 種 × 両コーナー）** | g3 の上位 | **首切り +1.00、前蹴り +1.00** | 首切り +0.00 / −0.17 / −0.38、前蹴り +0.21 / +0.17 / +0.13（rules-only は +0.92 / +0.71 / +0.58） | 1 位にだけ効く。全体では rules-only 以下 |

読み: 1 位は約 3 m から飛び込むので、届きの長い技を先に出すと刃が届く前に一本が入る。2〜4 位は飛び込まずに待つので、同じ技は空を切って返される。

## 4. 未実装・止めた物

- **g4（止めた所）**: 「迫る相手にだけ間合いの外から先に打つ」脳（`evo/g4/reach-kubi.luau`・`reach-maegeri.luau`。出すかを相手の迫り `closing`・`opponentSpeed`・`bladeApproach` の連続の点数と `pick` で決める。相手の名前では分けない）。CMA の仕様 `brain/reach-kubi-spec.json`・`reach-maegeri-spec.json`（11 係数）。手元の小さな確かめ（上位 2 × 1 種）は reach-kubi +0.75（1 位 +1.00、2 位 +0.50）。**練習（jin-rk1 raytrek・jin-rm1 tower32）は引き継ぎの指示で 0 世代目の前に止めた**（結果なし）。
- PPO（段 D）: 未着手。
- 全テスト（`bash tools/remote-test.sh`）: マージの後に回していない。一本勝負のテスト 5 件だけ手元で通した。
- master への統合: していない（プッシュもしていない）。

## 5. 次にやること（再開の順）

1. g4 の 2 本を CMA-ES で磨く（下のコマンド。1 本 20 世代で約 35 分）。点の上がり方と、2〜4 位への点が rules-only（+0.92 / +0.71 / +0.58）へ近づくかを見る。
2. 良い方を関門へ（`hall challenge`）。1 位に勝ち越し、2〜4 位に負けなければ殿堂に入る。
3. 入ったら `video --rules ippon --settle 0` で 1 位との試合を撮り、`tools/sheet.py` で確かめてユーザーへ。「華麗さ」（受けずに取る）は動画で見る。
4. 迫りの読みで足りなければ、脳の形を変える（例: 1 位の飛び込みの拍子を `closing` の山で読み、待つ相手には教育のまま）。形の進化はサブエージェントに 8〜12 本書かせ、`hall pool` で採点する（BRAIN_EVOLUTION_PLAN §3）。
5. 枝を出す前に全テストを tower32 で（`bash tools/remote-test.sh`）。

## 6. コマンド例（ワークツリーの根で）

```bash
H=docs/arena/ladder/katana-ippon
# 練習（遠隔）。--focus 4 は 1 位との試合に重み 4（g4 は全体に効かせたいので付けない）
bash tools/remote-hall.sh $H --host raytrek -- train --parent jin-f1-t2 --id jin-rk1 --gens 20 --lambda 12 --seeds 12 --top 4 --parallel 14 --sigma 0.25 --seed 71 --brain $H/brain/reach-kubi-spec.json
bash tools/remote-hall.sh $H -- train --parent jin-f1-t2 --id jin-rm1 --gens 20 --lambda 12 --seeds 12 --top 4 --parallel 12 --sigma 0.25 --seed 72 --brain $H/brain/reach-maegeri-spec.json
# 終わったら candidates を消してコミット（remote-hall は殿堂に未コミットの変更があると走らない）
rm -rf $H/train/jin-rk1/candidates && git add -A $H docs/arena/confirm.jsonl && git commit -m "docs: jin-rk1"
# 関門
bash tools/remote-hall.sh $H -- challenge --fighter $H/train/jin-rk1/jin-rk1 --id jin-rk1 --parent jin-f1-t2 --note "reach brain" --parallel 12
# 脳の群れの採点（使っていない種で）
bash tools/remote-hall.sh $H -- pool --base jin-f1-t2 --scripts $H/evo/g4 --top 4 --seeds 12 --seed-base 830000 --parallel 12
# 動画（殿堂と同じ試合）
dotnet run --project games/MiniRing.Arena -c Release -- video --red-char $H/train/jin-rk1/jin-rk1 --blue-char $H/members/jin-f1-t2/fighter.json --seed 703000 --seconds 45 --rules ippon --settle 0 --out media_tmp/ippon/rk1.mp4
py -3 tools/sheet.py media_tmp/ippon/rk1.mp4 --from 5 --to 8 --count 12
```

## 7. 気をつけること（今日踏んだ物）

- **動いている `remote-hall.sh` を書き換えない**: bash はスクリプトを少しずつ読むので、走っている最中に書き換えると後半が壊れる（jin-lr1 の返りが壊れ、raytrek から手で `scp` した）。書き換えは別のファイルで作り、走っている物が終わってから入れる。
- **掃引を関門の種（703000..）で回さない**: その種に合わせ込む。g3 はそうしてしまったので g3b で比べ直した。pool の `--seed-base` は 800000 台などを使う。
- **遠隔のビルドは時々落ちる**（MSBuild のノードが落ちる、exit 6）。やり直せば通る。ビルドサーバーを止める行は他のセッションを巻き込むので入れない。
- 遠隔の実行が途中で切れたら、結果は `<host>:%USERPROFILE%\repos\rt-hall-ladder\src\<殿堂>\train\<id>` に残っている（`scp -r` で取る）。
- tower32 は他のセッションのテストも走る。重なると遅くなる。

## 8. 動画（確かめ用）

`E:/repos/ClaudeProjects/vgv-media/katana-ippon/`
- `mirror_aiuchi_seed703000.mp4`（と `.sheet.png`）: 1 位どうし（jin-f1-t2 × 2）。同時に飛び込み互いの首を斬る相打ち（試合 3.5 s、両者 NECK 19）。今の課題そのもの。
- `kubi-giri_vs_champion_seed703000.mp4`（と `.sheet.png`）: 首切りを間合いの外から先に出す脳（赤、g3 の r23-32）が 1 位（青）から一本（試合 3.0 s）。

## 9. 枝とコミット

- 枝 `worktree-ladder`、先頭はこの文書のコミット。主なコミット: `1c6cbefd`（video --settle）・`f625856d`（brain-spec.py）・`f6c0111c`（pool の相手ごとの列）・`ed6aeb46`（g3 掃引）・`c4af1f36`（g4 の脳と仕様）・`a30b9613`（remote-hall の直し）。
- 一本勝負のルール・`hall pool`・殿堂 katana-ippon の始まりは、それより前のコミット（`git log master..HEAD` に無い物は master に入っている）。
