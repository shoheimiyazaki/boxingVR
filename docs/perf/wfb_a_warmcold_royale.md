## perf royale（2026-12-01 10:58、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 32.2 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.92 | 10.40 | 29.31 | 39.97 | 94.68 | 26.9% | 527 / 0 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.566 | 12.1% | 1.87 | 1.87 | 10.46 |
| 　Perception | 0.271 | 2.1% | 0.40 | 0.40 | 1.52 |
| 　BotRead | 0.276 | 2.1% | 0.25 | 0.25 | 8.76 |
| 　BotPerceive | 0.048 | 0.4% | 0.03 | 0.03 | 0.56 |
| 　BotRead2 | 0.043 | 0.3% | 0.05 | 0.05 | 2.30 |
| 　BotChoose | 0.016 | 0.1% | 0.01 | 0.01 | 7.77 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.82 |
| 　DriveFighter | 0.916 | 7.1% | 1.03 | 1.03 | 9.86 |
| 　ApplyControl | 0.884 | 6.8% | 0.97 | 0.97 | 9.83 |
| 　FighterStamina | 0.147 | 1.1% | 0.17 | 0.17 | 0.58 |
| 　FighterStanding | 0.577 | 4.5% | 0.68 | 0.68 | 2.41 |
| 　FighterDown | 0.046 | 0.4% | 0.00 | 0.00 | 9.04 |
| 　ControlTail | 0.050 | 0.4% | 0.10 | 0.10 | 2.92 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 0.46 |
| 　Remember | 0.027 | 0.2% | 0.02 | 0.02 | 0.42 |
| Bepu | 1.393 | 10.8% | 1.98 | 1.98 | 14.29 |
| CanvasImpacts | 0.024 | 0.2% | 0.03 | 0.03 | 0.42 |
| FistHits | 0.010 | 0.1% | 0.02 | 0.02 | 0.43 |
| Weapons | 9.573 | 74.1% | 41.88 | 41.88 | 89.81 |
| 　MayTouch | 0.527 | 4.1% | 0.69 | 0.69 | 0.89 |
| 　SweepSetup | 0.400 | 3.1% | 1.46 | 1.46 | 7.34 |
| 　SetupRelative | 0.113 | 0.9% | 0.29 | 0.29 | 0.39 |
| 　SetupFar | 0.070 | 0.5% | 0.22 | 0.22 | 0.31 |
| 　SweepRun | 6.554 | 50.7% | 34.18 | 34.18 | 75.49 |
| 　RunCut | 6.458 | 50.0% | 33.60 | 33.60 | 74.89 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.074 | 0.6% | 0.51 | 0.51 | 1.47 |
| 　Snap | 0.184 | 1.4% | 0.65 | 0.65 | 8.79 |
| 　SnapStiffness | 0.036 | 0.3% | 0.12 | 0.12 | 8.56 |
| 　SnapFind | 0.144 | 1.1% | 0.52 | 0.52 | 0.79 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.06 |
| 　Bend | 0.020 | 0.2% | 0.08 | 0.08 | 0.39 |
| 　Cut | 0.082 | 0.6% | 0.98 | 0.98 | 14.28 |
| 　Debris | 0.012 | 0.1% | 0.06 | 0.06 | 3.01 |
| 　WeaponClash | 2.628 | 20.3% | 14.00 | 14.00 | 52.34 |
| 　ClashAfter | 0.007 | 0.1% | 0.03 | 0.03 | 3.32 |
| 　ClashPush | 0.861 | 6.7% | 2.65 | 2.65 | 3.55 |
| 　ContactSelf | 1.362 | 10.5% | 2.16 | 2.16 | 34.27 |
| 　ContactOther | 3.964 | 30.7% | 21.98 | 21.98 | 40.64 |
| 　ContactRepass | 0.270 | 2.1% | 1.07 | 1.07 | 2.83 |
| 　ContactClash | 1.642 | 12.7% | 11.16 | 11.16 | 49.07 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.44 |
| Kicks | 0.054 | 0.4% | 0.39 | 0.39 | 4.84 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.128 | 1.0% | 0.50 | 0.50 | 9.53 |
| After | 0.018 | 0.1% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.081 | 0.6% | 0.17 | 0.17 | 0.64 |
| 　PostDebris | 0.067 | 0.5% | 0.15 | 0.15 | 0.61 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.27 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.009 | 0.1% | 0.01 | 0.01 | 0.48 |
| 　KernelPrepare | 3.852 | 29.8% | 18.65 | 18.65 | 27.25 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.22 |
| 　KernelBlow | 2.575 | 19.9% | 14.82 | 14.82 | 48.31 |
| 　FinishReplay | 0.005 | 0.0% | 0.03 | 0.03 | 0.33 |
| 　KernelPrepareMiss | 3.104 | 24.0% | 13.56 | 13.56 | 21.40 |
| 　KernelBlowMiss | 0.495 | 3.8% | 2.78 | 2.78 | 10.45 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 4.9 | 3.5 / 3.2 | 2% | 1.362 / 2.16 | 6% |
| 相手の体（最初の掃き） | 212.8 / 242.6 | 28.3 / 115.4 | 66% | 3.964 / 21.98 | 60% |
| 掃き直し（2 回目以降） | 9.4 / 26.0 | 3.5 / 10.9 | 6% | 0.270 / 1.07 | 3% |
| 武器どうし | 186.3 / 217.7 | 11.1 / 44.9 | 26% | 1.642 / 11.16 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 176、Candidates 52911 / 268329、ScanSamples 454 / 2408、ChunksTested 916 / 4470、BridgeCells 0 / 0、FilledRebuildCells 1709 / 35972、BeamRebuildCells 460 / 1204、DistanceRebuildCells 535 / 7148、ChunksCleared 1113 / 4654、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 115、NearSweepsRepass 3 / 11、NearSweepsClash 11 / 45、CallsSelf 5 / 5、CallsOther 213 / 243、CallsRepass 9 / 26、CallsClash 186 / 218

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **94.7**（破片 0、GC0 0）: Weapons 89.8・SweepRun 75.5・RunCut 74.9・WeaponClash 52.3・ContactClash 49.1・KernelBlow 48.3・ContactOther 33.6・KernelPrepare 26.3・KernelPrepareMiss 19.0・KernelBlowMiss 10.4・SweepSetup 7.3・ClashPush 2.9・Control 1.8・Bepu 1.7・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 0.9・SnapFind 0.7・MayTouch 0.7・FighterSplit 0.7・FighterStanding 0.7・ContactSelf 0.6・RunMass 0.5・SnapStiffness 0.5・Perception 0.4・Disconnect 0.4・Cut 0.4・SetupRelative 0.3・SetupFar 0.3
- 種 2 の 10.40 s: **70.2**（破片 0、GC0 1）: Weapons 66.0・SweepRun 58.1・RunCut 57.5・ContactOther 40.6・KernelBlow 30.0・KernelPrepare 27.2・KernelPrepareMiss 21.4・WeaponClash 20.1・ContactClash 17.0・KernelBlowMiss 8.2・ClashPush 2.8・ContactRepass 2.0・Control 1.9・Bepu 1.6・SweepSetup 1.5・DriveFighter 1.0・ApplyControl 0.9・ContactSelf 0.9・MayTouch 0.7・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・Perception 0.6・RunMass 0.5・Cut 0.5・FighterSplit 0.4・SetupRelative 0.3
- 種 2 の 10.42 s: **55.4**（破片 0、GC0 0）: Weapons 50.6・SweepRun 43.4・RunCut 42.5・ContactOther 28.4・KernelPrepare 23.5・KernelBlow 18.9・WeaponClash 17.7・KernelPrepareMiss 17.0・ContactClash 14.7・KernelBlowMiss 5.4・ClashPush 2.8・Control 2.1・Bepu 1.9・ContactRepass 1.8・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・RunMass 0.8・Perception 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.5・SetupRelative 0.3・Cut 0.3
- 種 2 の 10.43 s: **55.2**（破片 0、GC0 0）: Weapons 51.0・SweepRun 44.0・RunCut 42.8・ContactOther 30.6・KernelPrepare 25.0・KernelPrepareMiss 19.9・KernelBlow 17.7・WeaponClash 16.1・ContactClash 13.3・KernelBlowMiss 4.8・ClashPush 2.7・ContactRepass 2.1・Control 2.1・Bepu 1.6・RunMass 1.1・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.6・SnapFind 0.5・Cut 0.4・SetupRelative 0.3
- 種 2 の 10.37 s: **48.8**（破片 0、GC0 0）: Weapons 44.5・SweepRun 36.1・RunCut 35.7・KernelPrepare 25.4・ContactOther 21.3・KernelPrepareMiss 20.2・WeaponClash 17.9・ContactClash 14.5・KernelBlow 10.2・ClashPush 3.2・KernelBlowMiss 3.1・ContactRepass 1.9・Bepu 1.8・Control 1.7・SweepSetup 1.2・DriveFighter 1.1・ApplyControl 1.1・MayTouch 0.8・Snap 0.8・FighterStanding 0.7・ContactSelf 0.7・SnapFind 0.7・FighterSplit 0.5・Cut 0.5・SetupRelative 0.4・RunMass 0.3
- 種 2 の 10.45 s: **46.1**（破片 0、GC0 1）: Weapons 41.9・SweepRun 34.2・RunCut 33.8・ContactOther 25.2・KernelPrepare 23.0・KernelPrepareMiss 17.0・WeaponClash 12.6・KernelBlow 10.7・ContactClash 9.7・KernelBlowMiss 3.9・ClashPush 2.8・SweepSetup 2.0・Control 2.0・ContactRepass 1.9・Bepu 1.7・DriveFighter 1.0・ApplyControl 0.9・Perception 0.7・FighterStanding 0.7・MayTouch 0.6・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 10.35 s: **45.2**（破片 0、GC0 1）: Weapons 40.6・SweepRun 33.0・RunCut 32.1・ContactOther 20.1・KernelPrepare 19.9・WeaponClash 15.4・KernelPrepareMiss 15.3・ContactClash 12.3・KernelBlow 12.1・ClashPush 2.9・ContactSelf 2.5・KernelBlowMiss 2.3・Bepu 1.6・Control 1.6・SweepSetup 1.4・FighterSplit 1.1・DriveFighter 1.0・ApplyControl 0.9・RunMass 0.8・Snap 0.8・SnapFind 0.7・ContactRepass 0.7・FighterStanding 0.6・MayTouch 0.6・SetupRelative 0.3
- 種 1 の 11.83 s: **44.5**（破片 1、GC0 0）: Weapons 41.1・SweepRun 38.7・RunCut 37.8・KernelBlow 35.6・ContactSelf 34.3・ContactOther 4.8・KernelPrepare 2.2・KernelPrepareMiss 1.3・Control 1.3・Bepu 1.2・KernelBlowMiss 1.1・RunMass 0.8・DriveFighter 0.8・ApplyControl 0.8・FighterSplit 0.8・WeaponClash 0.5・FighterStanding 0.5・MayTouch 0.5・ClashPush 0.4・Snap 0.3
- 種 2 の 7.70 s: **43.4**（破片 0、GC0 0）: Weapons 36.9・SweepRun 30.8・RunCut 29.3・ContactOther 25.1・KernelBlow 16.0・KernelPrepare 13.1・KernelPrepareMiss 10.3・WeaponClash 7.9・ContactClash 5.9・FighterSplit 2.3・Control 2.0・ClashPush 1.8・Bepu 1.6・RunMass 1.5・DriveFighter 1.0・SweepSetup 1.0・KernelBlowMiss 1.0・ApplyControl 1.0・ContactRepass 1.0・ContactSelf 0.8・MayTouch 0.8・Snap 0.8・FighterStanding 0.7・SnapFind 0.7・Perception 0.4・Kicks 0.3
- 種 2 の 10.47 s: **43.4**（破片 0、GC0 0）: Weapons 38.9・SweepRun 32.3・RunCut 31.5・KernelPrepare 21.4・ContactOther 21.0・KernelPrepareMiss 15.1・WeaponClash 13.8・ContactClash 10.8・KernelBlow 10.0・KernelBlowMiss 3.2・ClashPush 2.8・Control 2.1・ContactRepass 2.0・Bepu 1.7・DriveFighter 0.9・SweepSetup 0.9・ApplyControl 0.9・Perception 0.8・MayTouch 0.7・RunMass 0.7・FighterStanding 0.6・Snap 0.5・SnapFind 0.4・FighterSplit 0.3・Cut 0.3

