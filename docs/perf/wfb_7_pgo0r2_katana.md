## perf katana（2026-12-01 08:47、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.8 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.99 | 1.78 | 9.76 | 13.84 | 78.83 | 0.4% | 437 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.473 | 15.8% | 1.28 | 1.60 | 10.14 |
| 　Perception | 0.121 | 4.1% | 0.50 | 0.67 | 9.16 |
| 　BotRead | 0.018 | 0.6% | 0.06 | 0.05 | 0.76 |
| 　DriveFighter | 0.320 | 10.7% | 0.69 | 0.87 | 9.31 |
| 　ApplyControl | 0.311 | 10.4% | 0.68 | 0.85 | 9.30 |
| 　FighterStamina | 0.047 | 1.6% | 0.08 | 0.08 | 1.01 |
| 　FighterStanding | 0.199 | 6.7% | 0.35 | 0.34 | 0.85 |
| 　FighterDown | 0.032 | 1.1% | 0.19 | 0.38 | 9.06 |
| 　ControlTail | 0.011 | 0.4% | 0.02 | 0.02 | 0.21 |
| PreBepu | 0.020 | 0.7% | 0.03 | 0.03 | 0.46 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.25 |
| Bepu | 0.529 | 17.7% | 1.77 | 2.65 | 14.96 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 8.64 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.20 |
| Weapons | 1.864 | 62.4% | 13.11 | 13.84 | 25.07 |
| 　MayTouch | 0.044 | 1.5% | 0.08 | 0.07 | 0.15 |
| 　SweepSetup | 0.139 | 4.7% | 0.66 | 0.86 | 10.03 |
| 　SetupRelative | 0.044 | 1.5% | 0.11 | 0.10 | 1.20 |
| 　SetupFar | 0.022 | 0.7% | 0.08 | 0.08 | 0.24 |
| 　SweepRun | 1.463 | 49.0% | 11.22 | 11.75 | 23.60 |
| 　RunCut | 1.426 | 47.8% | 10.87 | 11.38 | 22.90 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.030 | 1.0% | 0.31 | 0.33 | 1.04 |
| 　Snap | 0.091 | 3.1% | 0.60 | 0.61 | 9.24 |
| 　SnapStiffness | 0.014 | 0.5% | 0.13 | 0.15 | 9.06 |
| 　SnapFind | 0.076 | 2.5% | 0.47 | 0.45 | 0.84 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.45 |
| 　Bend | 0.006 | 0.2% | 0.05 | 0.04 | 1.03 |
| 　Cut | 0.017 | 0.6% | 0.16 | 0.13 | 0.83 |
| 　Debris | 0.004 | 0.1% | 0.10 | 0.15 | 2.07 |
| 　WeaponClash | 0.475 | 15.9% | 4.51 | 5.34 | 15.12 |
| 　ClashAfter | 0.002 | 0.1% | 0.07 | 0.12 | 2.04 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.89 |
| 　ContactSelf | 0.433 | 14.5% | 0.65 | 0.44 | 4.94 |
| 　ContactOther | 0.728 | 24.4% | 6.78 | 7.04 | 21.15 |
| 　ContactRepass | 0.115 | 3.8% | 0.80 | 0.69 | 2.10 |
| 　ContactClash | 0.458 | 15.3% | 4.40 | 5.18 | 14.99 |
| Disconnect | 0.003 | 0.1% | 0.11 | 0.21 | 4.34 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.79 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.41 |
| FighterSplit | 0.035 | 1.2% | 0.19 | 0.18 | 6.95 |
| After | 0.007 | 0.2% | 0.03 | 0.04 | 0.50 |
| PostStep | 0.036 | 1.2% | 1.65 | 3.27 | 77.53 |
| 　PostDebris | 0.018 | 0.6% | 0.03 | 0.03 | 0.10 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.017 | 0.6% | 1.62 | 3.23 | 77.53 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.65 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.33 |
| 　RoundBodies | 0.013 | 0.4% | 1.30 | 2.59 | 62.18 |
| 　BodyGrid | 0.007 | 0.2% | 0.71 | 1.42 | 34.15 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.13 | 3.05 |
| 　BodyParts | 0.002 | 0.1% | 0.18 | 0.35 | 8.41 |
| 　BodyBridges | 0.003 | 0.1% | 0.34 | 0.68 | 16.38 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.99 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　KernelPrepare | 0.768 | 25.7% | 4.70 | 4.68 | 6.81 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.649 | 21.7% | 6.12 | 6.65 | 18.58 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelPrepareMiss | 0.608 | 20.4% | 3.55 | 3.57 | 6.38 |
| 　KernelBlowMiss | 0.121 | 4.0% | 0.77 | 0.84 | 2.13 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.6 | 2.8 / 2.4 | 3% | 0.433 / 0.44 | 3% |
| 相手の体（最初の掃き） | 15.8 / 19.2 | 7.1 / 42.4 | 56% | 0.728 / 7.04 | 53% |
| 掃き直し（2 回目以降） | 1.2 / 2.3 | 2.0 / 11.0 | 15% | 0.115 / 0.69 | 5% |
| 武器どうし | 12.1 / 15.7 | 4.0 / 19.3 | 26% | 0.458 / 5.18 | 39% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 77、Candidates 11120 / 73481、ScanSamples 182 / 941、ChunksTested 208 / 1218、BridgeCells 0 / 0、FilledRebuildCells 825 / 39695、BeamRebuildCells 310 / 1383、DistanceRebuildCells 270 / 3663、ChunksCleared 274 / 2107、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 42、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 21、CallsRepass 1 / 3、CallsClash 12 / 16

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **78.8**（破片 0、GC0 8）: PostStep 77.5・PostRound 77.5・RoundBodies 62.2・BodyGrid 34.2・BodyBridges 16.4・RoundArm 14.0・BodyParts 8.4・BodyRigid 3.0・RoundWorld 0.7・Bepu 0.5・Weapons 0.4・Control 0.4・RoundSpawn 0.3・ContactSelf 0.3
- 種 1 の 12.33 s: **29.1**（破片 0、GC0 1）: Weapons 22.8・WeaponClash 15.1・ContactClash 15.0・SweepRun 13.0・RunCut 12.6・SweepSetup 8.4・KernelPrepare 6.4・KernelBlow 6.2・ContactOther 5.2・KernelPrepareMiss 4.9・Disconnect 4.3・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 1.0・Control 0.9・Bepu 0.8・SnapFind 0.7・ContactSelf 0.6・Perception 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 25.72 s: **27.2**（破片 2、GC0 0）: Bepu 15.0・Weapons 11.1・SweepRun 10.0・RunCut 9.3・ContactOther 8.0・KernelBlow 4.9・KernelPrepare 4.4・KernelPrepareMiss 3.9・WeaponClash 1.8・ContactClash 1.8・Control 1.1・KernelBlowMiss 1.0・ContactRepass 0.7・RunMass 0.6・Perception 0.6・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4
- 種 2 の 1.78 s: **26.9**（破片 0、GC0 0）: Weapons 25.1・SweepRun 23.6・RunCut 22.9・ContactOther 21.1・KernelBlow 18.6・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.8・ContactRepass 1.0・Control 0.8・Bepu 0.8・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・Perception 0.4・SweepSetup 0.4・Cut 0.3
- 種 1 の 1.82 s: **25.1**（破片 0、GC0 1）: Weapons 15.0・SweepRun 12.8・RunCut 12.4・WeaponClash 8.3・Bepu 8.1・ContactClash 8.1・KernelBlow 7.5・ContactOther 6.1・KernelPrepare 4.9・KernelPrepareMiss 3.8・Snap 1.2・Control 1.0・KernelBlowMiss 1.0・DriveFighter 0.8・SnapStiffness 0.8・ApplyControl 0.7・FighterStanding 0.5・After 0.5・SweepSetup 0.5・SnapFind 0.4・ContactRepass 0.3・RunMass 0.3
- 種 1 の 13.13 s: **23.5**（破片 0、GC0 0）: Bepu 12.5・Weapons 9.3・SweepRun 7.9・RunCut 7.6・ContactOther 5.6・KernelBlow 4.2・KernelPrepare 3.4・KernelPrepareMiss 2.3・WeaponClash 2.3・ContactClash 2.3・Control 1.5・Perception 1.0・ContactRepass 0.7・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.6・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 2 の 5.17 s: **20.9**（破片 0、GC0 0）: Bepu 11.1・Control 9.5・DriveFighter 9.3・ApplyControl 9.3・FighterDown 9.1
- 種 2 の 1.77 s: **19.9**（破片 0、GC0 1）: Weapons 18.3・SweepRun 16.3・RunCut 15.7・ContactOther 11.8・KernelBlow 10.1・KernelPrepare 5.6・WeaponClash 4.7・ContactClash 4.7・KernelPrepareMiss 4.7・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.8・Cut 0.6・Control 0.6・Snap 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3・SnapStiffness 0.3
- 種 1 の 12.37 s: **19.6**（破片 0、GC0 0）: Weapons 17.6・SweepRun 15.6・RunCut 15.2・ContactOther 8.9・KernelBlow 8.4・WeaponClash 7.1・ContactClash 7.0・KernelPrepare 6.7・KernelPrepareMiss 4.9・KernelBlowMiss 1.3・ContactRepass 0.8・Bepu 0.8・Snap 0.8・SnapFind 0.7・Control 0.6・SweepSetup 0.6・FighterSplit 0.4・ContactSelf 0.4・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4
- 種 1 の 12.38 s: **18.1**（破片 0、GC0 0）: Weapons 16.4・SweepRun 14.5・RunCut 14.2・WeaponClash 8.2・ContactClash 8.1・KernelBlow 7.8・ContactOther 6.5・KernelPrepare 6.3・KernelPrepareMiss 4.4・ContactRepass 1.2・KernelBlowMiss 1.0・SweepSetup 0.9・Bepu 0.8・Snap 0.7・SnapFind 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・ContactSelf 0.3

