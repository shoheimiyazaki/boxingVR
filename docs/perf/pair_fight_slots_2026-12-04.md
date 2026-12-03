## perf fistpair（2026-12-04 04:32、DESKTOP-2403GU4）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 9.0 s。物理 112・判断 78。
チェックサム（計測あり）: 8200d85f153d7f6a / 計測なし: 8200d85f153d7f6a（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.28 | 2.63 | 4.56 | 4.78 | 91.48 | 0.0% | 19 / 1 |
| 物理（隠した切り替えを除く） | 3.24 | 2.63 | 4.56 | 4.76 | 7.69 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 91.48 | | | | 91.48 | | |
| 描画の詰め（CPU） | 0.41 | 0.15 | 1.47 | 2.57 | 90.58 | | |
| 　うちボクセル（FillVoxels） | 0.38 | 0.13 | 1.45 | 2.48 | 65.81 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 13 | 13 | 13 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.729 | 52.8% | 3.99 | 3.99 | 6.84 |
| 　Perception | 0.071 | 2.2% | 0.07 | 0.07 | 0.55 |
| 　BotRead | 0.096 | 2.9% | 0.16 | 0.16 | 0.46 |
| 　BotPerceive | 0.043 | 1.3% | 0.07 | 0.07 | 0.38 |
| 　BotRead2 | 0.005 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　BotChoose | 0.003 | 0.1% | 0.01 | 0.01 | 0.07 |
| 　BotExecute | 0.003 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　DriveFighter | 1.544 | 47.1% | 3.74 | 3.74 | 6.56 |
| 　ApplyControl | 1.534 | 46.8% | 3.72 | 3.72 | 6.54 |
| 　FighterStamina | 0.083 | 2.5% | 0.12 | 0.12 | 0.70 |
| 　FighterStanding | 1.315 | 40.1% | 3.55 | 3.55 | 6.39 |
| 　Locomotion | 1.192 | 36.4% | 3.28 | 3.28 | 6.12 |
| 　PairLimbRows | 0.008 | 0.3% | 0.02 | 0.02 | 0.04 |
| 　PairSolve | 0.302 | 9.2% | 0.72 | 0.72 | 0.92 |
| 　DownBearing | 0.018 | 0.5% | 0.04 | 0.04 | 0.71 |
| 　FighterDown | 0.089 | 2.7% | 0.01 | 0.01 | 0.24 |
| 　ControlTail | 0.016 | 0.5% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.031 | 0.9% | 0.03 | 0.03 | 0.08 |
| 　Remember | 0.017 | 0.5% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.769 | 23.4% | 0.64 | 0.64 | 1.04 |
| CanvasImpacts | 0.013 | 0.4% | 0.01 | 0.01 | 0.66 |
| FistHits | 0.004 | 0.1% | 0.00 | 0.00 | 0.05 |
| Weapons | 0.661 | 20.2% | 0.42 | 0.42 | 2.58 |
| 　MayTouch | 0.025 | 0.8% | 0.03 | 0.03 | 0.08 |
| 　SweepSetup | 0.065 | 2.0% | 0.05 | 0.05 | 0.80 |
| 　SetupRelative | 0.011 | 0.3% | 0.01 | 0.01 | 0.12 |
| 　SetupFar | 0.035 | 1.1% | 0.02 | 0.02 | 0.10 |
| 　SweepRun | 0.459 | 14.0% | 0.25 | 0.25 | 2.23 |
| 　RunCut | 0.457 | 14.0% | 0.25 | 0.25 | 2.22 |
| 　Bend | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　Cut | 0.000 | 0.0% | 0.00 | 0.00 | 0.23 |
| 　WeaponClash | 0.273 | 8.3% | 0.08 | 0.08 | 1.22 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　ClashPush | 0.018 | 0.6% | 0.01 | 0.01 | 0.07 |
| 　ContactOther | 0.287 | 8.8% | 0.24 | 0.24 | 2.13 |
| 　ContactClash | 0.248 | 7.6% | 0.07 | 0.07 | 1.16 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.53 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.016 | 0.5% | 0.02 | 0.02 | 1.52 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.06 |
| PostStep | 0.040 | 1.2% | 3.71 | 3.71 | 88.97 |
| 　PostDebris | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.037 | 1.1% | 3.71 | 3.71 | 88.97 |
| 　RoundWorld | 0.000 | 0.0% | 0.05 | 0.05 | 1.12 |
| 　RoundSpawn | 0.000 | 0.0% | 0.02 | 0.02 | 0.56 |
| 　RoundBodies | 0.035 | 1.1% | 3.51 | 3.51 | 84.16 |
| 　BodyGrid | 0.019 | 0.6% | 1.90 | 1.90 | 45.60 |
| 　BodyRigid | 0.002 | 0.1% | 0.18 | 0.18 | 4.29 |
| 　BodyParts | 0.004 | 0.1% | 0.44 | 0.44 | 10.55 |
| 　BodyBridges | 0.010 | 0.3% | 0.98 | 0.98 | 23.55 |
| 　RoundArm | 0.001 | 0.0% | 0.11 | 0.11 | 2.62 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　RenderParts | 0.137 | 4.2% | 0.24 | 0.24 | 8.36 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderBridges | 0.230 | 7.0% | 0.89 | 0.89 | 53.58 |
| 　KernelPrepare | 0.409 | 12.5% | 0.23 | 0.23 | 1.90 |
| 　KernelPose | 0.002 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelBlow | 0.042 | 1.3% | 0.01 | 0.01 | 0.68 |
| 　KernelPrepareMiss | 0.405 | 12.4% | 0.23 | 0.23 | 1.86 |
| 　KernelBlowMiss | 0.035 | 1.1% | 0.01 | 0.01 | 0.13 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.28 |
| 　CacheDistance | 0.000 | 0.0% | 0.02 | 0.02 | 0.32 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.22 |
| 　BlowPatch | 0.001 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　BlowStep | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowFinish | 0.001 | 0.0% | 0.00 | 0.00 | 0.18 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 4.5 / 2.9 | 78% | 0.287 / 0.24 | 79% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 4.2 / 0.8 | 22% | 0.248 / 0.07 | 21% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1588 | 26.47 | 91.5 | PostStep 89.0 | gen0 | ラウンド 1→2 |
| 1 | 111 | 1.85 | 7.7 | Control 6.8 | gen2 |  |
| 1 | 1865 | 31.08 | 6.8 | Control 6.0 | gen0 |  |
| 1 | 159 | 2.65 | 5.8 | Control 3.8 |  |  |
| 1 | 160 | 2.67 | 5.8 | Control 3.7 |  |  |
| 1 | 174 | 2.90 | 5.5 | Control 3.5 |  |  |
| 1 | 158 | 2.63 | 5.4 | Control 3.7 |  |  |
| 1 | 2238 | 37.30 | 5.2 | Control 4.3 | gen0 |  |
| 1 | 1741 | 29.02 | 5.1 | Control 4.3 | gen0 |  |
| 1 | 173 | 2.88 | 5.1 | Control 3.7 |  |  |
| 1 | 2362 | 39.37 | 5.1 | Control 4.2 | gen0 |  |
| 1 | 2114 | 35.23 | 5.0 | Control 4.2 | gen0 |  |
| 1 | 161 | 2.68 | 5.0 | Control 3.6 |  |  |
| 1 | 1608 | 26.80 | 5.0 | Control 4.1 |  |  |
| 1 | 163 | 2.72 | 4.9 | Control 3.7 |  |  |
| 1 | 162 | 2.70 | 4.9 | Control 3.7 |  |  |
| 1 | 1606 | 26.77 | 4.9 | Control 4.0 |  |  |
| 1 | 164 | 2.73 | 4.9 | Control 3.9 |  |  |
| 1 | 41 | 0.68 | 4.8 | Control 4.0 |  |  |
| 1 | 1609 | 26.82 | 4.8 | Control 4.0 |  |  |
| 1 | 1645 | 27.42 | 4.8 | Control 4.0 |  |  |
| 1 | 1607 | 26.78 | 4.8 | Control 4.0 |  |  |
| 1 | 40 | 0.67 | 4.8 | Control 3.9 |  |  |
| 1 | 1604 | 26.73 | 4.8 | Control 3.9 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 9 / 4、Candidates 1663 / 2966、ScanSamples 18 / 16、ChunksTested 46 / 5、BridgeCells 0 / 0、FilledRebuildCells 4 / 416、BeamRebuildCells 5 / 416、DistanceRebuildCells 14 / 578、ChunksCleared 8 / 1、NearSweepsSelf 0 / 0、NearSweepsOther 4 / 3、NearSweepsRepass 0 / 0、NearSweepsClash 4 / 1、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 9 / 12、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 26.47 s: **91.5**（破片 0、GC0 1）: PostStep 89.0・PostRound 89.0・RoundBodies 84.2・BodyGrid 45.6・BodyBridges 23.5・BodyParts 10.5・RenderBridges 7.3・BodyRigid 4.3・RoundArm 2.6・RoundWorld 1.1・RenderParts 1.1・Weapons 1.1・Bepu 0.9・SweepRun 0.8・RunCut 0.8・KernelPrepare 0.7・KernelPrepareMiss 0.7・RoundSpawn 0.6・Control 0.5・ContactOther 0.5・WeaponClash 0.5・ContactClash 0.4・CacheDistance 0.3・DriveFighter 0.3
- 種 1 の 1.85 s: **7.7**（破片 0、GC0 2）: Control 6.8・DriveFighter 6.6・ApplyControl 6.5・FighterStanding 6.4・Locomotion 6.1・Bepu 0.7・PairSolve 0.5・RenderBridges 0.3
- 種 1 の 31.08 s: **6.8**（破片 0、GC0 1）: Control 6.0・DriveFighter 5.7・ApplyControl 5.7・FighterStanding 5.6・Locomotion 5.3・PairSolve 0.8・Bepu 0.6
- 種 1 の 2.65 s: **5.8**（破片 0、GC0 0）: Control 3.8・DriveFighter 3.5・ApplyControl 3.5・FighterStanding 3.4・Locomotion 3.1・Weapons 1.3・ContactOther 1.1・RenderBridges 0.9・SweepRun 0.9・RunCut 0.9・KernelPrepare 0.8・KernelPrepareMiss 0.8・PairSolve 0.7・Bepu 0.6・RenderParts 0.6
- 種 1 の 2.67 s: **5.8**（破片 0、GC0 0）: Control 3.7・DriveFighter 3.5・ApplyControl 3.5・FighterStanding 3.3・Locomotion 3.1・Weapons 1.3・RenderBridges 1.2・ContactOther 1.2・SweepRun 1.1・RunCut 1.1・KernelPrepare 1.0・KernelPrepareMiss 1.0・PairSolve 0.7・Bepu 0.6・RenderParts 0.5
- 種 1 の 2.90 s: **5.5**（破片 0、GC0 0）: Control 3.5・DriveFighter 3.3・ApplyControl 3.3・FighterStanding 3.1・Locomotion 2.9・RenderBridges 1.3・Weapons 1.3・SweepRun 1.0・RunCut 1.0・KernelPrepare 0.9・KernelPrepareMiss 0.9・ContactOther 0.8・PairSolve 0.7・Bepu 0.6・RenderParts 0.5・WeaponClash 0.4・ContactClash 0.3
- 種 1 の 2.63 s: **5.4**（破片 0、GC0 0）: Control 3.7・DriveFighter 3.5・ApplyControl 3.4・FighterStanding 3.3・Locomotion 3.0・Weapons 1.0・RenderBridges 0.9・PairSolve 0.8・SweepRun 0.7・RunCut 0.7・KernelPrepare 0.6・KernelPrepareMiss 0.6・Bepu 0.6・ContactOther 0.5・WeaponClash 0.4・ContactClash 0.4
- 種 1 の 37.30 s: **5.2**（破片 0、GC0 1）: Control 4.3・DriveFighter 4.0・ApplyControl 4.0・FighterStanding 3.9・Locomotion 3.6・PairSolve 0.8・Bepu 0.6
- 種 1 の 29.02 s: **5.1**（破片 0、GC0 1）: Control 4.3・DriveFighter 4.1・ApplyControl 4.1・FighterStanding 3.9・Locomotion 3.6・PairSolve 0.7・Bepu 0.6・RenderBridges 0.4
- 種 1 の 2.88 s: **5.1**（破片 0、GC0 0）: Control 3.7・DriveFighter 3.5・ApplyControl 3.5・FighterStanding 3.3・Locomotion 3.1・RenderBridges 1.2・PairSolve 0.8・Weapons 0.6・Bepu 0.6・SweepRun 0.4・RunCut 0.4・WeaponClash 0.4・KernelPrepare 0.4・KernelPrepareMiss 0.4・ContactClash 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **90.6**（ボクセル 65.8）
- 種 1 の 26.47 s（1588 フレーム目）: **9.2**（ボクセル 8.7）
- 種 1 の 0.02 s（1 フレーム目）: **6.5**（ボクセル 5.5）
- 種 1 の 26.93 s（1616 フレーム目）: **5.9**（ボクセル 5.9）
- 種 1 の 4.98 s（299 フレーム目）: **5.3**（ボクセル 2.1）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **9.2**、p99 2.5

