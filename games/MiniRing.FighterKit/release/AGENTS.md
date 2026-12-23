# AGENTS.md — VGV ファイターキット（vgv-fighter）

このフォルダの `vgv-fighter`（Windows は `vgv-fighter.exe`）で、ファイター（キャラクター）を作り・確かめ・戦わせ・調べ・共有します。
.NET SDK もソースコードも要りません。AI エージェントはこのファイルの手順に従ってください。
English summary at the end.

## 守ること（ゲームの軸。守らない物は読み込みで断られる）

1. **強さは体から出る**。筋力は筋肉の太さ、質量は体の大きさ（`body.build` の比、0.6〜1.5）から物理で決まる。「攻撃力」「HP」のような能力値の欄は無い。作れない欄を足すと断られる（知らない欄は誤り）。
2. **教育は入力だけを変える**。`education`（教科書からの差分）で変えてよいのは、技の経路・タイミング・選び方・間合い。威力の倍率は無い。上手くなって強くなるのは、体のバネを上手く使った結果として物理から出る。
3. **決定的**。同じパッケージ・同じ種（`--seed`）・同じ版なら、試合はビット単位で同じ。`check` が 2 回回して確かめる。結果を比べるときは種を変えて何本も回す（1 本の勝ち負けは偶然が大きい）。
4. **組み込みのファイターは読むだけの雛形**。`new --from <組み込みの id>` で写してから直す。組み込みと同じ id は作れない・取り込めない。
5. **インストールのフォルダには書かない**。作った物はユーザーのフォルダ（既定 `%LOCALAPPDATA%\MiniRing\fighters\<id>\`、`--root <フォルダ>` か環境変数 `VGV_FIGHTER_ROOT` で変える）。
6. **武器と技は自分で作れる**（下の「オリジナルの武器」「新しい技」）。書くのは形・材質・経路だけで、威力の欄は無い。まだ使えないのは `extends`・`body/`（体の型）・`mind/` の `.luau` 以外（書くと断られる）。
7. **作った物はゲームで選べる**。デスクトップのゲームは起動のときに同じユーザーのフォルダを読み、`check` を通る物を組み込みの後ろに並べる。読めない物はメニューの知らせの行で理由を言って外す。

## 手順

```
vgv-fighter list --json                                   # 雛形（組み込みの名簿）と教科書と自分のパッケージ
vgv-fighter new my-boxer --from akira --name "名前" --json  # 雛形から作る（--textbook <名前> で教科書を替え、教育を空に）
#   → <ユーザーのフォルダ>/my-boxer/fighter.json を直す（スキーマ: schemas/fighter.schema.json）
vgv-fighter check my-boxer --json                         # 確かめる。exitCode 0 になるまで直す
vgv-fighter bout --red my-boxer --blue jin --seconds 30 --seed 1 --json   # 試合（種を変えて何本も）
vgv-fighter bout --red my-boxer --blue jin --seed 1 --replay out/x.mrrep    # 試合の記録（パッケージ無しで再生できる）
vgv-fighter replay out/x.mrrep --json                       # 記録がビット単位で再現するか
vgv-fighter debug hitlog   --red my-boxer --blue jin --seconds 30 --out out/x   # 何が当たったか・なぜ倒れたか
vgv-fighter debug bottrace --red my-boxer --blue jin --seconds 30 --out out/x   # ボットがなぜそう選んだか
vgv-fighter pack my-boxer --out my-boxer.zip --json       # 共有の zip（中身のハッシュつき）
vgv-fighter import their.zip --json                       # 受け取った zip を確かめて入れる
vgv-fighter train my-boxer --drill bag --steps 4 --evals 4 --heldout 8 --seconds 6 --json   # 袋の練習で教育を育てる（--dry-run で書かずに見る）
```

- `fighter.json` を直したら毎回 `check`。`profile.heightCm`・`weightKg` は体（`body.build`）から決まる値と一致が要る。`check` の誤りが正しい値を言う。
- 誤りは `errors[].field`（`body.build.height` の形）と `errors[].file` で場所を言う。`message` は日本語、`messageEn` は英語。
- `train <id> --drill bag|mitts` はサンドバッグ・ミットの練習で教育を育てる。書くのは、練習で使わなかった種でも良かった値だけ（`education.style` の差分と `record` の 1 件、元は `card/train-backup.json`）。既定は長い（bag で 10 分ほど）ので、まず `--steps 4 --evals 4 --heldout 8 --seconds 6`、`--dry-run` で書かずに見る。組み込み・武器のファイターは断る（2）。練習の後も `check` と `bout` で確かめる。
- CLI の動画・絵（カード）はこのビルドでは作れない（MCP の静止画は下記）（終わりの番号 3 / `cards: skip`）。

## オリジナルの武器（weapon/weapon.json）

`new my-axe --from sample-axe` で見本（戦斧と、その専用の技）を写して直すのが早い。`fighter.json` は `"body": { "weapon": "custom" }`。

```json
{ "format": 1, "name": "戦斧", "handling": "katana", "grip": 0.32, "handle": { "from": 0.0, "to": 0.7 }, "tip": [0.83, -0.13],
  "parts": [
    { "shape": "rod", "material": "wood", "from": [0,0,0], "to": [0.9,0,0], "radius": 0.0145 },
    { "shape": "plate", "material": "iron", "points": [[0.79,0.03],[0.87,0.03],[0.92,-0.12],[0.83,-0.142],[0.74,-0.12]], "thickness": 0.008, "bevel": 0.03 } ] }
