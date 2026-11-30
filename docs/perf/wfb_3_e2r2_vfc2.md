## perf vfc2（2026-12-01 01:21、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 21.4 s。物理 110・判断 78。
チェックサム（計測あり）: 5d9f05cc63aaee07 8d060598c04c0a40
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.32 | 3.37 | 10.80 | 15.53 | 66.06 | 0.8% | 475 / 2 |
| 飛んでいる破片の数（描画の粒） | 201 | 158 | 575 | 896 | 950 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.554 | 12.8% | 1.25 | 1.27 | 12.90 |
| 　Perception | 0.116 | 2.7% | 0.24 | 0.25 | 1.79 |
| 　BotRead | 0.076 | 1.8% | 0.23 | 0.19 | 12.32 |
| 　DriveFighter | 0.345 | 8.0% | 0.66 | 0.78 | 3.63 |
| 　ApplyControl | 0.335 | 7.8% | 0.64 | 0.74 | 3.59 |
| 　FighterStamina | 0.056 | 1.3% | 0.10 | 0.11 | 0.47 |
| 　FighterStanding | 0.238 | 5.5% | 0.47 | 0.54 | 1.77 |
| 　FighterDown | 0.005 | 0.1% | 0.00 | 0.00 | 3.11 |
| 　ControlTail | 0.015 | 0.4% | 0.11 | 0.04 | 3.68 |
| PreBepu | 0.020 | 0.5% | 0.03 | 0.04 | 0.25 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.02 | 0.22 |
| Bepu | 0.663 | 15.3% | 1.53 | 1.49 | 15.12 |
| CanvasImpacts | 0.011 | 0.2% | 0.02 | 0.02 | 6.79 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.03 | 0.53 |
| Weapons | 2.977 | 68.8% | 21.96 | 30.04 | 63.83 |
| 　MayTouch | 0.040 | 0.9% | 0.07 | 0.07 | 0.17 |
| 　SweepSetup | 0.144 | 3.3% | 0.26 | 0.18 | 6.76 |
| 　SetupRelative | 0.043 | 1.0% | 0.06 | 0.03 | 0.17 |
| 　SetupFar | 0.025 | 0.6% | 0.05 | 0.03 | 0.24 |
| 　SweepRun | 2.543 | 58.8% | 20.03 | 27.95 | 62.70 |
| 　RunCut | 2.498 | 57.8% | 19.63 | 27.38 | 61.91 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.034 | 0.8% | 0.29 | 0.40 | 2.92 |
| 　Snap | 0.114 | 2.6% | 0.56 | 0.33 | 8.00 |
| 　SnapStiffness | 0.015 | 0.3% | 0.21 | 0.05 | 7.90 |
| 　SnapFind | 0.098 | 2.3% | 0.34 | 0.28 | 0.96 |
| 　Bend | 0.006 | 0.1% | 0.04 | 0.06 | 1.07 |
| 　Cut | 0.025 | 0.6% | 0.79 | 1.26 | 26.00 |
| 　Debris | 0.005 | 0.1% | 0.05 | 0.09 | 2.78 |
| 　WeaponClash | 0.097 | 2.2% | 0.11 | 0.03 | 7.12 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.83 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ContactSelf | 1.618 | 37.4% | 17.27 | 28.00 | 63.35 |
| 　ContactOther | 0.993 | 23.0% | 3.10 | 0.49 | 10.71 |
| 　ContactRepass | 0.146 | 3.4% | 0.49 | 0.05 | 3.34 |
| 　ContactClash | 0.086 | 2.0% | 0.09 | 0.02 | 7.11 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.49 |
| Kicks | 0.005 | 0.1% | 0.04 | 0.02 | 1.39 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.46 |
| FighterSplit | 0.051 | 1.2% | 0.48 | 0.49 | 5.63 |
| After | 0.006 | 0.1% | 0.02 | 0.02 | 0.42 |
| PostStep | 0.026 | 0.6% | 0.04 | 0.04 | 0.49 |
| 　PostDebris | 0.023 | 0.5% | 0.03 | 0.03 | 0.24 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.48 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 1.099 | 25.4% | 2.36 | 1.37 | 8.90 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.12 |
| 　KernelBlow | 1.387 | 32.1% | 17.23 | 25.97 | 60.54 |
| 　FinishReplay | 0.003 | 0.1% | 0.09 | 0.16 | 2.88 |
| 　KernelPrepareMiss | 0.879 | 20.3% | 1.56 | 0.67 | 8.90 |
| 　KernelBlowMiss | 0.280 | 6.5% | 1.39 | 1.52 | 7.86 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 5.0 / 8.0 | 5.5 / 9.5 | 77% | 1.618 / 28.00 | 98% |
| 相手の体（最初の掃き） | 9.5 / 8.7 | 7.8 / 2.5 | 20% | 0.993 / 0.49 | 2% |
| 掃き直し（2 回目以降） | 1.4 / 1.0 | 2.3 / 0.5 | 4% | 0.146 / 0.05 | 0% |
| 武器どうし | 4.0 / 4.0 | 0.8 / 0.0 | 0% | 0.086 / 0.02 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 31、Candidates 16587 / 31527、ScanSamples 182 / 634、ChunksTested 479 / 1427、BridgeCells 0 / 0、FilledRebuildCells 126 / 0、BeamRebuildCells 91 / 3460、DistanceRebuildCells 116 / 500、ChunksCleared 828 / 1325、NearSweepsSelf 6 / 8、NearSweepsOther 8 / 15、NearSweepsRepass 2 / 6、NearSweepsClash 1 / 1、CallsSelf 5 / 7、CallsOther 9 / 12、CallsRepass 1 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.63 s: **66.1**（破片 0、GC0 0）: Weapons 63.8・ContactSelf 63.3・SweepRun 62.7・RunCut 61.9・KernelBlow 60.5・KernelBlowMiss 3.4・KernelPrepare 1.3・Bepu 0.8・Control 0.7・RunMass 0.7・KernelPrepareMiss 0.6・FighterSplit 0.6・Snap 0.6・DriveFighter 0.5・ApplyControl 0.5・SnapFind 0.5・FighterStanding 0.3
- 種 1 の 1.68 s: **48.5**（破片 0、GC0 0）: Weapons 44.3・ContactSelf 43.6・SweepRun 42.5・RunCut 41.8・KernelBlow 40.0・KernelBlowMiss 2.9・Control 2.7・KernelPrepare 1.7・DriveFighter 1.4・ApplyControl 1.4・Bepu 1.1・FighterStanding 1.1・Perception 0.7・RunMass 0.6・BotRead 0.5・Snap 0.5・KernelPrepareMiss 0.4・SnapFind 0.4・Bend 0.4
- 種 1 の 8.65 s: **48.5**（破片 0、GC0 0）: Weapons 46.3・ContactSelf 45.8・SweepRun 45.3・RunCut 41.8・KernelBlow 40.5・FinishReplay 2.9・KernelBlowMiss 1.6・KernelPrepare 1.3・Control 0.8・Bepu 0.8・RunMass 0.6・DriveFighter 0.5・KernelPrepareMiss 0.5・ApplyControl 0.5・FighterSplit 0.4・Snap 0.4・SnapFind 0.4・FighterStanding 0.3
- 種 1 の 8.62 s: **47.5**（破片 0、GC0 0）: Weapons 45.5・ContactSelf 45.1・SweepRun 44.6・RunCut 44.2・KernelBlow 42.8・KernelBlowMiss 4.5・KernelPrepare 1.3・Control 0.8・Bepu 0.7・KernelPrepareMiss 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterSplit 0.4・Snap 0.4・FighterStanding 0.3・SnapFind 0.3
- 種 1 の 8.60 s: **46.2**（破片 0、GC0 0）: Weapons 43.9・ContactSelf 43.5・SweepRun 42.9・RunCut 42.5・KernelBlow 41.7・Control 0.9・Bepu 0.8・KernelPrepare 0.7・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・FighterSplit 0.4・SnapFind 0.4・FighterStanding 0.4
- 種 2 の 8.73 s: **39.9**（破片 0、GC0 0）: Weapons 38.3・ContactSelf 38.1・SweepRun 37.9・RunCut 37.5・KernelBlow 35.9・KernelPrepare 1.6・KernelPrepareMiss 1.0・KernelBlowMiss 1.0・Bepu 0.5・Control 0.5・FighterSplit 0.4・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.67 s: **39.8**（破片 0、GC0 0）: Weapons 34.9・ContactSelf 34.6・SweepRun 34.1・RunCut 33.7・KernelBlow 32.3・FighterSplit 3.3・KernelBlowMiss 1.4・KernelPrepare 1.3・Control 0.7・Bepu 0.7・KernelPrepareMiss 0.6・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4・Snap 0.4・FighterStanding 0.3
- 種 2 の 8.75 s: **39.1**（破片 0、GC0 0）: Weapons 37.5・ContactSelf 37.3・SweepRun 37.1・RunCut 36.7・KernelBlow 34.1・KernelPrepare 2.5・KernelPrepareMiss 1.9・KernelBlowMiss 0.8・Bepu 0.5・Control 0.5・FighterSplit 0.4・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 32.05 s: **36.8**（破片 1、GC0 0）: Weapons 33.2・Cut 26.0・SweepRun 5.6・RunCut 5.2・ContactOther 4.3・KernelBlow 3.8・ContactSelf 2.0・Control 1.7・Bepu 1.5・DriveFighter 1.4・KernelPrepare 1.4・ApplyControl 1.0・KernelPrepareMiss 0.9・FighterStanding 0.7・SweepSetup 0.5・FighterSplit 0.4・Snap 0.4・RunMass 0.4・SnapFind 0.3・ContactRepass 0.3
- 種 1 の 1.58 s: **32.9**（破片 0、GC0 0）: Weapons 28.4・ContactSelf 27.9・SweepRun 26.4・RunCut 26.2・KernelBlow 25.0・Control 2.2・Bepu 1.9・DriveFighter 1.4・ApplyControl 1.4・KernelBlowMiss 1.3・KernelPrepare 1.2・SweepSetup 1.1・FighterStanding 1.1・KernelPrepareMiss 0.7・BotRead 0.5

