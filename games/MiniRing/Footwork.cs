using System.Numerics;
using System.Text.Json.Serialization;

namespace MiniRing;

/// <summary>
/// 足の運びの調整値。長さは脚の長さ（股から足首まで）単位、角度は度。
/// </summary>
public sealed record FootworkTuning
{
    /// <summary>足の運びを使うか（偽なら以前の、体を引いて脚は正弦の歩行で振るだけの動き）。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>構えの前後の幅（前足の母指球から後ろ足の母指球まで）。</summary>
    public float StanceLength { get; init; } = 0.55f;

    /// <summary>構えの左右の幅。</summary>
    public float StanceWidth { get; init; } = 0.34f;

    /// <summary>前足（左）のつま先の向き（向いている方向から。負で右＝内へ）。</summary>
    public float LeadYawDegrees { get; init; } = -8f;

    /// <summary>後ろ足（右）のつま先の向き（負で右へ開く）。</summary>
    public float RearYawDegrees { get; init; } = -30f;

    /// <summary>構えでかかとを浮かせる角度（母指球に乗る）。</summary>
    public float HeelRaiseDegrees { get; init; } = 14f;

    /// <summary>足の置き場所（目標）からこれだけずれたら踏み直す。</summary>
    public float StepThreshold { get; init; } = 0.09f;

    /// <summary>足の向きがこれだけずれたら踏み直す。</summary>
    public float YawThresholdDegrees { get; init; } = 18f;

    /// <summary>1 歩の最大の歩幅。</summary>
    public float MaxStride { get; init; } = 0.8f;

    /// <summary>両足の間の最大の開き（踏み込んだ瞬間・下がった瞬間に、構えより広がってよい幅）[脚の長さ]。</summary>
    public float MaxSpread { get; init; } = 1.2f;

    /// <summary>
    /// 脚のバネで跳んだ後の惰性の間（<see cref="FootworkInput.Coast"/>）の、両足の間の最大の開き [脚の長さ]。1.5: 踏み込み（ランジ）の着地で、腰を落として
    /// 両脚を 45° より少し開いた幅（2 sin 48° ≈ 1.5）。BodyVersion 130。普段の足の運びの <see cref="MaxSpread"/> 1.2 では、蹴った後ろ足から前足が届かず、
    /// 前足が体のすぐ前にしか着けずに止まれなかった（体だけの踏み込みが余分な 1 歩で 1.26 m 走った）。普段の開きまで広げると、盾の剣士の構えの直しが変わって
    /// 試合で技が出なくなった（FlowFormsTests の IronSword）。
    /// </summary>
    public float LungeSpread { get; init; } = 1.5f;

    /// <summary>1 歩にかける時間 [s]（小さな歩幅は短く、最大の歩幅は長く）。</summary>
    public float StepTimeMin { get; init; } = 0.151f;
    public float StepTimeMax { get; init; } = 0.285f;

    /// <summary>1 歩踏んでからこの時間 [s] までに両足とも置き直しが要れば、もう一方の足から踏む（交互に運ぶ）。</summary>
    public float FollowTime { get; init; } = 0.671f;

    /// <summary>
    /// 踏み出しの拍（テンポ）: 1 歩を踏み出してから、次の足を踏み出すまでの最短の間隔 [s]（0 = 拍なし、足が空いたらすぐ次を踏む）。倒れていくとき（捕捉点が支えの外）は待たない。
    /// 足を運ぶ速さを決めるのは足が空いた時刻でなく、拍: 拍が速すぎると足先だけが細かく動き（周波数解析で、歩数 8〜9/秒・足の高さの 6 Hz 超の力が大きい、docs/plans/PHYSICS_FOUNDATION_PLAN.md §14）、
    /// 腰や胴は付いていかない。人の歩き・ステップは 2〜3 歩/秒（拍 0.33〜0.5 秒）で、脚の振り子（長さ L の脚の固有の半周期 π√(L/g)・L = 0.9 m で 0.95 秒、その半分が 1 歩の拍の目安 0.5 秒）に近い。
    /// </summary>
    public float StepPeriod { get; init; }

    /// <summary>踏み出す足を持ち上げる高さ（すり足に近く、低い）。</summary>
    public float StepLift { get; init; } = 0.05f;

    /// <summary>移動の意図をどれだけ先まで見越して足を置くか [s]。</summary>
    public float Lookahead { get; init; } = 0.503f;

    /// <summary>捕捉点が両足の真ん中からこれだけ離れるまでは、構えの中心を動かさない。</summary>
    public float CaptureDeadband { get; init; } = 0.08f;

    /// <summary>見越す距離の上限（速く動こうとしても、体から遠すぎる所へは置かない）。</summary>
    public float MaxLookahead { get; init; } = 0.45f;

    /// <summary>踏み出した足を置ける、体（1 歩の後の位置）からの水平距離の上限（脚が届く範囲に対する割合）。</summary>
    public float ReachShare { get; init; } = 0.9f;

    /// <summary>
    /// 倒立振子の捕捉点（重心 + 速度 / ω）が、両足を結ぶ線からこれだけ離れたら、その向きへ踏み出して体を受け止める。
    /// </summary>
    public float CaptureMargin { get; init; } = 0.16f;

    /// <summary>立て直す一歩の構え中心を、捕捉点へ寄せる割合。</summary>
    [JsonInclude]
    internal float CapturePlacementShare { get; init; }

    /// <summary>胴のひねりのうち、母指球を軸に足を回す（かかとを外へ返す）割合。足先から腰へひねりを伝える。</summary>
    public float PivotShare { get; init; } = 0.8f;

    /// <summary>ひねりきったとき、軸足のかかとをさらに浮かせる角度。</summary>
    public float PivotHeelRaiseDegrees { get; init; } = 22f;

    /// <summary>体が移動の指令に付いていく遅れ [s]（この間に足が先に踏み出す）。</summary>
    public float BodyLag { get; init; } = 0.0671f;

    /// <summary>体を両足の間の支えの点へ寄せる速さ [1/s] と、その速度の上限 [m/s]。</summary>
    public float Centering { get; init; } = 2.979f;
    public float MaxCentering { get; init; } = 0.42f;

    /// <summary>体が支えの点からこれだけ離れたら、離れる向きの速さを抑え始める（その倍で止める）。体が足を置いて先へ行かない。</summary>
    public float Tether { get; init; } = 0.25f;

    /// <summary>足首を置き場所へ引くバネと減衰 [1/s², 1/s]（手の拳と同じ PD）と、その力の上限（TorqueScale / Scale 倍する前）。</summary>
    public float FootKp { get; init; } = 319.5f;
    public float FootKd { get; init; } = 29.79f;
    public float MaxFootForce { get; init; } = 150f;

    /// <summary>
    /// 蹴っている脚の足首を引く力の上限が、歩く足の何倍か。歩く足の上限は床の摩擦に勝つ分で決めた値で、蹴りは脚の筋肉の全力（股・膝・足首）を
    /// 足首の 1 点の力に置き換える近道。蹴りの足の速さが、人形の拳（3〜6 m/s、人形の単位）に比べて 1 m/s 台だったので上げた（KickContactTests の表）。
    /// </summary>
    public float KickFootForceGain { get; init; } = 4f;

    /// <summary>
    /// 膝の制御（蹴り、<see cref="LegCommand.KneeLocal"/>）の膝の点を目標へ引くバネと減衰 [1/s², 1/s]（拳・足首と同じ PD）。力の上限は股の筋のトルク（
    /// <c>HipMaxTorque</c> × <see cref="KickLegTorqueGain"/>）÷ 腿の長さ（P9、体の版 123。以前は歩く足の上限の 4 倍という外から足した値）。
    /// </summary>
    public float KneeKp { get; init; } = 319.5f;
    public float KneeKd { get; init; } = 29.79f;