```

- 単位は m。X = 長い向き（握り → 打つ端が +X）、Y = 刃の幅（片刃の刃は −Y の側）、Z = 厚さ。柄の芯は Y = Z = 0。
- 形: `rod`（from・to・radius・endRadius・hollow）、`box`（center・size）、`ball`（center・radius）、`plate`（points・thickness・z・bevel = 縁を研ぐ幅）。後の部品が前の部品に重なる。
- 材質: iron・wood・bamboo・leather・padding・glass・ceramic。`none` は前の部品を削る。
- `handling`: 振り方（型・構え）を借りる武器 katana・longsword・ironSword・club・bat・staff・jo。省けば形が近い物。`grip` は利き手の X、`handle` は手を置ける範囲、`tip` は打つ端の [x, y]（省けば +X の端）。
- 形は `.vox` でも書ける（`"vox": "axe.vox"`、`parts` の代わり。研いだ刃は `"edge": { "thickness", "bevel" }`）。
- 全長 0.2〜2.2 m、質量 0.1〜8 kg。重さ・切れ味・折れやすさは形と材質から物理で出る。`check` の `weapon` の行に全長・質量・振り方が出る。

## 新しい技（moves/<id>.move.json）

`vgv-fighter moves <新しいフォルダ>` で組み込みの技 29 個がファイルで出る。1 つ写して `id` とファイル名を同じ新しい名前にし、値を直して `moves/` に置く。**組み込みと同じ id なら差し替え、違う id なら新しい技**（綴りの間違いも新しい技になる。`check` の `moves`・`weapon` の行に出る新しい技の名前を必ず見る）。

- `kind: "punch"`（素手・グローブ）: 拳の経路。`lead`（前の手）・`toBody`・`lateral` 0〜1.2・`low` −1〜1.2・`overshoot` 0〜0.6・`duration` 0.30〜1.34 s・`headShiftX/Y/Z` ±0.4・`stepIn` 0〜1・`sweep`。
- `kind: "combo"`（素手・グローブ）: `"steps": ["jab", "gazelle-hook", "cross"]`・`gap`（次の拳までの間、0.2〜2）。
- `kind: "flow"`（武器）: 手・胴・腰・脚の鍵の列。`strikes` が的を通る時刻。
- 選ぶ重み: 拳・連打はファイルの `weight`（既定 1）か `education.style.ComboWeights`、武器の型は `education.weaponBot.TechniqueWeights`。

## 答えと終わりの番号

- どのコマンドも `--json` で 1 つの JSON: `{ "schema": "vgv-fighter-kit/1", "command", "ok", "exitCode", "versions", "result", "warnings", "errors" }`。
- 終わりの番号: `0` 成功・`1` 確かめた結果が不合格（スキーマ・読み込み・ドリル・決定性・zip の検証）・`2` 使い方の誤り（引数・知らない id・組み込みと重なる・既にある）・`3` このビルドではまだ使えない。
- 対話の問いは出ない。上書きは `--force` を付けたときだけ。

---

## English summary

Use `vgv-fighter` in this folder to make, check, fight, debug and share fighters; no SDK or source needed.

Rules (enforced by the loader): strength comes only from the body (`body.build` ratios 0.6-1.5; no stat fields); `education` changes inputs only (paths, timing, choice, spacing; no power multipliers); bouts are deterministic per package + `--seed` + version; built-in fighters are read-only templates (copy with `new --from`); never write into the install folder (user folder: `%LOCALAPPDATA%\MiniRing\fighters`, or `--root`, or `VGV_FIGHTER_ROOT`); fighters can bring their own weapon (`weapon/weapon.json` + `body.weapon: "custom"`) and new moves (`moves/<id>.move.json`): shapes, materials and paths only, never damage numbers. Start from `new <id> --from sample-axe` or `--from sample-fists`, or export the built-in moves with `moves <folder>`. Still refused: `extends`, `body/`, and anything but `.luau` in `mind/`.

Loop: `list` → `new <id> --from <built-in>` → edit `<root>/<id>/fighter.json` (schema: `schemas/fighter.schema.json`) → `check <id>` until exit 0 → `bout --red <id> --blue <id> --seed N` (the desktop game lists packages from the same folder after the built-ins; several seeds; `--replay x.mrrep` records it, `replay x.mrrep` verifies it bit-identically, no package needed) → `debug hitlog|bottrace` → `pack <id>` / `import <zip>`.
Every command supports `--json` (envelope schema `vgv-fighter-kit/1`). Exit codes: 0 ok, 1 check failed, 2 usage error, 3 not available in this build (video, card images). `train <id> --drill bag|mitts [--steps --evals --heldout --seconds --seed --dry-run]` trains your own unarmed package on the heavy bag or mitts and writes only held-out-confirmed changes into `education.style` plus one date-free `record` entry (backup in `card/train-backup.json`).


## MCP（エージェントから使う）

```sh
claude mcp add vgv-fighter -- "C:\path\to\vgv-fighter.exe" mcp
```

Claude Desktop の `claude_desktop_config.json`（その他の MCP クライアントも stdio の command / args を指定）:

```json
{"mcpServers":{"vgv-fighter":{"command":"C:\\path\\to\\vgv-fighter.exe","args":["mcp"]}}}
```

`tools/list` に `fighter_list/new/read/edit/render/check/bout/train/pack/import/replay/debug/fit_profile/schema` と `kit_version` が出る。`fighter_edit` の例: `{"id":"my-boxer","edits":[{"path":"name","value":"My Boxer"}]}`。パスはドット区切り。スキーマとゲームの読み込みを両方通ったときだけ書き、組み込みは編集しない。体格を変えるときは profile の身長・体重も同時に整合させる。`fighter_render` は PNG、GPU が無い場合の CPU 肖像は正面のみ。長い操作は progress token と取消しに対応する。結果は通常 CLI と同じ `vgv-fighter-kit/1` の JSON 封筒。

## スタジオの窓（vgv-studio）

同じフォルダに `vgv-studio.exe` があれば、`studio_open` で 3D の窓を開ける。`show(id)` で体を見せ、`fighter_edit` で体格を変えると窓が自動で替わり、変わった部位が光る。`narrate(text)` で今していることを窓に出す（道具を呼ぶと自動でも出る）。`capture` は体の PNG を返す。窓が無くても全部の道具は動く。`vgv-fighter mcp --studio never` で窓を開かない。

`show(id, scene="dummy", dummy="guard")` は相手の入力を `still` / `guard` / `evade` から選ぶ。`play(id, technique, seconds, seed)` は窓が接続されていれば同じ条件の袋打ちを窓でも再生する。窓と MCP は同じファイターフォルダを指定する。

`measure(id, kind="body"|"circulation"|"materials")` は窓なしで生成直後の体を読み、単位つきの JSON を返す。心拍は見た目の換算。窓では C で体質の一時プレビューを切り替える（保存は `fighter_edit`）。M は循環と部位質量の切り替え、N は質量表の次ページ。CT は未実装。
# 窓なしスパーリング

`spar(red, blue, seconds=30, seed=1, dummy=null)` は名簿またはユーザーの ID 同士を試合させる。青をダミーにするには `dummy` に `still`・`guard`・`evade` を指定する。`blue="dummy"` なら標準の素手の体を使う。返る部位別の値は被弾による損傷点で、ボクセル欠損量ではない。窓での操作・記録・動画は未実装。
