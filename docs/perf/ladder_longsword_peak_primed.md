## 武器の当たりの実験系の梯子（`ladder --mode run`）

物理 112。1 フレーム = 240 Hz の 4 歩。各系を 5 回（暖機 1 回は捨てる）走らせ、フレームごとの中央値を取った。接触が同じフレームに始まるよう、成分を現すフレームを合わせてある。窓 = 最初の接触から 45 フレーム。拳の格子は作らない（グローブが Clash に数えられないため）。

### 1. 各系の結果（接触を含む窓）

| 系 | 種類 | 窓 | 最大 ms | p99 ms | 平均 ms | 14 ms 超 | 16.7 ms 超 | 近い掃き 自傷 / 相手 / 掃き直し / 武器どうし | 削れ 自傷 / 相手 / 武器どうし | 最も重いフレームの内訳 [ms]（武器・自傷・相手・掃き直し・武器どうし・Snap・RunCut） |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|
| base | なし | 45 | 0.7 | 0.7 | 0.67 | 0 | 0 | 0 / 0 / 0 / 0 | 0 / 0 / 0 | 全体 0.7: 0.0・0.0・0.0・0.0・0.0・0.0・0.0 |
| cut | 相手 | 84 | 5.9 | 5.9 | 1.11 | 0 | 0 | 0 / 68 / 4 / 0 | 128 / 483 / 0 | 全体 5.9: 4.7・0.0・4.5・0.1・0.0・0.1・4.1 |
| cut-stuck | 相手 | 45 | 2.5 | 2.5 | 0.91 | 0 | 0 | 0 / 63 / 2 / 0 | 0 / 33 / 0 | 全体 2.5: 1.3・0.0・1.3・0.0・0.0・0.1・0.7 |
| clash | 武器どうし | 46 | 17.8 | 17.8 | 1.22 | 1 | 1 | 0 / 0 / 0 / 27 | 0 / 0 / 5 | 全体 17.8: 16.8・0.0・0.0・0.0・16.7・1.1・1.0 |
| self-through | 自傷 | 62 | 25.2 | 25.2 | 3.49 | 1 | 1 | 246 / 0 / 0 / 0 | 213 / 0 / 0 | 全体 25.2: 24.1・24.0・0.0・0.0・0.0・0.1・23.4 |
| self-chest | 自傷 | 94 | 19.6 | 19.6 | 3.87 | 2 | 1 | 340 / 0 / 0 / 0 | 523 / 0 / 0 | 全体 19.6: 18.5・18.4・0.0・0.0・0.0・0.1・18.1 |
| clash-bind | 武器どうし | 80 | 3.8 | 3.8 | 0.84 | 0 | 0 | 0 / 28 / 0 / 20 | 0 / 10 / 0 | 全体 3.8: 3.0・0.0・3.0・0.0・0.0・0.1・2.8 |
| cut+clash | 相手・武器どうし | 84 | 22.5 | 22.5 | 1.52 | 1 | 1 | 0 / 73 / 4 / 40 | 128 / 483 / 5 | 全体 22.5: 21.2・0.0・4.5・0.1・16.4・1.2・5.1 |
| cut+self | 自傷・相手 | 94 | 17.1 | 17.1 | 4.30 | 1 | 1 | 390 / 67 / 4 / 4 | 455 / 484 / 0 | 全体 17.1: 15.6・12.5・2.8・0.1・0.0・0.1・14.8 |
| clash+self | 自傷・武器どうし | 94 | 36.4 | 36.4 | 4.13 | 2 | 1 | 340 / 0 / 0 / 27 | 523 / 0 / 5 | 全体 36.4: 35.1・18.3・0.0・0.0・16.6・1.2・19.0 |
| all | 自傷・相手・武器どうし | 94 | 27.2 | 27.2 | 4.69 | 2 | 2 | 390 / 67 / 4 / 45 | 455 / 484 / 5 | 全体 27.2: 25.6・4.4・4.5・0.1・16.3・1.2・9.4 |
| all-stuck | 自傷・相手・武器どうし | 94 | 38.1 | 38.1 | 4.56 | 2 | 1 | 366 / 66 / 7 / 27 | 642 / 36 / 5 | 全体 38.1: 36.4・18.4・1.1・0.0・16.7・1.2・19.9 |
| all-bind | 自傷・相手・武器どうし | 94 | 23.8 | 23.8 | 4.37 | 1 | 1 | 374 / 105 / 1 / 20 | 499 / 54 / 0 | 全体 23.8: 22.1・18.4・3.4・0.0・0.1・0.2・20.9 |

