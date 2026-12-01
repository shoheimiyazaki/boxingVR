## perf royale（2026-12-01 11:07、GRANDEDESKTOP）

種 1,2 × 最大 20 秒、2400 フレーム（1 フレーム = `Step(1/60)` = 240 Hz の 4 歩）。壁時計 35.0 s。物理 111・判断 78。
チェックサム（計測あり）: 7ae6cdff234cdaf8 f0253be5ef628ccf
当たりの道: CPU。

| フレーム [ms] | 平均 | 中央値 | p95 | p99 | 最大 | 16.7 ms 超の割合 | GC0 / GC2 |
|---|---:|---:|---:|---:|---:|---:|---|
| 物理 | 14.02 | 12.26 | 28.07 | 34.79 | 61.52 | 33.8% | 608 / 1 |
| 飛んでいる破片の数（描画の粒） | 599 | 722 | 1271 | 1413 | 1453 | | |

処理ごと（ms/フレーム。字下げは外側の枠に含まれる内訳。「重い 1%」は合計の重い上位 1% のフレームの平均）:

| 処理 | 平均 | 割合 | 重い 1% の平均 | 重い上位 24 の平均 | 最大 |
|---|---:|---:|---:|---:|---:|
| Control | 1.676 | 12.0% | 2.03 | 2.03 | 16.60 |
| 　Perception | 0.260 | 1.9% | 0.42 | 0.42 | 1.09 |
| 　BotRead | 0.275 | 2.0% | 0.28 | 0.28 | 15.47 |
| 　BotPerceive | 0.065 | 0.5% | 0.06 | 0.06 | 0.73 |
| 　BotRead2 | 0.030 | 0.2% | 0.02 | 0.02 | 2.73 |
| 　BotChoose | 0.009 | 0.1% | 0.01 | 0.01 | 0.57 |
| 　BotExecute | 0.010 | 0.1% | 0.01 | 0.01 | 0.34 |
| 　DriveFighter | 1.022 | 7.3% | 1.15 | 1.15 | 4.66 |
| 　ApplyControl | 0.965 | 6.9% | 1.00 | 1.00 | 2.85 |
| 　FighterStamina | 0.148 | 1.1% | 0.15 | 0.15 | 2.16 |
| 　FighterStanding | 0.537 | 3.8% | 0.50 | 0.50 | 2.06 |
| 　FighterDown | 0.162 | 1.2% | 0.21 | 0.21 | 0.74 |
| 　ControlTail | 0.069 | 0.5% | 0.10 | 0.10 | 3.45 |
| PreBepu | 0.057 | 0.4% | 0.07 | 0.07 | 0.49 |
| 　Remember | 0.027 | 0.2% | 0.04 | 0.04 | 0.34 |
| Bepu | 1.522 | 10.9% | 1.74 | 1.74 | 2.70 |
| CanvasImpacts | 0.025 | 0.2% | 0.03 | 0.03 | 0.56 |
| FistHits | 0.014 | 0.1% | 0.02 | 0.02 | 0.34 |
| Weapons | 10.133 | 72.3% | 34.01 | 34.01 | 55.90 |
| 　MayTouch | 0.637 | 4.5% | 0.78 | 0.78 | 1.32 |
| 　SweepSetup | 0.493 | 3.5% | 1.41 | 1.41 | 6.16 |
| 　SetupRelative | 0.137 | 1.0% | 0.27 | 0.27 | 0.44 |
| 　SetupFar | 0.086 | 0.6% | 0.18 | 0.18 | 0.26 |
| 　SweepRun | 6.892 | 49.2% | 27.08 | 27.08 | 42.78 |
| 　RunCut | 6.818 | 48.6% | 26.75 | 26.75 | 42.58 |
| 　RunSeparate | 0.001 | 0.0% | 0.00 | 0.00 | 0.02 |
| 　RunMass | 0.053 | 0.4% | 0.27 | 0.27 | 1.43 |
| 　Snap | 0.153 | 1.1% | 0.46 | 0.46 | 3.40 |
| 　SnapStiffness | 0.033 | 0.2% | 0.15 | 0.15 | 3.30 |
| 　SnapFind | 0.116 | 0.8% | 0.30 | 0.30 | 0.54 |
| 　SnapSplit | 0.002 | 0.0% | 0.00 | 0.00 | 2.24 |
| 　Bend | 0.019 | 0.1% | 0.06 | 0.06 | 0.86 |
| 　Cut | 0.071 | 0.5% | 0.67 | 0.67 | 9.78 |
| 　Debris | 0.007 | 0.1% | 0.06 | 0.06 | 0.45 |
| 　WeaponClash | 2.987 | 21.3% | 10.02 | 10.02 | 23.47 |
| 　ClashAfter | 0.005 | 0.0% | 0.02 | 0.02 | 1.02 |
| 　ClashPush | 0.972 | 6.9% | 2.26 | 2.26 | 3.95 |
| 　ContactSelf | 1.064 | 7.6% | 6.29 | 6.29 | 34.91 |
| 　ContactOther | 4.247 | 30.3% | 14.55 | 14.55 | 25.72 |
| 　ContactRepass | 0.263 | 1.9% | 0.69 | 0.69 | 3.00 |
| 　ContactClash | 1.829 | 13.0% | 7.49 | 7.49 | 19.68 |
| Disconnect | 0.013 | 0.1% | 0.09 | 0.09 | 1.15 |
| Kicks | 0.365 | 2.6% | 0.38 | 0.38 | 9.14 |
| Elbows | 0.003 | 0.0% | 0.00 | 0.00 | 0.35 |
| FighterSplit | 0.099 | 0.7% | 0.34 | 0.34 | 2.62 |
| After | 0.016 | 0.1% | 0.02 | 0.02 | 0.04 |
| PostStep | 0.089 | 0.6% | 0.15 | 0.15 | 1.60 |
| 　PostDebris | 0.064 | 0.5% | 0.10 | 0.10 | 0.29 |
| 　PostWounds | 0.001 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostSwings | 0.003 | 0.0% | 0.00 | 0.00 | 0.01 |
| 　PostRound | 0.019 | 0.1% | 0.04 | 0.04 | 1.60 |
| 　KernelPrepare | 4.642 | 33.1% | 13.37 | 13.37 | 20.83 |
| 　KernelPose | 0.012 | 0.1% | 0.05 | 0.05 | 0.13 |
| 　KernelBlow | 2.143 | 15.3% | 13.28 | 13.28 | 37.11 |
| 　FinishReplay | 0.004 | 0.0% | 0.03 | 0.03 | 0.22 |
| 　KernelPrepareMiss | 3.812 | 27.2% | 10.44 | 10.44 | 19.08 |
| 　KernelBlowMiss | 0.497 | 3.5% | 2.32 | 2.32 | 6.67 |
| （枠の外） | 0.006 | 0.0% | | | |

