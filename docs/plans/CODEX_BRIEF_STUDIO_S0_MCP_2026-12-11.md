# Codex への指示書: スタジオ S0 — `vgv-fighter mcp`（MCP の口）

先に [CODEX_BRIEF_STUDIO_2026-12-11.md](CODEX_BRIEF_STUDIO_2026-12-11.md)（全段の決まり）と [FIGHTER_STUDIO_PLAN.md](FIGHTER_STUDIO_PLAN.md) §2・§4 と `docs/FIGHTER_KIT.md` を読む。枝 `claude/studio-s0`（`claude/fighter-kit` から）。

## 目的

AI エージェント（Claude Code・Claude Desktop・その他の MCP のクライアント）が、チャットからファイターを作る・確かめる・試合させる・練習させることを、配布の形のまま MCP で使えるようにする。窓（S1）はまだ無い。窓が無くても全部が動くことがこの段の中心。

## やること（優先順）

1. **MCP のサーバー**: `vgv-fighter mcp` で stdio の MCP サーバーとして動く。C# の公式 SDK（NuGet `ModelContextProtocol`。版は今の安定版か最新のプレビュー。選んだ版と理由を報告に）を `games/MiniRing.FighterKit` に入れる。
   - 標準出力は MCP のやり取り専用。進み具合・ログは標準エラーへ（今の `train` の進みの行も、MCP の中では標準エラーか MCP の進捗の通知へ）。
   - 既存のコマンドの中身は、MCP 用に書き直さず、今のコマンドの関数を呼んで同じ JSON の封筒（`vgv-fighter-kit/1`）を返す。CLI と MCP で答えが同じであることをテストで確かめる。
2. **道具（tools）**（名前は下のとおり。引数は今の CLI の引数を JSON Schema にした物。説明は日本語＋英語の短文）:
   - `fighter_list`・`fighter_new`・`fighter_check`・`fighter_bout`・`fighter_train`・`fighter_pack`・`fighter_import`・`fighter_replay`・`fighter_debug`（bottrace / hitlog）・`fighter_fit_profile`・`fighter_schema`・`kit_version`。
   - `fighter_read(id)`: パッケージの `fighter.json` と、解決した教科書＋教育のスタイル（読むだけ）を返す。
   - `fighter_edit(id, edits[])`: `edits` は `{ path: "body.build.height", value: ... }` の並び（JSON Pointer か点の区切り。どちらかに決めて文書に）。適用 → スキーマ → 厳しい読み込みを通ったときだけ書く（`train` と同じ「別の所に作って確かめてから置き換え」）。失敗したら書かず、どの項目が何で駄目かを返す。組み込みのキャラは拒む。
   - `fighter_render(id, view, size)`: 体の静止画（正面 / 横 / 斜め）を PNG で返す（MCP の画像の内容）。GPU の画面外の描画（`src/Aigis.Render` の `HeadlessRenderer`）を使う。GPU が無ければ、今のキャラメイクの CPU の肖像（`CharacterPortraits`）へ落とす。どちらも無理なら、その理由を返す（落ちない）。
   - 長い道具（`fighter_bout`・`fighter_train`・`fighter_check`）は進捗の通知を出し、取り消し（キャンセル）を受けたら止まる（書きかけを残さない）。
3. **配布**: `release/AGENTS.md` に MCP の登録の例を足す（Claude Code の `claude mcp add vgv-fighter -- <path>\vgv-fighter.exe mcp`、Claude Desktop の `claude_desktop_config.json` の例、その他のクライアントの一般の形）。`docs/FIGHTER_KIT.md` に MCP の節（道具の一覧・引数・答えの例・エラー）。
4. **テスト**（速い段に入る物と slow を分ける）:
   - MCP のクライアント（SDK のクライアントか、stdio に JSON-RPC を書く小さな試験用のクライアント）でサーバーを立て、`initialize` → `tools/list` の名前の一覧 → `fighter_new` → `fighter_read` → `fighter_edit`（良い値・範囲外の値・組み込みのキャラ）→ `fighter_check --quick` → `fighter_pack` の答えを確かめる。
   - CLI と MCP の封筒が同じ（時刻の入らない項目で比べる）。
   - `fighter_edit` で範囲外の値を入れるとファイルが変わらない（バイトで比べる）。
   - 標準出力に MCP 以外の文字が出ない（混ざるとクライアントが壊れる）。
5. **配布の形で確かめる**: `dotnet publish games/MiniRing.FighterKit/MiniRing.FighterKit.csproj -c Release -r win-x64 --self-contained true -o <リポジトリの外の一時フォルダ>` → PATH から dotnet を外し、空のユーザーフォルダ（`VGV_FIGHTER_ROOT`）で、試験用のクライアントから: new → edit（身長を 1 段上げる）→ render → check → bout → pack。記録を報告に。

## 触ってよい所

`games/MiniRing.FighterKit/**`・`tests/MiniRing.Tests/FighterKit*`（新しいテストのファイル）・`docs/FIGHTER_KIT.md`・`games/MiniRing.FighterKit/release/AGENTS.md`・`docs/plans/FIGHTER_STUDIO_PLAN.md`（記録の節だけ）・`.claude/skills/make-fighter/SKILL.md`（MCP の使い方を 1 節）。描画のために `games/MiniRing` へ小さな関数を足すのは可（試合の計算を変えない物だけ）。

## 完了の条件

- 速い段のテストが全部通る。新しい MCP のテストが通る。
- 配布の形で上の一連が通り、render の PNG を自分で開いて、体が写っていることを確かめた（画像のパスを報告に）。
- 既存の CLI の振る舞いは変わらない（既存の `FighterKit*` のテストがそのまま通る）。
- 版は上げていない。

## 報告

`docs/plans/CODEX_REPORT_STUDIO_S0.md`（形は共通の決まり 11）。
