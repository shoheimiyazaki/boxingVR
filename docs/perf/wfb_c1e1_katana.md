## perf katana（2026-12-01 11:15、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.9 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.83 | 1.68 | 9.17 | 12.86 | 76.81 | 0.2% | 429 / 3 |
| 物理（隠した切り替えを除く） | 2.81 | 1.68 | 9.17 | 12.86 | 26.16 | 0.2% | |
| 隠した切り替え（1 回、暗転の間） | 76.81 | | | | 76.81 | | |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.419 | 14.8% | 0.70 | 0.67 | 2.81 |
| 　Perception | 0.108 | 3.8% | 0.28 | 0.26 | 1.10 |
| 　BotRead | 0.015 | 0.5% | 0.02 | 0.02 | 0.18 |
| 　DriveFighter | 0.283 | 10.0% | 0.38 | 0.38 | 2.69 |
| 　ApplyControl | 0.276 | 9.8% | 0.37 | 0.37 | 1.32 |
| 　FighterStamina | 0.044 | 1.5% | 0.06 | 0.06 | 1.08 |
| 　FighterStanding | 0.175 | 6.2% | 0.26 | 0.26 | 0.39 |
| 　FighterDown | 0.029 | 1.0% | 0.00 | 0.00 | 0.20 |
| 　ControlTail | 0.010 | 0.4% | 0.02 | 0.01 | 0.26 |
| PreBepu | 0.019 | 0.7% | 0.03 | 0.03 | 0.31 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.20 |
| Bepu | 0.487 | 17.2% | 0.90 | 1.09 | 8.52 |
| CanvasImpacts | 0.007 | 0.3% | 0.01 | 0.01 | 0.64 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.21 |
| Weapons | 1.814 | 64.2% | 12.71 | 14.17 | 24.50 |
| 　MayTouch | 0.043 | 1.5% | 0.08 | 0.08 | 0.13 |
| 　SweepSetup | 0.138 | 4.9% | 0.66 | 0.85 | 9.59 |
| 　SetupRelative | 0.042 | 1.5% | 0.11 | 0.11 | 0.49 |
| 　SetupFar | 0.022 | 0.8% | 0.09 | 0.09 | 0.13 |
| 　SweepRun | 1.430 | 50.6% | 11.03 | 12.24 | 23.27 |
| 　RunCut | 1.395 | 49.4% | 10.65 | 11.83 | 22.60 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.027 | 1.0% | 0.35 | 0.38 | 1.01 |
| 　Snap | 0.088 | 3.1% | 0.56 | 0.61 | 3.78 |
| 　SnapStiffness | 0.011 | 0.4% | 0.10 | 0.12 | 3.45 |
| 　SnapFind | 0.075 | 2.7% | 0.46 | 0.48 | 0.93 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.45 |
| 　Bend | 0.005 | 0.2% | 0.03 | 0.03 | 0.62 |
| 　Cut | 0.014 | 0.5% | 0.10 | 0.11 | 0.69 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.04 | 0.11 |
| 　WeaponClash | 0.455 | 16.1% | 4.20 | 5.09 | 14.15 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.02 | 1.23 |
| 　ClashPush | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.426 | 15.1% | 0.72 | 0.55 | 5.38 |
| 　ContactOther | 0.709 | 25.1% | 6.51 | 7.32 | 20.79 |
| 　ContactRepass | 0.116 | 4.1% | 0.99 | 0.89 | 2.13 |
| 　ContactClash | 0.441 | 15.6% | 4.15 | 5.04 | 14.07 |
| Disconnect | 0.002 | 0.1% | 0.04 | 0.07 | 0.78 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.59 |
| FighterSplit | 0.033 | 1.2% | 0.41 | 0.24 | 7.06 |
| After | 0.006 | 0.2% | 0.02 | 0.02 | 0.04 |
| PostStep | 0.033 | 1.2% | 1.61 | 3.18 | 75.45 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.03 | 0.09 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.016 | 0.6% | 1.57 | 3.14 | 75.44 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.61 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　RoundBodies | 0.013 | 0.4% | 1.25 | 2.51 | 60.16 |
| 　BodyGrid | 0.007 | 0.2% | 0.66 | 1.32 | 31.78 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.12 | 2.98 |
| 　BodyParts | 0.002 | 0.1% | 0.16 | 0.32 | 7.80 |
| 　BodyBridges | 0.004 | 0.1% | 0.36 | 0.73 | 17.46 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.87 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.20 |
| 　KernelPrepare | 0.771 | 27.3% | 4.73 | 5.02 | 6.84 |
| 　KernelPose | 0.004 | 0.2% | 0.03 | 0.03 | 0.06 |
| 　KernelBlow | 0.614 | 21.7% | 5.86 | 6.75 | 18.37 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.02 | 0.25 |
| 　KernelPrepareMiss | 0.612 | 21.6% | 3.56 | 3.77 | 6.42 |
| 　KernelBlowMiss | 0.119 | 4.2% | 0.86 | 0.94 | 2.14 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.8 | 2.8 / 2.6 | 3% | 0.426 / 0.55 | 4% |
| 相手の体（最初の掃き） | 15.8 / 22.6 | 7.1 / 46.6 | 55% | 0.709 / 7.32 | 53% |
| 掃き直し（2 回目以降） | 1.2 / 2.9 | 2.0 / 14.0 | 17% | 0.116 / 0.89 | 6% |
| 武器どうし | 12.1 / 18.1 | 4.0 / 20.7 | 25% | 0.441 / 5.04 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 82、Candidates 11120 / 74242、ScanSamples 182 / 1101、ChunksTested 208 / 1361、BridgeCells 0 / 0、FilledRebuildCells 825 / 43137、BeamRebuildCells 310 / 1331、DistanceRebuildCells 270 / 3637、ChunksCleared 274 / 2195、NearSweepsSelf 3 / 4、NearSweepsOther 7 / 43、NearSweepsRepass 2 / 15、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 23、CallsRepass 1 / 4、CallsClash 12 / 18

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **76.8**（破片 0、GC0 7）: PostStep 75.4・PostRound 75.4・RoundBodies 60.2・BodyGrid 31.8・BodyBridges 17.5・RoundArm 13.9・BodyParts 7.8・BodyRigid 3.0・RoundWorld 0.6・Bepu 0.5・Weapons 0.4・Control 0.4・ContactSelf 0.4・SweepRun 0.3
- 種 2 の 1.78 s: **26.2**（破片 0、GC0 0）: Weapons 24.5・SweepRun 23.3・RunCut 22.6・ContactOther 20.8・KernelBlow 18.4・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.0・Control 0.7・Bepu 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.3・SweepSetup 0.3・Perception 0.3
- 種 1 の 12.33 s: **24.0**（破片 0、GC0 0）: Weapons 21.7・WeaponClash 14.1・ContactClash 14.1・SweepRun 12.5・RunCut 12.2・SweepSetup 8.0・KernelPrepare 6.3・KernelBlow 5.8・ContactOther 5.2・KernelPrepareMiss 4.8・ContactRepass 1.6・KernelBlowMiss 1.0・Snap 0.8・Disconnect 0.8・Bepu 0.8・SnapFind 0.7・ContactSelf 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 1 の 12.37 s: **20.4**（破片 0、GC0 0）: Weapons 18.2・SweepRun 16.3・RunCut 15.8・ContactOther 9.4・KernelBlow 9.0・WeaponClash 7.4・ContactClash 7.3・KernelPrepare 6.7・KernelPrepareMiss 5.0・KernelBlowMiss 1.5・Bepu 0.9・Snap 0.9・ContactRepass 0.8・Control 0.7・SnapFind 0.7・SweepSetup 0.5・FighterSplit 0.5・DriveFighter 0.5・ApplyControl 0.4・RunMass 0.4・ContactSelf 0.4・FighterStanding 0.3
- 種 2 の 25.72 s: **19.6**（破片 2、GC0 0）: Weapons 10.0・SweepRun 9.1・Bepu 8.5・RunCut 8.4・ContactOther 7.5・KernelBlow 4.5・KernelPrepare 3.9・KernelPrepareMiss 3.4・WeaponClash 1.6・ContactClash 1.6・Control 1.0・KernelBlowMiss 0.7・RunMass 0.6・Perception 0.6・ContactRepass 0.4・DriveFighter 0.3・ApplyControl 0.3・SweepSetup 0.3
- 種 2 の 1.77 s: **19.1**（破片 0、GC0 1）: Weapons 17.9・SweepRun 16.0・RunCut 15.5・ContactOther 11.6・KernelBlow 9.9・KernelPrepare 5.5・WeaponClash 4.6・KernelPrepareMiss 4.6・ContactClash 4.6・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.6・Cut 0.6・Snap 0.6・Control 0.5・RunMass 0.5・DriveFighter 0.3・ApplyControl 0.3・SweepSetup 0.3
- 種 1 の 12.38 s: **18.0**（破片 0、GC0 0）: Weapons 16.4・SweepRun 14.4・RunCut 14.1・WeaponClash 8.1・ContactClash 8.0・KernelBlow 7.8・ContactOther 6.5・KernelPrepare 6.3・KernelPrepareMiss 4.4・ContactRepass 1.3・KernelBlowMiss 1.0・SweepSetup 0.8・Snap 0.8・Bepu 0.7・SnapFind 0.7・Control 0.5・DriveFighter 0.4・ApplyControl 0.3・ContactSelf 0.3
- 種 1 の 12.43 s: **17.4**（破片 0、GC0 0）: Weapons 15.4・SweepRun 13.1・RunCut 12.6・WeaponClash 8.2・ContactClash 8.1・KernelPrepare 6.3・KernelBlow 6.3・ContactOther 5.5・KernelPrepareMiss 4.3・ContactRepass 1.2・Snap 0.9・SweepSetup 0.9・Bepu 0.8・SnapFind 0.8・Control 0.6・KernelBlowMiss 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4
- 種 1 の 12.47 s: **17.1**（破片 0、GC0 0）: Weapons 15.1・SweepRun 12.4・RunCut 12.0・WeaponClash 7.7・ContactClash 7.6・KernelPrepare 6.5・ContactOther 5.5・KernelBlow 5.4・KernelPrepareMiss 4.9・ContactRepass 1.5・SweepSetup 1.5・Bepu 0.8・Snap 0.7・Control 0.6・SnapFind 0.6・KernelBlowMiss 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 12.35 s: **17.0**（破片 0、GC0 1）: Weapons 15.2・SweepRun 13.4・RunCut 13.0・KernelBlow 7.8・WeaponClash 7.3・ContactClash 7.2・ContactOther 6.8・KernelPrepare 5.1・KernelPrepareMiss 3.7・KernelBlowMiss 1.4・Snap 0.9・Bepu 0.8・Control 0.6・SnapFind 0.6・ContactSelf 0.4・SweepSetup 0.4・SnapStiffness 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・ContactRepass 0.3・RunMass 0.3