    /// <summary>
    /// 膝の制御で蹴っている脚の、股と膝のサーボが出せるトルクの倍率（歩く足の値に対して）。歩く足のトルクは床へ足を置く強さで決めた値で、
    /// 蹴りの腿の振りとすねの伸ばしは脚の筋肉の全力（足首 1 点の近道 <see cref="KickFootForceGain"/> と同じ事情）。
    /// 2026-12-09（体の版 125 仮）: 3 → 1（見えない倍率をやめた: 股・膝のトルクは筋の断面 × てこの長さの値のまま）。3 だと足先が 20 m/s を超える歩が
    /// 2065 歩・最大 28.8 m/s（実物の足先は 15〜20 m/s）で、1 では 76 歩・最大 21.1 m/s、蹴りの当たる速さは 5.79→5.66 m/s・エネルギーは 72.7→70.7 J とほぼ同じ
    /// （3 組 × 48 種、boutstat --speedlog）。蹴りの膝の点を引く力の上限（股のトルク × この倍率 ÷ 腿の長さ）も同じ値で小さくなる。
    /// </summary>
    public float KickLegTorqueGain { get; init; } = 1f;

    /// <summary>
    /// 脚の股・膝のサーボの最大の速さ [rad/s]。歩く脚も蹴る脚も同じ筋なので 1 つの値（体の版 157、仮。それまでは蹴る脚だけ 17.87 で、歩く脚は 5.958
    /// = Aigis の既定 10 を人形の単位から実物大へ換えただけの値で、筋の速さではなかった）。人の股・膝の角速度の山は、蹴り・全力の踏み込みで 10〜20 rad/s。
    /// 5.958 では大きく動くとき脚がこの速さで止められ、足を引く力が上限に張り付いたまま足が計画の着地点に届かずに着いた（剣の試合 jin 対 edgar で、着く直前の残り
    /// p95 0.27 脚長 → 17.87 で 0.07、docs/BOXING.md §1-5「足が体に付いていく」、<c>footlag</c>）。すねを振る速さの上限（足首 1 点の近道の代わりに、関節の速さの上限で決める）。
    /// </summary>
    public float LegServoSpeed { get; init; } = 17.87f;

    /// <summary>
    /// 足の運びで宙を運ぶ足を引く力の上限 [N]（人形の単位、<see cref="MaxFootForce"/> と同じ換算）。null（既定）は、脚を振る股の筋が足首に出せる力
    /// （股の筋のトルク ÷ 股から足首までの長さ、傷み・疲れ・張りで下がる。体の版 157）。値を入れると、宙の足も着いた足と同じく決まった力で足首 1 点を引き、反作用を床が受ける分も戻さない（体の版 156 までの形）。
    /// 凍結した研究の設定（<see cref="FighterTuning.LoadGaitStep"/>・<see cref="FighterTuning.BoxingFootwork"/>）が、測ったときの脚のままでいるための口。
    /// </summary>
    public float? SwingFootForce { get; init; }

    /// <summary>
    /// 倒れている・起き上がる間（立っていない間）の脚の股・膝のサーボの最大の速さ [rad/s]。起き上がりは近道の力（<c>ApplyRiseLegs</c>・<c>RiseOnLimbs</c>、
    /// docs/DEBT.md「起き上がり」）で、その値はこの速さの脚で合わせてある。<see cref="LegServoSpeed"/> の 17.87 のままでは、意識が戻ってから立つまでの中央値が
    /// 1.8 → 4.8 秒、24 種のうち 6 秒以内に立つ種が 17 → 11 になった（GetUpProbe、2026-12-22）。起き上がりを関節の力で書き直すまでの近道。
    /// </summary>
    public float RiseLegServoSpeed { get; init; } = 5.958f;

    /// <summary>立っているときの膝の曲げ（骨盤の高さの上限を決める）。</summary>
    public float KneeBendDegrees { get; init; } = 30f;

    /// <summary>
    /// 踏み出す足の 1 歩が <c>StepThreshold × 脚の長さ</c> のこの割合に満たない（刻み）とき、もう一方の足が大きく動け、脚が伸びきっているか横または斜めに歩くときに重心が先の足に寄っているなら、
    /// そちらから出る。前足が伸びきって置き直しを待つ間、後ろ足が前足より前へ出られず 1 cm ずつ刻み続けて足が運べなくなった
    /// （対角に歩く 25 秒のうち 19 秒止まった、docs/arena/boot_snag.md）。0 で従来（刻んでも先の足のまま）。
    /// </summary>
    public float ShuffleShare { get; init; } = 1f;

    /// <summary>
    /// 行く向きの側の足が半歩も構えへ近づけない（届く範囲で切られた刻み・構えから遠ざかる 1 歩）とき、両足の「1 歩で構えの位置へ近づける距離 × その足から
    /// 抜けている体重の割合（1 − これ × その足が受ける力の割合）」で比べてどちらから出るかを決める強さ（0..1。0 で従来の刻みの入れ替えだけ）。体重の割合は、
    /// 移動の指令が求める加速度でずれた床反力の作用点（ZMP）から出し、胴をひねる度合いを両足に足す。移動の指令があり、意識が KO の線より上の間だけ
    /// （2026-11-26、docs/arena/foot_snag.md）。
    /// </summary>
    public float UnloadedFootShare { get; init; } = 1f;

    /// <summary>
    /// 踏み出している足の着地点が構えの位置から遠ざかる所になったら（向きを変えた・切り返した）、その場で下ろして計画し直すか（偽で従来の、運び終えるまで待つ）。
    /// 既定は偽: 切り返しの出だしは 0.58 → 0.47 秒（最悪）と速くなるが、体重の比べと合わさるとボットの寄り方が変わり、寄って止まった後の溜めた右で
    /// 肩を引けなくなった（docs/arena/foot_snag.md）。
    /// </summary>
    public bool ReplanSwing { get; init; }

    /// <summary>前後の体重のかけ方の幅（0.5 ± これ）。前へ出した頭・打つ拳で前足へ、反らした頭で後ろ足へ。</summary>
    public float WeightShift { get; init; } = 0.25f;

    /// <summary>
    /// ステップの脚のバネに貯められるエネルギー [J/kg]（体が支える質量 1 kg あたり、無傷・基準体格の脚。脚の力 <see cref="Fighter.LegStrength"/> に比例）。
    /// BodyVersion 130 から、脚が伸びられない分はバネに残る（消えない）ので、貯めた分のほとんどが体の運動エネルギーになる。値は人の踏み込みの重心の速さの山に合わせた:
    /// フェンシングのランジで 1.88 ± 0.16 m/s（前進なし）・2.41 ± 0.20 m/s（前進つき）（熟練の大学生 14 人、Biomechanics 3(3):31, 2023）、エリートのサーブルで 2.6 ± 0.2 m/s。
    /// 6.5 J/kg で全部を放つと、基準の体は重心の速さの山 2.16 m/s・0.86 m 進み、前の足が 0.29 秒で着く（SwordLungeProbe）。7.0 では止まりきれずに 1 歩多く出て 1.36 m、
    /// 8.45（BodyVersion 129 までの値。脚の傾きの効率で 13 % しか進まなかった式に合わせた値）では 2.7 m 流れた。
    /// </summary>
    public float StepSpringPerKg { get; init; } = 6.5f;

    /// <summary>
    /// 脚のバネを縮め直す筋肉の仕事率 [W/kg]（体が支える質量 1 kg あたり、無傷の脚。脚の疲れ（<see cref="Fighter.VigorOf"/> の脚）と脚の力で下がる）。
    /// 両足が着いていれば貯めきるまで 6.5 / 10.33 ≈ 0.63 秒（片足が宙にある間は半分の速さ。BodyVersion 130 で容量と同じ比で下げ、貯め直す時間は前のまま）。蹴り出しから 95 % まで貯め直すのは測って 1.04 秒（StepTests の人形の単位の 0.62 秒。
    /// 足を整え直しながら貯める）、人の踏み込みの間隔 1 秒前後に合わせた。仕事はスタミナから払う（疲れると 1.6 秒）。
    /// </summary>
    public float StepLoadPowerPerKg { get; init; } = 10.33f;

    /// <summary>脚のバネを放つ時定数 [s]（床を蹴っている長さ。人の蹴り出し 0.1〜0.15 秒の、残り 1/e までの時間）。</summary>
    public float StepPushTime { get; init; } = 0.0587f;

