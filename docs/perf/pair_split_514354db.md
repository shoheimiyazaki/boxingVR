## perf fistpair（2026-12-04 06:13、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 6.7 s。物理 112・判断 78。
チェックサム（計測あり）: 1f054c2ee353fa14 / 計測なし: 1f054c2ee353fa14（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.45 | 2.44 | 2.53 | 2.65 | 5.87 | 0.0% | 21 / 1 |
| 描画の詰め（CPU） | 0.28 | 0.14 | 0.59 | 1.83 | 88.67 | | |
| 　うちボクセル（FillVoxels） | 0.25 | 0.12 | 0.58 | 1.79 | 63.67 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.667 | 67.9% | 2.23 | 2.23 | 5.04 |
| 　Perception | 0.071 | 2.9% | 0.09 | 0.09 | 0.54 |
| 　BotRead | 0.147 | 6.0% | 0.22 | 0.22 | 0.75 |
| 　BotPerceive | 0.063 | 2.6% | 0.13 | 0.13 | 0.66 |
| 　BotRead2 | 0.010 | 0.4% | 0.01 | 0.01 | 0.03 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.007 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　DriveFighter | 1.431 | 58.3% | 1.89 | 1.89 | 4.78 |
| 　ApplyControl | 1.420 | 57.9% | 1.88 | 1.88 | 4.77 |
| 　FighterStamina | 0.084 | 3.4% | 0.09 | 0.09 | 0.14 |
| 　FighterStanding | 1.289 | 52.5% | 1.74 | 1.74 | 4.62 |
| 　Locomotion | 1.026 | 41.8% | 1.39 | 1.39 | 4.33 |
| 　PairLimbRows | 0.019 | 0.8% | 0.02 | 0.02 | 0.07 |
| 　PairSolve | 0.259 | 10.5% | 0.25 | 0.25 | 0.38 |
| 　DownBearing | 0.035 | 1.4% | 0.11 | 0.11 | 0.90 |
| 　ControlTail | 0.015 | 0.6% | 0.02 | 0.02 | 0.06 |
| PreBepu | 0.032 | 1.3% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.018 | 0.7% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.607 | 24.7% | 0.65 | 0.65 | 0.87 |
| CanvasImpacts | 0.009 | 0.4% | 0.01 | 0.01 | 0.06 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| Weapons | 0.108 | 4.4% | 0.12 | 0.12 | 0.40 |
| 　MayTouch | 0.024 | 1.0% | 0.02 | 0.02 | 0.08 |
| 　WeaponClash | 0.008 | 0.3% | 0.02 | 0.02 | 0.30 |
| 　ContactOther | 0.001 | 0.1% | 0.00 | 0.00 | 0.05 |
| 　ContactClash | 0.002 | 0.1% | 0.01 | 0.01 | 0.29 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.1% | 0.00 | 0.00 | 0.05 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.6% | 0.08 | 0.08 | 1.52 |
| After | 0.007 | 0.3% | 0.01 | 0.01 | 0.11 |
| PostStep | 0.002 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.109 | 4.4% | 0.43 | 0.43 | 8.28 |
| 　RenderBridges | 0.130 | 5.3% | 2.33 | 2.33 | 51.75 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 8% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.002 / 0.01 | 92% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 113 | 1.88 | 5.9 | Control 5.0 | gen0 |  |
| 2 | 0 | 0.00 | 3.9 | Control 1.6 | gen0 |  |
| 2 | 865 | 14.42 | 3.4 | Control 2.6 | gen0 |  |
| 2 | 1618 | 26.97 | 3.3 | Control 2.5 | gen0 |  |
| 2 | 1493 | 24.88 | 3.2 | Control 2.4 | gen0 |  |
| 2 | 740 | 12.33 | 3.2 | Control 2.4 | gen0 |  |
| 2 | 1242 | 20.70 | 3.2 | Control 2.4 | gen0 |  |
| 2 | 1995 | 33.25 | 3.2 | Control 2.4 | gen0 |  |
| 2 | 1870 | 31.17 | 3.1 | Control 2.3 | gen0 |  |
| 2 | 489 | 8.15 | 3.1 | Control 2.3 | gen0 |  |
| 2 | 1744 | 29.07 | 3.1 | Control 2.2 | gen0 |  |
| 2 | 1116 | 18.60 | 3.1 | Control 2.3 | gen0 |  |
| 2 | 238 | 3.97 | 3.0 | Control 2.2 | gen0 |  |
| 2 | 991 | 16.52 | 2.9 | Control 2.1 | gen0 |  |
| 2 | 2373 | 39.55 | 2.9 | Control 2.1 |  |  |
| 2 | 2120 | 35.33 | 2.9 | Control 2.0 | gen0 |  |
| 2 | 1747 | 29.12 | 2.8 | Control 2.0 |  |  |
| 2 | 245 | 4.08 | 2.8 | Control 1.7 |  |  |
| 2 | 29 | 0.48 | 2.8 | Control 1.7 |  |  |
| 2 | 1371 | 22.85 | 2.7 | Control 1.7 |  |  |
| 2 | 243 | 4.05 | 2.7 | Control 1.8 |  |  |
| 2 | 619 | 10.32 | 2.7 | Control 1.9 |  |  |
| 2 | 1319 | 21.98 | 2.7 | Control 1.8 |  |  |
| 2 | 808 | 13.47 | 2.7 | Control 1.8 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 0、Candidates 0 / 0、ScanSamples 0 / 0、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 0、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 1.88 s: **5.9**（破片 0、GC0 1）: Control 5.0・DriveFighter 4.8・ApplyControl 4.8・FighterStanding 4.6・Locomotion 4.3・Bepu 0.6
- 種 2 の 0.00 s: **3.9**（破片 0、GC0 1）: RenderBridges 51.7・RenderParts 8.3・Control 1.6・FighterSplit 1.5・Bepu 0.6・Perception 0.5・BotRead 0.5・DriveFighter 0.5・ApplyControl 0.5・BotPerceive 0.4・FighterStanding 0.4
- 種 2 の 14.42 s: **3.4**（破片 0、GC0 1）: Control 2.6・DriveFighter 2.4・ApplyControl 2.3・FighterStanding 2.2・Locomotion 1.1・DownBearing 0.9・Bepu 0.6
- 種 2 の 26.97 s: **3.3**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.3・FighterStanding 2.2・Locomotion 1.9・Bepu 0.6
- 種 2 の 24.88 s: **3.2**（破片 0、GC0 1）: Control 2.4・DriveFighter 2.2・ApplyControl 2.2・FighterStanding 2.0・Locomotion 1.8・Bepu 0.6
- 種 2 の 12.33 s: **3.2**（破片 0、GC0 1）: Control 2.4・DriveFighter 2.2・ApplyControl 2.2・FighterStanding 2.0・Locomotion 1.7・Bepu 0.6
- 種 2 の 20.70 s: **3.2**（破片 0、GC0 1）: Control 2.4・DriveFighter 2.1・ApplyControl 2.1・FighterStanding 2.0・Locomotion 1.7・Bepu 0.6
- 種 2 の 33.25 s: **3.2**（破片 0、GC0 1）: Control 2.4・DriveFighter 2.1・ApplyControl 2.1・FighterStanding 2.0・Locomotion 1.1・DownBearing 0.7・Bepu 0.6
- 種 2 の 31.17 s: **3.1**（破片 0、GC0 1）: Control 2.3・DriveFighter 1.5・ApplyControl 1.5・FighterStanding 1.4・Locomotion 1.1・BotRead 0.7・BotPerceive 0.6・Bepu 0.6
- 種 2 の 8.15 s: **3.1**（破片 0、GC0 1）: Control 2.3・DriveFighter 1.5・ApplyControl 1.5・FighterStanding 1.3・Locomotion 1.0・BotRead 0.8・BotPerceive 0.7・Bepu 0.6

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **88.7**（ボクセル 63.7）
- 種 2 の 0.02 s（1 フレーム目）: **6.5**（ボクセル 5.6）
- 種 2 の 0.10 s（6 フレーム目）: **3.6**（ボクセル 3.5）
- 種 2 の 0.12 s（7 フレーム目）: **3.5**（ボクセル 3.5）
- 種 2 の 0.35 s（21 フレーム目）: **3.5**（ボクセル 3.4）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.5**、p99 1.8

