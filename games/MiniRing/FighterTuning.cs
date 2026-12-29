using MiniRing.Body;
using System.Numerics;
using System.Text.Json.Serialization;

namespace MiniRing;

/// <summary>
/// ファイター（アクティブラグドール）の調整値。直書きの長さ・時間・力・エネルギーは人の大きさの単位（2026-11-20 に人形の単位から相似で換算: docs/plans/REAL_SCALE_PLAN.md §2.1）。
/// <para>
/// 体を保つ力は「骨盤ホバー PD + 直立 PD + 水平速度 P」（Unity 版 Triage の ActiveRagdollMotor 方式）。
/// ゲインは加速度単位（1/s², 1/s）で持ち、実行時に質量・慣性を掛けて力積にする — 体格を変えても挙動が保たれる。
/// 関節は Bepu の AngularServo / TwistServo（Hz・減衰比・力上限＝バネ・ダンパ）で駆動する。
/// Bepu の SpringSettings は換算質量に対して定義される（Aigis anti-pattern A12）ので、Unity の N/m 値は移植しない。
/// </para>
/// </summary>
public sealed record FighterTuning
{
    public BodyBuild Build { get; init; } = BodyBuild.Standard;
    /// <summary>見えない所を記憶・音で補う時定数 [s]。通常の反応 0.2 s より十分遅い。</summary>
    public const float VisionLagSeconds = 0.755f;
    /// <summary>視覚を失った方向の位置の振れ幅 [腕の長さ]。</summary>
    public const float VisionNoiseReach = 0.35f;
    /// <summary>Aigis の既定体格（約 1.7m）に対する縮尺。1 = 実物大（2026-11-20 まで 0.355 ≒ 60 cm の人形。表示は <see cref="DisplaySpace"/> で人形の大きさに縮める）。</summary>
    public float Scale { get; init; } = 1f;

    /// <summary>既定質量（約 67.6kg）への倍率。1 = 実物（2026-11-20 まで 0.1 ≒ 6.8 kg の人形）。</summary>
    public float MassScale { get; init; } = 1f;

    /// <summary>
    /// 頭の大きさの倍率（基準の体 <see cref="StandardHalfExtents"/> の頭に対して。調べ物用、既定は 1）。
    /// 2026-11-27 まで Aigis の既定の体に掛ける 0.8（身長が頭 7.5 個分）だった。今は基準の体の頭が身長の 0.13（実物の比）。
    /// </summary>
    public float HeadScale { get; init; } = 1f;

    /// <summary>腕の長さ方向の倍率（基準の体 <see cref="StandardHalfExtents"/> の腕に対して。調べ物用、既定は 1。2026-11-27 まで Aigis の既定の腕に掛ける 1.18）。</summary>
    public float ArmLengthScale { get; init; } = 1f;

    /// <summary>
    /// 基準の体（比 1・<see cref="Scale"/> 1）の部位の箱の半分の寸法 [m]（2026-11-27、docs/plans/BASE_BODY_PLAN.md §2）: 身長 175 cm・体重 ≈ 75 kg（BMI 24.5）の
    /// 実物のボクサーの比。長さは人体計測の平均（成人男性、身長に対する比: 頭 0.13・膝の高さ 0.28・股関節の高さ 0.52・上腕 0.19・前腕 0.15・足 0.15）、
    /// 太さ（X・Z）は、ボクセルで実測した部位の質量（<see cref="Masses"/>）が実物の質量の配分（de Leva 1996: 頭 ≈ 6%・胴 ≈ 44%・上腕 2.7%・前腕 1.6%・
    /// もも 14%・すね 4.3%・足 1.4%）に近くなる値（ローポリの形は箱の 5〜6 割を埋める）。肩の半幅 0.20 m（肩幅 ≈ 0.23 × 身長）・胴の厚み 0.245・腰の幅 0.344。
    /// 2026-11-27: 体の中身を CT の体（boxer.vox）に戻したとき、生成の体より骨が細く（胴・もも）体重が 71.6 kg になったので、胴・骨盤・もも・すねの太さを
    /// 格子のセルの数が変わらない範囲で太くして（胴の幅 2.6 %・厚み 4.5 %、骨盤の幅 1.2 %・厚み 4.5 %、もも 1.8 %・0.7 %、すね 7.3 %・2.3 %） 75 kg に戻した（BASE_BODY_PLAN §8.9）。
    /// 足の長さ 27 cm はかかと側とつま先の和（つま先は <see cref="FootGeometry.ToeShare"/>）。
    /// 2026-11-27 までは Aigis の既定の体（<see cref="HumanoidRagdoll.HalfExtents.Default"/>）に頭 × 0.8・腕の長さ × 1.18 を掛けた 145 cm の体で、
    /// 質量は部位の体積の比から別に出していた（BMI 32 相当の太さ）。
    /// </summary>
    public static HumanoidRagdoll.HalfExtents StandardHalfExtents { get; } = new(
        Pelvis: new Vector3(0.172f, 0.10f, 0.1223f),
        Chest: new Vector3(0.20f, 0.24125f, 0.1223f),
        Head: new Vector3(0.08f, 0.11375f, 0.10f),
        UpperArm: new Vector3(0.178f, 0.0525f, 0.0525f),
        Forearm: new Vector3(0.1425f, 0.045f, 0.045f),
        Thigh: new Vector3(0.1018f, 0.23f, 0.1088f),
        Shin: new Vector3(0.059f, 0.225f, 0.0665f),
        Foot: new Vector3(0.05f, 0.04f, 0.135f));

    /// <summary>
    /// 関節をまたぐ肉が引かれて裂けるまでに、引きが続く時間 [s]（体の版 142、<see cref="Fighter.FindTornJoints"/>）。関節の拘束が 1 歩（1/240 秒）だけ
    /// 出す衝撃の力は、肉を裂く応力ではなく接触の数値的なはね返りの混じった尖りで、健康な肘（保持力 500〜1700 N）でも一歩だけ保持力を越えた
    /// （2 つの VFC 試合 8 種 × 3 組の測定: 引き ÷ 保持力の 99.99 パーセンタイル 0.4〜0.7、最大 1.3〜3.3。尖りを引きとして数えると健康な腕が落ちた）。
    /// 引きを、この時間の一次の遅れ（指数平均）に通してから保持力と比べる: 尖りは薄まり、引きずられ続ける（杖や棍棒に捕まれた腕）引きだけが残る。
    /// 組織が裂けるのは力を受けた時間の積み重ねで、数ミリ秒の尖りでは裂けない（実物の肉・腱の裂けは、荷重の立ち上がりが 10 ms の桁より速いと強さが上がる）。
    /// 値 0.02 は 5 歩分で、拘束の 1 歩の尖り（3 倍まで）を保持力の 6〜7 割へ薄める最小の長さ。
    /// </summary>
    public float JointLoadSeconds { get; init; } = 0.02f;

    /// <summary>
    /// 関節の重なり代 [m]: 子の部位の箱が、関節から親の側へはみ出す長さ。Aigis の既定（3cm）は 1.7m の体用で、60cm の体では
    /// 前腕が肘から後ろへ 3cm（前腕の 1/4）飛び出していた。体の縮尺に合わせる。
    /// </summary>
    [JsonIgnore]
    public float JointOverlap => HumanoidRagdoll.Overlap * Scale;

    /// <summary>足首から足の中心までの前へのずれを決める値 [m]（Aigis の既定 5cm は 1.7m の体用。そのままでは、かかとが足首から後ろへ 5cm 飛び出していた）。</summary>
    [JsonIgnore]
    public float FootForwardOffset => Build.Plan.FootPivotAtFootLength ? HalfExtents.Foot.Z : HumanoidRagdoll.FootForwardOffset * Scale;

    internal Vector3 CoxaHalf => BodyBuild.CoxaHalf(HalfExtents.Pelvis);

    internal float CoxaMass
    {
        get
        {
            var root = CoxaHalf;
            var thigh = HalfExtents.Thigh;
            return Masses.Thigh * (root.X * root.Y * root.Z) / (thigh.X * thigh.Y * thigh.Z);
        }
    }
    public float GloveRadius { get; init; } = 0.0676f;

    // ── 体幹（加速度単位）
    public float StandHeightRatio { get; init; } = 0.97f;

    /// <summary>
    /// 足を前後に開いて脚が届かないとき、腰を下げてよい下限（立つ高さに対する割合）。0.85 はボクサーの構え（膝を曲げて腰を落とす）。1 に近いほど、歩いても腰が落ちず、
    /// 届かない後ろ足は離れるのが早い（会場の NPC の歩き、<see cref="Crowd.CrowdBody"/>）。
    /// </summary>
    public float StandHeightFloor { get; init; } = 0.85f;

    public float HoverKp { get; init; } = 35.5f;
    public float HoverKd { get; init; } = 8.34f;
    public float MaxHoverAccel { get; init; } = 2.2f * 9.81f;

    /// <summary>
    /// 脚が床を押して体を持ち上げられる力の上限（自分の体重の倍、脚の力 1 のとき）。人はしゃがんだ姿勢から体重の 2〜3 倍を押し上げる
    /// （人を背負って立ち上がれる）。腰を持ち上げる力の上限は、これと <see cref="MaxHoverAccel"/> の大きい方（docs/GRAPPLING.md §13）。
    /// </summary>
    public float LegLiftCapacity { get; init; } = 2.5f;

    /// <summary>
    /// 脚の力を抜く（腰を重力で落とす）のに使う、目標が今の腰より低い量の幅 [m]。目標が <see cref="DropReleaseDeadband"/> より低くなってからこの幅で
    /// 0 → 1 に連続に効く（段階ではない）。人の大きさの体で、ダッキングの腰の沈み（5〜10 cm）が全部効く幅。
    /// </summary>
    public float DropReleaseDepth { get; init; } = 0.0563f;
    /// <summary>目標の低さがこれ以下なら脚は力を抜かない [m]（立っている間の腰の揺れ・歩く上下動で緩めない）。</summary>
    public float DropReleaseDeadband { get; init; } = 0.0338f;
    /// <summary>力を抜いて腰を落とすとき、落ちる速さへのブレーキ（<see cref="HoverKd"/>）が残る割合。重力に任せて速く沈み、目標に近づくほどブレーキが戻って止まる。</summary>
    public float DropBrakeKeep { get; init; } = 0.15f;
    /// <summary>股・腹の筋肉が腰を下へ引く加速度の上限 [m/s²]。重力（9.8）だけでは 0.34 秒に 56 cm 落ちるのが上限で、膝を折って頭を落とす速さに足りないぶん。</summary>
    public float DropPull { get; init; } = 0.8f * 9.81f;
    public float UprightKp { get; init; } = 213f;
    public float UprightKd { get; init; } = 23.8f;
    public float MaxUprightAccel { get; init; } = 532.5f; // 上体を起こす角加速度の上限 [rad/s²]

    /// <summary>
    /// 胴の回旋筋（腹斜筋・多裂筋・回旋筋群）が出せる最大トルク [N·m]（TorqueScale 倍する前）。胸と腰を、向きの目標（両手の位置から決めるひねり）へ
    /// 鉛直軸のまわりで回すバネの強さを決める: バネ定数 Kp = これ / (胸の鉛直軸まわりの慣性 × <see cref="MaxTorsoTwistRadians"/>)（ひねりの可動域の端でちょうど
    /// この力）、減衰は <see cref="UprightKd"/> と同じ減衰比（<c>2ζ√Kp</c>）、角加速度の上限はこの力 / その部位の慣性。傾き（前後・左右）は<see cref="UprightKp"/>・<see cref="UprightKd"/>・<see cref="MaxUprightAccel"/> に筋の材質の断面あたりの力（<see cref="Voxels.TissuePhysiology.MuscleStress"/>、人は 1）を掛けた値（減衰は同じ減衰比で √ 倍。2026-11-26、物理 104）。
    /// 70 N·m は、人の体幹の回旋の静的な最大トルク 70〜120 N·m の下の端（成人、Mayer 1984 ほか。パンチの動作の動的な値は 150〜250 N·m 級でさらに大きいので、
    /// 控えめな側を採った）。PhysicsVersion 67 までは、傾きと同じバネ（Kp = 213 /s²）を鉛直軸にも使っていて、胸の慣性 0.217 kg·m² × 213 × 可動域 0.611 rad = 28 N·m
    /// （人の約 1/4〜1/5）しか出ず、胸の回旋は 2 rad/s（人 8〜12）にとどまった。測った値（docs/plans/DRIVE_DOE_ANALYSIS.md、docs/arena/drive/doe_trunk_grid.csv、基準の点）:
    /// 28 → 60 → 90 → 120 N·m（先行 1）で拳の最高速 4.70 → 4.90 → 4.99 → 4.97 m/s、胸の最大角速度 3.4 → 4.7 → 5.4 → 5.9 rad/s。90 N·m 以上は効きが飽和し、
    /// 80・90・120 N·m では、距離の差を 0.02 の余裕で測る試合のテスト（BuildReadTests.SameStyle_LongArms…）か、触れるだけの肘が当たるかどうかの縁のテスト
    /// （ElbowContactTests.AFasterElbow…）のどちらかが外れる（70・60 N·m は両方通る。縁の値に敏感な測り方で、物理の誤りではない）。
    /// </summary>
    public float TrunkRotatorTorque { get; init; } = 120f * StandardBodyStrength.Trunk;

    /// <summary>腰の回旋筋のトルク上限 [N·m]。null なら胸と同じ値を使う。150 N·m で最大溜めの腰の角速度 3.67 rad/s（前の 145 cm の体での測り。2026-11-27 から基準の体の置き直し × 1.52 で 228 N·m）。</summary>
    public float? PelvisRotatorTorque { get; init; } = 150f * StandardBodyStrength.Trunk;

    /// <summary>
    /// 胴のひねりの目標が動く速さ（角速度）を、回すバネの速度の目標に入れる割合（0 = 位置のバネだけ、1 = 目標の速さへそのまま合わせる）。
    /// 拳を引く PD（<see cref="HandKd"/>）が目標の速度を先行に使うのと同じ構成（一つの現象には一つのモデル）: 位置のバネだけだと、減衰が
    /// 目標への追いつきを Kp·誤差 / Kd に抑え、動く目標に遅れて追う。倍率ではなく、1 = 目標の動きと同じ速さで回そうとする。
    /// </summary>
    public float TrunkTwistFeedForward { get; init; } = 1f;

    /// <summary>腰から胸へひねりの指令が移る時定数 [s]。腰の解放後も胸に逆回転の溜めが残る。</summary>
    public float ChestTwistResponseSeconds { get; init; } = 0.012f;

    /// <summary>
    /// 胴のひねりの目標の速さの上限 [rad/s]（先行の飽和）。人の体幹の回旋の角速度の最高は、パンチ・投げで 15 rad/s ほど（骨盤 8〜12、胸 12〜15）。
    /// 目標が飛んだ（指令が一歩で変わった）ときの先行の暴れを抑える。
    /// </summary>
    public float TrunkTwistMaxRate { get; init; } = 15f;
    public float TurnSpeedRadians { get; init; } = 3.744f; // 向きを変える角速度の上限 [rad/s]（人形の単位の 2π × 0.596）

    // ── 移動・脚
    public float WalkSpeed { get; init; } = 0.923f;
    public float MoveGain { get; init; } = 5.96f;
    public float MaxMoveAccel { get; init; } = 6f;
    public float StrideLength { get; init; } = 0.451f;
    public float NeutralHipRadians { get; init; } = -8f * MathF.PI / 180f;
    public float NeutralKneeRadians { get; init; } = 14f * MathF.PI / 180f;
    public float GaitHipSwingRadians { get; init; } = 30f * MathF.PI / 180f;
    public float GaitKneeLiftRadians { get; init; } = 40f * MathF.PI / 180f;
    /// <summary>脚のサーボの固有振動数 [Hz]。足の運びで、踏み出した足を 0.17〜0.34 秒で置き場所まで運び切れる速さ（以前の歩行は 12、人形の単位）。</summary>
    public float LegServoHz { get; init; } = 11.92f;

    /// <summary>股・膝・足首のサーボが出せる最大トルク（TorqueScale 倍する前）。足を置き場所へ運び切れる強さ（以前は 120 / 100 / 100）。</summary>
    public float HipMaxTorque { get; init; } = 360f * StandardBodyStrength.Hip;
    public float KneeMaxTorque { get; init; } = 300f * StandardBodyStrength.Knee;
    public float AnkleMaxTorque { get; init; } = 900f * StandardBodyStrength.Ankle;
    /// <summary>首（頭と胴をつなぐバネ）の固有振動数 [Hz]。低いほど打たれた頭が大きく揺れる。</summary>
    public float NeckServoHz { get; init; } = 5.36f;

    /// <summary>足の運び（足の置き場所のモデル。<see cref="MiniRing.Footwork"/>）。</summary>
    public FootworkTuning Footwork { get; init; } = new();

    /// <summary>多足（六足・八足: <see cref="BodyBuild.ExtraLegPairs"/> が 1 以上）の足の運び（結合した位相振動子。<see cref="CpgGait"/>）。足の運び <see cref="Footwork"/> の代わりに使う。</summary>
    public CpgGaitTuning Cpg { get; init; } = new();

    /// <summary>つま先の蝶番のサーボの強さ（TorqueScale 倍する前）。</summary>
    public float ToeMaxTorque { get; init; } = 20f * StandardBodyStrength.Toe;

    /// <summary>
    /// つま先の蝶番の可動域の止め（上 25°・下 −60°）のバネの固さ [Hz]。つま先は軽い（足の 4 割）ので、止めが既定の 15 Hz では、
    /// 蹴りで足が振られる遠心の力に負けて止めを越えて 62° まで振れ、跳ね返って揺れた（ToeBounceProbe）。止めは足の指の骨と腱が伸びきる所なので固い。
    /// 60 Hz（人形の単位。人の大きさで 35.75 Hz）は 240 Hz の歩みで安定に解ける上限の側（歩みの 1/4）。可動域の中でつま先を戻すサーボは脚と同じ LegServoHz のまま
    /// （サーボまで 60 Hz にすると、足が 1 枚の固い板のようになって立ち方・倒れ方が変わった: 立つ・起き上がる・リングの縁から落ちるテストが外れた）。
    /// </summary>
    public float ToeStopHz { get; init; } = 35.75f;

    /// <summary>首のバネの減衰比。殴られて持っていかれた頭が、揺れ返さずに戻る（打たれていないときもぐらつかない）。体の版 110 で 0.7 → 1（臨界）: 背骨と肩を固くすると、
    /// 柔らかい背骨が頭の揺れ返しを吸っていた分が無くなり、横から叩いた頭が胸に対して 0.29 rad 振れた後 0.07・0.06 rad 揺れ返した（0.7 の 2 次の系の行き過ぎ 5 % より大きい:
    /// 胸も一緒に揺れ返す）。「揺れ返さずに戻る」は臨界の減衰で、揺れ返しは 0.01 rad（HipVariantProbe.HeadSnap）。打撃の脳しんとうの式（Bracing）は減衰比を使わない。</summary>
    public float NeckDampingRatio { get; init; } = 1f;

    /// <summary>首のバネが出せる最大トルク（TorqueScale 倍する前）。</summary>
    public float NeckMaxTorque { get; init; } = 60f * StandardBodyStrength.Neck;

    /// <summary>折れた首の、胴に残った側の破片を胴に固定するサーボの最大トルク（TorqueScale 倍する前）。固定の役で、動かす筋ではない（首の筋は折れたとき外れる）。胴の側の首の根は動かない。</summary>
    public float NeckWeldTorque { get; init; } = 500f;

    // ── 腕（サーボ + 拳への PD 力）
    public float ArmServoHz { get; init; } = 8.94f;
    public float ArmServoMaxSpeed { get; init; } = 23.83f;