    /// <summary>靴底とキャンバスの摩擦係数（ゴムと帆布）。蹴る脚が寝ているほど、水平に押せる力は床を押し付ける力 × これまで。</summary>
    public float StepFriction { get; init; } = 0.8f;

    /// <summary>
    /// 蹴り出した後、体より前に着いた足が勢いを受け止めて止める減速 [m/s²]（普段の移動の上限 <see cref="FighterTuning.MaxMoveAccel"/> 6 の代わり）。
    /// 前に着いた足が床を押せる水平の力は摩擦まで: <see cref="StepFriction"/> 0.8 × 重力 9.81 ≈ 7.85（BodyVersion 130。129 までは 3 を蹴った直後から掛ける近道で、
    /// 速い踏み込みでは足が体の前へ出られず止まらなかった）。前の足が宙にある間は掛けない（<c>Fighter.GlideBrake</c>）。
    /// </summary>
    public float StepBrakeAccel { get; init; } = 7.85f;

    /// <summary>
    /// 脚のバネが空のとき、構え（貯めきった脚）より腰が伸び上がる高さ（立つ高さの割合）。縮めた脚・伸びた脚が見える（§1.7）: 蹴り出した直後は伸び上がり、
    /// 貯め直すにつれて構えの高さへ沈む。貯めきった構えの高さは今までと同じ（他の技の手触りを変えない）。
    /// </summary>
    public float StepSink { get; init; } = 0.04f;

    /// <summary>
    /// 着いている足の「置いた所」の記憶が、実際の足の位置へ寄る時定数 [s]（0 以下で毎歩すぐ合わせる＝以前の動き）。足首を引く力（FootKp・MaxFootForce）は
    /// 記憶の位置へ足を留めるので、これが短いと留める力が働かず、もう一方の足を踏み出す反作用で着いた足が滑り、構えの直しの踏み出しが止まらなくなる
    /// （何も入力しなくても 30 秒で 40〜80 cm 流れた。tests SlideTests の表、人形の単位）。踏み直しの 1 周期（0.34 秒）より十分長く、押され続けて足が動いたときに
    /// 計画し直せる長さ。測った値（人形の単位）: 0.5 秒で 3 歩・4 cm 以内（頭を斜めに向けた姿勢で 11 歩・4.7 cm）、2 秒で全部 3 歩・4 cm 以内。
    /// </summary>
    public float HoldRelax { get; init; } = 1.678f;

    /// <summary>
    /// 歩く・ステップ・蹴りの指令が止まってから、着いた足の置いた所を留め始めるまでの時間 [s]。止まって構えを整える間（体が止まり、足が構えへ寄る）は
    /// 足の置き方を実際の足へ合わせ、落ち着いた立ち姿になってから留める。蹴りの手本（KickShin・KneePractice）は止まって 0.7〜1.5 秒で蹴るので、それより長く置いた。
    /// </summary>
    public float HoldSettleSeconds { get; init; } = 1.678f;
}

/// <summary>1 本の足の置き方（ワールド）: 母指球の位置（地面の上、持ち上げを含む）、つま先の向き、かかとの浮き。</summary>
/// <param name="Ball">母指球（つま先の付け根）の位置。Y は地面からの持ち上げ。</param>
/// <param name="Yaw">つま先の向き（ヨー、<see cref="BodyFrame"/> と同じ規約）。</param>
/// <param name="HeelRaise">かかとの浮き [rad]（母指球を軸につま先側へ下げる角度）。</param>
/// <param name="Swinging">踏み出している最中（宙にある）。</param>
public readonly record struct FootPose(Vector3 Ball, float Yaw, float HeelRaise, bool Swinging);

/// <summary>足の運びへの入力（ワールドの水平面 XZ を Vector2 の X, Y で表す）。</summary>
/// <param name="FacingYaw">向いている方向（ヨー）。</param>
/// <param name="Body">骨盤の水平位置。</param>
/// <param name="BodyVelocity">骨盤の水平速度。</param>
/// <param name="Omega">倒立振子の固有角速度 √(g / 重心の高さ) [1/s]。</param>
/// <param name="Intent">行きたい速度 [m/s]（移動の指令）。</param>
/// <param name="Twist">胴のひねり（−1..1、正で右肩が前 = 右の拳を打つ向き）。</param>
/// <param name="Weight">前後の体重のかけ方（−1..1、正で前足へ）。</param>
/// <param name="LegLength">脚の長さ [m]（股から足首）。</param>
/// <param name="LeadOverreach">前足が脚の届く範囲の外にある（踏み直しが要る）。</param>
/// <param name="RearOverreach">後ろ足が脚の届く範囲の外にある。</param>
/// <param name="LeadBall">前足の母指球の実際の位置（体を寄せる支えの点に使う。null なら計画の位置）。</param>
/// <param name="RearBall">後ろ足の母指球の実際の位置。</param>
/// <param name="Reach">脚が水平に届く距離 [m]（股の高さから。腰を落とすほど遠くへ届く）。0 なら脚の長さ。</param>
/// <param name="LeadFree">前足は床に留めている足ではない（蹴っている）。置いた所の記憶は実際の足へすぐ合わせる（<see cref="FootworkTuning.HoldRelax"/> を待たない）。</param>
/// <param name="RearFree">後ろ足が同じく蹴っている。</param>
/// <param name="HipOffset">股（脚の付け根）の体の中心からの横のずれ [m]。届く範囲の中心は左右の脚でこれだけずれる。</param>
/// <param name="Com">全身の重心の水平位置（捕捉点はこれから出す。null なら骨盤 <paramref name="Body"/>）。上体が傾いて倒れていくのは、骨盤より重心に出る。</param>
/// <param name="ComVelocity">全身の重心の水平速度（null なら骨盤の速度）。</param>
/// <param name="ComAcceleration">移動の指令が重心に求める水平の加速度。床反力の作用点（ZMP）は重心から加速度 / ω² だけ逆へずれる（前へ加速するなら後ろ）。</param>
/// <param name="Travel">移動の指令（方向キー・ボットの移動）が出ている。体重を見た足の選び方と宙の足の計画し直しはこの間だけ（拳の踏み込み・釣り合いの意図では使わない）。</param>
/// <param name="LeadLoadShare">測った前足の荷重の割合（両足の垂直抗力に対する割合 0..1）。null なら荷重を測っていない（荷重の門は使わない）。</param>
/// <param name="RearLoadShare">測った後ろ足の荷重の割合。</param>
/// <param name="UnloadedShare">足が「荷重が抜けた」と数える荷重の割合。踏み出す足がこれより重ければ（倒れていく間を除き）踏み出さずに待つ（<see cref="Footwork.WaitingFoot"/>）。0 なら門なし。</param>
/// <param name="Coast">ステップで蹴り出した後の惰性 [m/s]: 蹴った向きの速さのうち、まだ前に着いた足で受け止めていない分。足が着くまでに体が進む分だけ先へ足を置く（既定 0: 今まで通り）。</param>
/// <param name="Thrust">脚のバネを放っている向き（水平の単位ベクトル。放っていなければ 0）。その向きで後ろの足は、バネの力で床へ押し付けられて床を蹴っているので
/// 持ち上がらない（構えを直す 1 歩は前の足から出る。蹴る足を先に振り出すと、蹴る足が無くなってバネを放てなかった: BodyVersion 130、docs/plans/SWORD_LUNGE_PLAN.md）。</param>
/// <param name="Braking">ステップで蹴り出した勢いを、体より前に着いた足が受け止めている（止まりつつある）。その間は「倒れていく」と数えず、受け止めている足は踏み出さない
/// （後ろの足を引き付ける。着いたばかりの前足をまた踏み出すと、受け止める足が無くなって走り続けた）。</param>
/// <param name="Stance">構えの足の置き方（指令の <see cref="FighterCommand.Stance"/>）。null なら体の調整の構え。</param>
/// <param name="LegHeld">どちらかの脚を膝の制御の指令（<see cref="LegCommand.IsKneeControl"/>）が動かしている。その間は新しい 1 歩を踏み出さない（残る足が軸足）。</param>
public readonly record struct FootworkInput(float FacingYaw, Vector2 Body, Vector2 BodyVelocity, float Omega, Vector2 Intent, float Twist, float Weight, float LegLength,
    bool LeadOverreach = false, bool RearOverreach = false, Vector2? LeadBall = null, Vector2? RearBall = null, float Reach = 0f, float HipOffset = 0f, bool LeadFree = false, bool RearFree = false,
    Vector2? Com = null, Vector2? ComVelocity = null, bool LegHeld = false, Vector2 ComAcceleration = default, bool Travel = true,
    float? LeadLoadShare = null, float? RearLoadShare = null, float UnloadedShare = 0f, Vector2 Coast = default, bool Braking = false, Vector2 Thrust = default,
    FootStance? Stance = null);

