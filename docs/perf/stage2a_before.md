## perf fist（2026-11-29 09:33、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 14.1 s。物理 109・判断 78。
チェックサム（計測あり）: 315bf1a8bcfefa4a / 計測なし: 315bf1a8bcfefa4a（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.50 | 3.13 | 6.84 | 8.12 | 9.02 | 0.0% | 15 / 1 |
| 描画の詰め（CPU） | 2.27 | 2.08 | 3.25 | 7.68 | 128.52 | | |
| 　うちボクセル（FillVoxels） | 2.24 | 2.07 | 3.21 | 7.64 | 103.30 | | |
| 飛んでいる破片の数（描画の粒） | 7 | 2 | 36 | 39 | 40 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.650 | 18.6% | 1.10 | 4.43 |
| 　Perception | 0.103 | 3.0% | 0.33 | 0.83 |
| 　BotRead | 0.107 | 3.0% | 0.15 | 0.63 |
| 　BotPerceive | 0.048 | 1.4% | 0.09 | 0.56 |
| 　BotRead2 | 0.009 | 0.3% | 0.01 | 0.03 |
| 　BotChoose | 0.005 | 0.2% | 0.01 | 0.06 |
| 　BotExecute | 0.009 | 0.3% | 0.01 | 0.06 |
| 　DriveFighter | 0.427 | 12.2% | 0.60 | 4.20 |
| 　ApplyControl | 0.420 | 12.0% | 0.59 | 4.18 |
| 　FighterStamina | 0.067 | 1.9% | 0.22 | 3.81 |
| 　FighterStanding | 0.313 | 8.9% | 0.33 | 0.41 |
| 　ControlTail | 0.011 | 0.3% | 0.01 | 0.03 |
| PreBepu | 0.018 | 0.5% | 0.02 | 0.08 |
| 　Remember | 0.009 | 0.3% | 0.01 | 0.07 |
| Bepu | 0.761 | 21.7% | 0.92 | 1.29 |
| CanvasImpacts | 0.010 | 0.3% | 0.01 | 0.06 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.03 |
| Weapons | 2.031 | 58.0% | 6.34 | 7.17 |
| 　MayTouch | 0.022 | 0.6% | 0.02 | 0.08 |
| 　SweepSetup | 0.677 | 19.3% | 1.80 | 2.79 |
| 　SetupRelative | 0.017 | 0.5% | 0.03 | 0.07 |
| 　SetupFar | 0.025 | 0.7% | 0.05 | 0.10 |
| 　SetupCandidates | 0.392 | 11.2% | 0.99 | 1.88 |
| 　SweepRun | 0.698 | 19.9% | 3.46 | 4.29 |
| 　RunScan | 0.330 | 9.4% | 1.30 | 2.65 |
| 　RunFront | 0.238 | 6.8% | 1.47 | 2.11 |
| 　RunOverlaps | 0.002 | 0.1% | 0.02 | 1.07 |
| 　RunPatch | 0.066 | 1.9% | 0.35 | 1.35 |
| 　RunHold | 0.000 | 0.0% | 0.00 | 0.05 |
| 　RunCrush | 0.019 | 0.5% | 0.12 | 1.47 |
| 　RunCut | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RunSeparate | 0.027 | 0.8% | 0.13 | 0.81 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.21 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.02 |
| 　Bend | 0.007 | 0.2% | 0.05 | 0.44 |
| 　Cut | 0.055 | 1.6% | 0.36 | 2.31 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.11 |
| 　WeaponClash | 0.457 | 13.0% | 0.67 | 2.86 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.05 |
| 　ClashPush | 0.194 | 5.5% | 0.24 | 0.73 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.01 |
| FighterSplit | 0.013 | 0.4% | 0.02 | 2.62 |
| After | 0.005 | 0.1% | 0.00 | 0.02 |
| PostStep | 0.004 | 0.1% | 0.01 | 0.06 |
| 　PostDebris | 0.002 | 0.1% | 0.00 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RenderParts | 0.328 | 9.4% | 0.62 | 12.55 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.904 | 54.4% | 1.97 | 82.45 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 44、Candidates 13445 / 40975、ScanSamples 63 / 192、ChunksTested 932 / 3723、BridgeCells 0 / 0、FilledRebuildCells 4 / 0、BeamRebuildCells 18 / 204

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.95 s: **9.0**（破片 0、GC0 1）: Control 4.4・DriveFighter 4.2・ApplyControl 4.2・FighterStamina 3.8・Weapons 3.7・SweepSetup 1.4・SweepRun 1.4・RenderBridges 1.3・WeaponClash 1.3・SetupCandidates 0.9・Bepu 0.8・RunScan 0.7・RunFront 0.4・FighterStanding 0.3・ClashPush 0.3
- 種 1 の 14.80 s: **8.8**（破片 0、GC0 0）: Weapons 6.9・SweepRun 3.7・RenderBridges 3.0・RunScan 2.2・SweepSetup 2.0・RenderParts 1.5・WeaponClash 1.2・Bepu 0.9・SetupCandidates 0.9・RunFront 0.8・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・ClashPush 0.4・FighterStanding 0.3
- 種 1 の 30.92 s: **8.8**（破片 0、GC0 0）: Weapons 7.2・SweepRun 4.0・RenderBridges 2.0・SweepSetup 1.7・RunFront 1.6・RunPatch 1.1・SetupCandidates 1.0・RenderParts 1.0・Bepu 0.9・RunScan 0.7・Control 0.7・Bend 0.4・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 29.58 s: **8.7**（破片 0、GC0 0）: Weapons 7.0・SweepRun 4.2・RunScan 2.5・RenderBridges 1.8・SweepSetup 1.5・RunFront 1.3・WeaponClash 1.2・Bepu 0.8・Control 0.8・RenderParts 0.7・SetupCandidates 0.7・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4・ClashPush 0.3・FighterStanding 0.3
- 種 1 の 31.15 s: **8.6**（破片 0、GC0 0）: Weapons 6.5・SweepRun 3.8・SweepSetup 1.8・RunFront 1.6・RenderBridges 1.6・RunScan 1.5・Control 1.2・SetupCandidates 0.9・Bepu 0.9・Perception 0.6・WeaponClash 0.6・DriveFighter 0.4・ApplyControl 0.4・RunPatch 0.4・FighterStanding 0.3
- 種 1 の 8.98 s: **8.6**（破片 0、GC0 0）: Weapons 6.8・SweepRun 3.8・RenderBridges 2.0・RunScan 1.6・WeaponClash 1.6・SweepSetup 1.6・RunFront 1.5・Bepu 1.0・Control 0.8・SetupCandidates 0.7・RenderParts 0.6・ClashPush 0.5・DriveFighter 0.4・ApplyControl 0.4・RunPatch 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 31.17 s: **8.6**（破片 0、GC0 0）: Weapons 6.5・SweepRun 3.8・RenderBridges 1.9・RunFront 1.8・SweepSetup 1.7・RunScan 1.3・Control 1.2・SetupCandidates 1.0・Bepu 0.8・Perception 0.6・RenderParts 0.6・WeaponClash 0.5・DriveFighter 0.4・ApplyControl 0.4・RunPatch 0.4・FighterStanding 0.3・Cut 0.3
- 種 1 の 31.00 s: **8.6**（破片 0、GC0 0）: Weapons 7.0・SweepRun 3.4・SweepSetup 2.4・RenderBridges 2.0・RunFront 1.8・SetupCandidates 1.5・RunScan 0.9・Bepu 0.9・Control 0.6・Cut 0.5・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.4・RunPatch 0.3・FighterStanding 0.3
- 種 1 の 8.95 s: **8.5**（破片 0、GC0 0）: Weapons 6.2・SweepRun 3.2・RenderBridges 2.2・SweepSetup 2.0・RunScan 1.3・RunFront 1.3・Bepu 1.1・Control 1.1・WeaponClash 1.1・SetupCandidates 1.0・RenderParts 0.6・BotRead 0.5・DriveFighter 0.5・ApplyControl 0.4・BotPerceive 0.4・ClashPush 0.3・FighterStanding 0.3
- 種 1 の 23.30 s: **8.5**（破片 0、GC0 0）: Weapons 6.1・SweepRun 3.3・RenderBridges 2.2・SweepSetup 1.6・RunFront 1.4・Control 1.4・Bepu 0.9・RunScan 0.9・SetupCandidates 0.9・Perception 0.8・RenderParts 0.6・WeaponClash 0.5・DriveFighter 0.5・ApplyControl 0.5・RunPatch 0.4・Cut 0.4・FighterStanding 0.4・ClashPush 0.3

