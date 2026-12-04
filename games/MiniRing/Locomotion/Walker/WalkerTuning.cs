namespace MiniRing.Locomotion.Walker;

/// <summary>
/// 簡略の二足の体（<see cref="WalkerBody"/>）・支えの層（<see cref="WalkerSupport"/>）・歩行の制御（<see cref="WalkController"/>）の調整値のすべて。
/// 体の寸法・質量・関節トルクの上限・接触の固さは、ここに写さずに <see cref="FighterTuning"/> と既存の部品の値から取る（<see cref="WalkerBody.Build"/>）。
/// 歩行の値の出どころは計画書（docs/plans/WALKING_CONTROLLER_PLAN.md §4 の初期値）。人の大きさの仮の値で、体の寸法に合わせて測り直す。
/// </summary>
public sealed record WalkerTuning
{
    // ---- 上半身の質点（UpperBody、計画 §10） ----

    /// <summary>上半身の質点の剛体の箱の半辺 [m]（当たりと絵の印だけに効く。自分の重心まわりの慣性は胸・頭・両腕の箱から合わせた値、WalkerBody）。</summary>
    public float UpperRadius { get; init; } = 0.1f;

    /// <summary>腰の球関節の止め [rad]（骨盤の上の軸から上半身が傾ける角の上限。人の腰の前屈は 60〜90°、後屈・横は 30° 前後）。</summary>
    public float UpperSwingLimit { get; init; } = 1.2f;

    /// <summary>
    /// 腰の筋のサーボの固さ [Hz]（骨盤に対する上半身の向きを目標へ。上限のトルクは胴の筋）。骨盤の向きの PD（<see cref="AttitudeHz"/>）より十分に速くし、速い乱れには
    /// 骨盤と上半身を一体で受ける: 骨盤だけの剛体の慣性は約 0.05 kg·m² で、脚の静力学の小さな誤差でも大きく回る（腰をトルクの PD で駆動した版は、押しで骨盤が 19〜39°
    /// 傾き、上半身が骨盤に付いていかなかった）。場面（歩く・止め / 再開・走る・跳ぶ・足運び・一歩）の通しで、15 Hz は歩きが 6 歩で倒れ、20 Hz は走りの止めで、
    /// 40 Hz は止め / 再開で倒れた。25〜30 Hz で全部が止まり、走りの 1.0・1.5 m/s の止めも通る 30 にした。
    /// </summary>
    public float UpperServoHz { get; init; } = 30f;

    /// <summary>上半身が傾ける角の上限 [rad]（目標の傾き・腰の戦略で振る角の上限）。0.9 rad = 52°（人の腰の前屈の範囲の内。押しの掃きで 0.6・1.2 rad と同じ数）。</summary>
    public float UpperMaxLean { get; init; } = 0.9f;

    /// <summary>
    /// 上半身の傾きの目標（腰の筋のサーボの目標）を、腰の戦略で振った後に傾きの目標へ戻す速さの固有の振動数 [Hz]。押しの掃きで 1.5・2 Hz は同じ、
    /// 3 Hz は止め / 再開・走りの止めがぎりぎりになる（速く戻すと、戻す反動の分を圧力中心で受けきれない）。
    /// </summary>
    public float UpperHz { get; init; } = 2f;

    /// <summary>上半身の傾きの目標を戻す動きの減衰比。</summary>
    public float UpperDamping { get; init; } = 1f;

    /// <summary>
    /// 腰の戦略の割合（0〜1）: 支えの層が、足の外へ出したい CMP の分のモーメントのうち、上半身に頼む割合。0 = 頼まない（上半身は傾きの目標へ戻すだけ）。
    /// 押しの掃き（前後左右 × 0.3〜2.0 m/s × 押す時刻 8 つ）: 0 は 67/160（前へ 1.0 m/s は 0/8）、0.5 は 72/160（前へ 1.0 m/s が 8/8、後ろへ 1.0 は 0/8）、
    /// 0.7 も 72、0.8 は 64、1 は 72（後ろへ 1.0 m/s が 8/8、前へ 1.0 は 0/8）。前後を両方とも上げる割合は見つかっていない（計画 §10）。
    /// </summary>
    public float HipStrategyShare { get; init; } = 0.5f;


    // ---- 歩行の制御（計画書 §4 の初期値） ----

    /// <summary>
    /// 目標の前進の速さ [m/s]。計画書 §4 の 0.8 では 2 歩で倒れる（この体は足の押せる範囲が足の中心から前へ 3〜4 cm しかなく、片足の間に速さを抑えられない。
    /// 振り出しの反作用で骨盤が前へ傾く: docs/plans/WALKING_CONTROLLER_PLAN.md §7）。測り（足の間隔 0.18）: 0.25 で 10 歩以上・止め / 再開 3 回が通り、0.3 では
    /// 止め / 再開が 2 回目で倒れ、0.5 は 4 歩。
    /// </summary>
    public float WalkSpeed { get; init; } = 0.25f;

    /// <summary>
    /// 前進の速さの指令を上げる速さの上限 [m/s²]（下げるのはすぐ: 計画書 §5）。体が出せる前への加速は、重心の真下から足の後ろの縁までの距離 d で
    /// g·d/h ≈ 9.8 × 0.08 / 0.92 ≈ 0.85 m/s²。止まった所から 0.8 m/s を一度に指令すると、圧力中心が後ろの足のかかとに張り付き、
    /// 着いた足へ荷重を移せなかった（測り: 着地の後 0.1 秒、新しい足の荷重が 0 のまま捕捉点が足の外へ出た）。
    /// </summary>
    public float WalkAcceleration { get; init; } = 0.8f;

