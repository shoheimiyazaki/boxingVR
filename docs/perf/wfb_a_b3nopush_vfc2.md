## perf vfc2（2026-12-01 11:04、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.3 s。物理 111・判断 78。
チェックサム（計測あり）: 1ffe8e26445368d5 b56b8ec97b25a5a
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.04 | 2.25 | 7.46 | 11.42 | 27.34 | 0.2% | 425 / 3 |
| 飛んでいる破片の数（描画の粒） | 134 | 98 | 431 | 565 | 686 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.539 | 17.8% | 1.55 | 1.98 | 11.17 |
| 　Perception | 0.105 | 3.5% | 0.23 | 0.25 | 0.87 |
| 　BotRead | 0.063 | 2.1% | 0.68 | 0.84 | 10.58 |
| 　BotPerceive | 0.003 | 0.1% | 0.00 | 0.00 | 0.22 |
| 　BotRead2 | 0.003 | 0.1% | 0.00 | 0.00 | 0.04 |
| 　BotChoose | 0.002 | 0.1% | 0.00 | 0.00 | 0.11 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.05 |
| 　DriveFighter | 0.356 | 11.7% | 0.55 | 0.72 | 4.09 |
| 　ApplyControl | 0.336 | 11.0% | 0.42 | 0.47 | 1.80 |
| 　FighterStamina | 0.047 | 1.5% | 0.06 | 0.07 | 0.71 |
| 　FighterStanding | 0.251 | 8.3% | 0.29 | 0.34 | 1.66 |
| 　FighterDown | 0.006 | 0.2% | 0.02 | 0.02 | 0.31 |
| 　ControlTail | 0.014 | 0.5% | 0.09 | 0.16 | 3.20 |
| PreBepu | 0.020 | 0.7% | 0.03 | 0.03 | 0.21 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.19 |
| Bepu | 0.617 | 20.3% | 0.92 | 0.87 | 2.64 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.33 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.00 | 0.03 |
| Weapons | 1.770 | 58.3% | 11.51 | 13.34 | 22.58 |
| 　MayTouch | 0.057 | 1.9% | 0.07 | 0.07 | 0.30 |
| 　SweepSetup | 0.140 | 4.6% | 1.16 | 1.81 | 9.73 |
| 　SetupRelative | 0.042 | 1.4% | 0.09 | 0.09 | 0.26 |
| 　SetupFar | 0.020 | 0.7% | 0.05 | 0.05 | 0.14 |
| 　SweepRun | 1.271 | 41.8% | 9.48 | 10.38 | 20.77 |
| 　RunCut | 1.243 | 40.9% | 9.25 | 10.18 | 20.60 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.021 | 0.7% | 0.21 | 0.18 | 1.08 |
| 　Snap | 0.055 | 1.8% | 0.35 | 0.41 | 2.62 |
| 　SnapStiffness | 0.008 | 0.3% | 0.09 | 0.14 | 1.52 |
| 　SnapFind | 0.046 | 1.5% | 0.21 | 0.19 | 0.64 |
| 　SnapSplit | 0.001 | 0.0% | 0.04 | 0.08 | 2.10 |
| 　Bend | 0.007 | 0.2% | 0.04 | 0.05 | 0.57 |
| 　Cut | 0.017 | 0.6% | 0.28 | 0.48 | 8.38 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　WeaponClash | 0.174 | 5.7% | 1.13 | 1.96 | 13.10 |
| 　ClashAfter | 0.000 | 0.0% | 0.02 | 0.04 | 0.99 |
| 　ClashPush | 0.081 | 2.7% | 0.04 | 0.07 | 0.70 |
| 　ContactSelf | 0.569 | 18.7% | 4.54 | 5.99 | 20.88 |
| 　ContactOther | 0.771 | 25.4% | 4.85 | 4.23 | 10.85 |
| 　ContactRepass | 0.081 | 2.7% | 0.53 | 0.49 | 2.73 |
| 　ContactClash | 0.075 | 2.5% | 1.05 | 1.83 | 12.07 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.02 | 0.24 |
| Kicks | 0.017 | 0.6% | 0.16 | 0.24 | 2.75 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.035 | 1.2% | 0.22 | 0.19 | 2.35 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.017 | 0.6% | 0.03 | 0.03 | 0.76 |
| 　PostDebris | 0.014 | 0.5% | 0.02 | 0.02 | 0.33 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.001 | 0.0% | 0.01 | 0.00 | 0.76 |
| 　KernelPrepare | 0.546 | 18.0% | 2.26 | 1.90 | 5.55 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelBlow | 0.689 | 22.7% | 6.95 | 8.24 | 19.75 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.06 |
| 　KernelPrepareMiss | 0.420 | 13.8% | 1.53 | 1.21 | 4.54 |
| 　KernelBlowMiss | 0.132 | 4.4% | 0.58 | 0.70 | 4.62 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.5 | 1.8 / 3.6 | 13% | 0.569 / 5.99 | 48% |
| 相手の体（最初の掃き） | 26.0 / 23.8 | 6.2 / 18.0 | 65% | 0.771 / 4.23 | 34% |
| 掃き直し（2 回目以降） | 0.9 / 3.8 | 1.2 / 5.1 | 18% | 0.081 / 0.49 | 4% |
| 武器どうし | 36.5 / 19.7 | 0.3 / 1.1 | 4% | 0.075 / 1.83 | 15% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 34、Candidates 8851 / 35588、ScanSamples 125 / 588、ChunksTested 265 / 1216、BridgeCells 0 / 0、FilledRebuildCells 340 / 17285、BeamRebuildCells 232 / 10049、DistanceRebuildCells 350 / 18674、ChunksCleared 448 / 2123、NearSweepsSelf 2 / 3、NearSweepsOther 6 / 23、NearSweepsRepass 1 / 6、NearSweepsClash 0 / 1、CallsSelf 2 / 3、CallsOther 26 / 24、CallsRepass 1 / 3、CallsClash 37 / 17

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 13.17 s: **27.3**（破片 0、GC0 1）: Weapons 22.6・SweepRun 13.1・RunCut 12.8・ContactOther 10.8・KernelBlow 10.5・WeaponClash 7.7・SweepSetup 7.2・ContactClash 6.9・KernelBlowMiss 4.6・Control 3.6・DriveFighter 3.2・ContactRepass 2.7・KernelPrepare 2.2・KernelPrepareMiss 1.5・Bepu 0.9・Snap 0.9・ContactSelf 0.7・SnapStiffness 0.7・ClashPush 0.7・ApplyControl 0.6・FighterStanding 0.4
- 種 1 の 30.65 s: **22.6**（破片 0、GC0 1）: Weapons 18.0・WeaponClash 13.1・ContactClash 12.1・SweepSetup 9.7・SweepRun 5.0・RunCut 4.9・ContactOther 4.2・Control 3.3・DriveFighter 2.8・KernelPrepare 2.5・KernelBlow 2.4・KernelPrepareMiss 2.1・Snap 2.0・KernelBlowMiss 1.4・Bepu 1.0・ClashAfter 1.0・SnapStiffness 0.9・SnapSplit 0.9・ApplyControl 0.7・ContactRepass 0.5・FighterStanding 0.4・Perception 0.3
- 種 1 の 15.10 s: **22.3**（破片 0、GC0 0）: Weapons 21.0・ContactSelf 20.9・SweepRun 20.8・RunCut 20.6・KernelBlow 19.8・KernelPrepare 0.8・Bepu 0.6・KernelBlowMiss 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 1 の 18.80 s: **21.8**（破片 0、GC0 0）: Weapons 20.5・ContactSelf 20.2・SweepRun 20.1・RunCut 19.8・KernelBlow 19.2・KernelPrepare 0.7・Bepu 0.7・Control 0.4
- 種 1 の 10.28 s: **19.1**（破片 0、GC0 1）: Control 11.2・BotRead 10.6・Weapons 7.1・SweepRun 5.9・RunCut 5.9・ContactOther 4.1・KernelBlow 3.1・KernelPrepare 2.7・KernelPrepareMiss 2.1・ContactRepass 2.0・KernelBlowMiss 2.0・Bepu 0.8・ContactSelf 0.7・SweepSetup 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 10.88 s: **18.1**（破片 0、GC0 1）: Weapons 15.9・SweepSetup 9.2・WeaponClash 8.4・ContactClash 8.4・SweepRun 4.5・RunCut 4.4・ContactSelf 3.8・KernelBlow 2.8・ContactOther 2.7・KernelPrepare 1.5・Snap 1.1・Bepu 1.1・Cut 0.8・KernelPrepareMiss 0.8・SnapSplit 0.7・Control 0.6・KernelBlowMiss 0.6・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 7.78 s: **17.4**（破片 0、GC0 1）: Control 7.8・Weapons 7.5・SweepRun 6.4・RunCut 6.3・ContactOther 5.9・KernelBlow 4.0・ControlTail 3.2・BotRead 2.4・KernelPrepare 2.3・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.7・KernelPrepareMiss 1.6・Kicks 1.2・ContactRepass 1.0・Bepu 0.8・KernelBlowMiss 0.5・SweepSetup 0.5・Snap 0.3・Perception 0.3・ContactSelf 0.3・SnapFind 0.3
- 種 2 の 12.50 s: **17.1**（破片 0、GC0 0）: Weapons 15.4・SweepRun 14.7・RunCut 14.4・ContactSelf 13.1・KernelBlow 12.9・ContactOther 1.8・KernelPrepare 1.4・Bepu 0.9・Control 0.6・KernelPrepareMiss 0.5・KernelBlowMiss 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 21.72 s: **17.1**（破片 0、GC0 0）: Weapons 14.6・Cut 8.4・SweepRun 5.3・RunCut 5.2・ContactOther 4.3・KernelBlow 2.8・KernelPrepare 2.3・KernelPrepareMiss 1.6・Control 1.3・DriveFighter 1.1・ContactSelf 1.1・Bepu 1.0・ApplyControl 0.8・FighterStanding 0.6・ContactRepass 0.6・KernelBlowMiss 0.4・Snap 0.3
- 種 1 の 15.03 s: **16.1**（破片 0、GC0 0）: Weapons 14.9・ContactSelf 14.7・SweepRun 14.6・RunCut 14.5・KernelBlow 14.0・Bepu 0.6・KernelPrepare 0.5・Control 0.4

