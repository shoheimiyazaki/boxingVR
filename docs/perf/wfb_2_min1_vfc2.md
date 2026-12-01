## perf vfc2（2026-12-01 09:37、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.4 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.90 | 2.70 | 10.36 | 15.72 | 54.20 | 0.8% | 437 / 4 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.636 | 16.3% | 2.05 | 2.25 | 15.09 |
| 　Perception | 0.129 | 3.3% | 0.22 | 0.23 | 1.22 |
| 　BotRead | 0.078 | 2.0% | 1.18 | 1.41 | 13.66 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.06 | 1.39 |
| 　BotRead2 | 0.005 | 0.1% | 0.12 | 0.23 | 5.55 |
| 　BotChoose | 0.005 | 0.1% | 0.26 | 0.01 | 12.23 |
| 　BotExecute | 0.004 | 0.1% | 0.09 | 0.13 | 3.05 |
| 　DriveFighter | 0.412 | 10.6% | 0.56 | 0.58 | 7.98 |
| 　ApplyControl | 0.390 | 10.0% | 0.48 | 0.45 | 2.05 |
| 　FighterStamina | 0.057 | 1.5% | 0.08 | 0.07 | 0.55 |
| 　FighterStanding | 0.294 | 7.5% | 0.35 | 0.32 | 1.78 |
| 　ControlTail | 0.015 | 0.4% | 0.09 | 0.02 | 2.95 |
| PreBepu | 0.024 | 0.6% | 0.03 | 0.03 | 0.26 |
| 　Remember | 0.011 | 0.3% | 0.01 | 0.01 | 0.24 |
| Bepu | 0.706 | 18.1% | 1.59 | 1.42 | 13.90 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.38 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.01 | 0.44 |
| Weapons | 2.420 | 62.0% | 19.14 | 25.55 | 52.08 |
| 　MayTouch | 0.059 | 1.5% | 0.08 | 0.07 | 0.22 |
| 　SweepSetup | 0.188 | 4.8% | 1.45 | 1.37 | 10.30 |
| 　SetupRelative | 0.086 | 2.2% | 0.84 | 0.69 | 2.09 |
| 　SetupFar | 0.024 | 0.6% | 0.09 | 0.08 | 0.23 |
| 　SweepRun | 1.838 | 47.1% | 16.18 | 22.10 | 50.13 |
| 　RunCut | 1.804 | 46.2% | 16.01 | 21.84 | 49.91 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.026 | 0.7% | 0.13 | 0.22 | 1.28 |
| 　Snap | 0.082 | 2.1% | 0.64 | 0.73 | 5.81 |
| 　SnapStiffness | 0.012 | 0.3% | 0.23 | 0.33 | 5.44 |
| 　SnapFind | 0.068 | 1.7% | 0.38 | 0.34 | 0.84 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.05 | 1.11 |
| 　Bend | 0.009 | 0.2% | 0.05 | 0.07 | 0.72 |
| 　Cut | 0.024 | 0.6% | 0.57 | 1.07 | 16.53 |
| 　Debris | 0.004 | 0.1% | 0.02 | 0.04 | 4.50 |
| 　WeaponClash | 0.172 | 4.4% | 0.88 | 1.00 | 14.04 |
| 　ClashAfter | 0.001 | 0.0% | 0.03 | 0.06 | 4.51 |
| 　ClashPush | 0.069 | 1.8% | 0.01 | 0.00 | 1.48 |
| 　ContactSelf | 0.625 | 16.0% | 8.05 | 14.54 | 40.21 |
| 　ContactOther | 1.255 | 32.2% | 7.92 | 7.57 | 14.86 |
| 　ContactRepass | 0.174 | 4.5% | 1.51 | 1.16 | 4.17 |
| 　ContactClash | 0.085 | 2.2% | 0.81 | 0.91 | 12.59 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.24 |
| Kicks | 0.022 | 0.6% | 0.34 | 0.46 | 8.56 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.045 | 1.2% | 0.15 | 0.21 | 4.73 |
| After | 0.008 | 0.2% | 0.02 | 0.02 | 0.52 |
| PostStep | 0.021 | 0.5% | 0.03 | 0.03 | 0.65 |
| 　PostDebris | 0.018 | 0.5% | 0.02 | 0.02 | 0.64 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.39 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.765 | 19.6% | 3.28 | 2.82 | 6.91 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.04 | 0.09 |
| 　KernelBlow | 1.028 | 26.3% | 12.68 | 18.96 | 46.81 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.02 | 1.12 |
| 　KernelPrepareMiss | 0.609 | 15.6% | 2.60 | 2.11 | 6.17 |
| 　KernelBlowMiss | 0.229 | 5.9% | 2.80 | 3.51 | 12.53 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.2 | 1.9 / 4.1 | 11% | 0.625 / 14.54 | 60% |
| 相手の体（最初の掃き） | 24.5 / 20.8 | 8.4 / 23.5 | 61% | 1.255 / 7.57 | 31% |
| 掃き直し（2 回目以降） | 1.0 / 2.6 | 2.0 / 7.9 | 20% | 0.174 / 1.16 | 5% |
| 武器どうし | 27.3 / 12.4 | 0.7 / 3.1 | 8% | 0.085 / 0.91 | 4% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 43、Candidates 11554 / 41106、ScanSamples 145 / 561、ChunksTested 386 / 1390、BridgeCells 0 / 0、FilledRebuildCells 209 / 6003、BeamRebuildCells 185 / 9189、DistanceRebuildCells 206 / 7108、ChunksCleared 503 / 1744、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 26、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 3、CallsSelf 2 / 3、CallsOther 24 / 22、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **54.2**（破片 0、GC0 1）: Weapons 41.8・SweepRun 38.9・RunCut 38.5・KernelBlow 35.1・ContactSelf 27.4・ContactOther 11.8・Control 11.0・KernelBlowMiss 10.8・BotRead 10.4・KernelPrepare 3.4・KernelPrepareMiss 2.6・SweepSetup 1.9・ContactRepass 1.8・SetupRelative 1.4・Bepu 0.9・WeaponClash 0.5・ContactClash 0.5・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・RunMass 0.3・FighterSplit 0.3
- 種 1 の 8.23 s: **53.8**（破片 0、GC0 0）: Weapons 52.1・SweepRun 50.1・RunCut 49.9・KernelBlow 46.8・ContactSelf 40.2・ContactOther 11.3・KernelBlowMiss 6.2・KernelPrepare 3.0・KernelPrepareMiss 2.2・SweepSetup 1.1・SetupRelative 0.9・Bepu 0.8・Control 0.6・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.27 s: **51.8**（破片 0、GC0 0）: Weapons 49.9・SweepRun 47.5・RunCut 47.1・KernelBlow 43.7・ContactSelf 35.9・ContactOther 12.0・KernelBlowMiss 6.8・KernelPrepare 3.3・KernelPrepareMiss 2.5・ContactRepass 1.5・SweepSetup 1.4・SetupRelative 1.1・Bepu 0.8・Control 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 8.20 s: **41.8**（破片 0、GC0 1）: Weapons 39.5・SweepRun 36.2・RunCut 35.9・KernelBlow 32.5・ContactSelf 23.5・ContactOther 14.9・KernelBlowMiss 4.1・KernelPrepare 3.4・KernelPrepareMiss 2.2・SweepSetup 1.5・Bepu 1.0・SetupRelative 1.0・Control 0.8・Snap 0.8・SnapFind 0.7・WeaponClash 0.6・DriveFighter 0.5・ContactClash 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 8.28 s: **40.8**（破片 0、GC0 0）: Weapons 39.1・SweepRun 36.7・RunCut 36.5・KernelBlow 33.2・ContactSelf 25.7・ContactOther 11.5・KernelBlowMiss 5.9・KernelPrepare 3.3・KernelPrepareMiss 2.3・SweepSetup 1.5・ContactRepass 1.3・SetupRelative 1.2・Bepu 0.8・Control 0.6・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.25 s: **39.5**（破片 0、GC0 0）: Weapons 37.7・SweepRun 35.0・RunCut 34.8・KernelBlow 31.4・ContactSelf 22.2・KernelBlowMiss 12.5・ContactOther 12.2・KernelPrepare 3.3・KernelPrepareMiss 2.7・ContactRepass 2.4・SweepSetup 1.4・SetupRelative 1.2・Bepu 0.8・Control 0.6・Cut 0.5・Snap 0.4・SnapFind 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.22 s: **33.0**（破片 0、GC0 0）: Weapons 31.0・SweepRun 28.7・RunCut 28.4・KernelBlow 25.1・ContactSelf 17.9・ContactOther 10.8・KernelBlowMiss 4.9・KernelPrepare 3.2・KernelPrepareMiss 2.3・ContactRepass 1.6・SweepSetup 1.3・Bepu 1.0・SetupRelative 1.0・Control 0.7・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.3・ContactClash 0.3
- 種 2 の 11.47 s: **32.3**（破片 0、GC0 1）: Weapons 18.7・WeaponClash 14.0・ContactClash 12.6・SweepSetup 10.3・Kicks 8.6・SweepRun 6.0・RunCut 5.8・Control 3.8・KernelPrepare 3.8・DriveFighter 3.3・KernelPrepareMiss 2.9・ContactOther 2.4・Snap 2.2・KernelBlow 2.0・ClashAfter 1.4・ContactRepass 1.3・SnapSplit 1.1・SnapStiffness 0.9・Bepu 0.9・KernelBlowMiss 0.7・ContactSelf 0.5・ApplyControl 0.5・Perception 0.4・FighterStanding 0.3
- 種 2 の 11.48 s: **29.1**（破片 0、GC0 0）: Control 15.1・BotRead 13.7・SweepRun 11.1・Weapons 10.7・RunCut 10.4・ContactOther 5.7・BotRead2 5.5・KernelBlow 5.2・KernelPrepare 5.1・KernelPrepareMiss 3.4・BotExecute 3.1・WeaponClash 2.5・ContactClash 2.4・Kicks 2.3・ContactRepass 1.6・KernelBlowMiss 1.6・BotPerceive 1.4・Perception 0.9・Bepu 0.8・SweepSetup 0.6・RunMass 0.6・ContactSelf 0.5・DriveFighter 0.5・ApplyControl 0.4・Snap 0.3
- 種 1 の 30.07 s: **28.9**（破片 2、GC0 0）: Weapons 26.5・Cut 16.5・SweepRun 9.0・RunCut 8.6・ContactOther 6.9・KernelBlow 5.3・KernelPrepare 3.2・KernelPrepareMiss 2.8・ContactSelf 1.1・Control 1.1・ContactRepass 0.9・KernelBlowMiss 0.8・WeaponClash 0.7・ContactClash 0.7・Bepu 0.7・BotRead 0.6・FighterSplit 0.6・RunMass 0.4・DriveFighter 0.3・Snap 0.3・ApplyControl 0.3

