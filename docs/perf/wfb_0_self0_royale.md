## perf royale（2026-12-01 00:59、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 35.7 s。物理 110・判断 78。
チェックサム（計測あり）: eb94e37337fb120e 7dce4ffe04852ba2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.23 | 12.75 | 29.22 | 37.62 | 72.92 | 33.6% | 603 / 0 |
| 飛んでいる破片の数（描画の粒） | 749 | 590 | 1997 | 2383 | 2454 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.731 | 12.2% | 3.75 | 3.75 | 16.91 |
| 　Perception | 0.240 | 1.7% | 0.27 | 0.27 | 1.35 |
| 　BotRead | 0.381 | 2.7% | 1.25 | 1.25 | 13.06 |
| 　BotPerceive | 0.083 | 0.6% | 0.29 | 0.29 | 2.37 |
| 　BotRead2 | 0.049 | 0.3% | 0.12 | 0.12 | 2.64 |
| 　BotChoose | 0.019 | 0.1% | 0.02 | 0.02 | 7.86 |
| 　BotExecute | 0.015 | 0.1% | 0.03 | 0.03 | 1.20 |
| 　DriveFighter | 0.968 | 6.8% | 1.69 | 1.69 | 10.52 |
| 　ApplyControl | 0.922 | 6.5% | 1.60 | 1.60 | 9.22 |
| 　FighterStamina | 0.166 | 1.2% | 0.26 | 0.26 | 3.13 |
| 　FighterStanding | 0.628 | 4.4% | 1.13 | 1.13 | 8.25 |
| 　FighterDown | 0.008 | 0.1% | 0.00 | 0.00 | 5.43 |
| 　ControlTail | 0.078 | 0.5% | 0.27 | 0.27 | 4.82 |
| PreBepu | 0.052 | 0.4% | 0.08 | 0.08 | 0.35 |
| 　Remember | 0.026 | 0.2% | 0.04 | 0.04 | 0.32 |
| Bepu | 1.557 | 10.9% | 2.50 | 2.50 | 16.60 |
| CanvasImpacts | 0.026 | 0.2% | 0.04 | 0.04 | 0.94 |
| FistHits | 0.014 | 0.1% | 0.04 | 0.04 | 0.55 |
| Weapons | 10.316 | 72.5% | 36.60 | 36.60 | 60.90 |
| 　MayTouch | 0.524 | 3.7% | 0.98 | 0.98 | 3.64 |
| 　SweepSetup | 0.501 | 3.5% | 1.51 | 1.51 | 9.18 |
| 　SetupRelative | 0.126 | 0.9% | 0.27 | 0.27 | 0.78 |
| 　SetupFar | 0.095 | 0.7% | 0.26 | 0.26 | 0.67 |
| 　SweepRun | 7.079 | 49.7% | 26.49 | 26.49 | 35.46 |
| 　RunCut | 6.965 | 48.9% | 25.91 | 25.91 | 34.32 |
| 　RunSeparate | 0.002 | 0.0% | 0.05 | 0.05 | 0.96 |
| 　RunMass | 0.080 | 0.6% | 0.41 | 0.41 | 2.30 |
| 　Snap | 0.240 | 1.7% | 1.24 | 1.24 | 24.98 |
| 　SnapStiffness | 0.058 | 0.4% | 0.24 | 0.24 | 24.73 |
| 　SnapFind | 0.174 | 1.2% | 0.96 | 0.96 | 1.91 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 4.63 |
| 　Bend | 0.032 | 0.2% | 0.09 | 0.09 | 1.59 |
| 　Cut | 0.111 | 0.8% | 2.06 | 2.06 | 26.99 |
| 　Debris | 0.016 | 0.1% | 0.12 | 0.12 | 3.30 |
| 　WeaponClash | 3.354 | 23.6% | 10.52 | 10.52 | 28.84 |
| 　ClashAfter | 0.012 | 0.1% | 0.06 | 0.06 | 3.35 |
| 　ClashPush | 0.977 | 6.9% | 1.95 | 1.95 | 6.42 |
| 　ContactOther | 5.254 | 36.9% | 19.88 | 19.88 | 26.49 |
| 　ContactRepass | 0.309 | 2.2% | 1.38 | 1.38 | 3.50 |
| 　ContactClash | 2.212 | 15.5% | 8.22 | 8.22 | 28.35 |
| Disconnect | 0.012 | 0.1% | 0.08 | 0.08 | 0.57 |
| Kicks | 0.273 | 1.9% | 0.40 | 0.40 | 8.06 |
| Elbows | 0.003 | 0.0% | 0.01 | 0.01 | 0.33 |
| FighterSplit | 0.127 | 0.9% | 0.98 | 0.98 | 14.31 |
| After | 0.017 | 0.1% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.094 | 0.7% | 0.18 | 0.18 | 4.81 |
| 　PostDebris | 0.082 | 0.6% | 0.13 | 0.13 | 4.77 |
| 　PostWounds | 0.002 | 0.0% | 0.02 | 0.02 | 0.33 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　PostRound | 0.006 | 0.0% | 0.02 | 0.02 | 0.24 |
| 　KernelPrepare | 4.632 | 32.5% | 15.21 | 15.21 | 28.23 |
| 　KernelPose | 0.013 | 0.1% | 0.06 | 0.06 | 0.26 |
| 　KernelBlow | 2.292 | 16.1% | 10.53 | 10.53 | 17.08 |
| 　FinishReplay | 0.012 | 0.1% | 0.10 | 0.10 | 4.23 |
| 　KernelPrepareMiss | 3.872 | 27.2% | 12.38 | 12.38 | 24.73 |
| 　KernelBlowMiss | 0.444 | 3.1% | 1.26 | 1.26 | 4.77 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 223.5 / 225.5 | 36.7 / 85.4 | 65% | 5.254 / 19.88 | 67% |
| 掃き直し（2 回目以降） | 7.1 / 20.8 | 4.2 / 15.3 | 12% | 0.309 / 1.38 | 5% |
| 武器どうし | 208.2 / 201.2 | 14.8 / 30.4 | 23% | 2.212 / 8.22 | 28% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 57 / 134、Candidates 60912 / 170674、ScanSamples 485 / 1135、ChunksTested 792 / 2378、BridgeCells 0 / 0、FilledRebuildCells 2049 / 5040、BeamRebuildCells 603 / 681、DistanceRebuildCells 575 / 633、ChunksCleared 848 / 2024、NearSweepsSelf 0 / 0、NearSweepsOther 37 / 85、NearSweepsRepass 4 / 15、NearSweepsClash 15 / 30、CallsSelf 0 / 0、CallsOther 223 / 226、CallsRepass 7 / 21、CallsClash 208 / 201

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 14.40 s: **72.9**（破片 2、GC0 0）: Weapons 56.9・ContactOther 26.5・SweepRun 26.2・RunCut 25.8・KernelPrepare 18.5・WeaponClash 17.1・KernelPrepareMiss 17.0・Control 11.7・DriveFighter 9.6・ContactClash 9.5・ApplyControl 9.2・SweepSetup 8.6・FighterStanding 8.3・KernelBlow 6.6・ClashPush 6.4・Bepu 3.7・MayTouch 2.9・KernelBlowMiss 2.5・ContactRepass 1.4・Perception 1.0・Snap 0.9・SetupRelative 0.8・SnapFind 0.8・SetupFar 0.7・FighterStamina 0.5・BotRead 0.4
- 種 1 の 9.62 s: **67.2**（破片 1、GC0 0）: Weapons 60.9・Cut 27.0・SweepRun 26.7・RunCut 25.6・ContactOther 21.6・KernelPrepare 14.9・KernelPrepareMiss 12.5・KernelBlow 10.5・WeaponClash 9.2・ContactClash 5.9・ClashPush 3.2・Control 3.0・Bepu 2.1・DriveFighter 1.8・ContactRepass 1.5・ApplyControl 1.3・RunMass 1.1・SweepSetup 1.1・KernelBlowMiss 1.0・FighterStanding 0.9・FighterSplit 0.9・BotRead 0.9・Snap 0.8・SnapFind 0.7・BotPerceive 0.7・MayTouch 0.6
- 種 1 の 4.87 s: **54.1**（破片 0、GC0 0）: Weapons 47.1・SweepRun 35.5・RunCut 34.3・KernelPrepare 28.2・KernelPrepareMiss 24.7・WeaponClash 22.4・ContactClash 19.8・ContactOther 17.6・KernelBlow 5.7・MayTouch 3.6・Control 3.2・Bepu 2.4・DriveFighter 2.1・ApplyControl 2.0・ClashPush 2.0・SweepSetup 1.4・FighterStanding 1.2・FinishReplay 1.1・RunSeparate 1.0・BotRead 0.7・ContactRepass 0.6・KernelBlowMiss 0.5・FighterStamina 0.5・FighterSplit 0.5・Snap 0.4・SetupFar 0.4
- 種 1 の 4.25 s: **53.5**（破片 0、GC0 0）: Weapons 48.4・SweepRun 26.7・RunCut 26.5・Cut 16.2・ContactOther 16.1・KernelPrepare 15.5・WeaponClash 13.9・ContactClash 12.8・KernelBlow 10.9・KernelPrepareMiss 9.8・Control 2.2・Bepu 1.6・DriveFighter 1.3・ApplyControl 1.2・Snap 1.2・SweepSetup 1.1・FighterStanding 0.9・SnapFind 0.8・ClashPush 0.8・KernelBlowMiss 0.8・MayTouch 0.6・BotRead 0.6・PostStep 0.4・ContactRepass 0.4・SnapStiffness 0.3・PostWounds 0.3
- 種 1 の 14.42 s: **49.5**（破片 2、GC0 1）: Weapons 35.3・SweepRun 20.1・RunCut 20.0・ContactOther 18.6・KernelPrepare 16.2・KernelPrepareMiss 15.5・WeaponClash 11.0・Control 7.3・Bepu 6.3・ContactClash 6.1・ClashPush 4.4・SweepSetup 3.5・KernelBlow 3.4・DriveFighter 2.9・ApplyControl 2.7・KernelBlowMiss 2.1・FighterStanding 1.6・MayTouch 1.5・FighterStamina 0.7・SetupRelative 0.7・SetupFar 0.7・Perception 0.4・BotRead 0.4・Snap 0.3
- 種 1 の 7.15 s: **48.8**（破片 0、GC0 0）: Weapons 39.7・SweepRun 32.5・RunCut 31.7・ContactOther 25.2・KernelPrepare 17.7・KernelPrepareMiss 15.3・KernelBlow 13.8・WeaponClash 8.9・ContactClash 7.7・Control 5.6・ControlTail 3.3・ContactRepass 2.7・Snap 1.9・SnapFind 1.6・Bepu 1.6・KernelBlowMiss 1.4・DriveFighter 1.2・ApplyControl 1.1・FighterSplit 0.9・ClashPush 0.9・BotRead 0.9・SweepSetup 0.9・MayTouch 0.8・FighterStanding 0.7・RunMass 0.7・Cut 0.5・Kicks 0.5
- 種 2 の 9.93 s: **44.2**（破片 1、GC0 1）: Weapons 39.1・SweepRun 29.1・RunCut 28.9・KernelPrepare 22.1・WeaponClash 17.1・KernelPrepareMiss 16.1・ContactOther 15.9・ContactClash 14.8・KernelBlow 6.6・Control 2.5・ContactRepass 2.2・Bepu 2.1・KernelBlowMiss 1.9・ClashPush 1.8・SweepSetup 1.5・MayTouch 1.2・DriveFighter 1.2・ApplyControl 1.1・Snap 0.8・BotRead 0.8・FighterStanding 0.7・SnapFind 0.6・SetupFar 0.4・Perception 0.3・SetupRelative 0.3
- 種 1 の 9.97 s: **43.9**（破片 2、GC0 1）: Weapons 25.4・SweepRun 19.4・RunCut 19.0・ContactOther 15.4・FighterSplit 14.3・KernelPrepare 12.6・KernelPrepareMiss 10.7・WeaponClash 6.9・KernelBlow 6.4・ContactClash 4.4・ClashPush 2.3・Control 2.0・Bepu 1.7・ContactRepass 1.3・KernelBlowMiss 1.2・SweepSetup 1.1・DriveFighter 0.9・ApplyControl 0.9・BotRead 0.7・FighterStanding 0.6・MayTouch 0.6・BotPerceive 0.5・Snap 0.4・SnapFind 0.3・PostStep 0.3
- 種 1 の 7.13 s: **43.5**（破片 0、GC0 0）: Weapons 37.0・SweepRun 31.2・RunCut 30.3・ContactOther 23.8・KernelPrepare 16.8・KernelPrepareMiss 13.5・KernelBlow 13.3・WeaponClash 9.6・ContactClash 8.4・Control 2.2・Snap 1.9・Bepu 1.5・SnapFind 1.5・ContactRepass 1.4・Kicks 1.4・SweepSetup 1.1・KernelBlowMiss 1.0・DriveFighter 1.0・ClashPush 0.9・ApplyControl 0.9・FighterSplit 0.8・RunMass 0.8・MayTouch 0.8・FighterStanding 0.6・BotRead 0.5・ControlTail 0.4・Cut 0.4・SnapStiffness 0.4
- 種 1 の 7.25 s: **42.7**（破片 0、GC0 1）: Weapons 37.3・SweepRun 30.1・RunCut 29.3・ContactOther 23.4・KernelBlow 17.1・KernelPrepare 12.1・WeaponClash 10.1・ContactClash 9.1・KernelPrepareMiss 8.1・Snap 2.5・Bepu 2.4・Control 2.0・SnapFind 1.7・ContactRepass 1.4・KernelBlowMiss 1.2・DriveFighter 0.9・ApplyControl 0.9・SnapStiffness 0.8・ClashPush 0.7・BotRead 0.7・FighterSplit 0.7・RunMass 0.7・MayTouch 0.7・SweepSetup 0.6・Cut 0.6・FighterStanding 0.6

