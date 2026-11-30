## perf royale（2026-12-01 00:58、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 41.9 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.85 | 16.28 | 29.69 | 37.84 | 70.36 | 47.6% | 779 / 0 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.643 | 9.7% | 2.77 | 2.77 | 13.54 |
| 　Perception | 0.250 | 1.5% | 0.29 | 0.29 | 1.19 |
| 　BotRead | 0.318 | 1.9% | 1.00 | 1.00 | 12.24 |
| 　BotPerceive | 0.078 | 0.5% | 0.12 | 0.12 | 1.76 |
| 　BotRead2 | 0.043 | 0.3% | 0.10 | 0.10 | 2.44 |
| 　BotChoose | 0.019 | 0.1% | 0.02 | 0.02 | 8.12 |
| 　BotExecute | 0.015 | 0.1% | 0.02 | 0.02 | 1.22 |
| 　DriveFighter | 0.948 | 5.6% | 1.04 | 1.04 | 4.95 |
| 　ApplyControl | 0.915 | 5.4% | 0.98 | 0.98 | 4.92 |
| 　FighterStamina | 0.157 | 0.9% | 0.17 | 0.17 | 2.82 |
| 　FighterStanding | 0.565 | 3.4% | 0.66 | 0.66 | 2.02 |
| 　FighterDown | 0.074 | 0.4% | 0.02 | 0.02 | 3.48 |
| 　ControlTail | 0.065 | 0.4% | 0.33 | 0.33 | 4.08 |
| PreBepu | 0.048 | 0.3% | 0.06 | 0.06 | 0.42 |
| 　Remember | 0.023 | 0.1% | 0.03 | 0.03 | 0.30 |
| Bepu | 1.609 | 9.5% | 1.67 | 1.67 | 14.62 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 0.55 |
| FistHits | 0.013 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 13.066 | 77.5% | 42.42 | 42.42 | 62.20 |
| 　MayTouch | 0.592 | 3.5% | 0.80 | 0.80 | 1.58 |
| 　SweepSetup | 0.573 | 3.4% | 1.00 | 1.00 | 5.99 |
| 　SetupRelative | 0.153 | 0.9% | 0.16 | 0.16 | 0.61 |
| 　SetupFar | 0.111 | 0.7% | 0.16 | 0.16 | 0.39 |
| 　SweepRun | 9.636 | 57.2% | 35.54 | 35.54 | 57.42 |
| 　RunCut | 9.497 | 56.3% | 34.90 | 34.90 | 56.40 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.103 | 0.6% | 0.54 | 0.54 | 1.41 |
| 　Snap | 0.348 | 2.1% | 0.75 | 0.75 | 20.35 |
| 　SnapStiffness | 0.061 | 0.4% | 0.13 | 0.13 | 20.12 |
| 　SnapFind | 0.279 | 1.7% | 0.60 | 0.60 | 1.16 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 2.71 |
| 　Bend | 0.031 | 0.2% | 0.12 | 0.12 | 1.36 |
| 　Cut | 0.106 | 0.6% | 2.14 | 2.14 | 27.18 |
| 　Debris | 0.016 | 0.1% | 0.12 | 0.12 | 3.24 |
| 　WeaponClash | 2.458 | 14.6% | 6.12 | 6.12 | 24.74 |
| 　ClashAfter | 0.008 | 0.0% | 0.03 | 0.03 | 3.27 |
| 　ClashPush | 0.776 | 4.6% | 0.79 | 0.79 | 3.82 |
| 　ContactSelf | 3.983 | 23.6% | 19.75 | 19.75 | 45.02 |
| 　ContactOther | 4.510 | 26.8% | 11.77 | 11.77 | 18.75 |
| 　ContactRepass | 0.590 | 3.5% | 0.74 | 0.74 | 5.93 |
| 　ContactClash | 1.531 | 9.1% | 5.12 | 5.12 | 24.30 |
| Disconnect | 0.008 | 0.0% | 0.03 | 0.03 | 0.52 |
| Kicks | 0.167 | 1.0% | 0.50 | 0.50 | 5.90 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.44 |
| FighterSplit | 0.155 | 0.9% | 0.77 | 0.77 | 7.45 |
| After | 0.018 | 0.1% | 0.03 | 0.03 | 0.39 |
| PostStep | 0.087 | 0.5% | 0.13 | 0.13 | 0.49 |
| 　PostDebris | 0.074 | 0.4% | 0.09 | 0.09 | 0.33 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.008 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　KernelPrepare | 5.644 | 33.5% | 12.88 | 12.88 | 19.89 |
| 　KernelPose | 0.013 | 0.1% | 0.03 | 0.03 | 0.11 |
| 　KernelBlow | 3.810 | 22.6% | 21.92 | 21.92 | 50.47 |
| 　FinishReplay | 0.013 | 0.1% | 0.07 | 0.07 | 3.97 |
| 　KernelPrepareMiss | 4.538 | 26.9% | 8.96 | 8.96 | 17.12 |
| 　KernelBlowMiss | 0.635 | 3.8% | 1.56 | 1.56 | 7.33 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.2 / 24.3 | 17.8 / 27.2 | 26% | 3.983 / 19.75 | 53% |
| 相手の体（最初の掃き） | 228.8 / 218.0 | 33.3 / 51.3 | 49% | 4.510 / 11.77 | 31% |
| 掃き直し（2 回目以降） | 17.9 / 32.5 | 7.7 / 9.0 | 9% | 0.590 / 0.74 | 2% |
| 武器どうし | 215.8 / 192.6 | 9.6 / 17.9 | 17% | 1.531 / 5.12 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 106、Candidates 81369 / 177140、ScanSamples 517 / 1017、ChunksTested 1394 / 3100、BridgeCells 0 / 0、FilledRebuildCells 1641 / 2970、BeamRebuildCells 457 / 534、DistanceRebuildCells 543 / 580、ChunksCleared 1477 / 3211、NearSweepsSelf 18 / 27、NearSweepsOther 33 / 51、NearSweepsRepass 8 / 9、NearSweepsClash 10 / 18、CallsSelf 19 / 24、CallsOther 229 / 218、CallsRepass 18 / 33、CallsClash 216 / 193

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **70.4**（破片 0、GC0 1）: Weapons 62.2・SweepRun 57.4・RunCut 56.4・ContactSelf 43.5・KernelBlow 40.5・KernelPrepare 15.8・KernelPrepareMiss 10.5・ContactOther 9.7・WeaponClash 6.1・ContactClash 5.1・Kicks 3.6・SweepSetup 3.4・Control 2.0・KernelBlowMiss 1.4・Bepu 1.4・FighterSplit 0.9・DriveFighter 0.9・ApplyControl 0.8・RunMass 0.8・ClashPush 0.8・MayTouch 0.8・Snap 0.7・Cut 0.7・SnapFind 0.6・FighterStanding 0.6・ContactRepass 0.5・ControlTail 0.4・BotRead 0.4
- 種 1 の 6.72 s: **67.2**（破片 1、GC0 0）: Weapons 61.2・SweepRun 28.6・RunCut 28.3・Cut 27.2・KernelPrepare 18.0・ContactOther 16.3・KernelPrepareMiss 10.4・WeaponClash 10.2・KernelBlow 10.2・ContactClash 9.6・ContactSelf 5.4・KernelBlowMiss 3.4・Control 3.0・SweepSetup 2.4・DriveFighter 1.9・Bepu 1.8・ApplyControl 1.3・FighterStanding 1.0・MayTouch 0.8・FighterSplit 0.6・Snap 0.5・ClashPush 0.4・ControlTail 0.4・ContactRepass 0.4・SnapFind 0.4・BotRead 0.4・Kicks 0.3
- 種 1 の 5.80 s: **64.0**（破片 0、GC0 0）: Weapons 59.1・SweepRun 54.9・RunCut 54.3・KernelBlow 50.5・ContactSelf 45.0・ContactOther 11.3・KernelPrepare 3.8・Control 2.5・Bepu 1.4・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・KernelPrepareMiss 0.9・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.6・WeaponClash 0.6・BotRead 0.6・RunMass 0.5・SweepSetup 0.5・ControlTail 0.5・Kicks 0.4・FighterSplit 0.4・ClashPush 0.4・KernelBlowMiss 0.3
- 種 1 の 6.62 s: **62.0**（破片 0、GC0 0）: Weapons 50.5・SweepRun 46.2・RunCut 45.2・ContactSelf 34.8・KernelBlow 30.7・KernelPrepare 14.4・KernelPrepareMiss 9.3・ContactOther 7.9・FighterSplit 7.4・WeaponClash 5.7・ContactClash 4.7・Control 2.0・KernelBlowMiss 1.4・Bepu 1.3・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・RunMass 0.8・SnapFind 0.8・MayTouch 0.8・FighterStanding 0.6・Kicks 0.5・SweepSetup 0.4・ControlTail 0.4・BotRead 0.4・Cut 0.3
- 種 1 の 6.58 s: **61.2**（破片 0、GC0 0）: Weapons 56.4・SweepRun 51.5・RunCut 50.6・ContactSelf 35.6・KernelBlow 32.7・KernelPrepare 17.9・KernelPrepareMiss 13.4・ContactOther 11.3・WeaponClash 6.5・ContactClash 5.4・KernelBlowMiss 2.2・Control 2.0・Bepu 1.5・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.8・MayTouch 0.8・Snap 0.7・FighterSplit 0.7・RunMass 0.7・SweepSetup 0.6・ContactRepass 0.6・FighterStanding 0.6・SnapFind 0.6・Cut 0.4・BotRead 0.4・Kicks 0.4・ControlTail 0.4
- 種 1 の 6.55 s: **60.8**（破片 0、GC0 1）: Weapons 56.0・SweepRun 47.8・RunCut 47.0・KernelBlow 29.4・ContactSelf 25.5・KernelPrepare 17.5・ContactOther 16.4・KernelPrepareMiss 13.0・WeaponClash 8.4・ContactClash 7.3・Cut 2.5・Control 2.1・SweepSetup 1.5・KernelBlowMiss 1.4・Bepu 1.3・ContactRepass 0.9・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.9・FighterSplit 0.7・Snap 0.7・RunMass 0.7・FighterStanding 0.6・BotRead 0.5・SnapFind 0.5・ControlTail 0.4・Kicks 0.4
- 種 1 の 6.57 s: **60.7**（破片 0、GC0 0）: Weapons 55.7・SweepRun 51.1・RunCut 50.2・ContactSelf 33.6・KernelBlow 31.7・KernelPrepare 18.4・KernelPrepareMiss 12.9・ContactOther 12.3・WeaponClash 7.2・ContactClash 6.1・Control 2.2・KernelBlowMiss 1.5・Bepu 1.3・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・FighterSplit 0.8・MayTouch 0.8・RunMass 0.8・Snap 0.7・FighterStanding 0.6・ContactRepass 0.6・SweepSetup 0.5・SnapFind 0.5・ControlTail 0.5・BotRead 0.5・Kicks 0.4・Cut 0.3
- 種 1 の 4.22 s: **50.3**（破片 0、GC0 0）: Weapons 46.0・SweepRun 27.2・RunCut 27.0・ContactOther 16.1・Cut 14.3・KernelPrepare 14.1・WeaponClash 13.3・KernelBlow 12.8・ContactClash 12.1・KernelPrepareMiss 9.4・Control 1.7・Bepu 1.6・KernelBlowMiss 1.0・Snap 0.9・DriveFighter 0.9・ApplyControl 0.8・ClashPush 0.8・SnapFind 0.7・ContactRepass 0.7・SweepSetup 0.7・MayTouch 0.6・FighterStanding 0.6・PostStep 0.5・BotRead 0.4・PostWounds 0.3
- 種 1 の 5.78 s: **48.6**（破片 0、GC0 1）: Weapons 43.2・SweepRun 39.5・RunCut 38.6・KernelBlow 34.4・ContactSelf 33.2・ContactOther 7.3・KernelPrepare 4.1・Control 2.5・KernelPrepareMiss 2.3・Bepu 1.4・DriveFighter 1.1・ApplyControl 1.0・RunMass 0.8・FighterStanding 0.7・FighterSplit 0.7・Snap 0.7・MayTouch 0.7・WeaponClash 0.6・SweepSetup 0.6・BotRead 0.6・KernelBlowMiss 0.5・SnapFind 0.5・ControlTail 0.5・Kicks 0.5・ClashPush 0.4・ContactRepass 0.3
- 種 1 の 5.83 s: **45.1**（破片 0、GC0 1）: Weapons 39.3・SweepRun 33.9・RunCut 32.6・KernelBlow 29.3・ContactSelf 26.7・ContactOther 9.3・KernelPrepare 3.3・Control 2.8・Bepu 1.6・Snap 1.2・RunMass 1.2・DriveFighter 1.0・ApplyControl 1.0・SnapFind 1.0・MayTouch 0.8・FighterStanding 0.7・Cut 0.7・BotRead 0.6・WeaponClash 0.6・Kicks 0.5・ControlTail 0.5・FighterSplit 0.5・SweepSetup 0.5・Perception 0.4・ClashPush 0.4

