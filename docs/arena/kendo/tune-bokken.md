型ごとの差分の総当たり（versions physics 171 material 9 logic 139、的 MEN・KOTE・DO・TSUKI、相手 jin・yoandry・konrad）

点 = 狙いの的を取れば 1、別の的なら 0.3 の、相手の平均。ならし = 格子の隣も入れた平均（一点だけ当たる値を採らない）。

| 型 | Reach | Lift | Tilt | Yaw | 点 | ならし | 取った的 |
|---|---:|---:|---:|---:|---:|---:|---|
| flow-men | -0.10 | 0.0 | 0.00 | 0.25 | 1.00 | 0.33 | MEN / MEN / MEN |
| flow-men | 0.25 | 0.0 | 0.00 | 0.25 | 1.00 | 0.33 | MEN / MEN / MEN |
| flow-men | 0.25 | 0.0 | 0.25 | 0.25 | 1.00 | 0.29 | MEN / MEN / MEN |
| flow-kote | -0.10 | 0.0 | 0.00 | 0.25 | 0.43 | 0.07 | MEN / KOTE / — |
| flow-kote | 0.10 | 0.4 | 0.50 | 0.25 | 0.33 | 0.11 | — / KOTE / — |
| flow-kote | -0.10 | 0.4 | 0.50 | 0.25 | 0.33 | 0.11 | — / KOTE / — |
| flow-do | 0.25 | 0.4 | 0.50 | 0.25 | 1.00 | 0.38 | DO / DO / DO |
| flow-do | 0.10 | 0.4 | 0.50 | 0.00 | 1.00 | 0.36 | DO / DO / DO |
| flow-do | 0.10 | 0.4 | 0.50 | 0.25 | 0.67 | 0.44 | DO / — / DO |
| flow-gyaku-do | -0.10 | 0.0 | 0.25 | -0.25 | 0.67 | 0.22 | DO / DO / — |
| flow-gyaku-do | -0.10 | 0.4 | 0.25 | -0.25 | 0.67 | 0.20 | DO / DO / — |
| flow-gyaku-do | -0.10 | 0.2 | 0.25 | -0.25 | 0.67 | 0.19 | DO / DO / — |
| flow-tsuki | -0.10 | 0.4 | 0.50 | 0.00 | 0.20 | 0.02 | MEN / MEN / — |
| flow-tsuki | 0.10 | 0.4 | 0.50 | 0.25 | 0.10 | 0.02 | — / — / DO |
| flow-tsuki | -0.10 | 0.0 | 0.50 | 0.25 | 0.10 | 0.02 | DO / — / — |
| flow-katate-tsuki | -0.10 | 0.4 | 0.00 | -0.25 | 0.20 | 0.10 | KOTE / — / KOTE |
| flow-katate-tsuki | 0.10 | 0.2 | 0.00 | -0.25 | 0.20 | 0.09 | KOTE / KOTE / — |
| flow-katate-tsuki | -0.10 | 0.2 | 0.00 | -0.25 | 0.20 | 0.09 | KOTE / DO / — |
| flow-kirikaeshi | -0.10 | 0.0 | 0.00 | 0.25 | 0.30 | 0.14 | MEN / MEN / MEN |
| flow-kirikaeshi | -0.10 | 0.0 | 0.25 | 0.00 | 0.30 | 0.11 | MEN / MEN / MEN |
| flow-kirikaeshi | -0.10 | 0.2 | 0.50 | -0.25 | 0.30 | 0.08 | MEN / MEN / MEN |
| flow-kote-men | 0.25 | 0.0 | 0.50 | 0.00 | 1.00 | 0.21 | MEN / MEN / MEN |
| flow-kote-men | 0.25 | 0.2 | 0.50 | 0.00 | 1.00 | 0.20 | MEN / MEN / MEN |
| flow-kote-men | 0.10 | 0.0 | 0.25 | 0.25 | 0.67 | 0.29 | MEN / MEN / — |
| flow-men-do | -0.10 | 0.0 | 0.25 | 0.25 | 1.00 | 0.35 | MEN / MEN / MEN |
| flow-men-do | -0.10 | 0.0 | 0.50 | 0.25 | 1.00 | 0.33 | MEN / MEN / MEN |
| flow-men-do | -0.10 | 0.0 | 0.00 | 0.25 | 1.00 | 0.33 | MEN / MEN / MEN |
| flow-men-tsuki | -0.10 | 0.0 | 0.00 | 0.25 | 1.00 | 0.31 | MEN / MEN / MEN |
| flow-men-tsuki | 0.25 | 0.0 | 0.00 | 0.25 | 1.00 | 0.30 | MEN / MEN / MEN |
| flow-men-tsuki | 0.25 | 0.0 | 0.25 | 0.25 | 1.00 | 0.28 | MEN / MEN / MEN |
| flow-do-gyaku-do | 0.10 | 0.4 | 0.50 | 0.00 | 1.00 | 0.25 | DO / DO / DO |
| flow-do-gyaku-do | -0.10 | 0.4 | 0.50 | -0.25 | 0.67 | 0.35 | DO / DO / — |
| flow-do-gyaku-do | -0.10 | 0.4 | 0.50 | 0.25 | 0.67 | 0.33 | DO / — / DO |
| flow-men-do-tsuki | 0.25 | 0.0 | 0.00 | 0.25 | 1.00 | 0.30 | MEN / MEN / MEN |
| flow-men-do-tsuki | -0.10 | 0.0 | 0.00 | 0.25 | 1.00 | 0.29 | MEN / MEN / MEN |
| flow-men-do-tsuki | 0.25 | 0.0 | 0.25 | 0.25 | 1.00 | 0.26 | MEN / MEN / MEN |
| flow-hiki-do | 0.10 | 0.4 | 0.25 | 0.00 | 1.00 | 0.27 | DO / DO / DO |
| flow-hiki-do | 0.40 | 0.4 | 0.25 | 0.00 | 1.00 | 0.27 | DO / DO / DO |
| flow-hiki-do | 0.25 | 0.2 | 0.50 | 0.00 | 1.00 | 0.25 | DO / DO / DO |
