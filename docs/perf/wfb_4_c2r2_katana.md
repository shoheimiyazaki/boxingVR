## perf katana（2026-12-01 07:50、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.0 s。物理 111・判断 78。
チェックサム（計測あり）: 4fc4883d36e1de07 69b196fea4809251
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.26 | 2.09 | 8.88 | 16.68 | 36.67 | 1.0% | 282 / 4 |
| 飛んでいる破片の数（描画の粒） | 193 | 177 | 415 | 665 | 674 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.513 | 15.7% | 1.43 | 1.47 | 12.59 |
| 　Perception | 0.115 | 3.5% | 0.41 | 0.47 | 2.04 |
| 　BotRead | 0.020 | 0.6% | 0.05 | 0.05 | 0.68 |
| 　DriveFighter | 0.364 | 11.2% | 0.93 | 0.90 | 11.82 |
| 　ApplyControl | 0.343 | 10.5% | 0.90 | 0.88 | 7.01 |
| 　FighterStamina | 0.048 | 1.5% | 0.12 | 0.12 | 0.68 |
| 　FighterStanding | 0.250 | 7.7% | 0.69 | 0.66 | 2.13 |
| 　FighterDown | 0.013 | 0.4% | 0.00 | 0.00 | 3.08 |
| 　ControlTail | 0.011 | 0.3% | 0.04 | 0.04 | 0.22 |
| PreBepu | 0.021 | 0.6% | 0.05 | 0.05 | 0.22 |
| 　Remember | 0.011 | 0.3% | 0.02 | 0.02 | 0.14 |
| Bepu | 0.553 | 17.0% | 2.16 | 2.44 | 15.68 |
| CanvasImpacts | 0.012 | 0.4% | 0.03 | 0.03 | 8.13 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.07 |
| Weapons | 2.083 | 63.9% | 17.61 | 20.23 | 32.70 |
| 　MayTouch | 0.030 | 0.9% | 0.09 | 0.08 | 0.15 |
| 　SweepSetup | 0.126 | 3.9% | 1.15 | 1.24 | 9.03 |
| 　SetupRelative | 0.043 | 1.3% | 0.63 | 0.55 | 1.25 |
| 　SetupFar | 0.020 | 0.6% | 0.09 | 0.09 | 0.23 |
| 　SweepRun | 1.682 | 51.6% | 14.08 | 15.65 | 28.82 |
| 　RunCut | 1.646 | 50.5% | 13.90 | 15.40 | 26.99 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.028 | 0.9% | 0.14 | 0.20 | 1.74 |
| 　Snap | 0.108 | 3.3% | 1.02 | 1.36 | 14.30 |
| 　SnapStiffness | 0.016 | 0.5% | 0.45 | 0.70 | 13.88 |
| 　SnapFind | 0.089 | 2.7% | 0.46 | 0.44 | 0.87 |
| 　SnapSplit | 0.001 | 0.0% | 0.10 | 0.19 | 4.67 |
| 　Bend | 0.005 | 0.2% | 0.10 | 0.10 | 1.26 |
| 　Cut | 0.028 | 0.8% | 0.75 | 1.34 | 14.80 |
| 　Debris | 0.004 | 0.1% | 0.04 | 0.05 | 0.39 |
| 　WeaponClash | 0.465 | 14.3% | 5.65 | 6.30 | 16.06 |
| 　ClashAfter | 0.002 | 0.1% | 0.03 | 0.04 | 0.32 |
| 　ClashPush | 0.017 | 0.5% | 0.01 | 0.01 | 1.60 |
| 　ContactSelf | 0.611 | 18.7% | 1.15 | 1.69 | 11.38 |
| 　ContactOther | 0.759 | 23.3% | 8.55 | 9.31 | 19.17 |
| 　ContactRepass | 0.139 | 4.3% | 1.21 | 1.24 | 3.54 |
| 　ContactClash | 0.438 | 13.4% | 5.59 | 6.23 | 15.97 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.02 | 0.33 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.19 |
| FighterSplit | 0.039 | 1.2% | 0.13 | 0.15 | 9.61 |
| After | 0.005 | 0.1% | 0.02 | 0.02 | 0.38 |
| PostStep | 0.023 | 0.7% | 0.04 | 0.04 | 0.22 |
| 　PostDebris | 0.020 | 0.6% | 0.03 | 0.03 | 0.16 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.16 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 0.692 | 21.2% | 2.94 | 2.99 | 7.48 |
| 　KernelPose | 0.006 | 0.2% | 0.05 | 0.06 | 0.12 |
| 　KernelBlow | 0.944 | 28.9% | 10.88 | 12.33 | 22.19 |
| 　FinishReplay | 0.003 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　KernelPrepareMiss | 0.521 | 16.0% | 2.26 | 2.26 | 7.30 |
| 　KernelBlowMiss | 0.242 | 7.4% | 3.68 | 3.95 | 7.59 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.4 | 2.9 / 1.8 | 5% | 0.611 / 1.69 | 9% |
| 相手の体（最初の掃き） | 7.7 / 9.8 | 4.7 / 18.1 | 51% | 0.759 / 9.31 | 50% |
| 掃き直し（2 回目以降） | 1.2 / 2.0 | 1.7 / 6.3 | 18% | 0.139 / 1.24 | 7% |
| 武器どうし | 5.9 / 6.1 | 2.3 / 8.9 | 25% | 0.438 / 6.23 | 34% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 35、Candidates 9229 / 31308、ScanSamples 194 / 707、ChunksTested 213 / 643、BridgeCells 0 / 0、FilledRebuildCells 790 / 5544、BeamRebuildCells 213 / 9007、DistanceRebuildCells 209 / 3679、ChunksCleared 282 / 1087、NearSweepsSelf 3 / 2、NearSweepsOther 5 / 18、NearSweepsRepass 2 / 6、NearSweepsClash 2 / 9、CallsSelf 3 / 2、CallsOther 8 / 9、CallsRepass 1 / 2、CallsClash 6 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 10.22 s: **36.7**（破片 0、GC0 0）: Weapons 32.7・SweepRun 28.8・RunCut 27.0・KernelBlow 22.2・ContactOther 13.1・ContactSelf 11.4・KernelBlowMiss 5.4・KernelPrepare 4.6・KernelPrepareMiss 3.9・ContactRepass 2.9・WeaponClash 2.7・ContactClash 2.7・Control 2.5・Cut 2.2・Perception 2.0・RunMass 1.7・Bepu 1.1・Snap 0.6・SweepSetup 0.5・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 5.45 s: **30.5**（破片 0、GC0 0）: Weapons 24.5・ContactOther 11.5・SweepSetup 9.0・WeaponClash 8.9・ContactClash 8.7・SweepRun 8.6・RunCut 8.4・KernelBlow 6.3・Snap 5.2・SnapSplit 4.7・Bepu 3.3・KernelBlowMiss 2.6・Control 2.1・KernelPrepare 2.0・KernelPrepareMiss 1.6・ContactSelf 1.6・Perception 1.4・ContactRepass 1.2・Cut 1.1・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4
- 種 1 の 34.03 s: **27.0**（破片 5、GC0 0）: Weapons 16.8・Cut 11.5・Bepu 9.3・SweepRun 4.7・RunCut 4.6・ContactOther 4.3・KernelBlow 2.4・KernelPrepare 2.1・KernelPrepareMiss 1.7・Control 0.6・ContactRepass 0.5・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.4・WeaponClash 0.4・ContactClash 0.3
- 種 1 の 1.90 s: **27.0**（破片 0、GC0 0）: Weapons 23.1・SweepRun 20.3・RunCut 20.1・KernelBlow 15.5・ContactOther 10.9・WeaponClash 8.7・ContactClash 8.7・KernelBlowMiss 6.5・KernelPrepare 4.5・KernelPrepareMiss 3.9・ContactRepass 2.8・Bepu 2.1・Control 1.5・SweepSetup 1.4・DriveFighter 1.1・ApplyControl 1.0・SetupRelative 1.0・FighterStanding 0.8・Snap 0.6・SnapFind 0.5・Perception 0.3
- 種 1 の 10.23 s: **26.6**（破片 0、GC0 0）: Weapons 23.5・SweepRun 21.9・RunCut 21.4・KernelBlow 16.9・ContactOther 11.4・KernelBlowMiss 7.3・KernelPrepare 4.4・ContactSelf 4.2・KernelPrepareMiss 3.8・WeaponClash 3.8・ContactClash 3.8・ContactRepass 3.5・Control 1.6・Bepu 1.1・Perception 1.1・SweepSetup 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・Snap 0.4・FighterStanding 0.3
- 種 1 の 1.87 s: **26.5**（破片 0、GC0 0）: Weapons 22.0・SweepRun 19.0・RunCut 18.9・KernelBlow 14.8・ContactOther 12.3・WeaponClash 8.1・ContactClash 8.0・KernelBlowMiss 4.2・KernelPrepare 4.0・KernelPrepareMiss 3.2・Bepu 2.5・Control 1.8・SweepSetup 1.4・DriveFighter 1.3・ApplyControl 1.2・FighterStanding 0.9・SetupRelative 0.8・ContactRepass 0.8・Snap 0.6・SnapFind 0.5・Perception 0.3
- 種 1 の 5.52 s: **25.3**（破片 0、GC0 0）: Weapons 23.1・SweepRun 21.2・RunCut 20.9・ContactOther 19.2・KernelBlow 18.8・KernelBlowMiss 3.1・KernelPrepare 1.9・KernelPrepareMiss 1.8・ContactSelf 1.6・WeaponClash 1.5・ContactClash 1.5・Control 1.0・Bepu 0.7・DriveFighter 0.6・ApplyControl 0.6・SweepSetup 0.5・FighterStanding 0.4・Cut 0.4・Bend 0.4・Perception 0.3
- 種 1 の 2.08 s: **25.1**（破片 0、GC0 1）: Weapons 20.8・SweepRun 16.0・RunCut 16.0・KernelBlow 12.3・WeaponClash 9.8・ContactClash 9.8・ContactOther 7.7・KernelBlowMiss 4.8・KernelPrepare 3.6・KernelPrepareMiss 2.5・Bepu 2.2・Control 1.9・SweepSetup 1.4・DriveFighter 1.4・ApplyControl 1.3・ContactRepass 1.1・FighterStanding 1.0・SetupRelative 0.9・Snap 0.8・SnapFind 0.6・Perception 0.4
- 種 1 の 1.78 s: **25.1**（破片 0、GC0 0）: Weapons 20.8・SweepRun 18.1・RunCut 17.6・KernelBlow 15.2・ContactOther 11.4・KernelBlowMiss 7.6・WeaponClash 5.5・ContactClash 5.2・ContactRepass 3.2・KernelPrepare 2.3・Bepu 2.0・Control 1.9・KernelPrepareMiss 1.5・SweepSetup 1.1・DriveFighter 1.1・ApplyControl 1.1・SetupRelative 0.9・FighterStanding 0.8・Perception 0.7・Snap 0.5・Debris 0.4・RunMass 0.4・SnapFind 0.4・ClashAfter 0.3
- 種 1 の 1.83 s: **24.9**（破片 0、GC0 2）: Weapons 12.2・Bepu 10.4・SweepRun 10.0・RunCut 10.0・KernelBlow 7.4・WeaponClash 6.7・ContactClash 6.6・ContactOther 5.3・KernelBlowMiss 3.9・KernelPrepare 2.5・KernelPrepareMiss 2.2・Control 2.0・DriveFighter 1.3・ApplyControl 1.2・FighterStanding 0.9・SweepSetup 0.9・SetupRelative 0.7・Perception 0.6・Snap 0.4・SnapFind 0.4

