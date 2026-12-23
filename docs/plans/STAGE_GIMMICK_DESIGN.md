# 会場のギミックを独立させる構造（設計 2026-12-22、G0〜G2 は 2026-12-23 に実装: §8）

ユーザーの言葉:「並行してステージのギミックをファイターみたいに独立化する構造を検討してください」

§1〜§7 は実装の前に書いた検討（できた物と、設計から変えた所は §8）。行番号は枝 `claude/demolition-hazards` の作業中のコード（4a5c108b9 ＋ 未コミットの崩れ）で見たもので、後でずれる。

---

## 1. 結論

**ギミックも「1 フォルダ = 1 個」のパッケージにし、会場はそれを置く場所の並びにする。力学はエンジンの部品のカタログに残し、ファイルは部品を名前で選んで値を書く。**

| 層 | 何か | 増やすときに触る物 |
|---|---|---|
| 力学の部品（コード） | 吊って振る・支えを離す・押し下げる・走り抜ける・壊れる板。数は少なく、名前は物でなく**動き方**で付ける | 新しい動き方のときだけ C# 1 ファイル ＋ 登録 1 行 |
| ギミック（データ） | `Gimmicks/<id>/`: 形・材質・支え・前触れ・見た目・音 | JSON だけ。シャンデリア・丸太・看板は、既にある部品の値違い |
| 会場（データ） | どのギミックを・どこに・どの値を差し替えて置くか。複数のギミックにまたがる順番と時刻 | JSON だけ |

この形を推す理由は 3 つ。

- 今は 1 種類足すと、本体の 10 前後のファイルに手が入る（§2.2）。増える場所を 1 つにできる。
- 会場をまたいで使い回せる。今の鉄球は `demolition.json` の中の値で、別の会場に置くには値と見た目を写すしかない。
- ファイターで動いている仕組み（厳しい読み込み・中身のハッシュ・解決済みの値を記録に入れる・差分での上書き）が、ほぼそのまま使える。

やらないこと:

- **見た目の名前ごとに部品を作らない**（`Chandelier` クラスや `Girder` クラス）。種類での分岐が増えるだけになる（CLAUDE.md §1.3）。
- **ギミックのファイルに威力・ダメージの欄を作らない**。怪我は質量・速さ・材質から出す（§1.4・§1.7）。
- **スクリプトから力や姿勢を出させない**（§4.5）。
- **NPC（`Crowd`）と拾える物（`Props`）は対象にしない**。NPC の体はファイターで、寄せる先はファイターのパッケージ。拾える物は武器で、寄せる先は武器の表。どちらも今の欄のまま残す。

---

## 2. 今どうなっているか

### 2.1 散らばりの表

パスは `games/MiniRing/` から。`BG` は `BoxingGame` の略。

