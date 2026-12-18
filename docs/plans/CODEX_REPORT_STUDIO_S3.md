# S3 作業報告（未完了）

枝 `claude/studio-s3`。設計者の決定に従い、脚の関節力だけで体重を支えることは条件にしない。静止時の帳簿の検証には床・壁・物・相手・外力・減衰・GhostForce を含めた。物理と版は変更していない。

## 実装済み

- stand 場面で F キー（または起動引数 `--force`）により、`BalanceLedger` の上体に伝わる脚の関節力と全身の GhostForce の鉛直成分を、それぞれ青と紫の数字で表示する。体重と帳簿の残差も表示する。取得は物理スレッド上で行い、切り替えを切ると記録を外す。
- これは脚の一つずつの色や全身の力の可視化ではなく、S3 の一部分にすぎない。`GhostForce` は帳簿の近道の合計であり、上体にだけ足された力とは異なる。
- stand の表示元の破棄時に、計測器と世界を破棄する。

## 場面の契約（S5 向け）

`vgv-studio --fighter <id> [--scene stand|bag|dummy] [--root <path>] [--no-link] [--force]`、または MCP の `show(id, scene="stand"|"bag"|"dummy", camera="front"|"side"|"top")` で場面を指定できる。既定は stand。seed 1、いずれも現在は構えのみの入力。bag は練習の HeavyBag と BagSession の配置、dummy は通常の対戦相手とドリルの配置を使う。いずれも `StepStage` で進み、打撃はまだ実行・記録しない。`play`、`--demo play`、場面の記録・シークは未実装であり、打撃再現の契約はまだない。

## 確認と残り

- `dotnet build games/MiniRing.Studio -p:NuGetAudit=false -v:q` 成功。NuGet の監査通信はネットワーク制限で失敗したため無効にした。テストの依存はローカル NuGet キャッシュから復元。
- `ForcePanelSeparatesJointAndGhostAndCanBeDisabled` と `TheBooksClose_WhileStandingAndWhenPushed` は成功。速い段全体の結果、最終の目視・配布形の検証は未確認。
- bag / dummy、MCP play、ヒットの J 表示、全身の関節・接触の色、目標と軌跡、コマ送り・スロー・巻き戻し、打撃の表、指定の 4 動画とコマの目視、窓と頭なしの一致テストは未実装・未検証。S3 の完了条件は満たしていない。
- 指定の ECC `tdd-workflow` とリポジトリ `code-reviewer` はこの環境の利用可能なスキル・ロールに見当たらなかった。独立レビューは未実施。

- コミット 90c43b7e。窓を --no-link --force で起動し gdigrab を試したが、録画には前面の別ウィンドウが写り、スタジオ表示は目視できなかった。`py -3` も Python 未検出でコマ表を生成できなかった。速い段は実行中。

- コミット 84c7015f で場面選択を追加。スタジオのビルドと `ScenesBuildAndSwitchWithoutChangingTheFighter` は成功。窓での見え方は未確認。`BagMeter` の `BagPunch` にあるのは J・衝突前の速度・力積で、有効質量は含まれない。`play` で返す質量の取得には接触時の既存の値を調べる必要がある。

## 追加調査（2026-12-12）

- 袋との接触は `HeavyBag` の説明どおり Bepu の接触で、打撃判定は通らない。`BagMeter` と `PhysicsWorld.ContactForcesOn` の記録には拳に乗った質量がない。一方、ダミーへの `RecentHits` には `ImpactMass` がある。`Fighter.ArticulatedMass` 等は存在するが、袋の既存計測値として記録されたものではない。
- 袋の質量を新たに評価して返すことは「既存の計測器の値をそのまま読む」という今回の指定と区別が必要なため、`play` は実装していない。当時は `--demo` と録画は未実施だった。

## CT デモの追加確認（2026-12-12）

- `--demo ct` は T と同じ CT 表示を開き、3 秒ごとに面と位置を変える。Windows ではデモ窓を (40, 10)、1330×780 に置いて最前面化を試みる。キー送信は使わない。面・位置の順序は窓なしの `StudioDemoTests` で検証した。
- 指定範囲で gdigrab 録画し、`tools/sheet.py` の 9 コマを目視した。断面は面・位置に応じて変化するが、体の大きさに対して黒い CT 枠内の像が非常に小さく、ほぼ空の断面も多い。色分けされた組織は見えるものの、骨・臓器を形として識別できるとは言えない。S2 の見え方には改善が必要。
- `--demo play:<technique>` と `--demo pin` は未実装。MCP `play` も未実装。設計者は袋の乗った質量に接触時の既存 `Fighter.ArticulatedMass` 等を使用することを許可した。新しい式は不要。

## Claude が引き継いだ分（2026-12-12）

Codex は S3 で 5 回、途中（`--demo ct` まで）で止まった。残りの核の `play` は Claude が実装した。

- **MCP `play(id, technique, seconds=8, seed=1)`**（窓なしで動く）: 袋打ち（`BagSession.Run`）で 1 つの技だけを `seconds` 秒打たせ、1 発ごとに `{time, hand, technique, impulseNs, energyJ, approachSpeedMs}` と、`thrown`・`landed`・`meanImpulseNs`・`meanEnergyJ` を返す。値は `BagMeter` の 1 発の記録（`BagPunch`）そのまま（新しい式なし。テスト `ValuesEqualTheBagMeterOfTheSameSession` が直接実行の値と一致を確かめる）。同じ seed なら同じ値。技は `jab|cross|lead-hook|rear-hook|lead-uppercut|rear-uppercut|one-two`。武器を握るファイターと範囲外の `seconds`・知らない技は断る。
- 実測（マーカス、6 秒）: ジャブ 力積 8〜41 N·s・近づく速さ 6〜10 m/s、クロス 平均 13.6 N·s・3.3 J、リードフック 平均 8.5 N·s・1.7 J。`landed` が `thrown` より多いことがある（1 発が袋に 2 度触れるため）。
- **乗った質量は返していない**: `BagMeter` に有効質量の記録は無い。袋の `energy = J²/(2M)` から袋の質量は分かるが、拳に乗った質量ではない。設計者は `Fighter.ArticulatedMass` を接触時に読む案を許したが、`play` は測定器の値だけにして、質量は未実装のまま残した（読む時点が接触の瞬間でないと嘘になるため。`play` を窓の場面で流す段で足す）。
- 窓の bag / dummy 場面で `play` を流す（窓の中で拳が袋を打つ）・J のポップアップ・力の色・軌跡・コマ送りは未実装。`--demo play` / `--demo pin` も未実装。
- S2 の CT 断面の見え方の改善（横断面をその断面の外形に拡大）は `claude/studio-s6` に入れた（S3 には未取り込み）。
