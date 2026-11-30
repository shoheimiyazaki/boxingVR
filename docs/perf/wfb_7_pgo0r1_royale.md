## perf royale（2026-12-01 08:50、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 36.3 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.48 | 13.53 | 27.70 | 37.04 | 44.77 | 32.3% | 683 / 8 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.670 | 11.5% | 1.96 | 1.96 | 13.48 |
| 　Perception | 0.238 | 1.6% | 0.31 | 0.31 | 0.85 |
| 　BotRead | 0.315 | 2.2% | 0.41 | 0.41 | 12.24 |
| 　BotPerceive | 0.069 | 0.5% | 0.09 | 0.09 | 0.99 |
| 　BotRead2 | 0.040 | 0.3% | 0.08 | 0.08 | 2.26 |
| 　BotChoose | 0.015 | 0.1% | 0.02 | 0.02 | 11.04 |
| 　BotExecute | 0.011 | 0.1% | 0.02 | 0.02 | 0.93 |
| 　DriveFighter | 0.979 | 6.8% | 1.04 | 1.04 | 7.90 |
| 　ApplyControl | 0.940 | 6.5% | 0.99 | 0.99 | 7.86 |
| 　FighterStamina | 0.155 | 1.1% | 0.16 | 0.16 | 1.88 |
| 　FighterStanding | 0.621 | 4.3% | 0.67 | 0.67 | 7.55 |
| 　FighterDown | 0.047 | 0.3% | 0.01 | 0.01 | 3.31 |
| 　ControlTail | 0.080 | 0.6% | 0.07 | 0.07 | 3.63 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 0.56 |
| 　Remember | 0.026 | 0.2% | 0.03 | 0.03 | 0.25 |
| Bepu | 1.488 | 10.3% | 1.48 | 1.48 | 14.61 |
| CanvasImpacts | 0.025 | 0.2% | 0.03 | 0.03 | 0.46 |
| FistHits | 0.011 | 0.1% | 0.01 | 0.01 | 0.49 |
| Weapons | 10.666 | 73.6% | 35.31 | 35.31 | 40.80 |
| 　MayTouch | 0.625 | 4.3% | 0.64 | 0.64 | 1.86 |
| 　SweepSetup | 0.523 | 3.6% | 0.99 | 0.99 | 10.72 |
| 　SetupRelative | 0.149 | 1.0% | 0.18 | 0.18 | 0.43 |
| 　SetupFar | 0.093 | 0.6% | 0.16 | 0.16 | 0.55 |
| 　SweepRun | 7.324 | 50.6% | 29.31 | 29.31 | 35.04 |
| 　RunCut | 7.226 | 49.9% | 28.96 | 28.96 | 34.83 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.071 | 0.5% | 0.26 | 0.26 | 1.59 |
| 　Snap | 0.201 | 1.4% | 0.96 | 0.96 | 12.56 |
| 　SnapStiffness | 0.047 | 0.3% | 0.22 | 0.22 | 12.06 |
| 　SnapFind | 0.148 | 1.0% | 0.65 | 0.65 | 1.04 |
| 　SnapSplit | 0.003 | 0.0% | 0.07 | 0.07 | 2.57 |
| 　Bend | 0.031 | 0.2% | 0.16 | 0.16 | 0.67 |
| 　Cut | 0.109 | 0.8% | 0.75 | 0.75 | 14.13 |
| 　Debris | 0.013 | 0.1% | 0.08 | 0.08 | 2.93 |
| 　WeaponClash | 2.845 | 19.6% | 11.29 | 11.29 | 21.03 |
| 　ClashAfter | 0.008 | 0.1% | 0.08 | 0.08 | 2.95 |
| 　ClashPush | 0.978 | 6.8% | 1.06 | 1.06 | 3.72 |
| 　ContactSelf | 1.285 | 8.9% | 1.49 | 1.49 | 20.90 |
| 　ContactOther | 4.683 | 32.3% | 19.47 | 19.47 | 28.25 |
| 　ContactRepass | 0.307 | 2.1% | 0.64 | 0.64 | 2.98 |
| 　ContactClash | 1.702 | 11.7% | 9.99 | 9.99 | 17.91 |
| Disconnect | 0.009 | 0.1% | 0.14 | 0.14 | 0.49 |
| Kicks | 0.324 | 2.2% | 0.09 | 0.09 | 5.88 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.19 |
| FighterSplit | 0.124 | 0.9% | 1.17 | 1.17 | 14.71 |
| After | 0.017 | 0.1% | 0.04 | 0.04 | 0.35 |
| PostStep | 0.085 | 0.6% | 0.21 | 0.21 | 0.62 |
| 　PostDebris | 0.071 | 0.5% | 0.16 | 0.16 | 0.60 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.31 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.27 |
| 　KernelPrepare | 4.519 | 31.2% | 16.67 | 16.67 | 21.59 |
| 　KernelPose | 0.014 | 0.1% | 0.03 | 0.03 | 0.10 |
| 　KernelBlow | 2.671 | 18.4% | 12.20 | 12.20 | 20.98 |
| 　FinishReplay | 0.006 | 0.0% | 0.05 | 0.05 | 0.38 |
| 　KernelPrepareMiss | 3.666 | 25.3% | 11.33 | 11.33 | 14.55 |
| 　KernelBlowMiss | 0.542 | 3.7% | 1.30 | 1.30 | 7.32 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.5 | 4.0 / 2.1 | 2% | 1.285 / 1.49 | 5% |
| 相手の体（最初の掃き） | 271.0 / 236.7 | 33.8 / 76.7 | 67% | 4.683 / 19.47 | 62% |
| 掃き直し（2 回目以降） | 9.2 / 18.8 | 3.9 / 6.7 | 6% | 0.307 / 0.64 | 2% |
| 武器どうし | 304.5 / 221.1 | 11.0 / 29.6 | 26% | 1.702 / 9.99 | 32% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 116、Candidates 64752 / 236414、ScanSamples 536 / 885、ChunksTested 884 / 2250、BridgeCells 0 / 0、FilledRebuildCells 2896 / 14298、BeamRebuildCells 906 / 772、DistanceRebuildCells 1001 / 2721、ChunksCleared 970 / 1693、NearSweepsSelf 4 / 2、NearSweepsOther 34 / 77、NearSweepsRepass 4 / 7、NearSweepsClash 11 / 30、CallsSelf 4 / 4、CallsOther 271 / 237、CallsRepass 9 / 19、CallsClash 304 / 221

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.52 s: **44.8**（破片 0、GC0 0）: Weapons 40.8・SweepRun 35.0・RunCut 34.8・ContactOther 20.0・KernelPrepare 19.7・WeaponClash 18.6・ContactClash 17.2・KernelBlow 15.0・KernelPrepareMiss 12.5・Control 1.9・Bepu 1.5・KernelBlowMiss 1.1・Snap 1.1・ClashPush 1.1・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 1.0・SnapFind 1.0・FighterStanding 0.7・MayTouch 0.6・BotRead 0.4
- 種 1 の 4.42 s: **44.3**（破片 0、GC0 0）: Weapons 40.3・SweepRun 34.4・RunCut 34.0・ContactOther 28.2・KernelPrepare 19.2・KernelBlow 14.7・KernelPrepareMiss 14.0・WeaponClash 8.3・ContactClash 7.3・Control 1.8・KernelBlowMiss 1.5・Bepu 1.4・ContactRepass 1.1・Snap 1.0・DriveFighter 1.0・ApplyControl 0.9・SweepSetup 0.9・ClashPush 0.9・SnapFind 0.8・Cut 0.7・FighterStanding 0.7・MayTouch 0.6・BotRead 0.4・Bend 0.4
- 種 1 の 4.30 s: **43.9**（破片 0、GC0 0）: Weapons 39.5・SweepRun 34.1・RunCut 33.6・ContactOther 27.4・KernelPrepare 21.6・KernelPrepareMiss 14.4・KernelBlow 12.0・WeaponClash 9.2・ContactClash 8.2・Control 1.9・Bepu 1.4・Snap 1.3・ContactRepass 1.1・SnapFind 1.0・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・ClashPush 0.8・FighterStanding 0.6・MayTouch 0.6・KernelBlowMiss 0.5・FighterSplit 0.5・BotRead 0.4・RunMass 0.4
- 種 1 の 4.25 s: **43.7**（破片 0、GC0 1）: Weapons 39.5・SweepRun 22.5・RunCut 22.4・ContactOther 17.6・KernelPrepare 14.5・Cut 12.0・KernelPrepareMiss 10.6・WeaponClash 7.9・KernelBlow 7.8・ContactClash 6.9・Control 1.8・KernelBlowMiss 1.5・Bepu 1.3・SweepSetup 1.3・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・Snap 0.7・FighterStanding 0.6・MayTouch 0.6・PostStep 0.5・SnapFind 0.5・ContactRepass 0.4・BotRead 0.4・Disconnect 0.3・PostWounds 0.3
- 種 1 の 4.32 s: **43.5**（破片 0、GC0 0）: Weapons 39.0・SweepRun 31.9・RunCut 31.6・ContactOther 24.2・KernelPrepare 18.8・KernelBlow 12.7・KernelPrepareMiss 11.6・WeaponClash 11.0・ContactClash 9.6・Control 2.2・ContactRepass 1.5・SweepSetup 1.5・Snap 1.5・Bepu 1.4・DriveFighter 1.2・ApplyControl 1.1・ClashPush 1.1・SnapFind 1.0・FighterStanding 0.8・MayTouch 0.7・KernelBlowMiss 0.6・BotRead 0.5・SnapStiffness 0.4・Disconnect 0.3・Perception 0.3
- 種 1 の 6.95 s: **43.3**（破片 1、GC0 0）: Weapons 23.4・SweepRun 19.8・RunCut 19.7・FighterSplit 14.7・ContactOther 13.9・KernelBlow 9.9・KernelPrepare 9.7・KernelPrepareMiss 7.7・WeaponClash 5.8・ContactClash 4.9・Control 2.5・Bepu 2.1・DriveFighter 1.7・KernelBlowMiss 1.4・ApplyControl 1.3・ContactSelf 1.2・FighterStanding 1.0・ContactRepass 0.9・MayTouch 0.7・ClashPush 0.7・SweepSetup 0.5・Snap 0.4・SnapFind 0.4・Kicks 0.3
- 種 2 の 7.45 s: **43.1**（破片 0、GC0 0）: Weapons 38.0・SweepRun 31.7・RunCut 30.8・ContactOther 24.7・KernelBlow 15.9・KernelPrepare 14.7・KernelPrepareMiss 10.6・WeaponClash 8.7・ContactClash 6.4・Control 2.8・ClashPush 2.1・ContactSelf 2.1・KernelBlowMiss 2.1・Bepu 1.5・DriveFighter 1.4・ApplyControl 1.3・RunMass 0.9・Cut 0.8・Perception 0.7・Snap 0.7・SweepSetup 0.7・FighterStanding 0.7・MayTouch 0.7・SnapFind 0.6・BotRead 0.4・Kicks 0.3
- 種 1 の 4.55 s: **42.4**（破片 0、GC0 1）: Weapons 38.2・SweepRun 32.0・RunCut 31.9・KernelPrepare 19.1・WeaponClash 18.0・ContactOther 17.7・ContactClash 16.6・KernelBlow 12.6・KernelPrepareMiss 11.4・Control 2.3・Bepu 1.5・KernelBlowMiss 1.4・DriveFighter 1.3・ApplyControl 1.2・ClashPush 1.1・Snap 1.1・SweepSetup 1.0・SnapFind 0.8・FighterStanding 0.8・MayTouch 0.7・BotRead 0.5・ContactSelf 0.5・Perception 0.3
- 種 1 の 4.48 s: **41.6**（破片 0、GC0 0）: Weapons 37.9・SweepRun 32.8・RunCut 31.5・ContactOther 20.7・KernelPrepare 19.1・WeaponClash 14.6・ContactClash 13.4・KernelPrepareMiss 13.0・KernelBlow 12.3・Control 1.7・Bepu 1.4・KernelBlowMiss 1.2・RunMass 1.2・SweepSetup 1.0・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・Snap 0.7・FighterStanding 0.6・ContactRepass 0.6・MayTouch 0.6・SnapFind 0.6・BotRead 0.4・Cut 0.4
- 種 1 の 6.75 s: **41.1**（破片 0、GC0 0）: Weapons 25.6・SweepRun 22.4・RunCut 22.1・KernelPrepare 15.3・ContactOther 14.9・KernelPrepareMiss 12.7・FighterSplit 10.3・WeaponClash 7.3・KernelBlow 6.7・ContactClash 6.2・Control 2.3・Bepu 1.3・ContactSelf 1.2・Kicks 1.2・DriveFighter 1.0・ApplyControl 0.9・ClashPush 0.9・KernelBlowMiss 0.9・MayTouch 0.7・FighterStanding 0.7・BotRead 0.6・SweepSetup 0.6・ContactRepass 0.5・Snap 0.4