    /// <summary>腕の筋（肩・肘・手首のサーボ）が回せる角速度の上限 [rad/s]: <see cref="ArmServoMaxSpeed"/> × 筋の材質の縮む速さ（<see cref="Voxels.TissuePhysiology.MuscleSpeed"/>、人は 1）。</summary>
    [JsonIgnore]
    public float ArmMuscleSpeed => ArmServoMaxSpeed * Tissue.MuscleSpeed;
    public float HandKp { get; init; } = 390.5f; // 目標 → 拳のバネ [1/s²]（約 3.1Hz）。固いほどきびきび追う
    public float HandKd { get; init; } = 31.6f; // 減衰比 ≒ 0.8（行き過ぎずに止まる）
    /// <summary>
    /// 体の動きを拳へ移すとき（<see cref="HandCommand.Spring"/>）、体幹の運動エネルギーが拳へ抜ける時定数 [s]。バネが伸びて戻るまでの速さ。
    /// </summary>
    public float BodyToFistTime { get; init; } = 0.0671f;

    /// <summary>体幹から抜けた運動エネルギーのうち、拳の速さになる割合（残りは筋肉と床で失われる）。</summary>
    public float BodyToFistEfficiency { get; init; } = 0.5f;

    /// <summary>拳の目標の先走り（体の動きから移った運動量）を体へ戻すバネの固有振動数 [Hz] と減衰比。低いほど先まで走る。</summary>
    public float LeadSpringHz { get; init; } = 1.787f;
    public float LeadSpringDamping { get; init; } = 0.4f;

    /// <summary>拳を出していく間（<see cref="HandCommand.Spring"/>）に、拳を目標へ引くバネに残す減衰の割合（減衰比 0.8 → 約 0.25）。目標の手前でブレーキをかけない。</summary>
    public float LooseHandDamping { get; init; } = 0.3f;
    public float MaxHandForce { get; init; } = 350f;

    /// <summary>
    /// 拳を引く指令（PD）の目標を肩から腕の長さの球の中へ縮めてから使うか。既定の false が試合の体（PhysicsVersion 65）: 指令はボットの置いた
    /// 点へ向け、届かない点を狙えば全力の指令になる（腕の形 = 肩・肘のサーボの IK はいつも届く範囲で解く）。true は前の体（PhysicsVersion 60、punch-path まで）を
    /// 測るための反事実（punchlab の <c>--clamp true</c>）。試合には使わない。
    /// </summary>
    public bool ClampHandTarget { get; init; }

    /// <summary>
    /// 拳を押す力のうち体に反作用の無い分（腕の筋力の反作用の半分を胸へ返さない近道・脚と腰から借りる分）が全部効く、力の向きの肩に対する
    /// 拳の速さ [m/s]。0 から smoothstep で上がる。止まった腕（伸びきった・押し付けた）の力は内力として全部を胸へ返す（届かない目標を
    /// 狙い続ける腕が体を前へ運ばない: ArmMuscleTests）。0.84 m/s は打撃の鋭さの始まり（PunchMechanics.SharpnessSpeedLow 0.587）と
    /// 終わり（1.343）の間の値で、測った値ではない近道（docs/DEBT.md「拳を引く筋肉」）。
    /// </summary>
    public float BodyBorrowSpeed { get; init; } = 0.839f;

    // ── 拳を引く筋肉（Hill 型、ArmMuscle。docs/BOXING.md「拳を引く筋肉」）
    // 時間と速さは人の値のまま（実物大。2026-11-20 まで人形の大きさの相似則で縮めていた: 時間 √0.355 = 0.596 倍・速さ 0.596 倍、
    // docs/SWORD_MOTION.md §5）。力の大きさは MaxHandForce（筋の断面 ∝ 大きさ²、BodyBuild.SectionRatio）。

    /// <summary>
    /// 筋肉の活性化の立ち上がりの時定数 [s]。人の筋は興奮から 10〜20 ms（Zajac 1989、Thelen 2003 は 15 ms）。
    /// </summary>
    public float MuscleActivationTime { get; init; } = 0.0151f;

    /// <summary>
    /// 筋肉の活性化の緩みの時定数 [s]。人の筋は 40〜80 ms（Thelen 2003 は 50 ms、Winters 1995 は 40〜60 ms）。60 ms。
    /// 全力で出していた主動筋がすぐには抜けない（打ち抜ける）、止める筋が遅れて効く、の元。
    /// </summary>
    public float MuscleDeactivationTime { get; init; } = 0.0604f;

    /// <summary>
    /// 肘の筋が力を出せなくなる肘の角速度 [rad/s]（Hill の最大の縮む速さを関節の角速度に直した値）。人の肘の伸筋・屈筋の線維 6〜9 cm ×
    /// 最大の縮む速さ 10 線維長/s（OpenSim の既定）÷ てこ 2 cm ≒ 40 rad/s（肘 90° の腕で、
    /// 拳を肩から押し出す速さ 0.21 m × 40 = 8.4 m/s。人形の単位では 67 rad/s・5.0 m/s だった）。
    /// </summary>
    public float ElbowMuscleMaxSpeed { get; init; } = 39.9f;

    /// <summary>
    /// 肩の筋（大胸筋・三角筋）が力を出せなくなる肩の角速度 [rad/s]。線維 12〜18 cm × 10 線維長/s ÷ てこ 4 cm ≒ 40 rad/s（肘と同じ）。
    /// てこ（肩から拳の距離、肘 90° で 0.42 m）が肘より長いので、拳を横・上下へ振る速さの上限は 16.6 m/s（フック・武器の振り）。
    /// </summary>
    public float ShoulderMuscleMaxSpeed { get; init; } = 39.9f;

    /// <summary>Hill の式の曲がり a/F0（速筋の多い腕の筋で 0.2〜0.3: Hill 1938、Winters 1990）。</summary>
    public float HandMuscleCurvature { get; init; } = 0.25f;

    /// <summary>伸ばされながら出せる力の上限（等尺の何倍か）。人の筋で 1.3〜1.8（Katz 1939、Joyce 1969）。中ほどの 1.5。</summary>
    public float HandMuscleEccentricMax { get; init; } = 1.5f;

    /// <summary>伸ばされる側の力の、速さ 0 での傾きが縮む側の何倍か（Katz 1939 で 2〜6 倍）。急すぎると歩ごとに振れるので小さい側の 2。</summary>
    public float HandMuscleEccentricSlope { get; init; } = 2f;

    /// <summary>
    /// 肘のトルクが最大になる肘の角度 [rad]（0 = 伸びきり）。曲げ・伸ばしとも 80〜100°（Kulig 1984、Murray 1995）の 90°。
    /// 拳を引く筋肉の「構え」（最大の力・最大の縮む速さを測る姿勢）もこの角度。
    /// </summary>
    public float ElbowPeakRadians { get; init; } = MathF.PI / 2f;

    /// <summary>肘の曲げきりの角度 [rad]（肘のサーボの上限 140° と関節の 145°）。</summary>
    public float ElbowFlexLimitRadians { get; init; } = 145f * MathF.PI / 180f;

    /// <summary>
    /// 伸びきり・曲げきりでの肘のトルクの、最大に対する割合。伸ばすトルクは伸びきりの近くで最大の 5〜6 割、曲げるトルクは曲げきりで
    /// 5 割前後（Kulig 1984、Murray 1995）。
    /// </summary>
    public float ElbowEndTorque { get; init; } = 0.5f;

    /// <summary>
    /// 肘のてこ（肩から拳の距離が肘の角度で変わる割合 L1 L2 sin θ / r）を数える角度の下限 [rad]。伸びきり（θ → 0）でてこは 0 になり、
    /// 拳を肩から押し出す力は無限、要る肘の角速度も無限になる（特異姿勢）。そこから先は骨と靭帯（肘の止まり）が受け持つので、
    /// 筋のてこは 10° で頭打ちにする（構えのてこの約 1/8: 伸びきりの近くで外へ動く拳は、肘の角速度が 8 倍要るので速さの関係で力が抜ける）。
    /// 力の側は構えの力で頭打ち（ArmMuscle.Leverage）。
    /// </summary>
    public float ElbowMinLeverRadians { get; init; } = 10f * MathF.PI / 180f;

    /// <summary>手首の筋肉（手にはめた物: グローブ・素手の拳・トンファー・盾を、向きの目標へ回すサーボ）の固さ [Hz]。握った武器は <see cref="GripWristServoHz"/>。</summary>
    public float WristServoHz { get; init; } = 8.94f;

    /// <summary>
    /// 肩のサーボ（腕の形を作る関節の筋）が出せる最大トルク [N·m]（TorqueScale 倍する前。体格・肉の残りの倍率は <c>Arm.SetStrength</c> が掛ける）。
    /// 人の肩の等尺性の最大: 屈曲 55〜70・伸展 80〜100・外転 50〜65 N·m（成人男性。Stobbe 1982、Kulig 1984 の総説、Harbo 2012 の基準値）。1 つのサーボで向きを分けないので、
    /// 弱い向きの屈曲・外転に合わせた 60。2026-11-25 まで 40（実物大へ移す前の値のまま。docs/plans/FORM_DECAY_STUDY.md: 武器を実物の重さにすると、構えた刃が垂れた）。
    /// 拳を目標へ引く力（<see cref="MaxHandForce"/>）は別にある。
    /// </summary>
    /// 2026-11-27: 基準の体を 175 cm へ移したとき、前の人形の体の質量 × てこに対する比を保つ置き直し（<see cref="StandardBodyStrength"/>）を掛けた（63 N·m。文献の値の幅の中）。
    public float ShoulderMaxTorque { get; init; } = 60f * StandardBodyStrength.Shoulder;

    /// <summary>
    /// 肘のサーボが出せる最大トルク [N·m]（TorqueScale 倍する前）。人の肘の等尺性の最大: 屈曲 60〜75・伸展 40〜50 N·m（成人男性、肘 90°。Kulig 1984、
    /// Murray 1995）。1 つのサーボで曲げ・伸ばしを分けないので間の 50。2026-11-25 まで 30（同上）。
    /// </summary>
    /// 2026-11-27: 基準の体の置き直し（<see cref="StandardBodyStrength"/>）を掛けて 48 N·m。
    public float ElbowMaxTorque { get; init; } = 50f * StandardBodyStrength.Elbow;

    /// <summary>手にはめた物を回す最大トルク（TorqueScale 倍する前。人の手首の伸展の最大 7〜10 N·m の上の方）。握った武器は <see cref="GripWristMaxTorque"/>。</summary>
    public float WristMaxTorque { get; init; } = 10f;

    /// <summary>手にはめた物の手首のサーボの減衰比（1 = 臨界減衰）。握った武器は <see cref="GripWristDampingRatio"/>。</summary>
    public float WristDampingRatio { get; init; } = 1f;

    /// <summary>
    /// 両手で持つ武器（刀・ロングソード・バット…）を 1 本の手だけで支えるとき（<see cref="OneHandWristShare"/> の割合が掛かるとき）の、武器を向きの目標へ回す手首の固さ [Hz]。柄を握り込むと前腕の
    /// 屈筋と伸筋が一緒に縮んで手首が固まる（はめた物の <see cref="WristServoHz"/> より固い）。両手で持つ間（添えに行っている間も）は
    /// <see cref="WristServoHz"/>: 向きは 2 つの拳の偶力が決め、両手と武器の閉じた輪の中で固い手首どうしが押し合うと体が滑った（SlideTests 26.8 cm）。
    /// 片手の武器（片手剣・こんぼう）も今まで通り: 固めると片手剣と盾の守り手の守りが崩れた（ShieldTests）。片手剣を片手で 20° 上げて前へ向けると
    /// 16° 垂れるのは残る（VrOneHandSwordProbe.OneHandedIronSwordWithTheOldWrist。25 Hz にすると切っ先が暴れたので別に調べる）。サーボのバネは前腕と武器の間の実効の慣性に対する値なので、前腕が軽いと刀の重さに負けて垂れる:
    /// 8.94 では片手の刀（√(1/3) 倍の 5.2 Hz）が狙いから 22° 垂れ、切っ先が 15 mm 揺れた。25 で片手 2.7°、向きを 40° 変えて 0.31 s で 5° 以内（前は 2 秒でも入らない。周期 1 秒・±1.5° の体ごとのゆっくりした揺れは残る。2026-11-25、ユーザーの指摘
    /// 「片手で剣を持つと狙った所に保持できない・切っ先がビヨンビヨン震える」。<c>VrOneHandSwordProbe</c>: 右手だけで刀を持ち、20° 上げて前へ向けた
    /// コントローラを止めた 1 秒）。
    /// </summary>
    public float GripWristServoHz { get; init; } = 25f;

    /// <summary>
    /// 柄を握り込んだ手首の、両手の握り全体のトルクの上限（TorqueScale 倍する前）。手ごとには割合を掛ける: 1 本で支えれば <see cref="OneHandWristShare"/> の 1/3 で
    /// 6.7 N·m、両手の間は <see cref="TwoHandWristShare"/> の半分ずつ 10 N·m（人の手首の屈曲の最大 10〜15 N·m の内）。2026-11-25 に 30 も試した
    /// （docs/plans/FORM_DECAY_STUDY.md §9）: 実物の重さの刀を VR で片手に持って向きを 40° 変えると、止めた後の振れ戻りが 16.7° → 19.8° に増え、刃の追従は
    /// 良くならなかった（剣の型の刃筋 33.7 対 34.3°）。経緯: 10 では向きを変えるたびに頭打ちになって揺れが残った（10 → 20 で切っ先の揺れ 8 → 4 mm）。
    /// 2026-12-19（体の版 150）: 20 → 30。刀の斬り込みの 73 %（256/346。bladecut --mode audit、4 組 × 8 種 × 60 秒、tower32）は刃の面から 20° 以上ずれて当たり、
    /// 原因は目標の向きではなく「体が目標の向きに届かない」ことだった（docs/BLADE_CUT_STUDY.md §9.7）。手首の止め（回内外 ±80 → 110・130・両側 120）・
    /// 柄の斜め（35 → 25・15°）・肩の回旋の内の可動域（45 → 70°）・置く向きの範囲（0.8 → 0.5）・固さ（25 → 40 Hz）はどれも 69〜78 %（揺れの中）で、
    /// トルクの上限だけが効いた: 30 N·m で 59 %（傾き中央値 36 → 28°）・40 で 57 %（24°）・50 で 60 %・固さも 40 にした 40/40 で 52 %・60/60 で 58 %。
    /// 頭打ちの 20 N·m（両手の間は手ごとに 10）では、実物の重さの刀を最速で振る間（刃の向きを変える角加速度が要る振りかぶりの頂から打ちの間）にトルクが足りず向きが遅れていた。
    /// 30 は手ごとに 15 N·m（両手の間）・1 本で支えれば 10 N·m で、人の手首の屈曲の最大（10〜15 N·m）の中。40 以上は人の値の外なので、効きが同じ 30 で止めた。
    /// </summary>
    public float GripWristMaxTorque { get; init; } = 30f;

    /// <summary>
    /// 柄を握り込んだ手首のサーボの減衰比。前腕と武器は肩・肘のバネの先で一緒に揺れるので、臨界より強く減衰させて揺れを吸う
    /// （1 → 3 で向きを 40° 変えた後の狙いのずれの振れ 4.4° → 1.5°、両手で持つのを分ける前の測り）。2026-11-25 に 2 も試した（docs/plans/FORM_DECAY_STUDY.md）が、
    /// 手首を付けたときに両手の割合を掛ける直しの後は 3 で VR の胴をひねった刀の構えの流れが 18 cm（2 では 28 cm）。流れは減衰・固さに対して滑らかでない（WristSlideProbe）。
    /// </summary>
    public float GripWristDampingRatio { get; init; } = 3f;

    /// <summary>
    /// 両手で握っていた武器を片手で持つことになったときの、手首の角度のバネ（固さとトルク）の割合。両手の握りは、2 本の手首に加えて、
    /// 2 つの拳が握りの別々の所を押し引きする偶力で武器を支える。片手ではそれが手首 1 本になるので、1/3 にする（ユーザーの指定）。
    /// </summary>
    public float OneHandWristShare { get; init; } = 1f / 3f;

    /// <summary>
    /// 両手で同じ柄を握り込んでいる間の、手ごとの手首のバネの割合（固さとトルク。周波数は √割合 倍）。握り込んだ手首（<see cref="GripWristServoHz"/>・
    /// <see cref="GripWristMaxTorque"/>）を両手の握り全体の値とし、2 本の手首で半分ずつ持つ（25 Hz → 17.7 Hz、20 → 10 N·m ずつ）。2026-11-25 まではここを
    /// はめる物の手首（8.94 Hz・10 N·m）にしていて、刀の刃の向きが打ちの間に遅れた（docs/plans/FORM_DECAY_STUDY.md）。割合 1 ずつ（25 Hz を両手とも）では、
    /// 両手と武器の閉じた輪の中で固い手首どうしが押し合い、胴をひねった構えで体が 30 cm 滑った（SlideTests）。
    /// </summary>
    public float TwoHandWristShare { get; init; } = 0.5f;

    /// <summary>
    /// 切っ先を目標へ合わせる手首の PD の固有振動数 [Hz]（<c>Fighter.DriveBladeTip</c>。0 で使わない）。切っ先の目標は手の目標の位置と武器の向きの目標から出す。
    /// 手首のサーボ（向きのバネ、前腕に対する回りで減衰）に足して、切っ先のワールドの速さで減衰させ、腕と刀が一緒に振れるのを抑える。2 Hz・減衰 1.5（docs/plans/FORM_DECAY_STUDY.md §10）: VR で片手に持った実物の重さの刀の振れ戻り 16.7 → 5.0°・垂れ 5.7 → 2.8°。4 Hz では片手剣の横払いが構えた相手に届く間合いの幅が狭くなった（ShieldTests）。
    /// </summary>
    public float BladeTipHz { get; init; } = 2f;

    /// <summary>
    /// 切っ先の PD の減衰比（臨界 = 1）。バネの項も要る: 減衰だけ（手首のサーボの向きのバネに任せる）では、VR で片手に持った刀が向きを変えた後 2 秒たっても
    /// 5° 以内に入らなかった（§10）。
    /// </summary>
    public float BladeTipDampingRatio { get; init; } = 1.5f;

    /// <summary>
    /// 両手で握った棒の握りの点を棒に沿って動かす速さの上限 [m/s]（<see cref="Fighter"/> の握りの矛盾の解消）。両手の拳の目標の距離と
    /// 握りの間隔のずれを、棒の中心に近い方の手が滑って詰める。棒術の持ち替えで手が棒の上を滑る速さの下の方: 握りの間隔
    /// 31 cm のずれは 0.12 秒で詰まる。摩擦の上限から出した値ではなく、握ったまま滑る近道（CLAUDE.md §8）。
    /// </summary>
    public float GripSlideSpeed { get; init; } = 2.52f;

    /// <summary>
    /// 柄を握り締める力 [N]（指と掌が柄を挟む力。成人男性の握力計の最大 45〜50 kgf の中ほど）。柄の軸まわりに手が伝えられるトルクの上限は、挟む 2 つの面の摩擦 =
    /// <see cref="GripRollFriction"/> × 2 × これ × 柄の半径（六尺棒 r 16.9 mm で 6.8 N·m。人が太さ 3〜4 cm の丸い柄をひねる最大 4〜8 N·m の中）× 前腕の肉の残り。
    /// </summary>
    public float GripSqueezeForce { get; init; } = 450f;

    /// <summary>握った柄と掌の摩擦係数（<see cref="Materials.MaterialTable.WeaponFriction"/>: 鋼・樫と乾いた皮膚・革）。0 なら柄は手の中で軸まわりに自由に回る（体の版 162 まで）。</summary>
    public float GripRollFriction { get; init; } = Materials.MaterialTable.WeaponFriction;

    /// <summary>棒を握る 2 つの手の間隔の下限 [m]（拳の幅ほど: 素手の拳 7.9 cm = <c>Weapon.HandSpacing</c>）。これより近づく握りにはしない。</summary>
    public float GripMinSpacing { get; init; } = 0.0845f;

    /// <summary>両手持ちで、添える手が握りをつかめる、拳と握る所の距離 [m]（これより近づいたら玉継手でつなぐ）。</summary>
    public float SupportGripReach { get; init; } = 0.0563f;

