## perf vfc2（2026-12-01 07:51、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 21.0 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.27 | 3.24 | 10.60 | 17.62 | 61.49 | 1.3% | 425 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.585 | 13.7% | 2.17 | 2.27 | 21.04 |
| 　Perception | 0.107 | 2.5% | 0.27 | 0.21 | 2.91 |
| 　BotRead | 0.090 | 2.1% | 1.17 | 1.23 | 13.18 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.06 | 1.51 |
| 　BotRead2 | 0.005 | 0.1% | 0.11 | 0.22 | 5.32 |
| 　BotChoose | 0.005 | 0.1% | 0.25 | 0.01 | 11.85 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.11 | 2.57 |
| 　DriveFighter | 0.369 | 8.6% | 0.71 | 0.80 | 11.14 |
| 　ApplyControl | 0.351 | 8.2% | 0.53 | 0.47 | 6.24 |
| 　FighterStamina | 0.054 | 1.3% | 0.09 | 0.08 | 0.58 |
| 　FighterStanding | 0.261 | 6.1% | 0.38 | 0.34 | 4.96 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 3.03 |
| PreBepu | 0.021 | 0.5% | 0.04 | 0.03 | 0.15 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.727 | 17.0% | 1.06 | 0.95 | 14.12 |
| CanvasImpacts | 0.010 | 0.2% | 0.02 | 0.02 | 0.48 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.46 |
| Weapons | 2.796 | 65.5% | 21.18 | 27.85 | 59.07 |
| 　MayTouch | 0.051 | 1.2% | 0.07 | 0.06 | 0.23 |
| 　SweepSetup | 0.156 | 3.7% | 1.05 | 1.60 | 25.14 |
| 　SetupRelative | 0.045 | 1.0% | 0.10 | 0.07 | 0.55 |
| 　SetupFar | 0.026 | 0.6% | 0.07 | 0.05 | 0.57 |
| 　SweepRun | 2.304 | 53.9% | 18.24 | 24.40 | 58.33 |
| 　RunCut | 2.258 | 52.9% | 17.92 | 24.04 | 54.99 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.035 | 0.8% | 0.22 | 0.19 | 2.11 |
| 　Snap | 0.113 | 2.6% | 0.86 | 0.66 | 7.40 |
| 　SnapStiffness | 0.015 | 0.4% | 0.39 | 0.15 | 7.29 |
| 　SnapFind | 0.095 | 2.2% | 0.33 | 0.26 | 1.54 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.24 | 3.96 |
| 　Bend | 0.008 | 0.2% | 0.04 | 0.03 | 1.63 |
| 　Cut | 0.023 | 0.5% | 0.56 | 0.76 | 15.51 |
| 　Debris | 0.005 | 0.1% | 0.04 | 0.05 | 3.23 |
| 　WeaponClash | 0.203 | 4.8% | 1.69 | 2.52 | 31.19 |
| 　ClashAfter | 0.002 | 0.1% | 0.05 | 0.11 | 3.27 |
| 　ClashPush | 0.040 | 0.9% | 0.02 | 0.00 | 1.88 |
| 　ContactSelf | 0.865 | 20.3% | 12.43 | 21.16 | 58.69 |
| 　ContactOther | 1.396 | 32.7% | 5.36 | 2.57 | 18.24 |
| 　ContactRepass | 0.184 | 4.3% | 0.93 | 0.65 | 8.82 |
| 　ContactClash | 0.146 | 3.4% | 1.60 | 2.39 | 29.49 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.03 | 0.36 |
| Kicks | 0.034 | 0.8% | 0.00 | 0.00 | 8.78 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.77 |
| FighterSplit | 0.057 | 1.3% | 0.55 | 0.30 | 9.08 |
| After | 0.005 | 0.1% | 0.02 | 0.02 | 0.43 |
| PostStep | 0.024 | 0.6% | 0.03 | 0.03 | 0.79 |
| 　PostDebris | 0.021 | 0.5% | 0.02 | 0.03 | 0.78 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.49 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.926 | 21.7% | 2.79 | 2.18 | 12.02 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.14 |
| 　KernelBlow | 1.320 | 30.9% | 15.08 | 21.82 | 54.12 |
| 　FinishReplay | 0.003 | 0.1% | 0.08 | 0.15 | 2.93 |
| 　KernelPrepareMiss | 0.736 | 17.2% | 1.98 | 1.19 | 8.63 |
| 　KernelBlowMiss | 0.309 | 7.2% | 2.10 | 2.29 | 8.10 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.5 | 2.1 / 3.8 | 22% | 0.865 / 21.16 | 79% |
| 相手の体（最初の掃き） | 16.8 / 13.1 | 9.0 / 9.0 | 52% | 1.396 / 2.57 | 10% |
| 掃き直し（2 回目以降） | 1.1 / 1.5 | 2.3 / 3.0 | 18% | 0.184 / 0.65 | 2% |
| 武器どうし | 15.6 / 7.6 | 1.1 / 1.5 | 9% | 0.146 / 2.39 | 9% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 28、Candidates 12855 / 25043、ScanSamples 171 / 436、ChunksTested 403 / 1169、BridgeCells 0 / 0、FilledRebuildCells 584 / 9359、BeamRebuildCells 198 / 10725、DistanceRebuildCells 254 / 12605、ChunksCleared 478 / 1427、NearSweepsSelf 2 / 3、NearSweepsOther 9 / 16、NearSweepsRepass 2 / 6、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 17 / 16、CallsRepass 1 / 2、CallsClash 16 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 30.15 s: **61.5**（破片 0、GC0 1）: Weapons 39.3・WeaponClash 31.2・ContactClash 29.5・SweepSetup 25.1・Control 21.0・BotRead 13.1・SweepRun 9.0・RunCut 8.9・DriveFighter 7.7・ContactOther 5.4・BotRead2 5.3・KernelBlow 5.3・KernelPrepare 3.6・Snap 2.7・BotExecute 2.6・ContactRepass 2.5・KernelPrepareMiss 2.4・KernelBlowMiss 2.1・SnapSplit 1.8・ClashAfter 1.6・BotPerceive 1.5・Bepu 0.8・SnapStiffness 0.5・ApplyControl 0.4・SnapFind 0.4
- 種 1 の 8.70 s: **60.5**（破片 0、GC0 0）: Weapons 59.1・ContactSelf 58.7・SweepRun 58.3・RunCut 55.0・KernelBlow 54.1・KernelBlowMiss 3.4・FinishReplay 2.9・KernelPrepare 0.8・Bepu 0.6・Control 0.5・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.68 s: **46.7**（破片 0、GC0 0）: Weapons 45.2・ContactSelf 44.9・SweepRun 44.5・RunCut 44.3・KernelBlow 38.8・KernelPrepare 5.4・KernelBlowMiss 4.2・KernelPrepareMiss 2.1・Bepu 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 8.67 s: **45.7**（破片 0、GC0 0）: Weapons 43.1・ContactSelf 42.7・SweepRun 42.4・RunCut 42.2・KernelBlow 41.5・KernelBlowMiss 1.9・Control 1.1・Bepu 1.1・DriveFighter 0.7・ApplyControl 0.7・KernelPrepare 0.6・FighterStanding 0.5
- 種 1 の 8.72 s: **45.1**（破片 0、GC0 1）: Weapons 43.4・ContactSelf 42.8・SweepRun 42.5・RunCut 42.3・KernelBlow 41.4・KernelBlowMiss 3.6・KernelPrepare 0.8・Bepu 0.7・Control 0.6・KernelPrepareMiss 0.4・DriveFighter 0.3・SweepSetup 0.3・ApplyControl 0.3
- 種 2 の 10.13 s: **38.3**（破片 0、GC0 0）: Weapons 37.1・ContactSelf 36.9・SweepRun 36.7・RunCut 36.4・KernelBlow 35.7・KernelPrepare 0.6・KernelBlowMiss 0.5・Bepu 0.5・Control 0.4・RunMass 0.3
- 種 1 の 1.63 s: **37.0**（破片 0、GC0 0）: Weapons 32.6・ContactSelf 32.0・SweepRun 31.3・RunCut 30.8・KernelBlow 29.8・KernelBlowMiss 2.3・Bepu 2.2・Control 1.8・DriveFighter 1.2・ApplyControl 1.2・KernelPrepare 1.0・FighterStanding 0.9・BotRead 0.4・RunMass 0.4・Bend 0.4
- 種 1 の 8.92 s: **33.7**（破片 0、GC0 0）: Weapons 30.7・WeaponClash 27.6・ContactClash 26.6・SweepRun 14.4・RunCut 14.4・KernelPrepare 12.0・SweepSetup 8.4・Snap 6.5・SnapSplit 4.0・KernelPrepareMiss 3.0・ContactSelf 2.4・KernelBlow 2.3・SnapStiffness 2.2・Control 1.6・Perception 1.0・ClashAfter 0.9・Bepu 0.9・KernelBlowMiss 0.9・ContactOther 0.5・DriveFighter 0.4・ApplyControl 0.4・Disconnect 0.3
- 種 2 の 10.12 s: **31.0**（破片 0、GC0 0）: Weapons 29.8・ContactSelf 29.7・SweepRun 29.6・RunCut 29.4・KernelBlow 28.5・KernelBlowMiss 1.7・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 1 の 8.65 s: **30.5**（破片 0、GC0 0）: Weapons 29.0・ContactSelf 28.6・SweepRun 28.3・RunCut 28.1・KernelBlow 27.4・KernelBlowMiss 1.5・Bepu 0.6・KernelPrepare 0.6・Control 0.5・DriveFighter 0.4・ApplyControl 0.3

