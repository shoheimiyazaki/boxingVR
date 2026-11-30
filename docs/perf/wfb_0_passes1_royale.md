## perf royale（2026-12-01 00:59、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 39.1 s。物理 110・判断 78。
チェックサム（計測あり）: 1095c420f692ca48 801b4dbbbe18d1ad
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 15.66 | 14.00 | 31.13 | 42.47 | 89.82 | 38.6% | 565 / 0 |
| 飛んでいる破片の数（描画の粒） | 885 | 921 | 1956 | 2216 | 2282 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.629 | 10.4% | 2.51 | 2.51 | 12.79 |
| 　Perception | 0.260 | 1.7% | 0.40 | 0.40 | 1.45 |
| 　BotRead | 0.325 | 2.1% | 0.74 | 0.74 | 11.55 |
| 　BotPerceive | 0.079 | 0.5% | 0.27 | 0.27 | 1.99 |
| 　BotRead2 | 0.043 | 0.3% | 0.13 | 0.13 | 2.51 |
| 　BotChoose | 0.019 | 0.1% | 0.02 | 0.02 | 8.48 |
| 　BotExecute | 0.015 | 0.1% | 0.03 | 0.03 | 1.12 |
| 　DriveFighter | 0.927 | 5.9% | 0.99 | 0.99 | 4.46 |
| 　ApplyControl | 0.898 | 5.7% | 0.94 | 0.94 | 4.43 |
| 　FighterStamina | 0.152 | 1.0% | 0.17 | 0.17 | 2.00 |
| 　FighterStanding | 0.547 | 3.5% | 0.62 | 0.62 | 3.72 |
| 　FighterDown | 0.081 | 0.5% | 0.03 | 0.03 | 3.11 |
| 　ControlTail | 0.053 | 0.3% | 0.28 | 0.28 | 4.73 |
| PreBepu | 0.046 | 0.3% | 0.04 | 0.04 | 0.37 |
| 　Remember | 0.021 | 0.1% | 0.02 | 0.02 | 0.18 |
| Bepu | 1.588 | 10.1% | 2.26 | 2.26 | 15.88 |
| CanvasImpacts | 0.029 | 0.2% | 0.03 | 0.03 | 0.64 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.55 |
| Weapons | 11.946 | 76.3% | 46.06 | 46.06 | 84.23 |
| 　MayTouch | 0.491 | 3.1% | 0.61 | 0.61 | 1.45 |
| 　SweepSetup | 0.437 | 2.8% | 0.97 | 0.97 | 7.62 |
| 　SetupRelative | 0.110 | 0.7% | 0.16 | 0.16 | 0.34 |
| 　SetupFar | 0.087 | 0.6% | 0.16 | 0.16 | 0.27 |
| 　SweepRun | 8.788 | 56.1% | 39.19 | 39.19 | 79.57 |
| 　RunCut | 8.648 | 55.2% | 38.14 | 38.14 | 78.17 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.109 | 0.7% | 0.94 | 0.94 | 2.04 |
| 　Snap | 0.336 | 2.1% | 0.77 | 0.77 | 19.84 |
| 　SnapStiffness | 0.060 | 0.4% | 0.16 | 0.16 | 19.61 |
| 　SnapFind | 0.269 | 1.7% | 0.58 | 0.58 | 1.29 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.52 |
| 　Bend | 0.027 | 0.2% | 0.09 | 0.09 | 1.03 |
| 　Cut | 0.115 | 0.7% | 2.14 | 2.14 | 22.70 |
| 　Debris | 0.018 | 0.1% | 0.18 | 0.18 | 2.88 |
| 　WeaponClash | 2.518 | 16.1% | 6.67 | 6.67 | 24.34 |
| 　ClashAfter | 0.008 | 0.1% | 0.03 | 0.03 | 2.90 |
| 　ClashPush | 0.830 | 5.3% | 1.13 | 1.13 | 3.22 |
| 　ContactSelf | 3.788 | 24.2% | 18.13 | 18.13 | 55.37 |
| 　ContactOther | 4.280 | 27.3% | 17.63 | 17.63 | 31.98 |
| 　ContactClash | 1.546 | 9.9% | 5.35 | 5.35 | 23.92 |
| Disconnect | 0.007 | 0.0% | 0.04 | 0.04 | 0.58 |
| Kicks | 0.119 | 0.8% | 0.26 | 0.26 | 4.84 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.30 |
| FighterSplit | 0.146 | 0.9% | 1.22 | 1.22 | 13.81 |
| After | 0.018 | 0.1% | 0.03 | 0.03 | 0.38 |
| PostStep | 0.107 | 0.7% | 0.18 | 0.18 | 0.48 |
| 　PostDebris | 0.093 | 0.6% | 0.14 | 0.14 | 0.40 |
| 　PostWounds | 0.002 | 0.0% | 0.02 | 0.02 | 0.34 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.008 | 0.1% | 0.01 | 0.01 | 0.12 |
| 　KernelPrepare | 4.957 | 31.7% | 13.66 | 13.66 | 18.59 |
| 　KernelPose | 0.010 | 0.1% | 0.03 | 0.03 | 0.08 |
| 　KernelBlow | 3.656 | 23.3% | 24.40 | 24.40 | 61.47 |
| 　FinishReplay | 0.013 | 0.1% | 0.07 | 0.07 | 5.80 |
| 　KernelPrepareMiss | 3.884 | 24.8% | 10.14 | 10.14 | 15.94 |
| 　KernelBlowMiss | 0.489 | 3.1% | 1.90 | 1.90 | 5.38 |
| （枠の外） | 0.010 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 18.6 / 22.3 | 16.0 / 23.7 | 20% | 3.788 / 18.13 | 44% |
| 相手の体（最初の掃き） | 219.8 / 221.5 | 29.3 / 69.8 | 60% | 4.280 / 17.63 | 43% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 197.4 / 185.8 | 10.0 / 23.2 | 20% | 1.546 / 5.35 | 13% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 56 / 118、Candidates 70409 / 203887、ScanSamples 407 / 1221、ChunksTested 1053 / 3672、BridgeCells 0 / 0、FilledRebuildCells 1259 / 3708、BeamRebuildCells 416 / 612、DistanceRebuildCells 508 / 1642、ChunksCleared 1279 / 4138、NearSweepsSelf 16 / 24、NearSweepsOther 29 / 70、NearSweepsRepass 0 / 0、NearSweepsClash 10 / 23、CallsSelf 19 / 22、CallsOther 220 / 222、CallsRepass 0 / 0、CallsClash 197 / 186

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.68 s: **89.8**（破片 0、GC0 0）: Weapons 84.2・SweepRun 79.6・RunCut 78.2・KernelBlow 61.5・ContactSelf 55.4・ContactOther 19.2・KernelPrepare 16.6・KernelPrepareMiss 12.1・WeaponClash 7.6・ContactClash 6.6・KernelBlowMiss 2.2・Control 2.1・Bepu 1.3・FighterSplit 1.2・RunMass 1.2・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・SweepSetup 0.8・SnapFind 0.7・FighterStanding 0.6・MayTouch 0.6・Cut 0.6・Kicks 0.5・BotRead 0.4・ControlTail 0.4・Debris 0.4
- 種 1 の 6.67 s: **83.6**（破片 0、GC0 0）: Weapons 76.7・SweepRun 70.7・RunCut 69.5・KernelBlow 52.3・ContactSelf 46.6・ContactOther 18.9・KernelPrepare 17.1・KernelPrepareMiss 13.2・WeaponClash 8.0・ContactClash 7.0・Control 3.7・KernelBlowMiss 1.8・Cut 1.7・Perception 1.4・Bepu 1.3・FighterSplit 1.2・RunMass 1.0・Snap 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.8・BotRead 0.8・SnapFind 0.7・SweepSetup 0.6・MayTouch 0.6・FighterStanding 0.6・ControlTail 0.4・Kicks 0.3・BotRead2 0.3
- 種 1 の 6.70 s: **76.3**（破片 0、GC0 1）: Weapons 70.5・SweepRun 65.1・RunCut 63.8・KernelBlow 46.5・ContactSelf 38.8・ContactOther 19.5・KernelPrepare 17.2・KernelPrepareMiss 12.2・WeaponClash 9.9・ContactClash 8.7・Control 2.1・KernelBlowMiss 2.0・Bepu 1.4・SweepSetup 1.2・FighterSplit 1.1・RunMass 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.9・Kicks 0.8・Snap 0.8・MayTouch 0.7・Cut 0.6・FighterStanding 0.6・SnapFind 0.5・BotRead 0.4・ControlTail 0.4・Debris 0.3
- 種 1 の 6.65 s: **59.3**（破片 0、GC0 1）: Weapons 53.8・SweepRun 49.1・RunCut 47.9・KernelBlow 31.5・ContactSelf 28.1・KernelPrepare 16.3・ContactOther 15.3・KernelPrepareMiss 13.3・WeaponClash 8.6・ContactClash 7.5・Control 2.1・KernelBlowMiss 1.9・Bepu 1.2・RunMass 1.1・FighterSplit 1.1・DriveFighter 0.9・ClashPush 0.9・ApplyControl 0.9・Snap 0.9・SweepSetup 0.8・Kicks 0.7・MayTouch 0.6・SnapFind 0.6・FighterStanding 0.6・BotRead 0.5・Cut 0.4・ControlTail 0.4
- 種 1 の 6.85 s: **55.6**（破片 0、GC0 0）: Weapons 47.8・SweepRun 40.9・RunCut 39.1・ContactOther 32.0・KernelBlow 22.1・KernelPrepare 16.9・KernelPrepareMiss 9.4・WeaponClash 7.8・ContactClash 6.8・Control 4.5・ContactSelf 3.9・BotRead 2.6・Cut 2.5・BotPerceive 2.0・Bepu 1.9・RunMass 1.6・KernelBlowMiss 1.5・DriveFighter 1.0・ApplyControl 1.0・FighterSplit 0.9・Snap 0.9・ClashPush 0.8・FighterStanding 0.7・MayTouch 0.7・SweepSetup 0.6・SnapFind 0.6・ControlTail 0.5・Perception 0.3
- 種 1 の 7.33 s: **53.6**（破片 1、GC0 1）: Weapons 45.4・Cut 22.7・SweepRun 17.8・RunCut 17.8・ContactOther 14.9・KernelPrepare 12.0・KernelPrepareMiss 9.0・KernelBlow 5.7・Control 5.4・WeaponClash 3.7・BotRead 3.0・ContactSelf 2.8・ContactClash 2.7・Bepu 2.5・DriveFighter 2.0・SweepSetup 1.9・KernelBlowMiss 1.6・ApplyControl 1.4・FighterStanding 0.9・ClashPush 0.8・BotPerceive 0.5・MayTouch 0.5・Snap 0.3・Perception 0.3
- 種 1 の 9.03 s: **53.5**（破片 3、GC0 1）: Weapons 33.3・SweepRun 25.5・RunCut 24.2・ContactOther 23.4・FighterSplit 13.8・KernelPrepare 12.6・KernelBlow 11.6・KernelPrepareMiss 10.1・WeaponClash 7.6・ContactClash 4.5・Bepu 3.9・ClashPush 2.9・Control 2.0・SweepSetup 1.3・RunMass 1.2・DriveFighter 1.1・ApplyControl 1.0・KernelBlowMiss 1.0・Snap 0.8・Cut 0.7・SnapFind 0.7・FighterStanding 0.7・MayTouch 0.6・BotRead 0.5・Perception 0.4
- 種 1 の 5.78 s: **51.0**（破片 0、GC0 0）: Weapons 45.8・SweepRun 41.6・RunCut 40.5・KernelBlow 36.9・ContactSelf 36.6・ContactOther 6.9・KernelPrepare 3.6・Control 2.2・KernelPrepareMiss 2.0・Snap 1.5・Bepu 1.4・SnapFind 1.3・RunMass 1.0・DriveFighter 0.9・ApplyControl 0.9・FighterSplit 0.7・WeaponClash 0.7・FighterStanding 0.6・MayTouch 0.6・KernelBlowMiss 0.6・BotRead 0.5・ControlTail 0.5・Kicks 0.5・Cut 0.4・ClashPush 0.3・SweepSetup 0.3
- 種 1 の 8.87 s: **49.4**（破片 1、GC0 1）: Weapons 31.3・SweepRun 23.4・RunCut 22.7・ContactOther 19.0・Bepu 15.9・KernelPrepare 12.7・KernelBlow 9.9・KernelPrepareMiss 8.7・WeaponClash 8.6・ContactClash 5.3・ClashPush 3.2・ContactSelf 1.7・Control 1.7・SweepSetup 1.1・Snap 1.1・KernelBlowMiss 0.9・DriveFighter 0.9・ApplyControl 0.9・SnapFind 0.8・RunMass 0.7・FighterStanding 0.6・Cut 0.6・MayTouch 0.5・Perception 0.4
- 種 1 の 6.72 s: **49.3**（破片 0、GC0 0）: Weapons 43.9・SweepRun 38.6・RunCut 37.8・ContactOther 20.6・KernelBlow 19.9・KernelPrepare 17.8・KernelPrepareMiss 13.9・ContactSelf 11.2・WeaponClash 9.9・ContactClash 8.7・KernelBlowMiss 3.9・Control 2.3・Bepu 1.4・SweepSetup 1.0・DriveFighter 0.9・ApplyControl 0.9・ClashPush 0.9・Snap 0.8・MayTouch 0.7・RunMass 0.7・FighterSplit 0.7・FighterStanding 0.6・Cut 0.6・BotRead 0.5・Kicks 0.5・SnapFind 0.5・ControlTail 0.4・Perception 0.3

