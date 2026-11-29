## perf katana（2026-11-29 11:15、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 21.0 s。物理 109・判断 78。
チェックサム（計測あり）: cd33631f2d7ca311 / 計測なし: cd33631f2d7ca311（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 9.19 | 6.48 | 23.49 | 30.74 | 41.70 | 16.0% | 35 / 0 |
| 描画の詰め（CPU） | 2.32 | 1.84 | 4.98 | 8.50 | 124.53 | | |
| 　うちボクセル（FillVoxels） | 2.19 | 1.73 | 4.84 | 8.44 | 100.55 | | |
| 飛んでいる破片の数（描画の粒） | 481 | 461 | 992 | 1161 | 1181 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.634 | 6.9% | 0.90 | 5.46 |
| 　Perception | 0.174 | 1.9% | 0.42 | 1.37 |
| 　BotRead | 0.022 | 0.2% | 0.02 | 0.11 |
| 　DriveFighter | 0.424 | 4.6% | 0.44 | 5.31 |
| 　ApplyControl | 0.411 | 4.5% | 0.43 | 0.51 |
| 　FighterStamina | 0.061 | 0.7% | 0.06 | 0.12 |
| 　FighterStanding | 0.312 | 3.4% | 0.32 | 0.39 |
| 　ControlTail | 0.011 | 0.1% | 0.01 | 0.06 |
| PreBepu | 0.021 | 0.2% | 0.02 | 0.07 |
| 　Remember | 0.010 | 0.1% | 0.01 | 0.06 |
| Bepu | 0.717 | 7.8% | 0.84 | 1.05 |
| CanvasImpacts | 0.010 | 0.1% | 0.01 | 0.05 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.02 |
| Weapons | 7.601 | 82.7% | 30.66 | 39.70 |
| 　MayTouch | 0.084 | 0.9% | 0.10 | 0.15 |
| 　SweepSetup | 2.146 | 23.4% | 5.83 | 9.07 |
| 　SetupRelative | 0.109 | 1.2% | 0.17 | 0.23 |
| 　SetupFar | 0.082 | 0.9% | 0.19 | 0.26 |
| 　SetupCandidates | 1.288 | 14.0% | 3.70 | 6.57 |
| 　SweepRun | 4.565 | 49.7% | 22.77 | 30.81 |
| 　RunScan | 2.242 | 24.4% | 9.49 | 17.23 |
| 　RunFront | 0.861 | 9.4% | 2.95 | 4.44 |
| 　RunOverlaps | 0.284 | 3.1% | 2.49 | 4.86 |
| 　RunPatch | 0.825 | 9.0% | 5.85 | 10.06 |
| 　RunHold | 0.009 | 0.1% | 0.10 | 0.37 |
| 　RunCrush | 0.041 | 0.4% | 0.04 | 1.04 |
| 　RunCut | 0.008 | 0.1% | 0.09 | 0.26 |
| 　RunSeparate | 0.105 | 1.1% | 0.36 | 1.16 |
| 　RunMass | 0.089 | 1.0% | 0.78 | 1.95 |
| 　Snap | 0.572 | 6.2% | 1.45 | 4.83 |
| 　SnapStiffness | 0.076 | 0.8% | 0.22 | 1.19 |
| 　SnapFind | 0.493 | 5.4% | 1.23 | 3.04 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 1.31 |
| 　Bend | 0.027 | 0.3% | 0.06 | 3.72 |
| 　Cut | 0.046 | 0.5% | 0.22 | 0.51 |
| 　Debris | 0.004 | 0.0% | 0.03 | 0.07 |
| 　WeaponClash | 1.815 | 19.7% | 6.96 | 21.39 |
| 　ClashAfter | 0.004 | 0.0% | 0.01 | 0.76 |
| 　ClashPush | 0.004 | 0.0% | 0.00 | 0.02 |
| Disconnect | 0.004 | 0.0% | 0.03 | 0.47 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.01 |
| FighterSplit | 0.083 | 0.9% | 0.33 | 1.54 |
| After | 0.004 | 0.0% | 0.01 | 0.02 |
| PostStep | 0.108 | 1.2% | 0.17 | 0.32 |
| 　PostDebris | 0.106 | 1.2% | 0.17 | 0.31 |
| 　RenderParts | 0.279 | 3.0% | 0.42 | 12.59 |
| 　RenderBridges | 1.878 | 20.4% | 2.33 | 80.44 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 48 / 121、Candidates 33654 / 97115、ScanSamples 439 / 1782、ChunksTested 7481 / 35682、BridgeCells 0 / 0、FilledRebuildCells 2879 / 36712、BeamRebuildCells 6996 / 75643

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 13.78 s: **41.7**（破片 0、GC0 0）: Weapons 39.7・SweepRun 26.3・WeaponClash 21.4・RunScan 10.3・SweepSetup 9.1・RunPatch 7.2・SetupCandidates 6.6・RunFront 4.2・Snap 3.9・SnapFind 2.9・RunOverlaps 2.8・RenderBridges 1.9・SnapStiffness 0.9・Control 0.7・Bepu 0.7・RunSeparate 0.7・RunMass 0.6・Disconnect 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 6.67 s: **39.9**（破片 0、GC0 0）: Weapons 37.6・SweepRun 30.8・RunPatch 9.3・RunScan 8.2・WeaponClash 4.9・RunOverlaps 4.8・RunFront 4.3・SweepSetup 4.1・RenderBridges 2.9・SetupCandidates 2.4・Snap 1.8・RunMass 1.7・SnapFind 1.5・RenderParts 0.9・FighterSplit 0.7・Bepu 0.7・Control 0.7・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4・RunHold 0.4・FighterStanding 0.3
- 種 1 の 16.38 s: **34.6**（破片 0、GC0 0）: Weapons 32.2・SweepRun 24.1・WeaponClash 9.6・RunScan 8.9・RunPatch 6.7・SweepSetup 5.4・RunFront 4.1・SetupCandidates 3.4・RenderBridges 2.9・RunOverlaps 2.8・Snap 1.9・SnapFind 1.7・Control 1.1・Bepu 0.8・RunMass 0.7・Perception 0.6・RenderParts 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・Cut 0.4・RunSeparate 0.4・FighterStanding 0.3
- 種 1 の 6.68 s: **33.9**（破片 0、GC0 0）: Weapons 31.4・SweepRun 25.9・RunPatch 10.1・RunOverlaps 4.9・RunScan 4.3・SweepSetup 3.4・RunFront 3.4・RenderBridges 2.9・SetupCandidates 2.0・RunMass 1.7・Snap 1.3・SnapFind 1.1・FighterSplit 0.8・Control 0.7・Bepu 0.7・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・WeaponClash 0.4・RenderParts 0.3・FighterStanding 0.3
- 種 1 の 9.23 s: **33.8**（破片 0、GC0 0）: Weapons 31.4・SweepRun 22.0・RunScan 8.8・SweepSetup 7.3・RunPatch 5.8・WeaponClash 5.3・SetupCandidates 4.6・RunFront 2.9・RunOverlaps 2.5・RenderBridges 1.5・Snap 1.4・SnapFind 1.2・Control 1.2・Bepu 0.9・Perception 0.7・RunSeparate 0.7・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 9.55 s: **32.7**（破片 0、GC0 0）: Weapons 30.1・SweepRun 22.2・RunScan 13.7・WeaponClash 6.9・SweepSetup 6.2・SetupCandidates 3.8・RunFront 2.8・RunPatch 2.7・RenderBridges 2.0・Control 1.3・Snap 1.2・RunOverlaps 1.1・SnapFind 1.0・Bepu 1.0・RunMass 0.9・Perception 0.8・DriveFighter 0.4・ApplyControl 0.4・RunSeparate 0.4・FighterStanding 0.3
- 種 1 の 9.53 s: **32.2**（破片 0、GC0 0）: Weapons 29.4・SweepRun 22.5・RunScan 7.8・RunPatch 7.5・SweepSetup 5.3・WeaponClash 4.5・SetupCandidates 3.4・RunFront 3.2・RunOverlaps 2.6・RenderBridges 2.6・Snap 1.1・Control 1.0・Bepu 1.0・SnapFind 1.0・RunMass 0.8・FighterSplit 0.6・Perception 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3・RenderParts 0.3
- 種 1 の 9.27 s: **32.1**（破片 0、GC0 0）: Weapons 29.9・SweepRun 19.5・RunScan 11.4・SweepSetup 8.7・SetupCandidates 5.7・WeaponClash 5.3・RunPatch 3.0・RenderBridges 2.5・RunFront 2.4・RunOverlaps 1.2・Snap 1.2・SnapFind 1.0・Control 0.9・Bepu 0.9・RunSeparate 0.8・RenderParts 0.7・Perception 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 12.57 s: **32.1**（破片 0、GC0 0）: Weapons 29.4・SweepRun 20.7・WeaponClash 9.4・SweepSetup 6.6・RunScan 6.3・RunPatch 5.9・SetupCandidates 4.2・RenderBridges 3.7・RunFront 3.6・RunOverlaps 3.1・Snap 1.7・SnapFind 1.5・Bepu 1.0・FighterSplit 0.9・RunMass 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 6.70 s: **31.9**（破片 0、GC0 0）: Weapons 29.4・SweepRun 24.3・RunPatch 9.0・RunOverlaps 4.5・RunFront 4.0・RunScan 3.7・SweepSetup 3.1・RenderBridges 2.7・RunMass 2.0・SetupCandidates 1.9・Snap 1.3・SnapFind 1.1・FighterSplit 0.8・Control 0.7・Bepu 0.7・DriveFighter 0.5・ApplyControl 0.5・RenderParts 0.4・Cut 0.4・FighterStanding 0.3

