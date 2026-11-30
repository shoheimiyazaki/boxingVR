## perf katana（2026-12-01 00:50、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.5 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.60 | 3.36 | 12.31 | 20.32 | 111.57 | 2.1% | 590 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.568 | 12.4% | 2.01 | 2.68 | 12.88 |
| 　Perception | 0.139 | 3.0% | 0.51 | 0.72 | 10.33 |
| 　BotRead | 0.020 | 0.4% | 0.09 | 0.11 | 0.84 |
| 　DriveFighter | 0.394 | 8.6% | 1.36 | 1.80 | 12.72 |
| 　ApplyControl | 0.371 | 8.1% | 1.06 | 1.23 | 4.24 |
| 　FighterStamina | 0.057 | 1.2% | 0.17 | 0.20 | 0.62 |
| 　FighterStanding | 0.256 | 5.6% | 0.76 | 0.88 | 3.44 |
| 　FighterDown | 0.020 | 0.4% | 0.00 | 0.00 | 4.02 |
| 　ControlTail | 0.012 | 0.3% | 0.04 | 0.05 | 0.25 |
| PreBepu | 0.020 | 0.4% | 0.06 | 0.07 | 0.48 |
| 　Remember | 0.009 | 0.2% | 0.03 | 0.03 | 0.28 |
| Bepu | 0.699 | 15.2% | 1.96 | 2.52 | 14.34 |
| CanvasImpacts | 0.014 | 0.3% | 0.08 | 0.12 | 10.05 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.02 | 0.30 |
| Weapons | 3.173 | 69.0% | 20.02 | 21.73 | 29.40 |
| 　MayTouch | 0.055 | 1.2% | 0.10 | 0.11 | 0.27 |
| 　SweepSetup | 0.200 | 4.3% | 0.66 | 0.71 | 9.50 |
| 　SetupRelative | 0.055 | 1.2% | 0.17 | 0.18 | 0.91 |
| 　SetupFar | 0.037 | 0.8% | 0.16 | 0.17 | 0.43 |
| 　SweepRun | 2.476 | 53.9% | 15.70 | 16.21 | 23.63 |
| 　RunCut | 2.422 | 52.7% | 15.19 | 15.73 | 22.94 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.27 |
| 　RunMass | 0.039 | 0.8% | 0.39 | 0.37 | 2.03 |
| 　Snap | 0.198 | 4.3% | 1.86 | 2.41 | 18.38 |
| 　SnapStiffness | 0.026 | 0.6% | 0.66 | 1.10 | 18.17 |
| 　SnapFind | 0.168 | 3.7% | 1.17 | 1.27 | 2.44 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.56 |
| 　Bend | 0.008 | 0.2% | 0.14 | 0.18 | 1.74 |
| 　Cut | 0.030 | 0.7% | 0.78 | 1.19 | 18.40 |
| 　Debris | 0.005 | 0.1% | 0.11 | 0.15 | 2.01 |
| 　WeaponClash | 0.549 | 11.9% | 5.24 | 6.46 | 26.53 |
| 　ClashAfter | 0.003 | 0.1% | 0.07 | 0.12 | 1.95 |
| 　ClashPush | 0.036 | 0.8% | 0.01 | 0.01 | 1.52 |
| 　ContactSelf | 1.246 | 27.1% | 3.03 | 2.88 | 12.33 |
| 　ContactOther | 1.009 | 21.9% | 9.19 | 9.44 | 21.21 |
| 　ContactRepass | 0.176 | 3.8% | 1.19 | 1.09 | 4.14 |
| 　ContactClash | 0.497 | 10.8% | 5.12 | 6.28 | 26.43 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.76 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 0.32 |
| Elbows | 0.002 | 0.0% | 0.02 | 0.03 | 0.65 |
| FighterSplit | 0.055 | 1.2% | 0.48 | 0.55 | 8.18 |
| After | 0.006 | 0.1% | 0.04 | 0.05 | 0.51 |
| PostStep | 0.047 | 1.0% | 2.37 | 4.64 | 109.57 |
| 　PostDebris | 0.022 | 0.5% | 0.08 | 0.07 | 0.50 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.19 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.024 | 0.5% | 2.29 | 4.57 | 109.57 |
| 　KernelPrepare | 1.322 | 28.8% | 5.84 | 5.99 | 10.05 |
| 　KernelPose | 0.006 | 0.1% | 0.04 | 0.05 | 0.22 |
| 　KernelBlow | 1.082 | 23.5% | 9.23 | 9.58 | 18.55 |
| 　FinishReplay | 0.005 | 0.1% | 0.06 | 0.06 | 5.30 |
| 　KernelPrepareMiss | 1.032 | 22.4% | 4.37 | 4.48 | 7.28 |
| 　KernelBlowMiss | 0.162 | 3.5% | 0.64 | 0.68 | 2.57 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.2 / 11.0 | 9.4 / 9.2 | 14% | 1.246 / 2.88 | 15% |
| 相手の体（最初の掃き） | 15.2 / 15.7 | 8.9 / 29.8 | 46% | 1.009 / 9.44 | 48% |
| 掃き直し（2 回目以降） | 2.3 / 4.0 | 2.7 / 9.7 | 15% | 0.176 / 1.09 | 6% |
| 武器どうし | 11.6 / 8.1 | 3.6 / 16.6 | 25% | 0.497 / 6.28 | 32% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 71、Candidates 18363 / 64917、ScanSamples 210 / 749、ChunksTested 325 / 973、BridgeCells 0 / 0、FilledRebuildCells 616 / 4414、BeamRebuildCells 316 / 7473、DistanceRebuildCells 295 / 182、ChunksCleared 352 / 1580、NearSweepsSelf 9 / 9、NearSweepsOther 9 / 33、NearSweepsRepass 3 / 12、NearSweepsClash 4 / 16、CallsSelf 9 / 11、CallsOther 15 / 16、CallsRepass 2 / 4、CallsClash 12 / 8

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **111.6**（破片 0、GC0 7）: PostStep 109.6・PostRound 109.6・Weapons 1.0・ContactSelf 0.9・SweepRun 0.8・RunCut 0.8・Bepu 0.6・KernelPrepare 0.5・Control 0.3・KernelPrepareMiss 0.3・KernelBlow 0.3
- 種 1 の 2.22 s: **37.2**（破片 0、GC0 0）: Weapons 29.4・SweepRun 21.4・RunCut 21.0・ContactOther 14.5・KernelBlow 10.6・KernelPrepare 10.1・WeaponClash 8.0・ContactClash 7.9・KernelPrepareMiss 7.3・Bepu 3.6・Control 3.3・Cut 3.0・DriveFighter 2.7・ApplyControl 2.6・Snap 1.8・FighterStanding 1.8・KernelBlowMiss 1.5・ContactSelf 1.4・SnapFind 1.4・SweepSetup 1.3・ContactRepass 1.2・FighterStamina 0.6・Perception 0.4・SetupFar 0.4
- 種 1 の 16.70 s: **37.0**（破片 1、GC0 0）: Weapons 23.1・Cut 18.4・Control 12.9・DriveFighter 12.7・SweepRun 3.6・RunCut 3.6・KernelPrepare 2.0・ContactOther 1.8・KernelPrepareMiss 1.6・KernelBlow 1.5・WeaponClash 1.5・ContactClash 1.4・ContactSelf 1.2・Bepu 1.0・Snap 0.5・ApplyControl 0.5・SnapFind 0.5・KernelBlowMiss 0.4・FighterStanding 0.3
- 種 1 の 2.25 s: **32.9**（破片 0、GC0 0）: Weapons 25.5・SweepRun 18.9・RunCut 18.5・ContactOther 14.4・KernelBlow 9.4・KernelPrepare 8.8・WeaponClash 8.7・ContactClash 8.5・KernelPrepareMiss 6.3・Bepu 2.8・Control 2.2・Snap 2.1・Bend 1.7・SnapFind 1.7・DriveFighter 1.7・ApplyControl 1.7・CanvasImpacts 1.5・FighterStanding 1.2・SweepSetup 1.0・ContactSelf 0.9・FighterSplit 0.6・Cut 0.4・KernelBlowMiss 0.4・SnapStiffness 0.3・Perception 0.3
- 種 1 の 5.22 s: **32.6**（破片 0、GC0 0）: Weapons 19.6・SweepRun 17.2・RunCut 16.2・Control 11.3・KernelBlow 10.5・Perception 10.3・ContactOther 8.2・ContactSelf 5.8・KernelPrepare 5.6・KernelPrepareMiss 4.4・WeaponClash 4.2・ContactClash 4.2・Bepu 1.0・Snap 1.0・RunMass 0.9・SnapFind 0.9・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.6・ContactRepass 0.5・Cut 0.4・FighterStanding 0.4・SweepSetup 0.4・FighterSplit 0.4・BotRead 0.3
- 種 1 の 2.27 s: **32.1**（破片 0、GC0 1）: Weapons 25.9・SweepRun 19.0・RunCut 18.5・ContactOther 13.6・KernelBlow 10.8・WeaponClash 9.0・ContactClash 8.8・KernelPrepare 7.5・KernelPrepareMiss 5.6・Snap 3.4・Bepu 2.9・Control 2.7・SnapFind 2.1・DriveFighter 2.0・ApplyControl 1.9・FighterStanding 1.4・SnapStiffness 1.3・SweepSetup 1.1・ContactSelf 1.0・ContactRepass 0.7・Cut 0.6・KernelBlowMiss 0.4・Perception 0.4・FighterStamina 0.4・Bend 0.3・SetupFar 0.3
- 種 1 の 0.77 s: **32.0**（破片 0、GC0 1）: Weapons 26.8・WeaponClash 26.5・ContactClash 26.4・Snap 18.4・SnapStiffness 18.2・SweepRun 7.8・RunCut 7.8・KernelPrepare 7.3・KernelPrepareMiss 7.2・Control 2.5・Bepu 2.4・DriveFighter 1.9・ApplyControl 1.9・FighterStanding 1.5・KernelBlow 0.6・Perception 0.3
- 種 1 の 1.82 s: **31.8**（破片 0、GC0 0）: Weapons 19.3・SweepRun 15.8・RunCut 15.4・WeaponClash 10.9・ContactClash 10.7・Bepu 9.8・KernelBlow 9.5・ContactOther 7.5・KernelPrepare 5.7・KernelPrepareMiss 4.5・Snap 2.3・Control 1.6・SnapStiffness 1.3・DriveFighter 1.2・ApplyControl 1.2・SnapFind 1.0・KernelBlowMiss 1.0・FighterStanding 0.9・SweepSetup 0.6・After 0.5・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 6.02 s: **30.1**（破片 0、GC0 0）: Weapons 22.5・SweepRun 20.0・RunCut 18.6・KernelBlow 15.0・ContactSelf 10.7・ContactOther 10.4・FighterSplit 5.6・KernelPrepare 3.6・KernelPrepareMiss 2.0・RunMass 1.3・Snap 1.0・Control 0.9・Bepu 0.9・SnapFind 0.8・DriveFighter 0.5・ApplyControl 0.5・KernelBlowMiss 0.5・ContactRepass 0.5・Cut 0.4・FighterStanding 0.4・SweepSetup 0.4
- 種 1 の 2.40 s: **29.2**（破片 0、GC0 0）: Weapons 21.2・SweepRun 14.9・RunCut 14.7・ContactOther 7.9・WeaponClash 7.3・KernelPrepare 7.2・ContactClash 7.2・KernelBlow 7.2・KernelPrepareMiss 5.3・Control 4.1・DriveFighter 3.2・ApplyControl 3.2・Snap 2.2・FighterStanding 2.2・ContactSelf 2.0・Bepu 2.0・ContactRepass 1.9・SnapFind 1.8・SweepSetup 1.3・FighterSplit 0.9・Elbows 0.6・KernelBlowMiss 0.6・Perception 0.5・FighterStamina 0.5・SetupRelative 0.4・SnapStiffness 0.3

