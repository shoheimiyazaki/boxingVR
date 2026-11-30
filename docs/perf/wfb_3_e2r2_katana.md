## perf katana（2026-12-01 01:19、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.3 s。物理 110・判断 78。
チェックサム（計測あり）: 3dc5124e8f9ecc96 b0c7ebc1cbaf1a44
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.93 | 2.75 | 11.92 | 18.02 | 109.64 | 1.7% | 509 / 2 |
| 飛んでいる破片の数（描画の粒） | 202 | 196 | 556 | 640 | 923 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.571 | 14.5% | 1.77 | 2.43 | 14.11 |
| 　Perception | 0.131 | 3.3% | 0.55 | 0.78 | 10.06 |
| 　BotRead | 0.023 | 0.6% | 0.05 | 0.06 | 1.02 |
| 　DriveFighter | 0.401 | 10.2% | 1.13 | 1.56 | 13.76 |
| 　ApplyControl | 0.375 | 9.5% | 0.69 | 0.71 | 5.54 |
| 　FighterStamina | 0.056 | 1.4% | 0.11 | 0.11 | 0.88 |
| 　FighterStanding | 0.262 | 6.7% | 0.50 | 0.51 | 5.46 |
| 　FighterDown | 0.017 | 0.4% | 0.00 | 0.00 | 3.11 |
| 　ControlTail | 0.013 | 0.3% | 0.03 | 0.03 | 0.48 |
| PreBepu | 0.023 | 0.6% | 0.05 | 0.05 | 0.42 |
| 　Remember | 0.012 | 0.3% | 0.02 | 0.02 | 0.27 |
| Bepu | 0.645 | 16.4% | 1.99 | 2.12 | 15.96 |
| CanvasImpacts | 0.014 | 0.4% | 0.03 | 0.03 | 9.46 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.05 |
| Weapons | 2.553 | 65.0% | 16.64 | 17.91 | 30.23 |
| 　MayTouch | 0.050 | 1.3% | 0.09 | 0.08 | 0.16 |
| 　SweepSetup | 0.178 | 4.5% | 0.74 | 0.94 | 10.05 |
| 　SetupRelative | 0.049 | 1.3% | 0.11 | 0.11 | 0.25 |
| 　SetupFar | 0.029 | 0.7% | 0.10 | 0.10 | 0.25 |
| 　SweepRun | 1.973 | 50.2% | 13.38 | 13.66 | 23.33 |
| 　RunCut | 1.922 | 48.9% | 12.97 | 13.18 | 22.68 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.037 | 0.9% | 0.35 | 0.42 | 2.38 |
| 　Snap | 0.148 | 3.8% | 1.24 | 1.54 | 15.41 |
| 　SnapStiffness | 0.023 | 0.6% | 0.54 | 0.89 | 15.22 |
| 　SnapFind | 0.122 | 3.1% | 0.70 | 0.63 | 1.86 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.56 |
| 　Bend | 0.009 | 0.2% | 0.08 | 0.07 | 1.21 |
| 　Cut | 0.029 | 0.7% | 0.61 | 1.08 | 18.53 |
| 　Debris | 0.006 | 0.1% | 0.12 | 0.18 | 2.42 |
| 　WeaponClash | 0.528 | 13.4% | 5.38 | 5.90 | 16.11 |
| 　ClashAfter | 0.003 | 0.1% | 0.08 | 0.13 | 2.38 |
| 　ClashPush | 0.025 | 0.6% | 0.05 | 0.08 | 1.63 |
| 　ContactSelf | 0.772 | 19.7% | 0.95 | 1.05 | 9.47 |
| 　ContactOther | 0.933 | 23.8% | 8.31 | 8.76 | 20.91 |
| 　ContactRepass | 0.154 | 3.9% | 1.06 | 0.82 | 4.48 |
| 　ContactClash | 0.486 | 12.4% | 5.22 | 5.66 | 16.02 |
| Disconnect | 0.002 | 0.1% | 0.04 | 0.07 | 0.88 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.26 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.42 |
| FighterSplit | 0.054 | 1.4% | 0.40 | 0.54 | 10.53 |
| After | 0.006 | 0.2% | 0.04 | 0.05 | 0.71 |
| PostStep | 0.048 | 1.2% | 2.30 | 4.56 | 108.15 |
| 　PostDebris | 0.023 | 0.6% | 0.04 | 0.04 | 0.21 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.023 | 0.6% | 2.26 | 4.51 | 108.15 |
| 　KernelPrepare | 1.016 | 25.9% | 5.56 | 5.07 | 9.18 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelBlow | 0.893 | 22.7% | 7.34 | 8.04 | 18.34 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 4.41 |
| 　KernelPrepareMiss | 0.794 | 20.2% | 4.29 | 3.88 | 8.02 |
| 　KernelBlowMiss | 0.148 | 3.8% | 0.91 | 0.83 | 2.60 |
| （枠の外） | 0.006 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.8 / 5.1 | 5.0 / 5.2 | 7% | 0.772 / 1.05 | 6% |
| 相手の体（最初の掃き） | 13.9 / 19.0 | 8.0 / 40.8 | 53% | 0.933 / 8.76 | 54% |
| 掃き直し（2 回目以降） | 1.7 / 3.5 | 2.5 / 12.6 | 16% | 0.154 / 0.82 | 5% |
| 武器どうし | 9.3 / 10.9 | 3.6 / 18.5 | 24% | 0.486 / 5.66 | 35% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 19 / 84、Candidates 14237 / 79762、ScanSamples 209 / 1199、ChunksTested 305 / 1472、BridgeCells 0 / 0、FilledRebuildCells 1115 / 41949、BeamRebuildCells 287 / 8460、DistanceRebuildCells 301 / 3614、ChunksCleared 395 / 2699、NearSweepsSelf 5 / 5、NearSweepsOther 8 / 43、NearSweepsRepass 2 / 15、NearSweepsClash 4 / 20、CallsSelf 5 / 5、CallsOther 14 / 20、CallsRepass 2 / 4、CallsClash 9 / 12

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **109.6**（破片 0、GC0 6）: PostStep 108.1・PostRound 108.1・Weapons 0.7・ContactSelf 0.6・Bepu 0.5・SweepRun 0.5・RunCut 0.5
- 種 1 の 12.43 s: **48.9**（破片 2、GC0 0）: Weapons 30.2・Cut 18.5・SweepRun 9.9・RunCut 9.9・Bepu 9.8・Control 8.5・DriveFighter 7.7・ContactOther 6.4・KernelBlow 5.0・KernelPrepare 4.8・KernelPrepareMiss 3.4・WeaponClash 2.0・ContactClash 1.9・ContactSelf 1.9・KernelBlowMiss 1.1・ContactRepass 1.1・ApplyControl 0.8・Perception 0.7・Snap 0.6・SnapFind 0.6・SweepSetup 0.5・FighterStanding 0.5
- 種 1 の 1.82 s: **31.2**（破片 0、GC0 0）: Weapons 18.9・SweepRun 15.5・RunCut 15.1・WeaponClash 10.7・ContactClash 10.5・Bepu 9.6・KernelBlow 9.4・ContactOther 7.4・KernelPrepare 5.6・KernelPrepareMiss 4.5・Snap 2.2・Control 1.3・SnapStiffness 1.2・DriveFighter 1.0・SnapFind 1.0・ApplyControl 1.0・KernelBlowMiss 1.0・FighterStanding 0.7・After 0.7・SweepSetup 0.5・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.3
- 種 1 の 6.13 s: **29.3**（破片 1、GC0 1）: Weapons 18.1・SweepRun 15.9・RunCut 15.2・ContactOther 13.7・KernelBlow 12.0・FighterSplit 6.2・Bepu 3.6・KernelPrepare 3.2・ContactSelf 2.7・KernelPrepareMiss 2.5・Control 1.0・DriveFighter 0.7・ApplyControl 0.7・ContactRepass 0.7・RunMass 0.7・SweepSetup 0.6・KernelBlowMiss 0.5・Snap 0.5・FighterStanding 0.5・WeaponClash 0.4・ContactClash 0.4・SnapFind 0.4・Cut 0.4
- 種 1 の 1.80 s: **27.8**（破片 0、GC0 0）: Weapons 23.5・SweepRun 18.4・RunCut 17.7・WeaponClash 15.0・KernelBlow 12.8・ContactClash 12.5・ContactOther 7.9・KernelPrepare 4.8・KernelPrepareMiss 4.1・Bepu 2.5・Debris 2.4・ClashAfter 2.4・Snap 1.6・Control 1.5・KernelBlowMiss 1.2・DriveFighter 1.1・ApplyControl 1.0・SnapStiffness 1.0・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.3・SweepSetup 0.3・Perception 0.3
- 種 2 の 1.78 s: **26.5**（破片 0、GC0 0）: Weapons 24.7・SweepRun 23.3・RunCut 22.7・ContactOther 20.9・KernelBlow 18.3・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.6・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SweepSetup 0.4・SnapFind 0.3・Perception 0.3
- 種 1 の 12.02 s: **25.6**（破片 1、GC0 0）: Weapons 23.5・WeaponClash 14.6・ContactClash 14.5・SweepRun 13.8・RunCut 13.8・SweepSetup 8.6・KernelBlow 7.7・KernelPrepare 6.0・ContactOther 5.9・KernelPrepareMiss 4.7・KernelBlowMiss 2.0・ContactSelf 1.8・Bepu 1.0・Control 0.8・ContactRepass 0.7・Snap 0.5・Perception 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 1.90 s: **24.7**（破片 0、GC0 0）: Weapons 20.2・SweepRun 18.0・RunCut 17.9・ContactOther 13.2・KernelBlow 10.8・KernelPrepare 7.0・WeaponClash 6.0・ContactClash 5.9・KernelPrepareMiss 5.9・Bepu 2.7・Control 1.5・Snap 1.2・SnapFind 1.1・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.8・KernelBlowMiss 0.7・ContactRepass 0.6・SweepSetup 0.4
- 種 2 の 38.73 s: **24.3**（破片 0、GC0 0）: Weapons 21.3・SweepRun 18.3・RunCut 17.5・ContactOther 10.3・WeaponClash 10.1・ContactClash 10.0・KernelBlow 9.6・KernelPrepare 7.7・KernelPrepareMiss 5.9・SweepSetup 1.4・Bepu 1.1・Snap 1.0・KernelBlowMiss 0.9・RunMass 0.8・Control 0.7・FighterSplit 0.7・SnapFind 0.6・DriveFighter 0.5・ApplyControl 0.5・ContactRepass 0.3・SnapStiffness 0.3・FighterStanding 0.3・Disconnect 0.3
- 種 1 の 12.58 s: **24.2**（破片 2、GC0 0）: Control 14.1・DriveFighter 13.8・Weapons 9.0・SweepRun 6.1・RunCut 6.1・ContactOther 4.2・KernelPrepare 3.9・KernelPrepareMiss 3.1・WeaponClash 2.8・KernelBlow 2.1・ClashPush 1.6・ContactClash 1.1・ApplyControl 1.0・ContactSelf 0.9・Bepu 0.9・FighterStanding 0.8・ContactRepass 0.8・KernelBlowMiss 0.4・Snap 0.4・SweepSetup 0.4・SnapFind 0.4・Perception 0.3

