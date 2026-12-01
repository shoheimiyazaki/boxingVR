## perf royale（2026-12-01 11:06、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 32.1 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.80 | 10.38 | 29.28 | 40.39 | 94.90 | 26.8% | 524 / 3 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.517 | 11.9% | 1.86 | 1.86 | 17.15 |
| 　Perception | 0.262 | 2.1% | 0.41 | 0.41 | 1.34 |
| 　BotRead | 0.258 | 2.0% | 0.22 | 0.22 | 16.00 |
| 　BotPerceive | 0.045 | 0.4% | 0.03 | 0.03 | 0.63 |
| 　BotRead2 | 0.034 | 0.3% | 0.05 | 0.05 | 2.52 |
| 　BotChoose | 0.009 | 0.1% | 0.01 | 0.01 | 0.65 |
| 　BotExecute | 0.009 | 0.1% | 0.01 | 0.01 | 0.32 |
| 　DriveFighter | 0.895 | 7.0% | 1.01 | 1.01 | 3.39 |
| 　ApplyControl | 0.865 | 6.8% | 0.97 | 0.97 | 3.35 |
| 　FighterStamina | 0.147 | 1.1% | 0.16 | 0.16 | 2.62 |
| 　FighterStanding | 0.564 | 4.4% | 0.68 | 0.68 | 2.04 |
| 　FighterDown | 0.040 | 0.3% | 0.00 | 0.00 | 0.43 |
| 　ControlTail | 0.047 | 0.4% | 0.12 | 0.12 | 2.85 |
| PreBepu | 0.055 | 0.4% | 0.06 | 0.06 | 1.70 |
| 　Remember | 0.026 | 0.2% | 0.03 | 0.03 | 0.36 |
| Bepu | 1.369 | 10.7% | 1.75 | 1.75 | 10.45 |
| CanvasImpacts | 0.024 | 0.2% | 0.05 | 0.05 | 0.45 |
| FistHits | 0.009 | 0.1% | 0.02 | 0.02 | 0.13 |
| Weapons | 9.538 | 74.5% | 42.52 | 42.52 | 89.86 |
| 　MayTouch | 0.529 | 4.1% | 0.74 | 0.74 | 0.98 |
| 　SweepSetup | 0.395 | 3.1% | 1.57 | 1.57 | 6.95 |
| 　SetupRelative | 0.113 | 0.9% | 0.30 | 0.30 | 0.34 |
| 　SetupFar | 0.069 | 0.5% | 0.23 | 0.23 | 0.29 |
| 　SweepRun | 6.474 | 50.6% | 34.87 | 34.87 | 75.53 |
| 　RunCut | 6.381 | 49.9% | 34.27 | 34.27 | 74.93 |
| 　RunMass | 0.072 | 0.6% | 0.53 | 0.53 | 1.39 |
| 　Snap | 0.172 | 1.3% | 0.72 | 0.72 | 3.06 |
| 　SnapStiffness | 0.032 | 0.2% | 0.14 | 0.14 | 2.65 |
| 　SnapFind | 0.137 | 1.1% | 0.56 | 0.56 | 0.79 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.11 |
| 　Bend | 0.019 | 0.1% | 0.09 | 0.09 | 0.42 |
| 　Cut | 0.069 | 0.5% | 0.40 | 0.40 | 9.05 |
| 　Debris | 0.008 | 0.1% | 0.06 | 0.06 | 0.48 |
| 　WeaponClash | 2.631 | 20.6% | 14.44 | 14.44 | 52.20 |
| 　ClashAfter | 0.003 | 0.0% | 0.03 | 0.03 | 0.37 |
| 　ClashPush | 0.917 | 7.2% | 2.93 | 2.93 | 3.92 |
| 　ContactSelf | 1.334 | 10.4% | 2.13 | 2.13 | 32.90 |
| 　ContactOther | 3.946 | 30.8% | 22.56 | 22.56 | 40.36 |
| 　ContactRepass | 0.270 | 2.1% | 1.15 | 1.15 | 2.85 |
| 　ContactClash | 1.592 | 12.4% | 11.30 | 11.30 | 48.76 |
| Disconnect | 0.006 | 0.0% | 0.04 | 0.04 | 0.45 |
| Kicks | 0.050 | 0.4% | 0.60 | 0.60 | 5.05 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.128 | 1.0% | 0.53 | 0.53 | 7.09 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.07 |
| PostStep | 0.080 | 0.6% | 0.17 | 0.17 | 1.64 |
| 　PostDebris | 0.065 | 0.5% | 0.15 | 0.15 | 0.33 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.15 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.010 | 0.1% | 0.01 | 0.01 | 1.63 |
| 　KernelPrepare | 3.865 | 30.2% | 19.15 | 19.15 | 27.31 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.23 |
| 　KernelBlow | 2.484 | 19.4% | 14.98 | 14.98 | 48.28 |
| 　FinishReplay | 0.004 | 0.0% | 0.03 | 0.03 | 0.30 |
| 　KernelPrepareMiss | 3.114 | 24.3% | 14.07 | 14.07 | 21.44 |
| 　KernelBlowMiss | 0.489 | 3.8% | 2.82 | 2.82 | 10.47 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 5.0 | 3.5 / 3.2 | 2% | 1.334 / 2.13 | 6% |
| 相手の体（最初の掃き） | 212.8 / 244.0 | 28.3 / 115.0 | 65% | 3.946 / 22.56 | 61% |
| 掃き直し（2 回目以降） | 9.4 / 27.3 | 3.5 / 11.7 | 7% | 0.270 / 1.15 | 3% |
| 武器どうし | 186.3 / 219.2 | 11.1 / 46.6 | 26% | 1.592 / 11.30 | 30% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 180、Candidates 52911 / 271367、ScanSamples 454 / 2400、ChunksTested 916 / 4443、BridgeCells 0 / 0、FilledRebuildCells 1709 / 37379、BeamRebuildCells 460 / 1923、DistanceRebuildCells 535 / 7178、ChunksCleared 1113 / 4594、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 115、NearSweepsRepass 3 / 12、NearSweepsClash 11 / 47、CallsSelf 5 / 5、CallsOther 213 / 244、CallsRepass 9 / 27、CallsClash 186 / 219

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **94.9**（破片 0、GC0 0）: Weapons 89.9・SweepRun 75.5・RunCut 74.9・WeaponClash 52.2・ContactClash 48.8・KernelBlow 48.3・ContactOther 33.6・KernelPrepare 26.3・KernelPrepareMiss 19.1・KernelBlowMiss 10.5・SweepSetup 6.9・ClashPush 3.1・Control 1.9・Bepu 1.7・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.7・FighterSplit 0.7・ContactSelf 0.6・RunMass 0.5・SnapStiffness 0.5・Perception 0.5・Disconnect 0.5・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.40 s: **71.1**（破片 0、GC0 1）: Weapons 66.8・SweepRun 58.4・RunCut 57.7・ContactOther 40.4・KernelBlow 30.2・KernelPrepare 27.3・KernelPrepareMiss 21.4・WeaponClash 20.9・ContactClash 17.6・KernelBlowMiss 8.3・ClashPush 3.1・ContactRepass 2.0・Control 2.0・Bepu 1.7・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.9・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Perception 0.6・Cut 0.6・RunMass 0.6・FighterSplit 0.4・SetupRelative 0.3
- 種 2 の 10.42 s: **57.2**（破片 0、GC0 0）: Weapons 52.1・SweepRun 44.3・RunCut 43.4・ContactOther 29.0・KernelPrepare 23.8・KernelBlow 19.3・WeaponClash 18.3・KernelPrepareMiss 17.4・ContactClash 15.0・KernelBlowMiss 5.7・ClashPush 3.0・Control 2.1・Bepu 2.0・ContactRepass 1.9・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・MayTouch 0.8・RunMass 0.8・Perception 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・FighterSplit 0.5・ContactSelf 0.5・SetupRelative 0.3・Cut 0.3
- 種 2 の 10.43 s: **57.1**（破片 0、GC0 0）: Weapons 52.5・SweepRun 44.5・RunCut 43.3・ContactOther 31.0・KernelPrepare 25.3・KernelPrepareMiss 20.0・KernelBlow 17.9・WeaponClash 16.6・ContactClash 13.4・KernelBlowMiss 4.8・ClashPush 3.0・Control 2.3・ContactRepass 2.2・Bepu 1.8・SweepSetup 1.1・DriveFighter 1.1・ApplyControl 1.1・RunMass 1.1・Perception 0.8・MayTouch 0.8・FighterStanding 0.7・Snap 0.7・SnapFind 0.6・Cut 0.5・SetupRelative 0.3
- 種 2 の 10.45 s: **48.1**（破片 0、GC0 1）: Weapons 43.9・SweepRun 35.7・RunCut 35.3・ContactOther 27.0・KernelPrepare 24.5・KernelPrepareMiss 18.5・WeaponClash 12.6・KernelBlow 10.7・ContactClash 9.6・KernelBlowMiss 3.9・ClashPush 2.9・SweepSetup 2.1・Control 2.0・ContactRepass 1.9・Bepu 1.7・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・Perception 0.7・FighterStanding 0.6・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 10.37 s: **47.2**（破片 0、GC0 0）: Weapons 43.0・SweepRun 35.1・RunCut 34.7・KernelPrepare 24.9・ContactOther 20.5・KernelPrepareMiss 19.9・WeaponClash 17.7・ContactClash 14.4・KernelBlow 9.7・ClashPush 3.1・KernelBlowMiss 2.9・ContactRepass 1.8・Control 1.7・Bepu 1.7・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 1.0・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.6・Cut 0.5・FighterSplit 0.5・SetupRelative 0.3・Perception 0.3・RunMass 0.3
- 種 2 の 10.47 s: **46.5**（破片 0、GC0 1）: Weapons 40.0・SweepRun 32.3・RunCut 31.6・ContactOther 21.7・KernelPrepare 21.4・KernelPrepareMiss 15.1・WeaponClash 14.0・ContactClash 10.8・KernelBlow 10.0・Bepu 3.6・KernelBlowMiss 3.3・ClashPush 3.0・Control 2.2・ContactRepass 2.0・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 0.9・Perception 0.8・MayTouch 0.7・FighterStanding 0.7・RunMass 0.7・Snap 0.5・SnapFind 0.4・Cut 0.4・FighterSplit 0.4
- 種 2 の 10.35 s: **45.7**（破片 0、GC0 1）: Weapons 41.0・SweepRun 33.2・RunCut 32.3・ContactOther 20.5・KernelPrepare 20.0・KernelPrepareMiss 15.4・WeaponClash 15.4・KernelBlow 12.2・ContactClash 12.1・ClashPush 3.1・ContactSelf 2.6・KernelBlowMiss 2.3・Bepu 1.6・Control 1.6・SweepSetup 1.5・FighterSplit 1.1・DriveFighter 1.0・ApplyControl 1.0・RunMass 0.9・Snap 0.8・SnapFind 0.7・ContactRepass 0.7・FighterStanding 0.7・MayTouch 0.6・SetupRelative 0.3
- 種 2 の 8.00 s: **44.3**（破片 0、GC0 1）: Weapons 39.7・SweepRun 31.1・RunCut 30.6・ContactOther 22.7・KernelPrepare 17.1・WeaponClash 14.3・KernelBlow 13.4・KernelPrepareMiss 11.3・ContactClash 10.1・ClashPush 3.9・Control 1.8・KernelBlowMiss 1.8・Bepu 1.6・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・Snap 0.8・MayTouch 0.7・SnapFind 0.7・FighterStanding 0.7・FighterSplit 0.6・ContactSelf 0.6・RunMass 0.4・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.53 s: **43.9**（破片 0、GC0 1）: Weapons 39.6・SweepRun 32.2・RunCut 31.8・ContactOther 19.7・KernelPrepare 19.5・WeaponClash 17.0・ContactClash 13.9・KernelPrepareMiss 12.9・KernelBlow 12.2・ClashPush 2.9・Bepu 1.8・Control 1.7・KernelBlowMiss 1.6・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 1.0・ContactRepass 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・FighterSplit 0.5・RunMass 0.4

