using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;

namespace MiniRing.Arena;

internal static partial class BladeCutLab
{
    internal static Row RunLite(Case c, bool withBlunt = false)
    {
        if (c.Mode != Mode.Free)
        {
            throw new ArgumentException("Lite study uses one finite-energy impact.", nameof(c));
        }

        var stage = Prepare(c, model: VoxelModel.Full);
        using var game = stage.Game;
        var aim = stage.Aim;
        var weapon = stage.Weapon.Body;
        var world = game.World;
        var before = world.GetState(weapon.BodyId);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(stage.Omega), stage.RunUpAngle);
        var orientation = Quaternion.Concatenate(before.Orientation, turn);
        var position = aim.Point - Vector3.Transform(stage.StrikeLocal, orientation);
        var striker = before with
        {
            Position = position,
            Orientation = orientation,
            LinearVelocity = Vector3.Cross(stage.Omega, position - stage.Pivot),
        };
        var target = world.GetState(aim.PartBody);
        var strikerMass = EffectiveMass(world, weapon.BodyId, striker, aim.Point, aim.Heading);
        var targetMass = EffectiveMass(world, aim.PartBody, target, aim.Point, aim.Heading);
        var mass = 1f / (1f / strikerMass + 1f / targetMass);
        var grid = aim.PartVoxels.Grid;
        var profile = LiteProfile.Build(weapon.Grid, Fix.FromSingle(game.Tuning.VoxelSize), axis: 0);
        var strikeX = stage.StrikeLocal.X;
        var slice = Enumerable.Range(0, profile.Slices.Count).MinBy(i =>
            MathF.Abs(profile.Slices[i].AxialCenter.ToSingle() - strikeX));
        var driveLocal = Vector3.Transform(aim.Heading, Quaternion.Conjugate(orientation));
        var direction = (int)MathF.Round(MathF.Atan2(driveLocal.Z, driveLocal.Y) * (LiteProfile.DirectionCount / (2 * MathF.PI)));
        var width = profile.Slices[slice].Fronts[(direction + LiteProfile.DirectionCount) % LiteProfile.DirectionCount].Width;
        if (width.Raw <= 0)
        {
            throw new InvalidOperationException("The selected strike point has no voxel profile.");
        }

        var across = Vector3.Transform(aim.Across, Quaternion.Conjugate(target.Orientation));
        var (low, high) = ContactSpan(aim.LocalPoint, across, grid.HalfExtents, weapon.Grid.HalfExtents.X, strikeX);
        var normal = aim.LocalHeading;
        var near = aim.LocalPoint - normal * (Vector3.Dot(Vector3.Abs(normal), grid.HalfExtents) + Vector3.Dot(aim.LocalPoint, normal));
        var start = Quantize(near + low * across);
        var end = Quantize(near + high * across);
        var speed = Quantize(normal * c.Speed);
        var impact = new LiteImpact(0, weapon.BodyId, aim.PartBody, slice, slice, Quantize(near), speed, Fix.FromSingle(mass), default);
        var band = new LiteCutBand(start, end, width, Fix.FromSingle(c.Drive), Fix.FromSingle(VoxelContact.Restitution));
        var cut = LiteCut.Resolve(grid, impact, band);
        var victim = game.Cpu;
        var body = victim.Voxels!;
        var blunt = withBlunt && cut.Stopped ? ResolveBlunt() : null;
        List<RemovedVoxel> removed = [];
        LiteDamage.Apply(grid, aim.PartBody, cut.Events, removed);
        if (blunt is not null)
        {
            LiteDamage.Apply(grid, aim.PartBody, blunt.Events, removed, LiteHealth.Empty);
        }

        var broken = removed.Count == 0 ? null : body.BreakIfSevered(aim.PartBody);
        if (broken is null && blunt?.Bend is { } bend)
        {
            broken = body.BreakBent(aim.PartBody, bend.ToVoxelBreak());
        }

        if (broken is not null)
        {
            if (withBlunt)
            {
                game.BreakBone(victim, broken, 1f);
            }
            else
            {
                victim.Break(broken);
            }
        }

