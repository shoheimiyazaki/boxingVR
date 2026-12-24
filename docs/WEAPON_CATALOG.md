# 武器カタログ（120 本）

形と材質だけで作った武器の一覧（2026-12-23）。1 本 1 ファイル `games/MiniRing/Weapons/catalog/<id>.json`。ファイルの書式は、キャラのオリジナルの武器（[FIGHTER_KIT.md](FIGHTER_KIT.md) §3.2）と同じ。

- **強さの値は無い**。質量・重心・刃の鋭さ・折れやすさは、部品の形（丸棒・箱・球・板）と材質（鉄・木・革など）から物理と材料のモデルで出る（CLAUDE.md §1.4・§1.7）。
- **振り方**（`handling`）は、組み込みの武器の型（日本刀・ロングソード・鉄の剣・こんぼう・六尺棒・杖・バット）から近い物を借りる。技は武器の種類ごとの組（`Weapons/movesets.json`・`moves/`）。
- **長柄**（`"staff"`）は六尺棒と同じ持ち方: 右手が柄の後ろの端（`grip` は端から 3 cm）、左手がその 52 cm 前。柄は 55 cm 以上（2026-12-24、[BOJUTSU.md](BOJUTSU.md)「長柄も左手前」）。

## 使い方

- キャラのファイルの `body.weapon` に `"catalog:<id>"` と書く（例 `"catalog:halberd"`）。
- 一覧と試し（Arena）:

```
... weapons                                     一覧（全長・質量・振り方）
... weapons --only halberd,khopesh --cards <フォルダ>     形の絵を 1 本 1 枚。tools/weapon-catalog/sheet.py で 1 枚に並べる
... weapons --moves yes --only naginata --out <f.md>       技を 1 つずつ立つ相手へ（当たった所 × 速さ × 刃筋の角 @ 秒）
... weapons --moves yes --only naginata --move glaive-kubi --trace <f.txt>   1 本の軌跡（実際と指令の高さ・方位・速さ・刃筋）
... weapons --moves yes --dir <フォルダ>                 技の経路をフォルダから読む（候補をビルドし直さずに比べる）
... weapons --bouts 2 --seconds 20 --workers 24 --out <f.md>   使い手に持たせた試し（与えた傷・残った割合・1 フレームの時間）
```

## 足す・直す

寸法の表は `tools/weapon-catalog/make.py`。1 行足して `py -3 tools/weapon-catalog/make.py` を流すと JSON を書き直す（JSON を手で直しても、次に流すと消える）。
書いた後に `WeaponLibraryTests` が、握りの太さ・打つ端・部品のつながり・質量の上限を確かめる。

## 試した結果（[docs/arena/weapon_catalog/trials.md](arena/weapon_catalog/trials.md)）

各 2 試合 × 20 秒: 例外なし。120 本すべてが相手に傷を与え（4〜50）、無くなった武器は無い。1 フレームは平均 3.4〜11.2 ms、最大 222 ms（長い武器ほど重い）。
先端が 3〜4 割欠ける長柄がある（鉄の熊手・提灯竿・月牙杖・ルツェルンハンマー）。2 試合だけの試しなので、武器どうしの優劣は言えない。

近道は [DEBT.md](DEBT.md)「武器カタログ」。
