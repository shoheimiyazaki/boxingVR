## perf katana（2026-12-01 09:36、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.9 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.24 | 1.96 | 10.49 | 15.02 | 91.18 | 0.6% | 434 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.534 | 16.5% | 1.57 | 2.10 | 13.98 |
| 　Perception | 0.139 | 4.3% | 0.60 | 0.85 | 12.59 |
| 　BotRead | 0.020 | 0.6% | 0.10 | 0.13 | 1.67 |
| 　DriveFighter | 0.358 | 11.1% | 0.84 | 1.08 | 9.98 |
| 　ApplyControl | 0.347 | 10.7% | 0.82 | 1.05 | 9.97 |
| 　FighterStamina | 0.055 | 1.7% | 0.10 | 0.11 | 1.66 |
| 　FighterStanding | 0.218 | 6.7% | 0.42 | 0.44 | 0.98 |
| 　FighterDown | 0.034 | 1.0% | 0.20 | 0.41 | 9.74 |
| 　ControlTail | 0.014 | 0.4% | 0.03 | 0.03 | 0.25 |
| PreBepu | 0.024 | 0.7% | 0.05 | 0.04 | 0.41 |
| 　Remember | 0.011 | 0.3% | 0.02 | 0.02 | 0.18 |
| Bepu | 0.597 | 18.5% | 1.87 | 2.73 | 16.04 |
| CanvasImpacts | 0.013 | 0.4% | 0.02 | 0.02 | 9.74 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.18 |
| Weapons | 1.965 | 60.7% | 14.10 | 15.02 | 28.27 |
| 　MayTouch | 0.046 | 1.4% | 0.09 | 0.09 | 1.03 |
| 　SweepSetup | 0.152 | 4.7% | 0.79 | 0.98 | 10.30 |
| 　SetupRelative | 0.044 | 1.3% | 0.14 | 0.14 | 0.69 |
| 　SetupFar | 0.027 | 0.8% | 0.11 | 0.11 | 0.30 |
| 　SweepRun | 1.526 | 47.1% | 11.64 | 12.24 | 26.60 |
| 　RunCut | 1.487 | 45.9% | 11.28 | 11.88 | 25.81 |
| 　RunSeparate | 0.000 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　RunMass | 0.031 | 1.0% | 0.30 | 0.29 | 1.18 |
| 　Snap | 0.097 | 3.0% | 0.77 | 0.77 | 9.39 |
| 　SnapStiffness | 0.017 | 0.5% | 0.22 | 0.24 | 9.30 |
| 　SnapFind | 0.078 | 2.4% | 0.54 | 0.52 | 0.98 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.61 |
| 　Bend | 0.006 | 0.2% | 0.06 | 0.07 | 1.23 |
| 　Cut | 0.020 | 0.6% | 0.25 | 0.28 | 2.07 |
| 　Debris | 0.005 | 0.2% | 0.12 | 0.18 | 2.85 |
| 　WeaponClash | 0.499 | 15.4% | 4.94 | 5.35 | 14.43 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.15 | 2.75 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.453 | 14.0% | 0.67 | 0.68 | 4.83 |
| 　ContactOther | 0.764 | 23.6% | 7.09 | 7.53 | 23.73 |
| 　ContactRepass | 0.120 | 3.7% | 0.81 | 0.83 | 2.15 |
| 　ContactClash | 0.480 | 14.8% | 4.80 | 5.16 | 14.30 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.22 | 4.76 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.38 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| FighterSplit | 0.040 | 1.2% | 0.36 | 0.17 | 8.01 |
| After | 0.009 | 0.3% | 0.04 | 0.05 | 0.50 |
| PostStep | 0.040 | 1.2% | 1.92 | 3.79 | 89.85 |
| 　PostDebris | 0.018 | 0.6% | 0.04 | 0.04 | 0.20 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.18 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.020 | 0.6% | 1.87 | 3.75 | 89.85 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.66 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.37 |
| 　RoundBodies | 0.015 | 0.5% | 1.49 | 2.98 | 71.57 |
| 　BodyGrid | 0.008 | 0.3% | 0.83 | 1.66 | 39.84 |
| 　BodyRigid | 0.001 | 0.0% | 0.11 | 0.22 | 5.22 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.34 | 8.19 |
| 　BodyBridges | 0.004 | 0.1% | 0.38 | 0.76 | 18.14 |
| 　RoundArm | 0.004 | 0.1% | 0.35 | 0.70 | 16.81 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　KernelPrepare | 0.798 | 24.7% | 4.68 | 4.60 | 6.85 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelBlow | 0.677 | 20.9% | 6.53 | 7.20 | 20.94 |
| 　FinishReplay | 0.002 | 0.1% | 0.03 | 0.04 | 0.26 |
| 　KernelPrepareMiss | 0.633 | 19.5% | 3.46 | 3.41 | 6.43 |
| 　KernelBlowMiss | 0.124 | 3.8% | 0.84 | 0.90 | 2.59 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.8 | 2.8 / 2.7 | 4% | 0.453 / 0.68 | 5% |
| 相手の体（最初の掃き） | 15.8 / 17.7 | 7.1 / 36.6 | 53% | 0.764 / 7.53 | 53% |
| 掃き直し（2 回目以降） | 1.2 / 3.2 | 2.0 / 11.6 | 17% | 0.120 / 0.83 | 6% |
| 武器どうし | 12.1 / 12.5 | 4.0 / 18.0 | 26% | 0.480 / 5.16 | 36% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 72、Candidates 11120 / 67803、ScanSamples 182 / 891、ChunksTested 208 / 1241、BridgeCells 0 / 0、FilledRebuildCells 825 / 32920、BeamRebuildCells 310 / 1434、DistanceRebuildCells 270 / 3709、ChunksCleared 274 / 2142、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 38、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 19、CallsRepass 1 / 3、CallsClash 12 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **91.2**（破片 0、GC0 7）: PostStep 89.8・PostRound 89.8・RoundBodies 71.6・BodyGrid 39.8・BodyBridges 18.1・RoundArm 16.8・BodyParts 8.2・BodyRigid 5.2・RoundWorld 0.7・Bepu 0.5・Weapons 0.4・RoundSpawn 0.4・Control 0.4・ContactSelf 0.3
- 種 2 の 1.78 s: **30.3**（破片 0、GC0 0）: Weapons 28.3・SweepRun 26.6・RunCut 25.8・ContactOther 23.7・KernelBlow 20.9・KernelPrepare 4.8・KernelPrepareMiss 4.1・WeaponClash 2.6・ContactClash 2.6・KernelBlowMiss 2.2・ContactRepass 1.3・Control 0.9・Bepu 0.9・RunMass 0.7・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.5・Snap 0.5・SnapFind 0.4・Cut 0.4・Perception 0.3・FighterStanding 0.3
- 種 1 の 13.13 s: **29.0**（破片 0、GC0 0）: Bepu 16.0・Weapons 10.8・SweepRun 9.0・RunCut 8.7・ContactOther 6.2・KernelBlow 4.6・KernelPrepare 4.1・KernelPrepareMiss 2.9・WeaponClash 2.9・ContactClash 2.8・Control 1.7・Perception 1.1・ContactRepass 0.7・Snap 0.7・KernelBlowMiss 0.6・SnapFind 0.6・ContactSelf 0.5・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.3
- 種 1 の 12.33 s: **28.8**（破片 0、GC0 1）: Weapons 22.4・WeaponClash 14.4・ContactClash 14.3・SweepRun 12.8・RunCut 12.4・SweepSetup 8.3・KernelPrepare 6.4・KernelBlow 6.0・ContactOther 5.5・KernelPrepareMiss 4.9・Disconnect 4.8・ContactRepass 1.7・KernelBlowMiss 1.0・Snap 0.9・Bepu 0.8・SnapFind 0.7・Control 0.6・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 1 の 1.82 s: **26.9**（破片 0、GC0 0）: Weapons 15.5・SweepRun 13.2・RunCut 12.8・Bepu 9.2・WeaponClash 8.7・ContactClash 8.5・KernelBlow 7.8・ContactOther 6.2・KernelPrepare 4.9・KernelPrepareMiss 3.8・Snap 1.2・Control 1.2・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・SnapStiffness 0.8・FighterStanding 0.6・SweepSetup 0.5・After 0.5・SnapFind 0.5・ContactRepass 0.3・RunMass 0.3・FighterSplit 0.3
- 種 1 の 1.80 s: **23.3**（破片 0、GC0 1）: Weapons 20.1・SweepRun 14.4・RunCut 13.6・WeaponClash 11.3・KernelBlow 8.8・ContactClash 8.5・ContactOther 8.1・KernelPrepare 4.7・KernelPrepareMiss 3.9・Debris 2.8・ClashAfter 2.8・Control 1.6・KernelBlowMiss 1.4・Bepu 1.3・Snap 1.2・DriveFighter 1.1・ApplyControl 1.1・SnapStiffness 0.9・SweepSetup 0.8・RunMass 0.7・FighterStanding 0.7・Cut 0.4・Perception 0.3・SnapFind 0.3
- 種 1 の 4.98 s: **22.9**（破片 0、GC0 0）: Control 14.0・Perception 12.6・Weapons 7.8・SweepRun 6.2・RunCut 5.3・ContactOther 5.0・KernelBlow 3.2・KernelPrepare 2.1・KernelPrepareMiss 1.6・WeaponClash 1.0・ContactClash 1.0・ContactSelf 0.9・RunMass 0.9・Bepu 0.8・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.5・BotRead 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4・ContactRepass 0.3
- 種 1 の 2.40 s: **21.8**（破片 0、GC0 0）: Weapons 18.0・SweepRun 12.6・RunCut 12.3・ContactOther 10.2・KernelBlow 6.5・KernelPrepare 5.4・WeaponClash 4.8・ContactClash 4.7・KernelPrepareMiss 3.5・Control 2.1・Snap 1.9・DriveFighter 1.5・SweepSetup 1.4・ApplyControl 1.4・Bepu 1.4・ContactRepass 1.2・SnapFind 1.0・FighterStanding 1.0・SnapStiffness 0.9・SetupRelative 0.7・Cut 0.5・ContactSelf 0.5・Perception 0.4・KernelBlowMiss 0.4
- 種 2 の 5.17 s: **21.5**（破片 0、GC0 0）: Bepu 11.1・Control 10.1・DriveFighter 10.0・ApplyControl 10.0・FighterDown 9.7
- 種 2 の 25.72 s: **21.5**（破片 2、GC0 1）: Weapons 10.3・Bepu 9.9・SweepRun 9.2・RunCut 8.5・ContactOther 7.8・KernelBlow 4.6・KernelPrepare 3.9・KernelPrepareMiss 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.1・KernelBlowMiss 0.8・RunMass 0.7・Perception 0.6・SweepSetup 0.5・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4

