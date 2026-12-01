## perf royale（2026-12-01 19:06、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 39.3 s。物理 110・判断 78。
チェックサム（計測あり）: 3daaa52478a4b5dc 12df3332bfbf18ab / 計測なし: 3daaa52478a4b5dc 12df3332bfbf18ab（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.01 | 15.80 | 28.25 | 33.79 | 63.73 | 44.9% | 783 / 4 |
| 飛んでいる破片の数（描画の粒） | 709 | 730 | 1349 | 1656 | 1813 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 1.417 | 8.9% | 1.79 | 3.52 |
| 　Perception | 0.225 | 1.4% | 0.27 | 1.78 |
| 　BotRead | 0.234 | 1.5% | 0.31 | 1.06 |
| 　BotPerceive | 0.067 | 0.4% | 0.12 | 0.67 |
| 　BotRead2 | 0.027 | 0.2% | 0.03 | 0.13 |
| 　BotChoose | 0.008 | 0.0% | 0.01 | 0.08 |
| 　BotExecute | 0.010 | 0.1% | 0.01 | 0.08 |
| 　DriveFighter | 0.859 | 5.4% | 0.99 | 2.97 |
| 　ApplyControl | 0.831 | 5.2% | 0.96 | 2.94 |
| 　FighterStamina | 0.144 | 0.9% | 0.18 | 2.33 |
| 　FighterStanding | 0.510 | 3.2% | 0.60 | 1.65 |
| 　FighterDown | 0.070 | 0.4% | 0.05 | 0.25 |
| 　ControlTail | 0.044 | 0.3% | 0.14 | 0.74 |
| PreBepu | 0.042 | 0.3% | 0.06 | 0.34 |
| 　Remember | 0.020 | 0.1% | 0.02 | 0.30 |
| Bepu | 1.479 | 9.2% | 1.56 | 3.25 |
| CanvasImpacts | 0.023 | 0.1% | 0.03 | 0.38 |
| FistHits | 0.012 | 0.1% | 0.01 | 0.24 |
| Weapons | 12.630 | 78.9% | 36.04 | 59.52 |
| 　MayTouch | 0.600 | 3.7% | 0.80 | 1.55 |
| 　SweepSetup | 0.548 | 3.4% | 0.80 | 17.15 |
| 　SetupRelative | 0.154 | 1.0% | 0.20 | 0.50 |
| 　SetupFar | 0.078 | 0.5% | 0.11 | 0.30 |
| 　SweepRun | 9.379 | 58.6% | 31.27 | 55.53 |
| 　RunCut | 9.248 | 57.8% | 30.71 | 54.80 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.07 |
| 　RunMass | 0.095 | 0.6% | 0.48 | 1.13 |
| 　Snap | 0.305 | 1.9% | 0.78 | 2.80 |
| 　SnapStiffness | 0.043 | 0.3% | 0.11 | 2.70 |
| 　SnapFind | 0.256 | 1.6% | 0.66 | 1.05 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.34 |
| 　Bend | 0.026 | 0.2% | 0.07 | 0.64 |
| 　Cut | 0.071 | 0.4% | 0.18 | 12.39 |
| 　Debris | 0.011 | 0.1% | 0.05 | 0.41 |
| 　WeaponClash | 2.301 | 14.4% | 5.16 | 12.54 |
| 　ClashAfter | 0.004 | 0.0% | 0.01 | 0.65 |
| 　ClashPush | 0.757 | 4.7% | 0.89 | 2.25 |
| Disconnect | 0.008 | 0.0% | 0.02 | 0.40 |
| Kicks | 0.155 | 1.0% | 0.43 | 4.26 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.35 |
| FighterSplit | 0.141 | 0.9% | 0.51 | 4.26 |
| After | 0.014 | 0.1% | 0.02 | 0.08 |
| PostStep | 0.078 | 0.5% | 0.10 | 0.28 |
| 　PostDebris | 0.068 | 0.4% | 0.09 | 0.26 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.04 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.06 |
| （枠の外） | 0.009 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 84 / 134、Candidates 85325 / 182430、ScanSamples 591 / 1138、ChunksTested 1394 / 3715、BridgeCells 0 / 0、FilledRebuildCells 1660 / 6329、BeamRebuildCells 457 / 719、DistanceRebuildCells 551 / 783、ChunksCleared 1477 / 3523

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.60 s: **63.7**（破片 0、GC0 0）: Weapons 59.5・SweepRun 55.5・RunCut 54.8・WeaponClash 5.6・Control 1.5・Bepu 1.2・FighterSplit 0.9・ClashPush 0.9・DriveFighter 0.8・ApplyControl 0.8・MayTouch 0.7・Snap 0.7・RunMass 0.6・SnapFind 0.6・FighterStanding 0.6・SweepSetup 0.5・Kicks 0.4
- 種 1 の 6.58 s: **57.0**（破片 0、GC0 1）: Weapons 53.2・SweepRun 48.9・RunCut 48.2・WeaponClash 5.8・Control 1.4・Bepu 1.2・ClashPush 0.8・DriveFighter 0.8・ApplyControl 0.8・MayTouch 0.7・FighterSplit 0.7・Snap 0.6・FighterStanding 0.6・RunMass 0.6・SnapFind 0.5・SweepSetup 0.5・Kicks 0.3
- 種 1 の 6.62 s: **54.7**（破片 0、GC0 0）: Weapons 49.8・SweepRun 45.3・RunCut 44.6・WeaponClash 5.6・FighterSplit 1.6・Control 1.5・Bepu 1.2・ClashPush 1.0・Snap 0.9・DriveFighter 0.9・ApplyControl 0.9・MayTouch 0.8・SnapFind 0.8・RunMass 0.6・FighterStanding 0.6・SweepSetup 0.5・Kicks 0.4
- 種 1 の 6.57 s: **52.9**（破片 0、GC0 0）: Weapons 49.1・SweepRun 45.3・RunCut 44.5・WeaponClash 6.1・Control 1.5・Bepu 1.2・DriveFighter 0.8・FighterSplit 0.8・ApplyControl 0.8・ClashPush 0.8・MayTouch 0.7・RunMass 0.7・Snap 0.6・FighterStanding 0.6・SnapFind 0.5・SweepSetup 0.4
- 種 2 の 18.87 s: **46.0**（破片 1、GC0 0）: Weapons 41.6・SweepRun 36.6・RunCut 35.6・Bepu 2.0・Control 1.8・WeaponClash 1.3・Snap 1.1・RunMass 1.0・SnapFind 1.0・DriveFighter 0.9・ApplyControl 0.8・ClashPush 0.8・MayTouch 0.8・SweepSetup 0.7・BotRead 0.6・FighterStanding 0.4・BotPerceive 0.4・FighterSplit 0.3
- 種 1 の 6.55 s: **44.0**（破片 0、GC0 0）: Weapons 40.2・SweepRun 36.3・RunCut 35.7・WeaponClash 6.8・Control 1.5・Bepu 1.1・DriveFighter 0.8・ApplyControl 0.8・ClashPush 0.8・FighterSplit 0.7・MayTouch 0.7・RunMass 0.6・FighterStanding 0.6・Snap 0.6・SweepSetup 0.5・SnapFind 0.5
- 種 1 の 6.67 s: **42.3**（破片 0、GC0 0）: Weapons 37.8・SweepRun 33.2・RunCut 32.6・WeaponClash 4.8・Control 2.0・Bepu 1.3・DriveFighter 1.2・ApplyControl 1.1・ClashPush 0.9・Snap 0.9・MayTouch 0.8・SnapFind 0.7・FighterStanding 0.7・FighterSplit 0.6・SweepSetup 0.5・RunMass 0.5・Kicks 0.3
- 種 1 の 12.43 s: **39.1**（破片 2、GC0 1）: Weapons 32.7・SweepRun 22.2・RunCut 21.8・WeaponClash 5.6・Control 3.0・Bepu 2.5・SweepSetup 2.2・DriveFighter 1.8・ApplyControl 1.7・MayTouch 1.5・ClashPush 1.2・Snap 1.1・FighterStanding 1.0・SnapFind 0.9・Perception 0.6・BotRead 0.5・Cut 0.4・SetupRelative 0.3・PreBepu 0.3・FighterStamina 0.3
- 種 1 の 6.65 s: **38.6**（破片 0、GC0 0）: Weapons 34.7・SweepRun 30.5・RunCut 30.2・WeaponClash 5.5・Control 1.7・Bepu 1.2・DriveFighter 1.0・ApplyControl 0.9・ClashPush 0.8・MayTouch 0.8・Snap 0.8・SnapFind 0.6・FighterStanding 0.6・SweepSetup 0.5・Kicks 0.5・FighterSplit 0.3・BotRead 0.3
- 種 1 の 6.68 s: **38.4**（破片 0、GC0 1）: Weapons 34.8・SweepRun 29.6・RunCut 29.4・WeaponClash 6.4・Control 1.5・Bepu 1.4・SweepSetup 1.4・ClashPush 0.9・DriveFighter 0.9・ApplyControl 0.8・MayTouch 0.8・Snap 0.7・FighterStanding 0.6・SnapFind 0.6

