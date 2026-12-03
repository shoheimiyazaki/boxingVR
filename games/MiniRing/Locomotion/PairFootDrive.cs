using System.Numerics;
using System.Runtime.InteropServices;
using Aigis.Physics;

namespace MiniRing.Locomotion;

/// <summary>
/// 対の道の足の駆動（<see cref="FootDriveKind.Pair"/>、docs/plans/SUPPORT_PAIR_PLAN.md §2）: F5 が決めた足ごとの指令（床が足へかける力・圧力中心）を、
/// 足裏の着いた点へ配り（<see cref="FootActuator"/> と同じ配りと圧力中心の範囲）、点ごとの力を「支えの対」（<see cref="Fighter.ApplySupportPair"/>:
/// 骨盤へ +力、足の部位へ −力、同じ作用線の上の体の中の力）で出す。脚の関節は体重を運ばず、形は脚の内蔵サーボが保つ（<see cref="LocomotionTuning.SilenceLegServos"/> = 偽が前提）。
/// 出せる範囲は、その脚の関節トルクの上限（<see cref="Fighter.GetLegTorqueLimits"/>、股 3 軸・膝・足首 2 軸の行）と接触の物理（摩擦・足裏の範囲）で縛る。
/// この実装が持つもの: 足を平らに保つ PD（<see cref="LocomotionTuning.FootFlatStiffness"/>。足首の内返し・外返しは内蔵サーボが保たない）と、
/// 脚の部位の重さを骨盤が持つ形（<see cref="LocomotionTuning.LegSelfWeight"/>。0 では脚の重さを内蔵サーボが関節で受け止め、傾いた脚が荷重の抜けた足を横へ押して滑る）。
/// 遊脚（振り出す足）は関節の道（<see cref="JointFootDrive"/>）の遊脚をそのまま使う（内蔵サーボと取り合う: 対の道の踏み出しは未検証）。決定的。
/// </summary>
internal sealed class PairFootDrive : IFootDrive
{
    /// <summary>着いている足裏の点と数える床からの高さ [m]（<see cref="FootActuator"/> と同じ）。</summary>
    private const float GroundTolerance = 0.008f;

    private readonly LocomotionTuning _tuning;
    private readonly JointFootDrive _swing;
    private readonly List<ContactPoint> _points = new(8);
    private readonly List<SolePoint> _owners = new(8);
    private readonly List<JointLimit> _limits = new(8);
    private WrenchDistribution[] _distributions = [];
    private float _weight;

    /// <summary>足ごとの直近の配りの診断（調べ・試験用。体には効かない）。</summary>
    internal PairDiagnostics[] Last { get; } = new PairDiagnostics[2];

    internal PairFootDrive(LocomotionTuning tuning, float weight)
    {
        _tuning = tuning;
        _weight = weight;
        _swing = new JointFootDrive(tuning, weight);
    }

    /// <summary>足ごとの配りの解き手（足ごとに別のインスタンス: 前の歩の答えから始める推定が足ごとに当たる。<see cref="LocomotionTuning.WarmStartDistribution"/>）。</summary>
    private WrenchDistribution DistributionOf(int foot)
    {
        if (foot >= _distributions.Length)
        {
            Array.Resize(ref _distributions, foot + 1);
        }

        return _distributions[foot] ??= new WrenchDistribution(_weight, _tuning.WrenchEpsilon) { WarmStart = _tuning.WarmStartDistribution };
    }

    public void CapturePosture(Fighter fighter) => _swing.CapturePosture(fighter);

    public void SetWeight(float weight)
    {
        _weight = weight;
        _swing.SetWeight(weight);
        _distributions = [];
    }

