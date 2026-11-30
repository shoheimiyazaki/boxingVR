## perf vfc2（2026-12-01 07:50、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 21.1 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.28 | 3.15 | 10.76 | 17.42 | 74.04 | 1.2% | 428 / 6 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.576 | 13.4% | 2.40 | 2.51 | 21.81 |
| 　Perception | 0.102 | 2.4% | 0.24 | 0.23 | 2.47 |
| 　BotRead | 0.089 | 2.1% | 0.97 | 1.23 | 13.29 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.07 | 1.60 |
| 　BotRead2 | 0.004 | 0.1% | 0.11 | 0.22 | 5.27 |
| 　BotChoose | 0.005 | 0.1% | 0.24 | 0.01 | 11.48 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.11 | 2.68 |
| 　DriveFighter | 0.367 | 8.6% | 1.16 | 1.02 | 11.55 |
| 　ApplyControl | 0.349 | 8.2% | 0.75 | 0.66 | 6.38 |
| 　FighterStamina | 0.054 | 1.3% | 0.10 | 0.11 | 1.74 |
| 　FighterStanding | 0.260 | 6.1% | 0.46 | 0.47 | 5.62 |
| 　ControlTail | 0.016 | 0.4% | 0.03 | 0.03 | 2.94 |
| PreBepu | 0.022 | 0.5% | 0.05 | 0.04 | 1.61 |
| 　Remember | 0.011 | 0.2% | 0.03 | 0.02 | 0.41 |
| Bepu | 0.744 | 17.4% | 1.37 | 1.12 | 13.89 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.45 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.01 | 0.47 |
| Weapons | 2.801 | 65.4% | 20.95 | 28.25 | 72.00 |
| 　MayTouch | 0.051 | 1.2% | 0.07 | 0.07 | 0.27 |
| 　SweepSetup | 0.151 | 3.5% | 1.19 | 1.65 | 24.87 |
| 　SetupRelative | 0.043 | 1.0% | 0.08 | 0.07 | 0.21 |
| 　SetupFar | 0.025 | 0.6% | 0.06 | 0.05 | 0.50 |
| 　SweepRun | 2.316 | 54.1% | 18.11 | 24.30 | 71.24 |
| 　RunCut | 2.270 | 53.0% | 17.79 | 23.79 | 66.80 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.035 | 0.8% | 0.22 | 0.34 | 1.38 |
| 　Snap | 0.111 | 2.6% | 0.72 | 1.05 | 8.88 |
| 　SnapStiffness | 0.015 | 0.3% | 0.27 | 0.49 | 6.93 |
| 　SnapFind | 0.094 | 2.2% | 0.30 | 0.26 | 1.17 |
| 　SnapSplit | 0.001 | 0.0% | 0.14 | 0.28 | 4.92 |
| 　Bend | 0.008 | 0.2% | 0.03 | 0.05 | 1.32 |
| 　Cut | 0.022 | 0.5% | 0.44 | 0.78 | 15.64 |
| 　Debris | 0.005 | 0.1% | 0.04 | 0.05 | 2.88 |
| 　WeaponClash | 0.201 | 4.7% | 1.74 | 2.23 | 30.80 |
| 　ClashAfter | 0.002 | 0.1% | 0.06 | 0.12 | 2.92 |
| 　ClashPush | 0.043 | 1.0% | 0.07 | 0.01 | 2.16 |
| 　ContactSelf | 0.876 | 20.5% | 13.62 | 21.88 | 71.59 |
| 　ContactOther | 1.395 | 32.6% | 4.29 | 2.84 | 17.84 |
| 　ContactRepass | 0.182 | 4.3% | 0.64 | 0.32 | 3.61 |
| 　ContactClash | 0.142 | 3.3% | 1.59 | 2.08 | 29.20 |
| Disconnect | 0.002 | 0.0% | 0.03 | 0.06 | 0.96 |
| Kicks | 0.034 | 0.8% | 0.00 | 0.00 | 8.58 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.81 |
| FighterSplit | 0.055 | 1.3% | 0.57 | 0.42 | 9.61 |
| After | 0.005 | 0.1% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.024 | 0.6% | 0.03 | 0.04 | 0.60 |
| 　PostDebris | 0.021 | 0.5% | 0.03 | 0.03 | 0.59 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.48 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 0.926 | 21.6% | 2.35 | 1.66 | 11.90 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.12 |
| 　KernelBlow | 1.333 | 31.1% | 15.40 | 22.09 | 65.89 |
| 　FinishReplay | 0.003 | 0.1% | 0.08 | 0.15 | 3.05 |
| 　KernelPrepareMiss | 0.736 | 17.2% | 1.67 | 0.95 | 8.78 |
| 　KernelBlowMiss | 0.310 | 7.2% | 1.94 | 2.11 | 8.35 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.5 | 2.1 / 3.7 | 24% | 0.876 / 21.88 | 81% |
| 相手の体（最初の掃き） | 16.8 / 13.3 | 9.0 / 8.2 | 53% | 1.395 / 2.84 | 10% |
| 掃き直し（2 回目以降） | 1.1 / 1.5 | 2.3 / 2.1 | 14% | 0.182 / 0.32 | 1% |
| 武器どうし | 15.6 / 7.6 | 1.1 / 1.5 | 9% | 0.142 / 2.08 | 8% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 25、Candidates 12855 / 25567、ScanSamples 171 / 422、ChunksTested 403 / 1134、BridgeCells 0 / 0、FilledRebuildCells 584 / 9359、BeamRebuildCells 198 / 7383、DistanceRebuildCells 254 / 15181、ChunksCleared 478 / 1506、NearSweepsSelf 2 / 4、NearSweepsOther 9 / 15、NearSweepsRepass 2 / 5、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 17 / 16、CallsRepass 1 / 2、CallsClash 16 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.70 s: **74.0**（破片 0、GC0 0）: Weapons 72.0・ContactSelf 71.6・SweepRun 71.2・RunCut 66.8・KernelBlow 65.9・KernelBlowMiss 3.6・FinishReplay 3.0・RunMass 1.4・Bepu 0.8・KernelPrepare 0.8・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4・KernelPrepareMiss 0.3
- 種 1 の 30.15 s: **61.7**（破片 0、GC0 1）: Weapons 38.7・WeaponClash 30.8・ContactClash 29.2・SweepSetup 24.9・Control 21.8・BotRead 13.3・SweepRun 9.1・RunCut 9.0・DriveFighter 8.2・ContactOther 5.4・KernelBlow 5.3・BotRead2 5.3・KernelPrepare 3.6・BotExecute 2.7・Snap 2.7・KernelPrepareMiss 2.4・ContactRepass 2.2・KernelBlowMiss 2.1・SnapSplit 1.8・BotPerceive 1.6・ClashAfter 1.5・Bepu 0.8・SnapStiffness 0.5・ApplyControl 0.4・SnapFind 0.4・Disconnect 0.3
- 種 1 の 8.72 s: **49.6**（破片 0、GC0 0）: Weapons 47.6・ContactSelf 47.3・SweepRun 46.9・RunCut 46.6・KernelBlow 45.8・KernelBlowMiss 3.9・KernelPrepare 0.8・Bepu 0.7・Control 0.7・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.4・FighterSplit 0.4・FighterStanding 0.3
- 種 1 の 8.68 s: **48.7**（破片 0、GC0 1）: Weapons 46.6・ContactSelf 45.9・SweepRun 45.6・RunCut 45.0・KernelBlow 44.1・KernelBlowMiss 4.3・KernelPrepare 0.9・Bepu 0.9・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.5・FighterStanding 0.4・ContactOther 0.3・KernelPrepareMiss 0.3
- 種 1 の 8.67 s: **44.8**（破片 0、GC0 0）: Weapons 42.8・ContactSelf 42.4・SweepRun 42.1・RunCut 41.8・KernelBlow 41.2・KernelBlowMiss 2.1・Control 0.9・Bepu 0.8・KernelPrepare 0.6・DriveFighter 0.6・ApplyControl 0.5・FighterStanding 0.4
- 種 2 の 10.13 s: **42.5**（破片 0、GC0 0）: Weapons 41.2・ContactSelf 41.0・SweepRun 40.8・RunCut 40.4・KernelBlow 39.8・KernelPrepare 0.7・Control 0.5・KernelBlowMiss 0.5・Bepu 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.4・RunMass 0.3
- 種 1 の 8.65 s: **38.6**（破片 0、GC0 0）: Weapons 36.5・ContactSelf 36.0・SweepRun 35.7・RunCut 35.5・KernelBlow 34.8・KernelBlowMiss 1.6・Bepu 0.8・Control 0.8・KernelPrepare 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 1.63 s: **37.2**（破片 0、GC0 0）: Weapons 32.2・ContactSelf 31.5・SweepRun 30.8・RunCut 30.3・KernelBlow 29.3・Bepu 2.3・Control 2.3・KernelBlowMiss 2.3・DriveFighter 1.5・ApplyControl 1.4・FighterStanding 1.1・KernelPrepare 0.9・BotRead 0.5・RunMass 0.4・Bend 0.3
- 種 1 の 1.67 s: **31.6**（破片 0、GC0 0）: Weapons 26.8・ContactSelf 26.2・SweepRun 25.7・RunCut 25.3・KernelBlow 24.4・KernelBlowMiss 2.7・Bepu 2.3・Control 2.1・DriveFighter 1.4・ApplyControl 1.4・FighterStanding 1.0・KernelPrepare 0.8・BotRead 0.4・RunMass 0.4・Cut 0.3・KernelPrepareMiss 0.3
- 種 2 の 10.12 s: **30.4**（破片 0、GC0 0）: Weapons 29.3・ContactSelf 29.2・SweepRun 29.1・RunCut 28.9・KernelBlow 28.1・KernelBlowMiss 1.6・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.3