| | 鉄球（旋回つき） | 壁・床の板 | 崩れ | プレス | ベルト | 電車 |
|---|---|---|---|---|---|---|
| 会場の欄 | `Swings`（`Venues/VenueSite.cs:26`） | `Walls`（`VenueSite.cs:114`） | `Collapse`（`VenueCollapse.cs`） | `Presses`（`VenuePress.cs`） | `Pieces[].Belt`（`Venue.cs`） | `Trains`（`VenueTrain.cs`） |
| 検証の呼び出し（`Venue.cs`） | 173 | 154 | 186 | 128 | 部品の検証の中 | 141 |
| 状態 | `BG.Site.cs:70` | `BG.Site.cs:71` | `BG.Collapse.cs:44` | `BG.Machines.cs:39` | `BG.Machines.cs:40` | `BG.Trains.cs:38` |
| 組み立て | `BuildSite`（`BG.cs:2264`、選手と物の**後**） | 同じ | `BuildSite` の中 | `BuildMachines`（`BG.cs:2022`、選手の**前**） | 同じ | `BuildTrains`（`BG.cs:2023`、選手の**前**） |
| 歩の前 | `AdvanceSite`（`BG.cs:674`） | なし | `AdvanceSite` の先頭 | `AdvanceMachines`（`:672`） | なし | `AdvanceTrains`（`:673`） |
| 歩の後 | `HoldSwingCables`（`BG.cs:700`、当たりの全部の後） | 武器の割れの処理 | `StepCollapseEffects`（`:443`、描画だけ） | `ResolveMachines`（`:684`） | 同じ | `ResolveTrains`（`:685`） |
| 体への効き | ボクセルの接触 ＋ `NoteSiteHit` → `Land` | 同じ | 同じ | 応力と強さの比べ → `Crushed` | 足の摩擦 | 部位の速さの差 → `Land` |
| 危険の先読み（`HazardField.cs`） | `Sample` | なし | `LoadSample` | `PlateSample` | なし | `TrainSample` |
| 足の下の面 | なし | `WallSurfaces`（`BG.Site.cs:152`） | 同じクラスの中の分岐 | 部品の箱 | 部品の箱 | なし |
| 描画（`BoxingRenderer.cs`） | `AddCraneArms` 319・`AddSwingCables` 344 | 武器の描画 | 武器の描画 ＋ 粉（`BG.View.cs:51`） | `AddPresses` 203 | `AddBelts` 174 | `AddTrains` 233 |
| 見せ方 `Movers` | 名前で引く | なし | なし | 名前で引く | 名前で引く | 名前で引く |
| 前触れのイベント | なし | なし | `LoadWarned` | `PressWarned` | なし | `TrainWarned` |
| 前触れの音 | なし | なし | こぼれる粒の音だけ | **なし** | なし | **なし** |
| カメラの枠（`VideoMaker.SideStageAim`） | なし | なし | あり | あり | なし | なし |
| 怪我の数え（`VenueBout.cs`） | `SiteHits` | `SiteHits` | `SiteHits` | なし（`PressCrushes` を試験が読む） | なし | なし（`TrainImpacts` を試験が読む） |
| 記録の形式が入った版 | 22・旋回は 26（予定） | 22・23 | 26（予定） | 20 | 20 | 24 |

### 2.2 1 つ足すのに触るファイル

実例は今回の崩れとクレーンの旋回（`git diff --stat` と未追跡のファイル。旋回の分を含む）。

- 本体のコード: 変更 9（`BoxingGame.cs`・`.Site`・`.View`・`.Weapons`・`BoxingRenderer`・`HazardField`・`Venue`・`VenueSite`・`VenueTrain`）、新規 2。
- 道具: 2（`VideoMaker`・`VenueBout`）。データ: 2（会場と見せ方の JSON）。
- このほかに、記録の形式の版とその期待値の試験、文書が要る。

合わせて 15 ファイルと、版・試験・文書。このうち崩れそのものの中身と言えるのは新規の 2 つと JSON だけで、残りは「ほかの所に崩れの存在を教える」ための変更だった。

### 2.3 困っていること

1. **忘れても誰も気づかない**。`PressWarned`（注釈は「ブザーを鳴らす印」）と `TrainWarned`（「ベルを鳴らす印」）は、`games/` の中に受け取る所が無い。前触れの音は鳴っていない。怪我の数えも、プレスと電車は `venuebout` に出ない。
2. **同じ現象に道が 3 つある**（§1.5）。重い物が体へ渡すエネルギーを、鉄球と崩れは接触の仕事から、電車は部位の速さの差から出し、どちらも `Land` へ渡す。プレスは応力で潰す。応力で潰すのは別の現象なので残してよいが、前の 2 つは 1 つにできる。
3. **先読みの式が 4 組ある**。球・板・電車は「体の柱から箱までの距離 d の e^(−(d/0.35)²)」で同じ形、崩れだけは中心からの隔たりを使う。大きな板の下で逃げる向きが出ない問題は崩れでだけ直り、同じ形のプレスと電車には残っている見込み（未確認）。
4. **乱数が独立でない**。
   - `VenueTrain` は種と本数の番号だけから引く。同じ会場に電車を 2 本置くと、2 本のずれが同じになる。
   - 旋回の行き先も種と番号だけ（`4000 + 2k`）。旋回する鉄球を 2 つ置くと、同じ割合の角へ同時に向かう。
   - 崩れと旋回は `_seed + _round` を種にするので、種 1 の第 2 ラウンドと種 2 の第 1 ラウンドは同じ筋書きになる。電車は `_seed` だけで、ラウンドが替わっても同じ。
5. **止まる決まりがそろっていない**。プレス・崩れ・旋回は始めと休みの間に止まるが、電車の時計は止まらない（`AdvanceTrains` は `MachinesRunning` を見ない）。意図した違いかは未確認。