    /// <summary>
    /// 空いた手が <see cref="HandCommand.Grip"/> で武器を拾う・もう一方の手として添える、拳と柄の距離の上限 [m]。素手の拳の幅（7.9 cm =
    /// <c>Weapon.HandSpacing</c>）のおよそ 1.8 倍: 手の幅ほど（人形の縮尺 0.32 倍の手）の所へ手を持っていけば握れる。これより遠いと握れない
    /// （握った後は <see cref="SupportGripReach"/> まで拳を握りへ寄せてつなぐ）。VR の手は縮尺（約 3 倍）で人形へ写るので、実際の手では 15 cm ほどの許し。
    /// </summary>
    public float WeaponGraspReach { get; init; } = 0.152f; // 1.8 × 掌幅 84.5 mm（手の実寸化 2026-11-24。旧 0.141 = 1.8 × 78.9 mm。大きくなった手が柄のそばで止まる距離が 0.142 になり、握れなくなった）

    /// <summary>落とした武器の代わりを場外から投げ渡すときの、手に届くまでの時間 [s]（<c>BoxingGame.Toss</c>）。場外から 5 m ほどを低い山なりに渡す: 山は 0.7 m。長いほど山が高くなる。速さはこの時間と重力から決まる。</summary>
    public float SupplyTossSeconds { get; init; } = 0.75f;

    /// <summary>
    /// 誰も握っていない床の物（拾える物・落ちた武器）を <see cref="HandCommand.Grip"/> で拾える、拳と握る所の距離の上限 [m]（ゲームの近道、
    /// DEBT「拾える物」(12)）。握った瞬間に付く関節（<see cref="WeaponGraspReach"/> と同じ球関節のバネ）が物を手へ引き寄せる（磁石のように）。
    /// 2026-12-18 にユーザーが許した: 長い物（パイプ・板）は手を握る所の 15 cm まで運ぶのに 2.6〜3 s かかった。
    /// </summary>
    public float FloorGraspReach { get; init; } = 0.35f;

    /// <summary>
    /// 生成で握らせた武器と握った本人の部位を「重ねて置いた」と見なす、格子を囲む箱どうしの隙間 [m]（これより近い組は、一度この隙間より離れるまで当たらない。
    /// <c>BoxingGame.MarkSpawnOverlaps</c>）。両手で握る六尺棒は、T 字の腕の肩の高さに両手の握りの間を横切って置かれ、胸・上腕とは重なり、
    /// 首の下とは箱が触れない程度の隙間で並ぶ。最初の歩で手が棒を引くとその隙間を詰めて首の下を 50〜80 セル削った（重なりだけを除いたとき、2026-11-20）。
    /// </summary>
    public float SpawnWeaponClearance { get; init; } = 0.0563f;

    /// <summary>
    /// 生成で握った本人の体に重ねて置いた（<see cref="SpawnWeaponClearance"/> より近い）武器が、握った本人の体に当たらない時間 [s]（生成の T 字の腕が構えへ追いつくまで。テレビ中継の助走 <c>TvShowRules.SettleSeconds</c> と同じ 1.68 秒）。
    /// 重なりだけを除くと、刀の組は 0.1 秒で一度離れ、腕が構えへ下りる 0.11〜0.27 秒に刀が自分の胸を約 100 セル削って、2 秒で倒れた（刀の訓練の世界、2026-11-20）。
    /// この後もまだ重なっている組は、<see cref="SpawnWeaponClearance"/> より離れるまで当たらない。
    /// </summary>
    public float SpawnWeaponSettleSeconds { get; init; } = 1.678f;

    /// <summary>
    /// 腕が使えなくなった（切り落とされた・骨が折れた）手の握りが抜けていく時定数 [s]。握りが持ちこたえる力は掴みの強さ
    /// （<see cref="GrabBreakForce"/>）から exp(−t / これ) で落ちていき、武器の重さ・振られる力を支えられなくなった所で武器が抜ける
    /// （止まっていれば、手と武器の軽い方の重さを支えられなくなる約 5 秒後）。筋肉に力を送る神経・血が絶たれた手の指がほどける速さの近似。
    /// </summary>
    public float DeadGripRelaxSeconds { get; init; } = 0.839f;

    /// <summary>
    /// 折れた骨の両側をつなぐ肉の、位置のバネの固さ [Hz]。折れ目で回る玉継手として接続面を近く保つ（35.75 Hz。人形の単位で 60 Hz = 240 Hz ステップの 1/4）。曲がる柔らかさは向きのバネで表す。
    /// </summary>
    public float FractureLinkHz { get; init; } = 35.75f;

    /// <summary>
    /// 折れた骨の両側をつなぐ肉の、向きのバネ（駆動の無いバネ: 目標は折れた瞬間のまっすぐな向きのまま）の固さを、折れた先が水平に
    /// 突き出したとき自分の重さでたわむ角 [rad] で決める: バネ定数 k = m g d / この角（m は折れた先とそこにぶら下がる部位の質量、d は折れ目から
    /// その重心まで）。0.6 rad（約 35°）: ぶらぶら揺れるが、重力に負けきって真下へ垂れはしない（ユーザーの指定 2026-11-13「完全には重力に負けない
    /// 程度」。初めの 1.5 Hz では前腕の先は真下へ垂れた）。握った武器の分だけ重い先は、さらにたわむ。出せるトルクの上限は、残った肉の断面が
    /// 曲げで持ちこたえる強さ（<see cref="Voxels.BoneBreak.BendTorque"/>）。
    /// </summary>
    public float FractureSagRadians { get; init; } = 0.6f;
    public float HandReactionShare { get; init; } = 0.5f;
    /// <summary>
    /// 疲れた腕の筋肉の、最大の縮む速さを下げる量 [s/m]: 拳の速さに直した最大の縮む速さ v_max（肘・肩それぞれ、構えの姿勢で）について
    /// 1 / v_max' = 1 / v_max + (1 − Vigor) / max(Vigor, 0.001) × この値（Hill の力と速さの関係は <see cref="ArmMuscle.ForceVelocity"/> の 1 つ。
    /// 疲れはその v_max を下げる）。蓄えの残りが半分の Vigor 0.5 で肘の v_max は 8.4 → 3.2 m/s。0 なら疲れで速さは落ちない（仕事予算は残る）。
    /// </summary>
    public float TiredHandSlowness { get; init; } = 1f / 4.028f;

    public float MaxTargetSpeed { get; init; } = 10.07f; // 目標の速度の上限 [m/s]（動きを 2 倍にしたので、速い腕の振りも追えるように）
    public float TargetVelocitySmoothing { get; init; } = 14.9f;

    // ── ボクシングの力学（PunchMechanics）
    /// <summary>体の質量を借りられたときに腕の力へ上乗せできる最大の割合（脚・腰の力）。</summary>
    public float BodyDrive { get; init; } = 1.5f;
    /// <summary>腕へ上乗せした体の力のうち、胴を拳の方向へ押し出す（体重移動として見える）割合。</summary>
    public float WeightShiftShare { get; init; } = 0.3f;
    /// <summary>両手の位置から決める胴のひねりの最大角。腰はその一部だけ回る。</summary>
    public float MaxTorsoTwistRadians { get; init; } = 35f * MathF.PI / 180f;
    public float HipTwistShare { get; init; } = 0.95f;

    /// <summary>腹部を別剛体に分け、手の目標だけで骨盤から胸までのひねりを駆動する（標準: 2026-11-22 に制式採用）。</summary>
    public bool SplitTorso { get; init; }

    /// <summary>
    /// 腰から打つ体（2026-11-22、ユーザーの指定「パンチの地面を足でける反力は簡略化し、腰から」）。外から駆動するのは骨盤だけ:
    /// <list type="bullet">
    /// <item>骨盤の向き（ひねり・傾き）と水平の運びは、脚と床の代わりに外から強く駆動する。その力・ねじりは支えのモデル（<c>LimitToSupport</c>: 標準の <see cref="SupportModel"/> = Soft は捕捉点が足の外へ出た分だけ減らす。CoP・摩擦の制限 SoftCop は掛けない: 掛けると打たれずに倒れる回数が 0.1 → 4.4 回/試合）が
    /// 床で出せる分へ直す（床の反力は別のモデル）。傾きのバネは骨盤から上の胴全体（腹・胸・頭・腕）の傾きの慣性で効かせる（立つのは近道）。</item>
    /// <item>腹・胸は、骨盤 → 腹 → 胸の関節の筋のトルク（<see cref="TrunkRotatorTorque"/>、反作用つき）だけで回る・起きる。胸の回旋は腰の回旋から物理で伝わる。</item>
    /// <item>拳を引く力の反作用は全部を胸へ（<see cref="HandReactionShare"/> = 1）、体から拳への近道の移送（<c>TransferBodyMotion</c>）と体重を外から押す移送（<see cref="WeightShiftShare"/>）は使わない。</item>
    /// <item>拳の踏み込みは脚のバネで床を蹴らず、腰を前へ運ぶ（<see cref="HipShiftDistance"/>）。</item>
    /// <item>縦の支え（ホバー）は骨盤・腹・胸へ質量の比で分ける（立つ近道）。水平の力は骨盤だけへ（上体は背骨の関節で付いてくる）。</item>
    /// </list>
    /// </summary>
    public bool HipDrive { get; init; }

    /// <summary>
    /// 打撃の接触が続く時間 [s]（<see cref="Fighter.ArticulatedMass"/> の関節の筋の構え）。この間に関節の筋（サーボ）がばね k・減衰 b で出せる受け止めを、
    /// 関節の回りに足す慣性 D = k T²/π² + b T とみなす（半周期の正弦の接触）。筋の力の上限で頭打ち（D ≤ τ_max T r / v: 関節が出せる角の力積 ÷ 必要な回りの速さ）。
    /// 12 ms: グローブの打撃の接触の長さの目安（10〜20 ms、Walilko ほか 2005 の打撃の力の時間の幅）。
    /// </summary>
    public float ImpactContactSeconds { get; init; } = 0.012f;

    /// <summary>
    /// 蹴り・踏みつけの突っ張りの下限の効き（0..1、既定 1。0 なら下限なし = 体の版 145 まで）。関節の有効質量（<see cref="Fighter.ArticulatedMass"/>）は足首・膝の筋が受け止めきれない分を
    /// 足から切るので、脚を突っ張って（腰から当たる点への線が当たる向きに揃って）打ち込む蹴り・踏みつけでも、脚そのものの質量の 3 分の 1 ほどしか乗らなかった。
    /// 脚の質量 + 連結度 × 体の有効質量 × 体自身が近づく割合（<see cref="PunchMechanics.ImpactMass"/>。拳の旧式と同じ式）を下限にする。体が動いていなければ体の分は 0 で、
    /// 運動量は体の動き以上に湧かない。外から足す近道（docs/DEBT.md「踏みつけ・蹴りの体重」）。
    /// </summary>
    public float KickStrutShare { get; init; } = 1f;

    /// <summary>
    /// 倒れた相手を真上から蹴り・踏みつけたとき、当たった部位を床が支えている割合（0..1、0 なら床を数えない = 体の版 151 まで）。連なった体の有効質量
    /// （<see cref="Fighter.ArticulatedMass"/>）は床を知らないので、床に伏した体への踏みつけは相手が 10 kg ほどに見え、換算質量が軽い方（相手）に寄って足の質量・体重が渡るエネルギーに
    /// 効かなかった。下向きの成分（真下 1）× この割合だけ床が受け止める（受けられる質量 = 部位の質量 ÷ (1 − 支え)）。床が受けた分は相手の体を床へ押し込まない。
    /// 近道: 床を接触として解かず、当たる向きで決める（docs/DEBT.md「踏みつけ・蹴りの体重」）。
    /// </summary>
    public float FloorSupportShare { get; init; } = 0.9f;

    /// <summary>
    /// 腰から打つ体（<see cref="HipDrive"/>）で、前へ打ち込む拳が腰を支えの中心から前へ運ぶ距離の上限 [m]（体重移動）。打ち込みの度合い（手の目標が足の基準より前へ出た割合）に比例。
    /// 捕捉点が足で受け止められる範囲（<c>KeepCaptureOverFeet</c>）で頭打ちになる。
    /// </summary>
    public float HipShiftDistance { get; init; } = 0.15f;

    /// <summary>
    /// 腰から打つ体の、胸の前傾の目標の上限 [rad]（傾き <see cref="MaxLeanRadians"/> ＋ 腰から折る <see cref="MaxHingeRadians"/> の和を頭打ちにする）。
    /// 世界から直接起こしていた体では胸が目標の 70° まで届かなかったが、関節の筋で追う胸は届き、倒れたとみなす傾き（<see cref="FallUprightness"/> 0.4 = 66°）を越えて
    /// 足で釣り合ったまま「倒れた」と数えられた（標準ボット 9 試合で 9 回）。深いダッキングの胴の前傾は 45〜60° ほど。
    /// </summary>
    public float MaxTrunkPitchRadians { get; init; } = 55f * MathF.PI / 180f;

    /// <summary>腰から打つ体の、腰を運ぶ水平の加速度の上限 [m/s²]（歩く <see cref="MaxMoveAccel"/> より強い: 腰は強い力で駆動できる。床の摩擦・釣り合いで別に制限）。</summary>
    public float HipDriveAccel { get; init; } = 14f;

    /// <summary>分割胴の試験設定で、脚のばねを直進でなく腰の回旋に使う。</summary>
    public bool CompactTorsoWave { get; init; }

    /// <summary>拳の前方目標から脚の回旋と踏み込みの配分を連続に変える（分割胴）。</summary>
    public bool AdaptivePunchForm { get; init; }

    /// <summary>試験用。親子関節のトルクと床・相手との接触で駆動する。</summary>
    public bool JointDrive { get; init; }

    /// <summary>
    /// 試合の世界の摩擦をクーロンの法則（係数 × 垂直の力の合計）にする（<c>PhysicsWorld(totalFriction)</c>。BodyVersion 116 から既定）。Bepu 2.4 の凸の接触は摩擦の上限を
    /// 係数 × 接点の垂直の力積の「平均」にするので、平らに着いた足（4 点）は重さ × μ の 1/4 で滑り出し、押しを逃がして歩けない・打てない作り物の強さになっていた。
    /// 偽は 115 までの世界（比べ用: <c>boutstat --legacyfriction yes</c>）。
    /// </summary>
    public bool TotalFriction { get; init; } = true;

    /// <summary>正の値で従来の接地制限付き補助を使う。姿勢・移動のゲインと脚の補助力上限に掛け、重力補償は既存の式を使う。</summary>
    public float JointSupportAssist { get; init; }

    /// <summary>
    /// ホバー（<c>Fighter.ApplyHover</c>）が重力を打ち消す項に掛ける割合（0〜1）。既定 1 = 今まで通り（1f の掛け算でビット単位に同じ）。
    /// 外から体重を支える力（物差し M1 の主要な量。足の運びの間は上体の重さ、この体で約 6 割）を、段 3 で 100 → 0% へ下げるためのつまみ。
    /// <see cref="JointSupportAssist"/> は PD の補正にしか掛からず、重力の打ち消しは満額のままなので、補助を絞っても外の力は減らない
    /// （docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.7）。下げた分は脚の関節トルクが受け持つ。
    /// </summary>
    public float HoverGravityShare { get; init; } = 1f;

    /// <summary>
    /// ホバーの経路（足の運びの間にホバーが骨盤を支える体。関節駆動で <see cref="JointSupportAssist"/> &gt; 0 の体と、関節駆動でない標準の体の両方に効く）で、脚の IK へ立つ高さの骨盤の目標を渡す割合（0〜1）。既定 0 = 今まで通り（渡さない）。
    /// 渡さないと脚の IK は今の骨盤の位置を基準に膝を決めるので、骨盤が沈めば脚も沈んだ骨盤に合わせて曲がり、高さを保つのは外のホバーだけになる
    /// （重力の打ち消しを 0 にして補助 0.3 で立つと膝 121°・骨盤は基準の 54%、docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.9）。
    /// 正の値は、骨盤の高さをホバー自身の目標へ寄せた点を基準に脚を曲げ、脚が高さを保つ役を持つ（段 3: 外のホバーを脚の関節トルクへ移す）。
    /// </summary>
    public float HoverLegHeightTarget { get; init; }

    /// <summary>
    /// 立っている間、支える足の脚の関節（股・膝・足首）へ、体重を支えるトルクを先に出す割合（0〜1、既定 0 = 出さない）。重力補償のフィードフォワード
    /// （床反力の配分 → ヤコビアン転置 → 関節トルク、親子の体へ対で掛ける内力）。サーボは目標からのずれを直す役だけになり、荷重と硬さが切り離される。
    /// 関節駆動の人型だけ。docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.15。
    /// </summary>
    public float JointGravityTorqueShare { get; init; }

    /// <summary>
    /// 足の荷重を感じて運ぶ低い層（既定 false）。体を運ぶ水平の力（<c>ApplyBodyOverFeet</c> が骨盤へ外から掛けていた力）を、床に着いた足への床反力の水平成分として出す:
    /// 各足の床反力 F = (水平の力 × 荷重の割合, 体重 × 荷重の割合) を足の中心に掛け、足 → 根の関節トルク（ヤコビアン転置）で出す。足が床を押す反作用（摩擦）で体が前へ出る。
    /// 荷重が抜けた足だけが踏み出す（<see cref="LoadGaitUnloadedShare"/>）。関節駆動の人型だけ。docs/plans/PHYSICS_FOUNDATION_PLAN.md §11。
    /// </summary>
    public bool LoadGait { get; init; }

    /// <summary>
    /// <see cref="LoadGait"/> で、足が「荷重が抜けた」と数える測った荷重の割合（足が受ける垂直抗力 ÷ 両足の合計。既定 0.15）。踏み出す足がこれより重ければ、
    /// 体を支える足の側へ重心を移して荷重を抜いてから踏み出す。0 なら荷重を待たない。
    /// </summary>
    public float LoadGaitUnloadedShare { get; init; }

    /// <summary>
    /// <see cref="LoadGait"/> で、足を踏み出し始めるとき、着いている足が体重よりどれだけ余分に床を押すか（体重に対する割合、既定 0）。後ろ足で蹴って体をわずかに浮かせ、
    /// 踏み出す足の荷重を抜く（荷重が乗った足は持ち上がらず、すり足になる: §11）。踏み出しの経過の前半（<see cref="LoadGaitPushOffFraction"/>）に半波の形で出す。
    /// </summary>
    public float LoadGaitPushOff { get; init; }

    /// <summary>余分に押す長さ（踏み出しの経過 0〜1 のうちの割合、既定 0.5）。</summary>
    public float LoadGaitPushOffFraction { get; init; } = 0.5f;

    /// <summary>
    /// <see cref="LoadGait"/> で、踏み出したい足の荷重を抜く間に残す、歩く指令の速さの割合（0〜1、既定 0）。0 なら荷重を抜く間は歩く成分で重心を押さない。
    /// </summary>
    public float LoadGaitWaitingWalkShare { get; init; }

    /// <summary>
    /// <see cref="LoadGait"/> で、脚の関節トルクの先出しが足へ配る体重を、重心の梃子の推定でなく、測った足の荷重（<c>Fighter.FootLoadShares</c>）にする（既定 false）。
    /// 力を出す相手（足）が実際に受けている荷重と、出すトルクがそろう。
    /// </summary>
    public bool LoadGaitMeasuredWeights { get; init; }

    /// <summary>
    /// <see cref="LoadGait"/> で、体を運ぶ水平の力を、床反力の作用点（ZMP）が着いている足の中（かかと〜母指球、両足が着いていれば足を結んだ範囲）に収まる大きさに限る（既定 偽）。
    /// 重心の水平の加速は、重心と作用点のずれ × g / 高さ（倒立振子）でしか出せない。それを超える力を掛けると、床反力の線が重心を外れて体が回る（後ろへ下がるとき、
    /// 前に着いた足は重心のすぐ前にあり、6 m/s² の力を掛けると胴が前へ折れて追従が 0 に落ちた、docs/plans/PHYSICS_FOUNDATION_PLAN.md §13）。
    /// 限ると、後ろ足で蹴れば（足が重心の後ろ）前へ倒れ込み、足が重心の前なら後ろへ倒れ込む。足を運ぶ先が、速さの決め手になる（捕捉点）。
    /// </summary>
    public bool LoadGaitZmpLimit { get; init; }

