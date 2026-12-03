using System.Numerics;
using System.Runtime.InteropServices;

namespace MiniRing.Locomotion;

/// <summary>
/// 重心と足裏の層（docs/plans/LOCOMOTION_LAYER_PLAN.md）の P3a: 立つ・体重移動。毎物理の歩に（<c>DriveBody</c> の頭で）、
/// (1) 足裏の点と捕捉点を測り（<see cref="LocomotionState"/>）、(2) 捕捉点の参照へ戻す床の力（CMP の指令・縦の力、§3.3・§3.5）を決め、
/// (3) 着いている足裏の点へ摩擦の四角錐の中で配り（<see cref="WrenchDistribution"/>、§3.7）、(4) 各関節が先の部位の重さと床の力を受け止めるトルク（静力学、§3.8）に
/// 姿勢の PD を足して <see cref="Fighter.ApplyJointTorque"/> で掛ける。外の力（ホバー・足を引く力・体を足へ運ぶ力）は使わない。
/// 脚の内蔵サーボは、床の力のトルクと別のバネとして足されて喧嘩するので、立っている間は切る（<see cref="LocomotionTuning.SilenceLegServos"/>）。
/// 胴の向きの経路（§3.4 の 3、着いている足の股）・片足・足の運びは P3b 以降。
/// </summary>
internal sealed class LocomotionLayer
{
    private const float Epsilon = 1e-4f;

    private readonly LocomotionTuning _tuning;
    private float _weight;
    private WrenchDistribution _distribution;
    private Vector3[] _forces = [];
    private readonly Dictionary<int, List<(Vector3 Point, Vector3 Force)>> _byBody = [];
    private readonly List<PostureJoint> _posture = [];
    private readonly List<ContactPoint> _points = new(16);
    private readonly Dictionary<int, Quaternion> _footRef = [];
    private readonly List<int> _owners = new(16);
    private readonly List<Vector3> _pairPoints = new(16);
    private readonly List<JointLimit> _limits = new(16);
    private Quaternion _attitudeRef = Quaternion.Identity;
    private Quaternion _attitudeSettled = Quaternion.Identity;
    private float _yawSettled;
    private bool _attitudeCaptured;
    private int _calls;
    private bool _armed;
    private float _heightRef;
    private Vector2 _captureRef;
    private Vector2 _center0;
    private Vector2 _center1;
    private float _defaultShift;
    private Vector2 _perpendicular;
    private const int JointsPerLeg = 4;
    private readonly Vector3[] _postureTorque = new Vector3[2 * JointsPerLeg];
    private readonly Vector3[] _groundCenter = new Vector3[2];
    private readonly int[] _groundCount = new int[2];
    private readonly Vector3[] _arm = new Vector3[3];
    private readonly ForceRangeProjector _projector = new();

    public LocomotionLayer(LocomotionTuning tuning, float weight)
    {
        _tuning = tuning;
        _weight = weight;
        _distribution = new WrenchDistribution(weight, tuning.WrenchEpsilon);
    }

    /// <summary>立っている間、脚の内蔵サーボを切るか（層が駆動を持っている歩）。</summary>
    public bool SilencesLegServos { get; private set; }

    /// <summary>直前の歩で配った床の力の合計（診断）。</summary>
    public Vector3 DistributedTotal { get; private set; }

    /// <summary>非有限のトルク（NaN・∞）を捨てた回数（診断。0 でなければ層の計算に異常がある。試合は止めず、その歩の駆動を飛ばす）。</summary>
    public int NonFiniteSkips { get; private set; }

    /// <summary>直前の歩で足ごとに配った床の力（診断。[0] = 足 0）。</summary>
    public Vector3[] FootDistributed { get; } = new Vector3[2];

    /// <summary>直前の歩で配った点の数を足ごとに（診断）。</summary>
    public int[] FootPointCount { get; } = new int[2];

    /// <summary>直前の歩の CMP の指令（床の点、XZ。診断）と、水平の力・縦の力の指令。</summary>
    public Vector2 CommandedCmp { get; private set; }

    /// <summary>直前の歩の指令の力（診断）。</summary>
    public Vector3 CommandedForce { get; private set; }

    /// <summary>直前の歩で配りが満たせなかった力の差（配った合計 − 指令。診断）。</summary>
    public Vector3 DistributionShortfall => DistributedTotal - CommandedForce;

    /// <summary>直前の歩で着いていた足裏の点の数（診断）。</summary>
    public int Grounded { get; private set; }

    /// <summary>捕捉点の参照と実測の差（診断。立ち姿が落ち着くまでは 0）。</summary>
    public Vector2 CaptureError { get; private set; }

    /// <summary>直前の歩の参照の捕捉点（診断。落ち着くまでは重心の位置）。</summary>
    public Vector2 CaptureReference => _armed ? _captureRef : Vector2.Zero;

    /// <summary>落ち着いたときに取った、重心の高さの参照（床から）。診断。</summary>
    public float HeightReference => _heightRef;

    /// <summary>骨盤のヨーの、落ち着いたときの向きからのずれ [rad]（診断。<see cref="LocomotionTuning.YawHoldHz"/> が 0 より大きいときだけ更新）。</summary>
    public float YawError { get; private set; }

    private float _yawRef;

    private static float WrapAngle(float a)
    {
        while (a > MathF.PI)
        {
            a -= 2f * MathF.PI;
        }

        while (a < -MathF.PI)
        {
            a += 2f * MathF.PI;
        }

        return a;
    }

    /// <summary>落ち着いて参照を取ったか。</summary>
    public bool Armed => _armed;

