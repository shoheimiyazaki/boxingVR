## perf vfc2（2026-12-01 00:55、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.6 s。物理 110・判断 78。
チェックサム（計測あり）: 3983f91858aa3271 d0bae6004e47b0c1
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.69 | 1.85 | 8.79 | 15.53 | 25.68 | 0.7% | 316 / 1 |
| 飛んでいる破片の数（描画の粒） | 60 | 52 | 190 | 215 | 222 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.509 | 18.9% | 1.20 | 0.95 | 12.72 |
| 　Perception | 0.067 | 2.5% | 0.17 | 0.19 | 7.70 |
| 　BotRead | 0.087 | 3.2% | 0.19 | 0.11 | 12.09 |
| 　DriveFighter | 0.337 | 12.5% | 0.73 | 0.62 | 3.73 |
| 　ApplyControl | 0.328 | 12.2% | 0.71 | 0.60 | 3.63 |
| 　FighterStamina | 0.052 | 1.9% | 0.12 | 0.10 | 0.51 |
| 　FighterStanding | 0.204 | 7.6% | 0.50 | 0.42 | 1.67 |
| 　FighterDown | 0.037 | 1.4% | 0.00 | 0.01 | 3.01 |
| 　ControlTail | 0.017 | 0.6% | 0.10 | 0.03 | 3.53 |
| PreBepu | 0.018 | 0.7% | 0.04 | 0.03 | 0.24 |
| 　Remember | 0.007 | 0.3% | 0.01 | 0.01 | 0.04 |
| Bepu | 0.725 | 26.9% | 1.48 | 1.36 | 12.77 |
| CanvasImpacts | 0.015 | 0.6% | 0.03 | 0.02 | 8.72 |
| FistHits | 0.004 | 0.1% | 0.02 | 0.03 | 0.47 |
| Weapons | 1.354 | 50.3% | 14.93 | 16.81 | 24.17 |
| 　MayTouch | 0.037 | 1.4% | 0.11 | 0.10 | 0.18 |
| 　SweepSetup | 0.134 | 5.0% | 1.33 | 1.37 | 8.54 |
| 　SetupRelative | 0.057 | 2.1% | 0.76 | 0.65 | 1.76 |
| 　SetupFar | 0.017 | 0.6% | 0.11 | 0.11 | 0.17 |
| 　SweepRun | 1.027 | 38.1% | 11.34 | 12.15 | 19.63 |
| 　RunCut | 1.005 | 37.3% | 11.04 | 11.76 | 19.19 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.015 | 0.6% | 0.23 | 0.29 | 1.59 |
| 　Snap | 0.059 | 2.2% | 0.91 | 1.23 | 6.95 |
| 　SnapStiffness | 0.008 | 0.3% | 0.22 | 0.37 | 6.75 |
| 　SnapFind | 0.050 | 1.8% | 0.59 | 0.68 | 1.33 |
| 　SnapSplit | 0.001 | 0.0% | 0.09 | 0.17 | 4.08 |
| 　Bend | 0.006 | 0.2% | 0.06 | 0.10 | 1.14 |
| 　Cut | 0.020 | 0.8% | 0.83 | 1.54 | 13.75 |
| 　Debris | 0.004 | 0.1% | 0.18 | 0.34 | 7.33 |
| 　WeaponClash | 0.048 | 1.8% | 0.39 | 0.55 | 9.19 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.82 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactOther | 1.102 | 40.9% | 11.79 | 13.21 | 20.32 |
| 　ContactRepass | 0.106 | 3.9% | 1.64 | 1.26 | 5.05 |
| 　ContactClash | 0.036 | 1.3% | 0.36 | 0.52 | 9.17 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.15 |
| Kicks | 0.018 | 0.7% | 0.03 | 0.00 | 6.13 |
| Elbows | 0.001 | 0.1% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.027 | 1.0% | 0.08 | 0.09 | 6.39 |
| After | 0.006 | 0.2% | 0.02 | 0.02 | 0.38 |
| PostStep | 0.011 | 0.4% | 0.05 | 0.07 | 0.77 |
| 　PostDebris | 0.008 | 0.3% | 0.04 | 0.06 | 0.76 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.47 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 0.470 | 17.4% | 3.38 | 2.77 | 8.52 |
| 　KernelPose | 0.002 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelBlow | 0.530 | 19.7% | 7.62 | 8.96 | 17.16 |
| 　FinishReplay | 0.002 | 0.1% | 0.04 | 0.07 | 1.19 |
| 　KernelPrepareMiss | 0.383 | 14.2% | 2.61 | 1.96 | 8.08 |
| 　KernelBlowMiss | 0.114 | 4.2% | 1.36 | 1.19 | 5.33 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 12.4 / 17.3 | 6.9 / 25.5 | 75% | 1.102 / 13.21 | 88% |
| 掃き直し（2 回目以降） | 0.6 / 3.9 | 1.1 / 8.5 | 25% | 0.106 / 1.26 | 8% |
| 武器どうし | 7.4 / 4.9 | 0.0 / 0.2 | 0% | 0.036 / 0.52 | 3% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 8 / 39、Candidates 6051 / 32526、ScanSamples 53 / 208、ChunksTested 141 / 847、BridgeCells 0 / 0、FilledRebuildCells 168 / 1000、BeamRebuildCells 115 / 4462、DistanceRebuildCells 156 / 3292、ChunksCleared 147 / 1157、NearSweepsSelf 0 / 0、NearSweepsOther 7 / 28、NearSweepsRepass 1 / 11、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 12 / 16、CallsRepass 1 / 4、CallsClash 7 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 20.82 s: **25.7**（破片 0、GC0 1）: Weapons 24.2・Cut 13.7・ContactOther 8.8・SweepRun 8.2・RunCut 8.2・KernelBlow 5.0・KernelPrepare 3.1・KernelPrepareMiss 2.5・KernelBlowMiss 1.5・ContactRepass 1.3・Bepu 0.8・SweepSetup 0.8・Snap 0.6・Control 0.6・SnapFind 0.5・Bend 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 35.93 s: **23.8**（破片 0、GC0 1）: Weapons 21.2・WeaponClash 9.2・ContactClash 9.2・SweepSetup 8.5・ContactOther 7.8・Snap 4.4・SnapSplit 4.1・Cut 3.6・SweepRun 3.6・RunCut 3.4・KernelBlow 2.6・KernelBlowMiss 1.5・Control 1.4・Bepu 0.9・Perception 0.9・Bend 0.9・KernelPrepare 0.8・KernelPrepareMiss 0.7・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 20.07 s: **23.1**（破片 0、GC0 0）: Weapons 21.2・ContactOther 20.3・SweepRun 19.6・RunCut 19.2・KernelBlow 16.7・KernelPrepare 2.5・KernelPrepareMiss 1.1・Bepu 0.9・KernelBlowMiss 0.9・Control 0.8・Snap 0.5・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.4・Cut 0.4・RunMass 0.4
- 種 1 の 17.23 s: **22.8**（破片 0、GC0 0）: Weapons 20.5・ContactOther 20.0・SweepRun 18.7・RunCut 18.1・KernelBlow 17.2・KernelPrepare 0.9・Bepu 0.9・Snap 0.8・Control 0.7・SnapFind 0.7・FighterSplit 0.6・RunMass 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4・SweepSetup 0.4
- 種 1 の 7.40 s: **21.5**（破片 0、GC0 0）: Weapons 18.8・SweepRun 15.6・RunCut 15.5・ContactOther 13.9・KernelBlow 10.7・KernelPrepare 4.8・KernelPrepareMiss 4.3・ContactRepass 4.1・KernelBlowMiss 2.2・SweepSetup 2.0・SetupRelative 1.6・Bepu 1.3・Control 1.2・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6・Snap 0.5・SnapFind 0.4
- 種 1 の 5.82 s: **21.1**（破片 0、GC0 0）: Weapons 17.8・ContactOther 9.4・SweepRun 8.3・Cut 8.0・Debris 7.3・RunCut 6.7・KernelBlow 5.9・FinishReplay 1.2・Control 1.2・Bepu 0.9・DriveFighter 0.9・ApplyControl 0.8・PostStep 0.8・PostDebris 0.8・KernelPrepare 0.7・SweepSetup 0.6・FighterStanding 0.6・SetupRelative 0.5・Snap 0.5・KernelPrepareMiss 0.4・RunMass 0.4・SnapFind 0.4
- 種 2 の 20.08 s: **20.3**（破片 0、GC0 0）: Weapons 18.5・ContactOther 17.7・SweepRun 17.3・RunCut 16.9・KernelBlow 14.6・KernelPrepare 2.3・Bepu 1.0・KernelPrepareMiss 1.0・KernelBlowMiss 0.8・Control 0.7・Snap 0.4・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・RunMass 0.3・SweepSetup 0.3
- 種 1 の 7.62 s: **19.6**（破片 0、GC0 0）: Weapons 16.7・SweepRun 13.2・RunCut 13.1・ContactOther 10.7・KernelBlow 8.4・ContactRepass 5.0・KernelPrepare 4.7・KernelPrepareMiss 3.7・SweepSetup 1.8・KernelBlowMiss 1.7・SetupRelative 1.4・Bepu 1.4・Control 1.3・DriveFighter 0.9・ApplyControl 0.9・Snap 0.8・SnapFind 0.7・FighterStanding 0.6・WeaponClash 0.3
- 種 1 の 6.95 s: **19.0**（破片 0、GC0 0）: Weapons 12.8・ContactOther 11.3・SweepRun 10.3・RunCut 10.3・KernelPrepare 7.1・KernelPrepareMiss 6.9・Bepu 4.7・KernelBlow 3.2・SweepSetup 1.7・KernelBlowMiss 1.3・SetupRelative 1.3・Control 1.2・DriveFighter 0.9・ApplyControl 0.9・ContactRepass 0.8・FighterStanding 0.6・WeaponClash 0.3
- 種 1 の 20.98 s: **18.8**（破片 0、GC0 0）: Weapons 17.2・ContactOther 15.5・SweepRun 14.2・RunCut 13.3・KernelBlow 10.6・KernelPrepare 2.7・KernelPrepareMiss 1.5・Snap 1.3・SnapFind 1.2・KernelBlowMiss 0.9・ContactRepass 0.9・Bepu 0.8・RunMass 0.8・SweepSetup 0.7・Control 0.6・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4