    /// <summary>補助の種類ごとの上書き（0〜1、既定 null = <see cref="JointSupportAssist"/> と同じ）。ホバーの高さの PD の強さ。</summary>
    public float? JointAssistHover { get; init; }

    /// <summary>補助の種類ごとの上書き（既定 null）。体を足へ運ぶ力（足の運びの間の移動、<c>ApplyBodyOverFeet</c>・<c>ApplyMovement</c>）の強さ。</summary>
    public float? JointAssistCarry { get; init; }

    /// <summary>補助の種類ごとの上書き（既定 null）。骨盤・胸の傾きを起こす力（<c>ApplyUprightImpulse</c> の傾き）の強さ。</summary>
    public float? JointAssistUpright { get; init; }

    /// <summary>補助の種類ごとの上書き（既定 null）。足を目標へ駆動する力（<c>DriveFoot</c> の強さ）。</summary>
    public float? JointAssistFoot { get; init; }

    /// <summary>関節駆動で、別工程のグローブ接触に従来の打撃処理を使う。</summary>
    public bool JointLegacyGloveImpact { get; init; }

    /// <summary>支持脚の股関節が骨盤の姿勢を受け持つ割合。</summary>
    [JsonInclude]
    internal float JointStanceHipShare { get; init; }

    /// <summary>重心の位置と速度のずれを、支持足の足首角へ返す無次元の係数。</summary>
    [JsonInclude]
    internal float JointStanceAnkleGain { get; init; }
    /// <summary>右手を出す間に左のガードを引く距離の上限（腕の長さの割合）。</summary>
    public float CompactLeftRetractShare { get; init; } = 0.08f;
    /// <summary>脚のばねを解放する入力が手の目標に追いつく時定数 [s]。</summary>
    public float WaveFootSeconds { get; init; } = 0.025f;
    public float WavePelvisSeconds { get; init; } = 0.012f;
    public float WaveAbdomenSeconds { get; init; } = 0.020f;
    public float WaveChestSeconds { get; init; } = 0.022f;
    public float WaveHandSeconds { get; init; } = 0.100f;
    /// <summary>脚のバネを全開放する手の目標の先行距離（腕の長さの割合）。</summary>
    public float WaveFootTravelShare { get; init; } = 0.12f;
    /// <summary>頭のずれ（前傾・スリップ）で胴を傾けられる最大角。</summary>
    public float MaxLeanRadians { get; init; } = 30f * MathF.PI / 180f;

    /// <summary>後ろへ反らす（スウェー）ときに腰が受け持つ割合（胸は全部）。上体ごと後ろへ倒れ、首だけで反らない。前へ倒すときは 0.25。</summary>
    public float HipBackLeanShare { get; init; } = 0.6f;

    /// <summary>沈み込みの最大（立つ高さに対する割合）。膝と股を曲げて腰を落とす。0.4 では、ボディを打つ・かわすたびに膝が床近くまで落ち、ダウンと見分けにくかった（2026-11-12 に 0.28）。</summary>
    public float MaxCrouch { get; init; } = 0.3f;

    /// <summary>
    /// レフェリーなしの試合（<see cref="BoxingCorners.Referee"/> = false）で、<see cref="MaxCrouch"/> の代わりに使う沈み込みの最大。倒れた相手は床すれすれに横たわるので
    /// （肩から床まで腕の 2 倍ほど）、立った高さの 0.3 倍の沈みでは腕が届かない。膝を深く折って腰を落とす（しゃがむ・片膝をつく）ぶんの深さ。
    /// 近道: 倒れた相手を打つとき専用に、腰を落とせる深さの上限だけ広げる（§8）。
    /// </summary>
    public float GroundCrouch { get; init; } = 0.75f;

    /// <summary>頭を下げる量のうち、腰から前へ折って（ヒップヒンジ）下げる割合。残りは膝と股を曲げて腰を落とす。ウィービング・ダッキングが膝だけで沈まない。</summary>
    public float HipHingeShare { get; init; } = 0.4f;

    /// <summary>腰から前へ折ったとき、頭が前へ出る分のうちお尻を後ろへ引いて打ち消す割合（1 で頭は足の上のまま）。</summary>
    public float HipsBackShare { get; init; } = 1f;

    /// <summary>股から上体を前へ折る（ヒップヒンジ）最大角。</summary>
    public float MaxHingeRadians { get; init; } = 40f * MathF.PI / 180f;

    // ── 床からの支え（Fighter.Support.cs、docs/GRAPPLING.md 段 1）
    /// <summary>
    /// 体を立たせる力（ホバー・起こすねじり・移動）を、床に着いている所の凸包（支持多角形）の中の圧力中心で出せる分に限る。
    /// false は支えの制限だけを外す（支えがどこからともなく出る。比べもの用。靭帯・肘の止まり・投げの場合分けの削除は戻らない）。
    /// </summary>
    public bool SupportFromGround { get; init; } = true;

    /// <summary>
    /// 脚を失った体（<see cref="Fighter.LegShortfall"/> &gt; 0）には、釣り合い・起き上がりの手足の制限を掛けない近道（比べもの用。2026-11-17 にユーザーの指定で既定は false = 近道なし: 片脚を失った体は踏み直せずに倒れ、這う）。
    /// false（既定）は脚を失った体も無傷の体と同じ支えのモデルを通る。true は前の近道（breakdemo の比べもの用）。
    /// </summary>
    public bool LegLossSupportShortcut { get; init; }

    /// <summary>立たせる力の制限のしかた（<see cref="MiniRing.SupportModel"/>）。比べるための切り替え。</summary>
    public SupportModel SupportModel { get; init; } = SupportModel.Soft;

    /// <summary>連続の釣り合い（<see cref="Fighter.Balance"/>）の支えの領域（凸包か、両足を直径とする円か）。</summary>
    public SupportRegion SupportRegion { get; init; } = SupportRegion.Polygon;

    /// <summary>
    /// 捕捉点が支えの領域の外へこれ × 脚の長さだけ出たら、立たせる力は 0（取り戻せない: 一歩の大きさ。足の運びの 1 歩の上限 MaxStride と同じ程度）。
    /// </summary>
    public float SupportRecovery { get; init; } = 0.5f;

    /// <summary>縦の支えが 0 になる支持領域からの距離を <see cref="SupportRecovery"/> の倍数で表す。</summary>
    public float SupportVerticalRecovery { get; init; } = 1.5f;

    /// <summary>縦の支持も捕捉点から見積もる。関節駆動の試験設定では従来の制御を使う。</summary>
    public bool UseCaptureForVerticalSupport { get; init; }

    /// <summary>
    /// 釣り合いの PID の積分の強さ [1/s]（docs/GRAPPLING.md §9）: 上体を起こすねじり・重心を足の上へ寄せる力に、ずれの漏れのある積分 × これ × 比例の固さ を足す。
    /// 0 で前の PD（バネ・ダンパ）。大きいほど、ずれたままの姿勢を遅れて強く押し戻し、戻りすぎて揺れ返す（共振の山が鋭くなる）。
    /// </summary>
    public float BalanceKi { get; init; }

    /// <summary>釣り合いの積分の漏れの時定数 [s]（古いずれを忘れる速さ）。</summary>
    public float BalanceIntegralSeconds { get; init; } = 1.678f;

    /// <summary>起き上がる間、重心が床に着いた手足の凸包の外へこれ × 脚の長さ出たら、手足は体を押し上げられない（docs/GRAPPLING.md §8）。</summary>
    public float RiseRecovery { get; init; } = 0.25f;

    /// <summary>起き上がる間、床に着いた手で押して重心を足の上へ移す、ばねの固さ [1/s²]（臨界減衰。手足の支えと、重心が足の上に無い分だけ効く）。</summary>
    public float RiseShift { get; init; } = 14.2f;

    /// <summary>起き上がる間、重心がまだ足に乗っていなくても上体を起こすねじりを残す割合（手で床を押して上体を支える分）。</summary>
    public float RiseTorsoFloor { get; init; } = 0.05f;

    /// <summary>起き上がる間、膝を浮かせて手と足で体を支える姿勢で腰を上げられる高さ（立つ高さに対する割合。腕の長さで床に手が届く腰の高さのおよそ）。</summary>
    public float RiseBearHeight { get; init; } = 0.7f;

    /// <summary>起き上がる間に腰を上げられる高さの上限（Fighter.RiseCap）をならす時定数 [s]（手足が着く・離れるのちらつきで腰が落ちない）。</summary>
    public float RiseCapSeconds { get; init; } = 0.503f;

    /// <summary>
    /// 倒れてからこの時間 [s] のうちに立ち直れば、審判はダウンを取らない（スリップ・投げられてすぐ立つ。2026-11-17、ユーザーの指定）。
    /// 意識が飛んでいる・立てない体はすぐ取る。ルールの値（起き上がりは床から 4〜5 秒かかるので、手をついてすぐ立ち直る程度）。
    /// </summary>
    public float DownGrace { get; init; } = 3.357f;

    /// <summary>倒れている体が、握った手を離さず・入力元の足の目標を受け付ける意識の下限（捨て身技。これより薄ければ倒れた体の反射だけ）。</summary>
    public float GroundGripAwareness { get; init; } = 0.6f;

    /// <summary>起き上がる間、手で押して重心を足の上へ移す加速度の上限 [m/s²]（膝・手の摩擦に勝って腰を足の上へ引ける大きさ）。</summary>
    public float RiseShiftMaxAccel { get; init; } = 15f;

    /// <summary>起き上がる間、足を重心の真下からつま先の向きへずらす量（足のかかと側の箱の半分の長さに対する倍。かかとが重心の下に来る）。</summary>
    public float RiseFootLead { get; init; } = 1f;

    /// <summary>部位の箱の角がこの高さ [m] より床に近ければ、床に着いている（支えに数える）。マットに着いた判定（CanvasTouch 3.4 cm）と同じ大きさ。</summary>
    public float SupportContactGap { get; init; } = 0.0282f;

    /// <summary>
    /// 物が静止したと見る時間 [s]（<c>BoxingGame.SettleThings</c>）。この間、いちばん遠い点が <see cref="RestDrift"/> より動かなければ眠らせる。
    /// 倒れかけの物を途中で止めない長さ: 高さ 0.3 m の物の傾きは √(g/h) ≈ 6 /s で育ち、0.5 s で 17 倍になるので、目に見えない傾きからでも必ず動きが見える。
    /// </summary>
    public float RestTime { get; init; } = 0.5f;

    /// <summary>
    /// 静止した物が <see cref="RestTime"/> の間に動いてよい距離 [m]、眠った物の支えが動いたと見る距離 [m]。物どうしの接触の数値のにじり（机の上の皿で 1 秒に最大 1.3 mm。
    /// 本物は静止摩擦で 0）より大きく、いちばん細かい店の物のセル（7 mm）よりずっと小さい。
    /// </summary>
    public float RestDrift { get; init; } = 0.001f;

    /// <summary>ベルトコンベア（段 S1b）と足の摩擦係数: ゴム底の靴と、ゴムのベルト。<see cref="Materials.MaterialTable.ShoeFriction"/>（靴の値。床との接触は底が支配する）と同じ。</summary>
    public float BeltFriction { get; init; } = Materials.MaterialTable.ShoeFriction;

    /// <summary>
    /// 動く床の上で立ち位置を保つ踏み返し（<c>BoxingGame.Brace</c>）が、床の速さのうち歩いて返す割合。立った足は脚の力だけでも踏ん張るので、何もしなくても体が運ばれるのは床の速さの約半分
    /// （0.3 m/s の床で意識のはっきりした体が 0.14 m/s: PressBeltProbe）。残りの分だけを歩いて返す。1 では返しすぎて上流へ 0.11 m/s で歩いた。
    /// </summary>
    public float BeltBraceShare { get; init; } = 0.55f;

    /// <summary>ベルトとの摩擦が飽和する滑りの速さ [m/s]: これより相対速度が小さければ、摩擦はその比で小さい（クーロンの法則をなめらかに。足を踏み替える歩き 0.3〜1 m/s の 1 割）。</summary>
    public float BeltSlipSpeed { get; init; } = 0.05f;

    /// <summary>足の裏とマットの摩擦係数（ゴム底とキャンバスで 0.8〜1）。床が体を水平に押せる力の上限 = これ × 垂直抗力。</summary>
    public float SoleFriction { get; init; } = 0.9f;

    // ── 関節の靭帯（Fighter.Ligaments.cs、docs/GRAPPLING.md 段 6）
    /// <summary>
    /// 肘の靭帯（前の関節包・内側側副靭帯）が伸び始める過伸展のねじりの力 [N·m]（人の大きさの値。体には TorqueScale × 身長比³ を掛ける）。
    /// 屍体の肘の過伸展の試験で、損傷が出始める力は数十 N·m（35 を採る）。
    /// </summary>
    public float ElbowLigamentYield { get; init; } = 35f;

    /// <summary>
    /// 靭帯の伸びにくさ η [N·m·s/rad]（人の大きさの値）: 降伏を超えた分 (τ − τy) で、伸びの速さ (τ − τy) / η。
    /// 降伏の 2 倍の力をかけ続けると約 0.5 秒（人形の単位。実物大では約 0.84 秒）で切れる大きさ（関節技が極まってから「折れる」までの時間）。
    /// 段 2（相似の換算）: η の次元は N·m·s/rad（× 47.3）だが <see cref="TorqueScale"/> では × 28.2 にしかならないので、時間の倍率 1.678 を値に掛けた（50 → 83.9）。
    /// </summary>
    public float LigamentViscosity { get; init; } = 83.9f;

    /// <summary>
    /// 肘の止まり（関節の制限）のばねの固有振動数 [Hz]。Aigis の既定 15 Hz では（人形の単位）、軽い前腕は肘を反らせるねじり 1〜2 N·m（人形の単位）で 40° 以上めり込み、
    /// 前腕が回りきってしまった（GrapplingTests）。人形の単位の 60 Hz（人の大きさで 35.75 Hz）で同じねじりのめり込みは数度（固さ ∝ 振動数²）。240 Hz の歩で解ける上限の内。
    /// </summary>
    public float ElbowStopHz { get; init; } = 35.75f;

    /// <summary>
    /// 柄を握った手首の関節（自在継手と、屈曲・偏りの可動域の止め: <c>Fighter.Arm.AddWristStops</c>）のばねの固有振動数 [Hz]。肘の止め
    /// <see cref="ElbowStopHz"/> と同じ値（靭帯と骨の当たりで止まる関節。固さ ∝ 振動数²、240 Hz の歩で安定に解ける上限の内）。
    /// </summary>
    public float WristStopHz { get; init; } = 35.75f;

    /// <summary>
    /// 柄を握る手の肘の向き（<c>Fighter.Arm.GripSwivel</c>）を選ぶ手首の負担で、可動域の止めを越える分に掛ける重み（中は角の比の 2 乗、越えた分は
    /// これ × 越えた比の 2 乗を足す）。骨と靭帯に当たる角を、楽な側の角より強く避ける。10 は「止めを 10 % 越える」が「止めの手前 30 % で曲げる」と
    /// 同じくらいの負担になる値（2026-12-16。2 乗だけで数えると、刀の構えで回内外を止めの外へ 20° 越える肘の向きを選んだ: wristcard）。
    /// </summary>
    public float WristOverLimitWeight { get; init; } = 10f;

    /// <summary>
    /// 武器を手に置くとき（<c>Fighter.Arm.Wield</c>: 試合の始め・持ち替え）に、刃先を体の前へ向ける手首の偏り・前腕の回内外を選ぶ範囲（可動域に対する割合）。
    /// 止めの手前に置くので、手首の止めは置いた歩から効く（可動域の外で握ると止めを待つ: <c>Fighter.Arm.EngageWristStops</c>）。
    /// </summary>
    public float WieldRangeShare { get; init; } = 0.8f;

    /// <summary>
    /// 柄を握る手の肘の向きの選び（<c>Fighter.Arm.GripSwivel</c>）で、肘を今までの向き（<c>Pole</c>: 下・外・やや後ろ）から体の内へ回せる肩の回旋の可動域 [rad]。
    /// 負担は手首と同じ式（比の 2 乗、越えた分は <see cref="WristOverLimitWeight"/> 倍）で、手首の負担と 1 つの式で比べる。人の肩は腕を前へ出したまま肘を内へ
    /// 入れると内旋の止め（約 70°、上腕を体から離した姿勢では残りが少ない）に当たり、胸の前へ肘が入る形は打つ・斬る力を出せない。
    /// </summary>
    public float GripSwivelInwardRadians { get; init; } = 45f * MathF.PI / 180f;

    /// <summary>
    /// 肘の向きの選びで、肘を今までの向きから外・上へ張れる肩の回旋の可動域 [rad]（<see cref="GripSwivelInwardRadians"/> の反対の側。外旋と肩の外転で内より広い）。
    /// </summary>
    public float GripSwivelOutwardRadians { get; init; } = 90f * MathF.PI / 180f;

    /// <summary>
    /// 肘の向きの選びで、肩の回旋が可動域（<see cref="GripSwivelInwardRadians"/>・<see cref="GripSwivelOutwardRadians"/>）を越えた分に掛ける重み（越えた比の 2 乗 × これを足す）。
    /// 肩の可動域は楽に回せる範囲で、手首のような骨と靭帯の止めではないので、手首（<see cref="WristOverLimitWeight"/> 10）より軽い。10 では刀の向きを大きく振った指令で
    /// 肘が回れず、前腕のねじりが止めを 98° 越えた（`WristRangeTests`、許容 30°）。6 で 77°、4 以下で許容の中。2 は試合の中で肘が内へ 45° を越える時間が
    /// いちばん少なかった（elbowcard jin 対 jin: 1〜5 %。4 で 3〜18 %）。
    /// </summary>
    public float GripSwivelShoulderOverLimitWeight { get; init; } = 2f;

    /// <summary>
    /// 肘の向きの選びで、前の歩に選んだ向きから離れる分の負担（1 − cos の角。半回転で 2 × これ）。手首の負担が近い 2 つの向きの間で肘が歩ごとに
    /// 跳ぶと、構えの刀の切っ先が止まらず（平均 1.4 m/s。前の握りで 0.5 m/s）、相手の守り（ThreatSpeed 0.48 m/s）が構えのまま打たれると読み続けて、
    /// 刀どうしが 40 秒の間 1 つも技を出さなかった。候補の刻み（10°）を放物線で詰めた上で、0 では刀の技 0 種、0.25 で 10 種以上（`FormSwordsmanTests`、2026-12-16）。0.5 では刀の向きを
    /// 大きく振った指令で、肘が逆の側へ回れずに前腕のねじりが止めを 59° 越えた（`WristRangeTests`。0.25 で許容の 30° の中）。
    /// 肩の筋が一歩で腕を半回転させないことに当たる。
    /// </summary>
    public float GripSwivelPreviousBias { get; init; } = 0.25f;

    /// <summary>
    /// 前腕の回内（掌を下へ返す）の可動域 [rad]、回内外の中間（親指が上）から。人の値 80°（AAOS・Norkin &amp; White の標準値）。この体の肘は 1 自由度の
    /// 蝶番で前腕がひねれないので、柄を握った手の関節（<c>Fighter.Arm.AddWristStops</c>）のねじりの止めに持たせる（DEBT「握る拳の形と向き」）。
    /// </summary>
    public float ForearmPronationRadians { get; init; } = 80f * MathF.PI / 180f;

    /// <summary>前腕の回外（掌を上へ返す）の可動域 [rad]、回内外の中間から。人の値 80°（<see cref="ForearmPronationRadians"/> と同じ出どころ）。</summary>
    public float ForearmSupinationRadians { get; init; } = 80f * MathF.PI / 180f;

