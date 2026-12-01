## perf royale（2026-12-01 09:44、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 34.6 s。物理 111・判断 78。
チェックサム（計測あり）: 1fde518d37481a08 1fedb356dcfde4ca
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.00 | 13.66 | 25.20 | 30.56 | 55.86 | 30.5% | 614 / 7 |
| 飛んでいる破片の数（描画の粒） | 541 | 579 | 1048 | 1088 | 1111 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.703 | 12.2% | 3.56 | 3.56 | 14.87 |
| 　Perception | 0.257 | 1.8% | 0.37 | 0.37 | 1.33 |
| 　BotRead | 0.317 | 2.3% | 1.62 | 1.62 | 13.45 |
| 　BotPerceive | 0.074 | 0.5% | 0.19 | 0.19 | 1.30 |
| 　BotRead2 | 0.045 | 0.3% | 0.06 | 0.06 | 1.78 |
| 　BotChoose | 0.017 | 0.1% | 0.51 | 0.51 | 11.82 |
| 　BotExecute | 0.013 | 0.1% | 0.06 | 0.06 | 1.20 |
| 　DriveFighter | 1.018 | 7.3% | 1.38 | 1.38 | 6.31 |
| 　ApplyControl | 0.967 | 6.9% | 1.17 | 1.17 | 6.22 |
| 　FighterStamina | 0.148 | 1.1% | 0.17 | 0.17 | 1.85 |
| 　FighterStanding | 0.592 | 4.2% | 0.65 | 0.65 | 2.21 |
| 　FighterDown | 0.109 | 0.8% | 0.21 | 0.21 | 5.29 |
| 　ControlTail | 0.056 | 0.4% | 0.10 | 0.10 | 3.86 |
| PreBepu | 0.057 | 0.4% | 0.06 | 0.06 | 0.45 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.36 |
| Bepu | 1.454 | 10.4% | 2.17 | 2.17 | 13.40 |
| CanvasImpacts | 0.026 | 0.2% | 0.03 | 0.03 | 0.45 |
| FistHits | 0.012 | 0.1% | 0.01 | 0.01 | 0.54 |
| Weapons | 10.398 | 74.3% | 28.71 | 28.71 | 51.60 |
| 　MayTouch | 0.569 | 4.1% | 0.65 | 0.65 | 1.02 |
| 　SweepSetup | 0.477 | 3.4% | 1.09 | 1.09 | 7.21 |
| 　SetupRelative | 0.136 | 1.0% | 0.21 | 0.21 | 0.39 |
| 　SetupFar | 0.083 | 0.6% | 0.15 | 0.15 | 0.28 |
| 　SweepRun | 7.186 | 51.3% | 21.60 | 21.60 | 28.81 |
| 　RunCut | 7.103 | 50.8% | 21.31 | 21.31 | 28.30 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.058 | 0.4% | 0.25 | 0.25 | 1.19 |
| 　Snap | 0.183 | 1.3% | 0.54 | 0.54 | 8.22 |
| 　SnapStiffness | 0.036 | 0.3% | 0.12 | 0.12 | 8.10 |
| 　SnapFind | 0.142 | 1.0% | 0.37 | 0.37 | 0.74 |
| 　SnapSplit | 0.002 | 0.0% | 0.03 | 0.03 | 2.22 |
| 　Bend | 0.024 | 0.2% | 0.06 | 0.06 | 0.62 |
| 　Cut | 0.097 | 0.7% | 1.93 | 1.93 | 31.22 |
| 　Debris | 0.010 | 0.1% | 0.11 | 0.11 | 2.74 |
| 　WeaponClash | 2.006 | 14.3% | 4.95 | 4.95 | 15.44 |
| 　ClashAfter | 0.006 | 0.0% | 0.13 | 0.13 | 2.74 |
| 　ClashPush | 0.845 | 6.0% | 1.44 | 1.44 | 3.55 |
| 　ContactSelf | 1.545 | 11.0% | 2.34 | 2.34 | 21.45 |
| 　ContactOther | 4.980 | 35.6% | 16.59 | 16.59 | 26.71 |
| 　ContactRepass | 0.381 | 2.7% | 1.33 | 1.33 | 3.17 |
| 　ContactClash | 1.012 | 7.2% | 3.22 | 3.22 | 12.46 |
| Disconnect | 0.008 | 0.1% | 0.05 | 0.05 | 1.72 |
| Kicks | 0.123 | 0.9% | 0.12 | 0.12 | 7.13 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.30 |
| FighterSplit | 0.109 | 0.8% | 0.39 | 0.39 | 3.52 |
| After | 0.017 | 0.1% | 0.02 | 0.02 | 0.37 |
| PostStep | 0.078 | 0.6% | 0.11 | 0.11 | 0.59 |
| 　PostDebris | 0.062 | 0.4% | 0.07 | 0.07 | 0.57 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.20 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.010 | 0.1% | 0.02 | 0.02 | 0.23 |
| 　KernelPrepare | 4.563 | 32.6% | 13.03 | 13.03 | 17.44 |
| 　KernelPose | 0.011 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelBlow | 2.507 | 17.9% | 8.22 | 8.22 | 20.63 |
| 　FinishReplay | 0.007 | 0.0% | 0.02 | 0.02 | 3.81 |
| 　KernelPrepareMiss | 3.841 | 27.4% | 10.58 | 10.58 | 14.67 |
| 　KernelBlowMiss | 0.434 | 3.1% | 1.01 | 1.01 | 3.49 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 5.0 / 4.5 | 3.9 / 3.0 | 3% | 1.545 / 2.34 | 10% |
| 相手の体（最初の掃き） | 247.9 / 250.5 | 34.7 / 75.9 | 71% | 4.980 / 16.59 | 71% |
| 掃き直し（2 回目以降） | 11.0 / 24.7 | 4.7 / 13.2 | 12% | 0.381 / 1.33 | 6% |
| 武器どうし | 267.6 / 253.3 | 8.0 / 14.8 | 14% | 1.012 / 3.22 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 52 / 107、Candidates 71129 / 209138、ScanSamples 363 / 780、ChunksTested 680 / 1521、BridgeCells 0 / 0、FilledRebuildCells 1060 / 12447、BeamRebuildCells 554 / 6366、DistanceRebuildCells 665 / 8751、ChunksCleared 763 / 1885、NearSweepsSelf 4 / 3、NearSweepsOther 35 / 76、NearSweepsRepass 5 / 13、NearSweepsClash 8 / 15、CallsSelf 5 / 5、CallsOther 248 / 250、CallsRepass 11 / 25、CallsClash 268 / 253

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.40 s: **55.9**（破片 1、GC0 0）: Weapons 51.6・Cut 31.2・SweepRun 16.7・RunCut 16.5・KernelPrepare 12.9・KernelPrepareMiss 12.2・ContactOther 10.6・WeaponClash 8.0・ContactClash 7.0・KernelBlow 3.6・Control 1.6・Bepu 1.6・KernelBlowMiss 1.3・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・FighterStanding 0.6・MayTouch 0.5・ContactRepass 0.4・Disconnect 0.4・BotRead 0.4・PostStep 0.3
- 種 1 の 14.38 s: **41.9**（破片 1、GC0 0）: Weapons 35.0・SweepRun 27.3・RunCut 27.2・ContactOther 21.5・KernelPrepare 16.4・KernelPrepareMiss 14.7・KernelBlow 10.7・WeaponClash 9.9・ContactClash 6.4・Control 4.8・DriveFighter 4.2・ClashPush 3.1・KernelBlowMiss 2.2・ContactRepass 1.7・Bepu 1.7・SweepSetup 1.5・ApplyControl 1.2・MayTouch 0.8・FighterStanding 0.6・Snap 0.6・SnapFind 0.4・SetupRelative 0.3
- 種 2 の 7.65 s: **39.2**（破片 0、GC0 0）: Weapons 34.5・SweepRun 28.8・RunCut 28.3・ContactOther 26.7・KernelPrepare 17.4・KernelPrepareMiss 12.3・KernelBlow 10.8・WeaponClash 2.8・ContactRepass 2.5・Control 2.2・ClashPush 1.8・Bepu 1.4・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・Snap 0.8・ContactClash 0.8・SweepSetup 0.8・SnapFind 0.7・MayTouch 0.7・ContactSelf 0.7・FighterStanding 0.6・BotRead 0.6・FighterSplit 0.6・RunMass 0.5・BotPerceive 0.4
- 種 1 の 14.33 s: **38.0**（破片 1、GC0 0）: Weapons 32.7・SweepRun 18.3・RunCut 18.1・WeaponClash 15.4・ContactOther 14.7・ContactClash 12.5・KernelPrepare 11.6・KernelPrepareMiss 10.1・SweepSetup 7.2・KernelBlow 6.4・Control 2.9・Snap 2.2・DriveFighter 2.1・ClashPush 1.7・Bepu 1.7・KernelBlowMiss 1.7・ClashAfter 1.0・ApplyControl 1.0・SnapStiffness 0.9・SnapSplit 0.8・ContactRepass 0.8・MayTouch 0.7・FighterStanding 0.5・SnapFind 0.4・Perception 0.4・FighterSplit 0.3
- 種 1 の 5.73 s: **37.8**（破片 1、GC0 0）: Weapons 22.3・SweepRun 19.1・RunCut 18.4・KernelBlow 15.5・Control 13.1・BotRead 11.3・ContactSelf 11.3・ContactOther 8.3・KernelPrepare 2.8・Bepu 1.2・DriveFighter 1.0・ApplyControl 1.0・KernelPrepareMiss 0.9・FighterStanding 0.7・RunMass 0.7・MayTouch 0.7・Cut 0.5・Snap 0.5・FighterSplit 0.5・ContactRepass 0.5・SnapFind 0.4・WeaponClash 0.4・Kicks 0.4・SweepSetup 0.3
- 種 1 の 7.13 s: **37.4**（破片 1、GC0 1）: Weapons 21.3・SweepRun 17.5・RunCut 17.5・ContactOther 13.9・Bepu 13.4・KernelPrepare 13.0・KernelPrepareMiss 11.9・KernelBlow 4.4・ContactRepass 3.2・Control 2.4・ContactSelf 1.4・WeaponClash 1.2・DriveFighter 1.1・ApplyControl 1.0・KernelBlowMiss 0.8・FighterStanding 0.8・Perception 0.7・MayTouch 0.7・ContactClash 0.6・SweepSetup 0.6・BotRead 0.4・ClashPush 0.4・Snap 0.4・SnapFind 0.3
- 種 1 の 10.28 s: **36.9**（破片 1、GC0 0）: Weapons 24.6・SweepRun 19.6・RunCut 19.3・ContactOther 16.7・KernelPrepare 12.9・Control 10.0・KernelPrepareMiss 9.8・KernelBlow 6.4・DriveFighter 5.0・ApplyControl 4.9・BotRead 4.2・WeaponClash 3.6・FighterDown 3.6・ClashPush 1.8・Bepu 1.7・ContactClash 1.7・ContactRepass 1.6・KernelBlowMiss 1.3・ContactSelf 0.9・FighterStanding 0.8・SweepSetup 0.7・Perception 0.7・MayTouch 0.6・Snap 0.3・PostStep 0.3
- 種 2 の 7.62 s: **36.7**（破片 0、GC0 0）: Weapons 32.2・SweepRun 26.5・RunCut 26.3・ContactOther 25.4・KernelPrepare 16.1・KernelPrepareMiss 12.3・KernelBlow 10.2・WeaponClash 2.7・Control 2.3・ClashPush 1.9・ContactRepass 1.6・Bepu 1.5・KernelBlowMiss 1.0・DriveFighter 1.0・ApplyControl 0.9・SweepSetup 0.7・MayTouch 0.7・Snap 0.7・BotRead 0.7・ContactClash 0.7・FighterStanding 0.7・ContactSelf 0.6・SnapFind 0.6・BotPerceive 0.5・Kicks 0.3
- 種 2 の 7.63 s: **36.2**（破片 0、GC0 1）: Weapons 31.3・SweepRun 25.7・RunCut 25.3・ContactOther 24.7・KernelPrepare 16.3・KernelPrepareMiss 12.8・KernelBlow 9.0・WeaponClash 2.8・Control 2.4・ClashPush 1.8・ContactRepass 1.5・Bepu 1.4・KernelBlowMiss 1.1・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・ContactClash 0.9・BotRead 0.8・FighterStanding 0.7・MayTouch 0.7・Snap 0.7・SnapFind 0.6・ContactSelf 0.6・FighterSplit 0.5・BotPerceive 0.5・RunMass 0.4・Kicks 0.3・Perception 0.3
- 種 2 の 7.67 s: **35.9**（破片 0、GC0 0）: Weapons 31.4・SweepRun 25.7・RunCut 25.5・ContactOther 24.2・KernelPrepare 16.3・KernelPrepareMiss 11.0・KernelBlow 9.1・WeaponClash 2.9・Control 2.2・ClashPush 1.9・ContactRepass 1.8・Bepu 1.3・DriveFighter 1.0・ApplyControl 0.9・ContactClash 0.9・SweepSetup 0.8・Snap 0.8・MayTouch 0.7・ContactSelf 0.7・KernelBlowMiss 0.7・SnapFind 0.6・FighterStanding 0.6・BotRead 0.6・BotPerceive 0.4・FighterSplit 0.4・Kicks 0.3

