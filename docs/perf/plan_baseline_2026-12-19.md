## perf fist（2026-12-19 22:57、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.8 s。物理 152・判断 131。
チェックサム（計測あり）: 6d87c68708ca0f08 / 計測なし: 6d87c68708ca0f08（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.78 | 4.25 | 8.40 | 10.45 | 12.68 | 0.0% | 23 / 0 |
| 描画の詰め（CPU） | 2.10 | 2.02 | 3.12 | 3.68 | 103.63 | | |
| 　うちボクセル（FillVoxels） | 2.05 | 1.99 | 3.08 | 3.60 | 71.73 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.096 | 22.9% | 1.80 | 1.80 | 9.88 |
| 　Perception | 0.205 | 4.3% | 0.26 | 0.26 | 1.13 |
| 　BotRead | 0.178 | 3.7% | 0.24 | 0.24 | 1.42 |
| 　BotPerceive | 0.057 | 1.2% | 0.12 | 0.12 | 0.66 |
| 　BotRead2 | 0.014 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　BotChoose | 0.010 | 0.2% | 0.01 | 0.01 | 0.15 |
| 　BotExecute | 0.016 | 0.3% | 0.02 | 0.02 | 0.09 |
| 　DriveFighter | 0.691 | 14.5% | 1.27 | 1.27 | 8.58 |
| 　ApplyControl | 0.669 | 14.0% | 1.24 | 1.24 | 8.54 |
| 　FighterStamina | 0.099 | 2.1% | 0.32 | 0.32 | 5.11 |
| 　FighterStanding | 0.455 | 9.5% | 0.48 | 0.48 | 4.07 |
| 　ControlTail | 0.019 | 0.4% | 0.02 | 0.02 | 0.93 |
| PreBepu | 0.037 | 0.8% | 0.04 | 0.04 | 0.13 |
| 　Remember | 0.020 | 0.4% | 0.02 | 0.02 | 0.11 |
| Bepu | 0.884 | 18.5% | 1.23 | 1.23 | 1.65 |
| CanvasImpacts | 0.015 | 0.3% | 0.01 | 0.01 | 0.05 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.02 |
| Weapons | 1.838 | 38.5% | 6.73 | 6.73 | 8.51 |
| 　MayTouch | 0.028 | 0.6% | 0.04 | 0.04 | 0.12 |
| 　SweepSetup | 0.098 | 2.1% | 0.34 | 0.34 | 1.40 |
| 　SetupRelative | 0.016 | 0.3% | 0.04 | 0.04 | 0.12 |
| 　SetupFar | 0.050 | 1.0% | 0.18 | 0.18 | 0.24 |
| 　SweepRun | 1.023 | 21.4% | 4.95 | 4.95 | 6.52 |
| 　RunCut | 1.019 | 21.3% | 4.92 | 4.92 | 6.49 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.000 | 0.0% | 0.01 | 0.01 | 0.24 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.006 | 0.1% | 0.04 | 0.04 | 0.35 |
| 　Cut | 0.040 | 0.8% | 0.37 | 0.37 | 1.50 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　WeaponClash | 0.431 | 9.0% | 1.46 | 1.46 | 2.65 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　ClashPush | 0.185 | 3.9% | 0.48 | 0.48 | 0.77 |
| 　ContactOther | 0.909 | 19.0% | 4.40 | 4.40 | 5.84 |
| 　ContactClash | 0.236 | 4.9% | 0.97 | 0.97 | 2.23 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 1.20 |
| FighterSplit | 0.032 | 0.7% | 0.10 | 0.10 | 1.62 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.02 |
| PostStep | 0.849 | 17.8% | 1.23 | 1.23 | 2.20 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostWounds | 0.844 | 17.7% | 1.22 | 1.22 | 2.20 |
| 　PostSwings | 0.003 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.416 | 8.7% | 0.96 | 0.96 | 9.79 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.624 | 34.0% | 3.99 | 3.99 | 57.15 |
| 　KernelPrepare | 0.679 | 14.2% | 2.76 | 2.76 | 4.22 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　KernelBlow | 0.329 | 6.9% | 2.12 | 2.12 | 4.29 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.597 | 12.5% | 2.22 | 2.22 | 4.16 |
| 　KernelBlowMiss | 0.084 | 1.8% | 0.34 | 0.34 | 0.66 |
| 　CacheDistance | 0.002 | 0.1% | 0.04 | 0.04 | 0.70 |
| 　CacheBeam | 0.001 | 0.0% | 0.00 | 0.00 | 0.29 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.023 | 0.5% | 0.16 | 0.16 | 0.38 |
| 　BlowStep | 0.003 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　BlowFinish | 0.021 | 0.4% | 0.17 | 0.17 | 0.75 |
| （枠の外） | 0.009 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.0 / 24.3 | 8.4 / 33.9 | 82% | 0.909 / 4.40 | 82% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.5 / 17.8 | 1.8 / 7.7 | 18% | 0.236 / 0.97 | 18% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 12.7 | Control 9.9 | gen0 |  |
| 1 | 84 | 1.40 | 12.4 | Control 6.2 | gen0 |  |
| 1 | 2245 | 37.42 | 12.2 | Weapons 8.0 |  |  |
| 1 | 239 | 3.98 | 12.1 | Weapons 8.5 |  | 削り 1 |
| 1 | 709 | 11.82 | 11.8 | Weapons 8.0 |  |  |
| 1 | 89 | 1.48 | 11.7 | Weapons 7.0 |  |  |
| 1 | 2243 | 37.38 | 11.6 | Weapons 7.4 |  |  |
| 1 | 2244 | 37.40 | 11.3 | Weapons 8.1 |  |  |
| 1 | 707 | 11.78 | 11.1 | Weapons 6.7 |  |  |
| 1 | 2363 | 39.38 | 11.0 | Weapons 7.7 |  |  |
| 1 | 2361 | 39.35 | 11.0 | Weapons 7.9 |  |  |
| 1 | 2359 | 39.32 | 11.0 | Weapons 7.4 |  |  |
| 1 | 1763 | 29.38 | 10.9 | Weapons 6.4 |  |  |
| 1 | 1767 | 29.45 | 10.9 | Weapons 6.7 |  |  |
| 1 | 1413 | 23.55 | 10.9 | Weapons 6.7 |  |  |
| 1 | 1761 | 29.35 | 10.8 | Weapons 6.3 |  |  |
| 1 | 1765 | 29.42 | 10.8 | Weapons 6.5 |  |  |
| 1 | 708 | 11.80 | 10.8 | Weapons 7.5 |  |  |
| 1 | 713 | 11.88 | 10.6 | Weapons 6.7 |  |  |
| 1 | 1764 | 29.40 | 10.6 | Weapons 7.1 |  |  |
| 1 | 1415 | 23.58 | 10.6 | Weapons 6.1 |  |  |
| 1 | 711 | 11.85 | 10.5 | Weapons 6.5 |  |  |
| 1 | 1417 | 23.62 | 10.5 | Weapons 6.1 |  |  |
| 1 | 1766 | 29.43 | 10.5 | Weapons 7.0 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 42、Candidates 9405 / 38219、ScanSamples 46 / 171、ChunksTested 79 / 386、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 11 / 51、DistanceRebuildCells 74 / 1139、ChunksCleared 18 / 66、NearSweepsSelf 0 / 0、NearSweepsOther 8 / 34、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 8、CallsSelf 0 / 0、CallsOther 17 / 24、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 40 / 163、RunSamples 1 / 8

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **12.7**（破片 0、GC0 1）: RenderBridges 57.1・Control 9.9・RenderParts 9.8・DriveFighter 8.6・ApplyControl 8.5・FighterSplit 1.6・Bepu 0.7・Perception 0.7・BotRead 0.6・FighterStanding 0.5・BotPerceive 0.4・Weapons 0.4
- 種 1 の 1.40 s: **12.4**（破片 0、GC0 1）: Control 6.2・DriveFighter 5.7・ApplyControl 5.7・FighterStamina 5.1・Weapons 4.7・SweepRun 3.2・RunCut 3.2・ContactOther 2.7・KernelPrepare 2.4・KernelPrepareMiss 2.2・RenderBridges 1.9・WeaponClash 1.4・Bepu 1.0・ContactClash 1.0・KernelBlow 0.8・RenderParts 0.5・FighterStanding 0.5・PostStep 0.4・PostWounds 0.4・ClashPush 0.4・SweepSetup 0.3
- 種 1 の 37.42 s: **12.2**（破片 0、GC0 0）: Weapons 8.0・SweepRun 6.5・RunCut 6.4・ContactOther 5.5・KernelBlow 4.2・KernelPrepare 2.2・RenderBridges 1.8・PostStep 1.7・PostWounds 1.7・WeaponClash 1.7・ContactClash 1.3・Control 1.3・Bepu 1.1・KernelPrepareMiss 0.9・DriveFighter 0.8・ApplyControl 0.7・BlowFinish 0.5・FighterStanding 0.5・ClashPush 0.4
- 種 1 の 3.98 s: **12.1**（破片 0、GC0 0）: Weapons 8.5・ContactOther 4.9・SweepRun 4.7・RunCut 4.4・KernelPrepare 3.3・KernelPrepareMiss 3.1・RenderBridges 1.9・WeaponClash 1.7・Cut 1.5・Control 1.3・Bepu 1.2・KernelBlow 1.1・PostStep 1.1・PostWounds 1.0・SweepSetup 1.0・ContactClash 0.9・ClashPush 0.7・DriveFighter 0.7・ApplyControl 0.7・CacheDistance 0.7・RenderParts 0.6・FighterStanding 0.5・BotRead 0.4・KernelBlowMiss 0.4
- 種 1 の 11.82 s: **11.8**（破片 0、GC0 0）: Weapons 8.0・SweepRun 6.0・RunCut 6.0・ContactOther 5.7・KernelBlow 3.1・KernelPrepare 2.8・KernelPrepareMiss 2.1・RenderBridges 1.8・Control 1.4・RenderParts 1.4・Bepu 1.2・PostStep 1.1・PostWounds 1.1・WeaponClash 1.1・DriveFighter 0.7・ApplyControl 0.7・Cut 0.7・ContactClash 0.7・FighterStanding 0.5・ClashPush 0.4・BotRead 0.3・SweepSetup 0.3・Perception 0.3・KernelBlowMiss 0.3
- 種 1 の 1.48 s: **11.7**（破片 0、GC0 0）: Weapons 7.0・SweepRun 5.2・RunCut 5.2・ContactOther 4.4・KernelBlow 2.6・KernelPrepare 2.5・RenderBridges 2.2・WeaponClash 1.8・Control 1.6・KernelPrepareMiss 1.6・Bepu 1.6・ContactClash 1.3・PostStep 1.3・PostWounds 1.3・DriveFighter 0.8・ApplyControl 0.8・RenderParts 0.7・FighterStanding 0.5・SweepSetup 0.5・BotRead 0.5・KernelBlowMiss 0.5・ClashPush 0.4・Cut 0.3・BlowFinish 0.3
- 種 1 の 37.38 s: **11.6**（破片 0、GC0 0）: Weapons 7.4・SweepRun 5.9・RunCut 5.8・ContactOther 4.9・KernelBlow 3.7・KernelPrepare 2.1・WeaponClash 1.8・PostStep 1.8・PostWounds 1.7・RenderBridges 1.7・ContactClash 1.4・Control 1.2・Bepu 1.1・KernelPrepareMiss 1.1・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.5・ClashPush 0.4・BlowPatch 0.4・BlowFinish 0.4・Perception 0.3
- 種 1 の 37.40 s: **11.3**（破片 0、GC0 0）: Weapons 8.1・SweepRun 6.5・RunCut 6.5・ContactOther 5.8・KernelBlow 4.3・KernelPrepare 2.2・RenderBridges 2.0・WeaponClash 1.4・Control 1.2・RenderParts 1.2・Bepu 1.1・ContactClash 1.0・KernelPrepareMiss 1.0・PostStep 0.7・PostWounds 0.7・DriveFighter 0.7・ApplyControl 0.7・BlowFinish 0.5・FighterStanding 0.5・ClashPush 0.4・Perception 0.3・Cut 0.3・BlowPatch 0.3
- 種 1 の 11.78 s: **11.1**（破片 0、GC0 0）: Weapons 6.7・ContactOther 4.9・SweepRun 4.8・RunCut 4.8・KernelBlow 2.8・KernelPrepare 2.0・RenderBridges 1.6・Control 1.6・KernelPrepareMiss 1.4・Bepu 1.4・PostStep 1.3・PostWounds 1.3・WeaponClash 0.8・RenderParts 0.7・DriveFighter 0.7・ApplyControl 0.7・Cut 0.6・BotRead 0.5・FighterStanding 0.5・ClashPush 0.4・BotPerceive 0.4・Perception 0.3・ContactClash 0.3・BlowPatch 0.3・SweepSetup 0.3
- 種 1 の 39.38 s: **11.0**（破片 0、GC0 0）: Weapons 7.7・SweepRun 5.7・RunCut 5.7・ContactOther 4.8・KernelBlow 3.5・KernelPrepare 2.2・WeaponClash 1.7・RenderBridges 1.7・ContactClash 1.3・KernelPrepareMiss 1.3・Control 1.1・PostStep 1.1・PostWounds 1.1・Bepu 1.0・DriveFighter 0.7・Cut 0.7・ApplyControl 0.7・RenderParts 0.7・FighterStanding 0.5・ClashPush 0.4・BlowPatch 0.4・KernelBlowMiss 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **103.6**（ボクセル 71.7）
- 種 1 の 0.02 s（1 フレーム目）: **9.5**（ボクセル 8.2）
- 種 1 の 0.03 s（2 フレーム目）: **5.8**（ボクセル 5.7）
- 種 1 の 0.18 s（11 フレーム目）: **5.7**（ボクセル 5.7）
- 種 1 の 0.15 s（9 フレーム目）: **5.7**（ボクセル 5.6）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **9.5**、p99 3.7

