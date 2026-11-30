## perf royale（2026-12-01 01:22、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 41.4 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.69 | 16.09 | 29.55 | 37.21 | 69.79 | 46.6% | 773 / 0 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.588 | 9.5% | 2.77 | 2.77 | 13.67 |
| 　Perception | 0.241 | 1.4% | 0.27 | 0.27 | 1.02 |
| 　BotRead | 0.307 | 1.8% | 1.05 | 1.05 | 12.47 |
| 　BotPerceive | 0.076 | 0.5% | 0.14 | 0.14 | 1.96 |
| 　BotRead2 | 0.042 | 0.2% | 0.11 | 0.11 | 2.39 |
| 　BotChoose | 0.018 | 0.1% | 0.02 | 0.02 | 7.52 |
| 　BotExecute | 0.014 | 0.1% | 0.02 | 0.02 | 1.26 |
| 　DriveFighter | 0.914 | 5.5% | 1.02 | 1.02 | 4.93 |
| 　ApplyControl | 0.882 | 5.3% | 0.96 | 0.96 | 4.89 |
| 　FighterStamina | 0.152 | 0.9% | 0.16 | 0.16 | 1.83 |
| 　FighterStanding | 0.543 | 3.3% | 0.66 | 0.66 | 2.12 |
| 　FighterDown | 0.072 | 0.4% | 0.02 | 0.02 | 3.25 |
| 　ControlTail | 0.066 | 0.4% | 0.30 | 0.30 | 4.07 |
| PreBepu | 0.047 | 0.3% | 0.04 | 0.04 | 0.37 |
| 　Remember | 0.023 | 0.1% | 0.02 | 0.02 | 0.27 |
| Bepu | 1.610 | 9.6% | 1.51 | 1.51 | 14.17 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 0.62 |
| FistHits | 0.013 | 0.1% | 0.01 | 0.01 | 0.55 |
| Weapons | 12.964 | 77.7% | 40.99 | 40.99 | 61.82 |
| 　MayTouch | 0.602 | 3.6% | 0.75 | 0.75 | 1.39 |
| 　SweepSetup | 0.571 | 3.4% | 0.91 | 0.91 | 5.97 |
| 　SetupRelative | 0.152 | 0.9% | 0.15 | 0.15 | 0.45 |
| 　SetupFar | 0.108 | 0.6% | 0.13 | 0.13 | 0.26 |
| 　SweepRun | 9.639 | 57.8% | 34.58 | 34.58 | 57.29 |
| 　RunCut | 9.499 | 56.9% | 33.82 | 33.82 | 56.33 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.104 | 0.6% | 0.66 | 0.66 | 2.51 |
| 　Snap | 0.340 | 2.0% | 0.81 | 0.81 | 20.31 |
| 　SnapStiffness | 0.058 | 0.3% | 0.13 | 0.13 | 20.07 |
| 　SnapFind | 0.275 | 1.6% | 0.66 | 0.66 | 1.17 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.40 |
| 　Bend | 0.029 | 0.2% | 0.13 | 0.13 | 1.01 |
| 　Cut | 0.100 | 0.6% | 2.10 | 2.10 | 27.82 |
| 　Debris | 0.015 | 0.1% | 0.12 | 0.12 | 2.93 |
| 　WeaponClash | 2.377 | 14.2% | 5.72 | 5.72 | 26.37 |
| 　ClashAfter | 0.007 | 0.0% | 0.03 | 0.03 | 2.96 |
| 　ClashPush | 0.711 | 4.3% | 0.65 | 0.65 | 2.23 |
| 　ContactSelf | 4.233 | 25.4% | 20.51 | 20.51 | 43.34 |
| 　ContactOther | 4.309 | 25.8% | 10.30 | 10.30 | 18.32 |
| 　ContactRepass | 0.534 | 3.2% | 0.58 | 0.58 | 3.90 |
| 　ContactClash | 1.524 | 9.1% | 4.88 | 4.88 | 25.87 |
| Disconnect | 0.008 | 0.0% | 0.02 | 0.02 | 0.51 |
| Kicks | 0.168 | 1.0% | 0.60 | 0.60 | 6.23 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.30 |
| FighterSplit | 0.151 | 0.9% | 0.78 | 0.78 | 7.80 |
| After | 0.017 | 0.1% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.085 | 0.5% | 0.12 | 0.12 | 0.52 |
| 　PostDebris | 0.072 | 0.4% | 0.08 | 0.08 | 0.23 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.34 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.008 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　KernelPrepare | 5.617 | 33.7% | 11.36 | 11.36 | 19.60 |
| 　KernelPose | 0.013 | 0.1% | 0.03 | 0.03 | 0.12 |
| 　KernelBlow | 3.839 | 23.0% | 22.37 | 22.37 | 40.48 |
| 　FinishReplay | 0.013 | 0.1% | 0.06 | 0.06 | 4.22 |
| 　KernelPrepareMiss | 4.515 | 27.1% | 7.53 | 7.53 | 14.69 |
| 　KernelBlowMiss | 0.642 | 3.8% | 1.37 | 1.37 | 7.15 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.9 / 25.2 | 19.9 / 27.8 | 29% | 4.233 / 20.51 | 57% |
| 相手の体（最初の掃き） | 228.3 / 215.2 | 31.6 / 44.1 | 46% | 4.309 / 10.30 | 28% |
| 掃き直し（2 回目以降） | 17.8 / 32.5 | 7.3 / 7.8 | 8% | 0.534 / 0.58 | 2% |
| 武器どうし | 215.8 / 186.9 | 9.6 / 16.7 | 17% | 1.524 / 4.88 | 13% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 98、Candidates 81369 / 158805、ScanSamples 517 / 877、ChunksTested 1394 / 2841、BridgeCells 0 / 0、FilledRebuildCells 1641 / 6425、BeamRebuildCells 457 / 958、DistanceRebuildCells 543 / 494、ChunksCleared 1477 / 3056、NearSweepsSelf 20 / 28、NearSweepsOther 32 / 44、NearSweepsRepass 7 / 8、NearSweepsClash 10 / 17、CallsSelf 20 / 25、CallsOther 228 / 215、CallsRepass 18 / 33、CallsClash 216 / 187

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **69.8**（破片 0、GC0 0）: Weapons 61.8・SweepRun 57.3・RunCut 56.3・ContactSelf 43.3・KernelBlow 40.5・KernelPrepare 15.7・KernelPrepareMiss 10.5・ContactOther 9.8・WeaponClash 5.9・ContactClash 4.9・SweepSetup 3.4・Kicks 3.4・Control 2.2・KernelBlowMiss 1.5・Bepu 1.3・DriveFighter 1.0・ApplyControl 0.9・FighterSplit 0.9・RunMass 0.8・ClashPush 0.8・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Cut 0.6・ContactRepass 0.5・ControlTail 0.4・BotRead 0.4
- 種 1 の 6.72 s: **67.9**（破片 1、GC0 0）: Weapons 61.4・SweepRun 28.5・RunCut 28.2・Cut 27.8・KernelPrepare 17.9・ContactOther 16.2・KernelPrepareMiss 10.3・KernelBlow 10.2・WeaponClash 10.1・ContactClash 9.6・ContactSelf 5.3・Control 3.5・KernelBlowMiss 3.4・SweepSetup 2.3・DriveFighter 2.3・Bepu 1.7・ApplyControl 1.6・FighterStanding 1.2・MayTouch 0.7・FighterSplit 0.6・Snap 0.5・ContactRepass 0.4・ControlTail 0.4・BotRead 0.4・SnapFind 0.4・ClashPush 0.4・Kicks 0.4
- 種 1 の 6.62 s: **62.3**（破片 0、GC0 0）: Weapons 51.0・SweepRun 46.4・RunCut 45.5・ContactSelf 34.7・KernelBlow 30.8・KernelPrepare 14.6・KernelPrepareMiss 9.5・ContactOther 8.2・FighterSplit 7.2・WeaponClash 5.8・ContactClash 4.8・Control 2.0・KernelBlowMiss 1.4・Bepu 1.3・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・SnapFind 0.8・ClashPush 0.8・RunMass 0.8・FighterStanding 0.6・Kicks 0.6・SweepSetup 0.5・ControlTail 0.4・BotRead 0.4・Cut 0.3
- 種 1 の 6.58 s: **60.8**（破片 0、GC0 0）: Weapons 55.8・SweepRun 51.1・RunCut 50.3・ContactSelf 35.7・KernelBlow 32.3・KernelPrepare 17.8・KernelPrepareMiss 13.3・ContactOther 10.8・WeaponClash 6.2・ContactClash 5.2・KernelBlowMiss 2.2・Control 2.0・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・ClashPush 0.8・FighterSplit 0.7・RunMass 0.7・Snap 0.6・FighterStanding 0.6・ContactRepass 0.6・SweepSetup 0.6・SnapFind 0.5・Kicks 0.5・Cut 0.5・ControlTail 0.5・BotRead 0.4
- 種 1 の 6.57 s: **57.6**（破片 0、GC0 0）: Weapons 52.5・SweepRun 48.0・RunCut 47.1・ContactSelf 30.9・KernelBlow 28.5・KernelPrepare 18.5・KernelPrepareMiss 13.1・ContactOther 12.1・WeaponClash 6.6・ContactClash 5.7・Control 2.3・KernelBlowMiss 1.5・Bepu 1.3・DriveFighter 1.1・ApplyControl 1.0・MayTouch 0.8・FighterSplit 0.8・RunMass 0.8・ClashPush 0.8・FighterStanding 0.7・Snap 0.6・ContactRepass 0.6・SweepSetup 0.5・SnapFind 0.5・BotRead 0.5・ControlTail 0.4・Kicks 0.4・Cut 0.3・Perception 0.3
- 種 1 の 6.55 s: **56.1**（破片 0、GC0 1）: Weapons 51.3・SweepRun 43.5・RunCut 42.7・KernelBlow 25.1・ContactSelf 22.8・KernelPrepare 17.4・ContactOther 14.7・KernelPrepareMiss 12.9・WeaponClash 8.4・ContactClash 7.3・Cut 2.3・Control 2.1・SweepSetup 1.4・KernelBlowMiss 1.4・Bepu 1.2・ContactRepass 1.0・ClashPush 0.9・MayTouch 0.9・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.7・Snap 0.7・RunMass 0.7・FighterStanding 0.6・SnapFind 0.5・BotRead 0.5・Kicks 0.4・ControlTail 0.4
- 種 1 の 5.78 s: **53.2**（破片 0、GC0 1）: Weapons 47.9・SweepRun 44.0・RunCut 43.1・KernelBlow 38.7・ContactSelf 36.8・ContactOther 8.0・KernelPrepare 4.3・KernelPrepareMiss 2.4・Control 2.3・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・Snap 0.8・MayTouch 0.7・FighterSplit 0.7・Kicks 0.6・WeaponClash 0.6・FighterStanding 0.6・SweepSetup 0.6・BotRead 0.6・KernelBlowMiss 0.6・SnapFind 0.5・ControlTail 0.5・Cut 0.4・ContactRepass 0.3・ClashPush 0.3
- 種 1 の 4.22 s: **49.7**（破片 0、GC0 0）: Weapons 45.6・SweepRun 27.2・RunCut 27.0・ContactOther 16.1・KernelPrepare 14.1・Cut 13.7・WeaponClash 13.3・KernelBlow 12.8・ContactClash 12.2・KernelPrepareMiss 9.3・Control 1.6・Bepu 1.5・KernelBlowMiss 1.0・Snap 0.9・DriveFighter 0.8・ApplyControl 0.8・ClashPush 0.8・SnapFind 0.7・ContactRepass 0.7・MayTouch 0.7・SweepSetup 0.6・FighterStanding 0.6・PostStep 0.5・BotRead 0.4・PostWounds 0.3
- 種 1 の 5.80 s: **48.3**（破片 0、GC0 0）: Weapons 43.1・SweepRun 39.0・RunCut 38.4・KernelBlow 34.6・ContactSelf 31.4・ContactOther 8.9・KernelPrepare 3.7・Control 2.6・Bepu 1.4・DriveFighter 1.0・ApplyControl 0.9・KernelPrepareMiss 0.9・Snap 0.9・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.6・BotRead 0.6・WeaponClash 0.6・ControlTail 0.5・RunMass 0.5・Kicks 0.5・SweepSetup 0.4・FighterSplit 0.4・KernelBlowMiss 0.3・ClashPush 0.3
- 種 2 の 18.87 s: **44.7**（破片 1、GC0 0）: Weapons 40.3・SweepRun 35.2・RunCut 34.1・ContactSelf 32.7・KernelBlow 27.3・KernelPrepare 6.7・KernelPrepareMiss 3.7・ContactOther 3.2・Bepu 2.0・Control 1.8・WeaponClash 1.3・Snap 1.1・ContactRepass 1.0・SnapFind 1.0・RunMass 0.9・DriveFighter 0.9・ApplyControl 0.8・MayTouch 0.8・SweepSetup 0.7・ClashPush 0.7・BotRead 0.5・FighterStanding 0.4・KernelBlowMiss 0.4・BotPerceive 0.4・ContactClash 0.4・FighterSplit 0.3

