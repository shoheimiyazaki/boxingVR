namespace MiniRing.Locomotion;

/// <summary>
/// 関節の道の足の駆動（<see cref="FootDriveKind.Joint"/>）: 足の作用（F2、<see cref="FootActuator"/>）が足首・つま先のトルクを出し、脚の部品（F3、立脚 <see cref="StanceLeg"/>・
/// 遊脚 <see cref="SwingLeg"/>）が股・膝のトルクを出して、4 つの関節のトルクを関節トルクの入口で掛ける。部品を積んだ制御が最初に直接やっていたことを、そのまま包んだもの。
/// </summary>
internal sealed class JointFootDrive : IFootDrive
{
    private readonly LocomotionTuning _tuning;
    private readonly StanceLeg _stance;
    private readonly SwingLeg _swing;
    private FootActuator _foot;
    private float _weight;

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
        for (var foot = 0; foot < 2; foot++)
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