/// <summary>
/// 構えの足の置き方（入力の側の目標: <see cref="FighterCommand.Stance"/>）。教科書の構えが決める（刀は右足が前）。体の足の運びはこの置き場所へ足を運ぶ。
/// null の間は体の調整（<see cref="FootworkTuning.StanceLength"/> など、ボクサーの左足が前の構え）。
/// </summary>
/// <param name="Length">左足の母指球が右足の母指球より前に出る長さ [脚の長さ]。負なら右足が前（刀の構え）。</param>
/// <param name="Width">左右の幅 [脚の長さ]（左足が左）。</param>
/// <param name="LeftToeDegrees">左足のつま先の向き [度]（向いている方向から。正で左 = 外へ開く）。</param>
/// <param name="RightToeDegrees">右足のつま先の向き [度]（負で右 = 外へ開く）。</param>
public readonly record struct FootStance(float Length, float Width, float LeftToeDegrees = 0f, float RightToeDegrees = 0f)
{
    /// <summary>有限で、人が立てる範囲の値か。</summary>
    public bool IsValid =>
        float.IsFinite(Length) && float.IsFinite(Width) && float.IsFinite(LeftToeDegrees) && float.IsFinite(RightToeDegrees)
        && MathF.Abs(Length) <= 1f && Width is >= 0f and <= 1f && MathF.Abs(LeftToeDegrees) <= 60f && MathF.Abs(RightToeDegrees) <= 60f;

    /// <summary>形の検査をして自分を返す。</summary>
    public FootStance Validated() => IsValid ? this : throw new ArgumentOutOfRangeException(nameof(Length), "構えの足の置き方が範囲の外です。");
}

/// <summary>
/// 足の置き場所を決めるモデル（倒立振子 + 構え）。ボクサーは左足が常に前（オーソドックス）。
/// <list type="bullet">
/// <item>体（骨盤）は両足の間の「支えの点」へ寄せられる。足が先に動き、体はそれに付いていく（体が引っ張られて足が後から付いてくるのではない）。</item>
/// <item>足の置き場所は、倒立振子の捕捉点（重心 + 速度 / ω、そこに足を置けば止まれる点）と移動の意図から決まる構えの位置。
///   置き場所から外れた足、届かなくなった足、捕捉点が両足の支えから外れたら、その向きの足から 1 歩ずつ踏む。</item>
/// <item>どちらの足から出るか: 行く向きの側の足から（前へは前足、後ろへは後ろ足、左へは左足、右へは右足）。もう一方が後から付いてくる（ステップ・ドラッグ）。</item>
/// <item>足は交差させず、左足が前・右足が後ろの順を保つ。</item>
/// <item>打つときは胴のひねりに合わせて軸足を母指球で回し（かかとを外へ返す）、体重を前へ移す。</item>
/// </list>
/// 物理ワールドに依存しない純粋な計画（<see cref="Fighter"/> がこれを脚の IK に渡す）。
/// </summary>
public sealed class Footwork
{
    public const int Lead = 0;
    public const int Rear = 1;

    private readonly FootworkTuning _tuning;
    private readonly Vector2[] _ball = new Vector2[2];
    private readonly float[] _yaw = new float[2];
    private int _swinging = -1;
    private int _lastFoot = -1;
    private float _sinceStep = float.PositiveInfinity;
    private Vector2 _from;
    private Vector2 _to;
    private float _fromYaw;
    private float _toYaw;
    private float _swingTime;
    private float _swingDuration;
    private float _twist;
    private float? _twistLimit;
    private float _weight;
    private Vector2 _reachCenter;
    private float _hipOffset;
    private float _facing;
    private float _reach;
    private float _legLength = 0.563f;

    public Footwork(FootworkTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning;
        _stance = new FootStance(tuning.StanceLength, tuning.StanceWidth, tuning.LeadYawDegrees, tuning.RearYawDegrees);
    }

    /// <summary>踏み出している足（<see cref="Lead"/> / <see cref="Rear"/>）。両足が着いていれば −1。</summary>
    public int Swinging => _swinging;

    /// <summary>踏み出している足の経過（0 = 踏み出し始め、1 = 着く）。踏み出していなければ 1。</summary>
    internal float SwingFraction => _swinging >= 0 && _swingDuration > 0f ? Math.Clamp(_swingTime / _swingDuration, 0f, 1f) : 1f;

    /// <summary>
    /// 踏み出したいが、その足にまだ荷重が乗っていて待っている足（なければ -1）。体はもう一方の足の上へ重心を移して荷重を抜く（<see cref="FighterTuning.LoadGait"/>）。
    /// </summary>
    public int WaitingFoot { get; private set; } = -1;

    /// <summary>踏み出している足の着地点（母指球、水平）。踏み出していなければ現在の支えの中心。</summary>
    public Vector2 SwingTarget => _swinging >= 0 ? _to : SupportCenter;

    /// <summary>踏み出している足の着地する所（母指球、水平面）と向き。踏み出していなければ null。</summary>
    public (Vector2 Ball, float Yaw)? Landing => _swinging < 0 ? null : (_to, _toYaw);

    /// <summary>踏んだ歩数（調べもの・テスト用）。</summary>
    public int Steps { get; private set; }

    /// <summary>体（骨盤）を寄せる先: 両足の母指球の間で、体重のかけ方で前後に寄る点。</summary>
    public Vector2 SupportCenter { get; private set; }


    /// <summary>今の両足の位置で足を置き直す（立ち直ったとき・生成直後）。</summary>
    public void Reset(Vector2 leadBall, float leadYaw, Vector2 rearBall, float rearYaw)
    {
        _ball[Lead] = leadBall;
        _ball[Rear] = rearBall;
        _yaw[Lead] = leadYaw;
        _yaw[Rear] = rearYaw;
        _swinging = -1;
        _lastFoot = -1;
        _sinceStep = float.PositiveInfinity;
        _twist = 0f;
        _weight = 0f;
        SupportCenter = Vector2.Lerp(rearBall, leadBall, 0.5f);
    }

    private static bool IsLoadedSidestepFoot(in FootworkInput input, int foot)
    {
        if (input.LegHeld || input.Intent == Vector2.Zero || input.Com is not { } com
            || input.LeadBall is not { } lead || input.RearBall is not { } rear)
        {
            return false;
        }

        // 真っすぐ前後に動くときは向きに応じた足順を優先する。横成分が十分ある移動で刻みが詰まるときだけ使う。
        var intent = Unrotate(input.Intent, input.FacingYaw);
        if (MathF.Abs(intent.X) <= 0.5f * MathF.Abs(intent.Y))
        {
            return false;
        }

        // 母指球間の重心の射影から荷重を見積もる。中央の 10% は同程度の荷重とみなす。
        var stance = lead - rear;
        var loadOffset = Vector2.Dot(com - Vector2.Lerp(lead, rear, 0.5f), stance);
        return (foot == Lead ? loadOffset : -loadOffset) > 0.05f * stance.LengthSquared();
    }

