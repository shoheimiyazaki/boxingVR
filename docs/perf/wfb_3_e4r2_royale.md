## perf royale（2026-12-01 01:26、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 33.4 s。物理 110・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 13.38 | 10.53 | 31.29 | 41.01 | 93.17 | 28.3% | 528 / 0 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.524 | 11.4% | 2.49 | 2.49 | 12.36 |
| 　Perception | 0.255 | 1.9% | 0.39 | 0.39 | 1.61 |
| 　BotRead | 0.291 | 2.2% | 0.84 | 0.84 | 10.76 |
| 　BotPerceive | 0.054 | 0.4% | 0.05 | 0.05 | 1.93 |
| 　BotRead2 | 0.040 | 0.3% | 0.06 | 0.06 | 2.39 |
| 　BotChoose | 0.017 | 0.1% | 0.01 | 0.01 | 8.24 |
| 　BotExecute | 0.013 | 0.1% | 0.02 | 0.02 | 1.26 |
| 　DriveFighter | 0.871 | 6.5% | 0.99 | 0.99 | 11.02 |
| 　ApplyControl | 0.841 | 6.3% | 0.94 | 0.94 | 10.99 |
| 　FighterStamina | 0.148 | 1.1% | 0.16 | 0.16 | 2.05 |
| 　FighterStanding | 0.542 | 4.1% | 0.64 | 0.64 | 2.02 |
| 　FighterDown | 0.045 | 0.3% | 0.01 | 0.01 | 10.27 |
| 　ControlTail | 0.053 | 0.4% | 0.17 | 0.17 | 3.14 |
| PreBepu | 0.051 | 0.4% | 0.05 | 0.05 | 0.43 |
| 　Remember | 0.025 | 0.2% | 0.02 | 0.02 | 0.31 |
| Bepu | 1.455 | 10.9% | 2.00 | 2.00 | 16.50 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 1.41 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 10.007 | 74.8% | 42.14 | 42.14 | 88.10 |
| 　MayTouch | 0.539 | 4.0% | 0.72 | 0.72 | 1.27 |
| 　SweepSetup | 0.418 | 3.1% | 1.51 | 1.51 | 7.51 |
| 　SetupRelative | 0.106 | 0.8% | 0.22 | 0.22 | 0.31 |
| 　SetupFar | 0.077 | 0.6% | 0.20 | 0.20 | 0.38 |
| 　SweepRun | 6.922 | 51.7% | 34.30 | 34.30 | 73.62 |
| 　RunCut | 6.819 | 50.9% | 33.66 | 33.66 | 73.03 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　RunMass | 0.077 | 0.6% | 0.55 | 0.55 | 1.38 |
| 　Snap | 0.210 | 1.6% | 0.70 | 0.70 | 20.44 |
| 　SnapStiffness | 0.046 | 0.3% | 0.17 | 0.17 | 20.21 |
| 　SnapFind | 0.159 | 1.2% | 0.51 | 0.51 | 1.17 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.58 |
| 　Bend | 0.023 | 0.2% | 0.12 | 0.12 | 0.96 |
| 　Cut | 0.098 | 0.7% | 1.64 | 1.64 | 15.81 |
| 　Debris | 0.014 | 0.1% | 0.09 | 0.09 | 3.50 |
| 　WeaponClash | 2.725 | 20.4% | 12.46 | 12.46 | 51.36 |
| 　ClashAfter | 0.008 | 0.1% | 0.04 | 0.04 | 3.86 |
| 　ClashPush | 0.835 | 6.2% | 1.91 | 1.91 | 3.16 |
| 　ContactSelf | 1.401 | 10.5% | 4.64 | 4.64 | 32.99 |
| 　ContactOther | 4.236 | 31.7% | 20.51 | 20.51 | 41.23 |
| 　ContactRepass | 0.278 | 2.1% | 1.18 | 1.18 | 2.73 |
| 　ContactClash | 1.747 | 13.1% | 10.33 | 10.33 | 48.15 |
| Disconnect | 0.006 | 0.0% | 0.04 | 0.04 | 0.50 |
| Kicks | 0.056 | 0.4% | 0.34 | 0.34 | 4.62 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.29 |
| FighterSplit | 0.126 | 0.9% | 0.48 | 0.48 | 10.26 |
| After | 0.017 | 0.1% | 0.02 | 0.02 | 0.40 |
| PostStep | 0.090 | 0.7% | 0.17 | 0.17 | 0.65 |
| 　PostDebris | 0.077 | 0.6% | 0.15 | 0.15 | 0.62 |
| 　PostWounds | 0.002 | 0.0% | 0.00 | 0.00 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.36 |
| 　KernelPrepare | 4.020 | 30.0% | 16.42 | 16.42 | 27.67 |
| 　KernelPose | 0.011 | 0.1% | 0.05 | 0.05 | 0.21 |
| 　KernelBlow | 2.765 | 20.7% | 17.12 | 17.12 | 46.04 |
| 　FinishReplay | 0.009 | 0.1% | 0.04 | 0.04 | 0.47 |
| 　KernelPrepareMiss | 3.247 | 24.3% | 11.98 | 11.98 | 21.75 |
| 　KernelBlowMiss | 0.466 | 3.5% | 2.38 | 2.38 | 9.29 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.7 / 5.1 | 3.5 / 3.8 | 3% | 1.401 / 4.64 | 13% |
| 相手の体（最初の掃き） | 212.8 / 233.9 | 28.3 / 95.2 | 64% | 4.236 / 20.51 | 56% |
| 掃き直し（2 回目以降） | 9.4 / 27.3 | 3.5 / 11.2 | 7% | 0.278 / 1.18 | 3% |
| 武器どうし | 186.3 / 206.6 | 11.1 / 39.2 | 26% | 1.747 / 10.33 | 28% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 151、Candidates 52911 / 235484、ScanSamples 454 / 2142、ChunksTested 916 / 4042、BridgeCells 0 / 0、FilledRebuildCells 1709 / 37022、BeamRebuildCells 460 / 1736、DistanceRebuildCells 535 / 7969、ChunksCleared 1113 / 4147、NearSweepsSelf 4 / 4、NearSweepsOther 28 / 95、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 39、CallsSelf 5 / 5、CallsOther 213 / 234、CallsRepass 9 / 27、CallsClash 186 / 207

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **93.2**（破片 0、GC0 0）: Weapons 88.1・SweepRun 73.6・RunCut 73.0・WeaponClash 51.4・ContactClash 48.2・KernelBlow 46.0・ContactOther 32.9・KernelPrepare 26.7・KernelPrepareMiss 19.3・KernelBlowMiss 9.3・SweepSetup 7.5・ClashPush 2.8・Control 1.9・Bepu 1.8・Snap 1.2・DriveFighter 1.1・ApplyControl 1.1・ContactRepass 1.1・MayTouch 0.8・SnapFind 0.8・FighterStanding 0.7・FighterSplit 0.7・ContactSelf 0.6・RunMass 0.5・Perception 0.5・SnapStiffness 0.4・Disconnect 0.4・Cut 0.3
- 種 2 の 10.40 s: **70.8**（破片 0、GC0 1）: Weapons 66.7・SweepRun 57.9・RunCut 57.3・ContactOther 41.2・KernelBlow 29.4・KernelPrepare 27.7・KernelPrepareMiss 21.8・WeaponClash 19.8・ContactClash 16.7・KernelBlowMiss 7.3・ClashPush 2.8・ContactRepass 2.1・SweepSetup 2.0・Control 1.8・Bepu 1.7・DriveFighter 0.9・ContactSelf 0.9・ApplyControl 0.9・MayTouch 0.8・Snap 0.8・SnapFind 0.6・FighterStanding 0.6・Perception 0.6・Cut 0.5・RunMass 0.5・FighterSplit 0.3・SetupRelative 0.3
- 種 2 の 10.43 s: **57.8**（破片 0、GC0 1）: Weapons 53.4・SweepRun 44.7・RunCut 43.5・ContactOther 31.5・KernelPrepare 25.7・KernelPrepareMiss 20.4・KernelBlow 17.5・WeaponClash 16.8・ContactClash 13.7・KernelBlowMiss 4.4・ClashPush 2.8・ContactRepass 2.3・Control 2.1・Bepu 1.9・SweepSetup 1.7・RunMass 1.0・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.8・Snap 0.8・Perception 0.7・FighterStanding 0.7・SnapFind 0.6・Cut 0.6・SetupRelative 0.3・SetupFar 0.3
- 種 2 の 10.42 s: **54.9**（破片 0、GC0 0）: Weapons 50.3・SweepRun 43.0・RunCut 42.1・ContactOther 28.2・KernelPrepare 23.9・KernelBlow 18.1・WeaponClash 17.7・KernelPrepareMiss 17.4・ContactClash 14.9・KernelBlowMiss 4.8・ClashPush 2.6・Control 1.9・ContactRepass 1.9・Bepu 1.9・SweepSetup 1.4・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・MayTouch 0.7・Perception 0.7・Snap 0.7・FighterStanding 0.6・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4
- 種 1 の 7.27 s: **47.6**（破片 0、GC0 1）: Weapons 32.2・Cut 15.8・SweepRun 13.0・RunCut 12.8・Bepu 11.7・ContactOther 7.9・KernelPrepare 7.2・WeaponClash 5.6・KernelBlow 5.6・KernelPrepareMiss 4.9・ContactClash 4.7・Control 3.3・DriveFighter 2.0・ApplyControl 1.4・ContactSelf 1.3・BotRead 1.0・FighterStanding 0.9・SweepSetup 0.7・ClashPush 0.7・MayTouch 0.6・KernelBlowMiss 0.3
- 種 2 の 10.37 s: **46.5**（破片 0、GC0 0）: Weapons 42.3・SweepRun 35.1・RunCut 34.7・KernelPrepare 25.2・ContactOther 20.4・KernelPrepareMiss 20.1・WeaponClash 17.3・ContactClash 14.3・KernelBlow 9.3・ClashPush 2.8・KernelBlowMiss 2.7・ContactRepass 1.8・Bepu 1.8・Control 1.7・DriveFighter 1.0・SweepSetup 1.0・ApplyControl 1.0・MayTouch 0.7・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.6・FighterSplit 0.5・Cut 0.4・RunMass 0.3・SetupRelative 0.3
- 種 1 の 6.73 s: **46.4**（破片 0、GC0 1）: Weapons 35.1・SweepRun 30.2・RunCut 29.5・ContactOther 20.1・KernelBlow 17.7・KernelPrepare 11.7・WeaponClash 9.4・KernelPrepareMiss 8.6・ContactClash 8.3・Control 8.1・BotRead 6.3・ContactSelf 2.3・Bepu 1.3・SweepSetup 1.1・ContactRepass 1.0・KernelBlowMiss 1.0・DriveFighter 1.0・ApplyControl 1.0・ClashPush 0.8・MayTouch 0.8・FighterSplit 0.7・FighterStanding 0.7・Kicks 0.7・RunMass 0.7・Snap 0.6・ControlTail 0.4・Cut 0.4・SnapFind 0.3
- 種 2 の 10.45 s: **45.9**（破片 0、GC0 0）: Weapons 42.1・SweepRun 34.5・RunCut 34.2・ContactOther 25.4・KernelPrepare 23.6・KernelPrepareMiss 17.5・WeaponClash 12.5・KernelBlow 10.4・ContactClash 9.7・KernelBlowMiss 3.6・ClashPush 2.7・ContactRepass 1.9・SweepSetup 1.8・Control 1.8・Bepu 1.6・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.6・Perception 0.6・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 13.47 s: **45.6**（破片 0、GC0 1）: Weapons 41.5・SweepRun 22.1・RunCut 22.0・ContactOther 15.7・Cut 13.6・KernelPrepare 13.1・KernelBlow 8.9・KernelPrepareMiss 8.9・WeaponClash 6.9・ContactClash 5.5・Control 2.0・ContactRepass 2.0・SweepSetup 1.9・KernelBlowMiss 1.8・Bepu 1.7・ContactSelf 1.5・ClashPush 1.2・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・MayTouch 0.7・FighterStanding 0.5・Snap 0.5・SnapFind 0.4
- 種 2 の 10.35 s: **45.1**（破片 0、GC0 1）: Weapons 40.8・SweepRun 33.5・RunCut 32.6・ContactOther 20.6・KernelPrepare 20.5・KernelPrepareMiss 15.8・WeaponClash 15.1・ContactClash 12.2・KernelBlow 12.0・ClashPush 2.8・ContactSelf 2.5・KernelBlowMiss 2.2・Bepu 1.6・Control 1.4・SweepSetup 1.4・FighterSplit 1.0・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・Snap 0.8・SnapFind 0.7・MayTouch 0.7・ContactRepass 0.7・FighterStanding 0.6