    /// <summary>
    /// 走る速さ [m/s]（<see cref="WalkController.Running"/>）。歩行（<see cref="WalkSpeed"/>）の 4 倍を超え、人の早歩きから走り出しの境（1.2〜2 m/s）の入口。
    /// 上げ方・落とし方は体の傾き（<see cref="RunLeanGain"/>）。測り（docs/plans/WALKING_CONTROLLER_PLAN.md §9）: 1.0〜1.7 m/s で走って止まり、2.0 m/s は速さが行き過ぎて倒れる。
    /// </summary>
    public float RunSpeed { get; init; } = 1.2f;

    /// <summary>振り出しの時間 [s]（計画書 §4、0.32）。</summary>
    public float SwingTime { get; init; } = 0.32f;

    /// <summary>最短の両脚支持の時間 [s]（計画書 §4、0.10）。</summary>
    public float MinDoubleSupportTime { get; init; } = 0.10f;

    /// <summary>
    /// 左右の足の間隔 [m]（計画書 §4、0.18）。null なら体の腿の幅（<see cref="WalkerBody.HipWidth"/>、脚が真下に下りた時の足首の間隔 0.22 m）。
    /// 測り（速さ 0.25）: 0.18 で全部の段階が通り、0.22 では止め / 再開の 3 回目に両脚支持で後ろの足が浮いて倒れ、0.14 でも 3 回目に倒れた。
    /// 狭いほど左右の捕捉点を次の足へ渡す距離が短いが、狭すぎると足の内の縁どうしが近づき、両脚支持の多角形が細くなる。
    /// </summary>
    public float? StanceWidth { get; init; } = 0.18f;

    /// <summary>足の持ち上げ量 [m]（計画書 §4、0.06）。</summary>
    public float Clearance { get; init; } = 0.06f;

    /// <summary>接地の確認の猶予 [s]（計画書 §4、0.12）: 予定の時間を過ぎても着地が返らないとき、同じ着地点を指令して待つ長さ。</summary>
    public float TouchdownGrace { get; init; } = 0.12f;

    /// <summary>
    /// 猶予の間に足を床へ下ろし続ける速さ [m/s]（計画書 §5 の「接地を待つ」を、待つ間も足で床を探る形にしたもの）。遊脚の足首は目標に数 mm 届かずに止まり、
    /// 支えの足は体重で接触のばねに 1 cm ほど沈むので、床の高さを目標にしたままでは足が床のすぐ上で浮いて止まる（測り: 足裏が 4〜5 mm 浮いたまま 0.1 秒待った）。
    /// 猶予（0.12 秒）で 2.4 cm 下ろせる 0.2。
    /// </summary>
    public float TouchdownProbeSpeed { get; init; } = 0.2f;

    /// <summary>
    /// 支えを失ったとみなすまでの、接触が途切れ続ける時間 [s]（計画書 §5「支持が失われたら中断」）。着いたばかりの足は接触のばね（40 Hz、周期 25 ms）で跳ね、
    /// 1〜2 歩（数 ms）接触が途切れる（測り: 着地の 8 ms 後に途切れて中断した）。ばねの周期の 2 つぶん続けて途切れたら、跳ねではなく支えを失ったとする。
    /// </summary>
    public float SupportLossTime { get; init; } = 0.05f;

    /// <summary>停止とみなす水平の速さ [m/s]（計画書 §4、0.05）。</summary>
    public float StopSpeed { get; init; } = 0.05f;

    /// <summary>
    /// 着地の受け入れの範囲 [m]: 遊脚の足が、予定の着地点からこの距離（水平）の内で床に新しく着いたら着地とする（計画書 §5「予定地点付近」）。
    /// 足の長さの半分ほど: 着地の直前に体が押されて足がずれても、足裏が予定の所に乗っていれば受ける。
    /// </summary>
    public float TouchdownRadius { get; init; } = 0.10f;

    /// <summary>
    /// 着地を受ける足が、一歩の向き（離地の所から着地点へ、水平）にまだ運び残していてよい割合（足裏の中心の一歩の向きへの進みが 1 − これ 以上で受ける）。
    /// 短い一歩で、運ぶ途中の足を着地としないため。測り: これが無いと、構えの 15 cm の一歩が 7〜8 cm の所で着地になり、構えの前後の開きが目標の半分だった。
    /// 0.25 では、足が鉛直まわりに 15° 回って着いた 8 cm の寄せ足（かかとは着地点の 1 cm 内）の足裏の中心が 0.69 しか進まず、接地が返らなかった。
    /// 足運びの場面は 0.35・0.4・0.5 で同じに通る。歩行・押しの表・止めて再開は変わらない（歩行の一歩は長く、0.10 m の範囲が先に効く）。
    /// </summary>
    public float TouchdownSpanShare { get; init; } = 0.4f;

    /// <summary>
    /// 着地とみなす遊脚の足の荷重 [体重の割合]: 接触の力が、足の重さを超えてこれだけあれば「床に着いた」。荷重を受けるまで待つと荷重の移しと循環する（計画書 §5）ので、
    /// 体重の数 % の小さな値（足の重さ ≈ 1.6 % を少し超える）。
    /// </summary>
    public float TouchdownLoadShare { get; init; } = 0.03f;

