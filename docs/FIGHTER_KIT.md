# ファイターキット（vgv-fighter）

AI エージェントがファイター（キャラクター）を **作る・確かめる・戦わせる・調べる・共有する** ための道具の説明書です。
ユーザーの依頼（2026-12-11）:「キャラクターを作成するためのツール、デバッグやトレーニングも含めて AI エージェント用に整備して。ドキュメントも。リリースされても使えるようにして。」

- 道具は **ゲームの横に置く 1 つの実行ファイル** `vgv-fighter`（`games/MiniRing.FighterKit`）。自己完結で発行するので、リリースでは .NET SDK もこのリポジトリも要りません。
- ゲームの本体（`games/MiniRing`）だけを使います。開発用の対戦場（`games/MiniRing.Arena`）・`tools/*.py`・リポジトリのパスには依りません。
- 試合は変えません（読むだけ）。体・材料・判断の版（`Fighter.BodyVersion`・`MaterialTable.Version`・`BoxerBot.LogicVersion`）は上げていません。
- パッケージの形は [plans/FIGHTER_PACKAGE_DESIGN.md](plans/FIGHTER_PACKAGE_DESIGN.md)（段 P0 の記録は §8、キットの記録は §9）。

目次: 1 考え方 ／ 2 置き場所 ／ 3 fighter.json の欄 ／ 4 答えの形と終わりの番号 ／ 5 コマンド ／ 6 エージェントの手順 ／ 7 発行（リリース） ／ 8 開発用だけの物 ／ 9 困ったとき

---

## 1. 考え方（ゲームの軸、CLAUDE.md §1。キットはこれを読み込みで守らせる）

| 軸 | キットでの形 |
|---|---|
| 強さは体から（§1.7） | 体は `body.build` の比（0.6〜1.5）・はめる物・武器だけ。筋力は筋肉の断面、質量は体積から物理で出る。能力値の欄は無く、知らない欄は断る |
| 教育は入力だけ（§1.8） | `education` は教科書（`textbook`）からの差分で、技の経路・タイミング・選び方・間合いだけ。威力の倍率は無い。`train` も `education.style` と `record` にしか書かない |
| 場合分けをしない（§1.3） | ファイターごとの違いはファイルの値。キットにもキャラの名前・分岐は無い（相手の既定は「名簿の並びで最初の別の人」） |
| 決定的（§1.6） | 同じパッケージ・同じ種・同じ版なら試合はビット単位で同じ。`check` が 2 回回して毎秒のチェックサムで確かめる。答えに時計の値を入れない（同じ引数なら同じ JSON・同じ zip） |
| 組み込みは雛形 | 名簿の 29 人は読むだけ。`new --from` で写してから直す。組み込みと同じ id は作れない・取り込めない |

## 2. 置き場所

