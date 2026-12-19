# 引き継ぎ: 段 S1c 解体現場・浮いて回る物の直し・コンセプトアートの決まり（2026-12-19）

枝 `claude/practical-allen-bc45b3`（基は master の 1f4cb251 系の stages-plan）。master へは入れていない（統合役の仕事）。

## 1. 目的

1. 段 S1c 解体現場（クレーンの鉄球・材料で崩れるれんが / コンクリートの壁・鉄球の通り道を読むボット）。詳しい引き継ぎは `docs/plans/STAGES_S1C_HANDOFF.md`。
2. ユーザーの報告「床にある物理オブジェクトが浮いてくるくる回る。折れた剣とかレストランの皿など」の直し。
3. ユーザーの指定「各ステージは Codex の画像生成でコンセプトアートを作り、それに近づける PDCA」。

## 2. やったこと（コミット）

| コミット | 中身 |
|---|---|
| ba864b86 | feat: 段 S1c 解体現場（判断の版 127・記録の形式 22） |
| b37090ab | fix: S1c のレビューの直し |
| f73bd3a5 | docs/test: S1c の記録・PERFORMANCE §15・`STAGES_S1C_HANDOFF.md` |
| 694b3c6d | docs: STAGES_PLAN §1 にコンセプトアートの決まり、`docs/concept/demolition.png`（Codex が描いた）と指示文 `demolition.md` |
| 6cad0864 | fix: 浮いて回る・机から滑り落ちる物（体の版 148） |

### 2.1 浮いて回る物の原因と直し（体の版 148）

- 原因 1: ボクセルの物どうしの重なりを、軽い方を**平行に持ち上げて**押し離していた。片方の縁で沈んだ皿・横倒しのコップは、重心が沈んだ深さだけ上がり、毎歩 m g h が入って揺れが育ち、約 0.3 s で回り出して浮いた。押し出す深さも見本の単位（皿で 3.5 mm）で多すぎた。
- 原因 2: ボクセルの物どうしの接触に**摩擦が無かった**。回りを止めても、コップが毎秒数 mm ずつ歩き 20〜40 s で机から落ちた。
- 直し（`src/Aigis.Physics/Voxels/VoxelContact.cs`・`Kernels/RunKernel.cs`、CPU と核の同じ式）:
  - `MoveApart`: 当たった点を動かす移動と回転を質量と慣性の割合で分ける（`PhysicsWorld.MoveBody`）。
  - `PushOutRefine = 4`: 押し出す深さを見本の中で 4 回の二分で詰める（皿で 0.2 mm 以内）。
  - `FrictionImpulse`: 最初の触れた所で面が保った接触にクーロン摩擦（2 つの面の材質の摩擦の低い方 × 押す力まで）。
  - 3 つとも `LoosePair`（物理（Bepu）がその対を触らず、どちらも関節でつながっていない: `PhysicsWorld.MakesContacts`・`IsJointed`）だけ。体の部位・グローブ・握った武器を含む対は前のまま（試合は変わらない）。近道は `docs/DEBT.md`「ボクセルの接触の摩擦」。
- 採らなかった案と測った数字（全部の対に効かせた版）:
  - 摩擦を体の対にも → 倒れた相手を 12 s で 1 m 引きずれたのが 0.33 m（`GroundGrabTests` が落ちる）。グローブだけ / 体だけに分けても 0.87 / 0.71 m。
  - 回転の押し離しを体の部位にも → 肘の打撃が 0（`ElbowContactTests`）。
  - 見本の中で詰めるのを体の対にも → `BotTraceTests` の読みの回数 4800 → 2804（試合が変わる）。
  - 全部の対の版の全テストは 10〜14 件落ちた。`LoosePair` に絞った版は tower32 で **2385 件すべて通った**。

### 2.2 測った数字（Probe: `tests/MiniRing.Tests/FloatingPropProbeTests.cs`）