    /// <summary>離地とみなす足の荷重 [体重の割合]: これより小さければ「床から離れた」（接触の残り・かすりを除く）。</summary>
    public float LiftOffLoadShare { get; init; } = 0.01f;

    /// <summary>
    /// 単独支持の準備ができたとみなす、残す足の荷重 [体重の割合]。振り出す足の荷重は 1 − これ以下。0.9: 振り出す足に体重の 1 割が残ったまま上げると、
    /// その分の力が抜けた瞬間に体が振り出す足の側へ落ちる。
    /// </summary>
    public float SingleSupportLoadShare { get; init; } = 0.9f;

    /// <summary>
    /// 足を上げてよい左右の条件 [m]: 振り出しの間ずっと一定に置けば着地の時刻に捕捉点が決まった所へ着く圧力中心が、残す足の中心から左右にこの距離の内（計画書の
    /// 「反対足で単独支持できる」を左右の捕捉で言い直したもの）。足の縁ぎりぎりで上げると、振り出しの間に左右の誤差を直す余地が片側に残らない
    /// （測り: 縁で上げると圧力中心が振り出しの間ずっと縁に張り付き、着地の時刻の左右の捕捉点が 2 cm 外へ出た）。足の幅の半分（5 cm）から縁の余裕を除いた幅の 1/3 ほど。
    /// </summary>
    public float LiftCopTolerance { get; init; } = 0.01f;

    /// <summary>
    /// 脚の到達の上限 [股から足首の伸び切った長さの割合]。着地の時刻の腰（予測）から着地点の足首まで、と、旧い支持の脚の伸び、の両方をこれで見る（計画書 §4 の 2）。
    /// 伸び切り（1）の手前で、膝が浅い所の力の取り出しにくさを残す（下半身の部品化の計画の F3: 膝が 5° 未満へ伸びる力を指令しない）。
    /// </summary>
    public float MaxReach { get; init; } = 0.97f;

    /// <summary>
    /// 捕捉の一歩で腰を落とせる深さ: 股から足首までの高さの下限 ÷ 脚の長さ。腿とすねが同じ長さなら 0.75 で膝の曲げ 83°（深い踏み込み）。立つ高さ（0.92）
    /// のままでは脚が水平に 27 cm しか届かない。
    /// </summary>
    public float LungeLegShare { get; init; } = 0.75f;

    /// <summary>
    /// 両足で止まるとき、止める点（捕捉点を戻す先）を、止め始めの捕捉点から両足の中点へ寄せる速さ [m/s]。捕捉点の戻りを圧力中心の余裕の内に収める
    /// （捕捉点が e^{−kt} で止める点を追い、圧力中心は捕捉点から (速さ / ω) 程度だけずれる: 0.15 / 3.4 ≈ 4 cm、足の幅の半分ほど）。
    /// </summary>
    public float RecenterSpeed { get; init; } = 0.05f;

    /// <summary>
    /// 捕捉の一歩で、着地の時刻の捕捉点より進む向き（残す足の圧力中心から捕捉点へ）へ足を先に置く分 [m]（足の中で圧力中心が捕捉点を押し戻せる余裕）。
    /// 押しの掃き（4 向き × 5 段 × 押す時刻 4 つ）と歩行の 3 場面で 0.09 / 0.10 / 0.11（と 0.13 / 0.16）を比べ、0.09〜0.11 のどれでも場面が通る範囲の中ほど
    /// （0.13・0.16 は止め・再開で中断した）。
    /// </summary>
    public float CaptureMargin { get; init; } = 0.1f;

    /// <summary>
    /// 捕捉の一歩の片足の支えで、床が受けられない骨盤の傾きのトルク（足首の示す圧力中心が足の押せる範囲を越える分）を、それでも支持の股から骨盤へ掛ける割合。
    /// 反作用は支持の腿が受け、脚の形が少し崩れる（膝・足首へは渡さない: 渡すと足が縁で転がり、押しの掃きで止まった本数が 46 → 13）。0 では押された体の骨盤が
    /// 前後・横へ 24〜34° 傾き、後ろへの押しは 0.3 m/s までしか耐えなかった（1 で 0.6 m/s、傾き 5〜7°）。歩行の一歩では掛けない（遊脚の反動で支持の足の荷重が
    /// 抜け、跳ねて前へ 23° 傾いた）。
    /// </summary>
    public float UnheldHipShare { get; init; } = 1f;

    /// <summary>
    /// 床が受けられない股のトルク（<see cref="UnheldHipShare"/>）を、支持の足が今受けている荷重の割合（測った荷重 ÷ 指令の垂直の力）の何乗で弱めるか。
    /// 反作用で支持の脚が伸びて足の荷重が抜けると、股のトルクも抜ける（足が床を離れた脚は股で骨盤を立てられない）。0（弱めない）では止める一歩で体が跳ね、
    /// 支えの足が 5 cm 転がった。0 / 0.5 / 1 を、離地の前の深さ 0.03〜0.05・先へ置く分 0.09〜0.11 と掛け合わせて比べ、0.5 は離地の前の深さ 0.03 で
    /// 先へ置く分のどれでも止め・再開の 3 回がそろい、支えの足のずれ 3 mm（1 は 0.09 で 2 回）。
    /// </summary>
    public float UnheldLoadPower { get; init; } = 0.5f;

