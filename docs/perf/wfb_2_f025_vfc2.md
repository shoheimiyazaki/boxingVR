## perf vfc2（2026-12-01 09:43、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 17.2 s。物理 111・判断 78。
チェックサム（計測あり）: 5275c088f54f162 66d71aadf9dd33b0
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.48 | 2.52 | 9.39 | 15.51 | 39.76 | 0.6% | 287 / 5 |
| 飛んでいる破片の数（描画の粒） | 109 | 5 | 514 | 899 | 934 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.624 | 17.9% | 1.14 | 1.62 | 13.90 |
| 　Perception | 0.110 | 3.2% | 0.30 | 0.48 | 7.85 |
| 　BotRead | 0.065 | 1.9% | 0.25 | 0.41 | 9.74 |
| 　BotPerceive | 0.006 | 0.2% | 0.04 | 0.07 | 1.76 |
| 　DriveFighter | 0.421 | 12.1% | 0.56 | 0.69 | 6.84 |
| 　ApplyControl | 0.397 | 11.4% | 0.43 | 0.44 | 5.64 |
| 　FighterStamina | 0.051 | 1.5% | 0.07 | 0.08 | 0.55 |
| 　FighterStanding | 0.222 | 6.4% | 0.28 | 0.28 | 2.33 |
| 　FighterDown | 0.086 | 2.5% | 0.03 | 0.02 | 3.71 |
| 　ControlTail | 0.026 | 0.7% | 0.03 | 0.02 | 2.78 |
| PreBepu | 0.022 | 0.6% | 0.03 | 0.03 | 0.23 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.22 |
| Bepu | 0.824 | 23.7% | 1.49 | 1.54 | 14.65 |
| CanvasImpacts | 0.016 | 0.5% | 0.17 | 0.02 | 8.32 |
| FistHits | 0.005 | 0.1% | 0.02 | 0.03 | 0.43 |
| Weapons | 1.730 | 49.7% | 15.04 | 16.90 | 34.10 |
| 　MayTouch | 0.051 | 1.5% | 0.06 | 0.06 | 0.16 |
| 　SweepSetup | 0.129 | 3.7% | 1.12 | 1.09 | 4.98 |
| 　SetupRelative | 0.063 | 1.8% | 0.81 | 0.78 | 1.82 |
| 　SetupFar | 0.015 | 0.4% | 0.08 | 0.08 | 0.19 |
| 　SweepRun | 1.503 | 43.2% | 12.76 | 14.11 | 33.30 |
| 　RunCut | 1.485 | 42.7% | 12.61 | 13.92 | 33.04 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.013 | 0.4% | 0.10 | 0.12 | 0.68 |
| 　Snap | 0.051 | 1.5% | 0.44 | 0.46 | 4.75 |
| 　SnapStiffness | 0.007 | 0.2% | 0.06 | 0.08 | 4.48 |
| 　SnapFind | 0.042 | 1.2% | 0.38 | 0.37 | 0.78 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.73 |
| 　Bend | 0.004 | 0.1% | 0.02 | 0.02 | 1.14 |
| 　Cut | 0.018 | 0.5% | 0.53 | 0.96 | 20.89 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.02 | 0.38 |
| 　WeaponClash | 0.035 | 1.0% | 0.17 | 0.16 | 5.32 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.82 |
| 　ClashPush | 0.007 | 0.2% | 0.00 | 0.00 | 1.03 |
| 　ContactSelf | 0.788 | 22.6% | 5.05 | 6.57 | 33.78 |
| 　ContactOther | 0.648 | 18.6% | 7.42 | 7.47 | 14.35 |
| 　ContactRepass | 0.080 | 2.3% | 1.68 | 1.55 | 5.11 |
| 　ContactClash | 0.016 | 0.5% | 0.15 | 0.15 | 5.30 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| Kicks | 0.201 | 5.8% | 0.15 | 0.06 | 4.52 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.31 |
| FighterSplit | 0.027 | 0.8% | 0.30 | 0.52 | 4.56 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.33 |
| PostStep | 0.019 | 0.6% | 0.03 | 0.03 | 0.57 |
| 　PostDebris | 0.016 | 0.5% | 0.03 | 0.03 | 0.53 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.56 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.736 | 21.1% | 3.95 | 3.82 | 7.92 |
| 　KernelPose | 0.002 | 0.1% | 0.02 | 0.02 | 0.04 |
| 　KernelBlow | 0.742 | 21.3% | 8.62 | 10.06 | 32.22 |
| 　FinishReplay | 0.001 | 0.0% | 0.03 | 0.06 | 1.08 |
| 　KernelPrepareMiss | 0.613 | 17.6% | 3.22 | 3.09 | 7.69 |
| 　KernelBlowMiss | 0.113 | 3.2% | 1.29 | 1.32 | 5.31 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.1 | 2.7 / 4.4 | 12% | 0.788 / 6.57 | 42% |
| 相手の体（最初の掃き） | 16.9 / 12.9 | 5.2 / 23.2 | 61% | 0.648 / 7.47 | 47% |
| 掃き直し（2 回目以降） | 0.6 / 2.8 | 0.7 / 10.7 | 28% | 0.080 / 1.55 | 10% |
| 武器どうし | 16.4 / 4.3 | 0.0 / 0.0 | 0% | 0.016 / 0.15 | 1% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 41、Candidates 10493 / 54366、ScanSamples 59 / 232、ChunksTested 96 / 517、BridgeCells 0 / 0、FilledRebuildCells 147 / 1933、BeamRebuildCells 103 / 1826、DistanceRebuildCells 123 / 356、ChunksCleared 135 / 701、NearSweepsSelf 3 / 4、NearSweepsOther 5 / 25、NearSweepsRepass 1 / 11、NearSweepsClash 0 / 0、CallsSelf 2 / 3、CallsOther 17 / 14、CallsRepass 1 / 3、CallsClash 16 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.72 s: **39.8**（破片 0、GC0 0）: Weapons 34.1・ContactSelf 33.8・SweepRun 33.3・RunCut 33.0・KernelBlow 32.2・FighterSplit 4.6・KernelBlowMiss 1.8・KernelPrepare 0.8・Bepu 0.6・Control 0.4・Snap 0.3・KernelPrepareMiss 0.3
- 種 2 の 15.77 s: **29.7**（破片 2、GC0 0）: Weapons 26.6・Cut 20.9・ContactSelf 5.6・SweepRun 5.3・RunCut 5.2・KernelBlow 3.7・FighterSplit 1.5・KernelPrepare 1.5・Bepu 0.9・KernelPrepareMiss 0.8・Control 0.5・KernelBlowMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.68 s: **28.2**（破片 0、GC0 0）: Weapons 26.8・ContactSelf 26.5・SweepRun 26.2・RunCut 26.1・KernelBlow 25.2・KernelBlowMiss 5.3・KernelPrepare 0.9・Bepu 0.7・KernelPrepareMiss 0.7・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 10.43 s: **25.1**（破片 0、GC0 0）: Weapons 15.7・SweepRun 15.0・ContactOther 14.3・RunCut 13.7・KernelBlow 11.7・Control 8.6・Perception 7.8・KernelPrepare 2.0・KernelPrepareMiss 1.6・FinishReplay 1.1・ContactSelf 0.7・Bepu 0.7・KernelBlowMiss 0.7・DriveFighter 0.4・BotRead 0.4・ApplyControl 0.4
- 種 1 の 6.93 s: **24.0**（破片 0、GC0 0）: Bepu 14.6・Weapons 8.0・ContactOther 6.6・SweepRun 5.6・RunCut 5.6・KernelBlow 2.8・KernelPrepare 2.7・KernelPrepareMiss 2.5・SweepSetup 1.6・SetupRelative 1.3・Control 0.8・ContactRepass 0.8・KernelBlowMiss 0.6・DriveFighter 0.5・ApplyControl 0.5・FistHits 0.4・FighterStanding 0.3・Snap 0.3・WeaponClash 0.3
- 種 1 の 8.73 s: **20.9**（破片 0、GC0 0）: Weapons 19.5・ContactSelf 19.3・SweepRun 19.1・RunCut 18.8・KernelBlow 18.1・KernelBlowMiss 2.3・KernelPrepare 0.7・Bepu 0.6・Control 0.5・KernelPrepareMiss 0.3
- 種 1 の 7.18 s: **20.6**（破片 0、GC0 0）: Weapons 17.9・SweepRun 14.4・ContactOther 14.3・RunCut 14.1・KernelBlow 8.2・KernelPrepare 5.8・KernelPrepareMiss 4.6・ContactRepass 2.6・SweepSetup 2.0・SetupRelative 1.5・Bepu 1.3・KernelBlowMiss 1.2・Control 0.9・Snap 0.8・SnapFind 0.7・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4
- 種 1 の 15.02 s: **20.6**（破片 0、GC0 1）: Control 13.9・DriveFighter 6.3・BotRead 6.2・Weapons 5.5・SweepRun 4.2・RunCut 4.2・ContactOther 3.9・KernelPrepare 2.6・KernelPrepareMiss 2.3・BotPerceive 1.8・KernelBlow 1.6・Perception 1.3・Bepu 1.0・ContactSelf 0.7・KernelBlowMiss 0.7・ContactRepass 0.6・SweepSetup 0.5・Snap 0.4・ApplyControl 0.4・SnapStiffness 0.4
- 種 1 の 7.30 s: **19.8**（破片 0、GC0 0）: Weapons 17.2・SweepRun 13.7・RunCut 13.5・ContactOther 12.2・KernelPrepare 7.4・KernelPrepareMiss 6.7・KernelBlow 6.1・ContactRepass 4.1・SweepSetup 2.1・SetupRelative 1.6・KernelBlowMiss 1.5・Bepu 1.4・Control 0.9・Snap 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・SnapStiffness 0.4・SnapFind 0.3
- 種 2 の 12.95 s: **19.5**（破片 1、GC0 0）: Weapons 10.6・SweepRun 10.4・RunCut 9.8・ContactOther 7.5・KernelBlow 5.6・FighterSplit 4.4・KernelPrepare 4.2・KernelPrepareMiss 3.6・ContactSelf 2.5・Control 1.6・Bepu 1.4・Kicks 1.3・BotRead 1.1・SweepSetup 0.8・KernelBlowMiss 0.6・RunMass 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3

