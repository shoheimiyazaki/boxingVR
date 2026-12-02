---
name: diagnose-body
description: 立つ・歩く・踏み出す・押されて立ち直る・倒れる・蹴りの軸足など、体の支えと動きの力学を調べる・直すときの道具の使い分けと順番（balance・motionaudit・motioncard・balancecard・jointlab・kickbalance・balancelab・verify-visual）。体の物理（脚のサーボ・関節の強さ・ホバーなど外から足す近道・釣り合いの傾き・足の運び・関節の限界・IK）を変える前と後、ユーザーに「足が変な向き」「沈む」「浮く」「滑る」「立ち方がおかしい」と言われたとき、motionaudit が支え・脚の所見を出したときに使う。
---

# 体の動きを調べる・直す

順番は **数 → 絵 → 動画**。数（帳簿・所見の一覧）で「どこが・どの力が」を決めてから絵でその瞬間を見て、最後に動画で見た目を確かめる（verify-visual）。
動画から始めると「変に見える」しか分からず、姿勢を描き足す誤り（CLAUDE.md §1.2）に向かいやすい。Arena は `dotnet run --project games/MiniRing.Arena -c Release --`（以下 `...`）。

## 1. 症状から最初の道具

| 症状・問い | 最初に | 次に（道具が案内を出す） |
|---|---|---|
| 体重を誰が持っているか・沈む・浮く・立つ高さ・脚が支えているか | `... balance --scene stand --out media_tmp/balance/<名前>` | 目立つ時刻を `py -3 tools/balancecard.py <名前>.balance.json --times …` |
| 歩くと遅れる・前のめり・足の置き場所 | `... balance --scene walk` | 同上 |
| 枝の実験の体の設定（`FighterTuning` の静的な設定）で立つ・歩く | `... balance --scene walk --tuning <設定の名前>`（既定と同じ引数で撮って `balancecard.py --compare`） | 要約の「足以外の内訳」に脛が出たら、脛が床に着いて立っている |
| 押されて倒れる / 倒れない・立ち直り | `... balance --scene push [--push 0.6 --push-dir back]` | 同上 |
| 試合の中の足の滑り・引っかかり・関節の隙間・震え・支えの外の重心・浮き | `... motionaudit --scene bout [--red --blue --seed]` | 所見があれば、同じ試合の同じ区間の `balance` のコマンドが出る（同じ種・引数なら同じ試合） |
| ユーザーが見た試合・VR の記録の瞬間 | `... recordbout …` で記録 → `... motionaudit --replay x.mrrep` と `... balance --scene replay --replay x.mrrep` | 同上 |
| 脚が変な向きに曲がる・関節が開く | `motionaudit`（gap の所見）→ `balance` の脚の関節のモーメント（限界で受けている分）| 関節の限界・強さの表は `jointlab`（`docs/TOOLS.md`） |
| 蹴りの軸足で倒れる | `... kickbalance --style karate --kicks Front,Side` | 倒れた蹴りの時刻を `motioncard --scene kick` で |
| 姿勢のモデルどうしを比べる・揺さぶり | `... balancelab` / `... swaylab` | |
| 型・蹴りが目標を追えているか | `motioncard`（tracking の帯）・`bash tools/remote-test.sh probe:FormFidelityProbe` | |
| 遅い（体の物理の時間） | `... perf --scene fist`（docs/PERFORMANCE.md） | |
| 崩れた・倒れた原因が体でなく入力（ボットが無理な間合い・打ち方を選んだ）か当たりか | 同じ試合の `... bottrace`（diagnose-bot）・`... hitlog`（diagnose-hits） | |

読み方は `docs/BALANCE_LEDGER.md` §2・§3（「見えたこと → 変える所」の表）と `docs/plans/MOTION_TOOLS_PLAN.md`。

## 2. 体の力学を変えるときの手順（前と後）

1. **変える前に基準を撮る**（今の枝のビルド、変更を入れる前）。関わる場面を選ぶ: 立つ高さ・支えなら `stand`、運びなら `walk`、崩れなら `push`、実戦なら `bout`（種を 2〜3 つ）。
   `... balance --scene <場面> [--seed N] --out media_tmp/balance/before_<場面>` と、bout なら `... motionaudit --scene bout --seed N --card no --out media_tmp/motion/before_bout`。
2. **変える**（調整値は `FighterTuning`、版は bump-version）。
3. **同じ引数で撮る**: `--out …/after_<場面>`。
4. **比べる**: `py -3 tools/balancecard.py --compare media_tmp/balance/before_<場面>.balance.json,media_tmp/balance/after_<場面>.balance.json --labels 前,後`
   （主な数の表を標準出力に、重ね描きを png に）。motionaudit は所見の種類ごとの件数（1 行目）を並べる。
5. **確かめる順**: 帳簿の残りが 0 に近いか（離れていたら、記録を通らない力の道ができた: 先にそれを直す）→ 狙った数が動いたか → 狙っていない数が悪くならないか（要る作用点のはみ出し・捕捉点・関節のモーメント・所見の件数）→ verify-visual で動画。
6. **報告に貼る**: 比べの表（変わった数を言葉で: 「床の上向き 9% → 60%、外から足す上向き 91% → 40%」）、目立つ時刻の balancecard、動画の sheet。1 つの種だけで採らない（CLAUDE.md §1.8、使わなかった種で比べ直す）。

## 3. 気をつけること

- 立つ・歩く体の絵・動画は `--stage balance` の舞台で撮る（ロープ・ポストが脚を隠さない、10 cm / 50 cm の床の目盛り、全身を真横から水平に追うカメラ）: `... video --stage balance --red <A> --blue <B> --out media_tmp/stage/<名前>.mp4`（`motioncard`・`balance`・`statedump` も同じ引数。docs/TOOLS.md）。
- 道具はどれも読むだけ（試合の結果を変えない）。決定的なので、同じ場面・種・引数で撮り直せば同じ試合になる。
- master の構えの立ち姿は、体重の約 9 割を `Fighter.ApplyHover`（外から足す近道）が持つ（2026-12-02）。「床が支えていない」のは今の作りで、壊れた印ではない。段 3（`docs/plans/PHYSICS_FOUNDATION_PLAN.md`）がそれを脚へ移す作業。
- 帳簿の近道・当たりの区別は段（物理の歩の前か後か）で決まる。名前（"型.メソッド"）で確かめる。
- `balance` の場面に無い動き（剣・蹴りの型）は、`recordbout` などで記録を作って `--scene replay` で読む。
