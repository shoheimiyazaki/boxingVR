# 引き継ぎ: 見込みの守りを Luau の脳が決める（2026-12-19）

## 目的
ユーザーの指定:「見込みを使うかどうかはファイターの luau の脳に任せる」。見込みの守り（あてずっぽう、`SwordDefense.Guess`、docs/WEAPON_DEFENSE.md §20.6）を、教育の固定の値でなく、キャラの脳（`mind/brain.luau`）が場面ごとに決められるようにする。

## 枝とコミット
- 枝 `claude/brain-guess`（ワークツリー `.claude/worktrees/maai-entry`）。土台は origin/master 3799f774（この日にプッシュ済み）。
- e9e0e3e4 feat（口・DLL・テスト）、104f2581 / その次 test（候補の追加）、最後 docs（結果）。master へは未マージ。

## やったこと
- C の層 `native/luaubrain/luaubrain.cpp`: 行動に添える `guess(action, on)`（Prelude）、`brain_decide` が `*guess` を返す（1 / 0 / −1 = 添えていない）。DLL `native/luaubrain/prebuilt/win-x64/luaubrain.dll` を組み直した。
  - 組み方: zig 0.17.1 = `C:/Users/smiya/AppData/Local/Temp/zigdl/zig-x86_64-windows-0.17.1/zig.exe`、Luau 0.705 のソース = `C:/Users/smiya/AppData/Local/Temp/luau-src`。zig の lib から `*test.zig` が消えていて組めなかったので、空の test.zig を 87 個置いた（テスト専用で、組む物には入らない）。`bash native/luaubrain/build.sh <luau-src> <zig.exe> x86_64-windows-gnu native/luaubrain/prebuilt/win-x64/luaubrain.dll`。.lib・.pdb は入れない。
  - 変更前のソースから組み直した DLL はハッシュが違ったが、脳のテスト 29 件は入れ替えても同じに通った。
- C#: `LuauBrain.Guess`（bool?）、`IGuessControl`（`ReadGuess`・`GuessThisFrame`、剣士のボットが持つ）、`BrainControl` の sense に `guessTime`・`escapeTime`（26 欄。判断のときだけ求める。拳・届く範囲の外は 99）。決めた値は次の判断まで続く。
- `WeaponDefense.ReadGuess` → `GuessReading(Earliest, Escape, Guard)`。`Guess` はその `Guard`（前と同じ値）。脳が true なら `Earliest` を守る。
- 判断の版は上げない（読むだけで、脳を使わないファイターの試合は同じ）。
- テスト: `LuauBrainTests.Guess_AddsTheGuessChoiceToAnAction`、`GuessGuardTests.ReadGuess_*`・`TheBrainDecidesTheGuess_OverTheEducation`（5 件、通る）。全テスト（tower32、結果の docs のコミットで）2340 合格・失敗 0（スキップ 32）。
- 文書: FIGHTER_KIT §3.1、LUAU_BRAIN_PLAN 段 7、WEAPON_DEFENSE §20.6 の末尾、BOT_PDCA の末尾。

## 測った数字（educonfirm、jin の「予備動作 + 早く決める」= B、相手 konrad・edgar・sean・daichi、40 秒）
| 脳（`docs/arena/cand/guess/jin-fcearlybrain-*`） | 重みつきの点の差 | 受けた点（B 113） |
|---|---|---|
| plain `guessTime < escapeTime` | +1.0 | 104 |
| r13（余裕の比 1.3） | +5.8 | 100 |
| r07 | +5.2 | 104 |
| r20 | +6.2 | 99 |
| inj（比 = 1 + 1.5 × 傷み） | +1.6 | 103 |
| retreat（危ない間は下がる） | +0.2 | 108 |
| hold・hold05・holdr13（危ない間は打ち始めない） | plain・r13 と同じ | 同じ |
| r20 を種 309〜316 で比べ直し | +6.1 | 117 → 119 |

全部「差なし」。記録は `docs/arena/maai_entry_2026-12-18/ec_jin_brain-*.md`。hold が効かないのは、見込みが働く間は守り（`Guard`）がフレームを先に取り、`hold()` の分かれ道まで来ないため。

## 採否
- 脳の口（`guess`・2 欄）は採用。名簿のキャラ・教科書には脳を付けない（差が出ないため）。

## 未実装・次にやること
1. 受けた打ちの約 6 割は自分の技の最中（見込みの守りが働かない所）。動かすには、脳が技を途中でやめる口（`abort()` のような行動。今は無い）か、技の最中にも守りへ移る判断が要る。脳の口として足すのが自然（場合分けは脳の中で、ボットの式は同じ）。
2. r20 は重みつきの点が 2 回とも +6 の向き。種を 24 に増やせば区別できるかもしれない（`educonfirm --seeds 301..324`）。
3. 殿堂（`hall train --brain`）で `params.ratio` を鍛える。

## 再開の順
1. `git -C .claude/worktrees/maai-entry log --oneline -4` で枝を見る。
2. 全テストは通っている（2340 合格・失敗 0）。統合役が master へ入れる。
3. 上の「次にやること」の 1 から。

## コマンド例
- 比べ: `bash tools/remote-arena.sh docs/arena/maai_entry_2026-12-18/ec_jin_<名>.md -- educonfirm --a docs/arena/cand/guess/jin-fcearlybrain-r20/fighter.json --b docs/arena/cand/guess/jin-fcearly/fighter.json --opponents konrad,edgar,sean,daichi --seeds 301,302,303,304,305,306,307,308 --seconds 40`（tower32、同時に 1 本だけ）。
- 動画: `dotnet run --project games/MiniRing.Arena -c Release -- forecastaudit --who docs/arena/cand/guess/jin-fcearlybrain-r20/fighter.json --opponents konrad --seeds 301 --seconds 20 --video <出力.mp4>`。
- 待ち行列の道具（使い捨て）: `media_tmp/brainq/runner.sh`（git の外）。

## 確認用の動画（E:/repos/ClaudeProjects/vgv-media/brain-guess/）
- `jin_brain_r20_vs_konrad_small.mp4`（と原寸の `.mp4`・`.sheet.png`）: 脳 r20 の jin 対 konrad、種 301。2.5〜5.8 秒の打ち合いは斬られず、7.7 秒に自分の振りかぶりの最中に頭を打たれて倒れる（上の 1 の所）。
- `guess_off_vs_on_side_by_side.mp4`: 左 = 見込みなし、右 = 教育で見込み + 早く決める（前の段の比べ、種 301）。
