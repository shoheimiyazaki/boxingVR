## perf royale（2026-12-01 11:13、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 30.1 s。物理 111・判断 78。
チェックサム（計測あり）: bfa27783e5d5be9e 7c68343fc2df4d8f
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 11.82 | 10.29 | 24.55 | 30.13 | 43.35 | 23.2% | 321 / 1 |
| 飛んでいる破片の数（描画の粒） | 599 | 594 | 1220 | 1410 | 1486 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.562 | 13.2% | 2.35 | 2.35 | 17.00 |
| 　Perception | 0.217 | 1.8% | 0.37 | 0.37 | 2.31 |
| 　BotRead | 0.279 | 2.4% | 0.63 | 0.63 | 15.84 |
| 　BotPerceive | 0.064 | 0.5% | 0.07 | 0.07 | 0.53 |
| 　BotRead2 | 0.034 | 0.3% | 0.06 | 0.06 | 2.69 |
| 　BotChoose | 0.009 | 0.1% | 0.01 | 0.01 | 0.37 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.32 |
| 　DriveFighter | 0.979 | 8.3% | 1.23 | 1.23 | 7.94 |
| 　ApplyControl | 0.926 | 7.8% | 1.01 | 1.01 | 7.88 |
| 　FighterStamina | 0.144 | 1.2% | 0.15 | 0.15 | 0.97 |
| 　FighterStanding | 0.580 | 4.9% | 0.71 | 0.71 | 7.61 |
| 　FighterDown | 0.093 | 0.8% | 0.02 | 0.02 | 3.54 |
| 　ControlTail | 0.040 | 0.3% | 0.03 | 0.03 | 3.31 |
| PreBepu | 0.065 | 0.6% | 0.07 | 0.07 | 0.36 |
| 　Remember | 0.037 | 0.3% | 0.04 | 0.04 | 0.31 |
| Bepu | 1.451 | 12.3% | 1.52 | 1.52 | 9.72 |
| CanvasImpacts | 0.024 | 0.2% | 0.02 | 0.02 | 0.42 |
| FistHits | 0.011 | 0.1% | 0.01 | 0.01 | 0.18 |
| Weapons | 8.342 | 70.6% | 28.36 | 28.36 | 39.69 |
| 　MayTouch | 0.469 | 4.0% | 0.56 | 0.56 | 0.81 |
| 　SweepSetup | 0.302 | 2.6% | 2.20 | 2.20 | 9.15 |
| 　SetupRelative | 0.077 | 0.6% | 0.17 | 0.17 | 0.30 |
| 　SetupFar | 0.053 | 0.5% | 0.13 | 0.13 | 0.24 |
| 　SweepRun | 5.879 | 49.7% | 20.92 | 20.92 | 27.58 |
| 　RunCut | 5.809 | 49.1% | 20.51 | 20.51 | 27.38 |
| 　RunMass | 0.055 | 0.5% | 0.36 | 0.36 | 1.47 |
| 　Snap | 0.128 | 1.1% | 0.71 | 0.71 | 3.04 |
| 　SnapStiffness | 0.028 | 0.2% | 0.28 | 0.28 | 2.94 |
| 　SnapFind | 0.096 | 0.8% | 0.30 | 0.30 | 0.53 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.12 | 0.95 |
| 　Bend | 0.017 | 0.1% | 0.04 | 0.04 | 0.55 |
| 　Cut | 0.068 | 0.6% | 0.80 | 0.80 | 12.53 |
| 　Debris | 0.007 | 0.1% | 0.04 | 0.04 | 0.42 |
| 　WeaponClash | 2.243 | 19.0% | 9.73 | 9.73 | 20.99 |
| 　ClashAfter | 0.004 | 0.0% | 0.13 | 0.13 | 1.01 |
| 　ClashPush | 0.642 | 5.4% | 1.69 | 1.69 | 3.66 |
| 　ContactSelf | 1.101 | 9.3% | 0.46 | 0.46 | 18.50 |
| 　ContactOther | 3.554 | 30.1% | 15.18 | 15.18 | 22.86 |
| 　ContactRepass | 0.183 | 1.6% | 0.66 | 0.66 | 2.10 |
| 　ContactClash | 1.454 | 12.3% | 7.73 | 7.73 | 17.96 |
| Disconnect | 0.011 | 0.1% | 0.09 | 0.09 | 0.43 |
| Kicks | 0.136 | 1.2% | 0.00 | 0.00 | 7.59 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.110 | 0.9% | 0.53 | 0.53 | 8.53 |
| After | 0.015 | 0.1% | 0.02 | 0.02 | 0.06 |
| PostStep | 0.084 | 0.7% | 0.13 | 0.13 | 1.67 |
| 　PostDebris | 0.065 | 0.5% | 0.10 | 0.10 | 0.31 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.16 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.014 | 0.1% | 0.01 | 0.01 | 1.67 |
| 　KernelPrepare | 3.625 | 30.7% | 12.58 | 12.58 | 17.00 |
| 　KernelPose | 0.010 | 0.1% | 0.05 | 0.05 | 0.16 |
| 　KernelBlow | 2.157 | 18.3% | 7.84 | 7.84 | 20.00 |
| 　FinishReplay | 0.004 | 0.0% | 0.02 | 0.02 | 0.42 |
| 　KernelPrepareMiss | 2.873 | 24.3% | 8.92 | 8.92 | 13.50 |
| 　KernelBlowMiss | 0.436 | 3.7% | 2.11 | 2.11 | 7.80 |
| （枠の外） | 0.005 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.1 / 3.7 | 3.0 / 1.8 | 2% | 1.101 / 0.46 | 2% |
| 相手の体（最初の掃き） | 215.9 / 238.2 | 21.1 / 70.9 | 68% | 3.554 / 15.18 | 63% |
| 掃き直し（2 回目以降） | 6.2 / 13.8 | 2.0 / 6.5 | 6% | 0.183 / 0.66 | 3% |
| 武器どうし | 301.3 / 339.0 | 8.5 / 24.5 | 24% | 1.454 / 7.73 | 32% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 36 / 104、Candidates 50110 / 174576、ScanSamples 397 / 1918、ChunksTested 752 / 2474、BridgeCells 0 / 0、FilledRebuildCells 2708 / 84633、BeamRebuildCells 690 / 21716、DistanceRebuildCells 686 / 24171、ChunksCleared 777 / 2339、NearSweepsSelf 3 / 2、NearSweepsOther 21 / 71、NearSweepsRepass 2 / 6、NearSweepsClash 8 / 25、CallsSelf 4 / 4、CallsOther 216 / 238、CallsRepass 6 / 14、CallsClash 301 / 339

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 6.92 s: **43.4**（破片 0、GC0 1）: Weapons 39.7・SweepRun 27.2・RunCut 26.8・WeaponClash 21.0・ContactClash 18.0・ContactOther 15.6・KernelBlow 14.4・KernelPrepare 12.2・KernelPrepareMiss 11.4・KernelBlowMiss 7.8・SweepSetup 5.0・Snap 2.7・ClashPush 2.4・SnapStiffness 1.9・Control 1.7・ContactRepass 1.5・Bepu 1.5・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・MayTouch 0.5・ClashAfter 0.5・SnapSplit 0.4・SnapFind 0.4・RunMass 0.3
- 種 2 の 6.90 s: **39.3**（破片 0、GC0 0）: Weapons 34.8・WeaponClash 20.7・SweepRun 19.4・RunCut 19.2・ContactClash 17.5・KernelPrepare 13.2・KernelPrepareMiss 12.6・ContactOther 11.7・SweepSetup 9.2・KernelBlow 5.8・KernelBlowMiss 3.6・Control 2.7・ClashPush 2.1・DriveFighter 2.0・Snap 1.5・Bepu 1.4・ContactRepass 1.1・ClashAfter 1.0・SnapSplit 1.0・ApplyControl 0.9・FighterStanding 0.7・MayTouch 0.5・SnapStiffness 0.4・Perception 0.3
- 種 1 の 4.38 s: **37.4**（破片 0、GC0 0）: Weapons 33.4・SweepRun 17.4・RunCut 17.1・Cut 12.5・KernelPrepare 11.6・ContactOther 9.9・WeaponClash 9.3・ContactClash 8.3・KernelPrepareMiss 7.7・KernelBlow 5.4・Control 1.7・Bepu 1.2・KernelBlowMiss 1.0・DriveFighter 1.0・ApplyControl 0.9・ClashPush 0.8・SweepSetup 0.7・FighterStanding 0.7・MayTouch 0.4・Snap 0.4・ContactRepass 0.4・BotRead 0.4・FighterSplit 0.3・Disconnect 0.3
- 種 2 の 7.03 s: **36.2**（破片 0、GC0 1）: Weapons 29.7・WeaponClash 16.7・SweepRun 15.4・RunCut 15.4・ContactClash 12.9・ContactOther 10.7・KernelPrepare 10.0・KernelPrepareMiss 9.5・SweepSetup 7.9・KernelBlow 5.2・Control 4.7・DriveFighter 4.1・KernelBlowMiss 3.7・ClashPush 3.5・Bepu 1.5・ApplyControl 1.1・FighterStanding 0.8・MayTouch 0.6・Snap 0.6・ContactSelf 0.5・SnapStiffness 0.5
- 種 1 の 6.88 s: **35.6**（破片 0、GC0 0）: Weapons 31.7・SweepRun 27.6・RunCut 27.4・KernelPrepare 17.0・ContactOther 16.3・WeaponClash 11.5・KernelPrepareMiss 11.0・ContactClash 10.4・KernelBlow 10.3・Control 1.9・KernelBlowMiss 1.7・Bepu 1.4・DriveFighter 1.1・ContactRepass 1.1・ApplyControl 1.1・ContactSelf 1.1・ClashPush 0.8・FighterStanding 0.8・SweepSetup 0.6・Snap 0.6・MayTouch 0.5・SnapFind 0.5・BotRead 0.4
- 種 1 の 9.50 s: **34.7**（破片 1、GC0 0）: Weapons 23.0・SweepRun 19.3・RunCut 19.1・ContactOther 14.6・KernelPrepare 12.7・KernelPrepareMiss 9.4・FighterSplit 8.5・WeaponClash 6.6・KernelBlow 6.3・ContactClash 5.4・Control 1.6・Bepu 1.4・KernelBlowMiss 1.1・ClashPush 1.1・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・MayTouch 0.5・SweepSetup 0.4・Snap 0.3
- 種 2 の 7.73 s: **33.8**（破片 0、GC0 0）: Weapons 29.1・SweepRun 24.0・RunCut 23.0・ContactOther 22.9・KernelPrepare 12.0・KernelBlow 10.9・KernelPrepareMiss 6.6・WeaponClash 3.2・Control 2.2・ClashPush 1.8・Bepu 1.7・ContactClash 1.2・ContactRepass 1.2・DriveFighter 1.1・ApplyControl 1.1・RunMass 0.9・KernelBlowMiss 0.8・FighterStanding 0.8・Perception 0.7・MayTouch 0.7・SweepSetup 0.6・FighterSplit 0.5・Snap 0.5・SnapFind 0.4
- 種 1 の 6.93 s: **33.7**（破片 0、GC0 0）: Weapons 30.3・SweepRun 25.5・RunCut 25.1・ContactOther 16.2・KernelPrepare 15.1・WeaponClash 11.0・KernelBlow 9.9・ContactClash 9.9・KernelPrepareMiss 9.6・Control 1.7・Bepu 1.3・SweepSetup 1.3・KernelBlowMiss 1.2・ContactSelf 1.2・DriveFighter 1.0・ApplyControl 1.0・ClashPush 0.9・FighterStanding 0.7・Snap 0.6・MayTouch 0.6・RunMass 0.4・SnapFind 0.4・BotRead 0.3
- 種 2 の 6.93 s: **32.7**（破片 0、GC0 0）: Weapons 28.9・SweepRun 20.0・RunCut 19.8・ContactOther 13.6・WeaponClash 12.2・KernelPrepare 10.4・KernelBlow 9.3・ContactClash 8.8・KernelPrepareMiss 7.2・KernelBlowMiss 3.8・ClashPush 2.5・Snap 2.1・Control 2.0・Bepu 1.4・ContactRepass 1.3・SweepSetup 1.3・DriveFighter 1.0・SnapStiffness 1.0・ApplyControl 0.9・SnapSplit 0.8・ClashAfter 0.7・FighterStanding 0.7・Perception 0.6・MayTouch 0.6・SnapFind 0.3・Cut 0.3
- 種 1 の 4.88 s: **32.2**（破片 0、GC0 1）: Weapons 23.3・SweepRun 19.2・RunCut 18.7・KernelPrepare 12.6・ContactOther 11.9・WeaponClash 9.7・ContactClash 8.7・KernelPrepareMiss 8.2・Control 7.0・KernelBlow 6.1・BotRead 5.7・SweepSetup 1.4・Bepu 1.3・DriveFighter 1.0・ApplyControl 0.9・KernelBlowMiss 0.9・ClashPush 0.8・FighterStanding 0.7・MayTouch 0.4・RunMass 0.4・ContactRepass 0.4・Snap 0.3

