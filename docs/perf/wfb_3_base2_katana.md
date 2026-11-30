## perf katana（2026-12-01 01:18、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.1 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.52 | 3.36 | 12.18 | 19.34 | 109.09 | 1.9% | 594 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.535 | 11.9% | 1.52 | 1.94 | 10.17 |
| 　Perception | 0.132 | 2.9% | 0.47 | 0.59 | 9.15 |
| 　BotRead | 0.019 | 0.4% | 0.06 | 0.08 | 0.74 |
| 　DriveFighter | 0.369 | 8.2% | 0.95 | 1.23 | 9.70 |
| 　ApplyControl | 0.348 | 7.7% | 0.76 | 0.86 | 3.66 |
| 　FighterStamina | 0.053 | 1.2% | 0.12 | 0.13 | 0.84 |
| 　FighterStanding | 0.240 | 5.3% | 0.53 | 0.61 | 3.58 |
| 　FighterDown | 0.019 | 0.4% | 0.00 | 0.00 | 3.40 |
| 　ControlTail | 0.013 | 0.3% | 0.03 | 0.03 | 0.26 |
| PreBepu | 0.019 | 0.4% | 0.04 | 0.05 | 0.52 |
| 　Remember | 0.008 | 0.2% | 0.02 | 0.02 | 0.17 |
| Bepu | 0.669 | 14.8% | 1.57 | 2.04 | 13.74 |
| CanvasImpacts | 0.013 | 0.3% | 0.03 | 0.03 | 8.96 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.13 |
| Weapons | 3.162 | 70.0% | 20.87 | 24.07 | 44.85 |
| 　MayTouch | 0.057 | 1.3% | 0.11 | 0.13 | 0.98 |
| 　SweepSetup | 0.193 | 4.3% | 0.55 | 0.56 | 10.58 |
| 　SetupRelative | 0.054 | 1.2% | 0.13 | 0.12 | 0.51 |
| 　SetupFar | 0.035 | 0.8% | 0.12 | 0.13 | 0.27 |
| 　SweepRun | 2.485 | 55.0% | 17.66 | 19.96 | 38.96 |
| 　RunCut | 2.432 | 53.9% | 17.12 | 19.59 | 38.26 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.039 | 0.9% | 0.47 | 0.30 | 2.32 |
| 　Snap | 0.188 | 4.2% | 1.19 | 1.68 | 18.31 |
| 　SnapStiffness | 0.026 | 0.6% | 0.58 | 1.03 | 18.10 |
| 　SnapFind | 0.158 | 3.5% | 0.59 | 0.62 | 1.58 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.54 |
| 　Bend | 0.008 | 0.2% | 0.12 | 0.08 | 1.39 |
| 　Cut | 0.030 | 0.7% | 0.67 | 0.99 | 18.22 |
| 　Debris | 0.005 | 0.1% | 0.12 | 0.15 | 2.05 |
| 　WeaponClash | 0.551 | 12.2% | 6.08 | 8.61 | 26.75 |
| 　ClashAfter | 0.003 | 0.1% | 0.07 | 0.12 | 1.98 |
| 　ClashPush | 0.034 | 0.7% | 0.01 | 0.01 | 1.52 |
| 　ContactSelf | 1.313 | 29.1% | 2.56 | 2.20 | 11.86 |
| 　ContactOther | 0.937 | 20.8% | 9.97 | 10.65 | 20.77 |
| 　ContactRepass | 0.169 | 3.7% | 1.16 | 1.15 | 4.45 |
| 　ContactClash | 0.502 | 11.1% | 5.98 | 8.45 | 24.70 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.00 | 0.73 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.053 | 1.2% | 0.54 | 0.53 | 8.46 |
| After | 0.006 | 0.1% | 0.03 | 0.05 | 0.51 |
| PostStep | 0.044 | 1.0% | 2.29 | 4.53 | 107.27 |
| 　PostDebris | 0.019 | 0.4% | 0.05 | 0.05 | 0.23 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.16 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.023 | 0.5% | 2.24 | 4.47 | 107.27 |
| 　KernelPrepare | 1.296 | 28.7% | 5.06 | 5.08 | 8.77 |
| 　KernelPose | 0.005 | 0.1% | 0.04 | 0.05 | 0.11 |
| 　KernelBlow | 1.120 | 24.8% | 11.99 | 14.42 | 32.69 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 4.32 |
| 　KernelPrepareMiss | 1.011 | 22.4% | 4.00 | 4.05 | 7.56 |
| 　KernelBlowMiss | 0.184 | 4.1% | 2.50 | 3.77 | 10.32 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 10.4 | 10.1 / 6.5 | 10% | 1.313 / 2.20 | 10% |
| 相手の体（最初の掃き） | 15.0 / 13.9 | 8.2 / 35.2 | 52% | 0.937 / 10.65 | 47% |
| 掃き直し（2 回目以降） | 2.3 / 2.8 | 2.7 / 9.5 | 14% | 0.169 / 1.15 | 5% |
| 武器どうし | 11.6 / 7.9 | 3.6 / 16.3 | 24% | 0.502 / 8.45 | 38% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 74、Candidates 18363 / 65893、ScanSamples 210 / 990、ChunksTested 325 / 1154、BridgeCells 0 / 0、FilledRebuildCells 616 / 11405、BeamRebuildCells 316 / 8088、DistanceRebuildCells 295 / 217、ChunksCleared 352 / 2291、NearSweepsSelf 10 / 8、NearSweepsOther 8 / 38、NearSweepsRepass 3 / 13、NearSweepsClash 4 / 16、CallsSelf 9 / 11、CallsOther 15 / 16、CallsRepass 2 / 4、CallsClash 12 / 8

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **109.1**（破片 0、GC0 7）: PostStep 107.3・PostRound 107.3・Weapons 1.0・ContactSelf 0.9・SweepRun 0.8・RunCut 0.8・Bepu 0.5・KernelPrepare 0.5・KernelPrepareMiss 0.3
- 種 1 の 1.82 s: **50.2**（破片 0、GC0 0）: Weapons 38.6・SweepRun 34.1・RunCut 33.7・KernelBlow 27.1・WeaponClash 22.9・ContactClash 22.6・ContactOther 14.2・Bepu 9.0・KernelBlowMiss 8.2・KernelPrepare 6.4・KernelPrepareMiss 5.1・Snap 2.4・Control 1.5・SnapStiffness 1.4・DriveFighter 1.2・ApplyControl 1.1・SnapFind 1.0・SweepSetup 0.9・FighterStanding 0.8・ContactRepass 0.7・After 0.5・FighterSplit 0.4・RunMass 0.4
- 種 1 の 1.80 s: **48.3**（破片 0、GC0 1）: Weapons 44.8・SweepRun 39.0・RunCut 38.3・KernelBlow 32.7・WeaponClash 26.8・ContactClash 24.7・ContactOther 17.1・KernelBlowMiss 10.3・KernelPrepare 5.4・KernelPrepareMiss 4.6・Debris 2.1・ClashAfter 2.0・Snap 1.8・Bepu 1.7・Control 1.5・SnapStiffness 1.1・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 0.9・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.4
- 種 1 の 1.90 s: **35.6**（破片 0、GC0 0）: Weapons 32.0・SweepRun 29.3・RunCut 29.2・KernelBlow 21.6・ContactOther 19.8・WeaponClash 10.5・ContactClash 10.4・KernelPrepare 7.5・KernelPrepareMiss 6.2・KernelBlowMiss 5.7・Bepu 1.9・Control 1.4・Snap 1.2・ContactRepass 1.0・SnapFind 1.0・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・SweepSetup 0.7
- 種 1 の 2.00 s: **33.9**（破片 0、GC0 0）: Weapons 30.9・SweepRun 27.8・RunCut 27.7・KernelBlow 19.5・ContactOther 15.6・WeaponClash 9.9・ContactClash 9.8・KernelBlowMiss 8.3・KernelPrepare 8.1・KernelPrepareMiss 6.5・ContactRepass 4.5・Bepu 1.4・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・Snap 0.9・SweepSetup 0.8・FighterStanding 0.7・SnapFind 0.7
- 種 1 の 1.92 s: **32.5**（破片 0、GC0 0）: Weapons 29.0・SweepRun 25.3・RunCut 25.1・ContactOther 19.1・KernelBlow 17.7・WeaponClash 8.7・ContactClash 8.6・KernelPrepare 7.3・KernelPrepareMiss 5.9・KernelBlowMiss 5.3・Bepu 1.8・Snap 1.7・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.8・SnapStiffness 0.8・FighterStanding 0.7・SweepSetup 0.7・Cut 0.5
- 種 1 の 16.70 s: **32.2**（破片 1、GC0 0）: Weapons 22.8・Cut 18.2・Control 8.5・DriveFighter 8.3・SweepRun 3.5・RunCut 3.5・ContactSelf 2.2・KernelPrepare 2.0・KernelPrepareMiss 1.5・KernelBlow 1.5・WeaponClash 1.5・ContactClash 1.4・Bepu 0.8・ContactOther 0.7・Snap 0.5・ApplyControl 0.5・SnapFind 0.5・KernelBlowMiss 0.4
- 種 1 の 6.02 s: **30.8**（破片 0、GC0 0）: Weapons 22.8・SweepRun 20.0・RunCut 18.7・KernelBlow 15.7・ContactSelf 11.0・ContactOther 10.4・FighterSplit 5.8・KernelPrepare 3.0・KernelPrepareMiss 1.6・RunMass 1.3・Snap 1.1・Control 1.0・Bepu 1.0・SnapFind 0.9・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.5・Cut 0.4・FighterStanding 0.4・SweepSetup 0.4・ContactRepass 0.4・Perception 0.3
- 種 1 の 1.93 s: **30.7**（破片 0、GC0 0）: Weapons 27.6・SweepRun 24.7・RunCut 24.6・KernelBlow 16.8・ContactOther 14.3・WeaponClash 10.2・ContactClash 10.1・KernelPrepare 7.7・KernelPrepareMiss 6.4・KernelBlowMiss 4.5・ContactRepass 2.3・Bepu 1.5・Control 1.3・Snap 1.2・DriveFighter 1.0・SnapFind 1.0・ApplyControl 1.0・FighterStanding 0.7・SweepSetup 0.7
- 種 1 の 5.22 s: **29.8**（破片 0、GC0 0）: Weapons 17.8・SweepRun 16.1・RunCut 15.1・KernelBlow 10.3・Control 10.2・Perception 9.2・ContactOther 7.3・ContactSelf 5.4・KernelPrepare 4.8・WeaponClash 3.8・ContactClash 3.8・KernelPrepareMiss 3.7・Bepu 1.2・RunMass 0.9・DriveFighter 0.6・KernelBlowMiss 0.6・ApplyControl 0.6・ContactRepass 0.6・Snap 0.5・FighterStanding 0.4・Cut 0.4・SnapFind 0.4・FighterSplit 0.4・SweepSetup 0.3・BotRead 0.3

