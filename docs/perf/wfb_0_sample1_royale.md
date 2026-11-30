## perf royale（2026-12-01 01:00、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 38.7 s。物理 110・判断 78。
チェックサム（計測あり）: 477865477a11e2b1 21689a902aa984ea
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 15.55 | 13.41 | 30.62 | 37.68 | 71.59 | 36.7% | 594 / 0 |
| 飛んでいる破片の数（描画の粒） | 911 | 839 | 1819 | 1885 | 1973 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.587 | 10.2% | 3.16 | 3.16 | 16.13 |
| 　Perception | 0.250 | 1.6% | 0.27 | 0.27 | 1.33 |
| 　BotRead | 0.296 | 1.9% | 1.42 | 1.42 | 14.63 |
| 　BotPerceive | 0.068 | 0.4% | 0.26 | 0.26 | 1.96 |
| 　BotRead2 | 0.040 | 0.3% | 0.20 | 0.20 | 2.50 |
| 　BotChoose | 0.018 | 0.1% | 0.02 | 0.02 | 12.85 |
| 　BotExecute | 0.014 | 0.1% | 0.05 | 0.05 | 1.25 |
| 　DriveFighter | 0.925 | 5.9% | 1.11 | 1.11 | 12.72 |
| 　ApplyControl | 0.894 | 5.7% | 1.05 | 1.05 | 12.69 |
| 　FighterStamina | 0.159 | 1.0% | 0.21 | 0.21 | 0.68 |
| 　FighterStanding | 0.519 | 3.3% | 0.66 | 0.66 | 2.13 |
| 　FighterDown | 0.099 | 0.6% | 0.03 | 0.03 | 11.94 |
| 　ControlTail | 0.057 | 0.4% | 0.22 | 0.22 | 4.17 |
| PreBepu | 0.050 | 0.3% | 0.06 | 0.06 | 0.45 |
| 　Remember | 0.024 | 0.2% | 0.04 | 0.04 | 0.29 |
| Bepu | 1.583 | 10.2% | 1.62 | 1.62 | 13.81 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 0.59 |
| FistHits | 0.012 | 0.1% | 0.01 | 0.01 | 0.56 |
| Weapons | 11.907 | 76.6% | 36.26 | 36.26 | 63.72 |
| 　MayTouch | 0.556 | 3.6% | 0.73 | 0.73 | 1.04 |
| 　SweepSetup | 0.447 | 2.9% | 0.75 | 0.75 | 6.53 |
| 　SetupRelative | 0.118 | 0.8% | 0.15 | 0.15 | 0.42 |
| 　SetupFar | 0.082 | 0.5% | 0.14 | 0.14 | 0.25 |
| 　SweepRun | 8.948 | 57.5% | 30.06 | 30.06 | 43.05 |
| 　RunCut | 8.813 | 56.7% | 29.66 | 29.66 | 42.33 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.107 | 0.7% | 0.33 | 0.33 | 1.72 |
| 　Snap | 0.250 | 1.6% | 0.62 | 0.62 | 20.36 |
| 　SnapStiffness | 0.051 | 0.3% | 0.12 | 0.12 | 20.24 |
| 　SnapFind | 0.193 | 1.2% | 0.47 | 0.47 | 1.01 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.20 |
| 　Bend | 0.024 | 0.2% | 0.10 | 0.10 | 0.93 |
| 　Cut | 0.098 | 0.6% | 2.20 | 2.20 | 34.55 |
| 　Debris | 0.018 | 0.1% | 0.08 | 0.08 | 4.98 |
| 　WeaponClash | 2.487 | 16.0% | 7.67 | 7.67 | 23.80 |
| 　ClashAfter | 0.007 | 0.0% | 0.03 | 0.03 | 5.00 |
| 　ClashPush | 0.601 | 3.9% | 0.75 | 0.75 | 3.17 |
| 　ContactSelf | 3.902 | 25.1% | 8.00 | 8.00 | 29.06 |
| 　ContactOther | 3.828 | 24.6% | 15.80 | 15.80 | 26.67 |
| 　ContactRepass | 0.268 | 1.7% | 0.83 | 0.83 | 3.64 |
| 　ContactClash | 1.742 | 11.2% | 6.73 | 6.73 | 23.40 |
| Disconnect | 0.008 | 0.1% | 0.02 | 0.02 | 0.51 |
| Kicks | 0.085 | 0.5% | 0.57 | 0.57 | 3.17 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.35 |
| FighterSplit | 0.152 | 1.0% | 0.98 | 0.98 | 12.38 |
| After | 0.018 | 0.1% | 0.03 | 0.03 | 0.36 |
| PostStep | 0.110 | 0.7% | 0.18 | 0.18 | 0.62 |
| 　PostDebris | 0.098 | 0.6% | 0.14 | 0.14 | 0.60 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　PostRound | 0.007 | 0.0% | 0.03 | 0.03 | 0.41 |
| 　KernelPrepare | 5.563 | 35.8% | 16.38 | 16.38 | 22.77 |
| 　KernelPose | 0.009 | 0.1% | 0.10 | 0.10 | 2.01 |
| 　KernelBlow | 3.218 | 20.7% | 13.12 | 13.12 | 30.13 |
| 　FinishReplay | 0.009 | 0.1% | 0.04 | 0.04 | 0.28 |
| 　KernelPrepareMiss | 4.591 | 29.5% | 11.67 | 11.67 | 19.17 |
| 　KernelBlowMiss | 0.400 | 2.6% | 0.84 | 0.84 | 2.23 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 17.2 / 16.9 | 15.4 / 18.5 | 20% | 3.902 / 8.00 | 26% |
| 相手の体（最初の掃き） | 215.1 / 216.8 | 22.1 / 51.0 | 55% | 3.828 / 15.80 | 50% |
| 掃き直し（2 回目以降） | 12.7 / 25.7 | 2.9 / 7.0 | 8% | 0.268 / 0.83 | 3% |
| 武器どうし | 191.0 / 179.0 | 6.9 / 17.0 | 18% | 1.742 / 6.73 | 21% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 48 / 103、Candidates 98000 / 283405、ScanSamples 234 / 482、ChunksTested 685 / 1371、BridgeCells 0 / 0、FilledRebuildCells 1404 / 1266、BeamRebuildCells 491 / 215、DistanceRebuildCells 581 / 1748、ChunksCleared 836 / 933、NearSweepsSelf 15 / 18、NearSweepsOther 22 / 51、NearSweepsRepass 3 / 7、NearSweepsClash 7 / 17、CallsSelf 17 / 17、CallsOther 215 / 217、CallsRepass 13 / 26、CallsClash 191 / 179

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.40 s: **71.6**（破片 1、GC0 1）: Weapons 63.7・Cut 34.6・SweepRun 24.2・RunCut 24.1・ContactOther 17.6・KernelPrepare 16.6・KernelPrepareMiss 12.0・WeaponClash 9.0・ContactClash 7.8・KernelBlow 7.4・Control 4.6・DriveFighter 2.3・Bepu 2.2・BotRead 1.8・ApplyControl 1.7・BotPerceive 1.2・FighterStanding 1.1・SweepSetup 1.1・KernelBlowMiss 0.9・ContactRepass 0.9・ClashPush 0.9・Snap 0.7・MayTouch 0.6・PostStep 0.5・SnapFind 0.5・Perception 0.3・PostWounds 0.3
- 種 1 の 5.82 s: **54.9**（破片 1、GC0 1）: Weapons 48.4・SweepRun 43.1・RunCut 41.6・KernelBlow 30.1・ContactSelf 26.1・ContactOther 12.7・KernelPrepare 11.4・WeaponClash 6.6・KernelPrepareMiss 6.4・ContactClash 5.8・Control 3.1・Bepu 1.5・RunMass 1.3・DriveFighter 1.3・ApplyControl 1.2・Snap 1.0・FighterSplit 0.8・MayTouch 0.8・FighterStanding 0.8・Kicks 0.8・SnapFind 0.7・BotRead 0.7・Cut 0.7・ClashPush 0.6・KernelBlowMiss 0.6・SweepSetup 0.6・ControlTail 0.5・Perception 0.3
- 種 1 の 5.78 s: **53.6**（破片 1、GC0 1）: Weapons 47.6・SweepRun 43.0・RunCut 42.3・KernelBlow 29.4・ContactSelf 25.6・KernelPrepare 12.8・ContactOther 11.2・KernelPrepareMiss 8.3・WeaponClash 7.4・ContactClash 6.6・Control 3.0・DriveFighter 1.5・ApplyControl 1.5・Bepu 1.4・ContactRepass 1.1・MayTouch 0.7・FighterSplit 0.7・KernelBlowMiss 0.7・FighterStanding 0.7・Snap 0.7・ClashPush 0.7・BotRead 0.6・SweepSetup 0.6・FighterStamina 0.6・RunMass 0.6・SnapFind 0.5・ControlTail 0.5・Kicks 0.5・Cut 0.4
- 種 1 の 6.68 s: **47.9**（破片 1、GC0 0）: Weapons 30.3・SweepRun 27.4・RunCut 27.1・KernelPrepare 18.4・Control 14.5・KernelPrepareMiss 14.3・BotRead 12.8・ContactOther 11.8・WeaponClash 8.8・KernelBlow 8.6・ContactClash 8.0・ContactSelf 7.8・Bepu 1.3・Kicks 1.2・KernelBlowMiss 1.2・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.6・ClashPush 0.6・SweepSetup 0.5・Snap 0.4・ControlTail 0.4・FighterSplit 0.3・SnapFind 0.3
- 種 1 の 5.80 s: **44.5**（破片 1、GC0 0）: Weapons 39.0・SweepRun 34.9・RunCut 34.2・KernelBlow 22.4・ContactSelf 19.6・KernelPrepare 11.7・ContactOther 11.4・KernelPrepareMiss 8.6・WeaponClash 5.6・ContactClash 4.9・Control 2.8・Bepu 1.4・DriveFighter 1.1・ApplyControl 1.1・Snap 0.7・FighterStanding 0.7・MayTouch 0.7・KernelBlowMiss 0.7・BotRead 0.6・RunMass 0.6・SnapFind 0.6・ClashPush 0.6・FighterSplit 0.6・SweepSetup 0.5・ControlTail 0.5・Kicks 0.5・ContactRepass 0.4・Cut 0.3
- 種 1 の 5.83 s: **43.8**（破片 1、GC0 0）: Weapons 38.2・SweepRun 32.8・RunCut 32.0・KernelBlow 20.9・ContactOther 14.7・ContactSelf 13.2・KernelPrepare 11.0・WeaponClash 7.5・ContactClash 6.7・KernelPrepareMiss 4.1・Control 2.9・Bepu 1.4・DriveFighter 1.1・Snap 1.1・ApplyControl 1.1・MayTouch 0.9・SnapFind 0.8・FighterStanding 0.7・BotRead 0.7・RunMass 0.7・ClashPush 0.6・SweepSetup 0.6・Kicks 0.5・ControlTail 0.4・FighterSplit 0.4・Cut 0.4・KernelBlowMiss 0.3・Perception 0.3
- 種 1 の 6.58 s: **42.9**（破片 1、GC0 1）: Weapons 34.4・SweepRun 32.5・RunCut 32.3・KernelPrepare 19.0・ContactOther 16.2・KernelBlow 13.3・KernelPrepareMiss 12.1・WeaponClash 8.8・ContactClash 7.8・ContactSelf 7.6・Control 4.1・Kicks 2.9・BotRead 2.2・BotPerceive 1.6・Bepu 1.3・DriveFighter 1.0・ApplyControl 0.9・KernelBlowMiss 0.9・ClashPush 0.8・MayTouch 0.7・FighterStanding 0.6・SweepSetup 0.4・Snap 0.4・ControlTail 0.4・Perception 0.3
- 種 2 の 7.03 s: **42.6**（破片 1、GC0 0）: Weapons 38.6・SweepRun 33.0・RunCut 32.7・ContactOther 24.9・KernelPrepare 22.8・KernelPrepareMiss 18.4・KernelBlow 9.8・WeaponClash 8.7・ContactClash 7.1・ContactRepass 2.7・Bepu 1.8・ClashPush 1.5・Control 1.4・KernelBlowMiss 1.2・DriveFighter 0.9・Snap 0.9・ApplyControl 0.8・SweepSetup 0.8・SnapFind 0.8・MayTouch 0.7・FighterStanding 0.6・FighterSplit 0.4・ContactSelf 0.3
- 種 1 の 4.25 s: **41.5**（破片 0、GC0 0）: Weapons 37.4・SweepRun 31.8・RunCut 31.7・KernelPrepare 18.7・WeaponClash 18.3・ContactOther 17.3・ContactClash 17.1・KernelBlow 12.9・KernelPrepareMiss 11.0・Control 1.9・Bepu 1.4・Snap 1.4・SweepSetup 1.3・DriveFighter 1.0・ApplyControl 1.0・SnapFind 0.8・ClashPush 0.8・KernelBlowMiss 0.7・FighterStanding 0.7・MayTouch 0.5・SnapStiffness 0.5・BotRead 0.5・Disconnect 0.4
- 種 1 の 6.60 s: **41.3**（破片 1、GC0 0）: Weapons 35.9・SweepRun 31.5・RunCut 31.3・KernelPrepare 19.8・ContactOther 16.7・KernelPrepareMiss 13.8・KernelBlow 11.5・WeaponClash 9.0・ContactSelf 8.4・ContactClash 8.1・Control 2.4・SweepSetup 2.0・Bepu 1.3・Kicks 1.3・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.9・BotRead 0.8・MayTouch 0.7・ClashPush 0.7・FighterStanding 0.6・Snap 0.4・ControlTail 0.4

