## perf royale（2026-12-01 09:25、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 31.9 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.86 | 10.32 | 29.34 | 39.99 | 97.40 | 26.6% | 530 / 7 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.545 | 12.0% | 1.86 | 1.86 | 10.17 |
| 　Perception | 0.267 | 2.1% | 0.40 | 0.40 | 1.62 |
| 　BotRead | 0.265 | 2.1% | 0.23 | 0.23 | 8.17 |
| 　BotPerceive | 0.047 | 0.4% | 0.03 | 0.03 | 0.98 |
| 　BotRead2 | 0.036 | 0.3% | 0.04 | 0.04 | 2.42 |
| 　BotChoose | 0.014 | 0.1% | 0.01 | 0.01 | 6.37 |
| 　BotExecute | 0.011 | 0.1% | 0.02 | 0.02 | 0.81 |
| 　DriveFighter | 0.911 | 7.1% | 1.01 | 1.01 | 9.65 |
| 　ApplyControl | 0.880 | 6.8% | 0.96 | 0.96 | 9.63 |
| 　FighterStamina | 0.145 | 1.1% | 0.16 | 0.16 | 1.91 |
| 　FighterStanding | 0.577 | 4.5% | 0.68 | 0.68 | 2.24 |
| 　FighterDown | 0.046 | 0.4% | 0.00 | 0.00 | 8.90 |
| 　ControlTail | 0.049 | 0.4% | 0.11 | 0.11 | 3.15 |
| PreBepu | 0.055 | 0.4% | 0.06 | 0.06 | 0.49 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.46 |
| Bepu | 1.387 | 10.8% | 1.97 | 1.97 | 14.22 |
| CanvasImpacts | 0.024 | 0.2% | 0.03 | 0.03 | 0.42 |
| FistHits | 0.009 | 0.1% | 0.02 | 0.02 | 0.45 |
| Weapons | 9.551 | 74.2% | 42.05 | 42.05 | 92.54 |
| 　MayTouch | 0.523 | 4.1% | 0.70 | 0.70 | 0.90 |
| 　SweepSetup | 0.390 | 3.0% | 1.51 | 1.51 | 7.27 |
| 　SetupRelative | 0.113 | 0.9% | 0.28 | 0.28 | 0.41 |
| 　SetupFar | 0.068 | 0.5% | 0.22 | 0.22 | 0.31 |
| 　SweepRun | 6.530 | 50.8% | 34.32 | 34.32 | 77.88 |
| 　RunCut | 6.436 | 50.0% | 33.69 | 33.69 | 77.25 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.074 | 0.6% | 0.55 | 0.55 | 1.38 |
| 　Snap | 0.174 | 1.4% | 0.68 | 0.68 | 8.37 |
| 　SnapStiffness | 0.034 | 0.3% | 0.14 | 0.14 | 8.13 |
| 　SnapFind | 0.136 | 1.1% | 0.53 | 0.53 | 0.82 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.17 |
| 　Bend | 0.020 | 0.2% | 0.09 | 0.09 | 0.60 |
| 　Cut | 0.083 | 0.6% | 1.02 | 1.02 | 15.54 |
| 　Debris | 0.012 | 0.1% | 0.06 | 0.06 | 3.13 |
| 　WeaponClash | 2.631 | 20.5% | 14.00 | 14.00 | 54.92 |
| 　ClashAfter | 0.007 | 0.1% | 0.03 | 0.03 | 3.50 |
| 　ClashPush | 0.880 | 6.8% | 2.64 | 2.64 | 4.29 |
| 　ContactSelf | 1.350 | 10.5% | 2.12 | 2.12 | 36.07 |
| 　ContactOther | 3.956 | 30.8% | 21.99 | 21.99 | 41.35 |
| 　ContactRepass | 0.268 | 2.1% | 1.19 | 1.19 | 2.70 |
| 　ContactClash | 1.623 | 12.6% | 11.16 | 11.16 | 51.49 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.44 |
| Kicks | 0.052 | 0.4% | 0.54 | 0.54 | 4.71 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 2.09 |
| FighterSplit | 0.127 | 1.0% | 0.52 | 0.52 | 8.68 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.47 |
| PostStep | 0.081 | 0.6% | 0.16 | 0.16 | 0.66 |
| 　PostDebris | 0.067 | 0.5% | 0.15 | 0.15 | 0.64 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.34 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostRound | 0.009 | 0.1% | 0.01 | 0.01 | 0.31 |
| 　KernelPrepare | 3.852 | 29.9% | 18.59 | 18.59 | 27.72 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.23 |
| 　KernelBlow | 2.553 | 19.8% | 14.97 | 14.97 | 50.43 |
| 　FinishReplay | 0.005 | 0.0% | 0.03 | 0.03 | 0.10 |
| 　KernelPrepareMiss | 3.104 | 24.1% | 13.49 | 13.49 | 21.74 |
| 　KernelBlowMiss | 0.486 | 3.8% | 2.79 | 2.79 | 10.37 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 4.8 | 3.5 / 2.9 | 2% | 1.350 / 2.12 | 6% |
| 相手の体（最初の掃き） | 212.8 / 243.2 | 28.3 / 117.0 | 67% | 3.956 / 21.99 | 60% |
| 掃き直し（2 回目以降） | 9.4 / 26.3 | 3.5 / 11.1 | 6% | 0.268 / 1.19 | 3% |
| 武器どうし | 186.3 / 217.7 | 11.1 / 43.2 | 25% | 1.623 / 11.16 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 178、Candidates 52911 / 267823、ScanSamples 454 / 2388、ChunksTested 916 / 4449、BridgeCells 0 / 0、FilledRebuildCells 1709 / 35981、BeamRebuildCells 460 / 1814、DistanceRebuildCells 535 / 7148、ChunksCleared 1113 / 4701、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 117、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 43、CallsSelf 5 / 5、CallsOther 213 / 243、CallsRepass 9 / 26、CallsClash 186 / 218

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **97.4**（破片 0、GC0 0）: Weapons 92.5・SweepRun 77.9・RunCut 77.3・WeaponClash 54.9・ContactClash 51.5・KernelBlow 50.4・ContactOther 33.6・KernelPrepare 26.5・KernelPrepareMiss 19.1・KernelBlowMiss 10.4・SweepSetup 7.3・ClashPush 3.1・Control 1.8・Bepu 1.6・Snap 1.3・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 0.9・SnapFind 0.8・MayTouch 0.7・FighterSplit 0.7・FighterStanding 0.7・ContactSelf 0.6・SnapStiffness 0.5・RunMass 0.5・Perception 0.5・Disconnect 0.4・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.40 s: **73.3**（破片 0、GC0 1）: Weapons 69.1・SweepRun 59.9・RunCut 59.2・ContactOther 41.4・KernelBlow 31.2・KernelPrepare 27.7・WeaponClash 22.2・KernelPrepareMiss 21.7・ContactClash 18.8・KernelBlowMiss 9.2・ClashPush 3.2・ContactRepass 2.1・Control 1.9・Bepu 1.6・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.9・Snap 0.8・MayTouch 0.8・FighterStanding 0.7・SnapFind 0.6・Perception 0.6・RunMass 0.6・Cut 0.5・FighterSplit 0.4・SetupRelative 0.3・SetupFar 0.3
- 種 2 の 10.43 s: **55.7**（破片 0、GC0 1）: Weapons 51.5・SweepRun 44.1・RunCut 42.8・ContactOther 30.7・KernelPrepare 24.9・KernelPrepareMiss 19.8・KernelBlow 17.7・WeaponClash 16.3・ContactClash 13.4・KernelBlowMiss 4.7・ClashPush 2.8・Control 2.2・ContactRepass 2.2・Bepu 1.6・SweepSetup 1.3・RunMass 1.2・DriveFighter 1.0・ApplyControl 0.9・Perception 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.5・Cut 0.5・SetupRelative 0.3
- 種 2 の 10.42 s: **55.2**（破片 0、GC0 0）: Weapons 50.3・SweepRun 43.1・RunCut 42.2・ContactOther 28.1・KernelPrepare 23.3・KernelBlow 18.7・WeaponClash 17.8・KernelPrepareMiss 16.9・ContactClash 14.7・KernelBlowMiss 5.4・ClashPush 2.8・Control 2.1・Bepu 1.9・ContactRepass 1.8・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・RunMass 0.8・Perception 0.8・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.5・SetupRelative 0.3
- 種 2 の 10.37 s: **46.6**（破片 0、GC0 0）: Weapons 42.6・SweepRun 34.8・RunCut 34.5・KernelPrepare 24.8・ContactOther 20.3・KernelPrepareMiss 19.8・WeaponClash 17.5・ContactClash 14.3・KernelBlow 9.5・ClashPush 3.1・KernelBlowMiss 2.9・ContactRepass 1.8・Bepu 1.6・Control 1.6・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.6・Cut 0.5・FighterSplit 0.5・SetupRelative 0.3・RunMass 0.3
- 種 1 の 11.83 s: **46.4**（破片 1、GC0 0）: Weapons 42.9・SweepRun 40.4・RunCut 39.5・KernelBlow 37.2・ContactSelf 36.1・ContactOther 4.7・KernelPrepare 2.2・Control 1.3・KernelPrepareMiss 1.3・Bepu 1.3・KernelBlowMiss 1.1・DriveFighter 0.9・ApplyControl 0.8・FighterSplit 0.8・RunMass 0.8・WeaponClash 0.6・FighterStanding 0.5・MayTouch 0.5・ClashPush 0.4
- 種 2 の 10.45 s: **46.0**（破片 0、GC0 0）: Weapons 41.9・SweepRun 34.2・RunCut 33.9・ContactOther 25.1・KernelPrepare 23.0・KernelPrepareMiss 17.1・WeaponClash 12.6・KernelBlow 10.7・ContactClash 9.7・KernelBlowMiss 3.9・ClashPush 2.8・Control 2.0・ContactRepass 1.9・SweepSetup 1.8・Bepu 1.6・DriveFighter 1.0・ApplyControl 0.9・Perception 0.7・FighterStanding 0.7・MayTouch 0.7・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 10.35 s: **45.2**（破片 0、GC0 1）: Weapons 40.6・SweepRun 33.3・RunCut 32.4・KernelPrepare 20.2・ContactOther 20.0・KernelPrepareMiss 15.6・WeaponClash 15.4・ContactClash 12.2・KernelBlow 12.1・ClashPush 3.0・ContactSelf 2.5・KernelBlowMiss 2.4・Bepu 1.6・Control 1.6・SweepSetup 1.3・FighterSplit 1.1・DriveFighter 1.0・ContactRepass 1.0・ApplyControl 0.9・RunMass 0.8・Snap 0.8・SnapFind 0.7・FighterStanding 0.7・MayTouch 0.6・SetupRelative 0.3
- 種 2 の 7.95 s: **44.2**（破片 0、GC0 1）: Weapons 39.7・SweepRun 30.6・RunCut 30.1・ContactOther 23.3・KernelPrepare 17.1・KernelBlow 12.8・KernelPrepareMiss 12.5・WeaponClash 11.5・ContactClash 8.1・ClashPush 3.2・KernelBlowMiss 2.8・SweepSetup 2.2・Control 1.9・Bepu 1.6・ContactRepass 1.4・ContactSelf 1.1・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.7・Snap 0.7・Cut 0.6・SnapFind 0.6・FighterSplit 0.5・RunMass 0.5・Perception 0.4・SetupRelative 0.3
- 種 2 の 10.47 s: **44.1**（破片 0、GC0 1）: Weapons 39.6・SweepRun 32.5・RunCut 31.7・KernelPrepare 21.5・ContactOther 21.2・KernelPrepareMiss 15.2・WeaponClash 14.2・ContactClash 11.1・KernelBlow 10.0・KernelBlowMiss 3.3・ClashPush 2.9・Control 2.1・ContactRepass 2.0・Bepu 1.7・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・RunMass 0.7・MayTouch 0.7・FighterStanding 0.6・Snap 0.5・SnapFind 0.4・Cut 0.4・FighterSplit 0.3