    /// <summary>層が駆動を持たない歩（倒れている・起き上がる）: 内蔵サーボを戻す。基準は取り直す（立ち直したときの姿勢が新しい基準）。</summary>
    public void Release()
    {
        SilencesLegServos = false;
        _components?.Release();
        _posture.Clear();
        _footRef.Clear();
        _armed = false;
        _attitudeCaptured = false;
        Demand = default;
        _calls = 0;
        ClearDiagnostics();
    }

    /// <summary>配れない歩・層が駆動を持たない歩で、前の歩の診断値（足ごとの力・圧力中心・モーメントの内訳）を残さない。</summary>
    private void ClearDiagnostics()
    {
        DistributedTotal = Vector3.Zero;
        DistributedFootForces = default;
        DistributedCops = default;
        CaptureMoment = Vector3.Zero;
        AttitudeMomentDiag = Vector3.Zero;
        CmpCommandDiag = Vector2.Zero;
    }

    /// <summary>直前の歩で、支えの対が運んだ力の大きさの合計 [N]（診断。関節トルクの出し方では 0）。</summary>
    public float PairCarried { get; private set; }

    /// <summary>直前の歩で配りへ渡した目標（重心まわりの力とモーメント。診断）。</summary>
    public Wrench Demand { get; private set; }

    /// <summary>直前の歩の、捕捉点の帰還が出した床のモーメント（重心まわり。診断）。</summary>
    public Vector3 CaptureMoment { get; private set; }

    /// <summary>直前の歩の、体の向きの PD が出した床のモーメント（重心まわり。診断）。</summary>
    public Vector3 AttitudeMomentDiag { get; private set; }

    /// <summary>直前の歩で、配りが各足に狙った床の力の作用点（圧力中心）の水平の位置（足 0・足 1。荷重が無ければ 0。診断）。</summary>
    public (Vector2 Foot0, Vector2 Foot1) DistributedCops { get; private set; }

    /// <summary>直前の歩で、配りが各足へ出した床の力の合計（足 0・足 1。診断）。</summary>
    public (Vector3 Foot0, Vector3 Foot1) DistributedFootForces { get; private set; }

    /// <summary>直前の歩の、CMP の指令（床の上の水平の位置。診断）。</summary>
    public Vector2 CmpCommandDiag { get; private set; }

    /// <summary>直前の歩で、上限に張り付いた肢の関節の数（診断。支えの対の出し方だけ）。</summary>
    public int SaturatedJoints { get; private set; }

    private StandController? _components;

    /// <summary>部品を積んだ制御（<see cref="LocomotionTuning.Components"/>）を使っているとき、その本体（診断・試験用）。</summary>
    internal StandController? Components => _components;

