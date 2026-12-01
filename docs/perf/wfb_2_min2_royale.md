## perf royale（2026-12-01 09:40、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 31.9 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.85 | 10.39 | 29.45 | 40.11 | 93.86 | 26.8% | 527 / 6 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.545 | 12.0% | 1.87 | 1.87 | 10.95 |
| 　Perception | 0.268 | 2.1% | 0.40 | 0.40 | 1.82 |
| 　BotRead | 0.265 | 2.1% | 0.23 | 0.23 | 9.50 |
| 　BotPerceive | 0.049 | 0.4% | 0.03 | 0.03 | 1.37 |
| 　BotRead2 | 0.036 | 0.3% | 0.04 | 0.04 | 2.35 |
| 　BotChoose | 0.015 | 0.1% | 0.01 | 0.01 | 7.94 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.82 |
| 　DriveFighter | 0.908 | 7.1% | 1.02 | 1.02 | 10.37 |
| 　ApplyControl | 0.877 | 6.8% | 0.97 | 0.97 | 10.33 |
| 　FighterStamina | 0.144 | 1.1% | 0.16 | 0.16 | 0.61 |
| 　FighterStanding | 0.577 | 4.5% | 0.68 | 0.68 | 2.06 |
| 　FighterDown | 0.046 | 0.4% | 0.00 | 0.00 | 9.49 |
| 　ControlTail | 0.051 | 0.4% | 0.11 | 0.11 | 2.89 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 0.46 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.11 |
| Bepu | 1.379 | 10.7% | 1.99 | 1.99 | 13.72 |
| CanvasImpacts | 0.024 | 0.2% | 0.03 | 0.03 | 0.47 |
| FistHits | 0.009 | 0.1% | 0.02 | 0.02 | 0.45 |
| Weapons | 9.550 | 74.3% | 42.04 | 42.04 | 88.99 |
| 　MayTouch | 0.521 | 4.1% | 0.68 | 0.68 | 0.97 |
| 　SweepSetup | 0.395 | 3.1% | 1.50 | 1.50 | 7.24 |
| 　SetupRelative | 0.113 | 0.9% | 0.29 | 0.29 | 0.35 |
| 　SetupFar | 0.068 | 0.5% | 0.22 | 0.22 | 0.27 |
| 　SweepRun | 6.502 | 50.6% | 33.87 | 33.87 | 74.91 |
| 　RunCut | 6.408 | 49.9% | 33.33 | 33.33 | 74.34 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.074 | 0.6% | 0.48 | 0.48 | 1.38 |
| 　Snap | 0.176 | 1.4% | 0.69 | 0.69 | 9.09 |
| 　SnapStiffness | 0.034 | 0.3% | 0.14 | 0.14 | 8.81 |
| 　SnapFind | 0.138 | 1.1% | 0.54 | 0.54 | 0.83 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.53 |
| 　Bend | 0.020 | 0.2% | 0.09 | 0.09 | 0.65 |
| 　Cut | 0.083 | 0.6% | 0.98 | 0.98 | 14.25 |
| 　Debris | 0.011 | 0.1% | 0.06 | 0.06 | 2.80 |
| 　WeaponClash | 2.640 | 20.5% | 14.38 | 14.38 | 51.85 |
| 　ClashAfter | 0.007 | 0.1% | 0.02 | 0.02 | 3.13 |
| 　ClashPush | 0.898 | 7.0% | 2.92 | 2.92 | 4.14 |
| 　ContactSelf | 1.351 | 10.5% | 2.07 | 2.07 | 33.15 |
| 　ContactOther | 3.940 | 30.7% | 21.96 | 21.96 | 40.71 |
| 　ContactRepass | 0.267 | 2.1% | 0.97 | 0.97 | 2.67 |
| 　ContactClash | 1.618 | 12.6% | 11.27 | 11.27 | 48.54 |
| Disconnect | 0.006 | 0.0% | 0.04 | 0.04 | 0.38 |
| Kicks | 0.052 | 0.4% | 0.27 | 0.27 | 4.51 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.28 |
| FighterSplit | 0.119 | 0.9% | 0.40 | 0.40 | 9.29 |
| After | 0.017 | 0.1% | 0.02 | 0.02 | 0.38 |
| PostStep | 0.080 | 0.6% | 0.16 | 0.16 | 0.60 |
| 　PostDebris | 0.066 | 0.5% | 0.15 | 0.15 | 0.58 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.36 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.30 |
| 　KernelPrepare | 3.813 | 29.7% | 18.60 | 18.60 | 26.86 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.23 |
| 　KernelBlow | 2.563 | 19.9% | 14.60 | 14.60 | 48.03 |
| 　FinishReplay | 0.005 | 0.0% | 0.03 | 0.03 | 0.31 |
| 　KernelPrepareMiss | 3.069 | 23.9% | 13.21 | 13.21 | 21.14 |
| 　KernelBlowMiss | 0.489 | 3.8% | 2.82 | 2.82 | 10.43 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 4.9 | 3.5 / 3.2 | 2% | 1.351 / 2.07 | 6% |
| 相手の体（最初の掃き） | 212.8 / 243.3 | 28.3 / 117.5 | 67% | 3.940 / 21.96 | 61% |
| 掃き直し（2 回目以降） | 9.4 / 25.2 | 3.5 / 9.2 | 5% | 0.267 / 0.97 | 3% |
| 武器どうし | 186.3 / 218.5 | 11.1 / 44.7 | 26% | 1.618 / 11.27 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 176、Candidates 52911 / 269764、ScanSamples 454 / 2499、ChunksTested 916 / 4344、BridgeCells 0 / 0、FilledRebuildCells 1709 / 31742、BeamRebuildCells 460 / 1443、DistanceRebuildCells 535 / 6755、ChunksCleared 1113 / 4310、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 118、NearSweepsRepass 3 / 9、NearSweepsClash 11 / 45、CallsSelf 5 / 5、CallsOther 213 / 243、CallsRepass 9 / 25、CallsClash 186 / 218

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **93.9**（破片 0、GC0 0）: Weapons 89.0・SweepRun 74.9・RunCut 74.3・WeaponClash 51.9・ContactClash 48.5・KernelBlow 48.0・ContactOther 33.4・KernelPrepare 26.0・KernelPrepareMiss 18.8・KernelBlowMiss 10.4・SweepSetup 7.2・ClashPush 3.0・Control 1.8・Bepu 1.8・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 0.9・SnapFind 0.7・MayTouch 0.7・FighterStanding 0.7・FighterSplit 0.6・ContactSelf 0.6・Perception 0.5・RunMass 0.5・SnapStiffness 0.4・Disconnect 0.4・Cut 0.3・SetupRelative 0.3
- 種 2 の 10.40 s: **70.2**（破片 0、GC0 1）: Weapons 66.0・SweepRun 57.9・RunCut 57.2・ContactOther 40.7・KernelBlow 30.2・KernelPrepare 26.9・KernelPrepareMiss 21.1・WeaponClash 20.1・ContactClash 16.8・KernelBlowMiss 8.3・ClashPush 3.1・ContactRepass 2.0・Control 1.9・Bepu 1.7・SweepSetup 1.2・DriveFighter 1.0・ApplyControl 0.9・ContactSelf 0.9・Snap 0.7・MayTouch 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・Perception 0.6・Cut 0.5・SetupRelative 0.3・FighterSplit 0.3
- 種 2 の 10.43 s: **55.1**（破片 0、GC0 0）: Weapons 50.9・SweepRun 43.7・RunCut 42.5・ContactOther 30.4・KernelPrepare 24.7・KernelPrepareMiss 19.6・KernelBlow 17.6・WeaponClash 16.1・ContactClash 13.1・KernelBlowMiss 4.7・ClashPush 2.8・Control 2.1・ContactRepass 2.1・Bepu 1.6・RunMass 1.1・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 1.0・Perception 0.8・FighterStanding 0.7・Snap 0.7・MayTouch 0.7・SnapFind 0.5・Cut 0.5・SetupRelative 0.3
- 種 2 の 10.42 s: **54.3**（破片 0、GC0 0）: Weapons 49.6・SweepRun 42.7・RunCut 41.8・ContactOther 27.7・KernelPrepare 23.0・KernelBlow 18.6・WeaponClash 17.6・KernelPrepareMiss 16.7・ContactClash 14.7・KernelBlowMiss 5.3・ClashPush 2.8・Control 2.1・Bepu 1.9・ContactRepass 1.8・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・RunMass 0.8・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4・SetupRelative 0.3
- 種 2 の 10.37 s: **48.3**（破片 0、GC0 0）: Weapons 44.0・SweepRun 35.9・RunCut 35.5・KernelPrepare 25.2・ContactOther 20.7・KernelPrepareMiss 20.1・WeaponClash 18.5・ContactClash 14.9・KernelBlow 10.1・ClashPush 3.4・KernelBlowMiss 3.1・ContactRepass 1.9・Bepu 1.8・Control 1.7・DriveFighter 1.1・SweepSetup 1.1・ApplyControl 1.1・FighterStanding 0.8・MayTouch 0.8・Snap 0.7・SnapFind 0.6・ContactSelf 0.6・FighterSplit 0.5・Cut 0.4・SetupRelative 0.4・RunMass 0.3
- 種 2 の 10.45 s: **48.3**（破片 0、GC0 1）: Weapons 44.2・SweepRun 35.3・RunCut 35.0・ContactOther 26.4・KernelPrepare 23.4・KernelPrepareMiss 17.3・WeaponClash 13.5・KernelBlow 11.4・ContactClash 10.1・KernelBlowMiss 4.2・ClashPush 3.2・SweepSetup 2.5・ContactRepass 2.0・Control 1.9・Bepu 1.6・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・Perception 0.7・FighterStanding 0.7・Snap 0.5・Cut 0.4・SnapFind 0.4・SetupRelative 0.3
- 種 2 の 10.35 s: **44.8**（破片 0、GC0 1）: Weapons 40.5・SweepRun 32.9・RunCut 32.0・ContactOther 19.9・KernelPrepare 19.8・WeaponClash 15.6・KernelPrepareMiss 15.3・ContactClash 12.3・KernelBlow 12.0・ClashPush 3.1・ContactSelf 2.5・KernelBlowMiss 2.3・Bepu 1.6・Control 1.6・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 0.9・FighterSplit 0.9・RunMass 0.8・Snap 0.8・SnapFind 0.7・FighterStanding 0.7・ContactRepass 0.6・MayTouch 0.6
- 種 2 の 8.00 s: **43.5**（破片 0、GC0 0）: Weapons 39.2・SweepRun 30.9・RunCut 30.5・ContactOther 22.0・KernelPrepare 16.8・WeaponClash 14.4・KernelBlow 13.5・KernelPrepareMiss 10.9・ContactClash 10.2・ClashPush 3.9・Control 1.7・KernelBlowMiss 1.7・Bepu 1.7・DriveFighter 1.0・ApplyControl 0.9・SweepSetup 0.9・Snap 0.9・ContactSelf 0.8・MayTouch 0.7・SnapFind 0.7・FighterStanding 0.7・FighterSplit 0.5・RunMass 0.4・Cut 0.3・SetupRelative 0.3
- 種 1 の 11.83 s: **43.2**（破片 1、GC0 0）: Weapons 39.8・SweepRun 37.4・RunCut 36.6・KernelBlow 34.6・ContactSelf 33.1・ContactOther 4.6・KernelPrepare 2.0・Control 1.3・KernelPrepareMiss 1.3・Bepu 1.2・KernelBlowMiss 0.9・DriveFighter 0.8・ApplyControl 0.8・RunMass 0.8・FighterSplit 0.7・WeaponClash 0.6・FighterStanding 0.5・MayTouch 0.5・ClashPush 0.4
- 種 2 の 7.93 s: **43.1**（破片 0、GC0 0）: Weapons 38.2・SweepRun 30.2・RunCut 29.6・ContactOther 21.7・KernelPrepare 17.5・WeaponClash 12.8・KernelBlow 12.0・KernelPrepareMiss 11.8・ContactClash 9.0・ClashPush 3.6・Control 2.1・Bepu 1.7・KernelBlowMiss 1.4・DriveFighter 1.1・ApplyControl 1.0・SweepSetup 1.0・ContactSelf 0.9・MayTouch 0.8・FighterStanding 0.7・Snap 0.7・ContactRepass 0.7・SnapFind 0.6・RunMass 0.5・FighterSplit 0.5・Perception 0.4・SetupRelative 0.3・Kicks 0.3

