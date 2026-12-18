# 刀の切れ味の調べ（2026-12-19、物理 145・ロジック 125、枝 `claude/katana-cut-study-80fc6b`）

読み物は [../BLADE_CUT_STUDY.md](../BLADE_CUT_STUDY.md) §9。ここは生の記録（表の元・撮り方）。コード・版は変えていない（計測台に調べもののモードだけ足した）。

## 撮り方

| 何 | コマンド（`...` = `dotnet run --project games/MiniRing.Arena -c Release --`） | 出力 |
|---|---|---|
| 梯子（現行の境目） | `... bladecut --parallel 6`（raytrek） | [bladecut_v145.md](bladecut_v145.md) |
| 試合の斬り込み 1 回ずつ | `... bladecut --mode audit --pairs jin-konrad,jin-edgar,konrad-jin,jin-albert --seeds 8 --seconds 60 --parallel 6`（raytrek） | [bladeaudit_v145.csv](bladeaudit_v145.csv)（1070 行。分類は `py -3 tools/bladeaudit_classify.py`） |
| 基準・押す手・質量・刃筋 | `... bladecut --mode plan --speeds ... [--drives ..\|--masses ..\|--tilts ..\|--slides ..]` | bladecut_plan_{base,drive,mass,tilt}.csv・bladecut_slide_{0,30,60}.csv |
| 案 2・案 4（材質の掛け直し） | 実験用の差分 [bladecut_exp_hook.patch](bladecut_exp_hook.patch)（環境変数 `BLADE_EXP_FLESH`・`BLADE_EXP_BONE`・`BLADE_EXP_GIVE`。コミットしない）を当てて同じ `plan` | bladecut_exp_{human,edge2,edge4,edge8,edge4_m8,edge4_m8_tilt10,human_m8}.csv |
| 刃筋の式の確かめ | `... bladecut --mode tiltcheck` | 傾き 0/10/20/35° → 式 0.2/9.8/19.8/34.8° |
| 刀の振りの速さ | `... wristcard --char jin --form flow-men,flow-kesa,flow-tsuki` | 刃先の最速 15.9 / 21.2 / 7.1 m/s |

`plan` の相手は梯子と同じ（構えて立つ CPU・1 つの姿勢・1 つの種）。「肉」「骨傷」「骨断」「落ちる」は、その段に最初に届いた速さ（括弧は接触のエネルギー）。

## 現行の境目（日本刀、押す手 0・質量 ×1・刃筋 0°）と、前（物理 93）

| 部位 | 93: 骨を断つ | 93: 落ちる | 145: 骨を断つ | 145: 落ちる |
|---|---|---|---|---|
| 前腕 | 12 m/s (12 J) | 26 (63 J) | 15 (28 J) | 26 (63 J) |
| 上腕 | 30 (94 J) | 40 (166 J) | 12 (19 J) | 18 (51 J) |
| 首 | 26 (73 J) | 26 (73 J) | 40 (260 J) | 40 (260 J) |
| 腿 | 22 (54 J) | 35 (139 J) | 18 (63 J) | 22 (94 J) |
| 胴 | — | — | —（12 m/s で臓器まで。背骨 12 セルのうち 30 m/s でも 7 セル） | — |

刀の質量は 0.61 → 1.04 kg（密度を実物に戻した 2026-11-27 の変更。物打ちの有効質量 0.23 → 0.40 kg）。

## 案ごとの見込み（日本刀、肉 / 骨に食い込む / 骨を断つ / 落ちる の最初の速さ）

### 基準・押す手・質量・刃筋（plan）

