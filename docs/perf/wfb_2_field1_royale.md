## perf royale（2026-12-01 09:39、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 44.2 s。物理 111・判断 78。
チェックサム（計測あり）: d6520d0878a95789 c64da1f9f8673678
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 17.98 | 16.48 | 35.09 | 41.93 | 64.19 | 49.1% | 698 / 9 |
| 飛んでいる破片の数（描画の粒） | 1020 | 948 | 2403 | 2689 | 2762 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.716 | 9.5% | 1.82 | 1.82 | 8.90 |
| 　Perception | 0.249 | 1.4% | 0.27 | 0.27 | 1.38 |
| 　BotRead | 0.354 | 2.0% | 0.37 | 0.37 | 6.85 |
| 　BotPerceive | 0.100 | 0.6% | 0.14 | 0.14 | 1.53 |
| 　BotRead2 | 0.045 | 0.2% | 0.05 | 0.05 | 2.19 |
| 　BotChoose | 0.016 | 0.1% | 0.01 | 0.01 | 5.92 |
| 　BotExecute | 0.013 | 0.1% | 0.01 | 0.01 | 0.70 |
| 　DriveFighter | 0.994 | 5.5% | 1.04 | 1.04 | 4.80 |
| 　ApplyControl | 0.951 | 5.3% | 0.98 | 0.98 | 4.72 |
| 　FighterStamina | 0.152 | 0.8% | 0.16 | 0.16 | 2.03 |
| 　FighterStanding | 0.642 | 3.6% | 0.64 | 0.64 | 2.04 |
| 　FighterDown | 0.038 | 0.2% | 0.05 | 0.05 | 3.47 |
| 　ControlTail | 0.062 | 0.3% | 0.05 | 0.05 | 3.38 |
| PreBepu | 0.057 | 0.3% | 0.06 | 0.06 | 0.60 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.30 |
| Bepu | 1.459 | 8.1% | 1.78 | 1.78 | 14.01 |
| CanvasImpacts | 0.023 | 0.1% | 0.03 | 0.03 | 0.48 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.51 |
| Weapons | 14.214 | 79.1% | 40.59 | 40.59 | 59.58 |
| 　MayTouch | 0.594 | 3.3% | 0.65 | 0.65 | 0.96 |
| 　SweepSetup | 0.570 | 3.2% | 1.50 | 1.50 | 8.12 |
| 　SetupRelative | 0.159 | 0.9% | 0.24 | 0.24 | 0.42 |
| 　SetupFar | 0.102 | 0.6% | 0.18 | 0.18 | 0.28 |
| 　SweepRun | 10.730 | 59.7% | 33.36 | 33.36 | 46.97 |
| 　RunCut | 10.606 | 59.0% | 32.88 | 32.88 | 46.43 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.094 | 0.5% | 0.42 | 0.42 | 1.52 |
| 　Snap | 0.231 | 1.3% | 0.87 | 0.87 | 5.04 |
| 　SnapStiffness | 0.044 | 0.2% | 0.18 | 0.18 | 4.98 |
| 　SnapFind | 0.180 | 1.0% | 0.53 | 0.53 | 0.87 |
| 　SnapSplit | 0.003 | 0.0% | 0.15 | 0.15 | 2.07 |
| 　Bend | 0.030 | 0.2% | 0.09 | 0.09 | 0.77 |
| 　Cut | 0.102 | 0.6% | 0.97 | 0.97 | 19.37 |
| 　Debris | 0.014 | 0.1% | 0.06 | 0.06 | 2.71 |
| 　WeaponClash | 3.625 | 20.2% | 12.78 | 12.78 | 33.57 |
| 　ClashAfter | 0.010 | 0.1% | 0.09 | 0.09 | 2.72 |
| 　ClashPush | 0.993 | 5.5% | 1.84 | 1.84 | 3.41 |
| 　ContactSelf | 1.097 | 6.1% | 1.70 | 1.70 | 13.27 |
| 　ContactOther | 7.449 | 41.4% | 22.04 | 22.04 | 30.87 |
| 　ContactRepass | 0.537 | 3.0% | 1.43 | 1.43 | 6.01 |
| 　ContactClash | 2.471 | 13.7% | 10.70 | 10.70 | 29.64 |
| Disconnect | 0.012 | 0.1% | 0.05 | 0.05 | 0.57 |
| Kicks | 0.206 | 1.1% | 0.20 | 0.20 | 4.36 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.34 |
| FighterSplit | 0.135 | 0.7% | 0.32 | 0.32 | 11.54 |
| After | 0.017 | 0.1% | 0.02 | 0.02 | 0.38 |
| PostStep | 0.118 | 0.7% | 0.17 | 0.17 | 0.62 |
| 　PostDebris | 0.103 | 0.6% | 0.15 | 0.15 | 0.60 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.008 | 0.0% | 0.01 | 0.01 | 0.23 |
| 　KernelPrepare | 7.175 | 39.9% | 20.44 | 20.44 | 26.80 |
| 　KernelPose | 0.010 | 0.1% | 0.03 | 0.03 | 0.17 |
| 　KernelBlow | 3.395 | 18.9% | 12.35 | 12.35 | 32.43 |
| 　FinishReplay | 0.009 | 0.0% | 0.02 | 0.02 | 4.71 |
| 　KernelPrepareMiss | 5.949 | 33.1% | 15.22 | 15.22 | 24.52 |
| 　KernelBlowMiss | 0.492 | 2.7% | 1.49 | 1.49 | 5.93 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 5.2 | 3.3 / 5.2 | 4% | 1.097 / 1.70 | 5% |
| 相手の体（最初の掃き） | 254.4 / 243.5 | 39.4 / 83.2 | 61% | 7.449 / 22.04 | 61% |
| 掃き直し（2 回目以降） | 11.0 / 22.2 | 4.9 / 11.7 | 9% | 0.537 / 1.43 | 4% |
| 武器どうし | 272.0 / 230.2 | 12.8 / 36.6 | 27% | 2.471 / 10.70 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 62 / 138、Candidates 139352 / 409453、ScanSamples 300 / 1008、ChunksTested 614 / 1742、BridgeCells 0 / 0、FilledRebuildCells 2308 / 75763、BeamRebuildCells 713 / 11142、DistanceRebuildCells 770 / 7692、ChunksCleared 588 / 1233、NearSweepsSelf 3 / 5、NearSweepsOther 39 / 83、NearSweepsRepass 5 / 12、NearSweepsClash 13 / 37、CallsSelf 4 / 5、CallsOther 254 / 243、CallsRepass 11 / 22、CallsClash 272 / 230

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 11.25 s: **64.2**（破片 1、GC0 0）: Weapons 59.6・SweepRun 47.0・RunCut 46.4・WeaponClash 33.6・KernelBlow 32.4・ContactClash 29.6・ContactOther 17.3・KernelPrepare 13.7・KernelPrepareMiss 9.4・ContactSelf 6.0・KernelBlowMiss 5.9・Snap 3.8・ClashPush 3.2・SweepSetup 2.4・Control 2.3・SnapSplit 2.1・DriveFighter 1.6・Bepu 1.6・ApplyControl 1.1・SnapStiffness 0.9・SnapFind 0.8・FighterStanding 0.8・ContactRepass 0.7・MayTouch 0.7・ClashAfter 0.5・RunMass 0.4・BotRead 0.3
- 種 2 の 11.27 s: **50.5**（破片 1、GC0 1）: Weapons 46.1・SweepRun 28.0・RunCut 27.8・WeaponClash 26.8・ContactClash 22.3・KernelBlow 16.1・ContactOther 14.0・KernelPrepare 11.5・KernelPrepareMiss 8.1・SweepSetup 8.1・KernelBlowMiss 3.7・ClashPush 3.4・Snap 3.0・ContactSelf 2.0・Control 2.0・Bepu 1.7・SnapSplit 1.5・DriveFighter 1.3・ApplyControl 1.2・ContactRepass 1.1・ClashAfter 0.9・SnapStiffness 0.9・FighterStanding 0.8・MayTouch 0.7・SnapFind 0.7・SetupRelative 0.3・BotRead 0.3
- 種 2 の 9.75 s: **48.1**（破片 0、GC0 1）: Weapons 43.8・SweepRun 35.5・RunCut 34.4・ContactOther 24.6・KernelPrepare 23.8・KernelPrepareMiss 19.8・WeaponClash 14.9・ContactClash 12.4・KernelBlow 10.5・SweepSetup 2.7・ClashPush 2.3・ContactRepass 2.3・Control 1.6・Bepu 1.5・KernelBlowMiss 1.4・RunMass 1.1・DriveFighter 1.0・ApplyControl 0.9・Snap 0.9・SnapFind 0.7・FighterSplit 0.6・FighterStanding 0.6・MayTouch 0.6・Disconnect 0.3・SetupRelative 0.3・Cut 0.3
- 種 2 の 14.10 s: **46.8**（破片 2、GC0 1）: Weapons 42.5・SweepRun 33.9・RunCut 32.3・ContactOther 19.5・KernelPrepare 19.3・WeaponClash 18.3・ContactClash 16.8・KernelBlow 13.0・KernelPrepareMiss 10.3・SweepSetup 3.9・ContactSelf 2.8・Bepu 2.0・Control 1.7・RunMass 1.5・ClashPush 1.2・DriveFighter 1.1・ApplyControl 1.0・Snap 1.0・MayTouch 0.7・KernelBlowMiss 0.6・SnapFind 0.5・FighterStanding 0.5・SnapStiffness 0.4
- 種 1 の 4.42 s: **46.1**（破片 0、GC0 0）: Weapons 41.9・SweepRun 25.7・RunCut 25.6・KernelPrepare 18.5・ContactOther 16.5・KernelPrepareMiss 15.2・Cut 12.1・WeaponClash 9.6・ContactClash 8.4・KernelBlow 7.0・ContactRepass 2.1・Control 1.8・Bepu 1.5・KernelBlowMiss 1.1・DriveFighter 1.0・ApplyControl 1.0・ClashPush 1.0・FighterStanding 0.7・SweepSetup 0.7・MayTouch 0.6・BotRead 0.5・PostStep 0.4・PostWounds 0.3
- 種 2 の 14.17 s: **45.7**（破片 2、GC0 0）: Weapons 41.1・SweepRun 35.9・RunCut 35.2・ContactOther 25.2・KernelPrepare 19.1・KernelBlow 16.1・WeaponClash 11.1・ContactClash 9.5・KernelPrepareMiss 9.3・ContactSelf 2.8・Control 2.2・Bepu 1.7・ClashPush 1.3・KernelBlowMiss 1.2・DriveFighter 1.1・SweepSetup 1.0・ApplyControl 1.0・BotRead 0.7・RunMass 0.7・MayTouch 0.7・BotPerceive 0.6・FighterStanding 0.5・Snap 0.3・FighterSplit 0.3・Perception 0.3
- 種 2 の 7.27 s: **45.3**（破片 0、GC0 0）: Weapons 41.1・SweepRun 36.6・RunCut 36.1・ContactOther 30.9・KernelPrepare 22.0・KernelPrepareMiss 16.0・KernelBlow 14.0・WeaponClash 5.9・ContactClash 4.7・Control 1.8・ContactRepass 1.6・Bepu 1.5・ClashPush 1.1・ContactSelf 1.0・KernelBlowMiss 1.0・DriveFighter 1.0・ApplyControl 0.9・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・FighterSplit 0.6・MayTouch 0.6・SweepSetup 0.5・RunMass 0.5・BotRead 0.5
- 種 2 の 15.85 s: **45.1**（破片 2、GC0 0）: Weapons 40.5・SweepRun 34.7・RunCut 34.6・KernelPrepare 26.2・ContactOther 22.0・KernelPrepareMiss 21.4・WeaponClash 10.8・ContactClash 8.8・KernelBlow 8.2・ContactRepass 2.7・ContactSelf 2.7・KernelBlowMiss 2.4・Control 2.2・Bepu 1.9・ClashPush 1.8・DriveFighter 1.1・ApplyControl 1.0・SweepSetup 1.0・MayTouch 0.7・Perception 0.6・FighterStanding 0.5・BotRead 0.4
- 種 2 の 7.23 s: **45.1**（破片 0、GC0 1）: Weapons 41.3・SweepRun 36.4・RunCut 35.8・ContactOther 29.2・KernelPrepare 22.5・KernelPrepareMiss 16.7・KernelBlow 13.3・WeaponClash 6.6・ContactClash 5.3・ContactRepass 2.1・ContactSelf 1.6・Control 1.6・Bepu 1.4・ClashPush 1.2・DriveFighter 0.9・ApplyControl 0.9・SweepSetup 0.8・KernelBlowMiss 0.8・Snap 0.7・FighterStanding 0.6・MayTouch 0.6・SnapFind 0.6・FighterSplit 0.5・RunMass 0.5
- 種 1 の 4.12 s: **44.6**（破片 0、GC0 0）: Weapons 41.0・SweepRun 31.4・RunCut 31.0・ContactOther 21.7・KernelPrepare 21.1・KernelPrepareMiss 16.2・WeaponClash 11.4・ContactClash 10.4・KernelBlow 9.8・Cut 5.9・Control 1.7・Bepu 1.3・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・FighterStanding 0.6・MayTouch 0.6・SweepSetup 0.6・Snap 0.5・BotRead 0.4・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.4・SnapFind 0.4

