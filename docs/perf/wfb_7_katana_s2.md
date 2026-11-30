## perf katana（2026-12-01 08:42、GRANDEDESKTOP）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.1 s。物理 111・判断 78。
チェックサム（計測あり）: d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.07 | 2.70 | 10.08 | 15.62 | 203.33 | 0.7% | 244 / 5 |
| 飛んでいる破片の数（描画の粒） | 195 | 206 | 542 | 561 | 603 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.818 | 20.1% | 2.83 | 2.83 | 13.58 |
| 　Perception | 0.188 | 4.6% | 0.83 | 0.83 | 9.67 |
| 　BotRead | 0.034 | 0.8% | 0.10 | 0.10 | 2.06 |
| 　DriveFighter | 0.566 | 13.9% | 1.84 | 1.84 | 13.29 |
| 　ApplyControl | 0.546 | 13.4% | 1.49 | 1.49 | 13.26 |
| 　FighterStamina | 0.081 | 2.0% | 0.15 | 0.15 | 0.68 |
| 　FighterStanding | 0.306 | 7.5% | 0.68 | 0.68 | 4.62 |
| 　FighterDown | 0.100 | 2.5% | 0.55 | 0.55 | 12.68 |
| 　ControlTail | 0.023 | 0.6% | 0.04 | 0.04 | 0.67 |
| PreBepu | 0.039 | 1.0% | 0.06 | 0.06 | 0.93 |
| 　Remember | 0.019 | 0.5% | 0.03 | 0.03 | 0.81 |
| Bepu | 0.970 | 23.9% | 3.84 | 3.84 | 30.59 |
| CanvasImpacts | 0.030 | 0.7% | 0.61 | 0.61 | 13.58 |
| FistHits | 0.007 | 0.2% | 0.02 | 0.02 | 0.22 |
| Weapons | 1.991 | 49.0% | 15.12 | 15.12 | 66.45 |
| 　MayTouch | 0.052 | 1.3% | 0.09 | 0.09 | 0.30 |
| 　SweepSetup | 0.167 | 4.1% | 1.26 | 1.26 | 11.83 |
| 　SetupRelative | 0.044 | 1.1% | 0.08 | 0.08 | 0.17 |
| 　SetupFar | 0.030 | 0.7% | 0.09 | 0.09 | 0.31 |
| 　SweepRun | 1.489 | 36.6% | 11.31 | 11.31 | 63.90 |
| 　RunCut | 1.441 | 35.5% | 10.71 | 10.71 | 60.07 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.036 | 0.9% | 0.43 | 0.43 | 1.35 |
| 　Snap | 0.097 | 2.4% | 1.26 | 1.26 | 21.10 |
| 　SnapStiffness | 0.027 | 0.7% | 1.00 | 1.00 | 20.83 |
| 　SnapFind | 0.066 | 1.6% | 0.25 | 0.25 | 2.07 |
| 　SnapSplit | 0.002 | 0.1% | 0.00 | 0.00 | 5.39 |
| 　Bend | 0.008 | 0.2% | 0.09 | 0.09 | 1.09 |
| 　Cut | 0.031 | 0.8% | 0.74 | 0.74 | 11.25 |
| 　Debris | 0.006 | 0.2% | 0.12 | 0.12 | 0.93 |
| 　WeaponClash | 0.404 | 9.9% | 4.30 | 4.30 | 26.70 |
| 　ClashAfter | 0.002 | 0.1% | 0.04 | 0.04 | 1.70 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 0.431 | 10.6% | 0.47 | 0.47 | 4.83 |
| 　ContactOther | 0.863 | 21.2% | 8.81 | 8.81 | 61.16 |
| 　ContactRepass | 0.124 | 3.1% | 0.50 | 0.50 | 2.26 |
| 　ContactClash | 0.379 | 9.3% | 4.21 | 4.21 | 26.54 |
| Disconnect | 0.004 | 0.1% | 0.00 | 0.00 | 2.35 |
| Kicks | 0.003 | 0.1% | 0.00 | 0.00 | 0.04 |
| Elbows | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.065 | 1.6% | 1.16 | 1.16 | 10.03 |
| After | 0.012 | 0.3% | 0.05 | 0.05 | 0.50 |
| PostStep | 0.117 | 2.9% | 8.46 | 8.46 | 201.51 |
| 　PostDebris | 0.027 | 0.7% | 0.05 | 0.05 | 0.14 |
| 　PostWounds | 0.000 | 0.0% | 0.01 | 0.01 | 0.21 |
| 　PostSwings | 0.003 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.085 | 2.1% | 8.40 | 8.40 | 201.51 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 0.88 |
| 　RoundSpawn | 0.000 | 0.0% | 0.03 | 0.03 | 0.60 |
| 　RoundBodies | 0.074 | 1.8% | 7.44 | 7.44 | 178.63 |
| 　RoundArm | 0.009 | 0.2% | 0.86 | 0.86 | 20.59 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　KernelPrepare | 0.749 | 18.4% | 3.27 | 3.27 | 8.15 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.11 |
| 　KernelBlow | 0.681 | 16.7% | 7.38 | 7.38 | 54.63 |
| 　FinishReplay | 0.004 | 0.1% | 0.15 | 0.15 | 2.93 |
| 　KernelPrepareMiss | 0.593 | 14.6% | 2.51 | 2.51 | 8.15 |
| 　KernelBlowMiss | 0.100 | 2.5% | 0.58 | 0.58 | 1.97 |
| （枠の外） | 0.007 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 2.5 | 2.4 / 1.6 | 3% | 0.431 / 0.47 | 3% |
| 相手の体（最初の掃き） | 17.1 / 19.7 | 7.6 / 26.1 | 54% | 0.863 / 8.81 | 63% |
| 掃き直し（2 回目以降） | 1.2 / 2.1 | 2.0 / 6.6 | 14% | 0.124 / 0.50 | 4% |
| 武器どうし | 14.0 / 12.2 | 3.3 / 13.7 | 29% | 0.379 / 4.21 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 48、Candidates 10121 / 43123、ScanSamples 167 / 722、ChunksTested 169 / 812、BridgeCells 0 / 0、FilledRebuildCells 559 / 9488、BeamRebuildCells 422 / 14204、DistanceRebuildCells 338 / 16591、ChunksCleared 200 / 1749、NearSweepsSelf 2 / 2、NearSweepsOther 8 / 26、NearSweepsRepass 2 / 7、NearSweepsClash 3 / 14、CallsSelf 3 / 2、CallsOther 17 / 20、CallsRepass 1 / 2、CallsClash 14 / 12

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **203.3**（破片 0、GC0 10）: PostStep 201.5・PostRound 201.5・RoundBodies 178.6・RoundArm 20.6・RoundWorld 0.9・Bepu 0.7・RoundSpawn 0.6・Control 0.5・Weapons 0.5・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepRun 0.3・RunCut 0.3
- 種 2 の 1.78 s: **80.7**（破片 0、GC0 0）: Weapons 66.5・SweepRun 63.9・ContactOther 61.2・RunCut 60.1・KernelBlow 54.6・Control 11.3・Perception 9.7・KernelPrepare 5.3・KernelPrepareMiss 4.6・FinishReplay 2.9・WeaponClash 2.6・ContactClash 2.6・Bepu 2.5・KernelBlowMiss 1.7・ContactRepass 1.3・DriveFighter 1.2・ApplyControl 1.2・Cut 1.0・RunMass 0.9・FighterStanding 0.9・SweepSetup 0.5・Snap 0.5・BotRead 0.4・SnapFind 0.4・Debris 0.3
- 種 2 の 5.17 s: **44.7**（破片 0、GC0 0）: Bepu 30.6・Control 13.6・DriveFighter 13.3・ApplyControl 13.3・FighterDown 12.7・FighterStanding 0.3
- 種 2 の 1.77 s: **41.9**（破片 0、GC0 1）: Weapons 35.0・SweepRun 29.9・RunCut 29.1・KernelBlow 21.3・ContactOther 19.9・WeaponClash 12.4・ContactClash 12.3・KernelPrepare 7.7・KernelPrepareMiss 6.5・Control 3.5・Bepu 3.1・Perception 2.0・KernelBlowMiss 2.0・Snap 1.9・SnapStiffness 1.6・DriveFighter 1.4・Cut 1.4・ApplyControl 1.3・ContactRepass 1.0・FighterStanding 1.0・Bend 0.8・RunMass 0.6・SweepSetup 0.5・SnapFind 0.3
- 種 2 の 0.77 s: **32.9**（破片 0、GC0 1）: Weapons 27.0・WeaponClash 26.7・ContactClash 26.5・Snap 21.1・SnapStiffness 20.8・SweepRun 5.2・RunCut 5.2・KernelPrepare 2.9・Bepu 2.8・Control 2.7・KernelBlow 2.3・DriveFighter 2.0・ApplyControl 2.0・FighterStanding 1.5・KernelBlowMiss 0.4・KernelPrepareMiss 0.4・Perception 0.3
- 種 2 の 2.25 s: **31.8**（破片 0、GC0 0）: CanvasImpacts 13.6・Weapons 12.5・Cut 11.2・Bepu 3.0・Control 1.8・DriveFighter 1.4・ApplyControl 1.3・ContactSelf 1.0・FighterStanding 0.5・SweepRun 0.5・RunCut 0.5・FighterSplit 0.5・FighterDown 0.4・KernelBlow 0.4・Bend 0.3・Perception 0.3
- 種 2 の 1.85 s: **27.2**（破片 0、GC0 0）: Weapons 21.7・ContactOther 19.0・SweepRun 18.6・RunCut 17.0・KernelBlow 12.8・KernelPrepare 4.1・KernelPrepareMiss 2.9・Bepu 2.6・Control 1.6・RunMass 1.3・DriveFighter 1.1・ApplyControl 1.0・FighterSplit 1.0・ContactRepass 1.0・Cut 0.8・FighterStanding 0.8・Snap 0.7・SweepSetup 0.7・SnapFind 0.6・KernelBlowMiss 0.5・WeaponClash 0.5・Perception 0.4・ContactClash 0.4・Bend 0.3・Debris 0.3
- 種 2 の 1.83 s: **22.8**（破片 0、GC0 0）: Weapons 17.6・SweepRun 15.8・RunCut 15.2・ContactOther 14.7・KernelBlow 10.0・KernelPrepare 5.0・KernelPrepareMiss 4.4・Bepu 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.5・DriveFighter 1.0・ApplyControl 1.0・KernelBlowMiss 0.8・FighterStanding 0.7・SweepSetup 0.6・RunMass 0.5・ContactRepass 0.5・Cut 0.4・Perception 0.4・Snap 0.3
- 種 2 の 1.87 s: **22.5**（破片 0、GC0 0）: Weapons 17.2・SweepRun 15.0・RunCut 14.4・ContactOther 14.0・KernelBlow 9.6・KernelPrepare 4.7・KernelPrepareMiss 3.8・Bepu 2.6・ContactRepass 2.0・Control 1.6・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.8・FighterSplit 0.7・KernelBlowMiss 0.7・SweepSetup 0.6・RunMass 0.6・Snap 0.5・WeaponClash 0.5・Perception 0.4・SnapFind 0.4・ContactClash 0.4・Cut 0.4
- 種 2 の 25.72 s: **21.7**（破片 2、GC0 0）: Weapons 10.6・SweepRun 9.5・Bepu 9.5・RunCut 8.6・ContactOther 7.9・KernelBlow 4.6・KernelPrepare 3.9・KernelPrepareMiss 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.4・Perception 0.9・RunMass 0.9・KernelBlowMiss 0.7・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3

