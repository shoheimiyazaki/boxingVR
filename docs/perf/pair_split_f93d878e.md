## perf fistpair（2026-12-04 06:14、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.0 s。物理 112・判断 78。
チェックサム（計測あり）: 1f054c2ee353fa14 / 計測なし: 1f054c2ee353fa14（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.57 | 2.55 | 2.70 | 2.85 | 6.53 | 0.0% | 20 / 0 |
| 描画の詰め（CPU） | 0.28 | 0.14 | 0.60 | 1.90 | 93.50 | | |
| 　うちボクセル（FillVoxels） | 0.25 | 0.12 | 0.58 | 1.86 | 67.55 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.700 | 66.1% | 2.30 | 2.30 | 5.62 |
| 　Perception | 0.071 | 2.8% | 0.09 | 0.09 | 0.54 |
| 　BotRead | 0.152 | 5.9% | 0.36 | 0.36 | 3.94 |
| 　BotPerceive | 0.065 | 2.5% | 0.27 | 0.27 | 3.83 |
| 　BotRead2 | 0.010 | 0.4% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.006 | 0.2% | 0.01 | 0.01 | 0.02 |
| 　BotExecute | 0.007 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　DriveFighter | 1.458 | 56.7% | 1.83 | 1.83 | 2.55 |
| 　ApplyControl | 1.446 | 56.3% | 1.81 | 1.81 | 2.53 |
| 　FighterStamina | 0.085 | 3.3% | 0.12 | 0.12 | 0.72 |
| 　FighterStanding | 1.314 | 51.1% | 1.64 | 1.64 | 2.36 |
| 　Locomotion | 1.044 | 40.6% | 1.29 | 1.29 | 2.10 |
| 　PairLimbRows | 0.019 | 0.7% | 0.02 | 0.02 | 0.06 |
| 　PairSolve | 0.263 | 10.2% | 0.26 | 0.26 | 0.35 |
| 　DownBearing | 0.037 | 1.4% | 0.10 | 0.10 | 0.85 |
| 　ControlTail | 0.016 | 0.6% | 0.02 | 0.02 | 0.09 |
| PreBepu | 0.033 | 1.3% | 0.06 | 0.06 | 0.66 |
| 　Remember | 0.019 | 0.7% | 0.02 | 0.02 | 0.09 |
| Bepu | 0.691 | 26.9% | 0.72 | 0.72 | 0.90 |
| CanvasImpacts | 0.008 | 0.3% | 0.01 | 0.01 | 0.05 |
| FistHits | 0.001 | 0.1% | 0.00 | 0.00 | 0.04 |
| Weapons | 0.106 | 4.1% | 0.14 | 0.14 | 0.85 |
| 　MayTouch | 0.024 | 1.0% | 0.03 | 0.03 | 0.11 |
| 　WeaponClash | 0.008 | 0.3% | 0.04 | 0.04 | 0.74 |
| 　ContactOther | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ContactClash | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| FighterSplit | 0.015 | 0.6% | 0.08 | 0.08 | 1.60 |
| After | 0.007 | 0.3% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.03 |
| 　RenderParts | 0.109 | 4.3% | 0.48 | 0.48 | 8.83 |
| 　RenderBridges | 0.134 | 5.2% | 2.44 | 2.44 | 54.73 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 39% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.002 / 0.00 | 61% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 114 | 1.90 | 6.5 | Control 5.6 | gen0 |  |
| 2 | 0 | 0.00 | 4.0 | Control 1.6 | gen0 |  |
| 2 | 866 | 14.43 | 3.7 | Control 2.8 | gen0 |  |
| 2 | 1494 | 24.90 | 3.4 | Control 2.5 | gen0 |  |
| 2 | 490 | 8.17 | 3.4 | Control 2.5 | gen0 |  |
| 2 | 741 | 12.35 | 3.4 | Control 2.5 | gen0 |  |
| 2 | 26 | 0.43 | 3.4 | Control 1.7 |  |  |
| 2 | 2122 | 35.37 | 3.4 | Control 2.5 | gen0 |  |
| 2 | 1996 | 33.27 | 3.3 | Control 1.8 | gen0 |  |
| 2 | 1243 | 20.72 | 3.3 | Control 2.5 | gen0 |  |
| 2 | 365 | 6.08 | 3.3 | Control 2.4 | gen0 |  |
| 2 | 239 | 3.98 | 3.3 | Control 2.4 | gen0 |  |
| 2 | 1745 | 29.08 | 3.3 | Control 2.4 | gen0 |  |
| 2 | 992 | 16.53 | 3.2 | Control 2.3 | gen0 |  |
| 2 | 1871 | 31.18 | 3.1 | Control 2.3 | gen0 |  |
| 2 | 111 | 1.85 | 2.9 | Control 1.9 |  |  |
| 2 | 468 | 7.80 | 2.9 | Control 1.9 |  |  |
| 2 | 78 | 1.30 | 2.9 | Control 1.9 |  |  |
| 2 | 67 | 1.12 | 2.9 | Control 1.9 |  |  |
| 2 | 100 | 1.67 | 2.9 | Control 1.9 |  |  |
| 2 | 83 | 1.38 | 2.9 | Control 1.9 |  |  |
| 2 | 94 | 1.57 | 2.9 | Control 1.9 |  |  |
| 2 | 1183 | 19.72 | 2.9 | Control 1.9 |  |  |
| 2 | 85 | 1.42 | 2.8 | Control 1.9 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 0、Candidates 0 / 0、ScanSamples 0 / 0、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 0、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 1.90 s: **6.5**（破片 0、GC0 1）: Control 5.6・BotRead 3.9・BotPerceive 3.8・DriveFighter 1.6・ApplyControl 1.5・FighterStanding 1.4・Locomotion 1.1・Bepu 0.7
- 種 2 の 0.00 s: **4.0**（破片 0、GC0 1）: RenderBridges 54.7・RenderParts 8.8・Control 1.6・FighterSplit 1.6・Bepu 0.6・DriveFighter 0.6・Perception 0.5・ApplyControl 0.5・BotRead 0.5・BotPerceive 0.4・FighterStanding 0.4
- 種 2 の 14.43 s: **3.7**（破片 0、GC0 1）: Control 2.8・DriveFighter 2.5・ApplyControl 2.5・FighterStanding 2.4・Locomotion 2.1・Bepu 0.7
- 種 2 の 24.90 s: **3.4**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.3・FighterStanding 2.1・Locomotion 1.8・Bepu 0.7
- 種 2 の 8.17 s: **3.4**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.2・FighterStanding 2.1・Locomotion 1.8・Bepu 0.7
- 種 2 の 12.35 s: **3.4**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.3・FighterStanding 2.1・Locomotion 1.1・DownBearing 0.8・Bepu 0.7
- 種 2 の 0.43 s: **3.4**（破片 0、GC0 0）: Control 1.7・DriveFighter 1.5・ApplyControl 1.5・FighterStanding 1.3・RenderBridges 1.1・Locomotion 1.0・Weapons 0.8・Bepu 0.8・WeaponClash 0.7
- 種 2 の 35.37 s: **3.4**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.2・FighterStanding 2.1・Locomotion 1.8・Bepu 0.7
- 種 2 の 33.27 s: **3.3**（破片 0、GC0 1）: Control 1.8・DriveFighter 1.6・ApplyControl 1.6・FighterStanding 1.5・Locomotion 1.1・Bepu 0.7・PreBepu 0.7
- 種 2 の 20.72 s: **3.3**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.2・ApplyControl 2.2・FighterStanding 2.0・Locomotion 1.7・Bepu 0.7

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **93.5**（ボクセル 67.6）
- 種 2 の 0.02 s（1 フレーム目）: **6.7**（ボクセル 5.7）
- 種 2 の 0.10 s（6 フレーム目）: **3.9**（ボクセル 3.8）
- 種 2 の 0.12 s（7 フレーム目）: **3.8**（ボクセル 3.7）
- 種 2 の 0.35 s（21 フレーム目）: **3.6**（ボクセル 3.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.7**、p99 1.9

