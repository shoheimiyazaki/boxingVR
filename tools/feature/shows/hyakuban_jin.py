# 『百番勝負』第七問（hyakuban.py から読み込む）
NAME = {"Fist": "素手", "KnuckleDuster": "メリケンサック", "Tonfa": "トンファー", "Katar": "短剣", "WoodenClub": "こん棒", "Staff": "棒", "IronSword": "片手剣", "Longsword": "ロングソード", "Katana": "刀", "Lightsaber": "光の刃"}
s.card(None, question(["いちばん強い武器は、", "何か。"], "最後の問い"), say=[("i1", .3)], pad=.7)
s.sound("clack", .02, last=True)
s.clip("n58/B", 2.6, None, look=WARM + ",hue=s=0.25", say=[("i2", .2)], pad=.5)
s.music("comic", at=0, gain=-14)
s.freeze("jins/Katana", .5, None, look=WARM, say=[("i3", .5, .35, False)], over=[big("全員、ジン。", .5, H * .8, 130)], pad=.5)
s.sound("stamp", .5, -4, last=True)
for w in ("Fist", "KnuckleDuster", "Tonfa", "Katar", "WoodenClub", "Staff", "IronSword", "Longsword", "Lightsaber"):
    s.sound("tock", 0, -5)
    s.clip(f"jins/{w}", .3, 1.2, look=WARM, over=[big(NAME[w], 0, H - 150, 96)])
table = T.jin_table().most_common()
s.clip("jj1/A", 0, None, look=WARM, say=[("i4", .2)], pad=.2, over=[corner("ジン　対　ジン", "総当たり　四百五十試合")])
s.clip("jj2/A", 1.0, 4.2, look=WARM, over=[corner("ジン　対　ジン")])
s.clip("jj3/A", 1.0, 4.2, look=WARM, over=[corner("ジン　対　ジン")])
s.clip("jj4/A", 1.0, 4.2, look=WARM, over=[corner("ジン　対　ジン")])
s.stop(-.2, .6)
rows = [(NAME[k], v, (120, 200, 255) if k == "Lightsaber" else (196, 142, 84) if k in ("WoodenClub", "Staff") else BLUE if k == "Katana" else (110, 116, 126)) for k, v in table]
V_ = s.seconds
t0 = .3 + V_("i5") + .4
low = [t0 + .3 * i for i in range(5)]  # 下から 5 つ
t6 = low[-1] + .7
t4 = t6 + V_("i6") + .7  # 5 位と 4 位
t3 = t4 + V_("i7") + .8
t2 = t3 + V_("i8") + 1.0
times = [99, t2 + .45, t3 + .45, t4 + V_("i7") * .55, t4 + .3] + low[::-1]
for i, at in enumerate(times[1:]):
    s.sound("stamp" if i < 2 else "tock", at, -4)
HEAD = "全員ジン　総当たり　四百五十試合の勝ち数"
s.card(None, ranking(rows, HEAD, times), say=[("i5", .3), ("i6", t6), ("i7", t4), ("i8", t3), ("i9", t2)], pad=1.0)
s.clip("jj1/B", 5.2, 8.4, look=WARM, over=[corner("ジン　対　ジン", "こん棒　対　刀")])
s.sound("boom", 1.0, -7, last=True)
s.clip("jj5/B", 1.0, None, look=WARM, say=[("i10", .5)], pad=1.2, over=[corner("ジン　対　ジン", "棒　対　刀")], fill=True)
s.card(None, ranking(rows, HEAD, [.8] + [-9] * 9), say=[("i11", 1.2)], pad=1.6)
