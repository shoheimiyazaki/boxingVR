## perf katana（2026-12-01 08:54、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.3 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.10 | 1.82 | 10.17 | 14.98 | 81.90 | 0.6% | 434 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.488 | 15.7% | 1.52 | 1.85 | 10.62 |
| 　Perception | 0.125 | 4.0% | 0.51 | 0.69 | 9.58 |
| 　BotRead | 0.018 | 0.6% | 0.08 | 0.07 | 0.88 |
| 　DriveFighter | 0.331 | 10.7% | 0.90 | 1.06 | 10.34 |
| 　ApplyControl | 0.321 | 10.3% | 0.87 | 1.04 | 10.33 |
| 　FighterStamina | 0.050 | 1.6% | 0.11 | 0.10 | 1.56 |
| 　FighterStanding | 0.203 | 6.6% | 0.46 | 0.43 | 1.08 |
| 　FighterDown | 0.033 | 1.1% | 0.21 | 0.42 | 10.07 |
| 　ControlTail | 0.012 | 0.4% | 0.03 | 0.03 | 0.07 |
| PreBepu | 0.022 | 0.7% | 0.04 | 0.04 | 0.36 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.11 |
| Bepu | 0.557 | 17.9% | 1.73 | 2.50 | 12.29 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 8.80 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| Weapons | 1.928 | 62.1% | 14.12 | 14.79 | 26.11 |
| 　MayTouch | 0.044 | 1.4% | 0.08 | 0.08 | 0.32 |
| 　SweepSetup | 0.142 | 4.6% | 0.71 | 0.94 | 11.03 |
| 　SetupRelative | 0.043 | 1.4% | 0.11 | 0.11 | 0.51 |
| 　SetupFar | 0.023 | 0.7% | 0.10 | 0.10 | 0.27 |
| 　SweepRun | 1.514 | 48.8% | 11.74 | 12.36 | 24.75 |
| 　RunCut | 1.476 | 47.6% | 11.45 | 11.99 | 24.04 |
| 　RunSeparate | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.030 | 1.0% | 0.24 | 0.32 | 1.01 |
| 　Snap | 0.094 | 3.0% | 0.89 | 0.64 | 10.45 |
| 　SnapStiffness | 0.016 | 0.5% | 0.38 | 0.19 | 10.34 |
| 　SnapFind | 0.076 | 2.5% | 0.49 | 0.44 | 0.86 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.90 |
| 　Bend | 0.006 | 0.2% | 0.08 | 0.08 | 1.43 |
| 　Cut | 0.020 | 0.6% | 0.20 | 0.24 | 1.89 |
| 　Debris | 0.004 | 0.1% | 0.09 | 0.14 | 1.96 |
| 　WeaponClash | 0.486 | 15.7% | 5.05 | 5.07 | 14.53 |
| 　ClashAfter | 0.002 | 0.1% | 0.07 | 0.11 | 1.92 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.449 | 14.5% | 0.51 | 0.47 | 9.21 |
| 　ContactOther | 0.755 | 24.3% | 7.20 | 7.96 | 22.26 |
| 　ContactRepass | 0.117 | 3.8% | 0.87 | 0.78 | 2.47 |
| 　ContactClash | 0.469 | 15.1% | 4.94 | 4.92 | 14.43 |
| Disconnect | 0.003 | 0.1% | 0.11 | 0.21 | 4.18 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.84 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.40 |
| FighterSplit | 0.040 | 1.3% | 0.17 | 0.18 | 6.92 |
| After | 0.008 | 0.2% | 0.03 | 0.04 | 0.45 |
| PostStep | 0.037 | 1.2% | 1.72 | 3.40 | 80.56 |
| 　PostDebris | 0.018 | 0.6% | 0.04 | 0.03 | 0.09 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.018 | 0.6% | 1.68 | 3.36 | 80.56 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.71 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.34 |
| 　RoundBodies | 0.014 | 0.4% | 1.35 | 2.71 | 64.93 |
| 　BodyGrid | 0.007 | 0.2% | 0.75 | 1.49 | 35.87 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.13 | 3.02 |
| 　BodyParts | 0.002 | 0.1% | 0.16 | 0.33 | 7.87 |
| 　BodyBridges | 0.004 | 0.1% | 0.37 | 0.75 | 17.99 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.59 | 14.11 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.16 |
| 　KernelPrepare | 0.782 | 25.2% | 5.03 | 5.01 | 7.78 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.12 |
| 　KernelBlow | 0.683 | 22.0% | 6.34 | 6.91 | 19.73 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.03 | 0.25 |
| 　KernelPrepareMiss | 0.620 | 20.0% | 3.82 | 3.88 | 6.44 |
| 　KernelBlowMiss | 0.122 | 3.9% | 0.76 | 0.79 | 2.11 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.5 | 2.8 / 2.0 | 3% | 0.449 / 0.47 | 3% |
| 相手の体（最初の掃き） | 15.8 / 18.8 | 7.1 / 40.2 | 55% | 0.755 / 7.96 | 56% |
| 掃き直し（2 回目以降） | 1.2 / 2.8 | 2.0 / 11.4 | 16% | 0.117 / 0.78 | 6% |
| 武器どうし | 12.1 / 13.5 | 4.0 / 19.1 | 26% | 0.469 / 4.92 | 35% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 75、Candidates 11120 / 70247、ScanSamples 182 / 878、ChunksTested 208 / 1194、BridgeCells 0 / 0、FilledRebuildCells 825 / 32704、BeamRebuildCells 310 / 8214、DistanceRebuildCells 270 / 3529、ChunksCleared 274 / 2194、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 40、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 19、CallsRepass 1 / 3、CallsClash 12 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **81.9**（破片 0、GC0 8）: PostStep 80.6・PostRound 80.6・RoundBodies 64.9・BodyGrid 35.9・BodyBridges 18.0・RoundArm 14.1・BodyParts 7.9・BodyRigid 3.0・RoundWorld 0.7・Bepu 0.5・Weapons 0.4・Control 0.4・RoundSpawn 0.3・ContactSelf 0.3
- 種 1 の 12.33 s: **28.1**（破片 0、GC0 1）: Weapons 22.3・WeaponClash 14.5・ContactClash 14.4・SweepRun 12.7・RunCut 12.3・SweepSetup 8.4・KernelPrepare 6.3・KernelBlow 5.9・ContactOther 5.4・KernelPrepareMiss 4.8・Disconnect 4.2・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 0.9・Bepu 0.7・SnapFind 0.7・ContactSelf 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.3・RunMass 0.3
- 種 2 の 1.78 s: **27.8**（破片 0、GC0 0）: Weapons 26.1・SweepRun 24.7・RunCut 24.0・ContactOther 22.3・KernelBlow 19.7・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.3・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.1・Bepu 0.8・Control 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・SweepSetup 0.4・Cut 0.3
- 種 1 の 1.82 s: **26.5**（破片 0、GC0 0）: Weapons 16.5・SweepRun 14.1・RunCut 13.7・WeaponClash 9.0・ContactClash 8.8・KernelBlow 8.1・Bepu 8.0・ContactOther 6.7・KernelPrepare 5.5・KernelPrepareMiss 4.3・Snap 1.3・Control 1.1・KernelBlowMiss 1.0・DriveFighter 0.8・SnapStiffness 0.8・ApplyControl 0.8・FighterStanding 0.6・SweepSetup 0.5・SnapFind 0.5・After 0.5・ContactRepass 0.4・FighterSplit 0.3・RunMass 0.3
- 種 1 の 13.13 s: **23.1**（破片 0、GC0 0）: Bepu 12.3・Weapons 9.3・SweepRun 7.9・RunCut 7.5・ContactOther 5.6・KernelBlow 4.2・KernelPrepare 3.3・KernelPrepareMiss 2.3・WeaponClash 2.3・ContactClash 2.3・Control 1.2・Perception 0.7・ContactRepass 0.7・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 6.02 s: **23.0**（破片 0、GC0 1）: Weapons 20.2・SweepRun 17.0・RunCut 16.4・KernelBlow 14.7・ContactOther 13.2・ContactSelf 5.8・KernelPrepare 1.6・Control 1.2・KernelPrepareMiss 1.0・Bepu 0.9・SweepSetup 0.9・Bend 0.8・Cut 0.7・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・FighterSplit 0.5・RunMass 0.5・Perception 0.5・FighterStanding 0.4・KernelBlowMiss 0.4・SnapFind 0.4
- 種 2 の 5.17 s: **22.1**（破片 0、GC0 0）: Bepu 11.4・Control 10.5・DriveFighter 10.3・ApplyControl 10.3・FighterDown 10.1
- 種 2 の 1.77 s: **21.0**（破片 0、GC0 1）: Weapons 19.4・SweepRun 16.2・RunCut 15.7・ContactOther 11.8・KernelBlow 10.1・KernelPrepare 5.6・WeaponClash 4.7・KernelPrepareMiss 4.6・ContactClash 4.6・KernelBlowMiss 2.0・Cut 1.9・ContactRepass 0.9・Bepu 0.8・Control 0.6・Snap 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3・SnapStiffness 0.3
- 種 1 の 1.90 s: **20.8**（破片 0、GC0 0）: Weapons 17.8・SweepRun 16.0・RunCut 15.9・ContactOther 11.0・KernelBlow 9.1・KernelPrepare 6.7・WeaponClash 5.8・ContactClash 5.7・KernelPrepareMiss 5.5・Control 1.4・Bepu 1.3・DriveFighter 1.0・ApplyControl 1.0・KernelBlowMiss 0.7・FighterStanding 0.7・Snap 0.7・ContactRepass 0.6・SweepSetup 0.5・SnapFind 0.5
- 種 1 の 4.98 s: **20.4**（破片 0、GC0 0）: Control 10.6・Perception 9.6・Weapons 8.7・SweepRun 7.2・RunCut 6.4・ContactOther 5.7・KernelBlow 4.4・KernelPrepare 2.0・KernelPrepareMiss 1.5・ContactSelf 1.1・WeaponClash 0.9・ContactClash 0.9・RunMass 0.8・Bepu 0.7・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・Snap 0.4・BotRead 0.4・SnapFind 0.4・Cut 0.3・ContactRepass 0.3