組の種類ごとの内訳（フレームあたりの平均。列の「全体」は全フレーム、「上位 24」は重い上位 24 フレーム。時間は `ResolveFirst` の呼び出しの合計で、候補セル・走査・削りを含む）:

| 組の種類 | 呼び出し 全体 / 上位 24 | 近い掃き 全体 / 上位 24 | 近い掃きの割合 上位 24 | 時間 [ms] 全体 / 上位 24 | 時間の割合 上位 24 |
|---|---:|---:|---:|---:|---:|
| 握った本人の体（自傷） | 4.4 / 5.0 | 3.8 / 5.3 | 4% | 1.064 / 6.29 | 22% |
| 相手の体（最初の掃き） | 302.4 / 354.1 | 32.9 / 78.8 | 62% | 4.247 / 14.55 | 50% |
| 掃き直し（2 回目以降） | 7.6 / 18.6 | 3.4 / 9.2 | 7% | 0.263 / 0.69 | 2% |
| 武器どうし | 418.5 / 557.0 | 10.5 / 33.6 | 27% | 1.829 / 7.49 | 26% |

数（フレームあたりの平均 / 重い 1% の平均）: NearSweeps 53 / 130、Candidates 63769 / 186179、ScanSamples 460 / 1977、ChunksTested 847 / 3940、BridgeCells 0 / 0、FilledRebuildCells 2756 / 19810、BeamRebuildCells 671 / 4517、DistanceRebuildCells 741 / 6749、ChunksCleared 928 / 5885、NearSweepsSelf 4 / 5、NearSweepsOther 33 / 79、NearSweepsRepass 3 / 9、NearSweepsClash 11 / 34、CallsSelf 4 / 5、CallsOther 302 / 354、CallsRepass 8 / 19、CallsClash 418 / 557

