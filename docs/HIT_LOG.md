# 試合の出来事の年表（hitlog）

「t 秒のこの一撃は何をして、なぜ切れた / 切れなかった / 倒れた」に、調べもののコードを書かずに答える道具。`BoxingGame` の歩ごとのリスト
（`RecentHits`・`WeaponHits`・`SelfWeaponHits`・`RecentCuts`・`BrokenBones`・`RecentSevers`・`RecentEliminations`、歩の頭で消える）と、
選手の状態（`Concussion`・`Tone`・`Stamina`・`Condition.TotalDamage`・`IsKnockedDown`・`IsDead`）を、**1 歩ごとに読んで年表にする**だけ
（`games/MiniRing/Diagnostics/HitLog.cs`）。物理・版は変えない（読むだけ。`HitLogTests` が、付けても最後の位置が同じことを確かめる）。

## 1. 使い方

```
dotnet run --project games/MiniRing.Arena -c Release -- hitlog [--scene bout|fist|katana|replay] [--replay x.mrrep]
  [--red champion] [--blue swarmer] [--who red|blue|both] [--seed 1] [--seconds 20] [--from] [--to]
  [--kinds hits,cuts,bones,ko] --out media_tmp/hitlog/<名前>
```

- `bout`（既定）は `balance --scene bout` / `motionaudit --scene bout` と同じ試合（同じ引数なら同じ試合）。`fist`・`katana` は `perf` と同じ場面。`replay` は記録の再生。
- `--who` は、打つ側か被害者がその選手の行だけ。`--kinds`: `hits`（拳・蹴り・肘・武器の打撃）、`cuts`（ボクセルの接触）、`bones`（骨折・断絶）、`ko`（倒れ・立ち・死・脱落）。
- 出力: `<名前>.hits.csv`（1 行 1 出来事）と `<名前>.hits.txt`（要約）。

## 2. 記録するもの（列）

| 列 | 中身 | 出どころ |
|---|---|---|
| time, kind | 歩の終わりの時刻 [s]、`Hit` / `WeaponHit` / `SelfWeaponHit` / `Cut` / `Bone` / `Sever` / `Down` / `GetUp` / `Death` / `Eliminated` | |
| attacker, victim | red = Player・blue = Cpu（ほかは名前）。接触は、武器・グローブの側を打つ側とする | `HitEvent`・`WeaponHitEvent`・接触の A / B |
| part, tool, zone | 被害者の部位、道具（`fist:Left` / `kick:Shin` / `elbow` / 武器・グローブの種類）、急所の分類 | |
| speed | 当たった所の速さ [m/s]（打撃は `HitEvent.Speed`、接触は `ApproachSpeed`） | |
| energy | 組織へ渡る打撃エネルギー [J]（拳・蹴り・肘のみ。`HitEvent.Energy`） | |
| pressure, force, energy_spent, stopped | 接触の最大圧力 [Pa]・力 [N]・使ったエネルギー [J]・そこで止まったか | `VoxelContactResult` |
| removed_victim / removed_tool / crushed | 削れたセルの数を材質ごとに（`Skin:3 Bone:1`）。道具の側の削れ。面の下で潰れたセル | `RemovedA/B`・`CrushedA/B` |
| bent_ratio, passed_force | 骨の曲げが強さを越えた比（被害者の側）、通った力 [N] | `BentA/B`・`PassedForce` |
| face | 被害者の側の面の材質 | `FaceA/B` |
| d_concussion, d_damage | **その歩の中での**被害者の脳しんとう・総ダメージの変化（同じ歩に複数の出来事があれば同じ値が付く） | `Fighter.Concussion`・`Condition.TotalDamage` の歩の前後 |
| concussion, tone, stamina, total_damage | 被害者のその歩の終わりの状態 | `Concussion`・`Tone`・`Stamina`・`TotalDamage` |
| px, py, pz, note | 当たった点、補足（質量・体から来た割合・武器の打撃のセル数・頭のねじれ・止まった所の材質…） | |

