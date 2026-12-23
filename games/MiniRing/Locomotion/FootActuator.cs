using System.Numerics;
using Aigis.Physics;

namespace MiniRing.Locomotion;

/// <summary>
/// 足の作用への指令（F2 の API）: 床が足へかける力と、その圧力中心。上の部品は、足のどの角が着いているか・足首とつま先のトルクをいくつにするかを知らずに、これだけを言う。
/// </summary>
/// <param name="Force">床から足へかける力 [N]（ワールド。縦は上向きが正）。</param>
/// <param name="CopTarget">圧力中心の目標（ワールドの水平 XZ。X, Y に XZ を持つ）。足裏の支えの内側へ射影される。</param>
/// <param name="Heading">足の向き（ワールドのヨー [rad]、null = 今の向きのまま）。足の部品（F2）はまだ使わない（今の向きのまま）。足の駆動の継ぎ目（<see cref="IFootDrive"/>）が、別の実装へ向きを渡すための口。</param>
public readonly record struct FootCommand(Vector3 Force, Vector2 CopTarget, float? Heading = null);

/// <summary>
/// 足の作用の結果。足首・つま先のトルクは、足の部品が出すもの（関節トルク: 子へ +、親へ −。親 = すね / かかと）。足首の力は、脚（すね）が足首で足へ出すべき力（F3 が受け取る）。
/// </summary>
/// <param name="AnkleTorque">足首の関節トルク（すね → かかと、足首の点まわり）[N·m]。</param>
/// <param name="ToeTorque">母指球の関節トルク（かかと → つま先、母指球の点まわり）[N·m]。</param>
/// <param name="AnkleForce">脚が足首で足（かかと + つま先）へ出すべき力 [N]（足の力のつり合い: −床の力 − 足の重さ）。</param>
/// <param name="Cop">実際に狙った圧力中心（支えの内側へ射影した後。着いた点が無ければ null）。</param>
/// <param name="Saturated">指令の圧力中心が支えの外（縁の余裕の外）で、内側へ寄せた。</param>
/// <param name="Points">力を配った着いた足裏の点の数。</param>
/// <param name="FloorForce">足裏の点へ配った床の力の合計 [N]（ワールド）。脚の部品が股・膝のトルクを出すのに使う。</param>
/// <param name="CopPoint">床の力の作用点（ワールド、床の高さ）。着いた点が無ければ足首の点。</param>
public readonly record struct FootActuation(Vector3 AnkleTorque, Vector3 ToeTorque, Vector3 AnkleForce, Vector2? Cop, bool Saturated, int Points, Vector3 FloorForce, Vector3 CopPoint);

/// <summary>
/// 足の作用の部品（docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F2）: 欲しい床の力と圧力中心から、足裏の着いた点へ力を配り、足首・つま先の関節トルクを足の静力学（足の部位の重さ込み）で出す。
/// 圧力中心は支えの多角形を余裕だけ縮めた内側へ寄せる（縁いっぱいに置くと足が縁を軸に転がる）。足裏の柔らかさ（接触のばね）が、足の傾きと圧力中心を線形につなぐ（FootPad）。
/// 読み書きしない（トルクを返すだけ。掛けるのは呼ぶ側 = 脚の部品か試験台）。決定的。
/// </summary>
internal sealed class FootActuator
{
    /// <summary>着いている足裏の点と数える床からの高さ [m]（<see cref="LocomotionParameters.Default"/> と同じ。接触のばねの沈み 9 mm は負の高さなので入る）。</summary>
    private const float GroundTolerance = 0.008f;

    /// <summary>足ごとの配りの解き手（<see cref="DistributionOf"/>）。</summary>
    private WrenchDistribution?[] _distributions = new WrenchDistribution?[2];
    private readonly float _wrenchEpsilon;
    private readonly bool _warmStart;
    private readonly float _friction;
    private readonly float _copMarginRatio;
    private readonly List<ContactPoint> _points = new(8);
    private readonly List<SolePoint> _owners = new(8);

    private readonly float _weight;
    private readonly float _flatStiffness;

    internal FootActuator(float weight, LocomotionTuning tuning)
    {
        _weight = weight;
        _flatStiffness = tuning.FootFlatStiffness;
        _wrenchEpsilon = tuning.WrenchEpsilon;
        _warmStart = tuning.WarmStartDistribution;
        _friction = tuning.Friction;
        _copMarginRatio = tuning.FootCopMarginRatio;
    }

    /// <summary>
    /// 足 <paramref name="foot"/> の配りの解き手（対の道の <c>PairFootDrive</c> と同じ: 前の歩の答えから始める推定（<see cref="LocomotionTuning.WarmStartDistribution"/>）が
    /// 当たるよう、足ごとに別のインスタンス）。
    /// </summary>
    private WrenchDistribution DistributionOf(int foot)
    {
        if (foot >= _distributions.Length)
        {
            Array.Resize(ref _distributions, foot + 1);
        }

        return _distributions[foot] ??= new WrenchDistribution(_weight, _wrenchEpsilon) { WarmStart = _warmStart };
    }

