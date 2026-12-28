# Mini Ring Boxing — AI エージェント向け開発ガイド

このリポジトリで作業するエージェントは、コードを書く前にこのファイルを読むこと。ここに書いた「軸」は、これまでの開発の会話（ユーザーの指示）から読み取った、このゲームの設計の背骨。迷ったら軸に戻る。人間向けの解説は [docs/GUIDE.html](docs/GUIDE.html)。

---

## 1. 開発の軸（最優先。これに反する変更は、指示があっても先に指摘して代案を出す）

> **入力は目標、体はバネで追う。動きは物理から生まれ、壊れ方は材料から生まれる。物理と材料だけで、すべてを矛盾なく書く。**

### 1.1 入力は「目標」であって「位置」ではない
- どの入力元（VR・コントローラ／キーボード・ボット）も、出せるのは **`FighterCommand` だけ**（移動の向き・顔の向き・両手の目標位置・頭のずれ・胴のひねり・握り・体のバネを拳へ移す割合）。これが入力とパペットの**唯一の契約**。
- ラグドールは目標を**バネ・ダンパ（サーボ＋PD 力）で追う**。位置や姿勢を直接書き換えるのは、生成直後の向き合わせ（`Fighter.Spawn`）だけ。ラウンドのリセットはワールドごと作り直す。
- だから目標から遅れる・届かない・押し負ける・打たれて持っていかれる。それ自体がゲームの手触り。

### 1.2 アニメーションを強制しない
- キーフレーム・モーションの再生・「この技ならこの姿勢へ」という書き込みは使わない。技（ジャブ・ウィービング・スウェー…）は **目標の時間変化（経路）** として書き、体がそれを物理で追った結果が見た目になる。
- 見た目が技に見えないときは、目標の経路か体の力学（バネの固さ・腰の折り方・重心）を直す。姿勢を描き足して誤魔化さない（例: ウィービングがスウェーに見えた → 腰から前へ折るヒップヒンジを体の力学として入れた）。

### 1.3 場合分けをしない（ユーザーが何度も明言した原則）
- 「フックなら強い」「急所なら一撃ダウン」「予備動作が大きいなら威力 1.5 倍」のような**種類での分岐を書かない**。結果は **向き・位置関係・速さ・質量・バネのエネルギー・材質の値** から連続に出す。
  - パンチの重さ: 体の軸と力の作用線の関係（`PunchMechanics`: 有効質量・腕の連結度）。
  - 一撃ダウン: 急所（回転の中心から外れた点）を速く振り抜くと頭が首の上でねじられ、その角速度の 2 乗で意識が飛ぶ（`Fighter.TwistHead`）。
  - 溜めの威力: 逆へ引く予備動作で体のバネ（脚の沈み・胴のひねり）にエネルギーを貯め、打ち出しで拳へ移す（`Fighter.TransferBodyMotion` / `BodySpringEnergy`）。
  - ダウン: 意識 → 体の張り（Tone）→ 腰を上げられる高さ（`StandReach`）が連続につながる。段階で状態を切り替えない。
- 数値の閾値を足したくなったら、それが物理量（力・エネルギー・応力）として説明できるかを先に考える。説明できない閾値は軸に反する。

### 1.4 材料で壊れる
- 体と物は**ボクセル**（材質: 皮膚・筋肉・骨・臓器・目・髪・服、武器なら鉄・木）でできていて、打撃は材質の値で削れ・潰れ・断たれる。肉が減ればその部位の力が落ち、骨が断たれればそこから先が落ち、臓器が壊れれば死ぬ。
- 武器（並行作業中、§7）は **圧力のモデル**: 触れた形がどれだけ狭い所に力を集めるか（応力の集中）と、材質の強さ・たわみ・引張だけで、切る・刺さる・弾かれる・折れるが決まる（柔らかい方が壊れ、強さが近ければ両方）。

### 1.5 一つの現象には一つのモデル
- 同じ現象を二つの式で書かない。拳と武器、プレイヤーとボット、VR とコントローラは**同じ体・同じ物理・同じ材料**を通る。
- 例外（ゲーム的な近道）を入れたら、§8「軸から外れている所」に必ず書き足し、後で物理・材料のモデルへ寄せる。

