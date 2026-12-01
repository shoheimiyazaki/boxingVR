## perf vfc2（2026-12-01 09:24、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.7 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.77 | 2.61 | 9.81 | 14.80 | 53.47 | 0.7% | 437 / 4 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.610 | 16.2% | 2.09 | 2.27 | 14.48 |
| 　Perception | 0.128 | 3.4% | 0.26 | 0.31 | 2.52 |
| 　BotRead | 0.078 | 2.1% | 1.20 | 1.40 | 13.50 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.05 | 1.30 |
| 　BotRead2 | 0.005 | 0.1% | 0.12 | 0.23 | 5.59 |
| 　BotChoose | 0.005 | 0.1% | 0.26 | 0.01 | 12.05 |
| 　BotExecute | 0.003 | 0.1% | 0.09 | 0.13 | 3.07 |
| 　DriveFighter | 0.387 | 10.3% | 0.54 | 0.54 | 6.60 |
| 　ApplyControl | 0.366 | 9.7% | 0.47 | 0.41 | 1.93 |
| 　FighterStamina | 0.052 | 1.4% | 0.08 | 0.08 | 1.66 |
| 　FighterStanding | 0.278 | 7.4% | 0.33 | 0.28 | 1.64 |
| 　ControlTail | 0.014 | 0.4% | 0.09 | 0.02 | 2.95 |
| PreBepu | 0.022 | 0.6% | 0.03 | 0.03 | 0.27 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.23 |
| Bepu | 0.666 | 17.7% | 1.55 | 1.35 | 14.34 |
| CanvasImpacts | 0.009 | 0.2% | 0.02 | 0.02 | 0.42 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.01 | 0.43 |
| Weapons | 2.358 | 62.6% | 17.91 | 24.01 | 51.00 |
| 　MayTouch | 0.057 | 1.5% | 0.07 | 0.07 | 0.27 |
| 　SweepSetup | 0.147 | 3.9% | 0.60 | 0.85 | 9.41 |
| 　SetupRelative | 0.053 | 1.4% | 0.10 | 0.08 | 0.58 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.06 | 0.22 |
| 　SweepRun | 1.831 | 48.6% | 16.12 | 21.53 | 49.99 |
| 　RunCut | 1.797 | 47.7% | 15.88 | 21.26 | 49.79 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.026 | 0.7% | 0.19 | 0.23 | 1.21 |
| 　Snap | 0.080 | 2.1% | 0.48 | 0.56 | 4.70 |
| 　SnapStiffness | 0.010 | 0.3% | 0.11 | 0.17 | 4.42 |
| 　SnapFind | 0.068 | 1.8% | 0.35 | 0.34 | 0.88 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 0.87 |
| 　Bend | 0.008 | 0.2% | 0.05 | 0.06 | 0.72 |
| 　Cut | 0.024 | 0.6% | 0.48 | 0.84 | 16.45 |
| 　Debris | 0.004 | 0.1% | 0.03 | 0.04 | 4.43 |
| 　WeaponClash | 0.163 | 4.3% | 0.81 | 1.21 | 12.07 |
| 　ClashAfter | 0.001 | 0.0% | 0.02 | 0.04 | 4.44 |
| 　ClashPush | 0.068 | 1.8% | 0.01 | 0.00 | 1.15 |
| 　ContactSelf | 0.625 | 16.6% | 8.50 | 13.72 | 40.04 |
| 　ContactOther | 1.219 | 32.3% | 6.79 | 7.04 | 13.67 |
| 　ContactRepass | 0.163 | 4.3% | 1.13 | 1.00 | 4.12 |
| 　ContactClash | 0.077 | 2.0% | 0.75 | 1.15 | 11.11 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.24 |
| Kicks | 0.022 | 0.6% | 0.33 | 0.45 | 8.36 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.044 | 1.2% | 0.48 | 0.62 | 10.33 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.56 |
| PostStep | 0.022 | 0.6% | 0.03 | 0.03 | 0.63 |
| 　PostDebris | 0.019 | 0.5% | 0.03 | 0.03 | 0.63 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.31 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.754 | 20.0% | 2.97 | 2.84 | 6.68 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　KernelBlow | 1.033 | 27.4% | 12.86 | 18.37 | 46.69 |
| 　FinishReplay | 0.002 | 0.1% | 0.04 | 0.02 | 1.07 |
| 　KernelPrepareMiss | 0.601 | 15.9% | 2.29 | 2.11 | 5.80 |
| 　KernelBlowMiss | 0.232 | 6.1% | 2.71 | 3.53 | 12.44 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.2 | 1.9 / 4.2 | 10% | 0.625 / 13.72 | 60% |
| 相手の体（最初の掃き） | 24.5 / 21.2 | 8.4 / 24.2 | 60% | 1.219 / 7.04 | 31% |
| 掃き直し（2 回目以降） | 1.0 / 2.8 | 2.0 / 8.4 | 21% | 0.163 / 1.00 | 4% |
| 武器どうし | 27.3 / 12.8 | 0.7 / 3.8 | 9% | 0.077 / 1.15 | 5% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 42、Candidates 11554 / 40282、ScanSamples 145 / 646、ChunksTested 386 / 1517、BridgeCells 0 / 0、FilledRebuildCells 209 / 6003、BeamRebuildCells 185 / 5833、DistanceRebuildCells 206 / 7172、ChunksCleared 503 / 1785、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 24、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 4、CallsSelf 2 / 3、CallsOther 24 / 22、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **53.5**（破片 0、GC0 0）: Weapons 41.0・SweepRun 39.7・RunCut 39.3・KernelBlow 35.8・ContactSelf 28.3・KernelBlowMiss 11.2・Control 11.1・ContactOther 10.7・BotRead 10.5・KernelPrepare 3.5・KernelPrepareMiss 2.6・ContactRepass 1.5・Bepu 0.9・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・RunMass 0.4・FighterSplit 0.3
- 種 1 の 8.23 s: **53.1**（破片 0、GC0 1）: Weapons 51.0・SweepRun 50.0・RunCut 49.8・KernelBlow 46.7・ContactSelf 40.0・ContactOther 10.6・KernelBlowMiss 6.1・KernelPrepare 3.0・KernelPrepareMiss 2.2・Bepu 0.9・Control 0.9・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・SnapFind 0.4
- 種 1 の 8.27 s: **51.3**（破片 0、GC0 0）: Weapons 49.3・SweepRun 48.0・RunCut 47.5・KernelBlow 44.1・ContactSelf 36.4・ContactOther 11.2・KernelBlowMiss 6.7・KernelPrepare 3.3・KernelPrepareMiss 2.5・ContactRepass 1.3・Bepu 1.0・Control 0.7・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 1 の 8.28 s: **39.3**（破片 0、GC0 0）: Weapons 37.3・SweepRun 36.3・RunCut 36.1・KernelBlow 32.8・ContactSelf 25.2・ContactOther 10.6・KernelBlowMiss 5.9・KernelPrepare 3.2・KernelPrepareMiss 2.2・ContactRepass 1.1・Bepu 0.9・Control 0.7・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.25 s: **38.4**（破片 0、GC0 0）: Weapons 36.6・SweepRun 35.2・RunCut 35.0・KernelBlow 31.6・ContactSelf 22.5・KernelBlowMiss 12.4・ContactOther 11.3・KernelPrepare 3.2・KernelPrepareMiss 2.7・ContactRepass 2.2・Bepu 0.9・Control 0.6・Cut 0.4・Snap 0.4・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 8.20 s: **37.9**（破片 0、GC0 0）: Weapons 35.9・SweepRun 34.3・RunCut 34.0・KernelBlow 31.1・ContactSelf 23.2・ContactOther 12.1・KernelBlowMiss 3.8・KernelPrepare 2.9・KernelPrepareMiss 1.9・Bepu 1.0・Snap 0.7・Control 0.7・SnapFind 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.22 s: **31.9**（破片 0、GC0 0）: Weapons 29.8・SweepRun 28.6・RunCut 28.3・KernelBlow 25.0・ContactSelf 17.8・ContactOther 10.1・KernelBlowMiss 4.9・KernelPrepare 3.3・KernelPrepareMiss 2.3・ContactRepass 1.4・Bepu 1.1・Control 0.6・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 11.47 s: **29.7**（破片 0、GC0 1）: Weapons 16.7・WeaponClash 12.1・ContactClash 11.1・SweepSetup 9.4・Kicks 8.4・SweepRun 5.8・RunCut 5.7・KernelPrepare 3.7・Control 3.6・DriveFighter 3.1・KernelPrepareMiss 2.8・ContactOther 2.6・KernelBlow 1.9・Snap 1.7・ContactRepass 1.2・ClashAfter 0.9・SnapSplit 0.9・Bepu 0.8・SnapStiffness 0.7・ContactSelf 0.6・KernelBlowMiss 0.5・ApplyControl 0.4・Perception 0.3
- 種 1 の 30.07 s: **28.8**（破片 2、GC0 0）: Weapons 26.4・Cut 16.4・SweepRun 8.9・RunCut 8.5・ContactOther 6.9・KernelBlow 5.2・KernelPrepare 3.3・KernelPrepareMiss 2.8・ContactSelf 1.1・Control 1.1・ContactRepass 0.9・KernelBlowMiss 0.8・Bepu 0.7・WeaponClash 0.7・ContactClash 0.7・BotRead 0.6・FighterSplit 0.5・RunMass 0.4・DriveFighter 0.3・Snap 0.3・ApplyControl 0.3・SnapFind 0.3
- 種 2 の 11.48 s: **28.2**（破片 0、GC0 0）: Control 14.5・BotRead 13.2・SweepRun 10.9・Weapons 10.5・RunCut 10.3・BotRead2 5.6・ContactOther 5.5・KernelBlow 5.2・KernelPrepare 5.0・KernelPrepareMiss 3.4・BotExecute 3.1・WeaponClash 2.4・ContactClash 2.4・Kicks 2.3・ContactRepass 1.6・KernelBlowMiss 1.5・BotPerceive 1.3・Perception 0.8・Bepu 0.8・RunMass 0.6・SweepSetup 0.5・ContactSelf 0.5・DriveFighter 0.4・ApplyControl 0.4

