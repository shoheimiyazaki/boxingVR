# 意識の見直し（体の版 109）の測定の生の記録（2026-11-29）

道具: `tests/MiniRing.Tests/KnockoutPaceProbe.cs`（tower32 で `bash tools/remote-test.sh probe:KnockoutPaceProbe`）。ボット 4 組（champion:swarmer・counter:slugger・champion:counter・swarmer:slugger）× 種、
標準の決まり（`MatchRules()`: 5 ラウンド × 50.35 秒、コーナーから）。「1 発」は脳しんとうが 1 歩で 0.7 以上増えた頭への当たり。spin = `ConcussionSpin` [rad/s]、recovery = `ConcussionRecoveryRate` [/s]。
決着の時間はラウンドの時計が動いていた秒（休みを除く）。判定まで行くと 251.8 秒。

## 108 の頭のモデル（頭を自由な剛体として回す）、種 1〜3（recovery 0.0834）

```
SUMMARY|spin 23.83|bouts 12|KO 12 (100 %)|decision 0|draw 0|KO time median 26s|downs/bout 1.92|head hits 29|spin p50 24.2 p90 50.2 max 88.3|one-punch 23 of 29
SUMMARY|spin 40|bouts 12|KO 10 (83 %)|decision 2|draw 0|KO time median 68s|downs/bout 2.58|head hits 86|spin p50 19.2 p90 34.4 max 90.1|one-punch 27 of 86
SUMMARY|spin 50|bouts 12|KO 10 (83 %)|decision 2|draw 0|KO time median 78s|downs/bout 1.92|head hits 108|spin p50 17.3 p90 41.9 max 77.1|one-punch 19 of 108
SUMMARY|spin 58|bouts 12|KO 10 (83 %)|decision 2|draw 0|KO time median 45s|downs/bout 1.83|head hits 147|spin p50 21.9 p90 44.9 max 98.1|one-punch 17 of 147
```

## 109 の頭のモデル（首・胴につながった体）、種 1〜3

```
SUMMARY|spin 23.83 (recovery 0.0834)|bouts 12|KO 8 (67 %)|decision 3|draw 1|KO time median 29s|downs/bout 2.25|head hits 125|spin p50 9.2 p90 23.0 max 47.2|one-punch 21 of 125
SUMMARY|spin 40 (0.0834)|bouts 12|KO 1 (8 %)|decision 10|draw 1|KO time median 81s|downs/bout 0.58|head hits 241|spin p50 9.4 p90 20.0 max 47.2|one-punch 6 of 241
SUMMARY|spin 50 (0.0834)|bouts 12|KO 0 (0 %)|decision 10|draw 2|downs/bout 0.17|head hits 342|spin p50 9.1 p90 20.9 max 47.2|one-punch 2 of 342
SUMMARY|spin 58 (0.0834)|bouts 12|KO 0 (0 %)|decision 12|draw 0|downs/bout 0.08|head hits 298|spin p50 8.8 p90 21.5 max 47.2|one-punch 0 of 298
SUMMARY|spin 58 recovery 0.0417|bouts 12|KO 0 (0 %)|decision 11|draw 1|downs/bout 0.25|head hits 338|spin p50 8.1 p90 19.7 max 47.2|one-punch 1 of 338
SUMMARY|spin 58 recovery 0.0208|bouts 12|KO 1 (8 %)|decision 11|draw 0|KO time median 74s|downs/bout 0.42|head hits 344|spin p50 9.0 p90 19.2 max 55.8|one-punch 1 of 344
SUMMARY|spin 58 recovery 0.0125|bouts 12|KO 1 (8 %)|decision 11|draw 0|KO time median 79s|downs/bout 0.42|head hits 273|spin p50 8.8 p90 21.5 max 47.2|one-punch 1 of 273
SUMMARY|spin 45 recovery 0.0417|bouts 12|KO 1 (8 %)|decision 10|draw 1|KO time median 143s|downs/bout 0.58|head hits 317|spin p50 8.8 p90 20.0 max 51.3|one-punch 6 of 317
SUMMARY|spin 45 recovery 0.0208|bouts 12|KO 1 (8 %)|decision 11|draw 0|KO time median 32s|downs/bout 1.00|head hits 311|spin p50 8.4 p90 18.4 max 47.2|one-punch 4 of 311
SUMMARY|spin 38 recovery 0.0834|bouts 12|KO 0 (0 %)|decision 12|downs/bout 0.67|head hits 275|spin p50 9.1 p90 19.2 max 47.2|one-punch 7 of 275
SUMMARY|spin 38 recovery 0.0417|bouts 12|KO 1 (8 %)|decision 10|draw 1|KO time median 25s|downs/bout 1.33|head hits 317|spin p50 9.1 p90 19.2 max 47.2|one-punch 11 of 317
SUMMARY|spin 38 recovery 0.0208|bouts 12|KO 5 (42 %)|decision 7|draw 0|KO time median 29s|downs/bout 1.25|head hits 224|spin p50 8.8 p90 18.9 max 47.2|one-punch 7 of 224
SUMMARY|spin 38 recovery 0.0125|bouts 12|KO 9 (75 %)|decision 3|draw 0|KO time median 37s|downs/bout 1.58|head hits 138|spin p50 8.4 p90 22.0 max 47.2|one-punch 5 of 138
SUMMARY|spin 34 recovery 0.0417|bouts 12|KO 5 (42 %)|decision 5|draw 2|KO time median 77s|downs/bout 2.33|head hits 241|spin p50 9.9 p90 22.6 max 47.2|one-punch 16 of 241
SUMMARY|spin 34 recovery 0.0208|bouts 12|KO 11 (92 %)|decision 1|draw 0|KO time median 29s|downs/bout 1.50|head hits 89|spin p50 9.4 p90 26.3 max 47.2|one-punch 14 of 89
```