### 1.6 決定的であること
- 同じ種・同じ入力なら試合はビット単位で同じ（240 Hz の固定ステップ・単スレッドの Bepu・種付きの乱数）。記録は入力だけを持ち、再生で全チェックサムが一致することをテストが確かめている（`ReplayTests`）。
- 時計・スレッドの順・種なしの `Random` を試合の計算に入れない（音の揺らぎなど見た目・音だけは可）。

### 1.7 見た目が脅威を伝える
> 強さは、見えている体（寸法・材料・残った量）から出す。見えない倍率で強さを決めない。

- 筋力は筋肉の断面（太さ）に比例し、関節の力は断面 × てこの長さ、質量は部位の体積に比例させる（近道は §8）。体格（身長・腕・脚の長さ・筋肉の太さ）は箱の寸法（ボクセルの数は同じ）で表す。大きい・太い体は強く、基準の体格では今までと同じ（比 = 1）。
- 傷んだ部位の力の低下は、見えている欠損（残った筋肉の断面）と同じ量から出す。削れ・へこみ・折れた腕が見えていれば、その分だけ力も落ちている。感覚も同じで、目の残りが見える度合いを決め、傷んだ側の情報が遅れ・ぶれる（種付き、§1.6）。
- ボットの性格（`BotStyle` の好み）は入力元の違いであって体の強さではない。キャラごとの「能力値」を体の外に持たない。
- スタミナ・意識・臓器など直接見えにくい量は、見える手がかり（息遣い・顔色・ふらつき・`TiredLook`）で伝える。手がかりのために姿勢を書き込まない（§1.2）。見た目と強さがずれる所は §8 に書く。

### 1.8 ファイターは「体 ＋ 教育」の 1 ファイルから作る（2026-11-16、ユーザーの指定）
> 個性は体格と教育から出る。教科書（スタイル）は共通、教育はキャラごと。キャラ同士は不連続でよい。

- 1 人のファイターは **1 つのデータファイル**（キャラクターファイル）を読み込んで作る: 名前・国・顔・**体**（体格・武器・はめる物）・**教科書**（基にするスタイル: `champion`・`karate`…）・**教育**（教科書からの差分: 判断の係数・技の経路・回避の表・倒れた相手への攻め・相手ごとの備え）・**育ちの記録**（何を相手に、どの種で、何世代鍛えたか）。コードにキャラ名・キャラごとの分岐を書かない。キャラの違いはすべてファイルの値。
- **教科書 = スタイルの基本**（今まで育ててきたスタイル JSON・`PunchBook`・`DefenseBook`）。各キャラは教科書から出発し、**自分の体（体格・武器）と対戦相手に合わせて最適化**して強くなる。これが「教育」。今は Claude（とエージェント）がキャラごとに最適化する。将来はプレイヤーが体と武器を作り（キャラメイク）、新人を試合の合間に動的に育てるモードを作る。
- **教育は技（入力の側）であって体の強さではない**（§1.7 と両立させる）: 教育で変えてよいのは、目標の経路・タイミング・選び方・間合いの取り方など `FighterCommand` を出す側だけ。筋力・質量・材料・威力の倍率は教育で変えない（強さは体から、上手さは教育から）。技が上手くなって威力が上がるのは、経路が体のバネをうまく使うようになった結果として物理から出る。
- **教育の中では §1.3 を守る**: ファイルの値どうしの違い（キャラ間の不連続）は良いが、1 人のファイターの判断の中で「フックなら」「急所なら」と種類で分けない。相手ごとの備えは、相手の見える特徴（体格・武器・癖の読み）か相手のキャラの id で引く値の差し替えで、判断の式は同じ。
- **決定的であること（§1.6）**: 試合の中では教育は固定。学ぶ（ファイルが変わる）のは試合と試合の間だけ。記録は試合開始時の教育をそのまま持ち、再生でビット単位に同じになる。
- 最適化は**使っていない種・使っていない相手で比べ直してから**採る（その相手と種に合わせ込んだだけの教育を採らない）。育ちの記録に、比べた結果を残す。計画は `docs/plans/CHARACTER_EDUCATION_PLAN.md`。

---

## 2. 遊び方の 2 本柱（今後充実させる方向）

