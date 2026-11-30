## perf vfc2（2026-12-01 00:55、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 29.8 s。物理 110・判断 78。
チェックサム（計測あり）: 68dff3d546caf5e2 d6a46b45d191bede
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 6.08 | 5.73 | 13.38 | 19.50 | 62.78 | 1.9% | 555 / 1 |
| 飛んでいる破片の数（描画の粒） | 196 | 70 | 803 | 1050 | 1135 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.574 | 9.4% | 1.38 | 2.03 | 14.34 |
| 　Perception | 0.102 | 1.7% | 0.43 | 0.67 | 8.37 |
| 　BotRead | 0.083 | 1.4% | 0.39 | 0.69 | 13.86 |
| 　BotPerceive | 0.008 | 0.1% | 0.00 | 0.00 | 1.11 |
| 　BotRead2 | 0.004 | 0.1% | 0.00 | 0.00 | 5.37 |
| 　BotChoose | 0.005 | 0.1% | 0.00 | 0.00 | 12.69 |
| 　BotExecute | 0.002 | 0.0% | 0.00 | 0.00 | 2.68 |
| 　DriveFighter | 0.375 | 6.2% | 0.54 | 0.63 | 10.39 |
| 　ApplyControl | 0.358 | 5.9% | 0.52 | 0.61 | 3.87 |
| 　FighterStamina | 0.054 | 0.9% | 0.09 | 0.11 | 0.33 |
| 　FighterStanding | 0.152 | 2.5% | 0.28 | 0.38 | 1.83 |
| 　FighterDown | 0.116 | 1.9% | 0.08 | 0.05 | 3.25 |
| 　ControlTail | 0.012 | 0.2% | 0.02 | 0.03 | 0.20 |
| PreBepu | 0.020 | 0.3% | 0.03 | 0.04 | 0.26 |
| 　Remember | 0.009 | 0.2% | 0.01 | 0.02 | 0.25 |
| Bepu | 0.785 | 12.9% | 1.46 | 1.57 | 14.06 |
| CanvasImpacts | 0.015 | 0.2% | 0.02 | 0.02 | 10.25 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.48 |
| Weapons | 4.587 | 75.5% | 21.78 | 25.23 | 59.89 |
| 　MayTouch | 0.057 | 0.9% | 0.06 | 0.05 | 0.23 |
| 　SweepSetup | 0.174 | 2.9% | 0.76 | 1.17 | 8.60 |
| 　SetupRelative | 0.049 | 0.8% | 0.06 | 0.05 | 0.22 |
| 　SetupFar | 0.033 | 0.5% | 0.06 | 0.06 | 0.28 |
| 　SweepRun | 4.012 | 66.0% | 19.35 | 22.21 | 57.72 |
| 　RunCut | 3.967 | 65.3% | 18.78 | 21.47 | 56.20 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RunMass | 0.033 | 0.5% | 0.52 | 0.68 | 2.46 |
| 　Snap | 0.114 | 1.9% | 0.88 | 0.95 | 8.71 |
| 　SnapStiffness | 0.015 | 0.3% | 0.33 | 0.23 | 8.43 |
| 　SnapFind | 0.096 | 1.6% | 0.43 | 0.54 | 1.04 |
| 　SnapSplit | 0.001 | 0.0% | 0.10 | 0.17 | 3.39 |
| 　Bend | 0.009 | 0.2% | 0.09 | 0.14 | 1.88 |
| 　Cut | 0.023 | 0.4% | 0.42 | 0.48 | 5.06 |
| 　Debris | 0.004 | 0.1% | 0.09 | 0.11 | 1.37 |
| 　WeaponClash | 0.124 | 2.0% | 0.50 | 0.88 | 9.27 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 1.37 |
| 　ClashPush | 0.042 | 0.7% | 0.00 | 0.00 | 1.55 |
| 　ContactSelf | 3.424 | 56.3% | 17.54 | 21.94 | 59.12 |
| 　ContactOther | 0.775 | 12.7% | 2.77 | 1.54 | 15.78 |
| 　ContactRepass | 0.083 | 1.4% | 0.34 | 0.19 | 7.10 |
| 　ContactClash | 0.068 | 1.1% | 0.48 | 0.86 | 9.24 |
| Disconnect | 0.002 | 0.0% | 0.03 | 0.05 | 0.96 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.49 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.048 | 0.8% | 0.82 | 1.15 | 15.15 |
| After | 0.006 | 0.1% | 0.02 | 0.03 | 0.36 |
| PostStep | 0.028 | 0.5% | 0.08 | 0.08 | 0.69 |
| 　PostDebris | 0.024 | 0.4% | 0.08 | 0.08 | 0.68 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.31 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| 　KernelPrepare | 2.193 | 36.1% | 4.62 | 4.11 | 12.77 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.02 | 0.03 |
| 　KernelBlow | 1.761 | 29.0% | 14.12 | 17.33 | 53.28 |
| 　FinishReplay | 0.004 | 0.1% | 0.03 | 0.04 | 4.28 |
| 　KernelPrepareMiss | 1.860 | 30.6% | 3.05 | 2.25 | 9.73 |
| 　KernelBlowMiss | 0.289 | 4.8% | 1.02 | 1.39 | 5.37 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.3 / 16.2 | 15.7 / 22.9 | 74% | 3.424 / 21.94 | 89% |
| 相手の体（最初の掃き） | 19.2 / 10.9 | 7.0 / 6.2 | 20% | 0.775 / 1.54 | 6% |
| 掃き直し（2 回目以降） | 1.9 / 3.0 | 0.8 / 1.5 | 5% | 0.083 / 0.19 | 1% |
| 武器どうし | 20.7 / 5.8 | 0.4 / 0.5 | 1% | 0.068 / 0.86 | 4% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 24 / 43、Candidates 41936 / 81411、ScanSamples 97 / 334、ChunksTested 462 / 1124、BridgeCells 0 / 0、FilledRebuildCells 275 / 13069、BeamRebuildCells 193 / 13328、DistanceRebuildCells 202 / 8807、ChunksCleared 627 / 1025、NearSweepsSelf 16 / 24、NearSweepsOther 7 / 15、NearSweepsRepass 1 / 3、NearSweepsClash 0 / 1、CallsSelf 9 / 15、CallsOther 19 / 14、CallsRepass 2 / 4、CallsClash 21 / 8

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.83 s: **62.8**（破片 0、GC0 0）: Weapons 59.9・ContactSelf 59.1・SweepRun 57.7・RunCut 56.2・KernelBlow 53.3・KernelBlowMiss 3.0・KernelPrepare 2.8・RunMass 1.3・Snap 1.2・KernelPrepareMiss 1.2・SnapFind 1.0・FighterSplit 1.0・Bepu 0.9・Control 0.7・Cut 0.6・DriveFighter 0.4・ApplyControl 0.4・Debris 0.3
- 種 1 の 8.85 s: **44.5**（破片 0、GC0 0）: Weapons 33.7・ContactSelf 33.1・SweepRun 32.2・RunCut 31.4・KernelBlow 28.7・Control 9.2・Perception 8.4・KernelBlowMiss 5.1・KernelPrepare 2.7・KernelPrepareMiss 1.5・Bepu 0.8・Snap 0.8・SnapFind 0.7・RunMass 0.6・FighterSplit 0.5・BotRead 0.4・Cut 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.80 s: **38.2**（破片 0、GC0 0）: Weapons 35.9・ContactSelf 35.5・SweepRun 34.7・RunCut 34.2・KernelBlow 32.8・KernelBlowMiss 2.0・KernelPrepare 1.4・Bepu 0.9・Control 0.7・Snap 0.7・SnapFind 0.6・FighterSplit 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・KernelPrepareMiss 0.3
- 種 1 の 8.82 s: **37.1**（破片 0、GC0 0）: Weapons 34.5・ContactSelf 34.1・SweepRun 33.4・RunCut 32.8・KernelBlow 30.2・KernelBlowMiss 5.4・KernelPrepare 2.6・KernelPrepareMiss 1.5・Bepu 0.9・FighterSplit 0.7・Control 0.7・Snap 0.5・RunMass 0.5・SnapFind 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 11.73 s: **33.5**（破片 1、GC0 0）: Weapons 15.7・ContactSelf 15.4・FighterSplit 15.1・SweepRun 14.9・RunCut 14.3・KernelBlow 8.7・KernelPrepare 5.5・KernelPrepareMiss 4.5・Bepu 1.6・Control 0.8・RunMass 0.6・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.67 s: **30.0**（破片 0、GC0 0）: Weapons 26.1・ContactSelf 25.4・SweepRun 23.9・RunCut 22.3・KernelBlow 19.3・KernelPrepare 2.9・Control 1.8・RunMass 1.6・Snap 1.1・Bepu 1.1・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.9・KernelPrepareMiss 0.9・KernelBlowMiss 0.9・FighterSplit 0.8・FighterStanding 0.7・Cut 0.5・BotRead 0.5
- 種 1 の 12.08 s: **29.8**（破片 1、GC0 0）: Weapons 26.9・ContactSelf 26.1・SweepRun 23.6・RunCut 22.8・KernelBlow 17.9・KernelPrepare 4.9・KernelPrepareMiss 3.0・Bend 1.9・Bepu 1.1・Control 0.9・FighterSplit 0.8・RunMass 0.7・KernelBlowMiss 0.7・Cut 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・Perception 0.3
- 種 1 の 1.65 s: **29.7**（破片 0、GC0 0）: Weapons 26.4・ContactSelf 25.4・SweepRun 24.2・RunCut 23.0・KernelBlow 19.5・KernelPrepare 3.5・KernelBlowMiss 1.7・Control 1.6・KernelPrepareMiss 1.1・RunMass 1.1・Bepu 1.0・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.8・Cut 0.6・FighterStanding 0.6・FighterSplit 0.5・BotRead 0.4
- 種 1 の 1.62 s: **29.7**（破片 0、GC0 0）: Weapons 26.3・ContactSelf 25.5・SweepRun 24.4・RunCut 23.4・KernelBlow 19.8・KernelPrepare 3.5・Control 1.8・KernelPrepareMiss 1.4・Bepu 1.0・DriveFighter 1.0・ApplyControl 1.0・RunMass 0.9・KernelBlowMiss 0.9・Snap 0.9・SnapFind 0.7・FighterStanding 0.7・Cut 0.5・FighterSplit 0.4・BotRead 0.4
- 種 1 の 10.37 s: **29.2**（破片 0、GC0 0）: Weapons 14.8・SweepRun 13.7・Control 13.3・RunCut 13.1・ContactOther 11.6・BotRead 11.1・KernelBlow 10.3・ContactSelf 2.8・KernelPrepare 2.7・KernelPrepareMiss 1.9・Perception 1.8・KernelBlowMiss 0.8・Bepu 0.7・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3

