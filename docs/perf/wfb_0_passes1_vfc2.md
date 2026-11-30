## perf vfc2（2026-12-01 00:55、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、2955 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.3 s。物理 110・判断 78。
チェックサム（計測あり）: 6bd9ef0e223d81e7 51558222a4420422
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.99 | 4.80 | 13.80 | 23.34 | 93.75 | 2.5% | 280 / 2 |
| 飛んでいる破片の数（描画の粒） | 186 | 171 | 417 | 526 | 803 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.582 | 9.7% | 2.48 | 2.78 | 31.99 |
| 　Perception | 0.093 | 1.6% | 0.48 | 0.54 | 7.95 |
| 　BotRead | 0.114 | 1.9% | 1.16 | 1.35 | 27.07 |
| 　BotPerceive | 0.000 | 0.0% | 0.04 | 0.05 | 1.17 |
| 　DriveFighter | 0.355 | 5.9% | 0.81 | 0.86 | 4.77 |
| 　ApplyControl | 0.344 | 5.7% | 0.65 | 0.68 | 3.79 |
| 　FighterStamina | 0.058 | 1.0% | 0.11 | 0.11 | 0.49 |
| 　FighterStanding | 0.240 | 4.0% | 0.40 | 0.42 | 1.71 |
| 　FighterDown | 0.007 | 0.1% | 0.06 | 0.06 | 3.26 |
| 　ControlTail | 0.018 | 0.3% | 0.03 | 0.03 | 3.73 |
| PreBepu | 0.019 | 0.3% | 0.03 | 0.04 | 0.22 |
| 　Remember | 0.008 | 0.1% | 0.01 | 0.01 | 0.19 |
| Bepu | 0.711 | 11.9% | 1.25 | 1.34 | 12.31 |
| CanvasImpacts | 0.015 | 0.2% | 0.02 | 0.02 | 14.43 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.01 | 0.47 |
| Weapons | 4.545 | 75.9% | 33.24 | 35.59 | 80.11 |
| 　MayTouch | 0.040 | 0.7% | 0.07 | 0.07 | 0.16 |
| 　SweepSetup | 0.162 | 2.7% | 0.37 | 0.38 | 7.69 |
| 　SetupRelative | 0.047 | 0.8% | 0.06 | 0.06 | 0.14 |
| 　SetupFar | 0.029 | 0.5% | 0.05 | 0.05 | 0.26 |
| 　SweepRun | 4.028 | 67.3% | 30.93 | 33.06 | 78.17 |
| 　RunCut | 3.977 | 66.4% | 30.11 | 32.21 | 76.58 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.039 | 0.7% | 0.75 | 0.78 | 4.03 |
| 　Snap | 0.165 | 2.8% | 0.62 | 0.64 | 7.91 |
| 　SnapStiffness | 0.019 | 0.3% | 0.07 | 0.07 | 7.71 |
| 　SnapFind | 0.142 | 2.4% | 0.54 | 0.56 | 1.14 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.15 |
| 　Bend | 0.010 | 0.2% | 0.08 | 0.10 | 1.61 |
| 　Cut | 0.031 | 0.5% | 0.95 | 1.11 | 18.38 |
| 　Debris | 0.006 | 0.1% | 0.14 | 0.16 | 3.03 |
| 　WeaponClash | 0.103 | 1.7% | 0.14 | 0.16 | 7.73 |
| 　ClashAfter | 0.002 | 0.0% | 0.00 | 0.00 | 3.06 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　ContactSelf | 2.872 | 48.0% | 30.30 | 32.60 | 79.50 |
| 　ContactOther | 1.432 | 23.9% | 1.63 | 1.48 | 14.04 |
| 　ContactClash | 0.091 | 1.5% | 0.13 | 0.15 | 7.72 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.13 |
| Kicks | 0.007 | 0.1% | 0.01 | 0.01 | 1.73 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.065 | 1.1% | 0.89 | 0.93 | 9.45 |
| After | 0.006 | 0.1% | 0.03 | 0.03 | 0.38 |
| PostStep | 0.026 | 0.4% | 0.05 | 0.05 | 0.51 |
| 　PostDebris | 0.023 | 0.4% | 0.04 | 0.04 | 0.11 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.13 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.50 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.36 |
| 　KernelPrepare | 1.840 | 30.7% | 2.78 | 2.82 | 7.47 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.06 |
| 　KernelBlow | 2.124 | 35.5% | 27.28 | 29.34 | 73.81 |
| 　FinishReplay | 0.004 | 0.1% | 0.05 | 0.05 | 0.15 |
| 　KernelPrepareMiss | 1.475 | 24.6% | 1.36 | 1.39 | 7.47 |
| 　KernelBlowMiss | 0.358 | 6.0% | 2.19 | 2.49 | 13.85 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.7 / 15.6 | 11.1 / 19.5 | 65% | 2.872 / 32.60 | 95% |
| 相手の体（最初の掃き） | 10.5 / 11.4 | 9.1 / 9.2 | 31% | 1.432 / 1.48 | 4% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 4.7 / 4.7 | 0.7 / 1.2 | 4% | 0.091 / 0.15 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 21 / 30、Candidates 28798 / 43144、ScanSamples 152 / 476、ChunksTested 614 / 1664、BridgeCells 0 / 0、FilledRebuildCells 228 / 4109、BeamRebuildCells 162 / 558、DistanceRebuildCells 247 / 1857、ChunksCleared 787 / 2084、NearSweepsSelf 11 / 19、NearSweepsOther 9 / 10、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 1、CallsSelf 10 / 16、CallsOther 11 / 11、CallsRepass 0 / 0、CallsClash 5 / 5

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **93.8**（破片 0、GC0 0）: Weapons 80.1・ContactSelf 79.5・SweepRun 78.2・RunCut 76.6・KernelBlow 73.8・Control 8.8・Perception 7.9・FighterSplit 3.8・KernelBlowMiss 3.3・KernelPrepare 2.7・RunMass 1.4・Snap 1.2・SnapFind 1.0・KernelPrepareMiss 1.0・Bepu 0.8・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・BotRead 0.4
- 種 1 の 8.65 s: **79.0**（破片 0、GC0 0）: Weapons 76.0・ContactSelf 74.7・SweepRun 73.3・RunCut 72.3・KernelBlow 69.4・KernelBlowMiss 7.2・KernelPrepare 2.7・KernelPrepareMiss 1.4・Snap 1.2・Cut 1.1・FighterSplit 1.0・Bepu 1.0・SnapFind 0.9・RunMass 0.8・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 2 の 22.73 s: **64.5**（破片 2、GC0 0）: Control 32.0・Weapons 27.1・BotRead 27.1・Cut 18.4・SweepRun 6.9・RunCut 6.7・ContactOther 5.3・DriveFighter 4.8・FighterSplit 4.4・KernelPrepare 3.5・KernelBlow 3.2・KernelPrepareMiss 2.4・ContactSelf 2.0・WeaponClash 1.2・ContactClash 1.2・BotPerceive 1.2・Bepu 0.9・SweepSetup 0.9・KernelBlowMiss 0.9・ApplyControl 0.8・Snap 0.6・SnapFind 0.6・FighterStanding 0.4
- 種 1 の 8.63 s: **60.0**（破片 0、GC0 0）: Weapons 57.4・ContactSelf 57.0・SweepRun 56.2・RunCut 55.5・KernelBlow 53.1・KernelBlowMiss 7.2・KernelPrepare 2.3・KernelPrepareMiss 1.3・Bepu 0.9・Control 0.8・FighterSplit 0.7・RunMass 0.6・Snap 0.6・DriveFighter 0.5・ApplyControl 0.5・SnapFind 0.5・FighterStanding 0.3
- 種 1 の 1.63 s: **51.7**（破片 0、GC0 0）: Weapons 47.5・ContactSelf 46.2・SweepRun 44.8・RunCut 43.2・KernelBlow 40.6・KernelBlowMiss 6.2・KernelPrepare 2.5・Control 2.1・RunMass 1.5・DriveFighter 1.3・ApplyControl 1.3・Bepu 1.1・Snap 1.0・FighterStanding 0.9・SnapFind 0.9・KernelPrepareMiss 0.8・Cut 0.8・FighterSplit 0.7・BotRead 0.4・Perception 0.3
- 種 1 の 8.62 s: **50.1**（破片 0、GC0 0）: Weapons 47.7・ContactSelf 47.3・SweepRun 46.1・RunCut 45.5・KernelBlow 44.0・KernelPrepare 1.5・Snap 1.0・Control 0.9・Bepu 0.9・SnapFind 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterSplit 0.5・RunMass 0.4・FighterStanding 0.4
- 種 1 の 1.60 s: **49.9**（破片 0、GC0 0）: Weapons 45.2・ContactSelf 44.4・SweepRun 43.6・RunCut 39.5・KernelBlow 37.1・RunMass 4.0・KernelPrepare 2.3・Control 1.9・Bepu 1.8・KernelBlowMiss 1.7・KernelPrepareMiss 1.4・DriveFighter 1.2・ApplyControl 1.2・FighterStanding 0.9・FighterSplit 0.8・BotRead 0.5・Snap 0.5・SnapFind 0.4
- 種 2 の 9.63 s: **37.8**（破片 0、GC0 0）: Weapons 35.9・ContactSelf 35.7・SweepRun 35.3・RunCut 34.5・KernelBlow 32.4・KernelPrepare 2.1・KernelPrepareMiss 1.0・KernelBlowMiss 0.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.6・Control 0.5・Snap 0.4・DriveFighter 0.3・ApplyControl 0.3・SnapFind 0.3
- 種 1 の 1.58 s: **36.2**（破片 0、GC0 0）: Weapons 31.1・ContactSelf 30.4・SweepRun 28.8・RunCut 28.4・KernelBlow 23.8・KernelPrepare 4.5・Control 2.3・Bepu 2.1・KernelBlowMiss 1.8・DriveFighter 1.4・ApplyControl 1.4・KernelPrepareMiss 1.3・SweepSetup 1.3・FighterStanding 1.0・BotRead 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 1.62 s: **35.8**（破片 0、GC0 0）: Weapons 31.7・ContactSelf 31.0・SweepRun 29.1・RunCut 28.4・KernelBlow 26.0・KernelPrepare 2.4・KernelBlowMiss 2.3・Control 2.0・DriveFighter 1.3・KernelPrepareMiss 1.3・ApplyControl 1.3・Bepu 1.2・FighterStanding 0.9・Bend 0.9・FighterSplit 0.7・Snap 0.7・SnapFind 0.6・RunMass 0.6・BotRead 0.5