| | VR | コントローラ（方向キー＋少ないボタン） |
|---|---|---|
| 入力 | HMD と両手の位置 → 体フレームの目標（`PuppetMapping`。卓上の人形を操るときは両手の構えからのずれを 2 倍に増幅: `VrPlayerMapper.MotionGain`。一人称は増幅せず、目と同じ変換でコントローラの点 = 手の目標） | 方向と押したボタン = **その瞬間の方針（意図）** |
| 解釈 | 自分の手がそのまま目標 | 意図 + 状況（間合い・相手の拳の読み・自分の体勢）から、**その状況で最も適した技**を選ぶ |
| 実行 | 体がバネで追う | 技の経路（ボットと同じ `PunchSpec` / `DefenseBook`）→ `FighterCommand` → 体がバネで追う |

コントローラ操作の設計の決まり:
- **意図 → 技の選択 → 目標の経路**の 3 段。どの段もアニメーションを書かない。技の実行部はボットと共有する（ボットの「頭」とコントローラの「意図の解釈」は差し替え可能な選択部で、実行部は一つ）。
- 対応の例（ユーザーのイメージ）:
  - 後ろ ＋ 回避 → スウェー
  - 前 ＋ 回避 → スリップ・ダッキング・ウィービングのうち、来る拳に最も効くもの（右ストレートならスリップ、フックならウィービング／ダッキング）。選び方はボットの読み（`OpponentRead`）と回避の表（`DefenseBook`）を使う
  - 弱攻撃 → ジャブ系、強攻撃 → ストレート系。方向・間合い・回避の直後かで、フック・アッパー・ボディ・回避からの返し（体のバネの反発を使う）に変わる
- 「強い」は溜め（予備動作）の大きさで表す。威力は物理（体のバネ）で出る。ボタンで威力の倍率を掛けない。
- 現状: デスクトップは意図操作が既定。矢印/WASD で相手基準に移動、J/右クリックが弱、K/左クリックが強、保持で溜めて離して打つ。Space＋方向で回避、Space 単独でガード。L / 左 Shift / パッドの B＋方向でステップ（脚のバネで一気に詰める・下がる）。ステップの最中に打つと飛び込み（2026-12-12。操作では自動で飛び込まない）。`--control classic` で従来の操作を残す。技の経路は `TechniqueExecution` をボットと共有する（[docs/INTENT_CONTROL.md](docs/INTENT_CONTROL.md)）。

---

## 3. 構成（どこに何があるか）

```
src/Aigis.*            エンジン（物理 Bepu・描画 Vulkan・ボクセル・音）。Bepu の型は Aigis.Physics の外へ出さない
games/MiniRing/        ゲーム本体（ホスト非依存）
  FighterCommand.cs      入力の契約（§1.1）
  Fighter.cs             アクティブラグドール: 目標をサーボ・PD で追う、足の運び、意識・張り・ダウン、体から拳へのエネルギー
  FighterTuning.cs       調整値のすべて（意味と根拠をコメントに書く）
  PunchMechanics.cs      パンチの重さ（有効質量・連結度）
  BoxingGame.cs          リング・2 体・当たり判定（ApplyHit: 運動量の受け渡し）・ラウンド・得点
  Voxels/                体の中身（BoxerAnatomy）、削れ・断裂・死（BoxerBody）、.vox の行き来
  Bots/                  技（Technique/PunchSpec/Defense/Combo）、BoxerBot、読み（OpponentRead）、スタイル JSON、倒れた相手への攻め（GroundStrike）
  Characters/            キャラクターの名簿（roster/<id>/fighter.json: 1 人 1 フォルダのパッケージ（FighterPackage）= 体 ＋ 教科書 ＋ 教育 ＋ 育ちの記録、countries.json: 国旗の表。全員架空）と、教育の解決（EducationResolver）、ボクセルから写す肖像（docs/CHARACTERS.md §5）
  RingLayout.cs          リングの大きさ（試合の標準は拳も武器も 5.3 m。物理は実物大で、表示は `DisplaySpace` で人形の大きさ）と始めの立ち位置（両者のコーナーから。ドリルは Centered で中央から）・ニュートラルコーナー
  LivingRoom.cs          部屋（実物大）。床・ローテーブル・台座は当たり判定を持つ（破片が転がる。PhysicsVersion に響く）
  RoomAssets.cs / ArenaLook.cs   素材（CC0）・照明（描画だけ。試合に響かない）
games/MiniRing.Arena/  ボット同士の対戦場・ドリル・動画（miniring-arena）
games/MiniRing.Desktop/ games/MiniRing.Vr/   ホスト
tests/MiniRing.Tests/  単体・ヘッドレス物理・visual（GPU スナップショット）・Probe（調査用、通常の実行から外す）
docs/                  仕組みの説明と PDCA の記録（索引は docs/README.md）
```