## perf vfc2（2026-11-29 11:16、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.3 s。物理 109・判断 78。
チェックサム（計測あり）: 9ff733ab290b75d9 / 計測なし: 9ff733ab290b75d9（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 10.37 | 7.40 | 28.45 | 49.18 | 103.85 | 16.9% | 27 / 1 |
| 描画の詰め（CPU） | 1.86 | 1.43 | 3.32 | 7.87 | 122.61 | | |
| 　うちボクセル（FillVoxels） | 1.74 | 1.32 | 3.19 | 7.76 | 97.67 | | |
| 飛んでいる破片の数（描画の粒） | 272 | 233 | 697 | 788 | 916 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.652 | 6.3% | 0.75 | 3.05 |
| 　Perception | 0.163 | 1.6% | 0.25 | 0.92 |
| 　BotRead | 0.046 | 0.4% | 0.03 | 0.67 |
| 　DriveFighter | 0.431 | 4.2% | 0.46 | 2.84 |
| 　ApplyControl | 0.422 | 4.1% | 0.45 | 2.83 |
| 　FighterStamina | 0.064 | 0.6% | 0.07 | 2.49 |
| 　FighterStanding | 0.289 | 2.8% | 0.22 | 0.39 |
| 　FighterDown | 0.026 | 0.3% | 0.12 | 0.24 |
| 　ControlTail | 0.010 | 0.1% | 0.01 | 0.07 |
| PreBepu | 0.022 | 0.2% | 0.03 | 0.08 |
| 　Remember | 0.011 | 0.1% | 0.01 | 0.04 |
| Bepu | 1.046 | 10.1% | 1.25 | 1.74 |
| CanvasImpacts | 0.011 | 0.1% | 0.02 | 0.52 |
| FistHits | 0.003 | 0.0% | 0.00 | 0.35 |
| Weapons | 8.459 | 81.6% | 61.97 | 101.12 |
| 　MayTouch | 0.059 | 0.6% | 0.07 | 0.13 |
| 　SweepSetup | 1.816 | 17.5% | 3.98 | 6.96 |
| 　SetupRelative | 0.065 | 0.6% | 0.12 | 0.24 |
| 　SetupFar | 0.048 | 0.5% | 0.09 | 0.17 |
| 　SetupCandidates | 1.091 | 10.5% | 2.37 | 4.40 |
| 　SweepRun | 6.017 | 58.0% | 56.07 | 97.61 |
| 　RunScan | 2.148 | 20.7% | 6.28 | 19.45 |
| 　RunFront | 0.974 | 9.4% | 3.92 | 7.67 |
| 　RunOverlaps | 0.772 | 7.4% | 15.43 | 28.54 |
| 　RunPatch | 1.701 | 16.4% | 25.59 | 47.46 |
| 　RunHold | 0.024 | 0.2% | 0.65 | 1.55 |
| 　RunCrush | 0.047 | 0.5% | 0.05 | 0.41 |
| 　RunCut | 0.017 | 0.2% | 0.43 | 0.93 |
| 　RunSeparate | 0.112 | 1.1% | 0.32 | 1.57 |
| 　RunMass | 0.069 | 0.7% | 0.54 | 1.44 |
| 　Snap | 0.397 | 3.8% | 1.30 | 2.17 |
| 　SnapStiffness | 0.050 | 0.5% | 0.16 | 0.39 |
| 　SnapFind | 0.345 | 3.3% | 1.13 | 1.89 |
| 　Bend | 0.032 | 0.3% | 0.26 | 1.77 |
| 　Cut | 0.028 | 0.3% | 0.13 | 0.49 |
| 　Debris | 0.003 | 0.0% | 0.04 | 0.07 |
| 　WeaponClash | 0.063 | 0.6% | 0.10 | 5.57 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.04 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.02 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.20 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.02 |
| FighterSplit | 0.092 | 0.9% | 0.84 | 1.58 |
| After | 0.004 | 0.0% | 0.01 | 0.02 |
| PostStep | 0.070 | 0.7% | 0.16 | 0.27 |
| 　PostDebris | 0.069 | 0.7% | 0.16 | 0.27 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.02 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.06 |
| 　RenderParts | 0.216 | 2.1% | 0.34 | 12.89 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.507 | 14.5% | 2.74 | 77.18 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 27 / 63、Candidates 32088 / 76643、ScanSamples 196 / 703、ChunksTested 8245 / 53706、BridgeCells 0 / 0、FilledRebuildCells 253 / 0、BeamRebuildCells 1185 / 5798

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.72 s: **103.9**（破片 0、GC0 0）: Weapons 101.1・SweepRun 97.6・RunPatch 47.5・RunOverlaps 28.5・RunScan 7.4・RunFront 3.3・RenderBridges 2.4・SweepSetup 1.9・RunHold 1.5・Snap 1.3・RunMass 1.3・SnapFind 1.2・FighterSplit 1.1・RunCut 0.9・SetupCandidates 0.9・Bepu 0.9・Control 0.6・RenderParts 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 29.78 s: **85.3**（破片 1、GC0 0）: Weapons 82.4・SweepRun 77.2・RunPatch 40.1・RunOverlaps 25.8・RunFront 4.1・SweepSetup 3.3・RenderBridges 2.6・RunScan 2.6・SetupCandidates 1.8・Bepu 1.4・Snap 1.3・SnapFind 1.1・Control 0.8・RunHold 0.7・FighterSplit 0.5・DriveFighter 0.5・ApplyControl 0.5・RunCut 0.4・RunMass 0.4
- 種 1 の 29.85 s: **77.6**（破片 1、GC0 0）: Weapons 74.5・SweepRun 65.8・RunPatch 32.0・RunOverlaps 16.2・RunScan 8.7・SweepSetup 6.7・RunFront 4.9・SetupCandidates 4.3・RenderBridges 2.7・Bepu 1.5・Snap 1.5・SnapFind 1.3・Control 0.8・FighterSplit 0.6・RenderParts 0.6・RunSeparate 0.5・RunMass 0.5・DriveFighter 0.5・RunHold 0.5・ApplyControl 0.5・RunCut 0.3
- 種 1 の 29.88 s: **72.8**（破片 1、GC0 1）: Weapons 69.3・SweepRun 57.7・RunPatch 25.1・RunOverlaps 13.1・RunFront 7.7・SweepSetup 7.0・RunScan 6.8・SetupCandidates 4.4・RenderBridges 4.3・Snap 2.2・SnapFind 1.9・Bend 1.8・Bepu 1.5・FighterSplit 1.0・Control 0.8・RunSeparate 0.7・RunMass 0.7・RunHold 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・RunCut 0.4・Perception 0.3
- 種 1 の 8.68 s: **71.5**（破片 0、GC0 0）: Weapons 69.2・SweepRun 67.1・RunPatch 37.1・RunOverlaps 20.7・RunFront 2.3・RenderBridges 2.2・RunScan 1.7・SweepSetup 1.0・Snap 1.0・SnapFind 0.8・Bepu 0.8・FighterSplit 0.8・RunHold 0.7・Control 0.6・RunMass 0.6・RunCut 0.5・DriveFighter 0.4・ApplyControl 0.4・SetupCandidates 0.4・FighterStanding 0.3
- 種 1 の 29.87 s: **70.1**（破片 1、GC0 0）: Weapons 66.5・SweepRun 56.6・RunPatch 24.6・RunOverlaps 12.0・RunScan 6.9・SweepSetup 6.9・RunFront 6.4・SetupCandidates 4.4・RenderBridges 4.1・Snap 2.0・SnapFind 1.8・Bepu 1.5・RunHold 1.0・FighterSplit 0.9・Control 0.9・RunSeparate 0.9・RunMass 0.7・RunCut 0.6・Bend 0.5・DriveFighter 0.5・ApplyControl 0.5・Perception 0.4
- 種 1 の 8.70 s: **67.9**（破片 0、GC0 0）: Weapons 65.6・SweepRun 63.1・RunPatch 25.8・RunOverlaps 21.0・RunScan 6.1・RenderBridges 2.1・RunFront 2.0・SweepSetup 1.7・RunHold 1.3・SetupCandidates 0.9・Bepu 0.8・RunCut 0.8・FighterSplit 0.7・Snap 0.6・Control 0.6・RunMass 0.6・SnapFind 0.5・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 15.07 s: **67.7**（破片 1、GC0 0）: Weapons 65.2・SweepRun 62.0・RunPatch 29.5・RunOverlaps 17.4・RunScan 9.4・RenderBridges 2.7・SweepSetup 2.2・RunFront 2.1・SetupCandidates 1.2・Bepu 0.9・FighterSplit 0.8・Snap 0.7・SnapFind 0.6・Control 0.6・RunMass 0.6・RunHold 0.5・DriveFighter 0.4・ApplyControl 0.4・RunCut 0.4・FighterStanding 0.3
- 種 1 の 29.72 s: **62.7**（破片 1、GC0 0）: Weapons 58.8・SweepRun 53.3・RunPatch 25.7・RunOverlaps 14.9・RunFront 4.3・SweepSetup 4.3・RunScan 3.6・SetupCandidates 2.6・RenderBridges 2.5・FighterSplit 1.6・Bepu 1.4・RunHold 0.8・Snap 0.8・Control 0.8・SnapFind 0.7・RenderParts 0.5・DriveFighter 0.5・RunMass 0.5・ApplyControl 0.5・RunCut 0.4
- 種 1 の 28.50 s: **62.5**（破片 1、GC0 0）: Weapons 59.0・SweepRun 51.6・RunPatch 26.1・RunOverlaps 13.9・SweepSetup 4.7・RenderBridges 3.8・RunFront 3.2・SetupCandidates 2.9・RunScan 2.3・Snap 1.8・SnapFind 1.5・Bepu 1.2・FighterSplit 1.2・Control 0.9・RunHold 0.9・RunMass 0.7・RunCut 0.6・RenderParts 0.5・DriveFighter 0.5・ApplyControl 0.5・RunSeparate 0.4・Perception 0.4・Bend 0.4

