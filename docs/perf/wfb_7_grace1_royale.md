## perf royale（2026-12-01 09:26、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 40.5 s。物理 111・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.37 | 15.96 | 28.51 | 33.93 | 67.11 | 45.7% | 781 / 6 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.685 | 10.3% | 2.31 | 2.31 | 11.59 |
| 　Perception | 0.264 | 1.6% | 0.26 | 0.26 | 1.01 |
| 　BotRead | 0.326 | 2.0% | 0.81 | 0.81 | 10.31 |
| 　BotPerceive | 0.081 | 0.5% | 0.16 | 0.16 | 1.79 |
| 　BotRead2 | 0.055 | 0.3% | 0.06 | 0.06 | 2.32 |
| 　BotChoose | 0.016 | 0.1% | 0.01 | 0.01 | 6.94 |
| 　BotExecute | 0.012 | 0.1% | 0.01 | 0.01 | 0.84 |
| 　DriveFighter | 0.980 | 6.0% | 1.02 | 1.02 | 4.73 |
| 　ApplyControl | 0.947 | 5.8% | 0.96 | 0.96 | 4.70 |
| 　FighterStamina | 0.156 | 1.0% | 0.16 | 0.16 | 2.03 |
| 　FighterStanding | 0.595 | 3.6% | 0.65 | 0.65 | 2.60 |
| 　FighterDown | 0.070 | 0.4% | 0.03 | 0.03 | 3.24 |
| 　ControlTail | 0.055 | 0.3% | 0.15 | 0.15 | 4.48 |
| PreBepu | 0.053 | 0.3% | 0.05 | 0.05 | 0.14 |
| 　Remember | 0.023 | 0.1% | 0.02 | 0.02 | 0.11 |
| Bepu | 1.564 | 9.6% | 1.98 | 1.98 | 12.88 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 0.49 |
| FistHits | 0.012 | 0.1% | 0.01 | 0.01 | 0.45 |
| Weapons | 12.589 | 76.9% | 36.56 | 36.56 | 62.65 |
| 　MayTouch | 0.603 | 3.7% | 0.72 | 0.72 | 1.06 |
| 　SweepSetup | 0.566 | 3.5% | 0.78 | 0.78 | 5.29 |
| 　SetupRelative | 0.165 | 1.0% | 0.19 | 0.19 | 0.77 |
| 　SetupFar | 0.104 | 0.6% | 0.14 | 0.14 | 0.27 |
| 　SweepRun | 9.152 | 55.9% | 30.61 | 30.61 | 58.35 |
| 　RunCut | 9.024 | 55.1% | 30.08 | 30.08 | 57.54 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.097 | 0.6% | 0.46 | 0.46 | 1.21 |
| 　Snap | 0.313 | 1.9% | 0.70 | 0.70 | 10.12 |
| 　SnapStiffness | 0.049 | 0.3% | 0.10 | 0.10 | 9.90 |
| 　SnapFind | 0.259 | 1.6% | 0.60 | 0.60 | 0.98 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 1.77 |
| 　Bend | 0.027 | 0.2% | 0.07 | 0.07 | 0.78 |
| 　Cut | 0.094 | 0.6% | 1.73 | 1.73 | 25.15 |
| 　Debris | 0.014 | 0.1% | 0.06 | 0.06 | 2.81 |
| 　WeaponClash | 2.334 | 14.3% | 5.50 | 5.50 | 13.92 |
| 　ClashAfter | 0.006 | 0.0% | 0.02 | 0.02 | 2.83 |
| 　ClashPush | 0.787 | 4.8% | 0.94 | 0.94 | 2.70 |
| 　ContactSelf | 4.075 | 24.9% | 16.99 | 16.99 | 45.09 |
| 　ContactOther | 4.093 | 25.0% | 9.76 | 9.76 | 17.84 |
| 　ContactRepass | 0.529 | 3.2% | 0.89 | 0.89 | 3.74 |
| 　ContactClash | 1.402 | 8.6% | 4.41 | 4.41 | 13.55 |
| Disconnect | 0.008 | 0.0% | 0.01 | 0.01 | 0.42 |
| Kicks | 0.152 | 0.9% | 0.48 | 0.48 | 4.28 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.34 |
| FighterSplit | 0.160 | 1.0% | 0.75 | 0.75 | 6.50 |
| After | 0.019 | 0.1% | 0.02 | 0.02 | 0.47 |
| PostStep | 0.088 | 0.5% | 0.11 | 0.11 | 0.51 |
| 　PostDebris | 0.072 | 0.4% | 0.08 | 0.08 | 0.47 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.010 | 0.1% | 0.01 | 0.01 | 0.30 |
| 　KernelPrepare | 5.360 | 32.7% | 11.77 | 11.77 | 18.24 |
| 　KernelPose | 0.014 | 0.1% | 0.03 | 0.03 | 0.12 |
| 　KernelBlow | 3.621 | 22.1% | 18.24 | 18.24 | 42.38 |
| 　FinishReplay | 0.008 | 0.1% | 0.03 | 0.03 | 3.42 |
| 　KernelPrepareMiss | 4.304 | 26.3% | 8.17 | 8.17 | 14.09 |
| 　KernelBlowMiss | 0.659 | 4.0% | 1.75 | 1.75 | 8.47 |
| （枠の外） | 0.007 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 19.9 / 25.5 | 19.9 / 31.5 | 27% | 4.075 / 16.99 | 53% |
| 相手の体（最初の掃き） | 228.3 / 222.2 | 31.6 / 54.8 | 47% | 4.093 / 9.76 | 30% |
| 掃き直し（2 回目以降） | 17.8 / 34.7 | 7.3 / 11.9 | 10% | 0.529 / 0.89 | 3% |
| 武器どうし | 215.8 / 198.2 | 9.6 / 18.1 | 16% | 1.402 / 4.41 | 14% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 69 / 118、Candidates 81369 / 179026、ScanSamples 517 / 1102、ChunksTested 1394 / 3720、BridgeCells 0 / 0、FilledRebuildCells 1641 / 5971、BeamRebuildCells 457 / 958、DistanceRebuildCells 543 / 494、ChunksCleared 1477 / 3987、NearSweepsSelf 20 / 32、NearSweepsOther 32 / 55、NearSweepsRepass 7 / 12、NearSweepsClash 10 / 18、CallsSelf 20 / 25、CallsOther 228 / 222、CallsRepass 18 / 35、CallsClash 216 / 198

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **67.1**（破片 0、GC0 0）: Weapons 62.7・SweepRun 58.3・RunCut 57.5・ContactSelf 45.1・KernelBlow 42.4・KernelPrepare 15.1・KernelPrepareMiss 9.9・ContactOther 9.3・WeaponClash 5.8・ContactClash 4.8・KernelBlowMiss 1.7・Control 1.7・Bepu 1.2・FighterSplit 1.0・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・Snap 0.7・RunMass 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・SweepSetup 0.6・ContactRepass 0.5・Kicks 0.4
- 種 1 の 6.72 s: **61.0**（破片 1、GC0 0）: Weapons 55.8・SweepRun 27.1・RunCut 26.8・Cut 25.2・KernelPrepare 16.8・ContactOther 14.0・KernelBlow 10.0・KernelPrepareMiss 9.7・WeaponClash 9.3・ContactClash 8.7・ContactSelf 5.3・KernelBlowMiss 3.5・Control 2.8・DriveFighter 2.0・Bepu 1.6・ApplyControl 1.4・FighterStanding 1.1・MayTouch 0.7・SweepSetup 0.6・Snap 0.5・ClashPush 0.5・SnapFind 0.4・ContactRepass 0.4・FighterSplit 0.4・Kicks 0.3
- 種 1 の 6.58 s: **60.3**（破片 0、GC0 1）: Weapons 55.6・SweepRun 50.9・RunCut 50.3・ContactSelf 36.0・KernelBlow 33.0・KernelPrepare 17.2・KernelPrepareMiss 12.9・ContactOther 10.9・WeaponClash 6.0・ContactClash 5.0・KernelBlowMiss 2.6・Control 1.8・Bepu 1.6・DriveFighter 1.0・ApplyControl 1.0・ClashPush 0.9・FighterSplit 0.8・SweepSetup 0.8・MayTouch 0.8・FighterStanding 0.7・ContactRepass 0.6・Snap 0.6・RunMass 0.6・SnapFind 0.5・Kicks 0.3
- 種 1 の 6.62 s: **58.5**（破片 0、GC0 0）: Weapons 49.0・SweepRun 45.2・RunCut 44.4・ContactSelf 34.5・KernelBlow 30.8・KernelPrepare 13.5・KernelPrepareMiss 8.8・ContactOther 7.6・FighterSplit 5.8・WeaponClash 5.3・ContactClash 4.3・Control 1.7・KernelBlowMiss 1.4・Bepu 1.2・DriveFighter 0.9・ApplyControl 0.9・Snap 0.9・ClashPush 0.8・SnapFind 0.8・MayTouch 0.7・FighterStanding 0.7・RunMass 0.6・Kicks 0.5・SweepSetup 0.4
- 種 1 の 6.57 s: **55.6**（破片 0、GC0 0）: Weapons 51.1・SweepRun 47.1・RunCut 46.4・ContactSelf 31.5・KernelBlow 29.1・KernelPrepare 17.2・KernelPrepareMiss 12.1・ContactOther 11.2・WeaponClash 6.1・ContactClash 5.1・Control 1.8・KernelBlowMiss 1.6・Bepu 1.2・DriveFighter 1.0・ApplyControl 1.0・FighterSplit 0.9・ClashPush 0.9・MayTouch 0.7・FighterStanding 0.7・RunMass 0.7・Snap 0.6・ContactRepass 0.5・SnapFind 0.5・SweepSetup 0.5・Kicks 0.3・BotRead 0.3
- 種 1 の 6.55 s: **45.6**（破片 0、GC0 0）: Weapons 41.3・SweepRun 36.8・RunCut 36.2・KernelBlow 20.0・ContactSelf 18.5・KernelPrepare 16.1・ContactOther 12.8・KernelPrepareMiss 11.8・WeaponClash 7.0・ContactClash 5.9・Control 1.6・KernelBlowMiss 1.6・Bepu 1.2・ContactRepass 1.0・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・FighterSplit 0.8・MayTouch 0.8・FighterStanding 0.6・SweepSetup 0.6・RunMass 0.6・Snap 0.6・SnapFind 0.5・Kicks 0.3
- 種 2 の 18.87 s: **45.2**（破片 1、GC0 1）: Weapons 40.5・SweepRun 35.1・RunCut 34.1・ContactSelf 32.7・KernelBlow 27.5・KernelPrepare 6.6・KernelPrepareMiss 3.6・ContactOther 3.1・Bepu 2.1・Control 2.0・WeaponClash 1.6・Snap 1.1・ContactRepass 1.0・SweepSetup 1.0・SnapFind 1.0・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.9・ClashPush 0.8・MayTouch 0.8・BotRead 0.7・ContactClash 0.6・BotPerceive 0.5・FighterStanding 0.5・KernelBlowMiss 0.4・FighterSplit 0.4・Perception 0.3
- 種 1 の 4.22 s: **40.9**（破片 0、GC0 0）: Weapons 37.4・SweepRun 21.5・RunCut 21.5・ContactOther 13.4・KernelPrepare 13.1・Cut 12.4・WeaponClash 9.5・KernelPrepareMiss 8.7・ContactClash 8.5・KernelBlow 8.3・Control 1.6・Bepu 1.3・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.7・ContactRepass 0.6・FighterStanding 0.6・SweepSetup 0.6・MayTouch 0.5・Snap 0.4・BotRead 0.4・SnapFind 0.3
- 種 1 の 6.67 s: **39.8**（破片 0、GC0 0）: Weapons 35.8・SweepRun 31.8・RunCut 31.3・KernelBlow 19.3・ContactSelf 18.6・KernelPrepare 11.9・ContactOther 10.6・KernelPrepareMiss 8.8・WeaponClash 4.5・ContactClash 3.6・Control 1.7・KernelBlowMiss 1.5・Bepu 1.2・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・Snap 0.8・MayTouch 0.7・FighterSplit 0.7・SnapFind 0.7・FighterStanding 0.6・SweepSetup 0.5・RunMass 0.5・ContactRepass 0.4・Kicks 0.3
- 種 1 の 9.10 s: **39.2**（破片 1、GC0 0）: Weapons 30.9・SweepRun 26.9・RunCut 26.0・KernelBlow 17.4・ContactOther 16.2・KernelPrepare 8.5・WeaponClash 8.2・ContactClash 6.4・KernelPrepareMiss 4.8・Kicks 4.0・ContactSelf 3.3・KernelBlowMiss 2.1・Control 2.0・SweepSetup 1.7・ClashPush 1.6・Bepu 1.6・Snap 1.3・DriveFighter 1.1・ApplyControl 1.1・SnapFind 0.9・ContactRepass 0.9・MayTouch 0.9・RunMass 0.8・FighterStanding 0.7・FighterSplit 0.5・SnapStiffness 0.4・Cut 0.3

