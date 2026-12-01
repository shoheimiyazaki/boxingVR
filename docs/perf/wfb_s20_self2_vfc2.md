## perf vfc2（2026-12-01 18:26、GRANDEDESKTOP）

種 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20 × 最大 30 秒、36000 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 106.2 s。物理 113・判断 78。
チェックサム（計測あり）: a5e9917b5750cc75 c152d0279b98717 f8a980060e45ca20 d0ba945fab4a437b 1ff495ea01d21711 4307e1c41bf01783 d1192bbe0e8f835f 6566d47271612052 1e35d5cfd4ce77a1 342d6a97b3936175 3f232bcb1d5a1f7c 4660163676e250c3 a8d2127f4ada1d63 a663daaeba7c4398 1309e43c58d0ba22 3e0025ecc4c3eacf 7b919c58e44fd22d 4f8d513f4b364b74 4d252b823e545bb3 7d71957adda1db0c
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.87 | 2.37 | 6.38 | 9.54 | 37.21 | 0.1% | 1743 / 10 |
| 飛んでいる破片の数（描画の粒） | 172 | 148 | 472 | 758 | 1293 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.473 | 16.5% | 0.63 | 0.65 | 8.46 |
| 　Perception | 0.077 | 2.7% | 0.12 | 0.11 | 1.12 |
| 　BotRead | 0.059 | 2.1% | 0.11 | 0.08 | 8.01 |
| 　BotPerceive | 0.004 | 0.1% | 0.00 | 0.00 | 0.67 |
| 　BotRead2 | 0.001 | 0.0% | 0.00 | 0.00 | 0.28 |
| 　BotChoose | 0.001 | 0.0% | 0.00 | 0.00 | 0.41 |
| 　BotExecute | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　DriveFighter | 0.323 | 11.3% | 0.38 | 0.45 | 4.51 |
| 　ApplyControl | 0.310 | 10.8% | 0.34 | 0.34 | 3.63 |
| 　FighterStamina | 0.046 | 1.6% | 0.05 | 0.05 | 2.18 |
| 　FighterStanding | 0.208 | 7.3% | 0.19 | 0.22 | 3.40 |
| 　FighterDown | 0.025 | 0.9% | 0.05 | 0.03 | 2.31 |
| 　ControlTail | 0.012 | 0.4% | 0.03 | 0.02 | 3.10 |
| PreBepu | 0.022 | 0.8% | 0.03 | 0.02 | 0.58 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.30 |
| Bepu | 0.621 | 21.7% | 0.80 | 1.01 | 8.57 |
| CanvasImpacts | 0.008 | 0.3% | 0.03 | 0.01 | 6.05 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.01 | 0.28 |
| Weapons | 1.632 | 56.9% | 10.49 | 19.34 | 36.14 |
| 　MayTouch | 0.026 | 0.9% | 0.03 | 0.03 | 0.43 |
| 　SweepSetup | 0.072 | 2.5% | 0.15 | 0.13 | 3.04 |
| 　SetupRelative | 0.023 | 0.8% | 0.03 | 0.02 | 0.18 |
| 　SetupFar | 0.012 | 0.4% | 0.02 | 0.02 | 0.19 |
| 　SweepRun | 1.409 | 49.1% | 10.00 | 18.73 | 35.14 |
| 　RunCut | 1.385 | 48.3% | 9.82 | 18.50 | 34.95 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 1.33 |
| 　RunMass | 0.019 | 0.7% | 0.15 | 0.21 | 0.67 |
| 　Snap | 0.049 | 1.7% | 0.17 | 0.22 | 1.74 |
| 　SnapStiffness | 0.006 | 0.2% | 0.03 | 0.07 | 1.19 |
| 　SnapFind | 0.042 | 1.5% | 0.12 | 0.12 | 0.46 |
| 　SnapSplit | 0.000 | 0.0% | 0.01 | 0.03 | 1.18 |
| 　Bend | 0.005 | 0.2% | 0.02 | 0.02 | 0.73 |
| 　Cut | 0.011 | 0.4% | 0.07 | 0.10 | 1.09 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.04 | 0.54 |
| 　WeaponClash | 0.065 | 2.3% | 0.26 | 0.42 | 9.43 |
| 　ClashAfter | 0.000 | 0.0% | 0.01 | 0.03 | 1.45 |
| 　ClashPush | 0.016 | 0.6% | 0.02 | 0.02 | 0.94 |
| 　ContactSelf | 0.909 | 31.7% | 7.92 | 15.40 | 23.65 |
| 　ContactOther | 0.498 | 17.4% | 1.85 | 3.18 | 35.52 |
| 　ContactRepass | 0.064 | 2.2% | 0.29 | 0.14 | 5.70 |
| 　ContactClash | 0.042 | 1.5% | 0.22 | 0.36 | 8.50 |
| Disconnect | 0.001 | 0.0% | 0.01 | 0.01 | 0.50 |
| Kicks | 0.044 | 1.5% | 0.10 | 0.04 | 6.36 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 1.55 |
| FighterSplit | 0.032 | 1.1% | 0.22 | 0.24 | 4.42 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.09 |
| PostStep | 0.021 | 0.7% | 0.04 | 0.04 | 1.42 |
| 　PostDebris | 0.018 | 0.6% | 0.04 | 0.03 | 0.23 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 1.39 |
| 　KernelPrepare | 0.604 | 21.0% | 1.34 | 1.10 | 6.24 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.08 |
| 　KernelBlow | 0.775 | 27.0% | 8.46 | 17.38 | 33.78 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.02 | 1.33 |
| 　KernelPrepareMiss | 0.467 | 16.3% | 0.87 | 0.60 | 5.90 |
| 　KernelBlowMiss | 0.116 | 4.0% | 0.65 | 0.58 | 9.71 |
| 　CacheFilled | 0.001 | 0.0% | 0.02 | 0.04 | 1.71 |
| 　CacheDistance | 0.002 | 0.1% | 0.02 | 0.01 | 1.19 |
| 　CacheBeam | 0.002 | 0.1% | 0.03 | 0.06 | 1.16 |
| 　BlowOverlap | 0.071 | 2.5% | 1.96 | 4.55 | 6.94 |
| 　BlowGive | 0.003 | 0.1% | 0.10 | 0.27 | 0.72 |
| 　BlowPatch | 0.186 | 6.5% | 3.87 | 9.14 | 25.67 |
| 　BlowStep | 0.024 | 0.8% | 0.57 | 1.43 | 3.53 |
| 　BlowFinish | 0.031 | 1.1% | 0.05 | 0.02 | 0.74 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.3 / 4.5 | 2.7 / 5.8 | 51% | 0.909 / 15.40 | 81% |
| 相手の体（最初の掃き） | 8.8 / 6.8 | 3.5 / 4.0 | 35% | 0.498 / 3.18 | 17% |
| 掃き直し（2 回目以降） | 0.8 / 1.0 | 0.9 / 1.2 | 11% | 0.064 / 0.14 | 1% |
| 武器どうし | 10.3 / 4.5 | 0.3 / 0.3 | 3% | 0.042 / 0.36 | 2% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 8 / 15、Candidates 10658 / 23506、ScanSamples 110 / 488、ChunksTested 203 / 951、BridgeCells 0 / 0、FilledRebuildCells 213 / 4461、BeamRebuildCells 95 / 2719、DistanceRebuildCells 165 / 2968、ChunksCleared 291 / 1082、NearSweepsSelf 3 / 6、NearSweepsOther 4 / 6、NearSweepsRepass 1 / 2、NearSweepsClash 0 / 1、CallsSelf 2 / 4、CallsOther 9 / 8、CallsRepass 1 / 2、CallsClash 10 / 6、SweepSamples 116 / 635、RunSamples 7 / 92

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 7 の 6.88 s: **37.2**（破片 0、GC0 1）: Weapons 36.1・ContactOther 35.5・SweepRun 35.1・RunCut 34.9・KernelBlow 33.8・BlowPatch 25.7・BlowOverlap 4.4・BlowStep 1.5・KernelPrepare 1.1・Bepu 0.6・KernelPrepareMiss 0.5・Cut 0.5・Control 0.4
- 種 20 の 5.27 s: **25.0**（破片 0、GC0 0）: Weapons 23.8・ContactSelf 23.6・SweepRun 23.5・RunCut 23.3・KernelBlow 22.5・BlowPatch 9.8・BlowOverlap 6.9・BlowStep 3.5・KernelPrepare 0.8・BlowGive 0.7・KernelBlowMiss 0.6・Bepu 0.6・Control 0.4・KernelPrepareMiss 0.4
- 種 15 の 9.03 s: **24.7**（破片 0、GC0 0）: Weapons 22.8・SweepRun 22.5・ContactSelf 22.5・RunCut 22.4・KernelBlow 21.5・BlowPatch 11.1・BlowOverlap 6.6・BlowStep 2.1・KernelPrepare 0.8・Control 0.7・Bepu 0.6・BlowGive 0.5・FighterSplit 0.4・BotRead 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 6 の 22.87 s: **23.3**（破片 0、GC0 1）: Weapons 21.2・SweepRun 19.1・RunCut 18.7・KernelBlow 17.1・ContactSelf 11.5・ContactOther 8.6・BlowPatch 8.1・BlowOverlap 3.6・KernelPrepare 1.6・Snap 1.1・KernelBlowMiss 1.1・BlowStep 1.0・CacheBeam 1.0・SnapStiffness 1.0・Bepu 0.9・KernelPrepareMiss 0.8・ContactRepass 0.7・Control 0.6・SweepSetup 0.5・FighterSplit 0.4・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3
- 種 8 の 19.12 s: **22.3**（破片 0、GC0 1）: Weapons 20.8・ContactSelf 20.6・SweepRun 20.3・RunCut 20.1・KernelBlow 19.4・BlowPatch 10.7・BlowOverlap 5.5・BlowStep 1.6・KernelPrepare 0.7・Bepu 0.7・Control 0.4・KernelBlowMiss 0.4・KernelPrepareMiss 0.4・FighterSplit 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 14 の 8.97 s: **22.3**（破片 0、GC0 0）: Weapons 20.8・ContactSelf 20.5・SweepRun 20.1・RunCut 19.8・KernelBlow 18.9・BlowPatch 9.6・BlowOverlap 5.6・BlowStep 1.6・KernelPrepare 0.8・Bepu 0.6・Control 0.5・DriveFighter 0.4・ApplyControl 0.4・RunMass 0.3・KernelBlowMiss 0.3・BlowGive 0.3
- 種 3 の 5.27 s: **21.8**（破片 0、GC0 0）: Weapons 20.5・ContactSelf 20.4・SweepRun 20.3・RunCut 20.1・KernelBlow 19.4・BlowPatch 8.6・BlowOverlap 5.8・BlowStep 2.8・KernelPrepare 0.8・BlowGive 0.6・KernelBlowMiss 0.6・Bepu 0.5・Control 0.5・KernelPrepareMiss 0.4・DriveFighter 0.3
- 種 1 の 8.75 s: **21.4**（破片 0、GC0 0）: Weapons 20.1・ContactSelf 20.0・SweepRun 19.8・RunCut 19.5・KernelBlow 18.7・BlowPatch 8.6・BlowOverlap 5.6・BlowStep 2.1・KernelPrepare 0.8・Bepu 0.6・KernelBlowMiss 0.5・Control 0.4・BlowGive 0.4・RunMass 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 18 の 21.33 s: **21.3**（破片 0、GC0 0）: Weapons 19.5・ContactSelf 19.4・SweepRun 19.4・RunCut 19.2・KernelBlow 17.9・BlowPatch 8.6・BlowOverlap 5.3・BlowStep 2.0・KernelPrepare 1.2・KernelPrepareMiss 0.9・KernelBlowMiss 0.8・FighterSplit 0.5・Bepu 0.5・Control 0.5・BlowGive 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 16.80 s: **21.1**（破片 1、GC0 0）: Weapons 17.1・ContactSelf 17.0・SweepRun 16.8・RunCut 16.7・KernelBlow 15.0・BlowPatch 7.2・BlowOverlap 4.2・Control 2.9・DriveFighter 2.5・KernelPrepare 1.7・KernelBlowMiss 1.5・KernelPrepareMiss 1.0・Bepu 0.8・BlowStep 0.8・ApplyControl 0.3

