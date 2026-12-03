using System.Numerics;
using Aigis.Physics;

namespace MiniRing;

/// <summary>脚 1 本の鎖（骨盤 → 腿 → すね → かかと側の足 → つま先）の剛体と、関節の中心（ワールド）。</summary>
/// <param name="Foot">0 = 前足（<see cref="Footwork.Lead"/>）、1 = 後ろ足。</param>
/// <param name="Pelvis">骨盤の剛体。</param>
/// <param name="Thigh">腿。</param>
/// <param name="Shin">すね。</param>
/// <param name="Heel">かかと側の足。</param>
/// <param name="Toe">つま先。</param>
/// <param name="Hip">股の中心（ワールド）。</param>
/// <param name="Knee">膝。</param>
/// <param name="Ankle">足首。</param>
/// <param name="Ball">母指球（つま先の蝶番）。</param>
public readonly record struct LegChainInfo(int Foot, int Pelvis, int Thigh, int Shin, int Heel, int Toe, Vector3 Hip, Vector3 Knee, Vector3 Ankle, Vector3 Ball);

/// <summary>脚 1 本の関節ごとのトルクの上限 [N·m]（筋の断面 × てこ × 脚の強さ × 活力。傷・活力で下がる。張り（Tone）と酸素の予算はまだ入れていない: P3）。</summary>
/// <param name="Foot">0 = 前足、1 = 後ろ足。</param>
/// <param name="Hip">股。</param>
/// <param name="Knee">膝。</param>
/// <param name="Ankle">足首の底屈・背屈。</param>
/// <param name="AnkleRoll">足首の内返し・外返し（<see cref="FighterTuning.AnkleRollTorqueRatio"/> × 底屈の上限）。</param>
/// <param name="Toe">つま先の蝶番（母指球）。</param>
public readonly record struct LegTorqueLimits(int Foot, float Hip, float Knee, float Ankle, float AnkleRoll, float Toe);

public sealed partial class Fighter
{
    /// <summary>
    /// 体の制御（<c>DriveBody</c>）の頭で、毎物理の歩に呼ぶ口（既定 null = 何もしない）。重心と足裏の層（<c>MiniRing.Locomotion</c>）・検査台が、関節トルクの入口
    /// （<see cref="ApplyJointTorque"/>）から体を駆動する。引数は体と 1 歩の時間。
    /// </summary>
    internal Action<Fighter, float>? ControlHook { get; set; }

    private Locomotion.LocomotionLayer? _locomotion;

    /// <summary>重心と足裏の層への目標（体重の置き場）。入力元（検査台・ボット・コントローラ）が毎歩でも変えられる。層が無ければ使われない。</summary>
    internal Locomotion.LocomotionGoal LocomotionGoal { get; set; }

    /// <summary>重心と足裏の層（<see cref="FighterTuning.Locomotion"/> があって、立っている間に作られる。診断・検査台が読む）。</summary>
    internal Locomotion.LocomotionLayer? LocomotionLayer => _locomotion;

    /// <summary>層が脚の内蔵サーボを切っているか（直前の歩で層が駆動を持っていた）。</summary>
    internal bool LocomotionSilencesLegs => State == FighterState.Standing && !IsDead && _locomotion is { SilencesLegServos: true };

    /// <summary>
    /// 層を 1 歩進める（<c>DriveBody</c> の頭）。立っている間（<see cref="FighterState.Standing"/>）だけ駆動を持ち、倒れたら今まで通りの内蔵サーボに戻す。
    /// 層が無い設定では何もしない。
    /// </summary>
    private void RunLocomotionLayer(float dt)
    {
        if (_tuning.Locomotion is not { } settings)
        {
            return;
        }

        // 層は 2 脚の人型の体だけ（脚の数の違う体・四足は対象外: docs/DEBT.md「立つ・歩くが 2 つのモデル」。計画 §5）。
        if (_legParts.Length != 2 || _rearLegs.Length != 0)
        {
            return;
        }

        _locomotion ??= new Locomotion.LocomotionLayer(settings, TotalMass * MathF.Abs(_world.Gravity.Y));
        if (State == FighterState.Standing && !IsDead)
        {
            _locomotion.Run(this, dt, LocomotionGoal);
        }
        else
        {
            _locomotion.Release();
        }
    }

