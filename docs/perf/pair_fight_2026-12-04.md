## perf fist（2026-12-04 04:28、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.1 s。物理 112・判断 78。
チェックサム（計測あり）: b0e0430e2c62c42c / 計測なし: b0e0430e2c62c42c（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.60 | 3.04 | 7.11 | 8.93 | 12.66 | 0.0% | 14 / 1 |
| 描画の詰め（CPU） | 1.80 | 1.72 | 2.61 | 3.35 | 85.02 | | |
| 　うちボクセル（FillVoxels） | 1.77 | 1.70 | 2.58 | 3.30 | 62.22 | | |
| 飛んでいる破片の数（描画の粒） | 20 | 14 | 63 | 64 | 71 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.732 | 20.3% | 0.91 | 0.91 | 1.78 |
| 　Perception | 0.126 | 3.5% | 0.19 | 0.19 | 0.87 |
| 　BotRead | 0.108 | 3.0% | 0.20 | 0.20 | 0.82 |
| 　BotPerceive | 0.044 | 1.2% | 0.13 | 0.13 | 0.72 |
| 　BotRead2 | 0.011 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.011 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.478 | 13.3% | 0.49 | 0.49 | 1.54 |
| 　ApplyControl | 0.468 | 13.0% | 0.48 | 0.48 | 1.52 |
| 　FighterStamina | 0.074 | 2.1% | 0.08 | 0.08 | 1.12 |
| 　FighterStanding | 0.344 | 9.5% | 0.35 | 0.35 | 0.43 |
| 　ControlTail | 0.016 | 0.5% | 0.02 | 0.02 | 0.09 |
| PreBepu | 0.034 | 0.9% | 0.03 | 0.03 | 0.11 |
| 　Remember | 0.019 | 0.5% | 0.02 | 0.02 | 0.08 |
| Bepu | 0.871 | 24.2% | 1.05 | 1.05 | 1.60 |
| CanvasImpacts | 0.012 | 0.3% | 0.01 | 0.01 | 0.06 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.05 |
| Weapons | 1.909 | 53.0% | 7.83 | 7.83 | 10.60 |
| 　MayTouch | 0.026 | 0.7% | 0.04 | 0.04 | 0.05 |
| 　SweepSetup | 0.106 | 2.9% | 0.60 | 0.60 | 5.41 |
| 　SetupRelative | 0.017 | 0.5% | 0.05 | 0.05 | 0.10 |
| 　SetupFar | 0.054 | 1.5% | 0.22 | 0.22 | 0.28 |
| 　SweepRun | 1.161 | 32.2% | 5.88 | 5.88 | 7.84 |
| 　RunCut | 1.155 | 32.1% | 5.86 | 5.86 | 7.82 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.01 | 0.24 |
| 　Bend | 0.005 | 0.1% | 0.04 | 0.04 | 0.20 |
| 　Cut | 0.040 | 1.1% | 0.29 | 0.29 | 0.94 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　WeaponClash | 0.409 | 11.4% | 1.29 | 1.29 | 3.36 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.179 | 5.0% | 0.49 | 0.49 | 0.76 |
| 　ContactOther | 1.068 | 29.6% | 5.79 | 5.79 | 8.06 |
| 　ContactClash | 0.221 | 6.1% | 0.79 | 0.79 | 2.63 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.017 | 0.5% | 0.03 | 0.03 | 1.62 |
| After | 0.008 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.008 | 0.2% | 0.02 | 0.02 | 0.03 |
| 　PostDebris | 0.006 | 0.2% | 0.02 | 0.02 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.352 | 9.8% | 0.66 | 0.66 | 8.15 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.404 | 39.0% | 1.52 | 1.52 | 50.38 |
| 　KernelPrepare | 0.759 | 21.1% | 3.46 | 3.46 | 5.23 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　KernelBlow | 0.385 | 10.7% | 2.35 | 2.35 | 5.13 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.671 | 18.6% | 2.92 | 2.92 | 4.62 |
| 　KernelBlowMiss | 0.094 | 2.6% | 0.42 | 0.42 | 1.52 |
| 　CacheFilled | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　CacheDistance | 0.004 | 0.1% | 0.22 | 0.22 | 5.11 |
| 　CacheBeam | 0.001 | 0.0% | 0.01 | 0.01 | 0.18 |
| 　BlowOverlap | 0.002 | 0.1% | 0.05 | 0.05 | 0.66 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.028 | 0.8% | 0.22 | 0.22 | 1.34 |
| 　BlowStep | 0.004 | 0.1% | 0.03 | 0.03 | 0.23 |
| 　BlowFinish | 0.024 | 0.7% | 0.15 | 0.15 | 0.31 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.3 / 25.5 | 10.2 / 48.4 | 87% | 1.068 / 5.79 | 88% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.4 / 17.1 | 1.9 / 7.3 | 13% | 0.221 / 0.79 | 12% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 109 | 1.82 | 12.7 | Weapons 10.6 | gen0 |  |
| 1 | 1053 | 17.55 | 11.5 | Weapons 8.8 |  | 拳 1 ・ 削り 2 ・ セル 5 ・ 落ちた破片 1 |
| 1 | 1096 | 18.27 | 11.5 | Weapons 9.5 |  | 落ちた破片 1 |
| 1 | 1094 | 18.23 | 11.4 | Weapons 9.2 |  |  |
| 1 | 1095 | 18.25 | 11.0 | Weapons 9.0 |  |  |
| 1 | 1092 | 18.20 | 10.4 | Weapons 8.4 |  | 落ちた破片 2 |
| 1 | 1097 | 18.28 | 10.4 | Weapons 8.4 |  |  |
| 1 | 155 | 2.58 | 10.2 | Weapons 7.6 |  | 拳 1 |
| 1 | 1735 | 28.92 | 9.9 | Weapons 8.0 | gen0 | 落ちた破片 2 |
| 1 | 1492 | 24.87 | 9.7 | Weapons 7.4 |  | 拳 2 ・ 削り 3 ・ セル 7 |
| 1 | 1524 | 25.40 | 9.6 | Weapons 7.1 |  | 拳 1 |
| 1 | 1098 | 18.30 | 9.6 | Weapons 7.7 |  | 落ちた破片 2 |
| 1 | 1093 | 18.22 | 9.5 | Weapons 7.6 |  |  |
| 1 | 1101 | 18.35 | 9.4 | Weapons 7.5 |  | 落ちた破片 1 |
| 1 | 1054 | 17.57 | 9.3 | Weapons 6.5 |  | 削り 1 ・ セル 3 ・ 落ちた破片 1 |
| 1 | 1102 | 18.37 | 9.3 | Weapons 7.5 |  | 落ちた破片 2 |
| 1 | 1103 | 18.38 | 9.3 | Weapons 7.5 |  | 落ちた破片 2 |
| 1 | 110 | 1.83 | 9.2 | Weapons 7.0 |  |  |
| 1 | 1109 | 18.48 | 9.1 | Weapons 7.4 |  | 落ちた破片 4 |
| 1 | 1100 | 18.33 | 9.0 | Weapons 7.2 |  | 落ちた破片 1 |
| 1 | 1091 | 18.18 | 9.0 | Weapons 7.0 |  |  |
| 1 | 154 | 2.57 | 8.9 | Weapons 6.8 |  |  |
| 1 | 1099 | 18.32 | 8.9 | Weapons 7.1 |  | 落ちた破片 1 |
| 1 | 1107 | 18.45 | 8.9 | Weapons 7.3 |  | 落ちた破片 4 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 56、Candidates 11134 / 50748、ScanSamples 57 / 253、ChunksTested 99 / 468、BridgeCells 0 / 0、FilledRebuildCells 5 / 0、BeamRebuildCells 7 / 179、DistanceRebuildCells 79 / 1340、ChunksCleared 23 / 106、NearSweepsSelf 0 / 0、NearSweepsOther 10 / 48、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 7、CallsSelf 0 / 0、CallsOther 17 / 26、CallsRepass 0 / 0、CallsClash 16 / 17、SweepSamples 50 / 240、RunSamples 2 / 16

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.82 s: **12.7**（破片 0、GC0 1）: Weapons 10.6・ContactOther 8.1・SweepSetup 5.4・CacheDistance 5.1・SweepRun 3.8・RunCut 3.8・KernelPrepare 2.3・WeaponClash 1.8・KernelPrepareMiss 1.8・RenderBridges 1.7・KernelBlow 1.5・ContactClash 1.2・Bepu 1.1・RenderParts 0.9・Control 0.8・ClashPush 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 17.55 s: **11.5**（破片 0、GC0 0）: Weapons 8.8・SweepRun 7.2・ContactOther 7.2・RunCut 7.1・KernelBlow 5.1・KernelPrepare 2.0・RenderBridges 1.9・KernelPrepareMiss 1.6・KernelBlowMiss 1.5・RenderParts 1.5・Bepu 1.5・BlowPatch 1.3・Control 1.1・WeaponClash 0.7・BlowOverlap 0.7・DriveFighter 0.5・ApplyControl 0.5・BotRead 0.4・ContactClash 0.4・Cut 0.4・BotPerceive 0.4・FighterStanding 0.4
- 種 1 の 18.27 s: **11.5**（破片 0、GC0 0）: Weapons 9.5・SweepRun 7.8・RunCut 7.8・ContactOther 7.7・KernelPrepare 5.1・KernelPrepareMiss 4.6・KernelBlow 2.7・WeaponClash 1.2・RenderBridges 1.1・Bepu 1.1・Control 0.8・ContactClash 0.7・RenderParts 0.6・KernelBlowMiss 0.5・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 18.23 s: **11.4**（破片 0、GC0 0）: Weapons 9.2・ContactOther 7.6・SweepRun 7.5・RunCut 7.5・KernelPrepare 4.6・KernelPrepareMiss 3.9・KernelBlow 2.8・RenderBridges 1.3・Bepu 1.1・Control 1.0・WeaponClash 0.8・RenderParts 0.7・DriveFighter 0.5・ApplyControl 0.5・ContactClash 0.5・SweepSetup 0.4・KernelBlowMiss 0.4・ClashPush 0.4・FighterStanding 0.4・Cut 0.3
- 種 1 の 18.25 s: **11.0**（破片 0、GC0 0）: Weapons 9.0・SweepRun 7.3・RunCut 7.3・ContactOther 7.1・KernelPrepare 5.2・KernelPrepareMiss 4.6・KernelBlow 2.0・RenderBridges 1.6・WeaponClash 1.2・Bepu 1.1・Control 0.8・ContactClash 0.8・RenderParts 0.6・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.5・KernelBlowMiss 0.5・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 18.20 s: **10.4**（破片 0、GC0 0）: Weapons 8.4・ContactOther 6.8・SweepRun 6.7・RunCut 6.7・KernelPrepare 4.2・KernelPrepareMiss 3.7・KernelBlow 2.4・RenderBridges 1.4・Bepu 1.1・WeaponClash 0.9・Control 0.8・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.5・SweepSetup 0.4・KernelBlowMiss 0.4・ContactClash 0.4・FighterStanding 0.4
- 種 1 の 18.28 s: **10.4**（破片 0、GC0 0）: Weapons 8.4・SweepRun 6.9・RunCut 6.8・ContactOther 6.6・KernelPrepare 4.6・KernelPrepareMiss 4.1・KernelBlow 2.2・RenderBridges 1.6・WeaponClash 1.3・Bepu 1.1・RenderParts 1.0・Control 0.8・ContactClash 0.8・ClashPush 0.5・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 2.58 s: **10.2**（破片 0、GC0 0）: Weapons 7.6・SweepRun 5.4・RunCut 5.4・ContactOther 5.0・KernelBlow 4.1・RenderBridges 1.7・Control 1.5・KernelPrepare 1.2・WeaponClash 1.1・Bepu 1.0・Cut 0.9・RenderParts 0.9・BotRead 0.8・ContactClash 0.8・BotPerceive 0.7・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.4・KernelPrepareMiss 0.3・FighterStanding 0.3・BlowFinish 0.3
- 種 1 の 28.92 s: **9.9**（破片 0、GC0 1）: Weapons 8.0・SweepRun 5.6・RunCut 5.5・ContactOther 4.1・WeaponClash 3.3・KernelPrepare 2.9・ContactClash 2.6・KernelBlow 2.6・KernelPrepareMiss 2.3・RenderBridges 1.8・SweepSetup 1.1・Control 0.9・Bepu 0.9・ClashPush 0.7・RenderParts 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4・KernelBlowMiss 0.3
- 種 1 の 24.87 s: **9.7**（破片 0、GC0 0）: Weapons 7.4・ContactOther 5.8・SweepRun 5.7・RunCut 5.5・KernelBlow 3.2・RenderBridges 2.5・KernelPrepare 2.3・KernelPrepareMiss 1.7・Bepu 1.2・RenderParts 1.1・Control 0.8・WeaponClash 0.6・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・Cut 0.5・BlowPatch 0.4・FighterStanding 0.4・ClashPush 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **85.0**（ボクセル 62.2）
- 種 1 の 0.02 s（1 フレーム目）: **8.6**（ボクセル 7.6）
- 種 1 の 0.03 s（2 フレーム目）: **4.8**（ボクセル 4.7）
- 種 1 の 0.18 s（11 フレーム目）: **4.7**（ボクセル 4.7）
- 種 1 の 0.15 s（9 フレーム目）: **4.7**（ボクセル 4.7）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.6**、p99 3.3

