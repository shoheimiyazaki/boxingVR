## perf royale（2026-12-01 08:53、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 39.2 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 15.97 | 15.44 | 29.92 | 37.98 | 114.17 | 42.1% | 685 / 9 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.689 | 10.6% | 6.61 | 6.61 | 30.55 |
| 　Perception | 0.236 | 1.5% | 0.33 | 0.33 | 1.63 |
| 　BotRead | 0.306 | 1.9% | 2.17 | 2.17 | 24.71 |
| 　BotPerceive | 0.068 | 0.4% | 0.09 | 0.09 | 0.72 |
| 　BotRead2 | 0.035 | 0.2% | 0.04 | 0.04 | 3.79 |
| 　BotChoose | 0.019 | 0.1% | 0.95 | 0.95 | 22.57 |
| 　BotExecute | 0.011 | 0.1% | 0.09 | 0.09 | 1.88 |
| 　DriveFighter | 1.004 | 6.3% | 3.55 | 3.55 | 29.79 |
| 　ApplyControl | 0.960 | 6.0% | 3.47 | 3.47 | 29.74 |
| 　FighterStamina | 0.160 | 1.0% | 0.17 | 0.17 | 1.92 |
| 　FighterStanding | 0.632 | 4.0% | 2.40 | 2.40 | 29.43 |
| 　FighterDown | 0.053 | 0.3% | 0.72 | 0.72 | 16.92 |
| 　ControlTail | 0.086 | 0.5% | 0.47 | 0.47 | 9.12 |
| PreBepu | 0.058 | 0.4% | 0.06 | 0.06 | 0.92 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.31 |
| Bepu | 1.533 | 9.6% | 9.58 | 9.58 | 91.21 |
| CanvasImpacts | 0.022 | 0.1% | 0.02 | 0.02 | 0.63 |
| FistHits | 0.013 | 0.1% | 0.22 | 0.22 | 5.07 |
| Weapons | 12.027 | 75.3% | 30.68 | 30.68 | 57.06 |
| 　MayTouch | 0.605 | 3.8% | 0.65 | 0.65 | 1.02 |
| 　SweepSetup | 1.609 | 10.1% | 2.07 | 2.07 | 11.96 |
| 　SetupRelative | 1.234 | 7.7% | 1.45 | 1.45 | 3.68 |
| 　SetupFar | 0.090 | 0.6% | 0.13 | 0.13 | 0.28 |
| 　SweepRun | 7.185 | 45.0% | 20.49 | 20.49 | 31.32 |
| 　RunCut | 7.090 | 44.4% | 20.21 | 20.21 | 30.44 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.070 | 0.4% | 0.23 | 0.23 | 1.70 |
| 　Snap | 0.185 | 1.2% | 0.66 | 0.66 | 9.54 |
| 　SnapStiffness | 0.041 | 0.3% | 0.11 | 0.11 | 9.35 |
| 　SnapFind | 0.138 | 0.9% | 0.31 | 0.31 | 0.73 |
| 　SnapSplit | 0.004 | 0.0% | 0.22 | 0.22 | 5.36 |
| 　Bend | 0.029 | 0.2% | 0.08 | 0.08 | 0.56 |
| 　Cut | 0.143 | 0.9% | 3.67 | 3.67 | 38.84 |
| 　Debris | 0.017 | 0.1% | 0.18 | 0.18 | 9.09 |
| 　WeaponClash | 3.299 | 20.7% | 8.65 | 8.65 | 19.77 |
| 　ClashAfter | 0.011 | 0.1% | 0.18 | 0.18 | 9.10 |
| 　ClashPush | 1.313 | 8.2% | 1.56 | 1.56 | 4.89 |
| 　ContactSelf | 1.300 | 8.1% | 2.20 | 2.20 | 19.58 |
| 　ContactOther | 5.350 | 33.5% | 13.73 | 13.73 | 25.50 |
| 　ContactRepass | 0.413 | 2.6% | 0.73 | 0.73 | 3.11 |
| 　ContactClash | 1.819 | 11.4% | 6.76 | 6.76 | 16.04 |
| Disconnect | 0.010 | 0.1% | 0.05 | 0.05 | 0.41 |
| Kicks | 0.364 | 2.3% | 0.51 | 0.51 | 9.48 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.144 | 0.9% | 1.51 | 1.51 | 32.41 |
| After | 0.018 | 0.1% | 0.03 | 0.03 | 0.58 |
| PostStep | 0.083 | 0.5% | 0.14 | 0.14 | 0.73 |
| 　PostDebris | 0.067 | 0.4% | 0.09 | 0.09 | 0.72 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.20 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.011 | 0.1% | 0.03 | 0.03 | 0.57 |
| 　KernelPrepare | 4.510 | 28.2% | 11.43 | 11.43 | 19.82 |
| 　KernelPose | 0.013 | 0.1% | 0.03 | 0.03 | 0.11 |
| 　KernelBlow | 2.545 | 15.9% | 8.71 | 8.71 | 21.23 |
| 　FinishReplay | 0.006 | 0.0% | 0.02 | 0.02 | 2.12 |
| 　KernelPrepareMiss | 3.659 | 22.9% | 8.26 | 8.26 | 13.52 |
| 　KernelBlowMiss | 0.523 | 3.3% | 1.24 | 1.24 | 7.20 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 5.0 | 4.0 / 4.0 | 4% | 1.300 / 2.20 | 9% |
| 相手の体（最初の掃き） | 271.0 / 247.2 | 33.8 / 61.5 | 63% | 5.350 / 13.73 | 59% |
| 掃き直し（2 回目以降） | 9.2 / 16.8 | 3.9 / 6.8 | 7% | 0.413 / 0.73 | 3% |
| 武器どうし | 304.5 / 242.0 | 11.0 / 24.6 | 25% | 1.819 / 6.76 | 29% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 97、Candidates 64752 / 166553、ScanSamples 536 / 979、ChunksTested 884 / 2312、BridgeCells 0 / 0、FilledRebuildCells 2896 / 8510、BeamRebuildCells 906 / 1202、DistanceRebuildCells 1001 / 1470、ChunksCleared 970 / 2192、NearSweepsSelf 4 / 4、NearSweepsOther 34 / 61、NearSweepsRepass 4 / 7、NearSweepsClash 11 / 25、CallsSelf 4 / 5、CallsOther 271 / 247、CallsRepass 9 / 17、CallsClash 304 / 242

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 3.78 s: **114.2**（破片 0、GC0 0）: Bepu 91.2・Weapons 16.0・SweepRun 11.9・RunCut 11.8・ContactOther 8.9・KernelPrepare 8.1・KernelPrepareMiss 7.1・WeaponClash 5.5・FistHits 5.1・ContactClash 4.3・KernelBlow 3.6・Control 1.5・SweepSetup 1.1・ClashPush 1.1・DriveFighter 0.9・ApplyControl 0.9・SetupRelative 0.8・FighterStanding 0.6・MayTouch 0.5・KernelBlowMiss 0.4
- 種 1 の 8.42 s: **79.2**（破片 2、GC0 0）: Control 30.4・DriveFighter 29.8・ApplyControl 29.7・FighterStanding 29.4・Bepu 26.9・Weapons 21.4・SweepRun 14.0・RunCut 13.9・ContactOther 11.6・KernelPrepare 6.9・KernelBlow 6.9・KernelPrepareMiss 5.5・WeaponClash 5.0・ContactClash 2.8・SweepSetup 2.1・ClashPush 2.1・KernelBlowMiss 1.7・SetupRelative 1.7・ContactRepass 1.4・ContactSelf 1.1・MayTouch 0.7・Cut 0.5
- 種 1 の 6.95 s: **78.0**（破片 1、GC0 0）: FighterSplit 32.4・Weapons 22.5・SweepRun 17.6・RunCut 17.4・Bepu 16.6・ContactOther 12.3・KernelPrepare 9.8・KernelPrepareMiss 7.8・KernelBlow 7.5・WeaponClash 6.0・Control 5.8・DriveFighter 5.0・ContactClash 5.0・ApplyControl 4.0・FighterStanding 3.7・SweepSetup 1.5・KernelBlowMiss 1.4・ContactSelf 1.3・SetupRelative 1.2・ContactRepass 1.1・ClashPush 0.8・MayTouch 0.8・Snap 0.4・Kicks 0.4・SnapFind 0.4
- 種 1 の 7.38 s: **61.2**（破片 2、GC0 1）: Weapons 57.1・Cut 38.8・SweepRun 14.4・RunCut 14.1・ContactOther 11.0・KernelPrepare 7.9・KernelBlow 6.2・WeaponClash 3.7・KernelPrepareMiss 3.1・ContactClash 3.0・Control 2.2・ContactSelf 1.4・Bepu 1.3・SweepSetup 1.2・DriveFighter 0.9・ApplyControl 0.9・BotRead 0.9・SetupRelative 0.7・FighterStanding 0.6・ContactRepass 0.6・MayTouch 0.5・ClashPush 0.5・FighterSplit 0.4
- 種 1 の 4.25 s: **56.9**（破片 0、GC0 0）: Weapons 53.3・Cut 29.2・SweepRun 18.8・RunCut 18.7・ContactOther 14.8・KernelPrepare 13.3・KernelPrepareMiss 9.6・WeaponClash 7.3・ContactClash 6.0・KernelBlow 5.3・SweepSetup 1.8・Control 1.6・KernelBlowMiss 1.4・Bepu 1.1・SetupRelative 1.1・ClashPush 1.1・DriveFighter 1.0・ApplyControl 0.9・FighterStanding 0.7・MayTouch 0.5・ContactRepass 0.4・Snap 0.4
- 種 1 の 3.87 s: **50.5**（破片 0、GC0 0）: Bepu 31.9・Weapons 16.9・SweepRun 11.9・RunCut 11.9・ContactOther 9.6・KernelPrepare 8.9・KernelPrepareMiss 7.3・WeaponClash 5.0・ContactClash 3.2・KernelBlow 2.9・Control 1.5・SweepSetup 1.4・SetupRelative 1.0・ClashPush 1.0・DriveFighter 0.9・ApplyControl 0.9・ContactRepass 0.7・FighterStanding 0.7・ClashAfter 0.6・MayTouch 0.5・KernelBlowMiss 0.4
- 種 1 の 19.20 s: **48.8**（破片 3、GC0 0）: Control 30.5・DriveFighter 18.3・ApplyControl 18.3・FighterDown 16.9・Weapons 15.5・BotRead 11.8・SweepRun 8.9・RunCut 8.9・ContactOther 7.5・KernelPrepare 6.0・KernelPrepareMiss 5.1・WeaponClash 4.2・KernelBlow 2.8・ClashPush 2.4・ContactSelf 1.9・SweepSetup 1.8・Bepu 1.7・ContactClash 1.6・SetupRelative 1.5・FighterStanding 1.0・MayTouch 0.7・PostStep 0.6・KernelBlowMiss 0.6・PostRound 0.6・Perception 0.3
- 種 1 の 5.62 s: **47.8**（破片 0、GC0 0）: Control 28.7・DriveFighter 10.8・ApplyControl 10.8・FighterStanding 10.5・Kicks 9.5・ControlTail 9.1・BotRead 8.4・Weapons 8.0・SweepRun 4.9・RunCut 4.9・ContactOther 4.6・KernelBlow 2.9・KernelPrepare 2.0・KernelPrepareMiss 1.4・Bepu 1.3・ContactRepass 0.9・SweepSetup 0.9・MayTouch 0.7・WeaponClash 0.6・SetupRelative 0.6・KernelBlowMiss 0.4・Snap 0.3・ClashPush 0.3・SnapFind 0.3
- 種 2 の 7.45 s: **45.9**（破片 0、GC0 0）: Weapons 40.1・SweepRun 31.3・RunCut 30.4・ContactOther 25.3・KernelBlow 15.5・KernelPrepare 14.9・KernelPrepareMiss 10.8・WeaponClash 9.8・ContactClash 6.8・Control 3.7・ClashPush 2.9・ContactSelf 2.2・DriveFighter 2.2・SweepSetup 2.2・ApplyControl 2.2・KernelBlowMiss 2.1・SetupRelative 1.7・Bepu 1.4・Cut 0.8・RunMass 0.8・Perception 0.7・FighterStanding 0.7・Snap 0.7・MayTouch 0.7・SnapFind 0.6・BotRead 0.4・Kicks 0.3
- 種 1 の 7.97 s: **45.5**（破片 2、GC0 0）: Control 26.0・BotRead 24.7・BotChoose 22.6・Bepu 9.7・Weapons 9.4・WeaponClash 4.8・SweepRun 3.7・RunCut 3.7・ContactClash 2.5・ClashPush 2.2・KernelPrepare 2.1・BotExecute 1.9・ContactSelf 1.7・KernelBlow 1.6・KernelPrepareMiss 1.5・SweepSetup 1.5・ContactOther 1.3・SetupRelative 1.2・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・MayTouch 0.6

