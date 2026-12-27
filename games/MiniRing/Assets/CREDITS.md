# 部屋の素材の出典

どれも CC0（パブリックドメイン）。表記の義務は無いが、出典を残す。

| 素材 | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| `Furniture/*.obj`・`*.mtl` | [Kenney Furniture Kit 2.0](https://kenney.nl/assets/furniture-kit)（Kenney） | CC0（`Furniture/License.txt`） | そのまま（OBJ format から 11 点） |
| `Textures/WoodFloor041.png` | [ambientCG WoodFloor041](https://ambientcg.com/view?id=WoodFloor041) | CC0 | 1K の Color を 512 px に縮小 |
| `Textures/Plaster001.png` | [ambientCG Plaster001](https://ambientcg.com/view?id=Plaster001) | CC0 | 同上 |
| `Textures/Fabric026.png` | [ambientCG Fabric026](https://ambientcg.com/view?id=Fabric026) | CC0 | 同上 |
| `Textures/Wood049.png` | [ambientCG Wood049](https://ambientcg.com/view?id=Wood049) | CC0 | 同上 |

| `Textures/Concrete034.png`・`Metal063.png`・`Planks037A.png`・`Asphalt031.png`・`Facade021A.png`・`Facade024A.png`・`Facade025A.png` | [ambientCG](https://ambientcg.com/)（Concrete034・Metal063・Planks037A・Asphalt031・Facade021A・Facade024A・Facade025A、2026-12-19 に取得） | CC0 | 1K の Color を 512 px に縮小（`tools/stage-assets/prepare.py`）。足場の会場の材質の面と遠景のビルの窓 |
| `Stage/*.obj`・`*.mtl` | [Kenney Modular Buildings](https://kenney.nl/assets/modular-buildings)・[City Kit (Industrial)](https://kenney.nl/assets/city-kit-industrial)・[City Kit (Roads)](https://kenney.nl/assets/city-kit-roads)（Kenney、2026-12-19 に取得） | CC0 | OBJ format から 18 点。色の表（colormap.png）を面ごとの色（MTL の Kd）へ焼いた（`tools/stage-assets/prepare.py`。形は元のまま、UV は外した） |

元のファイル（zip）はリポジトリに入れない（`assets-src/`、.gitignore）。足場の会場の素材は `assets-src/stage/x/<zip の名前>/` へ解いて `py -3 tools/stage-assets/prepare.py` で作り直せる。

# 体の中身（骨・臓器・筋肉・動脈・気管）の出典

`games/MiniRing/Voxels/boxer.vox` の胴・腕・脚・頭の中身は、人の CT の分割から作った（`tools/ct-body/`、`docs/plans/CT_BODY_PLAN.md`）。外形（ボクサーの形）と顔は手で作ったもの。

| 使ったもの | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| 胴・腕・頭（症例 s1029） | Wasserthal J. et al., *TotalSegmentator dataset v2.0.1*（部分集合）, University Hospital Basel, Zenodo, [DOI 10.5281/zenodo.10047263](https://doi.org/10.5281/zenodo.10047263) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | 分割（117 のラベル）と CT の値を、5 mm のボクセルへ多数決で落とし、材質に置き換えた（改変あり） |
| 腿・すね・足（症例 s0774） | Wasserthal J. et al., *TotalSegmentator dataset v2.0.1*, University Hospital Basel, Zenodo, [DOI 10.5281/zenodo.10047292](https://doi.org/10.5281/zenodo.10047292) | CC BY 4.0 | 同上 |

元の CT はリポジトリに入れない（`tools/ct-body/fetch.py` が取り方を持つ）。

# UI の文字（DotGothic16）の出典

| 素材 | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| `Fonts/DotGothic16-Regular.ttf` | [DotGothic16](https://github.com/fontworks-fonts/DotGothic16)（Fontworks、16 ドットの格子の日本語フォント、JIS 第 1・2 水準）。Google Fonts の配布 `github.com/google/fonts` の `ofl/dotgothic16/DotGothic16-Regular.ttf`（2026-11-26 に取得） | SIL Open Font License 1.1（`Fonts/DotGothic16_OFL.txt` = 配布の `OFL.txt` をそのまま） | 改変なし。メニューと試合の HUD の文字（16 px の整数倍・ニアレスト。`UiFont`） |
| `Stage/train-city-a.*`・`train-city-c.*` | [Kenney Train Kit](https://kenney.nl/assets/train-kit)（Kenney、2026-12-19 に取得。`train-electric-city-a`・`-c`） | CC0 | 色の表を面ごとの色へ焼いた（`tools/stage-assets/prepare.py`）。駅の会場の電車の見た目（`VenueTrain.Look` = "city"）。当たりは箱のまま |
| `Textures/Gravel023.png` | [ambientCG Gravel023](https://ambientcg.com/view?id=Gravel023) | CC0 | 1K の Color を 512 px に縮小。線路の砂利の面（駅の会場、`gravel`） |

# 会場の空と小物の出典（`docs/STAGE_LOOK.md`）

どれも CC0。取り方は `tools/stage-assets/fetch_polyhaven.py`（元は `assets-src/`、リポジトリには入れない）。

| 素材 | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| `Sky/belfast_sunset.png`・`the_sky_is_on_fire.png`・`kloppenheim_02.png`・`kloppenheim_07.png` | [Poly Haven](https://polyhaven.com/hdris) の `belfast_sunset_puresky`・`the_sky_is_on_fire`・`kloppenheim_02_puresky`・`kloppenheim_07_puresky` | CC0 | 1K の HDR を 8 bit の絵に符号化（地平の少し下まで） |
| `StageVox/*.vox`（下の自作を除く） | [Poly Haven](https://polyhaven.com/models) のモデル: `Barrel_01`・`CashRegister_01`・`Chandelier_01`・`Chandelier_03`・`CoffeeCart_01`・`SchoolChair_01`・`WetFloorSign_01`・`bar_chair_round_01`・`barrel_03`・`brass_candleholders`・`brass_goblets`・`caged_hanging_light`・`cardboard_box_01`・`ceiling_fan`・`cement_bag`・`ceramic_vase_01`・`classic_laptop`・`concrete_road_barrier`・`concrete_road_barrier_02`・`covered_car`・`dining_chair_02`・`drawer_cabinet`・`drill_press_01`・`electric_stove`・`exterior_aircon_unit`・`fancy_picture_frame_01`・`fancy_picture_frame_02`・`fire_hydrant`・`flood_lights`・`hand_truck`・`hanging_industrial_lamp`・`hanging_picture_frame_01`・`hanging_picture_frame_02`・`industrial_storage_cart`・`industrial_wall_lamp`・`korean_fire_extinguisher_01`・`korean_public_payphone_01`・`ladder_sectioned_01`・`metal_office_desk`・`metal_tool_chest`・`metal_trash_can`・`modern_ceiling_lamp_01`・`modular_airduct_circular_01`・`modular_airduct_rectangular_01`・`modular_industrial_pipes_01`・`modular_pipes`・`modular_street_seating`・`mounted_fluorescent_lights`・`old_military_compressor`・`old_tyre`・`ornate_mirror_01`・`overhead_crane`・`painted_wooden_bench`・`planter_box_01`・`planter_box_02`・`plastic_crate_02`・`portable_generator`・`portable_welding_cart`・`potted_plant_01`・`potted_plant_02`・`power_box_01`・`propane_tank`・`round_wooden_table_01`・`security_camera_01`・`standing_chalkboard_01`・`steel_frame_shelves_01`・`steel_frame_shelves_03`・`street_lamp_01`・`tea_set_01`・`tool_cart`・`trashbag`・`utility_box_01`・`utility_box_02`・`vintage_cabinet_01`・`vintage_grandfather_clock_01`・`vintage_suitcase`・`wall_clock`・`wine_barrel_01`・`wine_bottles_01`・`wooden_crate_02`・`wooden_ladder_02`・`worn_metal_rack` | CC0 | 1K の glTF をマスの立体へ直した（`tools/stage-assets/voxelize.py`、名前の対応は `stage_models.json`） |
| `StageVox/` の電車・駅の看板・瓦礫・ショベルカー・ブロックの山・鉄骨・鉄筋・フック・コイル・歯車・炉・バルブ・制御盤・鋼板・酒の棚・カーテン・花・ネオン・絵 | 自作（`tools/stage-assets/make_props.py`） | このリポジトリ | 計算で作る |

# 撲刀の主審の声の出典

| 素材 | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| `Official/*.wav`（24 点） | [Qwen3-TTS-12Hz-1.7B-CustomVoice](https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice)（話者 Uncle_Fu、2026-12-27 に手元の PC で生成）。AI の合成音声（`tools/official-voice/`） | モデルと道具は Apache-2.0 | 44.1 kHz・モノラルにし、鳴らすときに部屋の響きを足す |

# 銃の音の出典

| 素材 | 出典 | ライセンス | 使い方 |
|---|---|---|---|
| `Guns/*.wav`（39 点） | [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library)。録音は [GitHub の写し](https://github.com/buddingmonkey/FreeFirearmsSFXLibrary)（`LICENSE` は CC0 1.0）から 2026-12-23 に取得 | CC0 | 実際の銃の発射・弾倉・遊底・先台・回転弾倉の録音から、1 つずつの出来事を切り出し、44.1 kHz・モノラルにした（`tools/gun-sounds/prepare.py` の `SOURCES` に、どの録音のどこからかを書いてある）。上下二連の折る音・対物ライフルの発射は専用の録音が無く、近い銃の録音を重ねて低くした |

元の録音（406 MB）はリポジトリに入れない。
