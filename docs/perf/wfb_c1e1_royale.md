## perf royale（2026-12-01 11:13、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 31.8 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.68 | 10.28 | 29.42 | 39.90 | 94.34 | 25.9% | 522 / 3 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.497 | 11.8% | 1.86 | 1.86 | 16.30 |
| 　Perception | 0.262 | 2.1% | 0.42 | 0.42 | 1.77 |
| 　BotRead | 0.256 | 2.0% | 0.22 | 0.22 | 15.22 |
| 　BotPerceive | 0.046 | 0.4% | 0.03 | 0.03 | 0.64 |
| 　BotRead2 | 0.036 | 0.3% | 0.05 | 0.05 | 2.59 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.47 |
| 　BotExecute | 0.009 | 0.1% | 0.01 | 0.01 | 0.34 |
| 　DriveFighter | 0.879 | 6.9% | 1.01 | 1.01 | 5.02 |
| 　ApplyControl | 0.850 | 6.7% | 0.98 | 0.98 | 4.97 |
| 　FighterStamina | 0.142 | 1.1% | 0.17 | 0.17 | 1.10 |
| 　FighterStanding | 0.560 | 4.4% | 0.68 | 0.68 | 4.47 |
| 　FighterDown | 0.040 | 0.3% | 0.00 | 0.00 | 0.44 |
| 　ControlTail | 0.046 | 0.4% | 0.10 | 0.10 | 2.81 |
| PreBepu | 0.054 | 0.4% | 0.06 | 0.06 | 1.71 |
| 　Remember | 0.026 | 0.2% | 0.03 | 0.03 | 0.08 |
| Bepu | 1.334 | 10.5% | 1.63 | 1.63 | 12.39 |
| CanvasImpacts | 0.023 | 0.2% | 0.03 | 0.03 | 0.34 |
| FistHits | 0.009 | 0.1% | 0.02 | 0.02 | 0.19 |
| Weapons | 9.485 | 74.8% | 42.96 | 42.96 | 89.46 |
| 　MayTouch | 0.523 | 4.1% | 0.72 | 0.72 | 3.53 |
| 　SweepSetup | 0.393 | 3.1% | 1.50 | 1.50 | 7.47 |
| 　SetupRelative | 0.112 | 0.9% | 0.29 | 0.29 | 0.34 |
| 　SetupFar | 0.068 | 0.5% | 0.23 | 0.23 | 0.31 |
| 　SweepRun | 6.464 | 51.0% | 35.33 | 35.33 | 75.09 |
| 　RunCut | 6.371 | 50.3% | 34.72 | 34.72 | 74.52 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.073 | 0.6% | 0.54 | 0.54 | 1.51 |
| 　Snap | 0.171 | 1.3% | 0.74 | 0.74 | 3.74 |
| 　SnapStiffness | 0.031 | 0.2% | 0.17 | 0.17 | 2.66 |
| 　SnapFind | 0.137 | 1.1% | 0.56 | 0.56 | 0.79 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.71 |
| 　Bend | 0.019 | 0.2% | 0.08 | 0.08 | 0.73 |
| 　Cut | 0.067 | 0.5% | 0.43 | 0.43 | 8.80 |
| 　Debris | 0.008 | 0.1% | 0.06 | 0.06 | 0.49 |
| 　WeaponClash | 2.609 | 20.6% | 14.83 | 14.83 | 52.38 |
| 　ClashAfter | 0.004 | 0.0% | 0.03 | 0.03 | 0.59 |
| 　ClashPush | 0.898 | 7.1% | 2.88 | 2.88 | 4.17 |
| 　ContactSelf | 1.339 | 10.6% | 2.21 | 2.21 | 38.20 |
| 　ContactOther | 3.932 | 31.0% | 22.64 | 22.64 | 41.93 |
| 　ContactRepass | 0.268 | 2.1% | 1.05 | 1.05 | 2.76 |
| 　ContactClash | 1.592 | 12.6% | 11.75 | 11.75 | 49.02 |
| Disconnect | 0.006 | 0.0% | 0.04 | 0.04 | 0.42 |
| Kicks | 0.050 | 0.4% | 0.37 | 0.37 | 4.61 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.59 |
| FighterSplit | 0.118 | 0.9% | 0.47 | 0.47 | 7.01 |
| After | 0.015 | 0.1% | 0.02 | 0.02 | 0.06 |
| PostStep | 0.080 | 0.6% | 0.17 | 0.17 | 1.61 |
| 　PostDebris | 0.065 | 0.5% | 0.16 | 0.16 | 0.30 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.010 | 0.1% | 0.01 | 0.01 | 1.61 |
| 　KernelPrepare | 3.850 | 30.4% | 19.26 | 19.26 | 27.38 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.22 |
| 　KernelBlow | 2.490 | 19.6% | 15.33 | 15.33 | 48.14 |
| 　FinishReplay | 0.004 | 0.0% | 0.03 | 0.03 | 0.24 |
| 　KernelPrepareMiss | 3.101 | 24.5% | 13.92 | 13.92 | 21.53 |
| 　KernelBlowMiss | 0.488 | 3.8% | 2.85 | 2.85 | 10.41 |
| （枠の外） | 0.005 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 4.8 | 3.5 / 3.0 | 2% | 1.339 / 2.21 | 6% |
| 相手の体（最初の掃き） | 212.8 / 244.7 | 28.3 / 120.8 | 67% | 3.932 / 22.64 | 60% |
| 掃き直し（2 回目以降） | 9.4 / 26.2 | 3.5 / 10.5 | 6% | 0.268 / 1.05 | 3% |
| 武器どうし | 186.3 / 220.5 | 11.1 / 45.2 | 25% | 1.592 / 11.75 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 181、Candidates 52911 / 277305、ScanSamples 454 / 2442、ChunksTested 916 / 4557、BridgeCells 0 / 0、FilledRebuildCells 1709 / 32158、BeamRebuildCells 460 / 1649、DistanceRebuildCells 535 / 7148、ChunksCleared 1113 / 4644、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 121、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 45、CallsSelf 5 / 5、CallsOther 213 / 245、CallsRepass 9 / 26、CallsClash 186 / 221

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **94.3**（破片 0、GC0 0）: Weapons 89.5・SweepRun 75.1・RunCut 74.5・WeaponClash 52.4・ContactClash 49.0・KernelBlow 48.1・ContactOther 33.4・KernelPrepare 26.1・KernelPrepareMiss 18.9・KernelBlowMiss 10.4・SweepSetup 7.5・ClashPush 3.1・Control 1.8・Bepu 1.6・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 0.9・FighterSplit 0.7・SnapFind 0.7・MayTouch 0.7・FighterStanding 0.7・ContactSelf 0.6・RunMass 0.5・Perception 0.5・SnapStiffness 0.4・Disconnect 0.4・Cut 0.3・SetupRelative 0.3
- 種 2 の 10.40 s: **72.0**（破片 0、GC0 1）: Weapons 67.8・SweepRun 59.4・RunCut 58.8・ContactOther 41.9・KernelBlow 31.2・KernelPrepare 27.4・KernelPrepareMiss 21.5・WeaponClash 20.5・ContactClash 17.3・KernelBlowMiss 8.2・ClashPush 2.9・ContactRepass 2.1・Control 1.9・SweepSetup 1.6・Bepu 1.6・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・Perception 0.6・RunMass 0.6・Cut 0.5・FighterSplit 0.3・SetupRelative 0.3
- 種 2 の 10.43 s: **57.9**（破片 0、GC0 0）: Weapons 53.5・SweepRun 45.0・RunCut 43.8・ContactOther 31.6・KernelPrepare 25.6・KernelPrepareMiss 20.2・KernelBlow 18.0・WeaponClash 16.7・ContactClash 13.5・KernelBlowMiss 4.9・ClashPush 2.9・Control 2.3・ContactRepass 2.1・Bepu 1.7・SweepSetup 1.2・RunMass 1.1・DriveFighter 1.0・ApplyControl 1.0・Perception 0.9・MayTouch 0.9・Snap 0.8・FighterStanding 0.7・SnapFind 0.6・Cut 0.6・SetupRelative 0.3・SetupFar 0.3
- 種 2 の 10.42 s: **57.7**（破片 0、GC0 0）: Weapons 52.6・SweepRun 44.1・RunCut 43.1・ContactOther 28.8・KernelPrepare 23.7・KernelBlow 19.2・WeaponClash 18.7・KernelPrepareMiss 17.2・ContactClash 15.2・KernelBlowMiss 5.5・ClashPush 3.2・Control 2.2・Bepu 2.0・ContactRepass 1.8・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.9・Perception 0.8・RunMass 0.8・Snap 0.8・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.45 s: **49.5**（破片 0、GC0 1）: Weapons 44.7・SweepRun 35.7・RunCut 35.3・ContactOther 26.3・KernelPrepare 23.9・KernelPrepareMiss 17.6・WeaponClash 13.6・KernelBlow 11.3・ContactClash 10.2・KernelBlowMiss 4.1・ClashPush 3.1・Control 2.4・SweepSetup 2.2・ContactRepass 2.0・Bepu 1.9・DriveFighter 1.1・ApplyControl 1.1・MayTouch 0.8・Perception 0.8・FighterStanding 0.7・Snap 0.5・Cut 0.5・SnapFind 0.4・BotRead 0.3・SetupRelative 0.3
- 種 1 の 11.83 s: **48.1**（破片 1、GC0 0）: Weapons 44.8・SweepRun 42.4・RunCut 41.6・KernelBlow 39.5・ContactSelf 38.2・ContactOther 4.6・KernelPrepare 2.0・KernelPrepareMiss 1.3・Control 1.3・Bepu 1.1・KernelBlowMiss 0.9・DriveFighter 0.8・ApplyControl 0.8・RunMass 0.8・FighterSplit 0.7・WeaponClash 0.6・FighterStanding 0.5・MayTouch 0.5・ClashPush 0.4
- 種 2 の 10.35 s: **46.3**（破片 0、GC0 1）: Weapons 41.5・SweepRun 33.7・RunCut 32.8・ContactOther 20.8・KernelPrepare 20.1・KernelPrepareMiss 15.5・WeaponClash 15.3・KernelBlow 12.5・ContactClash 12.1・ClashPush 3.1・ContactSelf 2.6・KernelBlowMiss 2.4・Control 1.7・Bepu 1.7・SweepSetup 1.3・DriveFighter 1.1・ApplyControl 1.0・FighterSplit 1.0・RunMass 0.9・Snap 0.8・FighterStanding 0.7・SnapFind 0.7・MayTouch 0.7・ContactRepass 0.7・SetupRelative 0.3・Perception 0.3
- 種 2 の 10.37 s: **45.9**（破片 0、GC0 0）: Weapons 42.1・SweepRun 34.7・RunCut 34.3・KernelPrepare 24.7・ContactOther 20.1・KernelPrepareMiss 19.6・WeaponClash 17.4・ContactClash 14.2・KernelBlow 9.5・ClashPush 3.0・KernelBlowMiss 2.9・ContactRepass 1.8・Bepu 1.6・Control 1.6・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.6・Cut 0.5・FighterSplit 0.4・SetupRelative 0.3・RunMass 0.3
- 種 2 の 8.02 s: **45.3**（破片 0、GC0 1）: Weapons 40.6・SweepRun 30.4・RunCut 29.1・ContactOther 21.5・KernelPrepare 17.0・WeaponClash 15.0・KernelBlow 12.0・ContactClash 11.2・KernelPrepareMiss 10.4・ClashPush 3.6・SweepSetup 3.3・Control 2.2・ContactSelf 1.6・Bepu 1.6・KernelBlowMiss 1.2・DriveFighter 1.2・RunMass 1.2・ApplyControl 1.2・FighterStanding 0.8・Snap 0.8・MayTouch 0.8・SnapFind 0.5・ContactRepass 0.4・SetupRelative 0.3
- 種 2 の 7.92 s: **44.2**（破片 0、GC0 1）: Weapons 39.3・SweepRun 30.1・RunCut 29.5・ContactOther 21.8・KernelPrepare 17.1・WeaponClash 14.4・KernelBlow 12.2・ContactClash 10.3・KernelPrepareMiss 10.0・ClashPush 3.9・Control 2.1・Bepu 1.7・Snap 1.2・SweepSetup 1.2・DriveFighter 1.1・ApplyControl 1.0・KernelBlowMiss 0.9・MayTouch 0.8・SnapFind 0.8・FighterStanding 0.8・ContactSelf 0.8・RunMass 0.5・SnapStiffness 0.5・FighterSplit 0.5・Perception 0.4・SetupRelative 0.3・Kicks 0.3