## perf katana（2026-12-19 22:58、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 25.2 s。物理 152・判断 131。
チェックサム（計測あり）: fddc7b607f40389e / 計測なし: fddc7b607f40389e（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 8.51 | 8.13 | 16.79 | 21.11 | 25.95 | 5.2% | 37 / 1 |
| 描画の詰め（CPU） | 1.83 | 1.68 | 3.01 | 4.12 | 110.61 | | |
| 　うちボクセル（FillVoxels） | 1.43 | 1.27 | 2.62 | 3.86 | 77.06 | | |
| 飛んでいる破片の数（描画の粒） | 179 | 158 | 437 | 575 | 576 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.126 | 13.2% | 1.40 | 1.40 | 6.39 |
| 　Perception | 0.265 | 3.1% | 0.47 | 0.47 | 1.28 |
| 　BotRead | 0.041 | 0.5% | 0.03 | 0.03 | 0.17 |
| 　DriveFighter | 0.798 | 9.4% | 0.88 | 0.88 | 6.04 |
| 　ApplyControl | 0.708 | 8.3% | 0.77 | 0.77 | 5.44 |
| 　FighterStamina | 0.088 | 1.0% | 0.09 | 0.09 | 1.29 |
| 　FighterStanding | 0.505 | 5.9% | 0.57 | 0.57 | 1.95 |
| 　FighterDown | 0.011 | 0.1% | 0.00 | 0.00 | 0.10 |
| 　ControlTail | 0.016 | 0.2% | 0.02 | 0.02 | 0.84 |
| PreBepu | 0.043 | 0.5% | 0.04 | 0.04 | 0.10 |
| 　Remember | 0.022 | 0.3% | 0.02 | 0.02 | 0.08 |
| Bepu | 0.965 | 11.3% | 1.11 | 1.11 | 1.44 |
| CanvasImpacts | 0.017 | 0.2% | 0.02 | 0.02 | 0.20 |
| FistHits | 0.004 | 0.0% | 0.01 | 0.01 | 0.02 |
| Weapons | 3.440 | 40.4% | 12.93 | 12.93 | 19.94 |
| 　MayTouch | 0.061 | 0.7% | 0.10 | 0.10 | 0.13 |
| 　SweepSetup | 0.253 | 3.0% | 0.72 | 0.72 | 2.86 |
| 　SetupRelative | 0.059 | 0.7% | 0.10 | 0.10 | 0.14 |
| 　SetupFar | 0.100 | 1.2% | 0.27 | 0.27 | 0.36 |
| 　SweepRun | 2.480 | 29.1% | 10.27 | 10.27 | 15.71 |
| 　RunCut | 2.428 | 28.5% | 9.97 | 9.97 | 15.40 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　RunMass | 0.041 | 0.5% | 0.28 | 0.28 | 1.00 |
| 　Snap | 0.119 | 1.4% | 0.47 | 0.47 | 4.22 |
| 　SnapStiffness | 0.015 | 0.2% | 0.13 | 0.13 | 2.21 |
| 　SnapFind | 0.102 | 1.2% | 0.27 | 0.27 | 0.45 |
| 　SnapSplit | 0.001 | 0.0% | 0.07 | 0.07 | 1.60 |
| 　Bend | 0.005 | 0.1% | 0.02 | 0.02 | 0.36 |
| 　Cut | 0.020 | 0.2% | 0.07 | 0.07 | 0.64 |
| 　Debris | 0.003 | 0.0% | 0.02 | 0.02 | 0.09 |
| 　WeaponClash | 0.431 | 5.1% | 2.46 | 2.46 | 11.67 |
| 　ClashAfter | 0.001 | 0.0% | 0.06 | 0.06 | 1.38 |
| 　ClashPush | 0.003 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　ContactSelf | 0.898 | 10.5% | 1.12 | 1.12 | 3.91 |
| 　ContactOther | 1.278 | 15.0% | 6.89 | 6.89 | 14.46 |
| 　ContactRepass | 0.325 | 3.8% | 1.21 | 1.21 | 3.63 |
| 　ContactClash | 0.405 | 4.8% | 2.37 | 2.37 | 10.25 |
| Disconnect | 0.004 | 0.1% | 0.08 | 0.08 | 1.14 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.059 | 0.7% | 0.18 | 0.18 | 1.69 |
| After | 0.009 | 0.1% | 0.01 | 0.01 | 0.10 |
| PostStep | 2.833 | 33.3% | 6.65 | 6.65 | 8.37 |
| 　PostDebris | 0.050 | 0.6% | 0.05 | 0.05 | 0.24 |
| 　PostWounds | 2.780 | 32.7% | 6.59 | 6.59 | 8.31 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.364 | 4.3% | 0.51 | 0.51 | 9.66 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.033 | 12.1% | 1.62 | 1.62 | 57.09 |
| 　KernelPrepare | 1.127 | 13.2% | 3.73 | 3.73 | 5.20 |
| 　KernelPose | 0.011 | 0.1% | 0.04 | 0.04 | 0.10 |
| 　KernelBlow | 1.280 | 15.0% | 6.16 | 6.16 | 12.31 |
| 　FinishReplay | 0.003 | 0.0% | 0.01 | 0.01 | 0.06 |
| 　KernelPrepareMiss | 0.815 | 9.6% | 2.74 | 2.74 | 4.81 |
| 　KernelBlowMiss | 0.286 | 3.4% | 1.34 | 1.34 | 4.54 |
| 　CacheFilled | 0.007 | 0.1% | 0.14 | 0.14 | 1.50 |
| 　CacheDistance | 0.004 | 0.0% | 0.06 | 0.06 | 1.01 |
| 　CacheBeam | 0.003 | 0.0% | 0.10 | 0.10 | 2.14 |
| 　BlowOverlap | 0.054 | 0.6% | 0.50 | 0.50 | 1.55 |
| 　BlowGive | 0.003 | 0.0% | 0.03 | 0.03 | 0.13 |
| 　BlowPatch | 0.180 | 2.1% | 1.44 | 1.44 | 8.03 |
| 　BlowStep | 0.028 | 0.3% | 0.22 | 0.22 | 0.79 |
| 　BlowFinish | 0.082 | 1.0% | 0.23 | 0.23 | 0.78 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.6 / 3.5 | 3.8 / 5.2 | 12% | 0.898 / 1.12 | 10% |
| 相手の体（最初の掃き） | 16.4 / 23.9 | 6.4 / 21.3 | 48% | 1.278 / 6.89 | 59% |
| 掃き直し（2 回目以降） | 2.1 / 3.5 | 2.9 / 10.8 | 24% | 0.325 / 1.21 | 10% |
| 武器どうし | 26.9 / 34.1 | 2.1 / 7.0 | 16% | 0.405 / 2.37 | 20% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 665 | 11.08 | 25.9 | Weapons 19.9 | gen0 | 武器 1 ・ 削り 1 ・ 自傷 1 |
| 1 | 1559 | 25.98 | 25.1 | Weapons 13.4 |  | 削り 3 ・ セル 6 ・ 自傷 3 |
| 1 | 667 | 11.12 | 24.3 | Weapons 18.3 |  | 武器 1 ・ 削り 1 ・ セル 8 ・ 自傷 1 ・ 落ちた破片 1 |
| 1 | 1865 | 31.08 | 24.2 | Weapons 13.1 | gen0 | 削り 2 ・ セル 4 ・ 自傷 2 |
| 1 | 1849 | 30.82 | 23.6 | Weapons 12.7 |  | 削り 2 ・ セル 12 ・ 自傷 1 |
| 1 | 1135 | 18.92 | 23.3 | Weapons 14.0 |  | 武器 1 ・ 削り 1 ・ セル 5 ・ 自傷 2 ・ 落ちた破片 4 |
| 1 | 1863 | 31.05 | 22.6 | Weapons 11.5 |  | 削り 1 ・ セル 10 ・ 自傷 2 ・ 落ちた破片 4 |
| 1 | 669 | 11.15 | 22.4 | Weapons 16.2 |  | 削り 2 ・ セル 13 |
| 1 | 1845 | 30.75 | 22.3 | Weapons 11.3 |  | 削り 3 ・ セル 8 ・ 自傷 1 |
| 1 | 668 | 11.13 | 22.2 | Weapons 18.1 |  | 削り 2 ・ セル 23 |
| 1 | 1861 | 31.02 | 22.1 | Weapons 11.0 |  | 自傷 2 ・ 落ちた破片 3 |
| 1 | 1853 | 30.88 | 22.1 | Weapons 11.2 |  | 自傷 2 |
| 1 | 1867 | 31.12 | 22.0 | Weapons 11.3 |  | 削り 1 ・ セル 1 ・ 自傷 2 ・ 落ちた破片 1 |
| 1 | 361 | 6.02 | 22.0 | Weapons 18.0 | gen0 | 削り 1 ・ セル 4 ・ 落ちた破片 1 |
| 1 | 1353 | 22.55 | 21.7 | Weapons 11.8 |  | 削り 1 ・ セル 20 |
| 1 | 1531 | 25.52 | 21.7 | Weapons 11.2 |  | 削り 3 ・ セル 4 ・ 自傷 2 |
| 1 | 1161 | 19.35 | 21.7 | Weapons 12.1 |  | 削り 1 ・ セル 5 ・ 自傷 2 ・ 落ちた破片 6 |
| 1 | 1851 | 30.85 | 21.7 | Weapons 10.6 |  | 削り 1 ・ セル 3 ・ 自傷 1 |
| 1 | 1857 | 30.95 | 21.5 | Weapons 10.5 |  | 削り 1 ・ セル 1 ・ 自傷 2 |
| 1 | 1841 | 30.68 | 21.3 | Weapons 10.3 |  | 削り 2 ・ セル 5 ・ 自傷 1 |
| 1 | 1557 | 25.95 | 21.3 | Weapons 11.0 |  | 削り 1 ・ セル 1 ・ 自傷 3 |
| 1 | 1137 | 18.95 | 21.2 | Weapons 12.0 |  | 削り 1 ・ セル 37 ・ 自傷 1 ・ 落ちた破片 6 |
| 1 | 1843 | 30.72 | 21.2 | Weapons 10.1 |  | 削り 3 ・ セル 4 ・ 自傷 2 |
| 1 | 1529 | 25.48 | 21.1 | Weapons 10.7 |  | 削り 1 ・ セル 1 ・ 自傷 2 ・ 落ちた破片 1 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 44、Candidates 11691 / 43379、ScanSamples 281 / 1161、ChunksTested 259 / 1052、BridgeCells 0 / 0、FilledRebuildCells 1666 / 37101、BeamRebuildCells 123 / 6730、DistanceRebuildCells 166 / 7084、ChunksCleared 325 / 1512、NearSweepsSelf 4 / 5、NearSweepsOther 6 / 21、NearSweepsRepass 3 / 11、NearSweepsClash 2 / 7、CallsSelf 4 / 3、CallsOther 16 / 24、CallsRepass 2 / 4、CallsClash 27 / 34、SweepSamples 294 / 1283、RunSamples 8 / 56

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 11.08 s: **25.9**（破片 2、GC0 1）: Weapons 19.9・WeaponClash 11.7・SweepRun 11.0・RunCut 11.0・ContactClash 10.2・KernelBlow 7.0・ContactOther 5.6・Snap 4.2・KernelPrepare 3.9・PostStep 3.1・PostWounds 3.1・KernelPrepareMiss 2.7・SweepSetup 2.2・BlowPatch 2.2・SnapStiffness 2.2・CacheBeam 2.1・KernelBlowMiss 2.0・SnapSplit 1.6・ClashAfter 1.4・RenderBridges 1.3・Control 1.3・Bepu 1.1・CacheDistance 1.0・ContactSelf 0.8・DriveFighter 0.8・ContactRepass 0.8・RenderParts 0.8・CacheFilled 0.8・ApplyControl 0.8・FighterStanding 0.6・BlowOverlap 0.5・SnapFind 0.4・Perception 0.4・Disconnect 0.3
- 種 1 の 25.98 s: **25.1**（破片 3、GC0 0）: Weapons 13.4・SweepRun 9.7・RunCut 8.8・PostStep 7.8・PostWounds 7.6・KernelBlow 5.2・WeaponClash 4.9・ContactClash 4.9・ContactOther 4.6・KernelPrepare 3.5・KernelPrepareMiss 2.2・SweepSetup 1.8・Control 1.6・ContactSelf 1.3・ContactRepass 1.3・CacheFilled 1.2・Disconnect 1.1・RenderBridges 1.1・Bepu 1.0・RenderParts 0.9・DriveFighter 0.9・KernelBlowMiss 0.9・RunMass 0.8・BlowPatch 0.8・ApplyControl 0.8・Perception 0.7・FighterStanding 0.6・Snap 0.5・BlowOverlap 0.4・SnapFind 0.3
- 種 1 の 11.12 s: **24.3**（破片 2、GC0 0）: Weapons 18.3・SweepRun 15.7・RunCut 15.4・ContactOther 11.2・KernelBlow 11.2・BlowPatch 4.5・KernelPrepare 4.1・WeaponClash 3.6・ContactClash 3.5・PostStep 3.1・PostWounds 3.1・KernelPrepareMiss 3.1・KernelBlowMiss 2.2・RenderBridges 1.8・Control 1.5・Bepu 1.3・RenderParts 1.1・ContactRepass 1.0・ContactSelf 1.0・DriveFighter 0.9・BlowOverlap 0.9・ApplyControl 0.8・FighterStanding 0.6・SweepSetup 0.6・Perception 0.5・BlowStep 0.4・Snap 0.3・SetupFar 0.3
- 種 1 の 31.08 s: **24.2**（破片 3、GC0 1）: Weapons 13.1・SweepRun 10.7・RunCut 10.3・PostStep 8.2・PostWounds 8.1・ContactOther 7.4・KernelBlow 5.9・KernelPrepare 4.3・KernelPrepareMiss 3.6・WeaponClash 1.9・ContactClash 1.9・KernelBlowMiss 1.8・RenderBridges 1.6・ContactSelf 1.4・ContactRepass 1.4・Bepu 1.2・Control 1.2・SweepSetup 1.0・DriveFighter 0.9・BlowPatch 0.9・RenderParts 0.8・ApplyControl 0.8・BlowFinish 0.6・FighterStanding 0.6・FighterSplit 0.4・BlowOverlap 0.4・RunMass 0.3・SetupFar 0.3
- 種 1 の 30.82 s: **23.6**（破片 3、GC0 0）: Weapons 12.7・SweepRun 10.7・RunCut 10.2・ContactOther 8.9・PostStep 8.2・PostWounds 8.2・KernelBlow 6.6・KernelPrepare 3.6・KernelPrepareMiss 2.3・Control 1.6・WeaponClash 1.4・ContactClash 1.4・BlowPatch 1.4・RenderBridges 1.1・Bepu 1.0・BlowOverlap 1.0・DriveFighter 0.9・ContactSelf 0.8・ApplyControl 0.8・KernelBlowMiss 0.8・Perception 0.7・ContactRepass 0.6・FighterStanding 0.6・SweepSetup 0.5・RunMass 0.5・Snap 0.4・SnapFind 0.4・RenderParts 0.3・BlowStep 0.3
- 種 1 の 18.92 s: **23.3**（破片 2、GC0 0）: Weapons 14.0・SweepRun 11.9・RunCut 11.7・ContactOther 8.0・KernelBlow 6.5・PostStep 6.4・PostWounds 6.4・KernelPrepare 5.1・KernelPrepareMiss 4.8・KernelBlowMiss 3.1・ContactRepass 2.5・ContactSelf 1.6・RenderBridges 1.4・Bepu 1.4・Control 1.2・BlowPatch 1.2・DriveFighter 0.9・BlowOverlap 0.8・ApplyControl 0.8・WeaponClash 0.7・ContactClash 0.7・SweepSetup 0.6・FighterStanding 0.6・RenderParts 0.5・SetupFar 0.4・Perception 0.3
- 種 1 の 31.05 s: **22.6**（破片 3、GC0 0）: Weapons 11.5・SweepRun 9.5・RunCut 9.3・PostStep 8.2・PostWounds 8.1・ContactOther 6.3・KernelBlow 4.6・KernelPrepare 4.6・KernelPrepareMiss 3.4・ContactRepass 1.9・Control 1.5・KernelBlowMiss 1.4・Bepu 1.3・WeaponClash 1.2・ContactClash 1.1・ContactSelf 1.1・RenderBridges 1.0・DriveFighter 0.9・ApplyControl 0.8・Perception 0.6・SweepSetup 0.6・FighterStanding 0.6・RenderParts 0.3・BlowPatch 0.3・SetupFar 0.3
- 種 1 の 11.15 s: **22.4**（破片 2、GC0 0）: Weapons 16.2・SweepRun 12.8・RunCut 12.4・KernelBlow 8.6・ContactOther 7.7・WeaponClash 4.6・ContactClash 4.6・KernelPrepare 3.7・PostStep 3.3・PostWounds 3.2・RenderBridges 3.0・KernelPrepareMiss 1.6・BlowPatch 1.5・Control 1.4・Bepu 1.1・ContactRepass 1.0・KernelBlowMiss 0.9・DriveFighter 0.9・RenderParts 0.8・ApplyControl 0.8・ContactSelf 0.6・BlowOverlap 0.6・SweepSetup 0.6・FighterStanding 0.6・Snap 0.5・BlowFinish 0.5・SnapFind 0.4・Perception 0.4・FighterSplit 0.4・BlowStep 0.4・RunMass 0.3
- 種 1 の 30.75 s: **22.3**（破片 3、GC0 0）: Weapons 11.3・SweepRun 9.1・RunCut 8.5・PostStep 8.2・PostWounds 8.2・ContactOther 6.4・KernelBlow 5.0・KernelPrepare 3.5・KernelPrepareMiss 3.1・RenderBridges 1.9・WeaponClash 1.8・ContactClash 1.7・KernelBlowMiss 1.4・Control 1.3・BlowPatch 1.1・ContactSelf 1.1・Bepu 1.0・ContactRepass 0.9・DriveFighter 0.8・SweepSetup 0.8・ApplyControl 0.7・FighterStanding 0.6・RunMass 0.5・BlowOverlap 0.5・Perception 0.4・FighterSplit 0.4・RenderParts 0.3・CacheDistance 0.3
- 種 1 の 11.13 s: **22.2**（破片 2、GC0 0）: Weapons 18.1・SweepRun 15.0・RunCut 14.7・KernelBlow 10.4・ContactOther 9.4・KernelPrepare 4.1・WeaponClash 4.1・ContactClash 4.0・KernelBlowMiss 3.9・KernelPrepareMiss 3.0・RenderBridges 2.8・BlowPatch 2.2・ContactSelf 1.9・Control 1.4・Bepu 1.2・PostStep 1.0・PostWounds 1.0・DriveFighter 0.9・BlowOverlap 0.8・RenderParts 0.8・ApplyControl 0.8・ContactRepass 0.7・FighterStanding 0.6・SweepSetup 0.5・BlowStep 0.5・Perception 0.4・FighterSplit 0.4・Snap 0.3・RunMass 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **110.6**（ボクセル 77.1）
- 種 1 の 0.02 s（1 フレーム目）: **11.5**（ボクセル 10.0）
- 種 1 の 0.25 s（15 フレーム目）: **7.1**（ボクセル 7.0）
- 種 1 の 1.17 s（70 フレーム目）: **7.0**（ボクセル 7.0）
- 種 1 の 0.22 s（13 フレーム目）: **6.5**（ボクセル 6.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **11.5**、p99 4.1

## perf katana（2026-12-19 22:59、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 16.6 s。物理 152・判断 131。
チェックサム（計測あり）: 2ae96f8859f680ca / 計測なし: 2ae96f8859f680ca（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.46 | 4.07 | 11.03 | 14.27 | 115.87 | 0.3% | 34 / 1 |
| 物理（隠した切り替えを除く） | 5.41 | 4.07 | 11.01 | 14.08 | 22.26 | 0.3% | |
| 隠した切り替え（1 回、暗転の間） | 115.87 | | | | 115.87 | | |
| 描画の詰め（CPU） | 1.32 | 1.27 | 2.59 | 3.59 | 102.14 | | |
| 　うちボクセル（FillVoxels） | 1.10 | 0.98 | 2.39 | 3.49 | 71.17 | | |
| 飛んでいる破片の数（描画の粒） | 88 | 39 | 449 | 607 | 613 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.092 | 20.0% | 1.23 | 1.23 | 6.25 |
| 　Perception | 0.161 | 2.9% | 0.18 | 0.18 | 1.28 |
| 　BotRead | 0.093 | 1.7% | 0.12 | 0.12 | 5.21 |
| 　DriveFighter | 0.817 | 15.0% | 0.91 | 0.91 | 5.93 |
| 　ApplyControl | 0.735 | 13.5% | 0.80 | 0.80 | 3.78 |
| 　FighterStamina | 0.084 | 1.5% | 0.08 | 0.08 | 0.20 |
| 　FighterStanding | 0.445 | 8.1% | 0.61 | 0.61 | 3.06 |
| 　FighterDown | 0.106 | 1.9% | 0.01 | 0.01 | 1.11 |
| 　ControlTail | 0.017 | 0.3% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.037 | 0.7% | 0.04 | 0.04 | 0.08 |
| 　Remember | 0.019 | 0.4% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.925 | 16.9% | 0.90 | 0.90 | 1.36 |
| CanvasImpacts | 0.015 | 0.3% | 0.01 | 0.01 | 0.44 |
| FistHits | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| Weapons | 1.943 | 35.6% | 10.88 | 10.88 | 19.09 |
| 　MayTouch | 0.031 | 0.6% | 0.05 | 0.05 | 0.11 |
| 　SweepSetup | 0.136 | 2.5% | 0.52 | 0.52 | 1.88 |
| 　SetupRelative | 0.036 | 0.7% | 0.09 | 0.09 | 0.15 |
| 　SetupFar | 0.046 | 0.8% | 0.19 | 0.19 | 0.32 |
| 　SweepRun | 1.372 | 25.1% | 8.51 | 8.51 | 16.14 |
| 　RunCut | 1.350 | 24.7% | 8.18 | 8.18 | 15.71 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.015 | 0.3% | 0.20 | 0.20 | 0.91 |
| 　Snap | 0.083 | 1.5% | 0.35 | 0.35 | 1.94 |
| 　SnapStiffness | 0.008 | 0.2% | 0.11 | 0.11 | 1.79 |
| 　SnapFind | 0.073 | 1.3% | 0.23 | 0.23 | 0.50 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 1.47 |
| 　Bend | 0.004 | 0.1% | 0.04 | 0.04 | 0.30 |
| 　Cut | 0.009 | 0.2% | 0.09 | 0.09 | 1.33 |
| 　Debris | 0.001 | 0.0% | 0.02 | 0.02 | 0.06 |
| 　WeaponClash | 0.177 | 3.2% | 1.62 | 1.62 | 5.03 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　ClashPush | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ContactSelf | 0.770 | 14.1% | 0.90 | 0.90 | 3.11 |
| 　ContactOther | 0.553 | 10.1% | 6.07 | 6.07 | 13.43 |
| 　ContactRepass | 0.129 | 2.4% | 0.91 | 0.91 | 1.83 |
| 　ContactClash | 0.169 | 3.1% | 1.60 | 1.60 | 4.95 |
| Disconnect | 0.003 | 0.0% | 0.01 | 0.01 | 0.35 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.045 | 0.8% | 0.16 | 0.16 | 1.63 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.02 |
| PostStep | 1.376 | 25.2% | 6.93 | 6.93 | 111.81 |
| 　PostDebris | 0.022 | 0.4% | 0.04 | 0.04 | 0.20 |
| 　PostWounds | 1.305 | 23.9% | 2.25 | 2.25 | 6.06 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.047 | 0.9% | 4.63 | 4.63 | 111.15 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 1.08 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.57 |
| 　RoundBodies | 0.034 | 0.6% | 3.45 | 3.45 | 82.78 |
| 　BodyGrid | 0.019 | 0.3% | 1.87 | 1.87 | 44.93 |
| 　BodyRigid | 0.002 | 0.0% | 0.17 | 0.17 | 4.10 |
| 　BodyParts | 0.004 | 0.1% | 0.44 | 0.44 | 10.45 |
| 　BodyBridges | 0.010 | 0.2% | 0.96 | 0.96 | 23.10 |
| 　RoundArm | 0.011 | 0.2% | 1.09 | 1.09 | 26.08 |
| 　RoundControl | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.276 | 5.1% | 0.69 | 0.69 | 9.22 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.804 | 14.7% | 1.90 | 1.90 | 52.70 |
| 　KernelPrepare | 0.605 | 11.1% | 2.88 | 2.88 | 4.98 |
| 　KernelPose | 0.006 | 0.1% | 0.04 | 0.04 | 0.08 |
| 　KernelBlow | 0.733 | 13.4% | 5.23 | 5.23 | 10.64 |
| 　FinishReplay | 0.003 | 0.1% | 0.13 | 0.13 | 2.82 |
| 　KernelPrepareMiss | 0.420 | 7.7% | 2.28 | 2.28 | 4.28 |
| 　KernelBlowMiss | 0.151 | 2.8% | 1.35 | 1.35 | 3.52 |
| 　CacheFilled | 0.003 | 0.1% | 0.11 | 0.11 | 1.18 |
| 　CacheDistance | 0.005 | 0.1% | 0.14 | 0.14 | 2.02 |
| 　CacheBeam | 0.004 | 0.1% | 0.26 | 0.26 | 3.53 |
| 　BlowOverlap | 0.028 | 0.5% | 0.62 | 0.62 | 2.10 |
| 　BlowGive | 0.002 | 0.0% | 0.03 | 0.03 | 0.15 |
| 　BlowPatch | 0.100 | 1.8% | 1.20 | 1.20 | 3.63 |
| 　BlowStep | 0.016 | 0.3% | 0.28 | 0.28 | 1.04 |
| 　BlowFinish | 0.051 | 0.9% | 0.10 | 0.10 | 0.41 |
| （枠の外） | 0.007 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.2 / 3.0 | 3.6 / 3.7 | 10% | 0.770 / 0.90 | 9% |
| 相手の体（最初の掃き） | 5.0 / 9.0 | 3.0 / 19.2 | 53% | 0.553 / 6.07 | 64% |
| 掃き直し（2 回目以降） | 1.4 / 2.8 | 1.4 / 8.3 | 23% | 0.129 / 0.91 | 10% |
| 武器どうし | 2.5 / 3.1 | 1.0 / 5.3 | 15% | 0.169 / 1.60 | 17% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 1117 | 18.62 | 115.9 | PostStep 111.8 | gen0 | 自傷 2 ・ ラウンド 1→2 |
| 2 | 111 | 1.85 | 22.3 | Weapons 19.1 |  | 削り 3 ・ セル 60 |
| 2 | 108 | 1.80 | 19.2 | Weapons 16.1 | gen2 | 武器 1 ・ 削り 1 ・ セル 46 ・ 自傷 1 ・ 落ちた破片 1 |
| 2 | 109 | 1.82 | 17.8 | Weapons 14.5 |  | 武器 1 ・ 削り 1 ・ セル 2 ・ 自傷 1 |
| 2 | 1383 | 23.05 | 17.6 | Weapons 13.2 |  | 削り 2 ・ セル 53 ・ 自傷 1 ・ 落ちた破片 13 |
| 2 | 1529 | 25.48 | 17.5 | Weapons 12.3 |  | 武器 1 ・ 削り 3 ・ セル 48 ・ 落ちた破片 1 |
| 2 | 1983 | 33.05 | 17.2 | Weapons 10.2 |  | 削り 2 ・ セル 11 ・ 自傷 1 |
| 2 | 2191 | 36.52 | 17.0 | Weapons 9.9 | gen0 | 武器 1 ・ 削り 1 ・ セル 65 |
| 2 | 1533 | 25.55 | 16.5 | Weapons 10.9 |  | 削り 2 ・ セル 3 |
| 2 | 1535 | 25.58 | 15.9 | Weapons 10.4 |  | 削り 1 ・ セル 1 |
| 2 | 1982 | 33.03 | 15.8 | Weapons 12.4 |  | 武器 1 ・ 削り 4 ・ セル 14 ・ 自傷 1 |
| 2 | 1756 | 29.27 | 15.7 | Weapons 12.7 |  | 武器 1 ・ 削り 2 ・ セル 5 |
| 2 | 1759 | 29.32 | 15.4 | Weapons 9.2 |  |  |
| 2 | 2007 | 33.45 | 15.2 | Weapons 8.3 |  | 削り 2 ・ セル 9 ・ 自傷 2 ・ 落ちた破片 5 |
| 2 | 1757 | 29.28 | 15.2 | Weapons 9.0 |  | 削り 1 ・ セル 2 |
| 2 | 1202 | 20.03 | 14.9 | Weapons 11.5 | gen0 | 武器 2 ・ 削り 1 ・ セル 10 ・ 自傷 2 |
| 2 | 2011 | 33.52 | 14.7 | Weapons 7.8 |  | 削り 5 ・ セル 7 ・ 自傷 2 ・ 落ちた破片 1 |
| 2 | 1963 | 32.72 | 14.6 | Weapons 7.9 |  | 削り 1 ・ セル 1 ・ 自傷 1 |
| 2 | 1381 | 23.02 | 14.6 | Weapons 10.3 |  | 削り 1 ・ セル 1 ・ 自傷 3 ・ 落ちた破片 5 |
| 2 | 1531 | 25.52 | 14.5 | Weapons 9.2 |  | 削り 1 ・ セル 8 |
| 2 | 110 | 1.83 | 14.4 | Weapons 11.7 |  |  |
| 2 | 1337 | 22.28 | 14.4 | Weapons 10.4 |  | 自傷 3 ・ 落ちた破片 9 |
| 2 | 1229 | 20.48 | 14.3 | Weapons 11.7 |  | 武器 1 ・ 削り 1 ・ セル 44 ・ 自傷 2 |
| 2 | 1358 | 22.63 | 14.3 | Weapons 11.1 |  | 削り 4 ・ セル 16 ・ 自傷 2 ・ 落ちた破片 6 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 9 / 37、Candidates 6232 / 29345、ScanSamples 183 / 1470、ChunksTested 146 / 1005、BridgeCells 0 / 0、FilledRebuildCells 981 / 30434、BeamRebuildCells 244 / 20355、DistanceRebuildCells 324 / 20412、ChunksCleared 260 / 1916、NearSweepsSelf 4 / 4、NearSweepsOther 3 / 19、NearSweepsRepass 1 / 8、NearSweepsClash 1 / 5、CallsSelf 3 / 3、CallsOther 5 / 9、CallsRepass 1 / 3、CallsClash 2 / 3、SweepSamples 185 / 1518、RunSamples 5 / 76

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 18.62 s: **115.9**（破片 0、GC0 2）: PostStep 111.8・PostRound 111.2・RoundBodies 82.8・BodyGrid 44.9・RoundArm 26.1・BodyBridges 23.1・BodyParts 10.5・RenderBridges 7.6・BodyRigid 4.1・CacheBeam 3.5・CacheDistance 2.0・Control 1.7・DriveFighter 1.4・ApplyControl 1.3・Weapons 1.2・CacheFilled 1.2・ContactSelf 1.1・RenderParts 1.1・RoundWorld 1.1・Bepu 1.1・SweepRun 1.0・RunCut 1.0・FighterStanding 0.9・PostWounds 0.7・RoundSpawn 0.6・KernelBlow 0.6・KernelPrepare 0.5
- 種 2 の 1.85 s: **22.3**（破片 0、GC0 0）: Weapons 19.1・SweepRun 16.1・RunCut 15.7・ContactOther 13.4・KernelBlow 10.6・KernelPrepare 5.0・KernelPrepareMiss 3.8・BlowPatch 3.6・WeaponClash 2.5・ContactClash 2.5・RenderBridges 2.1・KernelBlowMiss 2.1・BlowOverlap 2.1・Control 1.3・Bepu 1.1・DriveFighter 0.9・RenderParts 0.8・ApplyControl 0.8・BlowStep 0.8・ContactSelf 0.6・FighterStanding 0.6・PostStep 0.6・PostWounds 0.5・ContactRepass 0.5・SweepSetup 0.5・RunMass 0.4・Snap 0.3
- 種 2 の 1.80 s: **19.2**（破片 0、GC0 2）: Weapons 16.1・SweepRun 13.7・RunCut 10.6・ContactOther 8.3・KernelBlow 6.3・KernelPrepare 4.2・KernelPrepareMiss 4.0・KernelBlowMiss 3.3・FinishReplay 2.8・ContactSelf 2.7・WeaponClash 2.2・ContactClash 2.2・RenderParts 2.1・ContactRepass 1.7・Control 1.3・RenderBridges 1.2・BlowPatch 1.1・Bepu 1.0・DriveFighter 0.9・ApplyControl 0.8・SweepSetup 0.8・FighterStanding 0.6・PostStep 0.6・PostWounds 0.6・BlowOverlap 0.4
- 種 2 の 1.82 s: **17.8**（破片 0、GC0 0）: Weapons 14.5・SweepRun 11.7・RunCut 11.5・KernelBlow 6.7・ContactOther 6.4・KernelPrepare 4.7・KernelPrepareMiss 4.3・WeaponClash 3.9・ContactClash 3.9・KernelBlowMiss 3.4・RenderBridges 2.0・RenderParts 1.6・ContactRepass 1.3・Control 1.3・ContactSelf 1.2・Bepu 1.2・DriveFighter 0.9・ApplyControl 0.8・PostStep 0.6・PostWounds 0.6・FighterStanding 0.6・BlowOverlap 0.6・SweepSetup 0.5・BlowPatch 0.5・Snap 0.4・CacheBeam 0.3
- 種 2 の 23.05 s: **17.6**（破片 1、GC0 0）: Weapons 13.2・SweepRun 10.3・RunCut 10.1・KernelBlow 7.3・ContactOther 7.3・KernelPrepare 2.8・ContactSelf 2.3・KernelPrepareMiss 2.2・PostStep 2.1・RenderBridges 2.1・PostWounds 2.0・KernelBlowMiss 1.3・BlowPatch 1.3・Control 1.2・ContactRepass 1.1・BlowOverlap 1.0・BlowStep 1.0・DriveFighter 0.9・Bepu 0.8・ApplyControl 0.7・FighterStanding 0.6・WeaponClash 0.5・ContactClash 0.4・SweepSetup 0.4
- 種 2 の 25.48 s: **17.5**（破片 1、GC0 0）: Weapons 12.3・SweepRun 10.2・RunCut 9.7・ContactOther 9.6・KernelBlow 7.6・PostStep 2.8・BlowPatch 2.7・PostWounds 2.7・KernelPrepare 2.1・KernelPrepareMiss 1.8・RenderBridges 1.7・BlowOverlap 1.6・Control 1.1・KernelBlowMiss 0.9・RenderParts 0.9・Bepu 0.9・BlowStep 0.8・DriveFighter 0.8・WeaponClash 0.7・ContactClash 0.7・ApplyControl 0.7・FighterStanding 0.5・FighterSplit 0.4・ContactRepass 0.4・RunMass 0.4・SweepSetup 0.3
- 種 2 の 33.05 s: **17.2**（破片 1、GC0 0）: Weapons 10.2・SweepRun 8.0・RunCut 7.8・ContactOther 5.2・PostStep 4.7・PostWounds 4.6・KernelBlow 4.5・KernelPrepare 3.2・KernelPrepareMiss 2.7・WeaponClash 1.9・ContactClash 1.9・RenderBridges 1.8・KernelBlowMiss 1.5・Control 1.1・ContactRepass 1.1・Bepu 0.9・DriveFighter 0.9・BlowPatch 0.8・ApplyControl 0.7・ContactSelf 0.6・FighterStanding 0.5・SweepSetup 0.5・BlowOverlap 0.5
- 種 2 の 36.52 s: **17.0**（破片 1、GC0 1）: Weapons 9.9・PostStep 5.1・PostWounds 5.0・SweepRun 5.0・RunCut 4.8・ContactOther 4.4・WeaponClash 4.0・ContactClash 4.0・KernelBlow 3.4・Snap 1.9・SnapStiffness 1.8・CacheBeam 1.8・SweepSetup 1.6・KernelPrepare 1.3・RenderBridges 1.3・Control 1.2・RenderParts 1.1・CacheDistance 0.9・KernelPrepareMiss 0.9・DriveFighter 0.8・Bepu 0.8・ApplyControl 0.7・BlowPatch 0.6・FighterStanding 0.5・KernelBlowMiss 0.4・BlowOverlap 0.3
- 種 2 の 25.55 s: **16.5**（破片 1、GC0 0）: Weapons 10.9・SweepRun 8.3・RunCut 8.0・ContactOther 7.4・KernelBlow 5.1・PostStep 3.0・RenderBridges 2.9・PostWounds 2.9・KernelPrepare 2.8・KernelPrepareMiss 2.0・BlowPatch 1.2・Control 1.1・Bepu 1.0・WeaponClash 1.0・ContactClash 1.0・DriveFighter 0.8・ContactRepass 0.8・ApplyControl 0.7・KernelBlowMiss 0.6・FighterStanding 0.5・SweepSetup 0.5・BlowOverlap 0.5・FighterSplit 0.4・RunMass 0.3
- 種 2 の 25.58 s: **15.9**（破片 1、GC0 0）: Weapons 10.4・SweepRun 8.1・RunCut 8.0・ContactOther 7.3・KernelBlow 4.9・KernelPrepare 3.0・PostStep 3.0・PostWounds 2.9・KernelPrepareMiss 2.1・RenderBridges 1.7・BlowPatch 1.6・Control 1.2・Bepu 1.0・WeaponClash 1.0・ContactClash 1.0・DriveFighter 0.8・ApplyControl 0.7・ContactRepass 0.6・FighterStanding 0.5・KernelBlowMiss 0.4・SweepSetup 0.4・Snap 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **102.1**（ボクセル 71.2）
- 種 2 の 18.62 s（1117 フレーム目）: **13.9**（ボクセル 13.2）
- 種 2 の 0.02 s（1 フレーム目）: **10.4**（ボクセル 9.0）
- 種 2 の 2.22 s（133 フレーム目）: **6.6**（ボクセル 3.7）
- 種 2 の 0.25 s（15 フレーム目）: **6.4**（ボクセル 6.3）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **13.9**、p99 3.6

