## perf katana（2026-11-30 22:21、GRANDEDESKTOP）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.3 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 / 計測なし: 94f0dd0354d674d4（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.05 | 3.23 | 10.18 | 13.53 | 16.78 | 0.0% | 321 / 1 |
| 飛んでいる破片の数（描画の粒） | 153 | 108 | 637 | 730 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.402 | 9.9% | 0.61 | 3.33 |
| 　Perception | 0.102 | 2.5% | 0.22 | 0.97 |
| 　BotRead | 0.010 | 0.2% | 0.03 | 0.23 |
| 　DriveFighter | 0.280 | 6.9% | 0.34 | 3.25 |
| 　ApplyControl | 0.266 | 6.6% | 0.33 | 0.65 |
| 　FighterStamina | 0.038 | 0.9% | 0.05 | 0.33 |
| 　FighterStanding | 0.205 | 5.1% | 0.25 | 0.47 |
| 　ControlTail | 0.008 | 0.2% | 0.01 | 0.24 |
| PreBepu | 0.014 | 0.3% | 0.02 | 0.25 |
| 　Remember | 0.006 | 0.2% | 0.01 | 0.04 |
| Bepu | 0.503 | 12.4% | 0.63 | 1.00 |
| CanvasImpacts | 0.006 | 0.1% | 0.01 | 0.03 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.25 |
| Weapons | 3.066 | 75.7% | 12.81 | 14.70 |
| 　MayTouch | 0.053 | 1.3% | 0.08 | 0.15 |
| 　SweepSetup | 0.172 | 4.2% | 0.38 | 6.96 |
| 　SetupRelative | 0.056 | 1.4% | 0.13 | 0.19 |
| 　SetupFar | 0.022 | 0.5% | 0.06 | 0.12 |
| 　SweepRun | 2.454 | 60.6% | 11.21 | 13.37 |
| 　RunCut | 2.414 | 59.6% | 10.82 | 13.21 |
| 　RunMass | 0.028 | 0.7% | 0.36 | 0.81 |
| 　Snap | 0.166 | 4.1% | 0.68 | 1.91 |
| 　SnapStiffness | 0.013 | 0.3% | 0.05 | 1.83 |
| 　SnapFind | 0.151 | 3.7% | 0.62 | 0.87 |
| 　Bend | 0.006 | 0.1% | 0.04 | 0.28 |
| 　Cut | 0.013 | 0.3% | 0.15 | 0.69 |
| 　Debris | 0.002 | 0.1% | 0.03 | 0.25 |
| 　WeaponClash | 0.525 | 13.0% | 2.71 | 7.08 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.12 |
| 　ClashPush | 0.056 | 1.4% | 0.00 | 0.26 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.24 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.23 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.21 |
| FighterSplit | 0.035 | 0.9% | 0.33 | 1.39 |
| After | 0.003 | 0.1% | 0.01 | 0.01 |
| PostStep | 0.012 | 0.3% | 0.03 | 0.07 |
| 　PostDebris | 0.011 | 0.3% | 0.03 | 0.07 |
| 　KernelPrepare | 1.495 | 36.9% | 5.06 | 6.90 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.04 |
| 　KernelBlow | 0.905 | 22.3% | 5.71 | 8.08 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.04 |
| （枠の外） | 0.004 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 31 / 96、Candidates 21196 / 77384、ScanSamples 259 / 1076、ChunksTested 350 / 1146、BridgeCells 0 / 0、FilledRebuildCells 211 / 648、BeamRebuildCells 171 / 175、DistanceRebuildCells 140 / 0、ChunksCleared 381 / 1358

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.02 s: **16.8**（破片 0、GC0 0）: Weapons 14.0・SweepRun 12.1・RunCut 11.2・KernelBlow 8.1・KernelPrepare 3.1・FighterSplit 1.4・Snap 0.9・SnapFind 0.8・RunMass 0.8・Control 0.7・Bepu 0.6・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.3
- 種 1 の 12.00 s: **16.1**（破片 0、GC0 0）: Weapons 14.7・SweepRun 13.4・RunCut 13.2・KernelBlow 7.9・KernelPrepare 5.2・WeaponClash 4.5・Bepu 0.8・Snap 0.6・SnapFind 0.6・Control 0.4・SweepSetup 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.20 s: **15.4**（破片 0、GC0 0）: Weapons 13.8・SweepRun 12.5・RunCut 11.9・KernelBlow 6.0・KernelPrepare 5.9・WeaponClash 3.7・Bepu 0.7・Snap 0.7・Control 0.6・SnapFind 0.6・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 5.02 s: **15.2**（破片 0、GC0 0）: Weapons 14.0・SweepRun 12.3・RunCut 11.7・KernelPrepare 6.2・KernelBlow 5.5・WeaponClash 5.1・Snap 0.8・SnapFind 0.7・Bepu 0.6・Control 0.5・RunMass 0.5・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.25 s: **15.1**（破片 0、GC0 1）: Weapons 13.6・SweepRun 12.1・RunCut 11.4・KernelBlow 5.8・KernelPrepare 5.6・WeaponClash 2.9・RunMass 0.7・Bepu 0.6・Snap 0.5・SnapFind 0.4・Control 0.4・FighterSplit 0.4・SweepSetup 0.3
- 種 1 の 5.68 s: **15.1**（破片 0、GC0 1）: Weapons 12.7・SweepRun 10.6・RunCut 9.8・KernelBlow 5.3・KernelPrepare 4.5・FighterSplit 0.9・Control 0.8・RunMass 0.8・Cut 0.7・Bepu 0.6・Snap 0.5・SnapFind 0.5・Perception 0.4・SweepSetup 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 1 の 5.15 s: **15.0**（破片 0、GC0 0）: Weapons 13.7・SweepRun 12.2・RunCut 12.1・KernelPrepare 6.5・KernelBlow 5.5・WeaponClash 3.9・Snap 0.7・Bepu 0.6・SnapFind 0.6・Control 0.5・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.08 s: **14.8**（破片 0、GC0 0）: Weapons 13.7・SweepRun 12.0・RunCut 12.0・KernelPrepare 6.7・KernelBlow 5.2・WeaponClash 4.5・Snap 0.9・SnapFind 0.9・Bepu 0.5・Control 0.5・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 6.00 s: **14.7**（破片 0、GC0 1）: Weapons 12.4・SweepRun 10.0・RunCut 9.4・KernelBlow 6.3・KernelPrepare 3.1・Snap 1.0・SnapFind 0.9・Control 0.8・FighterSplit 0.7・Bepu 0.6・SweepSetup 0.6・RunMass 0.6・DriveFighter 0.4・ApplyControl 0.4・Perception 0.4
- 種 1 の 12.68 s: **14.6**（破片 0、GC0 1）: Weapons 12.5・SweepRun 10.9・RunCut 10.8・KernelBlow 5.9・WeaponClash 5.3・KernelPrepare 4.8・Control 1.3・Snap 0.9・SnapFind 0.8・Perception 0.8・Bepu 0.7・DriveFighter 0.4・ApplyControl 0.4・SweepSetup 0.4・FighterStanding 0.3

