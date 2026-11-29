## perf katana（2026-11-29 11:19、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.6 s。物理 109・判断 78。
チェックサム（計測あり）: cd33631f2d7ca311 / 計測なし: cd33631f2d7ca311（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 7.35 | 5.56 | 16.88 | 22.06 | 27.46 | 5.3% | 35 / 1 |
| 描画の詰め（CPU） | 1.76 | 1.48 | 3.69 | 5.42 | 105.52 | | |
| 　うちボクセル（FillVoxels） | 1.63 | 1.36 | 3.59 | 5.38 | 81.17 | | |
| 飛んでいる破片の数（描画の粒） | 481 | 461 | 992 | 1161 | 1181 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.637 | 8.7% | 0.93 | 5.59 |
| 　Perception | 0.173 | 2.4% | 0.44 | 1.31 |
| 　BotRead | 0.022 | 0.3% | 0.03 | 0.12 |
| 　DriveFighter | 0.428 | 5.8% | 0.44 | 5.45 |
| 　ApplyControl | 0.416 | 5.7% | 0.43 | 0.97 |
| 　FighterStamina | 0.062 | 0.8% | 0.06 | 0.59 |
| 　FighterStanding | 0.315 | 4.3% | 0.33 | 0.44 |
| 　ControlTail | 0.012 | 0.2% | 0.01 | 0.08 |
| PreBepu | 0.020 | 0.3% | 0.02 | 0.08 |
| 　Remember | 0.009 | 0.1% | 0.01 | 0.06 |
| Bepu | 0.790 | 10.7% | 0.93 | 1.31 |
| CanvasImpacts | 0.010 | 0.1% | 0.01 | 0.03 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.02 |
| Weapons | 5.682 | 77.3% | 21.08 | 25.33 |
| 　MayTouch | 0.084 | 1.1% | 0.10 | 0.17 |
| 　SweepSetup | 2.674 | 36.4% | 7.57 | 10.82 |
| 　SetupRelative | 0.107 | 1.5% | 0.17 | 0.27 |
| 　SetupFar | 0.083 | 1.1% | 0.19 | 0.26 |
| 　SetupCandidates | 1.287 | 17.5% | 3.77 | 6.53 |
| 　SweepRun | 2.452 | 33.4% | 12.30 | 18.08 |
| 　RunScan | 0.627 | 8.5% | 2.01 | 3.56 |
| 　RunFront | 0.860 | 11.7% | 3.26 | 4.40 |
| 　RunOverlaps | 0.135 | 1.8% | 1.44 | 2.54 |
| 　RunPatch | 0.471 | 6.4% | 3.38 | 6.25 |
| 　RunHold | 0.010 | 0.1% | 0.12 | 0.38 |
| 　RunCrush | 0.043 | 0.6% | 0.04 | 2.41 |
| 　RunCut | 0.008 | 0.1% | 0.10 | 0.27 |
| 　RunSeparate | 0.106 | 1.4% | 0.41 | 1.18 |
| 　RunMass | 0.090 | 1.2% | 0.87 | 1.97 |
| 　Snap | 0.246 | 3.3% | 0.60 | 4.72 |
| 　SnapStiffness | 0.025 | 0.3% | 0.06 | 3.32 |
| 　SnapFind | 0.217 | 3.0% | 0.53 | 0.88 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 1.20 |
| 　Bend | 0.010 | 0.1% | 0.04 | 0.31 |
| 　Cut | 0.047 | 0.6% | 0.24 | 0.52 |
| 　Debris | 0.004 | 0.1% | 0.04 | 0.64 |
| 　WeaponClash | 1.202 | 16.4% | 3.56 | 16.04 |
| 　ClashAfter | 0.005 | 0.1% | 0.01 | 0.75 |
| 　ClashPush | 0.005 | 0.1% | 0.01 | 0.05 |
| Disconnect | 0.004 | 0.1% | 0.03 | 0.46 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.03 |
| FighterSplit | 0.082 | 1.1% | 0.39 | 1.58 |
| After | 0.004 | 0.1% | 0.00 | 0.05 |
| PostStep | 0.107 | 1.5% | 0.18 | 0.32 |
| 　PostDebris | 0.106 | 1.4% | 0.17 | 0.32 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RenderParts | 0.267 | 3.6% | 0.40 | 12.55 |
| 　RenderBridges | 1.326 | 18.1% | 1.53 | 60.97 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 48 / 131、Candidates 33654 / 100445、ScanSamples 439 / 1550、ChunksTested 781 / 3519、BridgeCells 0 / 0、FilledRebuildCells 2879 / 26958、BeamRebuildCells 342 / 564、DistanceRebuildCells 326 / 1095、ChunksCleared 700 / 2727

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 13.78 s: **27.5**（破片 0、GC0 0）: Weapons 25.3・WeaponClash 13.2・SweepRun 13.1・SweepSetup 10.8・SetupCandidates 6.5・RunFront 4.1・RunPatch 3.6・RunScan 2.5・RenderBridges 1.5・RunOverlaps 1.0・Snap 1.0・Bepu 0.8・SnapFind 0.8・Control 0.7・RunSeparate 0.7・RunMass 0.5・Disconnect 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 6.67 s: **27.3**（破片 0、GC0 0）: Weapons 24.9・SweepRun 18.1・RunPatch 5.4・SweepSetup 5.2・RunFront 4.3・WeaponClash 2.5・RunOverlaps 2.5・SetupCandidates 2.4・RenderBridges 1.8・RunMass 1.7・RunScan 1.7・RenderParts 0.8・Bepu 0.8・Snap 0.8・FighterSplit 0.7・SnapFind 0.7・Control 0.7・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4・RunHold 0.4・FighterStanding 0.3
- 種 1 の 9.23 s: **24.7**（破片 0、GC0 0）: Weapons 22.2・SweepRun 11.7・SweepSetup 9.2・SetupCandidates 4.6・RunPatch 2.9・WeaponClash 2.8・RunFront 2.8・RunScan 2.2・RunOverlaps 1.7・Control 1.2・RenderBridges 1.1・Bepu 1.0・Perception 0.7・RunSeparate 0.7・Snap 0.6・RunMass 0.6・SnapFind 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3・Cut 0.3
- 種 1 の 6.68 s: **24.6**（破片 0、GC0 0）: Weapons 22.1・SweepRun 16.6・RunPatch 6.2・SweepSetup 4.2・RunFront 3.4・RunOverlaps 2.5・SetupCandidates 2.0・RenderBridges 1.8・RunMass 1.7・RunScan 1.1・FighterSplit 0.8・Bepu 0.7・Control 0.7・Snap 0.6・WeaponClash 0.5・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・RenderParts 0.3・FighterStanding 0.3
- 種 1 の 9.13 s: **24.3**（破片 0、GC0 0）: Weapons 21.4・SweepRun 12.1・SweepSetup 8.0・RunPatch 3.6・SetupCandidates 3.3・RunFront 3.2・WeaponClash 3.2・RenderBridges 1.5・RunOverlaps 1.5・RunMass 1.3・RunScan 1.2・Bepu 1.0・Control 0.9・FighterSplit 0.7・RunSeparate 0.7・Snap 0.6・SnapFind 0.5・Perception 0.5・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 6.70 s: **23.9**（破片 0、GC0 0）: Weapons 21.4・SweepRun 16.2・RunPatch 5.7・RunFront 4.1・SweepSetup 3.9・RunOverlaps 2.5・RunMass 2.0・SetupCandidates 1.9・RenderBridges 1.7・RunScan 0.9・FighterSplit 0.7・Bepu 0.7・Control 0.7・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・RenderParts 0.4・Cut 0.4・WeaponClash 0.3・FighterStanding 0.3
- 種 1 の 12.57 s: **23.6**（破片 0、GC0 0）: Weapons 20.8・SweepRun 11.3・SweepSetup 8.3・WeaponClash 5.1・SetupCandidates 4.1・RunFront 3.6・RunPatch 2.6・RenderBridges 2.0・RunScan 2.0・RunOverlaps 1.3・Bepu 1.1・FighterSplit 0.9・Snap 0.7・RunMass 0.7・SnapFind 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 9.27 s: **23.6**（破片 0、GC0 0）: Weapons 21.3・SweepSetup 10.8・SweepRun 9.5・SetupCandidates 5.7・RunScan 3.6・WeaponClash 3.4・RunFront 2.3・RenderBridges 1.6・RunPatch 1.4・Bepu 0.9・Control 0.9・RunSeparate 0.7・RunOverlaps 0.7・RenderParts 0.6・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・Perception 0.4・ApplyControl 0.4・FighterStanding 0.3・RunMass 0.3
- 種 1 の 9.15 s: **23.4**（破片 0、GC0 0）: Weapons 21.3・SweepRun 12.0・SweepSetup 8.2・SetupCandidates 3.9・RunPatch 3.4・WeaponClash 3.2・RunFront 2.7・RunScan 2.5・RunOverlaps 1.4・Bepu 1.0・Control 0.9・RenderBridges 0.9・RunSeparate 0.7・RunMass 0.7・RenderParts 0.5・Snap 0.5・Perception 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・FighterStanding 0.3
- 種 1 の 16.38 s: **23.2**（破片 0、GC0 0）: Weapons 20.7・SweepRun 12.3・SweepSetup 6.9・WeaponClash 5.2・RunFront 4.1・RunPatch 3.4・SetupCandidates 3.3・RenderBridges 1.8・RunScan 1.8・RunOverlaps 1.3・Control 1.0・Bepu 0.9・Snap 0.8・SnapFind 0.7・RunMass 0.7・Perception 0.6・RenderParts 0.6・DriveFighter 0.4・ApplyControl 0.4・RunSeparate 0.4・FighterSplit 0.4・Cut 0.3・FighterStanding 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **105.5**（ボクセル 81.2）
- 種 1 の 2.30 s（138 フレーム目）: **13.3**（ボクセル 13.2）
- 種 1 の 2.32 s（139 フレーム目）: **10.0**（ボクセル 9.9）
- 種 1 の 0.02 s（1 フレーム目）: **9.4**（ボクセル 8.4）
- 種 1 の 0.15 s（9 フレーム目）: **6.6**（ボクセル 6.6）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **13.3**、p99 5.3

