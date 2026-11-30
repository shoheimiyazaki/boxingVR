## perf katana（2026-11-30 22:21、GRANDEDESKTOP）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 9.2 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 / 計測なし: 94f0dd0354d674d4（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.73 | 2.94 | 9.50 | 12.98 | 16.46 | 0.0% | 370 / 0 |
| 飛んでいる破片の数（描画の粒） | 153 | 108 | 637 | 730 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.387 | 10.4% | 0.59 | 3.46 |
| 　Perception | 0.096 | 2.6% | 0.20 | 1.12 |
| 　BotRead | 0.009 | 0.2% | 0.03 | 0.08 |
| 　DriveFighter | 0.272 | 7.3% | 0.36 | 3.38 |
| 　ApplyControl | 0.257 | 6.9% | 0.35 | 0.64 |
| 　FighterStamina | 0.037 | 1.0% | 0.07 | 0.31 |
| 　FighterStanding | 0.196 | 5.3% | 0.24 | 0.38 |
| 　ControlTail | 0.008 | 0.2% | 0.01 | 0.24 |
| PreBepu | 0.013 | 0.4% | 0.02 | 0.28 |
| 　Remember | 0.006 | 0.2% | 0.01 | 0.02 |
| Bepu | 0.487 | 13.1% | 0.63 | 0.86 |
| CanvasImpacts | 0.006 | 0.2% | 0.01 | 0.03 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.03 |
| Weapons | 2.774 | 74.5% | 12.77 | 14.87 |
| 　MayTouch | 0.050 | 1.3% | 0.08 | 0.14 |
| 　SweepSetup | 1.253 | 33.6% | 4.02 | 8.40 |
| 　SetupRelative | 0.056 | 1.5% | 0.12 | 0.15 |
| 　SetupFar | 0.022 | 0.6% | 0.06 | 0.12 |
| 　SetupCandidates | 0.540 | 14.5% | 1.71 | 2.61 |
| 　SweepRun | 1.081 | 29.0% | 7.52 | 9.54 |
| 　RunScan | 0.306 | 8.2% | 1.21 | 3.07 |
| 　RunFront | 0.372 | 10.0% | 2.10 | 3.18 |
| 　RunOverlaps | 0.048 | 1.3% | 0.69 | 1.50 |
| 　RunPatch | 0.215 | 5.8% | 2.26 | 4.14 |
| 　RunHold | 0.003 | 0.1% | 0.06 | 0.21 |
| 　RunCrush | 0.025 | 0.7% | 0.05 | 0.54 |
| 　RunCut | 0.003 | 0.1% | 0.05 | 0.16 |
| 　RunSeparate | 0.041 | 1.1% | 0.24 | 1.24 |
| 　RunMass | 0.028 | 0.8% | 0.40 | 0.81 |
| 　Snap | 0.166 | 4.5% | 0.69 | 1.98 |
| 　SnapStiffness | 0.013 | 0.3% | 0.07 | 1.89 |
| 　SnapFind | 0.152 | 4.1% | 0.62 | 0.98 |
| 　Bend | 0.005 | 0.1% | 0.04 | 0.23 |
| 　Cut | 0.013 | 0.4% | 0.15 | 0.55 |
| 　Debris | 0.002 | 0.1% | 0.04 | 0.29 |
| 　WeaponClash | 0.486 | 13.0% | 2.91 | 8.92 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.10 |
| 　ClashPush | 0.059 | 1.6% | 0.00 | 0.28 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.22 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.82 |
| FighterSplit | 0.034 | 0.9% | 0.36 | 1.35 |
| After | 0.003 | 0.1% | 0.01 | 0.03 |
| PostStep | 0.012 | 0.3% | 0.03 | 0.08 |
| 　PostDebris | 0.011 | 0.3% | 0.03 | 0.08 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| （枠の外） | 0.004 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 31 / 89、Candidates 21196 / 72930、ScanSamples 259 / 991、ChunksTested 858 / 4530、BridgeCells 0 / 0、FilledRebuildCells 211 / 2376、BeamRebuildCells 171 / 619、DistanceRebuildCells 140 / 468、ChunksCleared 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.82 s: **16.5**（破片 0、GC0 1）: Weapons 14.9・SweepRun 9.4・WeaponClash 8.9・SweepSetup 4.5・RunPatch 3.5・RunScan 3.1・SetupCandidates 1.9・RunFront 1.2・RunOverlaps 1.0・Bepu 0.8・Snap 0.7・Control 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 12.00 s: **16.3**（破片 0、GC0 1）: Weapons 14.9・SweepRun 9.4・WeaponClash 4.6・SweepSetup 4.4・RunPatch 4.1・RunScan 1.9・SetupCandidates 1.8・RunFront 1.6・Bepu 0.8・Snap 0.7・RunOverlaps 0.6・SnapFind 0.6・RunSeparate 0.6・Control 0.4・DriveFighter 0.3
- 種 1 の 6.02 s: **16.2**（破片 0、GC0 1）: Weapons 13.6・SweepRun 9.5・RunPatch 3.3・SweepSetup 2.5・RunFront 2.3・FighterSplit 1.4・RunOverlaps 1.3・SetupCandidates 1.1・Snap 0.9・RunScan 0.9・SnapFind 0.8・RunMass 0.8・Bepu 0.6・Control 0.6・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.58 s: **15.1**（破片 0、GC0 1）: Weapons 12.9・SweepRun 8.1・SweepSetup 3.7・RunPatch 2.2・SetupCandidates 1.8・RunFront 1.6・RunScan 1.5・RunOverlaps 1.3・Control 1.2・Bepu 0.7・DriveFighter 0.7・ApplyControl 0.6・Snap 0.5・Perception 0.5・RunMass 0.5・SnapFind 0.5・FighterStamina 0.3
- 種 1 の 5.22 s: **15.1**（破片 0、GC0 0）: Weapons 13.5・SweepRun 8.5・SweepSetup 4.1・WeaponClash 3.1・RunPatch 3.1・RunFront 2.1・SetupCandidates 1.8・RunScan 1.1・RunOverlaps 0.8・RunMass 0.7・Control 0.7・Bepu 0.7・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.25 s: **15.1**（破片 0、GC0 1）: Weapons 13.4・SweepRun 8.0・SweepSetup 4.5・WeaponClash 2.9・RunPatch 2.4・SetupCandidates 2.1・RunFront 2.0・RunScan 1.3・Bepu 0.7・RunMass 0.7・RunOverlaps 0.5・Snap 0.5・Control 0.5・SnapFind 0.5・FighterSplit 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 1.80 s: **14.9**（破片 0、GC0 0）: Weapons 13.6・SweepRun 8.7・WeaponClash 7.7・SweepSetup 4.0・RunPatch 3.5・RunScan 2.6・SetupCandidates 1.7・RunOverlaps 1.3・RunFront 0.8・Bepu 0.7・Control 0.5・Snap 0.5・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.08 s: **14.9**（破片 0、GC0 0）: Weapons 13.5・SweepRun 6.2・SweepSetup 5.7・WeaponClash 4.4・RunFront 3.2・SetupCandidates 2.3・RunScan 1.3・Snap 1.1・SnapFind 1.0・RunPatch 1.0・Control 0.6・Bepu 0.6・RunSeparate 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 5.65 s: **14.8**（破片 0、GC0 0）: Weapons 12.8・SweepRun 8.0・SweepSetup 3.4・RunPatch 2.2・RunFront 1.7・SetupCandidates 1.6・RunOverlaps 1.3・RunScan 1.0・FighterSplit 0.8・RunMass 0.7・Control 0.6・Cut 0.5・Bepu 0.5・Snap 0.5・SnapFind 0.4
- 種 1 の 5.15 s: **14.7**（破片 0、GC0 1）: Weapons 13.3・SweepRun 6.7・SweepSetup 5.5・WeaponClash 3.8・RunFront 3.0・SetupCandidates 2.2・RunPatch 1.4・RunScan 1.2・Snap 0.7・Bepu 0.6・SnapFind 0.6・Control 0.5・RunSeparate 0.5・DriveFighter 0.3

