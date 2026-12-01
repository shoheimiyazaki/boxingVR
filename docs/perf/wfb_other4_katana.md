## perf katana（2026-12-01 17:38、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 8.2 s。物理 112・判断 78。
チェックサム（計測あり）: 8c23f3c87ea74c01 5564db83db5a150f / 計測なし: 8c23f3c87ea74c01 5564db83db5a150f（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.31 | 2.48 | 7.75 | 11.43 | 16.02 | 0.0% | 161 / 0 |
| 飛んでいる破片の数（描画の粒） | 188 | 215 | 429 | 432 | 447 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.446 | 13.5% | 0.54 | 0.54 | 2.72 |
| 　Perception | 0.073 | 2.2% | 0.11 | 0.11 | 0.61 |
| 　BotRead | 0.029 | 0.9% | 0.04 | 0.04 | 0.24 |
| 　DriveFighter | 0.331 | 10.0% | 0.38 | 0.38 | 2.62 |
| 　ApplyControl | 0.315 | 9.5% | 0.37 | 0.37 | 0.74 |
| 　FighterStamina | 0.045 | 1.4% | 0.06 | 0.06 | 0.44 |
| 　FighterStanding | 0.237 | 7.2% | 0.27 | 0.27 | 0.50 |
| 　ControlTail | 0.011 | 0.3% | 0.01 | 0.01 | 0.28 |
| PreBepu | 0.022 | 0.7% | 0.03 | 0.03 | 0.05 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.03 |
| Bepu | 0.497 | 15.0% | 0.70 | 0.70 | 1.00 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.01 | 0.05 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| Weapons | 2.269 | 68.6% | 11.12 | 11.12 | 14.57 |
| 　MayTouch | 0.029 | 0.9% | 0.05 | 0.05 | 0.07 |
| 　SweepSetup | 0.109 | 3.3% | 0.32 | 0.32 | 1.97 |
| 　SetupRelative | 0.034 | 1.0% | 0.07 | 0.07 | 0.11 |
| 　SetupFar | 0.018 | 0.6% | 0.06 | 0.06 | 0.10 |
| 　SweepRun | 1.870 | 56.5% | 10.19 | 10.19 | 12.88 |
| 　RunCut | 1.839 | 55.6% | 9.97 | 9.97 | 12.74 |
| 　RunMass | 0.025 | 0.8% | 0.20 | 0.20 | 0.66 |
| 　Snap | 0.082 | 2.5% | 0.28 | 0.28 | 1.10 |
| 　SnapStiffness | 0.009 | 0.3% | 0.05 | 0.05 | 0.52 |
| 　SnapFind | 0.072 | 2.2% | 0.22 | 0.22 | 0.46 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 0.78 |
| 　Bend | 0.004 | 0.1% | 0.02 | 0.02 | 0.20 |
| 　Cut | 0.015 | 0.4% | 0.06 | 0.06 | 1.51 |
| 　Debris | 0.003 | 0.1% | 0.02 | 0.02 | 0.20 |
| 　WeaponClash | 0.304 | 9.2% | 1.96 | 1.96 | 4.20 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| 　ClashPush | 0.058 | 1.8% | 0.05 | 0.05 | 0.43 |
| 　ContactSelf | 0.724 | 21.9% | 0.25 | 0.25 | 6.03 |
| 　ContactOther | 0.956 | 28.9% | 6.80 | 6.80 | 9.49 |
| 　ContactRepass | 0.174 | 5.2% | 1.91 | 1.91 | 3.43 |
| 　ContactClash | 0.237 | 7.2% | 1.90 | 1.90 | 4.16 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.22 |
| FighterSplit | 0.032 | 1.0% | 0.29 | 0.29 | 3.35 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.02 |
| PostStep | 0.019 | 0.6% | 0.02 | 0.02 | 0.07 |
| 　PostDebris | 0.016 | 0.5% | 0.02 | 0.02 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.999 | 30.2% | 5.85 | 5.85 | 7.20 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.04 |
| 　KernelBlow | 0.832 | 25.1% | 4.08 | 4.08 | 6.51 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.01 | 0.23 |
| 　KernelPrepareMiss | 0.764 | 23.1% | 5.10 | 5.10 | 6.64 |
| 　KernelBlowMiss | 0.108 | 3.3% | 0.76 | 0.76 | 2.10 |
| 　CacheFilled | 0.001 | 0.0% | 0.07 | 0.07 | 1.67 |
| 　CacheDistance | 0.003 | 0.1% | 0.00 | 0.00 | 0.94 |
| 　CacheBeam | 0.003 | 0.1% | 0.03 | 0.03 | 0.49 |
| 　BlowOverlap | 0.015 | 0.5% | 0.14 | 0.14 | 0.59 |
| 　BlowGive | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　BlowPatch | 0.097 | 2.9% | 0.50 | 0.50 | 1.40 |
| 　BlowStep | 0.011 | 0.3% | 0.07 | 0.07 | 0.26 |
| 　BlowFinish | 0.050 | 1.5% | 0.12 | 0.12 | 0.76 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 2.3 | 3.0 / 1.6 | 3% | 0.724 / 0.25 | 2% |
| 相手の体（最初の掃き） | 9.9 / 11.0 | 5.8 / 30.0 | 49% | 0.956 / 6.80 | 63% |
| 掃き直し（2 回目以降） | 1.2 / 3.1 | 1.5 / 16.6 | 27% | 0.174 / 1.91 | 18% |
| 武器どうし | 9.1 / 6.0 | 2.0 / 13.4 | 22% | 0.237 / 1.90 | 18% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 62、Candidates 18078 / 118525、ScanSamples 105 / 568、ChunksTested 125 / 575、BridgeCells 0 / 0、FilledRebuildCells 213 / 216、BeamRebuildCells 129 / 1170、DistanceRebuildCells 201 / 153、ChunksCleared 159 / 895、NearSweepsSelf 3 / 2、NearSweepsOther 6 / 30、NearSweepsRepass 1 / 17、NearSweepsClash 2 / 13、CallsSelf 3 / 2、CallsOther 10 / 11、CallsRepass 1 / 3、CallsClash 9 / 6、SweepSamples 110 / 566、RunSamples 5 / 26

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 1.83 s: **16.0**（破片 0、GC0 1）: Weapons 14.6・SweepRun 12.0・RunCut 11.8・ContactOther 9.5・KernelPrepare 7.0・KernelPrepareMiss 6.0・KernelBlow 4.8・WeaponClash 2.6・ContactClash 2.6・ContactRepass 2.3・SweepSetup 2.0・CacheFilled 1.7・KernelBlowMiss 0.9・Bepu 0.7・BlowPatch 0.6・Control 0.5・Snap 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 5.53 s: **15.3**（破片 0、GC0 0）: Weapons 14.0・SweepRun 12.9・RunCut 12.7・ContactOther 7.1・KernelBlow 6.5・KernelPrepare 6.2・KernelPrepareMiss 4.4・ContactRepass 3.4・WeaponClash 2.9・ContactClash 2.9・BlowPatch 1.2・KernelBlowMiss 0.8・Bepu 0.6・Snap 0.5・Control 0.5・SnapFind 0.5・ContactSelf 0.4・BlowOverlap 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 1.85 s: **14.9**（破片 0、GC0 0）: Weapons 12.8・SweepRun 12.0・RunCut 11.4・ContactOther 8.4・KernelPrepare 7.0・KernelPrepareMiss 6.1・KernelBlow 4.4・ContactRepass 2.4・WeaponClash 1.7・ContactClash 1.7・Bepu 0.9・Control 0.6・KernelBlowMiss 0.6・RunMass 0.5・FighterSplit 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3・BlowPatch 0.3
- 種 2 の 8.95 s: **14.8**（破片 0、GC0 0）: Weapons 12.7・SweepRun 11.6・RunCut 11.1・ContactOther 8.5・KernelBlow 5.8・KernelPrepare 5.2・KernelPrepareMiss 4.3・WeaponClash 2.1・ContactClash 2.1・ContactRepass 1.6・BlowPatch 1.4・KernelBlowMiss 1.0・Bepu 1.0・Control 0.7・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3・FighterSplit 0.3・BlowOverlap 0.3
- 種 2 の 2.05 s: **14.4**（破片 0、GC0 0）: Weapons 12.6・SweepRun 11.8・RunCut 11.4・ContactOther 8.5・KernelPrepare 7.2・KernelPrepareMiss 6.6・KernelBlow 4.2・ContactRepass 2.4・WeaponClash 1.4・ContactClash 1.4・Bepu 0.8・BlowPatch 0.7・Control 0.5・KernelBlowMiss 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・RunMass 0.4
- 種 2 の 1.93 s: **13.4**（破片 0、GC0 0）: Weapons 11.7・SweepRun 11.0・RunCut 10.6・ContactOther 7.3・KernelPrepare 6.6・KernelPrepareMiss 5.8・KernelBlow 4.0・WeaponClash 2.1・ContactClash 2.1・ContactRepass 2.1・Bepu 0.8・Control 0.5・BlowPatch 0.5・KernelBlowMiss 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・RunMass 0.3
- 種 2 の 1.98 s: **13.4**（破片 0、GC0 0）: Weapons 12.0・SweepRun 11.3・RunCut 11.0・ContactOther 7.2・KernelPrepare 7.0・KernelPrepareMiss 6.3・KernelBlow 4.0・ContactRepass 2.3・WeaponClash 2.3・ContactClash 2.3・Bepu 0.6・KernelBlowMiss 0.6・BlowPatch 0.5・Control 0.4・Snap 0.4
- 種 2 の 1.87 s: **13.0**（破片 0、GC0 0）: Weapons 11.6・SweepRun 11.0・RunCut 10.8・ContactOther 7.3・KernelPrepare 6.9・KernelPrepareMiss 6.2・KernelBlow 3.9・ContactRepass 2.4・WeaponClash 1.8・ContactClash 1.8・Bepu 0.7・KernelBlowMiss 0.6・Control 0.4・BlowPatch 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 1.77 s: **12.8**（破片 0、GC0 0）: Weapons 11.7・SweepRun 10.3・RunCut 9.9・ContactOther 6.6・KernelPrepare 5.1・KernelBlow 4.8・KernelPrepareMiss 4.1・WeaponClash 3.3・ContactClash 3.3・ContactRepass 1.3・KernelBlowMiss 1.2・BlowPatch 0.7・Bepu 0.6・Snap 0.5・Control 0.4・CacheBeam 0.4・RunMass 0.4・Cut 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 3.10 s: **12.5**（破片 1、GC0 0）: Weapons 10.8・SweepRun 9.3・RunCut 9.3・ContactOther 4.8・KernelBlow 4.7・KernelPrepare 4.5・KernelPrepareMiss 4.0・WeaponClash 3.1・ContactClash 2.7・ContactRepass 1.6・KernelBlowMiss 1.5・ContactSelf 0.9・Control 0.8・Bepu 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・Snap 0.4・ClashPush 0.4・SnapFind 0.3

