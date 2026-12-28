# 4 団体の番組・撲刀・手首の取り込みの速さ（2026-12-28、raytrek）

取り込みの前 `e86604840`・後 `76fbc17f1`・血の計算を削った版 `f945a09c6`。各 2 回の平均 [ms/フレーム]。

| 場面 | 前 | 後 | 削った版 |
|---|---:|---:|---:|
| 刀 種 1 | 2.41 | 2.66 | 2.62 |
| 刀 種 2 | 2.23 | 2.34 | 2.31 |
| 刀 種 3 | 2.79 | 2.87 | 2.77 |
| 6 人戦 種 1 | 6.05 | 7.84 | 7.76 |

血の計算（`PostWounds`）だけ:

| 場面 | 前 | 後 | 削った版 |
|---|---:|---:|---:|
| 刀 種 1 | 0.55 | 0.80 | 0.75 |
| 刀 種 2 | 0.36 | 0.47 | 0.42 |
| 刀 種 3 | 0.77 | 0.91 | 0.84 |
| 6 人戦 種 1 | 0.53 | 1.01 | 0.96 |

- 刀の種 2・3 は 3 つの版でチェックサムが同じ（同じ試合）。その 2 つで、増えた血の時間の 4〜5 割を取り戻した。残りは 0.07 ms。
- 効いたのは体を伝う血（`BloodBody`）で、空中の血（`BloodAir`）は実際の試合ではほとんど変わらない。出血だけを続ける試験（1.31 → 0.66 ms）ほどは効かない。
- 刀の種 1 と 6 人戦は前後で試合の流れが違うので、差をコードの重さとは読めない。6 人戦の増えた 1.8 ms のうち血は 0.5 ms で、p99 は 18.3 → 15.2 ms と軽い。
- 上限（`budget.json`）: 削った版でも刀の種 1・3（2.30）と 6 人戦（6.10）の平均が超える。刀の 2 つは取り込みの前から超えていた。上限は変えていない。

以下は 13 場面の生の記録（取り込みの後）。

## perf fist（2026-12-28 18:48、MIYAZAKI-RAYTRE）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 5.0 s。物理 179・判断 140。
チェックサム（計測あり）: 8e703a9d3bce1ded / 計測なし: 8e703a9d3bce1ded（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 1.37 | 1.23 | 2.33 | 2.98 | 3.75 | 0.0% | 25 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 1.25 | 1.10 | 2.18 | 2.85 | 4.44 | 0.0% | |
| 描画の詰め（CPU） | 0.65 | 0.60 | 1.02 | 1.31 | 28.76 | | |
| 　うちボクセル（FillVoxels） | 0.39 | 0.36 | 0.70 | 0.91 | 22.78 | | |
| 試合中の GC の止まり（15 フレーム） | 0.53 | | | | 1.54 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.447 | 32.7% | 0.73 | 0.73 | 2.54 |
| 　Perception | 0.066 | 4.8% | 0.10 | 0.10 | 0.88 |
| 　BotRead | 0.060 | 4.4% | 0.18 | 0.18 | 0.49 |
| 　BotPerceive | 0.024 | 1.8% | 0.14 | 0.14 | 0.45 |
| 　BotRead2 | 0.005 | 0.4% | 0.01 | 0.01 | 0.43 |
| 　BotChoose | 0.004 | 0.3% | 0.00 | 0.00 | 0.03 |
| 　BotExecute | 0.006 | 0.4% | 0.01 | 0.01 | 0.03 |
| 　DriveFighter | 0.309 | 22.6% | 0.43 | 0.43 | 2.01 |
| 　ApplyControl | 0.298 | 21.8% | 0.42 | 0.42 | 1.99 |
| 　FighterStamina | 0.046 | 3.4% | 0.08 | 0.08 | 0.19 |
| 　FighterStanding | 0.177 | 13.0% | 0.21 | 0.21 | 0.37 |
| 　FighterDown | 0.013 | 0.9% | 0.00 | 0.00 | 0.11 |
| 　ControlTail | 0.008 | 0.6% | 0.01 | 0.01 | 0.06 |
| PreBepu | 0.018 | 1.3% | 0.02 | 0.02 | 0.05 |
| 　Remember | 0.011 | 0.8% | 0.01 | 0.01 | 0.04 |
| Bepu | 0.444 | 32.5% | 0.64 | 0.64 | 0.89 |
| CanvasImpacts | 0.006 | 0.5% | 0.01 | 0.01 | 0.03 |
| FistHits | 0.002 | 0.2% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.283 | 20.7% | 1.48 | 1.48 | 1.84 |
| 　MayTouch | 0.011 | 0.8% | 0.02 | 0.02 | 0.09 |
| 　SweepSetup | 0.023 | 1.6% | 0.10 | 0.10 | 0.51 |
| 　SetupRelative | 0.007 | 0.5% | 0.02 | 0.02 | 0.03 |
| 　SetupFar | 0.006 | 0.5% | 0.02 | 0.02 | 0.04 |
| 　SweepRun | 0.101 | 7.4% | 0.86 | 0.86 | 1.22 |
| 　RunCut | 0.099 | 7.3% | 0.85 | 0.85 | 1.21 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.000 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.003 | 0.2% | 0.03 | 0.03 | 0.16 |
| 　Cut | 0.015 | 1.1% | 0.17 | 0.17 | 0.44 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　WeaponClash | 0.067 | 4.9% | 0.30 | 0.30 | 0.85 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.045 | 3.3% | 0.15 | 0.15 | 0.29 |
| 　ContactOther | 0.108 | 7.9% | 0.85 | 0.85 | 1.33 |
| 　ContactClash | 0.020 | 1.5% | 0.15 | 0.15 | 0.59 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.33 |
| LimbContacts | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| FighterSplit | 0.021 | 1.5% | 0.11 | 0.11 | 0.81 |
| After | 0.005 | 0.4% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.135 | 9.9% | 0.19 | 0.19 | 0.61 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostWounds | 0.133 | 9.7% | 0.19 | 0.19 | 0.60 |
| 　BloodGlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.018 | 1.3% | 0.02 | 0.02 | 0.10 |
| 　BloodAir | 0.009 | 0.6% | 0.01 | 0.01 | 0.08 |
| 　BloodBody | 0.038 | 2.8% | 0.05 | 0.05 | 0.26 |
| 　BloodFlow | 0.067 | 4.9% | 0.10 | 0.10 | 0.43 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.044 | 3.2% | 0.28 | 0.28 | 2.52 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.338 | 24.7% | 1.23 | 1.23 | 18.89 |
| 　KernelPrepare | 0.044 | 3.2% | 0.30 | 0.30 | 0.44 |
| 　KernelBlow | 0.054 | 3.9% | 0.54 | 0.54 | 0.80 |
| 　FinishReplay | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepareMiss | 0.020 | 1.4% | 0.08 | 0.08 | 0.25 |
| 　CacheDistance | 0.002 | 0.1% | 0.02 | 0.02 | 0.44 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.14 |
| 　BlowPatch | 0.006 | 0.4% | 0.05 | 0.05 | 0.10 |
| 　BlowStep | 0.001 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　BlowFinish | 0.008 | 0.6% | 0.07 | 0.07 | 0.14 |
| 　BloodPaint | 0.212 | 15.5% | 0.23 | 0.23 | 4.08 |
| （枠の外） | 0.005 | 0.4% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 7.7 / 21.6 | 7.2 / 30.8 | 87% | 0.108 / 0.85 | 85% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 2.4 / 6.8 | 1.0 / 4.6 | 13% | 0.020 / 0.15 | 15% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 3.7 | Control 2.5 |  |  |
| 1 | 667 | 11.12 | 3.6 | Weapons 1.8 | gen0 |  |
| 1 | 659 | 10.98 | 3.4 | Weapons 1.8 |  |  |
| 1 | 1053 | 17.55 | 3.4 | Weapons 1.7 |  | 拳 1 |
| 1 | 675 | 11.25 | 3.3 | Weapons 1.7 |  |  |
| 1 | 85 | 1.42 | 3.3 | Weapons 1.8 |  | 拳 1 |
| 1 | 663 | 11.05 | 3.2 | Weapons 1.7 |  |  |
| 1 | 1057 | 17.62 | 3.2 | Weapons 1.6 |  |  |
| 1 | 674 | 11.23 | 3.2 | Weapons 1.8 |  |  |
| 1 | 88 | 1.47 | 3.2 | Weapons 1.5 |  |  |
| 1 | 1577 | 26.28 | 3.2 | Weapons 1.2 | gen0 | 拳 1 |
| 1 | 87 | 1.45 | 3.1 | Weapons 1.4 |  |  |
| 1 | 1061 | 17.68 | 3.1 | Weapons 1.4 |  |  |
| 1 | 2359 | 39.32 | 3.1 | Weapons 1.6 |  |  |
| 1 | 1055 | 17.58 | 3.1 | Weapons 1.5 |  |  |
| 1 | 661 | 11.02 | 3.1 | Weapons 1.6 |  |  |
| 1 | 1059 | 17.65 | 3.1 | Weapons 1.4 |  |  |
| 1 | 366 | 6.10 | 3.1 | Weapons 1.8 |  | 拳 1 ・ 削り 1 |
| 1 | 664 | 11.07 | 3.1 | Weapons 1.7 |  |  |
| 1 | 2371 | 39.52 | 3.0 | Weapons 1.3 |  |  |
| 1 | 2367 | 39.45 | 3.0 | Weapons 1.1 |  |  |
| 1 | 2361 | 39.35 | 3.0 | Weapons 1.2 |  |  |
| 1 | 666 | 11.10 | 3.0 | Weapons 1.6 |  |  |
| 1 | 442 | 7.37 | 3.0 | Weapons 1.3 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 6.23 | 4.4 | 0.0（0） | 2.5 |  |
| 1 | 0.00 | 4.0 | 0.1（1） | 3.7 |  |
| 1 | 1.53 | 3.8 | 0.0（0） | 1.8 |  |
| 1 | 17.62 | 3.5 | 0.0（0） | 3.2 |  |
| 1 | 4.00 | 3.5 | 0.0（0） | 1.2 |  |
| 1 | 17.55 | 3.5 | 0.0（0） | 3.4 | 拳 1 |
| 1 | 10.90 | 3.3 | 0.0（0） | 2.2 |  |
| 1 | 11.07 | 3.2 | 0.0（0） | 3.1 |  |
| 1 | 1.42 | 3.1 | 0.0（0） | 3.3 | 拳 1 |
| 1 | 11.02 | 3.1 | 0.0（0） | 3.1 |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 8 / 35、Candidates 1036 / 9611、ScanSamples 34 / 144、ChunksTested 16 / 153、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 12 / 184、DistanceRebuildCells 84 / 954、ChunksCleared 2 / 16、NearSweepsSelf 0 / 0、NearSweepsOther 7 / 31、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 5、CallsSelf 0 / 0、CallsOther 8 / 22、CallsRepass 0 / 0、CallsClash 2 / 7、SweepSamples 4 / 40、RunSamples 1 / 9

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **3.7**（破片 0、GC0 0）: RenderBridges 18.9・Control 2.5・RenderParts 2.5・DriveFighter 2.0・ApplyControl 2.0・FighterSplit 0.8・Bepu 0.3
- 種 1 の 11.12 s: **3.6**（破片 0、GC0 1）: Weapons 1.8・ContactOther 1.3・Control 0.9・SweepRun 0.7・RunCut 0.7・Bepu 0.6・SweepSetup 0.5・RenderBridges 0.4・KernelBlow 0.4・BotRead 0.4・DriveFighter 0.4・ApplyControl 0.3・BotPerceive 0.3・KernelPrepare 0.3
- 種 1 の 10.98 s: **3.4**（破片 0、GC0 0）: Weapons 1.8・ContactOther 1.3・SweepRun 1.2・RunCut 1.2・KernelBlow 0.8・Bepu 0.6・Control 0.6・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.4・RenderBridges 0.4
- 種 1 の 17.55 s: **3.4**（破片 0、GC0 0）: Weapons 1.7・SweepRun 0.9・RunCut 0.9・ContactOther 0.9・Control 0.8・KernelBlow 0.6・Bepu 0.6・RenderBridges 0.5・RenderParts 0.4・BotRead 0.4・Cut 0.4・DriveFighter 0.3・WeaponClash 0.3・BotPerceive 0.3・ApplyControl 0.3
- 種 1 の 11.25 s: **3.3**（破片 0、GC0 0）: Weapons 1.7・SweepRun 1.0・RunCut 1.0・ContactOther 0.8・Bepu 0.8・KernelBlow 0.7・Control 0.5・WeaponClash 0.5・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3
- 種 1 の 1.42 s: **3.3**（破片 0、GC0 0）: Weapons 1.8・ContactOther 0.9・RenderBridges 0.8・SweepRun 0.8・RenderParts 0.8・RunCut 0.8・Bepu 0.7・BloodPaint 0.6・Control 0.6・Cut 0.4・KernelBlow 0.4・KernelPrepare 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 11.05 s: **3.2**（破片 0、GC0 0）: Weapons 1.7・ContactOther 1.1・SweepRun 1.0・RunCut 1.0・Bepu 0.6・KernelBlow 0.6・Control 0.6・RenderBridges 0.5・DriveFighter 0.4・KernelPrepare 0.4・ApplyControl 0.4
- 種 1 の 17.62 s: **3.2**（破片 0、GC0 0）: Weapons 1.6・SweepRun 1.1・RunCut 1.1・ContactOther 1.1・Control 0.8・KernelBlow 0.7・Bepu 0.5・DriveFighter 0.4・KernelPrepare 0.4・ApplyControl 0.4・RenderBridges 0.3・WeaponClash 0.3
- 種 1 の 11.23 s: **3.2**（破片 0、GC0 0）: Weapons 1.8・SweepRun 1.0・RunCut 1.0・ContactOther 0.9・Bepu 0.7・KernelBlow 0.6・Control 0.5・RenderBridges 0.4・WeaponClash 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.4
- 種 1 の 1.47 s: **3.2**（破片 0、GC0 0）: Weapons 1.5・ContactOther 1.0・SweepRun 1.0・RunCut 0.9・Control 0.8・RenderBridges 0.8・Bepu 0.7・KernelBlow 0.5・KernelPrepare 0.4・BloodPaint 0.4・BotRead 0.4・DriveFighter 0.4・ApplyControl 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **28.8**（ボクセル 22.8）
- 種 1 の 0.02 s（1 フレーム目）: **6.6**（ボクセル 2.4）
- 種 1 の 2.05 s（123 フレーム目）: **3.7**（ボクセル 3.1）
- 種 1 の 1.42 s（85 フレーム目）: **2.2**（ボクセル 1.6）
- 種 1 の 1.62 s（97 フレーム目）: **2.1**（ボクセル 1.6）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.6**、p99 1.3

予算の内: fist 種 1


他のプロセスの CPU: 2 秒に最大 1.22 秒（いちばん使った物 System:0.13、4 標本、上限 2.0）。

## perf katana（2026-12-28 19:06、MIYAZAKI-RAYTRE）

種 1 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.4 s。物理 179・判断 140。
チェックサム（計測あり）: cdf75ab21d6e88ec / 計測なし: cdf75ab21d6e88ec（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.85 | 2.78 | 5.21 | 7.09 | 11.01 | 0.0% | 42 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.66 | 2.65 | 4.84 | 6.18 | 9.78 | 0.0% | |
| 描画の詰め（CPU） | 1.43 | 1.24 | 2.47 | 2.86 | 30.73 | | |
| 　うちボクセル（FillVoxels） | 0.38 | 0.32 | 0.77 | 1.17 | 24.70 | | |
| 試合中の GC の止まり（30 フレーム） | 0.45 | | | | 1.53 | | |
| 飛んでいる破片の数（描画の粒） | 174 | 190 | 401 | 462 | 491 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.581 | 20.4% | 0.90 | 0.90 | 2.78 |
| 　Perception | 0.097 | 3.4% | 0.21 | 0.21 | 0.55 |
| 　BotRead | 0.019 | 0.7% | 0.02 | 0.02 | 0.11 |
| 　DriveFighter | 0.451 | 15.9% | 0.65 | 0.65 | 2.68 |
| 　ApplyControl | 0.409 | 14.4% | 0.58 | 0.58 | 2.09 |
| 　FighterStamina | 0.066 | 2.3% | 0.09 | 0.09 | 0.19 |
| 　FighterStanding | 0.247 | 8.7% | 0.35 | 0.35 | 0.61 |
| 　FighterDown | 0.018 | 0.6% | 0.00 | 0.00 | 0.18 |
| 　ControlTail | 0.009 | 0.3% | 0.01 | 0.01 | 0.04 |
| PreBepu | 0.020 | 0.7% | 0.03 | 0.03 | 0.09 |
| 　Remember | 0.011 | 0.4% | 0.01 | 0.01 | 0.08 |
| Bepu | 0.464 | 16.3% | 0.62 | 0.62 | 1.13 |
| CanvasImpacts | 0.009 | 0.3% | 0.01 | 0.01 | 0.60 |
| FistHits | 0.001 | 0.0% | 0.00 | 0.00 | 0.03 |
| Weapons | 0.868 | 30.5% | 4.90 | 4.90 | 7.95 |
| 　MayTouch | 0.017 | 0.6% | 0.04 | 0.04 | 0.05 |
| 　SweepSetup | 0.064 | 2.2% | 0.26 | 0.26 | 0.90 |
| 　SetupRelative | 0.023 | 0.8% | 0.05 | 0.05 | 0.08 |
| 　SetupFar | 0.015 | 0.5% | 0.05 | 0.05 | 0.13 |
| 　SweepRun | 0.434 | 15.3% | 3.08 | 3.08 | 5.81 |
| 　RunCut | 0.417 | 14.7% | 2.89 | 2.89 | 5.38 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.014 | 0.5% | 0.18 | 0.18 | 0.41 |
| 　Snap | 0.089 | 3.1% | 0.41 | 0.41 | 0.67 |
| 　SnapFind | 0.088 | 3.1% | 0.41 | 0.41 | 0.67 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.02 | 0.16 |
| 　Cut | 0.013 | 0.5% | 0.10 | 0.10 | 1.38 |
| 　Debris | 0.002 | 0.1% | 0.03 | 0.03 | 0.06 |
| 　WeaponClash | 0.105 | 3.7% | 1.34 | 1.34 | 3.04 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　ClashPush | 0.005 | 0.2% | 0.00 | 0.00 | 0.10 |
| 　ContactSelf | 0.214 | 7.5% | 0.25 | 0.25 | 0.94 |
| 　ContactOther | 0.262 | 9.2% | 2.10 | 2.10 | 3.87 |
| 　ContactRepass | 0.023 | 0.8% | 0.11 | 0.11 | 0.40 |
| 　ContactClash | 0.096 | 3.4% | 1.32 | 1.32 | 3.00 |
| Disconnect | 0.002 | 0.1% | 0.03 | 0.03 | 0.16 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.047 | 1.6% | 0.13 | 0.13 | 1.14 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.841 | 29.5% | 1.38 | 1.38 | 3.17 |
| 　PostDebris | 0.015 | 0.5% | 0.02 | 0.02 | 0.07 |
| 　PostWounds | 0.823 | 28.9% | 1.35 | 1.35 | 3.13 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.098 | 3.5% | 0.19 | 0.19 | 1.25 |
| 　BloodAir | 0.184 | 6.5% | 0.27 | 0.27 | 0.50 |
| 　BloodBody | 0.312 | 10.9% | 0.52 | 0.52 | 1.16 |
| 　BloodFlow | 0.228 | 8.0% | 0.38 | 0.38 | 1.50 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.108 | 3.8% | 0.24 | 0.24 | 2.42 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.251 | 8.8% | 0.43 | 0.43 | 18.92 |
| 　KernelPrepare | 0.146 | 5.1% | 0.86 | 0.86 | 1.29 |
| 　KernelBlow | 0.268 | 9.4% | 2.01 | 2.01 | 4.27 |
| 　FinishReplay | 0.001 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　KernelPrepareMiss | 0.050 | 1.8% | 0.23 | 0.23 | 0.50 |
| 　CacheFilled | 0.002 | 0.1% | 0.09 | 0.09 | 0.53 |
| 　CacheDistance | 0.002 | 0.1% | 0.00 | 0.00 | 0.80 |
| 　CacheBeam | 0.002 | 0.1% | 0.02 | 0.02 | 0.14 |
| 　BlowOverlap | 0.015 | 0.5% | 0.22 | 0.22 | 0.67 |
| 　BlowGive | 0.001 | 0.0% | 0.02 | 0.02 | 0.10 |
| 　BlowPatch | 0.051 | 1.8% | 0.58 | 0.58 | 2.16 |
| 　BlowStep | 0.012 | 0.4% | 0.14 | 0.14 | 0.53 |
| 　BlowFinish | 0.032 | 1.1% | 0.12 | 0.12 | 0.35 |
| 　BloodPaint | 0.763 | 26.8% | 1.00 | 1.00 | 3.81 |
| （枠の外） | 0.008 | 0.3% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.9 / 3.2 | 3.8 / 4.6 | 10% | 0.214 / 0.25 | 7% |
| 相手の体（最初の掃き） | 3.7 / 9.9 | 5.0 / 21.8 | 46% | 0.262 / 2.10 | 56% |
| 掃き直し（2 回目以降） | 1.1 / 3.2 | 2.2 / 10.8 | 23% | 0.023 / 0.11 | 3% |
| 武器どうし | 2.0 / 5.8 | 2.0 / 10.3 | 22% | 0.096 / 1.32 | 35% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 715 | 11.92 | 11.0 | Weapons 7.9 |  | 削り 4 ・ セル 9 |
| 1 | 709 | 11.82 | 10.3 | Weapons 6.8 |  | 武器 2 ・ 削り 3 ・ セル 167 ・ 自傷 2 |
| 1 | 717 | 11.95 | 9.1 | Weapons 6.1 |  | 削り 2 ・ セル 22 |
| 1 | 937 | 15.62 | 8.8 | Weapons 5.3 |  | 削り 1 ・ セル 34 ・ 自傷 1 |
| 1 | 1587 | 26.45 | 8.7 | Weapons 4.1 |  | 削り 2 ・ セル 12 ・ 自傷 1 ・ 落ちた破片 2 |
| 1 | 716 | 11.93 | 8.6 | Weapons 6.6 |  | 削り 4 ・ セル 7 |
| 1 | 1571 | 26.18 | 8.3 | Weapons 3.9 | gen0 | 自傷 2 ・ 落ちた破片 2 |
| 1 | 941 | 15.68 | 8.2 | Weapons 4.8 |  | 削り 3 ・ セル 26 ・ 自傷 1 |
| 1 | 942 | 15.70 | 8.0 | Weapons 5.1 |  | 削り 1 ・ セル 5 ・ 自傷 1 |
| 1 | 1577 | 26.28 | 7.9 | Weapons 4.5 |  | 削り 1 ・ セル 35 ・ 自傷 2 ・ 落ちた破片 2 |
| 1 | 728 | 12.13 | 7.9 | Weapons 5.7 |  | 武器 2 ・ 削り 1 ・ セル 2 ・ 自傷 3 ・ 落ちた破片 2 |
| 1 | 1541 | 25.68 | 7.8 | Weapons 4.3 |  | 削り 1 ・ セル 2 ・ 自傷 1 |
| 1 | 1583 | 26.38 | 7.8 | Weapons 4.1 |  | 武器 1 ・ 削り 3 ・ セル 4 ・ 自傷 2 ・ 落ちた破片 9 |
| 1 | 939 | 15.65 | 7.6 | Weapons 4.0 |  | 削り 2 ・ セル 6 ・ 自傷 2 |
| 1 | 719 | 11.98 | 7.6 | Weapons 4.5 |  | 削り 3 ・ セル 6 |
| 1 | 940 | 15.67 | 7.5 | Weapons 4.9 |  | 削り 3 ・ セル 19 ・ 自傷 2 |
| 1 | 720 | 12.00 | 7.4 | Weapons 4.7 |  | 削り 2 ・ セル 2 ・ 自傷 1 |
| 1 | 1559 | 25.98 | 7.2 | Weapons 4.2 |  | 削り 1 ・ セル 3 ・ 自傷 2 |
| 1 | 963 | 16.05 | 7.2 | Weapons 3.6 |  | 武器 1 ・ 削り 2 ・ セル 8 ・ 自傷 2 |
| 1 | 359 | 5.98 | 7.2 | Weapons 4.8 |  | 武器 1 ・ 削り 2 ・ セル 74 ・ 自傷 2 ・ 落ちた破片 3 |
| 1 | 1552 | 25.87 | 7.2 | Weapons 4.5 |  | 削り 2 ・ セル 2 ・ 自傷 1 |
| 1 | 1555 | 25.92 | 7.2 | Weapons 3.9 |  | 自傷 1 |
| 1 | 1557 | 25.95 | 7.1 | Weapons 4.1 |  | 削り 1 ・ セル 1 ・ 自傷 2 |
| 1 | 722 | 12.03 | 7.1 | Weapons 4.8 |  | 削り 4 ・ セル 5 ・ 自傷 1 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 11.92 | 9.8 | 0.0（0） | 11.0 | 削り 4 ・ セル 9 |
| 1 | 11.95 | 8.7 | 0.0（0） | 9.1 | 削り 2 ・ セル 22 |
| 1 | 11.82 | 8.4 | 0.0（0） | 10.3 | 武器 2 ・ 削り 3 ・ セル 167 ・ 自傷 2 |
| 1 | 12.03 | 8.1 | 0.0（0） | 7.1 | 削り 4 ・ セル 5 ・ 自傷 1 |
| 1 | 11.93 | 7.8 | 0.0（0） | 8.6 | 削り 4 ・ セル 7 |
| 1 | 26.38 | 7.4 | 0.0（0） | 7.8 | 武器 1 ・ 削り 3 ・ セル 4 ・ 自傷 2 ・ 落ちた破片 9 |
| 1 | 26.28 | 7.1 | 0.0（0） | 7.9 | 削り 1 ・ セル 35 ・ 自傷 2 ・ 落ちた破片 2 |
| 1 | 12.13 | 7.0 | 0.0（0） | 7.9 | 武器 2 ・ 削り 1 ・ セル 2 ・ 自傷 3 ・ 落ちた破片 2 |
| 1 | 22.28 | 6.9 | 0.0（0） | 3.7 | 武器 1 ・ 自傷 2 ・ 落ちた破片 1 |
| 1 | 25.98 | 6.9 | 0.0（0） | 7.2 | 削り 1 ・ セル 3 ・ 自傷 2 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 13 / 48、Candidates 2879 / 19321、ScanSamples 259 / 1221、ChunksTested 69 / 518、BridgeCells 0 / 0、FilledRebuildCells 1627 / 60648、BeamRebuildCells 56 / 863、DistanceRebuildCells 87 / 0、ChunksCleared 61 / 771、NearSweepsSelf 4 / 5、NearSweepsOther 5 / 22、NearSweepsRepass 2 / 11、NearSweepsClash 2 / 10、CallsSelf 3 / 3、CallsOther 4 / 10、CallsRepass 1 / 3、CallsClash 2 / 6、SweepSamples 54 / 356、RunSamples 7 / 63

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 11.92 s: **11.0**（破片 1、GC0 0）: Weapons 7.9・SweepRun 5.8・RunCut 5.4・KernelBlow 4.3・ContactOther 3.9・WeaponClash 3.0・ContactClash 3.0・BlowPatch 2.2・PostStep 1.4・PostWounds 1.3・KernelPrepare 1.1・RenderBridges 0.7・Control 0.7・BloodPaint 0.7・BlowOverlap 0.6・SweepSetup 0.6・Bepu 0.6・BloodBody 0.6・DriveFighter 0.6・ApplyControl 0.5・CacheFilled 0.5・Snap 0.4・SnapFind 0.4・RunMass 0.4・BloodFlow 0.3・BlowStep 0.3・FighterStanding 0.3
- 種 1 の 11.82 s: **10.3**（破片 1、GC0 0）: Weapons 6.8・SweepRun 4.6・RunCut 4.2・ContactOther 3.5・KernelBlow 3.1・PostStep 1.5・PostWounds 1.5・WeaponClash 1.1・ContactClash 1.1・Control 1.1・KernelPrepare 1.1・BlowPatch 0.8・BloodPaint 0.7・DriveFighter 0.7・Bepu 0.7・ApplyControl 0.7・BloodBody 0.6・BlowOverlap 0.5・RenderParts 0.5・BlowStep 0.5・ContactSelf 0.4・FighterStanding 0.4・BloodFlow 0.4・KernelPrepareMiss 0.4・RenderBridges 0.4・Snap 0.4・SnapFind 0.3・Cut 0.3・Perception 0.3
- 種 1 の 11.95 s: **9.1**（破片 1、GC0 0）: Weapons 6.1・SweepRun 3.7・RunCut 3.4・WeaponClash 2.7・ContactClash 2.7・KernelBlow 2.4・ContactOther 2.2・PostStep 1.4・PostWounds 1.4・KernelPrepare 1.0・BlowPatch 0.8・BloodPaint 0.8・Control 0.7・SweepSetup 0.6・BloodBody 0.6・Snap 0.6・SnapFind 0.6・Bepu 0.6・DriveFighter 0.5・ApplyControl 0.5・CacheFilled 0.5・RenderBridges 0.4・BloodFlow 0.4・RunMass 0.3
- 種 1 の 15.62 s: **8.8**（破片 1、GC0 0）: Weapons 5.3・SweepRun 3.9・RunCut 3.8・ContactOther 3.1・KernelBlow 2.6・PostStep 1.7・PostWounds 1.7・BloodPaint 1.3・KernelPrepare 1.2・WeaponClash 1.1・ContactClash 1.0・Control 1.0・BlowPatch 0.9・BloodBody 0.8・Bepu 0.7・DriveFighter 0.7・ApplyControl 0.6・BloodFlow 0.6・FighterStanding 0.4・Snap 0.3・SnapFind 0.3・BlowOverlap 0.3
- 種 1 の 26.45 s: **8.7**（破片 1、GC0 0）: Weapons 4.1・PostStep 3.2・PostWounds 3.1・SweepRun 2.3・RunCut 2.2・ContactOther 1.6・BloodPaint 1.5・KernelBlow 1.4・BloodFlow 1.3・BloodBody 1.1・WeaponClash 0.9・ContactClash 0.9・KernelPrepare 0.7・Control 0.7・RenderBridges 0.6・DriveFighter 0.6・ApplyControl 0.5・Bepu 0.4・BlowPatch 0.4・BloodAir 0.4・BloodRead 0.4・KernelPrepareMiss 0.3・FighterSplit 0.3・FighterStanding 0.3
- 種 1 の 11.93 s: **8.6**（破片 1、GC0 0）: Weapons 6.6・SweepRun 4.5・RunCut 4.1・WeaponClash 3.0・ContactClash 3.0・KernelBlow 2.8・ContactOther 2.5・KernelPrepare 1.3・BlowPatch 1.3・Control 0.8・Bepu 0.7・SweepSetup 0.6・DriveFighter 0.6・ApplyControl 0.5・Snap 0.5・KernelPrepareMiss 0.5・SnapFind 0.5・CacheFilled 0.5・BlowOverlap 0.4・RunMass 0.4・RenderBridges 0.4・PostStep 0.4・PostWounds 0.3・BloodPaint 0.3・FighterStanding 0.3
- 種 1 の 26.18 s: **8.3**（破片 1、GC0 1）: Weapons 3.9・PostStep 2.0・PostWounds 2.0・SweepRun 1.8・RunCut 1.8・ContactOther 1.8・BloodPaint 1.5・Control 1.5・KernelBlow 1.2・DriveFighter 1.1・ApplyControl 1.0・BloodBody 0.8・Bepu 0.7・BloodFlow 0.7・KernelPrepare 0.6・ContactSelf 0.5・Perception 0.4・FighterStanding 0.4・Snap 0.4・SnapFind 0.3・BloodAir 0.3
- 種 1 の 15.68 s: **8.2**（破片 1、GC0 0）: Weapons 4.8・SweepRun 3.2・RunCut 2.9・ContactOther 2.2・KernelBlow 2.0・PostStep 1.6・PostWounds 1.5・WeaponClash 1.4・ContactClash 1.4・BloodPaint 1.3・Control 1.0・KernelPrepare 0.8・BloodBody 0.7・Bepu 0.7・DriveFighter 0.6・RenderParts 0.6・ApplyControl 0.6・BloodFlow 0.5・Snap 0.5・SnapFind 0.5・BlowPatch 0.4・Perception 0.4・FighterStanding 0.4・RenderBridges 0.3・RunMass 0.3
- 種 1 の 15.70 s: **8.0**（破片 1、GC0 0）: Weapons 5.1・SweepRun 3.2・RunCut 3.0・ContactOther 2.2・KernelBlow 2.0・WeaponClash 1.4・ContactClash 1.4・Control 1.3・KernelPrepare 1.0・BloodPaint 0.8・Bepu 0.8・DriveFighter 0.7・ApplyControl 0.7・Perception 0.6・RenderBridges 0.5・PostStep 0.5・PostWounds 0.5・Snap 0.5・SnapFind 0.5・BlowPatch 0.5・FighterStanding 0.4・RenderParts 0.3・BloodAir 0.3
- 種 1 の 26.28 s: **7.9**（破片 1、GC0 0）: Weapons 4.5・SweepRun 3.1・RunCut 3.1・ContactOther 2.9・KernelBlow 2.5・PostStep 2.0・PostWounds 2.0・BloodPaint 1.5・BloodBody 0.9・BlowPatch 0.8・BloodFlow 0.7・BlowOverlap 0.7・Control 0.6・RenderBridges 0.6・KernelPrepare 0.6・DriveFighter 0.5・BlowStep 0.5・ApplyControl 0.5・Bepu 0.5・ContactSelf 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **30.7**（ボクセル 24.7）
- 種 1 の 0.03 s（2 フレーム目）: **4.4**（ボクセル 0.6）
- 種 1 の 28.48 s（1709 フレーム目）: **3.6**（ボクセル 0.7）
- 種 1 の 38.98 s（2339 フレーム目）: **3.3**（ボクセル 0.9）
- 種 1 の 27.98 s（1679 フレーム目）: **3.2**（ボクセル 0.9）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **4.4**、p99 2.9

