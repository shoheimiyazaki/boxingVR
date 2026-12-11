# Codex への指示書: スタジオ S2 — 体の数値・呼吸と循環・CT の断面

先に共通の決まり [CODEX_BRIEF_STUDIO_2026-12-11.md](CODEX_BRIEF_STUDIO_2026-12-11.md) と計画 §3.4 を読む。呼吸と循環は `games/MiniRing/Fighter.Stamina.cs` の先頭の説明と docs/BOXING.md の「部位の酸素の蓄え」「届く速さの鎖」「見える合図」を読む。体格と力は docs/CHARACTERS.md、ボクセルの体は docs/VOXEL_DAMAGE.md（必要な節だけ）。枝 `claude/studio-s2`（`claude/studio-s1` から）。

## 目的

作っているファイターの体を、数字と中身（断面）で見られるようにする。強さが体から出ていること（§1.7）がユーザーに分かること。

## やること（優先順）

1. **体の数値を集める関数**（`games/MiniRing` に、読むだけ。例 `Diagnostics/BodySheet.cs`）: 身長・体重・腕と脚の長さ・部位ごとの質量・筋肉の断面の比（= 力の比）・関節の力の上限・材質ごとのボクセルの数（皮膚・筋肉・骨・臓器・目・髪・服）。**どれも今の体のコードが使っている値をそのまま読む**（計算をまねて書き直さない。書き直すとずれる）。体質（`conditions`）を掛けた後の値。
2. **呼吸と循環**（同じ関数に）: `HeartFunction`・`LungFunction`・`HeartCapacity`・`LungCapacity`・`BloodOxygen`・部位ごとの `OxygenOf`・届いた速さ・`LimitOf`・`HeartRate`（見た目だけの換算と注記）・`Pallor`・`Cyanosis`・`Winded`。
3. **MCP の道具 `measure(id, kind="body"|"circulation"|"materials")`**: 上の値を JSON で返す（窓が無くても）。単位を項目名か別の欄で必ず付ける。
4. **窓の板（右側）**: 体の数値の表と、**酸素の鎖の図**（肺 → 血 → 心臓 → 血管 → 5 つの部位の筋肉。箱と矢印。各箱に今の値と上限、詰まっている所（`LimitOf`）を赤）。場面 `stand` では安静の値、S3・S4 の場面では動きに合わせて毎フレーム更新。
5. **体質を選ぶ**: 板で体質（`games/MiniRing/Characters/conditions/*.json` の一覧）を選ぶと、窓の中の体だけに掛けて表示する（ファイルは変えない。保存はエージェントの `fighter_edit` で）。上限の変化がすぐ見える。
6. **CT の断面（場面 `ct`）**: 体のボクセルを材質で色分けして描き、断面の面（横断・矢状・冠状を切り替え）をマウスのドラッグで動かして中を見る。面より手前を消すか半透明に。傷んだ・失ったボクセルも見える（S3・S4 の後の体を見ると、折れた骨・削れた肉が見える）。色と凡例は材質の表から。描画は窓の中だけで、試合の計算を変えない。
7. **テスト**: `BodySheet` の値が体の実際の値と一致する（質量の合計 = 物理の体の質量の合計、筋肉の断面の比 = 力の計算が使う比、など）。体質を掛けると心臓の上限が体質のファイルの倍率どおりに変わる。CT の断面の色分けで、断面のボクセルの材質の数が体のボクセルの数と一致する（CPU で数える）。

## 完了の条件

- 板と鎖の図の静止画、CT の断面を動かす動画（横断を頭から足へ）をコマに並べて自分で見て、骨・臓器・筋肉の層が見えたことを報告に書く。
- `measure` の答えの例を `docs/FIGHTER_KIT.md` に。
- 速い段のテストが通る。版は上げない。

## 触ってよい所

`games/MiniRing.Studio/**`・`games/MiniRing.FighterKit/**`・`games/MiniRing/Diagnostics/`（新しい読むだけの関数）・テスト・文書。体のコードに読む口（public の読むだけのプロパティ）を足すのは可、計算は変えない。

## 報告

`docs/plans/CODEX_REPORT_STUDIO_S2.md`。