    public void Run(Fighter f, float dt, in LocomotionGoal goal)
    {
        SilencesLegServos = _tuning.SilenceLegServos;
        var pair = _tuning.Drive == SupportDrive.Pair;
        if (_tuning.Components)
        {
            _components ??= new StandController(_tuning, _weight);
            _components.Run(f, dt, goal);
            Grounded = _components.Grounded;
            DistributedTotal = _components.Achieved;
            CommandedForce = _components.CommandedForce;
            CommandedCmp = _components.CommandedCmp;
            CaptureError = _components.CaptureError;
            YawError = _components.YawError;
            NonFiniteSkips = _components.NonFiniteSkips;
            _armed = _components.Armed;
            _heightRef = _components.HeightReference;
            _captureRef = _components.CaptureReferencePoint;
            FootDistributed[0] = _components.FootForce[0];
            FootDistributed[1] = _components.FootForce[1];
            return;
        }

        EnsurePosture(f);
        if (!_attitudeCaptured)
        {
            _attitudeRef = f.World.GetState(f.Parts.Pelvis).Orientation;
            _attitudeSettled = _attitudeRef;
            _yawSettled = HeadingYaw(_attitudeRef);
            _attitudeCaptured = true;
        }

        PairCarried = 0f;
        SaturatedJoints = 0;
        var state = LocomotionState.Measure(f, BoxingGame.RingSurfaceHeight, LocomotionParameters.Default);
        Grounded = state.GroundedCount;
        var gravity = MathF.Abs(f.World.Gravity.Y);
        // 体の質量は部位が切り落とされると変わる（LocomotionState.Mass はいまの体）。配りの正規化とモーメントの尺度を毎歩合わせる。
        var weight = state.Mass * gravity;
        if (MathF.Abs(weight - _weight) > 1e-3f * _weight)
        {
            _weight = weight;
            _distribution = new WrenchDistribution(weight, _tuning.WrenchEpsilon);
        }

        UpdateGroundCenters(state);
        if (state.GroundedCount < 3)
        {
            // 着いている足が足りない（宙・倒れかけ）: 床の力は配れない。姿勢の PD だけ（内蔵サーボは切ってある）。
            ClearDiagnostics();
            Demand = default;
            if (!pair || _tuning.SilenceLegServos)
            {
                ApplyPosture(f, dt);
            }

            return;
        }

        var armed = ++_calls >= (int)MathF.Round(_tuning.SettleSeconds / dt);
        if (armed && !_armed)
        {
            Arm(f, state);
        }

        var z = state.Com.Y - state.FloorY;
        var captureRef = armed ? ReferenceCapture(goal) : state.ComXZ;
        CaptureError = armed ? state.Capture - captureRef : Vector2.Zero;
        var p = armed && _tuning.CaptureRate > 0f
            ? Dcm.CmpCommand(state.Capture, Vector2.Zero, captureRef, state.Omega, _tuning.CaptureRate)
            : state.ComXZ;
        var horizontal = Dcm.HorizontalForce(state.Mass, state.ComXZ, p, state.Omega);
        var wn = 2f * MathF.PI * _tuning.HeightHz;
        var fz = armed
            ? state.Mass * (gravity + (wn * wn * (_heightRef - z)) - (2f * _tuning.HeightDampingRatio * wn * state.ComVelocity.Y))
            : state.Mass * gravity;
        if (_tuning.HeightForceLimit > 0f)
        {
            fz = MathF.Min(fz, _tuning.HeightForceLimit * state.Mass * gravity);
        }

        var force = new Vector3(horizontal.X, MathF.Max(0f, fz), horizontal.Y);
        // 床の点 p に掛かる力 F の、重心まわりのモーメント。
        var moment = Vector3.Cross(new Vector3(p.X, state.FloorY, p.Y) - state.Com, force);
        CaptureMoment = moment;
        CmpCommandDiag = p;
        AttitudeMomentDiag = Vector3.Zero;
        if (armed && _tuning.TrunkStiffnessRatio != 0f)
        {
            // 骨盤の向き（上向きを鉛直へ）を、重心まわりの床のモーメントへ足す（体全体が床のモーメントで起き上がる向き。符号: 上向きを鉛直へ回すトルク = 上 × 鉛直）。
            // 剛さは倒立振子の倒れる剛さ m g z の何倍か（それより大きければ起き上がる）。減衰は角速度。
            var pelvis = f.World.GetState(f.Parts.Pelvis);
            var up = Vector3.Transform(Vector3.UnitY, pelvis.Orientation);
            var kp = _tuning.TrunkStiffnessRatio * state.Mass * gravity * z;
            var spin = new Vector3(pelvis.AngularVelocity.X, 0f, pelvis.AngularVelocity.Z);
            moment += (kp * Vector3.Cross(up, Vector3.UnitY)) - (kp * _tuning.TrunkDampingTime * spin);
        }

        if (pair)
        {
            AttitudeMomentDiag = AttitudeMoment(f, state, goal);
            moment += AttitudeMomentDiag;
        }
        else if (armed && _tuning.YawHoldHz > 0f)
        {
            // 鉛直まわりの向き（ヨー）を保つ床のモーメント: M_y = −I_c ωn² 誤差 − 2ζ ωn I_c ω_体 のうち、速さの項は重心まわりの全身の角運動量 L_y で取る
            // （骨盤の角速度で取ると 1 歩ごとに符号を返して崩れた: support-pair S1）。I_c = 部位の質量 × 重心からの水平距離² の和（部位自身の慣性は小さいので除く）。
            var inertiaY = 0f;
            foreach (var id in f.AllParts)
            {
                if (f.Owns(id))
                {
                    var r = f.World.GetState(id).Position - state.Com;
                    inertiaY += f.World.GetMass(id) * ((r.X * r.X) + (r.Z * r.Z));
                }
            }

            var yawWn = 2f * MathF.PI * _tuning.YawHoldHz;
            var forward = Vector3.Transform(Vector3.UnitZ, f.World.GetState(f.Parts.Pelvis).Orientation);
            var yaw = MathF.Atan2(forward.X, forward.Z);
            YawError = WrapAngle(yaw - _yawRef);
            moment.Y += -(inertiaY * yawWn * yawWn * YawError) - (2f * _tuning.YawHoldDampingRatio * yawWn * state.AngularMomentum.Y);
        }

        _points.Clear();
        _owners.Clear();
        _pairPoints.Clear();
        Span<bool> footGrounded = stackalloc bool[2];
        for (var i = 0; i < state.Points.Count; i++)
        {
            // 支えの対: 体から外れた足（断たれて床に落ちた足）の点は支えにならない（対の力が掛からず、配った分が消える）。配りから外す。
            if (state.Grounded[i] && (!pair || f.Owns(state.Points[i].Body)))
            {
                footGrounded[state.Points[i].Foot] = true;
                _points.Add(new ContactPoint(state.Points[i].Position, Vector3.UnitY, _tuning.Friction, state.Points[i].Foot));
                _owners.Add(i);
            }
        }

        if (_forces.Length != _points.Count)
        {
            _forces = new Vector3[_points.Count];
        }

        if (pair && _tuning.SoleMargin > 0f)
        {
            ExpandSole(f, state);
        }

        var forces = _forces;
        Array.Clear(forces);
        _limits.Clear();
        if (pair)
        {
            if (_points.Count < 3)
            {
                // 体につながった足の点が足りない（片足が断たれ、残りの足も浮いている）: 配れない。
                ClearDiagnostics();
                Demand = default;
                if (_tuning.SilenceLegServos)
                {
                    ApplyPosture(f, dt);
                }

                return;
            }

            AddLimbLimits(f, gravity, footGrounded);
        }

        Demand = new Wrench(force, moment);
        Span<bool> saturated = stackalloc bool[_limits.Count];
        _distribution.Solve(CollectionsMarshal.AsSpan(_points), state.Com, Demand, CollectionsMarshal.AsSpan(_limits), forces, saturated, []);
        foreach (var hit in saturated)
        {
            SaturatedJoints += hit ? 1 : 0;
        }
        var total = Vector3.Zero;
        foreach (var v in forces)
        {
            total += v;
        }

        DistributedTotal = total;
        CommandedCmp = p;
        CommandedForce = force;
        FootDistributed[0] = FootDistributed[1] = Vector3.Zero;
        FootPointCount[0] = FootPointCount[1] = 0;
        for (var k = 0; k < _owners.Count; k++)
        {
            var foot = state.Points[_owners[k]].Foot;
            FootDistributed[foot] += forces[k];
            FootPointCount[foot]++;
        }

        {
            Span<Vector3> acc = stackalloc Vector3[2];
            Span<Vector3> sum = stackalloc Vector3[2];
            for (var k = 0; k < _owners.Count; k++)
            {
                var foot = state.Points[_owners[k]].Foot;
                sum[foot] += forces[k];
                acc[foot] += new Vector3(_points[k].Position.X * forces[k].Y, _points[k].Position.Z * forces[k].Y, forces[k].Y);
            }

            DistributedFootForces = (sum[0], sum[1]);
            DistributedCops = (acc[0].Z > 1e-3f ? new Vector2(acc[0].X, acc[0].Y) / acc[0].Z : Vector2.Zero, acc[1].Z > 1e-3f ? new Vector2(acc[1].X, acc[1].Y) / acc[1].Z : Vector2.Zero);
        }

        if (pair)
        {
            // 支えの対（docs/plans/SUPPORT_PAIR_PLAN.md §2.1）: 各点の床の力を、骨盤へ同じ作用線で運ぶ（脚の関節は体重を運ばない。形は脚のサーボが保つ）。
            for (var k = 0; k < _owners.Count; k++)
            {
                var sp = state.Points[_owners[k]];
                if (!float.IsFinite(forces[k].X + forces[k].Y + forces[k].Z + sp.Position.X + sp.Position.Y + sp.Position.Z))
                {
                    NonFiniteSkips++;
                    continue;
                }

                f.ApplySupportPair(f.Parts.Pelvis, sp.Body, _pairPoints.Count == _owners.Count ? _pairPoints[k] : sp.Position, forces[k], dt);
                PairCarried += forces[k].Length();
            }

            if (_tuning.LegSelfWeight > 0f)
            {
                CarryLegWeight(f, gravity, dt);
            }

            if (_tuning.SilenceLegServos)
            {
                // 脚の内蔵サーボを切ったときは、層の姿勢の PD が脚の形を保つ（体重は運ばない）。
                ApplyPosture(f, dt);
            }
            else
            {
                // 内蔵サーボは足首の内返し・外返しを保たない: 足が縁で転がると圧力中心を足の外へ動かせず、重心が流れる（S2 の測り）。足を平らに保つ PD だけを足す（体の中の力）。
                ApplyPairFootFlat(f, dt);
            }

            return;
        }

        // 各点の力を、点の剛体ごとに集める（ワールドの点と力）。
        var byBody = _byBody;
        foreach (var pooled in byBody.Values)
        {
            pooled.Clear();
        }

        for (var k = 0; k < _owners.Count; k++)
        {
            var sp = state.Points[_owners[k]];
            if (!byBody.TryGetValue(sp.Body, out var list))
            {
                list = [];
                byBody[sp.Body] = list;
            }

            list.Add((sp.Position, forces[k]));
        }

        var down = new Vector3(0f, -gravity, 0f);
        for (var foot = 0; foot < 2; foot++)
        {
            var c = f.GetLegChain(foot);
            // 関節 = (親, 子, 中心, 子から先の剛体)。子から先の剛体の重さと、その剛体に付いた床の点の力を受け止めるトルク（静力学、§3.8）。
            (int Parent, int Child, Vector3 Center, int[] Subtree)[] joints =
            [
                (c.Pelvis, c.Thigh, c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]),
                (c.Thigh, c.Shin, c.Knee, [c.Shin, c.Heel, c.Toe]),
                (c.Shin, c.Heel, c.Ankle, [c.Heel, c.Toe]),
                (c.Heel, c.Toe, c.Ball, [c.Toe]),
            ];
            foreach (var (parent, child, center, subtree) in joints)
            {
                var sum = Vector3.Zero;
                foreach (var body in subtree)
                {
                    var s = f.World.GetState(body);
                    sum += Vector3.Cross(s.Position - center, down * f.World.GetMass(body));
                    if (byBody.TryGetValue(body, out var pointList))
                    {
                        foreach (var (point, fp) in pointList)
                        {
                            sum += Vector3.Cross(point - center, fp);
                        }
                    }
                }

                Apply(f, parent, child, -sum, dt);
            }
        }

