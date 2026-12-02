using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing;

public sealed partial class BoxingGame
{
    private static readonly Fix LiteRestitution = Fix.FromSingle(VoxelContact.Restitution);

    private bool ResolveLiteContact(LiteCandidate candidate)
    {
        var (actor, target, sweep, contact, _, occupied, targetSlice) = candidate;
        var a = actor.Shape.Body;
        var b = target.Shape.Body;
        if ((contact.Time.Raw == 0 && _litePreviousContacts.Contains(candidate.Pair))
            || !actor.Shape.IsCurrent || !target.Shape.IsCurrent)
        {
            return false;
        }

        var fist = actor.Attack == LiteAttack.Fist;
        if (fist && _hitCooldown.GetValueOrDefault((actor.Fighter!, actor.Hand)) > 0f)
        {
            return false;
        }

        var aNow = _world.GetState(a.BodyId);
        var bNow = _world.GetState(b.BodyId);
        var aBefore = PoseWithVelocity(actor.Shape.Before, aNow);
        var bBefore = PoseWithVelocity(target.Shape.Before, bNow);
        if (fist)
        {
            // Bepu already responded to the legacy sphere. Use the incoming velocity for damage.
            aBefore = PoseWithVelocity(aNow, actor.Shape.Before);
            bBefore = PoseWithVelocity(bNow, target.Shape.Before);
        }

        var profile = LiteProfileOf(a);
        var first = 0;
        while (profile.Slices[first].Fronts[0].Material == 0)
        {
            first++;
        }

        var last = profile.Slices.Count - 1;
        while (profile.Slices[last].Fronts[0].Material == 0)
        {
            last--;
        }

        var step = checked((int)_substepIndex);
        if (!TryMakeLiteImpact(step, aBefore, aNow, bBefore, bNow, b.GridCenterLocal, first, last, contact, out var impact))
        {
            return false;
        }

        var localVelocity = Float(impact.RelativeVelocity);
        var entry = Float(contact.Entry - (occupied?.Center ?? default));
        var half = Float(occupied?.Half ?? target.Shape.Half);
        var fromSurface = half - Vector3.Abs(entry);
        var slack = b.Grid.CellSize * 0.5f;
        var joinedAxis = -1;
        if (occupied.HasValue && LiteProfileOf(b) is { } targetProfile && targetProfile.IsSlabJoin(targetSlice, contact.Entry))
        {
            joinedAxis = targetProfile.Axis;
            fromSurface[joinedAxis] = float.PositiveInfinity;
        }

        if (!fist && contact.Time.Raw == 0 && fromSurface.X > slack.X && fromSurface.Y > slack.Y && fromSurface.Z > slack.Z)
        {
            return false;
        }

        var localNormal = EntryNormal(entry, half, localVelocity, joinedAxis);
        var approach = -Vector3.Dot(localVelocity, localNormal);
        if (approach <= 0.02f)
        {
            return false;
        }

        var time = fist ? 1f : contact.Time.ToSingle();
        var targetRotation = Quaternion.Slerp(target.Shape.Before.Orientation, target.Shape.After.Orientation, time);
        var sourceRotation = Quaternion.Slerp(actor.Shape.Before.Orientation, actor.Shape.After.Orientation, time);
        var point = target.Shape.ToWorld(contact.Entry, time);
        var direction = Vector3.Normalize(Vector3.Transform(localVelocity, targetRotation));
        var normal = Vector3.Transform(localNormal, targetRotation);
        var aLocal = Vector3.Transform(direction, Quaternion.Conjugate(sourceRotation));
        var sourceDirection = profile.DirectionFor(Fixed(aLocal));
        var slice = (impact.FirstSlice + impact.LastSlice) / 2;
        var front = profile.Slices[slice].Fronts[sourceDirection];
        if (front.Material == 0)
        {
            return false;
        }

        if (actor.Weapon is { } weapon && target.Weapon is { } other)
        {
            var hit = SolveLiteClash(candidate, weapon, other, impact, profile, slice, sourceDirection, point, direction, normal, approach);
            if (hit is null)
            {
                return false;
            }

            Clash(weapon, other, a, b, hit);
            return true;
        }

        var lengthwise = At(sweep.BeforeEnd - sweep.BeforeStart, sweep.AfterEnd - sweep.AfterStart, contact.Time);
        var width = fist ? Fix.FromSingle(2f * _tuning.GloveRadius) : front.Width;
        // Join the whole swept contact strip in its entry plane. A zero-length strip is a point blow.
        var centerFraction = new Fix((contact.FirstAlong.Raw + contact.LastAlong.Raw) / 2);
        var span = lengthwise * (contact.LastAlong - contact.FirstAlong);
        var lineCenter = contact.Entry;
        if (!fist)
        {
            var start = At(sweep.BeforeStart, sweep.AfterStart, contact.Time);
            var center = Float(start + lengthwise * centerFraction - contact.Entry);
            var localDirection = Vector3.Normalize(localVelocity);
            lineCenter += Fixed(center - localDirection * Vector3.Dot(center, localDirection));
        }

        var push = actor.Weapon is { } item && !actor.GripHand ? Drive(item)
            : actor.Attack == LiteAttack.Kick ? actor.Fighter!.DistalKickDrive(actor.Hand, a.BodyId) : Vector3.Zero;
        var drive = Vector3.Dot(push, direction);
        var band = new LiteCutBand(lineCenter - span * new Fix(Fix.Scale / 2), lineCenter + span * new Fix(Fix.Scale / 2),
            width, Fix.FromSingle(Math.Clamp(drive, 0f, short.MaxValue)), LiteRestitution);
        var cut = LiteCut.Resolve(b.Grid, impact, band);
        if (!cut.Stopped && cut.Events.Count == 0)
        {
            return false;
        }

        var victim = target.Fighter!;
        var part = target.Part!;
        var geometry = LiteProfileOf(b);
        var supports = LimbSupports(part);
        var limb = actor.Fighter?.Voxels?.PartOf(a.BodyId);
        var sourceSupports = actor.Weapon is { } held ? GripSupports(held, a, profile.Axis)
            : limb is not null ? LimbSupports(limb) : null;
        var chipSource = actor.Weapon is not null && !actor.GripHand;
        var share = supports.HasValue && (sourceSupports.HasValue || chipSource);
        var blunt = LiteBlunt.Resolve(b.Grid, LiteHealth.Empty, impact, band, cut, geometry, supports,
            supports.HasValue ? Stiffness(b, localVelocity, geometry.Axis) : null, b.BeamSlices, Fix.FromSingle(b.BeamTensileScale), share);
        var left = (cut.ResidualRaw - blunt.SpentRaw) / (share ? 2 : 1);
        var pressure = cut.Stop?.PushRaw ?? 0;
        var returned = cut.Stop?.ReturnForceRaw ?? 0;
        var contactLength = new Fix(int.Max(cut.Stop?.LineLength.Raw ?? 0, span.Length().Raw));
        var (chips, chipWork) = chipSource && contactLength.Raw > 0
            ? LiteWeaponClash.ChipFace(step, new LiteWeaponFace(a.BodyId, a.Grid, profile, slice, sourceDirection, contactLength, null, null), returned, left)
            : (Array.Empty<LiteDamageEvent>(), 0L);
        LiteBendFailure? sourceBend = null;
        if (sourceSupports is { } anchors && returned > 0 && left > chipWork)
        {
            // The cut can spend tangential motion. The load returning from a held face comes from normal closing motion.
            var normalSpeed = Fix.FromSingle(approach);
            var speed = impact.RelativeVelocity.Length();
            var bendForce = (long)((Int128)returned * int.Min(normalSpeed.Raw, speed.Raw) / speed.Raw);
            var mass = LiteEffectiveMass(aNow, bNow, point, normal);
            var normalEnergy = (Int128)mass.Raw * normalSpeed.Raw * normalSpeed.Raw / (2 * Fix.Scale);
            var bendDirection = Vector3.Transform(normal, Quaternion.Conjugate(sourceRotation));
            var load = profile.Slices[slice].AxialCenter;
            var stiffness = Stiffness(a, bendDirection, profile.Axis);
            sourceBend = LiteBend.Find(profile, load,
                bendForce, (long)Int128.Min(left - chipWork, normalEnergy), anchors,
                actor.Weapon is not null ? LiteBend.GripStiffness(stiffness, profile, load, anchors) : stiffness,
                a.BeamSlices, Fix.FromSingle(a.BeamTensileScale), Fixed(bendDirection));
        }
        var impulse = fist ? Vector3.Zero : direction * FromWide(cut.ImpulseRaw);
        if (!fist)
        {
            ApplyLiteImpulse(a, b, point, impulse);
        }

        var face = MaterialNear(b, point);
        List<RemovedVoxel> removedA = [];
        List<RemovedVoxel> sliced = [];
        List<RemovedVoxel> crushed = [];
        LiteDamage.Apply(a.Grid, a.BodyId, chips, removedA);
        LiteDamage.Apply(b.Grid, b.BodyId, cut.Events, sliced);
        LiteDamage.ApplyPersistent(b.Grid, b.BodyId, blunt.Events, crushed);
        if (sliced.Count + crushed.Count > 0)
        {
            b.UpdateMass();
        }

        var snapped = SnapLite(a, actor.Weapon is not null ? sourceBend : null, removedA.Count);
        var force = FromWide(returned);
        var response = new VoxelContactResult(true, a, b, removedA, sliced, point, normal, direction, 0f, force,
            FromWide(cut.SpentRaw - cut.DriveWorkRaw + blunt.SpentRaw + chipWork), cut.Stopped, snapped, null, impulse,
            CrushedB: crushed, FaceA: front.Material, FaceB: face, ApproachSpeed: approach,
            BentA: actor.Weapon is null ? sourceBend?.ToVoxelBreak() : null, BentB: blunt.Bend?.ToVoxelBreak(), PassedForce: FromWide(pressure));
        if (actor.Weapon is { } striker)
        {
            Cut(striker, a, victim, part, response);
        }
        else
        {
            var attacker = actor.Fighter!;
            if (actor.Attack == LiteAttack.Kick)
            {
                Kick(attacker, actor.Hand, victim, limb!, part, response);
            }
            else if (actor.Attack == LiteAttack.Elbow)
            {
                Elbow(attacker, actor.Hand, victim, limb!, part, response);
            }
            else
            {
                _recentCuts.Add(response);
                if (!Punch(attacker, actor.Hand, victim, part, response, default, legacyImpact: true))
                {
                    NoteContact(response);
                }

                Wound(a, null, victim, part, response);
            }
        }

        return true;
    }

