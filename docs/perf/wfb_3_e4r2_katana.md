## perf katana（2026-12-01 01:19、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 17.0 s。物理 110・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.44 | 1.89 | 11.18 | 19.00 | 109.91 | 1.6% | 431 / 1 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.532 | 15.4% | 1.77 | 2.22 | 12.60 |
| 　Perception | 0.139 | 4.0% | 0.55 | 0.76 | 11.37 |
| 　BotRead | 0.021 | 0.6% | 0.09 | 0.09 | 1.10 |
| 　DriveFighter | 0.356 | 10.3% | 1.09 | 1.33 | 10.97 |
| 　ApplyControl | 0.345 | 10.0% | 1.06 | 1.31 | 10.95 |
| 　FighterStamina | 0.056 | 1.6% | 0.13 | 0.14 | 2.28 |
| 　FighterStanding | 0.222 | 6.4% | 0.61 | 0.62 | 1.83 |
| 　FighterDown | 0.029 | 0.8% | 0.22 | 0.45 | 10.65 |
| 　ControlTail | 0.012 | 0.4% | 0.03 | 0.03 | 0.27 |
| PreBepu | 0.022 | 0.6% | 0.05 | 0.05 | 0.46 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.22 |
| Bepu | 0.626 | 18.2% | 2.06 | 3.00 | 13.19 |
| CanvasImpacts | 0.013 | 0.4% | 0.03 | 0.03 | 10.36 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.02 | 0.22 |
| Weapons | 2.135 | 62.0% | 17.93 | 18.86 | 34.01 |
| 　MayTouch | 0.049 | 1.4% | 0.12 | 0.12 | 0.21 |
| 　SweepSetup | 0.153 | 4.4% | 0.77 | 0.98 | 10.31 |
| 　SetupRelative | 0.040 | 1.2% | 0.11 | 0.10 | 0.35 |
| 　SetupFar | 0.028 | 0.8% | 0.13 | 0.14 | 0.38 |
| 　SweepRun | 1.665 | 48.4% | 14.68 | 15.18 | 28.15 |
| 　RunCut | 1.621 | 47.1% | 14.39 | 14.86 | 27.45 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.033 | 1.0% | 0.22 | 0.25 | 1.78 |
| 　Snap | 0.111 | 3.2% | 1.41 | 1.68 | 18.15 |
| 　SnapStiffness | 0.021 | 0.6% | 0.65 | 1.04 | 17.94 |
| 　SnapFind | 0.087 | 2.5% | 0.75 | 0.63 | 1.63 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 4.58 |
| 　Bend | 0.008 | 0.2% | 0.11 | 0.10 | 1.47 |
| 　Cut | 0.026 | 0.8% | 0.23 | 0.18 | 2.13 |
| 　Debris | 0.005 | 0.2% | 0.10 | 0.15 | 2.17 |
| 　WeaponClash | 0.553 | 16.1% | 6.95 | 7.89 | 20.89 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.13 | 2.10 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.18 |
| 　ContactSelf | 0.492 | 14.3% | 0.79 | 0.65 | 6.73 |
| 　ContactOther | 0.830 | 24.1% | 8.55 | 8.88 | 21.13 |
| 　ContactRepass | 0.119 | 3.5% | 1.01 | 0.87 | 3.07 |
| 　ContactClash | 0.532 | 15.5% | 6.80 | 7.70 | 20.74 |
| Disconnect | 0.003 | 0.1% | 0.11 | 0.20 | 4.80 |
| Kicks | 0.002 | 0.1% | 0.01 | 0.01 | 0.25 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.046 | 1.3% | 0.16 | 0.18 | 9.97 |
| After | 0.007 | 0.2% | 0.04 | 0.05 | 0.57 |
| PostStep | 0.047 | 1.4% | 2.32 | 4.57 | 108.48 |
| 　PostDebris | 0.021 | 0.6% | 0.05 | 0.04 | 0.21 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　PostRound | 0.023 | 0.7% | 2.26 | 4.52 | 108.48 |
| 　KernelPrepare | 0.811 | 23.6% | 5.07 | 4.75 | 8.14 |
| 　KernelPose | 0.004 | 0.1% | 0.04 | 0.04 | 0.08 |
| 　KernelBlow | 0.799 | 23.2% | 9.23 | 10.02 | 22.31 |
| 　FinishReplay | 0.004 | 0.1% | 0.04 | 0.04 | 0.10 |
| 　KernelPrepareMiss | 0.643 | 18.7% | 4.00 | 3.81 | 7.00 |
| 　KernelBlowMiss | 0.130 | 3.8% | 1.72 | 2.21 | 5.40 |
| （枠の外） | 0.006 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.8 / 2.5 | 2.8 / 1.5 | 2% | 0.492 / 0.65 | 4% |
| 相手の体（最初の掃き） | 15.8 / 15.0 | 7.1 / 35.2 | 55% | 0.830 / 8.88 | 49% |
| 掃き直し（2 回目以降） | 1.2 / 2.3 | 2.0 / 9.5 | 15% | 0.119 / 0.87 | 5% |
| 武器どうし | 12.1 / 9.4 | 4.0 / 17.9 | 28% | 0.532 / 7.70 | 43% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 71、Candidates 11120 / 66179、ScanSamples 182 / 880、ChunksTested 208 / 1069、BridgeCells 0 / 0、FilledRebuildCells 825 / 14199、BeamRebuildCells 310 / 8212、DistanceRebuildCells 270 / 3801、ChunksCleared 274 / 2333、NearSweepsSelf 3 / 2、NearSweepsOther 7 / 37、NearSweepsRepass 2 / 12、NearSweepsClash 4 / 19、CallsSelf 3 / 3、CallsOther 16 / 16、CallsRepass 1 / 3、CallsClash 12 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **109.9**（破片 0、GC0 7）: PostStep 108.5・PostRound 108.5・Bepu 0.6・Weapons 0.5・ContactSelf 0.4・Control 0.4・SweepRun 0.3・RunCut 0.3
- 種 1 の 1.82 s: **39.9**（破片 0、GC0 0）: Weapons 28.1・SweepRun 23.8・RunCut 23.4・KernelBlow 17.2・WeaponClash 16.3・ContactClash 16.0・ContactOther 10.7・Bepu 9.2・KernelPrepare 6.1・KernelPrepareMiss 4.8・KernelBlowMiss 4.5・Snap 2.4・Control 1.4・SnapStiffness 1.3・DriveFighter 1.1・ApplyControl 1.1・SnapFind 1.0・SweepSetup 0.8・FighterStanding 0.8・After 0.6・ContactRepass 0.6・FighterSplit 0.4・RunMass 0.4
- 種 1 の 1.80 s: **37.4**（破片 0、GC0 1）: Weapons 34.0・SweepRun 28.1・RunCut 27.5・KernelBlow 22.3・WeaponClash 20.8・ContactClash 18.6・ContactOther 12.4・KernelBlowMiss 5.4・KernelPrepare 5.0・KernelPrepareMiss 4.3・Debris 2.2・ClashAfter 2.1・Snap 1.8・Bepu 1.6・Control 1.5・SnapStiffness 1.1・DriveFighter 1.1・ApplyControl 1.0・SweepSetup 0.9・FighterStanding 0.7・SnapFind 0.7・RunMass 0.6・Cut 0.4
- 種 1 の 12.33 s: **32.4**（破片 0、GC0 1）: Weapons 25.4・WeaponClash 17.5・ContactClash 17.4・SweepRun 13.9・RunCut 13.4・SweepSetup 10.0・KernelBlow 6.9・KernelPrepare 6.4・ContactOther 5.4・KernelPrepareMiss 4.9・Disconnect 4.8・ContactRepass 1.6・Bepu 1.0・KernelBlowMiss 1.0・Snap 0.9・Control 0.8・SnapFind 0.7・ContactSelf 0.6・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4
- 種 1 の 1.90 s: **29.5**（破片 0、GC0 0）: Weapons 25.9・SweepRun 22.9・RunCut 22.8・ContactOther 16.5・KernelBlow 15.5・WeaponClash 8.0・ContactClash 7.9・KernelPrepare 7.1・KernelPrepareMiss 5.9・KernelBlowMiss 3.1・Bepu 1.8・Control 1.4・Snap 1.4・SnapFind 1.2・DriveFighter 1.1・ApplyControl 1.0・ContactRepass 0.8・FighterStanding 0.8・SweepSetup 0.7
- 種 1 の 1.92 s: **27.3**（破片 0、GC0 0）: Weapons 23.7・SweepRun 19.4・RunCut 19.2・ContactOther 15.2・KernelBlow 11.8・WeaponClash 7.3・KernelPrepare 7.2・ContactClash 7.2・KernelPrepareMiss 5.8・KernelBlowMiss 3.0・Snap 2.0・Bepu 1.8・Control 1.4・SnapStiffness 1.1・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.9・FighterStanding 0.7・SweepSetup 0.7・Cut 0.6
- 種 2 の 1.78 s: **26.7**（破片 0、GC0 0）: Weapons 25.0・SweepRun 23.5・RunCut 22.8・ContactOther 21.1・KernelBlow 18.5・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.1・Control 0.8・Bepu 0.8・RunMass 0.6・Snap 0.5・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.4・SweepSetup 0.4・Perception 0.3・Cut 0.3
- 種 1 の 2.00 s: **26.4**（破片 0、GC0 1）: Weapons 23.3・SweepRun 20.2・RunCut 20.1・KernelBlow 12.2・ContactOther 11.7・WeaponClash 7.9・ContactClash 7.8・KernelPrepare 7.7・KernelPrepareMiss 6.2・KernelBlowMiss 4.8・ContactRepass 3.1・Control 1.5・Bepu 1.4・DriveFighter 1.1・ApplyControl 1.1・SweepSetup 1.0・Snap 0.9・FighterStanding 0.8・SnapFind 0.7・Bend 0.3
- 種 1 の 1.93 s: **26.3**（破片 0、GC0 0）: Weapons 22.8・SweepRun 19.4・RunCut 19.3・ContactOther 11.9・KernelBlow 11.0・WeaponClash 8.2・KernelPrepare 8.1・ContactClash 8.1・KernelPrepareMiss 6.8・KernelBlowMiss 2.2・ContactRepass 1.9・Bepu 1.7・Control 1.4・Snap 1.4・SnapFind 1.1・DriveFighter 1.1・ApplyControl 1.1・SweepSetup 0.9・FighterStanding 0.8
- 種 1 の 0.77 s: **26.2**（破片 0、GC0 0）: Weapons 21.1・WeaponClash 20.9・ContactClash 20.7・Snap 18.2・SnapStiffness 17.9・Control 2.5・SweepRun 2.4・RunCut 2.4・Bepu 2.3・KernelBlow 2.2・DriveFighter 1.9・ApplyControl 1.8・FighterStanding 1.4