**予算超え**: katana 種 1: 平均 2.66 > 2.30 ms、p99 6.18 > 6.00 ms


他のプロセスの CPU: 2 秒に最大 1.36 秒（いちばん使った物 svchost.exe:0.22、5 標本、上限 2.0）。

## perf katana（2026-12-28 19:31、MIYAZAKI-RAYTRE）

種 2 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 8.6 s。物理 179・判断 140。
チェックサム（計測あり）: cea93f32853b4f89 / 計測なし: cea93f32853b4f89（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.45 | 2.26 | 4.70 | 6.12 | 12.94 | 0.0% | 40 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.47 | 2.25 | 4.73 | 6.43 | 11.21 | 0.0% | |
| 描画の詰め（CPU） | 1.07 | 0.96 | 1.72 | 2.09 | 31.15 | | |
| 　うちボクセル（FillVoxels） | 0.38 | 0.32 | 0.71 | 1.09 | 25.11 | | |
| 試合中の GC の止まり（23 フレーム） | 0.46 | | | | 1.53 | | |
| 飛んでいる破片の数（描画の粒） | 124 | 108 | 318 | 318 | 318 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.562 | 22.9% | 0.73 | 0.73 | 2.95 |
| 　Perception | 0.110 | 4.5% | 0.22 | 0.22 | 0.75 |
| 　BotRead | 0.008 | 0.3% | 0.01 | 0.01 | 0.06 |
| 　DriveFighter | 0.432 | 17.6% | 0.49 | 0.49 | 2.81 |
| 　ApplyControl | 0.394 | 16.1% | 0.43 | 0.43 | 2.21 |
| 　FighterStamina | 0.068 | 2.8% | 0.07 | 0.07 | 0.20 |
| 　FighterStanding | 0.248 | 10.1% | 0.27 | 0.27 | 0.42 |
| 　ControlTail | 0.008 | 0.3% | 0.01 | 0.01 | 0.29 |
| PreBepu | 0.020 | 0.8% | 0.02 | 0.02 | 0.34 |
| 　Remember | 0.010 | 0.4% | 0.01 | 0.01 | 0.04 |
| Bepu | 0.417 | 17.0% | 0.84 | 0.84 | 7.88 |
| CanvasImpacts | 0.007 | 0.3% | 0.01 | 0.01 | 0.03 |
| FistHits | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.907 | 37.0% | 5.16 | 5.16 | 7.99 |
| 　MayTouch | 0.019 | 0.8% | 0.03 | 0.03 | 0.09 |
| 　SweepSetup | 0.076 | 3.1% | 0.25 | 0.25 | 0.89 |
| 　SetupRelative | 0.029 | 1.2% | 0.05 | 0.05 | 0.13 |
| 　SetupFar | 0.017 | 0.7% | 0.05 | 0.05 | 0.09 |
| 　SweepRun | 0.448 | 18.3% | 3.45 | 3.45 | 5.99 |
| 　RunCut | 0.434 | 17.7% | 3.24 | 3.24 | 5.62 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.011 | 0.5% | 0.20 | 0.20 | 0.41 |
| 　Snap | 0.093 | 3.8% | 0.37 | 0.37 | 0.61 |
| 　SnapFind | 0.092 | 3.8% | 0.37 | 0.37 | 0.61 |
| 　Bend | 0.002 | 0.1% | 0.02 | 0.02 | 0.16 |
| 　Cut | 0.011 | 0.5% | 0.09 | 0.09 | 0.41 |
| 　Debris | 0.001 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　WeaponClash | 0.116 | 4.7% | 0.98 | 0.98 | 2.32 |
| 　ClashAfter | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　ClashPush | 0.003 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　ContactSelf | 0.236 | 9.6% | 0.13 | 0.13 | 1.20 |
| 　ContactOther | 0.256 | 10.5% | 2.89 | 2.89 | 4.95 |
| 　ContactRepass | 0.027 | 1.1% | 0.13 | 0.13 | 0.44 |
| 　ContactClash | 0.106 | 4.3% | 0.96 | 0.96 | 2.26 |
| Disconnect | 0.002 | 0.1% | 0.03 | 0.03 | 0.17 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 1.03 |
| FighterSplit | 0.046 | 1.9% | 0.23 | 0.23 | 1.25 |
| After | 0.005 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.476 | 19.4% | 0.67 | 0.67 | 2.69 |
| 　PostDebris | 0.010 | 0.4% | 0.02 | 0.02 | 0.05 |
| 　PostWounds | 0.464 | 18.9% | 0.65 | 0.65 | 2.68 |
| 　BloodGlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.039 | 1.6% | 0.06 | 0.06 | 1.62 |
| 　BloodAir | 0.065 | 2.7% | 0.05 | 0.05 | 0.21 |
| 　BloodBody | 0.226 | 9.2% | 0.33 | 0.33 | 1.05 |
| 　BloodFlow | 0.133 | 5.4% | 0.22 | 0.22 | 0.74 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| 　RenderParts | 0.115 | 4.7% | 0.17 | 0.17 | 2.40 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.244 | 10.0% | 0.59 | 0.59 | 19.34 |
| 　KernelPrepare | 0.160 | 6.5% | 0.77 | 0.77 | 1.24 |
| 　KernelBlow | 0.271 | 11.0% | 2.46 | 2.46 | 4.48 |
| 　FinishReplay | 0.001 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.057 | 2.3% | 0.26 | 0.26 | 0.57 |
| 　CacheFilled | 0.003 | 0.1% | 0.07 | 0.07 | 0.46 |
| 　CacheDistance | 0.002 | 0.1% | 0.03 | 0.03 | 0.78 |
| 　CacheBeam | 0.001 | 0.1% | 0.02 | 0.02 | 0.14 |
| 　BlowOverlap | 0.011 | 0.5% | 0.32 | 0.32 | 0.81 |
| 　BlowGive | 0.001 | 0.0% | 0.03 | 0.03 | 0.08 |
| 　BlowPatch | 0.050 | 2.0% | 0.88 | 0.88 | 2.07 |
| 　BlowStep | 0.010 | 0.4% | 0.21 | 0.21 | 0.51 |
| 　BlowFinish | 0.033 | 1.4% | 0.10 | 0.10 | 0.48 |
| 　BloodPaint | 0.489 | 19.9% | 0.62 | 0.62 | 4.13 |
| （枠の外） | 0.006 | 0.3% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.3 / 2.6 | 3.5 / 3.1 | 6% | 0.236 / 0.13 | 3% |
| 相手の体（最初の掃き） | 4.5 / 11.5 | 5.6 / 24.8 | 49% | 0.256 / 2.89 | 70% |
| 掃き直し（2 回目以降） | 1.3 / 3.0 | 2.7 / 12.2 | 24% | 0.027 / 0.13 | 3% |
| 武器どうし | 6.3 / 8.2 | 3.4 / 10.7 | 21% | 0.106 / 0.96 | 23% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 2345 | 39.08 | 12.9 | Bepu 7.9 |  |  |
| 2 | 2337 | 38.95 | 11.2 | Weapons 8.0 |  | 削り 5 ・ セル 36 |
| 2 | 2333 | 38.88 | 10.5 | Weapons 7.6 | gen0 | 削り 5 ・ セル 47 |
| 2 | 1513 | 25.22 | 8.8 | Weapons 6.5 |  | 削り 3 ・ セル 41 ・ 自傷 1 |
| 2 | 1769 | 29.48 | 8.7 | Weapons 4.5 |  | 自傷 1 ・ 落ちた破片 3 |
| 2 | 2336 | 38.93 | 8.5 | Weapons 6.3 |  | 削り 6 ・ セル 22 |
| 2 | 2335 | 38.92 | 8.0 | Weapons 5.3 |  | 削り 2 ・ セル 5 ・ 骨折 1 |
| 2 | 367 | 6.12 | 8.0 | Weapons 5.9 |  | 削り 4 ・ セル 157 ・ 自傷 2 |
| 2 | 1753 | 29.22 | 7.6 | Weapons 4.9 |  | 削り 3 ・ セル 27 |
| 2 | 1339 | 22.32 | 7.5 | Weapons 5.0 |  | 削り 2 ・ セル 17 ・ 落ちた破片 1 |
| 2 | 114 | 1.90 | 7.2 | Weapons 5.4 |  | 削り 5 ・ セル 20 ・ 自傷 1 ・ 骨折 1 |
| 2 | 368 | 6.13 | 7.2 | Weapons 5.7 |  | 削り 1 ・ セル 37 ・ 自傷 1 |
| 2 | 366 | 6.10 | 7.0 | Weapons 5.4 |  | 削り 3 ・ セル 64 ・ 自傷 1 |
| 2 | 2338 | 38.97 | 6.8 | Weapons 5.1 |  | 削り 3 ・ セル 14 |
| 2 | 1521 | 25.35 | 6.8 | Weapons 4.4 |  | 削り 2 ・ セル 5 |
| 2 | 115 | 1.92 | 6.7 | Weapons 5.0 |  | 削り 5 ・ セル 78 |
| 2 | 2332 | 38.87 | 6.6 | Weapons 5.2 |  | 武器 1 ・ 削り 2 ・ セル 14 ・ 自傷 2 |
| 2 | 1517 | 25.28 | 6.6 | Weapons 4.4 |  | 削り 1 ・ セル 4 ・ 自傷 1 |
| 2 | 111 | 1.85 | 6.6 | Weapons 4.7 | gen0 | 削り 6 ・ セル 121 ・ 自傷 1 |
| 2 | 109 | 1.82 | 6.5 | Weapons 5.1 |  | 削り 4 ・ セル 201 ・ 自傷 1 |
| 2 | 113 | 1.88 | 6.4 | Weapons 4.8 |  | 削り 4 ・ セル 18 ・ 自傷 1 |
| 2 | 1519 | 25.32 | 6.4 | Weapons 3.5 |  | 削り 2 ・ セル 10 |
| 2 | 883 | 14.72 | 6.2 | Weapons 4.2 |  | 削り 2 ・ セル 3 ・ 自傷 2 |
| 2 | 373 | 6.22 | 6.1 | Weapons 4.4 |  | 削り 2 ・ セル 3 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 2 | 38.88 | 11.2 | 0.0（0） | 10.5 | 削り 5 ・ セル 47 |
| 2 | 38.95 | 11.2 | 0.0（0） | 11.2 | 削り 5 ・ セル 36 |
| 2 | 38.93 | 8.7 | 0.0（0） | 8.5 | 削り 6 ・ セル 22 |
| 2 | 38.92 | 8.6 | 0.0（0） | 8.0 | 削り 2 ・ セル 5 ・ 骨折 1 |
| 2 | 25.22 | 8.4 | 0.0（0） | 8.8 | 削り 3 ・ セル 41 ・ 自傷 1 |
| 2 | 6.12 | 8.2 | 0.0（0） | 8.0 | 削り 4 ・ セル 157 ・ 自傷 2 |
| 2 | 1.05 | 8.2 | 0.0（0） | 2.1 | 自傷 2 |
| 2 | 1.82 | 7.8 | 0.0（0） | 6.5 | 削り 4 ・ セル 201 ・ 自傷 1 |
| 2 | 1.90 | 7.6 | 0.0（0） | 7.2 | 削り 5 ・ セル 20 ・ 自傷 1 ・ 骨折 1 |
| 2 | 38.87 | 7.6 | 0.0（0） | 6.6 | 武器 1 ・ 削り 2 ・ セル 14 ・ 自傷 2 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 15 / 51、Candidates 3169 / 16788、ScanSamples 288 / 1195、ChunksTested 72 / 527、BridgeCells 0 / 0、FilledRebuildCells 1711 / 47952、BeamRebuildCells 49 / 979、DistanceRebuildCells 90 / 1349、ChunksCleared 67 / 496、NearSweepsSelf 4 / 3、NearSweepsOther 6 / 25、NearSweepsRepass 3 / 12、NearSweepsClash 3 / 11、CallsSelf 3 / 3、CallsOther 4 / 11、CallsRepass 1 / 3、CallsClash 6 / 8、SweepSamples 57 / 316、RunSamples 6 / 92

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 39.08 s: **12.9**（破片 2、GC0 0）: Bepu 7.9・Weapons 2.7・SweepRun 1.7・RunCut 1.7・ContactOther 1.3・PostStep 1.1・PostWounds 1.1・BloodPaint 1.0・Control 1.0・KernelBlow 1.0・WeaponClash 0.7・DriveFighter 0.7・ContactClash 0.7・ApplyControl 0.7・KernelPrepare 0.6・BloodBody 0.6・BloodFlow 0.4・FighterStanding 0.4
- 種 2 の 38.95 s: **11.2**（破片 2、GC0 0）: Weapons 8.0・SweepRun 6.0・RunCut 5.6・ContactOther 4.7・KernelBlow 4.4・WeaponClash 2.2・ContactClash 2.2・BlowPatch 1.7・KernelPrepare 1.2・PostStep 1.1・PostWounds 1.1・BloodPaint 0.9・Bepu 0.7・Control 0.7・Snap 0.6・BloodBody 0.6・SnapFind 0.6・BlowOverlap 0.6・FighterSplit 0.5・DriveFighter 0.5・RenderBridges 0.5・ApplyControl 0.5・SweepSetup 0.4・BloodFlow 0.4・KernelPrepareMiss 0.4・RunMass 0.4・BlowStep 0.3
- 種 2 の 38.88 s: **10.5**（破片 1、GC0 1）: Weapons 7.6・SweepRun 5.8・RunCut 5.5・ContactOther 4.9・KernelBlow 4.5・BlowPatch 2.1・WeaponClash 1.4・ContactClash 1.4・PostStep 1.1・PostWounds 1.1・KernelPrepare 1.0・BloodPaint 0.9・BlowOverlap 0.8・Bepu 0.6・RenderBridges 0.6・BloodBody 0.6・KernelPrepareMiss 0.6・Control 0.5・FighterSplit 0.5・BlowStep 0.5・DriveFighter 0.4・BloodFlow 0.4・Snap 0.4・SnapFind 0.4・ApplyControl 0.4・SweepSetup 0.4
- 種 2 の 25.22 s: **8.8**（破片 1、GC0 0）: Weapons 6.5・ContactOther 4.8・SweepRun 4.6・RunCut 4.5・KernelBlow 3.8・BlowPatch 1.5・PostStep 0.9・PostWounds 0.9・BloodPaint 0.9・Control 0.7・BlowOverlap 0.7・KernelPrepare 0.7・RenderBridges 0.6・BloodBody 0.6・BlowStep 0.4・DriveFighter 0.4・ApplyControl 0.4・Bepu 0.4・Snap 0.3・SnapFind 0.3
- 種 2 の 29.48 s: **8.7**（破片 1、GC0 0）: Weapons 4.5・ContactOther 2.4・SweepRun 2.1・RunCut 2.1・PostStep 2.0・PostWounds 2.0・KernelBlow 1.5・BloodPaint 1.4・Control 1.3・BloodBody 0.9・DriveFighter 0.8・BloodFlow 0.7・Bepu 0.7・ApplyControl 0.7・KernelPrepare 0.6・Perception 0.5・Snap 0.5・SnapFind 0.5・FighterStanding 0.4・RenderParts 0.4・BlowFinish 0.3
- 種 2 の 38.93 s: **8.5**（破片 2、GC0 0）: Weapons 6.3・SweepRun 4.5・ContactOther 4.1・RunCut 4.1・KernelBlow 3.1・BlowPatch 1.3・WeaponClash 1.1・ContactClash 1.1・KernelPrepare 0.9・RenderBridges 0.8・Bepu 0.7・Control 0.7・FighterSplit 0.6・DriveFighter 0.5・BloodPaint 0.5・KernelPrepareMiss 0.4・Snap 0.4・SnapFind 0.4・ApplyControl 0.4・SweepSetup 0.4・RunMass 0.4・BlowOverlap 0.4
- 種 2 の 38.92 s: **8.0**（破片 2、GC0 0）: Weapons 5.3・SweepRun 3.7・RunCut 3.6・ContactOther 3.1・KernelBlow 2.7・PostStep 1.2・PostWounds 1.2・BlowPatch 1.1・WeaponClash 1.0・ContactClash 1.0・BloodPaint 0.9・KernelPrepare 0.9・Bepu 0.7・BloodBody 0.6・Control 0.6・RenderBridges 0.6・DriveFighter 0.5・ApplyControl 0.4・BloodFlow 0.4・Snap 0.4・SnapFind 0.4・BlowOverlap 0.3
- 種 2 の 6.12 s: **8.0**（破片 1、GC0 0）: Weapons 5.9・SweepRun 4.2・RunCut 3.8・ContactOther 3.6・KernelBlow 3.1・BlowPatch 0.9・Control 0.8・KernelPrepare 0.7・WeaponClash 0.6・ContactClash 0.6・Bepu 0.5・RenderBridges 0.5・BlowStep 0.5・BlowOverlap 0.5・DriveFighter 0.4・PostStep 0.4・ContactSelf 0.4・PostWounds 0.4・ApplyControl 0.4・Snap 0.4・SnapFind 0.4・RunMass 0.3・RenderParts 0.3・KernelPrepareMiss 0.3・Perception 0.3
- 種 2 の 29.22 s: **7.6**（破片 1、GC0 0）: Weapons 4.9・ContactOther 3.5・SweepRun 3.2・RunCut 2.9・KernelBlow 2.3・PostStep 1.1・PostWounds 1.1・BloodPaint 1.1・BlowPatch 0.9・Control 0.9・RenderBridges 0.6・KernelPrepare 0.6・BloodBody 0.6・Bepu 0.5・DriveFighter 0.5・ApplyControl 0.5・Perception 0.3・BlowOverlap 0.3・BloodFlow 0.3・Snap 0.3・SnapFind 0.3
- 種 2 の 22.32 s: **7.5**（破片 1、GC0 0）: Weapons 5.0・SweepRun 3.3・RunCut 3.2・KernelBlow 2.3・ContactOther 2.1・WeaponClash 1.8・ContactClash 1.8・PostStep 1.0・PostWounds 1.0・KernelPrepare 0.9・BloodPaint 0.8・Control 0.7・BloodBody 0.6・RenderBridges 0.5・DriveFighter 0.5・Snap 0.5・SnapFind 0.5・Bepu 0.5・ApplyControl 0.5・BlowPatch 0.4・BloodFlow 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **31.2**（ボクセル 25.1）
- 種 2 の 0.03 s（2 フレーム目）: **4.8**（ボクセル 0.6）
- 種 2 の 0.02 s（1 フレーム目）: **3.2**（ボクセル 2.7）
- 種 2 の 18.98 s（1139 フレーム目）: **2.6**（ボクセル 1.7）
- 種 2 の 25.32 s（1519 フレーム目）: **2.6**（ボクセル 1.0）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **4.8**、p99 2.1

**予算超え**: katana 種 2: 平均 2.47 > 2.30 ms


他のプロセスの CPU: 2 秒に最大 1.47 秒（いちばん使った物 svchost.exe:0.73、5 標本、上限 2.0）。

## perf katana（2026-12-28 19:40、MIYAZAKI-RAYTRE）

