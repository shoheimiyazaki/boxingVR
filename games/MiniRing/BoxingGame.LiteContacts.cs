using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Weapons;

namespace MiniRing;

public sealed partial class BoxingGame
{
    /// <summary>Full の武器の自己接触の条件を、毎歩の Lite 掃引で使う読み取り専用の判定。</summary>
    internal bool LiteWeaponCanTarget(Weapon weapon, Fighter fighter, VoxelBody target)
    {
        var holds = HolderOf(weapon) == fighter;
        var deadHand = fighter.DeadHandOn(weapon.Body.BodyId);
        return (!holds && deadHand is null)
            || (WeaponsHitHolder && !Weapon.IsWorn(weapon.Kind) && deadHand?.Hand != target.BodyId
                && (!holds || (!IsGripping(fighter, target.BodyId) && !_spawnGrace.ContainsKey(weapon)
                    && !_spawnOverlaps.Contains((weapon, target)))));
    }

    /// <summary>Quantize the pre-contact motion of two rigid bodies for the Lite solver.</summary>
    internal bool TryMakeLiteImpact(int step, BodyState strikerBefore, BodyState strikerAfter, BodyState targetBefore, BodyState targetAfter,
        Vector3 targetGridCenter, int firstSlice, int lastSlice, LiteContact contact, out LiteImpact impact)
    {
        impact = default;
        var t = contact.Time.ToSingle();
        var striker = AtContact(strikerBefore, strikerAfter);
        var target = AtContact(targetBefore, targetAfter);
        var entry = new Vector3(contact.Entry.X.ToSingle(), contact.Entry.Y.ToSingle(), contact.Entry.Z.ToSingle());
        var point = target.Position + Vector3.Transform(entry + targetGridCenter, target.Orientation);
        var velocity = VelocityAt(striker, point) - VelocityAt(target, point);
        var local = Vector3.Transform(velocity, Quaternion.Conjugate(target.Orientation));
        var fixedVelocity = new FixVec3(Fix.FromSingle(local.X), Fix.FromSingle(local.Y), Fix.FromSingle(local.Z));
        if (fixedVelocity == default)
        {
            return false;
        }

        var inverseMass = InverseMass(striker) + InverseMass(target);
        var effective = inverseMass > 0f ? Fix.FromSingle(1f / inverseMass) : default;
        if (effective.Raw <= 0)
        {
            return false;
        }

        impact = LiteImpact.FromContact(step, striker.Id, target.Id, firstSlice, lastSlice, contact, fixedVelocity, effective);
        return true;

        // The pre-step velocities represent the motion before the contact response.
        BodyState AtContact(BodyState before, BodyState after) => before with
        {
            Position = Vector3.Lerp(before.Position, after.Position, t),
            Orientation = Quaternion.Slerp(before.Orientation, after.Orientation, t),
        };

        float InverseMass(BodyState body)
        {
            if (_world.IsKinematic(body.Id))
            {
                return 0f;
            }

            var inertia = new BodyInertia(_world.GetMass(body.Id), _world.GetLocalInertiaDiagonal(body.Id));
            return 1f / PunchMechanics.BodyEffectiveMass(inertia, body.Orientation, point - body.Position, velocity);
        }

        static Vector3 VelocityAt(BodyState body, Vector3 point) =>
            body.LinearVelocity + Vector3.Cross(body.AngularVelocity, point - body.Position);
    }
}
