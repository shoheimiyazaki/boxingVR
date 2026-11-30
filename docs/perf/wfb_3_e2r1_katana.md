## perf katana（2026-12-01 01:17、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.0 s。物理 110・判断 78。
チェックサム（計測あり）: 3dc5124e8f9ecc96 b0c7ebc1cbaf1a44
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.87 | 2.53 | 11.68 | 18.94 | 109.31 | 1.8% | 512 / 2 |
| 飛んでいる破片の数（描画の粒） | 202 | 196 | 556 | 640 | 923 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.512 | 13.2% | 1.77 | 2.07 | 13.76 |
| 　Perception | 0.118 | 3.0% | 0.47 | 0.27 | 9.69 |
| 　BotRead | 0.020 | 0.5% | 0.07 | 0.07 | 0.81 |
| 　DriveFighter | 0.361 | 9.3% | 1.20 | 1.69 | 13.35 |
| 　ApplyControl | 0.338 | 8.7% | 0.77 | 0.88 | 5.43 |
| 　FighterStamina | 0.050 | 1.3% | 0.12 | 0.13 | 1.97 |
| 　FighterStanding | 0.237 | 6.1% | 0.56 | 0.64 | 5.34 |
| 　FighterDown | 0.017 | 0.4% | 0.00 | 0.00 | 3.08 |
| 　ControlTail | 0.011 | 0.3% | 0.03 | 0.03 | 0.19 |
| PreBepu | 0.021 | 0.5% | 0.05 | 0.05 | 0.99 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.33 |
| Bepu | 0.599 | 15.5% | 1.93 | 2.67 | 15.16 |
| CanvasImpacts | 0.012 | 0.3% | 0.03 | 0.03 | 8.41 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.02 | 0.03 |
| Weapons | 2.612 | 67.5% | 21.22 | 24.86 | 44.93 |
| 　MayTouch | 0.050 | 1.3% | 0.12 | 0.14 | 0.24 |
| 　SweepSetup | 0.171 | 4.4% | 0.78 | 0.97 | 10.04 |
| 　SetupRelative | 0.047 | 1.2% | 0.14 | 0.16 | 0.24 |
| 　SetupFar | 0.029 | 0.7% | 0.13 | 0.15 | 0.27 |
| 　SweepRun | 2.044 | 52.8% | 17.81 | 20.99 | 38.86 |
| 　RunCut | 1.995 | 51.6% | 17.46 | 20.76 | 38.16 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.036 | 0.9% | 0.28 | 0.16 | 3.58 |
| 　Snap | 0.144 | 3.7% | 1.23 | 0.97 | 16.00 |
| 　SnapStiffness | 0.022 | 0.6% | 0.56 | 0.30 | 15.80 |
| 　SnapFind | 0.120 | 3.1% | 0.66 | 0.66 | 1.82 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.56 |
| 　Bend | 0.008 | 0.2% | 0.07 | 0.06 | 1.04 |
| 　Cut | 0.029 | 0.7% | 0.61 | 0.97 | 19.55 |
| 　Debris | 0.005 | 0.1% | 0.11 | 0.15 | 2.55 |
| 　WeaponClash | 0.557 | 14.4% | 7.80 | 10.19 | 27.40 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.14 | 2.50 |
| 　ClashPush | 0.027 | 0.7% | 0.06 | 0.09 | 1.77 |
| 　ContactSelf | 0.780 | 20.2% | 0.94 | 0.46 | 14.64 |
| 　ContactOther | 0.958 | 24.8% | 10.26 | 11.53 | 20.83 |
| 　ContactRepass | 0.155 | 4.0% | 1.24 | 1.27 | 4.44 |
| 　ContactClash | 0.515 | 13.3% | 7.62 | 9.92 | 24.81 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.00 | 0.74 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.21 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.050 | 1.3% | 0.37 | 0.40 | 10.15 |
| After | 0.005 | 0.1% | 0.03 | 0.04 | 0.49 |
| PostStep | 0.046 | 1.2% | 2.28 | 4.52 | 107.63 |
| 　PostDebris | 0.021 | 0.5% | 0.03 | 0.03 | 0.24 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.023 | 0.6% | 2.24 | 4.49 | 107.63 |
| 　KernelPrepare | 1.007 | 26.0% | 5.78 | 5.91 | 9.10 |
| 　KernelPose | 0.005 | 0.1% | 0.04 | 0.06 | 0.09 |
| 　KernelBlow | 0.975 | 25.2% | 11.59 | 14.75 | 32.63 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 4.90 |
| 　KernelPrepareMiss | 0.788 | 20.4% | 4.56 | 4.83 | 7.88 |
| 　KernelBlowMiss | 0.176 | 4.6% | 3.03 | 4.63 | 10.41 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.8 / 4.6 | 5.0 / 3.4 | 5% | 0.780 / 0.46 | 2% |
| 相手の体（最初の掃き） | 13.9 / 14.5 | 8.0 / 39.9 | 55% | 0.958 / 11.53 | 50% |
| 掃き直し（2 回目以降） | 1.7 / 2.6 | 2.5 / 9.9 | 14% | 0.155 / 1.27 | 5% |
| 武器どうし | 9.3 / 8.8 | 3.6 / 19.7 | 27% | 0.515 / 9.92 | 43% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 19 / 79、Candidates 14237 / 74454、ScanSamples 209 / 1120、ChunksTested 305 / 1356、BridgeCells 0 / 0、FilledRebuildCells 1115 / 25172、BeamRebuildCells 287 / 8325、DistanceRebuildCells 301 / 3595、ChunksCleared 395 / 2925、NearSweepsSelf 5 / 4、NearSweepsOther 8 / 42、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 20、CallsSelf 5 / 5、CallsOther 14 / 17、CallsRepass 2 / 3、CallsClash 9 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **109.3**（破片 0、GC0 8）: PostStep 107.6・PostRound 107.6・Weapons 0.8・ContactSelf 0.7・Bepu 0.5・SweepRun 0.5・RunCut 0.5・Control 0.3
- 種 1 の 1.82 s: **50.9**（破片 0、GC0 0）: Weapons 38.4・SweepRun 34.1・RunCut 33.7・KernelBlow 27.0・WeaponClash 22.7・ContactClash 22.5・ContactOther 14.3・Bepu 10.1・KernelBlowMiss 8.2・KernelPrepare 6.5・KernelPrepareMiss 5.2・Snap 2.3・Control 1.3・SnapStiffness 1.3・DriveFighter 1.0・ApplyControl 1.0・SnapFind 1.0・SweepSetup 0.9・FighterStanding 0.7・ContactRepass 0.7・After 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 12.43 s: **49.8**（破片 2、GC0 1）: Weapons 31.6・Cut 19.5・SweepRun 10.2・RunCut 10.1・Bepu 9.4・Control 8.5・DriveFighter 7.6・ContactOther 6.5・KernelBlow 5.3・KernelPrepare 4.8・KernelPrepareMiss 3.3・WeaponClash 2.0・ContactClash 2.0・ContactSelf 2.0・ContactRepass 1.3・KernelBlowMiss 1.1・Perception 0.8・ApplyControl 0.8・SweepSetup 0.7・Snap 0.6・SnapFind 0.6・FighterStanding 0.5
- 種 1 の 1.80 s: **49.3**（破片 0、GC0 0）: Weapons 44.9・SweepRun 38.9・RunCut 38.2・KernelBlow 32.6・WeaponClash 27.4・ContactClash 24.8・ContactOther 16.6・KernelBlowMiss 10.4・KernelPrepare 5.4・KernelPrepareMiss 4.6・Bepu 2.6・Debris 2.6・ClashAfter 2.5・Snap 1.7・Control 1.5・SnapStiffness 1.1・DriveFighter 1.1・ApplyControl 1.1・FighterStanding 0.8・SweepSetup 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.4
- 種 1 の 1.90 s: **38.4**（破片 0、GC0 0）: Weapons 33.7・SweepRun 30.5・RunCut 30.4・KernelBlow 22.5・ContactOther 20.8・WeaponClash 11.0・ContactClash 10.9・KernelPrepare 7.8・KernelPrepareMiss 6.5・KernelBlowMiss 5.8・Bepu 2.8・Control 1.6・Snap 1.3・DriveFighter 1.2・ApplyControl 1.1・ContactRepass 1.1・SnapFind 1.1・SweepSetup 0.8・FighterStanding 0.8
- 種 1 の 1.92 s: **34.1**（破片 0、GC0 0）: Weapons 29.7・SweepRun 25.7・RunCut 25.5・ContactOther 19.5・KernelBlow 17.9・WeaponClash 9.0・ContactClash 8.9・KernelPrepare 7.5・KernelPrepareMiss 6.0・KernelBlowMiss 5.5・Bepu 2.7・Snap 1.8・Control 1.4・DriveFighter 1.0・ApplyControl 1.0・SnapStiffness 0.9・SnapFind 0.8・FighterStanding 0.7・SweepSetup 0.7・Cut 0.5
- 種 1 の 2.00 s: **33.7**（破片 0、GC0 0）: Weapons 29.9・SweepRun 27.1・RunCut 27.0・KernelBlow 18.9・ContactOther 15.1・WeaponClash 9.7・ContactClash 9.6・KernelBlowMiss 8.3・KernelPrepare 8.0・KernelPrepareMiss 6.5・ContactRepass 4.4・Bepu 2.2・Control 1.3・DriveFighter 1.0・ApplyControl 0.9・Snap 0.8・SweepSetup 0.8・SnapFind 0.7・FighterStanding 0.7
- 種 1 の 6.13 s: **32.8**（破片 1、GC0 0）: Weapons 20.3・SweepRun 18.4・RunCut 17.6・ContactOther 15.6・KernelBlow 14.4・FighterSplit 7.1・Bepu 4.2・KernelPrepare 3.2・ContactSelf 2.9・KernelPrepareMiss 2.5・Control 1.0・RunMass 0.7・DriveFighter 0.7・ContactRepass 0.7・ApplyControl 0.7・KernelBlowMiss 0.6・Snap 0.5・WeaponClash 0.5・FighterStanding 0.5・ContactClash 0.4・SweepSetup 0.4・Cut 0.4・SnapFind 0.4
- 種 1 の 1.93 s: **31.8**（破片 0、GC0 0）: Weapons 27.9・SweepRun 24.9・RunCut 24.9・KernelBlow 16.9・ContactOther 14.4・WeaponClash 10.5・ContactClash 10.4・KernelPrepare 7.9・KernelPrepareMiss 6.5・KernelBlowMiss 4.5・Bepu 2.4・ContactRepass 2.3・Control 1.3・Snap 1.2・SnapFind 1.0・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 0.8・FighterStanding 0.7
- 種 1 の 1.83 s: **30.3**（破片 0、GC0 1）: Weapons 26.1・SweepRun 22.7・RunCut 22.6・KernelBlow 13.8・WeaponClash 11.9・ContactClash 11.8・ContactOther 11.7・KernelPrepare 8.6・KernelPrepareMiss 7.0・KernelBlowMiss 3.5・Bepu 2.6・ContactRepass 1.9・Control 1.4・Snap 1.3・SweepSetup 1.2・DriveFighter 1.1・ApplyControl 1.0・SnapFind 1.0・FighterStanding 0.7・SnapStiffness 0.3