## perf vfc2（2026-12-19 22:59、DESKTOP-2403GU4）

種 1 × 最大 60 秒、1419 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.5 s。物理 152・判断 131。
チェックサム（計測あり）: 8efbb8ed8980944 / 計測なし: 8efbb8ed8980944（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.02 | 3.78 | 6.89 | 10.50 | 17.64 | 0.1% | 15 / 0 |
| 描画の詰め（CPU） | 1.01 | 0.78 | 2.17 | 2.94 | 91.24 | | |
| 　うちボクセル（FillVoxels） | 0.89 | 0.68 | 2.06 | 2.75 | 64.17 | | |
| 飛んでいる破片の数（描画の粒） | 51 | 3 | 167 | 211 | 230 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.250 | 31.1% | 2.04 | 2.02 | 4.73 |
| 　Perception | 0.155 | 3.9% | 0.16 | 0.17 | 0.91 |
| 　BotRead | 0.292 | 7.3% | 1.04 | 1.03 | 3.72 |
| 　DriveFighter | 0.782 | 19.4% | 0.81 | 0.80 | 2.98 |
| 　ApplyControl | 0.728 | 18.1% | 0.73 | 0.73 | 2.16 |
| 　FighterStamina | 0.084 | 2.1% | 0.08 | 0.09 | 0.69 |
| 　FighterStanding | 0.338 | 8.4% | 0.38 | 0.33 | 1.96 |
| 　FighterDown | 0.204 | 5.1% | 0.16 | 0.20 | 0.37 |
| 　ControlTail | 0.017 | 0.4% | 0.02 | 0.02 | 0.08 |
| PreBepu | 0.037 | 0.9% | 0.04 | 0.04 | 0.09 |
| 　Remember | 0.018 | 0.5% | 0.02 | 0.02 | 0.03 |
| Bepu | 1.411 | 35.1% | 1.44 | 1.53 | 2.10 |
| CanvasImpacts | 0.026 | 0.6% | 0.04 | 0.06 | 0.65 |
| FistHits | 0.004 | 0.1% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.736 | 18.3% | 8.38 | 7.10 | 11.73 |
| 　MayTouch | 0.025 | 0.6% | 0.05 | 0.05 | 0.09 |
| 　SweepSetup | 0.064 | 1.6% | 0.36 | 0.32 | 0.89 |
| 　SetupRelative | 0.019 | 0.5% | 0.08 | 0.08 | 0.14 |
| 　SetupFar | 0.020 | 0.5% | 0.11 | 0.11 | 0.18 |
| 　SweepRun | 0.501 | 12.5% | 6.35 | 5.40 | 9.73 |
| 　RunCut | 0.489 | 12.2% | 6.09 | 5.13 | 9.56 |
| 　RunMass | 0.010 | 0.2% | 0.24 | 0.25 | 1.07 |
| 　Snap | 0.012 | 0.3% | 0.16 | 0.16 | 0.40 |
| 　SnapStiffness | 0.001 | 0.0% | 0.03 | 0.02 | 0.26 |
| 　SnapFind | 0.010 | 0.3% | 0.13 | 0.13 | 0.27 |
| 　Bend | 0.002 | 0.0% | 0.02 | 0.02 | 0.30 |
| 　Cut | 0.004 | 0.1% | 0.08 | 0.07 | 0.25 |
| 　Debris | 0.001 | 0.0% | 0.03 | 0.02 | 0.07 |
| 　WeaponClash | 0.044 | 1.1% | 0.47 | 0.35 | 2.35 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ContactSelf | 0.356 | 8.8% | 0.44 | 0.57 | 5.61 |
| 　ContactOther | 0.184 | 4.6% | 5.50 | 4.53 | 9.38 |
| 　ContactRepass | 0.019 | 0.5% | 0.56 | 0.52 | 1.90 |
| 　ContactClash | 0.034 | 0.9% | 0.45 | 0.33 | 2.34 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.41 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.55 |
| FighterSplit | 0.036 | 0.9% | 0.19 | 0.16 | 0.43 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.504 | 12.5% | 0.55 | 0.67 | 1.35 |
| 　PostDebris | 0.016 | 0.4% | 0.03 | 0.04 | 0.09 |
| 　PostWounds | 0.485 | 12.1% | 0.51 | 0.62 | 1.27 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.195 | 4.8% | 0.48 | 0.42 | 8.66 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.678 | 16.9% | 1.33 | 1.21 | 47.57 |
| 　KernelPrepare | 0.275 | 6.8% | 1.59 | 1.53 | 2.58 |
| 　KernelPose | 0.002 | 0.1% | 0.03 | 0.02 | 0.06 |
| 　KernelBlow | 0.210 | 5.2% | 4.45 | 3.57 | 8.11 |
| 　FinishReplay | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.246 | 6.1% | 1.24 | 1.22 | 2.40 |
| 　KernelBlowMiss | 0.077 | 1.9% | 0.82 | 0.76 | 1.99 |
| 　CacheFilled | 0.000 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　CacheDistance | 0.002 | 0.1% | 0.04 | 0.02 | 0.72 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.01 | 0.24 |
| 　BlowOverlap | 0.015 | 0.4% | 0.79 | 0.57 | 1.60 |
| 　BlowGive | 0.001 | 0.0% | 0.07 | 0.04 | 0.24 |
| 　BlowPatch | 0.033 | 0.8% | 1.25 | 0.90 | 3.65 |
| 　BlowStep | 0.007 | 0.2% | 0.43 | 0.28 | 1.17 |
| 　BlowFinish | 0.006 | 0.2% | 0.01 | 0.03 | 0.32 |
| （枠の外） | 0.007 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.1 / 2.3 | 2.7 / 3.9 | 18% | 0.356 / 0.57 | 10% |
| 相手の体（最初の掃き） | 6.0 / 10.2 | 0.8 / 11.9 | 56% | 0.184 / 4.53 | 76% |
| 掃き直し（2 回目以降） | 0.2 / 1.5 | 0.2 / 4.0 | 19% | 0.019 / 0.52 | 9% |
| 武器どうし | 5.8 / 7.7 | 0.2 / 1.5 | 7% | 0.034 / 0.33 | 6% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1211 | 20.18 | 17.6 | Weapons 10.5 |  | 削り 2 ・ セル 166 ・ 自傷 1 |
| 1 | 396 | 6.60 | 14.5 | Weapons 11.7 |  | 削り 2 ・ セル 94 ・ 落ちた破片 4 |
| 1 | 391 | 6.52 | 14.2 | Weapons 11.4 |  | 削り 2 ・ セル 91 |
| 1 | 1358 | 22.63 | 13.8 | Weapons 10.5 |  | 武器 1 ・ 削り 1 ・ セル 36 |
| 1 | 1207 | 20.12 | 13.8 | Weapons 9.5 |  | 自傷 1 ・ 落ちた破片 15 |
| 1 | 392 | 6.53 | 12.9 | Weapons 9.9 |  | 武器 1 ・ 削り 2 ・ セル 77 |
| 1 | 1210 | 20.17 | 12.6 | Weapons 6.3 |  | 削り 1 ・ セル 18 ・ 自傷 1 |
| 1 | 393 | 6.55 | 12.0 | Weapons 8.8 |  | 削り 2 ・ セル 56 |
| 1 | 388 | 6.47 | 11.9 | Weapons 9.5 |  | 武器 1 ・ 削り 1 ・ セル 37 |
| 1 | 1367 | 22.78 | 11.2 | Weapons 6.6 |  | 削り 6 ・ セル 29 ・ 落ちた破片 2 |
| 1 | 395 | 6.58 | 11.2 | Weapons 8.5 | gen0 |  |
| 1 | 1073 | 17.88 | 10.7 | Control 4.1 |  | 削り 1 ・ セル 16 |
| 1 | 1209 | 20.15 | 10.7 | Control 4.2 |  | 自傷 1 |
| 1 | 1206 | 20.10 | 10.5 | Weapons 7.1 |  | 武器 1 ・ 削り 1 ・ セル 73 |
| 1 | 1365 | 22.75 | 10.5 | Weapons 6.4 |  | 削り 3 ・ セル 21 |
| 1 | 1377 | 22.95 | 10.2 | Weapons 6.2 |  | 武器 1 ・ 削り 2 ・ セル 5 ・ 落ちた破片 5 |
| 1 | 1371 | 22.85 | 10.2 | Weapons 5.7 |  | 削り 2 ・ セル 9 ・ 落ちた破片 11 |
| 1 | 1213 | 20.22 | 10.2 | Control 4.6 |  | 自傷 1 |
| 1 | 1359 | 22.65 | 10.1 | Weapons 5.6 |  |  |
| 1 | 1363 | 22.72 | 10.0 | Weapons 5.8 |  | 削り 3 ・ セル 5 ・ 落ちた破片 14 |
| 1 | 394 | 6.57 | 10.0 | Weapons 7.1 |  | 削り 1 ・ セル 1 |
| 1 | 1208 | 20.13 | 9.9 | Weapons 4.6 |  | 自傷 1 ・ 落ちた破片 2 |
| 1 | 1366 | 22.77 | 9.9 | Weapons 6.5 |  | 削り 2 ・ セル 25 |
| 1 | 1214 | 20.23 | 9.8 | Control 4.6 |  | 自傷 1 ・ 落ちた破片 13 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 4 / 22、Candidates 2444 / 14810、ScanSamples 73 / 1121、ChunksTested 81 / 529、BridgeCells 0 / 0、FilledRebuildCells 4 / 0、BeamRebuildCells 31 / 337、DistanceRebuildCells 76 / 1497、ChunksCleared 88 / 637、NearSweepsSelf 3 / 3、NearSweepsOther 1 / 13、NearSweepsRepass 0 / 4、NearSweepsClash 0 / 2、CallsSelf 2 / 2、CallsOther 6 / 10、CallsRepass 0 / 2、CallsClash 6 / 7、SweepSamples 65 / 974、RunSamples 2 / 66

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 20.18 s: **17.6**（破片 0、GC0 0）: Weapons 10.5・SweepRun 7.6・RunCut 7.1・ContactOther 6.5・KernelBlow 5.4・Control 4.2・BotRead 3.2・Bepu 1.8・KernelPrepare 1.6・ContactSelf 1.6・BlowPatch 1.1・PostStep 1.1・KernelPrepareMiss 1.0・PostWounds 1.0・BlowOverlap 1.0・DriveFighter 0.8・RenderBridges 0.8・ApplyControl 0.7・SweepSetup 0.5・BlowStep 0.4・RunMass 0.4・ContactRepass 0.3・KernelBlowMiss 0.3・Snap 0.3
- 種 1 の 6.60 s: **14.5**（破片 0、GC0 0）: Weapons 11.7・SweepRun 9.7・RunCut 9.6・ContactOther 9.4・KernelBlow 8.1・BlowPatch 3.7・RenderBridges 1.7・BlowOverlap 1.6・KernelPrepare 1.4・Control 1.2・BlowStep 1.2・Bepu 1.0・KernelPrepareMiss 1.0・DriveFighter 0.8・ApplyControl 0.7・ContactRepass 0.6・FighterStanding 0.5・KernelBlowMiss 0.5・SweepSetup 0.3
- 種 1 の 6.52 s: **14.2**（破片 0、GC0 0）: Weapons 11.4・SweepRun 9.6・RunCut 9.3・ContactOther 8.2・KernelBlow 6.6・KernelPrepare 2.6・KernelPrepareMiss 2.4・RenderBridges 2.1・KernelBlowMiss 2.0・WeaponClash 1.8・ContactClash 1.8・BlowPatch 1.4・Control 1.2・BlowOverlap 1.2・Bepu 0.9・DriveFighter 0.9・BlowStep 0.8・ApplyControl 0.7・RenderParts 0.7・FighterStanding 0.5・FighterSplit 0.4
- 種 1 の 22.63 s: **13.8**（破片 0、GC0 0）: Weapons 10.5・SweepRun 7.9・RunCut 7.7・ContactOther 7.0・KernelBlow 6.1・BlowPatch 1.9・Bepu 1.6・KernelPrepare 1.6・RenderParts 1.3・KernelPrepareMiss 1.2・Control 1.2・BlowOverlap 1.1・ContactRepass 1.0・KernelBlowMiss 0.9・RenderBridges 0.8・DriveFighter 0.8・ApplyControl 0.7・PostStep 0.4・ContactSelf 0.4・PostWounds 0.4・BlowStep 0.4・SweepSetup 0.3
- 種 1 の 20.12 s: **13.8**（破片 0、GC0 0）: Weapons 9.5・SweepRun 7.3・RunCut 7.3・ContactOther 5.8・KernelBlow 5.6・Bepu 1.8・BlowPatch 1.7・KernelPrepare 1.6・ContactRepass 1.3・KernelBlowMiss 1.3・KernelPrepareMiss 1.2・PostStep 1.2・PostWounds 1.1・Control 1.1・BlowOverlap 1.1・RenderBridges 1.0・DriveFighter 0.8・ContactSelf 0.7・ApplyControl 0.7・RenderParts 0.6・SweepSetup 0.3
- 種 1 の 6.53 s: **12.9**（破片 0、GC0 0）: Weapons 9.9・SweepRun 7.9・RunCut 7.6・ContactOther 7.1・KernelBlow 5.3・KernelPrepare 2.2・KernelPrepareMiss 1.8・RenderBridges 1.8・Control 1.2・KernelBlowMiss 1.2・Bepu 1.1・BlowOverlap 1.1・WeaponClash 0.9・ContactClash 0.9・BlowPatch 0.9・DriveFighter 0.9・ApplyControl 0.7・BlowStep 0.7・FighterStanding 0.6・ContactRepass 0.5・FighterSplit 0.4・SweepSetup 0.3
- 種 1 の 20.17 s: **12.6**（破片 0、GC0 0）: Weapons 6.3・SweepRun 4.1・Control 4.1・RunCut 3.9・ContactOther 3.4・BotRead 3.2・KernelBlow 2.7・Bepu 1.8・KernelPrepare 1.2・ContactSelf 0.8・DriveFighter 0.8・RenderBridges 0.8・BlowPatch 0.7・ApplyControl 0.7・KernelPrepareMiss 0.7・RenderParts 0.7・KernelBlowMiss 0.4・ContactRepass 0.4・BlowOverlap 0.3・PostStep 0.3
- 種 1 の 6.55 s: **12.0**（破片 0、GC0 0）: Weapons 8.8・SweepRun 6.7・RunCut 6.4・ContactOther 5.6・KernelBlow 4.0・KernelPrepare 2.4・KernelPrepareMiss 2.1・RenderBridges 2.0・Control 1.2・Bepu 1.1・ContactRepass 1.0・KernelBlowMiss 1.0・DriveFighter 0.8・ApplyControl 0.7・BlowOverlap 0.7・WeaponClash 0.7・ContactClash 0.7・BlowPatch 0.7・FighterStanding 0.5・BlowStep 0.5・PostStep 0.4・SweepSetup 0.4・FighterSplit 0.4・PostWounds 0.3
- 種 1 の 6.47 s: **11.9**（破片 0、GC0 0）: Weapons 9.5・SweepRun 7.2・RunCut 7.0・ContactOther 5.6・KernelBlow 5.5・WeaponClash 2.3・ContactClash 2.3・BlowPatch 2.0・KernelPrepare 1.5・RenderBridges 1.4・KernelBlowMiss 1.2・KernelPrepareMiss 1.2・Control 1.2・Bepu 1.1・RenderParts 1.0・DriveFighter 0.8・BlowOverlap 0.8・ApplyControl 0.7・SweepSetup 0.6・FighterStanding 0.6・BlowStep 0.5・CacheDistance 0.4
- 種 1 の 22.78 s: **11.2**（破片 0、GC0 0）: Weapons 6.6・SweepRun 5.5・ContactOther 5.2・RunCut 4.4・KernelBlow 3.2・Bepu 1.8・RenderBridges 1.4・KernelPrepare 1.2・PostStep 1.1・Control 1.1・RunMass 1.1・PostWounds 1.1・BlowPatch 0.9・KernelPrepareMiss 0.8・ContactSelf 0.8・DriveFighter 0.8・BlowOverlap 0.8・ApplyControl 0.7・FighterSplit 0.4・Snap 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **91.2**（ボクセル 64.2）
- 種 1 の 0.02 s（1 フレーム目）: **5.9**（ボクセル 5.5）
- 種 1 の 7.15 s（429 フレーム目）: **4.6**（ボクセル 2.0）
- 種 1 の 1.75 s（105 フレーム目）: **4.3**（ボクセル 4.1）
- 種 1 の 6.95 s（417 フレーム目）: **3.5**（ボクセル 3.3）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **5.9**、p99 2.9

