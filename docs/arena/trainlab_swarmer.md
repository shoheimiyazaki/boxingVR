# 袋の練習: swarmer

- 版: physics 128 material 4 logic 82
- 点: 単発の型を 12 秒打って、打った 1 本あたりの袋のエネルギー J²/(2M) [J]（空振りは 0）。一歩の採否は一歩ごとに新しい種 12 個の前後の差（全部で 480 個）、比べ直しは使わなかった種 2500..2523（24 個）
- 個性: 一歩 0.12・頑固さ 0・慎重さ 0.50・好む技 LeadHook:3 RearHook:2 LeadUppercut:2 RearUppercut:2 Cross:1・好む値 Lateral:2 Low:2 HeadShiftX:2 HeadShiftY:1 Sweep:1

## 一歩ごと

| # | 技 | 値 | 前 → 候補 | 点 前 [J] | 点 候補 [J] | 採否 |
|---|---|---|---|---|---|---|
| 1 | LeadUppercut | HeadShiftY | -0.150 → -0.246 | 0.15 | 0.18 | 戻す |
| 2 | LeadHook | Lateral | 0.850 → 0.994 | 0.32 | 0.33 | 戻す |
| 3 | LeadHook | Lateral | 0.850 → 0.706 | 0.31 | 0.29 | 戻す |
| 4 | RearUppercut | Lateral | 0.200 → 0.056 | 0.30 | 0.41 | 採る |
| 5 | RearUppercut | Lateral | 0.056 → 0.000 | 0.33 | 0.36 | 採る |
| 6 | LeadHook | Low | -0.300 → -0.564 | 0.32 | 0.34 | 採る |
| 7 | LeadHook | Low | -0.564 → -0.828 | 0.31 | 0.31 | 戻す |
| 8 | LeadUppercut | HeadShiftY | -0.150 → -0.246 | 0.28 | 0.18 | 戻す |
| 9 | Cross | Lateral | 0.100 → 0.244 | 0.79 | 0.90 | 採る |
| 10 | Cross | Lateral | 0.244 → 0.388 | 0.77 | 0.71 | 戻す |
| 11 | LeadHook | Sweep | 0.300 → 0.228 | 0.34 | 0.25 | 戻す |
| 12 | LeadUppercut | HeadShiftX | -0.040 → -0.136 | 0.19 | 0.16 | 戻す |
| 13 | LeadUppercut | HeadShiftX | -0.040 → -0.136 | 0.16 | 0.11 | 戻す |
| 14 | Cross | HeadShiftY | -0.020 → -0.116 | 0.78 | 0.72 | 戻す |
| 15 | LeadHook | HeadShiftY | -0.030 → 0.066 | 0.39 | 0.34 | 戻す |
| 16 | RearUppercut | Low | 1.000 → 1.200 | 0.37 | 0.33 | 戻す |
| 17 | LeadUppercut | Low | 0.900 → 1.164 | 0.24 | 0.24 | 戻す |
| 18 | Cross | Sweep | 0.000 → 0.072 | 0.86 | 0.59 | 戻す |
| 19 | RearUppercut | HeadShiftX | 0.060 → 0.156 | 0.35 | 0.39 | 採る |
| 20 | RearUppercut | HeadShiftX | 0.156 → 0.252 | 0.45 | 0.40 | 戻す |
| 21 | LeadHook | Lateral | 0.850 → 0.706 | 0.30 | 0.32 | 採る |
| 22 | LeadHook | Lateral | 0.706 → 0.562 | 0.31 | 0.27 | 戻す |
| 23 | LeadHook | HeadShiftY | -0.030 → 0.066 | 0.32 | 0.29 | 戻す |
| 24 | LeadUppercut | Low | 0.900 → 1.164 | 0.14 | 0.22 | 採る |
| 25 | LeadUppercut | Low | 1.164 → 1.200 | 0.24 | 0.27 | 採る |
| 26 | LeadUppercut | Low | 1.200 → 0.936 | 0.10 | 0.08 | 戻す |
| 27 | Cross | Low | 0.000 → -0.264 | 0.75 | 0.81 | 採る |
| 28 | Cross | Low | -0.264 → -0.528 | 0.84 | 0.69 | 戻す |
| 29 | LeadHook | HeadShiftX | -0.100 → -0.196 | 0.29 | 0.34 | 採る |
| 30 | LeadHook | HeadShiftX | -0.196 → -0.292 | 0.32 | 0.30 | 戻す |
| 31 | RearUppercut | HeadShiftY | -0.150 → -0.054 | 0.37 | 0.31 | 戻す |
| 32 | Cross | Lateral | 0.244 → 0.100 | 0.78 | 0.87 | 採る |
| 33 | Cross | Lateral | 0.100 → 0.000 | 0.93 | 0.86 | 戻す |
| 34 | LeadHook | HeadShiftY | -0.030 → -0.126 | 0.39 | 0.37 | 戻す |
| 35 | LeadUppercut | Lateral | 0.150 → 0.294 | 0.14 | 0.13 | 戻す |
| 36 | Cross | HeadShiftX | 0.120 → 0.216 | 0.86 | 0.85 | 戻す |
| 37 | RearHook | Sweep | 0.300 → 0.228 | 0.47 | 0.34 | 戻す |
| 38 | Cross | HeadShiftX | 0.120 → 0.024 | 0.74 | 0.78 | 採る |
| 39 | Cross | HeadShiftX | 0.024 → -0.072 | 0.85 | 0.87 | 戻す |
| 40 | Cross | Sweep | 0.000 → 0.072 | 0.84 | 0.75 | 戻す |

