## perf katana（2026-12-01 09:42、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 17.0 s。物理 111・判断 78。
チェックサム（計測あり）: 23dbb5fe40b81f6a 61f0b8526465017
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.48 | 2.05 | 11.24 | 16.15 | 81.74 | 0.8% | 434 / 7 |
| 飛んでいる破片の数（描画の粒） | 130 | 144 | 305 | 331 | 368 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.523 | 15.0% | 0.93 | 0.92 | 7.45 |
| 　Perception | 0.100 | 2.9% | 0.23 | 0.24 | 1.39 |
| 　BotRead | 0.021 | 0.6% | 0.04 | 0.05 | 0.67 |
| 　DriveFighter | 0.386 | 11.1% | 0.63 | 0.61 | 7.20 |
| 　ApplyControl | 0.362 | 10.4% | 0.58 | 0.57 | 6.74 |
| 　FighterStamina | 0.050 | 1.4% | 0.09 | 0.09 | 0.54 |
| 　FighterStanding | 0.238 | 6.9% | 0.42 | 0.41 | 1.02 |
| 　FighterDown | 0.036 | 1.0% | 0.00 | 0.00 | 6.52 |
| 　ControlTail | 0.012 | 0.3% | 0.02 | 0.02 | 0.24 |
| PreBepu | 0.023 | 0.7% | 0.04 | 0.04 | 1.04 |
| 　Remember | 0.011 | 0.3% | 0.02 | 0.02 | 1.02 |
| Bepu | 0.550 | 15.8% | 1.22 | 1.53 | 14.00 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 8.04 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| Weapons | 2.291 | 65.9% | 15.80 | 17.01 | 25.03 |
| 　MayTouch | 0.043 | 1.2% | 0.08 | 0.08 | 0.13 |
| 　SweepSetup | 0.150 | 4.3% | 0.66 | 0.90 | 8.12 |
| 　SetupRelative | 0.049 | 1.4% | 0.15 | 0.18 | 1.67 |
| 　SetupFar | 0.022 | 0.6% | 0.10 | 0.10 | 0.32 |
| 　SweepRun | 1.773 | 51.0% | 13.06 | 13.35 | 19.85 |
| 　RunCut | 1.742 | 50.1% | 12.77 | 13.05 | 19.24 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　RunMass | 0.022 | 0.6% | 0.25 | 0.25 | 1.17 |
| 　Snap | 0.079 | 2.3% | 0.72 | 1.00 | 12.47 |
| 　SnapStiffness | 0.012 | 0.3% | 0.33 | 0.59 | 11.86 |
| 　SnapFind | 0.065 | 1.9% | 0.37 | 0.38 | 0.81 |
| 　SnapSplit | 0.001 | 0.0% | 0.01 | 0.03 | 2.21 |
| 　Bend | 0.004 | 0.1% | 0.07 | 0.04 | 0.56 |
| 　Cut | 0.019 | 0.5% | 0.62 | 1.02 | 20.67 |
| 　Debris | 0.002 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　WeaponClash | 0.461 | 13.3% | 3.32 | 3.79 | 16.27 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.69 |
| 　ClashPush | 0.082 | 2.4% | 0.24 | 0.26 | 1.73 |
| 　ContactSelf | 0.511 | 14.7% | 0.29 | 0.34 | 4.17 |
| 　ContactOther | 1.014 | 29.2% | 9.54 | 9.65 | 15.66 |
| 　ContactRepass | 0.146 | 4.2% | 1.72 | 1.90 | 4.65 |
| 　ContactClash | 0.367 | 10.6% | 3.06 | 3.51 | 16.16 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.40 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.027 | 0.8% | 0.29 | 0.34 | 3.29 |
| After | 0.007 | 0.2% | 0.03 | 0.04 | 0.50 |
| PostStep | 0.032 | 0.9% | 1.69 | 3.35 | 79.98 |
| 　PostDebris | 0.012 | 0.4% | 0.02 | 0.02 | 0.06 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.018 | 0.5% | 1.67 | 3.33 | 79.98 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.69 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　RoundBodies | 0.013 | 0.4% | 1.35 | 2.70 | 64.79 |
| 　BodyGrid | 0.008 | 0.2% | 0.75 | 1.51 | 36.17 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.12 | 2.97 |
| 　BodyParts | 0.002 | 0.1% | 0.19 | 0.38 | 9.11 |
| 　BodyBridges | 0.003 | 0.1% | 0.34 | 0.68 | 16.39 |
| 　RoundArm | 0.003 | 0.1% | 0.28 | 0.57 | 13.68 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.18 |
| 　KernelPrepare | 1.029 | 29.6% | 7.42 | 7.70 | 12.13 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelBlow | 0.704 | 20.2% | 5.29 | 5.29 | 10.50 |
| 　FinishReplay | 0.003 | 0.1% | 0.01 | 0.02 | 5.40 |
| 　KernelPrepareMiss | 0.852 | 24.5% | 6.43 | 6.71 | 10.25 |
| 　KernelBlowMiss | 0.101 | 2.9% | 0.81 | 0.81 | 2.21 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.0 / 1.9 | 2.2 / 1.5 | 2% | 0.511 / 0.34 | 2% |
| 相手の体（最初の掃き） | 13.6 / 19.9 | 8.0 / 52.2 | 57% | 1.014 / 9.65 | 63% |
| 掃き直し（2 回目以降） | 0.9 / 4.2 | 1.6 / 19.7 | 22% | 0.146 / 1.90 | 12% |
| 武器どうし | 9.2 / 10.7 | 2.9 / 17.6 | 19% | 0.367 / 3.51 | 23% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 89、Candidates 18395 / 139342、ScanSamples 93 / 652、ChunksTested 138 / 863、BridgeCells 0 / 0、FilledRebuildCells 331 / 5068、BeamRebuildCells 277 / 9913、DistanceRebuildCells 267 / 4031、ChunksCleared 166 / 1035、NearSweepsSelf 2 / 1、NearSweepsOther 8 / 52、NearSweepsRepass 2 / 18、NearSweepsClash 3 / 18、CallsSelf 2 / 2、CallsOther 14 / 20、CallsRepass 1 / 4、CallsClash 9 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 16.97 s: **81.7**（破片 0、GC0 8）: PostStep 80.0・PostRound 80.0・RoundBodies 64.8・BodyGrid 36.2・BodyBridges 16.4・RoundArm 13.7・BodyParts 9.1・BodyRigid 3.0・Weapons 0.8・ContactSelf 0.7・RoundWorld 0.7・SweepRun 0.7・RunCut 0.7・Bepu 0.6・KernelBlow 0.4・Control 0.4・RoundSpawn 0.3
- 種 1 の 2.75 s: **26.6**（破片 1、GC0 0）: Weapons 25.0・Cut 20.7・SweepRun 3.7・RunCut 3.6・ContactOther 2.2・WeaponClash 1.8・ContactClash 1.8・KernelPrepare 1.8・KernelBlow 1.8・KernelPrepareMiss 1.4・Control 0.7・Bepu 0.6・DriveFighter 0.6・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 5.67 s: **24.7**（破片 1、GC0 0）: Weapons 21.5・SweepRun 17.4・RunCut 17.0・KernelPrepare 10.8・ContactOther 9.9・KernelPrepareMiss 9.9・WeaponClash 6.2・KernelBlow 5.9・ContactClash 5.1・ContactRepass 3.1・KernelBlowMiss 1.7・Control 1.5・ClashPush 1.1・Bepu 1.0・ContactSelf 0.9・DriveFighter 0.9・ApplyControl 0.8・SweepSetup 0.8・FighterStanding 0.6・Cut 0.6・Perception 0.5・Snap 0.5・FighterSplit 0.4・SnapFind 0.4・RunMass 0.3
- 種 2 の 38.32 s: **23.8**（破片 0、GC0 1）: Weapons 22.0・SweepRun 11.4・RunCut 11.1・WeaponClash 10.9・ContactClash 10.9・SweepSetup 8.1・ContactOther 7.5・KernelPrepare 6.5・KernelPrepareMiss 5.5・KernelBlow 4.5・ContactSelf 1.7・Snap 1.4・ContactRepass 0.9・Control 0.8・Cut 0.8・KernelBlowMiss 0.7・Bepu 0.7・SnapSplit 0.7・SnapStiffness 0.5・Perception 0.4・DriveFighter 0.3・ApplyControl 0.3・RunMass 0.3
- 種 1 の 5.58 s: **23.7**（破片 1、GC0 0）: Weapons 20.8・SweepRun 17.2・RunCut 16.8・ContactOther 10.8・KernelPrepare 10.3・KernelPrepareMiss 9.6・WeaponClash 7.1・KernelBlow 6.4・ContactClash 6.1・KernelBlowMiss 2.2・Control 1.3・Bepu 1.0・ContactSelf 1.0・DriveFighter 1.0・ContactRepass 1.0・ClashPush 1.0・ApplyControl 0.9・SweepSetup 0.9・FighterStanding 0.7・Snap 0.6・SnapFind 0.5・FighterSplit 0.3・RunMass 0.3
- 種 2 の 23.25 s: **23.6**（破片 0、GC0 1）: Weapons 21.4・SweepRun 19.8・RunCut 19.1・ContactOther 15.2・KernelPrepare 10.8・KernelPrepareMiss 9.7・KernelBlow 8.3・WeaponClash 3.1・ContactClash 3.1・ContactRepass 2.3・Control 0.8・KernelBlowMiss 0.8・Bepu 0.8・Snap 0.6・RunMass 0.6・SnapFind 0.5・ContactSelf 0.5・FighterSplit 0.5・Perception 0.4・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 23.27 s: **23.1**（破片 0、GC0 0）: Weapons 21.4・SweepRun 19.9・RunCut 19.2・ContactOther 14.3・KernelPrepare 10.1・KernelBlow 9.1・KernelPrepareMiss 8.6・WeaponClash 3.5・ContactClash 3.5・ContactRepass 2.9・KernelBlowMiss 1.0・Bepu 0.7・Snap 0.7・SnapFind 0.6・RunMass 0.6・Control 0.6・SweepSetup 0.4・FighterSplit 0.4・DriveFighter 0.3・ApplyControl 0.3・ContactSelf 0.3
- 種 1 の 18.98 s: **23.0**（破片 1、GC0 0）: Weapons 20.9・SweepRun 18.5・RunCut 18.5・ContactOther 14.3・KernelPrepare 12.1・KernelPrepareMiss 10.2・KernelBlow 6.2・ContactRepass 4.6・WeaponClash 1.4・Bepu 1.2・ContactClash 1.1・Control 0.9・SweepSetup 0.8・DriveFighter 0.6・Snap 0.6・ApplyControl 0.6・KernelBlowMiss 0.6・SnapFind 0.5・FighterStanding 0.4
- 種 1 の 1.82 s: **23.0**（破片 0、GC0 0）: Weapons 13.1・SweepRun 11.5・RunCut 11.3・Bepu 8.0・KernelPrepare 6.8・ContactOther 6.4・WeaponClash 6.4・ContactClash 6.3・KernelPrepareMiss 5.4・KernelBlow 4.5・Control 1.1・KernelBlowMiss 1.1・DriveFighter 0.8・ApplyControl 0.8・Snap 0.8・FighterStanding 0.6・After 0.5・SnapStiffness 0.5・SweepSetup 0.4
- 種 2 の 1.78 s: **21.9**（破片 0、GC0 0）: Weapons 20.2・SweepRun 18.3・RunCut 17.7・ContactOther 15.7・KernelBlow 10.5・KernelPrepare 7.1・KernelPrepareMiss 6.3・WeaponClash 2.8・ContactClash 2.7・ContactRepass 1.4・SweepSetup 1.2・KernelBlowMiss 1.1・Control 0.7・Bepu 0.7・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・Perception 0.3