| ���� | ���ʁ~ | ������[N] | �n��[��] | �� | ���� | ���f | ������ |
|---|---|---|---|---|---|---|---|
| Forearm | 1 | 0 | 0 | 16 (32 J) | 16 (32 J) | 16 (32 J) | 30 (82 J) |
| Forearm | 1 | 0 | 5 | 16 (32 J) | 16 (32 J) | 16 (32 J) | 30 (82 J) |
| Forearm | 1 | 0 | 10 | 16 (32 J) | 16 (32 J) | 16 (32 J) | 30 (82 J) |
| Forearm | 1 | 0 | 20 | 16 (32 J) | 16 (32 J) | 16 (32 J) | 30 (79 J) |
| Forearm | 1 | 100 | 0 | - | - | - | - |
| Forearm | 1 | 200 | 0 | 12 (18 J) | 12 (18 J) | 12 (18 J) | - |
| Forearm | 1 | 400 | 0 | 8 (8 J) | 8 (8 J) | 8 (8 J) | 12 (18 J) |
| Forearm | 4 | 0 | 0 | 12 (34 J) | 12 (34 J) | 12 (34 J) | 16 (60 J) |
| Forearm | 8 | 0 | 0 | 6 (9 J) | 6 (9 J) | 6 (9 J) | 16 (70 J) |
| Forearm | 16 | 0 | 0 | 4 (4 J) | 4 (4 J) | 4 (4 J) | 16 (77 J) |
| Neck | 1 | 0 | 0 | 6 (6 J) | 22 (80 J) | - | - |
| Neck | 1 | 0 | 5 | 12 (24 J) | 22 (80 J) | - | - |
| Neck | 1 | 0 | 10 | 12 (24 J) | 22 (80 J) | - | - |
| Neck | 1 | 0 | 20 | 12 (24 J) | 22 (80 J) | - | - |
| Neck | 1 | 100 | 0 | 4 (3 J) | - | - | - |
| Neck | 1 | 200 | 0 | 2 (1 J) | 12 (24 J) | - | - |
| Neck | 1 | 400 | 0 | 2 (1 J) | 12 (24 J) | - | - |
| Neck | 4 | 0 | 0 | 4 (7 J) | 12 (62 J) | - | - |
| Neck | 8 | 0 | 0 | 4 (9 J) | 12 (85 J) | - | - |
| Neck | 16 | 0 | 0 | 4 (12 J) | 12 (104 J) | - | - |
| Thigh | 1 | 0 | 0 | 8 (12 J) | 16 (50 J) | 16 (50 J) | 22 (94 J) |
| Thigh | 1 | 0 | 5 | 12 (28 J) | 16 (50 J) | 22 (94 J) | 30 (170 J) |
| Thigh | 1 | 0 | 10 | 12 (28 J) | 16 (50 J) | 22 (94 J) | 30 (170 J) |
| Thigh | 1 | 0 | 20 | 12 (28 J) | 16 (50 J) | 30 (170 J) | - |
| Thigh | 1 | 100 | 0 | 6 (7 J) | 12 (28 J) | - | - |
| Thigh | 1 | 200 | 0 | 6 (7 J) | 8 (12 J) | - | - |
| Thigh | 1 | 400 | 0 | 2 (1 J) | 6 (7 J) | 12 (28 J) | 12 (28 J) |
| Thigh | 4 | 0 | 0 | 6 (25 J) | 6 (25 J) | 8 (44 J) | 16 (177 J) |
| Thigh | 8 | 0 | 0 | 4 (20 J) | 6 (44 J) | 8 (78 J) | 16 (313 J) |
| Thigh | 16 | 0 | 0 | 4 (32 J) | 4 (32 J) | 6 (71 J) | 8 (126 J) |
| Torso | 1 | 0 | 0 | 10 (19 J) | 12 (27 J) | - | - |
| Torso | 1 | 0 | 5 | 12 (27 J) | 12 (27 J) | - | - |
| Torso | 1 | 0 | 10 | 12 (27 J) | 12 (27 J) | - | - |
| Torso | 1 | 0 | 20 | 12 (27 J) | 16 (49 J) | - | - |
| Torso | 1 | 100 | 0 | 8 (12 J) | 12 (27 J) | - | - |
| Torso | 1 | 200 | 0 | 6 (7 J) | 8 (12 J) | - | - |
| Torso | 1 | 400 | 0 | 4 (3 J) | 6 (7 J) | - | - |
| Torso | 4 | 0 | 0 | 6 (24 J) | 6 (24 J) | - | - |
| Torso | 8 | 0 | 0 | 4 (18 J) | 6 (41 J) | - | - |
| Torso | 16 | 0 | 0 | 4 (28 J) | 4 (28 J) | - | - |
| UpperArm | 1 | 0 | 0 | 8 (10 J) | 12 (19 J) | 12 (19 J) | 30 (119 J) |
| UpperArm | 1 | 0 | 5 | 12 (23 J) | 16 (41 J) | 16 (41 J) | 30 (119 J) |
| UpperArm | 1 | 0 | 10 | 12 (23 J) | 16 (41 J) | 16 (41 J) | 30 (119 J) |
| UpperArm | 1 | 0 | 20 | 12 (23 J) | 16 (41 J) | 16 (41 J) | 30 (119 J) |
| UpperArm | 1 | 100 | 0 | 6 (6 J) | 12 (19 J) | 12 (19 J) | - |
| UpperArm | 1 | 200 | 0 | 4 (3 J) | 8 (10 J) | 8 (10 J) | 12 (18 J) |
| UpperArm | 1 | 400 | 0 | 2 (1 J) | 6 (6 J) | 6 (6 J) | 8 (10 J) |
| UpperArm | 4 | 0 | 0 | 6 (14 J) | 8 (24 J) | 8 (24 J) | 12 (35 J) |
| UpperArm | 8 | 0 | 0 | 6 (18 J) | 6 (18 J) | 6 (18 J) | 8 (32 J) |
| UpperArm | 16 | 0 | 0 | 4 (9 J) | 6 (22 J) | 6 (22 J) | 8 (37 J) |