種 3 × 最大 40 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.1 s。物理 179・判断 140。
チェックサム（計測あり）: c8dab99505d4318c / 計測なし: c8dab99505d4318c（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 3.04 | 2.89 | 5.45 | 6.78 | 9.33 | 0.0% | 44 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.84 | 2.79 | 5.07 | 6.35 | 8.28 | 0.0% | |
| 描画の詰め（CPU） | 1.95 | 1.95 | 3.16 | 3.52 | 32.14 | | |
| 　うちボクセル（FillVoxels） | 0.40 | 0.33 | 0.74 | 1.06 | 26.06 | | |
| 試合中の GC の止まり（39 フレーム） | 0.40 | | | | 1.34 | | |
| 飛んでいる破片の数（描画の粒） | 170 | 151 | 406 | 449 | 486 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.602 | 19.8% | 0.83 | 0.83 | 3.14 |
| 　Perception | 0.113 | 3.7% | 0.20 | 0.20 | 0.57 |
| 　BotRead | 0.013 | 0.4% | 0.01 | 0.01 | 0.08 |
| 　DriveFighter | 0.464 | 15.3% | 0.59 | 0.59 | 2.68 |
| 　ApplyControl | 0.422 | 13.9% | 0.53 | 0.53 | 2.64 |
| 　FighterStamina | 0.071 | 2.3% | 0.08 | 0.08 | 0.26 |
| 　FighterStanding | 0.255 | 8.4% | 0.31 | 0.31 | 0.68 |
| 　FighterDown | 0.003 | 0.1% | 0.00 | 0.00 | 0.14 |
| 　ControlTail | 0.010 | 0.3% | 0.01 | 0.01 | 0.06 |
| PreBepu | 0.021 | 0.7% | 0.03 | 0.03 | 0.13 |
| 　Remember | 0.011 | 0.4% | 0.01 | 0.01 | 0.12 |
| Bepu | 0.435 | 14.3% | 0.57 | 0.57 | 1.26 |
| CanvasImpacts | 0.008 | 0.3% | 0.01 | 0.01 | 0.56 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| Weapons | 0.958 | 31.5% | 3.71 | 3.71 | 5.76 |
| 　MayTouch | 0.021 | 0.7% | 0.04 | 0.04 | 0.11 |
| 　SweepSetup | 0.086 | 2.8% | 0.18 | 0.18 | 0.65 |
| 　SetupRelative | 0.032 | 1.0% | 0.06 | 0.06 | 0.16 |
| 　SetupFar | 0.020 | 0.7% | 0.05 | 0.05 | 0.09 |
| 　SweepRun | 0.469 | 15.4% | 2.28 | 2.28 | 4.23 |
| 　RunCut | 0.450 | 14.8% | 2.08 | 2.08 | 4.09 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.015 | 0.5% | 0.19 | 0.19 | 1.83 |
| 　Snap | 0.097 | 3.2% | 0.28 | 0.28 | 0.59 |
| 　SnapFind | 0.096 | 3.2% | 0.28 | 0.28 | 0.59 |
| 　Bend | 0.003 | 0.1% | 0.01 | 0.01 | 0.62 |
| 　Cut | 0.013 | 0.4% | 0.09 | 0.09 | 0.44 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　WeaponClash | 0.127 | 4.2% | 0.63 | 0.63 | 2.90 |
| 　ClashAfter | 0.001 | 0.0% | 0.00 | 0.00 | 0.04 |
| 　ClashPush | 0.004 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　ContactSelf | 0.247 | 8.1% | 0.21 | 0.21 | 0.82 |
| 　ContactOther | 0.270 | 8.9% | 1.86 | 1.86 | 3.65 |
| 　ContactRepass | 0.029 | 0.9% | 0.09 | 0.09 | 0.57 |
| 　ContactClash | 0.115 | 3.8% | 0.60 | 0.60 | 2.87 |
| Disconnect | 0.002 | 0.1% | 0.01 | 0.01 | 0.47 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.35 |
| FighterSplit | 0.046 | 1.5% | 0.11 | 0.11 | 1.18 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.950 | 31.2% | 2.40 | 2.40 | 5.08 |
| 　PostDebris | 0.014 | 0.5% | 0.02 | 0.02 | 0.06 |
| 　PostWounds | 0.932 | 30.7% | 2.38 | 2.38 | 5.05 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.081 | 2.7% | 0.14 | 0.14 | 0.56 |
| 　BloodAir | 0.181 | 5.9% | 0.25 | 0.25 | 0.48 |
| 　BloodBody | 0.259 | 8.5% | 0.71 | 0.71 | 1.35 |
| 　BloodFlow | 0.410 | 13.5% | 1.28 | 1.28 | 3.08 |
| 　PostSwings | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.118 | 3.9% | 0.22 | 0.22 | 2.46 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.258 | 8.5% | 0.44 | 0.44 | 19.69 |
| 　KernelPrepare | 0.169 | 5.6% | 0.54 | 0.54 | 1.09 |
| 　KernelBlow | 0.278 | 9.1% | 1.52 | 1.52 | 3.31 |
| 　FinishReplay | 0.002 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　KernelPrepareMiss | 0.063 | 2.1% | 0.19 | 0.19 | 0.53 |
| 　CacheFilled | 0.003 | 0.1% | 0.01 | 0.01 | 0.54 |
| 　CacheDistance | 0.002 | 0.1% | 0.00 | 0.00 | 0.54 |
| 　CacheBeam | 0.002 | 0.1% | 0.01 | 0.01 | 0.60 |
| 　BlowOverlap | 0.012 | 0.4% | 0.17 | 0.17 | 0.61 |
| 　BlowGive | 0.001 | 0.0% | 0.02 | 0.02 | 0.09 |
| 　BlowPatch | 0.052 | 1.7% | 0.46 | 0.46 | 1.23 |
| 　BlowStep | 0.010 | 0.3% | 0.12 | 0.12 | 0.52 |
| 　BlowFinish | 0.034 | 1.1% | 0.07 | 0.07 | 0.64 |
| 　BloodPaint | 1.287 | 42.3% | 1.50 | 1.50 | 4.28 |
| （枠の外） | 0.008 | 0.3% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.3 / 3.0 | 4.2 / 3.7 | 9% | 0.247 / 0.21 | 8% |
| 相手の体（最初の掃き） | 5.0 / 10.5 | 6.2 / 19.9 | 47% | 0.270 / 1.86 | 67% |
| 掃き直し（2 回目以降） | 1.3 / 2.5 | 2.7 / 9.5 | 23% | 0.029 / 0.09 | 3% |
| 武器どうし | 7.4 / 11.0 | 4.9 / 8.8 | 21% | 0.115 / 0.60 | 22% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 3 | 1457 | 24.28 | 9.3 | Weapons 4.4 |  | 削り 3 ・ セル 3 ・ 自傷 1 |
| 3 | 1789 | 29.82 | 9.1 | PostStep 4.0 |  | 削り 2 ・ セル 35 ・ 自傷 2 |
| 3 | 2257 | 37.62 | 9.0 | PostStep 5.1 |  | 武器 1 ・ 削り 1 ・ セル 8 ・ 自傷 1 |
| 3 | 2105 | 35.08 | 8.9 | PostStep 4.8 |  | 武器 1 ・ 削り 1 ・ セル 5 ・ 自傷 2 ・ 落ちた破片 3 |
| 3 | 2271 | 37.85 | 8.5 | Weapons 4.5 |  | 削り 2 ・ セル 2 |
| 3 | 1027 | 17.12 | 8.4 | Weapons 5.1 |  | 削り 3 ・ セル 39 ・ 自傷 1 |
| 3 | 1623 | 27.05 | 8.2 | Weapons 3.5 |  | 削り 2 ・ セル 20 ・ 自傷 2 |
| 3 | 1495 | 24.92 | 8.1 | Weapons 2.7 |  | 武器 1 ・ 削り 1 ・ セル 15 ・ 自傷 1 |
| 3 | 2075 | 34.58 | 8.1 | Weapons 4.5 |  | 武器 1 ・ 削り 1 ・ セル 5 ・ 自傷 1 |
| 3 | 1033 | 17.22 | 7.8 | Weapons 4.7 |  | 削り 3 ・ セル 22 ・ 自傷 3 |
| 3 | 1029 | 17.15 | 7.6 | Weapons 4.5 |  | 削り 1 ・ セル 2 ・ 自傷 1 |
| 3 | 1023 | 17.05 | 7.5 | Weapons 4.7 |  | 武器 1 ・ 削り 1 ・ セル 72 ・ 自傷 1 |
| 3 | 1024 | 17.07 | 7.4 | Weapons 5.8 |  | 削り 2 ・ セル 70 ・ 自傷 1 |
| 3 | 1669 | 27.82 | 7.4 | Weapons 3.8 |  | 削り 2 ・ セル 8 |
| 3 | 1025 | 17.08 | 7.2 | Weapons 4.3 |  | 削り 1 ・ セル 12 ・ 自傷 1 |
| 3 | 1665 | 27.75 | 7.1 | Weapons 3.4 |  | 削り 3 ・ セル 5 ・ 自傷 1 |
| 3 | 1911 | 31.85 | 7.0 | PostStep 4.5 |  | 自傷 3 ・ 落ちた破片 23 |
| 3 | 2073 | 34.55 | 7.0 | Weapons 3.6 |  | 自傷 1 |
| 3 | 1791 | 29.85 | 6.9 | PostStep 2.8 |  | 削り 1 ・ セル 12 ・ 自傷 2 |
| 3 | 809 | 13.48 | 6.9 | Weapons 4.2 |  | 武器 1 ・ 削り 1 ・ セル 36 |
| 3 | 117 | 1.95 | 6.9 | Weapons 5.4 |  | 削り 4 ・ セル 28 |
| 3 | 2267 | 37.78 | 6.8 | Weapons 2.6 |  | 削り 2 ・ セル 10 |
| 3 | 1827 | 30.45 | 6.8 | Weapons 2.8 |  | 削り 2 ・ セル 68 ・ 自傷 1 |
| 3 | 2273 | 37.88 | 6.8 | Weapons 3.0 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 3 | 17.25 | 8.3 | 0.0（0） | 6.1 | 削り 1 ・ セル 1 ・ 自傷 1 |
| 3 | 17.12 | 8.0 | 0.0（0） | 8.4 | 削り 3 ・ セル 39 ・ 自傷 1 |
| 3 | 17.22 | 7.7 | 0.0（0） | 7.8 | 削り 3 ・ セル 22 ・ 自傷 3 |
| 3 | 17.05 | 7.6 | 0.0（0） | 7.5 | 武器 1 ・ 削り 1 ・ セル 72 ・ 自傷 1 |
| 3 | 34.58 | 7.6 | 0.0（0） | 8.1 | 武器 1 ・ 削り 1 ・ セル 5 ・ 自傷 1 |
| 3 | 17.15 | 7.5 | 0.0（0） | 7.6 | 削り 1 ・ セル 2 ・ 自傷 1 |
| 3 | 17.07 | 7.5 | 0.0（0） | 7.4 | 削り 2 ・ セル 70 ・ 自傷 1 |
| 3 | 24.32 | 7.3 | 0.0（0） | 5.8 | 自傷 2 |
| 3 | 1.97 | 7.2 | 0.0（0） | 5.3 | 削り 1 ・ セル 30 |
| 3 | 24.35 | 7.2 | 0.0（0） | 5.3 | 武器 1 ・ 削り 1 ・ セル 5 ・ 自傷 2 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 18 / 42、Candidates 3155 / 10281、ScanSamples 380 / 1051、ChunksTested 73 / 362、BridgeCells 0 / 0、FilledRebuildCells 1904 / 6668、BeamRebuildCells 58 / 308、DistanceRebuildCells 103 / 0、ChunksCleared 64 / 460、NearSweepsSelf 4 / 4、NearSweepsOther 6 / 20、NearSweepsRepass 3 / 10、NearSweepsClash 5 / 9、CallsSelf 3 / 3、CallsOther 5 / 11、CallsRepass 1 / 3、CallsClash 7 / 11、SweepSamples 58 / 217、RunSamples 7 / 50

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 3 の 24.28 s: **9.3**（破片 1、GC0 0）: Weapons 4.4・ContactOther 3.4・SweepRun 3.2・PostStep 2.6・PostWounds 2.5・RunMass 1.8・BloodPaint 1.6・RunCut 1.3・BloodFlow 1.3・Control 1.2・DriveFighter 1.0・KernelBlow 0.9・ApplyControl 0.9・Bepu 0.8・BloodBody 0.7・FighterStanding 0.5・RenderBridges 0.5・KernelPrepare 0.4・BloodAir 0.4
- 種 3 の 29.82 s: **9.1**（破片 2、GC0 0）: PostStep 4.0・PostWounds 4.0・Weapons 3.4・BloodFlow 2.3・SweepRun 1.8・ContactOther 1.8・RunCut 1.6・KernelBlow 1.3・BloodPaint 1.2・BloodBody 1.1・Control 1.0・DriveFighter 0.6・ApplyControl 0.5・Bepu 0.5・ContactSelf 0.5・BlowPatch 0.4・BloodAir 0.4・Perception 0.3・KernelPrepare 0.3・FighterStanding 0.3
- 種 3 の 37.62 s: **9.0**（破片 2、GC0 0）: PostStep 5.1・PostWounds 5.0・BloodFlow 3.0・BloodPaint 2.7・Weapons 2.3・BloodBody 1.3・ContactOther 0.9・SweepRun 0.8・Control 0.8・RunCut 0.8・RenderBridges 0.7・DriveFighter 0.6・Bepu 0.6・ApplyControl 0.6・KernelBlow 0.6・BloodAir 0.4・FighterStanding 0.3
- 種 3 の 35.08 s: **8.9**（破片 2、GC0 0）: PostStep 4.8・PostWounds 4.8・BloodFlow 3.1・Weapons 2.8・BloodPaint 2.6・SweepRun 1.4・ContactOther 1.3・RunCut 1.3・BloodBody 1.2・KernelBlow 0.9・Control 0.8・DriveFighter 0.5・RenderParts 0.5・ApplyControl 0.5・RenderBridges 0.5・Bepu 0.4・KernelPrepare 0.4・ContactSelf 0.4・BloodAir 0.3
- 種 3 の 37.85 s: **8.5**（破片 2、GC0 0）: Weapons 4.5・ContactOther 3.3・SweepRun 3.1・RunCut 3.1・PostStep 2.4・PostWounds 2.3・BloodPaint 2.3・KernelBlow 2.2・BloodFlow 1.3・BlowPatch 1.2・KernelPrepare 0.8・BloodBody 0.8・Control 0.8・Bepu 0.7・DriveFighter 0.6・ApplyControl 0.5・RenderBridges 0.4・KernelPrepareMiss 0.3・FighterStanding 0.3
- 種 3 の 17.12 s: **8.4**（破片 1、GC0 0）: Weapons 5.1・ContactOther 3.7・SweepRun 3.6・RunCut 3.4・KernelBlow 3.0・PostStep 1.8・PostWounds 1.7・BloodPaint 0.9・BloodFlow 0.9・BlowPatch 0.9・Control 0.8・BloodBody 0.6・Bepu 0.5・DriveFighter 0.5・RenderBridges 0.5・ApplyControl 0.5・BlowOverlap 0.5・KernelPrepare 0.4・RenderParts 0.4・BlowStep 0.4
- 種 3 の 27.05 s: **8.2**（破片 1、GC0 0）: Weapons 3.5・PostStep 2.7・PostWounds 2.6・SweepRun 1.9・ContactOther 1.8・RunCut 1.7・BloodPaint 1.6・KernelBlow 1.4・BloodFlow 1.2・Control 1.2・BloodBody 0.8・DriveFighter 0.7・Bepu 0.7・ApplyControl 0.6・ContactSelf 0.5・RenderParts 0.4・Perception 0.4・BlowPatch 0.4・FighterStanding 0.3・KernelPrepare 0.3・RenderBridges 0.3・Snap 0.3・SnapFind 0.3
- 種 3 の 24.92 s: **8.1**（破片 1、GC0 0）: Weapons 2.7・PostStep 2.0・PostWounds 2.0・Control 1.9・BloodPaint 1.5・DriveFighter 1.4・Bepu 1.3・ApplyControl 1.2・BloodFlow 0.9・ContactOther 0.9・SweepRun 0.8・FighterStanding 0.7・BloodBody 0.6・RunCut 0.6・KernelBlow 0.4・Perception 0.3
- 種 3 の 34.58 s: **8.1**（破片 2、GC0 0）: Weapons 4.5・SweepRun 2.7・RunCut 2.6・PostStep 2.3・PostWounds 2.3・BloodPaint 1.7・KernelBlow 1.7・WeaponClash 1.5・ContactOther 1.5・ContactClash 1.5・BloodFlow 1.1・KernelPrepare 0.9・BloodBody 0.7・Control 0.6・RenderBridges 0.6・DriveFighter 0.5・Bepu 0.4・ApplyControl 0.4・BlowPatch 0.4・Snap 0.4・SnapFind 0.4・Cut 0.3・BloodAir 0.3
- 種 3 の 17.22 s: **7.8**（破片 1、GC0 0）: Weapons 4.7・SweepRun 3.1・RunCut 2.9・ContactOther 2.2・KernelBlow 2.1・PostStep 1.7・PostWounds 1.7・WeaponClash 1.2・ContactClash 1.2・BloodPaint 0.9・BloodFlow 0.8・KernelPrepare 0.8・Control 0.7・BloodBody 0.6・BlowPatch 0.6・RenderBridges 0.5・Bepu 0.5・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3・SnapFind 0.3・BlowOverlap 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 3 の 0.00 s（0 フレーム目）: **32.1**（ボクセル 26.1）
- 種 3 の 24.27 s（1456 フレーム目）: **6.7**（ボクセル 2.8）
- 種 3 の 0.03 s（2 フレーム目）: **5.0**（ボクセル 0.7）
- 種 3 の 31.83 s（1910 フレーム目）: **4.0**（ボクセル 0.4）
- 種 3 の 35.08 s（2105 フレーム目）: **4.0**（ボクセル 1.0）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **6.7**、p99 3.5

**予算超え**: katana 種 3: 平均 2.84 > 2.10 ms


他のプロセスの CPU: 2 秒に最大 1.39 秒（いちばん使った物 svchost.exe:0.14、5 標本、上限 2.0）。

## perf vfc2（2026-12-28 19:41、MIYAZAKI-RAYTRE）

種 1 × 最大 90 秒、1419 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 4.1 s。物理 179・判断 140。
チェックサム（計測あり）: ec0fd7930335ab3 / 計測なし: ec0fd7930335ab3（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.28 | 2.10 | 4.34 | 5.86 | 9.64 | 0.0% | 17 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.13 | 1.95 | 4.12 | 5.77 | 11.45 | 0.0% | |
| 描画の詰め（CPU） | 0.49 | 0.42 | 0.86 | 1.11 | 32.00 | | |
| 　うちボクセル（FillVoxels） | 0.26 | 0.20 | 0.58 | 0.80 | 25.28 | | |
| 試合中の GC の止まり（8 フレーム） | 0.57 | | | | 2.14 | | |
| 飛んでいる破片の数（描画の粒） | 106 | 77 | 329 | 368 | 373 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.721 | 31.6% | 0.99 | 1.22 | 3.25 |
| 　Perception | 0.087 | 3.8% | 0.17 | 0.16 | 0.38 |
| 　BotRead | 0.219 | 9.6% | 0.32 | 0.56 | 2.51 |
| 　DriveFighter | 0.400 | 17.5% | 0.48 | 0.49 | 1.60 |
| 　ApplyControl | 0.359 | 15.7% | 0.42 | 0.43 | 0.99 |
| 　FighterStamina | 0.048 | 2.1% | 0.07 | 0.07 | 0.11 |
| 　FighterStanding | 0.176 | 7.7% | 0.20 | 0.20 | 0.38 |
| 　FighterDown | 0.065 | 2.8% | 0.07 | 0.08 | 0.20 |
| 　ControlTail | 0.011 | 0.5% | 0.01 | 0.01 | 2.17 |
| PreBepu | 0.020 | 0.9% | 0.02 | 0.02 | 0.05 |
| 　Remember | 0.011 | 0.5% | 0.01 | 0.01 | 0.03 |
| Bepu | 0.705 | 30.9% | 0.83 | 0.85 | 1.24 |
| CanvasImpacts | 0.013 | 0.6% | 0.03 | 0.03 | 0.55 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| Weapons | 0.617 | 27.1% | 4.65 | 3.93 | 7.81 |
| 　MayTouch | 0.012 | 0.5% | 0.03 | 0.03 | 0.05 |
| 　SweepSetup | 0.043 | 1.9% | 0.18 | 0.16 | 0.59 |
| 　SetupRelative | 0.018 | 0.8% | 0.05 | 0.05 | 0.07 |
| 　SetupFar | 0.008 | 0.4% | 0.03 | 0.03 | 0.06 |
| 　SweepRun | 0.314 | 13.8% | 2.81 | 2.33 | 5.44 |
| 　RunCut | 0.306 | 13.4% | 2.62 | 2.17 | 4.94 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.006 | 0.3% | 0.18 | 0.15 | 0.48 |
| 　Snap | 0.050 | 2.2% | 0.32 | 0.27 | 0.59 |
| 　SnapFind | 0.049 | 2.2% | 0.32 | 0.27 | 0.58 |
| 　Bend | 0.007 | 0.3% | 0.03 | 0.03 | 0.20 |
| 　Cut | 0.006 | 0.3% | 0.08 | 0.07 | 0.26 |
| 　Debris | 0.001 | 0.1% | 0.03 | 0.02 | 0.06 |
| 　WeaponClash | 0.014 | 0.6% | 0.25 | 0.19 | 1.05 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ContactSelf | 0.317 | 13.9% | 0.46 | 0.45 | 2.42 |
| 　ContactOther | 0.079 | 3.5% | 2.48 | 2.04 | 5.14 |
| 　ContactRepass | 0.010 | 0.5% | 0.17 | 0.12 | 0.89 |
| 　ContactClash | 0.011 | 0.5% | 0.24 | 0.18 | 1.03 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.035 | 1.5% | 0.22 | 0.17 | 0.61 |
| After | 0.006 | 0.3% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.152 | 6.7% | 0.28 | 0.24 | 0.64 |
| 　PostDebris | 0.011 | 0.5% | 0.02 | 0.02 | 0.06 |
| 　PostWounds | 0.138 | 6.0% | 0.26 | 0.21 | 0.62 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.019 | 0.8% | 0.08 | 0.07 | 0.29 |
| 　BloodAir | 0.010 | 0.5% | 0.02 | 0.02 | 0.08 |
| 　BloodBody | 0.051 | 2.2% | 0.08 | 0.07 | 0.25 |
| 　BloodFlow | 0.057 | 2.5% | 0.08 | 0.06 | 0.40 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.045 | 2.0% | 0.16 | 0.16 | 2.52 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.205 | 9.0% | 0.47 | 0.40 | 19.54 |
| 　KernelPrepare | 0.102 | 4.5% | 0.49 | 0.43 | 1.22 |
| 　KernelBlow | 0.203 | 8.9% | 2.12 | 1.74 | 4.39 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.01 |
| 　KernelPrepareMiss | 0.021 | 0.9% | 0.12 | 0.10 | 1.22 |
| 　CacheFilled | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　CacheDistance | 0.002 | 0.1% | 0.04 | 0.03 | 0.53 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.01 | 0.17 |
| 　BlowOverlap | 0.011 | 0.5% | 0.37 | 0.28 | 1.01 |
| 　BlowGive | 0.001 | 0.0% | 0.03 | 0.02 | 0.11 |
| 　BlowPatch | 0.041 | 1.8% | 0.76 | 0.60 | 1.91 |
| 　BlowStep | 0.008 | 0.3% | 0.22 | 0.18 | 0.55 |
| 　BlowFinish | 0.052 | 2.3% | 0.09 | 0.09 | 0.37 |
| 　BloodPaint | 0.121 | 5.3% | 0.11 | 0.10 | 4.38 |
| （枠の外） | 0.007 | 0.3% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.0 / 3.4 | 2.3 / 3.0 | 13% | 0.317 / 0.45 | 16% |
| 相手の体（最初の掃き） | 2.3 / 7.6 | 0.8 / 9.2 | 42% | 0.079 / 2.04 | 73% |
| 掃き直し（2 回目以降） | 0.8 / 2.4 | 0.3 / 3.8 | 17% | 0.010 / 0.12 | 4% |
| 武器どうし | 1.2 / 2.5 | 0.3 / 6.1 | 28% | 0.011 / 0.18 | 6% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 391 | 6.52 | 9.6 | Weapons 7.8 |  | 武器 1 ・ 削り 7 ・ セル 85 |
| 1 | 1240 | 20.67 | 8.2 | Weapons 5.0 |  | 武器 1 ・ 削り 1 ・ セル 92 ・ 自傷 4 |
| 1 | 392 | 6.53 | 8.1 | Weapons 6.3 |  | 削り 3 ・ セル 48 |
| 1 | 1250 | 20.83 | 7.6 | Weapons 5.3 |  | 削り 4 ・ セル 45 ・ 自傷 2 ・ 落ちた破片 1 |
| 1 | 1093 | 18.22 | 7.2 | Weapons 4.3 |  | 削り 2 ・ セル 18 ・ 自傷 2 ・ 落ちた破片 1 |
| 1 | 1097 | 18.28 | 7.1 | Weapons 4.3 |  | 自傷 3 |
| 1 | 389 | 6.48 | 6.8 | Weapons 5.4 |  | 削り 4 ・ セル 156 |
| 1 | 1249 | 20.82 | 6.7 | Weapons 4.0 |  | 削り 2 ・ セル 2 ・ 自傷 3 ・ 落ちた破片 2 |
| 1 | 390 | 6.50 | 6.5 | Weapons 5.1 |  | 削り 4 ・ セル 78 |
| 1 | 1096 | 18.27 | 6.5 | Weapons 4.4 |  | 削り 1 ・ セル 1 ・ 自傷 2 |
| 1 | 1243 | 20.72 | 6.1 | Weapons 2.6 |  | 自傷 2 ・ 落ちた破片 15 |
| 1 | 1103 | 18.38 | 6.1 | Weapons 3.8 |  | 削り 3 ・ セル 32 ・ 自傷 3 ・ 落ちた破片 1 |
| 1 | 1107 | 18.45 | 6.0 | Weapons 3.2 |  | 削り 2 ・ セル 4 ・ 自傷 2 ・ 落ちた破片 2 |
| 1 | 1257 | 20.95 | 6.0 | Weapons 3.5 |  | 削り 3 ・ セル 7 ・ 自傷 3 |
| 1 | 387 | 6.45 | 5.9 | Weapons 4.4 |  | 削り 4 ・ セル 144 ・ 自傷 1 |
| 1 | 388 | 6.47 | 5.8 | Weapons 4.5 |  | 削り 4 ・ セル 99 |
| 1 | 887 | 14.78 | 5.8 | Control 3.2 |  | 自傷 1 |
| 1 | 1253 | 20.88 | 5.8 | Weapons 3.5 |  | 削り 3 ・ セル 23 ・ 自傷 3 |
| 1 | 1245 | 20.75 | 5.8 | Control 2.3 |  | 自傷 2 |
| 1 | 1248 | 20.80 | 5.7 | Weapons 2.9 |  | 削り 1 ・ セル 5 ・ 自傷 3 ・ 落ちた破片 3 |
| 1 | 1104 | 18.40 | 5.7 | Weapons 3.2 |  | 削り 2 ・ セル 18 ・ 自傷 1 ・ 落ちた破片 2 |
| 1 | 1106 | 18.43 | 5.6 | Weapons 3.4 |  | 削り 1 ・ セル 1 ・ 自傷 2 ・ 落ちた破片 3 |
| 1 | 1092 | 18.20 | 5.5 | Weapons 3.2 |  | 自傷 2 |
| 1 | 868 | 14.47 | 5.5 | Control 3.2 |  | 自傷 2 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 6.52 | 11.4 | 0.0（0） | 9.6 | 武器 1 ・ 削り 7 ・ セル 85 |
| 1 | 6.53 | 9.9 | 0.0（0） | 8.1 | 削り 3 ・ セル 48 |
| 1 | 6.50 | 9.0 | 0.0（0） | 6.5 | 削り 4 ・ セル 78 |
| 1 | 6.48 | 8.0 | 0.0（0） | 6.8 | 削り 4 ・ セル 156 |
| 1 | 20.83 | 7.9 | 0.0（0） | 7.6 | 削り 4 ・ セル 45 ・ 自傷 2 ・ 落ちた破片 1 |
| 1 | 20.67 | 7.3 | 0.0（0） | 8.2 | 武器 1 ・ 削り 1 ・ セル 92 ・ 自傷 4 |
| 1 | 6.45 | 6.7 | 0.0（0） | 5.9 | 削り 4 ・ セル 144 ・ 自傷 1 |
| 1 | 6.47 | 6.6 | 0.0（0） | 5.8 | 削り 4 ・ セル 99 |
| 1 | 20.82 | 6.4 | 0.0（0） | 6.7 | 削り 2 ・ セル 2 ・ 自傷 3 ・ 落ちた破片 2 |
| 1 | 20.95 | 6.3 | 0.0（0） | 6.0 | 削り 3 ・ セル 7 ・ 自傷 3 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 4 / 24、Candidates 2768 / 11225、ScanSamples 96 / 669、ChunksTested 47 / 454、BridgeCells 0 / 0、FilledRebuildCells 10 / 0、BeamRebuildCells 32 / 802、DistanceRebuildCells 102 / 2244、ChunksCleared 39 / 344、NearSweepsSelf 2 / 2、NearSweepsOther 1 / 11、NearSweepsRepass 0 / 4、NearSweepsClash 0 / 7、CallsSelf 3 / 3、CallsOther 2 / 8、CallsRepass 1 / 2、CallsClash 1 / 3、SweepSamples 37 / 248、RunSamples 4 / 80

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 6.52 s: **9.6**（破片 2、GC0 0）: Weapons 7.8・SweepRun 5.4・ContactOther 5.1・RunCut 4.9・KernelBlow 4.4・BlowPatch 1.9・WeaponClash 1.0・ContactClash 1.0・BlowOverlap 1.0・Control 0.6・Snap 0.6・SnapFind 0.6・Bepu 0.6・RenderBridges 0.6・KernelPrepare 0.5・RunMass 0.5・BlowStep 0.5・DriveFighter 0.4・FighterSplit 0.4・ApplyControl 0.4
- 種 1 の 20.67 s: **8.2**（破片 2、GC0 0）: Weapons 5.0・SweepRun 3.4・RunCut 3.3・ContactOther 2.9・KernelBlow 2.8・Control 1.4・Bepu 1.0・ContactSelf 0.8・BlowPatch 0.8・BotRead 0.8・BlowOverlap 0.8・FighterSplit 0.6・RenderBridges 0.6・KernelPrepare 0.6・BlowStep 0.6・DriveFighter 0.5・ApplyControl 0.4
- 種 1 の 6.53 s: **8.1**（破片 2、GC0 0）: Weapons 6.3・ContactOther 4.1・SweepRun 3.9・RunCut 3.6・KernelBlow 3.0・BlowPatch 1.1・Bepu 0.8・WeaponClash 0.7・BlowOverlap 0.7・ContactClash 0.7・Control 0.7・RenderBridges 0.6・KernelPrepare 0.6・SweepSetup 0.5・Snap 0.4・DriveFighter 0.4・SnapFind 0.4・ApplyControl 0.4・CacheDistance 0.4・BlowStep 0.3
- 種 1 の 20.83 s: **7.6**（破片 2、GC0 0）: Weapons 5.3・SweepRun 3.6・RunCut 3.4・ContactOther 3.4・KernelBlow 3.1・BlowPatch 1.2・Control 1.1・Bepu 0.8・ContactSelf 0.6・BotRead 0.5・RenderBridges 0.5・BlowOverlap 0.5・BlowStep 0.5・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3・FighterSplit 0.3
- 種 1 の 18.22 s: **7.2**（破片 2、GC0 0）: Weapons 4.3・SweepRun 2.3・RunCut 2.0・ContactOther 1.9・KernelBlow 1.5・Control 1.2・Bepu 1.0・ContactSelf 0.6・DriveFighter 0.6・KernelPrepare 0.5・ApplyControl 0.5・PostStep 0.5・PostWounds 0.5・Perception 0.4・Snap 0.4・BlowPatch 0.4・SnapFind 0.4・ContactRepass 0.3
- 種 1 の 18.28 s: **7.1**（破片 2、GC0 0）: Weapons 4.3・SweepRun 1.7・RunCut 1.7・Control 1.2・Bepu 1.1・ContactOther 1.0・KernelBlow 0.9・KernelPrepare 0.8・ContactSelf 0.7・DriveFighter 0.7・ApplyControl 0.6・ContactRepass 0.4・PostStep 0.4・PostWounds 0.3
- 種 1 の 6.48 s: **6.8**（破片 0、GC0 0）: Weapons 5.4・SweepRun 3.8・ContactOther 3.7・RunCut 3.5・KernelBlow 3.1・BlowPatch 1.4・WeaponClash 0.7・ContactClash 0.7・BlowOverlap 0.6・Control 0.6・Bepu 0.5・BlowStep 0.4・DriveFighter 0.4・ApplyControl 0.4・Snap 0.3・SnapFind 0.3・RenderBridges 0.3・KernelPrepare 0.3・RunMass 0.3
- 種 1 の 20.82 s: **6.7**（破片 2、GC0 0）: Weapons 4.0・SweepRun 2.3・RunCut 2.2・ContactOther 2.1・KernelBlow 1.8・Control 1.3・Bepu 0.8・BotRead 0.7・BlowPatch 0.7・ContactSelf 0.6・RenderBridges 0.6・DriveFighter 0.4・ApplyControl 0.4・PostStep 0.4・KernelPrepare 0.4・PostWounds 0.3・Snap 0.3・SnapFind 0.3
- 種 1 の 6.50 s: **6.5**（破片 1、GC0 0）: Weapons 5.1・SweepRun 3.5・ContactOther 3.4・RunCut 3.2・KernelBlow 2.8・BlowPatch 1.3・Control 0.7・BlowOverlap 0.6・WeaponClash 0.6・ContactClash 0.6・Bepu 0.5・DriveFighter 0.5・ApplyControl 0.4・KernelPrepare 0.4・Snap 0.3・SnapFind 0.3・RenderBridges 0.3・RunMass 0.3
- 種 1 の 18.27 s: **6.5**（破片 2、GC0 0）: Weapons 4.4・SweepRun 2.3・RunCut 2.2・KernelBlow 1.4・ContactOther 1.3・Bepu 0.9・ContactRepass 0.9・KernelPrepare 0.8・RenderBridges 0.8・Control 0.8・ContactSelf 0.7・DriveFighter 0.5・ApplyControl 0.4・Snap 0.3・SnapFind 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **32.0**（ボクセル 25.3）
- 種 1 の 0.03 s（2 フレーム目）: **5.1**（ボクセル 0.6）
- 種 1 の 0.02 s（1 フレーム目）: **2.6**（ボクセル 2.2）
- 種 1 の 6.87 s（412 フレーム目）: **1.8**（ボクセル 0.6）
- 種 1 の 9.93 s（596 フレーム目）: **1.7**（ボクセル 1.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **5.1**、p99 1.1

