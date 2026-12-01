## perf vfc2（2026-12-01 19:05、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.8 s。物理 112・判断 78。
チェックサム（計測あり）: 80eeaaf2da8bd527 6b94f9bdc41e5f1b / 計測なし: 80eeaaf2da8bd527 6b94f9bdc41e5f1b（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.02 | 2.43 | 6.25 | 11.16 | 30.95 | 0.3% | 326 / 6 |
| 飛んでいる破片の数（描画の粒） | 123 | 117 | 275 | 332 | 400 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.468 | 15.5% | 0.61 | 0.52 | 3.95 |
| 　Perception | 0.096 | 3.2% | 0.11 | 0.11 | 0.83 |
| 　BotRead | 0.055 | 1.8% | 0.06 | 0.06 | 0.79 |
| 　BotPerceive | 0.002 | 0.1% | 0.00 | 0.00 | 0.49 |
| 　BotRead2 | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.13 |
| 　BotExecute | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　DriveFighter | 0.303 | 10.0% | 0.41 | 0.32 | 3.69 |
| 　ApplyControl | 0.290 | 9.6% | 0.33 | 0.31 | 0.91 |
| 　FighterStamina | 0.048 | 1.6% | 0.06 | 0.06 | 0.68 |
| 　FighterStanding | 0.209 | 6.9% | 0.23 | 0.22 | 0.61 |
| 　ControlTail | 0.013 | 0.4% | 0.03 | 0.03 | 1.19 |
| PreBepu | 0.023 | 0.8% | 0.03 | 0.02 | 0.61 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.59 |
| Bepu | 0.626 | 20.7% | 0.80 | 0.79 | 1.85 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.01 | 0.28 |
| FistHits | 0.003 | 0.1% | 0.02 | 0.03 | 0.34 |
| Weapons | 1.783 | 59.0% | 13.51 | 17.11 | 27.40 |
| 　MayTouch | 0.027 | 0.9% | 0.05 | 0.05 | 0.30 |
| 　SweepSetup | 0.099 | 3.3% | 0.22 | 0.22 | 1.75 |
| 　SetupRelative | 0.032 | 1.0% | 0.07 | 0.06 | 0.25 |
| 　SetupFar | 0.018 | 0.6% | 0.05 | 0.05 | 0.12 |
| 　SweepRun | 1.536 | 50.8% | 13.18 | 16.70 | 27.51 |
| 　RunCut | 1.515 | 50.2% | 13.08 | 16.57 | 27.24 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.014 | 0.5% | 0.09 | 0.11 | 0.43 |
| 　Snap | 0.041 | 1.4% | 0.08 | 0.07 | 0.99 |
| 　SnapStiffness | 0.006 | 0.2% | 0.02 | 0.01 | 0.87 |
| 　SnapFind | 0.034 | 1.1% | 0.06 | 0.05 | 0.34 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.00 | 0.79 |
| 　Bend | 0.006 | 0.2% | 0.02 | 0.03 | 0.56 |
| 　Cut | 0.012 | 0.4% | 0.04 | 0.04 | 0.72 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　WeaponClash | 0.109 | 3.6% | 0.66 | 0.60 | 3.65 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.93 |
| 　ClashPush | 0.029 | 0.9% | 0.06 | 0.00 | 0.60 |
| 　ContactSelf | 0.848 | 28.1% | 8.79 | 11.52 | 25.88 |
| 　ContactOther | 0.653 | 21.6% | 3.33 | 4.20 | 22.19 |
| 　ContactRepass | 0.085 | 2.8% | 0.56 | 0.64 | 3.41 |
| 　ContactClash | 0.072 | 2.4% | 0.59 | 0.59 | 3.46 |
| Disconnect | 0.002 | 0.1% | 0.00 | 0.00 | 0.21 |
| Kicks | 0.053 | 1.7% | 0.32 | 0.15 | 4.22 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.51 |
| FighterSplit | 0.029 | 1.0% | 0.13 | 0.16 | 0.84 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.017 | 0.5% | 0.02 | 0.02 | 0.06 |
| 　PostDebris | 0.014 | 0.5% | 0.02 | 0.02 | 0.05 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.692 | 22.9% | 1.87 | 1.82 | 5.07 |
| 　KernelPose | 0.004 | 0.1% | 0.04 | 0.04 | 0.14 |
| 　KernelBlow | 0.814 | 26.9% | 11.16 | 14.70 | 25.09 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.18 |
| 　KernelPrepareMiss | 0.568 | 18.8% | 1.49 | 1.48 | 4.91 |
| 　KernelBlowMiss | 0.201 | 6.7% | 2.20 | 2.46 | 9.83 |
| 　CacheFilled | 0.001 | 0.0% | 0.00 | 0.01 | 0.39 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.00 | 0.78 |
| 　CacheBeam | 0.003 | 0.1% | 0.02 | 0.03 | 0.73 |
| 　BlowOverlap | 0.091 | 3.0% | 2.82 | 3.98 | 9.58 |
| 　BlowGive | 0.004 | 0.1% | 0.12 | 0.18 | 0.77 |
| 　BlowPatch | 0.204 | 6.8% | 4.44 | 6.20 | 12.15 |
| 　BlowStep | 0.025 | 0.8% | 0.61 | 0.93 | 3.48 |
| 　BlowFinish | 0.027 | 0.9% | 0.03 | 0.02 | 0.50 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.4 / 2.9 | 2.9 / 4.0 | 18% | 0.848 / 11.52 | 68% |
| 相手の体（最初の掃き） | 9.7 / 12.1 | 4.8 / 13.0 | 59% | 0.653 / 4.20 | 25% |
| 掃き直し（2 回目以降） | 0.8 / 2.4 | 1.1 / 4.0 | 18% | 0.085 / 0.64 | 4% |
| 武器どうし | 8.2 / 7.8 | 0.5 / 1.2 | 6% | 0.072 / 0.59 | 3% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 24、Candidates 11219 / 35547、ScanSamples 187 / 1693、ChunksTested 334 / 2594、BridgeCells 0 / 0、FilledRebuildCells 193 / 468、BeamRebuildCells 121 / 396、DistanceRebuildCells 167 / 470、ChunksCleared 553 / 3006、NearSweepsSelf 3 / 4、NearSweepsOther 5 / 14、NearSweepsRepass 1 / 4、NearSweepsClash 1 / 2、CallsSelf 2 / 3、CallsOther 10 / 14、CallsRepass 1 / 2、CallsClash 8 / 12、SweepSamples 199 / 2066、RunSamples 8 / 114

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 38.95 s: **30.9**（破片 4、GC0 0）: SweepRun 27.5・Weapons 27.4・RunCut 27.2・KernelBlow 22.7・ContactOther 22.2・BlowPatch 9.9・BlowOverlap 7.0・KernelPrepare 4.5・KernelPrepareMiss 4.0・KernelBlowMiss 3.5・WeaponClash 2.6・ContactClash 2.6・Kicks 1.3・ContactSelf 1.3・Bepu 1.2・ContactRepass 1.1・BlowStep 0.8・Control 0.7・SweepSetup 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 29.32 s: **28.0**（破片 2、GC0 0）: Weapons 26.5・SweepRun 26.2・RunCut 26.0・ContactSelf 25.9・KernelBlow 25.1・BlowPatch 12.2・BlowOverlap 9.6・BlowStep 1.1・KernelBlowMiss 1.0・KernelPrepare 0.8・Bepu 0.7・KernelPrepareMiss 0.5・ContactOther 0.5・Control 0.4
- 種 2 の 38.93 s: **27.9**（破片 4、GC0 0）: SweepRun 24.0・Weapons 23.8・RunCut 23.8・ContactOther 18.9・KernelBlow 18.6・BlowPatch 8.4・BlowOverlap 5.1・KernelPrepare 5.1・KernelPrepareMiss 4.6・KernelBlowMiss 3.1・WeaponClash 2.8・ContactClash 2.7・Kicks 1.5・Bepu 1.2・ContactRepass 1.2・ContactSelf 0.7・BlowStep 0.6・Control 0.6・SweepSetup 0.6・DriveFighter 0.4・ApplyControl 0.3・FistHits 0.3・FighterSplit 0.3
- 種 2 の 6.60 s: **27.1**（破片 0、GC0 0）: Weapons 25.8・ContactSelf 25.6・SweepRun 25.6・RunCut 25.4・KernelBlow 24.8・BlowPatch 9.7・BlowOverlap 9.2・BlowStep 3.5・KernelBlowMiss 1.2・BlowGive 0.8・KernelPrepare 0.6・Bepu 0.5・KernelPrepareMiss 0.5・Control 0.4
- 種 2 の 6.65 s: **23.8**（破片 0、GC0 0）: Weapons 22.5・ContactSelf 22.3・SweepRun 22.2・RunCut 22.0・KernelBlow 21.5・BlowPatch 10.6・BlowOverlap 6.0・BlowStep 3.3・BlowGive 0.8・Bepu 0.6・KernelPrepare 0.5・Control 0.4
- 種 1 の 8.23 s: **23.0**（破片 0、GC0 0）: Weapons 21.5・SweepRun 21.0・RunCut 20.8・KernelBlow 18.6・ContactSelf 18.2・BlowOverlap 6.6・BlowPatch 6.1・BlowStep 3.3・KernelPrepare 2.2・ContactOther 2.1・KernelPrepareMiss 1.7・ContactRepass 1.0・KernelBlowMiss 1.0・Bepu 0.7・BlowGive 0.7・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 25.88 s: **20.8**（破片 2、GC0 0）: Weapons 19.5・ContactSelf 19.3・SweepRun 19.2・RunCut 19.1・KernelBlow 18.4・BlowPatch 8.7・BlowOverlap 7.1・KernelBlowMiss 1.1・KernelPrepare 0.7・Bepu 0.6・BlowStep 0.5・Control 0.4・KernelPrepareMiss 0.4
- 種 1 の 14.27 s: **19.2**（破片 0、GC0 0）: Weapons 17.8・SweepRun 17.5・RunCut 17.3・ContactSelf 16.7・KernelBlow 16.1・BlowPatch 8.1・BlowOverlap 5.2・KernelBlowMiss 1.8・KernelPrepare 1.2・KernelPrepareMiss 0.9・ContactOther 0.8・Bepu 0.7・Control 0.4・BlowStep 0.4・DriveFighter 0.3
- 種 1 の 8.27 s: **18.3**（破片 0、GC0 0）: Weapons 16.8・SweepRun 16.4・RunCut 16.2・KernelBlow 14.4・ContactSelf 14.3・BlowPatch 6.7・BlowOverlap 3.8・BlowStep 1.9・KernelPrepare 1.8・ContactOther 1.6・KernelPrepareMiss 1.4・KernelBlowMiss 1.1・ContactRepass 0.7・Bepu 0.7・Control 0.5・BlowGive 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 39.10 s: **17.9**（破片 4、GC0 0）: Weapons 15.6・SweepRun 14.8・RunCut 14.8・KernelBlow 11.4・ContactOther 11.4・KernelBlowMiss 9.8・KernelPrepare 3.2・KernelPrepareMiss 2.8・ContactRepass 2.4・WeaponClash 1.5・ContactClash 1.5・Bepu 1.1・Control 0.8・SweepSetup 0.4・DriveFighter 0.4・BlowPatch 0.4・ApplyControl 0.4