    /// <summary>
    /// 前足に乗っている体重の割合（0 = 全部後ろ足、1 = 全部前足）の見積もり: 床反力の作用点（ZMP）= 重心 − 水平の加速度 × 重心の高さ / g
    /// （倒立振子で 高さ / g = 1 / ω²）を、両足を結ぶ線へ落とした位置のてこの比（2 点で支える静的な釣り合い。作用点が足の外なら外側の足が全部受ける）。
    /// 前へ加速しようとすれば作用点が重心より後ろへずれ、前足の荷重が抜ける（ボクサーから見て、重力と前への加速を合わせた見かけの重力が後ろへ傾く）。
    /// 後ろへ加速すれば前足に乗る。重心か実際の足が分からなければ null。
    /// </summary>
    internal static float? LeadLoad(in FootworkInput input)
    {
        if (input.Com is not { } com || input.LeadBall is not { } lead || input.RearBall is not { } rear)
        {
            return null;
        }

        var omega = MathF.Max(1f, input.Omega);
        var accel = float.IsFinite(input.ComAcceleration.X) && float.IsFinite(input.ComAcceleration.Y) ? input.ComAcceleration : Vector2.Zero;
        var pressure = com - (accel / (omega * omega));
        var line = lead - rear;
        return line.LengthSquared() < 1e-8f ? 0.5f : Math.Clamp(Vector2.Dot(pressure - rear, line) / line.LengthSquared(), 0f, 1f);
    }

    /// <summary>足 <paramref name="foot"/> の今の置き方（踏み出している足は宙の途中）。</summary>
    public FootPose Pose(int foot)
    {
        var t = _tuning;
        var radians = MathF.PI / 180f;
        var heel = t.HeelRaiseDegrees * radians;
        // ひねりの軸足: 右の拳（ひねり正）は後ろ足、左の拳（負）は前足を母指球で回す。
        var drive = foot == Rear ? MathF.Max(0f, _twist) : MathF.Max(0f, -_twist);
        var pivot = _tuning.PivotShare * _twist * (_twistLimit ?? MaxTwist) * (foot == Rear ? (_twist > 0f ? 1f : 0.25f) : (_twist < 0f ? 1f : 0.25f));
        heel += drive * t.PivotHeelRaiseDegrees * radians;
        if (foot != _swinging)
        {
            return new FootPose(new Vector3(_ball[foot].X, 0f, _ball[foot].Y), _yaw[foot] + pivot, heel, false);
        }

        var u = SwingProgress;
        var s = u * u * (3f - (2f * u));
        var p = Vector2.Lerp(_from, _to, s);
        var lift = 4f * u * (1f - u) * t.StepLift * _legLength;
        return new FootPose(new Vector3(p.X, lift, p.Y), Lerp(_fromYaw, _toYaw, s) + pivot, heel * (1f - (0.5f * MathF.Sin(MathF.PI * u))), true);
    }

    /// <summary>胴のひねりの最大 [rad]（入力の −1..1 を角度へ戻す）。</summary>
    public float MaxTwist { get; init; } = 35f * MathF.PI / 180f;

    private float SwingProgress => _swingDuration <= 0f ? 1f : Math.Clamp(_swingTime / _swingDuration, 0f, 1f);

    /// <summary>1 ステップ分進める: 踏み出している足を運び、着いたら次の足を決める。</summary>
    public void Update(in FootworkInput input, float dt) => Update(input, dt, MaxTwist);

    internal void Update(in FootworkInput input, float dt, float twistLimit, bool canShiftLoad = true, bool allowStep = true)
    {
        _twistLimit = twistLimit;
        _twist = Math.Clamp(float.IsFinite(input.Twist) ? input.Twist : 0f, -1f, 1f);
        _weight = Math.Clamp(float.IsFinite(input.Weight) ? input.Weight : 0f, -1f, 1f);
        _legLength = MathF.Max(0.01f, input.LegLength);
        _sinceStep += dt;
        _caughtLanding = false;
        _coasting = input.Coast.LengthSquared() > 1e-6f;
        _landedInCoast &= _coasting || input.Braking; // 受け止めている間は惰性が 0。体がその足を越えてまた流れ出しても、同じ勢いの続き
        _coast = input.Coast;
        _stance = input.Stance is { IsValid: true } stance ? stance : new FootStance(_tuning.StanceLength, _tuning.StanceWidth, _tuning.LeadYawDegrees, _tuning.RearYawDegrees);
        Swing? aborted = null;
        if (_swinging >= 0)
        {
            _swingTime += dt;
            if (_swingTime >= _swingDuration)
            {
                // ステップの惰性の間に、体より前（惰性の向き）へ着いた足は、着いたこの歩から勢いを受け止める（同じ歩で計画し直して、また踏み出さない）。
                _caughtLanding = input.Coast.LengthSquared() > 1e-6f && Vector2.Dot(_to - input.Body, input.Coast) > 0f;
                _ball[_swinging] = _to;
                _yaw[_swinging] = _toYaw;
                _landedInCoast |= _coasting;
                _swinging = -1;
            }
            else if (input.Coast.LengthSquared() > 1e-6f)
            {
                ExtendCoastSwing(input);
            }
            else if (allowStep && canShiftLoad && _tuning.ReplanSwing && input.Travel && input.Intent != Vector2.Zero && SwingLeadsAway(input))
            {
                // 宙の足の着地点が、今の構えの位置から遠ざかる所になった（向きを変えた・切り返した）: 運び終えるのを待たず、その場で下ろして計画し直す
                // （宙の足は低く、すり足に近い。前の向きへ運び終えてから戻ると、切り返しの出だしが 1 歩ぶん遅れた: docs/arena/foot_snag.md）。
                aborted = new Swing(_swinging, _from, _to, _fromYaw, _toYaw, _swingTime, _swingDuration, _ball[_swinging], _yaw[_swinging], _ball[1 - _swinging], _lastFoot, _sinceStep, Steps);
                var pose = Pose(_swinging);
                var u = SwingProgress;
                _ball[_swinging] = new Vector2(pose.Ball.X, pose.Ball.Z);
                _yaw[_swinging] = Lerp(_fromYaw, _toYaw, u * u * (3f - (2f * u))); // Pose と同じ運び方（滑らかな段）で、下ろした所の向き
                _swinging = -1;
            }
        }

        if (_swinging < 0)
        {
            // 着いている足は、置いた所を足の位置として覚えている（足首を引く力がそこへ留める）。押されて実際の足がずれたら、覚えている位置を
            // HoldRelax の時定数で実際の位置へ寄せていく（踏み出した足が届かなかった・押され続けて動いたら、そこから計画し直す）。
            // 毎歩すぐに実際の位置へ合わせると、足首を引く力の目標が足そのものになって留める力が 0 になり、もう一方の足を踏み出す反作用で
            // 着いた足が 1 cm ずつ滑り、その滑りが構えの直しの閾値（StepThreshold）に近いので踏み直しが止まらず、体が少しずつ流れていった。
            var relax = _tuning.HoldRelax <= 0f ? 1f : 1f - MathF.Exp(-dt / _tuning.HoldRelax);
            _ball[Lead] = input.LeadBall is { } leadActual ? Vector2.Lerp(_ball[Lead], leadActual, input.LeadFree ? 1f : relax) : _ball[Lead];
            _ball[Rear] = input.RearBall is { } rearActual ? Vector2.Lerp(_ball[Rear], rearActual, input.RearFree ? 1f : relax) : _ball[Rear];
            WaitingFoot = -1;
            if (allowStep)
            {
                PlanStep(input, canShiftLoad);
            }

            // 計画し直しても同じ足を同じ所へ運ぶ（届く範囲・足を交差させない制約で、着地点が構えの位置から離れたままになる）なら、下ろさずに運び続ける
            // （下ろしては同じ所へ踏み出すのを繰り返して、足が止まった）。
            if (aborted is { } swing && (_swinging < 0 || (_swinging == swing.Foot && Vector2.Distance(_to, swing.To) <= _tuning.StepThreshold * _legLength)))
            {
                (_swinging, _from, _to, _fromYaw, _toYaw, _swingTime, _swingDuration) = (swing.Foot, swing.From, swing.To, swing.FromYaw, swing.ToYaw, swing.Time, swing.Duration);
                (_ball[swing.Foot], _yaw[swing.Foot], _ball[1 - swing.Foot], _lastFoot, _sinceStep, Steps) = (swing.Ball, swing.Yaw, swing.Planted, swing.LastFoot, swing.SinceStep, swing.Steps);
            }
        }

        UpdateSupport(input);
    }