## perf fistpair（2026-12-04 04:28、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 9.0 s。物理 112・判断 78。
チェックサム（計測あり）: 8200d85f153d7f6a / 計測なし: 8200d85f153d7f6a（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.28 | 2.62 | 4.57 | 4.78 | 91.59 | 0.0% | 19 / 1 |
| 物理（隠した切り替えを除く） | 3.25 | 2.62 | 4.57 | 4.77 | 9.60 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 91.59 | | | | 91.59 | | |
| 描画の詰め（CPU） | 0.40 | 0.15 | 1.45 | 2.47 | 89.27 | | |
| 　うちボクセル（FillVoxels） | 0.37 | 0.13 | 1.42 | 2.42 | 64.53 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 13 | 13 | 13 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.741 | 53.0% | 4.08 | 4.08 | 8.75 |
| 　Perception | 0.072 | 2.2% | 0.08 | 0.08 | 0.55 |
| 　BotRead | 0.097 | 3.0% | 0.19 | 0.19 | 0.79 |
| 　BotPerceive | 0.044 | 1.3% | 0.10 | 0.10 | 0.70 |
| 　BotRead2 | 0.005 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　BotChoose | 0.003 | 0.1% | 0.01 | 0.01 | 0.09 |
| 　BotExecute | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　DriveFighter | 1.552 | 47.2% | 3.78 | 3.78 | 8.49 |
| 　ApplyControl | 1.541 | 46.9% | 3.77 | 3.77 | 8.47 |
| 　FighterStamina | 0.083 | 2.5% | 0.09 | 0.09 | 0.64 |
| 　FighterStanding | 1.321 | 40.2% | 3.62 | 3.62 | 8.33 |
| 　FighterDown | 0.090 | 2.7% | 0.01 | 0.01 | 0.26 |
| 　ControlTail | 0.016 | 0.5% | 0.02 | 0.02 | 0.04 |
| PreBepu | 0.031 | 0.9% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.017 | 0.5% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.764 | 23.3% | 0.65 | 0.65 | 1.04 |
| CanvasImpacts | 0.013 | 0.4% | 0.01 | 0.01 | 0.63 |
| FistHits | 0.004 | 0.1% | 0.00 | 0.00 | 0.06 |
| Weapons | 0.662 | 20.2% | 0.53 | 0.53 | 2.72 |
| 　MayTouch | 0.024 | 0.7% | 0.02 | 0.02 | 0.14 |
| 　SweepSetup | 0.065 | 2.0% | 0.05 | 0.05 | 1.11 |
| 　SetupRelative | 0.011 | 0.3% | 0.01 | 0.01 | 0.07 |
| 　SetupFar | 0.035 | 1.1% | 0.02 | 0.02 | 0.11 |
| 　SweepRun | 0.459 | 14.0% | 0.35 | 0.35 | 2.23 |
| 　RunCut | 0.457 | 13.9% | 0.35 | 0.35 | 2.22 |
| 　Bend | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　Cut | 0.000 | 0.0% | 0.00 | 0.00 | 0.22 |
| 　WeaponClash | 0.274 | 8.3% | 0.09 | 0.09 | 1.22 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.018 | 0.6% | 0.01 | 0.01 | 0.09 |
| 　ContactOther | 0.287 | 8.8% | 0.33 | 0.33 | 2.12 |
| 　ContactClash | 0.249 | 7.6% | 0.08 | 0.08 | 1.15 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.016 | 0.5% | 0.01 | 0.01 | 1.55 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.040 | 1.2% | 3.71 | 3.71 | 89.05 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.037 | 1.1% | 3.71 | 3.71 | 89.04 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 1.05 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.59 |
| 　RoundBodies | 0.035 | 1.1% | 3.51 | 3.51 | 84.23 |
| 　BodyGrid | 0.019 | 0.6% | 1.92 | 1.92 | 46.00 |
| 　BodyRigid | 0.002 | 0.1% | 0.17 | 0.17 | 4.13 |
| 　BodyParts | 0.004 | 0.1% | 0.43 | 0.43 | 10.35 |
| 　BodyBridges | 0.010 | 0.3% | 0.98 | 0.98 | 23.58 |
| 　RoundArm | 0.001 | 0.0% | 0.11 | 0.11 | 2.67 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　RenderParts | 0.136 | 4.2% | 0.22 | 0.22 | 8.41 |
| 　RenderBridges | 0.227 | 6.9% | 0.86 | 0.86 | 52.38 |
| 　KernelPrepare | 0.409 | 12.5% | 0.32 | 0.32 | 1.93 |
| 　KernelPose | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelBlow | 0.042 | 1.3% | 0.02 | 0.02 | 0.69 |
| 　KernelPrepareMiss | 0.405 | 12.3% | 0.32 | 0.32 | 1.89 |
| 　KernelBlowMiss | 0.035 | 1.1% | 0.02 | 0.02 | 0.13 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.29 |
| 　CacheDistance | 0.000 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.23 |
| 　BlowPatch | 0.001 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　BlowStep | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowFinish | 0.001 | 0.0% | 0.00 | 0.00 | 0.12 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 4.5 / 3.9 | 79% | 0.287 / 0.33 | 81% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 4.2 / 1.0 | 21% | 0.249 / 0.08 | 19% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1588 | 26.47 | 91.6 | PostStep 89.0 | gen0 | ラウンド 1→2 |
| 1 | 1620 | 27.00 | 9.6 | Control 8.7 | gen0 |  |
| 1 | 114 | 1.90 | 7.3 | Control 6.4 | gen2 |  |
| 1 | 1869 | 31.15 | 6.6 | Control 5.8 | gen0 |  |
| 1 | 159 | 2.65 | 5.9 | Control 3.9 |  |  |
| 1 | 160 | 2.67 | 5.7 | Control 3.7 |  |  |
| 1 | 174 | 2.90 | 5.7 | Control 3.6 |  |  |
| 1 | 158 | 2.63 | 5.6 | Control 3.9 |  |  |
| 1 | 173 | 2.88 | 5.2 | Control 3.8 |  |  |
| 1 | 1608 | 26.80 | 5.2 | Control 4.3 |  |  |
| 1 | 1993 | 33.22 | 5.1 | Control 4.3 | gen0 |  |
| 1 | 2366 | 39.43 | 5.1 | Control 4.3 | gen0 |  |
| 1 | 161 | 2.68 | 5.1 | Control 3.7 |  |  |
| 1 | 164 | 2.73 | 5.0 | Control 4.0 |  |  |
| 1 | 162 | 2.70 | 5.0 | Control 3.8 |  |  |
| 1 | 1647 | 27.45 | 4.9 | Control 4.2 |  |  |
| 1 | 163 | 2.72 | 4.9 | Control 3.7 |  |  |
| 1 | 2117 | 35.28 | 4.9 | Control 4.1 | gen0 |  |
| 1 | 1648 | 27.47 | 4.9 | Control 4.0 |  |  |
| 1 | 42 | 0.70 | 4.9 | Control 4.0 |  |  |
| 1 | 1607 | 26.78 | 4.8 | Control 4.0 |  |  |
| 1 | 186 | 3.10 | 4.8 | Weapons 2.5 |  |  |
| 1 | 2072 | 34.53 | 4.8 | Control 3.9 |  |  |
| 1 | 1669 | 27.82 | 4.8 | Control 3.9 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 9 / 5、Candidates 1663 / 4032、ScanSamples 18 / 19、ChunksTested 46 / 6、BridgeCells 0 / 0、FilledRebuildCells 4 / 416、BeamRebuildCells 5 / 416、DistanceRebuildCells 14 / 578、ChunksCleared 8 / 1、NearSweepsSelf 0 / 0、NearSweepsOther 4 / 4、NearSweepsRepass 0 / 0、NearSweepsClash 4 / 1、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 9 / 14、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 26.47 s: **91.6**（破片 0、GC0 1）: PostStep 89.0・PostRound 89.0・RoundBodies 84.2・BodyGrid 46.0・BodyBridges 23.6・BodyParts 10.3・RenderBridges 7.2・BodyRigid 4.1・RoundArm 2.7・RenderParts 1.1・RoundWorld 1.0・Weapons 1.0・Bepu 0.9・SweepRun 0.7・RunCut 0.7・KernelPrepare 0.7・KernelPrepareMiss 0.7・RoundSpawn 0.6・Control 0.5・ContactOther 0.5・WeaponClash 0.4・ContactClash 0.4・CacheDistance 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 27.00 s: **9.6**（破片 0、GC0 1）: Control 8.7・DriveFighter 8.5・ApplyControl 8.5・FighterStanding 8.3・Bepu 0.7・RenderBridges 0.5
- 種 1 の 1.90 s: **7.3**（破片 0、GC0 2）: Control 6.4・DriveFighter 6.1・ApplyControl 6.1・FighterStanding 5.9・Bepu 0.7・RenderBridges 0.4
- 種 1 の 31.15 s: **6.6**（破片 0、GC0 1）: Control 5.8・DriveFighter 5.6・ApplyControl 5.6・FighterStanding 5.4・Bepu 0.6
- 種 1 の 2.65 s: **5.9**（破片 0、GC0 0）: Control 3.9・DriveFighter 3.6・ApplyControl 3.6・FighterStanding 3.4・Weapons 1.3・ContactOther 1.1・SweepRun 0.9・RunCut 0.9・RenderBridges 0.9・KernelPrepare 0.8・KernelPrepareMiss 0.8・Bepu 0.6・RenderParts 0.5
- 種 1 の 2.67 s: **5.7**（破片 0、GC0 0）: Control 3.7・DriveFighter 3.4・ApplyControl 3.4・FighterStanding 3.3・Weapons 1.4・RenderBridges 1.2・ContactOther 1.2・SweepRun 1.1・RunCut 1.1・KernelPrepare 1.0・KernelPrepareMiss 1.0・Bepu 0.6・RenderParts 0.5
- 種 1 の 2.90 s: **5.7**（破片 0、GC0 0）: Control 3.6・DriveFighter 3.4・ApplyControl 3.4・FighterStanding 3.2・RenderBridges 1.3・Weapons 1.3・SweepRun 1.0・RunCut 1.0・KernelPrepare 1.0・KernelPrepareMiss 1.0・ContactOther 0.8・Bepu 0.6・RenderParts 0.5・WeaponClash 0.4・ContactClash 0.3
- 種 1 の 2.63 s: **5.6**（破片 0、GC0 0）: Control 3.9・DriveFighter 3.6・ApplyControl 3.6・FighterStanding 3.3・Weapons 1.0・RenderBridges 0.9・SweepRun 0.7・RunCut 0.7・KernelPrepare 0.6・KernelPrepareMiss 0.6・Bepu 0.6・ContactOther 0.5・WeaponClash 0.4・ContactClash 0.4
- 種 1 の 2.88 s: **5.2**（破片 0、GC0 0）: Control 3.8・DriveFighter 3.5・ApplyControl 3.5・FighterStanding 3.4・RenderBridges 1.2・Weapons 0.7・Bepu 0.6・SweepRun 0.4・RunCut 0.4・WeaponClash 0.4・KernelPrepare 0.4・KernelPrepareMiss 0.4・ContactClash 0.4
- 種 1 の 26.80 s: **5.2**（破片 0、GC0 0）: Control 4.3・DriveFighter 4.1・ApplyControl 4.0・FighterStanding 3.9・RenderBridges 0.8・Bepu 0.6

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **89.3**（ボクセル 64.5）
- 種 1 の 26.47 s（1588 フレーム目）: **9.2**（ボクセル 8.5）
- 種 1 の 0.02 s（1 フレーム目）: **6.6**（ボクセル 5.7）
- 種 1 の 4.98 s（299 フレーム目）: **5.5**（ボクセル 2.2）
- 種 1 の 0.10 s（6 フレーム目）: **3.5**（ボクセル 3.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **9.2**、p99 2.5

