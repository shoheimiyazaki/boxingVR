# 狙いのドリル（aimlab）

技 89 本 × 狙う部位 7（頭・胸・腰・上腕・前腕・腿・すね）× 的の構え 5（ふつう・屈む・反る・高い構え・低い構え）。狙った部位をいちばん斬れたら「打てた」。

| 狙いの付け方 | 打てた本数 | 割合 | 部位ごと（頭・胸・腰・上腕・前腕の、いちばん打てる技の割合） |
|---|---:|---:|---|
| 狙わない（技の通り道のまま） | 396 / 3115 | 13% | 頭 100%・胸 80%・腰 80%・上腕 80%・前腕 40%・腿 100%・すね 20% |
| ずらす割合 1.00・ずらしきる時 0.60・上限 0.60・間合いへ足す割合 1.00 | 642 / 3115 | 21% | 頭 100%・胸 80%・腰 100%・上腕 80%・前腕 100%・腿 100%・すね 40% |

採った付け方: ずらす割合 1.00・ずらしきる時 0.60・上限 0.60・間合いへ足す割合 1.00（media_tmp/labweapons/aim_tuning_v2.json）。

技ごとの打てた割合（採った付け方、5 つの構えのうち）:

| 技 | 剣 | 間合い | 頭 | 胸 | 腰 | 上腕 | 前腕 | 腿 | すね |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| flow-men | Katana | 109 cm | 60% | 40% | 0% | 20% | 0% | 60% | 0% |
| flow-kesa | Katana | 97 cm | 0% | 60% | 0% | 0% | 0% | 0% | 0% |
| flow-gyaku-kesa | Katana | 101 cm | 40% | 0% | 0% | 0% | 20% | 0% | 0% |
| flow-do | Katana | 100 cm | 80% | 20% | 0% | 40% | 60% | 60% | 0% |
| flow-gyaku-do | Katana | 100 cm | 20% | 0% | 20% | 0% | 0% | 0% | 0% |
| flow-kote | Katana | 105 cm | 20% | 20% | 0% | 20% | 0% | 0% | 0% |
| flow-tsuki | Katana | 103 cm | 0% | 40% | 20% | 0% | 20% | 20% | 0% |
| flow-tsubame | Katana | 109 cm | 100% | 20% | 0% | 0% | 0% | 20% | 0% |
| flow-kirikaeshi | Katana | 101 cm | 20% | 0% | 0% | 0% | 0% | 0% | 0% |
| flow-men-tsuki | Katana | 109 cm | 80% | 0% | 0% | 20% | 20% | 60% | 0% |
| flow-kesa-gyaku-kesa | Katana | 101 cm | 0% | 0% | 0% | 20% | 20% | 40% | 0% |
| flow-men-do | Katana | 109 cm | 100% | 40% | 0% | 20% | 0% | 40% | 0% |
| flow-kote-men | Katana | 109 cm | 0% | 20% | 0% | 20% | 0% | 20% | 0% |
| flow-do-gyaku-do | Katana | 100 cm | 40% | 40% | 0% | 0% | 0% | 20% | 0% |
| flow-men-do-tsuki | Katana | 109 cm | 40% | 40% | 0% | 20% | 0% | 80% | 20% |
| flow-kesa-gyaku-kesa-men | Katana | 109 cm | 20% | 0% | 0% | 0% | 20% | 40% | 0% |
| flow-tsuki-gyaku-kesa | Katana | 101 cm | 20% | 0% | 20% | 20% | 0% | 60% | 0% |
| flow-tsuka-ate | Katana | 72 cm | 40% | 60% | 0% | 0% | 0% | 0% | 0% |
| flow-oshi-giri | Katana | 91 cm | 20% | 20% | 20% | 0% | 20% | 20% | 0% |
| flow-hiki-do | Katana | 86 cm | 100% | 0% | 0% | 0% | 40% | 40% | 0% |
| flow-mae-geri | Katana | 53 cm | 60% | 40% | 0% | 0% | 0% | 0% | 0% |
| flow-katate-tsuki | Katana | 120 cm | 20% | 40% | 100% | 20% | 20% | 80% | 0% |
| flow-men | Longsword | 124 cm | 0% | 0% | 0% | 0% | 0% | 60% | 20% |
| flow-kesa | Longsword | 111 cm | 0% | 60% | 0% | 0% | 20% | 40% | 0% |
| flow-gyaku-kesa | Longsword | 116 cm | 0% | 60% | 0% | 0% | 0% | 0% | 0% |
| flow-do | Longsword | 115 cm | 40% | 0% | 0% | 40% | 0% | 0% | 0% |
| flow-gyaku-do | Longsword | 115 cm | 0% | 20% | 20% | 0% | 20% | 0% | 0% |
| flow-kote | Longsword | 120 cm | 20% | 20% | 0% | 0% | 0% | 60% | 0% |
| flow-tsuki | Longsword | 115 cm | 20% | 20% | 40% | 40% | 20% | 60% | 0% |
| flow-tsubame | Longsword | 124 cm | 0% | 60% | 0% | 0% | 0% | 100% | 0% |
| flow-men-tsuki | Longsword | 124 cm | 0% | 0% | 0% | 20% | 20% | 40% | 0% |
| flow-kesa-gyaku-kesa | Longsword | 116 cm | 0% | 0% | 0% | 0% | 0% | 20% | 0% |
| flow-men-do | Longsword | 124 cm | 0% | 0% | 0% | 20% | 40% | 20% | 0% |
| flow-kote-men | Longsword | 124 cm | 100% | 60% | 40% | 0% | 20% | 60% | 0% |
| flow-do-gyaku-do | Longsword | 115 cm | 60% | 40% | 20% | 20% | 0% | 20% | 40% |
| flow-men-do-tsuki | Longsword | 124 cm | 20% | 0% | 0% | 20% | 20% | 60% | 0% |
| flow-kesa-gyaku-kesa-men | Longsword | 123 cm | 0% | 0% | 0% | 20% | 0% | 40% | 0% |
| flow-tsuki-gyaku-kesa | Longsword | 116 cm | 0% | 20% | 0% | 0% | 0% | 60% | 0% |
| flow-men | Bat | 90 cm | 80% | 20% | 0% | 0% | 0% | 40% | 0% |
| flow-kesa | Bat | 78 cm | 20% | 0% | 0% | 0% | 40% | 20% | 0% |
| flow-gyaku-kesa | Bat | 82 cm | 20% | 20% | 60% | 20% | 40% | 80% | 0% |
| flow-do | Bat | 80 cm | 80% | 60% | 80% | 40% | 40% | 0% | 0% |
| flow-gyaku-do | Bat | 80 cm | 80% | 40% | 80% | 20% | 100% | 0% | 0% |
| flow-kote | Bat | 85 cm | 80% | 20% | 0% | 0% | 20% | 0% | 0% |
| flow-tsuki | Bat | 78 cm | 20% | 40% | 40% | 0% | 40% | 80% | 0% |
| flow-tsubame | Bat | 90 cm | 100% | 0% | 0% | 0% | 20% | 0% | 0% |
| flow-men-tsuki | Bat | 90 cm | 80% | 20% | 0% | 20% | 0% | 20% | 0% |
| flow-kesa-gyaku-kesa | Bat | 81 cm | 20% | 0% | 40% | 0% | 40% | 0% | 0% |
| flow-men-do | Bat | 90 cm | 80% | 20% | 0% | 20% | 0% | 20% | 0% |
| flow-kote-men | Bat | 90 cm | 40% | 0% | 0% | 20% | 0% | 0% | 0% |
| flow-do-gyaku-do | Bat | 80 cm | 20% | 60% | 60% | 80% | 60% | 20% | 0% |
| flow-men-do-tsuki | Bat | 90 cm | 80% | 20% | 20% | 20% | 0% | 0% | 0% |
| flow-kesa-gyaku-kesa-men | Bat | 89 cm | 0% | 0% | 0% | 0% | 20% | 20% | 0% |
| flow-tsuki-gyaku-kesa | Bat | 81 cm | 20% | 0% | 0% | 0% | 20% | 40% | 0% |
| flow-bat-swing | Bat | 74 cm | 80% | 40% | 80% | 60% | 20% | 0% | 0% |
| flow-bat-swing-high | Bat | 75 cm | 80% | 40% | 0% | 0% | 40% | 0% | 0% |
| flow-bat-swing-combo | Bat | 74 cm | 60% | 20% | 0% | 0% | 20% | 0% | 0% |
| flow-men | IronSword | 121 cm | 0% | 20% | 60% | 0% | 0% | 0% | 20% |
| flow-kesa | IronSword | 108 cm | 0% | 0% | 0% | 0% | 0% | 40% | 0% |
| flow-gyaku-kesa | IronSword | 113 cm | 0% | 0% | 20% | 0% | 20% | 0% | 0% |
| flow-do | IronSword | 112 cm | 20% | 0% | 0% | 20% | 20% | 0% | 0% |
| flow-gyaku-do | IronSword | 112 cm | 40% | 40% | 20% | 0% | 40% | 40% | 0% |
| flow-kote | IronSword | 117 cm | 20% | 0% | 0% | 20% | 40% | 60% | 0% |
| flow-tsuki | IronSword | 114 cm | 0% | 60% | 0% | 0% | 0% | 80% | 0% |
| flow-tsubame | IronSword | 121 cm | 60% | 0% | 20% | 60% | 40% | 80% | 0% |
| flow-men-tsuki | IronSword | 121 cm | 0% | 20% | 0% | 0% | 0% | 80% | 0% |
| flow-kesa-gyaku-kesa | IronSword | 113 cm | 40% | 20% | 20% | 0% | 0% | 20% | 0% |
| flow-men-do | IronSword | 121 cm | 20% | 0% | 0% | 0% | 0% | 40% | 0% |
| flow-kote-men | IronSword | 121 cm | 20% | 0% | 20% | 0% | 0% | 80% | 20% |
| flow-do-gyaku-do | IronSword | 112 cm | 20% | 20% | 20% | 40% | 0% | 40% | 0% |
| flow-men-do-tsuki | IronSword | 121 cm | 0% | 0% | 0% | 0% | 20% | 40% | 20% |
| flow-kesa-gyaku-kesa-men | IronSword | 120 cm | 0% | 0% | 20% | 0% | 0% | 80% | 20% |
| flow-tsuki-gyaku-kesa | IronSword | 113 cm | 0% | 0% | 20% | 0% | 20% | 80% | 40% |
| flow-men | WoodenClub | 96 cm | 100% | 60% | 0% | 60% | 20% | 80% | 0% |
| flow-kesa | WoodenClub | 85 cm | 100% | 40% | 0% | 20% | 20% | 0% | 0% |
| flow-gyaku-kesa | WoodenClub | 88 cm | 0% | 0% | 40% | 0% | 40% | 80% | 0% |
| flow-do | WoodenClub | 87 cm | 60% | 40% | 0% | 80% | 20% | 80% | 0% |
| flow-gyaku-do | WoodenClub | 87 cm | 20% | 20% | 0% | 20% | 60% | 0% | 0% |
| flow-kote | WoodenClub | 92 cm | 100% | 40% | 0% | 80% | 20% | 0% | 0% |
| flow-tsuki | WoodenClub | 89 cm | 20% | 80% | 20% | 40% | 40% | 60% | 0% |
| flow-tsubame | WoodenClub | 96 cm | 100% | 20% | 20% | 80% | 20% | 20% | 0% |
| flow-men-tsuki | WoodenClub | 96 cm | 100% | 20% | 0% | 60% | 0% | 80% | 0% |
| flow-kesa-gyaku-kesa | WoodenClub | 88 cm | 0% | 0% | 0% | 0% | 60% | 20% | 0% |
| flow-men-do | WoodenClub | 96 cm | 100% | 20% | 0% | 60% | 40% | 80% | 0% |
| flow-kote-men | WoodenClub | 96 cm | 100% | 20% | 0% | 40% | 40% | 0% | 0% |
| flow-do-gyaku-do | WoodenClub | 87 cm | 60% | 40% | 0% | 80% | 20% | 80% | 0% |
| flow-men-do-tsuki | WoodenClub | 96 cm | 100% | 60% | 0% | 80% | 0% | 60% | 0% |
| flow-kesa-gyaku-kesa-men | WoodenClub | 95 cm | 80% | 0% | 0% | 0% | 40% | 20% | 0% |
| flow-tsuki-gyaku-kesa | WoodenClub | 88 cm | 0% | 0% | 0% | 0% | 0% | 40% | 0% |

構えごとの打てた本数（採った付け方 / 狙わない）:

| 構え | 頭 | 胸 | 腰 | 上腕 | 前腕 | 腿 | すね |
|---|---:|---:|---:|---:|---:|---:|---:|
| ふつう | 33 / 16 | 23 / 18 | 10 / 10 | 18 / 11 | 13 / 5 | 42 / 16 | 1 / 1 |
| 屈む | 49 / 36 | 9 / 18 | 5 / 0 | 17 / 12 | 18 / 8 | 13 / 8 | 5 / 1 |
| 反る | 23 / 5 | 27 / 30 | 14 / 13 | 14 / 9 | 17 / 5 | 36 / 16 | 2 / 0 |
| 高い構え | 34 / 19 | 17 / 20 | 14 / 11 | 11 / 3 | 10 / 7 | 32 / 17 | 0 / 0 |
| 低い構え | 34 / 16 | 20 / 17 | 10 / 9 | 17 / 13 | 20 / 6 | 32 / 19 | 2 / 1 |

（かかった時間 7.1 分）
