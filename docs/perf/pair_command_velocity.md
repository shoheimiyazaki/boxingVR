## perf fist（2026-12-04 07:07、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 13.1 s。物理 112・判断 78。
チェックサム（計測あり）: b0e0430e2c62c42c / 計測なし: b0e0430e2c62c42c（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.59 | 3.01 | 7.13 | 8.96 | 11.34 | 0.0% | 14 / 1 |
| 描画の詰め（CPU） | 1.82 | 1.74 | 2.65 | 3.44 | 85.23 | | |
| 　うちボクセル（FillVoxels） | 1.79 | 1.72 | 2.62 | 3.42 | 62.16 | | |
| 飛んでいる破片の数（描画の粒） | 20 | 14 | 63 | 64 | 71 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.727 | 20.2% | 0.90 | 0.90 | 2.11 |
| 　Perception | 0.124 | 3.5% | 0.21 | 0.21 | 0.80 |
| 　BotRead | 0.110 | 3.1% | 0.18 | 0.18 | 0.83 |
| 　BotPerceive | 0.044 | 1.2% | 0.12 | 0.12 | 0.73 |
| 　BotRead2 | 0.012 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.011 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.474 | 13.2% | 0.49 | 0.49 | 1.87 |
| 　ApplyControl | 0.464 | 12.9% | 0.48 | 0.48 | 1.85 |
| 　FighterStamina | 0.075 | 2.1% | 0.08 | 0.08 | 1.45 |
| 　FighterStanding | 0.339 | 9.4% | 0.35 | 0.35 | 0.45 |
| 　ControlTail | 0.016 | 0.4% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.033 | 0.9% | 0.03 | 0.03 | 0.10 |
| 　Remember | 0.019 | 0.5% | 0.02 | 0.02 | 0.07 |
| Bepu | 0.859 | 23.9% | 1.05 | 1.05 | 1.54 |
| CanvasImpacts | 0.012 | 0.3% | 0.01 | 0.01 | 0.03 |
| FistHits | 0.004 | 0.1% | 0.01 | 0.01 | 0.06 |
| Weapons | 1.914 | 53.3% | 7.74 | 7.74 | 9.48 |
| 　MayTouch | 0.027 | 0.7% | 0.04 | 0.04 | 0.08 |
| 　SweepSetup | 0.107 | 3.0% | 0.54 | 0.54 | 4.62 |
| 　SetupRelative | 0.017 | 0.5% | 0.05 | 0.05 | 0.10 |
| 　SetupFar | 0.054 | 1.5% | 0.21 | 0.21 | 0.28 |
| 　SweepRun | 1.157 | 32.2% | 5.83 | 5.83 | 7.81 |
| 　RunCut | 1.152 | 32.1% | 5.80 | 5.80 | 7.79 |
| 　RunMass | 0.001 | 0.0% | 0.01 | 0.01 | 0.23 |
| 　Bend | 0.005 | 0.1% | 0.05 | 0.05 | 0.14 |
| 　Cut | 0.040 | 1.1% | 0.28 | 0.28 | 0.94 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　WeaponClash | 0.415 | 11.6% | 1.52 | 1.52 | 6.04 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.182 | 5.1% | 0.52 | 0.52 | 0.81 |
| 　ContactOther | 1.062 | 29.6% | 5.47 | 5.47 | 7.64 |
| 　ContactClash | 0.223 | 6.2% | 0.98 | 0.98 | 5.27 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.016 | 0.5% | 0.03 | 0.03 | 1.50 |
| After | 0.009 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.009 | 0.2% | 0.02 | 0.02 | 0.06 |
| 　PostDebris | 0.006 | 0.2% | 0.01 | 0.01 | 0.06 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.353 | 9.8% | 0.67 | 0.67 | 8.35 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 1.424 | 39.6% | 1.56 | 1.56 | 50.03 |
| 　KernelPrepare | 0.757 | 21.1% | 3.43 | 3.43 | 5.18 |
| 　KernelPose | 0.004 | 0.1% | 0.02 | 0.02 | 0.03 |
| 　KernelBlow | 0.384 | 10.7% | 2.33 | 2.33 | 4.97 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.05 |
| 　KernelPrepareMiss | 0.669 | 18.6% | 2.90 | 2.90 | 4.61 |
| 　KernelBlowMiss | 0.094 | 2.6% | 0.44 | 0.44 | 1.48 |
| 　CacheFilled | 0.000 | 0.0% | 0.00 | 0.00 | 0.08 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.01 | 0.90 |
| 　CacheBeam | 0.001 | 0.0% | 0.01 | 0.01 | 0.12 |
| 　BlowOverlap | 0.002 | 0.1% | 0.05 | 0.05 | 0.64 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.028 | 0.8% | 0.22 | 0.22 | 1.33 |
| 　BlowStep | 0.004 | 0.1% | 0.03 | 0.03 | 0.20 |
| 　BlowFinish | 0.024 | 0.7% | 0.15 | 0.15 | 0.32 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 17.3 / 25.2 | 10.2 / 47.2 | 86% | 1.062 / 5.47 | 85% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.4 / 17.2 | 1.9 / 8.0 | 14% | 0.223 / 0.98 | 15% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1096 | 18.27 | 11.3 | Weapons 9.5 |  | 落ちた破片 1 |
| 1 | 1053 | 17.55 | 11.3 | Weapons 8.6 |  | 拳 1 ・ 削り 2 ・ セル 5 ・ 落ちた破片 1 |
| 1 | 1094 | 18.23 | 11.3 | Weapons 9.2 |  |  |
| 1 | 108 | 1.80 | 11.2 | Weapons 9.3 | gen0 |  |
| 1 | 1095 | 18.25 | 11.0 | Weapons 9.0 |  |  |
| 1 | 1092 | 18.20 | 10.4 | Weapons 8.4 |  | 落ちた破片 2 |
| 1 | 1097 | 18.28 | 10.3 | Weapons 8.4 |  |  |
| 1 | 155 | 2.58 | 10.2 | Weapons 7.6 |  | 拳 1 |
| 1 | 1492 | 24.87 | 10.0 | Weapons 7.6 |  | 拳 2 ・ 削り 3 ・ セル 7 |
| 1 | 1524 | 25.40 | 9.8 | Weapons 7.2 |  | 拳 1 |
| 1 | 1098 | 18.30 | 9.6 | Weapons 7.7 |  | 落ちた破片 2 |
| 1 | 1093 | 18.22 | 9.5 | Weapons 7.6 |  |  |
| 1 | 1102 | 18.37 | 9.5 | Weapons 7.6 |  | 落ちた破片 2 |
| 1 | 1101 | 18.35 | 9.4 | Weapons 7.5 |  | 落ちた破片 1 |
| 1 | 1103 | 18.38 | 9.3 | Weapons 7.4 |  | 落ちた破片 2 |
| 1 | 1054 | 17.57 | 9.3 | Weapons 6.4 |  | 削り 1 ・ セル 3 ・ 落ちた破片 1 |
| 1 | 1733 | 28.88 | 9.1 | Weapons 7.2 |  | 拳 1 |
| 1 | 110 | 1.83 | 9.1 | Weapons 6.8 |  |  |
| 1 | 1100 | 18.33 | 9.0 | Weapons 7.2 |  | 落ちた破片 1 |
| 1 | 1479 | 24.65 | 9.0 | Weapons 6.4 |  |  |
| 1 | 1109 | 18.48 | 9.0 | Weapons 7.4 |  | 落ちた破片 4 |
| 1 | 1099 | 18.32 | 9.0 | Weapons 7.1 |  | 落ちた破片 1 |
| 1 | 1107 | 18.45 | 9.0 | Weapons 7.3 |  | 落ちた破片 4 |
| 1 | 1735 | 28.92 | 9.0 | Weapons 7.1 |  | 落ちた破片 2 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 55、Candidates 11134 / 50278、ScanSamples 57 / 257、ChunksTested 99 / 481、BridgeCells 0 / 0、FilledRebuildCells 5 / 0、BeamRebuildCells 7 / 209、DistanceRebuildCells 79 / 519、ChunksCleared 23 / 107、NearSweepsSelf 0 / 0、NearSweepsOther 10 / 47、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 8、CallsSelf 0 / 0、CallsOther 17 / 25、CallsRepass 0 / 0、CallsClash 16 / 17、SweepSamples 50 / 244、RunSamples 2 / 15

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 18.27 s: **11.3**（破片 0、GC0 0）: Weapons 9.5・SweepRun 7.8・RunCut 7.8・ContactOther 7.6・KernelPrepare 5.1・KernelPrepareMiss 4.6・KernelBlow 2.7・WeaponClash 1.2・RenderBridges 1.1・Bepu 1.0・Control 0.7・ContactClash 0.7・RenderParts 0.7・ClashPush 0.5・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.3
- 種 1 の 17.55 s: **11.3**（破片 0、GC0 0）: Weapons 8.6・SweepRun 7.0・ContactOther 7.0・RunCut 7.0・KernelBlow 5.0・KernelPrepare 1.9・RenderBridges 1.9・KernelPrepareMiss 1.6・Bepu 1.5・KernelBlowMiss 1.5・RenderParts 1.4・BlowPatch 1.3・Control 1.1・WeaponClash 0.7・BlowOverlap 0.6・DriveFighter 0.5・ApplyControl 0.5・BotRead 0.4・ContactClash 0.4・Cut 0.4・BotPerceive 0.4・FighterStanding 0.4・ClashPush 0.3
- 種 1 の 18.23 s: **11.3**（破片 0、GC0 0）: Weapons 9.2・ContactOther 7.5・SweepRun 7.5・RunCut 7.5・KernelPrepare 4.6・KernelPrepareMiss 3.9・KernelBlow 2.8・RenderBridges 1.3・Bepu 1.0・Control 1.0・WeaponClash 0.8・RenderParts 0.6・DriveFighter 0.5・ApplyControl 0.5・ContactClash 0.5・SweepSetup 0.4・KernelBlowMiss 0.4・ClashPush 0.4・Cut 0.4・FighterStanding 0.3
- 種 1 の 1.80 s: **11.2**（破片 0、GC0 1）: Weapons 9.3・WeaponClash 6.0・ContactClash 5.3・SweepSetup 4.6・SweepRun 3.1・RunCut 3.1・ContactOther 2.6・RenderBridges 1.9・KernelPrepare 1.9・KernelPrepareMiss 1.5・KernelBlow 1.2・Bepu 1.0・Control 0.8・ClashPush 0.7・RenderParts 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 18.25 s: **11.0**（破片 0、GC0 0）: Weapons 9.0・SweepRun 7.2・RunCut 7.2・ContactOther 7.0・KernelPrepare 5.2・KernelPrepareMiss 4.6・KernelBlow 2.0・RenderBridges 1.5・WeaponClash 1.3・Bepu 1.0・Control 0.8・ContactClash 0.7・RenderParts 0.6・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・KernelBlowMiss 0.5・SweepSetup 0.4・FighterStanding 0.4
- 種 1 の 18.20 s: **10.4**（破片 0、GC0 0）: Weapons 8.4・ContactOther 6.9・SweepRun 6.7・RunCut 6.7・KernelPrepare 4.2・KernelPrepareMiss 3.7・KernelBlow 2.4・RenderBridges 1.4・Bepu 1.1・WeaponClash 0.9・Control 0.8・ClashPush 0.5・DriveFighter 0.5・ApplyControl 0.5・KernelBlowMiss 0.5・SweepSetup 0.4・ContactClash 0.4・FighterStanding 0.3
- 種 1 の 18.28 s: **10.3**（破片 0、GC0 0）: Weapons 8.4・SweepRun 6.8・RunCut 6.8・ContactOther 6.6・KernelPrepare 4.6・KernelPrepareMiss 4.1・KernelBlow 2.2・RenderBridges 1.7・WeaponClash 1.3・Bepu 1.0・RenderParts 1.0・Control 0.8・ContactClash 0.8・ClashPush 0.5・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・SweepSetup 0.4・FighterStanding 0.3
- 種 1 の 2.58 s: **10.2**（破片 0、GC0 0）: Weapons 7.6・SweepRun 5.4・RunCut 5.4・ContactOther 5.0・KernelBlow 4.1・RenderBridges 1.7・Control 1.5・KernelPrepare 1.2・WeaponClash 1.1・Bepu 1.0・Cut 0.9・RenderParts 0.9・BotRead 0.8・ContactClash 0.8・BotPerceive 0.7・DriveFighter 0.5・ApplyControl 0.5・ClashPush 0.4・KernelPrepareMiss 0.4・FighterStanding 0.3・BlowFinish 0.3
- 種 1 の 24.87 s: **10.0**（破片 0、GC0 0）: Weapons 7.6・ContactOther 5.9・SweepRun 5.8・RunCut 5.6・KernelBlow 3.2・RenderBridges 2.4・KernelPrepare 2.3・KernelPrepareMiss 1.7・Bepu 1.3・RenderParts 1.1・Control 0.8・WeaponClash 0.6・KernelBlowMiss 0.5・DriveFighter 0.5・ApplyControl 0.5・Cut 0.5・BlowPatch 0.4・FighterStanding 0.4・ClashPush 0.3・SweepSetup 0.3
- 種 1 の 25.40 s: **9.8**（破片 0、GC0 0）: Weapons 7.2・SweepRun 5.1・RunCut 5.1・ContactOther 4.2・KernelBlow 3.0・KernelPrepare 2.0・WeaponClash 2.0・RenderBridges 1.8・Control 1.4・KernelPrepareMiss 1.3・ContactClash 1.3・Bepu 1.0・Perception 0.8・RenderParts 0.7・ClashPush 0.7・Cut 0.6・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **85.2**（ボクセル 62.2）
- 種 1 の 0.02 s（1 フレーム目）: **8.6**（ボクセル 7.6）
- 種 1 の 0.03 s（2 フレーム目）: **4.8**（ボクセル 4.8）
- 種 1 の 0.15 s（9 フレーム目）: **4.8**（ボクセル 4.7）
- 種 1 の 0.18 s（11 フレーム目）: **4.7**（ボクセル 4.7）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.6**、p99 3.4

