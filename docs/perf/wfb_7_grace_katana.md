## perf katana（2026-12-01 09:23、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.3 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.09 | 1.84 | 10.04 | 14.19 | 79.66 | 0.5% | 434 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.502 | 16.2% | 1.34 | 1.72 | 11.17 |
| 　Perception | 0.128 | 4.1% | 0.51 | 0.69 | 9.67 |
| 　BotRead | 0.019 | 0.6% | 0.04 | 0.05 | 0.75 |
| 　DriveFighter | 0.340 | 11.0% | 0.76 | 0.95 | 9.75 |
| 　ApplyControl | 0.331 | 10.7% | 0.74 | 0.94 | 9.74 |
| 　FighterStamina | 0.051 | 1.6% | 0.10 | 0.09 | 1.63 |
| 　FighterStanding | 0.212 | 6.8% | 0.38 | 0.37 | 1.00 |
| 　FighterDown | 0.033 | 1.1% | 0.20 | 0.40 | 9.51 |
| 　ControlTail | 0.013 | 0.4% | 0.02 | 0.02 | 0.21 |
| PreBepu | 0.022 | 0.7% | 0.04 | 0.04 | 0.30 |
| 　Remember | 0.010 | 0.3% | 0.02 | 0.02 | 0.20 |
| Bepu | 0.568 | 18.4% | 1.72 | 2.55 | 12.61 |
| CanvasImpacts | 0.012 | 0.4% | 0.02 | 0.02 | 8.27 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.04 |
| Weapons | 1.894 | 61.2% | 13.61 | 14.65 | 25.57 |
| 　MayTouch | 0.044 | 1.4% | 0.08 | 0.08 | 0.83 |
| 　SweepSetup | 0.138 | 4.5% | 0.66 | 0.81 | 10.09 |
| 　SetupRelative | 0.042 | 1.4% | 0.11 | 0.11 | 0.21 |
| 　SetupFar | 0.022 | 0.7% | 0.08 | 0.09 | 0.22 |
| 　SweepRun | 1.491 | 48.2% | 11.47 | 12.46 | 24.06 |
| 　RunCut | 1.453 | 47.0% | 11.08 | 12.09 | 23.30 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.030 | 1.0% | 0.34 | 0.32 | 1.24 |
| 　Snap | 0.093 | 3.0% | 0.87 | 0.73 | 10.60 |
| 　SnapStiffness | 0.015 | 0.5% | 0.38 | 0.21 | 10.50 |
| 　SnapFind | 0.076 | 2.4% | 0.48 | 0.51 | 0.90 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 3.47 |
| 　Bend | 0.006 | 0.2% | 0.04 | 0.02 | 1.34 |
| 　Cut | 0.018 | 0.6% | 0.14 | 0.13 | 0.89 |
| 　Debris | 0.004 | 0.1% | 0.11 | 0.16 | 2.32 |
| 　WeaponClash | 0.478 | 15.5% | 4.95 | 5.81 | 14.25 |
| 　ClashAfter | 0.002 | 0.1% | 0.08 | 0.14 | 2.28 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　ContactSelf | 0.442 | 14.3% | 0.69 | 0.39 | 4.82 |
| 　ContactOther | 0.739 | 23.9% | 6.73 | 7.20 | 21.52 |
| 　ContactRepass | 0.118 | 3.8% | 0.88 | 0.89 | 2.53 |
| 　ContactClash | 0.462 | 14.9% | 4.84 | 5.64 | 14.13 |
| Disconnect | 0.003 | 0.1% | 0.11 | 0.21 | 4.39 |
| Kicks | 0.002 | 0.1% | 0.00 | 0.00 | 0.36 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.47 |
| FighterSplit | 0.037 | 1.2% | 0.35 | 0.18 | 7.13 |
| After | 0.008 | 0.3% | 0.03 | 0.04 | 0.52 |
| PostStep | 0.037 | 1.2% | 1.67 | 3.31 | 78.33 |
| 　PostDebris | 0.018 | 0.6% | 0.04 | 0.04 | 0.12 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.13 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　PostRound | 0.017 | 0.6% | 1.63 | 3.27 | 78.33 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.66 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.04 | 0.89 |
| 　RoundBodies | 0.013 | 0.4% | 1.30 | 2.60 | 62.47 |
| 　BodyGrid | 0.007 | 0.2% | 0.70 | 1.39 | 33.41 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.12 | 2.99 |
| 　BodyParts | 0.002 | 0.1% | 0.17 | 0.34 | 8.07 |
| 　BodyBridges | 0.004 | 0.1% | 0.37 | 0.74 | 17.85 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 13.93 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　KernelPrepare | 0.788 | 25.5% | 4.97 | 5.26 | 7.53 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.05 |
| 　KernelBlow | 0.655 | 21.2% | 6.05 | 6.77 | 18.86 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelPrepareMiss | 0.625 | 20.2% | 3.83 | 4.05 | 6.53 |
| 　KernelBlowMiss | 0.121 | 3.9% | 0.80 | 0.94 | 2.34 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.7 | 2.8 / 2.6 | 3% | 0.442 / 0.39 | 3% |
| 相手の体（最初の掃き） | 15.8 / 17.4 | 7.1 / 42.6 | 55% | 0.739 / 7.20 | 51% |
| 掃き直し（2 回目以降） | 1.2 / 2.6 | 2.0 / 13.0 | 17% | 0.118 / 0.89 | 6% |
| 武器どうし | 12.1 / 14.8 | 4.0 / 19.8 | 25% | 0.462 / 5.64 | 40% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 79、Candidates 11120 / 72164、ScanSamples 182 / 981、ChunksTested 208 / 1228、BridgeCells 0 / 0、FilledRebuildCells 825 / 39803、BeamRebuildCells 310 / 8239、DistanceRebuildCells 270 / 3807、ChunksCleared 274 / 2294、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 43、NearSweepsRepass 2 / 14、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 19、CallsRepass 1 / 3、CallsClash 12 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **79.7**（破片 0、GC0 8）: PostStep 78.3・PostRound 78.3・RoundBodies 62.5・BodyGrid 33.4・BodyBridges 17.8・RoundArm 13.9・BodyParts 8.1・BodyRigid 3.0・RoundSpawn 0.9・RoundWorld 0.7・Bepu 0.5・Weapons 0.4・Control 0.4・ContactSelf 0.3
- 種 1 の 12.33 s: **28.4**（破片 0、GC0 1）: Weapons 22.2・WeaponClash 14.2・ContactClash 14.1・SweepRun 12.9・RunCut 12.5・SweepSetup 8.0・KernelPrepare 6.4・KernelBlow 6.0・ContactOther 5.3・KernelPrepareMiss 4.9・Disconnect 4.4・ContactRepass 1.9・KernelBlowMiss 1.0・Snap 0.9・Bepu 0.9・SnapFind 0.7・Control 0.7・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 2 の 1.78 s: **27.4**（破片 0、GC0 0）: Weapons 25.6・SweepRun 24.1・RunCut 23.3・ContactOther 21.5・KernelBlow 18.9・KernelPrepare 4.4・KernelPrepareMiss 3.8・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 2.0・ContactRepass 1.2・Bepu 0.8・Control 0.8・RunMass 0.7・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・Cut 0.4・SweepSetup 0.4・Perception 0.3
- 種 1 の 1.82 s: **27.4**（破片 0、GC0 0）: Weapons 16.5・SweepRun 14.2・RunCut 13.8・WeaponClash 9.0・ContactClash 8.8・Bepu 8.8・KernelBlow 7.7・ContactOther 6.8・KernelPrepare 6.0・KernelPrepareMiss 4.6・Snap 1.3・Control 1.1・KernelBlowMiss 1.0・SnapStiffness 0.9・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・After 0.5・SweepSetup 0.5・SnapFind 0.5・ContactRepass 0.4・RunMass 0.3・FighterSplit 0.3
- 種 1 の 13.13 s: **25.1**（破片 0、GC0 1）: Bepu 12.6・Weapons 9.8・SweepRun 8.3・RunCut 8.0・ContactOther 5.9・KernelBlow 4.4・KernelPrepare 3.5・KernelPrepareMiss 2.4・Control 2.4・WeaponClash 2.4・ContactClash 2.3・Perception 1.9・ContactRepass 0.7・Snap 0.7・KernelBlowMiss 0.6・SnapFind 0.6・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 4.98 s: **23.3**（破片 0、GC0 0）: Control 11.2・Weapons 10.5・Perception 9.7・SweepRun 8.4・RunCut 7.2・ContactOther 6.6・KernelBlow 4.2・KernelPrepare 2.9・KernelPrepareMiss 2.2・ContactSelf 1.4・WeaponClash 1.3・ContactClash 1.2・RunMass 1.2・Bepu 1.1・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.7・Snap 0.6・SnapFind 0.5・ContactRepass 0.5・Cut 0.5・SweepSetup 0.4・BotRead 0.4・KernelBlowMiss 0.3
- 種 1 の 12.38 s: **21.4**（破片 0、GC0 0）: Weapons 19.0・SweepRun 16.3・RunCut 16.0・WeaponClash 9.2・ContactClash 9.1・KernelBlow 8.9・ContactOther 7.6・KernelPrepare 7.0・KernelPrepareMiss 4.9・ContactRepass 1.4・KernelBlowMiss 1.2・Bepu 1.1・SweepSetup 1.1・Snap 1.0・Control 0.9・SnapFind 0.7・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・ContactSelf 0.3
- 種 2 の 1.77 s: **21.3**（破片 0、GC0 1）: Weapons 19.7・SweepRun 17.6・RunCut 17.1・ContactOther 13.0・KernelBlow 11.3・KernelPrepare 5.8・WeaponClash 4.9・ContactClash 4.9・KernelPrepareMiss 4.8・KernelBlowMiss 2.0・ContactRepass 0.9・Bepu 0.8・Cut 0.7・Control 0.6・Snap 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3・SnapStiffness 0.3
- 種 2 の 25.72 s: **21.1**（破片 2、GC0 0）: Weapons 11.0・SweepRun 10.0・RunCut 9.2・Bepu 8.9・ContactOther 8.1・KernelBlow 4.8・KernelPrepare 4.4・KernelPrepareMiss 3.9・WeaponClash 1.9・ContactClash 1.9・Control 1.0・KernelBlowMiss 1.0・RunMass 0.8・Perception 0.6・ContactRepass 0.5・DriveFighter 0.4・ApplyControl 0.3・SweepSetup 0.3
- 種 2 の 5.17 s: **20.9**（破片 0、GC0 0）: Bepu 10.7・Control 9.9・DriveFighter 9.8・ApplyControl 9.7・FighterDown 9.5

