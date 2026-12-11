# 袋の練習: swarmer

- 版: physics 128 material 4 logic 82
- 点: 単発の型を 12 秒打って、打った 1 本あたりの袋のエネルギー J²/(2M) [J]（空振りは 0）。一歩の採否は一歩ごとに新しい種 12 個の前後の差（全部で 480 個）、比べ直しは使わなかった種 2500..2523（24 個）
- 個性: 一歩 0.12・頑固さ 0・慎重さ 0.50・好む技 LeadHook:3 RearHook:2 LeadUppercut:2 RearUppercut:2 Cross:1・好む値 Lateral:2 Low:2 HeadShiftX:2 HeadShiftY:1 Sweep:1 AttackRange:1

## 一歩ごと

| # | 技 | 値 | 前 → 候補 | 点 前 [J] | 点 候補 [J] | 採否 |
|---|---|---|---|---|---|---|
| 1 | RearUppercut | Low | 1.000 → 0.736 | 0.25 | 0.28 | 採る |
| 2 | RearUppercut | Low | 0.736 → 0.472 | 0.32 | 0.40 | 採る |
| 3 | RearUppercut | Low | 0.472 → 0.208 | 0.34 | 0.42 | 採る |
| 4 | RearUppercut | Low | 0.208 → -0.056 | 0.44 | 0.43 | 戻す |
| 5 | LeadHook | Low | -0.300 → -0.036 | 0.30 | 0.25 | 戻す |
| 6 | LeadHook | Lateral | 0.850 → 0.706 | 0.32 | 0.32 | 戻す |
| 7 | RearUppercut | HeadShiftX | 0.060 → -0.036 | 0.43 | 0.48 | 採る |
| 8 | RearUppercut | HeadShiftX | -0.036 → -0.132 | 0.44 | 0.43 | 戻す |
| 9 | LeadHook | HeadShiftX | -0.100 → -0.196 | 0.31 | 0.34 | 採る |
| 10 | LeadHook | HeadShiftX | -0.196 → -0.292 | 0.31 | 0.29 | 戻す |
| 11 | RearUppercut | Low | 0.208 → -0.056 | 0.44 | 0.46 | 採る |
| 12 | RearUppercut | Low | -0.056 → -0.320 | 0.41 | 0.43 | 採る |
| 13 | RearUppercut | Low | -0.320 → -0.584 | 0.49 | 0.44 | 戻す |
| 14 | Cross | Lateral | 0.100 → 0.244 | 0.83 | 0.78 | 戻す |
| 15 | RearHook | Lateral | 0.900 → 0.756 | 0.54 | 0.52 | 戻す |
| 16 | LeadUppercut | Sweep | 0.000 → 0.072 | 0.20 | 0.11 | 戻す |
| 17 | RearUppercut | Lateral | 0.200 → 0.056 | 0.43 | 0.43 | 戻す |
| 18 | Cross | Sweep | 0.000 → 0.072 | 0.72 | 0.69 | 戻す |
| 19 | LeadHook | Sweep | 0.300 → 0.372 | 0.37 | 0.37 | 戻す |
| 20 | 全体 | AttackRange | 0.783 → 0.853 | 0.49 | 0.85 | 採る |
| 21 | 全体 | AttackRange | 0.853 → 0.923 | 0.87 | 1.04 | 採る |
| 22 | 全体 | AttackRange | 0.923 → 0.992 | 1.02 | 1.54 | 採る |
| 23 | 全体 | AttackRange | 0.992 → 1.062 | 1.59 | 1.93 | 採る |
| 24 | 全体 | AttackRange | 1.062 → 1.132 | 1.97 | 2.70 | 採る |
| 25 | 全体 | AttackRange | 1.132 → 1.202 | 2.35 | 2.75 | 採る |
| 26 | 全体 | AttackRange | 1.202 → 1.249 | 2.85 | 2.36 | 戻す |
| 27 | LeadUppercut | HeadShiftX | -0.040 → 0.056 | 3.61 | 3.73 | 戻す |
| 28 | LeadHook | Lateral | 0.850 → 0.994 | 1.94 | 1.98 | 戻す |
| 29 | 全体 | AttackRange | 1.202 → 1.249 | 2.54 | 2.71 | 採る |
| 30 | LeadHook | Lateral | 0.850 → 0.706 | 1.95 | 1.93 | 戻す |
| 31 | LeadHook | Sweep | 0.300 → 0.372 | 1.83 | 1.19 | 戻す |
| 32 | LeadUppercut | HeadShiftY | -0.150 → -0.054 | 3.98 | 4.22 | 採る |
| 33 | LeadUppercut | HeadShiftY | -0.054 → 0.042 | 3.92 | 3.91 | 戻す |
| 34 | LeadUppercut | HeadShiftY | -0.054 → -0.150 | 4.19 | 3.93 | 戻す |
| 35 | Cross | Low | 0.000 → -0.264 | 3.16 | 3.22 | 戻す |
| 36 | LeadHook | HeadShiftX | -0.196 → -0.292 | 1.77 | 1.83 | 戻す |
| 37 | 全体 | AttackRange | 1.249 → 1.179 | 2.91 | 2.38 | 戻す |
| 38 | Cross | Lateral | 0.100 → 0.000 | 3.38 | 3.03 | 戻す |
| 39 | LeadHook | Sweep | 0.300 → 0.228 | 1.76 | 2.15 | 採る |
| 40 | LeadHook | Sweep | 0.228 → 0.156 | 2.00 | 2.22 | 採る |