## perf fistpair（2026-12-04 04:33、DESKTOP-2403GU4）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 11.6 s。物理 112・判断 78。
チェックサム（計測あり）: 9dcb48bb6c17b4dd / 計測なし: 9dcb48bb6c17b4dd（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.49 | 4.48 | 4.65 | 4.84 | 8.10 | 0.0% | 19 / 1 |
| 描画の詰め（CPU） | 0.27 | 0.14 | 0.59 | 1.75 | 88.41 | | |
| 　うちボクセル（FillVoxels） | 0.24 | 0.12 | 0.57 | 1.71 | 63.06 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 3.660 | 81.6% | 4.46 | 4.46 | 7.27 |
| 　Perception | 0.073 | 1.6% | 0.08 | 0.08 | 0.53 |
| 　BotRead | 0.155 | 3.4% | 0.35 | 0.35 | 3.63 |
| 　BotPerceive | 0.066 | 1.5% | 0.12 | 0.12 | 1.19 |
| 　BotRead2 | 0.011 | 0.3% | 0.15 | 0.15 | 3.45 |
| 　BotChoose | 0.006 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　BotExecute | 0.008 | 0.2% | 0.01 | 0.01 | 0.11 |
| 　DriveFighter | 3.413 | 76.1% | 4.00 | 4.00 | 6.02 |
| 　ApplyControl | 3.401 | 75.8% | 3.99 | 3.99 | 6.00 |
| 　FighterStamina | 0.090 | 2.0% | 0.28 | 0.28 | 2.58 |
| 　FighterStanding | 3.262 | 72.7% | 3.66 | 3.66 | 4.33 |
| 　Locomotion | 2.986 | 66.5% | 3.36 | 3.36 | 4.04 |
| 　PairLimbRows | 0.020 | 0.4% | 0.02 | 0.02 | 0.07 |
| 　PairSolve | 0.754 | 16.8% | 0.80 | 0.80 | 0.96 |
| 　DownBearing | 0.038 | 0.8% | 0.04 | 0.04 | 0.09 |
| 　ControlTail | 0.017 | 0.4% | 0.02 | 0.02 | 0.05 |
| PreBepu | 0.032 | 0.7% | 0.03 | 0.03 | 0.09 |
| 　Remember | 0.018 | 0.4% | 0.02 | 0.02 | 0.06 |
| Bepu | 0.644 | 14.4% | 0.66 | 0.66 | 0.80 |
| CanvasImpacts | 0.009 | 0.2% | 0.01 | 0.01 | 0.03 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.108 | 2.4% | 0.11 | 0.11 | 0.22 |
| 　MayTouch | 0.025 | 0.5% | 0.02 | 0.02 | 0.08 |
| 　WeaponClash | 0.009 | 0.2% | 0.01 | 0.01 | 0.09 |
| 　ContactOther | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　ContactClash | 0.002 | 0.1% | 0.01 | 0.01 | 0.08 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| FighterSplit | 0.016 | 0.4% | 0.02 | 0.02 | 1.51 |
| After | 0.007 | 0.2% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.002 | 0.1% | 0.00 | 0.00 | 0.04 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.109 | 2.4% | 0.11 | 0.11 | 8.54 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RenderBridges | 0.127 | 2.8% | 0.27 | 0.27 | 50.65 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.001 / 0.00 | 19% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 16.0 / 16.0 | 0.0 / 0.0 | 0% | 0.002 / 0.01 | 81% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 103 | 1.72 | 8.1 | Control 7.3 | gen0 |  |
| 2 | 1726 | 28.77 | 7.2 | Control 6.3 | gen2 |  |
| 2 | 1601 | 26.68 | 5.7 | Control 4.8 | gen0 |  |
| 2 | 852 | 14.20 | 5.6 | Control 4.8 | gen0 |  |
| 2 | 727 | 12.12 | 5.5 | Control 4.7 | gen0 |  |
| 2 | 477 | 7.95 | 5.4 | Control 4.5 | gen0 |  |
| 2 | 602 | 10.03 | 5.3 | Control 4.5 | gen0 |  |
| 2 | 1476 | 24.60 | 5.3 | Control 4.5 | gen0 |  |
| 2 | 352 | 5.87 | 5.2 | Control 4.3 | gen0 |  |
| 2 | 1727 | 28.78 | 5.1 | Control 4.3 |  |  |
| 2 | 20 | 0.33 | 5.1 | Control 4.1 |  |  |
| 2 | 2101 | 35.02 | 5.1 | Control 4.3 | gen0 |  |
| 2 | 977 | 16.28 | 5.1 | Control 4.2 | gen0 |  |
| 2 | 19 | 0.32 | 5.0 | Control 4.1 |  |  |
| 2 | 1976 | 32.93 | 5.0 | Control 4.1 | gen0 |  |
| 2 | 1851 | 30.85 | 4.9 | Control 4.1 | gen0 |  |
| 2 | 2234 | 37.23 | 4.9 | Control 4.1 |  |  |
| 2 | 69 | 1.15 | 4.9 | Control 4.0 |  |  |
| 2 | 534 | 8.90 | 4.9 | Control 4.0 |  |  |
| 2 | 217 | 3.62 | 4.9 | Control 4.0 |  |  |
| 2 | 641 | 10.68 | 4.9 | Control 4.0 |  |  |
| 2 | 333 | 5.55 | 4.9 | Control 4.0 |  |  |
| 2 | 1386 | 23.10 | 4.9 | Control 4.0 |  |  |
| 2 | 428 | 7.13 | 4.8 | Control 4.0 |  |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 0 / 0、Candidates 0 / 0、ScanSamples 0 / 0、ChunksTested 0 / 0、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 0 / 0、DistanceRebuildCells 0 / 0、ChunksCleared 0 / 0、NearSweepsSelf 0 / 0、NearSweepsOther 0 / 0、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 0、CallsSelf 0 / 0、CallsOther 16 / 16、CallsRepass 0 / 0、CallsClash 16 / 16、SweepSamples 0 / 0、RunSamples 0 / 0

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 1.72 s: **8.1**（破片 0、GC0 1）: Control 7.3・BotRead 3.6・DriveFighter 3.5・ApplyControl 3.5・BotRead2 3.4・FighterStanding 3.4・Locomotion 3.1・PairSolve 0.8・Bepu 0.7
- 種 2 の 28.77 s: **7.2**（破片 0、GC0 2）: Control 6.3・DriveFighter 6.0・ApplyControl 6.0・FighterStanding 3.4・Locomotion 3.1・FighterStamina 2.6・PairSolve 0.8・Bepu 0.7
- 種 2 の 26.68 s: **5.7**（破片 0、GC0 1）: Control 4.8・DriveFighter 3.5・ApplyControl 3.4・FighterStanding 3.3・Locomotion 3.0・BotRead 1.3・BotPerceive 1.2・PairSolve 0.8・Bepu 0.6
- 種 2 の 14.20 s: **5.6**（破片 0、GC0 1）: Control 4.8・DriveFighter 4.5・ApplyControl 4.5・FighterStanding 4.3・Locomotion 4.0・PairSolve 0.8・Bepu 0.7
- 種 2 の 12.12 s: **5.5**（破片 0、GC0 1）: Control 4.7・DriveFighter 4.4・ApplyControl 4.4・FighterStanding 4.2・Locomotion 3.9・PairSolve 0.7・Bepu 0.7
- 種 2 の 7.95 s: **5.4**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.3・ApplyControl 4.2・FighterStanding 3.4・Locomotion 3.1・PairSolve 0.8・FighterStamina 0.8・Bepu 0.7
- 種 2 の 10.03 s: **5.3**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.2・ApplyControl 4.2・FighterStanding 4.0・Locomotion 3.7・PairSolve 0.7・Bepu 0.6
- 種 2 の 24.60 s: **5.3**（破片 0、GC0 1）: Control 4.5・DriveFighter 4.2・ApplyControl 4.2・FighterStanding 3.3・Locomotion 3.0・FighterStamina 0.9・PairSolve 0.7・Bepu 0.6
- 種 2 の 5.87 s: **5.2**（破片 0、GC0 1）: Control 4.3・DriveFighter 4.1・ApplyControl 4.1・FighterStanding 3.9・Locomotion 3.6・PairSolve 0.7・Bepu 0.6
- 種 2 の 28.78 s: **5.1**（破片 0、GC0 0）: Control 4.3・DriveFighter 4.0・ApplyControl 4.0・FighterStanding 3.8・Locomotion 3.5・PairSolve 0.8・Bepu 0.7

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **88.4**（ボクセル 63.1）
- 種 2 の 0.02 s（1 フレーム目）: **6.7**（ボクセル 5.8）
- 種 2 の 0.35 s（21 フレーム目）: **3.8**（ボクセル 3.8）
- 種 2 の 0.10 s（6 フレーム目）: **3.6**（ボクセル 3.5）
- 種 2 の 0.12 s（7 フレーム目）: **3.6**（ボクセル 3.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.7**、p99 1.7

