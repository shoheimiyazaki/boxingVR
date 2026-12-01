## perf katana（2026-12-01 09:23、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 20.7 s。物理 111・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.25 | 3.23 | 11.20 | 15.96 | 82.47 | 0.8% | 603 / 8 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.540 | 12.7% | 1.11 | 1.30 | 11.88 |
| 　Perception | 0.138 | 3.2% | 0.52 | 0.65 | 10.88 |
| 　BotRead | 0.018 | 0.4% | 0.04 | 0.05 | 0.73 |
| 　DriveFighter | 0.369 | 8.7% | 0.53 | 0.58 | 6.28 |
| 　ApplyControl | 0.351 | 8.3% | 0.47 | 0.49 | 3.49 |
| 　FighterStamina | 0.051 | 1.2% | 0.08 | 0.08 | 0.79 |
| 　FighterStanding | 0.242 | 5.7% | 0.33 | 0.34 | 3.24 |
| 　FighterDown | 0.020 | 0.5% | 0.00 | 0.00 | 3.17 |
| 　ControlTail | 0.013 | 0.3% | 0.02 | 0.02 | 0.22 |
| PreBepu | 0.020 | 0.5% | 0.03 | 0.03 | 0.40 |
| 　Remember | 0.008 | 0.2% | 0.01 | 0.01 | 0.20 |
| Bepu | 0.624 | 14.7% | 1.24 | 1.57 | 12.60 |
| CanvasImpacts | 0.012 | 0.3% | 0.02 | 0.02 | 8.12 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.22 |
| Weapons | 2.945 | 69.3% | 15.38 | 16.27 | 25.06 |
| 　MayTouch | 0.054 | 1.3% | 0.09 | 0.08 | 0.24 |
| 　SweepSetup | 0.188 | 4.4% | 0.61 | 0.46 | 8.29 |
| 　SetupRelative | 0.058 | 1.4% | 0.12 | 0.11 | 0.29 |
| 　SetupFar | 0.031 | 0.7% | 0.09 | 0.09 | 0.22 |
| 　SweepRun | 2.306 | 54.3% | 12.88 | 13.66 | 23.72 |
| 　RunCut | 2.255 | 53.1% | 12.35 | 13.14 | 23.04 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.038 | 0.9% | 0.47 | 0.46 | 1.20 |
| 　Snap | 0.168 | 3.9% | 0.74 | 0.70 | 9.42 |
| 　SnapStiffness | 0.020 | 0.5% | 0.15 | 0.18 | 9.23 |
| 　SnapFind | 0.145 | 3.4% | 0.55 | 0.51 | 0.88 |
| 　SnapSplit | 0.001 | 0.0% | 0.04 | 0.00 | 2.35 |
| 　Bend | 0.007 | 0.2% | 0.07 | 0.05 | 0.71 |
| 　Cut | 0.026 | 0.6% | 0.58 | 0.91 | 17.06 |
| 　Debris | 0.004 | 0.1% | 0.10 | 0.14 | 1.92 |
| 　WeaponClash | 0.488 | 11.5% | 3.62 | 3.87 | 13.51 |
| 　ClashAfter | 0.002 | 0.1% | 0.10 | 0.10 | 2.10 |
| 　ClashPush | 0.034 | 0.8% | 0.01 | 0.01 | 0.83 |
| 　ContactSelf | 1.239 | 29.2% | 2.40 | 2.33 | 8.33 |
| 　ContactOther | 0.871 | 20.5% | 7.33 | 7.86 | 21.26 |
| 　ContactRepass | 0.166 | 3.9% | 1.17 | 1.03 | 3.62 |
| 　ContactClash | 0.439 | 10.3% | 3.50 | 3.75 | 11.38 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.02 | 0.49 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.050 | 1.2% | 0.41 | 0.50 | 7.66 |
| After | 0.008 | 0.2% | 0.03 | 0.04 | 0.51 |
| PostStep | 0.037 | 0.9% | 1.71 | 3.38 | 80.07 |
| 　PostDebris | 0.017 | 0.4% | 0.04 | 0.04 | 0.21 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.018 | 0.4% | 1.67 | 3.34 | 80.06 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.63 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　RoundBodies | 0.014 | 0.3% | 1.35 | 2.70 | 64.81 |
| 　BodyGrid | 0.007 | 0.2% | 0.74 | 1.49 | 35.74 |
| 　BodyRigid | 0.001 | 0.0% | 0.10 | 0.19 | 4.60 |
| 　BodyParts | 0.002 | 0.0% | 0.16 | 0.32 | 7.65 |
| 　BodyBridges | 0.003 | 0.1% | 0.35 | 0.69 | 16.65 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.83 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.17 |
| 　KernelPrepare | 1.258 | 29.6% | 5.07 | 5.12 | 8.50 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.03 | 0.06 |
| 　KernelBlow | 0.982 | 23.1% | 7.22 | 7.96 | 18.77 |
| 　FinishReplay | 0.004 | 0.1% | 0.03 | 0.04 | 4.06 |
| 　KernelPrepareMiss | 0.981 | 23.1% | 3.86 | 3.98 | 6.91 |
| 　KernelBlowMiss | 0.167 | 3.9% | 0.86 | 0.99 | 2.81 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 11.4 | 10.1 / 10.5 | 13% | 1.239 / 2.33 | 16% |
| 相手の体（最初の掃き） | 15.0 / 18.9 | 8.2 / 40.8 | 49% | 0.871 / 7.86 | 52% |
| 掃き直し（2 回目以降） | 2.3 / 3.9 | 2.7 / 13.8 | 17% | 0.166 / 1.03 | 7% |
| 武器どうし | 11.6 / 10.8 | 3.6 / 18.0 | 22% | 0.439 / 3.75 | 25% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 85、Candidates 18363 / 80426、ScanSamples 210 / 1081、ChunksTested 325 / 1277、BridgeCells 0 / 0、FilledRebuildCells 616 / 22949、BeamRebuildCells 316 / 4145、DistanceRebuildCells 295 / 3387、ChunksCleared 352 / 2191、NearSweepsSelf 10 / 10、NearSweepsOther 8 / 40、NearSweepsRepass 3 / 16、NearSweepsClash 4 / 18、CallsSelf 9 / 12、CallsOther 15 / 20、CallsRepass 2 / 5、CallsClash 12 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **82.5**（破片 0、GC0 8）: PostStep 80.1・PostRound 80.1・RoundBodies 64.8・BodyGrid 35.7・BodyBridges 16.7・RoundArm 13.8・BodyParts 7.7・BodyRigid 4.6・Weapons 1.1・ContactSelf 1.0・SweepRun 0.8・RunCut 0.8・Bepu 0.8・RoundWorld 0.6・Control 0.5・KernelPrepare 0.5・DriveFighter 0.4・ApplyControl 0.4・KernelPrepareMiss 0.3・RoundSpawn 0.3
- 種 1 の 5.22 s: **28.4**（破片 0、GC0 0）: Weapons 15.1・SweepRun 13.6・RunCut 12.7・Control 11.9・Perception 10.9・KernelBlow 7.9・ContactOther 6.7・KernelPrepare 4.7・ContactSelf 4.2・KernelPrepareMiss 3.6・WeaponClash 3.2・ContactClash 3.2・Bepu 0.9・RunMass 0.9・KernelBlowMiss 0.7・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・ContactRepass 0.4・BotRead 0.4・SnapFind 0.4・FighterStanding 0.4・SweepSetup 0.3・Cut 0.3
- 種 1 の 1.82 s: **28.2**（破片 0、GC0 0）: Weapons 16.6・SweepRun 14.0・RunCut 13.7・Bepu 9.5・WeaponClash 9.4・ContactClash 9.3・KernelBlow 8.7・ContactOther 6.4・KernelPrepare 4.9・KernelPrepareMiss 3.8・Snap 1.4・KernelBlowMiss 1.2・Control 1.1・SnapStiffness 0.9・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6・SweepSetup 0.6・After 0.5・SnapFind 0.5・ContactRepass 0.3・RunMass 0.3・FighterSplit 0.3
- 種 2 の 1.78 s: **26.9**（破片 0、GC0 0）: Weapons 25.1・SweepRun 23.7・RunCut 23.0・ContactOther 21.3・KernelBlow 18.8・KernelPrepare 4.2・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・KernelBlowMiss 1.8・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SweepSetup 0.4・SnapFind 0.3・Perception 0.3
- 種 1 の 16.70 s: **24.3**（破片 1、GC0 0）: Weapons 21.6・Cut 17.1・SweepRun 3.5・RunCut 3.5・ContactSelf 2.3・KernelPrepare 2.0・Control 2.0・DriveFighter 1.8・KernelPrepareMiss 1.5・KernelBlow 1.5・WeaponClash 1.4・ContactClash 1.4・ContactOther 0.7・Bepu 0.7・Snap 0.5・SnapFind 0.5・ApplyControl 0.4・KernelBlowMiss 0.4
- 種 1 の 6.02 s: **23.3**（破片 0、GC0 0）: Weapons 16.8・SweepRun 14.6・RunCut 13.3・KernelBlow 10.3・ContactSelf 8.3・ContactOther 7.4・FighterSplit 4.7・KernelPrepare 3.0・KernelPrepareMiss 1.6・RunMass 1.2・Snap 0.9・SnapFind 0.8・Bepu 0.8・Control 0.8・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.4・SweepSetup 0.4・Cut 0.3・FighterStanding 0.3
- 種 1 の 6.17 s: **22.4**（破片 0、GC0 0）: Weapons 10.9・Bepu 9.5・SweepRun 9.4・RunCut 8.9・ContactOther 6.0・KernelBlow 5.2・KernelPrepare 3.6・ContactSelf 3.0・KernelPrepareMiss 2.9・ContactRepass 1.4・Control 1.3・KernelBlowMiss 1.1・DriveFighter 1.1・ApplyControl 0.7・FighterStanding 0.6・Snap 0.5・RunMass 0.5・SnapFind 0.4・FighterSplit 0.4・SweepSetup 0.4
- 種 2 の 23.40 s: **20.5**（破片 0、GC0 0）: Weapons 18.3・SweepRun 16.3・RunCut 15.6・ContactOther 10.3・KernelBlow 8.7・KernelPrepare 6.8・WeaponClash 5.6・ContactClash 5.6・KernelPrepareMiss 5.3・KernelBlowMiss 1.3・ContactRepass 1.2・SweepSetup 0.9・ContactSelf 0.8・Bepu 0.8・Snap 0.7・RunMass 0.7・SnapFind 0.6・FighterSplit 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 23.43 s: **20.3**（破片 0、GC0 0）: Weapons 17.7・SweepRun 15.9・RunCut 15.2・ContactOther 10.8・KernelBlow 7.7・KernelPrepare 7.4・KernelPrepareMiss 6.4・WeaponClash 4.8・ContactClash 4.8・ContactRepass 1.0・KernelBlowMiss 1.0・FighterSplit 1.0・Bepu 0.9・Snap 0.7・RunMass 0.7・ContactSelf 0.7・Control 0.7・SweepSetup 0.5・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 23.42 s: **20.3**（破片 0、GC0 1）: Weapons 18.1・SweepRun 16.1・RunCut 15.1・ContactOther 9.4・KernelBlow 7.8・KernelPrepare 7.2・WeaponClash 6.8・ContactClash 6.7・KernelPrepareMiss 6.0・KernelBlowMiss 1.6・SweepSetup 0.9・ContactSelf 0.9・Bepu 0.9・ContactRepass 0.7・Snap 0.7・Control 0.7・FinishReplay 0.5・SnapFind 0.5・DriveFighter 0.5・ApplyControl 0.4・RunMass 0.4・FighterSplit 0.4

