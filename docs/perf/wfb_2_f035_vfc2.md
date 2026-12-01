## perf vfc2（2026-12-01 09:43、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.1 s。物理 111・判断 78。
チェックサム（計測あり）: 665083953cab3233 fd8865ff673cd9ad
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.88 | 3.12 | 8.86 | 13.74 | 30.83 | 0.2% | 427 / 5 |
| 飛んでいる破片の数（描画の粒） | 166 | 79 | 548 | 718 | 798 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.642 | 16.5% | 1.91 | 2.85 | 14.02 |
| 　Perception | 0.093 | 2.4% | 0.12 | 0.12 | 7.28 |
| 　BotRead | 0.098 | 2.5% | 1.02 | 1.69 | 13.48 |
| 　BotPerceive | 0.019 | 0.5% | 0.04 | 0.08 | 1.59 |
| 　BotRead2 | 0.006 | 0.1% | 0.11 | 0.21 | 5.08 |
| 　BotChoose | 0.006 | 0.2% | 0.26 | 0.52 | 12.18 |
| 　BotExecute | 0.003 | 0.1% | 0.07 | 0.14 | 2.24 |
| 　DriveFighter | 0.428 | 11.0% | 0.75 | 1.03 | 9.64 |
| 　ApplyControl | 0.399 | 10.3% | 0.62 | 0.81 | 9.63 |
| 　FighterStamina | 0.051 | 1.3% | 0.07 | 0.06 | 1.01 |
| 　FighterStanding | 0.262 | 6.8% | 0.29 | 0.28 | 1.16 |
| 　FighterDown | 0.048 | 1.2% | 0.21 | 0.41 | 9.39 |
| 　ControlTail | 0.021 | 0.5% | 0.02 | 0.02 | 2.69 |
| PreBepu | 0.023 | 0.6% | 0.03 | 0.03 | 1.86 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.05 |
| Bepu | 0.791 | 20.4% | 1.46 | 1.97 | 12.75 |
| CanvasImpacts | 0.016 | 0.4% | 0.37 | 0.73 | 17.09 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.43 |
| Weapons | 2.178 | 56.1% | 12.03 | 11.93 | 23.38 |
| 　MayTouch | 0.055 | 1.4% | 0.05 | 0.05 | 0.58 |
| 　SweepSetup | 0.151 | 3.9% | 0.54 | 0.67 | 9.69 |
| 　SetupRelative | 0.052 | 1.4% | 0.12 | 0.10 | 0.58 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.04 | 0.22 |
| 　SweepRun | 1.776 | 45.8% | 10.29 | 9.70 | 22.87 |
| 　RunCut | 1.749 | 45.1% | 10.13 | 9.52 | 22.62 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.020 | 0.5% | 0.13 | 0.15 | 1.12 |
| 　Snap | 0.059 | 1.5% | 0.41 | 0.41 | 4.50 |
| 　SnapStiffness | 0.008 | 0.2% | 0.07 | 0.09 | 4.41 |
| 　SnapFind | 0.049 | 1.3% | 0.29 | 0.22 | 0.67 |
| 　SnapSplit | 0.000 | 0.0% | 0.05 | 0.10 | 2.33 |
| 　Bend | 0.005 | 0.1% | 0.02 | 0.03 | 0.82 |
| 　Cut | 0.023 | 0.6% | 0.45 | 0.83 | 17.83 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.59 |
| 　WeaponClash | 0.183 | 4.7% | 0.65 | 0.99 | 14.36 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.04 | 0.98 |
| 　ClashPush | 0.063 | 1.6% | 0.04 | 0.03 | 0.98 |
| 　ContactSelf | 0.779 | 20.1% | 4.23 | 5.68 | 23.14 |
| 　ContactOther | 0.905 | 23.3% | 5.29 | 3.61 | 11.68 |
| 　ContactRepass | 0.101 | 2.6% | 1.23 | 0.67 | 4.38 |
| 　ContactClash | 0.105 | 2.7% | 0.58 | 0.90 | 13.36 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.19 |
| Kicks | 0.156 | 4.0% | 0.01 | 0.02 | 6.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.34 |
| FighterSplit | 0.034 | 0.9% | 0.36 | 0.62 | 9.54 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.36 |
| PostStep | 0.024 | 0.6% | 0.04 | 0.05 | 0.37 |
| 　PostDebris | 0.021 | 0.5% | 0.03 | 0.04 | 0.15 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 | 0.17 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.36 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.906 | 23.3% | 3.27 | 2.26 | 7.69 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.08 |
| 　KernelBlow | 0.835 | 21.5% | 6.83 | 7.24 | 21.65 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.09 |
| 　KernelPrepareMiss | 0.761 | 19.6% | 2.66 | 1.75 | 7.21 |
| 　KernelBlowMiss | 0.132 | 3.4% | 1.03 | 0.92 | 3.58 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.7 / 3.3 | 2.6 / 3.7 | 18% | 0.779 / 5.68 | 52% |
| 相手の体（最初の掃き） | 19.6 / 13.4 | 7.2 / 11.5 | 56% | 0.905 / 3.61 | 33% |
| 掃き直し（2 回目以降） | 0.7 / 1.6 | 0.9 / 4.5 | 22% | 0.101 / 0.67 | 6% |
| 武器どうし | 21.6 / 8.4 | 1.4 / 0.8 | 4% | 0.105 / 0.90 | 8% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 32、Candidates 15230 / 52855、ScanSamples 79 / 205、ChunksTested 133 / 464、BridgeCells 0 / 0、FilledRebuildCells 150 / 4667、BeamRebuildCells 135 / 4121、DistanceRebuildCells 211 / 4835、ChunksCleared 167 / 580、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 19、NearSweepsRepass 1 / 9、NearSweepsClash 1 / 1、CallsSelf 2 / 3、CallsOther 20 / 14、CallsRepass 1 / 2、CallsClash 22 / 8

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 11.08 s: **30.8**（破片 0、GC0 2）: Weapons 20.3・WeaponClash 14.4・ContactClash 13.4・SweepSetup 9.7・Control 9.6・BotRead 8.0・ContactOther 5.3・SweepRun 5.3・RunCut 5.3・BotRead2 5.1・Snap 4.1・KernelBlow 3.5・SnapSplit 2.3・BotExecute 2.2・KernelPrepare 1.8・SnapStiffness 1.4・DriveFighter 1.4・KernelPrepareMiss 1.0・ClashAfter 1.0・Bepu 0.6・ApplyControl 0.4
- 種 1 の 8.70 s: **24.8**（破片 0、GC0 0）: Weapons 23.4・ContactSelf 23.1・SweepRun 22.9・RunCut 22.6・KernelBlow 21.6・KernelBlowMiss 2.1・KernelPrepare 0.9・Bepu 0.6・Control 0.4・KernelPrepareMiss 0.4
- 種 1 の 17.45 s: **24.5**（破片 2、GC0 0）: Weapons 22.7・Cut 17.8・ContactSelf 4.7・SweepRun 4.4・RunCut 4.3・KernelBlow 2.5・KernelPrepare 1.7・KernelPrepareMiss 1.3・Bepu 0.9・KernelBlowMiss 0.7・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 16.45 s: **22.8**（破片 1、GC0 0）: Bepu 11.3・Control 9.9・DriveFighter 9.6・ApplyControl 9.6・FighterDown 9.4・Weapons 1.4・ContactSelf 1.3・SweepRun 1.2・RunCut 1.2・KernelBlow 0.6・KernelPrepare 0.6・KernelPrepareMiss 0.4
- 種 1 の 8.68 s: **22.6**（破片 0、GC0 0）: Weapons 21.3・ContactSelf 21.1・SweepRun 21.0・RunCut 20.8・KernelBlow 19.9・KernelBlowMiss 2.4・KernelPrepare 0.9・Bepu 0.6・KernelPrepareMiss 0.5・Control 0.4
- 種 1 の 10.75 s: **19.3**（破片 0、GC0 0）: CanvasImpacts 17.1・Bepu 0.9・Control 0.7・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 7.13 s: **18.0**（破片 0、GC0 0）: Weapons 12.4・SweepRun 10.8・RunCut 10.8・ContactOther 8.9・KernelBlow 5.5・KernelPrepare 5.2・Bepu 4.8・KernelPrepareMiss 4.6・ContactRepass 2.9・KernelBlowMiss 1.2・Control 0.6・Snap 0.6・SweepSetup 0.5・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.72 s: **17.7**（破片 0、GC0 0）: Weapons 16.3・ContactSelf 16.1・SweepRun 15.8・RunCut 15.6・KernelBlow 14.8・KernelBlowMiss 1.5・KernelPrepare 0.8・Bepu 0.7・Control 0.4・DriveFighter 0.3・KernelPrepareMiss 0.3・ApplyControl 0.3
- 種 1 の 10.35 s: **17.3**（破片 0、GC0 0）: Weapons 12.8・SweepRun 12.0・RunCut 11.7・ContactOther 10.9・KernelBlow 8.2・KernelPrepare 3.5・KernelPrepareMiss 2.9・FighterSplit 2.5・Control 1.3・KernelBlowMiss 1.0・ContactSelf 0.9・BotRead 0.9・ContactRepass 0.7・Bepu 0.6・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 10.28 s: **17.1**（破片 0、GC0 0）: Control 10.5・BotRead 10.0・Weapons 6.0・SweepRun 5.1・RunCut 5.1・ContactOther 3.9・KernelPrepare 2.7・KernelPrepareMiss 2.4・KernelBlow 2.4・ContactSelf 1.3・ContactRepass 0.6・Bepu 0.6・KernelBlowMiss 0.6・SweepSetup 0.5・DriveFighter 0.3・ApplyControl 0.3

