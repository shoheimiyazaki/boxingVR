## perf royale（2026-12-01 07:54、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.1 s。物理 111・判断 78。
チェックサム（計測あり）: 72de46dd1a039ad9 452bc5804edbfc0
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 10.32 | 8.80 | 22.10 | 31.14 | 62.27 | 12.4% | 268 / 5 |
| 飛んでいる破片の数（描画の粒） | 595 | 601 | 1243 | 1500 | 1528 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.633 | 15.8% | 3.46 | 3.46 | 18.41 |
| 　Perception | 0.253 | 2.5% | 0.25 | 0.25 | 1.72 |
| 　BotRead | 0.318 | 3.1% | 1.71 | 1.71 | 17.01 |
| 　BotPerceive | 0.051 | 0.5% | 0.08 | 0.08 | 1.74 |
| 　BotRead2 | 0.051 | 0.5% | 0.09 | 0.09 | 1.96 |
| 　BotChoose | 0.019 | 0.2% | 0.59 | 0.59 | 13.79 |
| 　BotExecute | 0.015 | 0.1% | 0.07 | 0.07 | 1.21 |
| 　DriveFighter | 0.976 | 9.5% | 1.12 | 1.12 | 6.66 |
| 　ApplyControl | 0.922 | 8.9% | 1.08 | 1.08 | 6.39 |
| 　FighterStamina | 0.141 | 1.4% | 0.17 | 0.17 | 1.84 |
| 　FighterStanding | 0.665 | 6.4% | 0.80 | 0.80 | 3.78 |
| 　FighterDown | 0.014 | 0.1% | 0.00 | 0.00 | 3.17 |
| 　ControlTail | 0.044 | 0.4% | 0.31 | 0.31 | 4.42 |
| PreBepu | 0.059 | 0.6% | 0.09 | 0.09 | 0.41 |
| 　Remember | 0.034 | 0.3% | 0.05 | 0.05 | 0.38 |
| Bepu | 1.451 | 14.1% | 2.18 | 2.18 | 14.83 |
| CanvasImpacts | 0.023 | 0.2% | 0.04 | 0.04 | 0.53 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.86 |
| Weapons | 6.900 | 66.8% | 31.86 | 31.86 | 56.93 |
| 　MayTouch | 0.312 | 3.0% | 0.35 | 0.35 | 0.99 |
| 　SweepSetup | 0.264 | 2.6% | 0.46 | 0.46 | 10.20 |
| 　SetupRelative | 0.059 | 0.6% | 0.09 | 0.09 | 0.19 |
| 　SetupFar | 0.050 | 0.5% | 0.10 | 0.10 | 1.93 |
| 　SweepRun | 5.011 | 48.5% | 26.24 | 26.24 | 45.64 |
| 　RunCut | 4.943 | 47.9% | 25.97 | 25.97 | 45.27 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.053 | 0.5% | 0.21 | 0.21 | 1.12 |
| 　Snap | 0.145 | 1.4% | 2.14 | 2.14 | 33.24 |
| 　SnapStiffness | 0.049 | 0.5% | 1.81 | 1.81 | 32.89 |
| 　SnapFind | 0.090 | 0.9% | 0.32 | 0.32 | 0.69 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 2.95 |
| 　Bend | 0.016 | 0.2% | 0.12 | 0.12 | 1.11 |
| 　Cut | 0.087 | 0.8% | 1.23 | 1.23 | 16.84 |
| 　Debris | 0.011 | 0.1% | 0.07 | 0.07 | 2.99 |
| 　WeaponClash | 1.867 | 18.1% | 7.84 | 7.84 | 42.28 |
| 　ClashAfter | 0.008 | 0.1% | 0.04 | 0.04 | 3.00 |
| 　ClashPush | 0.495 | 4.8% | 0.51 | 0.51 | 1.95 |
| 　ContactSelf | 0.988 | 9.6% | 12.19 | 12.19 | 45.28 |
| 　ContactOther | 3.061 | 29.6% | 8.82 | 8.82 | 16.75 |
| 　ContactRepass | 0.143 | 1.4% | 0.72 | 0.72 | 3.16 |
| 　ContactClash | 1.282 | 12.4% | 7.19 | 7.19 | 41.69 |
| Disconnect | 0.008 | 0.1% | 0.06 | 0.06 | 1.56 |
| Kicks | 0.036 | 0.4% | 0.28 | 0.28 | 4.12 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.47 |
| FighterSplit | 0.091 | 0.9% | 0.56 | 0.56 | 8.48 |
| After | 0.013 | 0.1% | 0.03 | 0.03 | 0.38 |
| PostStep | 0.089 | 0.9% | 0.16 | 0.16 | 0.76 |
| 　PostDebris | 0.078 | 0.8% | 0.12 | 0.12 | 0.65 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.34 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.006 | 0.1% | 0.01 | 0.01 | 0.43 |
| 　KernelPrepare | 2.626 | 25.4% | 5.75 | 5.75 | 13.32 |
| 　KernelPose | 0.011 | 0.1% | 0.04 | 0.04 | 0.09 |
| 　KernelBlow | 2.292 | 22.2% | 20.15 | 20.15 | 43.27 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 0.35 |
| 　KernelPrepareMiss | 2.060 | 20.0% | 3.78 | 3.78 | 12.74 |
| 　KernelBlowMiss | 0.575 | 5.6% | 3.30 | 3.30 | 8.05 |
| （枠の外） | 0.007 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.7 / 4.8 | 2.6 / 2.9 | 7% | 0.988 / 12.19 | 42% |
| 相手の体（最初の掃き） | 123.7 / 112.0 | 16.5 / 23.6 | 59% | 3.061 / 8.82 | 31% |
| 掃き直し（2 回目以降） | 5.1 / 9.8 | 1.4 / 4.0 | 10% | 0.143 / 0.72 | 2% |
| 武器どうし | 128.0 / 100.7 | 5.6 / 9.7 | 24% | 1.282 / 7.19 | 25% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 26 / 41、Candidates 35630 / 76264、ScanSamples 423 / 613、ChunksTested 535 / 1235、BridgeCells 0 / 0、FilledRebuildCells 2337 / 5159、BeamRebuildCells 716 / 12536、DistanceRebuildCells 649 / 92、ChunksCleared 721 / 1422、NearSweepsSelf 3 / 3、NearSweepsOther 17 / 24、NearSweepsRepass 1 / 4、NearSweepsClash 6 / 10、CallsSelf 4 / 5、CallsOther 124 / 112、CallsRepass 5 / 10、CallsClash 128 / 101

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.58 s: **62.3**（破片 0、GC0 2）: Weapons 56.9・ContactSelf 45.3・SweepRun 44.7・RunCut 44.2・KernelBlow 42.9・WeaponClash 9.1・ContactClash 8.7・KernelBlowMiss 8.0・Snap 8.0・SnapStiffness 7.6・Control 3.2・DriveFighter 1.9・ApplyControl 1.8・Bepu 1.7・KernelPrepare 1.3・FighterStanding 1.3・Bend 1.1・BotRead 1.0・KernelPrepareMiss 0.7・MayTouch 0.6・Cut 0.6・SnapFind 0.4
- 種 1 の 0.67 s: **52.8**（破片 0、GC0 1）: Weapons 44.2・WeaponClash 42.3・ContactClash 41.7・Snap 33.2・SnapStiffness 32.9・SweepRun 8.4・RunCut 8.4・KernelBlow 7.7・Control 4.1・Bepu 4.1・DriveFighter 3.5・ApplyControl 3.4・FighterStanding 2.6・MayTouch 0.7・KernelBlowMiss 0.7・KernelPrepare 0.6・FighterStamina 0.4・Perception 0.4・SnapFind 0.3・ClashPush 0.3
- 種 1 の 5.75 s: **52.3**（破片 0、GC0 0）: Weapons 47.9・SweepRun 45.6・RunCut 45.3・KernelBlow 43.3・ContactSelf 37.1・ContactOther 8.0・KernelBlowMiss 4.4・Control 2.0・KernelPrepare 1.9・ContactRepass 1.6・Bepu 1.3・KernelPrepareMiss 0.9・DriveFighter 0.8・ApplyControl 0.8・Snap 0.6・FighterStanding 0.6・SnapFind 0.6・ControlTail 0.5・Kicks 0.4・MayTouch 0.4・BotRead 0.4・SweepSetup 0.3
- 種 1 の 12.70 s: **49.2**（破片 0、GC0 0）: Weapons 45.5・SweepRun 42.6・RunCut 42.3・KernelBlow 34.7・ContactSelf 33.5・KernelPrepare 7.5・ContactOther 6.2・KernelPrepareMiss 5.1・WeaponClash 4.7・ContactClash 3.6・Bepu 1.4・Control 1.4・ClashPush 1.1・KernelBlowMiss 0.9・DriveFighter 0.9・ApplyControl 0.8・FighterSplit 0.8・FighterStanding 0.6・MayTouch 0.3・RunMass 0.3・SweepSetup 0.3
- 種 1 の 1.60 s: **48.3**（破片 0、GC0 0）: Weapons 42.8・SweepRun 40.7・RunCut 40.3・KernelBlow 39.0・ContactSelf 38.5・Control 3.2・WeaponClash 3.1・ContactClash 2.8・KernelBlowMiss 2.6・Bepu 1.8・DriveFighter 1.7・ApplyControl 1.6・KernelPrepare 1.2・FighterStanding 1.2・BotRead 1.1・KernelPrepareMiss 0.6・Snap 0.4・Perception 0.3・RunMass 0.3
- 種 1 の 4.22 s: **41.6**（破片 0、GC0 0）: Weapons 37.4・SweepRun 20.3・RunCut 20.2・Cut 13.4・KernelBlow 12.1・ContactOther 11.1・WeaponClash 9.5・ContactClash 8.8・KernelPrepare 8.0・KernelBlowMiss 5.7・KernelPrepareMiss 5.5・ContactRepass 2.2・Bepu 1.8・Control 1.5・DriveFighter 0.8・SweepSetup 0.7・ApplyControl 0.7・Snap 0.7・FighterStanding 0.5・PostStep 0.5・ClashPush 0.5・SnapFind 0.4・BotRead 0.4・PostWounds 0.3
- 種 1 の 1.65 s: **39.0**（破片 0、GC0 0）: Weapons 34.4・SweepRun 32.4・ContactSelf 32.4・RunCut 32.0・KernelBlow 30.5・Control 2.4・Bepu 1.7・KernelPrepare 1.4・DriveFighter 1.3・ApplyControl 1.3・FighterStanding 0.9・WeaponClash 0.8・BotRead 0.7・ContactClash 0.6・KernelPrepareMiss 0.5・RunMass 0.4・KernelBlowMiss 0.3・Snap 0.3
- 種 1 の 4.42 s: **37.4**（破片 0、GC0 0）: Weapons 32.9・SweepRun 27.9・RunCut 27.7・KernelBlow 18.4・ContactOther 16.7・WeaponClash 13.3・ContactClash 12.5・KernelPrepare 9.2・KernelPrepareMiss 4.4・KernelBlowMiss 2.5・Bepu 2.0・Control 1.7・Snap 1.0・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.8・ContactRepass 0.8・ClashPush 0.6・FighterStanding 0.6・SnapFind 0.6・BotRead 0.4・MayTouch 0.4・SnapStiffness 0.4・Perception 0.3
- 種 1 の 5.73 s: **37.0**（破片 0、GC0 0）: Weapons 32.7・SweepRun 31.0・RunCut 30.8・KernelBlow 28.5・ContactSelf 23.1・KernelBlowMiss 7.8・ContactOther 5.4・ContactRepass 3.2・KernelPrepare 2.3・Control 2.0・KernelPrepareMiss 1.9・Bepu 1.3・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・ControlTail 0.6・BotRead 0.4・Kicks 0.4・MayTouch 0.4・Snap 0.3・SweepSetup 0.3
- 種 1 の 4.13 s: **36.9**（破片 0、GC0 0）: Weapons 33.0・SweepRun 29.8・RunCut 29.6・KernelBlow 21.4・WeaponClash 19.5・ContactClash 18.7・ContactOther 10.8・KernelPrepare 8.1・KernelBlowMiss 7.1・KernelPrepareMiss 6.2・Bepu 2.0・Control 1.4・ContactRepass 1.4・DriveFighter 0.7・ApplyControl 0.7・ClashPush 0.6・SweepSetup 0.5・FighterStanding 0.5・BotRead 0.4・Snap 0.4・MayTouch 0.3