    private VoxelContactResult? SolveLiteClash(LiteCandidate candidate, Weapon weapon, Weapon other, LiteImpact impact,
        LiteProfile profile, int slice, int sourceDirection, Vector3 point, Vector3 direction, Vector3 normal, float approach)
    {
        var a = candidate.Actor.Shape.Body;
        var b = candidate.Target.Shape.Body;
        var target = LiteProfileOf(b);
        var targetDirection = target.DirectionFor(default(FixVec3) - impact.RelativeVelocity);
        var targetSlice = candidate.TargetSlice;
        var faceA = profile.Slices[slice].Fronts[sourceDirection];
        var faceB = target.Slices[targetSlice].Fronts[targetDirection];
        if (faceB.Material == 0)
        {
            return null;
        }

        var width = new Fix(int.Min(faceA.Width.Raw, faceB.Width.Raw));
        var aSupports = GripSupports(weapon, a, profile.Axis);
        var bSupports = GripSupports(other, b, target.Axis);
        var aDirection = Vector3.Transform(normal, candidate.Actor.Shape.InverseAfter);
        var bDirection = Vector3.Transform(-normal, candidate.Target.Shape.InverseAfter);
        var contactA = new LiteWeaponFace(a.BodyId, a.Grid, profile, slice, sourceDirection, width, aSupports,
            aSupports is { } sa ? LiteBend.GripStiffness(Stiffness(a, aDirection, profile.Axis), profile, profile.Slices[slice].AxialCenter, sa) : null,
            Fixed(aDirection));
        var contactB = new LiteWeaponFace(b.BodyId, b.Grid, target, targetSlice, targetDirection, width, bSupports,
            bSupports is { } sb ? LiteBend.GripStiffness(Stiffness(b, bDirection, target.Axis), target, target.Slices[targetSlice].AxialCenter, sb) : null,
            Fixed(bDirection));
        // Resolve the normal component here. Weapon faces can slide past one another.
        var speed = Fix.FromSingle(approach);
        var mass = LiteEffectiveMass(_world.GetState(a.BodyId), _world.GetState(b.BodyId), point, normal);
        if (mass.Raw <= 0)
        {
            return null;
        }

        var result = LiteWeaponClash.Resolve(impact.Step, contactA, contactB, speed, mass);
        if (result.SharedForceRaw == 0)
        {
            return null;
        }

        var impulse = -normal * FromWide(Fix.MultiplyRaw(mass, speed + speed * LiteRestitution));
        ApplyLiteImpulse(a, b, point, impulse);
        List<RemovedVoxel> removedA = [];
        List<RemovedVoxel> removedB = [];
        LiteDamage.Apply(a.Grid, a.BodyId, result.Events.Where(e => e.BodyId == a.BodyId).ToArray(), removedA);
        LiteDamage.Apply(b.Grid, b.BodyId, result.Events.Where(e => e.BodyId == b.BodyId).ToArray(), removedB);
        var snappedA = SnapLite(a, result.BendA, removedA.Count);
        var snappedB = SnapLite(b, result.BendB, removedB.Count);
        var force = FromWide(result.SharedForceRaw);
        return new VoxelContactResult(true, a, b, removedA, removedB, point, normal, direction, 0f, force,
            FromWide(result.SpentRaw), true, snappedA, snappedB, impulse, FaceA: faceA.Material, FaceB: faceB.Material,
            ApproachSpeed: approach, PassedForce: force);

    }

