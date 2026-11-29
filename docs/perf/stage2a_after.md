## perf fist（2026-11-29 10:17、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.6 s。物理 110・判断 78。
チェックサム（計測あり）: b0e0430e2c62c42c / 計測なし: b0e0430e2c62c42c（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.33 | 2.75 | 6.67 | 8.76 | 24.90 | 0.1% | 15 / 1 |
| 描画の詰め（CPU） | 2.23 | 2.05 | 3.10 | 6.61 | 124.86 | | |
| 　うちボクセル（FillVoxels） | 2.19 | 2.03 | 3.08 | 6.56 | 101.23 | | |
| 飛んでいる破片の数（描画の粒） | 20 | 14 | 63 | 64 | 71 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.642 | 19.2% | 0.81 | 1.39 |
| 　Perception | 0.112 | 3.4% | 0.17 | 0.73 |
| 　BotRead | 0.090 | 2.7% | 0.18 | 0.83 |
| 　BotPerceive | 0.037 | 1.1% | 0.12 | 0.66 |
| 　BotRead2 | 0.009 | 0.3% | 0.01 | 0.75 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.05 |
| 　BotExecute | 0.009 | 0.3% | 0.01 | 0.06 |
| 　DriveFighter | 0.425 | 12.7% | 0.44 | 0.53 |
| 　ApplyControl | 0.417 | 12.5% | 0.44 | 0.52 |
| 　FighterStamina | 0.064 | 1.9% | 0.07 | 0.12 |
| 　FighterStanding | 0.312 | 9.4% | 0.33 | 0.41 |
| 　ControlTail | 0.012 | 0.3% | 0.01 | 0.03 |
| PreBepu | 0.019 | 0.6% | 0.02 | 0.07 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.06 |
| Bepu | 0.828 | 24.8% | 1.01 | 1.57 |
| CanvasImpacts | 0.011 | 0.3% | 0.01 | 0.06 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.02 |
| Weapons | 1.799 | 54.0% | 8.85 | 23.16 |
| 　MayTouch | 0.022 | 0.7% | 0.02 | 0.08 |
| 　SweepSetup | 0.617 | 18.5% | 2.13 | 3.93 |
| 　SetupRelative | 0.016 | 0.5% | 0.04 | 0.08 |
| 　SetupFar | 0.023 | 0.7% | 0.07 | 0.09 |
| 　SetupCandidates | 0.358 | 10.7% | 1.21 | 3.20 |
| 　SweepRun | 0.578 | 17.3% | 3.96 | 9.08 |
| 　RunScan | 0.296 | 8.9% | 1.66 | 3.90 |
| 　RunFront | 0.173 | 5.2% | 1.06 | 2.57 |
| 　RunOverlaps | 0.004 | 0.1% | 0.25 | 1.20 |
| 　RunPatch | 0.056 | 1.7% | 0.69 | 2.62 |
| 　RunHold | 0.000 | 0.0% | 0.00 | 0.03 |
| 　RunCrush | 0.012 | 0.4% | 0.06 | 0.16 |
| 　RunCut | 0.000 | 0.0% | 0.01 | 0.04 |
| 　RunSeparate | 0.022 | 0.6% | 0.13 | 0.33 |
| 　RunMass | 0.001 | 0.0% | 0.04 | 0.26 |
| 　Bend | 0.022 | 0.7% | 1.58 | 21.27 |
| 　Cut | 0.040 | 1.2% | 0.33 | 0.96 |
| 　Debris | 0.000 | 0.0% | 0.01 | 0.05 |
| 　WeaponClash | 0.373 | 11.2% | 1.07 | 3.06 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.03 |
| 　ClashPush | 0.168 | 5.0% | 0.43 | 0.71 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.02 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.02 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.85 |
| FighterSplit | 0.013 | 0.4% | 0.05 | 1.53 |
| After | 0.005 | 0.1% | 0.00 | 0.02 |
| PostStep | 0.007 | 0.2% | 0.01 | 0.04 |
| 　PostDebris | 0.006 | 0.2% | 0.01 | 0.04 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderParts | 0.307 | 9.2% | 0.68 | 12.24 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.877 | 56.3% | 2.23 | 81.24 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 14 / 51、Candidates 12218 / 46827、ScanSamples 64 / 342、ChunksTested 857 / 5524、BridgeCells 0 / 0、FilledRebuildCells 9 / 0、BeamRebuildCells 29 / 1484

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 7.15 s: **24.9**（破片 0、GC0 0）: Weapons 23.2・Bend 21.3・RenderBridges 2.1・Bepu 1.0・Control 0.7・WeaponClash 0.6・SweepSetup 0.6・DriveFighter 0.5・RenderParts 0.5・SweepRun 0.5・ApplyControl 0.5・ClashPush 0.4・FighterStanding 0.4・SetupCandidates 0.3・RunScan 0.3
- 種 1 の 10.05 s: **18.8**（破片 0、GC0 0）: Weapons 17.2・Bend 13.4・RenderBridges 2.1・SweepRun 2.0・RunScan 1.4・WeaponClash 1.0・SweepSetup 0.9・RenderParts 0.8・Bepu 0.8・Control 0.7・ClashPush 0.5・SetupCandidates 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 17.55 s: **14.7**（破片 0、GC0 0）: Weapons 12.1・SweepRun 9.1・RunScan 3.9・RunPatch 2.6・RenderBridges 2.5・Bepu 1.5・SweepSetup 1.4・RenderParts 1.2・RunOverlaps 1.2・Control 1.0・RunFront 1.0・SetupCandidates 0.6・WeaponClash 0.6・DriveFighter 0.5・ApplyControl 0.4・Cut 0.4・Bend 0.4・BotRead 0.4・BotPerceive 0.3・ClashPush 0.3・FighterStanding 0.3
- 種 1 の 24.87 s: **11.0**（破片 0、GC0 0）: Weapons 8.8・SweepRun 5.5・RenderBridges 3.5・SweepSetup 1.6・RunFront 1.5・RunScan 1.4・RunPatch 1.4・Bepu 1.2・RenderParts 0.9・SetupCandidates 0.9・RunOverlaps 0.8・Control 0.7・WeaponClash 0.6・Cut 0.6・DriveFighter 0.4・ApplyControl 0.4・Bend 0.4・FighterStanding 0.3・ClashPush 0.3
- 種 1 の 30.05 s: **10.5**（破片 0、GC0 0）: Weapons 8.7・SweepRun 6.2・RenderBridges 2.5・RunPatch 1.9・RunScan 1.8・RunOverlaps 1.2・Bepu 0.9・RenderParts 0.9・RunFront 0.9・SweepSetup 0.8・Control 0.7・Cut 0.6・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.4・ClashPush 0.3・Bend 0.3・FighterStanding 0.3
- 種 1 の 18.23 s: **10.3**（破片 0、GC0 0）: Weapons 8.3・SweepRun 3.7・SweepSetup 3.4・SetupCandidates 2.0・RenderBridges 1.6・RunFront 1.5・RunScan 1.4・Bepu 1.0・Control 0.9・WeaponClash 0.7・RenderParts 0.6・RunPatch 0.5・DriveFighter 0.4・ApplyControl 0.4・ClashPush 0.3・Cut 0.3・FighterStanding 0.3
- 種 1 の 17.57 s: **10.2**（破片 0、GC0 0）: Weapons 7.6・SweepRun 4.8・RunScan 2.2・RenderBridges 2.1・SweepSetup 1.6・Bepu 1.3・Control 1.2・RunFront 1.1・RenderParts 0.9・SetupCandidates 0.7・RunPatch 0.6・RunOverlaps 0.6・BotRead 0.5・WeaponClash 0.5・BotPerceive 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3・Cut 0.3
- 種 1 の 2.58 s: **10.1**（破片 0、GC0 0）: Weapons 7.7・SweepRun 4.8・RunFront 2.6・RenderBridges 2.1・Control 1.4・RunScan 1.2・WeaponClash 1.1・Cut 1.0・Bepu 0.9・SweepSetup 0.8・BotRead 0.7・RenderParts 0.7・BotPerceive 0.7・RunPatch 0.5・DriveFighter 0.4・ApplyControl 0.4・ClashPush 0.3・RunSeparate 0.3・FighterStanding 0.3
- 種 1 の 18.27 s: **9.8**（破片 0、GC0 0）: Weapons 8.2・SweepRun 3.5・SweepSetup 3.5・SetupCandidates 2.2・RenderBridges 1.4・RunFront 1.4・RunScan 1.4・WeaponClash 1.0・Bepu 0.9・Control 0.7・RenderParts 0.6・ClashPush 0.5・DriveFighter 0.4・ApplyControl 0.4・RunPatch 0.4・FighterStanding 0.3
- 種 1 の 18.20 s: **9.7**（破片 0、GC0 0）: Weapons 7.9・SweepRun 3.4・SweepSetup 3.3・SetupCandidates 2.0・RenderBridges 1.8・RunScan 1.6・RunFront 1.2・Bepu 1.1・WeaponClash 0.7・Control 0.7・ClashPush 0.4・DriveFighter 0.4・ApplyControl 0.4・RunPatch 0.3・FighterStanding 0.3