## perf standpair（2026-12-04 06:14、DESKTOP-2403GU4）

種 1 × 最大 20 秒、1200 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 3.3 s。物理 112・判断 78。
チェックサム（計測あり）: 936334b312db5609 / 計測なし: 936334b312db5609（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.30 | 2.28 | 2.40 | 2.57 | 5.75 | 0.0% | 9 / 0 |
| 描画の詰め（CPU） | 0.33 | 0.15 | 0.84 | 2.62 | 87.97 | | |
| 　うちボクセル（FillVoxels） | 0.28 | 0.12 | 0.78 | 2.56 | 62.56 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.533 | 66.8% | 2.08 | 1.86 | 4.96 |
| 　Perception | 0.068 | 3.0% | 0.11 | 0.09 | 0.54 |
| 　BotRead | 0.046 | 2.0% | 0.05 | 0.05 | 0.13 |
| 　DriveFighter | 1.399 | 60.9% | 1.90 | 1.70 | 4.83 |
| 　ApplyControl | 1.388 | 60.5% | 1.88 | 1.68 | 4.82 |
| 　FighterStamina | 0.081 | 3.5% | 0.09 | 0.10 | 0.32 |
| 　FighterStanding | 1.264 | 55.0% | 1.74 | 1.54 | 4.68 |
| 　Locomotion | 1.010 | 44.0% | 1.43 | 1.25 | 4.37 |
| 　PairLimbRows | 0.018 | 0.8% | 0.02 | 0.02 | 0.06 |
| 　PairSolve | 0.254 | 11.1% | 0.25 | 0.26 | 0.37 |
| 　DownBearing | 0.034 | 1.5% | 0.06 | 0.05 | 0.31 |
| 　ControlTail | 0.016 | 0.7% | 0.02 | 0.02 | 0.06 |
| PreBepu | 0.032 | 1.4% | 0.04 | 0.03 | 0.05 |
| 　Remember | 0.019 | 0.8% | 0.02 | 0.02 | 0.04 |
| Bepu | 0.584 | 25.5% | 0.60 | 0.61 | 1.46 |
| CanvasImpacts | 0.009 | 0.4% | 0.01 | 0.01 | 0.02 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Weapons | 0.107 | 4.6% | 0.28 | 0.21 | 1.16 |
| 　MayTouch | 0.024 | 1.1% | 0.03 | 0.03 | 0.07 |
| 　SweepSetup | 0.000 | 0.0% | 0.01 | 0.00 | 0.06 |
| 　SetupRelative | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　SetupFar | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　SweepRun | 0.001 | 0.0% | 0.07 | 0.05 | 0.79 |
| 　RunCut | 0.001 | 0.0% | 0.07 | 0.05 | 0.78 |
| 　WeaponClash | 0.010 | 0.4% | 0.17 | 0.11 | 1.06 |
| 　ClashPush | 0.000 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　ContactOther | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　ContactClash | 0.003 | 0.1% | 0.07 | 0.05 | 0.86 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.016 | 0.7% | 0.14 | 0.08 | 1.52 |
| After | 0.006 | 0.3% | 0.01 | 0.01 | 0.01 |
| PostStep | 0.002 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.116 | 5.0% | 0.85 | 0.47 | 8.46 |
| 　RenderBridges | 0.151 | 6.6% | 4.38 | 2.39 | 50.32 |
| 　KernelPrepare | 0.001 | 0.0% | 0.06 | 0.04 | 0.73 |
| 　KernelPose | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelBlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　KernelPrepareMiss | 0.001 | 0.0% | 0.06 | 0.04 | 0.73 |
| 　KernelBlowMiss | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| （枠の外） | 0.004 | 0.2% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 2% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.5 | 100% | 0.003 / 0.05 | 98% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 234 | 3.90 | 5.7 | Control 5.0 | gen0 |  |
| 1 | 102 | 1.70 | 4.1 | Control 3.3 | gen0 |  |
| 1 | 0 | 0.00 | 3.4 | FighterSplit 1.5 |  |  |
| 1 | 59 | 0.98 | 3.2 | Control 1.3 |  |  |
| 1 | 14 | 0.23 | 3.1 | Control 1.4 |  |  |
| 1 | 1163 | 19.38 | 2.8 | Control 2.0 | gen0 |  |
| 1 | 898 | 14.97 | 2.6 | Control 1.9 | gen0 |  |
| 1 | 125 | 2.08 | 2.6 | Control 1.7 |  |  |
| 1 | 367 | 6.12 | 2.6 | Control 1.9 | gen0 |  |
| 1 | 2 | 0.03 | 2.6 | Control 1.8 |  |  |
| 1 | 930 | 15.50 | 2.6 | Control 1.8 |  |  |
| 1 | 500 | 8.33 | 2.6 | Control 1.8 | gen0 |  |
| 1 | 765 | 12.75 | 2.6 | Control 1.8 | gen0 |  |
| 1 | 727 | 12.12 | 2.5 | Control 1.7 |  |  |
| 1 | 1134 | 18.90 | 2.5 | Control 1.6 |  |  |
| 1 | 524 | 8.73 | 2.5 | Control 1.7 |  |  |
| 1 | 320 | 5.33 | 2.5 | Control 1.6 |  |  |
| 1 | 968 | 16.13 | 2.5 | Control 1.7 |  |  |
| 1 | 78 | 1.30 | 2.5 | Control 1.7 |  |  |
| 1 | 13 | 0.22 | 2.5 | Control 1.3 |  |  |
| 1 | 625 | 10.42 | 2.5 | Control 1.7 |  |  |
| 1 | 80 | 1.33 | 2.5 | Control 1.7 |  |  |
| 1 | 989 | 16.48 | 2.5 | Control 1.7 |  |  |
| 1 | 94 | 1.57 | 2.5 | Control 1.7 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 1、Candidates 9 / 623、ScanSamples 0 / 4、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 1、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 4、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 3.90 s: **5.7**（破片 0、GC0 1）: Control 5.0・DriveFighter 4.8・ApplyControl 4.8・FighterStanding 4.7・Locomotion 4.4・Bepu 0.6・PairSolve 0.3
- 種 1 の 1.70 s: **4.1**（破片 0、GC0 1）: Control 3.3・DriveFighter 3.2・ApplyControl 3.1・FighterStanding 3.0・Locomotion 2.7・Bepu 0.6
- 種 1 の 0.00 s: **3.4**（破片 0、GC0 0）: RenderBridges 50.3・RenderParts 8.5・FighterSplit 1.5・Control 1.2・DriveFighter 0.6・Bepu 0.6・ApplyControl 0.6・Perception 0.5・FighterStanding 0.4
- 種 1 の 0.98 s: **3.2**（破片 0、GC0 0）: Control 1.3・DriveFighter 1.2・ApplyControl 1.2・Weapons 1.2・WeaponClash 1.1・FighterStanding 1.0・Locomotion 0.8・Bepu 0.6
- 種 1 の 0.23 s: **3.1**（破片 0、GC0 0）: Control 1.4・DriveFighter 1.2・ApplyControl 1.2・FighterStanding 1.1・Weapons 1.0・WeaponClash 0.9・ContactClash 0.9・Locomotion 0.8・RenderBridges 0.8・SweepRun 0.8・RunCut 0.8・KernelPrepare 0.7・KernelPrepareMiss 0.7・RenderParts 0.7・Bepu 0.6
- 種 1 の 19.38 s: **2.8**（破片 0、GC0 1）: Control 2.0・DriveFighter 1.9・ApplyControl 1.9・FighterStanding 1.7・Locomotion 1.5・Bepu 0.6
- 種 1 の 14.97 s: **2.6**（破片 0、GC0 1）: Control 1.9・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.5・Locomotion 1.3・Bepu 0.6
- 種 1 の 2.08 s: **2.6**（破片 0、GC0 0）: Control 1.7・DriveFighter 1.5・ApplyControl 1.5・FighterStanding 1.3・Locomotion 1.1・Bepu 0.6
- 種 1 の 6.12 s: **2.6**（破片 0、GC0 1）: Control 1.9・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.6・Locomotion 1.0・Bepu 0.6・DownBearing 0.3
- 種 1 の 0.03 s: **2.6**（破片 0、GC0 0）: Control 1.8・DriveFighter 1.7・ApplyControl 1.7・FighterStanding 1.5・Locomotion 1.3・RenderBridges 1.1・Bepu 0.6・PairSolve 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **88.0**（ボクセル 62.6）
- 種 1 の 0.02 s（1 フレーム目）: **5.9**（ボクセル 4.9）
- 種 1 の 0.05 s（3 フレーム目）: **4.4**（ボクセル 4.3）
- 種 1 の 0.12 s（7 フレーム目）: **4.0**（ボクセル 3.9）
- 種 1 の 0.22 s（13 フレーム目）: **3.8**（ボクセル 3.8）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **5.9**、p99 2.6