### 案 2（刃先を細く）・案 4（人の値）

体の強さの倍率: edge2 = 肉・骨 ×1/2、edge4 = ×1/4、edge8 = ×1/8、human = ×2.48 かつ たわみ ×0.355（段 2 の相似の倍率を外した人の値）。刃先の面積を 1/k にするのは、押し通す仕事（強さ × 面積 × 距離）と降伏の判定（E/(たわみ×面積) > 強さ）の両方で、強さを 1/k にするのと同じ。

| �ώ� | ���� | �� | ���� | ���f | ������ |
|---|---|---|---|---|---|
| �(���s) | Forearm | 16 m/s (32 J) | 16 m/s (32 J) | 16 m/s (32 J) | 30 m/s (82 J) |
| �(���s) | UpperArm | 8 m/s (10 J) | 12 m/s (19 J) | 12 m/s (19 J) | 30 m/s (119 J) |
| �(���s) | Thigh | 8 m/s (12 J) | 16 m/s (50 J) | 16 m/s (50 J) | 22 m/s (94 J) |
| �(���s) | Neck | 6 m/s (6 J) | 22 m/s (80 J) | - | - |
| �(���s) | Torso | 10 m/s (19 J) | 12 m/s (27 J) | - | - |
| human | Forearm | 22 m/s (48 J) | 22 m/s (48 J) | 22 m/s (48 J) | 40 m/s (135 J) |
| human | UpperArm | 12 m/s (23 J) | 22 m/s (63 J) | 22 m/s (63 J) | 30 m/s (119 J) |
| human | Thigh | 8 m/s (12 J) | 16 m/s (50 J) | 30 m/s (170 J) | 40 m/s (304 J) |
| human | Neck | 12 m/s (24 J) | 30 m/s (149 J) | - | - |
| human | Torso | 12 m/s (27 J) | 16 m/s (49 J) | - | - |
| edge2 | Forearm | 12 m/s (18 J) | 12 m/s (18 J) | 12 m/s (18 J) | 16 m/s (32 J) |
| edge2 | UpperArm | 6 m/s (6 J) | 8 m/s (10 J) | 8 m/s (10 J) | 12 m/s (18 J) |
| edge2 | Thigh | 8 m/s (12 J) | 12 m/s (28 J) | 16 m/s (50 J) | 22 m/s (94 J) |
| edge2 | Neck | 4 m/s (3 J) | 12 m/s (24 J) | 30 m/s (146 J) | 30 m/s (146 J) |
| edge2 | Torso | 8 m/s (12 J) | 8 m/s (12 J) | - | - |
| edge4 | Forearm | 8 m/s (8 J) | 8 m/s (8 J) | 8 m/s (8 J) | 12 m/s (18 J) |
| edge4 | UpperArm | 4 m/s (3 J) | 6 m/s (6 J) | 6 m/s (6 J) | 8 m/s (10 J) |
| edge4 | Thigh | 8 m/s (12 J) | 12 m/s (28 J) | 12 m/s (28 J) | 16 m/s (50 J) |
| edge4 | Neck | 4 m/s (3 J) | 12 m/s (24 J) | 22 m/s (80 J) | 22 m/s (80 J) |
| edge4 | Torso | 6 m/s (7 J) | 6 m/s (7 J) | - | - |
| edge8 | Forearm | 6 m/s (4 J) | 6 m/s (4 J) | 6 m/s (4 J) | 8 m/s (8 J) |
| edge8 | UpperArm | 4 m/s (3 J) | 4 m/s (3 J) | 4 m/s (3 J) | 6 m/s (6 J) |
| edge8 | Thigh | 8 m/s (12 J) | 12 m/s (28 J) | 12 m/s (28 J) | 16 m/s (50 J) |
| edge8 | Neck | 4 m/s (3 J) | 6 m/s (6 J) | 12 m/s (24 J) | 12 m/s (24 J) |
| edge8 | Torso | 4 m/s (3 J) | 4 m/s (3 J) | - | - |

