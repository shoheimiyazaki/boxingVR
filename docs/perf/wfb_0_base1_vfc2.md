## perf vfc2（2026-12-01 00:53、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.4 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.37 | 4.46 | 12.45 | 20.07 | 81.79 | 1.8% | 602 / 2 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.608 | 11.3% | 1.51 | 1.63 | 11.83 |
| 　Perception | 0.134 | 2.5% | 0.44 | 0.66 | 8.26 |
| 　BotRead | 0.073 | 1.4% | 0.39 | 0.17 | 11.22 |
| 　DriveFighter | 0.385 | 7.2% | 0.66 | 0.77 | 3.88 |
| 　ApplyControl | 0.373 | 7.0% | 0.61 | 0.71 | 2.42 |
| 　FighterStamina | 0.063 | 1.2% | 0.10 | 0.11 | 1.77 |
| 　FighterStanding | 0.266 | 5.0% | 0.43 | 0.50 | 2.07 |
| 　ControlTail | 0.014 | 0.3% | 0.02 | 0.03 | 0.25 |
| PreBepu | 0.023 | 0.4% | 0.04 | 0.04 | 0.24 |
| 　Remember | 0.011 | 0.2% | 0.02 | 0.02 | 0.11 |
| Bepu | 0.734 | 13.7% | 1.41 | 1.77 | 13.72 |
| CanvasImpacts | 0.010 | 0.2% | 0.02 | 0.02 | 0.47 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.02 | 0.49 |
| Weapons | 3.892 | 72.5% | 26.42 | 34.38 | 76.26 |
| 　MayTouch | 0.048 | 0.9% | 0.07 | 0.06 | 0.28 |
| 　SweepSetup | 0.195 | 3.6% | 0.29 | 0.23 | 6.59 |
| 　SetupRelative | 0.057 | 1.1% | 0.07 | 0.05 | 0.41 |
| 　SetupFar | 0.037 | 0.7% | 0.06 | 0.06 | 1.94 |
| 　SweepRun | 3.324 | 61.9% | 24.09 | 32.27 | 73.57 |
| 　RunCut | 3.275 | 61.0% | 23.43 | 31.33 | 71.91 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.034 | 0.6% | 0.60 | 0.87 | 2.50 |
| 　Snap | 0.147 | 2.7% | 0.74 | 0.64 | 8.95 |
| 　SnapStiffness | 0.021 | 0.4% | 0.27 | 0.09 | 8.75 |
| 　SnapFind | 0.124 | 2.3% | 0.47 | 0.54 | 1.12 |
| 　Bend | 0.009 | 0.2% | 0.03 | 0.04 | 1.51 |
| 　Cut | 0.029 | 0.5% | 0.95 | 0.90 | 16.02 |
| 　Debris | 0.005 | 0.1% | 0.07 | 0.11 | 3.16 |
| 　WeaponClash | 0.149 | 2.8% | 0.10 | 0.09 | 6.73 |
| 　ClashAfter | 0.002 | 0.0% | 0.00 | 0.00 | 3.18 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　ContactSelf | 2.357 | 43.9% | 22.98 | 32.12 | 75.02 |
| 　ContactOther | 1.070 | 19.9% | 1.95 | 0.95 | 12.42 |
| 　ContactRepass | 0.159 | 3.0% | 0.21 | 0.10 | 4.82 |
| 　ContactClash | 0.136 | 2.5% | 0.08 | 0.07 | 6.72 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.00 | 0.14 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.29 |
| Elbows | 0.002 | 0.0% | 0.01 | 0.02 | 0.36 |
| FighterSplit | 0.057 | 1.1% | 0.75 | 0.79 | 8.43 |
| After | 0.006 | 0.1% | 0.02 | 0.03 | 0.39 |
| PostStep | 0.024 | 0.4% | 0.03 | 0.04 | 0.63 |
| 　PostDebris | 0.021 | 0.4% | 0.03 | 0.04 | 0.20 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.61 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.16 |
| 　KernelPrepare | 1.686 | 31.4% | 3.15 | 3.25 | 16.48 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.02 | 0.28 |
| 　KernelBlow | 1.572 | 29.3% | 20.23 | 28.02 | 68.18 |
| 　FinishReplay | 0.004 | 0.1% | 0.04 | 0.05 | 0.16 |
| 　KernelPrepareMiss | 1.402 | 26.1% | 1.87 | 1.87 | 9.97 |
| 　KernelBlowMiss | 0.334 | 6.2% | 1.47 | 2.07 | 8.96 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 15.8 | 11.4 / 18.2 | 65% | 2.357 / 32.12 | 97% |
| 相手の体（最初の掃き） | 9.6 / 9.8 | 8.4 / 6.8 | 24% | 1.070 / 0.95 | 3% |
| 掃き直し（2 回目以降） | 1.7 / 2.1 | 2.3 / 1.5 | 5% | 0.159 / 0.10 | 0% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.4 | 5% | 0.136 / 0.07 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 31、Candidates 25544 / 41027、ScanSamples 187 / 465、ChunksTested 592 / 1839、BridgeCells 0 / 0、FilledRebuildCells 203 / 108、BeamRebuildCells 94 / 3417、DistanceRebuildCells 122 / 21、ChunksCleared 808 / 1444、NearSweepsSelf 11 / 17、NearSweepsOther 8 / 10、NearSweepsRepass 2 / 3、NearSweepsClash 1 / 1、CallsSelf 9 / 15、CallsOther 10 / 10、CallsRepass 2 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **81.8**（破片 0、GC0 0）: Weapons 67.5・ContactSelf 66.7・SweepRun 65.3・RunCut 63.6・KernelBlow 60.9・Control 9.1・Perception 8.3・FighterSplit 4.1・KernelPrepare 2.5・KernelBlowMiss 2.0・RunMass 1.6・Snap 1.2・SnapFind 1.0・KernelPrepareMiss 0.9・Bepu 0.9・Cut 0.6・DriveFighter 0.4・BotRead 0.4・ApplyControl 0.4
- 種 1 の 1.63 s: **81.5**（破片 0、GC0 0）: Weapons 76.3・ContactSelf 75.0・SweepRun 73.6・RunCut 71.9・KernelBlow 55.3・KernelPrepare 16.5・KernelPrepareMiss 10.0・KernelBlowMiss 5.4・Control 3.1・Perception 1.6・RunMass 1.5・Bepu 1.2・Snap 1.0・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.9・Cut 0.9・FighterSplit 0.7・FighterStanding 0.7・BotRead 0.4・Debris 0.3・SweepSetup 0.3
- 種 1 の 8.65 s: **77.6**（破片 0、GC0 0）: Weapons 74.3・ContactSelf 73.2・SweepRun 72.0・RunCut 71.0・KernelBlow 68.2・KernelBlowMiss 6.9・KernelPrepare 2.7・KernelPrepareMiss 1.3・Bepu 1.1・Snap 1.0・FighterSplit 1.0・Control 1.0・SnapFind 0.9・RunMass 0.8・Cut 0.8・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.3
- 種 1 の 8.63 s: **62.3**（破片 0、GC0 0）: Weapons 59.7・ContactSelf 59.2・SweepRun 58.4・RunCut 57.7・KernelBlow 55.3・KernelBlowMiss 7.1・KernelPrepare 2.3・KernelPrepareMiss 1.2・Bepu 0.9・Control 0.8・FighterSplit 0.7・RunMass 0.6・Snap 0.6・DriveFighter 0.5・ApplyControl 0.5・SnapFind 0.5・FighterStanding 0.3
- 種 1 の 8.62 s: **53.5**（破片 0、GC0 1）: Weapons 50.5・ContactSelf 50.0・SweepRun 48.8・RunCut 48.3・KernelBlow 46.7・KernelPrepare 1.5・Snap 1.0・Bepu 1.0・Control 0.8・SnapFind 0.8・FighterSplit 0.6・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4・Elbows 0.4・FighterStanding 0.4
- 種 1 の 1.67 s: **38.4**（破片 0、GC0 0）: Weapons 34.5・ContactSelf 33.8・SweepRun 32.8・RunCut 30.2・KernelBlow 27.5・KernelPrepare 2.6・RunMass 2.5・KernelBlowMiss 2.4・Control 1.8・KernelPrepareMiss 1.2・Bepu 1.1・DriveFighter 1.0・ApplyControl 0.9・Snap 0.8・FighterSplit 0.7・SnapFind 0.7・FighterStanding 0.7・BotRead 0.5・Cut 0.4
- 種 1 の 1.65 s: **38.1**（破片 0、GC0 0）: Weapons 34.5・ContactSelf 33.6・SweepRun 32.5・RunCut 30.2・KernelBlow 27.5・KernelBlowMiss 5.3・KernelPrepare 2.5・RunMass 2.2・Control 1.7・Bepu 1.3・DriveFighter 1.0・ApplyControl 0.9・KernelPrepareMiss 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Cut 0.5・BotRead 0.4・FighterSplit 0.4
- 種 2 の 9.65 s: **37.0**（破片 0、GC0 0）: Weapons 35.0・ContactSelf 34.7・SweepRun 34.2・RunCut 33.3・KernelBlow 31.1・KernelPrepare 2.2・KernelPrepareMiss 0.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.7・KernelBlowMiss 0.6・Control 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4
- 種 1 の 26.10 s: **33.8**（破片 1、GC0 0）: Weapons 21.1・Cut 15.2・Bepu 9.9・ContactOther 5.0・SweepRun 4.4・RunCut 4.2・KernelBlow 2.7・Control 2.5・DriveFighter 2.3・KernelPrepare 1.5・ApplyControl 1.4・KernelPrepareMiss 1.0・FighterStanding 0.9・Snap 0.6・SnapFind 0.6
- 種 2 の 9.63 s: **33.1**（破片 0、GC0 0）: Weapons 31.2・ContactSelf 31.0・SweepRun 30.6・RunCut 30.0・KernelBlow 27.8・KernelPrepare 2.2・KernelBlowMiss 1.5・KernelPrepareMiss 1.4・Bepu 0.7・FighterSplit 0.6・RunMass 0.5・Control 0.5・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3