## perf fist（2026-12-04 04:29、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.6 s。物理 112・判断 78。
チェックサム（計測あり）: ebc644652da8f939 / 計測なし: ebc644652da8f939（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.74 | 3.30 | 7.28 | 8.24 | 11.66 | 0.0% | 13 / 0 |
| 描画の詰め（CPU） | 1.85 | 1.73 | 2.97 | 4.42 | 85.48 | | |
| 　うちボクセル（FillVoxels） | 1.82 | 1.70 | 2.94 | 4.37 | 62.39 | | |
| 飛んでいる破片の数（描画の粒） | 8 | 4 | 36 | 53 | 56 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.758 | 20.3% | 1.23 | 1.23 | 1.78 |
| 　Perception | 0.136 | 3.6% | 0.31 | 0.31 | 0.92 |
| 　BotRead | 0.128 | 3.4% | 0.41 | 0.41 | 1.14 |
| 　BotPerceive | 0.055 | 1.5% | 0.33 | 0.33 | 1.07 |
| 　BotRead2 | 0.011 | 0.3% | 0.01 | 0.01 | 0.07 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.012 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.475 | 12.7% | 0.49 | 0.49 | 0.56 |
| 　ApplyControl | 0.465 | 12.4% | 0.48 | 0.48 | 0.55 |
| 　FighterStamina | 0.074 | 2.0% | 0.08 | 0.08 | 0.12 |
| 　FighterStanding | 0.341 | 9.1% | 0.35 | 0.35 | 0.43 |
| 　ControlTail | 0.017 | 0.4% | 0.02 | 0.02 | 0.06 |
| PreBepu | 0.033 | 0.9% | 0.03 | 0.03 | 0.09 |
| 　Remember | 0.019 | 0.5% | 0.02 | 0.02 | 0.03 |
| Bepu | 0.843 | 22.5% | 1.09 | 1.09 | 1.38 |
| CanvasImpacts | 0.012 | 0.3% | 0.01 | 0.01 | 0.06 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.02 |
| Weapons | 2.055 | 54.9% | 6.63 | 6.63 | 9.12 |
| 　MayTouch | 0.027 | 0.7% | 0.04 | 0.04 | 0.08 |
| 　SweepSetup | 0.104 | 2.8% | 0.25 | 0.25 | 1.15 |
| 　SetupRelative | 0.016 | 0.4% | 0.03 | 0.03 | 0.07 |
| 　SetupFar | 0.056 | 1.5% | 0.14 | 0.14 | 0.21 |
| 　SweepRun | 1.253 | 33.5% | 5.00 | 5.00 | 7.34 |
| 　RunCut | 1.248 | 33.3% | 4.97 | 4.97 | 7.32 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.01 | 0.32 |
| 　Bend | 0.006 | 0.2% | 0.04 | 0.04 | 0.14 |
| 　Cut | 0.061 | 1.6% | 0.37 | 0.37 | 0.64 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　WeaponClash | 0.410 | 10.9% | 1.23 | 1.23 | 2.70 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　ClashPush | 0.184 | 4.9% | 0.45 | 0.45 | 0.77 |
| 　ContactOther | 1.163 | 31.1% | 4.55 | 4.55 | 6.89 |
| 　ContactClash | 0.216 | 5.8% | 0.76 | 0.76 | 1.95 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| FighterSplit | 0.016 | 0.4% | 0.02 | 0.02 | 1.50 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.005 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　PostDebris | 0.003 | 0.1% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.357 | 9.5% | 0.47 | 0.47 | 8.45 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.450 | 38.7% | 1.41 | 1.41 | 50.20 |
| 　KernelPrepare | 0.767 | 20.5% | 2.18 | 2.18 | 3.39 |
| 　KernelPose | 0.004 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelBlow | 0.469 | 12.5% | 2.76 | 2.76 | 4.71 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.01 |
| 　KernelPrepareMiss | 0.664 | 17.7% | 1.52 | 1.52 | 3.34 |
| 　KernelBlowMiss | 0.100 | 2.7% | 0.20 | 0.20 | 0.86 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　CacheDistance | 0.003 | 0.1% | 0.00 | 0.00 | 0.74 |
| 　CacheBeam | 0.000 | 0.0% | 0.00 | 0.00 | 0.12 |
| 　BlowOverlap | 0.001 | 0.0% | 0.01 | 0.01 | 0.69 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BlowPatch | 0.035 | 0.9% | 0.28 | 0.28 | 1.85 |
| 　BlowStep | 0.005 | 0.1% | 0.03 | 0.03 | 0.19 |
| 　BlowFinish | 0.032 | 0.8% | 0.23 | 0.23 | 0.57 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.6 / 26.3 | 10.7 / 30.1 | 83% | 1.163 / 4.55 | 86% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.4 / 18.0 | 2.0 / 6.2 | 17% | 0.216 / 0.76 | 14% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 1569 | 26.15 | 11.7 | Weapons 9.1 |  |  |
| 2 | 1568 | 26.13 | 11.5 | Weapons 9.0 |  |  |
| 2 | 1567 | 26.12 | 11.0 | Weapons 8.6 |  |  |
| 2 | 1570 | 26.17 | 10.0 | Weapons 7.6 |  |  |
| 2 | 1566 | 26.10 | 9.4 | Weapons 7.2 |  |  |
| 2 | 1615 | 26.92 | 9.3 | Weapons 7.2 |  |  |
| 2 | 237 | 3.95 | 9.1 | Weapons 6.3 |  |  |
| 2 | 1618 | 26.97 | 9.0 | Weapons 6.5 |  |  |
| 2 | 936 | 15.60 | 9.0 | Weapons 7.0 |  | 拳 1 ・ 削り 2 ・ セル 18 |
| 2 | 239 | 3.98 | 8.7 | Weapons 5.9 |  |  |
| 2 | 230 | 3.83 | 8.7 | Weapons 5.9 |  |  |
| 2 | 233 | 3.88 | 8.7 | Weapons 5.8 |  | 落ちた破片 1 |
| 2 | 1200 | 20.00 | 8.6 | Weapons 6.2 |  | 落ちた破片 1 |
| 2 | 2120 | 35.33 | 8.6 | Weapons 6.7 |  |  |
| 2 | 234 | 3.90 | 8.5 | Weapons 5.7 |  |  |
| 2 | 229 | 3.82 | 8.5 | Weapons 5.7 |  |  |
| 2 | 236 | 3.93 | 8.5 | Weapons 5.9 |  |  |
| 2 | 1194 | 19.90 | 8.4 | Weapons 6.4 |  |  |
| 2 | 235 | 3.92 | 8.4 | Weapons 5.8 |  |  |
| 2 | 1195 | 19.92 | 8.4 | Weapons 5.9 |  | 落ちた破片 1 |
| 2 | 1616 | 26.93 | 8.4 | Weapons 6.0 |  |  |
| 2 | 1229 | 20.48 | 8.3 | Weapons 5.9 |  |  |
| 2 | 1339 | 22.32 | 8.3 | Weapons 6.4 |  |  |
| 2 | 1178 | 19.63 | 8.2 | Weapons 6.2 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 36、Candidates 11666 / 33213、ScanSamples 58 / 163、ChunksTested 111 / 346、BridgeCells 0 / 0、FilledRebuildCells 5 / 208、BeamRebuildCells 6 / 0、DistanceRebuildCells 88 / 0、ChunksCleared 24 / 45、NearSweepsSelf 0 / 0、NearSweepsOther 11 / 30、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 6、CallsSelf 0 / 0、CallsOther 18 / 26、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 50 / 195、RunSamples 2 / 14

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 26.15 s: **11.7**（破片 0、GC0 0）: Weapons 9.1・SweepRun 7.3・RunCut 7.3・ContactOther 6.9・KernelBlow 4.7・KernelPrepare 2.6・RenderBridges 1.5・WeaponClash 1.4・Control 1.3・KernelPrepareMiss 1.3・Bepu 1.1・ContactClash 0.8・BotRead 0.5・ClashPush 0.5・DriveFighter 0.5・BlowFinish 0.5・ApplyControl 0.5・BotPerceive 0.5・BlowPatch 0.4・FighterStanding 0.3・Cut 0.3
- 種 2 の 26.13 s: **11.5**（破片 0、GC0 0）: Weapons 9.0・SweepRun 7.3・RunCut 7.2・ContactOther 6.9・KernelBlow 4.6・KernelPrepare 2.6・RenderBridges 1.7・KernelPrepareMiss 1.5・Control 1.3・WeaponClash 1.3・Bepu 1.1・ContactClash 0.8・RenderParts 0.6・BlowFinish 0.6・BotRead 0.5・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・BotPerceive 0.5・BlowPatch 0.4・FighterStanding 0.3
- 種 2 の 26.12 s: **11.0**（破片 0、GC0 0）: Weapons 8.6・SweepRun 7.0・RunCut 7.0・ContactOther 5.9・KernelBlow 4.1・KernelPrepare 2.8・WeaponClash 2.1・KernelPrepareMiss 1.7・ContactClash 1.5・RenderBridges 1.5・Control 1.3・Bepu 1.1・RenderParts 0.7・BlowFinish 0.5・BotRead 0.5・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・BotPerceive 0.5・FighterStanding 0.3・BlowPatch 0.3
- 種 2 の 26.17 s: **10.0**（破片 0、GC0 0）: Weapons 7.6・SweepRun 6.1・RunCut 6.0・ContactOther 5.3・KernelBlow 4.0・KernelPrepare 2.0・RenderBridges 1.6・WeaponClash 1.5・Bepu 1.2・Control 1.1・ContactClash 1.1・KernelPrepareMiss 0.7・RenderParts 0.6・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.4・BotRead 0.4・FighterStanding 0.4・BotPerceive 0.3
- 種 2 の 26.10 s: **9.4**（破片 0、GC0 0）: Weapons 7.2・SweepRun 5.7・RunCut 5.7・ContactOther 5.0・KernelBlow 2.8・KernelPrepare 2.8・KernelPrepareMiss 2.0・WeaponClash 1.6・RenderBridges 1.5・Control 1.1・Bepu 1.0・ContactClash 1.0・ClashPush 0.6・DriveFighter 0.5・ApplyControl 0.5・RenderParts 0.4・BotRead 0.4・FighterStanding 0.3・BotPerceive 0.3
- 種 2 の 26.92 s: **9.3**（破片 0、GC0 0）: Weapons 7.2・SweepRun 5.2・RunCut 5.2・ContactOther 4.5・KernelBlow 2.8・KernelPrepare 2.3・WeaponClash 1.7・KernelPrepareMiss 1.6・RenderBridges 1.6・Bepu 1.2・ContactClash 1.1・Control 0.9・ClashPush 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.5・FighterStanding 0.4
- 種 2 の 3.95 s: **9.1**（破片 0、GC0 0）: Weapons 6.3・SweepRun 4.6・RunCut 4.6・ContactOther 4.4・KernelBlow 2.4・KernelPrepare 2.2・KernelPrepareMiss 1.6・Control 1.5・Bepu 1.2・RenderBridges 1.0・WeaponClash 0.9・BotRead 0.8・BotPerceive 0.7・RenderParts 0.6・ContactClash 0.5・Cut 0.5・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.4・FighterStanding 0.3
- 種 2 の 26.97 s: **9.0**（破片 0、GC0 0）: Weapons 6.5・SweepRun 4.7・RunCut 4.7・ContactOther 4.7・KernelBlow 2.6・KernelPrepare 2.1・KernelPrepareMiss 1.4・Bepu 1.3・RenderBridges 1.2・Control 1.1・WeaponClash 0.7・RenderParts 0.7・Cut 0.6・Perception 0.5・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.4・FighterStanding 0.3・ContactClash 0.3
- 種 2 の 15.60 s: **9.0**（破片 0、GC0 0）: Weapons 7.0・SweepRun 5.6・RunCut 5.4・ContactOther 4.8・KernelBlow 3.8・RenderBridges 2.2・BlowPatch 1.8・KernelPrepare 1.6・WeaponClash 1.4・KernelPrepareMiss 1.2・ContactClash 1.2・Bepu 1.0・RenderParts 0.9・Control 0.7・DriveFighter 0.5・ApplyControl 0.5・KernelBlowMiss 0.4・SweepSetup 0.4・FighterStanding 0.3・BlowOverlap 0.3
- 種 2 の 3.98 s: **8.7**（破片 0、GC0 0）: Weapons 5.9・SweepRun 4.2・RunCut 4.1・ContactOther 4.1・KernelPrepare 2.2・KernelBlow 1.9・KernelPrepareMiss 1.6・Control 1.5・Bepu 1.2・RenderBridges 1.0・WeaponClash 1.0・BotRead 0.8・BotPerceive 0.7・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・ContactClash 0.4・FighterStanding 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **85.5**（ボクセル 62.4）
- 種 2 の 0.02 s（1 フレーム目）: **8.1**（ボクセル 7.2）
- 種 2 の 2.13 s（128 フレーム目）: **6.3**（ボクセル 6.3）
- 種 2 の 4.50 s（270 フレーム目）: **6.3**（ボクセル 6.3）
- 種 2 の 1.80 s（108 フレーム目）: **6.1**（ボクセル 5.9）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.1**、p99 4.4