#### 最も重いフレームの枠（0.3 ms 以上）と数えた量

- base（全体 0.7 ms、削れ 0 セル）: Bepu 0.4、Control 0.3 / 
- cut（全体 5.9 ms、削れ 163 セル）: Weapons 4.7、ContactOther 4.5、SweepRun 4.4、RunCut 4.1、KernelBlow 3.9、Bepu 0.4、Control 0.3 / NearSweeps 6、Candidates 3325、ScanSamples 256、ChunksTested 105、DistanceRebuildCells 1225、ChunksCleared 21
- cut-stuck（全体 2.5 ms、削れ 13 セル）: Weapons 1.3、ContactOther 1.3、SweepRun 0.8、RunCut 0.7、KernelBlow 0.6、SweepSetup 0.5、Bepu 0.4、Control 0.4 / NearSweeps 2、Candidates 1588、ScanSamples 65、ChunksTested 8、DistanceRebuildCells 6188、ChunksCleared 63
- clash（全体 17.8 ms、削れ 0 セル）: Weapons 16.8、WeaponClash 16.7、ContactClash 16.7、SweepSetup 14.4、Snap 1.1、SweepRun 1.0、RunCut 1.0、SnapStiffness 1.0、KernelBlow 0.7、Bepu 0.5、KernelBlowMiss 0.5、Control 0.4、KernelPrepare 0.3、DriveFighter 0.3、ApplyControl 0.3 / NearSweeps 8、Candidates 8030、ScanSamples 324、ChunksTested 421、FilledRebuildCells 142688、BeamRebuildCells 141120、DistanceRebuildCells 332808、ChunksCleared 468
- self-through（全体 25.2 ms、削れ 55 セル）: Weapons 24.1、ContactSelf 24.0、SweepRun 23.6、RunCut 23.4、KernelBlow 22.9、KernelPrepare 0.5、Bepu 0.4、Control 0.4 / NearSweeps 5、Candidates 7495、ScanSamples 448、ChunksTested 28、DistanceRebuildCells 6930
- self-chest（全体 19.6 ms、削れ 118 セル）: Weapons 18.5、ContactSelf 18.4、SweepRun 18.3、RunCut 18.1、KernelBlow 17.7、KernelPrepare 0.4、Bepu 0.4、Control 0.3 / NearSweeps 3、Candidates 7966、ScanSamples 77、ChunksTested 61、ChunksCleared 3
- clash-bind（全体 3.8 ms、削れ 8 セル）: Weapons 3.0、ContactOther 3.0、SweepRun 2.8、RunCut 2.8、KernelBlow 2.1、KernelPrepare 0.6、KernelPrepareMiss 0.5、Bepu 0.3 / NearSweeps 4、Candidates 8290、ScanSamples 163、ChunksTested 176、BeamRebuildCells 720、DistanceRebuildCells 1225、ChunksCleared 61
- cut+clash（全体 22.5 ms、削れ 163 セル）: Weapons 21.2、WeaponClash 16.4、ContactClash 16.4、SweepSetup 14.4、SweepRun 5.4、RunCut 5.1、KernelBlow 4.5、ContactOther 4.5、Snap 1.2、SnapStiffness 1.0、KernelPrepare 0.6、Bepu 0.5、KernelBlowMiss 0.5、Control 0.4、KernelPrepareMiss 0.4、DriveFighter 0.3、ApplyControl 0.3 / NearSweeps 14、Candidates 11355、ScanSamples 580、ChunksTested 525、FilledRebuildCells 142688、BeamRebuildCells 141120、DistanceRebuildCells 334033、ChunksCleared 490
- cut+self（全体 17.1 ms、削れ 137 セル）: Weapons 15.6、SweepRun 15.1、RunCut 14.8、KernelBlow 14.2、ContactSelf 12.5、ContactOther 2.8、KernelPrepare 0.6、Bepu 0.5、FighterSplit 0.4、Control 0.4、RunMass 0.3、DriveFighter 0.3 / NearSweeps 9、Candidates 10378、ScanSamples 351、ChunksTested 483、DistanceRebuildCells 1225、ChunksCleared 186
- clash+self（全体 36.4 ms、削れ 118 セル）: Weapons 35.1、SweepRun 19.2、RunCut 19.0、ContactSelf 18.3、KernelBlow 18.2、WeaponClash 16.6、ContactClash 16.6、SweepSetup 14.4、Snap 1.2、SnapStiffness 1.0、KernelPrepare 0.7、Bepu 0.5、KernelBlowMiss 0.5、Control 0.4、DriveFighter 0.3、ApplyControl 0.3、KernelPrepareMiss 0.3 / NearSweeps 11、Candidates 15996、ScanSamples 401、ChunksTested 482、FilledRebuildCells 142688、BeamRebuildCells 141120、DistanceRebuildCells 332808、ChunksCleared 471
- all（全体 27.2 ms、削れ 203 セル）: Weapons 25.6、WeaponClash 16.4、ContactClash 16.3、SweepSetup 14.3、SweepRun 9.8、RunCut 9.4、KernelBlow 8.5、ContactOther 4.5、ContactSelf 4.4、Snap 1.2、SnapStiffness 1.0、KernelPrepare 0.9、KernelBlowMiss 0.6、Bepu 0.5、KernelPrepareMiss 0.5、Control 0.4、FighterSplit 0.4、RunMass 0.3、DriveFighter 0.3、ApplyControl 0.3 / NearSweeps 15、Candidates 18230、ScanSamples 521、ChunksTested 627、FilledRebuildCells 142688、BeamRebuildCells 141120、DistanceRebuildCells 332808、ChunksCleared 495
- all-stuck（全体 38.1 ms、削れ 131 セル）: Weapons 36.4、SweepRun 20.1、RunCut 19.9、KernelBlow 19.0、ContactSelf 18.4、WeaponClash 16.8、ContactClash 16.7、SweepSetup 14.9、Snap 1.2、ContactOther 1.1、SnapStiffness 1.0、KernelPrepare 0.9、Bepu 0.5、KernelBlowMiss 0.5、Control 0.5、KernelPrepareMiss 0.4、DriveFighter 0.3、ApplyControl 0.3 / NearSweeps 13、Candidates 17584、ScanSamples 466、ChunksTested 490、FilledRebuildCells 142688、BeamRebuildCells 141120、DistanceRebuildCells 338996、ChunksCleared 533
- all-bind（全体 23.8 ms、削れ 133 セル）: Weapons 22.1、SweepRun 21.1、RunCut 20.9、KernelBlow 19.7、ContactSelf 18.4、ContactOther 3.4、KernelPrepare 1.2、KernelPrepareMiss 0.6、Bepu 0.5、SweepSetup 0.5、Control 0.5、DriveFighter 0.3、ApplyControl 0.3 / NearSweeps 9、Candidates 17559、ScanSamples 323、ChunksTested 336、BeamRebuildCells 720、DistanceRebuildCells 7413、ChunksCleared 97

