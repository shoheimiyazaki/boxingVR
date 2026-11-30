## perf vfc2（2026-12-01 00:54、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.8 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.24 | 4.27 | 11.98 | 19.51 | 98.36 | 1.6% | 600 / 2 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.549 | 10.5% | 1.53 | 1.64 | 11.91 |
| 　Perception | 0.124 | 2.4% | 0.49 | 0.69 | 9.57 |
| 　BotRead | 0.071 | 1.4% | 0.40 | 0.21 | 11.33 |
| 　DriveFighter | 0.339 | 6.5% | 0.61 | 0.71 | 3.55 |
| 　ApplyControl | 0.328 | 6.3% | 0.58 | 0.66 | 2.90 |
| 　FighterStamina | 0.057 | 1.1% | 0.11 | 0.12 | 0.63 |
| 　FighterStanding | 0.232 | 4.4% | 0.39 | 0.46 | 2.34 |
| 　ControlTail | 0.013 | 0.2% | 0.03 | 0.03 | 0.20 |
| PreBepu | 0.021 | 0.4% | 0.04 | 0.04 | 0.30 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.27 |
| Bepu | 0.707 | 13.5% | 1.38 | 1.74 | 12.80 |
| CanvasImpacts | 0.010 | 0.2% | 0.02 | 0.02 | 0.63 |
| FistHits | 0.004 | 0.1% | 0.02 | 0.03 | 1.86 |
| Weapons | 3.855 | 73.6% | 26.38 | 34.95 | 82.58 |
| 　MayTouch | 0.044 | 0.8% | 0.09 | 0.06 | 1.63 |
| 　SweepSetup | 0.184 | 3.5% | 0.28 | 0.26 | 5.82 |
| 　SetupRelative | 0.055 | 1.1% | 0.06 | 0.05 | 0.18 |
| 　SetupFar | 0.033 | 0.6% | 0.06 | 0.06 | 0.26 |
| 　SweepRun | 3.318 | 63.3% | 24.29 | 32.69 | 80.14 |
| 　RunCut | 3.270 | 62.4% | 23.72 | 31.83 | 78.35 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.11 |
| 　RunMass | 0.034 | 0.7% | 0.52 | 0.78 | 2.71 |
| 　Snap | 0.145 | 2.8% | 0.79 | 0.69 | 8.69 |
| 　SnapStiffness | 0.018 | 0.4% | 0.26 | 0.10 | 8.48 |
| 　SnapFind | 0.124 | 2.4% | 0.51 | 0.58 | 1.23 |
| 　Bend | 0.008 | 0.2% | 0.03 | 0.05 | 1.51 |
| 　Cut | 0.026 | 0.5% | 0.63 | 0.92 | 14.08 |
| 　Debris | 0.005 | 0.1% | 0.07 | 0.12 | 3.12 |
| 　WeaponClash | 0.143 | 2.7% | 0.09 | 0.09 | 5.97 |
| 　ClashAfter | 0.002 | 0.0% | 0.00 | 0.00 | 3.15 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　ContactSelf | 2.366 | 45.2% | 22.98 | 32.70 | 81.66 |
| 　ContactOther | 1.047 | 20.0% | 2.11 | 0.71 | 11.29 |
| 　ContactRepass | 0.155 | 3.0% | 0.29 | 0.27 | 5.78 |
| 　ContactClash | 0.130 | 2.5% | 0.08 | 0.07 | 5.96 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.00 | 0.14 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 1.69 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.053 | 1.0% | 0.71 | 0.83 | 7.86 |
| After | 0.006 | 0.1% | 0.03 | 0.03 | 1.36 |
| PostStep | 0.023 | 0.4% | 0.04 | 0.05 | 0.54 |
| 　PostDebris | 0.020 | 0.4% | 0.03 | 0.04 | 0.25 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.52 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　KernelPrepare | 1.677 | 32.0% | 3.52 | 3.65 | 18.92 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.06 |
| 　KernelBlow | 1.577 | 30.1% | 20.14 | 28.11 | 75.20 |
| 　FinishReplay | 0.003 | 0.1% | 0.04 | 0.06 | 0.23 |
| 　KernelPrepareMiss | 1.393 | 26.6% | 2.03 | 1.76 | 7.47 |
| 　KernelBlowMiss | 0.339 | 6.5% | 1.76 | 2.46 | 13.14 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 15.9 | 11.4 / 18.0 | 66% | 2.366 / 32.70 | 97% |
| 相手の体（最初の掃き） | 9.6 / 9.6 | 8.4 / 6.3 | 23% | 1.047 / 0.71 | 2% |
| 掃き直し（2 回目以降） | 1.7 / 2.2 | 2.3 / 1.4 | 5% | 0.155 / 0.27 | 1% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.4 | 5% | 0.130 / 0.07 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 31、Candidates 25544 / 41811、ScanSamples 187 / 443、ChunksTested 592 / 1860、BridgeCells 0 / 0、FilledRebuildCells 203 / 108、BeamRebuildCells 94 / 3415、DistanceRebuildCells 122 / 0、ChunksCleared 808 / 1644、NearSweepsSelf 11 / 17、NearSweepsOther 8 / 11、NearSweepsRepass 2 / 2、NearSweepsClash 1 / 1、CallsSelf 9 / 15、CallsOther 10 / 10、CallsRepass 2 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **98.4**（破片 0、GC0 0）: Weapons 82.6・ContactSelf 81.7・SweepRun 80.1・RunCut 78.3・KernelBlow 75.2・Control 10.4・Perception 9.6・FighterSplit 4.2・KernelBlowMiss 3.5・KernelPrepare 3.0・RunMass 1.6・Snap 1.3・KernelPrepareMiss 1.1・SnapFind 1.1・Bepu 0.9・Cut 0.7・BotRead 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **79.8**（破片 0、GC0 0）: Weapons 76.8・ContactSelf 75.6・SweepRun 74.4・RunCut 73.4・KernelBlow 70.6・KernelBlowMiss 7.2・KernelPrepare 2.7・KernelPrepareMiss 1.3・Bepu 1.0・Snap 1.0・FighterSplit 1.0・SnapFind 0.9・RunMass 0.8・Cut 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 8.63 s: **62.3**（破片 0、GC0 0）: Weapons 59.8・ContactSelf 59.3・SweepRun 58.6・RunCut 57.8・KernelBlow 55.5・KernelBlowMiss 7.3・KernelPrepare 2.3・KernelPrepareMiss 1.2・Bepu 0.9・FighterSplit 0.7・Control 0.7・RunMass 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.63 s: **57.0**（破片 0、GC0 0）: Weapons 51.8・ContactSelf 49.8・SweepRun 47.5・RunCut 45.5・KernelBlow 41.4・KernelBlowMiss 6.1・KernelPrepare 3.9・Control 2.5・RunMass 1.7・KernelPrepareMiss 1.7・Snap 1.6・DriveFighter 1.4・Cut 1.4・Bepu 1.4・ApplyControl 1.3・SnapFind 1.2・FighterSplit 1.0・FighterStanding 0.9・BotRead 0.6・SweepSetup 0.5・Perception 0.5・Debris 0.4・SnapStiffness 0.3
- 種 1 の 8.62 s: **54.3**（破片 0、GC0 0）: Weapons 51.7・ContactSelf 51.1・SweepRun 49.9・RunCut 49.3・KernelBlow 47.8・KernelPrepare 1.5・Snap 1.0・Bepu 1.0・Control 0.9・SnapFind 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterSplit 0.5・RunMass 0.4・FighterStanding 0.4
- 種 1 の 1.67 s: **51.5**（破片 0、GC0 0）: Weapons 47.0・ContactSelf 46.0・SweepRun 44.5・RunCut 43.5・KernelBlow 24.4・KernelPrepare 18.9・KernelPrepareMiss 5.0・KernelBlowMiss 2.6・Control 2.0・Bepu 1.2・DriveFighter 1.1・ApplyControl 1.1・Snap 1.0・FighterSplit 1.0・RunMass 0.9・SnapFind 0.8・FighterStanding 0.7・BotRead 0.6・Cut 0.5・SweepSetup 0.4
- 種 1 の 1.68 s: **43.8**（破片 0、GC0 0）: Weapons 38.0・ContactSelf 37.2・SweepRun 35.8・RunCut 34.6・KernelBlow 26.6・KernelPrepare 7.9・KernelPrepareMiss 3.7・Control 2.7・KernelBlowMiss 1.5・Bepu 1.5・DriveFighter 1.5・ApplyControl 1.3・RunMass 1.1・Snap 1.0・FighterStanding 0.9・FighterSplit 0.9・SnapFind 0.9・BotRead 0.6・Perception 0.5・Cut 0.4
- 種 2 の 9.65 s: **37.0**（破片 0、GC0 0）: Weapons 35.0・ContactSelf 34.7・SweepRun 34.2・RunCut 33.4・KernelBlow 31.1・KernelPrepare 2.2・KernelPrepareMiss 1.0・RunMass 0.8・FighterSplit 0.7・KernelBlowMiss 0.7・Bepu 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3
- 種 1 の 1.65 s: **35.4**（破片 0、GC0 0）: Weapons 31.0・ContactSelf 29.8・SweepRun 28.4・RunCut 27.4・KernelBlow 24.4・KernelBlowMiss 5.2・KernelPrepare 2.9・Control 2.2・Bepu 1.4・DriveFighter 1.3・ApplyControl 1.2・KernelPrepareMiss 1.0・Snap 0.9・FighterStanding 0.9・RunMass 0.8・SnapFind 0.7・Cut 0.6・BotRead 0.5・FighterSplit 0.5・SweepSetup 0.4・Perception 0.3
- 種 2 の 9.63 s: **32.4**（破片 0、GC0 1）: Weapons 30.5・ContactSelf 30.3・SweepRun 29.7・RunCut 29.2・KernelBlow 27.0・KernelPrepare 2.1・KernelBlowMiss 1.4・KernelPrepareMiss 1.3・Bepu 0.7・FighterSplit 0.6・Control 0.5・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3

