## perf katana（2026-12-01 11:15、GRANDEDESKTOP）

種 1,2 × 最大 40 秒、4800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.2 s。物理 111・判断 78。
チェックサム（計測あり）: bb1dad640c2d531c 69b196fea4809251
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.48 | 1.77 | 6.27 | 8.87 | 15.26 | 0.0% | 264 / 1 |
| 飛んでいる破片の数（描画の粒） | 166 | 161 | 366 | 661 | 667 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.421 | 16.9% | 0.51 | 0.54 | 5.24 |
| 　Perception | 0.092 | 3.7% | 0.14 | 0.16 | 2.33 |
| 　BotRead | 0.018 | 0.7% | 0.03 | 0.03 | 0.26 |
| 　DriveFighter | 0.299 | 12.0% | 0.33 | 0.34 | 5.12 |
| 　ApplyControl | 0.288 | 11.6% | 0.32 | 0.33 | 4.92 |
| 　FighterStamina | 0.042 | 1.7% | 0.05 | 0.06 | 0.49 |
| 　FighterStanding | 0.206 | 8.3% | 0.23 | 0.23 | 0.56 |
| 　FighterDown | 0.013 | 0.5% | 0.00 | 0.01 | 2.96 |
| 　ControlTail | 0.010 | 0.4% | 0.01 | 0.01 | 0.13 |
| PreBepu | 0.021 | 0.9% | 0.02 | 0.03 | 0.25 |
| 　Remember | 0.011 | 0.4% | 0.01 | 0.01 | 0.15 |
| Bepu | 0.457 | 18.4% | 0.63 | 0.65 | 2.05 |
| CanvasImpacts | 0.010 | 0.4% | 0.16 | 0.31 | 7.25 |
| FistHits | 0.001 | 0.1% | 0.01 | 0.01 | 0.20 |
| Weapons | 1.521 | 61.2% | 8.51 | 9.12 | 13.64 |
| 　MayTouch | 0.025 | 1.0% | 0.04 | 0.04 | 0.08 |
| 　SweepSetup | 0.086 | 3.5% | 0.59 | 0.63 | 8.50 |
| 　SetupRelative | 0.025 | 1.0% | 0.06 | 0.06 | 0.11 |
| 　SetupFar | 0.014 | 0.6% | 0.05 | 0.05 | 0.07 |
| 　SweepRun | 1.208 | 48.6% | 7.33 | 7.80 | 12.40 |
| 　RunCut | 1.182 | 47.6% | 7.14 | 7.58 | 12.05 |
| 　RunMass | 0.021 | 0.9% | 0.18 | 0.20 | 0.61 |
| 　Snap | 0.078 | 3.2% | 0.31 | 0.37 | 2.73 |
| 　SnapStiffness | 0.009 | 0.4% | 0.05 | 0.06 | 2.56 |
| 　SnapFind | 0.069 | 2.8% | 0.24 | 0.27 | 0.50 |
| 　SnapSplit | 0.000 | 0.0% | 0.01 | 0.03 | 0.69 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.03 | 0.64 |
| 　Cut | 0.011 | 0.4% | 0.08 | 0.11 | 0.88 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.03 | 0.30 |
| 　WeaponClash | 0.347 | 14.0% | 2.75 | 2.84 | 7.90 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　ClashPush | 0.031 | 1.2% | 0.00 | 0.00 | 0.30 |
| 　ContactSelf | 0.474 | 19.1% | 0.84 | 0.86 | 4.11 |
| 　ContactOther | 0.511 | 20.6% | 4.04 | 4.55 | 7.80 |
| 　ContactRepass | 0.101 | 4.1% | 0.69 | 0.65 | 1.90 |
| 　ContactClash | 0.309 | 12.4% | 2.73 | 2.81 | 7.87 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.01 | 0.23 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.27 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| FighterSplit | 0.025 | 1.0% | 0.16 | 0.19 | 1.53 |
| After | 0.005 | 0.2% | 0.01 | 0.01 | 0.13 |
| PostStep | 0.016 | 0.6% | 0.02 | 0.03 | 0.15 |
| 　PostDebris | 0.013 | 0.5% | 0.02 | 0.02 | 0.09 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.01 | 0.14 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.615 | 24.8% | 3.06 | 3.02 | 4.78 |
| 　KernelPose | 0.004 | 0.2% | 0.02 | 0.02 | 0.05 |
| 　KernelBlow | 0.559 | 22.5% | 4.03 | 4.51 | 8.85 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.467 | 18.8% | 2.34 | 2.22 | 4.43 |
| 　KernelBlowMiss | 0.123 | 4.9% | 0.75 | 0.77 | 1.62 |
| （枠の外） | 0.003 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 3.2 | 2.9 / 3.3 | 7% | 0.474 / 0.86 | 10% |
| 相手の体（最初の掃き） | 8.2 / 11.3 | 4.4 / 22.0 | 48% | 0.511 / 4.55 | 51% |
| 掃き直し（2 回目以降） | 1.1 / 2.5 | 1.6 / 9.0 | 19% | 0.101 / 0.65 | 7% |
| 武器どうし | 7.8 / 5.7 | 2.5 / 11.8 | 26% | 0.309 / 2.81 | 32% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 11 / 48、Candidates 8981 / 47444、ScanSamples 184 / 1079、ChunksTested 214 / 825、BridgeCells 0 / 0、FilledRebuildCells 786 / 17489、BeamRebuildCells 201 / 756、DistanceRebuildCells 204 / 6734、ChunksCleared 270 / 1301、NearSweepsSelf 3 / 3、NearSweepsOther 4 / 23、NearSweepsRepass 2 / 10、NearSweepsClash 2 / 12、CallsSelf 3 / 3、CallsOther 8 / 11、CallsRepass 1 / 3、CallsClash 8 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 5.45 s: **15.3**（破片 0、GC0 0）: Weapons 13.6・SweepSetup 8.5・WeaponClash 7.7・ContactClash 7.7・SweepRun 3.2・ContactOther 3.1・RunCut 3.0・KernelBlow 1.6・KernelPrepare 1.4・ContactSelf 1.4・KernelPrepareMiss 1.2・Cut 0.9・Snap 0.8・Control 0.7・SnapSplit 0.7・Bepu 0.6・ContactRepass 0.4・KernelBlowMiss 0.4・Perception 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 20.65 s: **14.6**（破片 0、GC0 0）: Weapons 13.2・SweepRun 12.4・RunCut 12.1・KernelBlow 8.9・ContactOther 5.1・WeaponClash 4.3・ContactClash 4.3・ContactSelf 3.2・KernelPrepare 3.2・KernelPrepareMiss 2.2・KernelBlowMiss 1.5・Bepu 0.6・ContactRepass 0.4・Control 0.4・Snap 0.4・SnapFind 0.3・RunMass 0.3・DriveFighter 0.3
- 種 2 の 1.83 s: **12.9**（破片 0、GC0 1）: Weapons 11.1・SweepRun 8.9・RunCut 8.4・ContactOther 7.8・KernelBlow 4.3・KernelPrepare 4.1・KernelPrepareMiss 3.7・WeaponClash 2.2・ContactClash 2.2・SweepSetup 1.6・KernelBlowMiss 0.9・ContactRepass 0.9・Bepu 0.8・Control 0.5・RunMass 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3
- 種 2 の 20.63 s: **12.5**（破片 0、GC0 0）: Weapons 11.2・SweepRun 10.5・RunCut 10.3・KernelBlow 6.9・ContactOther 5.2・KernelPrepare 3.4・WeaponClash 3.0・ContactClash 3.0・KernelPrepareMiss 2.5・ContactSelf 2.3・KernelBlowMiss 1.1・Bepu 0.6・ContactRepass 0.6・Control 0.5・DriveFighter 0.3・ApplyControl 0.3・Snap 0.3
- 種 1 の 15.40 s: **11.5**（破片 0、GC0 0）: Weapons 9.9・SweepRun 8.8・RunCut 8.4・KernelBlow 7.0・ContactOther 6.6・ContactSelf 1.6・KernelPrepare 1.4・WeaponClash 1.2・ContactClash 1.2・Bepu 0.6・Snap 0.5・Control 0.5・SnapFind 0.5・KernelPrepareMiss 0.5・FighterSplit 0.4・RunMass 0.4・DriveFighter 0.4・ApplyControl 0.3
- 種 2 の 16.32 s: **11.1**（破片 0、GC0 0）: Weapons 9.6・SweepRun 8.8・RunCut 8.5・KernelBlow 5.7・ContactOther 5.4・WeaponClash 3.4・ContactClash 3.4・KernelPrepare 2.8・KernelPrepareMiss 1.7・KernelBlowMiss 0.7・Bepu 0.7・ContactSelf 0.5・Control 0.5・DriveFighter 0.3・ApplyControl 0.3・Snap 0.3
- 種 2 の 1.77 s: **10.9**（破片 0、GC0 0）: Weapons 9.9・SweepRun 8.6・RunCut 8.2・ContactOther 5.2・KernelBlow 4.9・WeaponClash 3.4・ContactClash 3.4・KernelPrepare 3.3・KernelPrepareMiss 2.7・KernelBlowMiss 1.4・ContactRepass 0.8・Bepu 0.6・Snap 0.5・Control 0.4・Cut 0.3
- 種 2 の 29.98 s: **10.9**（破片 0、GC0 0）: Weapons 9.2・SweepRun 8.6・RunCut 8.1・ContactOther 7.1・KernelBlow 6.3・KernelPrepare 1.8・KernelPrepareMiss 1.3・Control 0.9・WeaponClash 0.8・ContactClash 0.8・ContactSelf 0.6・Bepu 0.6・KernelBlowMiss 0.5・Perception 0.5・DriveFighter 0.4・RunMass 0.4・ApplyControl 0.4・ContactRepass 0.3
- 種 1 の 14.45 s: **10.8**（破片 0、GC0 1）: Weapons 9.1・SweepRun 7.9・RunCut 7.6・ContactOther 4.6・KernelBlow 4.3・KernelPrepare 3.2・WeaponClash 3.0・ContactClash 3.0・KernelPrepareMiss 2.0・Control 0.7・ContactSelf 0.7・Bepu 0.6・ContactRepass 0.5・Snap 0.5・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・SnapFind 0.4
- 種 2 の 20.67 s: **10.6**（破片 0、GC0 0）: Weapons 9.3・SweepRun 8.6・RunCut 8.3・KernelBlow 5.4・ContactOther 5.2・KernelPrepare 2.9・WeaponClash 2.5・ContactClash 2.5・KernelPrepareMiss 2.3・KernelBlowMiss 1.4・ContactSelf 0.9・Bepu 0.6・ContactRepass 0.6・Control 0.4・DriveFighter 0.3