### 文書（全部の一覧は [docs/README.md](docs/README.md)）

触る題の文書だけを読む。20 KB を超える物（`VOXEL_DAMAGE`・`BOTS`・`KARATE` など）は全部を読まず、`Grep` で節を探してその節だけ読む。

| いつ | 読む文書（`docs/`） |
|---|---|
| 続きから始める・並行の作業を知る | `STATUS.md`（題を Grep で）・`WORKFLOW.md`（進め方）・`DELEGATION.md`（渡し方） |
| 道具を選ぶ | `TOOLS.md`・§5 のスキル |
| 近道・版 | `DEBT.md`（関わる部分を触る前に、その項目を）・`VERSIONS.md` |
| 層・物理の約束 | `ARCHITECTURE.md`・`PHYSICS_CONSTITUTION.md`・`REPLAY.md`・`REUSE.md`（エンジン） |
| 速さ | `PERFORMANCE.md`（結果を変えない最適化の決まり） |
| 試合が分かれた・当たり・判断を調べる | `STATE_DIFF.md`・`HIT_LOG.md`・`BOT_TRACE.md`・`BALANCE_LEDGER.md`・`MOTION_WORDS.md` |
| 体・材料・壊れ方 | `BOXING.md`・`VOXEL_DAMAGE.md`・`VOXEL_EDITING.md`・`CHARACTERS.md`・`CLOTHING.md`・`XENOBIOLOGY.md`・`plans/PUNCH_SPEED_HANDOFF.md` |
| ボット・教育 | **教育を磨く前に `FIGHTER_TRAINING.md`**・`BOTS.md`・`MOVES.md`・`FIGHTER_KIT.md`・`LEARNING_PLAN.md`・`ROSTER_REPORT.md`・`EXCITEMENT.md`（面白さの測り方） |
| 素手・足・組み技 | `KARATE.md`・`TAEKWONDO.md`・`MUAYTHAI.md`・`GRAPPLING.md`・`GRAB.md`（引きずる・拾う・投げる） |
| 武器 | `VOXEL_WEAPONS.md`・`WEAPON_DEFENSE.md`（守り）・`SWORD_MOTION.md`・`CLUB_FIGHTING.md`・`BOJUTSU.md`・`TONFA.md`・`SWORD_SHIELD.md`・`LIGHTSABER.md`・`FIREARMS.md`・`WEAPON_CATALOG.md`・`BLADE_CUT_STUDY.md`・`ONE_CUT.md`・`TAMESHIGIRI.md` |
| 操作・VR | `INTENT_CONTROL.md`・`VR_MOTION.md`・`TUNING.md`（実機で確かめる） |
| 団体・会場・番組 | `ORGS.md`・`VFC.md`・`KENDO.md`・`RANKING.md`・`STAGE_LOOK.md`・`BREAK_ROUTINE.md`・`SOUND.md`・`TV_BROADCAST.md`・**台本を LLM に書かせる前に `LLM_CONTENT.md`**・`commentary/README.md`・`MEDIA.md`（動画の保管） |

**記録**（経緯・測定の生の値）は、その経緯が要るときだけ見出しで探す: `docs/BOT_PDCA.md`・`docs/arena/*`・`docs/LEARNING_PLAN.md` の記録の節・`docs/plans/done/`（終わった指示書と報告。報告が出た指示書はここへ移す）・`docs/VERSIONS.md`。

---

## 4. 変更するときの決まり（チェックリスト）