## perf fist（2026-11-29 09:33、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.1 s。物理 109・判断 78。
チェックサム（計測あり）: 35b0adfb165b657a / 計測なし: 35b0adfb165b657a（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.65 | 2.06 | 5.46 | 6.86 | 125.14 | 0.1% | 13 / 1 |
| 描画の詰め（CPU） | 1.49 | 1.03 | 3.21 | 7.82 | 122.06 | | |
| 　うちボクセル（FillVoxels） | 1.46 | 1.01 | 3.18 | 7.78 | 96.30 | | |
| 飛んでいる破片の数（描画の粒） | 3 | 0 | 16 | 22 | 22 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.593 | 22.4% | 0.81 | 1.79 |
| 　Perception | 0.059 | 2.2% | 0.09 | 0.45 |
| 　BotRead | 0.083 | 3.1% | 0.27 | 0.64 |
| 　BotPerceive | 0.041 | 1.6% | 0.19 | 0.56 |
| 　BotRead2 | 0.005 | 0.2% | 0.01 | 0.06 |
| 　BotChoose | 0.003 | 0.1% | 0.01 | 0.14 |
| 　BotExecute | 0.005 | 0.2% | 0.01 | 0.06 |
| 　DriveFighter | 0.437 | 16.5% | 0.44 | 1.72 |
| 　ApplyControl | 0.429 | 16.2% | 0.43 | 1.70 |
| 　FighterStamina | 0.062 | 2.3% | 0.07 | 1.26 |
| 　FighterStanding | 0.235 | 8.9% | 0.31 | 0.38 |
| 　FighterDown | 0.091 | 3.4% | 0.01 | 0.25 |
| 　ControlTail | 0.011 | 0.4% | 0.01 | 0.06 |
| PreBepu | 0.019 | 0.7% | 0.02 | 0.08 |
| 　Remember | 0.010 | 0.4% | 0.01 | 0.06 |
| Bepu | 0.943 | 35.6% | 1.08 | 1.46 |
| CanvasImpacts | 0.011 | 0.4% | 0.01 | 1.41 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.02 |
| Weapons | 1.002 | 37.8% | 6.09 | 18.94 |
| 　MayTouch | 0.022 | 0.8% | 0.02 | 0.09 |
| 　SweepSetup | 0.261 | 9.8% | 1.46 | 2.21 |
| 　SetupRelative | 0.006 | 0.2% | 0.03 | 0.05 |
| 　SetupFar | 0.009 | 0.4% | 0.05 | 0.11 |
| 　SetupCandidates | 0.152 | 5.8% | 0.81 | 1.42 |
| 　SweepRun | 0.240 | 9.1% | 2.69 | 5.60 |
| 　RunScan | 0.128 | 4.8% | 1.18 | 3.00 |
| 　RunFront | 0.071 | 2.7% | 0.79 | 1.80 |
| 　RunOverlaps | 0.001 | 0.0% | 0.05 | 0.37 |
| 　RunPatch | 0.019 | 0.7% | 0.24 | 0.54 |
| 　RunHold | 0.000 | 0.0% | 0.00 | 0.05 |
| 　RunCrush | 0.008 | 0.3% | 0.29 | 5.12 |
| 　RunCut | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RunSeparate | 0.008 | 0.3% | 0.08 | 0.16 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.23 |
| 　Bend | 0.010 | 0.4% | 0.67 | 14.80 |
| 　Cut | 0.019 | 0.7% | 0.27 | 0.54 |
| 　Debris | 0.000 | 0.0% | 0.01 | 0.11 |
| 　WeaponClash | 0.184 | 6.9% | 1.06 | 2.48 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.06 |
| 　ClashPush | 0.084 | 3.2% | 0.42 | 0.69 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.06 |
| FighterSplit | 0.013 | 0.5% | 0.03 | 1.56 |
| After | 0.004 | 0.2% | 0.01 | 0.02 |
| PostStep | 0.054 | 2.0% | 5.13 | 122.98 |
| 　PostDebris | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.051 | 1.9% | 5.12 | 122.97 |
| 　RenderParts | 0.232 | 8.7% | 0.79 | 12.65 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.221 | 46.1% | 2.85 | 79.58 |
| （枠の外） | 0.004 | 0.2% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 6 / 34、Candidates 5092 / 31486、ScanSamples 27 / 242、ChunksTested 362 / 3494、BridgeCells 0 / 0、FilledRebuildCells 10 / 0、BeamRebuildCells 19 / 530

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 36.28 s: **125.1**（破片 0、GC0 2）: PostStep 123.0・PostRound 123.0・RenderBridges 14.3・Bepu 1.1・RenderParts 0.9・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・Weapons 0.4
- 種 2 の 2.15 s: **20.5**（破片 0、GC0 0）: Weapons 18.9・Bend 14.8・RenderBridges 2.0・SweepRun 1.8・WeaponClash 1.3・SweepSetup 1.3・RunScan 0.9・Bepu 0.9・SetupCandidates 0.6・Control 0.6・RunFront 0.6・DriveFighter 0.4・ApplyControl 0.4・ClashPush 0.3・FighterStanding 0.3
- 種 2 の 2.83 s: **10.3**（破片 0、GC0 2）: Weapons 8.5・SweepRun 2.6・RenderBridges 2.2・RunScan 1.7・SweepSetup 1.2・RenderParts 1.2・Bepu 1.0・SetupCandidates 0.7・Control 0.7・RunFront 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.3・FighterStanding 0.3・WeaponClash 0.3
- 種 2 の 11.17 s: **9.2**（破片 0、GC0 0）: Weapons 7.5・SweepRun 4.1・RenderBridges 2.8・RunScan 2.4・SweepSetup 1.9・WeaponClash 1.5・RenderParts 1.3・SetupCandidates 1.0・Bepu 0.9・RunFront 0.7・Control 0.7・ClashPush 0.5・RunPatch 0.5・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・FighterStanding 0.3
- 種 2 の 39.50 s: **8.8**（破片 0、GC0 1）: Weapons 7.2・SweepRun 5.6・RunCrush 5.1・RenderBridges 2.4・SweepSetup 0.9・Bepu 0.9・RenderParts 0.8・Control 0.7・WeaponClash 0.5・SetupCandidates 0.5・DriveFighter 0.4・ApplyControl 0.4・RunScan 0.3・FighterStanding 0.3
- 種 2 の 4.08 s: **8.5**（破片 0、GC0 0）: Weapons 6.3・RenderBridges 3.7・SweepRun 3.4・SweepSetup 1.4・Bepu 1.2・RunScan 1.2・RunFront 1.1・RenderParts 0.9・SetupCandidates 0.7・Control 0.7・Cut 0.5・DriveFighter 0.5・ApplyControl 0.4・RunPatch 0.4・WeaponClash 0.4・FighterStanding 0.3・ClashPush 0.3・RunOverlaps 0.3
- 種 2 の 6.73 s: **8.5**（破片 0、GC0 0）: Weapons 6.0・SweepRun 3.1・RenderBridges 2.4・SweepSetup 1.4・RunFront 1.4・WeaponClash 1.4・Control 1.2・Bepu 1.2・RunScan 0.8・SetupCandidates 0.7・RenderParts 0.7・BotRead 0.6・ClashPush 0.6・BotPerceive 0.6・RunPatch 0.5・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・FighterStanding 0.3
- 種 2 の 6.75 s: **8.2**（破片 0、GC0 0）: Weapons 5.8・SweepRun 3.1・RenderBridges 2.2・RunFront 1.4・WeaponClash 1.3・SweepSetup 1.2・Bepu 1.2・Control 1.1・RenderParts 1.0・RunScan 1.0・ClashPush 0.6・SetupCandidates 0.6・BotRead 0.5・DriveFighter 0.4・ApplyControl 0.4・BotPerceive 0.4・RunPatch 0.4・FighterStanding 0.3
- 種 2 の 6.77 s: **7.9**（破片 0、GC0 0）: Weapons 5.5・SweepRun 2.8・RenderBridges 2.1・RunFront 1.4・SweepSetup 1.2・Control 1.2・WeaponClash 1.2・Bepu 1.2・RunScan 0.7・SetupCandidates 0.7・RenderParts 0.7・BotRead 0.6・ClashPush 0.6・BotPerceive 0.6・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・FighterStanding 0.3・RunPatch 0.3
- 種 2 の 39.18 s: **7.9**（破片 0、GC0 0）: Weapons 5.6・SweepRun 2.3・RenderBridges 2.2・SweepSetup 2.2・WeaponClash 1.6・RunScan 1.6・SetupCandidates 1.3・Bepu 1.2・Control 1.0・ClashPush 0.6・RenderParts 0.6・RunFront 0.5・DriveFighter 0.4・ApplyControl 0.4・BotRead 0.4・FighterStanding 0.3・BotPerceive 0.3

