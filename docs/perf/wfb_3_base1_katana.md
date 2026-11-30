## perf katana（2026-12-01 01:17、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 22.3 s。物理 110・判断 78。
チェックサム（計測あり）: 94f0dd0354d674d4 585ddf16e9615d2
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.56 | 3.33 | 12.12 | 18.92 | 111.36 | 1.9% | 592 / 2 |
| 飛んでいる破片の数（描画の粒） | 191 | 128 | 653 | 725 | 775 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.573 | 12.6% | 1.67 | 2.16 | 10.69 |
| 　Perception | 0.141 | 3.1% | 0.48 | 0.63 | 9.55 |
| 　BotRead | 0.021 | 0.5% | 0.07 | 0.09 | 1.06 |
| 　DriveFighter | 0.396 | 8.7% | 1.08 | 1.40 | 9.89 |
| 　ApplyControl | 0.374 | 8.2% | 0.88 | 1.02 | 4.99 |
| 　FighterStamina | 0.057 | 1.2% | 0.16 | 0.20 | 1.85 |
| 　FighterStanding | 0.259 | 5.7% | 0.61 | 0.68 | 4.61 |
| 　FighterDown | 0.019 | 0.4% | 0.00 | 0.00 | 3.91 |
| 　ControlTail | 0.012 | 0.3% | 0.04 | 0.04 | 0.19 |
| PreBepu | 0.021 | 0.5% | 0.05 | 0.05 | 0.41 |
| 　Remember | 0.009 | 0.2% | 0.02 | 0.02 | 0.12 |
| Bepu | 0.670 | 14.7% | 1.70 | 2.18 | 13.84 |
| CanvasImpacts | 0.013 | 0.3% | 0.03 | 0.03 | 8.69 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.07 |
| Weapons | 3.155 | 69.3% | 18.46 | 20.37 | 36.04 |
| 　MayTouch | 0.059 | 1.3% | 0.12 | 0.12 | 0.76 |
| 　SweepSetup | 0.204 | 4.5% | 0.65 | 0.68 | 9.56 |
| 　SetupRelative | 0.055 | 1.2% | 0.12 | 0.11 | 0.43 |
| 　SetupFar | 0.037 | 0.8% | 0.15 | 0.16 | 0.55 |
| 　SweepRun | 2.459 | 54.0% | 15.08 | 16.05 | 30.53 |
| 　RunCut | 2.403 | 52.8% | 14.68 | 15.71 | 29.86 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　RunMass | 0.040 | 0.9% | 0.33 | 0.27 | 2.59 |
| 　Snap | 0.183 | 4.0% | 1.24 | 1.66 | 17.87 |
| 　SnapStiffness | 0.026 | 0.6% | 0.55 | 0.97 | 17.67 |
| 　SnapFind | 0.153 | 3.4% | 0.67 | 0.66 | 1.54 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 2.54 |
| 　Bend | 0.008 | 0.2% | 0.10 | 0.09 | 1.19 |
| 　Cut | 0.029 | 0.6% | 0.58 | 0.92 | 17.39 |
| 　Debris | 0.005 | 0.1% | 0.09 | 0.14 | 2.00 |
| 　WeaponClash | 0.551 | 12.1% | 5.92 | 7.25 | 27.40 |
| 　ClashAfter | 0.003 | 0.1% | 0.07 | 0.11 | 1.94 |
| 　ClashPush | 0.037 | 0.8% | 0.08 | 0.13 | 3.57 |
| 　ContactSelf | 1.305 | 28.6% | 1.54 | 1.42 | 9.70 |
| 　ContactOther | 0.927 | 20.4% | 8.72 | 9.13 | 21.53 |
| 　ContactRepass | 0.172 | 3.8% | 1.22 | 1.12 | 4.17 |
| 　ContactClash | 0.497 | 10.9% | 5.74 | 6.97 | 27.29 |
| Disconnect | 0.002 | 0.0% | 0.01 | 0.00 | 0.83 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.01 | 0.27 |
| Elbows | 0.002 | 0.0% | 0.00 | 0.00 | 0.44 |
| FighterSplit | 0.056 | 1.2% | 0.61 | 0.53 | 9.33 |
| After | 0.006 | 0.1% | 0.03 | 0.05 | 0.59 |
| PostStep | 0.045 | 1.0% | 2.33 | 4.60 | 109.41 |
| 　PostDebris | 0.020 | 0.4% | 0.04 | 0.04 | 0.22 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.14 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.024 | 0.5% | 2.28 | 4.56 | 109.41 |
| 　KernelPrepare | 1.325 | 29.1% | 5.96 | 5.66 | 10.07 |
| 　KernelPose | 0.006 | 0.1% | 0.04 | 0.05 | 0.08 |
| 　KernelBlow | 1.061 | 23.3% | 8.62 | 9.95 | 24.93 |
| 　FinishReplay | 0.005 | 0.1% | 0.03 | 0.03 | 4.29 |
| 　KernelPrepareMiss | 1.033 | 22.7% | 4.82 | 4.58 | 9.22 |
| 　KernelBlowMiss | 0.175 | 3.8% | 1.82 | 2.23 | 5.45 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 9.5 / 9.6 | 10.1 / 5.8 | 8% | 1.305 / 1.42 | 8% |
| 相手の体（最初の掃き） | 15.0 / 15.1 | 8.2 / 35.9 | 53% | 0.927 / 9.13 | 49% |
| 掃き直し（2 回目以降） | 2.3 / 2.9 | 2.7 / 10.0 | 15% | 0.172 / 1.12 | 6% |
| 武器どうし | 11.6 / 8.6 | 3.6 / 16.1 | 24% | 0.497 / 6.97 | 37% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 25 / 77、Candidates 18363 / 72355、ScanSamples 210 / 934、ChunksTested 325 / 1212、BridgeCells 0 / 0、FilledRebuildCells 616 / 7856、BeamRebuildCells 316 / 7831、DistanceRebuildCells 295 / 217、ChunksCleared 352 / 2272、NearSweepsSelf 10 / 7、NearSweepsOther 8 / 39、NearSweepsRepass 3 / 13、NearSweepsClash 4 / 18、CallsSelf 9 / 10、CallsOther 15 / 17、CallsRepass 2 / 4、CallsClash 12 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 17.52 s: **111.4**（破片 0、GC0 7）: PostStep 109.4・PostRound 109.4・Weapons 1.0・ContactSelf 0.9・SweepRun 0.8・RunCut 0.8・Bepu 0.6・KernelPrepare 0.5・Control 0.3・KernelPrepareMiss 0.3
- 種 1 の 1.80 s: **39.8**（破片 0、GC0 1）: Weapons 36.0・SweepRun 30.5・RunCut 29.9・KernelBlow 24.9・WeaponClash 23.2・ContactClash 21.2・ContactOther 12.0・KernelBlowMiss 5.5・KernelPrepare 4.8・KernelPrepareMiss 4.1・Debris 2.0・Bepu 2.0・ClashAfter 1.9・Snap 1.7・Control 1.5・DriveFighter 1.1・ApplyControl 1.1・SnapStiffness 1.0・SweepSetup 0.8・FighterStanding 0.7・SnapFind 0.6・RunMass 0.6・Cut 0.4
- 種 1 の 1.82 s: **38.9**（破片 0、GC0 0）: Weapons 27.1・SweepRun 23.2・RunCut 22.8・KernelBlow 16.9・WeaponClash 15.8・ContactClash 15.6・ContactOther 10.2・Bepu 9.2・KernelPrepare 5.7・KernelPrepareMiss 4.5・KernelBlowMiss 4.4・Snap 2.2・Control 1.5・SnapStiffness 1.2・DriveFighter 1.2・ApplyControl 1.1・SnapFind 1.0・FighterStanding 0.8・SweepSetup 0.8・After 0.6・ContactRepass 0.5・FighterSplit 0.4・RunMass 0.3
- 種 1 の 0.77 s: **33.9**（破片 0、GC0 1）: Weapons 27.7・WeaponClash 27.4・ContactClash 27.3・Snap 17.9・SnapStiffness 17.7・SweepRun 9.3・RunCut 9.3・KernelPrepare 8.7・KernelPrepareMiss 8.6・Control 3.1・Bepu 2.5・DriveFighter 2.4・ApplyControl 2.3・FighterStanding 1.8・KernelBlow 0.5・Perception 0.3
- 種 1 の 16.70 s: **31.4**（破片 1、GC0 0）: Weapons 22.2・Cut 17.4・Control 8.4・DriveFighter 8.2・SweepRun 3.6・RunCut 3.6・ContactSelf 2.3・KernelPrepare 2.0・KernelPrepareMiss 1.6・KernelBlow 1.5・WeaponClash 1.5・ContactClash 1.5・ContactOther 0.8・Bepu 0.7・Snap 0.6・ApplyControl 0.5・SnapFind 0.5・KernelBlowMiss 0.4
- 種 1 の 1.90 s: **30.3**（破片 0、GC0 0）: Weapons 26.5・SweepRun 23.2・RunCut 23.1・ContactOther 16.8・KernelBlow 15.7・WeaponClash 8.0・ContactClash 7.9・KernelPrepare 7.3・KernelPrepareMiss 6.1・KernelBlowMiss 3.1・Bepu 2.1・Control 1.5・Snap 1.2・DriveFighter 1.1・SnapFind 1.1・ApplyControl 1.0・SweepSetup 0.9・ContactRepass 0.8・FighterStanding 0.7
- 種 1 の 29.68 s: **29.2**（破片 1、GC0 0）: Weapons 25.6・SweepRun 21.3・RunCut 21.2・ContactOther 12.6・KernelBlow 10.9・KernelPrepare 10.1・KernelPrepareMiss 9.2・WeaponClash 9.0・ContactClash 8.0・KernelBlowMiss 3.0・ContactRepass 1.9・Bepu 1.3・Control 1.3・ClashPush 1.0・DriveFighter 0.9・FighterSplit 0.8・ApplyControl 0.8・SweepSetup 0.7・FighterStanding 0.5・Snap 0.3
- 種 1 の 5.22 s: **27.6**（破片 0、GC0 0）: Weapons 15.2・SweepRun 13.5・RunCut 12.6・Control 10.7・Perception 9.5・KernelBlow 6.9・ContactOther 6.4・KernelPrepare 5.6・KernelPrepareMiss 4.4・ContactSelf 4.2・WeaponClash 3.5・ContactClash 3.5・Bepu 1.0・RunMass 0.9・DriveFighter 0.7・ApplyControl 0.7・KernelBlowMiss 0.6・Snap 0.5・ContactRepass 0.5・FighterStanding 0.5・SnapFind 0.4・Cut 0.4・FighterSplit 0.4・BotRead 0.4・SweepSetup 0.4
- 種 2 の 1.78 s: **27.3**（破片 0、GC0 0）: Weapons 25.4・SweepRun 23.9・RunCut 23.2・ContactOther 21.5・KernelBlow 18.8・KernelPrepare 4.3・KernelPrepareMiss 3.7・WeaponClash 2.3・ContactClash 2.2・KernelBlowMiss 1.7・ContactRepass 1.0・Control 0.9・Bepu 0.8・RunMass 0.6・DriveFighter 0.5・ApplyControl 0.4・Snap 0.4・SweepSetup 0.4・Perception 0.4・SnapFind 0.4・Cut 0.3・FighterStanding 0.3
- 種 1 の 6.17 s: **27.2**（破片 0、GC0 0）: Weapons 13.1・SweepRun 10.8・Bepu 10.7・RunCut 10.2・ContactOther 6.7・KernelBlow 5.4・KernelPrepare 4.7・KernelPrepareMiss 3.7・ContactSelf 3.7・Control 2.6・DriveFighter 2.3・ContactRepass 1.6・ApplyControl 1.6・KernelBlowMiss 1.2・FighterStanding 0.9・Snap 0.6・FighterSplit 0.6・RunMass 0.5・SnapFind 0.5・SweepSetup 0.5