1. **軸の確認**: 変更が §1 のどれにも反しないか。分岐・姿勢の書き込み・物理で説明できない閾値を入れていないか。
2. **調整値は `FighterTuning`（体・物理）か `BotStyle`/JSON（ボット）へ**。コードに数字を埋めない。値の横に「何の量か・なぜその値か（測った結果）」を書く。
3. **版を上げる**:
   - 体の物理・当たり・静的な形（リング・部屋・会場の当たり判定を含む）を変えたら `Fighter.BodyVersion`（旧名 `PhysicsVersion` は同じ値の別名）を上げる。
   - 材料の値・材料の局所の式（`Aigis.Physics.Voxels`）を変えたら `MaterialTable.Version` を上げる。
   - ボットの判断を変えたら `BoxerBot.LogicVersion` を上げる。
   - 結果を変えないはずの変更（整理・最適化・描画）は `bash tools/remote-same.sh` で確かめる（master との枝分かれの点と、名簿・武器・会場の 20 場面をビット単位で比べる）。
   - 履歴は [docs/VERSIONS.md](docs/VERSIONS.md) の先頭に 1 行足す（コードの注釈は今の版の 1 行だけ）。並行の枝で番号がぶつかったら、マージで次の番号にして両方の枝の名前を書く。
   - 古い記録が再生できなくなるのは正しい（黙ってずれるより良い）。
4. **シェーダー（`ShaderSource` などの GLSL）を変えたら `PrecompiledShaders` の SPIR-V を作り直す**: コミットしてから `bash tools/remote-arena.sh src/Aigis.Render/PrecompiledShaders.cs -- shaders`（手元なら `... shaders --out 同じ道`）。変わった配列だけが置き換わる。忘れると `PrecompiledShadersSyncTests` が落ちる。GLSL の中は ASCII だけ。
5. **テスト**: 新しい振る舞いには、それが物理として起きていることを数値で確かめるテストを書く（例: 「踏み込みながら打つと拳が速く、体はそのぶん遅くなる」）。バグ修正には再発防止のテストを 1 つ。期待値が物理として間違っていたらテストを直す（説明を添える）。テストが守るのは試合の面白さ・物理が壊れないこと・モデル間の関係（ボクセル ↔ 力学 ↔ 生理）で、見た目（形の寸法・当たる部位・色）は固定しない（目で見る: 7）。**金型を持たない**: 版ごとに取り直す固定のチェックサムや測った値の写しは書かず、同じビルドの中の比較（「教育が空 ≡ 教科書」など）か物理の不変量（順序・保存・単調）で書く。決定性は `ReplayTests`・`FixedSimulationTests` が見る。
6. **テストは 2 段**: 変更中は速い段（`bash tools/remote-test.sh fast`、tower32 で約 4 分）、完了の前に全部（`bash tools/remote-test.sh`、12 並びで約 5 分）。この PC は RAM が少なく、手元のビルドとテスト（`run.cmd test [all]`）は途中で落ちることがある。終了コードは 0 = 走った物が全部通った（飛ばしたテストは一覧に出る）、1 = 落ちた・組めなかった（ビルドのエラーを表示する）。raytrek は別の作業に使うので `--host raytrek` は頼まれたときだけ。試合・長い物理を回すテストのクラスには `[TestCategory("slow")]` を付ける（目安: クラスで 3 秒以上）。調査用のクラスは名前に Probe を含め `[TestCategory("Probe")]` を付ける（目印で外す。通常のクラスに Probe のメソッドを置かない。`TestSuiteRulesTests` が見る）。増えたテストの件数は報告に「README の件数 +N」と書く（README は統合役が合わせる）。
7. **目で見る**: 見た目・動きに関わる変更は、visual テスト（`.visualcheck/*.png`）か動画を作って**自分で中身を見てから**完了と言う。PNG があること・動画ができたことは正しさの証明ではない。動画は `py -3 tools/sheet.py <動画.mp4> [out.png] [--count 12] [--times 3.2,4.0]` で時刻入りのコマを格子に並べた 1 枚にして読む。
8. **文書**: 仕組みを変えたら該当の `docs/*.md`（と `docs/GUIDE.html` の該当節）を直す。ボットや技を磨いたら `docs/BOT_PDCA.md` に、仮説 → 測った結果 → 採否を書き、生の記録を `docs/arena/` に残す。採否の比べ直し（使わなかった種・`PairedEvaluation.Confirm`）の結果は `docs/arena/confirm.jsonl` に 1 行の JSON で残る（新しい比べ直しの道具は `ConfirmLog.Append` を呼ぶ）。
9. **コードレビュー**: 書いたら別の目（レビュー用のエージェント）で見る。指摘は直すか、直さない理由を言う。
10. **ファイターの攻め・受けを変えるとき**（教育・技の経路・`BotStyle`・ボットの判断）: 変える**前と後**に `tools/swinggeom/strikes.py` を同じ引数で回し、`compare.md` の表を報告に貼る。段の意味と直す場所は diagnose-strikes スキル（`.claude/skills/diagnose-strikes/SKILL.md`）。
11. **体の支えと動きの力学を変えるとき**（脚のサーボ・関節の強さ・外から足す近道・釣り合いの傾き・足の運び・関節の限界・IK）: 変える**前と後**に `balance`（と bout なら `motionaudit`）を同じ引数で撮り、`balancecard.py --compare` の表を報告に貼る。手順と症状ごとの道具は diagnose-body スキル（`.claude/skills/diagnose-body/SKILL.md`）。