    /// <summary>
    /// 離地の前に、捕捉点を残す足の押せる範囲の後ろの縁より前へ入れる深さ [m]。縁ぎりぎりで上げると、遊脚の反動を受ける圧力中心の余地が後ろに無く、
    /// 骨盤が後ろへ傾いて捕捉点が支えの後ろへ出た（測り: 前後に開いて止まった所から歩き出し、骨盤が 19° 後ろへ）。0.03 / 0.04 / 0.05 を比べ（上の
    /// <see cref="UnheldLoadPower"/> の掃き）、0.03 で止め・再開の 3 回がそろう範囲が最も広い（0.05 以上は捕捉点が届かず歩き出せないことがある）。
    /// </summary>
    public float LiftBackMargin { get; init; } = 0.03f;

    /// <summary>
    /// 捕捉の一歩で、脚（股 → 足首）を横へ倒せる角 [rad]。足首の可動域（円錐 40°）の半分: 足首の内返し・外返しの筋は底屈の 1/4 の強さしかなく、
    /// 可動域の端まで使うと足を平らに保てない。
    /// </summary>
    public float MaxLegRoll { get; init; } = 20f * MathF.PI / 180f;

    /// <summary>
    /// 捕捉の一歩で、振り出す足を残す足の外側へ置くときの、足の幅に足す隙間 [m]（足の中心どうしの左右の間隔の下限 = 足の幅 + これ）。足の箱どうしは
    /// 重ねない（脚どうしは当たらないので、交差の一歩はできる: WalkController.Recovery）。足の幅（10 cm）の 3 割。
    /// </summary>
    public float FootClearance { get; init; } = 0.03f;

    /// <summary>捕捉の一歩で着地点を決め直すときの、残りの時間の下限 [s]（着地の直前に e^{ω·0} = 1 で見積もりが縮み、足を急に動かさない: 240 Hz の 12 歩）。</summary>
    public float MinReplanTime { get; init; } = 0.05f;

    /// <summary>候補を手前へ縮めるときの刻み [m]（計画書 §4 の 2: 前へ出しすぎた候補を縮めて確かめ直す）。</summary>
    public float ShrinkStep { get; init; } = 0.02f;

    // ---- 支えの層（体の重心・骨盤の向き・足の運び） ----

    /// <summary>
    /// 立つ高さ: 股から足首までの距離を、伸び切った長さのこの割合にする（重心の高さの目標の基準）。膝を曲げて立つと、床の力が膝・股のトルクで決まる
    /// （伸び切った膝では骨が支え、力の指令が効かない: 下半身の部品化の計画の F3）。0.93 で膝 ≈ 35°。
    /// </summary>
    public float StandLegShare { get; init; } = 0.93f;

    /// <summary>重心の高さの PD の固さ [Hz]（縦の力 = 質量 × (g + ω² 誤差 − 2ζω 速さ)）。</summary>
    public float HeightHz { get; init; } = 2.5f;

    /// <summary>重心の高さの PD の減衰比。</summary>
    public float HeightDamping { get; init; } = 1f;

    /// <summary>
    /// 捕捉点（DCM）の戻りの速さ [1/s]: 圧力中心 p = ξ + (k/ω)(ξ − ξ_ref) − ξ̇_ref/ω の k（ξ の誤差が e^{−kt} で消える）。ω ≈ 3.4 の 1 倍ほど。
    /// </summary>
    public float CaptureGain { get; init; } = 3f;

    /// <summary>骨盤（と上半身の質点）の傾き・ヨーを戻す固さ [Hz]（重心まわりの床のモーメント = 慣性 × (ω² 誤差 − 2ζω 角速度)）。</summary>
    public float AttitudeHz { get; init; } = 3f;

    /// <summary>骨盤の向きの PD の減衰比。</summary>
    public float AttitudeDamping { get; init; } = 1f;

    /// <summary>
    /// 圧力中心を足の縁から内へ寄せる余裕 [m]: 支えの多角形をこれだけ縮めた内側に圧力中心を置く（縁ちょうどだと足が縁で転がり始める）。
    /// 足の幅の半分（5 cm）の 4 割。
    /// </summary>
    public float CopMargin { get; init; } = 0.02f;

    /// <summary>足裏の点が「床に着いている」とみなす高さ [m]（接触のばねの沈みと、足の傾きで浮いた角を分ける）。</summary>
    public float GroundedHeight { get; init; } = 0.008f;

    /// <summary>荷重を受ける足の摩擦の上限（床の水平の力 ÷ 縦の力）。世界の摩擦係数 1 より低く取り、滑らない側に置く（既存の層の Friction と同じ 0.5）。</summary>
    public float Friction { get; init; } = 0.5f;

    /// <summary>
    /// 足を平らに保つ足首のトルクの固さ [体重 × m/rad]（足の作用の部品 F2 は 0.1。足裏の接触のばねだけだと縁で転がる）。この体は圧力中心を縁の近くへ置く歩き方をするので、
    /// 1° の傾きで圧力中心が 1 cm ほど戻る強さにする（0.5: 体重 734 N で 6.4 N·m/°）。
    /// </summary>
    public float FootFlatStiffness { get; init; } = 0.5f;

