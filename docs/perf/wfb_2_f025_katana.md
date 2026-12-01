## perf katana（2026-12-01 09:42、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.8 s。物理 111・判断 78。
チェックサム（計測あり）: d44f24b1ba6e50d0 61d92a5735156061
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.43 | 2.16 | 9.94 | 13.74 | 92.03 | 0.4% | 411 / 7 |
| 飛んでいる破片の数（描画の粒） | 170 | 136 | 464 | 501 | 546 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.486 | 14.2% | 1.16 | 1.03 | 8.57 |
| 　Perception | 0.110 | 3.2% | 0.45 | 0.28 | 7.90 |
| 　BotRead | 0.025 | 0.7% | 0.06 | 0.06 | 0.68 |
| 　DriveFighter | 0.337 | 9.8% | 0.63 | 0.66 | 7.39 |
| 　ApplyControl | 0.327 | 9.5% | 0.60 | 0.63 | 7.21 |
| 　FighterStamina | 0.050 | 1.5% | 0.10 | 0.11 | 0.83 |
| 　FighterStanding | 0.203 | 5.9% | 0.43 | 0.44 | 0.99 |
| 　FighterDown | 0.040 | 1.2% | 0.00 | 0.00 | 6.84 |
| 　ControlTail | 0.012 | 0.3% | 0.02 | 0.02 | 0.31 |
| PreBepu | 0.022 | 0.6% | 0.04 | 0.04 | 0.34 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.26 |
| Bepu | 0.605 | 17.6% | 1.56 | 2.18 | 13.60 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 7.77 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.22 |
| Weapons | 2.218 | 64.6% | 12.84 | 14.28 | 27.23 |
| 　MayTouch | 0.043 | 1.2% | 0.07 | 0.07 | 0.15 |
| 　SweepSetup | 0.142 | 4.1% | 0.64 | 0.59 | 8.80 |
| 　SetupRelative | 0.041 | 1.2% | 0.10 | 0.10 | 0.17 |
| 　SetupFar | 0.022 | 0.6% | 0.08 | 0.09 | 0.18 |
| 　SweepRun | 1.808 | 52.6% | 10.40 | 11.52 | 19.80 |
| 　RunCut | 1.773 | 51.6% | 10.17 | 11.31 | 19.23 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 4.05 |
| 　RunMass | 0.027 | 0.8% | 0.19 | 0.17 | 0.86 |
| 　Snap | 0.092 | 2.7% | 0.72 | 0.56 | 11.68 |
| 　SnapStiffness | 0.014 | 0.4% | 0.33 | 0.13 | 11.58 |
| 　SnapFind | 0.076 | 2.2% | 0.37 | 0.41 | 0.88 |
| 　SnapSplit | 0.000 | 0.0% | 0.01 | 0.00 | 0.70 |
| 　Bend | 0.006 | 0.2% | 0.06 | 0.08 | 0.70 |
| 　Cut | 0.025 | 0.7% | 0.64 | 1.11 | 23.38 |
| 　Debris | 0.003 | 0.1% | 0.06 | 0.09 | 1.52 |
| 　WeaponClash | 0.431 | 12.5% | 3.87 | 4.17 | 12.31 |
| 　ClashAfter | 0.002 | 0.1% | 0.05 | 0.08 | 1.54 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.633 | 18.4% | 0.53 | 0.43 | 4.95 |
| 　ContactOther | 0.871 | 25.4% | 6.62 | 7.26 | 13.64 |
| 　ContactRepass | 0.162 | 4.7% | 0.96 | 1.08 | 2.84 |
| 　ContactClash | 0.415 | 12.1% | 3.79 | 4.06 | 12.25 |
| Disconnect | 0.002 | 0.1% | 0.02 | 0.03 | 0.76 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.19 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.18 |
| FighterSplit | 0.036 | 1.0% | 0.33 | 0.10 | 7.50 |
| After | 0.007 | 0.2% | 0.03 | 0.02 | 0.49 |
| PostStep | 0.037 | 1.1% | 1.91 | 3.79 | 90.13 |
| 　PostDebris | 0.016 | 0.5% | 0.03 | 0.03 | 0.13 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.020 | 0.6% | 1.88 | 3.76 | 90.13 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.65 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.36 |
| 　RoundBodies | 0.016 | 0.5% | 1.56 | 3.11 | 74.65 |
| 　BodyGrid | 0.009 | 0.3% | 0.91 | 1.82 | 43.68 |
| 　BodyRigid | 0.001 | 0.0% | 0.10 | 0.19 | 4.59 |
| 　BodyParts | 0.002 | 0.0% | 0.16 | 0.32 | 7.60 |
| 　BodyBridges | 0.004 | 0.1% | 0.38 | 0.75 | 18.07 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 14.02 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.13 |
| 　KernelPrepare | 0.957 | 27.9% | 5.12 | 5.43 | 8.46 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.21 |
| 　KernelBlow | 0.806 | 23.5% | 5.00 | 5.83 | 13.02 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelPrepareMiss | 0.761 | 22.1% | 3.98 | 4.16 | 7.89 |
| 　KernelBlowMiss | 0.105 | 3.1% | 0.58 | 0.61 | 2.04 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.6 | 2.9 / 1.8 | 3% | 0.633 / 0.43 | 3% |
| 相手の体（最初の掃き） | 15.3 / 20.0 | 6.9 / 36.1 | 52% | 0.871 / 7.26 | 57% |
| 掃き直し（2 回目以降） | 1.2 / 3.5 | 1.9 / 11.2 | 16% | 0.162 / 1.08 | 8% |
| 武器どうし | 11.0 / 13.2 | 3.6 / 19.8 | 29% | 0.415 / 4.06 | 32% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 66、Candidates 15159 / 83429、ScanSamples 121 / 624、ChunksTested 176 / 743、BridgeCells 0 / 0、FilledRebuildCells 1017 / 24805、BeamRebuildCells 291 / 7830、DistanceRebuildCells 262 / 3854、ChunksCleared 233 / 1457、NearSweepsSelf 3 / 2、NearSweepsOther 7 / 34、NearSweepsRepass 2 / 11、NearSweepsClash 4 / 18、CallsSelf 3 / 3、CallsOther 15 / 20、CallsRepass 1 / 3、CallsClash 11 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 18.02 s: **92.0**（破片 0、GC0 7）: PostStep 90.1・PostRound 90.1・RoundBodies 74.7・BodyGrid 43.7・BodyBridges 18.1・RoundArm 14.0・BodyParts 7.6・BodyRigid 4.6・Weapons 0.9・ContactSelf 0.8・SweepRun 0.8・RunCut 0.8・RoundWorld 0.6・Bepu 0.6・KernelBlow 0.5・Control 0.4・RoundSpawn 0.4
- 種 1 の 27.27 s: **29.2**（破片 1、GC0 0）: Weapons 27.2・Cut 23.4・SweepRun 2.8・RunCut 2.7・ContactOther 2.3・KernelBlow 1.7・Control 1.2・KernelPrepare 1.1・DriveFighter 1.1・ContactSelf 1.1・ApplyControl 0.7・Bepu 0.7・KernelPrepareMiss 0.6・FighterStanding 0.6・SweepSetup 0.4・Snap 0.3
- 種 2 の 23.55 s: **22.9**（破片 0、GC0 0）: Weapons 21.5・SweepRun 19.8・RunCut 19.2・ContactOther 13.3・KernelBlow 13.0・KernelPrepare 6.1・KernelPrepareMiss 4.7・WeaponClash 4.0・ContactClash 3.9・ContactRepass 2.6・KernelBlowMiss 1.4・ContactSelf 1.2・Snap 0.7・Bepu 0.6・Control 0.6・RunMass 0.5・SnapFind 0.5・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.4・Cut 0.3
- 種 1 の 15.92 s: **21.4**（破片 0、GC0 1）: Weapons 19.8・SweepRun 15.2・RunCut 15.0・WeaponClash 12.2・ContactClash 10.6・KernelBlow 9.4・KernelPrepare 5.5・ContactOther 5.1・KernelPrepareMiss 2.8・ContactRepass 1.6・ClashAfter 1.5・Debris 1.5・SweepSetup 1.5・Snap 1.1・SnapFind 0.9・Bepu 0.7・Control 0.7・ContactSelf 0.5・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.88 s: **20.6**（破片 0、GC0 0）: Weapons 17.9・SweepRun 16.5・RunCut 16.4・ContactOther 13.6・KernelBlow 8.7・KernelPrepare 7.6・KernelPrepareMiss 6.5・WeaponClash 3.2・ContactClash 3.2・Bepu 1.2・Control 1.1・DriveFighter 0.9・ApplyControl 0.8・ContactRepass 0.7・FighterStanding 0.6・KernelBlowMiss 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4
- 種 1 の 1.82 s: **20.6**（破片 0、GC0 0）: Weapons 11.0・SweepRun 9.5・RunCut 9.5・Bepu 8.3・WeaponClash 6.9・ContactClash 6.8・KernelPrepare 5.3・KernelPrepareMiss 4.6・KernelBlow 4.1・ContactOther 4.0・KernelBlowMiss 1.3・Control 1.1・DriveFighter 0.8・ApplyControl 0.8・Snap 0.8・FighterStanding 0.6・SnapStiffness 0.5・SweepSetup 0.4
- 種 1 の 1.90 s: **20.4**（破片 0、GC0 0）: Weapons 16.4・SweepRun 14.4・RunCut 14.3・ContactOther 9.9・KernelPrepare 7.8・KernelPrepareMiss 6.4・KernelBlow 6.4・WeaponClash 5.5・ContactClash 5.4・Bepu 2.3・Control 1.4・DriveFighter 1.0・ApplyControl 1.0・KernelBlowMiss 1.0・Snap 0.8・FighterStanding 0.7・ContactRepass 0.6・SweepSetup 0.5・SnapStiffness 0.4・SnapFind 0.4
- 種 1 の 12.17 s: **19.9**（破片 0、GC0 1）: Bepu 9.8・Weapons 8.7・ContactOther 7.1・SweepRun 6.3・RunCut 6.0・KernelBlow 4.2・KernelPrepare 1.7・KernelPrepareMiss 1.2・Control 1.0・Cut 0.8・Bend 0.7・Perception 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3・ContactRepass 0.3・FighterSplit 0.3・Snap 0.3
- 種 2 の 1.78 s: **18.1**（破片 0、GC0 0）: Weapons 16.7・SweepRun 15.6・RunCut 15.1・ContactOther 13.0・KernelBlow 10.7・KernelPrepare 4.4・KernelPrepareMiss 3.8・WeaponClash 1.8・ContactClash 1.8・ContactRepass 1.6・KernelBlowMiss 1.3・Bepu 0.6・Control 0.5・RunMass 0.5・DriveFighter 0.3・SweepSetup 0.3・ApplyControl 0.3・Snap 0.3
- 種 1 の 35.53 s: **18.1**（破片 2、GC0 1）: Weapons 14.8・SweepRun 11.1・RunCut 10.7・WeaponClash 6.9・ContactClash 6.8・KernelBlow 5.5・KernelPrepare 5.2・KernelPrepareMiss 4.2・ContactOther 3.6・ContactRepass 2.7・SweepSetup 2.0・Control 1.7・ContactSelf 1.2・Perception 1.2・Snap 1.1・Bepu 1.0・SnapFind 0.6・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・SnapStiffness 0.5・Disconnect 0.5・RunMass 0.4・FighterStanding 0.3

