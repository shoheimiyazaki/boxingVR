## perf royale（2026-12-01 01:24、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 41.4 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.63 | 16.04 | 29.52 | 36.71 | 69.61 | 45.9% | 777 / 0 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.598 | 9.6% | 2.69 | 2.69 | 12.78 |
| 　Perception | 0.240 | 1.4% | 0.28 | 0.28 | 0.93 |
| 　BotRead | 0.310 | 1.9% | 0.99 | 0.99 | 11.51 |
| 　BotPerceive | 0.077 | 0.5% | 0.15 | 0.15 | 1.87 |
| 　BotRead2 | 0.043 | 0.3% | 0.11 | 0.11 | 2.46 |
| 　BotChoose | 0.018 | 0.1% | 0.02 | 0.02 | 8.85 |
| 　BotExecute | 0.014 | 0.1% | 0.02 | 0.02 | 1.11 |
| 　DriveFighter | 0.922 | 5.5% | 0.97 | 0.97 | 5.35 |
| 　ApplyControl | 0.890 | 5.4% | 0.92 | 0.92 | 5.31 |
| 　FighterStamina | 0.151 | 0.9% | 0.16 | 0.16 | 0.81 |
| 　FighterStanding | 0.547 | 3.3% | 0.62 | 0.62 | 2.67 |
| 　FighterDown | 0.076 | 0.5% | 0.02 | 0.02 | 3.77 |
| 　ControlTail | 0.066 | 0.4% | 0.33 | 0.33 | 4.21 |
| PreBepu | 0.048 | 0.3% | 0.04 | 0.04 | 0.34 |
| 　Remember | 0.023 | 0.1% | 0.02 | 0.02 | 0.31 |
| Bepu | 1.607 | 9.7% | 1.56 | 1.56 | 13.69 |
| CanvasImpacts | 0.026 | 0.2% | 0.03 | 0.03 | 0.54 |
| FistHits | 0.013 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 12.901 | 77.6% | 40.99 | 40.99 | 63.89 |
| 　MayTouch | 0.598 | 3.6% | 0.75 | 0.75 | 1.35 |
| 　SweepSetup | 0.560 | 3.4% | 0.94 | 0.94 | 6.02 |
| 　SetupRelative | 0.151 | 0.9% | 0.16 | 0.16 | 0.83 |
| 　SetupFar | 0.108 | 0.6% | 0.14 | 0.14 | 0.53 |
| 　SweepRun | 9.552 | 57.4% | 34.39 | 34.39 | 57.95 |
| 　RunCut | 9.412 | 56.6% | 33.67 | 33.67 | 56.93 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.103 | 0.6% | 0.62 | 0.62 | 1.63 |
| 　Snap | 0.328 | 2.0% | 0.77 | 0.77 | 20.95 |
| 　SnapStiffness | 0.057 | 0.3% | 0.15 | 0.15 | 20.71 |
| 　SnapFind | 0.264 | 1.6% | 0.61 | 0.61 | 1.12 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.37 |
| 　Bend | 0.029 | 0.2% | 0.11 | 0.11 | 0.84 |
| 　Cut | 0.103 | 0.6% | 2.13 | 2.13 | 29.17 |
| 　Debris | 0.016 | 0.1% | 0.13 | 0.13 | 2.87 |
| 　WeaponClash | 2.392 | 14.4% | 6.02 | 6.02 | 24.34 |
| 　ClashAfter | 0.007 | 0.0% | 0.03 | 0.03 | 2.90 |
| 　ClashPush | 0.747 | 4.5% | 0.71 | 0.71 | 2.18 |
| 　ContactSelf | 4.204 | 25.3% | 19.30 | 19.30 | 44.12 |
| 　ContactOther | 4.265 | 25.6% | 11.14 | 11.14 | 18.28 |
| 　ContactRepass | 0.528 | 3.2% | 0.66 | 0.66 | 3.72 |
| 　ContactClash | 1.499 | 9.0% | 5.11 | 5.11 | 23.88 |
| Disconnect | 0.007 | 0.0% | 0.02 | 0.02 | 0.53 |
| Kicks | 0.161 | 1.0% | 0.46 | 0.46 | 4.71 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.30 |
| FighterSplit | 0.151 | 0.9% | 0.76 | 0.76 | 7.65 |
| After | 0.019 | 0.1% | 0.03 | 0.03 | 0.41 |
| PostStep | 0.086 | 0.5% | 0.13 | 0.13 | 0.56 |
| 　PostDebris | 0.072 | 0.4% | 0.09 | 0.09 | 0.23 |
| 　PostWounds | 0.002 | 0.0% | 0.02 | 0.02 | 0.28 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.008 | 0.0% | 0.02 | 0.02 | 0.28 |
| 　KernelPrepare | 5.602 | 33.7% | 12.24 | 12.24 | 19.66 |
| 　KernelPose | 0.012 | 0.1% | 0.03 | 0.03 | 0.11 |
| 　KernelBlow | 3.770 | 22.7% | 21.35 | 21.35 | 41.19 |
| 　FinishReplay | 0.012 | 0.1% | 0.06 | 0.06 | 3.96 |
| 　KernelPrepareMiss | 4.502 | 27.1% | 8.15 | 8.15 | 15.11 |
| 　KernelBlowMiss | 0.619 | 3.7% | 1.36 | 1.36 | 7.36 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.9 / 25.4 | 19.9 / 29.6 | 28% | 4.204 / 19.30 | 53% |
| 相手の体（最初の掃き） | 228.3 / 219.0 | 31.6 / 49.3 | 47% | 4.265 / 11.14 | 31% |
| 掃き直し（2 回目以降） | 17.8 / 34.0 | 7.3 / 9.3 | 9% | 0.528 / 0.66 | 2% |
| 武器どうし | 215.8 / 192.6 | 9.6 / 17.8 | 17% | 1.499 / 5.11 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 107、Candidates 81369 / 172113、ScanSamples 517 / 914、ChunksTested 1394 / 3092、BridgeCells 0 / 0、FilledRebuildCells 1641 / 6217、BeamRebuildCells 457 / 995、DistanceRebuildCells 543 / 494、ChunksCleared 1477 / 3213、NearSweepsSelf 20 / 30、NearSweepsOther 32 / 49、NearSweepsRepass 7 / 9、NearSweepsClash 10 / 18、CallsSelf 20 / 25、CallsOther 228 / 219、CallsRepass 18 / 34、CallsClash 216 / 193

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.72 s: **69.6**（破片 1、GC0 0）: Weapons 63.9・Cut 29.2・SweepRun 29.1・RunCut 28.8・KernelPrepare 18.2・ContactOther 17.1・KernelPrepareMiss 10.6・KernelBlow 10.5・WeaponClash 10.3・ContactClash 9.6・ContactSelf 5.3・KernelBlowMiss 3.5・Control 3.0・SweepSetup 2.7・DriveFighter 1.8・Bepu 1.7・ApplyControl 1.3・FighterStanding 1.0・MayTouch 0.7・Snap 0.5・FighterSplit 0.5・ClashPush 0.5・SnapFind 0.4・ContactRepass 0.4・ControlTail 0.4・BotRead 0.4・Kicks 0.3・Perception 0.3
- 種 1 の 6.60 s: **67.3**（破片 0、GC0 0）: Weapons 62.4・SweepRun 58.0・RunCut 56.9・ContactSelf 44.1・KernelBlow 41.2・KernelPrepare 15.6・KernelPrepareMiss 10.4・ContactOther 9.6・WeaponClash 6.0・ContactClash 5.0・Control 2.0・KernelBlowMiss 1.4・Bepu 1.3・FighterSplit 0.9・DriveFighter 0.9・ApplyControl 0.8・RunMass 0.8・ClashPush 0.8・Snap 0.7・MayTouch 0.7・Cut 0.6・SweepSetup 0.6・SnapFind 0.6・FighterStanding 0.6・Kicks 0.5・ContactRepass 0.5・ControlTail 0.4・BotRead 0.4・Debris 0.3
- 種 1 の 6.62 s: **62.0**（破片 0、GC0 0）: Weapons 50.7・SweepRun 46.4・RunCut 45.4・ContactSelf 35.1・KernelBlow 31.0・KernelPrepare 14.3・KernelPrepareMiss 9.3・ContactOther 8.0・FighterSplit 7.3・WeaponClash 5.6・ContactClash 4.7・Control 2.0・KernelBlowMiss 1.4・Bepu 1.3・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・ClashPush 0.8・SnapFind 0.8・MayTouch 0.8・FighterStanding 0.6・Kicks 0.5・SweepSetup 0.5・ControlTail 0.4・BotRead 0.4・Cut 0.3
- 種 1 の 6.58 s: **60.9**（破片 0、GC0 0）: Weapons 56.1・SweepRun 51.5・RunCut 50.7・ContactSelf 35.8・KernelBlow 32.8・KernelPrepare 17.8・KernelPrepareMiss 13.3・ContactOther 11.1・WeaponClash 6.4・ContactClash 5.3・KernelBlowMiss 2.2・Control 1.9・Bepu 1.6・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.8・MayTouch 0.8・FighterSplit 0.7・Snap 0.6・RunMass 0.6・ContactRepass 0.6・SweepSetup 0.6・FighterStanding 0.6・SnapFind 0.5・BotRead 0.4・ControlTail 0.4・Kicks 0.4・Cut 0.4
- 種 1 の 6.57 s: **59.9**（破片 0、GC0 0）: Weapons 54.8・SweepRun 49.8・RunCut 48.8・ContactSelf 31.6・KernelBlow 30.0・KernelPrepare 18.7・KernelPrepareMiss 13.1・ContactOther 12.9・WeaponClash 7.3・ContactClash 6.1・Control 2.2・KernelBlowMiss 1.5・Bepu 1.4・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・MayTouch 0.9・FighterSplit 0.8・RunMass 0.8・Snap 0.7・FighterStanding 0.6・ContactRepass 0.6・SweepSetup 0.6・SnapFind 0.6・BotRead 0.5・ControlTail 0.4・Kicks 0.4・Cut 0.4
- 種 1 の 6.55 s: **54.1**（破片 0、GC0 1）: Weapons 48.8・SweepRun 43.7・RunCut 42.9・KernelBlow 25.8・ContactSelf 23.2・KernelPrepare 17.0・ContactOther 14.7・KernelPrepareMiss 12.6・WeaponClash 7.6・ContactClash 6.6・Control 2.3・KernelBlowMiss 1.3・Bepu 1.2・ContactRepass 0.9・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・MayTouch 0.8・Kicks 0.8・Snap 0.8・FighterSplit 0.7・SweepSetup 0.7・RunMass 0.7・FighterStanding 0.6・Cut 0.6・SnapFind 0.5・BotRead 0.5・ControlTail 0.4・Perception 0.3
- 種 1 の 5.78 s: **51.1**（破片 0、GC0 0）: Weapons 45.9・SweepRun 42.3・RunCut 41.4・KernelBlow 37.2・ContactSelf 35.7・ContactOther 7.4・KernelPrepare 4.1・Control 2.4・KernelPrepareMiss 2.3・Bepu 1.4・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・FighterSplit 0.8・Snap 0.7・MayTouch 0.7・BotRead 0.7・WeaponClash 0.6・FighterStanding 0.6・KernelBlowMiss 0.6・SnapFind 0.6・ControlTail 0.5・Kicks 0.4・SweepSetup 0.4・Cut 0.3・ClashPush 0.3・ContactRepass 0.3
- 種 1 の 4.22 s: **49.6**（破片 0、GC0 0）: Weapons 45.4・SweepRun 26.8・RunCut 26.6・ContactOther 15.8・Cut 14.5・KernelPrepare 14.2・WeaponClash 12.7・KernelBlow 12.3・ContactClash 11.6・KernelPrepareMiss 9.4・Control 1.7・Bepu 1.6・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.8・ClashPush 0.8・ContactRepass 0.7・SweepSetup 0.6・MayTouch 0.6・FighterStanding 0.6・Snap 0.5・BotRead 0.4・PostStep 0.4・SnapFind 0.3
- 種 1 の 5.80 s: **47.3**（破片 0、GC0 0）: Weapons 42.0・SweepRun 37.5・RunCut 36.9・KernelBlow 33.1・ContactSelf 30.4・ContactOther 8.6・KernelPrepare 3.7・Control 2.7・Bepu 1.4・Snap 1.0・DriveFighter 1.0・ApplyControl 1.0・KernelPrepareMiss 1.0・MayTouch 0.8・SnapFind 0.8・BotRead 0.7・FighterStanding 0.7・WeaponClash 0.7・RunMass 0.5・ControlTail 0.5・SweepSetup 0.5・Kicks 0.4・FighterSplit 0.4・Cut 0.4・KernelBlowMiss 0.3・ClashPush 0.3
- 種 1 の 6.73 s: **45.4**（破片 1、GC0 1）: Weapons 39.1・SweepRun 31.4・RunCut 30.8・KernelPrepare 19.7・ContactOther 17.5・WeaponClash 14.3・ContactClash 13.7・KernelPrepareMiss 12.2・KernelBlow 11.1・ContactSelf 4.6・SweepSetup 3.9・Control 2.6・Bepu 2.5・KernelBlowMiss 1.6・DriveFighter 1.2・ApplyControl 1.1・MayTouch 0.8・Snap 0.8・FighterStanding 0.8・SnapFind 0.6・ControlTail 0.5・ContactRepass 0.5・FighterSplit 0.5・RunMass 0.5・BotRead 0.4・ClashPush 0.4・Kicks 0.4