## perf vfc2（2026-11-29 11:19、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 17.2 s。物理 109・判断 78。
チェックサム（計測あり）: 9ff733ab290b75d9 / 計測なし: 9ff733ab290b75d9（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 7.92 | 6.13 | 19.57 | 33.46 | 71.26 | 8.4% | 26 / 1 |
| 描画の詰め（CPU） | 1.43 | 1.16 | 2.85 | 4.87 | 107.50 | | |
| 　うちボクセル（FillVoxels） | 1.30 | 1.06 | 2.55 | 4.57 | 82.46 | | |
| 飛んでいる破片の数（描画の粒） | 272 | 233 | 697 | 788 | 916 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.649 | 8.2% | 0.76 | 1.35 |
| 　Perception | 0.154 | 1.9% | 0.26 | 0.87 |
| 　BotRead | 0.045 | 0.6% | 0.02 | 0.67 |
| 　DriveFighter | 0.437 | 5.5% | 0.47 | 0.58 |
| 　ApplyControl | 0.427 | 5.4% | 0.46 | 0.56 |
| 　FighterStamina | 0.065 | 0.8% | 0.07 | 0.14 |
| 　FighterStanding | 0.293 | 3.7% | 0.22 | 0.41 |
| 　FighterDown | 0.026 | 0.3% | 0.12 | 0.25 |
| 　ControlTail | 0.011 | 0.1% | 0.01 | 0.03 |
| PreBepu | 0.022 | 0.3% | 0.02 | 0.55 |
| 　Remember | 0.011 | 0.1% | 0.01 | 0.06 |
| Bepu | 1.041 | 13.1% | 1.25 | 1.91 |
| CanvasImpacts | 0.011 | 0.1% | 0.02 | 0.53 |
| FistHits | 0.003 | 0.0% | 0.00 | 0.02 |
| Weapons | 6.022 | 76.0% | 41.34 | 68.50 |
| 　MayTouch | 0.054 | 0.7% | 0.06 | 0.12 |
| 　SweepSetup | 2.290 | 28.9% | 5.30 | 8.80 |
| 　SetupRelative | 0.062 | 0.8% | 0.12 | 0.26 |
| 　SetupFar | 0.047 | 0.6% | 0.09 | 0.16 |
| 　SetupCandidates | 1.092 | 13.8% | 2.46 | 4.41 |
| 　SweepRun | 3.367 | 42.5% | 35.06 | 65.18 |
| 　RunScan | 0.576 | 7.3% | 1.88 | 7.93 |
| 　RunFront | 0.971 | 12.3% | 4.08 | 7.70 |
| 　RunOverlaps | 0.433 | 5.5% | 10.07 | 21.27 |
| 　RunPatch | 0.961 | 12.1% | 14.12 | 28.27 |
| 　RunHold | 0.024 | 0.3% | 0.66 | 1.51 |
| 　RunCrush | 0.050 | 0.6% | 0.05 | 2.16 |
| 　RunCut | 0.018 | 0.2% | 0.45 | 0.98 |
| 　RunSeparate | 0.111 | 1.4% | 0.35 | 1.46 |
| 　RunMass | 0.070 | 0.9% | 0.55 | 1.49 |
| 　Snap | 0.171 | 2.2% | 0.57 | 1.60 |
| 　SnapStiffness | 0.015 | 0.2% | 0.05 | 1.37 |
| 　SnapFind | 0.155 | 2.0% | 0.52 | 0.84 |
| 　Bend | 0.012 | 0.1% | 0.08 | 0.67 |
| 　Cut | 0.028 | 0.3% | 0.13 | 0.50 |
| 　Debris | 0.003 | 0.0% | 0.03 | 0.07 |
| 　WeaponClash | 0.058 | 0.7% | 0.06 | 6.07 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.04 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.05 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.20 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.05 |
| FighterSplit | 0.090 | 1.1% | 0.80 | 1.49 |
| After | 0.004 | 0.1% | 0.01 | 0.06 |
| PostStep | 0.070 | 0.9% | 0.17 | 0.25 |
| 　PostDebris | 0.069 | 0.9% | 0.17 | 0.25 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderParts | 0.215 | 2.7% | 0.31 | 13.16 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.076 | 13.6% | 1.52 | 61.69 |
| （枠の外） | 0.006 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 27 / 66、Candidates 32088 / 78964、ScanSamples 196 / 735、ChunksTested 1230 / 15977、BridgeCells 0 / 0、FilledRebuildCells 253 / 0、BeamRebuildCells 134 / 457、DistanceRebuildCells 183 / 349、ChunksCleared 1196 / 5169

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.72 s: **71.3**（破片 0、GC0 0）: Weapons 68.5・SweepRun 65.2・RunPatch 28.3・RunOverlaps 21.3・RunFront 3.3・SweepSetup 2.5・RunHold 1.5・RenderBridges 1.4・RunScan 1.3・RunMass 1.3・FighterSplit 1.1・RunCut 1.0・Bepu 0.9・SetupCandidates 0.9・Control 0.6・Snap 0.6・RenderParts 0.5・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 29.78 s: **55.4**（破片 1、GC0 0）: Weapons 52.4・SweepRun 47.1・RunPatch 21.4・RunOverlaps 16.0・SweepSetup 4.3・RunFront 4.2・SetupCandidates 1.8・RenderBridges 1.5・Bepu 1.4・RunScan 0.9・Control 0.8・RunHold 0.7・Snap 0.5・FighterSplit 0.5・SnapFind 0.5・DriveFighter 0.5・ApplyControl 0.5・RunCut 0.4・RunMass 0.4
- 種 1 の 29.85 s: **52.1**（破片 1、GC0 0）: Weapons 49.0・SweepRun 39.4・RunPatch 18.3・RunOverlaps 9.6・SweepSetup 8.5・RunFront 5.0・SetupCandidates 4.3・RunScan 2.4・Bepu 1.5・RenderBridges 1.3・Control 0.8・Snap 0.6・FighterSplit 0.6・SnapFind 0.6・RenderParts 0.6・RunMass 0.5・RunSeparate 0.5・DriveFighter 0.5・RunHold 0.5・ApplyControl 0.5・RunCut 0.4
- 種 1 の 29.87 s: **51.0**（破片 1、GC0 0）: Weapons 47.5・SweepRun 37.4・RunPatch 14.5・SweepSetup 8.6・RunOverlaps 8.0・RunFront 6.4・SetupCandidates 4.4・RenderBridges 2.0・RunScan 1.8・Bepu 1.5・RunHold 1.0・RunSeparate 0.9・Snap 0.9・Control 0.9・FighterSplit 0.9・SnapFind 0.8・RunMass 0.7・RunCut 0.7・DriveFighter 0.5・ApplyControl 0.5・Perception 0.4
- 種 1 の 29.88 s: **50.9**（破片 1、GC0 0）: Weapons 47.5・SweepRun 36.8・RunPatch 14.6・SweepSetup 8.8・RunFront 7.7・RunOverlaps 7.2・SetupCandidates 4.4・RenderBridges 2.2・RunScan 2.0・Bepu 1.5・Snap 0.9・FighterSplit 0.9・SnapFind 0.8・Control 0.8・RunSeparate 0.7・RunMass 0.7・RunHold 0.6・DriveFighter 0.5・ApplyControl 0.5・RunCut 0.4・Cut 0.4・Bend 0.3・Perception 0.3
- 種 1 の 8.70 s: **47.0**（破片 0、GC0 0）: Weapons 44.7・SweepRun 42.0・RunOverlaps 15.2・RunPatch 14.6・SweepSetup 2.3・RunFront 2.0・RunScan 1.9・RunHold 1.4・RenderBridges 1.3・SetupCandidates 0.9・RunCut 0.9・Bepu 0.8・FighterSplit 0.7・Control 0.6・RunMass 0.6・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 8.68 s: **45.4**（破片 0、GC0 0）: Weapons 43.1・SweepRun 41.1・RunPatch 21.5・RunOverlaps 11.3・RunFront 2.4・RenderBridges 1.4・SweepSetup 1.4・Bepu 0.8・RunHold 0.8・FighterSplit 0.7・Control 0.6・RunMass 0.6・RunScan 0.5・RunCut 0.5・DriveFighter 0.4・SetupCandidates 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.4・FighterStanding 0.3
- 種 1 の 28.50 s: **44.7**（破片 1、GC0 0）: Weapons 41.2・SweepRun 33.8・RunPatch 15.1・RunOverlaps 8.1・SweepSetup 6.2・RunFront 3.2・SetupCandidates 3.0・RenderBridges 1.9・RunScan 1.2・Bepu 1.2・FighterSplit 1.2・Control 0.9・RunHold 0.9・Snap 0.8・RunMass 0.7・SnapFind 0.7・RunCut 0.6・RenderParts 0.5・DriveFighter 0.5・ApplyControl 0.5・Perception 0.4・RunSeparate 0.4
- 種 1 の 29.72 s: **44.5**（破片 1、GC0 0）: Weapons 40.7・SweepRun 34.5・RunPatch 13.8・RunOverlaps 10.2・SweepSetup 5.5・RunFront 4.4・SetupCandidates 2.7・FighterSplit 1.5・RenderBridges 1.5・Bepu 1.3・RunScan 1.3・RunHold 0.8・Control 0.8・RenderParts 0.5・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.5・RunCut 0.4・Snap 0.3・SnapFind 0.3
- 種 1 の 15.07 s: **44.2**（破片 1、GC0 0）: Weapons 41.7・SweepRun 38.3・RunPatch 16.3・RunOverlaps 12.8・RunScan 3.3・SweepSetup 2.8・RunFront 2.1・RenderBridges 1.7・SetupCandidates 1.2・Bepu 0.9・FighterSplit 0.8・Control 0.6・RunMass 0.6・RunHold 0.5・DriveFighter 0.4・ApplyControl 0.4・RunCut 0.4・FighterStanding 0.3・Snap 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **107.5**（ボクセル 82.5）
- 種 1 の 2.68 s（161 フレーム目）: **11.9**（ボクセル 11.6）
- 種 1 の 2.70 s（162 フレーム目）: **9.4**（ボクセル 9.1）
- 種 1 の 1.60 s（96 フレーム目）: **7.9**（ボクセル 7.0）
- 種 1 の 0.02 s（1 フレーム目）: **6.9**（ボクセル 6.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **11.9**、p99 4.9