重いフレームの上位 10（ms、0.3 ms 以上の枠だけ）:

- 種 1 の 17.85 s: **61.5**（破片 1、GC0 1）: Weapons 55.9・SweepRun 35.6・RunCut 34.4・WeaponClash 23.5・ContactOther 19.7・ContactClash 19.7・KernelBlow 18.2・KernelPrepare 16.0・KernelPrepareMiss 12.2・Cut 9.8・KernelBlowMiss 4.5・ClashPush 3.2・SweepSetup 2.8・Control 2.2・Bepu 1.9・DriveFighter 1.3・Snap 1.3・ApplyControl 1.2・MayTouch 1.2・RunMass 1.1・SnapStiffness 1.0・Kicks 0.8・ContactRepass 0.5・FighterDown 0.4・FighterStanding 0.4・Perception 0.4・SnapFind 0.3
- 種 1 の 10.70 s: **52.3**（破片 0、GC0 1）: Weapons 48.3・SweepRun 42.8・RunCut 42.6・KernelBlow 37.1・ContactSelf 34.9・WeaponClash 7.7・ContactClash 6.6・KernelPrepare 5.4・ContactOther 3.5・KernelPrepareMiss 2.9・Bepu 1.7・Control 1.7・SweepSetup 1.4・Snap 1.2・DriveFighter 1.1・ApplyControl 1.1・ClashPush 1.0・SnapStiffness 0.8・MayTouch 0.6・KernelBlowMiss 0.6・ContactRepass 0.5・FighterStanding 0.5・SnapFind 0.4
- 種 1 の 10.72 s: **43.0**（破片 0、GC0 0）: Weapons 39.0・SweepRun 34.8・RunCut 34.6・KernelBlow 29.3・ContactSelf 26.6・WeaponClash 7.4・ContactClash 6.2・KernelPrepare 5.2・KernelPrepareMiss 2.8・ContactOther 2.7・Bepu 1.8・Control 1.7・DriveFighter 1.1・ClashPush 1.0・ApplyControl 1.0・KernelBlowMiss 0.9・SweepSetup 0.6・ContactRepass 0.6・MayTouch 0.6・Snap 0.6・FighterStanding 0.5・SnapFind 0.5
- 種 2 の 10.63 s: **40.5**（破片 0、GC0 1）: Weapons 34.9・SweepRun 27.3・RunCut 27.2・KernelPrepare 19.0・ContactOther 17.8・KernelPrepareMiss 14.9・WeaponClash 13.7・ContactClash 10.3・KernelBlow 8.0・ClashPush 3.2・Control 2.1・KernelBlowMiss 2.1・Bepu 1.9・SweepSetup 1.8・DriveFighter 1.0・ApplyControl 1.0・ContactSelf 0.9・Kicks 0.8・MayTouch 0.7・BotRead 0.6・ContactRepass 0.5・FighterStanding 0.5・Snap 0.5・Disconnect 0.4・Cut 0.4・SetupRelative 0.4
- 種 2 の 10.62 s: **40.5**（破片 0、GC0 1）: Weapons 34.4・SweepRun 27.2・RunCut 27.1・KernelPrepare 19.2・ContactOther 17.2・KernelPrepareMiss 15.3・WeaponClash 13.6・ContactClash 10.2・KernelBlow 7.8・ClashPush 3.2・Control 2.4・Bepu 1.9・SweepSetup 1.8・KernelBlowMiss 1.7・ContactSelf 1.2・DriveFighter 1.0・ApplyControl 1.0・Kicks 1.0・MayTouch 0.7・ContactRepass 0.6・BotRead 0.6・FighterStanding 0.5・Perception 0.5・Snap 0.5・Disconnect 0.4・SetupRelative 0.4
- 種 2 の 7.50 s: **39.6**（破片 0、GC0 0）: Weapons 35.8・SweepRun 31.1・RunCut 30.7・KernelBlow 15.9・KernelPrepare 14.7・ContactOther 13.3・ContactSelf 12.2・KernelPrepareMiss 11.6・WeaponClash 6.5・ContactClash 5.3・KernelBlowMiss 4.2・ContactRepass 1.9・Control 1.7・Bepu 1.6・ClashPush 1.0・DriveFighter 1.0・ApplyControl 0.9・MayTouch 0.7・SweepSetup 0.7・Snap 0.6・SnapFind 0.5・FighterStanding 0.5・Perception 0.4・RunMass 0.4
- 種 1 の 6.53 s: **38.7**（破片 0、GC0 0）: Weapons 32.8・SweepRun 28.7・RunCut 28.2・KernelBlow 20.3・ContactSelf 19.3・KernelPrepare 7.9・KernelPrepareMiss 6.7・ContactOther 6.1・WeaponClash 5.5・ContactClash 4.1・FighterSplit 2.6・Control 1.8・ClashPush 1.2・Bepu 1.2・KernelBlowMiss 1.2・DriveFighter 1.1・ApplyControl 1.0・FighterStanding 0.7・MayTouch 0.5・SweepSetup 0.5・RunMass 0.5・BotRead 0.4・Snap 0.4
- 種 1 の 10.68 s: **37.8**（破片 0、GC0 0）: Weapons 33.8・SweepRun 29.4・RunCut 29.1・KernelBlow 23.6・ContactSelf 22.4・WeaponClash 8.0・ContactClash 6.8・KernelPrepare 5.5・KernelPrepareMiss 3.4・Bepu 1.7・ContactOther 1.7・Control 1.6・DriveFighter 1.1・KernelBlowMiss 1.0・ApplyControl 1.0・ClashPush 1.0・SweepSetup 1.0・MayTouch 0.6・FighterStanding 0.5・Snap 0.4・SnapFind 0.3・FighterSplit 0.3
- 種 2 の 10.65 s: **37.5**（破片 0、GC0 1）: Weapons 32.5・SweepRun 24.3・RunCut 24.0・KernelPrepare 17.6・ContactOther 15.5・KernelPrepareMiss 14.1・WeaponClash 12.2・ContactClash 8.6・KernelBlow 6.3・ClashPush 3.4・KernelBlowMiss 2.8・Control 2.1・Bepu 1.7・Cut 1.6・SweepSetup 1.3・ContactSelf 1.1・DriveFighter 1.0・ApplyControl 0.9・Kicks 0.7・MayTouch 0.7・ContactRepass 0.6・BotRead 0.6・FighterStanding 0.5・SetupRelative 0.4
- 種 2 の 10.60 s: **37.3**（破片 0、GC0 0）: Weapons 31.6・SweepRun 24.9・RunCut 24.6・KernelPrepare 19.6・KernelPrepareMiss 15.9・ContactOther 14.8・WeaponClash 13.3・ContactClash 9.8・KernelBlow 4.9・ClashPush 3.3・Control 2.1・Bepu 1.8・KernelBlowMiss 1.6・SweepSetup 1.6・ContactSelf 1.2・Kicks 1.1・DriveFighter 1.0・ApplyControl 0.9・Perception 0.7・MayTouch 0.7・ContactRepass 0.7・FighterStanding 0.5・SetupRelative 0.4・Snap 0.4・Disconnect 0.3