    public FootDriveResult Drive(Fighter fighter, int foot, in FootCommand command, SwingTarget? swing, float floorY, float dt)
    {
        if (swing is not null)
        {
            // 遊脚も脚の部位の重さは骨盤が持つ（立脚との切り替えで持ち方がステップしない）。振り出しの股・膝・足首は関節の道の遊脚。
            var result = _swing.Drive(fighter, foot, command, swing, floorY, dt);
            if (_tuning.LegSelfWeight > 0f)
            {
                CarryLegWeight(fighter, foot, fighter.GetLegChain(foot), MathF.Abs(fighter.World.Gravity.Y), dt);
            }

            return result;
        }

        var world = fighter.World;
        var gravity = MathF.Abs(world.Gravity.Y);
        var chain = fighter.GetLegChain(foot);
        var heel = fighter.HeelId(foot);
        var toe = fighter.ToeId(foot);
        var heelState = world.GetState(heel);
        var toeState = world.GetState(toe);
        var skips = 0;
        var saturated = false;

        _points.Clear();
        _owners.Clear();
        foreach (var p in SoleGeometry.FootPoints(foot, heel, heelState.Position, heelState.Orientation, fighter.HalfExtents.Foot, toe, toeState.Position, toeState.Orientation, fighter.Build.FourLegged))
        {
            // 体から外れた足（断たれて床に落ちた足）の点は支えにならない。
            if (p.Position.Y - floorY <= GroundTolerance && fighter.Owns(p.Body))
            {
                _points.Add(new ContactPoint(p.Position, Vector3.UnitY, _tuning.Friction, 0));
                _owners.Add(p);
            }
        }

        var force = new Vector3(command.Force.X, MathF.Max(0f, command.Force.Y), command.Force.Z);
        // 非有限の指令（力や圧力中心が NaN）は力を掛けず数える（NearestInside は NaN で足の角を返す）。力 0 の足の圧力中心は使わないので問わない。
        var finite = float.IsFinite(force.X + force.Y + force.Z) && (force.Y <= 0f || float.IsFinite(command.CopTarget.X + command.CopTarget.Y));
        if (!finite)
        {
            skips++;
        }

        if (finite && _points.Count > 0 && force.Y > 0f)
        {
            var xz = new Vector2[_points.Count];
            for (var i = 0; i < xz.Length; i++)
            {
                xz[i] = new Vector2(_owners[i].Position.X, _owners[i].Position.Z);
            }

            var half = fighter.HalfExtents.Foot;
            var hull = SoleGeometry.ConvexHull(xz);
            var inside = SoleGeometry.NearestInside(command.CopTarget, SoleGeometry.Inset(hull, _tuning.FootCopMarginRatio * MathF.Min(half.X, half.Z)));
            saturated = Vector2.DistanceSquared(inside, command.CopTarget) > 1e-8f;
            var rowsStart = Aigis.Foundation.Voxels.StepProfile.Begin();
            AddLimbLimits(fighter, foot, gravity);
            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.PairLimbRows, rowsStart);
            var forces = new Vector3[_points.Count];
            var hit = new bool[_limits.Count];
            var taus = new float[_limits.Count];
            var solveStart = Aigis.Foundation.Voxels.StepProfile.Begin();
            DistributionOf(foot).Solve(CollectionsMarshal.AsSpan(_points), new Vector3(inside.X, floorY, inside.Y), new Wrench(force, Vector3.Zero), CollectionsMarshal.AsSpan(_limits), forces, hit, taus);
            Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.PairSolve, solveStart);
            if ((uint)foot < (uint)Last.Length)
            {
                var applied = Vector3.Zero;
                foreach (var v in forces)
                {
                    applied += v;
                }

                var rows = 0;
                var worst = 0f;
                for (var j = 0; j < hit.Length; j++)
                {
                    rows += hit[j] ? 1 : 0;
                    worst = MathF.Max(worst, _limits[j].TauMax > 0f ? MathF.Abs(taus[j]) / _limits[j].TauMax : float.PositiveInfinity);
                }

                Last[foot] = new PairDiagnostics(force.Y, applied.Y, rows, worst, taus.Length > 3 ? taus[3] : 0f, _limits.Count > 3 ? _limits[3].TauMax : 0f);
            }
            for (var k = 0; k < forces.Length; k++)
            {
                var sp = _owners[k];
                if (!float.IsFinite(forces[k].X + forces[k].Y + forces[k].Z + sp.Position.X + sp.Position.Y + sp.Position.Z))
                {
                    skips++;
                    continue;
                }

                fighter.ApplySupportPair(fighter.Parts.Pelvis, sp.Body, sp.Position, forces[k], dt);
            }
        }

        if (_tuning.LegSelfWeight > 0f)
        {
            CarryLegWeight(fighter, foot, chain, gravity, dt);
        }

        skips += HoldFootFlat(fighter, chain, heel, heelState, dt);
        return new FootDriveResult(saturated, skips);
    }

    /// <summary>
    /// 肢の強さ: その脚の床の力に要る関節トルクが上限を超えない、という行（自力の脚ならこの力を出せる範囲）。股は 3 軸（玉継手）、膝は腿の横軸、足首は脛の横軸（底屈・背屈）と
    /// かかとの前後軸（内返し・外返し）。つま先の蝶番は入れない（かかとの点の力を足首が受け止める扱い）。
    /// </summary>
    private void AddLimbLimits(Fighter f, int foot, float gravity) => BuildLimbRows(f, foot, gravity);

    /// <summary>
    /// 脚の重さを骨盤が持てる割合（0..1）: 脚の部位の重さが関節にかける曲げのモーメント（行の定数項 <see cref="JointLimit.Bias"/>）を、その関節の出せるトルクの上限が超えるなら、
    /// 超えた分だけ骨盤は持たない（関節が保てない分の脚はぶら下がる）。張りが十分なら 1（掛け算は何も変えない）、張りが 0 に近づくと連続に 0 へ落ち、脚は自分の重さで折れていく。
    /// 床の力の行（<see cref="AddLimbLimits"/>）が出せる床の力を切るのと同じ上限で、同じ現象の 2 つの現れ（支える力の不足と、脚の重さを支えられない不足）。
    /// </summary>
    private float CarryCapacity(Fighter f, int foot, float gravity)
    {
        BuildLimbRows(f, foot, gravity);
        var capacity = 1f;
        foreach (var row in _limits)
        {
            var load = MathF.Abs(row.Bias);
            if (load > 1e-3f)
            {
                capacity = MathF.Min(capacity, row.TauMax / load);
            }
        }

        return Math.Clamp(capacity, 0f, 1f);
    }

    private void BuildLimbRows(Fighter f, int foot, float gravity)
    {
        _limits.Clear();
        var down = new Vector3(0f, -gravity, 0f);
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
        void Row(Vector3 at, Vector3 axis, float max, Vector3 load) => _limits.Add(new JointLimit(at, axis, max, Vector3.Dot(Vector3.Normalize(axis), load), 0));
        Row(c.Hip, Vector3.UnitX, tau.Hip, hipLoad);
        Row(c.Hip, Vector3.UnitY, tau.Hip, hipLoad);
        Row(c.Hip, Vector3.UnitZ, tau.Hip, hipLoad);
        Row(c.Knee, Vector3.Transform(Vector3.UnitX, thigh), tau.Knee, kneeLoad);
        Row(c.Ankle, Vector3.Transform(Vector3.UnitX, shin), tau.Ankle, ankleLoad);
        Row(c.Ankle, Vector3.Transform(Vector3.UnitZ, heel), tau.AnkleRoll, ankleLoad);
    }

    /// <summary>
    /// 脚の部位の重さを骨盤が持つ: 各部位の重心へ上向きの m g × 割合、骨盤へ同じ作用線の反作用（体の中の力）。腿・すねは <see cref="LocomotionTuning.LegSelfWeight"/>、
    /// 足の箱（かかと・つま先）はさらに <see cref="LocomotionTuning.FootSelfWeight"/>（既定 0: 足の箱は自分の重さを床へ掛ける）。
    /// 配りは全身の重さを骨盤へ運ぶので、腿・すねの重さは骨盤が持つのが釣り合いに合う（足から床へ直に落とすと、差を脚の関節が受け止めて対と喧嘩する）。
    /// 足の箱まで持つと、荷重の抜けた足の垂直抗力が 0 になって摩擦が効かず、押されたとき押された速さのまま横へ滑る。
    /// </summary>
    private void CarryLegWeight(Fighter f, int foot, LegChainInfo chain, float gravity, float dt)
    {
        var capacity = CarryCapacity(f, foot, gravity);
        for (var part = 0; part < 4; part++)
        {
            var body = part switch { 0 => chain.Thigh, 1 => chain.Shin, 2 => chain.Heel, _ => chain.Toe };
            if (!f.Owns(body))
            {
                continue;
            }

            var carried = Math.Clamp(_tuning.LegSelfWeight, 0f, 1f) * (part < 2 ? 1f : Math.Clamp(_tuning.FootSelfWeight, 0f, 1f)) * capacity;
            var share = carried * f.World.GetMass(body) * gravity;
            // ApplySupportPair(root, contact, point, force): root へ +force、contact へ −force。部位へ上向き（+m g）なので force は下向き。
            f.ApplySupportPair(f.Parts.Pelvis, body, f.World.GetState(body).Position, new Vector3(0f, -share, 0f), dt);
        }
    }

    /// <summary>
    /// 足（かかとの箱）を平ら（今の向きのまま、傾きだけ 0）に保つ暗黙の PD（ロールとピッチ。ヨーは触らない）。足が少し転がっただけで接地の点が縁だけになり、
    /// 配った力のモーメントの前提（足裏が床に平ら）が崩れるので、足首の内返し・外返し（内蔵サーボが保たない）を戻す。
    /// </summary>
    // state は呼びの初めの状態（床の力の対・脚の重さの力積より前）を使う。力積の後の角速度で読み直すと（2026-12-04 に試した）静かな立ちが 2 秒で倒れる:
    // 点の力が起こすかかとの回りを PD が減衰させ、接地の反力のモーメントと取り合うため。
    private int HoldFootFlat(Fighter f, LegChainInfo chain, int heel, in BodyState state, float dt)
    {
        if (_tuning.FootFlatStiffness <= 0f)
        {
            return 0;
        }

        // 状態は今読み直す: 床の力の対と脚の重さの力積が、かかとの角速度をもう変えている（呼びの初めの状態では PD の減衰が遅れる）。
        var (forward, _) = FootSole.FootFrame(state.Orientation);
        var flat = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(forward.X, forward.Z));
        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(state.Orientation), flat));
        var inertia = JointMath.MinInertia(f.World, heel);
        var k = _tuning.FootFlatStiffness * _weight;
        var torque = new Vector3(
            JointMath.ImplicitTorque(error.X, state.AngularVelocity.X, inertia, k, dt),
            0f,
            JointMath.ImplicitTorque(error.Z, state.AngularVelocity.Z, inertia, k, dt));
        if (!float.IsFinite(torque.X + torque.Z))
        {
            return 1;
        }

        f.ApplyJointTorque(chain.Shin, chain.Heel, torque, dt);
        return 0;
    }
}

/// <summary>対の道の 1 回の配りの診断: 指令の縦の力・配った縦の力の合計 [N]、上限に張り付いた関節の行の数、行ごとの τ/上限の最大、膝の τ と上限 [N·m]。</summary>
internal readonly record struct PairDiagnostics(float CommandedY, float AppliedY, int SaturatedRows, float WorstUsage, float KneeTorque, float KneeLimit);
