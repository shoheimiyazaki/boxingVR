## perf vfc2（2026-12-01 00:54、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 28.5 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.80 | 4.81 | 13.27 | 21.79 | 95.30 | 2.2% | 606 / 3 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.688 | 11.9% | 1.83 | 2.44 | 12.43 |
| 　Perception | 0.158 | 2.7% | 0.94 | 1.40 | 9.59 |
| 　BotRead | 0.085 | 1.5% | 0.18 | 0.23 | 11.52 |
| 　DriveFighter | 0.427 | 7.4% | 0.68 | 0.78 | 5.51 |
| 　ApplyControl | 0.413 | 7.1% | 0.65 | 0.74 | 5.10 |
| 　FighterStamina | 0.075 | 1.3% | 0.14 | 0.18 | 3.55 |
| 　FighterStanding | 0.287 | 4.9% | 0.42 | 0.47 | 4.52 |
| 　ControlTail | 0.015 | 0.3% | 0.03 | 0.03 | 0.22 |
| PreBepu | 0.028 | 0.5% | 0.04 | 0.04 | 0.79 |
| 　Remember | 0.014 | 0.2% | 0.02 | 0.02 | 0.75 |
| Bepu | 0.842 | 14.5% | 1.69 | 1.61 | 13.34 |
| CanvasImpacts | 0.013 | 0.2% | 0.02 | 0.02 | 0.52 |
| FistHits | 0.004 | 0.1% | 0.02 | 0.01 | 0.50 |
| Weapons | 4.115 | 70.9% | 28.98 | 37.47 | 80.72 |
| 　MayTouch | 0.055 | 0.9% | 0.28 | 0.47 | 9.03 |
| 　SweepSetup | 0.217 | 3.7% | 0.38 | 0.42 | 6.08 |
| 　SetupRelative | 0.060 | 1.0% | 0.07 | 0.06 | 0.69 |
| 　SetupFar | 0.041 | 0.7% | 0.08 | 0.07 | 1.15 |
| 　SweepRun | 3.483 | 60.0% | 26.28 | 34.41 | 78.18 |
| 　RunCut | 3.431 | 59.1% | 25.60 | 33.47 | 76.42 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| 　RunMass | 0.035 | 0.6% | 0.61 | 0.86 | 4.75 |
| 　Snap | 0.154 | 2.7% | 0.80 | 0.77 | 9.12 |
| 　SnapStiffness | 0.023 | 0.4% | 0.28 | 0.12 | 8.90 |
| 　SnapFind | 0.128 | 2.2% | 0.51 | 0.63 | 2.45 |
| 　Bend | 0.009 | 0.2% | 0.03 | 0.05 | 1.12 |
| 　Cut | 0.032 | 0.5% | 0.79 | 0.99 | 15.91 |
| 　Debris | 0.006 | 0.1% | 0.09 | 0.11 | 6.26 |
| 　WeaponClash | 0.159 | 2.7% | 0.08 | 0.08 | 11.11 |
| 　ClashAfter | 0.003 | 0.0% | 0.00 | 0.00 | 6.31 |
| 　ClashPush | 0.003 | 0.1% | 0.00 | 0.00 | 0.26 |
| 　ContactSelf | 2.510 | 43.3% | 25.80 | 34.91 | 79.85 |
| 　ContactOther | 1.100 | 19.0% | 1.58 | 0.58 | 10.85 |
| 　ContactRepass | 0.163 | 2.8% | 0.20 | 0.16 | 3.87 |
| 　ContactClash | 0.142 | 2.4% | 0.06 | 0.06 | 6.21 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.00 | 0.14 |
| Kicks | 0.003 | 0.0% | 0.01 | 0.01 | 0.32 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.32 |
| FighterSplit | 0.063 | 1.1% | 0.58 | 0.76 | 8.16 |
| After | 0.008 | 0.1% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.025 | 0.4% | 0.05 | 0.07 | 0.71 |
| 　PostDebris | 0.022 | 0.4% | 0.03 | 0.04 | 0.37 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.51 |
| 　PostRound | 0.001 | 0.0% | 0.02 | 0.03 | 0.64 |
| 　KernelPrepare | 1.762 | 30.4% | 3.79 | 4.19 | 18.67 |
| 　KernelPose | 0.006 | 0.1% | 0.02 | 0.03 | 0.14 |
| 　KernelBlow | 1.648 | 28.4% | 21.69 | 29.21 | 73.57 |
| 　FinishReplay | 0.005 | 0.1% | 0.04 | 0.06 | 0.24 |
| 　KernelPrepareMiss | 1.468 | 25.3% | 2.36 | 2.40 | 17.60 |
| 　KernelBlowMiss | 0.363 | 6.3% | 2.31 | 3.06 | 17.01 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 16.3 | 11.4 / 18.9 | 68% | 2.510 / 34.91 | 98% |
| 相手の体（最初の掃き） | 9.6 / 9.4 | 8.4 / 5.8 | 21% | 1.100 / 0.58 | 2% |
| 掃き直し（2 回目以降） | 1.7 / 2.6 | 2.3 / 1.8 | 7% | 0.163 / 0.16 | 0% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.3 | 5% | 0.142 / 0.06 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 29、Candidates 25544 / 41307、ScanSamples 187 / 436、ChunksTested 592 / 1902、BridgeCells 0 / 0、FilledRebuildCells 203 / 108、BeamRebuildCells 94 / 3413、DistanceRebuildCells 122 / 0、ChunksCleared 808 / 1621、NearSweepsSelf 11 / 18、NearSweepsOther 8 / 8、NearSweepsRepass 2 / 2、NearSweepsClash 1 / 1、CallsSelf 9 / 15、CallsOther 10 / 10、CallsRepass 2 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **95.3**（破片 0、GC0 1）: Weapons 80.7・ContactSelf 79.9・SweepRun 78.2・RunCut 76.4・KernelBlow 73.6・Control 9.3・Perception 8.5・FighterSplit 4.2・KernelBlowMiss 3.4・KernelPrepare 2.8・RunMass 1.6・Snap 1.2・SnapFind 1.0・KernelPrepareMiss 1.0・Bepu 0.9・Cut 0.6・BotRead 0.4・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **78.7**（破片 0、GC0 0）: Weapons 75.8・ContactSelf 74.6・SweepRun 73.5・RunCut 72.5・KernelBlow 69.7・KernelBlowMiss 7.3・KernelPrepare 2.7・KernelPrepareMiss 1.3・FighterSplit 1.0・Snap 1.0・Bepu 1.0・SnapFind 0.8・RunMass 0.8・Cut 0.8・Control 0.7・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.63 s: **75.0**（破片 0、GC0 0）: Weapons 69.9・ContactSelf 68.2・SweepRun 66.7・RunCut 61.8・KernelBlow 56.8・KernelBlowMiss 6.9・KernelPrepare 4.9・RunMass 4.8・Control 3.0・Perception 1.6・Bepu 1.1・Cut 1.1・KernelPrepareMiss 1.0・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.8・FighterSplit 0.7・FighterStanding 0.6・Debris 0.4・BotRead 0.4・SweepSetup 0.3
- 種 1 の 8.63 s: **65.2**（破片 0、GC0 0）: Weapons 62.3・ContactSelf 61.7・SweepRun 60.9・RunCut 60.2・KernelBlow 57.7・KernelBlowMiss 7.4・KernelPrepare 2.4・KernelPrepareMiss 1.2・Bepu 1.0・Control 0.8・FighterSplit 0.8・Snap 0.6・RunMass 0.6・DriveFighter 0.5・SnapFind 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 8.62 s: **53.5**（破片 0、GC0 0）: Weapons 51.0・ContactSelf 50.4・SweepRun 49.3・RunCut 48.7・KernelBlow 47.2・KernelPrepare 1.5・Bepu 0.9・Snap 0.9・Control 0.8・SnapFind 0.7・FighterSplit 0.6・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4・FighterStanding 0.4
- 種 1 の 15.97 s: **50.7**（破片 0、GC0 0）: Weapons 34.0・ContactSelf 32.8・SweepRun 31.2・RunCut 31.2・KernelBlow 21.3・KernelBlowMiss 17.0・Control 12.4・KernelPrepare 9.8・Perception 9.6・KernelPrepareMiss 3.7・Bepu 3.4・DriveFighter 2.6・ApplyControl 2.5・FighterStamina 1.5・FighterStanding 0.9・SweepSetup 0.8・PostStep 0.7・PostRound 0.6・Snap 0.6・Cut 0.6・SnapFind 0.5
- 種 1 の 1.62 s: **48.6**（破片 0、GC0 0）: Weapons 44.9・ContactSelf 44.1・SweepRun 42.4・RunCut 41.7・KernelBlow 25.4・KernelPrepare 16.2・KernelPrepareMiss 11.0・KernelBlowMiss 2.3・Control 1.6・Bepu 1.1・DriveFighter 1.0・ApplyControl 0.9・FighterSplit 0.7・Snap 0.7・Bend 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・BotRead 0.4
- 種 2 の 20.48 s: **39.6**（破片 1、GC0 1）: Weapons 33.1・SweepRun 21.5・RunCut 21.4・KernelPrepare 18.7・KernelPrepareMiss 17.6・ContactSelf 15.1・MayTouch 9.0・Bepu 5.0・ContactOther 4.8・ContactRepass 3.2・KernelBlow 2.5・SweepSetup 1.2・Control 1.2・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6
- 種 2 の 9.65 s: **37.2**（破片 0、GC0 0）: Weapons 35.2・ContactSelf 35.0・SweepRun 34.5・RunCut 33.7・KernelBlow 31.5・KernelPrepare 2.2・KernelPrepareMiss 0.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.7・KernelBlowMiss 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3
- 種 1 の 1.67 s: **35.3**（破片 0、GC0 0）: Weapons 31.6・ContactSelf 30.7・SweepRun 29.7・RunCut 28.8・KernelBlow 26.1・KernelBlowMiss 2.8・KernelPrepare 2.6・Control 1.7・KernelPrepareMiss 1.2・Bepu 1.1・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・Snap 0.8・FighterSplit 0.7・SnapFind 0.6・FighterStanding 0.6・BotRead 0.5・Cut 0.4

