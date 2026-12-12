# Lite（超軽量ボクセル破壊）と 16 人対戦・オンライン: 止まっている所の引き継ぎ（2026-12-12）

ユーザーの指示（2026-12-12）: 止まっていた 16 人対戦 / オンラインの作業を、再開できるように途中までの情報を master に引き取る。コードは枝に棚上げし、文書と記録をここへ集めた。

## 1. 何の作業か

- 目的: 16 人で遊べる重さのボクセル破壊モデル（Lite）。ホスト 1 台が試合を回して正とし、クライアントは入力を送って体の写しと損傷の事件を受け取る（FPS 型）。決めた経緯と設計の全部は [SONNET_BRIEF_LITE_VOXEL_2026-12-01.md](SONNET_BRIEF_LITE_VOXEL_2026-12-01.md)。
- **オンラインの通信そのもの（送り方・補間・予測・ホストの決め方）は未着手**。指示書で範囲外とした。バックログ `BACKLOG_2026-11-19.md` の「オンラインの実装」がそれ。Lite はその同期へ「後からはめられる形」（固定小数点・純粋な関数・`LiteImpact` / `LiteDamageEvent` を書き出せる）で作ってある。
- 軸との関係: 同じ現象を 2 つのモデルで書く §1.5 の例外（性能の段）。材料の値は Full と同じ表を読み、違うのは解き方だけ。DEBT へ書く段（L9）は未了。

## 2. 棚の場所（コードの全部）

- 枝 **`shelf/lite-voxel-codex`**（元 `claude/lite-voxel-codex`、24 コミット・62 ファイル・+5124/−242 行、最後 2026-12-05 `0afc7dd6`）。基点は 431 コミット前の master（物理 112 / 判断 79 前後）。今の master は体の版 128・判断 90。
- 指示書だけの枝 `claude/lite-voxel`（`47c8eaaf`）の中身は、この文書の隣に取り込んだ。枝は残してある。

## 3. 段の進み具合

| 段 | 内容 | 状態 |
|---|---|---|
| L0 | 16 人の場面（`perf --scene royale16`）と Full の基準 | 済（記録 §13.1） |
| L1 | 固定小数点 Q16.16（`src/Aigis.Foundation/Fixed/`） | 済（`FixTests`） |
| L2 | 形の表 `LiteProfile` | 済（§13.2） |
| L3 | 掃引と当たりの事件 `LiteImpact`（52 バイトの書き出し・読み戻し） | 済（§13.3） |
| L4 | 切る・止まる（DDA・押す力と耐える力） | 済（`BLADE_CUT_STUDY` §9 → 記録 BLADECUT） |
| L5 | 潰れ・骨折・内臓・武器の欠け・曲げ・武器どうし | 済（同 §10） |
| L6 | 試合へつなぐ・`--voxel-model full\|lite`・記録 v16・再生で一致 | 済（同 §11。Lite v2 = 刀の早期破断の補正） |
| L7 | PC 間で Lite が同じか（`litereplay`）・同期に送る量の測定 | **未着手**（`litereplay` 無し。`docs/REPLAY.md` に PC 間の節も無い） |
| L8 | 16 人の速さと見た目 | **目標に届いていない**（下 §4） |
| L9 | 文書（`VOXEL_DAMAGE` の Lite の節・DEBT・VERSIONS） | **未了**（枝の DEBT に Lite の項は 0 件） |
| その後 | 4・6・8 人の比べ（§13.5）、16 人を 1 フレーム 16 ms へ近づける最適化（§13.6、コミット `0c339cb0`〜`b3654206`） | 済（最適化の途中で止まった） |

## 4. 測った結果（tower32、物理 112、記録 [LITE_VOXEL_PERF_RECORDS.md](LITE_VOXEL_PERF_RECORDS.md)）

- 16 人（`royale16`）20 秒: Full の物理の平均は約 40.8 ms（Ryzen 5 4500）。Lite v2 は 26.5 ms（tower32）から、最適化のあと **平均 14.1 ms・p99 17.7 ms・最大 24 ms**。16 ms を超えたフレームは 4.9 %（20 秒）・5.6 %（60 秒）。
- L8 の目標（物理全体の平均 ≤ 10 ms・最大 ≤ 14 ms、接触の平均 ≤ 1 ms）には届いていない。接触は平均 1.7 ms まで下がり、残りは **Bepu 約 5.5 ms ＋ 体の制御（ボット込み）約 6.3 ms**（= Lite の外の課題。L0 の床がすでに平均 10.8 ms）。
- 4・6・8 人は Lite が Full より軽い（§13.5）。刃の境目は Lite が Full より低めに断てる（刀の前腕で 10 → 9 m/s ほど、`BLADE_CUT_STUDY` §9 の表）。
- 試合の確認: Full の既定は着手前と 1 ビットも同じ（種 1・4 秒のチェックサム `e87b37035c39279e`）。Lite の刀戦・拳戦・6 人戦を 60 秒回して再生が一致。

## 5. 再開するときの手順

1. **枝を今の master へ載せる**。`git merge-tree` で試すと衝突は `README.md`・`docs/PERFORMANCE.md`・`PerfCommand.cs`・`Usage.txt`・`BoxingGame.cs`・`ReplayFile.cs`・`ReplayMatchSettings.cs` ほか（62 ファイル中の一部）。記録の版 v16 は master の記録の版と番号がぶつかるので、マージで次の番号にする。
2. 衝突の中心は、master で体の版 112 → 128 に変わったこと（physics-layers: `ArticulatedStrike`・撃力の配り方・手の組織の質量・脛の骨 ほか）と、接触の道（拳・蹴り・肘が有効質量の道へ）。Lite の接触（`BoxingGame.LiteContacts.cs`・`LiteResolution.cs`）は Full の接触の前に差し込む作りなので、**master の新しい接触の道に Lite の入口を付け直す**必要がある。単純なマージでは済まない。
3. 載せ直したら、まず「Full の既定が変わらない」（オプション無し ≡ `--voxel-model full` のチェックサム）と `ReplayTests` を確かめ、`perf --scene royale16` を Full / Lite で測り直す（今の体では数字が変わる）。
4. その後に L7（`litereplay`・送る量）と L9（文書）。L8 の残りは「Bepu と制御の 12 ms」なので、Lite の外（物理の最適化 `docs/PERFORMANCE.md`）の課題。
5. オンライン本体は別の計画にする（指示書の「範囲外」）。ホストが試合を回し、クライアントは `FighterCommand` を送り、体の写し + 損傷の事件を受け取る。写しは `SnapshotMatchGame`（`docs/ARCHITECTURE.md`）の流れに乗せる。L7 の「送る量」の表がその材料になる。

## 6. 注意

- Lite の中は `float`・`Vector<T>`・`MathF` を使わない決まり（指示書「同期の方式と決定性」）。
- 枝の `docs/PERFORMANCE.md` §13（143 行）と `docs/BLADE_CUT_STUDY.md` §9〜11 は、そのままこの隣の 2 つの記録ファイルへ写した。枝を載せ直すときは、枝の側の PERFORMANCE / BLADE_CUT_STUDY に入っているので重複させない（載せ直し後にこの 2 つを消してよい）。
