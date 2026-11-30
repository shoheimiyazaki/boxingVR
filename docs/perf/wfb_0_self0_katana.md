## perf katana（2026-12-01 00:52、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.4 s。物理 110・判断 78。
チェックサム（計測あり）: 6e78929f5fd08b1b a3ac354e51da9add
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.12 | 1.64 | 9.17 | 14.80 | 110.26 | 0.5% | 463 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 177 | 531 | 656 | 675 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.517 | 16.5% | 1.26 | 1.21 | 8.89 |
| 　Perception | 0.131 | 4.2% | 0.32 | 0.34 | 8.21 |
| 　BotRead | 0.023 | 0.7% | 0.07 | 0.05 | 0.81 |
| 　DriveFighter | 0.346 | 11.1% | 0.83 | 0.79 | 5.60 |
| 　ApplyControl | 0.333 | 10.7% | 0.80 | 0.74 | 3.83 |
| 　FighterStamina | 0.053 | 1.7% | 0.12 | 0.11 | 0.98 |
| 　FighterStanding | 0.226 | 7.2% | 0.58 | 0.54 | 3.55 |
| 　FighterDown | 0.017 | 0.5% | 0.00 | 0.00 | 3.64 |
| 　ControlTail | 0.014 | 0.4% | 0.03 | 0.03 | 0.28 |
| PreBepu | 0.021 | 0.7% | 0.05 | 0.05 | 0.46 |
| 　Remember | 0.009 | 0.3% | 0.02 | 0.02 | 0.11 |
| Bepu | 0.653 | 20.9% | 1.96 | 1.96 | 15.43 |
| CanvasImpacts | 0.014 | 0.4% | 0.03 | 0.02 | 8.73 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.11 |
| Weapons | 1.813 | 58.0% | 14.28 | 16.47 | 27.83 |
| 　MayTouch | 0.041 | 1.3% | 0.07 | 0.06 | 0.15 |
| 　SweepSetup | 0.165 | 5.3% | 1.10 | 1.81 | 17.37 |
| 　SetupRelative | 0.043 | 1.4% | 0.09 | 0.08 | 0.44 |
| 　SetupFar | 0.027 | 0.9% | 0.09 | 0.09 | 0.30 |
| 　SweepRun | 1.365 | 43.7% | 10.71 | 11.20 | 23.58 |
| 　RunCut | 1.321 | 42.3% | 10.44 | 10.87 | 22.90 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.033 | 1.1% | 0.22 | 0.28 | 1.89 |
| 　Snap | 0.092 | 3.0% | 1.25 | 1.76 | 13.82 |
| 　SnapStiffness | 0.017 | 0.5% | 0.53 | 0.95 | 13.61 |
| 　SnapFind | 0.072 | 2.3% | 0.59 | 0.56 | 1.32 |
| 　SnapSplit | 0.001 | 0.0% | 0.11 | 0.23 | 4.35 |
| 　Bend | 0.007 | 0.2% | 0.09 | 0.08 | 0.91 |
| 　Cut | 0.026 | 0.8% | 0.53 | 0.91 | 17.72 |
| 　Debris | 0.005 | 0.2% | 0.09 | 0.14 | 2.43 |
| 　WeaponClash | 0.517 | 16.5% | 5.60 | 6.87 | 26.34 |
| 　ClashAfter | 0.004 | 0.1% | 0.19 | 0.35 | 4.67 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.15 |
| 　ContactOther | 1.054 | 33.7% | 7.23 | 7.85 | 21.10 |
| 　ContactRepass | 0.119 | 3.8% | 0.67 | 0.59 | 2.56 |
| 　ContactClash | 0.494 | 15.8% | 5.36 | 6.47 | 25.36 |
| Disconnect | 0.003 | 0.1% | 0.04 | 0.07 | 1.14 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.20 |
| Elbows | 0.002 | 0.1% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.039 | 1.3% | 0.36 | 0.52 | 8.76 |
| After | 0.006 | 0.2% | 0.03 | 0.04 | 0.54 |
| PostStep | 0.047 | 1.5% | 2.32 | 4.60 | 109.41 |
| 　PostDebris | 0.021 | 0.7% | 0.04 | 0.04 | 0.17 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.18 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.024 | 0.8% | 2.28 | 4.56 | 109.41 |
| 　KernelPrepare | 0.747 | 23.9% | 4.50 | 4.30 | 7.93 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelBlow | 0.564 | 18.1% | 5.88 | 6.51 | 18.50 |
| 　FinishReplay | 0.004 | 0.1% | 0.03 | 0.03 | 5.82 |
| 　KernelPrepareMiss | 0.625 | 20.0% | 3.43 | 3.28 | 6.68 |
| 　KernelBlowMiss | 0.089 | 2.8% | 0.54 | 0.60 | 2.34 |
| （枠の外） | 0.005 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.9 / 19.8 | 8.9 / 35.1 | 59% | 1.054 / 7.85 | 53% |
| 掃き直し（2 回目以降） | 0.7 / 2.5 | 2.0 / 8.2 | 14% | 0.119 / 0.59 | 4% |
| 武器どうし | 13.7 / 11.8 | 4.0 / 16.8 | 28% | 0.494 / 6.47 | 43% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 64、Candidates 10884 / 62304、ScanSamples 129 / 718、ChunksTested 187 / 865、BridgeCells 0 / 0、FilledRebuildCells 1709 / 23003、BeamRebuildCells 374 / 15849、DistanceRebuildCells 359 / 13650、ChunksCleared 237 / 1830、NearSweepsSelf 0 / 0、NearSweepsOther 9 / 36、NearSweepsRepass 2 / 10、NearSweepsClash 4 / 19、CallsSelf 0 / 0、CallsOther 18 / 20、CallsRepass 1 / 3、CallsClash 14 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **110.3**（破片 0、GC0 8）: PostStep 109.4・PostRound 109.4・Bepu 0.5
- 種 1 の 1.82 s: **33.8**（破片 0、GC0 1）: Weapons 21.9・SweepRun 18.0・RunCut 17.6・WeaponClash 10.9・ContactClash 10.7・ContactOther 10.2・KernelBlow 9.5・Bepu 9.3・KernelPrepare 7.9・KernelPrepareMiss 6.7・Snap 2.3・Control 1.4・SnapStiffness 1.2・DriveFighter 1.1・ApplyControl 1.1・KernelBlowMiss 1.0・SnapFind 1.0・SweepSetup 1.0・FighterStanding 0.7・After 0.5・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 19.28 s: **31.1**（破片 2、GC0 0）: Weapons 27.8・Cut 17.7・SweepRun 8.6・RunCut 8.0・ContactOther 7.7・KernelBlow 4.5・KernelPrepare 3.5・KernelPrepareMiss 2.2・WeaponClash 1.8・ContactClash 1.7・Control 1.7・DriveFighter 1.2・Bepu 1.1・ApplyControl 0.7・Snap 0.7・SnapFind 0.6・FighterStanding 0.5・RunMass 0.5・Perception 0.5・SweepSetup 0.4・ContactRepass 0.4・FighterSplit 0.4・KernelBlowMiss 0.4
- 種 1 の 3.08 s: **30.0**（破片 0、GC0 1）: Weapons 26.7・WeaponClash 26.3・ContactClash 25.4・SweepSetup 17.4・Snap 7.0・SnapSplit 4.3・SnapStiffness 2.4・Control 1.9・SweepRun 1.0・RunCut 1.0・Perception 1.0・Bepu 0.9・DriveFighter 0.8・ApplyControl 0.8・ClashAfter 0.8・KernelBlow 0.6・FighterStanding 0.6・KernelPrepare 0.4
- 種 1 の 1.80 s: **28.3**（破片 0、GC0 0）: Weapons 24.5・SweepRun 19.2・RunCut 18.5・WeaponClash 15.3・KernelBlow 13.5・ContactClash 12.9・ContactOther 8.5・KernelPrepare 4.8・KernelPrepareMiss 4.1・Debris 2.4・ClashAfter 2.3・Bepu 2.0・Snap 1.7・Control 1.5・KernelBlowMiss 1.2・DriveFighter 1.1・SnapStiffness 1.1・ApplyControl 1.1・FighterStanding 0.8・SnapFind 0.6・RunMass 0.6・Cut 0.4・SweepSetup 0.4
- 種 2 の 1.78 s: **26.8**（破片 0、GC0 0）: Weapons 24.9・SweepRun 23.6・RunCut 22.9・ContactOther 21.1・KernelBlow 18.5・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.7・ContactRepass 1.0・Control 0.8・Bepu 0.8・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SweepSetup 0.4・Perception 0.4・SnapFind 0.4
- 種 1 の 1.90 s: **23.8**（破片 0、GC0 0）: Weapons 20.1・SweepRun 17.9・RunCut 17.9・ContactOther 13.2・KernelBlow 11.0・KernelPrepare 6.8・WeaponClash 6.0・ContactClash 5.9・KernelPrepareMiss 5.6・Bepu 2.0・Control 1.4・Snap 1.2・SnapFind 1.1・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・KernelBlowMiss 0.7・ContactRepass 0.6・SweepSetup 0.4
- 種 2 の 1.77 s: **20.2**（破片 0、GC0 1）: Weapons 18.7・SweepRun 16.6・RunCut 16.1・ContactOther 12.5・KernelBlow 10.3・KernelPrepare 5.7・KernelPrepareMiss 4.8・WeaponClash 4.6・ContactClash 4.6・KernelBlowMiss 1.8・ContactRepass 0.9・Bepu 0.8・Control 0.6・SweepSetup 0.6・Snap 0.6・RunMass 0.5・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.92 s: **19.9**（破片 0、GC0 0）: Weapons 16.0・SweepRun 13.1・RunCut 12.9・ContactOther 9.9・KernelPrepare 6.4・KernelBlow 6.4・WeaponClash 5.5・ContactClash 5.4・KernelPrepareMiss 5.3・Bepu 2.1・Snap 1.6・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.8・SnapStiffness 0.8・FighterStanding 0.7・KernelBlowMiss 0.6・Cut 0.5・SweepSetup 0.4
- 種 1 の 2.15 s: **19.7**（破片 0、GC0 0）: Weapons 16.6・SweepRun 14.2・RunCut 14.0・ContactOther 9.5・KernelBlow 8.7・WeaponClash 6.0・ContactClash 5.9・KernelPrepare 5.2・KernelPrepareMiss 4.0・Control 1.5・Snap 1.3・Bepu 1.1・DriveFighter 1.1・SnapFind 1.1・ApplyControl 1.1・FighterStanding 0.8・ContactRepass 0.6・SweepSetup 0.4・KernelBlowMiss 0.3

