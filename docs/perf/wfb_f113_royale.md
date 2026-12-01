## perf royale（2026-12-01 17:52、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 54.7 s。物理 113・判断 78。
チェックサム（計測あり）: c9af96fc8669a1 853aab1ce435b56c / 計測なし: c9af96fc8669a1 853aab1ce435b56c（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 11.20 | 10.19 | 21.12 | 26.95 | 48.13 | 13.7% | 902 / 2 |
| 飛んでいる破片の数（描画の粒） | 410 | 340 | 1085 | 1250 | 1325 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.640 | 14.6% | 1.83 | 1.86 | 5.12 |
| 　Perception | 0.252 | 2.2% | 0.27 | 0.27 | 1.51 |
| 　BotRead | 0.252 | 2.2% | 0.38 | 0.41 | 0.99 |
| 　BotPerceive | 0.070 | 0.6% | 0.09 | 0.10 | 0.84 |
| 　BotRead2 | 0.039 | 0.4% | 0.05 | 0.04 | 0.64 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　BotExecute | 0.011 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　DriveFighter | 0.999 | 8.9% | 1.03 | 1.03 | 3.99 |
| 　ApplyControl | 0.946 | 8.4% | 0.98 | 0.99 | 2.28 |
| 　FighterStamina | 0.148 | 1.3% | 0.15 | 0.15 | 1.45 |
| 　FighterStanding | 0.572 | 5.1% | 0.63 | 0.62 | 1.14 |
| 　FighterDown | 0.111 | 1.0% | 0.07 | 0.08 | 0.45 |
| 　ControlTail | 0.091 | 0.8% | 0.06 | 0.06 | 2.21 |
| PreBepu | 0.063 | 0.6% | 0.07 | 0.07 | 0.48 |
| 　Remember | 0.035 | 0.3% | 0.04 | 0.04 | 0.36 |
| Bepu | 1.588 | 14.2% | 1.84 | 1.89 | 3.32 |
| CanvasImpacts | 0.027 | 0.2% | 0.03 | 0.03 | 0.60 |
| FistHits | 0.013 | 0.1% | 0.02 | 0.02 | 0.52 |
| Weapons | 6.963 | 62.1% | 25.67 | 27.74 | 42.57 |
| 　MayTouch | 0.490 | 4.4% | 0.51 | 0.50 | 0.86 |
| 　SweepSetup | 0.339 | 3.0% | 0.77 | 0.80 | 2.43 |
| 　SetupRelative | 0.095 | 0.9% | 0.19 | 0.20 | 0.38 |
| 　SetupFar | 0.069 | 0.6% | 0.15 | 0.16 | 0.20 |
| 　SweepRun | 4.721 | 42.1% | 21.22 | 23.22 | 39.71 |
| 　RunCut | 4.673 | 41.7% | 21.05 | 23.04 | 39.38 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.032 | 0.3% | 0.12 | 0.13 | 0.79 |
| 　Snap | 0.101 | 0.9% | 0.28 | 0.27 | 1.56 |
| 　SnapStiffness | 0.017 | 0.2% | 0.05 | 0.05 | 0.80 |
| 　SnapFind | 0.081 | 0.7% | 0.21 | 0.21 | 0.76 |
| 　SnapSplit | 0.001 | 0.0% | 0.01 | 0.00 | 0.86 |
| 　Bend | 0.021 | 0.2% | 0.07 | 0.07 | 0.79 |
| 　Cut | 0.056 | 0.5% | 0.24 | 0.24 | 1.23 |
| 　Debris | 0.005 | 0.0% | 0.03 | 0.03 | 0.15 |
| 　WeaponClash | 2.018 | 18.0% | 8.22 | 8.88 | 19.58 |
| 　ClashAfter | 0.003 | 0.0% | 0.02 | 0.02 | 1.04 |
| 　ClashPush | 0.863 | 7.7% | 2.33 | 2.53 | 4.18 |
| 　ContactSelf | 0.802 | 7.2% | 1.70 | 1.71 | 12.02 |
| 　ContactOther | 2.655 | 23.7% | 13.57 | 15.19 | 26.05 |
| 　ContactRepass | 0.197 | 1.8% | 0.57 | 0.40 | 7.30 |
| 　ContactClash | 1.014 | 9.0% | 5.73 | 6.19 | 17.95 |
| Disconnect | 0.007 | 0.1% | 0.04 | 0.04 | 0.43 |
| Kicks | 0.724 | 6.5% | 1.02 | 1.10 | 13.68 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.36 |
| FighterSplit | 0.090 | 0.8% | 0.19 | 0.19 | 1.31 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.04 |
| PostStep | 0.065 | 0.6% | 0.12 | 0.13 | 0.74 |
| 　PostDebris | 0.048 | 0.4% | 0.10 | 0.10 | 0.19 |
| 　PostWounds | 0.002 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.011 | 0.1% | 0.02 | 0.02 | 0.69 |
| 　KernelPrepare | 3.028 | 27.0% | 13.38 | 14.72 | 17.74 |
| 　KernelPose | 0.010 | 0.1% | 0.04 | 0.04 | 0.09 |
| 　KernelBlow | 1.617 | 14.4% | 7.58 | 8.23 | 24.22 |
| 　FinishReplay | 0.003 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　KernelPrepareMiss | 2.545 | 22.7% | 10.78 | 11.83 | 15.77 |
| 　KernelBlowMiss | 0.390 | 3.5% | 1.87 | 1.81 | 13.60 |
| 　CacheFilled | 0.007 | 0.1% | 0.05 | 0.04 | 1.14 |
| 　CacheDistance | 0.008 | 0.1% | 0.04 | 0.07 | 1.55 |
| 　CacheBeam | 0.007 | 0.1% | 0.04 | 0.04 | 0.79 |
| 　BlowOverlap | 0.089 | 0.8% | 0.66 | 0.81 | 4.01 |
| 　BlowGive | 0.004 | 0.0% | 0.03 | 0.03 | 0.31 |
| 　BlowPatch | 0.297 | 2.6% | 2.20 | 2.64 | 11.15 |
| 　BlowStep | 0.035 | 0.3% | 0.22 | 0.26 | 1.74 |
| 　BlowFinish | 0.071 | 0.6% | 0.23 | 0.25 | 1.27 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.6 / 4.8 | 2.9 / 3.7 | 3% | 0.802 / 1.71 | 7% |
| 相手の体（最初の掃き） | 210.8 / 190.5 | 25.0 / 80.3 | 67% | 2.655 / 15.19 | 65% |
| 掃き直し（2 回目以降） | 5.8 / 9.1 | 2.6 / 4.8 | 4% | 0.197 / 0.40 | 2% |
| 武器どうし | 279.9 / 220.9 | 8.5 / 30.3 | 25% | 1.014 / 6.19 | 26% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 44 / 121、Candidates 45245 / 177150、ScanSamples 376 / 1649、ChunksTested 636 / 2513、BridgeCells 0 / 0、FilledRebuildCells 678 / 4695、BeamRebuildCells 214 / 382、DistanceRebuildCells 442 / 1761、ChunksCleared 733 / 2677、NearSweepsSelf 3 / 4、NearSweepsOther 25 / 77、NearSweepsRepass 3 / 6、NearSweepsClash 9 / 29、CallsSelf 4 / 5、CallsOther 211 / 193、CallsRepass 6 / 11、CallsClash 280 / 224、SweepSamples 358 / 1672、RunSamples 16 / 92

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.73 s: **48.1**（破片 1、GC0 0）: Weapons 42.6・SweepRun 39.7・RunCut 39.4・ContactOther 26.0・KernelBlow 24.2・KernelPrepare 15.0・WeaponClash 12.7・ContactClash 11.5・KernelPrepareMiss 9.3・BlowPatch 8.4・KernelBlowMiss 4.1・BlowOverlap 4.0・ContactSelf 2.2・Control 2.0・BlowStep 1.7・Bepu 1.4・Kicks 1.4・BlowFinish 1.3・DriveFighter 1.1・ApplyControl 1.1・ClashPush 1.0・FighterStanding 0.7・MayTouch 0.6・SweepSetup 0.5・FighterSplit 0.5・BotRead 0.3・Snap 0.3
- 種 1 の 38.98 s: **39.2**（破片 4、GC0 0）: SweepRun 30.7・RunCut 30.3・Weapons 23.9・ContactOther 20.8・KernelBlow 19.0・KernelPrepare 11.3・Kicks 10.2・KernelPrepareMiss 9.5・BlowPatch 9.2・BlowOverlap 3.1・Bepu 2.4・KernelBlowMiss 2.1・Control 2.0・DriveFighter 1.2・WeaponClash 1.1・ApplyControl 1.1・BlowStep 0.9・MayTouch 0.7・FighterStanding 0.5・ContactClash 0.5・SweepSetup 0.5・FighterSplit 0.4・ClashPush 0.4
- 種 1 の 33.17 s: **35.9**（破片 4、GC0 0）: SweepRun 28.1・RunCut 27.8・Weapons 27.5・ContactOther 23.8・KernelBlow 21.0・BlowPatch 11.2・KernelPrepare 6.7・KernelPrepareMiss 6.1・Kicks 3.7・KernelBlowMiss 3.6・BlowOverlap 3.5・Bepu 2.3・WeaponClash 2.2・Control 1.9・ContactClash 1.3・DriveFighter 1.1・ApplyControl 1.1・BlowStep 0.7・ClashPush 0.7・MayTouch 0.6・FighterStanding 0.5・SweepSetup 0.4・FighterSplit 0.4
- 種 2 の 7.95 s: **35.0**（破片 0、GC0 1）: Weapons 30.6・SweepRun 24.0・RunCut 23.9・KernelPrepare 16.7・ContactOther 16.1・KernelPrepareMiss 13.7・WeaponClash 11.8・ContactClash 8.3・KernelBlow 7.1・ClashPush 3.3・KernelBlowMiss 2.3・BlowPatch 2.0・Bepu 2.0・Control 1.9・SweepSetup 1.1・DriveFighter 0.9・ApplyControl 0.9・ContactSelf 0.9・BotRead 0.7・FighterStanding 0.7・MayTouch 0.4・BlowOverlap 0.4
- 種 2 の 7.72 s: **33.9**（破片 0、GC0 0）: Weapons 29.0・SweepRun 22.5・RunCut 22.4・KernelPrepare 17.3・ContactOther 16.8・KernelPrepareMiss 13.1・WeaponClash 9.6・ContactClash 6.7・KernelBlow 5.0・ClashPush 2.6・Control 2.1・Bepu 2.0・SweepSetup 1.5・DriveFighter 1.1・ContactRepass 1.1・ApplyControl 1.0・KernelBlowMiss 0.9・BlowPatch 0.8・FighterStanding 0.7・BotRead 0.7・CacheFilled 0.5・MayTouch 0.5・Disconnect 0.4・Snap 0.4・SetupRelative 0.4
- 種 2 の 7.98 s: **33.4**（破片 0、GC0 1）: Weapons 29.4・SweepRun 22.7・RunCut 22.6・KernelPrepare 17.7・KernelPrepareMiss 15.7・ContactOther 15.3・WeaponClash 11.4・ContactClash 7.7・KernelBlow 4.8・ClashPush 3.5・KernelBlowMiss 2.0・Bepu 1.9・Control 1.7・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・ContactSelf 0.8・FighterStanding 0.7・BlowPatch 0.5・Cut 0.5・BotRead 0.4・MayTouch 0.4・BlowOverlap 0.4
- 種 2 の 7.97 s: **33.2**（破片 0、GC0 0）: Weapons 28.8・SweepRun 22.3・RunCut 22.2・KernelPrepare 15.4・KernelPrepareMiss 13.6・ContactOther 13.2・WeaponClash 12.2・ContactClash 8.5・KernelBlow 6.7・ClashPush 3.5・Control 2.0・Bepu 2.0・BlowPatch 1.8・KernelBlowMiss 1.8・ContactRepass 1.1・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.8・SweepSetup 0.8・FighterStanding 0.7・BlowOverlap 0.7・BotRead 0.5・MayTouch 0.5・Snap 0.3
- 種 2 の 10.40 s: **33.1**（破片 0、GC0 0）: Weapons 29.0・SweepRun 23.8・RunCut 23.5・KernelPrepare 13.5・KernelPrepareMiss 12.3・ContactOther 9.9・KernelBlow 9.9・ContactSelf 9.6・WeaponClash 7.9・ContactClash 5.1・BlowPatch 4.4・ClashPush 2.6・Bepu 1.7・Control 1.7・KernelBlowMiss 1.4・DriveFighter 0.9・ApplyControl 0.9・BlowOverlap 0.8・SweepSetup 0.6・FighterStanding 0.5・MayTouch 0.4・ContactRepass 0.4・Perception 0.4・Snap 0.4・RunMass 0.3
- 種 2 の 17.08 s: **33.1**（破片 1、GC0 0）: Weapons 28.9・SweepRun 24.8・RunCut 24.2・WeaponClash 13.4・KernelBlow 13.0・ContactOther 12.3・ContactClash 12.0・KernelPrepare 11.1・KernelPrepareMiss 8.3・BlowPatch 5.5・KernelBlowMiss 2.5・Bepu 2.0・ContactSelf 1.6・Control 1.5・ClashPush 1.2・BlowOverlap 1.1・DriveFighter 1.0・ApplyControl 0.9・BlowStep 0.6・RunMass 0.6・SweepSetup 0.5・FighterSplit 0.5・MayTouch 0.5・Snap 0.4・Cut 0.4・FighterDown 0.3・FighterStanding 0.3
- 種 2 の 7.67 s: **32.6**（破片 0、GC0 0）: Weapons 28.8・SweepRun 22.3・RunCut 22.2・ContactOther 18.1・KernelPrepare 16.9・KernelPrepareMiss 12.4・WeaponClash 8.4・ContactClash 5.7・KernelBlow 5.3・ClashPush 2.6・Bepu 1.7・Control 1.6・SweepSetup 1.2・KernelBlowMiss 1.1・DriveFighter 1.0・ApplyControl 0.9・BlowPatch 0.9・FighterStanding 0.7・CacheDistance 0.5・MayTouch 0.5・Cut 0.4・BlowOverlap 0.3・ContactRepass 0.3・BlowFinish 0.3

