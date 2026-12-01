## perf katana（2026-12-01 09:35、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.2 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.27 | 1.99 | 10.48 | 15.32 | 89.40 | 0.7% | 438 / 8 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.546 | 16.7% | 1.42 | 1.76 | 10.82 |
| 　Perception | 0.144 | 4.4% | 0.54 | 0.69 | 9.67 |
| 　BotRead | 0.022 | 0.7% | 0.05 | 0.05 | 0.72 |
| 　DriveFighter | 0.362 | 11.1% | 0.80 | 0.98 | 9.89 |
| 　ApplyControl | 0.352 | 10.8% | 0.78 | 0.96 | 9.88 |
| 　FighterStamina | 0.056 | 1.7% | 0.10 | 0.10 | 1.40 |
| 　FighterStanding | 0.220 | 6.7% | 0.39 | 0.38 | 0.93 |
| 　FighterDown | 0.035 | 1.1% | 0.20 | 0.41 | 9.65 |
| 　ControlTail | 0.015 | 0.4% | 0.03 | 0.03 | 0.80 |
| PreBepu | 0.024 | 0.7% | 0.04 | 0.04 | 0.38 |
| 　Remember | 0.011 | 0.3% | 0.02 | 0.02 | 0.07 |
| Bepu | 0.596 | 18.2% | 1.87 | 2.74 | 14.45 |
| CanvasImpacts | 0.013 | 0.4% | 0.02 | 0.02 | 9.42 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.21 |
| Weapons | 1.979 | 60.6% | 14.27 | 14.40 | 25.57 |
| 　MayTouch | 0.047 | 1.4% | 0.09 | 0.08 | 0.30 |
| 　SweepSetup | 0.160 | 4.9% | 0.78 | 0.91 | 10.05 |
| 　SetupRelative | 0.050 | 1.5% | 0.15 | 0.16 | 2.39 |
| 　SetupFar | 0.026 | 0.8% | 0.10 | 0.09 | 0.33 |
| 　SweepRun | 1.526 | 46.7% | 11.65 | 11.41 | 24.04 |
| 　RunCut | 1.487 | 45.5% | 11.26 | 10.93 | 23.34 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.031 | 0.9% | 0.34 | 0.42 | 1.24 |
| 　Snap | 0.099 | 3.0% | 0.98 | 1.18 | 12.88 |
| 　SnapStiffness | 0.018 | 0.6% | 0.45 | 0.71 | 12.69 |
| 　SnapFind | 0.078 | 2.4% | 0.52 | 0.45 | 0.93 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.89 |
| 　Bend | 0.006 | 0.2% | 0.05 | 0.05 | 1.36 |
| 　Cut | 0.021 | 0.6% | 0.20 | 0.23 | 1.23 |
| 　Debris | 0.005 | 0.2% | 0.12 | 0.18 | 2.13 |
| 　WeaponClash | 0.509 | 15.6% | 5.24 | 5.29 | 15.47 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.14 | 2.05 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　ContactSelf | 0.455 | 13.9% | 0.69 | 0.75 | 6.43 |
| 　ContactOther | 0.763 | 23.4% | 7.05 | 7.18 | 21.50 |
| 　ContactRepass | 0.119 | 3.7% | 0.78 | 0.67 | 2.19 |
| 　ContactClash | 0.490 | 15.0% | 5.10 | 5.11 | 15.39 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.22 | 4.40 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.046 | 1.4% | 0.48 | 0.75 | 9.84 |
| After | 0.010 | 0.3% | 0.04 | 0.05 | 0.56 |
| PostStep | 0.040 | 1.2% | 1.88 | 3.70 | 87.89 |
| 　PostDebris | 0.019 | 0.6% | 0.04 | 0.04 | 0.24 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.22 |
| 　PostRound | 0.020 | 0.6% | 1.83 | 3.66 | 87.89 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.65 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.34 |
| 　RoundBodies | 0.015 | 0.5% | 1.50 | 3.01 | 72.16 |
| 　BodyGrid | 0.008 | 0.3% | 0.84 | 1.69 | 40.45 |
| 　BodyRigid | 0.001 | 0.0% | 0.11 | 0.21 | 5.16 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.35 | 8.38 |
| 　BodyBridges | 0.004 | 0.1% | 0.37 | 0.75 | 17.99 |
| 　RoundArm | 0.003 | 0.1% | 0.30 | 0.60 | 14.34 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　KernelPrepare | 0.790 | 24.2% | 4.67 | 4.10 | 7.21 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.02 | 0.11 |
| 　KernelBlow | 0.685 | 21.0% | 6.52 | 6.77 | 18.94 |
| 　FinishReplay | 0.003 | 0.1% | 0.03 | 0.04 | 0.25 |
| 　KernelPrepareMiss | 0.625 | 19.1% | 3.49 | 3.10 | 6.72 |
| 　KernelBlowMiss | 0.125 | 3.8% | 0.80 | 0.81 | 2.19 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.7 | 2.8 / 2.3 | 3% | 0.455 / 0.75 | 5% |
| 相手の体（最初の掃き） | 15.8 / 17.8 | 7.1 / 37.8 | 56% | 0.763 / 7.18 | 52% |
| 掃き直し（2 回目以降） | 1.2 / 2.4 | 2.0 / 11.2 | 16% | 0.119 / 0.67 | 5% |
| 武器どうし | 12.1 / 12.8 | 4.0 / 16.6 | 24% | 0.490 / 5.11 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 76、Candidates 11120 / 69571、ScanSamples 182 / 933、ChunksTested 208 / 1197、BridgeCells 0 / 0、FilledRebuildCells 825 / 39695、BeamRebuildCells 310 / 8090、DistanceRebuildCells 270 / 3792、ChunksCleared 274 / 2098、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 41、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 19、CallsRepass 1 / 3、CallsClash 12 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **89.4**（破片 0、GC0 8）: PostStep 87.9・PostRound 87.9・RoundBodies 72.2・BodyGrid 40.5・BodyBridges 18.0・RoundArm 14.3・BodyParts 8.4・BodyRigid 5.2・RoundWorld 0.6・Weapons 0.6・Bepu 0.5・Control 0.4・RoundSpawn 0.3・ContactSelf 0.3
- 種 1 の 12.33 s: **28.9**（破片 0、GC0 1）: Weapons 22.6・WeaponClash 14.7・ContactClash 14.3・SweepRun 13.1・RunCut 12.8・SweepSetup 7.7・KernelPrepare 6.5・KernelBlow 6.2・ContactOther 5.4・KernelPrepareMiss 5.0・Disconnect 4.4・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 1.0・Bepu 0.9・SnapFind 0.7・Control 0.7・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・ClashAfter 0.4・Debris 0.4・RunMass 0.3
- 種 2 の 1.78 s: **27.5**（破片 0、GC0 0）: Weapons 25.6・SweepRun 24.0・RunCut 23.3・ContactOther 21.5・KernelBlow 18.9・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 2.0・ContactRepass 1.2・Control 0.8・Bepu 0.8・RunMass 0.6・DriveFighter 0.5・ApplyControl 0.4・Snap 0.4・SweepSetup 0.4・Cut 0.4・SnapFind 0.4・Perception 0.3・FighterStanding 0.3
- 種 1 の 1.82 s: **26.9**（破片 0、GC0 0）: Weapons 15.8・SweepRun 13.2・RunCut 12.8・WeaponClash 8.9・Bepu 8.7・ContactClash 8.6・KernelBlow 7.9・ContactOther 6.2・KernelPrepare 4.9・KernelPrepareMiss 3.8・Control 1.3・Snap 1.3・KernelBlowMiss 1.1・DriveFighter 1.0・ApplyControl 1.0・SnapStiffness 0.8・FighterStanding 0.7・After 0.6・SweepSetup 0.5・SnapFind 0.4・ContactRepass 0.3・FighterSplit 0.3・RunMass 0.3
- 種 1 の 13.13 s: **25.7**（破片 0、GC0 0）: Bepu 14.5・Weapons 9.4・SweepRun 7.9・RunCut 7.6・ContactOther 5.6・KernelBlow 4.1・KernelPrepare 3.4・KernelPrepareMiss 2.4・WeaponClash 2.3・ContactClash 2.3・Control 1.5・Perception 1.0・ContactRepass 0.7・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4
- 種 2 の 25.72 s: **24.2**（破片 2、GC0 0）: Bepu 11.5・Weapons 11.2・SweepRun 10.0・RunCut 9.3・ContactOther 8.3・KernelBlow 5.0・KernelPrepare 4.2・KernelPrepareMiss 3.7・WeaponClash 1.8・ContactClash 1.8・Control 1.3・KernelBlowMiss 0.8・Perception 0.8・RunMass 0.7・DriveFighter 0.5・ApplyControl 0.5・ContactRepass 0.5・SweepSetup 0.4・FighterStanding 0.3
- 種 2 の 5.17 s: **21.7**（破片 0、GC0 0）: Bepu 11.4・Control 10.0・DriveFighter 9.9・ApplyControl 9.9・FighterDown 9.6
- 種 1 の 6.02 s: **21.0**（破片 0、GC0 1）: Weapons 18.1・SweepRun 15.0・RunCut 14.4・KernelBlow 12.4・ContactOther 11.0・ContactSelf 5.8・KernelPrepare 1.9・Control 1.4・KernelPrepareMiss 1.3・SweepSetup 0.9・Bepu 0.8・DriveFighter 0.8・ApplyControl 0.8・Cut 0.7・Bend 0.6・FighterStanding 0.6・Snap 0.5・FighterSplit 0.5・Perception 0.5・KernelBlowMiss 0.5・RunMass 0.5・SnapFind 0.4
- 種 1 の 1.80 s: **20.6**（破片 0、GC0 1）: Weapons 18.1・SweepRun 12.4・RunCut 11.7・WeaponClash 9.4・ContactOther 8.1・KernelBlow 7.6・ContactClash 7.3・KernelPrepare 4.1・KernelPrepareMiss 3.5・Debris 2.1・ClashAfter 2.1・Control 1.2・KernelBlowMiss 1.2・Bepu 1.1・Snap 1.0・DriveFighter 0.8・ApplyControl 0.8・SnapStiffness 0.7・RunMass 0.6・FighterStanding 0.6・Cut 0.4・SweepSetup 0.3
- 種 2 の 1.77 s: **20.3**（破片 0、GC0 1）: Weapons 18.7・SweepRun 16.6・RunCut 16.0・ContactOther 12.0・KernelBlow 10.2・KernelPrepare 5.8・WeaponClash 4.9・ContactClash 4.9・KernelPrepareMiss 4.8・KernelBlowMiss 2.1・ContactRepass 0.9・Bepu 0.8・Cut 0.7・Control 0.6・Snap 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapStiffness 0.3