        ApplyPosture(f, dt);
    }

    /// <summary>
    /// 仮想の足裏（<see cref="LocomotionTuning.SoleMargin"/>）: 足ごとに、着いている足裏の点を足の向き（かかとの向きのヨー）の前後・左右へ、足の点の中心から外へマージンだけずらす
    /// （中心線の上の点（|ずれ| &lt; 5 mm）はその軸へはずらさない）。配りの作用点と、対を足へ掛ける点は同じ（広げた点）。高さは測った点のまま。
    /// </summary>
    private void ExpandSole(Fighter f, LocomotionState state)
    {
        Span<Vector2> center = stackalloc Vector2[2];
        Span<int> count = stackalloc int[2];
        // 足の中心は、足の全ての足裏の点（浮いている点も）の平均: 足が縁で転がって外縁の点だけが接地しても、中心が縁へ寄らない（広げる向きが飛ばない）。
        for (var i = 0; i < state.Points.Count; i++)
        {
            var sp = state.Points[i];
            center[sp.Foot] += new Vector2(sp.Position.X, sp.Position.Z);
            count[sp.Foot]++;
        }

        for (var k = 0; k < _owners.Count; k++)
        {
            var sp = state.Points[_owners[k]];
            var c = center[sp.Foot] / Math.Max(1, count[sp.Foot]);
            var chain = f.GetLegChain(sp.Foot);
            var heel = f.World.GetState(chain.Heel).Orientation;
            // 足の前（ローカル +Z）の水平な向き。かかとの向きのヨー。
            var forward = Vector3.Transform(Vector3.UnitZ, heel);
            var yaw = MathF.Atan2(forward.X, forward.Z);
            var shifted = ExpandedPoint(new Vector2(sp.Position.X, sp.Position.Z), c, yaw, _tuning.SoleMargin);
            var moved = new Vector3(shifted.X, sp.Position.Y, shifted.Y);
            _pairPoints.Add(moved);
            _points[k] = _points[k] with { Position = moved };
        }
    }

    /// <summary>仮想の足裏の広げ量が 0 から margin へ立ち上がる、中心からの距離 [m]（足裏の隅は中心から 3〜10 cm なので、隅はちょうど margin）。</summary>
    internal const float SoleRamp = 0.01f;

    /// <summary>
    /// 仮想の足裏の 1 点: 足の中心 <paramref name="center"/>（水平）から見て、足の向き（<paramref name="yaw"/>、前 = (sin, cos)）の前後・左右のそれぞれで中心から離れている点を、
    /// その軸の外向きへずらす。ずらす量は margin × clamp(中心からの距離 / <see cref="SoleRamp"/>, −1, 1): 中心から <see cref="SoleRamp"/> 以上離れた点はちょうど margin、
    /// 中心線の近くの点は連続に小さくなる（足裏の点が足の隅にあれば隅は margin。場合分けの閾値ではなく、中心線の近くで向きが飛ばないための傾き）。向きに依らない（足を回せば広げた点も同じだけ回る）。
    /// </summary>
    internal static Vector2 ExpandedPoint(Vector2 point, Vector2 center, float yaw, float margin)
    {
        var (sin, cos) = MathF.SinCos(yaw);
        var d = point - center;
        // 足のローカル（x = 横、z = 前）の座標。
        var local = new Vector2((d.X * cos) - (d.Y * sin), (d.X * sin) + (d.Y * cos));
        var push = new Vector2(Math.Clamp(local.X / SoleRamp, -1f, 1f), Math.Clamp(local.Y / SoleRamp, -1f, 1f)) * margin;
        return point + new Vector2((push.X * cos) + (push.Y * sin), (-push.X * sin) + (push.Y * cos));
    }

    /// <summary>
    /// 体の向きの PD（docs/plans/SUPPORT_PAIR_PLAN.md §2.3）: 骨盤の向きを基準（層を始めたとき・落ち着いたときの向き）へ戻す、重心まわりのモーメント。
    /// M = I_c · ωn² e − 2ζωn L。I_c は部位を点の質量とみた重心まわりの慣性（I_c·e = Σ m (|r|² e − r (r·e))。部位自身の慣性は入れない近似）、L は重心まわりの全身の角運動量。
    /// 減衰を骨盤の角速度で取ると、全身の慣性のモーメントが軽い骨盤へ入って 1 歩ごとに符号が返った（S1 の最初の測り: 骨盤 ±15 rad/s）。全身の角運動量で取る。
    /// 配りで、足裏の範囲・摩擦（ヨー）・肢の強さの中に切られる。
    /// </summary>
    private Vector3 AttitudeMoment(Fighter f, LocomotionState state, in LocomotionGoal goal)
    {
        var pelvis = f.World.GetState(f.Parts.Pelvis);
        if (goal.Yaw is { } yaw && float.IsFinite(yaw))
        {
            // 向きの目標: 落ち着いたときの向き（傾きを含む）を、ワールドの鉛直軸まわりに、目標のヨーとの差だけ回した向きが基準（最短の回り）。
            var delta = MathF.IEEERemainder(yaw - _yawSettled, 2f * MathF.PI);
            _attitudeRef = Quaternion.Concatenate(_attitudeSettled, Quaternion.CreateFromAxisAngle(Vector3.UnitY, delta));
        }
        else
        {
            _attitudeRef = _attitudeSettled;
        }

        var error = RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(pelvis.Orientation), _attitudeRef));
        var wn = 2f * MathF.PI * _tuning.AttitudeHz;
        var alpha = wn * wn * error;
        var moment = -2f * _tuning.AttitudeDampingRatio * wn * state.AngularMomentum;
        var parts = f.AllParts;
        for (var i = 0; i < parts.Count; i++)
        {
            var id = parts[i];
            if (!f.Owns(id))
            {
                continue;
            }

            var r = f.World.GetState(id).Position - state.Com;
            moment += f.World.GetMass(id) * ((r.LengthSquared() * alpha) - (r * Vector3.Dot(r, alpha)));
        }

        return moment;
    }

    /// <summary>
    /// 肢の強さ（docs/plans/SUPPORT_PAIR_PLAN.md §2.2）: 脚ごとに、自力の脚ならその床の力に要る関節トルクが上限を超えない、という行。その脚の足裏の点だけに掛かる（<see cref="JointLimit.Group"/>）。
    /// 股は 3 軸（玉継手）、膝は腿の横軸、足首は脛の横軸（底屈・背屈）とかかとの前後軸（内返し・外返し）。つま先の蝶番は入れない（かかとの点の力は通らないので、群では分けられない。S2）。
    /// </summary>
    private void AddLimbLimits(Fighter f, float gravity, ReadOnlySpan<bool> grounded)
    {
        var down = new Vector3(0f, -gravity, 0f);
        for (var foot = 0; foot < 2; foot++)
        {
            if (!grounded[foot])
            {
                continue; // 浮いた脚の行は床の力の係数がすべて 0（自分の重さの Bias だけ）で、張り付きの数を狂わせる
            }

            var c = f.GetLegChain(foot);
            var tau = f.GetLegTorqueLimits(foot);
            var thigh = f.World.GetState(c.Thigh).Orientation;
            var shin = f.World.GetState(c.Shin).Orientation;
            var heel = f.World.GetState(c.Heel).Orientation;
            Vector3 Weight(Vector3 center, ReadOnlySpan<int> subtree)
            {
                var sum = Vector3.Zero;
                foreach (var body in subtree)
                {
                    sum += Vector3.Cross(f.World.GetState(body).Position - center, down * f.World.GetMass(body));
                }

                return sum;
            }

            var hipLoad = Weight(c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]);
            var kneeLoad = Weight(c.Knee, [c.Shin, c.Heel, c.Toe]);
            var ankleLoad = Weight(c.Ankle, [c.Heel, c.Toe]);
            void Row(Vector3 at, Vector3 axis, float max, Vector3 load) => _limits.Add(new JointLimit(at, axis, max, Vector3.Dot(Vector3.Normalize(axis), load), foot));
            Row(c.Hip, Vector3.UnitX, tau.Hip, hipLoad);
            Row(c.Hip, Vector3.UnitY, tau.Hip, hipLoad);
            Row(c.Hip, Vector3.UnitZ, tau.Hip, hipLoad);
            Row(c.Knee, Vector3.Transform(Vector3.UnitX, thigh), tau.Knee, kneeLoad);
            Row(c.Ankle, Vector3.Transform(Vector3.UnitX, shin), tau.Ankle, ankleLoad);
            Row(c.Ankle, Vector3.Transform(Vector3.UnitZ, heel), tau.AnkleRoll, ankleLoad);
        }
    }

    /// <summary>足ごとの、着いた足裏の点の重心と数（姿勢のトルクから足先の力の成分を除くのに使う）。</summary>
    private void UpdateGroundCenters(LocomotionState state)
    {
        _groundCenter[0] = _groundCenter[1] = Vector3.Zero;
        _groundCount[0] = _groundCount[1] = 0;
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Grounded[i])
            {
                var foot = state.Points[i].Foot;
                _groundCenter[foot] += state.Points[i].Position;
                _groundCount[foot]++;
            }
        }

        for (var foot = 0; foot < 2; foot++)
        {
            if (_groundCount[foot] > 0)
            {
                _groundCenter[foot] /= _groundCount[foot];
            }
        }
    }

    /// <summary>関節トルクを掛ける。非有限なら捨てて数える（試合を落とさない: 入口 <see cref="Fighter.ApplyJointTorque"/> は非有限を例外にする）。</summary>
    private void Apply(Fighter f, int parent, int child, Vector3 torque, float dt)
    {
        if (!float.IsFinite(torque.X + torque.Y + torque.Z))
        {
            NonFiniteSkips++;
            return;
        }

        f.ApplyJointTorque(parent, child, torque, dt);
    }

    /// <summary>落ち着いたときの高さ・捕捉点・足ごとの足裏の中心を参照として取る。</summary>
    private void Arm(Fighter f, LocomotionState state)
    {
        _armed = true;
        _attitudeRef = f.World.GetState(f.Parts.Pelvis).Orientation;
        _attitudeSettled = _attitudeRef;
        _yawSettled = HeadingYaw(_attitudeRef);
        // 姿勢の基準も落ち着いたときの姿勢で取り直す（立ち直した最初の歩は膝が曲がった途中の姿勢のことがある）。
        _posture.Clear();
        EnsurePosture(f);
        _footRef.Clear();
        foreach (var j in _posture)
        {
            if (j.IsFoot)
            {
                _footRef[j.Child] = f.World.GetState(j.Child).Orientation;
            }
        }

        var pelvisForward = Vector3.Transform(Vector3.UnitZ, f.World.GetState(f.Parts.Pelvis).Orientation);
        _yawRef = MathF.Atan2(pelvisForward.X, pelvisForward.Z);
        _heightRef = state.Com.Y - state.FloorY;
        _captureRef = state.Capture;
        _center0 = FootCenter(state, 0);
        _center1 = FootCenter(state, 1);
        var axis = _center1 - _center0;
        var length2 = axis.LengthSquared();
        _defaultShift = length2 > Epsilon ? Vector2.Dot(_captureRef - _center0, axis) / length2 : 0f;
        _perpendicular = _captureRef - Vector2.Lerp(_center0, _center1, _defaultShift);
        if (_tuning.Drive == SupportDrive.Pair && _tuning.SettledOffsetShare != 1f && FootHasPoints(state, 0) && FootHasPoints(state, 1))
        {
            // 重心の置き場の、足裏の中心を結ぶ線に垂直な向き（足を左右に開いた立ちでは前後）は、落ち着いたときの位置（脚のサーボのたわみで決まる偶然）でなく、その線へ寄せる
            // （足裏の余裕を両側に取る）。足裏の点が無い足があると中心が原点になるので、そのときは寄せない。
            _perpendicular *= _tuning.SettledOffsetShare;
            _captureRef = Vector2.Lerp(_center0, _center1, _defaultShift) + _perpendicular;
        }
    }

    private static bool FootHasPoints(LocomotionState state, int foot)
    {
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Points[i].Foot == foot)
            {
                return true;
            }
        }

        return false;
    }

    private static Vector2 FootCenter(LocomotionState state, int foot)
    {
        var sum = Vector2.Zero;
        var n = 0;
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Points[i].Foot == foot)
            {
                sum += new Vector2(state.Points[i].Position.X, state.Points[i].Position.Z);
                n++;
            }
        }

        return n == 0 ? Vector2.Zero : sum / n;
    }

    private Vector2 ReferenceCapture(in LocomotionGoal goal)
    {
        if (goal.WeightShift is not { } w)
        {
            return _captureRef;
        }

        return Vector2.Lerp(_center0, _center1, Math.Clamp(w, 0f, 1f)) + _perpendicular;
    }

    /// <summary>姿勢の基準（股・膝・足首・つま先の、親から見た子の向き）を、いまの姿勢で取る（層を始めた歩と、落ち着いたとき: <see cref="Arm"/>）。</summary>
    private void EnsurePosture(Fighter f)
    {
        if (_posture.Count != 0)
        {
            return;
        }

        for (var foot = 0; foot < 2; foot++)
        {
            var c = f.GetLegChain(foot);
            Add(f, c.Pelvis, c.Thigh, foot, 0);
            Add(f, c.Thigh, c.Shin, foot, 1);
            Add(f, c.Shin, c.Heel, foot, 2, true);
            Add(f, c.Heel, c.Toe, foot, 3);
        }
    }

    private void Add(Fighter f, int parent, int child, int foot, int joint, bool isFoot = false)
    {
        var a = f.World.GetState(parent).Orientation;
        var b = f.World.GetState(child).Orientation;
        _posture.Add(new PostureJoint(parent, child, Quaternion.Concatenate(b, Quaternion.Conjugate(a)), isFoot, foot, joint));
    }

    /// <summary>
    /// 姿勢の PD: 子の向きを、親の向き × 基準の相対の向きへ。トルク = 慣性 × (ωn² 誤差 − 2ζωn 相対の角速度)。
    /// 慣性は、2 つの部位の一番小さい主慣性の調和平均（軽い軸で明示積分が発散しない）。親へは反対向き（<see cref="Fighter.ApplyJointTorque"/>）。
    /// </summary>
    private void ApplyPosture(Fighter f, float dt)
    {
        var wn = 2f * MathF.PI * _tuning.PostureHz;
        var damping = 2f * _tuning.PostureDampingRatio * wn;
        foreach (var j in _posture)
        {
            var a = f.World.GetState(j.Parent);
            var b = f.World.GetState(j.Child);
            var target = Quaternion.Concatenate(j.Reference, a.Orientation);
            // System.Numerics の Concatenate(q1, q2) は「q1 のあとに q2」= 数学では q2·q1。ワールドの誤差 target·b⁻¹ は Concatenate(b⁻¹, target)。
            var error = RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(b.Orientation), target));
            var inertia = Harmonic(MinInertia(f, j.Parent), MinInertia(f, j.Child));
            _postureTorque[(j.Foot * JointsPerLeg) + j.Joint] = inertia * ((wn * wn * error) - (damping * (b.AngularVelocity - a.AngularVelocity)));
        }

        if (_tuning.PostureNullSpace)
        {
            for (var foot = 0; foot < 2; foot++)
            {
                RemoveFootForceComponent(f, foot);
            }
        }

        foreach (var j in _posture)
        {
            Apply(f, j.Parent, j.Child, _postureTorque[(j.Foot * JointsPerLeg) + j.Joint], dt);
        }

        ApplyFootFlat(f, dt);
    }

    /// <summary>
    /// 脚の姿勢のトルク（股・膝・足首）から、足裏の着いた点の重心に掛かる力 f とモーメント m が作るトルクの範囲を取り除く。
    /// 力 f・モーメント m が関節 j（中心 c_j）の子へ作るトルクは (p − c_j) × f + m。姿勢のトルク T_j との差の二乗和が最小になる (f, m) を 6 元の連立（正規方程式）で解き、T_j −= ((p − c_j) × f + m)。
    /// 残りは足先の力に影響しない成分（床の力を変えない）だけ。着いた点がない脚は何もしない（浮いた脚の姿勢はそのまま保つ）。
    /// </summary>
    private void RemoveFootForceComponent(Fighter f, int foot)
    {
        if (_groundCount[foot] == 0)
        {
            return;
        }

        var c = f.GetLegChain(foot);
        _arm[0] = _groundCenter[foot] - c.Hip;
        _arm[1] = _groundCenter[foot] - c.Knee;
        _arm[2] = _groundCenter[foot] - c.Ankle;
        _projector.Project(_postureTorque.AsSpan(foot * JointsPerLeg, 3), _arm);
    }

    /// <summary>
    /// 足（かかとの箱だけ。つま先は床に押さえられて向きが合わず、効かせると悪化した）の向きを、落ち着いたときの向きに保つ。世界の向きの誤差を、足の前向きの軸（内返し・外返し）と
    /// 足の横向きの軸（底屈・背屈）へ分けて、軸ごとの剛さで戻す（<see cref="LocomotionTuning.AnkleRollStiffness"/>・<see cref="LocomotionTuning.AnklePitchStiffness"/>）。
    /// 足裏の点へ配った床の力は、圧力中心が足の縁へ寄る（片足へ体重を乗せ切る）と、足が少し転がっただけで接地の点が縁だけになり、モーメントの前提（足裏が床に平ら）が崩れて転がりが増える。
    /// </summary>
    private void ApplyFootFlat(Fighter f, float dt)
    {
        if (_tuning.AnkleRollStiffness <= 0f && _tuning.AnklePitchStiffness <= 0f)
        {
            return;
        }

        foreach (var j in _posture)
        {
            // 足首（親 = すね、子 = かかと）だけ。
            if (!j.IsFoot || !_footRef.TryGetValue(j.Child, out var reference))
            {
                continue;
            }

            var forward = Vector3.Transform(Vector3.UnitZ, reference);
            forward = new Vector3(forward.X, 0f, forward.Z);
            if (forward.LengthSquared() < Epsilon)
            {
                continue;
            }

            forward = Vector3.Normalize(forward);
            var right = Vector3.Cross(Vector3.UnitY, forward);
            var body = f.World.GetState(j.Child);
            var error = RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(body.Orientation), reference));
            var inertia = MinInertia(f, j.Child);
            var torque = Vector3.Zero;
            if (_tuning.AnkleRollStiffness > 0f)
            {
                torque += forward * ImplicitTorque(Vector3.Dot(error, forward), Vector3.Dot(body.AngularVelocity, forward), inertia, _tuning.AnkleRollStiffness * _weight, dt);
            }

            if (_tuning.AnklePitchStiffness > 0f)
            {
                torque += right * ImplicitTorque(Vector3.Dot(error, right), Vector3.Dot(body.AngularVelocity, right), inertia, _tuning.AnklePitchStiffness * _weight, dt);
            }

            Apply(f, j.Parent, j.Child, torque, dt);
        }
    }

    /// <summary>
    /// 暗黙の PD（ソルバーの柔らかい拘束と同じ式: 高い剛さでも発散しない）: 次の歩の角速度 ω' = (ω + dt K e / I) / (1 + dt D / I + dt² K / I)（e' = e − dt ω'、D = 2ζ√(K I)）。
    /// トルク = I (ω' − ω) / dt。
    /// </summary>
    private float ImplicitTorque(float error, float spin, float inertia, float stiffness, float dt)
    {
        var damping = 2f * _tuning.AnkleRollDampingRatio * MathF.Sqrt(stiffness * inertia);
        var denominator = 1f + (dt * damping / inertia) + (dt * dt * stiffness / inertia);
        var next = (spin + (dt * stiffness / inertia * error)) / denominator;
        return inertia * (next - spin) / dt;
    }

    /// <summary>
    /// 脚の部位（腿・すね・かかと・つま先）の重さを骨盤が持つ（<see cref="LocomotionTuning.LegSelfWeight"/>）: 各部位の重心へ上向きの m g × 割合、同じ作用線で骨盤へ反作用（体の中の力）。
    /// 支えの対は全身の重さを骨盤へ運ぶので、脚の部位の重さは骨盤が持つのが釣り合いに合う（足から床へ直に落とすと、差を脚の関節が受け止めて、サーボと対が喧嘩する）。
    /// </summary>
    private void CarryLegWeight(Fighter f, float gravity, float dt)
    {
        for (var foot = 0; foot < 2; foot++)
        {
            var chain = f.GetLegChain(foot);
            foreach (var body in (ReadOnlySpan<int>)[chain.Thigh, chain.Shin, chain.Heel, chain.Toe])
            {
                if (!f.Owns(body))
                {
                    continue;
                }

                var share = Math.Clamp(_tuning.LegSelfWeight, 0f, 1f) * f.World.GetMass(body) * gravity;
                // ApplySupportPair(root, contact, point, force): root へ +force、contact へ −force。部位へ上向き（+m g）なので force は下向き。
                f.ApplySupportPair(f.Parts.Pelvis, body, f.World.GetState(body).Position, new Vector3(0f, -share, 0f), dt);
            }
        }
    }

    /// <summary>
    /// 足の向きを、落ち着いたときの向き（床に平らに立った足）に保つ（かかとの箱だけ。つま先は床に押さえられて向きが合わず、効かせると悪化した。世界の向きで）。足裏の点へ配った床の力は、圧力中心が足の縁へ寄る（片足へ体重を乗せ切る）と、
    /// 足が少し転がっただけで接地の点が縁だけになり、配った力のモーメントの前提（足裏が床に平ら）が崩れて転がりが増える。この PD は、その転がりへ戻す剛さ。
    /// </summary>
    private void ApplyPairFootFlat(Fighter f, float dt)
    {
        if (_tuning.FootFlatStiffness <= 0f)
        {
            return;
        }

        var stiffness = _tuning.FootFlatStiffness * _weight;
        foreach (var j in _posture)
        {
            // 足首（親 = すね、子 = かかと）だけ。
            if (!j.IsFoot)
            {
                continue;
            }

            if (!_footRef.TryGetValue(j.Child, out var reference))
            {
                continue;
            }

            var b = f.World.GetState(j.Child);
            // 世界の向きの誤差（落ち着いたときの足の向きへ。足は立ち姿の中で少し傾いているので、鉛直ではなくその向きを保つ）。鉛直軸まわり（ヨー）の成分は除く: 足を平らに保つのは傾き
            // （内返し・外返し・前後の傾き）で、体を回す向きの目標（LocomotionGoal.Yaw）に足のヨーが逆らわない。
            var error = RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(b.Orientation), reference));
            error.Y = 0f;
            var inertia = MinInertia(f, j.Child);
            var damping = 2f * _tuning.AnkleRollDampingRatio * MathF.Sqrt(stiffness * inertia);
            // 暗黙の PD: 次の歩の角速度 ω' = (ω + dt K e / I) / (1 + dt D / I + dt² K / I)（e' = e − dt ω'）。トルク = I (ω' − ω) / dt。
            var denominator = 1f + (dt * damping / inertia) + (dt * dt * stiffness / inertia);
            var next = (b.AngularVelocity + (dt * stiffness / inertia * error)) / denominator;
            Apply(f, j.Parent, j.Child, inertia * (next - b.AngularVelocity) / dt, dt);
        }
    }

    /// <summary>骨盤の前（ローカル +Z）の向きのワールドのヨー [rad]（<c>atan2(前.X, 前.Z)</c>）。</summary>
    private static float HeadingYaw(Quaternion orientation)
    {
        var forward = Vector3.Transform(Vector3.UnitZ, orientation);
        return MathF.Atan2(forward.X, forward.Z);
    }

    private static float MinInertia(Fighter f, int body)
    {
        var d = f.World.GetLocalInertiaDiagonal(body);
        return MathF.Min(d.X, MathF.Min(d.Y, d.Z));
    }

    private static float Harmonic(float a, float b) => (a * b) / MathF.Max(Epsilon, a + b);

    /// <summary>回転を軸 × 角度（最短）で。</summary>
    private static Vector3 RotationVector(Quaternion q)
    {
        if (q.W < 0f)
        {
            q = new Quaternion(-q.X, -q.Y, -q.Z, -q.W);
        }

        var v = new Vector3(q.X, q.Y, q.Z);
        var s = v.Length();
        return s < 1e-6f ? 2f * v : v * (2f * MathF.Atan2(s, q.W) / s);
    }

    private readonly record struct PostureJoint(int Parent, int Child, Quaternion Reference, bool IsFoot, int Foot, int Joint);
}
