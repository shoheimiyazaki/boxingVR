## perf katana（2026-12-01 08:46、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.9 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.22 | 1.69 | 10.89 | 17.21 | 107.87 | 1.3% | 436 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.483 | 15.0% | 1.83 | 2.29 | 11.33 |
| 　Perception | 0.121 | 3.8% | 0.54 | 0.77 | 9.92 |
| 　BotRead | 0.020 | 0.6% | 0.10 | 0.10 | 0.77 |
| 　DriveFighter | 0.328 | 10.2% | 1.15 | 1.38 | 10.49 |
| 　ApplyControl | 0.318 | 9.9% | 1.13 | 1.36 | 10.47 |
| 　FighterStamina | 0.051 | 1.6% | 0.14 | 0.15 | 2.57 |
| 　FighterStanding | 0.207 | 6.4% | 0.67 | 0.68 | 1.72 |
| 　FighterDown | 0.027 | 0.8% | 0.21 | 0.43 | 10.24 |
| 　ControlTail | 0.011 | 0.3% | 0.03 | 0.03 | 0.84 |
| PreBepu | 0.019 | 0.6% | 0.05 | 0.05 | 0.53 |
| 　Remember | 0.009 | 0.3% | 0.02 | 0.02 | 0.21 |
| Bepu | 0.587 | 18.3% | 2.45 | 3.23 | 13.51 |
| CanvasImpacts | 0.012 | 0.4% | 0.03 | 0.03 | 9.08 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.05 |
| Weapons | 2.010 | 62.5% | 15.35 | 16.33 | 26.92 |
| 　MayTouch | 0.044 | 1.4% | 0.07 | 0.07 | 0.33 |
| 　SweepSetup | 0.143 | 4.4% | 0.84 | 0.88 | 10.47 |
| 　SetupRelative | 0.039 | 1.2% | 0.10 | 0.09 | 0.17 |
| 　SetupFar | 0.025 | 0.8% | 0.10 | 0.10 | 0.31 |
| 　SweepRun | 1.590 | 49.4% | 12.72 | 13.31 | 24.61 |
| 　RunCut | 1.548 | 48.1% | 12.37 | 12.89 | 23.93 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.032 | 1.0% | 0.29 | 0.35 | 1.57 |
| 　Snap | 0.096 | 3.0% | 1.02 | 1.30 | 15.25 |
| 　SnapStiffness | 0.018 | 0.5% | 0.55 | 0.88 | 15.02 |
| 　SnapFind | 0.076 | 2.4% | 0.45 | 0.40 | 1.11 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.14 |
| 　Bend | 0.007 | 0.2% | 0.09 | 0.12 | 2.27 |
| 　Cut | 0.023 | 0.7% | 0.19 | 0.22 | 2.17 |
| 　Debris | 0.005 | 0.1% | 0.11 | 0.16 | 2.08 |
| 　WeaponClash | 0.512 | 15.9% | 5.75 | 5.98 | 23.20 |
| 　ClashAfter | 0.003 | 0.1% | 0.08 | 0.12 | 2.01 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　ContactSelf | 0.469 | 14.6% | 0.82 | 0.73 | 6.66 |
| 　ContactOther | 0.786 | 24.5% | 7.51 | 8.43 | 22.20 |
| 　ContactRepass | 0.118 | 3.7% | 0.80 | 0.72 | 2.32 |
| 　ContactClash | 0.494 | 15.4% | 5.63 | 5.82 | 23.12 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.22 | 4.73 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.34 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| FighterSplit | 0.041 | 1.3% | 0.21 | 0.21 | 8.26 |
| After | 0.005 | 0.2% | 0.03 | 0.04 | 0.52 |
| PostStep | 0.047 | 1.4% | 2.29 | 4.50 | 106.73 |
| 　PostDebris | 0.022 | 0.7% | 0.06 | 0.05 | 0.16 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.023 | 0.7% | 2.23 | 4.45 | 106.73 |
| 　RoundWorld | 0.000 | 0.0% | 0.02 | 0.04 | 0.89 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.39 |
| 　RoundBodies | 0.019 | 0.6% | 1.86 | 3.73 | 89.48 |
| 　BodyGrid | 0.007 | 0.2% | 0.68 | 1.36 | 32.72 |
| 　BodyRigid | 0.001 | 0.0% | 0.10 | 0.20 | 4.89 |
| 　BodyParts | 0.002 | 0.1% | 0.20 | 0.40 | 9.59 |
| 　BodyBridges | 0.009 | 0.3% | 0.88 | 1.76 | 42.12 |
| 　RoundArm | 0.003 | 0.1% | 0.32 | 0.64 | 15.48 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.14 |
| 　KernelPrepare | 0.805 | 25.0% | 5.07 | 4.81 | 7.35 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelBlow | 0.732 | 22.7% | 7.23 | 8.02 | 19.67 |
| 　FinishReplay | 0.002 | 0.1% | 0.03 | 0.03 | 0.08 |
| 　KernelPrepareMiss | 0.639 | 19.9% | 3.97 | 3.83 | 7.11 |
| 　KernelBlowMiss | 0.112 | 3.5% | 0.67 | 0.69 | 1.98 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.6 | 2.8 / 2.1 | 3% | 0.469 / 0.73 | 5% |
| 相手の体（最初の掃き） | 15.8 / 16.0 | 7.1 / 36.6 | 55% | 0.786 / 8.43 | 54% |
| 掃き直し（2 回目以降） | 1.2 / 2.5 | 2.0 / 10.6 | 16% | 0.118 / 0.72 | 5% |
| 武器どうし | 12.1 / 10.8 | 4.0 / 17.2 | 26% | 0.494 / 5.82 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 71、Candidates 11120 / 66951、ScanSamples 182 / 865、ChunksTested 208 / 1069、BridgeCells 0 / 0、FilledRebuildCells 825 / 29046、BeamRebuildCells 310 / 8179、DistanceRebuildCells 270 / 7011、ChunksCleared 274 / 2193、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 38、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 17、CallsRepass 1 / 3、CallsClash 12 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **107.9**（破片 0、GC0 9）: PostStep 106.7・PostRound 106.7・RoundBodies 89.5・BodyBridges 42.1・BodyGrid 32.7・RoundArm 15.5・BodyParts 9.6・BodyRigid 4.9・RoundWorld 0.9・Bepu 0.5・RoundSpawn 0.4・Weapons 0.4・ContactSelf 0.3
- 種 1 の 1.82 s: **34.6**（破片 0、GC0 0）: Weapons 21.6・SweepRun 18.7・RunCut 18.3・KernelBlow 12.6・ContactOther 10.8・WeaponClash 10.1・ContactClash 9.9・Bepu 9.9・KernelPrepare 5.7・KernelPrepareMiss 4.5・Control 2.0・Snap 1.7・DriveFighter 1.5・ApplyControl 1.5・SnapStiffness 1.2・FighterStanding 1.1・KernelBlowMiss 1.0・SweepSetup 0.6・After 0.5・SnapFind 0.4・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 12.33 s: **34.2**（破片 0、GC0 1）: Weapons 26.9・WeaponClash 18.2・ContactClash 18.0・SweepRun 15.6・RunCut 14.8・SweepSetup 9.4・KernelBlow 7.6・KernelPrepare 7.0・ContactOther 6.1・KernelPrepareMiss 5.3・Disconnect 4.7・ContactRepass 1.8・Snap 1.3・KernelBlowMiss 1.2・Bepu 1.1・Control 0.9・SnapFind 0.7・ContactSelf 0.6・DriveFighter 0.5・SnapStiffness 0.5・ApplyControl 0.5・RunMass 0.5・Perception 0.3・FighterStanding 0.3
- 種 1 の 0.77 s: **28.3**（破片 0、GC0 1）: Weapons 23.4・WeaponClash 23.2・ContactClash 23.1・Snap 15.2・SnapStiffness 15.0・SweepRun 7.7・RunCut 7.7・KernelPrepare 7.2・KernelPrepareMiss 7.1・Control 2.4・Bepu 2.3・DriveFighter 1.9・ApplyControl 1.8・FighterStanding 1.3・KernelBlow 0.5
- 種 2 の 1.78 s: **27.7**（破片 0、GC0 0）: Weapons 25.9・SweepRun 24.6・RunCut 23.9・ContactOther 22.2・KernelBlow 19.7・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapFind 0.4・Perception 0.4
- 種 1 の 1.80 s: **26.7**（破片 0、GC0 1）: Weapons 21.6・SweepRun 16.6・RunCut 16.0・KernelBlow 11.3・WeaponClash 11.1・ContactOther 9.8・ContactClash 9.0・KernelPrepare 4.7・KernelPrepareMiss 4.0・Bepu 2.8・Control 2.1・Debris 2.1・ClashAfter 2.0・DriveFighter 1.5・ApplyControl 1.5・Snap 1.4・KernelBlowMiss 1.1・FighterStanding 1.1・SnapStiffness 1.1・SweepSetup 0.7・RunMass 0.6・Cut 0.4・Perception 0.3
- 種 1 の 6.02 s: **26.0**（破片 0、GC0 1）: Weapons 22.7・SweepRun 19.3・RunCut 18.7・KernelBlow 16.6・ContactOther 14.7・ContactSelf 6.6・KernelPrepare 2.0・Control 1.6・KernelPrepareMiss 1.3・Bepu 0.9・DriveFighter 0.9・ApplyControl 0.9・Bend 0.9・Cut 0.7・FighterStanding 0.6・FighterSplit 0.6・SweepSetup 0.6・Perception 0.5・Snap 0.5・RunMass 0.5・SnapFind 0.4・KernelBlowMiss 0.4
- 種 1 の 13.13 s: **25.4**（破片 0、GC0 1）: Bepu 13.5・Weapons 10.1・SweepRun 8.3・RunCut 7.9・ContactOther 5.8・KernelBlow 4.5・KernelPrepare 3.4・WeaponClash 2.4・ContactClash 2.3・KernelPrepareMiss 2.3・Control 1.5・Perception 1.1・ContactRepass 0.9・Snap 0.6・ContactSelf 0.6・KernelBlowMiss 0.6・SweepSetup 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4
- 種 1 の 1.90 s: **24.9**（破片 0、GC0 0）: Weapons 19.4・SweepRun 17.7・RunCut 17.7・ContactOther 12.7・KernelBlow 10.8・KernelPrepare 6.8・WeaponClash 5.6・KernelPrepareMiss 5.6・ContactClash 5.6・Bepu 2.9・Control 2.3・DriveFighter 1.6・ApplyControl 1.6・FighterStanding 1.2・KernelBlowMiss 0.7・Snap 0.6・ContactRepass 0.6・SnapFind 0.5・SweepSetup 0.4・Perception 0.4
- 種 2 の 5.17 s: **22.9**（破片 0、GC0 0）: Bepu 12.0・Control 10.6・DriveFighter 10.5・ApplyControl 10.5・FighterDown 10.2

