## perf vfc2（2026-12-01 11:14、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 15.2 s。物理 111・判断 78。
チェックサム（計測あり）: 80eeaaf2da8bd527 6b94f9bdc41e5f1b
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.03 | 2.41 | 6.46 | 11.75 | 30.69 | 0.3% | 329 / 3 |
| 飛んでいる破片の数（描画の粒） | 123 | 117 | 275 | 332 | 400 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.475 | 15.7% | 1.13 | 1.02 | 11.65 |
| 　Perception | 0.090 | 3.0% | 0.10 | 0.10 | 0.71 |
| 　BotRead | 0.069 | 2.3% | 0.33 | 0.51 | 11.03 |
| 　BotPerceive | 0.002 | 0.0% | 0.00 | 0.00 | 0.43 |
| 　BotRead2 | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　BotExecute | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　DriveFighter | 0.299 | 9.9% | 0.60 | 0.38 | 7.40 |
| 　ApplyControl | 0.288 | 9.5% | 0.51 | 0.33 | 7.39 |
| 　FighterStamina | 0.047 | 1.5% | 0.06 | 0.06 | 1.64 |
| 　FighterStanding | 0.209 | 6.9% | 0.41 | 0.23 | 7.29 |
| 　ControlTail | 0.014 | 0.5% | 0.09 | 0.02 | 3.19 |
| PreBepu | 0.023 | 0.7% | 0.03 | 0.03 | 0.32 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.30 |
| Bepu | 0.619 | 20.4% | 0.87 | 0.78 | 8.93 |
| CanvasImpacts | 0.010 | 0.3% | 0.01 | 0.01 | 7.84 |
| FistHits | 0.003 | 0.1% | 0.07 | 0.13 | 2.93 |
| Weapons | 1.789 | 59.1% | 13.16 | 16.78 | 26.92 |
| 　MayTouch | 0.027 | 0.9% | 0.05 | 0.04 | 0.14 |
| 　SweepSetup | 0.102 | 3.4% | 0.53 | 0.54 | 8.46 |
| 　SetupRelative | 0.031 | 1.0% | 0.06 | 0.06 | 0.16 |
| 　SetupFar | 0.017 | 0.6% | 0.04 | 0.04 | 0.15 |
| 　SweepRun | 1.538 | 50.8% | 12.32 | 15.69 | 27.11 |
| 　RunCut | 1.518 | 50.1% | 12.20 | 15.57 | 26.87 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.014 | 0.5% | 0.09 | 0.10 | 0.49 |
| 　Snap | 0.041 | 1.4% | 0.12 | 0.11 | 1.61 |
| 　SnapStiffness | 0.006 | 0.2% | 0.06 | 0.06 | 1.53 |
| 　SnapFind | 0.034 | 1.1% | 0.06 | 0.05 | 0.29 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 1.55 |
| 　Bend | 0.006 | 0.2% | 0.02 | 0.01 | 0.66 |
| 　Cut | 0.014 | 0.5% | 0.27 | 0.50 | 11.10 |
| 　Debris | 0.002 | 0.1% | 0.01 | 0.02 | 0.29 |
| 　WeaponClash | 0.113 | 3.7% | 0.98 | 0.95 | 10.19 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.90 |
| 　ClashPush | 0.029 | 1.0% | 0.05 | 0.02 | 0.58 |
| 　ContactSelf | 0.850 | 28.1% | 8.12 | 11.20 | 25.79 |
| 　ContactOther | 0.653 | 21.6% | 3.08 | 3.55 | 21.69 |
| 　ContactRepass | 0.085 | 2.8% | 0.59 | 0.47 | 3.38 |
| 　ContactClash | 0.076 | 2.5% | 0.93 | 0.92 | 10.15 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.33 |
| Kicks | 0.053 | 1.7% | 0.38 | 0.29 | 4.19 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.030 | 1.0% | 0.28 | 0.14 | 7.62 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.016 | 0.5% | 0.02 | 0.02 | 0.69 |
| 　PostDebris | 0.014 | 0.5% | 0.02 | 0.02 | 0.29 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.12 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.69 |
| 　KernelPrepare | 0.693 | 22.9% | 1.88 | 1.83 | 5.05 |
| 　KernelPose | 0.004 | 0.1% | 0.03 | 0.03 | 0.14 |
| 　KernelBlow | 0.816 | 27.0% | 10.28 | 13.70 | 25.05 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　KernelPrepareMiss | 0.569 | 18.8% | 1.51 | 1.50 | 4.71 |
| 　KernelBlowMiss | 0.203 | 6.7% | 1.95 | 1.89 | 9.36 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.4 / 3.0 | 2.9 / 4.1 | 18% | 0.850 / 11.20 | 69% |
| 相手の体（最初の掃き） | 9.7 / 12.2 | 4.8 / 13.2 | 57% | 0.653 / 3.55 | 22% |
| 掃き直し（2 回目以降） | 0.8 / 2.1 | 1.1 / 4.0 | 17% | 0.085 / 0.47 | 3% |
| 武器どうし | 8.2 / 9.0 | 0.5 / 1.8 | 8% | 0.076 / 0.92 | 6% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 25、Candidates 11219 / 35453、ScanSamples 187 / 1512、ChunksTested 334 / 2422、BridgeCells 0 / 0、FilledRebuildCells 258 / 3725、BeamRebuildCells 186 / 5625、DistanceRebuildCells 166 / 7311、ChunksCleared 553 / 3159、NearSweepsSelf 3 / 4、NearSweepsOther 5 / 13、NearSweepsRepass 1 / 4、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 10 / 13、CallsRepass 1 / 2、CallsClash 8 / 11

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 38.95 s: **30.7**（破片 4、GC0 0）: SweepRun 27.1・Weapons 26.9・RunCut 26.9・KernelBlow 22.4・ContactOther 21.7・KernelPrepare 4.4・KernelPrepareMiss 4.0・KernelBlowMiss 3.6・WeaponClash 2.6・ContactClash 2.5・Bepu 1.5・ContactSelf 1.4・Kicks 1.2・ContactRepass 1.0・Control 0.6・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.3
- 種 2 の 38.93 s: **29.9**（破片 4、GC0 0）: SweepRun 23.7・RunCut 23.4・Weapons 23.4・ContactOther 18.6・KernelBlow 18.3・KernelPrepare 5.1・KernelPrepareMiss 4.6・KernelBlowMiss 3.1・FistHits 2.9・WeaponClash 2.7・ContactClash 2.7・Kicks 1.5・ContactRepass 1.2・Bepu 1.2・ContactSelf 0.7・Control 0.6・SweepSetup 0.5・DriveFighter 0.4・ApplyControl 0.3・FighterSplit 0.3
- 種 2 の 29.32 s: **27.8**（破片 2、GC0 0）: Weapons 26.4・SweepRun 26.1・RunCut 25.9・ContactSelf 25.8・KernelBlow 25.0・KernelBlowMiss 1.0・KernelPrepare 0.8・Bepu 0.7・KernelPrepareMiss 0.5・ContactOther 0.5・Control 0.4
- 種 2 の 6.60 s: **26.5**（破片 0、GC0 0）: Weapons 25.4・ContactSelf 25.2・SweepRun 25.2・RunCut 25.0・KernelBlow 24.4・KernelBlowMiss 1.2・KernelPrepare 0.6・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 2 の 6.65 s: **23.8**（破片 0、GC0 0）: Weapons 22.3・ContactSelf 22.1・SweepRun 22.0・RunCut 21.8・KernelBlow 21.3・Bepu 0.7・Control 0.5・KernelPrepare 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.23 s: **23.3**（破片 0、GC0 0）: Weapons 21.7・SweepRun 21.2・RunCut 21.1・KernelBlow 18.7・ContactSelf 18.3・KernelPrepare 2.4・ContactOther 2.1・KernelPrepareMiss 1.9・ContactRepass 1.2・KernelBlowMiss 1.1・Bepu 0.7・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 14.27 s: **21.6**（破片 0、GC0 0）: Weapons 20.3・SweepRun 20.0・RunCut 19.9・ContactSelf 19.2・KernelBlow 18.7・KernelBlowMiss 1.4・KernelPrepare 1.2・KernelPrepareMiss 0.8・ContactOther 0.8・Bepu 0.7・Control 0.4
- 種 2 の 25.88 s: **20.8**（破片 2、GC0 0）: Weapons 19.5・ContactSelf 19.3・SweepRun 19.2・RunCut 19.1・KernelBlow 18.4・KernelBlowMiss 1.0・KernelPrepare 0.7・Bepu 0.6・Control 0.4・KernelPrepareMiss 0.4
- 種 1 の 8.27 s: **18.7**（破片 0、GC0 1）: Weapons 17.3・SweepRun 16.7・RunCut 16.5・KernelBlow 14.7・ContactSelf 14.6・KernelPrepare 1.8・ContactOther 1.7・KernelPrepareMiss 1.5・KernelBlowMiss 1.1・ContactRepass 0.9・Bepu 0.6・Control 0.5・DriveFighter 0.3
- 種 2 の 25.87 s: **17.6**（破片 2、GC0 0）: Weapons 16.4・ContactSelf 16.3・SweepRun 16.2・RunCut 16.1・KernelBlow 15.6・KernelBlowMiss 0.9・Bepu 0.6・KernelPrepare 0.4・Control 0.4

