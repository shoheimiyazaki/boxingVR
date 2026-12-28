# 文書の一覧

`docs/` の文書の索引。1 つの題に 1 つの文書で、**今の仕組み**を書く（経緯と生の測定は記録の文書へ）。文書を足したら 1 行足す（`DocsRulesTests` が、`docs/*.md` が全部ここに載っているかと、リンク先があるかを見る）。

- **読み方**: 触る題の文書だけを読む。20 KB を超える物（`VOXEL_DAMAGE`・`BOTS`・`KARATE` など）は `Grep` で節を探し、その節だけを読む。
- **記録**（経緯が要るときだけ見出しで探す）: `BOT_PDCA.md`・`arena/`・`LEARNING_PLAN.md` の記録の節・`VERSIONS.md`・`plans/done/`（終わった指示書と報告）・`archive/`。
- **計画と引き継ぎ**は `plans/`（どれが生きているかは [STATUS.md](STATUS.md)）。人向けの解説は [GUIDE.html](GUIDE.html)。

## 進め方・道具・決まり

| 文書 | 中身 |
|---|---|
| [STATUS.md](STATUS.md) | 作業の流れの今: 題ごとに、どこまで入ったか・残り・引き継ぎの文書 |
| [WORKFLOW.md](WORKFLOW.md) | セッションとワークツリーの進め方: 統合役・1 作業 1 ワークツリー・統合の手順と止める決まり・片付け（`tools/wt-status.sh`）・並列の数（CLAUDE.md §10） |
| [DELEGATION.md](DELEGATION.md) | Codex・Sonnet・raytrek への渡し方（CLAUDE.md §10） |
| [TOOLS.md](TOOLS.md) | 確かめ方の道具の全部（CLAUDE.md §5） |
| [ARCHITECTURE.md](ARCHITECTURE.md) | 層と制御の流れ、VR ホスト、座標系 |
| [PHYSICS_CONSTITUTION.md](PHYSICS_CONSTITUTION.md) | 物理の憲法: 軸（CLAUDE.md §1）を層と約束の形に書いた、長く変わらない原則。守れている所・違反の地図は `plans/PHYSICS_LAYERS_MAP.md` |
| [DEBT.md](DEBT.md) | 軸から外れている所（近道）の中身（CLAUDE.md §8） |
| [VERSIONS.md](VERSIONS.md) | `PhysicsVersion`・`LogicVersion` の履歴 |
| [REUSE.md](REUSE.md) | エンジン（Aigis）と iTVision から持ってきたもの、エンジンへの変更 |
| [MEDIA.md](MEDIA.md) | 動画・リプレイの保管（`media/<世代>/`、git の外）の索引と、世代の区切り方 |

## 調べる・測る

| 文書 | 中身 |
|---|---|
| [PERFORMANCE.md](PERFORMANCE.md) | 物理の 1 フレームの処理ごとの時間（`perf`）、重い所と直した記録、結果を変えない最適化の決まり |
| [REPLAY.md](REPLAY.md) | 記録と完全再現 |
| [STATE_DIFF.md](STATE_DIFF.md) | 試合がどこで分かれたか（`statedump`・`statediff`） |
| [HIT_LOG.md](HIT_LOG.md) | 試合の出来事の年表（`hitlog`）: この一撃は何をして、なぜ切れた / 切れなかった / 倒れたか |
| [BOT_TRACE.md](BOT_TRACE.md) | ボットの判断の記録（`bottrace`）: なぜその技・守りを選んだか |
| [BALANCE_LEDGER.md](BALANCE_LEDGER.md) | 釣り合いの帳簿（`balance`）: 重心の動きを床（足ごと）・外から足す近道（出どころの名前つき）・当たりに分け、要る作用点と支え・脚の関節のモーメントで、立つ・歩く体の力学のどこを直すかを決める |
| [MOTION_WORDS.md](MOTION_WORDS.md) | 動きのたとえ（万歳・腰から折る・U 字・軌道面・鉄棒をくぐる…）と測れる量の辞書。motioncard の言葉の説明と同じ定義 |
| [EXCITEMENT.md](EXCITEMENT.md) | 試合の面白さの測り方: 見どころ（打ち合い・紙一重・カウンター・ダウン・骨折…の物理の定義）・観客の見込みの驚きとはらはら（ドラマ）・慣れのある興奮の曲線（緩急）・テストの床 |
| [ROSTER_REPORT.md](ROSTER_REPORT.md) | 名簿の総当たり（組ごとの勝率と区間）・技ごとの間合いとダメージ・得意 / 不得意の距離を測り、ゲームの画像入りのレポート（Data 型の Artifact）にする手順・定義・考察の書き方（道具は `tools/roster-report/`） |
| [TUNING.md](TUNING.md) | 調整値（`FighterTuning`）の持ち方と、実機での確かめ方 |
| `arena/*.md` | ドリル・リーグの生の記録 |

