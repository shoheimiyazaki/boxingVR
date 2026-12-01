## perf vfc2（2026-12-01 09:24、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 23.9 s。物理 111・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.89 | 4.14 | 10.49 | 17.81 | 50.79 | 1.1% | 608 / 6 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.527 | 10.8% | 1.27 | 1.30 | 10.48 |
| 　Perception | 0.120 | 2.5% | 0.42 | 0.58 | 7.79 |
| 　BotRead | 0.063 | 1.3% | 0.35 | 0.16 | 9.81 |
| 　DriveFighter | 0.329 | 6.7% | 0.48 | 0.55 | 3.17 |
| 　ApplyControl | 0.320 | 6.5% | 0.46 | 0.51 | 1.14 |
| 　FighterStamina | 0.052 | 1.1% | 0.08 | 0.09 | 0.51 |
| 　FighterStanding | 0.229 | 4.7% | 0.31 | 0.35 | 0.79 |
| 　ControlTail | 0.013 | 0.3% | 0.02 | 0.02 | 0.21 |
| PreBepu | 0.021 | 0.4% | 0.03 | 0.03 | 0.23 |
| 　Remember | 0.009 | 0.2% | 0.01 | 0.01 | 0.22 |
| Bepu | 0.654 | 13.4% | 1.05 | 1.22 | 13.08 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.37 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.37 |
| Weapons | 3.592 | 73.4% | 22.10 | 26.79 | 38.38 |
| 　MayTouch | 0.045 | 0.9% | 0.06 | 0.06 | 0.26 |
| 　SweepSetup | 0.179 | 3.7% | 0.24 | 0.19 | 5.04 |
| 　SetupRelative | 0.062 | 1.3% | 0.07 | 0.05 | 0.29 |
| 　SetupFar | 0.030 | 0.6% | 0.05 | 0.04 | 0.24 |
| 　SweepRun | 3.079 | 63.0% | 20.66 | 25.03 | 37.05 |
| 　RunCut | 3.036 | 62.1% | 20.06 | 24.27 | 36.33 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.032 | 0.7% | 0.56 | 0.71 | 1.36 |
| 　Snap | 0.133 | 2.7% | 0.46 | 0.50 | 4.45 |
| 　SnapStiffness | 0.015 | 0.3% | 0.05 | 0.06 | 4.27 |
| 　SnapFind | 0.117 | 2.4% | 0.40 | 0.43 | 0.86 |
| 　Bend | 0.007 | 0.1% | 0.02 | 0.03 | 0.79 |
| 　Cut | 0.022 | 0.5% | 0.45 | 0.78 | 13.53 |
| 　Debris | 0.004 | 0.1% | 0.06 | 0.09 | 2.64 |
| 　WeaponClash | 0.141 | 2.9% | 0.18 | 0.09 | 5.22 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 2.66 |
| 　ClashPush | 0.003 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　ContactSelf | 2.218 | 45.4% | 19.53 | 25.15 | 37.57 |
| 　ContactOther | 0.954 | 19.5% | 1.50 | 0.54 | 9.40 |
| 　ContactRepass | 0.143 | 2.9% | 0.25 | 0.04 | 2.81 |
| 　ContactClash | 0.129 | 2.6% | 0.16 | 0.08 | 5.21 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.14 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.17 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.048 | 1.0% | 0.69 | 0.69 | 7.14 |
| After | 0.008 | 0.2% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.021 | 0.4% | 0.03 | 0.03 | 0.36 |
| 　PostDebris | 0.018 | 0.4% | 0.02 | 0.03 | 0.30 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.35 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 1.619 | 33.1% | 2.59 | 2.27 | 7.37 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.02 | 0.12 |
| 　KernelBlow | 1.403 | 28.7% | 17.43 | 21.96 | 34.00 |
| 　FinishReplay | 0.002 | 0.0% | 0.02 | 0.03 | 0.10 |
| 　KernelPrepareMiss | 1.346 | 27.5% | 1.43 | 1.10 | 6.74 |
| 　KernelBlowMiss | 0.279 | 5.7% | 1.19 | 1.30 | 10.74 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 16.2 | 11.4 / 18.2 | 67% | 2.218 / 25.15 | 97% |
| 相手の体（最初の掃き） | 9.6 / 9.6 | 8.4 / 6.4 | 23% | 0.954 / 0.54 | 2% |
| 掃き直し（2 回目以降） | 1.7 / 2.2 | 2.3 / 1.3 | 5% | 0.143 / 0.04 | 0% |
| 武器どうし | 4.1 / 4.1 | 1.2 / 1.4 | 5% | 0.129 / 0.08 | 0% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 23 / 33、Candidates 25544 / 42623、ScanSamples 187 / 588、ChunksTested 592 / 2348、BridgeCells 0 / 0、FilledRebuildCells 203 / 0、BeamRebuildCells 94 / 83、DistanceRebuildCells 122 / 129、ChunksCleared 808 / 1838、NearSweepsSelf 11 / 17、NearSweepsOther 8 / 11、NearSweepsRepass 2 / 3、NearSweepsClash 1 / 2、CallsSelf 9 / 15、CallsOther 10 / 11、CallsRepass 2 / 3、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **50.8**（破片 0、GC0 0）: Weapons 37.8・ContactSelf 37.2・SweepRun 36.6・RunCut 35.3・KernelBlow 33.0・Control 8.8・Perception 7.8・FighterSplit 3.3・KernelPrepare 2.3・RunMass 1.2・KernelPrepareMiss 0.8・Bepu 0.8・Snap 0.5・DriveFighter 0.5・BotRead 0.5・ApplyControl 0.5・KernelBlowMiss 0.5・SnapFind 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 8.65 s: **40.6**（破片 0、GC0 0）: Weapons 38.4・ContactSelf 37.6・SweepRun 37.0・RunCut 36.3・KernelBlow 34.0・KernelPrepare 2.3・KernelPrepareMiss 1.1・KernelBlowMiss 1.0・FighterSplit 0.8・Bepu 0.7・RunMass 0.7・Control 0.6・Cut 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SnapFind 0.3
- 種 1 の 1.63 s: **40.6**（破片 0、GC0 0）: Weapons 37.6・ContactSelf 36.7・SweepRun 35.5・RunCut 34.1・KernelBlow 31.7・KernelBlowMiss 5.0・KernelPrepare 2.3・Control 1.4・RunMass 1.4・Snap 1.0・SnapFind 0.9・Bepu 0.8・KernelPrepareMiss 0.8・DriveFighter 0.8・ApplyControl 0.7・Cut 0.7・FighterSplit 0.6・FighterStanding 0.5・BotRead 0.3
- 種 2 の 9.65 s: **37.1**（破片 0、GC0 0）: Weapons 35.1・ContactSelf 34.9・SweepRun 34.4・RunCut 33.6・KernelBlow 31.4・KernelPrepare 2.1・KernelPrepareMiss 0.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.6・KernelBlowMiss 0.6・Control 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SnapFind 0.3
- 種 2 の 9.67 s: **32.9**（破片 0、GC0 0）: Weapons 30.4・ContactSelf 30.1・SweepRun 29.6・RunCut 29.1・KernelBlow 26.7・KernelPrepare 2.3・KernelPrepareMiss 1.1・FighterSplit 1.0・Bepu 0.7・KernelBlowMiss 0.6・Control 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3
- 種 2 の 9.63 s: **32.1**（破片 0、GC0 0）: Weapons 30.3・ContactSelf 30.1・SweepRun 29.8・RunCut 29.3・KernelBlow 27.2・KernelPrepare 2.1・KernelBlowMiss 1.4・KernelPrepareMiss 1.3・Bepu 0.6・FighterSplit 0.5・Control 0.5・RunMass 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 26.10 s: **31.7**（破片 1、GC0 0）: Weapons 20.0・Cut 13.5・Bepu 10.0・ContactOther 5.7・SweepRun 5.0・RunCut 4.8・KernelBlow 3.1・KernelPrepare 1.7・Control 1.3・DriveFighter 1.2・KernelPrepareMiss 1.1・ApplyControl 0.8・Snap 0.7・FighterStanding 0.6・SnapFind 0.6・SweepSetup 0.3
- 種 2 の 30.82 s: **31.4**（破片 1、GC0 0）: Weapons 28.7・SweepRun 27.3・ContactSelf 26.9・RunCut 26.1・KernelBlow 23.7・KernelPrepare 2.3・ContactOther 1.2・RunMass 1.2・Control 1.1・Bepu 0.9・Snap 0.7・KernelPrepareMiss 0.7・Perception 0.6・SnapFind 0.6・FighterSplit 0.6・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 30.83 s: **30.9**（破片 1、GC0 0）: Weapons 28.2・SweepRun 26.8・ContactSelf 26.8・RunCut 25.6・KernelBlow 23.1・KernelPrepare 2.5・RunMass 1.1・Control 1.1・KernelPrepareMiss 1.1・Bepu 0.8・Perception 0.7・ContactOther 0.6・FighterSplit 0.6・Snap 0.6・KernelBlowMiss 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・Cut 0.3
- 種 2 の 30.85 s: **30.6**（破片 1、GC0 0）: Weapons 27.7・SweepRun 26.4・ContactSelf 26.3・RunCut 25.0・KernelBlow 22.4・KernelPrepare 2.6・RunMass 1.3・KernelPrepareMiss 1.2・Control 1.1・Bepu 1.0・Perception 0.6・FighterSplit 0.6・KernelBlowMiss 0.6・Snap 0.6・SnapFind 0.5・ContactOther 0.5・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.4・ContactClash 0.4