    /// <summary>
    /// 肘の関節（上腕と前腕をつなぐ位置の拘束）のバネの固さ [Hz]。物理エンジンの既定 8.94 Hz では、拳を打ち出す間に前腕が上腕から
    /// 最大 32 mm（セル 2 つ強）離れ、肘に隙間が見えた（右ストレート、punchlab。20 Hz で 9.5 mm・30 Hz で 4.8 mm・45 Hz で 2.5 mm）。
    /// 実際の肘は靭帯と関節包で隙間が開かないので、隙間がセルの半分（7 mm）を下回る固さにする。240 Hz の歩みで安定に解ける範囲
    /// （つま先の止め <see cref="ToeStopHz"/> 35.75 Hz・肘の止め <see cref="ElbowStopHz"/> と同じ桁）。
    /// 体の版 110（段 2a）で 45 → 60 Hz: 体の版 108 でグローブの重心が肘から 5 cm 遠くなり、45 Hz では打つ前の隙間が 8.2 mm（半セル 7.1 mm を越える、
    /// ElbowGapTests を Ignore にしていた）。60 Hz で 4.8 mm・当たった瞬間を含めて 6.9 mm（90 Hz なら 2.3・3.9 mm）。240 Hz の 1 歩の 1/4 で、安定に解ける。
    /// </summary>
    public float ElbowHingeHz { get; init; } = 60f;

    /// <summary>
    /// 背骨（骨盤 ↔ 腹 ↔ 胸）の関節の位置の拘束と、傾き・ねじりの止めのバネの固さ [Hz]（体の版 110、物理の土台 段 2a）。物理エンジンの既定 8.94 Hz では、
    /// 右ストレート 1 本の間に骨盤と腹の関節の 2 点が 66 mm・腹と胸が 50 mm 離れ（`HipVariantProbe.Gaps`）、腰が先に回った勢いは柔らかいバネの伸びに
    /// 呑まれて胸へ届かなかった（骨盤の回旋筋を 0.4〜1.6 倍に掃いても当たりの胴の角運動量が平ら、相手へ渡った運動量は 23.5 → 19.7 kg·m/s と減った）。
    /// 実際の背骨は椎間板と靭帯で関節が開かない。20 Hz（肩 45 Hz と合わせて）で開きは 22・16 mm、当たりの胴（骨盤＋腹＋胸）の角運動量は腰 0.4 倍 → 1.6 倍で
    /// 2.74 → 3.13 kg·m²/s（溜め 30 通りの平均、1.3 倍だけ 2.94 へ下がり厳密には単調でない。PHYSICS_FOUNDATION_PLAN §9 の表）。肘と同じ 45 Hz なら開きは 7・5 mm まで閉じるが、細い体（太さ 0.6）が
    /// 構えて立つだけで胴ごと左右へ 4 Hz で揺れ続けた（骨盤だけへ外から掛ける起こすバネが、固くつながった上体の慣性で効かせると発振する。30 Hz でも出る）:
    /// 段 3 でその外の補助を関節トルクへ移すまで 20 Hz に留める（PHYSICS_FOUNDATION_PLAN §9）。首は意識のモデル（体の版 109）を測り直すまで既定のまま。
    /// </summary>
    public float SpineJointHz { get; init; } = 20f;

    /// <summary>
    /// 肩の関節の位置の拘束と、傾き・ねじりの止めのバネの固さ [Hz]（体の版 110、段 2a）。既定 8.94 Hz では右ストレートの間に肩の 2 点が 32 mm（打つ側）・
    /// 46〜89 mm（引く側）離れ、胸の回りが腕へ遅れて伝わった。肩も関節包と靭帯で開かないので肘と同じ固さ（開き 3〜7 mm）。
    /// </summary>
    public float ShoulderJointHz { get; init; } = 45f;

    /// <summary>
    /// 首の関節の位置の拘束と、傾き・ねじりの止めのバネの固さ [Hz]。物理エンジンの既定 8.94 Hz のまま（頭の回りと意識のモデル、体の版 109 の値をこの固さで決めた）。
    /// </summary>
    public float NeckJointHz { get; init; } = 8.937f;

    /// <summary>
    /// 脚（股・膝・足首）の関節の位置の拘束の固さ [Hz]。0 は今まで通り（股・膝 8.94 Hz、足首 10.72 Hz）。脚が体重を持つ（<see cref="JointGravityTorqueShare"/> が大きい）と、
    /// 重さが柔らかい拘束を通って関節が開く: s = 1 の LoadGaitStep は立っているだけで膝・足首が 3〜7 cm 開き、動き出しで 7〜8 cm（ユーザーの指摘「脚がせん断するように
    /// 関節からずれて離れる」、docs/plans/PHYSICS_FOUNDATION_PLAN.md §14）。つま先・肘・肩・背骨と同じ現象（<see cref="ToeHingeHz"/> の注釈）なので同じ考えで固くする。
    /// 固くすると立つ・歩く・起き上がるが変わる（TOE_GAP_STUDY）ので、既定は 0 のまま、測って採った設定だけが上げる。
    /// </summary>
    public float LegJointHz { get; init; }

    /// <summary>股の位置の拘束の固さ [Hz]。0 は <see cref="LegJointHz"/>（それも 0 なら 8.94 Hz）。関節ごとに 1 つずつ固くして効きを測るための口（地図 V11・P3）。</summary>
    public float HipJointHz { get; init; }

    /// <summary>膝の位置の拘束の固さ [Hz]。0 は <see cref="LegJointHz"/>（それも 0 なら 8.94 Hz）。</summary>
    public float KneeJointHz { get; init; }

    /// <summary>足首の位置の拘束の固さ [Hz]。0 は <see cref="LegJointHz"/>（それも 0 なら 10.72 Hz）。</summary>
    public float AnkleJointHz { get; init; }

    /// <summary>
    /// 足首の可動域の限界（swing・twist）のバネの固さ [Hz]。0 は今まで通り（swing 4.77 Hz・twist 7.15 Hz）。柔らかい限界は、足首が限界を超えて曲がり（足が変な向きに曲がる）、
    /// 足裏の向きが体重で逃げる。位置の拘束と同じ現象なので <see cref="LegJointHz"/> と同じ考えで固くする（docs/plans/LOCOMOTION_LAYER_PLAN.md §4）。
    /// </summary>
    public float AnkleLimitHz { get; init; }

    /// <summary>
    /// 足首の内返し・外返しの筋の上限が、足首の底屈・背屈の上限（<see cref="AnkleMaxTorque"/>）の何倍か。足首の内返し・外返しは受け身の関節（<c>HumanoidRagdoll.AnkleJoint</c>）で、
    /// 左右の圧力中心を動かす筋が無かった。人の足首の外返し・内返しの最大のトルクは底屈の 2〜3 割（一般に知られた値の範囲。この体で測り直す）なので 0.25。
    /// 関節トルクの入口（<see cref="Fighter.ApplyJointTorque"/>）で駆動する。
    /// </summary>
    public float AnkleRollTorqueRatio { get; init; } = 0.25f;

    /// <summary>
    /// 立っている間、脛を床の当たりから外す（既定 偽。docs/plans/LOCOMOTION_LAYER_PLAN.md §4 の 2 行目。実験の結果は PHYSICS_FOUNDATION_PLAN §15）。
    /// 脛の衝突の箱の下の面は足首の高さ（立って平らな足で床から約 3 cm）にあり、脛が傾くと角が床に届いて体重を受けた（脛 9〜54%）。実際の足首は靴（足）の中で、床に触れるのは足。
    /// 倒れたとき（立っていないとき）は戻し、脛が床に触れる。<b>今の制御（脛を床の支えにして歩く）では後退が崩れた</b>ので、足裏だけで立つ層の設定の中でだけ入れる。
    /// 立っている / いないで分ける近道（docs/DEBT.md「脛の当たり」）。直す向きは、脛の衝突の形の下の端を足首の点より上で丸めること。
    /// </summary>
    public bool ShinClearsFloor { get; init; }

    /// <summary>
    /// 重心と足裏の層（docs/plans/LOCOMOTION_LAYER_PLAN.md）の設定。null = 層なし（既定。今までの立ち方）。あれば、立っている間、層が足裏の点へ配った床の力と姿勢の PD を
    /// 脚の関節トルクで掛ける（外の補助は使わない設定と組んで使う: <see cref="LocomotionStand"/>）。設定は記録の頭（<c>Tuning</c> の JSON）に入るので、試合を再現できる。
    /// </summary>
    public Locomotion.LocomotionTuning? Locomotion { get; init; }


    /// <summary>
    /// つま先の蝶番（母指球でかかと側とつま先をつなぐ位置の拘束）のバネの固さ [Hz]。肘と同じ現象（関節の位置の拘束が柔らかいと、速く振られた先の部位が離れる）
    /// なので同じ考えで決める。2026-11-25 まで 10.72 Hz（人形の単位の 18 Hz を相似で写した値）で、蹴りで足を振ると、つま先が母指球の点から 9〜44 cm 離れた
    /// （ユーザーの指摘「つま先がかかとから離れる。蹴りで大きな隙間ができる」。ToeGapProbe）。実際の足は靭帯と腱で母指球が開かない。
    /// 足首・膝・股の位置の拘束も同じく柔らかく蹴りで開く（足首 7〜17 cm）が、固くすると体を支える脚の動きが変わり、立つ・歩く・起き上がるテストが 15〜27 外れたので、
    /// 今はつま先だけ（docs/plans/TOE_GAP_STUDY.md）。
    /// </summary>
    public float ToeHingeHz { get; init; } = 45f;


    /// <summary>靭帯が切れるまでの伸び [rad]（過伸展がこれだけ増えたら切れる。約 20°。靭帯の破断のひずみは降伏のおよそ 2 倍）。</summary>
    public float LigamentRuptureStretch { get; init; } = 0.35f;

    /// <summary>靭帯が切れた肘が、元の下限からさらに反れる角度 [rad]（骨と残りの組織が止める所。約 50°）。</summary>
    public float LigamentTornTravel { get; init; } = 0.87f;

    // ── 掴み・投げ
    public float GrabRadius { get; init; } = 0.113f;
    public float GrabBreakForce { get; init; } = 2600f;
    public float GrabbedDriveScale { get; init; } = 0.55f;

    // ── 状態
    public float FallUprightness { get; init; } = 0.4f;
    public float FallGrace { get; init; } = 0.252f;
    public float CollapseDuration { get; init; } = 0.503f;
    public float DownDriveScale { get; init; } = 0.05f;

    /// <summary>
    /// 床から立つ高さまで腰を上げきるのにかかる時間 [s]（意識がはっきりしているとき）。倒れている間も常に立とうとし、
    /// 腰を上げられる高さ（<see cref="Fighter.StandReach"/>）までこの速さで上げる。意識が戻る速さより遅くは上がらない。
    /// </summary>
    public float RiseTime { get; init; } = 4.196f;

    /// <summary>倒れている間、骨盤が立つ高さのこの割合より低ければ床にいる（Down）、高ければ起き上がる途中（GettingUp）。審判のダウンの判定には使わない（<see cref="DownFaintTime"/>）。</summary>
    public float DownHeightRatio { get; init; } = 0.55f;

    /// <summary>骨盤が立つ高さのこの割合まで戻り、上体が <see cref="RecoverUprightness"/> まで起きたら、立ち直った。</summary>
    public float RecoverHeightRatio { get; init; } = 0.85f;

    /// <summary>立ち直りの判定に要る、立った姿勢を保つ時間 [s]（起き上がる途中で一瞬届いただけでは立ち直らない）。</summary>
    public float RecoverHold { get; init; } = 0.503f;

    public float RecoverUprightness { get; init; } = 0.78f;
    public float NoGroundFallTime { get; init; } = 0.671f;

    // ── ボクセルの体: 打撃で削れ、動きに響き、骨が断たれたら落ち、臓器が壊れたら死ぬ（Voxels/BoxerBody）
    /// <summary>ボクセル 1 個の大きさの目安 [m]（部位の箱をこれに近い大きさで割り切る）。</summary>
    public float VoxelSize { get; init; } = 0.01408f;
    /// <summary>
    /// ダメージ 1 あたりに削る量（肉 1 ボクセル = 1。骨は 8、臓器は 1.2〜1.4）。試合の打撃は運動エネルギーから削る量を決める（<see cref="CarvePerJoule"/>）ので、
    /// これは削る量を渡さずにダメージだけで削るとき（テストや道具）に使う。
    /// </summary>
    public float CarvePerDamage { get; init; } = 4.3f;
    /// <summary>削れたボクセルが飛び散る速さ [m/s]（人形の 0.8 m/s を相似で人の大きさへ）。</summary>
    public float ChipSpeed { get; init; } = 1.343f;
    /// <summary>飛び散った破片にかかる重力の倍率（1 = 実際の重力。小さいほどふわりと長く舞う）。</summary>
    public float DebrisGravityScale { get; init; } = 0.35f;
    /// <summary>
    /// 運動エネルギー 1 J あたりに削る量（肉 1 ボクセル = 1）。削る量は拳の運動エネルギー（½ × 乗った質量 × 速さ²）に比例する:
    /// 体重の乗った速い 1 発ほど急に深く掘れ、手打ちはほとんど掘れない（非線形）。硬い頭蓋（骨）が、その奥の脳までの壁になる。
    /// 頭を人の比率（<see cref="HeadScale"/> 0.8）に小さくしたとき、正面への重い 1 発で脳が削れる割合が変わらないよう 45 → 12 にした（人形の単位。人の大きさで 0.426）。
    /// </summary>
    public float CarvePerJoule { get; init; } = 0.426f;

    /// <summary>1 発で削る量の上限（約 280 J ぶん。速さの測り違いのような外れの 1 発が、腕を丸ごと削らないように）。</summary>
    public float MaxCarve { get; init; } = 120f;

    /// <summary>
    /// 床に落ちた衝撃で潰す量の、拳の打撃（<see cref="CarvePerJoule"/>）に対する割合。床は平らで広い（拳より圧力が小さい）ので、
    /// 同じエネルギーでも潰れは浅い（キャンバスと詰め物の分も）。手で決めた値（docs/GRAPPLING.md §9）。
    /// </summary>
    public float CanvasCarveShare { get; init; } = 0.3f;

    /// <summary>床に落ちた衝撃で潰す量がこれ（ボクセル）より小さければ何もしない（座り込む・手を着く程度の当たり）。</summary>
    public float CanvasMinCarve { get; init; } = 0.5f;

    /// <summary>
    /// 打撃で相手へ運ぶ体の運動量のうち、当たった部位に残る（当たった点に掛かる）割合の上限。残りは全身を押す。
    /// 部位に残る分は頭を首の上でのけぞらせ、急所（あご・こめかみ）のように回転の中心から外れた所では頭を強くねじる。
    /// </summary>
    public float StrikeShare { get; init; } = 0.55f;

    /// <summary>
    /// 部位に残る割合が <see cref="StrikeShare"/> に達する拳の速さ [m/s]。これより遅い拳では速さに比例して減る:
    /// 部位に残る運動量は m v² に比例し（非線形）、速く振り抜いた 1 発ほど頭が持っていかれる。
    /// </summary>
    public float FullStrikeSpeed { get; init; } = 4.196f;

    /// <summary>打撃で当たった部位に残す運動量が、その部位に与える速さの上限 [m/s]（拳の速さの測り違いで部位を飛ばさない）。</summary>
    public float MaxStrikeSpeed { get; init; } = 10.07f;

    /// <summary>
    /// 意識を全部飛ばす、頭の回転の速さ [rad/s]（<see cref="Fighter.TwistHead"/>: 脳しんとう = (頭が得た回転の速さ ÷ この値)²。頭の回りは首と胴につながった体として解く:
    /// <see cref="Fighter.HeadSpinOf"/>）。拳・蹴り・肘・武器・床に頭を打った衝撃で 1 つの値。続けて受けた分は足し合わさり、<see cref="ConcussionRecoveryRate"/> で抜ける。
    /// 実物の目安（体の版 109、2026-11-29）: 脳しんとう（意識を失わないものが大半）の 50 % の危険が頭の回りの速さ 28.3 rad/s（Rowson ほか 2012、アメフトの 57 件の脳しんとう）、
    /// 意識を失う脳しんとうの始まりの 50 % が 50 rad/s 付近（Ommaya ほか 1970、霊長類から人へ換算）。28.3 rad/s で張りが抜け始める線（意識 0.75 = 脳しんとう 0.25）、
    /// 50 rad/s で意識の途切れる線（0.3 = 脳しんとう 0.7）に来るのは、この値が 57〜60 rad/s のとき（実物の人の値 58）。
    /// ここではその 58 に、この体の拳の速さの実物との比 0.66（打ち出しの最高速 6.04 m/s ÷ オリンピックの選手の平均 9.14 m/s、Walilko ほか 2005）を掛けて 38 にした
    /// （頭の回りは拳の速さに比例するので、遅い拳のままでも同じ当たり方で同じだけ効く。近道: docs/DEBT.md「意識」。拳が実物の速さになったら 58 へ戻す）。
    /// 測った値（ボット 4 組・使っていない種 4〜9 × 標準の決まりの試合、抜ける速さ 0.0208）: 頭への 1 発の回りは中央 7.8・p90 18.6・最大 42.5 rad/s、
    /// 1 発で意識を落とした（脳しんとうが一度に 0.7 以上）のは頭への当たり 392 回中 11 回、K.O. 58 %（決着の中央 88 秒）・ダウン 1.25 回/試合。
    /// 108 まで（頭を自由な剛体として回し 23.83）は、頭への当たりの 8 割が 1 発で意識を落とし、全試合が K.O.（中央 26 秒）だった。
    /// 無限大にすると脳しんとうは起きない（調べもの・ドリル用）。
    /// </summary>
    public float ConcussionSpin { get; init; } = 38f;

    /// <summary>
    /// 脳しんとうから意識が戻る速さ [意識/秒]（一定）。標準の体（<see cref="Default"/>）は 0.0208: ふらつく程度（0.25）は 12 秒で抜け、1 発で意識を全部飛ばされた体（1.0）は
    /// 立ち直れる線（0.3）まで 14 秒、はっきりするまで 48 秒（ボクシングの K.O. は数秒〜1 分ほど意識が戻らず、効いた選手はそのラウンドの間ふらつく）。
    /// 戻りが速いと当たりが重ならない（0.0834 では使っていない種 4〜9 の 24 試合で K.O. 0）。
    /// </summary>
    public float ConcussionRecoveryRate { get; init; } = 0.0417f;

    /// <summary>意識がこの値を下回ると体の張りが抜け始める（腰が落ち、ガードが下がる）。</summary>
    public float FullToneConsciousness { get; init; } = 0.75f;

    /// <summary>意識が途切れる手前（<see cref="KnockoutConsciousness"/> のすぐ上）で残る体の張り。腰は大きく落ちるが立っていられる。</summary>
    public float FaintTone { get; init; } = 0.5f;

    /// <summary>意識が途切れる手前（張りが <see cref="FaintTone"/>）で腰が落ちる量（立つ高さに対する割合）。床で起き上がろうとする体だけに効く（2026-12-23）: 足で立っている間の腰落ちは、脳の働きと釣り合い（<see cref="BrainSway"/>・<see cref="BrainStanceShare"/>）が切のときだけこの値で、入っていれば <c>Fighter.SteadyReach</c> が出す。</summary>
    public float FaintSag { get; init; } = 0.25f;

    /// <summary>
    /// 意識が途切れる手前で、拳を目標へ運ぶ力に残る割合（体の張りに加えて）。腕を上げていられず、ガードが重さで下がる
    /// （拳の目標はずらさない: VR の自分の手から拳がずれない。力が弱いだけなので、遅れて付いていく）。
    /// </summary>
    public float FaintArmStrength { get; init; } = 0.3f;

    /// <summary>
    /// 意識がこの値を下回ると、張りは <see cref="FaintTone"/> から <see cref="LimpConsciousness"/> で 0 へ抜けていき、
    /// 腰を上げられる高さも膝立ち・座り込み・床へと下がる（段階でなく連続）。
    /// </summary>
    public float KnockoutConsciousness { get; init; } = 0.3f;

