namespace MiniRing.Locomotion.Walker;

/// <summary>
/// 簡略の二足の体（<see cref="WalkerBody"/>）・支えの層（<see cref="WalkerSupport"/>）・歩行の制御（<see cref="WalkController"/>）の調整値のすべて。
/// 体の寸法・質量・関節トルクの上限・接触の固さは、ここに写さずに <see cref="FighterTuning"/> と既存の部品の値から取る（<see cref="WalkerBody.Build"/>）。
/// 歩行の値の出どころは計画書（docs/plans/WALKING_CONTROLLER_PLAN.md §4 の初期値）。人の大きさの仮の値で、体の寸法に合わせて測り直す。
/// </summary>
public sealed record WalkerTuning
{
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
    /// 上げ方は歩行と同じ <see cref="WalkAcceleration"/>。研究中（docs/plans/WALKING_CONTROLLER_PLAN.md §6.4）: 実際の速さは 0.78 m/s 止まり。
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
    /// 走るときの股の高さの上限 [脚の長さの割合]（足首から股まで）。立つ高さ（0.92）より下げ、脚に曲げの余裕を残す（着地の衝撃を膝で受ける）。
    /// 測り（MaxLiftShare 0.5 の走り）: 0.85 で 18〜22 歩、0.8 で 8 歩、0.9 で 10 歩。
    /// </summary>
    public float RunLegShare { get; init; } = 0.85f;
}
