## perf katana（2026-12-01 00:52、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.2 s。物理 110・判断 78。
チェックサム（計測あり）: a2d15a61effa916d 18327cdd1b9abcb1
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.94 | 3.08 | 10.00 | 18.20 | 190.01 | 1.5% | 426 / 3 |
| 飛んでいる破片の数（描画の粒） | 184 | 91 | 678 | 920 | 975 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.489 | 12.4% | 1.41 | 1.62 | 10.80 |
| 　Perception | 0.110 | 2.8% | 0.51 | 0.73 | 9.15 |
| 　BotRead | 0.021 | 0.5% | 0.07 | 0.07 | 1.52 |
| 　DriveFighter | 0.343 | 8.7% | 0.80 | 0.78 | 10.69 |
| 　ApplyControl | 0.332 | 8.4% | 0.77 | 0.76 | 10.68 |
| 　FighterStamina | 0.052 | 1.3% | 0.12 | 0.12 | 0.94 |
| 　FighterStanding | 0.196 | 5.0% | 0.54 | 0.53 | 1.34 |
| 　FighterDown | 0.050 | 1.3% | 0.01 | 0.01 | 10.48 |
| 　ControlTail | 0.012 | 0.3% | 0.03 | 0.03 | 0.14 |
| PreBepu | 0.018 | 0.5% | 0.05 | 0.05 | 0.40 |
| 　Remember | 0.008 | 0.2% | 0.02 | 0.02 | 0.21 |
| Bepu | 0.622 | 15.8% | 1.96 | 2.48 | 22.72 |
| CanvasImpacts | 0.013 | 0.3% | 0.18 | 0.03 | 9.28 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| Weapons | 2.652 | 67.3% | 17.03 | 18.21 | 34.28 |
| 　MayTouch | 0.037 | 0.9% | 0.06 | 0.06 | 0.14 |
| 　SweepSetup | 0.144 | 3.7% | 1.13 | 1.52 | 17.29 |
| 　SetupRelative | 0.037 | 0.9% | 0.08 | 0.08 | 0.14 |
| 　SetupFar | 0.026 | 0.7% | 0.08 | 0.08 | 0.30 |
| 　SweepRun | 2.158 | 54.8% | 13.97 | 14.40 | 22.49 |
| 　RunCut | 2.117 | 53.8% | 13.37 | 13.77 | 21.83 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.00 | 0.02 |
| 　RunMass | 0.030 | 0.8% | 0.54 | 0.57 | 2.17 |
| 　Snap | 0.171 | 4.3% | 1.08 | 1.45 | 16.12 |
| 　SnapStiffness | 0.024 | 0.6% | 0.57 | 0.95 | 16.01 |
| 　SnapFind | 0.144 | 3.6% | 0.47 | 0.44 | 0.99 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 4.27 |
| 　Bend | 0.009 | 0.2% | 0.07 | 0.04 | 1.25 |
| 　Cut | 0.023 | 0.6% | 0.28 | 0.27 | 2.28 |
| 　Debris | 0.004 | 0.1% | 0.13 | 0.18 | 2.02 |
| 　WeaponClash | 0.452 | 11.5% | 5.44 | 5.89 | 23.91 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.15 | 1.96 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 1.486 | 37.7% | 4.52 | 5.52 | 15.57 |
| 　ContactOther | 0.590 | 15.0% | 6.51 | 6.26 | 20.98 |
| 　ContactClash | 0.437 | 11.1% | 5.31 | 5.72 | 23.81 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.02 | 0.69 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.22 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.041 | 1.1% | 0.65 | 0.56 | 9.25 |
| After | 0.006 | 0.2% | 0.04 | 0.05 | 0.54 |
| PostStep | 0.084 | 2.1% | 6.13 | 12.16 | 186.31 |
| 　PostDebris | 0.021 | 0.5% | 0.07 | 0.07 | 0.22 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.15 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.061 | 1.6% | 6.05 | 12.09 | 186.31 |
| 　KernelPrepare | 1.098 | 27.9% | 4.77 | 4.44 | 7.63 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.08 |
| 　KernelBlow | 1.007 | 25.6% | 8.54 | 9.26 | 18.09 |
| 　FinishReplay | 0.003 | 0.1% | 0.04 | 0.04 | 0.07 |
| 　KernelPrepareMiss | 0.795 | 20.2% | 3.58 | 3.40 | 7.16 |
| 　KernelBlowMiss | 0.113 | 2.9% | 0.69 | 0.63 | 3.00 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 10.7 / 12.8 | 10.9 / 11.7 | 20% | 1.486 / 5.52 | 32% |
| 相手の体（最初の掃き） | 10.8 / 13.6 | 5.4 / 29.9 | 52% | 0.590 / 6.26 | 36% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 6.9 / 7.5 | 3.2 / 15.8 | 28% | 0.437 / 5.72 | 33% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 20 / 63、Candidates 15769 / 60225、ScanSamples 146 / 955、ChunksTested 259 / 1019、BridgeCells 0 / 0、FilledRebuildCells 673 / 23016、BeamRebuildCells 363 / 11504、DistanceRebuildCells 396 / 15268、ChunksCleared 317 / 1795、NearSweepsSelf 11 / 11、NearSweepsOther 5 / 34、NearSweepsRepass 0 / 0、NearSweepsClash 3 / 17、CallsSelf 11 / 13、CallsOther 11 / 14、CallsRepass 0 / 0、CallsClash 7 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 35.12 s: **190.0**（破片 0、GC0 8）: PostStep 186.3・PostRound 186.3・Weapons 2.7・ContactSelf 2.5・SweepRun 2.2・RunCut 2.2・KernelPrepare 1.1・KernelBlow 1.1・KernelPrepareMiss 0.7・Bepu 0.6・Control 0.4
- 種 2 の 17.52 s: **105.7**（破片 0、GC0 6）: PostStep 103.8・PostRound 103.8・Weapons 1.1・ContactSelf 1.0・SweepRun 0.9・RunCut 0.9・Bepu 0.5・KernelPrepare 0.5・KernelBlow 0.4
- 種 1 の 12.07 s: **36.6**（破片 0、GC0 0）: Weapons 34.3・SweepRun 20.5・WeaponClash 20.3・ContactClash 20.2・RunCut 19.6・KernelBlow 13.4・SweepSetup 11.7・ContactOther 11.1・KernelPrepare 6.0・KernelPrepareMiss 4.3・ContactSelf 2.3・KernelBlowMiss 2.0・Snap 1.3・Bepu 0.9・RunMass 0.9・Control 0.7・SnapFind 0.7・SnapStiffness 0.5・DriveFighter 0.4・ApplyControl 0.4・Perception 0.3・Cut 0.3
- 種 1 の 1.82 s: **30.8**（破片 0、GC0 0）: Weapons 18.2・SweepRun 15.2・RunCut 14.7・WeaponClash 10.0・Bepu 9.8・ContactClash 9.8・KernelBlow 9.1・ContactOther 7.6・KernelPrepare 5.5・KernelPrepareMiss 4.3・Control 1.7・Snap 1.7・DriveFighter 1.3・ApplyControl 1.3・SnapStiffness 1.2・FighterStanding 1.0・KernelBlowMiss 1.0・SweepSetup 0.6・After 0.5・SnapFind 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 5.40 s: **30.6**（破片 0、GC0 0）: Weapons 18.7・SweepRun 17.0・RunCut 16.5・KernelBlow 10.5・Control 10.3・Perception 9.1・ContactSelf 7.6・ContactOther 6.1・KernelPrepare 5.9・WeaponClash 4.5・ContactClash 4.4・KernelPrepareMiss 4.1・Bepu 1.0・DriveFighter 0.8・KernelBlowMiss 0.8・ApplyControl 0.7・Snap 0.7・SnapFind 0.6・FighterStanding 0.5・RunMass 0.5・FighterSplit 0.4・BotRead 0.3・SweepSetup 0.3
- 種 1 の 0.77 s: **29.2**（破片 0、GC0 0）: Weapons 24.1・WeaponClash 23.9・ContactClash 23.8・Snap 16.1・SnapStiffness 16.0・SweepRun 7.6・RunCut 7.5・KernelPrepare 7.2・KernelPrepareMiss 7.2・Bepu 2.5・Control 2.3・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.2
- 種 1 の 1.80 s: **28.5**（破片 0、GC0 1）: Weapons 23.5・SweepRun 17.7・RunCut 17.0・WeaponClash 15.3・ContactClash 13.2・KernelBlow 12.1・ContactOther 7.4・KernelPrepare 4.8・KernelPrepareMiss 4.1・Bepu 2.8・Snap 2.5・SnapStiffness 2.2・Debris 2.0・ClashAfter 2.0・Control 1.9・DriveFighter 1.4・ApplyControl 1.4・KernelBlowMiss 1.1・FighterStanding 1.0・RunMass 0.6・Cut 0.4・SweepSetup 0.4
- 種 2 の 1.78 s: **25.7**（破片 0、GC0 0）: Weapons 23.7・SweepRun 22.5・RunCut 21.8・ContactOther 21.0・KernelBlow 18.1・KernelPrepare 3.7・KernelPrepareMiss 3.1・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.3・Control 0.9・Bepu 0.8・RunMass 0.6・Perception 0.5・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・SweepSetup 0.3
- 種 1 の 5.17 s: **25.0**（破片 0、GC0 0）: Weapons 20.1・SweepRun 17.5・RunCut 17.2・KernelBlow 11.6・ContactOther 7.8・ContactSelf 6.6・KernelPrepare 5.5・WeaponClash 4.8・ContactClash 4.7・KernelPrepareMiss 4.2・FighterSplit 2.3・Bepu 1.2・Control 1.1・Snap 1.0・DriveFighter 0.8・ApplyControl 0.7・SnapFind 0.6・KernelBlowMiss 0.6・FighterStanding 0.5・SweepSetup 0.5・Cut 0.4・SnapStiffness 0.3
- 種 1 の 5.53 s: **24.9**（破片 0、GC0 0）: Weapons 21.2・SweepRun 19.2・RunCut 18.4・ContactSelf 14.3・KernelBlow 12.7・KernelPrepare 5.5・KernelPrepareMiss 4.3・WeaponClash 4.1・ContactClash 4.1・ContactOther 2.1・Control 1.3・Bepu 1.1・KernelBlowMiss 1.0・FighterSplit 0.9・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.7・Snap 0.7・FighterStanding 0.6・SweepSetup 0.5・SnapFind 0.4・Perception 0.3