## 採った一歩を使わなかった種で（9 / 17 が持ちこたえた: 差の 95% 区間が 0 より上）

| # | 技 | 値 | 前 → 後 | 差 [J] | 95% 区間 | 持ちこたえた |
|---|---|---|---|---|---|---|
| 1 | RearUppercut | Low | 1.000 → 0.736 | +0.06 | 0.03〜0.09 | はい |
| 2 | RearUppercut | Low | 0.736 → 0.472 | +0.08 | 0.01〜0.14 | はい |
| 3 | RearUppercut | Low | 0.472 → 0.208 | +0.02 | -0.05〜0.08 | いいえ |
| 7 | RearUppercut | HeadShiftX | 0.060 → -0.036 | +0.01 | -0.01〜0.02 | いいえ |
| 9 | LeadHook | HeadShiftX | -0.100 → -0.196 | 0.00 | -0.03〜0.04 | いいえ |
| 11 | RearUppercut | Low | 0.208 → -0.056 | +0.01 | -0.03〜0.04 | いいえ |
| 12 | RearUppercut | Low | -0.056 → -0.320 | +0.01 | -0.03〜0.04 | いいえ |
| 20 | 全体 | AttackRange | 0.783 → 0.853 | +0.38 | 0.24〜0.51 | はい |
| 21 | 全体 | AttackRange | 0.853 → 0.923 | +0.33 | 0.16〜0.51 | はい |
| 22 | 全体 | AttackRange | 0.923 → 0.992 | +0.40 | 0.24〜0.56 | はい |
| 23 | 全体 | AttackRange | 0.992 → 1.062 | +0.32 | 0.01〜0.63 | はい |
| 24 | 全体 | AttackRange | 1.062 → 1.132 | +0.55 | 0.25〜0.86 | はい |
| 25 | 全体 | AttackRange | 1.132 → 1.202 | +0.42 | 0.10〜0.74 | はい |
| 29 | 全体 | AttackRange | 1.202 → 1.249 | -0.03 | -0.32〜0.26 | いいえ |
| 32 | LeadUppercut | HeadShiftY | -0.150 → -0.054 | -0.22 | -0.68〜0.25 | いいえ |
| 39 | LeadHook | Sweep | 0.300 → 0.228 | +0.32 | 0.15〜0.50 | はい |
| 40 | LeadHook | Sweep | 0.228 → 0.156 | +0.05 | -0.12〜0.23 | いいえ |

## 変わった値

| 技 | 値 | 前 | 後 |
|---|---|---|---|
| 全体 | AttackRange | 0.783 | 1.249 |
| LeadHook | HeadShiftX | -0.100 | -0.196 |
| LeadHook | Sweep | 0.300 | 0.156 |
| LeadUppercut | HeadShiftY | -0.150 | -0.054 |
| RearUppercut | Low | 1.000 | -0.320 |
| RearUppercut | HeadShiftX | 0.060 | -0.036 |

## 使わなかった種での比べ直し（後 − 前）

| 技 | 前 [J] | 後 [J] | 差 | 95% 区間 | 符号検定 p | 判定 |
|---|---|---|---|---|---|---|
| 全体 | 0.47 | 2.90 | +2.42 | 2.15〜2.69 | 0.000 | A が上 |
| LeadHook | 0.33 | 2.18 | +1.85 | 1.67〜2.02 | 0.000 | A が上 |
| LeadUppercut | 0.19 | 3.93 | +3.74 | 3.33〜4.16 | 0.000 | A が上 |
| RearUppercut | 0.28 | 3.10 | +2.82 | 2.62〜3.01 | 0.000 | A が上 |

## 教育の差分（education.style に重ねる形）

```json
{
  "AttackRange": 1.249,
  "Punches": {
    "LeadHook": {
      "HeadShiftX": -0.196,
      "Sweep": 0.156
    },
    "LeadUppercut": {
      "HeadShiftY": -0.054
    },
    "RearUppercut": {
      "Low": -0.32,
      "HeadShiftX": -0.036
    }
  }
}
```

