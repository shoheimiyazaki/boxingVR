# Codex への指示書: ファイター・スタジオ（共通の決まりと段の一覧）

2026-12-11。計画は [FIGHTER_STUDIO_PLAN.md](FIGHTER_STUDIO_PLAN.md)（先に全部読む）。モデルは `gpt-6.1-terra`・推論 medium。1 回の実行 = 1 つの段の指示書。

## 段の指示書（この順に 1 本ずつ。前の段がマージされてから次）

| 段 | 指示書 | 中身 |
|---|---|---|
| S0 | [CODEX_BRIEF_STUDIO_S0_MCP_2026-12-11.md](CODEX_BRIEF_STUDIO_S0_MCP_2026-12-11.md) | `vgv-fighter mcp`（stdio の MCP の口）・頭なしの静止画 |
| S1 | [CODEX_BRIEF_STUDIO_S1_WINDOW_2026-12-11.md](CODEX_BRIEF_STUDIO_S1_WINDOW_2026-12-11.md) | スタジオの窓・体の即時表示・活動の流れ・窓とのつなぎ |
| S2 | [CODEX_BRIEF_STUDIO_S2_BODY_2026-12-11.md](CODEX_BRIEF_STUDIO_S2_BODY_2026-12-11.md) | 体の数値・呼吸と循環の鎖・CT の断面 |
| S3 | [CODEX_BRIEF_STUDIO_S3_MOTION_2026-12-11.md](CODEX_BRIEF_STUDIO_S3_MOTION_2026-12-11.md) | 技をサンドバッグ / ダミーへ・J のポップアップ・力の色・目標と実際・コマ送り |
| S4 | [CODEX_BRIEF_STUDIO_S4_SPAR_2026-12-11.md](CODEX_BRIEF_STUDIO_S4_SPAR_2026-12-11.md) | スパーリング（名簿・ダミー・ユーザーの操作） |
| S5 | [CODEX_BRIEF_STUDIO_S5_CHECKS_2026-12-11.md](CODEX_BRIEF_STUDIO_S5_CHECKS_2026-12-11.md) | 単体の確かめ・ドリルの一覧 |
| S6 | [CODEX_BRIEF_STUDIO_S6_DIALOGUE_2026-12-11.md](CODEX_BRIEF_STUDIO_S6_DIALOGUE_2026-12-11.md) | 窓で聞く・指摘・版の履歴と並べ比べ |
| S7 | （まだ書かない） | 経路のキーをマウスで動かす調整。技のファイル化（P1）の後に Claude が書く |

## 出発点と枝

- 土台の枝は `claude/fighter-kit`（キャラ作りの道具 `games/MiniRing.FighterKit`・`vgv-fighter`・パッケージ・練習の `train`・リプレイ）。まだ master に入っていない。
- 各段は別の worktree・別の枝で: `git worktree add .claude/worktrees/studio-sN -b claude/studio-sN <前の段の枝。S0 は claude/fighter-kit>`。
- 計画と指示書はこの枝（`claude/lab-weapon-motions`）にある: 最初に `git checkout claude/lab-weapon-motions -- docs/plans/FIGHTER_STUDIO_PLAN.md docs/plans/CODEX_BRIEF_STUDIO_*` で持ってきてコミットに含める。

## 全段の決まり（守れないときは止めて報告に書く）

1. **CLAUDE.md を全部読む**。§1 の軸は破らない。特に:
   - **§1.5 一つの現象には一つのモデル**: スタジオで動く体・当たり・ダメージ・練習は、試合と同じコード（`BoxingGame`・`Fighter`・`BagMeter`・`ApplyHit`）を通す。スタジオ専用の物理・見た目だけの動きを作らない。見せる値は読むだけの計測から出す（`hitlog`・`BalanceLedger` と同じ流儀）。
   - **§1.2 アニメーションを強制しない**: 体の姿勢を書き込まない。体を動かすのは `FighterCommand` だけ。
   - **§1.6 決定的**: スタジオでの試し（技・スパーリング）は種と入力を記録し、同じ物を `vgv-fighter` の頭なしで再現できること。描画・UI の時計は試合の計算に入れない。
   - **§1.7・§1.8**: 体の数値は体から計算した値だけを見せる。手で書いた能力値を作らない。
2. **版を上げない**: 体の物理・材料・ボットの判断を変えない（`Fighter.BodyVersion`・`MaterialTable.Version`・`BoxerBot.LogicVersion` はそのまま）。変えたくなったら止めて報告。
3. **依存**: `games/MiniRing.FighterKit` と新しい `games/MiniRing.Studio` は `games/MiniRing`（と描画・入力のエンジン `src/Aigis.*`）だけを参照する。**`games/MiniRing.Arena` を参照しない**（開発専用。配布に入らない）。Arena にしか無い物が要るときは、ゲームの側（`games/MiniRing/...`）へ移し、Arena はそれを呼ぶ形にする（重複させない）。
4. **配布で動く**: `dotnet publish -c Release -r win-x64 --self-contained true` の出力だけで（リポジトリ・.NET SDK 無しで）動くこと。書くのはユーザーのフォルダ（`UserFighters` が決める `%LOCALAPPDATA%\MiniRing\fighters` / `VGV_FIGHTER_ROOT`）と、引数で渡された出力先だけ。インストールのフォルダへ書かない（`vgv-fighter` の今の決まりと同じ関数を使う）。
5. **安全**: スタジオと MCP の口のつなぎは、この PC の中だけ（名前付きパイプ、または `127.0.0.1` のみに bind）。起動ごとの合言葉（ランダムなトークン）を要る。外からの接続を受けない。
6. **言葉**: 画面・メッセージ・文書は日本語（エラーは今の `vgv-fighter` と同じく日本語＋英語）。
7. **テスト**: 新しい振る舞いには数値のテスト。重いクラス（3 秒以上）は `[TestCategory("slow")]`、GPU が要るものは `[TestCategory("visual")]`。テストを緩めない（緩めたら報告に理由）。金型（固定のチェックサムの写し）を持たない。速い段 `dotnet test tests/MiniRing.Tests --filter "TestCategory!=slow&TestCategory!=visual&TestCategory!=Probe"` を通す。この PC は RAM が少ない: dotnet を同時に 2 つ動かさない。
8. **目で見る**: 窓の段（S1 以降）は、窓の動画か静止画を撮り、`py -3 tools/sheet.py <動画> --count 12` でコマを並べて自分で見て、見えた物を報告に書く。`python` は Windows ストアの偽物なので `py -3` を使う。
9. **文書**: `docs/FIGHTER_KIT.md` に段の節を足す。配布の `games/MiniRing.FighterKit/release/AGENTS.md` に、エージェントが使う道具を足す。計画 `FIGHTER_STUDIO_PLAN.md` の末尾に「記録」の節を作り、段ごとに何をしたか・測った値・残したことを書く。
10. **コミット**: 1 つの塊ごとに。形 `feat: ...`（英語）。Co-Authored-By などの付記は付けない。プッシュしない。master に触らない。
11. **報告**: `docs/plans/CODEX_REPORT_STUDIO_SN.md` に: 枝とコミット・やったこと・完了の条件ごとの結果（数字・画像のパス）・配布の形での確かめの記録・テストの結果・残したこと・判断に迷った所。