## perf fistpair（2026-12-04 04:29、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 11.7 s。物理 112・判断 78。
チェックサム（計測あり）: 9dcb48bb6c17b4dd / 計測なし: 9dcb48bb6c17b4dd（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.52 | 4.52 | 4.64 | 4.77 | 8.15 | 0.0% | 20 / 1 |
| 描画の詰め（CPU） | 0.28 | 0.14 | 0.60 | 1.77 | 89.44 | | |
| 　うちボクセル（FillVoxels） | 0.25 | 0.12 | 0.58 | 1.73 | 63.71 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 3.595 | 79.4% | 4.29 | 4.29 | 7.17 |
| 　Perception | 0.072 | 1.6% | 0.07 | 0.07 | 0.53 |
| 　BotRead | 0.153 | 3.4% | 0.21 | 0.21 | 0.78 |
| 　BotPerceive | 0.065 | 1.4% | 0.12 | 0.12 | 0.69 |
| 　BotRead2 | 0.010 | 0.2% | 0.01 | 0.01 | 0.06 |
| 　BotChoose | 0.006 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.008 | 0.2% | 0.01 | 0.01 | 0.07 |
| 　DriveFighter | 3.351 | 74.1% | 3.98 | 3.98 | 6.90 |
| 　ApplyControl | 3.341 | 73.8% | 3.97 | 3.97 | 6.89 |
| 　FighterStamina | 0.087 | 1.9% | 0.19 | 0.19 | 1.10 |
| 　FighterStanding | 3.204 | 70.8% | 3.72 | 3.72 | 6.74 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.033 | 0.7% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.019 | 0.4% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.750 | 16.6% | 0.78 | 0.78 | 0.92 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.06 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| Weapons | 0.105 | 2.3% | 0.11 | 0.11 | 0.22 |
| 　MayTouch | 0.024 | 0.5% | 0.03 | 0.03 | 0.12 |
| 　WeaponClash | 0.008 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　ContactOther | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　ContactClash | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.3% | 0.02 | 0.02 | 1.57 |
| After | 0.007 | 0.1% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.002 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RenderParts | 0.109 | 2.4% | 0.11 | 0.11 | 8.50 |
| 　RenderBridges | 0.129 | 2.9% | 0.26 | 0.26 | 51.40 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 41% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.002 / 0.00 | 59% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 103 | 1.72 | 8.2 | Control 7.2 | gen0 |  |
| 2 | 2227 | 37.12 | 5.9 | Control 5.0 | gen2 |  |
| 2 | 2352 | 39.20 | 5.5 | Control 4.7 | gen0 |  |
| 2 | 853 | 14.22 | 5.5 | Control 4.5 | gen0 |  |
| 2 | 728 | 12.13 | 5.4 | Control 4.5 | gen0 |  |
| 2 | 2102 | 35.03 | 5.4 | Control 4.5 | gen0 |  |
| 2 | 603 | 10.05 | 5.3 | Control 4.4 | gen0 |  |
| 2 | 478 | 7.97 | 5.3 | Control 4.4 | gen0 |  |
| 2 | 228 | 3.80 | 5.2 | Control 4.3 | gen0 |  |
| 2 | 1228 | 20.47 | 5.2 | Control 4.3 | gen0 |  |
| 2 | 353 | 5.88 | 5.2 | Control 4.2 | gen0 |  |
| 2 | 1103 | 18.38 | 5.2 | Control 4.2 | gen0 |  |
| 2 | 19 | 0.32 | 5.1 | Control 4.1 |  |  |
| 2 | 978 | 16.30 | 5.1 | Control 4.1 | gen0 |  |
| 2 | 1264 | 21.07 | 4.9 | Control 3.9 |  |  |
| 2 | 1266 | 21.10 | 4.9 | Control 3.9 |  |  |
| 2 | 1265 | 21.08 | 4.9 | Control 3.9 |  |  |
| 2 | 18 | 0.30 | 4.8 | Control 3.9 |  |  |
| 2 | 213 | 3.55 | 4.8 | Control 3.8 |  |  |
| 2 | 216 | 3.60 | 4.8 | Control 3.9 |  |  |
| 2 | 2099 | 34.98 | 4.8 | Control 3.9 |  |  |
| 2 | 638 | 10.63 | 4.8 | Control 3.8 |  |  |
| 2 | 36 | 0.60 | 4.8 | Control 3.7 |  |  |
| 2 | 1488 | 24.80 | 4.8 | Control 3.8 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 0、Candidates 0 / 0、ScanSamples 0 / 0、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 0、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 1.72 s: **8.2**（破片 0、GC0 1）: Control 7.2・DriveFighter 6.9・ApplyControl 6.9・FighterStanding 6.7・Bepu 0.8
- 種 2 の 37.12 s: **5.9**（破片 0、GC0 2）: Control 5.0・DriveFighter 4.7・ApplyControl 4.7・FighterStanding 4.6・Bepu 0.7・RenderParts 0.4
- 種 2 の 39.20 s: **5.5**（破片 0、GC0 1）: Control 4.7・DriveFighter 4.4・ApplyControl 4.4・FighterStanding 3.3・FighterStamina 1.1・Bepu 0.7
- 種 2 の 14.22 s: **5.5**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.3・ApplyControl 4.3・FighterStanding 4.1・Bepu 0.8
- 種 2 の 12.13 s: **5.4**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.2・ApplyControl 4.2・FighterStanding 3.3・FighterStamina 0.9・Bepu 0.8
- 種 2 の 35.03 s: **5.4**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.3・ApplyControl 4.3・FighterStanding 4.1・Bepu 0.7
- 種 2 の 10.05 s: **5.3**（破片 0、GC0 1）: Control 4.4・DriveFighter 4.1・ApplyControl 4.1・FighterStanding 4.0・Bepu 0.8
- 種 2 の 7.97 s: **5.3**（破片 0、GC0 1）: Control 4.4・DriveFighter 4.1・ApplyControl 4.1・FighterStanding 4.0・Bepu 0.8
- 種 2 の 3.80 s: **5.2**（破片 0、GC0 1）: Control 4.3・DriveFighter 3.4・ApplyControl 3.4・FighterStanding 3.3・BotRead 0.8・Bepu 0.8・BotPerceive 0.7
- 種 2 の 20.47 s: **5.2**（破片 0、GC0 1）: Control 4.3・DriveFighter 4.0・ApplyControl 4.0・FighterStanding 3.2・FighterStamina 0.8・Bepu 0.8

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **89.4**（ボクセル 63.7）
- 種 2 の 0.02 s（1 フレーム目）: **6.9**（ボクセル 5.9）
- 種 2 の 0.10 s（6 フレーム目）: **3.6**（ボクセル 3.6）
- 種 2 の 0.12 s（7 フレーム目）: **3.5**（ボクセル 3.5）
- 種 2 の 0.35 s（21 フレーム目）: **3.5**（ボクセル 3.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.9**、p99 1.8

