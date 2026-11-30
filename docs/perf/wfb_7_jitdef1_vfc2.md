## perf vfc2（2026-12-01 08:48、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 20.9 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.20 | 3.15 | 10.62 | 17.00 | 67.77 | 1.1% | 424 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.561 | 13.3% | 2.05 | 2.32 | 21.60 |
| 　Perception | 0.101 | 2.4% | 0.26 | 0.20 | 2.40 |
| 　BotRead | 0.083 | 2.0% | 0.93 | 1.20 | 13.23 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.06 | 1.50 |
| 　BotRead2 | 0.004 | 0.1% | 0.11 | 0.22 | 5.39 |
| 　BotChoose | 0.005 | 0.1% | 0.25 | 0.01 | 11.85 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.11 | 2.64 |
| 　DriveFighter | 0.359 | 8.5% | 0.84 | 0.90 | 11.11 |
| 　ApplyControl | 0.342 | 8.1% | 0.66 | 0.55 | 6.48 |
| 　FighterStamina | 0.051 | 1.2% | 0.08 | 0.08 | 1.10 |
| 　FighterStanding | 0.257 | 6.1% | 0.39 | 0.41 | 4.40 |
| 　ControlTail | 0.015 | 0.4% | 0.02 | 0.02 | 3.09 |
| PreBepu | 0.021 | 0.5% | 0.04 | 0.04 | 0.25 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.22 |
| Bepu | 0.711 | 16.9% | 1.04 | 1.01 | 14.43 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.45 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.46 |
| Weapons | 2.773 | 66.0% | 20.91 | 27.54 | 66.28 |
| 　MayTouch | 0.050 | 1.2% | 0.06 | 0.06 | 0.27 |
| 　SweepSetup | 0.153 | 3.6% | 0.99 | 1.59 | 23.78 |
| 　SetupRelative | 0.044 | 1.0% | 0.09 | 0.06 | 0.55 |
| 　SetupFar | 0.026 | 0.6% | 0.06 | 0.05 | 0.48 |
| 　SweepRun | 2.296 | 54.6% | 18.09 | 23.92 | 65.57 |
| 　RunCut | 2.252 | 53.6% | 17.77 | 23.53 | 62.55 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.035 | 0.8% | 0.23 | 0.24 | 1.44 |
| 　Snap | 0.110 | 2.6% | 0.88 | 0.92 | 7.21 |
| 　SnapStiffness | 0.014 | 0.3% | 0.40 | 0.47 | 7.10 |
| 　SnapFind | 0.093 | 2.2% | 0.35 | 0.21 | 1.45 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.23 | 3.89 |
| 　Bend | 0.008 | 0.2% | 0.04 | 0.03 | 1.44 |
| 　Cut | 0.021 | 0.5% | 0.53 | 0.72 | 15.28 |
| 　Debris | 0.005 | 0.1% | 0.03 | 0.04 | 3.19 |
| 　WeaponClash | 0.194 | 4.6% | 1.12 | 2.06 | 29.93 |
| 　ClashAfter | 0.002 | 0.1% | 0.05 | 0.10 | 3.23 |
| 　ClashPush | 0.040 | 0.9% | 0.02 | 0.00 | 1.88 |
| 　ContactSelf | 0.864 | 20.6% | 13.07 | 21.55 | 65.92 |
| 　ContactOther | 1.388 | 33.0% | 5.20 | 2.13 | 16.10 |
| 　ContactRepass | 0.183 | 4.4% | 0.79 | 0.90 | 13.40 |
| 　ContactClash | 0.139 | 3.3% | 1.03 | 1.93 | 28.33 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.05 | 0.81 |
| Kicks | 0.034 | 0.8% | 0.00 | 0.00 | 8.06 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.055 | 1.3% | 0.56 | 0.24 | 8.67 |
| After | 0.005 | 0.1% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.023 | 0.6% | 0.03 | 0.03 | 0.61 |
| 　PostDebris | 0.021 | 0.5% | 0.03 | 0.03 | 0.60 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.51 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.918 | 21.8% | 2.34 | 2.01 | 16.25 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.11 |
| 　KernelBlow | 1.323 | 31.5% | 15.39 | 21.48 | 61.64 |
| 　FinishReplay | 0.003 | 0.1% | 0.07 | 0.13 | 2.61 |
| 　KernelPrepareMiss | 0.731 | 17.4% | 1.71 | 1.52 | 15.95 |
| 　KernelBlowMiss | 0.304 | 7.2% | 1.80 | 2.51 | 8.66 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.5 | 2.1 / 3.9 | 23% | 0.864 / 21.55 | 81% |
| 相手の体（最初の掃き） | 16.8 / 12.8 | 9.0 / 8.3 | 50% | 1.388 / 2.13 | 8% |
| 掃き直し（2 回目以降） | 1.1 / 1.6 | 2.3 / 3.1 | 18% | 0.183 / 0.90 | 3% |
| 武器どうし | 15.6 / 7.6 | 1.1 / 1.5 | 9% | 0.139 / 1.93 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 25、Candidates 12855 / 23822、ScanSamples 171 / 374、ChunksTested 403 / 1146、BridgeCells 0 / 0、FilledRebuildCells 584 / 9359、BeamRebuildCells 198 / 10726、DistanceRebuildCells 254 / 12590、ChunksCleared 478 / 1291、NearSweepsSelf 2 / 3、NearSweepsOther 9 / 15、NearSweepsRepass 2 / 5、NearSweepsClash 1 / 1、CallsSelf 2 / 3、CallsOther 17 / 17、CallsRepass 1 / 2、CallsClash 16 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.70 s: **67.8**（破片 0、GC0 0）: Weapons 66.3・ContactSelf 65.9・SweepRun 65.6・RunCut 62.5・KernelBlow 61.6・KernelBlowMiss 3.9・FinishReplay 2.6・KernelPrepare 0.8・Bepu 0.6・Control 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.3・KernelPrepareMiss 0.3
- 種 1 の 30.15 s: **60.6**（破片 0、GC0 1）: Weapons 37.8・WeaponClash 29.9・ContactClash 28.3・SweepSetup 23.8・Control 21.6・BotRead 13.2・SweepRun 9.0・RunCut 8.9・DriveFighter 8.0・ContactOther 5.4・BotRead2 5.4・KernelBlow 5.3・KernelPrepare 3.6・Snap 2.9・BotExecute 2.6・KernelPrepareMiss 2.4・ContactRepass 2.1・KernelBlowMiss 2.1・SnapSplit 1.7・ClashAfter 1.5・BotPerceive 1.5・SnapStiffness 0.8・Bepu 0.8・ApplyControl 0.5・SnapFind 0.4・Perception 0.3・FighterStanding 0.3
- 種 1 の 8.72 s: **48.6**（破片 0、GC0 0）: Weapons 46.9・ContactSelf 46.7・SweepRun 46.4・RunCut 46.1・KernelBlow 45.3・KernelBlowMiss 3.6・KernelPrepare 0.8・Bepu 0.7・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.68 s: **45.6**（破片 0、GC0 0）: Weapons 43.3・ContactSelf 43.0・SweepRun 42.7・RunCut 42.5・KernelBlow 41.6・KernelBlowMiss 4.2・Bepu 1.0・KernelPrepare 0.9・Control 0.9・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.5
- 種 1 の 8.67 s: **44.0**（破片 0、GC0 0）: Weapons 42.1・ContactSelf 41.8・SweepRun 41.4・RunCut 41.2・KernelBlow 40.6・KernelBlowMiss 2.0・Bepu 0.8・Control 0.8・KernelPrepare 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 2 の 10.13 s: **38.3**（破片 0、GC0 0）: Weapons 37.2・ContactSelf 37.0・SweepRun 36.9・RunCut 36.5・KernelBlow 35.8・KernelPrepare 0.6・KernelBlowMiss 0.5・Bepu 0.5・Control 0.4・RunMass 0.3
- 種 1 の 1.63 s: **36.3**（破片 0、GC0 0）: Weapons 31.4・ContactSelf 30.8・SweepRun 30.0・RunCut 29.6・KernelBlow 28.6・Control 2.3・KernelBlowMiss 2.2・Bepu 2.1・DriveFighter 1.6・ApplyControl 1.5・FighterStanding 1.2・KernelPrepare 0.9・BotRead 0.5・RunMass 0.4・Bend 0.3
- 種 1 の 1.67 s: **30.4**（破片 0、GC0 0）: Weapons 25.9・ContactSelf 25.3・SweepRun 24.9・RunCut 24.5・KernelBlow 23.7・KernelBlowMiss 2.6・Bepu 2.2・Control 1.9・DriveFighter 1.2・ApplyControl 1.2・FighterStanding 0.9・KernelPrepare 0.8・BotRead 0.4・RunMass 0.4
- 種 2 の 10.12 s: **29.8**（破片 0、GC0 0）: Weapons 28.8・ContactSelf 28.6・SweepRun 28.5・RunCut 28.3・KernelBlow 27.5・KernelBlowMiss 1.6・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 1 の 8.65 s: **29.4**（破片 0、GC0 0）: Weapons 27.8・ContactSelf 27.5・SweepRun 27.1・RunCut 27.0・KernelBlow 26.3・KernelBlowMiss 1.5・Bepu 0.7・KernelPrepare 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4

