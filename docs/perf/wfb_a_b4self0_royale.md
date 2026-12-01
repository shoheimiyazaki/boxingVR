## perf royale（2026-12-01 11:09、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 31.3 s。物理 111・判断 78。
チェックサム（計測あり）: eeb4414bca705b4e debb31ace7089382
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.51 | 11.38 | 25.63 | 29.05 | 39.83 | 24.2% | 522 / 3 |
| 飛んでいる破片の数（描画の粒） | 543 | 537 | 1568 | 1710 | 1766 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.598 | 12.8% | 2.26 | 2.26 | 17.42 |
| 　Perception | 0.223 | 1.8% | 0.32 | 0.32 | 1.42 |
| 　BotRead | 0.314 | 2.5% | 0.51 | 0.51 | 16.25 |
| 　BotPerceive | 0.074 | 0.6% | 0.15 | 0.15 | 0.98 |
| 　BotRead2 | 0.047 | 0.4% | 0.05 | 0.05 | 2.62 |
| 　BotChoose | 0.009 | 0.1% | 0.01 | 0.01 | 0.57 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.33 |
| 　DriveFighter | 0.962 | 7.7% | 1.31 | 1.31 | 6.41 |
| 　ApplyControl | 0.913 | 7.3% | 1.02 | 1.02 | 2.91 |
| 　FighterStamina | 0.147 | 1.2% | 0.17 | 0.17 | 2.23 |
| 　FighterStanding | 0.653 | 5.2% | 0.71 | 0.71 | 2.13 |
| 　ControlTail | 0.044 | 0.4% | 0.04 | 0.04 | 2.83 |
| PreBepu | 0.053 | 0.4% | 0.06 | 0.06 | 0.37 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.34 |
| Bepu | 1.295 | 10.4% | 1.47 | 1.47 | 9.42 |
| CanvasImpacts | 0.021 | 0.2% | 0.02 | 0.02 | 0.37 |
| FistHits | 0.008 | 0.1% | 0.01 | 0.01 | 0.15 |
| Weapons | 9.266 | 74.1% | 27.49 | 27.49 | 35.34 |
| 　MayTouch | 0.547 | 4.4% | 0.63 | 0.63 | 0.83 |
| 　SweepSetup | 0.421 | 3.4% | 1.25 | 1.25 | 10.09 |
| 　SetupRelative | 0.119 | 1.0% | 0.21 | 0.21 | 0.37 |
| 　SetupFar | 0.074 | 0.6% | 0.15 | 0.15 | 0.25 |
| 　SweepRun | 5.929 | 47.4% | 20.39 | 20.39 | 27.51 |
| 　RunCut | 5.850 | 46.8% | 20.03 | 20.03 | 27.26 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.057 | 0.5% | 0.31 | 0.31 | 1.38 |
| 　Snap | 0.186 | 1.5% | 0.81 | 0.81 | 15.46 |
| 　SnapStiffness | 0.040 | 0.3% | 0.23 | 0.23 | 15.35 |
| 　SnapFind | 0.143 | 1.1% | 0.48 | 0.48 | 0.89 |
| 　SnapSplit | 0.002 | 0.0% | 0.10 | 0.10 | 2.43 |
| 　Bend | 0.024 | 0.2% | 0.07 | 0.07 | 0.43 |
| 　Cut | 0.077 | 0.6% | 1.26 | 1.26 | 17.30 |
| 　Debris | 0.008 | 0.1% | 0.04 | 0.04 | 0.31 |
| 　WeaponClash | 2.908 | 23.2% | 6.59 | 6.59 | 18.34 |
| 　ClashAfter | 0.005 | 0.0% | 0.05 | 0.05 | 0.94 |
| 　ClashPush | 1.072 | 8.6% | 1.69 | 1.69 | 3.75 |
| 　ContactOther | 4.650 | 37.2% | 16.84 | 16.84 | 24.28 |
| 　ContactRepass | 0.288 | 2.3% | 1.16 | 1.16 | 3.78 |
| 　ContactClash | 1.692 | 13.5% | 4.70 | 4.70 | 18.02 |
| Disconnect | 0.012 | 0.1% | 0.03 | 0.03 | 0.38 |
| Kicks | 0.070 | 0.6% | 0.03 | 0.03 | 2.53 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.091 | 0.7% | 0.29 | 0.29 | 2.59 |
| After | 0.014 | 0.1% | 0.02 | 0.02 | 0.03 |
| PostStep | 0.069 | 0.6% | 0.13 | 0.13 | 1.70 |
| 　PostDebris | 0.056 | 0.4% | 0.11 | 0.11 | 0.28 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 1.70 |
| 　KernelPrepare | 4.004 | 32.0% | 10.71 | 10.71 | 15.51 |
| 　KernelPose | 0.011 | 0.1% | 0.04 | 0.04 | 0.13 |
| 　KernelBlow | 1.816 | 14.5% | 9.23 | 9.23 | 15.10 |
| 　FinishReplay | 0.004 | 0.0% | 0.02 | 0.02 | 0.03 |
| 　KernelPrepareMiss | 3.270 | 26.1% | 7.46 | 7.46 | 13.91 |
| 　KernelBlowMiss | 0.408 | 3.3% | 1.40 | 1.40 | 6.11 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 242.5 / 233.9 | 33.4 / 75.8 | 68% | 4.650 / 16.84 | 74% |
| 掃き直し（2 回目以降） | 7.9 / 26.1 | 3.7 / 12.7 | 11% | 0.288 / 1.16 | 5% |
| 武器どうし | 243.6 / 202.8 | 12.2 / 22.3 | 20% | 1.692 / 4.70 | 21% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 50 / 111、Candidates 55828 / 152197、ScanSamples 399 / 1374、ChunksTested 793 / 2810、BridgeCells 0 / 0、FilledRebuildCells 1407 / 16513、BeamRebuildCells 536 / 15135、DistanceRebuildCells 636 / 11580、ChunksCleared 747 / 2068、NearSweepsSelf 0 / 0、NearSweepsOther 33 / 76、NearSweepsRepass 4 / 13、NearSweepsClash 12 / 22、CallsSelf 0 / 0、CallsOther 242 / 234、CallsRepass 8 / 26、CallsClash 244 / 203

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 7.87 s: **39.8**（破片 1、GC0 0）: Weapons 35.3・SweepRun 27.5・RunCut 27.3・ContactOther 24.3・KernelPrepare 14.0・KernelBlow 13.1・WeaponClash 8.2・KernelPrepareMiss 8.2・ContactClash 5.3・ClashPush 2.8・Control 2.4・Bepu 1.5・SweepSetup 1.2・DriveFighter 1.2・KernelBlowMiss 1.1・ApplyControl 1.1・Snap 1.0・BotRead 0.8・FighterStanding 0.8・MayTouch 0.7・SnapFind 0.7・ContactRepass 0.5・Cut 0.4
- 種 2 の 7.85 s: **35.8**（破片 1、GC0 0）: Weapons 31.6・SweepRun 25.7・RunCut 25.4・ContactOther 24.0・KernelPrepare 12.6・KernelBlow 12.6・KernelPrepareMiss 6.7・WeaponClash 5.6・ContactClash 3.0・ClashPush 2.4・Control 2.1・Bepu 1.4・DriveFighter 1.1・ApplyControl 1.0・BotRead 0.7・KernelBlowMiss 0.7・FighterStanding 0.7・Snap 0.6・SweepSetup 0.6・MayTouch 0.5・SnapFind 0.5・Cut 0.4・FighterSplit 0.4
- 種 1 の 13.70 s: **35.6**（破片 1、GC0 1）: Weapons 27.2・WeaponClash 16.5・ContactClash 13.9・SweepSetup 10.1・SweepRun 8.3・RunCut 8.1・ContactOther 8.0・Control 6.4・DriveFighter 5.6・KernelBlow 4.3・Snap 4.2・KernelPrepare 3.7・SnapSplit 2.4・KernelPrepareMiss 2.4・ClashPush 1.5・Bepu 1.4・SnapStiffness 1.2・ApplyControl 1.0・ClashAfter 0.9・ContactRepass 0.9・FighterStanding 0.7・KernelBlowMiss 0.7・MayTouch 0.7・SnapFind 0.5・Perception 0.4・SetupRelative 0.3
- 種 2 の 7.88 s: **34.9**（破片 1、GC0 1）: Weapons 30.7・SweepRun 24.0・RunCut 23.9・ContactOther 17.7・KernelPrepare 14.8・KernelPrepareMiss 9.9・WeaponClash 9.8・KernelBlow 9.0・ContactClash 7.1・ClashPush 2.5・Control 2.3・KernelBlowMiss 1.9・Bepu 1.5・DriveFighter 1.2・ContactRepass 1.1・ApplyControl 1.1・SweepSetup 1.1・FighterStanding 0.8・BotRead 0.8・MayTouch 0.7・Snap 0.6・SnapFind 0.5
- 種 1 の 10.42 s: **34.0**（破片 0、GC0 1）: Weapons 30.5・SweepRun 17.6・RunCut 17.4・ContactOther 13.6・KernelPrepare 11.5・KernelPrepareMiss 10.3・Cut 7.0・KernelBlow 5.8・WeaponClash 5.7・ContactClash 3.6・KernelBlowMiss 2.7・ContactRepass 2.5・ClashPush 1.9・Control 1.8・SweepSetup 1.5・Bepu 1.4・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.7・Perception 0.4・Snap 0.4・BotRead 0.3・SnapFind 0.3
- 種 2 の 7.83 s: **33.8**（破片 1、GC0 0）: Weapons 28.6・SweepRun 23.1・RunCut 22.9・ContactOther 21.8・KernelPrepare 12.3・KernelBlow 10.6・KernelPrepareMiss 7.6・WeaponClash 4.9・Control 3.4・ContactClash 2.5・DriveFighter 2.3・ClashPush 2.3・Bepu 1.4・ApplyControl 1.0・KernelBlowMiss 0.8・BotRead 0.7・FighterStanding 0.7・SweepSetup 0.6・MayTouch 0.6・Cut 0.3・Snap 0.3
- 種 2 の 8.53 s: **33.0**（破片 1、GC0 0）: Weapons 29.5・SweepRun 21.5・RunCut 21.2・WeaponClash 16.7・KernelBlow 15.1・ContactClash 13.8・ContactOther 11.1・KernelBlowMiss 6.1・KernelPrepare 5.9・KernelPrepareMiss 3.8・SweepSetup 2.6・ClashPush 2.6・Control 1.6・Bepu 1.4・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.7・Snap 0.6・MayTouch 0.6・SnapFind 0.4
- 種 2 の 7.15 s: **33.0**（破片 0、GC0 0）: Weapons 28.8・SweepRun 23.6・RunCut 23.4・ContactOther 18.1・KernelPrepare 11.9・KernelBlow 11.4・WeaponClash 7.8・KernelPrepareMiss 7.3・ContactClash 6.2・Control 2.2・Bepu 1.5・ClashPush 1.4・DriveFighter 1.0・ApplyControl 1.0・BotRead 0.8・ContactRepass 0.7・FighterStanding 0.7・Snap 0.7・MayTouch 0.6・KernelBlowMiss 0.6・SweepSetup 0.6・SnapFind 0.5・BotPerceive 0.5・Cut 0.4・FighterSplit 0.3・Perception 0.3
- 種 2 の 7.90 s: **31.8**（破片 1、GC0 0）: Weapons 27.9・SweepRun 21.8・RunCut 21.7・ContactOther 15.1・KernelPrepare 14.7・WeaponClash 9.8・KernelPrepareMiss 8.8・ContactClash 7.2・KernelBlow 6.9・ClashPush 2.5・Control 2.1・KernelBlowMiss 1.6・Bepu 1.5・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 0.8・BotRead 0.7・FighterStanding 0.7・MayTouch 0.6・Snap 0.6・SnapFind 0.5
- 種 2 の 7.52 s: **31.5**（破片 0、GC0 0）: Weapons 27.2・SweepRun 22.6・ContactOther 22.0・RunCut 21.9・KernelBlow 13.6・KernelPrepare 8.2・KernelPrepareMiss 6.0・WeaponClash 2.8・Control 1.9・Bepu 1.5・ContactClash 1.4・ClashPush 1.3・DriveFighter 0.9・ApplyControl 0.9・KernelBlowMiss 0.8・RunMass 0.7・FighterSplit 0.7・BotRead 0.6・FighterStanding 0.6・ContactRepass 0.6・SweepSetup 0.6・MayTouch 0.6・Snap 0.6・SnapFind 0.5・Cut 0.3

