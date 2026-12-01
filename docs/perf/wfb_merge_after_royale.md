## perf royale（2026-12-01 19:07、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 29.6 s。物理 112・判断 78。
チェックサム（計測あり）: bfa27783e5d5be9e 7c68343fc2df4d8f / 計測なし: bfa27783e5d5be9e 7c68343fc2df4d8f（一致）
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 11.96 | 10.59 | 24.78 | 30.23 | 38.89 | 23.4% | 321 / 4 |
| 飛んでいる破片の数（描画の粒） | 599 | 594 | 1220 | 1410 | 1486 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.576 | 13.2% | 2.10 | 2.10 | 4.60 |
| 　Perception | 0.228 | 1.9% | 0.39 | 0.39 | 1.21 |
| 　BotRead | 0.262 | 2.2% | 0.38 | 0.38 | 1.34 |
| 　BotPerceive | 0.067 | 0.6% | 0.07 | 0.07 | 1.07 |
| 　BotRead2 | 0.027 | 0.2% | 0.05 | 0.05 | 0.08 |
| 　BotChoose | 0.008 | 0.1% | 0.01 | 0.01 | 0.05 |
| 　BotExecute | 0.010 | 0.1% | 0.01 | 0.01 | 0.04 |
| 　DriveFighter | 0.998 | 8.3% | 1.21 | 1.21 | 3.90 |
| 　ApplyControl | 0.943 | 7.9% | 1.11 | 1.11 | 1.84 |
| 　FighterStamina | 0.152 | 1.3% | 0.19 | 0.19 | 0.93 |
| 　FighterStanding | 0.582 | 4.9% | 0.78 | 0.78 | 1.08 |
| 　FighterDown | 0.090 | 0.8% | 0.00 | 0.00 | 0.64 |
| 　ControlTail | 0.039 | 0.3% | 0.03 | 0.03 | 0.49 |
| PreBepu | 0.068 | 0.6% | 0.08 | 0.08 | 0.46 |
| 　Remember | 0.038 | 0.3% | 0.04 | 0.04 | 0.36 |
| Bepu | 1.488 | 12.4% | 1.61 | 1.61 | 2.92 |
| CanvasImpacts | 0.025 | 0.2% | 0.03 | 0.03 | 0.45 |
| FistHits | 0.012 | 0.1% | 0.02 | 0.02 | 0.29 |
| Weapons | 8.421 | 70.4% | 28.40 | 28.40 | 35.23 |
| 　MayTouch | 0.484 | 4.0% | 0.65 | 0.65 | 1.02 |
| 　SweepSetup | 0.291 | 2.4% | 1.12 | 1.12 | 3.38 |
| 　SetupRelative | 0.077 | 0.6% | 0.17 | 0.17 | 0.32 |
| 　SetupFar | 0.057 | 0.5% | 0.15 | 0.15 | 0.24 |
| 　SweepRun | 5.895 | 49.3% | 22.17 | 22.17 | 27.72 |
| 　RunCut | 5.824 | 48.7% | 21.75 | 21.75 | 27.49 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.055 | 0.5% | 0.37 | 0.37 | 1.45 |
| 　Snap | 0.125 | 1.0% | 0.64 | 0.64 | 1.96 |
| 　SnapStiffness | 0.024 | 0.2% | 0.20 | 0.20 | 1.27 |
| 　SnapFind | 0.097 | 0.8% | 0.31 | 0.31 | 0.57 |
| 　SnapSplit | 0.001 | 0.0% | 0.11 | 0.11 | 0.86 |
| 　Bend | 0.017 | 0.1% | 0.08 | 0.08 | 0.70 |
| 　Cut | 0.062 | 0.5% | 0.37 | 0.37 | 2.02 |
| 　Debris | 0.008 | 0.1% | 0.05 | 0.05 | 0.32 |
| 　WeaponClash | 2.251 | 18.8% | 8.55 | 8.55 | 16.57 |
| 　ClashAfter | 0.005 | 0.0% | 0.13 | 0.13 | 0.91 |
| 　ClashPush | 0.658 | 5.5% | 1.66 | 1.66 | 3.66 |
| 　ContactSelf | 1.104 | 9.2% | 0.97 | 0.97 | 17.17 |
| 　ContactOther | 3.571 | 29.9% | 16.01 | 16.01 | 23.54 |
| 　ContactRepass | 0.184 | 1.5% | 0.67 | 0.67 | 2.22 |
| 　ContactClash | 1.440 | 12.0% | 6.54 | 6.54 | 14.98 |
| Disconnect | 0.012 | 0.1% | 0.08 | 0.08 | 0.41 |
| Kicks | 0.136 | 1.1% | 0.00 | 0.00 | 7.76 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.41 |
| FighterSplit | 0.113 | 0.9% | 0.22 | 0.22 | 1.13 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.06 |
| PostStep | 0.084 | 0.7% | 0.13 | 0.13 | 0.29 |
| 　PostDebris | 0.066 | 0.6% | 0.11 | 0.11 | 0.25 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.06 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　PostRound | 0.013 | 0.1% | 0.01 | 0.01 | 0.10 |
| 　KernelPrepare | 3.625 | 30.3% | 13.41 | 13.41 | 17.71 |
| 　KernelPose | 0.011 | 0.1% | 0.04 | 0.04 | 0.15 |
| 　KernelBlow | 2.170 | 18.1% | 8.23 | 8.23 | 18.12 |
| 　FinishReplay | 0.005 | 0.0% | 0.02 | 0.02 | 0.36 |
| 　KernelPrepareMiss | 2.871 | 24.0% | 9.17 | 9.17 | 13.15 |
| 　KernelBlowMiss | 0.439 | 3.7% | 1.87 | 1.87 | 8.03 |
| 　CacheFilled | 0.018 | 0.2% | 0.45 | 0.45 | 2.99 |
| 　CacheDistance | 0.007 | 0.1% | 0.04 | 0.04 | 0.98 |
| 　CacheBeam | 0.011 | 0.1% | 0.18 | 0.18 | 1.21 |
| 　BlowOverlap | 0.196 | 1.6% | 0.62 | 0.62 | 4.44 |
| 　BlowGive | 0.010 | 0.1% | 0.03 | 0.03 | 0.76 |
| 　BlowPatch | 0.545 | 4.6% | 1.86 | 1.86 | 11.05 |
| 　BlowStep | 0.070 | 0.6% | 0.23 | 0.23 | 3.29 |
| 　BlowFinish | 0.082 | 0.7% | 0.36 | 0.36 | 1.00 |
| （枠の外） | 0.006 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.1 / 3.8 | 3.0 / 1.7 | 2% | 1.104 / 0.97 | 4% |
| 相手の体（最初の掃き） | 215.9 / 243.0 | 21.1 / 72.5 | 69% | 3.571 / 16.01 | 66% |
| 掃き直し（2 回目以降） | 6.2 / 14.1 | 2.0 / 6.6 | 6% | 0.184 / 0.67 | 3% |
| 武器どうし | 301.3 / 350.2 | 8.5 / 23.7 | 23% | 1.440 / 6.54 | 27% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 36 / 104、Candidates 50110 / 185242、ScanSamples 397 / 1497、ChunksTested 752 / 2588、BridgeCells 0 / 0、FilledRebuildCells 2400 / 75536、BeamRebuildCells 388 / 15372、DistanceRebuildCells 534 / 9325、ChunksCleared 777 / 2372、NearSweepsSelf 3 / 2、NearSweepsOther 21 / 73、NearSweepsRepass 2 / 7、NearSweepsClash 8 / 24、CallsSelf 4 / 4、CallsOther 216 / 243、CallsRepass 6 / 14、CallsClash 301 / 350、SweepSamples 405 / 1631、RunSamples 22 / 74

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 2 の 6.92 s: **38.9**（破片 0、GC0 0）: Weapons 35.2・SweepRun 26.9・RunCut 26.5・WeaponClash 16.6・ContactOther 15.2・KernelBlow 14.2・ContactClash 13.6・KernelPrepare 12.1・KernelPrepareMiss 11.3・KernelBlowMiss 8.0・ClashPush 2.3・BlowPatch 2.1・Snap 2.0・ContactRepass 1.8・Control 1.6・SweepSetup 1.5・Bepu 1.5・SnapStiffness 1.3・CacheBeam 1.2・DriveFighter 1.0・ApplyControl 1.0・BlowOverlap 0.7・FighterStanding 0.7・MayTouch 0.6・ClashAfter 0.5・SnapSplit 0.4・CacheDistance 0.4・CacheFilled 0.4・RunMass 0.3
- 種 1 の 6.88 s: **36.8**（破片 0、GC0 0）: Weapons 32.8・SweepRun 27.7・RunCut 27.5・KernelPrepare 17.0・ContactOther 16.6・WeaponClash 11.8・KernelPrepareMiss 11.0・ContactClash 10.5・KernelBlow 10.4・BlowPatch 2.4・Control 2.1・KernelBlowMiss 1.7・Bepu 1.4・BlowOverlap 1.2・DriveFighter 1.1・ContactRepass 1.1・ContactSelf 1.1・ApplyControl 1.1・ClashPush 1.0・BlowFinish 0.8・FighterStanding 0.7・SweepSetup 0.7・Snap 0.6・MayTouch 0.6・SnapFind 0.5・BlowStep 0.5・BotRead 0.5・Cut 0.4・Perception 0.3
- 種 1 の 6.87 s: **35.3**（破片 0、GC0 0）: Weapons 31.0・SweepRun 25.7・RunCut 25.4・KernelPrepare 17.7・ContactOther 15.6・KernelPrepareMiss 11.0・WeaponClash 10.6・ContactClash 9.2・KernelBlow 7.6・Control 2.0・KernelBlowMiss 1.6・Bepu 1.5・ContactSelf 1.4・BlowPatch 1.3・DriveFighter 1.2・ApplyControl 1.2・ContactRepass 1.0・ClashPush 0.9・FighterStanding 0.8・MayTouch 0.7・SweepSetup 0.6・BlowFinish 0.6・Snap 0.6・FighterSplit 0.5・SnapFind 0.5・BotRead 0.4・Cut 0.4
- 種 2 の 8.22 s: **35.1**（破片 0、GC0 0）: Weapons 30.0・SweepRun 21.0・RunCut 20.9・ContactOther 19.2・KernelPrepare 13.8・KernelPrepareMiss 9.4・KernelBlow 6.9・WeaponClash 6.3・ContactClash 3.0・ClashPush 2.9・Control 2.5・Bepu 2.1・DriveFighter 1.7・ApplyControl 1.5・KernelBlowMiss 1.5・SweepSetup 1.1・FighterStanding 1.1・MayTouch 1.0・Cut 0.8・BlowPatch 0.7・BlowFinish 0.7・ContactRepass 0.6・Snap 0.4・BotRead 0.4・Perception 0.4・SnapFind 0.3
- 種 2 の 7.73 s: **35.0**（破片 0、GC0 0）: Weapons 30.2・SweepRun 24.5・ContactOther 23.5・RunCut 23.4・KernelPrepare 12.1・KernelBlow 11.3・KernelPrepareMiss 6.7・BlowPatch 3.6・WeaponClash 3.1・Control 2.3・ClashPush 1.8・Bepu 1.7・DriveFighter 1.2・ApplyControl 1.2・ContactRepass 1.2・ContactClash 1.1・RunMass 1.0・FighterStanding 0.8・KernelBlowMiss 0.8・MayTouch 0.7・BlowOverlap 0.7・Perception 0.7・SweepSetup 0.6・Snap 0.5・FighterSplit 0.5・SnapFind 0.4・BlowFinish 0.4・BlowStep 0.4・Cut 0.3
- 種 1 の 6.85 s: **34.1**（破片 0、GC0 0）: Weapons 30.0・SweepRun 24.9・RunCut 24.6・KernelPrepare 16.5・ContactOther 15.7・KernelPrepareMiss 10.2・WeaponClash 9.8・ContactClash 8.6・KernelBlow 8.1・Control 1.9・Bepu 1.5・BlowPatch 1.4・ContactSelf 1.2・DriveFighter 1.1・ApplyControl 1.1・KernelBlowMiss 1.0・ClashPush 1.0・Cut 0.8・FighterStanding 0.7・ContactRepass 0.7・BlowFinish 0.6・MayTouch 0.6・SweepSetup 0.5・Snap 0.5・FighterSplit 0.5・SnapFind 0.4・BotRead 0.4
- 種 2 の 6.93 s: **33.7**（破片 0、GC0 1）: Weapons 29.3・SweepRun 19.9・RunCut 19.7・ContactOther 13.6・WeaponClash 12.2・KernelPrepare 10.4・KernelBlow 9.2・ContactClash 8.6・KernelPrepareMiss 7.2・KernelBlowMiss 3.7・ClashPush 2.8・Control 2.3・Bepu 1.6・SweepSetup 1.3・ContactRepass 1.3・Snap 1.3・BlowPatch 1.3・DriveFighter 1.1・ApplyControl 1.1・BlowOverlap 0.9・CacheBeam 0.8・SnapSplit 0.7・FighterStanding 0.7・ClashAfter 0.7・Perception 0.7・Bend 0.7・MayTouch 0.6・Cut 0.4・CacheFilled 0.4・SnapFind 0.3・BotRead 0.3・SetupRelative 0.3
- 種 2 の 8.20 s: **33.4**（破片 0、GC0 1）: Weapons 28.1・SweepRun 19.4・RunCut 19.3・ContactOther 17.8・KernelPrepare 14.1・KernelPrepareMiss 8.9・WeaponClash 6.5・KernelBlow 5.1・ContactClash 3.4・ClashPush 2.7・Control 2.5・Bepu 2.3・DriveFighter 1.5・ApplyControl 1.4・SweepSetup 1.3・MayTouch 1.0・FighterStanding 1.0・Cut 0.9・KernelBlowMiss 0.9・BlowPatch 0.5・Perception 0.5・Snap 0.5・BlowFinish 0.4・SnapFind 0.3・BotRead 0.3
- 種 2 の 8.18 s: **32.7**（破片 0、GC0 0）: Weapons 28.1・SweepRun 20.6・RunCut 20.3・ContactOther 19.9・KernelPrepare 12.7・KernelBlow 7.6・KernelPrepareMiss 7.4・WeaponClash 4.9・ClashPush 2.3・ContactClash 2.3・Bepu 2.0・Control 2.0・DriveFighter 1.2・ApplyControl 1.1・BlowPatch 0.8・MayTouch 0.8・FighterStanding 0.8・Cut 0.8・SweepSetup 0.8・Snap 0.6・BlowFinish 0.6・KernelBlowMiss 0.5・SnapFind 0.5・BotRead 0.4
- 種 1 の 6.93 s: **32.4**（破片 0、GC0 0）: Weapons 28.8・SweepRun 24.5・RunCut 24.1・ContactOther 15.3・KernelPrepare 14.5・WeaponClash 10.7・ContactClash 9.7・KernelBlow 9.5・KernelPrepareMiss 9.1・BlowPatch 3.1・Control 1.8・Bepu 1.4・BlowOverlap 1.4・SweepSetup 1.2・ContactSelf 1.2・DriveFighter 1.1・KernelBlowMiss 1.1・ApplyControl 1.0・CacheFilled 0.9・ClashPush 0.8・FighterStanding 0.7・Snap 0.6・MayTouch 0.5・BlowFinish 0.5・RunMass 0.4・BotRead 0.3・SnapFind 0.3

