## perf vfc2（2026-12-01 08:49、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.6 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.00 | 2.67 | 9.27 | 14.62 | 84.25 | 0.7% | 425 / 7 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.532 | 13.3% | 4.05 | 6.22 | 49.99 |
| 　Perception | 0.095 | 2.4% | 0.12 | 0.12 | 0.66 |
| 　BotRead | 0.077 | 1.9% | 1.72 | 2.71 | 34.66 |
| 　BotPerceive | 0.003 | 0.1% | 0.04 | 0.08 | 1.98 |
| 　BotRead2 | 0.006 | 0.1% | 0.29 | 0.58 | 13.85 |
| 　BotChoose | 0.008 | 0.2% | 0.43 | 0.85 | 19.56 |
| 　BotExecute | 0.003 | 0.1% | 0.18 | 0.36 | 6.66 |
| 　DriveFighter | 0.342 | 8.6% | 1.96 | 3.13 | 20.67 |
| 　ApplyControl | 0.326 | 8.2% | 1.44 | 2.47 | 20.66 |
| 　FighterStamina | 0.053 | 1.3% | 0.06 | 0.06 | 0.82 |
| 　FighterStanding | 0.235 | 5.9% | 0.91 | 1.52 | 18.21 |
| 　ControlTail | 0.017 | 0.4% | 0.25 | 0.26 | 5.78 |
| PreBepu | 0.022 | 0.5% | 0.03 | 0.03 | 0.22 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.01 | 0.16 |
| Bepu | 0.695 | 17.4% | 7.03 | 11.77 | 63.04 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.01 | 0.63 |
| FistHits | 0.003 | 0.1% | 0.10 | 0.20 | 4.76 |
| Weapons | 2.610 | 65.3% | 13.01 | 13.93 | 45.66 |
| 　MayTouch | 0.047 | 1.2% | 0.06 | 0.06 | 0.30 |
| 　SweepSetup | 0.443 | 11.1% | 1.24 | 1.36 | 18.72 |
| 　SetupRelative | 0.350 | 8.7% | 0.59 | 0.52 | 1.93 |
| 　SetupFar | 0.020 | 0.5% | 0.04 | 0.04 | 0.23 |
| 　SweepRun | 1.851 | 46.3% | 9.75 | 10.23 | 37.09 |
| 　RunCut | 1.812 | 45.3% | 9.62 | 10.10 | 36.73 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.032 | 0.8% | 0.10 | 0.11 | 0.76 |
| 　Snap | 0.091 | 2.3% | 0.37 | 0.27 | 5.40 |
| 　SnapStiffness | 0.010 | 0.3% | 0.08 | 0.05 | 1.49 |
| 　SnapFind | 0.078 | 2.0% | 0.16 | 0.16 | 0.74 |
| 　SnapSplit | 0.001 | 0.0% | 0.13 | 0.06 | 4.73 |
| 　Bend | 0.007 | 0.2% | 0.02 | 0.02 | 0.70 |
| 　Cut | 0.027 | 0.7% | 1.11 | 1.73 | 40.46 |
| 　Debris | 0.007 | 0.2% | 0.21 | 0.02 | 9.44 |
| 　WeaponClash | 0.237 | 5.9% | 1.51 | 1.32 | 23.55 |
| 　ClashAfter | 0.004 | 0.1% | 0.29 | 0.09 | 9.45 |
| 　ClashPush | 0.052 | 1.3% | 0.08 | 0.08 | 1.62 |
| 　ContactSelf | 0.661 | 16.5% | 6.88 | 7.48 | 37.29 |
| 　ContactOther | 1.363 | 34.1% | 2.87 | 2.68 | 10.34 |
| 　ContactRepass | 0.204 | 5.1% | 0.48 | 0.51 | 3.34 |
| 　ContactClash | 0.169 | 4.2% | 1.12 | 1.14 | 21.44 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.02 | 0.42 |
| Kicks | 0.040 | 1.0% | 0.66 | 1.23 | 20.82 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.056 | 1.4% | 0.82 | 1.50 | 13.37 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.57 |
| PostStep | 0.020 | 0.5% | 0.02 | 0.02 | 0.71 |
| 　PostDebris | 0.018 | 0.4% | 0.02 | 0.02 | 0.70 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.71 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.837 | 20.9% | 1.87 | 1.63 | 5.36 |
| 　KernelPose | 0.004 | 0.1% | 0.01 | 0.01 | 0.07 |
| 　KernelBlow | 0.965 | 24.1% | 7.73 | 8.44 | 36.08 |
| 　FinishReplay | 0.002 | 0.0% | 0.01 | 0.01 | 0.25 |
| 　KernelPrepareMiss | 0.662 | 16.6% | 1.47 | 1.25 | 4.48 |
| 　KernelBlowMiss | 0.181 | 4.5% | 0.62 | 0.52 | 6.66 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 2.6 | 2.1 / 2.3 | 9% | 0.661 / 7.48 | 63% |
| 相手の体（最初の掃き） | 16.8 / 21.5 | 9.0 / 17.1 | 63% | 1.363 / 2.68 | 23% |
| 掃き直し（2 回目以降） | 1.1 / 1.9 | 2.3 / 5.0 | 19% | 0.204 / 0.51 | 4% |
| 武器どうし | 15.6 / 22.7 | 1.1 / 2.5 | 9% | 0.169 / 1.14 | 10% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 33、Candidates 12855 / 28854、ScanSamples 171 / 599、ChunksTested 403 / 1227、BridgeCells 0 / 0、FilledRebuildCells 584 / 9827、BeamRebuildCells 198 / 8527、DistanceRebuildCells 254 / 12211、ChunksCleared 478 / 1284、NearSweepsSelf 2 / 3、NearSweepsOther 9 / 20、NearSweepsRepass 2 / 5、NearSweepsClash 1 / 4、CallsSelf 2 / 3、CallsOther 17 / 19、CallsRepass 1 / 2、CallsClash 16 / 18

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 30.15 s: **84.3**（破片 0、GC0 1）: Control 50.0・BotRead 34.7・Weapons 32.9・WeaponClash 23.6・ContactClash 21.4・SweepSetup 18.7・DriveFighter 15.1・BotRead2 13.9・SweepRun 9.0・RunCut 8.9・BotExecute 6.7・ContactOther 6.4・KernelBlow 5.3・KernelPrepare 3.6・ContactRepass 2.6・Snap 2.6・KernelPrepareMiss 2.4・KernelBlowMiss 2.2・ClashAfter 2.1・BotPerceive 2.0・SetupRelative 1.7・SnapSplit 1.5・BotChoose 0.9・Bepu 0.8・SnapStiffness 0.7・ApplyControl 0.4・Disconnect 0.4・SnapFind 0.4
- 種 1 の 6.92 s: **72.0**（破片 0、GC0 1）: Bepu 63.0・FistHits 4.8・Weapons 3.4・ContactOther 2.7・SweepRun 2.2・RunCut 2.1・KernelPrepare 1.7・KernelPrepareMiss 1.5・SweepSetup 0.8・SetupRelative 0.7・Control 0.5・KernelBlow 0.4・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 2 の 12.27 s: **58.9**（破片 2、GC0 0）: Weapons 45.7・Cut 40.5・FighterSplit 7.8・Control 4.4・DriveFighter 4.2・ContactOther 4.2・SweepRun 3.5・RunCut 3.4・ApplyControl 3.1・FighterStanding 3.0・KernelBlow 2.0・KernelPrepare 1.3・SweepSetup 1.1・Bepu 0.9・KernelPrepareMiss 0.9・SetupRelative 0.8・WeaponClash 0.5・ContactClash 0.5・ContactRepass 0.3
- 種 2 の 28.45 s: **51.4**（破片 2、GC0 0）: Bepu 29.3・Control 18.6・DriveFighter 18.3・ApplyControl 18.3・FighterStanding 18.2・Weapons 3.4・SweepRun 2.4・RunCut 2.4・ContactOther 2.4・KernelPrepare 1.3・KernelBlow 1.0・KernelPrepareMiss 1.0・ContactRepass 0.7・SweepSetup 0.6・SetupRelative 0.5
- 種 1 の 6.97 s: **44.3**（破片 0、GC0 0）: Bepu 39.6・Weapons 4.0・ContactOther 3.4・SweepRun 2.7・RunCut 2.7・KernelPrepare 1.8・KernelPrepareMiss 1.5・KernelBlow 0.9・SweepSetup 0.8・SetupRelative 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 10.13 s: **39.4**（破片 0、GC0 1）: Weapons 38.2・ContactSelf 37.3・SweepRun 37.1・RunCut 36.7・KernelBlow 36.1・KernelPrepare 0.6・KernelBlowMiss 0.5・Bepu 0.5・Control 0.5・RunMass 0.3
- 種 1 の 27.92 s: **37.9**（破片 0、GC0 0）: Control 23.5・DriveFighter 9.8・ApplyControl 9.8・FighterStanding 9.7・Kicks 8.0・BotRead 7.8・ControlTail 5.8・Weapons 5.5・SweepRun 4.6・RunCut 4.6・ContactOther 3.9・KernelPrepare 2.8・KernelPrepareMiss 2.2・KernelBlow 1.8・ContactRepass 1.4・SweepSetup 0.9・Bepu 0.8・SetupRelative 0.6
- 種 2 の 17.10 s: **37.4**（破片 2、GC0 0）: Control 20.8・DriveFighter 20.7・ApplyControl 20.7・Weapons 9.9・SweepRun 8.0・RunCut 7.9・Bepu 6.4・KernelBlow 5.3・ContactOther 4.2・ContactSelf 3.8・KernelPrepare 2.5・KernelPrepareMiss 1.9・ContactRepass 1.1・SweepSetup 1.1・SetupRelative 0.9・WeaponClash 0.6・ContactClash 0.6・KernelBlowMiss 0.5・Snap 0.5・SnapFind 0.4
- 種 1 の 38.42 s: **35.1**（破片 1、GC0 0）: FighterSplit 13.4・Bepu 13.3・Weapons 7.6・ContactOther 6.3・SweepRun 5.9・RunCut 5.6・KernelBlow 4.7・KernelPrepare 0.8・Control 0.7・SweepSetup 0.7・SetupRelative 0.6・DriveFighter 0.5・ApplyControl 0.5・KernelPrepareMiss 0.5・WeaponClash 0.5・FighterStanding 0.4・ClashPush 0.3・ContactRepass 0.3
- 種 1 の 6.93 s: **33.8**（破片 0、GC0 0）: Bepu 28.6・Weapons 4.5・ContactOther 3.3・SweepRun 3.2・RunCut 3.1・KernelPrepare 2.1・KernelPrepareMiss 1.9・SweepSetup 0.9・KernelBlow 0.9・ContactRepass 0.8・SetupRelative 0.8・Control 0.5・DriveFighter 0.3・ApplyControl 0.3