    private static VoxelBody? SnapLite(VoxelBody body, LiteBendFailure? failure, int removed)
    {
        var piece = failure is { } bend ? body.SplitAt(bend.Axis, bend.GridLayer, bend.TakeHigh) : null;
        if (piece is null && removed > 0)
        {
            body.UpdateMass();
        }

        return piece;
    }

    private void ApplyLiteImpulse(VoxelBody a, VoxelBody b, Vector3 point, Vector3 impulse)
    {
        Apply(a, -impulse);
        Apply(b, impulse);

        void Apply(VoxelBody body, Vector3 signed)
        {
            if (!_world.IsKinematic(body.BodyId))
            {
                var pose = _world.GetState(body.BodyId);
                _world.ApplyLinearImpulse(body.BodyId, signed);
                _world.ApplyAngularImpulse(body.BodyId, Vector3.Cross(point - pose.Position, signed));
            }
        }
    }

    private LiteSupports? GripSupports(Weapon weapon, VoxelBody body, int axis)
    {
        if (Weapon.IsWorn(weapon.Kind) || body != weapon.Body || HolderOf(weapon) is not { } holder)
        {
            return null;
        }

        var side = HandOf(weapon);
        var center = body.GridCenterLocal;
        var grip = (holder.WieldedGrip(side) ?? Weapon.GripOf(weapon.Kind)) - center;
        var support = holder.SupportOf(side).HasValue ? holder.BladeSupportGripOf(side) : null;
        return new LiteSupports(Fix.FromSingle(grip[axis]), support is { } s ? Fix.FromSingle(grip[axis] + s.Offset[axis]) : null,
            KeepAnchor: true);
    }

