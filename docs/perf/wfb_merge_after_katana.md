## perf katana（2026-12-01 19:03、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.9 s。物理 112・判断 78。
チェックサム（計測あり）: bb1dad640c2d531c 69b196fea4809251 / 計測なし: bb1dad640c2d531c 69b196fea4809251（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.64 | 1.92 | 6.53 | 9.15 | 15.08 | 0.0% | 262 / 5 |
| 飛んでいる破片の数（描画の粒） | 166 | 161 | 366 | 661 | 667 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.462 | 17.5% | 0.59 | 0.62 | 2.48 |
| 　Perception | 0.105 | 4.0% | 0.18 | 0.19 | 1.39 |
| 　BotRead | 0.020 | 0.8% | 0.03 | 0.03 | 0.57 |
| 　DriveFighter | 0.323 | 12.2% | 0.36 | 0.37 | 2.37 |
| 　ApplyControl | 0.310 | 11.8% | 0.35 | 0.36 | 1.20 |
| 　FighterStamina | 0.047 | 1.8% | 0.06 | 0.07 | 0.69 |
| 　FighterStanding | 0.218 | 8.3% | 0.24 | 0.25 | 0.79 |
| 　FighterDown | 0.013 | 0.5% | 0.00 | 0.00 | 0.23 |
| 　ControlTail | 0.012 | 0.5% | 0.02 | 0.02 | 0.23 |
| PreBepu | 0.023 | 0.9% | 0.03 | 0.03 | 0.53 |
| 　Remember | 0.012 | 0.5% | 0.01 | 0.01 | 0.52 |
| Bepu | 0.499 | 18.9% | 0.70 | 0.72 | 1.77 |
| CanvasImpacts | 0.009 | 0.3% | 0.01 | 0.01 | 0.48 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.12 |
| Weapons | 1.578 | 59.9% | 8.77 | 9.56 | 13.70 |
| 　MayTouch | 0.027 | 1.0% | 0.05 | 0.05 | 0.10 |
| 　SweepSetup | 0.086 | 3.3% | 0.28 | 0.27 | 1.86 |
| 　SetupRelative | 0.026 | 1.0% | 0.07 | 0.07 | 0.40 |
| 　SetupFar | 0.015 | 0.6% | 0.06 | 0.06 | 0.09 |
| 　SweepRun | 1.244 | 47.2% | 7.80 | 8.50 | 12.82 |
| 　RunCut | 1.217 | 46.2% | 7.56 | 8.19 | 12.45 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.022 | 0.8% | 0.20 | 0.26 | 0.62 |
| 　Snap | 0.082 | 3.1% | 0.34 | 0.37 | 1.12 |
| 　SnapStiffness | 0.010 | 0.4% | 0.06 | 0.07 | 0.43 |
| 　SnapFind | 0.071 | 2.7% | 0.27 | 0.29 | 0.50 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.00 | 0.97 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.03 | 0.22 |
| 　Cut | 0.013 | 0.5% | 0.09 | 0.12 | 0.86 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.04 | 0.07 |
| 　WeaponClash | 0.358 | 13.6% | 2.55 | 2.59 | 5.08 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　ClashPush | 0.032 | 1.2% | 0.01 | 0.01 | 0.39 |
| 　ContactSelf | 0.492 | 18.7% | 0.85 | 0.94 | 4.20 |
| 　ContactOther | 0.525 | 19.9% | 4.43 | 4.97 | 7.40 |
| 　ContactRepass | 0.104 | 3.9% | 0.70 | 0.77 | 1.86 |
| 　ContactClash | 0.317 | 12.0% | 2.52 | 2.56 | 5.05 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.00 | 0.27 |
| Kicks | 0.001 | 0.1% | 0.00 | 0.00 | 0.27 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| FighterSplit | 0.030 | 1.2% | 0.22 | 0.29 | 1.15 |
| After | 0.007 | 0.3% | 0.01 | 0.02 | 0.18 |
| PostStep | 0.017 | 0.6% | 0.02 | 0.02 | 0.25 |
| 　PostDebris | 0.014 | 0.5% | 0.02 | 0.02 | 0.25 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.15 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.630 | 23.9% | 3.20 | 3.27 | 4.90 |
| 　KernelPose | 0.004 | 0.2% | 0.02 | 0.02 | 0.06 |
| 　KernelBlow | 0.578 | 21.9% | 4.32 | 4.88 | 9.15 |
| 　FinishReplay | 0.002 | 0.1% | 0.02 | 0.03 | 0.26 |
| 　KernelPrepareMiss | 0.477 | 18.1% | 2.42 | 2.46 | 4.34 |
| 　KernelBlowMiss | 0.125 | 4.8% | 0.76 | 0.77 | 1.53 |
| 　CacheFilled | 0.002 | 0.1% | 0.03 | 0.02 | 1.09 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.00 | 0.83 |
| 　CacheBeam | 0.002 | 0.1% | 0.04 | 0.05 | 0.48 |
| 　BlowOverlap | 0.032 | 1.2% | 0.55 | 0.72 | 2.55 |
| 　BlowGive | 0.002 | 0.1% | 0.03 | 0.04 | 0.16 |
| 　BlowPatch | 0.106 | 4.0% | 1.27 | 1.49 | 3.04 |
| 　BlowStep | 0.016 | 0.6% | 0.25 | 0.33 | 1.15 |
| 　BlowFinish | 0.028 | 1.1% | 0.06 | 0.05 | 0.77 |
| （枠の外） | 0.004 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 3.2 | 2.9 / 3.0 | 6% | 0.492 / 0.94 | 10% |
| 相手の体（最初の掃き） | 8.2 / 12.5 | 4.4 / 23.5 | 48% | 0.525 / 4.97 | 54% |
| 掃き直し（2 回目以降） | 1.1 / 2.7 | 1.6 / 10.4 | 21% | 0.104 / 0.77 | 8% |
| 武器どうし | 7.8 / 6.6 | 2.5 / 12.5 | 25% | 0.317 / 2.56 | 28% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 11 / 49、Candidates 8981 / 48895、ScanSamples 184 / 1055、ChunksTested 214 / 916、BridgeCells 0 / 0、FilledRebuildCells 654 / 9044、BeamRebuildCells 67 / 740、DistanceRebuildCells 104 / 324、ChunksCleared 270 / 1418、NearSweepsSelf 3 / 3、NearSweepsOther 4 / 23、NearSweepsRepass 2 / 10、NearSweepsClash 2 / 13、CallsSelf 3 / 3、CallsOther 8 / 12、CallsRepass 1 / 3、CallsClash 8 / 6、SweepSamples 190 / 1142、RunSamples 7 / 84

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 20.65 s: **15.1**（破片 0、GC0 0）: Weapons 13.7・SweepRun 12.8・RunCut 12.5・KernelBlow 9.2・ContactOther 5.3・WeaponClash 4.5・ContactClash 4.5・ContactSelf 3.3・KernelPrepare 3.2・BlowPatch 3.0・KernelPrepareMiss 2.2・BlowOverlap 1.9・KernelBlowMiss 1.5・BlowStep 0.9・Bepu 0.6・ContactRepass 0.4・Control 0.4・Snap 0.4・SnapFind 0.4・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 5.30 s: **13.7**（破片 0、GC0 1）: Weapons 11.9・SweepRun 10.3・RunCut 10.0・KernelBlow 6.3・ContactOther 6.0・KernelPrepare 3.7・WeaponClash 3.1・ContactClash 3.1・KernelPrepareMiss 2.7・BlowPatch 2.4・ContactRepass 1.2・ContactSelf 1.1・Control 0.9・Bepu 0.7・BlowStep 0.7・BlowOverlap 0.7・DriveFighter 0.6・ApplyControl 0.6・Snap 0.5・KernelBlowMiss 0.5・SnapFind 0.4・SweepSetup 0.4
- 種 1 の 15.40 s: **13.0**（破片 0、GC0 0）: Weapons 10.9・SweepRun 9.6・RunCut 9.2・KernelBlow 7.7・ContactOther 7.2・BlowPatch 2.7・ContactSelf 1.7・BlowOverlap 1.6・KernelPrepare 1.5・WeaponClash 1.4・ContactClash 1.4・BlowStep 0.9・Bepu 0.7・Control 0.7・FighterSplit 0.6・KernelPrepareMiss 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・FighterStanding 0.3
- 種 2 の 20.63 s: **12.9**（破片 0、GC0 1）: Weapons 11.5・SweepRun 10.6・RunCut 10.5・KernelBlow 7.0・ContactOther 5.4・KernelPrepare 3.5・WeaponClash 3.1・ContactClash 3.1・BlowPatch 3.0・KernelPrepareMiss 2.5・ContactSelf 2.3・KernelBlowMiss 1.1・BlowOverlap 1.0・Bepu 0.6・ContactRepass 0.6・BlowStep 0.5・Control 0.5・SweepSetup 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 1.77 s: **11.9**（破片 0、GC0 0）: Weapons 10.5・SweepRun 8.9・RunCut 8.6・ContactOther 5.6・KernelBlow 5.1・WeaponClash 3.5・ContactClash 3.5・KernelPrepare 3.4・KernelPrepareMiss 2.8・KernelBlowMiss 1.4・BlowPatch 1.3・ContactRepass 0.9・Bepu 0.7・BlowOverlap 0.6・Control 0.6・Snap 0.5・CacheBeam 0.4・Cut 0.4・DriveFighter 0.4・ApplyControl 0.4・BlowStep 0.3・RunMass 0.3
- 種 1 の 10.22 s: **11.9**（破片 0、GC0 1）: Weapons 10.1・SweepRun 8.8・RunCut 8.2・KernelBlow 5.3・ContactOther 3.8・ContactSelf 3.8・KernelPrepare 2.8・KernelPrepareMiss 2.3・BlowPatch 2.2・WeaponClash 1.1・ContactClash 1.1・ContactRepass 0.9・Bepu 0.7・KernelBlowMiss 0.7・BlowOverlap 0.7・Control 0.6・RunMass 0.5・SweepSetup 0.5・DriveFighter 0.3・ApplyControl 0.3・BlowStep 0.3・FighterSplit 0.3
- 種 2 の 29.98 s: **11.4**（破片 0、GC0 0）: Weapons 9.6・SweepRun 8.9・RunCut 8.4・ContactOther 7.4・KernelBlow 6.5・KernelPrepare 1.8・BlowPatch 1.8・BlowOverlap 1.6・KernelPrepareMiss 1.3・BlowStep 1.2・Control 1.0・WeaponClash 0.9・ContactClash 0.9・ContactSelf 0.7・Bepu 0.6・KernelBlowMiss 0.5・Perception 0.5・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4・ContactRepass 0.3
- 種 2 の 16.28 s: **11.2**（破片 0、GC0 0）: Weapons 9.5・SweepRun 8.7・RunCut 8.6・KernelBlow 5.6・WeaponClash 4.1・ContactClash 4.1・ContactOther 3.7・KernelPrepare 3.0・KernelPrepareMiss 2.1・BlowPatch 2.0・ContactSelf 1.3・KernelBlowMiss 1.2・Bepu 1.0・Control 0.6・BlowOverlap 0.6・DriveFighter 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.3
- 種 2 の 1.83 s: **11.2**（破片 0、GC0 0）: Weapons 9.5・SweepRun 8.7・RunCut 8.3・ContactOther 6.3・KernelBlow 4.2・KernelPrepare 4.0・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・BlowPatch 1.1・KernelBlowMiss 0.9・ContactRepass 0.9・Bepu 0.7・BlowOverlap 0.6・Control 0.5・RunMass 0.5・FighterSplit 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 14.52 s: **11.2**（破片 0、GC0 0）: Weapons 9.2・SweepRun 8.2・RunCut 7.7・ContactOther 5.0・KernelBlow 4.1・KernelPrepare 3.5・KernelPrepareMiss 2.7・WeaponClash 2.0・ContactClash 2.0・ContactRepass 1.1・BlowPatch 1.1・ContactSelf 0.9・Bepu 0.7・Control 0.7・KernelBlowMiss 0.5・RunMass 0.5・FighterSplit 0.4・BlowOverlap 0.4・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SnapFind 0.3

