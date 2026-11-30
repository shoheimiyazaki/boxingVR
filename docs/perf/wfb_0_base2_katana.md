## perf katana（2026-12-01 00:51、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.5 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.61 | 3.50 | 12.23 | 17.60 | 112.15 | 1.4% | 593 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.618 | 13.4% | 1.55 | 1.92 | 11.51 |
| 　Perception | 0.150 | 3.2% | 0.53 | 0.73 | 10.24 |
| 　BotRead | 0.022 | 0.5% | 0.06 | 0.06 | 0.79 |
| 　DriveFighter | 0.428 | 9.3% | 0.93 | 1.09 | 10.18 |
| 　ApplyControl | 0.405 | 8.8% | 0.74 | 0.74 | 3.86 |
| 　FighterStamina | 0.061 | 1.3% | 0.12 | 0.12 | 0.57 |
| 　FighterStanding | 0.279 | 6.1% | 0.52 | 0.51 | 3.43 |
| 　FighterDown | 0.021 | 0.5% | 0.00 | 0.00 | 3.63 |
| 　ControlTail | 0.015 | 0.3% | 0.03 | 0.03 | 0.76 |
| PreBepu | 0.022 | 0.5% | 0.04 | 0.04 | 0.82 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.25 |
| Bepu | 0.731 | 15.8% | 1.67 | 1.99 | 13.88 |
| CanvasImpacts | 0.014 | 0.3% | 0.02 | 0.02 | 8.66 |
| FistHits | 0.005 | 0.1% | 0.01 | 0.01 | 0.04 |
| Weapons | 3.098 | 67.2% | 16.04 | 17.25 | 25.57 |
| 　MayTouch | 0.056 | 1.2% | 0.09 | 0.09 | 0.50 |
| 　SweepSetup | 0.203 | 4.4% | 0.69 | 0.55 | 10.01 |
| 　SetupRelative | 0.054 | 1.2% | 0.12 | 0.11 | 0.24 |
| 　SetupFar | 0.037 | 0.8% | 0.11 | 0.10 | 0.28 |
| 　SweepRun | 2.414 | 52.3% | 12.83 | 13.55 | 24.05 |
| 　RunCut | 2.359 | 51.2% | 12.33 | 12.94 | 23.35 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.00 | 0.03 |
| 　RunMass | 0.040 | 0.9% | 0.44 | 0.55 | 2.07 |
| 　Snap | 0.179 | 3.9% | 1.15 | 1.46 | 18.47 |
| 　SnapStiffness | 0.027 | 0.6% | 0.57 | 0.97 | 18.26 |
| 　SnapFind | 0.148 | 3.2% | 0.52 | 0.48 | 1.20 |
| 　SnapSplit | 0.001 | 0.0% | 0.04 | 0.00 | 2.56 |
| 　Bend | 0.008 | 0.2% | 0.10 | 0.10 | 1.21 |
| 　Cut | 0.031 | 0.7% | 0.66 | 1.01 | 17.45 |
| 　Debris | 0.005 | 0.1% | 0.11 | 0.16 | 2.00 |
| 　WeaponClash | 0.524 | 11.4% | 4.48 | 4.88 | 20.86 |
| 　ClashAfter | 0.003 | 0.1% | 0.10 | 0.11 | 1.96 |
| 　ClashPush | 0.034 | 0.7% | 0.01 | 0.01 | 1.63 |
| 　ContactSelf | 1.234 | 26.8% | 2.21 | 1.95 | 10.15 |
| 　ContactOther | 0.971 | 21.1% | 7.19 | 8.01 | 21.48 |
| 　ContactRepass | 0.173 | 3.8% | 1.15 | 1.07 | 3.77 |
| 　ContactClash | 0.472 | 10.2% | 4.34 | 4.73 | 20.76 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.02 | 0.74 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.04 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.058 | 1.3% | 0.61 | 0.57 | 8.58 |
| After | 0.007 | 0.2% | 0.03 | 0.04 | 0.50 |
| PostStep | 0.047 | 1.0% | 2.34 | 4.63 | 109.79 |
| 　PostDebris | 0.021 | 0.4% | 0.05 | 0.04 | 0.22 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.21 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.024 | 0.5% | 2.29 | 4.58 | 109.79 |
| 　KernelPrepare | 1.309 | 28.4% | 5.20 | 5.21 | 8.86 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.28 |
| 　KernelBlow | 1.034 | 22.4% | 7.07 | 7.66 | 18.80 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 4.60 |
| 　KernelPrepareMiss | 1.021 | 22.1% | 4.02 | 4.13 | 7.24 |
| 　KernelBlowMiss | 0.162 | 3.5% | 0.76 | 0.95 | 2.57 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.2 / 10.7 | 9.4 / 8.8 | 11% | 1.234 / 1.95 | 12% |
| 相手の体（最初の掃き） | 15.2 / 18.2 | 8.9 / 39.7 | 50% | 0.971 / 8.01 | 51% |
| 掃き直し（2 回目以降） | 2.3 / 3.8 | 2.7 / 13.5 | 17% | 0.173 / 1.07 | 7% |
| 武器どうし | 11.6 / 10.1 | 3.6 / 17.1 | 22% | 0.472 / 4.73 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 81、Candidates 18363 / 75065、ScanSamples 210 / 1048、ChunksTested 325 / 1184、BridgeCells 0 / 0、FilledRebuildCells 616 / 23165、BeamRebuildCells 316 / 10969、DistanceRebuildCells 295 / 3387、ChunksCleared 352 / 2152、NearSweepsSelf 9 / 9、NearSweepsOther 9 / 39、NearSweepsRepass 3 / 15、NearSweepsClash 4 / 17、CallsSelf 9 / 11、CallsOther 15 / 18、CallsRepass 2 / 4、CallsClash 12 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **112.1**（破片 0、GC0 7）: PostStep 109.8・PostRound 109.8・Weapons 1.1・ContactSelf 1.0・SweepRun 0.9・RunCut 0.8・Bepu 0.7・KernelPrepare 0.5・Control 0.5・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.3・KernelBlow 0.3
- 種 1 の 16.70 s: **31.0**（破片 1、GC0 0）: Weapons 22.2・Cut 17.5・Control 7.9・DriveFighter 7.8・SweepRun 3.6・RunCut 3.6・KernelPrepare 2.0・ContactOther 1.9・KernelBlow 1.6・KernelPrepareMiss 1.5・WeaponClash 1.4・ContactClash 1.4・ContactSelf 1.2・Bepu 0.7・Snap 0.6・ApplyControl 0.5・SnapFind 0.5・KernelBlowMiss 0.4
- 種 1 の 1.82 s: **29.2**（破片 0、GC0 0）: Weapons 17.3・SweepRun 14.4・RunCut 14.0・Bepu 9.6・WeaponClash 9.5・ContactClash 9.3・KernelBlow 8.3・ContactOther 6.9・KernelPrepare 5.7・KernelPrepareMiss 4.5・Snap 1.6・Control 1.3・SnapStiffness 1.1・DriveFighter 1.0・KernelBlowMiss 1.0・ApplyControl 1.0・FighterStanding 0.7・SweepSetup 0.6・After 0.5・SnapFind 0.5・ContactRepass 0.4・FighterSplit 0.4・RunMass 0.3
- 種 1 の 5.22 s: **28.5**（破片 0、GC0 1）: Weapons 15.2・SweepRun 13.0・RunCut 12.0・Control 11.5・Perception 10.2・KernelBlow 7.2・ContactOther 6.4・KernelPrepare 4.7・ContactSelf 4.3・KernelPrepareMiss 3.6・WeaponClash 3.2・ContactClash 3.1・Bepu 1.1・RunMass 1.0・DriveFighter 0.8・ApplyControl 0.8・KernelBlowMiss 0.6・SweepSetup 0.6・Snap 0.6・FighterStanding 0.5・Cut 0.5・ContactRepass 0.5・SnapFind 0.4・BotRead 0.4・FighterSplit 0.4
- 種 2 の 1.78 s: **27.8**（破片 0、GC0 1）: Weapons 25.6・SweepRun 24.1・RunCut 23.4・ContactOther 21.5・KernelBlow 18.8・KernelPrepare 4.5・KernelPrepareMiss 3.9・WeaponClash 2.4・ContactClash 2.4・KernelBlowMiss 1.7・Control 1.3・ContactRepass 1.1・Bepu 0.8・DriveFighter 0.7・ApplyControl 0.7・RunMass 0.6・FighterStanding 0.6・Perception 0.5・Snap 0.4・SweepSetup 0.4・SnapFind 0.4・Cut 0.3
- 種 1 の 0.77 s: **25.9**（破片 0、GC0 1）: Weapons 21.1・WeaponClash 20.9・ContactClash 20.8・Snap 18.5・SnapStiffness 18.3・Control 2.4・SweepRun 2.2・RunCut 2.1・Bepu 2.1・KernelBlow 1.9・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.4
- 種 1 の 1.80 s: **25.2**（破片 0、GC0 0）: Weapons 21.0・SweepRun 16.7・RunCut 16.1・WeaponClash 13.3・ContactClash 11.4・KernelBlow 11.3・ContactOther 7.0・KernelPrepare 4.7・KernelPrepareMiss 4.0・Bepu 2.6・Debris 2.0・ClashAfter 2.0・Control 1.4・Snap 1.2・KernelBlowMiss 1.1・DriveFighter 1.0・ApplyControl 0.9・SnapStiffness 0.9・FighterStanding 0.7・RunMass 0.6・Cut 0.4・SweepSetup 0.3
- 種 1 の 6.17 s: **24.5**（破片 0、GC0 1）: Weapons 11.3・Bepu 10.1・SweepRun 9.3・RunCut 8.7・ContactOther 6.1・KernelBlow 5.0・KernelPrepare 3.7・ContactSelf 3.1・KernelPrepareMiss 2.9・Control 2.3・DriveFighter 1.9・ApplyControl 1.4・ContactRepass 1.4・KernelBlowMiss 1.1・FighterStanding 0.8・SweepSetup 0.7・Snap 0.5・FighterSplit 0.5・RunMass 0.5・SnapFind 0.5
- 種 1 の 6.02 s: **24.2**（破片 0、GC0 0）: Weapons 16.4・SweepRun 14.1・RunCut 12.9・KernelBlow 9.9・ContactSelf 8.1・ContactOther 7.2・FighterSplit 5.6・KernelPrepare 2.9・KernelPrepareMiss 1.6・RunMass 1.2・Control 1.1・Snap 1.0・Bepu 0.8・SnapFind 0.8・DriveFighter 0.7・ApplyControl 0.7・KernelBlowMiss 0.5・FighterStanding 0.5・ContactRepass 0.4・SweepSetup 0.4・Cut 0.3・Perception 0.3
- 種 1 の 1.90 s: **22.8**（破片 0、GC0 0）: Weapons 18.6・SweepRun 17.1・RunCut 17.0・ContactOther 12.1・KernelBlow 10.2・KernelPrepare 6.7・KernelPrepareMiss 5.6・WeaponClash 5.4・ContactClash 5.3・Bepu 2.6・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・KernelBlowMiss 0.7・ContactRepass 0.6・Snap 0.6・SnapFind 0.5・SweepSetup 0.4

