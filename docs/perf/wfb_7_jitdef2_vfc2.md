## perf vfc2（2026-12-01 08:48、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 20.3 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.09 | 3.07 | 10.04 | 16.29 | 65.02 | 0.9% | 421 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.555 | 13.6% | 2.15 | 2.53 | 21.14 |
| 　Perception | 0.101 | 2.5% | 0.18 | 0.20 | 5.79 |
| 　BotRead | 0.083 | 2.0% | 0.91 | 1.17 | 13.12 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.07 | 1.63 |
| 　BotRead2 | 0.004 | 0.1% | 0.11 | 0.21 | 5.14 |
| 　BotChoose | 0.005 | 0.1% | 0.24 | 0.01 | 11.44 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.11 | 2.59 |
| 　DriveFighter | 0.355 | 8.7% | 1.04 | 1.14 | 10.85 |
| 　ApplyControl | 0.336 | 8.2% | 0.66 | 0.80 | 7.49 |
| 　FighterStamina | 0.051 | 1.3% | 0.08 | 0.08 | 0.87 |
| 　FighterStanding | 0.251 | 6.1% | 0.37 | 0.37 | 4.71 |
| 　ControlTail | 0.015 | 0.4% | 0.02 | 0.02 | 3.18 |
| PreBepu | 0.020 | 0.5% | 0.04 | 0.04 | 0.40 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.39 |
| Bepu | 0.700 | 17.1% | 1.54 | 1.09 | 14.73 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.49 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.01 | 0.46 |
| Weapons | 2.677 | 65.5% | 19.72 | 26.66 | 63.57 |
| 　MayTouch | 0.049 | 1.2% | 0.06 | 0.06 | 0.18 |
| 　SweepSetup | 0.149 | 3.6% | 0.94 | 1.57 | 24.23 |
| 　SetupRelative | 0.044 | 1.1% | 0.08 | 0.07 | 0.55 |
| 　SetupFar | 0.024 | 0.6% | 0.05 | 0.05 | 0.59 |
| 　SweepRun | 2.206 | 54.0% | 17.08 | 23.01 | 62.93 |
| 　RunCut | 2.162 | 52.9% | 16.86 | 22.72 | 59.72 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.034 | 0.8% | 0.13 | 0.14 | 2.33 |
| 　Snap | 0.108 | 2.6% | 0.77 | 0.94 | 7.43 |
| 　SnapStiffness | 0.014 | 0.4% | 0.39 | 0.46 | 7.32 |
| 　SnapFind | 0.091 | 2.2% | 0.26 | 0.23 | 1.44 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.23 | 3.99 |
| 　Bend | 0.008 | 0.2% | 0.02 | 0.03 | 1.47 |
| 　Cut | 0.021 | 0.5% | 0.51 | 0.74 | 15.76 |
| 　Debris | 0.005 | 0.1% | 0.03 | 0.03 | 3.03 |
| 　WeaponClash | 0.192 | 4.7% | 1.16 | 2.05 | 29.90 |
| 　ClashAfter | 0.002 | 0.1% | 0.05 | 0.11 | 3.08 |
| 　ClashPush | 0.041 | 1.0% | 0.06 | 0.00 | 1.97 |
| 　ContactSelf | 0.843 | 20.6% | 13.31 | 20.30 | 63.22 |
| 　ContactOther | 1.326 | 32.4% | 3.84 | 2.72 | 13.86 |
| 　ContactRepass | 0.174 | 4.2% | 0.71 | 0.68 | 6.54 |
| 　ContactClash | 0.136 | 3.3% | 1.03 | 1.92 | 28.35 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.02 | 0.38 |
| Kicks | 0.033 | 0.8% | 0.00 | 0.00 | 7.84 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.054 | 1.3% | 0.47 | 0.23 | 8.90 |
| After | 0.005 | 0.1% | 0.02 | 0.02 | 0.36 |
| PostStep | 0.023 | 0.6% | 0.03 | 0.03 | 0.59 |
| 　PostDebris | 0.021 | 0.5% | 0.02 | 0.02 | 0.59 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.48 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.884 | 21.6% | 2.46 | 2.51 | 12.53 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.03 | 0.06 |
| 　KernelBlow | 1.267 | 31.0% | 14.37 | 20.17 | 58.88 |
| 　FinishReplay | 0.003 | 0.1% | 0.08 | 0.14 | 2.83 |
| 　KernelPrepareMiss | 0.704 | 17.2% | 1.94 | 2.02 | 11.66 |
| 　KernelBlowMiss | 0.292 | 7.2% | 1.80 | 2.35 | 8.39 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.3 | 2.1 / 4.1 | 20% | 0.843 / 20.30 | 79% |
| 相手の体（最初の掃き） | 16.8 / 12.3 | 9.0 / 10.5 | 50% | 1.326 / 2.72 | 11% |
| 掃き直し（2 回目以降） | 1.1 / 1.7 | 2.3 / 4.6 | 22% | 0.174 / 0.68 | 3% |
| 武器どうし | 15.6 / 6.6 | 1.1 / 1.8 | 9% | 0.136 / 1.92 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 26、Candidates 12855 / 26553、ScanSamples 171 / 394、ChunksTested 403 / 1125、BridgeCells 0 / 0、FilledRebuildCells 584 / 9359、BeamRebuildCells 198 / 10760、DistanceRebuildCells 254 / 12590、ChunksCleared 478 / 1529、NearSweepsSelf 2 / 4、NearSweepsOther 9 / 15、NearSweepsRepass 2 / 6、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 17 / 15、CallsRepass 1 / 2、CallsClash 16 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.70 s: **65.0**（破片 0、GC0 0）: Weapons 63.6・ContactSelf 63.2・SweepRun 62.9・RunCut 59.7・KernelBlow 58.9・KernelBlowMiss 3.5・FinishReplay 2.8・KernelPrepare 0.8・Bepu 0.6・Control 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 30.15 s: **59.9**（破片 0、GC0 1）: Weapons 37.6・WeaponClash 29.9・ContactClash 28.3・SweepSetup 24.2・Control 21.1・BotRead 13.1・SweepRun 8.9・RunCut 8.8・DriveFighter 7.8・ContactOther 5.3・KernelBlow 5.2・BotRead2 5.1・KernelPrepare 3.6・BotExecute 2.6・Snap 2.5・KernelPrepareMiss 2.4・ContactRepass 2.1・KernelBlowMiss 2.1・BotPerceive 1.6・SnapSplit 1.6・ClashAfter 1.5・Bepu 0.8・SnapStiffness 0.5・ApplyControl 0.4・SnapFind 0.4
- 種 1 の 8.67 s: **50.7**（破片 0、GC0 0）: Weapons 48.4・ContactSelf 48.0・SweepRun 47.8・RunCut 47.6・KernelBlow 46.9・KernelBlowMiss 1.9・Bepu 1.0・Control 0.9・KernelPrepare 0.6・DriveFighter 0.6・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 8.72 s: **46.3**（破片 0、GC0 0）: Weapons 44.7・ContactSelf 44.4・SweepRun 44.1・RunCut 43.8・KernelBlow 43.0・KernelBlowMiss 3.7・KernelPrepare 0.8・Bepu 0.6・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.68 s: **41.1**（破片 0、GC0 0）: Weapons 39.6・ContactSelf 39.3・SweepRun 39.0・RunCut 38.8・KernelBlow 37.9・KernelBlowMiss 4.2・KernelPrepare 0.8・Bepu 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 10.13 s: **38.8**（破片 0、GC0 0）: Weapons 37.6・ContactSelf 37.5・SweepRun 37.3・RunCut 36.9・KernelBlow 36.3・KernelPrepare 0.6・KernelBlowMiss 0.6・Bepu 0.5・Control 0.4・RunMass 0.3
- 種 1 の 1.63 s: **36.1**（破片 0、GC0 0）: Weapons 32.0・ContactSelf 31.5・SweepRun 30.7・RunCut 30.2・KernelBlow 29.3・KernelBlowMiss 2.2・Bepu 2.2・Control 1.5・DriveFighter 0.9・KernelPrepare 0.9・ApplyControl 0.9・FighterStanding 0.6・RunMass 0.4・BotRead 0.4・Bend 0.4
- 種 1 の 8.65 s: **33.0**（破片 0、GC0 0）: Weapons 31.4・ContactSelf 31.1・SweepRun 30.8・RunCut 30.6・KernelBlow 30.0・KernelBlowMiss 1.5・Bepu 0.7・Control 0.6・KernelPrepare 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.67 s: **30.7**（破片 0、GC0 0）: Weapons 26.9・ContactSelf 26.3・SweepRun 25.9・RunCut 25.5・KernelBlow 24.6・KernelBlowMiss 2.6・Bepu 2.0・Control 1.5・DriveFighter 0.9・ApplyControl 0.9・KernelPrepare 0.9・FighterStanding 0.7・RunMass 0.4・BotRead 0.3
- 種 2 の 10.12 s: **29.6**（破片 0、GC0 0）: Weapons 28.5・ContactSelf 28.4・SweepRun 28.3・RunCut 28.1・KernelBlow 27.2・KernelBlowMiss 1.7・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.3

