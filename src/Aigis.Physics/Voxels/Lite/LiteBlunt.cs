using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

public sealed record LiteBluntResult(IReadOnlyList<LiteDamageEvent> Events, LiteBendFailure? Bend, long SpentRaw);

/// <summary>Pressure under a held face and bending after a cut comes to rest.</summary>
public static class LiteBlunt
{
    public static LiteBluntResult Resolve(VoxelGrid grid, LiteHealth health, LiteImpact impact, LiteCutBand band, LiteCutResult cut,
        LiteProfile profile, LiteSupports? supports = null, Fix? stiffnessKiloNewtons = null,
        (int Low, int High)? bendLayers = null, Fix? tensileScale = null, bool shareBendEnergy = false)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(health);
        ArgumentNullException.ThrowIfNull(cut);
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.IsCurrent(grid))
        {
            throw new ArgumentException("Use a current profile of the contact grid.", nameof(profile));
        }

        if (cut.Stop is not { } stop || cut.ResidualRaw <= 0)
        {
            return new LiteBluntResult([], null, 0);
        }

        var half = Quantize(grid.HalfExtents.X, grid.HalfExtents.Y, grid.HalfExtents.Z);
        var lattice = new LiteGridRay(half, grid.Dimensions);
        var stopCenter = CellCenter(stop.CellIndex);
        var speed = impact.RelativeVelocity.Length();
        var direction = impact.RelativeVelocity / speed;
        var middle = band.Start + (band.End - band.Start) * new Fix(Fix.Scale / 2);
        var center = middle + direction * FixVec3.Dot(stopCenter - middle, direction);
        var force = stop.PushRaw;
        var cutCells = new HashSet<int>(cut.Events.Select(e => e.CellIndex));
        var width = band.ContactWidth.Raw;
        var length = int.Max(stop.LineLength.Raw, (band.End - band.Start).Length().Raw);
        var radius = (long)Fix.IntegerSqrt((ulong)width * (uint)length) / 2;
        var cellSize = lattice.SmallestCell;
        var size = grid.CellSize;
        var volume = (Int128)Fix.FromSingle(size.X).Raw * Fix.FromSingle(size.Y).Raw * Fix.FromSingle(size.Z).Raw;
        var materials = new long[grid.Palette.Count];
        var requests = new List<Request>();
        var totalWeight = 0L;
        for (var index = 0; index < grid.CellCount; index++)
        {
            var material = grid.MaterialAt(index);
            if (material == 0 || cutCells.Contains(index))
            {
                continue;
            }

            var offset = CellCenter(index) - center;
            var depth = FixVec3.Dot(offset, direction).Raw;
            if (depth < 0)
            {
                continue;
            }

            var radial = offset - direction * new Fix(depth);
            var expanded = radius + depth;
            var radialSquared = (Int128)Fix.MultiplyRaw(radial.X, radial.X) + Fix.MultiplyRaw(radial.Y, radial.Y) + Fix.MultiplyRaw(radial.Z, radial.Z);
            if (radialSquared > (Int128)expanded * expanded)
            {
                continue;
            }

            var weight = int.Max(1, Fix.Scale / (1 + depth / cellSize));
            totalWeight += weight;
            var area = (width + 2L * depth) * (Int128)(length + 2L * depth);
            var pressure = (Int128)force * Fix.Scale / area;
            var strength = materials[material];
            if (strength == 0)
            {
                strength = long.Max(1, LiteMechanical.Strength(grid.Palette[material]));
                materials[material] = strength;
            }

            if (pressure <= strength)
            {
                continue;
            }

            // The cone shares a finite energy budget, including cells that hold under their share.
            var energyPerHealth = (Int128)strength * volume / LiteMechanical.ScaleSquared;
            var demand = (pressure - strength) * volume / LiteMechanical.ScaleSquared;
            var remaining = health.At(grid, index);
            demand = Int128.Min(demand, Work(energyPerHealth, remaining));
            if (demand > 0 && energyPerHealth > 0)
            {
                requests.Add(new Request(index, remaining, demand, energyPerHealth, weight));
            }
        }

        var events = new List<LiteDamageEvent>();
        var spent = 0L;
        foreach (var request in requests)
        {
            var dose = Int128.Min(request.Demand, (Int128)cut.ResidualRaw * request.Weight / totalWeight);
            var loss = (int)Int128.Min(request.Health, dose * Fix.Scale / request.EnergyPerHealth);
            if (loss > 0)
            {
                spent = checked(spent + (long)Work(request.EnergyPerHealth, loss));
                events.Add(new LiteDamageEvent(impact.Step, impact.PartId, request.Index, request.Health - loss));
            }
        }

        LiteBendFailure? bend = null;
        if (supports is { } anchors)
        {
            var load = profile.Axis == 0 ? stopCenter.X : profile.Axis == 1 ? stopCenter.Y : stopCenter.Z;
            var transverse = profile.Axis == 0 ? direction with { X = default }
                : profile.Axis == 1 ? direction with { Y = default } : direction with { Z = default };
            var bendingForce = (long)((Int128)force * transverse.Length().Raw / Fix.Scale);
            var bendingEnergy = (cut.ResidualRaw - spent) / (shareBendEnergy ? 2 : 1);
            bend = LiteBend.Find(profile, load, bendingForce, bendingEnergy, anchors, stiffnessKiloNewtons, bendLayers, tensileScale);
        }

        return new LiteBluntResult(events.AsReadOnly(), bend, spent);

        FixVec3 CellCenter(int index)
        {
            var (x, y, z) = grid.Coordinates(index);
            var counts = grid.Dimensions;
            return new FixVec3(Mid(half.X, x, counts.X), Mid(half.Y, y, counts.Y), Mid(half.Z, z, counts.Z));
        }

        static Fix Mid(Fix extent, int i, int n) => new((int)((2L * i + 1 - n) * extent.Raw / n));
    }

    private static FixVec3 Quantize(float x, float y, float z) => new(Fix.FromSingle(x), Fix.FromSingle(y), Fix.FromSingle(z));

    private static Int128 Work(Int128 energyPerHealth, int health) => (energyPerHealth * health + Fix.Scale - 1) / Fix.Scale;

    private readonly record struct Request(int Index, int Health, Int128 Demand, Int128 EnergyPerHealth, int Weight);
}