---

## 3. 推す構造

### 3.1 ファイル

```
games/MiniRing/Gimmicks/<id>/
  gimmick.json   試合に響く値: 力学の部品の名前・形・材質・支え・前触れ
  look.json      描画と音だけ（リプレイに入れない）
  card/          自動で作る絵と、測った危なさ（読み込みもハッシュも見ない）
games/MiniRing/Venues/<id>.json   床・始めの位置・ギミックの置き場所・筋書き
```

`gimmick.json` と `look.json` を分けるのは、今の `Venues/<id>.json` と `Venues/Looks/<id>.json` の分け方と同じ。見た目を直しても記録と試合に響かないことが、ファイルの境目で保証される。

### 3.2 力学の部品のカタログ

| 部品の名前 | 動き方 | 今の物 | 値違いで作れる物の例 |
|---|---|---|---|
| `swing` | 点から吊った物が振れる。運転する力・旋回は任意 | 鉄球 | 丸太・吊り荷・ゴンドラ |
| `release` | 支えに付いた物が、前触れの後で支えを離れ、落ちる・倒れる | 崩れの版・梁・壁 | シャンデリア・看板・積み荷・照明の櫓 |
| `slab` | 足元で留まった、壊れる板 | 壁・床の板 | ガラスの仕切り（ガラスの材質が要る。未確認） |
| `press` | 決まった周期と力の上限で押し下げる | プレス | 閉まる扉・圧縮機 |
| `run` | 決まった道を、時刻表で走り抜ける | 電車 | トラック・トロッコ・天井クレーン |

ベルトは床の部品の性質（面が動く速さ）なので、`Pieces[].Belt` のまま残す。体の踏み返し（`Brace`）も床の側の話で、危険な物ではない。

### 3.3 C# の口（案）

```csharp
/// <summary>力学の部品の種類。値の読み込み・検証と、試合での組み立てを持つ。</summary>
public interface IGimmickKind
{
    string Name { get; }                       // "swing" など。gimmick.json の Kind
    BuildPhase Phase { get; }                  // 選手の前か後か（剛体を足す順 = 試合の再現）
    IGimmickSpec Parse(JsonElement values);    // 知らない欄は誤り。検証も済ませる
    IGimmick Build(IGimmickSpec spec, in Placement at, IGimmickHost host);
}

/// <summary>試合に置かれた 1 個。呼ばれる順は会場の並びの順。</summary>
public interface IGimmick
{
    void BeforeStep(float dt);                 // 支え・駆動だけを動かす
    void AfterStep(float dt);                  // 物理の歩の直後（応力で潰す など）
    void AfterContacts(float dt);              // 当たりの全部の後（吊り具の戻し など）
    void Forecast(HazardSink hazards);         // 見えている状態から、これから通る箱を出す
    void Surfaces(SurfaceSink surfaces);       // 足の下の面として読める箱
    GimmickView View { get; }                  // 描画・音・カメラ・数え・試験が読む、共通の様子
}

/// <summary>ギミックが試合へ触れる口。これ以外の BoxingGame の中身は見せない。</summary>
public interface IGimmickHost
{
    PhysicsWorld World { get; }
    Vector3 Origin { get; }
    bool Running { get; }                      // 始め・休みの間は偽
    float Draw(int stream, int k);             // この 1 個だけの、種付きの [0, 1)
    Weapon AddVoxelBody(VoxelGrid grid, Vector3 position, Quaternion orientation);
    void Blow(in BodyBlow blow);               // 体への衝撃はここだけ（§4.2）
    void Crush(in CrushCells cells);           // 応力で潰れたセルの後始末
    void Cue(GimmickCue cue);                  // 前触れ: 音・台帳・カメラへ 1 度に届く
}

/// <summary>共通の様子。種類ごとの追加の値は Parts と Signals で出し、読む側は種類を知らない。</summary>
public readonly record struct GimmickView(
    string Placement, string Gimmick, GimmickPhase Phase,          // Idle / Warned / Active / Spent
    IReadOnlyList<GimmickPart> Parts,                              // 名前・中心・向き・半分の大きさ・速さ・質量
    IReadOnlyDictionary<string, float> Signals);                   // "lamp" 0..1、"yaw" など。look.json が名前で使う
```