    /// <summary>遊脚の足首の位置の追従の固さ [Hz]（遊脚の部品 F3 の 6 Hz。足首の仮想の力 = 有効質量 × (ω² 誤差 + 2ζω 速さの誤差 + 目標の加速度)）。</summary>
    public float SwingHz { get; init; } = 6f;

    /// <summary>遊脚の足首の位置の PD の減衰比。</summary>
    public float SwingDamping { get; init; } = 1f;

    /// <summary>遊脚の足を平らに・前へ向ける足首の固さ [Hz]（足の慣性に対して）。</summary>
    public float SwingFootHz { get; init; } = 8f;

    /// <summary>膝の向き（股と足首を結ぶ線のまわりの脚の回り）を前へ戻す固さ [Hz]（腿・すねの、その線のまわりの慣性に対して）。</summary>
    public float LegTwistHz { get; init; } = 6f;

    /// <summary>
    /// 両脚支持で、抜いていない足に残す最小の荷重 [体重の割合]。足の重さ（≈ 1.6 %）の 3 倍ほどで、着地の判定（<see cref="TouchdownLoadShare"/> 3 %）より上。
    /// </summary>
    public float MinStanceShare { get; init; } = 0.05f;

    /// <summary>
    /// 荷重を移すときの、抜く足の荷重の割合の減り方 [1/s]: 抜く足が受け持てる荷重の上限を、今の割合からこの速さで 0 へ下げる（0.2 秒ほどで抜ける）。
    /// 段で抜くと、抜いた瞬間に床の力が跳んで体が揺れる。
    /// </summary>
    public float UnloadRate { get; init; } = 5f;

    /// <summary>
    /// 抜いた足が受け持てる荷重の上限を戻す速さ [1/s]（着いた足へ荷重を移す速さの上限）。最短の両脚支持の時間（0.1 秒）の半分で戻る 20。
    /// 抜く速さ（<see cref="UnloadRate"/>）と同じ 5 では、着いた足が 0.2 秒のあいだ荷重を受けられず、圧力中心が古い足に残って捕捉点が新しい足の外まで流れた。
    /// </summary>
    public float LoadRate { get; init; } = 20f;

    /// <summary>
    /// 高さの PD が出す上下の加速度の上限 [g の割合]。0 は切らない（既定）。走り（研究中、docs/plans/WALKING_CONTROLLER_PLAN.md §6.4）では、着地のたびに
    /// 沈んだ骨盤を戻す上向きの力が大きく、体が跳ねて支えの足が浮いた。0.5 で走りは 21〜22 歩続いて止まれたが、押しの掃きの耐えた本数が 48 → 36/80 に減った
    /// （押された直後に腰を落とす・戻すのが遅れる）ので、既定では切らない。
    /// </summary>
    public float MaxLiftShare { get; init; }

    /// <summary>
    /// 走るときの離地の脚の伸び [脚の長さの割合]（股から足首まで。骨盤がこの高さに着くか、重心が足を越えた後に脚がこの長さまで伸びたら離地）。
    /// 測り（計画 §9、速さ 1.0〜1.7 m/s）: 0.85〜0.94 のどれでも走って止まる。立つ高さ・跳ぶ離地（<see cref="TakeoffLegShare"/>）と同じ 0.92 にした
    /// （0.85 は支えの膝が平均 67° 曲がる腰の低い走り、0.9 で 60°）。前の走り（沈まずに蹴り終えていた頃）は 0.85 で 6〜8 歩、0.92 で 1〜2 歩だった。
    /// </summary>
    public float RunLegShare { get; init; } = 0.92f;

    // ---- 跳ぶ・走る（蹴り出し → 空中 → 着地、docs/plans/WALKING_CONTROLLER_PLAN.md §7） ----

    /// <summary>
    /// その場の跳び上がりの離地の上向きの速さ [m/s]（放物線の空中 2v/g = 0.35 秒。脚を伸ばし切る前に離れ、足が床から離れているのは 0.26 秒）。
    /// 測り: 1.4〜1.8 で跳んで止まる、それより上は着地で倒れる。
    /// </summary>
    public float JumpSpeed { get; init; } = 1.7f;

    /// <summary>跳ぶ前の沈み込み（反動）の深さ: 股から足首の高さの下限 ÷ 脚の長さ。測り: 0.8〜0.82 で止まる。0.7 は空中で脚が伸び切り骨盤が回った。</summary>
    public float CrouchLegShare { get; init; } = 0.8f;

    /// <summary>沈み込み（反動）の前半に下へ落とす加速度 [g の割合]。後半は同じ大きさで止める（沈む深さの中点で切り替える）。</summary>
    public float CrouchAcceleration { get; init; } = 0.5f;

    /// <summary>蹴り出しの終わり（離地）の脚の伸び: 股から足首の高さ ÷ 脚の長さ（立つ高さと同じ）。測り: 0.91〜0.92 で止まる。足が床を離れるまで蹴ると空中 0.03 秒。</summary>
    public float TakeoffLegShare { get; init; } = 0.92f;

    /// <summary>
    /// 跳び直し（押されて、体重の乗った足で蹴って空中で足を置き直す）の離地の上向きの速さ [m/s]（空中 2v/g = 0.16 秒）。測り（横の押しの掃き、
    /// HopTravel 0.25）: 0.8 で横 0.6 m/s を 4/4、0.6 は空中が短く足が届かず 0/4、1.0 は 3〜4/4 だが骨盤の傾き 33〜70°、1.2 は 0/4（高く跳ぶほど
    /// 蹴り出しで体全体が回る）。
    /// </summary>
    public float HopSpeed { get; init; } = 0.8f;