## 体・材料・壊れ方

| 文書 | 中身 |
|---|---|
| [BOXING.md](BOXING.md) | パンチの力学・足の運び・部位ダメージ・打撃音・調整表 |
| [plans/PUNCH_SPEED_HANDOFF.md](plans/PUNCH_SPEED_HANDOFF.md) | 拳の速さと乗る質量を実物へ寄せる段の引き継ぎ（今の数字・否定した仮説・まだ分からないこと・道具・再開の順） |
| [VOXEL_DAMAGE.md](VOXEL_DAMAGE.md) | ボクセルの体（削れ・弱り・断裂・死・意識）、砕け散る見た目と音 |
| [VOXEL_EDITING.md](VOXEL_EDITING.md) | ボクセルを Vengi で直す（.vox） |
| [CHARACTERS.md](CHARACTERS.md) | キャラ（スタイル JSON の `Build`・`Face`）、体格と力の式、顔のテンプレート、目の損傷と見えの限定 |
| [CLOTHING.md](CLOTHING.md) | 選手の服（描画だけ）: 場に合った服（衣装だんす `Characters/wardrobe.json`）・体に沿うボクセルの殻・揺れる板の布（PBD）・裂ける / 血を吸う・`--attire` |
| [XENOBIOLOGY.md](XENOBIOLOGY.md) | 異星の生き物 3 種の空想生物学（母星トゥルガ・進化・代謝）と、形・色・狩り方の値への対応、`Morphology` の作り、体長 30 cm の寄生種ジュルグ（会場の仕掛け `crawl`、会場 `hatchery`） |

## ボット・教育・ファイターのファイル

| 文書 | 中身 |
|---|---|
| [BOTS.md](BOTS.md) | ボットの技と、改善の記録（サイクルごとの仮説・結果・採否） |
| [BOT_PDCA.md](BOT_PDCA.md) | ボットの技と、改善の記録（サイクルごとの仮説・結果・採否） |
| [FIGHTER_TRAINING.md](FIGHTER_TRAINING.md) | **ファイターの鍛え方（ノウハウ）**: 選抜 → 使っていない種での確かめ、必要な試合数、効いた物・効かなかった物の表、落とし穴、道具。教育を磨く前に読む |
| [FIGHTER_KIT.md](FIGHTER_KIT.md) | ファイターキット（`vgv-fighter`、AI エージェント向け・リリースに同梱）: new・check・bout・debug・fit-profile・pack・import・train（予定）、fighter.json の欄・JSON の答えと終わりの番号・発行の手順（スキル make-fighter） |
| [MOVES.md](MOVES.md) | 技のファイル（`*.move.json`）の欄 |
| [LEARNING_PLAN.md](LEARNING_PLAN.md) | スタミナの効き方の総当たりと、経験で学ぶボットの計画、§9 進化と強化学習（P0〜P4）の計画（タスクと記録を兼ねる） |
| [VERSUS.md](VERSUS.md) | 拳・棍棒・バット・刀・ロングソードの練習試合（`versus`） |

## 素手と足・組み技