| 場面 | 直す前 | 直した後 |
|---|---|---|
| 机に横倒しのコップ（4 s） | 0.3 s で回り 7 rad/s、端が浮く | 傾き < 0.002、回り < 1.3 rad/s |
| レストランの机のコップ 5 個（40 s、客なし / 試合なし） | 1 s から 6〜12 rad/s で回り浮く。回りを止めた版でも 20〜40 s で全部が床へ | 40 s 机の上（ずれ 1 cm 以下）。試合ありでも机の上 |
| 刀どうしの試合 4 種 × 60 s、誰も握らない物がその場で速く回るコマ | 69 コマ・最大 62.8 rad/s | 63 コマ・最大 40.4 rad/s |

- 回帰テスト `RestingPropTests`（slow）: 横倒しのコップが揺れを育てない・立てたコップが滑らない。直す前のコードで落ち、直した後で通ることを確かめた。

## 3. 残したこと・次にやること

1. **折れた刀の欠片の揺れ**: 残る 63 コマは、リングの床（Bepu の接触）に落ちた直後に 0.5 s ほど長さの軸まわりに揺れて止まる物。今回の直しの外。倒れた体の上に載った欠片（関節の対）も前のまま。ユーザーが見たのがどれかは未確認（時刻・種があれば `Probe_BrokenSwords` の出力で特定できる）。
2. **関節の対にも同じ直しを効かせる**（DEBT の直す方向）: 押し離しの垂直の力積を重なりの深さでなく支える力から出す、押し離しを関節を通した有効質量で分ける。その後に試合を測り直す。
3. **コンセプトアートへ寄せる PDCA**（まだ 1 回も回していない）: 解体現場の絵 `docs/concept/demolition.png` と今の動画の違い = 夕焼けの空と照明、遠くのビル街・クレーン、崩れた上の階の版と鉄筋、残った事務所の机・椅子、版の下の足場の通路、下の階のショベルカー、作業灯、埃。会場のファイル（`Scenery`・色）と `ArenaLook` の照明で直し、撮り直して並べる。各回は STAGES_PLAN §11 に書く。他の会場（ビル・プレス工場・レストラン）の絵はまだ作っていない（Codex: `codex exec --skip-git-repo-check --sandbox workspace-write -i <参考> - < prompt.txt`、stdin に指示文を渡す）。
4. S1c の残り（床が崩れて下の階へ・塊どうしの接触の重さ・足場の縁から落ちる体・鉄球の当たりの数え方・塊を拾う・先読み）は `STAGES_S1C_HANDOFF.md` §2。
5. 統合役へ: 体の版 148 は master と番号がぶつかりうる（`docs/VERSIONS.md` の先頭の行）。README のテスト件数・CLAUDE.md §7・§8 の項目（「ボクセルの接触の摩擦」）はこの枝では書いていない。

## 4. 再開の順とコマンド

```
# 直しの確かめ（速い）
dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~RestingPropTests"
# 机・床の物の様子（Probe。PROBE_CROWD=0 で客なし、PROBE_TRACK=1 でコップの位置を 1 秒ごと）
dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~FloatingPropProbeTests" --logger "console;verbosity=detailed"
# 全テスト
bash tools/remote-test.sh all
# 会場の動画
dotnet run --project games/MiniRing.Arena -c Release -- video --venue demolition --red champion --blue swarmer --seconds 60 --out media_tmp/stage/x.mp4
py -3 tools/sheet.py media_tmp/stage/x.mp4 --count 12
```

## 5. 確認用の動画（`E:/repos/ClaudeProjects/vgv-media/stages-s1c-props/`）

- `demolition_60s.mp4`・`.sheet.png`: 解体現場の 60 秒（体の版 147 で撮った。鉄球が 4〜6 s でれんがの壁を崩す）。148 の直しは関節でつながっていない物だけなので、この試合の見え方はほぼ同じ（崩れた塊どうしの接触は変わる）。
- `restaurant_body148.mp4`・`.sheet.png`: 直した後のレストランの 30 秒。カメラが机をあまり映さないので、皿・コップが止まっていることの証拠は上の Probe の数字。
- `demolition_concept.png`: コンセプトアート。
