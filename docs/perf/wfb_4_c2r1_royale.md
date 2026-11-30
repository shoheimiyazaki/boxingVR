## perf royale（2026-12-01 07:53、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.0 s。物理 111・判断 78。
チェックサム（計測あり）: 72de46dd1a039ad9 452bc5804edbfc0
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 10.28 | 8.79 | 21.68 | 31.32 | 59.37 | 12.4% | 270 / 7 |
| 飛んでいる破片の数（描画の粒） | 595 | 601 | 1243 | 1500 | 1528 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.644 | 16.0% | 3.22 | 3.22 | 17.69 |
| 　Perception | 0.257 | 2.5% | 0.27 | 0.27 | 1.37 |
| 　BotRead | 0.325 | 3.2% | 1.60 | 1.60 | 16.20 |
| 　BotPerceive | 0.054 | 0.5% | 0.08 | 0.08 | 1.94 |
| 　BotRead2 | 0.052 | 0.5% | 0.09 | 0.09 | 1.99 |
| 　BotChoose | 0.019 | 0.2% | 0.55 | 0.55 | 13.02 |
| 　BotExecute | 0.018 | 0.2% | 0.07 | 0.07 | 1.18 |
| 　DriveFighter | 0.976 | 9.5% | 1.18 | 1.18 | 6.51 |
| 　ApplyControl | 0.922 | 9.0% | 1.13 | 1.13 | 6.04 |
| 　FighterStamina | 0.143 | 1.4% | 0.18 | 0.18 | 1.39 |
| 　FighterStanding | 0.662 | 6.4% | 0.81 | 0.81 | 4.28 |
| 　FighterDown | 0.014 | 0.1% | 0.00 | 0.00 | 3.18 |
| 　ControlTail | 0.043 | 0.4% | 0.09 | 0.09 | 4.18 |
| PreBepu | 0.058 | 0.6% | 0.09 | 0.09 | 0.24 |
| 　Remember | 0.034 | 0.3% | 0.05 | 0.05 | 0.14 |
| Bepu | 1.455 | 14.2% | 2.21 | 2.21 | 14.11 |
| CanvasImpacts | 0.023 | 0.2% | 0.04 | 0.04 | 0.56 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.53 |
| Weapons | 6.841 | 66.5% | 31.45 | 31.45 | 54.28 |
| 　MayTouch | 0.311 | 3.0% | 0.39 | 0.39 | 0.97 |
| 　SweepSetup | 0.263 | 2.6% | 0.51 | 0.51 | 7.59 |
| 　SetupRelative | 0.057 | 0.6% | 0.10 | 0.10 | 0.22 |
| 　SetupFar | 0.050 | 0.5% | 0.11 | 0.11 | 1.64 |
| 　SweepRun | 4.949 | 48.1% | 25.31 | 25.31 | 43.21 |
| 　RunCut | 4.881 | 47.5% | 25.03 | 25.03 | 42.84 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.053 | 0.5% | 0.23 | 0.23 | 1.10 |
| 　Snap | 0.149 | 1.5% | 2.17 | 2.17 | 26.10 |
| 　SnapStiffness | 0.050 | 0.5% | 1.84 | 1.84 | 25.83 |
| 　SnapFind | 0.094 | 0.9% | 0.32 | 0.32 | 0.66 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 2.87 |
| 　Bend | 0.016 | 0.2% | 0.11 | 0.11 | 0.92 |
| 　Cut | 0.088 | 0.9% | 1.47 | 1.47 | 15.14 |
| 　Debris | 0.012 | 0.1% | 0.08 | 0.08 | 2.99 |
| 　WeaponClash | 1.871 | 18.2% | 7.86 | 7.86 | 35.17 |
| 　ClashAfter | 0.008 | 0.1% | 0.03 | 0.03 | 3.00 |
| 　ClashPush | 0.498 | 4.8% | 0.70 | 0.70 | 1.96 |
| 　ContactSelf | 0.971 | 9.4% | 10.73 | 10.73 | 43.27 |
| 　ContactOther | 3.024 | 29.4% | 9.66 | 9.66 | 18.39 |
| 　ContactRepass | 0.136 | 1.3% | 0.60 | 0.60 | 2.99 |
| 　ContactClash | 1.286 | 12.5% | 7.03 | 7.03 | 34.54 |
| Disconnect | 0.008 | 0.1% | 0.05 | 0.05 | 1.45 |
| Kicks | 0.035 | 0.3% | 0.33 | 0.33 | 4.26 |
| Elbows | 0.003 | 0.0% | 0.01 | 0.01 | 0.30 |
| FighterSplit | 0.093 | 0.9% | 0.59 | 0.59 | 8.86 |
| After | 0.013 | 0.1% | 0.03 | 0.03 | 0.37 |
| PostStep | 0.089 | 0.9% | 0.14 | 0.14 | 0.70 |
| 　PostDebris | 0.078 | 0.8% | 0.11 | 0.11 | 0.67 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　PostRound | 0.006 | 0.1% | 0.01 | 0.01 | 0.40 |
| 　KernelPrepare | 2.629 | 25.6% | 7.10 | 7.10 | 13.38 |
| 　KernelPose | 0.011 | 0.1% | 0.04 | 0.04 | 0.09 |
| 　KernelBlow | 2.228 | 21.7% | 17.85 | 17.85 | 41.30 |
| 　FinishReplay | 0.005 | 0.1% | 0.04 | 0.04 | 0.14 |
| 　KernelPrepareMiss | 2.062 | 20.1% | 4.86 | 4.86 | 11.38 |
| 　KernelBlowMiss | 0.553 | 5.4% | 2.72 | 2.72 | 7.48 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.7 / 4.8 | 2.6 / 3.0 | 6% | 0.971 / 10.73 | 38% |
| 相手の体（最初の掃き） | 123.7 / 113.2 | 16.5 / 28.8 | 61% | 3.024 / 9.66 | 34% |
| 掃き直し（2 回目以降） | 5.1 / 10.2 | 1.4 / 4.4 | 9% | 0.136 / 0.60 | 2% |
| 武器どうし | 128.0 / 101.7 | 5.6 / 11.0 | 23% | 1.286 / 7.03 | 25% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 26 / 49、Candidates 35630 / 91367、ScanSamples 423 / 828、ChunksTested 535 / 1422、BridgeCells 0 / 0、FilledRebuildCells 2337 / 3716、BeamRebuildCells 716 / 19201、DistanceRebuildCells 649 / 320、ChunksCleared 721 / 1483、NearSweepsSelf 3 / 3、NearSweepsOther 17 / 29、NearSweepsRepass 1 / 4、NearSweepsClash 6 / 11、CallsSelf 4 / 5、CallsOther 124 / 113、CallsRepass 5 / 10、CallsClash 128 / 102

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.58 s: **59.4**（破片 0、GC0 0）: Weapons 54.3・ContactSelf 43.3・SweepRun 42.9・RunCut 42.5・KernelBlow 41.3・WeaponClash 8.5・ContactClash 8.0・Snap 7.9・SnapStiffness 7.5・KernelBlowMiss 7.5・Control 3.0・DriveFighter 1.8・ApplyControl 1.7・Bepu 1.6・FighterStanding 1.2・KernelPrepare 1.1・BotRead 0.9・MayTouch 0.8・KernelPrepareMiss 0.6・Cut 0.5・Bend 0.4・SnapFind 0.3・ClashPush 0.3
- 種 1 の 12.70 s: **50.0**（破片 0、GC0 0）: Weapons 46.1・SweepRun 43.2・RunCut 42.8・KernelBlow 35.3・ContactSelf 34.1・KernelPrepare 7.5・ContactOther 6.1・KernelPrepareMiss 5.1・WeaponClash 4.8・ContactClash 3.6・Control 1.5・Bepu 1.4・ClashPush 1.1・DriveFighter 1.0・ApplyControl 1.0・KernelBlowMiss 0.9・FighterStanding 0.8・FighterSplit 0.7・MayTouch 0.4・RunMass 0.3・SweepSetup 0.3
- 種 1 の 1.60 s: **50.0**（破片 0、GC0 0）: Weapons 44.1・SweepRun 41.1・RunCut 40.6・KernelBlow 39.4・ContactSelf 38.8・Control 3.4・WeaponClash 3.3・ContactClash 3.0・KernelBlowMiss 2.7・Bepu 1.9・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.2・KernelPrepare 1.2・BotRead 1.0・KernelPrepareMiss 0.6・MayTouch 0.5・Perception 0.4・Snap 0.4・SnapFind 0.4・RunMass 0.3
- 種 1 の 0.67 s: **46.0**（破片 0、GC0 0）: Weapons 37.3・WeaponClash 35.2・ContactClash 34.5・Snap 26.1・SnapStiffness 25.8・SweepRun 8.3・RunCut 8.3・KernelBlow 7.7・Control 4.4・Bepu 4.0・DriveFighter 3.7・ApplyControl 3.6・FighterStanding 2.8・MayTouch 0.7・KernelBlowMiss 0.7・KernelPrepare 0.6・FighterStamina 0.4・Perception 0.4・ClashPush 0.4
- 種 1 の 5.75 s: **42.1**（破片 0、GC0 0）: Weapons 37.8・SweepRun 35.4・RunCut 35.0・KernelBlow 33.0・ContactSelf 31.2・ContactOther 4.9・Control 2.0・KernelPrepare 1.9・Bepu 1.3・KernelPrepareMiss 0.8・DriveFighter 0.8・ApplyControl 0.8・Snap 0.7・SnapFind 0.6・KernelBlowMiss 0.6・FighterStanding 0.6・ControlTail 0.5・ContactRepass 0.5・MayTouch 0.4・BotRead 0.4・Kicks 0.4・RunMass 0.4・SweepSetup 0.3
- 種 1 の 4.22 s: **41.7**（破片 0、GC0 0）: Weapons 37.4・SweepRun 20.5・RunCut 20.4・Cut 13.2・KernelBlow 12.2・ContactOther 11.2・WeaponClash 9.5・ContactClash 8.8・KernelPrepare 8.1・KernelBlowMiss 5.8・KernelPrepareMiss 5.6・ContactRepass 2.3・Bepu 1.7・Control 1.5・SweepSetup 0.8・DriveFighter 0.8・ApplyControl 0.8・Snap 0.7・FighterStanding 0.5・ClashPush 0.5・PostStep 0.5・SnapFind 0.4・BotRead 0.4・PostWounds 0.3
- 種 1 の 12.67 s: **41.0**（破片 0、GC0 1）: Weapons 37.8・SweepRun 33.7・RunCut 33.5・KernelBlow 25.0・ContactSelf 22.9・KernelPrepare 8.5・ContactOther 7.6・WeaponClash 6.1・KernelPrepareMiss 5.6・ContactClash 4.8・KernelBlowMiss 2.5・Control 1.5・Bepu 1.2・ClashPush 1.2・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.7・MayTouch 0.4・SweepSetup 0.4・Cut 0.3
- 種 1 の 1.65 s: **39.4**（破片 0、GC0 0）: Weapons 34.5・ContactSelf 32.5・SweepRun 32.5・RunCut 32.0・KernelBlow 30.7・Control 2.6・Bepu 1.7・DriveFighter 1.4・ApplyControl 1.4・KernelPrepare 1.3・FighterStanding 1.0・WeaponClash 0.8・BotRead 0.7・ContactClash 0.6・KernelPrepareMiss 0.5・Snap 0.4・RunMass 0.4・KernelBlowMiss 0.3・SnapFind 0.3
- 種 1 の 12.72 s: **37.2**（破片 0、GC0 0）: Weapons 34.0・SweepRun 31.0・RunCut 30.8・KernelBlow 23.3・ContactSelf 21.8・KernelPrepare 7.5・ContactOther 6.2・KernelPrepareMiss 5.6・WeaponClash 4.9・ContactClash 3.7・Bepu 1.4・Control 1.4・ClashPush 1.2・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6・MayTouch 0.3・SweepSetup 0.3
- 種 1 の 4.42 s: **37.2**（破片 0、GC0 0）: Weapons 31.9・SweepRun 27.0・RunCut 26.8・KernelBlow 18.0・ContactOther 14.9・WeaponClash 14.4・ContactClash 13.6・KernelPrepare 8.7・KernelPrepareMiss 4.1・Bepu 2.4・KernelBlowMiss 2.2・Control 2.1・SweepSetup 1.1・DriveFighter 1.1・ApplyControl 1.0・Snap 1.0・ContactRepass 0.8・FighterStanding 0.7・ClashPush 0.6・SnapFind 0.5・BotRead 0.5・SnapStiffness 0.4・Perception 0.4・MayTouch 0.3