### 組み合わせ

| 変種 | 部位 | 肉 | 骨傷 | 骨断 | 落ちる |
|---|---|---|---|---|---|
| 刃先1/4+質量×8 | 前腕 | 4 m/s (4 J) | 4 (4 J) | 4 (4 J) | 8 (17 J) |
| 刃先1/4+質量×8 | 上腕 | 4 (8 J) | 4 (8 J) | 4 (8 J) | 6 (18 J) |
| 刃先1/4+質量×8 | 腿 | 4 (20 J) | 4 (20 J) | 6 (44 J) | 8 (78 J) |
| 刃先1/4+質量×8 | 首 | 4 (9 J) | 6 (21 J) | 12 (85 J) | 12 (85 J) |
| 刃先1/4+質量×8 | 胴 | 4 (18 J) | 4 (18 J) | — | — |
| 人の値+質量×8 | 前腕 | 12 (39 J) | 12 (39 J) | 12 (39 J) | 16 (70 J) |
| 人の値+質量×8 | 上腕 | 6 (18 J) | 8 (32 J) | 8 (32 J) | 16 (132 J) |
| 人の値+質量×8 | 腿 | 4 (20 J) | 6 (44 J) | 12 (176 J) | 16 (313 J) |
| 人の値+質量×8 | 首 | 4 (9 J) | 22 (280 J) | 30 (487 J) | 30 (487 J) |
| 人の値+質量×8 | 胴 | 6 (41 J) | 8 (73 J) | — | — |

### 案 3（引き切り: 刃の面の中で刃を回し、打つ向きに刃の長さの向きの滑りを持たせる）

| �����p | ���� | �� | ���� | ���f | ������ |
|---|---|---|---|---|---|
| 0�� | Forearm | 16 m/s (32 J) | 16 m/s (32 J) | 16 m/s (32 J) | 30 m/s (82 J) |
| 0�� | UpperArm | 8 m/s (10 J) | 12 m/s (19 J) | 12 m/s (19 J) | 30 m/s (119 J) |
| 0�� | Thigh | 8 m/s (12 J) | 16 m/s (50 J) | 16 m/s (50 J) | 22 m/s (94 J) |
| 0�� | Neck | 6 m/s (6 J) | 22 m/s (80 J) | - | - |
| 0�� | Torso | 12 m/s (27 J) | 12 m/s (27 J) | - | - |
| 30�� | Forearm | 16 m/s (35 J) | 16 m/s (35 J) | 16 m/s (35 J) | 30 m/s (88 J) |
| 30�� | UpperArm | 8 m/s (11 J) | 22 m/s (70 J) | 22 m/s (70 J) | 30 m/s (133 J) |
| 30�� | Thigh | 12 m/s (33 J) | 22 m/s (110 J) | 30 m/s (206 J) | - |
| 30�� | Neck | 8 m/s (12 J) | 22 m/s (91 J) | - | - |
| 30�� | Torso | 12 m/s (32 J) | 12 m/s (32 J) | - | - |
| 60�� | Forearm | 16 m/s (45 J) | 16 m/s (45 J) | - | - |
| 60�� | UpperArm | 16 m/s (64 J) | - | - | - |
| 60�� | Thigh | 6 m/s (12 J) | 30 m/s (300 J) | 30 m/s (300 J) | - |
| 60�� | Neck | 6 m/s (10 J) | 16 m/s (68 J) | 30 m/s (205 J) | 30 m/s (205 J) |
| 60�� | Torso | 8 m/s (22 J) | 8 m/s (22 J) | - | - |

## 試合の斬り込みの分類（audit）

