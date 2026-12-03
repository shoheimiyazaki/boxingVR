using System.Numerics;

namespace MiniRing.Locomotion;

/// <summary>遊脚への指令（F3 の API）: 足首の目標（ワールド）の位置・速度・加速度。上の部品は、股・膝のトルクを知らずに、足をどこへ運ぶかだけを言う。</summary>
public readonly record struct SwingTarget(Vector3 Position, Vector3 Velocity, Vector3 Acceleration);

/// <summary>
/// 脚の部品（遊脚、docs/plans/LOWER_BODY_COMPONENTS_PLAN.md の F3）: 浮いている足の足首を目標へ運ぶ股・膝のトルクを出す。
/// 足首に仮想の力（脚の有効質量 × (位置の PD + 目標の加速度)）を掛けたときにつり合う静力学のトルク（<see cref="LegStatics"/>。立脚と同じ式で、床の力の代わりに仮想の力）に、
/// 足首の力の範囲と直交する成分だけの姿勢のトルクを足す（股・膝の 6 成分から力の範囲 3 を引いた残りの 3 成分。足首が完全に動かない保証ではない: 慣性の結合は数えない近似）。足の向き（平ら）は足の作用（<see cref="FootActuator"/>。着いた点が無ければ足を平らに保つ）の仕事。
/// 近似（読む人へ）: 脚の慣性の結合（腿の回転で足首が動く分の非線形）は数えない。有効質量は部位の質点が腰のまわりに持つ慣性 / 腰から足首の長さの 2 乗（回転慣性は無視）。
/// </summary>
internal sealed class SwingLeg
{
    private readonly LocomotionTuning _tuning;
    private readonly ForceRangeProjector _projector = new();
    private readonly Quaternion[] _hipReference;
    private readonly Quaternion[] _kneeReference;
    private readonly bool[] _captured;
    private readonly Vector3[] _posture = new Vector3[2]; // 股・膝（足ごとではなく関節ごと）
    private readonly Vector3[] _arms = new Vector3[2];

    /// <param name="tuning">層の調整値。</param>
    /// <param name="legCount">脚の数（足の番号は 0 から legCount − 1。既定 2 = 二足）。</param>
    internal SwingLeg(LocomotionTuning tuning, int legCount = 2)
    {
        _tuning = tuning;
        _hipReference = new Quaternion[legCount];
        _kneeReference = new Quaternion[legCount];
        _captured = new bool[legCount];
    }

    /// <summary>脚 <paramref name="foot"/> の今の姿勢を基準に取る（立っているときに 1 度。立脚の部品と同じ基準）。</summary>
    internal void Capture(Fighter fighter, int foot)
    {
        var c = fighter.GetLegChain(foot);
        var world = fighter.World;
        _hipReference[foot] = LegStatics.Relative(world.GetState(c.Pelvis).Orientation, world.GetState(c.Thigh).Orientation);
        _kneeReference[foot] = LegStatics.Relative(world.GetState(c.Thigh).Orientation, world.GetState(c.Shin).Orientation);
        _captured[foot] = true;
    }

    /// <summary>足首（足首の点）のワールドの速度。かかとの箱の速度 + 角速度 × 足首のかかと中心からの腕。</summary>
    internal static Vector3 AnkleVelocity(Fighter fighter, in LegChainInfo c)
    {
        var heel = fighter.World.GetState(c.Heel);
        return heel.LinearVelocity + Vector3.Cross(heel.AngularVelocity, c.Ankle - heel.Position);
    }

    /// <summary>足首に掛けた力が作る加速度への、脚の有効質量 [kg]（腿・すね・足の質点が腰のまわりに持つ慣性 ÷ 腰から足首の長さの 2 乗）。</summary>
    internal static float EffectiveMass(Fighter fighter, in LegChainInfo c)
    {
        var world = fighter.World;
        // 腰と足首が重なる（長さ 1 cm 未満）縮退でのゼロ割りよけの下限（通常の脚は 0.8 m ほど）。
        var length2 = MathF.Max((c.Ankle - c.Hip).LengthSquared(), 1e-4f);
        var sum = 0f;
        foreach (var body in (ReadOnlySpan<int>)[c.Thigh, c.Shin, c.Heel, c.Toe])
        {
            sum += world.GetMass(body) * (world.GetState(body).Position - c.Hip).LengthSquared();
        }

        return sum / length2;
    }

    /// <summary>脚 <paramref name="foot"/> の足首を <paramref name="target"/> へ運ぶ股・膝のトルクを出す。</summary>
    internal LegTorques Compute(Fighter fighter, int foot, in SwingTarget target, float dt)
    {
        var world = fighter.World;
        var c = fighter.GetLegChain(foot);
        var wn = 2f * MathF.PI * _tuning.SwingLegHz;
        var zeta = _tuning.PostureDampingRatio;
        var error = target.Position - c.Ankle;
        var velocityError = target.Velocity - AnkleVelocity(fighter, c);
        var force = EffectiveMass(fighter, c) * ((wn * wn * error) + (2f * zeta * wn * velocityError) + target.Acceleration);
        // 静力学の「足へ掛かる外力」は、立脚では床の力（脚が足を押す力の反作用）。遊脚で脚が足首を force の向きへ押したいときは、その反作用 −force を渡す。
        var torques = LegStatics.Torques(world, c, -force, c.Ankle);

        if (_captured[foot] && _tuning.LegPostureHz > 0f)
        {
            var pn = 2f * MathF.PI * _tuning.LegPostureHz;
            var damping = 2f * _tuning.PostureDampingRatio * pn;
            _posture[0] = LegStatics.PostureTorque(world, c.Pelvis, c.Thigh, _hipReference[foot], pn, damping);
            _posture[1] = LegStatics.PostureTorque(world, c.Thigh, c.Shin, _kneeReference[foot], pn, damping);
            // 足首の力が作る股・膝のトルクの範囲を除く（残りは力の範囲と直交する 3 成分。足首への漏れは慣性の結合の分だけで、B3 の測りで 1 cm 以内）。
            _arms[0] = c.Ankle - c.Hip;
            _arms[1] = c.Ankle - c.Knee;
            _projector.Project(_posture, _arms, includeMoment: false);
            torques = torques with { Hip = torques.Hip + _posture[0], Knee = torques.Knee + _posture[1] };
        }

        return torques;
    }
}
