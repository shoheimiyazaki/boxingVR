# 引き継ぎ: 刀の握り・手首（体の側）で刃筋を通す（2026-12-19）

## 目的
刀の試合の斬り込みの 73 % が刃の面から 20° 以上ずれて当たる（BLADE_CUT_STUDY §9、§9.7）。型の経路の側は別セッション katana-path。この作業は体の側（握り・手首）で、ずれ 20° 以上の割合を下げる。

## 結果（採用済み）
`GripWristMaxTorque` 20 → 30 N·m（体の版 149）。20° 以上 73 % → 59 %、傾き中央値 36° → 28°。

## 測ったこと（`bladecut --mode audit`、4 組 × 8 種 × 60 秒、tower32。環境変数で既定を差し替えて同じビルドを比べた）
| 変えた物 | 20° 以上 | 中央値 | 採否 |
|---|---:|---:|---|
| 基準（v147）250/343 | 73 % | 36° | |
| 回外の止め 110 / 130 / 両側 120 | 72 / 69 / 73 % | 38 / 33 / 38° | 効かない |
| 柄の斜め 35° → 25 / 15° | 72 / 69 % | 38° | 効かない |
| 肩の回旋の内 45° → 70° | 74 % | 41° | 効かない |
| 置く向きの範囲 0.8 → 0.5 | 73 % | 38° | 効かない |
| 手首の固さ 25 → 40 Hz | 78 % | 43° | 悪化 |
| **トルク 20 → 30** | **59 %** | **28°** | **採用** |
| トルク 40 / 50 | 57 / 60 % | 24 / 27° | 同じ効き（人の値の外） |
| トルク・固さ 30/30・40/40・60/60 | 57 / 52 / 58 % | 27 / 23 / 25° | 固さを足しても 40/40 の 52 % 止まり（60/60 は断ち 9 件だが他と有意差なし） |

`wristcard` では回外が −80° の止めに張り付くが、止めを広げても audit は動かない。足りないのは刃の向きを回す角加速度のトルク。生データ: `docs/arena/bladeaudit_v147_base.csv`・`bladeaudit_v148.csv`。表の詳細は BLADE_CUT_STUDY §9.8、経緯は BOT_PDCA「刀の握りと手首」。

## 環境変数の足場（wip）について
測定用に一時的に `FighterTuning.EnvDeg` と環境変数（`FA_PRON`・`FA_SUP`・`SWI`・`GWT`・`GWH`・`WRS`・`OBL`）を入れたが、**採用時に全部外した**（枝には残っていない）。再現するときは、該当の既定値（`ForearmPronationRadians`/`SupinationRadians`・`GripSwivelInwardRadians`・`GripWristMaxTorque`・`GripWristServoHz`・`WieldRangeShare`・`Weapon.HandleObliqueOf`）を `float.TryParse(Environment.GetEnvironmentVariable(..))` で読むよう一時的に書き換えてコミットし、`bash tools/remote-arena.sh <out.csv> --env GWT=40 -- bladecut --mode audit ...` で回す（remote は**コミット済み**の物を使う。1 ホスト 1 本ずつ、1 本 6〜8 分）。終わったら必ず外す。

## 枝とコミット
枝 `claude/katana-grip-body-4ce172`、コミット 2cdd06ba（master にはマージ・プッシュなし）。版は体 148（master の 147 の上）。

## テスト
- 速い段 tower32 1259 通過。全テストは 3 件が落ち（トルク 20 に戻すと通る）、1 種 1 試合に依る期待を直した: `ForecastAuditTests`（種 102〜105 のどれかで捨てる）・`GroundFormIngestTests`（konrad 型/寸法 1.03 → 1.0 倍。21.5 対 21.0）・`SwordTests`（6 種を合わせて 2 技以上）。直した後の全体の再実行は**していない**（関係クラスのみ 16 通過）。
- 新テスト: `WristRangeTests.AHigherGripWristTorqueCap_TurnsTheKatanaFasterAfterAFastBladeCommand`。

## 次にやること
1. 統合前に `bash tools/remote-test.sh` で全テストを再実行（3 件の直しの確認）。
2. 他の武器（ロングソード・片手剣と盾・バット・杖・こん棒も同じ握り込んだ手首）の動画を撮って見る（未実施。全テストの `ShieldTests` などは通過）。
3. 残り 59 % は型の経路の側（katana-path）。効きは新基準 `bladeaudit_v148.csv` で測り直す。
4. DEBT (8) の直す方向: 前腕の回内外を骨の関節へ、手首の偏りと握りを別の筋の上限へ。
5. README のテスト件数（+1）・§7 は統合役。

## 再開の順と道具
- 基準の撮り直し: `bash tools/remote-arena.sh out.csv -- bladecut --mode audit --pairs jin-konrad,jin-edgar,konrad-jin,jin-albert --seeds 8 --seconds 60 --parallel 12`、分類は `py -3 tools/bladeaudit_classify.py`（csv のパスを書き換える）か、20° 以上の割合は `tilt_deg` 列で数える。
- 1 振り: `... wristcard --char jin --form flow-men,flow-kesa,flow-kote,flow-do --out media_tmp/wrist/x.tsv`（`tilt fast`・`twistR` 列）。1 本の値は 20〜50° 動くので採否に使わない。
- 動画: `... video --red champion --blue champion --red-char jin --blue-char konrad --seconds 25 --width 960 --height 540 --out x.mp4` → `py -3 tools/sheet.py x.mp4 x.sheet.png --count 12`。

## 動画
`E:/repos/ClaudeProjects/vgv-media/katana-grip-body/jin_konrad.mp4`・`jin_konrad.sheet.png`（jin 対 konrad、体 148、25 秒。刀の持ち方・振りに異常なし）。
