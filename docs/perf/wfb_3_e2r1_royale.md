## perf royale（2026-12-01 01:23、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 41.1 s。物理 110・判断 78。
チェックサム（計測あり）: 7d7c5714f45cb234 3ddf8e7a503b849e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.50 | 16.06 | 30.33 | 37.39 | 84.68 | 47.5% | 662 / 0 |
| 飛んでいる破片の数（描画の粒） | 642 | 635 | 1764 | 1922 | 1980 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.691 | 10.2% | 2.74 | 2.74 | 15.95 |
| 　Perception | 0.280 | 1.7% | 0.40 | 0.40 | 2.36 |
| 　BotRead | 0.281 | 1.7% | 1.02 | 1.02 | 14.65 |
| 　BotPerceive | 0.046 | 0.3% | 0.08 | 0.08 | 1.69 |
| 　BotRead2 | 0.041 | 0.3% | 0.09 | 0.09 | 2.66 |
| 　BotChoose | 0.017 | 0.1% | 0.55 | 0.55 | 12.68 |
| 　BotExecute | 0.017 | 0.1% | 0.07 | 0.07 | 1.20 |
| 　DriveFighter | 1.014 | 6.1% | 1.17 | 1.17 | 6.83 |
| 　ApplyControl | 0.958 | 5.8% | 1.08 | 1.08 | 4.39 |
| 　FighterStamina | 0.160 | 1.0% | 0.17 | 0.17 | 1.03 |
| 　FighterStanding | 0.639 | 3.9% | 0.71 | 0.71 | 3.94 |
| 　FighterDown | 0.040 | 0.2% | 0.07 | 0.07 | 3.49 |
| 　ControlTail | 0.060 | 0.4% | 0.07 | 0.07 | 4.03 |
| PreBepu | 0.057 | 0.3% | 0.07 | 0.07 | 0.31 |
| 　Remember | 0.031 | 0.2% | 0.04 | 0.04 | 0.25 |
| Bepu | 1.555 | 9.4% | 2.41 | 2.41 | 16.21 |
| CanvasImpacts | 0.025 | 0.2% | 0.04 | 0.04 | 0.54 |
| FistHits | 0.014 | 0.1% | 0.02 | 0.02 | 0.66 |
| Weapons | 12.370 | 75.0% | 39.70 | 39.70 | 77.90 |
| 　MayTouch | 0.636 | 3.9% | 0.70 | 0.70 | 1.68 |
| 　SweepSetup | 0.530 | 3.2% | 0.77 | 0.77 | 8.96 |
| 　SetupRelative | 0.136 | 0.8% | 0.17 | 0.17 | 0.43 |
| 　SetupFar | 0.103 | 0.6% | 0.15 | 0.15 | 0.34 |
| 　SweepRun | 9.117 | 55.2% | 33.30 | 33.30 | 74.67 |
| 　RunCut | 9.020 | 54.7% | 32.82 | 32.82 | 71.27 |
| 　RunSeparate | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.063 | 0.4% | 0.29 | 0.29 | 1.96 |
| 　Snap | 0.184 | 1.1% | 0.48 | 0.48 | 20.40 |
| 　SnapStiffness | 0.043 | 0.3% | 0.13 | 0.13 | 20.32 |
| 　SnapFind | 0.135 | 0.8% | 0.34 | 0.34 | 1.19 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 0.93 |
| 　Bend | 0.028 | 0.2% | 0.11 | 0.11 | 0.98 |
| 　Cut | 0.105 | 0.6% | 2.14 | 2.14 | 26.71 |
| 　Debris | 0.011 | 0.1% | 0.15 | 0.15 | 2.89 |
| 　WeaponClash | 3.192 | 19.3% | 5.08 | 5.08 | 22.67 |
| 　ClashAfter | 0.007 | 0.0% | 0.09 | 0.09 | 2.93 |
| 　ClashPush | 1.145 | 6.9% | 1.37 | 1.37 | 3.18 |
| 　ContactSelf | 1.820 | 11.0% | 16.48 | 16.48 | 63.12 |
| 　ContactOther | 5.600 | 33.9% | 13.86 | 13.86 | 25.87 |
| 　ContactRepass | 0.193 | 1.2% | 0.44 | 0.44 | 2.66 |
| 　ContactClash | 1.874 | 11.4% | 3.44 | 3.44 | 22.24 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.40 |
| Kicks | 0.562 | 3.4% | 0.69 | 0.69 | 9.07 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.04 |
| FighterSplit | 0.115 | 0.7% | 0.75 | 0.75 | 7.28 |
| After | 0.016 | 0.1% | 0.05 | 0.05 | 0.54 |
| PostStep | 0.080 | 0.5% | 0.15 | 0.15 | 0.50 |
| 　PostDebris | 0.069 | 0.4% | 0.11 | 0.11 | 0.38 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.26 |
| 　KernelPrepare | 6.009 | 36.4% | 12.50 | 12.50 | 22.79 |
| 　KernelPose | 0.012 | 0.1% | 0.03 | 0.03 | 0.10 |
| 　KernelBlow | 2.972 | 18.0% | 20.23 | 20.23 | 59.70 |
| 　FinishReplay | 0.013 | 0.1% | 0.16 | 0.16 | 6.84 |
| 　KernelPrepareMiss | 4.999 | 30.3% | 9.75 | 9.75 | 20.46 |
| 　KernelBlowMiss | 0.503 | 3.0% | 1.18 | 1.18 | 5.92 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 7.3 / 9.5 | 4.1 / 9.8 | 11% | 1.820 / 16.48 | 48% |
| 相手の体（最初の掃き） | 270.0 / 253.7 | 36.3 / 62.4 | 68% | 5.600 / 13.86 | 41% |
| 掃き直し（2 回目以降） | 8.2 / 16.0 | 2.5 / 5.3 | 6% | 0.193 / 0.44 | 1% |
| 武器どうし | 299.4 / 250.8 | 11.0 / 14.5 | 16% | 1.874 / 3.44 | 10% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 58 / 96、Candidates 77489 / 166913、ScanSamples 460 / 1050、ChunksTested 839 / 2065、BridgeCells 0 / 0、FilledRebuildCells 1349 / 6162、BeamRebuildCells 567 / 735、DistanceRebuildCells 634 / 376、ChunksCleared 995 / 2631、NearSweepsSelf 4 / 10、NearSweepsOther 36 / 62、NearSweepsRepass 2 / 5、NearSweepsClash 11 / 15、CallsSelf 7 / 10、CallsOther 270 / 254、CallsRepass 8 / 16、CallsClash 299 / 251

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.48 s: **84.7**（破片 1、GC0 0）: Weapons 77.9・SweepRun 74.7・RunCut 71.3・ContactSelf 63.1・KernelBlow 59.7・ContactOther 11.8・KernelPrepare 11.5・KernelPrepareMiss 9.3・FinishReplay 2.9・FighterSplit 2.7・Control 2.3・Bepu 1.5・DriveFighter 1.3・KernelBlowMiss 1.2・ApplyControl 1.2・WeaponClash 1.0・FighterStanding 0.9・BotRead 0.6・MayTouch 0.6・ContactClash 0.5・RunMass 0.5・Cut 0.4・Snap 0.4・ClashPush 0.3
- 種 1 の 6.50 s: **76.9**（破片 1、GC0 0）: Weapons 68.5・SweepRun 65.2・RunCut 64.6・ContactSelf 54.4・KernelBlow 53.4・KernelPrepare 11.2・ContactOther 11.1・KernelPrepareMiss 8.8・FighterSplit 4.3・Control 2.3・Bepu 1.5・DriveFighter 1.4・ApplyControl 1.3・WeaponClash 1.0・KernelBlowMiss 1.0・FighterStanding 0.9・MayTouch 0.7・BotRead 0.6・ContactClash 0.5・RunMass 0.4・Snap 0.4・ClashPush 0.4・Cut 0.4・Perception 0.3
- 種 1 の 4.28 s: **67.8**（破片 1、GC0 0）: Weapons 61.1・SweepRun 28.5・RunCut 27.7・Cut 26.7・ContactOther 21.3・KernelPrepare 16.9・KernelPrepareMiss 11.3・KernelBlow 10.7・WeaponClash 10.4・ContactClash 9.3・Bepu 2.8・Control 2.8・DriveFighter 2.0・SweepSetup 1.7・ApplyControl 1.4・KernelBlowMiss 1.4・FighterStanding 1.0・ContactRepass 0.9・Snap 0.8・ClashPush 0.8・RunMass 0.8・MayTouch 0.7・BotRead 0.4・SnapFind 0.4・FighterSplit 0.4・SnapStiffness 0.4・Bend 0.4
- 種 1 の 6.47 s: **60.9**（破片 1、GC0 0）: Weapons 56.4・SweepRun 52.9・RunCut 52.5・ContactSelf 41.2・KernelBlow 40.0・KernelPrepare 12.4・ContactOther 11.7・KernelPrepareMiss 10.9・Control 2.5・KernelBlowMiss 2.1・Bepu 1.4・DriveFighter 1.4・WeaponClash 1.3・ApplyControl 1.3・FighterStanding 1.0・MayTouch 0.7・ContactClash 0.7・BotRead 0.6・ClashPush 0.5・Perception 0.4・FighterSplit 0.3・SweepSetup 0.3
- 種 1 の 6.45 s: **51.8**（破片 1、GC0 0）: Weapons 47.3・SweepRun 43.9・RunCut 43.1・ContactSelf 33.3・KernelBlow 31.1・KernelPrepare 12.0・ContactOther 10.8・KernelPrepareMiss 10.3・Control 2.4・Bepu 1.4・DriveFighter 1.3・WeaponClash 1.3・ApplyControl 1.2・KernelBlowMiss 1.0・FighterStanding 0.9・RunMass 0.7・MayTouch 0.6・ContactClash 0.6・Perception 0.6・BotRead 0.5・ClashPush 0.5・Cut 0.4・Snap 0.4・FighterSplit 0.3
- 種 1 の 13.42 s: **47.6**（破片 2、GC0 1）: Weapons 43.2・SweepRun 36.6・RunCut 36.4・KernelBlow 24.5・ContactSelf 22.9・KernelPrepare 11.7・ContactOther 10.9・KernelPrepareMiss 9.2・WeaponClash 7.1・ContactClash 4.3・ClashPush 2.6・Bepu 2.0・Control 1.7・KernelBlowMiss 1.1・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.8・FighterStanding 0.5・Perception 0.4・Cut 0.4・FighterSplit 0.3
- 種 1 の 5.72 s: **46.5**（破片 1、GC0 1）: Weapons 41.9・SweepRun 38.2・RunCut 37.6・ContactSelf 35.0・KernelBlow 33.8・ContactOther 4.2・KernelPrepare 3.7・KernelPrepareMiss 2.7・Control 2.1・Bepu 1.4・DriveFighter 0.9・ApplyControl 0.9・KernelBlowMiss 0.9・Snap 0.8・SnapFind 0.7・FighterStanding 0.6・MayTouch 0.6・ContactRepass 0.6・BotRead 0.6・WeaponClash 0.5・RunMass 0.5・ControlTail 0.4・Kicks 0.4・SweepSetup 0.3・FighterSplit 0.3
- 種 1 の 13.23 s: **45.2**（破片 2、GC0 1）: Weapons 41.0・SweepRun 35.6・RunCut 35.2・KernelBlow 26.3・ContactSelf 25.5・ContactOther 9.2・KernelPrepare 8.9・KernelPrepareMiss 6.6・WeaponClash 4.0・ClashPush 2.2・Bepu 1.9・KernelBlowMiss 1.7・ContactClash 1.7・Control 1.6・DriveFighter 1.1・ApplyControl 1.0・MayTouch 0.7・ContactRepass 0.6・SweepSetup 0.6・FighterStanding 0.5・FighterSplit 0.4・RunMass 0.3・Snap 0.3
- 種 1 の 4.15 s: **45.2**（破片 0、GC0 1）: Weapons 40.1・SweepRun 22.1・RunCut 21.8・ContactOther 18.4・Cut 13.0・KernelPrepare 12.7・KernelBlow 9.0・KernelPrepareMiss 7.5・WeaponClash 6.2・ContactClash 5.2・Control 1.9・Bepu 1.8・Bend 1.0・DriveFighter 0.9・ApplyControl 0.9・ContactRepass 0.9・ClashPush 0.8・Snap 0.7・MayTouch 0.6・FighterStanding 0.6・SweepSetup 0.6・SnapFind 0.6・After 0.5・KernelBlowMiss 0.5・BotRead 0.4・PostStep 0.4・PostWounds 0.3
- 種 1 の 13.38 s: **43.5**（破片 2、GC0 1）: Weapons 38.5・SweepRun 31.3・RunCut 31.0・KernelBlow 19.1・ContactSelf 17.4・KernelPrepare 11.8・ContactOther 11.1・KernelPrepareMiss 9.4・WeaponClash 7.3・ContactClash 4.3・ClashPush 2.8・Control 2.3・Bepu 2.0・DriveFighter 1.5・ApplyControl 1.4・SweepSetup 1.1・KernelBlowMiss 1.1・MayTouch 0.8・Perception 0.6・FighterStanding 0.6・Snap 0.4・FighterDown 0.4・SnapFind 0.3・Cut 0.3

