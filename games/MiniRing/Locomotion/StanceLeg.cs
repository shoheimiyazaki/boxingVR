using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>脚の関節トルク（子へ +、親へ −: 股は 骨盤 → 腿、膝は 腿 → すね）[N·m]。</summary>
public readonly record struct LegTorques(Vector3 Hip, Vector3 Knee);

/// <summary>
/// 脚の部品（立脚、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F3）: 足の作用（<see cref="FootActuation"/>）が決めた床の力と作用点を、股・膝のトルクで受け止める
/// （腿・すね・足の重さ込みの静力学）。足の作用が足首・つま先のトルクを出し、この部品が股・膝のトルクを出して、脚の鎖全体が「床が足へかける力」を保つ。
/// 脚の姿勢（骨盤に対する腿、腿に対するすねの向き）は、床の力と取り合わない成分だけ基準へ戻す（床の力が作る股・膝のトルクの範囲を除いた残り。足が着いていない脚はそのまま保つ）。
/// 脚の重さは、脚の関節（股・膝）が受け止める（静力学の重さの項）。
/// </summary>
internal sealed class StanceLeg
{
    private readonly LocomotionTuning _tuning;
    private readonly ForceRangeProjector _projector = new();
    private readonly Quaternion[] _hipReference = new Quaternion[2];
    private readonly Quaternion[] _kneeReference = new Quaternion[2];
    private readonly bool[] _captured = new bool[2];
    private readonly Vector3[] _posture = new Vector3[2];
    private readonly Vector3[] _arms = new Vector3[2];

    internal StanceLeg(LocomotionTuning tuning)
    {
        _tuning = tuning;
    }

    /// <summary>脚 <paramref name="foot"/> の今の姿勢（骨盤に対する腿、腿に対するすねの向き）を基準に取る（立っているときに 1 度）。</summary>
    internal void Capture(Fighter fighter, int foot)
    {
        var c = fighter.GetLegChain(foot);
        var world = fighter.World;
        _hipReference[foot] = Relative(world.GetState(c.Pelvis).Orientation, world.GetState(c.Thigh).Orientation);
        _kneeReference[foot] = Relative(world.GetState(c.Thigh).Orientation, world.GetState(c.Shin).Orientation);
        _captured[foot] = true;
    }

    /// <summary>親から見た子の向き（子 = 親 × 結果）。</summary>
    private static Quaternion Relative(Quaternion parent, Quaternion child) => Quaternion.Concatenate(child, Quaternion.Conjugate(parent));

    /// <summary>
    /// 脚 <paramref name="foot"/> の股・膝のトルクを出す。<paramref name="foot"/> の足の作用の結果 <paramref name="actuation"/>（床の力と作用点）を、
    /// 腿・すね・足の重さと一緒に受け止める静力学のトルクに、床の力と取り合わない成分だけの姿勢のトルクを足す。
    /// </summary>
    internal LegTorques Compute(Fighter fighter, int foot, in FootActuation actuation, float dt)
    {
        var world = fighter.World;
        var c = fighter.GetLegChain(foot);
        var down = new Vector3(0f, -MathF.Abs(world.Gravity.Y), 0f);
        var floor = actuation.FloorForce;
        var point = actuation.CopPoint;

        // 静力学: 関節の子から先の部位の重さと、床が足へかける力（作用点 P）を受け止めるトルク。
        Vector3 Statics(Vector3 center, ReadOnlySpan<int> subtree)
        {
            var sum = Vector3.Cross(point - center, floor);
            foreach (var body in subtree)
            {
                sum += Vector3.Cross(world.GetState(body).Position - center, down * world.GetMass(body));
            }

            return -sum;
        }

        var hip = Statics(c.Hip, [c.Thigh, c.Shin, c.Heel, c.Toe]);
        var knee = Statics(c.Knee, [c.Shin, c.Heel, c.Toe]);

        if (_captured[foot] && _tuning.LegPostureHz > 0f)
        {
            var wn = 2f * MathF.PI * _tuning.LegPostureHz;
            var damping = 2f * _tuning.PostureDampingRatio * wn;
            _posture[0] = PostureTorque(world, c.Pelvis, c.Thigh, _hipReference[foot], wn, damping);
            _posture[1] = PostureTorque(world, c.Thigh, c.Shin, _kneeReference[foot], wn, damping);
            if (actuation.Points > 0 && floor.Y > 0f)
            {
                // 床の力が作る股・膝のトルクの範囲を除く（残りは足先の力を変えない成分だけ）。
                _arms[0] = point - c.Hip;
                _arms[1] = point - c.Knee;
                _projector.Project(_posture, _arms);
            }

            hip += _posture[0];
            knee += _posture[1];
        }

        return new LegTorques(hip, knee);
    }

    /// <summary>子の向きを、親の向き × 基準の相対の向きへ戻す PD（トルク = 慣性 × (ωn² 誤差 − 2ζωn 相対の角速度)）。</summary>
    private static Vector3 PostureTorque(Aigis.Physics.PhysicsWorld world, int parent, int child, Quaternion reference, float wn, float damping)
    {
        var a = world.GetState(parent);
        var b = world.GetState(child);
        var target = Quaternion.Concatenate(reference, a.Orientation);
        var error = JointMath.RotationVector(Quaternion.Concatenate(Quaternion.Conjugate(b.Orientation), target));
        var inertia = JointMath.Harmonic(JointMath.MinInertia(world, parent), JointMath.MinInertia(world, child));
        return inertia * ((wn * wn * error) - (damping * (b.AngularVelocity - a.AngularVelocity)));
    }
}
