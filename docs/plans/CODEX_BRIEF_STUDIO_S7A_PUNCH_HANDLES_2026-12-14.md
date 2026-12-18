# Studio S7a: 拳の経路をハンドルで調整する（窓）

前提: P1a〜P1c（`docs/MOVES.md`、拳の技ファイル → 技表への反映は P1b で済み）、窓（`games/MiniRing.Studio`: StudioGame・FeedbackPins・FighterWatcher・StudioLink）。枝 `claude/studio-s7a`（P1c の上）。計画 `docs/plans/FIGHTER_STUDIO_PLAN.md` S7 の第 1 段。**拳だけ**（flow の鍵の編集は次の段）。

## 完了の条件（見て分かること）
窓でジャブを選ぶと、狙う点へ打ち出す拳の**目標の経路**（溜め → 打ち抜き → 戻り）が体の横に線で出て、溜めの位置・打ち抜く先に掴めるハンドルがある。ハンドルをドラッグすると技ファイル（`moves/jab.move.json`）の `Lateral` / `Low` / `Overshoot` が変わって書かれ、FighterWatcher の再読み込みで体が新しい経路を追い直す。Duration はスライダーでよい。

## 内容
1. **経路の取り出し**: `PunchSpec`・`TechniqueExecution`（`spec.Command` / `PunchPath`）から、技の時間 0..Duration の目標の手の位置を等間隔にサンプルして返す関数を `games/MiniRing` に足す（実行部と**同じ式を呼ぶ**。経路を別に書き写さない §1.5）。体の枠 → 表示の空間への変換は `DisplaySpace.Standard.Voxels`（手描きの描画で必要）。
2. **窓の scene `move`**: 技名（`show(id, scene="move", move="jab")`・MCP `studio_play_scene` と同じ受け口）。経路を線で、溜め・打ち抜きの点をハンドルで描く。マウスのレイとの距離でハンドルを拾う（`FeedbackPins.Pick` の拾い方に倣う）。ドラッグ中は仮の値で線だけ動かし、離したとき 1 回だけファイルへ書く（`MoveFile` の検証を通す。範囲外は `PunchRanges` へ収めて表示）。
3. **書き戻し**: パッケージの `moves/<名前>.move.json`。無ければ既定値から作る。書いたら窓の `ActivityLog` に 1 行（`FighterWatcher` が自分の書き込みでも 1 回だけ再読み込みする。無限ループにしない）。
4. **MCP**: `studio_edit_move(id, move, values)`（エージェントが同じ値を設定。検証は `fighter_move_validate` と同じ）。

## 守ること
- 軸: 入力は目標、体は追う。ハンドルは**目標の経路の値**を変えるだけで、体の姿勢は書かない。値は物理で意味のある範囲（`PunchRanges`）。種類での分岐を書かない。
- 試合の計算・ボット・版には触らない（窓と書き出しだけ。版は上げない）。ゲームの試合の再生に影響が無いこと。
- 範囲外・不正値・ファイル書き込み失敗は画面に分かる文で出す（黙って捨てない）。
- ドラッグの値の換算（ハンドル位置 ↔ Lateral/Low/Overshoot）はテストできる純粋関数にして、往復（値 → 位置 → 値）の一致をテストにする。経路サンプルが実行部の `Command` の目標位置と一致することもテストに。

## 確かめ方
- 関連テスト（Studio / Move / FighterKit）を分けて `--no-build`。
- 実際の窓を起動して、ハンドルを動かし、経路と体の変化を**自分で見る**（`C:/Users/smiya/AppData/Local/Temp/s6v/shot.ps1` などで撮る。SendKeys は使わない）。撮った画像を `docs/plans/` ではなく報告書に書いたパスで残す。
- 報告 `docs/plans/CODEX_REPORT_STUDIO_S7A.md`: やったこと・見たこと・残し（flow の鍵・IK の下見）。段ごとにコミット。途中で報告だけ書いて止まらない。
