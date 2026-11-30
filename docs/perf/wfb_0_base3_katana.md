## perf katana（2026-12-01 00:51、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.2 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.55 | 3.40 | 12.12 | 18.49 | 120.86 | 1.8% | 593 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.585 | 12.9% | 1.68 | 1.99 | 10.63 |
| 　Perception | 0.143 | 3.1% | 0.54 | 0.72 | 9.45 |
| 　BotRead | 0.020 | 0.4% | 0.07 | 0.07 | 0.93 |
| 　DriveFighter | 0.405 | 8.9% | 1.02 | 1.16 | 10.14 |
| 　ApplyControl | 0.383 | 8.4% | 0.83 | 0.81 | 4.10 |
| 　FighterStamina | 0.058 | 1.3% | 0.13 | 0.13 | 0.41 |
| 　FighterStanding | 0.265 | 5.8% | 0.58 | 0.55 | 3.52 |
| 　FighterDown | 0.019 | 0.4% | 0.00 | 0.01 | 3.51 |
| 　ControlTail | 0.014 | 0.3% | 0.04 | 0.03 | 0.25 |
| PreBepu | 0.022 | 0.5% | 0.05 | 0.05 | 0.49 |
| 　Remember | 0.010 | 0.2% | 0.02 | 0.02 | 0.19 |
| Bepu | 0.700 | 15.4% | 1.88 | 2.13 | 14.74 |
| CanvasImpacts | 0.014 | 0.3% | 0.03 | 0.03 | 9.04 |
| FistHits | 0.005 | 0.1% | 0.01 | 0.01 | 0.16 |
| Weapons | 3.096 | 68.1% | 17.13 | 18.47 | 29.88 |
| 　MayTouch | 0.054 | 1.2% | 0.09 | 0.09 | 0.31 |
| 　SweepSetup | 0.219 | 4.8% | 0.61 | 0.58 | 11.01 |
| 　SetupRelative | 0.075 | 1.6% | 0.16 | 0.15 | 0.41 |
| 　SetupFar | 0.036 | 0.8% | 0.11 | 0.11 | 0.31 |
| 　SweepRun | 2.408 | 53.0% | 13.99 | 14.64 | 27.07 |
| 　RunCut | 2.353 | 51.8% | 13.44 | 14.06 | 26.22 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　RunMass | 0.040 | 0.9% | 0.48 | 0.51 | 2.15 |
| 　Snap | 0.176 | 3.9% | 1.10 | 1.48 | 17.60 |
| 　SnapStiffness | 0.025 | 0.6% | 0.56 | 0.96 | 17.50 |
| 　SnapFind | 0.147 | 3.2% | 0.52 | 0.51 | 0.95 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.60 |
| 　Bend | 0.008 | 0.2% | 0.11 | 0.07 | 1.16 |
| 　Cut | 0.029 | 0.6% | 0.67 | 1.01 | 17.77 |
| 　Debris | 0.005 | 0.1% | 0.12 | 0.17 | 2.05 |
| 　WeaponClash | 0.524 | 11.5% | 4.28 | 4.88 | 18.43 |
| 　ClashAfter | 0.003 | 0.1% | 0.07 | 0.12 | 2.00 |
| 　ClashPush | 0.034 | 0.7% | 0.01 | 0.01 | 1.57 |
| 　ContactSelf | 1.214 | 26.7% | 2.42 | 2.38 | 10.49 |
| 　ContactOther | 0.993 | 21.8% | 8.33 | 8.80 | 24.19 |
| 　ContactRepass | 0.175 | 3.9% | 1.03 | 1.00 | 4.02 |
| 　ContactClash | 0.474 | 10.4% | 4.17 | 4.72 | 18.34 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.70 |
| Kicks | 0.002 | 0.0% | 0.01 | 0.01 | 0.26 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.056 | 1.2% | 0.55 | 0.65 | 8.46 |
| After | 0.007 | 0.2% | 0.04 | 0.05 | 0.61 |
| PostStep | 0.048 | 1.1% | 2.52 | 4.96 | 117.49 |
| 　PostDebris | 0.021 | 0.5% | 0.06 | 0.06 | 0.24 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.19 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.025 | 0.6% | 2.45 | 4.90 | 117.48 |
| 　KernelPrepare | 1.302 | 28.6% | 4.84 | 5.05 | 8.93 |
| 　KernelPose | 0.005 | 0.1% | 0.03 | 0.04 | 0.29 |
| 　KernelBlow | 1.035 | 22.8% | 8.52 | 8.93 | 20.52 |
| 　FinishReplay | 0.005 | 0.1% | 0.04 | 0.04 | 4.53 |
| 　KernelPrepareMiss | 1.016 | 22.4% | 3.70 | 3.92 | 7.29 |
| 　KernelBlowMiss | 0.160 | 3.5% | 0.70 | 0.81 | 2.60 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.2 / 10.8 | 9.4 / 9.2 | 12% | 1.214 / 2.38 | 14% |
| 相手の体（最初の掃き） | 15.2 / 17.7 | 8.9 / 37.5 | 50% | 0.993 / 8.80 | 52% |
| 掃き直し（2 回目以降） | 2.3 / 3.6 | 2.7 / 12.0 | 16% | 0.175 / 1.00 | 6% |
| 武器どうし | 11.6 / 9.4 | 3.6 / 16.0 | 21% | 0.474 / 4.72 | 28% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 74、Candidates 18363 / 66282、ScanSamples 210 / 936、ChunksTested 325 / 1160、BridgeCells 0 / 0、FilledRebuildCells 616 / 14631、BeamRebuildCells 316 / 8091、DistanceRebuildCells 295 / 53、ChunksCleared 352 / 2040、NearSweepsSelf 9 / 9、NearSweepsOther 9 / 37、NearSweepsRepass 3 / 13、NearSweepsClash 4 / 16、CallsSelf 9 / 11、CallsOther 15 / 18、CallsRepass 2 / 4、CallsClash 12 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **120.9**（破片 0、GC0 7）: PostStep 117.5・PostRound 117.5・Weapons 1.5・ContactSelf 1.3・SweepRun 1.1・RunCut 1.1・Bepu 1.0・Control 0.8・KernelPrepare 0.6・DriveFighter 0.6・ApplyControl 0.5・KernelPrepareMiss 0.4・KernelBlow 0.4
- 種 2 の 1.78 s: **33.0**（破片 0、GC0 1）: Weapons 29.9・SweepRun 27.1・RunCut 26.2・ContactOther 24.2・KernelBlow 20.5・KernelPrepare 5.3・KernelPrepareMiss 4.5・WeaponClash 2.8・ContactClash 2.8・KernelBlowMiss 2.1・ContactRepass 2.0・Control 1.9・SweepSetup 1.3・Perception 1.2・Bepu 0.9・RunMass 0.7・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・Cut 0.4・SnapFind 0.4・FighterStanding 0.4
- 種 1 の 1.82 s: **32.5**（破片 0、GC0 0）: Weapons 19.2・SweepRun 15.9・RunCut 15.5・WeaponClash 10.9・Bepu 10.7・ContactClash 10.6・KernelBlow 9.3・ContactOther 7.4・KernelPrepare 6.0・KernelPrepareMiss 4.7・Snap 1.8・Control 1.4・SnapStiffness 1.3・DriveFighter 1.1・KernelBlowMiss 1.1・ApplyControl 1.1・FighterStanding 0.8・SweepSetup 0.6・After 0.6・SnapFind 0.5・ContactRepass 0.4・FighterSplit 0.4・RunMass 0.3
- 種 1 の 16.70 s: **31.5**（破片 1、GC0 1）: Weapons 22.7・Cut 17.8・Control 7.9・DriveFighter 7.7・SweepRun 3.6・RunCut 3.6・KernelPrepare 2.0・ContactOther 1.8・KernelPrepareMiss 1.6・WeaponClash 1.5・KernelBlow 1.5・ContactClash 1.5・ContactSelf 1.2・Bepu 0.7・Snap 0.5・SnapFind 0.5・ApplyControl 0.4・KernelBlowMiss 0.4
- 種 1 の 5.22 s: **28.5**（破片 0、GC0 0）: Weapons 16.2・SweepRun 14.6・RunCut 13.6・Control 10.6・Perception 9.5・KernelBlow 8.9・ContactOther 7.0・ContactSelf 4.7・KernelPrepare 4.7・KernelPrepareMiss 3.5・WeaponClash 3.5・ContactClash 3.5・Bepu 1.0・RunMass 0.9・DriveFighter 0.7・ApplyControl 0.7・KernelBlowMiss 0.6・FighterStanding 0.5・Snap 0.5・ContactRepass 0.4・BotRead 0.4・SnapFind 0.4・SweepSetup 0.4・FighterSplit 0.4・Cut 0.3
- 種 1 の 1.80 s: **28.5**（破片 0、GC0 1）: Weapons 23.6・SweepRun 18.8・RunCut 18.1・WeaponClash 15.0・KernelBlow 13.1・ContactClash 12.9・ContactOther 7.9・KernelPrepare 4.9・KernelPrepareMiss 4.2・Bepu 2.9・Debris 2.1・ClashAfter 2.0・Control 1.6・Snap 1.3・KernelBlowMiss 1.2・DriveFighter 1.2・ApplyControl 1.1・SnapStiffness 1.0・FighterStanding 0.8・SweepSetup 0.6・RunMass 0.6・Cut 0.3
- 種 1 の 6.02 s: **28.3**（破片 0、GC0 0）: Weapons 20.4・SweepRun 17.9・RunCut 16.6・KernelBlow 13.6・ContactSelf 9.9・ContactOther 9.3・FighterSplit 5.7・KernelPrepare 3.0・KernelPrepareMiss 1.6・RunMass 1.3・Control 1.2・Snap 1.0・Bepu 0.9・SnapFind 0.8・DriveFighter 0.8・ApplyControl 0.7・FighterStanding 0.5・KernelBlowMiss 0.5・SweepSetup 0.4・Cut 0.4・ContactRepass 0.4・Perception 0.3
- 種 1 の 6.17 s: **27.4**（破片 0、GC0 0）: Weapons 14.1・SweepRun 11.9・RunCut 11.3・Bepu 10.1・ContactOther 8.1・KernelBlow 7.5・KernelPrepare 3.8・ContactSelf 3.5・KernelPrepareMiss 3.0・Control 2.4・DriveFighter 2.0・ApplyControl 1.5・ContactRepass 1.4・KernelBlowMiss 1.1・FighterStanding 0.8・FighterSplit 0.6・Snap 0.6・SweepSetup 0.5・RunMass 0.5・SnapFind 0.5
- 種 1 の 1.90 s: **24.9**（破片 0、GC0 0）: Weapons 20.0・SweepRun 18.2・RunCut 18.1・ContactOther 12.9・KernelBlow 10.8・KernelPrepare 7.2・KernelPrepareMiss 6.0・WeaponClash 5.9・ContactClash 5.8・Bepu 3.0・Control 1.5・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.8・KernelBlowMiss 0.7・ContactRepass 0.7・Snap 0.6・SnapFind 0.5・SweepSetup 0.5
- 種 1 の 5.23 s: **23.5**（破片 0、GC0 1）: Weapons 20.8・SweepRun 18.7・RunCut 18.2・KernelBlow 13.6・ContactSelf 10.5・ContactOther 6.3・KernelPrepare 4.5・KernelPrepareMiss 3.3・WeaponClash 2.6・ContactClash 2.6・Control 1.1・Bepu 1.0・ContactRepass 0.7・DriveFighter 0.7・KernelBlowMiss 0.7・ApplyControl 0.7・Snap 0.6・SweepSetup 0.6・SnapFind 0.5・RunMass 0.5・FighterStanding 0.4・FighterSplit 0.4・Cut 0.3・Perception 0.3