`BoxingGame` に残るのは、置いたギミックの並びを 3 か所で回すことと、`IGimmickHost` の実装だけ。`HazardField`・`BoxingRenderer`・`VideoMaker`・`VenueBout` は `GimmickView` と 2 つの受け皿だけを読むので、種類が増えても変わらない。

### 3.4 JSON の例

鉄球（`Gimmicks/wrecking-ball/gimmick.json`）。位置は置き場所からの相対で、置き場所は吊り点。

```json
{ "Format": 1, "Id": "wrecking-ball", "Name": "鉄球", "Kind": "swing",
  "Body": { "Shape": "ball", "Radius": 0.35, "Material": "steel", "Cell": 0.035 },
  "Swing": { "Length": 5.0, "Amplitude": 40, "Direction": [0, 1], "Start": -10, "Power": 20000 } }
```

天井の版（`Gimmicks/ceiling-slab/gimmick.json`）とプレス（`Gimmicks/hydraulic-press/gimmick.json`）。

```json
{ "Format": 1, "Id": "ceiling-slab", "Name": "天井の床版", "Kind": "release",
  "Body": { "Shape": "box", "Half": [0.55, 0.075, 0.55], "Material": "concrete", "Cell": 0.075 },
  "Release": { "Sag": 0.12, "Lean": [7, 0] } }
```

```json
{ "Format": 1, "Id": "hydraulic-press", "Name": "油圧プレス", "Kind": "press",
  "Body": { "Shape": "box", "Half": [0.8, 0.4, 1.5], "Material": "steel" },
  "Press": { "Stroke": 2.36, "DownSpeed": 1.6, "UpSpeed": 1.2, "Dwell": 0.6, "Pressure": 25e6, "PistonArea": 0.5 },
  "Timing": { "Period": 6.4, "Phase": 0, "Warn": 1.5 } }
```

会場（`Venues/demolition.json` の一部）。

```json
"Gimmicks": [
  { "Name": "ball-1", "Use": "wrecking-ball", "At": [2.2, 6.2, 0.6],
    "With": { "Swing": { "Slew": { "Axis": [0, 7.0], "Range": [-19, 13], "Speed": 5, "Dwell": [2, 6] } } } },
  { "Name": "ceiling-1", "Use": "ceiling-slab", "At": [-5.05, 3.48, -1.2], "Cue": "collapse" },
  { "Name": "ceiling-2", "Use": "ceiling-slab", "At": [-3.7, 3.48, 0.05], "Cue": "collapse",
    "With": { "Release": { "Lean": [0, 8] } } }
],
"Cues": {
  "collapse": { "FirstAt": 7, "Interval": 7.5, "Jitter": 2.5, "Warn": [1.0, 2.3] }
}
```

- **`With` は差分**。書いた欄だけを上書きし、上書きした後の値をもう一度検証する。知らない欄は誤りにする。
- **筋書き（`Cues`）は会場が持つ**。「1 つずつ、間を空けて、種ごとに違う順で」は、複数のギミックにまたがる決まりで、どの 1 個の持ち物でもない。プレスのように自分の周期で動く物は `Cue` を書かない。

### 3.5 ファイターとの対応

| ファイター | ギミック |
|---|---|
| 体（体格・材料） | `Body`: 形と材質。質量は体積 × 密度で出す |
| 近道のカタログから名前で選ぶ | `Kind`: 力学の部品を名前で選ぶ |
| 教科書 | ギミックのファイルの値 |
| 教育（教科書からの差分） | 会場での差し替え `With` |
| 育ちの記録（測って比べた結果） | `card/`: 前触れの長さ・当たる割合・怪我の数。道具が測って書く |
| 名簿 | `GimmickCatalog`（組み込み。後でユーザーのフォルダ） |
| `vgv-fighter check`・`bout` | `gimmick check`・`gimmick bench`（§6 の G5） |

対応しない所:

- **判断が無い**。ギミックは相手を見ず、`FighterCommand` を出さない。動きは種と時計と物理だけで決まる。相手を狙うギミックが欲しくなったら、それは入力元を持つファイターとして作る。
- **育たない**。釣り合いは会場を作る側が測って決め、試合の間も試合と試合の間も変わらない。
- **勝ち負けを持たない**。強すぎるかどうかは、読むボットと読まないボットの怪我の差で測る（今の `venuebout --blind 1`）。

