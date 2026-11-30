## perf royale（2026-12-01 07:47、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 40.2 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.19 | 14.54 | 32.68 | 48.50 | 65.81 | 38.7% | 682 / 5 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.866 | 11.5% | 2.92 | 2.92 | 21.66 |
| 　Perception | 0.263 | 1.6% | 0.37 | 0.37 | 2.51 |
| 　BotRead | 0.363 | 2.2% | 0.63 | 0.63 | 20.26 |
| 　BotPerceive | 0.076 | 0.5% | 0.11 | 0.11 | 1.27 |
| 　BotRead2 | 0.047 | 0.3% | 0.16 | 0.16 | 2.53 |
| 　BotChoose | 0.021 | 0.1% | 0.03 | 0.03 | 18.52 |
| 　BotExecute | 0.016 | 0.1% | 0.03 | 0.03 | 1.25 |
| 　DriveFighter | 1.081 | 6.7% | 1.60 | 1.60 | 9.48 |
| 　ApplyControl | 1.034 | 6.4% | 1.52 | 1.52 | 9.44 |
| 　FighterStamina | 0.178 | 1.1% | 0.28 | 0.28 | 0.79 |
| 　FighterStanding | 0.657 | 4.1% | 1.03 | 1.03 | 9.11 |
| 　FighterDown | 0.060 | 0.4% | 0.00 | 0.00 | 3.66 |
| 　ControlTail | 0.092 | 0.6% | 0.13 | 0.13 | 5.45 |
| PreBepu | 0.061 | 0.4% | 0.12 | 0.12 | 0.46 |
| 　Remember | 0.032 | 0.2% | 0.07 | 0.07 | 0.36 |
| Bepu | 1.717 | 10.6% | 2.10 | 2.10 | 16.55 |
| CanvasImpacts | 0.028 | 0.2% | 0.08 | 0.08 | 0.51 |
| FistHits | 0.015 | 0.1% | 0.03 | 0.03 | 0.59 |
| Weapons | 11.869 | 73.3% | 46.59 | 46.59 | 59.62 |
| 　MayTouch | 0.687 | 4.2% | 0.94 | 0.94 | 1.91 |
| 　SweepSetup | 0.619 | 3.8% | 1.72 | 1.72 | 13.72 |
| 　SetupRelative | 0.149 | 0.9% | 0.28 | 0.28 | 0.60 |
| 　SetupFar | 0.121 | 0.7% | 0.39 | 0.39 | 1.92 |
| 　SweepRun | 8.089 | 50.0% | 37.27 | 37.27 | 48.10 |
| 　RunCut | 7.976 | 49.3% | 36.80 | 36.80 | 47.62 |
| 　RunSeparate | 0.002 | 0.0% | 0.02 | 0.02 | 0.03 |
| 　RunMass | 0.076 | 0.5% | 0.28 | 0.28 | 1.73 |
| 　Snap | 0.263 | 1.6% | 1.43 | 1.43 | 15.88 |
| 　SnapStiffness | 0.069 | 0.4% | 0.41 | 0.41 | 15.34 |
| 　SnapFind | 0.183 | 1.1% | 0.88 | 0.88 | 1.35 |
| 　SnapSplit | 0.004 | 0.0% | 0.07 | 0.07 | 4.32 |
| 　Bend | 0.041 | 0.3% | 0.27 | 0.27 | 1.47 |
| 　Cut | 0.136 | 0.8% | 1.11 | 1.11 | 16.62 |
| 　Debris | 0.017 | 0.1% | 0.14 | 0.14 | 3.20 |
| 　WeaponClash | 3.102 | 19.2% | 14.28 | 14.28 | 26.32 |
| 　ClashAfter | 0.011 | 0.1% | 0.12 | 0.12 | 3.22 |
| 　ClashPush | 0.999 | 6.2% | 1.31 | 1.31 | 4.89 |
| 　ContactSelf | 1.398 | 8.6% | 1.70 | 1.70 | 37.38 |
| 　ContactOther | 5.273 | 32.6% | 25.86 | 25.86 | 46.36 |
| 　ContactRepass | 0.335 | 2.1% | 0.81 | 0.81 | 3.21 |
| 　ContactClash | 1.907 | 11.8% | 12.51 | 12.51 | 23.84 |
| Disconnect | 0.011 | 0.1% | 0.12 | 0.12 | 0.57 |
| Kicks | 0.346 | 2.1% | 0.34 | 0.34 | 6.31 |
| Elbows | 0.005 | 0.0% | 0.01 | 0.01 | 1.83 |
| FighterSplit | 0.133 | 0.8% | 1.76 | 1.76 | 18.69 |
| After | 0.019 | 0.1% | 0.05 | 0.05 | 0.52 |
| PostStep | 0.108 | 0.7% | 0.37 | 0.37 | 5.25 |
| 　PostDebris | 0.094 | 0.6% | 0.31 | 0.31 | 5.19 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.33 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.06 |
| 　PostRound | 0.008 | 0.0% | 0.02 | 0.02 | 0.42 |
| 　KernelPrepare | 4.896 | 30.2% | 20.26 | 20.26 | 26.76 |
| 　KernelPose | 0.015 | 0.1% | 0.07 | 0.07 | 0.14 |
| 　KernelBlow | 3.034 | 18.7% | 16.29 | 16.29 | 35.52 |
| 　FinishReplay | 0.012 | 0.1% | 0.09 | 0.09 | 0.43 |
| 　KernelPrepareMiss | 3.972 | 24.5% | 13.77 | 13.77 | 19.50 |
| 　KernelBlowMiss | 0.522 | 3.2% | 1.30 | 1.30 | 7.14 |
| （枠の外） | 0.011 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.2 | 4.0 / 1.6 | 1% | 1.398 / 1.70 | 4% |
| 相手の体（最初の掃き） | 271.0 / 230.4 | 33.8 / 75.1 | 68% | 5.273 / 25.86 | 63% |
| 掃き直し（2 回目以降） | 9.2 / 17.9 | 3.9 / 6.5 | 6% | 0.335 / 0.81 | 2% |
| 武器どうし | 304.5 / 205.9 | 11.0 / 27.3 | 25% | 1.907 / 12.51 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 112、Candidates 64752 / 227064、ScanSamples 536 / 782、ChunksTested 884 / 1894、BridgeCells 0 / 0、FilledRebuildCells 2896 / 11304、BeamRebuildCells 906 / 884、DistanceRebuildCells 1001 / 2453、ChunksCleared 970 / 1424、NearSweepsSelf 4 / 2、NearSweepsOther 34 / 75、NearSweepsRepass 4 / 6、NearSweepsClash 11 / 27、CallsSelf 4 / 4、CallsOther 271 / 230、CallsRepass 9 / 18、CallsClash 304 / 206

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.52 s: **65.8**（破片 0、GC0 0）: Weapons 59.6・SweepRun 48.1・RunCut 47.6・ContactOther 29.0・KernelPrepare 26.8・WeaponClash 26.3・ContactClash 23.8・KernelBlow 20.4・KernelPrepareMiss 17.6・Control 3.1・SweepSetup 2.5・Bepu 2.1・DriveFighter 1.8・ClashPush 1.8・Snap 1.8・ApplyControl 1.8・KernelBlowMiss 1.5・SnapFind 1.3・FighterStanding 1.1・MayTouch 1.1・BotRead 0.6・SetupFar 0.6・Cut 0.5・PostStep 0.4・SnapStiffness 0.4・SetupRelative 0.4・PostDebris 0.4・Perception 0.4・FighterStamina 0.3・ContactRepass 0.3
- 種 1 の 6.95 s: **64.5**（破片 1、GC0 0）: Weapons 38.0・SweepRun 31.6・RunCut 31.2・ContactOther 23.8・FighterSplit 18.7・KernelBlow 18.1・KernelPrepare 13.0・KernelPrepareMiss 10.3・WeaponClash 8.9・ContactClash 7.7・Control 3.9・Bepu 2.9・DriveFighter 2.2・KernelBlowMiss 1.7・ApplyControl 1.6・ContactSelf 1.5・Snap 1.4・FighterStanding 1.2・SnapFind 1.2・ContactRepass 1.2・MayTouch 1.0・SweepSetup 0.9・ClashPush 0.9・BotRead 0.7・ControlTail 0.5・Kicks 0.4・PostStep 0.4・Perception 0.4・PostDebris 0.4
- 種 1 の 4.48 s: **63.0**（破片 0、GC0 0）: Weapons 56.8・SweepRun 46.3・RunCut 44.3・ContactOther 30.3・KernelPrepare 26.0・WeaponClash 21.9・ContactClash 19.6・KernelPrepareMiss 17.9・KernelBlow 17.9・Control 3.1・SweepSetup 2.4・Bepu 2.2・DriveFighter 1.9・ApplyControl 1.9・RunMass 1.7・ClashPush 1.6・KernelBlowMiss 1.6・Snap 1.3・FighterStanding 1.2・MayTouch 1.0・ContactRepass 0.9・SnapFind 0.9・Cut 0.8・BotRead 0.6・SetupFar 0.5・PostStep 0.4・SnapStiffness 0.4・Perception 0.4・SetupRelative 0.3・FighterStamina 0.3・PostDebris 0.3
- 種 1 の 4.50 s: **62.3**（破片 0、GC0 0）: Weapons 54.8・SweepRun 44.5・RunCut 44.2・ContactOther 28.8・KernelPrepare 25.7・WeaponClash 20.8・ContactClash 18.4・KernelBlow 18.1・KernelPrepareMiss 17.1・Control 3.8・Bepu 2.6・DriveFighter 2.4・ApplyControl 2.3・SweepSetup 2.1・ClashPush 1.8・KernelBlowMiss 1.6・FighterStanding 1.5・ContactRepass 1.3・Snap 1.3・MayTouch 1.1・SnapFind 0.9・BotRead 0.6・SetupFar 0.6・Cut 0.4・PostStep 0.4・FighterStamina 0.4・Perception 0.4・SetupRelative 0.4・PostDebris 0.4
- 種 1 の 4.58 s: **61.9**（破片 0、GC0 0）: Weapons 55.1・SweepRun 44.3・RunCut 43.8・ContactOther 27.8・KernelPrepare 26.5・WeaponClash 23.2・ContactClash 20.8・KernelPrepareMiss 19.5・KernelBlow 16.9・Control 3.1・Bepu 2.6・SweepSetup 2.3・KernelBlowMiss 1.9・ClashPush 1.8・DriveFighter 1.6・ApplyControl 1.6・Snap 1.4・FighterStanding 1.1・MayTouch 1.1・SnapFind 0.9・BotRead 0.7・Cut 0.6・SetupFar 0.6・PostStep 0.5・Perception 0.5・SetupRelative 0.5・PostDebris 0.4・SnapStiffness 0.4・Bend 0.3・ContactSelf 0.3
- 種 1 の 8.50 s: **59.0**（破片 2、GC0 0）: Weapons 53.3・ContactOther 46.4・SweepRun 45.1・RunCut 43.9・KernelBlow 34.1・KernelPrepare 9.6・KernelPrepareMiss 5.8・WeaponClash 2.8・Control 2.3・Bepu 2.1・KernelBlowMiss 1.8・Snap 1.6・ClashPush 1.5・DriveFighter 1.2・ApplyControl 1.2・ContactClash 1.1・SweepSetup 1.0・RunMass 1.0・SnapStiffness 1.0・FighterSplit 1.0・MayTouch 0.9・Cut 0.9・FighterStanding 0.8・ContactRepass 0.7・BotRead 0.6・SnapFind 0.5・Bend 0.4・Debris 0.3
- 種 1 の 4.55 s: **56.2**（破片 0、GC0 0）: Weapons 50.3・SweepRun 40.8・RunCut 40.6・KernelPrepare 24.5・ContactOther 23.6・WeaponClash 23.0・ContactClash 21.0・KernelBlow 15.8・KernelPrepareMiss 15.0・Control 2.8・Bepu 2.1・SweepSetup 1.9・Snap 1.5・ClashPush 1.5・DriveFighter 1.5・ApplyControl 1.5・KernelBlowMiss 1.4・FighterStanding 1.1・SnapFind 1.0・MayTouch 1.0・BotRead 0.6・SetupFar 0.5・ContactSelf 0.5・PostStep 0.4・SnapStiffness 0.4・Perception 0.4・PostDebris 0.4・SetupRelative 0.3・Cut 0.3
- 種 1 の 4.25 s: **55.9**（破片 0、GC0 0）: Weapons 50.6・SweepRun 26.2・RunCut 26.0・ContactOther 21.2・KernelPrepare 17.2・Cut 16.6・KernelPrepareMiss 12.8・WeaponClash 9.3・KernelBlow 8.6・ContactClash 7.8・Control 2.4・SweepSetup 1.7・Bepu 1.6・KernelBlowMiss 1.6・DriveFighter 1.3・ApplyControl 1.3・ClashPush 1.2・Snap 0.9・FighterStanding 0.9・MayTouch 0.7・ContactRepass 0.7・PostStep 0.5・SnapFind 0.5・BotRead 0.5・Bend 0.5・SetupFar 0.4・SnapStiffness 0.4・Perception 0.3・PostWounds 0.3・Disconnect 0.3
- 種 1 の 6.60 s: **54.8**（破片 0、GC0 0）: Weapons 37.5・SweepRun 33.8・RunCut 32.9・ContactOther 24.2・KernelBlow 18.2・KernelPrepare 14.6・KernelPrepareMiss 9.5・FighterSplit 8.8・WeaponClash 8.8・ContactClash 7.4・Kicks 3.3・Control 2.7・ContactSelf 1.8・Bepu 1.6・Snap 1.4・SnapFind 1.2・DriveFighter 1.1・ApplyControl 1.0・ClashPush 1.0・MayTouch 0.9・FighterStanding 0.7・RunMass 0.7・Cut 0.6・BotRead 0.6・KernelBlowMiss 0.6・SweepSetup 0.6・PostStep 0.5・PostDebris 0.5・Bend 0.5・ControlTail 0.4
- 種 1 の 4.53 s: **54.7**（破片 0、GC0 0）: Weapons 48.1・SweepRun 38.9・RunCut 38.6・ContactOther 23.7・KernelPrepare 23.1・WeaponClash 20.5・ContactClash 18.4・KernelPrepareMiss 15.9・KernelBlow 15.2・Control 3.2・Bepu 2.4・DriveFighter 1.7・ApplyControl 1.7・ClashPush 1.6・SweepSetup 1.6・MayTouch 1.6・KernelBlowMiss 1.2・FighterStanding 1.2・Snap 1.0・SnapFind 0.7・BotRead 0.7・SetupFar 0.5・Perception 0.5・Cut 0.4・PostStep 0.4・Bend 0.3・PostDebris 0.3