## perf fist（2026-11-29 10:18、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.2 s。物理 110・判断 78。
チェックサム（計測あり）: ebc644652da8f939 / 計測なし: ebc644652da8f939（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.51 | 3.03 | 7.00 | 8.04 | 18.84 | 0.0% | 15 / 1 |
| 描画の詰め（CPU） | 2.30 | 2.06 | 3.50 | 8.17 | 128.02 | | |
| 　うちボクセル（FillVoxels） | 2.26 | 2.04 | 3.47 | 8.11 | 102.67 | | |
| 飛んでいる破片の数（描画の粒） | 8 | 4 | 36 | 53 | 56 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.671 | 19.1% | 1.03 | 1.42 |
| 　Perception | 0.118 | 3.4% | 0.21 | 0.84 |
| 　BotRead | 0.110 | 3.1% | 0.36 | 0.90 |
| 　BotPerceive | 0.048 | 1.4% | 0.29 | 0.82 |
| 　BotRead2 | 0.009 | 0.3% | 0.01 | 0.05 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.03 |
| 　BotExecute | 0.009 | 0.3% | 0.01 | 0.03 |
| 　DriveFighter | 0.429 | 12.2% | 0.44 | 0.75 |
| 　ApplyControl | 0.422 | 12.0% | 0.43 | 0.73 |
| 　FighterStamina | 0.065 | 1.9% | 0.07 | 0.13 |
| 　FighterStanding | 0.316 | 9.0% | 0.32 | 0.40 |
| 　ControlTail | 0.012 | 0.4% | 0.01 | 0.05 |
| PreBepu | 0.020 | 0.6% | 0.02 | 0.06 |
| 　Remember | 0.010 | 0.3% | 0.01 | 0.05 |
| Bepu | 0.789 | 22.5% | 1.00 | 1.32 |
| CanvasImpacts | 0.010 | 0.3% | 0.01 | 0.05 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.04 |
| Weapons | 1.984 | 56.6% | 7.52 | 17.30 |
| 　MayTouch | 0.023 | 0.7% | 0.02 | 0.07 |
| 　SweepSetup | 0.635 | 18.1% | 1.69 | 2.63 |
| 　SetupRelative | 0.016 | 0.5% | 0.03 | 0.08 |
| 　SetupFar | 0.024 | 0.7% | 0.05 | 0.11 |
| 　SetupCandidates | 0.361 | 10.3% | 0.96 | 1.85 |
| 　SweepRun | 0.694 | 19.8% | 4.00 | 6.63 |
| 　RunScan | 0.326 | 9.3% | 1.12 | 2.51 |
| 　RunFront | 0.235 | 6.7% | 1.47 | 2.80 |
| 　RunOverlaps | 0.003 | 0.1% | 0.17 | 1.48 |
| 　RunPatch | 0.066 | 1.9% | 0.64 | 3.25 |
| 　RunHold | 0.000 | 0.0% | 0.01 | 0.03 |
| 　RunCrush | 0.022 | 0.6% | 0.28 | 3.96 |
| 　RunCut | 0.000 | 0.0% | 0.00 | 0.04 |
| 　RunSeparate | 0.026 | 0.7% | 0.17 | 0.60 |
| 　RunMass | 0.001 | 0.0% | 0.03 | 0.31 |
| 　Bend | 0.014 | 0.4% | 0.62 | 13.75 |
| 　Cut | 0.061 | 1.7% | 0.33 | 0.85 |
| 　Debris | 0.000 | 0.0% | 0.01 | 0.12 |
| 　WeaponClash | 0.385 | 11.0% | 1.32 | 2.40 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.06 |
| 　ClashPush | 0.175 | 5.0% | 0.43 | 0.72 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.02 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.02 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.01 |
| FighterSplit | 0.014 | 0.4% | 0.04 | 2.67 |
| After | 0.006 | 0.2% | 0.01 | 0.06 |
| PostStep | 0.004 | 0.1% | 0.01 | 0.04 |
| 　PostDebris | 0.003 | 0.1% | 0.00 | 0.04 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.02 |
| 　RenderParts | 0.330 | 9.4% | 0.45 | 12.94 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.04 |
| 　RenderBridges | 1.923 | 54.8% | 2.17 | 81.94 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 14 / 39、Candidates 12772 / 35814、ScanSamples 66 / 287、ChunksTested 907 / 3517、BridgeCells 0 / 0、FilledRebuildCells 9 / 624、BeamRebuildCells 16 / 162

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 0.83 s: **18.8**（破片 0、GC0 0）: Weapons 17.3・Bend 13.7・RenderBridges 6.8・WeaponClash 1.6・SweepRun 1.4・SweepSetup 1.2・Bepu 0.8・RunScan 0.8・SetupCandidates 0.7・Control 0.6・ClashPush 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 26.15 s: **11.5**（破片 0、GC0 0）: Weapons 9.3・SweepRun 6.0・RunFront 2.8・RenderBridges 2.0・SweepSetup 1.9・WeaponClash 1.4・RunScan 1.3・Control 1.2・SetupCandidates 1.0・Bepu 1.0・RunPatch 0.8・ClashPush 0.5・BotRead 0.5・RunSeparate 0.4・DriveFighter 0.4・ApplyControl 0.4・BotPerceive 0.4・Cut 0.3・FighterStanding 0.3
- 種 2 の 4.32 s: **11.3**（破片 0、GC0 1）: Weapons 8.8・SweepRun 6.2・RunCrush 4.0・RenderBridges 1.8・WeaponClash 1.6・RunFront 1.4・SweepSetup 1.3・Control 1.3・Bepu 1.0・SetupCandidates 0.8・BotRead 0.8・BotPerceive 0.7・ClashPush 0.5・RunScan 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 26.13 s: **11.2**（破片 0、GC0 0）: Weapons 8.9・SweepRun 5.7・RunFront 2.8・RenderBridges 2.2・SweepSetup 2.0・RunScan 1.2・WeaponClash 1.2・Control 1.2・SetupCandidates 1.0・Bepu 1.0・RunPatch 0.7・RenderParts 0.5・ClashPush 0.5・BotRead 0.5・RunSeparate 0.5・DriveFighter 0.4・BotPerceive 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 15.60 s: **10.9**（破片 0、GC0 0）: Weapons 9.1・SweepRun 6.6・RenderBridges 3.3・RunPatch 3.3・WeaponClash 1.9・SweepSetup 1.4・RunScan 1.2・Bepu 0.9・RenderParts 0.8・RunOverlaps 0.8・RunFront 0.8・SetupCandidates 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 17.57 s: **10.7**（破片 0、GC0 0）: Weapons 8.9・SweepRun 6.5・RenderBridges 3.2・WeaponClash 2.2・RunScan 2.0・RunPatch 1.7・RunOverlaps 1.5・SweepSetup 1.2・Bepu 0.8・RenderParts 0.7・RunFront 0.7・SetupCandidates 0.7・Control 0.7・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4・ClashPush 0.4・FighterStanding 0.3・RunMass 0.3
- 種 2 の 26.12 s: **10.3**（破片 0、GC0 0）: Weapons 8.1・SweepRun 4.9・RunFront 2.4・SweepSetup 2.0・RenderBridges 1.8・WeaponClash 1.8・Control 1.1・SetupCandidates 1.1・Bepu 1.1・RunScan 0.9・RunPatch 0.7・RenderParts 0.6・ClashPush 0.5・RunSeparate 0.5・BotRead 0.5・DriveFighter 0.5・ApplyControl 0.4・BotPerceive 0.4・FighterStanding 0.3
- 種 2 の 35.53 s: **10.2**（破片 1、GC0 0）: Weapons 8.3・SweepRun 5.4・RunScan 2.3・RunPatch 2.0・RenderBridges 2.0・SweepSetup 1.2・Bepu 1.1・Cut 0.9・RunOverlaps 0.8・Control 0.7・WeaponClash 0.7・SetupCandidates 0.5・DriveFighter 0.5・ApplyControl 0.5・RenderParts 0.4・FighterStanding 0.3
- 種 2 の 26.17 s: **9.5**（破片 0、GC0 0）: Weapons 7.5・SweepRun 5.0・RunFront 2.2・RenderBridges 2.0・WeaponClash 1.4・RunScan 1.4・SweepSetup 1.3・Bepu 1.0・Control 1.0・RunSeparate 0.6・SetupCandidates 0.5・RunPatch 0.5・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・ClashPush 0.4・BotRead 0.3・FighterStanding 0.3
- 種 2 の 26.10 s: **9.0**（破片 0、GC0 0）: Weapons 7.0・SweepRun 3.6・SweepSetup 2.3・RenderBridges 1.8・RunFront 1.8・WeaponClash 1.7・SetupCandidates 1.4・RunScan 1.0・Control 1.0・Bepu 1.0・ClashPush 0.5・RunPatch 0.5・DriveFighter 0.4・ApplyControl 0.4・RenderParts 0.4・BotRead 0.4・FighterStanding 0.3・BotPerceive 0.3