## perf vfc2（2026-12-19 22:59、DESKTOP-2403GU4）

種 2 × 最大 60 秒、1327 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 8.9 s。物理 152・判断 131。
チェックサム（計測あり）: a94dded1d0c33841 / 計測なし: a94dded1d0c33841（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.42 | 5.28 | 11.14 | 14.33 | 22.12 | 0.4% | 14 / 0 |
| 描画の詰め（CPU） | 1.05 | 0.84 | 2.16 | 3.11 | 92.52 | | |
| 　うちボクセル（FillVoxels） | 0.94 | 0.76 | 2.04 | 2.89 | 65.45 | | |
| 飛んでいる破片の数（描画の粒） | 84 | 85 | 216 | 258 | 476 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.355 | 25.0% | 2.18 | 2.12 | 4.98 |
| 　Perception | 0.195 | 3.6% | 0.23 | 0.24 | 0.51 |
| 　BotRead | 0.313 | 5.8% | 1.03 | 0.97 | 3.93 |
| 　DriveFighter | 0.825 | 15.2% | 0.89 | 0.90 | 3.38 |
| 　ApplyControl | 0.759 | 14.0% | 0.78 | 0.79 | 1.56 |
| 　FighterStamina | 0.087 | 1.6% | 0.09 | 0.09 | 0.16 |
| 　FighterStanding | 0.370 | 6.8% | 0.31 | 0.30 | 1.08 |
| 　FighterDown | 0.195 | 3.6% | 0.27 | 0.28 | 0.93 |
| 　ControlTail | 0.017 | 0.3% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.036 | 0.7% | 0.04 | 0.04 | 0.07 |
| 　Remember | 0.019 | 0.3% | 0.02 | 0.02 | 0.04 |
| Bepu | 1.335 | 24.6% | 1.55 | 1.57 | 1.86 |
| CanvasImpacts | 0.025 | 0.5% | 0.03 | 0.03 | 0.56 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.03 |
| Weapons | 2.208 | 40.7% | 11.88 | 10.83 | 16.15 |
| 　MayTouch | 0.028 | 0.5% | 0.05 | 0.05 | 0.07 |
| 　SweepSetup | 0.080 | 1.5% | 0.33 | 0.36 | 1.08 |
| 　SetupRelative | 0.019 | 0.3% | 0.08 | 0.08 | 0.10 |
| 　SetupFar | 0.032 | 0.6% | 0.10 | 0.10 | 0.15 |
| 　SweepRun | 1.834 | 33.8% | 9.90 | 8.83 | 14.15 |
| 　RunCut | 1.811 | 33.4% | 9.61 | 8.52 | 13.51 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.017 | 0.3% | 0.26 | 0.29 | 0.80 |
| 　Snap | 0.098 | 1.8% | 0.43 | 0.40 | 0.89 |
| 　SnapStiffness | 0.009 | 0.2% | 0.06 | 0.05 | 0.08 |
| 　SnapFind | 0.087 | 1.6% | 0.33 | 0.32 | 0.43 |
| 　SnapSplit | 0.000 | 0.0% | 0.03 | 0.02 | 0.45 |
| 　Bend | 0.006 | 0.1% | 0.05 | 0.04 | 0.30 |
| 　Cut | 0.009 | 0.2% | 0.07 | 0.08 | 0.29 |
| 　Debris | 0.001 | 0.0% | 0.02 | 0.02 | 0.07 |
| 　WeaponClash | 0.016 | 0.3% | 0.05 | 0.05 | 0.52 |
| 　ContactSelf | 1.622 | 29.9% | 3.03 | 3.08 | 7.34 |
| 　ContactOther | 0.341 | 6.3% | 7.09 | 5.93 | 14.55 |
| 　ContactRepass | 0.060 | 1.1% | 0.60 | 0.63 | 1.84 |
| 　ContactClash | 0.009 | 0.2% | 0.04 | 0.04 | 0.52 |
| Disconnect | 0.002 | 0.0% | 0.02 | 0.01 | 0.23 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.043 | 0.8% | 0.28 | 0.22 | 1.20 |
| After | 0.011 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.391 | 7.2% | 0.45 | 0.46 | 1.11 |
| 　PostDebris | 0.026 | 0.5% | 0.04 | 0.05 | 0.18 |
| 　PostWounds | 0.362 | 6.7% | 0.40 | 0.40 | 1.09 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.195 | 3.6% | 0.34 | 0.45 | 8.61 |
| 　RenderBridges | 0.724 | 13.4% | 1.27 | 1.16 | 48.65 |
| 　KernelPrepare | 0.916 | 16.9% | 2.20 | 2.29 | 3.18 |
| 　KernelPose | 0.005 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　KernelBlow | 0.886 | 16.4% | 7.37 | 6.19 | 13.06 |
| 　FinishReplay | 0.002 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.588 | 10.8% | 1.32 | 1.40 | 2.30 |
| 　KernelBlowMiss | 0.126 | 2.3% | 0.61 | 0.68 | 2.43 |
| 　CacheFilled | 0.000 | 0.0% | 0.05 | 0.02 | 0.56 |
| 　CacheDistance | 0.003 | 0.1% | 0.00 | 0.04 | 0.76 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.02 | 0.26 |
| 　BlowOverlap | 0.038 | 0.7% | 1.27 | 0.93 | 4.51 |
| 　BlowGive | 0.002 | 0.0% | 0.07 | 0.05 | 0.30 |
| 　BlowPatch | 0.132 | 2.4% | 2.16 | 1.59 | 4.79 |
| 　BlowStep | 0.018 | 0.3% | 0.55 | 0.39 | 2.16 |
| 　BlowFinish | 0.103 | 1.9% | 0.23 | 0.23 | 0.75 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.0 / 5.7 | 5.4 / 8.8 | 39% | 1.622 / 3.08 | 32% |
| 相手の体（最初の掃き） | 6.3 / 10.6 | 1.2 / 9.2 | 41% | 0.341 / 5.93 | 61% |
| 掃き直し（2 回目以降） | 0.8 / 2.7 | 0.5 / 4.2 | 19% | 0.060 / 0.63 | 6% |
| 武器どうし | 4.0 / 4.8 | 0.0 / 0.1 | 0% | 0.009 / 0.04 | 0% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 389 | 6.48 | 22.1 | Weapons 16.1 |  | 武器 1 ・ 削り 3 ・ セル 125 |
| 2 | 657 | 10.95 | 18.7 | Weapons 13.8 |  | 削り 2 ・ セル 4 ・ 自傷 3 |
| 2 | 1296 | 21.60 | 18.5 | Weapons 12.9 |  | 削り 2 ・ セル 23 ・ 自傷 4 |
| 2 | 656 | 10.93 | 17.5 | Weapons 12.5 |  | 削り 2 ・ セル 3 ・ 自傷 4 |
| 2 | 1295 | 21.58 | 17.3 | Weapons 13.1 |  | 削り 3 ・ セル 19 ・ 自傷 4 ・ 落ちた破片 5 |
| 2 | 663 | 11.05 | 15.7 | Weapons 11.6 |  | 削り 2 ・ セル 5 ・ 自傷 5 ・ 落ちた破片 8 |
| 2 | 1166 | 19.43 | 15.6 | Weapons 11.3 |  | 削り 2 ・ セル 43 ・ 自傷 4 ・ 落ちた破片 7 |
| 2 | 1300 | 21.67 | 15.4 | Weapons 11.3 |  | 削り 3 ・ セル 47 ・ 自傷 4 |
| 2 | 661 | 11.02 | 14.8 | Weapons 11.2 |  | 削り 1 ・ セル 22 ・ 自傷 5 ・ 落ちた破片 3 |
| 2 | 1151 | 19.18 | 14.7 | Weapons 10.9 |  | 自傷 4 |
| 2 | 664 | 11.07 | 14.7 | Weapons 10.3 |  | 削り 3 ・ セル 34 ・ 自傷 5 ・ 落ちた破片 3 |
| 2 | 1297 | 21.62 | 14.5 | Weapons 9.0 |  | 自傷 4 ・ 落ちた破片 1 |
| 2 | 1152 | 19.20 | 14.4 | Weapons 10.6 |  | 削り 1 ・ セル 1 ・ 自傷 4 |
| 2 | 1326 | 22.10 | 14.3 | Weapons 10.9 |  | 削り 4 ・ セル 117 ・ 自傷 4 ・ 落ちた破片 5 |
| 2 | 1325 | 22.08 | 14.1 | Weapons 10.3 |  | 削り 3 ・ セル 83 ・ 自傷 3 ・ 落ちた破片 10 |
| 2 | 1303 | 21.72 | 14.1 | Weapons 8.8 |  | 削り 1 ・ セル 1 ・ 自傷 3 ・ 落ちた破片 3 |
| 2 | 1153 | 19.22 | 14.1 | Weapons 8.5 |  | 自傷 4 |
| 2 | 817 | 13.62 | 14.1 | Weapons 10.2 |  | 削り 4 ・ セル 17 ・ 自傷 4 |
| 2 | 652 | 10.87 | 14.1 | Weapons 10.1 | gen0 | 武器 1 ・ 削り 1 ・ セル 17 ・ 自傷 3 |
| 2 | 655 | 10.92 | 14.0 | Weapons 9.3 |  | 削り 2 ・ セル 29 ・ 自傷 2 |
| 2 | 1293 | 21.55 | 13.8 | Weapons 9.9 |  | 武器 1 ・ 削り 1 ・ セル 16 ・ 自傷 4 ・ 落ちた破片 1 |
| 2 | 810 | 13.50 | 13.7 | Weapons 9.8 |  | 削り 2 ・ セル 17 ・ 自傷 4 ・ 落ちた破片 2 |
| 2 | 1150 | 19.17 | 13.7 | Weapons 9.3 |  | 自傷 4 |
| 2 | 1148 | 19.13 | 13.6 | Weapons 8.5 |  | 削り 1 ・ セル 7 ・ 自傷 4 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 7 / 23、Candidates 10397 / 25357、ScanSamples 90 / 641、ChunksTested 151 / 749、BridgeCells 0 / 0、FilledRebuildCells 93 / 9468、BeamRebuildCells 31 / 594、DistanceRebuildCells 84 / 111、ChunksCleared 162 / 962、NearSweepsSelf 5 / 9、NearSweepsOther 1 / 10、NearSweepsRepass 0 / 5、NearSweepsClash 0 / 0、CallsSelf 4 / 6、CallsOther 6 / 10、CallsRepass 1 / 3、CallsClash 4 / 4、SweepSamples 113 / 787、RunSamples 5 / 118

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 6.48 s: **22.1**（破片 0、GC0 0）: Weapons 16.1・ContactOther 14.6・SweepRun 14.2・RunCut 13.5・KernelBlow 13.1・BlowPatch 4.8・BlowOverlap 4.5・Control 4.3・BotRead 3.3・BlowStep 2.2・RenderBridges 1.6・Bepu 1.1・RenderParts 1.0・DriveFighter 0.8・ApplyControl 0.8・RunMass 0.6・FighterStanding 0.6・KernelPrepare 0.4・PostStep 0.4・PostWounds 0.4
- 種 2 の 10.95 s: **18.7**（破片 0、GC0 0）: Weapons 13.8・SweepRun 12.0・RunCut 11.7・KernelBlow 9.7・ContactOther 9.7・BlowPatch 3.8・Control 2.6・ContactSelf 2.5・KernelPrepare 2.0・BlowOverlap 1.9・Bepu 1.6・BotRead 1.4・RenderBridges 1.2・KernelPrepareMiss 1.1・BlowStep 1.0・DriveFighter 0.9・ApplyControl 0.8・PostStep 0.6・ContactRepass 0.6・PostWounds 0.5・Snap 0.5・KernelBlowMiss 0.5・SnapFind 0.4・RenderParts 0.3
- 種 2 の 21.60 s: **18.5**（破片 0、GC0 0）: Weapons 12.9・SweepRun 11.3・RunCut 11.0・KernelBlow 9.0・ContactOther 8.5・BlowPatch 3.6・Control 3.2・ContactSelf 3.0・KernelPrepare 2.0・BotRead 2.0・BlowOverlap 1.7・Bepu 1.7・KernelPrepareMiss 1.3・RenderBridges 1.2・DriveFighter 0.9・KernelBlowMiss 0.8・ApplyControl 0.8・RenderParts 0.6・BlowStep 0.5・ContactRepass 0.5・FighterSplit 0.4・Snap 0.4・SweepSetup 0.3・SnapFind 0.3
- 種 2 の 10.93 s: **17.5**（破片 0、GC0 0）: Weapons 12.5・SweepRun 11.2・RunCut 10.7・KernelBlow 8.2・ContactOther 8.1・BlowPatch 3.2・ContactSelf 3.0・Control 2.9・KernelPrepare 2.4・BotRead 1.7・Bepu 1.7・KernelPrepareMiss 1.5・BlowOverlap 1.1・ContactRepass 1.0・DriveFighter 0.9・RenderBridges 0.9・ApplyControl 0.8・KernelBlowMiss 0.7・Snap 0.5・RunMass 0.5・SnapFind 0.4・RenderParts 0.3・PostStep 0.3
- 種 2 の 21.58 s: **17.3**（破片 0、GC0 0）: Weapons 13.1・SweepRun 11.1・RunCut 10.6・KernelBlow 8.5・ContactOther 8.0・ContactSelf 3.4・BlowPatch 2.8・KernelPrepare 2.1・RenderBridges 1.8・BlowOverlap 1.8・Bepu 1.8・KernelPrepareMiss 1.3・Control 1.2・KernelBlowMiss 0.9・DriveFighter 0.9・ApplyControl 0.8・PostStep 0.8・PostWounds 0.7・RunMass 0.5・BlowStep 0.5・FighterSplit 0.4・ContactRepass 0.4・Snap 0.4・SnapFind 0.3
- 種 2 の 11.05 s: **15.7**（破片 0、GC0 0）: Weapons 11.6・SweepRun 8.3・RunCut 8.1・ContactOther 5.7・KernelBlow 5.7・ContactSelf 3.7・KernelPrepare 2.4・Control 1.6・Bepu 1.4・KernelPrepareMiss 1.3・RenderBridges 1.2・KernelBlowMiss 1.1・DriveFighter 0.9・Snap 0.9・SweepSetup 0.9・ApplyControl 0.8・ContactRepass 0.7・PostStep 0.6・CacheFilled 0.6・BlowPatch 0.5・PostWounds 0.5・SnapSplit 0.4・BlowFinish 0.4・SnapFind 0.4・BlowOverlap 0.4・BotRead 0.3・Perception 0.3
- 種 2 の 19.43 s: **15.6**（破片 0、GC0 0）: Weapons 11.3・SweepRun 9.2・RunCut 8.9・KernelBlow 6.7・ContactOther 6.6・ContactSelf 2.9・KernelPrepare 2.2・Control 2.0・BlowPatch 1.8・Bepu 1.6・RenderBridges 1.5・KernelPrepareMiss 1.4・BlowOverlap 0.9・BotRead 0.9・DriveFighter 0.8・ApplyControl 0.8・BlowStep 0.6・Snap 0.4・KernelBlowMiss 0.4・ContactRepass 0.4・SnapFind 0.4・PostStep 0.3・FighterSplit 0.3
- 種 2 の 21.67 s: **15.4**（破片 0、GC0 0）: Weapons 11.3・SweepRun 9.1・RunCut 8.8・KernelBlow 6.0・ContactOther 5.7・ContactSelf 3.4・KernelPrepare 2.8・KernelPrepareMiss 1.8・RenderBridges 1.7・Control 1.7・Bepu 1.6・BlowPatch 1.4・DriveFighter 0.9・BlowOverlap 0.9・ApplyControl 0.8・ContactRepass 0.8・RenderParts 0.7・BotRead 0.5・BlowStep 0.5・KernelBlowMiss 0.4・FighterSplit 0.4・Snap 0.4・SnapFind 0.3・RunMass 0.3・SweepSetup 0.3
- 種 2 の 11.02 s: **14.8**（破片 0、GC0 0）: Weapons 11.2・SweepRun 9.2・RunCut 9.1・KernelBlow 6.7・ContactOther 6.0・ContactSelf 3.6・KernelPrepare 2.3・Bepu 1.4・BlowPatch 1.4・Control 1.3・KernelPrepareMiss 1.2・RenderBridges 1.1・DriveFighter 0.9・BlowOverlap 0.9・BlowStep 0.8・ApplyControl 0.8・PostStep 0.6・PostWounds 0.5・Snap 0.4・KernelBlowMiss 0.4・SnapFind 0.4
- 種 2 の 19.18 s: **14.7**（破片 0、GC0 0）: Weapons 10.9・SweepRun 8.6・RunCut 8.5・KernelBlow 5.7・ContactSelf 4.3・ContactOther 4.2・KernelPrepare 2.8・KernelPrepareMiss 1.8・Control 1.6・Bepu 1.5・ContactRepass 1.0・DriveFighter 0.9・BlowPatch 0.8・ApplyControl 0.8・KernelBlowMiss 0.7・PostStep 0.6・BlowOverlap 0.6・PostWounds 0.6・BotRead 0.5・RenderBridges 0.5・Snap 0.4・SweepSetup 0.4・SnapFind 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **92.5**（ボクセル 65.4）
- 種 2 の 0.02 s（1 フレーム目）: **5.8**（ボクセル 5.3）
- 種 2 の 6.68 s（401 フレーム目）: **4.9**（ボクセル 2.1）
- 種 2 の 6.48 s（389 フレーム目）: **4.4**（ボクセル 2.6）
- 種 2 の 1.75 s（105 フレーム目）: **4.3**（ボクセル 4.2）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **5.8**、p99 3.1

