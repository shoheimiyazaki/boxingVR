# strikes の手順を端から端まで回した記録（2026-12-22）

案: narong の教育 `DefenseRate` 0.75 → 0.45（`narong_defenserate045.json`、重ねただけでファイルは変えていない）。出どころは 6 試合の読み。
`strikes.py --pairs narong:dmitri,narong:ramon,narong:akira --bouts 16 --seed 3001 --seconds 45 --host tower32`（前後 48 試合ずつ）。

| narong | 前 | 後 |
|---|---:|---:|
| 守りを出していた時間 | 43% | 31% |
| 出した技 / 分 | 34 | 37 |
| 入った打ち / 分（相手） | 20（21） | 20（21） |
| 倒した / 倒された | 13 / 13 | 14 / 14 |
| 攻めの「入った」 | 58% | 54%（差 −5 点、−9〜+0） |

不採用: 守りは減ったが、入る打ちは増えない。元の読み（頭への当たり 12% 対 35%）も 48 試合では 20% 対 22% で消えた。
生の記録: `vgv-media/strikes/loop-before`・`loop-after`（`compare.md`）。
