## perf vfc2（2026-12-01 17:37、GRANDEDESKTOP）

種 1,2,3,4 × 最大 40 秒、9600 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 27.3 s。物理 112・判断 78。
チェックサム（計測あり）: ba12ff1c4b5e6fac aca103352fe91226 10b267105629855b e895273e877b1e03 / 計測なし: ba12ff1c4b5e6fac aca103352fe91226 10b267105629855b e895273e877b1e03（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.78 | 2.18 | 6.57 | 10.13 | 22.37 | 0.1% | 472 / 2 |
| 飛んでいる破片の数（描画の粒） | 147 | 135 | 391 | 596 | 707 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.446 | 16.0% | 0.60 | 0.47 | 3.51 |
| 　Perception | 0.076 | 2.7% | 0.16 | 0.10 | 0.90 |
| 　BotRead | 0.052 | 1.9% | 0.08 | 0.05 | 0.66 |
| 　BotPerceive | 0.003 | 0.1% | 0.00 | 0.00 | 0.53 |
| 　BotRead2 | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　BotExecute | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　DriveFighter | 0.304 | 10.9% | 0.33 | 0.31 | 3.33 |
| 　ApplyControl | 0.294 | 10.6% | 0.32 | 0.30 | 0.91 |
| 　FighterStamina | 0.044 | 1.6% | 0.05 | 0.05 | 0.58 |
| 　FighterStanding | 0.182 | 6.5% | 0.21 | 0.18 | 0.49 |
| 　FighterDown | 0.039 | 1.4% | 0.02 | 0.03 | 0.54 |
| 　ControlTail | 0.013 | 0.5% | 0.02 | 0.01 | 0.34 |
| PreBepu | 0.022 | 0.8% | 0.02 | 0.02 | 0.22 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.21 |
| Bepu | 0.599 | 21.5% | 0.70 | 0.65 | 1.62 |
| CanvasImpacts | 0.008 | 0.3% | 0.01 | 0.01 | 0.37 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.22 |
| Weapons | 1.587 | 57.0% | 10.77 | 15.30 | 20.97 |
| 　MayTouch | 0.024 | 0.9% | 0.04 | 0.02 | 0.10 |
| 　SweepSetup | 0.069 | 2.5% | 0.18 | 0.12 | 2.21 |
| 　SetupRelative | 0.022 | 0.8% | 0.04 | 0.02 | 0.12 |
| 　SetupFar | 0.011 | 0.4% | 0.03 | 0.02 | 0.11 |
| 　SweepRun | 1.416 | 50.8% | 10.33 | 14.89 | 20.73 |
| 　RunCut | 1.395 | 50.1% | 10.15 | 14.70 | 20.53 |
| 　RunMass | 0.017 | 0.6% | 0.17 | 0.17 | 0.56 |
| 　Snap | 0.039 | 1.4% | 0.20 | 0.12 | 1.32 |
| 　SnapStiffness | 0.005 | 0.2% | 0.03 | 0.02 | 0.60 |
| 　SnapFind | 0.034 | 1.2% | 0.15 | 0.10 | 0.37 |
| 　SnapSplit | 0.000 | 0.0% | 0.02 | 0.00 | 0.78 |
| 　Bend | 0.004 | 0.1% | 0.02 | 0.01 | 0.47 |
| 　Cut | 0.009 | 0.3% | 0.08 | 0.06 | 0.88 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.03 | 0.12 |
| 　WeaponClash | 0.040 | 1.4% | 0.18 | 0.07 | 3.36 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　ClashPush | 0.008 | 0.3% | 0.00 | 0.00 | 0.49 |
| 　ContactSelf | 0.695 | 24.9% | 6.38 | 13.78 | 20.85 |
| 　ContactOther | 0.681 | 24.4% | 3.43 | 1.06 | 8.88 |
| 　ContactRepass | 0.089 | 3.2% | 0.60 | 0.25 | 2.47 |
| 　ContactClash | 0.026 | 0.9% | 0.17 | 0.06 | 3.34 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.00 | 0.41 |
| Kicks | 0.061 | 2.2% | 0.20 | 0.01 | 5.12 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.030 | 1.1% | 0.21 | 0.26 | 1.09 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.08 |
| PostStep | 0.018 | 0.6% | 0.03 | 0.04 | 0.14 |
| 　PostDebris | 0.016 | 0.6% | 0.03 | 0.03 | 0.13 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.716 | 25.7% | 2.58 | 1.28 | 6.56 |
| 　KernelPose | 0.002 | 0.1% | 0.01 | 0.01 | 0.08 |
| 　KernelBlow | 0.674 | 24.2% | 7.55 | 13.41 | 19.74 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.02 | 0.06 |
| 　KernelPrepareMiss | 0.585 | 21.0% | 1.88 | 0.79 | 5.70 |
| 　KernelBlowMiss | 0.086 | 3.1% | 0.43 | 0.52 | 2.90 |
| 　CacheFilled | 0.001 | 0.0% | 0.02 | 0.00 | 1.44 |
| 　CacheDistance | 0.002 | 0.1% | 0.03 | 0.04 | 0.84 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.00 | 0.58 |
| 　BlowOverlap | 0.044 | 1.6% | 1.52 | 3.52 | 6.08 |
| 　BlowGive | 0.002 | 0.1% | 0.09 | 0.25 | 0.71 |
| 　BlowPatch | 0.131 | 4.7% | 3.05 | 6.53 | 11.02 |
| 　BlowStep | 0.015 | 0.5% | 0.47 | 1.20 | 3.17 |
| 　BlowFinish | 0.029 | 1.1% | 0.09 | 0.02 | 1.03 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 4.3 | 2.4 / 5.1 | 50% | 0.695 / 13.78 | 91% |
| 相手の体（最初の掃き） | 7.5 / 5.5 | 3.3 / 3.4 | 33% | 0.681 / 1.06 | 7% |
| 掃き直し（2 回目以降） | 0.6 / 1.1 | 0.8 / 1.3 | 13% | 0.089 / 0.25 | 2% |
| 武器どうし | 6.7 / 2.5 | 0.2 / 0.4 | 4% | 0.026 / 0.06 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 7 / 21、Candidates 14004 / 50657、ScanSamples 58 / 345、ChunksTested 119 / 523、BridgeCells 0 / 0、FilledRebuildCells 119 / 4392、BeamRebuildCells 55 / 2963、DistanceRebuildCells 103 / 3444、ChunksCleared 175 / 579、NearSweepsSelf 2 / 4、NearSweepsOther 3 / 11、NearSweepsRepass 1 / 4、NearSweepsClash 0 / 2、CallsSelf 2 / 4、CallsOther 8 / 7、CallsRepass 1 / 2、CallsClash 7 / 2、SweepSamples 60 / 429、RunSamples 4 / 64

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 4 の 22.93 s: **22.4**（破片 0、GC0 0）: Weapons 20.7・ContactSelf 20.5・SweepRun 20.4・RunCut 20.2・KernelBlow 19.4・BlowPatch 10.5・BlowOverlap 6.1・BlowStep 1.1・KernelPrepare 0.8・FighterSplit 0.6・Bepu 0.5・KernelPrepareMiss 0.5・KernelBlowMiss 0.5・Control 0.5・DriveFighter 0.3
- 種 3 の 5.27 s: **22.2**（破片 0、GC0 0）: Weapons 21.0・ContactSelf 20.9・SweepRun 20.7・RunCut 20.5・KernelBlow 19.7・BlowPatch 8.9・BlowOverlap 5.8・BlowStep 2.8・KernelPrepare 0.8・BlowGive 0.6・KernelBlowMiss 0.6・Bepu 0.6・Control 0.4・KernelPrepareMiss 0.4・DriveFighter 0.3
- 種 4 の 22.90 s: **22.2**（破片 0、GC0 0）: Weapons 20.9・ContactSelf 20.8・SweepRun 20.6・RunCut 20.4・KernelBlow 19.6・BlowPatch 11.0・BlowOverlap 5.6・BlowStep 1.3・KernelPrepare 0.8・Bepu 0.6・KernelBlowMiss 0.6・Control 0.4・KernelPrepareMiss 0.4
- 種 2 の 27.27 s: **21.7**（破片 0、GC0 0）: Weapons 20.3・ContactSelf 20.2・SweepRun 20.1・RunCut 19.8・KernelBlow 19.1・BlowPatch 11.0・BlowOverlap 5.3・BlowStep 1.2・KernelPrepare 0.7・Bepu 0.6・Control 0.4・KernelBlowMiss 0.4
- 種 2 の 10.30 s: **19.9**（破片 0、GC0 0）: Weapons 18.6・ContactSelf 18.3・SweepRun 18.2・RunCut 17.9・KernelBlow 17.2・BlowPatch 6.4・BlowOverlap 5.4・BlowStep 3.2・BlowGive 0.7・KernelPrepare 0.6・Bepu 0.6・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.77 s: **19.5**（破片 0、GC0 0）: Weapons 18.0・ContactSelf 17.9・SweepRun 17.7・RunCut 17.5・KernelBlow 16.8・BlowPatch 8.7・BlowOverlap 4.8・BlowStep 1.5・KernelPrepare 0.7・FighterSplit 0.5・Bepu 0.5・Control 0.4・BlowGive 0.3・KernelBlowMiss 0.3
- 種 4 の 22.92 s: **19.4**（破片 0、GC0 0）: Weapons 18.1・ContactSelf 18.0・SweepRun 17.9・RunCut 17.7・KernelBlow 16.8・BlowPatch 9.2・BlowOverlap 4.6・BlowStep 1.2・KernelPrepare 0.9・Bepu 0.6・KernelBlowMiss 0.5・KernelPrepareMiss 0.5・Control 0.5・DriveFighter 0.3
- 種 4 の 13.93 s: **19.2**（破片 0、GC0 0）: Weapons 17.9・ContactSelf 17.8・SweepRun 17.7・RunCut 17.5・KernelBlow 16.8・BlowPatch 9.6・BlowOverlap 4.7・BlowStep 1.0・KernelPrepare 0.7・Bepu 0.5・Control 0.4・KernelBlowMiss 0.4・KernelPrepareMiss 0.4
- 種 3 の 5.28 s: **17.0**（破片 0、GC0 0）: Weapons 15.7・ContactSelf 15.6・SweepRun 15.4・RunCut 15.0・KernelBlow 14.3・BlowPatch 7.1・BlowOverlap 4.3・BlowStep 1.1・KernelPrepare 0.7・Bepu 0.6・Control 0.5・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.75 s: **16.9**（破片 0、GC0 0）: Weapons 15.6・ContactSelf 15.4・SweepRun 15.2・RunCut 15.0・KernelBlow 14.1・BlowPatch 8.7・BlowOverlap 2.5・BlowStep 1.3・KernelPrepare 1.0・Bepu 0.7・Control 0.4・KernelPrepareMiss 0.4

