## perf katana（2026-12-01 01:18、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.1 s。物理 110・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.27 | 1.74 | 11.14 | 18.31 | 110.04 | 1.5% | 431 / 1 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.492 | 15.0% | 1.93 | 2.49 | 11.53 |
| 　Perception | 0.126 | 3.9% | 0.56 | 0.83 | 10.04 |
| 　BotRead | 0.021 | 0.6% | 0.11 | 0.11 | 0.78 |
| 　DriveFighter | 0.331 | 10.1% | 1.23 | 1.50 | 10.76 |
| 　ApplyControl | 0.321 | 9.8% | 1.20 | 1.48 | 10.76 |
| 　FighterStamina | 0.051 | 1.6% | 0.16 | 0.18 | 0.69 |
| 　FighterStanding | 0.210 | 6.4% | 0.71 | 0.75 | 1.52 |
| 　FighterDown | 0.028 | 0.8% | 0.22 | 0.44 | 10.54 |
| 　ControlTail | 0.012 | 0.4% | 0.04 | 0.04 | 0.23 |
| PreBepu | 0.019 | 0.6% | 0.05 | 0.05 | 0.51 |
| 　Remember | 0.009 | 0.3% | 0.02 | 0.02 | 0.07 |
| Bepu | 0.585 | 17.9% | 2.53 | 3.34 | 13.09 |
| CanvasImpacts | 0.012 | 0.4% | 0.03 | 0.03 | 8.90 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.28 |
| Weapons | 2.059 | 62.9% | 16.08 | 16.93 | 25.64 |
| 　MayTouch | 0.045 | 1.4% | 0.07 | 0.07 | 0.26 |
| 　SweepSetup | 0.147 | 4.5% | 1.04 | 1.02 | 10.56 |
| 　SetupRelative | 0.039 | 1.2% | 0.10 | 0.09 | 0.29 |
| 　SetupFar | 0.026 | 0.8% | 0.11 | 0.12 | 0.32 |
| 　SweepRun | 1.612 | 49.2% | 12.79 | 13.24 | 23.13 |
| 　RunCut | 1.570 | 47.9% | 12.46 | 12.87 | 22.46 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.00 | 0.02 |
| 　RunMass | 0.032 | 1.0% | 0.27 | 0.30 | 2.30 |
| 　Snap | 0.112 | 3.4% | 1.38 | 1.71 | 17.28 |
| 　SnapStiffness | 0.019 | 0.6% | 0.61 | 1.03 | 17.06 |
| 　SnapFind | 0.090 | 2.7% | 0.75 | 0.66 | 1.58 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.37 |
| 　Bend | 0.007 | 0.2% | 0.10 | 0.14 | 1.45 |
| 　Cut | 0.024 | 0.7% | 0.21 | 0.23 | 2.12 |
| 　Debris | 0.005 | 0.2% | 0.10 | 0.16 | 2.09 |
| 　WeaponClash | 0.529 | 16.2% | 6.21 | 6.77 | 25.39 |
| 　ClashAfter | 0.003 | 0.1% | 0.08 | 0.13 | 2.03 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 0.477 | 14.6% | 0.66 | 0.72 | 7.21 |
| 　ContactOther | 0.805 | 24.6% | 7.87 | 8.26 | 20.76 |
| 　ContactRepass | 0.119 | 3.6% | 0.84 | 0.66 | 2.65 |
| 　ContactClash | 0.511 | 15.6% | 6.08 | 6.60 | 25.27 |
| Disconnect | 0.003 | 0.1% | 0.14 | 0.24 | 5.52 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| FighterSplit | 0.042 | 1.3% | 0.24 | 0.17 | 8.85 |
| After | 0.006 | 0.2% | 0.04 | 0.05 | 0.50 |
| PostStep | 0.047 | 1.4% | 2.33 | 4.60 | 108.82 |
| 　PostDebris | 0.022 | 0.7% | 0.05 | 0.05 | 0.27 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.15 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostRound | 0.023 | 0.7% | 2.27 | 4.54 | 108.82 |
| 　KernelPrepare | 0.812 | 24.8% | 5.18 | 4.82 | 7.75 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelBlow | 0.746 | 22.8% | 7.22 | 7.99 | 18.16 |
| 　FinishReplay | 0.003 | 0.1% | 0.03 | 0.04 | 0.55 |
| 　KernelPrepareMiss | 0.645 | 19.7% | 4.08 | 3.83 | 7.35 |
| 　KernelBlowMiss | 0.116 | 3.5% | 0.61 | 0.68 | 2.02 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.8 / 2.7 | 2.8 / 2.2 | 3% | 0.477 / 0.72 | 4% |
| 相手の体（最初の掃き） | 15.8 / 16.1 | 7.1 / 34.4 | 55% | 0.805 / 8.26 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 2.3 | 2.0 / 8.8 | 14% | 0.119 / 0.66 | 4% |
| 武器どうし | 12.1 / 10.7 | 4.0 / 17.1 | 27% | 0.511 / 6.60 | 41% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 72、Candidates 11120 / 67095、ScanSamples 182 / 824、ChunksTested 208 / 984、BridgeCells 0 / 0、FilledRebuildCells 825 / 35498、BeamRebuildCells 310 / 8156、DistanceRebuildCells 270 / 7156、ChunksCleared 274 / 1999、NearSweepsSelf 3 / 2、NearSweepsOther 7 / 38、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 17、CallsRepass 1 / 3、CallsClash 12 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **110.0**（破片 0、GC0 6）: PostStep 108.8・PostRound 108.8・Bepu 0.5・Weapons 0.4・ContactSelf 0.3
- 種 1 の 1.82 s: **32.7**（破片 0、GC0 0）: Weapons 19.5・SweepRun 15.7・RunCut 15.3・WeaponClash 11.1・ContactClash 10.9・Bepu 10.0・KernelBlow 9.5・ContactOther 7.6・KernelPrepare 5.7・KernelPrepareMiss 4.5・Snap 2.4・Control 2.2・DriveFighter 1.7・ApplyControl 1.7・SnapStiffness 1.3・FighterStanding 1.3・SnapFind 1.0・KernelBlowMiss 1.0・SweepSetup 0.7・After 0.5・ContactRepass 0.4・FighterSplit 0.4・RunMass 0.3
- 種 1 の 12.33 s: **31.8**（破片 0、GC0 1）: Weapons 24.4・WeaponClash 16.8・ContactClash 16.6・SweepRun 13.2・RunCut 12.7・SweepSetup 9.7・KernelPrepare 6.4・KernelBlow 6.3・Disconnect 5.5・ContactOther 5.3・KernelPrepareMiss 4.9・ContactRepass 1.6・Snap 1.1・KernelBlowMiss 1.0・Bepu 0.9・SnapFind 0.7・Control 0.6・ContactSelf 0.6・SnapStiffness 0.4・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4
- 種 1 の 0.77 s: **30.9**（破片 0、GC0 1）: Weapons 25.6・WeaponClash 25.4・ContactClash 25.3・Snap 17.3・SnapStiffness 17.1・SweepRun 7.8・RunCut 7.8・KernelPrepare 7.2・KernelPrepareMiss 7.1・Control 2.5・Bepu 2.5・DriveFighter 1.9・ApplyControl 1.8・FighterStanding 1.4・KernelBlow 0.5・Perception 0.3
- 種 1 の 1.80 s: **29.1**（破片 0、GC0 0）: Weapons 23.7・SweepRun 18.6・RunCut 17.9・WeaponClash 14.8・KernelBlow 12.9・ContactClash 12.7・ContactOther 8.2・KernelPrepare 4.9・KernelPrepareMiss 4.2・Bepu 2.8・Control 2.1・Debris 2.1・ClashAfter 2.0・Snap 1.7・DriveFighter 1.5・ApplyControl 1.5・KernelBlowMiss 1.2・FighterStanding 1.1・SnapStiffness 1.1・SnapFind 0.6・RunMass 0.6・Cut 0.4・SweepSetup 0.4・Perception 0.4
- 種 1 の 2.05 s: **28.0**（破片 0、GC0 0）: Weapons 21.8・SweepRun 14.4・RunCut 14.3・ContactOther 12.1・KernelPrepare 7.8・WeaponClash 7.5・ContactClash 7.4・KernelBlow 6.4・KernelPrepareMiss 6.3・SweepSetup 4.6・Bepu 3.0・Control 2.7・DriveFighter 1.9・ApplyControl 1.9・Snap 1.4・ContactRepass 1.4・FighterStanding 1.4・SnapFind 1.2・KernelBlowMiss 0.8・Perception 0.5
- 種 1 の 6.02 s: **27.8**（破片 0、GC0 0）: Weapons 24.2・SweepRun 20.2・RunCut 19.6・KernelBlow 17.5・ContactOther 15.9・ContactSelf 6.8・KernelPrepare 2.0・Control 1.7・KernelPrepareMiss 1.3・Bend 1.0・Snap 1.0・Bepu 1.0・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.9・Cut 0.7・FighterStanding 0.7・SweepSetup 0.6・FighterSplit 0.6・Perception 0.6・RunMass 0.5・KernelBlowMiss 0.4
- 種 2 の 1.78 s: **26.3**（破片 0、GC0 0）: Weapons 24.5・SweepRun 23.1・RunCut 22.5・ContactOther 20.8・KernelBlow 18.2・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SnapFind 0.4・SweepSetup 0.4・Perception 0.3
- 種 1 の 1.90 s: **25.7**（破片 0、GC0 0）: Weapons 20.4・SweepRun 18.1・RunCut 18.1・ContactOther 13.4・KernelBlow 11.2・KernelPrepare 6.8・WeaponClash 6.0・ContactClash 5.9・KernelPrepareMiss 5.6・Bepu 2.9・Control 2.1・DriveFighter 1.5・ApplyControl 1.5・Snap 1.2・FighterStanding 1.1・SnapFind 1.0・KernelBlowMiss 0.7・ContactRepass 0.6・SweepSetup 0.5・Perception 0.4
- 種 1 の 13.13 s: **24.7**（破片 0、GC0 1）: Bepu 13.1・Weapons 9.8・SweepRun 7.9・RunCut 7.5・ContactOther 5.6・KernelBlow 4.2・KernelPrepare 3.3・WeaponClash 2.3・KernelPrepareMiss 2.3・ContactClash 2.3・Control 1.5・Perception 1.0・ContactRepass 0.9・Snap 0.6・SweepSetup 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.4・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4