    /// <summary>跳び直しの反動の沈み込みの深さ [m]（骨盤の高さ）。測り: 0.03 は押し上げの距離が足りず横 0.6 m/s が 0/4。</summary>
    public float HopDepth { get; init; } = 0.05f;

    /// <summary>
    /// 跳び直しの見積もり（<c>HopPlan</c>）が置く、蹴り出しを始めてから離地までの時間 [s]。測り: 立った所から HopDepth 0.05・HopSpeed 0.8 で 0.26 秒
    /// （横へ 0.6・1.0 m/s の押し）。この間、捕捉点は蹴る足から e^{ωT} で離れていく。
    /// </summary>
    public float HopThrustTime { get; init; } = 0.26f;

    /// <summary>
    /// 跳び直しの空中で、着く足を股に対して運べる距離 [m]（空中の時間に比例して減らす）。脚を股に対して振ると、空中では体全体の角運動量が変わらないので
    /// 骨盤が逆へ回る（上げた脚を逆へ振って打ち消すが、着く脚の方が速く動く）。測り（横の押しの掃き）: 0.25 で横 0.6 m/s を 4/4（傾き 16°）、
    /// 0.15 は 3/4（30〜57°）、0.1 は 0/4（届かない）、0.35 で前 0.3 m/s が 3/4 に落ちた。
    /// </summary>
    public float HopTravel { get; init; } = 0.25f;

    /// <summary>空中で着く足を床から上げておく隙間 [m]（着地の <see cref="FlightClearanceTime"/> 前から 0 へ下ろす）。測りは WalkController.UpdateFlightTargets。</summary>
    public float FlightClearance { get; init; } = 0.03f;

    /// <summary>空中の足の隙間を 0 へ下ろす時間 [s]（着地の時刻に足が床に着く）。その場の跳び（空中 0.26 秒）の空中の時間・着地は隙間 0 と同じ（0.27 秒）。</summary>
    public float FlightClearanceTime { get; init; } = 0.1f;

    /// <summary>
    /// 跳ぶ構え: 捕捉点が両足の押せる範囲の中央からこれ以内に着いたら沈み込みを始める [m]。立った重心は足の前の縁から 2.4 cm しかなく、前の縁で押し上げると
    /// 体全体の前回りを戻せないまま跳んだ（離地で H = 8〜12 kg·m²/s）。1 cm は足の押せる範囲（前後 ±4 cm）の 1/4。
    /// </summary>
    public float JumpReadyDistance { get; init; } = 0.01f;

    /// <summary>
    /// 跳ぶ相（蹴り出し・着地）の間、体全体の角運動量 H を 0 へ戻す速さ [1/s]（モーメント −H × これ × 縦の力 / 体重）。空中では H を消せないので、蹴り出しの間に
    /// 寄せておく。測り（その場の跳び）: 0 で離地の H = 15 kg·m²/s、空中で骨盤が回り着地で倒れた。10 で離地の H が 1 未満、骨盤の傾きの最大 5°。
    /// 走り（計画 §7.3、6 つの条件の歩数の和、<see cref="BoundTiltByForce"/> を摩擦で切った後）: 10 で 64、20 で 61、30 で 67（差は条件ごとのばらつきの内）。
    /// </summary>
    public float MomentumRate { get; init; } = 10f;

    /// <summary>
    /// 跳ぶ相で、圧力中心で出せなかった傾きのモーメントのうち、床の水平の力で出す割合（残りは支持の股から骨盤へ直に掛ける）。足す力は床の摩擦
    /// （<see cref="Friction"/> × 縦の力）までで切る。測り（走り、計画 §7.3、6 つの条件の歩数の和）: 摩擦で切る前は 0 で 61、1 で 72 だったが、伸びは足が床に
    /// 伝えられない力（摩擦を越える水平の力）から出ていた（横 1 m/s の押しの跳び直しで蹴る足が 0.12 m 滑った）。摩擦で切った後は 0 でも 1 でも 61。
    /// 1 にしておくのは、出せなかった傾きを、骨盤へ直に掛ける近道より床の力で出す方が物理に近いから（摩擦の内なら同じ結果で、近道を通る量が減る）。
    /// </summary>
    public float BoundTiltByForce { get; init; } = 1f;

    /// <summary>
    /// 着地の受け止めの後、立つ高さへ戻す縦の加速度の上限 [g の割合]（上げる・止めるの両方）。1 未満なら止める側で床の力が 0 にならない（床は引けない）。
    /// </summary>
    public float LandingRiseShare { get; init; } = 0.5f;

    /// <summary>着地の受け止めで腰を沈める深さ [m]（下向きの速さをこの深さで止める: 加速度 v² / 2d）。</summary>
    public float LandingDepth { get; init; } = 0.1f;

    /// <summary>蹴り出し・受け止めで出す上向きの加速度の上限 [g の割合]（脚のトルクの上限より手前）。</summary>
    public float MaxThrust { get; init; } = 2.5f;

    /// <summary>蹴り出し・受け止めの加速度の式 v² / 2d の d の下限 [m]（終わりの近くで割り算が跳ねない）。</summary>
    public float ThrustMinDepth { get; init; } = 0.01f;

