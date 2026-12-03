namespace MiniRing.Locomotion;

/// <summary>
/// 関節の道の足の駆動（<see cref="FootDriveKind.Joint"/>）: 足の作用（F2、<see cref="FootActuator"/>）が足首・つま先のトルクを出し、脚の部品（F3、立脚 <see cref="StanceLeg"/>・
/// 遊脚 <see cref="SwingLeg"/>）が股・膝のトルクを出して、4 つの関節のトルクを関節トルクの入口で掛ける。部品を積んだ制御が最初に直接やっていたことを、そのまま包んだもの。
/// </summary>
internal sealed class JointFootDrive : IFootDrive
{
    private readonly LocomotionTuning _tuning;
    private StanceLeg _stance;
    private SwingLeg _swing;
    private FootActuator _foot;
    private float _weight;
    private int _stanceLegCount = 2;

    internal JointFootDrive(LocomotionTuning tuning, float weight)
    {
        _tuning = tuning;
        _weight = weight;
        _stance = new StanceLeg(tuning);
        _swing = new SwingLeg(tuning);
        _foot = new FootActuator(weight, tuning);
    }

    public void CapturePosture(Fighter fighter)
    {
        // 脚の数は体が決める（二足 2、四足 4、六足 6…）。基準の姿勢の配列は足ごと。
        if (fighter.LegCount != _stanceLegCount)
        {
            _stanceLegCount = fighter.LegCount;
            _stance = new StanceLeg(_tuning, _stanceLegCount);
            _swing = new SwingLeg(_tuning, _stanceLegCount);
        }

        for (var foot = 0; foot < _stanceLegCount; foot++)
        {
            _stance.Capture(fighter, foot);
            _swing.Capture(fighter, foot);
        }
    }

    public void SetWeight(float weight)
    {
        _weight = weight;
        _foot = new FootActuator(weight, _tuning);
    }

    public FootDriveResult Drive(Fighter fighter, int foot, in FootCommand command, SwingTarget? swing, float floorY, float dt)
    {
        var actuation = _foot.Compute(fighter, foot, command, floorY, dt);
        var legs = swing is { } target ? _swing.Compute(fighter, foot, target, dt) : _stance.Compute(fighter, foot, actuation, dt, _weight);
        var chain = fighter.GetLegChain(foot);
        var skips = 0;
        if (chain.Root >= 0)
        {
            // 基節の脚: 骨盤 → 基節の蝶番のトルク（股の親は基節）。
            skips += Apply(fighter, chain.Root, chain.Pelvis, legs.Coxa, dt);
        }

        skips += Apply(fighter, chain.Pelvis, chain.Thigh, legs.Hip, dt);
        skips += Apply(fighter, chain.Thigh, chain.Shin, legs.Knee, dt);
        skips += Apply(fighter, chain.Shin, chain.Heel, actuation.AnkleTorque, dt);
        skips += Apply(fighter, chain.Heel, chain.Toe, actuation.ToeTorque, dt);
        return new FootDriveResult(actuation.Saturated, skips);
    }

    /// <summary>関節トルクを掛ける。非有限なら捨てて 1 を返す（試合を落とさない: 入口 <see cref="Fighter.ApplyJointTorque"/> は非有限を例外にする）。</summary>
    private static int Apply(Fighter fighter, int parent, int child, System.Numerics.Vector3 torque, float dt)
    {
        if (!float.IsFinite(torque.X + torque.Y + torque.Z))
        {
            return 1;
        }

        fighter.ApplyJointTorque(parent, child, torque, dt);
        return 0;
    }
}
