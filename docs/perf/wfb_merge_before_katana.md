## perf katana（2026-12-01 19:02、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 19.6 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2 / 計測なし: 94f0dd0354d674d4 585ddf16e9615d2（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.04 | 3.03 | 11.03 | 14.91 | 75.98 | 0.4% | 602 / 5 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 最大 |
|---|---:|---:|---:|---:|
| Control | 0.420 | 10.4% | 0.68 | 3.49 |
| 　Perception | 0.108 | 2.7% | 0.25 | 0.83 |
| 　BotRead | 0.012 | 0.3% | 0.02 | 0.36 |
| 　DriveFighter | 0.289 | 7.1% | 0.39 | 3.40 |
| 　ApplyControl | 0.276 | 6.8% | 0.38 | 0.95 |
| 　FighterStamina | 0.042 | 1.0% | 0.07 | 0.36 |
| 　FighterStanding | 0.192 | 4.7% | 0.27 | 0.83 |
| 　FighterDown | 0.014 | 0.4% | 0.00 | 0.25 |
| 　ControlTail | 0.009 | 0.2% | 0.01 | 0.23 |
| PreBepu | 0.015 | 0.4% | 0.02 | 0.25 |
| 　Remember | 0.007 | 0.2% | 0.01 | 0.24 |
| Bepu | 0.540 | 13.4% | 0.77 | 1.24 |
| CanvasImpacts | 0.007 | 0.2% | 0.01 | 0.48 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.05 |
| Weapons | 2.966 | 73.4% | 14.78 | 25.61 |
| 　MayTouch | 0.052 | 1.3% | 0.10 | 0.19 |
| 　SweepSetup | 0.178 | 4.4% | 0.84 | 11.78 |
| 　SetupRelative | 0.053 | 1.3% | 0.12 | 0.31 |
| 　SetupFar | 0.022 | 0.6% | 0.07 | 0.38 |
| 　SweepRun | 2.376 | 58.8% | 12.65 | 24.30 |
| 　RunCut | 2.330 | 57.7% | 12.24 | 23.61 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.01 |
| 　RunMass | 0.035 | 0.9% | 0.37 | 1.06 |
| 　Snap | 0.165 | 4.1% | 0.70 | 2.68 |
| 　SnapStiffness | 0.016 | 0.4% | 0.10 | 2.59 |
| 　SnapFind | 0.146 | 3.6% | 0.56 | 0.88 |
| 　SnapSplit | 0.000 | 0.0% | 0.04 | 1.74 |
| 　Bend | 0.007 | 0.2% | 0.04 | 0.76 |
| 　Cut | 0.017 | 0.4% | 0.13 | 0.60 |
| 　Debris | 0.003 | 0.1% | 0.03 | 0.30 |
| 　WeaponClash | 0.490 | 12.1% | 3.86 | 13.74 |
| 　ClashAfter | 0.001 | 0.0% | 0.04 | 1.64 |
| 　ClashPush | 0.032 | 0.8% | 0.00 | 0.39 |
| Disconnect | 0.001 | 0.0% | 0.02 | 0.35 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.30 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.28 |
| FighterSplit | 0.045 | 1.1% | 0.32 | 4.33 |
| After | 0.004 | 0.1% | 0.01 | 0.07 |
| PostStep | 0.032 | 0.8% | 1.57 | 74.22 |
| 　PostDebris | 0.015 | 0.4% | 0.03 | 0.14 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.01 |
| 　PostRound | 0.016 | 0.4% | 1.55 | 74.22 |
| （枠の外） | 0.005 | 0.1% | | |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 31 / 113、Candidates 19854 / 95770、ScanSamples 255 / 1319、ChunksTested 325 / 1505、BridgeCells 0 / 0、FilledRebuildCells 650 / 25485、BeamRebuildCells 316 / 6302、DistanceRebuildCells 313 / 8426、ChunksCleared 352 / 2286

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **76.0**（破片 0、GC0 7）: PostStep 74.2・PostRound 74.2・Weapons 1.0・SweepRun 0.8・RunCut 0.8・Bepu 0.5
- 種 2 の 1.78 s: **27.4**（破片 0、GC0 0）: Weapons 25.6・SweepRun 24.3・RunCut 23.6・WeaponClash 2.7・Bepu 0.8・Control 0.7・RunMass 0.6・Snap 0.4・DriveFighter 0.4・ApplyControl 0.4・SnapFind 0.4・Perception 0.3
- 種 2 の 23.40 s: **21.9**（破片 0、GC0 1）: Weapons 19.8・SweepRun 17.3・RunCut 16.6・WeaponClash 6.3・SweepSetup 1.3・Bepu 0.8・Snap 0.7・RunMass 0.7・SnapFind 0.6・FighterSplit 0.6・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 23.45 s: **21.3**（破片 0、GC0 0）: Weapons 19.5・SweepRun 18.0・RunCut 17.8・WeaponClash 5.7・Bepu 1.0・Control 0.6・Snap 0.5・SweepSetup 0.5・SnapFind 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 2 の 23.38 s: **20.2**（破片 0、GC0 0）: Weapons 18.5・SweepRun 17.1・RunCut 16.7・WeaponClash 4.3・Bepu 0.8・Snap 0.6・SnapFind 0.5・Control 0.5・FighterSplit 0.4・RunMass 0.4・SweepSetup 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 23.43 s: **19.7**（破片 0、GC0 0）: Weapons 17.4・SweepRun 16.2・RunCut 15.6・WeaponClash 4.7・FighterSplit 1.0・Bepu 0.7・RunMass 0.6・Snap 0.5・Control 0.5・SnapFind 0.4・SweepSetup 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 23.42 s: **19.4**（破片 0、GC0 0）: Weapons 17.4・SweepRun 15.7・RunCut 15.3・WeaponClash 5.8・Bepu 0.8・SweepSetup 0.7・Snap 0.6・Control 0.6・SnapFind 0.4・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.4
- 種 2 の 1.77 s: **19.4**（破片 0、GC0 1）: Weapons 18.2・SweepRun 16.4・RunCut 15.9・WeaponClash 4.6・Bepu 0.6・Snap 0.5・Control 0.5・RunMass 0.5・Cut 0.4・Bend 0.3・DriveFighter 0.3・ApplyControl 0.3・SweepSetup 0.3
- 種 2 の 23.37 s: **19.0**（破片 0、GC0 0）: Weapons 17.2・SweepRun 14.9・RunCut 14.4・WeaponClash 6.2・SweepSetup 1.0・Bepu 0.8・Snap 0.7・SnapFind 0.6・Control 0.5・RunMass 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 23.52 s: **18.3**（破片 0、GC0 0）: Weapons 16.5・SweepRun 14.8・RunCut 14.2・WeaponClash 3.4・Bepu 0.8・Snap 0.7・SnapFind 0.6・RunMass 0.5・Control 0.5・SweepSetup 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4

