## perf royale（2026-12-01 09:41、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 44.6 s。物理 111・判断 78。
チェックサム（計測あり）: d6520d0878a95789 c64da1f9f8673678
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 17.96 | 16.48 | 35.21 | 41.64 | 64.94 | 49.2% | 702 / 8 |
| 飛んでいる破片の数（描画の粒） | 1020 | 948 | 2403 | 2689 | 2762 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.715 | 9.6% | 1.84 | 1.84 | 9.24 |
| 　Perception | 0.247 | 1.4% | 0.27 | 0.27 | 1.03 |
| 　BotRead | 0.353 | 2.0% | 0.38 | 0.38 | 6.71 |
| 　BotPerceive | 0.098 | 0.5% | 0.15 | 0.15 | 1.20 |
| 　BotRead2 | 0.045 | 0.3% | 0.05 | 0.05 | 2.41 |
| 　BotChoose | 0.017 | 0.1% | 0.01 | 0.01 | 5.77 |
| 　BotExecute | 0.013 | 0.1% | 0.01 | 0.01 | 0.70 |
| 　DriveFighter | 0.992 | 5.5% | 1.04 | 1.04 | 4.52 |
| 　ApplyControl | 0.948 | 5.3% | 0.98 | 0.98 | 4.44 |
| 　FighterStamina | 0.155 | 0.9% | 0.17 | 0.17 | 1.73 |
| 　FighterStanding | 0.636 | 3.5% | 0.63 | 0.63 | 2.05 |
| 　FighterDown | 0.037 | 0.2% | 0.05 | 0.05 | 3.16 |
| 　ControlTail | 0.065 | 0.4% | 0.04 | 0.04 | 3.32 |
| PreBepu | 0.057 | 0.3% | 0.06 | 0.06 | 0.55 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.11 |
| Bepu | 1.463 | 8.1% | 1.81 | 1.81 | 13.14 |
| CanvasImpacts | 0.024 | 0.1% | 0.03 | 0.03 | 0.47 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.52 |
| Weapons | 14.185 | 79.0% | 41.04 | 41.04 | 60.47 |
| 　MayTouch | 0.596 | 3.3% | 0.66 | 0.66 | 1.03 |
| 　SweepSetup | 0.572 | 3.2% | 1.56 | 1.56 | 8.71 |
| 　SetupRelative | 0.161 | 0.9% | 0.24 | 0.24 | 0.44 |
| 　SetupFar | 0.101 | 0.6% | 0.18 | 0.18 | 0.28 |
| 　SweepRun | 10.738 | 59.8% | 33.65 | 33.65 | 47.95 |
| 　RunCut | 10.614 | 59.1% | 33.16 | 33.16 | 47.41 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.094 | 0.5% | 0.43 | 0.43 | 1.65 |
| 　Snap | 0.233 | 1.3% | 0.86 | 0.86 | 8.11 |
| 　SnapStiffness | 0.045 | 0.3% | 0.19 | 0.19 | 8.00 |
| 　SnapFind | 0.181 | 1.0% | 0.54 | 0.54 | 0.87 |
| 　SnapSplit | 0.002 | 0.0% | 0.11 | 0.11 | 1.94 |
| 　Bend | 0.029 | 0.2% | 0.09 | 0.09 | 0.54 |
| 　Cut | 0.100 | 0.6% | 0.98 | 0.98 | 18.65 |
| 　Debris | 0.014 | 0.1% | 0.06 | 0.06 | 2.59 |
| 　WeaponClash | 3.602 | 20.1% | 13.03 | 13.03 | 33.74 |
| 　ClashAfter | 0.010 | 0.1% | 0.08 | 0.08 | 2.60 |
| 　ClashPush | 0.962 | 5.4% | 1.82 | 1.82 | 3.35 |
| 　ContactSelf | 1.097 | 6.1% | 1.65 | 1.65 | 10.52 |
| 　ContactOther | 7.452 | 41.5% | 22.21 | 22.21 | 31.33 |
| 　ContactRepass | 0.537 | 3.0% | 1.47 | 1.47 | 6.20 |
| 　ContactClash | 2.477 | 13.8% | 10.96 | 10.96 | 29.77 |
| Disconnect | 0.012 | 0.1% | 0.05 | 0.05 | 0.60 |
| Kicks | 0.209 | 1.2% | 0.10 | 0.10 | 4.51 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.47 |
| FighterSplit | 0.136 | 0.8% | 0.36 | 0.36 | 11.71 |
| After | 0.018 | 0.1% | 0.02 | 0.02 | 0.38 |
| PostStep | 0.118 | 0.7% | 0.18 | 0.18 | 0.65 |
| 　PostDebris | 0.103 | 0.6% | 0.15 | 0.15 | 0.62 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.009 | 0.0% | 0.01 | 0.01 | 0.38 |
| 　KernelPrepare | 7.177 | 40.0% | 20.56 | 20.56 | 26.81 |
| 　KernelPose | 0.010 | 0.1% | 0.04 | 0.04 | 0.18 |
| 　KernelBlow | 3.399 | 18.9% | 12.50 | 12.50 | 33.11 |
| 　FinishReplay | 0.008 | 0.0% | 0.02 | 0.02 | 4.72 |
| 　KernelPrepareMiss | 5.952 | 33.1% | 15.43 | 15.43 | 24.53 |
| 　KernelBlowMiss | 0.492 | 2.7% | 1.52 | 1.52 | 6.27 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 5.2 | 3.3 / 4.8 | 3% | 1.097 / 1.65 | 5% |
| 相手の体（最初の掃き） | 254.4 / 243.0 | 39.4 / 84.4 | 61% | 7.452 / 22.21 | 61% |
| 掃き直し（2 回目以降） | 11.0 / 23.8 | 4.9 / 12.0 | 9% | 0.537 / 1.47 | 4% |
| 武器どうし | 272.0 / 228.5 | 12.8 / 36.8 | 27% | 2.477 / 10.96 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 62 / 139、Candidates 139352 / 410525、ScanSamples 300 / 1007、ChunksTested 614 / 1777、BridgeCells 0 / 0、FilledRebuildCells 2308 / 75763、BeamRebuildCells 713 / 11118、DistanceRebuildCells 770 / 7692、ChunksCleared 588 / 1194、NearSweepsSelf 3 / 5、NearSweepsOther 39 / 84、NearSweepsRepass 5 / 12、NearSweepsClash 13 / 37、CallsSelf 4 / 5、CallsOther 254 / 243、CallsRepass 11 / 24、CallsClash 272 / 229

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 11.25 s: **64.9**（破片 1、GC0 0）: Weapons 60.5・SweepRun 47.9・RunCut 47.4・WeaponClash 33.7・KernelBlow 33.1・ContactClash 29.8・ContactOther 18.0・KernelPrepare 14.1・KernelPrepareMiss 9.7・KernelBlowMiss 6.3・ContactSelf 5.9・Snap 3.7・ClashPush 3.3・SweepSetup 2.4・Control 2.1・SnapSplit 1.9・Bepu 1.5・DriveFighter 1.5・ApplyControl 1.1・SnapStiffness 0.9・SnapFind 0.8・FighterStanding 0.8・ContactRepass 0.7・MayTouch 0.7・ClashAfter 0.5・RunMass 0.4
- 種 2 の 11.27 s: **51.3**（破片 1、GC0 1）: Weapons 46.9・SweepRun 29.0・RunCut 28.7・WeaponClash 27.6・ContactClash 23.2・KernelBlow 16.9・ContactOther 14.1・KernelPrepare 11.6・SweepSetup 8.7・KernelPrepareMiss 8.1・KernelBlowMiss 3.8・ClashPush 3.4・Snap 2.4・Control 2.0・ContactSelf 2.0・Bepu 1.7・DriveFighter 1.4・ApplyControl 1.2・ContactRepass 1.2・SnapStiffness 0.9・FighterStanding 0.8・ClashAfter 0.8・SnapSplit 0.8・SnapFind 0.7・MayTouch 0.7・BotRead 0.3・SetupRelative 0.3
- 種 2 の 9.75 s: **49.8**（破片 0、GC0 1）: Weapons 45.1・SweepRun 36.5・RunCut 35.4・ContactOther 24.9・KernelPrepare 23.9・KernelPrepareMiss 19.9・WeaponClash 15.8・ContactClash 13.3・KernelBlow 11.4・SweepSetup 2.8・ClashPush 2.3・ContactRepass 2.3・Bepu 1.9・KernelBlowMiss 1.6・Control 1.6・RunMass 1.1・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.7・FighterSplit 0.7・MayTouch 0.6・FighterStanding 0.6・Disconnect 0.3・Cut 0.3
- 種 2 の 14.10 s: **47.8**（破片 2、GC0 1）: Weapons 43.2・SweepRun 34.5・RunCut 32.8・WeaponClash 19.7・KernelPrepare 19.5・ContactOther 18.8・ContactClash 18.3・KernelBlow 13.2・KernelPrepareMiss 10.4・SweepSetup 4.0・ContactSelf 2.7・Bepu 2.2・Control 1.8・RunMass 1.7・ClashPush 1.2・DriveFighter 1.2・ApplyControl 1.1・Snap 1.0・MayTouch 0.7・KernelBlowMiss 0.7・FighterStanding 0.5・SnapFind 0.5・SnapStiffness 0.4
- 種 2 の 9.82 s: **46.2**（破片 0、GC0 1）: Weapons 41.9・SweepRun 33.1・RunCut 32.4・KernelPrepare 22.6・ContactOther 20.8・KernelPrepareMiss 18.3・WeaponClash 16.5・ContactClash 13.5・KernelBlow 9.6・ClashPush 2.7・SweepSetup 2.0・Control 1.8・Bepu 1.6・ContactRepass 1.6・KernelBlowMiss 1.4・DriveFighter 1.1・ApplyControl 1.0・Snap 0.9・MayTouch 0.8・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・ContactSelf 0.4・Cut 0.4・FighterSplit 0.4・SetupRelative 0.3
- 種 2 の 7.27 s: **45.9**（破片 0、GC0 1）: Weapons 41.7・SweepRun 36.7・RunCut 36.1・ContactOther 31.3・KernelPrepare 22.0・KernelPrepareMiss 16.0・KernelBlow 14.0・WeaponClash 5.9・ContactClash 4.7・Control 1.8・ContactRepass 1.6・Bepu 1.5・ClashPush 1.1・ContactSelf 1.0・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・SweepSetup 0.9・Snap 0.7・SnapFind 0.6・FighterStanding 0.6・FighterSplit 0.6・MayTouch 0.6・RunMass 0.5・BotRead 0.5
- 種 2 の 14.15 s: **45.8**（破片 2、GC0 0）: Weapons 41.0・SweepRun 36.3・RunCut 35.6・ContactOther 24.9・KernelPrepare 20.9・KernelBlow 14.7・KernelPrepareMiss 11.1・WeaponClash 9.7・ContactClash 8.4・ContactSelf 4.2・Control 2.2・Bepu 1.9・DriveFighter 1.2・ClashPush 1.2・ApplyControl 1.1・KernelBlowMiss 1.0・MayTouch 0.7・RunMass 0.6・SweepSetup 0.6・BotRead 0.6・FighterStanding 0.5・FighterSplit 0.4・BotPerceive 0.4・Snap 0.3
- 種 1 の 4.22 s: **45.6**（破片 0、GC0 1）: Weapons 36.6・SweepRun 31.6・RunCut 31.3・ContactOther 21.9・KernelPrepare 17.9・KernelBlow 13.3・KernelPrepareMiss 12.4・WeaponClash 12.2・ContactClash 11.0・Bepu 6.5・Control 1.9・SweepSetup 1.1・DriveFighter 1.1・ApplyControl 1.0・ClashPush 0.9・Snap 0.8・ContactRepass 0.7・FighterStanding 0.7・MayTouch 0.7・KernelBlowMiss 0.5・SnapFind 0.5・BotRead 0.5
- 種 2 の 9.80 s: **45.5**（破片 0、GC0 0）: Weapons 41.4・SweepRun 33.3・RunCut 32.8・ContactOther 23.3・KernelPrepare 22.5・KernelPrepareMiss 18.2・WeaponClash 12.8・KernelBlow 10.2・ContactClash 10.1・ClashPush 2.5・ContactRepass 2.2・Control 1.7・Bepu 1.6・SweepSetup 1.4・KernelBlowMiss 1.2・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.8・Snap 0.8・FighterStanding 0.7・SnapFind 0.7・Cut 0.4・RunMass 0.4・FighterSplit 0.4・ContactSelf 0.3・SetupRelative 0.3
- 種 2 の 7.23 s: **45.5**（破片 0、GC0 1）: Weapons 41.6・SweepRun 36.7・RunCut 36.2・ContactOther 29.3・KernelPrepare 22.7・KernelPrepareMiss 16.8・KernelBlow 13.3・WeaponClash 6.7・ContactClash 5.5・ContactRepass 2.0・Control 1.6・ContactSelf 1.6・Bepu 1.5・ClashPush 1.1・DriveFighter 0.9・ApplyControl 0.9・KernelBlowMiss 0.8・SweepSetup 0.8・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・FighterSplit 0.6・RunMass 0.4