## 5. 確かめ方（道具）

**症状から道具を選ぶ（調べる前に該当のスキルを読む）**: **ファイターの攻め・受けを直す（強くする・当たらない・届かない・受けられない）→ まず diagnose-strikes**（全部の打ちを読んで、どの段で失敗したかを数える） ／ 体の支え・立つ・歩く・脚 → diagnose-body ／ ボットの判断・技・教育 → diagnose-bot ／ 当たり・武器・壊れ方・K.O. → diagnose-hits ／ 速さ・重いフレーム → diagnose-perf ／ 試合・チェックサムが思わぬ所で変わった → diagnose-divergence ／ 見た目 → verify-visual。
どの道具も試合を変えない（読むだけ）。同じ場面・種・引数なら同じ試合なので、1 つの道具で見つけた時刻を別の道具でそのまま見られる（道具が「次に見る」コマンドを出す）。

よく使う物だけ。全部（剣・棒・蹴り・中継・生配信・CMA-ES など）は [docs/TOOLS.md](docs/TOOLS.md)。Arena は `dotnet run --project games/MiniRing.Arena -c Release -- <コマンド>`（以下 `...`）。

| 目的 | コマンド（リポジトリの根で） |
|---|---|
| 速いテスト | `dotnet test tests/MiniRing.Tests --filter "TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe"`（= `run.cmd test`） |
| 全テスト | `dotnet test tests/MiniRing.Tests --filter "TestCategory!=visual&TestCategory!=Probe"`（= `run.cmd test all`。tower32 で 12 並び・約 5 分: `bash tools/remote-test.sh`） |
| 調査用の Probe | `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~<名前>" --logger "console;verbosity=detailed"` |
| 版・コマンドの引数 | `... version`・`... help <コマンド>` |
| 総当たり | `... league --bouts 4 --seconds 60 --out docs/arena/<名前>.md`（名簿のキャラどうしは `rosterleague`） |
| ドリル | `attacklab`・`finishlab`・`karatelab`・`drill`・`basics`・`formlab`・`guardlab`（引数は docs/TOOLS.md） |
| 攻め・受けがどの段で失敗しているか（全部の打ちを読んで数える。武器・拳・蹴り・肘。**ファイターを直す前と後に**） | `py -3 tools/swinggeom/strikes.py --pairs jin:konrad,jin:edgar --bouts 8 --seed 1 --name <題> [--before <前の場所>] [--host tower32]` → `tally.md`・`compare.md`（diagnose-strikes スキル） |
| 試合の動画 | `... video --red champion --blue swarmer --seconds 40 --out docs/video/<名前>.mp4`（ffmpeg が要る） |
| ある瞬間に何が起きたか（ボットの判断・当たり・試合のずれ） | `... bottrace`（docs/BOT_TRACE.md）・`... hitlog`（docs/HIT_LOG.md）・`... statedump` を 2 本 → `py -3 tools/statediff.py a.tsv b.tsv`（docs/STATE_DIFF.md） |
| 動きを 1 枚で見る・おかしな瞬間を探す | `... motioncard --scene jab\|sword --form kesa\|kick\|claw\|bout --out media_tmp/motion/<名前>`・`... motionaudit --replay x.mrrep`（3 面の残像と軌跡・時系列・動きの言葉 `docs/MOTION_WORDS.md`・引っかかり / 隙間 / 滑り / 震えの一覧。`docs/plans/MOTION_TOOLS_PLAN.md`） |
| 立つ・歩く体の力の釣り合い（誰が体重を持つか・足だけで出せる動きか・関節のモーメント） | `... balance --scene stand\|walk\|push\|bout --out media_tmp/balance/<名前>`、絵は `py -3 tools/balancecard.py media_tmp/balance/<名前>.balance.json`（`docs/BALANCE_LEDGER.md`） |
| 動きの並べ比べ・人の幅 | `... motioncard --scene sword --char jin --form shomen --tune textbook\|trained --card no --out media_tmp/motion/<名前>` を 2〜3 本撮って `py -3 tools/motioncard.py --compare a.motion.json,b.motion.json --labels 教科書,教育`。人の幅は `... motionhuman`。動画（`video`・`imitate`）の左下に撮った物（コマンド・種・版）が焼き込まれる |
| 受けの研究（受けた・受け損ねた打ちの 1 本を、脳・命令・刃の位置の時刻入りの 1 枚に） | `... weaponexcitement --only a:b --bouts 1 --seed S --ledger <dir> [--video <dir>/x.mp4]` → `py -3 tools/defensecard.py <dir>/a-b-S.defense.jsonl`（guardlab・stancelab も `--ledger`。判定は `DefenseJudge` の 1 か所、`docs/WEAPON_DEFENSE.md` §31） |
| 動画を 1 枚で見る | `py -3 tools/sheet.py docs/video/<名前>.mp4 --count 12`（`<名前>.sheet.png`。区間は `--from/--to`、決まった時刻は `--times`） |

