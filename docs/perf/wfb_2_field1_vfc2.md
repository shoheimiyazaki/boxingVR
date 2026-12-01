## perf vfc2（2026-12-01 09:37、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.8 s。物理 111・判断 78。
チェックサム（計測あり）: ea6a58150bfdf89c 32394c3ea4038cae
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.61 | 3.69 | 10.73 | 15.46 | 29.30 | 0.6% | 600 / 5 |
| 飛んでいる破片の数（描画の粒） | 135 | 117 | 420 | 614 | 655 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.597 | 12.9% | 1.46 | 2.08 | 8.15 |
| 　Perception | 0.123 | 2.7% | 0.23 | 0.26 | 1.73 |
| 　BotRead | 0.072 | 1.6% | 0.46 | 0.85 | 5.76 |
| 　BotPerceive | 0.002 | 0.0% | 0.04 | 0.07 | 1.42 |
| 　DriveFighter | 0.386 | 8.4% | 0.74 | 0.95 | 7.89 |
| 　ApplyControl | 0.369 | 8.0% | 0.53 | 0.55 | 3.76 |
| 　FighterStamina | 0.055 | 1.2% | 0.07 | 0.07 | 1.57 |
| 　FighterStanding | 0.204 | 4.4% | 0.19 | 0.17 | 1.37 |
| 　FighterDown | 0.070 | 1.5% | 0.20 | 0.24 | 3.16 |
| 　ControlTail | 0.014 | 0.3% | 0.02 | 0.02 | 0.22 |
| PreBepu | 0.024 | 0.5% | 0.03 | 0.03 | 0.18 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.01 | 0.16 |
| Bepu | 0.724 | 15.7% | 1.61 | 2.14 | 14.51 |
| CanvasImpacts | 0.013 | 0.3% | 0.02 | 0.02 | 8.81 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.03 | 0.49 |
| Weapons | 3.179 | 68.9% | 14.39 | 14.83 | 20.19 |
| 　MayTouch | 0.047 | 1.0% | 0.09 | 0.09 | 0.17 |
| 　SweepSetup | 0.248 | 5.4% | 1.32 | 1.35 | 8.53 |
| 　SetupRelative | 0.110 | 2.4% | 0.63 | 0.55 | 1.86 |
| 　SetupFar | 0.033 | 0.7% | 0.12 | 0.13 | 0.20 |
| 　SweepRun | 2.559 | 55.5% | 11.70 | 12.06 | 19.46 |
| 　RunCut | 2.532 | 54.9% | 11.61 | 11.97 | 19.23 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.017 | 0.4% | 0.05 | 0.05 | 0.59 |
| 　Snap | 0.076 | 1.6% | 0.53 | 0.48 | 4.44 |
| 　SnapStiffness | 0.011 | 0.2% | 0.08 | 0.08 | 4.34 |
| 　SnapFind | 0.063 | 1.4% | 0.36 | 0.39 | 0.91 |
| 　SnapSplit | 0.001 | 0.0% | 0.07 | 0.00 | 3.52 |
| 　Bend | 0.007 | 0.1% | 0.03 | 0.03 | 0.73 |
| 　Cut | 0.016 | 0.3% | 0.08 | 0.08 | 4.56 |
| 　Debris | 0.003 | 0.1% | 0.01 | 0.01 | 1.69 |
| 　WeaponClash | 0.434 | 9.4% | 1.45 | 1.62 | 10.12 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 1.69 |
| 　ClashPush | 0.080 | 1.7% | 0.26 | 0.31 | 1.56 |
| 　ContactSelf | 1.090 | 23.6% | 1.76 | 2.29 | 19.89 |
| 　ContactOther | 1.327 | 28.8% | 8.62 | 8.19 | 13.98 |
| 　ContactRepass | 0.184 | 4.0% | 2.19 | 2.33 | 4.86 |
| 　ContactClash | 0.338 | 7.3% | 1.16 | 1.28 | 9.41 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.00 | 0.22 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.50 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.033 | 0.7% | 0.16 | 0.24 | 4.51 |
| After | 0.009 | 0.2% | 0.02 | 0.02 | 0.40 |
| PostStep | 0.021 | 0.5% | 0.04 | 0.04 | 0.63 |
| 　PostDebris | 0.018 | 0.4% | 0.03 | 0.03 | 0.62 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.44 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| 　KernelPrepare | 1.500 | 32.5% | 6.49 | 6.53 | 10.28 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　KernelBlow | 1.021 | 22.1% | 5.07 | 5.38 | 18.38 |
| 　FinishReplay | 0.002 | 0.0% | 0.01 | 0.01 | 0.10 |
| 　KernelPrepareMiss | 1.295 | 28.1% | 5.53 | 5.60 | 9.57 |
| 　KernelBlowMiss | 0.180 | 3.9% | 0.80 | 0.80 | 3.97 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.5 / 2.5 | 2.8 / 1.9 | 3% | 1.090 / 2.29 | 16% |
| 相手の体（最初の掃き） | 16.7 / 29.0 | 10.5 / 37.9 | 60% | 1.327 / 8.19 | 58% |
| 掃き直し（2 回目以降） | 1.0 / 7.2 | 1.9 / 16.9 | 27% | 0.184 / 2.33 | 17% |
| 武器どうし | 15.6 / 27.0 | 2.4 / 6.0 | 10% | 0.338 / 1.28 | 9% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 18 / 62、Candidates 29649 / 126796、ScanSamples 73 / 215、ChunksTested 180 / 596、BridgeCells 0 / 0、FilledRebuildCells 204 / 5032、BeamRebuildCells 169 / 3298、DistanceRebuildCells 219 / 6761、ChunksCleared 211 / 546、NearSweepsSelf 3 / 2、NearSweepsOther 10 / 39、NearSweepsRepass 2 / 16、NearSweepsClash 2 / 5、CallsSelf 3 / 2、CallsOther 17 / 27、CallsRepass 1 / 7、CallsClash 16 / 24

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.95 s: **29.3**（破片 0、GC0 0）: Bepu 14.5・Weapons 13.2・ContactOther 11.6・SweepRun 10.8・RunCut 10.6・KernelPrepare 7.5・KernelPrepareMiss 7.2・KernelBlow 3.1・SweepSetup 1.7・SetupRelative 1.3・ContactRepass 0.9・Control 0.8・KernelBlowMiss 0.7・DriveFighter 0.5・FistHits 0.5・ApplyControl 0.5・FighterStanding 0.3・Snap 0.3
- 種 1 の 8.77 s: **26.0**（破片 0、GC0 0）: Weapons 20.2・ContactSelf 19.9・SweepRun 19.5・RunCut 19.2・KernelBlow 18.4・FighterSplit 4.5・KernelBlowMiss 1.2・KernelPrepare 0.8・Bepu 0.7・Control 0.5・KernelPrepareMiss 0.3・Snap 0.3・DriveFighter 0.3
- 種 1 の 27.92 s: **24.4**（破片 0、GC0 0）: Bepu 13.3・Weapons 10.3・SweepRun 8.6・RunCut 8.6・KernelPrepare 7.1・KernelPrepareMiss 6.3・ContactOther 5.1・WeaponClash 2.5・ContactClash 2.2・ContactRepass 1.9・KernelBlow 1.4・Control 0.7・KernelBlowMiss 0.7・SweepSetup 0.6・DriveFighter 0.5・ApplyControl 0.5・ContactSelf 0.4・FighterDown 0.4
- 種 1 の 26.95 s: **21.8**（破片 0、GC0 1）: Weapons 14.6・SweepRun 12.5・RunCut 12.4・ContactOther 9.7・KernelPrepare 7.8・KernelPrepareMiss 6.3・Control 5.8・BotRead 5.1・KernelBlow 4.5・ContactRepass 3.7・BotPerceive 1.4・Bepu 1.2・SweepSetup 1.2・KernelBlowMiss 0.8・DriveFighter 0.5・ApplyControl 0.4・ContactSelf 0.4・WeaponClash 0.4・ContactClash 0.3・Snap 0.3
- 種 1 の 27.22 s: **21.1**（破片 0、GC0 1）: Weapons 11.6・Control 8.2・DriveFighter 7.9・SweepRun 7.5・RunCut 7.5・ContactOther 6.8・KernelPrepare 4.9・KernelPrepareMiss 3.9・KernelBlow 2.6・WeaponClash 2.4・ClashPush 1.6・ContactRepass 1.5・SweepSetup 1.4・Bepu 1.2・ApplyControl 1.2・FighterDown 1.0・ContactClash 0.7・ContactSelf 0.4・Snap 0.3
- 種 1 の 6.83 s: **20.3**（破片 0、GC0 0）: Weapons 17.9・ContactOther 14.0・SweepRun 13.4・RunCut 13.4・KernelBlow 8.0・KernelPrepare 5.3・KernelPrepareMiss 3.6・ContactRepass 2.9・SweepSetup 2.6・SetupRelative 1.9・Control 1.2・Snap 1.0・Bepu 1.0・SnapFind 0.9・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.5・KernelBlowMiss 0.4・Perception 0.3
- 種 1 の 26.05 s: **19.6**（破片 0、GC0 0）: Weapons 17.6・SweepSetup 8.5・WeaponClash 8.2・ContactClash 8.2・SweepRun 7.7・RunCut 7.7・ContactOther 5.1・KernelBlow 3.9・KernelPrepare 3.8・ContactSelf 2.7・KernelPrepareMiss 2.7・ContactRepass 1.3・Bepu 1.1・Snap 0.9・SnapStiffness 0.7・Control 0.7・KernelBlowMiss 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.73 s: **19.3**（破片 0、GC0 0）: Weapons 17.9・ContactSelf 17.6・SweepRun 17.4・RunCut 17.2・KernelBlow 16.2・KernelBlowMiss 3.3・KernelPrepare 1.0・KernelPrepareMiss 0.8・Bepu 0.6・Control 0.5・DriveFighter 0.3
- 種 1 の 10.32 s: **19.0**（破片 0、GC0 1）: Weapons 11.3・SweepRun 9.7・RunCut 9.6・Control 6.6・ContactOther 5.8・BotRead 5.8・KernelPrepare 4.8・KernelBlow 4.7・KernelPrepareMiss 4.1・ContactRepass 2.8・ContactSelf 2.3・KernelBlowMiss 1.2・Bepu 0.9・SweepSetup 0.7・DriveFighter 0.5・ApplyControl 0.5・Snap 0.5・SnapFind 0.4・FighterStanding 0.3
- 種 1 の 7.08 s: **18.9**（破片 0、GC0 1）: Weapons 16.5・SweepRun 12.8・RunCut 12.7・ContactOther 12.3・KernelBlow 7.0・KernelPrepare 5.7・KernelPrepareMiss 4.8・ContactRepass 3.2・SweepSetup 2.4・SetupRelative 1.6・Bepu 1.2・Control 0.9・KernelBlowMiss 0.9・Snap 0.7・SnapFind 0.6・DriveFighter 0.6・ApplyControl 0.5・FighterStanding 0.4・WeaponClash 0.3・ContactClash 0.3

