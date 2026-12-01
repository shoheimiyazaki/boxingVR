## perf katana（2026-12-01 11:00、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.1 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.89 | 1.72 | 9.48 | 13.30 | 76.21 | 0.3% | 430 / 3 |
| 物理（隠した切り替えを除く） | 2.88 | 1.72 | 9.47 | 13.26 | 27.01 | 0.3% | |
| 隠した切り替え（1 回、暗転の間） | 76.21 | | | | 76.21 | | |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.430 | 14.9% | 0.78 | 0.82 | 3.50 |
| 　Perception | 0.111 | 3.8% | 0.27 | 0.28 | 1.26 |
| 　BotRead | 0.015 | 0.5% | 0.02 | 0.02 | 0.13 |
| 　DriveFighter | 0.291 | 10.1% | 0.46 | 0.50 | 3.39 |
| 　ApplyControl | 0.284 | 9.8% | 0.45 | 0.49 | 1.69 |
| 　FighterStamina | 0.046 | 1.6% | 0.10 | 0.13 | 1.37 |
| 　FighterStanding | 0.179 | 6.2% | 0.29 | 0.29 | 0.60 |
| 　FighterDown | 0.029 | 1.0% | 0.00 | 0.01 | 0.18 |
| 　ControlTail | 0.011 | 0.4% | 0.02 | 0.02 | 0.21 |
| PreBepu | 0.019 | 0.7% | 0.03 | 0.03 | 0.35 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.06 |
| Bepu | 0.508 | 17.6% | 0.98 | 1.19 | 9.26 |
| CanvasImpacts | 0.007 | 0.3% | 0.01 | 0.01 | 0.40 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.07 |
| Weapons | 1.845 | 63.7% | 13.11 | 14.36 | 25.27 |
| 　MayTouch | 0.044 | 1.5% | 0.09 | 0.09 | 0.22 |
| 　SweepSetup | 0.141 | 4.9% | 0.73 | 0.93 | 9.58 |
| 　SetupRelative | 0.043 | 1.5% | 0.11 | 0.11 | 0.17 |
| 　SetupFar | 0.023 | 0.8% | 0.09 | 0.09 | 0.14 |
| 　SweepRun | 1.452 | 50.2% | 11.15 | 12.31 | 23.88 |
| 　RunCut | 1.416 | 48.9% | 10.78 | 11.83 | 23.19 |
| 　RunMass | 0.028 | 1.0% | 0.34 | 0.43 | 1.11 |
| 　Snap | 0.090 | 3.1% | 0.71 | 0.59 | 5.96 |
| 　SnapStiffness | 0.012 | 0.4% | 0.11 | 0.12 | 3.58 |
| 　SnapFind | 0.076 | 2.6% | 0.47 | 0.47 | 0.85 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.00 | 5.55 |
| 　Bend | 0.005 | 0.2% | 0.03 | 0.04 | 0.54 |
| 　Cut | 0.015 | 0.5% | 0.10 | 0.13 | 0.62 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.05 | 0.29 |
| 　WeaponClash | 0.463 | 16.0% | 4.40 | 4.88 | 14.97 |
| 　ClashAfter | 0.001 | 0.0% | 0.05 | 0.02 | 1.30 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.435 | 15.0% | 0.87 | 0.84 | 5.20 |
| 　ContactOther | 0.720 | 24.9% | 6.60 | 7.47 | 21.45 |
| 　ContactRepass | 0.118 | 4.1% | 0.92 | 0.84 | 2.20 |
| 　ContactClash | 0.448 | 15.5% | 4.32 | 4.82 | 14.89 |
| Disconnect | 0.002 | 0.1% | 0.05 | 0.08 | 0.81 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.036 | 1.2% | 0.51 | 0.75 | 10.08 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.05 |
| PostStep | 0.033 | 1.1% | 1.59 | 3.15 | 74.76 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.03 | 0.09 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.016 | 0.6% | 1.56 | 3.12 | 74.76 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.65 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　RoundBodies | 0.012 | 0.4% | 1.24 | 2.48 | 59.47 |
| 　BodyGrid | 0.006 | 0.2% | 0.63 | 1.26 | 30.18 |
| 　BodyRigid | 0.001 | 0.0% | 0.07 | 0.14 | 3.28 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.35 | 8.34 |
| 　BodyBridges | 0.004 | 0.1% | 0.36 | 0.73 | 17.52 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.57 | 13.79 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.23 |
| 　KernelPrepare | 0.778 | 26.9% | 4.71 | 4.74 | 7.50 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.05 |
| 　KernelBlow | 0.629 | 21.7% | 6.01 | 7.04 | 18.90 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelPrepareMiss | 0.617 | 21.3% | 3.57 | 3.55 | 7.14 |
| 　KernelBlowMiss | 0.121 | 4.2% | 0.84 | 0.96 | 2.37 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 3.0 | 2.8 / 3.0 | 4% | 0.435 / 0.84 | 6% |
| 相手の体（最初の掃き） | 15.8 / 22.4 | 7.1 / 44.3 | 56% | 0.720 / 7.47 | 53% |
| 掃き直し（2 回目以降） | 1.2 / 2.8 | 2.0 / 13.0 | 17% | 0.118 / 0.84 | 6% |
| 武器どうし | 12.1 / 18.0 | 4.0 / 18.6 | 24% | 0.448 / 4.82 | 35% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 81、Candidates 11120 / 72983、ScanSamples 182 / 1026、ChunksTested 208 / 1343、BridgeCells 0 / 0、FilledRebuildCells 825 / 49805、BeamRebuildCells 310 / 2889、DistanceRebuildCells 270 / 3782、ChunksCleared 274 / 2202、NearSweepsSelf 3 / 4、NearSweepsOther 7 / 43、NearSweepsRepass 2 / 15、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 22、CallsRepass 1 / 3、CallsClash 12 / 17

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **76.2**（破片 0、GC0 7）: PostStep 74.8・PostRound 74.8・RoundBodies 59.5・BodyGrid 30.2・BodyBridges 17.5・RoundArm 13.8・BodyParts 8.3・BodyRigid 3.3・RoundWorld 0.6・Bepu 0.6・Weapons 0.4・Control 0.4・ContactSelf 0.3・DriveFighter 0.3
- 種 2 の 1.78 s: **27.0**（破片 0、GC0 0）: Weapons 25.3・SweepRun 23.9・RunCut 23.2・ContactOther 21.5・KernelBlow 18.9・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.7・Control 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapFind 0.4・Cut 0.3・Perception 0.3
- 種 1 の 12.33 s: **25.4**（破片 0、GC0 1）: Weapons 23.0・WeaponClash 15.0・ContactClash 14.9・SweepRun 13.0・RunCut 12.7・SweepSetup 8.5・KernelPrepare 6.4・KernelBlow 6.2・ContactOther 5.5・KernelPrepareMiss 4.9・ContactRepass 1.7・KernelBlowMiss 1.0・Snap 0.9・Disconnect 0.8・Bepu 0.8・SnapFind 0.7・Control 0.6・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 25.72 s: **21.5**（破片 2、GC0 1）: Weapons 10.9・SweepRun 9.7・Bepu 9.3・RunCut 8.9・ContactOther 8.2・KernelBlow 4.8・KernelPrepare 4.0・KernelPrepareMiss 3.5・WeaponClash 1.7・ContactClash 1.7・Control 1.2・KernelBlowMiss 0.8・RunMass 0.7・Perception 0.7・SweepSetup 0.5・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 20.23 s: **20.8**（破片 2、GC0 1）: Weapons 15.5・SweepRun 12.3・RunCut 11.7・KernelBlow 9.4・ContactOther 6.8・ContactSelf 3.9・WeaponClash 3.8・ContactClash 3.7・FighterSplit 2.4・KernelPrepare 2.2・Bepu 1.6・Snap 1.1・KernelPrepareMiss 1.1・Control 1.1・SweepSetup 1.0・SnapFind 0.8・DriveFighter 0.8・ApplyControl 0.8・RunMass 0.6・FighterStanding 0.5・KernelBlowMiss 0.5
- 種 2 の 1.77 s: **20.7**（破片 0、GC0 1）: Weapons 17.9・SweepRun 16.2・RunCut 15.7・ContactOther 11.8・KernelBlow 10.1・KernelPrepare 5.6・WeaponClash 4.7・KernelPrepareMiss 4.6・ContactClash 4.6・KernelBlowMiss 2.0・Control 1.9・DriveFighter 1.7・ApplyControl 1.7・FighterStamina 1.4・ContactRepass 0.9・Bepu 0.8・Snap 0.6・RunMass 0.5・Cut 0.4・SweepSetup 0.3・SnapStiffness 0.3
- 種 2 の 20.15 s: **19.8**（破片 1、GC0 0）: FighterSplit 10.1・Weapons 7.4・SweepRun 6.2・RunCut 5.9・ContactOther 4.4・KernelPrepare 3.0・KernelBlow 2.9・KernelPrepareMiss 2.6・WeaponClash 1.2・ContactClash 1.2・Control 1.2・Bepu 1.0・DriveFighter 0.9・ApplyControl 0.8・KernelBlowMiss 0.8・ContactSelf 0.8・ContactRepass 0.7・FighterStanding 0.6・SweepSetup 0.4
- 種 1 の 12.38 s: **19.1**（破片 0、GC0 0）: Weapons 17.5・SweepRun 15.3・RunCut 15.1・KernelBlow 8.3・WeaponClash 8.2・ContactClash 8.1・ContactOther 7.1・KernelPrepare 6.7・KernelPrepareMiss 4.7・ContactRepass 1.4・KernelBlowMiss 1.1・SweepSetup 0.9・Snap 0.8・Bepu 0.7・SnapFind 0.7・Control 0.5・ContactSelf 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.35 s: **18.2**（破片 0、GC0 0）: Weapons 16.4・SweepRun 14.4・RunCut 13.9・KernelBlow 8.5・ContactOther 7.7・WeaponClash 7.5・ContactClash 7.4・KernelPrepare 5.3・KernelPrepareMiss 3.9・KernelBlowMiss 1.6・Bepu 0.8・Snap 0.8・SweepSetup 0.6・SnapFind 0.6・Control 0.6・ContactSelf 0.4・DriveFighter 0.4・FighterSplit 0.4・ApplyControl 0.4・RunMass 0.4・ContactRepass 0.3
- 種 1 の 12.40 s: **18.0**（破片 0、GC0 0）: Weapons 16.0・SweepRun 14.3・RunCut 14.0・WeaponClash 8.4・ContactClash 8.3・KernelBlow 7.9・ContactOther 6.7・KernelPrepare 6.1・KernelPrepareMiss 4.4・KernelBlowMiss 1.2・Bepu 1.0・Snap 0.8・Control 0.7・SnapFind 0.6・SweepSetup 0.5・DriveFighter 0.5・ApplyControl 0.4・ContactSelf 0.3・FighterStanding 0.3