## perf royale（2026-12-19 23:01、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 35.3 s。物理 152・判断 131。
チェックサム（計測あり）: 1d534d614e2f5323 / 計測なし: 1d534d614e2f5323（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 15.37 | 14.90 | 24.99 | 32.32 | 41.36 | 37.7% | 64 / 0 |
| 描画の詰め（CPU） | 3.85 | 3.74 | 5.48 | 6.71 | 131.13 | | |
| 　うちボクセル（FillVoxels） | 3.28 | 3.15 | 4.82 | 6.39 | 103.76 | | |
| 飛んでいる破片の数（描画の粒） | 326 | 278 | 836 | 995 | 1046 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 3.286 | 21.4% | 4.44 | 4.31 | 7.14 |
| 　Perception | 0.513 | 3.3% | 0.52 | 0.52 | 3.07 |
| 　BotRead | 0.755 | 4.9% | 1.75 | 1.62 | 4.63 |
| 　BotPerceive | 0.084 | 0.5% | 0.15 | 0.15 | 0.89 |
| 　BotRead2 | 0.050 | 0.3% | 0.05 | 0.05 | 0.11 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　BotExecute | 0.014 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 1.923 | 12.5% | 2.03 | 2.03 | 4.73 |
| 　ApplyControl | 1.789 | 11.6% | 1.87 | 1.87 | 3.21 |
| 　FighterStamina | 0.239 | 1.6% | 0.24 | 0.24 | 1.03 |
| 　FighterStanding | 1.056 | 6.9% | 1.16 | 1.15 | 2.31 |
| 　FighterDown | 0.202 | 1.3% | 0.17 | 0.18 | 0.44 |
| 　ControlTail | 0.039 | 0.3% | 0.04 | 0.04 | 0.09 |
| PreBepu | 0.097 | 0.6% | 0.09 | 0.09 | 0.17 |
| 　Remember | 0.054 | 0.4% | 0.05 | 0.05 | 0.12 |
| Bepu | 2.378 | 15.5% | 2.38 | 2.37 | 4.07 |
| CanvasImpacts | 0.048 | 0.3% | 0.05 | 0.05 | 1.10 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.07 |
| Weapons | 7.329 | 47.7% | 27.27 | 26.23 | 31.66 |
| 　MayTouch | 0.564 | 3.7% | 0.61 | 0.61 | 0.71 |
| 　SweepSetup | 0.386 | 2.5% | 1.17 | 1.11 | 2.63 |
| 　SetupRelative | 0.088 | 0.6% | 0.18 | 0.17 | 0.23 |
| 　SetupFar | 0.163 | 1.1% | 0.45 | 0.44 | 0.63 |
| 　SweepRun | 4.011 | 26.1% | 20.90 | 19.85 | 24.62 |
| 　RunCut | 3.955 | 25.7% | 20.35 | 19.35 | 24.04 |
| 　RunSeparate | 0.001 | 0.0% | 0.01 | 0.00 | 0.01 |
| 　RunMass | 0.042 | 0.3% | 0.50 | 0.45 | 1.20 |
| 　Snap | 0.074 | 0.5% | 0.36 | 0.35 | 2.49 |
| 　SnapStiffness | 0.010 | 0.1% | 0.05 | 0.05 | 0.89 |
| 　SnapFind | 0.061 | 0.4% | 0.30 | 0.30 | 0.46 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 1.45 |
| 　Bend | 0.010 | 0.1% | 0.09 | 0.09 | 0.30 |
| 　Cut | 0.064 | 0.4% | 0.17 | 0.18 | 3.84 |
| 　Debris | 0.003 | 0.0% | 0.03 | 0.03 | 0.07 |
| 　WeaponClash | 1.491 | 9.7% | 6.71 | 6.38 | 14.51 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.30 |
| 　ClashPush | 0.643 | 4.2% | 1.46 | 1.49 | 1.84 |
| 　ContactSelf | 0.522 | 3.4% | 1.13 | 1.07 | 8.03 |
| 　ContactOther | 3.178 | 20.7% | 15.09 | 14.43 | 18.70 |
| 　ContactRepass | 0.184 | 1.2% | 1.36 | 1.31 | 2.70 |
| 　ContactClash | 0.692 | 4.5% | 5.09 | 4.74 | 13.07 |
| Disconnect | 0.004 | 0.0% | 0.04 | 0.03 | 0.38 |
| Kicks | 0.003 | 0.0% | 0.00 | 0.00 | 0.68 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.117 | 0.8% | 0.48 | 0.46 | 0.91 |
| After | 0.019 | 0.1% | 0.02 | 0.02 | 0.08 |
| PostStep | 2.067 | 13.4% | 1.90 | 1.87 | 5.10 |
| 　PostDebris | 0.114 | 0.7% | 0.29 | 0.28 | 0.47 |
| 　PostWounds | 1.938 | 12.6% | 1.59 | 1.58 | 4.91 |
| 　PostSwings | 0.005 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　PostRound | 0.009 | 0.1% | 0.01 | 0.01 | 0.13 |
| 　RenderParts | 0.750 | 4.9% | 1.06 | 1.05 | 12.09 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 2.495 | 16.2% | 3.66 | 3.65 | 79.14 |
| 　KernelPrepare | 2.180 | 14.2% | 8.34 | 7.96 | 11.08 |
| 　KernelPose | 0.013 | 0.1% | 0.05 | 0.05 | 0.11 |
| 　KernelBlow | 1.745 | 11.4% | 11.92 | 11.29 | 15.11 |
| 　FinishReplay | 0.003 | 0.0% | 0.02 | 0.02 | 0.04 |
| 　KernelPrepareMiss | 1.810 | 11.8% | 6.21 | 5.90 | 10.53 |
| 　KernelBlowMiss | 0.470 | 3.1% | 1.94 | 1.94 | 4.67 |
| 　CacheFilled | 0.003 | 0.0% | 0.17 | 0.13 | 1.92 |
| 　CacheDistance | 0.010 | 0.1% | 0.04 | 0.06 | 1.00 |
| 　CacheBeam | 0.005 | 0.0% | 0.06 | 0.06 | 0.86 |
| 　BlowOverlap | 0.107 | 0.7% | 1.05 | 1.03 | 2.29 |
| 　BlowGive | 0.004 | 0.0% | 0.04 | 0.03 | 0.18 |
| 　BlowPatch | 0.332 | 2.2% | 4.00 | 3.72 | 6.50 |
| 　BlowStep | 0.036 | 0.2% | 0.34 | 0.30 | 1.08 |
| 　BlowFinish | 0.066 | 0.4% | 0.44 | 0.39 | 1.29 |
| （枠の外） | 0.008 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.9 / 4.9 | 5.2 / 6.7 | 9% | 0.522 / 1.07 | 5% |
| 相手の体（最初の掃き） | 204.4 / 190.2 | 17.6 / 42.5 | 55% | 3.178 / 14.43 | 67% |
| 掃き直し（2 回目以降） | 3.7 / 18.2 | 1.3 / 8.8 | 11% | 0.184 / 1.31 | 6% |
| 武器どうし | 251.9 / 205.2 | 4.1 / 19.6 | 25% | 0.692 / 4.74 | 22% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 435 | 7.25 | 41.4 | Weapons 30.5 |  | 削り 3 ・ セル 12 ・ 自傷 2 ・ 落ちた破片 15 |
| 1 | 434 | 7.23 | 40.4 | Weapons 31.7 |  | 削り 6 ・ セル 38 ・ 自傷 1 ・ 落ちた破片 11 |
| 1 | 441 | 7.35 | 40.3 | Weapons 29.8 |  | 削り 5 ・ セル 10 ・ 自傷 2 ・ 落ちた破片 25 |
| 1 | 436 | 7.27 | 39.9 | Weapons 31.1 |  | 削り 4 ・ セル 9 ・ 自傷 2 ・ 落ちた破片 17 |
| 1 | 433 | 7.22 | 39.3 | Weapons 29.9 |  | 拳 1 ・ 削り 3 ・ セル 29 ・ 自傷 1 ・ 落ちた破片 15 |
| 1 | 437 | 7.28 | 39.0 | Weapons 29.3 |  | 削り 5 ・ セル 18 ・ 自傷 2 ・ 落ちた破片 15 |
| 1 | 243 | 4.05 | 38.5 | Weapons 30.7 | gen0 | 削り 4 ・ セル 52 |
| 1 | 443 | 7.38 | 37.2 | Weapons 27.5 |  | 削り 2 ・ セル 3 ・ 自傷 2 ・ 落ちた破片 13 |
| 1 | 439 | 7.32 | 36.5 | Weapons 26.8 |  | 削り 4 ・ セル 4 ・ 自傷 2 ・ 落ちた破片 19 |
| 1 | 438 | 7.30 | 35.9 | Weapons 27.2 |  | 削り 4 ・ セル 9 ・ 自傷 2 ・ 落ちた破片 25 |
| 1 | 759 | 12.65 | 35.7 | Weapons 21.9 |  | 削り 8 ・ セル 89 ・ 落ちた破片 3 |
| 1 | 242 | 4.03 | 35.3 | Weapons 29.2 |  | 削り 4 ・ セル 10 |
| 1 | 431 | 7.18 | 34.9 | Weapons 26.2 | gen0 | 削り 3 ・ セル 12 ・ 自傷 1 ・ 落ちた破片 21 |
| 1 | 1311 | 21.85 | 34.1 | Weapons 23.0 |  | 削り 2 ・ セル 3 ・ 落ちた破片 21 |
| 1 | 758 | 12.63 | 33.8 | Weapons 22.6 | gen0 | 削り 4 ・ セル 89 ・ 落ちた破片 2 |
| 1 | 440 | 7.33 | 33.4 | Weapons 25.9 |  | 削り 2 ・ セル 2 ・ 自傷 1 ・ 落ちた破片 18 |
| 1 | 442 | 7.37 | 32.9 | Weapons 24.6 |  | 削り 2 ・ セル 6 ・ 自傷 2 ・ 落ちた破片 18 |
| 1 | 653 | 10.88 | 32.3 | Weapons 23.0 |  | 削り 2 ・ セル 4 ・ 落ちた破片 3 |
| 1 | 652 | 10.87 | 32.2 | Weapons 24.5 |  | 拳 1 ・ 削り 6 ・ セル 8 |
| 1 | 432 | 7.20 | 32.1 | Weapons 24.7 |  | 削り 4 ・ セル 9 ・ 自傷 1 ・ 落ちた破片 21 |
| 1 | 429 | 7.15 | 31.9 | Weapons 23.3 |  | 武器 1 ・ 削り 4 ・ セル 6 ・ 自傷 1 ・ 落ちた破片 11 |
| 1 | 273 | 4.55 | 31.9 | Weapons 24.3 |  | 削り 2 ・ セル 2 ・ 落ちた破片 7 |
| 1 | 1315 | 21.92 | 31.2 | Weapons 19.5 |  | 削り 5 ・ セル 6 ・ 落ちた破片 1 |
| 1 | 444 | 7.40 | 30.8 | Weapons 22.3 |  | 自傷 2 ・ 落ちた破片 20 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 28 / 81、Candidates 26697 / 106929、ScanSamples 301 / 1195、ChunksTested 501 / 2110、BridgeCells 0 / 0、FilledRebuildCells 597 / 36136、BeamRebuildCells 187 / 1146、DistanceRebuildCells 329 / 1215、ChunksCleared 643 / 2256、NearSweepsSelf 5 / 7、NearSweepsOther 18 / 44、NearSweepsRepass 1 / 9、NearSweepsClash 4 / 21、CallsSelf 4 / 5、CallsOther 204 / 190、CallsRepass 4 / 19、CallsClash 252 / 203、SweepSamples 296 / 1291、RunSamples 13 / 106

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 7.25 s: **41.4**（破片 0、GC0 0）: Weapons 30.5・SweepRun 23.4・RunCut 22.9・ContactOther 16.4・KernelBlow 12.4・KernelPrepare 10.4・KernelPrepareMiss 8.2・WeaponClash 6.9・Control 5.4・ContactClash 5.2・RenderBridges 4.3・KernelBlowMiss 2.8・BotRead 2.7・BlowPatch 2.7・PostStep 2.4・Bepu 2.4・DriveFighter 2.1・PostWounds 2.0・ApplyControl 1.9・ContactSelf 1.8・ContactRepass 1.7・ClashPush 1.5・BlowFinish 1.3・FighterStanding 1.2・SweepSetup 1.1・RenderParts 1.1・BlowOverlap 0.8・MayTouch 0.6・SetupFar 0.6・FighterSplit 0.5・Perception 0.5・RunMass 0.4・PostDebris 0.4・Snap 0.3・BlowStep 0.3
- 種 1 の 7.23 s: **40.4**（破片 0、GC0 0）: Weapons 31.7・SweepRun 24.6・RunCut 23.9・ContactOther 16.2・KernelBlow 13.3・KernelPrepare 10.5・WeaponClash 9.3・KernelPrepareMiss 7.8・ContactClash 7.6・RenderBridges 4.5・Control 4.4・BlowPatch 3.9・KernelBlowMiss 2.8・Bepu 2.3・DriveFighter 2.1・ApplyControl 1.9・BotRead 1.7・ClashPush 1.5・ContactRepass 1.5・BlowOverlap 1.3・ContactSelf 1.2・FighterStanding 1.2・SweepSetup 1.1・PostStep 0.9・RenderParts 0.9・FighterSplit 0.9・RunMass 0.7・MayTouch 0.6・SetupFar 0.6・PostWounds 0.5・Snap 0.5・SnapFind 0.5・Perception 0.5・BlowStep 0.4・PostDebris 0.4
- 種 1 の 7.35 s: **40.3**（破片 0、GC0 0）: Weapons 29.8・SweepRun 24.5・RunCut 24.0・ContactOther 18.7・KernelBlow 15.1・KernelPrepare 8.8・BlowPatch 6.5・KernelPrepareMiss 6.5・WeaponClash 5.7・Control 4.9・ContactClash 4.0・RenderBridges 3.7・PostStep 2.4・BotRead 2.4・Bepu 2.3・DriveFighter 2.0・PostWounds 2.0・ApplyControl 1.9・ContactSelf 1.6・ClashPush 1.5・ContactRepass 1.5・BlowOverlap 1.2・FighterStanding 1.1・KernelBlowMiss 1.1・RenderParts 1.0・SweepSetup 0.8・BlowFinish 0.8・FighterSplit 0.7・MayTouch 0.6・Perception 0.5・RunMass 0.4・PostDebris 0.4・SetupFar 0.4・BlowStep 0.4・Snap 0.4・SnapFind 0.3
- 種 1 の 7.27 s: **39.9**（破片 0、GC0 0）: Weapons 31.1・SweepRun 24.4・RunCut 24.0・ContactOther 18.6・KernelBlow 14.7・KernelPrepare 9.2・KernelPrepareMiss 7.1・BlowPatch 6.5・WeaponClash 5.8・Control 4.5・ContactClash 4.1・RenderBridges 3.9・Bepu 2.4・KernelBlowMiss 2.2・DriveFighter 2.0・ContactRepass 1.9・ApplyControl 1.9・BotRead 1.8・RenderParts 1.6・ClashPush 1.5・ContactSelf 1.5・BlowFinish 1.2・FighterStanding 1.2・SweepSetup 1.1・PostStep 1.1・BlowOverlap 0.8・PostWounds 0.7・MayTouch 0.6・FighterSplit 0.6・SetupFar 0.6・Perception 0.5・BlowStep 0.4・PostDebris 0.4・Snap 0.4・RunMass 0.3・SnapFind 0.3
- 種 1 の 7.22 s: **39.3**（破片 0、GC0 0）: Weapons 29.9・SweepRun 22.8・RunCut 22.5・ContactOther 15.2・KernelBlow 12.7・KernelPrepare 9.6・KernelPrepareMiss 7.9・WeaponClash 7.5・ContactClash 5.8・KernelBlowMiss 4.7・Control 4.1・RenderBridges 3.9・PostStep 2.5・BlowPatch 2.5・ContactRepass 2.3・Bepu 2.2・DriveFighter 2.1・PostWounds 2.0・ApplyControl 1.9・RenderParts 1.7・ClashPush 1.5・BlowOverlap 1.5・ContactSelf 1.4・BotRead 1.3・FighterStanding 1.2・SweepSetup 1.1・SetupFar 0.6・MayTouch 0.6・Perception 0.5・PostDebris 0.4・FighterSplit 0.4・Snap 0.3
- 種 1 の 7.28 s: **39.0**（破片 0、GC0 0）: Weapons 29.3・SweepRun 23.2・RunCut 22.6・ContactOther 17.3・KernelBlow 13.5・KernelPrepare 9.0・KernelPrepareMiss 6.4・WeaponClash 5.8・BlowPatch 5.6・RenderBridges 4.3・ContactClash 4.0・Control 3.9・PostStep 2.4・Bepu 2.4・DriveFighter 2.1・PostWounds 2.0・ContactRepass 1.9・ApplyControl 1.9・KernelBlowMiss 1.6・ContactSelf 1.6・ClashPush 1.5・BotRead 1.3・FighterStanding 1.2・BlowOverlap 1.0・SweepSetup 1.0・FighterSplit 0.7・MayTouch 0.6・RenderParts 0.6・SetupFar 0.5・RunMass 0.5・Perception 0.5・BlowFinish 0.4・PostDebris 0.4・Snap 0.4・SnapFind 0.3・BlowStep 0.3
- 種 1 の 4.05 s: **38.5**（破片 0、GC0 1）: Weapons 30.7・SweepRun 23.5・RunCut 22.4・WeaponClash 14.5・KernelBlow 14.2・ContactClash 13.1・ContactOther 13.0・KernelPrepare 8.2・KernelPrepareMiss 6.3・BlowPatch 4.7・RenderBridges 3.3・Control 3.1・KernelBlowMiss 2.9・SweepSetup 2.6・DriveFighter 1.9・CacheFilled 1.9・PostStep 1.9・PostWounds 1.9・Bepu 1.8・ApplyControl 1.8・BlowOverlap 1.8・FighterStanding 1.3・ClashPush 1.3・RunMass 1.0・RenderParts 0.8・BlowStep 0.8・ContactRepass 0.8・BotRead 0.7・Snap 0.6・MayTouch 0.5・FighterSplit 0.4・SnapFind 0.4・Perception 0.4・SetupFar 0.4・Disconnect 0.3
- 種 1 の 7.38 s: **37.2**（破片 0、GC0 0）: Weapons 27.5・SweepRun 21.2・RunCut 21.0・ContactOther 15.2・KernelBlow 11.5・KernelPrepare 9.4・KernelPrepareMiss 6.7・WeaponClash 6.1・BlowPatch 4.6・Control 4.5・ContactClash 4.4・RenderBridges 4.0・Bepu 2.4・PostStep 2.3・DriveFighter 2.0・PostWounds 1.9・BotRead 1.9・ApplyControl 1.9・ClashPush 1.5・ContactSelf 1.5・ContactRepass 1.5・FighterStanding 1.2・RenderParts 1.0・SweepSetup 0.8・KernelBlowMiss 0.8・BlowOverlap 0.7・MayTouch 0.6・BlowFinish 0.6・Perception 0.5・PostDebris 0.4・Snap 0.4・SetupFar 0.4・SnapFind 0.3
- 種 1 の 7.32 s: **36.5**（破片 0、GC0 0）: Weapons 26.8・SweepRun 20.8・RunCut 20.3・ContactOther 16.0・KernelBlow 12.0・KernelPrepare 8.2・KernelPrepareMiss 6.0・BlowPatch 5.2・WeaponClash 4.9・Control 4.0・RenderBridges 3.9・ContactClash 3.2・PostStep 2.5・Bepu 2.4・DriveFighter 2.1・PostWounds 2.1・ApplyControl 1.9・ClashPush 1.6・ContactRepass 1.6・ContactSelf 1.5・BotRead 1.2・FighterStanding 1.2・KernelBlowMiss 1.2・RenderParts 1.0・SweepSetup 0.9・FighterSplit 0.7・MayTouch 0.6・BlowOverlap 0.6・RunMass 0.5・Perception 0.5・SetupFar 0.4・PostDebris 0.4・Snap 0.3
- 種 1 の 7.30 s: **35.9**（破片 0、GC0 0）: Weapons 27.2・SweepRun 21.3・RunCut 20.8・ContactOther 15.2・KernelBlow 11.9・KernelPrepare 8.9・KernelPrepareMiss 6.1・WeaponClash 5.6・BlowPatch 4.4・Control 4.3・ContactClash 4.0・RenderBridges 3.9・Bepu 2.5・DriveFighter 2.0・ApplyControl 1.9・ContactSelf 1.9・ContactRepass 1.7・BotRead 1.6・ClashPush 1.5・KernelBlowMiss 1.2・FighterStanding 1.2・PostStep 1.0・RenderParts 1.0・SweepSetup 0.9・BlowOverlap 0.8・MayTouch 0.6・FighterSplit 0.6・PostWounds 0.6・Perception 0.5・RunMass 0.5・BlowFinish 0.5・SetupFar 0.5・PostDebris 0.4・Snap 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **131.1**（ボクセル 103.8）
- 種 1 の 0.02 s（1 フレーム目）: **12.3**（ボクセル 11.8）
- 種 1 の 4.53 s（272 フレーム目）: **9.3**（ボクセル 5.4）
- 種 1 の 0.05 s（3 フレーム目）: **8.9**（ボクセル 8.7）
- 種 1 の 0.03 s（2 フレーム目）: **8.7**（ボクセル 8.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **12.3**、p99 6.7