## 比べ直し（使っていない種 4〜9）

```
SUMMARY|spin 38 recovery 0.0208|bouts 24|KO 14 (58 %)|decision 9|draw 1|KO time median 88s|downs/bout 1.25|head hits 392|spin p50 7.8 p90 18.6 max 42.5|one-punch 11 of 392
SUMMARY|spin 38 recovery 0.0417|bouts 24|KO 7 (29 %)|decision 16|draw 1|KO time median 116s|downs/bout 1.13|head hits 521|spin p50 9.0 p90 20.1 max 43.9|one-punch 17 of 521
SUMMARY|spin 34 recovery 0.0417|bouts 24|KO 8 (33 %)|decision 16|draw 0|KO time median 33s|downs/bout 1.54|head hits 509|spin p50 9.3 p90 19.4 max 42.3|one-punch 22 of 509
```

38 / 0.0208 の各試合（種 4〜9）: K.O. の秒 48.9・57.1・46.8・31.9・38.1・122.9・41.7・88.0・119.3・40.8・144.8・126.2・100.0・117.5（第 1〜3 ラウンドに散る）、判定 9、引き分け 1。

## 意図操作の最初の当たり（`IntentFirstHitProbe`、種 1〜6、受け手の意識の 2 秒の最小）

| | 108 | 109 |
|---|---|---|
| 強（右ストレート）の頭への当たり 6 回 | 意識 0 が 4 回（頭の回り 17〜45 rad/s の見積もり） | 意識 0 は 0 回（0.69〜0.97。回り 0.3〜21 rad/s） |
| 弱（ジャブ）の頭への当たり（108 は 3 回・109 は 4 回） | 意識 0 が 3 回（25〜64 rad/s） | 0.22（43 J・2.7 kg の重い当たり、33.5 rad/s）・0.56・0.79・0.85 |

物理の歩で実際に頭が回った速さ（当たりから 0.1 秒の胸に対する頭の角速度の変化の最大）は 108・109 とも 12〜21 rad/s が大半（1 回 39〜63）。109 の見積もりはこれとほぼ同じ大きさ、108 の見積もりは 2 倍ほど大きかった。
