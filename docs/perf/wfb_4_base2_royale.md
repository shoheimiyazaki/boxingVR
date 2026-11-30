## perf royale（2026-12-01 07:53、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 37.1 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.92 | 13.55 | 29.81 | 43.61 | 56.27 | 33.2% | 680 / 5 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.611 | 10.8% | 2.67 | 2.67 | 15.88 |
| 　Perception | 0.221 | 1.5% | 0.28 | 0.28 | 1.07 |
| 　BotRead | 0.315 | 2.1% | 0.58 | 0.58 | 14.61 |
| 　BotPerceive | 0.067 | 0.4% | 0.08 | 0.08 | 2.02 |
| 　BotRead2 | 0.043 | 0.3% | 0.14 | 0.14 | 2.51 |
| 　BotChoose | 0.016 | 0.1% | 0.02 | 0.02 | 12.89 |
| 　BotExecute | 0.014 | 0.1% | 0.03 | 0.03 | 1.30 |
| 　DriveFighter | 0.938 | 6.3% | 1.52 | 1.52 | 8.66 |
| 　ApplyControl | 0.899 | 6.0% | 1.46 | 1.46 | 8.62 |
| 　FighterStamina | 0.152 | 1.0% | 0.20 | 0.20 | 1.92 |
| 　FighterStanding | 0.584 | 3.9% | 1.11 | 1.11 | 8.31 |
| 　FighterDown | 0.052 | 0.3% | 0.00 | 0.00 | 3.30 |
| 　ControlTail | 0.081 | 0.5% | 0.14 | 0.14 | 4.09 |
| PreBepu | 0.052 | 0.4% | 0.08 | 0.08 | 0.42 |
| 　Remember | 0.027 | 0.2% | 0.04 | 0.04 | 0.29 |
| Bepu | 1.544 | 10.3% | 1.95 | 1.95 | 15.97 |
| CanvasImpacts | 0.025 | 0.2% | 0.05 | 0.05 | 0.49 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.59 |
| Weapons | 11.093 | 74.3% | 39.63 | 39.63 | 45.63 |
| 　MayTouch | 0.612 | 4.1% | 0.66 | 0.66 | 1.10 |
| 　SweepSetup | 0.561 | 3.8% | 1.19 | 1.19 | 12.08 |
| 　SetupRelative | 0.141 | 0.9% | 0.20 | 0.20 | 0.45 |
| 　SetupFar | 0.108 | 0.7% | 0.26 | 0.26 | 0.62 |
| 　SweepRun | 7.764 | 52.0% | 32.60 | 32.60 | 38.43 |
| 　RunCut | 7.658 | 51.3% | 32.17 | 32.17 | 38.18 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.076 | 0.5% | 0.32 | 0.32 | 1.73 |
| 　Snap | 0.242 | 1.6% | 1.20 | 1.20 | 16.02 |
| 　SnapStiffness | 0.057 | 0.4% | 0.28 | 0.28 | 15.51 |
| 　SnapFind | 0.176 | 1.2% | 0.81 | 0.81 | 1.40 |
| 　SnapSplit | 0.004 | 0.0% | 0.07 | 0.07 | 4.45 |
| 　Bend | 0.038 | 0.3% | 0.28 | 0.28 | 1.06 |
| 　Cut | 0.117 | 0.8% | 1.53 | 1.53 | 15.10 |
| 　Debris | 0.014 | 0.1% | 0.12 | 0.12 | 2.98 |
| 　WeaponClash | 2.916 | 19.5% | 10.73 | 10.73 | 24.11 |
| 　ClashAfter | 0.009 | 0.1% | 0.08 | 0.08 | 3.00 |
| 　ClashPush | 0.940 | 6.3% | 0.94 | 0.94 | 3.73 |
| 　ContactSelf | 1.337 | 9.0% | 1.84 | 1.84 | 30.27 |
| 　ContactOther | 5.032 | 33.7% | 23.14 | 23.14 | 38.04 |
| 　ContactRepass | 0.323 | 2.2% | 0.72 | 0.72 | 3.22 |
| 　ContactClash | 1.807 | 12.1% | 9.50 | 9.50 | 21.07 |
| Disconnect | 0.009 | 0.1% | 0.12 | 0.12 | 0.59 |
| Kicks | 0.329 | 2.2% | 0.44 | 0.44 | 5.67 |
| Elbows | 0.003 | 0.0% | 0.01 | 0.01 | 0.30 |
| FighterSplit | 0.121 | 0.8% | 1.58 | 1.58 | 16.48 |
| After | 0.015 | 0.1% | 0.06 | 0.06 | 0.53 |
| PostStep | 0.100 | 0.7% | 0.33 | 0.33 | 4.59 |
| 　PostDebris | 0.089 | 0.6% | 0.28 | 0.28 | 4.54 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.25 |
| 　KernelPrepare | 4.711 | 31.6% | 16.46 | 16.46 | 22.37 |
| 　KernelPose | 0.013 | 0.1% | 0.04 | 0.04 | 0.09 |
| 　KernelBlow | 2.910 | 19.5% | 15.59 | 15.59 | 33.20 |
| 　FinishReplay | 0.008 | 0.1% | 0.05 | 0.05 | 0.36 |
| 　KernelPrepareMiss | 3.825 | 25.6% | 11.18 | 11.18 | 15.14 |
| 　KernelBlowMiss | 0.503 | 3.4% | 1.08 | 1.08 | 6.90 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.4 | 4.0 / 2.6 | 2% | 1.337 / 1.84 | 5% |
| 相手の体（最初の掃き） | 271.0 / 236.2 | 33.8 / 72.5 | 68% | 5.032 / 23.14 | 66% |
| 掃き直し（2 回目以降） | 9.2 / 18.5 | 3.9 / 6.8 | 6% | 0.323 / 0.72 | 2% |
| 武器どうし | 304.5 / 211.5 | 11.0 / 25.5 | 24% | 1.807 / 9.50 | 27% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 111、Candidates 64752 / 211210、ScanSamples 536 / 873、ChunksTested 884 / 1920、BridgeCells 0 / 0、FilledRebuildCells 2896 / 10098、BeamRebuildCells 906 / 1047、DistanceRebuildCells 1001 / 2066、ChunksCleared 970 / 1381、NearSweepsSelf 4 / 3、NearSweepsOther 34 / 72、NearSweepsRepass 4 / 7、NearSweepsClash 11 / 25、CallsSelf 4 / 4、CallsOther 271 / 236、CallsRepass 9 / 18、CallsClash 304 / 212

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.95 s: **56.3**（破片 1、GC0 0）: Weapons 33.8・SweepRun 28.4・RunCut 28.0・ContactOther 21.2・FighterSplit 16.5・KernelBlow 16.2・KernelPrepare 11.7・KernelPrepareMiss 9.2・WeaponClash 8.0・ContactClash 7.1・Control 2.9・Bepu 2.2・DriveFighter 1.7・ContactSelf 1.5・KernelBlowMiss 1.4・ApplyControl 1.2・Snap 1.2・ContactRepass 1.1・SnapFind 1.0・SweepSetup 1.0・FighterStanding 0.9・MayTouch 0.8・ClashPush 0.7・BotRead 0.5・Kicks 0.4・PostStep 0.3・ControlTail 0.3・PostDebris 0.3
- 種 1 の 4.42 s: **50.8**（破片 0、GC0 1）: Weapons 45.6・SweepRun 37.8・RunCut 37.4・ContactOther 31.7・KernelPrepare 20.3・KernelBlow 16.9・KernelPrepareMiss 14.9・WeaponClash 9.1・ContactClash 7.9・Control 2.3・SweepSetup 1.8・Bepu 1.7・ContactRepass 1.6・KernelBlowMiss 1.5・DriveFighter 1.3・ApplyControl 1.3・Snap 1.1・Cut 1.0・ClashPush 0.9・FighterStanding 0.9・SnapFind 0.8・MayTouch 0.7・BotRead 0.5・Bend 0.4・PostStep 0.4・SetupFar 0.3・PostDebris 0.3・FighterSplit 0.3
- 種 1 の 4.52 s: **49.2**（破片 0、GC0 0）: Weapons 44.5・SweepRun 38.4・RunCut 38.2・ContactOther 22.4・KernelPrepare 21.1・WeaponClash 20.0・ContactClash 18.6・KernelBlow 16.9・KernelPrepareMiss 13.8・Control 2.1・Bepu 1.7・SweepSetup 1.4・DriveFighter 1.2・ApplyControl 1.2・Snap 1.1・ClashPush 1.1・KernelBlowMiss 1.0・SnapFind 1.0・FighterStanding 0.8・MayTouch 0.6・PostStep 0.5・BotRead 0.4・PostDebris 0.4・SetupFar 0.3
- 種 1 の 4.57 s: **48.6**（破片 0、GC0 0）: Weapons 43.4・SweepRun 36.8・RunCut 36.6・KernelPrepare 22.0・ContactOther 20.6・WeaponClash 20.2・ContactClash 18.5・KernelBlow 14.4・KernelPrepareMiss 14.1・Control 2.6・Bepu 1.9・DriveFighter 1.5・ApplyControl 1.5・ClashPush 1.3・KernelBlowMiss 1.2・SweepSetup 1.1・Snap 1.0・FighterStanding 1.0・SnapFind 0.8・MayTouch 0.8・BotRead 0.5・Perception 0.4・SetupFar 0.4・PostStep 0.4・PostDebris 0.3
- 種 1 の 4.47 s: **48.0**（破片 0、GC0 1）: Weapons 43.2・SweepRun 32.8・RunCut 32.6・ContactOther 22.7・KernelPrepare 19.8・WeaponClash 17.6・ContactClash 16.0・KernelPrepareMiss 14.0・KernelBlow 12.7・Snap 3.8・SweepSetup 2.6・Control 2.2・SnapSplit 1.8・Bepu 1.6・SnapStiffness 1.3・DriveFighter 1.3・ApplyControl 1.2・KernelBlowMiss 1.0・ContactRepass 1.0・ClashPush 0.9・FighterStanding 0.8・MayTouch 0.6・SnapFind 0.6・BotRead 0.5・ClashAfter 0.4・PostStep 0.3・SetupFar 0.3
- 種 1 の 8.50 s: **48.0**（破片 2、GC0 0）: Weapons 43.1・ContactOther 38.0・SweepRun 36.9・RunCut 35.9・KernelBlow 27.3・KernelPrepare 8.5・KernelPrepareMiss 5.2・WeaponClash 2.3・Control 1.9・Bepu 1.7・Snap 1.7・KernelBlowMiss 1.4・ClashPush 1.2・SnapFind 1.0・DriveFighter 1.0・ContactClash 1.0・ApplyControl 0.9・RunMass 0.9・FighterSplit 0.8・MayTouch 0.7・SweepSetup 0.7・ContactRepass 0.6・FighterStanding 0.6・SnapStiffness 0.6・BotRead 0.6・Cut 0.5・Bend 0.4
- 種 1 の 4.48 s: **47.7**（破片 0、GC0 0）: Weapons 43.0・SweepRun 37.1・RunCut 35.5・ContactOther 23.7・KernelPrepare 20.8・WeaponClash 16.6・ContactClash 15.3・KernelBlow 14.6・KernelPrepareMiss 14.3・Control 2.2・Bepu 1.8・RunMass 1.5・SweepSetup 1.4・DriveFighter 1.2・ApplyControl 1.2・KernelBlowMiss 1.2・ClashPush 1.0・FighterStanding 0.8・Snap 0.8・ContactRepass 0.7・SnapFind 0.6・MayTouch 0.6・Cut 0.5・BotRead 0.4・PostStep 0.3・SetupFar 0.3
- 種 1 の 4.25 s: **47.7**（破片 0、GC0 1）: Weapons 42.7・SweepRun 23.8・RunCut 23.7・ContactOther 19.1・KernelPrepare 15.1・Cut 13.1・KernelPrepareMiss 11.0・WeaponClash 8.5・KernelBlow 8.4・ContactClash 7.3・Control 2.2・SweepSetup 1.6・Bepu 1.5・KernelBlowMiss 1.4・DriveFighter 1.3・ApplyControl 1.2・ClashPush 0.9・FighterStanding 0.8・Snap 0.8・MayTouch 0.6・PostStep 0.5・SnapFind 0.5・ContactRepass 0.5・BotRead 0.5・Bend 0.4・Disconnect 0.4・SnapStiffness 0.3・Perception 0.3・PostWounds 0.3
- 種 1 の 6.72 s: **47.6**（破片 0、GC0 0）: Weapons 40.0・SweepRun 35.4・RunCut 34.6・ContactOther 25.3・KernelPrepare 17.3・KernelBlow 17.2・KernelPrepareMiss 11.7・WeaponClash 10.0・ContactClash 8.8・Control 2.5・Kicks 2.0・ContactSelf 2.0・Bepu 1.9・Snap 1.7・SnapFind 1.4・KernelBlowMiss 1.0・DriveFighter 1.0・ApplyControl 0.9・ClashPush 0.9・SweepSetup 0.8・MayTouch 0.8・BotRead 0.7・FighterSplit 0.7・RunMass 0.7・FighterStanding 0.6・ContactRepass 0.6・Cut 0.4・ControlTail 0.4・PostStep 0.4・PostDebris 0.3
- 種 1 の 6.60 s: **47.4**（破片 0、GC0 1）: Weapons 33.1・SweepRun 30.8・RunCut 30.0・ContactOther 22.1・KernelBlow 16.8・KernelPrepare 13.1・KernelPrepareMiss 8.5・WeaponClash 7.5・ContactClash 6.5・FighterSplit 6.3・Kicks 3.4・Control 2.7・ContactSelf 1.6・Bepu 1.4・Snap 1.2・SnapFind 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・ControlTail 0.8・MayTouch 0.7・RunMass 0.7・SweepSetup 0.6・FighterStanding 0.6・KernelBlowMiss 0.5・BotRead 0.5・Cut 0.5・Bend 0.4・PostStep 0.3・PostDebris 0.3