予算の内: vfc2 種 1


他のプロセスの CPU: 2 秒に最大 1.88 秒（いちばん使った物 MsMpEng.exe:0.52、4 標本、上限 2.0）。

## perf vfc2（2026-12-28 19:47、MIYAZAKI-RAYTRE）

種 2 × 最大 90 秒、2497 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 8.2 s。物理 179・判断 140。
チェックサム（計測あり）: 1a2481336450ea64 / 計測なし: 1a2481336450ea64（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.23 | 1.96 | 4.29 | 6.41 | 13.20 | 0.0% | 33 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.14 | 1.88 | 4.24 | 6.45 | 12.98 | 0.0% | |
| 描画の詰め（CPU） | 0.97 | 0.86 | 1.79 | 2.09 | 30.95 | | |
| 　うちボクセル（FillVoxels） | 0.23 | 0.17 | 0.53 | 0.76 | 24.32 | | |
| 試合中の GC の止まり（19 フレーム） | 0.40 | | | | 1.75 | | |
| 飛んでいる破片の数（描画の粒） | 128 | 78 | 402 | 560 | 570 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.606 | 27.2% | 1.24 | 1.24 | 2.98 |
| 　Perception | 0.077 | 3.5% | 0.14 | 0.14 | 0.44 |
| 　BotRead | 0.165 | 7.4% | 0.58 | 0.58 | 2.15 |
| 　DriveFighter | 0.352 | 15.8% | 0.50 | 0.50 | 2.12 |
| 　ApplyControl | 0.326 | 14.6% | 0.44 | 0.44 | 2.10 |
| 　FighterStamina | 0.046 | 2.1% | 0.07 | 0.07 | 0.15 |
| 　FighterStanding | 0.172 | 7.7% | 0.19 | 0.19 | 0.32 |
| 　FighterDown | 0.036 | 1.6% | 0.05 | 0.05 | 0.13 |
| 　ControlTail | 0.008 | 0.4% | 0.01 | 0.01 | 0.03 |
| PreBepu | 0.019 | 0.8% | 0.02 | 0.02 | 0.05 |
| 　Remember | 0.010 | 0.5% | 0.01 | 0.01 | 0.04 |
| Bepu | 0.695 | 31.2% | 0.93 | 0.93 | 1.45 |
| CanvasImpacts | 0.011 | 0.5% | 0.02 | 0.02 | 0.34 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.03 |
| Weapons | 0.343 | 15.4% | 4.13 | 4.13 | 8.05 |
| 　MayTouch | 0.011 | 0.5% | 0.03 | 0.03 | 0.07 |
| 　SweepSetup | 0.026 | 1.2% | 0.11 | 0.11 | 0.60 |
| 　SetupRelative | 0.010 | 0.4% | 0.04 | 0.04 | 0.07 |
| 　SetupFar | 0.005 | 0.2% | 0.02 | 0.02 | 0.06 |
| 　SweepRun | 0.181 | 8.1% | 2.76 | 2.76 | 6.32 |
| 　RunCut | 0.174 | 7.8% | 2.62 | 2.62 | 6.28 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.006 | 0.3% | 0.13 | 0.13 | 0.37 |
| 　Snap | 0.022 | 1.0% | 0.25 | 0.25 | 0.59 |
| 　SnapFind | 0.022 | 1.0% | 0.25 | 0.25 | 0.59 |
| 　Bend | 0.003 | 0.1% | 0.04 | 0.04 | 0.18 |
| 　Cut | 0.004 | 0.2% | 0.10 | 0.10 | 0.41 |
| 　Debris | 0.001 | 0.0% | 0.04 | 0.04 | 0.35 |
| 　WeaponClash | 0.013 | 0.6% | 0.05 | 0.05 | 1.46 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　ClashPush | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ContactSelf | 0.111 | 5.0% | 0.49 | 0.49 | 1.98 |
| 　ContactOther | 0.102 | 4.6% | 2.58 | 2.58 | 6.61 |
| 　ContactRepass | 0.010 | 0.4% | 0.06 | 0.06 | 1.40 |
| 　ContactClash | 0.011 | 0.5% | 0.04 | 0.04 | 1.43 |
| Disconnect | 0.001 | 0.0% | 0.00 | 0.00 | 0.18 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.30 |
| LimbContacts | 0.001 | 0.0% | 0.00 | 0.00 | 0.39 |
| FighterSplit | 0.026 | 1.2% | 0.27 | 0.27 | 0.64 |
| After | 0.005 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.512 | 23.0% | 1.11 | 1.11 | 2.90 |
| 　PostDebris | 0.014 | 0.6% | 0.03 | 0.03 | 0.11 |
| 　PostWounds | 0.495 | 22.2% | 1.08 | 1.08 | 2.88 |
| 　BloodGlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.036 | 1.6% | 0.19 | 0.19 | 0.64 |
| 　BloodAir | 0.082 | 3.7% | 0.15 | 0.15 | 0.40 |
| 　BloodBody | 0.205 | 9.2% | 0.40 | 0.40 | 0.96 |
| 　BloodFlow | 0.171 | 7.7% | 0.34 | 0.34 | 1.65 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　RenderParts | 0.034 | 1.5% | 0.16 | 0.16 | 2.40 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.181 | 8.1% | 0.55 | 0.55 | 18.78 |
| 　KernelPrepare | 0.061 | 2.8% | 0.47 | 0.47 | 1.22 |
| 　KernelBlow | 0.111 | 5.0% | 2.14 | 2.14 | 5.09 |
| 　FinishReplay | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　KernelPrepareMiss | 0.031 | 1.4% | 0.17 | 0.17 | 0.69 |
| 　CacheFilled | 0.000 | 0.0% | 0.00 | 0.00 | 0.46 |
| 　CacheDistance | 0.001 | 0.1% | 0.01 | 0.01 | 0.40 |
| 　CacheBeam | 0.001 | 0.0% | 0.02 | 0.02 | 0.16 |
| 　BlowOverlap | 0.013 | 0.6% | 0.43 | 0.43 | 1.56 |
| 　BlowGive | 0.001 | 0.0% | 0.04 | 0.04 | 0.18 |
| 　BlowPatch | 0.030 | 1.3% | 0.72 | 0.72 | 1.84 |
| 　BlowStep | 0.008 | 0.4% | 0.29 | 0.29 | 1.00 |
| 　BlowFinish | 0.009 | 0.4% | 0.06 | 0.06 | 0.32 |
| 　BloodPaint | 0.534 | 24.0% | 0.81 | 0.81 | 4.13 |
| （枠の外） | 0.006 | 0.3% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.3 / 3.1 | 3.2 / 5.8 | 23% | 0.111 / 0.49 | 15% |
| 相手の体（最初の掃き） | 1.3 / 7.0 | 1.4 / 13.5 | 54% | 0.102 / 2.58 | 81% |
| 掃き直し（2 回目以降） | 0.2 / 1.6 | 0.5 / 5.0 | 20% | 0.010 / 0.06 | 2% |
| 武器どうし | 1.3 / 2.3 | 0.2 / 0.5 | 2% | 0.011 / 0.04 | 1% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 2 | 1141 | 19.02 | 13.2 | Weapons 5.6 |  | 削り 2 ・ セル 27 ・ 自傷 1 |
| 2 | 1140 | 19.00 | 10.6 | Weapons 5.3 |  | 削り 3 ・ セル 35 ・ 自傷 1 |
| 2 | 561 | 9.35 | 10.4 | Weapons 8.1 |  | 削り 3 ・ セル 64 |
| 2 | 1137 | 18.95 | 8.8 | Weapons 3.5 |  | 削り 2 ・ セル 32 ・ 自傷 1 |
| 2 | 1139 | 18.98 | 8.6 | Weapons 4.3 |  | 削り 2 ・ セル 12 ・ 自傷 1 |
| 2 | 560 | 9.33 | 7.8 | Weapons 5.3 |  | 削り 3 ・ セル 9 |
| 2 | 562 | 9.37 | 7.7 | Weapons 5.4 |  | 削り 3 ・ セル 6 |
| 2 | 1747 | 29.12 | 7.7 | Weapons 4.3 | gen0 | 削り 2 ・ セル 6 ・ 自傷 2 |
| 2 | 1136 | 18.93 | 7.7 | Weapons 3.9 |  | 削り 2 ・ セル 36 ・ 自傷 1 |
| 2 | 2083 | 34.72 | 7.7 | Weapons 4.6 |  | 削り 4 ・ セル 46 ・ 自傷 1 ・ 落ちた破片 4 |
| 2 | 1293 | 21.55 | 7.4 | Weapons 3.8 |  | 削り 2 ・ セル 41 ・ 自傷 3 ・ 落ちた破片 9 |
| 2 | 1143 | 19.05 | 7.3 | Weapons 3.2 |  | 削り 3 ・ セル 21 ・ 自傷 1 ・ 落ちた破片 3 |
| 2 | 1285 | 21.42 | 7.2 | Weapons 4.0 |  | 削り 2 ・ セル 29 ・ 自傷 2 ・ 落ちた破片 1 |
| 2 | 1289 | 21.48 | 7.1 | Weapons 3.4 |  | 削り 2 ・ セル 23 ・ 自傷 2 |
| 2 | 1146 | 19.10 | 7.1 | Weapons 4.2 |  | 削り 5 ・ セル 51 ・ 自傷 1 ・ 落ちた破片 12 |
| 2 | 1288 | 21.47 | 6.8 | Weapons 3.6 |  | 削り 2 ・ セル 68 ・ 自傷 2 ・ 落ちた破片 1 |
| 2 | 2075 | 34.58 | 6.8 | Weapons 3.6 |  | 削り 3 ・ セル 10 ・ 自傷 1 |
| 2 | 1131 | 18.85 | 6.7 | Weapons 3.3 |  | 武器 1 ・ 削り 1 ・ セル 27 ・ 自傷 2 |
| 2 | 751 | 12.52 | 6.6 | Weapons 4.2 |  | 削り 5 ・ セル 122 |
| 2 | 1295 | 21.58 | 6.6 | Weapons 3.4 | gen0 | 削り 2 ・ セル 22 ・ 自傷 2 ・ 落ちた破片 6 |
| 2 | 1281 | 21.35 | 6.6 | Weapons 2.4 |  | 武器 1 ・ 削り 1 ・ セル 11 ・ 自傷 2 |
| 2 | 1163 | 19.38 | 6.6 | Weapons 2.6 |  | 削り 2 ・ セル 11 ・ 落ちた破片 26 |
| 2 | 2089 | 34.82 | 6.5 | Weapons 3.5 |  | 削り 2 ・ セル 127 ・ 自傷 1 ・ 落ちた破片 15 |
| 2 | 1291 | 21.52 | 6.5 | Weapons 3.3 |  | 削り 2 ・ セル 7 ・ 自傷 2 ・ 落ちた破片 2 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 2 | 19.02 | 13.0 | 0.0（0） | 13.2 | 削り 2 ・ セル 27 ・ 自傷 1 |
| 2 | 18.98 | 12.2 | 0.0（0） | 8.6 | 削り 2 ・ セル 12 ・ 自傷 1 |
| 2 | 19.00 | 10.5 | 0.0（0） | 10.6 | 削り 3 ・ セル 35 ・ 自傷 1 |
| 2 | 9.35 | 10.3 | 0.0（0） | 10.4 | 削り 3 ・ セル 64 |
| 2 | 18.95 | 9.6 | 0.0（0） | 8.8 | 削り 2 ・ セル 32 ・ 自傷 1 |
| 2 | 18.93 | 9.4 | 0.0（0） | 7.7 | 削り 2 ・ セル 36 ・ 自傷 1 |
| 2 | 34.72 | 8.5 | 0.0（0） | 7.7 | 削り 4 ・ セル 46 ・ 自傷 1 ・ 落ちた破片 4 |
| 2 | 18.97 | 8.3 | 0.0（0） | 6.3 | 削り 2 ・ セル 20 ・ 自傷 1 |
| 2 | 9.37 | 7.7 | 0.0（0） | 7.7 | 削り 3 ・ セル 6 |
| 2 | 18.92 | 7.6 | 0.0（0） | 5.9 | 削り 1 ・ セル 6 ・ 自傷 1 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 5 / 25、Candidates 819 / 7299、ScanSamples 99 / 722、ChunksTested 36 / 392、BridgeCells 0 / 0、FilledRebuildCells 206 / 277、BeamRebuildCells 27 / 272、DistanceRebuildCells 69 / 361、ChunksCleared 24 / 247、NearSweepsSelf 3 / 6、NearSweepsOther 1 / 14、NearSweepsRepass 0 / 5、NearSweepsClash 0 / 1、CallsSelf 2 / 3、CallsOther 1 / 7、CallsRepass 0 / 2、CallsClash 1 / 2、SweepSamples 17 / 204、RunSamples 3 / 87

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 19.02 s: **13.2**（破片 1、GC0 0）: Weapons 5.6・SweepRun 3.4・ContactOther 3.2・RunCut 3.2・Control 3.0・KernelBlow 2.5・PostStep 2.4・PostWounds 2.3・BotRead 2.0・BloodPaint 1.7・Bepu 1.4・BloodFlow 1.0・BloodBody 0.9・DriveFighter 0.8・BlowPatch 0.7・ApplyControl 0.7・RenderBridges 0.7・KernelPrepare 0.7・FighterSplit 0.6・ContactSelf 0.6・BlowOverlap 0.5・Snap 0.4・SnapFind 0.4・BlowStep 0.3・RenderParts 0.3
- 種 2 の 19.00 s: **10.6**（破片 1、GC0 0）: Weapons 5.3・SweepRun 3.2・ContactOther 3.2・RunCut 3.0・Control 2.9・KernelBlow 2.5・BotRead 1.8・Bepu 1.3・RenderBridges 0.9・BlowPatch 0.9・DriveFighter 0.9・ApplyControl 0.8・BloodPaint 0.5・PostStep 0.5・ContactSelf 0.5・BlowOverlap 0.5・PostWounds 0.5・KernelPrepare 0.5・FighterSplit 0.4・Snap 0.3・SnapFind 0.3・BlowStep 0.3
- 種 2 の 9.35 s: **10.4**（破片 1、GC0 0）: Weapons 8.1・ContactOther 6.6・SweepRun 6.3・RunCut 6.3・KernelBlow 5.1・BlowPatch 1.8・BlowOverlap 1.6・KernelPrepare 1.2・Control 1.1・BlowStep 1.0・Bepu 0.9・RenderBridges 0.6・BotRead 0.6・DriveFighter 0.5・ApplyControl 0.4・KernelPrepareMiss 0.4
- 種 2 の 18.95 s: **8.8**（破片 1、GC0 0）: Weapons 3.5・ContactOther 2.3・SweepRun 2.2・Control 2.1・RunCut 2.0・KernelBlow 1.7・PostStep 1.4・Bepu 1.4・PostWounds 1.4・BotRead 1.0・BloodPaint 1.0・DriveFighter 0.9・ApplyControl 0.8・BlowPatch 0.6・BloodBody 0.5・RenderBridges 0.5・BloodFlow 0.5・FighterSplit 0.4・BlowOverlap 0.3・Snap 0.3・SnapFind 0.3・KernelPrepare 0.3
- 種 2 の 18.98 s: **8.6**（破片 1、GC0 0）: Weapons 4.3・SweepRun 2.8・RunCut 2.7・KernelBlow 2.3・ContactOther 1.9・Control 1.7・PostStep 1.4・PostWounds 1.4・ContactSelf 1.4・BloodPaint 1.3・BlowPatch 1.3・BotRead 1.0・Bepu 1.0・RenderBridges 0.8・BloodBody 0.6・DriveFighter 0.5・BloodFlow 0.5・ApplyControl 0.5・KernelPrepare 0.4・Snap 0.3・SnapFind 0.3
- 種 2 の 9.33 s: **7.8**（破片 1、GC0 0）: Weapons 5.3・ContactOther 4.2・SweepRun 3.8・RunCut 3.7・KernelBlow 3.0・BlowPatch 1.5・Control 1.3・Bepu 0.9・KernelPrepare 0.7・BlowOverlap 0.7・BotRead 0.6・DriveFighter 0.6・ApplyControl 0.5・RenderBridges 0.4・FighterStanding 0.3
- 種 2 の 9.37 s: **7.7**（破片 1、GC0 0）: Weapons 5.4・ContactOther 3.8・SweepRun 3.7・RunCut 3.6・KernelBlow 2.4・KernelPrepare 1.2・Control 1.2・RenderBridges 0.8・Bepu 0.8・BlowPatch 0.7・BotRead 0.6・RenderParts 0.5・DriveFighter 0.5・KernelPrepareMiss 0.5・ApplyControl 0.4・ContactRepass 0.4・BlowOverlap 0.4
- 種 2 の 29.12 s: **7.7**（破片 1、GC0 1）: Weapons 4.3・ContactOther 3.0・SweepRun 2.9・RunCut 2.8・KernelBlow 2.5・PostStep 1.4・PostWounds 1.3・BlowPatch 1.3・BloodPaint 1.0・Bepu 0.9・Control 0.8・BloodBody 0.6・BlowOverlap 0.6・RenderBridges 0.5・DriveFighter 0.5・ApplyControl 0.4・BloodFlow 0.4・Cut 0.4・Debris 0.4
- 種 2 の 18.93 s: **7.7**（破片 1、GC0 0）: Weapons 3.9・ContactOther 2.2・SweepRun 2.2・RunCut 2.0・Control 1.9・KernelBlow 1.7・BotRead 1.2・Bepu 1.0・RenderBridges 0.8・PostStep 0.5・DriveFighter 0.5・PostWounds 0.5・BlowPatch 0.5・ApplyControl 0.5・BloodPaint 0.4・ContactSelf 0.4・FighterSplit 0.3・KernelPrepare 0.3
- 種 2 の 34.72 s: **7.7**（破片 1、GC0 0）: Weapons 4.6・SweepRun 4.1・RunCut 3.9・ContactOther 3.9・KernelBlow 3.5・PostStep 1.4・PostWounds 1.3・BloodPaint 1.2・BlowPatch 1.0・Bepu 0.8・BlowStep 0.7・BlowOverlap 0.7・BloodBody 0.6・Control 0.6・RenderBridges 0.5・KernelPrepare 0.5・ContactSelf 0.4・DriveFighter 0.4・BloodFlow 0.4・ApplyControl 0.3・FighterSplit 0.3・KernelPrepareMiss 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 2 の 0.00 s（0 フレーム目）: **30.9**（ボクセル 24.3）
- 種 2 の 0.03 s（2 フレーム目）: **4.8**（ボクセル 0.6）
- 種 2 の 19.02 s（1141 フレーム目）: **3.1**（ボクセル 1.0）
- 種 2 の 17.62 s（1057 フレーム目）: **2.9**（ボクセル 0.2）
- 種 2 の 39.48 s（2369 フレーム目）: **2.9**（ボクセル 0.7）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **4.8**、p99 2.1

予算の内: vfc2 種 2


他のプロセスの CPU: 2 秒に最大 1.06 秒（いちばん使った物 MsMpEng.exe:0.16、5 標本、上限 2.0）。