## perf vfc2（2026-11-29 09:34、DESKTOP-2403GU4）

種 1 × 最大 90 秒、1913 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.9 s。物理 109・判断 78。
チェックサム（計測あり）: 604e2b298d343cb8 / 計測なし: 604e2b298d343cb8（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 11.44 | 7.72 | 31.32 | 51.46 | 105.69 | 21.5% | 31 / 1 |
| 描画の詰め（CPU） | 1.91 | 1.48 | 3.45 | 7.25 | 119.56 | | |
| 　うちボクセル（FillVoxels） | 1.78 | 1.38 | 3.24 | 7.14 | 94.49 | | |
| 飛んでいる破片の数（描画の粒） | 303 | 233 | 776 | 865 | 916 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.668 | 5.8% | 0.76 | 1.69 |
| 　Perception | 0.173 | 1.5% | 0.26 | 1.10 |
| 　BotRead | 0.045 | 0.4% | 0.02 | 0.68 |
| 　DriveFighter | 0.437 | 3.8% | 0.47 | 1.44 |
| 　ApplyControl | 0.427 | 3.7% | 0.45 | 1.43 |
| 　FighterStamina | 0.065 | 0.6% | 0.07 | 1.03 |
| 　FighterStanding | 0.283 | 2.5% | 0.22 | 0.40 |
| 　FighterDown | 0.036 | 0.3% | 0.12 | 0.24 |
| 　ControlTail | 0.012 | 0.1% | 0.01 | 0.03 |
| PreBepu | 0.023 | 0.2% | 0.02 | 0.07 |
| 　Remember | 0.011 | 0.1% | 0.01 | 0.05 |
| Bepu | 1.086 | 9.5% | 1.32 | 1.89 |
| CanvasImpacts | 0.011 | 0.1% | 0.02 | 0.53 |
| FistHits | 0.003 | 0.0% | 0.00 | 0.03 |
| Weapons | 9.461 | 82.7% | 66.20 | 102.84 |
| 　MayTouch | 0.057 | 0.5% | 0.06 | 0.13 |
| 　SweepSetup | 2.016 | 17.6% | 3.98 | 7.93 |
| 　SetupRelative | 0.070 | 0.6% | 0.12 | 0.25 |
| 　SetupFar | 0.053 | 0.5% | 0.09 | 0.22 |
| 　SetupCandidates | 1.218 | 10.6% | 2.34 | 5.50 |
| 　SweepRun | 6.778 | 59.2% | 60.39 | 99.30 |
| 　RunScan | 2.465 | 21.5% | 7.64 | 22.27 |
| 　RunFront | 1.053 | 9.2% | 3.68 | 7.62 |
| 　RunOverlaps | 0.868 | 7.6% | 16.21 | 28.79 |
| 　RunPatch | 1.914 | 16.7% | 27.84 | 48.54 |
| 　RunHold | 0.028 | 0.2% | 0.70 | 1.58 |
| 　RunCrush | 0.052 | 0.5% | 0.05 | 0.66 |
| 　RunCut | 0.021 | 0.2% | 0.46 | 1.04 |
| 　RunSeparate | 0.130 | 1.1% | 0.29 | 2.02 |
| 　RunMass | 0.075 | 0.7% | 0.55 | 1.45 |
| 　Snap | 0.431 | 3.8% | 1.25 | 3.91 |
| 　SnapStiffness | 0.055 | 0.5% | 0.16 | 0.98 |
| 　SnapFind | 0.374 | 3.3% | 1.09 | 2.92 |
| 　Bend | 0.038 | 0.3% | 0.22 | 1.24 |
| 　Cut | 0.031 | 0.3% | 0.14 | 0.73 |
| 　Debris | 0.004 | 0.0% | 0.04 | 0.71 |
| 　WeaponClash | 0.090 | 0.8% | 0.63 | 8.76 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.05 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.02 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.59 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.02 |
| FighterSplit | 0.099 | 0.9% | 0.83 | 4.43 |
| After | 0.005 | 0.0% | 0.01 | 0.06 |
| PostStep | 0.077 | 0.7% | 0.16 | 0.26 |
| 　PostDebris | 0.076 | 0.7% | 0.16 | 0.26 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.02 |
| 　RenderParts | 0.223 | 1.9% | 0.37 | 12.84 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.01 |
| 　RenderBridges | 1.541 | 13.5% | 2.77 | 74.32 |
| （枠の外） | 0.005 | 0.0% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 31 / 66、Candidates 35421 / 76785、ScanSamples 244 / 923、ChunksTested 9285 / 59792、BridgeCells 0 / 0、FilledRebuildCells 926 / 273、BeamRebuildCells 2608 / 6768

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.72 s: **105.7**（破片 0、GC0 0）: Weapons 102.8・SweepRun 99.3・RunPatch 48.5・RunOverlaps 28.8・RunScan 7.4・RunFront 3.3・RenderBridges 2.4・SweepSetup 1.8・RunHold 1.5・Snap 1.4・RunMass 1.3・SnapFind 1.2・FighterSplit 1.1・RunCut 1.0・Bepu 1.0・SetupCandidates 0.9・Control 0.7・RenderParts 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 31.65 s: **98.4**（破片 1、GC0 0）: Weapons 93.9・SweepRun 86.1・RunPatch 38.7・RunOverlaps 19.7・RunScan 14.1・SweepSetup 5.3・RunFront 4.5・RenderBridges 4.1・SetupCandidates 3.1・WeaponClash 2.3・Bepu 1.9・Snap 1.7・RunHold 1.5・FighterSplit 1.5・SnapFind 1.5・RunCut 0.9・RunMass 0.9・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・RenderParts 0.5・Bend 0.4・Cut 0.3
- 種 1 の 29.78 s: **83.9**（破片 1、GC0 0）: Weapons 81.0・SweepRun 75.8・RunPatch 39.0・RunOverlaps 25.5・RunFront 4.1・SweepSetup 3.2・RenderBridges 2.7・RunScan 2.6・SetupCandidates 1.8・Snap 1.3・Bepu 1.3・SnapFind 1.2・Control 0.8・RunHold 0.7・FighterSplit 0.5・DriveFighter 0.5・ApplyControl 0.5・RunMass 0.4・RunCut 0.4・Perception 0.3
- 種 1 の 31.63 s: **83.1**（破片 1、GC0 0）: Weapons 79.7・SweepRun 70.7・RunPatch 28.1・RunScan 22.3・RunOverlaps 12.2・WeaponClash 8.8・SweepSetup 5.9・RunFront 4.3・SetupCandidates 3.5・RenderBridges 3.2・Snap 1.9・Bepu 1.7・SnapFind 1.6・Control 0.9・FighterSplit 0.7・Bend 0.6・RunMass 0.5・DriveFighter 0.5・ApplyControl 0.5・RunHold 0.5・RunSeparate 0.4・Perception 0.4
- 種 1 の 29.85 s: **78.1**（破片 1、GC0 0）: Weapons 75.0・SweepRun 66.4・RunPatch 32.5・RunOverlaps 16.4・RunScan 8.7・SweepSetup 6.6・RunFront 4.9・SetupCandidates 4.3・RenderBridges 2.7・Bepu 1.5・Snap 1.5・SnapFind 1.3・Control 0.8・FighterSplit 0.6・RenderParts 0.6・RunSeparate 0.5・RunMass 0.5・DriveFighter 0.5・RunHold 0.5・ApplyControl 0.5・RunCut 0.3
- 種 1 の 8.68 s: **73.5**（破片 0、GC0 0）: Weapons 71.1・SweepRun 68.9・RunPatch 38.1・RunOverlaps 21.3・RunFront 2.4・RenderBridges 2.2・RunScan 1.7・Bepu 1.0・SweepSetup 1.0・Snap 1.0・SnapFind 0.8・RunHold 0.8・FighterSplit 0.7・Control 0.6・RunMass 0.6・RunCut 0.5・DriveFighter 0.4・ApplyControl 0.4・SetupCandidates 0.4・FighterStanding 0.3
- 種 1 の 29.88 s: **72.0**（破片 1、GC0 0）: Weapons 68.5・SweepRun 57.7・RunPatch 25.2・RunOverlaps 13.0・RunFront 7.6・SweepSetup 6.9・RunScan 6.7・SetupCandidates 4.4・RenderBridges 4.3・Snap 2.2・SnapFind 1.9・Bepu 1.5・Bend 1.1・FighterSplit 0.9・Control 0.8・RunSeparate 0.7・RunMass 0.7・RunHold 0.6・DriveFighter 0.5・ApplyControl 0.5・RunCut 0.4・Cut 0.4・Perception 0.3・RenderParts 0.3
- 種 1 の 29.87 s: **70.8**（破片 1、GC0 1）: Weapons 67.3・SweepRun 56.7・RunPatch 24.6・RunOverlaps 12.2・SweepSetup 7.6・RunScan 6.9・RunFront 6.3・SetupCandidates 4.5・RenderBridges 4.3・Snap 2.0・SnapFind 1.8・Bepu 1.5・RunHold 1.0・Control 0.9・FighterSplit 0.9・RunSeparate 0.9・RunMass 0.7・RunCut 0.6・Bend 0.5・DriveFighter 0.5・ApplyControl 0.5・Perception 0.4・RenderParts 0.3
- 種 1 の 8.70 s: **69.6**（破片 0、GC0 0）: Weapons 67.2・SweepRun 64.7・RunPatch 26.7・RunOverlaps 21.3・RunScan 6.3・RenderBridges 2.1・RunFront 2.0・SweepSetup 1.7・RunHold 1.4・SetupCandidates 0.9・Bepu 0.9・RunCut 0.9・FighterSplit 0.7・Control 0.6・Snap 0.6・RenderParts 0.6・RunMass 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 1 の 15.07 s: **68.5**（破片 1、GC0 0）: Weapons 65.8・SweepRun 62.6・RunPatch 29.8・RunOverlaps 17.3・RunScan 9.6・RenderBridges 2.8・SweepSetup 2.2・RunFront 2.1・SetupCandidates 1.2・Bepu 0.9・FighterSplit 0.8・Snap 0.8・SnapFind 0.7・RunMass 0.6・Control 0.6・RunHold 0.5・DriveFighter 0.5・ApplyControl 0.4・RunCut 0.4・FighterStanding 0.3