## perf fist（2026-12-04 04:29、DESKTOP-2403GU4）

種 3 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.8 s。物理 112・判断 78。
チェックサム（計測あり）: b1ecbbb02395c43b / 計測なし: b1ecbbb02395c43b（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.47 | 3.01 | 6.35 | 7.59 | 11.01 | 0.0% | 13 / 1 |
| 描画の詰め（CPU） | 1.81 | 1.71 | 2.67 | 3.37 | 85.78 | | |
| 　うちボクセル（FillVoxels） | 1.78 | 1.69 | 2.65 | 3.33 | 62.86 | | |
| 飛んでいる破片の数（描画の粒） | 10 | 0 | 52 | 57 | 57 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.756 | 21.8% | 1.12 | 1.12 | 4.11 |
| 　Perception | 0.077 | 2.2% | 0.11 | 0.11 | 0.55 |
| 　BotRead | 0.168 | 4.8% | 0.29 | 0.29 | 1.09 |
| 　BotPerceive | 0.074 | 2.1% | 0.20 | 0.20 | 1.00 |
| 　BotRead2 | 0.011 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.012 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.491 | 14.1% | 0.69 | 0.69 | 3.85 |
| 　ApplyControl | 0.480 | 13.8% | 0.68 | 0.68 | 3.83 |
| 　FighterStamina | 0.077 | 2.2% | 0.27 | 0.27 | 3.41 |
| 　FighterStanding | 0.350 | 10.1% | 0.36 | 0.36 | 0.57 |
| 　ControlTail | 0.016 | 0.5% | 0.02 | 0.02 | 0.03 |
| PreBepu | 0.034 | 1.0% | 0.04 | 0.04 | 0.09 |
| 　Remember | 0.020 | 0.6% | 0.02 | 0.02 | 0.08 |
| Bepu | 0.921 | 26.5% | 1.13 | 1.13 | 1.49 |
| CanvasImpacts | 0.012 | 0.4% | 0.01 | 0.01 | 0.14 |
| FistHits | 0.006 | 0.2% | 0.01 | 0.01 | 0.04 |
| Weapons | 1.707 | 49.1% | 5.92 | 5.92 | 8.60 |
| 　MayTouch | 0.027 | 0.8% | 0.04 | 0.04 | 0.06 |
| 　SweepSetup | 0.096 | 2.8% | 0.28 | 0.28 | 4.77 |
| 　SetupRelative | 0.015 | 0.4% | 0.03 | 0.03 | 0.07 |
| 　SetupFar | 0.050 | 1.4% | 0.15 | 0.15 | 0.21 |
| 　SweepRun | 1.007 | 29.0% | 4.47 | 4.47 | 7.00 |
| 　RunCut | 1.003 | 28.9% | 4.42 | 4.42 | 6.62 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.000 | 0.0% | 0.03 | 0.03 | 0.36 |
| 　Bend | 0.004 | 0.1% | 0.04 | 0.04 | 0.28 |
| 　Cut | 0.033 | 1.0% | 0.30 | 0.30 | 0.71 |
| 　Debris | 0.000 | 0.0% | 0.01 | 0.01 | 0.09 |
| 　WeaponClash | 0.356 | 10.2% | 1.20 | 1.20 | 2.59 |
| 　ClashAfter | 0.000 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　ClashPush | 0.164 | 4.7% | 0.36 | 0.36 | 0.83 |
| 　ContactOther | 0.941 | 27.1% | 3.99 | 3.99 | 7.24 |
| 　ContactClash | 0.183 | 5.3% | 0.83 | 0.83 | 2.10 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.017 | 0.5% | 0.05 | 0.05 | 1.52 |
| After | 0.008 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.006 | 0.2% | 0.01 | 0.01 | 0.07 |
| 　PostDebris | 0.003 | 0.1% | 0.00 | 0.00 | 0.07 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　RenderParts | 0.350 | 10.1% | 0.61 | 0.61 | 8.63 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderBridges | 1.416 | 40.8% | 1.61 | 1.61 | 50.48 |
| 　KernelPrepare | 0.668 | 19.2% | 2.17 | 2.17 | 3.10 |
| 　KernelPose | 0.003 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　KernelBlow | 0.326 | 9.4% | 2.22 | 2.22 | 4.81 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.601 | 17.3% | 1.72 | 1.72 | 2.93 |
| 　KernelBlowMiss | 0.082 | 2.4% | 0.37 | 0.37 | 0.98 |
| 　CacheFilled | 0.000 | 0.0% | 0.02 | 0.02 | 0.16 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.01 | 0.66 |
| 　CacheBeam | 0.001 | 0.0% | 0.01 | 0.01 | 0.24 |
| 　BlowOverlap | 0.001 | 0.0% | 0.08 | 0.08 | 1.04 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.023 | 0.7% | 0.27 | 0.27 | 1.89 |
| 　BlowStep | 0.003 | 0.1% | 0.04 | 0.04 | 0.21 |
| 　BlowFinish | 0.021 | 0.6% | 0.14 | 0.14 | 0.39 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.0 / 22.7 | 8.8 / 29.8 | 84% | 0.941 / 3.99 | 83% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.3 / 18.2 | 1.7 / 5.8 | 16% | 0.183 / 0.83 | 17% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 3 | 332 | 5.53 | 11.0 | Weapons 8.6 |  | 拳 1 ・ 削り 4 ・ セル 24 |
| 3 | 2345 | 39.08 | 9.1 | Weapons 6.5 |  | 削り 1 |
| 3 | 664 | 11.07 | 9.0 | Control 4.1 | gen0 |  |
| 3 | 1982 | 33.03 | 8.9 | Weapons 6.6 |  |  |
| 3 | 2343 | 39.05 | 8.8 | Weapons 6.3 |  | 削り 2 ・ セル 5 |
| 3 | 2342 | 39.03 | 8.5 | Weapons 6.2 |  | 拳 1 ・ 削り 2 ・ セル 11 |
| 3 | 1983 | 33.05 | 8.5 | Weapons 6.1 |  |  |
| 3 | 1852 | 30.87 | 8.5 | Weapons 5.5 | gen0 |  |
| 3 | 1981 | 33.02 | 8.4 | Weapons 6.0 |  |  |
| 3 | 2344 | 39.07 | 8.2 | Weapons 5.7 |  |  |
| 3 | 894 | 14.90 | 8.2 | Weapons 6.4 |  | 拳 1 ・ 削り 3 ・ セル 16 ・ 骨折 1 |
| 3 | 1980 | 33.00 | 8.1 | Weapons 6.1 |  |  |
| 3 | 248 | 4.13 | 8.1 | Weapons 6.2 |  |  |
| 3 | 91 | 1.52 | 8.0 | Weapons 6.0 |  |  |
| 3 | 1978 | 32.97 | 8.0 | Weapons 5.9 |  |  |
| 3 | 731 | 12.18 | 8.0 | Weapons 5.4 |  |  |
| 3 | 1984 | 33.07 | 7.8 | Weapons 5.8 |  |  |
| 3 | 1979 | 32.98 | 7.7 | Weapons 5.3 |  |  |
| 3 | 1950 | 32.50 | 7.7 | Weapons 5.7 |  |  |
| 3 | 734 | 12.23 | 7.7 | Weapons 5.6 |  |  |
| 3 | 202 | 3.37 | 7.7 | Weapons 5.6 |  |  |
| 3 | 1749 | 29.15 | 7.6 | Weapons 5.4 |  | 拳 1 |
| 3 | 333 | 5.55 | 7.6 | Weapons 5.4 |  |  |
| 3 | 859 | 14.32 | 7.6 | Weapons 5.7 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 36、Candidates 9578 / 33028、ScanSamples 48 / 248、ChunksTested 81 / 408、BridgeCells 0 / 0、FilledRebuildCells 5 / 520、BeamRebuildCells 12 / 64、DistanceRebuildCells 57 / 468、ChunksCleared 16 / 88、NearSweepsSelf 0 / 0、NearSweepsOther 9 / 30、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 6、CallsSelf 0 / 0、CallsOther 17 / 23、CallsRepass 0 / 0、CallsClash 16 / 18、SweepSamples 42 / 281、RunSamples 1 / 21

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 3 の 5.53 s: **11.0**（破片 0、GC0 0）: Weapons 8.6・ContactOther 7.2・SweepRun 7.0・RunCut 6.6・KernelBlow 4.8・RenderBridges 2.2・BlowPatch 1.9・KernelPrepare 1.8・RenderParts 1.5・KernelPrepareMiss 1.4・Bepu 1.0・Control 0.9・KernelBlowMiss 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.5・BlowOverlap 0.5・FighterSplit 0.4・WeaponClash 0.4・RunMass 0.4・FighterStanding 0.4・BotRead 0.3
- 種 3 の 39.08 s: **9.1**（破片 1、GC0 0）: Weapons 6.5・SweepRun 4.9・RunCut 4.8・ContactOther 4.3・KernelBlow 2.9・RenderBridges 2.3・KernelPrepare 1.9・WeaponClash 1.7・Bepu 1.5・ContactClash 1.3・KernelPrepareMiss 1.2・Control 0.9・DriveFighter 0.6・ApplyControl 0.6・RenderParts 0.6・SweepSetup 0.6・BlowFinish 0.4・FighterStanding 0.4・ClashPush 0.4・KernelBlowMiss 0.3
- 種 3 の 11.07 s: **9.0**（破片 0、GC0 1）: Control 4.1・DriveFighter 3.8・Weapons 3.8・ApplyControl 3.8・FighterStamina 3.4・SweepRun 2.9・RunCut 2.9・ContactOther 2.8・KernelPrepare 1.6・RenderBridges 1.6・KernelPrepareMiss 1.5・KernelBlow 1.2・Bepu 1.0・WeaponClash 0.6・FighterStanding 0.4・ClashPush 0.3
- 種 3 の 33.03 s: **8.9**（破片 1、GC0 0）: Weapons 6.6・SweepRun 5.3・RunCut 5.3・ContactOther 4.7・KernelBlow 2.8・KernelPrepare 2.5・KernelPrepareMiss 1.8・RenderBridges 1.5・Control 1.2・WeaponClash 1.1・Bepu 1.0・ContactClash 0.9・RenderParts 0.6・BotRead 0.5・DriveFighter 0.5・Cut 0.5・ApplyControl 0.5・BotPerceive 0.4・FighterStanding 0.3
- 種 3 の 39.05 s: **8.8**（破片 1、GC0 0）: Weapons 6.3・SweepRun 4.7・RunCut 4.7・ContactOther 3.1・KernelBlow 3.1・WeaponClash 2.5・ContactClash 2.1・KernelPrepare 1.6・RenderBridges 1.5・Bepu 1.5・KernelPrepareMiss 0.9・Control 0.8・BlowPatch 0.6・DriveFighter 0.6・ApplyControl 0.6・RenderParts 0.5・SweepSetup 0.4・ClashPush 0.4・FighterStanding 0.4
- 種 3 の 39.03 s: **8.5**（破片 1、GC0 0）: Weapons 6.2・SweepRun 4.6・RunCut 4.4・ContactOther 3.9・KernelBlow 2.3・KernelPrepare 2.0・KernelPrepareMiss 1.7・WeaponClash 1.6・RenderBridges 1.6・Bepu 1.3・ContactClash 1.2・RenderParts 0.8・Control 0.8・KernelBlowMiss 0.6・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・BlowPatch 0.4・ClashPush 0.4・FighterStanding 0.4・Cut 0.3
- 種 3 の 33.05 s: **8.5**（破片 1、GC0 0）: Weapons 6.1・SweepRun 4.8・RunCut 4.8・ContactOther 4.5・KernelPrepare 2.5・KernelBlow 2.2・KernelPrepareMiss 2.0・RenderBridges 1.6・Control 1.3・Bepu 1.0・WeaponClash 0.8・BotRead 0.7・ContactClash 0.6・BotPerceive 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・FighterStanding 0.4
- 種 3 の 30.87 s: **8.5**（破片 1、GC0 1）: Weapons 5.5・ContactOther 4.1・SweepRun 3.9・RunCut 3.8・KernelPrepare 2.1・Control 1.8・KernelBlow 1.7・DriveFighter 1.5・ApplyControl 1.5・KernelPrepareMiss 1.5・RenderBridges 1.5・Bepu 1.1・FighterStamina 1.1・Cut 0.5・WeaponClash 0.4・ClashPush 0.4・FighterStanding 0.4
- 種 3 の 33.02 s: **8.4**（破片 1、GC0 0）: Weapons 6.0・SweepRun 4.7・RunCut 4.7・ContactOther 4.3・KernelPrepare 2.5・KernelBlow 2.2・KernelPrepareMiss 2.0・RenderBridges 1.5・Control 1.3・Bepu 1.0・WeaponClash 0.9・ContactClash 0.7・BotRead 0.7・BotPerceive 0.6・DriveFighter 0.5・ApplyControl 0.5・Cut 0.4・FighterStanding 0.3
- 種 3 の 39.07 s: **8.2**（破片 1、GC0 0）: Weapons 5.7・SweepRun 4.4・RunCut 4.4・ContactOther 3.8・KernelBlow 2.6・RenderBridges 1.9・KernelPrepare 1.8・Bepu 1.5・WeaponClash 1.4・KernelPrepareMiss 1.1・ContactClash 1.0・Control 0.9・RenderParts 0.6・DriveFighter 0.6・ApplyControl 0.6・KernelBlowMiss 0.5・FighterStanding 0.4・ClashPush 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 3 の 0.00 s（0 フレーム目）: **85.8**（ボクセル 62.9）
- 種 3 の 0.02 s（1 フレーム目）: **8.5**（ボクセル 7.5）
- 種 3 の 0.03 s（2 フレーム目）: **4.9**（ボクセル 4.8）
- 種 3 の 0.10 s（6 フレーム目）: **4.8**（ボクセル 4.8）
- 種 3 の 5.53 s（332 フレーム目）: **4.8**（ボクセル 3.8）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.5**、p99 3.4

