## perf vfc2（2026-12-01 10:57、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.8 s。物理 111・判断 78。
チェックサム（計測あり）: b59faf5991aa5a43 3b0cb5df8a57bb3e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.35 | 2.32 | 7.94 | 12.19 | 31.43 | 0.3% | 435 / 2 |
| 飛んでいる破片の数（描画の粒） | 158 | 121 | 468 | 511 | 518 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.544 | 16.3% | 1.33 | 1.48 | 10.85 |
| 　Perception | 0.110 | 3.3% | 0.19 | 0.21 | 1.06 |
| 　BotRead | 0.064 | 1.9% | 0.47 | 0.60 | 10.14 |
| 　BotPerceive | 0.003 | 0.1% | 0.00 | 0.00 | 0.47 |
| 　BotRead2 | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　BotExecute | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　DriveFighter | 0.355 | 10.6% | 0.59 | 0.53 | 5.56 |
| 　ApplyControl | 0.336 | 10.0% | 0.43 | 0.43 | 3.44 |
| 　FighterStamina | 0.049 | 1.5% | 0.06 | 0.06 | 3.17 |
| 　FighterStanding | 0.254 | 7.6% | 0.31 | 0.31 | 1.63 |
| 　ControlTail | 0.014 | 0.4% | 0.08 | 0.13 | 2.64 |
| PreBepu | 0.020 | 0.6% | 0.03 | 0.03 | 0.24 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.01 | 0.23 |
| Bepu | 0.615 | 18.4% | 0.99 | 1.13 | 9.35 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.23 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.19 |
| Weapons | 2.072 | 61.9% | 13.44 | 16.41 | 26.77 |
| 　MayTouch | 0.055 | 1.7% | 0.07 | 0.07 | 0.32 |
| 　SweepSetup | 0.134 | 4.0% | 0.52 | 0.66 | 9.34 |
| 　SetupRelative | 0.042 | 1.3% | 0.09 | 0.09 | 0.21 |
| 　SetupFar | 0.021 | 0.6% | 0.06 | 0.06 | 0.16 |
| 　SweepRun | 1.586 | 47.3% | 12.01 | 14.59 | 25.56 |
| 　RunCut | 1.554 | 46.4% | 11.73 | 14.32 | 25.36 |
| 　RunMass | 0.025 | 0.7% | 0.25 | 0.23 | 1.22 |
| 　Snap | 0.069 | 2.1% | 0.33 | 0.32 | 2.86 |
| 　SnapStiffness | 0.009 | 0.3% | 0.06 | 0.07 | 1.58 |
| 　SnapFind | 0.059 | 1.7% | 0.25 | 0.22 | 0.67 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.03 | 2.81 |
| 　Bend | 0.008 | 0.2% | 0.05 | 0.06 | 0.86 |
| 　Cut | 0.019 | 0.6% | 0.42 | 0.77 | 16.54 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.57 |
| 　WeaponClash | 0.159 | 4.7% | 0.91 | 1.11 | 12.16 |
| 　ClashAfter | 0.000 | 0.0% | 0.02 | 0.04 | 0.93 |
| 　ClashPush | 0.066 | 2.0% | 0.02 | 0.00 | 0.94 |
| 　ContactSelf | 0.523 | 15.6% | 4.99 | 8.34 | 25.65 |
| 　ContactOther | 1.071 | 32.0% | 6.14 | 5.14 | 12.68 |
| 　ContactRepass | 0.144 | 4.3% | 0.80 | 0.88 | 4.21 |
| 　ContactClash | 0.076 | 2.3% | 0.84 | 1.05 | 11.19 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.20 |
| Kicks | 0.021 | 0.6% | 0.26 | 0.42 | 2.73 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.24 |
| FighterSplit | 0.037 | 1.1% | 0.35 | 0.40 | 3.90 |
| After | 0.006 | 0.2% | 0.02 | 0.02 | 0.04 |
| PostStep | 0.018 | 0.5% | 0.03 | 0.03 | 0.75 |
| 　PostDebris | 0.015 | 0.5% | 0.03 | 0.02 | 0.28 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.74 |
| 　KernelPrepare | 0.724 | 21.6% | 3.02 | 2.91 | 5.30 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.821 | 24.5% | 8.67 | 11.37 | 24.85 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.574 | 17.1% | 2.28 | 2.22 | 4.48 |
| 　KernelBlowMiss | 0.163 | 4.9% | 1.15 | 1.39 | 7.97 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.9 / 3.1 | 1.9 / 4.3 | 9% | 0.523 / 8.34 | 54% |
| 相手の体（最初の掃き） | 24.5 / 23.2 | 8.4 / 27.5 | 58% | 1.071 / 5.14 | 33% |
| 掃き直し（2 回目以降） | 1.0 / 3.5 | 2.0 / 9.8 | 20% | 0.144 / 0.88 | 6% |
| 武器どうし | 27.3 / 14.2 | 0.7 / 6.1 | 13% | 0.076 / 1.05 | 7% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 52、Candidates 11554 / 46593、ScanSamples 145 / 948、ChunksTested 386 / 1860、BridgeCells 0 / 0、FilledRebuildCells 209 / 4499、BeamRebuildCells 185 / 3045、DistanceRebuildCells 206 / 5503、ChunksCleared 503 / 1547、NearSweepsSelf 2 / 4、NearSweepsOther 8 / 29、NearSweepsRepass 2 / 10、NearSweepsClash 1 / 8、CallsSelf 2 / 3、CallsOther 24 / 24、CallsRepass 1 / 3、CallsClash 27 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.30 s: **31.4**（破片 0、GC0 0）: Weapons 19.2・SweepRun 18.2・RunCut 17.9・KernelBlow 14.9・ContactSelf 12.6・Control 10.8・BotRead 10.1・ContactOther 5.5・KernelPrepare 2.9・KernelBlowMiss 2.3・KernelPrepareMiss 2.2・Bepu 1.0・ContactRepass 0.7・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3・SweepSetup 0.3
- 種 1 の 30.07 s: **29.4**（破片 2、GC0 0）: Weapons 26.8・Cut 16.5・SweepRun 9.2・RunCut 8.8・ContactOther 7.2・KernelBlow 5.4・KernelPrepare 3.3・KernelPrepareMiss 2.9・Control 1.2・ContactSelf 1.1・ContactRepass 0.9・Bepu 0.9・KernelBlowMiss 0.8・WeaponClash 0.8・ContactClash 0.7・BotRead 0.6・FighterSplit 0.5・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3・SweepSetup 0.3
- 種 2 の 6.63 s: **27.4**（破片 0、GC0 0）: Weapons 25.9・ContactSelf 25.6・SweepRun 25.6・RunCut 25.4・KernelBlow 24.8・Bepu 0.7・Control 0.5・KernelPrepare 0.5・KernelBlowMiss 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 6.65 s: **26.7**（破片 0、GC0 0）: Weapons 25.4・ContactSelf 25.1・SweepRun 25.0・RunCut 24.8・KernelBlow 24.2・Bepu 0.6・KernelPrepare 0.6・Control 0.5・KernelPrepareMiss 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 6.60 s: **25.6**（破片 0、GC0 0）: Weapons 24.4・ContactSelf 24.2・SweepRun 24.1・RunCut 24.0・KernelBlow 23.3・KernelBlowMiss 1.1・KernelPrepare 0.6・Bepu 0.5・Control 0.5・KernelPrepareMiss 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 8.23 s: **23.9**（破片 0、GC0 0）: Weapons 22.5・SweepRun 21.9・RunCut 21.7・KernelBlow 19.3・ContactSelf 18.0・ContactOther 4.2・KernelPrepare 2.4・KernelPrepareMiss 1.7・KernelBlowMiss 0.9・Bepu 0.7・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 11.47 s: **23.3**（破片 0、GC0 1）: Weapons 16.5・WeaponClash 12.2・ContactClash 11.2・SweepSetup 9.3・SweepRun 5.5・RunCut 5.4・KernelPrepare 3.5・Control 3.1・KernelPrepareMiss 2.8・Kicks 2.7・DriveFighter 2.7・ContactOther 2.3・Snap 1.8・KernelBlow 1.8・ContactRepass 1.2・ClashAfter 0.9・SnapStiffness 0.9・SnapSplit 0.8・Bepu 0.7・ContactSelf 0.5・KernelBlowMiss 0.5・ApplyControl 0.4
- 種 1 の 8.27 s: **21.3**（破片 0、GC0 0）: Weapons 19.6・SweepRun 18.8・RunCut 18.6・KernelBlow 16.0・ContactSelf 14.6・ContactOther 4.3・KernelPrepare 2.6・KernelPrepareMiss 1.9・KernelBlowMiss 1.0・Bepu 0.8・Control 0.6・ContactRepass 0.5・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 8.28 s: **21.1**（破片 0、GC0 0）: Weapons 19.5・SweepRun 18.7・RunCut 18.6・KernelBlow 16.0・ContactSelf 14.4・ContactOther 4.3・KernelPrepare 2.5・KernelPrepareMiss 1.7・KernelBlowMiss 0.9・Bepu 0.8・Control 0.6・ContactRepass 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 30.13 s: **20.0**（破片 2、GC0 0）: Bepu 9.4・Weapons 9.3・SweepRun 7.7・RunCut 7.5・ContactOther 5.1・KernelBlow 4.9・KernelPrepare 2.6・WeaponClash 2.5・ContactClash 2.4・KernelPrepareMiss 1.4・ContactSelf 1.3・Control 1.0・Snap 0.8・SnapFind 0.6・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4・BotRead 0.3