    /// <summary>
    /// 脳の働きと釣り合い（<c>Fighter.BrainBalance.cs</c>）: 感じる鉛直の誤差の大きさ（標準偏差）[rad]、脳の働きの不足（1 − 意識）1 あたり。0 で切。
    /// 健康な人が目を閉じて感じる鉛直の誤差は 1〜2°。
    /// 0.87（50°）は、気づいて直す分（<see cref="BrainRighting"/>）を引いた後に残る体の傾きが、直さないときの 35°（ユーザーが選んだ見た目）と同じになる値（<c>BrainStruggleProbe</c>）。
    /// </summary>
    public float BrainSway { get; init; } = 0.87f;

    /// <summary>感じる鉛直がさまよう時定数 [s]（<see cref="BrainSway"/>）。</summary>
    public float BrainSwaySeconds { get; init; } = 0.5f;

    /// <summary>重心の速さを感じる遅れ [s]、脳の働きの不足 1 あたり。0 で遅れない。</summary>
    public float BrainBalanceLag { get; init; } = 0.3f;

    /// <summary>重心の揺れ（2σ）を収める支えの半分の長さの、足の裏（かかと〜つま先）の半分に対する割合（前後に開いた足の分だけ 1 より大きい）。</summary>
    public float BrainStanceShare { get; init; } = 4.5f;

    /// <summary>支えの外へ流れた体を取り戻せる距離（<see cref="SupportRecovery"/>）を、脳の働きの不足 1 あたり奪う割合。0 で切。</summary>
    public float BrainRecoveryLoss { get; init; } = 1.1f;

    /// <summary>
    /// 崩れかけに気づいて感じ方を直す速さ [1/s]（<c>Fighter.BrainBalance.cs</c>）: 捕捉点が足の縁にあるとき、足の裏の感覚が感じる鉛直の誤差を 1 秒にこの倍だけ直す。
    /// 直すのは <see cref="BrainReactionSeconds"/> と <see cref="BrainBalanceLag"/> だけ前に感じた誤差なので、速いほど戻しすぎて反対へ振れる。0 で切（誤差に従って流れるだけ）。
    /// </summary>
    public float BrainRighting { get; init; } = 9f;

    /// <summary>崩れかけに気づくまでの時間 [s]（はっきりしている人の姿勢の反応が 0.1〜0.2 秒）。脳の働きの不足の分は <see cref="BrainBalanceLag"/> を足す。</summary>
    public float BrainReactionSeconds { get; init; } = 0.12f;

    /// <summary>崩れかけに気づいて踏ん張る間、抜けた体の張り（1 − <c>Fighter.Tone</c>）のうち取り戻す割合。0 で切。</summary>
    public float BrainBrace { get; init; } = 0.9f;

    /// <summary>踏ん張りが抜けていく時定数 [s]（入るのは速く、抜けるのは遅い）。</summary>
    public float BrainBraceSeconds { get; init; } = 0.6f;

    /// <summary>崩れかけていない間に残る腰落ちの割合（崩れかけた瞬間の腰落ち = 1）。小さいほど、崩れかけて沈み、立て直して押し上げる上下が大きい。1 で上下しない。</summary>
    public float BrainSteadySag { get; init; } = 0.3f;

    /// <summary>脳しんとうが本人の見え（読みの遅れ・ぶれ）を奪う割合（脳しんとう 1 あたり）。0 で切。</summary>
    public float BrainSightLoss { get; init; } = 1f;

    /// <summary>意識がこの値を下回ると張りは 0（全身の力が抜けて床に伸びる）。</summary>
    public float LimpConsciousness { get; init; } = 0.12f;

    /// <summary>
    /// 倒れている間の「起き上がろうとする試み」の強さ: 試みの山で、体の張りに足される量（張りが満ちていない分 1 − Tone に対する割合）。
    /// 意識が少しでもあれば体は動く: 張りが 0 の意識の浅いところ（<see cref="LimpConsciousness"/> 未満）でも、試みの間だけ体が張って
    /// 腕・頭・腰がわずかに動き、すぐ抜ける。意識が深いほど（<see cref="KnockoutConsciousness"/> へ近いほど）試みは強く・頻繁になる。
    /// </summary>
    public float StirTone { get; init; } = 0.45f;

    /// <summary>試みの山で、腰を上げようとする高さ（<see cref="Fighter.Rise"/>）に足す上限（立つ高さに対する割合）。保てない高さまで持ち上げようとして崩れる。</summary>
    public float StirReach { get; init; } = 0.3f;

    /// <summary>意識がわずかなときの試みの間隔 [s]。<see cref="StillSpeed"/> の静止で K.O. にする時間（<c>BoxingGame.StillKoSeconds</c>）より短くする（意識があれば必ずその間に動く）。</summary>
    public float StirPeriodSlow { get; init; } = 4.364f;

    /// <summary>意識が <see cref="KnockoutConsciousness"/> 以上のときの試みの間隔 [s]。</summary>
    public float StirPeriodFast { get; init; } = 2.182f;

    /// <summary>1 回の試みが力を込めている長さの、間隔に対する割合（残りは力を抜いて休む）。</summary>
    public float StirDuty { get; init; } = 0.55f;

    /// <summary>試みの間隔を毎回ずらす幅（±割合）。決まった拍子で動くと人に見えない。ずれは体ごとの決まった数列（種なしの乱数は使わない）。</summary>
    public float StirJitter { get; init; } = 0.3f;

    /// <summary>
    /// 体が「動いていない」とみなす速さ [m/s]: 全部位の重心の速さの最大がこれ未満。1 秒に 2.5 cm（目で動きと分からない程度）。
    /// 審判が見て判断する量（ルールの値）。
    /// </summary>
    public float StillSpeed { get; init; } = 0.0252f;

    /// <summary>倒れている間に手を着く所: 肩の真下からの前への距離（腕の長さに対する割合）。膝の前に手を着いて体を支える位置。</summary>
    public float PostReach { get; init; } = 0.35f;

    /// <summary>起き上がろうとする試みの山で、手を床より下へ押し込む量（腕の長さに対する割合 × 試みの強さ）。床を押して体を持ち上げる。</summary>
    public float PostPress { get; init; } = 0.15f;

    // ── 呼吸と循環（2026-11-18。全身で 1 つの蓄えから、部位ごとの酸素の蓄え・血管・心臓・肺へ。Fighter.Stamina.cs の先頭に全体の説明）──

    /// <summary>
    /// 筋肉 1 kg あたりの酸素の蓄え [J/kg]（筋肉の中の酸素と、それで作り直せるエネルギーを仕事に直した量。部位の蓄え = これ × 部位の質量 × 残った筋肉）。
    /// 拳を目標へ押す力がした仕事・保持の分（<see cref="IsometricCost"/>）・歩いて体を運ぶ分（<see cref="WalkCost"/>）が、その仕事をした部位の蓄えから出ていく。
    /// 2113 J/kg（人形の単位で 750 J/kg。基準体格の腕 3.3 kg で 6970 J）: 測った仕事の分け方（OxygenSplitProbe、人形の単位: 弱強の全力の連打で腕 1 本 14〜22 W、
    /// 脚 2 W・胴 1.5 W、ボット同士の 1 分で腕 1 本 1〜3 W。人の大きさでは × 16.8）と、ユーザーの目標（全力の連打が 10 秒、力が落ちながらさらに 10 秒。人の大きさで 17 秒ずつ）から。
    /// StaminaRushTests（種 3、人形の単位）で拳の速さ 0〜10 秒 2.81・10〜20 秒 2.18・20〜30 秒 1.70 m/s。360 J/kg・600 J/kg（人形の単位）では始めの 10 秒の中で腕が尽きた（2.18・2.69 m/s）。
    /// 脚と胴は同じ 1 kg あたりで大きい蓄えになるが、脚の関節のサーボの仕事をまだ数えていない（docs/DEBT.md）ので、ほとんど減らない。
    /// 2026-11-27（物理 106、胴の震えを止めた）: 1300 → 1200。震えが止まって胴がよく回るようになり（連打の 5 秒で胴の酸素 0.41 → 0.22）、腕に残る酸素が増えて
    /// 5〜10 秒の拳が鈍らなくなった（満タンの 0.75 → 0.82 倍）。ユーザーの仕様（5 秒全力・次の 5 秒で鈍る）に合わせ直した: 1200 で 5.50・4.05・2.61・2.20 m/s
    /// （種 3〜5 の平均、UprightSeedProbe.RushStore。1300 は 5.46・4.50・2.82・2.55、1100 は 5.58・3.76・2.66・2.48）。
    /// </summary>
    public float OxygenStorePerKg { get; init; } = 1200f;

    /// <summary>
    /// 筋肉 1 kg あたりの血管の太さ [W/kg]: 休んでいる部位へ中枢から届けられる酸素の速さの上限（部位の血管の流れ = これ × 部位の質量 × 残った筋肉 × 持久力）。
    /// 75.5 W/kg（人形の単位で 45 W/kg。基準体格の腕で 250 W、働いている腕へは <see cref="VesselWorkingShare"/> 倍の 112 W）: ラウンドの間の 17 秒で空の両腕が 6 割ほど戻る
    /// （StaminaTempoTests、人形の単位: 10 秒 59 %・16 秒 95 %）。片手の強い 1 発を 0.5 秒ごと（腕 1 本 146 W）なら 50 秒で 7 割残る。
    /// </summary>
    public float VesselPowerPerKg { get; init; } = 100f;

    /// <summary>
    /// 心臓が全部位へ送れる酸素の速さの合計 [W]（基準体格、心臓が無傷のとき。筋肉の量の比と心臓の働きに比例）。900 W（2026-11-22 に 504 W から: 胴の筋の仕事を数え、
    /// 胴も蓄えを戻すようになったので、空の両腕が休んで戻る速さ（330 W × 2）に胴の血管（約 210 W）を足した）。全力の連打（両腕 112 W × 2 + 脚・胴 67 W）より上なので、無傷の心臓は戦っている間はボトルネックにならず、
    /// 心臓が傷むと腕の戻りがすぐ心臓で止まる。
    /// </summary>
    public float HeartPower { get; init; } = 900f;

    /// <summary>
    /// 肺が血へ酸素を取り込める速さ [W]（基準体格、肺が無傷のとき。筋肉の量の比・肺の働き・頸の脊髄に比例）。950 W（2026-11-22 に 537 W から、心臓 900 W に合わせて。元は人形の単位で 32 W）: 無傷なら心臓より少し上
    /// （ふつうは肺がボトルネックにならない）。肺が傷む・息が詰まると血の酸素が減り、心臓が送れる分が肺の速さまで落ちる。
    /// </summary>
    public float LungPower { get; init; } = 950f;

    /// <summary>
    /// 血の酸素の蓄え [J]（基準体格）: 肺と部位のあいだのため。845 J（人形の単位で 30 J）: 心臓が全力で送って 1.7 秒ほど。小さいので、肺が追いつかなければすぐ空になり、
    /// 打たれて横隔膜が痙攣する（<see cref="ReflexPressureShare"/>）と、取り込みが止まってここが減る。
    /// </summary>
    public float BloodOxygenStore { get; init; } = 845.1f;

    /// <summary>
    /// 実際にした仕事の仕事率 P をならす時間 [s]（回復を決める P の指数平均）。1.68 秒（人形の単位で 1 秒）: 数発の連打の分が残り、手を止めると 2〜3 秒で抜ける。
    /// 以前の 2 秒は、空になってから構え直しても回復が始まるまで数秒かかった（2026-11-15 の測定）。
    /// </summary>
    public float StaminaRecoveryWindow { get; init; } = 1.678f;

    /// <summary>
    /// 働いている筋肉へ流れる割合: 縮んだ筋肉は自分の血管を押しつぶすので、部位の直近の仕事率が kV（V は休んだときの流れ）に届くと、流れは kV まで下がる
    /// （その間は V から直線に下がる）。kV より軽い仕事では蓄えが減らず、重い仕事ではその差で減る（運動生理の臨界パワーを部位ごとにしたもの）。
    /// 0.45（前の全身のモデルの臨界パワーの割合と同じ。基準体格の腕で 112 W）。
    /// </summary>
    public float VesselWorkingShare { get; init; } = 0.45f;

    /// <summary>
    /// 持久の蓄え [J]（基準体格）: 試合でした筋肉の仕事の合計がこれだけになると、心肺の供給と臨界パワーが 1/e に落ちる（<see cref="Fighter.Endurance"/>。
    /// 筋肉の糖が減っていく近似。ラウンドの間では戻らない）。1 ラウンド目は全力で動け、3 ラウンド目には疲れやすくなる長さに合わせる（StaminaFeelProbe）。
    /// </summary>
    public float StaminaEndurance { get; init; } = 42250f;

    /// <summary>低残量で蓄えを放出する時間 [s]。0.34 秒（打ち出し程度）へ連続に制限する。余裕があれば瞬発力として蓄え全量を使える。</summary>
    public float StaminaReleaseWindow { get; init; } = 0.336f;

    /// <summary>
    /// 筋の努力（トルク）をならす時間 [s]（酸素の仕事を数えるとき）。0.03 秒: 筋の活性化（<see cref="MuscleActivationTime"/> 15 ms・<see cref="MuscleDeactivationTime"/> 60 ms）の間。
    /// 歩ごとの PD のぶれ（120 Hz 付近）は追従できないので落ち、パンチの動き（数 Hz）は残る（2026-11-22、TrunkWorkProbe: ならさないと立つだけで胴が 2.8 kW の正の仕事を溜めた）。
    /// </summary>
    public float MuscleEffortWindow { get; init; } = 0.05f;

    /// <summary>
    /// 胴の質量のうち、回す・支える筋の割合（胴の酸素の蓄えと血管の元の質量に掛ける）。胴の大半は骨・内臓・脂肪で、骨盤と胴を回す筋（腹斜筋・多裂筋・臀筋）はその一部。
    /// 0.06（2026-11-22、TrunkWorkProbe: 弱強の全力の連打で胴の仕事は約 340 W。質量そのままだと 74 kJ の蓄えで、20 秒打っても 1 割も減らない。
    /// 腕の連打が 5 秒で落ち、胴がそのあとの数秒で追って落ちるよう、測って決めた値。教科書の筋の割合ではなく、合わせた値）。
    /// </summary>
    public float TrunkMuscleShare { get; init; } = 0.06f;

    /// <summary>
    /// 息が上がったとき（<see cref="Fighter.Winded"/> = 1）に、気道を開く体の反射が首を反らす角度 [rad]（首の筋の目標。頭は首のバネで追うので、打たれれば崩れる）。
    /// 0.35（20°）: 激しい運動のあとにあごが上がる、肩で息をする姿勢の程度。安静（Winded 0）では反らさない。
    /// </summary>
    public float ChinReflexRadians { get; init; } = 0.35f;

    /// <summary>
    /// 呼吸の筋（横隔膜・肋間筋）が、吸うときに胸を反らす最大のトルク [N·m]（胸と腹の関節に入れる周期の力。深さは Winded に比例し、安静では出さない）。
    /// 胴の関節の筋のばね（約 320 N·m/rad）で追う胸が数度ゆれる大きさ。胴の仕事として酸素に数える。
    /// </summary>
    public float BreathTorque { get; init; } = 30f;

    /// <summary>胴の回旋筋のてこの腕 [m]（等尺性の費用で、トルクを筋の力に直す。腹斜筋・脊柱起立筋は背骨から 12 cm ほど）。</summary>
    public float TrunkMuscleArm { get; init; } = 0.12f;

    /// <summary>1 歩の仕事予算のうち肩・肘・手首サーボに先に取り置く割合。残りは両拳の PD・移送が共用する。</summary>
    public float StaminaServoShare { get; init; } = 0.5f;

    /// <summary>力を出し続けるだけで使うエネルギー [J/(N·s)]: 筋肉は動かなくても力を保つのにエネルギーを使う（構えた腕を上げているだけで疲れる）。</summary>
    public float IsometricCost { get; init; } = 0.00671f;

    /// <summary>体を水平に運ぶのに使うエネルギー [J/(kg·m)]（足を運ぶ仕事の近似）。</summary>
    public float WalkCost { get; init; } = 0.15f; // [J/(kg·m)] = [m/s²] なので相似で変わらない

    /// <summary>
    /// 駆動をスタミナの仕事予算で制限するか。偽は VR 調整と比較実験用の明示的な例外（出入りは計測する）。
    /// 固定の最低筋力 TiredStrength は廃止。立位を支える力は意識で決め、移動指令の水平仕事だけを制限する。
    /// </summary>
    public bool StaminaFatigue { get; init; } = true;

    /// <summary>
    /// スタミナがこれより多い間は筋の駆動割合を落とさない。下回ると蓄えの割合から心肺の供給割合へなめらかに近づく。
    /// 仕事予算そのものは残量によらず常に適用する。0.45（2026-11-17、0.6 から）: 全力のラッシュが蓄えの 55 % を使う 10 秒は落ちず、残りの 10 秒で落ちていく。
    /// </summary>
    public float TiredKnee { get; init; } = 0.45f;

    /// <summary>
    /// プレイヤー（赤コーナー）の体にスタミナの疲れを効かせるか。偽ならプレイヤーの体だけ <see cref="StaminaFatigue"/> = false で作る
    /// （スタミナは数えるが、腕の力は落ちない）。VR は手触りの調整が終わるまで偽（2026-11-12 のユーザーの決定。CLAUDE.md §8 の例外）。
    /// 調整値に入れておくと、記録（TuningJson）に残って再生でも同じになる。
    /// </summary>
    public bool PlayerFatigue { get; init; } = true;

    // ── 体の中へ届く圧力（Voxels/BoxerBody.Pressure.cs。傷みは材料の値だけで決まる（Materials/MaterialTable.cs））──

    /// <summary>
    /// 臓器の神経が鳴り始める圧力の、組織が壊れる強さに対する割合（<see cref="Voxels.BoxerBody.Feel"/>）。痛みは組織が傷む前に来る: 壊れる強さの 3 分の 1 ほどの伸びで神経が鳴るとした仮の値。
    /// 0.35 なら、肝臓の高さへまっすぐ入った 48 J（強めの 1 発）で反射が約 0.57、200 J でほぼいっぱい、15 J で約 0.23（docs/arena/body_blow_2026-12-25.md）。
    /// </summary>
    public float ReflexPressureShare { get; init; } = 0.35f;

    /// <summary>神経の反射（腹の張りが抜ける・横隔膜が痙攣する）が鎮まる時定数 [s]。みぞおち・肝臓への 1 発は、数秒から 1 分ほどで息と脚が戻る（その間の下の方）。</summary>
    public float ReflexFadeSeconds { get; init; } = 8f;

    /// <summary>
    /// 腹を打たれた体が丸まる反射（腹筋のこわばり）が、腹と胸の関節を前へ折る最大のトルク [N·m]（反射がいっぱいのとき。<see cref="Voxels.BoxerBody.BellyReflex"/> に比例）。
    /// 腹筋が出せる力（成人男性の体幹の屈曲 約 200 N·m）の 4 割。
    /// </summary>
    public float GuardingTorque { get; init; } = 80f;

    /// <summary>胴の臓器がこの割合だけ削られるごとに、その臓器の働きが半分になる（脳の <see cref="BrainHalvingLoss"/> と同じ形）。</summary>
    public float OrganHalvingLoss { get; init; } = 0.2f;

    /// <summary>
    /// 腹（肝臓と腸）の働きが 0 のとき、体の張り（<see cref="Fighter.Tone"/>）に残る割合。肝臓を打たれると意識はあっても膝から力が抜ける
    /// （リバーブロー）。働きに比例して戻る。
    /// </summary>
    public float CoreToneFloor { get; init; } = 0.25f;

    /// <summary>
    /// 中腰でまだ立っている体の意識が <see cref="KnockoutConsciousness"/> を下回ったまま、これだけ続いたらダウン（審判の判断の値:
    /// 2026-11-13、ユーザーの指定で 4 秒。人の大きさの時間で 6.7 秒）。それまでは相手が攻め続けてよい。足の裏以外がマットに着いた・倒れたら、待たずにすぐダウン。
    /// </summary>
    public float DownFaintTime { get; init; } = 6.713f;

