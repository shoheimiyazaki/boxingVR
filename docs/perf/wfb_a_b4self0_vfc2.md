## perf vfc2（2026-12-01 11:08、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4650 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 9.1 s。物理 111・判断 78。
チェックサム（計測あり）: 4b09fadb95195626 9aa96d15fab541a7
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 1.82 | 1.35 | 5.16 | 7.48 | 15.80 | 0.0% | 277 / 3 |
| 飛んでいる破片の数（描画の粒） | 73 | 41 | 263 | 570 | 598 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.417 | 22.9% | 1.30 | 1.80 | 10.71 |
| 　Perception | 0.059 | 3.2% | 0.23 | 0.25 | 0.54 |
| 　BotRead | 0.066 | 3.6% | 0.51 | 0.89 | 10.34 |
| 　BotPerceive | 0.000 | 0.0% | 0.00 | 0.01 | 0.13 |
| 　DriveFighter | 0.278 | 15.3% | 0.46 | 0.51 | 2.00 |
| 　ApplyControl | 0.273 | 15.0% | 0.44 | 0.48 | 1.99 |
| 　FighterStamina | 0.043 | 2.4% | 0.07 | 0.08 | 0.60 |
| 　FighterStanding | 0.125 | 6.9% | 0.19 | 0.21 | 1.84 |
| 　FighterDown | 0.075 | 4.1% | 0.12 | 0.15 | 0.47 |
| 　ControlTail | 0.012 | 0.7% | 0.10 | 0.16 | 3.43 |
| PreBepu | 0.018 | 1.0% | 0.03 | 0.03 | 0.25 |
| 　Remember | 0.008 | 0.5% | 0.01 | 0.01 | 0.24 |
| Bepu | 0.691 | 37.9% | 1.11 | 1.33 | 11.28 |
| CanvasImpacts | 0.010 | 0.5% | 0.01 | 0.02 | 0.45 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.00 | 0.21 |
| Weapons | 0.631 | 34.6% | 6.51 | 6.87 | 11.33 |
| 　MayTouch | 0.033 | 1.8% | 0.06 | 0.05 | 0.26 |
| 　SweepSetup | 0.084 | 4.6% | 0.48 | 0.69 | 6.35 |
| 　SetupRelative | 0.028 | 1.5% | 0.07 | 0.07 | 0.15 |
| 　SetupFar | 0.011 | 0.6% | 0.04 | 0.04 | 0.08 |
| 　SweepRun | 0.421 | 23.1% | 5.21 | 5.20 | 8.83 |
| 　RunCut | 0.405 | 22.2% | 5.04 | 4.97 | 8.48 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.012 | 0.7% | 0.16 | 0.21 | 1.13 |
| 　Snap | 0.025 | 1.4% | 0.30 | 0.33 | 2.50 |
| 　SnapStiffness | 0.003 | 0.2% | 0.04 | 0.04 | 1.51 |
| 　SnapFind | 0.021 | 1.2% | 0.22 | 0.20 | 0.38 |
| 　SnapSplit | 0.001 | 0.0% | 0.04 | 0.08 | 2.03 |
| 　Bend | 0.004 | 0.2% | 0.10 | 0.11 | 0.46 |
| 　Cut | 0.010 | 0.5% | 0.27 | 0.34 | 0.83 |
| 　Debris | 0.001 | 0.1% | 0.02 | 0.03 | 0.09 |
| 　WeaponClash | 0.042 | 2.3% | 0.31 | 0.53 | 6.08 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.002 | 0.1% | 0.00 | 0.00 | 0.05 |
| 　ContactOther | 0.475 | 26.1% | 5.45 | 5.61 | 9.38 |
| 　ContactRepass | 0.040 | 2.2% | 0.36 | 0.26 | 1.57 |
| 　ContactClash | 0.033 | 1.8% | 0.29 | 0.52 | 6.06 |
| Disconnect | 0.001 | 0.1% | 0.01 | 0.01 | 0.17 |
| Kicks | 0.011 | 0.6% | 0.10 | 0.06 | 3.42 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.022 | 1.2% | 0.50 | 0.82 | 8.20 |
| After | 0.006 | 0.3% | 0.02 | 0.02 | 0.04 |
| PostStep | 0.010 | 0.6% | 0.04 | 0.05 | 0.77 |
| 　PostDebris | 0.008 | 0.4% | 0.02 | 0.02 | 0.30 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.08 |
| 　PostRound | 0.001 | 0.0% | 0.01 | 0.02 | 0.77 |
| 　KernelPrepare | 0.213 | 11.7% | 1.54 | 1.24 | 3.46 |
| 　KernelPose | 0.001 | 0.1% | 0.01 | 0.01 | 0.11 |
| 　KernelBlow | 0.188 | 10.3% | 3.47 | 3.70 | 7.30 |
| 　FinishReplay | 0.000 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.175 | 9.6% | 1.01 | 0.75 | 2.92 |
| 　KernelBlowMiss | 0.029 | 1.6% | 0.24 | 0.21 | 0.74 |
| （枠の外） | 0.003 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 12.1 / 15.5 | 4.0 / 17.7 | 82% | 0.475 / 5.61 | 88% |
| 掃き直し（2 回目以降） | 0.3 / 1.8 | 0.6 / 3.1 | 14% | 0.040 / 0.26 | 4% |
| 武器どうし | 7.8 / 6.0 | 0.4 / 0.8 | 4% | 0.033 / 0.52 | 8% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 5 / 26、Candidates 2953 / 24100、ScanSamples 40 / 223、ChunksTested 83 / 684、BridgeCells 0 / 0、FilledRebuildCells 163 / 969、BeamRebuildCells 120 / 1772、DistanceRebuildCells 134 / 5569、ChunksCleared 86 / 653、NearSweepsSelf 0 / 0、NearSweepsOther 4 / 21、NearSweepsRepass 1 / 5、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 12 / 15、CallsRepass 0 / 2、CallsClash 8 / 5

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 37.48 s: **15.8**（破片 2、GC0 0）: FighterSplit 8.2・Weapons 4.9・ContactOther 4.1・SweepRun 3.4・RunCut 3.3・KernelBlow 2.3・Bepu 1.3・Control 1.2・KernelPrepare 1.0・SweepSetup 0.9・DriveFighter 0.9・KernelPrepareMiss 0.7・ApplyControl 0.6・ContactRepass 0.4・KernelBlowMiss 0.4・FighterDown 0.3
- 種 2 の 11.95 s: **15.1**（破片 1、GC0 0）: Bepu 11.3・Weapons 3.0・SweepRun 2.5・RunCut 2.5・ContactOther 2.4・KernelPrepare 1.3・KernelBlow 1.2・KernelPrepareMiss 1.0・Control 0.7・DriveFighter 0.4・ContactRepass 0.4・ApplyControl 0.4
- 種 2 の 34.12 s: **13.5**（破片 1、GC0 1）: Weapons 11.3・SweepSetup 6.4・WeaponClash 6.1・ContactClash 6.1・ContactOther 4.6・Snap 2.5・SnapSplit 2.0・SweepRun 1.8・RunCut 1.6・KernelBlow 1.2・Bepu 1.1・Control 0.6・KernelPrepare 0.5・Cut 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapStiffness 0.4
- 種 2 の 7.72 s: **13.4**（破片 0、GC0 0）: Control 5.7・Weapons 5.4・ContactOther 4.5・SweepRun 4.5・RunCut 4.5・ControlTail 3.4・KernelBlow 2.8・DriveFighter 2.0・ApplyControl 2.0・FighterStanding 1.8・KernelPrepare 1.7・Kicks 1.3・KernelPrepareMiss 1.2・Bepu 0.8・ContactRepass 0.7・KernelBlowMiss 0.5・Snap 0.3
- 種 2 の 10.90 s: **12.6**（破片 0、GC0 0）: Weapons 10.3・ContactOther 9.2・SweepRun 8.6・RunCut 8.1・KernelBlow 6.8・KernelPrepare 1.3・Control 0.9・Bepu 0.8・Cut 0.8・FighterSplit 0.5・Perception 0.5・RunMass 0.4・KernelPrepareMiss 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3
- 種 2 の 10.88 s: **12.4**（破片 0、GC0 0）: Weapons 10.4・ContactOther 9.4・SweepRun 8.8・RunCut 8.5・KernelBlow 7.3・KernelPrepare 1.2・Control 0.9・Bepu 0.7・Cut 0.7・Perception 0.4・KernelPrepareMiss 0.4・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3・RunMass 0.3・SnapFind 0.3
- 種 2 の 37.45 s: **12.1**（破片 1、GC0 0）: Weapons 9.9・ContactOther 8.6・SweepRun 8.5・RunCut 7.8・KernelBlow 6.7・Bepu 1.3・KernelPrepare 1.1・Control 0.7・RunMass 0.6・KernelPrepareMiss 0.6・DriveFighter 0.5・ApplyControl 0.4・SweepSetup 0.4・Cut 0.4・WeaponClash 0.4・ContactClash 0.3・KernelBlowMiss 0.3
- 種 1 の 1.52 s: **11.8**（破片 0、GC0 0）: Control 10.7・BotRead 10.3・Bepu 0.5・PostStep 0.4・PostRound 0.4・DriveFighter 0.3
- 種 2 の 12.82 s: **11.5**（破片 1、GC0 0）: Weapons 9.3・ContactOther 8.4・SweepRun 8.0・RunCut 7.7・KernelBlow 6.0・KernelPrepare 1.6・KernelPrepareMiss 0.9・Control 0.9・Bepu 0.9・Cut 0.6・Perception 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4
- 種 1 の 35.58 s: **11.1**（破片 0、GC0 0）: Control 9.6・BotRead 9.2・Bepu 0.9・Weapons 0.5・DriveFighter 0.4・ApplyControl 0.4

