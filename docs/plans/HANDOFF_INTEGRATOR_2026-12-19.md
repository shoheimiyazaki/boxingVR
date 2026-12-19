# 統合役の引き継ぎ（2026-12-19）

この文書は、統合役（VGB POC）の 2026-12-18〜19 の作業を、新しいセッションへ引き継ぐためのもの。ユーザーが確認する物は [CONFIRM_2026-12-19.md](CONFIRM_2026-12-19.md)。

## 1. master の今（先頭 `d0624271` 以降。最新は `git log` で確かめる）

- 版: 体 146・LogicVersion 126・リプレイ形式 20。
- 直近の全テスト（tower32、`bash tools/remote-test.sh`）: `a3fa5b25` で 2369 件中 2337 件を実行して全件合格・失敗 0（実行されない 32 件はいつもの数）。それ以降のマージは文書・道具だけ（名簿レポート、刀の調査、刃筋の不採用の記録）。
- 取り込んだ物（2026-12-18〜19）: maai-entry + stages-plan（LogicVersion 125）・出血表現（床の血の膜・空中の血の筋・足跡・切れた部位の膜）・プレス工場 S2（リプレイ形式 20）・slow タグ 11 クラス・枝の棚卸し（約 30 本を整理）・回避の足の調査（WEAPON_DEFENSE §20.4b）・maai-tune（LogicVersion 126、見込みの守り・早く決める守り、既定は切）・刀の切れ味の調査（BLADE_CUT_STUDY §9〜9.8）・踏みつけの足の質量の下限（体 146、`KickStrutShare`）・名簿の総当たりレポート（体 145 / logic 125）。

## 2. 動いていた作業（引き継ぎ時点）

| 作業 | 枝 | 状態 | 引き継ぎ文書 |
|---|---|---|---|
| 刀の握りと手首の可動域（体 147） | `claude/katana-grip-body-4ce172` | 測定の足場（環境変数）まで。採否は未決。 | `docs/plans/HANDOFF_katana_grip_body_2026-12-19.md`（枝の中） |
| 試し斬り（竹の並べ斬り） | `claude/tameshigiri-879da2` | 実装・測定の途中 | `docs/plans/HANDOFF_tameshigiri_2026-12-19.md`（枝の中） |

どちらも master へは入れていない。枝を取り込むときは、体の版の番号（grip-body = 147、tameshigiri = 148 の予定）を統合役が振り直す（docs/VERSIONS.md の先頭に両方の枝の名前を書く）。

## 3. 次にやれること（優先順の案）

1. 刀の切れ味（docs/BLADE_CUT_STUDY.md §9 の推薦順）:
   - 刃筋は、目標の補正（katana-edge-align）・型の経路の回り（katana-path）では下がらず不採用。体の側（握り・手首の止め・柄の斜め）を直すのが grip-body。結果が出たら型の経路の掃引（`docs/arena/katana_roll_scan_2026-12-19.tsv`）をやり直す。
   - 次の順: 腕の質量を接触に入れて `drive` を外す（体の版）→ 刃先の幅を刃の形から出す（最も効く。面積 1/4 で首 260 → 80 J）→ 胴の背骨を断つ仕組み → 相似の倍率 0.4 を外す → 引き切り。
2. 踏みつけ: 体重を乗せて沈む形は未達（体の分は 0.06 ほど）。軸足を折って体を落とす脚の力学が要る（`docs/DEBT.md`「踏みつけ・蹴りの体重」）。立っている相手への蹴りも下限の影響を受けるので、リーグで確かめる。
3. 守りを早める: maai-tune の続き。決め直しの `turned` 条件（60° 以上の向きの変化）が予備動作の脅威で 177 回中 133 回なので、予測とのずれで決め直す形にする候補（(6')）。窓だけの延長（`ForecastReach`）は差なし。生の記録は `docs/arena/forecast_reach_2026-12-19/`（枝 `claude/gallant-kirch-5b73fb`、マージしない。記録だけ使うなら取り出す）。
4. 会場: S1c 解体現場は別セッション（s1c）が進行中。S2 プレス工場はボットがプレスを読まない（DEBT「プレス工場」）。
5. 名簿レポートの続き: 蹴りの選手（akira）が最下位な理由・武器の自傷の記録（jin 459 回・daichi 1,087 回）。
6. 統合役の事務: `CLAUDE.md` §7 と README のテスト件数、`docs/VERSIONS.md` の番号。tower32 の速い段の「5 秒超でタグ無し」一覧は、負荷の低いときに測り直してから slow タグを判断する。

## 4. 決めごと・注意（このセッションで決まったこと）

- ユーザーの委任: 統合役の判断で、文書・道具だけの枝は確認後にマージしてよい。ゲームの版が上がる枝も、全テスト（tower32）が通ったらマージしてよいとされていた（プッシュは頼まれたときだけ）。
- サブセッションは Sonnet 5.5・effort medium。
- 動画・撮影物はワークツリーの外 `E:/repos/ClaudeProjects/vgv-media/<題>/`（CLAUDE.md §5 に記載済み、メモリにも保存）。
- この PC は RAM が少なく、ローカルの `dotnet test`/ビルドが MSB4166 で落ちる。全テストは `bash tools/remote-test.sh`（tower32、約 20〜35 分）。raytrek は頼まれたときだけ（測定の掃引には使った）。
- 一括の枝・worktree の削除は自動判定で拒否された経緯がある（ユーザーが決める）。2026-12-19 に、アーカイブしたセッションの worktree 8 本を削除した。`roster-report-0a8745` の worktree は削除が Permission denied で残っている（掴んでいるプロセスが終わったら `git worktree remove --force`）。
- 残してある枝: `shelf/*`・`claude/layers-boxing-1e2e27`・`claude/lite-voxel`・`claude/lab-motions`・`worktree-hit-sound-refs`（Woosh 入力待ち）・`worktree-ladder`・`claude/gallant-kirch-5b73fb`（未マージの試験。捨ててよい）。所有者の判断待ちの worktree: `elastic-engelbart-2c11c1`・`wfb-0`（`Fighter.JointDrive.cs` が未コミット）・`tv-newphysics-6e9eb2`・`hit-sound-refs`。
- 別のユーザー起動のセッション（s1c・ボット自己対戦ランキング・刀の防御メカニクス・VFC・ライトセーバー・非VR 用リングマップ・TV 番組制作など）は、この統合役の管理外。触らない。

## 5. 道具の覚え書き

- 全テスト: `bash tools/remote-test.sh`（ログの 5 行目に件数）。Arena を遠隔で: `bash tools/remote-arena.sh <出力> --host tower32 -- <arena の引数>`。
- 刀の測定: `... bladecut --mode audit|plan|tiltcheck`、`wristcard`（`tilt fast`・`tilt contact`・`cmd tilt`・`cmd roll`）。分類は `tools/bladeaudit_classify.py`。
- `archive_session` は自動判定のために、フックが付けた入力（`session` 欄の文字列）をそのまま 2 度目に再送する必要がある。
