## perf vfc2（2026-12-01 11:14、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.6 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.31 | 2.31 | 7.89 | 12.27 | 30.52 | 0.3% | 434 / 1 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.532 | 16.1% | 1.29 | 1.50 | 11.06 |
| 　Perception | 0.107 | 3.2% | 0.19 | 0.21 | 1.15 |
| 　BotRead | 0.063 | 1.9% | 0.57 | 0.62 | 10.67 |
| 　BotPerceive | 0.003 | 0.1% | 0.00 | 0.00 | 0.30 |
| 　BotRead2 | 0.003 | 0.1% | 0.00 | 0.00 | 0.42 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　DriveFighter | 0.347 | 10.5% | 0.45 | 0.54 | 5.36 |
| 　ApplyControl | 0.329 | 9.9% | 0.40 | 0.43 | 2.15 |
| 　FighterStamina | 0.046 | 1.4% | 0.06 | 0.06 | 1.87 |
| 　FighterStanding | 0.252 | 7.6% | 0.29 | 0.32 | 1.67 |
| 　ControlTail | 0.013 | 0.4% | 0.08 | 0.14 | 2.68 |
| PreBepu | 0.020 | 0.6% | 0.03 | 0.03 | 0.27 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.01 | 0.05 |
| Bepu | 0.605 | 18.3% | 0.96 | 1.11 | 8.58 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.07 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.00 | 0.03 |
| Weapons | 2.052 | 62.0% | 13.37 | 16.07 | 26.36 |
| 　MayTouch | 0.055 | 1.7% | 0.07 | 0.07 | 0.14 |
| 　SweepSetup | 0.133 | 4.0% | 0.54 | 0.73 | 10.62 |
| 　SetupRelative | 0.042 | 1.3% | 0.09 | 0.09 | 0.21 |
| 　SetupFar | 0.020 | 0.6% | 0.06 | 0.06 | 0.15 |
| 　SweepRun | 1.568 | 47.4% | 11.98 | 14.28 | 26.05 |
| 　RunCut | 1.537 | 46.5% | 11.70 | 14.01 | 25.92 |
| 　RunMass | 0.024 | 0.7% | 0.26 | 0.24 | 1.21 |
| 　Snap | 0.068 | 2.1% | 0.32 | 0.32 | 3.73 |
| 　SnapStiffness | 0.008 | 0.2% | 0.04 | 0.06 | 1.53 |
| 　SnapFind | 0.058 | 1.8% | 0.25 | 0.22 | 0.62 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.03 | 3.68 |
| 　Bend | 0.007 | 0.2% | 0.05 | 0.06 | 0.32 |
| 　Cut | 0.018 | 0.6% | 0.39 | 0.70 | 15.02 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.56 |
| 　WeaponClash | 0.159 | 4.8% | 0.80 | 1.14 | 13.15 |
| 　ClashAfter | 0.000 | 0.0% | 0.02 | 0.04 | 0.98 |
| 　ClashPush | 0.068 | 2.1% | 0.00 | 0.00 | 1.42 |
| 　ContactSelf | 0.519 | 15.7% | 5.21 | 7.86 | 26.11 |
| 　ContactOther | 1.058 | 32.0% | 6.04 | 5.36 | 12.19 |
| 　ContactRepass | 0.142 | 4.3% | 0.76 | 0.84 | 4.27 |
| 　ContactClash | 0.075 | 2.3% | 0.76 | 1.08 | 12.13 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.27 |
| Kicks | 0.021 | 0.6% | 0.23 | 0.43 | 2.99 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.040 | 1.2% | 0.39 | 0.47 | 4.26 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.018 | 0.5% | 0.04 | 0.03 | 0.70 |
| 　PostDebris | 0.015 | 0.5% | 0.02 | 0.02 | 0.57 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.001 | 0.0% | 0.01 | 0.00 | 0.69 |
| 　KernelPrepare | 0.713 | 21.5% | 2.84 | 2.86 | 5.20 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.816 | 24.6% | 8.81 | 11.11 | 25.26 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.564 | 17.1% | 2.10 | 2.17 | 4.40 |
| 　KernelBlowMiss | 0.163 | 4.9% | 1.07 | 1.30 | 7.98 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.0 | 1.9 / 4.1 | 9% | 0.519 / 7.86 | 52% |
| 相手の体（最初の掃き） | 24.5 / 23.4 | 8.4 / 27.5 | 58% | 1.058 / 5.36 | 35% |
| 掃き直し（2 回目以降） | 1.0 / 3.4 | 2.0 / 9.5 | 20% | 0.142 / 0.84 | 6% |
| 武器どうし | 27.3 / 14.2 | 0.7 / 6.6 | 14% | 0.075 / 1.08 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 49、Candidates 11554 / 44503、ScanSamples 145 / 952、ChunksTested 386 / 1699、BridgeCells 0 / 0、FilledRebuildCells 209 / 4499、BeamRebuildCells 185 / 2938、DistanceRebuildCells 206 / 5389、ChunksCleared 503 / 1314、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 28、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 7、CallsSelf 2 / 3、CallsOther 24 / 24、CallsRepass 1 / 3、CallsClash 27 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **30.5**（破片 0、GC0 0）: Weapons 18.6・SweepRun 17.8・RunCut 17.5・KernelBlow 14.8・ContactSelf 12.8・Control 10.6・BotRead 10.1・ContactOther 5.0・KernelPrepare 2.7・KernelBlowMiss 2.2・KernelPrepareMiss 2.0・Bepu 0.9・ContactRepass 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 6.60 s: **27.9**（破片 0、GC0 0）: Weapons 26.4・ContactSelf 26.1・SweepRun 26.1・RunCut 25.9・KernelBlow 25.3・KernelBlowMiss 1.1・Bepu 0.7・KernelPrepare 0.6・Control 0.6・KernelPrepareMiss 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 30.07 s: **27.3**（破片 2、GC0 0）: Weapons 24.8・Cut 15.0・SweepRun 8.9・RunCut 8.5・ContactOther 6.9・KernelBlow 5.3・KernelPrepare 3.2・KernelPrepareMiss 2.8・ContactSelf 1.1・Control 1.1・ContactRepass 0.9・Bepu 0.8・KernelBlowMiss 0.8・WeaponClash 0.7・ContactClash 0.7・BotRead 0.5・FighterSplit 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.3・Snap 0.3
- 種 2 の 6.63 s: **27.2**（破片 0、GC0 0）: Weapons 25.6・ContactSelf 25.3・SweepRun 25.2・RunCut 25.0・KernelBlow 24.5・Bepu 0.7・Control 0.5・KernelPrepare 0.5・DriveFighter 0.3・KernelBlowMiss 0.3・ApplyControl 0.3
- 種 2 の 6.65 s: **25.7**（破片 0、GC0 0）: Weapons 24.3・ContactSelf 24.0・SweepRun 24.0・RunCut 23.8・KernelBlow 23.1・Bepu 0.6・KernelPrepare 0.6・Control 0.4・KernelPrepareMiss 0.4・DriveFighter 0.3
- 種 2 の 11.47 s: **25.0**（破片 0、GC0 1）: Weapons 17.7・WeaponClash 13.2・ContactClash 12.1・SweepSetup 10.6・SweepRun 5.6・RunCut 5.5・KernelPrepare 3.6・Control 3.2・Kicks 3.0・KernelPrepareMiss 2.8・DriveFighter 2.8・ContactOther 2.4・KernelBlow 1.8・Snap 1.6・ContactRepass 1.2・ClashAfter 1.0・Bepu 0.8・SnapSplit 0.8・SnapStiffness 0.7・KernelBlowMiss 0.6・ContactSelf 0.6・ApplyControl 0.4
- 種 1 の 8.23 s: **23.8**（破片 0、GC0 0）: Weapons 22.5・SweepRun 21.9・RunCut 21.7・KernelBlow 19.3・ContactSelf 18.0・ContactOther 4.2・KernelPrepare 2.4・KernelPrepareMiss 1.7・KernelBlowMiss 0.9・Bepu 0.7・Control 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.27 s: **21.0**（破片 0、GC0 1）: Weapons 19.5・SweepRun 18.6・RunCut 18.4・KernelBlow 15.8・ContactSelf 14.4・ContactOther 4.4・KernelPrepare 2.5・KernelPrepareMiss 1.8・KernelBlowMiss 1.0・Bepu 0.7・ContactRepass 0.5・Control 0.4・SweepSetup 0.4・FighterSplit 0.3
- 種 1 の 8.28 s: **19.6**（破片 0、GC0 0）: Weapons 18.0・SweepRun 17.3・RunCut 17.1・KernelBlow 14.6・ContactSelf 13.0・ContactOther 4.3・KernelPrepare 2.5・KernelPrepareMiss 1.6・KernelBlowMiss 0.9・Bepu 0.8・Control 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 30.13 s: **17.7**（破片 2、GC0 0）: Bepu 8.6・Weapons 8.1・SweepRun 6.9・RunCut 6.7・ContactOther 4.6・KernelBlow 4.4・KernelPrepare 2.3・WeaponClash 2.3・ContactClash 2.2・KernelPrepareMiss 1.3・ContactSelf 1.0・Control 0.8・Snap 0.7・SnapFind 0.6・KernelBlowMiss 0.4・DriveFighter 0.3・ApplyControl 0.3