## perf fistpair（2026-12-04 07:07、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 6.6 s。物理 112・判断 78。
チェックサム（計測あり）: 45caaab89a1d30b3 / 計測なし: 45caaab89a1d30b3（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.06 | 1.69 | 4.19 | 5.86 | 90.27 | 0.0% | 15 / 1 |
| 物理（隠した切り替えを除く） | 2.02 | 1.69 | 4.17 | 5.85 | 7.81 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 90.27 | | | | 90.27 | | |
| 描画の詰め（CPU） | 0.65 | 0.34 | 1.88 | 2.63 | 87.27 | | |
| 　うちボクセル（FillVoxels） | 0.62 | 0.32 | 1.85 | 2.55 | 63.63 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 9 | 9 | 9 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.821 | 39.8% | 1.68 | 1.68 | 6.76 |
| 　Perception | 0.071 | 3.4% | 0.09 | 0.09 | 0.54 |
| 　BotRead | 0.086 | 4.2% | 0.18 | 0.18 | 2.53 |
| 　BotPerceive | 0.039 | 1.9% | 0.08 | 0.08 | 2.44 |
| 　BotRead2 | 0.004 | 0.2% | 0.01 | 0.01 | 0.04 |
| 　BotChoose | 0.002 | 0.1% | 0.01 | 0.01 | 0.07 |
| 　BotExecute | 0.004 | 0.2% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.646 | 31.3% | 1.40 | 1.40 | 6.51 |
| 　ApplyControl | 0.636 | 30.9% | 1.38 | 1.38 | 6.50 |
| 　FighterStamina | 0.082 | 4.0% | 0.09 | 0.09 | 1.07 |
| 　FighterStanding | 0.413 | 20.0% | 1.23 | 1.23 | 6.36 |
| 　Locomotion | 0.299 | 14.5% | 0.96 | 0.96 | 6.09 |
| 　PairLimbRows | 0.007 | 0.3% | 0.01 | 0.01 | 0.04 |
| 　PairSolve | 0.075 | 3.7% | 0.15 | 0.15 | 0.60 |
| 　DownBearing | 0.018 | 0.9% | 0.05 | 0.05 | 0.72 |
| 　FighterDown | 0.094 | 4.6% | 0.01 | 0.01 | 0.28 |
| 　ControlTail | 0.015 | 0.7% | 0.02 | 0.02 | 0.07 |
| PreBepu | 0.030 | 1.5% | 0.03 | 0.03 | 0.10 |
| 　Remember | 0.017 | 0.8% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.787 | 38.2% | 0.76 | 0.76 | 1.06 |
| CanvasImpacts | 0.013 | 0.6% | 0.02 | 0.02 | 0.43 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.05 |
| Weapons | 0.337 | 16.4% | 3.62 | 3.62 | 4.96 |
| 　MayTouch | 0.024 | 1.2% | 0.03 | 0.03 | 0.35 |
| 　SweepSetup | 0.021 | 1.0% | 0.24 | 0.24 | 0.95 |
| 　SetupRelative | 0.004 | 0.2% | 0.03 | 0.03 | 0.05 |
| 　SetupFar | 0.010 | 0.5% | 0.12 | 0.12 | 0.20 |
| 　SweepRun | 0.199 | 9.7% | 3.15 | 3.15 | 4.39 |
| 　RunCut | 0.199 | 9.6% | 3.14 | 3.14 | 4.38 |
| 　Bend | 0.001 | 0.0% | 0.01 | 0.01 | 0.27 |
| 　Cut | 0.001 | 0.1% | 0.02 | 0.02 | 0.26 |
| 　WeaponClash | 0.068 | 3.3% | 0.59 | 0.59 | 2.17 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.005 | 0.2% | 0.04 | 0.04 | 0.07 |
| 　ContactOther | 0.170 | 8.2% | 2.89 | 2.89 | 4.21 |
| 　ContactClash | 0.057 | 2.8% | 0.54 | 0.54 | 2.09 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| Kicks | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.8% | 0.02 | 0.02 | 1.60 |
| After | 0.007 | 0.3% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.040 | 1.9% | 3.70 | 3.70 | 88.69 |
| 　PostDebris | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.037 | 1.8% | 3.70 | 3.70 | 88.69 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 1.00 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.44 |
| 　RoundBodies | 0.035 | 1.7% | 3.50 | 3.50 | 83.92 |
| 　BodyGrid | 0.019 | 0.9% | 1.91 | 1.91 | 45.78 |
| 　BodyRigid | 0.002 | 0.1% | 0.17 | 0.17 | 4.17 |
| 　BodyParts | 0.004 | 0.2% | 0.43 | 0.43 | 10.36 |
| 　BodyBridges | 0.010 | 0.5% | 0.98 | 0.98 | 23.46 |
| 　RoundArm | 0.001 | 0.1% | 0.12 | 0.12 | 2.78 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.16 |
| 　RenderParts | 0.177 | 8.6% | 0.48 | 0.48 | 8.65 |
| 　RenderBridges | 0.432 | 20.9% | 1.61 | 1.61 | 51.08 |
| 　KernelPrepare | 0.149 | 7.2% | 2.17 | 2.17 | 3.87 |
| 　KernelPose | 0.001 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelBlow | 0.048 | 2.3% | 0.94 | 0.94 | 1.98 |
| 　KernelPrepareMiss | 0.139 | 6.8% | 2.02 | 2.02 | 3.81 |
| 　KernelBlowMiss | 0.015 | 0.7% | 0.24 | 0.24 | 0.47 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　CacheDistance | 0.001 | 0.1% | 0.04 | 0.04 | 0.67 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.25 |
| 　BlowPatch | 0.003 | 0.1% | 0.05 | 0.05 | 0.21 |
| 　BlowStep | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　BlowFinish | 0.002 | 0.1% | 0.05 | 0.05 | 0.16 |
| （枠の外） | 0.004 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.1 / 18.8 | 1.7 / 26.8 | 81% | 0.170 / 2.89 | 84% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.1 / 16.3 | 0.6 / 6.4 | 19% | 0.057 / 0.54 | 16% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1772 | 29.53 | 90.3 | PostStep 88.7 | gen0 | ラウンド 1→2 |
| 1 | 190 | 3.17 | 7.8 | Control 5.0 | gen2 |  |
| 1 | 1804 | 30.07 | 7.6 | Control 6.8 | gen0 |  |
| 1 | 193 | 3.22 | 6.8 | Weapons 5.0 |  |  |
| 1 | 343 | 5.72 | 6.7 | Weapons 4.6 |  |  |
| 1 | 392 | 6.53 | 6.7 | Weapons 4.8 |  |  |
| 1 | 410 | 6.83 | 6.7 | Weapons 3.8 |  |  |
| 1 | 194 | 3.23 | 6.7 | Weapons 4.9 |  |  |
| 1 | 195 | 3.25 | 6.6 | Weapons 4.8 |  |  |
| 1 | 411 | 6.85 | 6.4 | Weapons 3.5 |  |  |
| 1 | 389 | 6.48 | 6.4 | Weapons 4.3 | gen0 | 拳 1 |
| 1 | 344 | 5.73 | 6.2 | Weapons 3.9 |  |  |
| 1 | 364 | 6.07 | 6.2 | Weapons 4.0 |  |  |
| 1 | 396 | 6.60 | 6.1 | Weapons 4.2 |  |  |
| 1 | 414 | 6.90 | 6.1 | Weapons 3.9 |  |  |
| 1 | 391 | 6.52 | 6.0 | Weapons 4.1 |  |  |
| 1 | 362 | 6.03 | 6.0 | Weapons 3.9 |  |  |
| 1 | 400 | 6.67 | 6.0 | Weapons 3.5 |  |  |
| 1 | 393 | 6.55 | 5.9 | Weapons 4.0 |  |  |
| 1 | 187 | 3.12 | 5.9 | Control 2.8 |  |  |
| 1 | 397 | 6.62 | 5.9 | Weapons 3.8 |  |  |
| 1 | 390 | 6.50 | 5.9 | Weapons 4.0 |  |  |
| 1 | 356 | 5.93 | 5.9 | Weapons 3.9 |  | 拳 1 |
| 1 | 345 | 5.75 | 5.9 | Weapons 3.6 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 2 / 33、Candidates 1981 / 30652、ScanSamples 8 / 120、ChunksTested 14 / 236、BridgeCells 0 / 0、FilledRebuildCells 4 / 416、BeamRebuildCells 11 / 467、DistanceRebuildCells 42 / 1267、ChunksCleared 3 / 48、NearSweepsSelf 0 / 0、NearSweepsOther 2 / 27、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 6、CallsSelf 0 / 0、CallsOther 16 / 19、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 6 / 91、RunSamples 0 / 3

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 29.53 s: **90.3**（破片 0、GC0 1）: PostStep 88.7・PostRound 88.7・RoundBodies 83.9・BodyGrid 45.8・BodyBridges 23.5・BodyParts 10.4・RenderBridges 7.0・BodyRigid 4.2・RoundArm 2.8・RoundWorld 1.0・RenderParts 1.0・Bepu 0.9・Control 0.5・RoundSpawn 0.4・CacheFilled 0.3・CacheDistance 0.3
- 種 1 の 3.17 s: **7.8**（破片 0、GC0 2）: Control 5.0・DriveFighter 4.8・ApplyControl 4.8・FighterStanding 4.6・Locomotion 4.3・Weapons 2.0・SweepRun 1.5・RunCut 1.5・KernelPrepare 1.4・KernelPrepareMiss 1.4・ContactOther 1.3・RenderBridges 1.2・Bepu 0.7・RenderParts 0.5・WeaponClash 0.5・ContactClash 0.4
- 種 1 の 30.07 s: **7.6**（破片 0、GC0 1）: Control 6.8・DriveFighter 6.5・ApplyControl 6.5・FighterStanding 6.4・Locomotion 6.1・Bepu 0.6・RenderBridges 0.4
- 種 1 の 3.22 s: **6.8**（破片 0、GC0 0）: Weapons 5.0・SweepRun 3.8・RunCut 3.7・ContactOther 3.5・KernelPrepare 3.4・KernelPrepareMiss 3.1・RenderBridges 1.5・WeaponClash 1.4・ContactClash 1.3・Control 1.1・SweepSetup 1.0・DriveFighter 0.8・ApplyControl 0.8・Bepu 0.7・CacheDistance 0.7・FighterStanding 0.7・RenderParts 0.5・Locomotion 0.4・KernelBlow 0.3
- 種 1 の 5.72 s: **6.7**（破片 0、GC0 0）: Weapons 4.6・SweepRun 4.1・RunCut 4.0・KernelPrepare 3.3・ContactOther 3.2・KernelPrepareMiss 3.1・Control 1.4・WeaponClash 1.3・ContactClash 1.2・DriveFighter 1.1・ApplyControl 1.1・RenderBridges 1.1・FighterStanding 0.9・KernelBlow 0.7・Bepu 0.7・Locomotion 0.7・RenderParts 0.6・KernelBlowMiss 0.3
- 種 1 の 6.53 s: **6.7**（破片 0、GC0 0）: Weapons 4.8・SweepRun 4.3・RunCut 4.3・ContactOther 4.2・KernelPrepare 2.3・KernelPrepareMiss 2.2・KernelBlow 2.0・RenderBridges 1.7・Control 1.1・Bepu 0.8・DriveFighter 0.8・ApplyControl 0.8・FighterStanding 0.6・RenderParts 0.6・WeaponClash 0.4・KernelBlowMiss 0.4・ContactClash 0.4・Locomotion 0.4
- 種 1 の 6.83 s: **6.7**（破片 0、GC0 0）: Weapons 3.8・ContactOther 3.6・SweepRun 3.4・RunCut 3.3・Control 2.2・DriveFighter 1.9・ApplyControl 1.9・KernelBlow 1.9・RenderBridges 1.8・FighterStanding 1.8・Locomotion 1.5・KernelPrepare 1.5・KernelPrepareMiss 1.1・Bepu 0.7
- 種 1 の 3.23 s: **6.7**（破片 0、GC0 0）: Weapons 4.9・SweepRun 4.4・RunCut 4.4・KernelPrepare 3.9・KernelPrepareMiss 3.8・ContactOther 3.5・WeaponClash 1.3・ContactClash 1.2・RenderBridges 1.1・Control 1.0・DriveFighter 0.8・ApplyControl 0.8・Bepu 0.7・FighterStanding 0.6・KernelBlow 0.5・Locomotion 0.4・KernelBlowMiss 0.3・SweepSetup 0.3
- 種 1 の 3.25 s: **6.6**（破片 0、GC0 0）: Weapons 4.8・SweepRun 4.3・RunCut 4.2・KernelPrepare 3.7・KernelPrepareMiss 3.7・ContactOther 3.2・WeaponClash 1.5・ContactClash 1.4・RenderBridges 1.1・Control 1.1・DriveFighter 0.8・ApplyControl 0.8・Bepu 0.7・FighterStanding 0.6・KernelBlow 0.5・Locomotion 0.4・SweepSetup 0.3
- 種 1 の 6.85 s: **6.4**（破片 0、GC0 0）: Weapons 3.5・ContactOther 3.3・SweepRun 3.1・RunCut 3.1・Control 2.0・DriveFighter 1.7・ApplyControl 1.7・KernelBlow 1.7・FighterStanding 1.6・KernelPrepare 1.4・RenderBridges 1.4・Locomotion 1.3・KernelPrepareMiss 1.2・Bepu 0.8・RenderParts 0.6・PairSolve 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **87.3**（ボクセル 63.6）
- 種 1 の 29.53 s（1772 フレーム目）: **8.9**（ボクセル 8.3）
- 種 1 の 0.02 s（1 フレーム目）: **6.4**（ボクセル 5.5）
- 種 1 の 33.83 s（2030 フレーム目）: **4.9**（ボクセル 2.3）
- 種 1 の 0.10 s（6 フレーム目）: **3.5**（ボクセル 3.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.9**、p99 2.6

