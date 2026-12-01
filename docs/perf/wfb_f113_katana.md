## perf katana（2026-12-01 17:50、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.3 s。物理 113・判断 78。
チェックサム（計測あり）: 3d8bde8e2004940c 8a21adfb175e63d8 / 計測なし: 3d8bde8e2004940c 8a21adfb175e63d8（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.95 | 2.26 | 6.89 | 9.75 | 13.84 | 0.0% | 165 / 0 |
| 飛んでいる破片の数（描画の粒） | 247 | 241 | 522 | 579 | 594 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.432 | 14.6% | 0.60 | 0.60 | 2.64 |
| 　Perception | 0.120 | 4.1% | 0.21 | 0.21 | 0.70 |
| 　BotRead | 0.013 | 0.4% | 0.02 | 0.02 | 0.05 |
| 　DriveFighter | 0.287 | 9.7% | 0.35 | 0.35 | 2.54 |
| 　ApplyControl | 0.280 | 9.5% | 0.35 | 0.35 | 0.82 |
| 　FighterStamina | 0.044 | 1.5% | 0.06 | 0.06 | 0.59 |
| 　FighterStanding | 0.208 | 7.1% | 0.25 | 0.25 | 0.36 |
| 　ControlTail | 0.011 | 0.4% | 0.01 | 0.01 | 0.04 |
| PreBepu | 0.021 | 0.7% | 0.03 | 0.03 | 0.41 |
| 　Remember | 0.011 | 0.4% | 0.01 | 0.01 | 0.05 |
| Bepu | 0.459 | 15.6% | 0.66 | 0.66 | 0.92 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.01 | 0.09 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Weapons | 1.962 | 66.5% | 9.45 | 9.45 | 12.01 |
| 　MayTouch | 0.027 | 0.9% | 0.05 | 0.05 | 0.07 |
| 　SweepSetup | 0.114 | 3.9% | 0.63 | 0.63 | 1.63 |
| 　SetupRelative | 0.034 | 1.2% | 0.06 | 0.06 | 0.09 |
| 　SetupFar | 0.019 | 0.6% | 0.06 | 0.06 | 0.10 |
| 　SweepRun | 1.620 | 54.9% | 7.89 | 7.89 | 10.02 |
| 　RunCut | 1.586 | 53.8% | 7.61 | 7.61 | 9.49 |
| 　RunMass | 0.028 | 1.0% | 0.26 | 0.26 | 0.66 |
| 　Snap | 0.103 | 3.5% | 0.55 | 0.55 | 2.01 |
| 　SnapStiffness | 0.012 | 0.4% | 0.17 | 0.17 | 0.93 |
| 　SnapFind | 0.088 | 3.0% | 0.30 | 0.30 | 0.68 |
| 　SnapSplit | 0.001 | 0.0% | 0.07 | 0.07 | 0.93 |
| 　Bend | 0.004 | 0.1% | 0.02 | 0.02 | 0.20 |
| 　Cut | 0.016 | 0.5% | 0.10 | 0.10 | 0.76 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.03 | 0.05 |
| 　WeaponClash | 0.471 | 16.0% | 3.34 | 3.34 | 6.35 |
| 　ClashAfter | 0.002 | 0.1% | 0.07 | 0.07 | 1.18 |
| 　ClashPush | 0.002 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　ContactSelf | 0.620 | 21.0% | 0.40 | 0.40 | 2.91 |
| 　ContactOther | 0.659 | 22.3% | 4.61 | 4.61 | 7.30 |
| 　ContactRepass | 0.131 | 4.4% | 0.88 | 0.88 | 2.45 |
| 　ContactClash | 0.459 | 15.6% | 3.25 | 3.25 | 6.29 |
| Disconnect | 0.003 | 0.1% | 0.12 | 0.12 | 0.70 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.16 |
| FighterSplit | 0.029 | 1.0% | 0.16 | 0.16 | 1.13 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.023 | 0.8% | 0.03 | 0.03 | 0.18 |
| 　PostDebris | 0.020 | 0.7% | 0.02 | 0.02 | 0.17 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepare | 0.753 | 25.5% | 3.30 | 3.30 | 5.82 |
| 　KernelPose | 0.005 | 0.2% | 0.03 | 0.03 | 0.05 |
| 　KernelBlow | 0.822 | 27.9% | 4.27 | 4.27 | 6.11 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　KernelPrepareMiss | 0.563 | 19.1% | 2.51 | 2.51 | 5.31 |
| 　KernelBlowMiss | 0.151 | 5.1% | 0.80 | 0.80 | 2.26 |
| 　CacheFilled | 0.006 | 0.2% | 0.31 | 0.31 | 1.02 |
| 　CacheDistance | 0.004 | 0.1% | 0.06 | 0.06 | 1.06 |
| 　CacheBeam | 0.004 | 0.1% | 0.15 | 0.15 | 0.90 |
| 　BlowOverlap | 0.034 | 1.1% | 0.41 | 0.41 | 0.99 |
| 　BlowGive | 0.002 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　BlowPatch | 0.114 | 3.9% | 1.00 | 1.00 | 1.86 |
| 　BlowStep | 0.018 | 0.6% | 0.19 | 0.19 | 0.55 |
| 　BlowFinish | 0.036 | 1.2% | 0.08 | 0.08 | 0.37 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.7 / 2.5 | 2.8 / 1.9 | 4% | 0.620 / 0.40 | 4% |
| 相手の体（最初の掃き） | 9.4 / 12.8 | 5.6 / 25.2 | 49% | 0.659 / 4.61 | 50% |
| 掃き直し（2 回目以降） | 1.3 / 2.9 | 2.0 / 12.0 | 23% | 0.131 / 0.88 | 10% |
| 武器どうし | 8.5 / 9.6 | 3.3 / 12.2 | 24% | 0.459 / 3.25 | 36% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 14 / 51、Candidates 11785 / 49804、ScanSamples 228 / 1107、ChunksTested 247 / 1027、BridgeCells 0 / 0、FilledRebuildCells 1909 / 100842、BeamRebuildCells 261 / 11250、DistanceRebuildCells 362 / 13416、ChunksCleared 375 / 1744、NearSweepsSelf 3 / 2、NearSweepsOther 6 / 25、NearSweepsRepass 2 / 12、NearSweepsClash 3 / 12、CallsSelf 3 / 2、CallsOther 9 / 13、CallsRepass 1 / 3、CallsClash 8 / 10、SweepSamples 229 / 1207、RunSamples 9 / 73

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 12.27 s: **13.8**（破片 0、GC0 0）: Weapons 12.0・SweepRun 7.8・RunCut 7.6・ContactOther 7.1・KernelBlow 4.4・KernelPrepare 3.2・WeaponClash 2.9・ContactClash 2.9・KernelPrepareMiss 2.5・Snap 1.6・SweepSetup 1.6・ContactRepass 1.0・BlowPatch 0.9・Control 0.8・Cut 0.8・CacheDistance 0.8・SnapSplit 0.7・KernelBlowMiss 0.6・Bepu 0.6・CacheFilled 0.6・SnapStiffness 0.6・BlowOverlap 0.5・CacheBeam 0.5・Perception 0.4・SnapFind 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 12.38 s: **12.8**（破片 0、GC0 0）: Weapons 11.2・SweepRun 9.1・RunCut 8.7・WeaponClash 6.3・ContactClash 6.3・KernelBlow 5.0・ContactOther 3.8・KernelPrepare 3.7・KernelPrepareMiss 2.6・BlowPatch 1.7・SweepSetup 1.2・CacheFilled 1.0・KernelBlowMiss 0.8・ContactRepass 0.8・Bepu 0.7・Snap 0.6・Control 0.5・BlowOverlap 0.4・DriveFighter 0.3・SnapStiffness 0.3・ApplyControl 0.3・RunMass 0.3・CacheBeam 0.3
- 種 1 の 12.40 s: **12.8**（破片 0、GC0 1）: Weapons 11.2・SweepRun 8.7・RunCut 8.5・WeaponClash 5.5・ContactClash 5.4・KernelBlow 5.2・ContactOther 3.8・KernelPrepare 3.2・KernelPrepareMiss 2.0・SweepSetup 1.6・BlowPatch 1.5・ContactRepass 1.2・CacheFilled 1.0・Bepu 0.7・Control 0.6・KernelBlowMiss 0.6・Snap 0.6・ContactSelf 0.5・BlowOverlap 0.4・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 2 の 1.83 s: **12.8**（破片 0、GC0 0）: Weapons 10.9・SweepRun 10.0・RunCut 9.5・ContactOther 7.1・KernelBlow 5.0・KernelPrepare 4.4・KernelPrepareMiss 4.0・WeaponClash 2.5・ContactClash 2.5・BlowPatch 1.3・KernelBlowMiss 1.1・ContactRepass 1.1・Bepu 0.8・BlowOverlap 0.7・FighterSplit 0.6・Control 0.5・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 12.23 s: **12.8**（破片 0、GC0 1）: Weapons 11.0・SweepRun 9.2・RunCut 8.8・KernelBlow 5.6・ContactOther 5.1・WeaponClash 4.3・ContactClash 4.2・KernelPrepare 3.2・KernelPrepareMiss 2.3・KernelBlowMiss 1.4・BlowPatch 1.3・SweepSetup 1.2・ContactRepass 1.2・Control 0.8・BlowOverlap 0.7・Bepu 0.7・CacheFilled 0.5・Perception 0.4・RunMass 0.4・ContactSelf 0.3・DriveFighter 0.3・ApplyControl 0.3・Snap 0.3
- 種 1 の 12.30 s: **12.5**（破片 0、GC0 0）: Weapons 10.9・SweepRun 9.9・RunCut 9.3・ContactOther 7.3・KernelBlow 6.1・KernelPrepare 3.2・WeaponClash 2.7・ContactClash 2.7・KernelPrepareMiss 2.2・BlowPatch 1.9・BlowOverlap 0.8・Bepu 0.6・Control 0.6・RunMass 0.6・ContactRepass 0.6・KernelBlowMiss 0.5・BlowStep 0.5・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 1.77 s: **12.2**（破片 0、GC0 0）: Weapons 10.7・SweepRun 9.2・RunCut 8.9・ContactOther 5.6・KernelBlow 5.3・WeaponClash 3.7・ContactClash 3.7・KernelPrepare 3.5・KernelPrepareMiss 2.8・KernelBlowMiss 1.5・BlowPatch 1.3・ContactRepass 0.9・Bepu 0.8・BlowOverlap 0.6・Control 0.6・Snap 0.5・DriveFighter 0.4・ApplyControl 0.4・CacheBeam 0.4・Cut 0.4
- 種 1 の 12.43 s: **11.6**（破片 0、GC0 0）: Weapons 9.2・SweepRun 7.3・RunCut 6.9・WeaponClash 4.3・ContactClash 4.2・KernelBlow 3.9・ContactOther 3.7・KernelPrepare 3.0・KernelPrepareMiss 1.9・SweepSetup 1.2・CacheFilled 0.9・ContactRepass 0.9・BlowPatch 0.7・Disconnect 0.7・Bepu 0.7・Control 0.6・KernelBlowMiss 0.5・Snap 0.5・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.3・RunMass 0.3・BlowOverlap 0.3
- 種 1 の 12.42 s: **11.2**（破片 0、GC0 0）: Weapons 9.6・SweepRun 8.1・RunCut 7.9・KernelBlow 4.8・WeaponClash 4.4・ContactClash 4.4・ContactOther 3.7・KernelPrepare 3.0・KernelPrepareMiss 1.9・BlowPatch 1.3・ContactRepass 0.8・SweepSetup 0.7・Bepu 0.7・KernelBlowMiss 0.6・Snap 0.5・Control 0.5・CacheFilled 0.5・ContactSelf 0.5・BlowOverlap 0.4・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 19.75 s: **11.1**（破片 0、GC0 0）: Weapons 9.5・SweepRun 8.6・RunCut 8.6・KernelPrepare 5.8・KernelPrepareMiss 5.3・ContactOther 4.9・KernelBlow 2.7・WeaponClash 2.4・ContactClash 2.4・KernelBlowMiss 1.4・ContactRepass 1.3・Bepu 0.9・Control 0.6・ContactSelf 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3・SweepSetup 0.3