## perf vfc2（2026-11-29 10:19、DESKTOP-2403GU4）

種 1 × 最大 90 秒、5400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 33.3 s。物理 110・判断 78。
チェックサム（計測あり）: 7d6bdd5d8434041a / 計測なし: 7d6bdd5d8434041a（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.39 | 3.24 | 9.56 | 19.24 | 98.82 | 1.5% | 43 / 1 |
| 描画の詰め（CPU） | 1.71 | 1.62 | 2.76 | 5.83 | 121.36 | | |
| 　うちボクセル（FillVoxels） | 1.65 | 1.56 | 2.69 | 5.73 | 96.77 | | |
| 飛んでいる破片の数（描画の粒） | 64 | 24 | 273 | 455 | 461 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.753 | 17.1% | 0.73 | 3.59 |
| 　Perception | 0.128 | 2.9% | 0.21 | 0.82 |
| 　BotRead | 0.048 | 1.1% | 0.06 | 2.85 |
| 　BotPerceive | 0.010 | 0.2% | 0.00 | 2.79 |
| 　BotRead2 | 0.006 | 0.1% | 0.00 | 0.06 |
| 　BotChoose | 0.006 | 0.1% | 0.00 | 0.07 |
| 　BotExecute | 0.006 | 0.1% | 0.00 | 0.05 |
| 　DriveFighter | 0.556 | 12.6% | 0.45 | 2.56 |
| 　ApplyControl | 0.524 | 11.9% | 0.44 | 2.52 |
| 　FighterStamina | 0.067 | 1.5% | 0.07 | 2.03 |
| 　FighterStanding | 0.410 | 9.3% | 0.32 | 0.56 |
| 　ControlTail | 0.011 | 0.3% | 0.01 | 0.07 |
| PreBepu | 0.025 | 0.6% | 0.02 | 0.92 |
| 　Remember | 0.012 | 0.3% | 0.01 | 0.91 |
| Bepu | 1.084 | 24.7% | 0.98 | 1.78 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.06 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.25 |
| Weapons | 2.448 | 55.7% | 26.47 | 95.30 |
| 　MayTouch | 0.086 | 2.0% | 0.06 | 0.22 |
| 　SweepSetup | 0.813 | 18.5% | 2.35 | 6.86 |
| 　SetupRelative | 0.032 | 0.7% | 0.08 | 0.20 |
| 　SetupFar | 0.024 | 0.5% | 0.07 | 0.18 |
| 　SetupCandidates | 0.521 | 11.8% | 1.40 | 4.32 |
| 　SweepRun | 1.166 | 26.5% | 22.86 | 91.71 |
| 　RunScan | 0.597 | 13.6% | 5.13 | 18.74 |
| 　RunFront | 0.194 | 4.4% | 2.33 | 5.88 |
| 　RunOverlaps | 0.089 | 2.0% | 4.59 | 26.40 |
| 　RunPatch | 0.215 | 4.9% | 8.81 | 46.35 |
| 　RunHold | 0.003 | 0.1% | 0.19 | 1.38 |
| 　RunCrush | 0.009 | 0.2% | 0.02 | 0.87 |
| 　RunCut | 0.002 | 0.1% | 0.14 | 0.82 |
| 　RunSeparate | 0.018 | 0.4% | 0.15 | 1.25 |
| 　RunMass | 0.012 | 0.3% | 0.44 | 1.51 |
| 　Snap | 0.079 | 1.8% | 0.89 | 1.65 |
| 　SnapStiffness | 0.010 | 0.2% | 0.11 | 0.31 |
| 　SnapFind | 0.068 | 1.6% | 0.77 | 1.43 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.28 |
| 　Bend | 0.005 | 0.1% | 0.05 | 0.88 |
| 　Cut | 0.016 | 0.4% | 0.08 | 5.43 |
| 　Debris | 0.001 | 0.0% | 0.02 | 0.08 |
| 　WeaponClash | 0.113 | 2.6% | 0.78 | 15.33 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.03 |
| 　ClashPush | 0.048 | 1.1% | 0.05 | 0.44 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.06 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.75 |
| FighterSplit | 0.029 | 0.7% | 0.44 | 1.57 |
| After | 0.003 | 0.1% | 0.01 | 0.01 |
| PostStep | 0.030 | 0.7% | 0.07 | 6.98 |
| 　PostDebris | 0.017 | 0.4% | 0.07 | 0.19 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.012 | 0.3% | 0.00 | 6.98 |
| 　RenderParts | 0.266 | 6.1% | 0.41 | 12.63 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.374 | 31.3% | 3.23 | 76.80 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 19 / 40、Candidates 12200 / 43105、ScanSamples 97 / 565、ChunksTested 1988 / 26952、BridgeCells 0 / 0、FilledRebuildCells 48 / 96、BeamRebuildCells 177 / 1288

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **98.8**（破片 0、GC0 0）: Weapons 95.3・SweepRun 91.7・RunPatch 46.3・RunOverlaps 26.4・RunScan 6.2・RunFront 3.2・RenderBridges 2.3・SweepSetup 1.9・FighterSplit 1.6・RunMass 1.5・Snap 1.3・SnapFind 1.2・RunHold 1.1・SetupCandidates 1.0・Bepu 1.0・Control 0.9・RunCut 0.8・DriveFighter 0.4・ApplyControl 0.4・Perception 0.4・FighterStanding 0.3
- 種 1 の 8.65 s: **91.2**（破片 0、GC0 0）: Weapons 88.6・SweepRun 85.5・RunPatch 40.2・RunOverlaps 25.5・RunScan 8.6・RenderBridges 2.8・RunFront 2.6・SweepSetup 1.7・RunHold 1.1・Snap 1.1・FighterSplit 1.0・SnapFind 1.0・Bepu 0.9・SetupCandidates 0.9・RunMass 0.8・RunCut 0.7・Control 0.6・RenderParts 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 8.63 s: **68.1**（破片 0、GC0 0）: Weapons 65.8・SweepRun 63.3・RunPatch 27.1・RunOverlaps 21.4・RunScan 4.9・RunFront 2.0・RenderBridges 1.9・SweepSetup 1.7・RunHold 1.4・SetupCandidates 1.0・Bepu 0.9・RunCut 0.8・FighterSplit 0.7・Control 0.6・Snap 0.6・RunMass 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 8.62 s: **62.5**（破片 0、GC0 0）: Weapons 60.3・SweepRun 58.1・RunPatch 32.5・RunOverlaps 17.6・RenderBridges 2.4・RunFront 2.3・RunScan 2.2・SweepSetup 1.0・Snap 1.0・Bepu 1.0・SnapFind 0.8・Control 0.6・FighterSplit 0.5・SetupCandidates 0.5・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4・RunHold 0.4・FighterStanding 0.3
- 種 1 の 1.63 s: **39.6**（破片 0、GC0 0）: Weapons 37.4・SweepRun 34.1・RunPatch 15.3・RenderBridges 10.7・RunOverlaps 6.4・RunFront 5.9・RunScan 3.2・SweepSetup 1.8・RunMass 1.5・SetupCandidates 1.2・Snap 1.1・SnapFind 0.9・Control 0.7・FighterSplit 0.7・Bepu 0.7・RenderParts 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3・RunHold 0.3
- 種 1 の 15.93 s: **39.3**（破片 0、GC0 0）: Weapons 36.5・SweepRun 33.2・RunPatch 13.7・RunOverlaps 7.9・RunFront 5.1・RunScan 3.6・RenderBridges 2.3・SweepSetup 1.7・Control 1.2・Snap 1.2・RunMass 1.2・SnapFind 1.1・SetupCandidates 0.9・Bepu 0.8・Perception 0.7・FighterSplit 0.7・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 17.27 s: **35.1**（破片 1、GC0 0）: Weapons 33.2・SweepRun 24.8・RunScan 15.4・SweepSetup 6.9・WeaponClash 5.6・SetupCandidates 4.3・RunPatch 2.6・RenderBridges 2.5・RunOverlaps 2.5・RunFront 2.3・RunSeparate 1.2・Snap 1.1・SnapFind 1.0・Bepu 1.0・RenderParts 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 17.25 s: **34.5**（破片 1、GC0 0）: Weapons 32.4・SweepRun 24.7・RunScan 14.6・SweepSetup 6.1・WeaponClash 4.6・RunPatch 4.1・SetupCandidates 3.8・RunFront 2.8・RenderBridges 2.3・RunOverlaps 1.9・Snap 1.1・SnapFind 1.0・Bepu 0.9・Control 0.6・RunSeparate 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4
- 種 1 の 11.93 s: **33.4**（破片 0、GC0 0）: Weapons 31.1・SweepRun 28.2・RunPatch 12.9・RunOverlaps 8.0・RenderBridges 2.0・SweepSetup 1.6・RunFront 1.4・SetupCandidates 1.1・Bepu 1.0・RunScan 1.0・Snap 0.9・Control 0.8・SnapFind 0.8・RunHold 0.7・DriveFighter 0.4・RunCut 0.4・ApplyControl 0.4・FighterSplit 0.4・Perception 0.3・FighterStanding 0.3
- 種 1 の 15.92 s: **29.6**（破片 0、GC0 0）: Weapons 27.4・SweepRun 24.9・RunPatch 10.0・RunScan 5.8・RunOverlaps 5.7・RunFront 2.6・RenderBridges 2.2・SweepSetup 1.7・Bepu 1.0・SetupCandidates 0.9・Control 0.6・Snap 0.6・FighterSplit 0.5・SnapFind 0.5・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.4・FighterStanding 0.3

