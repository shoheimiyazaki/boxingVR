# 引き継ぎ: 武器戦の守り・ラボの技の取り込み（2026-12-14）

この日までに master へ入ったもの（LogicVersion 91〜100・BodyVersion 129）と、**次のセッションが続ける未着手の作業**。続けるときはこの文書から読む。

## 入ったもの（要約）

| 版 | 中身 | 詳細 |
|---|---|---|
| 91 | 届かない遠さの振りを隙と見ない・`HitAndAway.PatienceSpread` | `docs/EXCITEMENT.md` §7 |
| 92・94・96 | 守りの `ThreatSpeed` 1.5・構え `Stance`（採用）。`Margin` 0.7 は採らず | `docs/WEAPON_DEFENSE.md` §13〜15 |
| 97 | 倒れた相手への攻めを増やす（袈裟・薙ぎ・十字） | `docs/BOT_PDCA.md` W7 |
| 98 | 刀・ロングソードの片手持ち（W5）・`BoxingGame.Regrip`・W3 の連続量（既定 0） | `docs/plans/W3_DEFENSE_COUNTER_DESIGN.md` |
| 99・100 | 倒れた相手への大振りと、ラボの鍵の表をそのまま指令へ流す取り込み | `docs/plans/LAB_INGEST_PLAN.md` |
| 体 129 | 削れ切ったつま先の NaN・肩の筋が外れた腕の落ちを直した | `docs/VERSIONS.md` |

ラボと本番の動きの質の差の根本原因: 本番では倒れた相手への攻めの経路が `GroundMove` の少数の寸法（Rise・Pull・Duration）へ潰れ、ラボの自由な時間経路（振りかぶりの高さ・胴のひねり・腰の沈み）が失われていた。体のバネの追従は主因ではない（材料の倍率 0.4 も触っていない）。対策は「鍵の表を寸法に潰さず `FlowForms.Build` → `MotionImitation.ToCommand` → `GroundMove.Form` で流す」こと。

## 測ったが効果が見えなかったこと

- VFC の `groundtime` 前後（後の記録は 19 試合しか出ず、対にできた 18 試合）: 倒れてから終わるまで +0.7 秒（-1.5〜2.9）、死で終わる割合 +0.11（-0.05〜0.27）、チャンスを決めた割合 61→54%。いずれも差なし。標本が小さい。

## 未着手（次のセッションへ）

1. **後の記録が 19 試合分しか出ない理由を調べる**（前は 30 試合）。打ち始めが 1 回あたり 12.2 → 5.5 に減っているのが、攻めが本当に減ったのか記録の欠けかを分ける。落ちた試合・時間切れ・例外のログから。
2. **標本を増やして VFC の前後を取り直す**（種を増やし、前・後を別ビルドで。tower32 / raytrek で）。使っていない種で比べる（§1.8）。
3. **薙ぎ（Sweep）・突き下ろし（Thrust）を型にする**: ラボの鍵の表で流すと自傷が増える（突き下ろし 115 → 9831 セル、edgar の十字 3625 セル）。振りかぶりを小さくして直さず、立ち位置・足・刃の通り道で解く（`GroundSwingMeter`・`GroundFormIngestTests`・groundlab `--side yes` で測る）。
4. **ボクサーのパンチ・コンボ・カウンターの取り込み**: ラボは部位ごとの軌跡、本番の `FighterCommand` には腰の回しの入力が無い。軌跡 → 指令へ変える実行部の設計から（`docs/plans/LAB_INGEST_PLAN.md`）。体の追従は、原因と分かったときだけ調べる。
5. **`Ground.Variety` の重みの判断**: W7 の技を増やしても VFC の決着は速くならなかった（死 16→13、p=0.69）。重みを下げるか、ユーザーに聞く。
6. **ラボの残りの動き**: 動きながらの受け流し（parry-while-advancing）・返しの経路の拡張。
7. **ロングソードの折れた刃先の見た目**（枝は作っていない）: 物理は正しい（刃が割れて先が落ちる）。見た目を変えるなら別の依頼（拾い直し・エフェクト）。
8. **柄頭のおもり**は足さない（ロングソードは鉄の玉を既に持つ。足すと二重、§1.5）。キャラのファイルの片手の欄 `body.oneHanded` は入った（形式 v2）。
9. テスト: 既知の失敗 1 件 `FighterKitTrainTests.AttackRange_UpThenDown_ReloadsTheSameStyle`（枝の前から落ちる）。

## 道具

`groundlab`（`--char`・`--side yes`）・`groundtime`（`--compare`）・`weaponexcitement`・`guardlab`・`tools/wex4.sh`・`tools/gl4.sh`・`tools/remote-arena.sh`・`tools/remote-test.sh`。重い測定・全テストは tower32 / raytrek で回す（開発機では回さない）。