## 3. 読み方

- 要約の「倒れ・死」: 倒れた時刻の直前 2.5 秒に、その選手が受けた打撃・骨折・何かを削った接触を並べ、歩ごとの脳しんとうの増え方の合計を出す（なぜ倒れたか）。
  意識 → 張り（Tone）→ 倒れる、の連続のつながり（CLAUDE.md §1.3）なので、**最後の一撃ではなく積み重ね**が見える。
- 「骨折・断絶」: 直前 0.1 秒の同じ被害者への打撃・接触のうち、同じ部位・通った力・エネルギーの大きいものを「原因の見込み」に挙げる（時刻の近さによる推定。確定ではない）。
- 「止まった接触」: `stopped` は、圧力が材質の強さを下回って食い込みが止まったこと。`lastRemoved=` は削れた順の最後の材質（止まった深さの材質の見込み）。
  `removed_victim` が空のまま止まっていれば、面（`face`）の強さに跳ね返された。
- 接触（`Cut`）には、押し当てているだけ・グローブどうしの触れ合いも含む（試合で数千行になる）。見たいものだけなら `--kinds hits,ko` や `--who`、csv を絞る。

## 4. 無い量（今は分からない。内側にフックを足せば出せる）

- `VoxelContact` の中の層ごとの圧力・どの層で止まったか（結果は最大圧力と、削れたセルの一覧だけ）。止まった深さは削れた順の最後の材質で見込むしかない。
- 武器の打撃の有効質量・エネルギー（`WeaponHitEvent` は運動量と速さ。拳の `PunchMechanics` の有効質量・連結度に当たる値が武器には出ていない）。
- 接触 1 つが被害者の脳しんとう・ダメージのどれだけを生んだか（歩ごとの変化しか取れない。同じ歩の複数の出来事の内訳は分からない）。
- ロイヤル以外では、倒れた原因の打つ側（`Down` 行は被害者のみ）。骨折の打つ側（`BoneBreakEvent` に無い）も同じ。

- 打つ側の道具の名前は、打つ選手が持つ最初の武器（トンファーの 2 本・グローブと持った武器を同時に持つと、違う物の名前になることがある）。
- `fist`・`katana` の場面は `perf` と同じ試合（20 秒の刀の試合で最終のチェックサムが一致、2026-12-02）。

## 5. 次に見る

要約の終わりに、目立つ出来事（最大エネルギーの打撃・最初の倒れ・最初の骨折）の時刻を、同じ試合で別の道具へつなぐコマンドが出る
（`DiagnosisLinks`、bout と replay の場面）: `motioncard --scene bout ... --from --to`（3 面の残像と軌跡）、`balance --scene bout ... --from --to`（釣り合いの帳簿）。
`motioncard` の `--hit N` は、記録した体の「N 回目の当たり」で窓を選ぶ別の数え方なので、ここでは時刻（`--from/--to`）を渡す。

## tvscout --hitlog <接頭辞>

`tvscout`（団体・キャラ・種を指定して試合を回す道具）に `--hitlog <接頭辞>` を付けると、種ごとに `<接頭辞>_seed<N>.hits.csv/.hits.txt`（hitlog と同じ形）・`.cells.tsv`（腕の部位の残りセル、0.05 秒ごと）・`.hold.txt`（肘の保持力と前腕の加速度、握りを放した時刻）・`.snaps.tsv`（握った武器が曲がった打撃ごとの、いちばん厳しい断面の所・力・限界比・断面の残り。折れなかった打撃も比 0.1 から。`SnapLog`）を書く。`.snaps.tsv` をまとめるのは `py -3 tools/swordsnap/tally.py <フォルダ>`、刃こぼれは `tools/swordsnap/chips.py`、tower32 で組 × 種を並列に回すのは `tools/swordsnap/remote-sweep.sh`。読むだけで試合は変えない。
