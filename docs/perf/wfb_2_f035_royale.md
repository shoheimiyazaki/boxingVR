## perf royale（2026-12-01 09:44、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 36.6 s。物理 111・判断 78。
チェックサム（計測あり）: e0bf6c04587871b3 b54daf8f5cb6cbb7
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.85 | 12.66 | 32.78 | 41.75 | 63.50 | 30.9% | 610 / 7 |
| 飛んでいる破片の数（描画の粒） | 753 | 747 | 1871 | 2385 | 2445 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.749 | 11.8% | 2.32 | 2.32 | 14.88 |
| 　Perception | 0.304 | 2.1% | 0.50 | 0.50 | 1.26 |
| 　BotRead | 0.285 | 1.9% | 0.43 | 0.43 | 13.42 |
| 　BotPerceive | 0.060 | 0.4% | 0.20 | 0.20 | 1.32 |
| 　BotRead2 | 0.047 | 0.3% | 0.06 | 0.06 | 2.43 |
| 　BotChoose | 0.017 | 0.1% | 0.02 | 0.02 | 12.51 |
| 　BotExecute | 0.012 | 0.1% | 0.02 | 0.02 | 0.70 |
| 　DriveFighter | 1.055 | 7.1% | 1.20 | 1.20 | 4.94 |
| 　ApplyControl | 0.994 | 6.7% | 1.02 | 1.02 | 4.18 |
| 　FighterStamina | 0.150 | 1.0% | 0.16 | 0.16 | 1.95 |
| 　FighterStanding | 0.624 | 4.2% | 0.64 | 0.64 | 2.01 |
| 　FighterDown | 0.100 | 0.7% | 0.09 | 0.09 | 3.23 |
| 　ControlTail | 0.054 | 0.4% | 0.10 | 0.10 | 2.91 |
| PreBepu | 0.058 | 0.4% | 0.06 | 0.06 | 0.39 |
| 　Remember | 0.028 | 0.2% | 0.03 | 0.03 | 0.36 |
| Bepu | 1.507 | 10.1% | 1.58 | 1.58 | 14.97 |
| CanvasImpacts | 0.025 | 0.2% | 0.03 | 0.03 | 0.59 |
| FistHits | 0.012 | 0.1% | 0.01 | 0.01 | 0.90 |
| Weapons | 11.069 | 74.6% | 40.85 | 40.85 | 58.18 |
| 　MayTouch | 0.627 | 4.2% | 0.74 | 0.74 | 1.18 |
| 　SweepSetup | 0.508 | 3.4% | 1.84 | 1.84 | 19.68 |
| 　SetupRelative | 0.141 | 0.9% | 0.25 | 0.25 | 0.39 |
| 　SetupFar | 0.085 | 0.6% | 0.19 | 0.19 | 0.29 |
| 　SweepRun | 7.556 | 50.9% | 32.94 | 32.94 | 39.88 |
| 　RunCut | 7.452 | 50.2% | 32.49 | 32.49 | 39.66 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.078 | 0.5% | 0.38 | 0.38 | 1.47 |
| 　Snap | 0.203 | 1.4% | 0.82 | 0.82 | 8.27 |
| 　SnapStiffness | 0.043 | 0.3% | 0.15 | 0.15 | 8.04 |
| 　SnapFind | 0.155 | 1.0% | 0.61 | 0.61 | 1.14 |
| 　SnapSplit | 0.002 | 0.0% | 0.05 | 0.05 | 2.13 |
| 　Bend | 0.019 | 0.1% | 0.11 | 0.11 | 0.43 |
| 　Cut | 0.092 | 0.6% | 1.37 | 1.37 | 15.94 |
| 　Debris | 0.013 | 0.1% | 0.07 | 0.07 | 4.74 |
| 　WeaponClash | 3.126 | 21.1% | 9.41 | 9.41 | 35.08 |
| 　ClashAfter | 0.010 | 0.1% | 0.08 | 0.08 | 4.78 |
| 　ClashPush | 0.980 | 6.6% | 1.93 | 1.93 | 3.55 |
| 　ContactSelf | 0.793 | 5.3% | 3.75 | 3.75 | 19.38 |
| 　ContactOther | 5.089 | 34.3% | 22.15 | 22.15 | 27.44 |
| 　ContactRepass | 0.438 | 3.0% | 2.33 | 2.33 | 4.62 |
| 　ContactClash | 1.960 | 13.2% | 7.23 | 7.23 | 31.70 |
| Disconnect | 0.016 | 0.1% | 0.06 | 0.06 | 1.05 |
| Kicks | 0.179 | 1.2% | 0.62 | 0.62 | 5.86 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.60 |
| FighterSplit | 0.111 | 0.8% | 0.36 | 0.36 | 3.41 |
| After | 0.018 | 0.1% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.093 | 0.6% | 0.20 | 0.20 | 0.60 |
| 　PostDebris | 0.078 | 0.5% | 0.17 | 0.17 | 0.58 |
| 　PostWounds | 0.002 | 0.0% | 0.02 | 0.02 | 0.34 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.009 | 0.1% | 0.01 | 0.01 | 0.26 |
| 　KernelPrepare | 4.947 | 33.3% | 18.51 | 18.51 | 23.06 |
| 　KernelPose | 0.010 | 0.1% | 0.04 | 0.04 | 0.10 |
| 　KernelBlow | 2.471 | 16.6% | 13.87 | 13.87 | 21.46 |
| 　FinishReplay | 0.007 | 0.0% | 0.02 | 0.02 | 4.25 |
| 　KernelPrepareMiss | 4.135 | 27.8% | 14.06 | 14.06 | 20.45 |
| 　KernelBlowMiss | 0.397 | 2.7% | 1.50 | 1.50 | 3.68 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.8 / 5.2 | 2.2 / 4.9 | 3% | 0.793 / 3.75 | 11% |
| 相手の体（最初の掃き） | 291.4 / 269.1 | 33.9 / 101.0 | 63% | 5.089 / 22.15 | 62% |
| 掃き直し（2 回目以降） | 9.1 / 35.4 | 4.8 / 22.8 | 14% | 0.438 / 2.33 | 7% |
| 武器どうし | 364.8 / 277.4 | 12.9 / 33.0 | 20% | 1.960 / 7.23 | 20% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 164、Candidates 85617 / 337475、ScanSamples 298 / 1123、ChunksTested 612 / 2365、BridgeCells 0 / 0、FilledRebuildCells 2802 / 31764、BeamRebuildCells 683 / 6197、DistanceRebuildCells 770 / 20394、ChunksCleared 556 / 1954、NearSweepsSelf 2 / 5、NearSweepsOther 34 / 101、NearSweepsRepass 5 / 23、NearSweepsClash 13 / 33、CallsSelf 4 / 5、CallsOther 291 / 269、CallsRepass 9 / 35、CallsClash 365 / 277

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 7.45 s: **63.5**（破片 0、GC0 1）: Weapons 58.2・WeaponClash 35.1・ContactClash 31.7・SweepRun 29.9・RunCut 29.2・SweepSetup 19.7・KernelPrepare 19.0・ContactOther 17.4・KernelPrepareMiss 15.9・KernelBlow 10.1・ContactRepass 3.2・Control 2.8・Snap 2.7・ClashPush 2.0・DriveFighter 1.7・Bepu 1.5・KernelBlowMiss 1.3・ClashAfter 1.2・SnapStiffness 1.1・SnapSplit 1.1・ApplyControl 1.0・MayTouch 0.8・FighterStanding 0.7・RunMass 0.6・SnapFind 0.5・Disconnect 0.4・Perception 0.4・BotRead 0.4・ContactSelf 0.4
- 種 1 の 10.00 s: **58.1**（破片 1、GC0 1）: Weapons 53.4・SweepRun 34.2・RunCut 33.8・ContactOther 21.7・KernelPrepare 18.2・KernelBlow 15.5・KernelPrepareMiss 12.0・Cut 11.2・WeaponClash 9.9・ContactClash 7.0・ContactSelf 6.8・ClashPush 2.6・Control 2.2・Bepu 1.6・ContactRepass 1.6・DriveFighter 1.2・SweepSetup 1.2・ApplyControl 1.1・KernelBlowMiss 1.1・Snap 1.0・SnapFind 0.9・MayTouch 0.8・Perception 0.6・FighterStanding 0.6・FighterSplit 0.5・SetupRelative 0.3・PostStep 0.3
- 種 1 の 9.97 s: **52.6**（破片 0、GC0 0）: Weapons 48.1・SweepRun 39.9・RunCut 39.7・ContactOther 25.2・KernelPrepare 23.1・KernelPrepareMiss 19.2・KernelBlow 16.5・WeaponClash 12.3・ContactClash 9.3・ContactSelf 6.0・KernelBlowMiss 2.9・ClashPush 2.8・Control 2.1・ContactRepass 1.9・Bepu 1.7・DriveFighter 1.3・ApplyControl 1.2・SweepSetup 1.1・Snap 0.9・MayTouch 0.8・SnapFind 0.8・FighterStanding 0.6・Perception 0.3・SetupRelative 0.3・BotRead 0.3・Cut 0.3
- 種 1 の 9.95 s: **50.6**（破片 0、GC0 0）: Weapons 46.3・SweepRun 39.0・RunCut 38.4・KernelPrepare 21.6・ContactOther 20.0・KernelPrepareMiss 17.4・KernelBlow 16.7・WeaponClash 12.2・ContactClash 9.7・ContactSelf 9.6・ContactRepass 2.4・KernelBlowMiss 2.3・ClashPush 2.3・Control 1.8・SweepSetup 1.6・Bepu 1.5・DriveFighter 1.1・ApplyControl 1.0・Snap 0.8・MayTouch 0.6・SnapFind 0.6・FighterSplit 0.6・FighterStanding 0.5・RunMass 0.5・Cut 0.4・Perception 0.3
- 種 1 の 6.85 s: **49.3**（破片 0、GC0 0）: Weapons 43.4・SweepRun 39.2・RunCut 38.9・KernelBlow 21.5・ContactSelf 19.4・KernelPrepare 17.4・ContactOther 15.5・KernelPrepareMiss 13.4・WeaponClash 5.2・ContactClash 4.2・FighterSplit 2.1・Control 2.0・Bepu 1.4・ContactRepass 1.4・DriveFighter 1.3・KernelBlowMiss 1.2・ApplyControl 1.2・ClashPush 0.9・FighterStanding 0.9・MayTouch 0.6・SweepSetup 0.6・Snap 0.4・SnapFind 0.4・Cut 0.3・BotRead 0.3
- 種 1 の 9.98 s: **48.0**（破片 0、GC0 0）: Weapons 44.1・SweepRun 37.1・RunCut 36.9・ContactOther 22.2・KernelPrepare 19.5・KernelBlow 17.2・KernelPrepareMiss 15.8・WeaponClash 9.9・ContactSelf 7.8・ContactClash 7.2・ClashPush 2.5・ContactRepass 2.1・KernelBlowMiss 1.8・Control 1.8・Bepu 1.5・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 1.0・Snap 0.9・SnapFind 0.8・MayTouch 0.7・FighterStanding 0.5・Cut 0.4・SetupRelative 0.3
- 種 1 の 4.30 s: **47.2**（破片 0、GC0 1）: Weapons 41.7・SweepRun 23.1・RunCut 22.9・ContactOther 15.5・KernelPrepare 14.5・Cut 13.8・KernelPrepareMiss 10.5・WeaponClash 9.5・ContactClash 8.4・KernelBlow 8.3・Control 3.2・BotRead 1.7・SweepSetup 1.5・BotPerceive 1.3・ContactRepass 1.3・Bepu 1.2・DriveFighter 1.1・ApplyControl 1.0・KernelBlowMiss 0.9・ClashPush 0.8・FighterStanding 0.7・MayTouch 0.6・Snap 0.5・PostStep 0.5・PostWounds 0.3・Disconnect 0.3・SnapFind 0.3・Perception 0.3
- 種 1 の 9.93 s: **45.3**（破片 0、GC0 1）: Weapons 41.4・SweepRun 33.9・RunCut 33.7・KernelPrepare 19.5・ContactOther 17.7・KernelPrepareMiss 14.1・KernelBlow 14.0・WeaponClash 10.0・ContactSelf 8.0・ContactClash 7.5・ContactRepass 3.6・ClashPush 2.3・SweepSetup 1.8・Control 1.7・KernelBlowMiss 1.6・Bepu 1.6・DriveFighter 1.0・ApplyControl 1.0・Snap 0.7・MayTouch 0.7・SnapFind 0.6・FighterStanding 0.5・Cut 0.4・SetupRelative 0.3
- 種 2 の 7.32 s: **44.8**（破片 0、GC0 1）: Weapons 38.7・SweepRun 33.1・RunCut 32.6・ContactOther 26.0・KernelPrepare 19.4・KernelPrepareMiss 16.7・KernelBlow 13.1・WeaponClash 7.2・ContactClash 5.2・KernelBlowMiss 3.7・ContactRepass 2.6・Control 2.3・Bepu 2.0・ClashPush 1.8・SweepSetup 1.4・Kicks 1.2・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.8・Perception 0.8・FighterStanding 0.7・ContactSelf 0.6・Cut 0.6・Snap 0.6・SnapFind 0.5・RunMass 0.4・BotRead 0.4
- 種 2 の 7.85 s: **44.7**（破片 0、GC0 0）: Weapons 37.4・SweepRun 33.3・RunCut 32.4・ContactOther 24.7・KernelPrepare 20.4・KernelPrepareMiss 14.2・KernelBlow 11.9・WeaponClash 8.3・ContactClash 6.1・Kicks 2.7・Control 2.5・ClashPush 2.0・Bepu 1.7・ContactRepass 1.5・KernelBlowMiss 1.2・DriveFighter 1.1・ApplyControl 1.0・MayTouch 0.9・SweepSetup 0.8・RunMass 0.8・FighterStanding 0.8・Snap 0.7・BotRead 0.6・ContactSelf 0.6・SnapFind 0.6・Perception 0.4・BotPerceive 0.4・Cut 0.4

