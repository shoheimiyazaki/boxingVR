## perf vfc2（2026-12-01 07:45、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 34.1 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 6.92 | 5.15 | 16.35 | 42.19 | 99.07 | 4.7% | 429 / 6 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.243 | 18.0% | 12.16 | 17.26 | 65.47 |
| 　Perception | 0.232 | 3.3% | 0.90 | 1.39 | 32.71 |
| 　BotRead | 0.183 | 2.6% | 2.75 | 5.35 | 63.81 |
| 　BotPerceive | 0.006 | 0.1% | 0.08 | 0.15 | 3.29 |
| 　BotRead2 | 0.010 | 0.1% | 0.26 | 0.51 | 12.05 |
| 　BotChoose | 0.009 | 0.1% | 0.02 | 0.03 | 15.01 |
| 　BotExecute | 0.007 | 0.1% | 0.12 | 0.24 | 5.61 |
| 　DriveFighter | 0.777 | 11.2% | 6.97 | 9.12 | 54.47 |
| 　ApplyControl | 0.738 | 10.7% | 6.62 | 8.44 | 54.43 |
| 　FighterStamina | 0.123 | 1.8% | 1.09 | 0.16 | 45.35 |
| 　FighterStanding | 0.520 | 7.5% | 4.63 | 6.60 | 54.17 |
| 　ControlTail | 0.047 | 0.7% | 1.53 | 1.39 | 39.36 |
| PreBepu | 0.048 | 0.7% | 0.11 | 0.08 | 18.18 |
| 　Remember | 0.022 | 0.3% | 0.08 | 0.05 | 1.92 |
| Bepu | 1.486 | 21.5% | 13.42 | 14.55 | 66.81 |
| CanvasImpacts | 0.018 | 0.3% | 0.02 | 0.02 | 0.46 |
| FistHits | 0.007 | 0.1% | 0.01 | 0.02 | 0.61 |
| Weapons | 3.901 | 56.3% | 29.93 | 33.52 | 90.69 |
| 　MayTouch | 0.086 | 1.2% | 0.12 | 0.13 | 6.30 |
| 　SweepSetup | 0.269 | 3.9% | 3.24 | 4.71 | 48.50 |
| 　SetupRelative | 0.060 | 0.9% | 0.10 | 0.13 | 1.20 |
| 　SetupFar | 0.048 | 0.7% | 0.08 | 0.08 | 18.04 |
| 　SweepRun | 3.030 | 43.8% | 22.99 | 22.23 | 66.70 |
| 　RunCut | 2.970 | 42.9% | 22.64 | 21.62 | 66.13 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RunMass | 0.042 | 0.6% | 0.31 | 0.56 | 11.94 |
| 　Snap | 0.150 | 2.2% | 0.30 | 0.39 | 26.46 |
| 　SnapStiffness | 0.032 | 0.5% | 0.07 | 0.09 | 26.35 |
| 　SnapFind | 0.112 | 1.6% | 0.18 | 0.19 | 5.96 |
| 　SnapSplit | 0.001 | 0.0% | 0.05 | 0.09 | 4.35 |
| 　Bend | 0.012 | 0.2% | 0.04 | 0.06 | 1.39 |
| 　Cut | 0.038 | 0.5% | 0.06 | 0.05 | 24.97 |
| 　Debris | 0.008 | 0.1% | 0.01 | 0.01 | 3.52 |
| 　WeaponClash | 0.297 | 4.3% | 1.04 | 1.86 | 41.28 |
| 　ClashAfter | 0.003 | 0.0% | 0.05 | 0.09 | 3.57 |
| 　ClashPush | 0.067 | 1.0% | 0.03 | 0.02 | 6.21 |
| 　ContactSelf | 1.118 | 16.1% | 11.38 | 9.86 | 67.15 |
| 　ContactOther | 1.948 | 28.1% | 13.61 | 14.71 | 88.26 |
| 　ContactRepass | 0.226 | 3.3% | 0.76 | 1.24 | 19.41 |
| 　ContactClash | 0.198 | 2.9% | 0.94 | 1.72 | 38.96 |
| Disconnect | 0.003 | 0.1% | 0.01 | 0.02 | 0.77 |
| Kicks | 0.042 | 0.6% | 0.00 | 0.00 | 11.36 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.01 | 0.57 |
| FighterSplit | 0.095 | 1.4% | 0.14 | 0.12 | 14.02 |
| After | 0.018 | 0.3% | 0.02 | 0.01 | 29.01 |
| PostStep | 0.049 | 0.7% | 1.72 | 2.88 | 67.33 |
| 　PostDebris | 0.044 | 0.6% | 1.70 | 2.88 | 67.32 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.003 | 0.0% | 0.02 | 0.00 | 0.73 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 1.234 | 17.8% | 9.50 | 8.76 | 58.26 |
| 　KernelPose | 0.008 | 0.1% | 0.02 | 0.02 | 0.15 |
| 　KernelBlow | 1.706 | 24.6% | 13.09 | 12.81 | 64.96 |
| 　FinishReplay | 0.006 | 0.1% | 0.02 | 0.02 | 0.78 |
| 　KernelPrepareMiss | 0.991 | 14.3% | 7.85 | 8.29 | 57.99 |
| 　KernelBlowMiss | 0.391 | 5.6% | 2.27 | 3.85 | 50.57 |
| （枠の外） | 0.011 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 1.9 | 2.1 / 2.0 | 8% | 1.118 / 9.86 | 36% |
| 相手の体（最初の掃き） | 16.8 / 15.1 | 9.0 / 16.6 | 66% | 1.948 / 14.71 | 53% |
| 掃き直し（2 回目以降） | 1.1 / 2.1 | 2.3 / 5.5 | 22% | 0.226 / 1.24 | 4% |
| 武器どうし | 15.6 / 8.5 | 1.1 / 1.1 | 4% | 0.198 / 1.72 | 6% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 22、Candidates 12855 / 23488、ScanSamples 171 / 228、ChunksTested 403 / 506、BridgeCells 0 / 0、FilledRebuildCells 584 / 6308、BeamRebuildCells 198 / 3422、DistanceRebuildCells 254 / 8705、ChunksCleared 478 / 476、NearSweepsSelf 2 / 2、NearSweepsOther 9 / 15、NearSweepsRepass 2 / 4、NearSweepsClash 1 / 1、CallsSelf 2 / 2、CallsOther 17 / 15、CallsRepass 1 / 2、CallsClash 16 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 30.15 s: **99.1**（破片 0、GC0 1）: Weapons 53.0・Control 44.5・WeaponClash 41.3・ContactClash 39.0・SweepSetup 33.6・BotRead 27.8・DriveFighter 16.2・SweepRun 12.2・RunCut 12.1・BotRead2 12.1・ContactOther 7.8・KernelBlow 7.3・BotExecute 5.6・KernelPrepare 4.6・Snap 3.8・BotPerceive 3.3・KernelPrepareMiss 3.1・KernelBlowMiss 3.1・ContactRepass 3.1・SnapSplit 2.2・ClashAfter 2.2・Bepu 1.1・SnapStiffness 1.0・ApplyControl 0.6・BotChoose 0.5・SnapFind 0.5・FighterStanding 0.4・Perception 0.4・Disconnect 0.3
- 種 2 の 6.72 s: **98.8**（破片 0、GC0 1）: Weapons 90.7・ContactOther 88.3・SweepSetup 48.5・SweepRun 40.7・RunCut 40.7・KernelPrepare 38.7・KernelPrepareMiss 38.7・Control 6.6・DriveFighter 6.1・ApplyControl 6.1・FighterStanding 5.7・KernelBlow 2.0・KernelBlowMiss 2.0・Bepu 1.2・ContactSelf 1.0・WeaponClash 0.6・ContactClash 0.6・Perception 0.3
- 種 2 の 36.88 s: **98.7**（破片 4、GC0 0）: PostStep 67.3・PostDebris 67.3・Weapons 28.4・SweepRun 26.7・RunCut 26.6・ContactOther 26.3・KernelBlow 22.7・KernelPrepare 3.8・KernelPrepareMiss 2.8・Bepu 1.6・ContactRepass 1.5・Control 1.2・DriveFighter 0.8・ApplyControl 0.7・Snap 0.6・SweepSetup 0.5・FighterStanding 0.5・SnapFind 0.4・KernelBlowMiss 0.4
- 種 2 の 3.58 s: **88.9**（破片 0、GC0 0）: Weapons 86.1・ContactSelf 17.2・SweepRun 17.0・RunCut 17.0・KernelBlow 11.5・KernelPrepare 5.4・KernelPrepareMiss 5.3・Bepu 1.3・Control 1.1・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4
- 種 2 の 36.47 s: **86.4**（破片 4、GC0 0）: Bepu 66.8・Weapons 17.9・SweepRun 16.4・RunCut 16.4・ContactRepass 12.8・KernelBlow 12.6・KernelBlowMiss 11.7・ContactOther 4.6・KernelPrepare 3.7・KernelPrepareMiss 3.3・Control 1.3・DriveFighter 0.8・ApplyControl 0.8・SweepSetup 0.6・FighterStanding 0.5
- 種 2 の 7.18 s: **80.4**（破片 0、GC0 0）: Bepu 62.0・Weapons 10.2・ContactOther 9.4・Control 8.1・Perception 7.3・SweepSetup 5.1・SweepRun 4.3・RunCut 4.3・KernelPrepare 3.6・KernelPrepareMiss 3.6・DriveFighter 0.7・ApplyControl 0.6・KernelBlow 0.6・FighterStanding 0.4・KernelBlowMiss 0.4・ContactRepass 0.4
- 種 2 の 38.90 s: **78.3**（破片 4、GC0 0）: Control 65.5・ControlTail 32.8・DriveFighter 25.3・ApplyControl 25.3・FighterStanding 24.8・Weapons 10.5・ContactOther 10.1・SweepRun 9.8・RunCut 9.8・KernelPrepare 9.7・KernelPrepareMiss 9.7・Perception 7.1・Bepu 2.0・FighterStamina 0.4
- 種 2 の 36.97 s: **71.1**（破片 4、GC0 0）: Weapons 67.9・ContactOther 7.1・SweepRun 6.8・RunCut 6.7・KernelBlow 3.9・KernelPrepare 2.7・Bepu 1.7・KernelPrepareMiss 1.5・Control 1.2・DriveFighter 0.8・ApplyControl 0.8・ContactRepass 0.8・FighterStanding 0.5・SweepSetup 0.5・Snap 0.5・SnapFind 0.4
- 種 1 の 8.70 s: **69.4**（破片 0、GC0 0）: Weapons 67.6・ContactSelf 67.2・SweepRun 66.7・RunCut 66.1・KernelBlow 65.0・KernelBlowMiss 4.7・KernelPrepare 1.1・Bepu 0.7・Control 0.7・DriveFighter 0.5・RunMass 0.4・ApplyControl 0.4・KernelPrepareMiss 0.4・FighterStanding 0.3・Snap 0.3
- 種 2 の 4.25 s: **67.5**（破片 0、GC0 0）: Control 64.6・BotRead 63.8・Weapons 1.8・ContactSelf 1.6・SweepRun 1.5・RunCut 1.5・Bepu 1.0・KernelBlow 0.7・KernelPrepare 0.7・DriveFighter 0.6・ApplyControl 0.6・KernelPrepareMiss 0.5・FighterStanding 0.4

