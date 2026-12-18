# 段 S1（建設中の高層ビル）の引き継ぎ（2026-12-12、枝 `claude/stage-s1-building-21058f`）

利用量の都合で、キリのいい所で止めた。計画は `docs/plans/STAGES_PLAN.md` §2・§1.2、やったことの記録は同 §11 の S1 の項。

## 済んだこと（この枝のコミット 1 つにまとめた）

- リングの無い会場（`Venue.Ring`・`Starts`・`OutBelow`・`View`、部品の `Material`）と、会場の形から引く試合の決まり（`BoxingGame.SeatSpot`・`NeutralSpot`・`IsOut`・`OutCall`、`Ring.Bare`）。
- 足の下の当たりの面 `Venues.Terrain`（床の衝撃・破片・生む高さ・地形の読みが同じ面を引く）と床の材質 `Venues.SurfaceMaterial`（直列のばね、キャンバスで 1）。
- 落下の壊れ方: 床の衝撃の潰す量に上限なし・臓器の裂け（`FighterTuning.OrganRupturePerExcess` 0.2、`BoxerBody.Bruise`）・柔らかい床で頭の回転を小さく。
- ボットの地形の読み `Bots.TerrainRead`（`BoxerBot.Read` の最後の指令と、審判の指示の歩き `BoxingGame.KeepFooting`）。
- `Venues/building.json`、横から映すカメラ（`VideoMaker.SideStageCamera`・`CameraFollow.SideStageDirection`）、空の背景（`ArenaLook.Sky`、動画だけ）。
- 道具: `falllab`・`venuebout`（`--blind`・`--verbose`・`--frames`）、`intentvideo --venue`。
- テスト: `StageTerrainTests`（速い 10 件）・`StageBuildingTests`（slow 3 件）。
- 版: 体 129・判断 91（docs/VERSIONS.md に 1 行ずつ。⚠ 判断 91・92 は並行の未マージの枝も使っている: 統合役が決め直す）。
- 文書: DEBT「会場の部品」・GRAPPLING §9.1・VOXEL_DAMAGE（裂け）・TOOLS（falllab・venuebout）・STAGES_PLAN §11。

## 確かめた数字

- 既定のリングの試合: 変更前のビルドと `statedump --scene bout` の全部の歩のチェックサムが一致（種 1・2 の 8 s、種 1・3 の 60 s、`--venue crates` 種 1 の 8 s）。ただし重い一撃（臓器の打撲 > 1）・939 J を越える床の衝撃・リングの外の床では変わりうる（レビューの指摘。会場で分けないための変化）。
- falllab（docs/arena/falllab.md、最終のモデル）: コンクリートへ 1〜3 m は立てて意識あり、5〜10 m は生きて意識を失う、12〜20 m で 2/3、30 m で 3/3 が死ぬ。ネットは 30 m でも 0/3。
- venuebout（2 組 × 10 試合 × 60 s、**最後の 2 つの直しの前**）: 地形を読むと 立っていて自分から落ちた 0・体が流れて落ちた 3・押し出されて 1。読まないと 自分から 37・倒れて転げ落ちた 26・押し出されて 40。
- テスト: `StageTerrainTests`・`StageBuildingTests`・`VenueTests`・`TestSuiteRulesTests` の 28 件が tower32 で通った（足場の板を広げる前。広げても試験の点は板の上のまま）。

## 途中のこと（再開でまずやる）

1. **venuebout を撮り直す**（`docs/arena/venuebout.md` は撮り直しの途中で止めたので今は無い）: 最後に入れた 2 つの直し（`TerrainRead.Hold` を勾配 0 でも先の危なさで見る・ステップは 1.0 m 先を見る／足場の板を縁に沿って幅 1.5 m に・ネットを縁まで）の後の数字を取る。
   `cd games; for p in "champion swarmer" "swarmer champion"; do set -- $p; for b in "" "--blind 1"; do dotnet run --no-build --project MiniRing.Arena -c Release -- venuebout --red $1 --blue $2 --bouts 10 --seconds 60 $b --out ../docs/arena/venuebout.md; done; done`（約 15 分）。STAGES_PLAN §11 と VERSIONS.md の判断 91 の数字を直す。
2. **全テスト** `bash tools/remote-test.sh`（tower32、約 5 分）。まだ一度も回していない（止めた）。
3. **動画**: `media_tmp/stage/building_60s.mp4`（種 1・60 s、空の色の前のビルド）は見た: 床の上で 60 秒戦って判定。空と広げた足場で撮り直しの途中で止めた: `video --venue building --red champion --blue swarmer --seed 1 --seconds 60 --out media_tmp/stage/building_60s.mp4` → `py -3 tools/sheet.py ...`。落下の動画 `media_tmp/stage/fall_scaffold.mp4`（`intentvideo --venue media_tmp/stage/building-fall.json --script media_tmp/stage/walk_back.json --blue champion --seconds 10`）は見た: 赤は足場の板の縁に当たって外へ滑り地上で死んだ（`hitlog --scene replay` で読んだ）が、カメラは床の 4 m 下より下を追わないので着地は枠の外。
4. ユーザーへ動画を送る（SendUserFile、30 MiB 未満）・報告・枝にコミット（済み）。

