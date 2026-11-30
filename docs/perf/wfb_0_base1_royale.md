## perf royale（2026-12-01 00:56、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 41.7 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.77 | 16.37 | 29.29 | 36.19 | 89.07 | 48.6% | 777 / 0 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.526 | 9.1% | 2.61 | 2.61 | 12.65 |
| 　Perception | 0.230 | 1.4% | 0.26 | 0.26 | 0.84 |
| 　BotRead | 0.307 | 1.8% | 1.00 | 1.00 | 11.44 |
| 　BotPerceive | 0.075 | 0.4% | 0.15 | 0.15 | 1.91 |
| 　BotRead2 | 0.044 | 0.3% | 0.13 | 0.13 | 2.54 |
| 　BotChoose | 0.017 | 0.1% | 0.02 | 0.02 | 7.58 |
| 　BotExecute | 0.013 | 0.1% | 0.02 | 0.02 | 1.27 |
| 　DriveFighter | 0.870 | 5.2% | 0.95 | 0.95 | 4.73 |
| 　ApplyControl | 0.839 | 5.0% | 0.90 | 0.90 | 4.69 |
| 　FighterStamina | 0.143 | 0.9% | 0.18 | 0.18 | 0.52 |
| 　FighterStanding | 0.521 | 3.1% | 0.59 | 0.59 | 2.10 |
| 　FighterDown | 0.069 | 0.4% | 0.02 | 0.02 | 3.34 |
| 　ControlTail | 0.065 | 0.4% | 0.29 | 0.29 | 3.96 |
| PreBepu | 0.047 | 0.3% | 0.05 | 0.05 | 0.37 |
| 　Remember | 0.022 | 0.1% | 0.02 | 0.02 | 0.25 |
| Bepu | 1.609 | 9.6% | 1.57 | 1.57 | 13.45 |
| CanvasImpacts | 0.027 | 0.2% | 0.04 | 0.04 | 0.51 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.54 |
| Weapons | 13.133 | 78.3% | 44.80 | 44.80 | 83.17 |
| 　MayTouch | 0.568 | 3.4% | 0.71 | 0.71 | 0.92 |
| 　SweepSetup | 0.545 | 3.2% | 0.64 | 0.64 | 5.94 |
| 　SetupRelative | 0.150 | 0.9% | 0.16 | 0.16 | 0.46 |
| 　SetupFar | 0.102 | 0.6% | 0.14 | 0.14 | 0.43 |
| 　SweepRun | 9.889 | 59.0% | 38.82 | 38.82 | 78.35 |
| 　RunCut | 9.756 | 58.2% | 38.15 | 38.15 | 77.37 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　RunMass | 0.099 | 0.6% | 0.57 | 0.57 | 1.23 |
| 　Snap | 0.321 | 1.9% | 0.75 | 0.75 | 20.20 |
| 　SnapStiffness | 0.053 | 0.3% | 0.15 | 0.15 | 19.97 |
| 　SnapFind | 0.262 | 1.6% | 0.57 | 0.57 | 1.13 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.38 |
| 　Bend | 0.027 | 0.2% | 0.11 | 0.11 | 0.74 |
| 　Cut | 0.097 | 0.6% | 1.95 | 1.95 | 26.40 |
| 　Debris | 0.015 | 0.1% | 0.12 | 0.12 | 2.88 |
| 　WeaponClash | 2.335 | 13.9% | 6.46 | 6.46 | 24.54 |
| 　ClashAfter | 0.007 | 0.0% | 0.03 | 0.03 | 2.91 |
| 　ClashPush | 0.733 | 4.4% | 0.71 | 0.71 | 2.15 |
| 　ContactSelf | 4.098 | 24.4% | 21.65 | 21.65 | 62.04 |
| 　ContactOther | 4.613 | 27.5% | 12.36 | 12.36 | 22.88 |
| 　ContactRepass | 0.649 | 3.9% | 0.74 | 0.74 | 6.19 |
| 　ContactClash | 1.457 | 8.7% | 5.55 | 5.55 | 24.14 |
| Disconnect | 0.008 | 0.0% | 0.02 | 0.02 | 0.52 |
| Kicks | 0.152 | 0.9% | 0.44 | 0.44 | 4.00 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.06 |
| FighterSplit | 0.145 | 0.9% | 0.73 | 0.73 | 7.26 |
| After | 0.017 | 0.1% | 0.03 | 0.03 | 0.40 |
| PostStep | 0.083 | 0.5% | 0.13 | 0.13 | 0.49 |
| 　PostDebris | 0.071 | 0.4% | 0.09 | 0.09 | 0.23 |
| 　PostWounds | 0.001 | 0.0% | 0.02 | 0.02 | 0.31 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.007 | 0.0% | 0.02 | 0.02 | 0.28 |
| 　KernelPrepare | 5.964 | 35.6% | 12.83 | 12.83 | 19.50 |
| 　KernelPose | 0.013 | 0.1% | 0.03 | 0.03 | 0.11 |
| 　KernelBlow | 3.751 | 22.4% | 25.24 | 25.24 | 60.66 |
| 　FinishReplay | 0.011 | 0.1% | 0.06 | 0.06 | 4.27 |
| 　KernelPrepareMiss | 4.805 | 28.7% | 8.66 | 8.66 | 14.80 |
| 　KernelBlowMiss | 0.610 | 3.6% | 1.35 | 1.35 | 7.04 |
| （枠の外） | 0.008 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.2 / 24.9 | 17.8 / 29.0 | 27% | 4.098 / 21.65 | 54% |
| 相手の体（最初の掃き） | 228.8 / 218.8 | 33.3 / 51.4 | 47% | 4.613 / 12.36 | 31% |
| 掃き直し（2 回目以降） | 17.9 / 33.0 | 7.7 / 9.8 | 9% | 0.649 / 0.74 | 2% |
| 武器どうし | 215.8 / 193.3 | 9.6 / 18.8 | 17% | 1.457 / 5.55 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 110、Candidates 81369 / 176186、ScanSamples 517 / 932、ChunksTested 1394 / 3118、BridgeCells 0 / 0、FilledRebuildCells 1641 / 6321、BeamRebuildCells 457 / 996、DistanceRebuildCells 543 / 494、ChunksCleared 1477 / 3280、NearSweepsSelf 18 / 29、NearSweepsOther 33 / 51、NearSweepsRepass 8 / 10、NearSweepsClash 10 / 19、CallsSelf 19 / 25、CallsOther 229 / 219、CallsRepass 18 / 33、CallsClash 216 / 193

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **89.1**（破片 0、GC0 0）: Weapons 83.2・SweepRun 78.3・RunCut 77.4・ContactSelf 62.0・KernelBlow 60.7・KernelPrepare 16.6・ContactOther 11.8・KernelPrepareMiss 11.0・WeaponClash 6.3・ContactClash 5.4・Control 2.4・KernelBlowMiss 1.5・Bepu 1.3・FighterSplit 1.1・DriveFighter 1.1・ApplyControl 1.0・Snap 0.8・MayTouch 0.8・ClashPush 0.8・RunMass 0.8・FighterStanding 0.7・SweepSetup 0.7・Kicks 0.7・SnapFind 0.6・Cut 0.6・BotRead 0.6・ContactRepass 0.6・ControlTail 0.4・Perception 0.3
- 種 1 の 6.62 s: **77.3**（破片 0、GC0 0）: Weapons 66.1・SweepRun 61.5・RunCut 60.4・ContactSelf 48.6・KernelBlow 45.5・KernelPrepare 14.9・KernelPrepareMiss 9.7・ContactOther 9.3・FighterSplit 6.9・WeaponClash 6.0・ContactClash 5.0・Control 2.2・KernelBlowMiss 1.4・Bepu 1.3・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・ClashPush 0.8・SnapFind 0.8・RunMass 0.8・FighterStanding 0.6・Kicks 0.5・BotRead 0.5・SweepSetup 0.5・ControlTail 0.4・Cut 0.4
- 種 1 の 6.58 s: **75.3**（破片 0、GC0 0）: Weapons 70.3・SweepRun 66.1・RunCut 65.3・ContactSelf 49.5・KernelBlow 46.9・KernelPrepare 18.3・KernelPrepareMiss 13.7・ContactOther 11.7・WeaponClash 6.4・ContactClash 5.5・KernelBlowMiss 2.2・Control 2.1・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.8・ClashPush 0.8・FighterSplit 0.7・ContactRepass 0.7・MayTouch 0.7・Snap 0.7・RunMass 0.6・FighterStanding 0.6・SweepSetup 0.5・BotRead 0.5・SnapFind 0.5・ControlTail 0.4・Kicks 0.4・Cut 0.4
- 種 1 の 6.57 s: **68.6**（破片 0、GC0 0）: Weapons 63.9・SweepRun 59.7・RunCut 58.7・ContactSelf 41.2・KernelBlow 39.8・KernelPrepare 18.8・KernelPrepareMiss 13.3・ContactOther 13.2・WeaponClash 6.9・ContactClash 5.9・Control 2.1・KernelBlowMiss 1.5・Bepu 1.3・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.8・ClashPush 0.8・RunMass 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.6・ContactRepass 0.6・SnapFind 0.5・SweepSetup 0.5・BotRead 0.5・ControlTail 0.4・Kicks 0.4
- 種 1 の 6.72 s: **66.6**（破片 1、GC0 1）: Weapons 60.9・SweepRun 30.8・RunCut 30.5・Cut 26.4・KernelPrepare 17.8・ContactOther 16.3・KernelBlow 12.6・KernelPrepareMiss 10.6・WeaponClash 10.3・ContactClash 9.8・ContactSelf 5.7・KernelBlowMiss 3.3・Control 2.9・DriveFighter 1.8・Bepu 1.7・ApplyControl 1.3・FighterStanding 0.9・MayTouch 0.7・SweepSetup 0.6・Snap 0.5・FighterSplit 0.5・BotRead 0.5・ContactRepass 0.4・SnapFind 0.4・ClashPush 0.4・ControlTail 0.4・Kicks 0.3
- 種 1 の 6.55 s: **56.0**（破片 0、GC0 1）: Weapons 50.8・SweepRun 46.2・RunCut 45.4・KernelBlow 29.3・ContactSelf 25.4・KernelPrepare 16.1・ContactOther 14.9・KernelPrepareMiss 11.9・WeaponClash 7.4・ContactClash 6.4・Control 2.4・KernelBlowMiss 1.3・Bepu 1.3・DriveFighter 1.2・ApplyControl 1.2・ContactRepass 0.9・ClashPush 0.8・FighterSplit 0.8・MayTouch 0.7・RunMass 0.7・SweepSetup 0.6・Snap 0.6・FighterStanding 0.6・FighterStamina 0.5・Cut 0.5・SnapFind 0.5・BotRead 0.4・ControlTail 0.4・Kicks 0.4
- 種 1 の 4.22 s: **52.8**（破片 0、GC0 1）: Weapons 48.7・SweepRun 31.0・RunCut 30.8・KernelBlow 17.4・ContactOther 17.2・WeaponClash 15.7・ContactClash 14.7・Cut 13.7・KernelPrepare 13.3・KernelPrepareMiss 8.9・Control 1.6・Bepu 1.5・KernelBlowMiss 1.0・SweepSetup 0.9・DriveFighter 0.8・ApplyControl 0.8・ClashPush 0.7・ContactRepass 0.7・MayTouch 0.5・FighterStanding 0.5・Snap 0.5・PostStep 0.4・BotRead 0.4・SnapFind 0.3・PostWounds 0.3
- 種 1 の 6.67 s: **50.5**（破片 0、GC0 0）: Weapons 45.8・SweepRun 41.2・RunCut 40.6・KernelBlow 27.3・ContactSelf 25.0・ContactOther 13.6・KernelPrepare 13.2・KernelPrepareMiss 9.7・WeaponClash 4.7・ContactClash 3.8・Control 2.1・KernelBlowMiss 1.4・Bepu 1.4・Snap 0.9・DriveFighter 0.9・ApplyControl 0.8・ClashPush 0.8・MayTouch 0.8・SnapFind 0.7・FighterSplit 0.6・FighterStanding 0.6・RunMass 0.6・SweepSetup 0.5・BotRead 0.5・ContactRepass 0.5・ControlTail 0.4・Kicks 0.4
- 種 1 の 5.78 s: **50.3**（破片 0、GC0 0）: Weapons 45.2・SweepRun 41.8・RunCut 40.9・KernelBlow 36.9・ContactSelf 35.5・ContactOther 7.0・KernelPrepare 4.0・KernelPrepareMiss 2.2・Control 2.1・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.8・RunMass 0.8・FighterSplit 0.7・Snap 0.7・WeaponClash 0.7・MayTouch 0.6・FighterStanding 0.6・KernelBlowMiss 0.6・SnapFind 0.5・BotRead 0.5・ControlTail 0.4・Kicks 0.4・Cut 0.4・SweepSetup 0.3・ClashPush 0.3・ContactRepass 0.3
- 種 1 の 6.65 s: **49.2**（破片 0、GC0 1）: Weapons 44.1・SweepRun 39.7・RunCut 39.2・KernelBlow 25.2・ContactSelf 22.2・KernelPrepare 13.9・ContactOther 13.2・KernelPrepareMiss 10.7・WeaponClash 6.1・ContactClash 5.1・Control 2.7・KernelBlowMiss 2.6・Bepu 1.3・DriveFighter 1.2・ApplyControl 1.2・ClashPush 0.8・Snap 0.8・MayTouch 0.8・BotRead 0.7・SnapFind 0.6・FighterStanding 0.6・Kicks 0.5・ContactRepass 0.5・SweepSetup 0.5・FighterStamina 0.5・ControlTail 0.4・RunMass 0.4・FighterSplit 0.4・Cut 0.3・BotRead2 0.3

