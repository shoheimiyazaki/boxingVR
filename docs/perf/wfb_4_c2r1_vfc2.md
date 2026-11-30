## perf vfc2（2026-12-01 07:51、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.8 s。物理 111・判断 78。
チェックサム（計測あり）: aefcc28a78dea5f4 2ac0407aedf9747a
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.96 | 2.12 | 7.80 | 14.71 | 79.24 | 0.7% | 179 / 4 |
| 飛んでいる破片の数（描画の粒） | 92 | 64 | 284 | 355 | 382 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.674 | 22.8% | 2.17 | 2.22 | 21.44 |
| 　Perception | 0.101 | 3.4% | 0.20 | 0.18 | 2.05 |
| 　BotRead | 0.091 | 3.1% | 0.74 | 0.74 | 14.65 |
| 　BotPerceive | 0.007 | 0.2% | 0.02 | 0.04 | 0.90 |
| 　BotRead2 | 0.008 | 0.3% | 0.13 | 0.24 | 5.80 |
| 　BotChoose | 0.008 | 0.3% | 0.29 | 0.01 | 13.38 |
| 　BotExecute | 0.006 | 0.2% | 0.10 | 0.15 | 3.47 |
| 　DriveFighter | 0.467 | 15.8% | 1.16 | 1.17 | 12.69 |
| 　ApplyControl | 0.437 | 14.8% | 0.77 | 0.95 | 7.05 |
| 　FighterStamina | 0.052 | 1.8% | 0.09 | 0.10 | 1.36 |
| 　FighterStanding | 0.351 | 11.8% | 0.47 | 0.50 | 2.07 |
| 　ControlTail | 0.013 | 0.4% | 0.07 | 0.13 | 3.06 |
| PreBepu | 0.023 | 0.8% | 0.04 | 0.04 | 0.28 |
| 　Remember | 0.012 | 0.4% | 0.02 | 0.02 | 0.09 |
| Bepu | 0.666 | 22.5% | 1.72 | 1.60 | 17.19 |
| CanvasImpacts | 0.008 | 0.3% | 0.02 | 0.02 | 0.50 |
| FistHits | 0.005 | 0.2% | 0.27 | 0.01 | 12.12 |
| Weapons | 1.526 | 51.5% | 18.59 | 25.32 | 77.35 |
| 　MayTouch | 0.027 | 0.9% | 0.03 | 0.04 | 0.23 |
| 　SweepSetup | 0.081 | 2.7% | 0.30 | 0.17 | 6.63 |
| 　SetupRelative | 0.032 | 1.1% | 0.08 | 0.04 | 1.01 |
| 　SetupFar | 0.012 | 0.4% | 0.03 | 0.02 | 0.58 |
| 　SweepRun | 1.245 | 42.0% | 17.00 | 23.45 | 76.57 |
| 　RunCut | 1.228 | 41.5% | 16.78 | 23.10 | 73.29 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.012 | 0.4% | 0.14 | 0.20 | 3.23 |
| 　Snap | 0.044 | 1.5% | 0.47 | 0.50 | 7.83 |
| 　SnapStiffness | 0.009 | 0.3% | 0.32 | 0.35 | 7.71 |
| 　SnapFind | 0.034 | 1.1% | 0.14 | 0.15 | 0.49 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.77 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.03 | 1.42 |
| 　Cut | 0.020 | 0.7% | 0.62 | 1.00 | 21.49 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.04 | 3.11 |
| 　WeaponClash | 0.074 | 2.5% | 0.28 | 0.06 | 8.29 |
| 　ClashAfter | 0.002 | 0.1% | 0.00 | 0.00 | 3.10 |
| 　ClashPush | 0.016 | 0.5% | 0.01 | 0.00 | 1.37 |
| 　ContactSelf | 0.875 | 29.6% | 15.98 | 23.55 | 76.98 |
| 　ContactOther | 0.412 | 13.9% | 1.44 | 0.52 | 11.36 |
| 　ContactRepass | 0.053 | 1.8% | 0.16 | 0.07 | 3.58 |
| 　ContactClash | 0.049 | 1.7% | 0.26 | 0.05 | 8.14 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.27 |
| Kicks | 0.003 | 0.1% | 0.00 | 0.00 | 1.58 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.38 |
| FighterSplit | 0.026 | 0.9% | 0.15 | 0.19 | 6.08 |
| After | 0.005 | 0.2% | 0.01 | 0.02 | 0.42 |
| PostStep | 0.017 | 0.6% | 0.04 | 0.04 | 0.61 |
| 　PostDebris | 0.014 | 0.5% | 0.03 | 0.03 | 0.61 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.47 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.396 | 13.4% | 1.27 | 1.24 | 8.24 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.03 | 0.07 |
| 　KernelBlow | 0.825 | 27.9% | 15.48 | 21.83 | 72.39 |
| 　FinishReplay | 0.002 | 0.1% | 0.08 | 0.14 | 2.78 |
| 　KernelPrepareMiss | 0.314 | 10.6% | 0.88 | 0.81 | 7.51 |
| 　KernelBlowMiss | 0.231 | 7.8% | 1.42 | 1.76 | 7.55 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.6 / 3.9 | 1.8 / 4.8 | 60% | 0.875 / 23.55 | 97% |
| 相手の体（最初の掃き） | 9.4 / 4.6 | 2.5 / 2.2 | 28% | 0.412 / 0.52 | 2% |
| 掃き直し（2 回目以降） | 0.4 / 0.9 | 0.5 / 0.6 | 8% | 0.053 / 0.07 | 0% |
| 武器どうし | 11.4 / 2.5 | 0.3 / 0.3 | 4% | 0.049 / 0.05 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 5 / 10、Candidates 5617 / 14874、ScanSamples 111 / 519、ChunksTested 179 / 758、BridgeCells 0 / 0、FilledRebuildCells 206 / 1751、BeamRebuildCells 177 / 7456、DistanceRebuildCells 158 / 2987、ChunksCleared 398 / 1114、NearSweepsSelf 2 / 4、NearSweepsOther 2 / 4、NearSweepsRepass 1 / 1、NearSweepsClash 0 / 1、CallsSelf 2 / 4、CallsOther 9 / 5、CallsRepass 0 / 1、CallsClash 11 / 3

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **79.2**（破片 0、GC0 0）: Weapons 77.3・ContactSelf 77.0・SweepRun 76.6・RunCut 73.3・KernelBlow 72.4・KernelBlowMiss 3.2・FinishReplay 2.8・KernelPrepare 0.8・Bepu 0.7・Control 0.7・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.4・Snap 0.3・FighterStanding 0.3
- 種 1 の 8.63 s: **50.2**（破片 0、GC0 0）: Weapons 48.4・ContactSelf 48.1・SweepRun 47.8・RunCut 47.6・KernelBlow 46.9・KernelBlowMiss 2.1・Bepu 0.7・Control 0.7・KernelPrepare 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **45.4**（破片 0、GC0 0）: Weapons 43.7・ContactSelf 43.4・SweepRun 43.1・RunCut 42.9・KernelBlow 41.9・KernelBlowMiss 4.3・KernelPrepare 0.9・Bepu 0.7・Control 0.7・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.4・FighterStanding 0.3
- 種 1 の 8.68 s: **41.4**（破片 0、GC0 0）: Weapons 39.5・ContactSelf 39.2・SweepRun 38.9・RunCut 38.6・KernelBlow 30.3・KernelPrepare 8.2・KernelPrepareMiss 7.5・KernelBlowMiss 4.2・Bepu 0.7・Control 0.7・DriveFighter 0.5・ApplyControl 0.4・FighterSplit 0.3・FighterStanding 0.3
- 種 1 の 1.63 s: **38.1**（破片 0、GC0 0）: Weapons 33.6・ContactSelf 33.0・SweepRun 32.2・RunCut 31.8・KernelBlow 30.8・Control 2.6・KernelBlowMiss 2.2・DriveFighter 1.8・ApplyControl 1.7・Bepu 1.5・FighterStanding 1.3・KernelPrepare 1.0・BotRead 0.5・Bend 0.4・RunMass 0.4
- 種 1 の 1.67 s: **35.0**（破片 0、GC0 0）: Weapons 30.2・ContactSelf 29.6・SweepRun 29.2・RunCut 28.7・KernelBlow 27.8・Control 2.8・KernelBlowMiss 2.7・DriveFighter 1.8・ApplyControl 1.7・Bepu 1.4・FighterStanding 1.3・KernelPrepare 0.8・BotRead 0.7・FighterSplit 0.4・RunMass 0.4・Perception 0.3・KernelPrepareMiss 0.3
- 種 1 の 22.18 s: **29.0**（破片 2、GC0 0）: Weapons 26.9・SweepRun 26.3・RunCut 25.9・KernelBlow 24.4・ContactSelf 24.3・ContactOther 2.3・KernelPrepare 1.4・Bepu 1.1・KernelPrepareMiss 0.9・KernelBlowMiss 0.9・Control 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.3・RunMass 0.3
- 種 1 の 21.10 s: **28.9**（破片 1、GC0 0）: Weapons 26.4・Cut 21.5・SweepRun 4.1・RunCut 4.0・ContactOther 3.0・KernelPrepare 2.1・KernelBlow 1.8・KernelPrepareMiss 1.5・Control 1.3・DriveFighter 1.1・Bepu 0.9・ContactRepass 0.8・WeaponClash 0.8・ContactClash 0.7・ApplyControl 0.7・FighterStanding 0.5・KernelBlowMiss 0.4・SweepSetup 0.3
- 種 1 の 8.62 s: **28.8**（破片 0、GC0 0）: Weapons 27.1・ContactSelf 26.8・SweepRun 26.5・RunCut 26.3・KernelBlow 25.5・KernelBlowMiss 2.5・KernelPrepare 0.8・Bepu 0.7・Control 0.7・KernelPrepareMiss 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 22.25 s: **26.3**（破片 2、GC0 0）: Weapons 24.5・SweepRun 24.1・RunCut 24.0・ContactSelf 23.4・KernelBlow 22.7・KernelBlowMiss 1.7・KernelPrepare 1.3・KernelPrepareMiss 1.1・Bepu 1.0・ContactOther 0.9・Control 0.5・DriveFighter 0.3

