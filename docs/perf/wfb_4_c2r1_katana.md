## perf katana（2026-12-01 07:49、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.9 s。物理 111・判断 78。
チェックサム（計測あり）: 4fc4883d36e1de07 69b196fea4809251
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.45 | 2.20 | 9.42 | 18.93 | 41.25 | 1.5% | 283 / 5 |
| 飛んでいる破片の数（描画の粒） | 193 | 177 | 415 | 665 | 674 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.560 | 16.2% | 1.85 | 2.33 | 21.98 |
| 　Perception | 0.132 | 3.8% | 0.49 | 0.61 | 3.35 |
| 　BotRead | 0.022 | 0.6% | 0.05 | 0.05 | 0.81 |
| 　DriveFighter | 0.391 | 11.3% | 1.26 | 1.63 | 18.50 |
| 　ApplyControl | 0.367 | 10.7% | 1.24 | 1.60 | 18.46 |
| 　FighterStamina | 0.054 | 1.6% | 0.24 | 0.36 | 5.50 |
| 　FighterStanding | 0.262 | 7.6% | 0.65 | 0.64 | 2.09 |
| 　FighterDown | 0.012 | 0.3% | 0.00 | 0.00 | 3.76 |
| 　ControlTail | 0.012 | 0.4% | 0.04 | 0.04 | 0.41 |
| PreBepu | 0.024 | 0.7% | 0.05 | 0.06 | 0.24 |
| 　Remember | 0.013 | 0.4% | 0.02 | 0.03 | 0.12 |
| Bepu | 0.587 | 17.0% | 1.97 | 2.56 | 14.82 |
| CanvasImpacts | 0.014 | 0.4% | 0.03 | 0.03 | 9.26 |
| FistHits | 0.002 | 0.1% | 0.02 | 0.02 | 0.24 |
| Weapons | 2.176 | 63.1% | 19.27 | 21.18 | 32.99 |
| 　MayTouch | 0.031 | 0.9% | 0.08 | 0.07 | 0.22 |
| 　SweepSetup | 0.139 | 4.0% | 1.17 | 1.30 | 11.77 |
| 　SetupRelative | 0.048 | 1.4% | 0.49 | 0.43 | 1.24 |
| 　SetupFar | 0.021 | 0.6% | 0.11 | 0.11 | 0.47 |
| 　SweepRun | 1.739 | 50.5% | 15.53 | 16.74 | 28.37 |
| 　RunCut | 1.701 | 49.4% | 15.26 | 16.43 | 25.83 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.20 |
| 　RunMass | 0.029 | 0.8% | 0.21 | 0.25 | 2.45 |
| 　Snap | 0.114 | 3.3% | 1.16 | 1.72 | 19.04 |
| 　SnapStiffness | 0.019 | 0.6% | 0.57 | 1.01 | 18.29 |
| 　SnapFind | 0.092 | 2.7% | 0.45 | 0.44 | 1.22 |
| 　SnapSplit | 0.001 | 0.0% | 0.12 | 0.24 | 5.69 |
| 　Bend | 0.006 | 0.2% | 0.11 | 0.12 | 1.41 |
| 　Cut | 0.030 | 0.9% | 0.80 | 0.80 | 15.26 |
| 　Debris | 0.004 | 0.1% | 0.04 | 0.06 | 0.44 |
| 　WeaponClash | 0.493 | 14.3% | 6.32 | 6.62 | 21.35 |
| 　ClashAfter | 0.002 | 0.1% | 0.03 | 0.04 | 0.38 |
| 　ClashPush | 0.018 | 0.5% | 0.01 | 0.02 | 1.67 |
| 　ContactSelf | 0.630 | 18.3% | 1.64 | 2.19 | 13.18 |
| 　ContactOther | 0.788 | 22.9% | 9.07 | 10.22 | 20.78 |
| 　ContactRepass | 0.144 | 4.2% | 1.16 | 1.07 | 7.51 |
| 　ContactClash | 0.465 | 13.5% | 6.25 | 6.54 | 21.25 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.02 | 0.39 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 0.29 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.41 |
| FighterSplit | 0.043 | 1.3% | 0.16 | 0.17 | 7.83 |
| After | 0.006 | 0.2% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.024 | 0.7% | 0.06 | 0.06 | 0.42 |
| 　PostDebris | 0.022 | 0.6% | 0.05 | 0.05 | 0.41 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.18 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　KernelPrepare | 0.714 | 20.7% | 3.12 | 3.02 | 9.40 |
| 　KernelPose | 0.006 | 0.2% | 0.06 | 0.06 | 0.13 |
| 　KernelBlow | 0.974 | 28.3% | 12.03 | 13.31 | 21.68 |
| 　FinishReplay | 0.003 | 0.1% | 0.03 | 0.03 | 0.27 |
| 　KernelPrepareMiss | 0.537 | 15.6% | 2.46 | 2.40 | 9.10 |
| 　KernelBlowMiss | 0.251 | 7.3% | 4.13 | 3.77 | 7.66 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.3 | 2.9 / 1.9 | 6% | 0.630 / 2.19 | 11% |
| 相手の体（最初の掃き） | 7.7 / 9.2 | 4.7 / 17.0 | 52% | 0.788 / 10.22 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 1.5 | 1.7 / 5.5 | 17% | 0.144 / 1.07 | 5% |
| 武器どうし | 5.9 / 6.0 | 2.3 / 8.2 | 25% | 0.465 / 6.54 | 33% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 34、Candidates 9229 / 29717、ScanSamples 194 / 773、ChunksTested 213 / 651、BridgeCells 0 / 0、FilledRebuildCells 790 / 5544、BeamRebuildCells 213 / 9018、DistanceRebuildCells 209 / 3669、ChunksCleared 282 / 1217、NearSweepsSelf 3 / 2、NearSweepsOther 5 / 17、NearSweepsRepass 2 / 6、NearSweepsClash 2 / 9、CallsSelf 3 / 2、CallsOther 8 / 9、CallsRepass 1 / 2、CallsClash 6 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 5.45 s: **41.3**（破片 0、GC0 0）: Weapons 31.3・ContactOther 14.1・SweepSetup 11.8・WeaponClash 11.4・ContactClash 11.2・SweepRun 10.7・RunCut 10.5・KernelBlow 7.7・Snap 6.2・SnapSplit 5.7・Bepu 5.7・Control 3.4・KernelBlowMiss 3.2・KernelPrepare 2.6・Perception 2.2・KernelPrepareMiss 2.2・ContactSelf 1.9・ContactRepass 1.7・Cut 1.7・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.7・Disconnect 0.4・SnapFind 0.3
- 種 1 の 10.22 s: **35.3**（破片 0、GC0 0）: Weapons 33.0・SweepRun 28.4・RunCut 25.8・KernelBlow 21.7・ContactOther 15.3・ContactSelf 9.7・KernelBlowMiss 5.0・KernelPrepare 4.0・KernelPrepareMiss 3.4・Cut 2.9・ContactRepass 2.5・RunMass 2.4・WeaponClash 2.3・ContactClash 2.2・Bepu 1.0・Control 0.9・SweepSetup 0.6・Snap 0.6・Perception 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 4.77 s: **32.9**（破片 0、GC0 0）: Control 22.0・DriveFighter 18.5・ApplyControl 18.5・Weapons 7.7・SweepRun 6.4・RunCut 6.3・FighterStamina 5.5・WeaponClash 4.4・ContactClash 4.3・KernelPrepare 3.9・Perception 3.3・KernelPrepareMiss 2.9・Bepu 2.7・ContactSelf 2.7・KernelBlow 2.4・FighterStanding 0.9・Snap 0.6・SnapFind 0.5・ContactOther 0.4・SweepSetup 0.3
- 種 1 の 34.03 s: **30.0**（破片 5、GC0 0）: Weapons 16.8・Bepu 12.4・Cut 11.0・SweepRun 5.1・RunCut 5.0・ContactOther 4.7・KernelBlow 2.7・KernelPrepare 2.2・KernelPrepareMiss 1.7・Control 0.6・KernelBlowMiss 0.5・ContactRepass 0.5・DriveFighter 0.5・ApplyControl 0.4・WeaponClash 0.4・ContactClash 0.3
- 種 1 の 4.92 s: **29.4**（破片 0、GC0 0）: Weapons 25.4・SweepRun 22.8・RunCut 22.7・KernelBlow 18.8・WeaponClash 14.4・ContactClash 14.3・ContactOther 9.9・KernelPrepare 3.8・KernelPrepareMiss 3.2・KernelBlowMiss 2.6・Control 2.0・Bepu 1.5・Snap 1.4・SnapFind 1.2・DriveFighter 1.0・ApplyControl 1.0・Perception 0.9・FighterStanding 0.6・ContactRepass 0.6・SweepSetup 0.5
- 種 1 の 5.52 s: **28.7**（破片 0、GC0 0）: Weapons 25.5・SweepRun 23.4・RunCut 23.0・ContactOther 20.5・KernelBlow 20.2・KernelBlowMiss 3.7・KernelPrepare 2.6・KernelPrepareMiss 2.4・WeaponClash 2.2・ContactClash 2.1・ContactSelf 1.9・Control 1.4・Bepu 1.1・DriveFighter 0.9・ApplyControl 0.9・FighterStanding 0.6・SweepSetup 0.6・Perception 0.5・Bend 0.4・Cut 0.4・FighterSplit 0.4
- 種 1 の 5.50 s: **27.4**（破片 0、GC0 0）: Weapons 24.4・SweepRun 22.3・RunCut 22.0・ContactOther 20.8・KernelBlow 19.9・KernelBlowMiss 2.9・ContactSelf 2.2・KernelPrepare 2.0・KernelPrepareMiss 1.8・Control 1.4・Bepu 1.0・DriveFighter 0.8・ApplyControl 0.8・WeaponClash 0.7・ContactClash 0.6・SweepSetup 0.5・FighterStanding 0.5・Perception 0.5・Cut 0.4・Bend 0.3・FighterSplit 0.3
- 種 1 の 1.90 s: **27.4**（破片 0、GC0 0）: Weapons 23.7・SweepRun 20.6・RunCut 20.4・KernelBlow 15.6・ContactOther 11.2・WeaponClash 8.8・ContactClash 8.7・KernelBlowMiss 6.6・KernelPrepare 4.7・KernelPrepareMiss 4.0・ContactRepass 2.9・Bepu 1.8・Control 1.5・SweepSetup 1.5・SetupRelative 1.1・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.8・Snap 0.7・SnapFind 0.5・Perception 0.3
- 種 1 の 0.97 s: **26.6**（破片 0、GC0 1）: Weapons 21.6・WeaponClash 21.4・ContactClash 21.2・Snap 19.0・SnapStiffness 18.3・Control 2.4・Bepu 2.3・DriveFighter 1.8・ApplyControl 1.8・SweepRun 1.6・RunCut 1.5・FighterStanding 1.4・KernelBlow 1.3・SweepSetup 0.7・SnapFind 0.5・SetupRelative 0.3
- 種 1 の 10.77 s: **25.5**（破片 0、GC0 0）: Weapons 23.8・SweepRun 22.3・RunCut 21.6・KernelBlow 18.7・ContactSelf 13.2・WeaponClash 4.8・ContactClash 4.7・ContactOther 4.1・KernelBlowMiss 3.2・KernelPrepare 2.8・KernelPrepareMiss 2.0・ContactRepass 1.5・Bepu 0.8・RunMass 0.7・Control 0.6・Snap 0.6・SweepSetup 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4

