## perf vfc2（2026-12-01 01:20、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.3 s。物理 110・判断 78。
チェックサム（計測あり）: 5d9f05cc63aaee07 8d060598c04c0a40
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.53 | 3.50 | 11.58 | 16.83 | 79.33 | 1.0% | 475 / 2 |
| 飛んでいる破片の数（描画の粒） | 201 | 158 | 575 | 896 | 950 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.566 | 12.5% | 1.14 | 1.02 | 11.38 |
| 　Perception | 0.121 | 2.7% | 0.22 | 0.20 | 1.70 |
| 　BotRead | 0.077 | 1.7% | 0.19 | 0.14 | 10.94 |
| 　DriveFighter | 0.350 | 7.7% | 0.61 | 0.64 | 3.89 |
| 　ApplyControl | 0.339 | 7.5% | 0.59 | 0.60 | 3.87 |
| 　FighterStamina | 0.058 | 1.3% | 0.10 | 0.11 | 1.33 |
| 　FighterStanding | 0.237 | 5.2% | 0.42 | 0.42 | 1.69 |
| 　FighterDown | 0.006 | 0.1% | 0.00 | 0.00 | 3.34 |
| 　ControlTail | 0.016 | 0.3% | 0.10 | 0.03 | 3.61 |
| PreBepu | 0.022 | 0.5% | 0.04 | 0.04 | 0.27 |
| 　Remember | 0.011 | 0.2% | 0.02 | 0.02 | 0.20 |
| Bepu | 0.722 | 15.9% | 1.85 | 2.14 | 20.72 |
| CanvasImpacts | 0.012 | 0.3% | 0.02 | 0.03 | 6.98 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.03 | 0.60 |
| Weapons | 3.103 | 68.5% | 23.45 | 32.02 | 77.22 |
| 　MayTouch | 0.042 | 0.9% | 0.07 | 0.07 | 0.39 |
| 　SweepSetup | 0.153 | 3.4% | 0.43 | 0.51 | 7.06 |
| 　SetupRelative | 0.044 | 1.0% | 0.07 | 0.05 | 0.34 |
| 　SetupFar | 0.028 | 0.6% | 0.16 | 0.25 | 4.90 |
| 　SweepRun | 2.644 | 58.4% | 21.21 | 28.79 | 75.94 |
| 　RunCut | 2.598 | 57.4% | 20.91 | 28.39 | 75.13 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.034 | 0.8% | 0.25 | 0.34 | 2.96 |
| 　Snap | 0.117 | 2.6% | 0.56 | 0.71 | 9.00 |
| 　SnapStiffness | 0.016 | 0.4% | 0.23 | 0.42 | 8.88 |
| 　SnapFind | 0.099 | 2.2% | 0.32 | 0.29 | 0.89 |
| 　Bend | 0.006 | 0.1% | 0.03 | 0.04 | 1.21 |
| 　Cut | 0.028 | 0.6% | 0.88 | 1.64 | 27.78 |
| 　Debris | 0.005 | 0.1% | 0.06 | 0.07 | 3.37 |
| 　WeaponClash | 0.101 | 2.2% | 0.23 | 0.30 | 6.51 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 1.35 |
| 　ClashPush | 0.003 | 0.1% | 0.00 | 0.00 | 0.05 |
| 　ContactSelf | 1.666 | 36.8% | 17.80 | 27.41 | 76.64 |
| 　ContactOther | 1.049 | 23.2% | 3.50 | 2.04 | 16.08 |
| 　ContactRepass | 0.153 | 3.4% | 0.80 | 0.40 | 4.56 |
| 　ContactClash | 0.089 | 2.0% | 0.21 | 0.28 | 6.49 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.13 |
| Kicks | 0.005 | 0.1% | 0.04 | 0.03 | 1.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| FighterSplit | 0.054 | 1.2% | 0.47 | 0.45 | 5.91 |
| After | 0.006 | 0.1% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.025 | 0.6% | 0.03 | 0.04 | 0.68 |
| 　PostDebris | 0.022 | 0.5% | 0.03 | 0.03 | 0.12 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.66 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 1.120 | 24.7% | 2.92 | 2.20 | 12.76 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.03 | 0.07 |
| 　KernelBlow | 1.466 | 32.4% | 17.93 | 26.14 | 73.54 |
| 　FinishReplay | 0.003 | 0.1% | 0.03 | 0.04 | 0.45 |
| 　KernelPrepareMiss | 0.896 | 19.8% | 2.19 | 1.52 | 12.35 |
| 　KernelBlowMiss | 0.310 | 6.8% | 1.96 | 2.41 | 10.67 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 5.0 / 7.5 | 5.5 / 9.1 | 57% | 1.666 / 27.41 | 91% |
| 相手の体（最初の掃き） | 9.5 / 9.0 | 7.8 / 4.9 | 30% | 1.049 / 2.04 | 7% |
| 掃き直し（2 回目以降） | 1.4 / 1.3 | 2.3 / 2.1 | 13% | 0.153 / 0.40 | 1% |
| 武器どうし | 4.0 / 4.0 | 0.8 / 0.0 | 0% | 0.089 / 0.28 | 1% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 30、Candidates 16587 / 32246、ScanSamples 182 / 540、ChunksTested 479 / 1441、BridgeCells 0 / 0、FilledRebuildCells 126 / 0、BeamRebuildCells 91 / 3449、DistanceRebuildCells 116 / 500、ChunksCleared 828 / 1449、NearSweepsSelf 6 / 8、NearSweepsOther 8 / 15、NearSweepsRepass 2 / 7、NearSweepsClash 1 / 0、CallsSelf 5 / 7、CallsOther 9 / 11、CallsRepass 1 / 2、CallsClash 4 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.63 s: **79.3**（破片 0、GC0 0）: Weapons 77.2・ContactSelf 76.6・SweepRun 75.9・RunCut 75.1・KernelBlow 73.5・KernelBlowMiss 5.9・KernelPrepare 1.5・Bepu 0.8・RunMass 0.7・KernelPrepareMiss 0.6・Control 0.6・Snap 0.6・FighterSplit 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.60 s: **76.6**（破片 0、GC0 0）: Weapons 73.5・ContactSelf 73.0・SweepRun 72.1・RunCut 71.6・KernelBlow 70.6・Control 1.2・Bepu 1.2・KernelPrepare 1.0・DriveFighter 0.8・ApplyControl 0.7・Snap 0.7・SnapFind 0.6・FighterStanding 0.5・FighterSplit 0.5・RunMass 0.4
- 種 1 の 8.62 s: **56.4**（破片 0、GC0 0）: Weapons 54.4・ContactSelf 54.1・SweepRun 53.6・RunCut 53.2・KernelBlow 51.8・KernelBlowMiss 7.2・KernelPrepare 1.3・Bepu 0.8・KernelPrepareMiss 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・Snap 0.3
- 種 1 の 8.65 s: **55.1**（破片 0、GC0 1）: Weapons 52.5・ContactSelf 51.9・SweepRun 51.4・RunCut 50.7・KernelBlow 49.2・KernelBlowMiss 2.9・KernelPrepare 1.4・Control 1.0・Bepu 0.8・DriveFighter 0.7・ApplyControl 0.7・RunMass 0.6・KernelPrepareMiss 0.6・Snap 0.5・FighterSplit 0.5・FighterStamina 0.4・SnapFind 0.4
- 種 1 の 8.67 s: **46.2**（破片 0、GC0 0）: Weapons 41.4・ContactSelf 41.1・SweepRun 40.7・RunCut 40.2・KernelBlow 38.9・FighterSplit 3.4・KernelBlowMiss 2.7・KernelPrepare 1.3・Bepu 0.7・KernelPrepareMiss 0.6・Control 0.6・RunMass 0.4・Snap 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 8.73 s: **40.1**（破片 0、GC0 0）: Weapons 38.4・ContactSelf 38.2・SweepRun 38.0・RunCut 37.6・KernelBlow 36.0・KernelPrepare 1.6・KernelPrepareMiss 1.0・KernelBlowMiss 1.0・Bepu 0.6・Control 0.5・FighterSplit 0.5・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 1.68 s: **40.0**（破片 0、GC0 0）: Weapons 36.7・ContactSelf 36.0・SweepRun 35.1・RunCut 34.4・KernelBlow 32.7・KernelBlowMiss 2.7・Control 1.9・KernelPrepare 1.7・Bepu 1.0・DriveFighter 0.9・ApplyControl 0.8・RunMass 0.6・FighterStanding 0.6・Perception 0.6・Snap 0.5・KernelPrepareMiss 0.4・BotRead 0.4・SnapFind 0.4
- 種 1 の 6.97 s: **39.7**（破片 0、GC0 0）: Weapons 27.7・SweepRun 18.7・RunCut 18.4・ContactOther 16.1・KernelPrepare 12.8・KernelPrepareMiss 12.4・Bepu 10.0・SweepSetup 7.1・WeaponClash 6.0・ContactClash 5.9・KernelBlow 5.5・SetupFar 4.9・ContactRepass 3.7・KernelBlowMiss 1.7・Control 1.4・DriveFighter 0.9・ApplyControl 0.9・ContactSelf 0.9・FighterStanding 0.6・Snap 0.5・Cut 0.5・SnapFind 0.4・Perception 0.3
- 種 2 の 8.75 s: **38.9**（破片 0、GC0 0）: Weapons 37.2・ContactSelf 37.0・SweepRun 36.8・RunCut 36.4・KernelBlow 33.9・KernelPrepare 2.5・KernelPrepareMiss 1.9・KernelBlowMiss 0.8・Bepu 0.6・Control 0.5・FighterSplit 0.4・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 32.05 s: **37.8**（破片 1、GC0 0）: Weapons 34.6・Cut 27.8・SweepRun 5.5・RunCut 5.2・ContactOther 4.2・KernelBlow 3.8・ContactSelf 1.9・Control 1.6・DriveFighter 1.4・KernelPrepare 1.4・Bepu 1.1・KernelPrepareMiss 0.9・ApplyControl 0.9・FighterStanding 0.6・SweepSetup 0.4・FighterSplit 0.4・Snap 0.4・RunMass 0.4・SnapFind 0.3・ContactRepass 0.3

