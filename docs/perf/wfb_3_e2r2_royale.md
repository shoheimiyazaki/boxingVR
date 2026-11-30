## perf royale（2026-12-01 01:25、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 40.9 s。物理 110・判断 78。
チェックサム（計測あり）: 7d7c5714f45cb234 3ddf8e7a503b849e
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 16.43 | 15.97 | 30.17 | 36.88 | 69.15 | 47.5% | 658 / 0 |
| 飛んでいる破片の数（描画の粒） | 642 | 635 | 1764 | 1922 | 1980 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.693 | 10.3% | 2.73 | 2.73 | 16.28 |
| 　Perception | 0.275 | 1.7% | 0.39 | 0.39 | 1.64 |
| 　BotRead | 0.274 | 1.7% | 0.97 | 0.97 | 14.88 |
| 　BotPerceive | 0.046 | 0.3% | 0.08 | 0.08 | 1.40 |
| 　BotRead2 | 0.038 | 0.2% | 0.08 | 0.08 | 2.39 |
| 　BotChoose | 0.017 | 0.1% | 0.54 | 0.54 | 12.57 |
| 　BotExecute | 0.016 | 0.1% | 0.07 | 0.07 | 1.09 |
| 　DriveFighter | 1.026 | 6.2% | 1.22 | 1.22 | 6.51 |
| 　ApplyControl | 0.970 | 5.9% | 1.14 | 1.14 | 4.64 |
| 　FighterStamina | 0.159 | 1.0% | 0.21 | 0.21 | 1.26 |
| 　FighterStanding | 0.647 | 3.9% | 0.71 | 0.71 | 4.16 |
| 　FighterDown | 0.040 | 0.2% | 0.05 | 0.05 | 3.45 |
| 　ControlTail | 0.061 | 0.4% | 0.08 | 0.08 | 4.01 |
| PreBepu | 0.058 | 0.4% | 0.07 | 0.07 | 0.52 |
| 　Remember | 0.032 | 0.2% | 0.04 | 0.04 | 0.47 |
| Bepu | 1.537 | 9.4% | 2.73 | 2.73 | 15.11 |
| CanvasImpacts | 0.025 | 0.2% | 0.04 | 0.04 | 0.54 |
| FistHits | 0.013 | 0.1% | 0.03 | 0.03 | 0.63 |
| Weapons | 12.316 | 75.0% | 37.01 | 37.01 | 61.94 |
| 　MayTouch | 0.635 | 3.9% | 0.70 | 0.70 | 1.81 |
| 　SweepSetup | 0.527 | 3.2% | 0.84 | 0.84 | 7.46 |
| 　SetupRelative | 0.136 | 0.8% | 0.18 | 0.18 | 0.43 |
| 　SetupFar | 0.103 | 0.6% | 0.16 | 0.16 | 0.37 |
| 　SweepRun | 9.047 | 55.1% | 30.69 | 30.69 | 51.63 |
| 　RunCut | 8.953 | 54.5% | 30.27 | 30.27 | 51.03 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　RunMass | 0.061 | 0.4% | 0.27 | 0.27 | 1.94 |
| 　Snap | 0.180 | 1.1% | 0.43 | 0.43 | 21.90 |
| 　SnapStiffness | 0.043 | 0.3% | 0.12 | 0.12 | 21.82 |
| 　SnapFind | 0.132 | 0.8% | 0.30 | 0.30 | 1.15 |
| 　SnapSplit | 0.001 | 0.0% | 0.00 | 0.00 | 0.90 |
| 　Bend | 0.028 | 0.2% | 0.09 | 0.09 | 1.84 |
| 　Cut | 0.104 | 0.6% | 2.13 | 2.13 | 25.98 |
| 　Debris | 0.011 | 0.1% | 0.14 | 0.14 | 2.87 |
| 　WeaponClash | 3.194 | 19.4% | 5.47 | 5.47 | 24.30 |
| 　ClashAfter | 0.007 | 0.0% | 0.09 | 0.09 | 2.92 |
| 　ClashPush | 1.162 | 7.1% | 1.52 | 1.52 | 3.26 |
| 　ContactSelf | 1.782 | 10.8% | 13.19 | 13.19 | 40.31 |
| 　ContactOther | 5.575 | 33.9% | 14.09 | 14.09 | 25.39 |
| 　ContactRepass | 0.194 | 1.2% | 0.42 | 0.42 | 2.98 |
| 　ContactClash | 1.860 | 11.3% | 3.67 | 3.67 | 23.84 |
| Disconnect | 0.006 | 0.0% | 0.03 | 0.03 | 0.38 |
| Kicks | 0.561 | 3.4% | 0.91 | 0.91 | 8.75 |
| Elbows | 0.004 | 0.0% | 0.00 | 0.00 | 0.27 |
| FighterSplit | 0.114 | 0.7% | 0.59 | 0.59 | 7.99 |
| After | 0.016 | 0.1% | 0.05 | 0.05 | 0.51 |
| PostStep | 0.079 | 0.5% | 0.13 | 0.13 | 0.45 |
| 　PostDebris | 0.069 | 0.4% | 0.10 | 0.10 | 0.31 |
| 　PostWounds | 0.001 | 0.0% | 0.01 | 0.01 | 0.31 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.03 |
| 　PostRound | 0.006 | 0.0% | 0.01 | 0.01 | 0.34 |
| 　KernelPrepare | 6.001 | 36.5% | 13.08 | 13.08 | 22.64 |
| 　KernelPose | 0.012 | 0.1% | 0.03 | 0.03 | 0.09 |
| 　KernelBlow | 2.913 | 17.7% | 17.11 | 17.11 | 39.62 |
| 　FinishReplay | 0.012 | 0.1% | 0.11 | 0.11 | 6.04 |
| 　KernelPrepareMiss | 4.994 | 30.4% | 10.47 | 10.47 | 19.96 |
| 　KernelBlowMiss | 0.499 | 3.0% | 1.30 | 1.30 | 5.77 |
| （枠の外） | 0.009 | 0.1% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 7.3 / 8.9 | 4.1 / 8.5 | 9% | 1.782 / 13.19 | 42% |
| 相手の体（最初の掃き） | 270.0 / 254.6 | 36.3 / 69.0 | 71% | 5.575 / 14.09 | 45% |
| 掃き直し（2 回目以降） | 8.2 / 14.3 | 2.5 / 5.0 | 5% | 0.194 / 0.42 | 1% |
| 武器どうし | 299.4 / 252.7 | 11.0 / 15.0 | 15% | 1.860 / 3.67 | 12% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 58 / 103、Candidates 77489 / 173266、ScanSamples 460 / 1126、ChunksTested 839 / 2171、BridgeCells 0 / 0、FilledRebuildCells 1349 / 6114、BeamRebuildCells 567 / 749、DistanceRebuildCells 634 / 376、ChunksCleared 995 / 2978、NearSweepsSelf 4 / 8、NearSweepsOther 36 / 69、NearSweepsRepass 2 / 5、NearSweepsClash 11 / 15、CallsSelf 7 / 9、CallsOther 270 / 255、CallsRepass 8 / 14、CallsClash 299 / 253

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 4.28 s: **69.2**（破片 1、GC0 0）: Weapons 61.9・SweepRun 29.8・RunCut 29.0・Cut 26.0・ContactOther 22.8・KernelPrepare 16.9・KernelBlow 11.9・KernelPrepareMiss 11.3・WeaponClash 10.4・ContactClash 9.3・Control 3.3・Bepu 2.7・DriveFighter 2.4・ApplyControl 1.9・SweepSetup 1.8・KernelBlowMiss 1.4・FighterStanding 1.0・ContactRepass 0.9・Snap 0.8・ClashPush 0.8・RunMass 0.8・MayTouch 0.7・BotRead 0.5・SnapFind 0.4・FighterSplit 0.4・SnapStiffness 0.4・Bend 0.4・Perception 0.3
- 種 1 の 6.48 s: **61.4**（破片 1、GC0 0）: Weapons 54.7・SweepRun 51.6・RunCut 51.0・ContactSelf 40.3・KernelBlow 39.6・ContactOther 11.5・KernelPrepare 11.3・KernelPrepareMiss 9.1・FighterSplit 2.9・Control 2.1・Bepu 1.4・DriveFighter 1.2・KernelBlowMiss 1.2・ApplyControl 1.1・WeaponClash 1.0・FighterStanding 0.8・MayTouch 0.6・BotRead 0.6・ContactClash 0.5・RunMass 0.5・Cut 0.4・ClashPush 0.3・Snap 0.3
- 種 1 の 6.50 s: **60.3**（破片 1、GC0 1）: Weapons 51.2・SweepRun 48.1・RunCut 47.5・ContactSelf 37.3・KernelBlow 36.0・KernelPrepare 11.4・ContactOther 11.1・KernelPrepareMiss 9.0・FighterSplit 5.0・Control 2.6・DriveFighter 1.7・ApplyControl 1.5・FighterStanding 1.3・Bepu 1.3・KernelBlowMiss 1.0・WeaponClash 1.0・MayTouch 0.6・BotRead 0.6・RunMass 0.5・ContactClash 0.5・Snap 0.4・Cut 0.3・ClashPush 0.3・SnapFind 0.3
- 種 1 の 6.47 s: **55.8**（破片 1、GC0 0）: Weapons 51.1・SweepRun 48.0・RunCut 47.6・ContactSelf 36.7・KernelBlow 35.4・KernelPrepare 12.1・ContactOther 11.3・KernelPrepareMiss 10.7・Control 2.7・KernelBlowMiss 2.2・Bepu 1.5・DriveFighter 1.3・WeaponClash 1.2・ApplyControl 1.2・FighterStanding 0.9・BotRead 0.8・MayTouch 0.7・ContactClash 0.6・Perception 0.5・ClashPush 0.4・FighterSplit 0.3・BotPerceive 0.3・SweepSetup 0.3
- 種 1 の 6.45 s: **53.9**（破片 1、GC0 0）: Weapons 48.9・SweepRun 45.4・RunCut 42.7・ContactSelf 34.6・KernelBlow 30.5・KernelPrepare 12.1・ContactOther 10.9・KernelPrepareMiss 10.4・Control 3.0・FinishReplay 2.0・Bepu 1.4・DriveFighter 1.3・WeaponClash 1.3・ApplyControl 1.2・KernelBlowMiss 1.0・FighterStanding 0.9・Perception 0.8・BotRead 0.7・RunMass 0.7・MayTouch 0.7・ContactClash 0.6・ClashPush 0.5・Snap 0.4・Cut 0.4・FighterSplit 0.3・SweepSetup 0.3
- 種 1 の 13.42 s: **46.9**（破片 2、GC0 1）: Weapons 42.6・SweepRun 36.1・RunCut 35.8・KernelBlow 24.0・ContactSelf 22.5・KernelPrepare 11.7・ContactOther 11.2・KernelPrepareMiss 9.2・WeaponClash 6.7・ContactClash 3.9・ClashPush 2.6・Bepu 1.9・Control 1.6・KernelBlowMiss 1.2・SweepSetup 1.1・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・FighterStanding 0.5・Cut 0.4・Perception 0.4・FighterSplit 0.4
- 種 1 の 4.15 s: **46.4**（破片 0、GC0 1）: Weapons 41.5・SweepRun 21.9・RunCut 21.5・ContactOther 18.2・Cut 14.5・KernelPrepare 12.4・KernelBlow 9.0・KernelPrepareMiss 7.3・WeaponClash 6.2・ContactClash 5.2・Control 1.8・Bepu 1.7・SweepSetup 1.1・DriveFighter 0.9・ApplyControl 0.9・ContactRepass 0.9・ClashPush 0.8・Snap 0.7・MayTouch 0.7・FighterStanding 0.6・SnapFind 0.6・After 0.5・Bend 0.5・KernelBlowMiss 0.5・PostStep 0.4・BotRead 0.4・PostWounds 0.3
- 種 1 の 5.72 s: **46.4**（破片 1、GC0 0）: Weapons 41.7・SweepRun 38.3・RunCut 37.7・ContactSelf 34.6・KernelBlow 33.9・ContactOther 4.2・KernelPrepare 3.8・KernelPrepareMiss 2.8・Control 2.1・Bepu 1.5・DriveFighter 0.9・ApplyControl 0.9・KernelBlowMiss 0.9・Snap 0.8・MayTouch 0.7・SnapFind 0.7・FighterStanding 0.6・ContactRepass 0.6・BotRead 0.5・WeaponClash 0.5・RunMass 0.5・ControlTail 0.4・Kicks 0.4・SweepSetup 0.3・FighterSplit 0.3
- 種 1 の 13.23 s: **45.7**（破片 2、GC0 1）: Weapons 41.7・SweepRun 36.1・RunCut 35.7・KernelBlow 26.2・ContactSelf 25.4・ContactOther 9.7・KernelPrepare 9.4・KernelPrepareMiss 7.1・WeaponClash 4.1・ClashPush 2.2・Bepu 1.8・KernelBlowMiss 1.8・ContactClash 1.8・Control 1.5・DriveFighter 1.0・SweepSetup 1.0・ApplyControl 0.9・MayTouch 0.7・ContactRepass 0.7・FighterStanding 0.5・FighterSplit 0.4・RunMass 0.3・Snap 0.3
- 種 1 の 4.08 s: **41.3**（破片 0、GC0 1）: Weapons 37.0・SweepRun 31.7・RunCut 31.5・ContactOther 23.7・KernelBlow 16.3・KernelPrepare 15.1・WeaponClash 11.0・KernelPrepareMiss 9.9・ContactClash 9.9・Control 1.8・Bepu 1.8・Snap 1.5・KernelBlowMiss 1.2・DriveFighter 1.0・ApplyControl 0.9・SnapStiffness 0.9・ClashPush 0.7・SweepSetup 0.6・FighterStanding 0.6・MayTouch 0.6・SnapFind 0.5・ContactSelf 0.5・BotRead 0.4・Bend 0.4

