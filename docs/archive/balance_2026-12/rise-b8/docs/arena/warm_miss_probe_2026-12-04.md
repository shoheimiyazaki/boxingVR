# 配りの推定の外れ（WarmMissProbe、tower32、2026-12-04）の生の出力

`SupportPairProbe.WarmMissProbe`（場面 stand・fwd・left = 12 秒 × 種 1〜3、bout = champion 対 swarmer 30 秒 × 種 1〜3、`SupportPairFight`）。変種 0 は JIT の暖機（捨てる）。他の利用者がいる回は時間が荒い（反復・確保・GC は決定的）。

## 層の 9eea71cf（遊脚を配りから外す）を取り込んだ後（変種: base・repair・remap・両方）

```
TestContext Messages:
# variant 0: base (JIT warm-up, ignore)
## stand (seeds 1,2,3, 12 s)  frame total: mean 3.32 p99 16.11 max 27.24 ms | solve sum per frame: mean 1.027 p99 2.807 max 5.272 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.089 | 2.113 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.044 | 0.070 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.061 | 0.095 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.020 | 2.041 |
| 6 miss: negative in warm solution (same contacts) | 114 | 0.4% | 7.9 | 10 | 0.022 | 0.392 |
Locomotion slot per frame: mean 1.419 p99 5.360 max 10.145 ms
NNLS iterations per frame: mean 1.3 p99 66 p99.9 138 max 138
Locomotion slot allocations per frame: mean 75.3 KB (whole frame 122.8 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 2.05 max 10.71 ms
Locomotion > 2.5 ms: 114 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 114; with solve sum > 1.2 ms: 87; with any non-hit solve: 7
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.50 p99 4.52 max 11.57 ms | solve sum per frame: mean 0.840 p99 2.208 max 4.088 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15081 | 95.2% | 0.1 | 21 | 0.070 | 2.044 |
| 3 no-hint: variable count changed | 378 | 2.4% | 18.5 | 65 | 0.067 | 2.844 |
| 5 miss: contact set changed (same count) | 45 | 0.3% | 10.1 | 12 | 0.030 | 0.036 |
| 6 miss: negative in warm solution (same contacts) | 330 | 2.1% | 37.5 | 64 | 0.170 | 2.285 |
### PairFootDrive (per foot): 30276 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29316 | 96.8% | 0.1 | 14 | 0.017 | 2.033 |
| 3 no-hint: variable count changed | 261 | 0.9% | 15.8 | 32 | 0.022 | 0.063 |
| 6 miss: negative in warm solution (same contacts) | 699 | 2.3% | 16.4 | 32 | 0.033 | 1.861 |
Locomotion slot per frame: mean 1.089 p99 2.656 max 10.096 ms
NNLS iterations per frame: mean 19.4 p99 240 p99.9 432 max 432
Locomotion slot allocations per frame: mean 72.0 KB (whole frame 119.1 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.52 max 3.98 ms
Locomotion > 2.5 ms: 25 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 25; with solve sum > 1.2 ms: 19; with any non-hit solve: 11
## left (seeds 1,2,3, 12 s)  frame total: mean 2.55 p99 4.61 max 6.44 ms | solve sum per frame: mean 0.900 p99 2.496 max 3.719 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15306 | 96.7% | 0.1 | 19 | 0.077 | 2.018 |
| 3 no-hint: variable count changed | 318 | 2.0% | 16.8 | 59 | 0.057 | 1.601 |
| 5 miss: contact set changed (same count) | 6 | 0.0% | 11.5 | 12 | 0.031 | 0.042 |
| 6 miss: negative in warm solution (same contacts) | 204 | 1.3% | 37.6 | 63 | 0.201 | 2.280 |
### PairFootDrive (per foot): 30612 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29916 | 97.7% | 0.1 | 18 | 0.017 | 2.032 |
| 3 no-hint: variable count changed | 270 | 0.9% | 14.0 | 32 | 0.019 | 0.052 |
| 6 miss: negative in warm solution (same contacts) | 426 | 1.4% | 16.6 | 32 | 0.030 | 0.068 |
Locomotion slot per frame: mean 1.149 p99 2.891 max 4.799 ms
NNLS iterations per frame: mean 14.0 p99 253 p99.9 512 max 512
Locomotion slot allocations per frame: mean 73.7 KB (whole frame 120.8 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.56 max 3.89 ms
Locomotion > 2.5 ms: 32 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 32; with solve sum > 1.2 ms: 26; with any non-hit solve: 7
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.29 p99 6.53 max 107.87 ms | solve sum per frame: mean 0.213 p99 1.240 max 2.476 ms
### StanceSplit: 15858 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 12519 | 78.9% | 0.4 | 43 | 0.040 | 0.633 |
| 3 no-hint: variable count changed | 1632 | 10.3% | 12.2 | 64 | 0.034 | 0.307 |
| 4 no-hint: empty passive set | 66 | 0.4% | 0.0 | 1 | 0.002 | 0.011 |
| 5 miss: contact set changed (same count) | 20 | 0.1% | 9.2 | 30 | 0.024 | 0.084 |
| 6 miss: negative in warm solution (same contacts) | 1621 | 10.2% | 25.6 | 65 | 0.104 | 2.075 |
### PairFootDrive (per foot): 25975 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 21351 | 82.2% | 0.3 | 24 | 0.013 | 1.768 |
| 3 no-hint: variable count changed | 1438 | 5.5% | 12.0 | 33 | 0.017 | 0.792 |
| 6 miss: negative in warm solution (same contacts) | 3186 | 12.3% | 15.2 | 33 | 0.025 | 0.076 |
Locomotion slot per frame: mean 0.338 p99 1.713 max 5.519 ms
NNLS iterations per frame: mean 26.8 p99 266 p99.9 470 max 548
Locomotion slot allocations per frame: mean 28.0 KB (whole frame 78.6 KB)
GC0 frames: 19 of 5220; pause per such frame: mean 1.78 max 4.87 ms
Locomotion > 2.5 ms: 11 of 5220 frames; with GC0 >= 1: 1; in the first 3 s (JIT warm-up): 5; with solve sum > 1.2 ms: 3; with any non-hit solve: 5
# variant 1: base
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.71 p99 4.62 max 8.57 ms | solve sum per frame: mean 0.977 p99 2.866 max 4.669 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.086 | 2.097 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.037 | 0.048 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.056 | 0.076 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.018 | 1.876 |
| 6 miss: negative in warm solution (same contacts) | 114 | 0.4% | 7.9 | 10 | 0.015 | 0.020 |
Locomotion slot per frame: mean 1.247 p99 3.189 max 5.905 ms
NNLS iterations per frame: mean 1.3 p99 66 p99.9 138 max 138
Locomotion slot allocations per frame: mean 75.2 KB (whole frame 122.4 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.67 max 4.69 ms
Locomotion > 2.5 ms: 78 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 78; with solve sum > 1.2 ms: 60; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.41 p99 3.07 max 6.54 ms | solve sum per frame: mean 0.814 p99 1.361 max 2.187 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15081 | 95.2% | 0.1 | 21 | 0.068 | 0.893 |
| 3 no-hint: variable count changed | 378 | 2.4% | 18.5 | 65 | 0.054 | 0.338 |
| 5 miss: contact set changed (same count) | 45 | 0.3% | 10.1 | 12 | 0.030 | 0.033 |
| 6 miss: negative in warm solution (same contacts) | 330 | 2.1% | 37.5 | 64 | 0.163 | 0.397 |
### PairFootDrive (per foot): 30276 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29316 | 96.8% | 0.1 | 14 | 0.016 | 0.102 |
| 3 no-hint: variable count changed | 261 | 0.9% | 15.8 | 32 | 0.022 | 0.063 |
| 6 miss: negative in warm solution (same contacts) | 699 | 2.3% | 16.4 | 32 | 0.029 | 0.069 |
Locomotion slot per frame: mean 1.053 p99 1.639 max 5.113 ms
NNLS iterations per frame: mean 19.4 p99 240 p99.9 432 max 432
Locomotion slot allocations per frame: mean 72.0 KB (whole frame 119.1 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.49 max 3.97 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.48 p99 4.32 max 6.40 ms | solve sum per frame: mean 0.877 p99 1.964 max 2.932 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15306 | 96.7% | 0.1 | 19 | 0.076 | 2.095 |
| 3 no-hint: variable count changed | 318 | 2.0% | 16.8 | 59 | 0.052 | 0.273 |
| 5 miss: contact set changed (same count) | 6 | 0.0% | 11.5 | 12 | 0.030 | 0.041 |
| 6 miss: negative in warm solution (same contacts) | 204 | 1.3% | 37.6 | 63 | 0.170 | 0.401 |
### PairFootDrive (per foot): 30612 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29916 | 97.7% | 0.1 | 18 | 0.017 | 2.031 |
| 3 no-hint: variable count changed | 270 | 0.9% | 14.0 | 32 | 0.019 | 0.056 |
| 6 miss: negative in warm solution (same contacts) | 426 | 1.4% | 16.6 | 32 | 0.029 | 0.079 |
Locomotion slot per frame: mean 1.120 p99 2.375 max 4.679 ms
NNLS iterations per frame: mean 14.0 p99 253 p99.9 512 max 512
Locomotion slot allocations per frame: mean 73.7 KB (whole frame 120.8 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.51 max 3.49 ms
Locomotion > 2.5 ms: 16 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 16; with solve sum > 1.2 ms: 12; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.15 p99 5.49 max 88.22 ms | solve sum per frame: mean 0.213 p99 1.241 max 2.596 ms
### StanceSplit: 15858 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 12519 | 78.9% | 0.4 | 43 | 0.040 | 1.897 |
| 3 no-hint: variable count changed | 1632 | 10.3% | 12.2 | 64 | 0.033 | 0.305 |
| 4 no-hint: empty passive set | 66 | 0.4% | 0.0 | 1 | 0.002 | 0.011 |
| 5 miss: contact set changed (same count) | 20 | 0.1% | 9.2 | 30 | 0.024 | 0.083 |
| 6 miss: negative in warm solution (same contacts) | 1621 | 10.2% | 25.6 | 65 | 0.104 | 2.094 |
### PairFootDrive (per foot): 25975 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 21351 | 82.2% | 0.3 | 24 | 0.013 | 2.020 |
| 3 no-hint: variable count changed | 1438 | 5.5% | 12.0 | 33 | 0.016 | 0.093 |
| 6 miss: negative in warm solution (same contacts) | 3186 | 12.3% | 15.2 | 33 | 0.026 | 1.400 |
Locomotion slot per frame: mean 0.333 p99 1.573 max 4.878 ms
NNLS iterations per frame: mean 26.8 p99 266 p99.9 470 max 548
Locomotion slot allocations per frame: mean 28.0 KB (whole frame 78.0 KB)
GC0 frames: 19 of 5220; pause per such frame: mean 1.60 max 4.28 ms
Locomotion > 2.5 ms: 7 of 5220 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 7; with solve sum > 1.2 ms: 4; with any non-hit solve: 7
# variant 2: WarmStartRepair=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.48 p99 2.59 max 6.98 ms | solve sum per frame: mean 0.895 p99 0.929 max 1.133 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.078 | 0.154 |
| 1b repaired (dropped negatives, kept the rest) | 18 | 0.1% | 2.7 | 4 | 0.110 | 0.261 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.037 | 0.047 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.017 | 0.097 |
| 1b repaired (dropped negatives, kept the rest) | 114 | 0.4% | 1.6 | 8 | 0.015 | 0.041 |
Locomotion slot per frame: mean 1.134 p99 1.193 max 5.526 ms
NNLS iterations per frame: mean 0.8 p99 45 p99.9 96 max 96
Locomotion slot allocations per frame: mean 75.2 KB (whole frame 122.4 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.45 max 4.34 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.40 p99 2.91 max 6.11 ms | solve sum per frame: mean 0.818 p99 0.952 max 2.118 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15135 | 95.6% | 0.1 | 14 | 0.072 | 0.132 |
| 1b repaired (dropped negatives, kept the rest) | 147 | 0.9% | 2.8 | 19 | 0.075 | 0.813 |
| 3 no-hint: variable count changed | 552 | 3.5% | 11.7 | 64 | 0.035 | 0.286 |
### PairFootDrive (per foot): 30537 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29277 | 95.9% | 0.1 | 10 | 0.016 | 0.072 |
| 1b repaired (dropped negatives, kept the rest) | 861 | 2.8% | 2.7 | 27 | 0.013 | 0.088 |
| 3 no-hint: variable count changed | 399 | 1.3% | 11.3 | 33 | 0.015 | 0.052 |
Locomotion slot per frame: mean 1.054 p99 1.220 max 4.370 ms
NNLS iterations per frame: mean 8.5 p99 141 p99.9 186 max 186
Locomotion slot allocations per frame: mean 74.0 KB (whole frame 121.1 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.44 max 3.53 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.43 p99 2.84 max 6.38 ms | solve sum per frame: mean 0.852 p99 1.070 max 2.100 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15297 | 96.6% | 0.1 | 18 | 0.074 | 0.171 |
| 1b repaired (dropped negatives, kept the rest) | 234 | 1.5% | 1.2 | 18 | 0.091 | 0.657 |
| 3 no-hint: variable count changed | 303 | 1.9% | 16.8 | 59 | 0.052 | 0.242 |
### PairFootDrive (per foot): 30618 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29886 | 97.6% | 0.1 | 15 | 0.017 | 0.071 |
| 1b repaired (dropped negatives, kept the rest) | 474 | 1.5% | 1.6 | 15 | 0.020 | 0.086 |
| 3 no-hint: variable count changed | 258 | 0.8% | 14.1 | 32 | 0.019 | 0.056 |
Locomotion slot per frame: mean 1.086 p99 1.365 max 5.016 ms
NNLS iterations per frame: mean 6.8 p99 146 p99.9 366 max 366
Locomotion slot allocations per frame: mean 74.4 KB (whole frame 121.5 KB)
GC0 frames: 11 of 1980; pause per such frame: mean 1.61 max 3.84 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.60 p99 5.66 max 85.24 ms | solve sum per frame: mean 0.189 p99 0.931 max 2.039 ms
### StanceSplit: 16931 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 12824 | 75.7% | 0.4 | 22 | 0.036 | 0.139 |
| 1b repaired (dropped negatives, kept the rest) | 1966 | 11.6% | 0.9 | 53 | 0.056 | 0.820 |
| 3 no-hint: variable count changed | 2014 | 11.9% | 12.2 | 66 | 0.034 | 0.291 |
| 4 no-hint: empty passive set | 118 | 0.7% | 0.0 | 1 | 0.006 | 0.021 |
| 5 miss: contact set changed (same count) | 2 | 0.0% | 0.0 | 0 | 0.008 | 0.010 |
| 6 miss: negative in warm solution (same contacts) | 7 | 0.0% | 0.0 | 0 | 0.006 | 0.011 |
### PairFootDrive (per foot): 27128 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 21478 | 79.2% | 0.3 | 19 | 0.012 | 0.072 |
| 1b repaired (dropped negatives, kept the rest) | 3809 | 14.0% | 1.6 | 31 | 0.015 | 0.085 |
| 3 no-hint: variable count changed | 1841 | 6.8% | 11.9 | 33 | 0.016 | 0.064 |
Locomotion slot per frame: mean 0.314 p99 1.214 max 4.202 ms
NNLS iterations per frame: mean 12.9 p99 133 p99.9 243 max 507
Locomotion slot allocations per frame: mean 29.4 KB (whole frame 93.9 KB)
GC0 frames: 23 of 5220; pause per such frame: mean 1.46 max 3.54 ms
Locomotion > 2.5 ms: 4 of 5220 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 2
# variant 3: WarmStartRemap=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.47 p99 3.01 max 6.13 ms | solve sum per frame: mean 0.899 p99 0.946 max 2.639 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15810 | 99.8% | 0.0 | 20 | 0.079 | 1.582 |
| 5 miss: contact set changed (same count) | 6 | 0.0% | 10.0 | 10 | 0.046 | 0.049 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.055 | 0.074 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31557 | 99.6% | 0.0 | 8 | 0.017 | 0.069 |
| 6 miss: negative in warm solution (same contacts) | 111 | 0.4% | 7.9 | 10 | 0.015 | 0.025 |
Locomotion slot per frame: mean 1.139 p99 1.206 max 4.754 ms
NNLS iterations per frame: mean 1.1 p99 55 p99.9 135 max 135
Locomotion slot allocations per frame: mean 75.2 KB (whole frame 122.4 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.46 max 3.58 ms
Locomotion > 2.5 ms: 9 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 9; with solve sum > 1.2 ms: 4; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.38 p99 2.98 max 5.98 ms | solve sum per frame: mean 0.804 p99 1.226 max 2.327 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15414 | 97.3% | 0.2 | 21 | 0.067 | 0.456 |
| 5 miss: contact set changed (same count) | 72 | 0.5% | 17.6 | 57 | 0.050 | 0.280 |
| 6 miss: negative in warm solution (same contacts) | 348 | 2.2% | 36.9 | 64 | 0.158 | 0.414 |
### PairFootDrive (per foot): 30276 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29493 | 97.4% | 0.1 | 16 | 0.016 | 0.075 |
| 6 miss: negative in warm solution (same contacts) | 783 | 2.6% | 16.5 | 33 | 0.028 | 0.070 |
Locomotion slot per frame: mean 1.038 p99 1.614 max 4.577 ms
NNLS iterations per frame: mean 15.9 p99 213 p99.9 495 max 495
Locomotion slot allocations per frame: mean 72.0 KB (whole frame 119.1 KB)
GC0 frames: 11 of 1980; pause per such frame: mean 1.50 max 3.46 ms
Locomotion > 2.5 ms: 9 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 9; with solve sum > 1.2 ms: 6; with any non-hit solve: 6
## left (seeds 1,2,3, 12 s)  frame total: mean 2.43 p99 3.26 max 6.29 ms | solve sum per frame: mean 0.855 p99 1.391 max 2.081 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15609 | 98.6% | 0.2 | 21 | 0.073 | 0.119 |
| 5 miss: contact set changed (same count) | 24 | 0.2% | 18.0 | 35 | 0.057 | 0.135 |
| 6 miss: negative in warm solution (same contacts) | 201 | 1.3% | 38.0 | 63 | 0.173 | 0.417 |
### PairFootDrive (per foot): 30612 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 30135 | 98.4% | 0.1 | 22 | 0.017 | 0.039 |
| 6 miss: negative in warm solution (same contacts) | 477 | 1.6% | 16.6 | 32 | 0.029 | 0.067 |
Locomotion slot per frame: mean 1.092 p99 1.892 max 4.911 ms
NNLS iterations per frame: mean 10.6 p99 245 p99.9 541 max 541
Locomotion slot allocations per frame: mean 73.7 KB (whole frame 120.9 KB)
GC0 frames: 11 of 1980; pause per such frame: mean 1.55 max 3.74 ms
Locomotion > 2.5 ms: 4 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 4; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.32 p99 5.34 max 99.88 ms | solve sum per frame: mean 0.187 p99 1.024 max 2.405 ms
### StanceSplit: 13549 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 11752 | 86.7% | 0.6 | 38 | 0.041 | 0.374 |
| 4 no-hint: empty passive set | 58 | 0.4% | 0.8 | 8 | 0.008 | 0.017 |
| 5 miss: contact set changed (same count) | 264 | 1.9% | 13.3 | 60 | 0.038 | 0.265 |
| 6 miss: negative in warm solution (same contacts) | 1475 | 10.9% | 26.9 | 65 | 0.108 | 0.394 |
### PairFootDrive (per foot): 22292 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 19043 | 85.4% | 0.4 | 31 | 0.013 | 0.062 |
| 4 no-hint: empty passive set | 13 | 0.1% | 7.5 | 15 | 0.010 | 0.019 |
| 6 miss: negative in warm solution (same contacts) | 3236 | 14.5% | 15.0 | 33 | 0.024 | 0.072 |
Locomotion slot per frame: mean 0.324 p99 1.396 max 5.373 ms
NNLS iterations per frame: mean 20.4 p99 224 p99.9 419 max 558
Locomotion slot allocations per frame: mean 27.3 KB (whole frame 104.3 KB)
GC0 frames: 25 of 5220; pause per such frame: mean 1.76 max 5.09 ms
Locomotion > 2.5 ms: 5 of 5220 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 5; with solve sum > 1.2 ms: 2; with any non-hit solve: 5
# variant 4: WarmStartRepair=true,WarmStartRemap=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.52 p99 2.63 max 6.11 ms | solve sum per frame: mean 0.895 p99 0.918 max 1.135 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15810 | 99.8% | 0.0 | 20 | 0.078 | 0.096 |
| 1b repaired (dropped negatives, kept the rest) | 24 | 0.2% | 2.5 | 4 | 0.094 | 0.255 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31539 | 99.6% | 0.0 | 11 | 0.017 | 0.097 |
| 1b repaired (dropped negatives, kept the rest) | 129 | 0.4% | 1.1 | 8 | 0.014 | 0.038 |
Locomotion slot per frame: mean 1.138 p99 1.193 max 4.655 ms
NNLS iterations per frame: mean 0.7 p99 41 p99.9 99 max 99
Locomotion slot allocations per frame: mean 76.1 KB (whole frame 123.3 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.34 max 3.48 ms
Locomotion > 2.5 ms: 4 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 4; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.39 p99 2.96 max 6.01 ms | solve sum per frame: mean 0.798 p99 1.003 max 1.924 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15336 | 96.9% | 0.2 | 33 | 0.068 | 0.146 |
| 1b repaired (dropped negatives, kept the rest) | 498 | 3.1% | 1.5 | 27 | 0.072 | 0.807 |
### PairFootDrive (per foot): 30258 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29223 | 96.6% | 0.1 | 22 | 0.016 | 0.035 |
| 1b repaired (dropped negatives, kept the rest) | 1035 | 3.4% | 2.2 | 27 | 0.016 | 0.086 |
Locomotion slot per frame: mean 1.031 p99 1.333 max 4.557 ms
NNLS iterations per frame: mean 4.2 p99 69 p99.9 88 max 88
Locomotion slot allocations per frame: mean 71.9 KB (whole frame 118.9 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.48 max 3.57 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.42 p99 2.82 max 5.66 ms | solve sum per frame: mean 0.825 p99 0.989 max 2.087 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15579 | 98.4% | 0.2 | 21 | 0.072 | 0.127 |
| 1b repaired (dropped negatives, kept the rest) | 255 | 1.6% | 1.7 | 19 | 0.092 | 0.658 |
### PairFootDrive (per foot): 30615 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 30117 | 98.4% | 0.1 | 20 | 0.016 | 0.044 |
| 1b repaired (dropped negatives, kept the rest) | 498 | 1.6% | 1.9 | 16 | 0.020 | 0.086 |
Locomotion slot per frame: mean 1.058 p99 1.313 max 4.286 ms
NNLS iterations per frame: mean 3.2 p99 63 p99.9 115 max 115
Locomotion slot allocations per frame: mean 73.8 KB (whole frame 120.8 KB)
GC0 frames: 12 of 1980; pause per such frame: mean 1.28 max 3.41 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 1.81 p99 5.09 max 80.60 ms | solve sum per frame: mean 0.091 p99 0.850 max 1.777 ms
### StanceSplit: 8776 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 7271 | 82.9% | 0.6 | 32 | 0.032 | 0.170 |
| 1b repaired (dropped negatives, kept the rest) | 1345 | 15.3% | 1.2 | 54 | 0.053 | 0.711 |
| 4 no-hint: empty passive set | 126 | 1.4% | 0.4 | 8 | 0.007 | 0.027 |
| 5 miss: contact set changed (same count) | 3 | 0.0% | 0.7 | 2 | 0.008 | 0.019 |
| 6 miss: negative in warm solution (same contacts) | 31 | 0.4% | 0.0 | 1 | 0.002 | 0.016 |
### PairFootDrive (per foot): 13947 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 11410 | 81.8% | 0.5 | 25 | 0.012 | 0.041 |
| 1b repaired (dropped negatives, kept the rest) | 2534 | 18.2% | 2.0 | 28 | 0.015 | 0.087 |
| 4 no-hint: empty passive set | 3 | 0.0% | 6.0 | 8 | 0.007 | 0.010 |
Locomotion slot per frame: mean 0.185 p99 1.147 max 2.569 ms
NNLS iterations per frame: mean 3.2 p99 54 p99.9 101 max 207
Locomotion slot allocations per frame: mean 18.1 KB (whole frame 69.4 KB)
GC0 frames: 18 of 5220; pause per such frame: mean 1.64 max 4.23 ms
Locomotion > 2.5 ms: 1 of 5220 frames; with GC0 >= 1: 1; in the first 3 s (JIT warm-up): 0; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
```