    /// <summary>構えの位置（向きの座標で、前足 = 左前・後ろ足 = 右後ろ）。</summary>
    private Vector2 StanceOffset(int foot)
    {
        var x = 0.5f * _stance.Width * _legLength;
        var z = 0.5f * _stance.Length * _legLength;
        return foot == Lead ? new Vector2(x, z) : new Vector2(-x, -z);
    }

    private float StanceYaw(int foot) => (foot == Lead ? _stance.LeftToeDegrees : _stance.RightToeDegrees) * MathF.PI / 180f;

    /// <summary>この歩の構えの足の置き方（指令の <see cref="FootworkInput.Stance"/>、無ければ体の調整の構え）。</summary>
    private FootStance _stance;

    /// <summary>
    /// 踏み出している足を運び終えると、今の構えの位置（足の置き場所）から、ここで下ろすより <see cref="FootworkTuning.StepThreshold"/> 以上遠くなるか
    /// （踏み直しが要る距離だけ、着地点が行き先と逆へずれた）。
    /// </summary>
    private bool SwingLeadsAway(in FootworkInput input)
    {
        var pose = Pose(_swinging);
        var now = new Vector2(pose.Ball.X, pose.Ball.Z);
        var stance = _ball[1 - _swinging];
        var (center, _, _) = StanceCenter(input, _swinging == Lead ? now : stance, _swinging == Lead ? stance : now);
        var home = center + Rotate(StanceOffset(_swinging), input.FacingYaw);
        return Vector2.Distance(home, _to) - Vector2.Distance(home, now) > _tuning.StepThreshold * _legLength;
    }

    /// <summary>この歩に、惰性の宙の足が着いたか。</summary>
    private bool _caughtLanding;

    /// <summary>
    /// 今の蹴り出した勢いの間（惰性か、足が受け止めている間）に、もう足が 1 つ着いたか。着いた足は体重を受けているので、次はもう一方の足が体の前へ出る（よろけて数歩で止まる人の足の運び）。
    /// 倒れていく向きの側の足だけを選び続けると、着いた足がその場で踏み直され続け、取り残されたもう一方の足が開きの上限で着地点を体の下へ引き留めて、
    /// 受け止める足が無いまま体が流れ続けた（剣道の 946 試合で 57 試合が床の外へ落ちた。docs/KENDO.md）。
    /// </summary>
    private bool _landedInCoast;

    /// <summary>この歩の惰性の速さ（<see cref="FootworkInput.Coast"/>）。</summary>
    private Vector2 _coast;

    /// <summary>踏み出す足が着くときに体を受け止められる線（<see cref="CatchLine"/>）。</summary>
    private float _catchLine = float.NegativeInfinity;

    /// <summary>
    /// 着いた足が体より後ろに残り、もう一方の足が体の前まで出て受け止めに行く間か。受け止めている足があれば、次の足は構えの位置へ付いていくだけでよい
    /// （そこで前へ追い越すと、右ストレートの後に下がる指令で体が 0.33 秒止まった。FootSnagTests）。
    /// </summary>
    private bool Overtaking => _landedInCoast && _coasting && !_caughtLanding;

    /// <summary>この歩が脚のバネで跳んだ後の惰性の間か（足の開きの上限を <see cref="FootworkTuning.LungeSpread"/> にする）。</summary>
    private bool _coasting;

    /// <summary>
    /// ステップの惰性の間（<see cref="FootworkInput.Coast"/>）、宙の足の着地点を、蹴りで上がっていく今の速さで見直す: 残りの宙の時間に体が進む分だけ先の構えの位置へ
    /// （届く範囲・1 歩の上限・足の開きの上限の内で）。惰性の向きへ先へ延ばすだけで、手前へは戻さない（踏み出した瞬間の遅い速さで決めた着地点では、
    /// 着いた所が体の後ろになって受け止められなかった。BodyVersion 130）。
    /// </summary>
    private void ExtendCoastSwing(in FootworkInput input)
    {
        var foot = _swinging;
        var remaining = MathF.Max(0f, _swingDuration - _swingTime);
        var (center, _, _) = StanceCenter(input, foot == Lead ? _from : _ball[Lead], foot == Rear ? _from : _ball[Rear], remaining);
        UpdateReach(input);
        Span<Vector2> home = [center + Rotate(StanceOffset(Lead), input.FacingYaw), center + Rotate(StanceOffset(Rear), input.FacingYaw)];
        var saved = _ball[foot];
        _ball[foot] = _from;
        _catchLine = CatchLine(input, remaining);
        var ok = TryTarget(foot, home, input.FacingYaw, out var target, out _);
        _ball[foot] = saved;
        var direction = Vector2.Normalize(input.Coast);
        if (ok && Vector2.Dot(target - _to, direction) > 0f)
        {
            _to = target;
        }
    }

    /// <summary>踏み出している足の運びの状態（計画し直して同じ 1 歩になったら戻すため）。</summary>
    private readonly record struct Swing(int Foot, Vector2 From, Vector2 To, float FromYaw, float ToYaw, float Time, float Duration, Vector2 Ball, float Yaw, Vector2 Planted, int LastFoot, float SinceStep, int Steps);

    private void UpdateReach(in FootworkInput input)
    {
        _reachCenter = input.Body + (input.BodyVelocity * (0.5f * _tuning.StepTimeMax));
        _hipOffset = input.HipOffset;
        _facing = input.FacingYaw;
        _reach = _tuning.ReachShare * (input.Reach > 0f ? input.Reach : _legLength);
        _catchLine = CatchLine(input, _tuning.StepTimeMax);
    }

    /// <summary>
    /// 惰性の向きで、足がここより前に着けば体を受け止められる線の位置 [m]: <paramref name="seconds"/> 秒後の体に、止めるのに要る距離 v² / 2a（a は床の摩擦の減速
    /// <see cref="FootworkTuning.StepBrakeAccel"/>）を足した所。体より前に着いた足だけが受け止められる（Fighter.CatchAccel）。
    /// </summary>
    private float CatchLine(in FootworkInput input, float seconds)
    {
        var speed = input.Coast.Length();
        return speed <= 1e-3f ? float.NegativeInfinity
            : Vector2.Dot(input.Body, input.Coast / speed) + (speed * seconds) + (speed * speed / (2f * _tuning.StepBrakeAccel));
    }

    /// <summary>構えの中心（両足の置き場所の真ん中）と、重心の捕捉点、捕捉点が両足の支えの外か（倒れていく）。</summary>
    private (Vector2 Center, Vector2 Capture, bool Falling) StanceCenter(in FootworkInput input, Vector2 leadBall, Vector2 rearBall, float? coastSeconds = null)
    {
        var t = _tuning;
        var leg = _legLength;
        var omega = MathF.Max(1f, input.Omega);
        // 捕捉点: いまの速度のまま倒れていく体を、ここに足を置けば止められる点。行きたい向きへは見越して置く。
        var capture = (input.Com ?? input.Body) + ((input.ComVelocity ?? input.BodyVelocity) / omega);
        // 構えの中心: 止まっていれば今の両足の真ん中（足を置き直すのは構えの形を直すときだけ。体を追って足を置くと、
        // 足 → 支え → 体 → 足 と回って、立っているだけで少しずつ歩いてしまう）。捕捉点が真ん中から離れたら（押された・動いている）その分だけ寄せる。
        var middle = Vector2.Lerp(leadBall, rearBall, 0.5f);
        // 構えを寄せる量（drift）は、骨盤の位置 + 骨盤の速度で出す。重心（capture）でなく: 床から支える体は、胴をひねった構え・重い武器・体重の移しで
        // 重心が両足の真ん中から静止のまま十数 cm ずれて釣り合う。それを「押された」と読んで足を重心の側へ 2 cm ずつ踏み直すと、
        // 体がそれを追って流れ続けた（構えを直す歩が止まらず、20 秒で 10 cm・15 歩）。倒れていく判定（falling）は重心の捕捉点のまま
        // （上体の傾きで支えの外へ出れば踏み出す）。
        // ステップで蹴り出した後の惰性（Coast: 蹴った向きの、止める足がまだ無い速さ）は、踏み出す足が宙にある間も止まらずに進む:
        // 足が着くまで（いちばん長い 1 歩の時間）に体が進む分だけ先へ置く（着いた所が体の後ろになって、受け止められずに走り続けた。BodyVersion 130）。
        var drift = (input.Body + (input.BodyVelocity / omega) + (input.Coast * (coastSeconds ?? t.StepTimeMax))) - middle;
        var deadband = t.CaptureDeadband * leg;
        var center = middle + (drift.Length() > deadband ? drift * (1f - (deadband / drift.Length())) : Vector2.Zero)
            + ClampLength(input.Intent * t.Lookahead, t.MaxLookahead * leg);
        // 踏み直しが必要なら、置き先も重心の速度を止められる側に寄せる。
        var off = DistanceToSegment(capture, leadBall, rearBall);
        var falling = off > t.CaptureMargin * leg && !input.Braking && !_caughtLanding;
        if (falling && t.CapturePlacementShare > 0f)
        {
            center = Vector2.Lerp(center, capture, t.CapturePlacementShare);
        }

        return (center, capture, falling);
    }

