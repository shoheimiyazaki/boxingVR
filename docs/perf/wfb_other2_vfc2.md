## perf vfc2（2026-12-01 17:36、GRANDEDESKTOP）

種 1,2,3,4 × 最大 40 秒、9600 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 34.4 s。物理 112・判断 78。
チェックサム（計測あり）: 6f6a098af48fa902 acb00bfdb2a1e5cb ab3db0c5a9645ad0 617e7700811336d8 / 計測なし: 6f6a098af48fa902 acb00bfdb2a1e5cb ab3db0c5a9645ad0 617e7700811336d8（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.53 | 3.24 | 6.89 | 10.17 | 24.39 | 0.1% | 548 / 2 |
| 飛んでいる破片の数（描画の粒） | 148 | 76 | 647 | 844 | 904 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.493 | 14.0% | 0.50 | 0.50 | 3.67 |
| 　Perception | 0.091 | 2.6% | 0.14 | 0.13 | 2.05 |
| 　BotRead | 0.047 | 1.3% | 0.03 | 0.05 | 0.70 |
| 　BotPerceive | 0.007 | 0.2% | 0.00 | 0.00 | 0.63 |
| 　BotRead2 | 0.000 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　BotChoose | 0.000 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　BotExecute | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　DriveFighter | 0.338 | 9.6% | 0.32 | 0.31 | 3.35 |
| 　ApplyControl | 0.324 | 9.2% | 0.31 | 0.30 | 1.69 |
| 　FighterStamina | 0.045 | 1.3% | 0.05 | 0.05 | 1.44 |
| 　FighterStanding | 0.155 | 4.4% | 0.12 | 0.15 | 0.54 |
| 　FighterDown | 0.092 | 2.6% | 0.10 | 0.08 | 0.42 |
| 　ControlTail | 0.017 | 0.5% | 0.01 | 0.01 | 0.86 |
| PreBepu | 0.023 | 0.6% | 0.02 | 0.02 | 0.41 |
| 　Remember | 0.012 | 0.3% | 0.01 | 0.01 | 0.39 |
| Bepu | 0.721 | 20.5% | 0.74 | 0.68 | 1.68 |
| CanvasImpacts | 0.011 | 0.3% | 0.01 | 0.01 | 0.43 |
| FistHits | 0.004 | 0.1% | 0.00 | 0.00 | 0.21 |
| Weapons | 2.085 | 59.1% | 11.62 | 15.63 | 22.03 |
| 　MayTouch | 0.030 | 0.9% | 0.03 | 0.03 | 0.10 |
| 　SweepSetup | 0.080 | 2.3% | 0.12 | 0.12 | 2.45 |
| 　SetupRelative | 0.025 | 0.7% | 0.03 | 0.03 | 0.18 |
| 　SetupFar | 0.014 | 0.4% | 0.02 | 0.02 | 0.11 |
| 　SweepRun | 1.895 | 53.8% | 11.11 | 15.18 | 21.49 |
| 　RunCut | 1.875 | 53.2% | 10.93 | 14.95 | 21.15 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.015 | 0.4% | 0.17 | 0.21 | 0.54 |
| 　Snap | 0.070 | 2.0% | 0.16 | 0.13 | 1.64 |
| 　SnapStiffness | 0.008 | 0.2% | 0.02 | 0.02 | 0.48 |
| 　SnapFind | 0.061 | 1.7% | 0.14 | 0.12 | 0.37 |
| 　SnapSplit | 0.000 | 0.0% | 0.01 | 0.00 | 1.01 |
| 　Bend | 0.007 | 0.2% | 0.02 | 0.01 | 0.48 |
| 　Cut | 0.011 | 0.3% | 0.08 | 0.08 | 0.67 |
| 　Debris | 0.002 | 0.1% | 0.03 | 0.04 | 0.13 |
| 　WeaponClash | 0.052 | 1.5% | 0.02 | 0.02 | 3.93 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.92 |
| 　ClashPush | 0.009 | 0.3% | 0.00 | 0.00 | 0.75 |
| 　ContactSelf | 1.524 | 43.2% | 10.71 | 13.20 | 21.74 |
| 　ContactOther | 0.340 | 9.7% | 0.67 | 2.22 | 20.89 |
| 　ContactRepass | 0.057 | 1.6% | 0.04 | 0.05 | 1.31 |
| 　ContactClash | 0.034 | 1.0% | 0.01 | 0.01 | 2.99 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.00 | 0.37 |
| Kicks | 0.129 | 3.7% | 0.00 | 0.00 | 4.75 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.68 |
| FighterSplit | 0.028 | 0.8% | 0.21 | 0.23 | 1.32 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.019 | 0.5% | 0.05 | 0.04 | 0.14 |
| 　PostDebris | 0.017 | 0.5% | 0.05 | 0.04 | 0.14 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 0.850 | 24.1% | 1.31 | 1.18 | 5.24 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelBlow | 1.018 | 28.9% | 9.61 | 13.76 | 19.50 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.02 | 0.20 |
| 　KernelPrepareMiss | 0.616 | 17.5% | 0.69 | 0.56 | 4.93 |
| 　KernelBlowMiss | 0.111 | 3.2% | 0.30 | 0.32 | 2.77 |
| 　CacheFilled | 0.001 | 0.0% | 0.01 | 0.00 | 1.32 |
| 　CacheDistance | 0.002 | 0.1% | 0.02 | 0.03 | 0.70 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.01 | 0.50 |
| 　BlowOverlap | 0.064 | 1.8% | 2.05 | 3.36 | 5.79 |
| 　BlowGive | 0.003 | 0.1% | 0.12 | 0.21 | 0.62 |
| 　BlowPatch | 0.218 | 6.2% | 4.84 | 7.15 | 11.52 |
| 　BlowStep | 0.022 | 0.6% | 0.65 | 1.15 | 2.82 |
| 　BlowFinish | 0.068 | 1.9% | 0.07 | 0.04 | 0.70 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.1 / 5.5 | 4.6 / 7.7 | 74% | 1.524 / 13.20 | 85% |
| 相手の体（最初の掃き） | 9.7 / 5.0 | 3.0 / 2.1 | 21% | 0.340 / 2.22 | 14% |
| 掃き直し（2 回目以降） | 1.1 / 1.5 | 0.8 / 0.5 | 5% | 0.057 / 0.05 | 0% |
| 武器どうし | 12.4 / 2.5 | 0.2 / 0.0 | 0% | 0.034 / 0.01 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 9 / 12、Candidates 15870 / 24626、ScanSamples 83 / 266、ChunksTested 198 / 634、BridgeCells 0 / 0、FilledRebuildCells 157 / 2483、BeamRebuildCells 72 / 804、DistanceRebuildCells 151 / 884、ChunksCleared 301 / 593、NearSweepsSelf 5 / 9、NearSweepsOther 3 / 2、NearSweepsRepass 1 / 1、NearSweepsClash 0 / 0、CallsSelf 3 / 6、CallsOther 10 / 5、CallsRepass 1 / 2、CallsClash 12 / 3、SweepSamples 96 / 437、RunSamples 6 / 99

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 3 の 26.38 s: **24.4**（破片 1、GC0 1）: Weapons 22.0・ContactSelf 21.7・SweepRun 21.5・RunCut 21.1・KernelBlow 19.0・BlowPatch 8.8・BlowOverlap 5.4・KernelPrepare 2.1・KernelPrepareMiss 1.4・Bepu 1.0・BlowStep 0.8・FighterSplit 0.7・KernelBlowMiss 0.7・Control 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 3 の 21.43 s: **23.0**（破片 0、GC0 0）: Weapons 21.7・SweepRun 21.1・ContactOther 20.9・RunCut 20.8・KernelBlow 19.4・BlowPatch 11.5・BlowOverlap 4.4・BlowStep 2.1・KernelPrepare 1.3・KernelPrepareMiss 0.9・Control 0.7・Bepu 0.6・ContactRepass 0.5・Perception 0.3・DriveFighter 0.3・BlowGive 0.3・ApplyControl 0.3
- 種 3 の 5.27 s: **22.0**（破片 0、GC0 0）: Weapons 20.7・ContactSelf 20.6・SweepRun 20.5・RunCut 20.3・KernelBlow 19.5・BlowPatch 8.7・BlowOverlap 5.8・BlowStep 2.8・KernelPrepare 0.8・KernelBlowMiss 0.6・BlowGive 0.6・Bepu 0.5・Control 0.4・KernelPrepareMiss 0.4
- 種 4 の 19.22 s: **20.6**（破片 0、GC0 0）: Weapons 19.0・ContactSelf 18.7・SweepRun 18.1・RunCut 17.8・KernelBlow 16.8・BlowPatch 9.2・BlowOverlap 3.8・KernelPrepare 1.0・BlowStep 0.9・Bepu 0.8・Control 0.5・SweepSetup 0.5・CacheDistance 0.5・KernelPrepareMiss 0.4
- 種 1 の 10.42 s: **19.9**（破片 0、GC0 1）: Weapons 18.1・ContactOther 17.2・SweepRun 17.1・RunCut 16.8・KernelBlow 15.2・BlowPatch 10.0・BlowOverlap 2.6・KernelPrepare 1.6・BlowStep 1.3・Control 1.1・KernelPrepareMiss 0.6・Bepu 0.6・BotRead 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3・RunMass 0.3
- 種 4 の 9.27 s: **19.2**（破片 0、GC0 0）: Weapons 17.9・ContactSelf 17.7・SweepRun 17.6・RunCut 17.4・KernelBlow 16.6・BlowPatch 9.0・BlowOverlap 4.6・BlowStep 1.4・KernelPrepare 0.7・Bepu 0.6・KernelBlowMiss 0.6・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 14.18 s: **17.9**（破片 0、GC0 0）: Weapons 16.4・ContactSelf 16.3・SweepRun 16.0・RunCut 15.8・KernelBlow 14.5・BlowPatch 7.0・BlowOverlap 3.1・BlowStep 1.9・KernelPrepare 1.3・Bepu 0.7・KernelPrepareMiss 0.5・Control 0.5・BlowGive 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 4 の 9.28 s: **17.3**（破片 0、GC0 1）: Weapons 16.1・ContactSelf 15.7・SweepRun 15.4・RunCut 15.2・KernelBlow 14.4・BlowPatch 8.2・BlowOverlap 4.0・KernelPrepare 0.9・BlowStep 0.8・KernelPrepareMiss 0.5・Bepu 0.5・Control 0.4・KernelBlowMiss 0.4
- 種 4 の 13.17 s: **17.3**（破片 0、GC0 0）: Weapons 15.5・ContactSelf 15.3・SweepRun 15.0・RunCut 14.8・KernelBlow 13.6・BlowPatch 8.9・BlowOverlap 2.0・KernelPrepare 1.1・Bepu 0.9・Control 0.6・BlowStep 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 3 の 5.28 s: **17.0**（破片 0、GC0 0）: Weapons 15.7・ContactSelf 15.6・SweepRun 15.5・RunCut 15.1・KernelBlow 14.5・BlowPatch 7.0・BlowOverlap 4.3・BlowStep 1.1・KernelPrepare 0.7・Bepu 0.6・Control 0.5・RunMass 0.3・DriveFighter 0.3