## perf royale（2026-12-28 19:48、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 18.4 s。物理 179・判断 140。
チェックサム（計測あり）: 3a28a04603d28feb / 計測なし: 3a28a04603d28feb（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 8.02 | 8.27 | 13.02 | 16.15 | 26.68 | 0.8% | 77 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 7.84 | 8.10 | 12.68 | 14.99 | 26.46 | 0.2% | |
| 描画の詰め（CPU） | 1.99 | 2.05 | 2.87 | 3.39 | 56.43 | | |
| 　うちボクセル（FillVoxels） | 0.80 | 0.71 | 1.37 | 1.81 | 49.36 | | |
| 試合中の GC の止まり（56 フレーム） | 0.56 | | | | 1.45 | | |
| 飛んでいる破片の数（描画の粒） | 452 | 403 | 1019 | 1170 | 1198 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.729 | 21.6% | 2.76 | 2.78 | 5.35 |
| 　Perception | 0.196 | 2.4% | 0.27 | 0.26 | 0.99 |
| 　BotRead | 0.405 | 5.0% | 1.02 | 1.06 | 3.16 |
| 　BotPerceive | 0.037 | 0.5% | 0.10 | 0.11 | 0.83 |
| 　BotRead2 | 0.027 | 0.3% | 0.03 | 0.03 | 0.07 |
| 　BotChoose | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　BotExecute | 0.006 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　DriveFighter | 1.034 | 12.9% | 1.33 | 1.31 | 2.42 |
| 　ApplyControl | 0.961 | 12.0% | 1.23 | 1.21 | 2.36 |
| 　FighterStamina | 0.143 | 1.8% | 0.21 | 0.20 | 0.83 |
| 　FighterStanding | 0.486 | 6.1% | 0.57 | 0.55 | 0.91 |
| 　FighterDown | 0.111 | 1.4% | 0.13 | 0.14 | 0.23 |
| 　ControlTail | 0.059 | 0.7% | 0.08 | 0.09 | 0.74 |
| PreBepu | 0.049 | 0.6% | 0.06 | 0.06 | 0.12 |
| 　Remember | 0.028 | 0.3% | 0.04 | 0.03 | 0.07 |
| Bepu | 1.330 | 16.6% | 1.63 | 1.60 | 2.29 |
| CanvasImpacts | 0.028 | 0.4% | 0.04 | 0.05 | 0.63 |
| FistHits | 0.008 | 0.1% | 0.01 | 0.01 | 0.52 |
| Weapons | 3.538 | 44.1% | 11.44 | 10.76 | 19.87 |
| 　MayTouch | 0.070 | 0.9% | 0.13 | 0.12 | 0.23 |
| 　SweepSetup | 0.171 | 2.1% | 0.68 | 0.61 | 4.23 |
| 　SetupRelative | 0.063 | 0.8% | 0.11 | 0.11 | 0.17 |
| 　SetupFar | 0.038 | 0.5% | 0.09 | 0.08 | 0.14 |
| 　SweepRun | 2.546 | 31.8% | 8.80 | 8.33 | 15.11 |
| 　RunCut | 2.509 | 31.3% | 8.63 | 8.16 | 14.96 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.030 | 0.4% | 0.14 | 0.15 | 0.58 |
| 　Snap | 0.161 | 2.0% | 0.43 | 0.41 | 0.79 |
| 　SnapFind | 0.160 | 2.0% | 0.42 | 0.41 | 0.79 |
| 　Bend | 0.020 | 0.2% | 0.06 | 0.06 | 0.20 |
| 　Cut | 0.027 | 0.3% | 0.13 | 0.12 | 0.56 |
| 　Debris | 0.005 | 0.1% | 0.03 | 0.03 | 0.06 |
| 　WeaponClash | 0.448 | 5.6% | 0.99 | 0.88 | 7.92 |
| 　ClashAfter | 0.002 | 0.0% | 0.01 | 0.01 | 0.06 |
| 　ClashPush | 0.137 | 1.7% | 0.21 | 0.21 | 0.42 |
| 　ContactSelf | 0.237 | 3.0% | 0.39 | 0.32 | 4.00 |
| 　ContactOther | 2.082 | 26.0% | 7.70 | 7.06 | 13.45 |
| 　ContactRepass | 0.248 | 3.1% | 0.96 | 1.16 | 3.61 |
| 　ContactClash | 0.296 | 3.7% | 0.74 | 0.65 | 7.57 |
| Disconnect | 0.004 | 0.0% | 0.09 | 0.07 | 1.51 |
| Kicks | 0.148 | 1.8% | 0.34 | 0.42 | 2.54 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 0.54 |
| FighterSplit | 0.092 | 1.2% | 0.27 | 0.29 | 1.06 |
| After | 0.012 | 0.2% | 0.02 | 0.02 | 0.03 |
| PostStep | 1.069 | 13.3% | 2.07 | 1.93 | 3.84 |
| 　PostDebris | 0.042 | 0.5% | 0.07 | 0.07 | 0.18 |
| 　PostWounds | 1.014 | 12.6% | 1.97 | 1.83 | 3.76 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BloodRead | 0.085 | 1.1% | 0.28 | 0.27 | 1.58 |
| 　BloodAir | 0.207 | 2.6% | 0.32 | 0.32 | 0.70 |
| 　BloodBody | 0.334 | 4.2% | 0.59 | 0.53 | 1.37 |
| 　BloodFlow | 0.387 | 4.8% | 0.78 | 0.71 | 2.06 |
| 　PostSwings | 0.003 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　PostRound | 0.009 | 0.1% | 0.02 | 0.02 | 0.07 |
| 　RenderParts | 0.125 | 1.6% | 0.25 | 0.26 | 4.57 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.638 | 8.0% | 0.87 | 0.88 | 38.19 |
| 　KernelPrepare | 1.308 | 16.3% | 3.41 | 3.27 | 9.06 |
| 　KernelBlow | 1.193 | 14.9% | 5.20 | 4.86 | 12.11 |
| 　FinishReplay | 0.003 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　KernelPrepareMiss | 0.382 | 4.8% | 0.96 | 0.89 | 4.87 |
| 　CacheFilled | 0.006 | 0.1% | 0.09 | 0.07 | 1.57 |
| 　CacheDistance | 0.006 | 0.1% | 0.06 | 0.05 | 0.61 |
| 　CacheBeam | 0.004 | 0.1% | 0.04 | 0.03 | 0.57 |
| 　BlowOverlap | 0.046 | 0.6% | 0.34 | 0.32 | 0.91 |
| 　BlowGive | 0.003 | 0.0% | 0.02 | 0.02 | 0.13 |
| 　BlowPatch | 0.300 | 3.7% | 1.75 | 1.57 | 7.44 |
| 　BlowStep | 0.031 | 0.4% | 0.20 | 0.20 | 0.80 |
| 　BlowFinish | 0.302 | 3.8% | 1.37 | 1.25 | 10.48 |
| 　BloodPaint | 0.802 | 10.0% | 0.75 | 0.81 | 4.41 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 4.8 | 4.4 / 5.5 | 10% | 0.237 / 0.32 | 4% |
| 相手の体（最初の掃き） | 13.6 / 25.2 | 13.2 / 27.6 | 48% | 2.082 / 7.06 | 77% |
| 掃き直し（2 回目以降） | 2.1 / 5.3 | 4.0 / 9.8 | 17% | 0.248 / 1.16 | 13% |
| 武器どうし | 15.5 / 20.4 | 9.8 / 14.9 | 26% | 0.296 / 0.65 | 7% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 519 | 8.65 | 26.7 | Weapons 19.9 |  | 武器 1 ・ 削り 2 ・ セル 149 ・ 落ちた破片 21 |
| 1 | 622 | 10.37 | 26.1 | Weapons 18.9 |  | 落ちた破片 20 |
| 1 | 621 | 10.35 | 22.8 | Weapons 16.7 |  | 落ちた破片 6 |
| 1 | 731 | 12.18 | 20.6 | Weapons 9.3 | gen0 | 落ちた破片 6 |
| 1 | 1337 | 22.28 | 18.5 | Weapons 10.5 |  | 削り 1 ・ セル 6 ・ 自傷 2 ・ 落ちた破片 10 |
| 1 | 737 | 12.28 | 18.1 | Weapons 7.6 |  | 落ちた破片 13 |
| 1 | 1209 | 20.15 | 18.0 | Weapons 8.9 |  | 削り 5 ・ セル 119 ・ 落ちた破片 2 |
| 1 | 1287 | 21.45 | 17.8 | Weapons 10.2 |  | 削り 4 ・ セル 27 ・ 自傷 2 ・ 落ちた破片 2 |
| 1 | 1340 | 22.33 | 17.7 | Weapons 11.2 |  | 削り 1 ・ セル 4 ・ 自傷 2 ・ 落ちた破片 7 |
| 1 | 1335 | 22.25 | 17.4 | Weapons 10.2 |  | 削り 3 ・ セル 4 ・ 自傷 1 ・ 落ちた破片 9 |
| 1 | 324 | 5.40 | 17.3 | Weapons 13.7 |  | 削り 5 ・ セル 13 ・ 自傷 3 ・ 落ちた破片 1 |
| 1 | 763 | 12.72 | 17.3 | Weapons 10.1 |  | 削り 3 ・ セル 18 ・ 落ちた破片 3 |
| 1 | 528 | 8.80 | 16.9 | Weapons 12.1 |  | 削り 1 ・ セル 3 ・ 自傷 2 ・ 落ちた破片 2 |
| 1 | 1207 | 20.12 | 16.8 | Weapons 8.2 |  | 武器 1 ・ 自傷 2 ・ 落ちた破片 4 |
| 1 | 667 | 11.12 | 16.5 | Weapons 8.1 |  | 落ちた破片 4 |
| 1 | 1341 | 22.35 | 16.5 | Weapons 9.5 |  | 削り 2 ・ セル 50 ・ 自傷 2 ・ 落ちた破片 6 |
| 1 | 865 | 14.42 | 16.4 | Weapons 10.2 |  | 拳 1 ・ 削り 5 ・ セル 59 ・ 自傷 3 ・ 落ちた破片 5 |
| 1 | 762 | 12.70 | 16.1 | Weapons 10.5 |  | 削り 6 ・ セル 29 ・ 落ちた破片 2 |
| 1 | 741 | 12.35 | 16.0 | Weapons 5.6 |  | 落ちた破片 7 |
| 1 | 734 | 12.23 | 16.0 | Weapons 9.0 |  | 削り 1 ・ セル 4 ・ 落ちた破片 5 |
| 1 | 859 | 14.32 | 15.9 | Weapons 9.3 | gen0 | 削り 3 ・ セル 11 ・ 自傷 2 ・ 落ちた破片 4 |
| 1 | 1328 | 22.13 | 15.8 | Weapons 11.5 |  | 武器 1 ・ 削り 4 ・ セル 132 ・ 落ちた破片 20 |
| 1 | 689 | 11.48 | 15.5 | Weapons 7.9 |  | 削り 2 ・ セル 4 ・ 落ちた破片 3 |
| 1 | 1210 | 20.17 | 15.5 | Weapons 8.9 | gen0 | 拳 1 ・ 削り 3 ・ セル 9 ・ 落ちた破片 1 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 8.65 | 26.5 | 0.0（0） | 26.7 | 武器 1 ・ 削り 2 ・ セル 149 ・ 落ちた破片 21 |
| 1 | 13.22 | 19.7 | 0.0（0） | 11.3 | 落ちた破片 1 |
| 1 | 12.18 | 17.5 | 0.0（0） | 20.6 | 落ちた破片 6 |
| 1 | 22.13 | 17.3 | 0.0（0） | 15.8 | 武器 1 ・ 削り 4 ・ セル 132 ・ 落ちた破片 20 |
| 1 | 12.72 | 16.3 | 0.0（0） | 17.3 | 削り 3 ・ セル 18 ・ 落ちた破片 3 |
| 1 | 20.15 | 16.2 | 0.0（0） | 18.0 | 削り 5 ・ セル 119 ・ 落ちた破片 2 |
| 1 | 22.28 | 16.1 | 0.0（0） | 18.5 | 削り 1 ・ セル 6 ・ 自傷 2 ・ 落ちた破片 10 |
| 1 | 11.87 | 16.1 | 0.0（0） | 14.2 | 落ちた破片 7 |
| 1 | 14.42 | 16.0 | 0.0（0） | 16.4 | 拳 1 ・ 削り 5 ・ セル 59 ・ 自傷 3 ・ 落ちた破片 5 |
| 1 | 22.25 | 16.0 | 0.0（0） | 17.4 | 削り 3 ・ セル 4 ・ 自傷 1 ・ 落ちた破片 9 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 34 / 65、Candidates 39562 / 90254、ScanSamples 377 / 1004、ChunksTested 331 / 898、BridgeCells 0 / 0、FilledRebuildCells 2912 / 11858、BeamRebuildCells 119 / 850、DistanceRebuildCells 306 / 3035、ChunksCleared 351 / 1353、NearSweepsSelf 4 / 6、NearSweepsOther 13 / 28、NearSweepsRepass 4 / 10、NearSweepsClash 10 / 15、CallsSelf 4 / 5、CallsOther 14 / 26、CallsRepass 2 / 5、CallsClash 15 / 20、SweepSamples 77 / 269、RunSamples 17 / 76

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 8.65 s: **26.7**（破片 1、GC0 0）: Weapons 19.9・SweepRun 15.1・RunCut 14.5・KernelBlow 10.7・ContactOther 9.7・WeaponClash 7.9・ContactClash 7.6・BlowPatch 7.4・KernelPrepare 3.8・Control 2.4・SweepSetup 2.0・CacheFilled 1.6・Disconnect 1.5・Bepu 1.5・KernelPrepareMiss 1.3・PostStep 1.2・PostWounds 1.1・DriveFighter 1.1・BotRead 1.0・ApplyControl 1.0・BlowOverlap 0.9・Snap 0.8・SnapFind 0.8・ContactRepass 0.6・RunMass 0.6・CacheBeam 0.6・FighterStanding 0.6・RenderBridges 0.5・BloodPaint 0.5・BloodFlow 0.4・BloodBody 0.4・Cut 0.4
- 種 1 の 10.37 s: **26.1**（破片 1、GC0 0）: Weapons 18.9・ContactOther 13.2・SweepRun 11.4・RunCut 11.4・KernelPrepare 9.1・KernelPrepareMiss 4.9・SweepSetup 4.2・Control 4.1・ContactRepass 2.5・KernelBlow 2.3・Bepu 2.1・BotRead 2.1・DriveFighter 1.6・ApplyControl 1.5・BlowFinish 0.9・RenderBridges 0.8・FighterStanding 0.7・BloodPaint 0.7・PostStep 0.6・WeaponClash 0.5・BlowPatch 0.5・PostWounds 0.5・BloodAir 0.4・Perception 0.3
- 種 1 の 10.35 s: **22.8**（破片 1、GC0 0）: Weapons 16.7・SweepRun 15.0・RunCut 15.0・ContactOther 13.4・KernelBlow 12.1・BlowFinish 10.5・KernelPrepare 2.8・Control 2.4・PostStep 1.8・PostWounds 1.7・ContactRepass 1.6・Bepu 1.6・DriveFighter 1.1・ApplyControl 1.1・RenderBridges 1.0・BotRead 1.0・KernelPrepareMiss 0.8・WeaponClash 0.8・BloodFlow 0.8・BloodPaint 0.7・BlowPatch 0.7・ContactClash 0.6・BloodBody 0.5・FighterStanding 0.5・SweepSetup 0.4・BloodAir 0.3
- 種 1 の 12.18 s: **20.6**（破片 1、GC0 1）: Weapons 9.3・SweepRun 8.2・RunCut 8.1・ContactOther 4.9・KernelBlow 4.6・Control 4.1・PostStep 3.8・PostWounds 3.8・KernelPrepare 3.5・BotRead 2.5・ContactRepass 1.9・BloodRead 1.6・Kicks 1.6・Bepu 1.5・WeaponClash 1.3・BlowFinish 1.2・BloodFlow 1.1・DriveFighter 1.1・ContactClash 1.1・ApplyControl 1.0・BloodPaint 0.8・RenderBridges 0.8・BloodBody 0.8・BlowPatch 0.7・FighterStanding 0.5・Snap 0.5・SnapFind 0.5・KernelPrepareMiss 0.4・RenderParts 0.4・Perception 0.4・BotPerceive 0.4・SweepSetup 0.3
- 種 1 の 22.28 s: **18.5**（破片 1、GC0 0）: Weapons 10.5・SweepRun 7.4・RunCut 7.3・ContactOther 7.1・KernelPrepare 3.8・KernelBlow 3.4・PostStep 3.3・PostWounds 3.2・Control 2.4・Bepu 1.9・DriveFighter 1.6・ApplyControl 1.5・BloodFlow 1.2・BloodBody 1.1・KernelPrepareMiss 1.0・BlowPatch 0.9・RenderBridges 0.9・BloodPaint 0.8・FighterStanding 0.6・BlowFinish 0.6・ContactSelf 0.5・ContactRepass 0.5・BloodAir 0.5・Snap 0.5・SnapFind 0.5・WeaponClash 0.5・SweepSetup 0.4・BloodRead 0.4・BotRead 0.3・Perception 0.3
- 種 1 の 12.28 s: **18.1**（破片 1、GC0 0）: Weapons 7.6・SweepRun 5.8・RunCut 5.8・ContactOther 5.5・Control 5.3・BotRead 3.2・KernelPrepare 3.2・KernelBlow 2.6・PostStep 2.1・PostWounds 2.0・Bepu 1.9・DriveFighter 1.6・ApplyControl 1.5・BloodFlow 1.0・BlowFinish 1.0・Kicks 0.8・RenderBridges 0.8・BloodPaint 0.8・BloodBody 0.7・FighterStanding 0.6・KernelPrepareMiss 0.5・ContactRepass 0.4・SweepSetup 0.4・BlowPatch 0.4・WeaponClash 0.4・Perception 0.3・FighterStamina 0.3
- 種 1 の 20.15 s: **18.0**（破片 1、GC0 0）: Weapons 8.9・SweepRun 7.6・RunCut 7.3・ContactOther 7.1・KernelBlow 5.2・PostStep 3.0・PostWounds 3.0・Control 2.3・KernelPrepare 2.1・Bepu 1.5・DriveFighter 1.4・Kicks 1.4・RenderBridges 1.3・ApplyControl 1.3・BlowPatch 1.3・BloodFlow 1.1・BloodBody 1.0・BloodPaint 0.8・FighterSplit 0.8・KernelPrepareMiss 0.7・BlowStep 0.7・BlowOverlap 0.6・BlowFinish 0.5・FighterStanding 0.5・BloodRead 0.5・BotRead 0.5・SweepSetup 0.4・Snap 0.4・SnapFind 0.4・RenderParts 0.4・BloodAir 0.3・WeaponClash 0.3・FighterStamina 0.3
- 種 1 の 21.45 s: **17.8**（破片 1、GC0 0）: Weapons 10.2・SweepRun 7.7・RunCut 7.3・ContactOther 7.0・KernelBlow 5.0・PostStep 3.1・PostWounds 3.0・BlowPatch 2.5・KernelPrepare 2.3・Control 2.0・Bepu 1.6・ContactSelf 1.6・BloodFlow 1.4・DriveFighter 1.3・ApplyControl 1.2・BloodBody 1.0・SweepSetup 0.9・BloodPaint 0.8・RenderBridges 0.7・CacheDistance 0.6・KernelPrepareMiss 0.6・BlowFinish 0.5・FighterStanding 0.5・BlowOverlap 0.5・BloodAir 0.4・Kicks 0.4・BlowStep 0.4・Snap 0.3・SnapFind 0.3・RunMass 0.3・FighterSplit 0.3・RenderParts 0.3・BotRead 0.3・ContactRepass 0.3
- 種 1 の 22.33 s: **17.7**（破片 1、GC0 0）: Weapons 11.2・SweepRun 7.8・RunCut 7.6・ContactOther 7.3・KernelPrepare 4.2・KernelBlow 3.4・Control 2.7・Bepu 2.3・DriveFighter 1.8・ApplyControl 1.7・KernelPrepareMiss 1.5・BloodPaint 1.3・PostStep 1.1・PostWounds 0.9・BlowPatch 0.8・FighterStanding 0.8・ContactRepass 0.7・BlowFinish 0.7・RenderBridges 0.6・WeaponClash 0.5・BloodRead 0.5・BloodAir 0.5・ContactSelf 0.4・BotRead 0.4・Snap 0.4・SnapFind 0.4・SweepSetup 0.4・Perception 0.3・ClashPush 0.3
- 種 1 の 22.25 s: **17.4**（破片 1、GC0 0）: Weapons 10.2・ContactOther 7.4・SweepRun 7.3・RunCut 7.1・KernelBlow 3.8・KernelPrepare 3.2・PostStep 3.1・PostWounds 3.0・Control 2.0・Bepu 1.6・DriveFighter 1.3・BloodFlow 1.2・ApplyControl 1.2・BloodBody 1.1・BlowPatch 1.1・RenderBridges 1.0・BloodPaint 0.9・KernelPrepareMiss 0.9・Snap 0.6・SnapFind 0.6・FighterStanding 0.5・BlowFinish 0.5・ContactRepass 0.5・WeaponClash 0.4・SweepSetup 0.4・BloodAir 0.4・RenderParts 0.3・BloodRead 0.3・BlowOverlap 0.3・BotRead 0.3・ContactSelf 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **56.4**（ボクセル 49.4）
- 種 1 の 0.02 s（1 フレーム目）: **8.2**（ボクセル 3.6）
- 種 1 の 27.48 s（1649 フレーム目）: **4.6**（ボクセル 2.5）
- 種 1 の 22.48 s（1349 フレーム目）: **4.2**（ボクセル 2.8）
- 種 1 の 26.48 s（1589 フレーム目）: **4.0**（ボクセル 2.0）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **8.2**、p99 3.4

**予算超え**: royale 種 1: 平均 7.84 > 6.10 ms


他のプロセスの CPU: 2 秒に最大 1.52 秒（いちばん使った物 MsMpEng.exe:0.28、8 標本、上限 2.0）。

## perf fist（2026-12-28 19:58、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 3.3 s。物理 179・判断 140。
チェックサム（計測あり）: 5618e3369343f429 / 計測なし: 5618e3369343f429（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 1.19 | 1.04 | 2.07 | 2.70 | 4.15 | 0.0% | 20 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 1.12 | 0.97 | 1.97 | 2.69 | 5.00 | 0.0% | |
| 描画の詰め（CPU） | 0.59 | 0.46 | 0.99 | 1.29 | 117.32 | | |
| 　うちボクセル（FillVoxels） | 0.41 | 0.36 | 0.81 | 1.05 | 24.31 | | |
| 試合中の GC の止まり（13 フレーム） | 0.57 | | | | 1.86 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 4 | 4 | 4 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.496 | 41.7% | 1.04 | 0.97 | 2.70 |
| 　Perception | 0.076 | 6.4% | 0.21 | 0.19 | 0.61 |
| 　BotRead | 0.107 | 9.0% | 0.26 | 0.25 | 0.67 |
| 　BotPerceive | 0.016 | 1.4% | 0.13 | 0.12 | 0.56 |
| 　BotRead2 | 0.005 | 0.4% | 0.01 | 0.01 | 0.04 |
| 　BotChoose | 0.003 | 0.3% | 0.00 | 0.00 | 0.03 |
| 　BotExecute | 0.027 | 2.3% | 0.04 | 0.04 | 0.08 |
| 　DriveFighter | 0.297 | 25.0% | 0.56 | 0.51 | 2.27 |
| 　ApplyControl | 0.287 | 24.2% | 0.55 | 0.50 | 2.25 |
| 　FighterStamina | 0.043 | 3.6% | 0.07 | 0.07 | 0.23 |
| 　FighterStanding | 0.167 | 14.1% | 0.21 | 0.21 | 0.39 |
| 　FighterDown | 0.017 | 1.4% | 0.00 | 0.00 | 0.14 |
| 　ControlTail | 0.008 | 0.7% | 0.01 | 0.01 | 0.52 |
| PreBepu | 0.017 | 1.4% | 0.02 | 0.02 | 0.48 |
| 　Remember | 0.010 | 0.8% | 0.01 | 0.01 | 0.48 |
| Bepu | 0.406 | 34.1% | 0.52 | 0.51 | 0.94 |
| CanvasImpacts | 0.007 | 0.6% | 0.01 | 0.01 | 0.37 |
| FistHits | 0.002 | 0.2% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.199 | 16.8% | 1.37 | 1.36 | 2.70 |
| 　MayTouch | 0.007 | 0.6% | 0.02 | 0.01 | 0.02 |
| 　SweepSetup | 0.017 | 1.4% | 0.08 | 0.09 | 0.62 |
| 　SetupRelative | 0.005 | 0.4% | 0.01 | 0.01 | 0.03 |
| 　SetupFar | 0.004 | 0.4% | 0.02 | 0.02 | 0.03 |
| 　SweepRun | 0.073 | 6.2% | 0.85 | 0.84 | 1.27 |
| 　RunCut | 0.072 | 6.1% | 0.84 | 0.83 | 1.26 |
| 　RunMass | 0.000 | 0.0% | 0.01 | 0.01 | 0.10 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.002 | 0.2% | 0.02 | 0.02 | 0.18 |
| 　Cut | 0.010 | 0.8% | 0.13 | 0.12 | 0.59 |
| 　WeaponClash | 0.052 | 4.4% | 0.23 | 0.25 | 0.77 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.035 | 3.0% | 0.14 | 0.14 | 0.32 |
| 　ContactOther | 0.079 | 6.6% | 0.87 | 0.85 | 1.61 |
| 　ContactClash | 0.015 | 1.3% | 0.09 | 0.10 | 0.57 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| LimbContacts | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.020 | 1.6% | 0.11 | 0.09 | 0.80 |
| After | 0.005 | 0.4% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.032 | 2.7% | 0.02 | 0.02 | 0.33 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostWounds | 0.030 | 2.5% | 0.01 | 0.02 | 0.33 |
| 　BloodGlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.011 | 0.9% | 0.01 | 0.01 | 0.09 |
| 　BloodAir | 0.002 | 0.2% | 0.00 | 0.00 | 0.03 |
| 　BloodBody | 0.003 | 0.2% | 0.00 | 0.00 | 0.03 |
| 　BloodFlow | 0.014 | 1.1% | 0.00 | 0.00 | 0.26 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.040 | 3.4% | 0.29 | 0.27 | 2.44 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.362 | 30.5% | 1.75 | 1.46 | 20.35 |
| 　KernelPrepare | 0.031 | 2.6% | 0.27 | 0.26 | 0.41 |
| 　KernelBlow | 0.040 | 3.3% | 0.57 | 0.56 | 0.97 |
| 　FinishReplay | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepareMiss | 0.016 | 1.3% | 0.09 | 0.09 | 0.23 |
| 　CacheDistance | 0.002 | 0.2% | 0.02 | 0.03 | 0.57 |
| 　CacheBeam | 0.000 | 0.0% | 0.00 | 0.00 | 0.13 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　BlowPatch | 0.004 | 0.3% | 0.04 | 0.04 | 0.08 |
| 　BlowStep | 0.001 | 0.1% | 0.01 | 0.01 | 0.01 |
| 　BlowFinish | 0.005 | 0.5% | 0.06 | 0.06 | 0.11 |
| 　BloodPaint | 0.045 | 3.8% | 0.03 | 0.04 | 4.03 |
| （枠の外） | 0.005 | 0.4% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 5.2 / 18.6 | 4.9 / 26.8 | 83% | 0.079 / 0.85 | 89% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 2.0 / 7.2 | 0.8 / 5.3 | 17% | 0.015 / 0.10 | 11% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 240 | 4.00 | 4.1 | Weapons 2.7 |  | 拳 2 ・ 削り 1 |
| 1 | 0 | 0.00 | 3.9 | Control 2.7 | gen0 |  |
| 1 | 1635 | 27.25 | 3.6 | Control 2.5 | gen0 |  |
| 1 | 624 | 10.40 | 3.4 | Weapons 1.8 |  |  |
| 1 | 241 | 4.02 | 3.3 | Weapons 1.8 |  |  |
| 1 | 623 | 10.38 | 3.2 | Weapons 1.7 |  |  |
| 1 | 625 | 10.42 | 3.0 | Weapons 1.4 |  |  |
| 1 | 260 | 4.33 | 3.0 | Weapons 1.6 |  | 拳 1 |
| 1 | 246 | 4.10 | 2.9 | Weapons 1.5 |  |  |
| 1 | 1732 | 28.87 | 2.9 | Weapons 1.4 |  |  |
| 1 | 626 | 10.43 | 2.9 | Weapons 1.4 |  |  |
| 1 | 259 | 4.32 | 2.9 | Weapons 1.5 |  |  |
| 1 | 242 | 4.03 | 2.9 | Weapons 1.5 |  |  |
| 1 | 263 | 4.38 | 2.8 | Weapons 0.9 | gen0 |  |
| 1 | 245 | 4.08 | 2.8 | Weapons 1.4 |  |  |
| 1 | 258 | 4.30 | 2.8 | Weapons 1.4 |  |  |
| 1 | 219 | 3.65 | 2.7 | Weapons 1.0 |  |  |
| 1 | 136 | 2.27 | 2.7 | Weapons 1.2 |  |  |
| 1 | 253 | 4.22 | 2.7 | Weapons 1.3 |  |  |
| 1 | 622 | 10.37 | 2.7 | Weapons 1.4 |  |  |
| 1 | 137 | 2.28 | 2.7 | Weapons 1.1 |  |  |
| 1 | 891 | 14.85 | 2.6 | Weapons 1.5 |  | 拳 1 ・ 削り 1 |
| 1 | 244 | 4.07 | 2.6 | Weapons 1.4 |  |  |
| 1 | 897 | 14.95 | 2.6 | Weapons 1.3 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 4.10 | 5.0 | 0.0（0） | 2.9 |  |
| 1 | 0.00 | 4.1 | 0.1（1） | 3.9 |  |
| 1 | 2.15 | 4.0 | 0.0（0） | 1.1 |  |
| 1 | 4.00 | 3.9 | 0.0（0） | 4.1 | 拳 2 ・ 削り 1 |
| 1 | 4.02 | 3.2 | 0.0（0） | 3.3 |  |
| 1 | 10.40 | 3.1 | 0.0（0） | 3.4 |  |
| 1 | 10.38 | 3.1 | 0.0（0） | 3.2 |  |
| 1 | 10.63 | 3.0 | 0.0（0） | 2.0 |  |
| 1 | 4.33 | 2.9 | 0.0（0） | 3.0 | 拳 1 |
| 1 | 28.87 | 2.8 | 0.0（0） | 2.9 |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 6 / 32、Candidates 655 / 6850、ScanSamples 24 / 148、ChunksTested 11 / 145、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 19 / 80、DistanceRebuildCells 103 / 1095、ChunksCleared 1 / 11、NearSweepsSelf 0 / 0、NearSweepsOther 5 / 27、NearSweepsRepass 0 / 0、NearSweepsClash 1 / 5、CallsSelf 0 / 0、CallsOther 5 / 19、CallsRepass 0 / 0、CallsClash 2 / 7、SweepSamples 2 / 29、RunSamples 1 / 7

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.00 s: **4.1**（破片 0、GC0 0）: Weapons 2.7・ContactOther 1.6・SweepRun 1.2・RunCut 1.1・Control 0.8・RenderBridges 0.8・RenderParts 0.7・KernelBlow 0.7・Cut 0.6・Bepu 0.6・SweepSetup 0.5・CacheDistance 0.4・KernelPrepare 0.4・BotRead 0.4・WeaponClash 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 0.00 s: **3.9**（破片 0、GC0 2）: RenderBridges 20.3・Control 2.7・RenderParts 2.4・DriveFighter 2.1・ApplyControl 2.1・FighterSplit 0.8・BotRead 0.3・Bepu 0.3
- 種 1 の 27.25 s: **3.6**（破片 0、GC0 1）: Control 2.5・DriveFighter 2.3・ApplyControl 2.3・Bepu 0.6・RenderBridges 0.4・Weapons 0.3
- 種 1 の 10.40 s: **3.4**（破片 0、GC0 0）: Weapons 1.8・ContactOther 1.3・SweepRun 1.3・RunCut 1.3・Control 1.0・KernelBlow 1.0・Bepu 0.5・Perception 0.5・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 4.02 s: **3.3**（破片 0、GC0 0）: Weapons 1.8・ContactOther 1.3・SweepRun 1.2・RunCut 1.2・KernelBlow 0.9・Control 0.9・RenderBridges 0.8・Bepu 0.6・BotRead 0.4・KernelPrepare 0.3・DriveFighter 0.3・BotPerceive 0.3・ApplyControl 0.3
- 種 1 の 10.38 s: **3.2**（破片 0、GC0 0）: Weapons 1.7・ContactOther 1.2・SweepRun 1.2・RunCut 1.2・Control 1.0・KernelBlow 0.9・Perception 0.5・Bepu 0.4・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 10.42 s: **3.0**（破片 0、GC0 0）: Weapons 1.4・ContactOther 1.0・SweepRun 1.0・RunCut 1.0・Control 1.0・KernelBlow 0.7・Bepu 0.5・Perception 0.4・RenderBridges 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 4.33 s: **3.0**（破片 0、GC0 0）: Weapons 1.6・ContactOther 0.9・SweepRun 0.9・RunCut 0.9・Control 0.8・RenderBridges 0.7・KernelBlow 0.5・Bepu 0.5・BotRead 0.4・KernelPrepare 0.3・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 4.10 s: **2.9**（破片 0、GC0 0）: Weapons 1.5・SweepRun 1.0・RunCut 1.0・ContactOther 0.9・Control 0.9・RenderBridges 0.7・KernelBlow 0.6・Bepu 0.5・BotRead 0.4・KernelPrepare 0.4・WeaponClash 0.4・DriveFighter 0.3・BotPerceive 0.3
- 種 1 の 28.87 s: **2.9**（破片 0、GC0 0）: Weapons 1.4・SweepRun 1.0・RunCut 1.0・Control 0.9・ContactOther 0.8・KernelBlow 0.7・Bepu 0.5・Perception 0.5・WeaponClash 0.4・RenderBridges 0.4・DriveFighter 0.3・ApplyControl 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **117.3**（ボクセル 24.3）
- 種 1 の 0.02 s（1 フレーム目）: **5.1**（ボクセル 2.4）
- 種 1 の 0.03 s（2 フレーム目）: **4.8**（ボクセル 0.6）
- 種 1 の 1.52 s（91 フレーム目）: **4.1**（ボクセル 3.9）
- 種 1 の 6.12 s（367 フレーム目）: **2.2**（ボクセル 2.1）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **5.1**、p99 1.3