## 採った一歩を使わなかった種で（2 / 12 が持ちこたえた: 差の 95% 区間が 0 より上）

| # | 技 | 値 | 前 → 後 | 差 [J] | 95% 区間 | 持ちこたえた |
|---|---|---|---|---|---|---|
| 4 | RearUppercut | Lateral | 0.200 → 0.056 | +0.07 | 0.05〜0.10 | はい |
| 5 | RearUppercut | Lateral | 0.056 → 0.000 | +0.01 | -0.01〜0.03 | いいえ |
| 6 | LeadHook | Low | -0.300 → -0.564 | +0.01 | -0.01〜0.03 | いいえ |
| 9 | Cross | Lateral | 0.100 → 0.244 | +0.11 | 0.00〜0.23 | はい |
| 19 | RearUppercut | HeadShiftX | 0.060 → 0.156 | 0.00 | -0.02〜0.03 | いいえ |
| 21 | LeadHook | Lateral | 0.850 → 0.706 | -0.01 | -0.04〜0.01 | いいえ |
| 24 | LeadUppercut | Low | 0.900 → 1.164 | -0.01 | -0.11〜0.10 | いいえ |
| 25 | LeadUppercut | Low | 1.164 → 1.200 | 0.00 | -0.12〜0.11 | いいえ |
| 27 | Cross | Low | 0.000 → -0.264 | +0.07 | -0.10〜0.23 | いいえ |
| 29 | LeadHook | HeadShiftX | -0.100 → -0.196 | 0.00 | -0.03〜0.03 | いいえ |
| 32 | Cross | Lateral | 0.244 → 0.100 | 0.00 | -0.15〜0.14 | いいえ |
| 38 | Cross | HeadShiftX | 0.120 → 0.024 | -0.05 | -0.17〜0.08 | いいえ |

## 変わった値

| 技 | 値 | 前 | 後 |
|---|---|---|---|
| Cross | Lateral | 0.100 | 0.100 |
| Cross | Low | 0.000 | -0.264 |
| Cross | HeadShiftX | 0.120 | 0.024 |
| LeadHook | Lateral | 0.850 | 0.706 |
| LeadHook | Low | -0.300 | -0.564 |
| LeadHook | HeadShiftX | -0.100 | -0.196 |
| LeadUppercut | Low | 0.900 | 1.200 |
| RearUppercut | Lateral | 0.200 | 0.000 |
| RearUppercut | HeadShiftX | 0.060 | 0.156 |

## 使わなかった種での比べ直し（後 − 前）

| 技 | 前 [J] | 後 [J] | 差 | 95% 区間 | 符号検定 p | 判定 |
|---|---|---|---|---|---|---|
| Cross | 0.78 | 0.91 | +0.13 | 0.03〜0.24 | 0.023 | A が上 |
| LeadHook | 0.33 | 0.33 | 0.00 | -0.03〜0.03 | 1.000 | 差なし |
| LeadUppercut | 0.19 | 0.17 | -0.01 | -0.11〜0.08 | 0.007 | 差なし |
| RearUppercut | 0.28 | 0.37 | +0.09 | 0.05〜0.12 | 0.000 | A が上 |

## 教育の差分（education.style に重ねる形）

```json
{
  "Punches": {
    "Cross": {
      "Lateral": 0.1,
      "Low": -0.264,
      "HeadShiftX": 0.024
    },
    "LeadHook": {
      "Lateral": 0.706,
      "Low": -0.564,
      "HeadShiftX": -0.196
    },
    "LeadUppercut": {
      "Low": 1.2
    },
    "RearUppercut": {
      "Lateral": 0,
      "HeadShiftX": 0.156
    }
  }
}
```

