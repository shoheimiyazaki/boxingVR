## perf royale（2026-12-01 09:38、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 32.1 s。物理 111・判断 78。
チェックサム（計測あり）: a0e86170d2192347 97f3ff867f969174
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 12.92 | 10.41 | 29.54 | 39.67 | 94.28 | 26.4% | 530 / 7 |
| 飛んでいる破片の数（描画の粒） | 598 | 605 | 1414 | 1612 | 1654 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.551 | 12.0% | 1.89 | 1.89 | 12.66 |
| 　Perception | 0.269 | 2.1% | 0.45 | 0.45 | 1.51 |
| 　BotRead | 0.271 | 2.1% | 0.24 | 0.24 | 8.34 |
| 　BotPerceive | 0.049 | 0.4% | 0.03 | 0.03 | 0.74 |
| 　BotRead2 | 0.040 | 0.3% | 0.05 | 0.05 | 2.37 |
| 　BotChoose | 0.015 | 0.1% | 0.01 | 0.01 | 6.60 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.81 |
| 　DriveFighter | 0.910 | 7.0% | 1.00 | 1.00 | 12.08 |
| 　ApplyControl | 0.879 | 6.8% | 0.95 | 0.95 | 12.05 |
| 　FighterStamina | 0.148 | 1.1% | 0.16 | 0.16 | 2.15 |
| 　FighterStanding | 0.572 | 4.4% | 0.67 | 0.67 | 2.01 |
| 　FighterDown | 0.047 | 0.4% | 0.00 | 0.00 | 11.17 |
| 　ControlTail | 0.049 | 0.4% | 0.11 | 0.11 | 3.22 |
| PreBepu | 0.056 | 0.4% | 0.06 | 0.06 | 0.62 |
| 　Remember | 0.027 | 0.2% | 0.03 | 0.03 | 0.09 |
| Bepu | 1.375 | 10.6% | 1.95 | 1.95 | 13.49 |
| CanvasImpacts | 0.024 | 0.2% | 0.04 | 0.04 | 0.43 |
| FistHits | 0.010 | 0.1% | 0.02 | 0.02 | 0.63 |
| Weapons | 9.618 | 74.4% | 41.70 | 41.70 | 89.43 |
| 　MayTouch | 0.529 | 4.1% | 0.68 | 0.68 | 0.90 |
| 　SweepSetup | 0.393 | 3.0% | 1.43 | 1.43 | 6.86 |
| 　SetupRelative | 0.114 | 0.9% | 0.29 | 0.29 | 0.36 |
| 　SetupFar | 0.068 | 0.5% | 0.21 | 0.21 | 0.28 |
| 　SweepRun | 6.517 | 50.4% | 33.91 | 33.91 | 75.39 |
| 　RunCut | 6.422 | 49.7% | 33.31 | 33.31 | 74.80 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.074 | 0.6% | 0.53 | 0.53 | 1.41 |
| 　Snap | 0.182 | 1.4% | 0.69 | 0.69 | 8.38 |
| 　SnapStiffness | 0.035 | 0.3% | 0.14 | 0.14 | 8.13 |
| 　SnapFind | 0.143 | 1.1% | 0.54 | 0.54 | 0.78 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.27 |
| 　Bend | 0.020 | 0.2% | 0.08 | 0.08 | 0.66 |
| 　Cut | 0.084 | 0.7% | 0.96 | 0.96 | 14.13 |
| 　Debris | 0.012 | 0.1% | 0.06 | 0.06 | 2.88 |
| 　WeaponClash | 2.679 | 20.7% | 14.14 | 14.14 | 52.20 |
| 　ClashAfter | 0.007 | 0.1% | 0.03 | 0.03 | 3.31 |
| 　ClashPush | 0.920 | 7.1% | 2.80 | 2.80 | 4.33 |
| 　ContactSelf | 1.361 | 10.5% | 2.19 | 2.19 | 36.09 |
| 　ContactOther | 3.933 | 30.4% | 21.70 | 21.70 | 41.35 |
| 　ContactRepass | 0.266 | 2.1% | 1.03 | 1.03 | 2.64 |
| 　ContactClash | 1.633 | 12.6% | 11.16 | 11.16 | 48.79 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.44 |
| Kicks | 0.052 | 0.4% | 0.39 | 0.39 | 4.71 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.126 | 1.0% | 0.50 | 0.50 | 8.50 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.37 |
| PostStep | 0.081 | 0.6% | 0.16 | 0.16 | 0.65 |
| 　PostDebris | 0.067 | 0.5% | 0.15 | 0.15 | 0.63 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| 　PostSwings | 0.004 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.33 |
| 　KernelPrepare | 3.806 | 29.4% | 18.30 | 18.30 | 27.41 |
| 　KernelPose | 0.012 | 0.1% | 0.06 | 0.06 | 0.22 |
| 　KernelBlow | 2.584 | 20.0% | 14.88 | 14.88 | 48.46 |
| 　FinishReplay | 0.005 | 0.0% | 0.03 | 0.03 | 0.31 |
| 　KernelPrepareMiss | 3.063 | 23.7% | 13.17 | 13.17 | 21.52 |
| 　KernelBlowMiss | 0.503 | 3.9% | 2.74 | 2.74 | 10.45 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.6 / 5.0 | 3.5 / 3.2 | 2% | 1.361 / 2.19 | 6% |
| 相手の体（最初の掃き） | 212.8 / 243.0 | 28.3 / 114.5 | 66% | 3.933 / 21.70 | 60% |
| 掃き直し（2 回目以降） | 9.4 / 26.0 | 3.5 / 10.2 | 6% | 0.266 / 1.03 | 3% |
| 武器どうし | 186.3 / 218.1 | 11.1 / 45.0 | 26% | 1.633 / 11.16 | 31% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 47 / 175、Candidates 52911 / 266576、ScanSamples 454 / 2373、ChunksTested 916 / 4329、BridgeCells 0 / 0、FilledRebuildCells 1709 / 36672、BeamRebuildCells 460 / 1816、DistanceRebuildCells 535 / 7148、ChunksCleared 1113 / 4385、NearSweepsSelf 4 / 3、NearSweepsOther 28 / 114、NearSweepsRepass 3 / 10、NearSweepsClash 11 / 45、CallsSelf 5 / 5、CallsOther 213 / 243、CallsRepass 9 / 26、CallsClash 186 / 218

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 10.38 s: **94.3**（破片 0、GC0 0）: Weapons 89.4・SweepRun 75.4・RunCut 74.8・WeaponClash 52.2・ContactClash 48.8・KernelBlow 48.5・ContactOther 33.4・KernelPrepare 26.0・KernelPrepareMiss 18.8・KernelBlowMiss 10.5・SweepSetup 6.9・ClashPush 3.1・Control 1.8・Bepu 1.6・Snap 1.2・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 0.9・SnapFind 0.8・MayTouch 0.7・FighterSplit 0.7・FighterStanding 0.6・ContactSelf 0.6・RunMass 0.5・Perception 0.5・SnapStiffness 0.5・Disconnect 0.4・Cut 0.3・SetupRelative 0.3
- 種 2 の 10.40 s: **73.0**（破片 0、GC0 1）: Weapons 67.7・SweepRun 59.5・RunCut 58.8・ContactOther 41.4・KernelBlow 31.1・KernelPrepare 27.4・KernelPrepareMiss 21.5・WeaponClash 20.8・ContactClash 17.5・KernelBlowMiss 8.9・ClashPush 3.1・Control 2.9・ContactRepass 2.0・Bepu 1.7・Perception 1.5・SweepSetup 1.2・DriveFighter 1.1・ApplyControl 1.0・ContactSelf 0.9・MayTouch 0.8・Snap 0.7・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.5・FighterSplit 0.4・SetupRelative 0.4
- 種 2 の 10.43 s: **55.7**（破片 0、GC0 1）: Weapons 51.6・SweepRun 44.0・RunCut 42.8・ContactOther 30.9・KernelPrepare 24.8・KernelPrepareMiss 19.7・KernelBlow 17.8・WeaponClash 16.3・ContactClash 13.2・KernelBlowMiss 4.8・ClashPush 2.9・Control 2.1・ContactRepass 2.1・Bepu 1.6・RunMass 1.1・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.6・SnapFind 0.6・Cut 0.5・SetupRelative 0.3
- 種 2 の 10.42 s: **54.2**（破片 0、GC0 0）: Weapons 49.4・SweepRun 42.5・RunCut 41.6・ContactOther 27.6・KernelPrepare 23.0・KernelBlow 18.4・WeaponClash 17.6・KernelPrepareMiss 16.7・ContactClash 14.6・KernelBlowMiss 5.3・ClashPush 2.8・Control 2.1・Bepu 2.0・ContactRepass 1.8・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・Perception 0.8・RunMass 0.8・MayTouch 0.7・Snap 0.7・FighterStanding 0.6・SnapFind 0.6・ContactSelf 0.5・FighterSplit 0.4・SetupRelative 0.3
- 種 1 の 11.83 s: **47.9**（破片 1、GC0 0）: Weapons 44.0・SweepRun 41.1・RunCut 40.1・KernelBlow 37.8・ContactSelf 36.1・ContactOther 5.4・KernelPrepare 2.3・Control 1.5・KernelPrepareMiss 1.4・Bepu 1.4・KernelBlowMiss 1.2・DriveFighter 1.0・ApplyControl 0.9・FighterSplit 0.9・RunMass 0.9・WeaponClash 0.7・FighterStanding 0.6・MayTouch 0.6・ClashPush 0.5・Snap 0.3
- 種 2 の 10.45 s: **45.7**（破片 0、GC0 0）: Weapons 41.6・SweepRun 34.0・RunCut 33.7・ContactOther 24.9・KernelPrepare 22.8・KernelPrepareMiss 16.9・WeaponClash 12.6・KernelBlow 10.7・ContactClash 9.6・KernelBlowMiss 4.0・ClashPush 2.9・Control 2.0・ContactRepass 1.9・SweepSetup 1.8・Bepu 1.6・DriveFighter 1.0・ApplyControl 0.9・Perception 0.7・MayTouch 0.7・FighterStanding 0.6・Snap 0.5・Cut 0.4・SnapFind 0.4
- 種 2 の 10.37 s: **45.6**（破片 0、GC0 0）: Weapons 41.7・SweepRun 34.3・RunCut 33.9・KernelPrepare 24.4・ContactOther 19.9・KernelPrepareMiss 19.4・WeaponClash 17.3・ContactClash 14.1・KernelBlow 9.4・ClashPush 3.1・KernelBlowMiss 2.9・ContactRepass 1.8・Bepu 1.6・Control 1.5・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・Snap 0.7・MayTouch 0.7・ContactSelf 0.6・FighterStanding 0.6・SnapFind 0.6・Cut 0.5・FighterSplit 0.4・SetupRelative 0.3・RunMass 0.3
- 種 2 の 10.53 s: **45.5**（破片 0、GC0 0）: Weapons 41.4・SweepRun 33.2・RunCut 32.8・ContactOther 20.4・KernelPrepare 19.9・WeaponClash 17.6・ContactClash 14.1・KernelPrepareMiss 13.1・KernelBlow 12.7・ClashPush 3.2・KernelBlowMiss 1.7・Bepu 1.7・Control 1.6・SweepSetup 1.2・ContactRepass 1.0・DriveFighter 1.0・ApplyControl 0.9・Snap 0.9・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.7・FighterSplit 0.5・RunMass 0.3・SetupRelative 0.3
- 種 2 の 10.35 s: **45.1**（破片 0、GC0 1）: Weapons 40.6・SweepRun 32.9・RunCut 32.0・ContactOther 19.8・KernelPrepare 19.8・WeaponClash 15.7・KernelPrepareMiss 15.3・ContactClash 12.3・KernelBlow 12.1・ClashPush 3.2・ContactSelf 2.6・KernelBlowMiss 2.4・Bepu 1.6・Control 1.5・SweepSetup 1.3・FighterSplit 1.0・DriveFighter 0.9・ApplyControl 0.9・RunMass 0.8・Snap 0.8・SnapFind 0.7・MayTouch 0.7・ContactRepass 0.7・FighterStanding 0.6・SetupRelative 0.3
- 種 2 の 10.47 s: **43.4**（破片 0、GC0 1）: Weapons 38.9・SweepRun 32.0・RunCut 31.2・KernelPrepare 21.2・ContactOther 21.1・KernelPrepareMiss 14.9・WeaponClash 13.8・ContactClash 10.7・KernelBlow 9.9・KernelBlowMiss 3.2・ClashPush 3.0・Control 2.1・ContactRepass 2.0・Bepu 1.7・SweepSetup 1.2・DriveFighter 0.9・ApplyControl 0.9・Perception 0.8・RunMass 0.7・MayTouch 0.6・FighterStanding 0.6・Snap 0.5・SnapFind 0.4・Cut 0.3・FighterSplit 0.3