## perf fistpair（2026-12-04 04:30、DESKTOP-2403GU4）

種 3 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 9.2 s。物理 112・判断 78。
チェックサム（計測あり）: 137048379ec4b16a / 計測なし: 137048379ec4b16a（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.39 | 3.16 | 4.53 | 5.01 | 92.05 | 0.0% | 18 / 1 |
| 物理（隠した切り替えを除く） | 3.35 | 3.16 | 4.53 | 4.99 | 9.03 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 92.05 | | | | 92.05 | | |
| 描画の詰め（CPU） | 0.39 | 0.16 | 1.14 | 2.64 | 87.20 | | |
| 　うちボクセル（FillVoxels） | 0.36 | 0.14 | 1.11 | 2.40 | 62.56 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 9 | 9 | 9 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 2.385 | 70.4% | 2.67 | 2.67 | 6.07 |
| 　Perception | 0.073 | 2.2% | 0.08 | 0.08 | 0.53 |
| 　BotRead | 0.101 | 3.0% | 0.16 | 0.16 | 0.73 |
| 　BotPerceive | 0.044 | 1.3% | 0.07 | 0.07 | 0.65 |
| 　BotRead2 | 0.006 | 0.2% | 0.01 | 0.01 | 0.04 |
| 　BotChoose | 0.003 | 0.1% | 0.01 | 0.01 | 0.10 |
| 　BotExecute | 0.005 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　DriveFighter | 2.189 | 64.6% | 2.40 | 2.40 | 5.83 |
| 　ApplyControl | 2.179 | 64.3% | 2.39 | 2.39 | 5.82 |
| 　FighterStamina | 0.089 | 2.6% | 0.24 | 0.24 | 3.63 |
| 　FighterStanding | 1.994 | 58.9% | 2.09 | 2.09 | 5.57 |
| 　FighterDown | 0.045 | 1.3% | 0.00 | 0.00 | 0.13 |
| 　ControlTail | 0.017 | 0.5% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.032 | 0.9% | 0.03 | 0.03 | 0.09 |
| 　Remember | 0.017 | 0.5% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.739 | 21.8% | 0.69 | 0.69 | 1.01 |
| CanvasImpacts | 0.011 | 0.3% | 0.01 | 0.01 | 0.37 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.150 | 4.4% | 2.83 | 2.83 | 7.05 |
| 　MayTouch | 0.024 | 0.7% | 0.03 | 0.03 | 0.11 |
| 　SweepSetup | 0.003 | 0.1% | 0.16 | 0.16 | 0.53 |
| 　SetupRelative | 0.000 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　SetupFar | 0.001 | 0.0% | 0.07 | 0.07 | 0.14 |
| 　SweepRun | 0.039 | 1.1% | 2.46 | 2.46 | 6.53 |
| 　RunCut | 0.039 | 1.1% | 2.46 | 2.46 | 6.50 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.000 | 0.0% | 0.02 | 0.02 | 0.09 |
| 　Cut | 0.000 | 0.0% | 0.01 | 0.01 | 0.17 |
| 　WeaponClash | 0.027 | 0.8% | 1.07 | 1.07 | 2.88 |
| 　ClashAfter | 0.000 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　ClashPush | 0.001 | 0.0% | 0.03 | 0.03 | 0.09 |
| 　ContactOther | 0.026 | 0.8% | 1.63 | 1.63 | 4.02 |
| 　ContactClash | 0.019 | 0.6% | 1.03 | 1.03 | 2.82 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.5% | 0.02 | 0.02 | 1.55 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.040 | 1.2% | 3.71 | 3.71 | 88.98 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostRound | 0.037 | 1.1% | 3.71 | 3.71 | 88.98 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 1.01 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.52 |
| 　RoundBodies | 0.035 | 1.0% | 3.51 | 3.51 | 84.18 |
| 　BodyGrid | 0.018 | 0.5% | 1.83 | 1.83 | 44.03 |
| 　BodyRigid | 0.002 | 0.1% | 0.18 | 0.18 | 4.28 |
| 　BodyParts | 0.004 | 0.1% | 0.44 | 0.44 | 10.65 |
| 　BodyBridges | 0.010 | 0.3% | 1.04 | 1.04 | 25.03 |
| 　RoundArm | 0.001 | 0.0% | 0.11 | 0.11 | 2.76 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　RenderParts | 0.136 | 4.0% | 0.29 | 0.29 | 8.49 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.217 | 6.4% | 1.03 | 1.03 | 50.27 |
| 　KernelPrepare | 0.024 | 0.7% | 1.28 | 1.28 | 3.15 |
| 　KernelPose | 0.000 | 0.0% | 0.02 | 0.02 | 0.04 |
| 　KernelBlow | 0.014 | 0.4% | 1.14 | 1.14 | 3.81 |
| 　FinishReplay | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepareMiss | 0.022 | 0.6% | 1.11 | 1.11 | 2.83 |
| 　KernelBlowMiss | 0.005 | 0.2% | 0.29 | 0.29 | 0.66 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.30 |
| 　CacheDistance | 0.000 | 0.0% | 0.04 | 0.04 | 0.34 |
| 　CacheBeam | 0.000 | 0.0% | 0.02 | 0.02 | 0.24 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.001 | 0.0% | 0.10 | 0.10 | 0.45 |
| 　BlowStep | 0.000 | 0.0% | 0.02 | 0.02 | 0.07 |
| 　BlowFinish | 0.001 | 0.0% | 0.10 | 0.10 | 0.47 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 17.1 | 0.2 / 10.2 | 68% | 0.026 / 1.63 | 61% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 17.4 | 0.1 / 4.8 | 32% | 0.019 / 1.03 | 39% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 3 | 1787 | 29.78 | 92.1 | PostStep 89.0 | gen0 | ラウンド 1→2 |
| 3 | 395 | 6.58 | 9.0 | Weapons 7.0 |  |  |
| 3 | 396 | 6.60 | 8.4 | Weapons 6.3 |  |  |
| 3 | 397 | 6.62 | 8.4 | Weapons 6.3 |  |  |
| 3 | 398 | 6.63 | 8.2 | Weapons 6.3 |  |  |
| 3 | 383 | 6.38 | 7.3 | Control 3.4 |  |  |
| 3 | 382 | 6.37 | 7.0 | Control 3.6 |  |  |
| 3 | 203 | 3.38 | 6.9 | Control 6.1 | gen2 |  |
| 3 | 2033 | 33.88 | 6.9 | Control 5.8 |  |  |
| 3 | 80 | 1.33 | 6.8 | Control 6.0 | gen0 |  |
| 3 | 399 | 6.65 | 6.8 | Weapons 4.8 |  |  |
| 3 | 394 | 6.57 | 6.7 | Weapons 4.7 |  |  |
| 3 | 384 | 6.40 | 6.4 | Control 2.9 |  | 拳 1 |
| 3 | 410 | 6.83 | 6.0 | Weapons 4.2 |  |  |
| 3 | 400 | 6.67 | 5.9 | Weapons 3.8 |  |  |
| 3 | 409 | 6.82 | 5.8 | Weapons 4.0 |  |  |
| 3 | 401 | 6.68 | 5.4 | Weapons 3.4 |  |  |
| 3 | 43 | 0.72 | 5.2 | Control 4.4 |  |  |
| 3 | 393 | 6.55 | 5.2 | Weapons 3.2 |  |  |
| 3 | 42 | 0.70 | 5.1 | Control 4.2 |  |  |
| 3 | 2045 | 34.08 | 5.1 | Control 4.2 | gen0 |  |
| 3 | 381 | 6.35 | 5.0 | Control 3.2 |  |  |
| 3 | 58 | 0.97 | 5.0 | Control 4.2 |  |  |
| 3 | 411 | 6.85 | 5.0 | Weapons 3.3 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 15、Candidates 250 / 13998、ScanSamples 1 / 49、ChunksTested 1 / 73、BridgeCells 0 / 0、FilledRebuildCells 4 / 416、BeamRebuildCells 5 / 476、DistanceRebuildCells 13 / 1231、ChunksCleared 0 / 9、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 10、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 5、CallsSelf 0 / 0、CallsOther 16 / 17、CallsRepass 0 / 0、CallsClash 16 / 17、SweepSamples 1 / 37、RunSamples 0 / 2

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 3 の 29.78 s: **92.1**（破片 0、GC0 1）: PostStep 89.0・PostRound 89.0・RoundBodies 84.2・BodyGrid 44.0・BodyBridges 25.0・BodyParts 10.6・RenderBridges 7.6・BodyRigid 4.3・RoundArm 2.8・Control 2.1・DriveFighter 1.9・ApplyControl 1.9・FighterStanding 1.6・RenderParts 1.0・RoundWorld 1.0・Bepu 0.8・RoundSpawn 0.5・CacheDistance 0.3・CacheFilled 0.3
- 種 3 の 6.58 s: **9.0**（破片 0、GC0 0）: Weapons 7.0・SweepRun 6.5・RunCut 6.5・ContactOther 4.0・KernelBlow 3.8・WeaponClash 2.9・ContactClash 2.8・KernelPrepare 2.6・KernelPrepareMiss 2.1・Control 1.2・RenderBridges 1.0・DriveFighter 0.9・ApplyControl 0.9・FighterStanding 0.7・Bepu 0.7・RenderParts 0.5・BlowFinish 0.5・BlowPatch 0.5・KernelBlowMiss 0.3
- 種 3 の 6.60 s: **8.4**（破片 0、GC0 0）: Weapons 6.3・SweepRun 5.8・RunCut 5.8・ContactOther 3.9・KernelPrepare 3.1・KernelBlow 2.6・KernelPrepareMiss 2.6・WeaponClash 2.3・ContactClash 2.3・Control 1.3・RenderBridges 1.0・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・Bepu 0.7・RenderParts 0.5・KernelBlowMiss 0.4・BlowFinish 0.4・BlowPatch 0.3
- 種 3 の 6.62 s: **8.4**（破片 0、GC0 0）: Weapons 6.3・SweepRun 5.7・RunCut 5.7・ContactOther 3.5・KernelBlow 3.0・KernelPrepare 2.7・WeaponClash 2.7・ContactClash 2.6・KernelPrepareMiss 2.2・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・RenderBridges 0.8・Bepu 0.8・KernelBlowMiss 0.5・BlowPatch 0.4
- 種 3 の 6.63 s: **8.2**（破片 0、GC0 0）: Weapons 6.3・SweepRun 5.7・RunCut 5.7・ContactOther 4.0・KernelBlow 3.2・KernelPrepare 2.5・WeaponClash 2.2・KernelPrepareMiss 2.1・ContactClash 2.1・Control 1.1・DriveFighter 0.9・ApplyControl 0.8・RenderBridges 0.8・Bepu 0.7・FighterStanding 0.7・KernelBlowMiss 0.5・RenderParts 0.5
- 種 3 の 6.38 s: **7.3**（破片 0、GC0 0）: Control 3.4・DriveFighter 3.2・ApplyControl 3.2・Weapons 3.1・FighterStanding 3.0・SweepRun 2.7・RunCut 2.7・WeaponClash 2.4・ContactClash 2.3・KernelBlow 1.8・RenderBridges 1.1・KernelPrepare 0.9・Bepu 0.7・KernelPrepareMiss 0.6・ContactOther 0.5
- 種 3 の 6.37 s: **7.0**（破片 0、GC0 0）: Control 3.6・DriveFighter 3.3・ApplyControl 3.3・FighterStanding 3.1・Weapons 2.7・SweepRun 2.2・RunCut 2.2・WeaponClash 1.9・ContactClash 1.8・KernelPrepare 1.2・KernelPrepareMiss 1.1・RenderBridges 1.0・KernelBlow 1.0・Bepu 0.7・ContactOther 0.6・KernelBlowMiss 0.5
- 種 3 の 3.38 s: **6.9**（破片 0、GC0 2）: Control 6.1・DriveFighter 5.8・ApplyControl 5.8・FighterStamina 3.6・FighterStanding 2.1・Bepu 0.6
- 種 3 の 33.88 s: **6.9**（破片 0、GC0 0）: Control 5.8・DriveFighter 5.5・ApplyControl 5.5・FighterStanding 5.3・Bepu 0.8
- 種 3 の 1.33 s: **6.8**（破片 0、GC0 1）: Control 6.0・DriveFighter 5.7・ApplyControl 5.7・FighterStanding 5.6・Bepu 0.7

描画の詰めの重いフレームの上位 5（ms）:

- 種 3 の 0.00 s（0 フレーム目）: **87.2**（ボクセル 62.6）
- 種 3 の 29.78 s（1787 フレーム目）: **9.4**（ボクセル 8.8）
- 種 3 の 0.02 s（1 フレーム目）: **6.5**（ボクセル 5.6）
- 種 3 の 29.92 s（1795 フレーム目）: **5.2**（ボクセル 5.1）
- 種 3 の 7.25 s（435 フレーム目）: **5.0**（ボクセル 1.8）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **9.4**、p99 2.4

