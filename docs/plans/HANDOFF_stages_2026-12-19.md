# 会場（ステージ）と掴みの引き継ぎ（2026-12-19）

統合役ではなく「会場」キャンペーンの取りまとめのセッションから、新しいセッションへ渡すための文書。統合の枝 `claude/stages-plan`（bddeb652 と、この文書のコミット）。

## 1. 目的

リング以外の会場（Street Fighter のような横から見る 2.5D のマップ）を増やし、周りの物が物理でやり取りする（壊れる・押される・落ちる）。Gang Beasts から掴み・投げ・物を拾うを、軸（目標 → バネ、場合分けなし、材料で壊れる）に合わせて作り直す。計画は `docs/plans/STAGES_PLAN.md`。ユーザーはこのキャンペーンを自律で進めることを任せている（判断して進め、聞かない）。

## 2. 今までにやったこと（段と状態）

| 段 | 中身 | 状態 |
|---|---|---|
| S0 | 会場のファイル（`games/MiniRing/Venues/*.json`・`Venue.cs`）、`--venue` | master |
| S1 | 建設中のビル（リングの無い会場・材質の床・落ちた衝撃・ボットの地形の読み `Terrain`・横のカメラ）と CC0 の見た目（`VenueLook.Dress`、背景の街） | master |
| S1b | プレス工場（ベルト・油圧プレス `VenuePress`） | master |
| S4 | レストラン（陶器 `MaterialTable.Ceramic` の食器・動く机と椅子・関節で立つ粗いボクセルの NPC 店員 2・野次馬 2、`Crowd/`）、`VoxelVolumePipeline.MaxVolumes` 256 → 1024、リプレイ形式 21 | master |
| G | 掴み: 倒れた相手を引きずる / 持ち上げる（`GroundGrab`）、床の物を拾う・形から近い武器の型で振る・狙って投げる（`PropHandling`・`NearestWeapon`）、意図操作の G、体 145 → 146（統合で 147） | master |
| S1c | 解体現場: クレーンの振り子の鉄球（約 1.4 t・吊り線・クレーンが 40° の振れへエネルギーを足す）、レンガ（目地あり）とコンクリートのボクセルの壁（`VenueWall`・`SiteShapes`）、ボットが鉄球の通り道を 1.2 s 先まで読んで地形の危なさに足す。判断 127・リプレイ形式 22 | **統合の枝だけ（master へは未）** |

版（統合の枝の頭）: 体 147・判断 127・リプレイ形式 22。

## 3. 測った数字

- 全テスト（tower32、d388e9ce = S1c の統合）: 2436 件、2404 件が通り、0 件が落ち、32 件は実行されない。
- 速さ（S1c のセッションの perf、60 s、種 1〜3）: 解体現場で平均 4.8〜5.5 ms、p99 10.8〜12.6 ms（予算 16.7 ms 内）。レストランは NPC 1 人で +3.4 ms、店の物だけで +10 ms（NPC を 4 人に抑えた理由）。
- 鉄球: 振れの周期は 2π√(L/g) と 5% 以内。吊り線から外れて 13〜52 m/s に飛ぶ不具合を直し、最高 4.8 m/s（40° の振れの底の速さ）。

## 4. 採否

- 採った: 上の表のすべて。体の版の衝突（G の 146 と master の踏みつけの 146）は統合で 147。
- 採らなかった / 近道として残した: `docs/DEBT.md` の「会場の部品」「プレス工場」「拾える物」「掴みに行く腰の落とし方」「解体現場」などの項。

## 5. 未実装・既知の問題（次にやることの候補、上ほど先）

1. **master への早送り**: ユーザーがリポジトリの根で `git -C E:\repos\ClaudeProjects\myvrgame1 merge --ff-only claude/stages-plan`（このセッションは根の作業ツリーに書けない）。
2. **S1c の床が抜けて下の階へ落ちる**: 床の板は静的で壊れない。手順は `docs/plans/STAGES_S1C_HANDOFF.md` §2。
3. **止まった物どうしの接触が重い**（崩れた塊・店の物の両方。1 つの仕組みで直す、`docs/PERFORMANCE.md` §15）。
4. **体が縁から流れて落ちる**（足が浮いたままのステップ。S1 から）。
5. 武器のボットは地形を読まない／横から近づくと持ち上がらない／椅子の投げが届きにくい／鉄球の当たりは得点にならない／崩れた塊は拾えない。
6. 次の会場: S2 駅（`STAGES_PLAN.md` §3）、S3 貨物列車（§4）。

## 6. 再開の順

1. ユーザーに master の早送りが済んだか確かめる（`git log master -1` が bddeb652 以降か）。
2. 新しい作業は master から枝を切り、1 作業 1 ワークツリー（`docs/WORKFLOW.md`）。
3. 上の 5 の 2 か 3 から。段ごとの引き継ぎ: `STAGES_S1_HANDOFF.md`・`STAGES_S1C_HANDOFF.md`。

## 7. コマンド例（`...` = `dotnet run --project games/MiniRing.Arena -c Release --`）

- 動画: `... video --venue demolition|restaurant|building|press-factory --red champion --blue swarmer --seconds 40 --out <out>.mp4`、1 枚: `py -3 tools/sheet.py <out>.mp4 --count 12`
- 速さ: `... perf --scene fist --venue demolition --seconds 60 --seeds 2`
- 鉄球と壁の調べ: `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~DemolitionProbeTests" --logger "console;verbosity=detailed"`
- 全テスト: `bash tools/remote-test.sh all`（tower32）

## 8. 枝とコミット

- 統合の枝 `claude/stages-plan`: d388e9ce（S1c のマージ）・bddeb652（README の件数と CLAUDE.md §7）・この文書のコミット。
- 段のセッションの枝（統合済み、片付けてよい）: `claude/stage-s1-building-21058f`・`claude/stage-g-grab-ecc446`・`claude/stage-look-s1`・`claude/stage-s4-restaurant-1063e4`・`claude/practical-allen-bc45b3`（S1c）。

## 9. 確認用の動画（2026-12-19、bddeb652 で撮った）

`E:/repos/ClaudeProjects/vgv-media/stages/`
- `demolition_40s.mp4`（`.sheet.png`）: 壁が崩れてレンガの塊が床に残り、26〜30 s に鉄球が振れている。青が 1 回ダウン、赤の判定勝ち。
- `restaurant_40s.mp4`（`.sheet.png`）: 皿が床に散り、NPC が周りに立つ。26 s ごろ赤の右腕が肘から先で断たれる（**原因は未調査**。机・椅子・陶器との接触か、拳の打ち合いか。`... hitlog --venue restaurant` で 25〜27 s を見る）。
