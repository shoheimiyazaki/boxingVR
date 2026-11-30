## perf katana（2026-12-01 07:49、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 17.2 s。物理 111・判断 78。
チェックサム（計測あり）: dbfc7a72e19bc613 d138dd3dab14bfff
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.50 | 1.97 | 11.42 | 18.57 | 126.76 | 1.7% | 438 / 7 |
| 飛んでいる破片の数（描画の粒） | 201 | 166 | 560 | 795 | 888 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.545 | 15.6% | 1.70 | 2.27 | 11.81 |
| 　Perception | 0.143 | 4.1% | 0.53 | 0.77 | 10.53 |
| 　BotRead | 0.021 | 0.6% | 0.07 | 0.08 | 0.95 |
| 　DriveFighter | 0.364 | 10.4% | 1.06 | 1.37 | 11.48 |
| 　ApplyControl | 0.353 | 10.1% | 1.04 | 1.35 | 11.47 |
| 　FighterStamina | 0.059 | 1.7% | 0.13 | 0.14 | 1.00 |
| 　FighterStanding | 0.226 | 6.4% | 0.58 | 0.64 | 1.69 |
| 　FighterDown | 0.030 | 0.8% | 0.24 | 0.47 | 11.19 |
| 　ControlTail | 0.013 | 0.4% | 0.03 | 0.03 | 0.21 |
| PreBepu | 0.023 | 0.7% | 0.05 | 0.05 | 3.01 |
| 　Remember | 0.011 | 0.3% | 0.02 | 0.02 | 0.09 |
| Bepu | 0.643 | 18.4% | 2.45 | 3.55 | 16.02 |
| CanvasImpacts | 0.013 | 0.4% | 0.03 | 0.03 | 8.66 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.02 | 0.38 |
| Weapons | 2.159 | 61.7% | 17.44 | 18.12 | 30.88 |
| 　MayTouch | 0.048 | 1.4% | 0.08 | 0.07 | 0.54 |
| 　SweepSetup | 0.158 | 4.5% | 0.77 | 0.85 | 12.00 |
| 　SetupRelative | 0.041 | 1.2% | 0.10 | 0.09 | 0.37 |
| 　SetupFar | 0.028 | 0.8% | 0.11 | 0.11 | 0.30 |
| 　SweepRun | 1.680 | 48.0% | 14.42 | 14.59 | 25.37 |
| 　RunCut | 1.634 | 46.7% | 14.05 | 14.16 | 24.73 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.00 | 0.04 |
| 　RunMass | 0.034 | 1.0% | 0.30 | 0.36 | 2.69 |
| 　Snap | 0.113 | 3.2% | 1.34 | 1.73 | 19.10 |
| 　SnapStiffness | 0.021 | 0.6% | 0.63 | 1.08 | 18.90 |
| 　SnapFind | 0.088 | 2.5% | 0.69 | 0.64 | 1.65 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 5.13 |
| 　Bend | 0.008 | 0.2% | 0.11 | 0.15 | 1.85 |
| 　Cut | 0.026 | 0.7% | 0.23 | 0.21 | 2.55 |
| 　Debris | 0.005 | 0.2% | 0.11 | 0.15 | 2.19 |
| 　WeaponClash | 0.552 | 15.8% | 6.57 | 7.12 | 20.12 |
| 　ClashAfter | 0.003 | 0.1% | 0.09 | 0.13 | 2.13 |
| 　ClashPush | 0.003 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　ContactSelf | 0.500 | 14.3% | 0.91 | 0.72 | 7.56 |
| 　ContactOther | 0.840 | 24.0% | 8.45 | 8.99 | 21.18 |
| 　ContactRepass | 0.123 | 3.5% | 0.95 | 0.75 | 2.77 |
| 　ContactClash | 0.532 | 15.2% | 6.44 | 6.96 | 20.02 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.22 | 5.23 |
| Kicks | 0.002 | 0.1% | 0.01 | 0.00 | 0.27 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.046 | 1.3% | 0.22 | 0.16 | 9.78 |
| After | 0.007 | 0.2% | 0.03 | 0.05 | 0.54 |
| PostStep | 0.050 | 1.4% | 2.65 | 5.25 | 124.76 |
| 　PostDebris | 0.021 | 0.6% | 0.04 | 0.04 | 0.13 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.37 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.027 | 0.8% | 2.60 | 5.20 | 124.76 |
| 　KernelPrepare | 0.820 | 23.4% | 5.06 | 4.61 | 8.31 |
| 　KernelPose | 0.005 | 0.1% | 0.04 | 0.04 | 0.08 |
| 　KernelBlow | 0.801 | 22.9% | 8.90 | 9.47 | 19.78 |
| 　FinishReplay | 0.004 | 0.1% | 0.04 | 0.04 | 0.10 |
| 　KernelPrepareMiss | 0.650 | 18.6% | 4.00 | 3.69 | 7.45 |
| 　KernelBlowMiss | 0.133 | 3.8% | 1.64 | 1.73 | 4.79 |
| （枠の外） | 0.006 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.5 | 2.8 / 2.1 | 3% | 0.500 / 0.72 | 4% |
| 相手の体（最初の掃き） | 15.8 / 15.4 | 7.1 / 34.6 | 55% | 0.840 / 8.99 | 52% |
| 掃き直し（2 回目以降） | 1.2 / 2.4 | 2.0 / 9.1 | 14% | 0.123 / 0.75 | 4% |
| 武器どうし | 12.1 / 9.4 | 4.0 / 17.1 | 27% | 0.532 / 6.96 | 40% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 16 / 74、Candidates 11120 / 66622、ScanSamples 182 / 930、ChunksTested 208 / 1034、BridgeCells 0 / 0、FilledRebuildCells 825 / 14847、BeamRebuildCells 310 / 8126、DistanceRebuildCells 270 / 3930、ChunksCleared 274 / 2284、NearSweepsSelf 3 / 3、NearSweepsOther 7 / 39、NearSweepsRepass 2 / 13、NearSweepsClash 4 / 20、CallsSelf 3 / 3、CallsOther 16 / 16、CallsRepass 1 / 3、CallsClash 12 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **126.8**（破片 0、GC0 9）: PostStep 124.8・PostRound 124.8・Bepu 0.8・Control 0.6・Weapons 0.6・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4・SweepRun 0.4・RunCut 0.4
- 種 1 の 1.82 s: **37.3**（破片 0、GC0 0）: Weapons 25.3・SweepRun 21.6・RunCut 21.2・KernelBlow 15.3・WeaponClash 14.7・ContactClash 14.5・Bepu 9.7・ContactOther 9.6・KernelPrepare 5.8・KernelPrepareMiss 4.6・KernelBlowMiss 3.9・Snap 2.4・SnapStiffness 1.3・Control 1.3・DriveFighter 1.0・SnapFind 1.0・ApplyControl 1.0・FighterStanding 0.7・SweepSetup 0.6・After 0.5・ContactRepass 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 1.80 s: **35.5**（破片 0、GC0 1）: Weapons 30.9・SweepRun 25.4・RunCut 24.7・KernelBlow 19.8・WeaponClash 19.1・ContactClash 16.9・ContactOther 11.1・KernelPrepare 4.8・KernelBlowMiss 4.8・KernelPrepareMiss 4.1・Bepu 2.8・Debris 2.2・ClashAfter 2.1・Snap 1.8・Control 1.6・DriveFighter 1.2・ApplyControl 1.1・SnapStiffness 1.1・FighterStanding 0.8・SweepSetup 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.4
- 種 1 の 12.33 s: **32.3**（破片 0、GC0 0）: Weapons 25.0・WeaponClash 16.8・ContactClash 16.6・SweepRun 13.5・RunCut 13.0・SweepSetup 9.7・KernelPrepare 6.7・KernelBlow 6.2・ContactOther 5.6・Disconnect 5.2・KernelPrepareMiss 5.1・ContactRepass 1.7・Snap 1.2・KernelBlowMiss 1.0・Bepu 1.0・Control 0.7・SnapFind 0.7・ContactSelf 0.6・SnapStiffness 0.5・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4
- 種 1 の 6.02 s: **28.2**（破片 0、GC0 1）: Weapons 24.6・SweepRun 20.7・RunCut 19.9・KernelBlow 18.1・ContactOther 15.6・ContactSelf 7.6・KernelPrepare 1.7・Control 1.7・SweepSetup 1.1・KernelPrepareMiss 1.1・Bepu 1.0・Bend 1.0・DriveFighter 1.0・ApplyControl 0.9・Cut 0.8・RunMass 0.7・FighterStanding 0.6・FighterSplit 0.6・Perception 0.6・Snap 0.5・SnapFind 0.4・KernelBlowMiss 0.4
- 種 2 の 5.17 s: **27.9**（破片 0、GC0 0）: Bepu 16.0・Control 11.6・DriveFighter 11.5・ApplyControl 11.5・FighterDown 11.2
- 種 1 の 1.90 s: **27.8**（破片 0、GC0 0）: Weapons 23.5・SweepRun 21.1・RunCut 21.1・ContactOther 15.1・KernelBlow 14.0・WeaponClash 7.2・ContactClash 7.1・KernelPrepare 7.0・KernelPrepareMiss 5.8・KernelBlowMiss 2.7・Bepu 2.6・Control 1.4・Snap 1.2・SnapFind 1.1・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.8・ContactRepass 0.7・SweepSetup 0.5
- 種 2 の 1.78 s: **26.8**（破片 0、GC0 0）: Weapons 25.0・SweepRun 23.6・RunCut 22.9・ContactOther 21.2・KernelBlow 18.5・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.3・KernelBlowMiss 1.7・ContactRepass 1.0・Bepu 0.8・Control 0.8・RunMass 0.6・Snap 0.4・DriveFighter 0.4・SweepSetup 0.4・ApplyControl 0.4・SnapFind 0.4・Perception 0.3・Cut 0.3
- 種 1 の 13.13 s: **25.3**（破片 0、GC0 0）: Bepu 13.3・Weapons 10.0・SweepRun 8.4・RunCut 7.9・ContactOther 6.0・KernelBlow 4.4・KernelPrepare 3.5・WeaponClash 2.4・KernelPrepareMiss 2.4・ContactClash 2.4・Control 1.7・Perception 1.1・ContactRepass 0.7・Snap 0.7・DriveFighter 0.6・KernelBlowMiss 0.6・ApplyControl 0.6・SnapFind 0.6・FighterStanding 0.5・ContactSelf 0.5・RunMass 0.4・SweepSetup 0.3
- 種 1 の 0.77 s: **25.1**（破片 0、GC0 1）: Weapons 20.3・WeaponClash 20.1・ContactClash 20.0・Snap 19.1・SnapStiffness 18.9・Control 2.4・Bepu 2.2・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.4・SweepRun 0.8・RunCut 0.7・KernelBlow 0.5