    private static LiteSupports? LimbSupports(VoxelPart part)
    {
        if (part.Body.BeamAxis is not { } axis || part.FragmentOf is not null)
        {
            return null;
        }

        var half = Fix.FromSingle(part.Body.Grid.HalfExtents[axis]);
        return new LiteSupports(-half, half, part.DistalHigh);
    }

    private static Fix? Stiffness(VoxelBody body, Vector3 direction, int axis) =>
        VoxelBending.BeamStiffness(body.Grid, Vector3.Normalize(direction), axis, loadBearingOnly: body.BeamAxis.HasValue,
            includeFailureData: false) is { } value
            ? Fix.FromSingle(MathF.Min(short.MaxValue, value / 1_000f)) : null;

    private static Vector3 EntryNormal(Vector3 entry, Vector3 half, Vector3 velocity, int joinedAxis)
    {
        var signed = Vector3.Abs(entry) - half;
        if (joinedAxis >= 0)
        {
            signed[joinedAxis] = float.NegativeInfinity;
        }

        var axis = signed.X >= signed.Y && signed.X >= signed.Z ? 0 : signed.Y >= signed.Z ? 1 : 2;
        var side = entry[axis] == 0f ? -MathF.Sign(velocity[axis]) : MathF.Sign(entry[axis]);
        return Along(axis, side);
    }

    private static BodyState PoseWithVelocity(BodyState pose, BodyState velocity) =>
        pose with { LinearVelocity = velocity.LinearVelocity, AngularVelocity = velocity.AngularVelocity };

    private static float FromWide(long raw) => (float)(raw / ((double)Fix.Scale * Fix.Scale));
    private static FixVec3 At(FixVec3 from, FixVec3 to, Fix time) => from + (to - from) * time;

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

        var effective = LiteEffectiveMass(striker, target, point, velocity);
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

        static Vector3 VelocityAt(BodyState body, Vector3 point) =>
            body.LinearVelocity + Vector3.Cross(body.AngularVelocity, point - body.Position);
    }

    private Fix LiteEffectiveMass(BodyState a, BodyState b, Vector3 point, Vector3 direction)
    {
        var inverseMass = InverseMass(a) + InverseMass(b);
        return inverseMass > 0f ? Fix.FromSingle(1f / inverseMass) : default;

        float InverseMass(BodyState body)
        {
            if (_world.IsKinematic(body.Id))
            {
                return 0f;
            }

            var inertia = new BodyInertia(_world.GetMass(body.Id), _world.GetLocalInertiaDiagonal(body.Id));
            return 1f / PunchMechanics.BodyEffectiveMass(inertia, body.Orientation, point - body.Position, direction);
        }
    }
}