    /// <summary>
    /// 足の裏以外（膝・すね・腿・尻・背中・手・頭…）が床から受ける垂直抗力の、体重に対する割合（<see cref="Fighter.NonFootBearing"/>）がこの値以上になったら、倒れたことにする
    /// （ボクシングの規則のノックダウン: 足の裏以外がキャンバスに着いて体重を持った）。0 = 使わない（今までのダウンの規則: マットに着いた・倒れた・意識が <see cref="KnockoutConsciousness"/> を
    /// 切って <see cref="DownFaintTime"/> 待つ。既定の試合はこちら）。使うときは時間の規則（<see cref="DownFaintTime"/>）・マットに着いた形（<see cref="CanvasTouch"/>）・足が浮いた・傾いた時間は使わず、
    /// 体が実際に足の裏以外へ体重を預けたかどうかだけで決める（立っている間・踏み出しの最中は 0。手が床をかすっても、体重を持たなければ倒れない）。
    /// 値の根拠は <see cref="Fighter.NonFootBearing"/> の測り（docs/plans/SUPPORT_PAIR_PLAN.md B7 のダウン）。
    /// </summary>
    public float DownBearingShare { get; init; }

    /// <summary>
    /// マットに「着いた」とみなす、体の部位の下端とマットの間 [m]（3.4 cm: 体のボクセル 2 つ半ほど）。
    /// 腰・上体・腕・拳がこれより低ければダウン（尻もち・倒れ込み・手を突いた）。
    /// </summary>
    public float CanvasTouch { get; init; } = 0.0338f;

    /// <summary>
    /// 脳がこの割合だけ削られるごとに、脳の働き（意識の上限）が半分になる（<see cref="Voxels.BoxerBody.BrainFunction"/>）。
    /// 10%: 10% 削れで 0.5（ふらつく）、20% で 0.25（膝をつく）、30% で 0.125（立てない）、40% で 0.06（起き上がろうともがくだけ）。
    /// </summary>
    public float BrainHalvingLoss { get; init; } = 0.1f;

    /// <summary>臓器がこの割合より少なくなったら死ぬ。</summary>
    public float OrganDeathFraction { get; init; } = 0.5f;

    // ── 出血と脳の酸素（2026-12-16、Fighter.Circulation.cs・docs/VOXEL_DAMAGE.md「出血と脳の酸素」）。値は人の生理学の値。合わせた値は WoundDischarge だけ。

    /// <summary>体重 1 kg あたりの血の量 [m³/kg]: 成人男性 70 ml/kg（教科書の 65〜75 ml/kg の中ほど）。</summary>
    public float BloodVolumePerKg { get; init; } = 70e-6f;

    /// <summary>無傷の平均動脈圧 [Pa]: 93 mmHg（120/80 の平均）。傷から血が噴き出す速さ √(2P/ρ) の元。</summary>
    public float MeanArterialPressure { get; init; } = 12_400f;

    /// <summary>血の密度 [kg/m³]。</summary>
    public float BloodDensity { get; init; } = 1060f;

    /// <summary>大動脈の半径 [m]（成人の上行大動脈の径 25 mm）。動脈の太さは、これと養う組織の流れから Murray の法則で出す。</summary>
    public float AortaRadius { get; init; } = 0.0125f;

    /// <summary>大動脈の半径に対応する安静の心拍出 [m³/s]: 5 L/分。</summary>
    public float ReferenceCardiacOutput { get; init; } = 83e-6f;

    /// <summary>
    /// 傷の流量係数（0..1）: 開いた動脈の断面から、圧で決まる噴き出す速さで出る流れに対する、実際の出血の割合。鋭い穴の流量係数 0.6 に、傷の通り道と
    /// 周りの組織が押さえる（タンポナーデ）分を含めた実効値。0.08 は合わせた値: 大腿動脈が断たれて、手当てが無ければ 2〜3 分で血の 4 割を失う
    /// （外傷学の「大腿動脈の出血で数分で死ぬ」）ように選んだ（docs/DEBT.md「出血と脳の酸素」）。
    /// </summary>
    public float WoundDischarge { get; init; } = 0.08f;

    /// <summary>肺の循環の平均の圧の、体の動脈の圧に対する割合: 15 mmHg ÷ 93 mmHg。肺の傷は太い通り道でも低い圧で出る。</summary>
    public float PulmonaryPressureShare { get; init; } = 0.16f;

    /// <summary>
    /// 断たれきった動脈が縮んでけいれんする分（0..1）: 開き c の出血は c ×（1 − これ × c²）。1 まで断たれると半分、途中まで（c ≈ 0.8）がいちばん多い
    /// （外傷学: 完全に断たれた動脈は縮んで血栓ができやすく、一部の裂け目のほうが出血が続く）。
    /// </summary>
    public float ArteryRetraction { get; init; } = 0.5f;

    /// <summary>
    /// 動脈の壁が弾性の壁（大動脈・頸動脈: 弾性線維が主で、切れても縮まず口が開いたまま）から筋性の壁（上腕・大腿: 平滑筋が主で、切れると縮んで口を閉じる）へ
    /// 移る、心臓からの道のり [m]: 弾性の割合 = 1 / (1 + (道のり / これ)^6)。弾性線維の割合は心臓から離れるほど減り、大動脈から出た太い枝の中で短い間に移る
    /// （生理学の弾性動脈・筋性動脈の別）。0.24 m は、首の頸動脈（道のり 0.18 m: 弾性 0.8）が弾性の側、上腕の真ん中（0.32 m: 0.14）・腿が筋性の側に入る値。
    /// 弾性の割合だけ、断たれた管の縮み（<see cref="ArteryRetraction"/>）が減る。
    /// </summary>
    public float ElasticArteryReach { get; init; } = 0.24f;

    /// <summary>
    /// 弾性の壁の管の口が、外へ大きく開いた傷の中にあるときに増える流量の割合: 流量係数 × (1 + これ × 傷の開き × 弾性の割合)。縮まない口は周りの肉に埋もれず、
    /// 押さえる物（<see cref="WoundDischarge"/> に含めた分）が傷の開きの分だけ無くなる。0.75 は合わせた値: 大きく開いた首の片側の頸動脈で、
    /// 縮みが減る分と合わせて前の 2〜3 倍（1〜2 分で気を失う）。鋭い穴の流量係数 0.6 までには十分な余裕がある。
    /// </summary>
    public float OpenWoundGain { get; init; } = 0.75f;

    /// <summary>細い流れが固まって止まる時定数 [s]: 小さな動脈・毛細血管は 1 分ほどで血小板と血管の収縮で止まる（皮膚の出血時間の 2〜7 分の短い側）。</summary>
    public float ClotSeconds { get; init; } = 60f;

    // ── 休みの応急処置（2026-12-25、Fighter.FirstAid.cs）。

    /// <summary>
    /// 手足に巻いた包帯が傷の口を押す圧 [Pa]: 141 mmHg（圧迫包帯の下の圧を測った平均 141 ± 18 mmHg。Kragh・Aden・Dubick の台上の比べ）。平均動脈圧 93 mmHg より高いので、
    /// 手足の出血は止まる。
    /// </summary>
    public float BandageLimbPressure { get; init; } = 18_800f;

    /// <summary>胴・首・頭に巻いた包帯が押せる圧 [Pa]: 30 mmHg。息と首の血の流れを止めずに締められる程度の見積もり（文献の値は未確認）。動脈の出血は遅くなるだけで止まらない。</summary>
    public float BandageTrunkPressure { get; init; } = 4_000f;

    /// <summary>包帯を巻く値打ちのある傷: 次のラウンドに失わずに済む血が、血の量のこの割合以上（1 % = 成人で約 50 ml。これより細い傷は自分で固まる）。</summary>
    public float BandageWorth { get; init; } = 0.01f;

    /// <summary>添え木を当ててから、手足をまっすぐに戻して板に荷重を預けるまで [s]（この間の曲がりでは板は折れない。見積もり）。</summary>
    public float SplintSettleSeconds { get; init; } = 2f;

    /// <summary>添え木の板の枚数・幅・厚さ・長さ [m]（折れ目の両側に半分ずつ）: 幅 4 cm・厚さ 4 mm・長さ 24 cm の木の板を両脇に。強さ・固さは樫の人の値から出す。</summary>
    public int SplintBoards { get; init; } = 2;

    /// <inheritdoc cref="SplintBoards"/>
    public float SplintWidth { get; init; } = 0.04f;

    /// <inheritdoc cref="SplintBoards"/>
    public float SplintThickness { get; init; } = 0.004f;

    /// <inheritdoc cref="SplintBoards"/>
    public float SplintLength { get; init; } = 0.24f;

    /// <summary>固まりにくさの目安の流れ [m³/s]（1 ml/s）: これより速い流れほど、固まる時定数が比例して長い（太い動脈の噴き出す血は固まらない）。</summary>
    public float ClotFlow { get; init; } = 1e-6f;

    /// <summary>代償で圧を保てる血の喪失の割合: 3 割（ATLS の出血の分類 II まで、収縮期の圧は保たれる）。</summary>
    public float CompensatedLoss { get; init; } = 0.3f;

    /// <summary>代償の範囲で下がる圧の割合: 1 割。</summary>
    public float CompensatedDrop { get; init; } = 0.1f;

    /// <summary>血が心臓を満たせず心臓が止まる喪失の割合: 55%（分類 IV の 4 割を超えると圧が保てず、5〜6 割で心停止）。</summary>
    public float ArrestLoss { get; init; } = 0.55f;

    /// <summary>脳の血の流れの自己調節の下限（平均動脈圧の割合）: 60 mmHg ÷ 93 mmHg。これより上では脳の流れは一定、下では圧に比例して落ちる。</summary>
    public float AutoregulationFloor { get; init; } = 0.65f;

    /// <summary>頭へ入る流れのうち首の動脈（頸動脈）が運ぶ割合: 8 割（残りは背骨の中の椎骨動脈で、ボクセルに無い）。</summary>
    public float CarotidShare { get; init; } = 0.8f;

    /// <summary>
    /// 脳の組織の酸素の蓄えを、無傷の脳が使う速さで使い切る時間 [s]。脳の流れが止まると 6〜10 秒で意識が無くなる（失神・頸の圧迫の観察）: 8 秒で、
    /// 流れが 0 になって 6〜7 秒、無傷の 3 割に落ちて 10 秒ほどで意識がダウンの線を割る（BleedingProbe）。
    /// </summary>
    public float BrainOxygenSeconds { get; init; } = 8f;

    /// <summary>
    /// 心臓の筋肉の酸素の蓄えを、無傷の心臓が使う速さで使い切る時間 [s]（使い方・取り込みの余地は脳と同じ式: <see cref="BrainBasalDemand"/>・<see cref="BrainExtractionReserve"/>）。
    /// 冠動脈の流れが止まると心筋は 1 分ほどで縮めなくなる（虚血の 60 秒で収縮が止まる観察）: 30 秒。</summary>
    public float HeartOxygenSeconds { get; init; } = 30f;

    /// <summary>
    /// 脳が働かなくても使う酸素の割合（無傷の脳の使う量に対する）: 0.4。脳のエネルギーの 5〜6 割はシナプスの働き（電気の活動）に使い、残りは細胞を保つ分
    /// （電気が止まっても使う）。
    /// </summary>
    public float BrainBasalDemand { get; init; } = 0.4f;

    /// <summary>
    /// 組織の酸素が減ったときに血から取り込む割合を増やせる余地: 1（取り込みの割合は無傷の 35% から最大でおよそ 2 倍の 70% まで上がる。流れが落ちた脳は
    /// 取り込みを増やして保つ）。組織の酸素が 0 のとき、入る量は流れ × 2。
    /// </summary>
    public float BrainExtractionReserve { get; init; } = 1f;

    /// <summary>脳の働きが満ちている組織の酸素の割合: 0.5（流れでは無傷の半分の 25 ml/(100 g·分) で症状が出始める所に対応）。</summary>
    public float BrainFullFlow { get; init; } = 0.5f;

    /// <summary>脳の電気の働きが止まる組織の酸素の割合: 0.3（流れでは 15〜20 ml/(100 g·分) で脳波が平らになる所）。ここで意識は 0、下回った分が借りになる。</summary>
    public float BrainSilentFlow { get; init; } = 0.3f;

    /// <summary>脳の酸素の借りの限り [s]: 流れが完全に止まって 5 分（4〜6 分で脳が戻らなくなる）。借りがこれを超えたら死ぬ。</summary>
    public float BrainDebtSeconds { get; init; } = 300f;

    /// <summary>
    /// 血の酸素（肺と筋肉のあいだの蓄え、<see cref="BloodOxygenStore"/> に対する割合）がこれより上なら、脳へ運ぶ酸素は満ちている（飽和の曲線の平らな所）。
    /// 下ではこの割合に比例して落ちる。全力で打ち合っても肺が追いつく無傷の体では下回らない値（測定: docs/VOXEL_DAMAGE.md「出血と脳の酸素」）。
    /// </summary>
    public float BrainBloodOxygenFloor { get; init; } = 0.2f;

    /// <summary>
    /// 関節で 2 つの部位の格子が接しているとみなすセルの中心の距離の余裕 [セル]: 作ったときに中心の距離が「2 つのセルの大きさの半分の和
    /// （面で接する距離）＋ この値 × 大きい方のセル」以内だった親と子のセルの組が、関節で体をつないでいる物質（<see cref="Voxels.BoxerBody.JointHeld"/>）。
    /// 組が 1 つも残らなければ、その関節で体は分かれる。1: 関節の立った姿勢の隙間は 1 セル以下で、その隙間は関節の組織（関節のつなぎ
    /// <see cref="Voxels.JointBridge"/> が埋める物。つなぎも 1 セル以内の親・子のセルをつなぐ）が埋めているので、1 セル越しの組も関節の物質として数える。
    /// 0.5 では肘の組が 12（皮膚だけ）になり、拳を受けて皮膚が削れただけで、骨と筋が残っているのに肘が外れた（StaminaRushTests）。1 で肘 32・肩 66〜73。
    /// </summary>
    public float JointContactSlack { get; init; } = 1f;

    /// <summary>
    /// つながりで分かれた欠片のうち、これより少ないセルのもの [セル] は剛体にせず、削れたセルと同じに体から落とす（<see cref="Voxels.BoxerBody.SplitDisconnected"/>）。
    /// 8 = 2 × 2 × 2（約 3 cm 角）: 打撃で削れて飛ぶ破片（1 発で数十セル、塊でも数セル）と同じ大きさの物は、剛体の数を増やして当たりの箱と重なって弾かせるより、
    /// 削れと同じ道で落とす。拳の連打で皮膚の 1 セルが孤立するたびに剛体ができ、試合が変わっていた（StaminaRushTests）。
    /// </summary>
    public int LooseCellLimit { get; init; } = 8;
    /// <summary>
    /// 肉が無くなったときに残る力の割合（腕・脚・胴）。肉の残り f に対して力は MinMuscleStrength + (1 − MinMuscleStrength) × f。
    /// </summary>
    public float MinMuscleStrength { get; init; } = 0.15f;
    /// <summary>左右の脚の力の弱い方がこれを下回ると、立っていられずに倒れて起き上がれない。</summary>
    public float StandStrength { get; init; } = 0.35f;

    // ── 見た目: ローポリの体と打撃によるへこみ（BoxerModel / BoxerSkin）
    /// <summary>ローポリ形状を形を保ったまま何回細分化するか（1 回で三角形 4 倍）。変形の細かさが決まる。</summary>
    public int ModelSubdivisions { get; init; } = 1;
    /// <summary>ダメージ 1 あたりのへこみの深さ [m]。</summary>
    public float DentDepthPerDamage { get; init; } = 0.00141f;
    /// <summary>1 発でへこむ深さの上限 [m]。</summary>
    public float MaxDentDepthPerHit { get; init; } = 0.0225f;
    /// <summary>拳の表面からこの距離 [m] までのノードがへこみに引きずられる。</summary>
    public float DentSpread { get; init; } = 0.0451f;
    /// <summary>ノードが元の位置から動ける上限（部位の箱の最小の半径に対する割合）。ここで色が真っ赤になる。</summary>
    public float MaxDentRatio { get; init; } = 0.4f;

    /// <summary>関節の力上限の倍率。トルク ∝ 質量 × 長さ なので MassScale × Scale。</summary>
    [JsonIgnore]
    public float TorqueScale => MassScale * Scale * Tissue.MuscleStress;

    /// <summary>筋でない組織（靭帯・当たりの受け）の力の倍率（<see cref="TorqueScale"/> から筋の材質の倍率を除いた物）。</summary>
    [JsonIgnore]
    public float PassiveTorqueScale => MassScale * Scale;

    /// <summary>体の生きた組織（筋肉・心臓・肺の材質）の働きの倍率。<see cref="Fighter.Spawn"/> が体の材質の表（<see cref="Voxels.BoxerBody.PaletteFor"/>）から入れる。</summary>
    [JsonIgnore]
    public Voxels.TissuePhysiology Tissue { get; init; } = Voxels.TissuePhysiology.Human;

    [JsonIgnore]
    public HumanoidRagdoll.HalfExtents HalfExtents
    {
        get
        {
            var d = StandardHalfExtents;
            var h = new HumanoidRagdoll.HalfExtents(
                d.Pelvis * Scale, d.Chest * Scale, d.Head * (Scale * HeadScale),
                d.UpperArm * Scale * new Vector3(ArmLengthScale, 1f, 1f), d.Forearm * Scale * new Vector3(ArmLengthScale, 1f, 1f),
                d.Thigh * Scale, d.Shin * Scale, d.Foot * Scale * new Vector3(1f, 1f, 1f - FootGeometry.ToeShare)); // 足はかかと側（つま先は別の部位）
            var build = Build.Validate();
            return new HumanoidRagdoll.HalfExtents(h.Pelvis * build.ScaleOf(BodyPartKind.Pelvis), h.Chest * build.ScaleOf(BodyPartKind.Chest),
                h.Head * build.ScaleOf(BodyPartKind.Head), h.UpperArm * build.ScaleOf(BodyPartKind.UpperArm), h.Forearm * build.ScaleOf(BodyPartKind.Forearm),
                h.Thigh * build.ScaleOf(BodyPartKind.Thigh), h.Shin * build.ScaleOf(BodyPartKind.Shin), h.Foot * build.ScaleOf(BodyPartKind.Foot));
        }
    }

    /// <summary>
    /// 部位ごとの剛体の質量 [kg]: ボクセルの実測（材質ごとのセルの数 × 実物の密度 × セルの体積、<see cref="Voxels.BodyMassTable"/>）。
    /// 生成した体はボクセルを作ったあと、その体の格子を数え直した質量と慣性に入れ直す（<see cref="Voxels.BoxerBody"/>）。足はかかと側（つま先は <see cref="ToeMass"/>）。
    /// 2026-11-27 まで部位の質量は Aigis の既定（骨盤 10・胸 20・頭 5…）× 部位の体積の比で、ボクセルの中身と別の値だった（docs/DEBT.md「キャラクター」(1)）。
    /// </summary>
    [JsonIgnore]
    public HumanoidRagdoll.MassDistribution Masses
    {
        get
        {
            var h = HalfExtents;
            float M(BodyPartKind kind, Vector3 half) => Voxels.BodyMassTable.MassOf(this, kind, half) * MassScale;
            return new HumanoidRagdoll.MassDistribution(
                Pelvis: M(BodyPartKind.Pelvis, h.Pelvis), Chest: M(BodyPartKind.Chest, h.Chest), Head: M(BodyPartKind.Head, h.Head),
                UpperArm: M(BodyPartKind.UpperArm, h.UpperArm), Forearm: M(BodyPartKind.Forearm, h.Forearm), Thigh: M(BodyPartKind.Thigh, h.Thigh),
                Shin: M(BodyPartKind.Shin, h.Shin), Foot: M(BodyPartKind.Foot, h.Foot));
        }
    }

    /// <summary>つま先 1 つの質量 [kg]（ボクセルの実測、<see cref="Masses"/> と同じ）。</summary>
    [JsonIgnore]
    public float ToeMass => Voxels.BodyMassTable.MassOf(this, BodyPartKind.Toe, FootGeometry.ToeHalf(HalfExtents.Foot, Build.Plan.PointedFeet)) * MassScale;

