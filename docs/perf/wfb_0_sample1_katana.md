## perf katana（2026-12-01 00:52、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.7 s。物理 110・判断 78。
チェックサム（計測あり）: 9bacf56c6c47debf 313c6bdd5b0833d4
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.25 | 3.48 | 14.24 | 21.26 | 109.88 | 2.7% | 629 / 2 |
| 飛んでいる破片の数（描画の粒） | 224 | 174 | 759 | 1315 | 1584 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.595 | 11.3% | 1.85 | 1.82 | 10.68 |
| 　Perception | 0.159 | 3.0% | 0.43 | 0.28 | 4.89 |
| 　BotRead | 0.022 | 0.4% | 0.07 | 0.09 | 0.74 |
| 　DriveFighter | 0.397 | 7.6% | 1.31 | 1.40 | 10.51 |
| 　ApplyControl | 0.377 | 7.2% | 0.94 | 1.07 | 5.33 |
| 　FighterStamina | 0.061 | 1.2% | 0.15 | 0.16 | 0.84 |
| 　FighterStanding | 0.256 | 4.9% | 0.67 | 0.77 | 4.36 |
| 　FighterDown | 0.019 | 0.4% | 0.00 | 0.00 | 4.26 |
| 　ControlTail | 0.014 | 0.3% | 0.04 | 0.04 | 0.34 |
| PreBepu | 0.022 | 0.4% | 0.05 | 0.06 | 0.46 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.17 |
| Bepu | 0.693 | 13.2% | 1.65 | 1.88 | 15.02 |
| CanvasImpacts | 0.011 | 0.2% | 0.03 | 0.04 | 0.86 |
| FistHits | 0.007 | 0.1% | 0.41 | 0.80 | 18.76 |
| Weapons | 3.809 | 72.5% | 21.79 | 24.23 | 38.53 |
| 　MayTouch | 0.068 | 1.3% | 0.17 | 0.18 | 0.30 |
| 　SweepSetup | 0.229 | 4.4% | 1.47 | 1.23 | 9.45 |
| 　SetupRelative | 0.060 | 1.1% | 0.17 | 0.17 | 0.39 |
| 　SetupFar | 0.045 | 0.8% | 0.17 | 0.17 | 0.50 |
| 　SweepRun | 3.125 | 59.5% | 17.14 | 19.31 | 35.01 |
| 　RunCut | 3.069 | 58.4% | 16.78 | 19.12 | 34.90 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.040 | 0.8% | 0.19 | 0.10 | 2.01 |
| 　Snap | 0.143 | 2.7% | 1.52 | 1.82 | 17.18 |
| 　SnapStiffness | 0.025 | 0.5% | 0.69 | 1.16 | 16.92 |
| 　SnapFind | 0.114 | 2.2% | 0.66 | 0.59 | 1.88 |
| 　SnapSplit | 0.002 | 0.0% | 0.15 | 0.05 | 4.89 |
| 　Bend | 0.008 | 0.2% | 0.12 | 0.09 | 1.50 |
| 　Cut | 0.032 | 0.6% | 0.57 | 0.78 | 15.77 |
| 　Debris | 0.005 | 0.1% | 0.04 | 0.04 | 0.25 |
| 　WeaponClash | 0.744 | 14.2% | 8.20 | 10.66 | 26.82 |
| 　ClashAfter | 0.003 | 0.1% | 0.06 | 0.09 | 1.02 |
| 　ClashPush | 0.019 | 0.4% | 0.06 | 0.03 | 1.80 |
| 　ContactSelf | 1.272 | 24.2% | 1.30 | 0.71 | 9.75 |
| 　ContactOther | 1.345 | 25.6% | 9.78 | 10.21 | 19.06 |
| 　ContactRepass | 0.243 | 4.6% | 1.35 | 1.24 | 5.28 |
| 　ContactClash | 0.699 | 13.3% | 8.03 | 10.49 | 26.39 |
| Disconnect | 0.004 | 0.1% | 0.09 | 0.08 | 1.50 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 0.59 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.18 |
| FighterSplit | 0.049 | 0.9% | 0.50 | 0.84 | 17.77 |
| After | 0.007 | 0.1% | 0.04 | 0.05 | 0.54 |
| PostStep | 0.047 | 0.9% | 2.31 | 4.55 | 107.92 |
| 　PostDebris | 0.022 | 0.4% | 0.04 | 0.03 | 0.19 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.023 | 0.4% | 2.25 | 4.50 | 107.92 |
| 　KernelPrepare | 1.823 | 34.7% | 7.16 | 7.47 | 19.59 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.05 | 0.17 |
| 　KernelBlow | 1.229 | 23.4% | 9.52 | 11.55 | 24.58 |
| 　FinishReplay | 0.005 | 0.1% | 0.13 | 0.03 | 4.59 |
| 　KernelPrepareMiss | 1.514 | 28.8% | 5.78 | 6.21 | 16.95 |
| 　KernelBlowMiss | 0.164 | 3.1% | 2.29 | 3.60 | 12.33 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 8.6 / 8.2 | 10.2 / 4.5 | 7% | 1.272 / 0.71 | 3% |
| 相手の体（最初の掃き） | 26.9 / 20.5 | 9.7 / 30.7 | 49% | 1.345 / 10.21 | 45% |
| 掃き直し（2 回目以降） | 1.8 / 2.7 | 2.8 / 8.7 | 14% | 0.243 / 1.24 | 5% |
| 武器どうし | 33.9 / 19.5 | 4.7 / 19.0 | 30% | 0.699 / 10.49 | 46% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 27 / 76、Candidates 31471 / 108243、ScanSamples 126 / 438、ChunksTested 215 / 695、BridgeCells 0 / 0、FilledRebuildCells 2889 / 91652、BeamRebuildCells 395 / 17738、DistanceRebuildCells 332 / 10428、ChunksCleared 195 / 979、NearSweepsSelf 10 / 6、NearSweepsOther 10 / 36、NearSweepsRepass 3 / 12、NearSweepsClash 5 / 21、CallsSelf 9 / 9、CallsOther 27 / 25、CallsRepass 2 / 4、CallsClash 34 / 23

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.32 s: **109.9**（破片 0、GC0 7）: PostStep 107.9・PostRound 107.9・Weapons 1.1・ContactSelf 1.0・SweepRun 1.0・RunCut 0.9・KernelPrepare 0.8・KernelPrepareMiss 0.7・Bepu 0.5
- 種 1 の 1.82 s: **46.3**（破片 0、GC0 0）: Weapons 35.0・SweepRun 31.4・RunCut 31.0・KernelBlow 23.1・WeaponClash 19.7・ContactClash 19.6・ContactOther 13.7・KernelBlowMiss 9.8・Bepu 8.9・KernelPrepare 7.8・KernelPrepareMiss 6.2・Snap 1.6・Control 1.4・DriveFighter 1.1・ApplyControl 1.0・SnapFind 0.9・SweepSetup 0.8・FighterStanding 0.8・ContactRepass 0.7・SnapStiffness 0.7・After 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 1.90 s: **42.0**（破片 0、GC0 0）: Weapons 38.5・SweepRun 35.0・RunCut 34.9・KernelBlow 24.6・WeaponClash 17.6・ContactClash 17.5・ContactOther 16.1・KernelPrepare 10.2・KernelPrepareMiss 8.5・KernelBlowMiss 5.8・ContactRepass 3.5・Bepu 1.6・Control 1.6・Snap 1.3・DriveFighter 1.2・ApplyControl 1.1・SnapFind 1.1・SweepSetup 1.0・FighterStanding 0.8・ContactSelf 0.4
- 種 1 の 24.62 s: **40.3**（破片 1、GC0 1）: FighterSplit 17.8・Weapons 12.3・SweepRun 10.9・RunCut 10.5・Control 8.1・DriveFighter 7.9・KernelPrepare 6.4・KernelPrepareMiss 5.6・ContactOther 5.1・KernelBlow 4.0・ContactSelf 2.5・ContactRepass 2.5・Bepu 1.9・WeaponClash 1.9・ContactClash 1.8・ApplyControl 1.0・KernelBlowMiss 0.8・FighterStanding 0.7・SweepSetup 0.7・RunMass 0.4
- 種 1 の 1.78 s: **37.9**（破片 0、GC0 1）: Weapons 33.9・SweepRun 28.4・RunCut 28.0・KernelBlow 21.1・WeaponClash 17.2・ContactClash 16.9・ContactOther 15.6・KernelBlowMiss 12.3・KernelPrepare 6.7・KernelPrepareMiss 5.9・SweepSetup 2.0・Bepu 1.8・Control 1.8・Snap 1.5・DriveFighter 1.3・ApplyControl 1.2・SnapStiffness 0.9・FighterStanding 0.9・SnapFind 0.5・Perception 0.4・Bend 0.3・Cut 0.3
- 種 1 の 1.77 s: **37.7**（破片 0、GC0 0）: Weapons 32.5・SweepRun 28.9・RunCut 28.8・WeaponClash 26.8・ContactClash 26.4・KernelBlow 23.2・KernelBlowMiss 5.3・KernelPrepare 5.3・ContactOther 5.0・KernelPrepareMiss 4.0・Bepu 3.3・Control 1.5・Snap 1.3・DriveFighter 1.1・ApplyControl 1.1・SweepSetup 1.0・SnapStiffness 0.8・FighterStanding 0.8・SnapFind 0.5
- 種 1 の 1.80 s: **36.6**（破片 0、GC0 0）: Weapons 33.3・SweepRun 30.3・RunCut 30.0・KernelBlow 21.4・WeaponClash 19.3・ContactClash 19.1・ContactOther 11.5・KernelPrepare 8.5・KernelBlowMiss 8.0・KernelPrepareMiss 7.4・ContactRepass 1.7・Bepu 1.5・Control 1.5・DriveFighter 1.1・ApplyControl 1.0・Snap 1.0・FighterStanding 0.8・SweepSetup 0.8・SnapStiffness 0.5・SnapFind 0.5
- 種 1 の 1.88 s: **34.3**（破片 0、GC0 0）: Weapons 31.1・SweepRun 27.5・RunCut 27.4・ContactOther 19.1・KernelBlow 18.0・KernelPrepare 9.3・WeaponClash 8.6・ContactClash 8.5・KernelPrepareMiss 7.7・KernelBlowMiss 5.1・ContactRepass 2.4・Snap 1.6・Bepu 1.5・Control 1.4・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.9・SweepSetup 0.9・FighterStanding 0.7・SnapStiffness 0.7
- 種 1 の 1.92 s: **32.1**（破片 0、GC0 0）: Weapons 28.7・SweepRun 25.8・RunCut 25.7・KernelBlow 15.4・ContactOther 14.8・KernelPrepare 10.2・WeaponClash 9.5・ContactClash 9.4・KernelPrepareMiss 9.1・KernelBlowMiss 7.6・ContactRepass 3.2・Control 1.5・Bepu 1.5・DriveFighter 1.2・ApplyControl 1.1・SweepSetup 1.0・FighterStanding 0.8・Snap 0.6・ContactSelf 0.5・SnapFind 0.5
- 種 1 の 24.67 s: **30.3**（破片 1、GC0 0）: FistHits 18.8・Weapons 9.4・SweepRun 8.1・RunCut 7.9・KernelPrepare 5.5・KernelPrepareMiss 5.2・ContactOther 4.6・KernelBlow 2.4・WeaponClash 2.1・ContactClash 2.1・ContactRepass 1.7・Bepu 0.9・Control 0.8・ContactSelf 0.7・SweepSetup 0.7・KernelBlowMiss 0.6・DriveFighter 0.4・ApplyControl 0.4・Perception 0.4