## perf katana（2026-12-01 08:43、GRANDEDESKTOP）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.7 s。物理 111・判断 78。
チェックサム（計測あり）: d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.34 | 2.98 | 10.60 | 16.55 | 215.86 | 0.9% | 243 / 5 |
| 飛んでいる破片の数（描画の粒） | 195 | 206 | 542 | 561 | 603 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.887 | 20.4% | 2.61 | 2.61 | 18.54 |
| 　Perception | 0.220 | 5.1% | 0.96 | 0.96 | 9.86 |
| 　BotRead | 0.034 | 0.8% | 0.07 | 0.07 | 0.73 |
| 　DriveFighter | 0.601 | 13.8% | 1.53 | 1.53 | 18.16 |
| 　ApplyControl | 0.580 | 13.4% | 1.51 | 1.51 | 18.13 |
| 　FighterStamina | 0.089 | 2.0% | 0.13 | 0.13 | 1.12 |
| 　FighterStanding | 0.325 | 7.5% | 0.55 | 0.55 | 2.25 |
| 　FighterDown | 0.102 | 2.4% | 0.75 | 0.75 | 17.38 |
| 　ControlTail | 0.025 | 0.6% | 0.04 | 0.04 | 0.11 |
| PreBepu | 0.043 | 1.0% | 0.06 | 0.06 | 0.52 |
| 　Remember | 0.021 | 0.5% | 0.03 | 0.03 | 0.26 |
| Bepu | 1.025 | 23.6% | 3.71 | 3.71 | 31.56 |
| CanvasImpacts | 0.031 | 0.7% | 0.55 | 0.55 | 12.32 |
| FistHits | 0.008 | 0.2% | 0.02 | 0.02 | 0.06 |
| Weapons | 2.122 | 48.9% | 14.89 | 14.89 | 61.03 |
| 　MayTouch | 0.059 | 1.4% | 0.09 | 0.09 | 0.24 |
| 　SweepSetup | 0.192 | 4.4% | 0.54 | 0.54 | 11.70 |
| 　SetupRelative | 0.048 | 1.1% | 0.10 | 0.10 | 0.42 |
| 　SetupFar | 0.037 | 0.8% | 0.11 | 0.11 | 1.84 |
| 　SweepRun | 1.554 | 35.8% | 12.15 | 12.15 | 58.51 |
| 　RunCut | 1.502 | 34.6% | 11.51 | 11.51 | 54.72 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.038 | 0.9% | 0.46 | 0.46 | 1.49 |
| 　Snap | 0.103 | 2.4% | 1.16 | 1.16 | 17.33 |
| 　SnapStiffness | 0.029 | 0.7% | 0.86 | 0.86 | 17.21 |
| 　SnapFind | 0.069 | 1.6% | 0.29 | 0.29 | 0.91 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 4.22 |
| 　Bend | 0.008 | 0.2% | 0.10 | 0.10 | 0.89 |
| 　Cut | 0.032 | 0.7% | 0.41 | 0.41 | 2.06 |
| 　Debris | 0.007 | 0.2% | 0.14 | 0.14 | 1.08 |
| 　WeaponClash | 0.426 | 9.8% | 2.66 | 2.66 | 19.80 |
| 　ClashAfter | 0.003 | 0.1% | 0.05 | 0.05 | 1.25 |
| 　ClashPush | 0.004 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　ContactSelf | 0.449 | 10.3% | 0.38 | 0.38 | 6.50 |
| 　ContactOther | 0.925 | 21.3% | 10.40 | 10.40 | 55.39 |
| 　ContactRepass | 0.129 | 3.0% | 0.71 | 0.71 | 2.13 |
| 　ContactClash | 0.395 | 9.1% | 2.57 | 2.57 | 19.70 |
| Disconnect | 0.005 | 0.1% | 0.01 | 0.01 | 2.33 |
| Kicks | 0.003 | 0.1% | 0.01 | 0.01 | 0.23 |
| Elbows | 0.003 | 0.1% | 0.00 | 0.00 | 0.37 |
| FighterSplit | 0.072 | 1.7% | 1.25 | 1.25 | 10.36 |
| After | 0.013 | 0.3% | 0.05 | 0.05 | 0.55 |
| PostStep | 0.123 | 2.8% | 8.97 | 8.97 | 213.74 |
| 　PostDebris | 0.028 | 0.6% | 0.04 | 0.04 | 0.37 |
| 　PostWounds | 0.000 | 0.0% | 0.01 | 0.01 | 0.21 |
| 　PostSwings | 0.003 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.091 | 2.1% | 8.91 | 8.91 | 213.74 |
| 　RoundWorld | 0.000 | 0.0% | 0.05 | 0.05 | 1.18 |
| 　RoundSpawn | 0.000 | 0.0% | 0.03 | 0.03 | 0.62 |
| 　RoundBodies | 0.080 | 1.8% | 7.97 | 7.97 | 191.21 |
| 　BodyGrid | 0.045 | 1.0% | 4.50 | 4.50 | 107.96 |
| 　BodyRigid | 0.005 | 0.1% | 0.45 | 0.45 | 10.91 |
| 　BodyParts | 0.017 | 0.4% | 1.65 | 1.65 | 39.69 |
| 　BodyBridges | 0.013 | 0.3% | 1.35 | 1.35 | 32.30 |
| 　RoundArm | 0.008 | 0.2% | 0.83 | 0.83 | 19.90 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　KernelPrepare | 0.767 | 17.6% | 3.54 | 3.54 | 6.71 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.10 |
| 　KernelBlow | 0.721 | 16.6% | 7.89 | 7.89 | 48.99 |
| 　FinishReplay | 0.005 | 0.1% | 0.16 | 0.16 | 2.94 |
| 　KernelPrepareMiss | 0.606 | 14.0% | 2.88 | 2.88 | 5.63 |
| 　KernelBlowMiss | 0.107 | 2.5% | 0.69 | 0.69 | 2.09 |
| （枠の外） | 0.009 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 2.5 | 2.4 / 1.6 | 3% | 0.449 / 0.38 | 3% |
| 相手の体（最初の掃き） | 17.1 / 19.5 | 7.6 / 31.0 | 57% | 0.925 / 10.40 | 74% |
| 掃き直し（2 回目以降） | 1.2 / 2.6 | 2.0 / 8.1 | 15% | 0.129 / 0.71 | 5% |
| 武器どうし | 14.0 / 9.9 | 3.3 / 13.8 | 25% | 0.395 / 2.57 | 18% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 54、Candidates 10121 / 45784、ScanSamples 167 / 874、ChunksTested 169 / 964、BridgeCells 0 / 0、FilledRebuildCells 559 / 648、BeamRebuildCells 422 / 14424、DistanceRebuildCells 338 / 132、ChunksCleared 200 / 1852、NearSweepsSelf 2 / 2、NearSweepsOther 8 / 31、NearSweepsRepass 2 / 8、NearSweepsClash 3 / 14、CallsSelf 3 / 3、CallsOther 17 / 19、CallsRepass 1 / 3、CallsClash 14 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **215.9**（破片 0、GC0 12）: PostStep 213.7・PostRound 213.7・RoundBodies 191.2・BodyGrid 108.0・BodyParts 39.7・BodyBridges 32.3・RoundArm 19.9・BodyRigid 10.9・RoundWorld 1.2・Bepu 0.9・RoundSpawn 0.6・Control 0.6・Weapons 0.5・DriveFighter 0.4・ContactSelf 0.4・ApplyControl 0.4・SweepRun 0.4・RunCut 0.4
- 種 2 の 1.78 s: **75.3**（破片 0、GC0 0）: Weapons 61.0・SweepRun 58.5・ContactOther 55.4・RunCut 54.7・KernelBlow 49.0・Control 11.4・Perception 9.9・KernelPrepare 5.6・KernelPrepareMiss 4.8・WeaponClash 3.1・ContactClash 3.0・FinishReplay 2.9・Bepu 2.4・KernelBlowMiss 1.8・ContactRepass 1.3・DriveFighter 1.1・ApplyControl 1.0・Cut 0.9・RunMass 0.8・FighterStanding 0.8・SweepSetup 0.5・Snap 0.5・BotRead 0.4・SnapFind 0.4・Debris 0.3
- 種 2 の 5.17 s: **50.6**（破片 0、GC0 0）: Bepu 31.6・Control 18.5・DriveFighter 18.2・ApplyControl 18.1・FighterDown 17.4・FighterStanding 0.4・Perception 0.3
- 種 2 の 1.77 s: **33.9**（破片 0、GC0 1）: Weapons 29.5・SweepRun 25.0・RunCut 24.2・ContactOther 19.1・KernelBlow 17.4・WeaponClash 7.8・ContactClash 7.7・KernelPrepare 6.7・KernelPrepareMiss 5.6・Bepu 2.7・KernelBlowMiss 1.8・Snap 1.6・Control 1.4・SnapStiffness 1.3・Cut 1.2・ContactRepass 1.0・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・Bend 0.7・RunMass 0.6・SweepSetup 0.4
- 種 2 の 1.85 s: **30.7**（破片 0、GC0 0）: Weapons 24.3・ContactOther 21.3・SweepRun 20.8・RunCut 19.1・KernelBlow 14.3・KernelPrepare 4.6・KernelPrepareMiss 3.2・Bepu 2.9・Control 2.0・RunMass 1.5・DriveFighter 1.3・FighterSplit 1.2・ApplyControl 1.2・ContactRepass 1.0・FighterStanding 0.9・Cut 0.9・Snap 0.8・SweepSetup 0.7・SnapFind 0.6・KernelBlowMiss 0.6・Perception 0.6・WeaponClash 0.5・ContactClash 0.5・Debris 0.4・Bend 0.4
- 種 2 の 1.83 s: **26.8**（破片 0、GC0 0）: Weapons 21.1・SweepRun 18.9・RunCut 18.2・ContactOther 18.0・KernelBlow 12.5・KernelPrepare 5.5・KernelPrepareMiss 4.7・Bepu 3.6・WeaponClash 1.8・Control 1.8・ContactClash 1.7・DriveFighter 1.2・ApplyControl 1.2・KernelBlowMiss 0.9・FighterStanding 0.8・SweepSetup 0.7・RunMass 0.6・Cut 0.5・Perception 0.4・ContactRepass 0.4・Snap 0.4
- 種 2 の 0.77 s: **24.6**（破片 0、GC0 1）: Weapons 20.0・WeaponClash 19.8・ContactClash 19.7・Snap 17.3・SnapStiffness 17.2・Bepu 2.2・SweepRun 2.2・RunCut 2.2・Control 2.1・KernelBlow 1.9・DriveFighter 1.6・ApplyControl 1.6・FighterStanding 1.2
- 種 2 の 25.72 s: **23.0**（破片 2、GC0 1）: Weapons 11.2・Bepu 10.1・SweepRun 9.8・RunCut 8.8・ContactOther 8.4・KernelBlow 4.8・KernelPrepare 4.0・KernelPrepareMiss 3.5・WeaponClash 1.7・ContactClash 1.6・Control 1.5・Perception 1.0・RunMass 0.9・KernelBlowMiss 0.8・SweepSetup 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 1.87 s: **22.8**（破片 0、GC0 0）: Weapons 17.6・SweepRun 15.3・RunCut 14.7・ContactOther 14.3・KernelBlow 9.7・KernelPrepare 4.8・KernelPrepareMiss 3.9・Bepu 2.6・ContactRepass 2.0・Control 1.6・DriveFighter 1.0・ApplyControl 1.0・KernelBlowMiss 0.7・FighterStanding 0.7・FighterSplit 0.7・SweepSetup 0.7・Snap 0.6・RunMass 0.6・WeaponClash 0.5・Perception 0.5・ContactClash 0.5・SnapFind 0.5・Cut 0.3
- 種 2 の 1.82 s: **20.8**（破片 0、GC0 0）: Bepu 9.7・Weapons 8.8・SweepRun 7.9・RunCut 7.7・ContactOther 6.6・KernelPrepare 4.5・KernelPrepareMiss 4.3・KernelBlow 3.1・WeaponClash 1.9・ContactClash 1.8・Control 1.5・DriveFighter 1.0・KernelBlowMiss 1.0・ApplyControl 1.0・FighterStanding 0.7・After 0.5・SweepSetup 0.4・Perception 0.3

