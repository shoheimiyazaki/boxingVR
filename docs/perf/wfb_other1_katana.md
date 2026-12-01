## perf katana（2026-12-01 17:35、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.6 s。物理 112・判断 78。
チェックサム（計測あり）: 3d8bde8e2004940c 8a21adfb175e63d8 / 計測なし: 3d8bde8e2004940c 8a21adfb175e63d8（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.06 | 2.39 | 7.26 | 9.77 | 13.78 | 0.0% | 164 / 0 |
| 飛んでいる破片の数（描画の粒） | 247 | 241 | 522 | 579 | 594 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.463 | 15.1% | 0.59 | 0.59 | 3.71 |
| 　Perception | 0.127 | 4.2% | 0.21 | 0.21 | 0.91 |
| 　BotRead | 0.014 | 0.5% | 0.01 | 0.01 | 0.21 |
| 　DriveFighter | 0.309 | 10.1% | 0.35 | 0.35 | 3.56 |
| 　ApplyControl | 0.300 | 9.8% | 0.34 | 0.34 | 1.45 |
| 　FighterStamina | 0.048 | 1.6% | 0.06 | 0.06 | 0.49 |
| 　FighterStanding | 0.221 | 7.2% | 0.25 | 0.25 | 0.88 |
| 　ControlTail | 0.011 | 0.4% | 0.01 | 0.01 | 0.18 |
| PreBepu | 0.023 | 0.8% | 0.03 | 0.03 | 0.20 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.07 |
| Bepu | 0.491 | 16.0% | 0.67 | 0.67 | 1.38 |
| CanvasImpacts | 0.008 | 0.2% | 0.01 | 0.01 | 0.22 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| Weapons | 2.006 | 65.4% | 9.41 | 9.41 | 11.94 |
| 　MayTouch | 0.028 | 0.9% | 0.05 | 0.05 | 0.12 |
| 　SweepSetup | 0.118 | 3.9% | 0.65 | 0.65 | 1.91 |
| 　SetupRelative | 0.035 | 1.1% | 0.07 | 0.07 | 0.10 |
| 　SetupFar | 0.020 | 0.6% | 0.06 | 0.06 | 0.11 |
| 　SweepRun | 1.649 | 53.8% | 7.84 | 7.84 | 9.59 |
| 　RunCut | 1.613 | 52.6% | 7.57 | 7.57 | 9.02 |
| 　RunMass | 0.029 | 0.9% | 0.25 | 0.25 | 0.66 |
| 　Snap | 0.106 | 3.4% | 0.53 | 0.53 | 1.98 |
| 　SnapStiffness | 0.013 | 0.4% | 0.15 | 0.15 | 0.80 |
| 　SnapFind | 0.090 | 2.9% | 0.31 | 0.31 | 0.68 |
| 　SnapSplit | 0.001 | 0.0% | 0.07 | 0.07 | 1.03 |
| 　Bend | 0.004 | 0.1% | 0.02 | 0.02 | 0.23 |
| 　Cut | 0.017 | 0.6% | 0.09 | 0.09 | 0.78 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.26 |
| 　WeaponClash | 0.485 | 15.8% | 3.46 | 3.46 | 6.34 |
| 　ClashAfter | 0.003 | 0.1% | 0.07 | 0.07 | 1.19 |
| 　ClashPush | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　ContactSelf | 0.632 | 20.6% | 0.50 | 0.50 | 3.22 |
| 　ContactOther | 0.668 | 21.8% | 4.41 | 4.41 | 7.02 |
| 　ContactRepass | 0.132 | 4.3% | 0.81 | 0.81 | 2.46 |
| 　ContactClash | 0.472 | 15.4% | 3.37 | 3.37 | 6.27 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.12 | 0.74 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.20 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.21 |
| FighterSplit | 0.031 | 1.0% | 0.14 | 0.14 | 2.47 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.13 |
| PostStep | 0.024 | 0.8% | 0.03 | 0.03 | 0.07 |
| 　PostDebris | 0.021 | 0.7% | 0.03 | 0.03 | 0.07 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.761 | 24.8% | 3.28 | 3.28 | 5.01 |
| 　KernelPose | 0.005 | 0.2% | 0.02 | 0.02 | 0.04 |
| 　KernelBlow | 0.840 | 27.4% | 4.24 | 4.24 | 5.86 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.569 | 18.6% | 2.46 | 2.46 | 4.46 |
| 　KernelBlowMiss | 0.154 | 5.0% | 0.78 | 0.78 | 2.31 |
| 　CacheFilled | 0.006 | 0.2% | 0.36 | 0.36 | 0.98 |
| 　CacheDistance | 0.004 | 0.1% | 0.06 | 0.06 | 1.03 |
| 　CacheBeam | 0.004 | 0.1% | 0.12 | 0.12 | 0.78 |
| 　BlowOverlap | 0.035 | 1.1% | 0.38 | 0.38 | 1.03 |
| 　BlowGive | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　BlowPatch | 0.116 | 3.8% | 0.97 | 0.97 | 1.87 |
| 　BlowStep | 0.019 | 0.6% | 0.19 | 0.19 | 0.57 |
| 　BlowFinish | 0.037 | 1.2% | 0.09 | 0.09 | 0.40 |
| （枠の外） | 0.005 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.5 | 2.8 / 2.1 | 4% | 0.632 / 0.50 | 5% |
| 相手の体（最初の掃き） | 9.4 / 13.7 | 5.6 / 24.8 | 49% | 0.668 / 4.41 | 49% |
| 掃き直し（2 回目以降） | 1.3 / 2.8 | 2.0 / 11.5 | 23% | 0.132 / 0.81 | 9% |
| 武器どうし | 8.5 / 10.5 | 3.3 / 12.5 | 25% | 0.472 / 3.37 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 14 / 51、Candidates 11785 / 50510、ScanSamples 228 / 1103、ChunksTested 247 / 1061、BridgeCells 0 / 0、FilledRebuildCells 1909 / 107510、BeamRebuildCells 261 / 11016、DistanceRebuildCells 362 / 13416、ChunksCleared 375 / 1780、NearSweepsSelf 3 / 2、NearSweepsOther 6 / 25、NearSweepsRepass 2 / 12、NearSweepsClash 3 / 13、CallsSelf 3 / 3、CallsOther 9 / 14、CallsRepass 1 / 3、CallsClash 8 / 10、SweepSamples 229 / 1211、RunSamples 9 / 69

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 12.27 s: **13.8**（破片 0、GC0 0）: Weapons 11.9・SweepRun 7.7・RunCut 7.6・ContactOther 7.0・KernelBlow 4.4・KernelPrepare 3.1・WeaponClash 2.9・ContactClash 2.9・KernelPrepareMiss 2.5・Snap 1.6・SweepSetup 1.6・ContactRepass 1.0・BlowPatch 0.9・Control 0.8・Cut 0.8・CacheDistance 0.7・SnapSplit 0.7・Bepu 0.6・KernelBlowMiss 0.6・CacheFilled 0.6・SnapStiffness 0.6・CacheBeam 0.5・BlowOverlap 0.5・Perception 0.5・SnapFind 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.38 s: **12.9**（破片 0、GC0 0）: Weapons 11.1・SweepRun 9.1・RunCut 8.8・WeaponClash 6.3・ContactClash 6.3・KernelBlow 5.1・ContactOther 3.7・KernelPrepare 3.7・KernelPrepareMiss 2.6・BlowPatch 1.7・SweepSetup 1.2・CacheFilled 1.0・KernelBlowMiss 0.8・ContactRepass 0.8・Bepu 0.7・Snap 0.6・Control 0.5・BlowOverlap 0.4・DriveFighter 0.3・ApplyControl 0.3・RunMass 0.3・SnapStiffness 0.3
- 種 1 の 12.40 s: **12.6**（破片 0、GC0 0）: Weapons 10.9・SweepRun 8.8・RunCut 8.6・WeaponClash 5.5・ContactClash 5.4・KernelBlow 5.3・ContactOther 3.5・KernelPrepare 3.3・KernelPrepareMiss 2.0・BlowPatch 1.6・ContactRepass 1.2・SweepSetup 1.2・CacheFilled 0.9・Bepu 0.7・Snap 0.6・Control 0.6・KernelBlowMiss 0.6・ContactSelf 0.5・BlowOverlap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.23 s: **12.1**（破片 0、GC0 0）: Weapons 10.3・SweepRun 9.1・RunCut 8.7・KernelBlow 5.5・ContactOther 5.1・WeaponClash 4.2・ContactClash 4.1・KernelPrepare 3.2・KernelPrepareMiss 2.3・KernelBlowMiss 1.4・BlowPatch 1.3・Control 0.8・BlowOverlap 0.7・SweepSetup 0.7・Bepu 0.6・ContactRepass 0.6・CacheFilled 0.5・Perception 0.5・RunMass 0.4・DriveFighter 0.3・ContactSelf 0.3・ApplyControl 0.3・Snap 0.3
- 種 1 の 12.30 s: **12.1**（破片 0、GC0 0）: Weapons 10.6・SweepRun 9.6・RunCut 9.0・ContactOther 7.0・KernelBlow 5.9・KernelPrepare 3.1・WeaponClash 2.6・ContactClash 2.6・KernelPrepareMiss 2.1・BlowPatch 1.7・BlowOverlap 0.7・Bepu 0.6・Control 0.6・ContactRepass 0.6・RunMass 0.5・KernelBlowMiss 0.5・BlowStep 0.4・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.42 s: **11.6**（破片 0、GC0 1）: Weapons 10.1・SweepRun 8.1・RunCut 7.9・WeaponClash 4.9・ContactClash 4.8・KernelBlow 4.8・ContactOther 3.6・KernelPrepare 3.0・KernelPrepareMiss 1.9・BlowPatch 1.3・SweepSetup 1.1・CacheFilled 0.9・ContactRepass 0.9・Bepu 0.7・KernelBlowMiss 0.6・Snap 0.5・Control 0.5・ContactSelf 0.5・SnapFind 0.4・BlowOverlap 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.43 s: **11.6**（破片 0、GC0 0）: Weapons 9.1・SweepRun 7.2・RunCut 6.9・WeaponClash 4.3・ContactClash 4.2・KernelBlow 3.8・ContactOther 3.7・KernelPrepare 3.0・KernelPrepareMiss 1.9・SweepSetup 1.2・CacheFilled 0.9・ContactRepass 0.9・Disconnect 0.7・Bepu 0.7・BlowPatch 0.7・Control 0.6・KernelBlowMiss 0.5・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3・RunMass 0.3・BlowOverlap 0.3
- 種 2 の 1.77 s: **11.5**（破片 0、GC0 0）: Weapons 10.3・SweepRun 8.8・RunCut 8.5・ContactOther 5.5・KernelBlow 5.1・WeaponClash 3.5・ContactClash 3.5・KernelPrepare 3.3・KernelPrepareMiss 2.7・KernelBlowMiss 1.4・BlowPatch 1.3・ContactRepass 0.8・Bepu 0.6・BlowOverlap 0.6・Snap 0.5・Control 0.5・CacheBeam 0.4・DriveFighter 0.3・Cut 0.3・ApplyControl 0.3
- 種 2 の 1.83 s: **11.3**（破片 0、GC0 1）: Weapons 9.8・SweepRun 8.7・RunCut 8.2・ContactOther 6.5・KernelBlow 4.2・KernelPrepare 4.0・KernelPrepareMiss 3.6・WeaponClash 2.2・ContactClash 2.2・BlowPatch 1.1・ContactRepass 0.9・KernelBlowMiss 0.9・Bepu 0.6・SweepSetup 0.6・BlowOverlap 0.6・RunMass 0.5・Control 0.4・FighterSplit 0.4・DriveFighter 0.3
- 種 1 の 12.50 s: **11.2**（破片 0、GC0 0）: Weapons 9.3・SweepRun 7.8・RunCut 7.4・KernelBlow 4.5・WeaponClash 4.3・ContactClash 4.3・ContactOther 3.5・KernelPrepare 2.8・KernelPrepareMiss 1.7・BlowPatch 0.9・Bepu 0.8・ContactRepass 0.7・SweepSetup 0.7・ContactSelf 0.6・Control 0.6・Snap 0.5・CacheFilled 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・BlowOverlap 0.4・KernelBlowMiss 0.3