## perf standpair（2026-12-04 06:13、DESKTOP-2403GU4）

種 1 × 最大 20 秒、1200 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 3.3 s。物理 112・判断 78。
チェックサム（計測あり）: 936334b312db5609 / 計測なし: 936334b312db5609（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.34 | 2.32 | 2.46 | 2.56 | 4.12 | 0.0% | 9 / 0 |
| 描画の詰め（CPU） | 0.33 | 0.15 | 0.86 | 2.66 | 85.91 | | |
| 　うちボクセル（FillVoxels） | 0.27 | 0.12 | 0.79 | 2.58 | 61.64 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.551 | 66.4% | 1.83 | 1.77 | 3.29 |
| 　Perception | 0.070 | 3.0% | 0.11 | 0.09 | 0.54 |
| 　BotRead | 0.047 | 2.0% | 0.05 | 0.05 | 0.07 |
| 　DriveFighter | 1.416 | 60.6% | 1.65 | 1.61 | 3.14 |
| 　ApplyControl | 1.406 | 60.2% | 1.63 | 1.59 | 3.12 |
| 　FighterStamina | 0.081 | 3.5% | 0.08 | 0.09 | 0.13 |
| 　FighterStanding | 1.280 | 54.8% | 1.50 | 1.46 | 2.99 |
| 　Locomotion | 1.026 | 43.9% | 1.05 | 1.09 | 1.37 |
| 　PairLimbRows | 0.018 | 0.8% | 0.02 | 0.02 | 0.04 |
| 　PairSolve | 0.261 | 11.2% | 0.24 | 0.26 | 0.37 |
| 　DownBearing | 0.036 | 1.5% | 0.23 | 0.14 | 1.63 |
| 　ControlTail | 0.016 | 0.7% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.032 | 1.4% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.018 | 0.8% | 0.02 | 0.02 | 0.07 |
| Bepu | 0.604 | 25.9% | 0.62 | 0.62 | 0.74 |
| CanvasImpacts | 0.009 | 0.4% | 0.01 | 0.01 | 0.03 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Weapons | 0.107 | 4.6% | 0.28 | 0.20 | 1.29 |
| 　MayTouch | 0.025 | 1.1% | 0.12 | 0.07 | 1.20 |
| 　SweepSetup | 0.000 | 0.0% | 0.01 | 0.00 | 0.06 |
| 　SetupRelative | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　SetupFar | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　SweepRun | 0.001 | 0.0% | 0.07 | 0.03 | 0.82 |
| 　RunCut | 0.001 | 0.0% | 0.07 | 0.03 | 0.82 |
| 　WeaponClash | 0.010 | 0.4% | 0.09 | 0.05 | 0.95 |
| 　ClashPush | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　ContactClash | 0.003 | 0.1% | 0.08 | 0.04 | 0.89 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.015 | 0.7% | 0.14 | 0.08 | 1.52 |
| After | 0.007 | 0.3% | 0.01 | 0.01 | 0.04 |
| PostStep | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.116 | 5.0% | 0.85 | 0.50 | 8.13 |
| 　RenderBridges | 0.148 | 6.4% | 4.38 | 2.24 | 49.89 |
| 　KernelPrepare | 0.001 | 0.0% | 0.06 | 0.03 | 0.77 |
| 　KernelPose | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelBlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepareMiss | 0.001 | 0.0% | 0.06 | 0.03 | 0.77 |
| 　KernelBlowMiss | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| （枠の外） | 0.004 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 3% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.3 | 100% | 0.003 / 0.04 | 97% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 103 | 1.72 | 4.1 | Control 3.3 | gen0 |  |
| 1 | 29 | 0.48 | 3.4 | Control 1.4 |  |  |
| 1 | 0 | 0.00 | 3.4 | FighterSplit 1.5 |  |  |
| 1 | 14 | 0.23 | 3.1 | Control 1.3 |  |  |
| 1 | 2 | 0.03 | 2.8 | Control 1.9 |  |  |
| 1 | 1032 | 17.20 | 2.7 | Control 1.9 | gen0 |  |
| 1 | 766 | 12.77 | 2.7 | Control 1.9 | gen0 |  |
| 1 | 368 | 6.13 | 2.7 | Control 1.9 | gen0 |  |
| 1 | 229 | 3.82 | 2.6 | Control 1.8 |  |  |
| 1 | 899 | 14.98 | 2.6 | Control 1.8 | gen0 |  |
| 1 | 501 | 8.35 | 2.6 | Control 1.8 | gen0 |  |
| 1 | 634 | 10.57 | 2.6 | Control 1.8 | gen0 |  |
| 1 | 88 | 1.47 | 2.5 | Control 1.7 |  |  |
| 1 | 217 | 3.62 | 2.5 | Control 1.7 |  |  |
| 1 | 216 | 3.60 | 2.5 | Control 1.7 |  |  |
| 1 | 86 | 1.43 | 2.5 | Control 1.7 |  |  |
| 1 | 77 | 1.28 | 2.5 | Control 1.7 |  |  |
| 1 | 98 | 1.63 | 2.5 | Control 1.7 |  |  |
| 1 | 87 | 1.45 | 2.5 | Control 1.7 |  |  |
| 1 | 1112 | 18.53 | 2.5 | Control 1.7 |  |  |
| 1 | 1164 | 19.40 | 2.5 | Control 1.7 | gen0 |  |
| 1 | 1115 | 18.58 | 2.5 | Control 1.7 |  |  |
| 1 | 78 | 1.30 | 2.5 | Control 1.7 |  |  |
| 1 | 99 | 1.65 | 2.5 | Control 1.7 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 1、Candidates 9 / 623、ScanSamples 0 / 4、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 1、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 4、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.72 s: **4.1**（破片 0、GC0 1）: Control 3.3・DriveFighter 3.1・ApplyControl 3.1・FighterStanding 3.0・DownBearing 1.6・Locomotion 1.1・Bepu 0.6
- 種 1 の 0.48 s: **3.4**（破片 0、GC0 0）: Control 1.4・Weapons 1.3・DriveFighter 1.3・ApplyControl 1.3・MayTouch 1.2・FighterStanding 1.1・Locomotion 0.9・Bepu 0.6・RenderBridges 0.5
- 種 1 の 0.00 s: **3.4**（破片 0、GC0 0）: RenderBridges 49.9・RenderParts 8.1・FighterSplit 1.5・Control 1.1・Bepu 0.6・Perception 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.4
- 種 1 の 0.23 s: **3.1**（破片 0、GC0 0）: Control 1.3・DriveFighter 1.2・ApplyControl 1.2・Weapons 1.1・FighterStanding 1.1・WeaponClash 1.0・ContactClash 0.9・SweepRun 0.8・RunCut 0.8・RenderBridges 0.8・Locomotion 0.8・KernelPrepare 0.8・KernelPrepareMiss 0.8・RenderParts 0.7・Bepu 0.6
- 種 1 の 0.03 s: **2.8**（破片 0、GC0 0）: Control 1.9・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.6・Locomotion 1.4・RenderBridges 1.1・Bepu 0.7・PairSolve 0.4
- 種 1 の 17.20 s: **2.7**（破片 0、GC0 1）: Control 1.9・DriveFighter 1.8・ApplyControl 1.8・FighterStanding 1.6・Locomotion 1.4・Bepu 0.6
- 種 1 の 12.77 s: **2.7**（破片 0、GC0 1）: Control 1.9・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.6・Locomotion 1.3・Bepu 0.6
- 種 1 の 6.13 s: **2.7**（破片 0、GC0 1）: Control 1.9・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.6・Locomotion 1.3・Bepu 0.6・RenderParts 0.5
- 種 1 の 3.82 s: **2.6**（破片 0、GC0 0）: Control 1.8・DriveFighter 1.6・ApplyControl 1.6・FighterStanding 1.5・Locomotion 1.2・Bepu 0.7
- 種 1 の 14.98 s: **2.6**（破片 0、GC0 1）: Control 1.8・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.5・Locomotion 1.0・Bepu 0.6

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **85.9**（ボクセル 61.6）
- 種 1 の 0.02 s（1 フレーム目）: **6.0**（ボクセル 5.0）
- 種 1 の 0.05 s（3 フレーム目）: **4.7**（ボクセル 4.6）
- 種 1 の 0.12 s（7 フレーム目）: **3.9**（ボクセル 3.8）
- 種 1 の 0.22 s（13 フレーム目）: **3.9**（ボクセル 3.8）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.0**、p99 2.6

