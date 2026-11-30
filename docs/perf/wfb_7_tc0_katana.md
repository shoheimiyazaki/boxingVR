## perf katana（2026-12-01 08:47、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.9 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.25 | 1.93 | 10.19 | 14.65 | 78.59 | 0.6% | 429 / 8 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.456 | 14.0% | 2.28 | 3.85 | 39.07 |
| 　Perception | 0.116 | 3.6% | 0.65 | 1.06 | 20.78 |
| 　BotRead | 0.017 | 0.5% | 0.03 | 0.04 | 1.04 |
| 　DriveFighter | 0.308 | 9.5% | 1.50 | 2.57 | 38.93 |
| 　ApplyControl | 0.300 | 9.2% | 1.48 | 2.54 | 38.92 |
| 　FighterStamina | 0.049 | 1.5% | 0.08 | 0.07 | 0.42 |
| 　FighterStanding | 0.181 | 5.6% | 0.27 | 0.26 | 1.23 |
| 　FighterDown | 0.041 | 1.3% | 1.08 | 2.16 | 38.69 |
| 　ControlTail | 0.011 | 0.3% | 0.02 | 0.02 | 0.20 |
| PreBepu | 0.021 | 0.6% | 0.03 | 0.03 | 1.01 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.12 |
| Bepu | 0.535 | 16.5% | 4.72 | 7.06 | 39.19 |
| CanvasImpacts | 0.015 | 0.5% | 0.74 | 1.47 | 18.31 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.01 |
| Weapons | 2.136 | 65.7% | 12.03 | 11.60 | 28.12 |
| 　MayTouch | 0.043 | 1.3% | 0.07 | 0.06 | 0.20 |
| 　SweepSetup | 0.450 | 13.9% | 1.42 | 1.59 | 12.85 |
| 　SetupRelative | 0.354 | 10.9% | 0.83 | 0.76 | 1.30 |
| 　SetupFar | 0.022 | 0.7% | 0.08 | 0.07 | 0.13 |
| 　SweepRun | 1.436 | 44.2% | 9.59 | 9.12 | 25.84 |
| 　RunCut | 1.402 | 43.1% | 9.27 | 8.80 | 25.02 |
| 　RunMass | 0.027 | 0.8% | 0.29 | 0.28 | 1.02 |
| 　Snap | 0.088 | 2.7% | 0.49 | 0.47 | 4.85 |
| 　SnapStiffness | 0.012 | 0.4% | 0.09 | 0.10 | 4.77 |
| 　SnapFind | 0.075 | 2.3% | 0.39 | 0.36 | 0.92 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.48 |
| 　Bend | 0.005 | 0.1% | 0.03 | 0.02 | 0.54 |
| 　Cut | 0.016 | 0.5% | 0.12 | 0.13 | 1.65 |
| 　Debris | 0.004 | 0.1% | 0.10 | 0.04 | 2.78 |
| 　WeaponClash | 0.504 | 15.5% | 4.14 | 4.28 | 18.17 |
| 　ClashAfter | 0.002 | 0.1% | 0.08 | 0.02 | 2.77 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.455 | 14.0% | 0.63 | 0.39 | 4.79 |
| 　ContactOther | 0.906 | 27.9% | 6.09 | 5.78 | 23.85 |
| 　ContactRepass | 0.162 | 5.0% | 0.87 | 0.86 | 2.52 |
| 　ContactClash | 0.489 | 15.0% | 4.04 | 4.23 | 18.08 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.23 | 4.80 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.038 | 1.2% | 0.47 | 0.69 | 11.88 |
| After | 0.007 | 0.2% | 0.03 | 0.04 | 0.55 |
| PostStep | 0.033 | 1.0% | 1.54 | 3.04 | 71.94 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.03 | 0.10 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 | 0.18 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.016 | 0.5% | 1.50 | 3.00 | 71.94 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.62 |
| 　RoundSpawn | 0.000 | 0.0% | 0.00 | 0.01 | 0.21 |
| 　RoundBodies | 0.012 | 0.4% | 1.19 | 2.38 | 57.18 |
| 　BodyGrid | 0.006 | 0.2% | 0.62 | 1.24 | 29.71 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.13 | 3.04 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.34 | 8.13 |
| 　BodyBridges | 0.003 | 0.1% | 0.34 | 0.67 | 16.18 |
| 　RoundArm | 0.003 | 0.1% | 0.28 | 0.56 | 13.41 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.17 |
| 　KernelPrepare | 0.776 | 23.9% | 4.15 | 3.91 | 6.86 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.17 |
| 　KernelBlow | 0.616 | 19.0% | 5.06 | 4.85 | 20.52 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.09 |
| 　KernelPrepareMiss | 0.615 | 18.9% | 3.16 | 3.02 | 6.43 |
| 　KernelBlowMiss | 0.120 | 3.7% | 0.75 | 0.72 | 2.16 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.8 | 2.8 / 2.5 | 4% | 0.455 / 0.39 | 3% |
| 相手の体（最初の掃き） | 15.8 / 18.1 | 7.1 / 34.8 | 53% | 0.906 / 5.78 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 2.3 | 2.0 / 11.5 | 17% | 0.162 / 0.86 | 8% |
| 武器どうし | 12.1 / 14.9 | 4.0 / 17.2 | 26% | 0.489 / 4.23 | 38% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 70、Candidates 11120 / 64273、ScanSamples 182 / 920、ChunksTested 208 / 1143、BridgeCells 0 / 0、FilledRebuildCells 825 / 39803、BeamRebuildCells 310 / 1183、DistanceRebuildCells 270 / 3529、ChunksCleared 274 / 1840、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 38、NearSweepsRepass 2 / 11、NearSweepsClash 4 / 18、CallsSelf 3 / 3、CallsOther 16 / 21、CallsRepass 1 / 3、CallsClash 12 / 16

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 5.17 s: **78.6**（破片 0、GC0 0）: Bepu 39.2・Control 39.1・DriveFighter 38.9・ApplyControl 38.9・FighterDown 38.7
- 種 2 の 17.52 s: **73.5**（破片 0、GC0 8）: PostStep 71.9・PostRound 71.9・RoundBodies 57.2・BodyGrid 29.7・BodyBridges 16.2・RoundArm 13.4・BodyParts 8.1・BodyRigid 3.0・RoundWorld 0.6・Bepu 0.6・Weapons 0.5・Control 0.4・ContactSelf 0.4
- 種 1 の 13.13 s: **38.6**（破片 0、GC0 1）: Bepu 27.1・Weapons 10.2・SweepRun 7.8・RunCut 7.5・ContactOther 6.2・KernelBlow 4.1・KernelPrepare 3.4・KernelPrepareMiss 2.3・WeaponClash 2.3・ContactClash 2.3・SweepSetup 1.4・Control 1.1・SetupRelative 1.0・ContactRepass 0.9・Perception 0.7・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 12.33 s: **33.8**（破片 0、GC0 1）: Weapons 27.2・WeaponClash 18.2・ContactClash 18.1・SweepRun 13.0・SweepSetup 12.9・RunCut 12.6・KernelPrepare 6.5・ContactOther 6.2・KernelBlow 6.0・KernelPrepareMiss 5.0・Disconnect 4.8・ContactRepass 1.9・KernelBlowMiss 1.0・SetupRelative 1.0・Snap 0.9・Bepu 0.8・Control 0.7・SnapFind 0.7・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 1.78 s: **30.0**（破片 0、GC0 0）: Weapons 28.1・SweepRun 25.8・RunCut 25.0・ContactOther 23.8・KernelBlow 20.5・KernelPrepare 4.4・KernelPrepareMiss 3.8・WeaponClash 2.4・ContactClash 2.4・KernelBlowMiss 2.2・ContactRepass 1.2・SweepSetup 1.1・SetupRelative 0.8・Control 0.8・Bepu 0.8・RunMass 0.7・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・SnapFind 0.4・Perception 0.3
- 種 1 の 4.98 s: **29.2**（破片 0、GC0 0）: Control 21.6・Perception 20.8・Weapons 6.8・SweepRun 5.1・RunCut 4.4・ContactOther 4.3・KernelBlow 2.4・KernelPrepare 1.9・KernelPrepareMiss 1.5・SweepSetup 1.0・WeaponClash 1.0・ContactClash 0.9・SetupRelative 0.9・ContactSelf 0.8・RunMass 0.6・Bepu 0.5・BotRead 0.5・ContactRepass 0.5・Snap 0.4・DriveFighter 0.4・ApplyControl 0.3・SnapFind 0.3
- 種 1 の 19.13 s: **28.1**（破片 0、GC0 0）: Bepu 16.1・Weapons 11.2・SweepRun 9.6・RunCut 9.4・ContactOther 6.0・KernelPrepare 5.9・KernelPrepareMiss 5.4・KernelBlow 3.4・WeaponClash 2.9・ContactClash 2.9・ContactRepass 1.9・SweepSetup 1.2・SetupRelative 0.9・KernelBlowMiss 0.9・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 1.82 s: **26.6**（破片 0、GC0 0）: Bepu 13.0・Weapons 12.1・SweepRun 10.0・RunCut 9.8・WeaponClash 5.9・ContactClash 5.7・ContactOther 5.7・KernelBlow 5.0・KernelPrepare 4.7・KernelPrepareMiss 3.6・SweepSetup 1.0・KernelBlowMiss 1.0・Snap 0.7・SetupRelative 0.7・Control 0.6・After 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.4
- 種 2 の 25.72 s: **26.3**（破片 2、GC0 0）: Bepu 14.2・Weapons 10.9・SweepRun 9.2・RunCut 8.6・ContactOther 8.1・KernelBlow 4.6・KernelPrepare 3.9・KernelPrepareMiss 3.4・WeaponClash 1.7・ContactClash 1.7・Control 1.1・SweepSetup 1.1・SetupRelative 0.8・KernelBlowMiss 0.7・Perception 0.7・RunMass 0.6・ContactRepass 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.62 s: **25.2**（破片 0、GC0 0）: Bepu 12.8・Weapons 11.2・SweepRun 9.3・RunCut 8.9・ContactOther 4.8・KernelPrepare 4.8・WeaponClash 4.2・ContactClash 4.2・KernelBlow 4.1・KernelPrepareMiss 3.8・ContactRepass 1.5・SweepSetup 1.2・SetupRelative 0.9・KernelBlowMiss 0.7・Control 0.6・ContactSelf 0.5・Snap 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterSplit 0.4・SnapFind 0.4・RunMass 0.3・FighterStanding 0.3

