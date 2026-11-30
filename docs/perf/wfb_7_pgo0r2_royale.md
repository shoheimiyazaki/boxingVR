## perf royale（2026-12-01 08:52、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 36.3 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.51 | 13.59 | 27.57 | 37.30 | 46.06 | 32.6% | 686 / 9 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.683 | 11.6% | 2.00 | 2.00 | 13.59 |
| 　Perception | 0.240 | 1.7% | 0.31 | 0.31 | 1.90 |
| 　BotRead | 0.313 | 2.2% | 0.45 | 0.45 | 12.18 |
| 　BotPerceive | 0.070 | 0.5% | 0.09 | 0.09 | 0.96 |
| 　BotRead2 | 0.041 | 0.3% | 0.08 | 0.08 | 2.23 |
| 　BotChoose | 0.015 | 0.1% | 0.02 | 0.02 | 11.06 |
| 　BotExecute | 0.011 | 0.1% | 0.02 | 0.02 | 0.84 |
| 　DriveFighter | 0.987 | 6.8% | 1.04 | 1.04 | 7.93 |
| 　ApplyControl | 0.948 | 6.5% | 0.99 | 0.99 | 7.90 |
| 　FighterStamina | 0.154 | 1.1% | 0.16 | 0.16 | 0.67 |
| 　FighterStanding | 0.629 | 4.3% | 0.68 | 0.68 | 7.59 |
| 　FighterDown | 0.047 | 0.3% | 0.01 | 0.01 | 3.13 |
| 　ControlTail | 0.082 | 0.6% | 0.07 | 0.07 | 3.79 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 0.45 |
| 　Remember | 0.026 | 0.2% | 0.03 | 0.03 | 0.33 |
| Bepu | 1.506 | 10.4% | 1.50 | 1.50 | 14.34 |
| CanvasImpacts | 0.024 | 0.2% | 0.03 | 0.03 | 0.45 |
| FistHits | 0.011 | 0.1% | 0.01 | 0.01 | 0.50 |
| Weapons | 10.675 | 73.5% | 35.75 | 35.75 | 41.60 |
| 　MayTouch | 0.608 | 4.2% | 0.66 | 0.66 | 1.10 |
| 　SweepSetup | 0.519 | 3.6% | 0.96 | 0.96 | 9.52 |
| 　SetupRelative | 0.148 | 1.0% | 0.18 | 0.18 | 0.46 |
| 　SetupFar | 0.093 | 0.6% | 0.16 | 0.16 | 0.69 |
| 　SweepRun | 7.372 | 50.8% | 28.88 | 28.88 | 35.60 |
| 　RunCut | 7.276 | 50.1% | 28.54 | 28.54 | 35.08 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.071 | 0.5% | 0.26 | 0.26 | 1.59 |
| 　Snap | 0.202 | 1.4% | 0.94 | 0.94 | 12.48 |
| 　SnapStiffness | 0.047 | 0.3% | 0.20 | 0.20 | 12.00 |
| 　SnapFind | 0.148 | 1.0% | 0.63 | 0.63 | 1.13 |
| 　SnapSplit | 0.003 | 0.0% | 0.08 | 0.08 | 2.58 |
| 　Bend | 0.030 | 0.2% | 0.16 | 0.16 | 0.90 |
| 　Cut | 0.107 | 0.7% | 1.62 | 1.62 | 13.90 |
| 　Debris | 0.012 | 0.1% | 0.16 | 0.16 | 2.86 |
| 　WeaponClash | 2.849 | 19.6% | 11.11 | 11.11 | 19.56 |
| 　ClashAfter | 0.008 | 0.1% | 0.15 | 0.15 | 2.88 |
| 　ClashPush | 0.973 | 6.7% | 1.03 | 1.03 | 3.64 |
| 　ContactSelf | 1.299 | 8.9% | 1.55 | 1.55 | 21.92 |
| 　ContactOther | 4.701 | 32.4% | 19.06 | 19.06 | 28.50 |
| 　ContactRepass | 0.312 | 2.1% | 0.70 | 0.70 | 2.88 |
| 　ContactClash | 1.712 | 11.8% | 9.76 | 9.76 | 19.07 |
| Disconnect | 0.009 | 0.1% | 0.11 | 0.11 | 0.41 |
| Kicks | 0.323 | 2.2% | 0.10 | 0.10 | 5.58 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.119 | 0.8% | 1.24 | 1.24 | 16.19 |
| After | 0.016 | 0.1% | 0.04 | 0.04 | 0.32 |
| PostStep | 0.085 | 0.6% | 0.22 | 0.22 | 0.63 |
| 　PostDebris | 0.071 | 0.5% | 0.17 | 0.17 | 0.62 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.44 |
| 　PostSwings | 0.004 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.27 |
| 　KernelPrepare | 4.554 | 31.4% | 16.23 | 16.23 | 22.26 |
| 　KernelPose | 0.014 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　KernelBlow | 2.685 | 18.5% | 12.22 | 12.22 | 21.03 |
| 　FinishReplay | 0.005 | 0.0% | 0.04 | 0.04 | 0.22 |
| 　KernelPrepareMiss | 3.698 | 25.5% | 10.98 | 10.98 | 14.94 |
| 　KernelBlowMiss | 0.545 | 3.8% | 1.26 | 1.26 | 7.21 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.5 | 4.0 / 2.1 | 2% | 1.299 / 1.55 | 5% |
| 相手の体（最初の掃き） | 271.0 / 236.6 | 33.8 / 74.0 | 66% | 4.701 / 19.06 | 61% |
| 掃き直し（2 回目以降） | 9.2 / 19.0 | 3.9 / 7.1 | 6% | 0.312 / 0.70 | 2% |
| 武器どうし | 304.5 / 220.9 | 11.0 / 28.6 | 26% | 1.712 / 9.76 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 113、Candidates 64752 / 227991、ScanSamples 536 / 864、ChunksTested 884 / 2199、BridgeCells 0 / 0、FilledRebuildCells 2896 / 12466、BeamRebuildCells 906 / 791、DistanceRebuildCells 1001 / 2432、ChunksCleared 970 / 1682、NearSweepsSelf 4 / 2、NearSweepsOther 34 / 74、NearSweepsRepass 4 / 7、NearSweepsClash 11 / 29、CallsSelf 4 / 4、CallsOther 271 / 237、CallsRepass 9 / 19、CallsClash 304 / 221

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.42 s: **46.1**（破片 0、GC0 1）: Weapons 41.6・SweepRun 34.6・RunCut 34.3・ContactOther 28.3・KernelPrepare 19.3・KernelBlow 14.9・KernelPrepareMiss 14.1・WeaponClash 8.7・ContactClash 7.5・Control 2.1・ContactRepass 1.6・KernelBlowMiss 1.6・Bepu 1.6・SweepSetup 1.4・DriveFighter 1.1・ApplyControl 1.1・Snap 1.1・ClashPush 0.9・SnapFind 0.8・Cut 0.8・FighterStanding 0.8・MayTouch 0.7・BotRead 0.4・Bend 0.4・Perception 0.3
- 種 1 の 4.30 s: **46.1**（破片 0、GC0 0）: Weapons 41.6・SweepRun 35.6・RunCut 35.1・ContactOther 28.5・KernelPrepare 22.3・KernelPrepareMiss 14.9・KernelBlow 12.7・WeaponClash 9.9・ContactClash 8.8・Control 2.0・Bepu 1.5・Snap 1.4・SnapFind 1.1・ContactRepass 1.1・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・ClashPush 0.9・FighterStanding 0.7・MayTouch 0.7・KernelBlowMiss 0.6・BotRead 0.4・FighterSplit 0.4・RunMass 0.4
- 種 1 の 6.95 s: **43.8**（破片 1、GC0 0）: Weapons 22.4・SweepRun 18.5・RunCut 18.3・FighterSplit 16.2・ContactOther 12.3・KernelPrepare 10.3・KernelPrepareMiss 8.1・KernelBlow 8.0・WeaponClash 6.0・ContactClash 5.1・Control 2.5・Bepu 2.0・DriveFighter 1.7・KernelBlowMiss 1.5・ContactSelf 1.3・ApplyControl 1.3・FighterStanding 1.0・ContactRepass 0.9・MayTouch 0.7・ClashPush 0.7・SweepSetup 0.6・Snap 0.4・SnapFind 0.4・Kicks 0.4
- 種 1 の 4.55 s: **43.6**（破片 0、GC0 0）: Weapons 39.5・SweepRun 33.3・RunCut 33.2・KernelPrepare 19.3・WeaponClash 18.9・ContactOther 17.9・ContactClash 17.4・KernelBlow 13.8・KernelPrepareMiss 11.4・Control 2.1・Bepu 1.5・KernelBlowMiss 1.4・ClashPush 1.2・Snap 1.1・DriveFighter 1.1・ApplyControl 1.1・SweepSetup 1.1・SnapFind 0.9・FighterStanding 0.7・MayTouch 0.7・ContactSelf 0.5・BotRead 0.4・Perception 0.3
- 種 1 の 4.52 s: **43.6**（破片 0、GC0 0）: Weapons 39.9・SweepRun 34.8・RunCut 34.6・ContactOther 19.6・KernelPrepare 18.9・WeaponClash 18.4・ContactClash 17.2・KernelBlow 15.6・KernelPrepareMiss 12.1・Control 1.8・Bepu 1.4・KernelBlowMiss 1.1・Snap 1.0・ClashPush 1.0・DriveFighter 1.0・ApplyControl 0.9・SweepSetup 0.9・SnapFind 0.9・FighterStanding 0.6・MayTouch 0.6・BotRead 0.4
- 種 1 の 4.25 s: **43.6**（破片 0、GC0 1）: Weapons 39.2・SweepRun 22.3・RunCut 22.1・ContactOther 17.4・KernelPrepare 14.4・Cut 12.1・KernelPrepareMiss 10.5・WeaponClash 7.9・KernelBlow 7.7・ContactClash 6.8・Control 1.7・Bepu 1.5・KernelBlowMiss 1.4・SweepSetup 1.3・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・Snap 0.7・FighterStanding 0.6・PostStep 0.6・MayTouch 0.5・SnapFind 0.5・PostWounds 0.4・ContactRepass 0.4・BotRead 0.4
- 種 1 の 4.48 s: **43.4**（破片 0、GC0 0）: Weapons 39.7・SweepRun 34.2・RunCut 33.0・ContactOther 21.7・KernelPrepare 19.1・WeaponClash 15.3・ContactClash 14.0・KernelBlow 13.8・KernelPrepareMiss 13.0・Control 1.7・Bepu 1.4・KernelBlowMiss 1.3・RunMass 1.1・ClashPush 1.0・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・Snap 0.8・MayTouch 0.6・FighterStanding 0.6・SnapFind 0.6・ContactRepass 0.6・Cut 0.4・BotRead 0.4
- 種 1 の 4.47 s: **41.9**（破片 0、GC0 0）: Weapons 38.1・SweepRun 29.8・RunCut 29.6・ContactOther 19.9・KernelPrepare 18.0・WeaponClash 15.6・ContactClash 14.3・KernelPrepareMiss 12.6・KernelBlow 11.6・Snap 3.5・SnapSplit 1.9・Control 1.8・SweepSetup 1.4・Bepu 1.4・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.9・SnapStiffness 0.9・ContactRepass 0.8・FighterStanding 0.6・MayTouch 0.6・SnapFind 0.6・BotRead 0.4・ClashAfter 0.3
- 種 2 の 7.45 s: **41.9**（破片 0、GC0 0）: Weapons 37.0・SweepRun 31.1・RunCut 30.2・ContactOther 24.2・KernelBlow 15.3・KernelPrepare 14.8・KernelPrepareMiss 10.7・WeaponClash 8.5・ContactClash 6.3・Control 2.8・ContactSelf 2.1・KernelBlowMiss 2.1・ClashPush 2.1・Bepu 1.5・DriveFighter 1.3・ApplyControl 1.3・RunMass 0.8・Perception 0.7・FighterStanding 0.7・Snap 0.7・SweepSetup 0.7・MayTouch 0.6・Cut 0.6・SnapFind 0.6・BotRead 0.4
- 種 1 の 4.50 s: **41.8**（破片 0、GC0 1）: Weapons 38.2・SweepRun 33.0・RunCut 32.9・ContactOther 21.0・KernelPrepare 18.6・WeaponClash 14.6・KernelBlow 14.2・ContactClash 13.4・KernelPrepareMiss 12.0・Control 1.8・Bepu 1.4・KernelBlowMiss 1.3・SweepSetup 1.1・ClashPush 1.0・DriveFighter 1.0・ApplyControl 0.9・Snap 0.8・ContactRepass 0.7・SnapFind 0.6・FighterStanding 0.6・MayTouch 0.6・BotRead 0.4