| 文書 | 中身 |
|---|---|
| [KARATE.md](KARATE.md) | 正拳の実装・測定の途中記録と、未実装の空手家・蹴りの一覧 |
| [TAEKWONDO.md](TAEKWONDO.md) | テコンドー: 膝の制御・蹴りの経路・教科書・キャラ（テユン）・測定・近道 |
| [MUAYTHAI.md](MUAYTHAI.md) | ムエタイ（ボクシングの拳 + テコンドーの蹴り + 肘打ち）: 肘の物理（上腕・前腕の骨が拳・蹴りと同じ接触で当たる）・肘の経路・教科書・キャラ（ナロン）・測定・近道 |
| [GRAPPLING.md](GRAPPLING.md) | 掴み・崩し・投げ・関節技: 支えを床から出す体・肘の靭帯・柔術家（`ren`）と組み技の教科書・`throwlab` の研究の記録（§6） |
| [GRAB.md](GRAB.md) | 掴みの段 G: 倒れた相手を引きずる・持ち上げる（`GroundGrab`）、床の物（鉄パイプ・椅子・瓶・板）を拾う・形から近い武器の型で振る・投げる（`PropHandling`・`NearestWeapon`）、会場の拾える物、意図操作の掴む（G）・`grablab` の記録 |

## 武器

| 文書 | 中身 |
|---|---|
| [VOXEL_WEAPONS.md](VOXEL_WEAPONS.md) | 武器のボクセル: 形・材質・圧力のモデル・しなりと折れ |
| [WEAPON_CATALOG.md](WEAPON_CATALOG.md) | 武器カタログ 120 本（形と材質だけのファイル・`catalog:<id>` で握る・`weapons` コマンド・足し方） |
| [WEAPON_DEFENSE.md](WEAPON_DEFENSE.md) | 武器を選ばない守り（読み・受け流し・足と頭で外す・間合いを保つ）と守りのドリル（guardlab） |
| [SWORD_MOTION.md](SWORD_MOTION.md) | 両手の剣（刀・ロングソード・バット）: 動きの出どころ・型・間合い |
| [STICK_MOTION.md](STICK_MOTION.md) | 棒人形で動きを安く設計する（`stick`）: 線分・関節の範囲・IK・効率と関節の力 |
| [CLUB_FIGHTING.md](CLUB_FIGHTING.md) | こん棒と、刃の無い武器の打撃 |
| [BOJUTSU.md](BOJUTSU.md) | 棒術（六尺棒）: 棒の形・両手の握り・両端を使う型の経路・教科書・測定・近道 |
| [TONFA.md](TONFA.md) | トンファー（両手にはめる木の棒）: 形・打ち方・前腕の受け・教科書・測定・近道 |
| [SWORD_SHIELD.md](SWORD_SHIELD.md) | 片手剣と盾: 盾の形・片手の型・左手で覆う守り・教科書・測定・近道 |
| [LIGHTSABER.md](LIGHTSABER.md) | ライトセーバー（プラズマの刃）: 触れたボクセルを熱で消す（押さない）・刃どうしは弾き合う・光る（点光源）・焼いた切り口は塞がる・専用の音（刃どうし・焼き切る・振りの唸り）・キャラ（ヒカル） |
| [FIREARMS.md](FIREARMS.md) | 銃（拳銃・ショットガン・サブマシンガン）: 弾の物理（材質で止まる・抜ける・跳ねる）・反動・手で込める装填・銃のボット・操作（デスクトップ `--gun`・VR）・測定（`gunlab`）。団体の試合では使えない |
| [TAMESHIGIRI.md](TAMESHIGIRI.md) | 試し斬り（竹の的）: 竹の材料（繊維の異方性）・的の設定・ボットの 1 振りで断てる本数（教育の目的関数）・`tameshigiri` コマンド・腕の無い刀の物差し・近道 |
| [BLADE_CUT_STUDY.md](BLADE_CUT_STUDY.md) | 刃の切れ味の計測（1 関節の円弧の振り）: 速さ・運動量・エネルギーのどれが斬る量を決めるか、肉は斬れて骨は断てない境目、実物との比べ（`bladecut`） |
| [ONE_CUT.md](ONE_CUT.md) | 刀で無抵抗の相手の首・腕を 1 振りではねる課題（`onecut`）: 切れない原因の切り分け、経路の探索、打つ点に乗る腕の質量（体 160） |

