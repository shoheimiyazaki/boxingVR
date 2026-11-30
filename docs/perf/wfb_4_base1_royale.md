## perf royale（2026-12-01 07:52、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 37.5 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 15.05 | 13.72 | 29.85 | 43.32 | 53.67 | 33.6% | 683 / 7 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.635 | 10.9% | 2.37 | 2.37 | 15.93 |
| 　Perception | 0.220 | 1.5% | 0.27 | 0.27 | 1.07 |
| 　BotRead | 0.314 | 2.1% | 0.58 | 0.58 | 14.68 |
| 　BotPerceive | 0.068 | 0.5% | 0.08 | 0.08 | 2.18 |
| 　BotRead2 | 0.042 | 0.3% | 0.14 | 0.14 | 2.62 |
| 　BotChoose | 0.017 | 0.1% | 0.02 | 0.02 | 13.12 |
| 　BotExecute | 0.013 | 0.1% | 0.02 | 0.02 | 1.14 |
| 　DriveFighter | 0.963 | 6.4% | 1.21 | 1.21 | 8.67 |
| 　ApplyControl | 0.923 | 6.1% | 1.15 | 1.15 | 8.64 |
| 　FighterStamina | 0.153 | 1.0% | 0.20 | 0.20 | 1.43 |
| 　FighterStanding | 0.606 | 4.0% | 0.81 | 0.81 | 8.35 |
| 　FighterDown | 0.049 | 0.3% | 0.00 | 0.00 | 3.45 |
| 　ControlTail | 0.083 | 0.6% | 0.16 | 0.16 | 4.24 |
| PreBepu | 0.054 | 0.4% | 0.08 | 0.08 | 1.43 |
| 　Remember | 0.028 | 0.2% | 0.04 | 0.04 | 1.41 |
| Bepu | 1.501 | 10.0% | 1.66 | 1.66 | 15.27 |
| CanvasImpacts | 0.025 | 0.2% | 0.05 | 0.05 | 0.51 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 11.233 | 74.7% | 40.62 | 40.62 | 48.07 |
| 　MayTouch | 0.619 | 4.1% | 0.68 | 0.68 | 1.43 |
| 　SweepSetup | 0.556 | 3.7% | 1.16 | 1.16 | 12.64 |
| 　SetupRelative | 0.141 | 0.9% | 0.20 | 0.20 | 0.40 |
| 　SetupFar | 0.107 | 0.7% | 0.26 | 0.26 | 0.64 |
| 　SweepRun | 7.782 | 51.7% | 33.41 | 33.41 | 40.37 |
| 　RunCut | 7.677 | 51.0% | 32.98 | 32.98 | 39.29 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.075 | 0.5% | 0.32 | 0.32 | 1.84 |
| 　Snap | 0.241 | 1.6% | 1.23 | 1.23 | 15.87 |
| 　SnapStiffness | 0.059 | 0.4% | 0.29 | 0.29 | 15.37 |
| 　SnapFind | 0.173 | 1.1% | 0.83 | 0.83 | 1.38 |
| 　SnapSplit | 0.004 | 0.0% | 0.07 | 0.07 | 5.06 |
| 　Bend | 0.037 | 0.2% | 0.26 | 0.26 | 1.07 |
| 　Cut | 0.119 | 0.8% | 1.58 | 1.58 | 16.09 |
| 　Debris | 0.013 | 0.1% | 0.13 | 0.13 | 2.93 |
| 　WeaponClash | 2.974 | 19.8% | 11.22 | 11.22 | 24.91 |
| 　ClashAfter | 0.009 | 0.1% | 0.08 | 0.08 | 2.94 |
| 　ClashPush | 0.989 | 6.6% | 1.02 | 1.02 | 3.44 |
| 　ContactSelf | 1.343 | 8.9% | 1.99 | 1.99 | 33.09 |
| 　ContactOther | 5.027 | 33.4% | 23.38 | 23.38 | 42.13 |
| 　ContactRepass | 0.323 | 2.1% | 0.64 | 0.64 | 3.08 |
| 　ContactClash | 1.816 | 12.1% | 9.91 | 9.91 | 21.69 |
| Disconnect | 0.009 | 0.1% | 0.10 | 0.10 | 0.47 |
| Kicks | 0.330 | 2.2% | 0.55 | 0.55 | 5.61 |
| Elbows | 0.003 | 0.0% | 0.01 | 0.01 | 0.03 |
| FighterSplit | 0.121 | 0.8% | 1.63 | 1.63 | 16.06 |
| After | 0.017 | 0.1% | 0.06 | 0.06 | 0.53 |
| PostStep | 0.100 | 0.7% | 0.35 | 0.35 | 4.69 |
| 　PostDebris | 0.089 | 0.6% | 0.30 | 0.30 | 4.64 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.27 |
| 　KernelPrepare | 4.737 | 31.5% | 16.71 | 16.71 | 23.25 |
| 　KernelPose | 0.013 | 0.1% | 0.04 | 0.04 | 0.08 |
| 　KernelBlow | 2.903 | 19.3% | 16.14 | 16.14 | 35.88 |
| 　FinishReplay | 0.008 | 0.1% | 0.05 | 0.05 | 0.24 |
| 　KernelPrepareMiss | 3.850 | 25.6% | 11.32 | 11.32 | 15.65 |
| 　KernelBlowMiss | 0.509 | 3.4% | 1.05 | 1.05 | 6.93 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.4 | 4.0 / 2.6 | 2% | 1.343 / 1.99 | 6% |
| 相手の体（最初の掃き） | 271.0 / 236.0 | 33.8 / 72.1 | 67% | 5.027 / 23.38 | 65% |
| 掃き直し（2 回目以降） | 9.2 / 17.5 | 3.9 / 6.0 | 6% | 0.323 / 0.64 | 2% |
| 武器どうし | 304.5 / 211.9 | 11.0 / 26.5 | 25% | 1.816 / 9.91 | 28% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 111、Candidates 64752 / 212903、ScanSamples 536 / 834、ChunksTested 884 / 1854、BridgeCells 0 / 0、FilledRebuildCells 2896 / 9584、BeamRebuildCells 906 / 976、DistanceRebuildCells 1001 / 2036、ChunksCleared 970 / 1178、NearSweepsSelf 4 / 3、NearSweepsOther 34 / 72、NearSweepsRepass 4 / 6、NearSweepsClash 11 / 26、CallsSelf 4 / 4、CallsOther 271 / 236、CallsRepass 9 / 17、CallsClash 304 / 212

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.95 s: **53.7**（破片 1、GC0 0）: Weapons 31.2・SweepRun 26.2・RunCut 25.9・ContactOther 19.5・FighterSplit 16.1・KernelBlow 14.7・KernelPrepare 11.1・KernelPrepareMiss 8.7・WeaponClash 7.3・ContactClash 6.3・Control 3.2・Bepu 2.3・DriveFighter 1.9・ContactSelf 1.5・ApplyControl 1.4・KernelBlowMiss 1.4・FighterStanding 1.1・Snap 1.1・ContactRepass 1.0・SnapFind 0.9・SweepSetup 0.9・MayTouch 0.8・ClashPush 0.7・BotRead 0.5・ControlTail 0.5・Kicks 0.4・PostStep 0.4・PostDebris 0.3
- 種 1 の 8.50 s: **52.7**（破片 2、GC0 0）: Weapons 48.1・ContactOther 42.1・SweepRun 40.4・RunCut 39.3・KernelBlow 30.2・KernelPrepare 9.0・KernelPrepareMiss 5.5・WeaponClash 2.5・Snap 2.1・Control 1.9・Bepu 1.7・KernelBlowMiss 1.5・ClashPush 1.3・SnapFind 1.1・ContactClash 1.0・DriveFighter 1.0・SnapStiffness 0.9・ApplyControl 0.9・RunMass 0.9・SweepSetup 0.8・FighterSplit 0.8・MayTouch 0.8・ContactRepass 0.7・Cut 0.7・FighterStanding 0.6・BotRead 0.6・Bend 0.5
- 種 1 の 4.30 s: **51.1**（破片 0、GC0 0）: Weapons 45.3・SweepRun 37.7・RunCut 37.2・ContactOther 30.4・KernelPrepare 23.3・KernelPrepareMiss 15.6・KernelBlow 13.8・WeaponClash 10.8・ContactClash 9.4・Control 2.8・DriveFighter 1.7・Bepu 1.7・ApplyControl 1.6・Snap 1.5・SweepSetup 1.4・ContactRepass 1.3・FighterStanding 1.2・SnapFind 1.1・ClashPush 1.1・MayTouch 0.6・KernelBlowMiss 0.6・FighterSplit 0.6・BotRead 0.5・RunMass 0.4・Perception 0.3・SnapStiffness 0.3・PostStep 0.3
- 種 1 の 4.52 s: **50.3**（破片 0、GC0 0）: Weapons 45.7・SweepRun 38.7・RunCut 38.4・ContactOther 22.3・KernelPrepare 21.4・WeaponClash 20.9・ContactClash 19.2・KernelBlow 16.9・KernelPrepareMiss 14.0・Control 2.1・Bepu 1.7・SweepSetup 1.5・ClashPush 1.3・DriveFighter 1.3・ApplyControl 1.2・Snap 1.2・KernelBlowMiss 1.0・SnapFind 0.9・FighterStanding 0.8・MayTouch 0.7・BotRead 0.4・PostStep 0.4・SetupFar 0.3・PostDebris 0.3
- 種 1 の 6.60 s: **50.0**（破片 0、GC0 1）: Weapons 34.8・SweepRun 31.7・RunCut 31.0・ContactOther 23.2・KernelBlow 17.6・KernelPrepare 13.3・KernelPrepareMiss 8.7・WeaponClash 8.1・FighterSplit 7.6・ContactClash 6.9・Kicks 3.1・Control 2.5・ContactSelf 1.6・Bepu 1.4・Snap 1.2・SnapFind 1.0・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・SweepSetup 0.9・MayTouch 0.7・RunMass 0.6・FighterStanding 0.6・BotRead 0.6・KernelBlowMiss 0.6・Cut 0.5・ControlTail 0.4・Bend 0.4・PostStep 0.3・PostDebris 0.3
- 種 1 の 4.55 s: **49.1**（破片 0、GC0 0）: Weapons 44.2・SweepRun 37.0・RunCut 36.8・KernelPrepare 21.4・WeaponClash 21.0・ContactOther 20.4・ContactClash 19.3・KernelBlow 15.3・KernelPrepareMiss 13.1・Control 2.3・Bepu 1.8・KernelBlowMiss 1.4・SweepSetup 1.4・ClashPush 1.4・DriveFighter 1.3・ApplyControl 1.2・Snap 1.2・FighterStanding 0.9・SnapFind 0.9・MayTouch 0.7・BotRead 0.5・ContactSelf 0.4・PostStep 0.4・SetupFar 0.3・PostDebris 0.3・Perception 0.3
- 種 1 の 4.42 s: **49.1**（破片 0、GC0 1）: Weapons 44.0・SweepRun 36.5・RunCut 36.1・ContactOther 30.2・KernelPrepare 20.0・KernelBlow 15.9・KernelPrepareMiss 14.7・WeaponClash 9.2・ContactClash 7.9・Control 2.4・Bepu 1.6・ContactRepass 1.6・KernelBlowMiss 1.5・DriveFighter 1.3・SweepSetup 1.3・ApplyControl 1.3・Snap 1.1・ClashPush 1.0・Cut 0.9・FighterStanding 0.9・SnapFind 0.8・MayTouch 0.7・BotRead 0.5・Perception 0.4・Bend 0.4・SetupFar 0.3
- 種 1 の 5.73 s: **48.7**（破片 0、GC0 0）: Weapons 43.2・SweepRun 39.5・RunCut 39.2・KernelBlow 35.9・ContactSelf 33.1・ContactOther 6.8・KernelPrepare 3.3・Control 2.5・KernelPrepareMiss 2.2・Bepu 1.5・BotRead 0.9・DriveFighter 0.8・ContactRepass 0.8・Snap 0.8・ApplyControl 0.8・KernelBlowMiss 0.8・WeaponClash 0.8・MayTouch 0.7・SnapFind 0.7・PostStep 0.7・PostDebris 0.7・FighterStanding 0.6・SweepSetup 0.5・ControlTail 0.5・Kicks 0.4・ContactClash 0.3
- 種 1 の 4.47 s: **48.3**（破片 0、GC0 1）: Weapons 43.5・SweepRun 33.2・RunCut 33.0・ContactOther 22.4・KernelPrepare 20.1・WeaponClash 17.9・ContactClash 16.2・KernelPrepareMiss 14.2・KernelBlow 12.8・Snap 3.7・SweepSetup 2.3・Control 2.2・Bepu 1.6・SnapSplit 1.6・SnapStiffness 1.3・DriveFighter 1.3・ApplyControl 1.3・ClashPush 1.1・KernelBlowMiss 1.1・ContactRepass 1.1・FighterStanding 0.9・MayTouch 0.6・SnapFind 0.6・BotRead 0.4・ClashAfter 0.4・Cut 0.4・Disconnect 0.3・PostStep 0.3・SetupFar 0.3
- 種 1 の 4.25 s: **47.8**（破片 0、GC0 0）: Weapons 42.7・SweepRun 23.7・RunCut 23.6・ContactOther 18.5・KernelPrepare 15.2・Cut 13.2・KernelPrepareMiss 11.2・WeaponClash 8.5・KernelBlow 8.3・ContactClash 7.3・Control 2.4・Bepu 1.5・DriveFighter 1.4・ApplyControl 1.4・KernelBlowMiss 1.4・SweepSetup 1.2・FighterStanding 1.0・ClashPush 1.0・Snap 0.8・PostStep 0.5・ContactRepass 0.5・SnapFind 0.5・MayTouch 0.5・BotRead 0.5・Bend 0.4・PostWounds 0.3・Disconnect 0.3・Perception 0.3