---

## 4. 軸との整合

### 4.1 種類で分岐しない

- 試合・描画・道具のコードに `if (kind == ...)` を書かない。種類の名前が出るのは、カタログの登録と、その部品のファイルの中だけ。
- 会場の名前・ギミックの id もコードに書かない。試験で「`Gimmicks/` と `Venues/` の id が C# の文字列に出てこない」ことを見る（試験のコードは除く）。
- 支えと駆動は「目標」だけを出す。動かしてよいのは、支えの点の速さと、駆動の力。物の姿勢を書き込まない（§1.1・§1.2 と同じ考え）。走り終えた電車を地下へしまう書き込みは、今ある例外として DEBT に残す。

### 4.2 体へ効く道

- **衝撃は 1 つ**: `IGimmickHost.Blow` に「誰の・どの部位・どこへ・どの向きへ・仕事 [J]・相手の材質」を渡し、中で `Land` に入れる。鉄球・崩れ・電車が通る。1 回の衝撃にまとめる数え方も 1 か所にする。
- **潰れは別の現象として残す**: 挟んで押し続けるプレスは、応力と材質の強さの比べ（`Crush`）。
- ボクセルの接触は今のまま武器と同じ物を通る。電車を接触の側へ寄せられるかは、キネマティックの物との接触の力を読む不具合（b5b1d07fa で直した）の後に確かめ直す必要がある（未確認）。

### 4.3 決定的であること

- **呼ぶ順は会場の並びの順**。`Phase` が違う物は、選手の前の組・後の組それぞれの中で並びの順。
- **乱数は 1 個ずつ独立**。鍵は「種・ラウンド・置いた名前（`Name`）の安定なハッシュ・用途の番号・何回目か」。`string.GetHashCode` は実行のたびに変わるので使わず、FNV-1a などを自前で持つ。
- 番号でなく名前を鍵にすると、会場にギミックを 1 つ足しても、ほかのギミックの時刻が変わらない。`Name` は会場の中で重ならないことを検証する。
- ギミックの状態のうち、試合を左右する物（段階・時計）をチェックサムへ足す。今の `StateChecksum` は動く剛体を数えるが、キネマティックな板・電車の位置とギミックの時計は直接には入っていない。

### 4.4 ボットの読みは 1 つの式

- 各ギミックは「これから通る箱」（中心・半分の大きさ・向き・丸み・運動エネルギー・何秒後か）を受け皿へ出すだけ。危なさへの換算は `HazardField` の 1 つの式で行う。球は、大きさ 0 の箱に丸み（半径）を付けた物。
- 距離の測り方は、逃げる向きが出る崩れの式（中心ほど高い）へそろえるのが候補。ボットの判断が変わるので、版を上げる別の段にして測ってから採る。
- 先読みは `GimmickView` に出ている物だけから作る。筋書きの時刻のように見えない値は渡さない。今も崩れは「前触れの間は今離れるとみなす」で守っている。

### 4.5 スクリプト（Luau）

`Brains/LuauBrain.cs` に、命令の数の上限が付いた砂場が既にある。それでも**今は持ち込まない**。

- 5 つの部品と値で、今ある物は全部書ける。スクリプトでしか書けない具体的な要望がまだ無い。
- 持ち込むと、決定性の確かめ・上限・エラーの扱いが、会場の側にも要る。
- 入れるなら場所は決めておく: 筋書き（いつ・どれに前触れを出すか）だけを書かせ、力・姿勢・ダメージは渡さない。`Cues` を差し替えられる口にしておけば、後から足せる。

---

## 5. リプレイと互換

