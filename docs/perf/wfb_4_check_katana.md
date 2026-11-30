## perf katana（2026-12-01 07:44、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.5 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.76 | 2.02 | 12.12 | 20.90 | 117.55 | 2.4% | 441 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.604 | 16.1% | 2.33 | 2.85 | 16.06 |
| 　Perception | 0.158 | 4.2% | 0.70 | 1.05 | 14.33 |
| 　BotRead | 0.024 | 0.6% | 0.11 | 0.10 | 0.96 |
| 　DriveFighter | 0.403 | 10.7% | 1.45 | 1.65 | 13.42 |
| 　ApplyControl | 0.391 | 10.4% | 1.41 | 1.61 | 13.41 |
| 　FighterStamina | 0.064 | 1.7% | 0.18 | 0.18 | 0.79 |
| 　FighterStanding | 0.252 | 6.7% | 0.82 | 0.75 | 2.34 |
| 　FighterDown | 0.031 | 0.8% | 0.28 | 0.55 | 13.15 |
| 　ControlTail | 0.016 | 0.4% | 0.05 | 0.05 | 0.33 |
| PreBepu | 0.026 | 0.7% | 0.08 | 0.07 | 0.72 |
| 　Remember | 0.013 | 0.3% | 0.03 | 0.03 | 0.09 |
| Bepu | 0.722 | 19.2% | 3.26 | 3.63 | 15.02 |
| CanvasImpacts | 0.016 | 0.4% | 0.05 | 0.04 | 10.03 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.02 | 0.06 |
| Weapons | 2.263 | 60.2% | 18.23 | 19.66 | 30.12 |
| 　MayTouch | 0.052 | 1.4% | 0.10 | 0.10 | 0.28 |
| 　SweepSetup | 0.171 | 4.5% | 1.13 | 1.23 | 10.29 |
| 　SetupRelative | 0.043 | 1.1% | 0.13 | 0.12 | 0.20 |
| 　SetupFar | 0.030 | 0.8% | 0.12 | 0.11 | 2.85 |
| 　SweepRun | 1.736 | 46.2% | 13.95 | 14.93 | 25.34 |
| 　RunCut | 1.689 | 44.9% | 13.54 | 14.53 | 24.97 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　RunMass | 0.034 | 0.9% | 0.30 | 0.29 | 2.01 |
| 　Snap | 0.127 | 3.4% | 1.76 | 2.04 | 17.86 |
| 　SnapStiffness | 0.025 | 0.7% | 0.69 | 1.09 | 17.64 |
| 　SnapFind | 0.098 | 2.6% | 1.04 | 0.92 | 2.18 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.94 |
| 　Bend | 0.009 | 0.2% | 0.19 | 0.18 | 1.69 |
| 　Cut | 0.029 | 0.8% | 0.38 | 0.44 | 2.69 |
| 　Debris | 0.006 | 0.2% | 0.12 | 0.19 | 2.63 |
| 　WeaponClash | 0.586 | 15.6% | 6.62 | 7.15 | 26.95 |
| 　ClashAfter | 0.003 | 0.1% | 0.10 | 0.15 | 2.55 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 0.508 | 13.5% | 0.75 | 0.90 | 7.92 |
| 　ContactOther | 0.879 | 23.4% | 9.00 | 9.52 | 21.85 |
| 　ContactRepass | 0.131 | 3.5% | 1.01 | 1.19 | 12.90 |
| 　ContactClash | 0.563 | 15.0% | 6.44 | 6.93 | 26.77 |
| Disconnect | 0.004 | 0.1% | 0.14 | 0.25 | 5.75 |
| Kicks | 0.002 | 0.1% | 0.01 | 0.01 | 0.33 |
| Elbows | 0.002 | 0.1% | 0.01 | 0.00 | 0.36 |
| FighterSplit | 0.050 | 1.3% | 0.21 | 0.23 | 9.06 |
| After | 0.008 | 0.2% | 0.05 | 0.05 | 0.53 |
| PostStep | 0.053 | 1.4% | 2.50 | 4.90 | 116.29 |
| 　PostDebris | 0.025 | 0.7% | 0.07 | 0.05 | 0.67 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.002 | 0.0% | 0.01 | 0.00 | 0.03 |
| 　PostRound | 0.025 | 0.7% | 2.43 | 4.85 | 116.29 |
| 　KernelPrepare | 0.874 | 23.2% | 5.37 | 5.46 | 20.73 |
| 　KernelPose | 0.005 | 0.1% | 0.04 | 0.04 | 0.14 |
| 　KernelBlow | 0.801 | 21.3% | 8.07 | 8.97 | 19.04 |
| 　FinishReplay | 0.004 | 0.1% | 0.06 | 0.06 | 0.13 |
| 　KernelPrepareMiss | 0.695 | 18.5% | 4.15 | 4.35 | 20.28 |
| 　KernelBlowMiss | 0.124 | 3.3% | 0.63 | 0.69 | 1.99 |
| （枠の外） | 0.006 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.8 | 2.8 / 2.5 | 4% | 0.508 / 0.90 | 5% |
| 相手の体（最初の掃き） | 15.8 / 17.0 | 7.1 / 30.0 | 52% | 0.879 / 9.52 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 3.0 | 2.0 / 8.5 | 15% | 0.131 / 1.19 | 6% |
| 武器どうし | 12.1 / 9.6 | 4.0 / 16.4 | 29% | 0.563 / 6.93 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 61、Candidates 11120 / 56387、ScanSamples 182 / 639、ChunksTested 208 / 992、BridgeCells 0 / 0、FilledRebuildCells 825 / 24308、BeamRebuildCells 310 / 7863、DistanceRebuildCells 270 / 7115、ChunksCleared 274 / 1744、NearSweepsSelf 3 / 2、NearSweepsOther 7 / 32、NearSweepsRepass 2 / 10、NearSweepsClash 4 / 17、CallsSelf 3 / 3、CallsOther 16 / 17、CallsRepass 1 / 3、CallsClash 12 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **117.5**（破片 0、GC0 8）: PostStep 116.3・PostRound 116.3・Bepu 0.5・Weapons 0.4・ContactSelf 0.4
- 種 1 の 1.82 s: **35.5**（破片 0、GC0 0）: Weapons 21.1・SweepRun 17.3・RunCut 16.8・WeaponClash 11.9・ContactClash 11.7・Bepu 11.6・KernelBlow 10.3・ContactOther 7.9・KernelPrepare 6.4・KernelPrepareMiss 5.2・Snap 2.3・Control 1.6・DriveFighter 1.3・SnapStiffness 1.2・ApplyControl 1.2・SnapFind 1.1・KernelBlowMiss 1.0・FighterStanding 0.9・ContactRepass 0.7・SweepSetup 0.6・After 0.5・FighterSplit 0.5・RunMass 0.4
- 種 1 の 0.77 s: **33.4**（破片 0、GC0 1）: Weapons 27.3・WeaponClash 26.9・ContactClash 26.8・Snap 17.9・SnapStiffness 17.6・SweepRun 8.7・RunCut 8.6・KernelPrepare 7.7・KernelPrepareMiss 7.6・Bepu 2.9・Control 2.8・DriveFighter 2.1・ApplyControl 2.0・FighterStanding 1.5・KernelBlow 0.9・KernelBlowMiss 0.5・Perception 0.3・FighterStamina 0.3
- 種 1 の 12.33 s: **32.9**（破片 0、GC0 1）: Weapons 25.0・WeaponClash 16.9・ContactClash 16.8・SweepRun 13.1・RunCut 12.6・SweepSetup 10.3・KernelPrepare 6.4・KernelBlow 6.1・Disconnect 5.8・ContactOther 5.6・KernelPrepareMiss 5.0・ContactRepass 1.6・Snap 1.2・KernelBlowMiss 1.0・Bepu 1.0・Control 0.7・SnapFind 0.7・ContactSelf 0.6・SnapStiffness 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4
- 種 1 の 19.10 s: **32.7**（破片 0、GC0 1）: Weapons 30.1・SweepRun 25.3・RunCut 25.0・KernelPrepare 20.7・KernelPrepareMiss 20.3・ContactRepass 12.9・ContactOther 9.4・WeaponClash 7.1・ContactClash 7.0・SweepSetup 4.1・KernelBlow 4.0・Bepu 1.2・KernelBlowMiss 1.1・Control 0.8・FighterSplit 0.5・DriveFighter 0.5・ApplyControl 0.5・ContactSelf 0.4・FighterStanding 0.3・RunMass 0.3
- 種 1 の 1.80 s: **32.0**（破片 0、GC0 1）: Weapons 26.6・SweepRun 20.1・RunCut 19.4・WeaponClash 16.2・KernelBlow 13.9・ContactClash 13.5・ContactOther 9.5・KernelPrepare 5.3・KernelPrepareMiss 4.6・Bepu 3.1・Debris 2.6・ClashAfter 2.5・Snap 1.9・Control 1.9・DriveFighter 1.3・ApplyControl 1.3・KernelBlowMiss 1.2・SnapStiffness 1.2・FighterStanding 0.9・SweepSetup 0.9・SnapFind 0.7・RunMass 0.6・Cut 0.6・Perception 0.3
- 種 1 の 4.98 s: **29.8**（破片 0、GC0 1）: Control 16.1・Perception 14.3・Weapons 12.3・SweepRun 9.8・RunCut 8.6・ContactOther 8.2・KernelBlow 5.7・KernelPrepare 2.8・KernelPrepareMiss 2.2・ContactSelf 1.5・WeaponClash 1.3・ContactClash 1.2・RunMass 1.1・DriveFighter 1.1・ApplyControl 1.1・Bepu 1.0・Snap 1.0・SnapFind 0.8・FighterStanding 0.7・BotRead 0.6・Cut 0.5・ContactRepass 0.4・SweepSetup 0.4
- 種 2 の 5.17 s: **28.9**（破片 0、GC0 0）: Bepu 15.0・Control 13.6・DriveFighter 13.4・ApplyControl 13.4・FighterDown 13.2
- 種 1 の 6.02 s: **28.1**（破片 0、GC0 0）: Weapons 24.8・SweepRun 20.8・RunCut 20.1・KernelBlow 18.0・ContactOther 15.4・ContactSelf 7.9・KernelPrepare 2.0・Control 1.5・KernelPrepareMiss 1.3・Snap 1.1・Bend 1.0・Bepu 1.0・SnapFind 0.9・DriveFighter 0.8・ApplyControl 0.8・Cut 0.8・SweepSetup 0.7・FighterSplit 0.6・Perception 0.6・FighterStanding 0.5・RunMass 0.5・KernelBlowMiss 0.4
- 種 2 の 1.78 s: **28.1**（破片 0、GC0 0）: Weapons 26.0・SweepRun 24.4・RunCut 23.7・ContactOther 21.8・KernelBlow 19.0・KernelPrepare 4.5・KernelPrepareMiss 3.9・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.9・ContactRepass 1.2・Control 0.9・Bepu 0.9・RunMass 0.6・DriveFighter 0.5・ApplyControl 0.5・Snap 0.5・SweepSetup 0.4・Perception 0.4・SnapFind 0.4・Cut 0.3・FighterStanding 0.3

