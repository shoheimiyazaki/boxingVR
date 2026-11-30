## perf royale（2026-12-01 00:57、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 42.0 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.90 | 16.59 | 30.17 | 37.33 | 68.41 | 49.4% | 776 / 0 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.669 | 9.9% | 2.89 | 2.89 | 12.96 |
| 　Perception | 0.255 | 1.5% | 0.30 | 0.30 | 1.52 |
| 　BotRead | 0.328 | 1.9% | 1.01 | 1.01 | 11.67 |
| 　BotPerceive | 0.080 | 0.5% | 0.16 | 0.16 | 2.07 |
| 　BotRead2 | 0.046 | 0.3% | 0.13 | 0.13 | 2.58 |
| 　BotChoose | 0.018 | 0.1% | 0.02 | 0.02 | 7.55 |
| 　BotExecute | 0.017 | 0.1% | 0.02 | 0.02 | 1.21 |
| 　DriveFighter | 0.957 | 5.7% | 1.20 | 1.20 | 5.49 |
| 　ApplyControl | 0.923 | 5.5% | 1.14 | 1.14 | 5.34 |
| 　FighterStamina | 0.161 | 1.0% | 0.20 | 0.20 | 2.02 |
| 　FighterStanding | 0.561 | 3.3% | 0.68 | 0.68 | 2.10 |
| 　FighterDown | 0.078 | 0.5% | 0.05 | 0.05 | 3.34 |
| 　ControlTail | 0.067 | 0.4% | 0.27 | 0.27 | 4.13 |
| PreBepu | 0.050 | 0.3% | 0.06 | 0.06 | 0.34 |
| 　Remember | 0.025 | 0.1% | 0.03 | 0.03 | 0.31 |
| Bepu | 1.616 | 9.6% | 1.68 | 1.68 | 13.23 |
| CanvasImpacts | 0.029 | 0.2% | 0.04 | 0.04 | 0.53 |
| FistHits | 0.015 | 0.1% | 0.02 | 0.02 | 0.66 |
| Weapons | 13.076 | 77.4% | 40.69 | 40.69 | 63.34 |
| 　MayTouch | 0.589 | 3.5% | 0.76 | 0.76 | 1.49 |
| 　SweepSetup | 0.592 | 3.5% | 0.83 | 0.83 | 7.35 |
| 　SetupRelative | 0.155 | 0.9% | 0.17 | 0.17 | 0.50 |
| 　SetupFar | 0.114 | 0.7% | 0.16 | 0.16 | 0.79 |
| 　SweepRun | 9.650 | 57.1% | 33.46 | 33.46 | 59.09 |
| 　RunCut | 9.506 | 56.2% | 32.78 | 32.78 | 58.04 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.105 | 0.6% | 0.58 | 0.58 | 2.76 |
| 　Snap | 0.352 | 2.1% | 0.79 | 0.79 | 20.13 |
| 　SnapStiffness | 0.061 | 0.4% | 0.13 | 0.13 | 19.91 |
| 　SnapFind | 0.284 | 1.7% | 0.63 | 0.63 | 1.53 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.59 |
| 　Bend | 0.032 | 0.2% | 0.13 | 0.13 | 1.49 |
| 　Cut | 0.105 | 0.6% | 2.60 | 2.60 | 26.32 |
| 　Debris | 0.016 | 0.1% | 0.09 | 0.09 | 2.97 |
| 　WeaponClash | 2.411 | 14.3% | 5.72 | 5.72 | 23.38 |
| 　ClashAfter | 0.007 | 0.0% | 0.02 | 0.02 | 3.00 |
| 　ClashPush | 0.752 | 4.4% | 0.76 | 0.76 | 2.54 |
| 　ContactSelf | 4.021 | 23.8% | 18.09 | 18.09 | 44.50 |
| 　ContactOther | 4.537 | 26.8% | 11.77 | 11.77 | 22.54 |
| 　ContactRepass | 0.591 | 3.5% | 0.71 | 0.71 | 6.07 |
| 　ContactClash | 1.509 | 8.9% | 4.77 | 4.77 | 22.98 |
| Disconnect | 0.010 | 0.1% | 0.02 | 0.02 | 0.48 |
| Kicks | 0.159 | 0.9% | 0.27 | 0.27 | 4.11 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.40 |
| FighterSplit | 0.155 | 0.9% | 0.72 | 0.72 | 8.20 |
| After | 0.019 | 0.1% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.091 | 0.5% | 0.15 | 0.15 | 0.53 |
| 　PostDebris | 0.077 | 0.5% | 0.11 | 0.11 | 0.38 |
| 　PostWounds | 0.002 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.008 | 0.0% | 0.02 | 0.02 | 0.31 |
| 　KernelPrepare | 5.628 | 33.3% | 12.96 | 12.96 | 19.25 |
| 　KernelPose | 0.013 | 0.1% | 0.03 | 0.03 | 0.24 |
| 　KernelBlow | 3.834 | 22.7% | 19.73 | 19.73 | 42.41 |
| 　FinishReplay | 0.014 | 0.1% | 0.06 | 0.06 | 5.94 |
| 　KernelPrepareMiss | 4.523 | 26.8% | 9.02 | 9.02 | 16.51 |
| 　KernelBlowMiss | 0.626 | 3.7% | 1.36 | 1.36 | 7.16 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.2 / 24.3 | 17.8 / 29.5 | 27% | 4.021 / 18.09 | 51% |
| 相手の体（最初の掃き） | 228.8 / 229.7 | 33.3 / 51.5 | 48% | 4.537 / 11.77 | 33% |
| 掃き直し（2 回目以降） | 17.9 / 32.8 | 7.7 / 9.1 | 8% | 0.591 / 0.71 | 2% |
| 武器どうし | 215.8 / 212.1 | 9.6 / 17.9 | 17% | 1.509 / 4.77 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 109、Candidates 81369 / 178485、ScanSamples 517 / 949、ChunksTested 1394 / 3020、BridgeCells 0 / 0、FilledRebuildCells 1641 / 1570、BeamRebuildCells 457 / 724、DistanceRebuildCells 543 / 1418、ChunksCleared 1477 / 3531、NearSweepsSelf 18 / 30、NearSweepsOther 33 / 52、NearSweepsRepass 8 / 9、NearSweepsClash 10 / 18、CallsSelf 19 / 24、CallsOther 229 / 230、CallsRepass 18 / 33、CallsClash 216 / 212

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **68.4**（破片 0、GC0 0）: Weapons 63.3・SweepRun 59.1・RunCut 58.0・ContactSelf 44.5・KernelBlow 42.4・KernelPrepare 15.5・KernelPrepareMiss 10.3・ContactOther 10.2・WeaponClash 6.1・ContactClash 5.2・Control 2.1・KernelBlowMiss 1.4・Bepu 1.2・FighterSplit 1.0・DriveFighter 0.9・RunMass 0.9・ApplyControl 0.9・ClashPush 0.8・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・SweepSetup 0.6・BotRead 0.5・Cut 0.5・Kicks 0.5・ContactRepass 0.5・ControlTail 0.4
- 種 1 の 6.72 s: **65.5**（破片 1、GC0 1）: Weapons 59.8・SweepRun 29.8・RunCut 29.5・Cut 26.3・KernelPrepare 17.8・ContactOther 15.4・KernelBlow 11.6・WeaponClash 10.6・KernelPrepareMiss 10.2・ContactClash 10.0・ContactSelf 5.4・KernelBlowMiss 3.3・Control 3.0・DriveFighter 1.8・Bepu 1.7・ApplyControl 1.3・FighterStanding 1.0・SweepSetup 0.7・MayTouch 0.6・Snap 0.5・FighterSplit 0.5・BotRead 0.5・ContactRepass 0.4・SnapFind 0.4・ClashPush 0.4・ControlTail 0.4・Kicks 0.3
- 種 1 の 6.62 s: **64.9**（破片 0、GC0 0）: Weapons 53.5・SweepRun 49.1・RunCut 48.0・ContactSelf 36.7・KernelBlow 33.5・KernelPrepare 14.4・KernelPrepareMiss 9.4・ContactOther 8.8・FighterSplit 7.1・WeaponClash 6.0・ContactClash 5.0・Control 2.3・KernelBlowMiss 1.3・Bepu 1.3・DriveFighter 1.0・Snap 1.0・ApplyControl 0.9・RunMass 0.9・ClashPush 0.8・SnapFind 0.8・MayTouch 0.7・FighterStanding 0.7・BotRead 0.5・Kicks 0.5・SweepSetup 0.5・ControlTail 0.4・Cut 0.3
- 種 1 の 6.58 s: **62.1**（破片 0、GC0 0）: Weapons 57.2・SweepRun 53.0・RunCut 52.1・ContactSelf 37.3・KernelBlow 34.4・KernelPrepare 17.6・KernelPrepareMiss 13.2・ContactOther 11.0・WeaponClash 6.4・ContactClash 5.4・KernelBlowMiss 2.2・Control 2.1・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・RunMass 0.8・MayTouch 0.7・FighterSplit 0.7・Snap 0.7・ContactRepass 0.6・FighterStanding 0.6・SweepSetup 0.5・BotRead 0.5・SnapFind 0.5・ControlTail 0.4・Kicks 0.4・Cut 0.3
- 種 1 の 6.57 s: **59.0**（破片 0、GC0 0）: Weapons 54.2・SweepRun 49.9・RunCut 48.8・ContactSelf 32.4・KernelBlow 30.2・KernelPrepare 18.4・KernelPrepareMiss 13.0・ContactOther 12.3・WeaponClash 6.9・ContactClash 5.9・Control 2.1・KernelBlowMiss 1.6・Bepu 1.2・RunMass 0.9・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.8・ClashPush 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.6・ContactRepass 0.6・BotRead 0.5・SweepSetup 0.5・SnapFind 0.5・ControlTail 0.4・Kicks 0.3・Cut 0.3
- 種 1 の 5.78 s: **49.2**（破片 0、GC0 1）: Weapons 43.9・SweepRun 39.6・RunCut 38.8・KernelBlow 34.6・ContactSelf 33.8・ContactOther 7.4・KernelPrepare 4.1・KernelPrepareMiss 2.3・Control 2.2・Snap 1.4・Bepu 1.3・SnapFind 1.3・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・Kicks 0.8・FighterSplit 0.7・MayTouch 0.6・WeaponClash 0.6・FighterStanding 0.6・KernelBlowMiss 0.6・BotRead 0.5・ControlTail 0.5・SweepSetup 0.4・ClashPush 0.3・ContactRepass 0.3
- 種 1 の 4.22 s: **49.1**（破片 0、GC0 1）: Weapons 44.9・SweepRun 26.6・RunCut 26.4・ContactOther 16.0・KernelPrepare 13.9・Cut 13.8・WeaponClash 12.9・KernelBlow 12.4・ContactClash 11.9・KernelPrepareMiss 9.2・Control 1.7・Bepu 1.6・KernelBlowMiss 1.0・SweepSetup 0.9・Snap 0.9・DriveFighter 0.8・ApplyControl 0.8・ClashPush 0.7・SnapFind 0.7・ContactRepass 0.6・FighterStanding 0.6・MayTouch 0.5・PostStep 0.5・BotRead 0.4・PostWounds 0.3
- 種 1 の 6.55 s: **48.5**（破片 0、GC0 1）: Weapons 43.8・SweepRun 39.2・RunCut 38.3・KernelBlow 21.4・ContactSelf 19.5・KernelPrepare 16.8・ContactOther 14.1・KernelPrepareMiss 12.5・WeaponClash 7.3・ContactClash 6.3・Control 2.1・KernelBlowMiss 1.3・Bepu 1.2・DriveFighter 1.0・ApplyControl 0.9・ContactRepass 0.9・SweepSetup 0.9・ClashPush 0.8・RunMass 0.8・MayTouch 0.7・FighterSplit 0.7・FighterStanding 0.6・Snap 0.6・Cut 0.5・SnapFind 0.5・BotRead 0.4・ControlTail 0.4・Kicks 0.3
- 種 1 の 5.80 s: **47.0**（破片 0、GC0 0）: Weapons 42.1・SweepRun 37.5・RunCut 36.9・KernelBlow 33.2・ContactSelf 30.8・ContactOther 8.8・KernelPrepare 3.6・Control 2.4・Snap 1.7・SnapFind 1.5・Bepu 1.4・DriveFighter 0.9・KernelPrepareMiss 0.9・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.6・WeaponClash 0.6・BotRead 0.5・ControlTail 0.5・RunMass 0.5・Kicks 0.4・SweepSetup 0.4・FighterSplit 0.4・ClashPush 0.3・KernelBlowMiss 0.3
- 種 2 の 18.87 s: **44.2**（破片 1、GC0 0）: Weapons 39.8・SweepRun 35.0・RunCut 34.1・ContactSelf 32.6・KernelBlow 27.4・KernelPrepare 6.6・KernelPrepareMiss 3.7・ContactOther 3.0・Bepu 2.0・Control 1.8・WeaponClash 1.3・ContactRepass 1.0・Snap 1.0・SnapFind 0.9・RunMass 0.9・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・MayTouch 0.7・SweepSetup 0.7・BotRead 0.6・FighterStanding 0.4・BotPerceive 0.4・KernelBlowMiss 0.4・ContactClash 0.3・FighterSplit 0.3

