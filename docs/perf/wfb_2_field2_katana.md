## perf katana（2026-12-01 09:36、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.8 s。物理 111・判断 78。
チェックサム（計測あり）: a6a59e20b98fa740 daeb95ea67e77a79
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.29 | 3.25 | 15.40 | 21.24 | 82.70 | 3.5% | 583 / 9 |
| 飛んでいる破片の数（描画の粒） | 267 | 256 | 618 | 753 | 851 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.573 | 10.8% | 1.13 | 1.20 | 10.59 |
| 　Perception | 0.165 | 3.1% | 0.36 | 0.29 | 9.38 |
| 　BotRead | 0.020 | 0.4% | 0.06 | 0.07 | 0.93 |
| 　DriveFighter | 0.372 | 7.0% | 0.68 | 0.80 | 10.25 |
| 　ApplyControl | 0.360 | 6.8% | 0.66 | 0.78 | 10.24 |
| 　FighterStamina | 0.057 | 1.1% | 0.11 | 0.13 | 0.84 |
| 　FighterStanding | 0.240 | 4.5% | 0.46 | 0.55 | 1.07 |
| 　FighterDown | 0.022 | 0.4% | 0.00 | 0.00 | 10.00 |
| 　ControlTail | 0.013 | 0.2% | 0.02 | 0.03 | 0.25 |
| PreBepu | 0.025 | 0.5% | 0.04 | 0.05 | 0.38 |
| 　Remember | 0.011 | 0.2% | 0.02 | 0.02 | 0.25 |
| Bepu | 0.646 | 12.2% | 1.27 | 1.20 | 13.86 |
| CanvasImpacts | 0.013 | 0.2% | 0.02 | 0.03 | 7.83 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.17 |
| Weapons | 3.906 | 73.9% | 20.82 | 22.55 | 32.12 |
| 　MayTouch | 0.056 | 1.1% | 0.10 | 0.08 | 0.18 |
| 　SweepSetup | 0.215 | 4.1% | 0.92 | 1.22 | 13.38 |
| 　SetupRelative | 0.061 | 1.1% | 0.13 | 0.12 | 0.29 |
| 　SetupFar | 0.037 | 0.7% | 0.14 | 0.15 | 0.28 |
| 　SweepRun | 3.325 | 62.9% | 17.81 | 18.41 | 23.76 |
| 　RunCut | 3.267 | 61.8% | 17.50 | 18.17 | 23.66 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.01 | 0.02 |
| 　RunMass | 0.047 | 0.9% | 0.26 | 0.17 | 1.25 |
| 　Snap | 0.118 | 2.2% | 0.90 | 1.24 | 10.42 |
| 　SnapStiffness | 0.019 | 0.4% | 0.16 | 0.24 | 10.22 |
| 　SnapFind | 0.096 | 1.8% | 0.65 | 0.83 | 1.54 |
| 　SnapSplit | 0.001 | 0.0% | 0.08 | 0.16 | 3.82 |
| 　Bend | 0.008 | 0.2% | 0.06 | 0.06 | 0.86 |
| 　Cut | 0.033 | 0.6% | 0.55 | 0.93 | 18.42 |
| 　Debris | 0.006 | 0.1% | 0.04 | 0.04 | 0.31 |
| 　WeaponClash | 0.602 | 11.4% | 5.44 | 7.60 | 18.17 |
| 　ClashAfter | 0.002 | 0.0% | 0.03 | 0.04 | 1.27 |
| 　ClashPush | 0.004 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　ContactSelf | 0.919 | 17.4% | 0.60 | 0.40 | 5.26 |
| 　ContactOther | 1.878 | 35.5% | 11.82 | 11.41 | 19.82 |
| 　ContactRepass | 0.341 | 6.4% | 2.05 | 1.80 | 5.42 |
| 　ContactClash | 0.579 | 11.0% | 5.38 | 7.51 | 18.09 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.02 | 0.58 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.23 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.26 |
| FighterSplit | 0.055 | 1.0% | 0.36 | 0.33 | 4.22 |
| After | 0.010 | 0.2% | 0.03 | 0.05 | 0.51 |
| PostStep | 0.044 | 0.8% | 1.73 | 3.42 | 80.93 |
| 　PostDebris | 0.024 | 0.5% | 0.03 | 0.03 | 0.11 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.12 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.018 | 0.3% | 1.69 | 3.37 | 80.93 |
| 　RoundWorld | 0.000 | 0.0% | 0.01 | 0.03 | 0.67 |
| 　RoundSpawn | 0.000 | 0.0% | 0.01 | 0.02 | 0.36 |
| 　RoundBodies | 0.014 | 0.3% | 1.36 | 2.72 | 65.35 |
| 　BodyGrid | 0.007 | 0.1% | 0.70 | 1.41 | 33.81 |
| 　BodyRigid | 0.001 | 0.0% | 0.07 | 0.14 | 3.41 |
| 　BodyParts | 0.002 | 0.0% | 0.16 | 0.32 | 7.74 |
| 　BodyBridges | 0.004 | 0.1% | 0.42 | 0.84 | 20.17 |
| 　RoundArm | 0.003 | 0.1% | 0.29 | 0.59 | 14.04 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.01 | 0.16 |
| 　KernelPrepare | 1.827 | 34.6% | 9.41 | 9.34 | 12.94 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.04 |
| 　KernelBlow | 1.427 | 27.0% | 8.02 | 8.75 | 15.87 |
| 　FinishReplay | 0.003 | 0.1% | 0.02 | 0.03 | 0.11 |
| 　KernelPrepareMiss | 1.478 | 28.0% | 7.65 | 7.51 | 11.47 |
| 　KernelBlowMiss | 0.143 | 2.7% | 1.28 | 1.69 | 4.62 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.8 / 2.2 | 2.9 / 1.6 | 2% | 0.919 / 0.40 | 2% |
| 相手の体（最初の掃き） | 21.6 / 19.2 | 10.7 / 43.6 | 55% | 1.878 / 11.41 | 54% |
| 掃き直し（2 回目以降） | 1.5 / 3.0 | 3.0 / 12.7 | 16% | 0.341 / 1.80 | 9% |
| 武器どうし | 20.3 / 14.8 | 4.2 / 21.2 | 27% | 0.579 / 7.51 | 36% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 21 / 88、Candidates 36269 / 183513、ScanSamples 98 / 472、ChunksTested 169 / 707、BridgeCells 0 / 0、FilledRebuildCells 1198 / 25735、BeamRebuildCells 348 / 3206、DistanceRebuildCells 381 / 6749、ChunksCleared 179 / 1241、NearSweepsSelf 3 / 2、NearSweepsOther 11 / 49、NearSweepsRepass 3 / 17、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 22 / 27、CallsRepass 2 / 4、CallsClash 20 / 20

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.55 s: **82.7**（破片 0、GC0 6）: PostStep 80.9・PostRound 80.9・RoundBodies 65.3・BodyGrid 33.8・BodyBridges 20.2・RoundArm 14.0・BodyParts 7.7・BodyRigid 3.4・Weapons 0.8・ContactSelf 0.8・SweepRun 0.7・RunCut 0.7・RoundWorld 0.7・Bepu 0.6・KernelBlow 0.5・Control 0.4・RoundSpawn 0.4
- 種 1 の 9.97 s: **34.9**（破片 0、GC0 1）: Weapons 32.1・WeaponClash 18.2・ContactClash 18.1・SweepSetup 13.4・SweepRun 12.2・RunCut 11.9・ContactOther 11.0・KernelPrepare 6.2・KernelBlow 5.6・Snap 5.4・KernelPrepareMiss 4.8・SnapSplit 3.8・ContactSelf 1.5・Control 1.5・Perception 1.0・KernelBlowMiss 1.0・SnapStiffness 0.9・Cut 0.8・Bepu 0.7・SnapFind 0.6・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.4・FighterSplit 0.3
- 種 1 の 2.00 s: **30.0**（破片 0、GC0 1）: Weapons 27.2・SweepRun 23.8・RunCut 23.7・ContactOther 15.3・KernelPrepare 12.6・KernelBlow 10.9・KernelPrepareMiss 10.7・WeaponClash 7.4・ContactClash 7.3・ContactRepass 3.7・KernelBlowMiss 2.4・Bepu 1.3・Control 1.3・Snap 1.2・SnapFind 1.0・SweepSetup 1.0・DriveFighter 1.0・ApplyControl 0.9・FighterStanding 0.6
- 種 1 の 1.98 s: **29.7**（破片 0、GC0 0）: Weapons 26.8・SweepRun 23.6・RunCut 23.5・ContactOther 15.3・KernelPrepare 12.2・KernelBlow 11.3・KernelPrepareMiss 10.6・WeaponClash 7.1・ContactClash 7.0・ContactRepass 3.7・KernelBlowMiss 1.9・Snap 1.4・Bepu 1.2・SnapFind 1.2・Control 1.1・SweepSetup 1.1・DriveFighter 0.9・ApplyControl 0.8・FighterStanding 0.6
- 種 1 の 1.82 s: **29.3**（破片 0、GC0 0）: Weapons 25.4・SweepRun 21.6・RunCut 21.2・WeaponClash 12.8・ContactClash 12.6・ContactOther 11.4・KernelBlow 11.3・KernelPrepare 9.8・KernelPrepareMiss 8.0・KernelBlowMiss 3.9・Snap 2.0・Bepu 1.6・Control 1.4・SnapStiffness 1.1・DriveFighter 1.1・ApplyControl 1.0・SnapFind 0.9・SweepSetup 0.9・ContactRepass 0.7・FighterStanding 0.7・After 0.5・FighterSplit 0.3・RunMass 0.3
- 種 1 の 2.03 s: **28.9**（破片 0、GC0 0）: Weapons 25.9・SweepRun 22.7・RunCut 22.6・KernelPrepare 12.2・WeaponClash 11.2・ContactClash 11.0・ContactOther 10.7・KernelBlow 10.2・KernelPrepareMiss 9.4・ContactRepass 3.3・KernelBlowMiss 2.5・Bepu 1.4・Control 1.3・Snap 1.3・SnapFind 1.1・DriveFighter 1.0・ApplyControl 1.0・SweepSetup 0.9・FighterStanding 0.7
- 種 1 の 2.10 s: **28.6**（破片 0、GC0 0）: Weapons 25.8・SweepRun 23.0・RunCut 22.9・ContactOther 14.4・KernelBlow 12.9・KernelPrepare 10.0・WeaponClash 8.5・ContactClash 8.4・KernelPrepareMiss 7.3・ContactRepass 2.2・KernelBlowMiss 2.0・Control 1.3・Bepu 1.2・Snap 1.2・SnapFind 1.0・DriveFighter 1.0・ApplyControl 0.9・SweepSetup 0.7・FighterStanding 0.7
- 種 2 の 1.78 s: **27.3**（破片 0、GC0 0）: Weapons 25.0・SweepRun 23.3・RunCut 22.5・ContactOther 19.8・KernelBlow 15.9・KernelPrepare 6.6・KernelPrepareMiss 5.3・WeaponClash 2.4・ContactClash 2.4・ContactRepass 2.2・KernelBlowMiss 1.2・Bepu 1.0・Control 1.0・RunMass 0.7・Snap 0.5・DriveFighter 0.5・ApplyControl 0.5・SnapFind 0.4・SweepSetup 0.4・Perception 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 2.13 s: **26.9**（破片 0、GC0 1）: Weapons 23.6・SweepRun 19.8・RunCut 19.6・WeaponClash 11.3・ContactClash 11.2・ContactOther 11.0・KernelPrepare 10.4・KernelBlow 9.1・KernelPrepareMiss 8.6・KernelBlowMiss 1.9・SweepSetup 1.5・Control 1.5・Snap 1.4・Bepu 1.3・SnapFind 1.1・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.7・ContactRepass 0.6
- 種 1 の 1.93 s: **26.3**（破片 0、GC0 0）: Weapons 23.3・SweepRun 20.0・RunCut 19.7・ContactOther 14.5・KernelPrepare 10.3・KernelBlow 9.3・KernelPrepareMiss 8.4・WeaponClash 6.6・ContactClash 6.5・KernelBlowMiss 1.7・Snap 1.6・ContactRepass 1.4・Bepu 1.3・Control 1.2・SnapFind 0.9・DriveFighter 0.9・ApplyControl 0.9・SweepSetup 0.8・FighterStanding 0.6・SnapStiffness 0.6

