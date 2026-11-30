## perf royale（2026-12-01 01:01、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.0 s。物理 110・判断 78。
チェックサム（計測あり）: cf850ea1329b862f 2ff5328e97ca3834
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 10.25 | 9.16 | 23.78 | 34.92 | 61.70 | 12.8% | 334 / 0 |
| 飛んでいる破片の数（描画の粒） | 450 | 371 | 1181 | 1390 | 1411 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.994 | 9.7% | 1.99 | 1.99 | 15.34 |
| 　Perception | 0.149 | 1.4% | 0.16 | 0.16 | 1.09 |
| 　BotRead | 0.178 | 1.7% | 0.41 | 0.41 | 14.36 |
| 　BotPerceive | 0.032 | 0.3% | 0.07 | 0.07 | 1.37 |
| 　BotRead2 | 0.024 | 0.2% | 0.06 | 0.06 | 2.37 |
| 　BotChoose | 0.013 | 0.1% | 0.01 | 0.01 | 12.60 |
| 　BotExecute | 0.008 | 0.1% | 0.01 | 0.01 | 1.19 |
| 　DriveFighter | 0.589 | 5.7% | 1.02 | 1.02 | 7.13 |
| 　ApplyControl | 0.556 | 5.4% | 0.80 | 0.80 | 3.97 |
| 　FighterStamina | 0.090 | 0.9% | 0.13 | 0.13 | 1.80 |
| 　FighterStanding | 0.334 | 3.3% | 0.53 | 0.53 | 1.74 |
| 　FighterDown | 0.064 | 0.6% | 0.03 | 0.03 | 3.15 |
| 　ControlTail | 0.040 | 0.4% | 0.33 | 0.33 | 4.35 |
| PreBepu | 0.028 | 0.3% | 0.04 | 0.04 | 0.36 |
| 　Remember | 0.014 | 0.1% | 0.02 | 0.02 | 0.34 |
| Bepu | 0.931 | 9.1% | 1.63 | 1.63 | 15.78 |
| CanvasImpacts | 0.017 | 0.2% | 0.03 | 0.03 | 1.09 |
| FistHits | 0.009 | 0.1% | 0.01 | 0.01 | 0.65 |
| Weapons | 7.951 | 77.5% | 37.69 | 37.69 | 58.18 |
| 　MayTouch | 0.319 | 3.1% | 0.45 | 0.45 | 0.91 |
| 　SweepSetup | 0.308 | 3.0% | 0.84 | 0.84 | 6.51 |
| 　SetupRelative | 0.074 | 0.7% | 0.09 | 0.09 | 0.37 |
| 　SetupFar | 0.061 | 0.6% | 0.10 | 0.10 | 0.38 |
| 　SweepRun | 6.012 | 58.6% | 30.65 | 30.65 | 51.49 |
| 　RunCut | 5.941 | 57.9% | 29.94 | 29.94 | 50.49 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RunMass | 0.048 | 0.5% | 0.50 | 0.50 | 3.24 |
| 　Snap | 0.165 | 1.6% | 1.46 | 1.46 | 21.04 |
| 　SnapStiffness | 0.045 | 0.4% | 1.08 | 1.08 | 20.79 |
| 　SnapFind | 0.115 | 1.1% | 0.33 | 0.33 | 0.63 |
| 　SnapSplit | 0.001 | 0.0% | 0.03 | 0.03 | 2.72 |
| 　Bend | 0.026 | 0.3% | 0.15 | 0.15 | 1.24 |
| 　Cut | 0.086 | 0.8% | 2.61 | 2.61 | 16.48 |
| 　Debris | 0.013 | 0.1% | 0.44 | 0.44 | 4.60 |
| 　WeaponClash | 1.540 | 15.0% | 8.63 | 8.63 | 28.39 |
| 　ClashAfter | 0.003 | 0.0% | 0.04 | 0.04 | 0.46 |
| 　ClashPush | 0.475 | 4.6% | 0.50 | 0.50 | 1.40 |
| 　ContactSelf | 2.162 | 21.1% | 11.75 | 11.75 | 41.25 |
| 　ContactOther | 3.104 | 30.3% | 12.63 | 12.63 | 43.33 |
| 　ContactRepass | 0.257 | 2.5% | 0.83 | 0.83 | 4.90 |
| 　ContactClash | 0.981 | 9.6% | 7.97 | 7.97 | 27.78 |
| Disconnect | 0.006 | 0.1% | 0.13 | 0.13 | 2.27 |
| Kicks | 0.106 | 1.0% | 0.13 | 0.13 | 3.60 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.38 |
| FighterSplit | 0.080 | 0.8% | 0.24 | 0.24 | 5.79 |
| After | 0.011 | 0.1% | 0.02 | 0.02 | 0.48 |
| PostStep | 0.113 | 1.1% | 0.25 | 0.25 | 4.41 |
| 　PostDebris | 0.095 | 0.9% | 0.19 | 0.19 | 4.36 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　PostSwings | 0.004 | 0.0% | 0.01 | 0.01 | 0.08 |
| 　PostRound | 0.012 | 0.1% | 0.01 | 0.01 | 0.19 |
| 　KernelPrepare | 3.044 | 29.7% | 5.96 | 5.96 | 12.73 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.15 |
| 　KernelBlow | 2.870 | 28.0% | 23.90 | 23.90 | 46.65 |
| 　FinishReplay | 0.010 | 0.1% | 0.19 | 0.19 | 5.77 |
| 　KernelPrepareMiss | 2.446 | 23.9% | 3.55 | 3.55 | 11.83 |
| 　KernelBlowMiss | 0.683 | 6.7% | 3.61 | 3.61 | 14.08 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 8.2 / 9.0 | 7.9 / 5.1 | 13% | 2.162 / 11.75 | 35% |
| 相手の体（最初の掃き） | 119.5 / 114.0 | 18.9 / 20.5 | 53% | 3.104 / 12.63 | 38% |
| 掃き直し（2 回目以降） | 8.8 / 11.6 | 2.9 / 4.0 | 10% | 0.257 / 0.83 | 3% |
| 武器どうし | 119.3 / 104.2 | 5.2 / 9.1 | 23% | 0.981 / 7.97 | 24% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 36 / 39、Candidates 40730 / 77863、ScanSamples 401 / 818、ChunksTested 776 / 1337、BridgeCells 0 / 0、FilledRebuildCells 1443 / 20100、BeamRebuildCells 503 / 7262、DistanceRebuildCells 522 / 6190、ChunksCleared 957 / 1337、NearSweepsSelf 8 / 5、NearSweepsOther 19 / 20、NearSweepsRepass 3 / 4、NearSweepsClash 5 / 9、CallsSelf 8 / 9、CallsOther 120 / 114、CallsRepass 9 / 12、CallsClash 119 / 104

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.87 s: **61.7**（破片 1、GC0 1）: Weapons 58.2・SweepRun 42.5・RunCut 38.6・ContactOther 32.6・KernelBlow 30.0・WeaponClash 12.2・ContactClash 11.5・Cut 11.3・KernelPrepare 8.5・KernelPrepareMiss 4.1・FinishReplay 3.4・KernelBlowMiss 3.3・SweepSetup 1.9・Control 1.4・Bepu 1.0・DriveFighter 0.8・ApplyControl 0.7・ContactRepass 0.7・RunMass 0.5・Snap 0.5・PostStep 0.5・ClashPush 0.5・FighterStanding 0.5・FighterSplit 0.4・PostDebris 0.4・Debris 0.4・MayTouch 0.4・BotRead 0.3
- 種 1 の 6.85 s: **61.0**（破片 0、GC0 0）: Weapons 55.9・SweepRun 51.5・RunCut 50.5・ContactOther 43.3・KernelBlow 40.7・KernelPrepare 9.7・WeaponClash 9.1・ContactClash 8.5・KernelPrepareMiss 5.5・KernelBlowMiss 3.7・Disconnect 2.3・Cut 1.6・Debris 1.2・Control 1.1・Bepu 1.0・RunMass 0.7・DriveFighter 0.6・ApplyControl 0.6・ClashPush 0.5・PostStep 0.4・FighterStanding 0.4・MayTouch 0.4・PostDebris 0.4・ContactRepass 0.4・Snap 0.4・SweepSetup 0.4・ContactSelf 0.3・FinishReplay 0.3
- 種 1 の 5.85 s: **54.0**（破片 0、GC0 0）: Weapons 51.0・SweepRun 48.6・RunCut 48.1・KernelBlow 46.7・ContactSelf 41.2・ContactOther 8.4・KernelPrepare 1.4・Control 1.2・KernelBlowMiss 1.1・Bepu 0.9・Snap 0.7・KernelPrepareMiss 0.6・SnapFind 0.6・DriveFighter 0.5・ApplyControl 0.4・RunMass 0.4・WeaponClash 0.4・FighterSplit 0.3・PostStep 0.3・ControlTail 0.3・FighterStanding 0.3・MayTouch 0.3・SweepSetup 0.3
- 種 1 の 10.30 s: **53.3**（破片 1、GC0 1）: Weapons 49.6・SweepRun 45.3・RunCut 44.8・ContactSelf 39.0・KernelBlow 38.4・KernelPrepare 6.3・ContactOther 4.9・KernelPrepareMiss 4.8・WeaponClash 2.3・ContactRepass 1.6・Bepu 1.3・ContactClash 1.2・Control 1.2・ClashPush 0.9・FighterSplit 0.7・DriveFighter 0.6・SweepSetup 0.6・ApplyControl 0.6・Cut 0.6・Bend 0.5・PostStep 0.5・PostDebris 0.4・RunMass 0.4・MayTouch 0.4・KernelBlowMiss 0.4・Snap 0.3
- 種 1 の 10.33 s: **52.3**（破片 1、GC0 0）: Weapons 48.8・SweepRun 45.0・RunCut 44.3・ContactSelf 39.2・KernelBlow 38.6・KernelPrepare 5.6・ContactOther 4.6・KernelPrepareMiss 3.8・WeaponClash 2.4・ContactClash 1.3・Bepu 1.3・Control 1.1・ContactRepass 1.1・ClashPush 1.0・DriveFighter 0.6・RunMass 0.6・Cut 0.6・ApplyControl 0.6・FighterSplit 0.6・PostStep 0.5・PostDebris 0.4・Snap 0.4・MayTouch 0.4・SweepSetup 0.4・Bend 0.3
- 種 1 の 6.17 s: **43.2**（破片 0、GC0 0）: Weapons 32.5・Cut 16.5・SweepRun 13.5・RunCut 13.3・Control 9.0・KernelBlow 7.7・ContactSelf 6.6・KernelPrepare 5.5・DriveFighter 5.4・ContactOther 4.9・KernelPrepareMiss 4.7・WeaponClash 3.7・ContactClash 3.3・ControlTail 2.9・KernelBlowMiss 2.7・ApplyControl 1.1・Bepu 1.1・FighterStanding 0.8・BotRead 0.6・Snap 0.5・SweepSetup 0.4・SnapFind 0.4・ClashPush 0.4・Bend 0.4・PostStep 0.3
- 種 1 の 4.18 s: **42.2**（破片 0、GC0 0）: Weapons 38.5・SweepRun 21.8・RunCut 21.7・ContactOther 16.6・Cut 13.6・KernelBlow 13.5・KernelPrepare 8.2・KernelPrepareMiss 6.0・WeaponClash 5.2・KernelBlowMiss 5.1・ContactClash 4.6・ContactRepass 2.2・Bepu 1.9・Control 1.1・DriveFighter 0.7・ApplyControl 0.6・SweepSetup 0.6・ClashPush 0.5・FighterStanding 0.5・Bend 0.4・PostStep 0.4・Snap 0.4・SnapFind 0.3・PostWounds 0.3・MayTouch 0.3
- 種 1 の 1.62 s: **40.6**（破片 0、GC0 0）: Weapons 36.8・SweepRun 33.4・RunCut 33.1・ContactSelf 32.7・KernelBlow 31.3・KernelBlowMiss 2.8・WeaponClash 1.9・KernelPrepare 1.7・Bepu 1.7・Control 1.6・ContactClash 1.4・KernelPrepareMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・FighterStanding 0.6・BotRead 0.4・Snap 0.4・FighterSplit 0.4・SnapFind 0.4・ClashPush 0.3
- 種 1 の 1.67 s: **40.3**（破片 0、GC0 0）: Weapons 36.7・ContactSelf 33.3・SweepRun 33.0・RunCut 32.4・KernelBlow 30.7・KernelBlowMiss 1.9・KernelPrepare 1.6・Control 1.6・Bepu 1.4・DriveFighter 1.0・ApplyControl 0.9・WeaponClash 0.9・KernelPrepareMiss 0.8・MayTouch 0.8・FighterStanding 0.6・RunMass 0.5・Snap 0.5・FighterSplit 0.4・BotRead 0.4・SnapFind 0.4・ContactClash 0.4・Cut 0.4・ClashPush 0.3
- 種 1 の 1.60 s: **40.1**（破片 0、GC0 0）: Weapons 36.1・SweepRun 32.4・ContactSelf 30.8・RunCut 29.2・KernelBlow 27.5・RunMass 3.2・KernelBlowMiss 3.0・WeaponClash 2.8・ContactClash 2.3・Bepu 1.8・Control 1.7・KernelPrepare 1.6・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.9・KernelPrepareMiss 0.7・FighterStanding 0.6・BotRead 0.5・FighterSplit 0.4・Snap 0.4・SnapFind 0.4・ClashPush 0.3