- **記録には解決済みの値を入れる**。ファイターと同じ。今も会場の定義の全体が入る（`Replay/ReplayMatchSettings.cs:23`）ので、`Use` と `With` を展開した後の値を入れれば、ギミックのファイルを後で直しても古い試合が再生できる。
- **印としてハッシュも残す**。`FighterPackageRef`（席・id・ハッシュ）と同じ形で、置いた名前・ギミックの id・ハッシュ。再生には使わず、どの版で撮ったかを見分けるため。ハッシュの作り方は `FighterPackage.Hash` を共用できる。ただし `look.json` は試合に響かないので、ハッシュから外すか別のハッシュにする。
- **形式の版**は、記録に入る JSON の形が変わる段（G1）で 1 回だけ上げる。その後は、値の欄が増えても「知らない部品・知らない欄は読めないと断る」ので、黙って違う試合になることは無い。種類を足すたびに版を上げる今の決まりは要らなくなる。
- **古い会場 JSON**は、`Presses`・`Trains`・`Walls`・`Swings`・`Collapse` を `Gimmicks` へ直す関数を 1 つ作り、読み込みの入口だけで使う。`ReplayFile` は形式 1 から今の版までを受け付け、体・材料・判断の版が同じなら再生する（`ReplayFile.cs:190`・`:245`）。だから、この関数は記録の読み込みでも通す。

ビット単位で同じことの確かめ方は 2 段にする。

1. **値で比べる**: 新しい形を解決した結果が、移す前の `Venue` の値と等しい（`Venue.Equals` は中身まで比べる）。相対の位置を足し直すと最後の 1 ビットがずれうるので、ここで止まる。
2. **試合で比べる**: 前のビルドと新しいビルドで、5 会場とリング（拳・刀）を複数の種で回し、チェックサムを比べる。ずれたら `statedump` 2 本と `statediff.py` で場所を探す。固定の値は試験に書かない（CLAUDE.md §4.5）。

剛体を足す順が変わると、Bepu の解く順が変わって結果がずれる。今の会場では、選手の前に作る物（プレス・電車）と後に作る物（壁 → 崩れ → 鉄球）が 1 つの会場に混ざっていないので、`Phase` と並びの順だけで今の順を保てる。

---

## 6. 段取り

どの段も、その段だけで master に入れられる大きさにする。始めるのは、解体現場の枝（`claude/demolition-hazards`）が master に入った後。同じファイルを触るため。

| 段 | やること | 触る所 | 完了の条件 | 危ない所 |
|---|---|---|---|---|
| **G0 データを分ける** | `GimmickPackage`・`GimmickCatalog`・置き場所と `With` の解決。解決した結果は**今の `Venue` の欄**へ入れる。解体現場とプレス工場をファイルへ移す | 新しい `Gimmicks/`、`VenueCatalog`、会場 JSON 2 つ、`csproj` の埋め込み | 移す前と解決後の `Venue` が等しい。5 会場とリングのチェックサムが同じ。版は上げない | 相対の位置の丸め。崩れの筋書きの並び（番号が乱数の鍵） |
| **G1 コードの口** | `IGimmickKind`・`IGimmick`・`IGimmickHost` を作り、1 種ずつ移す。順は プレス → 電車 → 壁 → 鉄球 → 崩れ。記録の JSON を `Gimmicks` にする | `BoxingGame.*`・`Venue`・記録の形式 | 1 種移すごとにチェックサムが同じ。`BoxingGame` に種類の名前が残らない | `BoxingGame` の private に深く入っている所（武器の台帳 `Track`・割れの足元 `FootingOf`・足の下の面） |
| **G2 読む側をそろえる** | 描画・音・カメラ・`venuebout` の数えを `GimmickView` から読む。前触れの音を全部の種類で鳴らす | `BoxingRenderer`・`VideoMaker`・`VenueBout`・音 | 試合のチェックサムが同じ。絵は前後を目で比べる。プレスと電車の前触れが鳴る | 見せ方の `Movers` を名前で引いている所 |
| **G3 乱数を独立に** | §4.3 の鍵へ替える。電車もラウンドごとに変える | `SeededUnit` を使う所 | 同じギミックを 2 つ置いて、時刻が別々になる。1 つ足しても、ほかの時刻が変わらない | 解体現場と駅の試合が変わる。版を上げ、危なさを測り直す |
| **G4 モデルを 1 つに** | 衝撃を `Blow` に、先読みを 1 つの式に寄せる | `Land` へ渡す所・`HazardField` | 読むボットの怪我が、読まないボットよりはっきり少ないまま（会場ごとに測る） | 電車の威力と、プレス工場でのボットの動きが変わりうる。判断と体の版を上げる |
| **G5 作る道具** | `gimmick check`（検証）・`gimmick bench`（立った体に当てて、前触れ・力積・怪我を測って `card/` へ）・`gimmick new`。ユーザーのフォルダと zip は判断待ち | 道具 | C# を触らずに、JSON だけで新しい落ちる物を作り、別の会場に置いて動く | なし |

