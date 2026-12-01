## perf vfc2（2026-12-01 11:04、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.9 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.38 | 2.35 | 7.98 | 12.48 | 32.27 | 0.4% | 434 / 2 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.551 | 16.3% | 1.30 | 1.66 | 11.57 |
| 　Perception | 0.113 | 3.3% | 0.20 | 0.21 | 1.13 |
| 　BotRead | 0.065 | 1.9% | 0.49 | 0.65 | 10.85 |
| 　BotPerceive | 0.003 | 0.1% | 0.00 | 0.00 | 0.27 |
| 　BotRead2 | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　DriveFighter | 0.356 | 10.5% | 0.52 | 0.66 | 5.37 |
| 　ApplyControl | 0.338 | 10.0% | 0.47 | 0.56 | 2.73 |
| 　FighterStamina | 0.048 | 1.4% | 0.06 | 0.07 | 0.41 |
| 　FighterStanding | 0.257 | 7.6% | 0.35 | 0.44 | 2.61 |
| 　ControlTail | 0.014 | 0.4% | 0.08 | 0.14 | 2.84 |
| PreBepu | 0.021 | 0.6% | 0.03 | 0.03 | 0.50 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.05 |
| Bepu | 0.633 | 18.7% | 1.01 | 1.20 | 8.79 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.08 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.23 |
| Weapons | 2.072 | 61.3% | 13.99 | 16.91 | 25.68 |
| 　MayTouch | 0.056 | 1.7% | 0.08 | 0.08 | 0.20 |
| 　SweepSetup | 0.136 | 4.0% | 0.74 | 1.11 | 10.03 |
| 　SetupRelative | 0.042 | 1.3% | 0.09 | 0.09 | 0.22 |
| 　SetupFar | 0.023 | 0.7% | 0.26 | 0.46 | 9.62 |
| 　SweepRun | 1.582 | 46.8% | 12.29 | 14.49 | 25.33 |
| 　RunCut | 1.550 | 45.9% | 12.02 | 14.26 | 25.13 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.024 | 0.7% | 0.24 | 0.20 | 1.20 |
| 　Snap | 0.069 | 2.0% | 0.36 | 0.41 | 2.86 |
| 　SnapStiffness | 0.009 | 0.3% | 0.08 | 0.13 | 2.40 |
| 　SnapFind | 0.058 | 1.7% | 0.26 | 0.24 | 0.63 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.03 | 2.81 |
| 　Bend | 0.008 | 0.2% | 0.05 | 0.06 | 0.33 |
| 　Cut | 0.019 | 0.6% | 0.39 | 0.70 | 14.93 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.25 |
| 　WeaponClash | 0.158 | 4.7% | 0.82 | 1.04 | 12.69 |
| 　ClashAfter | 0.000 | 0.0% | 0.02 | 0.04 | 0.93 |
| 　ClashPush | 0.066 | 2.0% | 0.00 | 0.00 | 0.79 |
| 　ContactSelf | 0.521 | 15.4% | 5.06 | 7.97 | 25.42 |
| 　ContactOther | 1.073 | 31.8% | 6.71 | 6.12 | 18.53 |
| 　ContactRepass | 0.144 | 4.3% | 0.81 | 0.88 | 4.28 |
| 　ContactClash | 0.075 | 2.2% | 0.78 | 0.98 | 11.73 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.21 |
| Kicks | 0.020 | 0.6% | 0.22 | 0.32 | 2.74 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.041 | 1.2% | 0.37 | 0.28 | 3.85 |
| After | 0.006 | 0.2% | 0.02 | 0.02 | 0.08 |
| PostStep | 0.018 | 0.5% | 0.03 | 0.02 | 0.70 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.02 | 0.29 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.69 |
| 　KernelPrepare | 0.717 | 21.2% | 3.04 | 2.88 | 5.24 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.824 | 24.4% | 8.94 | 11.33 | 24.62 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.568 | 16.8% | 2.30 | 2.17 | 4.38 |
| 　KernelBlowMiss | 0.165 | 4.9% | 1.11 | 1.26 | 8.04 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.0 | 1.9 / 4.0 | 8% | 0.521 / 7.97 | 50% |
| 相手の体（最初の掃き） | 24.5 / 23.0 | 8.4 / 27.8 | 58% | 1.073 / 6.12 | 38% |
| 掃き直し（2 回目以降） | 1.0 / 3.2 | 2.0 / 9.8 | 20% | 0.144 / 0.88 | 5% |
| 武器どうし | 27.3 / 13.6 | 0.7 / 6.3 | 13% | 0.075 / 0.98 | 6% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 51、Candidates 11554 / 47118、ScanSamples 145 / 889、ChunksTested 386 / 1762、BridgeCells 0 / 0、FilledRebuildCells 209 / 4607、BeamRebuildCells 185 / 3071、DistanceRebuildCells 206 / 5374、ChunksCleared 503 / 1627、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 29、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 7、CallsSelf 2 / 3、CallsOther 24 / 24、CallsRepass 1 / 3、CallsClash 27 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **32.3**（破片 0、GC0 0）: Weapons 19.2・SweepRun 18.2・RunCut 17.9・KernelBlow 14.9・ContactSelf 12.5・Control 11.6・BotRead 10.8・ContactOther 5.5・KernelPrepare 3.0・KernelBlowMiss 2.4・KernelPrepareMiss 2.3・Bepu 1.0・ContactRepass 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterSplit 0.4・FighterStanding 0.3・SweepSetup 0.3
- 種 1 の 30.07 s: **27.3**（破片 2、GC0 0）: Weapons 24.8・Cut 14.9・SweepRun 8.9・RunCut 8.5・ContactOther 6.9・KernelBlow 5.2・KernelPrepare 3.3・KernelPrepareMiss 2.8・Control 1.1・ContactSelf 1.1・ContactRepass 0.9・Bepu 0.8・KernelBlowMiss 0.8・WeaponClash 0.7・ContactClash 0.7・BotRead 0.6・FighterSplit 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3
- 種 2 の 6.63 s: **27.1**（破片 0、GC0 0）: Weapons 25.7・ContactSelf 25.4・SweepRun 25.3・RunCut 25.1・KernelBlow 24.6・Bepu 0.7・KernelPrepare 0.5・Control 0.5・KernelBlowMiss 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 6.65 s: **26.0**（破片 0、GC0 0）: Weapons 24.6・ContactSelf 24.3・SweepRun 24.2・RunCut 24.0・KernelBlow 23.4・Bepu 0.6・KernelPrepare 0.6・Control 0.4・KernelPrepareMiss 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 6.60 s: **25.7**（破片 0、GC0 0）: Weapons 24.6・ContactSelf 24.4・SweepRun 24.3・RunCut 24.2・KernelBlow 23.6・KernelBlowMiss 1.2・KernelPrepare 0.6・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 2 の 7.37 s: **24.8**（破片 0、GC0 0）: Weapons 22.8・ContactOther 18.5・SweepRun 10.3・RunCut 10.2・SweepSetup 10.0・SetupFar 9.6・KernelBlow 6.8・KernelPrepare 3.3・KernelPrepareMiss 2.6・ContactSelf 1.9・Snap 1.8・ContactRepass 1.6・SnapStiffness 1.5・Bepu 1.0・Control 0.9・KernelBlowMiss 0.7・DriveFighter 0.5・ApplyControl 0.4・WeaponClash 0.4・ContactClash 0.4・SnapFind 0.3・Perception 0.3・FighterStanding 0.3
- 種 1 の 8.27 s: **24.2**（破片 0、GC0 1）: Weapons 22.7・SweepRun 21.7・RunCut 21.4・KernelBlow 18.8・ContactSelf 17.5・ContactOther 4.4・KernelPrepare 2.6・KernelPrepareMiss 1.9・KernelBlowMiss 1.1・Bepu 0.7・Control 0.5・ContactRepass 0.5・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.23 s: **24.1**（破片 0、GC0 0）: Weapons 22.4・SweepRun 21.8・RunCut 21.7・KernelBlow 19.2・ContactSelf 17.9・ContactOther 4.3・KernelPrepare 2.4・KernelPrepareMiss 1.7・KernelBlowMiss 0.9・Bepu 0.8・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 11.47 s: **23.8**（破片 0、GC0 1）: Weapons 16.9・WeaponClash 12.7・ContactClash 11.7・SweepSetup 9.8・SweepRun 5.4・RunCut 5.3・KernelPrepare 3.5・Control 3.1・Kicks 2.7・KernelPrepareMiss 2.7・DriveFighter 2.7・ContactOther 2.3・Snap 1.9・KernelBlow 1.7・ContactRepass 1.2・ClashAfter 0.9・SnapStiffness 0.9・SnapSplit 0.8・Bepu 0.7・ContactSelf 0.5・KernelBlowMiss 0.5・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 8.28 s: **21.6**（破片 0、GC0 0）: Weapons 19.8・SweepRun 18.9・RunCut 18.7・KernelBlow 16.0・ContactSelf 14.2・ContactOther 4.7・KernelPrepare 2.6・KernelPrepareMiss 1.8・KernelBlowMiss 1.0・Bepu 0.9・Control 0.6・ContactRepass 0.5・DriveFighter 0.4・ApplyControl 0.4

