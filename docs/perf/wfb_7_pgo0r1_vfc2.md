## perf vfc2（2026-12-01 08:48、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.6 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.96 | 2.90 | 9.49 | 15.36 | 58.52 | 0.6% | 426 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.556 | 14.0% | 1.75 | 2.55 | 19.43 |
| 　Perception | 0.101 | 2.5% | 0.17 | 0.18 | 0.75 |
| 　BotRead | 0.080 | 2.0% | 0.85 | 1.60 | 12.65 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.06 | 1.35 |
| 　BotRead2 | 0.004 | 0.1% | 0.11 | 0.22 | 5.17 |
| 　BotChoose | 0.005 | 0.1% | 0.24 | 0.47 | 11.10 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.16 | 2.50 |
| 　DriveFighter | 0.358 | 9.0% | 0.71 | 0.74 | 7.04 |
| 　ApplyControl | 0.344 | 8.7% | 0.56 | 0.46 | 6.00 |
| 　FighterStamina | 0.053 | 1.3% | 0.07 | 0.08 | 1.58 |
| 　FighterStanding | 0.253 | 6.4% | 0.32 | 0.33 | 4.29 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 2.87 |
| PreBepu | 0.021 | 0.5% | 0.03 | 0.03 | 0.45 |
| 　Remember | 0.009 | 0.2% | 0.01 | 0.01 | 0.05 |
| Bepu | 0.695 | 17.5% | 1.24 | 0.84 | 12.01 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.40 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.00 | 0.42 |
| Weapons | 2.553 | 64.4% | 18.39 | 23.61 | 57.15 |
| 　MayTouch | 0.048 | 1.2% | 0.06 | 0.06 | 0.18 |
| 　SweepSetup | 0.175 | 4.4% | 1.19 | 1.43 | 17.79 |
| 　SetupRelative | 0.079 | 2.0% | 0.49 | 0.25 | 1.68 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.04 | 0.60 |
| 　SweepRun | 2.067 | 52.2% | 15.87 | 20.31 | 56.41 |
| 　RunCut | 2.026 | 51.1% | 15.70 | 20.09 | 55.05 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.033 | 0.8% | 0.13 | 0.15 | 0.76 |
| 　Snap | 0.103 | 2.6% | 0.59 | 0.77 | 5.45 |
| 　SnapStiffness | 0.013 | 0.3% | 0.18 | 0.32 | 4.70 |
| 　SnapFind | 0.088 | 2.2% | 0.30 | 0.23 | 0.79 |
| 　SnapSplit | 0.001 | 0.0% | 0.10 | 0.21 | 3.40 |
| 　Bend | 0.007 | 0.2% | 0.02 | 0.02 | 1.16 |
| 　Cut | 0.019 | 0.5% | 0.39 | 0.71 | 15.14 |
| 　Debris | 0.004 | 0.1% | 0.03 | 0.03 | 2.72 |
| 　WeaponClash | 0.189 | 4.8% | 0.98 | 1.69 | 23.67 |
| 　ClashAfter | 0.002 | 0.1% | 0.06 | 0.12 | 2.75 |
| 　ClashPush | 0.039 | 1.0% | 0.02 | 0.02 | 1.22 |
| 　ContactSelf | 0.749 | 18.9% | 11.69 | 18.13 | 56.77 |
| 　ContactOther | 1.300 | 32.8% | 4.26 | 2.41 | 12.80 |
| 　ContactRepass | 0.178 | 4.5% | 0.92 | 0.51 | 5.15 |
| 　ContactClash | 0.135 | 3.4% | 0.89 | 1.54 | 21.81 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.03 | 0.43 |
| Kicks | 0.033 | 0.8% | 0.00 | 0.00 | 7.93 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 1.74 |
| FighterSplit | 0.055 | 1.4% | 0.44 | 0.43 | 7.95 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.42 |
| PostStep | 0.023 | 0.6% | 0.02 | 0.02 | 0.62 |
| 　PostDebris | 0.020 | 0.5% | 0.02 | 0.02 | 0.62 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.48 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.877 | 22.1% | 2.28 | 1.64 | 7.87 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelBlow | 1.139 | 28.7% | 13.37 | 18.41 | 54.21 |
| 　FinishReplay | 0.002 | 0.1% | 0.03 | 0.06 | 1.00 |
| 　KernelPrepareMiss | 0.697 | 17.6% | 1.72 | 1.13 | 7.73 |
| 　KernelBlowMiss | 0.242 | 6.1% | 1.65 | 1.68 | 6.59 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.5 | 2.1 / 3.8 | 18% | 0.749 / 18.13 | 80% |
| 相手の体（最初の掃き） | 16.8 / 13.6 | 9.0 / 11.0 | 52% | 1.300 / 2.41 | 11% |
| 掃き直し（2 回目以降） | 1.1 / 1.7 | 2.3 / 4.2 | 20% | 0.178 / 0.51 | 2% |
| 武器どうし | 15.6 / 9.4 | 1.1 / 2.0 | 10% | 0.135 / 1.54 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 32、Candidates 12855 / 30506、ScanSamples 171 / 417、ChunksTested 403 / 1222、BridgeCells 0 / 0、FilledRebuildCells 584 / 9359、BeamRebuildCells 198 / 7375、DistanceRebuildCells 254 / 12590、ChunksCleared 478 / 1576、NearSweepsSelf 2 / 4、NearSweepsOther 9 / 19、NearSweepsRepass 2 / 7、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 17 / 14、CallsRepass 1 / 2、CallsClash 16 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.70 s: **58.5**（破片 0、GC0 0）: Weapons 57.1・ContactSelf 56.8・SweepRun 56.4・RunCut 55.1・KernelBlow 54.2・KernelBlowMiss 3.0・FinishReplay 1.0・KernelPrepare 0.8・Bepu 0.6・Control 0.6・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 30.15 s: **53.1**（破片 0、GC0 1）: Weapons 32.2・WeaponClash 23.7・ContactClash 21.8・Control 19.4・SweepSetup 17.8・BotRead 12.6・SweepRun 9.3・RunCut 9.3・DriveFighter 6.5・ContactOther 5.8・KernelBlow 5.3・BotRead2 5.2・KernelPrepare 3.9・Snap 2.7・KernelPrepareMiss 2.5・BotExecute 2.5・ContactRepass 2.4・KernelBlowMiss 2.2・ClashAfter 1.8・SnapSplit 1.6・BotPerceive 1.4・Bepu 0.9・SnapStiffness 0.7・ApplyControl 0.5・Disconnect 0.4・SnapFind 0.4
- 種 1 の 8.68 s: **44.2**（破片 0、GC0 0）: Weapons 42.9・ContactSelf 42.6・SweepRun 42.2・RunCut 41.9・KernelBlow 40.9・KernelBlowMiss 4.5・KernelPrepare 1.0・Bepu 0.5・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 10.13 s: **41.5**（破片 0、GC0 0）: Weapons 40.3・ContactSelf 40.1・SweepRun 40.0・RunCut 39.6・KernelBlow 38.9・KernelPrepare 0.7・KernelBlowMiss 0.5・Bepu 0.5・Control 0.4・RunMass 0.3
- 種 1 の 8.67 s: **41.3**（破片 0、GC0 0）: Weapons 40.1・ContactSelf 39.7・SweepRun 39.3・RunCut 39.1・KernelBlow 38.6・KernelBlowMiss 1.7・KernelPrepare 0.5・Bepu 0.5・Control 0.5・SweepSetup 0.3
- 種 1 の 8.72 s: **38.0**（破片 0、GC0 0）: Weapons 36.6・ContactSelf 36.3・SweepRun 36.0・RunCut 35.7・KernelBlow 34.9・KernelBlowMiss 3.2・KernelPrepare 0.7・Bepu 0.5・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3
- 種 1 の 1.63 s: **35.5**（破片 0、GC0 0）: Weapons 32.4・ContactSelf 31.9・SweepRun 31.2・RunCut 30.8・KernelBlow 29.8・KernelBlowMiss 2.1・Bepu 1.4・Control 1.4・KernelPrepare 0.9・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6・RunMass 0.4・BotRead 0.3
- 種 1 の 8.65 s: **30.8**（破片 0、GC0 0）: Weapons 29.5・ContactSelf 29.0・SweepRun 28.6・RunCut 28.4・KernelBlow 27.8・KernelBlowMiss 1.3・KernelPrepare 0.6・Bepu 0.5・Control 0.5・SweepSetup 0.4・SetupRelative 0.3・ContactOther 0.3
- 種 2 の 10.12 s: **29.9**（破片 0、GC0 0）: Weapons 28.6・ContactSelf 28.5・SweepRun 28.4・RunCut 28.2・KernelBlow 27.4・KernelBlowMiss 1.6・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.4・Control 0.4
- 種 1 の 1.67 s: **25.7**（破片 0、GC0 0）: Weapons 22.9・ContactSelf 22.4・SweepRun 22.0・RunCut 21.6・KernelBlow 20.8・KernelBlowMiss 2.5・Control 1.4・Bepu 1.1・DriveFighter 0.8・ApplyControl 0.8・KernelPrepare 0.8・FighterStanding 0.6・BotRead 0.4・RunMass 0.3