```
katana episodes (not feet): 679  attempts (E0>=3J,v0>=3): 346
severed episodes: 2 bone_cut: 0
0 �f����/����f���� 2 1%
1 �n�؂̂���(�X��>=20��) 254 73%
2 ����ɉ^���ʂ�n���ē�����(�؂�Ɏg����<3��) 15 4%
3 ���Ŏ~�܂��� 8 2%
4 �G�l���M�[�؂�(�g���؂���) 22 6%
5 ���͂��ގ��̋����ɓ͂��Ȃ�(�����́E�ʂ̍L���s��) 35 10%
6 ���̑�(�܂��i��ł���) 10 3%

| ���� | �Ő� | v0 p50/p90/max | E0 p50/p90/max [J] | �X�� p50 | �����؂�(slide) p50 | ������ ���� p50/p90 [N] | �؂���(�f/���f) | �n�� | ���� | �� | E�؂� | ���s�� | �� |
| Chest | 69 | 8.6/17.0/20.1 | 28/62/72 | 34�� | 0.16 | 58/191 | 0 | 51 | 0 | 2 | 6 | 8 | 2 |
| Forearm | 60 | 6.5/11.4/18.7 | 6/26/46 | 56�� | 0.29 | 100/279 | 0 | 52 | 1 | 0 | 1 | 5 | 1 |
| UpperArm | 60 | 5.9/12.3/18.9 | 6/33/66 | 45�� | 0.33 | 80/251 | 0 | 46 | 4 | 1 | 3 | 3 | 3 |
| Head | 51 | 9.2/14.5/18.2 | 19/60/80 | 23�� | 0.12 | 17/247 | 0 | 29 | 6 | 1 | 5 | 9 | 1 |
| Thigh | 49 | 6.7/11.2/12.9 | 12/30/45 | 44�� | 0.25 | 37/174 | 1 | 37 | 3 | 1 | 2 | 5 | 0 |
| Pelvis | 35 | 6.8/15.5/18.0 | 11/45/60 | 33�� | 0.29 | 40/212 | 0 | 25 | 1 | 3 | 2 | 1 | 3 |
| Abdomen | 22 | 4.6/9.6/15.3 | 5/31/86 | 33�� | 0.27 | 47/239 | 1 | 14 | 0 | 0 | 3 | 4 | 0 |

SEVER jin-albert#1 Abdomen Abdomen+Chest+Forearm+UpperArm v0 4.28 E0 5.35 tilt 139.3 drive 163.0 spent 12.04 bone 0.0
SEVER konrad-jin#2 Thigh Forearm+Shin+Thigh v0 10.11 E0 32.0 tilt 41.6 drive 81.0 spent 12.67 bone 0.0

UpperArm edge-on(<10deg) 5 E0>=19J 0 cut 0
Forearm edge-on(<10deg) 4 E0>=28J 0 cut 0
Thigh edge-on(<10deg) 2 E0>=63J 0 cut 0
Head edge-on(<10deg) 11 E0>=100J 0 cut 0
Chest edge-on(<10deg) 4 E0>=100J 0 cut 0
torso attempts 126 with organ removed 22 with spine(torso_bone)>0 12 sever 1
slide 0.0-0.3 edge-on n=62  removed cells per J of E0: 1.73 spent/E0 0.61
slide 0.3-0.6 edge-on n=19  removed cells per J of E0: 1.67 spent/E0 0.62
slide 0.6-1.0 edge-on n=9  removed cells per J of E0: 2.71 spent/E0 0.41
arm mass 3.36
Longsword 71 v0 p90 10.7 max 12.4 E0 p90 29 max 40 sever 2
IronSword 80 v0 p90 11.4 max 13.8 E0 p90 41 max 64 sever 1

--- tilt<20 subset ---
90
Counter({'5': 35, '4': 22, '2': 15, '6': 10, '3': 8})
Forearm 8 E0>=boundary 0 E0+drive*thickness>=boundary 2 cut 0 E0 p90 16
UpperArm 14 E0>=boundary 4 E0+drive*thickness>=boundary 9 cut 0 E0 p90 41
Thigh 11 E0>=boundary 0 E0+drive*thickness>=boundary 1 cut 0 E0 p90 29
Head 22 E0>=boundary 0 E0+drive*thickness>=boundary 0 cut 0 E0 p90 47
Chest 18 E0>=boundary 0 E0+drive*thickness>=boundary 0 cut 0 E0 p90 61
Abdomen 7 E0>=boundary 0 E0+drive*thickness>=boundary 0 cut 0 E0 p90 86
Pelvis 10 E0>=boundary 0 E0+drive*thickness>=boundary 0 cut 0 E0 p90 45
```