## 操作・VR

| 文書 | 中身 |
|---|---|
| [INTENT_CONTROL.md](INTENT_CONTROL.md) | 意図で動かす操作（デスクトップの既定）: 意図 → 技の選択 → 目標の経路 |
| [VR_MOTION.md](VR_MOTION.md) | VR で武器を持つ（`--weapon`・トリガーで握る／離すと滑る・コントローラの向き）、VR の動きの記録（`.vrmotion`）と、記録をなぞる（`imitate --vrmotion`）、実機で試す手順 |

## 団体・会場・番組・音

| 文書 | 中身 |
|---|---|
| [VFC.md](VFC.md) | VFC（Voxel Fighting Championship、何でもありの団体）: ダウンを取らない・決着は死か意識を失って倒れたまま 10 カウント（2026-12-17、レフェリー無しで数える間も打てる）・5R で決着がつかなければ引き分け・休みに前線の再生で速く治る（WVC はほぼ治らない、IVF は標準）・六角形の金網の檻。団体の違いは `games/MiniRing.Arena/Orgs/<id>.json`（見せ方と試合の決まり）、撮影は `--org vfc`・札の `"org"` |
| [ORGS.md](ORGS.md) | 4 団体（WVC（2 部門）・VFC・IVF・VKF）の決まり・出場の条件・階級と計量・王座とランキングの比べと、記録（`Orgs/standings/`）・道具（`weighin`・`rankings`・`title`）。IVF = 階級制のボクシング団体（3 ノックダウン制） |
| [KENDO.md](KENDO.md) | VKF（剣道の団体、防具なし・木刀、袴と素足）: 有効打突の決まり（`PointRules`: 的・刃筋・勢い・相打ち・反則・延長）・コートの白線・型を木刀に合わせた記録・けがと K.O. の数・残り（竹刀と防具はコードに残るが今は使わない） |
| [BOKUTO.md](BOKUTO.md) | 撲刀と全日本撲刀連盟（VKF）の設定集: 競技・団体・大会の名前、標語、真剣之部（決まりの値と測定は KENDO.md） |
| [RANKING.md](RANKING.md) | 4 団体の 100 位までのランキング（種から作った 720 人・癖・トーナメント → 順位決定戦 → 総当たり → 王座戦 `rankleague`・記録）と、ゲームモード「ランキング挑戦」（鍛えたボットで王者まで勝ち抜く・`rankleague climb`） |
| [BREAK_ROUTINE.md](BREAK_ROUTINE.md) | ラウンドの間の休みの選手の動作（水を飲む・汗を拭く・スマホ・電話・深呼吸…）: 目標の経路・選び方・小物（ボクセルの物）・近道 |
| [STAGE_LOOK.md](STAGE_LOOK.md) | 会場の見た目: 会場専用の描画と CC0 の素材（試合に響かない） |
| [SOUND.md](SOUND.md) | 打撃音: 確定した打撃からの 1 音と、傷の層 |
| [TV_BROADCAST.md](TV_BROADCAST.md) | WVC のテレビ中継の動画の作り方と決まり（撮影・カメラ・リプレイ・実況の下書き・声・点検・結合） |
| [commentary/README.md](commentary/README.md) | 動画の語りの LLM 向け説明書: 型（テレビの実況＋解説・一人実況・心の声）× 役 × 個性の層と組み合わせ（`docs/TV_BROADCAST.md` が中継の道具） |
| [LLM_CONTENT.md](LLM_CONTENT.md) | LLM で作るコンテンツ（実況・台本・台詞）の軸: 誘導しない・繰り返しは入力から直す・生の情報を数字と言葉で・時間を資源に・映像と揃える・コストと再現性・確かめ方 |
| [TV_COMMENTARY_PDCA.md](TV_COMMENTARY_PDCA.md) | 実況・解説の台本の PDCA の記録 |
