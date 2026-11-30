## perf vfc2（2026-12-01 01:19、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.4 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.38 | 4.25 | 13.19 | 20.36 | 98.16 | 2.2% | 600 / 2 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.574 | 10.7% | 2.17 | 1.92 | 12.09 |
| 　Perception | 0.119 | 2.2% | 0.51 | 0.80 | 8.62 |
| 　BotRead | 0.080 | 1.5% | 0.55 | 0.26 | 11.42 |
| 　DriveFighter | 0.359 | 6.7% | 1.05 | 0.82 | 5.83 |
| 　ApplyControl | 0.347 | 6.5% | 1.02 | 0.77 | 5.76 |
| 　FighterStamina | 0.061 | 1.1% | 0.18 | 0.13 | 1.07 |
| 　FighterStanding | 0.244 | 4.5% | 0.68 | 0.55 | 5.06 |
| 　ControlTail | 0.013 | 0.2% | 0.04 | 0.03 | 0.37 |
| PreBepu | 0.022 | 0.4% | 0.08 | 0.05 | 1.18 |
| 　Remember | 0.010 | 0.2% | 0.03 | 0.02 | 0.45 |
| Bepu | 0.715 | 13.3% | 1.67 | 2.03 | 12.36 |
| CanvasImpacts | 0.010 | 0.2% | 0.03 | 0.03 | 0.57 |
| FistHits | 0.004 | 0.1% | 0.02 | 0.03 | 1.16 |
| Weapons | 3.953 | 73.5% | 26.03 | 34.37 | 83.03 |
| 　MayTouch | 0.047 | 0.9% | 0.08 | 0.09 | 0.38 |
| 　SweepSetup | 0.196 | 3.6% | 0.43 | 0.32 | 6.26 |
| 　SetupRelative | 0.056 | 1.0% | 0.06 | 0.05 | 0.30 |
| 　SetupFar | 0.039 | 0.7% | 0.09 | 0.08 | 0.33 |
| 　SweepRun | 3.385 | 62.9% | 23.62 | 31.17 | 80.36 |
| 　RunCut | 3.337 | 62.1% | 23.02 | 30.27 | 78.59 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.034 | 0.6% | 0.54 | 0.82 | 3.64 |
| 　Snap | 0.148 | 2.7% | 0.74 | 1.05 | 10.60 |
| 　SnapStiffness | 0.019 | 0.3% | 0.29 | 0.51 | 10.33 |
| 　SnapFind | 0.127 | 2.4% | 0.44 | 0.53 | 1.38 |
| 　Bend | 0.008 | 0.1% | 0.03 | 0.06 | 1.21 |
| 　Cut | 0.028 | 0.5% | 0.72 | 1.32 | 15.34 |
| 　Debris | 0.005 | 0.1% | 0.07 | 0.11 | 3.85 |
| 　WeaponClash | 0.142 | 2.6% | 0.10 | 0.09 | 6.37 |
| 　ClashAfter | 0.002 | 0.0% | 0.00 | 0.00 | 3.88 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　ContactSelf | 2.447 | 45.5% | 23.17 | 31.13 | 81.86 |
| 　ContactOther | 1.050 | 19.5% | 1.36 | 1.16 | 14.15 |
| 　ContactRepass | 0.158 | 2.9% | 0.34 | 0.31 | 6.35 |
| 　ContactClash | 0.129 | 2.4% | 0.08 | 0.07 | 6.35 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.00 | 0.20 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 0.25 |
| Elbows | 0.002 | 0.0% | 0.01 | 0.00 | 0.41 |
| FighterSplit | 0.057 | 1.1% | 0.73 | 0.82 | 7.69 |
| After | 0.007 | 0.1% | 0.03 | 0.03 | 0.45 |
| PostStep | 0.023 | 0.4% | 0.05 | 0.05 | 0.50 |
| 　PostDebris | 0.021 | 0.4% | 0.04 | 0.04 | 0.29 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.48 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　KernelPrepare | 1.723 | 32.0% | 3.23 | 3.00 | 9.39 |
| 　KernelPose | 0.006 | 0.1% | 0.04 | 0.03 | 0.35 |
| 　KernelBlow | 1.595 | 29.7% | 19.68 | 27.20 | 75.53 |
| 　FinishReplay | 0.004 | 0.1% | 0.04 | 0.06 | 0.18 |
| 　KernelPrepareMiss | 1.438 | 26.7% | 2.19 | 1.82 | 8.92 |
| 　KernelBlowMiss | 0.340 | 6.3% | 1.73 | 2.03 | 13.30 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 15.2 | 11.4 / 17.8 | 68% | 2.447 / 31.13 | 95% |
| 相手の体（最初の掃き） | 9.6 / 9.5 | 8.4 / 5.7 | 22% | 1.050 / 1.16 | 4% |
| 掃き直し（2 回目以降） | 1.7 / 2.2 | 2.3 / 1.2 | 5% | 0.158 / 0.31 | 1% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.3 | 5% | 0.129 / 0.07 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 27、Candidates 25544 / 37774、ScanSamples 187 / 417、ChunksTested 592 / 1727、BridgeCells 0 / 0、FilledRebuildCells 203 / 108、BeamRebuildCells 94 / 3415、DistanceRebuildCells 122 / 591、ChunksCleared 808 / 1677、NearSweepsSelf 11 / 16、NearSweepsOther 8 / 8、NearSweepsRepass 2 / 2、NearSweepsClash 1 / 1、CallsSelf 9 / 14、CallsOther 10 / 10、CallsRepass 2 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **98.2**（破片 0、GC0 0）: Weapons 83.0・ContactSelf 81.9・SweepRun 80.4・RunCut 78.6・KernelBlow 75.5・Control 9.5・Perception 8.6・FighterSplit 4.4・KernelBlowMiss 3.4・KernelPrepare 2.9・RunMass 1.6・Snap 1.3・KernelPrepareMiss 1.1・SnapFind 1.1・Bepu 0.9・Cut 0.9・Debris 0.5・DriveFighter 0.4・BotRead 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **78.6**（破片 0、GC0 0）: Weapons 75.8・ContactSelf 74.6・SweepRun 73.3・RunCut 72.3・KernelBlow 69.5・KernelBlowMiss 7.3・KernelPrepare 2.7・KernelPrepareMiss 1.4・Snap 1.1・FighterSplit 1.0・Bepu 0.9・SnapFind 0.9・Cut 0.9・RunMass 0.8・Control 0.7・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.63 s: **62.3**（破片 0、GC0 0）: Weapons 59.8・ContactSelf 59.3・SweepRun 58.4・RunCut 57.7・KernelBlow 55.2・KernelBlowMiss 8.2・KernelPrepare 2.4・KernelPrepareMiss 1.3・Bepu 0.9・FighterSplit 0.7・Control 0.7・Snap 0.6・RunMass 0.6・SnapFind 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 8.62 s: **51.2**（破片 0、GC0 0）: Weapons 48.5・ContactSelf 48.0・SweepRun 46.8・RunCut 46.3・KernelBlow 44.8・KernelPrepare 1.5・Bepu 1.0・Snap 0.9・Control 0.8・SnapFind 0.8・FighterSplit 0.7・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4・FighterStanding 0.4
- 種 1 の 1.63 s: **48.2**（破片 0、GC0 0）: Weapons 43.4・ContactSelf 41.7・SweepRun 40.3・RunCut 38.6・KernelBlow 35.9・KernelBlowMiss 5.4・KernelPrepare 2.6・Control 1.9・Bepu 1.9・RunMass 1.5・Cut 1.1・Snap 1.0・DriveFighter 1.0・ApplyControl 1.0・KernelPrepareMiss 0.9・SnapFind 0.8・FighterSplit 0.8・FighterStanding 0.7・BotRead 0.5・Perception 0.4・Debris 0.3
- 種 1 の 1.60 s: **43.3**（破片 0、GC0 0）: Weapons 38.7・ContactSelf 38.0・SweepRun 37.2・RunCut 36.5・KernelBlow 34.3・KernelPrepare 2.2・Bepu 2.0・Control 1.6・KernelBlowMiss 1.4・KernelPrepareMiss 1.3・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.7・FighterStanding 0.6・RunMass 0.6・Snap 0.5・SnapFind 0.4・BotRead 0.4
- 種 1 の 1.62 s: **37.2**（破片 0、GC0 0）: Weapons 32.3・ContactSelf 31.6・SweepRun 29.5・RunCut 28.8・KernelBlow 26.3・KernelPrepare 2.4・KernelBlowMiss 2.1・Bepu 2.1・Control 1.8・KernelPrepareMiss 1.4・Bend 1.0・DriveFighter 1.0・ApplyControl 1.0・FighterSplit 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・BotRead 0.5
- 種 2 の 9.65 s: **37.1**（破片 0、GC0 0）: Weapons 35.0・ContactSelf 34.7・SweepRun 34.2・RunCut 33.3・KernelBlow 31.1・KernelPrepare 2.2・KernelPrepareMiss 1.0・RunMass 0.8・FighterSplit 0.8・Bepu 0.6・KernelBlowMiss 0.6・Control 0.6・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4
- 種 1 の 1.58 s: **36.4**（破片 0、GC0 0）: Weapons 32.4・ContactSelf 31.9・SweepRun 30.5・RunCut 26.8・KernelBlow 25.0・RunMass 3.6・Bepu 2.0・KernelPrepare 1.7・Control 1.5・KernelBlowMiss 1.5・KernelPrepareMiss 1.2・SweepSetup 1.1・DriveFighter 0.9・ApplyControl 0.9・FighterStanding 0.7・FighterSplit 0.4・BotRead 0.4
- 種 1 の 26.10 s: **32.3**（破片 1、GC0 0）: Weapons 21.1・Cut 15.3・Bepu 9.3・ContactOther 5.0・SweepRun 4.4・RunCut 4.2・KernelBlow 2.7・Control 1.5・KernelPrepare 1.5・DriveFighter 1.4・KernelPrepareMiss 1.0・ApplyControl 0.9・Snap 0.6・FighterStanding 0.6・SnapFind 0.6