予算の内: fist @building 種 1


他のプロセスの CPU: 2 秒に最大 1.48 秒（いちばん使った物 MsMpEng.exe:0.22、4 標本、上限 2.0）。

## perf fist（2026-12-28 20:01、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 4.0 s。物理 179・判断 140。
チェックサム（計測あり）: bc73d00c9539cb9f / 計測なし: bc73d00c9539cb9f（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 1.53 | 1.39 | 2.52 | 2.83 | 3.93 | 0.0% | 37 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 1.47 | 1.33 | 2.41 | 2.97 | 4.82 | 0.0% | |
| 描画の詰め（CPU） | 0.63 | 0.51 | 0.91 | 1.11 | 146.60 | | |
| 　うちボクセル（FillVoxels） | 0.45 | 0.41 | 0.79 | 0.99 | 23.23 | | |
| 試合中の GC の止まり（25 フレーム） | 0.56 | | | | 2.87 | | |
| 飛んでいる破片の数（描画の粒） | 0 | 0 | 0 | 0 | 0 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.582 | 38.1% | 1.14 | 1.05 | 3.50 |
| 　Perception | 0.085 | 5.6% | 0.24 | 0.22 | 1.13 |
| 　BotRead | 0.172 | 11.2% | 0.45 | 0.39 | 3.12 |
| 　BotPerceive | 0.019 | 1.3% | 0.12 | 0.11 | 0.46 |
| 　BotRead2 | 0.008 | 0.5% | 0.17 | 0.13 | 2.89 |
| 　BotChoose | 0.005 | 0.3% | 0.00 | 0.00 | 0.03 |
| 　BotExecute | 0.045 | 3.0% | 0.05 | 0.05 | 0.09 |
| 　DriveFighter | 0.313 | 20.5% | 0.45 | 0.43 | 2.05 |
| 　ApplyControl | 0.299 | 19.6% | 0.43 | 0.41 | 2.03 |
| 　FighterStamina | 0.048 | 3.2% | 0.07 | 0.08 | 0.20 |
| 　FighterStanding | 0.191 | 12.5% | 0.21 | 0.21 | 0.34 |
| 　ControlTail | 0.009 | 0.6% | 0.01 | 0.01 | 0.03 |
| PreBepu | 0.018 | 1.2% | 0.02 | 0.02 | 0.04 |
| 　Remember | 0.010 | 0.6% | 0.01 | 0.01 | 0.03 |
| Bepu | 0.443 | 29.0% | 0.51 | 0.51 | 0.79 |
| CanvasImpacts | 0.007 | 0.5% | 0.01 | 0.01 | 0.52 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.347 | 22.7% | 1.26 | 1.27 | 1.84 |
| 　MayTouch | 0.011 | 0.7% | 0.01 | 0.01 | 0.03 |
| 　SweepSetup | 0.029 | 1.9% | 0.14 | 0.13 | 1.49 |
| 　SetupRelative | 0.008 | 0.6% | 0.01 | 0.01 | 0.09 |
| 　SetupFar | 0.008 | 0.5% | 0.02 | 0.02 | 0.04 |
| 　SweepRun | 0.134 | 8.8% | 0.68 | 0.71 | 1.06 |
| 　RunCut | 0.132 | 8.7% | 0.68 | 0.70 | 1.06 |
| 　RunSeparate | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.000 | 0.0% | 0.00 | 0.00 | 0.13 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.004 | 0.3% | 0.02 | 0.01 | 0.22 |
| 　Cut | 0.022 | 1.4% | 0.17 | 0.15 | 0.48 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　WeaponClash | 0.104 | 6.8% | 0.22 | 0.25 | 0.75 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.071 | 4.6% | 0.13 | 0.14 | 0.29 |
| 　ContactOther | 0.140 | 9.2% | 0.76 | 0.75 | 1.60 |
| 　ContactClash | 0.031 | 2.0% | 0.09 | 0.11 | 0.57 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.35 |
| LimbContacts | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.023 | 1.5% | 0.08 | 0.07 | 0.69 |
| After | 0.005 | 0.3% | 0.01 | 0.01 | 0.02 |
| PostStep | 0.046 | 3.0% | 0.03 | 0.04 | 0.30 |
| 　PostDebris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostWounds | 0.044 | 2.9% | 0.02 | 0.04 | 0.30 |
| 　BloodRead | 0.012 | 0.8% | 0.01 | 0.01 | 0.06 |
| 　BloodAir | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　BloodBody | 0.004 | 0.2% | 0.00 | 0.00 | 0.03 |
| 　BloodFlow | 0.025 | 1.7% | 0.01 | 0.02 | 0.25 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.050 | 3.3% | 0.35 | 0.28 | 2.65 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.396 | 26.0% | 1.47 | 1.20 | 18.88 |
| 　KernelPrepare | 0.058 | 3.8% | 0.23 | 0.23 | 0.35 |
| 　KernelBlow | 0.072 | 4.7% | 0.45 | 0.46 | 0.79 |
| 　FinishReplay | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　KernelPrepareMiss | 0.024 | 1.6% | 0.07 | 0.07 | 0.21 |
| 　CacheDistance | 0.002 | 0.1% | 0.01 | 0.02 | 0.53 |
| 　CacheBeam | 0.000 | 0.0% | 0.00 | 0.00 | 0.17 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.008 | 0.5% | 0.04 | 0.04 | 0.11 |
| 　BlowStep | 0.002 | 0.1% | 0.01 | 0.01 | 0.02 |
| 　BlowFinish | 0.011 | 0.7% | 0.06 | 0.06 | 0.16 |
| 　BloodPaint | 0.046 | 3.0% | 0.02 | 0.02 | 3.73 |
| （枠の外） | 0.053 | 3.5% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 9.2 / 16.8 | 8.7 / 21.9 | 83% | 0.140 / 0.75 | 87% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 3.9 / 7.4 | 1.7 / 4.3 | 17% | 0.031 / 0.11 | 13% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 8 | 0.13 | 3.9 | Control 3.5 | gen0 |  |
| 1 | 0 | 0.00 | 3.8 | Control 2.7 | gen0 |  |
| 1 | 799 | 13.32 | 3.4 | Control 1.8 | gen0 |  |
| 1 | 1311 | 21.85 | 3.2 | Weapons 1.7 |  | 拳 1 |
| 1 | 390 | 6.50 | 3.2 | Weapons 1.4 |  |  |
| 1 | 100 | 1.67 | 3.1 | Weapons 1.6 |  | 拳 1 |
| 1 | 427 | 7.12 | 3.1 | Weapons 1.8 |  | 拳 1 |
| 1 | 976 | 16.27 | 3.1 | Weapons 1.6 |  | 拳 1 |
| 1 | 419 | 6.98 | 3.0 | Weapons 1.8 | gen0 |  |
| 1 | 694 | 11.57 | 3.0 | Weapons 1.4 |  |  |
| 1 | 1564 | 26.07 | 3.0 | Weapons 1.5 |  | 拳 1 |
| 1 | 310 | 5.17 | 3.0 | Weapons 1.4 |  |  |
| 1 | 691 | 11.52 | 2.9 | Weapons 1.5 |  |  |
| 1 | 716 | 11.93 | 2.9 | Weapons 1.2 |  |  |
| 1 | 272 | 4.53 | 2.9 | Weapons 1.2 |  |  |
| 1 | 102 | 1.70 | 2.9 | Weapons 1.4 |  |  |
| 1 | 373 | 6.22 | 2.9 | Control 1.1 | gen0 |  |
| 1 | 975 | 16.25 | 2.8 | Weapons 1.4 |  |  |
| 1 | 692 | 11.53 | 2.8 | Weapons 1.3 |  |  |
| 1 | 1307 | 21.78 | 2.8 | Weapons 1.3 |  |  |
| 1 | 1231 | 20.52 | 2.8 | Weapons 1.4 |  |  |
| 1 | 314 | 5.23 | 2.8 | Weapons 1.2 |  |  |
| 1 | 348 | 5.80 | 2.8 | Weapons 1.2 |  |  |
| 1 | 1305 | 21.75 | 2.8 | Weapons 1.3 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 5.32 | 4.8 | 0.0（0） | 2.6 |  |
| 1 | 3.63 | 4.4 | 0.0（0） | 2.1 |  |
| 1 | 0.00 | 4.4 | 0.1（1） | 3.8 |  |
| 1 | 21.77 | 3.5 | 0.0（0） | 2.7 |  |
| 1 | 6.28 | 3.4 | 0.0（0） | 2.8 |  |
| 1 | 21.78 | 3.4 | 0.0（0） | 2.8 |  |
| 1 | 22.25 | 3.2 | 0.0（0） | 2.5 |  |
| 1 | 21.85 | 3.2 | 0.0（0） | 3.2 | 拳 1 |
| 1 | 22.07 | 3.2 | 0.0（0） | 1.4 |  |
| 1 | 20.50 | 3.1 | 0.0（0） | 2.6 |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 10 / 26、Candidates 1416 / 6325、ScanSamples 45 / 108、ChunksTested 20 / 87、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 19 / 40、DistanceRebuildCells 93 / 385、ChunksCleared 3 / 9、NearSweepsSelf 0 / 0、NearSweepsOther 9 / 22、NearSweepsRepass 0 / 0、NearSweepsClash 2 / 4、CallsSelf 0 / 0、CallsOther 9 / 17、CallsRepass 0 / 0、CallsClash 4 / 7、SweepSamples 5 / 27、RunSamples 1 / 6

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.13 s: **3.9**（破片 0、GC0 1）: Control 3.5・BotRead 3.1・BotRead2 2.9・RenderBridges 0.6・DriveFighter 0.3・Bepu 0.3
- 種 1 の 0.00 s: **3.8**（破片 0、GC0 2）: RenderBridges 18.9・Control 2.7・RenderParts 2.6・DriveFighter 2.1・ApplyControl 2.0・FighterSplit 0.7・BotRead 0.4・Bepu 0.3
- 種 1 の 13.32 s: **3.4**（破片 0、GC0 1）: Control 1.8・Perception 1.1・Weapons 0.8・Bepu 0.6・ContactOther 0.5・SweepRun 0.5・RunCut 0.4・DriveFighter 0.4・RenderBridges 0.4・ApplyControl 0.4
- 種 1 の 21.85 s: **3.2**（破片 0、GC0 0）: Weapons 1.7・ContactOther 1.1・SweepRun 1.1・RunCut 1.1・KernelBlow 0.8・Control 0.7・Bepu 0.5・DriveFighter 0.4・ApplyControl 0.4・RenderBridges 0.4・Cut 0.3
- 種 1 の 6.50 s: **3.2**（破片 0、GC0 0）: Weapons 1.4・Control 0.9・ContactOther 0.9・SweepRun 0.9・RunCut 0.9・Bepu 0.7・KernelBlow 0.5・RenderBridges 0.4・Perception 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3
- 種 1 の 1.67 s: **3.1**（破片 0、GC0 0）: Weapons 1.6・Control 1.0・SweepRun 0.9・RunCut 0.9・ContactOther 0.9・RenderParts 0.8・KernelBlow 0.7・RenderBridges 0.7・BotRead 0.5・Bepu 0.4・Cut 0.4・DriveFighter 0.3・BotPerceive 0.3・ApplyControl 0.3
- 種 1 の 7.12 s: **3.1**（破片 0、GC0 0）: Weapons 1.8・SweepRun 0.9・RunCut 0.9・ContactOther 0.8・Control 0.7・KernelBlow 0.6・Cut 0.5・RenderParts 0.5・WeaponClash 0.4・Bepu 0.4・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3
- 種 1 の 16.27 s: **3.1**（破片 0、GC0 0）: Weapons 1.6・ContactOther 0.9・SweepRun 0.8・RunCut 0.8・Control 0.7・Bepu 0.6・KernelBlow 0.5・RenderBridges 0.5・RenderParts 0.4・DriveFighter 0.4・ApplyControl 0.4・Cut 0.4・KernelPrepare 0.3
- 種 1 の 6.98 s: **3.0**（破片 0、GC0 1）: Weapons 1.8・ContactOther 1.6・SweepSetup 1.5・Control 0.6・RenderBridges 0.5・Bepu 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 11.57 s: **3.0**（破片 0、GC0 0）: Weapons 1.4・Control 0.9・SweepRun 0.9・RunCut 0.9・ContactOther 0.9・KernelBlow 0.7・Bepu 0.5・Perception 0.4・DriveFighter 0.4・ApplyControl 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **146.6**（ボクセル 23.2）
- 種 1 の 0.02 s（1 フレーム目）: **4.6**（ボクセル 2.4）
- 種 1 の 16.62 s（997 フレーム目）: **4.2**（ボクセル 0.4）
- 種 1 の 3.67 s（220 フレーム目）: **1.7**（ボクセル 1.6）
- 種 1 の 1.67 s（100 フレーム目）: **1.6**（ボクセル 1.5）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **4.6**、p99 1.1

予算の内: fist @press-factory 種 1


他のプロセスの CPU: 2 秒に最大 1.11 秒（いちばん使った物 MsMpEng.exe:0.09、4 標本、上限 2.0）。

## perf fist（2026-12-28 20:01、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 10.1 s。物理 179・判断 140。
チェックサム（計測あり）: 1439fd1348c84f8e / 計測なし: 1439fd1348c84f8e（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 4.26 | 4.09 | 5.51 | 6.71 | 14.85 | 0.0% | 55 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 4.09 | 3.98 | 5.15 | 5.98 | 14.00 | 0.0% | |
| 描画の詰め（CPU） | 1.09 | 0.92 | 1.67 | 2.51 | 176.17 | | |
| 　うちボクセル（FillVoxels） | 0.72 | 0.64 | 1.17 | 1.69 | 45.01 | | |
| 試合中の GC の止まり（32 フレーム） | 0.49 | | | | 1.54 | | |
| 飛んでいる破片の数（描画の粒） | 1 | 0 | 4 | 6 | 6 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.661 | 39.0% | 2.94 | 2.69 | 7.56 |
| 　Perception | 0.094 | 2.2% | 0.13 | 0.12 | 0.34 |
| 　BotRead | 0.121 | 2.8% | 0.25 | 0.24 | 0.54 |
| 　BotPerceive | 0.024 | 0.6% | 0.07 | 0.08 | 0.43 |
| 　BotRead2 | 0.006 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　BotChoose | 0.004 | 0.1% | 0.01 | 0.01 | 0.06 |
| 　BotExecute | 0.024 | 0.6% | 0.04 | 0.04 | 0.08 |
| 　DriveFighter | 1.241 | 29.1% | 2.18 | 1.97 | 4.66 |
| 　ApplyControl | 1.150 | 27.0% | 1.74 | 1.62 | 4.44 |
| 　FighterStamina | 0.171 | 4.0% | 0.27 | 0.25 | 0.62 |
| 　FighterStanding | 0.784 | 18.4% | 1.09 | 1.03 | 1.51 |
| 　FighterDown | 0.033 | 0.8% | 0.01 | 0.01 | 0.31 |
| 　ControlTail | 0.027 | 0.6% | 0.04 | 0.03 | 0.09 |
| PreBepu | 0.061 | 1.4% | 0.08 | 0.08 | 0.12 |
| 　Remember | 0.039 | 0.9% | 0.05 | 0.05 | 0.07 |
| Bepu | 0.941 | 22.1% | 1.22 | 1.19 | 1.69 |
| CanvasImpacts | 0.033 | 0.8% | 0.04 | 0.04 | 0.16 |
| FistHits | 0.003 | 0.1% | 0.01 | 0.01 | 0.03 |
| Weapons | 1.373 | 32.2% | 3.19 | 3.16 | 4.35 |
| 　MayTouch | 0.075 | 1.8% | 0.09 | 0.09 | 0.14 |
| 　SweepSetup | 0.096 | 2.2% | 0.27 | 0.24 | 1.09 |
| 　SetupRelative | 0.035 | 0.8% | 0.05 | 0.05 | 0.08 |
| 　SetupFar | 0.023 | 0.5% | 0.07 | 0.06 | 0.46 |
| 　SweepRun | 0.492 | 11.6% | 1.64 | 1.67 | 2.58 |
| 　RunCut | 0.486 | 11.4% | 1.62 | 1.65 | 2.54 |
| 　RunSeparate | 0.002 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.000 | 0.0% | 0.00 | 0.00 | 0.09 |
| 　Snap | 0.043 | 1.0% | 0.16 | 0.16 | 0.27 |
| 　SnapFind | 0.041 | 1.0% | 0.16 | 0.15 | 0.26 |
| 　Bend | 0.002 | 0.0% | 0.00 | 0.01 | 0.17 |
| 　Cut | 0.007 | 0.2% | 0.00 | 0.01 | 0.38 |
| 　Debris | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　WeaponClash | 0.699 | 16.4% | 2.37 | 2.24 | 3.53 |
| 　ClashAfter | 0.004 | 0.1% | 0.02 | 0.02 | 0.03 |
| 　ClashPush | 0.199 | 4.7% | 0.36 | 0.34 | 0.59 |
| 　ContactSelf | 0.013 | 0.3% | 0.00 | 0.00 | 0.63 |
| 　ContactOther | 0.145 | 3.4% | 0.13 | 0.23 | 1.52 |
| 　ContactRepass | 0.002 | 0.0% | 0.00 | 0.00 | 0.07 |
| 　ContactClash | 0.483 | 11.3% | 1.96 | 1.86 | 3.24 |
| Disconnect | 0.005 | 0.1% | 0.07 | 0.06 | 1.20 |
| Kicks | 0.002 | 0.0% | 0.00 | 0.00 | 0.56 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 0.53 |
| FighterSplit | 0.066 | 1.5% | 0.17 | 0.15 | 1.19 |
| After | 0.006 | 0.1% | 0.01 | 0.01 | 0.05 |
| PostStep | 0.088 | 2.1% | 0.13 | 0.13 | 0.37 |
| 　PostDebris | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostWounds | 0.085 | 2.0% | 0.13 | 0.13 | 0.36 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.019 | 0.5% | 0.04 | 0.03 | 0.08 |
| 　BloodAir | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BloodBody | 0.001 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　BloodFlow | 0.062 | 1.5% | 0.09 | 0.09 | 0.30 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.058 | 1.4% | 0.28 | 0.23 | 3.61 |
| 　RenderFragments | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.629 | 14.8% | 3.27 | 2.72 | 37.12 |
| 　KernelPrepare | 0.171 | 4.0% | 0.47 | 0.49 | 0.92 |
| 　KernelBlow | 0.311 | 7.3% | 1.13 | 1.15 | 1.94 |
| 　FinishReplay | 0.003 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　KernelPrepareMiss | 0.049 | 1.2% | 0.10 | 0.10 | 0.44 |
| 　CacheFilled | 0.000 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　CacheDistance | 0.003 | 0.1% | 0.06 | 0.05 | 0.59 |
| 　CacheBeam | 0.001 | 0.0% | 0.07 | 0.06 | 1.04 |
| 　BlowOverlap | 0.000 | 0.0% | 0.00 | 0.00 | 0.05 |
| 　BlowGive | 0.005 | 0.1% | 0.02 | 0.02 | 0.05 |
| 　BlowPatch | 0.050 | 1.2% | 0.17 | 0.17 | 0.29 |
| 　BlowStep | 0.017 | 0.4% | 0.07 | 0.07 | 0.12 |
| 　BlowFinish | 0.085 | 2.0% | 0.30 | 0.30 | 0.58 |
| 　BloodPaint | 0.211 | 5.0% | 0.42 | 0.41 | 4.29 |
| （枠の外） | 0.020 | 0.5% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 3.5 / 1.9 | 0.1 / 0.0 | 0% | 0.013 / 0.00 | 0% |
| 相手の体（最初の掃き） | 20.8 / 24.0 | 8.2 / 6.5 | 18% | 0.145 / 0.23 | 11% |
| 掃き直し（2 回目以降） | 0.2 / 0.2 | 0.1 / 0.0 | 0% | 0.002 / 0.00 | 0% |
| 武器どうし | 41.4 / 76.1 | 11.7 / 29.0 | 82% | 0.483 / 1.86 | 89% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 14.9 | Control 7.6 | gen0 |  |
| 1 | 27 | 0.45 | 9.5 | Weapons 4.4 |  |  |
| 1 | 78 | 1.30 | 8.5 | Control 3.2 |  |  |
| 1 | 86 | 1.43 | 8.2 | Control 3.1 |  |  |
| 1 | 6 | 0.10 | 8.0 | Control 3.4 |  |  |
| 1 | 26 | 0.43 | 7.9 | Control 3.5 |  |  |
| 1 | 77 | 1.28 | 7.7 | Weapons 3.2 |  |  |
| 1 | 85 | 1.42 | 7.6 | Weapons 3.0 |  |  |
| 1 | 19 | 0.32 | 7.3 | Weapons 4.1 | gen0 |  |
| 1 | 429 | 7.15 | 7.2 | Control 2.8 |  |  |
| 1 | 23 | 0.38 | 7.1 | Weapons 3.6 |  |  |
| 1 | 430 | 7.17 | 7.1 | Control 2.8 |  |  |
| 1 | 28 | 0.47 | 7.1 | Weapons 3.0 |  |  |
| 1 | 25 | 0.42 | 7.0 | Weapons 3.3 |  |  |
| 1 | 1117 | 18.62 | 7.0 | Control 4.0 |  |  |
| 1 | 24 | 0.40 | 6.9 | Weapons 3.5 |  |  |
| 1 | 22 | 0.37 | 6.7 | Weapons 3.5 |  |  |
| 1 | 137 | 2.28 | 6.7 | Weapons 3.0 |  |  |
| 1 | 18 | 0.30 | 6.6 | Weapons 3.5 |  |  |
| 1 | 194 | 3.23 | 6.6 | Weapons 3.4 |  |  |
| 1 | 228 | 3.80 | 6.5 | Weapons 3.1 |  |  |
| 1 | 9 | 0.15 | 6.5 | Weapons 3.1 |  |  |
| 1 | 93 | 1.55 | 6.3 | Weapons 2.5 |  |  |
| 1 | 15 | 0.25 | 6.3 | Weapons 2.9 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 0.00 | 14.0 | 0.1（1） | 14.9 |  |
| 1 | 0.10 | 10.2 | 0.0（0） | 8.0 |  |
| 1 | 2.18 | 7.9 | 0.0（0） | 4.6 |  |
| 1 | 1.00 | 7.8 | 0.0（0） | 4.7 |  |
| 1 | 0.43 | 7.1 | 0.0（0） | 7.9 |  |
| 1 | 27.52 | 6.6 | 0.1（1） | 5.2 | 拳 1 |
| 1 | 7.35 | 6.6 | 0.0（0） | 5.2 |  |
| 1 | 27.73 | 6.5 | 2.4（10） | 4.1 |  |
| 1 | 18.62 | 6.5 | 0.0（0） | 7.0 |  |
| 1 | 7.37 | 6.4 | 0.0（0） | 4.9 |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 20 / 35、Candidates 5212 / 14599、ScanSamples 61 / 126、ChunksTested 322 / 1217、BridgeCells 0 / 0、FilledRebuildCells 58 / 1640、BeamRebuildCells 46 / 1224、DistanceRebuildCells 150 / 3534、ChunksCleared 5 / 4、NearSweepsSelf 0 / 0、NearSweepsOther 8 / 5、NearSweepsRepass 0 / 0、NearSweepsClash 12 / 30、CallsSelf 4 / 2、CallsOther 21 / 24、CallsRepass 0 / 0、CallsClash 41 / 78、SweepSamples 9 / 40、RunSamples 4 / 13

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **14.9**（破片 0、GC0 5）: RenderBridges 37.1・Control 7.6・DriveFighter 4.7・ApplyControl 4.4・Weapons 3.8・RenderParts 3.6・WeaponClash 3.0・ContactClash 2.6・SweepRun 1.5・RunCut 1.5・Disconnect 1.2・FighterSplit 1.2・FighterStanding 1.1・SweepSetup 1.1・CacheBeam 1.0・Bepu 0.9・KernelPrepare 0.9・FighterStamina 0.6・CacheDistance 0.6・KernelBlow 0.6・SetupFar 0.5・KernelPrepareMiss 0.4・ClashPush 0.4・BotRead 0.4・Perception 0.3
- 種 1 の 0.45 s: **9.5**（破片 0、GC0 0）: Weapons 4.4・WeaponClash 3.5・Control 3.1・ContactClash 3.0・SweepRun 2.6・RunCut 2.5・DriveFighter 2.3・ApplyControl 2.1・KernelBlow 1.9・RenderBridges 1.8・FighterStanding 1.4・Bepu 1.4・BloodPaint 0.8・KernelPrepare 0.6・BlowFinish 0.6・ClashPush 0.4・FighterStamina 0.3・BotRead 0.3
- 種 1 の 1.30 s: **8.5**（破片 0、GC0 0）: Control 3.2・Weapons 3.1・DriveFighter 2.4・WeaponClash 2.2・ApplyControl 2.2・Bepu 1.7・ContactClash 1.6・FighterStanding 1.5・RenderBridges 1.5・SweepRun 1.3・RunCut 1.3・KernelBlow 0.8・ClashPush 0.6・BloodPaint 0.4・KernelPrepare 0.4・FighterStamina 0.4・BotRead 0.3
- 種 1 の 1.43 s: **8.2**（破片 0、GC0 0）: Control 3.1・Weapons 3.1・DriveFighter 2.3・WeaponClash 2.2・ApplyControl 2.1・Bepu 1.6・ContactClash 1.6・FighterStanding 1.5・SweepRun 1.3・RunCut 1.3・RenderBridges 1.0・KernelBlow 0.9・ClashPush 0.5・KernelPrepare 0.4・BloodPaint 0.4・FighterStamina 0.3・BotRead 0.3
- 種 1 の 0.10 s: **8.0**（破片 0、GC0 0）: Control 3.4・Weapons 3.3・DriveFighter 2.9・WeaponClash 2.7・ContactClash 2.4・SweepRun 1.9・RunCut 1.8・RenderBridges 1.8・ApplyControl 1.4・KernelBlow 1.4・FighterStanding 1.0・Bepu 1.0・KernelPrepare 0.5・BloodPaint 0.4・BlowFinish 0.4・SweepSetup 0.4
- 種 1 の 0.43 s: **7.9**（破片 0、GC0 0）: Control 3.5・Weapons 3.2・DriveFighter 3.0・WeaponClash 2.6・ContactClash 2.3・RenderBridges 2.0・SweepRun 1.9・RunCut 1.9・KernelBlow 1.4・ApplyControl 1.2・Bepu 1.0・FighterStanding 0.9・BloodPaint 0.7・KernelPrepare 0.4・BlowFinish 0.4
- 種 1 の 1.28 s: **7.7**（破片 0、GC0 0）: Weapons 3.2・Control 2.5・WeaponClash 2.4・DriveFighter 1.8・ContactClash 1.8・ApplyControl 1.7・SweepRun 1.5・RunCut 1.5・RenderBridges 1.4・Bepu 1.3・FighterStanding 1.2・KernelBlow 1.0・BloodPaint 0.6・ClashPush 0.5・KernelPrepare 0.4
- 種 1 の 1.42 s: **7.6**（破片 0、GC0 0）: Weapons 3.0・Control 2.5・WeaponClash 2.2・DriveFighter 1.8・ApplyControl 1.7・ContactClash 1.7・Bepu 1.4・SweepRun 1.4・RunCut 1.4・FighterStanding 1.2・RenderBridges 1.1・KernelBlow 0.9・BloodPaint 0.6・ClashPush 0.4・KernelPrepare 0.4・PostStep 0.3・PostWounds 0.3
- 種 1 の 0.32 s: **7.3**（破片 0、GC0 1）: Weapons 4.1・WeaponClash 3.5・ContactClash 3.2・SweepRun 2.1・RunCut 2.1・Control 1.8・KernelBlow 1.5・DriveFighter 1.3・RenderBridges 1.2・ApplyControl 1.2・Bepu 1.0・SweepSetup 1.0・FighterStanding 0.8・KernelPrepare 0.5・BloodPaint 0.5・BlowFinish 0.4
- 種 1 の 7.15 s: **7.2**（破片 0、GC0 0）: Control 2.8・Weapons 2.5・DriveFighter 2.1・ApplyControl 1.9・Bepu 1.4・FighterStanding 1.4・WeaponClash 1.1・RenderBridges 1.1・ContactClash 0.6・SweepRun 0.5・RunCut 0.5・ClashPush 0.4・KernelBlow 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **176.2**（ボクセル 45.0）
- 種 1 の 0.02 s（1 フレーム目）: **12.2**（ボクセル 4.5）
- 種 1 の 0.43 s（26 フレーム目）: **3.3**（ボクセル 2.3）
- 種 1 の 0.45 s（27 フレーム目）: **3.1**（ボクセル 2.0）
- 種 1 の 0.03 s（2 フレーム目）: **3.0**（ボクセル 2.3）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **12.2**、p99 2.5

