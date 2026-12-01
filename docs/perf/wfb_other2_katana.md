## perf katana（2026-12-01 17:36、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 7.2 s。物理 112・判断 78。
チェックサム（計測あり）: 8b669310faac33df 515e49637f084193 / 計測なし: 8b669310faac33df 515e49637f084193（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 2.93 | 2.25 | 7.00 | 10.14 | 13.46 | 0.0% | 157 / 1 |
| 飛んでいる破片の数（描画の粒） | 154 | 152 | 378 | 388 | 406 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 0.430 | 14.7% | 0.51 | 0.51 | 2.63 |
| 　Perception | 0.093 | 3.2% | 0.12 | 0.12 | 0.93 |
| 　BotRead | 0.020 | 0.7% | 0.03 | 0.03 | 0.23 |
| 　DriveFighter | 0.305 | 10.4% | 0.34 | 0.34 | 2.54 |
| 　ApplyControl | 0.291 | 9.9% | 0.32 | 0.32 | 0.84 |
| 　FighterStamina | 0.044 | 1.5% | 0.05 | 0.05 | 0.53 |
| 　FighterStanding | 0.219 | 7.5% | 0.23 | 0.23 | 0.51 |
| 　ControlTail | 0.010 | 0.4% | 0.01 | 0.01 | 0.20 |
| PreBepu | 0.023 | 0.8% | 0.03 | 0.03 | 0.22 |
| 　Remember | 0.012 | 0.4% | 0.01 | 0.01 | 0.11 |
| Bepu | 0.479 | 16.3% | 0.65 | 0.65 | 1.44 |
| CanvasImpacts | 0.007 | 0.3% | 0.01 | 0.01 | 0.04 |
| FistHits | 0.002 | 0.1% | 0.00 | 0.00 | 0.24 |
| Weapons | 1.934 | 66.0% | 9.99 | 9.99 | 11.95 |
| 　MayTouch | 0.028 | 1.0% | 0.04 | 0.04 | 0.12 |
| 　SweepSetup | 0.109 | 3.7% | 0.55 | 0.55 | 1.67 |
| 　SetupRelative | 0.032 | 1.1% | 0.07 | 0.07 | 0.11 |
| 　SetupFar | 0.017 | 0.6% | 0.06 | 0.06 | 0.10 |
| 　SweepRun | 1.590 | 54.2% | 8.72 | 8.72 | 10.55 |
| 　RunCut | 1.565 | 53.4% | 8.47 | 8.47 | 10.19 |
| 　RunMass | 0.019 | 0.7% | 0.23 | 0.23 | 0.55 |
| 　Snap | 0.084 | 2.9% | 0.43 | 0.43 | 1.99 |
| 　SnapStiffness | 0.011 | 0.4% | 0.16 | 0.16 | 1.73 |
| 　SnapFind | 0.072 | 2.4% | 0.27 | 0.27 | 0.50 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 0.86 |
| 　Bend | 0.003 | 0.1% | 0.02 | 0.02 | 0.40 |
| 　Cut | 0.012 | 0.4% | 0.07 | 0.07 | 0.39 |
| 　Debris | 0.002 | 0.1% | 0.02 | 0.02 | 0.06 |
| 　WeaponClash | 0.405 | 13.8% | 2.82 | 2.82 | 5.62 |
| 　ClashAfter | 0.002 | 0.1% | 0.01 | 0.01 | 0.81 |
| 　ClashPush | 0.023 | 0.8% | 0.00 | 0.00 | 0.41 |
| 　ContactSelf | 0.679 | 23.2% | 0.35 | 0.35 | 3.26 |
| 　ContactOther | 0.621 | 21.2% | 5.27 | 5.27 | 7.23 |
| 　ContactRepass | 0.140 | 4.8% | 1.37 | 1.37 | 3.24 |
| 　ContactClash | 0.371 | 12.7% | 2.79 | 2.79 | 5.56 |
| Disconnect | 0.004 | 0.1% | 0.06 | 0.06 | 0.30 |
| Kicks | 0.001 | 0.0% | 0.00 | 0.00 | 0.23 |
| Elbows | 0.001 | 0.0% | 0.00 | 0.00 | 0.25 |
| FighterSplit | 0.027 | 0.9% | 0.21 | 0.21 | 2.72 |
| After | 0.006 | 0.2% | 0.01 | 0.01 | 0.03 |
| PostStep | 0.015 | 0.5% | 0.01 | 0.01 | 0.05 |
| 　PostDebris | 0.013 | 0.4% | 0.01 | 0.01 | 0.04 |
| 　PostWounds | 0.000 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostSwings | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　KernelPrepare | 0.750 | 25.6% | 4.39 | 4.39 | 6.03 |
| 　KernelPose | 0.003 | 0.1% | 0.02 | 0.02 | 0.03 |
| 　KernelBlow | 0.808 | 27.5% | 4.05 | 4.05 | 5.75 |
| 　FinishReplay | 0.001 | 0.0% | 0.01 | 0.01 | 0.03 |
| 　KernelPrepareMiss | 0.545 | 18.6% | 3.60 | 3.60 | 5.57 |
| 　KernelBlowMiss | 0.100 | 3.4% | 0.62 | 0.62 | 1.41 |
| 　CacheFilled | 0.011 | 0.4% | 0.25 | 0.25 | 1.16 |
| 　CacheDistance | 0.003 | 0.1% | 0.01 | 0.01 | 0.87 |
| 　CacheBeam | 0.004 | 0.1% | 0.14 | 0.14 | 1.70 |
| 　BlowOverlap | 0.017 | 0.6% | 0.27 | 0.27 | 0.59 |
| 　BlowGive | 0.001 | 0.0% | 0.01 | 0.01 | 0.07 |
| 　BlowPatch | 0.096 | 3.3% | 0.80 | 0.80 | 2.11 |
| 　BlowStep | 0.011 | 0.4% | 0.12 | 0.12 | 0.38 |
| 　BlowFinish | 0.043 | 1.5% | 0.09 | 0.09 | 0.38 |
| （枠の外） | 0.004 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 2.6 / 2.5 | 2.5 / 1.5 | 3% | 0.679 / 0.35 | 4% |
| 相手の体（最初の掃き） | 9.2 / 11.5 | 4.8 / 27.8 | 49% | 0.621 / 5.27 | 54% |
| 掃き直し（2 回目以降） | 1.3 / 3.1 | 1.6 / 15.1 | 27% | 0.140 / 1.37 | 14% |
| 武器どうし | 9.2 / 7.2 | 2.8 / 12.0 | 21% | 0.371 / 2.79 | 29% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 12 / 56、Candidates 12682 / 77400、ScanSamples 123 / 691、ChunksTested 137 / 461、BridgeCells 0 / 0、FilledRebuildCells 3609 / 80874、BeamRebuildCells 212 / 5274、DistanceRebuildCells 182 / 472、ChunksCleared 218 / 897、NearSweepsSelf 2 / 2、NearSweepsOther 5 / 28、NearSweepsRepass 2 / 15、NearSweepsClash 3 / 12、CallsSelf 3 / 3、CallsOther 9 / 12、CallsRepass 1 / 3、CallsClash 9 / 7、SweepSamples 131 / 758、RunSamples 5 / 50

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 1.83 s: **13.5**（破片 0、GC0 0）: Weapons 11.1・SweepRun 9.1・RunCut 8.7・ContactOther 5.1・KernelBlow 4.6・WeaponClash 4.5・ContactClash 4.4・KernelPrepare 4.1・KernelPrepareMiss 3.0・ContactRepass 1.3・Bepu 1.1・SweepSetup 1.1・CacheFilled 0.8・Control 0.7・KernelBlowMiss 0.6・Snap 0.6・BlowPatch 0.5・DriveFighter 0.5・ApplyControl 0.4・FighterStanding 0.3・RunMass 0.3・SnapFind 0.3
- 種 2 の 1.87 s: **13.3**（破片 0、GC0 1）: Weapons 12.0・SweepRun 9.7・RunCut 9.5・ContactOther 6.1・KernelPrepare 5.0・KernelBlow 4.5・KernelPrepareMiss 4.2・ContactRepass 3.2・WeaponClash 2.5・ContactClash 2.4・SweepSetup 1.7・BlowPatch 0.8・Bepu 0.6・KernelBlowMiss 0.5・Control 0.5・Snap 0.3・DriveFighter 0.3・SnapFind 0.3・ApplyControl 0.3
- 種 2 の 1.85 s: **12.8**（破片 0、GC0 0）: Weapons 11.5・SweepRun 10.6・RunCut 10.2・ContactOther 6.7・KernelPrepare 5.7・KernelPrepareMiss 4.8・KernelBlow 4.5・WeaponClash 2.8・ContactClash 2.8・ContactRepass 1.8・BlowPatch 0.9・KernelBlowMiss 0.7・Bepu 0.6・Snap 0.5・Control 0.4・RunMass 0.3・DriveFighter 0.3・SnapFind 0.3・ApplyControl 0.3
- 種 1 の 5.58 s: **12.8**（破片 0、GC0 0）: Weapons 11.1・SweepRun 9.6・RunCut 9.3・KernelBlow 5.8・WeaponClash 5.0・ContactClash 4.9・ContactOther 4.1・KernelPrepare 3.5・KernelPrepareMiss 2.4・BlowPatch 1.9・ContactRepass 1.3・SweepSetup 0.7・ContactSelf 0.6・Control 0.6・Bepu 0.6・BlowOverlap 0.5・KernelBlowMiss 0.5・Snap 0.5・CacheFilled 0.4・RunMass 0.4・SnapFind 0.3・DriveFighter 0.3・ApplyControl 0.3・FighterSplit 0.3
- 種 2 の 1.83 s: **12.6**（破片 0、GC0 0）: Weapons 11.0・SweepRun 10.3・RunCut 10.1・ContactOther 6.7・KernelPrepare 6.0・KernelPrepareMiss 5.6・KernelBlow 4.0・WeaponClash 2.2・ContactClash 2.2・ContactRepass 2.0・KernelBlowMiss 1.0・Bepu 0.7・BlowPatch 0.6・Control 0.5・DriveFighter 0.3・ApplyControl 0.3
- 種 1 の 5.65 s: **12.5**（破片 0、GC0 0）: Weapons 11.2・SweepRun 9.6・RunCut 9.3・ContactOther 5.9・KernelBlow 5.5・KernelPrepare 3.8・WeaponClash 2.9・ContactClash 2.9・KernelPrepareMiss 2.6・BlowPatch 1.7・ContactRepass 1.3・ContactSelf 0.9・SweepSetup 0.7・Snap 0.6・BlowOverlap 0.5・Bepu 0.5・SnapFind 0.5・Control 0.5・KernelBlowMiss 0.5・CacheFilled 0.4
- 種 1 の 5.67 s: **12.1**（破片 0、GC0 0）: Weapons 10.6・SweepRun 8.6・RunCut 8.3・ContactOther 5.5・KernelBlow 5.2・WeaponClash 3.8・ContactClash 3.8・KernelPrepare 3.1・KernelPrepareMiss 1.8・BlowPatch 1.8・SweepSetup 1.2・CacheFilled 0.9・ContactSelf 0.8・Control 0.6・Snap 0.5・Bepu 0.5・SnapFind 0.4・BlowOverlap 0.4・ContactRepass 0.3・RunMass 0.3・DriveFighter 0.3・KernelBlowMiss 0.3・ApplyControl 0.3
- 種 2 の 1.95 s: **12.1**（破片 0、GC0 0）: Weapons 10.4・SweepRun 9.6・RunCut 9.3・ContactOther 7.2・KernelPrepare 5.2・KernelPrepareMiss 4.6・KernelBlow 4.1・WeaponClash 1.9・ContactClash 1.9・ContactRepass 1.0・KernelBlowMiss 0.7・Bepu 0.7・BlowPatch 0.5・Control 0.5・DriveFighter 0.4・ApplyControl 0.4・FighterSplit 0.3
- 種 1 の 5.70 s: **12.0**（破片 0、GC0 0）: Weapons 10.6・SweepRun 9.3・RunCut 9.1・KernelPrepare 5.0・ContactOther 4.7・KernelBlow 4.1・KernelPrepareMiss 4.0・WeaponClash 3.2・ContactClash 3.1・ContactRepass 1.9・ContactSelf 0.7・BlowPatch 0.7・SweepSetup 0.7・KernelBlowMiss 0.6・Control 0.6・Bepu 0.5・CacheFilled 0.4・Snap 0.4・SnapFind 0.4・DriveFighter 0.3・ApplyControl 0.3
- 種 2 の 1.77 s: **11.9**（破片 0、GC0 0）: Weapons 10.8・SweepRun 9.5・RunCut 9.1・ContactOther 5.7・KernelBlow 4.8・KernelPrepare 4.3・KernelPrepareMiss 3.6・WeaponClash 3.4・ContactClash 3.3・KernelBlowMiss 1.4・ContactRepass 1.3・BlowPatch 0.9・Bepu 0.6・Snap 0.5・Control 0.4・CacheBeam 0.4・BlowOverlap 0.4・Cut 0.3・RunMass 0.3

