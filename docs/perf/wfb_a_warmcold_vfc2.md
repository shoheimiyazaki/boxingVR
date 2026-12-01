## perf vfc2（2026-12-01 10:57、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.9 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.79 | 2.63 | 9.69 | 14.86 | 53.64 | 0.6% | 435 / 2 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.630 | 16.6% | 2.07 | 2.28 | 14.36 |
| 　Perception | 0.131 | 3.4% | 0.26 | 0.32 | 2.35 |
| 　BotRead | 0.080 | 2.1% | 1.20 | 1.40 | 13.40 |
| 　BotPerceive | 0.003 | 0.1% | 0.03 | 0.06 | 1.48 |
| 　BotRead2 | 0.005 | 0.1% | 0.11 | 0.23 | 5.40 |
| 　BotChoose | 0.005 | 0.1% | 0.26 | 0.01 | 12.12 |
| 　BotExecute | 0.003 | 0.1% | 0.09 | 0.12 | 2.94 |
| 　DriveFighter | 0.402 | 10.6% | 0.52 | 0.52 | 6.47 |
| 　ApplyControl | 0.381 | 10.0% | 0.46 | 0.41 | 1.97 |
| 　FighterStamina | 0.054 | 1.4% | 0.08 | 0.07 | 0.74 |
| 　FighterStanding | 0.291 | 7.7% | 0.33 | 0.29 | 1.72 |
| 　ControlTail | 0.016 | 0.4% | 0.08 | 0.03 | 2.84 |
| PreBepu | 0.023 | 0.6% | 0.04 | 0.03 | 0.54 |
| 　Remember | 0.011 | 0.3% | 0.01 | 0.01 | 0.23 |
| Bepu | 0.666 | 17.6% | 1.49 | 1.35 | 13.48 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.42 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.01 | 0.43 |
| Weapons | 2.359 | 62.2% | 17.84 | 23.96 | 51.08 |
| 　MayTouch | 0.058 | 1.5% | 0.07 | 0.07 | 0.19 |
| 　SweepSetup | 0.149 | 3.9% | 0.62 | 0.91 | 9.80 |
| 　SetupRelative | 0.051 | 1.4% | 0.11 | 0.11 | 0.64 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.06 | 0.23 |
| 　SweepRun | 1.829 | 48.2% | 15.84 | 21.01 | 50.11 |
| 　RunCut | 1.795 | 47.3% | 15.61 | 20.75 | 49.91 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.026 | 0.7% | 0.17 | 0.22 | 1.25 |
| 　Snap | 0.080 | 2.1% | 0.60 | 0.80 | 6.18 |
| 　SnapStiffness | 0.011 | 0.3% | 0.24 | 0.43 | 5.85 |
| 　SnapFind | 0.068 | 1.8% | 0.33 | 0.32 | 0.96 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.04 | 1.08 |
| 　Bend | 0.009 | 0.2% | 0.05 | 0.07 | 0.73 |
| 　Cut | 0.024 | 0.6% | 0.58 | 1.09 | 17.41 |
| 　Debris | 0.004 | 0.1% | 0.03 | 0.04 | 4.85 |
| 　WeaponClash | 0.163 | 4.3% | 0.81 | 1.35 | 13.75 |
| 　ClashAfter | 0.002 | 0.0% | 0.03 | 0.06 | 4.86 |
| 　ClashPush | 0.067 | 1.8% | 0.01 | 0.00 | 1.15 |
| 　ContactSelf | 0.623 | 16.4% | 8.49 | 13.00 | 40.25 |
| 　ContactOther | 1.223 | 32.2% | 6.59 | 7.25 | 14.45 |
| 　ContactRepass | 0.163 | 4.3% | 1.19 | 1.09 | 4.50 |
| 　ContactClash | 0.077 | 2.0% | 0.74 | 1.26 | 12.23 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.01 | 0.24 |
| Kicks | 0.022 | 0.6% | 0.33 | 0.53 | 8.19 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.68 |
| FighterSplit | 0.044 | 1.2% | 0.48 | 0.65 | 10.52 |
| After | 0.007 | 0.2% | 0.02 | 0.02 | 0.50 |
| PostStep | 0.022 | 0.6% | 0.03 | 0.03 | 0.62 |
| 　PostDebris | 0.019 | 0.5% | 0.03 | 0.03 | 0.61 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.39 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.754 | 19.9% | 2.85 | 2.81 | 5.86 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelBlow | 1.031 | 27.2% | 12.72 | 17.88 | 46.84 |
| 　FinishReplay | 0.002 | 0.1% | 0.04 | 0.02 | 1.09 |
| 　KernelPrepareMiss | 0.601 | 15.8% | 2.21 | 2.12 | 5.17 |
| 　KernelBlowMiss | 0.230 | 6.1% | 2.91 | 3.86 | 12.66 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.1 | 1.9 / 4.2 | 11% | 0.623 / 13.00 | 58% |
| 相手の体（最初の掃き） | 24.5 / 21.7 | 8.4 / 24.1 | 60% | 1.223 / 7.25 | 32% |
| 掃き直し（2 回目以降） | 1.0 / 3.0 | 2.0 / 7.8 | 19% | 0.163 / 1.09 | 5% |
| 武器どうし | 27.3 / 13.3 | 0.7 / 4.2 | 11% | 0.077 / 1.26 | 6% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 42、Candidates 11554 / 39573、ScanSamples 145 / 630、ChunksTested 386 / 1562、BridgeCells 0 / 0、FilledRebuildCells 209 / 6003、BeamRebuildCells 185 / 9166、DistanceRebuildCells 206 / 7108、ChunksCleared 503 / 1756、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 23、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 3、CallsSelf 2 / 3、CallsOther 24 / 22、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **53.6**（破片 0、GC0 0）: Weapons 40.7・SweepRun 39.4・RunCut 39.0・KernelBlow 35.4・ContactSelf 27.4・Control 11.5・ContactOther 11.3・KernelBlowMiss 11.1・BotRead 10.8・KernelPrepare 3.5・KernelPrepareMiss 2.7・ContactRepass 1.5・Bepu 1.0・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・RunMass 0.4・SweepSetup 0.3・FighterSplit 0.3
- 種 1 の 8.23 s: **52.7**（破片 0、GC0 0）: Weapons 51.1・SweepRun 50.1・RunCut 49.9・KernelBlow 46.8・ContactSelf 40.2・ContactOther 10.5・KernelBlowMiss 6.2・KernelPrepare 3.0・KernelPrepareMiss 2.2・Bepu 0.8・Control 0.6・Snap 0.5・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.27 s: **50.0**（破片 0、GC0 0）: Weapons 48.2・SweepRun 47.0・RunCut 46.7・KernelBlow 43.3・ContactSelf 35.4・ContactOther 11.1・KernelBlowMiss 6.9・KernelPrepare 3.2・KernelPrepareMiss 2.5・ContactRepass 1.3・Bepu 0.8・Control 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 8.28 s: **39.9**（破片 0、GC0 1）: Weapons 37.9・SweepRun 36.6・RunCut 36.4・KernelBlow 33.1・ContactSelf 25.5・ContactOther 10.9・KernelBlowMiss 6.0・KernelPrepare 3.2・KernelPrepareMiss 2.3・ContactRepass 1.1・Bepu 0.9・Control 0.7・SweepSetup 0.5・Snap 0.5・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.4
- 種 1 の 8.25 s: **38.0**（破片 0、GC0 0）: Weapons 36.2・SweepRun 34.8・RunCut 34.5・KernelBlow 31.2・ContactSelf 22.0・KernelBlowMiss 12.7・ContactOther 11.3・KernelPrepare 3.2・KernelPrepareMiss 2.7・ContactRepass 2.2・Bepu 0.9・Control 0.6・Cut 0.4・Snap 0.4・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.4
- 種 1 の 8.20 s: **37.3**（破片 0、GC0 0）: Weapons 35.6・SweepRun 34.1・RunCut 33.9・KernelBlow 31.0・ContactSelf 23.3・ContactOther 11.9・KernelBlowMiss 4.0・KernelPrepare 2.8・KernelPrepareMiss 1.8・Bepu 0.8・Snap 0.7・SnapFind 0.6・Control 0.6・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 11.47 s: **31.5**（破片 0、GC0 1）: Weapons 18.4・WeaponClash 13.7・ContactClash 12.2・SweepSetup 9.8・Kicks 8.2・SweepRun 6.1・RunCut 5.9・KernelPrepare 3.8・Control 3.6・KernelPrepareMiss 3.0・DriveFighter 3.0・ContactOther 2.5・Snap 2.4・KernelBlow 2.0・ClashAfter 1.5・ContactRepass 1.3・SnapStiffness 1.1・SnapSplit 1.1・Bepu 0.9・KernelBlowMiss 0.7・ApplyControl 0.6・ContactSelf 0.5・Perception 0.4・FighterStanding 0.4
- 種 1 の 8.22 s: **31.4**（破片 0、GC0 0）: Weapons 29.5・SweepRun 28.4・RunCut 28.1・KernelBlow 24.8・ContactSelf 17.6・ContactOther 10.1・KernelBlowMiss 5.0・KernelPrepare 3.2・KernelPrepareMiss 2.3・ContactRepass 1.4・Bepu 1.0・Control 0.6・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 30.07 s: **30.0**（破片 2、GC0 1）: Weapons 27.3・Cut 17.4・SweepRun 9.0・RunCut 8.5・ContactOther 6.8・KernelBlow 5.2・KernelPrepare 3.3・KernelPrepareMiss 2.9・Control 1.3・ContactSelf 1.1・ContactRepass 0.9・KernelBlowMiss 0.8・WeaponClash 0.8・Bepu 0.8・ContactClash 0.8・BotRead 0.5・FighterSplit 0.5・Perception 0.4・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3・Snap 0.3
- 種 2 の 11.48 s: **28.3**（破片 0、GC0 0）: Control 14.4・BotRead 13.0・SweepRun 11.1・Weapons 10.5・RunCut 10.5・ContactOther 5.6・BotRead2 5.4・KernelBlow 5.3・KernelPrepare 5.1・KernelPrepareMiss 3.4・BotExecute 2.9・WeaponClash 2.4・Kicks 2.4・ContactClash 2.4・ContactRepass 1.6・KernelBlowMiss 1.5・BotPerceive 1.5・Perception 0.9・Bepu 0.8・RunMass 0.6・SweepSetup 0.6・ContactSelf 0.5・DriveFighter 0.5・ApplyControl 0.4

