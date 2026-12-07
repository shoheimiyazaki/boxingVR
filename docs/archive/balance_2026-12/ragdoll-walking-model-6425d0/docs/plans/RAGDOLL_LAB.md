# ラグドールのバランス・歩行の実験室（RagdollBalanceVGV）

2026-12-05 から、簡略の二足（walker）での立つ・押し・捕捉の一歩・歩く・走る・跳ぶ・ボクシングの足運びの研究は、別のリポジトリ
`E:/repos/ClaudeProjects/RagdollBalanceVGV` で行う（ユーザーの指定。触るコードと文書を小さくするため）。

- ラボには本体のこの枝（c0cc44bb）から、`src/Aigis.Foundation`・`src/Aigis.Physics`・`games/MiniRing/Locomotion/`（ファイターを使う部品を除く）・
  `walker` のコマンド・`Walker*` のテスト・`walkcard.py`・計画書 2 つを、**同じパス・同じ中身**で写した。walker の 6 場面はビット単位で本体と同じ。
- ラボの変更は `bash tools/upstream.sh push <本体のワークツリー>` で本体のワークツリーへ戻し、本体の決まり（版・文書・全テスト）で仕上げる。
- 本体の `FighterTuning.LocomotionStand` の体の値はラボの `games/MiniRing/Seam/FighterTuning.cs` に写してある。本体で体の値を変えたら、ラボの写しも直す。
- ファイターの部品層（`StandController`・`FootActuator` など）はラボに無い。ラボの結論は、ラボの `docs/STATE.md` の式と測りから本体で移す。