        if (blunt is not null && !victim.IsDead && body.DeathCause() is { } cause)
        {
            victim.Die(cause);
        }

        var bone = 0;
        var muscle = 0;
        var skin = 0;
        var organs = 0;
        var depth = 0f;
        foreach (var cell in removed)
        {
            var tissue = grid.Palette[cell.Material].Tissue;
            if (tissue == VoxelTissue.Bone) { bone++; }
            else if (tissue == VoxelTissue.Organ || cell.Material == BoxerAnatomy.Cord) { organs++; }
            else if (cell.Material is BoxerAnatomy.Muscle or BoxerAnatomy.Artery) { muscle++; }
            else { skin++; }

            depth = MathF.Max(depth, Vector3.Dot(cell.LocalCenter - aim.LocalPoint, normal) + aim.Entry + 0.5f * aim.Cell);
        }

        var exit = cut.ExitSpeed.ToSingle();
        return new Row(c, removed.Count > 0 || cut.Stopped, world.GetMass(weapon.BodyId), strikerMass, targetMass, c.Speed,
            ToSingle(cut.KineticRaw), KineticEnergy(world, weapon.BodyId, striker), mass * c.Speed,
            skin, muscle, bone, organs, 0, depth, aim.Thickness, broken is not null, broken?.Bent == true,
            broken?.Fragment is { } fragment && !victim.HangsByFlesh(fragment.Body.BodyId), victim.IsDead, cut.Stopped,
            exit / c.Speed, ToSingle(cut.SpentRaw - cut.DriveWorkRaw + (blunt?.SpentRaw ?? 0)), 0f, 0, body.PartOf(aim.PartBody)?.Kind.ToString() ?? "",
            SlabBone: aim.SlabBone, Cell: aim.Cell);

        LiteBluntResult ResolveBlunt()
        {
            var part = body.PartOf(aim.PartBody)!;
            var shape = LiteProfile.Build(grid, Fix.FromSingle(game.Tuning.VoxelSize), part.SeverAxis, boneOnly: true);
            LiteSupports? supports = null;
            Fix? stiffness = null;
            if (part.SeverAxis is { } axis)
            {
                var half = Fix.FromSingle(axis == 0 ? grid.HalfExtents.X : axis == 1 ? grid.HalfExtents.Y : grid.HalfExtents.Z);
                supports = new LiteSupports(-half, half, part.DistalHigh);
                var spring = VoxelBending.BeamStiffness(grid, normal, axis, loadBearingOnly: true);
                stiffness = spring is { } k ? Fix.FromSingle(k / 1_000f) : null;
            }

            return LiteBlunt.Resolve(grid, LiteHealth.Empty, impact, band, cut, shape, supports, stiffness);
        }
    }

    // Clip the active line through the aiming plane laterally to the bounds of both bodies.
    private static (float Low, float High) ContactSpan(Vector3 point, Vector3 along, Vector3 half, float weaponHalf, float strike)
    {
        var low = -weaponHalf - strike;
        var high = weaponHalf - strike;
        Clip(point.X, along.X, half.X);
        Clip(point.Y, along.Y, half.Y);
        Clip(point.Z, along.Z, half.Z);
        if (low > high)
        {
            throw new InvalidOperationException("The blade line misses the selected target.");
        }

        return (low, high);

        void Clip(float origin, float direction, float extent)
        {
            if (MathF.Abs(direction) > 1e-6f)
            {
                var a = (-extent - origin) / direction;
                var b = (extent - origin) / direction;
                low = MathF.Max(low, MathF.Min(a, b));
                high = MathF.Min(high, MathF.Max(a, b));
            }
        }
    }

    private static FixVec3 Quantize(Vector3 value) =>
        new(Fix.FromSingle(value.X), Fix.FromSingle(value.Y), Fix.FromSingle(value.Z));

    private static float ToSingle(long raw) => (float)(raw / ((double)Fix.Scale * Fix.Scale));
}
