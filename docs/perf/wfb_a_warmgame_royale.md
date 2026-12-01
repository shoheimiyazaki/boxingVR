## perf royale（2026-12-01 10:59、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 32.1 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.81 | 10.50 | 29.36 | 40.59 | 94.85 | 26.4% | 529 / 3 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.534 | 12.0% | 1.87 | 1.87 | 16.73 |
| 　Perception | 0.265 | 2.1% | 0.41 | 0.41 | 2.02 |
| 　BotRead | 0.262 | 2.0% | 0.23 | 0.23 | 15.57 |
| 　BotPerceive | 0.046 | 0.4% | 0.03 | 0.03 | 1.22 |
| 　BotRead2 | 0.037 | 0.3% | 0.05 | 0.05 | 2.60 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.66 |
| 　BotExecute | 0.010 | 0.1% | 0.02 | 0.02 | 0.32 |
| 　DriveFighter | 0.905 | 7.1% | 1.03 | 1.03 | 3.03 |
| 　ApplyControl | 0.874 | 6.8% | 0.99 | 0.99 | 2.91 |
| 　FighterStamina | 0.146 | 1.1% | 0.16 | 0.16 | 2.20 |
| 　FighterStanding | 0.573 | 4.5% | 0.69 | 0.69 | 1.97 |
| 　FighterDown | 0.041 | 0.3% | 0.00 | 0.00 | 0.42 |
| 　ControlTail | 0.046 | 0.4% | 0.10 | 0.10 | 2.71 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 1.63 |
| 　Remember | 0.028 | 0.2% | 0.03 | 0.03 | 1.56 |
| Bepu | 1.368 | 10.7% | 1.64 | 1.64 | 10.22 |
| CanvasImpacts | 0.024 | 0.2% | 0.03 | 0.03 | 0.44 |
| FistHits | 0.010 | 0.1% | 0.02 | 0.02 | 0.72 |
| Weapons | 9.536 | 74.4% | 42.84 | 42.84 | 89.82 |
| 　MayTouch | 0.533 | 4.2% | 0.74 | 0.74 | 1.54 |
| 　SweepSetup | 0.397 | 3.1% | 1.46 | 1.46 | 7.36 |
| 　SetupRelative | 0.114 | 0.9% | 0.30 | 0.30 | 0.40 |
| 　SetupFar | 0.070 | 0.5% | 0.23 | 0.23 | 0.32 |
| 　SweepRun | 6.454 | 50.4% | 35.15 | 35.15 | 75.11 |
| 　RunCut | 6.360 | 49.7% | 34.56 | 34.56 | 74.52 |
| 　RunMass | 0.073 | 0.6% | 0.52 | 0.52 | 1.40 |
| 　Snap | 0.173 | 1.3% | 0.72 | 0.72 | 3.60 |
| 　SnapStiffness | 0.032 | 0.2% | 0.16 | 0.16 | 3.49 |
| 　SnapFind | 0.137 | 1.1% | 0.55 | 0.55 | 0.88 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.06 |
| 　Bend | 0.019 | 0.2% | 0.08 | 0.08 | 0.43 |
| 　Cut | 0.069 | 0.5% | 0.32 | 0.32 | 9.52 |
| 　Debris | 0.009 | 0.1% | 0.06 | 0.06 | 0.56 |
| 　WeaponClash | 2.626 | 20.5% | 14.96 | 14.96 | 52.45 |
| 　ClashAfter | 0.003 | 0.0% | 0.03 | 0.03 | 0.37 |
| 　ClashPush | 0.917 | 7.2% | 2.96 | 2.96 | 3.91 |
| 　ContactSelf | 1.346 | 10.5% | 1.99 | 1.99 | 32.68 |
| 　ContactOther | 3.930 | 30.7% | 22.62 | 22.62 | 40.73 |
| 　ContactRepass | 0.267 | 2.1% | 1.07 | 1.07 | 2.62 |
| 　ContactClash | 1.585 | 12.4% | 11.79 | 11.79 | 48.98 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.48 |
| Kicks | 0.051 | 0.4% | 0.37 | 0.37 | 4.56 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.34 |
| FighterSplit | 0.121 | 0.9% | 0.47 | 0.47 | 6.98 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.06 |
| PostStep | 0.081 | 0.6% | 0.17 | 0.17 | 1.78 |
| 　PostDebris | 0.065 | 0.5% | 0.16 | 0.16 | 0.36 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　PostRound | 0.010 | 0.1% | 0.01 | 0.01 | 1.78 |
| 　KernelPrepare | 3.822 | 29.8% | 19.28 | 19.28 | 26.94 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.23 |
| 　KernelBlow | 2.506 | 19.6% | 15.14 | 15.14 | 48.10 |
| 　FinishReplay | 0.005 | 0.0% | 0.03 | 0.03 | 0.11 |
| 　KernelPrepareMiss | 3.075 | 24.0% | 13.91 | 13.91 | 21.13 |
| 　KernelBlowMiss | 0.491 | 3.8% | 2.83 | 2.83 | 10.32 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 4.8 | 3.5 / 2.9 | 2% | 1.346 / 1.99 | 5% |
| 相手の体（最初の掃き） | 212.8 / 244.8 | 28.3 / 122.0 | 68% | 3.930 / 22.62 | 60% |
| 掃き直し（2 回目以降） | 9.4 / 26.2 | 3.5 / 10.9 | 6% | 0.267 / 1.07 | 3% |
| 武器どうし | 186.3 / 220.2 | 11.1 / 44.9 | 25% | 1.585 / 11.79 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 182、Candidates 52911 / 277819、ScanSamples 454 / 2418、ChunksTested 916 / 4527、BridgeCells 0 / 0、FilledRebuildCells 1709 / 31458、BeamRebuildCells 460 / 1619、DistanceRebuildCells 535 / 6326、ChunksCleared 1113 / 4753、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 122、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 45、CallsSelf 5 / 5、CallsOther 213 / 245、CallsRepass 9 / 26、CallsClash 186 / 220

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **94.8**（破片 0、GC0 0）: Weapons 89.8・SweepRun 75.1・RunCut 74.5・WeaponClash 52.4・ContactClash 49.0・KernelBlow 48.1・ContactOther 33.4・KernelPrepare 26.1・KernelPrepareMiss 18.9・KernelBlowMiss 10.3・SweepSetup 7.4・ClashPush 3.1・Control 1.9・Bepu 1.7・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.8・SnapFind 0.7・FighterSplit 0.7・FighterStanding 0.7・ContactSelf 0.6・Perception 0.5・RunMass 0.5・Disconnect 0.5・SnapStiffness 0.5・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.40 s: **70.5**（破片 0、GC0 1）: Weapons 66.2・SweepRun 58.0・RunCut 57.3・ContactOther 40.7・KernelBlow 30.2・KernelPrepare 26.9・KernelPrepareMiss 21.1・WeaponClash 20.1・ContactClash 16.9・KernelBlowMiss 8.2・ClashPush 3.0・ContactRepass 2.0・Control 2.0・Bepu 1.6・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.9・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Perception 0.6・RunMass 0.5・Cut 0.5・SetupRelative 0.4・FighterSplit 0.3
- 種 2 の 10.43 s: **56.2**（破片 0、GC0 0）: Weapons 52.0・SweepRun 44.3・RunCut 43.1・ContactOther 30.8・KernelPrepare 25.0・KernelPrepareMiss 19.9・KernelBlow 17.9・WeaponClash 16.4・ContactClash 13.2・KernelBlowMiss 4.8・ClashPush 2.9・ContactRepass 2.3・Control 2.1・Bepu 1.6・SweepSetup 1.1・RunMass 1.1・DriveFighter 1.0・ApplyControl 1.0・Perception 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Cut 0.5・SetupRelative 0.3
- 種 2 の 10.42 s: **55.5**（破片 0、GC0 0）: Weapons 50.6・SweepRun 43.2・RunCut 42.3・ContactOther 28.1・KernelPrepare 23.3・KernelBlow 18.7・WeaponClash 18.0・KernelPrepareMiss 16.9・ContactClash 14.9・KernelBlowMiss 5.4・ClashPush 2.9・Control 2.1・Bepu 2.0・ContactRepass 1.8・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・RunMass 0.8・Perception 0.8・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4・SetupRelative 0.3
- 種 2 の 10.37 s: **48.1**（破片 0、GC0 0）: Weapons 44.2・SweepRun 36.1・RunCut 35.7・KernelPrepare 25.4・ContactOther 21.0・KernelPrepareMiss 20.2・WeaponClash 18.6・ContactClash 15.0・KernelBlow 10.1・ClashPush 3.5・KernelBlowMiss 3.1・ContactRepass 1.8・Bepu 1.6・Control 1.6・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.6・Cut 0.5・FighterSplit 0.4・SetupRelative 0.3・RunMass 0.3
- 種 2 の 10.35 s: **47.9**（破片 0、GC0 1）: Weapons 43.1・SweepRun 34.7・RunCut 33.8・ContactOther 21.3・KernelPrepare 20.5・WeaponClash 16.5・KernelPrepareMiss 15.8・KernelBlow 13.1・ContactClash 12.9・ClashPush 3.4・ContactSelf 2.6・KernelBlowMiss 2.5・Control 1.7・Bepu 1.7・SweepSetup 1.2・DriveFighter 1.1・ApplyControl 1.0・FighterSplit 1.0・RunMass 0.9・Snap 0.8・FighterStanding 0.7・SnapFind 0.7・MayTouch 0.7・ContactRepass 0.7・SetupRelative 0.3・Perception 0.3
- 種 2 の 10.45 s: **46.8**（破片 0、GC0 1）: Weapons 42.5・SweepRun 34.2・RunCut 33.9・ContactOther 25.3・KernelPrepare 22.9・KernelPrepareMiss 16.9・WeaponClash 12.8・KernelBlow 10.8・ContactClash 9.7・KernelBlowMiss 3.9・ClashPush 2.9・Control 2.0・ContactRepass 1.9・SweepSetup 1.8・Bepu 1.7・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.7・FighterStanding 0.7・Perception 0.7・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 7.95 s: **45.3**（破片 0、GC0 1）: Weapons 40.9・SweepRun 32.1・RunCut 31.5・ContactOther 24.2・KernelPrepare 17.5・KernelBlow 13.8・KernelPrepareMiss 12.8・WeaponClash 12.3・ContactClash 8.6・ClashPush 3.5・KernelBlowMiss 3.0・Control 1.9・Bepu 1.6・ContactSelf 1.5・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・Cut 0.8・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.5・FighterSplit 0.4・Perception 0.4・SetupRelative 0.3
- 種 2 の 7.40 s: **44.5**（破片 0、GC0 0）: Weapons 36.5・SweepRun 33.2・RunCut 32.8・ContactOther 23.7・KernelPrepare 20.1・KernelPrepareMiss 16.1・KernelBlow 12.5・WeaponClash 8.5・ContactClash 6.1・Kicks 3.8・ClashPush 2.1・KernelBlowMiss 2.1・ContactRepass 1.9・Control 1.9・Bepu 1.7・DriveFighter 1.1・SweepSetup 1.0・ApplyControl 1.0・MayTouch 0.9・Snap 0.7・FighterStanding 0.7・SnapFind 0.5・FighterSplit 0.4・Cut 0.4・RunMass 0.3
- 種 2 の 10.53 s: **43.6**（破片 0、GC0 1）: Weapons 39.1・SweepRun 31.1・RunCut 30.7・ContactOther 19.4・KernelPrepare 18.9・WeaponClash 16.4・ContactClash 13.2・KernelPrepareMiss 12.6・KernelBlow 11.6・ClashPush 2.9・Control 1.9・Bepu 1.8・KernelBlowMiss 1.7・SweepSetup 1.5・DriveFighter 1.1・ApplyControl 1.1・ContactRepass 0.9・MayTouch 0.8・Snap 0.8・FighterStanding 0.7・SnapFind 0.6・FighterSplit 0.4・RunMass 0.3・Perception 0.3