**動画・画像の出力先（2026-12-19、ユーザーの指定）**: ワークツリーを消すと中の動画も消えるので、動画・撮影物・大きな生の記録は **リポジトリより上の `E:/repos/ClaudeProjects/vgv-media/<題>/`**（git の外・ワークツリーの外）へ出す（`--out` にその絶対パスを渡す。ワークツリーの中の `media_tmp/` は使わない）。報告にはそのパスを書く。

撮った動画・記録は、世代を区切るときに `media/<世代>/` へ移し、`docs/MEDIA.md` に足す。動画を縮めるときは**音を残す**: `ffmpeg -i in.mp4 -vcodec libx264 -crf 30 -preset slow -vf scale=960:-2 -c:a aac -b:a 96k out_small.mp4`（`-an` は音を消す）。

## 6. 過去の失敗から（同じことをしない）

- **半端な置き換え**: perl/sed の正規表現で複数行を置き換え、一部だけ当たった・ファイルの先頭に入った。複数行の変更は Edit か、置き換え前に「元の文字列が 1 回だけある」ことを確かめるスクリプトで行う。CRLF のファイルがある（改行をそろえてから比べる）。
- **確かめずに完了**: ドリルの動画で、受け手が既定の技表のまま・カウンター無しで撮られていた（ユーザーに「ワンツーが無い」と指摘された）。動画・画像は自分で見る。
- **見た目を姿勢で直そうとする**: ウィービングがのけぞって見えた原因は、腰から折る力学が無かったこと。姿勢を描くのでなく体のモデルを直した。
- **エネルギーの出どころが無い**: 体から拳へ移すエネルギーは、体が持っている分（運動エネルギー＋バネのエネルギー）までで、移した分だけ体を止める。上限の無い加算はしない。
- **全部を同時に変えて原因が分からない**: ドリル（1 つの技だけを、同じ相手の同じ拳に対して）で基本動作を磨いてから、実戦（リーグ）で確かめる。

## 7. 並行して進んでいる作業

**しばらくの順番と合格の条件は `docs/plans/ROADMAP_2026-12-26.md`**（体の直しをまとめる → 体の版を固定 → 測り直す → 伸ばす。固定の進め方はユーザーの返事待ち）。

題ごとに、どこまで本体に入ったか・残り・引き継ぎの文書は [docs/STATUS.md](docs/STATUS.md)。**続きの作業・近い題に触るときは、先にその題を `Grep` で探して、その項だけを読む**（全部は読まない）。書くのは統合役。
知らずに触ると間違える物だけをここに置く:

- **本体に無い（枝だけ）**: 倒れた相手への武器のとどめ `shelf/ground-weapon-finish`・間の層 `shelf/rhythm-layer`・16 人対戦と超軽量ボクセル `shelf/lite-voxel-codex`。
- **凍結**: 関節トルクだけで立つ・歩く。試合の体はホバーのまま。続けるのは枝 `claude/layers-boxing-1e2e27`（master へ入れない）と、ラボ `E:/repos/ClaudeProjects/RagdollBalanceVGV` だけ。
- **ユーザーの判断で近道のまま**: 材料の倍率 0.4（DEBT「実物大の相似の換算」）・こん棒と六尺棒の弱さ（打つ端の質量は足し直さない。DEBT・STATUS「握った武器の打撃の質量」）。
- **順位表は古い版のまま**（体 171）。体・材料・ボットの判断を変えた枝がそろったら、統合役が `rankleague run --update yes`（約 1,200 試合・30〜40 分）で取り直して `publish` する。

## 8. 軸から外れている所（技術的な負債。直す方向は軸へ寄せること）

中身は [docs/DEBT.md](docs/DEBT.md)（約 170 項目）。ゲーム的な近道を入れたら DEBT.md に足し（§1.5）、関わる部分を触る前にその項目を読む。直したら項目を消す。
項目の名前の一覧は `Grep` で引く（`pattern: ^- \*\*[^*]+\*\*`・`-o: true`・`path: docs/DEBT.md`）。触る型・値の名前（`EdgeSection`・`MaxPushOut` など）でも引ける。

---

## 9. ユーザーとのやり取り

- 日本語で答える。プッシュは頼まれたときだけ。コミットに Co-Authored-By 等の付記はしない。
- **既定の進め方（2026-11-19、ユーザーの指定）**: ユーザーが例外を言わない限り、書く作業の依頼はすべて [docs/WORKFLOW.md](docs/WORKFLOW.md) の作業セッションとして進める。ユーザーは決まった書式で頼まない。
  1. 最初の返事で、**完了の条件**（見た目・数字・動画）と**触る範囲**を自分で決めて 1〜2 行で言う（分からなければ先に調べてから言う）。そのまま進める（返事を待たない。決められない判断だけ聞く）。
  2. master の根にいて、統合役（ユーザーがそう決めたセッション。今は「VGB POC」）でなければ、**書く前にワークツリーへ移る**（`EnterWorktree`、`.claude/worktrees/<題>`・枝 `claude/<題>`）。読むだけの依頼は移らない。
  3. 終わったら**枝にコミットして**、「出せる」と、やったこと・確かめたこと・残したことを報告する。master へのコミット・マージ・プッシュは、統合役か、ユーザーが頼んだときだけ。
- ユーザーは Remote Control（スマホ）で見ていることが多い。動画・画像は SendUserFile で送り、30 MiB を超えるものは縮めて（音を残して）送る。
- 見た目の評価はユーザーの言葉が正（「スウェーに見える」「ワンツーが無い」）。数字が良くても見た目が違えば直す。

## 10. 作業の分担（Claude が判断し、実装は Codex / Sonnet へ）

- 重い判断（設計・軸との整合・採否・結果の検証）は Claude が行い、指示書 `docs/plans/CODEX_BRIEF_*.md` に書く。実装・測定・動画は Codex（無ければ作業役のエージェント `measure` = Sonnet 5.6）に渡す。別の目での切り分け・採否は `judge` = Opus 5.6（`.claude/agents/`。モデルは別名でなく正式な ID で指す）。
- 1 回の実行で終わる大きさに分け、優先順・完了の条件・確かめ方を書く。並列は触るファイルが重ならない作業だけ、別のワークツリーで。
- **tower32 は `D:\LegacyCFDWork\miyazaki` で作業し、終わったら一時ファイルを消す**（`bash tools/remote-clean.sh --yes`。C: には置かない。[docs/WORKFLOW.md](docs/WORKFLOW.md) §5.1、2026-12-23 ユーザーの指定）。
- セッションとワークツリーの進め方は [docs/WORKFLOW.md](docs/WORKFLOW.md): master の根に書くのは統合役だけ・1 作業 = 1 セッション = 1 ワークツリー（`.claude/worktrees/<題>`）・README の件数・§7・版の番号の確定は統合役が書く・全テストが通るまで次の枝を入れない。
- 報告はうのみにしない: テストを緩めた所・数字・動画は Claude が確かめてから伝える。
- Codex の起動・止め方・残量、raytrek での実行の手順は [docs/DELEGATION.md](docs/DELEGATION.md)。
