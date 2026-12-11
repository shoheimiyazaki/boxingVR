# 袋の練習: swarmer

- 版: physics 128 material 4 logic 82
- 点: 単発の型を 15 秒打って、打った 1 本あたりの袋のエネルギー J²/(2M) [J]（空振りは 0）。一歩の採否は種 1001..1012（12 個）の平均、比べ直しは使わなかった種 1500..1523（24 個）
- 個性: 一歩 0.12・頑固さ 0・慎重さ 0.50・好む技 LeadHook:3 RearHook:2 LeadUppercut:2 RearUppercut:2 Cross:1・好む値 Lateral:2 Low:2 HeadShiftX:2 HeadShiftY:1 Sweep:1

## 一歩ごと

| # | 技 | 値 | 前 → 候補 | 点 前 [J] | 点 候補 [J] | 採否 |
|---|---|---|---|---|---|---|
| 1 | LeadHook | Low | -0.300 → -0.564 | 0.21 | 0.22 | 戻す |
| 2 | RearHook | Low | -0.300 → -0.036 | 0.27 | 0.25 | 戻す |
| 3 | LeadUppercut | Low | 0.900 → 0.636 | 0.25 | 0.15 | 戻す |
| 4 | LeadHook | HeadShiftY | -0.030 → 0.066 | 0.21 | 0.17 | 戻す |
| 5 | LeadHook | Lateral | 0.850 → 0.994 | 0.21 | 0.20 | 戻す |
| 6 | Cross | Low | 0.000 → -0.264 | 0.71 | 0.83 | 採る |
| 7 | Cross | Low | -0.264 → -0.528 | 0.83 | 0.66 | 戻す |
| 8 | LeadHook | HeadShiftX | -0.100 → -0.004 | 0.21 | 0.20 | 戻す |
| 9 | LeadUppercut | Low | 0.900 → 1.164 | 0.25 | 0.20 | 戻す |
| 10 | LeadHook | HeadShiftX | -0.100 → -0.004 | 0.21 | 0.20 | 戻す |
| 11 | LeadUppercut | HeadShiftX | -0.040 → 0.056 | 0.25 | 0.13 | 戻す |
| 12 | RearUppercut | HeadShiftX | 0.060 → -0.036 | 0.27 | 0.26 | 戻す |
| 13 | LeadHook | Lateral | 0.850 → 0.706 | 0.21 | 0.18 | 戻す |
| 14 | LeadUppercut | Sweep | 0.000 → 0.072 | 0.25 | 0.13 | 戻す |
| 15 | LeadUppercut | Sweep | 0.000 → 0.072 | 0.25 | 0.13 | 戻す |
| 16 | RearUppercut | Lateral | 0.200 → 0.344 | 0.27 | 0.19 | 戻す |

## 変わった値

| 技 | 値 | 前 | 後 |
|---|---|---|---|
| Cross | Low | 0.000 | -0.264 |

## 使わなかった種での比べ直し（後 − 前）

| 技 | 前 [J] | 後 [J] | 差 | 95% 区間 | 符号検定 p | 判定 |
|---|---|---|---|---|---|---|
| Cross | 0.78 | 0.76 | -0.02 | -0.16〜0.11 | 0.839 | 差なし |

## 教育の差分（education.style に重ねる形）

```json
{
  "Punches": {
    "Cross": {
      "Low": -0.264
    }
  }
}
```