予算の内: fist @restaurant 種 1


他のプロセスの CPU: 2 秒に最大 0.78 秒（いちばん使った物 MsMpEng.exe:0.16、6 標本、上限 2.0）。

## perf fist（2026-12-28 20:02、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 5.8 s。物理 179・判断 140。
チェックサム（計測あり）: 580929f0aadf21cb / 計測なし: 580929f0aadf21cb（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.28 | 2.09 | 3.55 | 4.23 | 61.17 | 0.1% | 44 / 1 |
| 物理（隠した切り替えを除く） | 2.25 | 2.08 | 3.55 | 4.22 | 6.58 | 0.0% | |
| 隠した切り替え（1 回、暗転の間） | 61.17 | | | | 61.17 | | |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 2.27 | 2.08 | 3.58 | 4.58 | 14.47 | 0.0% | |
| 描画の詰め（CPU） | 0.87 | 0.68 | 1.22 | 1.67 | 251.04 | | |
| 　うちボクセル（FillVoxels） | 0.40 | 0.39 | 0.72 | 0.96 | 23.36 | | |
| 試合中の GC の止まり（25 フレーム） | 0.80 | | | | 4.93 | | |
| 飛んでいる破片の数（描画の粒） | 142 | 96 | 358 | 402 | 421 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.101 | 48.2% | 1.73 | 1.65 | 4.27 |
| 　Perception | 0.098 | 4.3% | 0.22 | 0.19 | 1.69 |
| 　BotRead | 0.669 | 29.3% | 0.94 | 0.93 | 3.72 |
| 　BotPerceive | 0.029 | 1.3% | 0.24 | 0.21 | 3.01 |
| 　BotRead2 | 0.006 | 0.3% | 0.01 | 0.01 | 0.05 |
| 　BotChoose | 0.004 | 0.2% | 0.00 | 0.00 | 0.04 |
| 　BotExecute | 0.206 | 9.0% | 0.23 | 0.24 | 0.51 |
| 　DriveFighter | 0.312 | 13.6% | 0.57 | 0.52 | 2.21 |
| 　ApplyControl | 0.295 | 12.9% | 0.55 | 0.50 | 2.19 |
| 　FighterStamina | 0.046 | 2.0% | 0.08 | 0.08 | 0.20 |
| 　FighterStanding | 0.170 | 7.4% | 0.20 | 0.20 | 0.35 |
| 　FighterDown | 0.017 | 0.7% | 0.01 | 0.01 | 0.12 |
| 　ControlTail | 0.008 | 0.4% | 0.01 | 0.01 | 0.03 |
| PreBepu | 0.026 | 1.1% | 0.03 | 0.03 | 0.41 |
| 　Remember | 0.015 | 0.6% | 0.02 | 0.02 | 0.40 |
| Bepu | 0.459 | 20.1% | 0.55 | 0.55 | 0.81 |
| CanvasImpacts | 0.015 | 0.7% | 0.02 | 0.02 | 0.51 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.02 |
| Weapons | 0.430 | 18.8% | 1.95 | 1.91 | 3.99 |
| 　MayTouch | 0.011 | 0.5% | 0.01 | 0.01 | 0.03 |
| 　SweepSetup | 0.033 | 1.4% | 0.08 | 0.12 | 1.35 |
| 　SetupRelative | 0.010 | 0.4% | 0.02 | 0.02 | 0.04 |
| 　SetupFar | 0.008 | 0.3% | 0.02 | 0.02 | 0.04 |
| 　SweepRun | 0.157 | 6.9% | 1.29 | 1.23 | 2.97 |
| 　RunCut | 0.153 | 6.7% | 1.25 | 1.19 | 2.85 |
| 　RunMass | 0.002 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　Snap | 0.009 | 0.4% | 0.15 | 0.13 | 0.63 |
| 　SnapFind | 0.008 | 0.4% | 0.15 | 0.13 | 0.63 |
| 　SnapSplit | 0.000 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　Bend | 0.003 | 0.1% | 0.01 | 0.01 | 0.51 |
| 　Cut | 0.016 | 0.7% | 0.09 | 0.08 | 0.63 |
| 　Debris | 0.001 | 0.0% | 0.03 | 0.02 | 0.12 |
| 　WeaponClash | 0.169 | 7.4% | 1.32 | 1.21 | 3.43 |
| 　ClashAfter | 0.002 | 0.1% | 0.03 | 0.03 | 0.12 |
| 　ClashPush | 0.066 | 2.9% | 0.10 | 0.12 | 0.28 |
| 　ContactOther | 0.107 | 4.7% | 0.36 | 0.43 | 1.42 |
| 　ContactClash | 0.098 | 4.3% | 1.18 | 1.06 | 3.31 |
| Disconnect | 0.011 | 0.5% | 0.19 | 0.16 | 0.64 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| LimbContacts | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.023 | 1.0% | 0.16 | 0.13 | 0.92 |
| After | 0.005 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.194 | 8.5% | 3.45 | 2.64 | 59.56 |
| 　PostDebris | 0.088 | 3.9% | 0.07 | 0.07 | 0.32 |
| 　PostWounds | 0.071 | 3.1% | 0.08 | 0.09 | 0.28 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.017 | 0.7% | 0.02 | 0.02 | 0.05 |
| 　BloodAir | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　BloodBody | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodFlow | 0.052 | 2.3% | 0.06 | 0.07 | 0.25 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.033 | 1.5% | 3.30 | 2.47 | 59.31 |
| 　RoundWorld | 0.001 | 0.0% | 0.05 | 0.04 | 0.96 |
| 　RoundSpawn | 0.000 | 0.0% | 0.04 | 0.03 | 0.79 |
| 　RoundBodies | 0.024 | 1.0% | 2.38 | 1.78 | 42.82 |
| 　BodyGrid | 0.016 | 0.7% | 1.55 | 1.16 | 27.95 |
| 　BodyRigid | 0.001 | 0.0% | 0.06 | 0.04 | 1.04 |
| 　BodyParts | 0.001 | 0.0% | 0.11 | 0.08 | 1.94 |
| 　BodyBridges | 0.007 | 0.3% | 0.66 | 0.49 | 11.79 |
| 　RoundArm | 0.008 | 0.3% | 0.80 | 0.60 | 14.37 |
| 　RoundControl | 0.000 | 0.0% | 0.01 | 0.00 | 0.11 |
| 　RenderParts | 0.043 | 1.9% | 0.24 | 0.21 | 2.45 |
| 　RenderBridges | 0.340 | 14.9% | 2.55 | 2.03 | 19.69 |
| 　KernelPrepare | 0.068 | 3.0% | 0.41 | 0.40 | 0.83 |
| 　KernelBlow | 0.083 | 3.6% | 0.83 | 0.78 | 2.21 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.022 | 1.0% | 0.04 | 0.04 | 0.34 |
| 　CacheFilled | 0.001 | 0.0% | 0.06 | 0.04 | 0.83 |
| 　CacheDistance | 0.003 | 0.2% | 0.05 | 0.08 | 0.67 |
| 　CacheBeam | 0.012 | 0.5% | 0.68 | 0.52 | 10.13 |
| 　BlowOverlap | 0.002 | 0.1% | 0.09 | 0.07 | 0.46 |
| 　BlowGive | 0.000 | 0.0% | 0.01 | 0.01 | 0.04 |
| 　BlowPatch | 0.020 | 0.9% | 0.33 | 0.29 | 1.03 |
| 　BlowStep | 0.003 | 0.1% | 0.06 | 0.05 | 0.31 |
| 　BlowFinish | 0.010 | 0.4% | 0.04 | 0.05 | 0.22 |
| 　BloodPaint | 0.218 | 9.5% | 0.23 | 0.24 | 4.15 |
| （枠の外） | 0.018 | 0.8% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 7.8 / 13.1 | 5.8 / 12.4 | 48% | 0.107 / 0.43 | 29% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 12.3 / 26.6 | 3.5 / 13.5 | 52% | 0.098 / 1.06 | 71% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 1201 | 20.02 | 61.2 | PostStep 59.6 | gen2 | 落ちた破片 4 ・ ラウンド 1→2 |
| 1 | 729 | 12.15 | 6.6 | Weapons 4.0 |  | 削り 5 ・ セル 351 ・ 落ちた破片 7 |
| 1 | 1354 | 22.57 | 6.0 | Control 4.3 | gen0 |  |
| 1 | 0 | 0.00 | 5.9 | Control 3.4 | gen0 |  |
| 1 | 1202 | 20.03 | 5.5 | Control 3.2 |  |  |
| 1 | 927 | 15.45 | 5.4 | Weapons 3.2 |  | 削り 4 ・ セル 362 ・ 落ちた破片 2 |
| 1 | 306 | 5.10 | 5.2 | Weapons 2.9 |  | 削り 4 ・ セル 160 ・ 落ちた破片 2 |
| 1 | 686 | 11.43 | 5.1 | Weapons 2.5 | gen0 | 拳 1 |
| 1 | 113 | 1.88 | 5.0 | Weapons 2.6 |  | 削り 4 ・ セル 10 |
| 1 | 307 | 5.12 | 4.8 | Weapons 2.5 |  | 拳 1 ・ 削り 4 ・ セル 34 ・ 落ちた破片 5 |
| 1 | 1315 | 21.92 | 4.7 | Weapons 2.7 |  | 削り 4 ・ セル 10 |
| 1 | 719 | 11.98 | 4.5 | Weapons 2.3 |  | 削り 3 ・ セル 285 ・ 落ちた破片 1 |
| 1 | 1630 | 27.17 | 4.5 | Weapons 1.7 | gen0 |  |
| 1 | 114 | 1.90 | 4.4 | Weapons 2.3 |  |  |
| 1 | 115 | 1.92 | 4.3 | Weapons 2.1 |  |  |
| 1 | 1787 | 29.78 | 4.2 | Weapons 2.0 |  | 削り 3 ・ セル 5 ・ 落ちた破片 2 |
| 1 | 1364 | 22.73 | 4.2 | Control 1.8 |  | 落ちた破片 1 |
| 1 | 1465 | 24.42 | 4.2 | Control 2.4 | gen0 |  |
| 1 | 439 | 7.32 | 4.2 | Weapons 1.8 |  | 削り 1 ・ 落ちた破片 1 |
| 1 | 1333 | 22.22 | 4.2 | Control 1.7 |  |  |
| 1 | 1314 | 21.90 | 4.2 | Weapons 2.1 |  | 削り 4 ・ セル 4 |
| 1 | 687 | 11.45 | 4.2 | Weapons 1.9 |  |  |
| 1 | 720 | 12.00 | 4.2 | Weapons 1.9 |  | 削り 4 ・ セル 73 |
| 1 | 97 | 1.62 | 4.1 | Weapons 1.8 |  | 削り 1 ・ セル 2 |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 20.03 | 14.5 | 0.0（0） | 5.5 |  |
| 1 | 12.15 | 6.7 | 0.0（0） | 6.6 | 削り 5 ・ セル 351 ・ 落ちた破片 7 |
| 1 | 0.00 | 6.1 | 0.1（1） | 5.9 |  |
| 1 | 15.45 | 6.0 | 0.0（0） | 5.4 | 削り 4 ・ セル 362 ・ 落ちた破片 2 |
| 1 | 3.63 | 5.3 | 0.0（0） | 2.7 |  |
| 1 | 1.35 | 5.3 | 0.0（0） | 2.4 |  |
| 1 | 5.10 | 5.2 | 0.0（0） | 5.2 | 削り 4 ・ セル 160 ・ 落ちた破片 2 |
| 1 | 18.55 | 5.0 | 0.0（0） | 3.5 | 削り 4 ・ セル 29 ・ 落ちた破片 4 |
| 1 | 5.12 | 4.9 | 0.0（0） | 4.8 | 拳 1 ・ 削り 4 ・ セル 34 ・ 落ちた破片 5 |
| 1 | 11.43 | 4.8 | 0.0（0） | 5.1 | 拳 1 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 9 / 26、Candidates 2041 / 17285、ScanSamples 37 / 83、ChunksTested 22 / 127、BridgeCells 0 / 0、FilledRebuildCells 51 / 4541、BeamRebuildCells 87 / 4728、DistanceRebuildCells 210 / 4854、ChunksCleared 3 / 18、NearSweepsSelf 0 / 0、NearSweepsOther 6 / 12、NearSweepsRepass 0 / 0、NearSweepsClash 4 / 14、CallsSelf 0 / 0、CallsOther 8 / 12、CallsRepass 0 / 0、CallsClash 12 / 27、SweepSamples 5 / 36、RunSamples 2 / 21

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 20.02 s: **61.2**（破片 0、GC0 6）: PostStep 59.6・PostRound 59.3・RoundBodies 42.8・BodyGrid 27.9・RenderBridges 19.7・RoundArm 14.4・BodyBridges 11.8・CacheBeam 10.1・BodyParts 1.9・BodyRigid 1.0・RoundWorld 1.0・Control 0.8・CacheFilled 0.8・RoundSpawn 0.8・CacheDistance 0.7・RenderParts 0.6・Bepu 0.5・BotRead 0.4・BloodPaint 0.3
- 種 1 の 12.15 s: **6.6**（破片 0、GC0 0）: Weapons 4.0・WeaponClash 3.4・ContactClash 3.3・SweepRun 3.0・RunCut 2.8・KernelBlow 2.2・Control 1.4・BlowPatch 1.0・BotRead 1.0・Snap 0.6・KernelPrepare 0.6・SnapFind 0.6・CacheBeam 0.5・BlowOverlap 0.5・Disconnect 0.4・Bepu 0.4・ContactOther 0.4・RenderBridges 0.3・DriveFighter 0.3・ApplyControl 0.3・BlowStep 0.3
- 種 1 の 22.57 s: **6.0**（破片 0、GC0 1）: Control 4.3・BotRead 3.7・BotPerceive 3.0・Weapons 0.9・Bepu 0.6・ContactOther 0.5・SweepRun 0.4・RunCut 0.4・DriveFighter 0.4・ApplyControl 0.4・RenderBridges 0.3
- 種 1 の 0.00 s: **5.9**（破片 0、GC0 5）: RenderBridges 19.4・Control 3.4・RenderParts 2.5・DriveFighter 2.2・ApplyControl 2.2・FighterSplit 0.9・BotRead 0.9・Disconnect 0.6・Bepu 0.5・Weapons 0.3
- 種 1 の 20.03 s: **5.5**（破片 0、GC0 0）: Control 3.2・DriveFighter 2.1・ApplyControl 2.0・BotRead 0.9・FighterSplit 0.8・Disconnect 0.6・Bepu 0.5
- 種 1 の 15.45 s: **5.4**（破片 0、GC0 0）: Weapons 3.2・WeaponClash 3.1・ContactClash 3.0・SweepRun 2.2・RunCut 2.1・KernelBlow 1.8・Control 0.9・BlowPatch 0.9・Snap 0.6・SnapFind 0.5・Bepu 0.5・CacheBeam 0.5・BotRead 0.5・BlowOverlap 0.4・KernelPrepare 0.4・DriveFighter 0.4・ApplyControl 0.3・PostStep 0.3
- 種 1 の 5.10 s: **5.2**（破片 0、GC0 0）: Weapons 2.9・WeaponClash 2.7・ContactClash 2.4・SweepRun 2.0・RunCut 1.9・KernelBlow 1.4・Control 1.1・BlowPatch 0.7・BotRead 0.7・Bepu 0.5・KernelPrepare 0.5・Disconnect 0.5・RenderBridges 0.4・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・CacheBeam 0.3・ApplyControl 0.3
- 種 1 の 11.43 s: **5.1**（破片 0、GC0 1）: Weapons 2.5・Control 1.8・SweepRun 1.4・RunCut 1.4・ContactOther 1.3・KernelBlow 0.8・BotRead 0.8・Cut 0.6・Bepu 0.6・Perception 0.5・KernelPrepare 0.5・DriveFighter 0.4・ApplyControl 0.4・RenderParts 0.4・RenderBridges 0.4・WeaponClash 0.3
- 種 1 の 1.88 s: **5.0**（破片 0、GC0 0）: Weapons 2.6・WeaponClash 2.1・ContactClash 2.1・SweepRun 2.0・RunCut 2.0・Control 1.3・KernelBlow 1.1・KernelPrepare 0.8・RenderBridges 0.8・BotRead 0.7・BlowPatch 0.7・Bepu 0.7・BloodPaint 0.7・DriveFighter 0.4・ApplyControl 0.4
- 種 1 の 5.12 s: **4.8**（破片 0、GC0 0）: Weapons 2.5・WeaponClash 1.7・ContactClash 1.5・SweepRun 1.4・RunCut 1.3・Control 1.1・KernelBlow 0.9・BotRead 0.7・Bepu 0.5・RenderBridges 0.4・KernelPrepare 0.4・DriveFighter 0.4・BlowPatch 0.4・ApplyControl 0.3・Snap 0.3・SnapFind 0.3・Disconnect 0.3・ContactOther 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **251.0**（ボクセル 23.4）
- 種 1 の 20.02 s（1201 フレーム目）: **21.3**（ボクセル 20.5）
- 種 1 の 0.02 s（1 フレーム目）: **9.5**（ボクセル 2.7）
- 種 1 の 23.52 s（1411 フレーム目）: **3.2**（ボクセル 2.9）
- 種 1 の 20.75 s（1245 フレーム目）: **2.6**（ボクセル 2.2）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **21.3**、p99 1.7

**予算超え**: fist @demolition 種 1: 最大 14.47 > 11.70 ms


他のプロセスの CPU: 2 秒に最大 1.20 秒（いちばん使った物 svchost.exe:0.22、4 標本、上限 2.0）。

