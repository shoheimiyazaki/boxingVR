using System.Numerics;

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
    private readonly double[,] _normal = new double[6, 7];
    private readonly double[] _solution = new double[6];
    private readonly double[] _rows = new double[18];
    private readonly double[] _absorbed = new double[3];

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
        _posture.Clear();
        _footRef.Clear();
        _armed = false;
        _calls = 0;
    }

    public void Run(Fighter f, float dt, in LocomotionGoal goal)
    {
        SilencesLegServos = _tuning.SilenceLegServos;
        EnsurePosture(f);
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
            DistributedTotal = Vector3.Zero;
            ApplyPosture(f, dt);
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

        if (armed && _tuning.YawHoldHz > 0f)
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
        for (var i = 0; i < state.Points.Count; i++)
        {
            if (state.Grounded[i])
            {
                _points.Add(new ContactPoint(state.Points[i].Position, Vector3.UnitY, _tuning.Friction));
                _owners.Add(i);
            }
        }

        if (_forces.Length != _points.Count)
        {
            _forces = new Vector3[_points.Count];
        }

        var forces = _forces;
        Array.Clear(forces);
        _distribution.Solve([.. _points], state.Com, new Wrench(force, moment), [], forces, [], []);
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
        var system = _normal;
        Array.Clear(system);
        var rows = _rows;
        for (var k = 0; k < 3; k++)
        {
            var torque = _postureTorque[(foot * JointsPerLeg) + k];
            FillRows(_arm[k], rows);
            for (var r = 0; r < 3; r++)
            {
                var target = r == 0 ? torque.X : r == 1 ? torque.Y : torque.Z;
                for (var i = 0; i < 6; i++)
                {
                    var mi = rows[(r * 6) + i];
                    if (mi == 0d)
                    {
                        continue;
                    }

                    for (var j = 0; j < 6; j++)
                    {
                        system[i, j] += mi * rows[(r * 6) + j];
                    }

                    system[i, 6] += mi * target;
                }
            }
        }

        var maxDiagonal = 0d;
        for (var i = 0; i < 6; i++)
        {
            maxDiagonal = Math.Max(maxDiagonal, system[i, i]);
        }

        for (var i = 0; i < 6; i++)
        {
            system[i, i] += 1e-8d * maxDiagonal;
        }

        if (!SolveLinear(system, _solution))
        {
            return;
        }

        for (var k = 0; k < 3; k++)
        {
            FillRows(_arm[k], rows);
            var absorbed = _absorbed;
            Array.Clear(absorbed);
            for (var r = 0; r < 3; r++)
            {
                for (var i = 0; i < 6; i++)
                {
                    absorbed[r] += rows[(r * 6) + i] * _solution[i];
                }
            }

            _postureTorque[(foot * JointsPerLeg) + k] -= new Vector3((float)absorbed[0], (float)absorbed[1], (float)absorbed[2]);
        }
    }

    /// <summary>関節から着いた点の重心への腕 r の、(f, m) → r × f + m の 3 × 6 の行列（行優先）。</summary>
    private static void FillRows(Vector3 r, Span<double> rows)
    {
        // r × f = [ 0 −rz ry ; rz 0 −rx ; −ry rx 0 ] f
        rows.Clear();
        rows[1] = -r.Z;
        rows[2] = r.Y;
        rows[6] = r.Z;
        rows[8] = -r.X;
        rows[12] = -r.Y;
        rows[13] = r.X;
        rows[3] = 1d;
        rows[10] = 1d;
        rows[17] = 1d;
    }

    /// <summary>6 元の連立（拡大行列 6 × 7）を部分ピボットのガウス消去で解く。特異なら偽。</summary>
    private static bool SolveLinear(double[,] a, double[] x)
    {
        for (var col = 0; col < 6; col++)
        {
            var pivot = col;
            for (var r = col + 1; r < 6; r++)
            {
                if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col]))
                {
                    pivot = r;
                }
            }

            if (Math.Abs(a[pivot, col]) < 1e-12d)
            {
                return false;
            }

            if (pivot != col)
            {
                for (var j = col; j < 7; j++)
                {
                    (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
                }
            }

            for (var r = col + 1; r < 6; r++)
            {
                var factor = a[r, col] / a[col, col];
                for (var j = col; j < 7; j++)
                {
                    a[r, j] -= factor * a[col, j];
                }
            }
        }

        for (var i = 5; i >= 0; i--)
        {
            var sum = a[i, 6];
            for (var j = i + 1; j < 6; j++)
            {
                sum -= a[i, j] * x[j];
            }

            x[i] = sum / a[i, i];
        }

        return true;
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