## 取り込む前（時間が静かだった回。変種は同じ）

```
TestContext Messages:
# variant 0: base (JIT warm-up, ignore)
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.89 p99 12.20 max 22.56 ms | solve sum per frame: mean 0.910 p99 1.230 max 1.284 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.079 | 0.203 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.044 | 0.068 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.062 | 0.095 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.017 | 0.039 |
| 6 miss: negative in warm solution (same contacts) | 114 | 0.4% | 7.9 | 10 | 0.019 | 0.027 |
Locomotion slot per frame: mean 1.257 p99 4.503 max 12.386 ms
Locomotion > 2.5 ms: 45 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 45; with solve sum > 1.2 ms: 23; with any non-hit solve: 7
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.42 p99 2.98 max 11.06 ms | solve sum per frame: mean 0.812 p99 1.168 max 1.546 ms
### StanceSplit: 15819 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 14853 | 93.9% | 0.1 | 19 | 0.069 | 0.182 |
| 3 no-hint: variable count changed | 516 | 3.3% | 18.4 | 62 | 0.051 | 0.322 |
| 5 miss: contact set changed (same count) | 51 | 0.3% | 10.3 | 12 | 0.030 | 0.035 |
| 6 miss: negative in warm solution (same contacts) | 399 | 2.5% | 33.5 | 65 | 0.134 | 0.412 |
### PairFootDrive (per foot): 29943 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 28674 | 95.8% | 0.1 | 15 | 0.016 | 0.088 |
| 3 no-hint: variable count changed | 324 | 1.1% | 15.3 | 33 | 0.020 | 0.055 |
| 6 miss: negative in warm solution (same contacts) | 945 | 3.2% | 14.8 | 32 | 0.025 | 0.071 |
Locomotion slot per frame: mean 1.053 p99 1.427 max 9.586 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 2
## left (seeds 1,2,3, 12 s)  frame total: mean 3.09 p99 9.40 max 18.70 ms | solve sum per frame: mean 1.055 p99 4.933 max 10.580 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15054 | 95.1% | 0.1 | 10 | 0.090 | 7.682 |
| 3 no-hint: variable count changed | 432 | 2.7% | 17.2 | 54 | 0.067 | 2.272 |
| 5 miss: contact set changed (same count) | 12 | 0.1% | 11.8 | 12 | 0.036 | 0.041 |
| 6 miss: negative in warm solution (same contacts) | 336 | 2.1% | 30.4 | 63 | 0.211 | 3.853 |
### PairFootDrive (per foot): 30240 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29226 | 96.6% | 0.1 | 17 | 0.021 | 5.101 |
| 3 no-hint: variable count changed | 348 | 1.2% | 12.4 | 33 | 0.017 | 0.056 |
| 6 miss: negative in warm solution (same contacts) | 666 | 2.2% | 14.8 | 33 | 0.028 | 2.040 |
Locomotion slot per frame: mean 1.367 p99 5.775 max 13.192 ms
Locomotion > 2.5 ms: 174 of 1980 frames; with GC0 >= 1: 5; in the first 3 s (JIT warm-up): 174; with solve sum > 1.2 ms: 139; with any non-hit solve: 43
## bout (seeds 1,2,3, 30 s)  frame total: mean 3.00 p99 12.86 max 146.48 ms | solve sum per frame: mean 0.065 p99 0.827 max 3.142 ms
### StanceSplit: 6409 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 4404 | 68.7% | 0.6 | 27 | 0.027 | 2.216 |
| 3 no-hint: variable count changed | 1108 | 17.3% | 9.1 | 64 | 0.030 | 1.909 |
| 4 no-hint: empty passive set | 173 | 2.7% | 0.0 | 1 | 0.009 | 0.033 |
| 5 miss: contact set changed (same count) | 24 | 0.4% | 8.3 | 22 | 0.070 | 1.110 |
| 6 miss: negative in warm solution (same contacts) | 700 | 10.9% | 17.7 | 64 | 0.078 | 1.923 |
### PairFootDrive (per foot): 9668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 7030 | 72.7% | 0.5 | 23 | 0.011 | 2.423 |
| 3 no-hint: variable count changed | 940 | 9.7% | 10.5 | 32 | 0.014 | 0.053 |
| 6 miss: negative in warm solution (same contacts) | 1698 | 17.6% | 12.5 | 33 | 0.023 | 2.028 |
Locomotion slot per frame: mean 0.184 p99 1.544 max 6.279 ms
Locomotion > 2.5 ms: 21 of 5220 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 12; with solve sum > 1.2 ms: 6; with any non-hit solve: 11
# variant 1: base
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.46 p99 2.58 max 6.96 ms | solve sum per frame: mean 0.897 p99 0.955 max 1.006 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.078 | 0.136 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.039 | 0.082 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.055 | 0.073 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.017 | 0.086 |
| 6 miss: negative in warm solution (same contacts) | 114 | 0.4% | 7.9 | 10 | 0.015 | 0.017 |
Locomotion slot per frame: mean 1.138 p99 1.209 max 5.468 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 1
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.38 p99 2.94 max 6.33 ms | solve sum per frame: mean 0.799 p99 1.151 max 1.551 ms
### StanceSplit: 15819 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 14853 | 93.9% | 0.1 | 19 | 0.068 | 0.146 |
| 3 no-hint: variable count changed | 516 | 3.3% | 18.4 | 62 | 0.051 | 0.323 |
| 5 miss: contact set changed (same count) | 51 | 0.3% | 10.3 | 12 | 0.030 | 0.038 |
| 6 miss: negative in warm solution (same contacts) | 399 | 2.5% | 33.5 | 65 | 0.133 | 0.417 |
### PairFootDrive (per foot): 29943 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 28674 | 95.8% | 0.1 | 15 | 0.016 | 0.062 |
| 3 no-hint: variable count changed | 324 | 1.1% | 15.3 | 33 | 0.019 | 0.055 |
| 6 miss: negative in warm solution (same contacts) | 945 | 3.2% | 14.8 | 32 | 0.024 | 0.082 |
Locomotion slot per frame: mean 1.035 p99 1.416 max 4.834 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 1
## left (seeds 1,2,3, 12 s)  frame total: mean 2.43 p99 2.99 max 6.94 ms | solve sum per frame: mean 0.818 p99 1.183 max 1.660 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15054 | 95.1% | 0.1 | 10 | 0.070 | 0.138 |
| 3 no-hint: variable count changed | 432 | 2.7% | 17.2 | 54 | 0.050 | 0.278 |
| 5 miss: contact set changed (same count) | 12 | 0.1% | 11.8 | 12 | 0.034 | 0.041 |
| 6 miss: negative in warm solution (same contacts) | 336 | 2.1% | 30.4 | 63 | 0.124 | 0.376 |
### PairFootDrive (per foot): 30240 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29226 | 96.6% | 0.1 | 17 | 0.016 | 0.066 |
| 3 no-hint: variable count changed | 348 | 1.2% | 12.4 | 33 | 0.016 | 0.059 |
| 6 miss: negative in warm solution (same contacts) | 666 | 2.2% | 14.8 | 33 | 0.024 | 0.072 |
Locomotion slot per frame: mean 1.060 p99 1.550 max 5.410 ms
Locomotion > 2.5 ms: 4 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 4; with solve sum > 1.2 ms: 2; with any non-hit solve: 3
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.32 p99 5.83 max 91.81 ms | solve sum per frame: mean 0.061 p99 0.749 max 1.582 ms
### StanceSplit: 6409 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 4404 | 68.7% | 0.6 | 27 | 0.026 | 0.131 |
| 3 no-hint: variable count changed | 1108 | 17.3% | 9.1 | 64 | 0.028 | 0.319 |
| 4 no-hint: empty passive set | 173 | 2.7% | 0.0 | 1 | 0.009 | 0.033 |
| 5 miss: contact set changed (same count) | 24 | 0.4% | 8.3 | 22 | 0.025 | 0.044 |
| 6 miss: negative in warm solution (same contacts) | 700 | 10.9% | 17.7 | 64 | 0.072 | 0.399 |
### PairFootDrive (per foot): 9668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 7030 | 72.7% | 0.5 | 23 | 0.010 | 0.042 |
| 3 no-hint: variable count changed | 940 | 9.7% | 10.5 | 32 | 0.014 | 0.053 |
| 6 miss: negative in warm solution (same contacts) | 1698 | 17.6% | 12.5 | 33 | 0.020 | 0.127 |
Locomotion slot per frame: mean 0.168 p99 1.207 max 2.966 ms
Locomotion > 2.5 ms: 3 of 5220 frames; with GC0 >= 1: 1; in the first 3 s (JIT warm-up): 0; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
# variant 2: WarmStartRepair=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.46 p99 2.55 max 6.13 ms | solve sum per frame: mean 0.897 p99 0.935 max 1.222 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15780 | 99.7% | 0.0 | 20 | 0.078 | 0.146 |
| 1b repaired (dropped negatives, kept the rest) | 18 | 0.1% | 2.7 | 4 | 0.109 | 0.252 |
| 3 no-hint: variable count changed | 36 | 0.2% | 10.8 | 12 | 0.038 | 0.048 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31554 | 99.6% | 0.0 | 8 | 0.017 | 0.326 |
| 1b repaired (dropped negatives, kept the rest) | 114 | 0.4% | 1.6 | 8 | 0.015 | 0.041 |
Locomotion slot per frame: mean 1.140 p99 1.191 max 4.752 ms
Locomotion > 2.5 ms: 4 of 1980 frames; with GC0 >= 1: 4; in the first 3 s (JIT warm-up): 4; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.33 p99 3.01 max 6.13 ms | solve sum per frame: mean 0.763 p99 1.234 max 1.922 ms
### StanceSplit: 15831 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 14718 | 93.0% | 0.1 | 14 | 0.066 | 0.145 |
| 1b repaired (dropped negatives, kept the rest) | 453 | 2.9% | 1.2 | 20 | 0.075 | 0.786 |
| 3 no-hint: variable count changed | 660 | 4.2% | 18.2 | 63 | 0.050 | 0.325 |
### PairFootDrive (per foot): 29850 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 28413 | 95.2% | 0.1 | 15 | 0.016 | 0.053 |
| 1b repaired (dropped negatives, kept the rest) | 1008 | 3.4% | 1.4 | 15 | 0.014 | 0.130 |
| 3 no-hint: variable count changed | 429 | 1.4% | 14.4 | 32 | 0.018 | 0.059 |
Locomotion slot per frame: mean 0.997 p99 1.613 max 4.758 ms
Locomotion > 2.5 ms: 5 of 1980 frames; with GC0 >= 1: 5; in the first 3 s (JIT warm-up): 5; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.37 p99 2.78 max 6.22 ms | solve sum per frame: mean 0.796 p99 0.980 max 2.357 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15036 | 95.0% | 0.1 | 10 | 0.069 | 0.205 |
| 1b repaired (dropped negatives, kept the rest) | 387 | 2.4% | 1.5 | 19 | 0.071 | 0.826 |
| 3 no-hint: variable count changed | 411 | 2.6% | 17.3 | 53 | 0.050 | 0.229 |
### PairFootDrive (per foot): 30228 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29211 | 96.6% | 0.1 | 17 | 0.016 | 0.063 |
| 1b repaired (dropped negatives, kept the rest) | 675 | 2.2% | 2.0 | 26 | 0.017 | 0.085 |
| 3 no-hint: variable count changed | 342 | 1.1% | 12.4 | 33 | 0.016 | 0.053 |
Locomotion slot per frame: mean 1.029 p99 1.261 max 4.728 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 1; with any non-hit solve: 1
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.08 p99 6.08 max 88.64 ms | solve sum per frame: mean 0.137 p99 0.911 max 1.909 ms
### StanceSplit: 11982 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 8544 | 71.3% | 0.5 | 28 | 0.037 | 0.147 |
| 1b repaired (dropped negatives, kept the rest) | 1592 | 13.3% | 1.0 | 44 | 0.059 | 0.819 |
| 3 no-hint: variable count changed | 1752 | 14.6% | 12.0 | 64 | 0.036 | 0.316 |
| 4 no-hint: empty passive set | 86 | 0.7% | 0.1 | 4 | 0.011 | 0.039 |
| 5 miss: contact set changed (same count) | 3 | 0.0% | 3.3 | 4 | 0.025 | 0.036 |
| 6 miss: negative in warm solution (same contacts) | 5 | 0.0% | 1.2 | 4 | 0.014 | 0.028 |
### PairFootDrive (per foot): 18981 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 14272 | 75.2% | 0.4 | 20 | 0.012 | 0.059 |
| 1b repaired (dropped negatives, kept the rest) | 3206 | 16.9% | 1.6 | 30 | 0.015 | 0.086 |
| 3 no-hint: variable count changed | 1503 | 7.9% | 11.7 | 33 | 0.016 | 0.058 |
Locomotion slot per frame: mean 0.246 p99 1.212 max 5.751 ms
Locomotion > 2.5 ms: 3 of 5220 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 1
# variant 3: WarmStartRemap=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.46 p99 2.52 max 6.00 ms | solve sum per frame: mean 0.896 p99 0.927 max 0.974 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15810 | 99.8% | 0.0 | 20 | 0.078 | 0.135 |
| 5 miss: contact set changed (same count) | 6 | 0.0% | 10.0 | 10 | 0.046 | 0.050 |
| 6 miss: negative in warm solution (same contacts) | 18 | 0.1% | 13.3 | 16 | 0.055 | 0.078 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31557 | 99.6% | 0.0 | 8 | 0.017 | 0.080 |
| 6 miss: negative in warm solution (same contacts) | 111 | 0.4% | 7.9 | 10 | 0.015 | 0.017 |
Locomotion slot per frame: mean 1.135 p99 1.182 max 4.615 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.39 p99 3.03 max 6.77 ms | solve sum per frame: mean 0.803 p99 1.217 max 1.530 ms
### StanceSplit: 15822 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15285 | 96.6% | 0.2 | 22 | 0.067 | 0.394 |
| 4 no-hint: empty passive set | 6 | 0.0% | 15.5 | 22 | 0.023 | 0.039 |
| 5 miss: contact set changed (same count) | 93 | 0.6% | 16.9 | 56 | 0.044 | 0.217 |
| 6 miss: negative in warm solution (same contacts) | 438 | 2.8% | 33.7 | 65 | 0.137 | 0.412 |
### PairFootDrive (per foot): 29907 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 28827 | 96.4% | 0.1 | 21 | 0.016 | 0.069 |
| 6 miss: negative in warm solution (same contacts) | 1080 | 3.6% | 14.9 | 32 | 0.024 | 0.072 |
Locomotion slot per frame: mean 1.037 p99 1.544 max 4.501 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.46 p99 3.03 max 6.46 ms | solve sum per frame: mean 0.820 p99 1.183 max 1.754 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15423 | 97.4% | 0.2 | 29 | 0.070 | 0.126 |
| 4 no-hint: empty passive set | 3 | 0.0% | 8.0 | 8 | 0.034 | 0.035 |
| 5 miss: contact set changed (same count) | 66 | 0.4% | 14.8 | 37 | 0.042 | 0.090 |
| 6 miss: negative in warm solution (same contacts) | 342 | 2.2% | 30.1 | 63 | 0.127 | 0.658 |
### PairFootDrive (per foot): 30231 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29466 | 97.5% | 0.1 | 17 | 0.016 | 0.069 |
| 6 miss: negative in warm solution (same contacts) | 765 | 2.5% | 14.4 | 33 | 0.024 | 0.076 |
Locomotion slot per frame: mean 1.057 p99 1.444 max 5.002 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 2.99 p99 6.40 max 88.61 ms | solve sum per frame: mean 0.074 p99 0.872 max 1.836 ms
### StanceSplit: 6761 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 5870 | 86.8% | 0.7 | 26 | 0.032 | 0.177 |
| 4 no-hint: empty passive set | 69 | 1.0% | 0.8 | 8 | 0.008 | 0.021 |
| 5 miss: contact set changed (same count) | 198 | 2.9% | 12.0 | 50 | 0.035 | 0.219 |
| 6 miss: negative in warm solution (same contacts) | 624 | 9.2% | 22.4 | 65 | 0.086 | 0.411 |
### PairFootDrive (per foot): 10627 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 8349 | 78.6% | 0.5 | 22 | 0.012 | 0.043 |
| 4 no-hint: empty passive set | 5 | 0.0% | 11.4 | 22 | 0.014 | 0.029 |
| 6 miss: negative in warm solution (same contacts) | 2273 | 21.4% | 12.5 | 33 | 0.020 | 0.071 |
Locomotion slot per frame: mean 0.218 p99 1.503 max 5.211 ms
Locomotion > 2.5 ms: 5 of 5220 frames; with GC0 >= 1: 5; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 2
# variant 4: WarmStartRepair=true,WarmStartRemap=true
## stand (seeds 1,2,3, 12 s)  frame total: mean 2.52 p99 2.65 max 6.45 ms | solve sum per frame: mean 0.899 p99 0.926 max 1.237 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15810 | 99.8% | 0.0 | 20 | 0.078 | 0.408 |
| 1b repaired (dropped negatives, kept the rest) | 24 | 0.2% | 2.5 | 4 | 0.094 | 0.255 |
### PairFootDrive (per foot): 31668 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 31539 | 99.6% | 0.0 | 11 | 0.017 | 0.060 |
| 1b repaired (dropped negatives, kept the rest) | 129 | 0.4% | 1.1 | 8 | 0.014 | 0.037 |
Locomotion slot per frame: mean 1.140 p99 1.193 max 4.986 ms
Locomotion > 2.5 ms: 2 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 2; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
## fwd (seeds 1,2,3, 12 s)  frame total: mean 2.40 p99 2.78 max 6.04 ms | solve sum per frame: mean 0.791 p99 0.949 max 1.928 ms
### StanceSplit: 15819 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15234 | 96.3% | 0.2 | 36 | 0.068 | 0.154 |
| 1b repaired (dropped negatives, kept the rest) | 582 | 3.7% | 1.2 | 22 | 0.067 | 0.626 |
| 4 no-hint: empty passive set | 3 | 0.0% | 9.0 | 9 | 0.010 | 0.010 |
### PairFootDrive (per foot): 29937 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 28821 | 96.3% | 0.1 | 16 | 0.016 | 0.083 |
| 1b repaired (dropped negatives, kept the rest) | 1116 | 3.7% | 2.1 | 27 | 0.016 | 0.084 |
Locomotion slot per frame: mean 1.028 p99 1.200 max 4.164 ms
Locomotion > 2.5 ms: 3 of 1980 frames; with GC0 >= 1: 3; in the first 3 s (JIT warm-up): 3; with solve sum > 1.2 ms: 1; with any non-hit solve: 0
## left (seeds 1,2,3, 12 s)  frame total: mean 2.46 p99 2.71 max 6.31 ms | solve sum per frame: mean 0.811 p99 0.927 max 2.360 ms
### StanceSplit: 15834 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 15399 | 97.3% | 0.2 | 30 | 0.070 | 0.131 |
| 1b repaired (dropped negatives, kept the rest) | 432 | 2.7% | 1.7 | 23 | 0.070 | 0.830 |
| 4 no-hint: empty passive set | 3 | 0.0% | 8.0 | 8 | 0.035 | 0.035 |
### PairFootDrive (per foot): 30228 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 29448 | 97.4% | 0.1 | 17 | 0.016 | 0.072 |
| 1b repaired (dropped negatives, kept the rest) | 780 | 2.6% | 2.4 | 26 | 0.017 | 0.086 |
Locomotion slot per frame: mean 1.052 p99 1.187 max 4.831 ms
Locomotion > 2.5 ms: 5 of 1980 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 5; with solve sum > 1.2 ms: 3; with any non-hit solve: 0
## bout (seeds 1,2,3, 30 s)  frame total: mean 1.89 p99 5.42 max 87.93 ms | solve sum per frame: mean 0.070 p99 0.722 max 1.910 ms
### StanceSplit: 6282 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 5258 | 83.7% | 0.7 | 32 | 0.037 | 0.127 |
| 1b repaired (dropped negatives, kept the rest) | 937 | 14.9% | 1.2 | 43 | 0.051 | 0.686 |
| 4 no-hint: empty passive set | 83 | 1.3% | 0.4 | 6 | 0.010 | 0.017 |
| 5 miss: contact set changed (same count) | 4 | 0.1% | 1.0 | 3 | 0.009 | 0.014 |
### PairFootDrive (per foot): 9952 solves
| class | n | share | mean it | max it | mean ms | max ms |
|---|---|---|---|---|---|---|
| 1 hit | 7900 | 79.4% | 0.5 | 22 | 0.012 | 0.043 |
| 1b repaired (dropped negatives, kept the rest) | 2047 | 20.6% | 2.2 | 24 | 0.014 | 0.091 |
| 4 no-hint: empty passive set | 5 | 0.1% | 7.6 | 14 | 0.011 | 0.018 |
Locomotion slot per frame: mean 0.204 p99 1.158 max 3.495 ms
Locomotion > 2.5 ms: 2 of 5220 frames; with GC0 >= 1: 2; in the first 3 s (JIT warm-up): 1; with solve sum > 1.2 ms: 0; with any non-hit solve: 0
```

## 確保の型（`LocomotionAllocProbe`、fwd 10 秒、118 KB/フレーム）

```
Vector2[] 19.7% / Entry[Int32][] 15.6% / ContactForce[] 9.9% / Int32[] 8.2% / SolePoint[] 7.3% / ContactPoint[] 3.5% / List<Vector2> 3.5% / Func<Leg,float> 3.4% / Locomotion.ContactPoint[] 3.4% / AppendPrepend1Iterator<Leg> 3.2% / Func<Leg,bool> 3.1% / Vector3[] 2.8% …
```
