## perf katana（2026-12-01 11:05、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.5 s。物理 111・判断 78。
チェックサム（計測あり）: 12004aa96bba06a9 60b570ac9554e6e6
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.38 | 2.02 | 9.28 | 12.20 | 75.80 | 0.2% | 576 / 3 |
| 物理（隠した切り替えを除く） | 3.37 | 2.02 | 9.25 | 12.16 | 28.06 | 0.2% | |
| 隠した切り替え（1 回、暗転の間） | 75.80 | | | | 75.80 | | |
| 飛んでいる破片の数（描画の粒） | 193 | 185 | 508 | 598 | 787 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.424 | 12.5% | 0.62 | 0.62 | 3.47 |
| 　Perception | 0.091 | 2.7% | 0.17 | 0.16 | 1.06 |
| 　BotRead | 0.025 | 0.7% | 0.03 | 0.03 | 0.28 |
| 　DriveFighter | 0.294 | 8.7% | 0.40 | 0.41 | 3.36 |
| 　ApplyControl | 0.287 | 8.5% | 0.38 | 0.39 | 1.24 |
| 　FighterStamina | 0.046 | 1.3% | 0.06 | 0.06 | 0.97 |
| 　FighterStanding | 0.192 | 5.7% | 0.26 | 0.26 | 0.44 |
| 　FighterDown | 0.018 | 0.5% | 0.01 | 0.01 | 0.22 |
| 　ControlTail | 0.011 | 0.3% | 0.01 | 0.01 | 0.32 |
| PreBepu | 0.021 | 0.6% | 0.03 | 0.03 | 0.36 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.18 |
| Bepu | 0.543 | 16.0% | 0.81 | 0.83 | 1.88 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.41 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.19 |
| Weapons | 2.304 | 68.1% | 12.89 | 14.67 | 26.29 |
| 　MayTouch | 0.053 | 1.6% | 0.09 | 0.08 | 0.18 |
| 　SweepSetup | 0.192 | 5.7% | 1.03 | 1.67 | 21.20 |
| 　SetupRelative | 0.058 | 1.7% | 0.11 | 0.10 | 0.28 |
| 　SetupFar | 0.033 | 1.0% | 0.09 | 0.08 | 0.27 |
| 　SweepRun | 1.792 | 53.0% | 10.54 | 11.31 | 23.82 |
| 　RunCut | 1.753 | 51.8% | 10.19 | 10.88 | 23.13 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.030 | 0.9% | 0.31 | 0.39 | 1.03 |
| 　Snap | 0.118 | 3.5% | 0.71 | 0.94 | 6.82 |
| 　SnapStiffness | 0.016 | 0.5% | 0.11 | 0.16 | 2.59 |
| 　SnapFind | 0.100 | 2.9% | 0.46 | 0.51 | 0.99 |
| 　SnapSplit | 0.001 | 0.0% | 0.14 | 0.27 | 5.17 |
| 　Bend | 0.005 | 0.1% | 0.04 | 0.03 | 0.34 |
| 　Cut | 0.019 | 0.6% | 0.13 | 0.17 | 1.77 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.05 | 0.26 |
| 　WeaponClash | 0.514 | 15.2% | 3.99 | 5.51 | 23.59 |
| 　ClashAfter | 0.002 | 0.1% | 0.11 | 0.22 | 3.59 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.434 | 12.8% | 0.54 | 0.60 | 3.74 |
| 　ContactOther | 1.011 | 29.9% | 7.05 | 7.28 | 21.34 |
| 　ContactRepass | 0.211 | 6.2% | 0.96 | 0.90 | 3.08 |
| 　ContactClash | 0.495 | 14.6% | 3.85 | 5.26 | 22.22 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.05 | 0.72 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.034 | 1.0% | 0.48 | 0.71 | 5.94 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.07 |
| PostStep | 0.033 | 1.0% | 1.58 | 3.14 | 74.49 |
| 　PostDebris | 0.015 | 0.4% | 0.02 | 0.02 | 0.11 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.016 | 0.5% | 1.56 | 3.12 | 74.49 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.65 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.30 |
| 　RoundBodies | 0.012 | 0.4% | 1.23 | 2.46 | 59.03 |
| 　BodyGrid | 0.006 | 0.2% | 0.64 | 1.28 | 30.82 |
| 　BodyRigid | 0.001 | 0.0% | 0.07 | 0.14 | 3.31 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.34 | 8.17 |
| 　BodyBridges | 0.003 | 0.1% | 0.35 | 0.69 | 16.57 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.92 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.20 |
| 　KernelPrepare | 0.995 | 29.4% | 4.57 | 4.46 | 7.47 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.13 |
| 　KernelBlow | 0.746 | 22.0% | 5.56 | 6.36 | 18.78 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.02 | 0.21 |
| 　KernelPrepareMiss | 0.769 | 22.7% | 3.44 | 3.27 | 6.62 |
| 　KernelBlowMiss | 0.145 | 4.3% | 0.86 | 0.93 | 4.16 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.0 / 2.6 | 2.6 / 3.5 | 5% | 0.434 / 0.60 | 4% |
| 相手の体（最初の掃き） | 20.6 / 21.9 | 9.0 / 40.2 | 55% | 1.011 / 7.28 | 52% |
| 掃き直し（2 回目以降） | 1.7 / 3.0 | 2.8 / 12.0 | 16% | 0.211 / 0.90 | 6% |
| 武器どうし | 20.1 / 18.2 | 4.8 / 17.5 | 24% | 0.495 / 5.26 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 19 / 76、Candidates 15164 / 71613、ScanSamples 195 / 1131、ChunksTested 282 / 1361、BridgeCells 0 / 0、FilledRebuildCells 541 / 30681、BeamRebuildCells 396 / 9745、DistanceRebuildCells 328 / 12150、ChunksCleared 342 / 2527、NearSweepsSelf 3 / 3、NearSweepsOther 9 / 42、NearSweepsRepass 3 / 13、NearSweepsClash 5 / 17、CallsSelf 3 / 3、CallsOther 21 / 26、CallsRepass 2 / 3、CallsClash 20 / 20

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **75.8**（破片 0、GC0 7）: PostStep 74.5・PostRound 74.5・RoundBodies 59.0・BodyGrid 30.8・BodyBridges 16.6・RoundArm 13.9・BodyParts 8.2・BodyRigid 3.3・RoundWorld 0.7・Bepu 0.5・Weapons 0.4・Control 0.4・ContactSelf 0.3
- 種 2 の 20.52 s: **28.1**（破片 2、GC0 0）: Weapons 26.3・WeaponClash 23.6・ContactClash 22.2・SweepSetup 21.2・ContactSelf 2.3・SweepRun 1.8・RunCut 1.8・Snap 1.7・SnapSplit 1.3・ClashAfter 1.3・KernelPrepare 0.9・KernelBlow 0.8・Control 0.7・Bepu 0.6・KernelPrepareMiss 0.4・Disconnect 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 16.37 s: **27.7**（破片 1、GC0 1）: Weapons 25.2・WeaponClash 23.3・ContactClash 19.6・SweepSetup 9.1・Snap 6.8・SweepRun 5.4・RunCut 5.2・SnapSplit 5.2・ClashAfter 3.6・KernelBlow 2.9・KernelPrepare 2.3・ContactOther 1.5・SnapStiffness 1.2・KernelPrepareMiss 1.0・Control 0.9・Disconnect 0.7・Bepu 0.7・Perception 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・KernelBlowMiss 0.3
- 種 2 の 1.78 s: **27.0**（破片 0、GC0 0）: Weapons 25.2・SweepRun 23.8・RunCut 23.1・ContactOther 21.3・KernelBlow 18.8・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapFind 0.4・Perception 0.3・Cut 0.3
- 種 2 の 1.77 s: **21.5**（破片 0、GC0 1）: Weapons 19.9・SweepRun 16.6・RunCut 16.1・ContactOther 12.2・KernelBlow 10.2・KernelPrepare 5.8・KernelPrepareMiss 4.8・WeaponClash 4.8・ContactClash 4.8・KernelBlowMiss 2.0・Cut 1.8・ContactRepass 0.9・Bepu 0.8・Snap 0.7・Control 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapStiffness 0.3・SnapFind 0.3
- 種 1 の 12.13 s: **20.1**（破片 1、GC0 0）: Weapons 18.1・SweepRun 16.3・RunCut 15.6・KernelBlow 10.6・ContactOther 8.4・WeaponClash 7.4・ContactClash 7.3・KernelPrepare 5.0・KernelPrepareMiss 3.4・KernelBlowMiss 2.0・ContactSelf 1.4・Snap 1.0・SnapFind 0.9・Bepu 0.8・RunMass 0.7・Control 0.6・ContactRepass 0.6・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 36.87 s: **19.3**（破片 2、GC0 0）: Weapons 10.2・SweepRun 8.6・RunCut 8.3・FighterSplit 5.9・KernelPrepare 5.3・ContactOther 4.2・KernelPrepareMiss 4.2・KernelBlow 3.0・WeaponClash 2.7・ContactClash 2.6・ContactRepass 2.3・Bepu 1.6・KernelBlowMiss 1.3・SweepSetup 1.0・Control 1.0・DriveFighter 0.8・ContactSelf 0.7・ApplyControl 0.5・PostStep 0.5・PostRound 0.4
- 種 1 の 12.12 s: **18.2**（破片 1、GC0 0）: Weapons 16.7・SweepRun 15.0・RunCut 14.5・KernelBlow 9.1・ContactOther 7.1・WeaponClash 6.6・ContactClash 6.6・KernelPrepare 5.3・KernelPrepareMiss 4.1・KernelBlowMiss 2.3・ContactSelf 1.6・ContactRepass 0.9・Bepu 0.8・Snap 0.8・SnapFind 0.7・Control 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 12.23 s: **17.8**（破片 1、GC0 1）: Weapons 15.9・SweepRun 13.9・RunCut 13.7・ContactOther 8.9・KernelPrepare 7.5・KernelPrepareMiss 6.6・KernelBlow 6.1・ContactRepass 2.9・WeaponClash 2.8・ContactClash 2.8・KernelBlowMiss 1.4・ContactSelf 1.0・Bepu 0.9・SweepSetup 0.6・Snap 0.6・Control 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.20 s: **17.7**（破片 1、GC0 0）: Weapons 15.7・SweepRun 13.9・RunCut 13.2・KernelBlow 7.7・ContactOther 7.3・WeaponClash 7.1・ContactClash 7.0・KernelPrepare 5.4・KernelPrepareMiss 3.6・Snap 1.1・SnapFind 1.0・Bepu 0.8・KernelBlowMiss 0.7・ContactSelf 0.7・RunMass 0.6・Control 0.6・FighterSplit 0.5・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4

