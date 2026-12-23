# 段 S2 駅のホームの引き継ぎ（2026-12-19、枝 `claude/confident-wescoff-b84f53`）

計画は `docs/plans/STAGES_PLAN.md` §3・§8（S2 の行）、記録は同 §11、近道は `docs/DEBT.md`「駅のホーム」。

## 1. できていること

| 部品 | 所 | 中身 |
|---|---|---|
| 会場 | `Venues/station.json`（始め違い: `station-track.json`・`station-ramp.json`） | ホーム（高さ 1.1 m）・縁の帯・両端の段・ホーム下の退避スペース（高さ 0.8 m）・砂利の線路・柱・ベンチ・鉄の自販機・架線柱・枕木・遠景。電車は側面がホームの縁から 1 m（DEBT (3)） |
| 電車の欄 | `Venues/VenueTrain.cs`（`VenueTrain`・`TrainState`）、`Venue.Trains` | 箱・走る向き・速さ・質量・種付きの時刻表・接近の手がかり（`Warn`）。検査・往復。`View` の 3 つ目の数 = カメラの目の上げ（`Venue.ViewLift`） |
| 物理 | `BoxingGame.Trains.cs`（2026-12-23 から `Gimmicks/Kinds/RunGimmick.cs`） | キネマティックの箱を速度で走らせ、走っていない間は 80 m 下へしまう。触れた部位の「相対運動のエネルギーの 1 歩ごとの差し引き」を足し、触れ終えたら `Land`（床の衝撃と同じ道、押す向き付き）で体へ効かせる |
| 材質 | `Venues/SurfaceMaterial.cs` | `gravel`（沈み 5 cm）。電車の車体は鋼 |
| ボットの読み | `Venues/HazardField.cs` | 手がかりが出ている電車だけ、8 s 先まで箱の位置を先読み（割り引き 6 s）。判断 131（仮） |
| 描画 | `BoxingRenderer.AddTrains` | 車体・窓・色の帯・前照灯・ホームの縁の警報灯 |
| 記録 | `Replay/ReplayFile.cs` | 形式 24（仮） |
| テスト | `StationTests`（7、slow）・`StationProbeTests`・`StationDodgeProbeTests`（Probe） | 検査・時刻表・速さの 2 乗・壁際・電車が来ない会場は変わらない・先読みの順序 |

## 2. 残したこと（次に手を付ける順の案）

1. **コンセプトアート**: `docs/concept/station.md` の指示文で Codex の画像生成（上限が回復したら）→ `docs/concept/station.png` → 動画のコマと並べて違いを挙げ、会場のファイル（部品・色・景色・カメラ）を直す PDCA を数回（STAGES_PLAN §1）。
2. **ホーム下の退避**: 寝た・屈んだ体でホーム下へ入る場面の試験・ボットの選び方（今は立った体は入れず、ボットは入らない）。
3. **通過列車の風圧**（速さの 2 乗の圧力差、近くの体を線路へ引く）・**停車中の車内**。
4. **ボットが打ち合いを切り上げて電車から逃げる強さ**: 今は足運びの曲げ（`TerrainRead.Retreat`）だけで、打ち合いの最中は逃げ切れない（`StationDodgeProbeTests`）。
5. **電車の音**（ベル・アナウンス・線路の振動）: 事象 `TrainWarned` までで音が無い。
6. 体の当たり方で死ぬ種と生きる種がばらつく（同じ 10 kJ 前後）。

## 3. 確かめ方

- 電車と体: `dotnet test tests/MiniRing.Tests --filter "FullyQualifiedName~StationTests"`（tower32: `bash tools/remote-test.sh "filter:FullyQualifiedName~StationTests"`）
- 調べ: `bash tools/remote-test.sh probe:StationProbeTests`・`probe:StationDodgeProbeTests`（標準出力は trx の中）
- 速さ: `bash tools/remote-perf.sh <out.md> --host tower32 --scenes "fist|--seconds 40 --seeds 1 --venue station-track"`
- 動画: `tools/remote-arena.sh` は出力を文字として追記するので mp4 には使えない（`--out` が perf.md になる）。`perf.md` を `out.mp4` に変えた写しで raytrek に回した（`video --venue station-track --seed 4 --seconds 12`）。

## 追記（2026-12-19、最終の配置）
- 配置は**島式ホーム**に変更済み（コンセプトアート `docs/concept/station.png` に合わせた）: ホームの面 Z −3.0..1.6、電車は奥（−Z）の線路、手前（+Z）の線路は空で、カメラは手前の線路側。ホームと電車の間は 1 m（`Gap`）。スロープは両端の階段（0.18 m × 6 段）。ホームの下の隙間（高さ 0.8 m）は中央が開いている。上の「Z」「1 m」の記述はこの配置が正。
- `StationProbeTests.Probe_TrainHitsStandingBodies` の Starts は島式の前の座標のまま（古い。使うなら直す）。
- 版（記録 24・判断 131）は仮。`tools/.remote-video.sh` は動画を raytrek で撮って返すための私用の写し。