## perf fist（2026-12-19 23:01、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 11.1 s。物理 152・判断 131。
チェックサム（計測あり）: 3287e4da1660d865 / 計測なし: 3287e4da1660d865（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.91 | 3.46 | 6.85 | 8.28 | 10.14 | 0.0% | 18 / 0 |
| 描画の詰め（CPU） | 2.09 | 1.97 | 3.08 | 3.82 | 119.94 | | |
| 　うちボクセル（FillVoxels） | 1.90 | 1.81 | 2.89 | 3.47 | 62.55 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.134 | 29.0% | 1.43 | 1.43 | 5.80 |
| 　Perception | 0.182 | 4.7% | 0.22 | 0.26 | 1.26 |
| 　BotRead | 0.311 | 8.0% | 0.34 | 0.35 | 1.44 |
| 　BotPerceive | 0.049 | 1.3% | 0.07 | 0.10 | 0.71 |
| 　BotRead2 | 0.011 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.007 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.069 | 1.8% | 0.07 | 0.07 | 0.12 |
| 　DriveFighter | 0.621 | 15.9% | 0.85 | 0.79 | 4.49 |
| 　ApplyControl | 0.602 | 15.4% | 0.83 | 0.77 | 4.46 |
| 　FighterStamina | 0.090 | 2.3% | 0.10 | 0.10 | 1.07 |
| 　FighterStanding | 0.414 | 10.6% | 0.42 | 0.42 | 3.18 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.034 | 0.9% | 0.03 | 0.03 | 0.09 |
| 　Remember | 0.018 | 0.5% | 0.02 | 0.02 | 0.05 |
| Bepu | 0.831 | 21.3% | 1.10 | 1.08 | 1.36 |
| CanvasImpacts | 0.014 | 0.4% | 0.02 | 0.02 | 0.05 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.05 |
| Weapons | 1.722 | 44.1% | 5.81 | 5.72 | 7.51 |
| 　MayTouch | 0.027 | 0.7% | 0.03 | 0.03 | 0.06 |
| 　SweepSetup | 0.093 | 2.4% | 0.34 | 0.32 | 1.80 |
| 　SetupRelative | 0.015 | 0.4% | 0.04 | 0.04 | 0.08 |
| 　SetupFar | 0.047 | 1.2% | 0.16 | 0.16 | 0.21 |
| 　SweepRun | 0.970 | 24.8% | 4.25 | 4.18 | 5.45 |
| 　RunCut | 0.965 | 24.7% | 4.20 | 4.14 | 5.41 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.001 | 0.0% | 0.03 | 0.02 | 0.26 |
| 　Bend | 0.004 | 0.1% | 0.03 | 0.03 | 0.15 |
| 　Cut | 0.029 | 0.7% | 0.23 | 0.21 | 1.50 |
| 　WeaponClash | 0.347 | 8.9% | 1.32 | 1.39 | 2.96 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.163 | 4.2% | 0.44 | 0.46 | 0.79 |
| 　ContactOther | 0.907 | 23.2% | 3.79 | 3.64 | 5.36 |
| 　ContactClash | 0.175 | 4.5% | 0.87 | 0.92 | 2.23 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.65 |
| FighterSplit | 0.031 | 0.8% | 0.13 | 0.11 | 1.52 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.117 | 3.0% | 0.13 | 0.12 | 0.65 |
| 　PostWounds | 0.115 | 2.9% | 0.13 | 0.11 | 0.65 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.409 | 10.5% | 1.14 | 0.96 | 8.67 |
| 　RenderBridges | 1.477 | 37.8% | 4.51 | 3.79 | 49.96 |
| 　KernelPrepare | 0.640 | 16.4% | 2.30 | 2.26 | 3.18 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　KernelBlow | 0.315 | 8.1% | 1.87 | 1.84 | 3.27 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　KernelPrepareMiss | 0.574 | 14.7% | 1.93 | 1.86 | 2.83 |
| 　KernelBlowMiss | 0.088 | 2.2% | 0.39 | 0.37 | 0.86 |
| 　CacheDistance | 0.004 | 0.1% | 0.07 | 0.05 | 1.06 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.12 |
| 　BlowOverlap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　BlowPatch | 0.019 | 0.5% | 0.12 | 0.12 | 0.27 |
| 　BlowStep | 0.003 | 0.1% | 0.02 | 0.02 | 0.04 |
| 　BlowFinish | 0.017 | 0.4% | 0.12 | 0.12 | 0.27 |
| （枠の外） | 0.007 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.0 / 21.8 | 8.7 / 31.5 | 81% | 0.907 / 3.64 | 80% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.3 / 18.5 | 1.5 / 7.2 | 19% | 0.175 / 0.92 | 20% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 680 | 11.33 | 10.1 | Weapons 7.5 |  | 拳 1 ・ 削り 1 |
| 1 | 1057 | 17.62 | 9.7 | Weapons 7.0 |  | 削り 1 |
| 1 | 808 | 13.47 | 9.0 | Weapons 6.1 |  | 削り 1 |
| 1 | 1421 | 23.68 | 9.0 | Weapons 6.7 |  |  |
| 1 | 588 | 9.80 | 8.8 | Weapons 6.2 |  |  |
| 1 | 809 | 13.48 | 8.6 | Weapons 5.9 |  |  |
| 1 | 1065 | 17.75 | 8.5 | Weapons 6.0 |  |  |
| 1 | 586 | 9.77 | 8.5 | Weapons 5.9 |  | 拳 1 |
| 1 | 587 | 9.78 | 8.5 | Weapons 6.0 |  |  |
| 1 | 1342 | 22.37 | 8.5 | Weapons 5.8 |  |  |
| 1 | 0 | 0.00 | 8.5 | Control 5.8 | gen0 |  |
| 1 | 1059 | 17.65 | 8.4 | Weapons 5.8 |  |  |
| 1 | 590 | 9.83 | 8.4 | Weapons 6.0 |  |  |
| 1 | 1645 | 27.42 | 8.4 | Weapons 6.2 |  | 拳 1 |
| 1 | 1340 | 22.33 | 8.4 | Weapons 5.8 |  |  |
| 1 | 325 | 5.42 | 8.4 | Weapons 5.7 |  |  |
| 1 | 1060 | 17.67 | 8.3 | Weapons 5.8 |  |  |
| 1 | 1341 | 22.35 | 8.3 | Weapons 5.8 |  |  |
| 1 | 1339 | 22.32 | 8.2 | Weapons 5.6 |  |  |
| 1 | 942 | 15.70 | 8.2 | Weapons 5.2 |  |  |
| 1 | 1551 | 25.85 | 8.0 | Weapons 5.1 |  |  |
| 1 | 943 | 15.72 | 8.0 | Weapons 5.1 |  |  |
| 1 | 1422 | 23.70 | 8.0 | Weapons 5.8 |  |  |
| 1 | 1423 | 23.72 | 8.0 | Weapons 5.7 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 39、Candidates 9529 / 37110、ScanSamples 47 / 211、ChunksTested 82 / 419、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 7 / 137、DistanceRebuildCells 126 / 2206、ChunksCleared 20 / 95、NearSweepsSelf 0 / 0、NearSweepsOther 9 / 32、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 7、CallsSelf 0 / 0、CallsOther 17 / 22、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 40 / 200、RunSamples 1 / 7

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 11.33 s: **10.1**（破片 0、GC0 0）: Weapons 7.5・ContactOther 4.5・SweepRun 4.0・RunCut 3.7・KernelPrepare 2.0・KernelBlow 1.7・KernelPrepareMiss 1.7・RenderBridges 1.6・Cut 1.5・Control 1.4・Bepu 1.1・WeaponClash 1.1・SweepSetup 1.0・RenderParts 0.9・CacheDistance 0.7・ContactClash 0.7・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.5・BotRead 0.5・FighterStanding 0.4・ClashPush 0.4
- 種 1 の 17.62 s: **9.7**（破片 0、GC0 0）: Weapons 7.0・SweepRun 5.5・ContactOther 5.4・RunCut 5.3・KernelBlow 3.0・RenderBridges 2.5・KernelPrepare 2.2・KernelPrepareMiss 1.5・Control 1.1・WeaponClash 1.1・Bepu 0.9・RenderParts 0.7・ContactClash 0.7・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.5・SweepSetup 0.5・FighterStanding 0.4・PostStep 0.4・PostWounds 0.4・ClashPush 0.4
- 種 1 の 13.47 s: **9.0**（破片 0、GC0 0）: Weapons 6.1・ContactOther 4.3・SweepRun 4.3・RunCut 4.1・RenderBridges 2.5・KernelPrepare 2.2・KernelBlow 1.9・KernelPrepareMiss 1.8・WeaponClash 1.4・Control 1.2・Bepu 1.2・ClashPush 0.7・DriveFighter 0.7・ApplyControl 0.7・RenderParts 0.7・ContactClash 0.6・SweepSetup 0.6・KernelBlowMiss 0.5・FighterStanding 0.4
- 種 1 の 23.68 s: **9.0**（破片 0、GC0 0）: Weapons 6.7・SweepRun 5.4・RunCut 5.4・ContactOther 3.8・KernelBlow 3.3・WeaponClash 2.4・KernelPrepare 2.1・ContactClash 2.0・RenderBridges 1.6・KernelPrepareMiss 1.4・Control 1.2・Bepu 0.9・RenderParts 0.6・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・KernelBlowMiss 0.4・ClashPush 0.4
- 種 1 の 9.80 s: **8.8**（破片 0、GC0 0）: Weapons 6.2・SweepRun 4.6・RunCut 4.6・ContactOther 4.2・KernelPrepare 3.2・KernelPrepareMiss 2.8・RenderBridges 1.8・KernelBlow 1.3・Bepu 1.2・Control 1.2・WeaponClash 1.2・ContactClash 0.8・DriveFighter 0.6・ApplyControl 0.6・RenderParts 0.6・KernelBlowMiss 0.5・FighterStanding 0.4・BotRead 0.4・ClashPush 0.4・Cut 0.3・SweepSetup 0.3
- 種 1 の 13.48 s: **8.6**（破片 0、GC0 0）: Weapons 5.9・SweepRun 4.3・RunCut 4.3・ContactOther 4.1・KernelPrepare 2.5・KernelPrepareMiss 2.3・RenderBridges 2.0・KernelBlow 1.8・WeaponClash 1.3・Bepu 1.1・Control 1.1・ClashPush 0.7・RenderParts 0.6・DriveFighter 0.6・ApplyControl 0.6・ContactClash 0.6・FighterStanding 0.4・PostStep 0.4・PostWounds 0.4・KernelBlowMiss 0.3
- 種 1 の 17.75 s: **8.5**（破片 0、GC0 0）: Weapons 6.0・SweepRun 4.9・RunCut 4.9・ContactOther 4.8・KernelPrepare 2.7・KernelPrepareMiss 2.2・KernelBlow 2.2・RenderBridges 1.3・RenderParts 1.1・Control 1.1・Bepu 1.0・DriveFighter 0.6・ApplyControl 0.6・WeaponClash 0.6・FighterStanding 0.4・ContactClash 0.3・KernelBlowMiss 0.3
- 種 1 の 9.77 s: **8.5**（破片 0、GC0 0）: Weapons 5.9・SweepRun 4.0・RunCut 4.0・ContactOther 3.6・KernelPrepare 2.1・KernelBlow 1.9・RenderBridges 1.9・KernelPrepareMiss 1.6・WeaponClash 1.3・Control 1.2・Bepu 1.2・RenderParts 0.9・ContactClash 0.8・DriveFighter 0.6・ApplyControl 0.6・ClashPush 0.5・KernelBlowMiss 0.5・Cut 0.5・FighterStanding 0.4・BotRead 0.4・SweepSetup 0.3
- 種 1 の 9.78 s: **8.5**（破片 0、GC0 0）: Weapons 6.0・SweepRun 4.4・RunCut 4.4・ContactOther 3.9・KernelPrepare 2.3・KernelBlow 2.1・RenderBridges 1.9・KernelPrepareMiss 1.9・WeaponClash 1.4・Control 1.2・Bepu 1.2・RenderParts 1.1・ContactClash 0.9・KernelBlowMiss 0.8・DriveFighter 0.6・ApplyControl 0.6・ClashPush 0.5・FighterStanding 0.4・BotRead 0.4
- 種 1 の 22.37 s: **8.5**（破片 0、GC0 0）: Weapons 5.8・SweepRun 4.1・RunCut 4.1・ContactOther 2.9・KernelPrepare 2.7・KernelPrepareMiss 2.5・WeaponClash 2.3・RenderBridges 1.8・ContactClash 1.5・KernelBlow 1.3・Bepu 1.2・Control 1.1・ClashPush 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotRead 0.3・SweepSetup 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **119.9**（ボクセル 62.5）
- 種 1 の 0.02 s（1 フレーム目）: **11.3**（ボクセル 6.8）
- 種 1 の 0.03 s（2 フレーム目）: **5.4**（ボクセル 5.0）
- 種 1 の 0.18 s（11 フレーム目）: **5.3**（ボクセル 4.9）
- 種 1 の 0.10 s（6 フレーム目）: **5.2**（ボクセル 4.7）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **11.3**、p99 3.7

## perf fist（2026-12-19 23:02、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.0 s。物理 152・判断 131。
チェックサム（計測あり）: 8a0dea4ca3acc9a8 / 計測なし: 8a0dea4ca3acc9a8（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.05 | 3.82 | 9.53 | 11.95 | 90.17 | 0.1% | 22 / 1 |
| 物理（隠した切り替えを除く） | 5.00 | 3.82 | 9.51 | 11.93 | 15.27 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 90.17 | | | | 90.17 | | |
| 描画の詰め（CPU） | 1.49 | 1.42 | 2.57 | 3.61 | 81.61 | | |
| 　うちボクセル（FillVoxels） | 1.33 | 1.29 | 2.45 | 3.37 | 61.47 | | |
| 飛んでいる破片の数（描画の粒） | 196 | 0 | 1810 | 1859 | 1877 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.062 | 21.1% | 1.73 | 1.59 | 6.14 |
| 　Perception | 0.180 | 3.6% | 0.20 | 0.19 | 1.19 |
| 　BotRead | 0.234 | 4.6% | 0.46 | 0.42 | 2.52 |
| 　BotPerceive | 0.044 | 0.9% | 0.15 | 0.13 | 0.56 |
| 　BotRead2 | 0.008 | 0.2% | 0.01 | 0.01 | 0.66 |
| 　BotChoose | 0.004 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　BotExecute | 0.043 | 0.8% | 0.07 | 0.07 | 0.12 |
| 　DriveFighter | 0.609 | 12.1% | 1.06 | 0.95 | 5.55 |
| 　ApplyControl | 0.588 | 11.7% | 1.04 | 0.93 | 5.52 |
| 　FighterStamina | 0.089 | 1.8% | 0.37 | 0.30 | 5.02 |
| 　FighterStanding | 0.326 | 6.5% | 0.42 | 0.41 | 4.14 |
| 　FighterDown | 0.074 | 1.5% | 0.01 | 0.01 | 0.25 |
| 　ControlTail | 0.016 | 0.3% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.035 | 0.7% | 0.04 | 0.04 | 0.09 |
| 　Remember | 0.019 | 0.4% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.938 | 18.6% | 1.14 | 1.12 | 1.66 |
| CanvasImpacts | 0.016 | 0.3% | 0.02 | 0.14 | 2.99 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.02 |
| Weapons | 0.982 | 19.5% | 4.75 | 4.46 | 7.23 |
| 　MayTouch | 0.026 | 0.5% | 0.03 | 0.03 | 0.08 |
| 　SweepSetup | 0.045 | 0.9% | 0.24 | 0.23 | 1.24 |
| 　SetupRelative | 0.006 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　SetupFar | 0.021 | 0.4% | 0.13 | 0.13 | 0.21 |
| 　SweepRun | 0.432 | 8.6% | 3.44 | 3.19 | 5.54 |
| 　RunCut | 0.430 | 8.5% | 3.42 | 3.18 | 5.52 |
| 　RunMass | 0.000 | 0.0% | 0.00 | 0.00 | 0.26 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.02 | 0.31 |
| 　Cut | 0.016 | 0.3% | 0.12 | 0.11 | 0.42 |
| 　WeaponClash | 0.201 | 4.0% | 1.39 | 1.35 | 2.80 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.084 | 1.7% | 0.44 | 0.43 | 0.75 |
| 　ContactOther | 0.380 | 7.5% | 2.80 | 2.57 | 5.32 |
| 　ContactClash | 0.109 | 2.2% | 0.93 | 0.90 | 2.06 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.043 | 0.8% | 0.11 | 0.10 | 3.42 |
| After | 0.008 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 1.855 | 36.8% | 9.61 | 8.50 | 87.40 |
| 　PostDebris | 0.072 | 1.4% | 0.00 | 0.03 | 0.76 |
| 　PostWounds | 1.731 | 34.3% | 4.79 | 4.86 | 5.80 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.049 | 1.0% | 4.82 | 3.61 | 86.72 |
| 　RoundWorld | 0.001 | 0.0% | 0.05 | 0.04 | 0.98 |
| 　RoundSpawn | 0.000 | 0.0% | 0.03 | 0.02 | 0.56 |
| 　RoundBodies | 0.046 | 0.9% | 4.55 | 3.41 | 81.91 |
| 　BodyGrid | 0.024 | 0.5% | 2.37 | 1.78 | 42.62 |
| 　BodyRigid | 0.002 | 0.0% | 0.23 | 0.18 | 4.23 |
| 　BodyParts | 0.006 | 0.1% | 0.57 | 0.43 | 10.32 |
| 　BodyBridges | 0.014 | 0.3% | 1.37 | 1.02 | 24.59 |
| 　RoundArm | 0.001 | 0.0% | 0.15 | 0.11 | 2.62 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.18 |
| 　RenderParts | 0.259 | 5.1% | 0.42 | 0.44 | 8.39 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.058 | 21.0% | 1.81 | 1.73 | 49.31 |
| 　KernelPrepare | 0.283 | 5.6% | 2.24 | 2.08 | 3.67 |
| 　KernelPose | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelBlow | 0.142 | 2.8% | 1.16 | 1.07 | 3.11 |
| 　FinishReplay | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepareMiss | 0.249 | 4.9% | 1.95 | 1.82 | 3.53 |
| 　KernelBlowMiss | 0.036 | 0.7% | 0.21 | 0.19 | 0.62 |
| 　CacheFilled | 0.000 | 0.0% | 0.02 | 0.01 | 0.28 |
| 　CacheDistance | 0.004 | 0.1% | 0.02 | 0.02 | 0.95 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.02 | 0.29 |
| 　BlowPatch | 0.010 | 0.2% | 0.08 | 0.08 | 0.25 |
| 　BlowStep | 0.001 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　BlowFinish | 0.009 | 0.2% | 0.08 | 0.07 | 0.31 |
| （枠の外） | 0.101 | 2.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.5 / 18.9 | 3.6 / 24.6 | 77% | 0.380 / 2.57 | 74% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.2 / 18.1 | 0.9 / 7.3 | 23% | 0.109 / 0.90 | 26% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1214 | 20.23 | 90.2 | PostStep 87.4 | gen0 | ラウンド 1→2 |
| 1 | 1533 | 25.55 | 15.3 | Weapons 7.2 |  |  |
| 1 | 1531 | 25.52 | 14.7 | Weapons 7.0 |  |  |
| 1 | 1529 | 25.48 | 14.3 | Weapons 6.4 |  |  |
| 1 | 1535 | 25.58 | 14.3 | Weapons 6.6 |  |  |
| 1 | 1309 | 21.82 | 13.8 | Weapons 6.0 |  |  |
| 1 | 1525 | 25.42 | 13.8 | Weapons 6.0 |  |  |
| 1 | 1285 | 21.42 | 13.6 | Control 6.1 | gen2 |  |
| 1 | 1307 | 21.78 | 13.0 | Weapons 5.4 |  |  |
| 1 | 1311 | 21.85 | 12.9 | PostStep 5.1 |  |  |
| 1 | 1527 | 25.45 | 12.9 | Weapons 5.4 |  |  |
| 1 | 1797 | 29.95 | 12.8 | Weapons 5.7 |  |  |
| 1 | 1549 | 25.82 | 12.5 | PostStep 5.0 |  |  |
| 1 | 1493 | 24.88 | 12.5 | PostStep 5.0 |  |  |
| 1 | 1605 | 26.75 | 12.4 | Weapons 5.0 |  |  |
| 1 | 1215 | 20.25 | 12.4 | PostStep 5.1 |  |  |
| 1 | 1551 | 25.85 | 12.0 | PostStep 5.3 |  |  |
| 1 | 1469 | 24.48 | 12.0 | PostStep 5.1 |  |  |
| 1 | 1465 | 24.42 | 11.9 | PostStep 5.1 |  |  |
| 1 | 841 | 14.02 | 11.8 | PostStep 5.7 |  | 切断 1 ・ 落ちた破片 24 |
| 1 | 1313 | 21.88 | 11.7 | PostStep 5.0 |  |  |
| 1 | 1467 | 24.45 | 11.7 | PostStep 5.1 |  |  |
| 1 | 1537 | 25.62 | 11.6 | PostStep 5.0 |  |  |
| 1 | 1489 | 24.82 | 11.6 | PostStep 5.2 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 5 / 34、Candidates 4185 / 30641、ScanSamples 21 / 135、ChunksTested 37 / 226、BridgeCells 0 / 0、FilledRebuildCells 6 / 555、BeamRebuildCells 25 / 760、DistanceRebuildCells 140 / 732、ChunksCleared 7 / 34、NearSweepsSelf 0 / 0、NearSweepsOther 4 / 26、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 8、CallsSelf 0 / 0、CallsOther 16 / 19、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 18 / 112、RunSamples 1 / 5

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 20.23 s: **90.2**（破片 0、GC0 2）: PostStep 87.4・PostRound 86.7・RoundBodies 81.9・BodyGrid 42.6・BodyBridges 24.6・BodyParts 10.3・RenderBridges 7.2・BodyRigid 4.2・RoundArm 2.6・Bepu 1.3・RenderParts 1.1・Control 1.0・RoundWorld 1.0・PostWounds 0.7・DriveFighter 0.6・ApplyControl 0.6・RoundSpawn 0.6
- 種 1 の 25.55 s: **15.3**（破片 0、GC0 0）: Weapons 7.2・SweepRun 5.5・RunCut 5.4・ContactOther 5.2・PostStep 5.1・PostWounds 5.0・KernelPrepare 3.5・KernelPrepareMiss 3.2・KernelBlow 1.9・RenderBridges 1.8・Control 1.5・Bepu 1.3・WeaponClash 1.2・BotRead 0.7・DriveFighter 0.6・ContactClash 0.6・ApplyControl 0.6・ClashPush 0.5・KernelBlowMiss 0.5・FighterStanding 0.4・BotPerceive 0.4・SweepSetup 0.3
- 種 1 の 25.52 s: **14.7**（破片 0、GC0 0）: Weapons 7.0・SweepRun 5.3・RunCut 5.3・PostStep 4.9・PostWounds 4.9・ContactOther 4.9・KernelPrepare 3.6・KernelPrepareMiss 3.2・KernelBlow 1.6・RenderBridges 1.5・Bepu 1.4・WeaponClash 1.4・Control 1.2・ContactClash 0.8・DriveFighter 0.6・ApplyControl 0.6・ClashPush 0.5・FighterStanding 0.4・BotRead 0.4・SweepSetup 0.4
- 種 1 の 25.48 s: **14.3**（破片 0、GC0 0）: Weapons 6.4・PostStep 4.9・PostWounds 4.9・SweepRun 4.8・RunCut 4.8・ContactOther 4.0・KernelPrepare 3.0・KernelPrepareMiss 2.6・KernelBlow 1.8・WeaponClash 1.7・RenderBridges 1.7・Bepu 1.5・Control 1.2・ContactClash 1.1・DriveFighter 0.6・ApplyControl 0.6・ClashPush 0.6・FighterStanding 0.4・BotRead 0.4・SweepSetup 0.3
- 種 1 の 25.58 s: **14.3**（破片 0、GC0 0）: Weapons 6.6・SweepRun 5.0・RunCut 5.0・PostStep 5.0・PostWounds 5.0・ContactOther 4.6・KernelPrepare 3.6・KernelPrepareMiss 3.4・RenderBridges 1.8・KernelBlow 1.4・WeaponClash 1.3・Bepu 1.2・Control 1.2・ContactClash 0.8・DriveFighter 0.7・ApplyControl 0.6・ClashPush 0.6・FighterStanding 0.4・KernelBlowMiss 0.4・BotRead 0.4・SweepSetup 0.3
- 種 1 の 21.82 s: **13.8**（破片 0、GC0 0）: Weapons 6.0・PostStep 4.9・PostWounds 4.9・SweepRun 4.4・RunCut 4.4・KernelPrepare 3.5・KernelPrepareMiss 3.2・ContactOther 2.8・WeaponClash 2.7・ContactClash 2.0・Bepu 1.4・RenderBridges 1.4・Control 1.3・KernelBlow 0.8・ClashPush 0.7・DriveFighter 0.7・ApplyControl 0.7・FighterStanding 0.5・BotRead 0.4・SweepSetup 0.4
- 種 1 の 25.42 s: **13.8**（破片 0、GC0 0）: Weapons 6.0・PostStep 4.8・PostWounds 4.8・SweepRun 4.7・RunCut 4.7・ContactOther 3.8・KernelPrepare 2.9・KernelPrepareMiss 2.5・KernelBlow 1.8・RenderBridges 1.7・WeaponClash 1.6・Control 1.5・Bepu 1.2・ContactClash 1.2・BotRead 0.7・DriveFighter 0.6・ApplyControl 0.6・RenderParts 0.6・FighterStanding 0.4・ClashPush 0.4・BotPerceive 0.4・KernelBlowMiss 0.3
- 種 1 の 21.42 s: **13.6**（破片 0、GC0 2）: Control 6.1・PostStep 5.8・PostWounds 5.8・DriveFighter 5.6・ApplyControl 5.5・FighterStamina 5.0・RenderBridges 1.0・Bepu 0.8・Weapons 0.6・RenderParts 0.5・FighterStanding 0.4・BotRead 0.4
- 種 1 の 21.78 s: **13.0**（破片 0、GC0 0）: Weapons 5.4・PostStep 5.0・PostWounds 5.0・SweepRun 3.7・RunCut 3.7・KernelPrepare 3.1・KernelPrepareMiss 2.9・WeaponClash 2.5・ContactOther 2.5・ContactClash 1.7・RenderBridges 1.3・Bepu 1.2・Control 1.2・ClashPush 0.7・DriveFighter 0.6・KernelBlow 0.6・ApplyControl 0.6・RenderParts 0.5・FighterStanding 0.4・SweepSetup 0.4・BotRead 0.4
- 種 1 の 21.85 s: **12.9**（破片 0、GC0 0）: PostStep 5.1・PostWounds 5.1・Weapons 5.1・SweepRun 3.5・RunCut 3.5・KernelPrepare 2.7・KernelPrepareMiss 2.6・ContactOther 2.4・WeaponClash 2.2・ContactClash 1.5・RenderBridges 1.5・Bepu 1.3・Control 1.2・KernelBlow 0.7・ClashPush 0.7・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotRead 0.4・SweepSetup 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **81.6**（ボクセル 61.5）
- 種 1 の 0.02 s（1 フレーム目）: **11.5**（ボクセル 7.2）
- 種 1 の 20.23 s（1214 フレーム目）: **9.1**（ボクセル 8.5）
- 種 1 の 0.27 s（16 フレーム目）: **5.4**（ボクセル 5.3）
- 種 1 の 0.08 s（5 フレーム目）: **5.3**（ボクセル 5.2）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **11.5**、p99 3.4

