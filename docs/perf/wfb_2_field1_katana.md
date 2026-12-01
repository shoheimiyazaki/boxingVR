## perf katana（2026-12-01 09:35、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 26.1 s。物理 111・判断 78。
チェックサム（計測あり）: a6a59e20b98fa740 daeb95ea67e77a79
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.35 | 3.44 | 15.53 | 21.13 | 81.15 | 3.6% | 587 / 9 |
| 飛んでいる破片の数（描画の粒） | 267 | 256 | 618 | 753 | 851 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.589 | 11.0% | 1.30 | 1.14 | 10.55 |
| 　Perception | 0.171 | 3.2% | 0.37 | 0.35 | 9.29 |
| 　BotRead | 0.021 | 0.4% | 0.04 | 0.05 | 0.74 |
| 　DriveFighter | 0.380 | 7.1% | 0.85 | 0.72 | 10.18 |
| 　ApplyControl | 0.368 | 6.9% | 0.83 | 0.70 | 10.17 |
| 　FighterStamina | 0.060 | 1.1% | 0.14 | 0.18 | 1.81 |
| 　FighterStanding | 0.242 | 4.5% | 0.40 | 0.42 | 1.18 |
| 　FighterDown | 0.021 | 0.4% | 0.21 | 0.00 | 9.94 |
| 　ControlTail | 0.014 | 0.3% | 0.02 | 0.02 | 0.19 |
| PreBepu | 0.025 | 0.5% | 0.04 | 0.04 | 0.35 |
| 　Remember | 0.012 | 0.2% | 0.02 | 0.02 | 0.19 |
| Bepu | 0.670 | 12.5% | 1.63 | 1.69 | 14.52 |
| CanvasImpacts | 0.014 | 0.3% | 0.02 | 0.02 | 8.77 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| Weapons | 3.919 | 73.3% | 19.14 | 20.16 | 30.83 |
| 　MayTouch | 0.057 | 1.1% | 0.11 | 0.10 | 0.20 |
| 　SweepSetup | 0.218 | 4.1% | 0.85 | 1.17 | 13.16 |
| 　SetupRelative | 0.062 | 1.2% | 0.12 | 0.12 | 0.31 |
| 　SetupFar | 0.037 | 0.7% | 0.11 | 0.12 | 0.23 |
| 　SweepRun | 3.334 | 62.3% | 16.51 | 16.71 | 22.91 |
| 　RunCut | 3.274 | 61.2% | 16.16 | 16.39 | 22.12 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.047 | 0.9% | 0.29 | 0.26 | 1.21 |
| 　Snap | 0.114 | 2.1% | 0.65 | 0.74 | 11.49 |
| 　SnapStiffness | 0.020 | 0.4% | 0.14 | 0.16 | 11.29 |
| 　SnapFind | 0.090 | 1.7% | 0.43 | 0.41 | 0.86 |
| 　SnapSplit | 0.001 | 0.0% | 0.08 | 0.16 | 3.72 |
| 　Bend | 0.009 | 0.2% | 0.06 | 0.06 | 0.70 |
| 　Cut | 0.034 | 0.6% | 0.55 | 0.95 | 18.13 |
| 　Debris | 0.006 | 0.1% | 0.05 | 0.05 | 0.29 |
| 　WeaponClash | 0.592 | 11.1% | 4.36 | 4.52 | 17.67 |
| 　ClashAfter | 0.002 | 0.0% | 0.02 | 0.02 | 0.88 |
| 　ClashPush | 0.004 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　ContactSelf | 0.933 | 17.4% | 0.75 | 0.64 | 5.86 |
| 　ContactOther | 1.882 | 35.2% | 11.21 | 11.68 | 19.48 |
| 　ContactRepass | 0.341 | 6.4% | 1.94 | 2.05 | 5.21 |
| 　ContactClash | 0.569 | 10.6% | 4.30 | 4.45 | 17.59 |
| Disconnect | 0.003 | 0.1% | 0.02 | 0.03 | 0.56 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.00 | 0.25 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.061 | 1.1% | 0.43 | 0.44 | 4.03 |
| After | 0.011 | 0.2% | 0.03 | 0.02 | 0.51 |
| PostStep | 0.045 | 0.8% | 1.70 | 3.35 | 79.38 |
| 　PostDebris | 0.025 | 0.5% | 0.03 | 0.02 | 0.25 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.16 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.018 | 0.3% | 1.66 | 3.31 | 79.38 |
| 　RoundWorld | 0.000 | 0.0% | 0.02 | 0.03 | 0.72 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.38 |
| 　RoundBodies | 0.013 | 0.2% | 1.33 | 2.66 | 63.83 |
| 　BodyGrid | 0.007 | 0.1% | 0.75 | 1.49 | 35.76 |
| 　BodyRigid | 0.001 | 0.0% | 0.07 | 0.15 | 3.60 |
| 　BodyParts | 0.002 | 0.0% | 0.16 | 0.32 | 7.75 |
| 　BodyBridges | 0.003 | 0.1% | 0.34 | 0.69 | 16.55 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.58 | 14.00 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.15 |
| 　KernelPrepare | 1.834 | 34.3% | 8.99 | 8.97 | 12.84 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelBlow | 1.426 | 26.7% | 7.10 | 7.35 | 15.16 |
| 　FinishReplay | 0.004 | 0.1% | 0.03 | 0.03 | 0.10 |
| 　KernelPrepareMiss | 1.483 | 27.7% | 7.17 | 7.29 | 11.38 |
| 　KernelBlowMiss | 0.132 | 2.5% | 0.70 | 0.69 | 1.69 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.8 / 2.5 | 2.9 / 2.2 | 3% | 0.933 / 0.64 | 3% |
| 相手の体（最初の掃き） | 21.6 / 27.2 | 10.7 / 46.8 | 55% | 1.882 / 11.68 | 62% |
| 掃き直し（2 回目以降） | 1.5 / 4.0 | 3.0 / 17.0 | 20% | 0.341 / 2.05 | 11% |
| 武器どうし | 20.3 / 20.7 | 4.2 / 19.5 | 23% | 0.569 / 4.45 | 24% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 21 / 86、Candidates 36269 / 178720、ScanSamples 98 / 467、ChunksTested 169 / 690、BridgeCells 0 / 0、FilledRebuildCells 1198 / 25627、BeamRebuildCells 348 / 3120、DistanceRebuildCells 381 / 6719、ChunksCleared 179 / 1085、NearSweepsSelf 3 / 3、NearSweepsOther 11 / 46、NearSweepsRepass 3 / 16、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 22 / 30、CallsRepass 2 / 4、CallsClash 20 / 23

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.55 s: **81.2**（破片 0、GC0 7）: PostStep 79.4・PostRound 79.4・RoundBodies 63.8・BodyGrid 35.8・BodyBridges 16.6・RoundArm 14.0・BodyParts 7.7・BodyRigid 3.6・Weapons 0.8・ContactSelf 0.7・RoundWorld 0.7・SweepRun 0.7・RunCut 0.7・Bepu 0.6・KernelBlow 0.5・RoundSpawn 0.4・Control 0.4
- 種 1 の 9.97 s: **33.6**（破片 0、GC0 0）: Weapons 30.8・WeaponClash 17.7・ContactClash 17.6・SweepSetup 13.2・SweepRun 11.6・RunCut 11.3・ContactOther 10.7・KernelPrepare 6.0・KernelBlow 5.2・Snap 4.9・KernelPrepareMiss 4.7・SnapSplit 3.7・Control 1.4・ContactSelf 1.2・Perception 0.9・KernelBlowMiss 0.9・Bepu 0.7・Cut 0.7・SnapStiffness 0.6・SnapFind 0.6・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.3・FighterSplit 0.3
- 種 2 の 1.78 s: **27.6**（破片 0、GC0 0）: Weapons 24.8・SweepRun 22.9・RunCut 22.1・ContactOther 19.5・KernelBlow 15.2・KernelPrepare 6.9・KernelPrepareMiss 5.6・WeaponClash 2.4・ContactClash 2.3・ContactRepass 2.2・Bepu 1.4・KernelBlowMiss 1.1・Control 1.0・RunMass 0.7・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・SweepSetup 0.5・SnapFind 0.4・Cut 0.4・Perception 0.4・FighterStanding 0.3・FighterSplit 0.3
- 種 1 の 5.48 s: **26.7**（破片 0、GC0 0）: Weapons 12.5・Bepu 12.3・SweepRun 10.3・RunCut 9.9・ContactOther 7.1・KernelPrepare 5.6・KernelPrepareMiss 5.2・KernelBlow 4.2・ContactRepass 1.7・WeaponClash 1.4・ContactClash 1.4・Control 1.3・ContactSelf 1.2・Cut 0.7・DriveFighter 0.7・ApplyControl 0.7・KernelBlowMiss 0.6・Perception 0.5・FighterStanding 0.5・FighterSplit 0.5・SweepSetup 0.4・RunMass 0.4・Bend 0.3
- 種 1 の 1.98 s: **25.5**（破片 0、GC0 0）: Weapons 22.0・SweepRun 19.8・RunCut 19.7・ContactOther 12.2・KernelPrepare 11.9・KernelPrepareMiss 10.3・KernelBlow 7.7・WeaponClash 5.7・ContactClash 5.6・ContactRepass 3.3・Bepu 1.8・Control 1.2・DriveFighter 0.9・ApplyControl 0.9・SweepSetup 0.8・Snap 0.7・FighterStanding 0.6・KernelBlowMiss 0.6・SnapFind 0.5
- 種 1 の 29.42 s: **25.1**（破片 1、GC0 0）: Weapons 23.7・Cut 18.1・SweepRun 4.7・RunCut 4.6・ContactOther 4.3・KernelPrepare 2.9・KernelPrepareMiss 2.5・KernelBlow 1.7・Bepu 0.6・Control 0.6・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.3
- 種 2 の 23.48 s: **25.1**（破片 0、GC0 1）: Weapons 21.9・SweepRun 19.5・RunCut 18.8・ContactOther 17.2・KernelPrepare 9.6・KernelBlow 9.1・KernelPrepareMiss 7.7・ContactRepass 3.0・Control 1.2・Bepu 1.0・WeaponClash 1.0・ContactClash 0.9・KernelBlowMiss 0.9・FighterSplit 0.8・RunMass 0.7・SweepSetup 0.6・Perception 0.6・DriveFighter 0.5・Snap 0.5・ApplyControl 0.5・SnapFind 0.4・FighterStanding 0.4
- 種 1 の 15.57 s: **25.0**（破片 0、GC0 0）: Weapons 21.8・SweepRun 19.3・RunCut 18.5・ContactOther 15.3・KernelBlow 10.9・KernelPrepare 7.6・KernelPrepareMiss 5.0・WeaponClash 4.2・ContactClash 4.1・FighterSplit 1.2・Bepu 1.0・Control 1.0・ContactRepass 0.9・Snap 0.8・SnapFind 0.7・RunMass 0.7・DriveFighter 0.6・ApplyControl 0.6・SweepSetup 0.6・ContactSelf 0.6・KernelBlowMiss 0.5・FighterStanding 0.4
- 種 1 の 15.05 s: **24.9**（破片 0、GC0 0）: Weapons 19.2・SweepRun 18.0・RunCut 17.7・ContactOther 11.5・KernelPrepare 11.2・KernelPrepareMiss 9.5・KernelBlow 6.4・FighterSplit 4.0・ContactRepass 3.1・WeaponClash 2.4・ContactClash 2.3・ContactSelf 1.9・Bepu 0.9・Control 0.7・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・Snap 0.4・SnapFind 0.3
- 種 2 の 1.77 s: **24.8**（破片 0、GC0 1）: Weapons 21.3・SweepRun 19.0・RunCut 18.3・ContactOther 13.3・KernelPrepare 9.3・KernelBlow 8.8・KernelPrepareMiss 8.2・WeaponClash 5.6・ContactClash 5.5・Control 2.5・DriveFighter 2.2・ApplyControl 2.2・FighterStamina 1.8・ContactRepass 1.7・KernelBlowMiss 1.5・Bepu 0.9・Snap 0.8・RunMass 0.6・SweepSetup 0.5・Cut 0.5・SnapStiffness 0.4・SnapFind 0.3・FighterStanding 0.3