## perf royale（2026-11-29 11:17、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 53.1 s。物理 109・判断 78。
チェックサム（計測あり）: 5779b466e17c811 / 計測なし: 5779b466e17c811（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 23.47 | 22.34 | 45.51 | 61.39 | 100.99 | 63.1% | 66 / 0 |
| 描画の詰め（CPU） | 5.63 | 5.26 | 7.78 | 14.28 | 263.28 | | |
| 　うちボクセル（FillVoxels） | 5.36 | 5.01 | 7.42 | 14.10 | 234.36 | | |
| 飛んでいる破片の数（描画の粒） | 697 | 643 | 1465 | 1867 | 1899 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 1.987 | 8.5% | 2.14 | 3.75 |
| 　Perception | 0.299 | 1.3% | 0.34 | 1.62 |
| 　BotRead | 0.291 | 1.2% | 0.31 | 1.93 |
| 　BotPerceive | 0.090 | 0.4% | 0.10 | 1.29 |
| 　BotRead2 | 0.026 | 0.1% | 0.03 | 0.84 |
| 　BotChoose | 0.009 | 0.0% | 0.01 | 0.05 |
| 　BotExecute | 0.013 | 0.1% | 0.01 | 0.07 |
| 　DriveFighter | 1.266 | 5.4% | 1.28 | 3.11 |
| 　ApplyControl | 1.225 | 5.2% | 1.24 | 2.80 |
| 　FighterStamina | 0.193 | 0.8% | 0.20 | 1.68 |
| 　FighterStanding | 0.904 | 3.9% | 0.91 | 1.03 |
| 　ControlTail | 0.061 | 0.3% | 0.12 | 0.30 |
| PreBepu | 0.058 | 0.2% | 0.05 | 0.12 |
| 　Remember | 0.032 | 0.1% | 0.03 | 0.09 |
| Bepu | 2.096 | 8.9% | 2.20 | 3.27 |
| CanvasImpacts | 0.025 | 0.1% | 0.03 | 0.06 |
| FistHits | 0.011 | 0.0% | 0.01 | 0.04 |
| Weapons | 18.770 | 80.0% | 66.70 | 96.02 |
| 　MayTouch | 0.845 | 3.6% | 0.92 | 1.19 |
| 　SweepSetup | 5.085 | 21.7% | 6.72 | 19.75 |
| 　SetupRelative | 0.180 | 0.8% | 0.21 | 0.38 |
| 　SetupFar | 0.166 | 0.7% | 0.20 | 0.39 |
| 　SetupCandidates | 3.157 | 13.5% | 4.14 | 13.74 |
| 　SweepRun | 9.207 | 39.2% | 54.49 | 89.89 |
| 　RunScan | 4.324 | 18.4% | 8.51 | 29.59 |
| 　RunFront | 1.572 | 6.7% | 4.41 | 8.33 |
| 　RunOverlaps | 0.736 | 3.1% | 13.39 | 26.25 |
| 　RunPatch | 1.966 | 8.4% | 23.57 | 42.77 |
| 　RunHold | 0.021 | 0.1% | 0.50 | 1.28 |
| 　RunCrush | 0.074 | 0.3% | 0.04 | 2.71 |
| 　RunCut | 0.017 | 0.1% | 0.34 | 0.77 |
| 　RunSeparate | 0.206 | 0.9% | 0.42 | 1.98 |
| 　RunMass | 0.103 | 0.4% | 0.85 | 1.67 |
| 　Snap | 0.802 | 3.4% | 1.76 | 5.43 |
| 　SnapStiffness | 0.108 | 0.5% | 0.23 | 1.00 |
| 　SnapFind | 0.688 | 2.9% | 1.50 | 4.70 |
| 　SnapSplit | 0.001 | 0.0% | 0.02 | 0.43 |
| 　Bend | 0.056 | 0.2% | 0.10 | 1.80 |
| 　Cut | 0.171 | 0.7% | 0.30 | 17.42 |
| 　Debris | 0.007 | 0.0% | 0.09 | 0.84 |
| 　WeaponClash | 3.882 | 16.5% | 4.28 | 30.68 |
| 　ClashAfter | 0.006 | 0.0% | 0.01 | 0.26 |
| 　ClashPush | 1.460 | 6.2% | 1.39 | 3.68 |
| Disconnect | 0.005 | 0.0% | 0.00 | 0.53 |
| Kicks | 0.177 | 0.8% | 0.53 | 3.73 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.02 |
| FighterSplit | 0.121 | 0.5% | 1.04 | 6.70 |
| After | 0.010 | 0.0% | 0.01 | 0.05 |
| PostStep | 0.203 | 0.9% | 0.22 | 0.51 |
| 　PostDebris | 0.197 | 0.8% | 0.21 | 0.50 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.02 |
| 　PostRound | 0.002 | 0.0% | 0.00 | 0.02 |
| 　RenderParts | 0.784 | 3.3% | 0.97 | 17.34 |
| 　RenderFragments | 0.002 | 0.0% | 0.00 | 0.02 |
| 　RenderBridges | 4.532 | 19.3% | 5.82 | 204.52 |
| （枠の外） | 0.006 | 0.0% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 90 / 114、Candidates 81894 / 115632、ScanSamples 609 / 1119、ChunksTested 14261 / 54760、BridgeCells 0 / 0、FilledRebuildCells 1142 / 2547、BeamRebuildCells 3034 / 4887

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 10.93 s: **101.0**（破片 2、GC0 0）: Weapons 96.0・SweepRun 89.9・RunPatch 42.8・RunOverlaps 26.3・RunScan 8.9・RenderBridges 5.3・SweepSetup 2.9・RunFront 2.7・Bepu 1.9・Control 1.8・SetupCandidates 1.7・RunHold 1.3・DriveFighter 1.3・ApplyControl 1.2・Snap 1.1・FighterSplit 1.0・SnapFind 1.0・FighterStanding 0.9・RunCut 0.8・RunMass 0.8・MayTouch 0.7・RenderParts 0.6・WeaponClash 0.4
- 種 1 の 10.95 s: **90.2**（破片 2、GC0 0）: Weapons 84.4・SweepRun 78.0・RunPatch 38.3・RunOverlaps 21.8・RunScan 6.7・RenderBridges 5.8・RunFront 3.1・SweepSetup 2.7・Bepu 1.9・Control 1.9・FighterSplit 1.8・SetupCandidates 1.6・RunMass 1.5・Snap 1.4・SnapFind 1.3・DriveFighter 1.2・ApplyControl 1.2・RunHold 0.9・FighterStanding 0.9・RenderParts 0.8・MayTouch 0.8・RunCut 0.7・WeaponClash 0.4・Perception 0.3
- 種 1 の 5.77 s: **89.1**（破片 1、GC0 0）: Weapons 83.6・SweepRun 68.7・RunPatch 27.4・RunOverlaps 15.9・RunScan 9.5・SweepSetup 8.2・RunFront 7.7・WeaponClash 5.4・RenderBridges 5.1・SetupCandidates 4.8・Snap 2.7・SnapFind 2.3・Control 2.2・Bepu 1.9・DriveFighter 1.3・ApplyControl 1.3・RunHold 1.3・ClashPush 1.2・RunMass 1.0・MayTouch 1.0・FighterStanding 0.9・FighterSplit 0.8・RunCut 0.7・RunSeparate 0.6・RenderParts 0.6・Kicks 0.4・SnapStiffness 0.4・Cut 0.3
- 種 1 の 18.83 s: **78.8**（破片 2、GC0 0）: Weapons 73.8・SweepRun 57.8・RunPatch 25.3・RunOverlaps 14.9・SweepSetup 8.7・RunFront 7.6・RunScan 6.5・SetupCandidates 5.6・RenderBridges 5.5・Snap 2.7・WeaponClash 2.6・SnapFind 2.4・Bepu 2.2・Control 2.0・ClashPush 1.9・DriveFighter 1.3・ApplyControl 1.2・RunMass 1.2・RenderParts 0.9・FighterStanding 0.9・MayTouch 0.9・FighterSplit 0.4・RunSeparate 0.4・Perception 0.4・SnapStiffness 0.3・Cut 0.3
- 種 1 の 10.92 s: **78.7**（破片 2、GC0 0）: Weapons 74.0・SweepRun 68.5・RunPatch 31.3・RunOverlaps 23.8・RenderBridges 5.0・RunScan 3.6・SweepSetup 2.7・RunFront 2.3・Control 1.9・Bepu 1.8・SetupCandidates 1.7・DriveFighter 1.3・RunHold 1.2・ApplyControl 1.2・FighterStanding 0.9・Snap 0.8・MayTouch 0.8・RunCut 0.7・FighterSplit 0.7・RenderParts 0.7・SnapFind 0.7・RunMass 0.6
- 種 1 の 19.70 s: **76.7**（破片 2、GC0 0）: Weapons 71.3・SweepRun 60.9・RunPatch 27.7・WeaponClash 22.3・RunOverlaps 18.1・RunScan 9.6・RenderBridges 6.5・SweepSetup 4.5・RunFront 3.0・Bepu 2.5・SetupCandidates 2.5・Snap 2.0・Control 1.9・ClashPush 1.5・SnapFind 1.4・DriveFighter 1.3・ApplyControl 1.2・RenderParts 1.2・FighterStanding 0.9・MayTouch 0.8・RunSeparate 0.8・FighterSplit 0.8・RunMass 0.6・SnapStiffness 0.3・SnapSplit 0.3
- 種 1 の 19.75 s: **73.5**（破片 2、GC0 0）: Weapons 68.3・SweepRun 58.1・RunPatch 22.8・RunOverlaps 15.9・RunScan 14.3・RenderBridges 6.1・SweepSetup 4.2・WeaponClash 2.9・ClashPush 2.5・Bepu 2.4・SetupCandidates 2.4・RunFront 2.2・Control 1.9・DriveFighter 1.2・ApplyControl 1.2・RunMass 1.1・Snap 1.0・MayTouch 0.9・SnapFind 0.9・FighterStanding 0.9・RenderParts 0.7・FighterSplit 0.5・Perception 0.4・RunSeparate 0.3
- 種 1 の 5.75 s: **72.6**（破片 1、GC0 1）: Weapons 64.5・SweepRun 50.9・RunPatch 22.0・RunOverlaps 9.8・RunScan 9.2・SweepSetup 8.1・RunFront 5.6・RenderBridges 5.4・WeaponClash 5.1・SetupCandidates 5.0・Control 2.6・Kicks 2.3・Snap 2.1・Bepu 2.1・SnapFind 1.8・DriveFighter 1.4・ApplyControl 1.4・ClashPush 1.2・FighterStanding 1.0・MayTouch 1.0・FighterSplit 0.7・RunSeparate 0.7・BotRead 0.7・RunMass 0.6・RunHold 0.5・RenderParts 0.4・RunCut 0.3
- 種 1 の 5.83 s: **69.4**（破片 1、GC0 0）: Weapons 63.7・SweepRun 48.2・RunPatch 21.3・WeaponClash 9.0・RunOverlaps 8.6・SweepSetup 8.6・RunFront 8.3・RunScan 7.3・RenderBridges 6.1・SetupCandidates 5.3・Snap 2.5・Control 2.4・SnapFind 2.1・Bepu 1.9・ClashPush 1.4・RenderParts 1.4・DriveFighter 1.3・ApplyControl 1.3・MayTouch 1.0・FighterStanding 0.9・FighterSplit 0.8・RunSeparate 0.7・RunMass 0.5・Cut 0.4・Kicks 0.3・Bend 0.3・SnapStiffness 0.3・BotRead 0.3
- 種 1 の 10.90 s: **69.2**（破片 2、GC0 1）: Weapons 64.6・SweepRun 58.6・RunPatch 32.4・RunOverlaps 17.8・RenderBridges 4.8・RunScan 2.6・RunFront 2.3・SweepSetup 2.2・Control 1.9・Bepu 1.7・SetupCandidates 1.3・DriveFighter 1.3・ApplyControl 1.2・RenderParts 1.1・Snap 1.0・FighterStanding 0.9・SnapFind 0.9・Cut 0.9・Debris 0.8・MayTouch 0.7・FighterSplit 0.7・RunMass 0.6・RunHold 0.4・RunCut 0.3