## perf fist（2026-12-19 23:03、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 36.3 s。物理 152・判断 131。
チェックサム（計測あり）: 6eb485f42a5def8a / 計測なし: 6eb485f42a5def8a（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 18.28 | 17.67 | 22.03 | 23.36 | 31.75 | 80.5% | 61 / 1 |
| 描画の詰め（CPU） | 1.68 | 1.29 | 3.19 | 4.50 | 104.70 | | |
| 　うちボクセル（FillVoxels） | 1.58 | 1.21 | 3.12 | 4.12 | 81.72 | | |
| 飛んでいる破片の数（描画の粒） | 8 | 0 | 48 | 59 | 63 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 4.038 | 22.1% | 5.50 | 5.27 | 11.33 |
| 　Perception | 0.231 | 1.3% | 0.24 | 0.28 | 1.08 |
| 　BotRead | 0.135 | 0.7% | 0.42 | 0.41 | 2.15 |
| 　BotPerceive | 0.028 | 0.2% | 0.15 | 0.13 | 0.67 |
| 　BotRead2 | 0.006 | 0.0% | 0.01 | 0.01 | 1.87 |
| 　BotChoose | 0.003 | 0.0% | 0.00 | 0.01 | 0.19 |
| 　BotExecute | 0.018 | 0.1% | 0.05 | 0.05 | 0.07 |
| 　DriveFighter | 3.549 | 19.4% | 4.56 | 4.35 | 8.62 |
| 　ApplyControl | 3.355 | 18.3% | 4.25 | 4.07 | 8.42 |
| 　FighterStamina | 0.269 | 1.5% | 0.52 | 0.46 | 4.32 |
| 　FighterStanding | 2.662 | 14.6% | 3.28 | 3.21 | 5.42 |
| 　Locomotion | 1.560 | 8.5% | 1.93 | 1.87 | 4.07 |
| 　DownBearing | 0.066 | 0.4% | 0.08 | 0.08 | 0.81 |
| 　FighterDown | 0.206 | 1.1% | 0.00 | 0.01 | 0.38 |
| 　ControlTail | 0.040 | 0.2% | 0.04 | 0.04 | 0.10 |
| PreBepu | 0.101 | 0.5% | 0.10 | 0.10 | 0.75 |
| 　Remember | 0.064 | 0.4% | 0.06 | 0.06 | 0.11 |
| Bepu | 1.648 | 9.0% | 1.48 | 1.51 | 2.37 |
| CanvasImpacts | 0.061 | 0.3% | 0.06 | 0.06 | 0.63 |
| FistHits | 0.004 | 0.0% | 0.01 | 0.01 | 0.02 |
| Weapons | 11.618 | 63.5% | 16.64 | 16.51 | 18.59 |
| 　MayTouch | 1.172 | 6.4% | 1.16 | 1.16 | 1.30 |
| 　SweepSetup | 0.402 | 2.2% | 0.71 | 0.66 | 2.01 |
| 　SetupRelative | 0.086 | 0.5% | 0.09 | 0.09 | 0.16 |
| 　SetupFar | 0.165 | 0.9% | 0.33 | 0.32 | 1.37 |
| 　SweepRun | 7.488 | 41.0% | 11.70 | 11.61 | 13.30 |
| 　RunCut | 7.461 | 40.8% | 11.63 | 11.55 | 13.25 |
| 　RunSeparate | 0.006 | 0.0% | 0.02 | 0.02 | 0.06 |
| 　RunMass | 0.001 | 0.0% | 0.02 | 0.02 | 0.22 |
| 　Snap | 0.107 | 0.6% | 0.26 | 0.25 | 0.63 |
| 　SnapStiffness | 0.014 | 0.1% | 0.04 | 0.04 | 0.24 |
| 　SnapFind | 0.089 | 0.5% | 0.21 | 0.20 | 0.38 |
| 　Bend | 0.002 | 0.0% | 0.03 | 0.03 | 0.14 |
| 　Cut | 0.011 | 0.1% | 0.20 | 0.18 | 1.49 |
| 　Debris | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　WeaponClash | 7.805 | 42.7% | 10.62 | 10.46 | 13.41 |
| 　ClashAfter | 0.007 | 0.0% | 0.02 | 0.02 | 0.03 |
| 　ClashPush | 0.080 | 0.4% | 0.23 | 0.24 | 0.74 |
| 　ContactSelf | 0.060 | 0.3% | 0.08 | 0.09 | 1.08 |
| 　ContactOther | 1.242 | 6.8% | 3.19 | 3.21 | 5.35 |
| 　ContactRepass | 0.015 | 0.1% | 0.07 | 0.07 | 1.59 |
| 　ContactClash | 6.957 | 38.1% | 9.62 | 9.45 | 12.63 |
| Disconnect | 0.009 | 0.1% | 0.13 | 0.10 | 2.21 |
| Kicks | 0.003 | 0.0% | 0.00 | 0.00 | 0.64 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.081 | 0.4% | 0.20 | 0.17 | 2.09 |
| After | 0.011 | 0.1% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.701 | 3.8% | 0.65 | 0.65 | 1.89 |
| 　PostDebris | 0.004 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostWounds | 0.694 | 3.8% | 0.65 | 0.65 | 1.89 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.294 | 1.6% | 1.22 | 1.05 | 9.34 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.258 | 6.9% | 7.08 | 5.83 | 67.19 |
| 　KernelPrepare | 4.220 | 23.1% | 5.61 | 5.58 | 8.27 |
| 　KernelPose | 0.010 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　KernelBlow | 3.194 | 17.5% | 5.95 | 5.90 | 7.58 |
| 　FinishReplay | 0.011 | 0.1% | 0.03 | 0.03 | 0.07 |
| 　KernelPrepareMiss | 3.683 | 20.1% | 3.99 | 4.02 | 7.13 |
| 　KernelBlowMiss | 1.075 | 5.9% | 0.89 | 0.91 | 1.64 |
| 　CacheFilled | 0.000 | 0.0% | 0.02 | 0.01 | 0.34 |
| 　CacheDistance | 0.003 | 0.0% | 0.13 | 0.10 | 1.10 |
| 　CacheBeam | 0.002 | 0.0% | 0.12 | 0.09 | 1.73 |
| 　BlowGive | 0.023 | 0.1% | 0.06 | 0.05 | 0.10 |
| 　BlowPatch | 0.258 | 1.4% | 0.62 | 0.61 | 0.96 |
| 　BlowStep | 0.071 | 0.4% | 0.16 | 0.16 | 0.30 |
| 　BlowFinish | 0.405 | 2.2% | 0.95 | 0.93 | 1.44 |
| （枠の外） | 0.008 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 1.2 / 1.2 | 0.3 / 0.4 | 0% | 0.060 / 0.09 | 1% |
| 相手の体（最初の掃き） | 628.7 / 616.8 | 20.1 / 32.5 | 41% | 1.242 / 3.21 | 25% |
| 掃き直し（2 回目以降） | 0.3 / 2.2 | 0.1 / 1.0 | 1% | 0.015 / 0.07 | 1% |
| 武器どうし | 2862.6 / 2754.0 | 41.4 / 45.0 | 57% | 6.957 / 9.45 | 74% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 31.8 | Weapons 14.9 |  |  |
| 1 | 5 | 0.08 | 27.8 | Weapons 16.0 | gen0 |  |
| 1 | 3 | 0.05 | 25.7 | Weapons 17.4 |  |  |
| 1 | 6 | 0.10 | 25.4 | Weapons 15.7 |  |  |
| 1 | 437 | 7.28 | 24.9 | Weapons 18.6 |  |  |
| 1 | 13 | 0.22 | 24.8 | Weapons 16.4 |  |  |
| 1 | 265 | 4.42 | 24.5 | Weapons 16.8 |  |  |
| 1 | 267 | 4.45 | 24.4 | Weapons 16.9 |  |  |
| 1 | 115 | 1.92 | 24.2 | Weapons 15.2 |  |  |
| 1 | 261 | 4.35 | 23.9 | Weapons 17.4 |  |  |
| 1 | 262 | 4.37 | 23.8 | Weapons 17.6 |  | 拳 1 |
| 1 | 574 | 9.57 | 23.7 | Weapons 17.8 |  | 拳 1 |
| 1 | 389 | 6.48 | 23.7 | Weapons 16.8 |  | 拳 1 ・ 削り 1 |
| 1 | 7 | 0.12 | 23.7 | Weapons 15.6 |  |  |
| 1 | 251 | 4.18 | 23.6 | Weapons 17.0 |  |  |
| 1 | 218 | 3.63 | 23.6 | Weapons 17.3 |  | 拳 1 ・ 削り 1 |
| 1 | 11 | 0.18 | 23.5 | Weapons 15.5 |  |  |
| 1 | 241 | 4.02 | 23.4 | Weapons 16.6 |  |  |
| 1 | 41 | 0.68 | 23.3 | Weapons 14.6 |  |  |
| 1 | 348 | 5.80 | 23.3 | Weapons 15.9 | gen0 |  |
| 1 | 575 | 9.58 | 23.2 | Weapons 16.3 |  |  |
| 1 | 211 | 3.52 | 23.2 | Weapons 16.8 |  | 拳 1 |
| 1 | 249 | 4.15 | 23.2 | Weapons 16.3 |  |  |
| 1 | 264 | 4.40 | 23.1 | Weapons 16.7 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 62 / 79、Candidates 37446 / 65085、ScanSamples 138 / 274、ChunksTested 3151 / 3430、BridgeCells 0 / 0、FilledRebuildCells 18 / 648、BeamRebuildCells 20 / 1190、DistanceRebuildCells 100 / 4265、ChunksCleared 184 / 77、NearSweepsSelf 0 / 0、NearSweepsOther 20 / 32、NearSweepsRepass 0 / 1、NearSweepsClash 41 / 45、CallsSelf 1 / 1、CallsOther 629 / 616、CallsRepass 0 / 2、CallsClash 2863 / 2750、SweepSamples 71 / 208、RunSamples 9 / 23

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **31.8**（破片 0、GC0 0）: RenderBridges 67.2・Weapons 14.9・Control 11.3・WeaponClash 10.7・ContactClash 9.9・RenderParts 9.3・SweepRun 9.3・RunCut 9.3・KernelPrepare 7.4・KernelPrepareMiss 7.0・DriveFighter 6.8・ApplyControl 6.5・Disconnect 2.2・FighterSplit 2.1・SweepSetup 2.0・KernelBlow 1.8・CacheBeam 1.7・ContactOther 1.7・FighterStanding 1.6・KernelBlowMiss 1.6・SetupFar 1.4・MayTouch 1.2・Bepu 1.1・BotRead 0.7・Perception 0.7・CacheDistance 0.6・FighterStamina 0.6・BotPerceive 0.4・CacheFilled 0.3
- 種 1 の 0.08 s: **27.8**（破片 0、GC0 1）: Weapons 16.0・WeaponClash 12.2・SweepRun 11.8・RunCut 11.7・ContactClash 11.5・Control 9.3・DriveFighter 8.6・ApplyControl 8.4・KernelBlow 6.7・RenderBridges 5.8・KernelPrepare 5.0・FighterStamina 4.3・FighterStanding 3.9・KernelPrepareMiss 2.6・Locomotion 2.5・BlowFinish 1.4・ContactOther 1.3・Bepu 1.3・MayTouch 1.1・PostStep 0.9・PostWounds 0.9・BlowPatch 0.9・SweepSetup 0.4・Snap 0.4・BotRead 0.4・RenderParts 0.3・SnapFind 0.3
- 種 1 の 0.05 s: **25.7**（破片 0、GC0 0）: Weapons 17.4・WeaponClash 13.4・SweepRun 13.0・RunCut 12.9・ContactClash 12.6・KernelBlow 7.1・RenderBridges 6.0・KernelPrepare 5.8・Control 5.8・DriveFighter 5.1・ApplyControl 4.9・FighterStanding 4.4・KernelPrepareMiss 3.4・Locomotion 2.9・ContactOther 1.5・BlowFinish 1.4・Bepu 1.3・MayTouch 1.1・PostStep 1.0・PostWounds 1.0・BlowPatch 0.9・SweepSetup 0.5・KernelBlowMiss 0.4・Snap 0.4・BotRead 0.4・SnapFind 0.3
- 種 1 の 0.10 s: **25.4**（破片 0、GC0 0）: Weapons 15.7・WeaponClash 12.0・SweepRun 11.5・RunCut 11.4・ContactClash 11.2・Control 7.8・DriveFighter 7.2・KernelBlow 6.7・RenderBridges 5.7・ApplyControl 4.9・KernelPrepare 4.7・FighterStanding 4.4・Locomotion 3.1・KernelPrepareMiss 2.3・BlowFinish 1.4・Bepu 1.3・ContactOther 1.3・MayTouch 1.1・RenderParts 0.9・BlowPatch 0.9・SweepSetup 0.4・Snap 0.4・BotRead 0.3・SnapFind 0.3
- 種 1 の 7.28 s: **24.9**（破片 0、GC0 0）: Weapons 18.6・SweepRun 13.3・RunCut 13.3・WeaponClash 10.3・ContactClash 8.7・KernelPrepare 8.3・KernelPrepareMiss 7.1・ContactOther 5.4・KernelBlow 4.9・Control 3.5・DriveFighter 2.8・ApplyControl 2.7・RenderBridges 2.2・FighterStanding 2.2・Bepu 1.7・KernelBlowMiss 1.5・MayTouch 1.2・PostStep 0.9・PostWounds 0.9・Locomotion 0.9・ClashPush 0.7・SweepSetup 0.6・BlowFinish 0.6・BlowPatch 0.4・SetupFar 0.3
- 種 1 の 0.22 s: **24.8**（破片 0、GC0 0）: Weapons 16.4・WeaponClash 12.0・SweepRun 11.6・RunCut 11.5・ContactClash 11.2・KernelBlow 7.6・Control 5.9・DriveFighter 5.3・ApplyControl 5.1・FighterStanding 4.6・RenderBridges 4.6・KernelPrepare 3.9・Locomotion 3.2・ContactOther 1.7・KernelPrepareMiss 1.5・BlowFinish 1.4・Bepu 1.3・MayTouch 1.1・BlowPatch 1.0・PostStep 0.8・PostWounds 0.8・Snap 0.6・SweepSetup 0.5・SnapFind 0.4・BotRead 0.4
- 種 1 の 4.42 s: **24.5**（破片 0、GC0 0）: Weapons 16.8・SweepRun 12.1・RunCut 12.0・WeaponClash 9.7・ContactClash 8.6・KernelBlow 6.2・KernelPrepare 5.7・Control 4.8・ContactOther 4.4・KernelPrepareMiss 4.4・DriveFighter 3.5・ApplyControl 3.3・FighterStanding 2.8・RenderBridges 2.3・Bepu 1.6・Locomotion 1.5・KernelBlowMiss 1.2・MayTouch 1.1・RenderParts 1.1・BotRead 1.0・PostStep 0.9・PostWounds 0.9・BlowFinish 0.8・BotPerceive 0.7・SweepSetup 0.6・BlowPatch 0.5・ClashPush 0.4
- 種 1 の 4.45 s: **24.4**（破片 0、GC0 0）: Weapons 16.9・SweepRun 12.2・RunCut 12.2・WeaponClash 9.7・ContactClash 8.6・KernelPrepare 6.4・KernelBlow 5.7・KernelPrepareMiss 5.2・Control 4.6・ContactOther 4.3・DriveFighter 3.6・ApplyControl 3.4・FighterStanding 2.9・RenderBridges 2.2・Bepu 1.7・Locomotion 1.5・KernelBlowMiss 1.2・MayTouch 1.2・PostStep 0.9・PostWounds 0.9・BlowFinish 0.8・BotRead 0.6・SweepSetup 0.6・BlowPatch 0.5・ClashPush 0.4・BotPerceive 0.4・FighterStamina 0.3
- 種 1 の 1.92 s: **24.2**（破片 0、GC0 0）: Weapons 15.2・SweepRun 10.9・RunCut 10.8・WeaponClash 9.6・ContactClash 8.8・Control 6.8・DriveFighter 6.1・KernelBlow 5.9・ApplyControl 5.9・FighterStanding 5.4・KernelPrepare 4.8・Locomotion 4.1・KernelPrepareMiss 3.2・ContactOther 2.8・RenderBridges 2.6・Bepu 1.6・MayTouch 1.1・BlowFinish 1.0・KernelBlowMiss 0.7・BlowPatch 0.6・SweepSetup 0.5・BotRead 0.4・PostStep 0.4・PostWounds 0.4
- 種 1 の 4.35 s: **23.9**（破片 0、GC0 0）: Weapons 17.4・SweepRun 12.3・RunCut 12.3・WeaponClash 10.0・ContactClash 8.9・KernelPrepare 6.4・KernelBlow 5.8・KernelPrepareMiss 4.8・ContactOther 4.4・Control 4.0・DriveFighter 3.3・ApplyControl 3.1・FighterStanding 2.6・RenderBridges 2.3・Bepu 1.6・Locomotion 1.3・MayTouch 1.2・KernelBlowMiss 1.1・RenderParts 1.1・BlowFinish 0.7・PostStep 0.7・PostWounds 0.7・SweepSetup 0.6・BlowPatch 0.6・ClashPush 0.4・BotRead 0.4・SetupFar 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **104.7**（ボクセル 81.7）
- 種 1 の 0.02 s（1 フレーム目）: **13.7**（ボクセル 9.1）
- 種 1 の 0.18 s（11 フレーム目）: **8.1**（ボクセル 8.0）
- 種 1 の 0.20 s（12 フレーム目）: **7.8**（ボクセル 7.6）
- 種 1 の 0.15 s（9 フレーム目）: **7.4**（ボクセル 7.3）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **13.7**、p99 4.4

