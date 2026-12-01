## perf vfc2（2026-12-01 17:34、GRANDEDESKTOP）

種 1,2,3,4 × 最大 40 秒、9600 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 27.8 s。物理 112・判断 78。
チェックサム（計測あり）: a98365518597b88e dd61ec663f13152f 390c57131fca2773 6cbb3f89dafffc56 / 計測なし: a98365518597b88e dd61ec663f13152f 390c57131fca2773 6cbb3f89dafffc56（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.83 | 2.38 | 6.06 | 8.90 | 23.10 | 0.1% | 455 / 3 |
| 飛んでいる破片の数（描画の粒） | 105 | 46 | 436 | 664 | 714 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.537 | 19.0% | 0.62 | 0.53 | 3.84 |
| 　Perception | 0.070 | 2.5% | 0.09 | 0.09 | 0.76 |
| 　BotRead | 0.068 | 2.4% | 0.08 | 0.05 | 1.71 |
| 　BotPerceive | 0.013 | 0.5% | 0.01 | 0.00 | 0.97 |
| 　BotRead2 | 0.002 | 0.1% | 0.00 | 0.00 | 0.27 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.06 |
| 　DriveFighter | 0.381 | 13.5% | 0.42 | 0.37 | 3.43 |
| 　ApplyControl | 0.359 | 12.7% | 0.39 | 0.33 | 3.34 |
| 　FighterStamina | 0.047 | 1.7% | 0.06 | 0.05 | 1.54 |
| 　FighterStanding | 0.231 | 8.1% | 0.23 | 0.18 | 3.18 |
| 　FighterDown | 0.048 | 1.7% | 0.06 | 0.07 | 0.63 |
| 　ControlTail | 0.017 | 0.6% | 0.02 | 0.01 | 0.78 |
| PreBepu | 0.024 | 0.8% | 0.03 | 0.02 | 0.57 |
| 　Remember | 0.012 | 0.4% | 0.02 | 0.01 | 0.41 |
| Bepu | 0.683 | 24.1% | 0.81 | 0.70 | 3.85 |
| CanvasImpacts | 0.009 | 0.3% | 0.01 | 0.01 | 0.34 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 1.87 |
| Weapons | 1.352 | 47.8% | 9.57 | 13.99 | 21.80 |
| 　MayTouch | 0.036 | 1.3% | 0.04 | 0.03 | 0.20 |
| 　SweepSetup | 0.072 | 2.5% | 0.14 | 0.12 | 1.41 |
| 　SetupRelative | 0.022 | 0.8% | 0.03 | 0.02 | 0.11 |
| 　SetupFar | 0.013 | 0.4% | 0.03 | 0.01 | 0.12 |
| 　SweepRun | 1.206 | 42.6% | 9.19 | 13.52 | 21.48 |
| 　RunCut | 1.192 | 42.1% | 9.06 | 13.35 | 21.11 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.010 | 0.4% | 0.12 | 0.15 | 0.62 |
| 　Snap | 0.036 | 1.3% | 0.16 | 0.16 | 1.12 |
| 　SnapStiffness | 0.005 | 0.2% | 0.03 | 0.06 | 0.98 |
| 　SnapFind | 0.031 | 1.1% | 0.12 | 0.10 | 0.34 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.00 | 1.07 |
| 　Bend | 0.003 | 0.1% | 0.03 | 0.02 | 0.63 |
| 　Cut | 0.008 | 0.3% | 0.05 | 0.05 | 1.42 |
| 　Debris | 0.001 | 0.0% | 0.02 | 0.03 | 0.09 |
| 　WeaponClash | 0.076 | 2.7% | 0.54 | 0.10 | 3.95 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.26 |
| 　ClashPush | 0.016 | 0.6% | 0.01 | 0.01 | 1.10 |
| 　ContactSelf | 0.711 | 25.1% | 7.21 | 12.87 | 21.65 |
| 　ContactOther | 0.381 | 13.4% | 1.45 | 0.72 | 9.63 |
| 　ContactRepass | 0.039 | 1.4% | 0.20 | 0.15 | 3.35 |
| 　ContactClash | 0.047 | 1.7% | 0.52 | 0.08 | 3.91 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.38 |
| Kicks | 0.172 | 6.1% | 0.16 | 0.00 | 6.26 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.90 |
| FighterSplit | 0.024 | 0.8% | 0.19 | 0.23 | 1.20 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.014 | 0.5% | 0.05 | 0.04 | 0.18 |
| 　PostDebris | 0.011 | 0.4% | 0.05 | 0.04 | 0.13 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.658 | 23.3% | 1.73 | 1.09 | 6.22 |
| 　KernelPose | 0.002 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　KernelBlow | 0.527 | 18.6% | 7.30 | 12.25 | 20.33 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.554 | 19.6% | 1.26 | 0.64 | 5.81 |
| 　KernelBlowMiss | 0.091 | 3.2% | 0.68 | 0.61 | 5.01 |
| 　CacheFilled | 0.001 | 0.0% | 0.00 | 0.01 | 0.90 |
| 　CacheDistance | 0.002 | 0.1% | 0.02 | 0.05 | 0.89 |
| 　CacheBeam | 0.001 | 0.1% | 0.03 | 0.05 | 1.00 |
| 　BlowOverlap | 0.040 | 1.4% | 1.58 | 3.17 | 5.96 |
| 　BlowGive | 0.002 | 0.1% | 0.10 | 0.22 | 0.63 |
| 　BlowPatch | 0.116 | 4.1% | 3.29 | 5.87 | 9.71 |
| 　BlowStep | 0.015 | 0.5% | 0.53 | 1.09 | 2.84 |
| 　BlowFinish | 0.027 | 0.9% | 0.05 | 0.03 | 0.48 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.8 / 4.6 | 2.7 / 6.7 | 73% | 0.711 / 12.87 | 93% |
| 相手の体（最初の掃き） | 13.7 / 5.8 | 3.3 / 1.3 | 15% | 0.381 / 0.72 | 5% |
| 掃き直し（2 回目以降） | 0.7 / 1.6 | 0.5 / 0.6 | 6% | 0.039 / 0.15 | 1% |
| 武器どうし | 24.3 / 4.2 | 0.4 / 0.6 | 6% | 0.047 / 0.08 | 1% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 8 / 19、Candidates 10435 / 29102、ScanSamples 89 / 651、ChunksTested 144 / 707、BridgeCells 0 / 0、FilledRebuildCells 304 / 1114、BeamRebuildCells 78 / 2159、DistanceRebuildCells 102 / 1705、ChunksCleared 169 / 883、NearSweepsSelf 3 / 7、NearSweepsOther 3 / 6、NearSweepsRepass 1 / 2、NearSweepsClash 0 / 3、CallsSelf 2 / 4、CallsOther 14 / 8、CallsRepass 1 / 2、CallsClash 24 / 7、SweepSamples 89 / 749、RunSamples 4 / 82

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.75 s: **23.1**（破片 0、GC0 0）: Weapons 21.8・ContactSelf 21.7・SweepRun 21.5・RunCut 21.1・KernelBlow 20.3・BlowPatch 9.7・BlowOverlap 6.0・BlowStep 2.2・KernelPrepare 0.8・Bepu 0.5・KernelBlowMiss 0.5・BlowGive 0.4・Control 0.4・RunMass 0.3
- 種 3 の 5.27 s: **22.0**（破片 0、GC0 0）: Weapons 20.7・ContactSelf 20.6・SweepRun 20.5・RunCut 20.3・KernelBlow 19.5・BlowPatch 8.7・BlowOverlap 5.8・BlowStep 2.8・KernelPrepare 0.8・KernelBlowMiss 0.6・BlowGive 0.6・Bepu 0.6・Control 0.4・KernelPrepareMiss 0.4
- 種 1 の 16.77 s: **20.5**（破片 1、GC0 0）: Weapons 18.9・ContactSelf 18.8・SweepRun 18.5・RunCut 18.3・KernelBlow 17.3・BlowPatch 9.6・BlowOverlap 4.6・BlowStep 1.1・KernelPrepare 1.0・Bepu 0.7・Control 0.5・KernelPrepareMiss 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 16.80 s: **18.8**（破片 1、GC0 0）: Weapons 17.0・ContactSelf 16.9・SweepRun 16.7・RunCut 16.6・KernelBlow 15.0・BlowPatch 7.4・BlowOverlap 4.3・KernelPrepare 1.6・KernelBlowMiss 1.4・KernelPrepareMiss 1.0・BlowStep 0.9・Bepu 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.3
- 種 3 の 5.28 s: **17.1**（破片 0、GC0 0）: Weapons 15.8・ContactSelf 15.7・SweepRun 15.5・RunCut 15.2・KernelBlow 14.5・BlowPatch 7.1・BlowOverlap 4.3・BlowStep 1.2・KernelPrepare 0.7・Bepu 0.6・Control 0.4・RunMass 0.3
- 種 2 の 10.75 s: **15.3**（破片 1、GC0 0）: Weapons 13.3・SweepRun 12.3・RunCut 12.1・KernelBlow 10.2・ContactOther 9.6・BlowPatch 6.4・KernelPrepare 1.9・ContactSelf 1.9・KernelPrepareMiss 1.2・WeaponClash 1.1・BlowOverlap 1.1・Bepu 0.9・ContactClash 0.9・Control 0.8・KernelBlowMiss 0.6・DriveFighter 0.6・ApplyControl 0.5・FighterStanding 0.4・BlowStep 0.4・ContactRepass 0.3
- 種 1 の 8.77 s: **15.3**（破片 0、GC0 0）: Weapons 13.7・ContactSelf 13.5・SweepRun 13.4・RunCut 13.1・KernelBlow 12.4・BlowPatch 6.0・BlowOverlap 3.6・BlowStep 0.9・Bepu 0.7・KernelPrepare 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・KernelBlowMiss 0.3
- 種 1 の 16.60 s: **15.0**（破片 1、GC0 0）: Weapons 12.9・ContactSelf 12.7・SweepRun 12.5・RunCut 12.3・KernelBlow 11.0・BlowPatch 4.6・BlowOverlap 2.6・BlowStep 1.4・KernelPrepare 1.3・Bepu 1.1・KernelPrepareMiss 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.5
- 種 2 の 9.03 s: **15.0**（破片 0、GC0 0）: Weapons 13.8・ContactSelf 13.6・SweepRun 13.5・RunCut 13.4・KernelBlow 12.6・BlowPatch 4.7・BlowOverlap 4.2・BlowStep 2.0・KernelPrepare 0.8・Bepu 0.5・Control 0.5・BlowGive 0.4・KernelBlowMiss 0.4・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 16.37 s: **14.9**（破片 1、GC0 0）: Weapons 13.5・ContactSelf 13.3・SweepRun 13.2・RunCut 13.0・KernelBlow 12.2・BlowPatch 7.3・BlowOverlap 2.3・BlowStep 1.0・KernelPrepare 0.9・Bepu 0.7・Control 0.4・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3

