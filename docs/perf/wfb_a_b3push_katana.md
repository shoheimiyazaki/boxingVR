## perf katana（2026-12-01 11:05、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.2 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.89 | 1.73 | 9.35 | 13.43 | 80.03 | 0.2% | 425 / 3 |
| 物理（隠した切り替えを除く） | 2.88 | 1.73 | 9.35 | 13.29 | 27.77 | 0.2% | |
| 隠した切り替え（1 回、暗転の間） | 80.03 | | | | 80.03 | | |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.428 | 14.8% | 0.72 | 0.72 | 2.90 |
| 　Perception | 0.110 | 3.8% | 0.28 | 0.26 | 1.06 |
| 　BotRead | 0.015 | 0.5% | 0.02 | 0.02 | 0.15 |
| 　DriveFighter | 0.290 | 10.0% | 0.40 | 0.41 | 2.79 |
| 　ApplyControl | 0.283 | 9.8% | 0.39 | 0.40 | 0.83 |
| 　FighterStamina | 0.045 | 1.5% | 0.07 | 0.07 | 0.38 |
| 　FighterStanding | 0.179 | 6.2% | 0.27 | 0.28 | 0.50 |
| 　FighterDown | 0.029 | 1.0% | 0.00 | 0.00 | 0.19 |
| 　ControlTail | 0.011 | 0.4% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.019 | 0.7% | 0.03 | 0.03 | 0.31 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.17 |
| Bepu | 0.503 | 17.4% | 0.97 | 1.18 | 9.63 |
| CanvasImpacts | 0.007 | 0.3% | 0.01 | 0.01 | 0.41 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.20 |
| Weapons | 1.848 | 63.9% | 12.98 | 14.17 | 25.96 |
| 　MayTouch | 0.044 | 1.5% | 0.08 | 0.08 | 0.16 |
| 　SweepSetup | 0.155 | 5.3% | 0.73 | 0.95 | 9.57 |
| 　SetupRelative | 0.057 | 2.0% | 0.16 | 0.16 | 0.35 |
| 　SetupFar | 0.023 | 0.8% | 0.09 | 0.10 | 0.16 |
| 　SweepRun | 1.441 | 49.8% | 11.20 | 12.16 | 24.26 |
| 　RunCut | 1.407 | 48.6% | 10.79 | 11.78 | 23.58 |
| 　RunMass | 0.027 | 0.9% | 0.38 | 0.35 | 1.03 |
| 　Snap | 0.090 | 3.1% | 0.55 | 0.58 | 4.44 |
| 　SnapStiffness | 0.012 | 0.4% | 0.10 | 0.11 | 3.52 |
| 　SnapFind | 0.076 | 2.6% | 0.45 | 0.46 | 0.84 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.10 |
| 　Bend | 0.005 | 0.2% | 0.04 | 0.02 | 0.40 |
| 　Cut | 0.014 | 0.5% | 0.11 | 0.09 | 0.57 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.04 | 0.27 |
| 　WeaponClash | 0.462 | 16.0% | 4.06 | 5.20 | 14.25 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.02 | 1.23 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.433 | 15.0% | 0.84 | 0.75 | 4.93 |
| 　ContactOther | 0.725 | 25.1% | 6.84 | 6.98 | 22.07 |
| 　ContactRepass | 0.119 | 4.1% | 0.91 | 0.93 | 2.16 |
| 　ContactClash | 0.447 | 15.5% | 4.01 | 5.14 | 14.17 |
| Disconnect | 0.002 | 0.1% | 0.04 | 0.08 | 0.83 |
| Kicks | 0.001 | 0.0% | 0.01 | 0.00 | 0.24 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.038 | 1.3% | 0.50 | 0.56 | 7.52 |
| After | 0.006 | 0.2% | 0.02 | 0.02 | 0.18 |
| PostStep | 0.034 | 1.2% | 1.68 | 3.32 | 78.67 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.03 | 0.08 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.017 | 0.6% | 1.64 | 3.28 | 78.67 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.63 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　RoundBodies | 0.013 | 0.5% | 1.32 | 2.64 | 63.43 |
| 　BodyGrid | 0.006 | 0.2% | 0.62 | 1.25 | 29.93 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.12 | 3.00 |
| 　BodyParts | 0.002 | 0.1% | 0.19 | 0.39 | 9.27 |
| 　BodyBridges | 0.004 | 0.2% | 0.44 | 0.88 | 21.08 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.57 | 13.77 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.20 |
| 　KernelPrepare | 0.778 | 26.9% | 4.69 | 5.17 | 7.85 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.03 | 0.06 |
| 　KernelBlow | 0.619 | 21.4% | 6.04 | 6.54 | 19.17 |
| 　FinishReplay | 0.001 | 0.0% | 0.02 | 0.02 | 0.07 |
| 　KernelPrepareMiss | 0.616 | 21.3% | 3.58 | 3.97 | 7.35 |
| 　KernelBlowMiss | 0.120 | 4.1% | 0.81 | 0.95 | 2.08 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 3.2 | 2.8 / 3.4 | 4% | 0.433 / 0.75 | 5% |
| 相手の体（最初の掃き） | 15.8 / 22.1 | 7.1 / 47.3 | 54% | 0.725 / 6.98 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 3.0 | 2.0 / 15.3 | 18% | 0.119 / 0.93 | 7% |
| 武器どうし | 12.1 / 18.3 | 4.0 / 21.1 | 24% | 0.447 / 5.14 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 80、Candidates 11120 / 72943、ScanSamples 182 / 1005、ChunksTested 208 / 1293、BridgeCells 0 / 0、FilledRebuildCells 825 / 43029、BeamRebuildCells 310 / 1325、DistanceRebuildCells 270 / 3673、ChunksCleared 274 / 2106、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 43、NearSweepsRepass 2 / 14、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 24、CallsRepass 1 / 3、CallsClash 12 / 18

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **80.0**（破片 0、GC0 6）: PostStep 78.7・PostRound 78.7・RoundBodies 63.4・BodyGrid 29.9・BodyBridges 21.1・RoundArm 13.8・BodyParts 9.3・BodyRigid 3.0・RoundWorld 0.6・Bepu 0.5・Weapons 0.4・Control 0.4・ContactSelf 0.3
- 種 2 の 1.78 s: **27.8**（破片 0、GC0 1）: Weapons 26.0・SweepRun 24.3・RunCut 23.6・ContactOther 22.1・KernelBlow 19.2・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.8・ContactRepass 1.1・Bepu 0.8・Control 0.8・SweepSetup 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・Perception 0.3・Cut 0.3
- 種 1 の 12.33 s: **24.7**（破片 0、GC0 1）: Weapons 22.2・WeaponClash 14.3・ContactClash 14.2・SweepRun 12.8・RunCut 12.4・SweepSetup 8.2・KernelPrepare 6.4・KernelBlow 5.9・ContactOther 5.6・KernelPrepareMiss 4.9・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 0.9・Disconnect 0.8・Bepu 0.8・SnapFind 0.7・ContactSelf 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 25.72 s: **21.5**（破片 2、GC0 0）: Weapons 10.5・Bepu 9.6・SweepRun 9.3・RunCut 8.6・ContactOther 7.7・KernelBlow 4.6・KernelPrepare 4.0・KernelPrepareMiss 3.4・WeaponClash 1.7・ContactClash 1.7・Control 1.2・KernelBlowMiss 0.8・Perception 0.7・RunMass 0.7・DriveFighter 0.5・ContactRepass 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.3
- 種 2 の 1.77 s: **19.8**（破片 0、GC0 0）: Weapons 18.3・SweepRun 16.5・RunCut 15.9・ContactOther 12.0・KernelBlow 10.2・KernelPrepare 5.7・WeaponClash 4.7・KernelPrepareMiss 4.7・ContactClash 4.7・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.8・Control 0.6・Snap 0.6・RunMass 0.5・Cut 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・SnapStiffness 0.3
- 種 1 の 12.38 s: **18.8**（破片 0、GC0 0）: Weapons 17.0・SweepRun 14.8・RunCut 14.6・WeaponClash 8.3・ContactClash 8.2・KernelBlow 8.1・ContactOther 6.8・KernelPrepare 6.4・KernelPrepareMiss 4.5・ContactRepass 1.3・KernelBlowMiss 1.1・SweepSetup 1.0・Snap 0.8・Bepu 0.8・SnapFind 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・ContactSelf 0.3
- 種 1 の 12.43 s: **17.9**（破片 0、GC0 0）: Weapons 15.8・SweepRun 13.2・RunCut 12.7・WeaponClash 8.5・ContactClash 8.4・KernelBlow 6.4・KernelPrepare 6.3・ContactOther 5.6・KernelPrepareMiss 4.2・ContactRepass 1.2・SweepSetup 1.1・Snap 1.0・Bepu 0.9・SnapFind 0.8・Control 0.6・KernelBlowMiss 0.5・RunMass 0.4・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.47 s: **17.7**（破片 0、GC0 1）: Weapons 15.6・SweepRun 12.5・RunCut 12.1・WeaponClash 7.9・ContactClash 7.8・KernelPrepare 6.6・ContactOther 5.7・KernelBlow 5.4・KernelPrepareMiss 5.0・SweepSetup 1.9・ContactRepass 1.7・Bepu 0.8・Snap 0.8・Control 0.6・SnapFind 0.6・KernelBlowMiss 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.42 s: **17.7**（破片 0、GC0 0）: Weapons 15.3・SweepRun 13.2・RunCut 12.8・WeaponClash 7.6・ContactClash 7.5・ContactOther 6.6・KernelPrepare 6.6・KernelBlow 6.2・KernelPrepareMiss 5.3・KernelBlowMiss 1.3・Bepu 1.0・SweepSetup 1.0・Control 0.7・Snap 0.7・SnapFind 0.6・DriveFighter 0.5・ApplyControl 0.5・ContactRepass 0.5・FighterSplit 0.4・ContactSelf 0.4・RunMass 0.3・FighterStanding 0.3
- 種 2 の 27.57 s: **17.7**（破片 2、GC0 0）: Weapons 15.6・SweepRun 13.7・RunCut 13.7・KernelBlow 7.4・ContactOther 7.1・KernelPrepare 6.2・KernelPrepareMiss 4.3・WeaponClash 3.7・ContactClash 3.7・ContactSelf 3.3・Bepu 1.0・ContactRepass 1.0・Control 0.9・KernelBlowMiss 0.8・SweepSetup 0.6・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・SnapFind 0.4・FighterStanding 0.4

