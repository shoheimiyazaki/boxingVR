## perf vfc2（2026-12-01 17:49、GRANDEDESKTOP）

種 1,2,3,4 × 最大 40 秒、9600 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 27.1 s。物理 113・判断 78。
チェックサム（計測あり）: a98365518597b88e dd61ec663f13152f 390c57131fca2773 6cbb3f89dafffc56 / 計測なし: a98365518597b88e dd61ec663f13152f 390c57131fca2773 6cbb3f89dafffc56（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.76 | 2.32 | 5.77 | 8.86 | 22.54 | 0.1% | 454 / 1 |
| 飛んでいる破片の数（描画の粒） | 105 | 46 | 436 | 664 | 714 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.516 | 18.7% | 0.55 | 0.50 | 5.10 |
| 　Perception | 0.066 | 2.4% | 0.09 | 0.09 | 1.82 |
| 　BotRead | 0.066 | 2.4% | 0.07 | 0.05 | 0.85 |
| 　BotPerceive | 0.012 | 0.4% | 0.01 | 0.00 | 0.80 |
| 　BotRead2 | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　DriveFighter | 0.366 | 13.3% | 0.37 | 0.35 | 4.89 |
| 　ApplyControl | 0.346 | 12.5% | 0.33 | 0.31 | 2.30 |
| 　FighterStamina | 0.046 | 1.7% | 0.05 | 0.05 | 1.65 |
| 　FighterStanding | 0.224 | 8.1% | 0.19 | 0.16 | 0.70 |
| 　FighterDown | 0.045 | 1.6% | 0.06 | 0.08 | 0.40 |
| 　ControlTail | 0.016 | 0.6% | 0.01 | 0.01 | 0.35 |
| PreBepu | 0.022 | 0.8% | 0.03 | 0.02 | 0.82 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.28 |
| Bepu | 0.660 | 23.9% | 0.73 | 0.70 | 1.69 |
| CanvasImpacts | 0.009 | 0.3% | 0.01 | 0.01 | 0.35 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.28 |
| Weapons | 1.337 | 48.4% | 9.62 | 14.03 | 21.24 |
| 　MayTouch | 0.035 | 1.3% | 0.03 | 0.03 | 0.11 |
| 　SweepSetup | 0.070 | 2.5% | 0.13 | 0.11 | 1.51 |
| 　SetupRelative | 0.021 | 0.8% | 0.03 | 0.02 | 0.13 |
| 　SetupFar | 0.012 | 0.4% | 0.02 | 0.01 | 0.18 |
| 　SweepRun | 1.199 | 43.4% | 9.31 | 13.58 | 21.03 |
| 　RunCut | 1.184 | 42.9% | 9.17 | 13.43 | 20.84 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.010 | 0.4% | 0.12 | 0.14 | 0.61 |
| 　Snap | 0.036 | 1.3% | 0.15 | 0.16 | 1.09 |
| 　SnapStiffness | 0.005 | 0.2% | 0.03 | 0.06 | 0.96 |
| 　SnapFind | 0.030 | 1.1% | 0.12 | 0.10 | 0.33 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.00 | 0.87 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.02 | 0.42 |
| 　Cut | 0.007 | 0.3% | 0.06 | 0.05 | 1.04 |
| 　Debris | 0.001 | 0.0% | 0.02 | 0.03 | 0.11 |
| 　WeaponClash | 0.073 | 2.7% | 0.45 | 0.08 | 3.61 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.26 |
| 　ClashPush | 0.016 | 0.6% | 0.01 | 0.01 | 1.26 |
| 　ContactSelf | 0.704 | 25.5% | 7.44 | 12.96 | 21.15 |
| 　ContactOther | 0.380 | 13.8% | 1.39 | 0.70 | 8.91 |
| 　ContactRepass | 0.039 | 1.4% | 0.20 | 0.16 | 3.31 |
| 　ContactClash | 0.046 | 1.7% | 0.43 | 0.07 | 3.59 |
| Disconnect | 0.001 | 0.1% | 0.00 | 0.00 | 0.27 |
| Kicks | 0.168 | 6.1% | 0.18 | 0.00 | 6.14 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.40 |
| FighterSplit | 0.022 | 0.8% | 0.20 | 0.22 | 1.09 |
| After | 0.005 | 0.2% | 0.01 | 0.01 | 0.10 |
| PostStep | 0.014 | 0.5% | 0.05 | 0.05 | 0.17 |
| 　PostDebris | 0.011 | 0.4% | 0.04 | 0.04 | 0.16 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.657 | 23.8% | 1.67 | 1.09 | 6.18 |
| 　KernelPose | 0.002 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelBlow | 0.522 | 18.9% | 7.48 | 12.32 | 20.05 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.09 |
| 　KernelPrepareMiss | 0.553 | 20.0% | 1.22 | 0.67 | 5.84 |
| 　KernelBlowMiss | 0.090 | 3.2% | 0.63 | 0.63 | 4.85 |
| 　CacheFilled | 0.001 | 0.0% | 0.00 | 0.01 | 1.41 |
| 　CacheDistance | 0.002 | 0.1% | 0.02 | 0.04 | 0.86 |
| 　CacheBeam | 0.001 | 0.1% | 0.02 | 0.05 | 0.97 |
| 　BlowOverlap | 0.040 | 1.4% | 1.65 | 3.11 | 5.83 |
| 　BlowGive | 0.002 | 0.1% | 0.10 | 0.21 | 0.63 |
| 　BlowPatch | 0.118 | 4.3% | 3.46 | 6.08 | 9.80 |
| 　BlowStep | 0.015 | 0.5% | 0.53 | 1.05 | 2.84 |
| 　BlowFinish | 0.026 | 0.9% | 0.05 | 0.03 | 0.57 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.8 / 4.7 | 2.7 / 7.2 | 74% | 0.704 / 12.96 | 93% |
| 相手の体（最初の掃き） | 13.7 / 5.6 | 3.3 / 1.3 | 14% | 0.380 / 0.70 | 5% |
| 掃き直し（2 回目以降） | 0.7 / 1.7 | 0.5 / 0.6 | 6% | 0.039 / 0.16 | 1% |
| 武器どうし | 24.3 / 3.8 | 0.4 / 0.6 | 6% | 0.046 / 0.07 | 1% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 8 / 18、Candidates 10435 / 28565、ScanSamples 89 / 601、ChunksTested 144 / 674、BridgeCells 0 / 0、FilledRebuildCells 304 / 1114、BeamRebuildCells 78 / 2115、DistanceRebuildCells 102 / 1705、ChunksCleared 169 / 803、NearSweepsSelf 3 / 7、NearSweepsOther 3 / 6、NearSweepsRepass 1 / 2、NearSweepsClash 0 / 3、CallsSelf 2 / 4、CallsOther 14 / 8、CallsRepass 1 / 2、CallsClash 24 / 5、SweepSamples 89 / 707、RunSamples 4 / 84

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 3 の 5.27 s: **22.5**（破片 0、GC0 0）: Weapons 21.2・ContactSelf 21.1・SweepRun 21.0・RunCut 20.8・KernelBlow 20.0・BlowPatch 9.2・BlowOverlap 5.8・BlowStep 2.8・KernelPrepare 0.8・BlowGive 0.6・KernelBlowMiss 0.6・Bepu 0.6・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3
- 種 1 の 8.75 s: **22.5**（破片 0、GC0 0）: Weapons 21.2・ContactSelf 21.0・SweepRun 20.9・RunCut 20.5・KernelBlow 19.7・BlowPatch 9.5・BlowOverlap 5.6・BlowStep 2.1・KernelPrepare 0.8・Bepu 0.6・KernelBlowMiss 0.5・BlowGive 0.4・Control 0.4・RunMass 0.3
- 種 1 の 16.77 s: **20.6**（破片 1、GC0 0）: Weapons 19.1・ContactSelf 18.9・SweepRun 18.6・RunCut 18.4・KernelBlow 17.4・BlowPatch 9.8・BlowOverlap 4.6・BlowStep 1.0・KernelPrepare 1.0・Bepu 0.7・Control 0.4・KernelPrepareMiss 0.3・DriveFighter 0.3
- 種 1 の 16.80 s: **19.1**（破片 1、GC0 0）: Weapons 17.2・ContactSelf 17.1・SweepRun 16.9・RunCut 16.8・KernelBlow 15.2・BlowPatch 7.6・BlowOverlap 4.2・KernelPrepare 1.6・KernelBlowMiss 1.4・KernelPrepareMiss 1.1・Bepu 0.9・BlowStep 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.3
- 種 1 の 15.63 s: **17.0**（破片 1、GC0 0）: Weapons 15.2・ContactSelf 15.1・SweepRun 14.9・RunCut 14.8・KernelBlow 13.5・BlowPatch 8.8・BlowOverlap 2.6・KernelPrepare 1.2・KernelPrepareMiss 0.9・KernelBlowMiss 0.8・Bepu 0.7・FighterSplit 0.6・BlowStep 0.4・Control 0.4
- 種 3 の 5.28 s: **17.0**（破片 0、GC0 0）: Weapons 15.6・ContactSelf 15.5・SweepRun 15.4・RunCut 15.0・KernelBlow 14.4・BlowPatch 7.1・BlowOverlap 4.2・BlowStep 1.1・KernelPrepare 0.7・Bepu 0.6・Control 0.4・RunMass 0.3
- 種 4 の 9.23 s: **16.9**（破片 0、GC0 0）: Weapons 15.6・ContactSelf 15.5・SweepRun 15.4・RunCut 15.3・KernelBlow 14.6・BlowPatch 5.6・BlowOverlap 5.1・BlowStep 1.8・KernelBlowMiss 1.2・KernelPrepare 0.7・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4・BlowGive 0.4
- 種 1 の 16.37 s: **16.7**（破片 1、GC0 0）: Weapons 14.8・ContactSelf 14.6・SweepRun 14.4・RunCut 14.3・KernelBlow 13.4・BlowPatch 7.8・BlowOverlap 2.7・BlowStep 1.1・Bepu 1.0・KernelPrepare 0.9・Control 0.6・KernelPrepareMiss 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 14.77 s: **15.6**（破片 1、GC0 1）: Weapons 14.0・ContactSelf 13.6・SweepRun 13.4・RunCut 13.2・KernelBlow 12.0・BlowPatch 5.3・BlowOverlap 3.2・BlowStep 1.2・KernelPrepare 1.2・Bepu 0.8・KernelPrepareMiss 0.7・Control 0.5・KernelBlowMiss 0.5・SweepSetup 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 15.65 s: **14.7**（破片 1、GC0 0）: Weapons 13.0・ContactSelf 12.9・SweepRun 12.8・RunCut 12.7・KernelBlow 12.0・BlowPatch 6.7・BlowOverlap 3.1・Bepu 0.8・BlowStep 0.7・KernelPrepare 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.3

