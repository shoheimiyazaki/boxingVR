# Studio S7a2 作業報告

## 実装

- 打ち抜きのハンドルと Overshoot の往復変換に手の向き、Sweep と Extend を反映した。ハンドルの到達点は `PunchSpec.Evaluate` と一致する。試合の式は変更していない。
- 編集プレビューは `StandGuard` を基に拳の目標だけを重ね、StepIn は移動指令に使わない。体の初期位置からの漂いには、通常のステージと同じ距離・速度の帰還指令を出す。位置や速度を直接書き換えない。相手の武器を外し、武器ボットが待機指令を上書きしないようにした。
- パイプの `move_drag` を追加した。例: `{"token":"…","cmd":"move_drag","handle":"through","to":[0,0.1,1]}`。`windup` / `through` の `to` は体フレームの座標（m）、`duration` は `[0.5]` のような範囲内の割合。範囲外の値は既存の編集範囲に収める。主スレッドに要求を渡し、窓と同じ Begin / Drag / End / 保存を通して、途中を 10 歩でなぞる。保存は終了時に一度。

## 検証

- テストプロジェクトのビルド成功、警告・エラーなし。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Studio&TestCategory!=slow'`: 40 合格。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~MoveFileTests|FullyQualifiedName~PunchHandlesTests|FullyQualifiedName~SamplesMatchExecutionForEveryPunch'`: 11 合格。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~FighterKit&TestCategory!=slow'`: 36 合格、1 スキップ。
- 左右の手、Sweep を含むハンドルの往復と実行経路の一致を確認。独立した物理世界で 4 秒のプレビューの水平移動が 0.5 m 未満であること、両者に待機操作が設定されることを確認。
- duration のドラッグで `moves/jab.move.json` を作成し、範囲に収まること、ファイル見張りが一度だけ通知し、再読込後にループしないことを確認。キュー経由の through ドラッグと保存値の上限も確認した。
- リポジトリの `code-reviewer` ロールと ECC `tdd-workflow` はこの環境で見つからなかったため、差分と対象テストを自分で確認した。

## 残し

- 実窓のマウス操作・見た目の目視は未実施。物理上の揺れは残り、上の 4 秒・0.5 m のテストは長時間や全体格での完全な静止を保証しない。
