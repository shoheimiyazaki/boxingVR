## perf royale（2026-12-01 08:50、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 37.2 s。物理 111・判断 78。
チェックサム（計測あり）: ed24a574b1cc8860 8a58e141b9460277
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.94 | 13.56 | 29.58 | 41.89 | 57.24 | 32.0% | 684 / 6 |
| 飛んでいる破片の数（描画の粒） | 654 | 676 | 1333 | 1514 | 1623 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.639 | 11.0% | 2.35 | 2.35 | 17.37 |
| 　Perception | 0.217 | 1.5% | 0.31 | 0.31 | 1.58 |
| 　BotRead | 0.314 | 2.1% | 0.57 | 0.57 | 15.93 |
| 　BotPerceive | 0.065 | 0.4% | 0.08 | 0.08 | 1.49 |
| 　BotRead2 | 0.042 | 0.3% | 0.12 | 0.12 | 2.44 |
| 　BotChoose | 0.017 | 0.1% | 0.02 | 0.02 | 14.25 |
| 　BotExecute | 0.018 | 0.1% | 0.02 | 0.02 | 1.22 |
| 　DriveFighter | 0.968 | 6.5% | 1.18 | 1.18 | 8.93 |
| 　ApplyControl | 0.929 | 6.2% | 1.13 | 1.13 | 8.90 |
| 　FighterStamina | 0.153 | 1.0% | 0.19 | 0.19 | 1.86 |
| 　FighterStanding | 0.614 | 4.1% | 0.79 | 0.79 | 8.61 |
| 　FighterDown | 0.049 | 0.3% | 0.00 | 0.00 | 3.18 |
| 　ControlTail | 0.083 | 0.6% | 0.16 | 0.16 | 4.02 |
| PreBepu | 0.053 | 0.4% | 0.08 | 0.08 | 0.48 |
| 　Remember | 0.028 | 0.2% | 0.04 | 0.04 | 0.32 |
| Bepu | 1.575 | 10.5% | 1.74 | 1.74 | 15.16 |
| CanvasImpacts | 0.024 | 0.2% | 0.04 | 0.04 | 0.54 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.58 |
| Weapons | 11.064 | 74.0% | 39.44 | 39.44 | 51.42 |
| 　MayTouch | 0.611 | 4.1% | 0.64 | 0.64 | 1.00 |
| 　SweepSetup | 0.555 | 3.7% | 1.42 | 1.42 | 14.65 |
| 　SetupRelative | 0.138 | 0.9% | 0.14 | 0.14 | 1.30 |
| 　SetupFar | 0.102 | 0.7% | 0.19 | 0.19 | 1.92 |
| 　SweepRun | 7.749 | 51.9% | 31.01 | 31.01 | 40.24 |
| 　RunCut | 7.645 | 51.2% | 30.61 | 30.61 | 39.90 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.073 | 0.5% | 0.31 | 0.31 | 1.69 |
| 　Snap | 0.241 | 1.6% | 2.68 | 2.68 | 28.90 |
| 　SnapStiffness | 0.062 | 0.4% | 1.72 | 1.72 | 28.43 |
| 　SnapFind | 0.171 | 1.1% | 0.71 | 0.71 | 1.40 |
| 　SnapSplit | 0.004 | 0.0% | 0.23 | 0.23 | 3.85 |
| 　Bend | 0.036 | 0.2% | 0.19 | 0.19 | 1.10 |
| 　Cut | 0.115 | 0.8% | 1.42 | 1.42 | 14.83 |
| 　Debris | 0.014 | 0.1% | 0.11 | 0.11 | 3.06 |
| 　WeaponClash | 2.936 | 19.7% | 12.65 | 12.65 | 40.99 |
| 　ClashAfter | 0.010 | 0.1% | 0.13 | 0.13 | 3.08 |
| 　ClashPush | 0.930 | 6.2% | 0.87 | 0.87 | 3.09 |
| 　ContactSelf | 1.359 | 9.1% | 4.71 | 4.71 | 37.02 |
| 　ContactOther | 4.956 | 33.2% | 18.52 | 18.52 | 36.64 |
| 　ContactRepass | 0.318 | 2.1% | 0.49 | 0.49 | 2.87 |
| 　ContactClash | 1.840 | 12.3% | 11.46 | 11.46 | 40.32 |
| Disconnect | 0.009 | 0.1% | 0.07 | 0.07 | 0.44 |
| Kicks | 0.329 | 2.2% | 0.47 | 0.47 | 5.68 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.112 | 0.7% | 1.50 | 1.50 | 16.38 |
| After | 0.015 | 0.1% | 0.05 | 0.05 | 0.53 |
| PostStep | 0.100 | 0.7% | 0.28 | 0.28 | 4.60 |
| 　PostDebris | 0.088 | 0.6% | 0.24 | 0.24 | 4.55 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　KernelPrepare | 4.693 | 31.4% | 14.23 | 14.23 | 22.14 |
| 　KernelPose | 0.014 | 0.1% | 0.04 | 0.04 | 0.19 |
| 　KernelBlow | 2.915 | 19.5% | 16.27 | 16.27 | 38.06 |
| 　FinishReplay | 0.008 | 0.1% | 0.05 | 0.05 | 0.40 |
| 　KernelPrepareMiss | 3.814 | 25.5% | 9.74 | 9.74 | 15.15 |
| 　KernelBlowMiss | 0.531 | 3.6% | 1.51 | 1.51 | 9.95 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.5 | 4.0 / 3.0 | 3% | 1.359 / 4.71 | 13% |
| 相手の体（最初の掃き） | 271.0 / 232.6 | 33.8 / 62.8 | 66% | 4.956 / 18.52 | 53% |
| 掃き直し（2 回目以降） | 9.2 / 14.5 | 3.9 / 4.9 | 5% | 0.318 / 0.49 | 1% |
| 武器どうし | 304.5 / 210.0 | 11.0 / 24.9 | 26% | 1.840 / 11.46 | 33% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 55 / 99、Candidates 64752 / 185003、ScanSamples 536 / 902、ChunksTested 884 / 1863、BridgeCells 0 / 0、FilledRebuildCells 2896 / 19435、BeamRebuildCells 906 / 19962、DistanceRebuildCells 1001 / 10094、ChunksCleared 970 / 1521、NearSweepsSelf 4 / 3、NearSweepsOther 34 / 63、NearSweepsRepass 4 / 5、NearSweepsClash 11 / 25、CallsSelf 4 / 4、CallsOther 271 / 233、CallsRepass 9 / 15、CallsClash 304 / 210

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.58 s: **57.2**（破片 0、GC0 0）: Weapons 51.4・SweepRun 40.2・RunCut 39.9・KernelBlow 38.1・ContactSelf 37.0・WeaponClash 11.7・ContactClash 11.2・KernelBlowMiss 9.9・Snap 7.3・SnapStiffness 7.0・Control 3.6・DriveFighter 2.1・ApplyControl 2.0・Bepu 1.8・KernelPrepare 1.8・FighterStanding 1.3・KernelPrepareMiss 1.1・BotRead 1.1・MayTouch 0.5・Cut 0.4・ClashPush 0.4・Bend 0.4・FighterStamina 0.4・SnapFind 0.3
- 種 1 の 6.95 s: **52.0**（破片 1、GC0 0）: Weapons 29.6・SweepRun 25.5・RunCut 25.2・ContactOther 18.7・FighterSplit 16.4・KernelBlow 14.3・KernelPrepare 10.8・KernelPrepareMiss 8.6・WeaponClash 6.9・ContactClash 6.1・Control 2.8・Bepu 2.3・DriveFighter 1.7・ContactSelf 1.5・KernelBlowMiss 1.3・ApplyControl 1.2・Snap 1.0・FighterStanding 0.9・ContactRepass 0.9・SnapFind 0.9・MayTouch 0.7・SweepSetup 0.6・ClashPush 0.6・BotRead 0.4・ControlTail 0.4・Kicks 0.4・PostStep 0.4・PostDebris 0.3
- 種 1 の 0.67 s: **51.7**（破片 0、GC0 1）: Weapons 43.4・WeaponClash 41.0・ContactClash 40.3・Snap 28.9・SnapStiffness 28.4・SweepRun 11.3・RunCut 11.2・KernelBlow 9.9・Control 4.1・Bepu 3.8・DriveFighter 3.6・ApplyControl 3.5・FighterStanding 2.6・KernelPrepare 1.3・KernelBlowMiss 0.7・KernelPrepareMiss 0.5・SnapFind 0.5・MayTouch 0.4・FighterStamina 0.4・ClashPush 0.4・Perception 0.4
- 種 1 の 4.42 s: **47.4**（破片 0、GC0 0）: Weapons 43.0・SweepRun 36.0・RunCut 35.6・ContactOther 30.0・KernelPrepare 19.7・KernelBlow 15.8・KernelPrepareMiss 14.5・WeaponClash 8.8・ContactClash 7.7・Control 1.9・Bepu 1.6・KernelBlowMiss 1.4・SweepSetup 1.3・ContactRepass 1.2・Snap 1.1・DriveFighter 1.0・ApplyControl 1.0・Cut 0.9・ClashPush 0.9・SnapFind 0.8・FighterStanding 0.8・MayTouch 0.7・Bend 0.4・BotRead 0.4
- 種 1 の 4.52 s: **47.4**（破片 0、GC0 0）: Weapons 43.4・SweepRun 37.7・RunCut 37.5・ContactOther 21.7・KernelPrepare 20.9・WeaponClash 19.8・ContactClash 18.6・KernelBlow 16.4・KernelPrepareMiss 13.6・Control 1.7・Bepu 1.7・SweepSetup 1.3・Snap 1.1・KernelBlowMiss 1.0・ClashPush 0.9・SnapFind 0.9・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・MayTouch 0.6・BotRead 0.4・PostStep 0.3・PostDebris 0.3
- 種 1 の 4.53 s: **46.9**（破片 0、GC0 0）: Weapons 42.5・SweepRun 36.8・RunCut 36.6・KernelPrepare 20.7・ContactOther 20.6・WeaponClash 19.7・ContactClash 18.3・KernelBlow 15.8・KernelPrepareMiss 13.9・Control 1.9・Bepu 1.8・ClashPush 1.1・KernelBlowMiss 1.1・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・Snap 0.9・SnapFind 0.7・MayTouch 0.6・FighterStanding 0.6・BotRead 0.5・PostStep 0.4・PostDebris 0.3・SetupFar 0.3
- 種 1 の 4.47 s: **46.7**（破片 0、GC0 0）: Weapons 42.4・SweepRun 32.9・RunCut 32.7・ContactOther 22.0・KernelPrepare 19.9・WeaponClash 17.5・ContactClash 15.9・KernelPrepareMiss 14.0・KernelBlow 12.6・Snap 3.6・SweepSetup 1.9・Control 1.7・Bepu 1.6・SnapSplit 1.6・SnapStiffness 1.3・KernelBlowMiss 1.1・ContactRepass 1.0・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.8・MayTouch 0.7・SnapFind 0.6・FighterStanding 0.6・ClashAfter 0.5・BotRead 0.4・PostStep 0.4・PostDebris 0.3
- 種 1 の 4.48 s: **46.7**（破片 0、GC0 0）: Weapons 42.5・SweepRun 36.7・RunCut 35.4・ContactOther 23.5・KernelPrepare 20.7・WeaponClash 16.3・ContactClash 15.0・KernelBlow 14.6・KernelPrepareMiss 14.2・Control 1.8・Bepu 1.6・SweepSetup 1.3・RunMass 1.3・KernelBlowMiss 1.2・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.9・Snap 0.8・ContactRepass 0.7・MayTouch 0.6・FighterStanding 0.6・SnapFind 0.6・BotRead 0.4・Cut 0.4・PostStep 0.3
- 種 1 の 8.50 s: **46.3**（破片 2、GC0 0）: Weapons 41.7・ContactOther 36.6・SweepRun 36.1・RunCut 35.1・KernelBlow 26.4・KernelPrepare 8.6・KernelPrepareMiss 5.3・WeaponClash 2.3・Control 1.9・Bepu 1.8・KernelBlowMiss 1.4・Snap 1.2・ClashPush 1.2・ContactClash 1.0・DriveFighter 1.0・ApplyControl 0.9・RunMass 0.9・SnapFind 0.8・FighterSplit 0.7・MayTouch 0.7・SweepSetup 0.7・ContactRepass 0.6・FighterStanding 0.6・BotRead 0.5・Cut 0.5・SnapStiffness 0.4
- 種 1 の 4.45 s: **46.1**（破片 0、GC0 1）: Weapons 41.3・SweepRun 34.6・RunCut 34.4・ContactOther 26.2・KernelPrepare 21.1・KernelPrepareMiss 15.2・KernelBlow 13.1・WeaponClash 11.0・ContactClash 9.9・Control 1.8・SweepSetup 1.7・ContactRepass 1.7・Bepu 1.6・Snap 1.2・KernelBlowMiss 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・SnapFind 0.8・MayTouch 0.7・FighterStanding 0.6・After 0.5・BotRead 0.4・PostStep 0.3・SnapStiffness 0.3

