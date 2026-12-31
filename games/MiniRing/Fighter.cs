using MiniRing.Body;
using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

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
    private float _standHeight; // 生成の間だけ書き換わる（SprawlLegs）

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
    /// <summary>起き上がらない（死んだ・投げで起き上がれない・脚が支えられなくなった）。</summary>
    private bool StaysDown => _stayDown || _legsGaveOut;
    private readonly List<HumanoidRagdoll.JointGroup> _joints;
    private float[] _jointLoad = []; // 関節ごとの、一次の遅れに通した引き [N]（FindTornJoints）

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
        _wholeChestHalfY = tuning.HalfExtents.Chest.Y;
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
        var footContactHz = _tuning.Locomotion?.FootContactHz ?? (_cpg is null ? 0f : _tuning.Cpg.FootContactHz);
        if (footContactHz > 0f)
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
                world.SetContactFrequency(leg.Heel, footContactHz);
                world.SetContactFrequency(leg.Toe, footContactHz * MathF.Sqrt(ratio));
            }
        }

        if (_cpg is not null && _tuning.Locomotion is null)
        {
            StiffenLegChains(_tuning.Cpg.ChainHz);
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

    /// <summary>診断用の、生成時に解決された体の設定。</summary>
    public FighterTuning Tuning => _tuning;

    /// <summary>腰を落とせる深さの上限（規則が無くなった試合では <see cref="FighterTuning.GroundCrouch"/>）。</summary>
    private float MaxCrouch => _toGround ? _tuning.GroundCrouch : _tuning.MaxCrouch;

    private bool _toGround;

    /// <summary>倒れた相手を打ち下ろせる深さまで腰を落としてよいことにする（主審が倒れて規則が無くなったとき。レフェリーなしの試合の体と同じ）。</summary>
    internal void CrouchToGround() => _toGround = true;

    /// <summary>体の剛体の現在の質量 [kg]。</summary>
    public float PartMass(int part) => _world.GetMass(part);

    /// <summary>
    /// 体の +X 側（人の左。Aigis の Right）の腕・脚・足・つま先か。左右の腕・脚は 1 つの格子（−X 側の向き）を共有し、この側は X で鏡に写して使う
    /// （<see cref="Voxels.BoxerBody"/>）。
    /// </summary>
    public bool OnPlusXSide(int part) => Array.IndexOf(_plusXSide, part) >= 0;

    /// <summary>足の運び（足の置き場所の計画）。</summary>
    public Footwork Footwork => _footwork;

    /// <summary>つま先の剛体（<see cref="Footwork.Lead"/> / <see cref="Footwork.Rear"/>）。</summary>
    public int ToeId(int foot) => LegAt(foot).Toe;

    /// <summary>つま先がまだ蝶番とサーボで足につながっているか（調べもの・テスト用）。</summary>
    internal bool ToeAttached(int foot) => !_detached.Contains(LegAt(foot).Toe) && _world.HasConstraint(LegAt(foot).ToeHinge);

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
    public const int BodyVersion = 182; // 182（枝 claude/joint-ligaments）: 肩・肘・膝・足首の面の皮膚を、関節包・靭帯の入った材質にした。181（枝 claude/bokuto-gonosen）: 「やめ」の間の武器の支給を、場外からの投げ渡し（空中で受け取る）にした。180（枝 claude/peaceful-dijkstra-757064）: 握った所のセルが無くなった手は武器を放す・分かれた武器は握られた側が手に残る。179（枝 claude/tv-four-orgs）: 拳を握ってはめる物の手首を、柄を握る手と同じに固め、人の可動域で止める。履歴は docs/VERSIONS.md

    /// <summary>
    /// 旧い名前（体の版 <see cref="BodyVersion"/> と同じ値）。ドリルの記録の見出しが読む。版の組を書くときは <see cref="PhysicsVersions.Label"/>。
    /// </summary>
    public const int PhysicsVersion = BodyVersion;

    public string Name { get; }
    public HumanoidRagdoll.Parts Parts { get; }
    public HumanoidRagdoll.HalfExtents HalfExtents { get; }

    /// <summary>腹と胸に分ける前の胴の高さの半分 [m]（<see cref="FighterTuning.HalfExtents"/> は聞くたびに体格を検証して計算するので、作るときに 1 度だけ）。</summary>
    private readonly float _wholeChestHalfY;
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
        foreach (var splint in _splints.Where(s => s.Fragment == link.Fragment).ToList())
        {
            _splints.Remove(splint); // 骨がつながった: 添え木は要らない
            RemoveConstraints([splint.Servo]);
        }

        var a = _world.GetState(link.Stub);
        var b = _world.GetState(link.Fragment);
        var socket = AddSocketAt(link.Stub, link.Fragment, anchor);
        var servo = _world.AddAngularServo(link.Stub, link.Fragment, Quaternion.Concatenate(b.Orientation, Quaternion.Conjugate(a.Orientation)),
            _tuning.FractureLinkHz, 1f, _tuning.ArmServoMaxSpeed, 0f, boneBend);
        _welds.Add(new BoneWeld(link.Stub, link.Fragment, socket, servo));
        Voxels?.HealBone(link.Stub);
        RejoinPiece(link.Stub, link.Fragment, anchor);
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
    /// 折れた先 <paramref name="fragment"/> がまた切り株 <paramref name="stub"/> に支えられた（骨がつながった <see cref="WeldBone"/>・添え木を当てた <see cref="ApplySplint"/>）: 自分の体とは
    /// ぶつけず、破片に付け替わっていた先の関節と筋肉を作り直し、そろった腕・脚を駆動する体に戻す。
    /// </summary>
    private void RejoinPiece(int stub, int fragment, Vector3 anchor)
    {
        ReleaseDeadGrips(fragment); // 力の抜けた手が持っていた物は放す（つながった腕は、また自分で握る）
        foreach (var arm in _arms)
        {
            if (arm.GloveBody == fragment)
            {
                arm.WornLoose = false;
            }
        }

        foreach (var other in _all.Where(id => !_detached.Contains(id)))
        {
            _world.SetPairCollisionEnabled(fragment, other, false); // 体の一部に戻った（自分の体とはぶつけない）
        }

        // 破片にぶら下がっていた先の部位（上腕の骨折の前腕・腿の骨折のすね・すねの骨折の足）: 作ったときと同じ関節と筋肉を、破片との間に作り直す。
        for (var i = 0; i < _joints.Count; i++)
        {
            var joint = _joints[i];
            if (joint.ParentPart != fragment || !_rest.TryGetValue(joint.ChildPart, out var rest) || rest.Kind is not { } kind)
            {
                continue;
            }

            var hold = _world.GetJointAnchors(joint.PrimaryConstraintId)?.AnchorA ?? anchor;
            RemoveConstraints(joint.AllConstraintIds);
            RemoveServosBetween(fragment, joint.ChildPart); // 添え木で付け直した筋肉（骨がつながって、もう一度作り直すとき）を二重にしない
            var f = _world.GetState(fragment);
            var parentLocal = Vector3.Transform(hold - f.Position, Quaternion.Conjugate(f.Orientation));
            _joints[i] = HumanoidRagdoll.AttachJointAt(_world, kind, fragment, joint.ChildPart, parentLocal, rest.ChildLocal, _tuning.TorqueScale, JointHz(_tuning, kind), JointHz(_tuning, kind));
            if (_cpg is not null)
            {
                _joints[i] = FirmLegJoint(_world, _tuning, _joints[i]); // 虫の脚の膝・足首は、作ったときと同じ固さと可動域へ
            }

            AddLimbServo(kind, fragment, joint.ChildPart);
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

                _world.SetPairCollisionEnabled(part, fragment, false);
            }
        }

        RestoreLimbs();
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
        if (_cpg is not null)
        {
            group = KindOf(rest.Parent) == BodyPartKind.Coxa ? OpenHip(_world, group) : FirmLegJoint(_world, _tuning, group);
        }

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

            if (_deadGrips[i].Worn)
            {
                _looseWear.Add(_deadGrips[i].Held);
            }

            _deadGrips.RemoveAt(i);
        }
    }

    /// <summary>力の抜けた手がまた体につながって放した、はめていた物（手にはまったまま。<see cref="TakeLooseWear"/> まで）。</summary>
    private readonly List<int> _looseWear = [];

    /// <summary>はめていた物 <paramref name="body"/> が、つながり直した手にはまったままか。1 度だけ答える。</summary>
    internal bool TakeLooseWear(int body) => _looseWear.Remove(body);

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
            if (!arm.Severed || _detached.Contains(arm.Forearm) || !Held(arm.UpperArm) || !Held(arm.Forearm))
            {
                continue;
            }

            var keepHand = IsKnit(arm.GloveBody) || IsSplinted(arm.GloveBody);
            if (!keepHand && arm.GloveBody != arm.Forearm && HangsByFlesh(arm.GloveBody))
            {
                continue; // 2 か所で折れた前腕: 手のある先はまだ肉だけでぶら下がっている
            }

            arm.Restore(_world, _tuning, keepHand);
            Array.Fill(_servoSettings, -1f);
        }

        var p = Parts;
        foreach (var leg in _legParts)
        {
            var side = leg.AigisLeft ? 0 : 1;
            var thigh = leg.AigisLeft ? p.LeftThigh : p.RightThigh;
            if (!_legSevered[side] || _detached.Contains(leg.Shin) || _detached.Contains(leg.Heel) || _detached.Contains(leg.Toe)
                || !Held(thigh) || !Held(leg.Shin))
            {
                continue;
            }

            _legSevered[side] = false;
            _legSupport[side] = _legFull;
        }

        bool Held(int part) => body.BoneWhole(part) || _splints.Exists(s => s.Stub == part); // 骨がつながっているか、添え木が折れ目を支えている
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
        // 関節（肩・肘・膝・足首）をつなぐ肉が傷んだ先の部位は、残った断面の割合だけ力が落ちる（保持力の残り。
        // 見えている欠損と力を揃える: docs/plans/ELBOW_SEVER_DESIGN.md）。
        return Voxels is null ? 1f : (m + ((1f - m) * Voxels.Muscle(part) * Innervation(part) * Voxels.JointHoldRatio(part))) * SplintShare(part);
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
        for (var i = 0; i < v.Parts.Count; i++)
        {
            var part = v.Parts[i];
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
        => _detached.Contains(part) || Voxels is not { } v ? 0f : v.Muscle(part) * (felt ? Innervation(part) : 1f) * SplintShare(part);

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

    /// <summary>
    /// 外から見える体（感覚の出口 <see cref="FighterSense.SelfBuild"/>・<see cref="FighterSense.OpponentBuild"/> へ渡す物）: 寸法だけで、組織の状態（<see cref="BodyBuild.Condition"/>）は消す。
    /// 骨の弱さ・心肺の働きは目に見えないので、ボットは息・疲れ・傷み（感覚の自分の欄）からしか知らない（docs/plans/BODY_CONDITION_PLAN.md）。
    /// </summary>
    public BodyBuild SeenBuild => _seenBuild ??= _tuning.Build.Condition.IsNone ? _tuning.Build : _tuning.Build with { Condition = Materials.TissueCondition.None };

    private BodyBuild? _seenBuild;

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

    /// <summary>
    /// 握る手の質量で前腕の慣性が <paramref name="inertiaRatio"/> 倍になっても、手首の固さ（N·m/rad = 筋の固さ）は変えない: サーボのバネは
    /// 前腕と物の実効の慣性に対する周波数なので、固さが ∝ 慣性になってしまう（手の質量で手首が勝手に固くなり、両手の固い手首が押し合う）。周波数を 1/√比 にして戻す。
    /// </summary>
    public void KeepWristStiffness(Hand hand, float inertiaRatio)
    {
        var arm = _arms[(int)hand];
        var keep = 1f / MathF.Sqrt(Math.Max(1f, inertiaRatio));
        if (MathF.Abs(keep - arm.WristInertiaKeep) < 1e-4f)
        {
            return;
        }

        arm.WristInertiaKeep = keep;
        arm.SetWristStrength(_world, _tuning, arm.LastWristScale);
    }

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
    internal (int Shoulder, int Elbow, int Upper, int Fore) ArmServos(Hand hand) => (_arms[(int)hand].ShoulderServo, _arms[(int)hand].ElbowServo, _arms[(int)hand].UpperArm, _arms[(int)hand].Forearm);
    internal Vector3 ElbowOnForearmProbe(Hand hand) => _arms[(int)hand].ElbowOnForearm;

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
    private float LegSideMass(Hand side)
    {
        var front = _legParts[(int)side];
        double sum = LegMass(front); // 倍精度で足す（前に使っていた LINQ の Sum と同じ値）
        foreach (var leg in _rearLegs)
        {
            if (leg.AigisLeft == front.AigisLeft)
            {
                sum += LegMass(leg);
            }
        }

        return (float)sum;

        float LegMass(Leg p) => _world.GetMass(p.Thigh) + _world.GetMass(p.Shin) + _world.GetMass(p.Heel) + _world.GetMass(p.Toe);
    }

    /// <summary>本人の左右の脚の残った筋肉（0..1）: 同じ側の脚（人は 1 本、四足は前後の 2 本。質量は同じ）の状態の平均。</summary>
    private float SideLegMuscle(Hand side)
    {
        var front = _legParts[(int)side];
        double sum = LegCondition(front.AigisLeft);
        var count = 1;
        foreach (var leg in _rearLegs)
        {
            if (leg.AigisLeft == front.AigisLeft)
            {
                sum += RearLegStrength(leg) / _tuning.Build.LegTorqueRatio;
                count++;
            }
        }

        return (float)(sum / count);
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

    /// <summary>打った部位の剛体: 肘は前腕、蹴りは当たった所（<paramref name="kick"/>。分からなければすね）。</summary>
    internal int StrikingPart(Hand side, KickPart kick, bool elbow)
    {
        var leg = _legParts[(int)side];
        return elbow ? _arms[(int)side].Forearm
            : kick switch
            {
                KickPart.Thigh => side == Hand.Left ? Parts.RightThigh : Parts.LeftThigh,
                KickPart.Foot => leg.Heel,
                KickPart.Toe => leg.Toe,
                _ => leg.Shin,
            };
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
        // 拳の点は手首なので、柄から手首へのずれを戻した柄の上の点で測る（握った手の HandGripOn と同じ点）。
        var local = Vector3.Transform(arm.GlovePosition(_world) - s.Position, Quaternion.Conjugate(s.Orientation)) - arm.SocketOn(Vector3.Zero, handle: true);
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

    /// <summary>この手が、握りの摩擦で柄の軸まわりのトルクを持っているか（<see cref="DriveGripRolls"/>。調べ物・テスト用）。</summary>
    internal bool HoldsGripRoll(Hand hand) => _arms[(int)hand].GripRoll is { } id && _world.HasConstraint(id);

    /// <summary>その手が握った武器を今つかんでいる（滑らせていない・添えに向かっている最中でない。調べもの用）。</summary>
    internal bool GripsWeapon(Hand hand) => _arms[(int)hand].Gripping && !_arms[(int)hand].Glove;

    /// <summary>その手の前腕の角速度 [rad/s]（ワールド。調べもの用）。</summary>
    internal Vector3 ForearmSpin(Hand hand) => _world.GetState(_arms[(int)hand].Forearm).AngularVelocity;

    /// <summary>その手に手首の筋肉（角度のサーボ）が付いている（両手で握った棒では外れている。調べもの用）。</summary>
    internal bool HasWristServo(Hand hand) => _arms[(int)hand].HasWrist;

    /// <summary>その手が柄を握った物に付いた手首の関節の止めがある（調べもの・テスト用）。</summary>
    internal bool HasWristStops(Hand hand) => _arms[(int)hand].HasWristStops;

    /// <summary>
    /// その手が握った柄に対する手首の 3 つの角 [rad]（背屈 +・橈屈 +・回内外のねじり。止めと同じ量）。柄を握っていなければ null（調べもの用）。
    /// </summary>
    public (float Dorsal, float Radial, float Twist)? WristAngles(Hand hand)
    {
        var arm = _arms[(int)hand];
        int? body = arm.Glove ? null : arm.Held is { Socket: not null } held ? held.Body : arm.Support is { Socket: not null } support ? support.Body : null;
        return body is { } b ? arm.WristAngles(_world, b) : null;
    }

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
    /// <param name="fromAbove">柄を上から添える握りか（<see cref="Arm.FromAbove"/>、<see cref="Weapons.Weapon.HeldFromAbove"/>）。</param>
    /// <param name="oblique">上から添える握りで柄が掌を斜めに渡る角 [rad]（<see cref="Weapons.Weapon.HandleObliqueOf"/>）。</param>
    /// <param name="gripRadius">握る所の柄の半径 [m]（<see cref="Weapons.Weapon.HandleRadiusAt"/>。握りの摩擦のてこ）。</param>
    /// <param name="closesFist">はめる物の中で拳を握る（<see cref="Weapons.Weapon.ClosesFist"/>）: はめた物の向き = 手の向きなので、手首の可動域の止めが付く。</param>
    internal void Wield(Hand hand, int body, Vector3 gripLocal, bool glove = false, (float Min, float Max)? slideSpan = null, bool clench = false, bool fromAbove = false, float oblique = GripHand.DefaultObliqueRadians, float gripRadius = 0f, bool closesFist = false)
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
        arm.ClosesFist = glove && closesFist;
        arm.OneHandHandle = !glove && clench;
        arm.SlideSpan = glove ? null : slideSpan;
        arm.GripHome = null; // 前に持っていた武器の滑らせ先を残さない
        arm.FromAbove = !glove && slideSpan is null && fromAbove; // 握りの点（Arm.SocketOn）・手首の止めが握り方で決まるので、つなぐ前に
        arm.Oblique = oblique;
        arm.GripRadius = gripRadius;
        arm.GripTurn = null;
        arm.Wield(_world, _tuning, body, gripLocal, Frame.Forward);
        arm.Bare |= !glove;
        arm.WristShare = 1f;
    }

    /// <summary>
    /// 手 <paramref name="hand"/> が、床に落ちた（誰も握っていない）武器を拾う: 武器を動かさず、いまの拳と握る所のずれのまま玉継手でつなぐ
    /// （ずれは関節が縮める。<see cref="Wield"/> のように武器を拳へ置き直さない）。手首の筋肉（角度のサーボ）は、拾った瞬間の
    /// （前腕に対する）向きを目標にする。両手持ちの武器を片手で拾ったときの手首のバネは <see cref="FighterTuning.OneHandWristShare"/>。
    /// </summary>
    internal void Grasp(Hand hand, int body, Vector3 gripLocal, bool twoHandedKind, (float Min, float Max)? slideSpan, bool fromAbove = false, float oblique = GripHand.DefaultObliqueRadians, float gripRadius = 0f)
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
        arm.ClosesFist = false;
        arm.OneHandHandle = !twoHandedKind && slideSpan is null;
        arm.SlideSpan = slideSpan;
        arm.GripHome = null; // 前に持っていた武器の滑らせ先を残さない
        arm.FromAbove = slideSpan is null && fromAbove; // 握りの点（Arm.SocketOn）・手首の止めが握り方で決まるので、つなぐ前に
        arm.Oblique = oblique;
        arm.GripRadius = gripRadius;
        arm.GripTurn = null;
        arm.Grasp(_world, _tuning, body, gripLocal);
        arm.Bare = true;
        arm.WristShare = twoHandedKind && slideSpan is null ? _tuning.OneHandWristShare : 1f;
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
    internal void Support(Hand hand, Hand main, Vector3 gripLocal, Quaternion? turn = null)
    {
        var arm = _arms[(int)hand];
        var mainArm = _arms[(int)main];
        if (hand == main || mainArm.Held is not { } held || arm.Severed || arm.Held is not null || arm.Support is not null)
        {
            throw new InvalidOperationException($"{hand} の手は {main} の手の武器に添えられません。");
        }

        arm.Glove = false; // 前に素手の拳をはめていた手も、今は柄を握る（はめた物に数えたままだと、武器を放せず、腕が切れても抜けない）
        arm.WornLever = false;
        arm.ClosesFist = false;
        arm.OneHandHandle = false;
        arm.GripHome = null;
        arm.Support = new SupportGrip(held.Body, gripLocal, main, held.GripLocal, Socket: null, Reaching: true);
        arm.SlideSpan = mainArm.SlideSpan;
        arm.FromAbove = mainArm.FromAbove;
        arm.Oblique = mainArm.Oblique;
        arm.GripRadius = mainArm.GripRadius;
        arm.GripTurn = turn;
        arm.Bare = true;
    }

    /// <summary>両手で握れたら、握りを柄に沿って <paramref name="main"/>・<paramref name="support"/>（武器のローカル X）まで滑らせる（重心の近くで持ち上げた長柄）。</summary>
    internal void SlideGripsTo(Hand mainHand, float main, float support)
    {
        _arms[(int)mainHand].GripHome = main;
        _arms[1 - (int)mainHand].GripHome = support;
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
    /// 力の抜けた手（腕が切れた・折れた後の手。切れたら破片の先）に、はめる物 <paramref name="body"/>（素手の拳）を付ける: 物の
    /// <paramref name="gripLocal"/> を手の点に置き、腕が切れる前からはめていた物と同じ玉継手でつなぐ（<see cref="LoosenGrip"/> の、はめた物）。
    /// 武器を握っていた手が、腕が切れた後に武器を放したとき、その手を素手と同じボクセルの手に戻す（球を描かない: <see cref="FistCovered"/>）。
    /// 駆動しない手なので、握り・手首の筋肉は付けない。本人の体（切り離された破片を含む）とはぶつけない。
    /// </summary>
    internal void WearOnDeadHand(Hand hand, int body, Vector3 gripLocal)
    {
        var arm = _arms[(int)hand];
        if (!arm.Severed || arm.HandGone || arm.WornLoose || arm.Held is not null || HandGripOn(hand) is not null)
        {
            throw new InvalidOperationException($"{hand} の手は力の抜けた空の手ではありません。");
        }

        foreach (var id in _all.Concat(_detached).Append(arm.GloveBody))
        {
            _world.SetPairCollisionEnabled(body, id, false);
        }

        var link = arm.WearLoose(_world, body, gripLocal);
        _deadGrips.Add(new DeadGrip(link, body, arm.GloveBody, gripLocal, 0f, Worn: true, hand));
        arm.WornLoose = true;
    }

    /// <summary>手の組織そのものが無い（手のある先まで削り取られた）。</summary>
    public bool HandLost(Hand hand) => _arms[(int)hand].HandGone;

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

    /// <summary>添える手 <paramref name="hand"/> が、まだ届かずに握りに行っている武器の剛体と点（武器のローカル）。握った・行っていなければ null。</summary>
    internal (int Body, Vector3 Grip)? ReachingFor(Hand hand) => _arms[(int)hand].Support is { Reaching: true } support ? (support.Body, support.GripLocal) : null;

    /// <summary>手 <paramref name="hand"/> を滑らせられる範囲（武器のローカル X）。滑らせられない物・素手は null。</summary>
    internal (float Min, float Max)? SlideSpanOf(Hand hand) => _arms[(int)hand].SlideSpan;

    /// <summary>
    /// 武器 <paramref name="body"/> を握って滑らせる手の範囲を、武器のローカル X の <paramref name="min"/>〜<paramref name="max"/>（セルの残っている所）までに狭める。
    /// 今握っている所は範囲に残す（握る点を飛ばさない: その所のセルが無くなったら放すのは <c>BoxingGame.DropLostGrips</c>）。
    /// </summary>
    internal void KeepSlideWithin(int body, float min, float max)
    {
        foreach (var arm in _arms)
        {
            if (arm.WeaponBody != body || arm.SlideSpan is not { } span)
            {
                continue;
            }

            var (low, high) = (Math.Clamp(span.Min, min, max), Math.Clamp(span.Max, min, max));
            if (arm.GripX is { } x)
            {
                (low, high) = (MathF.Min(low, x), MathF.Max(high, x));
            }

            arm.SlideSpan = (low, high);
            if (arm.GripHome is { } home)
            {
                arm.GripHome = Math.Clamp(home, low, high);
            }
        }
    }

    /// <summary>添えている手の握る所を、武器のローカルの点 <paramref name="gripLocal"/> へ動かす（銃の先台: 手が握ったまま、先台ごと前後へ動く）。</summary>
    internal void SlideSupport(Hand hand, Vector3 gripLocal) => _arms[(int)hand].SlideSupport(_world, gripLocal);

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
        tuning = tuning with { Tissue = MiniRing.Voxels.TissuePhysiology.Of(tuning.Build) }; // 筋・心肺の働きは体の材質から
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

        var fighter = new Fighter(world, tuning, name, parts, built, yawRadians, joints, toes, rear);
        fighter.SprawlLegs();
        return fighter;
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
            // 尖った足先は、かかと側の足と 1 本の柱になって体重を受ける（虫の跗節）。人の指の可動域のままだと、体重が乗った柱が根元で折れて横倒しになる（足首の高さで 6 cm 沈む）。
            var (toeMin, toeMax) = pointed ? (-8f, 8f) : (-60f, 25f);
            world.AddTwistLimit(foot, toe, HumanoidRagdoll.XAxisTwistBasis, HumanoidRagdoll.XAxisTwistBasis, toeMin * deg, toeMax * deg, frequency: pointed ? tuning.Cpg.ChainHz : tuning.ToeStopHz);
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
        TickCondition(dt);
        TickVitalSigns(dt);
        TickShortfall(dt);
        ApplyGaze(command);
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
    /// 1 歩の体の状態の更新（L3a: 脳しんとう・意識・ダウンの数え・疲れ・器官・靭帯・肉のつなぎ）。<see cref="ApplyControl"/> が毎歩、駆動の前に呼ぶ。
    /// 順番は意味を持つ（前の歩の物理が書いた値を読む）ので、並べ替えない。
    /// </summary>
    private void TickCondition(float dt)
    {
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
        UpdateCirculation(dt);
        UpdateBrainBalance(dt); // 脳の働きの不足 → 感じる鉛直・重心の速さ（Fighter.BrainBalance.cs、既定は切）
        RelaxDeadGrips(dt);
        StrainLigaments(dt); // 前の物理の歩で関節の制限が受けた荷重で靭帯を伸ばす
        UpdateCord(dt);
        UpdateBeamTone();
        WatchFleshLinks();
        WatchSplints(dt);
    }

    /// <summary>
    /// 1 歩のバイタルサインの更新: 息・心拍の拍子・あごの反射・まばたき（見た目と、あごを打たれたときの反射）。
    /// </summary>
    private void TickVitalSigns(float dt)
    {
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
        var dealt = ConcussionOf(LastHeadTwist, _tuning.ConcussionSpin);
        Concussion += dealt;
        StepConcussion += dealt;
    }

    /// <summary>
    /// 直近の歩で頭のねじれが飛ばした意識の量（<see cref="ConcussionOf"/> の和。1 で意識が全部飛ぶ量）。音・演出が読むだけで、試合の計算には使わない。
    /// 拳・蹴り・武器・床のどれで回されても同じ量（1 つの頭のモデル）。歩の初めに 0 へ戻す（<see cref="BeginStepObservations"/>）。
    /// </summary>
    public float StepConcussion { get; private set; }

    /// <summary>歩ごとの観測（<see cref="StepConcussion"/>）を 0 に戻す。試合の状態は変えない。</summary>
    internal void BeginStepObservations() => StepConcussion = 0f;

    /// <summary>頭が回転の速さ <paramref name="spin"/> [rad/s] でねじられたときの脳しんとう: (ω ÷ <paramref name="knockout"/>)²（1 で意識が全部飛ぶ）。</summary>
    internal static float ConcussionOf(float spin, float knockout) => spin * spin / (knockout * knockout);

    /// <summary>
    /// 意識（0..1）= 脳の働き（脳のボクセルの残り）− 脳しんとう。打撃の部位で場合分けせず、脳を削られたか・頭がどれだけねじられたかだけで決まる。
    /// </summary>
    public float Consciousness => IsDead ? 0f : Math.Clamp(((Voxels?.BrainFunction(_tuning.BrainHalvingLoss) ?? 1f) * BrainPerfusion) - Concussion, 0f, 1f);

    /// <summary>
    /// 体の張り（0..1）: 意識が薄れると体を支える力・動かす力が抜ける（崩れ落ちる・腰が落ちるのは物理）。
    /// 意識が <see cref="FighterTuning.FullToneConsciousness"/> を下回ると張りが抜け始めて腰が落ち、ガードが下がる（<see cref="FighterTuning.FaintTone"/> まで）。
    /// <see cref="FighterTuning.KnockoutConsciousness"/> を下回ると張りは更に抜け、<see cref="FighterTuning.LimpConsciousness"/> で 0（全身の力が抜けて床に伸びる）。
    /// どこにも段差は無い（意識が少し変われば張りも少し変わる）。
    /// </summary>
    public float Tone => Rallied(ConsciousTone) * CoreTone;

    /// <summary>
    /// 腹の臓器（肝臓・腸）の働き（神経の反射で一時的・傷みと削れで長く落ちる）から決まる、体の張りの上限（<see cref="FighterTuning.CoreToneFloor"/>〜1）。
    /// 腹を打たれると、意識がはっきりしていても膝から力が抜ける。
    /// </summary>
    public float CoreTone => Lerp(_tuning.CoreToneFloor, 1f, Core);

    /// <summary>腹の働き（0..1）: 肝臓と腸の働きの小さい方（物理の歩ごとに数え直す。打たれた直後は反射の分をすぐ足す）。</summary>
    public float Core { get; private set; } = 1f;

    /// <summary>息の働き（0..1）: 心臓と肺（× 頸の脊髄）の働きの小さい方（中継の言葉・調べもの用。体の計算は心臓と肺を別々に使う）。</summary>
    public float Breath { get; private set; } = 1f;

    /// <summary>心臓の働き（0..1）: 心臓のボクセルの残りと傷みから（<see cref="HeartCapacity"/> に掛かる）。</summary>
    public float HeartFunction { get; private set; } = 1f;

    /// <summary>肺の働き（0..1）: 肺のボクセルの残りと傷み・横隔膜の痙攣から（<see cref="LungCapacity"/> に掛かる）。</summary>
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

    /// <summary>
    /// 外から押す 1 発の圧力を体の中へ伝える（<see cref="Voxels.BoxerBody.Press"/>）: セルに残る傷み（遅い効き）と、神経の反射（速い効き: 腹は体の張り、横隔膜は息）。
    /// 拳・肘・蹴り・床のどれでも、ガードの上でも同じ式（当たった所・向き・エネルギー・面の広さだけで決まる）。
    /// </summary>
    internal void TakePressure(in Voxels.PressingBlow blow)
    {
        if (Voxels is not { } body)
        {
            return;
        }

        if (body.Press(blow, Owns) is { } report)
        {
            body.Feel(report.Strain, _tuning.ReflexPressureShare);
            RefreshOrgans(); // 打たれた直後から効く（腹の張り・息）
        }

        body.BruiseSkin(blow.Point, blow.Energy);
    }

    /// <summary>弾が通り道に残したエネルギーを、神経の反射として臓器へ伝える（傷は弾の穴と空洞がもう削っている）。</summary>
    internal void TakeBurst(IReadOnlyList<(Vector3 Point, float Energy)> deposits)
    {
        if (Voxels is not { } body)
        {
            return;
        }

        body.Feel(body.BurstStrain(deposits, Owns), _tuning.ReflexPressureShare);
        body.BruiseSkin(deposits[0].Point, deposits.Sum(d => d.Energy));
        RefreshOrgans();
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
    public float StandReach => MathF.Min(StandReachAt(Tone), SteadyReach);

    /// <summary>体の張り <paramref name="tone"/> で腰を上げられる高さ（<see cref="StandReach"/> の式）。</summary>
    private float StandReachAt(float tone)
    {
        var faint = Math.Clamp((1f - tone) / MathF.Max(1e-3f, 1f - _tuning.FaintTone), 0f, 1f);
        if (UsesBrainBalance)
        {
            // 足で立つ体の腰落ちのうち、意識の分は SteadyReach が出す（二重にしない）。腹の臓器の傷みの分（CoreTone）はここに残す。
            var core = Math.Clamp((1f - CoreTone) / MathF.Max(1e-3f, 1f - _tuning.FaintTone), 0f, 1f);
            faint = Lerp(faint, MathF.Min(faint, core), OnFeet);
        }

        return tone >= _tuning.FaintTone
            ? 1f - (_tuning.FaintSag * faint)
            : (1f - (_tuning.FaintSag * faint)) * (tone / MathF.Max(1e-3f, _tuning.FaintTone));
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

            var clear = Math.Clamp((Voxels?.BrainFunction(_tuning.BrainHalvingLoss) ?? 1f) * BrainPerfusion, 0f, 1f);
            return clear >= _tuning.KnockoutConsciousness && StandReachAt(ToneAt(clear) * CoreTone) + _tuning.StirReach >= _tuning.RecoverHeightRatio;
        }
    }

    /// <summary>
    /// 今、腰を上げようとしている高さ（立つ高さに対する割合）。<see cref="StandReach"/> が下がればすぐに下がり（崩れる）、
    /// 上がるときは <see cref="FighterTuning.RiseTime"/> の速さでしか上がらない（ゆっくり起き上がる）。
    /// </summary>
    public float Rise => _rise;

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
        arm.GrabbedPart = best;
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
        arm.GrabbedPart = -1;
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
            : part == p.Abdomen ? h.Chest with { Y = _wholeChestHalfY - h.Chest.Y }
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
    private float StandTargetHeight => MathF.Max(MathF.Max(1e-3f, HalfExtents.Pelvis.Y), (_standHeight * _tuning.StandHeightRatio) - _fallenShortfall);

    /// <summary>
    /// 腰の目標の高さへ入れた、脚を失って短くなった分 [m]（<see cref="LegShortfall"/> を追う）。支えを失った体は重さで落ちるだけなので、
    /// 目標は自由落下より速くは下げない。立つ脚の IK は腰の目標の高さを基準に解くので、目標を一度に下げると、切った瞬間に残った脚の膝が
    /// 新しい低い構えへ折れ（脚のサーボの速さ 17.87 rad/s で約 0.1 秒）、骨盤がまだ高いうちに足が床を離れて倒れた（体の版 157 仮、LegLossTests。
    /// 前のサーボの速さ 5.958 rad/s では膝が遅れて、たまたま落ちる体と揃っていた）。短くなる向きだけ追い、戻る向き（無いが）はすぐ合わせる。
    /// </summary>
    private float _fallenShortfall;

    /// <summary><see cref="_fallenShortfall"/> を下げていく速さ [m/s]（落ち始めから重力で増える）。</summary>
    private float _shortfallFallSpeed;

    private void TickShortfall(float dt)
    {
        var target = LegShortfall;
        if (target <= _fallenShortfall)
        {
            _fallenShortfall = target;
            _shortfallFallSpeed = 0f;
            return;
        }

        _shortfallFallSpeed += MathF.Abs(_world.Gravity.Y) * dt;
        _fallenShortfall = MathF.Min(target, _fallenShortfall + (_shortfallFallSpeed * dt));
        if (_fallenShortfall >= target)
        {
            _shortfallFallSpeed = 0f;
        }
    }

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
        // 基節のある脚（虫）は手を着かない: 4 本以上の脚が体を囲んで着いていて支えに足り、長い鎌の腕は床に届かず、届かない目標へ伸ばす力が体を下へ引いた。
        var post = _cpg is null && ratio < _tuning.RecoverHeightRatio;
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
        return IsKneeKicking(aigisLeft) ? _tuning.Footwork.KickLegTorqueGain : 1f;
    }

    /// <summary>この脚が膝の制御（蹴り）で動かされているか。倍率（<see cref="FootworkTuning.KickLegTorqueGain"/>）が 1 でも蹴りと分かるよう、倍率の値で見分けない。</summary>
    private bool IsKneeKicking(bool aigisLeft)
    {
        foreach (var leg in _legParts)
        {
            if (leg.AigisLeft == aigisLeft && leg.Command is { IsKneeControl: true })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>脚の股・膝のサーボの最大の速さ [rad/s]: 立っている間は <see cref="FootworkTuning.LegServoSpeed"/>、倒れている・起き上がる間は <see cref="FootworkTuning.RiseLegServoSpeed"/>。</summary>
    private float LegServoSpeed => State == FighterState.Standing ? _tuning.Footwork.LegServoSpeed : _tuning.Footwork.RiseLegServoSpeed;

    /// <summary>脚のサーボに最後に書いた最大の速さ（変わったら、強さが同じでも書き直す）。</summary>
    private float _appliedLegServoSpeed = -1f;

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
            var coxaHz = _tuning.Locomotion is { CoxaServoHz: > 0f } stack ? stack.CoxaServoHz : _tuning.Cpg.CoxaServoHz;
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
        var speedChanged = LegServoSpeed != _appliedLegServoSpeed;
        _appliedLegServoSpeed = LegServoSpeed;
        var left = t * MathF.Max(0.01f, LegStrength(true)) * KneeKickTorque(true);
        if (!UsesJointDrive && (Changed(0, left) || speedChanged))
        {
            SetAngularStrength(_legs.LeftHip, HipServoFrequency, _tuning.HipMaxTorque * left, LegServoSpeed);
            SetTwistStrength(_legs.LeftKnee, LegServoFrequency, _tuning.KneeMaxTorque * left, LegServoSpeed);
            SetTwistStrength(_legParts[Footwork.Rear].ToeServo, LegServoFrequency, _tuning.ToeMaxTorque * left);
            if (_cpg is not null)
            {
                SetTwistStrength(_legs.LeftAnkle, LegServoFrequency, _tuning.AnkleMaxTorque * left); // 後ろの脚（TuneRearLegs）と同じ固さ
            }
        }

        var right = t * MathF.Max(0.01f, LegStrength(false)) * KneeKickTorque(false);
        if (!UsesJointDrive && (Changed(4, right) || speedChanged))
        {
            SetAngularStrength(_legs.RightHip, HipServoFrequency, _tuning.HipMaxTorque * right, LegServoSpeed);
            SetTwistStrength(_legs.RightKnee, LegServoFrequency, _tuning.KneeMaxTorque * right, LegServoSpeed);
            SetTwistStrength(_legParts[Footwork.Lead].ToeServo, LegServoFrequency, _tuning.ToeMaxTorque * right);
            if (_cpg is not null)
            {
                SetTwistStrength(_legs.RightAnkle, LegServoFrequency, _tuning.AnkleMaxTorque * right); // 後ろの脚（TuneRearLegs）と同じ固さ
            }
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
        var speed = LegServoSpeed;
        if (_world.HasConstraint(leg.HipServo))
        {
            SetAngularStrength(leg.HipServo, HipServoFrequency, ReserveServo(region, leg.HipServo, Parts.Pelvis, leg.Thigh, _tuning.HipMaxTorque * strength, allowance, dt), speed);
        }

        if (_world.HasConstraint(leg.KneeServo))
        {
            SetTwistStrength(leg.KneeServo, LegServoFrequency, ReserveServo(region, leg.KneeServo, leg.Thigh, leg.Shin, _tuning.KneeMaxTorque * strength, allowance, dt), speed);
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

        LoseLeg(part, broken.Point);
    }

    /// <summary>腿・すね <paramref name="part"/> が <paramref name="cut"/> で支えを失った: その脚は駆動せず、体重を受けられるのは切れ目まで（ほかの部位なら何もしない）。</summary>
    private void LoseLeg(int part, Vector3 cut)
    {
        var p = Parts;
        var side = part == p.LeftThigh || part == p.LeftShin ? 0 : part == p.RightThigh || part == p.RightShin ? 1 : -1;
        if (side >= 0)
        {
            _legSevered[side] = true;
            _legSupport[side] = MathF.Min(_legSupport[side], SupportUpTo(part, cut));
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
            arm.GrabbedPart = -1;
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

    private bool TryFindGround(out float height)
    {
        var pelvis = _world.GetState(Parts.Pelvis).Position;
        // リングもロープも静的。自分や相手の体（動的）は地面とみなさない。
        // 腰を掛けている間は、腰の真下は座面なので、足の下の床から測る（Fighter.Seat.cs）。
        var from = IsSeated ? SeatedGroundProbe : pelvis;
        var hit = _world.Raycast(from, -Vector3.UnitY, _standHeight * 3f, includeStatics: true, includeKinematics: false, includeDynamics: false);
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

        /// <summary>基節のある脚の、すねと腿の目標の向き（ワールド。調べもの用）。</summary>
        public (Quaternion Thigh, Quaternion Shin) BendTarget { get; set; }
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

        /// <summary>肘の向きの目標を、肩 → 拳の軸のまわりに回す角 [rad]（<see cref="HandCommand.Swivel"/>）。</summary>
        public float Swivel { get; set; }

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
            ClosesFist = false;
            OneHandHandle = false;
            Bare = false;
            SlideSpan = null;
            FromAbove = false;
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

        /// <summary>掴んでいる相手の部位の剛体 id（掴んでいなければ −1）。</summary>
        public int GrabbedPart { get; set; } = -1;

        /// <summary>握っている武器: 剛体、拳とつなぐ玉継手、手首の筋肉（角度のサーボ）、前腕に沿わせたときの相対の向き。</summary>
        public HeldWeapon? Held { get; private set; }

        /// <summary>前腕のローカル X × 腕の側 が体から遠い向き。その向きを X にそろえた前腕の枠（右手 = −X 側の腕は Y まわりに半回転）= 手首が中立のときの手の枠。</summary>
        private Quaternion AlongArm => Side > 0f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);

        /// <summary>
        /// 手首が中立のときの、握った物の前腕に対する向き（物のローカル → 前腕のローカル）。柄を握る手は柄が掌を横切る向き（<see cref="GripHand.WeaponInHand"/>）、
        /// はめる物は前腕に沿わせる（素手の拳と同じ向き）。
        /// </summary>
        public Quaternion RestOrientation(bool handle) => handle && FromAbove ? Quaternion.Concatenate(GripHand.WeaponInHand(Hand, Oblique), AlongArm) : AlongArm;

        /// <summary>
        /// 武器を手に置く（<see cref="Wield"/>）ときの、物の前腕に対する向き。柄を握る手は、手首の偏り（橈屈・尺屈）と前腕の回内外を可動域の
        /// <see cref="FighterTuning.WieldRangeShare"/> の中で選び、刃先が体の前 <paramref name="forward"/>（ワールド）へいちばん向く向きにする
        /// （手首の可動域の中の 1 つを選ぶだけで、手首の止めはその歩から効く）。柄を上から握ると刃は前腕に対して立つ（刀は 25〜55°・ロングソードは 45〜75°: 柄が掌を渡る斜めの角 35°・15° と尺屈 30°）ので、拳の今の向きのまま
        /// 置くと、刃が顔・胸の側を向いて構えへ下ろす間に自分を削った（こん棒で首、ロングソード・片手剣で胸 20〜66 セル）。
        /// </summary>
        private Quaternion WieldOrientation(bool handle, FighterTuning tuning, Quaternion forearm, Vector3 forward)
        {
            if (!handle || !FromAbove)
            {
                return RestOrientation(handle);
            }

            var (deviationA, deviationB) = HandSkeleton.Range(1);
            var (lowDeviation, highDeviation) = (tuning.WieldRangeShare * MathF.Min(deviationA, deviationB), tuning.WieldRangeShare * MathF.Max(deviationA, deviationB));
            var twistLimit = tuning.WieldRangeShare * MathF.Min(tuning.ForearmPronationRadians, tuning.ForearmSupinationRadians);
            var axis = Vector3.Normalize(GloveLocal); // 前腕の長軸（前腕のローカル）
            var best = RestOrientation(handle);
            var bestScore = float.NegativeInfinity;
            const int Steps = 8;
            for (var i = 0; i <= Steps; i++)
            {
                // 手の甲の軸の周り。+Y の回りの正の角は指先を −Z へ倒す: 右手（親指 −Z）では橈屈、左手（親指 +Z）では尺屈なので、左手は符号を返す。
                var deviation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -GripHand.ThumbSign(Hand) * (lowDeviation + ((highDeviation - lowDeviation) * i / Steps)));
                var inForearm = Quaternion.Concatenate(Quaternion.Concatenate(GripHand.WeaponInHand(Hand, Oblique), deviation), AlongArm);
                for (var j = 0; j <= 2 * Steps; j++)
                {
                    var twist = Quaternion.CreateFromAxisAngle(axis, twistLimit * ((j / (float)Steps) - 1f));
                    var candidate = Quaternion.Concatenate(inForearm, twist);
                    var score = Vector3.Dot(Vector3.Transform(Vector3.UnitX, Quaternion.Concatenate(candidate, forearm)), forward);
                    if (score > bestScore + 1e-5f)
                    {
                        (best, bestScore) = (candidate, score);
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// 握りの玉継手の物の側の点: 柄を握る手は握る所から手首の点へずらした所（<see cref="GripHand.WristFromHandle"/>）、はめる物と、握りを滑らせる物
        /// （棒・杖: <see cref="SlideSpan"/>）は握る所そのもの（棒の手は軸に沿って滑り、軸の周りに回る握りなので、手首を柄の脇へずらすと、滑らせる・
        /// 握り直す・両手の間隔を詰める近道が柄の軸の上の点で測るのと食い違う。DEBT「握る拳の形と向き」）。
        /// </summary>
        public Vector3 SocketOn(Vector3 gripLocal, bool handle) => handle && FromAbove ? gripLocal + InHeld(GripHand.WristFromHandle(Hand, Oblique)) : gripLocal;

        /// <summary>
        /// 握る所の柄の向きが物の X と違う分の回転（物のローカル。銃の先台は前後に伸びる: <see cref="Weapons.FirearmSpec.SupportTurn"/>）。null なら柄は物の X（ほかの全部の武器）。
        /// </summary>
        public Quaternion? GripTurn { get; set; }

        /// <summary>柄が物の X に沿うとして求めた向き・ずれを、実際の柄の向きへ回す。</summary>
        private Vector3 InHeld(Vector3 local) => GripTurn is { } turn ? Vector3.Transform(local, turn) : local;

        /// <summary>手の中立の枠のベクトルを、握った・はめた物のローカルへ。拳を握ってはめる物は、物の枠がそのまま手の枠（X 指先・Y 手の甲）。</summary>
        private Vector3 HandInHeld(Vector3 inHand) => ClosesFist ? inHand : InHeld(GripHand.ToWeapon(inHand, Hand, Oblique));

        /// <summary>
        /// 武器を握る: 手首を中立にした向き（<see cref="RestOrientation"/>）で、手首の点を拳（グローブの位置）に重ねて置き、玉継手で前腕の先へ、
        /// 手首の筋肉で前腕へつなぐ。柄を握る手は手首の関節（自在継手と可動域の止め: <see cref="AddWristStops"/>）も付ける。
        /// </summary>
        public void Wield(PhysicsWorld world, FighterTuning tuning, int body, Vector3 gripLocal, Vector3 forward)
        {
            var f = world.GetState(GloveBody);
            var handle = !Glove;
            var along = WieldOrientation(handle, tuning, f.Orientation, forward);
            var orientation = Quaternion.Concatenate(along, f.Orientation);
            var fist = GlovePosition(world);
            var socketPoint = SocketOn(gripLocal, handle);
            world.SetDynamicPose(body, fist - Vector3.Transform(socketPoint, orientation), orientation);
            world.SetLinearVelocity(body, f.LinearVelocity);
            var socket = world.AddBallSocket(GloveBody, body, GloveLocal, socketPoint, frequency: GripSocketHz, dampingRatio: GripSocketDamping);
            HoldOrientation = null;
            HoldsPlacement = handle && FromAbove;
            var wrist = world.AddAngularServo(GloveBody, body, along, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Held = new HeldWeapon(body, gripLocal, socket, wrist, along, world.GetMass(body));
            AddWristStops(world, tuning, body);
        }

        /// <summary>
        /// 力の抜けた手（今の手の剛体 <see cref="GloveBody"/>。切れたら破片）に物を付ける: <see cref="Wield"/> と同じ向き（物の X = 手の剛体の
        /// 前腕の向き）で手の点へ置き、同じ固さの玉継手でつなぐ。手首の筋肉は付けない（駆動しない手）。つないだ玉継手を返す。
        /// </summary>
        public int WearLoose(PhysicsWorld world, int body, Vector3 gripLocal)
        {
            var h = world.GetState(GloveBody);
            var along = RestOrientation(handle: false);
            var orientation = Quaternion.Concatenate(along, h.Orientation);
            world.SetDynamicPose(body, GlovePosition(world) - Vector3.Transform(gripLocal, orientation), orientation);
            world.SetLinearVelocity(body, h.LinearVelocity);
            return world.AddBallSocket(GloveBody, body, GloveLocal, gripLocal, frequency: 17.87f, dampingRatio: 1f);
        }

        /// <summary>
        /// 落ちている武器を拾う: 武器は動かさず、前腕の先との玉継手を今のずれ（<paramref name="gripLocal"/> の手首の点と拳）のままつなぎ、手首の筋肉は
        /// 今の（前腕に対する）向きを目標にする。手首の関節の止めも付ける（可動域の外の向きで拾ったら、止めのバネが手首の中へ戻す）。
        /// </summary>
        public void Grasp(PhysicsWorld world, FighterTuning tuning, int body, Vector3 gripLocal)
        {
            HoldOrientation = null; // 保つ向きは握った物ごと（前の物の向きを次の物へ持ち越さない）
            HoldsPlacement = false;
            var socket = world.AddBallSocket(GloveBody, body, GloveLocal, SocketOn(gripLocal, handle: true), frequency: GripSocketHz, dampingRatio: GripSocketDamping);
            var relative = Quaternion.Concatenate(world.GetState(body).Orientation, Quaternion.Conjugate(world.GetState(GloveBody).Orientation));
            var wrist = world.AddAngularServo(GloveBody, body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Held = new HeldWeapon(body, gripLocal, socket, wrist, relative, world.GetMass(body));
            AddWristStops(world, tuning, body);
        }

        /// <summary>柄を握った手首の関節の止め（屈曲の 2 つ・偏りの 2 つ・回内外のねじり）。握っていなければ null。</summary>
        private int[]? _wristStops;

        /// <summary>柄を握った手首の関節が付いている（調べもの・テスト用）。</summary>
        public bool HasWristStops => _wristStops is not null;

        /// <summary>
        /// 柄を握った手（手の格子が乗る物）と前腕の間の関節の、人の可動域の止めを付ける（<see cref="FighterTuning.WristStopHz"/> のバネ）。手は前腕に対して
        /// 3 つの角で動く: 前腕の回内・回外（前腕の長軸の周り。この体の肘は 1 自由度の蝶番で前腕がひねれないので、手の側の関節に持たせる）、手首の
        /// 屈曲・背屈と橈屈・尺屈（<see cref="HandSkeleton.Range"/>: 掌屈 80°・背屈 70°・橈屈 20°・尺屈 30°。素手の手形と同じ表）。手の中立の枠 N
        /// （X 指先・Y 手の甲・Z = X × Y、<see cref="GripHand"/>）で、回内外の後に屈曲・偏りがかかるとき、次の量は他の角に依らない:
        /// <list type="bullet">
        /// <item>手の甲の向きと前腕の長軸のなす角 = 90° + 背屈の角（掌屈は負）: 2 つの円錐の止め（長軸と、長軸の逆向きから）で掌屈・背屈を止める。</item>
        /// <item>手の親指の向きと前腕の長軸のなす角 = 90° + 橈屈の角（尺屈は負。屈曲が大きいと緩む: 実の手首も曲げきると偏りが減る）: 同じく 2 つの円錐で。</item>
        /// <item>手の長軸の、前腕の長軸の周りのねじり = 回内外の角: ねじりの止め（<see cref="FighterTuning.ForearmPronationRadians"/>・
        /// <see cref="FighterTuning.ForearmSupinationRadians"/>）。中立（ねじり 0）は素手の拳と同じ向き（T の姿勢で掌が下 = 回内外の中間）。</item>
        /// </list>
        /// 柄は掌を横切るので、刃と前腕のなす角は手首が中立で 90° − <see cref="Arm.Oblique"/>、尺屈しきって 60° − その角まで（刀 25°・ロングソード 45°）: 刃先を前腕の延長へ向けたり、
        /// 前腕に対して真下へ向けたりするのは手首だけではできず、肩・肘が運ぶ。
        /// </summary>
        public void AddWristStops(PhysicsWorld world, FighterTuning tuning, int body)
        {
            RemoveWristStops(world);
            if (!FromAbove && !ClosesFist)
            {
                return; // 手の向きがはめた物・握った物の向きから決まらない物（トンファーは手の中で回る・盾は前腕に縛る・鎌は人の手でない）と、上から添える握りでない物（棒・片手剣・こん棒）は前の握り（前腕に沿う・止めなし）のまま（SocketOn と同じ。DEBT「握る拳の形と向き」）
            }

            _wristStopsBody = body;
            EngageWristStops(world, tuning);
        }

        /// <summary>止めを待っている（握ったが手首がまだ可動域の外）物の体。止めが付いた・外れたら null。</summary>
        private int? _wristStopsBody;

        /// <summary>
        /// 握った手首が可動域の中に入っていれば止めを付ける（毎歩。<see cref="AddWristStops"/> の直後にも）。可動域の外の向きで握った手（添える手が
        /// 届いた瞬間・拾った瞬間）に止めを付けると、止めのバネが軽い刀を一歩で可動域の中へ弾く（切っ先 30 m/s を超えた）。実の手は、手首の筋肉が柄を
        /// 握り直して可動域の中へ回るまで、骨と靭帯の止めには当たっていない: 手首の筋肉のバネ（<see cref="FighterTuning.WristServoHz"/>）が中へ運び、
        /// 中へ入った歩から止めが効く。
        /// </summary>
        public void EngageWristStops(PhysicsWorld world, FighterTuning tuning)
        {
            if (_wristStopsBody is not { } body || !WristWithinRange(world, tuning, body))
            {
                return;
            }

            _wristStopsBody = null;
            var hz = tuning.WristStopHz;
            var forearmAxis = Vector3.Transform(Vector3.UnitX, AlongArm);
            var back = HandInHeld(Vector3.UnitY); // 手の甲の向き（物のローカル）
            var thumb = HandInHeld(new Vector3(0f, 0f, GripHand.ThumbSign(Hand))); // 親指の向き（物のローカル）
            var (extension, flexion) = HandSkeleton.Range(0); // 負 = 背屈、正 = 掌屈
            var (ulnar, radial) = HandSkeleton.Range(1); // 負 = 尺屈、正 = 橈屈
            // ねじりの止めの基底: Z が手の長軸（前腕の側は前腕の長軸）、X が手の甲。中立の手で両方の基底が重なる（ねじり 0）。
            var basis = Quaternion.CreateFromRotationMatrix(new Matrix4x4(0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f, 0f, 0f, 1f));
            var basisForearm = Quaternion.Concatenate(basis, AlongArm);
            var basisWeapon = ClosesFist ? basis : Quaternion.Concatenate(basis, Quaternion.Conjugate(GripHand.WeaponInHand(Hand, Oblique)));
            if (GripTurn is { } turn)
            {
                basisWeapon = Quaternion.Concatenate(basisWeapon, turn);
            }

            _wristStops =
            [
                world.AddSwingLimit(GloveBody, body, forearmAxis, back, (MathF.PI / 2f) - extension, hz), // 背屈
                world.AddSwingLimit(GloveBody, body, -forearmAxis, back, (MathF.PI / 2f) + flexion, hz), // 掌屈
                world.AddSwingLimit(GloveBody, body, forearmAxis, thumb, (MathF.PI / 2f) + radial, hz), // 橈屈
                world.AddSwingLimit(GloveBody, body, -forearmAxis, thumb, (MathF.PI / 2f) - ulnar, hz), // 尺屈
                world.AddTwistLimit(GloveBody, body, basisForearm, basisWeapon, -tuning.ForearmSupinationRadians, tuning.ForearmPronationRadians, hz), // 回内外
            ];
            if (ClosesFist)
            {
                // 上の円錐は手の甲・親指と長軸の角で測るので、手が 90° を越えて折れると角が戻って見え、折れたまま可動域の中と読む（倒れて力の抜けた体の下でカタールの
                // 手首が 175° で 10 秒止まった）。手の長軸と前腕の長軸のなす角は 180° まで単調なので、同じ可動域（広い方の掌屈）で止める。
                _wristStops = [.. _wristStops, world.AddSwingLimit(GloveBody, body, forearmAxis, HandInHeld(Vector3.UnitX), MathF.Max(-extension, flexion), hz)];
            }
        }

        /// <summary>
        /// 握った物の向きが手首の可動域（<see cref="AddWristStops"/> の 4 つの円錐とねじり）の中か。止めと同じ量を、止めの拘束と同じ枠で測る。
        /// </summary>
        public bool WristWithinRange(PhysicsWorld world, FighterTuning tuning, int body)
        {
            var (dorsal, radialAngle, twist) = WristAngles(world, body);
            var (extension, flexion) = HandSkeleton.Range(0);
            var (ulnar, radial) = HandSkeleton.Range(1);
            // 符号の向き（どちらが回内か）は手で逆になるので、狭い方の角で両側を見る（回内・回外が同じ 80° の間は止めと同じ）。
            return dorsal <= -extension && dorsal >= -flexion && radialAngle <= radial && radialAngle >= ulnar
                && MathF.Abs(twist) <= MathF.Min(tuning.ForearmSupinationRadians, tuning.ForearmPronationRadians);
        }

        /// <summary>
        /// 握った物に対する手首の 3 つの角 [rad]（止めと同じ量）: 背屈（正。掌屈は負）・橈屈（正。尺屈は負）・回内外のねじり（中立 = 素手の拳の向き）。
        /// </summary>
        public (float Dorsal, float Radial, float Twist) WristAngles(PhysicsWorld world, int body)
        {
            var forearm = world.GetState(GloveBody).Orientation;
            var weapon = world.GetState(body).Orientation;
            var axis = Vector3.Transform(Vector3.Transform(Vector3.UnitX, AlongArm), forearm);
            var back = Vector3.Transform(HandInHeld(Vector3.UnitY), weapon);
            var thumb = Vector3.Transform(HandInHeld(new Vector3(0f, 0f, GripHand.ThumbSign(Hand))), weapon);
            var dorsal = AngleBetween(axis, back) - (MathF.PI / 2f); // 手の甲と前腕の長軸のなす角 = 90° + 背屈
            var radialAngle = AngleBetween(axis, thumb) - (MathF.PI / 2f); // 親指と長軸 = 90° + 橈屈

            // 回内外: 手の長軸を前腕の長軸へ最短の回転で重ねたときの、手の甲と前腕の中立の手の甲のなす符号つきの角（ねじりの止めと同じ分け方）。
            var handAxis = Vector3.Transform(HandInHeld(Vector3.UnitX), weapon);
            var handBack = Vector3.Transform(back, ShortestArc(handAxis, axis));
            var neutralBack = Vector3.Transform(Vector3.Transform(Vector3.UnitY, AlongArm), forearm);
            var twist = MathF.Atan2(Vector3.Dot(Vector3.Cross(neutralBack, handBack), axis), Vector3.Dot(neutralBack, handBack));
            return (dorsal, radialAngle, twist);
        }

        private static float AngleBetween(Vector3 a, Vector3 b) =>
            MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1f, 1f));

        /// <summary>a を b へ重ねる最短の回転（a と b が逆向きに近いときは a に垂直な軸で半回転）。</summary>
        private static Quaternion ShortestArc(Vector3 a, Vector3 b)
        {
            a = Vector3.Normalize(a);
            b = Vector3.Normalize(b);
            var cross = Vector3.Cross(a, b);
            var dot = Vector3.Dot(a, b);
            if (dot < -0.9999f)
            {
                var perpendicular = MathF.Abs(a.X) < 0.9f ? Vector3.Cross(a, Vector3.UnitX) : Vector3.Cross(a, Vector3.UnitY);
                return Quaternion.CreateFromAxisAngle(Vector3.Normalize(perpendicular), MathF.PI);
            }

            return Quaternion.Normalize(new Quaternion(cross, 1f + dot));
        }

        /// <summary>柄の軸まわりのトルクを摩擦で伝える握り（両手で握った棒・長柄だけ。<see cref="Fighter.DriveGripRolls"/>）の拘束。無ければ null。</summary>
        public int? GripRoll { get; private set; }

        /// <summary>前の歩の、武器の向きの目標（ワールド。目標が軸まわりに回る速さを差分で出す）。</summary>
        public Quaternion? LastRollTarget { get; set; }

        /// <summary>握っている柄の半径 [m]（握るときに武器から決まる）。</summary>
        public float GripRadius { get; set; }

        /// <summary>柄を、前腕に対して軸まわりに <paramref name="speed"/> [rad/s] で、<paramref name="torque"/> [N·m] まで回す・止める。</summary>
        public void HoldGripRoll(PhysicsWorld world, int body, float speed, float torque)
        {
            if (GripRoll is { } id && world.HasConstraint(id))
            {
                world.SetAxisMotor(id, speed, torque);
                return;
            }

            GripRoll = world.AddAxisMotor(body, GloveBody, Vector3.UnitX, speed, torque);
        }

        /// <summary>柄の軸まわりのトルクを伝えるのをやめる（放した・滑らせた・片手になった・腕が力を失った）。</summary>
        public void RemoveGripRoll(PhysicsWorld world)
        {
            LastRollTarget = null;
            if (GripRoll is { } id && world.HasConstraint(id))
            {
                world.RemoveConstraint(id, forget: true);
            }

            GripRoll = null;
        }

        /// <summary>手首の関節の止めを外す（放した・滑らせた・腕が力を失った）。</summary>
        public void RemoveWristStops(PhysicsWorld world)
        {
            RemoveGripRoll(world); // 握りの拘束は止めと同じ時に外れる
            _wristStopsBody = null;
            if (_wristStops is null)
            {
                return;
            }

            foreach (var id in _wristStops)
            {
                if (world.HasConstraint(id))
                {
                    world.RemoveConstraint(id, forget: true);
                }
            }

            _wristStops = null;
        }

        /// <summary>添えて握っていた手を、その握りのまま武器を握る手（利き手）にする（関節と手首の筋肉はそのまま）。</summary>
        public void PromoteSupport(PhysicsWorld world)
        {
            HoldOrientation = null; // 保つ向きは握った物ごと（前の物の向きを次の物へ持ち越さない）
            HoldsPlacement = false;
            if (Support is not { Socket: not null } support)
            {
                return;
            }

            var along = Quaternion.Concatenate(world.GetState(support.Body).Orientation, Quaternion.Conjugate(world.GetState(GloveBody).Orientation));
            Held = new HeldWeapon(support.Body, support.GripLocal, support.Socket, support.Wrist, along, world.GetMass(support.Body));
            Support = null;
            GripHome = null; // 両手で滑らせて行く途中だった所
        }

        /// <summary>手の中で滑らせられる範囲（武器のローカル X。滑らせられない武器・素手・グローブは null）。</summary>
        public (float Min, float Max)? SlideSpan { get; set; }

        /// <summary>
        /// 柄を上から添える握り（<see cref="GripHand"/>: 柄が掌を斜めに横切り、手首の点は柄から峰の側へずれ、手首に人の可動域の止めが付く）か。
        /// 体の版 131 では両手の剣（刀・ロングソード: <see cref="Weapons.Weapon.HeldFromAbove"/>）だけ。他の握る物（片手剣・こん棒・バット・棒）は
        /// 前の握り（拳を柄に沿わせ、手首の点 = 握る所、止めなし）のまま（DEBT「握る拳の形と向き」）。
        /// </summary>
        public bool FromAbove { get; set; }

        /// <summary>上から添える握りで、柄が掌を斜めに渡る角 [rad]（<see cref="Weapons.Weapon.HandleObliqueOf"/>。握るときに武器から決まる）。</summary>
        public float Oblique { get; set; } = GripHand.DefaultObliqueRadians;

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
                Held = held with { GripLocal = grip, Socket = world.AddBallSocket(GloveBody, held.Body, GloveLocal, SocketOn(grip, !Glove), frequency: GripSocketHz, dampingRatio: GripSocketDamping) };
            }
            else if (Support is { Socket: null } support)
            {
                Support = support with { GripLocal = grip, Socket = world.AddBallSocket(GloveBody, support.Body, GloveLocal, SocketOn(grip, handle: true), frequency: GripSocketHz, dampingRatio: GripSocketDamping), Reaching = false };
            }
        }

        /// <summary>添えている手の握る点を動かす（玉継手のずれだけを変える。もう同じ点なら何もしない）。</summary>
        public void SlideSupport(PhysicsWorld world, Vector3 grip)
        {
            if (Support is { Socket: { } socket } support && support.GripLocal != grip)
            {
                world.SetBallSocketOffsets(socket, GloveLocal, SocketOn(grip, handle: true));
                Support = support with { GripLocal = grip };
            }
        }

        /// <summary>握っている所を武器の軸に沿って X へずらす（玉継手のずれだけを変える）。</summary>
        public void MoveGrip(PhysicsWorld world, float x)
        {
            var grip = new Vector3(x, 0f, 0f);
            if (Held is { Socket: { } hs } held)
            {
                world.SetBallSocketOffsets(hs, GloveLocal, SocketOn(grip, !Glove));
                Held = held with { GripLocal = grip };
            }
            else if (Support is { Socket: { } ss } support)
            {
                world.SetBallSocketOffsets(ss, GloveLocal, SocketOn(grip, handle: true));
                Support = support with { GripLocal = grip };
            }
        }

        /// <summary>向きの指令が無い間に保つ、指令が途切れた瞬間（握った瞬間）の武器の向き（体フレーム。手首の筋肉を付け直す・握り直すと取り直す）。</summary>
        public Quaternion? HoldOrientation { get; set; }

        /// <summary>向きの指令が無い間に保つ武器の向き（体フレーム）: 無ければ今の武器の向きを取って保つ。</summary>
        public Quaternion HeldInFrame(PhysicsWorld world, BodyFrame frame) => (HoldsPlacement && FromAbove && !Glove) || SlideSpan is not null || Held is not { } held
            ? HeldOrientationInFrame(world, frame)
            : Quaternion.Concatenate(Quaternion.Concatenate(held.Along, world.GetState(GloveBody).Orientation), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -frame.YawRadians));

        /// <summary>
        /// 柄を握る物の向きを選んである（手に置いた: <see cref="Wield"/>、または向きの指令を受けた）か: 指令の無い間、その向きを体フレームで保つ。拾ったばかりの物は選んでおらず、前腕に沿わせる。
        /// </summary>
        public bool HoldsPlacement { get; private set; }

        private Quaternion HeldOrientationInFrame(PhysicsWorld world, BodyFrame frame) =>
            HoldOrientation ??= Quaternion.Concatenate(world.GetState(WeaponBody!.Value).Orientation, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -frame.YawRadians));

        /// <summary>手首の筋肉（角度のサーボ）が付いている。</summary>
        public bool HasWrist => (Held?.Wrist ?? Support?.Wrist) is not null;

        /// <summary>手首の筋肉を外す。</summary>
        public void RemoveWrist(PhysicsWorld world)
        {
            HoldOrientation = null;
            RemoveWristStops(world);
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
            var relative = Quaternion.Concatenate(world.GetState(body).Orientation, Quaternion.Conjugate(world.GetState(GloveBody).Orientation));
            var wrist = world.AddAngularServo(GloveBody, body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            if (Held is { } held)
            {
                Held = held with { Wrist = wrist };
            }
            else if (Support is { } support)
            {
                Support = support with { Wrist = wrist };
            }

            AddWristStops(world, tuning, body);
        }

        /// <summary>握っている・添えている物を、つないだ関節はそのままに手放したことにする（呼び出し側が関節を引き取る）。</summary>
        public void Abandon()
        {
            Held = null;
            Support = null;
            SlideSpan = null;
            FromAbove = false;
        }

        /// <summary>武器を放す。</summary>
        public void Unwield(PhysicsWorld world)
        {
            HoldOrientation = null; // 保つ向きは握った物ごと（前の物の向きを次の物へ持ち越さない）
            HoldsPlacement = false;
            if (Held is not { } held)
            {
                return;
            }

            RemoveWristStops(world);
            ClosesFist = false; // 外した手は拳を握り込んでいない（残すと、次に物へ添える手の手首まで固いままになる）
            WornLever = false;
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
                FromAbove = false;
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
                // 向きの指令が無ければ、柄を握った手は、選んだ向き（手に置いた向き: WieldOrientation か、最後の向きの指令が途切れた瞬間の向き）を
                // 体フレームで保つ（前腕が動いても、武器が体に対して同じ向きになるよう、毎歩目標を求め直す。前腕に対して保つと、助走の構えへ手を
                // 上げる間に刃が胸を横切った）。拾ったばかりで向きを選んでいない物は前腕に沿わせる（床に落ちていた向きを体に対して保つと、刃が
                // 下を向いたまま添える手が届かなかった）。滑らせられる武器は握った瞬間の向きを保つ。添える手は利き手と同じ向きを目標にする（Fighter.MainHandRest）。
                if ((SlideSpan is not null || (HoldsPlacement && FromAbove && !Glove && Held is not null)) && WeaponBody is not null)
                {
                    local = HeldInFrame(world, frame);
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

            // 向きの指令があるときは、握った瞬間の向きは使わない（手に置いた向きも、指令が来たらもう保たない）。
            if (orientationLocal is not null)
            {
                HoldOrientation = null;
                HoldsPlacement = true;
            }

            var desired = Quaternion.Concatenate(local, yaw);
            var f = world.GetState(GloveBody);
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

        /// <summary>持っている棒・長柄の重さを支えるために先に出す力 [N]（<see cref="Fighter.HeldLoad"/> が毎歩決める。滑らせない武器・素手は 0）。</summary>
        public Vector3 HeldLoad { get; set; }

        /// <summary>重心をはさんで持ち上げた長柄の、両手で握れた後に滑らせて行く握る所（武器のローカル X。着いたら null）。</summary>
        public float? GripHome { get; set; }

        /// <summary>添える手が握りに届いた: 拳と武器を玉継手でつなぎ、手首の筋肉（今の握りの向きを目標に）を付ける。</summary>
        public void CloseSupport(PhysicsWorld world, FighterTuning tuning)
        {
            if (Support is not { Socket: null } support)
            {
                return;
            }

            var socket = world.AddBallSocket(GloveBody, support.Body, GloveLocal, SocketOn(support.GripLocal, handle: true), frequency: GripSocketHz, dampingRatio: GripSocketDamping);
            var relative = Quaternion.Concatenate(world.GetState(support.Body).Orientation, Quaternion.Conjugate(world.GetState(GloveBody).Orientation));
            var wrist = world.AddAngularServo(GloveBody, support.Body, relative, NewWristHz(tuning), WristDamping(tuning), tuning.ArmMuscleSpeed, 0f, NewWristTorque(tuning));
            Support = support with { Socket = socket, Wrist = wrist, Reaching = false };
            AddWristStops(world, tuning, support.Body);
        }

        /// <summary>添えていた手を放す。</summary>
        public void ReleaseSupport(PhysicsWorld world)
        {
            if (Support is { } support)
            {
                RemoveWristStops(world);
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
                FromAbove = false;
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
        private float NewWristHz(FighterTuning tuning) => WristHz(tuning) * MathF.Sqrt(ShareOf(tuning)) * WristInertiaKeep;

        /// <summary>手首の固さに掛ける、握る手の質量での慣性の増えの打ち消し（<see cref="Fighter.KeepWristStiffness"/>）。</summary>
        public float WristInertiaKeep { get; set; } = 1f;

        private float NewWristTorque(FighterTuning tuning) => WristTorque(tuning) * tuning.TorqueScale * ShareOf(tuning) * Math.Max(0.01f, LastWristScale);

        /// <summary>手首のバネに掛ける割合: 握り込んだ手首で両手の間は <see cref="FighterTuning.TwoHandWristShare"/>、それ以外は <see cref="WristShare"/>。</summary>
        private float ShareOf(FighterTuning tuning) => Clenched && SharedGrip ? tuning.TwoHandWristShare : WristShare;

        /// <summary>はめた物の中で手を握り込んで手首を固める（<see cref="Weapons.Weapon.ClenchesWrist"/>: グローブ・拳・カタール・鎌…）。片手で刀を支えるのと同じ握り込んだ手首で回す。</summary>
        public bool WornLever { get; set; }

        /// <summary>はめた物の中で拳を握っている（<see cref="Weapons.Weapon.ClosesFist"/>）: はめた物の向きが手の向きなので、人の手首の可動域で止まる。</summary>
        public bool ClosesFist { get; set; }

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
                world.SetAngularServoSettings(id, WristHz(tuning) * MathF.Sqrt(share) * WristInertiaKeep, WristTorque(tuning) * tuning.TorqueScale * share * Math.Max(0.01f, scale), WristDamping(tuning));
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
            // 腕が体から外れて関節が無いとき（Severed に移る前の 1 歩を含む）、無い関節の筋は動かさない（肩・肘ごと）。
            if (world.HasConstraint(ShoulderServo))
            {
                world.SetAngularServoSettings(ShoulderServo, tuning.ArmServoHz, tuning.ShoulderMaxTorque * tuning.TorqueScale * Math.Max(0.01f, shoulderScale));
            }

            if (world.HasConstraint(ElbowServo))
            {
                world.SetTwistServoSettings(ElbowServo, tuning.ArmServoHz, tuning.ElbowMaxTorque * tuning.TorqueScale * Math.Max(0.01f, elbowScale));
            }
        }

        /// <summary>
        /// 柄を握った手の、武器の向きの目標（ワールド）。<see cref="Pole"/> が肘の向き（IK の極）をこれに合わせて選ぶ。
        /// 武器の向きの指令が無い・柄を握っていない歩は null（<see cref="Fighter"/> が毎歩 <see cref="Drive"/> の前に決める）。null の歩は、肘の向きの
        /// 前の歩の記憶（<see cref="GripSwivel"/> の粘り）も忘れる（放した・持ち替えた後の最初の握りが、前の握りの肘の向きに引かれない）。
        /// </summary>
        public Quaternion? GripWeapon
        {
            get => _gripWeapon;
            set
            {
                _gripWeapon = value;
                if (value is null)
                {
                    _lastSwivel = null;
                }
            }
        }

        private Quaternion? _gripWeapon;

        /// <summary>柄を握った手の肘の向きを探す、肩 → 拳の軸の周りの候補の数（10° ごと）。</summary>
        private const int SwivelSamples = 36;

        /// <summary>
        /// 肘を向ける点（IK の極）。Tuck 0: 肩から下・外・やや後ろ（今までの形）。Tuck 1: 下・わずかに内・前（脇を締めて肘を脇腹の前へ）。
        /// 間はなめらかにつなぐ（場合分けしない）。柄を握った手は、武器の向きの目標（<see cref="GripWeapon"/>）を手首がいちばん楽に持てる肘の向きを選ぶ（<see cref="GripSwivel"/>）。
        /// </summary>
        private Vector3 Pole(Vector3 shoulder, BodyFrame frame, float reach, float tuck, Vector3? target = null, FighterTuning? tuning = null)
        {
            var pole = PoleBeforeSwivel(shoulder, frame, reach, tuck, target, tuning);
            return Swivel == 0f || target is not { } hand ? pole : ArmIk.Swivel(shoulder, hand, pole, Swivel * Side);
        }

        private Vector3 PoleBeforeSwivel(Vector3 shoulder, BodyFrame frame, float reach, float tuck, Vector3? target, FighterTuning? tuning)
        {
            // 肘打ち: 肘の点の目標（体フレーム）がそのまま極になる（肘がその点の向きへ出る）。
            if (ElbowAim is { } elbowAim)
            {
                return frame.LocalToWorld(elbowAim);
            }

            var t = float.IsFinite(tuck) ? Math.Clamp(tuck, 0f, 1f) : 0f;
            var outward = 0.6f - (0.75f * t);
            var back = 0.3f - (0.45f * t);
            var pole = shoulder + (((-Vector3.UnitY * 1.0f) + (frame.Rotate(Vector3.UnitX * Side) * outward) - (frame.Forward * back)) * reach);
            if (GripWeapon is { } weapon && target is { } aim && tuning is not null)
            {
                return GripSwivel(shoulder, aim, pole, frame.Rotate(Vector3.UnitX * -Side), weapon, reach, tuning);
            }

            return pole;
        }

        /// <summary>
        /// 柄を握った手の肘の向き（肩 → 拳の軸の周りの角）を、武器の向きの目標 <paramref name="weapon"/> を持つ手首の角（背屈・橈屈・回内外、
        /// <see cref="WristAngles"/> と同じ量）がそれぞれの可動域に対していちばん小さくなる所に選ぶ。この体の肘は 1 自由度の蝶番なので、肘の向きが
        /// 前腕の向きと前腕のひねり（手の甲の中立 = 蝶番の軸）を決める。実の腕も肩の内旋・外旋で肘の向きを変えて、手首を楽な角に保ったまま刀の向きを
        /// 運ぶ（肘の向きを手首の楽さから選ぶのは、人の腕の到達の研究で知られた振る舞い）。肘を外へ張った今までの向きのままだと、刃の向きを手首だけで
        /// 作ることになり、止めに当たって刀が横を向いた（2026-12-16）。肩の負担（今までの向き = 腕の既定の極から肘を内へ・外へ回す肩の回旋の、可動域に対する比の 2 乗。手首と同じ式: <see cref="FighterTuning.GripSwivelInwardRadians"/>・<see cref="FighterTuning.GripSwivelOutwardRadians"/>）と前の歩の向き（<see cref="FighterTuning.GripSwivelPreviousBias"/>: 肘が歩ごとに跳ぶと構えの切っ先が揺れ続ける）からの離れも数え、候補は 10° ごと。
        /// </summary>
        /// <remarks>
        /// 肩の負担を数えないと、手首を楽にするためだけに肘を体の内・上へ半回転まで回し、体の近くに刀を置いたとき肘が胸の前へ入って不自然に曲がった（elbowcard: 肘が
        /// 内へ 45° を越える時間 46〜95 %、2026-12-16）。肩と手首の負担を 1 つの式で比べるので、刀の向きが腕に無理をさせるときは手首が止めへ寄り、刀の向きの方が譲る。
        /// </remarks>
        private Vector3 GripSwivel(Vector3 shoulder, Vector3 aim, Vector3 defaultPole, Vector3 inward, Quaternion weapon, float reach, FighterTuning tuning)
        {
            var toAim = aim - shoulder;
            var distance = toAim.Length();
            if (distance < 1e-4f)
            {
                return defaultPole;
            }

            var d = toAim / distance;
            var span = Math.Clamp(distance, MathF.Abs(UpperLength - LowerLength) + 1e-4f, (UpperLength + LowerLength) * 0.9999f);
            var a = ((UpperLength * UpperLength) - (LowerLength * LowerLength) + (span * span)) / (2f * span);
            var h = MathF.Sqrt(MathF.Max(0f, (UpperLength * UpperLength) - (a * a)));
            var hand = shoulder + (d * span);
            var e1 = defaultPole - shoulder;
            e1 -= d * Vector3.Dot(e1, d);
            if (e1.LengthSquared() < 1e-8f)
            {
                return defaultPole;
            }

            e1 = Vector3.Normalize(e1);
            var e2 = Vector3.Cross(d, e1);
            // 肩の負担の重み: 肘が肩 → 拳の軸から離れている度合いの 2 乗（伸ばした腕は 0: 肘の向きを回しても肘はほとんど動かず、肩もほとんど回らない。
            // 曲げた腕 = 刀を体の近くに置いた構え・引きつけでは 1）。
            var fold = (h / UpperLength) * (h / UpperLength);
            var inwardness = Vector3.Dot(e2, inward); // e2 の向きへ回すと肘が体の内へ入る度合い（手が体の前を横切ると 0 に近く、内・外の区別がつかない）
            var handX = Vector3.Transform(InHeld(GripHand.ToWeapon(Vector3.UnitX, Hand, Oblique)), weapon);
            var handBack = Vector3.Transform(InHeld(GripHand.ToWeapon(Vector3.UnitY, Hand, Oblique)), weapon);
            var thumb = Vector3.Transform(InHeld(GripHand.ToWeapon(new Vector3(0f, 0f, GripHand.ThumbSign(Hand)), Hand, Oblique)), weapon);
            var (extension, flexion) = HandSkeleton.Range(0);
            var (ulnar, radial) = HandSkeleton.Range(1);
            var twistLimit = MathF.Min(tuning.ForearmPronationRadians, tuning.ForearmSupinationRadians);
            var over = tuning.WristOverLimitWeight;
            float Cost(float phi)
            {
                var bend = (MathF.Cos(phi) * e1) + (MathF.Sin(phi) * e2);
                var forearm = Vector3.Normalize(hand - (shoulder + (d * a) + (bend * h)));
                var normal = Vector3.Cross(bend, d); // = ArmIk.BendNormal（極の向きと肩 → 拳の軸から）
                var neutralBack = Side < 0f ? normal : -normal; // 前腕の Y = 蝶番の軸（ArmIk.JointTargets の符号）
                var dorsal = AngleBetween(forearm, handBack) - (MathF.PI / 2f);
                var radialAngle = AngleBetween(forearm, thumb) - (MathF.PI / 2f);
                var swungBack = Vector3.Transform(handBack, ShortestArc(handX, forearm));
                var twist = MathF.Atan2(Vector3.Dot(Vector3.Cross(neutralBack, swungBack), forearm), Vector3.Dot(neutralBack, swungBack));
                return Strain(dorsal / (dorsal >= 0f ? -extension : flexion), over) + Strain(radialAngle / (radialAngle >= 0f ? radial : -ulnar), over)
                    + Strain(twist / twistLimit, over) + (fold * ShoulderStrain(MathF.Atan2(MathF.Sin(phi), MathF.Cos(phi)), inwardness, tuning))
                    + (_lastSwivel is { } previous ? tuning.GripSwivelPreviousBias * (1f - Vector3.Dot(bend, previous)) : 0f);
            }

            var step = 2f * MathF.PI / SwivelSamples;
            var bestPhi = 0f;
            var bestCost = float.MaxValue;
            for (var i = 0; i < SwivelSamples; i++)
            {
                var cost = Cost(step * i);
                if (cost < bestCost)
                {
                    (bestCost, bestPhi) = (cost, step * i);
                }
            }

            // 候補の刻み（10°）のまま選ぶと、構えの間も肘の目標が 10° ずつ跳んで切っ先が揺れ続けるので、前後の候補との放物線で最小の所まで詰める。
            var (before, after) = (Cost(bestPhi - step), Cost(bestPhi + step));
            var curvature = before - (2f * bestCost) + after;
            if (curvature > 1e-6f)
            {
                // 負担は止めの所で折れる（Strain・符号の分かれ）ので、詰めた所が候補より少し悪い歩もある。それでも候補へ戻さない: 戻すと、そのたびに
                // 肘の目標が最大 5° 跳び、片手の刀の振れ戻りが 12° の上限を越えた（14.8°、VrWeaponHandlingTests、2026-12-16）。
                bestPhi += Math.Clamp(0.5f * (before - after) / curvature, -0.5f, 0.5f) * step;
            }

            var best = (MathF.Cos(bestPhi) * e1) + (MathF.Sin(bestPhi) * e2);
            _lastSwivel = best;
            return shoulder + (best * reach);
        }

        /// <summary>
        /// 肘を既定の極から肩 → 拳の軸の周りに <paramref name="swivel"/> [rad] 回したときの肩の負担: 回旋の可動域に対する比を手首と同じ <see cref="Strain"/> で数える（越えた分の重みは手首より軽い: <see cref="FighterTuning.GripSwivelShoulderOverLimitWeight"/>）。
        /// <paramref name="inwardness"/> は正の向きへ回すと肘が体の内へ入る度合い（−1〜1）。可動域は内（<see cref="FighterTuning.GripSwivelInwardRadians"/>）と
        /// 外（<see cref="FighterTuning.GripSwivelOutwardRadians"/>）の間を、内・外のはっきりする度合いでなめらかにつなぐ（手が体の前を横切って内・外が決まらない所で、
        /// 歩ごとに可動域が入れ替わって負担が跳ばないように）。
        /// </summary>
        private static float ShoulderStrain(float swivel, float inwardness, FighterTuning tuning)
        {
            var side = Math.Clamp(MathF.Sign(swivel) * inwardness * ShoulderSideSharpness, -1f, 1f); // 1 = 内へ回す、−1 = 外へ回す
            var limit = (0.5f * (tuning.GripSwivelInwardRadians + tuning.GripSwivelOutwardRadians)) + (0.5f * side * (tuning.GripSwivelInwardRadians - tuning.GripSwivelOutwardRadians));
            return Strain(swivel / limit, tuning.GripSwivelShoulderOverLimitWeight);
        }

        /// <summary>内・外の度合い（e2 と体の内の向きの内積）がこれの逆数（0.25）を越えれば、可動域を内・外の値そのままにする（それより小さい所だけつなぐ）。</summary>
        private const float ShoulderSideSharpness = 4f;

        /// <summary>前の歩で <see cref="GripSwivel"/> が選んだ肘の向き（肩 → 拳の軸に垂直な単位ベクトル）。</summary>
        private Vector3? _lastSwivel;

        /// <summary>
        /// 可動域に対する角の比 <paramref name="r"/>（1 = 止め）の手首の負担: 中では比の 2 乗、止めを越える分は骨と靭帯に当たるので
        /// <paramref name="overWeight"/> 倍で数える（<see cref="FighterTuning.WristOverLimitWeight"/>）。
        /// </summary>
        private static float Strain(float r, float overWeight)
        {
            var over = MathF.Max(0f, MathF.Abs(r) - 1f);
            return (r * r) + (overWeight * over * over);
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
                : Pole(shoulder, frame, reach, tuck, target, tuning);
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
            var h = GloveBody == Forearm ? f : world.GetState(GloveBody); // 折れてつながった・添え木をした前腕の手は、折れた先に付いている
            var glove = h.Position + Vector3.Transform(GloveLocal, h.Orientation);
            var gloveVelocity = h.LinearVelocity + Vector3.Cross(h.AngularVelocity, glove - h.Position);
            // 拳を出していく間（spring）は、目標の手前でブレーキをかけない指令にする（減衰を弱める）: 実際のパンチも、当たるまで止める筋肉へ指令を出さない。
            var kd = tuning.HandKd * (1f + ((tuning.LooseHandDamping - 1f) * Math.Clamp(spring, 0f, 1f)));
            var accel = FighterMath.HandAccel(glove, gloveVelocity, target, _targetVelocity, tuning.HandKp, kd);
            // 武器を握っていれば、拳は前腕と一緒に武器の重さも引く（武器の慣性は、この力と手首のトルクで動かす）。
            var chainMass = world.GetMass(UpperArm) + world.GetMass(Forearm) + CarriedMass;
            var desired = (accel * chainMass) + HeldLoad;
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
