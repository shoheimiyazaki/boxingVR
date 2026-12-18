# Studio S7a 作業報告（実機確認待ち）

## 実装

- `PunchPath.Sample` は `PunchSpec.Evaluate` を使い、体フレームの目標を等間隔で返す。試合の式や版は変更していない。
- 溜め・打ち抜きの位置と `Lateral` / `Low` / `Overshoot` の変換を純粋関数に分け、範囲へ収める。窓の `move` 場面は経路とハンドルを描き、右ドラッグ中は仮表示、離すと検証して保存する。時間は画面下のスライダーで変更する。
- `show(..., scene="move", move="jab")`、`studio_play_scene` の `type: move`、`studio_edit_move` を追加した。保存時は既存の技ファイルを検証し、無ければファイターの技表から初期化する。見張りは通常のファイル変更として再読込する。
- プレビューは目標を `FighterCommand` に渡し、体を物理で動かす。ドラッグ中の仮値は線にだけ使う。

## 検証

- ビルド成功。経路サンプルと実行の一致、左右のハンドル変換の往復、保存の検証と拒否、窓の場面生成と経路出力をテストした。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~Studio&TestCategory!=slow'`: 38 合格。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~MoveFileTests|FullyQualifiedName~PunchHandlesTests|FullyQualifiedName~SamplesMatchExecutionForEveryPunch'`: 10 合格。
- `dotnet test tests/MiniRing.Tests --no-build --filter 'FullyQualifiedName~FighterKit&TestCategory!=slow'`: 36 合格、1 スキップ。最後の前手選択の変更後、窓生成テストを再実行して合格。
- `Move` を含む全テスト名の広いフィルターは長時間実行中に中断し、上記の対象に絞り直した。

## 未完了・残し

- **実際の窓でのドラッグ・目視と画像の保存は未実施**。窓の起動は確認したが、computer-use が `vgv-studio` へのアクセスを承認しなかった。画像はまだ無い。操作性、経路の位置、保存後の体の見え方と見張りの実際の再読込回数は、アクセスが可能になってから確認・必要に応じて修正する。したがって S7a の完成条件を満たしたとはまだ言えない。
- flow の鍵の編集は次段。IK は下見のみ: 腕の目標は既存の `Fighter` / `ArmIk.ClampReach` を通り、今回の実装は姿勢を直接書かない。ハンドル位置と実際に腕が届く位置の見え方は実機で確認が必要。
- リポジトリに利用可能な `code-reviewer` ロールは見つからなかったため、自分で差分とテストを確認した。