| 物 | 場所 |
|---|---|
| キット | ゲームのインストールのフォルダの中（`vgv-fighter.exe`・`AGENTS.md`・`schemas/fighter.schema.json`）。**キットはここに書かない**（`--root`・`--out` がここを指すと断る） |
| 自分のパッケージ（ユーザーのフォルダ） | 既定 `%LOCALAPPDATA%\MiniRing\fighters\<id>\`（キャラメイク・キャンペーンと同じ `MiniRing` の下）。`--root <フォルダ>` か環境変数 `VGV_FIGHTER_ROOT` で変える |
| ゲームが読む | デスクトップのゲームは起動のときに同じユーザーのフォルダ（`VGV_FIGHTER_ROOT` も同じ）を同じ厳しい読み込みで読み、読めた人を **組み込みの後ろに並べて選びに出します**（`Characters/UserFighters.cs`）。読めない物は外し、メニューの知らせの行に何人をなぜ外したかを出します（落ちない）。直したらゲームを起動し直す |
| 1 つのパッケージ | `<id>/fighter.json`（目録）と `<id>/card/`（`check` の報告。中身のハッシュの外）。`mind/*.luau` は脳のスクリプト（§3.1）。`weapon/` はオリジナルの武器（§3.2）、`moves/*.move.json` は技（§3.3）。`body/` と `mind/` の .luau 以外は予約（置くと、どの段で使えるかを言って断る） |
| 調べ道具の出力 | `--out` の接頭辞（無ければ今のフォルダ） |

`<id>` を書く所には、パス（パッケージのフォルダ・`fighter.json`・`<id>.json`）も書けます。探す順は **パス → ユーザーのフォルダ → 組み込みの名簿**。

## 3. fighter.json の欄（形式 1）

形の写しは `schemas/fighter.schema.json`（JSON Schema 2020-12）。**最終の判定はゲームの読み込み**で、スキーマとの一致はテスト（`FighterKitSchemaTests`: 組み込みの 29 人・名前の表・欄・範囲・断る直し方）が確かめます。欄の名前はこの綴り（camelCase）で書きます（読み込みは大文字・小文字を区別しないが、スキーマは区別する）。

| 欄 | 必須 | 意味・範囲 |
|---|---|---|
| `format` | ○ | `1`〜`3`（このビルドが読む形式の版。2 は `body.oneHanded`、3 は `body.offWeapon` を使う目録。`new`・`pack` は使う欄に足りる古い方の版で書く） |
| `id` | ○ | フォルダ名と同じ。`^[a-z0-9_-]{1,64}$`。組み込みと重ねられない |
| `order` | ○ | 名簿の並び（整数）。`new` は 1000 |
| `name`・`reading`・`hudName`・`origin`・`tagline` | ○ | 表示名・読み・画面の短い名前・出身・一行紹介（空でない文字） |
| `country` | ○ | 国の id（旗）: argentina・australia・brazil・cuba・france・germany・india・ireland・japan・kazakhstan・korea・mexico・philippines・russia・southafrica・thailand・uk・ukraine・usa・uzbekistan |
| `org` | | 団体 `wvc`（既定）・`vfc`・`ivf`（docs/ORGS.md） |
| `look` | ○ | `skin`・`hair`・`eyes`（RGB、各 0〜1）・`hairstyle`（Full・Bald・Crop・Mohawk・Afro）・`brows`・`beard`（真偽）・`parts`（顔の値、下の表）。見た目だけ |
| `face` | | 顔の部品の重み `parts.{部位}.{部品 id: 重み}`・`values`（顔の値）・`skin`・`hair`・`iris`。無ければ id と look から決まる |
| `body.build` | ○ | `height`・`arms`・`legs`・`muscle`（基準の体の比、0.6〜1.5）・`fourLegged`（四足）・`extraLegPairs`（四足だけ 0〜2）。**強さはここから** |
| `body.wear` | ○ | glove・none・knuckles・katar・gauntlet・tonfa・shield・sickle-claw |
| `body.weapon` | | null・katana・longsword・ironSword・club・staff・jo・bat・`catalog:<id>`（武器カタログの 120 本、[WEAPON_CATALOG.md](WEAPON_CATALOG.md)）・custom（`weapon/` の武器。`weapon/` があるのに custom でない、またはその逆は断る） |
| `body.oneHanded` | | `true` で刀・ロングソードを片手持ち（左手は空けて腰の後ろ。型は片手の型）。**`"format": 2` か `3` が要る**。刀・ロングソード以外に付けると断る |
| `body.offWeapon` | | 左手に持つ 2 本目の武器（二刀流。片手で持てる刀剣）。**`"format": 3` と `"oneHanded": true` が要る** |
| `body.conditions`・`body.tissues` | | 体の状態の束（heart-failure・osteoporosis・trained-heart）と組織ごとの係数（docs/plans/BODY_CONDITION_PLAN.md） |
| `textbook` | ○ | 教科書: boxer・outboxer・swarmer・counter・slugger・jabber・champion-v1・champion・karate・taekwondo・muaythai・tonfa・jujutsu |
| `education.style` | | 教科書への上書き（鍵は `BotStyle` の欄の名前。綴り・範囲は読み込みが確かめる。docs/BOTS.md・docs/CHARACTERS.md §5） |
| `education.vs` | | 相手の id ごとの上書き（組み込みか、同じユーザーのフォルダの id） |
| `education.weaponBot` | | 武器のボットへの上書き（武器を握る人だけ） |
| `mind.controller` | | 入力元 boxer・swordsman・club・claw・jujutsu。自動の選び方と同じか、組み技の教科書を持つ人の boxer だけ |
| `mind.scripts` | | 脳のスクリプト（Luau）の入口 1 本 `["mind/brain.luau"]`（§3.1）。パッケージ（フォルダ）でだけ読める |
| `extends` | | 予約（段 P1）。書くと断る |
| `profile` | | 紹介と実況の資料。`age` 16〜70、`heightCm`・`weightKg` は **体から決まる値と同じ**（違えば断る。`fit-profile` で直る）、`fightRecord`（wins・losses・draws・kos、kos ≤ wins）、文字の欄と文字の並び（career・strengths・weaknesses・hobbies・episodes・commentaryNotes、どれも空でない） |
| `moves` | | 自分の技の並び（中身は `moves/*.move.json` と同じ）。1 つのファイルのキャラ用。パッケージでは `moves/` のフォルダを使う（両方には書けない） |
| `record` | | 育ちの記録（`train` が 1 件ずつ足す: §5.5） |
| `locales` | | 言語ごとの上書き（`en` など）。`new` は外す（雛形の名前が残るため） |

顔の値（`look.parts`・`face.values`）の範囲: eyeSpacing 0.7〜1.4・nose 0.75〜1.3・jaw 0.75〜1.3・eyeSize 0.7〜1.35・eyeHeight −0.2〜0.2・eyeTilt −0.45〜0.45・browHeight −0.12〜0.12・browTilt −0.5〜0.5・browThickness 0.6〜1.8・noseWidth 0.6〜1.7・noseLength 0.5〜1.8・mouthWidth 0.5〜1.6・mouthHeight −0.14〜0.14・lips 0.4〜2.2・earSize 0.6〜1.5・earHeight −0.1〜0.1・jawWidth 0.7〜1.35・cheekbones 0.5〜1.8・hairline −0.25〜0.12・faceWidth 0.8〜1.25・browRidge 0〜2・freckles 0〜1。

### 3.1 脳のスクリプト（mind/brain.luau）

ファイターは「状況を入れて行動を出す」箱で、中身を Luau で書ける（計画と記録は `docs/plans/LUAU_BRAIN_PLAN.md`）。書かなければ教科書と教育のボットのまま。

```lua
-- 突きだけの剣士: 遠いうちは構えて待ち、近づいたら突く。0.15 秒ごとに考える。
return {
  interval = 0.15,
  decide = function(s)
    if s.distance > 2.4 then return hold() end
    return strike("flow-tsuki")
  end,
}
```

- スクリプトは `function(sense)` か `{ decide = function(sense), interval = 0〜5 }` を返す。`interval` は判断の拍子 [s]（0 = 毎フレーム）。拍子の間は前の判断を続ける。
- 返す物: `rules()`（教科書と教育のボットに任せる）・`strike(name)`（次の技をこれに。剣士は型の名前、拳は連打の表の名前）・`hold()`（新しく打たずに構える）・`move(forward, right)` と `approach()`・`retreat()`・`circle(side)`（打たずに足だけ）・12 個の数の配列（生の層。`BrainControl.RawFields`）。
- 見込みの守り（武器の剣士だけ、docs/WEAPON_DEFENSE.md §20.6）: 行動に `guess(action, on)` を添えると、相手の打ちを読めていない間に「今振られたら」の打ちを守るかを脳が決める（`on` を省けば使う、添えなければ教育の `Guess` のまま。次の判断まで続く）。材料は sense の `guessTime`（今振られたら着く時間 [s]）と `escapeTime`（その届く範囲の外へ歩いて出る時間 [s]）。届く範囲の外・拳のファイターでは 99。例: `return guess(rules(), s.guessTime < s.escapeTime)`。
- 部品: `linear(sense, w)`（重みの和）・`pick(scores, temperature)`（softmax で引く）。見本は `games/MiniRing/Brains/examples/policy.luau`。目録の `mind.params`（名前 → 数）がスクリプトの `params` になる。
- 読める物: `sense` の 26 欄（`BrainControl.SenseFields`: 間合い・自分と相手の体・相手の刃の先・場の縁・技の途中か・見込みの 2 つの時間）、全局 `techniques`（使える技の名前）・`ranges`（技の間合い [m]）・`params`、`rand()`（試合の種から決まる 0〜1）。
- 砂場: 時計（`os`）・`math.random` は無い（試合が同じ種で同じになるように）。全局は書き換えられない。1 回の判断の命令の数に上限（無限ループは止まる）。
- 読み込みのときに組んで確かめる。組めない・知らない技の名前は、理由（と使える技の一覧）つきで止まる。スクリプトはパッケージのハッシュに入る（記録の再生は同じ脳でだけ一致）。

### 3.2 オリジナルの武器（weapon/weapon.json、2026-12-22）

`WeaponFile`（形の書き方と検査）→ `WeaponDesign`（格子・質量・握り・打つ端・刃・振り方）。書き方と例は配布の `AGENTS.md`、見本は `release/samples/sample-axe`。

- **強さは書けない**（CLAUDE.md §1.7）: 書くのは形・材質の名前・握る所・振り方の借り先だけ。質量は体積 × 材料の密度、切れ味は研いだ楔（`plate` の `bevel`）と材質、折れやすさは断面から出る。
- **座標** [m]: X = 長い向き（打つ端が +X）、Y = 刃の幅（片刃は −Y）、Z = 厚さ、柄の芯は Y = Z = 0。セルは 3.5〜7.5 mm（既定 3.5）、全長 0.2〜2.2 m、質量 0.1〜8 kg、格子 600 万セル・中身 6 万セルまで。つながっていない部品・握れない太さの柄・薄すぎる刃は、欄の名前を言って断る。
- **刃の楔は薄い所だけに効く**（`EdgeSection.ThinPartsOnly`）: 斧の柄が刃として切れない。組み込みの刀剣は今までの計算のまま。
- **振り方**は組み込みの武器（`handling`）から借りる: 型・構え・両手の間隔・ボット。長さの違いは間合いに足す（`FormSwordsman.LengthShortfall`）。
- **しなり**（`flex` [N/m]、20〜10000、省けば固い）: 竹刀・鞭のようにたわむ武器。当たる時間が延びて、打つ力が小さくなる。
- **番号は中身のハッシュ**: `WeaponKind` の一覧には足さず、読んだ武器を登録簿に置く。同じ中身なら同じ武器で、書式（改行・空白）には依らない。
- **記録は武器の中身ごと持つ**（リプレイの形式 26、`ReplayMatchSettings.CustomWeapons`）: パッケージが無い所でも再生できる。
- 使えない物: はめる武器（グローブ・爪の形）・鎖など関節のある武器・両手に 1 本ずつ・焼き切る刃。人の操作（意図操作）では借りた武器と同じ操作になる。

### 3.3 新しい技（moves/*.move.json、2026-12-22）

- 組み込みと同じ id は**差し替え**、違う id は**新しい技**。`kind` は `punch`（拳）・`combo`（連打）・`flow`（武器の型）。
- 新しい拳・連打は、**教育を重ねる前の教科書に足す**（`FighterMoves.AddTo`）。だから `education.style.ComboWeights`・`FinishCombos`・回避からの返し（`Defenses.*.Counter*`）に新しい名前を書ける。武器の型は `education.weaponBot.TechniqueWeights`。脳（Luau）からも名前で呼べる。
- 重みを書かなければ 1。組み込みの拳の差し替えは今まで通り教育の後に効く。
- 新しい拳は人の操作のボタンには割り当てない（ボット・脳が使う）。蹴り・肘・組み技・棒の型はファイルでは書けない（棒の武器にも `flow` は足せる）。
- 新しい技はファイル名と `id` が同じでないと断る。ファイル名ごと綴りを間違えた組み込みの名前は新しい技として読まれる。`check` の `moves`・`weapon` の段が新しい技の名前を必ず出す。
- 雛形: `vgv-fighter moves <フォルダ>`、見本 `release/samples/sample-fists`（`gazelle-hook` と `leap-and-cross`）・`sample-axe`（`wood-splitter`）。

## 4. 答えの形と終わりの番号

どのコマンドも `--json` で 1 つの JSON を書きます（形の版 `vgv-fighter-kit/1`。欄を消す・意味を変えるときだけ版を上げる）。

```json
{
  "schema": "vgv-fighter-kit/1",
  "command": "check",
  "ok": false,
  "exitCode": 1,
  "versions": { "kit": "1.0.0+…", "packageFormat": 1, "body": 128, "material": 4, "logic": 82, "replay": 16 },
  "result": { … コマンドごと … },
  "warnings": [ { "code": "hits", "message": "…", "messageEn": "…" } ],
  "errors": [ { "code": "schema", "message": "body.build.height = 1.9 は 1.5 以下にしてください。", "messageEn": "body.build.height = 1.9 must be <= 1.5.",
                "file": "C:\\…\\kit-bad\\fighter.json", "field": "body.build.height" } ]
}
```

| 終わりの番号 | 意味 |
|---|---|
| 0 | 成功 |
| 1 | 確かめた結果が不合格（スキーマ・読み込み・ドリル・決定性・zip の検証） |
| 2 | 使い方の誤り（引数・知らない id・組み込みと重なる id・既にある・インストールのフォルダに書こうとした） |
| 3 | このビルドではまだ使えない（`bout --video`） |

誤りの `code`: usage・schema・load・stand・bout・determinism・self-weapon・zip・hash・template・train-regressed・train-roundtrip・video-unavailable・io（書けない・読めない、1）・invalid（壊れた JSON・zip、1）。注意（`warnings`）の `code`: techniques・hits・self-weapon・no-bot・train-nothing-held。対話の問いは出しません。
上書きは `--force` のときだけで、しかも上書きされる側が **パッケージ（fighter.json のあるフォルダ）のときだけ**（ほかのフォルダは `--force` でも消さない）。入れ替えは「古い物を `.old-<id>` へ → 新しい物を置く → 古い物を消す」で、途中で失敗したら古い物を戻します。書き出す先（`--out`・`--report`）の無い親のフォルダは作ります。

## 5. コマンド

共通: `--json`・`--root <ユーザーのフォルダ>`・`help`。

### 5.1 new — 雛形から作る

```
vgv-fighter new <id> --from <組み込み|自分の id|見本の id> [--textbook <名前>] [--name <表示名>] [--force]
```

雛形の目録を写し、`id`・`order`（1000）・`name`/`reading`/`hudName`（`--name` か id）を新しくし、`record` を空に、`locales` を外します。体・顔・紹介・教育は雛形のまま（直すのはエージェント）。
`--textbook` なら教科書を替え、教育を空にし、`mind` を外します（前の教科書への差分は意味を失う）。書いた物を一時のフォルダで読み込んでから置きます（読めない物を残さない）。
雛形がフォルダのパッケージ（自分の物・見本）なら、`weapon/`・`moves/`（`mind` を残すなら `mind/` も）を一緒に写します。

`result`: `fighter`（id・name・source・directory・hash・textbook・controller・weapon・wear）・`template`・`manifest`。

### 5.2 check — 確かめる

```
vgv-fighter check <id|パス> [--vs <組み込みの id>] [--seconds 8] [--seed 1] [--stand-seconds 4] [--quick] [--report <フォルダ>]
```

| 段 | 合格 | 不合格・注意 |
|---|---|---|
| schema | スキーマに合う | 欄の場所つきで fail（読み込みが通っても、スキーマに合わなければ fail: 大文字・小文字の違いなど） |
| load | ゲームの読み込みが通る | fail（文と、分かれば欄の場所） |
| stand | 抵抗しない入力元（立って相手を向き、腕を下ろす）で `--stand-seconds` 秒、一度も倒れない | fail（体格・はめる物・武器を見直す） |
| bout | `--vs`（既定は名簿で最初の別の人）と `--seconds` 秒、例外なく回る | fail（例外の文） |
| techniques | 技ごとの出した数・当てた数（拳・蹴りのボットだけ。武器のボットは当たりの数だけ） | 何も出さない・当たらないなら warn（相手と種による。不合格にしない） |
| self-weapon | 握った武器が自分の体を削らない | 削ったら fail、触れただけなら warn。武器が無ければ skip |
| determinism | 同じ種の 2 回で、終わりと毎秒のチェックサムが全部同じ | fail（ゲームの不具合。パッケージでは直せない） |
| cards | — | このビルドでは skip（絵は開発用、§8） |

`--quick` は 4 秒の試合・2 秒の立つドリル。ユーザーのフォルダのパッケージなら報告を `card/check.json`・`card/check.md` に書きます（card/ はハッシュの外なので、確かめてもハッシュは変わらない）。

`result`: `target`・`steps[]`（name・status・detail・data）・`fighter`・`opponent`・`bout`（§5.3 と同じ形）・`passed`・`report`。試合由来の段には、ID 指定かつ 300 秒以下のとき `scene`（spar の red・blue・seed・seconds）を足します。同じルートのパッケージが必要です。立つ・読み込み・スキーマの場面は未対応です。MCP の `fighter_check` は `scenes` 引数を受け付け、場面が利用可能なら返します。

`drill-attack` は対象の体とスタイルで攻撃ドリルの技 1・溜め 0.08・間合い 1.05 を 1 本、標準の受け手に対して計測します。`drill-guard` は既存の刀の型 kesa による頭・胸への各 1 試行を集計します（照準 Gain 1・Lead 0.4・MaxShift 1.4・ForwardGain 0.5）。各試行は 4 秒、種は check の指定値です。対象のスタイルに従うため守り手も攻撃する場合があります。各段の `scene` の `type`, `fighter`, `seed`, `seconds` を MCP の `drill_scene` に渡すと窓なしで同じ `data` を再計算できます。パッケージの内容とゲームの版は計測時と同じものが必要です。

### 5.3 bout — 試合を回す

```
vgv-fighter bout --red <id|パス> --blue <id|パス> [--seconds 30] [--seed 1] [--out result.json] [--replay x.mrrep]
vgv-fighter replay <x.mrrep>
```

`--replay` は試合の記録（ゲームと同じ `.mrrep`）を書きます（記録しても試合は変わらない）。記録は解決済みの値（体・顔・教科書に教育を重ねたスタイル・武器の型）を持つので、**パッケージを消しても・受け取った人がパッケージを持っていなくても**再生できます（印としてパッケージの id とハッシュも持つ）。
`replay` は記録を最後まで再生し、1 秒ごとのチェックサムが全部一致するか（ビット単位で同じ試合か）を確かめます（`result`: steps・checksums・checksumsMatched・firstDivergence・reproduced・packages）。ずれたら終わりの番号 1、体・材料・判断の版が違う記録は読めずに 1（code `replay`）。ゲームのリプレイの画面でも見られます（docs/REPLAY.md、記録の版 17）。

名簿のリーグ（開発用の `rosterleague`）と同じ組み立て（`CharacterBout.For`、ゲームの中の 1 か所）で、描かずに回します。組み込みどうしならリーグと同じ試合です（テスト `FighterKitBoutTests`）。

```json
"bout": {
  "red":  { "id": "rk-test", "roundsWon": 0, "hits": 8, "damage": 19.0, "knockdowns": 0, "bonesBroken": 0, "severs": 0,
            "selfWeaponHits": 0, "selfWeaponCells": 0, "selfWeaponDamage": 0, "downSeconds": 0, "dead": false,
            "techniques": { "Jab": { "thrown": 3, "landed": 1, "damage": 2.1 } } },
  "blue": { … },
  "seed": 2, "seconds": 10, "winner": "rk-test", "checksum": "88684647abba0995", "trail": "…毎秒のチェックサムの頭 4 桁…"
}
```

勝ちは取ったラウンド（K.O.）の数、同じなら与えた量の差（5 % 以内は引き分け: `BoutResult.Winner`）。**1 本の勝ち負けは偶然が大きい**ので、比べるときは種を変えて何本も回します。`--video` はこのビルドでは使えません（終わりの番号 3）。

### 5.4 debug — 調べる（試合を変えない）

```
vgv-fighter debug bottrace --red <id> --blue <id> [--who red|blue] [--seed 1] [--seconds 12] [--from s] [--to s] [--out <接頭辞>]
vgv-fighter debug hitlog   --red <id> --blue <id> [--who red|blue|both] [--kinds hits,cuts,touches,bones,ko] [--seed] [--seconds] [--from] [--to] [--out <接頭辞>]
vgv-fighter debug tools
```

- `bout` と同じ試合（同じ組み立て・同じ 1/60 s の刻み）なので、`bout` で見た時刻をそのまま見られます。
- bottrace: 1 人のボットの毎歩の判断の材料（間合い・目指す間合い・危険度・開き・スタミナ・相手の読み）と、乱数で選んだ所（候補・重み・引いた値・結果）を `<接頭辞>.bottrace.jsonl`、要約を `.bottrace.txt`（中身の説明は docs/BOT_TRACE.md）。拳・蹴りのボットだけ（武器・爪のボットは記録が空 → warn `no-bot`）。時刻は 1/60 s 刻み。
- hitlog: 打撃・接触（削れた材質・圧力・止まったか）・骨折・倒れの年表を `<接頭辞>.hits.csv`、要約（エネルギーの大きい打撃・倒れる前 2.5 秒・骨折の原因の見込み）を `.hits.txt`（docs/HIT_LOG.md）。
- `debug tools` は、このビルドで使える物と開発用だけの物（§8）の一覧。

### 5.5 train — 練習で教育を育てる

```
vgv-fighter train <自分の id> --drill bag|mitts [--steps N] [--evals N] [--heldout N] [--seconds S] [--seed N] [--dry-run]
```

対戦場の `trainlab`（docs/plans/BOXER_TRAINING_PLAN.md）と同じ練習を、自分のパッケージの体（`body.build`）と解決したスタイル（教科書 ＋ `education.style`）で回します（本体の `Training/DrillTraining.cs` の `BagTraining`・`MittTraining`。対戦場もここを呼ぶ）。

| 引数 | bag の既定 | mitts の既定 | 意味 |
|---|---|---|---|
| `--steps` | 12 | 24 | 一歩の数（1〜200） |
| `--evals` | 8 | 12 | 一歩ごとの新しい種の数（前後を同じ種で比べる。2〜64） |
| `--heldout` | 16 | 24 | 比べ直しに使う、練習で使わなかった種の数（2〜64） |
| `--seconds` | 15 | 12 | 1 回の測りの長さ [s]（2〜60。ミットの守りの一歩はこの 1.6 倍） |
| `--seed` | 1 | 1 | 種の元（1〜20000。一歩 i の種は `seed×100000 (+50000: mitts) + i×evals` から、使わなかった種は `seed×1000 + 500`（bag）/`+700`（mitts）から） |

- **bag**: 拳の値（技ごとの経路の値と打つ間合い `AttackRange`）を、袋に入る打った 1 本あたりのエネルギーへ。**mitts**: 拳の値はミットのエネルギーへ、守りの値（守りごとの時間・頭の動き・選び方と守りの率 `DefenseRate`）はトレーナーの返しをかわした割合へ、教科書の練習の個性（`Training.DefenseShare`）の割合で交互に。
- 一歩ごとに新しい種で前後を測り、個性の慎重さ × 標準誤差を超えて良くなれば採る。採った一歩は、その一歩だけの前後を使わなかった種で比べ直す。**書くのは、使わなかった種でも良かった（差の 95 % 区間が 0 より上）一歩だけ**を採った順に重ねた物（CLAUDE.md §1.8: その種に合わせ込んだだけの教育を採らない）。値の範囲は練習と同じ関数で収める。
- 書く所は `fighter.json` の `education.style`（深く重ねる: `{"Punches": {"Cross": {"StepIn": 0.43}}, "AttackRange": 0.95, "Defenses": {"Slip": {"Duration": 0.31}}}`。打つ間合いを上げると、スタイルの確かめが構えて待つ間合い `NeutralRange` も押し上げるので、そのときは `NeutralRange` も入る）と `record` の 1 件だけ。持ちこたえた一歩は「前 → 後」の幅として重ねる（間の捨てた一歩の分は持ち込まない）。体・材料・威力の倍率・名前・顔には触れない。値は丸めない（読み直したスタイルが練習の後とビット単位で同じ）。
- `record` に足す 1 件（日時なし: 同じ引数・同じ版なら同じファイル）:
  `{ "kind": "train", "drill", "seed", "steps", "evals", "seconds", "stepSeedBase", "heldOutSeeds": [...], "accepted", "held", "changes": [{ "key": "Punches.Cross.StepIn", "from", "to" }], "measures": [{ "name", "part", "unit", "before", "after", "diff", "ciLow", "ciHigh", "n" }], "kit", "body", "material", "logic" }`。
  `measures` は書いた教育の前後を使わなかった種で比べた量: bag は変わった技ごとの `bagEnergyPerThrow`（J、`part` が null なら鍛える技の平均）、mitts は `mittEvadeRate`（割合）と `mittEnergyPerThrow`（J、ふつうの 1 セット）。
- 書く前の目録を `card/train-backup.json` に写す（`card/` はハッシュに入らない。注釈は書き戻すと消えるので、元はここに残る）。一時のフォルダで読み込みと「読み直したスタイル = 練習の後」を確かめてから入れ替える（失敗したら何も変えない: `load`・`train-roundtrip`、1）。
- 使わなかった種でも良かった一歩が無ければ、教育は変えず `record` だけ足して 0（注意 `train-nothing-held`）。持ちこたえた一歩を重ねた結果が使わなかった種ではっきり悪い（区間の上端 < 0）なら書かずに 1（`train-regressed`）。`--dry-run` は練習して差分と記録の案を `result` に出すだけ。
- 断る（2）: 組み込みのファイター（`new --from` で写してから）、武器を握るファイター（袋とミットは拳の練習。`education.weaponBot` は手で）、引数の誤り。
- 進み具合（一歩ごとの 1 行）は標準エラーに出す（`--json` の答えは標準出力の 1 つだけ）。
- 時間: 一歩ごとに `--seconds` 秒の袋打ち（ミット打ち）を前後 2 × `--evals` 回、採った一歩ごとに 2 × `--heldout` 回回す（4 つずつ並べて）。`--steps 6 --evals 4 --heldout 8 --seconds 6` で約 1 分、既定の bag で 10 分ほど（見込み）、mitts はその数倍（2026-12-11、この PC）。短い練習は持ちこたえる一歩が少ない（種が少ないと区間が広い）。
- 結果の `result`: `fighter`・`drill`・`educationDelta`・`record`・`dryRun`、書いたなら `manifest`・`backup`・`hash`（新しいパッケージのハッシュ）。練習の動画は開発用だけ（対戦場の `trainlab --video`、§8）。

### 5.6 fit-profile — 紹介の身長・体重を体に合わせる

```
vgv-fighter fit-profile <自分の id>
```

`body.build` を直すと `profile.heightCm`・`weightKg` が体と合わなくなり、読み込みが断ります（見た目と強さを体から出すため）。これで体から決まる値に書き直します。

### 5.7 pack / import — 共有の zip

```
vgv-fighter pack <自分の id> [--out <id>.zip]
vgv-fighter import <zip> [--force]
```

- pack: 読み込みとスキーマを通る自分のパッケージだけ。zip の中身は `vgv-package.json`（`schema: vgv-fighter-package/1`・id・中身のハッシュ・形式・体と判断の版）と `<id>/…`（card/ を除く）。同じ中身なら同じ zip（時刻を固定・名前の順。ただし同じ OS・同じ .NET の中で。import が確かめるのは zip のバイトでなく中身のハッシュ）。`--out` はパッケージのフォルダの中に置けない（中に zip があると読めなくなる）。
- import: 項目は `vgv-package.json` と `<id>/` の下だけ（親へ出るパス・絶対パスは断る）、項目 256 個・1 つ 8 MB・合計 32 MB まで、組み込みの id は断る、既にあれば `--force` が要る、スキーマ・読み込み・**ハッシュの一致**を確かめてから置く。どれかが駄目なら何も残さない。card/ は取り込まない（受け取った側で `check` し直す）。

### 5.8 list・moves・schema・version

- `moves <フォルダ>`: 組み込みの技 29 個を技のファイルに書き出す（空の・無いフォルダだけ）。新しい技の雛形（§3.3）。
- `list`: 組み込みの名簿（雛形）・教科書・見本（`samples`）・自分のパッケージ（読めない物は理由つき）。
- `schema [--out <file>]`: 目録のスキーマ（実行ファイルに埋め込んだ物。横の `schemas/` と同じ）。
- `version`: キット・パッケージの形式・体・材料・判断・記録の版。

## 6. エージェントの手順

```
list → new → 直す → check（exit 0 まで）→ bout（種を変えて何本も）→ debug（なぜ）→ 直す → … → pack
```

1. `list --json` で雛形を選ぶ: 体格・はめる物・武器・教科書が近い人。
2. `new <id> --from <雛形> [--textbook …] --name …`。
3. `fighter.json` を直す: 名前・`profile`（紹介を新しい人に）・`look`・`face`。体（`body.build`）を変えたら `fit-profile <id>`。
4. `check <id> --json`。`errors[].field` の欄を直す。exit 0 まで。
5. `bout --red <id> --blue <相手> --seed 1..N --json` を何本か。勝率・当たり・ダウンを見る。
6. 思うように動かなければ `debug hitlog`（何が当たったか・なぜ倒れたか）と `debug bottrace`（なぜその技・その間合いを選んだか）。
7. `education` を直す（入力の側だけ）。直したら 4 から。**使っていない種でも比べ直してから**採る（その種に合わせ込んだだけの値を採らない、§1.8）。
8. `pack <id>` で共有。受け取った側は `import` → `check`。

やってはいけないこと: 能力値の欄を作る（断られる）・組み込みを直す（読むだけ）・インストールのフォルダに書く・1 本の試合で良し悪しを決める。

## 7. 発行（リリース）

```
dotnet publish games/MiniRing.FighterKit/MiniRing.FighterKit.csproj -c Release -r win-x64 --self-contained true -o <出力のフォルダ>
```

- 出力（約 240 ファイル・106 MB。.NET の実行環境ごと）: `vgv-fighter.exe`・`AGENTS.md`（どの AI エージェントにも向けた短い説明。中身は `games/MiniRing.FighterKit/release/AGENTS.md`）・`schemas/fighter.schema.json`・ゲーム本体の DLL。
- ゲームのインストールのフォルダに一緒に置く想定（ゲームの発行の手順はまだ無い。§9 の未決）。
- 本体が参照する `Aigis.Player` が実行ファイルの計画なので、`-r` つきの発行で同じ名前の出力が 2 つ出ます。キットはそれを使わないので `ErrorOnDuplicatePublishOutputFiles=false`（csproj に理由）。
- 確かめ方（2026-12-11、§10）: 発行したフォルダだけで、`dotnet` を PATH から外し、リポジトリの外の新しいユーザーのフォルダで new → check → bout --replay → debug hitlog → pack → 別のフォルダへ import → check → 元のフォルダを消して replay（記録どおり）→ new（教科書 swarmer）→ train --drill bag（短い: `--steps 6 --evals 4 --heldout 8 --seconds 6 --seed 1`）→ check → bout → train --dry-run → 組み込みの train（2）→ 組み込みの id で new（2）。

## 8. 開発用だけの物（リリースのキットに無い）

| 道具 | 無い理由 | 代わり |
|---|---|---|
| motioncard・motionaudit | 絵は Python（`tools/motioncard.py`）、対戦場の道具 | check の段の数字 |
| balance | 対戦場の道具と `tools/balancecard.py` | check の stand |
| statedump | 対戦場の道具と `tools/statediff.py` | bout のチェックサムと毎秒の道筋 |
| video・カードの絵 | GPU の描画と ffmpeg、対戦場の `video` | — |
| attacklab・drill・formlab | 対戦場のドリル | check の techniques |
| rosterleague・cmatune | 対戦場 | bout を種を変えて回す（練習の比べ直しは train が本体の PairedEvaluation で行う） |

リポジトリの中のエージェントは、これらを `dotnet run --project games/MiniRing.Arena -c Release -- …` で使えます（docs/TOOLS.md）。キットの試合はリーグと同じ組み立てなので、時刻・種はそのまま持っていけます。

## 9. 困ったとき

| 症状 | 見る所 |
|---|---|
| `load` の fail「profile の身長・体重（…）が見えている体（…）と合いません」 | `fit-profile <id>` |
| `schema` の fail「… は知らない欄です」 | 綴りと大文字・小文字（camelCase）。能力値の欄は作れない |
| 「education.vs の相手 'x' は名簿にいません」 | 組み込みか、同じユーザーのフォルダの id だけ |
| 「mind.controller 'x' はこの体と教科書では選べません」 | `mind` を外す（自動）。差し替えは段 P2 |
| 「… は段 P1/P3 のための予約」 | `extends`・`body/`・`mind/mind.json` を外す |
| stand の fail | 体格の比（脚・身長）・はめる物・武器を雛形に近づける |
| techniques・hits の warn | `--vs`・`--seed` を変える。`debug bottrace` で間合い（`distR` と `desired`）を見る |
| determinism の fail | ゲームの不具合。報告する（パッケージでは直せない） |
| 終わりの番号 2「インストールのフォルダの中」 | `--root`・`--out` をユーザーのフォルダへ |
| 終わりの番号 3 | `--video` はこのビルドでは使えない |
| train が `train-nothing-held` | 短い練習では区間が広い。`--steps`・`--evals`・`--heldout` を増やすか別の `--seed` |

---


## MCP（S0）

`vgv-fighter mcp` は標準入出力の MCP サーバー。標準出力は JSON-RPC 専用、ログは標準エラー。公式 C# SDK `ModelContextProtocol 2.3.1` を使う。パスは配布した実行ファイルに合わせる。

```sh
claude mcp add vgv-fighter -- "C:\path\to\vgv-fighter.exe" mcp
```

Claude Desktop の `claude_desktop_config.json`（他のクライアントも stdio の command / args は同じ）:

```json
{"mcpServers":{"vgv-fighter":{"command":"C:\\path\\to\\vgv-fighter.exe","args":["mcp"],"env":{"VGV_FIGHTER_ROOT":"C:\\Users\\me\\fighters"}}}}
```

`tools/list` が各引数の JSON Schema を返す。引数の `root` は任意で、CLI の `--root` と同じ。MCP の pack と debug は output を省略するとユーザーフォルダ内（それぞれ <id>.zip と <red>_vs_<blue>_<kind>）へ書く。CLI のカレントディレクトリ既定とは異なる。出力先を使うツールの `output` は CLI の `--out`。

| ツール | 主な引数 |
|---|---|
| `fighter_list`, `kit_version` | `root`（一覧のみ） |
| `fighter_new` | `id`, `from`, `textbook?`, `name?`, `force?` |
| `fighter_read` | `id`。目録と解決済みスタイルを返す |
| `fighter_edit` | `id`, `edits: [{path, value}]` |
| `fighter_brain` | `id`（脳のスクリプトと sense / 生の層の欄を読む） |
| `fighter_brain_write` | `id`, `script`（組んで確かめてから `mind/brain.luau` に書く。空文字で脳を外す。失敗は元のまま。以前のスクリプトは `card/history/brain-*.luau`） |
| `studio_edit_move` / `studio_undo_move` | `id`, `move`, `values` / 拳の経路を保存（返事に前後の袋の J）・直前を取り消す（履歴 20 件。窓の Ctrl+Z と共有） |
| `fighter_render` | `id`, `view: front\|side\|oblique`, `size: 128..1024`（正方形） |
| `fighter_check` | `id`, `quick?`, `vs?`, `seconds?`, `standSeconds?`, `seed?`, `report?` |
| `drill_scene` | `type: drill-attack\|drill-guard`, `fighter`, `seed`, `seconds`, `root?` |
| `fighter_bout` | `red`, `blue`, `seconds?`, `seed?`, `output?`, `replay?` |
| `fighter_train` | `id`, `drill: bag\|mitts`, `steps?`, `evals?`, `heldout?`, `seconds?`, `seed?`, `dryRun?` |
| `fighter_pack`, `fighter_import` | `id`, `output?` / `path`, `force?` |
| `fighter_replay`, `fighter_fit_profile`, `fighter_schema` | `path` / `id` / `output?` |
| `fighter_debug` | `kind: bottrace\|hitlog`, `red`, `blue`, `who?`, `seed?`, `seconds?`, `from?`, `to?`, `kinds?`（hitlog）, `output?` |

編集パスはドット区切り。例: `{"id":"my-boxer","edits":[{"path":"name","value":"My Boxer"}]}`。既存の親オブジェクトと配列の添字をたどる。組み込み・`id`・`format`・`order` は編集できない。全変更後にスキーマとゲームの厳格な読み込みを通してから置き換え、失敗時は元の目録を残す。体格の変更は `profile.heightCm`・`profile.weightKg` と整合する値を同じ edits に含める。

通常の道具は CLI と同じ `vgv-fighter-kit/1` の JSON 封筒を MCP の text content に返し、失敗時は `isError` と `errors[].field/message/messageEn` を返す。画像は `image/png` の image content。GPU の画面外描画を使い、失敗時は正面だけ既存の CPU 肖像へ切り替える（横・斜めは理由を返す）。check の cards は従来どおり作らない。

`fighter_check`・`fighter_bout`・`fighter_train` は progress token があると通知する。取消し時、試合の一時リプレイと練習の一時コピーは片付け、練習対象の目録を変更しない。練習のコピーと確定処理中は短い処理単位で取消しを確認し、確定中は最後まで完了する。

## 10. 記録

- 2026-12-11（枝 `claude/fighter-kit`、P0 の `claude/fighter-package` の上）: 最初の版。new・check・bout・debug（bottrace・hitlog・tools）・train（口だけ）・fit-profile・pack・import・list・schema・version。
  - 対戦場から本体へ移した物（重ねて書かない、§1.5）: 2 人のキャラの試合の組み立て（`Characters/CharacterBout.cs`。`VideoMaker.Corners`・`WithCharacters`・`RosterLeague.ContenderOf` はこれを呼ぶ）、判断の記録の書き出し（`Diagnostics/BotTraceReport.cs`）、打撃の年表の表と要約（`Diagnostics/HitLogReport.cs`）。`BotTraceReport.BotOf` は柔術のボットの中の拳のボットも見る（読むだけ。前は記録が空だった）。
  - 発行の確かめ: 上の §7 の手順で全部が期待どおりの終わりの番号（0・0・0・0・0・0・0・3・2）。2 つのユーザーのフォルダで同じパッケージの check のチェックサムが同じ（`8a359eda9d4a2a02`）。
  - テスト: `FighterKitTests`（16、速い）・`FighterKitSchemaTests`（7、速い）・`FighterKitBoutTests`（3、slow: check の合格・bout の決定性とリーグとの一致・debug の出力）。
- 2026-12-11（続き）: ゲーム（デスクトップ）がユーザーのフォルダのファイターを読んで選びに出す（`Characters/UserFighters.cs`、読めない物は知らせの行）。`bout --replay`・`replay`（記録の版 17: 操作元のスタイルを記録だけが読む欄 `RedControlStyle`・`CpuControlStyle` に持つ。試合は変えない）。`CharacterBout.For` は相手をキャラそのもので引く（組み込み同士は今までと同じ試合: リーグとの一致のテストが通り、発行の確かめのチェックサムも前と同じ）。
  - 発行の確かめ（2 回目）: `bout --replay` の後にユーザーのフォルダを消して `replay` → 600 歩・チェックサム 10 / 10 一致。テスト: `UserFightersTests`（3、速い）・`CharacterBoutReplayTests`（4、slow: 素手・組み技・武器の組）・`FighterKitBoutTests` に記録の往復（4 になった）。
- 2026-12-11（続き 2）: `claude/boxer-training`（袋・ミットの練習）を枝へ入れ、`train` をつないだ（§5.5）。練習と対にした評価を本体へ移し（`Training/DrillTraining.cs`・`Statistics/PairedEvaluation.cs`）、対戦場の `trainlab` はそれを呼ぶ（版はそのまま。比べ直しの記録・表・動画だけ対戦場）。書くのは使わなかった種でも良かった一歩だけで、一歩は「前 → 後」の幅として重ねる（間の捨てた一歩の分は持ち込まない）。打つ間合いを動かして構えの間合い `NeutralRange` が押し上がったら、それも差分に入れる（入れないと読み直しで違うスタイルになる）。
  - 発行の確かめ（3 回目）: 教科書 swarmer の新しいパッケージで `train --drill bag --steps 6 --evals 4 --heldout 8 --seconds 6 --seed 1` → 採った 4・持ちこたえた 2（リアフックの頭の横 0.12 → 0.216、リードアッパーの頭の横 −0.04 → −0.136。使わなかった 8 種で 0.454 → 0.502 J/本・0.218 → 0.244 J/本、どちらも区間が 0 より上）→ check 合格 → bout 0。Debug のビルドの dry-run と同じ数字（ビルドによらず同じ）。組み込みの train は 2。前からの check のチェックサム `8a359eda9d4a2a02`・bout の `88684647abba0995` は変わらない。
  - テスト: `FighterKitTrainTests`（5、速い: 書き込みの往復・範囲・決定性・断る場合・捨てた一歩の幅・間合いの上げ下げ）・`FighterKitTrainRunTests`（1、slow: 実際の練習 2 回が同じファイル・教育と記録の外は変わらない・練習の後も check を通る）。
  - 残した穴: `trainlab` の表の「教育の差分」は採った一歩の全部（持ちこたえなかった一歩も含む）で、`train` が書く物より多い。短い練習は持ちこたえる一歩が少ない。

## スタジオの窓（vgv-studio、S1）

AI エージェントがファイターを組み上げていく様子を 3D の窓で見る。`vgv-fighter` と同じフォルダに `vgv-studio.exe` を置く（`dotnet publish games/MiniRing.Studio -c Release -r win-x64 --self-contained true` を同じ出力先へ）。窓だけでも開ける: `vgv-studio [--fighter <id>] [--root <フォルダ>] [--no-link]`。

- **場面 `stand`**: 試合と同じ `BoxingGame`（`StepStage`: 構えて立つ指令だけ）で、ロープの無い台（`RingLayout.BalanceStage`）に立つ。相手（組み込みの 1 人）も向かい合って立つ（S4 でダミーにする）。マウス左ドラッグで回る・ホイールで寄る・1/2/3 で正面寄りの斜め / 横 / 上。右に 10 cm 刻みの背丈の物差し。
- **ファイルの見張り**: 表示中のパッケージの `fighter.json` が変わると、200 ms 待ってから厳しい読み込みを通し、通れば世界を作り直す。通らなければ前の体のまま、画面上に赤で理由を出す。**変わった部位は 1.5 秒、黄色い枠が光る**（寸法・はめる物・武器だけを前の体と比べる。描画だけ）。
- **活動の流れ**: 画面左の帯（新しい行が上、最大 8 行、古い行は薄く）。MCP の道具を呼ぶと自動で 1 行出る（`fighter_edit …: body.build.height = 1.08`、長い道具の進捗は 1 秒に 1 回まで）。
- **つなぎ**: 窓は起動すると名前付きパイプ（このユーザーだけ・この PC の中だけ）を開き、起動ごとの合言葉とともに `<ユーザーのフォルダの隣>\studio\session.json`（既定 `%LOCALAPPDATA%\MiniRing\studio`）へ書く（終わるとき消す）。合言葉が違う要求は拒む。やり取りは JSON の 1 行ずつ（`games/MiniRing/Studio/StudioSession.cs`）。

MCP の道具（`vgv-fighter mcp --studio auto|always|never`、既定 auto = `studio_open` を呼んだら開く）:

| 道具 | 中身 |
|---|---|
| `studio_open(id?, root?)` | 窓を起動してつながるまで待つ（開いていればつなぐだけ）。窓が無い・起動できないときは理由を返す |
| `studio_status` | 開いているか・表示中のファイター・場面・カメラ |
| `show(id, scene="stand", camera?)` | 窓に表示（camera: front / side / top） |
| `narrate(text)` | 活動の流れに 1 行（窓が無ければ何もしない） |
| `capture(id?, view="oblique", width=512)` | 体の PNG。**窓の画素そのものではなく、窓が表示中のファイター（または `id`）を画面外で描いた絵**（S0 の `fighter_render` と同じ描画） |

`fighter_edit` は、`body.build` を編集して `profile.heightCm`・`profile.weightKg` を同じ編集で指定していなければ、体から決まる値へ**自動で合わせる**（`fit-profile` と同じ式）。体格 1 項目の編集で厳しい読み込みを通る。

### 技づくりと試し切り（場面 `swing`、2026-12-28）

木刀・真剣の打ちを、組み込みの型を手本にして作り、その場で相手に試す。`vgv-studio --scene swing [--fighter <id>] [--move flow-kesa]`、MCP は `show(id, scene: "swing", move?)`。

- **型は目標の経路のまま**（CLAUDE.md §1.2）: 鍵（時刻ごとの握りの位置・刀の向き・体の前傾 / ひねり / 腰 / 沈み / 踏み込み）を直す。体は試合と同じサーボで追うので、軌跡の線（切っ先の目標。赤いほど速い）と実際の姿は少しずれる。
- **編集**: `←→` 鍵を選ぶ・`G` / `R` + `X/Y/Z` 握りを動かす / 刀を回す（左ドラッグ）・`[ ]` 時刻・`I` / `Del` 鍵を足す / 消す・`H` ここで打つ・`D` 刃筋を通り道に合わせる・`Shift+←→` 通り道ごと左右へ回す・左の 5 本のつまみで体・下の帯で時刻・`Ctrl+Z` 戻す・`Q/E` 手本の型を替える・`Backspace` 作り直し。
- **試し切り**: `B` で 1 回、`V` で続けて。`O` で相手（構える人・素手で立つ人・受ける剣士・竹 1 本）、`W` で木刀 / 真剣、`-` / `=` で打つ間合い、`Enter` で編集へ戻る。打つのは試合と同じ `SwordsmanBot`（技を 1 つだけ持つ）で、少し離れた所から試合の足で間合いへ入る。
- **結果**: 切っ先の最大の速さと、当たった所・刃筋・一本になったか。ならなければ足りない条件を言う。判定は撲刀と同じ `PointRules.Bokuto`（`Orgs/vkf.json` と一致することをテストが見る）。
- **保存** `S`: 自分のフォルダの武器を持つファイターなら `<id>/moves/<名前>.move.json`（試合でも使える。厳しい読み込みを通らなければ元へ戻す）、組み込みのファイターなら `_waza/`（下書き）。
- 手本の「面」はそのままだと頭の横を抜けて体に当たる。`Shift+←` で 4〜5 回（約 0.2〜0.25 rad）左へ回すと面に入る。
- **振り上げてくる相手**（`O` で選ぶ「振り上げて面を打ってくる」）: 中段から試合と同じ踏み込みで面を振りかぶってくる。打ち手は待ち、振りかぶりを読んで、相手の打ちより先に着くなら出る（出ばな。教育の `Defense.Preempt`、`SwordDefense`。既定は切）。踏み込みは試合と同じ脚のバネ。
- **自分の型が先**: ファイターの `moves/` にある型は `Q/E` で先に回り、同じ名前（`flow-men` など）なら組み込みの型を隠す（試合でも差し替わる）。`S` は同じファイルへ書き戻す。間合いは教育の `Forms.<型>.Reach` があればそれ。`Forms` の `Yaw`・`Tilt`・`Lift` は机では掛けないので、回す角は型の側へ入れる。
- 中身: `games/MiniRing/Training/Swing*.cs`（下書き・試し切り・判定。窓に依らない）、`games/MiniRing.Studio/Swing*.cs`（窓）。

## スタジオの測定（S2 作業途中）

MCP の `measure(id, kind)` は `kind` に `body`・`circulation`・`materials` を指定する。窓がなくても、ファイターを試合と同じ経路で生成し、生成直後の体を読む。項目名の `Meters`・`Kg`・`Watts`・`Joules`・`Bpm` は単位、`Fraction`・`Ratio` は無次元の割合。心拍数は見た目の換算である。例えば `{"id":"<id>","kind":"circulation"}` は JSON 封筒の `result.measurement` に `heartCapacityWatts`・`bloodOxygenFraction`・`regions` などを返す。

窓の C キーは組み込みの体質を順に表示用の体に重ねる。ファイルは保存しない。M キーで循環と部位ごとの剛体質量を切り替え、N キーで質量表を次ページに送る。剛体 ID は左右や多足の位置を直接示さない。CT と配布版の MCP 接続確認は未完了。

### ファイターカード（窓の右上、2026-12-12）

窓の既定の表示は、一目で分かる 1 枚のカード。主役は **体重と階級**（`WeightClasses`: IVF の 5 階級、階級の目盛りと「次の階級まで あと何 kg」）と **基礎性能 4 本**（`BaseStats`: パワー = 筋の断面、脚力 = 脚のトルク、リーチ = 腕の長さ、体力 = 心臓の上限。基準の体 = 100、バーの真ん中が標準）。どれも見えている体から出る値で、手で書いた能力値は無い（§1.7）。身長・体質（変えたときだけ）は脚注に小さく。酸素の鎖・部位の質量のような細かい値は **M キー**で順に切り替える詳細（カード → 酸素の鎖 → 部位の質量 → カード）に回した。
階級の表は `games/MiniRing.Arena/Orgs/ivf.json` と同じ値（`StudioCardTests` が一致を確かめる）。

CT の試作は T キーでカードとは独立に表示する。Tab で横断・前額・矢状を切り替え、`[`・`]` または CT 板上の右ドラッグで位置を動かす。桃色は損傷・欠損。読み込み時の姿勢を基準とし、分離した破片の追跡と実画面の確認は未完了。

### 版の履歴（S6、MCP）

`fighter_edit`・`fighter_train`・`fighter_restore` が目録を書き換えるたびに、書き換える前の目録を `card/history/<中身のハッシュ（sha256: の後ろ）>.json` に残す（card はハッシュと読み込みの外なので、パッケージの中身は変わらない）。同じ中身は 1 つにまとまり、上限は 50 版（古い物から消す）。
- `fighter_history(id)`: 新しい順の一覧（`hash`・`savedUtc`・`bytes`・`isCurrent`）と今の中身のハッシュ。
- `fighter_restore(id, hash)`: 別の所に作って厳しい読み込みを通ってから置き換える（失敗したら書かない）。置き換える前の今の目録も履歴に残るので、戻すのも 1 つの版（戻し直せる）。戻した後の中身のハッシュは、その版のハッシュと同じ。今と同じ中身なら何もしない（`changed: false`）。組み込みのファイターには履歴がない。
- 残り（S6）: 窓の `ask_user`・指摘 `get_feedback`・2 版のゴースト重ね。`fighter_new --force` の履歴は未対応。

### 窓で聞く・指す（S6、MCP）

- `ask_user(question, options[1〜4], timeoutSeconds=120)`: 窓の真ん中に質問のカード（暗い紺と金、FighterCard と同じ雰囲気）を出し、クリックか番号キー 1〜4 で答える。答え `{answered, choice, choiceIndex}`、時間切れ `{timedOut}`、窓が無い・使わない設定なら `{unavailable, reason}`（エージェントはチャットで聞く）。待つ間もほかの要求（narrate など）は受ける。文字入力欄は作っていない（エンジンに文字入力の口が無い。自由な答えはチャットで受ける）。
- `get_feedback()`: ユーザーが窓で **P キーか中ボタン**を押した位置の部位（光線に最も近い部位の中心、`FeedbackPins.PickRadiusMeters` 内だけ）が「ピン」として溜まる。`{n, t, fighter, scene, part, position, speed, distanceFromRay}` を返して空にする。言葉はチャットで受け、エージェントはピンで「どこを指したか」を知る。画像は `capture`、時刻の記録・目標の手や関節の値・J は S3 の記録ができてから足す。
- `compare_versions(hash?)`: 履歴の版（`fighter_history` の hash）の体を、今の体に**半透明（0.35）で重ねる**（ゴースト）。ゴーストは別の世界（同じ場面）で同じ入力を受けるので、互いに当たらず、重ねて描くだけ。描くのは体の層だけで、部屋・床・相手は本物の世界のまま。hash を省くか `off` で消す。編集しても、ゴーストは選んだ版のまま（前と今の比べに使う）。今の体のほうが小さいと、ゴーストの大きい体が周りに出る（大きい体に重ねると内側に隠れる）。窓の中の版の一覧から選ぶ操作は未実装（MCP から指定）。
# 窓なしスパーリング（S4 中核）

窓では `vgv-studio --scene dummy --dummy guard` または `show(id, scene="dummy", dummy="guard")` のように、`still`・`guard`・`evade` の入力を相手に使える。`--dummy` / `dummy` は stand・bag にも指定できる。省略時は dummy 場面だけ still、ほかは従来の立ち姿。`play` は窓が接続されていれば、同じ技・秒数・種で bag 場面を作り直して再生する。窓がない場合は従来どおり数字だけ返す。窓と MCP は同じファイターフォルダを使う必要がある。

MCP `spar(red, blue, seconds=30, seed=1, dummy=null, root=null)` は同じ試合の `BoxingGame` を描画せずに進める。`red` と `blue` は名簿またはユーザーのファイター ID。`dummy` に `still`・`guard`・`evade` を指定すると青の入力だけを置き換える。`blue="dummy"` の場合は標準の素手の体を使う。時間は 0 より大きく 300 秒以下。勝者、取ったラウンド、与えた損傷点・ダウン、被弾部位別の損傷点、チェックサムを返す。勝者は既存の `fighter_bout` と同じ集計上の判定で、部位別はボクセルの欠損量ではなく被弾イベントの点数。同じ版・ファイター・種・時間なら再現できる。

窓での試合表示、ユーザー操作と記録、動画はまだ対応していない。

### check の一覧と場面（S5W）

`vgv-studio --fighter <id> --scene checks` または MCP `show(id, scene="checks")` で check を別の仕事として実行し、窓に進みと結果を出す。bout・techniques・self-weapon・determinism・drill-attack・drill-guard の順で、成功は緑、注意は黄、失敗は赤、場面が無い・再生できない項目は理由付きの灰色。項目をクリックすると同じ種・秒・ファイターの場面を再生する。守りドリルは頭と胸の 2 試行を順に表示する。一覧に戻るにはもう一度 `show(id, scene="checks")` を呼ぶ。

MCP `studio_play_scene(scene)` は `fighter_check` の結果にある `scene` オブジェクトをそのまま受け取る。窓が無い、無効な scene、またはドリルのファイターフォルダが窓と違う場合はエラーを返す。場面はファイルのスナップショットではなく再生時のファイターを読み直すため、check 後にファイルを編集すると結果が変わり得る。
