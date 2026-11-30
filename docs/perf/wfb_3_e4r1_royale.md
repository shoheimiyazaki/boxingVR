## perf royale（2026-12-01 01:24、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 33.7 s。物理 110・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 13.53 | 10.75 | 31.42 | 41.53 | 95.67 | 28.4% | 525 / 0 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.544 | 11.4% | 2.18 | 2.18 | 12.55 |
| 　Perception | 0.260 | 1.9% | 0.39 | 0.39 | 1.75 |
| 　BotRead | 0.289 | 2.1% | 0.58 | 0.58 | 9.76 |
| 　BotPerceive | 0.053 | 0.4% | 0.04 | 0.04 | 2.82 |
| 　BotRead2 | 0.040 | 0.3% | 0.05 | 0.05 | 2.64 |
| 　BotChoose | 0.017 | 0.1% | 0.01 | 0.01 | 8.13 |
| 　BotExecute | 0.013 | 0.1% | 0.02 | 0.02 | 1.19 |
| 　DriveFighter | 0.884 | 6.5% | 0.98 | 0.98 | 11.94 |
| 　ApplyControl | 0.854 | 6.3% | 0.93 | 0.93 | 11.90 |
| 　FighterStamina | 0.152 | 1.1% | 0.16 | 0.16 | 1.80 |
| 　FighterStanding | 0.546 | 4.0% | 0.63 | 0.63 | 2.25 |
| 　FighterDown | 0.047 | 0.3% | 0.01 | 0.01 | 10.97 |
| 　ControlTail | 0.055 | 0.4% | 0.14 | 0.14 | 3.56 |
| PreBepu | 0.052 | 0.4% | 0.05 | 0.05 | 0.48 |
| 　Remember | 0.026 | 0.2% | 0.02 | 0.02 | 0.32 |
| Bepu | 1.462 | 10.8% | 2.01 | 2.01 | 15.96 |
| CanvasImpacts | 0.026 | 0.2% | 0.03 | 0.03 | 1.38 |
| FistHits | 0.011 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 10.126 | 74.9% | 43.27 | 43.27 | 91.05 |
| 　MayTouch | 0.544 | 4.0% | 0.76 | 0.76 | 1.10 |
| 　SweepSetup | 0.411 | 3.0% | 1.58 | 1.58 | 9.72 |
| 　SetupRelative | 0.105 | 0.8% | 0.23 | 0.23 | 0.40 |
| 　SetupFar | 0.075 | 0.6% | 0.21 | 0.21 | 0.42 |
| 　SweepRun | 6.940 | 51.3% | 34.63 | 34.63 | 74.19 |
| 　RunCut | 6.835 | 50.5% | 34.05 | 34.05 | 73.58 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.079 | 0.6% | 0.49 | 0.49 | 2.29 |
| 　Snap | 0.223 | 1.7% | 0.77 | 0.77 | 20.30 |
| 　SnapStiffness | 0.047 | 0.3% | 0.18 | 0.18 | 20.07 |
| 　SnapFind | 0.170 | 1.3% | 0.57 | 0.57 | 1.18 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.62 |
| 　Bend | 0.023 | 0.2% | 0.13 | 0.13 | 0.96 |
| 　Cut | 0.101 | 0.7% | 1.67 | 1.67 | 16.32 |
| 　Debris | 0.015 | 0.1% | 0.08 | 0.08 | 3.04 |
| 　WeaponClash | 2.795 | 20.7% | 13.56 | 13.56 | 54.21 |
| 　ClashAfter | 0.008 | 0.1% | 0.03 | 0.03 | 3.45 |
| 　ClashPush | 0.909 | 6.7% | 2.29 | 2.29 | 3.64 |
| 　ContactSelf | 1.421 | 10.5% | 4.72 | 4.72 | 32.10 |
| 　ContactOther | 4.239 | 31.3% | 20.31 | 20.31 | 40.84 |
| 　ContactRepass | 0.277 | 2.0% | 1.17 | 1.17 | 2.96 |
| 　ContactClash | 1.749 | 12.9% | 11.06 | 11.06 | 50.81 |
| Disconnect | 0.008 | 0.1% | 0.05 | 0.05 | 0.48 |
| Kicks | 0.057 | 0.4% | 0.29 | 0.29 | 4.78 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.127 | 0.9% | 0.39 | 0.39 | 10.56 |
| After | 0.018 | 0.1% | 0.02 | 0.02 | 0.44 |
| PostStep | 0.085 | 0.6% | 0.16 | 0.16 | 0.62 |
| 　PostDebris | 0.073 | 0.5% | 0.14 | 0.14 | 0.59 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.34 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.007 | 0.1% | 0.01 | 0.01 | 0.27 |
| 　KernelPrepare | 4.004 | 29.6% | 17.16 | 17.16 | 27.59 |
| 　KernelPose | 0.012 | 0.1% | 0.05 | 0.05 | 0.20 |
| 　KernelBlow | 2.797 | 20.7% | 16.76 | 16.76 | 46.47 |
| 　FinishReplay | 0.008 | 0.1% | 0.04 | 0.04 | 0.12 |
| 　KernelPrepareMiss | 3.231 | 23.9% | 12.47 | 12.47 | 21.71 |
| 　KernelBlowMiss | 0.483 | 3.6% | 2.47 | 2.47 | 9.27 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.7 / 5.1 | 3.5 / 3.8 | 2% | 1.421 / 4.72 | 13% |
| 相手の体（最初の掃き） | 212.8 / 235.1 | 28.3 / 97.8 | 63% | 4.239 / 20.31 | 55% |
| 掃き直し（2 回目以降） | 9.4 / 26.3 | 3.5 / 11.0 | 7% | 0.277 / 1.17 | 3% |
| 武器どうし | 186.3 / 208.8 | 11.1 / 43.5 | 28% | 1.749 / 11.06 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 158、Candidates 52911 / 242275、ScanSamples 454 / 2234、ChunksTested 916 / 4130、BridgeCells 0 / 0、FilledRebuildCells 1709 / 37410、BeamRebuildCells 460 / 1751、DistanceRebuildCells 535 / 7865、ChunksCleared 1113 / 4217、NearSweepsSelf 4 / 4、NearSweepsOther 28 / 98、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 43、CallsSelf 5 / 5、CallsOther 213 / 235、CallsRepass 9 / 26、CallsClash 186 / 209

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **95.7**（破片 0、GC0 0）: Weapons 91.1・SweepRun 74.2・RunCut 73.6・WeaponClash 54.2・ContactClash 50.8・KernelBlow 46.5・ContactOther 33.0・KernelPrepare 26.8・KernelPrepareMiss 19.3・SweepSetup 9.7・KernelBlowMiss 9.3・ClashPush 3.1・Bepu 1.6・Control 1.6・Snap 1.2・ContactRepass 1.1・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.8・MayTouch 0.7・FighterSplit 0.7・FighterStanding 0.6・ContactSelf 0.6・RunMass 0.5・Perception 0.4・SnapStiffness 0.4・Disconnect 0.4・Cut 0.4
- 種 2 の 10.40 s: **70.8**（破片 0、GC0 1）: Weapons 66.2・SweepRun 57.7・RunCut 57.0・ContactOther 40.8・KernelBlow 29.2・KernelPrepare 27.6・KernelPrepareMiss 21.7・WeaponClash 19.8・ContactClash 16.6・KernelBlowMiss 7.3・ClashPush 3.0・ContactRepass 2.0・Control 2.0・Bepu 1.9・SweepSetup 1.6・DriveFighter 1.1・ApplyControl 1.0・ContactSelf 0.9・Snap 0.8・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.7・Perception 0.6・Cut 0.6・RunMass 0.5・FighterSplit 0.3・SetupRelative 0.3
- 種 2 の 10.43 s: **55.8**（破片 0、GC0 0）: Weapons 51.8・SweepRun 44.3・RunCut 43.1・ContactOther 31.1・KernelPrepare 25.4・KernelPrepareMiss 20.2・KernelBlow 17.5・WeaponClash 16.2・ContactClash 13.1・KernelBlowMiss 4.3・ClashPush 2.9・ContactRepass 2.1・Control 1.9・Bepu 1.7・RunMass 1.1・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・Snap 0.8・MayTouch 0.8・Perception 0.7・SnapFind 0.6・FighterStanding 0.6・Cut 0.5
- 種 2 の 10.42 s: **55.2**（破片 0、GC0 0）: Weapons 50.0・SweepRun 42.8・RunCut 42.0・ContactOther 28.1・KernelPrepare 23.7・KernelBlow 18.1・WeaponClash 17.5・KernelPrepareMiss 17.1・ContactClash 14.5・KernelBlowMiss 4.8・ClashPush 2.8・Bepu 2.3・Control 2.1・ContactRepass 1.8・DriveFighter 1.0・SweepSetup 1.0・ApplyControl 1.0・RunMass 0.8・Snap 0.7・MayTouch 0.7・Perception 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4
- 種 2 の 10.35 s: **49.7**（破片 0、GC0 1）: Weapons 45.1・SweepRun 35.4・RunCut 34.4・ContactOther 21.7・KernelPrepare 21.5・WeaponClash 17.3・KernelPrepareMiss 16.6・ContactClash 13.6・KernelBlow 12.7・ClashPush 3.4・ContactSelf 2.7・KernelBlowMiss 2.4・SweepSetup 1.9・Bepu 1.7・Control 1.6・Snap 1.1・FighterSplit 1.0・DriveFighter 1.0・MayTouch 1.0・ApplyControl 0.9・SnapFind 0.9・RunMass 0.9・ContactRepass 0.7・FighterStanding 0.6・Cut 0.3・SetupRelative 0.3・Perception 0.3・SetupFar 0.3
- 種 2 の 10.37 s: **47.5**（破片 0、GC0 0）: Weapons 43.5・SweepRun 35.4・RunCut 34.9・KernelPrepare 25.2・ContactOther 20.9・KernelPrepareMiss 20.1・WeaponClash 17.7・ContactClash 14.4・KernelBlow 9.6・ClashPush 3.1・KernelBlowMiss 2.7・ContactRepass 1.8・Bepu 1.7・Control 1.6・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・Snap 0.8・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.7・ContactSelf 0.6・Cut 0.5・FighterSplit 0.5・RunMass 0.3・SetupRelative 0.3
- 種 1 の 7.27 s: **47.0**（破片 0、GC0 0）: Weapons 32.5・Cut 16.3・SweepRun 13.1・RunCut 12.8・Bepu 10.7・ContactOther 8.0・KernelPrepare 7.2・KernelBlow 5.6・WeaponClash 5.2・KernelPrepareMiss 4.9・ContactClash 4.4・Control 3.4・DriveFighter 2.0・ApplyControl 1.5・ContactSelf 1.4・BotRead 1.0・FighterStanding 0.9・ClashPush 0.7・MayTouch 0.6・KernelBlowMiss 0.3・SweepSetup 0.3
- 種 2 の 10.45 s: **46.9**（破片 0、GC0 1）: Weapons 43.0・SweepRun 34.5・RunCut 34.1・ContactOther 25.5・KernelPrepare 23.6・KernelPrepareMiss 17.5・WeaponClash 13.2・KernelBlow 10.4・ContactClash 10.1・KernelBlowMiss 3.6・ClashPush 2.9・SweepSetup 2.0・ContactRepass 1.9・Control 1.8・Bepu 1.6・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.6・Perception 0.6・Snap 0.5・SnapFind 0.4・Cut 0.4
- 種 2 の 10.47 s: **46.5**（破片 0、GC0 1）: Weapons 42.2・SweepRun 34.2・RunCut 33.4・KernelPrepare 22.9・ContactOther 22.8・KernelPrepareMiss 16.3・WeaponClash 14.7・ContactClash 11.4・KernelBlow 10.4・KernelBlowMiss 3.1・ClashPush 3.1・ContactRepass 2.1・Control 1.9・Bepu 1.7・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・Perception 0.7・RunMass 0.7・FighterStanding 0.6・Snap 0.6・Cut 0.5・SnapFind 0.5・FighterSplit 0.3
- 種 2 の 13.47 s: **46.3**（破片 0、GC0 1）: Weapons 42.2・SweepRun 22.3・RunCut 22.3・ContactOther 15.9・KernelPrepare 13.2・Cut 13.1・KernelBlow 9.0・KernelPrepareMiss 8.8・WeaponClash 7.4・ContactClash 5.9・SweepSetup 2.1・Control 2.0・ContactRepass 2.0・KernelBlowMiss 1.8・Bepu 1.8・ContactSelf 1.6・ClashPush 1.3・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・Perception 0.7・Snap 0.5・FighterStanding 0.5・SnapFind 0.4

