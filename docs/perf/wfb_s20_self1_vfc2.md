## perf vfc2（2026-12-01 18:24、GRANDEDESKTOP）

種 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20 × 最大 30 秒、35480 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 109.7 s。物理 113・判断 78。
チェックサム（計測あり）: e0fe65a714d68025 a3f7e937f9a40788 fd2e88bf4a915229 f2fd63c02a112d51 e4d042022c2e675 95ef75eb0e8ddf8e af307731a064747d 35dd0a7d46b4269c d9a25fe9bdc54d81 dacff6eae5e611ad 27513cb197ecf751 3d2d1e21072494cd 8aa3b04a4cde9a37 68c76b6084779d52 4c0ffc02fd65c0e8 ac4fa979a5626218 152e19f6b7adcf0e d461ad1be46c8a99 ae91e4d4f78242db bcc5ed2c80a301f9
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.01 | 2.36 | 6.55 | 10.36 | 36.75 | 0.2% | 2109 / 8 |
| 飛んでいる破片の数（描画の粒） | 154 | 129 | 434 | 664 | 842 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.460 | 15.3% | 0.64 | 0.59 | 8.99 |
| 　Perception | 0.090 | 3.0% | 0.13 | 0.11 | 1.66 |
| 　BotRead | 0.051 | 1.7% | 0.09 | 0.06 | 8.40 |
| 　BotPerceive | 0.001 | 0.0% | 0.00 | 0.00 | 0.82 |
| 　BotRead2 | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　BotChoose | 0.000 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　BotExecute | 0.000 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　DriveFighter | 0.305 | 10.1% | 0.40 | 0.41 | 7.10 |
| 　ApplyControl | 0.296 | 9.8% | 0.37 | 0.32 | 7.09 |
| 　FighterStamina | 0.046 | 1.5% | 0.05 | 0.05 | 1.75 |
| 　FighterStanding | 0.201 | 6.7% | 0.23 | 0.22 | 7.00 |
| 　FighterDown | 0.018 | 0.6% | 0.04 | 0.01 | 0.36 |
| 　ControlTail | 0.012 | 0.4% | 0.02 | 0.01 | 3.16 |
| PreBepu | 0.022 | 0.7% | 0.03 | 0.02 | 1.45 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 1.43 |
| Bepu | 0.624 | 20.8% | 0.80 | 0.69 | 8.79 |
| CanvasImpacts | 0.008 | 0.3% | 0.01 | 0.01 | 5.81 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.26 |
| Weapons | 1.785 | 59.4% | 12.64 | 26.21 | 35.25 |
| 　MayTouch | 0.028 | 0.9% | 0.04 | 0.03 | 0.21 |
| 　SweepSetup | 0.087 | 2.9% | 0.20 | 0.16 | 5.54 |
| 　SetupRelative | 0.027 | 0.9% | 0.05 | 0.04 | 0.36 |
| 　SetupFar | 0.015 | 0.5% | 0.04 | 0.02 | 2.66 |
| 　SweepRun | 1.550 | 51.5% | 12.34 | 25.70 | 34.65 |
| 　RunCut | 1.527 | 50.8% | 12.20 | 25.50 | 34.34 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.018 | 0.6% | 0.13 | 0.17 | 0.65 |
| 　Snap | 0.050 | 1.7% | 0.16 | 0.12 | 3.92 |
| 　SnapStiffness | 0.007 | 0.2% | 0.04 | 0.03 | 3.71 |
| 　SnapFind | 0.042 | 1.4% | 0.11 | 0.09 | 1.15 |
| 　SnapSplit | 0.001 | 0.0% | 0.01 | 0.00 | 0.93 |
| 　Bend | 0.006 | 0.2% | 0.02 | 0.01 | 1.16 |
| 　Cut | 0.011 | 0.4% | 0.06 | 0.06 | 1.56 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.03 | 1.34 |
| 　WeaponClash | 0.092 | 3.1% | 0.46 | 0.47 | 9.20 |
| 　ClashAfter | 0.000 | 0.0% | 0.01 | 0.00 | 1.18 |
| 　ClashPush | 0.017 | 0.6% | 0.02 | 0.01 | 0.82 |
| 　ContactSelf | 0.855 | 28.4% | 9.49 | 23.79 | 32.94 |
| 　ContactOther | 0.649 | 21.6% | 2.14 | 1.51 | 18.07 |
| 　ContactRepass | 0.104 | 3.5% | 0.36 | 0.29 | 3.62 |
| 　ContactClash | 0.067 | 2.2% | 0.43 | 0.44 | 8.79 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.02 | 0.53 |
| Kicks | 0.044 | 1.5% | 0.37 | 0.00 | 7.23 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.56 |
| FighterSplit | 0.030 | 1.0% | 0.16 | 0.22 | 5.19 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.018 | 0.6% | 0.02 | 0.02 | 0.41 |
| 　PostDebris | 0.016 | 0.5% | 0.02 | 0.02 | 0.40 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.19 |
| 　KernelPrepare | 0.696 | 23.2% | 1.75 | 1.07 | 6.57 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.09 |
| 　KernelBlow | 0.822 | 27.4% | 10.42 | 24.40 | 33.44 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.03 | 0.29 |
| 　KernelPrepareMiss | 0.552 | 18.4% | 1.27 | 0.66 | 5.85 |
| 　KernelBlowMiss | 0.162 | 5.4% | 0.82 | 0.87 | 7.43 |
| 　CacheFilled | 0.001 | 0.0% | 0.01 | 0.01 | 0.88 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.02 | 0.86 |
| 　CacheBeam | 0.002 | 0.1% | 0.02 | 0.02 | 1.13 |
| 　BlowOverlap | 0.085 | 2.8% | 2.81 | 7.40 | 10.61 |
| 　BlowGive | 0.004 | 0.1% | 0.12 | 0.31 | 0.95 |
| 　BlowPatch | 0.205 | 6.8% | 4.92 | 13.04 | 19.56 |
| 　BlowStep | 0.026 | 0.9% | 0.67 | 1.61 | 3.92 |
| 　BlowFinish | 0.030 | 1.0% | 0.04 | 0.02 | 0.75 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.5 / 3.9 | 3.2 / 5.0 | 34% | 0.855 / 23.79 | 91% |
| 相手の体（最初の掃き） | 10.3 / 9.8 | 4.5 / 6.9 | 47% | 0.649 / 1.51 | 6% |
| 掃き直し（2 回目以降） | 1.0 / 1.5 | 1.4 / 2.2 | 15% | 0.104 / 0.29 | 1% |
| 武器どうし | 10.5 / 6.9 | 0.5 / 0.6 | 4% | 0.067 / 0.44 | 2% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 23、Candidates 11261 / 27588、ScanSamples 155 / 687、ChunksTested 306 / 1432、BridgeCells 0 / 0、FilledRebuildCells 282 / 4379、BeamRebuildCells 136 / 1389、DistanceRebuildCells 184 / 1510、ChunksCleared 468 / 1515、NearSweepsSelf 3 / 5、NearSweepsOther 5 / 10、NearSweepsRepass 1 / 4、NearSweepsClash 1 / 2、CallsSelf 2 / 4、CallsOther 10 / 12、CallsRepass 1 / 2、CallsClash 11 / 10、SweepSamples 165 / 894、RunSamples 9 / 130

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 7 の 17.37 s: **36.8**（破片 0、GC0 0）: Weapons 35.2・SweepRun 34.6・RunCut 34.3・KernelBlow 33.4・ContactSelf 32.9・BlowPatch 18.4・BlowOverlap 10.6・BlowStep 2.4・ContactOther 2.0・KernelPrepare 0.9・Bepu 0.6・Control 0.5・KernelBlowMiss 0.5・BlowGive 0.4・KernelPrepareMiss 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 3 の 5.57 s: **34.4**（破片 0、GC0 0）: Weapons 33.3・SweepRun 33.0・ContactSelf 32.9・RunCut 32.8・KernelBlow 32.2・BlowPatch 19.6・BlowOverlap 10.5・BlowStep 1.1・KernelPrepare 0.6・Bepu 0.5・Control 0.4・KernelPrepareMiss 0.3
- 種 8 の 18.35 s: **34.0**（破片 0、GC0 0）: Weapons 32.0・SweepRun 31.3・RunCut 31.1・ContactSelf 29.4・KernelBlow 29.2・BlowPatch 13.3・BlowOverlap 10.3・BlowStep 2.2・KernelPrepare 1.9・ContactOther 1.7・KernelPrepareMiss 1.2・Bepu 1.0・KernelBlowMiss 0.7・Control 0.6・ContactRepass 0.6・BlowGive 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 14 の 6.83 s: **32.3**（破片 0、GC0 0）: Weapons 31.0・ContactSelf 30.8・SweepRun 30.7・RunCut 30.5・KernelBlow 29.9・BlowPatch 16.2・BlowOverlap 8.9・BlowStep 3.3・BlowGive 0.7・Bepu 0.6・KernelPrepare 0.6・Control 0.4
- 種 4 の 27.18 s: **32.2**（破片 1、GC0 1）: Weapons 27.9・SweepRun 25.9・RunCut 25.8・KernelBlow 24.2・ContactOther 15.0・BlowPatch 12.1・WeaponClash 9.2・ContactClash 8.8・KernelBlowMiss 4.5・BlowOverlap 4.0・ContactRepass 3.1・Control 2.6・DriveFighter 2.4・KernelPrepare 1.6・Bepu 1.0・KernelPrepareMiss 0.8・BlowStep 0.6・SweepSetup 0.6・Disconnect 0.5・ApplyControl 0.5・Snap 0.4・FighterStanding 0.3・CacheFilled 0.3
- 種 18 の 17.70 s: **30.8**（破片 0、GC0 0）: Weapons 29.5・SweepRun 29.1・RunCut 29.0・ContactSelf 28.9・KernelBlow 28.3・BlowPatch 14.3・BlowOverlap 9.1・BlowStep 1.6・Bepu 0.7・KernelPrepare 0.6・KernelBlowMiss 0.5・Control 0.4・ContactOther 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 8 の 18.38 s: **30.0**（破片 0、GC0 0）: Weapons 28.5・SweepRun 27.9・RunCut 27.7・ContactSelf 26.2・KernelBlow 26.0・BlowPatch 13.9・BlowOverlap 9.1・ContactOther 1.7・KernelPrepare 1.7・KernelPrepareMiss 1.1・Bepu 0.7・BlowStep 0.7・Control 0.5・KernelBlowMiss 0.3・DriveFighter 0.3・ContactRepass 0.3・ApplyControl 0.3
- 種 4 の 24.25 s: **29.6**（破片 1、GC0 0）: Weapons 27.7・SweepRun 26.8・RunCut 26.7・ContactSelf 26.3・KernelBlow 25.7・BlowPatch 17.3・BlowOverlap 4.4・BlowStep 1.4・ContactOther 1.0・KernelPrepare 0.9・Bepu 0.8・Control 0.8・KernelBlowMiss 0.6・SweepSetup 0.5・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.4・CacheDistance 0.3
- 種 8 の 18.32 s: **28.9**（破片 0、GC0 0）: Weapons 27.4・SweepRun 26.5・RunCut 26.3・KernelBlow 24.9・ContactSelf 24.6・BlowPatch 15.0・BlowOverlap 6.9・ContactOther 2.0・KernelPrepare 1.4・KernelPrepareMiss 0.9・BlowStep 0.7・Bepu 0.7・Control 0.6・ContactRepass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 4 の 24.23 s: **28.6**（破片 1、GC0 0）: Weapons 26.8・SweepRun 26.4・RunCut 26.2・ContactSelf 25.9・KernelBlow 25.2・BlowPatch 14.7・BlowOverlap 5.2・BlowStep 2.3・KernelBlowMiss 1.2・KernelPrepare 1.0・Control 0.8・ContactOther 0.7・Bepu 0.7・KernelPrepareMiss 0.6・BlowGive 0.5・BotRead 0.4・DriveFighter 0.3・ApplyControl 0.3