    /// <summary>
    /// 関節トルクの入口: 子の部位へ <paramref name="torque"/> [N·m]、親の部位へ −<paramref name="torque"/> を <paramref name="dt"/> の間掛ける（体の中の力: 関節の 2 部位に等しく逆向き。
    /// 帳簿の外の力は 0 に近い）。<b>疲れの倍率を後から掛けない</b>（<see cref="ApplyMuscleCouple"/> は渡したトルクを酸素の予算で縮める。配りの後で関節ごとに違う倍率が掛かると、
    /// 床の力が配った値とずれる）。疲れ・傷は配りの前に、使える上限（<see cref="GetLegTorqueLimits"/>）として渡す。
    /// 近似（読む人へ）: 酸素の予算の消費はまだ数えていない（疲れで上限が下がる仕組みは P3 で入れる）。
    /// </summary>
    internal void ApplyJointTorque(int parent, int child, Vector3 torque, float dt)
    {
        if (!float.IsFinite(torque.X + torque.Y + torque.Z) || !float.IsFinite(dt))
        {
            throw new ArgumentException("関節トルクと刻みは有限の値。", nameof(torque));
        }

        if (torque.LengthSquared() <= 0f || dt <= 0f || !Attached(child, parent))
        {
            return;
        }

        _world.ApplyAngularImpulse(child, torque * dt);
        _world.ApplyAngularImpulse(parent, -torque * dt);
    }

    /// <summary>
    /// 支えの対（docs/plans/SUPPORT_PAIR_PLAN.md §2.1）: 床が接している部位 <paramref name="contact"/> の点 <paramref name="point"/> に出す力 <paramref name="force"/> [N] を、
    /// 肢の根元 <paramref name="root"/>（脚なら骨盤）へ同じ作用線で +force、接している部位へ −force として <paramref name="dt"/> の間掛ける（仮想の剛い脚）。
    /// 2 つは同じ作用線の上で等しく逆向きなので、体の運動量も角運動量も変えない（体の中の力。帳簿の外の力は 0、床が押し返して体重を持つ）。
    /// 足が押し付けられる点が足裏の範囲の外なら足が転がり、摩擦を超えれば滑る（物理が出す）。根元か接している部位が体から外れていれば何もしない（断たれた脚は支えない）。
    /// </summary>
    internal void ApplySupportPair(int root, int contact, Vector3 point, Vector3 force, float dt)
    {
        if (!float.IsFinite(force.X + force.Y + force.Z) || !float.IsFinite(point.X + point.Y + point.Z) || !float.IsFinite(dt))
        {
            throw new ArgumentException("支えの対の力・点・刻みは有限の値。", nameof(force));
        }

        if (force.LengthSquared() <= 0f || dt <= 0f || root == contact || !Attached(contact, root))
        {
            return;
        }

        var impulse = force * dt;
        var rootCenter = _world.GetState(root).Position;
        var contactCenter = _world.GetState(contact).Position;
        _world.ApplyLinearImpulse(root, impulse);
        _world.ApplyAngularImpulse(root, Vector3.Cross(point - rootCenter, impulse));
        _world.ApplyLinearImpulse(contact, -impulse);
        _world.ApplyAngularImpulse(contact, Vector3.Cross(point - contactCenter, -impulse));
    }

    /// <summary>
    /// 試験台用: 脚 <paramref name="foot"/> の足首の関節（位置の拘束・限界・足首のサーボ）を外し、かかと + つま先を自由な足にする
    /// （足の部品 <see cref="Locomotion.FootActuator"/> の単体の試験: すねから先は要らない）。外した後は戻せない。試合では呼ばない。
    /// </summary>
    internal void ReleaseAnkle(int foot)
    {
        var heel = _legParts[foot].Heel;
        foreach (var joint in _joints.Where(j => j.ChildPart == heel && j.Joint is HumanoidRagdoll.RagdollJoint.LeftAnkle or HumanoidRagdoll.RagdollJoint.RightAnkle).ToArray())
        {
            foreach (var id in joint.AllConstraintIds)
            {
                _world.RemoveConstraint(id);
            }

            RemoveServosBetween(joint.ParentPart, joint.ChildPart);
        }
    }

