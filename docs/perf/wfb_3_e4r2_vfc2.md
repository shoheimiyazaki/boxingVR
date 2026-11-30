## perf vfc2（2026-12-01 01:21、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 20.1 s。物理 110・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.06 | 2.74 | 10.74 | 16.93 | 58.60 | 1.0% | 438 / 2 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.637 | 15.7% | 2.43 | 2.45 | 15.01 |
| 　Perception | 0.126 | 3.1% | 0.27 | 0.19 | 2.09 |
| 　BotRead | 0.090 | 2.2% | 1.23 | 1.55 | 14.15 |
| 　BotPerceive | 0.004 | 0.1% | 0.03 | 0.06 | 1.52 |
| 　BotRead2 | 0.005 | 0.1% | 0.11 | 0.23 | 5.41 |
| 　BotChoose | 0.006 | 0.1% | 0.27 | 0.01 | 12.90 |
| 　BotExecute | 0.003 | 0.1% | 0.09 | 0.13 | 3.01 |
| 　DriveFighter | 0.402 | 9.9% | 0.83 | 0.67 | 9.82 |
| 　ApplyControl | 0.381 | 9.4% | 0.57 | 0.53 | 2.15 |
| 　FighterStamina | 0.056 | 1.4% | 0.09 | 0.10 | 0.57 |
| 　FighterStanding | 0.290 | 7.1% | 0.41 | 0.36 | 1.59 |
| 　ControlTail | 0.017 | 0.4% | 0.09 | 0.03 | 2.89 |
| PreBepu | 0.021 | 0.5% | 0.04 | 0.04 | 0.31 |
| 　Remember | 0.009 | 0.2% | 0.02 | 0.02 | 0.23 |
| Bepu | 0.777 | 19.1% | 1.78 | 1.15 | 16.32 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.52 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.02 | 0.45 |
| Weapons | 2.504 | 61.7% | 21.11 | 29.33 | 52.22 |
| 　MayTouch | 0.063 | 1.5% | 0.08 | 0.07 | 1.44 |
| 　SweepSetup | 0.146 | 3.6% | 0.64 | 0.94 | 9.53 |
| 　SetupRelative | 0.043 | 1.1% | 0.07 | 0.06 | 0.39 |
| 　SetupFar | 0.024 | 0.6% | 0.07 | 0.06 | 0.24 |
| 　SweepRun | 1.966 | 48.4% | 18.85 | 26.15 | 50.80 |
| 　RunCut | 1.928 | 47.5% | 18.53 | 25.77 | 50.56 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RunMass | 0.028 | 0.7% | 0.22 | 0.22 | 3.16 |
| 　Snap | 0.084 | 2.1% | 0.62 | 0.85 | 8.29 |
| 　SnapStiffness | 0.013 | 0.3% | 0.31 | 0.54 | 8.00 |
| 　SnapFind | 0.070 | 1.7% | 0.28 | 0.26 | 0.84 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 0.88 |
| 　Bend | 0.010 | 0.2% | 0.06 | 0.06 | 1.04 |
| 　Cut | 0.027 | 0.7% | 0.65 | 1.11 | 17.73 |
| 　Debris | 0.005 | 0.1% | 0.04 | 0.05 | 4.49 |
| 　WeaponClash | 0.161 | 4.0% | 0.91 | 1.24 | 12.48 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.04 | 4.50 |
| 　ClashPush | 0.061 | 1.5% | 0.05 | 0.01 | 2.05 |
| 　ContactSelf | 0.712 | 17.5% | 12.54 | 20.51 | 39.98 |
| 　ContactOther | 1.261 | 31.1% | 5.84 | 5.49 | 14.57 |
| 　ContactRepass | 0.171 | 4.2% | 0.93 | 0.75 | 4.94 |
| 　ContactClash | 0.080 | 2.0% | 0.81 | 1.17 | 12.42 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.24 |
| Kicks | 0.023 | 0.6% | 0.32 | 0.45 | 8.23 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.047 | 1.1% | 0.40 | 0.21 | 9.02 |
| After | 0.006 | 0.1% | 0.02 | 0.02 | 0.50 |
| PostStep | 0.025 | 0.6% | 0.05 | 0.04 | 0.66 |
| 　PostDebris | 0.022 | 0.6% | 0.04 | 0.03 | 0.65 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.51 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.790 | 19.5% | 2.85 | 2.89 | 8.51 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.04 | 0.12 |
| 　KernelBlow | 1.127 | 27.8% | 15.63 | 22.82 | 47.10 |
| 　FinishReplay | 0.003 | 0.1% | 0.08 | 0.14 | 2.70 |
| 　KernelPrepareMiss | 0.631 | 15.5% | 2.15 | 2.18 | 8.17 |
| 　KernelBlowMiss | 0.265 | 6.5% | 2.99 | 3.77 | 13.51 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.0 / 3.5 | 1.9 / 4.5 | 16% | 0.712 / 20.51 | 73% |
| 相手の体（最初の掃き） | 24.5 / 18.3 | 8.4 / 16.8 | 58% | 1.261 / 5.49 | 20% |
| 掃き直し（2 回目以降） | 1.0 / 2.2 | 2.0 / 5.1 | 18% | 0.171 / 0.75 | 3% |
| 武器どうし | 27.3 / 11.6 | 0.7 / 2.5 | 9% | 0.080 / 1.17 | 4% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 34、Candidates 11554 / 33308、ScanSamples 145 / 584、ChunksTested 386 / 1391、BridgeCells 0 / 0、FilledRebuildCells 209 / 6003、BeamRebuildCells 185 / 9272、DistanceRebuildCells 206 / 7216、ChunksCleared 503 / 1637、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 18、NearSweepsRepass 2 / 7、NearSweepsClash 1 / 3、CallsSelf 2 / 3、CallsOther 24 / 20、CallsRepass 1 / 2、CallsClash 27 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **58.6**（破片 0、GC0 1）: Weapons 44.1・SweepRun 42.3・RunCut 41.9・KernelBlow 38.1・ContactSelf 30.0・Control 12.8・BotRead 12.0・ContactOther 12.0・KernelBlowMiss 11.7・KernelPrepare 3.7・KernelPrepareMiss 2.9・ContactRepass 1.6・Bepu 1.0・SweepSetup 0.7・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・FighterSplit 0.4・SnapFind 0.4・FighterStanding 0.4・RunMass 0.4
- 種 1 の 8.23 s: **54.6**（破片 0、GC0 0）: Weapons 52.2・SweepRun 50.8・RunCut 50.6・KernelBlow 47.1・ContactSelf 40.0・ContactOther 11.7・KernelBlowMiss 6.7・KernelPrepare 3.4・KernelPrepareMiss 2.5・Bepu 1.1・Control 0.9・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・SnapFind 0.4・FighterStanding 0.4・SweepSetup 0.3
- 種 1 の 8.27 s: **53.5**（破片 0、GC0 0）: Weapons 51.0・SweepRun 49.3・RunCut 48.9・KernelBlow 45.1・ContactSelf 36.9・ContactOther 12.1・KernelBlowMiss 7.3・KernelPrepare 3.6・KernelPrepareMiss 2.8・ContactRepass 1.4・Bepu 1.0・Control 0.9・Snap 0.7・SnapFind 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterSplit 0.4・SweepSetup 0.4・FighterStanding 0.4・RunMass 0.3
- 種 1 の 8.20 s: **41.9**（破片 0、GC0 1）: Weapons 39.4・SweepRun 37.4・RunCut 37.1・KernelBlow 33.9・ContactSelf 25.6・ContactOther 13.2・KernelBlowMiss 4.3・KernelPrepare 3.2・KernelPrepareMiss 2.1・Bepu 1.0・Control 1.0・Snap 0.8・DriveFighter 0.7・ApplyControl 0.7・SnapFind 0.7・FighterStanding 0.3・SweepSetup 0.3・FighterSplit 0.3
- 種 1 の 8.25 s: **41.6**（破片 0、GC0 0）: Weapons 39.2・SweepRun 37.5・RunCut 37.2・KernelBlow 33.5・ContactSelf 23.8・KernelBlowMiss 13.5・ContactOther 12.2・KernelPrepare 3.6・KernelPrepareMiss 3.0・ContactRepass 2.4・Bepu 1.1・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・Snap 0.4・SweepSetup 0.4・SnapFind 0.4・FighterStanding 0.4
- 種 1 の 8.28 s: **41.4**（破片 0、GC0 0）: Weapons 39.3・SweepRun 38.0・RunCut 37.8・KernelBlow 34.2・ContactSelf 26.2・ContactOther 11.4・KernelBlowMiss 6.4・KernelPrepare 3.5・KernelPrepareMiss 2.4・ContactRepass 1.2・Bepu 0.9・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4・FighterStanding 0.3
- 種 1 の 1.63 s: **37.8**（破片 0、GC0 0）: Weapons 33.6・ContactSelf 33.0・SweepRun 31.9・RunCut 31.4・KernelBlow 30.5・KernelBlowMiss 2.9・Bepu 2.2・Control 1.6・DriveFighter 0.9・ApplyControl 0.9・KernelPrepare 0.9・FighterStanding 0.6・Bend 0.6・BotRead 0.4・RunMass 0.4・Snap 0.4・Cut 0.3・SnapFind 0.3
- 種 1 の 1.58 s: **36.9**（破片 0、GC0 0）: Weapons 32.6・ContactSelf 32.2・SweepRun 31.9・RunCut 31.8・KernelBlow 23.2・KernelPrepare 8.5・KernelPrepareMiss 8.2・Bepu 2.3・KernelBlowMiss 1.8・Control 1.5・DriveFighter 0.9・ApplyControl 0.9・FighterStanding 0.6・BotRead 0.4
- 種 1 の 11.45 s: **36.6**（破片 0、GC0 0）: Weapons 35.0・ContactSelf 34.5・SweepRun 34.5・RunCut 34.2・KernelBlow 33.5・KernelBlowMiss 1.4・Bepu 0.7・KernelPrepare 0.6・Control 0.5・KernelPrepareMiss 0.3
- 種 1 の 8.22 s: **32.9**（破片 0、GC0 0）: Weapons 30.4・SweepRun 28.9・RunCut 28.6・KernelBlow 25.0・ContactSelf 17.3・ContactOther 10.9・KernelBlowMiss 5.3・KernelPrepare 3.5・KernelPrepareMiss 2.5・ContactRepass 1.7・Bepu 1.2・Control 0.9・DriveFighter 0.5・ApplyControl 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4・FighterStanding 0.4

