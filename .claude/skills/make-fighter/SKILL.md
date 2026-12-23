---
name: make-fighter
description: ファイター（キャラクター）のパッケージを作る・確かめる・戦わせる・調べる・共有するとき（vgv-fighter: new・check・bout・debug・fit-profile・pack・import・train）。新しいキャラを作る、fighter.json を直す、教育を磨いて比べる、パッケージを zip で渡す・受け取る、リリースのキットの動きを確かめるときに使う。
---

# ファイターを作る（vgv-fighter）

説明書は docs/FIGHTER_KIT.md（欄・答えの形・終わりの番号・困ったとき）。リリースの利用者向けは games/MiniRing.FighterKit/release/AGENTS.md。

## 1. 動かし方

- リポジトリの中: `dotnet run --project games/MiniRing.FighterKit -c Release -- <コマンド> --json`（以下 `kit`）。何度も回すなら一度 `dotnet build games/MiniRing.FighterKit -c Release` して `games/MiniRing.FighterKit/bin/Release/net10.0/vgv-fighter.exe`。
- 作業のパッケージは **リポジトリの外**（`--root <scratchpad>/fighters`）に置く。既定の `%LOCALAPPDATA%\MiniRing\fighters` はユーザーの物なので、試しでは使わない。
- 組み込みの名簿（`games/MiniRing/Characters/roster/<id>/`）を直すのはキットの仕事ではない（docs/CHARACTERS.md §5・Arena の `fighter check`）。

## 2. 順番

1. `kit list` → 雛形を選ぶ（体格・はめる物・武器・教科書が近い人）。
2. `kit new <id> --from <雛形> [--textbook <名前>] --name <表示名> --root R`。
3. fighter.json を直す。`body.build` を変えたら `kit fit-profile <id>`。
4. `kit check <id> --json` が exit 0 になるまで（`errors[].field` を直す）。
5. `kit bout --red <id> --blue <相手> --seed 1..N` を種を変えて何本も（1 本で決めない）。
6. なぜ: `kit debug hitlog`（当たり・倒れ）→ `kit debug bottrace`（判断）。同じ試合なので時刻はそのまま使える。もっと深くは Arena の道具（diagnose-bot・diagnose-hits のスキル。組み立ては同じ `CharacterBout.For`）。
   名簿に入ったファイターなら、先に diagnose-strikes スキル（`tools/swinggeom/strikes.py`: 攻め・受けのどの段で失敗しているかを数え、前後を比べる）で直す所を決める。
7. 教育を直すのは入力の側だけ（CLAUDE.md §1.8）。手順・要る試合数・効いた物と効かなかった物は docs/FIGHTER_TRAINING.md を先に読む。採る前に使っていない種で比べ直す。
8. `kit pack <id>` / `kit import <zip>`。

## 3. 守ること

- 体・物理・判断の版を上げる変更をキットに入れない（キットは読むだけ）。共有の処理は本体（`Characters/CharacterBout.cs`・`Diagnostics/*Report.cs`）に置き、Arena とキットの両方から呼ぶ（重ねて書かない）。
- キットは games/MiniRing だけを参照する（Arena・tools/*.py・リポジトリのパスに依らない）。インストールのフォルダに書かない。答えに時計の値を入れない（同じ引数なら同じ JSON・同じ zip）。
- 欄を足したら `schemas/fighter.schema.json` も。`FighterKitSchemaTests` が読み込みとスキーマの違いを見つける。
- コマンド・答えを変えたら docs/FIGHTER_KIT.md と release/AGENTS.md を直す。答えの欄を消す・意味を変えるなら `Kit.OutputSchema` の版を上げる。

## 4. 確かめる

- 速い: `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~FighterKit&TestCategory!=slow"`。slow: `FighterKitBoutTests`・`FighterKitTrainRunTests`。
- リリースの形: `dotnet publish games/MiniRing.FighterKit/MiniRing.FighterKit.csproj -c Release -r win-x64 --self-contained true -o <リポジトリの外>` → 発行したフォルダの exe だけで、新しい `--root` で new → check → bout → pack → 別の root へ import（docs/FIGHTER_KIT.md §7）。
- `train` は対戦場の trainlab と同じ練習（本体の `Training/DrillTraining.cs`）。練習の中身を変えたら両方が変わる。書き込みの往復は `FighterKitTrainTests`（速い）、実際に回すのは `FighterKitTrainRunTests`（slow）。

## 5. MCP から使う

vgv-fighter mcp を stdio サーバーとして登録する。tools/list に作成・読取・編集・画像・検証・試合・練習・共有の道具が出る（docs/FIGHTER_KIT.md の MCP 節）。fighter_edit はドット区切りの edits をまとめて検証してから保存し、体格とプロフィールの整合も確かめる。fighter_render は PNG を返す。長い処理は進捗と取消しを使える。