    private void PlanStep(in FootworkInput input, bool canShiftLoad)
    {
        var t = _tuning;
        var leg = _legLength;
        var (center, capture, falling) = StanceCenter(input, _ball[Lead], _ball[Rear]);
        UpdateReach(input);
        Span<Vector2> home = [Vector2.Zero, Vector2.Zero];
        Span<float> error = [0f, 0f];
        Span<bool> need = [false, false];
        for (var foot = 0; foot < 2; foot++)
        {
            home[foot] = center + Rotate(StanceOffset(foot), input.FacingYaw);
            var yawError = MathF.Abs(BodyFrame.DeltaAngle(_yaw[foot], input.FacingYaw + StanceYaw(foot)));
            error[foot] = Vector2.Distance(home[foot], _ball[foot]);
            need[foot] = error[foot] > t.StepThreshold * leg || yawError > t.YawThresholdDegrees * MathF.PI / 180f;
        }

        need[Lead] |= input.LeadOverreach;
        need[Rear] |= input.RearOverreach;

        // 片方の脚を膝の制御で動かしている間（回し蹴り・前蹴りの膝の経路）は、構えを直す 1 歩は踏まない: 残る足は体重を受ける唯一の軸足で、
        // それを振り出せば体を支える足が無くなる（床からの支えの体では、その間に崩れた）。倒れていく（捕捉点が支えの外）ときだけ、
        // 軸足で跳んで受け止める。蹴る脚は指令が動かす。足首の目標で蹴る蹴り（後ろ蹴り・かかと落とし・横蹴り）は対象外: 体が大きく回る間、
        // 軸足は向きを追って踏み直す（向きの誤差の歩）。止めると、体は踏み替えない足の上でねじれ、後ろ蹴りが当たらず（0 回）、かかと落としで体が 0.75 rad 回った。
        if (input.LegHeld && !falling)
        {
            return;
        }
        if (!need[Lead] && !need[Rear] && !falling)
        {
            return;
        }

        // 拍: 前の 1 歩を踏み出してから StepPeriod が経つまで、次の足は踏み出さない（倒れていくときは待たない）。
        if (t.StepPeriod > 0f && !falling && _sinceStep < t.StepPeriod)
        {
            return;
        }

        // 行く向き（足を置き直す向き）の側の足から出る: 前へは前足、後ろへは後ろ足、左へは左足、右へは右足。
        var travel = (home[Lead] - _ball[Lead]) + (home[Rear] - _ball[Rear]);
        if (falling)
        {
            travel = capture - Vector2.Lerp(_ball[Lead], _ball[Rear], 0.5f);
        }

        int foot0;
        if (need[Lead] != need[Rear] && !falling)
        {
            foot0 = need[Lead] ? Lead : Rear;
        }
        else if (_lastFoot >= 0 && _sinceStep < t.FollowTime && (!falling || _landedInCoast))
        {
            foot0 = 1 - _lastFoot; // 踏んだばかりなら、もう一方の足が付いていく（同じ足で刻み続けない）。惰性の間に着いた足は、倒れかけでも体重を受けている（下の _landedInCoast）
        }
        else if (travel.LengthSquared() > MathF.Pow(0.5f * t.StepThreshold * leg, 2f))
        {
            foot0 = Vector2.Dot(_ball[Lead] - _ball[Rear], travel) >= 0f ? Lead : Rear;
        }
        else
        {
            foot0 = error[Lead] >= error[Rear] ? Lead : Rear;
        }

        // 脚のバネで床を蹴っている足は持ち上がらない: 蹴る向きで後ろの足を選んだら、前の足から出る（前の足が動けなければ待つ）。
        var pusher = input.Thrust == Vector2.Zero || falling ? -1 : Vector2.Dot(_ball[Lead] - _ball[Rear], input.Thrust) >= 0f ? Rear : Lead;
        if (foot0 == pusher)
        {
            foot0 = 1 - foot0;
            if (!TryTarget(foot0, home, input.FacingYaw, out _, out _))
            {
                return;
            }
        }

        // 構えの制約（足を交差させない・開きすぎない）で先の足が動けなければ、もう一方の足から出る。
        if (!TryTarget(foot0, home, input.FacingYaw, out var target, out var targetYaw))
        {
            foot0 = 1 - foot0;
            if (!TryTarget(foot0, home, input.FacingYaw, out target, out targetYaw))
            {
                return;
            }
        }
        else
        {
            var shuffle = t.ShuffleShare * t.StepThreshold * leg;
            var other = 1 - foot0;
            var otherOverreach = other == Lead ? input.LeadOverreach : input.RearOverreach;
            // 移動の指令がある間だけ（行きたい向きへ早く足を運ぶための選び方。止まって構え・打つ・蹴る間の構えの直しは前のまま。89 の入れ替えと同じ）。
            var leadLoad = canShiftLoad && t.UnloadedFootShare > 0f && input.Travel && input.Intent != Vector2.Zero ? LeadLoad(input) : null;
            if (TryTarget(other, home, input.FacingYaw, out var otherTarget, out var otherYaw))
            {
                var stride = Vector2.Distance(target, _ball[foot0]);
                var otherStride = Vector2.Distance(otherTarget, _ball[other]);
                bool swap;
                if (leadLoad is { } load)
                {
                    // 体重の乗った足は、体重を抜くまで床を離れられない。行く向きの側の足が構えへ近づけないとき、両足の「1 歩で構えの位置へ近づける距離 × その足から
                    // 抜けている体重の割合」を比べ、大きい方から出る（乗った足を先に選ぶと、届く範囲で切られた短い 1 歩に時間を使い、その間に支えが反対の足へ移って
                    // 体が止まった。足を交差させない制約で構えの位置から遠ざかる向きへ押し出される 1 歩も選ばれ続けた: docs/arena/foot_snag.md）。体重の割合は、移動の指令が求める
                    // 加速度で床反力の作用点がずれた所から出す（LeadLoad）: 止まった構えから前へは、前へ加速する分だけ前足が抜けて前足から出る。
                    // 胴をひねる間（打つ・溜める）は、胴を鉛直軸まわりに回すトルクを両足が床を押す偶力で出している: 体重の分に加えて、ひねりの度合いだけ
                    // どちらの足も床を離れられない（打ちながら軸足を持ち上げると押していた足が抜けて体が流れ、右の溜めの間に後ろ足を踏み出すと肩を引けなかった）。
                    var twist = Math.Clamp(float.IsFinite(input.Twist) ? input.Twist : 0f, -1f, 1f);
                    float Free(int foot) => 1f - (t.UnloadedFootShare
                        * Math.Clamp((foot == Lead ? load : 1f - load) + MathF.Abs(twist), 0f, 1f));
                    var progress = MathF.Max(0f, error[foot0] - Vector2.Distance(home[foot0], target));
                    var gain = progress * Free(foot0);
                    var otherGain = MathF.Max(0f, error[other] - Vector2.Distance(home[other], otherTarget)) * Free(other);
                    // 踏んだばかりの足（FollowTime の内）は、体がその上へ移ってくる体重を受け止めている: 付いていく足が踏み直しを要するうちは、
                    // 比べで踏んだばかりの足へ戻さない（交互に運ぶ。同じ足を選び続けると、スリップの間に前足だけが横へ踏み続けて構えが開ききり、体が崩れた）。
                    var following = other == _lastFoot && _sinceStep < t.FollowTime && need[foot0];
                    // 入れ替えるのは、行く向きの側の足が半歩（0.5 × StepThreshold）も構えへ近づけないときだけ（届く範囲で切られた刻み・足を交差させない制約で
                    // 構えから遠ざかる 1 歩）。そのときは体重の抜けている足と比べる。少しでも得な方へ毎歩入れ替えると、寄っては下がる間合いの合わせで
                    // 後ろ足を前足のすぐ後ろへ引き寄せ続けて構えが狭く崩れ、寄って止まった後の技（肘・かかと落とし・溜めた右）の形が変わった。
                    var enough = 0.5f * t.StepThreshold * leg;
                    swap = (otherOverreach && stride < shuffle && otherStride >= shuffle) || (!following && progress < enough && otherGain > gain);
                }
                else
                {
                    // 刻みしかできない足が重心に近いときは、その足を支えにし、構えを保って大きく運べるもう一方の足を先に出す。
                    swap = stride < shuffle && (otherOverreach || (canShiftLoad && IsLoadedSidestepFoot(input, foot0))) && otherStride >= shuffle;
                }

                if (swap)
                {
                    foot0 = other;
                    target = otherTarget;
                    targetYaw = otherYaw;
                }
            }
        }

        if (foot0 == pusher)
        {
            return; // 入れ替えで蹴っている足に戻った: 待つ
        }

        // 荷重の門: 体重の乗った足は持ち上がらない（床との摩擦）。測った荷重が抜けるまで踏み出さずに待ち、体をもう一方の足の上へ寄せる。倒れていく間は待てない。
        if (!falling && input.UnloadedShare > 0f && (foot0 == Lead ? input.LeadLoadShare : input.RearLoadShare) is { } footLoad && footLoad > input.UnloadedShare)
        {
            WaitingFoot = foot0;
            return;
        }

        var distance = Vector2.Distance(target, _ball[foot0]);
        _swinging = foot0;
        _lastFoot = foot0;
        _sinceStep = 0f;
        _from = _ball[foot0];
        _to = target;
        _fromYaw = _yaw[foot0];
        _toYaw = _fromYaw + BodyFrame.DeltaAngle(_fromYaw, targetYaw);
        _swingTime = 0f;
        _swingDuration = Lerp(t.StepTimeMin, t.StepTimeMax, Math.Clamp(distance / (t.MaxStride * leg), 0f, 1f));
        Steps++;
    }

