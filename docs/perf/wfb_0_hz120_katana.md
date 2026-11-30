## perf katana（2026-12-01 00:53、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.9 s。物理 110・判断 78。
チェックサム（計測あり）: 45e26ebf881cd0a 564683cbbc521f0d
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.24 | 2.27 | 8.72 | 15.58 | 177.51 | 0.9% | 372 / 2 |
| 飛んでいる破片の数（描画の粒） | 229 | 212 | 488 | 923 | 977 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.317 | 9.8% | 1.10 | 1.30 | 10.09 |
| 　Perception | 0.085 | 2.6% | 0.30 | 0.42 | 3.94 |
| 　BotRead | 0.013 | 0.4% | 0.07 | 0.08 | 0.70 |
| 　DriveFighter | 0.210 | 6.5% | 0.70 | 0.77 | 10.01 |
| 　ApplyControl | 0.201 | 6.2% | 0.68 | 0.75 | 10.00 |
| 　FighterStamina | 0.032 | 1.0% | 0.10 | 0.11 | 1.40 |
| 　FighterStanding | 0.137 | 4.2% | 0.51 | 0.56 | 1.13 |
| 　FighterDown | 0.010 | 0.3% | 0.00 | 0.00 | 9.86 |
| 　ControlTail | 0.007 | 0.2% | 0.02 | 0.03 | 0.39 |
| PreBepu | 0.012 | 0.4% | 0.04 | 0.04 | 0.42 |
| 　Remember | 0.005 | 0.2% | 0.01 | 0.01 | 0.07 |
| Bepu | 0.370 | 11.4% | 1.75 | 2.29 | 15.54 |
| CanvasImpacts | 0.009 | 0.3% | 0.02 | 0.02 | 8.95 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.07 |
| Weapons | 2.406 | 74.4% | 17.04 | 19.45 | 38.89 |
| 　MayTouch | 0.039 | 1.2% | 0.08 | 0.08 | 0.22 |
| 　SweepSetup | 0.152 | 4.7% | 1.41 | 1.10 | 11.11 |
| 　SetupRelative | 0.039 | 1.2% | 0.11 | 0.15 | 1.73 |
| 　SetupFar | 0.026 | 0.8% | 0.10 | 0.11 | 0.25 |
| 　SweepRun | 1.973 | 61.0% | 13.66 | 15.92 | 31.80 |
| 　RunCut | 1.927 | 59.6% | 13.46 | 15.72 | 31.27 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.01 | 0.03 |
| 　RunMass | 0.036 | 1.1% | 0.15 | 0.14 | 1.46 |
| 　Snap | 0.108 | 3.3% | 1.22 | 1.63 | 24.68 |
| 　SnapStiffness | 0.020 | 0.6% | 0.74 | 1.11 | 23.23 |
| 　SnapFind | 0.085 | 2.6% | 0.38 | 0.46 | 0.84 |
| 　SnapSplit | 0.001 | 0.0% | 0.09 | 0.04 | 1.12 |
| 　Bend | 0.005 | 0.2% | 0.05 | 0.05 | 0.57 |
| 　Cut | 0.024 | 0.8% | 0.14 | 0.13 | 2.16 |
| 　Debris | 0.005 | 0.1% | 0.04 | 0.04 | 0.21 |
| 　WeaponClash | 0.475 | 14.7% | 7.84 | 8.55 | 38.60 |
| 　ClashAfter | 0.002 | 0.1% | 0.09 | 0.07 | 0.87 |
| 　ClashPush | 0.002 | 0.1% | 0.02 | 0.03 | 0.53 |
| 　ContactSelf | 0.895 | 27.7% | 0.66 | 0.49 | 6.96 |
| 　ContactOther | 0.757 | 23.4% | 7.11 | 8.74 | 31.14 |
| 　ContactRepass | 0.158 | 4.9% | 0.99 | 1.21 | 3.25 |
| 　ContactClash | 0.458 | 14.2% | 7.69 | 8.40 | 37.44 |
| Disconnect | 0.002 | 0.1% | 0.07 | 0.10 | 0.46 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.19 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.044 | 1.4% | 0.30 | 0.10 | 8.51 |
| After | 0.004 | 0.1% | 0.02 | 0.02 | 0.36 |
| PostStep | 0.065 | 2.0% | 3.73 | 7.40 | 176.28 |
| 　PostDebris | 0.025 | 0.8% | 0.05 | 0.04 | 0.35 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.037 | 1.2% | 3.68 | 7.35 | 176.28 |
| 　KernelPrepare | 0.893 | 27.6% | 3.53 | 4.14 | 15.96 |
| 　KernelPose | 0.006 | 0.2% | 0.05 | 0.06 | 0.11 |
| 　KernelBlow | 1.020 | 31.5% | 9.84 | 11.48 | 24.13 |
| 　FinishReplay | 0.004 | 0.1% | 0.03 | 0.03 | 0.39 |
| 　KernelPrepareMiss | 0.684 | 21.1% | 2.50 | 2.78 | 8.93 |
| 　KernelBlowMiss | 0.229 | 7.1% | 3.09 | 3.43 | 13.12 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 5.5 / 4.3 | 5.9 / 2.8 | 7% | 0.895 / 0.49 | 3% |
| 相手の体（最初の掃き） | 14.3 / 15.4 | 5.2 / 19.0 | 47% | 0.757 / 8.74 | 46% |
| 掃き直し（2 回目以降） | 1.6 / 2.3 | 2.2 / 7.9 | 20% | 0.158 / 1.21 | 6% |
| 武器どうし | 15.2 / 16.5 | 2.7 / 10.4 | 26% | 0.458 / 8.40 | 45% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 39、Candidates 12300 / 35498、ScanSamples 242 / 677、ChunksTested 274 / 734、BridgeCells 0 / 0、FilledRebuildCells 1739 / 51934、BeamRebuildCells 331 / 26871、DistanceRebuildCells 350 / 14988、ChunksCleared 329 / 1501、NearSweepsSelf 6 / 3、NearSweepsOther 5 / 18、NearSweepsRepass 2 / 7、NearSweepsClash 3 / 10、CallsSelf 6 / 5、CallsOther 14 / 15、CallsRepass 2 / 2、CallsClash 15 / 16

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 15.95 s: **177.5**（破片 0、GC0 9）: PostStep 176.3・PostRound 176.3・Weapons 0.7・ContactSelf 0.6・SweepRun 0.5・RunCut 0.5
- 種 1 の 0.77 s: **42.6**（破片 0、GC0 0）: Weapons 38.9・WeaponClash 38.6・ContactClash 37.4・Snap 24.7・SnapStiffness 23.2・SweepSetup 11.1・Control 1.9・SweepRun 1.6・RunCut 1.5・DriveFighter 1.3・ApplyControl 1.3・SetupRelative 1.2・KernelBlow 1.2・Bepu 1.1・SnapSplit 1.1・FighterStanding 1.0・ClashAfter 0.6・ClashPush 0.5・Disconnect 0.5・KernelPrepare 0.4・SnapFind 0.4・Perception 0.3
- 種 1 の 3.12 s: **36.2**（破片 0、GC0 0）: Weapons 33.6・SweepRun 31.8・RunCut 31.3・ContactOther 31.1・KernelPrepare 16.0・KernelBlow 15.2・KernelPrepareMiss 8.9・KernelBlowMiss 1.6・ContactSelf 1.4・Bepu 1.1・Control 0.7・FighterSplit 0.6・DriveFighter 0.5・SweepSetup 0.5・ApplyControl 0.5・RunMass 0.4・FighterStanding 0.4・Cut 0.3・Snap 0.3
- 種 1 の 1.87 s: **35.4**（破片 0、GC0 0）: Weapons 30.7・SweepRun 28.5・RunCut 28.0・KernelBlow 24.1・ContactOther 14.9・WeaponClash 13.3・ContactClash 13.1・KernelBlowMiss 7.5・KernelPrepare 3.7・KernelPrepareMiss 2.8・Control 2.7・Bepu 1.8・ContactRepass 1.6・Perception 1.5・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・SweepSetup 0.6・Cut 0.4・RunMass 0.4・Snap 0.3
- 種 1 の 2.42 s: **30.0**（破片 0、GC0 0）: Bepu 15.5・Weapons 13.4・SweepRun 12.2・RunCut 12.0・KernelBlow 7.6・ContactOther 6.5・KernelPrepare 4.4・KernelPrepareMiss 3.9・KernelBlowMiss 3.1・WeaponClash 2.9・ContactClash 2.9・ContactRepass 2.2・ContactSelf 1.4・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.5・FighterStanding 0.4
- 種 1 の 1.88 s: **27.6**（破片 0、GC0 0）: Weapons 24.0・SweepRun 21.8・RunCut 21.8・KernelBlow 18.1・WeaponClash 14.0・ContactClash 13.8・KernelBlowMiss 13.1・ContactOther 8.2・KernelPrepare 3.6・KernelPrepareMiss 3.1・Bepu 1.8・Control 1.6・DriveFighter 1.1・ApplyControl 1.1・ContactRepass 1.0・FighterStanding 0.8・SweepSetup 0.7・Snap 0.4
- 種 1 の 3.13 s: **27.1**（破片 0、GC0 0）: Weapons 24.9・SweepRun 23.1・RunCut 22.5・ContactOther 20.6・KernelBlow 16.9・KernelPrepare 5.6・KernelPrepareMiss 3.3・ContactSelf 2.7・ContactRepass 0.9・Bepu 0.8・KernelBlowMiss 0.8・Control 0.7・DriveFighter 0.5・FighterSplit 0.5・ApplyControl 0.5・SweepSetup 0.5・RunMass 0.4・FighterStanding 0.4・Snap 0.4
- 種 1 の 1.85 s: **26.3**（破片 0、GC0 0）: Weapons 23.1・SweepRun 21.3・RunCut 21.0・KernelBlow 17.9・ContactOther 14.2・KernelBlowMiss 8.5・WeaponClash 8.1・ContactClash 8.0・KernelPrepare 3.0・KernelPrepareMiss 2.4・Bepu 1.7・Control 1.3・DriveFighter 1.0・ApplyControl 0.9・FighterStanding 0.7・SweepSetup 0.5・Snap 0.3
- 種 1 の 8.08 s: **23.3**（破片 1、GC0 0）: Weapons 13.4・SweepRun 12.7・RunCut 12.5・Bepu 9.1・ContactOther 7.5・KernelBlow 7.5・KernelPrepare 4.9・KernelPrepareMiss 4.4・WeaponClash 2.6・ContactClash 2.6・ContactRepass 2.1・KernelBlowMiss 2.1・ContactSelf 0.9・Control 0.4
- 種 1 の 2.05 s: **22.5**（破片 0、GC0 0）: Weapons 16.1・SweepRun 14.4・RunCut 14.3・KernelBlow 9.9・WeaponClash 8.1・ContactClash 8.0・ContactOther 6.3・Control 4.9・KernelPrepare 4.3・Perception 3.9・KernelBlowMiss 2.5・KernelPrepareMiss 2.5・Bepu 1.4・ContactRepass 1.2・DriveFighter 0.8・ApplyControl 0.8・Snap 0.7・FighterStanding 0.6・SnapFind 0.5・SweepSetup 0.4

