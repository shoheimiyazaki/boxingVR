# 段 S1c 解体現場の引き継ぎ（2026-12-19、枝 `claude/practical-allen-bc45b3`）

計画は `docs/plans/STAGES_PLAN.md` §8（S1c の行）・§10.2 の 2、記録は同じ文書の §11、近道は `docs/DEBT.md`「解体現場」、速さは `docs/PERFORMANCE.md` §15。

## 1. できていること

| 部品 | 所 | 中身 |
|---|---|---|
| 会場のファイル | `games/MiniRing/Venues/demolition.json` | 解体中の 2 階の版（コンクリート、12 × 4.4 m）・3.5 m 下の 1 階と瓦礫の山・手前の足場の板・柱・クレーン（見た目）・周りの景色。`Walls`（れんが 3 × 2.4 m・コンクリート 2 × 1.8 m）と `Swings`（吊り点 6.2 m・長さ 5 m・半径 0.35 m の鉄の球 ≈ 1400 kg・振れ幅 40°） |
| 会場の欄 | `Venues/VenueSite.cs`（`VenueWall`・`VenueSwing`）、`Venue.cs` | 既存の欄（Props・Scenery・Presses・Crowd）の後ろ。検査（長さ・半径・振れ幅・向き・材質・セルの数・会場の合計） |
| 材料 | `Materials/MaterialTable.cs`・`Voxels/BoxerAnatomy.cs` | コンクリート・れんが・目地のモルタル（強さは引張の値。目地 < れんが < コンクリート）。表の後ろに足しただけで材料の版は変えていない |
| 形 | `Weapons/SiteShapes.cs` | 鉄の球、壁の板（れんがは長手積みの目地入り） |
| 物理 | `BoxingGame.Site.cs`（2026-12-23 から `Gimmicks/Kinds/SlabGimmick.cs`・`SwingGimmick.cs`） | 壁は `Weapon` の備え付け（`WeaponKind.Wall`）で、足元を動かない点へ溶接。鉄球（`WeaponKind.WreckingBall`）は動かない吊り点へ球継手。クレーンは振りのエネルギーを振れ幅のエネルギーへ寄せる力と横揺れ止め（フックのずれ・仕事率の上限）。当たりの後に球を吊り具の球面へ戻す（`HoldSwingCables`） |
| 壊れ方 | 既存の武器の道 | 壁は他の物と同じボクセルの接触（応力と材質の強さ）で削れ、つながりの切れた塊は武器の破片と同じく離れて床に転がる（足元につながった側が残る: `FootingOf`） |
| ボットの読み | `Venues/HazardField.cs`・`Bots/TerrainRead.cs` | 鉄球の 1.2 s 先までの通り道を振り子で先読みし、足場の危なさと 1 − (1 − 足場)(1 − 迫る物) に合わせて同じ足運びの曲げへ。判断の版 127 |
| 記録 | `Replay/ReplayFile.cs` | 形式 22（会場の JSON に壁・鉄球が入りうる） |
| テスト | `StageDemolitionTerrainTests`（速い 11）・`StageDemolitionTests`（遅い 3）・`DemolitionProbeTests`（Probe） | 会場の検査と往復・目地 < れんが < コンクリート・形・先読みの順序・足運びの曲げ／振り子の周期・クレーンが保つエネルギー・速さの跳ね無し・重い球と弱い壁ほど崩れる・塊が床に残る・記録の再生 |

## 2. 残したこと（次に手を付ける順の案）

1. **床が崩れて下の階へ落ちる**（S1c の完了の条件の「床」）: 今の床の版は静的な部品で壊れない。鉄球は腰の高さ（球の底が床の 0.85 m 上）を振れるので床には当たらない。床の一部を `VenueWall` と同じ備え付け（水平の板・足元の留めは梁の上）にし、落ちた体・重い塊・鉄球を下げた振りで抜ける形にする。足元の留めが切れない近道（DEBT (1)）を先に直す必要がある。
2. **崩れた塊どうしの接触の重さ**（docs/PERFORMANCE.md §15）: 壁が崩れるほど、止まった塊どうし・壁との接触を毎歩解く。レストランの店の物と同じ課題（止まっている物どうしの接触を眠らせる。S4 の引き継ぎ (1)）で、両方に効く 1 つの仕組みで直す。
3. **体が足場の縁から流れて落ちる**: 60 秒の動画で赤が手前の縁からサイドステップで 2 階から落ちた（鉄球とは関係しない）。S1 から残っている「足が浮いたままのステップ」（STAGES_PLAN §11 S1）と同じ。
4. **鉄球の当たりの数え方**: 握る人のいない物の当たりなので得点にならず、体への作用は接触の力積・削れ・首のねじれだけ（DEBT (5)）。
5. **崩れた塊を拾う・投げる**: 今は掴みの候補から外している（拾える物の重さの上限・形からの近い武器の型を通す）。
6. **ボットの先読み**: 重力だけの振り子で、壁で止まることやクレーンの運転を読まない。見え方（目・距離）を通さず球の真の値を読む（DEBT「感覚を通らない真の値」と同じ）。

## 3. 確かめ方

- 振りと崩れ方: `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~DemolitionProbeTests" --logger "console;verbosity=detailed"`（時刻ごとの球の位置・速さ・エネルギー・壁のセル・塊の数、試合の切断・骨折と球からの距離）
- 速さ: `... perf --scene fist --venue demolition --seconds 60 --seeds 2`（tower32 なら `bash tools/remote-perf.sh <out.md> --scenes "fist|--seconds 60 --seeds 2 --venue demolition"`）
- 動画: `... video --venue demolition --red champion --blue swarmer --seconds 60 --out media_tmp/stage/demolition_60s.mp4`
