# 引き継ぎ: 試し斬り（竹の的）2026-12-19

枝 `claude/tameshigiri-879da2`（コミット 483a7752 と、この文書のコミット）。push・マージはしていない。仕組みの説明は [docs/TAMESHIGIRI.md](../TAMESHIGIRI.md)。ここは再開用。

## 作った物
- 材質: `MaterialTable.HumanBamboo`/`Bamboo`（密度 700・直角の強さ 10 MPa・引張 120 MPa・E 11 GPa・摩擦 0.35、`Doll` 換算）、`BoxerAnatomy.Bamboo`=35。`MaterialTable.Version` は 5 のまま、体の版 148 も上げていない（竹は試合で使わないため）。
- 的: `WeaponKind.BambooStalk`、`PropShapes.BambooStalk`（中空・節・木の台）、`Weapon.CreateShaped`、`BoxingGame.AddWeapon(kind, grid, …)`。`games/MiniRing/Training/Tameshigiri.cs`（`TameshigiriSpec`・`BambooRow`・`StalkState`・`TameshigiriResult.Score`）、`TameshigiriProbe.cs`（腕の無い刀の物差し）。
- ボットの練習: `SwordPractice.Swing` の `SwingScene`、`games/MiniRing.Arena/TameshigiriLab.cs`（`OpponentShifted`・CSV・動画・`--probe free`）、`SwingVideo` の `Camera`/`StatusLine`。`Usage.txt` に追記済み。
- テスト: `tests/MiniRing.Tests/TameshigiriTests.cs` 7 件（速い段）。速い段の全体は 1270 件中 1269 件が通り、落ちた 1 件（Usage.txt 漏れ）は直した。**tower32 の全テストは未実行**。

## 測った数字
- 腕の無い刀（竹 3 本）: 4 m/s 0 本・8 m/s 1 本・12 m/s 2〜3 本・16 m/s 以上 全部。傾き 45° は 12 m/s 以下でだけ減る。
- jin の流れる型（4 本・−0.25 m・種 2）: 教科書 do 0・gyaku-do 2・他 0 / 教育 do 4・gyaku-do 4・gyaku-kesa 2・kesa 0・men 0。生の CSV は `vgv-media/tameshigiri/forms_*.csv`。

## 分かったこと
- 峰打ちも 6 m/s 以上で刃と同じ本数を断つ（竹が鈍い棒に曲げ折られ、刃の狭さが効かない）。DEBT「竹の的」(3)。
- 型ごとに最適な `--distance` が違い、−0.3〜−0.1 m で結果が大きく動く。袈裟は刃先 22 m/s で 0 本（列の手前で止まる）。原因未調査。
- 列を型の開始前に立てると構えの刃が先に触れる → 型の開始時に立てる近道（DEBT (6)）。
- 本数は偶数が既定（構えの刃が中心線にある）。

## 未実装・次にやること
1. 竹の壁・節を実物へ寄せ、峰と刃で差が出るまで直す（体/材料の版を上げる。番号は統合役）。
2. 型ごとの距離の自動合わせ（`--distance` の探索）。
3. `vgv-fighter train` への組み込み: `TameshigiriLab.Run` の `Score` を FormTune 探索（CMA-ES）の評価に。使っていない種・間隔・本数で比べ直してから採る（§1.8）。
4. 袈裟が 0 本の理由の調査（`hitlog`・`motioncard`）。
5. 縦割れ（繊維方向の裂け）。
6. README のテスト件数・tower32 の全テスト（統合役）。

## 再開の順・コマンド
```
bash tools/remote-test.sh        # まず全テスト
dotnet run --project games/MiniRing.Arena -c Release -- tameshigiri --probe free --speeds 8,12,16,22 --tilts 0,15,30,45
dotnet run --project games/MiniRing.Arena -c Release -- tameshigiri --char jin --forms flow-kesa,flow-do --tune trained --seeds 2 --out E:/repos/ClaudeProjects/vgv-media/tameshigiri/x.csv
dotnet run --project games/MiniRing.Arena -c Release -- tameshigiri --char jin --form flow-do --tune trained --video E:/repos/ClaudeProjects/vgv-media/tameshigiri/x.mp4 --slow 6
py -3 tools/sheet.py E:/repos/ClaudeProjects/vgv-media/tameshigiri/x.mp4 --count 12
```
注意: この PC では `python` は Store のスタブ。`py -3` を使う。

## 確認用
- 動画: `E:/repos/ClaudeProjects/vgv-media/tameshigiri/v3.mp4`、1 枚: `v3.sheet.png`（古い v1・v2 は撮り直し前で無効）。
