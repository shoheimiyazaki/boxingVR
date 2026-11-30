## perf royale（2026-12-01 08:51、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 37.5 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.99 | 13.59 | 28.42 | 46.83 | 71.85 | 32.0% | 680 / 7 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.551 | 10.3% | 1.85 | 1.85 | 15.65 |
| 　Perception | 0.216 | 1.4% | 0.25 | 0.25 | 0.95 |
| 　BotRead | 0.304 | 2.0% | 0.43 | 0.43 | 14.36 |
| 　BotPerceive | 0.065 | 0.4% | 0.08 | 0.08 | 1.50 |
| 　BotRead2 | 0.038 | 0.3% | 0.12 | 0.12 | 2.39 |
| 　BotChoose | 0.017 | 0.1% | 0.02 | 0.02 | 12.87 |
| 　BotExecute | 0.013 | 0.1% | 0.02 | 0.02 | 1.17 |
| 　DriveFighter | 0.898 | 6.0% | 0.99 | 0.99 | 9.15 |
| 　ApplyControl | 0.861 | 5.7% | 0.96 | 0.96 | 9.11 |
| 　FighterStamina | 0.144 | 1.0% | 0.20 | 0.20 | 0.62 |
| 　FighterStanding | 0.562 | 3.7% | 0.64 | 0.64 | 8.80 |
| 　FighterDown | 0.049 | 0.3% | 0.00 | 0.00 | 3.21 |
| 　ControlTail | 0.080 | 0.5% | 0.04 | 0.04 | 4.11 |
| PreBepu | 0.051 | 0.3% | 0.07 | 0.07 | 0.69 |
| 　Remember | 0.026 | 0.2% | 0.04 | 0.04 | 0.38 |
| Bepu | 1.549 | 10.3% | 1.66 | 1.66 | 15.45 |
| CanvasImpacts | 0.024 | 0.2% | 0.05 | 0.05 | 0.50 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 11.249 | 75.0% | 52.53 | 52.53 | 67.52 |
| 　MayTouch | 0.619 | 4.1% | 0.68 | 0.68 | 1.92 |
| 　SweepSetup | 0.541 | 3.6% | 1.44 | 1.44 | 11.28 |
| 　SetupRelative | 0.138 | 0.9% | 0.23 | 0.23 | 0.40 |
| 　SetupFar | 0.102 | 0.7% | 0.28 | 0.28 | 2.46 |
| 　SweepRun | 7.867 | 52.5% | 43.76 | 43.76 | 59.08 |
| 　RunCut | 7.761 | 51.8% | 43.48 | 43.48 | 58.64 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.072 | 0.5% | 0.17 | 0.17 | 1.59 |
| 　Snap | 0.223 | 1.5% | 2.50 | 2.50 | 26.92 |
| 　SnapStiffness | 0.057 | 0.4% | 1.71 | 1.71 | 26.38 |
| 　SnapFind | 0.158 | 1.1% | 0.68 | 0.68 | 1.05 |
| 　SnapSplit | 0.004 | 0.0% | 0.07 | 0.07 | 3.32 |
| 　Bend | 0.033 | 0.2% | 0.22 | 0.22 | 0.99 |
| 　Cut | 0.117 | 0.8% | 1.09 | 1.09 | 14.66 |
| 　Debris | 0.013 | 0.1% | 0.19 | 0.19 | 3.01 |
| 　WeaponClash | 3.025 | 20.2% | 18.46 | 18.46 | 41.48 |
| 　ClashAfter | 0.009 | 0.1% | 0.19 | 0.19 | 3.03 |
| 　ClashPush | 0.975 | 6.5% | 0.88 | 0.88 | 3.55 |
| 　ContactSelf | 1.393 | 9.3% | 1.81 | 1.81 | 39.35 |
| 　ContactOther | 4.958 | 33.1% | 28.04 | 28.04 | 45.32 |
| 　ContactRepass | 0.322 | 2.1% | 1.22 | 1.22 | 3.28 |
| 　ContactClash | 1.874 | 12.5% | 17.16 | 17.16 | 40.38 |
| Disconnect | 0.008 | 0.1% | 0.14 | 0.14 | 0.40 |
| Kicks | 0.324 | 2.2% | 0.01 | 0.01 | 5.65 |
| Elbows | 0.003 | 0.0% | 0.01 | 0.01 | 0.26 |
| FighterSplit | 0.113 | 0.8% | 0.11 | 0.11 | 15.91 |
| After | 0.014 | 0.1% | 0.06 | 0.06 | 0.57 |
| PostStep | 0.089 | 0.6% | 0.29 | 0.29 | 4.82 |
| 　PostDebris | 0.078 | 0.5% | 0.23 | 0.23 | 4.77 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.35 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.27 |
| 　KernelPrepare | 4.654 | 31.0% | 18.67 | 18.67 | 23.57 |
| 　KernelPose | 0.014 | 0.1% | 0.07 | 0.07 | 0.12 |
| 　KernelBlow | 3.069 | 20.5% | 24.64 | 24.64 | 39.47 |
| 　FinishReplay | 0.007 | 0.0% | 0.05 | 0.05 | 0.65 |
| 　KernelPrepareMiss | 3.780 | 25.2% | 12.70 | 12.70 | 16.93 |
| 　KernelBlowMiss | 0.674 | 4.5% | 7.33 | 7.33 | 11.02 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.0 | 4.0 / 0.9 | 1% | 1.393 / 1.81 | 4% |
| 相手の体（最初の掃き） | 271.0 / 221.7 | 33.8 / 71.7 | 68% | 4.958 / 28.04 | 58% |
| 掃き直し（2 回目以降） | 9.2 / 17.8 | 3.9 / 6.5 | 6% | 0.322 / 1.22 | 3% |
| 武器どうし | 304.5 / 194.0 | 11.0 / 26.2 | 25% | 1.874 / 17.16 | 36% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 105、Candidates 64752 / 230241、ScanSamples 536 / 691、ChunksTested 884 / 1768、BridgeCells 0 / 0、FilledRebuildCells 2896 / 13330、BeamRebuildCells 906 / 12865、DistanceRebuildCells 1001 / 2690、ChunksCleared 970 / 1640、NearSweepsSelf 4 / 1、NearSweepsOther 34 / 72、NearSweepsRepass 4 / 6、NearSweepsClash 11 / 26、CallsSelf 4 / 4、CallsOther 271 / 222、CallsRepass 9 / 18、CallsClash 304 / 194

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.42 s: **71.8**（破片 0、GC0 0）: Weapons 67.5・SweepRun 59.1・RunCut 58.6・ContactOther 45.3・KernelBlow 35.5・KernelPrepare 22.9・KernelPrepareMiss 16.9・WeaponClash 16.3・ContactClash 15.0・KernelBlowMiss 11.0・ContactRepass 2.4・Control 1.9・SweepSetup 1.8・Bepu 1.6・Snap 1.3・ClashPush 1.0・SnapFind 0.9・DriveFighter 0.9・ApplyControl 0.9・Cut 0.9・MayTouch 0.8・FighterStanding 0.6・BotRead 0.5・Bend 0.5・ContactSelf 0.4・SetupFar 0.4・SnapStiffness 0.4
- 種 1 の 4.40 s: **64.3**（破片 0、GC0 1）: Weapons 60.0・SweepRun 51.3・RunCut 50.9・ContactOther 40.4・KernelBlow 28.6・KernelPrepare 22.0・WeaponClash 14.8・KernelPrepareMiss 14.6・ContactClash 13.5・KernelBlowMiss 10.2・SweepSetup 2.9・ContactRepass 2.0・Control 1.8・Bepu 1.5・Snap 1.1・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.7・SnapFind 0.7・FighterStanding 0.6・Bend 0.6・Cut 0.5・BotRead 0.4・SetupFar 0.3・PostStep 0.3・SnapStiffness 0.3
- 種 1 の 4.52 s: **62.9**（破片 0、GC0 0）: Weapons 59.1・SweepRun 52.6・RunCut 52.4・ContactOther 30.3・KernelBlow 30.0・WeaponClash 26.5・ContactClash 25.1・KernelPrepare 22.2・KernelPrepareMiss 14.6・KernelBlowMiss 7.4・Control 1.6・SweepSetup 1.5・Bepu 1.5・Snap 1.1・ClashPush 1.0・SnapFind 0.9・DriveFighter 0.8・ApplyControl 0.8・MayTouch 0.6・FighterStanding 0.6・BotRead 0.4・PostStep 0.4・SetupFar 0.3・PostDebris 0.3
- 種 1 の 4.47 s: **61.6**（破片 0、GC0 1）: Weapons 57.5・SweepRun 47.6・RunCut 47.4・ContactOther 29.4・KernelBlow 26.3・WeaponClash 24.8・ContactClash 23.3・KernelPrepare 20.9・KernelPrepareMiss 14.9・KernelBlowMiss 7.7・Snap 3.6・SweepSetup 2.3・Control 1.7・SnapSplit 1.6・Bepu 1.5・ContactRepass 1.4・SnapStiffness 1.3・ClashPush 0.9・DriveFighter 0.8・ApplyControl 0.8・MayTouch 0.6・SnapFind 0.6・FighterStanding 0.5・ClashAfter 0.5・BotRead 0.4・PostStep 0.3・SetupFar 0.3
- 種 1 の 4.48 s: **61.3**（破片 0、GC0 0）: Weapons 57.5・SweepRun 51.4・RunCut 50.0・ContactOther 32.2・KernelBlow 28.0・WeaponClash 22.2・KernelPrepare 21.8・ContactClash 20.9・KernelPrepareMiss 15.0・KernelBlowMiss 8.2・Control 1.6・Bepu 1.5・SweepSetup 1.4・RunMass 1.3・ContactRepass 1.0・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.8・Snap 0.8・SnapFind 0.6・MayTouch 0.6・FighterStanding 0.6・Cut 0.5・BotRead 0.4・PostStep 0.3・SetupFar 0.3
- 種 1 の 4.50 s: **60.6**（破片 0、GC0 0）: Weapons 56.8・SweepRun 51.0・RunCut 50.9・ContactOther 32.0・KernelBlow 28.9・KernelPrepare 21.8・WeaponClash 21.5・ContactClash 20.2・KernelPrepareMiss 14.4・KernelBlowMiss 9.2・Control 1.7・Bepu 1.6・SweepSetup 1.3・ContactRepass 1.2・ClashPush 1.0・DriveFighter 0.9・Snap 0.8・ApplyControl 0.8・SnapFind 0.7・MayTouch 0.6・FighterStanding 0.6・BotRead 0.4・PostStep 0.3・SetupFar 0.3
- 種 1 の 4.25 s: **59.4**（破片 0、GC0 0）: Weapons 55.0・SweepRun 35.4・RunCut 35.2・ContactOther 27.2・KernelBlow 19.1・KernelPrepare 15.9・Cut 13.9・KernelPrepareMiss 11.8・WeaponClash 11.2・ContactClash 10.1・KernelBlowMiss 8.5・Control 1.7・Bepu 1.5・SweepSetup 1.3・ContactRepass 1.0・Snap 0.9・DriveFighter 0.9・ClashPush 0.8・ApplyControl 0.8・MayTouch 0.6・PostStep 0.6・FighterStanding 0.6・SnapFind 0.5・BotRead 0.4・Bend 0.4・PostWounds 0.4・SnapStiffness 0.3・Disconnect 0.3
- 種 1 の 4.45 s: **59.1**（破片 0、GC0 0）: Weapons 54.6・SweepRun 48.4・RunCut 48.2・ContactOther 34.2・KernelBlow 26.3・KernelPrepare 21.7・WeaponClash 15.7・KernelPrepareMiss 15.6・ContactClash 14.5・KernelBlowMiss 7.8・ContactRepass 2.6・Control 1.6・Bepu 1.5・SweepSetup 1.5・Snap 1.2・ClashPush 0.8・DriveFighter 0.8・SnapFind 0.8・ApplyControl 0.8・MayTouch 0.6・After 0.6・FighterStanding 0.6・BotRead 0.4・PostStep 0.3・SetupFar 0.3・SnapStiffness 0.3
- 種 1 の 4.53 s: **58.7**（破片 0、GC0 0）: Weapons 54.7・SweepRun 48.7・RunCut 48.5・ContactOther 27.4・KernelBlow 27.4・WeaponClash 24.8・ContactClash 23.4・KernelPrepare 21.0・KernelPrepareMiss 14.2・KernelBlowMiss 7.6・Control 1.7・Bepu 1.6・SweepSetup 1.1・ClashPush 1.1・DriveFighter 0.9・ApplyControl 0.8・Snap 0.8・MayTouch 0.7・SnapFind 0.6・FighterStanding 0.6・BotRead 0.4・PostStep 0.4・SetupFar 0.3・PostDebris 0.3
- 種 1 の 1.58 s: **58.6**（破片 0、GC0 0）: Weapons 53.6・SweepRun 41.6・RunCut 41.3・KernelBlow 39.5・ContactSelf 39.4・WeaponClash 11.6・ContactClash 11.1・KernelBlowMiss 10.0・Snap 8.2・SnapStiffness 7.8・Control 2.8・Bepu 1.7・KernelPrepare 1.7・DriveFighter 1.6・ApplyControl 1.6・FighterStanding 1.1・KernelPrepareMiss 1.1・BotRead 0.8・MayTouch 0.5・Cut 0.5・Bend 0.4・SnapFind 0.4