    /// <summary>空中の時間の上限 [s]（これを過ぎても着かなければ中断）。</summary>
    public float FlightTimeout { get; init; } = 1f;

    /// <summary>
    /// 走るときの空中の時間 [s]（離地の上向きの速さ g T / 2）。速く走るほど一歩が長く要る（人の走りも速さとともに空中が延びる）。測り（走り出し → 7 秒走る →
    /// 止める、速さ 1.0 / 1.2 / 1.4 / 1.5 / 1.7 / 2.0 m/s と脚の伸び 0.8・支えの見積もり 0.25 の変種）: 0.12 は 1.4 m/s 以上が走り出しの 3〜6 秒で倒れた。
    /// 0.14〜0.16 で 2.0 m/s のほかは全部が走って止まり、0.18 は支えの見積もり 0.25 の変種が止めで倒れた。2.0 m/s はどれも速さが 2.8 m/s まで上がって止めで倒れる。
    /// </summary>
    public float RunFlightTime { get; init; } = 0.16f;

    /// <summary>走るときの片足の支えで沈める深さ [m]（着地の下向きの速さを止め、同じ深さで蹴り返す）。</summary>
    public float RunCompression { get; init; } = 0.04f;

    /// <summary>走る一歩の支えの時間の初めの見積もり [s]（次からは測った支えの時間）。</summary>
    public float RunStanceTime { get; init; } = 0.2f;

    /// <summary>
    /// 走りの速さの帰還 [1/s]: 望む加速度 = これ × (v_des − v)。体の傾き atan(a / g) にして、蹴る向き・骨盤の傾き・着地点をそろえる
    /// （<see cref="WalkController"/> の RunLean）。前の Raibert の足の置き方の帰還 0.08 s は、重心の高さ 0.88 m で 0.08 × 9.8 / 0.88 ≈ 0.9 /s に当たる。
    /// 比例だけの帰還なので、体が平均でわずかに前へ押す偏り（力の線の傾き θ_b）があると、速さは g tan θ_b / これ だけ行き過ぎる。上半身を質点に分けた体は
    /// 骨盤の平均の傾きが 6.6° → 8.5° に増え、1.5 では指令 1.0・1.5 m/s に 1.17・1.72 m/s（17%・15% 行き過ぎ）、2 では 1.14・1.66 m/s（2.5 は 1.5 m/s の
    /// 走り出しで倒れた）。偏りの出どころは未解決（計画 §10、DEBT「簡略の二足の歩行」）。
    /// </summary>
    public float RunLeanGain { get; init; } = 2f;

    /// <summary>
    /// 走りから捕捉の一歩で止まりに移る速さの上限 [m/s]（それまでは速さの指令 0 の傾きで落とす）。捕捉の一歩が受けられる押しの速さ（前へ 1.0、後ろへ 0.6 m/s）の内。
    /// </summary>
    public float RunStopSpeed { get; init; } = 0.6f;

    /// <summary>
    /// 走りの体の傾きの上限 [rad]（走り出し・止めで倒す角の上限、約 17°）。tan 0.3 ≈ 0.31 は足の摩擦の上限 <see cref="Friction"/> 0.5 の内（縦の力が体重を
    /// 越える支えの山でも滑らない側）。測り（§9 の 6 つの条件）: 0.2・0.3・0.4 で走れる条件・速さは同じ（2.0 m/s の倒れる時刻だけ 3.4・3.2・3.1 秒）。
    /// </summary>
    public float RunMaxLean { get; init; } = 0.3f;

    /// <summary>走るときの足の左右の間隔 [m]（重心の線から ± これの半分）。</summary>
    public float RunStepWidth { get; init; } = 0.12f;

    /// <summary>跳び直しの間、着かない方の脚の足を床から上げる高さ [m]（走りは振り戻しの経路 <see cref="RunKneeLift"/>）。</summary>
    public float RunTuck { get; init; } = 0.15f;

    /// <summary>走りの振り戻しで足を上げる高さ [m]（足裏の中心の床からの高さ。かかとを引き上げ、そのまま膝を前へ上げる）。</summary>
    public float RunKneeLift { get; init; } = 0.22f;

    /// <summary>走りの振り戻しの終わりに足を置く、股より前の距離 [m]（高い所で前へ出し、膝が前へ上がる）。</summary>
    public float RunKneeReach { get; init; } = 0.1f;

    /// <summary>走りの振り戻しで、足を上げ切るまでの時間の割合（振り戻しの時間 = 空中 + 支え）。前に出すより先に上げ、かかとを尻へ引き寄せる。</summary>
    public float RunHeelPhase { get; init; } = 0.5f;

    /// <summary>ボクシングの構えで前に出す足（0 = 左: オーソドックス、1 = 右: サウスポー）。右利きの構えを既定にした（測りでなく選び）。</summary>
    public int FootworkLead { get; init; }

    /// <summary>
    /// 構えの前後の開き [m]（前の足の中心から後ろの足の中心まで、体の向きに沿って）。人のボクサーの肩幅ほど（胸の幅 0.40 m の 3/4）。
    /// 測り（footwork の場面、動的な送り足、<see cref="FootworkStepLength"/> 0.10〜0.14 と組で）: 0.26・0.30 は捕捉の一歩なしで通り、0.34 は捕捉の一歩が 1 回出た。
    /// </summary>
    public float FootworkStance { get; init; } = 0.30f;

