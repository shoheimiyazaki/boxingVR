using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>One contacted cross-section, with the closing direction in the object's transverse profile.</summary>
public readonly record struct LiteWeaponFace(int BodyId, VoxelGrid Grid, LiteProfile Profile, int Slice, int Direction,
    Fix ContactLength, LiteSupports? Supports, Fix? StiffnessKiloNewtons, FixVec3? PushDirection = null);

public sealed record LiteWeaponClashResult(IReadOnlyList<LiteDamageEvent> Events, LiteBendFailure? BendA, LiteBendFailure? BendB,
    long KineticRaw, long SharedForceRaw, long SpentRaw);

public static class LiteWeaponClash
{
    /// <summary>Test whether a held contact can chip the striking face with the energy still available.</summary>
    public static (IReadOnlyList<LiteDamageEvent> Events, long SpentRaw) ChipFace(int step, LiteWeaponFace face, long pushRaw, long energyRaw)
    {
        if (pushRaw <= 0 || energyRaw <= 0)
        {
            return ([], 0);
        }

        var surface = Contact(face);
        var force = (long)Int128.Min(pushRaw, (Int128)surface.Hold * LiteMechanical.FlowMargin.Raw / Fix.Scale);
        var cost = ChipCost(face, surface.Hold, force);
        return cost <= 0 || cost > energyRaw ? ([], 0)
            : ([.. face.Profile.FrontCells(face.Slice, face.Direction, surface.Front, new HashSet<int>())
                .Order().Select(i => new LiteDamageEvent(step, face.BodyId, i, 0))], cost);
    }

    /// <summary>Both faces see one force, with the same material flow margin as the Full contact.</summary>
    public static LiteWeaponClashResult Resolve(int step, LiteWeaponFace a, LiteWeaponFace b, Fix speed, Fix effectiveMass)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfNegative(speed.Raw, nameof(speed));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(effectiveMass.Raw, nameof(effectiveMass));
        if (a.BodyId == b.BodyId)
        {
            throw new ArgumentException("A clash needs two different bodies.", nameof(b));
        }

        var first = Contact(a);
        var second = Contact(b);
        var energy = LiteMechanical.Kinetic(effectiveMass.Raw, speed.Raw);
        if (first.Hold == 0 || second.Hold == 0 || energy == 0)
        {
            return new LiteWeaponClashResult([], null, null, energy, 0, 0);
        }

        var force = SharedForce(first, second, energy);
        var spent = 0L;
        var events = new List<LiteDamageEvent>();
        var removedA = new HashSet<int>();
        var removedB = new HashSet<int>();
        while (first.Hold > 0 && second.Hold > 0 && spent < energy)
        {
            var left = energy - spent;
            var pressing = long.Min(force, SharedForce(first, second, left));
            var chipA = ChipCost(a, first.Hold, pressing);
            var chipB = ChipCost(b, second.Hold, pressing);
            var total = (Int128)chipA + chipB;
            if (total == 0 || total > left)
            {
                break;
            }

            // If the first row chips, only its newly exposed face can receive the remaining work.
            if (chipA > 0) { first = Chip(a, first.Front, removedA); }
            if (chipB > 0) { second = Chip(b, second.Front, removedB); }
            spent += (long)total;
        }

        events.Sort(static (x, y) => x.BodyId != y.BodyId ? x.BodyId.CompareTo(y.BodyId) : x.CellIndex.CompareTo(y.CellIndex));
        var beamEnergy = energy - spent;
        if (a.Supports.HasValue && b.Supports.HasValue)
        {
            beamEnergy /= 2;
        }

        return new LiteWeaponClashResult(events.AsReadOnly(), Bend(a), Bend(b), energy, force, spent);

        Surface Chip(LiteWeaponFace face, LiteFront front, HashSet<int> removed)
        {
            foreach (var cell in face.Profile.FrontCells(face.Slice, face.Direction, front, removed))
            {
                removed.Add(cell);
                events.Add(new LiteDamageEvent(step, face.BodyId, cell, 0));
            }

            return Contact(face, face.Profile.FrontWithout(face.Slice, face.Direction, removed));
        }

        LiteBendFailure? Bend(LiteWeaponFace face) => face.Supports is { } support
            ? LiteBend.Find(face.Profile, face.Profile.Slices[face.Slice].AxialCenter, force, beamEnergy, support, face.StiffnessKiloNewtons,
                pushDirection: face.PushDirection) : null;
    }

    private static Surface Contact(LiteWeaponFace face)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(face.BodyId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(face.ContactLength.Raw, nameof(face));
        ArgumentNullException.ThrowIfNull(face.Grid);
        ArgumentNullException.ThrowIfNull(face.Profile);
        if (!face.Profile.IsCurrent(face.Grid))
        {
            throw new ArgumentException("Use a current profile of the contact grid.", nameof(face));
        }

        return Contact(face, face.Profile.Slices[face.Slice].Fronts[face.Direction]);
    }

    private static Surface Contact(LiteWeaponFace face, LiteFront front) => front.Material == 0 ? default
        : new Surface(front, LiteMechanical.Hold(LiteMechanical.Strength(face.Grid.Palette[front.Material]),
            front.Width.Raw, face.ContactLength.Raw), LiteMechanical.Give(face.Grid.Palette[front.Material]));

    private static long SharedForce(Surface first, Surface second, long energy) =>
        (long)Int128.Min(LiteMechanical.Push(energy, checked(first.Give + second.Give)),
            (Int128)long.Min(first.Hold, second.Hold) * LiteMechanical.FlowMargin.Raw / Fix.Scale);

    private static long ChipCost(LiteWeaponFace face, long hold, long force) => force <= hold ? 0
        : long.Max(1, checked((long)((Int128)hold * (2L * face.Profile.FrontDepth(face.Direction).Raw) / Fix.Scale)));

    private readonly record struct Surface(LiteFront Front, long Hold, int Give);
}