    /// <summary>足 <paramref name="foot"/> を置き場所へ向けて 1 歩ぶん踏む先。構えの制約で動けない（ほとんど動かない）なら偽。</summary>
    private bool TryTarget(int foot, ReadOnlySpan<Vector2> home, float facingYaw, out Vector2 target, out float targetYaw)
    {
        var t = _tuning;
        // 1 歩の長さの上限は脚を腰に対して振れる幅。惰性の間に受け止めに出る足は、振っている間に腰が進む分だけ床の上では遠くへ届く
        // （床の上の長さで切ると、足が体と同じ速さでしか進めず、いつも体の後ろに着いた）。
        var carried = Overtaking ? _coast * t.StepTimeMax : Vector2.Zero;
        var goal = home[foot];
        if (Overtaking && float.IsFinite(_catchLine))
        {
            // 受け止めに出る足は、体を止められる所まで前へ置く。構えの位置のままだと、遅い惰性（0.3 m/s）では足がいつも体の真下か少し後ろに着き、
            // 足踏みしながら 11 秒で 2.5 m 流れた。
            var direction = Vector2.Normalize(_coast);
            goal += direction * MathF.Max(0f, _catchLine - Vector2.Dot(goal, direction));
        }

        var step = ClampLength(goal - _ball[foot] - carried, t.MaxStride * _legLength) + carried;
        target = KeepStance(foot, _ball[foot] + step, _ball[1 - foot], facingYaw);
        // 脚が届く範囲（1 歩の後の体の位置から）に収める。
        var hip = _reachCenter + Rotate(new Vector2(foot == Lead ? _hipOffset : -_hipOffset, 0f), _facing);
        target = hip + ClampLength(target - hip, _reach);
        targetYaw = facingYaw + StanceYaw(foot);
        return Vector2.Distance(target, _ball[foot]) >= 0.25f * t.StepThreshold * _legLength
            || MathF.Abs(BodyFrame.DeltaAngle(_yaw[foot], targetYaw)) >= 0.5f * t.YawThresholdDegrees * MathF.PI / 180f;
    }

    /// <summary>足を交差させない: 向きの座標で、左足は右足より前・左に（最小の幅の半分以上）置く。</summary>
    private Vector2 KeepStance(int foot, Vector2 target, Vector2 other, float yaw)
    {
        var local = Unrotate(target - other, yaw);
        // 前後は構えの向きのまま（左足が前の構えなら左足が右足より前、右足が前の構えなら右足が前）に保つ。
        var front = _stance.Length >= 0f ? 1f : -1f;
        var minZ = 0.25f * MathF.Abs(_stance.Length) * _legLength;
        var minX = 0.25f * _stance.Width * _legLength;
        var maxSpread = (_coasting ? _tuning.LungeSpread : _tuning.MaxSpread) * _legLength;
        var sign = foot == Lead ? 1f : -1f; // 前足から見た相手の足は右後ろ、後ろ足から見れば左前
        var along = sign * front;
        // 惰性の間に足が 1 つ着いた後の 1 歩は、歩くときと同じに、もう一方の足を前後に追い越してよい（左右の幅は保つので、脚はぶつからない）。
        var z = Overtaking ? local.Y : along * MathF.Max(along * local.Y, minZ);
        local = new Vector2(sign * MathF.Max(sign * local.X, minX), z);
        local = ClampLength(local, maxSpread);
        return other + Rotate(local, yaw);
    }

    /// <summary>
    /// 支えの点: 実際の両足の間（体重のかけ方で前後へ寄る）。踏み出している足は、宙にある間は踏み出す前の位置から
    /// 進み具合に応じて移していく（体重は着いている足に残り、体は足を追って後から動く）。
    /// </summary>
    private void UpdateSupport(FootworkInput input)
    {
        Vector2 Actual(int foot)
        {
            var planned = Pose(foot).Ball;
            var actual = (foot == Lead ? input.LeadBall : input.RearBall) ?? new Vector2(planned.X, planned.Z);
            if (foot != _swinging)
            {
                return actual;
            }

            return Vector2.Lerp(_from, actual, SwingProgress);
        }

        var share = 0.5f + (_tuning.WeightShift * _weight);
        var support = Vector2.Lerp(Actual(Rear), Actual(Lead), share);
        SupportCenter = support;
    }

    internal static Vector2 Rotate(Vector2 local, float yaw)
    {
        var (s, c) = MathF.SinCos(yaw);
        return new Vector2((local.X * c) + (local.Y * s), (-local.X * s) + (local.Y * c));
    }

    internal static Vector2 Unrotate(Vector2 world, float yaw)
    {
        var (s, c) = MathF.SinCos(yaw);
        return new Vector2((world.X * c) - (world.Y * s), (world.X * s) + (world.Y * c));
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() < 1e-12f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f);
        return Vector2.Distance(p, a + (ab * t));
    }

    private static Vector2 ClampLength(Vector2 v, float max)
    {
        var length = v.Length();
        return length > max ? v * (max / length) : v;
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}