    /// <summary>構えの左右の開き [m]（足の中心どうし）。両足をそろえた立ち方（<see cref="StanceWidth"/> 0.18）より広く、前後に開いても横へ倒れにくい幅。</summary>
    public float FootworkStanceWidth { get; init; } = 0.26f;

    /// <summary>
    /// 送り足のステップ 1 回で進む長さ [m]（先の足もあとの足も同じだけ運び、構えの形へ戻る）。測り（footwork の場面、動的な送り足、構えの開き 0.26〜0.34 と組で）:
    /// 0.10・0.12・0.14 は開き 0.26・0.30 で通り、0.15 は先の足の後に上げる条件が満たされず両脚支持のまま止まった（捕捉点を新しい中点へ運ぶ圧力中心が
    /// 残す足の外になる）。通る範囲の中ほど。
    /// </summary>
    public float FootworkStepLength { get; init; } = 0.12f;

    /// <summary>足運びの一歩の振り出しの時間 [s]。重心を動かさずに足だけを運ぶ。0.22 では足が目標に 2〜3 cm 遅れて着地点の上で止まり、接地が返らなかった。</summary>
    public float FootworkSwingTime { get; init; } = 0.3f;

    /// <summary>
    /// 足運びの一歩の足の持ち上げ量 [m]。床を滑らせるように低く（歩行の <see cref="Clearance"/> 0.06 の半分）。足運びの場面の着地の数: 0.03 で 8、0.05 で 4
    /// （高く上げるほど腰を落とした脚で着地点まで下ろしきれなかった）。
    /// </summary>
    public float FootworkClearance { get; init; } = 0.03f;

    /// <summary>
    /// 足運びで、上げる前に残す足へ荷重を移すとき（とリズムの前に中点へ戻すとき）、止める点（捕捉点の目標）を動かす速さ [m/s]。圧力中心は捕捉点の ẋ/ω ほど
    /// 後ろに要り（ω ≈ 3.3 /s）、移し始めは残す足の縁から先へ置けないので、速すぎると捕捉点が目標の線から外れる。測り（動的な送り足、footwork の場面）:
    /// 0.3・0.35 は通り、0.4 は歩幅 0.14 で捕捉の一歩、0.45 は送り足 1 回が 0.8 秒（0.3 で 1.0〜1.2 秒）だが構えの開き 0.26 で倒れ、0.5 以上は崩れた。
    /// </summary>
    public float FootworkShiftSpeed { get; init; } = 0.3f;

    /// <summary>
    /// 足運びで足を上げる前に重心を移す先の、残す足の中心から運ぶ足の側の押せる範囲の縁までの割合（0 = 中心、1 = 縁）。縁へ寄せると運ぶ足が遠くまで
    /// 届くが、縁寄りの圧力中心の一部をもう一方の足が受け、残す足の荷重が 9 割（<see cref="SingleSupportLoadShare"/>）に届くまで 3 秒かかった（測り: 0.5）。
    /// 届く長さは腰を落として（<see cref="FootworkCrouch"/>）作り、ここは中心。
    /// </summary>
    public float FootworkShiftShare { get; init; }

    /// <summary>
    /// リズム（重心の踏みかえ）の速さ [Hz]（1 秒に何往復か）。ボクサーの構えの小さな揺れ（1 秒に 1〜2 回）の遅い側。速いほど要る圧力中心の振幅
    /// A (1 + Ω²/ω²) が大きく、重心の揺れが小さく切られる（ω ≈ 3.3 /s で 1 Hz は 4.6 倍）。測りでなく選び。
    /// </summary>
    public float FootworkRhythmHz { get; init; } = 1f;

    /// <summary>
    /// リズムで重心を揺らす振幅の上限 [m]（実際は圧力中心が両足の間に収まる振幅に切る: WalkController.RhythmPath）。今の構えでは前後・左右ともこの上限より
    /// 先に支えの範囲で切られる（上限としてだけ効く）。
    /// </summary>
    public float FootworkSway { get; init; } = 0.05f;

    /// <summary>
    /// 構えの間に腰を落とす深さ [m]（立つ高さから）。足運びは重心を残す足の上に置いたまま、もう一方の足を構えの開き（0.30 m）の向こうまで運ぶので、
    /// 立つ高さ（脚の 0.92 倍）では後ろへ運ぶ足が床に届かなかった（測り: 前の足に重心を載せ、後ろの足が床の 2.6 cm 上で止まって接地が返らない）。
    /// 0.06 では構えから前の足を 15 cm 先へ運ぶ一歩が届かず、0.1 では後ろの足を寄せる一歩が届かなかった（深く落とすと股から後ろへ伸ばす脚が足りない）。
    /// </summary>
    public float FootworkCrouch { get; init; } = 0.08f;

    /// <summary>構えの腰を落とす・戻す速さ [m/s]（8 cm を 0.8 秒で。一度に落とすと捕捉点が前へ流れた: WalkController.UpdateGuardDrop）。</summary>
    public float FootworkCrouchSpeed { get; init; } = 0.1f;

    /// <summary>リズムで重心が片足に乗る所の骨盤の沈み [m]（荷重の乗った膝で受ける見え方の大きさ。測りでなく選び。0 でもリズムの荷重の入れ替わりは同じ）。</summary>
    public float FootworkBob { get; init; } = 0.02f;
}