    /// <summary>従来の体（一体の胴・腕と体を世界から直接動かす）。比べもの・古い記録の再生用。標準は <see cref="Default"/>（分割胴、2026-11-22 に制式採用）。</summary>
    public static FighterTuning Legacy { get; } = new();

    /// <summary>その場での回旋を使う、分割胴のコンパクトなボクシング設定。</summary>
    public static FighterTuning CompactPunch { get; } = Legacy with
    {
        SplitTorso = true,
        CompactTorsoWave = true,
        ElbowMuscleMaxSpeed = 200f,
        ArmServoMaxSpeed = 50f,
        WaveHandSeconds = 0.035f,
    };

    /// <summary>踏み込みの並進と体幹の回旋を使う、分割胴のボクシング設定。</summary>
    public static FighterTuning DynamicPunch { get; } = Legacy with
    {
        SplitTorso = true,
        MaxTorsoTwistRadians = 65f * MathF.PI / 180f,
        TrunkRotatorTorque = 240f * StandardBodyStrength.Trunk,
        ElbowMuscleMaxSpeed = 200f,
        WaveHandSeconds = 0.025f,
        WaveFootSeconds = 0.050f,
        WaveFootTravelShare = 0.24f,
        Footwork = Legacy.Footwork with { StepPushTime = 0.030f },
    };

    /// <summary>拳の目標距離から打ち分ける分割胴。腕のサーボ速度は両フォームで共通にする。</summary>
    public static FighterTuning AdaptivePunch { get; } = CompactPunch with
    {
        AdaptivePunchForm = true,
        ArmServoMaxSpeed = DynamicPunch.ArmServoMaxSpeed,
    };

    /// <summary>関節と接触を介した運動量伝達の試験設定。</summary>
    public static FighterTuning MomentumPunch { get; } = AdaptivePunch with
    {
        JointDrive = true,
        UseCaptureForVerticalSupport = true,
        JointStanceHipShare = 0.50f,
        JointStanceAnkleGain = 1f,
        LegServoHz = 22f,
        Footwork = AdaptivePunch.Footwork with { HeelRaiseDegrees = 0f, PivotHeelRaiseDegrees = 0f, CapturePlacementShare = 1f },
    };

    /// <summary>関節駆動のパンチと従来の立位補助を組み合わせた試合設定。</summary>
    public static FighterTuning HybridPunch { get; } = MomentumPunch with
    {
        JointSupportAssist = 0.5f,
        JointLegacyGloveImpact = true,
    };

    /// <summary>
    /// 足の荷重を感じて運び、足をしっかり上げて歩く設定（実験、docs/plans/PHYSICS_FOUNDATION_PLAN.md §11・§12。試合の設定には入れていない）:
    /// 脚が体重を持ち（外のホバーの重力の打ち消し 0・脚の関節トルクの先出し 1）、体を運ぶ力は足の床反力（<see cref="LoadGait"/>）。足を上げる計画 0.20（脚の長さに対する割合）、
    /// 足を引く力 4 倍、1 歩の時間 1.2 倍で、踏み出す足の最高点が平均 11 cm（今までは 0.6 cm のすり足）、歩数 3.7 回/秒。
    /// </summary>
    public static FighterTuning LoadGaitStep { get; } = HybridPunch with
    {
        HoverLegHeightTarget = 1f,
        HoverGravityShare = 0f,
        JointGravityTorqueShare = 1f,
        LoadGait = true,
        Footwork = HybridPunch.Footwork with
        {
            StepLift = 0.20f,
            StepTimeMin = HybridPunch.Footwork.StepTimeMin * 1.2f,
            StepTimeMax = HybridPunch.Footwork.StepTimeMax * 1.2f,
            MaxFootForce = HybridPunch.Footwork.MaxFootForce * 4f,
            // 凍結した研究の設定は、測ったときの脚のまま（体の版 157 の速い脚・股の筋で引く宙の足を入れない。宙の足を引く力もこの設定が決めた値）。
            LegServoSpeed = 5.958f,
            SwingFootForce = HybridPunch.Footwork.MaxFootForce * 4f,
        },
    };

    /// <summary>
    /// ボクシングのフットワーク（実験、docs/plans/PHYSICS_FOUNDATION_PLAN.md §13・§14。試合の設定には入れていない）: 母指球に乗って（かかと 22°）、短く速い踏み出し
    /// （1 歩 0.16〜0.18 秒、足の最高点 7〜10 cm）を、拍 0.20 秒（歩数 5/秒、足の左右の交代 2.5 Hz。人のボクシングのステップ 2.5〜3.5 歩/秒の範囲に近い）で刻み、
    /// 前進・後退・横へ動く。重さは外のホバーと脚で半々（s = 0.5）。運ぶ力は足の床反力（<see cref="LoadGait"/>）。s = 1（脚が全部）は後退が崩れた（追従 0 前後）ので、
    /// 外のホバーを半分残してある（§13.2）。脚の関節の固さ 30 Hz は、膝・足首が 4〜5 cm 開く（脚がせん断するように外れて見える、§14）のを 2 cm 前後（標準の体と同じ）に抑える値
    /// （固くするほど後退の追従は落ちる: 0.88 → 0.63、§14.4）。
    /// </summary>
    public static FighterTuning BoxingFootwork { get; } = HybridPunch with
    {
        HoverLegHeightTarget = 1f,
        HoverGravityShare = 0.5f,
        JointGravityTorqueShare = 0.5f,
        LoadGait = true,
        LegJointHz = 30f,
        Footwork = HybridPunch.Footwork with
        {
            StepLift = 0.16f,
            StepTimeMin = HybridPunch.Footwork.StepTimeMin * 0.8f,
            StepTimeMax = HybridPunch.Footwork.StepTimeMax * 0.8f,
            MaxFootForce = HybridPunch.Footwork.MaxFootForce * 10f,
            // 凍結した研究の設定は、測ったときの脚のまま（体の版 157 の速い脚・股の筋で引く宙の足を入れない。宙の足を引く力もこの設定が決めた値）。
            LegServoSpeed = 5.958f,
            SwingFootForce = HybridPunch.Footwork.MaxFootForce * 10f,
            HeelRaiseDegrees = 22f,
            StepThreshold = 0.14f,
            StepPeriod = 0.20f,
        },
    };

    /// <summary>
    /// 重心と足裏の層で立つ設定（docs/plans/LOCOMOTION_LAYER_PLAN.md P3a の検査台・動画用）。外の補助は全部 0（ホバー・起こす回り・足を引く対・体を足へ運ぶ力）、
    /// 足の運びは踏み出さない、脚の関節の位置の拘束は 45 Hz（隙間 ≤ 1.5 cm、P0b）、脛は立っている間は床から外す。層の値は <see cref="Locomotion.LocomotionTuning"/> の既定。
    /// </summary>
    public static FighterTuning LocomotionStand { get; } = HybridPunch with
    {
        JointSupportAssist = 0f,
        HoverGravityShare = 0f,
        JointGravityTorqueShare = 0f,
        HoverLegHeightTarget = 0f,
        LegJointHz = 45f,
        ShinClearsFloor = true,
        Footwork = HybridPunch.Footwork with { StepThreshold = 100f, CaptureMargin = 100f, YawThresholdDegrees = 1000f, HeelRaiseDegrees = 0f, PivotHeelRaiseDegrees = 0f },
        Locomotion = new Locomotion.LocomotionTuning(),
    };

    /// <summary>
    /// 支えの対で立つ体（docs/plans/SUPPORT_PAIR_PLAN.md S1）: <see cref="LocomotionStand"/> と同じ外の補助 0・同じ目標と配りで、床の力を脚の関節トルクでなく、
    /// 骨盤と足裏の点の対の力（仮想の剛い脚）で運ぶ。出せる範囲は脚の関節の上限（肢の強さ）と接触の物理（摩擦・足裏の範囲）で縛る。脚の内蔵サーボは切らず、脚の形を保つ。
    /// 脚のサーボ 11.92 Hz（体の既定。HybridPunch の 22 Hz は脚の形を対の力と別の向きへ引いて、対が体重の 1.25 倍を運び床は 1.0 倍だった。11.92 Hz で 1.08 倍・6 秒立つ。
    /// 5 Hz は脚が形を保てず 2.8 秒で崩れる。サーボを切って層の姿勢の PD に任せると 1.8 秒で崩れる。SUPPORT_PAIR_PLAN §5 S1）。
    /// </summary>
    public static FighterTuning SupportPairStand { get; } = LocomotionStand with
    {
        LegServoHz = 11.92f,
        // 足の向きを保つ PD（足首の内返し・外返しを保つ）0.1 m/rad: 内蔵サーボは足の横の傾きを保たず、片足へ体重を乗せ切ると足が縁で転がって 4.5 秒で崩れた（0 → 6.5 秒に倒れる、
        // 0.02〜0.4 はすべて 12 秒立つ）。捕捉点の帰還 8 /s: 4 では荷重が 80% で止まる（向きの PD との取り合い）、8 で 86〜93%（SUPPORT_PAIR_PLAN §5 S2）。
        // 脚の部位の重さのうち骨盤が持つ割合 1（物理の値: 脚の重さは骨盤が持つ）: 0 では脚の重さを内蔵サーボが関節で受け止め（片脚で 0.11 体重ぶん）、その上向きの力が傾いた脚の分だけ荷重の抜けた足を横へ押して、足が立っている足の下まで 21 cm 滑った
        // （足の箱 40 Hz・重心を足裏の中心の上に置くと 1 で 1.9 cm）。以前は 1 にすると後ろの押しの限界が下がったので 0.75 にしていた（DEBT）。原因は重心の落ち着く位置が足裏の中心の後ろ 5 cm へずれて後ろの余裕が減ったこと（腿の重さを運ぶとき）で、
        // 重心の基準を足裏の中心を結ぶ線の上に置く（SettledOffsetShare 0）と、1 でも後ろの限界は 0.24〜0.28 m/s（重心の速さ。前 0.32 以上、左右 0.2〜0.24、体重移動は 100% まで立つ）。
        // 足の箱の接触を 40 Hz（FootContactHz。体重を受ける軽い足の箱の沈みを 46 → 9 mm）: 前の限界 0.16 → 0.32 以上、後ろ 0.12 → 0.16〜0.2、滑り 2.4 → 0.8 cm（SUPPORT_PAIR_PLAN §S2 の続き 2）。
        Locomotion = new MiniRing.Locomotion.LocomotionTuning { Drive = MiniRing.Locomotion.SupportDrive.Pair, SilenceLegServos = false, FootFlatStiffness = 0.1f, CaptureRate = 8f, LegSelfWeight = 1f, SettledOffsetShare = 0f },
    };

    /// <summary>
    /// 支えの対で立ち、踏み出しも対の道で行う体（docs/plans/SUPPORT_PAIR_PLAN.md B7）: <see cref="SupportPairStand"/> の体に、部品を積んだ層（<c>Components</c>）の対の道と踏み出し（<c>StepTriggerDeficit</c>）を足したもの。
    /// 外から足す力は 0（立つのも踏み出すのも足裏の力と関節のトルクだけ）。肢の関節の上限は体の強さ（体格 × 残った筋肉 × 張り × 活力）から出る。足の運び（歩き）は層の側が持つ。
    /// 打ち合い（足を動かさない間合い）の試験・動画用。既定の試合には入らない（既定は <see cref="HybridPunch"/>）。
    /// 値は SupportPairStand の層（ドライブ・脚サーボ・足の向きの PD・捕捉点の帰還 8 /s・重心の基準）に、踏み出しの引き金 0.025（踏み出しを切ると打ち合いで 6 試合中 6 試合に自分の動きだけで倒れる。入れると 3〜4 試合）。
    /// </summary>
    public static FighterTuning SupportPairFight { get; } = SupportPairStand with
    {
        Locomotion = new MiniRing.Locomotion.LocomotionTuning
        {
            Components = true,
            FootDrive = MiniRing.Locomotion.FootDriveKind.Pair,
            SilenceLegServos = false,
            LegSelfWeight = 1f,
            FootFlatStiffness = 0.1f,
            FootCopMarginRatio = 0f,
            CaptureRate = 8f,
            // 捕捉点の参照は、足裏の中心と落ち着いた位置の中間（0.5）。0（足裏の中心の上）は、足を動かさない打ち合い（swarmer 対 champion、種 1〜6）の 20 秒で、打たれていないのに倒れる
            // （上体の動きで重心が横へ寄り、参照が遠くて戻せない）のが 6 件、0.5 で 60 秒 × 6 種とも 0 件（SUPPORT_PAIR_PLAN B7、LOWER_BODY_COMPONENTS_PLAN §5.6）。押しの限界は後ろだけ下がる。
            SettledOffsetShare = 0.5f,
            // 歩く速さの指令があるほど参照を足裏の中心へ寄せる（割合 = 0.5 × max(0, 1 − 指令の速さ / 0.1)。止まっていれば 0.5 のまま = 打ち合いは変わらない）。
            // 0.5 のままだと左右の歩きは 0.2 m/s でも左が倒れ、0 なら 0.25 m/s 前後だけ通る。0.1 で 0.2・0.25・0.3 m/s の左右が 0.7〜0.9 m 歩いて止まる（0.05 は 0.2 左・0.25 右が倒れる。LOWER_BODY_COMPONENTS_PLAN §5.6 H1）。
            SettledOffsetWalkSpeed = 0.1f,
            StepTriggerDeficit = 0.025f,
            // 遊脚の着地点を運んでいるあいだ取り直す（上限 4 m/s。0.5 以上は同じ結果 = 上限には当たらない）。前へ 0.2・0.25・0.3 m/s が 0/3 → 3/3 立つ（champion の体・既定のリング。左右は 0.2〜0.3 が 6/6 立つまま、
            // 後ろは 1/4 → 2/4 でまちまち、0.35 m/s は全向き倒れたまま）。打ち合いの不意の転倒は種 1〜6 の 20 秒で 0 件のまま。LOWER_BODY_COMPONENTS_PLAN §5.7。
            StepReplanRate = 4f,
            // 入力元の移動の指令（長さ 1 以下）→ 重心の速さの目標 = 指令 × 0.3 m/s（層が今歩ける前後左右の限界 0.2〜0.3 m/s で頭打ち。0.35 以上は全向きが倒れる）。
            // ボット同士の 60 秒（champion 対 swarmer・champion 対 champion、種 1〜6）で、足を使う（動く距離 1 人 1 試合 約 7〜8 m、旧い一枚岩は 0.6〜0.9 m で拳が届かず当たり 0）。
            // 上限 0.15 / 0.2 / 0.3 で打たれずに倒れる数は 14 / 20 / 20（12 人・試合 × 2 組）で、速さにはほぼ依らない（原因は踏み出しの失敗: docs/plans/SUPPORT_PAIR_PLAN.md B7 の準備）。
            CommandVelocityMax = 0.3f,
            // 着地点の外挿に足す、着地後に荷重が乗るまでの時間の割合（既定 0.2）。取り直しがあると 0.1 が最もよい: 前後左右 × 0.2・0.25・0.3 m/s × 間合い 6 通りの 72 通りで立った数が
            // 0.2: 52、0.15: 50、0.1: 62、0: 51（0 は前後 36/36 だが左右が 15/36）。押しの限界（前・後ろ・左・右 m/s）は取り直しなし 0.98・0.60・1.02・1.02、取り直し 0.2: 1.63・0.68・1.06・1.21、同 0.1: 2.0 超・0.70・1.06・1.20。
            StepLandShare = 0.1f,
            // 仮想の足裏の広げ 0.10 m（外から足す近道。DEBT）: 指令の作用点が足裏の外へ出た分（上限 0.10 m）× 縦の力 ÷ 重心の高さの水平の力を、足裏の側へ掛ける（広い足裏が出したはずの復元の力）。
            // 48 種 × 2 組の 60 秒で、打たれずに倒れた数 97 → 9（0.03: 40、0.06: 23、0.07: 26、0.15: 12 で 0.10 より良くならない）。掛かった歩の平均は体重の 7 %（歩の 47 % で掛かる）。
            // 押しの限界 前 1.016・後ろ 0.820・左 0.969・右 0.859 → 1.445・1.234・1.328・1.359 m/s。LOWER_BODY_COMPONENTS_PLAN §5.15。
            AssistSoleMargin = 0.10f,
            // 歩く指令のあいだ、その力のうち歩く向きに逆らう成分を、指令の速さ ÷ 0.1 m/s（上限 1）の割合で除く（補助が歩く意図を止めない。指令 0.6 の平均の速さ 0.07 → 補助なしと同じ程度）。
            // 打たれずに倒れた数（48 種 × 2 組）は 0.1 m/s で 26、広げだけ 9。0.3 m/s にすると歩く速さの試験（MoveCommand）が通らない（0.097 < 0.108 m/s）ので 0.1。
            AssistWalkSpeed = 0.1f,
            // 踏み出しの始めを、測った捕捉点だけでなく捕捉点の参照（指令の速さで先へ動く）が支えの外へ出たことでも決める（ゆっくりの歩きで 20 cm の誤差がたまってから慌てて踏み出すのを避ける）。
            // 続けた歩き（0.1・0.2・0.3 m/s を 12 秒、前後左右 × 間合い 2 通り = 24 通り）で立った数 7 → 14、止まっている間の結果と押しの表は変わらない。
            StepTriggerOnReference = true,
            // 床の力の配りから浮かせる足（踏み出す足）の点を外す。外さないと、浮かせ始めの足へ力が配られて消え、体重を受ける足の割合が 0 になって落ちた（続けた歩きの 3 歩目）。
            // 続けた歩きで立った数 14 → 19/24、0.35 m/s の短い歩き 12/24 → 22/24。押しの限界（前・後ろ・左・右 m/s）は 1.64・0.70・1.08・1.17 → 2.00・0.81・1.08・1.04（右だけ下がる）。
            SplitExcludesSwingFoot = true,
            WarmStartDistribution = true,
        },
        DownBearingShare = 0.3f,
    };

    /// <summary>
    /// 標準の体（2026-11-22、ユーザーの指定で分割胴を制式採用）: 胸と腹に分けた胴（<see cref="SplitTorso"/>）。腰は脚と床の代わりに外から強く回し・運び
    /// （床の反力は <c>LimitToSupport</c> の支えのモデルで別に持つ）、腹・胸・腕は体の中の関節の力（反作用つき）で腰を追う。立つのはホバーの近道。
    /// 出発点はダイナミック版（<see cref="DynamicPunch"/>）に体幹の回旋トルク 360 N·m・意識の戻り 2 倍（体の版 109 で 0.5 倍の 0.0208 へ）・足の受け止め許容 2 倍を重ねた値
    /// （標準ボット 3 組の面白さ 従来の体 154.6 → 182.9。docs/arena/excitement_generations_2026-11-22.md）。従来の体は <see cref="Legacy"/>。
    /// </summary>
    public static FighterTuning Default { get; } = DynamicPunch with
    {
        // 体の版 119（仮・physics-layers、P3）: 股・膝・足首の位置の拘束を 8.94 / 10.72 Hz → 20 Hz（背骨と同じ。蹴りの振りで膝 68 → 16 mm・足首 63 → 21 mm、
        // 試合の 99 パーセンタイルで股 55 → 14 mm。boutstat 48 種 × 2 組で打たれず倒れ 55 → 50 は誤差内。30 Hz なら開きは半セル未満だが、倒れが 401 → 280・打たれず倒れ 55 → 27 と試合が変わる。docs/plans/PHYSICS_LAYERS_REPLAN_2026-12-08.md §4 P3）。首は据え置き（同 §4）。
        HipJointHz = 20f,
        KneeJointHz = 20f,
        AnkleJointHz = 20f,
        HipDrive = true,
        HandReactionShare = 1f,
        WeightShiftShare = 0f,
        PelvisRotatorTorque = 300f * StandardBodyStrength.Trunk,
        TrunkRotatorTorque = 360f * StandardBodyStrength.Trunk,
        ConcussionRecoveryRate = 0.0208f, // 体の版 109: 当たりが重なって倒れる（ConcussionSpin・ConcussionRecoveryRate の説明）
        SupportRecovery = 1.0f,
        SupportVerticalRecovery = 3f,
    };

    internal static Vector3 Up => Vector3.UnitY;
}
