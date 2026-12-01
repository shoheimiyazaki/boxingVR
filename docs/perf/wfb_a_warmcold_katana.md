## perf katana（2026-12-01 10:56、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.1 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.07 | 1.82 | 9.93 | 14.53 | 82.10 | 0.4% | 435 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.495 | 16.1% | 1.36 | 1.64 | 10.41 |
| 　Perception | 0.127 | 4.1% | 0.50 | 0.69 | 9.35 |
| 　BotRead | 0.019 | 0.6% | 0.06 | 0.04 | 0.80 |
| 　DriveFighter | 0.335 | 10.9% | 0.78 | 0.88 | 9.91 |
| 　ApplyControl | 0.325 | 10.6% | 0.76 | 0.87 | 9.90 |
| 　FighterStamina | 0.051 | 1.7% | 0.09 | 0.08 | 2.38 |
| 　FighterStanding | 0.206 | 6.7% | 0.40 | 0.32 | 0.82 |
| 　FighterDown | 0.033 | 1.1% | 0.20 | 0.41 | 9.65 |
| 　ControlTail | 0.012 | 0.4% | 0.02 | 0.02 | 0.19 |
| PreBepu | 0.022 | 0.7% | 0.04 | 0.03 | 0.34 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.01 | 0.14 |
| Bepu | 0.556 | 18.1% | 1.69 | 2.45 | 12.37 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.01 | 8.78 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.16 |
| Weapons | 1.893 | 61.6% | 13.44 | 14.15 | 24.70 |
| 　MayTouch | 0.044 | 1.4% | 0.08 | 0.07 | 0.21 |
| 　SweepSetup | 0.144 | 4.7% | 0.75 | 0.94 | 10.23 |
| 　SetupRelative | 0.042 | 1.4% | 0.11 | 0.10 | 0.16 |
| 　SetupFar | 0.023 | 0.8% | 0.09 | 0.09 | 0.22 |
| 　SweepRun | 1.485 | 48.3% | 11.45 | 12.01 | 23.44 |
| 　RunCut | 1.447 | 47.1% | 11.13 | 11.59 | 22.77 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　RunMass | 0.030 | 1.0% | 0.28 | 0.38 | 1.07 |
| 　Snap | 0.091 | 3.0% | 0.62 | 0.61 | 7.66 |
| 　SnapStiffness | 0.014 | 0.4% | 0.12 | 0.14 | 7.57 |
| 　SnapFind | 0.076 | 2.5% | 0.49 | 0.46 | 0.85 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.54 |
| 　Bend | 0.006 | 0.2% | 0.05 | 0.02 | 1.19 |
| 　Cut | 0.018 | 0.6% | 0.15 | 0.13 | 0.95 |
| 　Debris | 0.004 | 0.1% | 0.09 | 0.14 | 1.92 |
| 　WeaponClash | 0.479 | 15.6% | 4.90 | 5.60 | 14.99 |
| 　ClashAfter | 0.002 | 0.1% | 0.07 | 0.11 | 1.89 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　ContactSelf | 0.440 | 14.3% | 0.53 | 0.38 | 4.77 |
| 　ContactOther | 0.741 | 24.1% | 6.80 | 7.17 | 21.00 |
| 　ContactRepass | 0.117 | 3.8% | 0.84 | 0.68 | 2.45 |
| 　ContactClash | 0.462 | 15.0% | 4.80 | 5.46 | 14.88 |
| Disconnect | 0.003 | 0.1% | 0.11 | 0.21 | 4.26 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.31 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.038 | 1.2% | 0.23 | 0.18 | 6.85 |
| After | 0.008 | 0.2% | 0.03 | 0.04 | 0.50 |
| PostStep | 0.038 | 1.2% | 1.72 | 3.41 | 80.80 |
| 　PostDebris | 0.018 | 0.6% | 0.03 | 0.03 | 0.12 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.19 |
| 　PostRound | 0.018 | 0.6% | 1.69 | 3.37 | 80.80 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.72 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.43 |
| 　RoundBodies | 0.014 | 0.4% | 1.35 | 2.70 | 64.84 |
| 　BodyGrid | 0.007 | 0.2% | 0.71 | 1.42 | 33.99 |
| 　BodyRigid | 0.001 | 0.0% | 0.09 | 0.19 | 4.49 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.35 | 8.29 |
| 　BodyBridges | 0.004 | 0.1% | 0.37 | 0.75 | 17.90 |
| 　RoundArm | 0.003 | 0.1% | 0.30 | 0.60 | 14.33 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.16 |
| 　KernelPrepare | 0.778 | 25.3% | 4.92 | 4.81 | 7.10 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.06 |
| 　KernelBlow | 0.659 | 21.4% | 6.15 | 6.72 | 18.56 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.19 |
| 　KernelPrepareMiss | 0.616 | 20.1% | 3.73 | 3.61 | 6.48 |
| 　KernelBlowMiss | 0.121 | 3.9% | 0.79 | 0.93 | 2.10 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.7 | 2.8 / 2.5 | 3% | 0.440 / 0.38 | 3% |
| 相手の体（最初の掃き） | 15.8 / 19.1 | 7.1 / 42.3 | 56% | 0.741 / 7.17 | 52% |
| 掃き直し（2 回目以降） | 1.2 / 2.3 | 2.0 / 10.8 | 14% | 0.117 / 0.68 | 5% |
| 武器どうし | 12.1 / 16.0 | 4.0 / 19.7 | 26% | 0.462 / 5.46 | 40% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 78、Candidates 11120 / 73231、ScanSamples 182 / 925、ChunksTested 208 / 1236、BridgeCells 0 / 0、FilledRebuildCells 825 / 39911、BeamRebuildCells 310 / 1327、DistanceRebuildCells 270 / 3529、ChunksCleared 274 / 2166、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 42、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 21、CallsSelf 3 / 3、CallsOther 16 / 20、CallsRepass 1 / 3、CallsClash 12 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **82.1**（破片 0、GC0 8）: PostStep 80.8・PostRound 80.8・RoundBodies 64.8・BodyGrid 34.0・BodyBridges 17.9・RoundArm 14.3・BodyParts 8.3・BodyRigid 4.5・RoundWorld 0.7・Bepu 0.5・RoundSpawn 0.4・Weapons 0.4・Control 0.4・ContactSelf 0.3
- 種 1 の 12.33 s: **28.9**（破片 0、GC0 1）: Weapons 22.9・WeaponClash 15.0・ContactClash 14.9・SweepRun 12.8・RunCut 12.5・SweepSetup 8.5・KernelPrepare 6.3・KernelBlow 6.1・ContactOther 5.5・KernelPrepareMiss 4.9・Disconnect 4.3・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 0.9・Bepu 0.8・SnapFind 0.7・Control 0.6・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 1.78 s: **26.4**（破片 0、GC0 0）: Weapons 24.7・SweepRun 23.4・RunCut 22.8・ContactOther 21.0・KernelBlow 18.6・KernelPrepare 4.1・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.7・Control 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.3・SweepSetup 0.3
- 種 1 の 1.82 s: **25.7**（破片 0、GC0 0）: Weapons 15.5・SweepRun 13.6・RunCut 13.3・WeaponClash 8.3・ContactClash 8.2・Bepu 8.1・KernelBlow 7.8・ContactOther 6.6・KernelPrepare 5.4・KernelPrepareMiss 4.2・Control 1.1・KernelBlowMiss 1.0・Snap 0.9・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6・After 0.5・SnapStiffness 0.5・SweepSetup 0.5・SnapFind 0.4・ContactRepass 0.4・FighterSplit 0.3・RunMass 0.3
- 種 1 の 13.13 s: **23.6**（破片 0、GC0 1）: Bepu 12.4・Weapons 9.6・SweepRun 7.9・RunCut 7.5・ContactOther 5.6・KernelBlow 4.2・KernelPrepare 3.4・WeaponClash 2.5・ContactClash 2.5・KernelPrepareMiss 2.3・Control 1.3・Perception 0.9・ContactRepass 0.7・Snap 0.6・KernelBlowMiss 0.6・SweepSetup 0.5・SnapFind 0.5・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 5.17 s: **22.0**（破片 0、GC0 0）: Bepu 11.6・Control 10.0・DriveFighter 9.9・ApplyControl 9.9・FighterDown 9.7
- 種 2 の 1.77 s: **20.9**（破片 0、GC0 1）: Weapons 19.6・SweepRun 16.3・RunCut 15.8・ContactOther 13.4・KernelBlow 10.1・KernelPrepare 5.6・KernelPrepareMiss 4.7・WeaponClash 4.7・ContactClash 4.6・KernelBlowMiss 2.0・SweepSetup 1.9・ContactRepass 0.9・Bepu 0.7・Snap 0.6・Control 0.6・RunMass 0.5・Cut 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapStiffness 0.3
- 種 1 の 12.43 s: **20.3**（破片 0、GC0 0）: Weapons 17.8・SweepRun 15.0・RunCut 14.5・WeaponClash 9.5・ContactClash 9.3・KernelBlow 7.5・KernelPrepare 6.9・ContactOther 6.3・KernelPrepareMiss 4.7・ContactRepass 1.4・SweepSetup 1.2・Snap 1.0・Bepu 1.0・SnapFind 0.8・Control 0.7・KernelBlowMiss 0.6・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterSplit 0.4・FighterStanding 0.3
- 種 2 の 25.72 s: **20.1**（破片 2、GC0 0）: Weapons 10.0・SweepRun 9.1・Bepu 8.9・RunCut 8.4・ContactOther 7.5・KernelBlow 4.5・KernelPrepare 3.8・KernelPrepareMiss 3.3・WeaponClash 1.6・ContactClash 1.6・Control 1.1・KernelBlowMiss 0.7・RunMass 0.6・Perception 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 1.80 s: **19.1**（破片 0、GC0 1）: Weapons 16.6・SweepRun 12.8・RunCut 12.2・WeaponClash 9.1・KernelBlow 7.6・ContactClash 7.2・ContactOther 7.1・KernelPrepare 4.5・KernelPrepareMiss 3.8・Debris 1.9・ClashAfter 1.9・KernelBlowMiss 1.2・Control 1.2・Bepu 1.1・DriveFighter 0.8・ApplyControl 0.8・Snap 0.7・SweepSetup 0.6・FighterStanding 0.6・RunMass 0.5・SnapStiffness 0.5