## perf fist（2026-12-28 20:03、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 3.5 s。物理 179・判断 140。
チェックサム（計測あり）: 7e165092c9cd4f78 / 計測なし: 7e165092c9cd4f78（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 1.13 | 1.04 | 1.89 | 2.59 | 4.27 | 0.0% | 25 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 1.09 | 0.99 | 1.82 | 2.51 | 9.71 | 0.0% | |
| 描画の詰め（CPU） | 0.73 | 0.53 | 1.28 | 1.56 | 124.12 | | |
| 　うちボクセル（FillVoxels） | 0.32 | 0.24 | 0.75 | 1.03 | 24.12 | | |
| 試合中の GC の止まり（14 フレーム） | 0.48 | | | | 1.58 | | |
| 飛んでいる破片の数（描画の粒） | 3 | 0 | 24 | 24 | 24 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.466 | 41.3% | 0.94 | 0.87 | 3.07 |
| 　Perception | 0.063 | 5.6% | 0.11 | 0.10 | 0.56 |
| 　BotRead | 0.089 | 7.9% | 0.21 | 0.21 | 0.43 |
| 　BotPerceive | 0.017 | 1.5% | 0.06 | 0.06 | 0.31 |
| 　BotRead2 | 0.003 | 0.3% | 0.01 | 0.01 | 0.03 |
| 　BotChoose | 0.002 | 0.2% | 0.00 | 0.00 | 0.04 |
| 　BotExecute | 0.019 | 1.7% | 0.04 | 0.04 | 0.08 |
| 　DriveFighter | 0.290 | 25.7% | 0.61 | 0.54 | 2.36 |
| 　ApplyControl | 0.279 | 24.7% | 0.59 | 0.53 | 2.34 |
| 　FighterStamina | 0.042 | 3.7% | 0.09 | 0.09 | 0.22 |
| 　FighterStanding | 0.140 | 12.4% | 0.23 | 0.22 | 0.35 |
| 　FighterDown | 0.040 | 3.5% | 0.01 | 0.00 | 0.18 |
| 　ControlTail | 0.008 | 0.7% | 0.01 | 0.01 | 0.02 |
| PreBepu | 0.019 | 1.7% | 0.02 | 0.02 | 0.05 |
| 　Remember | 0.010 | 0.9% | 0.01 | 0.01 | 0.04 |
| Bepu | 0.399 | 35.4% | 0.54 | 0.53 | 0.78 |
| CanvasImpacts | 0.010 | 0.9% | 0.06 | 0.04 | 0.89 |
| FistHits | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| Weapons | 0.114 | 10.1% | 1.11 | 1.14 | 1.96 |
| 　MayTouch | 0.004 | 0.4% | 0.01 | 0.01 | 0.03 |
| 　SweepSetup | 0.010 | 0.9% | 0.14 | 0.15 | 0.89 |
| 　SetupRelative | 0.003 | 0.2% | 0.01 | 0.02 | 0.03 |
| 　SetupFar | 0.002 | 0.2% | 0.02 | 0.02 | 0.04 |
| 　SweepRun | 0.035 | 3.1% | 0.58 | 0.61 | 1.05 |
| 　RunCut | 0.035 | 3.1% | 0.57 | 0.60 | 1.04 |
| 　RunMass | 0.000 | 0.0% | 0.00 | 0.00 | 0.10 |
| 　Snap | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　Bend | 0.001 | 0.1% | 0.02 | 0.02 | 0.17 |
| 　Cut | 0.005 | 0.4% | 0.10 | 0.09 | 0.57 |
| 　WeaponClash | 0.027 | 2.4% | 0.21 | 0.20 | 0.50 |
| 　ClashAfter | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　ClashPush | 0.020 | 1.7% | 0.12 | 0.12 | 0.32 |
| 　ContactOther | 0.042 | 3.7% | 0.67 | 0.71 | 1.22 |
| 　ContactClash | 0.006 | 0.6% | 0.08 | 0.08 | 0.37 |
| Disconnect | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| Kicks | 0.001 | 0.1% | 0.00 | 0.00 | 0.44 |
| LimbContacts | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| FighterSplit | 0.018 | 1.6% | 0.12 | 0.10 | 0.76 |
| After | 0.005 | 0.4% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.088 | 7.8% | 0.09 | 0.09 | 0.58 |
| 　PostDebris | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　PostWounds | 0.085 | 7.5% | 0.09 | 0.08 | 0.58 |
| 　BloodGlow | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BloodRead | 0.017 | 1.5% | 0.02 | 0.02 | 0.57 |
| 　BloodAir | 0.004 | 0.4% | 0.00 | 0.00 | 0.05 |
| 　BloodBody | 0.001 | 0.1% | 0.00 | 0.00 | 0.02 |
| 　BloodFlow | 0.062 | 5.5% | 0.06 | 0.06 | 0.41 |
| 　PostSwings | 0.001 | 0.1% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.034 | 3.0% | 0.29 | 0.23 | 2.59 |
| 　RenderBridges | 0.278 | 24.7% | 1.72 | 1.40 | 19.75 |
| 　KernelPrepare | 0.015 | 1.4% | 0.20 | 0.21 | 0.35 |
| 　KernelBlow | 0.019 | 1.7% | 0.37 | 0.39 | 0.72 |
| 　KernelPrepareMiss | 0.007 | 0.6% | 0.06 | 0.05 | 0.16 |
| 　CacheDistance | 0.002 | 0.2% | 0.09 | 0.07 | 0.82 |
| 　CacheBeam | 0.000 | 0.0% | 0.01 | 0.01 | 0.15 |
| 　BlowGive | 0.000 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　BlowPatch | 0.002 | 0.2% | 0.04 | 0.04 | 0.09 |
| 　BlowStep | 0.000 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　BlowFinish | 0.003 | 0.3% | 0.05 | 0.06 | 0.14 |
| 　BloodPaint | 0.246 | 21.8% | 0.29 | 0.27 | 4.36 |
| （枠の外） | 0.007 | 0.6% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 相手の体（最初の掃き） | 3.0 / 16.8 | 2.3 / 21.0 | 87% | 0.042 / 0.71 | 90% |
| 掃き直し（2 回目以降） | 0.0 / 0.0 | 0.0 / 0.0 | 0% | 0.000 / 0.00 | 0% |
| 武器どうし | 1.1 / 5.6 | 0.5 / 3.2 | 13% | 0.006 / 0.08 | 10% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 4.3 | Control 3.1 | gen0 |  |
| 1 | 1049 | 17.48 | 4.0 | Weapons 2.0 |  | 拳 1 |
| 1 | 97 | 1.62 | 3.0 | Weapons 1.3 |  |  |
| 1 | 1053 | 17.55 | 2.9 | Weapons 1.4 |  |  |
| 1 | 98 | 1.63 | 2.9 | Weapons 1.3 |  |  |
| 1 | 1261 | 21.02 | 2.9 | CanvasImpacts 0.9 |  |  |
| 1 | 137 | 2.28 | 2.8 | Weapons 1.4 |  | 拳 1 |
| 1 | 1056 | 17.60 | 2.8 | Weapons 1.3 |  |  |
| 1 | 1055 | 17.58 | 2.8 | Weapons 1.3 |  |  |
| 1 | 324 | 5.40 | 2.7 | Weapons 1.5 |  |  |
| 1 | 15 | 0.25 | 2.7 | Control 2.1 | gen0 |  |
| 1 | 1052 | 17.53 | 2.7 | Weapons 1.3 |  |  |
| 1 | 301 | 5.02 | 2.7 | Weapons 1.0 |  |  |
| 1 | 1054 | 17.57 | 2.7 | Weapons 1.3 |  |  |
| 1 | 270 | 4.50 | 2.7 | Weapons 1.5 |  |  |
| 1 | 979 | 16.32 | 2.6 | Weapons 1.2 |  |  |
| 1 | 1050 | 17.50 | 2.6 | Weapons 1.1 |  |  |
| 1 | 187 | 3.12 | 2.6 | Weapons 1.2 |  | 拳 1 ・ 削り 1 |
| 1 | 315 | 5.25 | 2.6 | Weapons 1.2 |  |  |
| 1 | 192 | 3.20 | 2.6 | Weapons 1.4 | gen0 |  |
| 1 | 1058 | 17.63 | 2.6 | Weapons 1.3 |  |  |
| 1 | 321 | 5.35 | 2.5 | Weapons 1.2 |  |  |
| 1 | 325 | 5.42 | 2.5 | Weapons 1.1 |  |  |
| 1 | 980 | 16.33 | 2.5 | Weapons 1.1 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 6.30 | 9.7 | 0.0（0） | 0.9 |  |
| 1 | 6.50 | 7.8 | 0.0（0） | 0.9 |  |
| 1 | 3.58 | 5.5 | 0.0（0） | 2.0 | 拳 1 |
| 1 | 2.12 | 4.2 | 0.0（0） | 1.2 |  |
| 1 | 0.00 | 4.1 | 0.1（1） | 4.3 |  |
| 1 | 6.48 | 3.6 | 0.0（0） | 1.0 |  |
| 1 | 6.52 | 3.4 | 0.0（0） | 1.0 |  |
| 1 | 5.12 | 2.9 | 0.0（0） | 1.6 |  |
| 1 | 2.28 | 2.8 | 0.0（0） | 2.8 | 拳 1 |
| 1 | 4.50 | 2.8 | 0.0（0） | 2.7 |  |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 3 / 24、Candidates 377 / 5784、ScanSamples 12 / 113、ChunksTested 5 / 89、BridgeCells 0 / 0、FilledRebuildCells 0 / 0、BeamRebuildCells 13 / 205、DistanceRebuildCells 88 / 3999、ChunksCleared 1 / 13、NearSweepsSelf 0 / 0、NearSweepsOther 2 / 21、NearSweepsRepass 0 / 0、NearSweepsClash 0 / 3、CallsSelf 0 / 0、CallsOther 3 / 16、CallsRepass 0 / 0、CallsClash 1 / 5、SweepSamples 2 / 25、RunSamples 0 / 5

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **4.3**（破片 0、GC0 3）: RenderBridges 19.7・Control 3.1・RenderParts 2.6・DriveFighter 2.4・ApplyControl 2.3・FighterSplit 0.8・BotRead 0.4・Bepu 0.3・Perception 0.3
- 種 1 の 17.48 s: **4.0**（破片 0、GC0 0）: Weapons 2.0・Control 0.9・RenderBridges 0.9・SweepRun 0.8・RunCut 0.8・Bepu 0.8・ContactOther 0.6・Cut 0.6・DriveFighter 0.5・BloodPaint 0.5・ApplyControl 0.5・WeaponClash 0.4・KernelBlow 0.4・RenderParts 0.4・KernelPrepare 0.4・FighterStanding 0.3・BotRead 0.3
- 種 1 の 1.62 s: **3.0**（破片 0、GC0 0）: Weapons 1.3・RenderBridges 1.1・ContactOther 0.9・SweepSetup 0.9・Control 0.9・CacheDistance 0.8・Bepu 0.5・BloodPaint 0.5・DriveFighter 0.5・ApplyControl 0.5・FighterStanding 0.3
- 種 1 の 17.55 s: **2.9**（破片 0、GC0 0）: Weapons 1.4・SweepRun 0.9・RunCut 0.9・ContactOther 0.8・Control 0.6・Bepu 0.6・KernelBlow 0.5・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4・WeaponClash 0.3・KernelPrepare 0.3
- 種 1 の 1.63 s: **2.9**（破片 0、GC0 0）: Weapons 1.3・RenderBridges 0.9・Control 0.9・ContactOther 0.7・Bepu 0.6・SweepRun 0.5・RunCut 0.5・DriveFighter 0.5・ApplyControl 0.5・WeaponClash 0.3・ClashPush 0.3・BloodPaint 0.3
- 種 1 の 21.02 s: **2.9**（破片 0、GC0 0）: CanvasImpacts 0.9・RenderBridges 0.8・Control 0.8・Bepu 0.6・DriveFighter 0.5・ApplyControl 0.4・Perception 0.3
- 種 1 の 2.28 s: **2.8**（破片 0、GC0 0）: Weapons 1.4・RenderBridges 0.8・ContactOther 0.8・SweepRun 0.7・RunCut 0.7・RenderParts 0.7・Control 0.6・BloodPaint 0.6・Bepu 0.6・KernelBlow 0.4・DriveFighter 0.3
- 種 1 の 17.60 s: **2.8**（破片 0、GC0 0）: Weapons 1.3・ContactOther 0.9・SweepRun 0.8・RunCut 0.8・Control 0.7・Bepu 0.6・KernelBlow 0.5・DriveFighter 0.5・ApplyControl 0.5・RenderBridges 0.4・KernelPrepare 0.3
- 種 1 の 17.58 s: **2.8**（破片 0、GC0 0）: Weapons 1.3・ContactOther 0.9・SweepRun 0.9・RunCut 0.9・Control 0.6・Bepu 0.6・KernelBlow 0.5・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3
- 種 1 の 5.40 s: **2.7**（破片 0、GC0 0）: Weapons 1.5・ContactOther 1.2・SweepRun 1.1・RunCut 1.0・KernelBlow 0.7・Control 0.6・Bepu 0.4・RenderBridges 0.4・DriveFighter 0.4・ApplyControl 0.4・KernelPrepare 0.3

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **124.1**（ボクセル 24.1）
- 種 1 の 7.17 s（430 フレーム目）: **52.8**（ボクセル 0.2）
- 種 1 の 0.02 s（1 フレーム目）: **9.7**（ボクセル 2.5）
- 種 1 の 3.12 s（187 フレーム目）: **2.6**（ボクセル 2.0）
- 種 1 の 2.03 s（122 フレーム目）: **2.5**（ボクセル 2.0）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **52.8**、p99 1.6

**予算超え**: fist @station 種 1: 最大 9.71 > 6.80 ms


他のプロセスの CPU: 2 秒に最大 1.14 秒（いちばん使った物 System:0.17、4 標本、上限 2.0）。

## perf katana（2026-12-28 20:11、MIYAZAKI-RAYTRE）

種 1 × 最大 30 秒、1800 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 12.8 s。物理 179・判断 140。
チェックサム（計測あり）: 307951fb29abb671 / 計測なし: 307951fb29abb671（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 5.43 | 5.16 | 7.58 | 9.15 | 13.45 | 0.0% | 67 / 0 |
| **物理（枠の計測なし、切り替えを除く。予算はこれで見る）** | 5.23 | 5.02 | 7.26 | 8.56 | 13.48 | 0.0% | |
| 描画の詰め（CPU） | 1.40 | 1.19 | 2.20 | 2.51 | 173.49 | | |
| 　うちボクセル（FillVoxels） | 0.78 | 0.69 | 1.21 | 1.92 | 49.76 | | |
| 試合中の GC の止まり（34 フレーム） | 0.58 | | | | 2.99 | | |
| 飛んでいる破片の数（描画の粒） | 201 | 205 | 379 | 462 | 491 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.729 | 31.8% | 2.34 | 2.35 | 6.59 |
| 　Perception | 0.102 | 1.9% | 0.14 | 0.14 | 1.12 |
| 　BotRead | 0.030 | 0.6% | 0.04 | 0.04 | 0.10 |
| 　DriveFighter | 1.388 | 25.6% | 1.80 | 1.84 | 4.11 |
| 　ApplyControl | 1.260 | 23.2% | 1.63 | 1.59 | 3.91 |
| 　FighterStamina | 0.193 | 3.5% | 0.24 | 0.23 | 0.55 |
| 　FighterStanding | 0.848 | 15.6% | 1.02 | 1.01 | 1.58 |
| 　FighterDown | 0.045 | 0.8% | 0.04 | 0.04 | 0.30 |
| 　ControlTail | 0.025 | 0.5% | 0.03 | 0.03 | 0.44 |
| PreBepu | 0.061 | 1.1% | 0.07 | 0.07 | 0.12 |
| 　Remember | 0.039 | 0.7% | 0.05 | 0.04 | 0.09 |
| Bepu | 1.029 | 18.9% | 1.19 | 1.18 | 1.75 |
| CanvasImpacts | 0.036 | 0.7% | 0.04 | 0.04 | 0.12 |
| FistHits | 0.003 | 0.1% | 0.00 | 0.00 | 0.02 |
| Weapons | 2.019 | 37.2% | 5.45 | 5.26 | 7.99 |
| 　MayTouch | 0.100 | 1.8% | 0.11 | 0.11 | 0.15 |
| 　SweepSetup | 0.141 | 2.6% | 0.26 | 0.25 | 1.64 |
| 　SetupRelative | 0.054 | 1.0% | 0.07 | 0.07 | 0.11 |
| 　SetupFar | 0.033 | 0.6% | 0.07 | 0.07 | 0.43 |
| 　SweepRun | 0.811 | 14.9% | 3.24 | 3.09 | 4.61 |
| 　RunCut | 0.790 | 14.5% | 3.08 | 2.95 | 4.44 |
| 　RunSeparate | 0.003 | 0.0% | 0.01 | 0.01 | 0.02 |
| 　RunMass | 0.014 | 0.3% | 0.13 | 0.12 | 0.37 |
| 　Snap | 0.141 | 2.6% | 0.35 | 0.34 | 0.61 |
| 　SnapFind | 0.139 | 2.6% | 0.34 | 0.33 | 0.60 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.02 | 0.14 |
| 　Cut | 0.015 | 0.3% | 0.06 | 0.07 | 0.90 |
| 　Debris | 0.002 | 0.0% | 0.02 | 0.02 | 0.05 |
| 　WeaponClash | 0.706 | 13.0% | 1.95 | 1.91 | 4.18 |
| 　ClashAfter | 0.004 | 0.1% | 0.02 | 0.01 | 0.05 |
| 　ClashPush | 0.169 | 3.1% | 0.20 | 0.20 | 0.42 |
| 　ContactSelf | 0.259 | 4.8% | 0.23 | 0.23 | 0.83 |
| 　ContactOther | 0.305 | 5.6% | 1.87 | 1.72 | 3.89 |
| 　ContactRepass | 0.028 | 0.5% | 0.09 | 0.09 | 0.72 |
| 　ContactClash | 0.515 | 9.5% | 1.71 | 1.68 | 3.67 |
| Disconnect | 0.005 | 0.1% | 0.08 | 0.06 | 1.22 |
| Kicks | 0.003 | 0.1% | 0.17 | 0.13 | 3.02 |
| LimbContacts | 0.002 | 0.0% | 0.00 | 0.00 | 0.38 |
| FighterSplit | 0.092 | 1.7% | 0.27 | 0.23 | 1.09 |
| After | 0.005 | 0.1% | 0.01 | 0.01 | 0.02 |
| PostStep | 0.426 | 7.8% | 0.50 | 0.47 | 2.02 |
| 　PostDebris | 0.074 | 1.4% | 0.08 | 0.08 | 0.23 |
| 　PostWounds | 0.349 | 6.4% | 0.42 | 0.39 | 1.96 |
| 　BloodGlow | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　BloodRead | 0.041 | 0.8% | 0.05 | 0.05 | 0.15 |
| 　BloodAir | 0.060 | 1.1% | 0.04 | 0.04 | 0.25 |
| 　BloodBody | 0.145 | 2.7% | 0.19 | 0.18 | 0.87 |
| 　BloodFlow | 0.102 | 1.9% | 0.13 | 0.12 | 0.91 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderParts | 0.141 | 2.6% | 0.38 | 0.33 | 3.89 |
| 　RenderFragments | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RenderBridges | 0.599 | 11.0% | 3.01 | 2.50 | 38.74 |
| 　KernelPrepare | 0.296 | 5.5% | 0.84 | 0.85 | 1.29 |
| 　KernelBlow | 0.487 | 9.0% | 2.23 | 2.08 | 3.44 |
| 　FinishReplay | 0.005 | 0.1% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.108 | 2.0% | 0.26 | 0.27 | 0.68 |
| 　CacheFilled | 0.001 | 0.0% | 0.03 | 0.02 | 0.25 |
| 　CacheDistance | 0.003 | 0.1% | 0.04 | 0.03 | 0.59 |
| 　CacheBeam | 0.002 | 0.0% | 0.07 | 0.07 | 1.08 |
| 　BlowOverlap | 0.012 | 0.2% | 0.24 | 0.21 | 0.62 |
| 　BlowGive | 0.004 | 0.1% | 0.04 | 0.03 | 0.08 |
| 　BlowPatch | 0.085 | 1.6% | 0.60 | 0.53 | 1.48 |
| 　BlowStep | 0.022 | 0.4% | 0.21 | 0.19 | 0.47 |
| 　BlowFinish | 0.098 | 1.8% | 0.21 | 0.21 | 0.65 |
| 　BloodPaint | 0.330 | 6.1% | 0.28 | 0.27 | 4.15 |
| （枠の外） | 0.021 | 0.4% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 5.9 / 5.0 | 3.7 / 5.1 | 10% | 0.259 / 0.23 | 6% |
| 相手の体（最初の掃き） | 19.6 / 21.8 | 6.3 / 16.2 | 30% | 0.305 / 1.72 | 46% |
| 掃き直し（2 回目以降） | 1.5 / 1.9 | 2.4 / 5.8 | 11% | 0.028 / 0.09 | 2% |
| 武器どうし | 48.6 / 59.7 | 17.5 / 26.5 | 49% | 0.515 / 1.68 | 45% |

重い上位のフレームと、その時の試合（時刻はフレームの始め。出来事が空なら、試合の出来事と結び付かない重さ: 暖機・GC・ラウンドの作り直しの後など）:

| 種 | フレーム | 時刻 [s] | 合計 [ms] | いちばん重い処理 | GC | 出来事 |
|---:|---:|---:|---:|---|---|---|
| 1 | 0 | 0.00 | 13.5 | Control 6.6 | gen0 |  |
| 1 | 761 | 12.68 | 12.9 | Weapons 8.0 |  | 削り 2 ・ セル 20 |
| 1 | 759 | 12.65 | 11.3 | Weapons 7.4 |  | 削り 6 ・ セル 81 ・ 骨折 1 |
| 1 | 758 | 12.63 | 10.6 | Weapons 7.3 |  | 削り 3 ・ セル 48 ・ 自傷 1 |
| 1 | 22 | 0.37 | 10.6 | Weapons 5.7 |  | 自傷 2 |
| 1 | 1145 | 19.08 | 10.1 | Weapons 6.0 |  | 削り 4 ・ セル 47 ・ 自傷 1 |
| 1 | 757 | 12.62 | 10.1 | Weapons 6.6 |  | 削り 6 ・ セル 38 |
| 1 | 755 | 12.58 | 9.7 | Weapons 6.2 |  | 削り 2 ・ セル 22 |
| 1 | 23 | 0.38 | 9.7 | Weapons 5.1 |  |  |
| 1 | 1551 | 25.85 | 9.5 | Control 2.9 |  | 自傷 2 |
| 1 | 20 | 0.33 | 9.5 | Weapons 3.3 | gen0 |  |
| 1 | 1013 | 16.88 | 9.4 | Weapons 5.4 |  | 削り 2 ・ セル 69 ・ 自傷 2 |
| 1 | 760 | 12.67 | 9.4 | Weapons 5.7 |  | 削り 3 ・ セル 50 |
| 1 | 754 | 12.57 | 9.4 | Weapons 6.0 |  | 削り 3 ・ セル 31 ・ 自傷 1 |
| 1 | 558 | 9.30 | 9.4 | Weapons 5.6 |  | 削り 3 ・ セル 9 ・ 自傷 2 |
| 1 | 1487 | 24.78 | 9.3 | Control 3.0 |  | 自傷 2 |
| 1 | 1009 | 16.82 | 9.2 | Weapons 5.1 |  | 削り 1 ・ セル 7 ・ 自傷 1 |
| 1 | 756 | 12.60 | 9.1 | Weapons 6.0 |  | 削り 2 ・ セル 6 |
| 1 | 749 | 12.48 | 9.0 | Weapons 5.7 |  | 武器 2 ・ 削り 1 ・ セル 32 |
| 1 | 763 | 12.72 | 9.0 | Weapons 5.7 |  |  |
| 1 | 90 | 1.50 | 8.9 | Weapons 4.1 |  | 自傷 2 |
| 1 | 1161 | 19.35 | 8.9 | Weapons 3.9 | gen0 | 削り 2 ・ セル 6 ・ 自傷 1 |
| 1 | 98 | 1.63 | 8.8 | Weapons 5.5 |  | 削り 2 ・ セル 5 ・ 自傷 1 |
| 1 | 24 | 0.40 | 8.8 | Control 4.0 |  |  |

計測なし（暖機の後の 1 周目）の重い上位 10 と、同じフレームの 2 周目（計測あり。1 周目より速いぶんは、まだ温まっていないコードの重さ）:

| 種 | 時刻 [s] | 1 周目 [ms] | うち JIT [ms]（メソッド） | 2 周目 [ms] | 出来事 |
|---:|---:|---:|---:|---:|---|
| 1 | 0.00 | 13.5 | 0.1（1） | 13.5 |  |
| 1 | 12.65 | 10.8 | 0.0（0） | 11.3 | 削り 6 ・ セル 81 ・ 骨折 1 |
| 1 | 12.63 | 10.3 | 0.0（0） | 10.6 | 削り 3 ・ セル 48 ・ 自傷 1 |
| 1 | 19.08 | 10.2 | 0.0（0） | 10.1 | 削り 4 ・ セル 47 ・ 自傷 1 |
| 1 | 12.62 | 9.8 | 0.0（0） | 10.1 | 削り 6 ・ セル 38 |
| 1 | 0.10 | 9.5 | 0.0（0） | 8.4 |  |
| 1 | 12.58 | 9.5 | 0.0（0） | 9.7 | 削り 2 ・ セル 22 |
| 1 | 12.48 | 9.4 | 0.0（0） | 9.0 | 武器 2 ・ 削り 1 ・ セル 32 |
| 1 | 16.88 | 9.3 | 0.0（0） | 9.4 | 削り 2 ・ セル 69 ・ 自傷 2 |
| 1 | 0.72 | 9.2 | 0.0（0） | 5.6 | 自傷 2 |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 30 / 54、Candidates 6511 / 19073、ScanSamples 296 / 754、ChunksTested 270 / 718、BridgeCells 0 / 0、FilledRebuildCells 259 / 11660、BeamRebuildCells 67 / 895、DistanceRebuildCells 177 / 2193、ChunksCleared 74 / 432、NearSweepsSelf 4 / 5、NearSweepsOther 6 / 16、NearSweepsRepass 2 / 6、NearSweepsClash 17 / 26、CallsSelf 6 / 5、CallsOther 20 / 22、CallsRepass 2 / 2、CallsClash 49 / 59、SweepSamples 61 / 261、RunSamples 10 / 60

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 0.00 s: **13.5**（破片 0、GC0 5）: RenderBridges 38.7・Control 6.6・DriveFighter 4.1・ApplyControl 3.9・RenderParts 3.9・Weapons 3.5・WeaponClash 2.8・ContactClash 2.3・SweepRun 1.4・RunCut 1.3・Disconnect 1.2・FighterStanding 1.2・FighterSplit 1.1・CacheBeam 1.1・SweepSetup 1.1・Bepu 0.8・KernelPrepare 0.8・CacheDistance 0.6・FighterStamina 0.5・KernelBlow 0.5・SetupFar 0.4・KernelPrepareMiss 0.4・ClashPush 0.4
- 種 1 の 12.68 s: **12.9**（破片 1、GC0 0）: Weapons 8.0・SweepRun 4.6・RunCut 4.4・ContactOther 3.4・KernelBlow 3.1・Control 2.4・WeaponClash 2.1・DriveFighter 2.0・ContactClash 1.9・ApplyControl 1.8・Bepu 1.4・KernelPrepare 1.3・FighterStanding 1.2・RenderBridges 0.8・BlowPatch 0.7・PostStep 0.6・BlowFinish 0.5・Snap 0.5・SnapFind 0.5・PostWounds 0.4・FighterSplit 0.4・KernelPrepareMiss 0.3
- 種 1 の 12.65 s: **11.3**（破片 1、GC0 0）: Weapons 7.4・SweepRun 4.5・RunCut 4.1・KernelBlow 3.0・ContactOther 3.0・WeaponClash 2.4・ContactClash 2.2・Control 1.8・DriveFighter 1.4・ApplyControl 1.3・Bepu 1.1・RenderBridges 1.1・KernelPrepare 1.0・FighterStanding 0.9・BlowPatch 0.9・PostStep 0.6・BlowOverlap 0.5・BlowStep 0.5・Snap 0.5・SnapFind 0.4・SweepSetup 0.4・KernelPrepareMiss 0.4・PostWounds 0.4・RunMass 0.4・FighterSplit 0.3
- 種 1 の 12.63 s: **10.6**（破片 0、GC0 0）: Weapons 7.3・SweepRun 4.6・RunCut 4.4・KernelBlow 3.4・ContactOther 2.7・WeaponClash 2.4・ContactClash 2.2・Control 1.7・DriveFighter 1.3・ApplyControl 1.2・Bepu 1.0・KernelPrepare 1.0・BlowPatch 0.9・FighterStanding 0.9・RenderBridges 0.7・Snap 0.6・SnapFind 0.6・BlowOverlap 0.5・BlowStep 0.4
- 種 1 の 0.37 s: **10.6**（破片 0、GC0 0）: Weapons 5.7・WeaponClash 4.2・SweepRun 3.7・ContactClash 3.7・RunCut 3.6・Control 2.9・KernelBlow 2.5・DriveFighter 2.3・ApplyControl 2.1・RenderBridges 1.8・Bepu 1.5・FighterStanding 1.5・KernelPrepare 1.1・BlowFinish 0.6・ContactSelf 0.6・ClashPush 0.4・Snap 0.4・SnapFind 0.4・BlowPatch 0.3・BloodPaint 0.3・FighterStamina 0.3
- 種 1 の 19.08 s: **10.1**（破片 1、GC0 0）: Weapons 6.0・ContactOther 3.9・SweepRun 3.8・RunCut 3.5・KernelBlow 3.0・Control 1.6・BlowPatch 1.5・DriveFighter 1.3・ApplyControl 1.2・Bepu 1.1・PostStep 1.1・PostWounds 0.9・RenderBridges 0.9・FighterStanding 0.8・BlowOverlap 0.6・KernelPrepare 0.5・BloodPaint 0.5・BloodBody 0.5・WeaponClash 0.4・BlowStep 0.3・RunMass 0.3
- 種 1 の 12.62 s: **10.1**（破片 0、GC0 0）: Weapons 6.6・SweepRun 4.3・RunCut 4.0・KernelBlow 3.2・ContactOther 2.7・WeaponClash 2.4・ContactClash 2.2・Control 1.7・BlowPatch 1.4・DriveFighter 1.3・ApplyControl 1.2・RenderBridges 1.1・Bepu 1.0・FighterStanding 0.9・KernelPrepare 0.9・BlowOverlap 0.4・Snap 0.4・SnapFind 0.4・PostStep 0.4・FighterSplit 0.4・BlowStep 0.3
- 種 1 の 12.58 s: **9.7**（破片 0、GC0 0）: Weapons 6.2・SweepRun 3.9・RunCut 3.8・KernelBlow 2.6・ContactOther 2.5・Control 1.7・WeaponClash 1.6・ContactClash 1.4・DriveFighter 1.4・ApplyControl 1.2・KernelPrepare 1.2・Bepu 1.0・FighterStanding 0.9・RenderBridges 0.9・BlowPatch 0.7・ContactRepass 0.5・KernelPrepareMiss 0.5・Snap 0.4・SnapFind 0.4・PostStep 0.4・BlowOverlap 0.3
- 種 1 の 0.38 s: **9.7**（破片 0、GC0 0）: Weapons 5.1・WeaponClash 4.0・ContactClash 3.5・SweepRun 3.3・RunCut 3.3・Control 2.7・KernelBlow 2.3・DriveFighter 2.2・ApplyControl 2.0・RenderBridges 1.5・FighterStanding 1.4・Bepu 1.4・KernelPrepare 1.0・BlowFinish 0.6・ClashPush 0.4・BlowPatch 0.3
- 種 1 の 25.85 s: **9.5**（破片 1、GC0 0）: Control 2.9・Weapons 2.6・DriveFighter 2.4・ApplyControl 2.2・PostStep 2.0・PostWounds 2.0・Bepu 1.5・BloodPaint 1.4・FighterStanding 1.2・SweepRun 0.9・RunCut 0.9・BloodBody 0.9・ContactOther 0.8・RenderBridges 0.8・BloodFlow 0.8・KernelPrepare 0.4・RenderParts 0.4・KernelBlow 0.4・FighterStamina 0.4

描画の詰めの重いフレームの上位 5（ms）:

- 種 1 の 0.00 s（0 フレーム目）: **173.5**（ボクセル 49.8）
- 種 1 の 0.02 s（1 フレーム目）: **7.5**（ボクセル 4.2）
- 種 1 の 0.05 s（3 フレーム目）: **6.4**（ボクセル 2.0）
- 種 1 の 25.85 s（1551 フレーム目）: **3.1**（ボクセル 1.3）
- 種 1 の 24.77 s（1486 フレーム目）: **3.0**（ボクセル 2.1）
- 最初のフレーム（作る・JIT）を除く描画の詰めの最大: **7.5**、p99 2.5

予算の内: katana @restaurant 種 1


他のプロセスの CPU: 2 秒に最大 1.77 秒（いちばん使った物 MsMpEng.exe:0.30、6 標本、上限 2.0）。