## 次の一歩（S1 の外、別の作業）

- **体が流れて落ちる**（体の側の不具合。S1 の残りの自分からの落下はすべてこれ）: 片足を振り出している最中にステップを放つと、足が着かないまま減速が効かず 2 m/s で流れ続ける。再現 `venuebout --red swarmer --blue champion --seed 2 --bouts 1 --seconds 5.6 --frames 4.8,5.6,blue`（4.9 s に後ろへのステップ、その後 0.8 s 以上 片足が S のまま）。平らな床・立った構えからのステップは 0.79 m で止まる（調べた）。直すのは `Fighter.Step`・足の運び（diagnose-body、`balance` を前後に）。
- 武器の型のボット・倒れた相手への攻め・爪の型は地形を読まない（DEBT「会場の部品」(5)）。
- 落ちた体を追う撮り方、デスクトップ・VR のホストの空の色。

## 気づいた落とし穴

- `venuebout` と `video` は同じ種でも別の試合になる（video は団体の舞台 `TvShowRules.Stage`・歩の刻みが違う）。venuebout で見つけた時刻を動画で見るには venuebout の `--frames`／`--verbose` で読むか、記録を作る道具を足す。
- 位置の危なさは胴の真下だけで見ると、縁から胴が乗り出した瞬間に下の階を「立っている面」と読んで危なさが消えた（`Terrain.StandHeight` は足の広がり 0.35 m で見る）。
- ネットは体を傷めないので、傷みだけで読むとボットはネット側の縁から平気で落ちた。場の外へ落ちて負ける見込みも危なさに入れた（`Terrain.Danger`）。
- 技の踏み込み（`GroundDrive`・肘・掴み）は足運びの後に足されるので、読みは指令ができた最後の 1 か所で掛ける。
- 会場のファイルは // の注釈つき（Python の json では読めない）。会場の Id は小文字の英数字とハイフンだけ。
- 背景で回したプロセスが Release の dll を掴むと build が落ちる: 動画は `-o <scratch>/nbin` の別の出力で作った。

## 再開の記録（2026-12-18）

- master 3b2f9cec を取り込んだ（マージのコミット 3fec1c2c）。版は master の次へ: 体 129 → **144**・判断 91 → **123**・記録の形式 18 → **19**（master の 18 = 構えの足。会場の欄はその次）。⚠ 枝 `claude/stage-g-grab-ecc446` も同じ番号を使いうる: 統合で決め直す。
  - 衝突の解き方: `BoxingGame` の引数は master の `Mind`・台本の後ろに `Venue`。破片の床は地形の面のまま、master の `_blood.ClearDrops()` を足した。部屋の飾りは `HasRing && !FlatBodies`。動画は master の見る AI 向けの `--look bare`（`BareCamera`）と横から映す `SideStageCamera` を両方残し、背景は bare でなければ `ArenaLook.BackgroundOf(g)`。
  - 血の染み（master の `BloodSpill`、描画だけ）はリングの面の高さの 1 枚の床にだけ落ちる: 足場の会場で下の階・地上へ落ちた体の血は宙に残る（見た目だけ。足場の段の残り）。
- venuebout（最終の読み・足場、docs/arena/venuebout.md）: 読むと 自分から 0・流れて 1・倒れて転げ落ちた 3・押し出されて 0・落ちて死んだ 1。読まないと 23・0・29・40・13。**体が流れて落ちる不具合は master でも残っている**（1 回）。
- 全テスト（tower32、3fec1c2c）: 2305 件のうち 2303 通過、落ちた 2 件はどちらも master で増えた規則の検査に S1 の分が無かった所（`ArenaUsageTests`: Usage.txt に `falllab`・`venuebout` を足した／`ArchitectureRulesTests.EverySenseField_IsClassified`: `FighterSense.Terrain` を Match（会場の静的な形）に分類した）。直した後、その 2 クラスの 19 件が通った。
- 動画 `media_tmp/stage/building_60s.mp4`（種 1・60 s、体 144・判断 123、空と縁に沿った足場）を撮り直して見た: 2 人とも床の上で 60 秒、ジャブ・ストレート・フック・回避が出て、赤の判定勝ち（49.6 s に赤の上腕の骨折）。ユーザーへ送った。
- 次の一歩（S1 の外）は上の「次の一歩」のまま: 体が流れて落ちる不具合（master でも残る）、武器の型のボットの地形の読み、落ちた体を追う撮り方、下の階に落ちる血の染み。
