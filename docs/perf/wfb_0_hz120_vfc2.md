## perf vfc2（2026-12-01 00:56、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.8 s。物理 110・判断 78。
チェックサム（計測あり）: 4c927467f719c994 95ac994c0131f529
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.78 | 2.04 | 6.57 | 11.43 | 53.88 | 0.4% | 223 / 2 |
| 飛んでいる破片の数（描画の粒） | 136 | 93 | 447 | 482 | 526 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.392 | 14.1% | 2.31 | 3.17 | 24.02 |
| 　Perception | 0.052 | 1.9% | 0.31 | 0.15 | 8.03 |
| 　BotRead | 0.073 | 2.6% | 1.15 | 1.68 | 15.17 |
| 　BotPerceive | 0.007 | 0.2% | 0.02 | 0.04 | 1.01 |
| 　BotRead2 | 0.007 | 0.2% | 0.15 | 0.30 | 7.20 |
| 　BotChoose | 0.007 | 0.3% | 0.29 | 0.58 | 13.73 |
| 　BotExecute | 0.005 | 0.2% | 0.10 | 0.20 | 3.35 |
| 　DriveFighter | 0.259 | 9.3% | 0.83 | 1.33 | 11.82 |
| 　ApplyControl | 0.238 | 8.6% | 0.41 | 0.49 | 7.91 |
| 　FighterStamina | 0.031 | 1.1% | 0.06 | 0.07 | 0.54 |
| 　FighterStanding | 0.186 | 6.7% | 0.30 | 0.37 | 7.85 |
| 　ControlTail | 0.007 | 0.2% | 0.01 | 0.02 | 0.04 |
| PreBepu | 0.011 | 0.4% | 0.02 | 0.02 | 0.09 |
| 　Remember | 0.005 | 0.2% | 0.01 | 0.01 | 0.03 |
| Bepu | 0.424 | 15.3% | 1.28 | 1.45 | 16.77 |
| CanvasImpacts | 0.006 | 0.2% | 0.01 | 0.02 | 0.45 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.48 |
| Weapons | 1.880 | 67.7% | 15.13 | 20.54 | 51.92 |
| 　MayTouch | 0.037 | 1.3% | 0.04 | 0.04 | 0.14 |
| 　SweepSetup | 0.095 | 3.4% | 0.63 | 0.81 | 15.33 |
| 　SetupRelative | 0.031 | 1.1% | 0.04 | 0.03 | 0.71 |
| 　SetupFar | 0.015 | 0.5% | 0.03 | 0.03 | 0.24 |
| 　SweepRun | 1.510 | 54.4% | 13.50 | 18.86 | 50.69 |
| 　RunCut | 1.485 | 53.5% | 13.15 | 18.46 | 47.10 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.018 | 0.7% | 0.27 | 0.24 | 2.91 |
| 　Snap | 0.073 | 2.6% | 0.46 | 0.37 | 6.59 |
| 　SnapStiffness | 0.010 | 0.4% | 0.19 | 0.08 | 6.40 |
| 　SnapFind | 0.061 | 2.2% | 0.25 | 0.25 | 0.69 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 3.69 |
| 　Bend | 0.005 | 0.2% | 0.05 | 0.06 | 1.01 |
| 　Cut | 0.022 | 0.8% | 0.21 | 0.13 | 7.81 |
| 　Debris | 0.004 | 0.1% | 0.06 | 0.07 | 2.80 |
| 　WeaponClash | 0.171 | 6.2% | 0.70 | 0.92 | 18.00 |
| 　ClashAfter | 0.002 | 0.1% | 0.03 | 0.03 | 3.68 |
| 　ClashPush | 0.026 | 0.9% | 0.05 | 0.08 | 1.77 |
| 　ContactSelf | 0.940 | 33.8% | 12.31 | 18.68 | 51.44 |
| 　ContactOther | 0.570 | 20.5% | 1.54 | 0.54 | 8.15 |
| 　ContactRepass | 0.065 | 2.4% | 0.22 | 0.11 | 2.48 |
| 　ContactClash | 0.129 | 4.7% | 0.61 | 0.80 | 17.16 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.01 | 0.14 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.15 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.031 | 1.1% | 0.69 | 1.09 | 17.64 |
| After | 0.004 | 0.1% | 0.01 | 0.01 | 0.36 |
| PostStep | 0.021 | 0.8% | 0.04 | 0.04 | 0.44 |
| 　PostDebris | 0.018 | 0.7% | 0.04 | 0.03 | 0.14 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.41 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.647 | 23.3% | 1.63 | 1.69 | 12.69 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.02 | 0.10 |
| 　KernelBlow | 0.831 | 29.9% | 11.49 | 16.75 | 45.74 |
| 　FinishReplay | 0.003 | 0.1% | 0.08 | 0.15 | 2.92 |
| 　KernelPrepareMiss | 0.529 | 19.1% | 0.98 | 0.87 | 4.93 |
| 　KernelBlowMiss | 0.159 | 5.7% | 0.80 | 0.90 | 4.36 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.1 / 6.3 | 3.3 / 7.4 | 57% | 0.940 / 18.68 | 93% |
| 相手の体（最初の掃き） | 16.6 / 6.2 | 4.1 / 3.4 | 26% | 0.570 / 0.54 | 3% |
| 掃き直し（2 回目以降） | 0.7 / 1.3 | 0.9 / 1.1 | 8% | 0.065 / 0.11 | 1% |
| 武器どうし | 34.6 / 4.2 | 1.3 / 1.0 | 8% | 0.129 / 0.80 | 4% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 17、Candidates 10004 / 19944、ScanSamples 134 / 497、ChunksTested 349 / 1387、BridgeCells 0 / 0、FilledRebuildCells 192 / 4426、BeamRebuildCells 151 / 7350、DistanceRebuildCells 230 / 9874、ChunksCleared 473 / 1664、NearSweepsSelf 3 / 7、NearSweepsOther 4 / 6、NearSweepsRepass 1 / 3、NearSweepsClash 1 / 1、CallsSelf 3 / 6、CallsOther 17 / 7、CallsRepass 1 / 2、CallsClash 35 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.63 s: **53.9**（破片 0、GC0 0）: Weapons 51.9・ContactSelf 51.4・SweepRun 50.7・RunCut 47.1・KernelBlow 45.7・FinishReplay 2.9・KernelPrepare 1.3・Snap 0.7・RunMass 0.7・Bepu 0.6・FighterSplit 0.6・Control 0.6・SnapFind 0.6・KernelPrepareMiss 0.5・DriveFighter 0.4・ApplyControl 0.4・KernelBlowMiss 0.3
- 種 1 の 8.62 s: **48.8**（破片 0、GC0 0）: Weapons 47.1・ContactSelf 46.7・SweepRun 46.1・RunCut 45.6・KernelBlow 44.2・KernelPrepare 1.4・KernelBlowMiss 0.8・KernelPrepareMiss 0.8・Bepu 0.5・Snap 0.5・Control 0.5・FighterSplit 0.4・SnapFind 0.4・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 2 の 6.18 s: **45.3**（破片 0、GC0 1）: Control 24.0・Weapons 20.7・WeaponClash 18.0・ContactClash 17.2・SweepSetup 15.3・BotRead 15.1・DriveFighter 8.8・BotRead2 7.2・BotExecute 3.3・SweepRun 2.3・RunCut 2.3・Snap 2.0・ContactOther 2.0・KernelPrepare 1.3・KernelBlow 1.0・BotPerceive 1.0・SnapStiffness 1.0・SnapSplit 0.9・ClashAfter 0.8・KernelPrepareMiss 0.7・ContactRepass 0.5・Bepu 0.4
- 種 1 の 8.60 s: **40.1**（破片 0、GC0 0）: Weapons 38.5・ContactSelf 38.2・SweepRun 38.0・RunCut 37.6・KernelBlow 36.3・KernelBlowMiss 1.5・KernelPrepare 1.3・KernelPrepareMiss 0.9・Control 0.5・Bepu 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.3
- 種 1 の 18.78 s: **37.3**（破片 0、GC0 0）: Weapons 35.9・ContactSelf 35.3・SweepRun 35.0・RunCut 34.5・KernelBlow 33.2・KernelPrepare 1.3・KernelPrepareMiss 0.7・FighterSplit 0.5・Bepu 0.5・Snap 0.5・RunMass 0.4・KernelBlowMiss 0.4・SnapFind 0.4・Control 0.3
- 種 1 の 8.65 s: **31.9**（破片 0、GC0 0）: Weapons 30.1・ContactSelf 29.7・SweepRun 29.2・RunCut 28.8・KernelBlow 27.5・KernelPrepare 1.3・KernelPrepareMiss 0.6・Bepu 0.6・KernelBlowMiss 0.6・Control 0.5・Snap 0.4・FighterSplit 0.4・SnapFind 0.4・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 1.65 s: **29.8**（破片 0、GC0 1）: Weapons 25.5・ContactSelf 24.8・SweepRun 23.1・RunCut 22.8・KernelBlow 21.3・Control 2.6・KernelBlowMiss 1.8・Perception 1.4・KernelPrepare 1.4・Bepu 1.2・Bend 1.0・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・Snap 0.5・KernelPrepareMiss 0.5・Cut 0.4・SnapFind 0.4・FighterSplit 0.4
- 種 1 の 8.58 s: **26.6**（破片 0、GC0 0）: Weapons 25.2・ContactSelf 24.9・SweepRun 24.6・RunCut 24.3・KernelBlow 23.1・KernelPrepare 1.1・KernelPrepareMiss 0.8・KernelBlowMiss 0.7・Bepu 0.5・Control 0.5・FighterSplit 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 18.77 s: **26.3**（破片 0、GC0 0）: Weapons 25.0・ContactSelf 24.5・SweepRun 24.3・RunCut 24.0・KernelBlow 22.7・KernelPrepare 1.3・KernelPrepareMiss 0.7・Bepu 0.6・KernelBlowMiss 0.5・FighterSplit 0.3・Snap 0.3・Control 0.3
- 種 1 の 33.28 s: **25.9**（破片 1、GC0 0）: FighterSplit 17.6・Weapons 5.6・SweepRun 4.8・RunCut 4.6・ContactOther 4.6・KernelBlow 3.2・KernelPrepare 1.4・Bepu 1.3・Control 1.2・DriveFighter 1.1・KernelPrepareMiss 1.0・ApplyControl 0.7・KernelBlowMiss 0.6・FighterStanding 0.5・ContactRepass 0.4