## perf vfc2（2026-11-29 10:20、DESKTOP-2403GU4）

種 2 × 最大 90 秒、4321 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 36.7 s。物理 110・判断 78。
チェックサム（計測あり）: 23e962c1df853daa / 計測なし: 23e962c1df853daa（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 7.00 | 5.43 | 17.40 | 35.90 | 96.09 | 5.4% | 56 / 1 |
| 描画の詰め（CPU） | 1.41 | 1.18 | 2.70 | 6.45 | 119.25 | | |
| 　うちボクセル（FillVoxels） | 1.33 | 1.11 | 2.62 | 6.37 | 94.87 | | |
| 飛んでいる破片の数（描画の粒） | 128 | 91 | 349 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.634 | 9.1% | 0.84 | 2.47 |
| 　Perception | 0.146 | 2.1% | 0.28 | 1.43 |
| 　BotRead | 0.045 | 0.6% | 0.11 | 0.68 |
| 　DriveFighter | 0.422 | 6.0% | 0.43 | 2.37 |
| 　ApplyControl | 0.410 | 5.9% | 0.42 | 1.14 |
| 　FighterStamina | 0.060 | 0.9% | 0.06 | 0.79 |
| 　FighterStanding | 0.307 | 4.4% | 0.31 | 0.41 |
| 　FighterDown | 0.000 | 0.0% | 0.00 | 0.04 |
| 　ControlTail | 0.011 | 0.2% | 0.01 | 0.06 |
| PreBepu | 0.023 | 0.3% | 0.02 | 0.08 |
| 　Remember | 0.011 | 0.2% | 0.01 | 0.06 |
| Bepu | 1.042 | 14.9% | 1.04 | 1.56 |
| CanvasImpacts | 0.008 | 0.1% | 0.01 | 0.38 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.02 |
| Weapons | 5.179 | 74.0% | 47.80 | 93.70 |
| 　MayTouch | 0.054 | 0.8% | 0.06 | 0.11 |
| 　SweepSetup | 1.331 | 19.0% | 2.34 | 7.04 |
| 　SetupRelative | 0.069 | 1.0% | 0.09 | 0.26 |
| 　SetupFar | 0.044 | 0.6% | 0.07 | 0.23 |
| 　SetupCandidates | 0.783 | 11.2% | 1.33 | 4.83 |
| 　SweepRun | 3.393 | 48.5% | 44.21 | 90.56 |
| 　RunScan | 1.648 | 23.6% | 6.74 | 22.27 |
| 　RunFront | 0.481 | 6.9% | 2.60 | 5.95 |
| 　RunOverlaps | 0.343 | 4.9% | 11.82 | 24.59 |
| 　RunPatch | 0.740 | 10.6% | 19.96 | 42.77 |
| 　RunHold | 0.008 | 0.1% | 0.35 | 1.83 |
| 　RunCrush | 0.020 | 0.3% | 0.01 | 0.82 |
| 　RunCut | 0.006 | 0.1% | 0.25 | 1.08 |
| 　RunSeparate | 0.053 | 0.8% | 0.09 | 2.09 |
| 　RunMass | 0.030 | 0.4% | 0.61 | 1.59 |
| 　Snap | 0.267 | 3.8% | 0.95 | 2.23 |
| 　SnapStiffness | 0.033 | 0.5% | 0.12 | 0.35 |
| 　SnapFind | 0.233 | 3.3% | 0.83 | 1.95 |
| 　Bend | 0.011 | 0.2% | 0.02 | 1.09 |
| 　Cut | 0.022 | 0.3% | 0.09 | 0.47 |
| 　Debris | 0.001 | 0.0% | 0.03 | 0.13 |
| 　WeaponClash | 0.172 | 2.5% | 0.29 | 7.30 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.14 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.02 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.23 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.01 |
| FighterSplit | 0.049 | 0.7% | 0.79 | 6.56 |
| After | 0.003 | 0.0% | 0.01 | 0.06 |
| PostStep | 0.046 | 0.7% | 0.06 | 1.99 |
| 　PostDebris | 0.031 | 0.4% | 0.06 | 0.26 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.03 |
| 　PostRound | 0.015 | 0.2% | 0.00 | 1.94 |
| 　RenderParts | 0.209 | 3.0% | 0.32 | 12.68 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.113 | 15.9% | 2.46 | 74.96 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 21 / 35、Candidates 21997 / 45976、ScanSamples 166 / 653、ChunksTested 5837 / 48844、BridgeCells 0 / 0、FilledRebuildCells 111 / 0、BeamRebuildCells 374 / 342

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 9.65 s: **96.1**（破片 0、GC0 0）: Weapons 93.7・SweepRun 90.6・RunPatch 42.8・RunOverlaps 24.6・RunScan 6.9・RunFront 2.8・RenderBridges 2.5・RunHold 1.8・SweepSetup 1.8・Snap 1.1・RunCut 1.1・FighterSplit 1.0・RunMass 1.0・SnapFind 1.0・SetupCandidates 0.9・Bepu 0.7・Control 0.6・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 9.63 s: **82.0**（破片 0、GC0 0）: Weapons 79.7・SweepRun 77.0・RunPatch 32.3・RunOverlaps 22.3・RunScan 8.6・RenderBridges 2.5・RunFront 2.2・RunHold 1.8・SweepSetup 1.8・RunCut 1.1・SetupCandidates 1.0・FighterSplit 0.9・Bepu 0.7・Snap 0.7・RunMass 0.7・SnapFind 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 9.67 s: **76.7**（破片 0、GC0 0）: Weapons 74.0・SweepRun 70.9・RunPatch 37.5・RunOverlaps 17.9・RunScan 6.0・RenderBridges 2.9・RunFront 2.2・SweepSetup 1.9・FighterSplit 1.3・SetupCandidates 1.1・Snap 1.0・SnapFind 0.9・RunHold 0.8・Bepu 0.7・RunMass 0.6・Control 0.6・RunCut 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 30.80 s: **70.7**（破片 1、GC0 0）: Weapons 67.3・SweepRun 62.4・RunPatch 24.9・RunOverlaps 17.2・RunScan 9.8・RunFront 4.0・SweepSetup 2.9・RenderBridges 2.4・SetupCandidates 1.8・Snap 1.5・RunMass 1.5・SnapFind 1.3・Bepu 1.3・Control 1.2・RunHold 0.8・FighterSplit 0.8・Perception 0.8・RunCut 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 30.83 s: **67.1**（破片 1、GC0 0）: Weapons 63.6・SweepRun 59.3・RunPatch 28.0・RunOverlaps 18.1・RunFront 4.4・RunScan 3.4・RenderBridges 2.7・SweepSetup 2.2・Snap 1.7・RunMass 1.5・SnapFind 1.5・Control 1.2・SetupCandidates 1.2・Bepu 1.2・FighterSplit 0.9・Perception 0.8・RenderParts 0.6・RunHold 0.6・RunCut 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterStanding 0.3・WeaponClash 0.3・Cut 0.3
- 種 2 の 30.82 s: **66.7**（破片 1、GC0 0）: Weapons 63.2・SweepRun 58.9・RunPatch 29.0・RunOverlaps 16.5・RunFront 5.0・RunScan 3.3・RenderBridges 2.5・SweepSetup 2.0・Snap 1.9・SnapFind 1.6・RunMass 1.5・Bepu 1.2・Control 1.2・SetupCandidates 1.1・FighterSplit 0.9・Perception 0.8・RunHold 0.5・DriveFighter 0.4・ApplyControl 0.4・RunCut 0.4・FighterStanding 0.3
- 種 2 の 30.78 s: **64.4**（破片 1、GC0 1）: Weapons 61.7・SweepRun 57.2・RunPatch 22.7・RunOverlaps 15.7・RunScan 11.9・RunFront 3.7・SweepSetup 3.0・RenderBridges 1.8・SetupCandidates 1.3・Snap 1.1・Bepu 1.1・SnapFind 1.0・Control 0.8・RunMass 0.7・FighterSplit 0.7・RenderParts 0.5・DriveFighter 0.4・ApplyControl 0.4・RunHold 0.3・FighterStanding 0.3・Perception 0.3
- 種 2 の 30.85 s: **63.3**（破片 1、GC0 0）: Weapons 59.6・SweepRun 55.4・RunPatch 26.3・RunOverlaps 16.4・RunFront 4.3・RunScan 3.6・RenderBridges 2.4・SweepSetup 2.2・Snap 1.6・RunMass 1.6・SnapFind 1.4・Control 1.3・SetupCandidates 1.2・Bepu 1.1・FighterSplit 1.0・Perception 0.8・RenderParts 0.8・RunHold 0.5・WeaponClash 0.5・DriveFighter 0.5・ApplyControl 0.4・RunCut 0.4・FighterStanding 0.3
- 種 2 の 30.87 s: **62.6**（破片 1、GC0 0）: Weapons 58.4・SweepRun 54.2・RunPatch 23.9・RunOverlaps 14.4・RunScan 4.9・RunFront 3.7・RenderBridges 3.6・SweepSetup 2.4・FighterSplit 1.8・Snap 1.4・SetupCandidates 1.3・SnapFind 1.3・RunHold 1.1・Control 1.1・Bepu 1.1・RunMass 1.1・RunCut 0.7・WeaponClash 0.7・Perception 0.6・RenderParts 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 2 の 9.62 s: **61.3**（破片 0、GC0 0）: Weapons 59.1・SweepRun 57.4・RunPatch 24.8・RunOverlaps 18.0・RunScan 7.3・RenderBridges 1.8・RunFront 1.7・SweepSetup 1.0・RunHold 0.9・Bepu 0.8・FighterSplit 0.8・Control 0.6・RunMass 0.6・RunCut 0.5・SetupCandidates 0.5・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3

