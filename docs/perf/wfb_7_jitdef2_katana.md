## perf katana（2026-12-01 08:46、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.5 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.12 | 1.73 | 10.36 | 15.37 | 112.60 | 0.8% | 438 / 6 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.491 | 15.7% | 1.67 | 2.07 | 11.37 |
| 　Perception | 0.123 | 3.9% | 0.50 | 0.71 | 9.94 |
| 　BotRead | 0.020 | 0.6% | 0.09 | 0.11 | 0.93 |
| 　DriveFighter | 0.333 | 10.7% | 1.05 | 1.21 | 10.19 |
| 　ApplyControl | 0.324 | 10.4% | 1.02 | 1.19 | 10.18 |
| 　FighterStamina | 0.051 | 1.6% | 0.12 | 0.11 | 1.49 |
| 　FighterStanding | 0.213 | 6.8% | 0.60 | 0.57 | 1.63 |
| 　FighterDown | 0.027 | 0.9% | 0.21 | 0.42 | 9.98 |
| 　ControlTail | 0.012 | 0.4% | 0.04 | 0.03 | 0.08 |
| PreBepu | 0.021 | 0.7% | 0.06 | 0.05 | 0.46 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.23 |
| Bepu | 0.548 | 17.6% | 1.92 | 2.70 | 14.31 |
| CanvasImpacts | 0.012 | 0.4% | 0.03 | 0.02 | 8.97 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.19 |
| Weapons | 1.937 | 62.1% | 14.46 | 15.40 | 24.95 |
| 　MayTouch | 0.044 | 1.4% | 0.07 | 0.07 | 0.25 |
| 　SweepSetup | 0.140 | 4.5% | 0.70 | 0.89 | 9.87 |
| 　SetupRelative | 0.039 | 1.2% | 0.10 | 0.09 | 0.20 |
| 　SetupFar | 0.024 | 0.8% | 0.09 | 0.08 | 0.30 |
| 　SweepRun | 1.527 | 49.0% | 12.00 | 12.33 | 22.86 |
| 　RunCut | 1.485 | 47.6% | 11.70 | 11.96 | 22.18 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.033 | 1.1% | 0.26 | 0.32 | 1.75 |
| 　Snap | 0.095 | 3.0% | 1.04 | 1.37 | 16.17 |
| 　SnapStiffness | 0.017 | 0.5% | 0.55 | 0.92 | 16.05 |
| 　SnapFind | 0.076 | 2.4% | 0.48 | 0.44 | 0.87 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.30 |
| 　Bend | 0.007 | 0.2% | 0.08 | 0.12 | 1.87 |
| 　Cut | 0.019 | 0.6% | 0.17 | 0.22 | 2.03 |
| 　Debris | 0.004 | 0.1% | 0.09 | 0.14 | 1.95 |
| 　WeaponClash | 0.493 | 15.8% | 5.47 | 5.53 | 17.20 |
| 　ClashAfter | 0.003 | 0.1% | 0.08 | 0.12 | 1.90 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 0.454 | 14.6% | 0.64 | 0.58 | 5.95 |
| 　ContactOther | 0.755 | 24.2% | 7.12 | 8.09 | 20.49 |
| 　ContactRepass | 0.116 | 3.7% | 0.79 | 0.74 | 2.17 |
| 　ContactClash | 0.476 | 15.3% | 5.36 | 5.37 | 17.10 |
| Disconnect | 0.003 | 0.1% | 0.14 | 0.22 | 4.82 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.25 |
| FighterSplit | 0.040 | 1.3% | 0.30 | 0.20 | 7.88 |
| After | 0.006 | 0.2% | 0.03 | 0.04 | 1.85 |
| PostStep | 0.051 | 1.6% | 2.39 | 4.71 | 111.40 |
| 　PostDebris | 0.025 | 0.8% | 0.06 | 0.06 | 0.17 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.16 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.024 | 0.8% | 2.32 | 4.64 | 111.40 |
| 　RoundWorld | 0.000 | 0.0% | 0.02 | 0.03 | 0.80 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.42 |
| 　RoundBodies | 0.020 | 0.6% | 1.99 | 3.98 | 95.42 |
| 　BodyGrid | 0.008 | 0.3% | 0.82 | 1.65 | 39.57 |
| 　BodyRigid | 0.001 | 0.0% | 0.10 | 0.20 | 4.83 |
| 　BodyParts | 0.002 | 0.1% | 0.19 | 0.38 | 9.17 |
| 　BodyBridges | 0.009 | 0.3% | 0.87 | 1.74 | 41.68 |
| 　RoundArm | 0.003 | 0.1% | 0.30 | 0.60 | 14.29 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.15 |
| 　KernelPrepare | 0.782 | 25.1% | 4.76 | 4.41 | 7.55 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.693 | 22.2% | 6.88 | 7.50 | 17.97 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.03 | 0.23 |
| 　KernelPrepareMiss | 0.620 | 19.9% | 3.62 | 3.43 | 6.38 |
| 　KernelBlowMiss | 0.111 | 3.6% | 0.64 | 0.65 | 2.00 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.7 | 2.8 / 2.5 | 4% | 0.454 / 0.58 | 4% |
| 相手の体（最初の掃き） | 15.8 / 17.2 | 7.1 / 36.3 | 54% | 0.755 / 8.09 | 55% |
| 掃き直し（2 回目以降） | 1.2 / 2.9 | 2.0 / 11.7 | 17% | 0.116 / 0.74 | 5% |
| 武器どうし | 12.1 / 12.2 | 4.0 / 16.8 | 25% | 0.476 / 5.37 | 36% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 73、Candidates 11120 / 68297、ScanSamples 182 / 847、ChunksTested 208 / 1130、BridgeCells 0 / 0、FilledRebuildCells 825 / 36146、BeamRebuildCells 310 / 8252、DistanceRebuildCells 270 / 3529、ChunksCleared 274 / 2161、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 39、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 18、CallsRepass 1 / 3、CallsClash 12 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **112.6**（破片 0、GC0 8）: PostStep 111.4・PostRound 111.4・RoundBodies 95.4・BodyBridges 41.7・BodyGrid 39.6・RoundArm 14.3・BodyParts 9.2・BodyRigid 4.8・RoundWorld 0.8・Bepu 0.5・RoundSpawn 0.4・Weapons 0.4・ContactSelf 0.3
- 種 1 の 12.33 s: **31.9**（破片 0、GC0 1）: Weapons 24.9・WeaponClash 16.8・ContactClash 16.7・SweepRun 13.4・RunCut 13.0・SweepSetup 9.9・KernelBlow 6.5・KernelPrepare 6.4・ContactOther 5.6・KernelPrepareMiss 4.9・Disconnect 4.8・ContactRepass 1.6・Snap 1.1・Bepu 1.0・KernelBlowMiss 1.0・Control 0.7・SnapFind 0.7・ContactSelf 0.6・SnapStiffness 0.4・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・FighterStanding 0.3
- 種 1 の 1.82 s: **31.4**（破片 0、GC0 0）: Weapons 19.7・SweepRun 16.9・RunCut 16.5・WeaponClash 9.8・ContactClash 9.6・ContactOther 9.1・KernelBlow 8.8・Bepu 8.7・KernelPrepare 7.6・KernelPrepareMiss 6.3・Control 1.9・Snap 1.6・DriveFighter 1.4・ApplyControl 1.4・SnapStiffness 1.1・FighterStanding 1.0・KernelBlowMiss 1.0・After 0.6・SweepSetup 0.6・SnapFind 0.4・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 13.13 s: **26.5**（破片 0、GC0 1）: Bepu 14.3・Weapons 10.3・SweepRun 8.4・RunCut 8.0・ContactOther 6.3・KernelBlow 4.4・KernelPrepare 3.5・WeaponClash 2.5・KernelPrepareMiss 2.4・ContactClash 2.4・Control 1.4・Perception 1.0・SweepSetup 0.7・Snap 0.7・ContactRepass 0.7・KernelBlowMiss 0.6・SnapFind 0.6・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4
- 種 2 の 1.78 s: **25.8**（破片 0、GC0 0）: Weapons 24.1・SweepRun 22.9・RunCut 22.2・ContactOther 20.5・KernelBlow 18.0・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.0・Bepu 0.7・Control 0.7・RunMass 0.6・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・SweepSetup 0.3・ApplyControl 0.3・Perception 0.3
- 種 1 の 1.80 s: **25.6**（破片 0、GC0 1）: Weapons 21.9・SweepRun 17.4・RunCut 16.8・WeaponClash 13.8・KernelBlow 12.0・ContactClash 11.8・ContactOther 7.6・KernelPrepare 4.7・KernelPrepareMiss 4.0・Control 2.0・Debris 2.0・ClashAfter 1.9・Bepu 1.5・DriveFighter 1.4・ApplyControl 1.4・Snap 1.3・KernelBlowMiss 1.1・FighterStanding 1.0・SnapStiffness 1.0・SweepSetup 0.6・RunMass 0.6・Perception 0.3・Cut 0.3
- 種 1 の 6.02 s: **23.7**（破片 0、GC0 1）: Weapons 20.3・SweepRun 17.1・RunCut 16.5・KernelBlow 14.9・ContactOther 13.4・ContactSelf 5.7・Control 1.6・KernelPrepare 1.5・DriveFighter 1.0・Bepu 1.0・KernelPrepareMiss 1.0・ApplyControl 1.0・Bend 0.9・SweepSetup 0.8・FighterStanding 0.7・Cut 0.7・FighterSplit 0.5・Perception 0.5・Snap 0.5・RunMass 0.5・SnapFind 0.4・KernelBlowMiss 0.4
- 種 2 の 5.17 s: **22.2**（破片 0、GC0 0）: Bepu 11.6・Control 10.3・DriveFighter 10.2・ApplyControl 10.2・FighterDown 10.0
- 種 1 の 1.90 s: **22.2**（破片 0、GC0 0）: Weapons 18.4・SweepRun 16.9・RunCut 16.9・ContactOther 12.0・KernelBlow 10.2・KernelPrepare 6.6・KernelPrepareMiss 5.5・WeaponClash 5.4・ContactClash 5.4・Control 1.9・Bepu 1.6・DriveFighter 1.4・ApplyControl 1.4・FighterStanding 1.1・KernelBlowMiss 0.6・ContactRepass 0.6・Snap 0.6・SnapFind 0.5・SweepSetup 0.4・Perception 0.3
- 種 1 の 4.98 s: **21.5**（破片 0、GC0 0）: Control 11.4・Perception 9.9・Weapons 9.0・SweepRun 7.6・RunCut 6.8・ContactOther 5.8・KernelBlow 4.2・KernelPrepare 2.5・KernelPrepareMiss 2.0・ContactSelf 1.2・WeaponClash 1.1・ContactClash 1.1・DriveFighter 1.0・ApplyControl 0.9・RunMass 0.8・Bepu 0.8・FighterStanding 0.7・BotRead 0.4・Snap 0.4・ContactRepass 0.4・SnapFind 0.3

