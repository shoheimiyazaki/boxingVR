using MiniRing.Body;
using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;

namespace MiniRing;

public enum FighterState
{
    Standing,
    Down,
    GettingUp,
}

/// <summary>
/// 1 体のファイター: Aigis の <see cref="HumanoidRagdoll"/> を 60cm に縮小し、指令をバネ・ダンパで伝える。
/// <list type="bullet">
/// <item>体幹: 骨盤ホバー PD + 骨盤/胸の直立 PD + 水平速度 P（力積で与える）。胴の軸の向きは両手と頭の位置から決める。</item>
/// <item>脚: <see cref="HumanoidRagdoll.AddLegServos"/> のサーボに正弦歩行の目標角。</item>
/// <item>腕: 2 ボーン IK → 肩 AngularServo / 肘 TwistServo の目標、さらに拳を目標へ PD 力で引く。
///   力の上限は <see cref="PunchMechanics"/>（体の有効質量 × 腕の連結度）で決まり、体重が乗るほど大きい。</item>
/// <item>被弾: 体はボクセル（<see cref="Voxels"/>）で、打撃で削れる。肉の残りが腕・脚・胴の力になり、骨が断たれた腕・脚はそこから先が落ち、
/// 臓器が壊れたら死ぬ（<see cref="Die"/>）。<see cref="Voxels"/> が無ければ常にフルパワー。</item>
/// </list>
/// 位置・姿勢を直接書き換えるのは生成直後の向き合わせ（<see cref="Spawn"/>）だけ。
/// </summary>
public sealed partial class Fighter
{
    private readonly PhysicsWorld _world;
    private readonly FighterTuning _tuning;
    private HumanoidRagdoll.LegServos _legs; // 生え直した脚の膝・足首のサーボは作り直す（Rebud）

    /// <summary>脚（[<see cref="Footwork.Lead"/>] = 本人の左 = 前足、[<see cref="Footwork.Rear"/>] = 本人の右 = 後ろ足）。</summary>
    private readonly Leg[] _legParts = new Leg[2];
    private readonly Footwork _footwork;
    private bool _footworkActive;

    /// <summary>いまの胴のひねり [rad]（足の運びの軸足の回転に使う）。</summary>
    private float _twist;

    /// <summary>胴のひねりの目標の動く速さ [rad/s]（平滑化。回すバネの速度の先行、<see cref="FighterTuning.TrunkTwistFeedForward"/>）。</summary>
    private float _twistRate;
    private float _pelvisTwist;
    private float _pelvisTwistRate;
    private float _chestTwistBias;
    private float _wavePelvisTwist;
    private float _abdomenTwist;
    private (Vector3 Left, Vector3 Right)? _waveHands;
    private (float Left, float Right)? _waveFootReference;
    internal float PunchForm { get; private set; }
    private float ForwardPunchShare => _tuning.AdaptivePunchForm ? PunchForm : _tuning.CompactTorsoWave ? 0f : 1f;
    private float PunchTwistLimit => FormValue(_tuning.MaxTorsoTwistRadians, FighterTuning.DynamicPunch.MaxTorsoTwistRadians);

    private float FormValue(float compact, float dynamicValue)
        => _tuning.AdaptivePunchForm ? Lerp(compact, dynamicValue, PunchForm) : compact;
    private float _wavePush;
    private float _waveYawPush;
    private float _splitChestTwist;

    /// <summary>両脚（腿・すね・足・つま先）の質量。</summary>
    private float _legMass;

    /// <summary>骨盤の地面からの高さの目標（調べもの用）。</summary>
    private float _hoverHeight;

    /// <summary>骨盤の高さのずれの積分 [m/s²]（足の運びの間だけ）と、その積分の速さ [1/s³]（ずれ [m] × 時間 [s] → 加速度。人形の単位の 150 を実物大へ）。</summary>
    private float _hoverIntegral;
    private const float HoverKi = 31.73f;

    /// <summary>骨盤の姿勢の目標（脚の IK はこの姿勢の骨盤から解く。今の姿勢から解くと、脚は傾いた骨盤を支え直さない）。</summary>
    private Quaternion _pelvisTarget = Quaternion.Identity;

    /// <summary>体が付いていく移動の指令（指令から <see cref="FootworkTuning.BodyLag"/> だけ遅れる）。</summary>
    /// <summary>歩く・ステップの指令が出ていない時間 [s]（足の置いた所を留める条件。<see cref="FootworkTuning.HoldSettleSeconds"/>）。</summary>
    private float _restSeconds;

    /// <summary>脚ごと（Footwork の Lead・Rear）の、その脚で蹴っていない時間 [s]。蹴った脚だけが、下ろした後 <see cref="FootworkTuning.HoldSettleSeconds"/> の間は置いた所を実際の足へ合わせる。</summary>
    private readonly float[] _kickRestSeconds = new float[2];
    private Vector3 _laggedMove;

    /// <summary>この歩に移動の指令（方向キー・ボットの移動）が出ていて、意識が KO の線より上か。拳の踏み込み・足でつり合いを取る体の釣り合いの意図は含めない。</summary>
    private bool _travelCommanded;

    internal float HoverHeight => _hoverHeight;

    internal (float Chest, float Pelvis) Tilt => (UpOf(Parts.Chest).Y, UpOf(Parts.Pelvis).Y);

    internal (float Lead, float Rear) LegReach => (_legParts[0].ReachRatio, _legParts[1].ReachRatio);

    internal (Vector3 Lead, Vector3 Rear) FootError => (_legParts[0].LastError, _legParts[1].LastError);

    /// <summary>足首の曲げの目標と実際（すねに対する足の X 軸回りの角度）[rad]。</summary>
    internal (float Target, float Actual) Ankle(int foot) => (_legParts[foot].AnkleTarget,
        LegIk.AnklePitch(_world.GetState(foot == Footwork.Lead ? Parts.RightShin : Parts.LeftShin).Orientation, _world.GetState(_legParts[foot].Heel).Orientation));

    internal float StandHeight => _standHeight;
    private readonly Arm[] _arms = new Arm[2];
    private readonly int[] _all;
    private readonly int[] _plusXSide;
    private readonly int _neck;

    /// <summary>
    /// 首のバネが目標へ戻す角速度の上限 [rad/s]。減衰比が小さいと戻りの速度が大きく、上限が低いと（Aigis 既定の 10。人形の単位）
    /// そこで頭打ちになってバネとして働かず、頭が可動域の端まで倒れたまま戻らない。
    /// </summary>
    private const float NeckServoMaxSpeed = 35.75f;
    private readonly float _standHeight;

    /// <summary>
    /// 立った時の頭と骨盤の高さの差。股から折る角度（ヒップヒンジ）を決める胴の長さ
    /// （折るほど縮む今の値で割ると、角度が自分を押し上げて上限まで行く。レビュー指摘）。
    /// </summary>
    private readonly float _restTorso;
    private BodyInertia _inertia;
    private readonly float[] _servoSettings = [-1f, -1f, -1f, -1f, -1f, -1f];
    private float _facingYaw;
    /// <summary>腰から前へ折っている角度 [rad]（ヒップヒンジ。体を足の上に置くとき、お尻を引く量に使う）。</summary>
    private float _hinge;
    private float _gaitPhase;
    private float _smoothedSpeed;
    private float _forwardSpeed;
    private float _headCrouch;

    /// <summary>いまの沈み込み（立つ高さに対する割合、負で沈む）。骨盤の高さと脚の曲げを同じ値でそろえる。</summary>
    private float _crouch;
    private float _stateTime;
    private float _tiltTime;
    private float _noGroundTime;

    /// <summary>立っていた体が自分でバランスを失って倒れた、最後の原因（調べもの・実況の手がかり。打たれて意識を失った倒れ方は含まない）。</summary>
    public string? LastFallCause { get; private set; }
    private int _grabbedByCount;
    private bool _stayDown;

    /// <summary>
    /// 脚が体を支えられなくなって倒れた（<see cref="TickStanding"/>）。<see cref="_stayDown"/> と同じく起き上がらないが、体が再生して脚が戻れば
    /// （<see cref="Regrow"/> で <see cref="CanStand"/> が真に戻れば）外れる。死・投げ倒しの「起き上がらない」は外れない。
    /// </summary>
    private bool _legsGaveOut;

    /// <summary>起き上がらない（死んだ・投げで起き上がれない・脚が支えられなくなった）。</summary>
    private bool StaysDown => _stayDown || _legsGaveOut;
    private readonly List<HumanoidRagdoll.JointGroup> _joints;

    /// <summary>
    /// 切り落とされて体から外れた部位（切れた所より先にぶら下がっていた部位: 上腕が切れたら前腕、腿が切れたらすねと足）。
    /// 体の一部として数えない（打撃・掴み・重心・押す力の対象外）。
    /// </summary>
    private readonly HashSet<int> _detached = [];
    private readonly bool[] _legSevered = new bool[2]; // [0] = Aigis の Left 脚（本人の右）、[1] = Right

    /// <summary>
    /// 脚が体重を受けられる長さ [m]（[0] = Aigis の Left 脚）: 股の回る中心から、骨がつながっている所の端（無傷なら足の裏、
    /// 折れた・切れた脚なら骨の切れ目。その先は肉でぶら下がるか落ちて、体重を受けない）まで。
    /// </summary>
    private readonly float[] _legSupport = new float[2];

    /// <summary>無傷の脚の、股の回る中心から足の裏までの長さ [m]（立った形）。</summary>
    private readonly float _legFull;

    private Fighter(PhysicsWorld world, FighterTuning tuning, string name, HumanoidRagdoll.Parts parts, HumanoidRagdoll.HalfExtents halfExtents, float yaw,
        IReadOnlyList<HumanoidRagdoll.JointGroup> joints, ToeParts toes, RearRig? rear)
    {
        _world = world;
        _joints = [.. joints];
        _tuning = tuning;
        Name = name;
        Parts = parts;
        HalfExtents = halfExtents;
        _all = [.. parts.All, toes.AigisLeft, toes.AigisRight, .. (rear?.Bodies ?? [])];
        _plusXSide = [parts.RightUpperArm, parts.RightForearm, parts.RightThigh, parts.RightShin, parts.RightFoot, toes.AigisRight, .. (rear?.PlusX ?? [])];
        _facingYaw = yaw;
        TotalMass = _all.Sum(world.GetMass);

        var pelvisY = world.GetState(parts.Pelvis).Position.Y;
        var footBottom = MathF.Min(world.GetState(parts.LeftFoot).Position.Y, world.GetState(parts.RightFoot).Position.Y)
            + FootGeometry.ContactOnHeel(halfExtents.Foot, tuning.Build.Plan.PointedFeet).Y;
        _standHeight = pelvisY - footBottom;
        _restTorso = MathF.Max(0.141f, world.GetState(parts.Head).Position.Y - pelvisY);
        var height = world.GetState(parts.Head).Position.Y + halfExtents.Head.Y - footBottom;
        _inertia = BodyInertia.Cylinder(TotalMass, height, halfExtents.Chest.X);

        // 肘の止まり（靭帯と骨）: Aigis の既定のやわらかい制限では、軽い前腕は数 N·m で数十度めり込む（Fighter.Ligaments.cs）。
        foreach (var elbow in joints.Where(j => j.Joint is HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow))
        {
            world.SetTwistLimitSpring(elbow.TorqueConstraintId, tuning.ElbowStopHz);
        }

        _legs = HumanoidRagdoll.AddLegServos(world, parts, tuning.LegServoHz,
            anklePitchMaxForce: tuning.AnkleMaxTorque * tuning.TorqueScale, kneeMaxForce: tuning.KneeMaxTorque * tuning.TorqueScale,
            leftHipParent: rear?.ForeCoxae.Left.Body, rightHipParent: rear?.ForeCoxae.Right.Body);
        world.SetAngularServoSettings(_legs.LeftHip, tuning.LegServoHz, tuning.HipMaxTorque * tuning.TorqueScale);
        world.SetAngularServoSettings(_legs.RightHip, tuning.LegServoHz, tuning.HipMaxTorque * tuning.TorqueScale);
        // 首は Aigis の既定では受動（ダンパのみ）で頭が転がるので、直立へ戻すバネダンパ（サーボ）を足す。
        // 減衰比を 1 未満にして、打たれた頭がバネで揺れ戻るようにする（ラグドール側の首の減衰は Spawn で外してある）。
        _neck = world.AddAngularServo(parts.Chest, parts.Head, Quaternion.Identity, tuning.NeckServoHz, tuning.NeckDampingRatio, NeckServoMaxSpeed, 0f, tuning.NeckMaxTorque * tuning.TorqueScale);
        _arms[(int)Hand.Left] = Arm.Create(world, tuning, parts, halfExtents, Hand.Left);
        _arms[(int)Hand.Right] = Arm.Create(world, tuning, parts, halfExtents, Hand.Right);
        // Aigis の "Right" の脚は +X 側 = 本人の左 = 前足（オーソドックス）。
        _legParts[Footwork.Lead] = Leg.Create(world, parts, joints, halfExtents, aigisLeft: false, toes.AigisRight, toes.AigisRightServo, _legs.RightHip, _legs.RightKnee, _legs.RightAnkle, rear?.ForeCoxae.Right, toes.AigisRightHinge);
        _legParts[Footwork.Rear] = Leg.Create(world, parts, joints, halfExtents, aigisLeft: true, toes.AigisLeft, toes.AigisLeftServo, _legs.LeftHip, _legs.LeftKnee, _legs.LeftAnkle, rear?.ForeCoxae.Left, toes.AigisLeftHinge);
        _legFull = _standHeight + _legParts[Footwork.Lead].PivotOnPelvis.Y; // 股の中心は骨盤の中心より下（Y < 0）
        _legSupport[0] = _legSupport[1] = _legFull;
        var stance = rear is null ? tuning.Footwork : tuning.Footwork with
        {
            StanceLength = 0.22f,
            StanceWidth = 0.64f,
            LeadYawDegrees = 17f,
            RearYawDegrees = -17f,
        };
        _footwork = new Footwork(stance) { MaxTwist = tuning.MaxTorsoTwistRadians };
        _rearLegs = rear is null ? [] : CreateRearLegs(world, tuning, halfExtents, rear);
        _rearFootwork = rear is null ? null : new Footwork(stance) { MaxTwist = tuning.MaxTorsoTwistRadians };
        _cpg = CreateCpgGait(tuning);
        _legBodies = [parts.LeftThigh, parts.RightThigh, parts.LeftShin, parts.RightShin, parts.LeftFoot, parts.RightFoot, toes.AigisLeft, toes.AigisRight, .. (rear?.Bodies ?? [])];
        // 生え直す部位（肘から先・膝から先・足首から先・つま先）の、作ったときの関節の所（両方の剛体のローカル）と向きの差。生え直すときは、
        // 親の今の姿勢からこの休みの形へ置き直して、同じ関節を作り直す（Rebud）。生成の直後に読むだけ（試合の計算は変えない）。
        foreach (var joint in joints)
        {
            if (joint.Joint is HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow or HumanoidRagdoll.RagdollJoint.LeftKnee
                    or HumanoidRagdoll.RagdollJoint.RightKnee or HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle
                && world.GetJointAnchors(joint.PrimaryConstraintId) is { } anchors)
            {
                _rest[joint.ChildPart] = RestJoint.Of(world, joint.Joint, joint.ParentPart, joint.ChildPart, anchors.AnchorA, anchors.AnchorB);
            }
        }

        foreach (var leg in AllLegs())
        {
            var heel = world.GetState(leg.Heel);
            var ball = heel.Position + Vector3.Transform(FootGeometry.BallOnHeel(halfExtents.Foot, leg.Coxa.HasValue), heel.Orientation);
            _rest[leg.Toe] = RestJoint.Of(world, null, leg.Heel, leg.Toe, ball, ball);
        }
        _legMass = _legBodies.Sum(world.GetMass);
        if (_tuning.Locomotion is { FootContactHz: > 0f } layer)
        {
            // 足裏の部品の近道（<see cref="Locomotion.LocomotionTuning.FootContactHz"/>）: 体重を受ける軽い足の箱の沈みを足の裏の肉の厚み程度にする。層を使う体にだけ入れる（既定の体は変えない）。
            // 接触のばねは質量によらない固さ（= 質量 × ω² の力の固さ）なので、軽いつま先の箱は同じ Hz だと同じ荷重でずっと深く沈む。足裏の固さ（面積あたりの力の固さ）を
            // かかとと同じにするため、つま先の Hz は √(かかとの質量 / つま先の質量 × つま先の面積 / かかとの面積) 倍（かかとの Hz = FootContactHz）。
            foreach (var leg in AllLegs())
            {
                var heelHalf = halfExtents.Foot;
                var toeHalf = FootGeometry.ToeHalf(heelHalf, leg.Coxa.HasValue);
                // 尖った足（基節の脚）は、尖端（つま先の柱）が足の荷重を全部受ける（かかとの箱は床に着かない）ので、面積ではなく力の固さをかかとと同じにする
                // （面積比で換算すると 0.4 倍の固さになり、体重の 1/6 で約 60 mm 沈んで、足の部品が指令した床の力を出せない: docs/plans/GAIT_SPIKE.md §12）。
                var areaRatio = leg.Coxa.HasValue ? 1f : toeHalf.X * toeHalf.Z / (heelHalf.X * heelHalf.Z);
                var ratio = (world.GetMass(leg.Heel) / world.GetMass(leg.Toe)) * areaRatio;
                world.SetContactFrequency(leg.Heel, layer.FootContactHz);
                world.SetContactFrequency(leg.Toe, layer.FootContactHz * MathF.Sqrt(ratio));
            }
        }

        if (_tuning.Locomotion is { } stack)
        {
            // 基節を持つ脚（六足・八足）を層で駆動する体にだけ: 荷重の鎖と基節の蝶番を固くする（二足と基節の無い体は何もしない）。
            if (stack.MultiLegChainHz > 0f)
            {
                StiffenLegChains(stack.MultiLegChainHz);
            }

            if (stack.CoxaServoHz > 0f)
            {
                StiffenCoxaServos(stack.CoxaServoHz);
            }

            CrouchLegs(stack.StandKneeFlexDegrees * (MathF.PI / 180f));
        }
    }

    /// <summary>体の剛体すべて（Aigis の 13 部位 + つま先 2 つ）。</summary>
    public IReadOnlyList<int> AllParts => _all;

    /// <summary>
    /// 体の +X 側（人の左。Aigis の Right）の腕・脚・足・つま先か。左右の腕・脚は 1 つの格子（−X 側の向き）を共有し、この側は X で鏡に写して使う
    /// （<see cref="Voxels.BoxerBody"/>）。
    /// </summary>
    public bool OnPlusXSide(int part) => Array.IndexOf(_plusXSide, part) >= 0;

    /// <summary>足の運び（足の置き場所の計画）。</summary>
    public Footwork Footwork => _footwork;

    /// <summary>つま先の剛体（<see cref="Footwork.Lead"/> / <see cref="Footwork.Rear"/>）。</summary>
    public int ToeId(int foot) => LegAt(foot).Toe;

    /// <summary>関節 <paramref name="kind"/> の位置の拘束がつなぐ 2 点の今の距離 [m]（関節の隙間。調べもの・テスト用）。無ければ null。</summary>
    internal float? JointGap(HumanoidRagdoll.RagdollJoint kind)
        => _joints.FirstOrDefault(j => j.Joint == kind) is { } joint && _world.GetJointAnchors(joint.PrimaryConstraintId) is { } a ? Vector3.Distance(a.AnchorA, a.AnchorB) : null;

    /// <summary>かかと側の足の剛体（<see cref="Footwork.Lead"/> / <see cref="Footwork.Rear"/>）。</summary>
    public int HeelId(int foot) => LegAt(foot).Heel;

    /// <summary>足の運びの番号の脚のすねの剛体（調べもの用）。</summary>
    internal int ShinIdOf(int foot) => LegAt(foot).Shin;

    /// <summary>
    /// 体の版（物理の憲法の L2〜L3: つながった物・生理・運動制御・感覚）。足の運び・関節の位置・非線形のダメージ（意識と崩れ落ち）のように、
    /// 同じ入力から違う試合になる変更で上げる。材料の値・材料の局所の式の変更は材料の版（<see cref="Materials.MaterialTable.Version"/>）。
    /// 記録は両方の版を持ち、どちらかが違う記録は再生しない（黙ってどこかでずれる）。2026-11-28 に PhysicsVersion から分けた（番号は続き）。
    /// </summary>
    public const int BodyVersion = 123; // 握った武器の振りも有効質量の道（体の分・腕の分の式をやめる）。123、仮・physics-layers P5d。122: 肘打ちも有効質量の道（`ArticulatedStrike`）へ。122、仮・physics-layers P5b。121: 当たりの有効質量の道を、関節駆動でない体は全部 `ArticulatedMass` に（`ArticulatedImpact` の設定を消した。標準の体は変わらない。121、仮・physics-layers P5a）・手の組織の密度を実物へ（素手の拳 0.16 → 0.61 kg。MaterialVersion 4。120、仮・physics-layers）・股・膝・足首の位置の拘束を 20 Hz に（`FighterTuning.Default` の `HipJointHz` ほか。蹴りの振りの開き 膝 68 → 16 mm・足首 63 → 21 mm。119、仮・physics-layers）・支えの対の試合の体に仮想の足裏の広げ（外から足す水平の力。`LocomotionTuning.AssistSoleMargin` 0.10 m。118、仮）・体・グローブ・靴の摩擦を、外側の面の材質の値から（`VoxelMechanics.Friction`、MaterialVersion 3。117、仮）・試合の世界の摩擦をクーロンの法則に（接点の数で割る Bepu 2.4 の上限を戻す。116、仮）・手足の支えの対（対の道）の持ち上げを床の衝撃から引く（立っている間のすねが削れていた。115、仮、枝 claude/rise-b8）・床の衝撃のエネルギーを 1 歩ごとの仕事（力積 × 前後の速さの平均）の和に（跳ね続ける手が上腕を断つのを直す。114、仮、枝 claude/rise-b8）・股の振りの上限 90 → 100°（起き上がりに要る最小。113、仮、枝 claude/rise-b8）・手に持つ武器の当たり（相手の体・武器どうし・つなぎ）を 2 歩に 1 度（はめる物は毎歩。112、仮）・握った武器が持ち主の体に当たるかを 4 歩に 1 度（区間の動きを続けて掃く。111、仮）・背骨 20 Hz・肩 45 Hz・肘 60 Hz の関節、首の減衰を臨界に（腰の回りが胸・腕へ届く、段 2a、110、仮）・頭の回りを首と胴につながった体として解く・脳しんとうの値を実物の目安から（ConcussionSpin 38・戻り 0.0208、109、仮）・グローブの手首を芯の後ろへ（芯 = 素手の拳の真ん中、108）・基準の体を実物へ（体重と慣性をボクセルの実測から・175 cm の体・筋の置き直し、107、確定、枝 claude/base-body-v2）・釣り合いの傾き（作用点が足の外へ出る分だけ加速度と重力の向きへ傾ける）・腰と胴の筋の減衰を 1 歩で止めきる量まで（106、仮番号）・ガルヴァ: はめた鎌の固めた手首・組織の材質・体を保つ筋に材質の強さ（105）・足の運び（104）: 加速度でずれた床反力の作用点から足の荷重を出し、体重の乗った足・ひねりの軸足を後にして構えへ近づく 1 歩で選ぶ・切り返しで宙の足を計画し直す（104）。履歴は docs/VERSIONS.md

    /// <summary>
    /// 旧い名前（体の版 <see cref="BodyVersion"/> と同じ値）。ドリルの記録の見出しが読む。版の組を書くときは <see cref="PhysicsVersions.Label"/>。
    /// </summary>
    public const int PhysicsVersion = BodyVersion;

    public string Name { get; }
    public HumanoidRagdoll.Parts Parts { get; }
    public HumanoidRagdoll.HalfExtents HalfExtents { get; }
    public float TotalMass { get; private set; }

    /// <summary>
    /// 体がまだ支えている質量 [kg]: 切り落とされた・折れてぶら下がる先の部位（<see cref="_detached"/>）を除いた分。体を支える力（ホバー）・歩く力・
    /// 拳に借りる体の質量・体のバネはこの質量で計る。失った脚の分まで支えると、軽くなった体が押し上げられて跳ね上がった（2026-11-17、
    /// 両脚を腿の付け根で失った体が起き上がる途中に 55 cm 浮いて裏返った）。何も外れていなければ <see cref="TotalMass"/> そのもの。
    /// 近道: 肉でぶら下がる先の重さも体から外す（本当は肉が体へ引っぱる）。
    /// </summary>
    public float SupportedMass => _detached.Count == 0 ? TotalMass : UnseveredMass(_all);

    /// <summary>体がまだ支えている脚の質量 [kg]（<see cref="SupportedMass"/> と同じく、外れた部位を除く）。</summary>
    private float SupportedLegMass => _detached.Count == 0 ? _legMass : UnseveredMass(_legBodies);

    /// <summary>脚の剛体（腿・すね・かかと側の足・つま先。<see cref="_legMass"/> と同じ並び）。</summary>
    private readonly int[] _legBodies;

    /// <summary><paramref name="bodies"/> のうち体から外れていないものの質量の和（毎歩呼ぶので配列を作らない）。</summary>
    private float UnseveredMass(int[] bodies)
    {
        var mass = 0f;
        for (var i = 0; i < bodies.Length; i++)
        {
            if (!_detached.Contains(bodies[i]))
            {
                mass += _world.GetMass(bodies[i]);
            }
        }

        return mass;
    }

    internal void RefreshVoxelMass()
    {
        TotalMass = _all.Sum(_world.GetMass);
        _legMass = _legBodies.Sum(_world.GetMass);
        var pelvisY = _world.GetState(Parts.Pelvis).Position.Y;
        var footBottom = pelvisY - _standHeight;
        var height = _world.GetState(Parts.Head).Position.Y + HalfExtents.Head.Y - footBottom;
        _inertia = BodyInertia.Cylinder(TotalMass, height, HalfExtents.Chest.X);
    }
    /// <summary>
    /// 傷の前線の再生を 1 回の抽選ぶん進める（<see cref="BoxerBody.Regrow"/>。VFC の休み・両者ダウン: <see cref="BoxingGame"/>）。
    /// 死んだ体は再生しない。骨が元の遠い端までつながり直した切り株は、その先の部位を芽から生え直させる（<see cref="Reconnect"/>）。
    /// 脚が戻って体を支えられるようになれば、脚が支えられずに倒れた「起き上がらない」を外す。戻したセルの数を返す。
    /// </summary>
    /// <param name="random">再生の抽選の乱数（試合の種から作った専用の流れ）。</param>
    /// <param name="advance">前線を進める距離 [m]（速さ × 間隔 × 倍率）。</param>
    internal RegrowReport Regrow(Random random, float advance)
    {
        if (IsDead || Voxels is not { } body)
        {
            return new RegrowReport(0, [], []);
        }

        _rebudded.Clear();
        _newPieces.Clear();
        // 肉でぶら下がる破片・骨がつながった破片は生きている体の一部（再生する）。その切り株は切れ目の先へ伸ばさない。
        var result = body.Regrow(random, advance, id => Owns(id) || HangsByFlesh(id) || _welds.Exists(w => w.Fragment == id),
            id => _fleshLinks.Exists(l => l.Stub == id) || _welds.Exists(w => w.Stub == id));
        foreach (var part in result.Reconnected)
        {
            Reconnect(part);
        }

        if (result.Restored > 0)
        {
            for (var i = 0; i < _fleshLinks.Count; i++)
            {
                if (_fleshLinks[i].Bridge is { Grown: false } bridge)
                {
                    _fleshLinks[i] = _fleshLinks[i] with { Bridge = bridge with { Grown = true } }; // 戻った肉も橋として数える（WatchFleshLinks がバネを固くする）
                }
            }
        }

        KnitBones(random, advance);

        if (_legsGaveOut && CanStand)
        {
            _legsGaveOut = false;
        }

        return new RegrowReport(result.Restored, [.. _rebudded], [.. _newPieces]);
    }

    /// <summary>折れた骨が曲がったままつながった所: 切り株、破片、両者をつなぐ玉継手と、その時の向きに固定する向きのサーボ。</summary>
    private readonly record struct BoneWeld(int Stub, int Fragment, int Socket, int Servo);

    private readonly List<BoneWeld> _welds = [];

    /// <summary>折れた骨が曲がったままつながった所の数（調べもの・表示用）。</summary>
    public int KnitBonesCount => _welds.Count;

    /// <summary>
    /// 肉でつながった骨折の、肉の橋の今の断面の割合（0..1、<see cref="FleshBridge.Measure"/>）・向きのバネの固有振動数 [Hz]（調べもの・診断の映像用）。
    /// 破片 <paramref name="fragment"/> がぶら下がっていなければ null。
    /// </summary>
    public (float Fraction, float SpringHz)? FractureState(int fragment)
    {
        var link = _fleshLinks.FirstOrDefault(l => l.Fragment == fragment);
        if (!HangsByFlesh(fragment))
        {
            return null;
        }

        var fraction = link.Bridge?.Measure().Fraction ?? 1f;
        return (fraction, link.FullHz * MathF.Sqrt(fraction));
    }

    /// <summary>剛体 <paramref name="fragment"/> が、骨がつながって体の一部に戻った破片か。</summary>
    public bool IsKnit(int fragment) => _welds.Exists(w => w.Fragment == fragment);

    /// <summary>
    /// 骨の癒合（VFC の再生、2026-11-18 ユーザーの指定「先に肉を直して、バネが硬くなってやや真っすぐなってから最後に骨がなおって骨折による関節は固定」）:
    /// 肉でつながった骨折のうち、肉の橋が元の断面まで戻り（<see cref="FleshBridge.Measure"/> の割合 1）、切れ目の両側の面に骨のセルがあるものは、抽選ごとに
    /// セルの再生と同じ確率（進める距離 / セルの大きさ を k 回の pass に分けたもの）で骨がつながる。つながったら肉のつなぎを外し、その時の向きのまま固定する
    /// （<see cref="WeldBone"/>）。曲がったままつながる（目標の向きを折れる前へ戻さない）。
    /// </summary>
    private void KnitBones(Random random, float advance)
    {
        if (Voxels is not { } body || _fleshLinks.Count == 0)
        {
            return;
        }

        foreach (var link in _fleshLinks.ToList())
        {
            if (link.Bridge is not { } bridge || link.Fragment == Parts.Head || bridge.Measure().Fraction < 1f
                || body.BoneFaces(link.Stub, link.Fragment) is not { StubBone: > 0, FragmentBone: > 0 } faces)
            {
                continue;
            }

            var layers = advance / MathF.Max(1e-6f, faces.CellSize);
            var passes = Math.Max(1, (int)MathF.Ceiling(layers));
            var knit = false;
            for (var pass = 0; pass < passes && !knit; pass++)
            {
                knit = random.NextSingle() < layers / passes;
            }

            if (knit)
            {
                WeldBone(link, faces.BendStrength);
            }
        }
    }

    /// <summary>
    /// 折れた骨がつながった: 肉のつなぎ（玉継手・向きのバネ）を外し、切り株と破片をその時の相対の向きのまま固定する（首の溶接 <c>BreakNeck</c> と同じ作り:
    /// 玉継手 + 向きのサーボ、固さ <see cref="FighterTuning.FractureLinkHz"/>）。向きのサーボが出せるトルクは、折れ目の骨の断面が曲げに持ちこたえる強さ
    /// <paramref name="boneBend"/>（骨のセルの強さ × 断面積 × 軸からの距離の和。肉の橋の曲げの強さと同じ式で、骨のセルで数える: つながった骨は折れる前の骨と
    /// 同じ強さで曲げを受ける）。破片は体の一部に戻る（自分の体とはぶつけない）。その先の関節（肘・膝・足首）が破片に付け替わっていれば、作ったときと同じ関節と
    /// 筋肉を破片との間に作り直し、腕・脚を駆動する体に戻す（<see cref="RestoreLimbs"/>）。
    /// </summary>
    private void WeldBone(FleshLink link, float boneBend)
    {
        var anchor = _world.GetJointAnchors(link.Socket)?.AnchorA ?? _world.GetState(link.Fragment).Position;
        foreach (var constraint in new[] { link.Socket, link.Spring })
        {
            if (_world.HasConstraint(constraint))
            {
                _world.RemoveConstraint(constraint, forget: true);
            }
        }

        _fleshLinks.Remove(link);
        var a = _world.GetState(link.Stub);
        var b = _world.GetState(link.Fragment);
        var socket = AddSocketAt(link.Stub, link.Fragment, anchor);
        var servo = _world.AddAngularServo(link.Stub, link.Fragment, Quaternion.Concatenate(b.Orientation, Quaternion.Conjugate(a.Orientation)),
            _tuning.FractureLinkHz, 1f, _tuning.ArmServoMaxSpeed, 0f, boneBend);
        _welds.Add(new BoneWeld(link.Stub, link.Fragment, socket, servo));
        Voxels?.HealBone(link.Stub);
        ReleaseDeadGrips(link.Fragment); // 力の抜けた手が持っていた物は放す（つながった腕は、また自分で握る）
        foreach (var arm in _arms)
        {
            if (arm.GloveBody == link.Fragment)
            {
                arm.WornLoose = false;
            }
        }

        foreach (var other in _all.Where(id => !_detached.Contains(id)))
        {
            _world.SetPairCollisionEnabled(link.Fragment, other, false); // 体の一部に戻った（自分の体とはぶつけない）
        }

        // 破片にぶら下がっていた先の部位（上腕の骨折の前腕・腿の骨折のすね・すねの骨折の足）: 作ったときと同じ関節と筋肉を、破片との間に作り直す。
        for (var i = 0; i < _joints.Count; i++)
        {
            var joint = _joints[i];
            if (joint.ParentPart != link.Fragment || !_rest.TryGetValue(joint.ChildPart, out var rest) || rest.Kind is not { } kind)
            {
                continue;
            }

            var hold = _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA ?? anchor;
            RemoveConstraints(joint.AllConstraintIds);
            var f = _world.GetState(link.Fragment);
            var parentLocal = Vector3.Transform(hold - f.Position, Quaternion.Conjugate(f.Orientation));
            _joints[i] = HumanoidRagdoll.AttachJointAt(_world, kind, link.Fragment, joint.ChildPart, parentLocal, rest.ChildLocal, _tuning.TorqueScale, JointHz(_tuning, kind), JointHz(_tuning, kind));
            AddLimbServo(kind, link.Fragment, joint.ChildPart);
            var chain = new List<int> { joint.ChildPart };
            if (KindOf(joint.ChildPart) == BodyPartKind.Shin)
            {
                chain.Add(AllLegs().First(l => l.Shin == joint.ChildPart).Heel);
            }

            if (chain.Exists(id => KindOf(id) == BodyPartKind.Foot))
            {
                chain.Add(AllLegs().First(l => chain.Contains(l.Heel)).Toe);
            }

            foreach (var part in chain)
            {
                _detached.Remove(part);
            }

            foreach (var part in chain)
            {
                foreach (var other in _all.Where(id => id != part && !_detached.Contains(id)))
                {
                    _world.SetPairCollisionEnabled(part, other, false);
                }

                _world.SetPairCollisionEnabled(part, link.Fragment, false);
            }
        }

        RestoreLimbs();
        // 脚: 体重を受けられる長さは、今の曲がった形で（折れ目をはさむ 2 つの関節の、今の距離と作ったときの距離の差だけ短い）。
        foreach (var leg in _legParts)
        {
            var side = leg.AigisLeft ? 0 : 1;
            var thigh = leg.AigisLeft ? Parts.LeftThigh : Parts.RightThigh;
            if (link.Stub != thigh && link.Stub != leg.Shin || _legSevered[side])
            {
                continue;
            }

            var pelvis = _world.GetState(Parts.Pelvis);
            var hip = pelvis.Position + Vector3.Transform(leg.PivotOnPelvis, pelvis.Orientation);
            var knee = _joints.FirstOrDefault(j => j.ChildPart == leg.Shin);
            var ankle = _joints.FirstOrDefault(j => j.ChildPart == leg.Heel);
            var kneeAt = _world.GetJointAnchors(knee.PrimaryConstraintId)?.AnchorA;
            var ankleAt = _world.GetJointAnchors(ankle.PrimaryConstraintId)?.AnchorA;
            var shortfall = link.Stub == thigh && kneeAt is { } k
                ? leg.ThighToKnee.Length() - Vector3.Distance(hip, k)
                : kneeAt is { } k2 && ankleAt is { } a2 ? leg.ShinLength - Vector3.Distance(k2, a2) : 0f;
            _legSupport[side] = _legFull - MathF.Max(0f, shortfall);
        }
    }

    /// <summary>
    /// 作ったときの関節（生え直す部位の側）: 関節の種類（つま先の蝶番は null）、親の剛体、関節の所（親・子のローカル）、親に対する子の向き。
    /// </summary>
    private readonly record struct RestJoint(HumanoidRagdoll.RagdollJoint? Kind, int Parent, Vector3 ParentLocal, Vector3 ChildLocal, Quaternion Relative)
    {
        public static RestJoint Of(PhysicsWorld world, HumanoidRagdoll.RagdollJoint? kind, int parent, int child, Vector3 anchorOnParent, Vector3 anchorOnChild)
        {
            var p = world.GetState(parent);
            var c = world.GetState(child);
            return new RestJoint(kind, parent,
                Vector3.Transform(anchorOnParent - p.Position, Quaternion.Conjugate(p.Orientation)),
                Vector3.Transform(anchorOnChild - c.Position, Quaternion.Conjugate(c.Orientation)),
                Quaternion.Concatenate(c.Orientation, Quaternion.Conjugate(p.Orientation)));
        }
    }

    /// <summary>生え直せる部位（子の剛体）ごとの、作ったときの関節。</summary>
    private readonly Dictionary<int, RestJoint> _rest = [];

    /// <summary>
    /// 観測用（motionaudit）: つながっている関節ごとの、親の側の関節の点と子の側の関節の点の距離 [m]（関節の隙間）。つま先は作ったときの
    /// 母趾球の点（両方の剛体のローカル）で測る。読むだけで、試合の計算は変えない。
    /// </summary>
    internal IEnumerable<(string Joint, float Gap)> JointGaps()
    {
        foreach (var joint in _joints)
        {
            if (!_detached.Contains(joint.ChildPart) && _world.GetJointAnchors(joint.PrimaryConstraintId) is { } anchors)
            {
                yield return (joint.Joint.ToString(), Vector3.Distance(anchors.AnchorA, anchors.AnchorB));
            }
        }

        foreach (var leg in AllLegs())
        {
            if (_detached.Contains(leg.Toe) || _detached.Contains(leg.Heel) || !_rest.TryGetValue(leg.Toe, out var rest))
            {
                continue;
            }

            var heel = _world.GetState(leg.Heel);
            var toe = _world.GetState(leg.Toe);
            var onHeel = heel.Position + Vector3.Transform(rest.ParentLocal, heel.Orientation);
            var onToe = toe.Position + Vector3.Transform(rest.ChildLocal, toe.Orientation);
            yield return (leg.Toe == ToeId(0) ? "LeftToe" : leg.Toe == ToeId(1) ? "RightToe" : "Toe", Vector3.Distance(onHeel, onToe));
        }
    }

    /// <summary>握って持つ武器の剛体ごとの切っ先（武器のローカル。<see cref="RegisterBladeTip"/>）。</summary>
    private readonly Dictionary<int, Vector3> _bladeTips = [];

    /// <summary>
    /// 握って持つ武器（剛体 <paramref name="body"/>）の切っ先の点（武器のローカル、<c>Weapon.TipOf</c>）を覚える。切っ先の目標と実際の切っ先
    /// （<see cref="BladeTipWorld"/>・<see cref="BladeTipTargetWorld"/>）と、切っ先の揺れを抑える手首の力（<see cref="DriveBladeTip"/>）に使う。
    /// </summary>
    internal void RegisterBladeTip(int body, Vector3 tipLocal) => _bladeTips[body] = tipLocal;

    /// <summary>手 <paramref name="hand"/> が握って持つ武器の、今の切っ先（ワールド）。武器を握っていなければ null（素手・はめた物）。</summary>
    public Vector3? BladeTipWorld(Hand hand) => _arms[(int)hand].Tip;

    /// <summary>
    /// 手 <paramref name="hand"/> が握って持つ武器の、切っ先の目標（ワールド）= 手の目標の位置 ＋ 武器の向きの目標で回した「握り → 切っ先」。
    /// 新しい指令ではなく、<see cref="FighterCommand"/> の手の位置と向きから出す。向きの指令が無い歩・武器を握っていない手は null。
    /// </summary>
    public Vector3? BladeTipTargetWorld(Hand hand) => _arms[(int)hand].TipTarget;

    /// <summary>直近の <see cref="Regrow"/> で芽から生え直し始めた部位と、古い中身を写して床に残した破片の剛体（呼び出し側の後始末・中継の記録）。</summary>
    private readonly List<int> _rebudded = [];
    private readonly List<int> _newPieces = [];

    /// <summary>
    /// 骨が元の遠い端までつながり直した部位 <paramref name="part"/>（<see cref="BoxerBody.Regrow"/>）: 切れ目をまたいでぶら下がっていた肉のつなぎを外し
    /// （ぶら下がっていた先は床の破片として残る）、その先の部位（肘から先・膝から先・足首から先）が体から外れていれば、芽から生え直させる
    /// （<see cref="Rebud"/>）。腕・脚がそろったら、また駆動する体に戻す（<see cref="RestoreLimbs"/>）。
    /// </summary>
    private void Reconnect(VoxelPart part)
    {
        var id = part.Body.BodyId;
        ReleaseFleshLinks(id);
        foreach (var (child, rest) in _rest)
        {
            if (rest.Parent == id && rest.Kind is not null && _detached.Contains(child))
            {
                Rebud(child);
                break;
            }
        }

        RestoreLimbs();
    }

    /// <summary>剛体 <paramref name="body"/> を切り株か破片に持つ、肉のつなぎ（折れた骨をまたいだ肉）を外す。</summary>
    private void ReleaseFleshLinks(int body)
    {
        for (var i = _fleshLinks.Count - 1; i >= 0; i--)
        {
            var link = _fleshLinks[i];
            if (link.Stub != body && link.Fragment != body)
            {
                continue;
            }

            foreach (var constraint in new[] { link.Socket, link.Spring })
            {
                if (_world.HasConstraint(constraint))
                {
                    _world.RemoveConstraint(constraint, forget: true);
                }
            }

            _fleshLinks.RemoveAt(i);
        }
    }

    /// <summary>
    /// 体から外れていた部位 <paramref name="child"/>（足ならつま先も一緒に）を、芽から生え直させる（VFC の再生、指示書 F の 2）:
    /// <list type="number">
    /// <item>古い中身は、関節の側の 1 層（芽）を残して、同じ位置・向き・中身の破片として床に残す（<see cref="BoxerBody.Rebud"/>）。古い部位にぶら下がって
    /// いた先（すねの先の足）・握っていた物は、その破片へ付け替える。</item>
    /// <item>部位の剛体（同じ id）は、親（つながり直した切り株）の関節の所へ、作ったときの関節の向き（休みの形）で置き直し、生成時と同じ関節の拘束・
    /// 角度の制限・筋肉（サーボ）を作り直す。体から外れた印を外し、自分の体とはまたぶつけない。</item>
    /// </list>
    /// 剛体の位置を書き換えるのは軸（§1.1: 位置を書くのは生成の直後だけ）の例外で、中身がほぼ空の部位を新しく作るのと同じ扱い（docs/DEBT.md）。
    /// </summary>
    private void Rebud(int child)
    {
        if (Voxels is not { } body || !_rest.TryGetValue(child, out var rest) || rest.Kind is not { } kind)
        {
            return;
        }

        int[] chain = KindOf(child) == BodyPartKind.Foot ? [child, AllLegs().First(l => l.Heel == child).Toe] : [child];
        foreach (var part in chain)
        {
            ReleaseFleshLinks(part);
        }

        // その先にぶら下がっていて、まだ体から外れたままの部位（膝から先を生え直すときの足）: 関節の所を覚えて外す（下で床の破片へ付け替える）。
        var hanging = new List<(int Index, Vector3 Anchor)>();
        for (var i = 0; i < _joints.Count; i++)
        {
            var joint = _joints[i];
            if (!chain.Contains(joint.ParentPart) || chain.Contains(joint.ChildPart))
            {
                continue;
            }

            var anchor = _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA ?? _world.GetState(joint.ChildPart).Position;
            RemoveConstraints(joint.AllConstraintIds);
            RemoveServosBetween(joint.ParentPart, joint.ChildPart);
            hanging.Add((i, anchor));
        }

        // 部位そのものの関節（今は床の破片にぶら下がる玉継手か、何もつながっていない）。
        var index = _joints.FindIndex(j => j.ChildPart == child);
        (int Parent, Vector3 Anchor)? oldHold = null; // 古い中身がぶら下がっていた床の破片と、その玉継手の所（写した破片へ付け替える）
        if (index >= 0)
        {
            if (_joints[index].ParentPart >= 0 && _world.GetJointAnchors(_joints[index].PrimaryConstraintId)?.AnchorA is { } held)
            {
                oldHold = (_joints[index].ParentPart, held);
            }

            RemoveConstraints(_joints[index].AllConstraintIds);
            if (_joints[index].ParentPart >= 0)
            {
                RemoveServosBetween(_joints[index].ParentPart, child);
            }
        }

        // 足の古い中身と古いつま先の中身は、母指球の所でつながったまま床に残す。
        var heelState = _world.GetState(child);
        Vector3? ball = chain.Length > 1 ? heelState.Position + Vector3.Transform(_rest[chain[1]].ParentLocal, heelState.Orientation) : null;
        var pieces = new Dictionary<int, int>();
        foreach (var part in chain)
        {
            var local = part == child ? rest.ChildLocal : _rest[part].ChildLocal;
            if (body.Rebud(part, local) is { } piece)
            {
                pieces[part] = piece.Body.BodyId;
                _newPieces.Add(piece.Body.BodyId);
                MoveDeadGripsOff(part, piece.Body.BodyId);
            }
            else
            {
                ReleaseDeadGrips(part); // 古い中身が芽の 1 層しか無い: 握っていた物は放す（芽と一緒に体へ引き戻さない）
            }
        }

        if (oldHold is { } hold && pieces.TryGetValue(child, out var childPiece))
        {
            AddSocketAt(hold.Parent, childPiece, hold.Anchor); // 床の古い上腕の破片と古い前腕の中身は、つながったまま
        }

        foreach (var arm in _arms)
        {
            if (chain.Contains(arm.GloveBody))
            {
                // 古い手は床の破片の側（拳の所はそのまま）。生え直した腕に拳を付け直すのは、腕がそろったとき（RestoreLimbs）。
                var glove = arm.GlovePosition(_world);
                if (pieces.TryGetValue(arm.GloveBody, out var to))
                {
                    var t = _world.GetState(to);
                    arm.AttachGlove(to, Vector3.Transform(glove - t.Position, Quaternion.Conjugate(t.Orientation)));
                }
            }
        }

        foreach (var (i, anchor) in hanging)
        {
            var joint = _joints[i];
            if (pieces.TryGetValue(joint.ParentPart, out var piece))
            {
                var socket = AddSocketAt(piece, joint.ChildPart, anchor);
                _joints[i] = joint with { ParentPart = piece, PrimaryConstraintId = socket, TorqueConstraintId = socket, AllConstraintIds = [socket] };
            }
            else
            {
                _joints[i] = joint with { ParentPart = -1, PrimaryConstraintId = -1, TorqueConstraintId = -1, AllConstraintIds = [] };
            }
        }

        if (ball is { } at && pieces.TryGetValue(chain[0], out var heelPiece) && pieces.TryGetValue(chain[1], out var toePiece))
        {
            AddSocketAt(heelPiece, toePiece, at);
        }

        // 休みの形へ置き直す（親から子へ）。つま先は足の蝶番を付けたまま、足と一緒に置き直す。
        foreach (var part in chain)
        {
            var joint = part == child ? rest : _rest[part];
            var parent = _world.GetState(joint.Parent);
            var orientation = Quaternion.Concatenate(joint.Relative, parent.Orientation);
            var position = parent.Position + Vector3.Transform(joint.ParentLocal, parent.Orientation) - Vector3.Transform(joint.ChildLocal, orientation);
            _world.SetDynamicPose(part, position, orientation);
            _world.SetLinearVelocity(part, parent.LinearVelocity + Vector3.Cross(parent.AngularVelocity, position - parent.Position));
            _world.SetAngularVelocity(part, parent.AngularVelocity);
        }

        var group = HumanoidRagdoll.AttachJointAt(_world, kind, rest.Parent, child, rest.ParentLocal, rest.ChildLocal, _tuning.TorqueScale, JointHz(_tuning, kind), JointHz(_tuning, kind));
        if (index >= 0)
        {
            _joints[index] = group;
        }
        else
        {
            _joints.Add(group);
        }

        AddLimbServo(kind, rest.Parent, child);
        Voxels?.RebuildJointContact(rest.Parent, child, rest.ParentLocal); // 生え直した芽と親の端が、いま接しているセルの組から数え直す
        foreach (var part in chain)
        {
            _detached.Remove(part);
        }

        _rebudded.Add(child);

        foreach (var part in chain)
        {
            foreach (var other in _all)
            {
                if (other != part && !_detached.Contains(other))
                {
                    _world.SetPairCollisionEnabled(part, other, false); // 自分の体とはぶつけない（作ったときと同じ）
                }
            }
        }
    }

    /// <summary>力の抜けた手（剛体 <paramref name="hand"/>）がまだ握っている・はめている物を放す。</summary>
    private void ReleaseDeadGrips(int hand)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            if (_deadGrips[i].Hand != hand)
            {
                continue;
            }

            if (_world.HasConstraint(_deadGrips[i].Socket))
            {
                _world.RemoveConstraint(_deadGrips[i].Socket, forget: true);
            }

            _deadGrips.RemoveAt(i);
        }
    }

    /// <summary>剛体 <paramref name="a"/> と <paramref name="b"/> を、ワールドの点 <paramref name="anchor"/> で玉継手につなぐ。</summary>
    private int AddSocketAt(int a, int b, Vector3 anchor)
    {
        var sa = _world.GetState(a);
        var sb = _world.GetState(b);
        return _world.AddBallSocket(a, b, Vector3.Transform(anchor - sa.Position, Quaternion.Conjugate(sa.Orientation)),
            Vector3.Transform(anchor - sb.Position, Quaternion.Conjugate(sb.Orientation)));
    }

    private void RemoveConstraints(IEnumerable<int> constraints)
    {
        foreach (var id in constraints)
        {
            if (_world.HasConstraint(id))
            {
                _world.RemoveConstraint(id);
            }
        }
    }

    /// <summary>
    /// 力の抜けた手（剛体 <paramref name="hand"/>）がまだ握っている・はめている物を、<paramref name="piece"/>（古い中身を写した床の破片）へ付け替える
    /// （同じ所で: 玉継手のワールドの所を写す）。
    /// </summary>
    private void MoveDeadGripsOff(int hand, int piece)
    {
        for (var i = 0; i < _deadGrips.Count; i++)
        {
            var grip = _deadGrips[i];
            if (grip.Hand != hand)
            {
                continue;
            }

            var anchor = _world.GetJointAnchors(grip.Socket)?.AnchorA;
            if (_world.HasConstraint(grip.Socket))
            {
                _world.RemoveConstraint(grip.Socket, forget: true);
            }

            if (anchor is not { } at)
            {
                _deadGrips.RemoveAt(i--);
                continue;
            }

            var p = _world.GetState(piece);
            var link = _world.AddBallSocket(piece, grip.Held, Vector3.Transform(at - p.Position, Quaternion.Conjugate(p.Orientation)), grip.HeldLocal, frequency: 17.87f, dampingRatio: 1f);
            _deadGrips[i] = grip with { Socket = link, Hand = piece };
        }
    }

    /// <summary>生え直した関節の筋肉（肘・膝・足首のサーボ）を、作ったときと同じに付ける（腕は <see cref="Arm.AddElbowServo"/>、脚は <see cref="HumanoidRagdoll.AddLegServos"/> と同じ値）。</summary>
    private void AddLimbServo(HumanoidRagdoll.RagdollJoint kind, int parent, int child)
    {
        var p = Parts;
        switch (kind)
        {
            case HumanoidRagdoll.RagdollJoint.LeftElbow or HumanoidRagdoll.RagdollJoint.RightElbow:
                _arms.First(a => a.Forearm == child).AddElbowServo(_world, _tuning, parent);
                break;
            case HumanoidRagdoll.RagdollJoint.LeftKnee or HumanoidRagdoll.RagdollJoint.RightKnee:
            {
                var knee = _world.AddTwistServo(parent, child, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, 0f,
                    frequency: _tuning.LegServoHz, maxForce: _tuning.KneeMaxTorque * _tuning.TorqueScale);
                if (child == p.LeftShin)
                {
                    _legs = _legs with { LeftKnee = knee };
                }
                if (child == p.RightShin)
                {
                    _legs = _legs with { RightKnee = knee };
                }
                AllLegs().First(l => l.Shin == child).KneeServo = knee;
                break;
            }
            case HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle:
            {
                var ankle = _world.AddTwistServo(parent, child, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, 0f,
                    frequency: _tuning.LegServoHz, maxForce: _tuning.AnkleMaxTorque * _tuning.TorqueScale);
                if (child == p.LeftFoot)
                {
                    _legs = _legs with { LeftAnkle = ankle };
                }
                if (child == p.RightFoot)
                {
                    _legs = _legs with { RightAnkle = ankle };
                }
                AllLegs().First(l => l.Heel == child).AnkleServo = ankle;
                break;
            }
        }

        Array.Fill(_servoSettings, -1f); // 作り直したサーボに、次の歩で今の強さを掛け直す
    }

    /// <summary>
    /// 腕・脚がそろったら、また駆動する体に戻す: 上腕と前腕の骨が元の両端までつながり（<see cref="BoxerBody.BoneWhole"/>）、前腕が体に付いた腕は、
    /// 切り落とされた印を外して拳を付け直す（<see cref="Arm.Restore"/>）。腿・すねの骨がつながり、足・つま先まで体に付いた脚は、切れた印を外し、
    /// 体重を受けられる長さを無傷の長さに戻す。
    /// </summary>
    private void RestoreLimbs()
    {
        if (Voxels is not { } body)
        {
            return;
        }

        foreach (var arm in _arms)
        {
            if (!arm.Severed || _detached.Contains(arm.Forearm) || !body.BoneWhole(arm.UpperArm) || !body.BoneWhole(arm.Forearm))
            {
                continue;
            }

            arm.Restore(_world, _tuning, keepHand: IsKnit(arm.GloveBody));
            Array.Fill(_servoSettings, -1f);
        }

        var p = Parts;
        foreach (var leg in _legParts)
        {
            var side = leg.AigisLeft ? 0 : 1;
            var thigh = leg.AigisLeft ? p.LeftThigh : p.RightThigh;
            if (!_legSevered[side] || _detached.Contains(leg.Shin) || _detached.Contains(leg.Heel) || _detached.Contains(leg.Toe)
                || !body.BoneWhole(thigh) || !body.BoneWhole(leg.Shin))
            {
                continue;
            }

            _legSevered[side] = false;
            _legSupport[side] = _legFull;
        }
    }

    public FighterState State { get; private set; }
    public BodyCondition Condition { get; } = new();

    /// <summary>ボクセルの体（打撃で削れる中身）。無ければ常にフルパワーで、切れも死にもしない。</summary>
    public BoxerBody? Voxels { get; internal set; }

    /// <summary>臓器が壊れて死んだ。倒れたまま起き上がらない。</summary>
    public bool IsDead => DeathCause is not null;

    /// <summary>死因（壊れた臓器の名前）。生きていれば null。</summary>
    public string? DeathCause { get; private set; }

    /// <summary>その手の腕が切り落とされた（もう駆動しない）。</summary>
    public bool ArmSevered(Hand hand) => _arms[(int)hand].Severed;

    /// <summary>どちらかの脚が切り落とされた（立てない）。</summary>
    public bool LegSevered => _legSevered[0] || _legSevered[1];

    /// <summary>
    /// 部位の力（肉の残りから。0..1、肉が無くても <see cref="FighterTuning.MinMuscleStrength"/> は残る）。体から外れた部位（頭とつながっていない:
    /// つながりで分かれた下半身など）は 0（体の筋はそこへ力を出せない）。
    /// </summary>
    public float Strength(int part)
    {
        if (_detached.Contains(part))
        {
            return 0f;
        }

        var m = _tuning.MinMuscleStrength;
        return Voxels is null ? 1f : m + ((1f - m) * Voxels.Muscle(part) * Innervation(part));
    }

    /// <summary>
    /// 脊髄の働き（頸・胸・腰。<see cref="Voxels.BoxerBody.CordFunction"/>）を、神経が絶たれた筋がほどける速さ（<see cref="FighterTuning.DeadGripRelaxSeconds"/>）でならしたもの。
    /// 神経が絶たれても筋の力は一瞬で 0 にならず、使えなくなった手の握りと同じ速さで抜けていく。
    /// </summary>
    private readonly float[] _cord = [1f, 1f, 1f];

    /// <summary>
    /// 部位 <paramref name="part"/> の筋を動かす神経の働き（0..1）: 脊髄は上から下へ信号を通すので、その部位の高さまでの脊髄の働きの積。
    /// 腕は頸、胸（胴）は頸と胸、腰・脚は頸・胸・腰のすべて。頭（首の筋は別扱い）は 1。腕の力・脚の支え・胴の軸を保つ力は <see cref="Strength"/> を通ってこれに比例する。
    /// 段階の状態（麻痺）は無く、残った脊髄の断面の割合から連続に出る。
    /// </summary>
    private float Innervation(int part) => InnervationOf(KindOf(part));

    /// <summary>部位の種類 <paramref name="kind"/> の筋を動かす神経の働き（<see cref="Innervation"/> の式。頭は首の筋とは別扱いで 1）。</summary>
    private float InnervationOf(BodyPartKind kind) => kind switch
    {
        BodyPartKind.UpperArm or BodyPartKind.Forearm => _cord[0],
        BodyPartKind.Chest => _cord[0] * _cord[1],
        BodyPartKind.Head => 1f,
        _ => _cord[0] * _cord[1] * _cord[2],
    };

    /// <summary>
    /// 腕・脚・首の梁（<see cref="Aigis.Physics.Voxels.VoxelBody.BeamAxis"/>）の筋肉が曲げを支える張り（<see cref="Aigis.Physics.Voxels.VoxelBody.TieActivation"/>）を、
    /// 体の張り（<see cref="Tone"/>、意識から連続に出る）× その部位の筋を動かす神経の働きにする（首の筋は頸の脊髄: 首のサーボと同じ）。
    /// 力の入った首・腕は打撃の曲げを肉でも受け、気を失った・死んだ体（張り 0）・体から外れた部位は受動の分（筋膜・靭帯・皮膚）だけになる。
    /// </summary>
    private void UpdateBeamTone()
    {
        if (Voxels is not { } v)
        {
            return;
        }

        var tone = IsDead ? 0f : Tone;
        foreach (var part in v.Parts)
        {
            var body = part.Body;
            if (body.BeamAxis is null)
            {
                continue;
            }

            var nerve = part.Kind == BodyPartKind.Head ? _cord[0] : InnervationOf(part.Kind);
            body.TieActivation = _detached.Contains(body.BodyId) ? 0f : tone * nerve;
        }
    }

    /// <summary>脊髄の働き（頸・胸・腰）の今の値へ、<paramref name="dt"/> だけ近づける（神経が絶たれた筋がほどける速さで）。</summary>
    private void UpdateCord(float dt)
    {
        if (Voxels is not { } v)
        {
            return;
        }

        var follow = 1f - MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.DeadGripRelaxSeconds));
        for (var i = 0; i < _cord.Length; i++)
        {
            var target = v.CordFunction((MiniRing.Voxels.CordLevel)i);
            if (target != _cord[i])
            {
                _cord[i] += (target - _cord[i]) * follow;
            }
        }
    }

    /// <summary>頸の脊髄の働き（ならした値。1 = 無傷）。首の筋・腕・息に効く。</summary>
    public float CervicalCord => _cord[0];

    /// <summary>胸の脊髄の働き（ならした値）。</summary>
    public float ThoracicCord => _cord[1];

    /// <summary>腰の脊髄の働き（ならした値）。</summary>
    public float LumbarCord => _cord[2];

    /// <summary>
    /// その腕の力（上腕と前腕の平均 × 筋肉の断面積の基準体格に対する比 <see cref="BodyBuild.SectionRatio"/>）。切れていれば 0。
    /// 筋力は断面積に比例する（太い腕・大きい体ほど強い。基準体格では 1 倍）。
    /// </summary>
    public float ArmStrength(Hand hand)
    {
        var arm = _arms[(int)hand];
        // 伸びた・切れた肘の靭帯は荷重を伝えられない（Fighter.Ligaments.cs）。
        return arm.Severed ? 0f : 0.5f * (Strength(arm.UpperArm) + Strength(arm.Forearm)) * _tuning.Build.SectionRatio * ElbowLigament(hand);
    }

    /// <summary>
    /// この物理の歩で、腕が拳を目標へ押した力 [N]（ワールド。向きも大きさも、拳を目標へ引く PD 力そのもの: 腕の筋力・腕の肉の残り・
    /// 体の質量をどれだけ借りられるか・意識と倒れ方で弱る駆動の強さ、で上限が決まる）。腕を動かしていない歩（死んだ後など）は 0。
    /// 握った武器を押し込む力（<see cref="VoxelContact"/> の drive）に使う。
    /// </summary>
    public Vector3 HandPush(Hand hand)
    {
        var arm = _arms[(int)hand];
        // 棒を滑らせている手は、棒に力を伝えない（押し込む力にも数えない）。
        return arm.Severed || IsDead || (arm.SlideSpan is not null && !arm.Gripping) ? Vector3.Zero : arm.LastForce;
    }

    /// <summary>
    /// 脚の状態（Aigis の Left / Right 脚。体に付いている腿とすねの、残った筋肉の断面の割合の平均、0..1）。体格に依らない。
    /// 折れた・切れた脚は、切れ目より体に近い側（切り株）の筋肉だけで数える（切り株の断面は <see cref="Voxels.BoxerBody.Muscle"/> が切れ目の手前で測る）。
    /// </summary>
    public float LegCondition(bool aigisLeft)
    {
        var p = Parts;
        var thigh = aigisLeft ? p.LeftThigh : p.RightThigh;
        var shin = aigisLeft ? p.LeftShin : p.RightShin;
        return _detached.Contains(shin) ? Strength(thigh) : 0.5f * (Strength(thigh) + Strength(shin));
    }

    /// <summary>脚が体重を受けられる長さ [m]（股の中心から骨のつながった端まで。<see cref="_legSupport"/>）。</summary>
    public float LegSupportLength(bool aigisLeft) => _legSupport[aigisLeft ? 0 : 1];

    /// <summary>
    /// 失った脚の長さ [m]（短い方の脚が、無傷の脚より短い分）。体は短い脚の端（膝・切り株）が床に着く高さまで腰を下ろして立ち、
    /// 長い方の脚はその分だけ曲げる。両脚が付け根近くで無ければ、腰そのものが床に着いて座る（<see cref="StandTargetHeight"/>）。
    /// </summary>
    public float LegShortfall => _rearLegs.Length != 0 && HasFullLengthRearSupport() ? 0f : MathF.Max(0f, _legFull - MathF.Min(_legSupport[0], _legSupport[1]));

    /// <summary>
    /// 脚の力 = 脚の状態 × 関節トルクの基準体格に対する比 <see cref="BodyBuild.LegTorqueRatio"/>（筋肉の断面積 × 脚の長さ: 筋力は断面積に比例し、
    /// 関節のトルクは筋力 × てこの腕の長さ）。基準体格では状態そのもの。
    /// </summary>
    public float LegStrength(bool aigisLeft) => LegCondition(aigisLeft) * _tuning.Build.LegTorqueRatio;

    /// <summary>胴の力（胸と腰の平均）。</summary>
    public float CoreStrength => 0.5f * (Strength(Parts.Chest) + Strength(Parts.Pelvis));

    /// <summary>
    /// 体の傷み（0..1、戦略の層の入力 <see cref="FighterSense.SelfInjury"/> / <see cref="FighterSense.OpponentInjury"/>）: 両腕・両脚の「失った力」の平均。
    /// 1 本の手足の残りは、体に近い側と遠い側の部位（上腕と前腕・腿とすね）の、残った筋の断面の割合（<see cref="Voxels.BoxerBody.Muscle"/>）の平均で、
    /// 折れて肉で垂れた先・切り落とされた先（体が支えない部位）と切り落とされた腕は 0。<paramref name="felt"/> なら神経の働き（脊髄、<see cref="Innervation"/>）も掛ける
    /// （自分が感じる力の抜け）。相手から見るとき（false）は見えている量だけ: 削れた肉・垂れた腕・落ちた部位。意識・臓器は入れない（CLAUDE.md §1.7）。
    /// ボクセルの無い体は 0。読むだけで、体の物理には響かない。
    /// </summary>
    public float Injury(bool felt)
    {
        if (Voxels is null)
        {
            return 0f;
        }

        var p = Parts;
        var kept = 0f;
        foreach (var arm in _arms)
        {
            kept += arm.Severed ? 0f : 0.5f * (Remaining(arm.UpperArm, felt) + Remaining(arm.Forearm, felt));
        }

        kept += 0.5f * (Remaining(p.LeftThigh, felt) + Remaining(p.LeftShin, felt));
        kept += 0.5f * (Remaining(p.RightThigh, felt) + Remaining(p.RightShin, felt));
        foreach (var leg in _rearLegs)
        {
            kept += 0.5f * (Remaining(leg.Thigh, felt) + Remaining(leg.Shin, felt));
        }
        return Math.Clamp(1f - (kept / (4 + _rearLegs.Length)), 0f, 1f);
    }

    /// <summary>部位の残った力（0..1）: 体が支えていない部位は 0、ほかは残った筋の断面（感じる量なら神経の働きも掛ける）。</summary>
    private float Remaining(int part, bool felt)
        => _detached.Contains(part) || Voxels is not { } v ? 0f : v.Muscle(part) * (felt ? Innervation(part) : 1f);

    /// <summary>
    /// 体を起こしていられるか: 生きていて、弱い方の脚（切り株なら残った肉）の力が、<see cref="FighterTuning.StandStrength"/> × 脚が受け持つ高さの割合
    /// （<see cref="LegBearing"/>）以上。脚が折れた・切れただけでは倒れたままにならない: 残った脚の長さの高さ（<see cref="StandTargetHeight"/>。
    /// 膝立ち・座り）で戦い続ける。骨盤で座る体は脚で持ち上げる高さが無いので、脚の力は要らない。
    /// </summary>
    public bool CanStand => !IsDead && (_rearLegs.Length == 0 ? MathF.Min(LegCondition(true), LegCondition(false))
        : MultiLegStrength() / _tuning.Build.LegTorqueRatio) >= _tuning.StandStrength * LegBearing;

    /// <summary>
    /// 脚が骨盤を持ち上げている高さの、無傷の体に対する割合（0..1）: 骨盤が床に座る高さから、今立てる高さまで。無傷なら 1、骨盤で座るなら 0。
    /// </summary>
    private float LegBearing
    {
        get
        {
            var seat = HalfExtents.Pelvis.Y;
            var full = _standHeight * _tuning.StandHeightRatio;
            return Math.Clamp((StandTargetHeight - seat) / MathF.Max(1e-3f, full - seat), 0f, 1f);
        }
    }

    /// <summary>実際に体が従っている指令（反応遅れを経たもの）。</summary>
    public FighterCommand LastCommand { get; private set; }
    public bool IsGrabbed => _grabbedByCount > 0;
    public float ArmReach => _arms[0].UpperLength + _arms[0].LowerLength;

    /// <summary>この体の寸法（見えている箱の寸法の基準体格に対する比）。</summary>
    public BodyBuild Build => _tuning.Build;

    /// <summary>グローブ（拳）の半径（見た目と拳の判定に使う）。</summary>
    public float GloveRadius => _tuning.GloveRadius;

    /// <summary>
    /// 審判が数えている時間 [s]（10 カウント用）: ダウンを取られて（<see cref="IsKnockedDown"/>）からの時間。起き上がり中も数え続け、
    /// 立ち直ったら 0。中腰で意識が薄いまま待っている間（<see cref="FighterTuning.DownFaintTime"/>）は数えない。
    /// </summary>
    public float DownTime { get; private set; }

    /// <summary>
    /// 審判がダウンを取ったか（2026-11-13、ユーザーの指定）: 腰・上体・手がマットに着いた・倒れた（投げられたのも）・脚で立てなくなったら
    /// すぐ。中腰でまだ立っているなら、意識が <see cref="FighterTuning.KnockoutConsciousness"/> を下回ったまま
    /// <see cref="FighterTuning.DownFaintTime"/> 待ってから（その間は相手が攻め続けてよい）。立ち直れば外れる。
    /// </summary>
    public bool IsKnockedDown => State != FighterState.Standing && _counted;

    /// <summary>意識が <see cref="FighterTuning.KnockoutConsciousness"/> を下回ったまま続いている時間 [s]。</summary>
    public float FaintTime { get; private set; }

    private bool _counted;

    /// <summary>立っていない（倒れた・起き上がり中）時間 [s]。</summary>
    private float _onFloorTime;

    /// <summary>
    /// 審判がダウンを取る（2026-11-17、ユーザーの指定「倒れてすぐに起き上がれない時に取る。スリップ・投げられてすぐ立ったのは取らない」）:
    /// 倒れてから <see cref="FighterTuning.DownGrace"/> 秒たっても立ち直っていない・意識がノックアウトの線（<see cref="FighterTuning.KnockoutConsciousness"/>）より
    /// 下・立てない体（脚を失った・死んだ）なら、その時点でダウンを取り、倒れた瞬間から数える（10 カウントの長さは変わらない）。それより前に立ち直ればダウンにしない。
    /// </summary>
    private void UpdateDownCall(float dt)
    {
        if (State == FighterState.Standing)
        {
            _onFloorTime = 0f;
            DownTime = 0f;
            return;
        }

        _onFloorTime += dt;
        if (!_counted && (_onFloorTime >= _tuning.DownGrace || Consciousness < _tuning.KnockoutConsciousness || _stayDown || !CanStand))
        {
            _counted = true;
            DownTime = _onFloorTime;
            return;
        }

        DownTime = _counted ? DownTime + dt : 0f;
    }

    /// <summary>相手から見た、この体の狙いどころ（<see cref="TargetMap"/>。戦略の AI の知覚）。</summary>
    public TargetMap AsTarget => _asTarget ??= new TargetMap(this);

    /// <summary>この体のいる物理のワールド（狙いどころの位置を読むため）。</summary>
    internal PhysicsWorld World => _world;

    private TargetMap? _asTarget;

    /// <summary>審判の数えを 0 からにする（テレビ中継の試合で、倒れたままラウンドの休みに入ったとき、次のラウンドで数え直す）。</summary>
    internal void ResetCount()
    {
        DownTime = 0f;
        StillTime = 0f; // 休みの間に動かなかった分で、次のラウンドの始めにその場の K.O. にしない
    }

    /// <summary>
    /// 倒れていて、意識が無く（<see cref="Awareness"/> が 0: 死んだ・完全に気を失った）、体が動いていない（全部位の速さが
    /// <see cref="FighterTuning.StillSpeed"/> 未満の）まま続いた時間 [s]。立っている・意識がある・動いたら 0。
    /// 意識があれば起き上がろうとする試み（<see cref="Stir"/>）で体が動く。審判はこれを見てカウントを止める（<c>BoxingGame.StillKoSeconds</c>）。
    /// </summary>
    public float StillTime { get; private set; }

    /// <summary>
    /// 倒れている間の、起き上がろうとする試みの今の強さ（0..1）: 力を込めては抜く山の形 × 意識の深さ（<see cref="Awareness"/>）。
    /// 試みの間だけ体の張り・腰を上げようとする高さが上がる（<see cref="FighterTuning.StirTone"/> / <see cref="FighterTuning.StirReach"/>）。
    /// 姿勢を書かない: 目標（張りと高さ）が時間で変わり、体はそれをバネで追う。
    /// </summary>
    public float Stir { get; private set; }

    /// <summary>
    /// 意識の深さ（0..1）: 0 で完全に意識が無い、<see cref="FighterTuning.KnockoutConsciousness"/> 以上で 1。平方根で、わずかな意識でも
    /// はっきり体が動くようにする（意識 0.01 でも 0.18）。死んでいれば 0。
    /// </summary>
    public float Awareness => MathF.Sqrt(Math.Clamp(Consciousness / MathF.Max(1e-3f, _tuning.KnockoutConsciousness), 0f, 1f));

    private float _stirClock;
    private float _stirPeriod;
    private int _stirIndex;

    /// <summary>現在の手の駆動強度（0..1）。被弾・転倒で下がる。</summary>
    public float ControlScale { get; private set; } = 1f;

    /// <summary>体フレーム（胸の肩中心・向きヨー）。手の目標はこの座標系で渡される。</summary>
    public BodyFrame Frame => new(ShoulderCenter, _facingYaw);

    public Vector3 ShoulderCenter
    {
        get
        {
            var chest = _world.GetState(Parts.Chest);
            return chest.Position + Vector3.Transform(_arms[0].ShoulderCenterOnChest, chest.Orientation);
        }
    }

    public Vector3 HeadPosition => _world.GetState(Parts.Head).Position;

    /// <summary>頭の向き（頭のローカル +Z が顔の向き）。頭に付けて描く小物（ヘッドホン）と、口の位置（煙・飛沫）を決めるため。</summary>
    public Quaternion HeadOrientation => _world.GetState(Parts.Head).Orientation;
    public Vector3 ChestPosition => _world.GetState(Parts.Chest).Position;

    /// <summary>胸の速度（体全体の動きの目安。拳の動きから歩く動きを差し引くのに使う）。</summary>
    public Vector3 ChestVelocity => _world.GetState(Parts.Chest).LinearVelocity;
    /// <summary>胸の角速度（ワールド、rad/s。調べもの用）。</summary>
    public Vector3 ChestAngularVelocity => _world.GetState(Parts.Chest).AngularVelocity;
    public Vector3 PelvisPosition => _world.GetState(Parts.Pelvis).Position;
    public Quaternion TorsoOrientation => _world.GetState(Parts.Chest).Orientation;

    public Vector3 CenterOfMass
    {
        get
        {
            // 削られて軽くなった分と、切り落とされた部位を除いた、今の体の重心。
            var sum = Vector3.Zero;
            var mass = 0f;
            foreach (var id in _all)
            {
                if (_detached.Contains(id))
                {
                    continue;
                }

                var m = _world.GetMass(id);
                sum += _world.GetState(id).Position * m;
                mass += m;
            }

            return sum / MathF.Max(1e-6f, mass);
        }
    }

    public float Uprightness => MathF.Min(UpOf(Parts.Chest).Y, UpOf(Parts.Pelvis).Y);

    /// <summary>その剛体が今この体の一部か（切り落とされて外れた部位は含まない）。</summary>
    public bool Owns(int bodyId) => Array.IndexOf(_all, bodyId) >= 0 && !_detached.Contains(bodyId);

    public int ForearmId(Hand hand) => _arms[(int)hand].Forearm;

    /// <summary>その手の側の上腕の剛体（Aigis の Left/Right は本人の左右と逆なので、手から引く）。</summary>
    public int UpperArmId(Hand hand) => _arms[(int)hand].UpperArm;

    /// <summary>拳の点（ワールド）: はめたグローブは中の拳の真ん中（<see cref="SetFistOffset"/>）、ほかは手首（腕の先が手を握る点）。</summary>
    public Vector3 GloveCenter(Hand hand)
    {
        var arm = _arms[(int)hand];
        if (_fistOffsets[(int)hand] is { } offset && arm is { Glove: true, Held: { } worn })
        {
            var s = _world.GetState(worn.Body);
            return s.Position + Vector3.Transform(worn.GripLocal + offset, s.Orientation);
        }

        return arm.GlovePosition(_world);
    }

    /// <summary>グローブが付いている剛体（前腕。前腕が切れたらその破片）。</summary>
    public int GloveBody(Hand hand) => _arms[(int)hand].GloveBody;

    /// <summary>肩の付け根（ワールド）。</summary>
    public Vector3 ShoulderPosition(Hand hand) => _arms[(int)hand].ShoulderPosition(_world, Parts.Chest);

    /// <summary>拳の点速度（v + ω×r）。フックのような回転するパンチも正しく測る。</summary>
    public Vector3 GloveVelocity(Hand hand)
    {
        var arm = _arms[(int)hand];
        var f = _world.GetState(_fistOffsets[(int)hand] is not null && arm is { Glove: true, Held: { } worn } ? worn.Body : arm.GloveBody);
        return f.LinearVelocity + Vector3.Cross(f.AngularVelocity, GloveCenter(hand) - f.Position);
    }

    // 計測専用。分割胴の回旋目標を変えず、右手に届く目標だけを比較する。
    internal Func<Vector3, Vector3>? ProbeRightHandTarget { get; set; }

    /// <summary>最後に拳を目標へ引いた歩の中身（縮める前と後の目標・拳・欲しかった力・力の上限・実際の力。調べもの用: punchlab）。</summary>
    internal HandDriveTrace HandTrace(Hand hand) => _arms[(int)hand].Trace;

    /// <summary>拳を引く筋肉の 6 つのまとまりの活性化（調べもの・テスト用。<see cref="ArmMuscle"/>）。</summary>
    internal ReadOnlySpan<float> HandActivation(Hand hand) => _arms[(int)hand].Activation;

    /// <summary>上腕と前腕の質量（体を使わずに拳に乗る質量）。</summary>
    public float ArmMass(Hand hand) => _world.GetMass(_arms[(int)hand].UpperArm) + _world.GetMass(_arms[(int)hand].Forearm);

    /// <summary>肩から肘・肘から拳の長さ [m]（調べもの用: 駆動の縮約モデル）。</summary>
    internal (float Upper, float Lower) ArmLengths(Hand hand) => (_arms[(int)hand].UpperLength, _arms[(int)hand].LowerLength);

    /// <summary>
    /// いまの姿勢で、拳が方向 <paramref name="direction"/> に当たったときに乗る質量（<see cref="PunchMechanics"/>）。
    /// 腕の質量 + 腕の連結度 × 体の有効質量。
    /// </summary>
    public float ImpactMass(Hand hand, Vector3 direction) => ImpactMass(hand, direction, out _);

    /// <summary>蹴りの足首。左右は本人の左右（Hand と同じ）。</summary>
    public Vector3 AnklePosition(Hand leg)
    {
        var p = _legParts[(int)leg];
        var s = _world.GetState(p.Heel);
        return s.Position + Vector3.Transform(p.AnkleOnHeel, s.Orientation);
    }

    /// <summary>本人の左右の脚の質量 [kg]（腿・すね・かかと側の足・つま先。四足なら同じ側の後ろ脚も足す。脚の筋肉の部位の大きさ）。</summary>
    private float LegSideMass(Hand side) => SideLegs(side).Sum(p => _world.GetMass(p.Thigh) + _world.GetMass(p.Shin) + _world.GetMass(p.Heel) + _world.GetMass(p.Toe));

    /// <summary>本人の左右の脚の残った筋肉（0..1）: 同じ側の脚（人は 1 本、四足は前後の 2 本。質量は同じ）の状態の平均。</summary>
    private float SideLegMuscle(Hand side) => SideLegs(side).Average(leg => leg == _legParts[(int)side] ? LegCondition(leg.AigisLeft) : RearLegStrength(leg) / _tuning.Build.LegTorqueRatio);

    /// <summary>本人の <paramref name="side"/> 側の脚（前の脚と、四足なら同じ側の後ろ脚）。</summary>
    private IEnumerable<Leg> SideLegs(Hand side)
    {
        var front = _legParts[(int)side];
        return _rearLegs.Where(l => l.AigisLeft == front.AigisLeft).Prepend(front);
    }

    /// <summary>かかとの点（足裏の後ろの縁。<see cref="FootPoint.Heel"/>）。左右は本人の左右。</summary>
    public Vector3 HeelPosition(Hand leg)
    {
        var p = _legParts[(int)leg];
        var s = _world.GetState(p.Heel);
        return s.Position + Vector3.Transform(p.HeelOnHeel, s.Orientation);
    }

    /// <summary>かかとの点の速度。</summary>
    public Vector3 HeelVelocity(Hand leg)
    {
        var p = _legParts[(int)leg];
        var s = _world.GetState(p.Heel);
        return s.LinearVelocity + Vector3.Cross(s.AngularVelocity, Vector3.Transform(p.HeelOnHeel, s.Orientation));
    }

    public float LegLength => LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength);

    public float KickingMass(Hand side)
    {
        var p = _legParts[(int)side];
        return _world.GetMass(p.Heel) + _world.GetMass(p.Toe) + _world.GetMass(p.Shin)
            + _world.GetMass(side == Hand.Left ? Parts.RightThigh : Parts.LeftThigh);
    }

    /// <remarks>bodyFactor: 体の質量のうち当たりへ運べる割合（押し出し <see cref="PunchMechanics.LimbDrive"/> × 体自身の動き <see cref="PunchMechanics.BodyCarry"/>）。</remarks>
    public float KickImpactMass(Hand side, Vector3 point, Vector3 direction, out float bodyShare, float bodyFactor = 1f)
    {
        var leg = _legParts[(int)side];
        var hip = HipPosition(side);
        var effective = PunchMechanics.BodyEffectiveMass(_inertia, TorsoOrientation, point - CenterOfMass, direction);
        var coupling = PunchMechanics.Coupling(point - hip, direction, LegCondition(leg.AigisLeft)) * Math.Clamp(bodyFactor, 0f, 1f);
        var mass = KickingMass(side);
        var total = PunchMechanics.ImpactMass(mass, effective, coupling);
        bodyShare = (total - mass) / total;
        return total;
    }

    public bool IsKicking(Hand side) => _legParts[(int)side].Command is not null;

    /// <summary>その手の側の肘を打ちに出しているか（<see cref="HandCommand.ElbowTarget"/> を渡している間。折れた・切れた腕は出せない）。</summary>
    public bool IsElbowing(Hand side) => _arms[(int)side] is { Severed: false, ElbowAim: not null };

    /// <summary>肘（上腕と前腕の継ぎ目）の位置（ワールド）。前腕の肘側の端（グローブと反対の端）。</summary>
    public Vector3 ElbowPosition(Hand side)
    {
        var arm = _arms[(int)side];
        var forearm = _world.GetState(arm.Forearm);
        return forearm.Position - Vector3.Transform(Vector3.UnitX * (arm.Side * HalfExtentsOf(arm.Forearm).X), forearm.Orientation);
    }

    /// <summary>肘打ちで相手に当たる骨: 肘を出している腕の上腕と前腕（肘の関節の両側。当たるのは先に出ている肘のセル）。</summary>
    public bool IsElbowingBody(Hand side, int body)
    {
        var arm = _arms[(int)side];
        return IsElbowing(side) && !_detached.Contains(body) && (body == arm.UpperArm || body == arm.Forearm);
    }

    /// <summary>
    /// 肘の先 <paramref name="point"/> が方向 <paramref name="direction"/> に当たったときに乗る質量 [kg]。拳と同じ式（<see cref="PunchMechanics"/>）:
    /// 腕の質量 + 連結度（肩→当たる点の線と向きの揃い具合）× 体の有効質量。肘は肩に近いので、拳より体の質量が乗りやすい（見えている寸法から出る）。
    /// </summary>
    /// <remarks>bodyFactor: 体の質量のうち当たりへ運べる割合（押し出し <see cref="PunchMechanics.LimbDrive"/> × 体自身の動き <see cref="PunchMechanics.BodyCarry"/>）。</remarks>
    public float ElbowImpactMass(Hand side, Vector3 point, Vector3 direction, out float bodyShare, float bodyFactor = 1f)
    {
        var arm = _arms[(int)side];
        var effective = PunchMechanics.BodyEffectiveMass(_inertia, TorsoOrientation, point - CenterOfMass, direction);
        var coupling = PunchMechanics.Coupling(point - arm.ShoulderPosition(_world, Parts.Chest), direction, jointIntegrity: 1f) * Math.Clamp(bodyFactor, 0f, 1f);
        var mass = ArmMass(side);
        var total = PunchMechanics.ImpactMass(mass, effective, coupling);
        bodyShare = (total - mass) / total;
        return total;
    }

    /// <summary>足首の目標までの距離 ÷ 脚が届く長さ（1 を超えれば届かない。蹴りの検証・調整用）。</summary>
    public float LegReachRatio(Hand side) => _legParts[(int)side].ReachRatio;

    public bool IsKickingBody(Hand side, int body)
    {
        var leg = _legParts[(int)side];
        return IsKicking(side) && !_detached.Contains(body) && (body == leg.Heel || body == leg.Toe || body == leg.Shin
            || body == (side == Hand.Left ? Parts.RightThigh : Parts.LeftThigh));
    }

    /// <summary>蹴る脚のどの部位（腿・すね・足・つま先）のボクセルか（当たった足の部位の確認・音用）。</summary>
    public KickPart KickPartOf(Hand side, int body)
    {
        var leg = _legParts[(int)side];
        return body == leg.Heel ? KickPart.Foot : body == leg.Toe ? KickPart.Toe : body == leg.Shin ? KickPart.Shin
            : body == (side == Hand.Left ? Parts.RightThigh : Parts.LeftThigh) ? KickPart.Thigh : KickPart.None;
    }

    /// <remarks>bodyFactor: 体の質量のうち当たりへ運べる割合（押し出し <see cref="PunchMechanics.LimbDrive"/> × 体自身の動き <see cref="PunchMechanics.BodyCarry"/>。1 なら姿勢と向きだけで決まる）。</remarks>
    public float ImpactMass(Hand hand, Vector3 direction, out float bodyShare, float bodyFactor = 1f)
    {
        var arm = _arms[(int)hand];
        var glove = arm.GlovePosition(_world);
        var bodyEffective = PunchMechanics.BodyEffectiveMass(_inertia, TorsoOrientation, glove - CenterOfMass, direction);
        var coupling = PunchMechanics.Coupling(glove - arm.ShoulderPosition(_world, Parts.Chest), direction, jointIntegrity: 1f) * Math.Clamp(bodyFactor, 0f, 1f);
        var total = PunchMechanics.ImpactMass(ArmMass(hand), bodyEffective, coupling);
        bodyShare = (total - ArmMass(hand)) / total;
        return total;
    }

    /// <summary>
    /// 部位 <paramref name="part"/> のどこに <paramref name="point"/> が当たったか（部位ローカルを半径で割った値）と、
    /// 腕の部位ならその腕の手（肩寄り・肘寄りの判定と、どちらの肩・肘が痛むかに使う）。
    /// </summary>
    public (BodyPartKind Kind, Vector3 Normalized, Hand ArmHand) Locate(int part, Vector3 point)
    {
        var s = _world.GetState(part);
        var half = HalfExtentsOf(part);
        var local = Vector3.Clamp(Vector3.Transform(point - s.Position, Quaternion.Conjugate(s.Orientation)), -half, half) / half;
        var p = Parts;
        // Aigis の "Right" 部位は +X 側＝本人の左（FighterCommand / Arm.Create と同じ対応）。
        var armHand = part == p.RightUpperArm || part == p.RightForearm ? Hand.Left : Hand.Right;
        return (KindOf(part), local, armHand);
    }

    /// <summary>自分の剛体 <paramref name="part"/> がどの種類の部位か。</summary>
    public BodyPartKind KindOf(int part)
    {
        var p = Parts;
        return part == p.Head ? BodyPartKind.Head
            : part == p.Abdomen ? BodyPartKind.Abdomen
            : part == p.Chest ? BodyPartKind.Chest
            : part == p.Pelvis ? BodyPartKind.Pelvis
            : part == p.LeftUpperArm || part == p.RightUpperArm ? BodyPartKind.UpperArm
            : part == p.LeftForearm || part == p.RightForearm ? BodyPartKind.Forearm
            : part == p.LeftThigh || part == p.RightThigh ? BodyPartKind.Thigh
            : part == p.LeftShin || part == p.RightShin ? BodyPartKind.Shin
            : part == _legParts[0].Coxa || part == _legParts[1].Coxa ? BodyPartKind.Coxa
            : RearKindOf(part) is { } rearKind ? rearKind
            : IsToe(part) ? BodyPartKind.Toe
            : BodyPartKind.Foot;
    }

    private bool IsToe(int part) => part == _legParts[0].Toe || part == _legParts[1].Toe || RearKindOf(part) == BodyPartKind.Toe;

    /// <summary><paramref name="point"/> から自分の部位 <paramref name="part"/>（箱）までの距離。</summary>
    public float DistanceToPart(int part, Vector3 point) => Vector3.Distance(ClosestPointOnBox(this, part, point), point);

    /// <summary>部位の箱の表面（または内側）で <paramref name="point"/> にいちばん近い点。拳が部位に触れた点。</summary>
    public Vector3 ClosestPointOnPart(int part, Vector3 point) => ClosestPointOnBox(this, part, point);

    /// <summary>体に付いている部位（千切れて落ちた先を除く）の質量の合計 [kg]。押す・反作用の運動量はこの質量で数える。</summary>
    public float AttachedMass => _all.Where(id => !_detached.Contains(id)).Sum(_world.GetMass);

    public Vector3 HandTargetWorld(Hand hand) => _arms[(int)hand].LastTarget;

    private readonly Func<Vector3, Vector3?>?[] _strikeReach = new Func<Vector3, Vector3?>?[2];
    private readonly Vector3?[] _bladeChords = new Vector3?[2];

    internal void SetBladeChord(Hand hand, Vector3? chord) => _bladeChords[(int)hand] = chord;

    /// <summary>
    /// 手の打つ面の点（<see cref="Weapons.Weapon.StrikeOffset"/>）の取り方を渡す: 向き（手の剛体のローカル）→ 握りの点から打つ面の点へのずれ（手の剛体のローカル）。
    /// 渡すと、入力の拳の目標（<see cref="HandCommand.TargetLocal"/>）は握りの点ではなく「打つ面の点」を運ぶ目標として扱われる。
    /// </summary>
    internal void SetStrikeReach(Hand hand, Func<Vector3, Vector3?>? reach) => _strikeReach[(int)hand] = reach;

    private readonly Vector3?[] _fistOffsets = new Vector3?[2];

    /// <summary>
    /// はめた物の中の拳の真ん中の、握りの点（手首）からのずれ（はめた物のローカル）を渡す（グローブの芯: <see cref="Weapons.Weapon.FistOffset"/>）。
    /// 渡すと <see cref="GloveCenter"/> は手首でなく拳の真ん中を返す: 入力の手の目標（拳の所、<see cref="SetStrikeReach"/>）と、体と相手が読む拳の点が同じ点になる。
    /// </summary>
    internal void SetFistOffset(Hand hand, Vector3? offset) => _fistOffsets[(int)hand] = offset;

    /// <summary>拳の目標の先走り [m]（体の動きから移った運動量。調べもの用）。</summary>
    internal Vector3 HandLead(Hand hand) => _arms[(int)hand].Lead;

    internal Vector3 PelvisVelocity => _world.GetState(Parts.Pelvis).LinearVelocity;

    public bool IsHolding(Hand hand) => _arms[(int)hand].GrabConstraint is not null;

    /// <summary>その手が武器を握っている（グローブは外している）。</summary>
    public bool Wields(Hand hand) => (_arms[(int)hand].Held is not null && !_arms[(int)hand].Glove) || _arms[(int)hand].Support is not null;

    /// <summary>その手がボクセルのグローブ（<see cref="Weapons.WeaponKind.Glove"/>）をはめている。</summary>
    public bool WearsGlove(Hand hand) => _arms[(int)hand].Held is not null && _arms[(int)hand].Glove;

    /// <summary>
    /// その手の拳はボクセルの物（はめたグローブ・はめた物）に覆われているか、手そのものが無い: 拳の代わりの球（はめる物が無かった頃の
    /// グローブ・素手の拳）を描かない。腕が折れた・切れた後は、はめた物は持ち主の手から外れて（<see cref="WearsGlove"/> は false）
    /// 力の抜けた手に付いたままぶら下がる。
    /// </summary>
    public bool FistCovered(Hand hand) => WearsGlove(hand) || _arms[(int)hand].WornLoose || _arms[(int)hand].HandGone || HandGripOn(hand) is not null;

    /// <summary>
    /// その手が今、手に持つ物（はめる物でない）を手の中に包んでいるなら、その物の剛体と、拳のある所（物のローカル X）。握っている（玉継手がある）・
    /// 添えて握った・力の抜けた手がまだ握っている・握りを柄に沿って滑らせている（拳の中心を柄の軸へ映した所、滑らせられる範囲の中）とき。
    /// 握りに行っている途中（添える手がまだ届いていない）・手が無いときは null。握る拳の格子（<see cref="Weapons.GripHand"/>）はこれに従う。
    /// </summary>
    public (int Body, float X)? HandGripOn(Hand hand)
    {
        var arm = _arms[(int)hand];
        if (arm.HandGone)
        {
            return null;
        }

        if (arm.Held is { } held && !arm.Glove)
        {
            return held.Socket is not null ? (held.Body, held.GripLocal.X) : Sliding(arm, held.Body);
        }

        if (arm.Support is { } support)
        {
            return support.Socket is not null ? (support.Body, support.GripLocal.X) : support.Reaching ? null : Sliding(arm, support.Body);
        }

        foreach (var grip in _deadGrips)
        {
            if (!grip.Worn && grip.Side == hand && _world.HasConstraint(grip.Socket))
            {
                return (grip.Held, grip.HeldLocal.X);
            }
        }

        return null;
    }

    /// <summary>握りを滑らせている手の拳の中心を、物の軸（ローカル X）へ映した所（滑らせられる範囲の中）。範囲が無ければ null。</summary>
    private (int Body, float X)? Sliding(Arm arm, int body)
    {
        if (arm.SlideSpan is not { } span)
        {
            return null;
        }

        var s = _world.GetState(body);
        var local = Vector3.Transform(arm.GlovePosition(_world) - s.Position, Quaternion.Conjugate(s.Orientation));
        return (body, Math.Clamp(local.X, span.Min, span.Max));
    }

    /// <summary>
    /// 両手で握っているなら、<paramref name="main"/>（武器を握った利き手）に添えて同じ武器を握っているもう一方の手（握れていなければ null）。
    /// </summary>
    public Hand? SupportOf(Hand main)
    {
        var other = _arms[1 - (int)main];
        return other.Support is { Socket: not null } support && support.Main == main ? other.Hand : null;
    }

    /// <summary>添え手が握っているか、握りに向かっている点。オフセットは利き手の握り基準。</summary>
    internal (Hand Hand, Vector3 Offset)? BladeSupportGripOf(Hand main)
    {
        var other = _arms[1 - (int)main];
        return other.Support is { } support && support.Main == main && (support.Reaching || support.Socket is not null)
            ? (other.Hand, support.GripLocal - support.MainGrip)
            : null;
    }

    /// <summary>その手が武器を握っている所（武器のローカル X）。滑っている・握っていなければ null（棒のように握りを滑らせられる武器の調べもの用）。</summary>
    internal float? GripX(Hand hand) => _arms[(int)hand].GripX;

    /// <summary>その手に手首の筋肉（角度のサーボ）が付いている（両手で握った棒では外れている。調べもの用）。</summary>
    internal bool HasWristServo(Hand hand) => _arms[(int)hand].HasWrist;

    /// <summary>その手が握っている武器の剛体（握っていなければ null）。</summary>
    public int? WieldedBody(Hand hand) => _arms[(int)hand].Held?.Body;

    /// <summary>その手が武器を握っている所（武器のローカル。握っていなければ null）。</summary>
    public Vector3? WieldedGrip(Hand hand) => _arms[(int)hand].Held?.GripLocal;

    /// <summary>
    /// 手 <paramref name="hand"/> に武器（剛体 <paramref name="body"/>、握る所はその剛体のローカル <paramref name="gripLocal"/>）を握らせる。
    /// 武器は拳の所へ、ローカル X が前腕の先の向きになるよう置き直す。拳と武器は玉継手でつながり、手首の筋肉（角度のサーボ）が
    /// 武器の向きを <see cref="HandCommand.Orientation"/> へ回す。腕は拳の目標へ、前腕と武器を合わせた重さを引く。
    /// 武器と自分の体は物理の箱ではぶつからない（ボクセルの当たりも、握った本人の体は除く: 呼び出し側）。
    /// </summary>
    /// <param name="hand">握る手。</param>
    /// <param name="body">武器の剛体。</param>
    /// <param name="gripLocal">握る所（武器のローカル）。</param>
    /// <param name="glove">はめるグローブ（武器と同じに拳へ付けるが、握るのではない: 素手にはならない）。</param>
    /// <param name="slideSpan">手の中で滑らせて握り直せる範囲（武器のローカル X。<see cref="Weapons.Weapon.SlideSpanOf"/>。null なら握りは固定）。</param>
    /// <param name="clench">片手で持つ武器の柄を握り込む（<see cref="Arm.OneHandHandle"/>）か、はめる物でも手首を固めて支える長い刃か（<see cref="Weapons.Weapon.ClenchesWrist"/>）。</param>
    internal void Wield(Hand hand, int body, Vector3 gripLocal, bool glove = false, (float Min, float Max)? slideSpan = null, bool clench = false)
    {
        var arm = _arms[(int)hand];
        if (arm.Severed || arm.Held is not null)
        {
            throw new InvalidOperationException($"{hand} の手はもう武器を握っているか、切り落とされています。");
        }

        foreach (var id in _all)
        {
            _world.SetPairCollisionEnabled(body, id, false);
        }

        arm.Glove = glove; // 手首の固さは、はめる物か握る物かで決まる（Arm.WristHz）ので、つなぐ前に
        arm.WornLever = glove && clench;
        arm.OneHandHandle = !glove && clench;
        arm.Wield(_world, _tuning, body, gripLocal);
        arm.Bare |= !glove;
        arm.WristShare = 1f;
        arm.SlideSpan = glove ? null : slideSpan;
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が、床に落ちた（誰も握っていない）武器を拾う: 武器を動かさず、いまの拳と握る所のずれのまま玉継手でつなぐ
    /// （ずれは関節が縮める。<see cref="Wield"/> のように武器を拳へ置き直さない）。手首の筋肉（角度のサーボ）は、拾った瞬間の
    /// （前腕に対する）向きを目標にする。両手持ちの武器を片手で拾ったときの手首のバネは <see cref="FighterTuning.OneHandWristShare"/>。
    /// </summary>
    internal void Grasp(Hand hand, int body, Vector3 gripLocal, bool twoHandedKind, (float Min, float Max)? slideSpan)
    {
        var arm = _arms[(int)hand];
        if (arm.Severed || arm.Held is not null || arm.Support is not null)
        {
            throw new InvalidOperationException($"{hand} の手はもう何かを握っているか、切り落とされています。");
        }

        foreach (var id in _all)
        {
            _world.SetPairCollisionEnabled(body, id, false);
        }

        arm.Glove = false;
        arm.WornLever = false;
        arm.OneHandHandle = !twoHandedKind && slideSpan is null;
        arm.Grasp(_world, _tuning, body, gripLocal);
        arm.Bare = true;
        arm.WristShare = twoHandedKind && slideSpan is null ? _tuning.OneHandWristShare : 1f;
        arm.SlideSpan = slideSpan;
        arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
    }

    /// <summary>
    /// 握った手 <paramref name="hand"/> が武器を放す。もう一方の手が同じ武器をまだ握っている（添えている）なら、その手がそのまま片手で持つ
    /// （握っている所は変えない。手首のバネは片手の割合）。そうでなければ <see cref="Unwield"/> と同じ。
    /// </summary>
    internal void UnwieldKeepingSupport(Hand hand)
    {
        var arm = _arms[(int)hand];
        var other = _arms[1 - (int)hand];
        if (arm.Held is { } held && other.Support is { Socket: not null } support && support.Main == hand && support.Body == held.Body && !other.Severed)
        {
            arm.Unwield(_world);
            other.PromoteSupport(_world);
            other.WristShare = other.SlideSpan is null ? _tuning.OneHandWristShare : 1f;
            other.SetWristStrength(_world, _tuning, other.LastWristScale);
            return;
        }

        Unwield(hand);
    }

    /// <summary>
    /// 手 <paramref name="hand"/> を、利き手 <paramref name="main"/> が握った武器に添える（両手持ち）。添える手は武器のローカル
    /// <paramref name="gripLocal"/> を握りに行き、拳がそこへ <see cref="FighterTuning.SupportGripReach"/> まで近づいたら玉継手でつながる。
    /// 握ったら、添える手の手首の筋肉（角度のサーボ）も武器を利き手の指令の向きへ回す: 武器は 2 つの手首のトルクと、2 つの拳が
    /// 握りの別々の所を押し引きする力（偶力）で回る。添える手の拳の目標は、利き手の指令（拳の位置と武器の向き）から、握りの上の位置
    /// として決まる（その手の指令は使わない）。
    /// </summary>
    internal void Support(Hand hand, Hand main, Vector3 gripLocal)
    {
        var arm = _arms[(int)hand];
        var mainArm = _arms[(int)main];
        if (hand == main || mainArm.Held is not { } held || arm.Severed || arm.Held is not null || arm.Support is not null)
        {
            throw new InvalidOperationException($"{hand} の手は {main} の手の武器に添えられません。");
        }

        arm.Support = new SupportGrip(held.Body, gripLocal, main, held.GripLocal, Socket: null, Reaching: true);
        arm.SlideSpan = mainArm.SlideSpan;
        arm.Bare = true;
    }

    /// <summary>握っている武器を放す（関節と手首の筋肉を外す。武器はそのまま落ちる）。添えていた手も放す。</summary>
    internal void Unwield(Hand hand)
    {
        _arms[(int)hand].Unwield(_world);
        var other = _arms[1 - (int)hand];
        if (other.Support is { } support && support.Main == hand)
        {
            other.ReleaseSupport(_world);
        }
    }

    /// <summary>
    /// 添えていた手 <paramref name="arm"/> が武器を放す（その腕が落ちたなど）。利き手はまだ握っていれば、片手で持つことになる: 武器を支える
    /// 手首の角度のバネは、両手で握っていたときの <see cref="FighterTuning.OneHandWristShare"/>（1/3）になる（2 本の手首と、2 つの拳が
    /// 握りの別々の所を押し引きする偶力が、手首 1 本になる）。
    /// </summary>
    private void ReleaseSupport(Arm arm)
    {
        if (arm.Support is not { } support)
        {
            return;
        }

        arm.ReleaseSupport(_world);
        var main = _arms[(int)support.Main];
        // 握る前に放したなら、利き手はもともと片手で持っていた（両手の支えは無かった）。
        if (support.Socket is not null && main.Held is not null && !main.Severed)
        {
            main.WristShare = _tuning.OneHandWristShare;
            main.SetWristStrength(_world, _tuning, main.LastWristScale);
        }
    }

    /// <summary>添えている手 <paramref name="hand"/> を武器から放す（残った手は片手で持つ）。</summary>
    internal void LetGoSupport(Hand hand) => ReleaseSupport(_arms[(int)hand]);

    /// <summary>その手の武器が、両手で握っていたものを片手で持っている（手首のバネが弱っている）。</summary>
    public bool HoldsOneHanded(Hand hand) => _arms[(int)hand].Held is not null && _arms[(int)hand].WristShare < 1f;

    /// <summary>
    /// その手の拳がグローブを外した素手か（武器を握った・添えた手は、武器を放した後も素手のまま。描画に使う。拳の当たりの大きさは
    /// まだグローブのまま: 素手の拳の当たりは今後）。
    /// </summary>
    public bool BareFist(Hand hand) => _arms[(int)hand].Bare;

    /// <summary>
    /// ラグドールの首には相対角速度を 0 にする強い減衰モーター（減衰係数 100 N·m·s/rad）があり、頭の質量では
    /// 首が実質固まって揺れない。これを外し、頭と胴は <see cref="FighterTuning.NeckServoHz"/> のバネダンパだけでつなぐ。
    /// 外すのは減衰だけで、可動域の制限（スイング・ねじれ）と位置の拘束は残す。
    /// </summary>
    private static void RemoveNeckDamper(PhysicsWorld world, IReadOnlyList<HumanoidRagdoll.JointGroup> joints)
    {
        var neck = joints.Single(j => j.Joint == HumanoidRagdoll.RagdollJoint.Neck);
        // BallJoint の構成は [位置, スイング制限, ねじれ制限, 減衰モーター]（HumanoidRagdoll.BallJoint）。
        if (neck.AllConstraintIds.Count != 4 || !world.RemoveConstraint(neck.AllConstraintIds[3]))
        {
            throw new InvalidOperationException("HumanoidRagdoll's neck joint layout changed; cannot find its damping motor.");
        }
    }

    /// <summary>足裏を <paramref name="feetPosition"/> に置き、<paramref name="yawRadians"/> を向いて立つファイターを生成する。</summary>
    public static Fighter Spawn(PhysicsWorld world, FighterTuning tuning, string name, Vector3 feetPosition, float yawRadians)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(tuning);
        tuning = tuning with { Tissue = MiniRing.Voxels.TissuePhysiology.Of(MiniRing.Voxels.BoxerBody.PaletteFor(tuning.Build)) }; // 筋・心肺の働きは体の材質から
        var halfExtents = tuning.HalfExtents;

        // HumanoidRagdoll は +Z 向き・T ポーズで生成される。足裏高さを測ってから全体を持ち上げ、ヨー回転する。
        var (parts, built, joints) = HumanoidRagdoll.BuildDetachable(world, feetPosition + new Vector3(0f, 1f, 0f), name, tuning.Masses, halfExtents, jointMotorScale: tuning.TorqueScale,
            overlap: tuning.JointOverlap, footForwardOffset: tuning.FootForwardOffset, elbowHz: tuning.ElbowHingeHz, splitTorso: tuning.SplitTorso && tuning.Build.Plan.CanSplitTorso,
            spineHz: JointHz(tuning, HumanoidRagdoll.RagdollJoint.Spine), shoulderHz: JointHz(tuning, HumanoidRagdoll.RagdollJoint.RightShoulder), neckHz: JointHz(tuning, HumanoidRagdoll.RagdollJoint.Neck), legHz: tuning.LegJointHz, ankleLimitHz: tuning.AnkleLimitHz,
            hipHz: tuning.Build.Plan.TunedLimbJoints ? tuning.HipJointHz : 0f, kneeHz: tuning.Build.Plan.TunedLimbJoints ? tuning.KneeJointHz : 0f, ankleHz: tuning.Build.Plan.TunedLimbJoints ? tuning.AnkleJointHz : 0f);
        RemoveNeckDamper(world, joints);
        var footBottom = world.GetState(parts.LeftFoot).Position.Y + FootGeometry.ContactOnHeel(built.Foot, tuning.Build.Plan.PointedFeet).Y;
        var lift = feetPosition.Y - footBottom + 0.00563f;
        var toes = AddToes(world, tuning, name, parts, built);
        var rear = tuning.Build.Plan.HasRearLegs ? AddRearRig(world, tuning, name, parts, built, toes, ref joints) : null;
        var pivot = world.GetState(parts.Pelvis).Position;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawRadians);
        foreach (var id in (int[])[.. parts.All, toes.AigisLeft, toes.AigisRight, .. (rear?.Bodies ?? [])])
        {
            // 生成直後（未ステップ・速度 0）に限り剛体を剛体ごと回すのは安全（関節はローカル定義なので保たれる）。
            var s = world.GetState(id);
            var position = pivot + Vector3.Transform(s.Position - pivot, rotation) + new Vector3(0f, lift, 0f);
            world.SetDynamicPose(id, position, Quaternion.Concatenate(s.Orientation, rotation));
        }

        return new Fighter(world, tuning, name, parts, built, yawRadians, joints, toes, rear);
    }

    /// <summary>つま先 2 つと、その母指球の蝶番（関節の制限 + サーボ）。T ポーズのまま（回す前）に足す。</summary>
    private static ToeParts AddToes(PhysicsWorld world, FighterTuning tuning, string name, HumanoidRagdoll.Parts parts, HumanoidRagdoll.HalfExtents half)
    {
        var heel = half.Foot;
        var pointed = tuning.Build.Plan.PointedFeet;
        var toeHalf = FootGeometry.ToeHalf(heel, pointed);
        (int Toe, int Servo, int Hinge) Add(int foot, string side)
        {
            var s = world.GetState(foot);
            var center = s.Position + Vector3.Transform(FootGeometry.ToeCenterOnHeel(heel, pointed), s.Orientation);
            var mass = tuning.ToeMass;
            var toe = world.AddDynamicBox(center, s.Orientation, toeHalf, mass);
            world.SetName(toe, name + "_" + side + "_toe");
            var hinge = world.AddHinge(foot, toe, FootGeometry.BallOnHeel(heel, pointed), FootGeometry.BallOnToe(heel, pointed), Vector3.UnitX, Vector3.UnitX, frequency: tuning.ToeHingeHz);
            var deg = MathF.PI / 180f;
            world.AddTwistLimit(foot, toe, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, -60f * deg, 25f * deg, frequency: tuning.ToeStopHz);
            var servo = world.AddTwistServo(foot, toe, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, 0f,
                tuning.LegServoHz, 1f, 11.92f, 0f, tuning.ToeMaxTorque * tuning.TorqueScale);
            // 自分の体とはぶつけない（ラグドールの部位どうしと同じ。かかと側とは蝶番で接している）。
            foreach (var id in parts.All)
            {
                world.SetPairCollisionEnabled(toe, id, false);
            }

            return (toe, servo, hinge);
        }

        var left = Add(parts.LeftFoot, "l");
        var right = Add(parts.RightFoot, "r");
        world.SetPairCollisionEnabled(left.Toe, right.Toe, false);
        return new ToeParts(left.Toe, right.Toe, left.Servo, right.Servo, left.Hinge, right.Hinge);
    }

    /// <summary>1 サブステップ分の制御を力積で与える（物理ステップの直前に呼ぶ）。指令は遅れなくそのまま体へ届く。</summary>
    public void ApplyControl(in FighterCommand command, float dt)
    {
        var applyStart = StepProfile.Begin();
        BeginOutsideTorque();
        LastCommand = command;
        MeasureHeadJolt();
        // 脳しんとうは時間とともに一定の速さで抜ける: 深く飛んだ意識ほど戻るのに長くかかる（指数で抜くと、深いほど速く戻っていた）。
        Concussion = MathF.Max(0f, Concussion - (dt * _tuning.ConcussionRecoveryRate));
        _stateTime += dt;
        DeadTime = IsDead ? DeadTime + dt : 0f; // 見た目だけ（死後の皮膚の色: Lividity）
        FaintTime = Consciousness < _tuning.KnockoutConsciousness ? FaintTime + dt : 0f;
        UpdateDownCall(dt);
        // 意識が無い（死んだ・完全に気を失った）うえで体が止まっている間だけ数える（ユーザーの指示どおり両方）。意識があれば、脚を失って
        // 腕しか動かせず止まって見えても数えない（もがく力が弱いだけ）。
        StillTime = State != FighterState.Standing && Awareness <= 0f && MaxPartSpeed() < _tuning.StillSpeed ? StillTime + dt : 0f;
        UpdateStir(dt);
        var staminaStart = StepProfile.Begin();
        UpdateStamina(dt);
        StepProfile.End(StepProfile.Slot.FighterStamina, staminaStart);
        RelaxDeadGrips(dt);
        StrainLigaments(dt); // 前の物理の歩で関節の制限が受けた荷重で靭帯を伸ばす
        UpdateCord(dt);
        UpdateBeamTone();
        WatchFleshLinks();
        if (!IsDead)
        {
            // 見た目だけ（吐く息・メーターの点滅の拍子）。小数部だけが意味を持つので、float の精度が落ちる前に整数ぶん戻す。
            BreathPhase += dt * TiredLook.BreathsPerSecond(Winded);
            BreathPhase -= BreathPhase >= 1024f ? 1024f : 0f;
            ApplyChinReflex();
            HeartPhase += dt * HeartRate / 60f;
            HeartPhase -= HeartPhase >= 1024f ? 1024f : 0f;
        }

        // まばたき・まぶた（見た目だけ。種は頭の初期位置から: ファイターごとに決まった数列）。
        Eyes.Advance(dt, BitConverter.SingleToInt32Bits(HeadPosition.X) ^ (BitConverter.SingleToInt32Bits(HeadPosition.Z) * 31), Winded, Awareness, IsDead);
        var grounded = TryFindGround(out var height);
        foreach (var arm in _arms)
        {
            arm.LastForce = Vector3.Zero; // 腕を動かす歩だけ、Drive が押した力を残す
        }

        UpdateRise(grounded, height, dt);

        switch (State)
        {
            case FighterState.Standing:
                var standingStart = StepProfile.Begin();
                TickStanding(command, grounded, height, dt);
                StepProfile.End(StepProfile.Slot.FighterStanding, standingStart);
                break;
            case FighterState.Down:
            case FighterState.GettingUp:
                var downStart = StepProfile.Begin();
                TickDown(command, grounded, height, dt);
                StepProfile.End(StepProfile.Slot.FighterDown, downStart);
                break;
        }

        StepProfile.End(StepProfile.Slot.ApplyControl, applyStart);
    }

    /// <summary>
    /// 前の物理ステップで頭が胴に対してどれだけ急に回されたか: 頭の相対角速度の変化 [rad/s]（調べもの用。脳しんとうには使わない:
    /// 自分の動きや体どうしのぶつかりでも大きく揺れるので、打撃が頭に与えた回転から計算する <see cref="TwistHead"/> を使う）。
    /// </summary>
    public float HeadJolt { get; private set; }

    private Vector3 _previousHeadSpin;
    private bool _hasHeadSpin;

    private void MeasureHeadJolt()
    {
        var spin = _world.GetState(Parts.Head).AngularVelocity - _world.GetState(Parts.Chest).AngularVelocity;
        HeadJolt = _hasHeadSpin ? Vector3.Distance(spin, _previousHeadSpin) : 0f;
        _previousHeadSpin = spin;
        _hasHeadSpin = true;
    }

    /// <summary>脳しんとう（意識から引く量。打撃で頭が急にねじられると溜まり、時間とともに抜ける）。</summary>
    public float Concussion { get; internal set; }

    /// <summary>まばたき・まぶたの状態（見た目だけ。描くときに <see cref="MiniRing.Voxels.EyePose"/> として使う）。</summary>
    public MiniRing.Voxels.EyeBlink Eyes { get; } = new();

    /// <summary>最後に頭が打撃でねじられた速さ [rad/s]（調べもの用）。</summary>
    public float LastHeadTwist { get; private set; }

    /// <summary>
    /// 頭が撃力 <paramref name="blow"/> を受けた: 頭が得た回転の速さ ω（首の関節と首の筋で胴とつながった体として解く: <see cref="HeadSpinOf"/>）の、
    /// 意識を全部飛ばす回転の速さ <see cref="FighterTuning.ConcussionSpin"/> に対する比の 2 乗だけ意識が飛ぶ。拳・蹴り・肘・武器・床に頭を打った衝撃で同じ式・同じ値（1 つの頭のモデル）。
    /// 首の付け根から外れた所（あご・こめかみ）を体重を乗せて振り抜くほど強く回る。続けて受ければ足し合わさり、時間とともに抜ける（<see cref="FighterTuning.ConcussionRecoveryRate"/>）。
    /// </summary>
    internal void TwistHead(in HeadBlow blow)
    {
        if (blow.IsZero)
        {
            return;
        }

        LastHeadTwist = HeadSpinOf(blow).Length();
        Concussion += ConcussionOf(LastHeadTwist, _tuning.ConcussionSpin);
    }

    /// <summary>頭が回転の速さ <paramref name="spin"/> [rad/s] でねじられたときの脳しんとう: (ω ÷ <paramref name="knockout"/>)²（1 で意識が全部飛ぶ）。</summary>
    internal static float ConcussionOf(float spin, float knockout) => spin * spin / (knockout * knockout);

    /// <summary>
    /// 意識（0..1）= 脳の働き（脳のボクセルの残り）− 脳しんとう。打撃の部位で場合分けせず、脳を削られたか・頭がどれだけねじられたかだけで決まる。
    /// </summary>
    public float Consciousness => IsDead ? 0f : Math.Clamp((Voxels?.BrainFunction(_tuning.BrainHalvingLoss) ?? 1f) - Concussion, 0f, 1f);

    /// <summary>
    /// 体の張り（0..1）: 意識が薄れると体を支える力・動かす力が抜ける（崩れ落ちる・腰が落ちるのは物理）。
    /// 意識が <see cref="FighterTuning.FullToneConsciousness"/> を下回ると張りが抜け始めて腰が落ち、ガードが下がる（<see cref="FighterTuning.FaintTone"/> まで）。
    /// <see cref="FighterTuning.KnockoutConsciousness"/> を下回ると張りは更に抜け、<see cref="FighterTuning.LimpConsciousness"/> で 0（全身の力が抜けて床に伸びる）。
    /// どこにも段差は無い（意識が少し変われば張りも少し変わる）。
    /// </summary>
    public float Tone => ConsciousTone * CoreTone;

    /// <summary>
    /// 腹の臓器（肝臓・腸）の働き（打撲で一時的・削れて恒久的に落ちる）から決まる、体の張りの上限（<see cref="FighterTuning.CoreToneFloor"/>〜1）。
    /// 腹を打たれると、意識がはっきりしていても膝から力が抜ける。
    /// </summary>
    public float CoreTone => Lerp(_tuning.CoreToneFloor, 1f, Core);

    /// <summary>腹の働き（0..1）: 肝臓と腸の働きの小さい方（物理の歩ごとに数え直す。打たれた直後は打撲の分をすぐ足す）。</summary>
    public float Core { get; private set; } = 1f;

    /// <summary>息の働き（0..1）: 心臓と肺（× 頸の脊髄）の働きの小さい方（中継の言葉・調べもの用。体の計算は心臓と肺を別々に使う）。</summary>
    public float Breath { get; private set; } = 1f;

    /// <summary>心臓の働き（0..1）: 心臓のボクセルの残りと打撲から（<see cref="HeartCapacity"/> に掛かる）。</summary>
    public float HeartFunction { get; private set; } = 1f;

    /// <summary>肺の働き（0..1）: 肺のボクセルの残りと打撲から（<see cref="LungCapacity"/> に掛かる）。</summary>
    public float LungFunction { get; private set; } = 1f;

    /// <summary>臓器の働き（腹・息）を数え直す（全部位の臓器のボクセルの残りを数えるので、歩に 1 回だけ）。</summary>
    private void RefreshOrgans()
    {
        if (Voxels is not { } v)
        {
            return;
        }

        var h = _tuning.OrganHalvingLoss;
        Core = MathF.Min(v.OrganFunction(MiniRing.Voxels.BoxerAnatomy.Liver, h), v.OrganFunction(MiniRing.Voxels.BoxerAnatomy.Gut, h));
        // 息は心臓と肺、そして横隔膜を動かす頸の脊髄（近道: 本当は頸の上の方の神経だけ。頸の脊髄全体で数える）。
        HeartFunction = v.OrganFunction(MiniRing.Voxels.BoxerAnatomy.Heart, h);
        LungFunction = v.OrganFunction(MiniRing.Voxels.BoxerAnatomy.Lung, h);
        Breath = MathF.Min(HeartFunction, LungFunction) * _cord[0];
    }

    /// <summary>
    /// チアノーゼの度合い（0..1、見た目だけ）: 血の酸素（<see cref="BloodOxygen"/>）が減るほど唇・顔が青紫になる。肺が取り込みきれない
    /// （肺が傷んだ・打たれて息が詰まった・全身で使いすぎた）ときに出る。死んでいれば 1。試合の計算には使わない。
    /// </summary>
    public float Cyanosis => IsDead ? MathF.Max(Lividity, LiveCyanosis) : LiveCyanosis;

    private float LiveCyanosis => Smooth(Math.Clamp((1f - BloodOxygen) / CyanosisFullDrop, 0f, 1f));

    /// <summary>血の酸素がこの割合だけ減ると、チアノーゼがいちばん強い。</summary>
    private const float CyanosisFullDrop = 0.7f;

    /// <summary>
    /// 息の上がり方（0..1、見た目だけ）: 肺の仕事の大きさ。肺が取り込んでいる速さの、今の肺の上限 <see cref="LungCapacity"/> に対する割合（楽な分を引く）と、
    /// 血の酸素の減り（肺が追いつかない）の大きい方。死んでいれば 0（息をしない）。吐く息の速さ・濃さと、息が上がった体の反射（あごが上がる・胸の上下: 物理 87、<see cref="FighterTuning.ChinReflexRadians"/>・<see cref="FighterTuning.BreathTorque"/>）はここから出る。部位の筋肉だけの疲れ（腕の蓄えが
    /// 尽きても全身では酸素が足りている）では上がらない: それは腕の遅れに出る。体の物理には上の反射だけが使う
    /// （ボットの戦略の層は、相手の見える手がかりとしてこの量を読む: <see cref="FighterSense.OpponentWinded"/>）。
    /// </summary>
    public float Winded => IsDead ? 0f : Math.Clamp(MathF.Max(
        ((_uptake / MathF.Max(1e-3f, LungCapacity)) - EasyBreathingShare) / (1f - EasyBreathingShare), (1f - BloodOxygen) / CyanosisFullDrop), 0f, 1f);

    /// <summary>
    /// 肺の上限に対してこの割合までの取り込みは、息が上がって見えない（ふつうの攻防の 4〜7 W は無傷の肺 32 W の 1〜2 割、全力の連打の 15〜20 W で 5〜6 割。試合の始めから息を見せると
    /// 合図にならない）。肺が傷むと上限が下がるので、同じ動きでも息が上がる。
    /// </summary>
    private const float EasyBreathingShare = 0.3f;

    /// <summary>
    /// 呼吸の位相（息の数、見た目だけ）: 1 息ごとに 1 増える（小数部が 1 息の中の位置。死ねば止まる）。速さは <see cref="Winded"/> で決まる（<see cref="TiredLook.BreathsPerSecond"/>）。
    /// 物理の歩で進むので、同じ試合なら同じ所で息を吐く。試合の計算には使わない。
    /// </summary>
    public float BreathPhase { get; private set; }

    /// <summary>心拍の位相（拍の数、見た目だけ）: 1 拍ごとに 1 増える。速さは <see cref="HeartRate"/>。死ねば止まる。中継の動脈圧の波形の拍子。試合の計算には使わない。</summary>
    public float HeartPhase { get; private set; }

    /// <summary>スタミナがこれを下回ると拳を運ぶ力が落ち始める（<see cref="FighterTuning.TiredKnee"/>。メーターの「動きが鈍る」区域の上端）。</summary>
    public float SluggishBelow => _tuning.TiredKnee;

    /// <summary>調べもの用: 打撲で息が詰まって失ったスタミナの合計 [J]（試合の数え方には使わない）。</summary>
    internal float WindLost { get; private set; }

    /// <summary>
    /// 打撃の衝撃を臓器へ伝える（<see cref="Voxels.BoxerBody.Bruise"/>）。打撲が増えた分だけ息が詰まってスタミナを失う
    /// （<see cref="FighterTuning.WindPerBruise"/>）。ガードの上でも、拳でも武器でも同じ（当たった点と運動エネルギーだけで決まる）。
    /// </summary>
    internal void BruiseOrgans(Vector3 point, float energy)
    {
        if (Voxels is not { } body)
        {
            return;
        }

        var added = body.Bruise(point, energy, _tuning.BruisePerJoule, _tuning.BruiseFalloff);
        var total = 0f;
        foreach (var amount in added.Values)
        {
            total += amount;
        }

        // 息が詰まる（横隔膜が止まる）: 血の酸素を失う。肺が取り込み直すまで、どの部位へも届く酸素が減る。
        var blood = _blood * BloodCapacity;
        var winded = MathF.Min(blood, _tuning.WindPerBruise * MuscleMassRatio * total);
        _blood = (blood - winded) / BloodCapacity;
        WindLost += winded;
        RefreshOrgans(); // 打たれた直後から効く（腹の張り・息）
    }

    /// <summary>意識で決まる体の張り（下の説明）。</summary>
    private float ConsciousTone => ToneAt(Consciousness);

    /// <summary>意識 <paramref name="c"/> で決まる体の張り（<see cref="ConsciousTone"/> の式。<see cref="BodyLetsStand"/> が脳しんとう 0 の意識で同じ式を使う）。</summary>
    private float ToneAt(float c)
    {
        if (c < _tuning.KnockoutConsciousness)
        {
            var low = Math.Clamp((c - _tuning.LimpConsciousness) / MathF.Max(1e-3f, _tuning.KnockoutConsciousness - _tuning.LimpConsciousness), 0f, 1f);
            return _tuning.FaintTone * Smooth(low);
        }

        var t = Math.Clamp((c - _tuning.KnockoutConsciousness) / MathF.Max(1e-3f, _tuning.FullToneConsciousness - _tuning.KnockoutConsciousness), 0f, 1f);
        return _tuning.FaintTone + ((1f - _tuning.FaintTone) * Smooth(t));
    }

    private static float Smooth(float t) => t * t * (3f - (2f * t));

    /// <summary>
    /// 今の意識で腰を上げられる高さ（立つ高さに対する割合、0..1）。張りが満ちていれば 1、張りが <see cref="FighterTuning.FaintTone"/>
    /// まで抜けると <see cref="FighterTuning.FaintSag"/> だけ腰が落ち、それより抜けると膝立ち・座り込み・床へと連続に下がる。
    /// 倒れている間も、立っている間も、体はいつもこの高さまで立とうとする。
    /// </summary>
    public float StandReach => StandReachAt(Tone);

    /// <summary>体の張り <paramref name="tone"/> で腰を上げられる高さ（<see cref="StandReach"/> の式）。</summary>
    private float StandReachAt(float tone)
    {
        var faint = Math.Clamp((1f - tone) / MathF.Max(1e-3f, 1f - _tuning.FaintTone), 0f, 1f);
        return tone >= _tuning.FaintTone
            ? 1f - (_tuning.FaintSag * faint)
            : (1f - _tuning.FaintSag) * (tone / MathF.Max(1e-3f, _tuning.FaintTone));
    }

    /// <summary>
    /// 体が立つことを許すか: 脳しんとう（<see cref="Concussion"/>）が全部引いたとしても立てるか。死んでいない・立てない体と決まっていない・脚が体を支えられ
    /// （<see cref="CanStand"/>）、脳の残りで決まる意識（脳しんとう 0）が立ち直りの意識（<see cref="FighterTuning.KnockoutConsciousness"/>）に届き、
    /// その意識の張りで、起き上がろうとするいちばん強い試み（<see cref="Stir"/> = 1、<see cref="FighterTuning.StirReach"/>）を足せば腰を立ち直りの高さ
    /// （<see cref="FighterTuning.RecoverHeightRatio"/>）まで上げられる。倒れたまま起き上がる式（<see cref="UpdateRise"/>・<see cref="TickDown"/> の立ち直り）に、
    /// 脳しんとう 0 を入れて評価しただけ（分岐を足していない）。
    /// false なら、待っても意識だけでは立てない（VFC の両者ダウンで体を再生させる: <see cref="BoxingGame"/>）。
    /// </summary>
    public bool BodyLetsStand
    {
        get
        {
            if (IsDead || StaysDown || !CanStand)
            {
                return false;
            }

            var clear = Math.Clamp(Voxels?.BrainFunction(_tuning.BrainHalvingLoss) ?? 1f, 0f, 1f);
            return clear >= _tuning.KnockoutConsciousness && StandReachAt(ToneAt(clear) * CoreTone) + _tuning.StirReach >= _tuning.RecoverHeightRatio;
        }
    }

    /// <summary>
    /// 今、腰を上げようとしている高さ（立つ高さに対する割合）。<see cref="StandReach"/> が下がればすぐに下がり（崩れる）、
    /// 上がるときは <see cref="FighterTuning.RiseTime"/> の速さでしか上がらない（ゆっくり起き上がる）。
    /// </summary>
    public float Rise => _rise;

    private float _rise = 1f;
    private float _recoverTime;

    /// <summary>意識が薄れて体の張りが抜けた度合い（0 = 張りが満ちている、1 = 意識が途切れる手前の <see cref="FighterTuning.FaintTone"/> 以下）。ボットはこれを見てガードを下げる。</summary>
    public float Faintness => Math.Clamp((1f - Tone) / MathF.Max(1e-3f, 1f - _tuning.FaintTone), 0f, 1f);

    /// <summary>意識が薄れて腕に残る力の割合（体の張りに加えて。<see cref="FighterTuning.FaintArmStrength"/>）。</summary>
    private float FaintArm => Lerp(1f, _tuning.FaintArmStrength, Faintness);

    /// <summary>体ごと押す（重いパンチ・投げ）。<paramref name="velocityChange"/> は全部位へ一様に（胴だけだと 4 割しか伝わらない／Triage P-006）。</summary>
    public void Push(Vector3 velocityChange)
    {
        if (velocityChange.LengthSquared() <= 0f)
        {
            return;
        }

        foreach (var id in _all)
        {
            if (!_detached.Contains(id))
            {
                BodyImpulse(id, velocityChange * _world.GetMass(id));
            }
        }
    }

    public void Knockdown(Vector3 direction, bool permanent)
    {
        _stayDown |= permanent;
        if (State == FighterState.Down)
        {
            return;
        }

        Enter(FighterState.Down);
        _rise = 0f; // 投げ倒された: 床から立ち上がり直す（意識がはっきりしていても RiseTime かかる）
        var flat = new Vector3(direction.X, 0f, direction.Z);
        if (flat.LengthSquared() > 1e-4f)
        {
            BodyImpulse(Parts.Chest, Vector3.Normalize(flat) * (1.007f * _world.GetMass(Parts.Chest)));
        }
    }

    internal void SetGrabbed(bool grabbed) => _grabbedByCount = Math.Max(0, _grabbedByCount + (grabbed ? 1 : -1));

    /// <summary>
    /// グリップの立ち上がりで <paramref name="opponent"/> の最寄り部位を掴み、離せば離す。投げは掴んだ手で引き・押した結果として物理で起きる
    /// （相手の重心が足の支えの外へ出て、踏み直しが間に合わなければ倒れる。Fighter.Support.cs）。離した手の速さで倒す場合分けは無い。
    /// </summary>
    internal void UpdateGrab(Hand hand, bool gripHeld, Fighter opponent)
    {
        var arm = _arms[(int)hand];
        if (arm.GrabConstraint is { } id && !_world.HasConstraint(id))
        {
            Release(arm, opponent); // 千切れた
        }

        if (arm.Severed)
        {
            Release(arm, opponent); // 切り落とされた腕では掴めない
            arm.GripWasHeld = gripHeld;
            return;
        }

        // 倒れても、意識がはっきりしていて握り続けていれば離さない（捨て身技: 自分から倒れて相手を引き込む）。掴み直しは立っている間だけ。
        if (State != FighterState.Standing && (!gripHeld || Awareness < _tuning.GroundGripAwareness))
        {
            Release(arm, opponent);
        }
        else if (State == FighterState.Standing && gripHeld && !arm.GripWasHeld && arm.GrabConstraint is null && !Wields(hand))
        {
            TryGrab(arm, opponent);
        }
        else if (!gripHeld && arm.GrabConstraint is not null)
        {
            Release(arm, opponent);
        }

        arm.GripWasHeld = gripHeld;
    }

    internal void ReleaseAll(Fighter opponent)
    {
        foreach (var arm in _arms)
        {
            Release(arm, opponent);
        }
    }

    private void TryGrab(Arm arm, Fighter opponent)
    {
        var glove = arm.GlovePosition(_world);
        var best = -1;
        var bestPoint = Vector3.Zero;
        var bestDistance = _tuning.GrabRadius;
        foreach (var part in opponent._all)
        {
            if (opponent._detached.Contains(part))
            {
                continue;
            }

            var closest = ClosestPointOnBox(opponent, part, glove);
            var distance = Vector3.Distance(closest, glove);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = part;
                bestPoint = closest;
            }
        }

        if (best < 0)
        {
            return;
        }

        var target = _world.GetState(best);
        var localOnTarget = Vector3.Transform(bestPoint - target.Position, Quaternion.Conjugate(target.Orientation));
        var constraint = _world.AddBallSocket(arm.GloveBody, best, arm.GloveLocal, localOnTarget, frequency: 17.87f, dampingRatio: 1f);
        _world.MakeBreakable(constraint, _tuning.GrabBreakForce);
        arm.GrabConstraint = constraint;
        arm.Grabbed = opponent;
        opponent.SetGrabbed(true);
    }

    private void Release(Arm arm, Fighter opponent)
    {
        if (arm.GrabConstraint is not { } id)
        {
            return;
        }

        if (_world.HasConstraint(id))
        {
            _world.RemoveConstraint(id, forget: true);
        }

        arm.GrabConstraint = null;
        var victim = arm.Grabbed ?? opponent;
        arm.Grabbed = null;
        victim.SetGrabbed(false);
    }

    private static Vector3 ClosestPointOnBox(Fighter owner, int part, Vector3 point)
    {
        var s = owner._world.GetState(part);
        var half = owner.HalfExtentsOf(part);
        var local = Vector3.Transform(point - s.Position, Quaternion.Conjugate(s.Orientation));
        var clamped = Vector3.Clamp(local, -half, half);
        return s.Position + Vector3.Transform(clamped, s.Orientation);
    }

    internal Vector3 HalfExtentsOf(int part)
    {
        var h = HalfExtents;
        var p = Parts;
        return part == p.Pelvis ? h.Pelvis
            : part == p.Abdomen ? h.Chest with { Y = _tuning.HalfExtents.Chest.Y - h.Chest.Y }
            : part == p.Chest ? h.Chest
            : part == p.Head ? h.Head
            : part == p.LeftUpperArm || part == p.RightUpperArm ? h.UpperArm
            : part == p.LeftForearm || part == p.RightForearm ? h.Forearm
            : part == p.LeftThigh || part == p.RightThigh ? h.Thigh
            : part == p.LeftShin || part == p.RightShin ? h.Shin
            : RearKindOf(part) == BodyPartKind.Thigh ? h.Thigh
            : RearKindOf(part) == BodyPartKind.Shin ? h.Shin
            : IsToe(part) ? FootGeometry.ToeHalf(h.Foot, Build.Plan.PointedFeet)
            : KindOf(part) == BodyPartKind.Coxa ? _tuning.CoxaHalf
            : h.Foot;
    }

    private void TickStanding(in FighterCommand command, bool grounded, float height, float dt)
    {
        _noGroundTime = grounded ? 0f : _noGroundTime + dt;
        _tiltTime = Uprightness < _tuning.FallUprightness ? _tiltTime + dt : 0f;
        // 倒れるのは物理的にバランスを失ったとき（足が浮いた・大きく傾いた）と、脚が体を支えられなくなったとき
        // （肉を削られた・切り落とされた）。支えられない脚では起き上がれない。
        if (!CanStand)
        {
            _legsGaveOut = true; // 立てない体は 10 カウントで負け（体が再生して脚が戻れば外れる: Regrow）
            Enter(FighterState.Down);
            return;
        }

        if (_tuning.DownBearingShare > 0f)
        {
            // 体から判定するダウン: 足の裏以外が体重の一定の割合を持った。時間の規則・マットに着いた形は使わない（FighterTuning.DownBearingShare）。
            var bearingStart = StepProfile.Begin();
            var bearing = MeasureNonFootBearing(dt);
            StepProfile.End(StepProfile.Slot.DownBearing, bearingStart);
            if (bearing >= _tuning.DownBearingShare)
            {
                LastFallCause = "足の裏以外が体重を持った";
                Enter(FighterState.Down);
                return;
            }

            DriveBody(command, (IsGrabbed ? _tuning.GrabbedDriveScale : 1f) * Tone, grounded, height, dt);
            return;
        }

        // 腰・上体・手がマットに着いた、または倒れた（足が浮いた・大きく傾いた）: すぐダウン。
        var touchedCanvas = grounded && TouchesCanvas(PelvisPosition.Y - height);
        if (touchedCanvas || _noGroundTime > _tuning.NoGroundFallTime || _tiltTime > _tuning.FallGrace)
        {
            LastFallCause = touchedCanvas ? "腰・上体がマットに着いた" : _noGroundTime > _tuning.NoGroundFallTime ? "足が浮いた" : "大きく傾いた";
            Enter(FighterState.Down);
            return;
        }

        // 中腰でまだ立っている: 意識が薄いまま DownFaintTime（4 秒）待ってからダウン。それまでは立っている体として打たれる（相手の攻めどころ）。
        // 一瞬意識が飛んで腰が落ちただけなら、その間に意識が戻ってダウンにならない。待った後なので、すぐ数える。
        if (FaintTime > _tuning.DownFaintTime)
        {
            Enter(FighterState.Down);
            _counted = true;
            return;
        }

        var scale = IsGrabbed ? _tuning.GrabbedDriveScale : 1f;
        DriveBody(command, scale * Tone, grounded, height, dt);
    }

    /// <summary>
    /// 足の裏以外が床から受けた垂直抗力の、体重（質量 × 重力）に対する割合（直前の物理の歩）。立つ・踏み出す間は 0 に近く、膝・尻・背中が着いて体重を預けると大きくなる。
    /// 床 = 動かない当たりで、法線が上向き（0.5 以上）の接触。足の部位（かかと・つま先）は数えない。相手の体の上に乗った分も数えない（床ではない）。
    /// </summary>
    internal float NonFootBearing { get; private set; }

    private float MeasureNonFootBearing(float dt)
    {
        var weight = TotalMass * MathF.Abs(_world.Gravity.Y);
        var total = 0f;
        if (weight > 1e-6f && dt > 0f)
        {
            var nonFeet = new List<int>(_all.Length);
            foreach (var id in _all)
            {
                if (Owns(id) && KindOf(id) is not (BodyPartKind.Foot or BodyPartKind.Toe) && !IsToe(id))
                {
                    nonFeet.Add(id);
                }
            }

            foreach (var contact in _world.ContactForcesOn(nonFeet))
            {
                if (contact.StaticB && contact.Normal.Y >= 0.5f && nonFeet.Contains(contact.A))
                {
                    total += MathF.Max(0f, Vector3.Dot(contact.Impulse, contact.Normal)) / dt;
                }
            }
        }

        return NonFootBearing = total / MathF.Max(weight, 1e-6f);
    }

    /// <summary>両手（<see cref="TouchesCanvas"/> が毎歩回すので、配列を作り直さない）。</summary>
    private static readonly Hand[] BothHands = [Hand.Left, Hand.Right];

    /// <summary>
    /// 腰・上体・手がマットに着いているか（<paramref name="groundY"/> はマットの高さ）: 脚（足・つま先・すね・太もも）以外の部位（腰・胴・頭・腕）の
    /// 箱のいちばん低い所か、拳（グローブ）の下端が、マットから <see cref="FighterTuning.CanvasTouch"/> 以内。尻もち・倒れ込み・手を突いたら着く。
    /// 膝は数えない（ユーザーの指定は「腰をついた・倒れた」。意識が薄れて深く沈んだ体は、膝がマットすれすれまで来ても中腰として待つ）。
    /// 切り落とされた腕の拳は数えない。
    /// </summary>
    private bool TouchesCanvas(float groundY)
    {
        var touch = groundY + _tuning.CanvasTouch;
        var seated = SeatedOnPelvis;
        foreach (var id in AllParts)
        {
            if (_detached.Contains(id) || KindOf(id) is BodyPartKind.Coxa or BodyPartKind.Foot or BodyPartKind.Toe or BodyPartKind.Shin or BodyPartKind.Thigh
                || (seated && id == Parts.Pelvis))
            {
                continue; // 切り離された・折れてぶら下がった先は、もう体を支えていない（床に落ちていてもダウンではない）
            }

            var s = _world.GetState(id);
            var half = HalfExtentsOf(id);
            var r = Matrix4x4.CreateFromQuaternion(s.Orientation);
            var down = (MathF.Abs(r.M12) * half.X) + (MathF.Abs(r.M22) * half.Y) + (MathF.Abs(r.M32) * half.Z); // 箱の中心からいちばん低い角まで
            if (s.Position.Y - down < touch)
            {
                return true;
            }
        }

        foreach (var hand in BothHands)
        {
            if (!_arms[(int)hand].Severed && GloveCenter(hand).Y - GloveRadius < touch)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 腰を上げようとする高さ <see cref="Rise"/> を進める: 意識で決まる <see cref="StandReach"/> を上限に、下がるときはすぐ、上がるときは
    /// <see cref="FighterTuning.RiseTime"/> の速さで。倒れている間は、今の腰の高さより大きく先へは行かない（体が付いてこられる分だけ
    /// 先に立つ: 床から一気に浮き上がらない）。倒れていく途中は今の高さまで下げる（落ちていく体を途中で受け止めない）。
    /// </summary>
    private void UpdateRise(bool grounded, float height, float dt)
    {
        var reach = StaysDown || !CanStand ? 0f : MathF.Min(1f, StandReach + (_tuning.StirReach * Stir));
        var up = _rise + (dt / MathF.Max(1e-3f, _tuning.RiseTime));
        if (State != FighterState.Standing)
        {
            // 足元の床が見つからない（ロープの外へ乗り出した等）間は、今の目標のまま（床の高さが分からないのに下げない）。
            var actual = grounded ? Math.Clamp(height / StandTargetHeight, 0f, 1f) : _rise;
            var falling = grounded && _world.GetState(Parts.Pelvis).LinearVelocity.Y < -0.5035f;
            up = falling ? MathF.Min(_rise, actual) : MathF.Min(up, actual + RiseLead);
        }

        // 起き上がる間は、床に着いた手足と重心の位置で腰を上げられる高さまで（Fighter.Support.cs RiseOnLimbs）。
        if (State != FighterState.Standing)
        {
            reach = MathF.Min(reach, RiseCap);
        }

        _rise = Math.Clamp(MathF.Min(reach, up), 0f, 1f);
    }

    /// <summary>倒れている間の体の張り: 意識で決まる張り（<see cref="Tone"/>）に、起き上がろうとする試みの分を足す（満ちていない分に対して）。</summary>
    private float StirredTone => Tone + ((1f - Tone) * _tuning.StirTone * Stir);

    /// <summary>
    /// 起き上がろうとする試みを進める。倒れている間だけ、間隔 <see cref="FighterTuning.StirPeriodSlow"/>〜<see cref="FighterTuning.StirPeriodFast"/>
    /// （意識が深いほど短い）ごとに 1 回、力を込めて（山の形）抜く。間隔は毎回、体ごとの決まった数列でずらす（決定的）。
    /// </summary>
    private void UpdateStir(float dt)
    {
        var awareness = Awareness;
        // 倒れていく間（CollapseDuration）は力を抜いて崩れる: 試みは倒れきってから。
        var collapsing = State == FighterState.Down && _stateTime < _tuning.CollapseDuration;
        if (State == FighterState.Standing || awareness <= 0f || collapsing)
        {
            Stir = 0f;
            _stirClock = 0f;
            _stirPeriod = 0f;
            return;
        }

        _stirClock += dt;
        if (_stirClock >= _stirPeriod)
        {
            _stirClock = _stirPeriod > 0f ? _stirClock - _stirPeriod : 0f;
            _stirIndex++;
            var jitter = (2f * Hash01(_stirIndex, Parts.Head)) - 1f;
            _stirPeriod = Lerp(_tuning.StirPeriodSlow, _tuning.StirPeriodFast, awareness) * (1f + (_tuning.StirJitter * jitter));
        }

        var phase = _stirClock / MathF.Max(1e-3f, _stirPeriod * _tuning.StirDuty);
        var pulse = phase < 1f ? 0.5f - (0.5f * MathF.Cos(2f * MathF.PI * phase)) : 0f;
        Stir = pulse * awareness;
    }

    /// <summary>整数 2 つから決まる 0..1 の数（試みの間隔のずれ。種なしの乱数を使わず、同じ試合なら同じ値）。</summary>
    private static float Hash01(int a, int b)
    {
        var h = unchecked(((uint)a * 0x9E3779B1u) ^ ((uint)b * 0x85EBCA6Bu));
        h ^= h >> 15;
        h = unchecked(h * 0x2C1B3C6Du);
        h ^= h >> 12;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }

    /// <summary>全部位の重心の速さの最大 [m/s]（体が動いているか）。</summary>
    private float MaxPartSpeed()
    {
        var max = 0f;
        foreach (var id in _all)
        {
            max = MathF.Max(max, _world.GetState(id).LinearVelocity.Length());
        }

        return max;
    }

    /// <summary>起き上がる間、腰の目標が今の高さより先へ行ってよい量（立つ高さに対する割合）。</summary>
    private const float RiseLead = 0.15f;

    /// <summary>
    /// まっすぐ立ったときの骨盤の地面からの高さ。脚を失った分（<see cref="LegShortfall"/>）だけ低い: 短い脚の端が床に着く高さ。
    /// 骨盤が床に座る高さ（骨盤の箱の半分）より下へは行かない。
    /// </summary>
    private float StandTargetHeight => MathF.Max(MathF.Max(1e-3f, HalfExtents.Pelvis.Y), (_standHeight * _tuning.StandHeightRatio) - LegShortfall);

    /// <summary>
    /// 脚が骨盤を床から持ち上げられない（両脚が付け根近くで無い）: 骨盤が体を支える座面になっている。その骨盤が床に着いていてもダウンとは見ない
    /// （<see cref="TouchesCanvas"/>。脚の端が床に着いているのと同じ）。
    /// </summary>
    private bool SeatedOnPelvis => (_standHeight * _tuning.StandHeightRatio) - LegShortfall < HalfExtents.Pelvis.Y + _tuning.CanvasTouch;

    private void TickDown(in FighterCommand command, bool grounded, float height, float dt)
    {
        if (StaysDown || !CanStand)
        {
            // 起き上がれない（死んだ・脚を失った）: こらえて崩れ（Triage ADR-102④: 駆動を一気に抜かず CollapseDuration かけて落とす）、そのまま伸びる。
            // 脚を失っても意識があれば、腕と体はもがく（死んでいれば Stir は 0）。
            ControlScale = Ramp(1f, _tuning.DownDriveScale, _stateTime, _tuning.CollapseDuration) * StirredTone;
            SetServoScale(ControlScale);
            if (UsesJointDrive)
            {
                SetJointLegStrength(ControlScale, dt);
            }

            DriveArms(IsDead ? command : PostOnTheCanvas(command, grounded, height), ControlScale, weightShift: false, dt);
            return;
        }

        // 倒れている間も、いつも立とうとする。倒れていく間（CollapseDuration）は力を抜いて崩れ、その後は張りのぶんだけ体を起こす。
        // 腰をどこまで上げられるか（膝立ち・座り込み・立つ）は意識で決まり（StandReach）、意識が戻るのに合わせてゆっくり上がる（Rise）。
        var effort = _stateTime < _tuning.CollapseDuration
            ? Ramp(1f, _tuning.DownDriveScale, _stateTime, _tuning.CollapseDuration)
            : Ramp(_tuning.DownDriveScale, 1f, _stateTime - _tuning.CollapseDuration, _tuning.RiseTime * 0.5f);
        // 手を床に着くのは、腰がまだ立ち直った高さ（RecoverHeightRatio）より低い間だけ。腰が戻ったら手は入力元の構えへ戻す
        // （脚を失って骨盤で座る体は腰の高さが変わらないので、手を床に着いたままだと立ち直った瞬間に手がマットに触れてダウンに戻り、
        // 座ったまま起き上がれなかった。2026-11-17）。
        var ratio = grounded ? height / StandTargetHeight : 0f;
        var post = ratio < _tuning.RecoverHeightRatio;
        DriveBody(post ? PostOnTheCanvas(command, grounded, height) : command, effort * StirredTone, grounded, height, dt);

        // 起き上がる途中（腰がダウンの高さを越えた）か、まだ床か。審判のカウントはどちらでも続く。
        State = ratio >= _tuning.DownHeightRatio ? FighterState.GettingUp : FighterState.Down;
        // 意識が KnockoutConsciousness を下回ったまま立ち上がっても立ち直りとは見ない（立ってはすぐ倒れ直して、数えを 0 からにするのを防ぐ）。
        var recovered = grounded && ratio >= _tuning.RecoverHeightRatio && Uprightness > _tuning.RecoverUprightness
            && Consciousness >= _tuning.KnockoutConsciousness;
        _recoverTime = recovered ? _recoverTime + dt : 0f;
        if (_recoverTime >= _tuning.RecoverHold)
        {
            Enter(FighterState.Standing);
        }
    }

    /// <summary>
    /// 倒れている間の手の目標: 入力元の拳（構え・パンチ）の代わりに、両手を肩の下の少し前の床へ着く（体を支え、起き上がるときに床を押す）。
    /// 起き上がろうとする試み（<see cref="Stir"/>）の山では、床より少し下を狙って押し込む。倒れた人が拳を振るうことはなく、
    /// 両手を床に着いた姿で、ボディを狙って中腰になった構え（拳は顔の前）とひと目で見分けられる。姿勢は書かない: 手の目標を床へ置き、
    /// 腕はいつもの力（張りの分だけ）でそれを追う。入力元からの移動・頭の指令はそのまま（立とうとする向きを選べる）。
    /// </summary>
    private FighterCommand PostOnTheCanvas(in FighterCommand command, bool grounded, float height)
    {
        var frame = Frame;
        var groundY = grounded ? PelvisPosition.Y - height : PelvisPosition.Y - (0.5f * StandTargetHeight);
        var forward = frame.Forward;
        HandCommand Post(Hand hand)
        {
            var shoulder = ShoulderPosition(hand);
            var floor = new Vector3(shoulder.X, groundY - (_tuning.PostPress * ArmReach * Stir), shoulder.Z) + (forward * (_tuning.PostReach * ArmReach));
            return new HandCommand(frame.WorldToLocal(floor), false);
        }

        // 武器を握っている手は、入力元の指令のまま（両手持ちの柄を左右の床へ引き裂かない・手首の角度を保つ）。素手・はめる物の手だけ床へ。
        // 掴んでいる手（相手を握っている）は、入力元の指令のまま（倒れた体の反射は、入力が何も求めていない手にだけ効く）。
        return command with
        {
            Left = Wields(Hand.Left) || IsHolding(Hand.Left) ? command.Left : Post(Hand.Left),
            Right = Wields(Hand.Right) || IsHolding(Hand.Right) ? command.Right : Post(Hand.Right),
            TwistBias = 0f,
        };
    }

    private void Enter(FighterState next)
    {
        State = next;
        _stateTime = 0f;
        _tiltTime = 0f;
        _noGroundTime = 0f;
        // 倒れても、すぐには数えない（スリップ・投げられてすぐ立つ）。数え始めるのは UpdateDownCall（2026-11-17、ユーザーの指定）。
        _counted = false;
        _onFloorTime = 0f;
        _recoverTime = 0f;
        if (next != FighterState.Standing && TryFindGround(out var height))
        {
            _rise = MathF.Min(_rise, Math.Clamp(height / StandTargetHeight, 0f, 1f)); // 倒れたところから立ち上がる
        }
    }

    private void DriveBody(in FighterCommand command, float scale, bool grounded, float height, float dt)
    {
        UpdateShinFloorContact();
        RunLocomotionLayer(command, dt);
        ControlHook?.Invoke(this, dt);
        // 移動の指令を足の選び方（体重を見る・宙の足の計画し直し）に使うのは、意識が KO の線より上の体だけ（気を失って崩れていく体は足を選ばない）。
        _travelCommanded = command.ClampedMove.LengthSquared() > 0f && Consciousness >= _tuning.KnockoutConsciousness;
        foreach (var side in new[] { Hand.Left, Hand.Right })
        {
            var leg = _legParts[(int)side];
            var input = command.LegFor(side);
            // 足首から先が無い（折れた・切れた）脚では蹴れない（引く足首が体につながっていない）。
            // 倒れていても、意識がはっきりしていれば入力元の足の目標を受け付ける（捨て身技で足を相手の腰に当てる）。
            leg.Command = (State == FighterState.Standing || Awareness >= _tuning.GroundGripAwareness) && !_legSevered[leg.AigisLeft ? 0 : 1] && LegCondition(leg.AigisLeft) > 0f
                && input is { } c && FiniteLegTarget(c.TargetLocal) && (c.KneeTargetLocal is not { } k || FiniteLegTarget(k))
                && (c.KneeLocal is not { } kl || FiniteLegTarget(kl)) && (c.KneeTwist is not { } tw || float.IsFinite(tw)) && (c.KneeBend is not { } kb || float.IsFinite(kb)) ? input : null;
        }
        ControlScale = Math.Clamp(scale, 0f, 1f);
        SetServoScale(scale);
        if (UsesJointDrive)
        {
            SetJointLegStrength(scale, dt);
        }

        // 脚の肉が削られるほど体を持ち上げる力・歩く力が落ち、胴の肉が削られるほど体の軸を保つ力が落ちる。
        var legs = _rearLegs.Length == 0 ? MathF.Min(LegStrength(true), LegStrength(false)) : MultiLegStrength();
        // 頭を下げる量のうち、腰から前へ折る分（HipHingeShare）を除いた残りを膝と股を曲げて腰を落とす。
        var drop = MathF.Min(0f, command.HeadOffset.Y);
        // 立っている間は足の運び（足を置いてから体が付いていく）。倒れて起き上がる間は以前の歩行の形のまま。
        var footwork = _tuning.Footwork.Enabled && State == FighterState.Standing && grounded && (!LegSevered || _rearFootwork is not null);
        // 脚のバネ（ステップ）が空いている分だけ腰が伸び上がる（足の運びの間だけ。貯めきった構えでは 0）。
        var headCrouch = ((command.HeadOffset.Y - drop) + (drop * (1f - _tuning.HipHingeShare))) / _standHeight;
        _crouch = Math.Clamp(headCrouch + (footwork ? StepSinkShare : 0f), -_tuning.MaxCrouch, 0.05f);
        // 頭の指令で腰を落とす分（脚のバネが空いて伸び上がる分を除く）。ヒップヒンジはこの分で届かない頭の下げを受け持つ。
        _headCrouch = Math.Clamp(headCrouch, -_tuning.MaxCrouch, 0.05f);
        if (footwork && !_footworkActive)
        {
            ResetFootwork();
            _jointStanceTarget = null;
        }

        _footworkActive = footwork;
        var groundY = PelvisPosition.Y - height;
        BeginSupportWrench();
        // 補助は力の種類ごとの上書き（既定は全部 JointSupportAssist と同じ。docs/plans/PHYSICS_FOUNDATION_PLAN.md §10.11）: ホバーの高さの PD / 体を足へ運ぶ力（移動）。
        var supportScale = scale * (UsesJointDrive ? AssistOf(_tuning.JointAssistCarry) : 1f);
        var hoverSupportScale = scale * (UsesJointDrive ? AssistOf(_tuning.JointAssistHover) : 1f);
        if (grounded && UsesGroundSupport)
        {
            ApplyHover(command, height, hoverSupportScale * legs, footwork, footwork ? LegsAllowHeight(groundY) : float.PositiveInfinity, dt);
        }

        var drivenHands = Parts.Abdomen is not null ? AdvanceHandWave(command, dt) : command;
        ApplyFacingAndUpright(command, scale * CoreStrength, dt, grounded, groundY);
        if (footwork)
        {
            var handDrivenStep = Parts.Abdomen is not null && command.ClampedStep.LengthSquared() < 1e-8f;
            var forwardShare = ForwardPunchShare;
            var footCommand = handDrivenStep && forwardShare > 0f
                ? command with { Step = Frame.Forward * (_wavePush * forwardShare) }
                : command;
            if (!UsesGroundSupport)
            {
                DriveThroughFeet(footCommand, height, groundY, dt);
            }
            else
            {
                // 腰から打つ体: 手の目標から出す踏み込み（_wavePush）を足の運びの踏み出しへは渡さない。体が前へ動くと手の目標も動き、遅れて追う基準との差が
                // 押しを保って、足が踏み出し続けた（静かに立つ VR の構えで骨盤が 20 秒に 1.3 m 流れた: SlideTests）。足は腰（HipShiftDistance）を後から追う。
                StepFeet(UsesHipDrive ? command : footCommand, height, dt);
                var yawPush = handDrivenStep ? _waveYawPush * (1f - forwardShare) : 0f;
                if (UsesHipDrive)
                {
                    // 腰から打つ体: 手の目標から出す踏み込み・回旋（_wavePush）では脚のバネを放たない（腰の行き先を運ぶ: ApplyBodyOverFeet）。
                    // ステップの指令（技の踏み込み GroundDrive・入力元のステップ）は脚に貯めたエネルギーで腰を運ぶ: 水平の力積は骨盤だけへかかり
                    // （ApplySharedImpulse）、床の摩擦の上限で切られる（足が床を蹴る脚の動きは解かない近道）。
                    StepWithLegSpring(command, groundY, scale * legs, dt);
                }
                else if (!UsesJointDrive)
                {
                    StepWithLegSpring(footCommand, groundY, scale * legs, dt, yawPush);
                }

                ApplyBodyOverFeet(command, supportScale * legs, dt);
                ApplyLegs(groundY, dt, HoverLegPelvisTarget(groundY));
                ApplyLegGravityTorque(dt);
            }
        }
        else
        {
            if (UsesGroundSupport && (!UsesJointDrive || grounded))
            {
                ApplyMovement(command, supportScale * legs, dt);
            }

            ApplyGait(dt);
            if (UsesGroundSupport && _tuning.SupportFromGround && _tuning.SupportModel != SupportModel.Cop && State != FighterState.Standing && grounded && !LegSevered
                && (!UsesJointDrive || !_limbs.IsEmpty))
            {
                ApplyRiseLegs(groundY, dt); // 起き上がる間は、足を重心の下へ寄せる（Fighter.Support.cs）
            }

            foreach (var leg in _legParts)
            {
                SetTwistTarget(leg.ToeServo, 0f); // 歩行の形は足裏が平ら（つま先も戻す）
            }
        }

        // 立たせる力（ホバー・起こすねじり・移動）を、床に着いている所で出せる分へ直す（Fighter.Support.cs）。
        if (UsesGroundSupport)
        {
            LimitToSupport(groundY, grounded, dt);
        }

        // 意識が薄れると腕を上げていられない（ガードが重さで下がる）。
        // 疲れると拳を運ぶ力が落ちる（パンチが遅く軽くなり、ガードが下がる）。体を支える脚は意識（張り）で決まり、疲れでは崩れない。
        DriveArms(Build.FourLegged ? command : drivenHands, ControlScale * FaintArm, weightShift: grounded && State == FighterState.Standing, dt);
    }

    /// <summary>今の両足の位置で、足の運びを置き直す（立ち直ったとき・生成直後）。</summary>
    private void ResetFootwork()
    {
        _restSeconds = 0f;
        _kickRestSeconds[0] = 0f;
        _kickRestSeconds[1] = 0f;
        (Vector2 Ball, float Yaw) OnGround(Leg leg)
            => (BallOnGround(leg), BodyFrame.YawOf(Vector3.Transform(Vector3.UnitZ, _world.GetState(leg.Heel).Orientation), _facingYaw));

        var lead = OnGround(_legParts[Footwork.Lead]);
        var rear = OnGround(_legParts[Footwork.Rear]);
        _footwork.Reset(lead.Ball, lead.Yaw, rear.Ball, rear.Yaw);
        if (_cpg is not null)
        {
            ResetCpgGait(BallOnGround);
        }

        if (_rearFootwork is { } hind)
        {
            var a = OnGround(_rearLegs[0]);
            var b = OnGround(_rearLegs[1]);
            hind.Reset(a.Ball, a.Yaw, b.Ball, b.Yaw);
        }
        foreach (var leg in AllLegs())
        {
            leg.HasTarget = false;
            leg.ReachRatio = 0f;
        }

        _laggedMove = Vector3.Zero;
        _hoverIntegral = 0f;
        _glide = null;
    }

    /// <summary>
    /// 足の運びを 1 ステップ進める: 倒立振子の捕捉点・移動の意図・胴のひねり・体重のかけ方から、足の置き場所を決めて踏む。
    /// </summary>
    private void StepFeet(in FighterCommand command, float height, float dt)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var omega = MathF.Sqrt(-_world.Gravity.Y / MathF.Max(0.141f, height));
        var intent = command.ClampedMove * (_tuning.WalkSpeed * LegsVigor);
        var twistLimit = PunchTwistLimit;
        var twist = _twist / MathF.Max(1e-3f, twistLimit);
        // 体重: 頭を前へ出せば前足、反らせば後ろ足へ。右の拳（後ろの手）を打つときは前足へ乗せる。
        var weight = Math.Clamp((command.HeadOffset.Z / (0.4f * ArmReach)) + (0.6f * MathF.Max(0f, twist)), -1f, 1f);
        var lead = _legParts[Footwork.Lead];
        // 脚が水平に届く距離: 股の高さ（足首の高さから）と伸ばしきった脚の長さから。
        var legLength = LegIk.MaxLength(lead.ThighToKnee, lead.ShinLength);
        var hip = LegPivot(lead, pelvis);
        var drop = hip.Y - (pelvis.Position.Y - height) - (lead.AnkleOnHeel.Y - lead.BallOnHeel.Y);
        var reach = MathF.Sqrt(MathF.Max(0f, (legLength * legLength) - (drop * drop)));
        // 歩く・ステップの指令が出ている間とその後 HoldSettleSeconds の間は、両足の置き方を実際の足へすぐ合わせる（足を運んで体が動く間は、置いた所を覚えて
        // 留める場面ではない）。蹴っている脚も、蹴っている間と下ろした後 HoldSettleSeconds の間は同じ。蹴っている間の軸足は床に留めている足なので、置いた所を
        // 足首の力で留める（2026-11-25、docs/plans/FORM_DECAY_STUDY.md: 軸足まで実際の足へ合わせていたので留める力が 0 になり、前の足で蹴ると軸足が 50〜86 cm 滑った）。
        var moving = command.ClampedMove.LengthSquared() > 0f || command.ClampedStep.LengthSquared() > 0f;
        _restSeconds = moving ? 0f : _restSeconds + dt;
        for (var foot = 0; foot < 2; foot++)
        {
            _kickRestSeconds[foot] = _legParts[foot].Command is not null ? 0f : _kickRestSeconds[foot] + dt;
        }

        var walking = _restSeconds < _tuning.Footwork.HoldSettleSeconds;
        var leadFree = walking || _kickRestSeconds[Footwork.Lead] < _tuning.Footwork.HoldSettleSeconds;
        var rearFree = walking || _kickRestSeconds[Footwork.Rear] < _tuning.Footwork.HoldSettleSeconds;
        // 腰から打つ体: わざと前へ運んだ腰（体重移動 HipShift）は、足の置き直しの基準から外す（運んだ腰を足が追って踏み出し、また腰が前へ…と流れないように）。
        // 倒れかけ（捕捉点が足の外）の判断は重心のまま（下の Com）。
        var planned = pelvis.Position - HipShift;
        var input = new FootworkInput(_facingYaw, new Vector2(planned.X, planned.Z), new Vector2(pelvis.LinearVelocity.X, pelvis.LinearVelocity.Z),
            omega, new Vector2(intent.X, intent.Z), twist, weight, legLength,
            lead.ReachRatio > 0.995f, _legParts[Footwork.Rear].ReachRatio > 0.995f, BallOnGround(lead), BallOnGround(_legParts[Footwork.Rear]), MathF.Max(0.3f * legLength, reach),
            LeadFree: leadFree, RearFree: rearFree,
            LegHeld: _legParts[0].Command is { IsKneeControl: true } || _legParts[1].Command is { IsKneeControl: true }, Travel: _travelCommanded);
        if (_tuning.SupportFromGround)
        {
            // 支えが床から出る体では、倒れていくのは上体の傾きを含む全身の重心: 捕捉点を重心から出す（Fighter.Support.cs）。
            var com = CenterOfMass;
            var comVelocity = CenterOfMassVelocity;
            input = input with { Com = new Vector2(com.X, com.Z), ComVelocity = new Vector2(comVelocity.X, comVelocity.Z), ComAcceleration = IntendedAcceleration(intent, comVelocity) };
        }

        if (_tuning.LoadGait && UsesJointDrive && _rearFootwork is null && MeasureFootLoads() is { } loads)
        {
            input = input with { LeadLoadShare = loads.Lead, RearLoadShare = loads.Rear, UnloadedShare = _tuning.LoadGaitUnloadedShare };
        }

        var canShiftLoad = LegShortfall <= 1e-3f && lead.Command is null && _legParts[Footwork.Rear].Command is null;
        if (_cpg is not null)
        {
            UpdateCpgGait(input, dt);
        }
        else if (_rearFootwork is null)
        {
            _footwork.Update(input, dt, twistLimit, canShiftLoad);
        }
        else
        {
            UpdateQuadrupedGait(_rearFootwork, input, dt, twistLimit);
        }
    }

    /// <summary>
    /// 移動の指令が体に求める水平の加速度: 行きたい速さと今の重心の速さの差を、体が指令に付いていく遅れ（<see cref="FootworkTuning.BodyLag"/>）で割り、
    /// 体を運ぶ加速度の上限（<see cref="FighterTuning.MaxMoveAccel"/>）で切る。動き出す前に床反力の作用点を加速する向きと逆へ移す（荷重を抜く）ための見込みで、
    /// 体が実際に出す加速度（足が先に動いてから体が付いていくので、出だしは 0）ではない。
    /// </summary>
    private Vector2 IntendedAcceleration(Vector3 intent, Vector3 comVelocity)
    {
        var accel = new Vector2(intent.X - comVelocity.X, intent.Z - comVelocity.Z) / MathF.Max(1e-3f, _tuning.Footwork.BodyLag);
        var limit = _tuning.MaxMoveAccel;
        return accel.Length() > limit ? accel * (limit / accel.Length()) : accel;
    }

    /// <summary>足の母指球の実際の位置（水平面）。</summary>
    private Vector2 BallOnGround(Leg leg)
    {
        var pointed = leg.Coxa.HasValue && !_detached.Contains(leg.Toe);
        var s = _world.GetState(pointed ? leg.Toe : leg.Heel);
        var contact = pointed ? TarsusTip(leg.Toe, FootGeometry.ToeHalf(HalfExtents.Foot, true)) : leg.BallOnHeel;
        var ball = s.Position + Vector3.Transform(contact, s.Orientation);
        return new Vector2(ball.X, ball.Z);
    }

    /// <param name="leg">股の位置を求める脚。</param>
    /// <param name="pelvis">骨盤の状態（基節の無い脚は、この位置と向きから股を出す）。</param>
    /// <param name="pelvisShift">骨盤を目標の位置にあるとして解くときの、実際の骨盤からのずれ。基節の脚の股は基節の実際の位置から出るので、同じだけ動かす
    /// （動かさないと、骨盤の高さの目標 <see cref="FighterTuning.HoverLegHeightTarget"/> が基節の脚（四足・多足）に効かない）。</param>
    private Vector3 LegPivot(Leg leg, BodyState pelvis, Vector3 pelvisShift = default)
    {
        if (leg.Coxa is int coxa)
        {
            var root = _world.GetState(coxa);
            return root.Position + pelvisShift + Vector3.Transform(leg.PivotOnCoxa, root.Orientation);
        }

        return pelvis.Position + Vector3.Transform(leg.PivotOnPelvis, pelvis.Orientation);
    }

    private void SetLegHipTarget(Leg leg, BodyState pelvis, Quaternion target)
    {
        if (leg.Coxa is int coxa)
        {
            var parent = _world.GetState(coxa).Orientation;
            target = Quaternion.Concatenate(Quaternion.Concatenate(target, pelvis.Orientation), Quaternion.Conjugate(parent));
        }

        _world.SetAngularServoTarget(leg.HipServo, target);
    }

    /// <summary>
    /// 体（骨盤）を動かす: 移動の指令に少し遅れて付いていき（足が先に踏み出し、体が後から動く）、両足の間の支えの点
    /// （体重のかけ方で前後へ寄る）へは弱く寄せる。足は体の捕捉点と移動の意図から置き場所を決めるので、体は足から離れない。
    /// </summary>
    /// <summary>
    /// 腰から打つ体の体重移動: 前へ打ち込む拳の度合い（<see cref="_wavePush"/> × 前へ打つ割合）だけ、腰の行き先を支えの中心から前へ運ぶ量 [m]（水平）。
    /// 足の運びはこの分を置き直しの基準から外す（足を踏み出さずに前足へ乗る）。
    /// </summary>
    private Vector3 HipShift => UsesHipDrive ? new BodyFrame(Vector3.Zero, _facingYaw).Forward * (_tuning.HipShiftDistance * _wavePush * ForwardPunchShare) : Vector3.Zero;

    private void ApplyBodyOverFeet(in FighterCommand command, float scale, float dt)
    {
        var t = _tuning.Footwork;
        var pelvis = _world.GetState(Parts.Pelvis);
        _laggedMove = Vector3.Lerp(_laggedMove, command.ClampedMove, 1f - MathF.Exp(-dt / MathF.Max(1e-3f, t.BodyLag)));
        // 腰から前へ折る（ヒップヒンジ）ほど、お尻を後ろへ引く: 頭が足の上から前へ出ない（前へ出た頭は、振り抜かれるフックの軌道に入る）。
        var back = new BodyFrame(Vector3.Zero, _facingYaw).Forward * (-_restTorso * MathF.Sin(_hinge) * _tuning.HipsBackShare);
        // 蹴って浮いた足は支持点に数えない。片足の外へ重心が逃げれば反作用・脚の損傷で崩れる。
        var leadKick = _legParts[0].Command is not null;
        var rearKick = _legParts[1].Command is not null;
        var support = leadKick != rearKick ? new Vector2(_footwork.Pose(leadKick ? 1 : 0).Ball.X, _footwork.Pose(leadKick ? 1 : 0).Ball.Z) : _footwork.SupportCenter;
        if (_tuning.LoadGait && _rearFootwork is null && (_footwork.Swinging >= 0 || _footwork.WaitingFoot >= 0))
        {
            // 足の荷重を感じて運ぶ: 踏み出したい足には体重を乗せない。待っている間は、重心を着いているもう一方の足の上へ寄せて荷重を抜く。
            // 踏み出している間は、重心を着いている足と着地点の中間へ寄せる（着地点の側へ倒れ込み、降りた足が受け止める。支える足の上へ引き戻さない）。
            var planted = 1 - (_footwork.Swinging >= 0 ? _footwork.Swinging : _footwork.WaitingFoot);
            support = new Vector2(_footwork.Pose(planted).Ball.X, _footwork.Pose(planted).Ball.Z);
            if (_footwork.Swinging >= 0)
            {
                support = Vector2.Lerp(support, _footwork.SwingTarget, 0.5f);
            }
        }
        // 腰から打つ体の体重移動: 前へ打ち込む拳の度合い（_wavePush）だけ、腰の行き先を支えの中心から前へ運ぶ（脚で床を蹴る代わりに腰から）。
        // 置き換えた脚のバネの踏み込みと同じく、前へ打つ割合（ForwardPunchShare）を掛ける。
        var shift = HipShift;
        if (_rearFootwork is not null)
        {
            support = MultiLegSupport(new Vector2(pelvis.Position.X, pelvis.Position.Z));
        }
        var toSupport = support + new Vector2(back.X + shift.X, back.Z + shift.Z) - new Vector2(pelvis.Position.X, pelvis.Position.Z);
        _centerIntegral = (_centerIntegral * MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.BalanceIntegralSeconds))) + (toSupport * dt);
        var centering = (toSupport * t.Centering) + (_centerIntegral * (_tuning.BalanceKi * t.Centering));
        if (centering.Length() > t.MaxCentering)
        {
            centering *= t.MaxCentering / centering.Length();
        }

        // 足の荷重を感じて運ぶ: 踏み出したい足の荷重を抜く間は、歩く成分で重心を押さない（支える足の上へ重心を移すのが先。押すと荷重が抜けずに止まった）。
        var walkVelocity = _laggedMove * (_tuning.WalkSpeed * LegsVigor * (_tuning.LoadGait && _footwork.WaitingFoot >= 0 ? Math.Clamp(_tuning.LoadGaitWaitingWalkShare, 0f, 1f) : 1f));
        var desired = walkVelocity + new Vector3(centering.X, 0f, centering.Y);
        // 体は足より先へは行けない: 支えの点から離れるほど、離れる向きの速さを抑える（足が追いつくのを待つ）。
        var away = -toSupport;
        var distance = away.Length();
        var legLength = LegIk.MaxLength(_legParts[0].ThighToKnee, _legParts[0].ShinLength);
        var slack = t.Tether * legLength;
        DiagTetherDistance = slack > 0f ? distance / slack : 0f;
        DiagTetherCut = 0f;
        if (distance > 1e-6f)
        {
            var direction = new Vector3(away.X, 0f, away.Y) / distance;
            var outward = Vector3.Dot(desired, direction);
            var allowed = outward * Math.Clamp(1f - ((distance - slack) / slack), 0f, 1f);
            if (outward > allowed)
            {
                DiagTetherCut = outward > 1e-6f ? (outward - allowed) / outward : 0f;
                desired -= direction * (outward - allowed);
            }
        }

        if (_tuning.SupportFromGround)
        {
            desired = KeepCaptureOverFeet(desired);
        }

        var maxAccel = UsesHipDrive ? MathF.Max(_tuning.MaxMoveAccel, _tuning.HipDriveAccel) : _tuning.MaxMoveAccel;
        var accel = GlideBrake(FighterMath.MoveAccel(pelvis.LinearVelocity, desired, _tuning.MoveGain, maxAccel), pelvis.LinearVelocity, desired);
        DiagLocomotionAccel = accel.Length();
        DiagLocomotionDesired = new Vector2(desired.X, desired.Z).Length();
        if (CanPushThroughFeet())
        {
            // 足の荷重を感じて運ぶ: 骨盤へ外から掛けず、足が床を押す反力（水平成分）として出す（ApplyLegGravityTorque）。
            _footPush = accel * (SupportedMass * scale);
        }
        else
        {
            ApplyLocomotion(accel * (SupportedMass * scale), dt);
        }

        TrackSpeed(pelvis.LinearVelocity, dt);
    }

    /// <summary>足の置き方 <paramref name="pose"/> の足首の位置と、かかと側の足の姿勢（ワールド）。</summary>
    private static (Vector3 Ankle, Quaternion Foot) AnkleTarget(Leg leg, FootPose pose, float groundY)
    {
        // 母指球を軸にかかとを浮かせ（X 軸回りにつま先側へ）、つま先の向きへ回す。
        var foot = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, leg.Coxa.HasValue ? 0f : pose.HeelRaise),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, pose.Yaw));
        var ball = new Vector3(pose.Ball.X, groundY + pose.Ball.Y + 0.00282f, pose.Ball.Z);
        return (ball + Vector3.Transform(leg.AnkleOnHeel - leg.BallOnHeel, foot), foot);
    }

    /// <summary>
    /// 着いている足に膝を <see cref="FootworkTuning.KneeBendDegrees"/> 曲げて届く、骨盤の地面からの高さの上限
    /// （構えで足を前後に開くほど低い）。踏み出している足は数えない。
    /// </summary>
    private float LegsAllowHeight(float groundY)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var allow = float.PositiveInfinity;
        for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
        {
            var (leg, pose) = StanceLeg(i);
            if (pose.Swinging || leg.Command is not null || (_rearFootwork is not null && _detached.Contains(leg.Heel)))
            {
                continue;
            }

            var (ankle, _) = AnkleTarget(leg, pose, groundY);
            var pivot = LegPivot(leg, pelvis);
            var horizontal = new Vector2(ankle.X - pivot.X, ankle.Z - pivot.Z).Length();
            var length = LegIk.Length(leg.ThighToKnee, leg.ShinLength, _tuning.Footwork.KneeBendDegrees * MathF.PI / 180f);
            var pivotY = ankle.Y + MathF.Sqrt(MathF.Max(1e-6f, (length * length) - (horizontal * horizontal)));
            allow = MathF.Min(allow, pivotY + (pelvis.Position.Y - pivot.Y) - groundY);
        }

        return allow;
    }

    /// <summary>
    /// ホバーの経路（足の運びの間にホバーが骨盤を支える体。関節駆動で補助 &gt; 0 の体と、関節駆動でない標準の体の両方）で脚の IK へ渡す骨盤の目標
    /// （<see cref="FighterTuning.HoverLegHeightTarget"/>）。0 なら null（今まで通り、脚は今の骨盤の位置を基準に曲がる）。
    /// 正の値は、骨盤の高さだけをホバー自身の目標（<see cref="_hoverHeight"/>）へ寄せる（水平は今の位置）。脚が立つ高さを保つ役を持つ。
    /// <see cref="_hoverHeight"/> は <c>ApplyHover</c> が呼ばれる歩（接地している間）に更新され、足の運びは接地を含むので、古い値は使わない。
    /// </summary>
    private Vector3? HoverLegPelvisTarget(float groundY)
    {
        var share = MathF.Min(1f, _tuning.HoverLegHeightTarget);
        if (share <= 0f)
        {
            return null;
        }

        var pelvis = PelvisPosition;
        return pelvis with { Y = Lerp(pelvis.Y, groundY + _hoverHeight, share) };
    }

    /// <summary>
    /// 脚の IK: 足の置き方から股・膝・足首・つま先のサーボの目標を決める。骨盤は今の位置と、目標の姿勢にあるとして解く
    /// （今の姿勢から解くと、傾いた骨盤を脚が支え直さず、骨盤が 45° 傾いた）。高さのずれは骨盤の高さの制御が積分で打ち消す。
    /// </summary>
    private void ApplyLegs(float groundY, float dt, Vector3? pelvisTarget = null, Vector3 ankleAdjustment = default)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var actualPelvisPosition = pelvis.Position;
        pelvis = pelvis with { Orientation = _pelvisTarget, Position = pelvisTarget ?? pelvis.Position };

        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var stance = JointStanceContacts();
        for (var i = 0; i < _legParts.Length + _rearLegs.Length; i++)
        {
            var (leg, pose) = StanceLeg(i);
            leg.DriveForce = Vector3.Zero;
            if ((_rearFootwork is not null && _detached.Contains(leg.Heel)) || !_world.HasConstraint(leg.HipServo))
            {
                continue;
            }

            if (leg.KneeDriven && leg.Command is not { IsKneeControl: true })
            {
                // 膝の制御が終わった: 前の目標（膝の点）から足首の目標の速さを出さない。
                leg.KneeDriven = false;
                leg.HasTarget = false;
            }

            var (ankle, foot) = AnkleTarget(leg, pose, groundY);
            var kick = leg.Command;
            if (kick is not null && !UsesJointDrive)
            {
                BudgetKickLegServos(leg, dt);
            }

            if (kick is { IsKneeControl: true } kneeControl)
            {
                ApplyKneeControl(leg, kneeControl, pelvis, dt);
                continue;
            }

            var (point, pointTarget) = (leg.AnkleOnHeel, ankle);
            if (kick is { } requested)
            {
                (ankle, foot, point, pointTarget) = RequestedFoot(leg, requested);
            }
            // 足の荷重を感じて運ぶ: 踏み出す足は、実際の骨盤を基準に IK を解く（ホバーの目標の高さを基準にすると、骨盤が目標より沈んだぶん、計画した上げ幅が
            // 床へ押し付けられて足が上がらず、すり足になる。立つ足は目標の高さを基準に、体の高さを保つ）。
            var usesActualPelvis = _tuning.LoadGait && pose.Swinging && kick is null;
            var pivot = LegPivot(leg, usesActualPelvis ? pelvis with { Position = actualPelvisPosition } : pelvis,
                usesActualPelvis ? Vector3.Zero : pelvis.Position - actualPelvisPosition);
            var toes = kick?.KneeTargetLocal is { } kneeGoal ? Frame.LocalToWorld(kneeGoal) - pivot : new Vector3(MathF.Sin(pose.Yaw), 0f, MathF.Cos(pose.Yaw));
            if (_rearFootwork is not null && kick is null)
            {
                var outward = Frame.Rotate(leg.AigisLeft ? -Vector3.UnitX : Vector3.UnitX);
                toes = (toes * KneeForwardBias(i)) + outward;
            }
            var (thigh, knee, reach) = LegIk.Solve(Vector3.Transform(ankle - pivot, inverse), leg.ThighToKnee, leg.ShinLength, Vector3.Transform(toes, inverse));
            leg.ReachRatio = reach;
            var hipTarget = thigh;
            var frontIndex = i < _legParts.Length ? i : -1;
            var planted = !pose.Swinging && kick is null && frontIndex >= 0 && (stance & (1 << frontIndex)) != 0;
            if (planted)
            {
                // The planted thigh provides the angular reference for holding the pelvis.
                var thighOrientation = _world.GetState(leg.Thigh).Orientation;
                var balanceTarget = Quaternion.Concatenate(thighOrientation, inverse);
                hipTarget = Quaternion.Slerp(thigh, balanceTarget, _tuning.JointStanceHipShare);
            }

            SetLegHipTarget(leg, pelvis, hipTarget);
            SetTwistTarget(leg.KneeServo, knee);
            var shin = Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitX, knee), hipTarget), pelvis.Orientation);
            var anklePitch = LegIk.AnklePitch(shin, foot);
            if (planted && ankleAdjustment != Vector3.Zero)
            {
                var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, pose.Yaw));
                const float swingLimit = HumanoidRagdoll.AnkleSwingLimitDegrees * MathF.PI / 180f;
                // Feedback may reduce an already unreachable IK target, but must not drive it farther past the stop.
                anklePitch = Math.Clamp(anklePitch + Vector3.Dot(ankleAdjustment, forward),
                    MathF.Min(-swingLimit, anklePitch), MathF.Max(swingLimit, anklePitch));
            }

            leg.AnkleTarget = anklePitch;
            SetTwistTarget(leg.AnkleServo, leg.AnkleTarget);
            SetTwistTarget(leg.ToeServo, kick is null && leg.Coxa is null ? -pose.HeelRaise : 0f);
            if (UsesGroundSupport && (!UsesJointDrive || stance != 0))
            {
                DriveFoot(leg, pointTarget, pose.Swinging || kick is not null, pelvisId: Parts.Pelvis, dt,
                    strength: frontIndex >= 0 ? (UsesJointDrive ? AssistOf(_tuning.JointAssistFoot) : 1f) : RearLegStrength(leg) * ControlScale, point: point);
            }
        }
    }

    /// <summary>
    /// 足の点の目標（<see cref="LegCommand.Point"/>）から、IK の足首の目標・足の向き（世界）と、PD 力で引く点（かかと側の足のローカル）とその目標（世界）。
    /// 足首の目標はかかと（など）の目標から、目標の足の向きで足首までの差を戻した所: 足がその向きなら選んだ点が目標に来る。
    /// </summary>
    private (Vector3 Ankle, Quaternion Foot, Vector3 Point, Vector3 PointTarget) RequestedFoot(Leg leg, in LegCommand requested)
    {
        var foot = Quaternion.Concatenate(requested.Orientation ?? Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        var target = Frame.LocalToWorld(requested.TargetLocal);
        var point = requested.Point == FootPoint.Heel ? leg.HeelOnHeel : leg.AnkleOnHeel;
        return (target + Vector3.Transform(leg.AnkleOnHeel - point, foot), foot, point, target);
    }

    /// <summary>
    /// 膝の制御（蹴り）: 膝の点を目標へ PD 力で引き（反作用は骨盤）、股のサーボの目標を「立った形の腿の向き → 股から膝への向き」へ振る回転 ×
    /// 腿の軸まわりのねじり、膝のサーボの目標を膝の曲げにする。ねじり・曲げがフリー（null）なら今の値を目標にして、バネが効かない（ダンパだけ）。
    /// 足首は引かない（すねの先は膝の曲げと慣性で振られる）。足の曲げの目標だけは足の向きの指令に従う。
    /// </summary>
    private void ApplyKneeControl(Leg leg, LegCommand command, BodyState pelvis, float dt)
    {
        var t = _tuning.Footwork;
        var pivot = LegPivot(leg, pelvis);
        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var thigh = _world.GetState(leg.Thigh);
        var shin = _world.GetState(leg.Shin);
        var kneeNow = thigh.Position + Vector3.Transform(leg.KneeOnThigh, thigh.Orientation);
        var thighLength = leg.ThighToKnee.Length();

        // 目標の膝は股から腿の長さの球面の上へ（腿は縮まないので、半径方向の目標は引っ張り合いになるだけ）。
        var toGoal = Frame.LocalToWorld(command.KneeLocal!.Value) - pivot;
        var restDirection = Vector3.Transform(Vector3.Normalize(leg.ThighToKnee), pelvis.Orientation);
        var axis = toGoal.LengthSquared() > 1e-8f ? Vector3.Normalize(toGoal) : restDirection;
        var goal = pivot + (axis * thighLength);
        var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        var reference = LegKnee.BendNormalRef(axis, forward);

        // ねじり: 与えられた角、フリーなら今の腿の向きのねじり（その角を目標にするのでねじりのバネは効かない）。
        var twist = command.KneeTwist ?? ThighTwistAbout(thigh.Orientation, axis, forward);
        var normal = Vector3.Transform(reference, Quaternion.CreateFromAxisAngle(axis, twist));
        var swing = Quaternion.Concatenate(Quaternion.Conjugate(LegIk.Basis(Vector3.Normalize(leg.ThighToKnee), Vector3.UnitZ)),
            LegIk.Basis(Vector3.Transform(axis, inverse), Vector3.Transform(-normal, inverse)));
        SetLegHipTarget(leg, pelvis, swing);

        var bend = command.KneeBend ?? KneeAngle(thigh.Orientation, shin.Orientation);
        bend = Math.Clamp(bend, 0f, LegIk.MaxKnee);
        SetTwistTarget(leg.KneeServo, bend);
        leg.ReachRatio = 0f;

        // 足首の曲げはすねに対する角（Orientation の X 軸まわりの角。正でつま先が下がる）。蹴りのすねは水平に近くなるので、世界の向きでは決めない。
        var orientation = command.Orientation ?? Quaternion.Identity;
        leg.AnkleTarget = LegKnee.Wrap(2f * MathF.Atan2(orientation.X, orientation.W));
        SetTwistTarget(leg.AnkleServo, leg.AnkleTarget);
        SetTwistTarget(leg.ToeServo, 0f);
        if (UsesJointDrive)
        {
            return;
        }

        var velocity = thigh.LinearVelocity + Vector3.Cross(thigh.AngularVelocity, kneeNow - thigh.Position);
        var targetVelocity = leg.HasTarget && dt > 0f ? ClampLength((goal - leg.LastTarget) / dt, _tuning.MaxTargetSpeed) : Vector3.Zero;
        leg.LastTarget = goal;
        leg.HasTarget = true;
        leg.KneeDriven = true;
        leg.LastError = goal - kneeNow;
        var mass = _world.GetMass(leg.Thigh) + _world.GetMass(leg.Shin) + _world.GetMass(leg.Heel) + _world.GetMass(leg.Toe);
        var scale = LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg)) * Tone;
        var force = ClampLength(FighterMath.HandAccel(kneeNow, velocity, goal, targetVelocity, t.KneeKp, t.KneeKd) * mass,
            t.MaxFootForce * _tuning.TorqueScale / _tuning.Scale * scale * t.KickKneeForceGain);
        // 力は膝の点にかかる（腿の重心まわりのトルクにもなる）。反作用は骨盤へ（脚の筋肉が体と脚の間で出す力）。
        force = PayLegDrive(leg, leg.Thigh, velocity, force, dt); // 脚の筋肉の仕事はその脚の蓄えから
        if (Attached(leg.Thigh, Parts.Pelvis)) // 作用と反作用は対で（片方だけが外れていたら、どちらにも掛けない）
        {
            _world.ApplyLinearImpulse(leg.Thigh, force * dt);
            _world.ApplyAngularImpulse(leg.Thigh, Vector3.Cross(kneeNow - thigh.Position, force) * dt);
            _world.ApplyLinearImpulse(Parts.Pelvis, -force * dt);
        }
    }

    /// <summary>腿が軸 <paramref name="axis"/> のまわりにいまどれだけねじれているか（<see cref="LegKnee.TwistOf"/> の定義）。</summary>
    private static float ThighTwistAbout(Quaternion thigh, Vector3 axis, Vector3 forward)
    {
        var thighForward = Vector3.Transform(Vector3.UnitZ, thigh);
        var perpendicular = thighForward - (Vector3.Dot(thighForward, axis) * axis);
        return perpendicular.LengthSquared() < 1e-8f ? 0f : LegKnee.TwistOf(axis, forward, -perpendicular);
    }

    /// <summary>膝の曲げ [rad]（腿に対するすねの X 軸まわりの角度）。</summary>
    private static float KneeAngle(Quaternion thigh, Quaternion shin)
    {
        var relative = Quaternion.Concatenate(shin, Quaternion.Conjugate(thigh));
        return LegKnee.Wrap(2f * MathF.Atan2(relative.X, relative.W));
    }

    /// <summary>蹴る脚の膝（腿の先）の位置。左右は本人の左右（Hand と同じ）。</summary>
    public Vector3 KneePosition(Hand leg)
    {
        var p = _legParts[(int)leg];
        var s = _world.GetState(p.Thigh);
        return s.Position + Vector3.Transform(p.KneeOnThigh, s.Orientation);
    }

    /// <summary>腿の体の番号（調べもの・テスト用）。</summary>
    internal int ThighBody(Hand leg) => _legParts[(int)leg].Thigh;

    /// <summary>すねの体の番号（調べもの用: 釣り合いの帳簿が脚の関節を通る力を足から順に数える）。</summary>
    internal int ShinBody(Hand leg) => _legParts[(int)leg].Shin;

    /// <summary>股の中心（腿が回る点）。</summary>
    public Vector3 HipPosition(Hand leg)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        return LegPivot(_legParts[(int)leg], pelvis);
    }

    /// <summary>膝の曲げ [rad]（0 = 伸びきり）。</summary>
    public float KneeBend(Hand leg)
    {
        var p = _legParts[(int)leg];
        return KneeAngle(_world.GetState(p.Thigh).Orientation, _world.GetState(p.Shin).Orientation);
    }

    /// <summary>腿の軸（股 → 膝）まわりのねじり [rad]（<see cref="LegCommand.KneeTwist"/> と同じ定義）。</summary>
    public float ThighTwist(Hand leg)
    {
        var axis = KneePosition(leg) - HipPosition(leg);
        var forward = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw));
        return axis.LengthSquared() < 1e-8f ? 0f : ThighTwistAbout(_world.GetState(_legParts[(int)leg].Thigh).Orientation, Vector3.Normalize(axis), forward);
    }

    /// <summary>体フレームでの脚の寸法と立った形の膝（<see cref="FighterSense.SelfLeg"/>。蹴りの経路を体の寸法から出すため）。</summary>
    public LegBody LegBodyOf(Hand leg)
    {
        var p = _legParts[(int)leg];
        var pelvis = _world.GetState(Parts.Pelvis);
        var hip = HipPosition(leg);
        var rest = hip + Vector3.Transform(p.ThighToKnee, pelvis.Orientation);
        return new LegBody(Frame.WorldToLocal(hip), Frame.WorldToLocal(rest), p.ThighToKnee.Length(), p.ShinLength,
            _rearFootwork is null || (!_detached.Contains(p.Heel) && !_legSevered[p.AigisLeft ? 0 : 1] && LegCondition(p.AigisLeft) > 0f),
            p.Coxa.HasValue ? p.BallOnHeel - p.AnkleOnHeel : Vector3.Zero);
    }

    /// <summary>
    /// 足首を目標へ PD 力で引く（手の拳と同じ）。サーボだけでは、すり足の足が床の摩擦に負けて置き場所まで運べない。
    /// 反作用は骨盤へ（脚の筋肉が体と足の間で出す力）。着いている足では目標がそこなので、足を床に留める力になる。
    /// </summary>
    private void DriveFoot(Leg leg, Vector3 ankleTarget, bool swinging, int pelvisId, float dt, float strength = 1f, Vector3? point = null)
    {
        var t = _tuning.Footwork;
        var heel = _world.GetState(leg.Heel);
        // 引く足の点（既定は足首。かかとの制御ならかかと: LegCommand.Point）。点が変わった歩は、前の点の目標から目標の速さを出さない。
        var onHeel = point ?? leg.AnkleOnHeel;
        if (onHeel != leg.DrivenPoint)
        {
            leg.HasTarget = false;
            leg.DrivenPoint = onHeel;
        }

        var ankle = heel.Position + Vector3.Transform(onHeel, heel.Orientation);
        var velocity = heel.LinearVelocity + Vector3.Cross(heel.AngularVelocity, ankle - heel.Position);
        var targetVelocity = leg.HasTarget && dt > 0f ? ClampLength((ankleTarget - leg.LastTarget) / dt, _tuning.MaxTargetSpeed) : Vector3.Zero;
        leg.LastTarget = ankleTarget;
        leg.HasTarget = true;
        leg.LastError = ankleTarget - ankle;
        var mass = _world.GetMass(leg.Heel) + _world.GetMass(leg.Toe) + _world.GetMass(leg.Shin);
        var kickScale = leg.Command is null ? 1f : LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg)) * Tone;
        var force = ClampLength(FighterMath.HandAccel(ankle, velocity, ankleTarget, targetVelocity, t.FootKp, t.FootKd) * mass,
            t.MaxFootForce * _tuning.TorqueScale / _tuning.Scale * kickScale * strength * (leg.Command is null ? 1f : t.KickFootForceGain));
        if (!swinging)
        {
            // 着いている足は床から持ち上げない（上向きに引くと、その反作用で骨盤が下へ引かれ、体が目標より沈んでいた）。
            force.Y = MathF.Min(0f, force.Y);
        }

        if (leg.Command is not null)
        {
            // 蹴り・踏み下ろしで足を引く仕事は、その脚の蓄えから払う（歩く足を床に留める力は歩く費用 WalkCost で数える）。
            force = PayLegDrive(leg, leg.Heel, velocity, force, dt);
        }
        if (Attached(leg.Heel, pelvisId)) // 作用と反作用は対で
        {
            leg.DriveForce = force;
            _world.ApplyLinearImpulse(leg.Heel, force * dt);
            _world.ApplyLinearImpulse(pelvisId, -force * dt);
        }
    }

    internal Vector3 DistalKickDrive(Hand side, int body)
    {
        var leg = _legParts[(int)side];
        if (!Build.FourLegged || body != leg.Toe || leg.Command is null || _detached.Contains(body))
        {
            return Vector3.Zero;
        }

        var axis = Vector3.Transform(-Vector3.UnitY, _world.GetState(body).Orientation);
        return axis * MathF.Max(0f, Vector3.Dot(leg.DriveForce, axis));
    }

    private void ApplyHover(in FighterCommand command, float height, float scale, bool footwork, float legsAllow, float dt)
    {
        var walking = !footwork;
        var bob = walking ? MathF.Sin(_gaitPhase * 2f) * 0.04f * _standHeight * Math.Clamp(_smoothedSpeed / _tuning.WalkSpeed, 0f, 1f) : 0f;
        var hoverScale = State != FighterState.Standing ? scale * Lerp(0.5f, 1f, Math.Clamp(Uprightness, 0f, 1f)) : scale;
        // 立つ高さ: 頭を下げればダッキング（膝と股を曲げて腰から沈む。脚の曲げは足の IK、起き上がり中は ApplyGait が同じ _crouch から決める）。
        // 足の運びの間は、着いた足に膝を少し曲げて届く高さを上限にする（伸びきった脚で足が浮かないように）。
        var stand = StandTargetHeight;
        var target = (float.IsFinite(legsAllow) ? MathF.Min(stand, MathF.Max(0.85f * stand, legsAllow)) : stand) + (_standHeight * _tuning.StandHeightRatio * _crouch); // 沈みは無傷の立つ高さに対する割合（頭を下げた長さ）
        // 意識が薄れて張りが抜けると、脚は体重を支えても伸ばしきれず膝が折れて腰が落ちる（張りが FaintTone で FaintSag だけ、
        // それより抜けると膝立ち・座り込み・床へ）。倒れた後は、意識が戻るのに合わせてゆっくり腰を上げる（Rise）。
        target = MathF.Max(0f, target - (stand * (1f - _rise)));
        _hoverHeight = target;
        var pelvis = _world.GetState(Parts.Pelvis);
        // 足の運びの間は、脚が床と体の間でどれだけ重さを受け持つかが姿勢で変わり、骨盤が目標から数 cm ずれたまま止まる
        // （体全体を浮かせると上へ、上体だけだと下へ）。そのずれを積分して打ち消す（上限は重力の 3 割）。
        var error = target + bob - height;
        // 体を支える力が弱い（打たれて力が落ちた・脚が削られた）間は積分しない。弱い間に溜めると、力が戻ったときに体が跳ねる。
        _hoverIntegral = walking ? 0f : Math.Clamp(_hoverIntegral + (HoverKi * error * dt * Math.Clamp(hoverScale, 0f, 1f)), -0.3f * -_world.Gravity.Y, 0.3f * -_world.Gravity.Y);
        // 体重を支える力は、張りが FaintTone より抜けると減っていき、0 で無くなる（崩れ落ちる）。張りが残っている間は支える（腰が落ちるだけ）。
        var support = -_world.Gravity.Y * Math.Clamp(Tone / MathF.Max(1e-3f, _tuning.FaintTone), 0f, 1f) * _tuning.HoverGravityShare;
        // 目標が今の腰よりずっと低い（膝を折って腰を落とす）間は、脚が力を抜いて重力に任せ、股・腹が腰を引き下げる。
        // 立っている間だけ（倒れて起き上がる途中の腰は従来どおり）。目標へ近づくほど（error が 0 へ戻るほど）ブレーキが戻って止まる。
        var release = State == FighterState.Standing
            ? Math.Clamp((-error - _tuning.DropReleaseDeadband) / MathF.Max(1e-4f, _tuning.DropReleaseDepth), 0f, 1f)
            : 0f;
        // 足の運びの間は脚が床に立っていて、脚の重さは床が支える。浮かせるのは上体（骨盤から上）だけ。
        var lifted = walking ? SupportedMass : SupportedMass - SupportedLegMass;
        // 背負った相手の重さ（CarriedLoad、脚で感じる）も先に足して支える（重さを感じて脚に力を込める）。張りの分だけ。
        var carried = CarriedLoad / MathF.Max(1e-3f, lifted) * Math.Clamp(Tone / MathF.Max(1e-3f, _tuning.FaintTone), 0f, 1f);
        // 脚が押し上げられる上限: 体重の LegLiftCapacity 倍 × 脚の力（脚の重さは床が支えるので、上体へ出せる加速度に直す）。
        var capacity = MathF.Max(_tuning.MaxHoverAccel,
            ((_tuning.LegLiftCapacity * SupportedMass) - (walking ? 0f : SupportedLegMass)) * -_world.Gravity.Y / MathF.Max(1e-3f, lifted) * MathF.Max(0f, scale));
        var accel = FighterMath.HoverAccel(support + carried + (_hoverIntegral * MathF.Max(0f, hoverScale)), error,
            pelvis.LinearVelocity.Y, _tuning.HoverKp, _tuning.HoverKd, MathF.Max(1e-3f, capacity), hoverScale,
            release, _tuning.DropBrakeKeep, _tuning.DropPull);
        var lift = new Vector3(0f, accel * lifted * dt, 0f);
        ApplySharedImpulse(lift);
        RecordSupportForce(lift);
    }

    /// <summary>
    /// 体の軸の向き: 向き（相手へロックオン）＋ 両手の位置からのひねり（前に出た手・横切る手の側の肩が前へ）
    /// ＋ 頭の位置からの前傾・横傾き。腰は胸のひねりの一部だけ回る。
    /// </summary>
    private void ApplyFacingAndUpright(in FighterCommand command, float scale, float dt, bool grounded, float groundY)
    {
        if (command.FaceDirection.LengthSquared() > 1e-4f)
        {
            var desired = BodyFrame.YawOf(command.FaceDirection, _facingYaw);
            var maxStep = _tuning.TurnSpeedRadians * dt;
            _facingYaw += Math.Clamp(BodyFrame.DeltaAngle(_facingYaw, desired), -maxStep, maxStep);
        }

        var bias = !_tuning.SplitTorso && float.IsFinite(command.TwistBias) ? command.TwistBias : 0f;
        var maxTwist = PunchTwistLimit;
        var armTwist = PunchMechanics.TorsoTwist(command.Left.TargetLocal, command.Right.TargetLocal, ArmReach, maxTwist);
        // 腰がひねりの指令を先に受ける。胸の指令は筋の応答時間で追い、両部位は各自の PD で回る。
        var response = 1f - MathF.Exp(-dt / _tuning.ChestTwistResponseSeconds);
        _chestTwistBias = Lerp(_chestTwistBias, bias, response);
        var chestTwist = Math.Clamp(armTwist + _chestTwistBias, -maxTwist, maxTwist);
        var pelvisTwist = Math.Clamp(armTwist + bias, -maxTwist, maxTwist) * _tuning.HipTwistShare;
        var abdomenRate = 0f;
        if (Parts.Abdomen is not null)
        {
            // 拳は手の位置差で回す。肘打ちでは拳を畳むので、その位置差の代わりに技の回旋指令を使う。
            // どちらも同じ腰→腹→胸の順で伝える。
            var hasElbowTwist = (command.Left.ElbowTarget is not null || command.Right.ElbowTarget is not null) && float.IsFinite(command.TwistBias);
            var twistTarget = hasElbowTwist ? Math.Clamp(command.TwistBias, -maxTwist, maxTwist) : armTwist;
            var previous = _abdomenTwist;
            var hipResponse = 1f - MathF.Exp(-dt / _tuning.WavePelvisSeconds);
            var abdomenResponse = 1f - MathF.Exp(-dt / _tuning.WaveAbdomenSeconds);
            var chestResponse = 1f - MathF.Exp(-dt / _tuning.WaveChestSeconds);
            (_wavePelvisTwist, _abdomenTwist, _splitChestTwist) = AdvanceTorsoChain(
                twistTarget, _wavePelvisTwist, previous, _splitChestTwist, hipResponse, abdomenResponse, chestResponse);
            pelvisTwist = _wavePelvisTwist * _tuning.HipTwistShare;
            chestTwist = _splitChestTwist;
            abdomenRate = (_abdomenTwist - previous) / MathF.Max(1e-4f, dt);
        }

        var rateLimit = _tuning.TrunkTwistMaxRate;
        var smoothing = Math.Clamp(_tuning.TargetVelocitySmoothing * dt, 0f, 1f);
        var step = MathF.Max(1e-4f, dt);
        _twistRate = Lerp(_twistRate, Math.Clamp((chestTwist - _twist) / step, -rateLimit, rateLimit), smoothing);
        var pelvisLimit = rateLimit * _tuning.HipTwistShare;
        _pelvisTwistRate = Lerp(_pelvisTwistRate, Math.Clamp((pelvisTwist - _pelvisTwist) / step, -pelvisLimit, pelvisLimit), smoothing);
        _twist = chestTwist;
        _pelvisTwist = pelvisTwist;
        var torsoLength = MathF.Max(0.141f, HeadPosition.Y - PelvisPosition.Y);
        var head = command.HeadOffset;
        // 釣り合いの傾き: 体の加速度（移動の指令からの見込み ＋ 支えの外へ出た捕捉点を戻す分）と重力を合わせた向きへ傾ける（Fighter.Balance.cs）。
        var balance = BalanceLean(command, groundY, dt);
        // 腰の沈みで届かない分の頭の下げは、股から上体を前へ折って（ヒップヒンジ）下げる。首だけ・背中を丸めるだけでは沈まない。
        // 脚のバネが空いて腰が伸び上がる分（StepSinkShare）は頭の指令ではないので、頭を下げる量に数えない（数えると、ステップの後に頭の高さを保とうと
        // 上体を 20° 前へ折り、バネが貯まるまで 1 秒折ったままだった。2026-11-27）。
        var hipDrop = -_headCrouch * _standHeight * _tuning.StandHeightRatio;
        var rest = MathF.Max(0f, -head.Y - hipDrop);
        var hinge = MathF.Min(_tuning.MaxHingeRadians, MathF.Acos(Math.Clamp(1f - (rest / _restTorso), -1f, 1f)));
        _hinge = hinge;
        var restPitch = Build.FourLegged ? 0.13f : 0f;
        var pitch = Math.Clamp(restPitch + balance.Pitch + MathF.Atan2(head.Z, torsoLength), -_tuning.MaxLeanRadians, _tuning.MaxLeanRadians) + hinge;
        if (UsesHipDrive)
        {
            pitch = MathF.Min(pitch, _tuning.MaxTrunkPitchRadians); // 関節の筋で追う胸は目標まで届くので、前傾を倒れる線の手前で頭打ちに
        }
        var roll = Math.Clamp(balance.Roll + MathF.Atan2(-head.X, torsoLength), -_tuning.MaxLeanRadians, _tuning.MaxLeanRadians); // 頭を右（−X）へ → 右へ傾く
        // 姿勢 = 向き（ヨー）×（向きの座標系での）傾き × 胴自身のひねり。傾きは向きの座標系で与えるので、
        // ひねっていても「前へ出した頭」は前傾のまま。傾きは主に胸、腰はその一部（脚の付け根が後ろへ振れないように）。
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw);
        Quaternion Upright(float twist, float leanShare, float pitchAngle)
        {
            var lean = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll * leanShare), Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitchAngle));
            return Quaternion.Concatenate(Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, twist), lean), facing);
        }

        // 後ろへ反らす（スウェー）ときは、腰から上体ごと後ろへ倒す（首だけで反らない）。前へ倒すときの腰は一部だけ
        // （脚の付け根が後ろへ振れないように。前へ深く折るのはヒップヒンジ）。
        // 頭を後ろへ引いた分（後ろへ歩くときの傾き・ヒップヒンジは含めない）だけ、腰の受け持ちを増やす。
        var sway = Math.Clamp(MathF.Atan2(head.Z, torsoLength), -_tuning.MaxLeanRadians, 0f);
        _pelvisTarget = Upright(_pelvisTwist, 0.25f, (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway));
        var chestTarget = Upright(_twist, 1f, pitch);
        if (Build.FourLegged)
        {
            // The welded sections share an orientation target instead of twisting against each other.
            var thoraxRate = _tuning.TrunkTwistFeedForward * _twistRate;
            _pelvisTarget = chestTarget;
            var assist = UsesJointDrive ? (grounded && UsesGroundSupport ? AssistOf(_tuning.JointAssistUpright) : 0f) : 1f;
            ApplyUprightImpulse(Parts.Pelvis, chestTarget, scale * assist, dt, thoraxRate);
            ApplyUprightImpulse(Parts.Chest, chestTarget, scale * assist * 0.9f, dt, thoraxRate);
            return;
        }
        if (UsesJointDrive)
        {
            if (grounded && UsesGroundSupport)
            {
                var assist = scale * AssistOf(_tuning.JointAssistUpright);
                ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, assist, dt, tiltOnly: true);
                ApplyUprightImpulse(Parts.Chest, chestTarget, assist * 0.9f, dt, tiltOnly: true);
            }

            if (Parts.Abdomen is { } middle && !_detached.Contains(middle) && !_detached.Contains(Parts.Pelvis))
            {
                var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
                var middleTarget = Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f));
                DriveRelativeTorso(Parts.Pelvis, middle, _pelvisTarget, middleTarget, abdomenRate - _pelvisTwistRate, scale, dt);
                DriveRelativeTorso(middle, Parts.Chest, middleTarget, chestTarget, _twistRate - abdomenRate, scale * 0.9f, dt);
            }
            else if (Parts.Abdomen is null && !_detached.Contains(Parts.Pelvis))
            {
                DriveRelativeTorso(Parts.Pelvis, Parts.Chest, _pelvisTarget, chestTarget, _twistRate - _pelvisTwistRate, scale * 0.9f, dt);
            }

            return;
        }

        if (UsesHipDrive && Parts.Abdomen is { } waist && !_detached.Contains(waist) && !_detached.Contains(Parts.Chest) && !_detached.Contains(Parts.Pelvis))
        {
            // 腰から打つ体: 外から回す・起こすのは骨盤だけ（脚と床の代わり。支えのモデルが床で出せる分へ直す）。
            // 腹・胸は骨盤 → 腹 → 胸の関節の筋のトルク（反作用つき）で追う: 胸の回旋・前傾は腰の動きから物理で伝わる。
            ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, scale, dt, _tuning.TrunkTwistFeedForward * _pelvisTwistRate);
            var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
            var middleTarget = Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f));
            DriveRelativeTorso(Parts.Pelvis, waist, _pelvisTarget, middleTarget, abdomenRate - _pelvisTwistRate, scale, dt);
            DriveRelativeTorso(waist, Parts.Chest, middleTarget, chestTarget, _twistRate - abdomenRate, scale * 0.9f, dt);
            ApplyBreathing(waist, Parts.Chest, dt);
            return;
        }

        var feedForward = _tuning.TrunkTwistFeedForward * _twistRate;
        ApplyUprightImpulse(Parts.Pelvis, _pelvisTarget, scale, dt, _tuning.TrunkTwistFeedForward * _pelvisTwistRate);
        if (Parts.Abdomen is { } abdomen && !_detached.Contains(abdomen))
        {
            var waistPitch = (0.25f * pitch) + ((_tuning.HipBackLeanShare - 0.25f) * sway);
            ApplyUprightImpulse(abdomen, Upright(_abdomenTwist, 0.6f, Lerp(waistPitch, pitch, 0.5f)), scale, dt,
                _tuning.TrunkTwistFeedForward * Math.Clamp(abdomenRate, -rateLimit, rateLimit));
        }

        ApplyUprightImpulse(Parts.Chest, chestTarget, scale * 0.9f, dt, feedForward);
    }

    // 各部位が一つ手前の指令を追う。関節の位置は物理で解く。
    private static (float Pelvis, float Abdomen, float Chest) AdvanceTorsoChain(
        float handTwist, float pelvis, float abdomen, float chest, float hipResponse, float abdomenResponse, float chestResponse)
        => (Lerp(pelvis, handTwist, hipResponse), Lerp(abdomen, pelvis, abdomenResponse), Lerp(chest, abdomen, chestResponse));

    private FighterCommand AdvanceHandWave(in FighterCommand command, float dt)
    {
        var left = command.Left.TargetLocal;
        var right = command.Right.TargetLocal;
        if (!FiniteLegTarget(left) || !FiniteLegTarget(right))
        {
            _wavePush = 0f;
            _waveYawPush = 0f;
            PunchForm = 0f;
            return command;
        }

        if (_tuning.AdaptivePunchForm)
        {
            // 肩の中央から前方への目標を腕長で正規化し、近い打ち抜き目標から奥の打ち抜き目標へ滑らかにつなぐ。
            const float compactReach = 1.15f;
            const float dynamicReach = 1.55f;
            var reach = MathF.Max(left.Z, right.Z) / MathF.Max(1e-4f, ArmReach);
            var u = Math.Clamp((reach - compactReach) / (dynamicReach - compactReach), 0f, 1f);
            PunchForm = u * u * (3f - 2f * u);
        }

        var dynamicTuning = FighterTuning.DynamicPunch;
        var previous = _waveHands ?? (left, right);
        var response = 1f - MathF.Exp(-dt / FormValue(_tuning.WaveHandSeconds, dynamicTuning.WaveHandSeconds));
        var following = (Left: Vector3.Lerp(previous.Left, left, response), Right: Vector3.Lerp(previous.Right, right, response));
        _waveHands = following;

        // 握りの目標が前へ逃げる量で脚のばねを解放する。実際に押せる力は接地とばね残量で決まる。
        var footReference = _waveFootReference ?? (left.Z, right.Z);
        var footResponse = 1f - MathF.Exp(-dt / FormValue(_tuning.WaveFootSeconds, dynamicTuning.WaveFootSeconds));
        _waveFootReference = (Lerp(footReference.Left, left.Z, footResponse), Lerp(footReference.Right, right.Z, footResponse));
        var leftError = MathF.Max(0f, left.Z - footReference.Left);
        var rightError = MathF.Max(0f, right.Z - footReference.Right);
        var travel = MathF.Max(1e-4f, ArmReach * FormValue(_tuning.WaveFootTravelShare, dynamicTuning.WaveFootTravelShare));
        _wavePush = Math.Clamp(MathF.Max(leftError, rightError) / travel, 0f, 1f);
        // +Y の回旋で右腰（−X）が前（+Z）、左腰（+X）が後ろへ動く。
        _waveYawPush = Math.Clamp((rightError - leftError) / travel, -1f, 1f);
        var retract = _waveYawPush * (1f - ForwardPunchShare);
        var leftTarget = RetractGuard(Hand.Left, following.Left, retract);
        var rightTarget = _tuning.AdaptivePunchForm ? RetractGuard(Hand.Right, following.Right, -retract) : following.Right;
        return command with
        {
            Left = command.Left with { TargetLocal = leftTarget },
            Right = command.Right with { TargetLocal = ProbeRightHandTarget?.Invoke(rightTarget) ?? rightTarget },
        };
    }

    private Vector3 RetractGuard(Hand hand, Vector3 target, float weight)
    {
        if (weight <= 0f || _tuning.CompactLeftRetractShare <= 0f)
        {
            return target;
        }

        var arm = _arms[(int)hand];
        var chest = _world.GetState(Parts.Chest);
        var restShoulder = arm.ShoulderOnChest - arm.ShoulderCenterOnChest;
        var offset = target - restShoulder - Vector3.UnitZ * (_tuning.CompactLeftRetractShare * ArmReach);
        var shoulderLocal = Frame.WorldToLocal(arm.ShoulderPosition(_world, Parts.Chest));
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -_facingYaw);
        var chestInFrame = Quaternion.Concatenate(chest.Orientation, facing);
        var shoulderTarget = shoulderLocal + Vector3.Transform(offset, chestInFrame);
        return Vector3.Lerp(target, shoulderTarget, weight);
    }

    private readonly Vector3[] _uprightIntegral = new Vector3[3];
    private Vector2 _centerIntegral;

    /// <summary>
    /// 体の軸を目標の向きへ起こす・回す PD（部位の角速度の力積）。傾き（前後・左右）は <see cref="FighterTuning.UprightKp"/> のバネ、鉛直軸まわり（ひねり）は
    /// 回旋筋のトルクから決めたバネ（<see cref="FighterTuning.TrunkRotatorTorque"/>）と、ひねりの目標の動く速さの先行 <paramref name="yawRate"/> [rad/s]。
    /// </summary>
    private void ApplyUprightImpulse(int body, Quaternion target, float scale, float dt, float yawRate = 0f, bool tiltOnly = false)
    {
        var s = _world.GetState(body);
        var error = FighterMath.RotationError(s.Orientation, target);
        // 釣り合いの PID（docs/GRAPPLING.md §9）: 漏れのある積分 I（時定数 BalanceIntegralSeconds）が、ずれたままの姿勢を
        // 遅れて押し戻す（戻りすぎて揺れ返す）。Ki = BalanceKi × Kp。BalanceKi = 0 で前の PD のまま。
        var slot = body == Parts.Pelvis ? 0 : body == Parts.Chest ? 1 : 2;
        _uprightIntegral[slot] = (_uprightIntegral[slot] * MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.BalanceIntegralSeconds))) + (error * dt);
        // 腰から打つ体の骨盤: ねじりの力積は骨盤から上の胴全体の慣性で効かせるので、減衰も胴全体の回り（慣性の重みの平均の角速度、UpperBodyAboutPelvis）で見る。
        var hipRoot = UsesHipDrive && body == Parts.Pelvis;
        // 関節の筋で上体を追う体（JointDrive）の骨盤の傾きの保ちも、骨盤が担ぐ上体（腹・胸・頭・腕）の慣性で効かせる: 傾きを起こす力は担ぐ重さに比例する筋の力で、
        // 骨盤自身の慣性（胸が 1.39 倍・骨盤が 0.88 倍になった基準の体では担ぐ物の 1/50 以下）に比例させると、頭を下げる守り（ダッキング）で上体の重さに負けて
        // 骨盤が目標より 8° 前へ傾き、胸が倒れる線（66°）を越えた（HybridMatch、BASE_BODY_PLAN §10.8。同じ頭を下げる指令を保つ 1 体で、胸の最大 61° → 50°、立っているだけの胸の傾き 13° → 4°）。
        var carried = hipRoot || (UsesJointDrive && tiltOnly && body == Parts.Pelvis);
        var upper = carried ? UpperBodyAboutPelvis(s) : (Inertia: _world.GetLocalInertiaDiagonal(body), Spin: s.AngularVelocity);
        // 傾き（前後・左右）の減衰だけを胴の回りで見る: 胸・頭は骨盤から 0.3〜0.5 m 離れているので、傾きの合成の慣性は骨盤自身の約 50 倍になり、骨盤だけの角速度で
        // 減衰すると 1 歩で回りを反転させて震えた。ひねり（鉛直軸）は骨盤自身の回りのまま: 打つときは腰が胸より先に回る（腰 → 腹 → 胸の波）ので、遅れて付いてくる
        // 胴の平均で減衰すると先に回る腰を止め、腰の強さが拳に乗らなくなった（腰の強い体と弱い体の右ストレートの差 210 対 152 J → 185 対 189 J、PunchWeightTests）。
        // ひねりの慣性の比は約 10 倍で、1 歩の減衰は回りを反転させない。
        var spin = new Vector3(upper.Spin.X, s.AngularVelocity.Y, upper.Spin.Z);
        // 傾きを起こすバネは脚と胴の筋が出す: 固さと上限に筋の材質の断面あたりの力（TissuePhysiology.MuscleStress、人は 1）を掛け、減衰は同じ減衰比（√倍）。
        // 腕の力（MaxHandForce・サーボ）は材質の分だけ強いのに体を立てて保つ筋だけ人のままだと、腕の反作用で胴が倒れる（2026-11-26、ガルヴァの筋 4 倍:
        // 胴を斬る鎌の振りが相手の腕で止まり、反作用で骨盤ごと 50° 横へ回って倒れた。ClawAimProbe.LongClawTorsoStrokeFall）。ひねりは下で回旋筋の力（TorqueScale）から。
        var muscle = _tuning.Tissue.MuscleStress;
        var accel = ((error * _tuning.UprightKp) + (_uprightIntegral[slot] * (_tuning.BalanceKi * _tuning.UprightKp))) * muscle - (spin * (_tuning.UprightKd * MathF.Sqrt(muscle)));
        // 鉛直軸まわり（ひねり）: 回旋筋のトルクから決めたバネ。Kp は可動域の端の誤差でちょうど最大のトルク、減衰比は傾きのバネと同じ。
        // 腰から打つ体の骨盤: 外からのねじりで骨盤から上の胴全体（関節でつながった腹・胸・頭・腕）を起こし・回すので、その合成の慣性で効かせる。
        // 腰の駆動も胴の筋: 胴の酸素が切れれば腰の回転（鉛直軸まわりのひねり）が遅れる（2026-11-22、スタミナの仕様）。立つための起こす力（傾き）は
        // 意識で決まり、疲れでは崩れない（脚を弱めて崩れ落ちた過去の失敗。docs/BOXING.md §2）。
        var yawVigor = hipRoot ? VigorOf(MuscleRegion.Trunk) : 1f;
        var inertia = upper.Inertia;
        var chestYawInertia = MathF.Max(1e-4f, hipRoot ? inertia.Y : _world.GetLocalInertiaDiagonal(Parts.Chest).Y);
        var trunkTorque = FormValue(_tuning.TrunkRotatorTorque, FighterTuning.DynamicPunch.TrunkRotatorTorque);
        var torque = body == Parts.Pelvis ? _tuning.PelvisRotatorTorque ?? trunkTorque : trunkTorque;
        var rotatorTorque = torque * _tuning.TorqueScale;
        var yawKp = rotatorTorque / (chestYawInertia * MathF.Max(1e-3f, PunchTwistLimit));
        var yawKd = _tuning.UprightKd / MathF.Sqrt(_tuning.UprightKp) * MathF.Sqrt(yawKp); // 2ζ√Kp（ζ = UprightKd / 2√UprightKp）
        if (hipRoot)
        {
            // 胴全体の慣性で効かせる減衰を骨盤自身の回りで見るので、1 歩で骨盤の回りを止めきる量（骨盤の慣性 ÷ (胴全体の慣性 × dt)）で頭打ち
            // （胴の関節の筋の減衰と同じ決まり。小さく軽い体ほど比が大きく、越えると骨盤がひねりの向きに 1 歩ごとに反転して震えた）。
            yawKd = MathF.Min(yawKd, _world.GetLocalInertiaDiagonal(body).Y / (MathF.Max(1e-4f, inertia.Y) * MathF.Max(1e-4f, dt)));
        }
        var yaw = (error.Y * yawKp) + (_uprightIntegral[slot].Y * (_tuning.BalanceKi * yawKp)) + ((yawRate - spin.Y) * yawKd);
        var yawLimit = rotatorTorque / MathF.Max(1e-4f, inertia.Y);
        accel = ClampLength(new Vector3(accel.X, 0f, accel.Z) * scale, _tuning.MaxUprightAccel * muscle) + new Vector3(0f, tiltOnly ? 0f : Math.Clamp(yaw * scale * yawVigor, -yawLimit, yawLimit), 0f);
        // 加速度を慣性で力積へ（PhysicsWorld.GetLocalInertiaDiagonal の推奨式）。
        var local = Vector3.Transform(accel, Quaternion.Conjugate(s.Orientation));
        var impulse = Vector3.Transform(local * inertia * dt, s.Orientation);
        if (tiltOnly)
        {
            impulse.Y = 0f;
        }

        if (hipRoot)
        {
            CountHipWork(impulse, s.AngularVelocity, dt);
        }

        BodyTorque(body, impulse);
        RecordSupportTorque(impulse);
    }

    /// <summary>
    /// 骨盤の中心まわりの、骨盤から上の体（脚・足を除く、付いている部位）の合成の慣性 [kg·m²]（骨盤のローカル軸。各部位の慣性は骨盤の軸に揃っているとみなす近似）と、
    /// 胴（骨盤・腹・胸・頭）の回る速さ [rad/s、ワールド]（各部位の角速度を、骨盤まわりの慣性で重みづけた平均 = 角運動量 ÷ 慣性。部位の並進の寄与・腕は除く近似）。
    /// 腰から打つ体で、骨盤へ外からかけるねじりの効き（慣性）と、その減衰が見る回り（速さ）を、それが起こし・回す胴全体に揃える（立つ近道。<see cref="FighterTuning.HipDrive"/>）。
    /// 関節の筋で追う体（JointDrive）の骨盤の傾きの保ちも、担ぐ上体の慣性で効かせるのにこれを使う（BASE_BODY_PLAN §10.8）。
    /// 減衰を骨盤だけの角速度で見ると、胴全体の慣性 ÷ 骨盤の慣性（約 50 倍）だけ 1 歩の減衰が強すぎて、骨盤が 1 歩ごとに向きを反転して震える
    /// （2026-11-27: 太さ 0.75 で ±39 rad/s・120 Hz。胴の関節の筋の上限がこの震えの減衰で埋まり、上体を起こす分が押し出されて胸が 30° 前へ垂れた）。
    /// </summary>
    private (Vector3 Inertia, Vector3 Spin) UpperBodyAboutPelvis(BodyState pelvis)
    {
        var inverse = Quaternion.Conjugate(pelvis.Orientation);
        var sum = Vector3.Zero;
        var momentum = Vector3.Zero;
        var trunk = Vector3.Zero;
        foreach (var id in _all)
        {
            if (_detached.Contains(id) || KindOf(id) is BodyPartKind.Coxa or BodyPartKind.Thigh or BodyPartKind.Shin or BodyPartKind.Foot or BodyPartKind.Toe)
            {
                continue;
            }

            var m = _world.GetMass(id);
            var state = _world.GetState(id);
            var r = Vector3.Transform(state.Position - pelvis.Position, inverse);
            var own = _world.GetLocalInertiaDiagonal(id);
            var about = own + (m * new Vector3((r.Y * r.Y) + (r.Z * r.Z), (r.X * r.X) + (r.Z * r.Z), (r.X * r.X) + (r.Y * r.Y)));
            sum += about;
            if (id == Parts.Pelvis || id == Parts.Abdomen || id == Parts.Chest || id == Parts.Head)
            {
                // 回りの平均は胴（骨盤・腹・胸・頭）だけで取る: 腕の回り（フックの腕は 15 rad/s）が入ると、腰のひねりの減衰が打つ腕に引かれて腰を止める。
                trunk += about;
                momentum += about * Vector3.Transform(state.AngularVelocity, inverse);
            }
        }

        sum = Vector3.Max(sum, new Vector3(1e-4f));
        return (sum, Vector3.Transform(momentum / Vector3.Max(trunk, new Vector3(1e-4f)), pelvis.Orientation));
    }

    private void ApplyMovement(in FighterCommand command, float scale, float dt)
    {
        var pelvis = _world.GetState(Parts.Pelvis);
        var accel = FighterMath.MoveAccel(pelvis.LinearVelocity, command.ClampedMove * (_tuning.WalkSpeed * LegsVigor * StrideSpeedRatio), _tuning.MoveGain, _tuning.MaxMoveAccel);
        ApplyLocomotion(accel * (SupportedMass * scale), dt);
        TrackSpeed(pelvis.LinearVelocity, dt);
    }

    /// <summary>
    /// 脚を失った体の歩く速さの、無傷の体に対する比: 歩く・膝で進む速さは脚の長さ L の平方根に比例する（振り子の脚。フルード数が同じ）。
    /// L は腰の高さに使える脚の長さ（無傷の長さ − 失った分）。両脚とも付け根近くで無い体は腕で床を引いて這うので、L は上腕の長さ
    /// （1 回の引きで体が進む長さ）を下限にする。無傷なら 1。
    /// </summary>
    private float StrideSpeedRatio
    {
        get
        {
            var shortfall = LegShortfall;
            return shortfall <= 0f ? 1f : MathF.Sqrt(MathF.Max(_legFull - shortfall, _arms[0].UpperLength) / _legFull);
        }
    }

    private void TrackSpeed(Vector3 v, float dt)
    {
        var blend = 1f - MathF.Exp(-3.575f * dt);
        _smoothedSpeed = Lerp(_smoothedSpeed, new Vector2(v.X, v.Z).Length(), blend);
        _forwardSpeed = Lerp(_forwardSpeed, Vector3.Dot(v, new BodyFrame(Vector3.Zero, _facingYaw).Forward), blend);
    }

    private void ApplyGait(float dt)
    {
        var speed = _smoothedSpeed;
        var blend = Math.Clamp(speed / MathF.Max(0.01f, _tuning.WalkSpeed), 0f, 1f);
        var direction = _forwardSpeed < -0.25f * speed ? -1f : 1f; // 後退中は位相を逆回し
        _gaitPhase += direction * 2f * MathF.PI * speed / MathF.Max(0.01f, _tuning.StrideLength) * dt;
        // 沈み込み: 腿を前へ θ・すねを後ろへ θ 傾けると、脚の高さは cos θ 倍になる（股 −θ・膝 +2θ・足首は下で水平に戻す）。
        // 起き上がる途中（腰を上げきれていない）の分も膝を曲げる: 脚が先に伸びきって体を押し上げない。
        // 脚ごとに: 腰の高さ（無傷の脚の長さから、失った分 LegShortfall を引いた高さ）へ、その脚の体重を受けられる長さで届く角度。
        // 短い脚（切り株）はまっすぐ床へ伸び、長い脚はその分だけ曲げる。無傷なら両脚とも従来の 1 つの角度。
        var height = 1f + MathF.Min(0f, _crouch) - (1f - _rise) - (LegShortfall / _legFull); // 無傷の脚の長さに対する割合
        float Squat(int i) => MathF.Acos(Math.Clamp(height * (_legFull / MathF.Max(1e-3f, _legSupport[i])), 0f, 1f));
        LegPose PoseFor(float squat) => FighterMath.Gait(_gaitPhase, blend, _tuning.NeutralHipRadians - squat, _tuning.NeutralKneeRadians + (2f * squat),
            _tuning.GaitHipSwingRadians, _tuning.GaitKneeLiftRadians);
        var leftSquat = Squat(0);
        var rightSquat = Squat(1);
        var pose = PoseFor(leftSquat);
        if (rightSquat != leftSquat)
        {
            var right = PoseFor(rightSquat);
            pose = pose with { RightHip = right.RightHip, RightKnee = right.RightKnee };
        }
        // 切り落とされた脚のサーボは外してある（無い拘束には書かない）。
        if (_world.HasConstraint(_legs.LeftHip))
        {
            _world.SetAngularServoTarget(_legs.LeftHip, Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.LeftHip));
        }

        if (_world.HasConstraint(_legs.RightHip))
        {
            _world.SetAngularServoTarget(_legs.RightHip, Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.RightHip));
        }

        SetTwistTarget(_legs.LeftKnee, pose.LeftKnee);
        SetTwistTarget(_legs.RightKnee, pose.RightKnee);
        // 足裏を水平に保つ: 足首 = −(股 + 膝)（3 関節とも同じ矢状軸・同じ符号規約）。
        SetTwistTarget(_legs.LeftAnkle, -(pose.LeftHip + pose.LeftKnee));
        SetTwistTarget(_legs.RightAnkle, -(pose.RightHip + pose.RightKnee));
    }

    private void DriveArms(in FighterCommand command, float scale, bool weightShift, float dt)
    {
        // 腕ごとの蓄えから、肩・肘・手首のサーボの分を先に取り置く（拳を引く PD・体からの移送が残りを使い、最後に戻してサーボへ渡す）。
        var leftAllowance = _budget[(int)MuscleRegion.LeftArm] * _tuning.StaminaServoShare;
        var rightAllowance = _budget[(int)MuscleRegion.RightArm] * _tuning.StaminaServoShare;
        _budget[(int)MuscleRegion.LeftArm] -= leftAllowance;
        _budget[(int)MuscleRegion.RightArm] -= rightAllowance;
        var frame = Frame;
        var com = CenterOfMass;
        var torso = TorsoOrientation;
        UpdateSlidingGrips(command, frame, dt);
        foreach (var arm in _arms)
        {
            var hand = command.For(arm.Hand);
            if (arm.Severed)
            {
                // 折れた・切れた腕: 折れ目より体に近い側（残った肩・肘の筋肉）は、入力の拳の目標から決まる本来の形へ動く。その先は肉のバネで
                // ぶら下がるだけ（拳を目標へ引く力は掛けない: 手は駆動していない先に付いている）。
                arm.ElbowAim = null; // 折れた腕は肘で打たない
                arm.DriveStump(_world, frame, hand.TargetLocal, Parts.Chest, hand.Tuck);
                continue;
            }

            arm.ElbowAim = hand.ElbowTarget is { } elbowTarget && float.IsFinite(elbowTarget.X + elbowTarget.Y + elbowTarget.Z) ? elbowTarget : null;
            var target = hand.TargetLocal;
            if (arm.Support is { } support)
            {
                target = SupportTarget(arm, support, command, frame);
            }
            // はめた鎌（刃の弦を持つ手）は、入力元の刃元の目標をそのまま追う。2026-11-25 まで、手首の遅れた分を腕の目標へ足し戻していた（刃の向きの誤差
            // × 0.5 を拳の目標へ）が、手首を固めた（PhysicsVersion 103）あとは、その帰還が腕と手首の間で発振し、構えたまま前腕が 10〜30 rad/s で回って
            // 刃の向きが 40〜80° 外れた（ClawAimProbe）。外すと止めた構えの刃の向きの誤差は 2〜5°・刃元は 1〜3 cm。体が目標を書き換えない（§1.1）。
            else if (_bladeChords[(int)arm.Hand] is null && _strikeReach[(int)arm.Hand] is { } reach && arm.Glove && arm.Held is { } worn)
            {
                // 目標は「打つ面の点」を運ぶ点: 肩から目標への向きにいちばん前に出ている手のセル（指先・拳頭・掌の根元…）が目標へ届くよう、
                // 握りの点の目標を、いまの手の向きで回した「握りの点 → 打つ面の点」のずれだけ引く。
                var handState = _world.GetState(worn.Body);
                var aim = frame.LocalToWorld(target);
                var toward = aim - arm.ShoulderPosition(_world, Parts.Chest);
                if (toward.LengthSquared() > 1e-8f
                    && reach(Vector3.Transform(toward, Quaternion.Conjugate(handState.Orientation))) is { } offset)
                {
                    target = frame.WorldToLocal(aim - Vector3.Transform(offset, handState.Orientation));
                }
            }

            arm.CarriedMass = CarriedMass(arm);
            arm.UpdateLead(_tuning.LeadSpringHz, _tuning.LeadSpringDamping, dt);
            var spring = State == FighterState.Standing && float.IsFinite(hand.Spring) ? Math.Clamp(hand.Spring, 0f, 1f) : 0f; // 倒れている間は移さない
            var armScale = scale * VigorOf(arm.Region); // 疲れはその腕の酸素から（呼吸・循環のモデル）
            if (!UsesJointDrive && !UsesHipDrive && spring > 0f) // 腰から打つ体は胴の動きが関節を通って拳へ届く（近道の移送はしない）
            {
                TransferBodyMotion(arm, frame.LocalToWorld(target), spring * armScale, dt);
            }
            else
            {
                arm.BodyStore = null; // 次の拳の出し始めで蓄え直す
            }

            var drive = arm.Drive(_world, _tuning, frame, target, armScale * ArmStrength(arm.Hand), _inertia, com, torso, SupportedMass, dt, Parts.Chest, spring, HandSlownessOf(arm.Hand), hand.Tuck);
            if (!UsesJointDrive)
            {
                ApplyArmDrive(arm, drive.Force, drive.ArmPart, drive.Internal, weightShift, dt);
            }
            var orientation = arm.Support is { } held && arm.SlideSpan is null ? command.For(held.Main).Orientation : hand.Orientation;
            arm.DriveWrist(_world, frame, orientation);
            DriveBladeTip(arm, frame, frame.LocalToWorld(target), orientation, armScale * ArmStrength(arm.Hand), dt);
        }

        EnsureSlideWrists();
        UpdateSharedGrips();
        // 添え手の握りが成立して新しい手首が生まれた歩も含め、すべての目標・直接力積を与えた後に関節を制約する。
        _budget[(int)MuscleRegion.LeftArm] += leftAllowance;
        _budget[(int)MuscleRegion.RightArm] += rightAllowance;
        BudgetArmServos(leftAllowance, rightAllowance, dt);
    }

    /// <summary>
    /// 切っ先を目標へ合わせる手首の力（2026-11-25、ユーザーの指定「切っ先の位置にも目標を作って、そこに合わせて震えを抑えて持っていく」。
    /// docs/plans/FORM_DECAY_STUDY.md §10）。人は剣を、手首の角度だけでなく切っ先の位置を見て合わせる。
    /// <list type="bullet">
    /// <item>切っ先の目標 = 手の目標の位置 ＋ 武器の向きの目標で回した「握り → 切っ先」（<see cref="FighterCommand"/> の手の位置と向きから。新しい指令は無い）。</item>
    /// <item>実際の切っ先 = 武器の剛体の点。誤差のうち、手の位置のずれ（拳を引く筋肉が受け持つ）を除いた、握りのまわりの回りの分だけを使う:
    /// 握りから見た切っ先の目標 − 握りから見た実際の切っ先（てこ）。</item>
    /// <item>PD: 加速度 = Kp × 誤差 ＋ Kd × (目標のてこの速さ − 実際のてこの速さ)。速さはワールドで見る: 手首のサーボの減衰は前腕に対する回りの速さしか見ないので、
    /// 腕ごと刀が振れるのを止めない。切っ先のワールドの速さで減衰させると、腕と刀が一緒に振れるのも抑える。</item>
    /// <item>力の出どころ: 切っ先に外から力を掛けない（§1.1）。切っ先の力 × てこ（握り → 切っ先）を手首のトルクにして、武器と前腕に逆向きに掛ける（作用・反作用）。
    /// 大きさは手首が出せるトルク（<see cref="Arm.WristTorque"/> × 割合 × 肉の残り）までで、手首のサーボと同じ上限（§1.7）。切っ先の有効質量は武器の握りのまわりの
    /// 慣性 ÷ てこの長さ²（武器の形と質量から連続に。種類で分けない）。</item>
    /// <item>素手・はめた物（グローブ・鎌）は切っ先を持たない（拳そのものが打つ点）ので何もしない: 素手の試合は変わらない。</item>
    /// </list>
    /// </summary>
    private void DriveBladeTip(Arm arm, BodyFrame frame, Vector3 handTargetWorld, Quaternion? orientationLocal, float scale, float dt)
    {
        arm.Tip = null;
        arm.TipTarget = null;
        // 手首の筋肉（サーボ）が付いていなければ（両手で滑らせて持つ棒）、手首はトルクを出せないので切っ先の力も出さない。
        if (arm.Glove || arm.Held is not { Socket: not null } held || !_bladeTips.TryGetValue(held.Body, out var tipLocal))
        {
            arm.LastTipLever = null;
            return;
        }

        var weapon = _world.GetState(held.Body);
        var lever = tipLocal - held.GripLocal;
        var leverWorld = Vector3.Transform(lever, weapon.Orientation);
        arm.Tip = weapon.Position + Vector3.Transform(tipLocal, weapon.Orientation);
        if (orientationLocal is not { } q)
        {
            arm.LastTipLever = null;
            return;
        }

        // 切っ先の目標は、力を出さないとき（手首の筋肉が無い・切っ先の力を使わない体）も読めるように出す（測る・採点に使う）。
        var desired = Quaternion.Concatenate(q, Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame.YawRadians));
        var targetLever = Vector3.Transform(lever, desired);
        arm.TipTarget = handTargetWorld + targetLever;
        var targetLeverVelocity = arm.LastTipLever is { } last ? (targetLever - last) / dt : Vector3.Zero;
        arm.LastTipLever = targetLever;
        if (_tuning.BladeTipHz <= 0f || !arm.HasWrist)
        {
            return;
        }

        // 手首の筋は前腕と手（武器）の間の関節の筋なので、粘り（減衰）は前腕に対する相対の回りで見る（世界の回りで見ると、体ごと回った分まで止めようとして
        // 反作用が前腕から胴へ抜け、胴の回りを外から止める支えのように働いた。胴の震えを止めた体で、片手の刀の腕が長軸まわりに回り続け、両手の構えでは胴のひねりを
        // 戻す釣り合いに落ちた。2026-11-27）。目標の動く速さも前腕に対する分にする。
        var forearmSpin = _world.GetState(arm.Forearm).AngularVelocity;
        var leverVelocity = Vector3.Cross(weapon.AngularVelocity - forearmSpin, leverWorld);
        var targetRelative = targetLeverVelocity - Vector3.Cross(forearmSpin, targetLever);
        var omega = 2f * MathF.PI * _tuning.BladeTipHz;
        var accel = (omega * omega * (targetLever - leverWorld)) + (2f * _tuning.BladeTipDampingRatio * omega * (targetRelative - leverVelocity));
        var length2 = MathF.Max(1e-4f, leverWorld.LengthSquared());
        var diagonal = _world.GetLocalInertiaDiagonal(held.Body);
        var aboutGrip = (0.5f * (diagonal.Y + diagonal.Z)) + (_world.GetMass(held.Body) * held.GripLocal.LengthSquared());
        var torque = Vector3.Cross(leverWorld, accel * (aboutGrip / length2));
        var budget = arm.WristTorqueBudget(_tuning) * Math.Max(0.01f, scale);
        if (torque.LengthSquared() > budget * budget)
        {
            torque *= budget / torque.Length();
        }

        _world.ApplyAngularImpulse(held.Body, torque * dt);
        _world.ApplyAngularImpulse(arm.Forearm, -torque * dt);
    }

    /// <summary>
    /// 添える手の拳の目標（体フレームのローカル）。握る前は武器の上の握る所そのもの（そこへ手を伸ばし、届いたら握る）。握った後は、
    /// 利き手の指令から決まる握りの上の位置: 利き手の拳の目標 + 武器の向きの目標で回した「利き手の握り → 添える手の握り」。
    /// 利き手の指令に向きが無ければ、武器の今の向きで回す。
    /// </summary>
    private Vector3 SupportTarget(Arm arm, SupportGrip support, in FighterCommand command, BodyFrame frame)
    {
        var weapon = _world.GetState(support.Body);
        var gripWorld = weapon.Position + Vector3.Transform(support.GripLocal, weapon.Orientation);
        if (arm.SlideSpan is not null && !support.Reaching)
        {
            // 滑らせられる武器（棒）: 握っていても滑っていても、添える手の目標はその手自身の指令（握りの位置は手に付いてくる）。
            return command.For(arm.Hand).TargetLocal;
        }

        if (support.Socket is null)
        {
            if (Vector3.Distance(arm.GlovePosition(_world), gripWorld) <= _tuning.SupportGripReach)
            {
                arm.CloseSupport(_world, _tuning);
                arm.SetWristStrength(_world, _tuning, _arms[(int)support.Main].LastWristScale); // 今の腕の強さ（肉・意識）で
                var closedMain = _arms[(int)support.Main];
                if (closedMain.WristShare < 1f && closedMain.SlideSpan is null)
                {
                    // 片手で持っていた武器に添えて両手持ちになった（拾う・添える）: 利き手の手首のバネも両手の割合（1）へ戻る。
                    closedMain.WristShare = 1f;
                    closedMain.SetWristStrength(_world, _tuning, closedMain.LastWristScale);
                }
            }

            // 握りが腕の届かない所にあれば、腕の届く所まで握りへ手を伸ばす（2026-11-25、docs/plans/FORM_DECAY_STUDY.md §10。それまではその手の指令どおりに
            // 構えを保った: 切っ先を目標へ合わせる手首の力で刀が構えの向きに保たれると、添える所が肩から腕の長さの 2〜3 cm 先になり、構えの位置の手が
            // 添える所の 6 cm 手前で止まって握れなかった。伸ばせば 1 cm 以内まで来て握る）。
            var shoulder = arm.ShoulderPosition(_world, Parts.Chest);
            return frame.WorldToLocal(ArmIk.ClampReach(shoulder, gripWorld, arm.UpperLength + arm.LowerLength));
        }

        // 利き手の目標は、利き手の腕の届く所までに縮めてから使う（届かない所を両手で取り合わない）。
        var main = command.For(support.Main);
        var mainArm = _arms[(int)support.Main];
        var mainTarget = frame.WorldToLocal(ArmIk.ClampReach(mainArm.ShoulderPosition(_world, Parts.Chest), frame.LocalToWorld(main.TargetLocal), mainArm.UpperLength + mainArm.LowerLength));
        var offset = support.GripLocal - support.MainGrip;
        var rotated = main.Orientation is { } q
            ? Vector3.Transform(offset, q)
            : frame.InverseRotate(Vector3.Transform(offset, weapon.Orientation));
        return mainTarget + rotated;
    }

    /// <summary>
    /// 棒のように握りを滑らせられる武器（<see cref="Arm.SlideSpan"/>）で、手の位置の指令 <paramref name="command"/> に従う握りの管理（毎歩、腕の駆動の前）:
    /// 滑らせる指令（<see cref="HandCommand.Slide"/>）の手は握りを放し（棒に力を伝えない）、滑らせない指令に戻った手は、拳が棒の軸の
    /// <see cref="FighterTuning.SupportGripReach"/> 以内にあればそこを新しい握りにする。両手とも握っているときは、手の目標の距離と握りの間隔の
    /// 矛盾を、棒の中心に近い方の手を滑らせて詰める（<see cref="ResolveGripConflict"/>）。
    /// </summary>
    private void UpdateSlidingGrips(in FighterCommand command, BodyFrame frame, float dt)
    {
        foreach (var arm in _arms)
        {
            if (arm.SlideSpan is not { } span || arm.Severed || arm.WeaponBody is not { } body || arm.Support is { Reaching: true })
            {
                continue;
            }

            var slide = command.For(arm.Hand).Slide;
            if (arm.Gripping && slide)
            {
                arm.SlideOff(_world);
            }
            else if (!arm.Gripping && !slide)
            {
                TryRegrip(arm, body, span);
            }
        }

        var a = _arms[0];
        var b = _arms[1];
        if (a.SlideSpan is { } both && !a.Severed && !b.Severed && a.Gripping && b.Gripping && a.WeaponBody == b.WeaponBody)
        {
            ResolveGripConflict(a, b, Vector3.Distance(frame.LocalToWorld(command.For(a.Hand).TargetLocal), frame.LocalToWorld(command.For(b.Hand).TargetLocal)), both, dt);
        }
    }

    /// <summary>滑っていた手が、拳が棒の軸の近く（範囲の中、もう一方の手から <see cref="FighterTuning.GripMinSpacing"/> 以上）に来たら、そこを握る。</summary>
    private void TryRegrip(Arm arm, int body, (float Min, float Max) span)
    {
        var weapon = _world.GetState(body);
        var axis = Vector3.Transform(Vector3.UnitX, weapon.Orientation);
        var fist = arm.GlovePosition(_world);
        var x = Math.Clamp(Vector3.Dot(fist - weapon.Position, axis), span.Min, span.Max);
        if (Vector3.Distance(fist, weapon.Position + (axis * x)) > _tuning.SupportGripReach)
        {
            return;
        }

        var other = _arms[1 - (int)arm.Hand];
        if (other.Gripping && other.WeaponBody == body && other.GripX is { } ox && MathF.Abs(x - ox) < _tuning.GripMinSpacing)
        {
            return;
        }

        arm.GripAt(_world, x);
        arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
    }

    /// <summary>
    /// 両手で握った棒の、手の目標の距離 <paramref name="commandedSpan"/> と握りの間隔の食い違いを、棒の中心に近い方の手の握りを軸に沿って
    /// 動かして詰める（端を握っている手は固定。速さは <see cref="FighterTuning.GripSlideSpeed"/> まで）。VR の 2 つのコントローラの距離は
    /// 一定でないので、握りの間隔に合わせると片方の拳が目標から引き離され続ける。握ったまま滑る近道（摩擦の上限から出した値ではない）。
    /// </summary>
    private void ResolveGripConflict(Arm a, Arm b, float commandedSpan, (float Min, float Max) span, float dt)
    {
        if (!float.IsFinite(commandedSpan) || a.GripX is not { } xa || b.GripX is not { } xb)
        {
            return;
        }

        var (anchor, mover) = MathF.Abs(xa) >= MathF.Abs(xb) ? (a, b) : (b, a);
        var xf = anchor.GripX!.Value;
        var xm = mover.GripX!.Value;
        var direction = xm > xf ? 1f : xm < xf ? -1f : (xf > 0f ? -1f : 1f);
        var wanted = xf + (direction * MathF.Max(commandedSpan, _tuning.GripMinSpacing));
        var step = _tuning.GripSlideSpeed * dt;
        var next = Math.Clamp(xm + Math.Clamp(wanted - xm, -step, step), span.Min, span.Max);
        if (next != xm && MathF.Abs(next - xf) >= _tuning.GripMinSpacing)
        {
            mover.MoveGrip(_world, next);
        }
    }

    /// <summary>
    /// 滑らせられる武器の手首の筋肉: 両手とも握っているときは外す（棒は 2 つの拳の位置のバネの偶力だけで回る）、片手だけ握っているときは
    /// その手に付ける（向きの目標はその手の指令。無ければ握った瞬間の向き）。両手持ちの武器を片手で持つので、バネは
    /// <see cref="FighterTuning.OneHandWristShare"/>（添えに行っている最中を除く）。滑っている手には付けない。
    /// </summary>
    private void EnsureSlideWrists()
    {
        foreach (var arm in _arms)
        {
            if (arm.SlideSpan is null || arm.Severed || arm.WeaponBody is null)
            {
                continue;
            }

            var other = _arms[1 - (int)arm.Hand];
            var both = arm.Gripping && other.Gripping && other.WeaponBody == arm.WeaponBody;
            if (arm.Gripping && !both)
            {
                arm.AddWrist(_world, _tuning);
                var twoHanded = arm.Support is not null || other.Support is not null;
                arm.WristShare = twoHanded && other.Support is not { Reaching: true } ? _tuning.OneHandWristShare : 1f;
                arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
            }
            else if (arm.HasWrist)
            {
                arm.RemoveWrist(_world);
            }
        }
    }

    /// <summary>
    /// 腕が拳の先に引いている武器の（今の、削れた後の）質量: 握っている手の数で割る（1 本の手で握れば全部、両手で握れば半分ずつ。
    /// 滑っている手は引かない）。
    /// </summary>
    private float CarriedMass(Arm arm)
    {
        if (!arm.Gripping || arm.WeaponBody is not { } body)
        {
            return 0f;
        }

        var mass = _world.GetMass(body);
        var other = _arms[1 - (int)arm.Hand];
        return other.Gripping && other.WeaponBody == body ? 0.5f * mass : mass;
    }

    /// <summary>これまでに体の動きから拳の目標の先走りへ渡した運動エネルギーの合計 [J]（調べもの用。拳が実際に得る分は、腕の力の上限で少なくなる）。</summary>
    internal float BodyToFistEnergy { get; private set; }

    /// <summary>
    /// 体の動きとタメを拳へ移す（拳が体にバネでつながり、溜めで縮めた体のバネの反発・回避や前の拳で動いた体の運動量が拳に乗る）。
    /// 拳を出し始めた瞬間の体の蓄え（体幹の動きの運動エネルギー ＋ 体のバネに溜まったエネルギー: <see cref="BodySpringEnergy"/>）を上限に、
    /// その時々の体幹の動きの運動エネルギーのうち <see cref="FighterTuning.BodyToFistTime"/> の時定数で抜ける分を、拳の目標の先走りへ渡す。
    /// その <see cref="FighterTuning.BodyToFistEfficiency"/> が、拳の目標へ向かう向きの運動エネルギーになる（エネルギーは湧かない）。
    /// 数える体幹の動きは、拳の向きへ進む動き・持ち上がる動き・胸の回転だけ: 打たれてのけぞる・下がるような拳と逆の動きは拳に乗らない。
    /// </summary>
    private void TransferBodyMotion(Arm arm, Vector3 plannedTarget, float share, float dt)
    {
        var toTarget = plannedTarget - arm.GlovePosition(_world);
        if (toTarget.LengthSquared() < 1e-6f)
        {
            return;
        }

        var direction = Vector3.Normalize(toTarget);
        var pelvis = _world.GetState(Parts.Pelvis);
        var chest = _world.GetState(Parts.Chest);
        var pelvisMass = _world.GetMass(Parts.Pelvis);
        var chestMass = _world.GetMass(Parts.Chest);
        var trunkMass = pelvisMass + chestMass;
        var trunkVelocity = ((pelvis.LinearVelocity * pelvisMass) + (chest.LinearVelocity * chestMass)) / trunkMass;
        // 拳に乗せられる動き: 水平は拳の向きへ進む成分だけ、鉛直は持ち上がる成分だけ。
        var flat = new Vector3(direction.X, 0f, direction.Z);
        var forward = flat.LengthSquared() > 1e-6f ? Vector3.Normalize(flat) * MathF.Max(0f, Vector3.Dot(trunkVelocity, Vector3.Normalize(flat))) : Vector3.Zero;
        var usable = forward + new Vector3(0f, MathF.Max(0f, trunkVelocity.Y), 0f);
        var chestInertia = _world.GetLocalInertiaDiagonal(Parts.Chest);
        var chestSpin = Vector3.Transform(chest.AngularVelocity, Quaternion.Conjugate(chest.Orientation)); // 胸のローカル
        var linearEnergy = 0.5f * trunkMass * usable.LengthSquared();
        var spinEnergy = 0.5f * Vector3.Dot(chestSpin, chestInertia * chestSpin);
        var motionEnergy = linearEnergy + spinEnergy;
        arm.BodyStore ??= motionEnergy + BodySpringEnergy(); // 出し始めの蓄え
        if (motionEnergy <= 1e-6f || arm.BodyStore <= 1e-6f)
        {
            return;
        }

        // その時々の体の動きのうち時定数で抜ける分（体はゆっくりになっても動き続ける）。出し始めの蓄えより多くは渡さない。
        var requested = MathF.Min(arm.BodyStore.Value, motionEnergy * Math.Clamp(share, 0f, 1f) * (1f - MathF.Exp(-dt / MathF.Max(1e-3f, _tuning.BodyToFistTime))));
        var released = SpendMuscleEnergy(MuscleRegion.Trunk, requested);
        arm.BodyStore -= released;
        // 体幹: 拳に乗せた動き（並進のうち乗せられる成分と、胸の回転）の運動エネルギーが released だけ減るよう、同じ割合で縮める。
        var keep = MathF.Sqrt(MathF.Max(0f, 1f - (released / motionEnergy)));
        ApplySharedImpulse(usable * ((keep - 1f) * trunkMass));
        BodyTorque(Parts.Chest, Vector3.Transform(chestInertia * chestSpin * (keep - 1f), chest.Orientation));
        // 拳の目標の先走り（腕の質量で数える）: 目標へ向かう向きの速さを、渡されたエネルギーぶん上げる。腕はそれを筋肉の力の範囲で追う。
        var armMass = _world.GetMass(arm.UpperArm) + _world.GetMass(arm.Forearm);
        var along = MathF.Max(0f, arm.LeadSpeedAlong(direction));
        var faster = MathF.Sqrt((along * along) + (2f * _tuning.BodyToFistEfficiency * released / armMass));
        arm.KickLead(direction * (faster - along));
        BodyToFistEnergy += _tuning.BodyToFistEfficiency * released;
    }

    /// <summary>
    /// 体のバネに溜まったエネルギー [J]（タメ）: 屈んだ脚（立つ高さより腰が低い分。体を支えるバネ <see cref="FighterTuning.HoverKp"/>）と、
    /// ひねった胸（向きから鉛直軸まわりに外れた分。体の軸を保つバネ <see cref="FighterTuning.UprightKp"/>）。前へ傾けたままの姿勢は数えない。
    /// </summary>
    internal float BodySpringEnergy()
    {
        var legs = 0f;
        if (TryFindGround(out var height))
        {
            var crouch = MathF.Max(0f, StandTargetHeight - height); // 脚を失って低く立つ分はバネに溜まっていない（立てる高さからの沈みだけ）
            legs = 0.5f * (SupportedMass - SupportedLegMass) * _tuning.HoverKp * crouch * crouch;
        }

        var chest = _world.GetState(Parts.Chest);
        var twist = FighterMath.RotationError(chest.Orientation, Quaternion.CreateFromAxisAngle(Vector3.UnitY, _facingYaw)).Y; // 鉛直軸まわり
        var yawInertia = _world.GetLocalInertiaDiagonal(Parts.Chest).Y;
        return legs + (0.5f * _tuning.UprightKp * yawInertia * twist * twist);
    }

    /// <summary>膝の制御で蹴っている脚の股・膝のサーボの強さの倍率（蹴らない脚は 1。<see cref="FootworkTuning.KickLegTorqueGain"/>）。</summary>
    private float KneeKickTorque(bool aigisLeft)
    {
        foreach (var leg in _legParts)
        {
            if (leg.AigisLeft == aigisLeft && leg.Command is { IsKneeControl: true })
            {
                return _tuning.Footwork.KickLegTorqueGain;
            }
        }

        return 1f;
    }

    /// <summary>脚のサーボの最大の速さ [rad/s]（歩く足は 5.958 = Aigis の既定 10 を人形の単位から実物大へ。膝の制御で蹴っている脚は <see cref="FootworkTuning.KickLegServoSpeed"/>）。</summary>
    private float KneeKickSpeed(bool aigisLeft) => KneeKickTorque(aigisLeft) > 1f ? _tuning.Footwork.KickLegServoSpeed : LegServoSpeed;

    private const float LegServoSpeed = 5.958f;

    /// <summary>直前の <see cref="SetServoScale"/> の強さの倍率（蹴る脚のサーボの取り置き <see cref="BudgetKickLegServos"/> が同じ値を使う）。</summary>
    private float _servoScale = 1f;

    private void SetServoScale(float scale)
    {
        TuneRearLegs(scale);
        var s = Math.Clamp(scale, 0.01f, 1.5f);
        _servoScale = s;
        var t = _tuning.TorqueScale * s;
        if (Build.FourLegged)
        {
            // 足の部品を積んだ層の体は、基節のサーボの固さを毎歩ここで戻さない（軽い基節は既定の周波数では体重のモーメントを受けられない: StiffenCoxaServos）。
            var coxaHz = _tuning.Locomotion is { CoxaServoHz: > 0f } stack ? stack.CoxaServoHz : _tuning.LegServoHz;
            foreach (var leg in AllLegs())
            {
                if (leg.Coxa is int root && leg.CoxaServo is int servo)
                {
                    SetTwistStrength(servo, coxaHz, _tuning.HipMaxTorque * t * MathF.Max(0.01f, Strength(root)));
                }
            }
        }
        // 値が変わったときだけ Bepu の拘束を書き換える（毎サブステップ 9 本の Get/ApplyDescription を避ける）。
        // 脚・腕のサーボの強さには、その脚・腕の肉の残り（力）を掛ける。
        var left = t * MathF.Max(0.01f, LegStrength(true)) * KneeKickTorque(true);
        if (!UsesJointDrive && Changed(0, left))
        {
            SetAngularStrength(_legs.LeftHip, _tuning.LegServoHz, _tuning.HipMaxTorque * left, KneeKickSpeed(true));
            SetTwistStrength(_legs.LeftKnee, _tuning.LegServoHz, _tuning.KneeMaxTorque * left, KneeKickSpeed(true));
            SetTwistStrength(_legParts[Footwork.Rear].ToeServo, _tuning.LegServoHz, _tuning.ToeMaxTorque * left);
        }

        var right = t * MathF.Max(0.01f, LegStrength(false)) * KneeKickTorque(false);
        if (!UsesJointDrive && Changed(4, right))
        {
            SetAngularStrength(_legs.RightHip, _tuning.LegServoHz, _tuning.HipMaxTorque * right, KneeKickSpeed(false));
            SetTwistStrength(_legs.RightKnee, _tuning.LegServoHz, _tuning.KneeMaxTorque * right, KneeKickSpeed(false));
            SetTwistStrength(_legParts[Footwork.Lead].ToeServo, _tuning.LegServoHz, _tuning.ToeMaxTorque * right);
        }

        // 首の筋も頸の脊髄が動かす（絶たれれば頭を支えられず垂れる）。首が折れて外した関節の筋は、もう無い。
        if (Changed(1, t * _cord[0]) && _world.HasConstraint(_neck))
        {
            _world.SetAngularServoSettings(_neck, _tuning.NeckServoHz, _tuning.NeckMaxTorque * t * _cord[0], _tuning.NeckDampingRatio);
        }

        foreach (var arm in _arms)
        {
            // 意識が薄れると腕を上げていられない。疲れ（その腕の酸素、VigorOf）も肩・肘の筋肉（関節のサーボ）に出す: 拳を引く力だけを弱めても、
            // 腕の形を作るサーボが全力のままだと拳は同じ速さで出ていた（疲れきっても拳の速さ 1.90 m/s のまま。A3、2026-11-12）。
            var a = s * FaintArm * VigorOf(arm.Region);
            if (!arm.Severed && Changed(2 + (int)arm.Hand, a * ArmStrength(arm.Hand)))
            {
                arm.SetStrength(_world, _tuning, a * Strength(arm.UpperArm), a * Strength(arm.Forearm));
                arm.SetWristStrength(_world, _tuning, a * Strength(arm.Forearm));
            }
        }
    }

    /// <summary>
    /// 両手で同じ武器を握っているか（<see cref="Arm.SharedGrip"/>）を決め直し、変わった腕の手首の固さを入れ直す（握り込んだ手首を両手の間は半分ずつ、1 本の手で
    /// 支えれば 1/3: <see cref="Arm.WristHz"/>）。疲れを数えない体（VR のプレイヤー）は手首の強さを毎歩は入れ直さないので、ここで変わった時に入れる。
    /// </summary>
    private void UpdateSharedGrips()
    {
        foreach (var arm in _arms)
        {
            var other = _arms[arm.Hand == Hand.Left ? (int)Hand.Right : (int)Hand.Left];
            // 添えに行っている（まだ握っていない）手・棒の上を滑っている手も、両手で持つ武器に向かっている手として数える。
            var shared = arm.WeaponBody is { } body && other.WeaponBody == body;
            if (shared != arm.SharedGrip)
            {
                arm.SharedGrip = shared;
                arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
            }
        }
    }

    private void SetTwistTarget(int servo, float angle)
    {
        if (_world.HasConstraint(servo))
        {
            _world.SetTwistServoTarget(servo, angle);
        }
    }

    private void SetAngularStrength(int servo, float hz, float force, float? maxSpeed = null)
    {
        if (_world.HasConstraint(servo))
        {
            _world.SetAngularServoSettings(servo, hz, ConnectedForce(servo, force), maxSpeed: maxSpeed);
        }
    }

    /// <summary>
    /// 蹴る・踏み下ろす脚（入力元の脚の指令がある脚）の股・膝のサーボの仕事を、その脚の蓄えから取り置いて払う（腕の肩・肘のサーボ
    /// <see cref="BudgetArmServos"/> と同じ取り置きと精算）。強さは <see cref="SetServoScale"/> と同じ式に脚の疲れ（<see cref="VigorOf"/>）を掛けた値。
    /// 歩く脚のサーボは歩く費用（<see cref="FighterTuning.WalkCost"/>）で数えるので、ここでは払わない。書き換えた強さは、蹴り終えた歩で
    /// <see cref="SetServoScale"/> が掛け直す（覚えた値を捨てる）。
    /// </summary>
    private void BudgetKickLegServos(Leg leg, float dt)
    {
        var region = LegRegion(leg);
        var allowance = _budget[(int)region] * _tuning.StaminaServoShare * 0.5f;
        var strength = _tuning.TorqueScale * _servoScale * MathF.Max(0.01f, LegStrength(leg.AigisLeft)) * KneeKickTorque(leg.AigisLeft) * VigorOf(region);
        var speed = KneeKickSpeed(leg.AigisLeft);
        if (_world.HasConstraint(leg.HipServo))
        {
            SetAngularStrength(leg.HipServo, _tuning.LegServoHz, ReserveServo(region, leg.HipServo, Parts.Pelvis, leg.Thigh, _tuning.HipMaxTorque * strength, allowance, dt), speed);
        }

        if (_world.HasConstraint(leg.KneeServo))
        {
            SetTwistStrength(leg.KneeServo, _tuning.LegServoHz, ReserveServo(region, leg.KneeServo, leg.Thigh, leg.Shin, _tuning.KneeMaxTorque * strength, allowance, dt), speed);
        }

        _servoSettings[leg.AigisLeft ? 0 : 4] = float.NaN; // 蹴り終えたら SetServoScale が強さを掛け直す
    }

    private void SetTwistStrength(int servo, float hz, float force, float? maxSpeed = null)
    {
        if (_world.HasConstraint(servo))
        {
            _world.SetTwistServoSettings(servo, hz, ConnectedForce(servo, force), maxSpeed: maxSpeed);
        }
    }

    private float ConnectedForce(int servo, float force) =>
        _detached.Count != 0 && _world.GetConstraintBodies(servo) is { } pair && !Attached(pair.BodyA, pair.BodyB) ? 0f : force;

    /// <summary>臓器が壊れて死ぬ: 崩れ落ち、起き上がらない。</summary>
    internal void Die(string cause)
    {
        if (IsDead)
        {
            return;
        }

        DeathCause = cause;
        _stayDown = true;
        if (State != FighterState.Down)
        {
            Enter(FighterState.Down);
        }
    }

    /// <summary>
    /// 腕・脚の骨が断たれた・折れた（<see cref="BoneBreak"/>）: 部位は切れ目で 2 つの剛体に分かれ、遠い側が破片になった。
    /// <list type="bullet">
    /// <item>その部位に付いていた先の部位（肘から先・膝から先・足首から先）は、関節ごと破片へ付け替える。筋肉（サーボ）は外す（もう動かせない）。
    /// 破片が無い（関節の所で骨の端が削り取られた）なら、先の部位はどこにもつながらずに落ちる。</item>
    /// <item>切れ目をまたいでまだ肉がつないでいれば（<see cref="BoneBreak.Hangs"/>: 打撃の曲げで折れた骨、斬り残した肉）、その肉が 2 つを
    /// つなぐ: 位置はやわらかい玉継手（<see cref="FighterTuning.FractureLinkHz"/>）、向きは駆動の無い弱いバネ（目標は折れた瞬間のまっすぐな
    /// 向き、トルクの上限は肉の断面が曲げで持ちこたえる強さ）。肉が引っぱりで裂ける力（<see cref="BoneBreak.TearForce"/>）を超えたら千切れる。</item>
    /// <item>腕なら、その腕はもう駆動しない。握っていた武器は、力の抜けていく手でしばらく握ったまま、支えきれなくなった所で抜ける
    /// （<see cref="FighterTuning.DeadGripRelaxSeconds"/>）。はめた物（グローブ）は手に付いたまま。掴んでいれば離す。</item>
    /// <item>脚なら、立てずに倒れて起き上がれない。</item>
    /// </list>
    /// </summary>
    internal void Break(BoneBreak broken)
    {
        ArgumentNullException.ThrowIfNull(broken);
        if (broken.Part.Kind == BodyPartKind.Head)
        {
            BreakNeck(broken);
            return;
        }

        var part = broken.Part.Body.BodyId;
        var fragment = broken.Fragment?.Body;
        for (var i = 0; i < _joints.Count; i++)
        {
            var joint = _joints[i];
            if (joint.ParentPart != part)
            {
                continue;
            }

            MoveJoint(i, fragment?.BodyId);
        }

        MoveFleshLinks(part, fragment?.BodyId);
        if (fragment is not null)
        {
            SeparateCollisions(part, fragment.BodyId);
        }
        else
        {
            SeparateCollisions(part, null);
        }

        foreach (var arm in _arms)
        {
            if (part != arm.UpperArm && part != arm.Forearm)
            {
                continue;
            }

            // グローブ（手）が今この部位に付いているときだけ、切り離された側（破片）へ移す（同じ前腕を 2 度切ったときの、
            // 体に残った切り株の 2 度目の切断では動かさない）。
            var handGone = arm.GloveBody == part && fragment is null; // 手のある先まで削り取られた
            if (arm.GloveBody == part && fragment is not null)
            {
                var glove = arm.GlovePosition(_world);
                var f = _world.GetState(fragment.BodyId);
                arm.AttachGlove(fragment.BodyId, Vector3.Transform(glove - f.Position, Quaternion.Conjugate(f.Orientation)));
            }

            DisableArm(arm, part, handGone);
        }

        // 肉のつなぎは手を付け替えた後で: バネの固さは、折れた先にはまっている物（グローブ）の重さも数える。
        if (fragment is not null && broken.Hangs)
        {
            JoinByFlesh(part, fragment.BodyId, broken);
        }

        var p = Parts;
        var side = part == p.LeftThigh || part == p.LeftShin ? 0 : part == p.RightThigh || part == p.RightShin ? 1 : -1;
        if (side >= 0)
        {
            _legSevered[side] = true;
            _legSupport[side] = MathF.Min(_legSupport[side], SupportUpTo(part, broken.Point));
        }
    }

    /// <summary>
    /// 関節 <paramref name="i"/> の親の側が、親の部位から分かれた破片 <paramref name="to"/> へ移った（null なら、関節を受ける物が無い）。
    /// その関節から先の部位（胸を根にした関節の木の下流: <see cref="HumanoidRagdoll.DownstreamParts"/>）は体から外れる。関節の拘束と筋肉
    /// （サーボ）は外し、破片があれば玉継手だけでつなぎ直す（角度の制限も筋肉も無い、ぶらぶらの関節）。骨の断ち（<see cref="Break"/>）と、
    /// つながりで分かれた体（<see cref="SplitDisconnected"/>）の同じ道。
    /// </summary>
    private void MoveJoint(int i, int? to)
    {
        var joint = _joints[i];
        var part = joint.ParentPart;
        var anchor = StructuralAnchor(joint) ?? _world.GetState(joint.ChildPart).Position;
        foreach (var hanging in HumanoidRagdoll.DownstreamParts(_joints, joint))
        {
            _detached.Add(hanging);
        }

        foreach (var leg in AllLegs())
        {
            if (_detached.Contains(leg.Heel) && _detached.Add(leg.Toe))
            {
                // つま先は足（かかと側）にぶら下がっている。自分の体とのぶつかりは部位ごとに外してあったので、
                // 体に残った部位とはまたぶつかるようにする（切れた足と同じ。互いの間は SeparateCollisions が外す）。
                foreach (var id in _all.Where(id => !_detached.Contains(id)))
                {
                    _world.SetPairCollisionEnabled(leg.Toe, id, true);
                }
            }
        }

        foreach (var id in joint.AllConstraintIds)
        {
            if (_world.HasConstraint(id))
            {
                _world.RemoveConstraint(id);
            }
        }

        RemoveServosBetween(part, joint.ChildPart);
        if (joint.Joint == HumanoidRagdoll.RagdollJoint.Neck && _world.HasConstraint(_neck))
        {
            _world.RemoveConstraint(_neck); // 首の筋は胴と頭の間（首の関節がほかへ移った・断たれた）
        }

        if (to is not { } fragment)
        {
            // 骨の端ごと関節が削り取られた（関節の面が断ち切られた）: 先の部位を受ける物が無い（落ちる）。切り口で接していた切り株とはぶつけない。
            _world.SetPairCollisionEnabled(joint.ChildPart, part, false);
            _joints[i] = joint with { ParentPart = -1, PrimaryConstraintId = -1, TorqueConstraintId = -1, AllConstraintIds = [] };
            return;
        }

        if (IsThoraxWeld(joint))
        {
            var weld = _world.AddWeld(fragment, joint.ChildPart, frequency: ThoraxWeldHz);
            _joints[i] = joint with { ParentPart = fragment, PrimaryConstraintId = weld, TorqueConstraintId = weld, AllConstraintIds = [weld] };
            return;
        }

        var f = _world.GetState(fragment);
        var c = _world.GetState(joint.ChildPart);
        var socket = _world.AddBallSocket(fragment, joint.ChildPart,
            Vector3.Transform(anchor - f.Position, Quaternion.Conjugate(f.Orientation)),
            Vector3.Transform(anchor - c.Position, Quaternion.Conjugate(c.Orientation)));
        // 付け替えた関節は玉継手だけ（角度の制限も筋肉も無い、ぶらぶらの関節）。TorqueConstraintId もその玉継手を指す。
        _joints[i] = joint with { ParentPart = fragment, PrimaryConstraintId = socket, TorqueConstraintId = socket, AllConstraintIds = [socket] };
    }

    /// <summary>
    /// 腕 <paramref name="arm"/> が駆動しなくなった（骨が断たれた・折れた、腕がつながっていた胴の側が体から外れた）: 力の抜けた手がまだ握っている物・
    /// はめた物を、手の今の剛体へ移し（<paramref name="handGone"/> なら放す）、握りをほどき、掴んでいれば離す。
    /// </summary>
    private void DisableArm(Arm arm, int part, bool handGone)
    {
        // 前の骨折・切断から、力の抜けた手がまだ握っている物・はめた物は、手と一緒に移す（手が無くなれば放す）。
        MoveHeldBy(part, arm, handGone);
        arm.Severed = true;
        arm.HandGone |= handGone;
        LoosenGrip(arm, handGone);
        if (arm.GrabConstraint is { } grab)
        {
            if (_world.HasConstraint(grab))
            {
                _world.RemoveConstraint(grab, forget: true);
            }

            arm.GrabConstraint = null;
            arm.Grabbed?.SetGrabbed(false);
            arm.Grabbed = null;
        }
    }

    /// <summary>
    /// 脚の部位 <paramref name="part"/>（腿かすね）が <paramref name="cut"/> で折れた・切れたとき、体重を受けられる長さ [m]: 股の中心から切れ目まで
    /// （すねなら、腿の長さ + 膝から切れ目まで）。その部位がもう体から外れていれば（先に上で切れた）、今の長さのまま。
    /// </summary>
    private float SupportUpTo(int part, Vector3 cut)
    {
        var joint = _joints.FindIndex(j => j.ChildPart == part && j.ParentPart >= 0);
        if (_detached.Contains(part) || joint < 0 || _world.GetJointAnchors(_joints[joint].PrimaryConstraintId)?.AnchorA is not { } anchor)
        {
            return float.PositiveInfinity;
        }

        var shin = KindOf(part) == BodyPartKind.Shin;
        var thigh = shin ? _legParts[part == Parts.LeftShin ? Footwork.Rear : Footwork.Lead].ThighToKnee.Length() : 0f;
        return MathF.Min(_legFull, thigh + Vector3.Distance(anchor, cut));
    }

    /// <summary>
    /// 首の骨が折れた・断たれた（<see cref="BoneBreak"/>、<see cref="BodyPartKind.Head"/>）。腕・脚の折れ（<see cref="Break"/>）と同じ式で、向きだけ逆:
    /// 頭の部位は首の段で 2 つに分かれ、上（頭蓋。頭として残る剛体）が <see cref="BoneBreak.Part"/>、下の首の側が <see cref="BoneBreak.Fragment"/>。
    /// 首の側の破片は胴の首の関節に付け替えて、胴に溶接したまま残す。首の筋（サーボ）と首の関節の角度の制限は外す。
    /// 頭蓋と首の側を、切れ目をまたいで残った肉がつなぐなら、腕・脚の折れと同じ <see cref="Link"/>（玉継手 + 肉の断面に比例する固さの向きのバネ）で
    /// 頭がぶら下がる。肉まで断たれていれば、頭は離れて落ち（体の一部として数えない）、その体は死ぬ（脳と体のつながりが断たれた）。
    /// </summary>
    private void BreakNeck(BoneBreak broken)
    {
        var head = broken.Part.Body.BodyId;
        var stub = broken.Fragment?.Body.BodyId;
        var index = _joints.FindIndex(j => j.Joint == HumanoidRagdoll.RagdollJoint.Neck);
        if (index < 0 || _joints[index].ChildPart != head || _joints[index].ParentPart < 0)
        {
            return; // 首はもう分かれている（2 度目の折れは見ない）
        }

        var joint = _joints[index];
        var anchor = _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA ?? _world.GetState(head).Position;
        foreach (var id in joint.AllConstraintIds)
        {
            if (_world.HasConstraint(id))
            {
                _world.RemoveConstraint(id);
            }
        }

        if (_world.HasConstraint(_neck))
        {
            _world.RemoveConstraint(_neck);
        }

        // つながりを外した頭は、静かに立っていた体の一部としてすでに眠りの候補だったので、そのままだと空中で眠って落ちない。自分の速度を書き直して起こす。
        _world.SetSleepThreshold(head, -1f); // 眠らせない
        var before = _world.GetState(head);
        _world.SetLinearVelocity(head, before.LinearVelocity + new Vector3(0f, -0.0168f, 0f)); // 速度が変わらないと起きない

        if (stub is { } neck)
        {
            // 首の側の破片は、首の関節があった所で胴に溶接する（玉継手 + 向きを固定するサーボ。固さは肉のつなぎと同じ速さ、力は十分に大きく）。
            var c = _world.GetState(Parts.Chest);
            var n = _world.GetState(neck);
            var socket = _world.AddBallSocket(Parts.Chest, neck,
                Vector3.Transform(anchor - c.Position, Quaternion.Conjugate(c.Orientation)),
                Vector3.Transform(anchor - n.Position, Quaternion.Conjugate(n.Orientation)),
                frequency: _tuning.FractureLinkHz, dampingRatio: 1f);
            var weld = _world.AddAngularServo(Parts.Chest, neck, Quaternion.Concatenate(n.Orientation, Quaternion.Conjugate(c.Orientation)),
                _tuning.FractureLinkHz, 1f, _tuning.ArmServoMaxSpeed, 0f, _tuning.NeckWeldTorque * _tuning.TorqueScale);
            _joints[index] = joint with { ChildPart = neck, PrimaryConstraintId = socket, TorqueConstraintId = socket, AllConstraintIds = [socket, weld] };
            SeparateCollisions(neck, head); // 頭は胴・腕・床・相手とぶつかる。首の側の破片との間は切り口で接しているのでぶつけない
            if (broken.Hangs)
            {
                Link(neck, head, broken.Point, broken.TearForce, broken.BendTorque, broken.Bridge);
            }
        }

        if (stub is null)
        {
            _joints[index] = joint with { ParentPart = -1, PrimaryConstraintId = -1, TorqueConstraintId = -1, AllConstraintIds = [] };
        }

        if (!HangsByFlesh(head))
        {
            // 肉がつなぐ見込みでも、つなぎが作れなかった（Link は断面が 0 なら作らない）なら、頭は離れている。
            _detached.Add(head);
            // 頭の箱は首の関節の所で胴の箱と重なっている。離れた頭が胴に押し出されて飛ばないよう、胴とはぶつけない（床・相手とはぶつかる）。
            _world.SetPairCollisionEnabled(head, Parts.Chest, false);
            Die("neck");
        }
    }

    /// <summary>折れた骨の両側をつないでいる肉（<see cref="Break"/>）: 体に近い側の部位、破片、玉継手、向きのバネ。</summary>
    private readonly record struct FleshLink(int Stub, int Fragment, int Socket, int Spring, float TearForce, float BendTorque, FleshBridge? Bridge, float FullHz);

    private readonly List<FleshLink> _fleshLinks = [];

    /// <summary>骨が折れて、肉だけでつながっている所の数（調べもの・表示用）。</summary>
    public int Fractures => _fleshLinks.Count;

    /// <summary>折れた所の破片がまだ肉でつながっているか。</summary>
    public bool HangsByFlesh(int fragment) => _fleshLinks.Exists(l => l.Fragment == fragment);

    /// <summary>
    /// 折れた骨の両側を、切れ目をまたいで残った肉でつなぐ: やわらかい玉継手（裂ける力を超えたら千切れる）と、駆動の無い弱い向きのバネ
    /// （目標は今のまっすぐな向き。肉の断面が曲げで持ちこたえるトルクまでしか出さない）。
    /// </summary>
    private void JoinByFlesh(int stub, int fragment, BoneBreak broken) => Link(stub, fragment, broken.Point, broken.TearForce, broken.BendTorque, broken.Bridge);

    private void Link(int stub, int fragment, Vector3 point, float tear, float bend, FleshBridge? bridge)
    {
        var section = bridge?.Measure();
        if (section is { Count: 0 })
        {
            return;
        }
        var a = _world.GetState(stub);
        var b = _world.GetState(fragment);
        var socket = _world.AddBallSocket(stub, fragment,
            Vector3.Transform(point - a.Position, Quaternion.Conjugate(a.Orientation)),
            Vector3.Transform(point - b.Position, Quaternion.Conjugate(b.Orientation)),
            frequency: _tuning.FractureLinkHz, dampingRatio: 1f);
        _world.MakeBreakable(socket, section?.Tear ?? tear);
        var relative = Quaternion.Concatenate(b.Orientation, Quaternion.Conjugate(a.Orientation));
        var fullHz = FractureSpringHz(fragment, point);
        // 肉の柱を並列のせん断ばねとして扱う: k は断面積に比例、Hz は sqrt(k) に比例。
        var spring = _world.AddAngularServo(stub, fragment, relative, fullHz * MathF.Sqrt(section?.Fraction ?? 1f), 1f, _tuning.ArmServoMaxSpeed, 0f, section?.Bend ?? bend);
        _fleshLinks.Add(new FleshLink(stub, fragment, socket, spring, tear, bend, bridge, fullHz));
    }

    /// <summary>
    /// 折れた骨をつなぐ向きのバネの固有振動数 [Hz]: 折れた先（<paramref name="fragment"/> と、関節でそこにぶら下がる部位）を、折れ目
    /// <paramref name="point"/> を支点に重心へ集めた振り子として見て、水平に突き出したとき自分の重さで <see cref="FighterTuning.FractureSagRadians"/>
    /// だけたわむバネ: k = m g d / θ。
    /// </summary>
    private float FractureSpringHz(int fragment, Vector3 point)
    {
        const float Gravity = 9.81f;
        var mass = 0f;
        var moment = Vector3.Zero;
        var hanging = HangingFrom(fragment);
        // 折れた先の手にはめている物（グローブ）も、折れた先の重さ（握った武器はやがて抜けるので数えない）。
        foreach (var id in hanging.Concat(_deadGrips.Where(g => g.Worn && hanging.Contains(g.Hand)).Select(g => g.Held)).ToList())
        {
            var m = _world.GetMass(id);
            mass += m;
            moment += _world.GetState(id).Position * m;
        }

        var lever = mass > 0f ? Vector3.Distance(moment / mass, point) : 0f;
        // 欲しいバネ定数 k = m g d / θ。向きのバネ（角度のサーボ）の固さは、つないだ剛体の重心まわりの慣性で数える（k = I ω²）ので、
        // 折れた先の剛体の、骨の軸に直角な向きの慣性モーメントで振動数へ直す。
        var stiffness = mass * Gravity * lever / MathF.Max(1e-3f, _tuning.FractureSagRadians);
        var inertia = _world.GetLocalInertiaDiagonal(fragment);
        var across = MathF.Max(1e-7f, MathF.Max(inertia.Y, inertia.Z));
        return MathF.Sqrt(stiffness / across) / (2f * MathF.PI);
    }

    /// <summary>剛体 <paramref name="root"/> と、関節でそこから先にぶら下がる部位（体の関節の親子をたどる）。</summary>
    private List<int> HangingFrom(int root)
    {
        var parts = new List<int> { root };
        for (var i = 0; i < parts.Count; i++)
        {
            foreach (var joint in _joints)
            {
                if (joint.ParentPart == parts[i] && !parts.Contains(joint.ChildPart))
                {
                    parts.Add(joint.ChildPart);
                }
            }
        }

        return parts;
    }

    /// <summary>
    /// 部位 <paramref name="part"/> が（もう一度）切れた: 前の骨折でそこにぶら下がっていた肉のつなぎは、切れ目より先（前の切れ目は今の切れ目より
    /// 遠い）なので、新しい破片 <paramref name="fragment"/> へ付け替える。破片が無ければ外す（ぶら下がっていた先は落ちる）。
    /// </summary>
    private void MoveFleshLinks(int part, int? fragment)
    {
        for (var i = _fleshLinks.Count - 1; i >= 0; i--)
        {
            var link = _fleshLinks[i];
            if (link.Stub != part)
            {
                continue;
            }

            var point = _world.GetJointAnchors(link.Socket)?.AnchorA;
            foreach (var id in new[] { link.Socket, link.Spring })
            {
                if (_world.HasConstraint(id))
                {
                    _world.RemoveConstraint(id, forget: true);
                }
            }

            _fleshLinks.RemoveAt(i);
            if (fragment is { } to && point is { } at)
            {
                var next = Voxels?.Fragments.FirstOrDefault(p => p.Body.BodyId == to)?.Body;
                Link(to, link.Fragment, at, link.TearForce, link.BendTorque, next is null ? link.Bridge : link.Bridge?.MoveStub(next));
            }
        }
    }

    /// <summary>
    /// 力の抜けた手（<paramref name="arm"/>）がまだ握っている物・はめた物で、部位 <paramref name="part"/> に付いているものを、手の今の剛体
    /// （<see cref="Arm.GloveBody"/>）へ付け替える。<paramref name="handGone"/> なら手が無いので放す。
    /// </summary>
    private void MoveHeldBy(int part, Arm arm, bool handGone)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            var grip = _deadGrips[i];
            if (grip.Hand != part || arm.GloveBody == part && !handGone)
            {
                continue;
            }

            if (_world.HasConstraint(grip.Socket))
            {
                _world.RemoveConstraint(grip.Socket, forget: true);
            }

            if (handGone)
            {
                _deadGrips.RemoveAt(i);
                continue;
            }

            var link = _world.AddBallSocket(arm.GloveBody, grip.Held, arm.GloveLocal, grip.HeldLocal, frequency: 17.87f, dampingRatio: 1f);
            _deadGrips[i] = grip with { Socket = link, Hand = arm.GloveBody };
        }
    }

    /// <summary>
    /// 力の抜けた手が、まだ握っている・はめている物 <paramref name="itemBody"/> の、手の剛体（無ければ null）と、はめた物か。握った人として
    /// 数えない（その手は駆動しない）が、本人の手に付いているので、はめた物は本人を打たず、握った物は手の剛体を打たない。
    /// </summary>
    public (int Hand, bool Worn)? DeadHandOn(int itemBody)
    {
        foreach (var grip in _deadGrips)
        {
            if (grip.Held == itemBody && _world.HasConstraint(grip.Socket))
            {
                return (grip.Hand, grip.Worn);
            }
        }

        return null;
    }

    /// <summary>肉が千切れた所（玉継手が裂ける力を超えて外れた）は、向きのバネも外す（遠い側は落ちる）。</summary>
    private void WatchFleshLinks()
    {
        for (var i = _fleshLinks.Count - 1; i >= 0; i--)
        {
            var link = _fleshLinks[i];
            var section = link.Bridge?.Measure();
            if (_world.HasConstraint(link.Socket) && section is not { Count: 0 })
            {
                if (section is { } left)
                {
                    _world.MakeBreakable(link.Socket, left.Tear);
                    _world.SetAngularServoSettings(link.Spring, link.FullHz * MathF.Sqrt(left.Fraction), left.Bend);
                }
                continue;
            }

            if (_world.HasConstraint(link.Socket))
            {
                _world.RemoveConstraint(link.Socket, forget: true);
            }

            if (_world.HasConstraint(link.Spring))
            {
                _world.RemoveConstraint(link.Spring, forget: true);
            }

            _fleshLinks.RemoveAt(i);
            if (link.Fragment == Parts.Head)
            {
                // 首をつないでいた肉が千切れた（裂ける力を超えた・肉が削られきった）: 頭が離れた。
                _detached.Add(Parts.Head);
                Die("neck");
            }
        }
    }

    /// <summary>力の抜けていく手が、まだ握っている物: つないでいる玉継手、握っている物の剛体、握りが抜け始めてからの時間。</summary>
    /// <param name="Socket">手と物をつなぐ玉継手。</param>
    /// <param name="Held">握っている（はめている）物の剛体。</param>
    /// <param name="Hand">手が付いている剛体（前腕、前腕が切れたらその先の破片）。</param>
    /// <param name="HeldLocal">握る所（物のローカル）。手が別の剛体へ移ったら、つなぎ直すのに使う。</param>
    /// <param name="Since">握りが抜け始めてからの時間 [s]。</param>
    /// <param name="Worn">はめた物（握っているのではないので、抜けない）。</param>
    /// <param name="Side">どちらの腕の手か（腕が生え直して手の剛体が変わっても、握っている元の手を見分ける）。</param>
    private readonly record struct DeadGrip(int Socket, int Held, int Hand, Vector3 HeldLocal, float Since, bool Worn, Hand Side);

    private readonly List<DeadGrip> _deadGrips = [];

    /// <summary>使えなくなった腕の手が、まだ握っている武器の数（はめた物は数えない。調べもの用）。</summary>
    public int DeadGrips => _deadGrips.Count(g => !g.Worn);

    /// <summary>
    /// 腕 <paramref name="arm"/> が駆動しなくなった: 手首の筋肉は外す。握っていた武器（添えていた武器）は、手が付いている剛体（前腕、
    /// 前腕が切れたらその先の破片）につないだまま、力の抜けていく握りとして残す（<see cref="RelaxDeadGrips"/>）。はめた物は手に付いたまま
    /// （握っているのではない）。<paramref name="handGone"/> なら、握る手そのものが無い（すぐ放す）。両手で持っていれば、もう一方の手は:
    /// こちらが利き手なら添えるのをやめ（利き手の指令が無くなる）、こちらが添えた手なら片手で持つ。
    /// </summary>
    private void LoosenGrip(Arm arm, bool handGone)
    {
        var other = _arms[1 - (int)arm.Hand];
        if (other.Support is { } otherSupport && otherSupport.Main == arm.Hand)
        {
            other.ReleaseSupport(_world); // 利き手が使えなくなった: 添えていた手も放す
        }

        int body, socket;
        Vector3 grip;
        int? wrist;
        var worn = arm.Glove;
        if (arm.Held is { Socket: { } heldSocket } held)
        {
            (body, socket, grip, wrist) = (held.Body, heldSocket, held.GripLocal, held.Wrist);
        }
        else if (arm.Support is { Socket: { } supportSocket } support)
        {
            (body, socket, grip, wrist) = (support.Body, supportSocket, support.GripLocal, support.Wrist);
            var main = _arms[(int)support.Main];
            if (main.Held is not null && !main.Severed)
            {
                // 添えていた手が使えなくなった: 利き手は片手で持つ（手首のバネが 1/3）。
                main.WristShare = _tuning.OneHandWristShare;
                main.SetWristStrength(_world, _tuning, main.LastWristScale);
            }
        }
        else
        {
            arm.Unwield(_world);
            arm.ReleaseSupport(_world); // 握る前に添えに行っていた手
            return;
        }

        if (wrist is { } w && _world.HasConstraint(w))
        {
            _world.RemoveConstraint(w, forget: true);
        }

        if (_world.HasConstraint(socket))
        {
            _world.RemoveConstraint(socket, forget: true);
        }

        arm.Abandon();
        if (handGone)
        {
            return;
        }

        arm.WornLoose |= worn;

        // 手が付いている剛体（前腕、前腕が切れたら破片）と握る所を、つなぎ直す（切れた前腕の切り株の側に残った玉継手は、空を握っている）。
        var link = _world.AddBallSocket(arm.GloveBody, body, arm.GloveLocal, grip, frequency: 17.87f, dampingRatio: 1f);
        _deadGrips.Add(new DeadGrip(link, body, arm.GloveBody, grip, 0f, worn, arm.Hand));
    }

    /// <summary>
    /// 力の抜けていく手の握り: 持ちこたえる力は掴みの強さから exp(−t / <see cref="FighterTuning.DeadGripRelaxSeconds"/>) で落ちる。
    /// その力を超えて引かれたら（振られる武器・ぶら下がる腕の重さ）抜ける。手と武器の軽い方の重さも支えられなくなったら、止まっていても抜ける。
    /// </summary>
    private void RelaxDeadGrips(float dt)
    {
        for (var i = _deadGrips.Count - 1; i >= 0; i--)
        {
            if (_deadGrips[i].Worn)
            {
                continue; // はめた物は手に付いたまま
            }

            var grip = _deadGrips[i] with { Since = _deadGrips[i].Since + dt };
            var hold = _tuning.GrabBreakForce * MathF.Exp(-grip.Since / MathF.Max(1e-3f, _tuning.DeadGripRelaxSeconds));
            if (!_world.HasConstraint(grip.Socket) || !GripHolds(hold, _world.GetMass(grip.Held), _world.GetMass(grip.Hand)))
            {
                if (_world.HasConstraint(grip.Socket))
                {
                    _world.RemoveConstraint(grip.Socket, forget: true);
                }

                _deadGrips.RemoveAt(i);
                continue;
            }

            _world.MakeBreakable(grip.Socket, hold);
            _deadGrips[i] = grip;
        }
    }

    /// <summary>
    /// 握りが物を保持できるか: 握りが持ちこたえる力 <paramref name="hold"/> [N] が、手と物の軽い方の重さ以上（力の抜けていく手が武器を落とす式。
    /// <see cref="RelaxDeadGrips"/> と、休みに武器を支給するかの判断 <see cref="CanHoldWeapon"/> が同じ式を通る: CLAUDE.md §1.5）。
    /// </summary>
    private static bool GripHolds(float hold, float heldMass, float handMass)
    {
        const float Gravity = 9.81f;
        return hold >= MathF.Min(heldMass, handMass) * Gravity;
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が、質量 <paramref name="mass"/> [kg] の武器を保持できるか（休みの武器の支給: <see cref="BoxingGame"/>）。
    /// 腕が駆動していて（切り落とされていない・手がある・前腕が体に付いている）、握りが持ちこたえる力（掴みの強さ
    /// <see cref="FighterTuning.GrabBreakForce"/> × 前腕の筋肉の残り。神経の働きも掛ける）が、手と武器の軽い方の重さを支えられる
    /// （力の抜けていく手が武器を落とすのと同じ式 <see cref="GripHolds"/>）。
    /// </summary>
    public bool CanHoldWeapon(Hand hand, float mass)
    {
        var arm = _arms[(int)hand];
        if (IsDead || arm.Severed || arm.HandGone || _detached.Contains(arm.Forearm))
        {
            return false;
        }

        return GripHolds(_tuning.GrabBreakForce * Remaining(arm.Forearm, felt: true), mass, _world.GetMass(arm.GloveBody));
    }

    /// <summary>
    /// 切り落とされた破片と、それにぶら下がって外れた部位は、体の自己衝突の除外から出す: 体（と相手と床）にぶつかるようにし、
    /// 互いの間と、破片と体に残った切り株の間だけはぶつけない（つながっている・切り口で接している）。
    /// </summary>
    private void SeparateCollisions(int stub, int? fragment)
    {
        var loose = fragment is { } piece ? _detached.Append(piece).ToList() : [.. _detached];
        foreach (var id in loose)
        {
            _world.SetCollisionGroup(id, null);
        }

        for (var a = 0; a < loose.Count; a++)
        {
            for (var b = a + 1; b < loose.Count; b++)
            {
                _world.SetPairCollisionEnabled(loose[a], loose[b], false);
            }
        }

        if (fragment is { } cut)
        {
            _world.SetPairCollisionEnabled(cut, stub, false);
        }
    }

    /// <summary>2 つの部位をつなぐ筋肉（腕・脚のサーボ）を外す。</summary>
    private void RemoveServosBetween(int a, int b)
    {
        int[] servos = [_legs.LeftHip, _legs.RightHip, _legs.LeftKnee, _legs.RightKnee, _legs.LeftAnkle, _legs.RightAnkle,
            _arms[0].ShoulderServo, _arms[0].ElbowServo, _arms[1].ShoulderServo, _arms[1].ElbowServo,
            .. _rearLegs.SelectMany(l => new[] { l.HipServo, l.KneeServo, l.AnkleServo })];
        foreach (var servo in servos)
        {
            if (_world.GetConstraintBodies(servo) is { } bodies && ((bodies.BodyA == a && bodies.BodyB == b) || (bodies.BodyA == b && bodies.BodyB == a)))
            {
                _world.RemoveConstraint(servo);
            }
        }
    }

    private bool Changed(int slot, float value)
    {
        if (MathF.Abs(_servoSettings[slot] - value) <= 0.005f * MathF.Max(1e-3f, MathF.Abs(value)))
        {
            return false;
        }

        _servoSettings[slot] = value;
        return true;
    }

    // P-002: 骨盤 1 点に掛けると質量比で発散しやすいので、骨盤と胸へ質量比で配分する。
    private void ApplySharedImpulse(Vector3 impulse)
    {
        if (UsesHipDrive && Parts.Abdomen is { } abdomen && !_detached.Contains(abdomen) && !_detached.Contains(Parts.Chest))
        {
            // 腰から打つ体: 水平の力（脚と床が腰を運ぶ）は骨盤だけへ。上体は背骨の関節で付いてくる（遅れ・慣性は物理で出る）。
            // 縦の支え（立つ近道のホバー）は胴の 3 つへ質量の比で分ける（上体の重さを背骨の関節に吊らせない）。
            var p = _world.GetMass(Parts.Pelvis);
            var a = _world.GetMass(abdomen);
            var c = _world.GetMass(Parts.Chest);
            var sum = p + a + c;
            var lift = new Vector3(0f, impulse.Y, 0f);
            BodyImpulse(Parts.Pelvis, (impulse - lift) + (lift * (p / sum)));
            BodyImpulse(abdomen, lift * (a / sum));
            BodyImpulse(Parts.Chest, lift * (c / sum));
            return;
        }

        var pelvisMass = _world.GetMass(Parts.Pelvis);
        var chestMass = _world.GetMass(Parts.Chest);
        var total = pelvisMass + chestMass;
        BodyImpulse(Parts.Pelvis, impulse * (pelvisMass / total));
        BodyImpulse(Parts.Chest, impulse * (chestMass / total));
    }

    private bool TryFindGround(out float height)
    {
        var pelvis = _world.GetState(Parts.Pelvis).Position;
        // リングもロープも静的。自分や相手の体（動的）は地面とみなさない。
        var hit = _world.Raycast(pelvis, -Vector3.UnitY, _standHeight * 3f, includeStatics: true, includeKinematics: false, includeDynamics: false);
        height = hit is { } h ? pelvis.Y - h.Point.Y : 0f;
        return hit is not null;
    }

    private Vector3 UpOf(int body) => Vector3.Transform(Vector3.UnitY, _world.GetState(body).Orientation);

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private static float Ramp(float from, float to, float elapsed, float duration)
        => Lerp(from, to, duration <= 0f ? 1f : Math.Clamp(elapsed / duration, 0f, 1f));

    private static Vector3 ClampLength(Vector3 v, float max)
    {
        var length = v.Length();
        return length > max ? v * (max / length) : v;
    }

    /// <summary>つま先の剛体と、母指球の蝶番のサーボ（Aigis の Left = 本人の右 / Right = 本人の左）。</summary>
    private readonly record struct ToeParts(int AigisLeft, int AigisRight, int AigisLeftServo, int AigisRightServo, int AigisLeftHinge = -1, int AigisRightHinge = -1);

    /// <summary>
    /// 1 本の脚（腿・すね・かかと側の足・つま先）と、IK に使う立った形の寸法（関節の位置から測る）。
    /// </summary>
    private static bool FiniteLegTarget(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private sealed class Leg
    {
        public LegCommand? Command { get; set; }
        public bool AigisLeft { get; private init; }
        public int Heel { get; private init; }
        public int Toe { get; private init; }
        public int HipServo { get; private init; }
        public int KneeServo { get; set; }
        public int AnkleServo { get; set; }
        public int ToeServo { get; private init; }
        public int? Coxa { get; private init; }
        public int? CoxaServo { get; private init; }

        /// <summary>かかと側の足 ↔ つま先の蝶番（母指球の位置の拘束）の拘束 ID（<see cref="FighterTuning.ToeHingeHz"/> のバネ）。</summary>
        public int ToeHinge { get; private init; } = -1;

        /// <summary>股・膝・足首の位置の拘束（<see cref="HumanoidRagdoll.JointGroup.PrimaryConstraintId"/>）。</summary>
        public int HipConstraint { get; private init; } = -1;

        public int KneeConstraint { get; private init; } = -1;

        public int AnkleConstraint { get; private init; } = -1;

        /// <summary>骨盤 ↔ 基節の蝶番（骨盤の Z 軸まわり）の拘束 ID。基節を持たない脚では null。</summary>
        public int? CoxaHinge { get; private init; }
        public Vector3 DriveForce { get; set; }
        public Vector3 PivotOnCoxa { get; private init; }

        /// <summary>腿が回る中心（骨盤のローカル）。</summary>
        public Vector3 PivotOnPelvis { get; private init; }

        /// <summary>立った形での、股の中心 → 膝（骨盤のローカル）。</summary>
        public Vector3 ThighToKnee { get; private init; }

        public float ShinLength { get; private init; }

        /// <summary>足首（かかと側の足のローカル）。</summary>
        public Vector3 AnkleOnHeel { get; private init; }

        /// <summary>母指球（かかと側の足のローカル）。</summary>
        public Vector3 BallOnHeel { get; private init; }

        /// <summary>かかとの点（かかと側の足のローカル。<see cref="FootPoint.Heel"/>）。</summary>
        public Vector3 HeelOnHeel { get; private init; }

        /// <summary>直前の歩で PD 力で引いた足の点（変わったら目標の速さを出し直す）。</summary>
        public Vector3 DrivenPoint { get; set; }

        /// <summary>最後の IK で、足首の目標までの距離 / 伸ばしきった脚の長さ（1 を超えたら届いていない）。</summary>
        public float ReachRatio { get; set; }

        /// <summary>前のステップの足首の目標（目標の速度を足首の PD のフィードフォワードに使う）。</summary>
        public Vector3 LastTarget { get; set; }

        /// <summary>足首の曲げの目標 [rad]（調べもの用）。</summary>
        public float AnkleTarget { get; set; }

        /// <summary>前のステップの足首の目標と実際の差（調べもの用）。</summary>
        public Vector3 LastError { get; set; }
        public bool HasTarget { get; set; }

        /// <summary>直前の歩で膝の制御で動かした（<see cref="LastTarget"/> が膝の目標）。</summary>
        public bool KneeDriven { get; set; }

        public int Shin { get; private init; }

        /// <summary>腿（骨盤側の体）と、その上の膝の位置（腿のローカル）。膝の制御点（<see cref="LegCommand.KneeLocal"/>）が引く点。</summary>
        public int Thigh { get; private init; }

        public Vector3 KneeOnThigh { get; private init; }

        public static Leg Create(PhysicsWorld world, HumanoidRagdoll.Parts parts, IReadOnlyList<HumanoidRagdoll.JointGroup> joints, HumanoidRagdoll.HalfExtents half,
            bool aigisLeft, int toe, int toeServo, int hipServo, int kneeServo, int ankleServo, CoxaRig? coxa = null, int toeHinge = -1)
        {
            Vector3 Anchor(HumanoidRagdoll.RagdollJoint kind, int childId)
            {
                var joint = joints.Single(j => j.Joint == kind && j.ChildPart == childId);
                return world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA
                    ?? throw new InvalidOperationException($"HumanoidRagdoll's {kind} joint has no anchor.");
            }

            int Constraint(HumanoidRagdoll.RagdollJoint kind, int childId) => joints.Single(j => j.Joint == kind && j.ChildPart == childId).PrimaryConstraintId;

            var thighId = aigisLeft ? parts.LeftThigh : parts.RightThigh;
            var shinId = aigisLeft ? parts.LeftShin : parts.RightShin;
            var heelId = aigisLeft ? parts.LeftFoot : parts.RightFoot;
            var pivot = Anchor(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftHip : HumanoidRagdoll.RagdollJoint.RightHip, thighId);
            var knee = Anchor(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftKnee : HumanoidRagdoll.RagdollJoint.RightKnee, shinId);
            var ankle = Anchor(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftAnkle : HumanoidRagdoll.RagdollJoint.RightAnkle, heelId);
            var pelvis = world.GetState(parts.Pelvis);
            var inverse = Quaternion.Conjugate(pelvis.Orientation);
            var heel = world.GetState(heelId);
            var thighState = world.GetState(thighId);
            var hipParent = coxa is { } root ? world.GetState(root.Body) : pelvis;
            return new Leg
            {
                AigisLeft = aigisLeft,
                Thigh = thighId,
                KneeOnThigh = Vector3.Transform(knee - thighState.Position, Quaternion.Conjugate(thighState.Orientation)),
                Shin = shinId,
                Heel = heelId,
                Toe = toe,
                HipServo = hipServo,
                KneeServo = kneeServo,
                AnkleServo = ankleServo,
                ToeServo = toeServo,
                ToeHinge = toeHinge,
                HipConstraint = Constraint(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftHip : HumanoidRagdoll.RagdollJoint.RightHip, thighId),
                KneeConstraint = Constraint(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftKnee : HumanoidRagdoll.RagdollJoint.RightKnee, shinId),
                AnkleConstraint = Constraint(aigisLeft ? HumanoidRagdoll.RagdollJoint.LeftAnkle : HumanoidRagdoll.RagdollJoint.RightAnkle, heelId),
                Coxa = coxa?.Body,
                CoxaServo = coxa?.Servo,
                CoxaHinge = coxa?.Hinge,
                PivotOnCoxa = Vector3.Transform(pivot - hipParent.Position, Quaternion.Conjugate(hipParent.Orientation)),
                PivotOnPelvis = Vector3.Transform(pivot - pelvis.Position, inverse),
                ThighToKnee = Vector3.Transform(knee - pivot, inverse),
                ShinLength = Vector3.Distance(knee, ankle),
                AnkleOnHeel = Vector3.Transform(ankle - heel.Position, Quaternion.Conjugate(heel.Orientation)),
                BallOnHeel = FootGeometry.ContactOnHeel(half.Foot, coxa.HasValue),
                HeelOnHeel = FootGeometry.HeelOnHeel(half.Foot),
                DrivenPoint = Vector3.Transform(ankle - heel.Position, Quaternion.Conjugate(heel.Orientation)),
            };
        }
    }

    /// <summary>投げの成立（投げた手・投げられた相手）。</summary>

    /// <summary>
    /// 1 回の再生の抽選（<see cref="Regrow"/>）の結果: 戻したセルの数、芽から生え直し始めた部位（剛体）、古い中身を写して床に残した破片（剛体）。
    /// </summary>
    internal readonly record struct RegrowReport(int Restored, IReadOnlyList<int> Rebudded, IReadOnlyList<int> NewPieces);

    /// <summary>片腕ぶんのサーボ・IK・拳 PD の状態。</summary>
    private sealed class Arm
    {
        private Vector3 _previousTarget;
        private Vector3 _targetVelocity;

        /// <summary>拳を引く筋肉の 6 つのまとまり（胸のフレームの ±X・±Y・±Z）の活性化 0..1（<see cref="ArmMuscle"/>）。</summary>
        private readonly float[] _activation = new float[ArmMuscle.Groups];

        /// <summary>拳を引く筋肉の活性化（調べもの・テスト用）。</summary>
        internal ReadOnlySpan<float> Activation => _activation;
        private Vector3 _previousLocalTarget;
        private Vector3 _effortVelocity;
        private bool _hasPrevious;
        private Vector3 _leadVelocity;

        private Arm(Hand hand)
        {
            Hand = hand;
        }

        public Hand Hand { get; }

        /// <summary>この腕の筋肉の酸素のまとまり（<see cref="MuscleRegion"/>。番号は <see cref="Hand"/> と同じ）。</summary>
        public MuscleRegion Region => (MuscleRegion)(int)Hand;

        /// <summary>
        /// 拳の目標が予定の軌道より先へ走っている量 [m]。体の動きから移った運動量で走り出し、体へつなぐバネで戻る
        /// （<see cref="Fighter.TransferBodyMotion"/>）。腕はこの先の目標を筋肉の力の範囲で追うので、拳が速く出る。
        /// </summary>
        public Vector3 Lead { get; private set; }

        /// <summary>返しの拳を出し始めた瞬間の体幹の運動エネルギーのうち、まだ拳へ渡していない分 [J]（出していない間は null）。</summary>
        public float? BodyStore { get; set; }

        /// <summary>肘打ちの間の、肘の点の目標（体フレーム。<see cref="HandCommand.ElbowTarget"/>）。null なら肘は出していない。</summary>
        public Vector3? ElbowAim { get; set; }

        /// <summary>目標の先走りの、拳の目標へ向かう向きの速さ [m/s]。</summary>
        public float LeadSpeedAlong(Vector3 direction) => Vector3.Dot(_leadVelocity, direction);

        /// <summary>体の動きから移った速さを、目標の先走りに足す。</summary>
        public void KickLead(Vector3 velocityChange) => _leadVelocity += velocityChange;

        /// <summary>目標の先走りを、体へつなぐバネ（固有振動数 <paramref name="hz"/>、減衰比 <paramref name="damping"/>）で戻す。</summary>
        public void UpdateLead(float hz, float damping, float dt)
        {
            var omega = 2f * MathF.PI * hz;
            _leadVelocity += ((-omega * omega * Lead) - (2f * damping * omega * _leadVelocity)) * dt;
            Lead += _leadVelocity * dt;
        }
        /// <summary>この腕の肩がある側（体のローカル X 符号）。</summary>
        public float Side => Hand.LocalSide();
        public int UpperArm { get; private init; }
        public int Forearm { get; private init; }
        public float ShoulderTorqueFactor { get; private set; } = 1f;
        public float ElbowTorqueFactor { get; private set; } = 1f;
        public int ShoulderServo { get; private init; }
        public int ElbowServo { get; private set; }

        /// <summary>作ったときの拳の所（前腕のローカル）。生え直した腕は、ここに拳を付け直す。</summary>
        public Vector3 HomeGloveLocal { get; private init; }

        public Vector3 ShoulderOnChest { get; private init; }
        public Vector3 ShoulderCenterOnChest { get; private init; }
        public Vector3 GloveLocal { get; private set; }

        /// <summary>グローブが付いている剛体（はじめは前腕。前腕が切れたら、その先の破片）。</summary>
        public int GloveBody { get; private set; }

        /// <summary>切り落とされた（もう駆動しない）。</summary>
        public bool Severed { get; set; }

        /// <summary>
        /// 腕が生え直した（上腕・前腕の骨が元の両端までつながり、前腕が体に付いている: <see cref="Fighter.RestoreLimbs"/>）: また駆動する腕に戻す。
        /// 拳は作ったときの所（前腕）に付け直す。はめていた物・握っていた物は古い手と一緒に床に残っている（戻さない）。肘の筋肉（サーボ）が
        /// 外れていれば、作ったときと同じに付け直す。
        /// </summary>
        public void Restore(PhysicsWorld world, FighterTuning tuning, bool keepHand = false)
        {
            Severed = false;
            HandGone = false;
            WornLoose = false;
            Glove = false;
            WornLever = false;
            OneHandHandle = false;
            Bare = false;
            SlideSpan = null;
            WristShare = 1f;
            if (!keepHand)
            {
                AttachGlove(Forearm, HomeGloveLocal); // 骨がつながった前腕は、手は破片の先に付いたまま（今の手の所）
            }

            if (!world.HasConstraint(ElbowServo))
            {
                AddElbowServo(world, tuning);
            }
        }

        /// <summary>肘の筋肉（上腕と前腕の間のひねりのサーボ）を、作ったとき（<see cref="Create"/>）と同じに付ける。</summary>
        public void AddElbowServo(PhysicsWorld world, FighterTuning tuning, int? upper = null)
        {
            // 肘の基底は物理的な側で決まる（+X 側の腕が Mirrored / HumanoidRagdoll.BuildCore と同じ）。上腕が折れてつながった腕は、肘を受ける破片との間に付ける。
            var basis = Side > 0f ? HumanoidRagdoll.YAxisTwistBasisMirrored : HumanoidRagdoll.YAxisTwistBasis;
            ElbowServo = world.AddTwistServo(upper ?? UpperArm, Forearm, basis, basis, 0f, tuning.ArmServoHz, 1f, tuning.ArmMuscleSpeed, 0f, tuning.ElbowMaxTorque * tuning.TorqueScale);
        }

        public void AttachGlove(int body, Vector3 local)
        {
            GloveBody = body;
            GloveLocal = local;
        }
        public float UpperLength { get; private init; }
        public float LowerLength { get; private init; }

        /// <summary>肘の関節の点（前腕のローカル）。拳を引く筋肉の肘の角度は、今の拳の点（はめる物・握った物で動く）とこの点の距離で数える。</summary>
        public Vector3 ElbowOnForearm { get; private init; }
        public Vector3 LastTarget { get; private set; }

        /// <summary>指令どおりの拳の目標（先走りを足す前）。</summary>
        public Vector3 PlannedTarget { get; private set; }
        public int? GrabConstraint { get; set; }
        public Fighter? Grabbed { get; set; }

        /// <summary>握っている武器: 剛体、拳とつなぐ玉継手、手首の筋肉（角度のサーボ）、前腕に沿わせたときの相対の向き。</summary>
        public HeldWeapon? Held { get; private set; }

        /// <summary>
        /// 武器を握る: 握る所を拳（グローブの位置）に重ね、ローカル X を前腕の先の向き（体から遠い向き）にして置き、玉継手で拳へ、
        /// 手首の筋肉で前腕へつなぐ。
        /// </summary>
        public void Wield(PhysicsWorld world, FighterTuning tuning, int body, Vector3 gripLocal)
        {
            var f = world.GetState(Forearm);
            // 前腕のローカル X × 腕の側 が体から遠い向き。武器の X をそれに合わせる（右手 = −X 側の腕は Y まわりに半回転）。
            var along = Side > 0f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
            var orientation = Quaternion.Concatenate(along, f.Orientation);
            var fist = GlovePosition(world);
            world.SetDynamicPose(body, fist - Vector3.Transform(gripLocal, orientation), orientation);
            world.SetLinearVelocity(body, f.LinearVelocity);
            var socket = world.AddBallSocket(Forearm, body, GloveLocal, gripLocal, frequency: 17.87f, dampingRatio: 1f);
            var wrist = world.AddAngularServo(Forearm, body, along, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Held = new HeldWeapon(body, gripLocal, socket, wrist, along, world.GetMass(body));
        }

        /// <summary>
        /// 落ちている武器を拾う: 武器は動かさず、拳との玉継手を今のずれ（<paramref name="gripLocal"/> の点と拳）のままつなぎ、手首の筋肉は
        /// 今の（前腕に対する）向きを目標にする。
        /// </summary>
        public void Grasp(PhysicsWorld world, FighterTuning tuning, int body, Vector3 gripLocal)
        {
            var socket = world.AddBallSocket(Forearm, body, GloveLocal, gripLocal, frequency: 17.87f, dampingRatio: 1f);
            var relative = Quaternion.Concatenate(world.GetState(body).Orientation, Quaternion.Conjugate(world.GetState(Forearm).Orientation));
            var wrist = world.AddAngularServo(Forearm, body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Held = new HeldWeapon(body, gripLocal, socket, wrist, relative, world.GetMass(body));
        }

        /// <summary>添えて握っていた手を、その握りのまま武器を握る手（利き手）にする（関節と手首の筋肉はそのまま）。</summary>
        public void PromoteSupport(PhysicsWorld world)
        {
            if (Support is not { Socket: not null } support)
            {
                return;
            }

            var along = Quaternion.Concatenate(world.GetState(support.Body).Orientation, Quaternion.Conjugate(world.GetState(Forearm).Orientation));
            Held = new HeldWeapon(support.Body, support.GripLocal, support.Socket, support.Wrist, along, world.GetMass(support.Body));
            Support = null;
        }

        /// <summary>手の中で滑らせられる範囲（武器のローカル X。滑らせられない武器・素手・グローブは null）。</summary>
        public (float Min, float Max)? SlideSpan { get; set; }

        /// <summary>いま武器を握っている（滑っていない）: 拳と武器をつなぐ玉継手がある。</summary>
        public bool Gripping => Held is { Socket: not null } || Support is { Socket: not null };

        /// <summary>この手の持ち物（利き手の武器・添えた武器）の剛体。</summary>
        public int? WeaponBody => Held?.Body ?? Support?.Body;

        /// <summary>握っている所の武器のローカル X（滑っている・握っていなければ null）。</summary>
        public float? GripX => Held is { Socket: not null } held ? held.GripLocal.X : Support is { Socket: not null } support ? support.GripLocal.X : null;

        /// <summary>握りを放して滑らせる（関節と手首の筋肉を外す。武器は手の物のまま）。</summary>
        public void SlideOff(PhysicsWorld world)
        {
            RemoveWrist(world);
            if (Held is { Socket: { } hs } held)
            {
                if (world.HasConstraint(hs))
                {
                    world.RemoveConstraint(hs, forget: true);
                }

                Held = held with { Socket = null };
            }
            else if (Support is { Socket: { } ss } support)
            {
                if (world.HasConstraint(ss))
                {
                    world.RemoveConstraint(ss, forget: true);
                }

                Support = support with { Socket = null, Reaching = false };
            }
        }

        /// <summary>武器の軸の X の所を握る（拳と武器を玉継手でつなぐ。手首の筋肉は <see cref="AddWrist"/> が別に付ける）。</summary>
        public void GripAt(PhysicsWorld world, float x)
        {
            var grip = new Vector3(x, 0f, 0f);
            if (Held is { Socket: null } held)
            {
                Held = held with { GripLocal = grip, Socket = world.AddBallSocket(Forearm, held.Body, GloveLocal, grip, frequency: 17.87f, dampingRatio: 1f) };
            }
            else if (Support is { Socket: null } support)
            {
                Support = support with { GripLocal = grip, Socket = world.AddBallSocket(Forearm, support.Body, GloveLocal, grip, frequency: 17.87f, dampingRatio: 1f), Reaching = false };
            }
        }

        /// <summary>握っている所を武器の軸に沿って X へずらす（玉継手のずれだけを変える）。</summary>
        public void MoveGrip(PhysicsWorld world, float x)
        {
            var grip = new Vector3(x, 0f, 0f);
            if (Held is { Socket: { } hs } held)
            {
                world.SetBallSocketOffsets(hs, GloveLocal, grip);
                Held = held with { GripLocal = grip };
            }
            else if (Support is { Socket: { } ss } support)
            {
                world.SetBallSocketOffsets(ss, GloveLocal, grip);
                Support = support with { GripLocal = grip };
            }
        }

        /// <summary>向きの指令が無い間に保つ、握った瞬間の棒の向き（体フレーム。手首の筋肉を付け直すと取り直す）。</summary>
        public Quaternion? HoldOrientation { get; set; }

        /// <summary>手首の筋肉（角度のサーボ）が付いている。</summary>
        public bool HasWrist => (Held?.Wrist ?? Support?.Wrist) is not null;

        /// <summary>手首の筋肉を外す。</summary>
        public void RemoveWrist(PhysicsWorld world)
        {
            HoldOrientation = null;
            if (Held is { Wrist: { } hw } held)
            {
                if (world.HasConstraint(hw))
                {
                    world.RemoveConstraint(hw, forget: true);
                }

                Held = held with { Wrist = null };
            }
            else if (Support is { Wrist: { } sw } support)
            {
                if (world.HasConstraint(sw))
                {
                    world.RemoveConstraint(sw, forget: true);
                }

                Support = support with { Wrist = null };
            }
        }

        /// <summary>手首の筋肉を付ける: 今の武器の（前腕に対する）向きを目標にする。握っていなければ何もしない。</summary>
        public void AddWrist(PhysicsWorld world, FighterTuning tuning)
        {
            if (!Gripping || HasWrist || WeaponBody is not { } body)
            {
                return;
            }

            HoldOrientation = null;
            var relative = Quaternion.Concatenate(world.GetState(body).Orientation, Quaternion.Conjugate(world.GetState(Forearm).Orientation));
            var wrist = world.AddAngularServo(Forearm, body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            if (Held is { } held)
            {
                Held = held with { Wrist = wrist };
            }
            else if (Support is { } support)
            {
                Support = support with { Wrist = wrist };
            }
        }

        /// <summary>握っている・添えている物を、つないだ関節はそのままに手放したことにする（呼び出し側が関節を引き取る）。</summary>
        public void Abandon()
        {
            Held = null;
            Support = null;
            SlideSpan = null;
        }

        /// <summary>武器を放す。</summary>
        public void Unwield(PhysicsWorld world)
        {
            if (Held is not { } held)
            {
                return;
            }

            foreach (var id in new[] { held.Socket, held.Wrist })
            {
                if (id is { } constraint && world.HasConstraint(constraint))
                {
                    world.RemoveConstraint(constraint, forget: true);
                }
            }

            Held = null;
            if (Support is null)
            {
                SlideSpan = null;
            }
        }

        /// <summary>
        /// 手首の筋肉: 武器を向きの目標（体フレームのローカル。null なら前腕に沿わせる）へ回す。目標は前腕に対する相対の向きにして
        /// サーボへ渡すので、手首が出せるトルクの上限で、武器の慣性モーメントに逆らって回る。
        /// </summary>
        public void DriveWrist(PhysicsWorld world, BodyFrame frame, Quaternion? orientationLocal)
        {
            var wrist = Held?.Wrist ?? Support?.Wrist;
            if (wrist is not { } id || !world.HasConstraint(id))
            {
                return;
            }

            var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, frame.YawRadians);
            if (orientationLocal is not { } local)
            {
                // 向きの指令が無ければ、握った手は前腕に沿わせ、添えた手は今の握りのまま。滑らせられる武器は、握った瞬間の（体フレームでの）向きを
                // 保つ（前腕が動いても、棒が体に対して同じ向きになるよう、毎歩目標を求め直す）。
                if (SlideSpan is not null && WeaponBody is { } body)
                {
                    HoldOrientation ??= Quaternion.Concatenate(world.GetState(body).Orientation, Quaternion.Conjugate(yaw));
                    local = HoldOrientation.Value;
                }
                else
                {
                    if (Held is { } held)
                    {
                        world.SetAngularServoTarget(id, held.Along);
                    }

                    return;
                }
            }

            // 向きの指令があるときは、握った瞬間の向きは使わない。
            if (orientationLocal is not null)
            {
                HoldOrientation = null;
            }

            var desired = Quaternion.Concatenate(local, yaw);
            var f = world.GetState(Forearm);
            world.SetAngularServoTarget(id, Quaternion.Concatenate(desired, Quaternion.Conjugate(f.Orientation)));
        }

        /// <summary>利き手の武器に添えている（両手持ち。握る前は Socket が null）。</summary>
        public SupportGrip? Support { get; set; }

        /// <summary>この歩で拳を目標へ押した力 [N]（ワールド。<see cref="Fighter.HandPush"/>）。</summary>
        public Vector3 LastForce { get; set; }

        /// <summary>最後に拳を引いた歩の最大の力 [N]（腕の筋力 × 体を借りる倍率。等尺の費用は筋が出す力をこれまでで数える）。</summary>
        public float LastCap { get; private set; }

        /// <summary>最後に <see cref="Drive"/> が拳を引いたときの中身（調べもの用。試合の計算には使わない）。</summary>
        public HandDriveTrace Trace { get; private set; }

        /// <summary>拳の先に引いている武器の質量（<see cref="Fighter.CarriedMass"/> が毎歩決める）。</summary>
        public float CarriedMass { get; set; }

        /// <summary>添える手が握りに届いた: 拳と武器を玉継手でつなぎ、手首の筋肉（今の握りの向きを目標に）を付ける。</summary>
        public void CloseSupport(PhysicsWorld world, FighterTuning tuning)
        {
            if (Support is not { Socket: null } support)
            {
                return;
            }

            var socket = world.AddBallSocket(Forearm, support.Body, GloveLocal, support.GripLocal, frequency: 17.87f, dampingRatio: 1f);
            var relative = Quaternion.Concatenate(world.GetState(support.Body).Orientation, Quaternion.Conjugate(world.GetState(Forearm).Orientation));
            var wrist = world.AddAngularServo(Forearm, support.Body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Support = support with { Socket = socket, Wrist = wrist, Reaching = false };
        }

        /// <summary>添えていた手を放す。</summary>
        public void ReleaseSupport(PhysicsWorld world)
        {
            if (Support is { } support)
            {
                foreach (var id in new[] { support.Socket, support.Wrist })
                {
                    if (id is { } c && world.HasConstraint(c))
                    {
                        world.RemoveConstraint(c, forget: true);
                    }
                }
            }

            Support = null;
            if (Held is null)
            {
                SlideSpan = null;
            }
        }

        /// <summary>手首の角度のバネの割合: 1（ふつう）、両手で握っていた武器を片手で持つと <see cref="FighterTuning.OneHandWristShare"/>。</summary>
        public float WristShare { get; set; } = 1f;

        /// <summary>最後に手首へ掛けた強さ（肉の残り・意識）。</summary>
        public float LastWristScale { get; private set; } = 1f;

        /// <summary>グローブを外した素手（武器を握った・添えた）。</summary>
        public bool Bare { get; set; }

        /// <summary>拳に付けているのはボクセルのグローブ（握った武器ではない）。</summary>
        public bool Glove { get; set; }

        /// <summary>
        /// もう一方の手も同じ武器を握っているか、添えに行っている（両手持ち。<see cref="Fighter"/> が毎歩 <c>UpdateSharedGrips</c> で決める）。
        /// </summary>
        public bool SharedGrip { get; set; }

        /// <summary>
        /// 手首を固めて握っているか: 両手で持つ武器（刀・ロングソード…）の柄を握っている（1 本の手で支える <see cref="WristShare"/> &lt; 1 も、両手で持つ間も）。
        /// 柄を握り込むと前腕の屈筋と伸筋が一緒に縮んで手首が固まるのは、片手でも両手でも同じ現象なので、同じ握り込んだ手首（<see cref="FighterTuning.GripWristServoHz"/>・
        /// <see cref="FighterTuning.GripWristMaxTorque"/>・<see cref="FighterTuning.GripWristDampingRatio"/>）を、両手の握り全体を 1 として手ごとの割合
        /// （<see cref="ShareOf"/>: 両手の間は <see cref="FighterTuning.TwoHandWristShare"/>、1 本で支えれば <see cref="FighterTuning.OneHandWristShare"/>）で分ける
        /// （2026-11-25、docs/plans/FORM_DECAY_STUDY.md。それまで両手の間ははめる物と同じ 8.94 Hz・10 N·m で、刀の刃の向きが打ちの間に 30〜44° 遅れ、刃筋が 20〜32° 寝た。
        /// 両手とも割合 1 の 25 Hz にすると、両手と武器の閉じた輪の中で固い手首どうしが押し合い、胴をひねった構えで体が 30 cm 滑った: SlideTests）。
        /// はめる物・片手の武器（片手剣・こんぼう）は今まで通り: 片手の武器まで固めると、片手剣と盾の守り手の守りが崩れた（ShieldTests: 構えた盾で体の損傷 22 → 325 セル）。
        /// </summary>
        private bool Clenched => WornLever || OneHandHandle || (!Glove && (SharedGrip || WristShare < 1f));

        /// <summary>
        /// 片手で持つ武器（片手剣・こんぼう）の柄を握っている（<see cref="Fighter.Wield"/> の clench）。柄を握り込んだ手首は、両手で持つ武器を 1 本の手で支えるときと
        /// 同じ現象なので同じ握り込んだ手首で回す（2026-11-25。それまでははめる物と同じ 8.94 Hz・10 N·m で、実物の重さの片手剣は振りが 5〜9 m/s に落ちた）。
        /// </summary>
        public bool OneHandHandle { get; set; }

        /// <summary>この歩の切っ先（ワールド）と切っ先の目標（<see cref="Fighter.DriveBladeTip"/>）。武器を握っていない・向きの指令が無ければ null。</summary>
        public Vector3? Tip { get; set; }

        public Vector3? TipTarget { get; set; }

        /// <summary>前の歩の、目標の「握り → 切っ先」（ワールドの向き。目標の切っ先の速さを差分で出す）。</summary>
        public Vector3? LastTipLever { get; set; }

        /// <summary>手首が今出せるトルクの上限 [N·m]（<see cref="WristTorque"/> × TorqueScale × 割合。肉の残り・意識は呼ぶ側が掛ける）。</summary>
        public float WristTorqueBudget(FighterTuning tuning) => WristTorque(tuning) * tuning.TorqueScale * ShareOf(tuning);

        /// <summary>
        /// 付けたばかりの手首の固さ・トルク: <see cref="SetWristStrength"/> と同じ式（割合 <see cref="ShareOf"/> と最後の強さ <see cref="LastWristScale"/>）。
        /// 2026-11-25 までは付けたときだけ割合を掛けず、両手で持った後に添えた手の手首を付け直すと、その手首だけ 1 本で支える固さのままになった
        /// （VR の体は手首の強さを毎歩は入れ直さないので、そのまま残った）。
        /// </summary>
        private float NewWristHz(FighterTuning tuning) => WristHz(tuning) * MathF.Sqrt(ShareOf(tuning));

        private float NewWristTorque(FighterTuning tuning) => WristTorque(tuning) * tuning.TorqueScale * ShareOf(tuning) * Math.Max(0.01f, LastWristScale);

        /// <summary>手首のバネに掛ける割合: 握り込んだ手首で両手の間は <see cref="FighterTuning.TwoHandWristShare"/>、それ以外は <see cref="WristShare"/>。</summary>
        private float ShareOf(FighterTuning tuning) => Clenched && SharedGrip ? tuning.TwoHandWristShare : WristShare;

        /// <summary>はめた物が手首を固めて支える長い刃（<see cref="Weapons.Weapon.ClenchesWrist"/>: 鎌）。片手で刀を支えるのと同じ握り込んだ手首で回す。</summary>
        public bool WornLever { get; set; }

        /// <summary>
        /// 手首のサーボの固さ [Hz]: 両手で持つ武器を 1 本の手で支えるとき（<see cref="Clenched"/>）は柄を握り込んで手首を固めた
        /// <see cref="FighterTuning.GripWristServoHz"/>、それ以外（はめる物・両手持ち・片手の武器）は <see cref="FighterTuning.WristServoHz"/>。
        /// </summary>
        public float WristHz(FighterTuning tuning) => Clenched ? tuning.GripWristServoHz : tuning.WristServoHz;

        /// <summary>手首が出せる最大トルク（TorqueScale 倍する前）。<see cref="WristHz"/> と同じ分け方。</summary>
        public float WristTorque(FighterTuning tuning) => Clenched ? tuning.GripWristMaxTorque : tuning.WristMaxTorque;

        /// <summary>手首のサーボの減衰比。<see cref="WristHz"/> と同じ分け方。</summary>
        public float WristDamping(FighterTuning tuning) => Clenched ? tuning.GripWristDampingRatio : tuning.WristDampingRatio;

        /// <summary>はめた物が、腕の骨折・切断の後も力の抜けた手に付いたまま（持ち主の手としては外れている）。</summary>
        public bool WornLoose { get; set; }

        /// <summary>手のある先まで削り取られた（拳が無い）。</summary>
        public bool HandGone { get; set; }

        /// <summary>
        /// 手首の角度のサーボの強さ: バネの固さ（∝ 周波数²）と出せるトルクに、<paramref name="scale"/>（肉の残り・意識）と
        /// <see cref="WristShare"/> を掛ける（固さを割合にするため、周波数は √割合 倍）。
        /// </summary>
        public void SetWristStrength(PhysicsWorld world, FighterTuning tuning, float scale)
        {
            LastWristScale = scale;
            var wrist = Held?.Wrist ?? Support?.Wrist;
            if (wrist is { } id && world.HasConstraint(id))
            {
                var share = ShareOf(tuning);
                world.SetAngularServoSettings(id, WristHz(tuning) * MathF.Sqrt(share), WristTorque(tuning) * tuning.TorqueScale * share * Math.Max(0.01f, scale), WristDamping(tuning));
            }
        }
        public bool GripWasHeld { get; set; }

        public static Arm Create(PhysicsWorld world, FighterTuning tuning, HumanoidRagdoll.Parts parts, HumanoidRagdoll.HalfExtents half, Hand hand)
        {
            // Aigis の部位名は −X 側が "Left"。+Z を向いた右手系の体では −X が右手なので、名前を入れ替えて対応させる
            // （物理的に +X 側の腕 = 本人の左手）。
            var side = hand.LocalSide();
            var upper = side > 0f ? parts.RightUpperArm : parts.LeftUpperArm;
            var fore = side > 0f ? parts.RightForearm : parts.LeftForearm;
            var chest = world.GetState(parts.Chest);
            var u = world.GetState(upper);
            var f = world.GetState(fore);
            var inverseChest = Quaternion.Conjugate(chest.Orientation);
            var xAxis = Vector3.Transform(Vector3.UnitX, u.Orientation);

            // HumanoidRagdoll.BuildCore と同じ関節位置（肩 = 上腕中心から体側へ hx−Overlap、肘 = 上腕の遠位端）。
            var shoulder = u.Position - (xAxis * side * (half.UpperArm.X - tuning.JointOverlap));
            var elbow = f.Position - (xAxis * side * (half.Forearm.X - tuning.JointOverlap));
            var glove = f.Position + (xAxis * side * half.Forearm.X);
            var shoulderOnChest = Vector3.Transform(shoulder - chest.Position, inverseChest);
            var center = shoulderOnChest with { X = 0f };

            // 肘の基底は物理的な側で決まる（+X 側の腕が Mirrored / HumanoidRagdoll.BuildCore と同じ）。
            var basis = side > 0f ? HumanoidRagdoll.YAxisTwistBasisMirrored : HumanoidRagdoll.YAxisTwistBasis;
            var shoulderServo = world.AddAngularServo(parts.Chest, upper, Quaternion.Identity, tuning.ArmServoHz, 1f, tuning.ArmMuscleSpeed, 0f, tuning.ShoulderMaxTorque * tuning.TorqueScale);
            var elbowServo = world.AddTwistServo(upper, fore, basis, basis, 0f, tuning.ArmServoHz, 1f, tuning.ArmMuscleSpeed, 0f, tuning.ElbowMaxTorque * tuning.TorqueScale);

            return new Arm(hand)
            {
                UpperArm = upper,
                Forearm = fore,
                ShoulderServo = shoulderServo,
                ElbowServo = elbowServo,
                ShoulderOnChest = shoulderOnChest,
                ShoulderCenterOnChest = center,
                GloveBody = fore,
                GloveLocal = Vector3.Transform(glove - f.Position, Quaternion.Conjugate(f.Orientation)),
                HomeGloveLocal = Vector3.Transform(glove - f.Position, Quaternion.Conjugate(f.Orientation)),
                UpperLength = Vector3.Distance(shoulder, elbow),
                LowerLength = Vector3.Distance(elbow, glove),
                ElbowOnForearm = Vector3.Transform(elbow - f.Position, Quaternion.Conjugate(f.Orientation)),
            };
        }

        public Vector3 GlovePosition(PhysicsWorld world)
        {
            var f = world.GetState(GloveBody);
            return f.Position + Vector3.Transform(GloveLocal, f.Orientation);
        }

        public Vector3 ShoulderPosition(PhysicsWorld world, int chestId)
        {
            var chest = world.GetState(chestId);
            return chest.Position + Vector3.Transform(ShoulderOnChest, chest.Orientation);
        }

        public void SetStrength(PhysicsWorld world, FighterTuning tuning, float shoulderScale, float elbowScale)
        {
            world.SetAngularServoSettings(ShoulderServo, tuning.ArmServoHz, tuning.ShoulderMaxTorque * tuning.TorqueScale * Math.Max(0.01f, shoulderScale));
            world.SetTwistServoSettings(ElbowServo, tuning.ArmServoHz, tuning.ElbowMaxTorque * tuning.TorqueScale * Math.Max(0.01f, elbowScale));
        }

        /// <summary>
        /// 肘を向ける点（IK の極）。Tuck 0: 肩から下・外・やや後ろ（今までの形）。Tuck 1: 下・わずかに内・前（脇を締めて肘を脇腹の前へ）。
        /// 間はなめらかにつなぐ（場合分けしない）。
        /// </summary>
        private Vector3 Pole(Vector3 shoulder, BodyFrame frame, float reach, float tuck)
        {
            // 肘打ち: 肘の点の目標（体フレーム）がそのまま極になる（肘がその点の向きへ出る）。
            if (ElbowAim is { } elbowAim)
            {
                return frame.LocalToWorld(elbowAim);
            }

            var t = float.IsFinite(tuck) ? Math.Clamp(tuck, 0f, 1f) : 0f;
            var outward = 0.6f - (0.75f * t);
            var back = 0.3f - (0.45f * t);
            return shoulder + (((-Vector3.UnitY * 1.0f) + (frame.Rotate(Vector3.UnitX * Side) * outward) - (frame.Forward * back)) * reach);
        }

        /// <summary>
        /// 折れた・切れた腕の、残った筋肉だけを駆動する: 拳の目標から IK で決まる肩・肘の角度を、まだある肩・肘のサーボの目標にする（骨折より
        /// 体に近い側は入力どおりの形へ動く）。拳を引く力は掛けない。サーボが外れた関節（折れ目より先）には何も書かない。
        /// </summary>
        public void DriveStump(PhysicsWorld world, BodyFrame frame, Vector3 targetLocal, int chestId, float tuck = 0f)
        {
            LastForce = Vector3.Zero;
            Array.Clear(_activation); // 拳を引く筋肉は駆動していない（腕が戻ったときは、また 0 から立ち上がる）
            var shoulder = ShoulderPosition(world, chestId);
            var reach = UpperLength + LowerLength;
            var target = ArmIk.ClampReach(shoulder, frame.LocalToWorld(targetLocal), reach);
            PlannedTarget = target;
            LastTarget = target;
            var pole = Pole(shoulder, frame, reach, tuck);
            var (elbow, hand) = ArmIk.SolveTwoBone(shoulder, target, pole, UpperLength, LowerLength);
            var (upperRotation, elbowAngle) = ArmIk.JointTargets(shoulder, elbow, hand, ArmIk.BendNormal(shoulder, target, pole), Side);
            if (world.HasConstraint(ShoulderServo))
            {
                world.SetAngularServoTarget(ShoulderServo, Quaternion.Concatenate(upperRotation, Quaternion.Conjugate(world.GetState(chestId).Orientation)));
            }

            if (world.HasConstraint(ElbowServo))
            {
                world.SetTwistServoTarget(ElbowServo, Math.Clamp(elbowAngle, 0f, 140f * MathF.PI / 180f));
            }
        }

        /// <summary>
        /// 腕を目標へ駆動し、拳に掛ける力 [N]・そのうち腕の筋力の分（残りは脚と腰が地面を押して出す分）・最大の力を超えた分（伸びきりに近い
        /// 腕の肘のてこで増えた力。肩と拳の間の内力なので、反作用は全部を胸へ返す）を返す。
        /// </summary>
        public (Vector3 Force, Vector3 ArmPart, Vector3 Internal) Drive(PhysicsWorld world, FighterTuning tuning, BodyFrame frame, Vector3 targetLocal, float forceScale,
            BodyInertia inertia, Vector3 centerOfMass, Quaternion torso, float totalMass, float dt, int chestId, float spring = 0f, float slowness = 0f, float tuck = 0f)
        {
            var shoulder = ShoulderPosition(world, chestId);
            var reach = UpperLength + LowerLength;
            var rawTarget = frame.LocalToWorld(targetLocal);
            var planned = tuning.ClampHandTarget ? ArmIk.ClampReach(shoulder, rawTarget, reach) : rawTarget;
            PlannedTarget = planned;
            var target = Lead == Vector3.Zero ? planned : tuning.ClampHandTarget ? ArmIk.ClampReach(shoulder, planned + Lead, reach) : planned + Lead;
            LastTarget = target;

            // 目標速度（フィードフォワード）。キャリブレーション等の瞬間移動が力のスパイクにならないよう上限付き。
            if (_hasPrevious)
            {
                var raw = ClampLength((target - _previousTarget) / MathF.Max(1e-4f, dt), tuning.MaxTargetSpeed * tuning.Tissue.MuscleSpeed);
                _targetVelocity = Vector3.Lerp(_targetVelocity, raw, Math.Clamp(tuning.TargetVelocitySmoothing * dt, 0f, 1f));
                // 酸素要求は体に対する目標の動き。体の揺れでワールド目標が動く分を、パンチの努力と二重に数えない。
                var effort = ClampLength((targetLocal - _previousLocalTarget) / MathF.Max(1e-4f, dt), tuning.MaxTargetSpeed * tuning.Tissue.MuscleSpeed);
                _effortVelocity = Vector3.Lerp(_effortVelocity, effort, Math.Clamp(tuning.TargetVelocitySmoothing * dt, 0f, 1f));
            }

            _previousTarget = target;
            _previousLocalTarget = targetLocal;
            _hasPrevious = true;

            // 1) IK → 肩・肘サーボの目標（腕の「形」）。肘の向きは入力の目標（Tuck: 逃がす … 脇を締める）。
            var chest = world.GetState(chestId);
            var pole = tuning.Build.FourLegged
                ? shoulder + frame.Rotate(new Vector3(0.92f * Side, 0.20f, -0.33f)) * reach
                : Pole(shoulder, frame, reach, tuck);
            var (elbow, hand) = ArmIk.SolveTwoBone(shoulder, target, pole, UpperLength, LowerLength);
            var (upperRotation, elbowAngle) = ArmIk.JointTargets(shoulder, elbow, hand, ArmIk.BendNormal(shoulder, target, pole), Side);
            var elbowTarget = Math.Clamp(elbowAngle, 0f, 140f * MathF.PI / 180f);
            world.SetAngularServoTarget(ShoulderServo, Quaternion.Concatenate(upperRotation, Quaternion.Conjugate(chest.Orientation)));
            world.SetTwistServoTarget(ElbowServo, elbowTarget);
            if (tuning.JointDrive)
            {
                var upper = world.GetState(UpperArm);
                var forearm = world.GetState(Forearm);
                var shoulderError = FighterMath.RotationError(upper.Orientation, upperRotation);
                var shoulderRate = shoulderError.LengthSquared() > 1e-8f
                    ? Vector3.Dot(upper.AngularVelocity - chest.AngularVelocity, Vector3.Normalize(shoulderError))
                    : 0f;
                var basis = Side > 0f ? HumanoidRagdoll.YAxisTwistBasisMirrored : HumanoidRagdoll.YAxisTwistBasis;
                var axis = Vector3.Transform(Vector3.UnitZ, upper.Orientation * basis);
                var jointBend = world.GetTwistAngle(ElbowServo);
                var elbowRate = MathF.Sign(elbowTarget - jointBend) * Vector3.Dot(forearm.AngularVelocity - upper.AngularVelocity, axis);
                var jointConstants = ArmMuscle.Constants.From(tuning, slowness);
                float VelocityFactor(float rate, float limit) => ArmMuscle.ForceVelocity(rate / MathF.Max(1e-3f, limit),
                    jointConstants.Curvature, jointConstants.EccentricMax, jointConstants.EccentricSlope);
                ShoulderTorqueFactor = VelocityFactor(shoulderRate, jointConstants.ShoulderSpeed);
                ElbowTorqueFactor = VelocityFactor(elbowRate, jointConstants.ElbowSpeed)
                    * ArmMuscle.ElbowTorque(MathF.Abs(jointBend), jointConstants.ElbowPeak, jointConstants.ElbowLimit, jointConstants.ElbowEndTorque);
                return default;
            }

            // 2) 拳を目標へ引く筋肉（ArmMuscle、Hill 型）。PD は脳が出す指令: 欲しい力 ÷ 最大の力 を 0..1 に飽和させた興奮。最大の力は
            //    「腕の筋力 × 体の質量をどれだけ借りられるか」（PunchMechanics）: 体軸を通る向き・骨で突っ張れる向きほど脚と腰の力が乗り、
            //    軸から外れた手打ちは腕の力だけになる。活性化は興奮を一次遅れで追い、力 = 活性化 × 最大の力 × 長さの関係 × 速さの関係。
            var f = world.GetState(Forearm);
            var glove = f.Position + Vector3.Transform(GloveLocal, f.Orientation);
            var gloveVelocity = f.LinearVelocity + Vector3.Cross(f.AngularVelocity, glove - f.Position);
            // 拳を出していく間（spring）は、目標の手前でブレーキをかけない指令にする（減衰を弱める）: 実際のパンチも、当たるまで止める筋肉へ指令を出さない。
            var kd = tuning.HandKd * (1f + ((tuning.LooseHandDamping - 1f) * Math.Clamp(spring, 0f, 1f)));
            var accel = FighterMath.HandAccel(glove, gloveVelocity, target, _targetVelocity, tuning.HandKp, kd);
            // 武器を握っていれば、拳は前腕と一緒に武器の重さも引く（武器の慣性は、この力と手首のトルクで動かす）。
            var chainMass = world.GetMass(UpperArm) + world.GetMass(Forearm) + CarriedMass;
            var desired = accel * chainMass;
            var bodyEffective = PunchMechanics.BodyEffectiveMass(inertia, torso, glove - centerOfMass, desired);
            var coupling = PunchMechanics.Coupling(glove - shoulder, desired, jointIntegrity: 1f);
            var armForce = tuning.MaxHandForce * tuning.Tissue.MuscleStress * forceScale;
            var cap = armForce * PunchMechanics.ForceMultiplier(coupling, bodyEffective, totalMass, tuning.BodyDrive);
            var excitation = ArmMuscle.Excitation(desired, cap, chest.Orientation);
            for (var i = 0; i < ArmMuscle.Groups; i++)
            {
                _activation[i] = ArmMuscle.Activate(_activation[i], ArmMuscle.GroupExcitation(excitation, i), dt, tuning.MuscleActivationTime, tuning.MuscleDeactivationTime);
            }

            var shoulderVelocity = chest.LinearVelocity + Vector3.Cross(chest.AngularVelocity, shoulder - chest.Position);
            var fromShoulder = glove - shoulder;
            var distance = fromShoulder.Length();
            var elbowPoint = f.Position + Vector3.Transform(ElbowOnForearm, f.Orientation);
            var pose = new ArmMuscle.Pose(distance > 1e-6f ? fromShoulder / distance : frame.Forward, distance, gloveVelocity - shoulderVelocity, UpperLength,
                MathF.Max(1e-3f, Vector3.Distance(elbowPoint, glove)));
            // 疲れ（slowness）は最大の縮む速さを下げる形で同じ式に入る。
            var constants = ArmMuscle.Constants.From(tuning, slowness);
            var force = ArmMuscle.Force(_activation, chest.Orientation, cap, pose, constants, dt, chainMass,
                out var bend, out var elbowShortening);
            Trace = new HandDriveTrace(rawTarget, target, glove, gloveVelocity.Length(), desired.Length(), cap, force.Length(), bend, elbowShortening);
            // 拳を押す力のうち、体に反作用の無い分（腕の筋力の半分の近道と、脚と腰から借りる分）は、腕が拳を力の向きへ押し出している間だけ
            // （力の向きの肩に対する拳の速さが BodyBorrowSpeed で 0 → 1、smoothstep）。伸びきって止まった腕・押し付けたまま止まった拳の力は、
            // 骨と関節を通って胸へ返る内力で、体を前へ運ばない。肘のてこで最大の力を超えた分も内力。
            LastCap = cap;
            var muscle = ClampLength(force, cap);
            var push = muscle.LengthSquared() > 1e-12f ? Vector3.Dot(pose.Velocity, Vector3.Normalize(muscle)) / MathF.Max(1e-4f, tuning.BodyBorrowSpeed) : 0f;
            var drive = Math.Clamp(push, 0f, 1f);
            drive = drive * drive * (3f - (2f * drive));
            var borrowed = muscle * drive;
            return (force, ClampLength(borrowed, armForce), force - borrowed);
        }
    }
}

/// <summary>手に握った武器: 剛体・握る所（武器のローカル）・拳とつなぐ玉継手・手首の筋肉・前腕に沿わせたときの相対の向き・質量。</summary>
internal readonly record struct HeldWeapon(int Body, Vector3 GripLocal, int? Socket, int? Wrist, Quaternion Along, float Mass);

/// <summary>
/// 利き手の武器に添えた手（両手持ち）: 武器の剛体・この手が握る所と利き手が握る所（武器のローカル）・利き手・拳とつなぐ玉継手と
/// 手首の筋肉（握りに届く前は null）。
/// </summary>
internal readonly record struct SupportGrip(int Body, Vector3 GripLocal, Hand Main, Vector3 MainGrip, int? Socket, int? Wrist = null, bool Reaching = false);

/// <summary>
/// 拳を目標へ引いた 1 歩の中身（調べもの用。試合の計算には使わない）: 入力の目標（ワールド、肩から腕の長さの球へ縮める前）・縮めた後の目標・拳の中心・拳の速さ [m/s]・
/// PD が欲しかった力 [N]（加速度 × 腕の質量）・力の上限 [N]（腕の筋力 × 体を借りられる倍率）・実際に掛けた力 [N]。
/// </summary>
internal readonly record struct HandDriveTrace(Vector3 RawTarget, Vector3 Target, Vector3 Glove, float GloveSpeed, float Desired, float Cap, float Force, float ElbowBend = 0f, float ElbowShortening = 0f);
