## perf vfc2（2026-12-01 09:37、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.7 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.95 | 2.78 | 10.19 | 15.58 | 55.06 | 0.7% | 436 / 4 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.656 | 16.6% | 1.98 | 2.19 | 14.52 |
| 　Perception | 0.138 | 3.5% | 0.24 | 0.24 | 1.12 |
| 　BotRead | 0.080 | 2.0% | 1.13 | 1.39 | 13.74 |
| 　BotPerceive | 0.004 | 0.1% | 0.03 | 0.05 | 1.28 |
| 　BotRead2 | 0.005 | 0.1% | 0.11 | 0.22 | 5.21 |
| 　BotChoose | 0.006 | 0.1% | 0.26 | 0.01 | 12.39 |
| 　BotExecute | 0.004 | 0.1% | 0.09 | 0.12 | 2.92 |
| 　DriveFighter | 0.419 | 10.6% | 0.53 | 0.54 | 6.85 |
| 　ApplyControl | 0.397 | 10.1% | 0.47 | 0.43 | 2.36 |
| 　FighterStamina | 0.057 | 1.5% | 0.08 | 0.08 | 1.06 |
| 　FighterStanding | 0.299 | 7.6% | 0.34 | 0.30 | 1.83 |
| 　ControlTail | 0.016 | 0.4% | 0.08 | 0.02 | 2.67 |
| PreBepu | 0.024 | 0.6% | 0.03 | 0.03 | 0.13 |
| 　Remember | 0.011 | 0.3% | 0.01 | 0.01 | 0.06 |
| Bepu | 0.719 | 18.2% | 1.56 | 1.24 | 13.42 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.01 | 0.33 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.02 | 0.42 |
| Weapons | 2.430 | 61.6% | 19.12 | 25.59 | 52.40 |
| 　MayTouch | 0.059 | 1.5% | 0.07 | 0.07 | 0.22 |
| 　SweepSetup | 0.200 | 5.1% | 1.45 | 1.63 | 9.60 |
| 　SetupRelative | 0.096 | 2.4% | 0.84 | 0.76 | 1.90 |
| 　SetupFar | 0.025 | 0.6% | 0.09 | 0.08 | 0.27 |
| 　SweepRun | 1.840 | 46.6% | 16.38 | 22.23 | 50.39 |
| 　RunCut | 1.806 | 45.7% | 16.19 | 21.95 | 50.17 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.025 | 0.6% | 0.16 | 0.25 | 1.23 |
| 　Snap | 0.081 | 2.1% | 0.51 | 0.56 | 4.57 |
| 　SnapStiffness | 0.011 | 0.3% | 0.12 | 0.18 | 4.29 |
| 　SnapFind | 0.068 | 1.7% | 0.37 | 0.34 | 0.89 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.03 | 0.83 |
| 　Bend | 0.009 | 0.2% | 0.06 | 0.08 | 0.82 |
| 　Cut | 0.024 | 0.6% | 0.52 | 0.90 | 17.65 |
| 　Debris | 0.004 | 0.1% | 0.03 | 0.05 | 4.69 |
| 　WeaponClash | 0.171 | 4.3% | 0.86 | 1.25 | 12.44 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.04 | 4.70 |
| 　ClashPush | 0.067 | 1.7% | 0.01 | 0.00 | 1.15 |
| 　ContactSelf | 0.640 | 16.2% | 8.38 | 14.13 | 40.38 |
| 　ContactOther | 1.252 | 31.7% | 7.74 | 7.95 | 14.33 |
| 　ContactRepass | 0.173 | 4.4% | 1.42 | 1.16 | 4.52 |
| 　ContactClash | 0.085 | 2.2% | 0.80 | 1.19 | 11.48 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.21 |
| Kicks | 0.023 | 0.6% | 0.32 | 0.42 | 7.87 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 1.97 |
| FighterSplit | 0.046 | 1.2% | 0.17 | 0.25 | 4.54 |
| After | 0.008 | 0.2% | 0.02 | 0.02 | 0.48 |
| PostStep | 0.022 | 0.6% | 0.03 | 0.03 | 0.68 |
| 　PostDebris | 0.019 | 0.5% | 0.02 | 0.03 | 0.68 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.43 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.766 | 19.4% | 3.14 | 2.91 | 5.93 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.04 | 0.09 |
| 　KernelBlow | 1.029 | 26.1% | 12.99 | 18.97 | 47.00 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 1.07 |
| 　KernelPrepareMiss | 0.610 | 15.5% | 2.46 | 2.19 | 5.25 |
| 　KernelBlowMiss | 0.229 | 5.8% | 2.76 | 3.61 | 12.47 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.1 | 1.9 / 4.2 | 11% | 0.640 / 14.13 | 58% |
| 相手の体（最初の掃き） | 24.5 / 21.1 | 8.4 / 23.7 | 59% | 1.252 / 7.95 | 33% |
| 掃き直し（2 回目以降） | 1.0 / 3.0 | 2.0 / 8.7 | 22% | 0.173 / 1.16 | 5% |
| 武器どうし | 27.3 / 12.6 | 0.7 / 3.2 | 8% | 0.085 / 1.19 | 5% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 43、Candidates 11554 / 40651、ScanSamples 145 / 583、ChunksTested 386 / 1444、BridgeCells 0 / 0、FilledRebuildCells 209 / 6003、BeamRebuildCells 185 / 5869、DistanceRebuildCells 206 / 6989、ChunksCleared 503 / 1730、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 25、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 3、CallsSelf 2 / 3、CallsOther 24 / 22、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **55.1**（破片 0、GC0 1）: Weapons 42.3・SweepRun 39.4・RunCut 39.0・KernelBlow 35.4・ContactSelf 27.6・ContactOther 12.3・Control 11.4・KernelBlowMiss 10.8・BotRead 10.8・KernelPrepare 3.4・KernelPrepareMiss 2.6・SweepSetup 1.9・ContactRepass 1.8・SetupRelative 1.4・Bepu 0.9・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・RunMass 0.4・FighterSplit 0.3
- 種 1 の 8.23 s: **54.3**（破片 0、GC0 0）: Weapons 52.4・SweepRun 50.4・RunCut 50.2・KernelBlow 47.0・ContactSelf 40.4・ContactOther 11.5・KernelBlowMiss 6.1・KernelPrepare 3.1・KernelPrepareMiss 2.2・SweepSetup 1.2・SetupRelative 0.9・Bepu 0.9・Control 0.7・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4
- 種 1 の 8.27 s: **51.9**（破片 0、GC0 0）: Weapons 49.9・SweepRun 47.4・RunCut 47.0・KernelBlow 43.6・ContactSelf 35.8・ContactOther 12.1・KernelBlowMiss 6.8・KernelPrepare 3.3・KernelPrepareMiss 2.5・ContactRepass 1.5・SweepSetup 1.4・SetupRelative 1.1・Bepu 0.9・Control 0.7・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.3・RunMass 0.3
- 種 1 の 8.28 s: **41.0**（破片 0、GC0 0）: Weapons 39.3・SweepRun 36.9・RunCut 36.7・KernelBlow 33.4・ContactSelf 25.9・ContactOther 11.5・KernelBlowMiss 5.9・KernelPrepare 3.3・KernelPrepareMiss 2.3・SweepSetup 1.5・ContactRepass 1.3・SetupRelative 1.2・Bepu 0.8・Control 0.6・Snap 0.4・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.25 s: **40.1**（破片 0、GC0 0）: Weapons 38.1・SweepRun 35.3・RunCut 35.0・KernelBlow 31.6・ContactSelf 22.5・KernelBlowMiss 12.5・ContactOther 12.2・KernelPrepare 3.3・KernelPrepareMiss 2.8・ContactRepass 2.4・SweepSetup 1.5・SetupRelative 1.2・Bepu 1.0・Control 0.7・Cut 0.5・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.3
- 種 1 の 8.20 s: **38.8**（破片 0、GC0 1）: Weapons 37.0・SweepRun 34.3・RunCut 34.0・KernelBlow 31.1・ContactSelf 23.5・ContactOther 12.8・KernelBlowMiss 3.8・KernelPrepare 2.9・KernelPrepareMiss 1.9・SweepSetup 1.2・SetupRelative 0.8・Bepu 0.8・Snap 0.7・Control 0.6・SnapFind 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.22 s: **33.7**（破片 0、GC0 0）: Weapons 31.6・SweepRun 29.1・RunCut 28.8・KernelBlow 25.3・ContactSelf 18.1・ContactOther 11.1・KernelBlowMiss 4.9・KernelPrepare 3.4・KernelPrepareMiss 2.4・ContactRepass 1.6・SweepSetup 1.4・Bepu 1.1・SetupRelative 1.0・Control 0.7・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.4・ContactClash 0.3
- 種 1 の 30.07 s: **31.0**（破片 2、GC0 0）: Weapons 28.2・Cut 17.7・SweepRun 9.5・RunCut 9.0・ContactOther 7.5・KernelBlow 5.6・KernelPrepare 3.4・KernelPrepareMiss 2.9・Control 1.2・ContactSelf 1.1・ContactRepass 0.9・Bepu 0.9・KernelBlowMiss 0.8・WeaponClash 0.8・ContactClash 0.8・BotRead 0.6・FighterSplit 0.6・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3・SweepSetup 0.3
- 種 2 の 11.47 s: **28.7**（破片 0、GC0 1）: Weapons 16.7・WeaponClash 12.4・ContactClash 11.5・SweepSetup 9.6・Kicks 7.9・SweepRun 5.5・RunCut 5.3・KernelPrepare 3.5・Control 3.2・DriveFighter 2.8・KernelPrepareMiss 2.8・ContactOther 2.3・Snap 1.9・KernelBlow 1.8・ContactRepass 1.2・SnapStiffness 0.9・ClashAfter 0.9・SnapSplit 0.8・Bepu 0.7・ContactSelf 0.5・KernelBlowMiss 0.5・ApplyControl 0.5
- 種 2 の 11.48 s: **27.8**（破片 0、GC0 0）: Control 14.2・BotRead 12.9・SweepRun 10.9・Weapons 10.4・RunCut 10.2・ContactOther 5.5・BotRead2 5.2・KernelPrepare 5.1・KernelBlow 5.1・KernelPrepareMiss 3.4・BotExecute 2.9・WeaponClash 2.4・ContactClash 2.3・Kicks 2.2・ContactRepass 1.6・KernelBlowMiss 1.5・BotPerceive 1.3・Bepu 0.8・Perception 0.8・RunMass 0.6・SweepSetup 0.6・ContactSelf 0.5・DriveFighter 0.5・ApplyControl 0.4

