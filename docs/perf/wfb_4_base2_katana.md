## perf katana（2026-12-01 07:50、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.7 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.18 | 1.71 | 10.73 | 16.24 | 106.56 | 0.9% | 433 / 5 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.481 | 15.1% | 1.60 | 1.95 | 11.01 |
| 　Perception | 0.122 | 3.8% | 0.49 | 0.69 | 9.61 |
| 　BotRead | 0.019 | 0.6% | 0.07 | 0.06 | 0.75 |
| 　DriveFighter | 0.325 | 10.2% | 1.00 | 1.16 | 10.48 |
| 　ApplyControl | 0.316 | 9.9% | 0.97 | 1.14 | 10.47 |
| 　FighterStamina | 0.049 | 1.5% | 0.12 | 0.11 | 0.41 |
| 　FighterStanding | 0.208 | 6.5% | 0.56 | 0.52 | 1.56 |
| 　FighterDown | 0.027 | 0.9% | 0.22 | 0.43 | 10.27 |
| 　ControlTail | 0.011 | 0.3% | 0.03 | 0.03 | 0.25 |
| PreBepu | 0.020 | 0.6% | 0.05 | 0.05 | 0.43 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.27 |
| Bepu | 0.582 | 18.3% | 2.45 | 3.21 | 13.97 |
| CanvasImpacts | 0.013 | 0.4% | 0.03 | 0.03 | 8.68 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.11 |
| Weapons | 1.982 | 62.3% | 14.88 | 15.98 | 24.36 |
| 　MayTouch | 0.044 | 1.4% | 0.07 | 0.07 | 0.21 |
| 　SweepSetup | 0.144 | 4.5% | 0.66 | 0.84 | 9.87 |
| 　SetupRelative | 0.039 | 1.2% | 0.10 | 0.09 | 0.17 |
| 　SetupFar | 0.025 | 0.8% | 0.09 | 0.08 | 0.25 |
| 　SweepRun | 1.566 | 49.2% | 12.40 | 12.97 | 23.10 |
| 　RunCut | 1.525 | 47.9% | 12.06 | 12.61 | 22.44 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.032 | 1.0% | 0.30 | 0.32 | 2.07 |
| 　Snap | 0.095 | 3.0% | 1.03 | 1.38 | 15.20 |
| 　SnapStiffness | 0.017 | 0.5% | 0.55 | 0.95 | 15.11 |
| 　SnapFind | 0.076 | 2.4% | 0.47 | 0.41 | 1.05 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.26 |
| 　Bend | 0.006 | 0.2% | 0.10 | 0.12 | 1.46 |
| 　Cut | 0.020 | 0.6% | 0.21 | 0.18 | 2.16 |
| 　Debris | 0.004 | 0.1% | 0.10 | 0.14 | 1.97 |
| 　WeaponClash | 0.506 | 15.9% | 5.69 | 6.23 | 16.25 |
| 　ClashAfter | 0.003 | 0.1% | 0.08 | 0.12 | 1.92 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.09 |
| 　ContactSelf | 0.460 | 14.5% | 0.64 | 0.62 | 7.92 |
| 　ContactOther | 0.777 | 24.4% | 7.30 | 7.94 | 20.64 |
| 　ContactRepass | 0.119 | 3.7% | 0.78 | 0.76 | 2.29 |
| 　ContactClash | 0.488 | 15.3% | 5.57 | 6.07 | 15.96 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.23 | 4.76 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.040 | 1.2% | 0.19 | 0.20 | 7.84 |
| After | 0.006 | 0.2% | 0.03 | 0.04 | 0.51 |
| PostStep | 0.048 | 1.5% | 2.25 | 4.45 | 105.33 |
| 　PostDebris | 0.023 | 0.7% | 0.05 | 0.05 | 0.20 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.023 | 0.7% | 2.20 | 4.39 | 105.33 |
| 　KernelPrepare | 0.810 | 25.4% | 4.93 | 4.69 | 9.98 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.05 |
| 　KernelBlow | 0.704 | 22.1% | 7.07 | 7.85 | 18.15 |
| 　FinishReplay | 0.002 | 0.1% | 0.03 | 0.03 | 0.27 |
| 　KernelPrepareMiss | 0.643 | 20.2% | 3.78 | 3.71 | 8.75 |
| 　KernelBlowMiss | 0.114 | 3.6% | 0.66 | 0.70 | 1.99 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.6 | 2.8 / 2.3 | 3% | 0.460 / 0.62 | 4% |
| 相手の体（最初の掃き） | 15.8 / 16.8 | 7.1 / 37.7 | 55% | 0.777 / 7.94 | 52% |
| 掃き直し（2 回目以降） | 1.2 / 2.6 | 2.0 / 11.9 | 17% | 0.119 / 0.76 | 5% |
| 武器どうし | 12.1 / 12.5 | 4.0 / 17.1 | 25% | 0.488 / 6.07 | 39% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 72、Candidates 11120 / 67504、ScanSamples 182 / 852、ChunksTested 208 / 1149、BridgeCells 0 / 0、FilledRebuildCells 825 / 32812、BeamRebuildCells 310 / 8294、DistanceRebuildCells 270 / 3678、ChunksCleared 274 / 2259、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 39、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 18、CallsRepass 1 / 3、CallsClash 12 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **106.6**（破片 0、GC0 8）: PostStep 105.3・PostRound 105.3・Bepu 0.5・Weapons 0.4・ContactSelf 0.3
- 種 1 の 1.82 s: **34.4**（破片 0、GC0 0）: Weapons 21.9・SweepRun 19.3・RunCut 18.9・ContactOther 11.4・KernelPrepare 10.0・Bepu 10.0・WeaponClash 9.8・ContactClash 9.6・KernelBlow 8.8・KernelPrepareMiss 8.8・Snap 1.5・Control 1.4・DriveFighter 1.1・SnapStiffness 1.1・ApplyControl 1.1・KernelBlowMiss 1.0・FighterStanding 0.8・SweepSetup 0.5・After 0.5・SnapFind 0.4・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 12.33 s: **30.3**（破片 0、GC0 1）: Weapons 23.6・WeaponClash 15.9・ContactClash 15.7・SweepRun 12.8・RunCut 12.4・SweepSetup 9.3・KernelPrepare 6.4・KernelBlow 5.9・ContactOther 5.3・KernelPrepareMiss 4.9・Disconnect 4.8・ContactRepass 1.7・Snap 1.1・KernelBlowMiss 1.0・Bepu 0.9・SnapFind 0.7・ContactSelf 0.6・Control 0.6・SnapStiffness 0.4・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 1.80 s: **28.6**（破片 0、GC0 0）: Weapons 24.1・SweepRun 20.0・RunCut 19.3・WeaponClash 16.3・KernelBlow 14.4・ContactClash 14.3・ContactOther 7.3・KernelPrepare 4.8・KernelPrepareMiss 4.1・Bepu 2.7・Debris 2.0・ClashAfter 1.9・Control 1.5・Snap 1.3・KernelBlowMiss 1.1・DriveFighter 1.1・ApplyControl 1.0・SnapStiffness 1.0・FighterStanding 0.8・RunMass 0.6・SweepSetup 0.3・Cut 0.3
- 種 2 の 1.78 s: **26.0**（破片 0、GC0 0）: Weapons 24.4・SweepRun 23.1・RunCut 22.4・ContactOther 20.6・KernelBlow 18.2・KernelPrepare 4.2・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.0・Bepu 0.8・Control 0.7・RunMass 0.6・Snap 0.4・SweepSetup 0.4・SnapFind 0.3・DriveFighter 0.3・ApplyControl 0.3・Perception 0.3
- 種 1 の 6.02 s: **25.3**（破片 0、GC0 0）: Weapons 21.7・SweepRun 18.7・RunCut 18.1・KernelBlow 15.8・ContactOther 12.5・ContactSelf 7.9・KernelPrepare 2.3・Control 1.8・KernelPrepareMiss 1.6・DriveFighter 1.1・ApplyControl 1.1・Bepu 1.0・FighterStanding 0.8・Bend 0.7・SweepSetup 0.7・Cut 0.6・FighterSplit 0.6・Perception 0.5・Snap 0.5・RunMass 0.5・KernelBlowMiss 0.5・SnapFind 0.4
- 種 1 の 13.13 s: **25.2**（破片 0、GC0 0）: Bepu 14.0・Weapons 9.5・SweepRun 8.0・RunCut 7.6・ContactOther 5.6・KernelBlow 4.1・KernelPrepare 3.4・KernelPrepareMiss 2.4・WeaponClash 2.4・ContactClash 2.3・Control 1.3・Perception 0.9・ContactRepass 0.7・Snap 0.7・KernelBlowMiss 0.6・SnapFind 0.5・ContactSelf 0.4・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 9.70 s: **23.3**（破片 0、GC0 1）: Weapons 21.0・SweepRun 19.0・RunCut 18.9・ContactOther 14.6・KernelBlow 14.1・KernelPrepare 4.7・KernelPrepareMiss 3.5・WeaponClash 3.3・ContactClash 3.2・ContactRepass 1.7・Control 1.2・ContactSelf 1.1・Bepu 0.8・Snap 0.8・KernelBlowMiss 0.8・SnapFind 0.7・DriveFighter 0.6・Perception 0.6・ApplyControl 0.6・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 1.90 s: **23.3**（破片 0、GC0 0）: Weapons 18.7・SweepRun 17.3・RunCut 17.2・ContactOther 12.2・KernelBlow 10.3・KernelPrepare 6.8・KernelPrepareMiss 5.7・WeaponClash 5.5・ContactClash 5.4・Bepu 2.9・Control 1.4・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・KernelBlowMiss 0.7・ContactRepass 0.7・Snap 0.6・SnapFind 0.5・SweepSetup 0.4
- 種 1 の 6.00 s: **22.9**（破片 0、GC0 0）: Weapons 18.7・ContactOther 15.8・SweepRun 14.9・RunCut 14.4・KernelBlow 12.1・KernelPrepare 2.2・Control 2.1・KernelPrepareMiss 1.5・DriveFighter 1.4・Bend 1.4・ApplyControl 1.3・Bepu 1.2・ContactSelf 1.0・FighterStanding 1.0・Cut 0.9・Perception 0.6・FighterSplit 0.6・Snap 0.5・ContactRepass 0.4・RunMass 0.4・SweepSetup 0.4・SnapFind 0.4