    /// <summary>
    /// 足（かかとの箱）を平ら（今の向きのまま、傾きだけ 0）に戻すトルク（ロールとピッチ。ヨーは足を付ける脚の部品の仕事）。剛さは 体重 × <see cref="LocomotionTuning.FootFlatStiffness"/> [m/rad]
    /// （圧力中心が傾きに比例してずれる量。足裏の接触のばね（足裏の傾き ↔ 圧力中心）だけでは、足が縁へ転がり始めると支えが縮んで転がり続ける）。暗黙の PD（高い剛さでも発散しない）。
    /// </summary>
    private Vector3 FlatTorque(Fighter fighter, int heel, in BodyState state, float dt)
    {
        if (_flatStiffness <= 0f)
        {
            return Vector3.Zero;
        }

        var (forward, _) = FootSole.FootFrame(state.Orientation);
        var flat = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(forward.X, forward.Z));
        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(state.Orientation), flat));
        var inertia = JointMath.MinInertia(fighter.World, heel);
        var k = _flatStiffness * _weight;
        return new Vector3(
            JointMath.ImplicitTorque(error.X, state.AngularVelocity.X, inertia, k, dt),
            0f,
            JointMath.ImplicitTorque(error.Z, state.AngularVelocity.Z, inertia, k, dt));
    }

    /// <summary>足 <paramref name="foot"/> の今の状態と指令から、足首・つま先のトルクと、脚が出すべき足首の力を出す。<paramref name="floorY"/> は床の高さ。</summary>
    internal FootActuation Compute(Fighter fighter, int foot, in FootCommand command, float floorY, float dt)
    {
        var world = fighter.World;
        var gravity = MathF.Abs(world.Gravity.Y);
        var down = new Vector3(0f, -gravity, 0f);
        var chain = fighter.GetLegChain(foot);
        var heel = fighter.HeelId(foot);
        var toe = fighter.ToeId(foot);
        var heelState = world.GetState(heel);
        var toeState = world.GetState(toe);

        // 着いている足裏の点（床からの高さ ≤ 許容）。
        _points.Clear();
        _owners.Clear();
        foreach (var p in SoleGeometry.FootPoints(foot, heel, heelState.Position, heelState.Orientation, fighter.HalfExtents.Foot, toe, toeState.Position, toeState.Orientation, fighter.Build.FourLegged))
        {
            if (p.Position.Y - floorY <= GroundTolerance)
            {
                _points.Add(new ContactPoint(p.Position, Vector3.UnitY, _friction));
                _owners.Add(p);
            }
        }

        var forces = new Vector3[_points.Count];
        Vector2? cop = null;
        var saturated = false;
        if (_points.Count > 0)
        {
            var xz = new List<Vector2>(_points.Count);
            foreach (var p in _owners)
            {
                xz.Add(new Vector2(p.Position.X, p.Position.Z));
            }

            var hull = SoleGeometry.ConvexHull([.. xz]);
            var half = fighter.HalfExtents.Foot;
            var inside = SoleGeometry.NearestInside(command.CopTarget, SoleGeometry.Inset(hull, _copMarginRatio * MathF.Min(half.X, half.Z)));
            saturated = Vector2.DistanceSquared(inside, command.CopTarget) > 1e-8f;
            cop = inside;
            var force = new Vector3(command.Force.X, MathF.Max(0f, command.Force.Y), command.Force.Z);
            if (force.Y > 0f)
            {
                // 力が圧力中心を通る（モーメント 0 の基準を圧力中心にする）ように、着いた点へ配る。
                var solveStart = Aigis.Foundation.Voxels.StepProfile.Begin();
                DistributionOf(foot).Solve([.. _points], new Vector3(inside.X, floorY, inside.Y), new Wrench(force, Vector3.Zero), [], forces, [], []);
                Aigis.Foundation.Voxels.StepProfile.End(Aigis.Foundation.Voxels.StepProfile.Slot.PairSolve, solveStart);
            }
        }

        // 足の静力学: 関節の子から先の部位の重さと、その部位に付いた床の点の力を受け止めるトルク（足の部位だけ）。
        Vector3 TorqueAbout(Vector3 center, ReadOnlySpan<int> subtree)
        {
            var sum = Vector3.Zero;
            foreach (var body in subtree)
            {
                sum += Vector3.Cross(world.GetState(body).Position - center, down * world.GetMass(body));
                for (var k = 0; k < _owners.Count; k++)
                {
                    if (_owners[k].Body == body)
                    {
                        sum += Vector3.Cross(_owners[k].Position - center, forces[k]);
                    }
                }
            }

            return -sum;
        }

        var ankleTorque = TorqueAbout(chain.Ankle, [heel, toe]) + FlatTorque(fighter, heel, heelState, dt);
        var toeTorque = TorqueAbout(chain.Ball, [toe]);
        var floorForce = Vector3.Zero;
        foreach (var v in forces)
        {
            floorForce += v;
        }

        var footMass = world.GetMass(heel) + world.GetMass(toe);
        var copPoint = cop is { } c ? new Vector3(c.X, floorY, c.Y) : chain.Ankle;
        return new FootActuation(ankleTorque, toeTorque, -floorForce - (down * footMass), cop, saturated, _points.Count, floorForce, copPoint);
    }
}