### 2. 足し算になるか（組み合わせの系を、1 種類だけの系の和と比べる）

予測 = 基準 + 各成分の（1 種類だけの系 − 基準）を、現れるフレームの差だけずらして足したもの。観測 / 予測 が 1 なら独立（足し算）、1 を超えれば成分どうしが互いの費用を増やしている。

| 系 | 観測の最大 ms | 予測の最大 ms | 窓の合計 観測 / 予測 [ms] | 比 | 種類別の合計 観測 / 1 種類だけの系の和（自傷・相手・掃き直し・武器どうし） |
|---|---:|---:|---|---:|---|
| cut+clash | 22.5 | 22.4 | 127.5 / 116.7 | 1.09 | 0.0 / 0.0、24.5 / 24.4、0.2 / 0.2、28.2 / 19.2 |
| cut+self | 17.1 | 25.0 | 404.7 / 401.4 | 1.01 | 280.1 / 275.3、24.1 / 24.7、0.3 / 0.3、0.3 / 0.0 |
| clash+self | 36.4 | 36.5 | 388.6 / 389.0 | 1.00 | 276.0 / 275.4、0.5 / 0.6、0.1 / 0.1、19.7 / 19.2 |
| all | 27.2 | 41.5 | 440.5 / 424.8 | 1.04 | 280.5 / 275.1、24.0 / 24.9、0.3 / 0.3、29.7 / 19.3 |
| all-stuck | 38.1 | 38.3 | 429.0 / 398.4 | 1.08 | 299.1 / 275.3、9.1 / 8.2、0.5 / 0.2、19.9 / 19.3 |
| all-bind | 23.8 | 24.5 | 411.1 / 389.2 | 1.06 | 288.2 / 275.7、23.7 / 15.8、0.3 / 0.2、1.8 / 1.4 |
