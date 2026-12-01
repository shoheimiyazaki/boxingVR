## perf vfc2（2026-12-01 09:38、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.1 s。物理 111・判断 78。
チェックサム（計測あり）: ea6a58150bfdf89c 32394c3ea4038cae
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.48 | 3.60 | 10.45 | 15.60 | 29.99 | 0.6% | 603 / 6 |
| 飛んでいる破片の数（描画の粒） | 135 | 117 | 420 | 614 | 655 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.556 | 12.4% | 1.25 | 1.69 | 8.67 |
| 　Perception | 0.112 | 2.5% | 0.24 | 0.29 | 1.67 |
| 　BotRead | 0.067 | 1.5% | 0.33 | 0.58 | 6.10 |
| 　BotPerceive | 0.002 | 0.0% | 0.04 | 0.07 | 1.58 |
| 　DriveFighter | 0.362 | 8.1% | 0.66 | 0.79 | 6.70 |
| 　ApplyControl | 0.347 | 7.8% | 0.51 | 0.52 | 4.78 |
| 　FighterStamina | 0.051 | 1.1% | 0.07 | 0.07 | 0.72 |
| 　FighterStanding | 0.192 | 4.3% | 0.19 | 0.19 | 1.29 |
| 　FighterDown | 0.067 | 1.5% | 0.19 | 0.20 | 4.00 |
| 　ControlTail | 0.013 | 0.3% | 0.02 | 0.02 | 0.18 |
| PreBepu | 0.022 | 0.5% | 0.03 | 0.03 | 0.13 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.01 | 0.11 |
| Bepu | 0.688 | 15.4% | 1.84 | 2.19 | 14.90 |
| CanvasImpacts | 0.012 | 0.3% | 0.02 | 0.02 | 8.11 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.03 | 0.58 |
| Weapons | 3.127 | 69.9% | 14.27 | 14.96 | 20.50 |
| 　MayTouch | 0.046 | 1.0% | 0.08 | 0.08 | 0.15 |
| 　SweepSetup | 0.240 | 5.4% | 1.35 | 1.57 | 8.40 |
| 　SetupRelative | 0.107 | 2.4% | 0.66 | 0.61 | 1.74 |
| 　SetupFar | 0.031 | 0.7% | 0.11 | 0.12 | 0.20 |
| 　SweepRun | 2.526 | 56.4% | 11.62 | 12.14 | 19.72 |
| 　RunCut | 2.500 | 55.9% | 11.53 | 12.03 | 19.47 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.017 | 0.4% | 0.05 | 0.07 | 0.61 |
| 　Snap | 0.073 | 1.6% | 0.48 | 0.42 | 4.12 |
| 　SnapStiffness | 0.010 | 0.2% | 0.07 | 0.10 | 4.03 |
| 　SnapFind | 0.061 | 1.4% | 0.33 | 0.31 | 0.70 |
| 　SnapSplit | 0.001 | 0.0% | 0.07 | 0.00 | 3.56 |
| 　Bend | 0.007 | 0.1% | 0.03 | 0.03 | 0.81 |
| 　Cut | 0.015 | 0.3% | 0.07 | 0.08 | 4.55 |
| 　Debris | 0.003 | 0.1% | 0.01 | 0.01 | 1.52 |
| 　WeaponClash | 0.427 | 9.5% | 1.55 | 1.64 | 9.91 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 1.52 |
| 　ClashPush | 0.080 | 1.8% | 0.26 | 0.26 | 1.36 |
| 　ContactSelf | 1.077 | 24.1% | 1.86 | 2.38 | 20.16 |
| 　ContactOther | 1.304 | 29.1% | 8.42 | 8.53 | 13.62 |
| 　ContactRepass | 0.182 | 4.1% | 2.09 | 2.04 | 4.81 |
| 　ContactClash | 0.332 | 7.4% | 1.25 | 1.35 | 9.22 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.00 | 0.22 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| FighterSplit | 0.031 | 0.7% | 0.17 | 0.28 | 4.89 |
| After | 0.008 | 0.2% | 0.02 | 0.02 | 0.39 |
| PostStep | 0.021 | 0.5% | 0.03 | 0.04 | 0.61 |
| 　PostDebris | 0.018 | 0.4% | 0.03 | 0.03 | 0.60 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.46 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.18 |
| 　KernelPrepare | 1.482 | 33.1% | 6.50 | 6.47 | 11.04 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　KernelBlow | 1.008 | 22.5% | 4.99 | 5.51 | 18.60 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.09 |
| 　KernelPrepareMiss | 1.280 | 28.6% | 5.59 | 5.60 | 10.55 |
| 　KernelBlowMiss | 0.176 | 3.9% | 0.83 | 0.88 | 3.91 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.5 / 2.6 | 2.8 / 2.0 | 3% | 1.077 / 2.38 | 17% |
| 相手の体（最初の掃き） | 16.7 / 26.4 | 10.5 / 38.6 | 64% | 1.304 / 8.53 | 60% |
| 掃き直し（2 回目以降） | 1.0 / 5.8 | 1.9 / 14.9 | 25% | 0.182 / 2.04 | 14% |
| 武器どうし | 15.6 / 23.4 | 2.4 / 5.0 | 8% | 0.332 / 1.35 | 9% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 18 / 62、Candidates 29649 / 125510、ScanSamples 73 / 204、ChunksTested 180 / 555、BridgeCells 0 / 0、FilledRebuildCells 204 / 5032、BeamRebuildCells 169 / 3301、DistanceRebuildCells 219 / 6761、ChunksCleared 211 / 506、NearSweepsSelf 3 / 2、NearSweepsOther 10 / 39、NearSweepsRepass 2 / 15、NearSweepsClash 2 / 6、CallsSelf 3 / 3、CallsOther 17 / 26、CallsRepass 1 / 6、CallsClash 16 / 24

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.95 s: **30.0**（破片 0、GC0 0）: Bepu 14.9・Weapons 13.5・ContactOther 11.9・SweepRun 11.0・RunCut 10.9・KernelPrepare 7.6・KernelPrepareMiss 7.2・KernelBlow 3.3・SweepSetup 1.7・SetupRelative 1.3・ContactRepass 0.8・Control 0.8・KernelBlowMiss 0.7・FistHits 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3・Snap 0.3
- 種 1 の 8.77 s: **26.7**（破片 0、GC0 0）: Weapons 20.5・ContactSelf 20.2・SweepRun 19.7・RunCut 19.5・KernelBlow 18.6・FighterSplit 4.9・KernelBlowMiss 1.2・KernelPrepare 0.9・Bepu 0.7・Control 0.5・KernelPrepareMiss 0.3・Snap 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 27.92 s: **26.4**（破片 0、GC0 0）: Bepu 13.0・Weapons 12.4・SweepRun 10.0・RunCut 10.0・KernelPrepare 8.1・KernelPrepareMiss 7.2・ContactOther 6.2・WeaponClash 2.9・ContactClash 2.5・ContactRepass 2.1・KernelBlow 1.9・Control 0.9・KernelBlowMiss 0.9・SweepSetup 0.8・DriveFighter 0.7・ApplyControl 0.6・ContactSelf 0.5・FighterDown 0.5・ClashPush 0.4
- 種 1 の 26.95 s: **23.8**（破片 0、GC0 1）: Weapons 15.6・SweepRun 13.6・RunCut 13.5・ContactOther 11.0・KernelPrepare 8.2・Control 6.8・KernelPrepareMiss 6.5・BotRead 6.1・KernelBlow 5.3・ContactRepass 3.5・BotPerceive 1.6・Bepu 1.2・KernelBlowMiss 1.0・SweepSetup 0.8・DriveFighter 0.5・ApplyControl 0.4・ContactSelf 0.4・WeaponClash 0.4・ContactClash 0.3・Snap 0.3
- 種 1 の 8.73 s: **19.4**（破片 0、GC0 0）: Weapons 17.9・ContactSelf 17.5・SweepRun 17.3・RunCut 17.1・KernelBlow 16.1・KernelBlowMiss 3.2・KernelPrepare 1.0・KernelPrepareMiss 0.8・Bepu 0.7・Control 0.6・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 26.05 s: **19.4**（破片 0、GC0 0）: Weapons 17.5・SweepSetup 8.4・WeaponClash 8.1・ContactClash 8.0・SweepRun 7.7・RunCut 7.7・ContactOther 5.1・KernelBlow 3.8・KernelPrepare 3.8・KernelPrepareMiss 2.7・ContactSelf 2.7・ContactRepass 1.3・Bepu 1.1・Snap 0.9・SnapStiffness 0.7・Control 0.7・KernelBlowMiss 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 27.22 s: **18.9**（破片 0、GC0 1）: Weapons 10.6・SweepRun 7.1・RunCut 7.1・Control 6.9・DriveFighter 6.7・ContactOther 6.1・KernelPrepare 4.7・KernelPrepareMiss 3.7・WeaponClash 2.4・KernelBlow 2.4・ContactRepass 1.4・ClashPush 1.4・SweepSetup 1.3・Bepu 1.1・ApplyControl 1.0・ContactClash 1.0・FighterDown 0.9・ContactSelf 0.4・Snap 0.3
- 種 1 の 7.32 s: **18.4**（破片 0、GC0 0）: Weapons 15.6・SweepRun 12.7・RunCut 12.6・ContactOther 10.7・KernelPrepare 7.7・KernelPrepareMiss 7.1・KernelBlow 4.9・ContactRepass 4.0・SweepSetup 2.1・KernelBlowMiss 1.8・Bepu 1.5・SetupRelative 1.5・Control 1.0・DriveFighter 0.7・ApplyControl 0.6・FighterStanding 0.4
- 種 1 の 10.42 s: **18.0**（破片 0、GC0 0）: Weapons 11.3・SweepRun 10.4・RunCut 10.2・ContactOther 6.8・Control 5.9・KernelPrepare 5.6・BotRead 5.3・KernelPrepareMiss 4.9・KernelBlow 4.6・ContactSelf 2.6・ContactRepass 1.6・Bepu 0.6・KernelBlowMiss 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3・SweepSetup 0.3
- 種 1 の 27.50 s: **17.9**（破片 0、GC0 0）: Weapons 15.6・SweepRun 13.1・RunCut 13.0・KernelPrepare 9.3・ContactOther 8.9・KernelPrepareMiss 7.9・KernelBlow 3.6・WeaponClash 3.2・ContactRepass 3.0・ContactClash 2.4・Bepu 1.1・Control 1.0・SweepSetup 0.8・ClashPush 0.7・DriveFighter 0.7・ApplyControl 0.6・KernelBlowMiss 0.5・FighterDown 0.5・Snap 0.4・SnapFind 0.4