## perf fist（2026-12-19 23:03、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.7 s。物理 152・判断 131。
チェックサム（計測あり）: 1ff1db980ba2b140 / 計測なし: 1ff1db980ba2b140（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 8.18 | 7.83 | 11.75 | 13.12 | 18.18 | 0.2% | 40 / 1 |
| 描画の詰め（CPU） | 2.06 | 1.96 | 2.91 | 3.76 | 119.08 | | |
| 　うちボクセル（FillVoxels） | 1.85 | 1.77 | 2.73 | 3.49 | 64.87 | | |
| 飛んでいる破片の数（描画の粒） | 13 | 0 | 86 | 102 | 102 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 2.162 | 26.4% | 2.72 | 2.60 | 11.45 |
| 　Perception | 0.177 | 2.2% | 0.25 | 0.23 | 3.53 |
| 　BotRead | 1.306 | 16.0% | 1.33 | 1.33 | 2.34 |
| 　BotPerceive | 0.078 | 1.0% | 0.10 | 0.10 | 0.71 |
| 　BotRead2 | 0.012 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　BotExecute | 0.382 | 4.7% | 0.38 | 0.38 | 0.46 |
| 　DriveFighter | 0.658 | 8.0% | 1.13 | 1.01 | 9.10 |
| 　ApplyControl | 0.625 | 7.6% | 1.09 | 0.98 | 9.06 |
| 　FighterStamina | 0.094 | 1.1% | 0.10 | 0.10 | 0.21 |
| 　FighterStanding | 0.427 | 5.2% | 0.43 | 0.43 | 1.46 |
| 　ControlTail | 0.017 | 0.2% | 0.02 | 0.02 | 0.06 |
| PreBepu | 0.046 | 0.6% | 0.05 | 0.05 | 0.10 |
| 　Remember | 0.027 | 0.3% | 0.03 | 0.03 | 0.05 |
| Bepu | 0.960 | 11.7% | 1.10 | 1.10 | 1.64 |
| CanvasImpacts | 0.031 | 0.4% | 0.03 | 0.03 | 0.10 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.04 |
| Weapons | 4.103 | 50.2% | 9.80 | 9.43 | 14.34 |
| 　MayTouch | 0.284 | 3.5% | 0.24 | 0.26 | 0.40 |
| 　SweepSetup | 0.473 | 5.8% | 0.65 | 0.68 | 2.87 |
| 　SetupRelative | 0.098 | 1.2% | 0.08 | 0.09 | 0.19 |
| 　SetupFar | 0.228 | 2.8% | 0.25 | 0.27 | 0.46 |
| 　SweepRun | 2.010 | 24.6% | 7.44 | 6.96 | 12.40 |
| 　RunCut | 1.988 | 24.3% | 7.39 | 6.92 | 12.33 |
| 　RunSeparate | 0.004 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　RunMass | 0.001 | 0.0% | 0.02 | 0.01 | 0.16 |
| 　Snap | 0.044 | 0.5% | 0.12 | 0.10 | 1.40 |
| 　SnapStiffness | 0.009 | 0.1% | 0.06 | 0.05 | 1.03 |
| 　SnapFind | 0.031 | 0.4% | 0.06 | 0.05 | 0.13 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| 　Bend | 0.004 | 0.0% | 0.01 | 0.01 | 0.30 |
| 　Cut | 0.027 | 0.3% | 0.12 | 0.13 | 0.51 |
| 　Debris | 0.001 | 0.0% | 0.01 | 0.01 | 0.06 |
| 　WeaponClash | 2.353 | 28.8% | 6.94 | 6.10 | 12.55 |
| 　ClashAfter | 0.007 | 0.1% | 0.03 | 0.02 | 0.23 |
| 　ClashPush | 0.177 | 2.2% | 0.21 | 0.24 | 0.80 |
| 　ContactOther | 0.849 | 10.4% | 1.90 | 2.34 | 4.83 |
| 　ContactClash | 1.838 | 22.5% | 6.45 | 5.56 | 12.16 |
| Disconnect | 0.008 | 0.1% | 0.08 | 0.06 | 1.04 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.80 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.032 | 0.4% | 0.12 | 0.10 | 1.50 |
| After | 0.010 | 0.1% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.811 | 9.9% | 0.74 | 0.85 | 2.13 |
| 　PostDebris | 0.015 | 0.2% | 0.05 | 0.04 | 0.16 |
| 　PostWounds | 0.793 | 9.7% | 0.70 | 0.81 | 2.13 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.367 | 4.5% | 0.95 | 0.80 | 8.71 |
| 　RenderBridges | 1.461 | 17.9% | 4.52 | 3.80 | 52.18 |
| 　KernelPrepare | 1.369 | 16.7% | 4.83 | 4.50 | 6.86 |
| 　KernelPose | 0.008 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelBlow | 0.581 | 7.1% | 2.51 | 2.36 | 5.42 |
| 　FinishReplay | 0.007 | 0.1% | 0.02 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 1.206 | 14.7% | 3.11 | 3.10 | 6.48 |
| 　KernelBlowMiss | 0.154 | 1.9% | 0.33 | 0.32 | 0.68 |
| 　CacheFilled | 0.001 | 0.0% | 0.02 | 0.01 | 0.14 |
| 　CacheDistance | 0.003 | 0.0% | 0.05 | 0.04 | 0.95 |
| 　CacheBeam | 0.003 | 0.0% | 0.05 | 0.03 | 1.01 |
| 　BlowOverlap | 0.001 | 0.0% | 0.06 | 0.04 | 0.31 |
| 　BlowGive | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BlowPatch | 0.056 | 0.7% | 0.77 | 0.61 | 2.88 |
| 　BlowStep | 0.013 | 0.2% | 0.04 | 0.03 | 0.08 |
| 　BlowFinish | 0.050 | 0.6% | 0.12 | 0.13 | 0.31 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 131.4 / 118.3 | 7.8 / 20.5 | 27% | 0.849 / 2.34 | 30% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 1259.0 / 1016.8 | 49.6 / 54.7 | 73% | 1.838 / 5.56 | 70% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 113 | 1.88 | 18.2 | Weapons 14.3 |  | 削り 4 ・ セル 10 |
| 1 | 114 | 1.90 | 17.3 | Weapons 13.7 |  |  |
| 1 | 115 | 1.92 | 16.9 | Weapons 12.9 |  |  |
| 1 | 0 | 0.00 | 16.4 | Control 11.5 | gen0 |  |
| 1 | 112 | 1.87 | 15.5 | Weapons 11.6 |  | 削り 4 ・ セル 4 |
| 1 | 119 | 1.98 | 15.1 | Weapons 10.6 |  |  |
| 1 | 118 | 1.97 | 14.8 | Weapons 11.0 |  | 拳 1 |
| 1 | 111 | 1.85 | 14.4 | Weapons 10.6 |  | 削り 2 ・ セル 8 |
| 1 | 1513 | 25.22 | 14.1 | Weapons 9.0 |  |  |
| 1 | 96 | 1.60 | 13.9 | Weapons 10.2 |  | 削り 6 ・ セル 16 |
| 1 | 117 | 1.95 | 13.8 | Weapons 9.9 |  |  |
| 1 | 1514 | 25.23 | 13.7 | Weapons 9.4 | gen0 |  |
| 1 | 1113 | 18.55 | 13.6 | Weapons 8.6 |  |  |
| 1 | 1021 | 17.02 | 13.5 | Weapons 8.8 |  |  |
| 1 | 997 | 16.62 | 13.4 | Weapons 8.4 |  | 拳 1 ・ 削り 1 |
| 1 | 116 | 1.93 | 13.3 | Weapons 9.6 |  |  |
| 1 | 141 | 2.35 | 13.1 | Weapons 8.8 |  |  |
| 1 | 1765 | 29.42 | 13.1 | Weapons 7.5 | gen2 |  |
| 1 | 1333 | 22.22 | 13.1 | Weapons 7.9 |  |  |
| 1 | 1013 | 16.88 | 13.0 | Weapons 8.6 | gen0 |  |
| 1 | 120 | 2.00 | 13.0 | Weapons 9.3 |  |  |
| 1 | 1009 | 16.82 | 13.0 | Weapons 8.3 |  |  |
| 1 | 1701 | 28.35 | 12.9 | Weapons 7.7 |  |  |
| 1 | 1037 | 17.28 | 12.9 | Weapons 8.1 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 57 / 71、Candidates 14580 / 55027、ScanSamples 139 / 207、ChunksTested 258 / 451、BridgeCells 0 / 0、FilledRebuildCells 51 / 888、BeamRebuildCells 29 / 435、DistanceRebuildCells 110 / 2083、ChunksCleared 23 / 57、NearSweepsSelf 0 / 0、NearSweepsOther 8 / 18、NearSweepsRepass 0 / 0、NearSweepsClash 50 / 53、CallsSelf 0 / 0、CallsOther 131 / 111、CallsRepass 0 / 0、CallsClash 1259 / 908、SweepSamples 86 / 157、RunSamples 6 / 16

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.88 s: **18.2**（破片 0、GC0 0）: Weapons 14.3・WeaponClash 12.6・SweepRun 12.4・RunCut 12.3・ContactClash 12.2・KernelPrepare 6.9・KernelBlow 5.4・KernelPrepareMiss 3.5・BlowPatch 2.9・Control 2.1・RenderBridges 1.7・BotRead 1.3・Bepu 1.1・ContactOther 1.0・DriveFighter 0.6・ApplyControl 0.6・SweepSetup 0.5・PostStep 0.5・FighterStanding 0.4・BotExecute 0.4・PostWounds 0.4・BlowOverlap 0.3
- 種 1 の 1.90 s: **17.3**（破片 0、GC0 0）: Weapons 13.7・SweepRun 12.0・RunCut 11.9・WeaponClash 11.5・ContactClash 11.3・KernelPrepare 6.7・KernelBlow 5.1・KernelPrepareMiss 3.5・Control 2.2・RenderBridges 2.0・BlowPatch 1.9・ContactOther 1.4・BotRead 1.3・Bepu 1.1・DriveFighter 0.7・ApplyControl 0.6・FighterStanding 0.4・SweepSetup 0.4・BotExecute 0.4
- 種 1 の 1.92 s: **16.9**（破片 0、GC0 0）: Weapons 12.9・SweepRun 11.2・RunCut 11.1・WeaponClash 10.2・ContactClash 10.0・KernelPrepare 6.4・KernelBlow 4.7・KernelPrepareMiss 3.1・Control 2.1・RenderBridges 1.9・ContactOther 1.8・BotRead 1.2・Bepu 1.1・BlowPatch 1.0・PostStep 0.7・DriveFighter 0.6・ApplyControl 0.6・PostWounds 0.6・KernelBlowMiss 0.4・FighterStanding 0.4・SweepSetup 0.4・BotExecute 0.4・BlowFinish 0.3
- 種 1 の 0.00 s: **16.4**（破片 0、GC0 2）: RenderBridges 52.2・Control 11.5・DriveFighter 9.1・ApplyControl 9.1・RenderParts 8.7・BotRead 1.7・FighterSplit 1.5・Weapons 1.5・Disconnect 1.0・Bepu 0.8・WeaponClash 0.8・Perception 0.7・ContactClash 0.6・FighterStanding 0.5・SweepRun 0.4・RunCut 0.4・BotPerceive 0.4・BotExecute 0.4・KernelPrepare 0.4・KernelPrepareMiss 0.4
- 種 1 の 1.87 s: **15.5**（破片 0、GC0 0）: Weapons 11.6・WeaponClash 9.7・SweepRun 9.4・RunCut 9.4・ContactClash 9.3・KernelPrepare 6.7・KernelPrepareMiss 3.9・KernelBlow 2.6・Control 2.3・RenderBridges 1.9・BotRead 1.4・ContactOther 1.2・Bepu 1.1・BlowPatch 0.9・SweepSetup 0.8・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotExecute 0.4・CacheDistance 0.4・PostStep 0.3
- 種 1 の 1.98 s: **15.1**（破片 0、GC0 0）: Weapons 10.6・SweepRun 9.0・RunCut 9.0・WeaponClash 8.2・ContactClash 7.9・KernelPrepare 6.9・KernelPrepareMiss 5.6・Control 2.1・KernelBlow 2.0・RenderBridges 1.8・ContactOther 1.7・BotRead 1.2・Bepu 1.2・BlowPatch 1.1・PostStep 1.1・RenderParts 1.1・PostWounds 1.0・DriveFighter 0.7・ApplyControl 0.6・KernelBlowMiss 0.5・FighterStanding 0.4・SweepSetup 0.4・BotExecute 0.4
- 種 1 の 1.97 s: **14.8**（破片 0、GC0 0）: Weapons 11.0・SweepRun 9.2・RunCut 9.2・WeaponClash 8.5・ContactClash 8.3・KernelPrepare 6.8・KernelPrepareMiss 4.5・KernelBlow 2.3・Control 2.1・RenderBridges 1.9・ContactOther 1.5・RenderParts 1.3・BotRead 1.2・Bepu 1.1・BlowPatch 1.1・DriveFighter 0.7・ApplyControl 0.6・PostStep 0.4・KernelBlowMiss 0.4・SweepSetup 0.4・FighterStanding 0.4・BotExecute 0.4・PostWounds 0.4
- 種 1 の 1.85 s: **14.4**（破片 0、GC0 0）: Weapons 10.6・WeaponClash 9.7・ContactClash 9.3・SweepRun 9.0・RunCut 8.9・KernelPrepare 6.1・KernelPrepareMiss 3.3・KernelBlow 2.8・Control 2.2・RenderBridges 1.8・BotRead 1.4・BlowPatch 1.2・Bepu 1.0・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotExecute 0.4・PostStep 0.4・PostWounds 0.3・SweepSetup 0.3
- 種 1 の 25.22 s: **14.1**（破片 0、GC0 0）: Weapons 9.0・SweepRun 5.8・RunCut 5.7・ContactOther 3.7・WeaponClash 3.7・KernelPrepare 3.1・ContactClash 3.0・KernelPrepareMiss 2.7・KernelBlow 2.5・Control 2.3・RenderBridges 1.7・PostStep 1.6・PostWounds 1.6・BotRead 1.4・Bepu 1.2・RenderParts 1.0・SweepSetup 0.7・DriveFighter 0.7・ApplyControl 0.7・KernelBlowMiss 0.5・Cut 0.5・FighterStanding 0.5・BotExecute 0.4・MayTouch 0.3・SetupFar 0.3
- 種 1 の 1.60 s: **13.9**（破片 0、GC0 0）: Weapons 10.2・WeaponClash 9.1・ContactClash 8.6・SweepRun 7.6・RunCut 7.4・KernelPrepare 4.8・KernelBlow 2.6・Control 2.2・KernelPrepareMiss 1.7・RenderBridges 1.7・BlowPatch 1.5・BotRead 1.3・Snap 0.8・Bepu 0.8・SnapStiffness 0.6・DriveFighter 0.6・CacheBeam 0.6・ApplyControl 0.6・RenderParts 0.5・SweepSetup 0.5・ContactOther 0.4・FighterStanding 0.4・BotExecute 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **119.1**（ボクセル 64.9）
- 種 1 の 0.02 s（1 フレーム目）: **12.1**（ボクセル 7.0）
- 種 1 の 0.03 s（2 フレーム目）: **5.4**（ボクセル 5.1）
- 種 1 の 0.18 s（11 フレーム目）: **5.2**（ボクセル 4.9）
- 種 1 の 0.25 s（15 フレーム目）: **4.7**（ボクセル 4.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **12.1**、p99 3.6

## perf fist（2026-12-19 23:04、DESKTOP-2403GU4）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 11.9 s。物理 152・判断 131。
チェックサム（計測あり）: bf4c8cfee1106515 / 計測なし: bf4c8cfee1106515（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.48 | 4.00 | 7.82 | 9.81 | 11.96 | 0.0% | 21 / 0 |
| 描画の詰め（CPU） | 1.99 | 1.92 | 2.84 | 3.42 | 82.54 | | |
| 　うちボクセル（FillVoxels） | 1.93 | 1.88 | 2.80 | 3.33 | 62.26 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.263 | 28.2% | 2.24 | 2.04 | 7.79 |
| 　Perception | 0.184 | 4.1% | 0.36 | 0.33 | 1.20 |
| 　BotRead | 0.434 | 9.7% | 0.90 | 0.81 | 4.92 |
| 　BotPerceive | 0.080 | 1.8% | 0.28 | 0.25 | 1.01 |
| 　BotRead2 | 0.011 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.007 | 0.2% | 0.01 | 0.01 | 0.03 |
| 　BotExecute | 0.092 | 2.1% | 0.10 | 0.09 | 0.19 |
| 　DriveFighter | 0.625 | 14.0% | 0.96 | 0.88 | 6.52 |
| 　ApplyControl | 0.605 | 13.5% | 0.94 | 0.86 | 6.48 |
| 　FighterStamina | 0.089 | 2.0% | 0.10 | 0.10 | 0.19 |
| 　FighterStanding | 0.416 | 9.3% | 0.42 | 0.42 | 2.96 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 0.03 |
| PreBepu | 0.039 | 0.9% | 0.04 | 0.04 | 0.09 |
| 　Remember | 0.019 | 0.4% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.803 | 17.9% | 0.99 | 1.01 | 1.31 |
| CanvasImpacts | 0.015 | 0.3% | 0.02 | 0.02 | 0.88 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.03 |
| Weapons | 1.879 | 41.9% | 6.66 | 6.68 | 8.88 |
| 　MayTouch | 0.028 | 0.6% | 0.04 | 0.04 | 0.08 |
| 　SweepSetup | 0.098 | 2.2% | 0.29 | 0.29 | 1.19 |
| 　SetupRelative | 0.017 | 0.4% | 0.04 | 0.04 | 0.08 |
| 　SetupFar | 0.051 | 1.1% | 0.16 | 0.16 | 0.22 |
| 　SweepRun | 1.104 | 24.6% | 5.07 | 5.04 | 7.37 |
| 　RunCut | 1.099 | 24.5% | 5.04 | 5.01 | 7.34 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.01 | 0.28 |
| 　Bend | 0.005 | 0.1% | 0.04 | 0.03 | 0.28 |
| 　Cut | 0.044 | 1.0% | 0.27 | 0.30 | 0.70 |
| 　WeaponClash | 0.345 | 7.7% | 1.05 | 1.12 | 2.08 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.166 | 3.7% | 0.46 | 0.49 | 0.79 |
| 　ContactOther | 1.054 | 23.5% | 4.85 | 4.78 | 7.58 |
| 　ContactClash | 0.170 | 3.8% | 0.58 | 0.62 | 1.68 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.032 | 0.7% | 0.12 | 0.10 | 1.51 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.419 | 9.3% | 0.53 | 0.49 | 1.30 |
| 　PostWounds | 0.416 | 9.3% | 0.52 | 0.49 | 1.30 |
| 　PostSwings | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RenderParts | 0.396 | 8.8% | 1.13 | 1.04 | 8.51 |
| 　RenderBridges | 1.527 | 34.1% | 4.38 | 3.68 | 49.86 |
| 　KernelPrepare | 0.706 | 15.8% | 2.16 | 2.19 | 3.35 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　KernelBlow | 0.382 | 8.5% | 2.84 | 2.79 | 4.59 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.619 | 13.8% | 1.55 | 1.59 | 3.22 |
| 　KernelBlowMiss | 0.094 | 2.1% | 0.30 | 0.29 | 0.86 |
| 　CacheDistance | 0.003 | 0.1% | 0.02 | 0.01 | 1.05 |
| 　CacheBeam | 0.001 | 0.0% | 0.01 | 0.01 | 0.27 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.023 | 0.5% | 0.16 | 0.15 | 0.33 |
| 　BlowStep | 0.003 | 0.1% | 0.02 | 0.02 | 0.04 |
| 　BlowFinish | 0.023 | 0.5% | 0.24 | 0.23 | 0.56 |
| （枠の外） | 0.016 | 0.4% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.3 / 26.4 | 9.7 / 32.5 | 86% | 1.054 / 4.78 | 89% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.3 / 17.8 | 1.5 / 5.4 | 14% | 0.170 / 0.62 | 11% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 536 | 8.93 | 12.0 | Weapons 8.9 |  |  |
| 1 | 537 | 8.95 | 11.5 | Weapons 7.6 |  |  |
| 1 | 217 | 3.62 | 11.3 | Weapons 7.3 |  | 削り 1 |
| 1 | 1535 | 25.58 | 11.0 | Weapons 7.6 |  | 拳 1 |
| 1 | 221 | 3.68 | 11.0 | Weapons 7.9 |  |  |
| 1 | 738 | 12.30 | 10.8 | Weapons 7.4 |  |  |
| 1 | 1536 | 25.60 | 10.8 | Weapons 7.2 |  |  |
| 1 | 1534 | 25.57 | 10.7 | Weapons 7.4 |  |  |
| 1 | 277 | 4.62 | 10.5 | Weapons 7.1 |  |  |
| 1 | 1061 | 17.68 | 10.4 | Weapons 7.0 |  | 拳 1 |
| 1 | 737 | 12.28 | 10.4 | Weapons 7.0 |  |  |
| 1 | 0 | 0.00 | 10.4 | Control 7.8 | gen0 |  |
| 1 | 278 | 4.63 | 10.3 | Weapons 7.5 |  |  |
| 1 | 279 | 4.65 | 10.3 | Weapons 6.9 |  |  |
| 1 | 1533 | 25.55 | 10.2 | Weapons 6.9 |  |  |
| 1 | 275 | 4.58 | 10.0 | Weapons 6.8 |  |  |
| 1 | 88 | 1.47 | 9.9 | Control 5.9 | gen0 |  |
| 1 | 1093 | 18.22 | 9.8 | Weapons 6.0 |  | 拳 1 |
| 1 | 274 | 4.57 | 9.8 | Weapons 7.1 |  |  |
| 1 | 215 | 3.58 | 9.8 | Weapons 6.2 |  |  |
| 1 | 1532 | 25.53 | 9.8 | Weapons 6.8 |  |  |
| 1 | 1090 | 18.17 | 9.7 | Weapons 7.1 |  | 拳 1 |
| 1 | 1091 | 18.18 | 9.7 | Weapons 6.2 |  |  |
| 1 | 276 | 4.60 | 9.7 | Weapons 7.0 |  | 拳 1 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 11 / 38、Candidates 10417 / 35360、ScanSamples 51 / 203、ChunksTested 97 / 427、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 11 / 108、DistanceRebuildCells 109 / 555、ChunksCleared 23 / 95、NearSweepsSelf 0 / 0、NearSweepsOther 10 / 32、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 5、CallsSelf 0 / 0、CallsOther 17 / 27、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 44 / 242、RunSamples 1 / 10

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.93 s: **12.0**（破片 0、GC0 0）: Weapons 8.9・ContactOther 7.6・SweepRun 7.4・RunCut 7.3・KernelBlow 4.6・KernelPrepare 2.7・KernelPrepareMiss 2.0・RenderBridges 1.8・Control 1.7・Bepu 1.0・BotRead 0.8・DriveFighter 0.6・ApplyControl 0.6・WeaponClash 0.6・BlowFinish 0.5・BotPerceive 0.4・FighterStanding 0.4・ClashPush 0.4・BlowPatch 0.3・KernelBlowMiss 0.3
- 種 1 の 8.95 s: **11.5**（破片 0、GC0 0）: Weapons 7.6・ContactOther 6.3・SweepRun 6.0・RunCut 6.0・KernelBlow 3.5・KernelPrepare 2.4・Control 2.1・RenderBridges 1.9・KernelPrepareMiss 1.5・BotRead 1.1・Bepu 1.0・BotPerceive 0.8・PostStep 0.7・PostWounds 0.7・DriveFighter 0.6・ApplyControl 0.6・WeaponClash 0.4・Cut 0.4・BlowFinish 0.4・FighterStanding 0.4・ClashPush 0.3・KernelBlowMiss 0.3
- 種 1 の 3.62 s: **11.3**（破片 0、GC0 0）: Weapons 7.3・ContactOther 5.5・SweepRun 5.0・RunCut 4.8・KernelPrepare 2.6・KernelBlow 2.2・RenderBridges 2.2・KernelPrepareMiss 1.7・Control 1.6・RenderParts 1.2・WeaponClash 1.1・Bepu 1.1・PostStep 1.0・PostWounds 1.0・ClashPush 0.7・BotRead 0.7・DriveFighter 0.7・SweepSetup 0.6・ApplyControl 0.6・FighterStanding 0.4・ContactClash 0.4・KernelBlowMiss 0.3・BotPerceive 0.3
- 種 1 の 25.58 s: **11.0**（破片 0、GC0 0）: Weapons 7.6・ContactOther 6.3・SweepRun 5.9・RunCut 5.9・KernelBlow 3.7・KernelPrepare 2.1・Control 2.0・RenderBridges 1.8・KernelPrepareMiss 1.5・RenderParts 1.3・Bepu 1.1・Perception 1.0・KernelBlowMiss 0.7・Cut 0.7・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotRead 0.4
- 種 1 の 3.68 s: **11.0**（破片 0、GC0 0）: Weapons 7.9・SweepRun 6.1・RunCut 6.1・ContactOther 5.6・KernelPrepare 3.3・KernelPrepareMiss 2.9・KernelBlow 2.7・WeaponClash 1.7・RenderBridges 1.6・Control 1.3・ContactClash 1.0・Bepu 0.9・PostStep 0.8・PostWounds 0.8・ClashPush 0.7・RenderParts 0.6・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.5・BotRead 0.5・FighterStanding 0.4・SweepSetup 0.3
- 種 1 の 12.30 s: **10.8**（破片 0、GC0 0）: Weapons 7.4・SweepRun 5.8・RunCut 5.8・ContactOther 4.7・KernelBlow 3.6・KernelPrepare 2.2・Control 2.0・WeaponClash 1.7・KernelPrepareMiss 1.6・RenderBridges 1.5・ContactClash 1.4・BotRead 1.1・Bepu 0.9・DriveFighter 0.6・ApplyControl 0.6・BotPerceive 0.5・Cut 0.4・FighterStanding 0.4・PostStep 0.4・PostWounds 0.4・ClashPush 0.4・BlowFinish 0.3
- 種 1 の 25.60 s: **10.8**（破片 0、GC0 0）: Weapons 7.2・ContactOther 6.2・SweepRun 5.8・RunCut 5.8・KernelBlow 3.8・Control 2.1・KernelPrepare 2.0・RenderBridges 1.9・KernelPrepareMiss 1.3・RenderParts 1.1・Bepu 1.1・BotRead 1.0・KernelBlowMiss 0.7・DriveFighter 0.6・BotPerceive 0.6・ApplyControl 0.6・Perception 0.5・FighterStanding 0.4・Cut 0.3
- 種 1 の 25.57 s: **10.7**（破片 0、GC0 0）: Weapons 7.4・ContactOther 6.1・SweepRun 5.8・RunCut 5.7・KernelBlow 3.6・KernelPrepare 2.1・RenderBridges 2.0・Control 1.8・KernelPrepareMiss 1.5・Bepu 1.0・RenderParts 0.8・Perception 0.8・Cut 0.6・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・BotRead 0.4・PostStep 0.3・PostWounds 0.3・KernelBlowMiss 0.3
- 種 1 の 4.62 s: **10.5**（破片 0、GC0 0）: Weapons 7.1・SweepRun 5.4・RunCut 5.4・ContactOther 5.0・KernelBlow 3.0・KernelPrepare 2.4・KernelPrepareMiss 1.6・WeaponClash 1.6・Control 1.3・RenderBridges 1.2・Bepu 1.1・PostStep 0.9・PostWounds 0.9・ContactClash 0.8・ClashPush 0.8・DriveFighter 0.6・RenderParts 0.6・ApplyControl 0.6・BotRead 0.5・FighterStanding 0.4・SweepSetup 0.3
- 種 1 の 17.68 s: **10.4**（破片 0、GC0 0）: Weapons 7.0・SweepRun 5.5・RunCut 5.5・ContactOther 4.5・KernelPrepare 3.1・KernelPrepareMiss 2.8・KernelBlow 2.3・RenderBridges 1.9・WeaponClash 1.7・ContactClash 1.3・RenderParts 1.2・Control 1.2・Bepu 1.1・PostStep 1.1・PostWounds 1.0・DriveFighter 0.6・ApplyControl 0.6・FighterStanding 0.4・ClashPush 0.4・KernelBlowMiss 0.4・BotRead 0.3・SweepSetup 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **82.5**（ボクセル 62.3）
- 種 1 の 0.02 s（1 フレーム目）: **11.2**（ボクセル 7.0）
- 種 1 の 0.03 s（2 フレーム目）: **5.0**（ボクセル 4.9）
- 種 1 の 0.18 s（11 フレーム目）: **4.9**（ボクセル 4.8）
- 種 1 の 0.10 s（6 フレーム目）: **4.6**（ボクセル 4.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **11.2**、p99 3.4

