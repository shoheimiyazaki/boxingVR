## perf vfc2（2026-12-01 07:51、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.9 s。物理 111・判断 78。
チェックサム（計測あり）: aefcc28a78dea5f4 2ac0407aedf9747a
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.99 | 2.10 | 7.88 | 14.01 | 89.02 | 0.7% | 179 / 4 |
| 飛んでいる破片の数（描画の粒） | 92 | 64 | 284 | 355 | 382 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.657 | 22.0% | 1.80 | 2.03 | 17.77 |
| 　Perception | 0.095 | 3.2% | 0.19 | 0.18 | 2.10 |
| 　BotRead | 0.088 | 2.9% | 0.71 | 0.68 | 14.53 |
| 　BotPerceive | 0.006 | 0.2% | 0.02 | 0.04 | 0.85 |
| 　BotRead2 | 0.007 | 0.2% | 0.11 | 0.22 | 5.25 |
| 　BotChoose | 0.008 | 0.3% | 0.28 | 0.01 | 13.28 |
| 　BotExecute | 0.005 | 0.2% | 0.09 | 0.13 | 2.97 |
| 　DriveFighter | 0.459 | 15.4% | 0.83 | 1.05 | 9.84 |
| 　ApplyControl | 0.431 | 14.4% | 0.73 | 0.92 | 6.20 |
| 　FighterStamina | 0.052 | 1.7% | 0.08 | 0.09 | 1.32 |
| 　FighterStanding | 0.345 | 11.5% | 0.45 | 0.50 | 1.69 |
| 　ControlTail | 0.013 | 0.4% | 0.07 | 0.12 | 2.94 |
| PreBepu | 0.022 | 0.8% | 0.04 | 0.04 | 0.35 |
| 　Remember | 0.012 | 0.4% | 0.02 | 0.02 | 0.08 |
| Bepu | 0.703 | 23.5% | 1.88 | 1.73 | 14.16 |
| CanvasImpacts | 0.009 | 0.3% | 0.02 | 0.02 | 0.47 |
| FistHits | 0.006 | 0.2% | 0.27 | 0.01 | 12.01 |
| Weapons | 1.533 | 51.3% | 19.33 | 26.42 | 87.20 |
| 　MayTouch | 0.028 | 0.9% | 0.03 | 0.03 | 0.19 |
| 　SweepSetup | 0.066 | 2.2% | 0.27 | 0.16 | 6.07 |
| 　SetupRelative | 0.017 | 0.6% | 0.04 | 0.04 | 0.09 |
| 　SetupFar | 0.012 | 0.4% | 0.03 | 0.02 | 0.49 |
| 　SweepRun | 1.265 | 42.3% | 17.80 | 24.61 | 86.36 |
| 　RunCut | 1.248 | 41.8% | 17.54 | 24.22 | 82.28 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.012 | 0.4% | 0.15 | 0.20 | 1.31 |
| 　Snap | 0.045 | 1.5% | 0.48 | 0.49 | 6.98 |
| 　SnapStiffness | 0.009 | 0.3% | 0.31 | 0.31 | 6.84 |
| 　SnapFind | 0.035 | 1.2% | 0.16 | 0.17 | 0.58 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.90 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.04 | 1.39 |
| 　Cut | 0.020 | 0.7% | 0.60 | 0.95 | 20.53 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.04 | 3.12 |
| 　WeaponClash | 0.073 | 2.5% | 0.28 | 0.06 | 8.56 |
| 　ClashAfter | 0.002 | 0.1% | 0.00 | 0.00 | 3.11 |
| 　ClashPush | 0.016 | 0.5% | 0.01 | 0.00 | 1.31 |
| 　ContactSelf | 0.890 | 29.8% | 16.98 | 24.95 | 86.84 |
| 　ContactOther | 0.406 | 13.6% | 1.24 | 0.30 | 9.39 |
| 　ContactRepass | 0.050 | 1.7% | 0.11 | 0.04 | 3.20 |
| 　ContactClash | 0.048 | 1.6% | 0.26 | 0.05 | 8.42 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.15 |
| Kicks | 0.003 | 0.1% | 0.00 | 0.00 | 1.54 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.37 |
| FighterSplit | 0.025 | 0.8% | 0.18 | 0.25 | 6.09 |
| After | 0.005 | 0.2% | 0.02 | 0.02 | 0.37 |
| PostStep | 0.017 | 0.6% | 0.04 | 0.03 | 0.66 |
| 　PostDebris | 0.014 | 0.5% | 0.03 | 0.03 | 0.65 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.49 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.394 | 13.2% | 1.24 | 0.85 | 9.88 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelBlow | 0.848 | 28.4% | 16.27 | 23.33 | 81.39 |
| 　FinishReplay | 0.002 | 0.1% | 0.09 | 0.18 | 3.58 |
| 　KernelPrepareMiss | 0.312 | 10.4% | 0.80 | 0.44 | 7.91 |
| 　KernelBlowMiss | 0.241 | 8.0% | 1.40 | 1.87 | 6.69 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.6 / 3.9 | 1.8 / 4.7 | 67% | 0.890 / 24.95 | 98% |
| 相手の体（最初の掃き） | 9.4 / 4.4 | 2.5 / 1.6 | 23% | 0.406 / 0.30 | 1% |
| 掃き直し（2 回目以降） | 0.4 / 0.8 | 0.5 / 0.4 | 5% | 0.050 / 0.04 | 0% |
| 武器どうし | 11.4 / 2.5 | 0.3 / 0.3 | 4% | 0.048 / 0.05 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 5 / 9、Candidates 5617 / 14331、ScanSamples 111 / 486、ChunksTested 179 / 718、BridgeCells 0 / 0、FilledRebuildCells 206 / 1751、BeamRebuildCells 177 / 7508、DistanceRebuildCells 158 / 2987、ChunksCleared 398 / 1110、NearSweepsSelf 2 / 4、NearSweepsOther 2 / 4、NearSweepsRepass 1 / 1、NearSweepsClash 0 / 1、CallsSelf 2 / 4、CallsOther 9 / 5、CallsRepass 0 / 1、CallsClash 11 / 3

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **89.0**（破片 0、GC0 0）: Weapons 87.2・ContactSelf 86.8・SweepRun 86.4・RunCut 82.3・KernelBlow 81.4・FinishReplay 3.6・KernelBlowMiss 3.3・KernelPrepare 0.8・Bepu 0.7・Control 0.7・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.4・Snap 0.4・SnapFind 0.3・FighterStanding 0.3
- 種 1 の 8.63 s: **56.8**（破片 0、GC0 1）: Weapons 54.8・ContactSelf 54.3・SweepRun 54.0・RunCut 53.8・KernelBlow 53.2・KernelBlowMiss 2.0・Bepu 0.8・Control 0.8・KernelPrepare 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4・SweepSetup 0.3
- 種 1 の 8.65 s: **56.3**（破片 0、GC0 0）: Weapons 54.6・ContactSelf 54.3・SweepRun 54.0・RunCut 53.7・KernelBlow 52.8・KernelBlowMiss 4.4・KernelPrepare 0.9・Control 0.7・Bepu 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4・KernelPrepareMiss 0.3
- 種 1 の 1.63 s: **39.7**（破片 0、GC0 0）: Weapons 35.1・ContactSelf 34.6・SweepRun 33.6・RunCut 33.1・KernelBlow 32.0・KernelBlowMiss 2.3・Bepu 2.2・Control 2.1・DriveFighter 1.4・ApplyControl 1.3・FighterStanding 1.0・KernelPrepare 1.0・BotRead 0.4・RunMass 0.4・Bend 0.3・Snap 0.3
- 種 1 の 8.68 s: **34.9**（破片 0、GC0 0）: Weapons 32.9・ContactSelf 32.7・SweepRun 32.4・RunCut 32.0・KernelBlow 31.3・KernelBlowMiss 4.3・Bepu 0.8・KernelPrepare 0.7・Control 0.7・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.4・FighterStanding 0.3
- 種 1 の 1.67 s: **31.2**（破片 0、GC0 0）: Weapons 26.5・ContactSelf 26.0・SweepRun 25.6・RunCut 25.1・KernelBlow 24.3・KernelBlowMiss 2.6・Bepu 2.2・Control 2.0・DriveFighter 1.4・ApplyControl 1.3・FighterStanding 1.0・KernelPrepare 0.8・BotRead 0.4・RunMass 0.4
- 種 1 の 8.62 s: **29.4**（破片 0、GC0 0）: Weapons 27.7・ContactSelf 27.5・SweepRun 27.2・RunCut 27.0・KernelBlow 26.1・KernelBlowMiss 2.7・KernelPrepare 0.8・Bepu 0.7・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・KernelPrepareMiss 0.5・FighterStanding 0.3
- 種 1 の 22.18 s: **28.5**（破片 2、GC0 0）: Weapons 26.7・SweepRun 26.0・RunCut 25.6・KernelBlow 24.1・ContactSelf 24.1・ContactOther 2.3・KernelPrepare 1.4・Bepu 1.0・KernelPrepareMiss 0.9・KernelBlowMiss 0.9・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 21.10 s: **27.5**（破片 1、GC0 0）: Weapons 25.2・Cut 20.5・SweepRun 4.0・RunCut 3.9・ContactOther 2.8・KernelPrepare 2.1・KernelBlow 1.8・KernelPrepareMiss 1.4・Control 1.2・DriveFighter 1.1・Bepu 0.9・ContactRepass 0.8・WeaponClash 0.8・ContactClash 0.7・ApplyControl 0.6・FighterStanding 0.4・KernelBlowMiss 0.4
- 種 1 の 22.25 s: **27.3**（破片 2、GC0 0）: Weapons 25.4・SweepRun 25.1・RunCut 24.9・ContactSelf 24.4・KernelBlow 23.6・KernelBlowMiss 1.7・KernelPrepare 1.3・KernelPrepareMiss 1.1・Bepu 1.0・ContactOther 0.9・Control 0.6・DriveFighter 0.3・ApplyControl 0.3

