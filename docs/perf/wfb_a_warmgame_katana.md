## perf katana（2026-12-01 10:56、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.2 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.90 | 1.75 | 9.25 | 13.08 | 78.14 | 0.3% | 427 / 8 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.436 | 15.0% | 0.72 | 0.72 | 3.19 |
| 　Perception | 0.114 | 3.9% | 0.28 | 0.27 | 1.39 |
| 　BotRead | 0.015 | 0.5% | 0.02 | 0.02 | 0.27 |
| 　DriveFighter | 0.294 | 10.1% | 0.41 | 0.41 | 3.07 |
| 　ApplyControl | 0.287 | 9.9% | 0.40 | 0.40 | 0.84 |
| 　FighterStamina | 0.045 | 1.6% | 0.07 | 0.07 | 0.52 |
| 　FighterStanding | 0.181 | 6.2% | 0.28 | 0.27 | 0.60 |
| 　FighterDown | 0.029 | 1.0% | 0.00 | 0.00 | 0.29 |
| 　ControlTail | 0.011 | 0.4% | 0.02 | 0.02 | 0.22 |
| PreBepu | 0.020 | 0.7% | 0.03 | 0.03 | 0.46 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.06 |
| Bepu | 0.528 | 18.2% | 0.98 | 1.15 | 8.70 |
| CanvasImpacts | 0.008 | 0.3% | 0.01 | 0.01 | 0.41 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.04 |
| Weapons | 1.825 | 62.9% | 12.93 | 14.41 | 24.66 |
| 　MayTouch | 0.044 | 1.5% | 0.08 | 0.09 | 0.15 |
| 　SweepSetup | 0.142 | 4.9% | 0.69 | 0.92 | 10.06 |
| 　SetupRelative | 0.044 | 1.5% | 0.11 | 0.11 | 0.22 |
| 　SetupFar | 0.023 | 0.8% | 0.09 | 0.10 | 0.17 |
| 　SweepRun | 1.432 | 49.3% | 11.16 | 12.40 | 23.40 |
| 　RunCut | 1.398 | 48.1% | 10.79 | 12.04 | 22.72 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.028 | 1.0% | 0.34 | 0.32 | 1.02 |
| 　Snap | 0.089 | 3.1% | 0.61 | 0.61 | 4.21 |
| 　SnapStiffness | 0.012 | 0.4% | 0.14 | 0.13 | 3.46 |
| 　SnapFind | 0.075 | 2.6% | 0.46 | 0.48 | 0.87 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.51 |
| 　Bend | 0.004 | 0.2% | 0.03 | 0.02 | 0.44 |
| 　Cut | 0.014 | 0.5% | 0.09 | 0.09 | 0.56 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.04 | 0.22 |
| 　WeaponClash | 0.461 | 15.9% | 4.48 | 5.39 | 14.94 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.02 | 1.20 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.432 | 14.9% | 0.80 | 0.74 | 4.75 |
| 　ContactOther | 0.707 | 24.4% | 6.44 | 6.97 | 20.90 |
| 　ContactRepass | 0.116 | 4.0% | 0.91 | 1.01 | 2.16 |
| 　ContactClash | 0.446 | 15.3% | 4.43 | 5.33 | 14.85 |
| Disconnect | 0.002 | 0.1% | 0.04 | 0.08 | 0.86 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.038 | 1.3% | 0.43 | 0.22 | 7.11 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.19 |
| PostStep | 0.034 | 1.2% | 1.63 | 3.24 | 76.80 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.03 | 0.11 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.017 | 0.6% | 1.60 | 3.20 | 76.80 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.64 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　RoundBodies | 0.013 | 0.4% | 1.28 | 2.57 | 61.63 |
| 　BodyGrid | 0.007 | 0.2% | 0.68 | 1.36 | 32.53 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.13 | 3.02 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.34 | 8.27 |
| 　BodyBridges | 0.004 | 0.1% | 0.37 | 0.74 | 17.65 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.57 | 13.73 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.19 |
| 　KernelPrepare | 0.768 | 26.4% | 4.79 | 5.26 | 7.54 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.08 |
| 　KernelBlow | 0.620 | 21.3% | 5.93 | 6.71 | 18.47 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.02 | 0.06 |
| 　KernelPrepareMiss | 0.608 | 20.9% | 3.63 | 3.94 | 7.04 |
| 　KernelBlowMiss | 0.121 | 4.2% | 0.89 | 0.97 | 2.16 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 3.2 | 2.8 / 3.6 | 4% | 0.432 / 0.74 | 5% |
| 相手の体（最初の掃き） | 15.8 / 24.2 | 7.1 / 47.5 | 54% | 0.707 / 6.97 | 50% |
| 掃き直し（2 回目以降） | 1.2 / 3.2 | 2.0 / 15.7 | 18% | 0.116 / 1.01 | 7% |
| 武器どうし | 12.1 / 20.7 | 4.0 / 21.2 | 24% | 0.446 / 5.33 | 38% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 82、Candidates 11120 / 75456、ScanSamples 182 / 1082、ChunksTested 208 / 1426、BridgeCells 0 / 0、FilledRebuildCells 825 / 43245、BeamRebuildCells 310 / 1452、DistanceRebuildCells 270 / 3781、ChunksCleared 274 / 2333、NearSweepsSelf 3 / 4、NearSweepsOther 7 / 44、NearSweepsRepass 2 / 14、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 23、CallsRepass 1 / 3、CallsClash 12 / 17

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **78.1**（破片 0、GC0 6）: PostStep 76.8・PostRound 76.8・RoundBodies 61.6・BodyGrid 32.5・BodyBridges 17.6・RoundArm 13.7・BodyParts 8.3・BodyRigid 3.0・RoundWorld 0.6・Bepu 0.6・Weapons 0.4・Control 0.4・ContactSelf 0.3
- 種 2 の 1.78 s: **26.4**（破片 0、GC0 0）: Weapons 24.7・SweepRun 23.4・RunCut 22.7・ContactOther 20.9・KernelBlow 18.5・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.8・Control 0.7・RunMass 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapFind 0.3・Perception 0.3
- 種 1 の 12.33 s: **25.2**（破片 0、GC0 1）: Weapons 22.6・WeaponClash 14.9・ContactClash 14.9・SweepRun 12.7・RunCut 12.3・SweepSetup 8.6・KernelPrepare 6.3・KernelBlow 6.0・ContactOther 5.2・KernelPrepareMiss 4.8・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 0.9・Bepu 0.9・Disconnect 0.9・SnapFind 0.7・Control 0.6・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 25.72 s: **19.9**（破片 2、GC0 0）: Weapons 10.0・SweepRun 9.1・Bepu 8.7・RunCut 8.4・ContactOther 7.5・KernelBlow 4.5・KernelPrepare 3.9・KernelPrepareMiss 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.1・KernelBlowMiss 0.8・RunMass 0.6・Perception 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 2 の 1.77 s: **19.4**（破片 0、GC0 1）: Weapons 18.1・SweepRun 16.3・RunCut 15.8・ContactOther 12.1・KernelBlow 10.2・KernelPrepare 5.5・WeaponClash 4.7・ContactClash 4.6・KernelPrepareMiss 4.6・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.7・Snap 0.6・SweepSetup 0.6・Control 0.5・RunMass 0.5・Cut 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.38 s: **18.2**（破片 0、GC0 0）: Weapons 16.6・SweepRun 14.4・RunCut 14.2・WeaponClash 8.3・ContactClash 8.2・KernelBlow 7.9・ContactOther 6.5・KernelPrepare 6.2・KernelPrepareMiss 4.4・ContactRepass 1.2・SweepSetup 1.0・KernelBlowMiss 1.0・Snap 0.7・Bepu 0.7・SnapFind 0.6・Control 0.5・DriveFighter 0.3・ContactSelf 0.3・ApplyControl 0.3
- 種 1 の 12.43 s: **17.8**（破片 0、GC0 0）: Weapons 15.6・SweepRun 13.2・RunCut 12.7・WeaponClash 8.4・ContactClash 8.3・KernelBlow 6.4・KernelPrepare 6.2・ContactOther 5.6・KernelPrepareMiss 4.2・ContactRepass 1.2・Snap 1.0・SweepSetup 1.0・Bepu 0.9・SnapFind 0.8・Control 0.6・KernelBlowMiss 0.5・RunMass 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.37 s: **17.8**（破片 0、GC0 0）: Weapons 15.9・SweepRun 14.2・RunCut 13.8・ContactOther 8.0・KernelBlow 7.5・WeaponClash 6.5・ContactClash 6.4・KernelPrepare 6.2・KernelPrepareMiss 4.6・KernelBlowMiss 1.2・Bepu 0.8・Snap 0.8・ContactRepass 0.8・SnapFind 0.7・Control 0.6・SweepSetup 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4・ContactSelf 0.4・RunMass 0.3
- 種 2 の 23.53 s: **17.5**（破片 2、GC0 2）: Weapons 15.6・SweepRun 13.1・RunCut 13.0・KernelBlow 7.6・ContactOther 7.0・WeaponClash 6.9・ContactClash 6.8・KernelPrepare 5.2・KernelPrepareMiss 2.7・KernelBlowMiss 1.0・Bepu 0.9・ContactRepass 0.9・SweepSetup 0.8・Snap 0.8・Control 0.7・SnapFind 0.7・DriveFighter 0.5・ApplyControl 0.4・ContactSelf 0.3・FighterStanding 0.3
- 種 1 の 12.35 s: **17.4**（破片 0、GC0 0）: Weapons 15.3・SweepRun 13.6・RunCut 13.2・KernelBlow 7.9・WeaponClash 7.2・ContactClash 7.1・ContactOther 7.0・KernelPrepare 5.2・KernelPrepareMiss 3.8・KernelBlowMiss 1.4・Bepu 0.9・Snap 0.7・Control 0.7・SnapFind 0.6・ContactSelf 0.4・FighterSplit 0.4・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3・ContactRepass 0.3