    /// <summary>
    /// 試験台用: 脚 <paramref name="foot"/> の内蔵サーボ（股・膝・足首・つま先）の力の上限を、バネとして働かない微小値にする（足・脚の部品を、外から掛けるトルクだけで単体で試す）。
    /// 試合では層が <see cref="LocomotionSilencesLegs"/> で毎歩やる。試験台は <see cref="ApplyControl"/> を呼ばない（骨盤を運動学にできない）ので、これを 1 度呼ぶ。
    /// </summary>
    internal void SilenceLegServos(int foot)
    {
        var leg = _legParts[foot];
        if (_world.HasConstraint(leg.HipServo))
        {
            _world.SetAngularServoSettings(leg.HipServo, _tuning.LegServoHz, SilencedServoLimit);
        }

        foreach (var servo in new[] { leg.KneeServo, leg.AnkleServo, leg.ToeServo })
        {
            if (_world.HasConstraint(servo))
            {
                _world.SetTwistServoSettings(servo, _tuning.LegServoHz, SilencedServoLimit);
            }
        }
    }

    /// <summary>脚 <paramref name="foot"/> の鎖の剛体と関節の中心（ワールド）。</summary>
    internal LegChainInfo GetLegChain(int foot)
    {
        var leg = _legParts[foot];
        var pelvis = _world.GetState(Parts.Pelvis);
        var thigh = _world.GetState(leg.Thigh);
        var heel = _world.GetState(leg.Heel);
        return new LegChainInfo(
            foot, Parts.Pelvis, leg.Thigh, leg.Shin, leg.Heel, leg.Toe,
            LegPivot(leg, pelvis),
            thigh.Position + Vector3.Transform(leg.KneeOnThigh, thigh.Orientation),
            heel.Position + Vector3.Transform(leg.AnkleOnHeel, heel.Orientation),
            heel.Position + Vector3.Transform(leg.BallOnHeel, heel.Orientation));
    }

    /// <summary>
    /// 脚 <paramref name="foot"/> の関節ごとのトルクの上限（<c>HipMaxTorque</c> などの値 × <c>TorqueScale</c> × 脚の強さ × 活力、<see cref="ApplyLegGravityTorque"/> と同じ式）。
    /// 足首の内返し・外返しは底屈の上限の <see cref="FighterTuning.AnkleRollTorqueRatio"/> 倍、つま先は <c>ToeMaxTorque</c>。
    /// </summary>
    internal LegTorqueLimits GetLegTorqueLimits(int foot)
    {
        var leg = _legParts[foot];
        var strength = _tuning.TorqueScale * LegStrength(leg.AigisLeft) * VigorOf(LegRegion(leg));
        var ankle = _tuning.AnkleMaxTorque * strength;
        return new LegTorqueLimits(foot, _tuning.HipMaxTorque * strength, _tuning.KneeMaxTorque * strength, ankle, _tuning.AnkleRollTorqueRatio * ankle, _tuning.ToeMaxTorque * strength);
    }

    private bool _shinClearsFloor;

    /// <summary>
    /// 立っている間（<see cref="FighterState.Standing"/>）、脛を床（動かない当たり）から外す（<see cref="FighterTuning.ShinClearsFloor"/>）。立っていなくなったら戻す。
    /// 物理の当たりの切り替えなので、物理の歩の前（制御の側）で呼ぶ。
    /// </summary>
    private void UpdateShinFloorContact()
    {
        if (!_tuning.ShinClearsFloor || _legParts.Length != 2)
        {
            return;
        }

        var clear = State == FighterState.Standing;
        if (clear == _shinClearsFloor)
        {
            return;
        }

        _shinClearsFloor = clear;
        foreach (var leg in _legParts)
        {
            _world.SetPassesThroughImmovables(leg.Shin, statics: clear, kinematics: false);
        }
    }
}