## perf vfc2（2026-11-29 09:36、DESKTOP-2403GU4）

種 2 × 最大 90 秒、5400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 60.2 s。物理 109・判断 78。
チェックサム（計測あり）: ce8f2a8960063b1 / 計測なし: ce8f2a8960063b1（一致）

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 9.88 | 7.69 | 23.35 | 41.84 | 96.78 | 10.1% | 94 / 1 |
| 描画の詰め（CPU） | 1.19 | 0.96 | 2.55 | 6.71 | 122.70 | | |
| 　うちボクセル（FillVoxels） | 1.11 | 0.89 | 2.37 | 6.60 | 96.84 | | |
| 飛んでいる破片の数（描画の粒） | 125 | 0 | 710 | 1076 | 1185 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.668 | 6.8% | 0.59 | 10.76 |
| 　Perception | 0.153 | 1.5% | 0.15 | 1.28 |
| 　BotRead | 0.045 | 0.5% | 0.05 | 9.95 |
| 　BotPerceive | 0.006 | 0.1% | 0.00 | 0.85 |
| 　DriveFighter | 0.442 | 4.5% | 0.37 | 3.41 |
| 　ApplyControl | 0.418 | 4.2% | 0.36 | 1.05 |
| 　FighterStamina | 0.069 | 0.7% | 0.07 | 0.69 |
| 　FighterStanding | 0.147 | 1.5% | 0.19 | 0.43 |
| 　FighterDown | 0.157 | 1.6% | 0.06 | 0.41 |
| 　ControlTail | 0.019 | 0.2% | 0.01 | 0.15 |
| PreBepu | 0.028 | 0.3% | 0.03 | 0.81 |
| 　Remember | 0.014 | 0.1% | 0.01 | 0.07 |
| Bepu | 1.677 | 17.0% | 1.73 | 3.77 |
| CanvasImpacts | 0.014 | 0.1% | 0.02 | 0.57 |
| FistHits | 0.007 | 0.1% | 0.01 | 0.07 |
| Weapons | 7.023 | 71.1% | 53.03 | 93.32 |
| 　MayTouch | 0.110 | 1.1% | 0.09 | 0.22 |
| 　SweepSetup | 2.382 | 24.1% | 4.35 | 8.42 |
| 　SetupRelative | 0.083 | 0.8% | 0.13 | 0.30 |
| 　SetupFar | 0.066 | 0.7% | 0.11 | 0.19 |
| 　SetupCandidates | 1.446 | 14.6% | 2.66 | 5.84 |
| 　SweepRun | 4.177 | 42.3% | 46.88 | 87.57 |
| 　RunScan | 1.743 | 17.6% | 5.16 | 19.99 |
| 　RunFront | 0.844 | 8.5% | 3.67 | 7.12 |
| 　RunOverlaps | 0.338 | 3.4% | 11.64 | 23.29 |
| 　RunPatch | 0.915 | 9.3% | 21.86 | 42.05 |
| 　RunHold | 0.010 | 0.1% | 0.58 | 3.79 |
| 　RunCrush | 0.078 | 0.8% | 0.10 | 1.01 |
| 　RunCut | 0.007 | 0.1% | 0.39 | 2.70 |
| 　RunSeparate | 0.127 | 1.3% | 0.30 | 1.20 |
| 　RunMass | 0.023 | 0.2% | 0.49 | 1.46 |
| 　Snap | 0.415 | 4.2% | 1.35 | 4.22 |
| 　SnapStiffness | 0.053 | 0.5% | 0.17 | 1.26 |
| 　SnapFind | 0.360 | 3.6% | 1.17 | 2.96 |
| 　SnapSplit | 0.000 | 0.0% | 0.01 | 1.15 |
| 　Bend | 0.020 | 0.2% | 0.07 | 2.49 |
| 　Cut | 0.021 | 0.2% | 0.10 | 1.08 |
| 　Debris | 0.001 | 0.0% | 0.03 | 0.13 |
| 　WeaponClash | 0.096 | 1.0% | 0.06 | 3.19 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.02 |
| 　ClashPush | 0.006 | 0.1% | 0.00 | 0.20 |
| Disconnect | 0.002 | 0.0% | 0.00 | 0.78 |
| Kicks | 0.356 | 3.6% | 0.00 | 9.55 |
| Elbows | 0.001 | 0.0% | 0.03 | 1.40 |
| FighterSplit | 0.049 | 0.5% | 0.82 | 6.31 |
| After | 0.005 | 0.0% | 0.01 | 0.06 |
| PostStep | 0.048 | 0.5% | 0.16 | 3.00 |
| 　PostDebris | 0.031 | 0.3% | 0.16 | 0.37 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.016 | 0.2% | 0.00 | 2.99 |
| 　RenderParts | 0.215 | 2.2% | 0.32 | 13.11 |
| 　RenderFragments | 0.002 | 0.0% | 0.00 | 0.08 |
| 　RenderBridges | 0.882 | 8.9% | 2.19 | 75.54 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 35 / 72、Candidates 41038 / 76860、ScanSamples 144 / 727、ChunksTested 6021 / 40911、BridgeCells 0 / 0、FilledRebuildCells 606 / 2243、BeamRebuildCells 1351 / 6323

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 14.42 s: **96.8**（破片 1、GC0 0）: Weapons 93.3・SweepRun 86.9・RunPatch 35.2・RunOverlaps 19.9・RunFront 5.0・RunScan 4.1・SweepSetup 3.8・RunHold 3.7・RenderBridges 2.7・RunCut 2.5・SetupCandidates 2.3・Snap 2.0・SnapFind 1.8・Bepu 1.6・RunMass 1.3・FighterSplit 0.9・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・RenderParts 0.3・Cut 0.3
- 種 2 の 9.77 s: **94.5**（破片 1、GC0 0）: Weapons 90.6・SweepRun 87.6・RunPatch 42.1・RunOverlaps 23.3・RunScan 6.3・RenderBridges 2.8・RunFront 2.7・FighterSplit 2.0・RunHold 1.9・SweepSetup 1.9・RunCut 1.1・Bepu 1.1・SetupCandidates 1.1・Snap 1.0・SnapFind 0.8・RunMass 0.8・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 14.40 s: **90.2**（破片 1、GC0 0）: Weapons 87.0・SweepRun 81.2・RunPatch 31.9・RunOverlaps 16.5・RunScan 4.8・RunFront 4.7・SweepSetup 3.9・RunHold 3.8・RunCut 2.7・RenderBridges 2.5・SetupCandidates 2.4・Bepu 1.6・Snap 1.4・SnapFind 1.2・RenderParts 1.0・RunMass 1.0・FighterSplit 0.7・Control 0.6・RunSeparate 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 14.38 s: **90.1**（破片 1、GC0 0）: Weapons 86.1・SweepRun 79.7・RunPatch 35.4・RunOverlaps 19.1・RunScan 5.5・RunFront 4.9・SweepSetup 4.6・SetupCandidates 3.0・RenderBridges 2.5・RunHold 2.1・Bepu 1.7・FighterSplit 1.5・Snap 1.4・SnapFind 1.2・RunCut 1.1・RunMass 0.6・Control 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 9.75 s: **86.0**（破片 0、GC0 0）: Weapons 83.4・SweepRun 80.6・RunPatch 36.4・RunOverlaps 22.8・RunScan 5.4・RenderBridges 2.5・RunFront 2.3・RunHold 2.0・SweepSetup 1.9・RunCut 1.3・Bepu 1.1・SetupCandidates 1.1・FighterSplit 0.8・Snap 0.7・RunMass 0.7・SnapFind 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・FighterStanding 0.3
- 種 2 の 16.40 s: **85.8**（破片 4、GC0 0）: Weapons 81.3・SweepRun 73.3・RunPatch 38.9・RunOverlaps 19.6・RunFront 6.1・SweepSetup 5.4・RunScan 5.3・SetupCandidates 3.3・RenderBridges 2.7・Snap 2.0・Bepu 2.0・SnapFind 1.7・FighterSplit 1.7・RunMass 0.7・Control 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 16.33 s: **77.4**（破片 3、GC0 0）: Weapons 72.2・SweepRun 65.9・RunPatch 31.4・RunOverlaps 14.5・RunScan 8.1・SweepSetup 5.0・RunFront 4.5・SetupCandidates 3.1・FighterSplit 2.6・RenderBridges 2.0・Bepu 1.8・RunHold 1.4・Snap 1.0・SnapFind 0.9・RunCut 0.8・Control 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 16.37 s: **76.5**（破片 3、GC0 0）: Weapons 72.8・SweepRun 65.3・RunPatch 35.2・RunOverlaps 15.9・RunScan 6.7・SweepSetup 5.7・RunFront 5.2・SetupCandidates 3.6・RenderBridges 2.1・Bepu 1.9・Snap 1.4・SnapFind 1.2・FighterSplit 0.9・RunSeparate 0.7・Control 0.6・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 14.37 s: **67.8**（破片 1、GC0 0）: Weapons 64.0・SweepRun 58.7・RunPatch 25.8・RunOverlaps 13.8・RunFront 4.5・SweepSetup 3.9・SetupCandidates 2.6・RenderBridges 2.3・RunHold 2.1・RunScan 2.0・Bepu 1.6・FighterSplit 1.4・RunCut 1.2・Snap 1.1・SnapFind 0.9・RunMass 0.8・RenderParts 0.6・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 16.43 s: **67.7**（破片 4、GC0 0）: Weapons 64.3・SweepRun 56.8・RunPatch 28.7・RunOverlaps 12.9・RunScan 6.6・RunFront 6.6・SweepSetup 5.0・SetupCandidates 3.0・RenderBridges 2.7・Snap 2.0・Bepu 2.0・SnapFind 1.7・FighterSplit 0.6・Control 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.3

