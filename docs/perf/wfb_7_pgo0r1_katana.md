## perf katana（2026-12-01 08:46、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.1 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.07 | 1.84 | 9.97 | 14.33 | 78.43 | 0.5% | 431 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.492 | 16.0% | 1.38 | 1.70 | 10.63 |
| 　Perception | 0.126 | 4.1% | 0.54 | 0.69 | 9.47 |
| 　BotRead | 0.019 | 0.6% | 0.06 | 0.05 | 0.77 |
| 　DriveFighter | 0.332 | 10.8% | 0.75 | 0.93 | 9.75 |
| 　ApplyControl | 0.322 | 10.5% | 0.73 | 0.92 | 9.74 |
| 　FighterStamina | 0.050 | 1.6% | 0.09 | 0.09 | 0.64 |
| 　FighterStanding | 0.205 | 6.7% | 0.37 | 0.36 | 0.85 |
| 　FighterDown | 0.033 | 1.1% | 0.20 | 0.40 | 9.52 |
| 　ControlTail | 0.012 | 0.4% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.021 | 0.7% | 0.03 | 0.03 | 0.31 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.20 |
| Bepu | 0.553 | 18.0% | 1.65 | 2.45 | 12.14 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 8.41 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| Weapons | 1.898 | 61.8% | 13.49 | 14.18 | 24.71 |
| 　MayTouch | 0.044 | 1.4% | 0.08 | 0.07 | 0.20 |
| 　SweepSetup | 0.139 | 4.5% | 0.69 | 0.87 | 10.11 |
| 　SetupRelative | 0.042 | 1.4% | 0.11 | 0.10 | 0.28 |
| 　SetupFar | 0.023 | 0.7% | 0.09 | 0.09 | 0.41 |
| 　SweepRun | 1.491 | 48.6% | 11.46 | 11.99 | 23.46 |
| 　RunCut | 1.452 | 47.3% | 11.14 | 11.62 | 22.78 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.030 | 1.0% | 0.28 | 0.32 | 1.02 |
| 　Snap | 0.094 | 3.0% | 0.67 | 0.65 | 10.05 |
| 　SnapStiffness | 0.015 | 0.5% | 0.16 | 0.19 | 9.87 |
| 　SnapFind | 0.077 | 2.5% | 0.50 | 0.46 | 0.83 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.58 |
| 　Bend | 0.006 | 0.2% | 0.07 | 0.06 | 1.26 |
| 　Cut | 0.018 | 0.6% | 0.17 | 0.16 | 0.81 |
| 　Debris | 0.004 | 0.1% | 0.10 | 0.16 | 1.94 |
| 　WeaponClash | 0.481 | 15.7% | 4.78 | 5.42 | 14.88 |
| 　ClashAfter | 0.002 | 0.1% | 0.07 | 0.12 | 1.90 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.442 | 14.4% | 0.67 | 0.43 | 6.29 |
| 　ContactOther | 0.741 | 24.2% | 6.78 | 7.25 | 21.01 |
| 　ContactRepass | 0.117 | 3.8% | 0.84 | 0.70 | 2.15 |
| 　ContactClash | 0.464 | 15.1% | 4.68 | 5.27 | 14.76 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.22 | 4.41 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.42 |
| FighterSplit | 0.039 | 1.3% | 0.17 | 0.19 | 7.18 |
| After | 0.007 | 0.2% | 0.03 | 0.04 | 0.52 |
| PostStep | 0.037 | 1.2% | 1.65 | 3.25 | 77.07 |
| 　PostDebris | 0.018 | 0.6% | 0.04 | 0.03 | 0.14 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.017 | 0.6% | 1.61 | 3.21 | 77.06 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.69 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.36 |
| 　RoundBodies | 0.013 | 0.4% | 1.29 | 2.57 | 61.71 |
| 　BodyGrid | 0.007 | 0.2% | 0.69 | 1.37 | 32.94 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.12 | 2.95 |
| 　BodyParts | 0.002 | 0.1% | 0.19 | 0.38 | 9.23 |
| 　BodyBridges | 0.003 | 0.1% | 0.34 | 0.68 | 16.44 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.92 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　KernelPrepare | 0.778 | 25.3% | 4.85 | 4.88 | 7.19 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　KernelBlow | 0.664 | 21.6% | 6.22 | 6.68 | 18.56 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　KernelPrepareMiss | 0.616 | 20.1% | 3.65 | 3.70 | 6.65 |
| 　KernelBlowMiss | 0.121 | 3.9% | 0.75 | 0.82 | 2.08 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.6 | 2.8 / 2.3 | 3% | 0.442 / 0.43 | 3% |
| 相手の体（最初の掃き） | 15.8 / 19.2 | 7.1 / 42.6 | 56% | 0.741 / 7.25 | 53% |
| 掃き直し（2 回目以降） | 1.2 / 2.4 | 2.0 / 11.0 | 15% | 0.117 / 0.70 | 5% |
| 武器どうし | 12.1 / 15.2 | 4.0 / 19.5 | 26% | 0.464 / 5.27 | 39% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 78、Candidates 11120 / 73254、ScanSamples 182 / 894、ChunksTested 208 / 1272、BridgeCells 0 / 0、FilledRebuildCells 825 / 39587、BeamRebuildCells 310 / 1422、DistanceRebuildCells 270 / 3637、ChunksCleared 274 / 2095、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 41、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 21、CallsRepass 1 / 4、CallsClash 12 / 15

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **78.4**（破片 0、GC0 8）: PostStep 77.1・PostRound 77.1・RoundBodies 61.7・BodyGrid 32.9・BodyBridges 16.4・RoundArm 13.9・BodyParts 9.2・BodyRigid 3.0・RoundWorld 0.7・Bepu 0.6・Weapons 0.4・Control 0.4・RoundSpawn 0.4・ContactSelf 0.3
- 種 1 の 12.33 s: **29.0**（破片 0、GC0 0）: Weapons 22.8・WeaponClash 14.9・ContactClash 14.8・SweepRun 13.1・RunCut 12.7・SweepSetup 8.4・KernelPrepare 6.5・KernelBlow 6.1・ContactOther 5.4・KernelPrepareMiss 5.0・Disconnect 4.4・ContactRepass 1.7・KernelBlowMiss 1.1・Snap 0.9・Bepu 0.9・Control 0.7・SnapFind 0.7・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 1 の 1.82 s: **28.2**（破片 0、GC0 0）: Weapons 17.3・SweepRun 14.8・RunCut 14.4・WeaponClash 9.6・ContactClash 9.4・KernelBlow 8.5・Bepu 8.5・ContactOther 7.0・KernelPrepare 5.8・KernelPrepareMiss 4.5・Control 1.3・Snap 1.2・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.9・SnapStiffness 0.7・FighterStanding 0.6・SweepSetup 0.6・After 0.5・SnapFind 0.5・ContactRepass 0.4・RunMass 0.3・FighterSplit 0.3
- 種 2 の 1.78 s: **26.5**（破片 0、GC0 0）: Weapons 24.7・SweepRun 23.5・RunCut 22.8・ContactOther 21.0・KernelBlow 18.6・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SweepSetup 0.3・SnapFind 0.3・Perception 0.3
- 種 1 の 13.13 s: **23.1**（破片 0、GC0 0）: Bepu 12.1・Weapons 9.3・SweepRun 7.8・RunCut 7.5・ContactOther 5.5・KernelBlow 4.1・KernelPrepare 3.3・WeaponClash 2.3・KernelPrepareMiss 2.3・ContactClash 2.3・Control 1.4・Perception 1.0・ContactRepass 0.7・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 2 の 5.17 s: **21.4**（破片 0、GC0 0）: Bepu 11.2・Control 9.9・DriveFighter 9.8・ApplyControl 9.7・FighterDown 9.5
- 種 1 の 1.80 s: **20.2**（破片 0、GC0 1）: Weapons 17.6・SweepRun 13.5・RunCut 12.8・WeaponClash 9.7・KernelBlow 8.1・ContactClash 7.8・ContactOther 7.4・KernelPrepare 4.6・KernelPrepareMiss 4.0・Debris 1.9・ClashAfter 1.9・Snap 1.2・KernelBlowMiss 1.2・Control 1.2・Bepu 1.1・SnapStiffness 0.9・DriveFighter 0.8・ApplyControl 0.8・RunMass 0.6・FighterStanding 0.6・SweepSetup 0.4
- 種 2 の 25.72 s: **20.1**（破片 2、GC0 0）: Weapons 10.0・SweepRun 9.1・Bepu 8.9・RunCut 8.4・ContactOther 7.5・KernelBlow 4.5・KernelPrepare 3.8・KernelPrepareMiss 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.1・KernelBlowMiss 0.8・RunMass 0.6・Perception 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 2 の 1.77 s: **19.5**（破片 0、GC0 1）: Weapons 18.2・SweepRun 16.2・RunCut 15.7・ContactOther 11.8・KernelBlow 10.1・KernelPrepare 5.5・WeaponClash 4.7・ContactClash 4.7・KernelPrepareMiss 4.6・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.7・Cut 0.7・Snap 0.6・Control 0.5・RunMass 0.5・SnapStiffness 0.3・DriveFighter 0.3・ApplyControl 0.3・Debris 0.3・SweepSetup 0.3
- 種 1 の 12.35 s: **19.3**（破片 0、GC0 1）: Weapons 17.0・SweepRun 14.7・RunCut 14.3・KernelBlow 8.8・ContactOther 7.9・WeaponClash 7.8・ContactClash 7.7・KernelPrepare 5.4・KernelPrepareMiss 3.9・KernelBlowMiss 1.6・Bepu 1.0・SweepSetup 0.8・Snap 0.8・Control 0.7・SnapFind 0.6・FighterSplit 0.5・DriveFighter 0.5・ContactSelf 0.5・ApplyControl 0.4・RunMass 0.4・ContactRepass 0.3・FighterStanding 0.3

