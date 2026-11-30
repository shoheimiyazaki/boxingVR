## perf vfc2（2026-12-01 01:21、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.9 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.27 | 4.37 | 12.06 | 19.66 | 96.82 | 1.6% | 602 / 2 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.561 | 10.6% | 1.52 | 2.02 | 11.86 |
| 　Perception | 0.122 | 2.3% | 0.51 | 0.70 | 9.29 |
| 　BotRead | 0.070 | 1.3% | 0.42 | 0.66 | 11.24 |
| 　DriveFighter | 0.353 | 6.7% | 0.56 | 0.63 | 3.71 |
| 　ApplyControl | 0.342 | 6.5% | 0.54 | 0.59 | 2.59 |
| 　FighterStamina | 0.057 | 1.1% | 0.09 | 0.10 | 1.39 |
| 　FighterStanding | 0.245 | 4.7% | 0.37 | 0.42 | 1.99 |
| 　ControlTail | 0.013 | 0.2% | 0.02 | 0.03 | 0.19 |
| PreBepu | 0.021 | 0.4% | 0.04 | 0.04 | 0.39 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.09 |
| Bepu | 0.713 | 13.5% | 1.45 | 1.93 | 14.13 |
| CanvasImpacts | 0.010 | 0.2% | 0.02 | 0.02 | 0.45 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.02 | 0.46 |
| Weapons | 3.870 | 73.4% | 26.10 | 33.87 | 81.33 |
| 　MayTouch | 0.046 | 0.9% | 0.06 | 0.06 | 0.27 |
| 　SweepSetup | 0.184 | 3.5% | 0.27 | 0.28 | 6.44 |
| 　SetupRelative | 0.056 | 1.1% | 0.06 | 0.05 | 0.32 |
| 　SetupFar | 0.033 | 0.6% | 0.05 | 0.06 | 0.25 |
| 　SweepRun | 3.326 | 63.1% | 24.15 | 31.71 | 78.89 |
| 　RunCut | 3.277 | 62.2% | 23.49 | 30.74 | 77.85 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RunMass | 0.035 | 0.7% | 0.60 | 0.89 | 3.57 |
| 　Snap | 0.147 | 2.8% | 0.72 | 0.64 | 7.85 |
| 　SnapStiffness | 0.018 | 0.3% | 0.23 | 0.08 | 7.67 |
| 　SnapFind | 0.127 | 2.4% | 0.48 | 0.55 | 1.10 |
| 　Bend | 0.008 | 0.2% | 0.03 | 0.05 | 1.19 |
| 　Cut | 0.026 | 0.5% | 0.62 | 0.88 | 14.22 |
| 　Debris | 0.005 | 0.1% | 0.07 | 0.11 | 2.91 |
| 　WeaponClash | 0.144 | 2.7% | 0.09 | 0.09 | 6.66 |
| 　ClashAfter | 0.002 | 0.0% | 0.00 | 0.00 | 2.94 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ContactSelf | 2.368 | 44.9% | 23.12 | 31.53 | 80.21 |
| 　ContactOther | 1.054 | 20.0% | 1.70 | 0.81 | 12.11 |
| 　ContactRepass | 0.157 | 3.0% | 0.34 | 0.31 | 5.80 |
| 　ContactClash | 0.131 | 2.5% | 0.07 | 0.07 | 6.64 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.00 | 0.15 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 1.81 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.17 |
| FighterSplit | 0.053 | 1.0% | 0.73 | 0.81 | 8.45 |
| After | 0.006 | 0.1% | 0.02 | 0.03 | 0.39 |
| PostStep | 0.023 | 0.4% | 0.04 | 0.04 | 0.62 |
| 　PostDebris | 0.020 | 0.4% | 0.03 | 0.04 | 0.26 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.61 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 1.687 | 32.0% | 2.77 | 2.63 | 9.58 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.06 |
| 　KernelBlow | 1.574 | 29.9% | 20.68 | 28.05 | 74.74 |
| 　FinishReplay | 0.003 | 0.1% | 0.03 | 0.05 | 0.16 |
| 　KernelPrepareMiss | 1.405 | 26.7% | 1.66 | 1.45 | 9.18 |
| 　KernelBlowMiss | 0.336 | 6.4% | 1.71 | 2.09 | 12.95 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 15.8 | 11.4 / 18.0 | 63% | 2.368 / 31.53 | 96% |
| 相手の体（最初の掃き） | 9.6 / 9.7 | 8.4 / 7.5 | 26% | 1.054 / 0.81 | 2% |
| 掃き直し（2 回目以降） | 1.7 / 2.2 | 2.3 / 1.8 | 6% | 0.157 / 0.31 | 1% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.4 | 5% | 0.131 / 0.07 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 30、Candidates 25544 / 39225、ScanSamples 187 / 459、ChunksTested 592 / 1858、BridgeCells 0 / 0、FilledRebuildCells 203 / 108、BeamRebuildCells 94 / 3416、DistanceRebuildCells 122 / 462、ChunksCleared 808 / 1873、NearSweepsSelf 11 / 17、NearSweepsOther 8 / 10、NearSweepsRepass 2 / 3、NearSweepsClash 1 / 1、CallsSelf 9 / 15、CallsOther 10 / 10、CallsRepass 2 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **96.8**（破片 0、GC0 0）: Weapons 81.0・ContactSelf 80.1・SweepRun 78.7・RunCut 76.9・KernelBlow 74.0・Control 10.4・Perception 9.3・FighterSplit 4.3・KernelBlowMiss 3.5・KernelPrepare 2.8・RunMass 1.6・Snap 1.2・KernelPrepareMiss 1.1・SnapFind 1.0・Bepu 0.8・BotRead 0.7・Cut 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **84.6**（破片 0、GC0 0）: Weapons 81.3・ContactSelf 80.2・SweepRun 78.9・RunCut 77.9・KernelBlow 74.7・KernelBlowMiss 7.9・KernelPrepare 3.0・KernelPrepareMiss 1.5・FighterSplit 1.2・Snap 1.1・Bepu 1.1・SnapFind 1.0・RunMass 0.9・Control 0.8・Cut 0.8・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 8.63 s: **63.2**（破片 0、GC0 0）: Weapons 60.4・ContactSelf 59.8・SweepRun 58.8・RunCut 58.1・KernelBlow 55.5・KernelBlowMiss 7.9・KernelPrepare 2.5・KernelPrepareMiss 1.4・Bepu 0.9・Control 0.9・FighterSplit 0.8・Snap 0.7・SnapFind 0.6・RunMass 0.6・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・Cut 0.3
- 種 1 の 8.62 s: **55.3**（破片 0、GC0 0）: Weapons 52.6・ContactSelf 52.0・SweepRun 50.7・RunCut 50.2・KernelBlow 48.5・KernelPrepare 1.7・Snap 1.0・Bepu 1.0・Control 0.9・SnapFind 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterSplit 0.6・RunMass 0.5・FighterStanding 0.4
- 種 1 の 1.63 s: **48.9**（破片 0、GC0 0）: Weapons 43.2・ContactSelf 42.0・SweepRun 40.6・RunCut 38.9・KernelBlow 36.2・KernelBlowMiss 5.3・Control 3.0・KernelPrepare 2.6・Bepu 1.8・Perception 1.6・RunMass 1.5・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.9・KernelPrepareMiss 0.8・Cut 0.8・FighterSplit 0.7・FighterStanding 0.6・BotRead 0.4
- 種 1 の 1.60 s: **43.4**（破片 0、GC0 0）: Weapons 38.9・ContactSelf 38.3・SweepRun 37.6・RunCut 36.9・KernelBlow 34.7・KernelPrepare 2.2・Bepu 2.0・Control 1.5・KernelBlowMiss 1.4・KernelPrepareMiss 1.3・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.7・FighterStanding 0.6・RunMass 0.6・Snap 0.5・SnapFind 0.4・BotRead 0.4
- 種 1 の 1.62 s: **36.9**（破片 0、GC0 0）: Weapons 32.1・ContactSelf 31.4・SweepRun 29.6・RunCut 29.0・KernelBlow 26.6・KernelPrepare 2.3・Bepu 2.1・KernelBlowMiss 1.9・Control 1.8・KernelPrepareMiss 1.2・DriveFighter 1.1・ApplyControl 1.0・Bend 0.9・FighterSplit 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・BotRead 0.4
- 種 2 の 9.65 s: **36.8**（破片 0、GC0 0）: Weapons 34.8・ContactSelf 34.5・SweepRun 34.0・RunCut 33.2・KernelBlow 31.0・KernelPrepare 2.2・KernelPrepareMiss 0.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.6・KernelBlowMiss 0.6・Control 0.5・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.3
- 種 1 の 1.58 s: **36.3**（破片 0、GC0 0）: Weapons 32.4・ContactSelf 31.9・SweepRun 30.5・RunCut 26.9・KernelBlow 25.1・RunMass 3.6・Bepu 2.0・KernelPrepare 1.7・KernelBlowMiss 1.5・Control 1.5・KernelPrepareMiss 1.2・SweepSetup 1.1・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・BotRead 0.4・FighterSplit 0.4
- 種 2 の 9.63 s: **31.8**（破片 0、GC0 0）: Weapons 29.9・ContactSelf 29.7・SweepRun 29.3・RunCut 28.8・KernelBlow 26.6・KernelPrepare 2.1・KernelBlowMiss 1.4・KernelPrepareMiss 1.3・Bepu 0.7・FighterSplit 0.6・RunMass 0.5・Control 0.5・DriveFighter 0.4・ApplyControl 0.4