## perf royale（2026-11-29 11:21、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 44.4 s。物理 109・判断 78。
チェックサム（計測あり）: 5779b466e17c811 / 計測なし: 5779b466e17c811（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 19.75 | 19.45 | 35.73 | 44.21 | 68.45 | 58.1% | 65 / 0 |
| 描画の詰め（CPU） | 4.54 | 4.35 | 6.20 | 8.23 | 155.49 | | |
| 　うちボクセル（FillVoxels） | 4.27 | 4.09 | 5.87 | 8.05 | 128.65 | | |
| 飛んでいる破片の数（描画の粒） | 697 | 643 | 1465 | 1867 | 1899 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 1.936 | 9.8% | 2.07 | 3.82 |
| 　Perception | 0.296 | 1.5% | 0.31 | 1.55 |
| 　BotRead | 0.286 | 1.5% | 0.30 | 2.04 |
| 　BotPerceive | 0.088 | 0.4% | 0.09 | 1.86 |
| 　BotRead2 | 0.026 | 0.1% | 0.03 | 0.06 |
| 　BotChoose | 0.009 | 0.0% | 0.01 | 0.06 |
| 　BotExecute | 0.012 | 0.1% | 0.01 | 0.06 |
| 　DriveFighter | 1.229 | 6.2% | 1.24 | 2.88 |
| 　ApplyControl | 1.191 | 6.0% | 1.20 | 2.04 |
| 　FighterStamina | 0.184 | 0.9% | 0.19 | 1.02 |
| 　FighterStanding | 0.881 | 4.5% | 0.89 | 1.01 |
| 　ControlTail | 0.060 | 0.3% | 0.12 | 0.31 |
| PreBepu | 0.059 | 0.3% | 0.06 | 0.11 |
| 　Remember | 0.032 | 0.2% | 0.03 | 0.07 |
| Bepu | 2.077 | 10.5% | 2.19 | 3.11 |
| CanvasImpacts | 0.026 | 0.1% | 0.03 | 0.07 |
| FistHits | 0.010 | 0.1% | 0.01 | 0.07 |
| Weapons | 15.112 | 76.5% | 45.51 | 63.60 |
| 　MayTouch | 0.840 | 4.3% | 0.92 | 1.15 |
| 　SweepSetup | 6.402 | 32.4% | 12.11 | 24.77 |
| 　SetupRelative | 0.178 | 0.9% | 0.23 | 0.39 |
| 　SetupFar | 0.168 | 0.8% | 0.24 | 0.39 |
| 　SetupCandidates | 3.146 | 15.9% | 6.12 | 13.56 |
| 　SweepRun | 4.838 | 24.5% | 27.91 | 57.46 |
| 　RunScan | 1.264 | 6.4% | 2.45 | 7.17 |
| 　RunFront | 1.573 | 8.0% | 4.93 | 8.49 |
| 　RunOverlaps | 0.369 | 1.9% | 5.93 | 19.67 |
| 　RunPatch | 1.022 | 5.2% | 10.43 | 23.78 |
| 　RunHold | 0.022 | 0.1% | 0.42 | 1.28 |
| 　RunCrush | 0.073 | 0.4% | 0.15 | 2.74 |
| 　RunCut | 0.017 | 0.1% | 0.29 | 0.80 |
| 　RunSeparate | 0.205 | 1.0% | 0.52 | 1.88 |
| 　RunMass | 0.104 | 0.5% | 0.68 | 1.69 |
| 　Snap | 0.265 | 1.3% | 0.68 | 3.46 |
| 　SnapStiffness | 0.031 | 0.2% | 0.06 | 3.31 |
| 　SnapFind | 0.229 | 1.2% | 0.61 | 0.99 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.45 |
| 　Bend | 0.029 | 0.1% | 0.06 | 1.19 |
| 　Cut | 0.170 | 0.9% | 1.22 | 16.92 |
| 　Debris | 0.006 | 0.0% | 0.03 | 0.10 |
| 　WeaponClash | 3.446 | 17.4% | 4.84 | 16.45 |
| 　ClashAfter | 0.006 | 0.0% | 0.01 | 0.26 |
| 　ClashPush | 1.456 | 7.4% | 1.55 | 3.70 |
| Disconnect | 0.005 | 0.0% | 0.00 | 0.52 |
| Kicks | 0.177 | 0.9% | 0.40 | 3.44 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.02 |
| FighterSplit | 0.122 | 0.6% | 0.88 | 6.73 |
| After | 0.011 | 0.1% | 0.01 | 0.03 |
| PostStep | 0.204 | 1.0% | 0.20 | 0.53 |
| 　PostDebris | 0.198 | 1.0% | 0.20 | 0.51 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.02 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.02 |
| 　PostRound | 0.002 | 0.0% | 0.00 | 0.02 |
| 　RenderParts | 0.791 | 4.0% | 1.02 | 16.12 |
| 　RenderFragments | 0.002 | 0.0% | 0.00 | 0.02 |
| 　RenderBridges | 3.430 | 17.4% | 3.94 | 101.67 |
| （枠の外） | 0.006 | 0.0% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 90 / 151、Candidates 81894 / 156373、ScanSamples 609 / 993、ChunksTested 1690 / 10193、BridgeCells 0 / 0、FilledRebuildCells 1142 / 288、BeamRebuildCells 384 / 38、DistanceRebuildCells 478 / 1097、ChunksCleared 1825 / 4514

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 10.93 s: **68.4**（破片 2、GC0 0）: Weapons 63.6・SweepRun 57.5・RunPatch 23.8・RunOverlaps 19.7・SweepSetup 3.7・RenderBridges 3.7・RunFront 2.5・RunScan 2.1・Bepu 1.9・Control 1.8・SetupCandidates 1.7・RunHold 1.3・DriveFighter 1.2・ApplyControl 1.2・FighterSplit 1.0・FighterStanding 0.9・RunMass 0.8・RunCut 0.8・MayTouch 0.7・RenderParts 0.7・Snap 0.5・SnapFind 0.4・WeaponClash 0.4
- 種 1 の 5.77 s: **66.3**（破片 1、GC0 1）: Weapons 60.7・SweepRun 44.2・RunPatch 16.0・SweepSetup 11.7・RunOverlaps 9.8・RunFront 7.4・WeaponClash 5.3・SetupCandidates 4.7・RenderBridges 3.6・RunScan 2.5・Control 2.1・Bepu 2.0・DriveFighter 1.3・RunHold 1.3・ApplyControl 1.3・ClashPush 1.2・RunMass 1.0・MayTouch 1.0・Snap 1.0・FighterStanding 0.9・SnapFind 0.9・RunCut 0.8・FighterSplit 0.7・RenderParts 0.6・RunSeparate 0.6・Kicks 0.4・Cut 0.3・BotRead 0.3
- 種 1 の 10.95 s: **61.9**（破片 2、GC0 0）: Weapons 56.2・SweepRun 50.2・RunPatch 21.7・RunOverlaps 15.9・RenderBridges 4.0・SweepSetup 3.3・RunFront 3.1・Bepu 1.9・Control 1.8・FighterSplit 1.7・SetupCandidates 1.5・RunMass 1.5・RunScan 1.2・DriveFighter 1.2・ApplyControl 1.2・RunHold 0.9・FighterStanding 0.9・RenderParts 0.8・MayTouch 0.8・RunCut 0.7・Snap 0.6・SnapFind 0.5・WeaponClash 0.4・Perception 0.3
- 種 1 の 18.83 s: **56.2**（破片 2、GC0 1）: Weapons 51.3・SweepRun 34.1・RunPatch 13.3・SweepSetup 11.8・RunFront 7.4・RunOverlaps 7.1・SetupCandidates 5.6・RenderBridges 4.0・WeaponClash 3.6・RunScan 2.8・Bepu 2.1・Control 2.0・ClashPush 1.9・DriveFighter 1.3・ApplyControl 1.2・RunMass 1.2・RenderParts 1.0・FighterStanding 0.9・Snap 0.9・MayTouch 0.9・SnapFind 0.8・RunSeparate 0.4・FighterSplit 0.4・Perception 0.4・Cut 0.3
- 種 1 の 10.92 s: **54.0**（破片 2、GC0 0）: Weapons 49.4・SweepRun 43.8・RunPatch 17.6・RunOverlaps 14.8・RenderBridges 3.7・SweepSetup 3.3・RunFront 2.3・Bepu 1.8・Control 1.8・SetupCandidates 1.6・RunScan 1.3・RunHold 1.3・DriveFighter 1.2・ApplyControl 1.2・FighterStanding 0.9・RunCut 0.8・FighterSplit 0.8・RenderParts 0.7・MayTouch 0.7・RunMass 0.6・Snap 0.3
- 種 1 の 5.83 s: **52.6**（破片 1、GC0 0）: Weapons 47.0・SweepRun 30.5・RunPatch 13.4・SweepSetup 11.0・RunFront 8.5・WeaponClash 6.3・SetupCandidates 5.3・RenderBridges 4.4・RunOverlaps 3.9・Control 2.4・RunScan 2.2・Bepu 2.0・ClashPush 1.4・RenderParts 1.4・DriveFighter 1.3・ApplyControl 1.3・Snap 1.0・MayTouch 1.0・FighterStanding 0.9・SnapFind 0.9・FighterSplit 0.7・RunSeparate 0.7・RunMass 0.5・Cut 0.4・Kicks 0.3
- 種 1 の 5.75 s: **52.0**（破片 1、GC0 0）: Weapons 45.6・SweepRun 31.4・RunPatch 13.8・SweepSetup 10.3・RunFront 5.6・RunOverlaps 5.4・SetupCandidates 4.9・RenderBridges 4.0・WeaponClash 4.0・Control 2.4・RunScan 2.3・Bepu 2.0・DriveFighter 1.3・ApplyControl 1.2・ClashPush 1.1・MayTouch 0.9・FighterStanding 0.9・Kicks 0.9・FighterSplit 0.8・Snap 0.8・RunSeparate 0.7・SnapFind 0.7・BotRead 0.6・RunMass 0.6・RunHold 0.5・RenderParts 0.4・RunCut 0.3
- 種 1 の 29.38 s: **49.2**（破片 4、GC0 0）: Weapons 42.4・Cut 16.9・SweepSetup 14.5・SweepRun 8.1・SetupCandidates 7.0・RenderBridges 3.5・RunFront 3.1・Bepu 2.4・WeaponClash 2.4・RunScan 2.4・Control 2.1・RunPatch 2.0・Kicks 1.9・ClashPush 1.5・RenderParts 1.5・DriveFighter 1.2・ApplyControl 1.2・MayTouch 1.0・FighterStanding 0.9・Snap 0.4・PostStep 0.3・SnapFind 0.3・PostDebris 0.3・Perception 0.3
- 種 1 の 18.82 s: **49.2**（破片 2、GC0 0）: Weapons 44.4・SweepRun 28.1・SweepSetup 11.2・RunPatch 10.5・RunOverlaps 6.5・SetupCandidates 5.9・RunFront 4.8・RenderBridges 3.4・RunScan 2.8・WeaponClash 2.6・Bepu 2.2・ClashPush 1.9・Control 1.9・DriveFighter 1.2・RenderParts 1.2・ApplyControl 1.2・RunMass 1.0・MayTouch 0.9・FighterStanding 0.8・RunSeparate 0.6・Snap 0.6・SnapFind 0.6・FighterSplit 0.4・Perception 0.3・Cut 0.3
- 種 1 の 5.78 s: **48.5**（破片 1、GC0 0）: Weapons 43.6・SweepRun 28.3・SweepSetup 10.2・RunPatch 8.1・RunFront 7.7・SetupCandidates 4.6・RunOverlaps 4.6・WeaponClash 4.3・RenderBridges 3.9・RunScan 2.8・Control 2.2・Bepu 1.8・DriveFighter 1.3・ApplyControl 1.2・ClashPush 1.1・Snap 1.0・MayTouch 1.0・FighterStanding 0.9・RenderParts 0.9・SnapFind 0.9・RunMass 0.8・RunSeparate 0.5・RunHold 0.5・FighterSplit 0.4・Cut 0.4・RunCut 0.4・Kicks 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **155.5**（ボクセル 128.7）
- 種 1 の 1.15 s（69 フレーム目）: **19.7**（ボクセル 19.5）
- 種 1 の 0.02 s（1 フレーム目）: **16.4**（ボクセル 15.9）
- 種 1 の 0.08 s（5 フレーム目）: **13.4**（ボクセル 13.3）
- 種 1 の 0.12 s（7 フレーム目）: **12.7**（ボクセル 12.6）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **19.7**、p99 8.1

