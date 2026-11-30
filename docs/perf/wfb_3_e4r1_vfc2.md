## perf vfc2（2026-12-01 01:20、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 20.9 s。物理 110・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.21 | 2.90 | 11.48 | 20.22 | 60.44 | 1.8% | 437 / 2 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.689 | 16.4% | 3.05 | 3.09 | 18.67 |
| 　Perception | 0.136 | 3.2% | 0.40 | 0.35 | 2.20 |
| 　BotRead | 0.100 | 2.4% | 1.27 | 1.65 | 17.53 |
| 　BotPerceive | 0.004 | 0.1% | 0.03 | 0.06 | 1.54 |
| 　BotRead2 | 0.006 | 0.1% | 0.12 | 0.24 | 5.73 |
| 　BotChoose | 0.006 | 0.2% | 0.34 | 0.01 | 16.07 |
| 　BotExecute | 0.005 | 0.1% | 0.10 | 0.14 | 3.30 |
| 　DriveFighter | 0.433 | 10.3% | 1.31 | 1.02 | 12.51 |
| 　ApplyControl | 0.409 | 9.7% | 0.98 | 0.87 | 2.59 |
| 　FighterStamina | 0.061 | 1.5% | 0.17 | 0.16 | 1.51 |
| 　FighterStanding | 0.308 | 7.3% | 0.65 | 0.57 | 1.89 |
| 　ControlTail | 0.017 | 0.4% | 0.06 | 0.05 | 3.47 |
| PreBepu | 0.023 | 0.5% | 0.07 | 0.06 | 0.37 |
| 　Remember | 0.010 | 0.2% | 0.03 | 0.03 | 0.23 |
| Bepu | 0.739 | 17.5% | 1.68 | 1.44 | 16.70 |
| CanvasImpacts | 0.010 | 0.2% | 0.05 | 0.06 | 0.73 |
| FistHits | 0.004 | 0.1% | 0.03 | 0.03 | 0.54 |
| Weapons | 2.634 | 62.6% | 23.81 | 30.84 | 55.83 |
| 　MayTouch | 0.060 | 1.4% | 0.10 | 0.09 | 0.33 |
| 　SweepSetup | 0.156 | 3.7% | 1.20 | 1.26 | 12.02 |
| 　SetupRelative | 0.042 | 1.0% | 0.14 | 0.14 | 0.54 |
| 　SetupFar | 0.027 | 0.6% | 0.17 | 0.17 | 0.53 |
| 　SweepRun | 2.062 | 49.0% | 20.30 | 27.41 | 54.31 |
| 　RunCut | 2.022 | 48.0% | 20.01 | 27.02 | 54.06 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.028 | 0.7% | 0.14 | 0.18 | 1.99 |
| 　Snap | 0.091 | 2.2% | 0.85 | 0.63 | 8.86 |
| 　SnapStiffness | 0.015 | 0.4% | 0.39 | 0.14 | 8.55 |
| 　SnapFind | 0.074 | 1.8% | 0.42 | 0.42 | 1.26 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 0.95 |
| 　Bend | 0.010 | 0.2% | 0.05 | 0.06 | 1.13 |
| 　Cut | 0.029 | 0.7% | 0.68 | 0.93 | 17.42 |
| 　Debris | 0.005 | 0.1% | 0.03 | 0.04 | 4.88 |
| 　WeaponClash | 0.173 | 4.1% | 0.96 | 0.98 | 15.61 |
| 　ClashAfter | 0.002 | 0.0% | 0.02 | 0.04 | 4.89 |
| 　ClashPush | 0.067 | 1.6% | 0.05 | 0.01 | 1.73 |
| 　ContactSelf | 0.727 | 17.3% | 9.01 | 15.46 | 43.03 |
| 　ContactOther | 1.347 | 32.0% | 10.74 | 11.00 | 37.89 |
| 　ContactRepass | 0.181 | 4.3% | 1.95 | 2.05 | 8.89 |
| 　ContactClash | 0.085 | 2.0% | 0.83 | 0.88 | 14.65 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.25 |
| Kicks | 0.024 | 0.6% | 0.26 | 0.46 | 8.55 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 1.64 |
| FighterSplit | 0.049 | 1.2% | 0.36 | 0.20 | 9.25 |
| After | 0.006 | 0.1% | 0.03 | 0.03 | 0.55 |
| PostStep | 0.024 | 0.6% | 0.04 | 0.04 | 0.67 |
| 　PostDebris | 0.020 | 0.5% | 0.03 | 0.03 | 0.66 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.51 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.819 | 19.4% | 4.88 | 4.94 | 12.50 |
| 　KernelPose | 0.005 | 0.1% | 0.06 | 0.07 | 0.41 |
| 　KernelBlow | 1.191 | 28.3% | 14.97 | 21.90 | 50.42 |
| 　FinishReplay | 0.004 | 0.1% | 0.09 | 0.15 | 2.70 |
| 　KernelPrepareMiss | 0.653 | 15.5% | 4.02 | 4.01 | 11.72 |
| 　KernelBlowMiss | 0.282 | 6.7% | 2.77 | 4.14 | 13.76 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.0 / 3.0 | 1.9 / 3.2 | 8% | 0.727 / 15.46 | 53% |
| 相手の体（最初の掃き） | 24.5 / 21.1 | 8.4 / 26.4 | 63% | 1.347 / 11.00 | 37% |
| 掃き直し（2 回目以降） | 1.0 / 2.9 | 2.0 / 9.7 | 23% | 0.181 / 2.05 | 7% |
| 武器どうし | 27.3 / 12.5 | 0.7 / 2.3 | 6% | 0.085 / 0.88 | 3% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 42、Candidates 11554 / 36252、ScanSamples 145 / 442、ChunksTested 386 / 950、BridgeCells 0 / 0、FilledRebuildCells 209 / 5895、BeamRebuildCells 185 / 9252、DistanceRebuildCells 206 / 7216、ChunksCleared 503 / 1525、NearSweepsSelf 2 / 3、NearSweepsOther 8 / 26、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 24 / 22、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **60.4**（破片 0、GC0 0）: Weapons 45.3・SweepRun 43.4・RunCut 43.0・KernelBlow 39.1・ContactSelf 30.4・Control 13.4・BotRead 12.5・ContactOther 12.4・KernelBlowMiss 11.9・KernelPrepare 3.8・KernelPrepareMiss 3.0・ContactRepass 1.7・Bepu 1.1・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・SweepSetup 0.5・FighterSplit 0.4・SnapFind 0.4・FighterStanding 0.4・RunMass 0.4
- 種 1 の 8.23 s: **58.6**（破片 0、GC0 0）: Weapons 55.8・SweepRun 54.3・RunCut 54.1・KernelBlow 50.4・ContactSelf 43.0・ContactOther 12.2・KernelBlowMiss 6.7・KernelPrepare 3.5・KernelPrepareMiss 2.6・Bepu 1.3・Control 1.1・DriveFighter 0.7・ApplyControl 0.6・Snap 0.5・FighterStanding 0.4・SnapFind 0.4・SweepSetup 0.3
- 種 1 の 8.27 s: **54.5**（破片 0、GC0 0）: Weapons 51.5・SweepRun 49.8・RunCut 49.4・KernelBlow 45.4・ContactSelf 37.1・ContactOther 12.3・KernelBlowMiss 7.4・KernelPrepare 3.8・KernelPrepareMiss 2.9・ContactRepass 1.5・Bepu 1.2・Control 1.1・DriveFighter 0.7・ApplyControl 0.7・Snap 0.6・SnapFind 0.5・FighterStanding 0.4・SweepSetup 0.4・FighterSplit 0.4・RunMass 0.3
- 種 1 の 7.50 s: **50.7**（破片 0、GC0 1）: Weapons 43.9・SweepRun 38.4・RunCut 38.2・ContactOther 37.9・KernelBlow 29.5・KernelPrepare 8.4・KernelPrepareMiss 6.6・ContactRepass 3.8・Control 3.0・Bepu 2.6・DriveFighter 2.2・ApplyControl 2.1・SweepSetup 1.9・Snap 1.5・KernelBlowMiss 1.2・SnapFind 1.1・FighterStanding 1.1・CanvasImpacts 0.7・FighterStamina 0.6・SetupFar 0.5・Cut 0.5・ContactSelf 0.5・Perception 0.5
- 種 1 の 8.25 s: **43.2**（破片 0、GC0 0）: Weapons 40.7・SweepRun 38.6・RunCut 38.3・KernelBlow 34.4・ContactSelf 24.4・KernelBlowMiss 13.8・ContactOther 12.7・KernelPrepare 3.7・KernelPrepareMiss 3.1・ContactRepass 2.5・Bepu 1.1・Control 0.9・Cut 0.6・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・SweepSetup 0.4・FighterStanding 0.4・SnapFind 0.4・FighterSplit 0.3
- 種 1 の 8.28 s: **42.3**（破片 0、GC0 0）: Weapons 40.1・SweepRun 38.7・RunCut 38.4・KernelBlow 34.7・ContactSelf 26.8・ContactOther 11.5・KernelBlowMiss 6.5・KernelPrepare 3.6・KernelPrepareMiss 2.5・ContactRepass 1.3・Bepu 1.0・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 8.20 s: **42.0**（破片 0、GC0 0）: Weapons 39.5・SweepRun 37.6・RunCut 37.3・KernelBlow 34.1・ContactSelf 25.9・ContactOther 13.1・KernelBlowMiss 4.2・KernelPrepare 3.2・KernelPrepareMiss 2.1・Bepu 1.1・Control 0.9・Snap 0.7・SnapFind 0.6・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・FighterSplit 0.3
- 種 1 の 8.22 s: **38.4**（破片 0、GC0 1）: Weapons 35.4・SweepRun 33.3・RunCut 33.0・KernelBlow 29.1・ContactSelf 21.3・ContactOther 11.7・KernelBlowMiss 5.4・KernelPrepare 3.8・KernelPrepareMiss 2.7・Bepu 1.7・ContactRepass 1.5・Control 0.9・SweepSetup 0.7・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・SnapFind 0.4・FighterStanding 0.4・WeaponClash 0.3・FighterSplit 0.3
- 種 1 の 11.45 s: **36.5**（破片 0、GC0 0）: Weapons 34.8・ContactSelf 34.3・SweepRun 34.3・RunCut 34.0・KernelBlow 33.3・KernelBlowMiss 1.4・Bepu 0.7・KernelPrepare 0.7・Control 0.5・KernelPrepareMiss 0.3
- 種 1 の 7.47 s: **36.0**（破片 0、GC0 0）: Weapons 30.5・ContactOther 24.6・SweepRun 23.7・RunCut 23.5・KernelBlow 13.6・KernelPrepare 9.3・KernelPrepareMiss 7.0・ContactRepass 3.5・Control 2.9・SweepSetup 2.8・Bepu 2.2・DriveFighter 2.0・ApplyControl 1.9・Snap 1.8・SnapFind 1.3・FighterStanding 1.2・KernelBlowMiss 1.2・Perception 0.6・SetupRelative 0.5・Cut 0.5・ContactSelf 0.4・SetupFar 0.4・SnapStiffness 0.4・FighterStamina 0.3

