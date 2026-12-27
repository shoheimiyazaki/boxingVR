using System.Numerics;
using Aigis.Physics.Voxels;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

/// <summary>握った武器の打撃が相手へ運ぶ運動量（拳・肘・蹴りの <see cref="ArticulatedStrike"/> と同じ衝突の式）。</summary>
public sealed partial class BoxingGame
{
    /// <summary>
    /// 握った武器の打撃を、関節で連なった両者の体の衝突として解く: 力積 = (1 + 反発) × 当たる速さ × 換算質量（打つ側と打たれる側の有効質量の直列）。
    /// 打つ側の有効質量は、斬るエネルギーと同じ量（<see cref="CarriedBehind"/>）: 当たった点に武器が自分だけで見せる質量（<see cref="Fighter.PointMass"/>）と、
    /// 手首と握りを通ってその点へ届く腕と体の質量（<see cref="Fighter.MassBehindHeld"/>。しなる武器は、当たっている間にばねが伝える分まで）。
    /// 体の版 171 までは、拳の後ろの体の重さと両腕の運動量をそのまま足していて、同じ 1 振りが「斬る」では 0.5〜0.8 kg、「頭を揺らす」では 5〜15 kg だった。
    /// 接触が渡した分との差を当たった点に作用・反作用で加える。頭なら、その撃力が回した分だけ脳しんとう。運んだ力積の大きさ [kg·m/s] を返す。
    /// </summary>
    private float HeldBlow(Weapon weapon, Fighter swinger, Hand hand, Fighter victim, VoxelPart part, VoxelContactResult hit, HeadBlow contactTwist,
        Vector3 contactVelocity, Vector3 struckVelocity, float speed)
    {
        var body = weapon.Body.BodyId;
        var struck = part.Body.BodyId;
        var direction = Vector3.Normalize(hit.Direction.LengthSquared() > 1e-12f ? hit.Direction : contactVelocity);
        var own = swinger.PointMass(body, hit.Point, direction);
        var behind = MathF.Min(swinger.MassBehindHeld(body, hit.Point, direction, speed), WeaponDesign.MassThroughFlex(weapon.Kind))
            * HeldShare(swinger, contactVelocity, struckVelocity, direction);
        var striker = own + behind;
        var struckMass = victim.ArticulatedMass(struck, hit.Point, direction, speed);
        var reduced = 1f / ((1f / MathF.Max(1e-3f, striker)) + (1f / MathF.Max(1e-3f, struckMass)));
        var impulse = (1f + VoxelContact.Restitution) * speed * reduced;

        var extra = direction * MathF.Max(0f, impulse - MathF.Abs(Vector3.Dot(hit.ImpulseOnB, hit.Normal)));
        var headBlow = HeadBlow.At(_world.GetState(struck).Position, hit.Point, extra, speed);
        victim.SpreadImpulse(struck, hit.Point, extra, struckMass);

        // 反作用: 武器は自分の質量の分を当たった点に受け（先を打てば回る）、残りは握った腕から体へ。
        var onWeapon = -extra * (own / striker);
        _world.ApplyLinearImpulse(body, onWeapon);
        _world.ApplyAngularImpulse(body, Vector3.Cross(hit.Point - _world.GetState(body).Position, onWeapon));
        swinger.SpreadImpulse(swinger.ForearmId(hand), hit.Point, -extra * (behind / striker), behind);
        if (struck == victim.Parts.Head)
        {
            victim.TwistHead(contactTwist + headBlow);
        }

        return MathF.Max(impulse, hit.ImpulseOnB.Length());
    }

    /// <summary>
    /// 握った武器の打撃が、皮膚の上から体の中を押す 1 発（拳・肘・蹴りと同じ <see cref="Fighter.TakePressure"/> へ渡す）。押さない当たりは null。
    /// エネルギーは、運んだ運動量 × 当たる速さ ÷ 2（ゆっくり押し当てた分は拳と同じ鋭さで除く）から、セルを壊すのに使った分を引いた残り。抜けた刃（止まらなかった当たり）は、
    /// 残りを自分が持って行くので押さない。面の広さは、接触が触れた面積（力 ÷ 圧力）を円にした半径: 細い刃は狭く、棒の腹は広い。武器の種類では分けない。
    /// </summary>
    private static PressingBlow? HeldPressure(VoxelPart part, VoxelContactResult hit, float delivered, Vector3 relative, float speed)
    {
        var energy = (0.5f * delivered * speed * PunchMechanics.Sharpness(speed)) - hit.EnergySpent;
        return hit.Stopped && energy > 0f && hit.Pressure > 0f && hit.Force > 0f
            ? new PressingBlow(part.Body.BodyId, hit.Point, relative, energy, MathF.Sqrt(hit.Force / (hit.Pressure * MathF.PI)))
            : null;
    }
}
