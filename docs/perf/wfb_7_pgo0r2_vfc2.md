## perf vfc2（2026-12-01 08:49、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.7 s。物理 111・判断 78。
チェックサム（計測あり）: aca3f600424b4180 e18abdefa6f09646
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.98 | 2.92 | 9.63 | 15.71 | 54.49 | 0.6% | 424 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 155 | 529 | 694 | 875 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.567 | 14.3% | 1.92 | 2.80 | 19.49 |
| 　Perception | 0.102 | 2.6% | 0.17 | 0.16 | 0.77 |
| 　BotRead | 0.080 | 2.0% | 0.92 | 1.72 | 12.48 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.05 | 1.27 |
| 　BotRead2 | 0.005 | 0.1% | 0.11 | 0.22 | 5.17 |
| 　BotChoose | 0.005 | 0.1% | 0.24 | 0.47 | 11.14 |
| 　BotExecute | 0.003 | 0.1% | 0.08 | 0.16 | 2.59 |
| 　DriveFighter | 0.367 | 9.2% | 0.75 | 0.79 | 7.20 |
| 　ApplyControl | 0.352 | 8.9% | 0.60 | 0.49 | 5.60 |
| 　FighterStamina | 0.054 | 1.4% | 0.07 | 0.07 | 1.54 |
| 　FighterStanding | 0.260 | 6.5% | 0.36 | 0.37 | 4.38 |
| 　ControlTail | 0.015 | 0.4% | 0.08 | 0.14 | 3.02 |
| PreBepu | 0.022 | 0.5% | 0.03 | 0.03 | 0.33 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.01 | 0.19 |
| Bepu | 0.706 | 17.8% | 1.31 | 0.75 | 11.77 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.42 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.00 | 0.56 |
| Weapons | 2.547 | 64.1% | 17.74 | 22.56 | 53.29 |
| 　MayTouch | 0.049 | 1.2% | 0.06 | 0.06 | 0.16 |
| 　SweepSetup | 0.175 | 4.4% | 1.23 | 1.39 | 17.22 |
| 　SetupRelative | 0.078 | 2.0% | 0.50 | 0.24 | 1.71 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.04 | 0.43 |
| 　SweepRun | 2.061 | 51.8% | 15.19 | 19.53 | 52.61 |
| 　RunCut | 2.020 | 50.8% | 15.01 | 19.31 | 51.27 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.033 | 0.8% | 0.13 | 0.15 | 0.77 |
| 　Snap | 0.104 | 2.6% | 0.59 | 0.57 | 5.31 |
| 　SnapStiffness | 0.013 | 0.3% | 0.18 | 0.12 | 4.64 |
| 　SnapFind | 0.088 | 2.2% | 0.30 | 0.23 | 0.80 |
| 　SnapSplit | 0.001 | 0.0% | 0.11 | 0.21 | 3.53 |
| 　Bend | 0.007 | 0.2% | 0.03 | 0.05 | 1.14 |
| 　Cut | 0.020 | 0.5% | 0.39 | 0.70 | 15.19 |
| 　Debris | 0.004 | 0.1% | 0.02 | 0.03 | 2.94 |
| 　WeaponClash | 0.185 | 4.6% | 0.99 | 1.69 | 23.43 |
| 　ClashAfter | 0.002 | 0.1% | 0.06 | 0.12 | 2.97 |
| 　ClashPush | 0.039 | 1.0% | 0.02 | 0.02 | 1.19 |
| 　ContactSelf | 0.741 | 18.6% | 10.72 | 16.83 | 52.94 |
| 　ContactOther | 1.305 | 32.8% | 4.57 | 2.65 | 12.61 |
| 　ContactRepass | 0.178 | 4.5% | 0.91 | 0.54 | 5.65 |
| 　ContactClash | 0.132 | 3.3% | 0.90 | 1.54 | 21.53 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.03 | 0.39 |
| Kicks | 0.034 | 0.8% | 0.04 | 0.07 | 7.58 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| FighterSplit | 0.051 | 1.3% | 0.43 | 0.44 | 7.60 |
| After | 0.007 | 0.2% | 0.02 | 0.01 | 0.43 |
| PostStep | 0.024 | 0.6% | 0.02 | 0.02 | 0.59 |
| 　PostDebris | 0.021 | 0.5% | 0.02 | 0.02 | 0.58 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.53 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepare | 0.868 | 21.8% | 2.36 | 1.64 | 7.45 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.02 | 0.08 |
| 　KernelBlow | 1.142 | 28.7% | 12.61 | 17.64 | 50.49 |
| 　FinishReplay | 0.002 | 0.1% | 0.03 | 0.06 | 0.98 |
| 　KernelPrepareMiss | 0.690 | 17.4% | 1.80 | 1.14 | 7.31 |
| 　KernelBlowMiss | 0.241 | 6.1% | 1.48 | 1.42 | 9.05 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 3.5 | 2.1 / 3.6 | 16% | 0.741 / 16.83 | 78% |
| 相手の体（最初の掃き） | 16.8 / 14.2 | 9.0 / 12.2 | 54% | 1.305 / 2.65 | 12% |
| 掃き直し（2 回目以降） | 1.1 / 1.9 | 2.3 / 4.8 | 21% | 0.178 / 0.54 | 3% |
| 武器どうし | 15.6 / 9.8 | 1.1 / 2.0 | 9% | 0.132 / 1.54 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 32、Candidates 12855 / 31353、ScanSamples 171 / 389、ChunksTested 403 / 1169、BridgeCells 0 / 0、FilledRebuildCells 584 / 9611、BeamRebuildCells 198 / 7400、DistanceRebuildCells 254 / 12590、ChunksCleared 478 / 1346、NearSweepsSelf 2 / 4、NearSweepsOther 9 / 20、NearSweepsRepass 2 / 7、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 17 / 14、CallsRepass 1 / 2、CallsClash 16 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.70 s: **54.5**（破片 0、GC0 0）: Weapons 53.3・ContactSelf 52.9・SweepRun 52.6・RunCut 51.3・KernelBlow 50.5・KernelBlowMiss 1.5・FinishReplay 1.0・KernelPrepare 0.7・Bepu 0.5・Control 0.5・RunMass 0.3
- 種 1 の 30.15 s: **52.6**（破片 0、GC0 1）: Weapons 31.8・WeaponClash 23.4・ContactClash 21.5・Control 19.5・SweepSetup 17.2・BotRead 12.4・SweepRun 9.0・RunCut 8.9・DriveFighter 6.8・ContactOther 5.8・KernelBlow 5.3・BotRead2 5.2・KernelPrepare 3.6・Snap 2.7・BotExecute 2.6・KernelPrepareMiss 2.4・ContactRepass 2.2・KernelBlowMiss 2.1・ClashAfter 1.8・SnapSplit 1.6・BotPerceive 1.3・Bepu 0.8・SnapStiffness 0.7・Bend 0.5・ApplyControl 0.5・Disconnect 0.4・SnapFind 0.4
- 種 1 の 8.68 s: **44.5**（破片 0、GC0 0）: Weapons 43.2・ContactSelf 42.9・SweepRun 42.6・RunCut 42.4・KernelBlow 41.6・KernelBlowMiss 3.7・KernelPrepare 0.8・Bepu 0.5・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.67 s: **40.8**（破片 0、GC0 0）: Weapons 39.6・ContactSelf 39.2・SweepRun 38.9・RunCut 38.7・KernelBlow 38.1・KernelBlowMiss 1.7・KernelPrepare 0.5・Bepu 0.5・Control 0.5・SweepSetup 0.3・DriveFighter 0.3
- 種 2 の 10.13 s: **40.8**（破片 0、GC0 1）: Weapons 38.6・ContactSelf 38.4・SweepRun 38.2・RunCut 37.8・KernelBlow 37.2・Control 1.4・BotRead 0.9・KernelPrepare 0.6・Bepu 0.6・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.3・RunMass 0.3
- 種 2 の 10.12 s: **31.5**（破片 0、GC0 0）: Weapons 30.3・ContactSelf 30.1・SweepRun 30.0・RunCut 29.8・KernelBlow 29.0・KernelBlowMiss 1.7・KernelPrepare 0.8・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 1 の 1.63 s: **31.1**（破片 0、GC0 0）: Weapons 28.7・ContactSelf 28.3・SweepRun 27.6・RunCut 27.2・KernelBlow 26.2・KernelBlowMiss 2.1・Control 1.2・Bepu 0.9・KernelPrepare 0.9・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.5・RunMass 0.4
- 種 1 の 8.72 s: **30.4**（破片 0、GC0 0）: Weapons 29.1・ContactSelf 28.9・SweepRun 28.6・RunCut 28.3・KernelBlow 27.6・KernelBlowMiss 1.5・KernelPrepare 0.7・Bepu 0.5・Control 0.5・KernelPrepareMiss 0.3
- 種 1 の 8.65 s: **27.3**（破片 0、GC0 0）: Weapons 26.1・ContactSelf 25.6・SweepRun 25.3・RunCut 25.1・KernelBlow 24.4・KernelBlowMiss 1.3・KernelPrepare 0.6・Bepu 0.5・Control 0.5・SweepSetup 0.4・SetupRelative 0.3・ContactOther 0.3・DriveFighter 0.3
- 種 1 の 1.67 s: **25.0**（破片 0、GC0 0）: Weapons 22.6・ContactSelf 22.2・SweepRun 21.8・RunCut 21.4・KernelBlow 20.6・KernelBlowMiss 2.5・Control 1.2・Bepu 0.9・KernelPrepare 0.8・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.5・RunMass 0.3・BotRead 0.3