**最初の 1 段は G0**。試合の計算に手を入れず、「ファイルが 1 個ずつ独立し、会場をまたいで置ける」という効き目が先に出る。G0 の試しとして、解体現場の `ceiling-slab` を建設中のビルに 1 枚置いてみる（会場には残さない）。

G0 だけで止めても使えるが、新しい**動き方**を足す手間（§2.2）が減るのは G1 と G2 の後。

---

## 7. 決めてもらう点

1. **新しい動き方をファイルで書けるようにするか。** 決定（2026-12-23、ユーザー「ステージはしばらくAでいいです。」）: 当面は値だけ（今ある動き方の形・重さ・時刻を JSON で変え、新しい動き方は C# で足す）。条件つきの演出が欲しくなったら、筋書きだけのスクリプトを検討し直す。
2. **ギミックもファイターのように、ユーザーのフォルダから読んで zip で渡せるようにするか。** 推す答え: まず組み込みだけで G0〜G4 を済ませ、G5 で足す。形は G0 からパッケージなので、後から足しても作り直しにはならない。

---

## 8. 実施の記録

### G0〜G2（2026-12-23、枝 `claude/stage-packages-08bbc3`。試合の結果は変えていない）

| 段 | できた物 |
|---|---|
| G0 | `games/MiniRing/Gimmicks/<id>/gimmick.json`（試合に響く値）と `look.json`（描画だけ）、`GimmickPackage`・`GimmickCatalog`、会場の `Gimmicks`・`Cues`。パッケージは 9 個（鉄球・天井の版・鉄骨・傾く壁・れんがの壁・間仕切り・れんがの床の板・油圧プレス・通勤電車） |
| G1 | `IGimmickKind`（登録は `GimmickKinds`）・`IGimmick`・`IGimmickHost`。動き方は `Gimmicks/Kinds/<部品>Gimmick.cs` に 1 つずつ。`BoxingGame.Gimmicks.cs` は並びの順に呼ぶだけで、部品の種類を知らない。記録の形式 27（仮番号） |
| G2 | 共通の様子 `GimmickView`（部品・段・信号）。描画・灯り（`GimmickStage`）と横のカメラは `look.json` が部品の名前で使う。`venuebout` は電車・プレスの怪我と前触れも数える。前触れは全部の種類から `BoxingGame.GimmickWarned` へ届く |

設計から変えた所:

- **`Forecast`・`TryGetSurface` は別の口**（`IHazardSource`・`IGimmickSurface`）にし、要る部品だけが持つ。脅かす物の無い会場でボットの読みが `null` のままなのを、種類を見ずに決められる。
- **先読みの受け皿の測り方は 2 つ残した**（`HazardSink.Near` = 表面からの距離、`Under` = 中心からの隔たり）。1 つに寄せるとボットの動きが変わるので G4。
- **衝撃は電車だけが `Blow` を直に呼ぶ**。鉄球・崩れは武器と同じボクセルの当たりから数えて（`NoteSiteHit`）同じ `Land` へ入る。
- **乱数は今の鍵のまま**（`MatchSeed`・`RoundSeed`）。同じ鍵だと 2 つ目の筋書きが 1 つ目と揃うので、`Cues` は 1 つの会場に 1 つまで（検証で断る）。`IGimmickHost.Draw` は G3。
- **見た目の値（色・電車のモデル・ホームの縁までのすき間）は記録から外した**。記録に残るパッケージの id で `look.json` を引く。id の無い古い記録は、同じ部品のパッケージの見た目を借りる。
- 壁が体に当たった記録（`SiteHits`）の名前は、`wall` でなく置いた名前になった。

残り: プレスと電車の前触れの音そのもの（合図は届いている。鳴らす側が無い）・G3（乱数）・G4（モデルを 1 つに）・G5（道具・ユーザーのフォルダ）。

新しい物の足し方: 値違いなら `Gimmicks/<id>/` に JSON を 2 つ置き、会場の `Gimmicks` に 1 行書く（C# は触らない）。新しい動き方なら `Gimmicks/Kinds/` に種類と動きを 1 組書いて `GimmickKinds` に 1 行足す（記録の形式は上げない。知らない部品・欄は読むときに断る）。