## perf fistpair（2026-12-04 07:07、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.1 s。物理 112・判断 78。
チェックサム（計測あり）: bd3ccfe9462a19ef / 計測なし: bd3ccfe9462a19ef（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.11 | 1.70 | 4.17 | 5.44 | 91.03 | 0.0% | 15 / 1 |
| 物理（隠した切り替えを除く） | 2.07 | 1.70 | 4.16 | 5.43 | 8.37 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 91.03 | | | | 91.03 | | |
| 描画の詰め（CPU） | 0.80 | 0.47 | 2.28 | 3.99 | 85.35 | | |
| 　うちボクセル（FillVoxels） | 0.77 | 0.45 | 2.23 | 3.93 | 62.23 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 5 | 5 | 5 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.775 | 36.7% | 1.66 | 1.66 | 5.26 |
| 　Perception | 0.070 | 3.3% | 0.10 | 0.10 | 0.51 |
| 　BotRead | 0.084 | 4.0% | 0.16 | 0.16 | 1.09 |
| 　BotPerceive | 0.037 | 1.8% | 0.07 | 0.07 | 1.03 |
| 　BotRead2 | 0.004 | 0.2% | 0.01 | 0.01 | 0.06 |
| 　BotChoose | 0.002 | 0.1% | 0.01 | 0.01 | 0.17 |
| 　BotExecute | 0.004 | 0.2% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.603 | 28.6% | 1.38 | 1.38 | 4.97 |
| 　ApplyControl | 0.594 | 28.1% | 1.37 | 1.37 | 4.94 |
| 　FighterStamina | 0.080 | 3.8% | 0.09 | 0.09 | 1.05 |
| 　FighterStanding | 0.371 | 17.6% | 1.21 | 1.21 | 4.61 |
| 　Locomotion | 0.264 | 12.5% | 0.93 | 0.93 | 4.30 |
| 　PairLimbRows | 0.006 | 0.3% | 0.02 | 0.02 | 0.03 |
| 　PairSolve | 0.066 | 3.1% | 0.20 | 0.20 | 0.47 |
| 　DownBearing | 0.017 | 0.8% | 0.05 | 0.05 | 0.77 |
| 　FighterDown | 0.097 | 4.6% | 0.01 | 0.01 | 0.21 |
| 　ControlTail | 0.015 | 0.7% | 0.02 | 0.02 | 0.06 |
| PreBepu | 0.031 | 1.5% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.018 | 0.8% | 0.02 | 0.02 | 0.07 |
| Bepu | 0.875 | 41.5% | 0.78 | 0.78 | 1.24 |
| CanvasImpacts | 0.014 | 0.7% | 0.01 | 0.01 | 2.22 |
| FistHits | 0.002 | 0.1% | 0.01 | 0.01 | 0.05 |
| Weapons | 0.343 | 16.3% | 3.25 | 3.25 | 4.24 |
| 　MayTouch | 0.024 | 1.1% | 0.03 | 0.03 | 0.09 |
| 　SweepSetup | 0.024 | 1.1% | 0.26 | 0.26 | 0.89 |
| 　SetupRelative | 0.004 | 0.2% | 0.04 | 0.04 | 0.06 |
| 　SetupFar | 0.011 | 0.5% | 0.12 | 0.12 | 0.17 |
| 　SweepRun | 0.201 | 9.5% | 2.74 | 2.74 | 3.69 |
| 　RunCut | 0.200 | 9.5% | 2.73 | 2.73 | 3.68 |
| 　Bend | 0.001 | 0.0% | 0.02 | 0.02 | 0.26 |
| 　Cut | 0.001 | 0.0% | 0.01 | 0.01 | 0.24 |
| 　WeaponClash | 0.069 | 3.3% | 0.73 | 0.73 | 1.64 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　ClashPush | 0.004 | 0.2% | 0.05 | 0.05 | 0.07 |
| 　ContactOther | 0.174 | 8.3% | 2.38 | 2.38 | 4.01 |
| 　ContactClash | 0.058 | 2.7% | 0.67 | 0.67 | 1.55 |
| Kicks | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.7% | 0.02 | 0.02 | 1.51 |
| After | 0.006 | 0.3% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.040 | 1.9% | 3.73 | 3.73 | 89.44 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.038 | 1.8% | 3.73 | 3.73 | 89.44 |
| 　RoundWorld | 0.000 | 0.0% | 0.04 | 0.04 | 0.95 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.44 |
| 　RoundBodies | 0.035 | 1.7% | 3.53 | 3.53 | 84.84 |
| 　BodyGrid | 0.020 | 0.9% | 1.97 | 1.97 | 47.31 |
| 　BodyRigid | 0.002 | 0.1% | 0.17 | 0.17 | 4.05 |
| 　BodyParts | 0.004 | 0.2% | 0.43 | 0.43 | 10.28 |
| 　BodyBridges | 0.010 | 0.5% | 0.96 | 0.96 | 23.04 |
| 　RoundArm | 0.001 | 0.1% | 0.11 | 0.11 | 2.65 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.17 |
| 　RenderParts | 0.192 | 9.1% | 0.40 | 0.40 | 8.38 |
| 　RenderBridges | 0.571 | 27.1% | 1.80 | 1.80 | 50.18 |
| 　KernelPrepare | 0.158 | 7.5% | 2.01 | 2.01 | 2.94 |
| 　KernelPose | 0.001 | 0.0% | 0.01 | 0.01 | 0.01 |
| 　KernelBlow | 0.040 | 1.9% | 0.70 | 0.70 | 1.46 |
| 　KernelPrepareMiss | 0.147 | 7.0% | 1.79 | 1.79 | 2.73 |
| 　KernelBlowMiss | 0.013 | 0.6% | 0.16 | 0.16 | 0.45 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.28 |
| 　CacheDistance | 0.002 | 0.1% | 0.05 | 0.05 | 0.73 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.24 |
| 　BlowPatch | 0.003 | 0.2% | 0.08 | 0.08 | 0.20 |
| 　BlowStep | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　BlowFinish | 0.003 | 0.1% | 0.07 | 0.07 | 0.15 |
| （枠の外） | 0.004 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.1 / 18.5 | 1.9 / 24.8 | 81% | 0.174 / 2.38 | 78% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.1 / 17.3 | 0.5 / 5.8 | 19% | 0.058 / 0.67 | 22% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 1737 | 28.95 | 91.0 | PostStep 89.4 | gen0 | ラウンド 1→2 |
| 2 | 205 | 3.42 | 8.4 | Control 5.3 | gen2 |  |
| 2 | 194 | 3.23 | 6.8 | Weapons 3.9 |  |  |
| 2 | 2009 | 33.48 | 6.6 | Weapons 3.5 |  | 拳 1 |
| 2 | 2010 | 33.50 | 6.3 | Weapons 3.7 |  | 拳 1 |
| 2 | 2029 | 33.82 | 6.2 | Weapons 4.1 |  | 倒れた 1 |
| 2 | 2025 | 33.75 | 6.1 | Weapons 4.2 |  |  |
| 2 | 2028 | 33.80 | 6.1 | Weapons 3.9 |  |  |
| 2 | 2012 | 33.53 | 6.0 | Weapons 3.9 |  |  |
| 2 | 1944 | 32.40 | 5.9 | Weapons 3.0 |  |  |
| 2 | 1948 | 32.47 | 5.8 | Weapons 3.4 |  |  |
| 2 | 2027 | 33.78 | 5.8 | Weapons 3.8 |  |  |
| 2 | 195 | 3.25 | 5.7 | Weapons 3.4 |  |  |
| 2 | 2008 | 33.47 | 5.7 | Weapons 2.9 | gen0 |  |
| 2 | 1943 | 32.38 | 5.6 | Weapons 2.9 |  |  |
| 2 | 2011 | 33.52 | 5.6 | Weapons 3.4 |  |  |
| 2 | 182 | 3.03 | 5.6 | Weapons 3.2 |  |  |
| 2 | 1970 | 32.83 | 5.6 | Weapons 3.2 |  |  |
| 2 | 1981 | 33.02 | 5.6 | Weapons 3.4 |  |  |
| 2 | 192 | 3.20 | 5.6 | Weapons 3.3 |  |  |
| 2 | 1949 | 32.48 | 5.5 | Weapons 3.3 |  |  |
| 2 | 1947 | 32.45 | 5.5 | Weapons 3.1 |  |  |
| 2 | 1950 | 32.50 | 5.5 | Weapons 3.1 |  |  |
| 2 | 1942 | 32.37 | 5.4 | Weapons 2.8 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 2 / 30、Candidates 2022 / 27969、ScanSamples 7 / 88、ChunksTested 12 / 156、BridgeCells 0 / 0、FilledRebuildCells 4 / 416、BeamRebuildCells 11 / 446、DistanceRebuildCells 58 / 1421、ChunksCleared 2 / 17、NearSweepsSelf 0 / 0、NearSweepsOther 2 / 25、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 6、CallsSelf 0 / 0、CallsOther 16 / 18、CallsRepass 0 / 0、CallsClash 16 / 17、SweepSamples 5 / 60、RunSamples 0 / 4

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 28.95 s: **91.0**（破片 0、GC0 2）: PostStep 89.4・PostRound 89.4・RoundBodies 84.8・BodyGrid 47.3・BodyBridges 23.0・BodyParts 10.3・RenderBridges 7.0・BodyRigid 4.0・RoundArm 2.6・RenderParts 1.0・Bepu 1.0・RoundWorld 1.0・Control 0.5・RoundSpawn 0.4
- 種 2 の 3.42 s: **8.4**（破片 0、GC0 2）: Control 5.3・DriveFighter 5.0・ApplyControl 4.9・FighterStanding 4.6・Locomotion 4.3・RenderBridges 3.5・Weapons 2.2・SweepRun 1.9・RunCut 1.9・KernelPrepare 1.7・ContactOther 1.7・KernelPrepareMiss 1.6・Bepu 0.8・WeaponClash 0.4・ContactClash 0.4
- 種 2 の 3.23 s: **6.8**（破片 0、GC0 0）: Weapons 3.9・SweepRun 3.3・RunCut 3.3・RenderBridges 3.2・KernelPrepare 2.3・ContactOther 2.1・KernelPrepareMiss 2.0・Control 1.8・WeaponClash 1.6・ContactClash 1.6・DriveFighter 1.5・ApplyControl 1.5・FighterStanding 1.4・Locomotion 1.0・KernelBlow 1.0・Bepu 0.9・RenderParts 0.9
- 種 2 の 33.48 s: **6.6**（破片 0、GC0 0）: Weapons 3.5・ContactOther 3.0・SweepRun 2.9・RunCut 2.9・Control 2.2・DriveFighter 1.9・ApplyControl 1.9・KernelPrepare 1.9・FighterStanding 1.7・KernelPrepareMiss 1.6・RenderBridges 1.5・Locomotion 1.4・KernelBlow 1.0・Bepu 0.8・RenderParts 0.7・WeaponClash 0.3・SweepSetup 0.3
- 種 2 の 33.50 s: **6.3**（破片 0、GC0 0）: Weapons 3.7・SweepRun 3.1・RunCut 3.1・ContactOther 3.1・KernelPrepare 2.1・KernelPrepareMiss 1.9・Control 1.6・RenderBridges 1.4・DriveFighter 1.3・ApplyControl 1.3・FighterStanding 1.2・KernelBlow 1.0・Locomotion 0.9・Bepu 0.8・WeaponClash 0.4・ContactClash 0.4・KernelBlowMiss 0.3
- 種 2 の 33.82 s: **6.2**（破片 0、GC0 0）: Weapons 4.1・SweepRun 3.6・RunCut 3.6・ContactOther 3.2・KernelPrepare 2.9・KernelPrepareMiss 2.7・Control 1.3・RenderBridges 1.0・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・Bepu 0.8・WeaponClash 0.7・ContactClash 0.6・KernelBlow 0.6・RenderParts 0.5・Locomotion 0.5
- 種 2 の 33.75 s: **6.1**（破片 0、GC0 0）: Weapons 4.2・ContactOther 4.0・SweepRun 3.7・RunCut 3.7・KernelPrepare 2.6・KernelPrepareMiss 2.2・RenderBridges 1.2・Control 1.1・KernelBlow 1.1・DriveFighter 0.8・ApplyControl 0.7・Bepu 0.7・FighterStanding 0.6・RenderParts 0.5・Locomotion 0.3
- 種 2 の 33.80 s: **6.1**（破片 0、GC0 0）: Weapons 3.9・ContactOther 3.4・SweepRun 3.4・RunCut 3.4・KernelPrepare 2.6・KernelPrepareMiss 2.4・Control 1.4・RenderBridges 1.3・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.9・Bepu 0.7・KernelBlow 0.7・Locomotion 0.6・WeaponClash 0.4・ContactClash 0.3
- 種 2 の 33.53 s: **6.0**（破片 0、GC0 0）: Weapons 3.9・ContactOther 3.4・SweepRun 3.4・RunCut 3.4・KernelPrepare 2.5・KernelPrepareMiss 2.3・RenderBridges 1.5・Control 1.3・DriveFighter 1.0・ApplyControl 1.0・FighterStanding 0.8・KernelBlow 0.8・Bepu 0.8・Locomotion 0.5・WeaponClash 0.4・ContactClash 0.3
- 種 2 の 32.40 s: **5.9**（破片 0、GC0 0）: Weapons 3.0・SweepRun 2.6・RunCut 2.6・Control 2.1・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.7・ContactOther 1.6・KernelPrepare 1.6・Locomotion 1.4・KernelPrepareMiss 1.4・WeaponClash 1.3・ContactClash 1.3・RenderBridges 1.1・KernelBlow 1.0・Bepu 0.7・PairSolve 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **85.4**（ボクセル 62.2）
- 種 2 の 28.95 s（1737 フレーム目）: **8.8**（ボクセル 8.2）
- 種 2 の 0.02 s（1 フレーム目）: **6.8**（ボクセル 5.7）
- 種 2 の 3.63 s（218 フレーム目）: **5.8**（ボクセル 5.7）
- 種 2 の 3.32 s（199 フレーム目）: **5.6**（ボクセル 5.6）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.8**、p99 4.0

