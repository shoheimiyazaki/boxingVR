## perf vfc2（2026-12-01 19:04、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.3 s。物理 110・判断 78。
チェックサム（計測あり）: af2a1f86ab428047 b19573e515abe726 / 計測なし: af2a1f86ab428047 b19573e515abe726（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.58 | 3.93 | 9.99 | 15.99 | 39.69 | 0.9% | 609 / 6 |
| 飛んでいる破片の数（描画の粒） | 186 | 169 | 485 | 648 | 652 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.430 | 9.4% | 0.70 | 2.29 |
| 　Perception | 0.102 | 2.2% | 0.23 | 0.97 |
| 　BotRead | 0.039 | 0.9% | 0.08 | 0.61 |
| 　DriveFighter | 0.278 | 6.1% | 0.38 | 2.20 |
| 　ApplyControl | 0.270 | 5.9% | 0.37 | 0.91 |
| 　FighterStamina | 0.046 | 1.0% | 0.07 | 0.67 |
| 　FighterStanding | 0.193 | 4.2% | 0.25 | 0.76 |
| 　ControlTail | 0.010 | 0.2% | 0.01 | 0.21 |
| PreBepu | 0.018 | 0.4% | 0.03 | 0.21 |
| 　Remember | 0.010 | 0.2% | 0.01 | 0.20 |
| Bepu | 0.607 | 13.2% | 0.77 | 2.19 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.09 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.03 |
| Weapons | 3.439 | 75.1% | 20.24 | 36.83 |
| 　MayTouch | 0.043 | 0.9% | 0.06 | 0.24 |
| 　SweepSetup | 0.169 | 3.7% | 0.24 | 5.46 |
| 　SetupRelative | 0.056 | 1.2% | 0.08 | 0.40 |
| 　SetupFar | 0.023 | 0.5% | 0.04 | 0.15 |
| 　SweepRun | 2.974 | 64.9% | 19.25 | 35.79 |
| 　RunCut | 2.930 | 64.0% | 18.72 | 34.54 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RunMass | 0.032 | 0.7% | 0.50 | 1.20 |
| 　Snap | 0.122 | 2.7% | 0.40 | 1.42 |
| 　SnapStiffness | 0.013 | 0.3% | 0.05 | 1.30 |
| 　SnapFind | 0.108 | 2.4% | 0.35 | 0.87 |
| 　Bend | 0.007 | 0.1% | 0.01 | 0.21 |
| 　Cut | 0.014 | 0.3% | 0.11 | 0.53 |
| 　Debris | 0.003 | 0.1% | 0.04 | 0.10 |
| 　WeaponClash | 0.140 | 3.1% | 0.20 | 5.54 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.08 |
| 　ClashPush | 0.002 | 0.0% | 0.00 | 0.03 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.14 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.36 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.19 |
| FighterSplit | 0.045 | 1.0% | 0.64 | 4.66 |
| After | 0.004 | 0.1% | 0.01 | 0.03 |
| PostStep | 0.018 | 0.4% | 0.02 | 0.23 |
| 　PostDebris | 0.017 | 0.4% | 0.02 | 0.22 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.03 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 26 / 38、Candidates 26126 / 46059、ScanSamples 199 / 674、ChunksTested 592 / 2564、BridgeCells 0 / 0、FilledRebuildCells 215 / 0、BeamRebuildCells 94 / 6、DistanceRebuildCells 122 / 129、ChunksCleared 808 / 1799

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.67 s: **39.7**（破片 0、GC0 0）: Weapons 36.8・SweepRun 35.8・RunCut 34.5・FighterSplit 1.3・RunMass 1.2・Control 0.8・Bepu 0.7・Snap 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 8.65 s: **36.6**（破片 0、GC0 0）: Weapons 34.6・SweepRun 33.8・RunCut 33.1・FighterSplit 0.7・Bepu 0.7・RunMass 0.7・Control 0.5・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4
- 種 2 の 9.65 s: **36.4**（破片 0、GC0 0）: Weapons 34.4・SweepRun 33.8・RunCut 32.9・RunMass 0.8・FighterSplit 0.7・Bepu 0.6・Control 0.5・DriveFighter 0.4・Snap 0.4・ApplyControl 0.4・SnapFind 0.3
- 種 2 の 9.63 s: **32.9**（破片 0、GC0 0）: Weapons 31.1・SweepRun 30.5・RunCut 30.0・Bepu 0.7・FighterSplit 0.6・Control 0.5・RunMass 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 30.87 s: **31.4**（破片 1、GC0 0）: Weapons 24.9・SweepRun 23.8・RunCut 23.0・FighterSplit 4.7・Control 0.9・RunMass 0.8・Bepu 0.8・Snap 0.5・Perception 0.5・WeaponClash 0.4・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 30.82 s: **30.9**（破片 1、GC0 0）: Weapons 28.4・SweepRun 27.0・RunCut 25.8・RunMass 1.2・Control 1.0・Bepu 0.8・Snap 0.7・SnapFind 0.6・FighterSplit 0.6・Perception 0.6・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 9.67 s: **29.3**（破片 0、GC0 0）: Weapons 27.3・SweepRun 26.7・RunCut 26.2・FighterSplit 1.0・Bepu 0.5・RunMass 0.5・Control 0.4・DriveFighter 0.3・Snap 0.3・ApplyControl 0.3
- 種 2 の 30.83 s: **29.3**（破片 1、GC0 0）: Weapons 26.8・SweepRun 25.6・RunCut 24.4・RunMass 1.2・Control 1.0・Bepu 0.8・FighterSplit 0.6・Perception 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 30.80 s: **28.4**（破片 1、GC0 1）: Weapons 26.0・SweepRun 24.7・RunCut 23.5・RunMass 1.1・Control 1.0・Bepu 0.8・Perception 0.6・Snap 0.5・FighterSplit 0.5・SnapFind 0.5・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 30.85 s: **27.9**（破片 1、GC0 0）: Weapons 25.3・SweepRun 24.2・RunCut 22.9・RunMass 1.2・Control 1.0・Bepu 0.8・FighterSplit 0.7・Perception 0.6・Snap 0.6・SnapFind 0.5・DriveFighter 0.4・WeaponClash 0.4・ApplyControl 0.4

