using MiniRing.Characters;

namespace MiniRing.Diagnostics;

/// <summary>物理の体を変更せず、その時点の測定値を集める。</summary>
public static class BodySheet
{
    public sealed record Part(int BodyId, string Kind, float MassKg);
    public sealed record Material(string Name, int Cells);
    public sealed record Body(float HeightMeters, float MassKg, float ArmLengthMeters, float LegLengthMeters,
        float MuscleSectionRatio, IReadOnlyList<Part> Parts);
    public sealed record RegionMeasurement(MuscleRegion Region, float OxygenFraction, float OxygenCapacityJoules,
        float DeliveryWatts, float VesselCapacityWatts, OxygenLimit Limit);
    public sealed record Circulation(float HeartFunction, float LungFunction, float HeartCapacityWatts, float LungCapacityWatts,
        float BloodOxygenFraction, float BloodCapacityJoules, float HeartRateBpmVisualOnly, float Pallor, float Cyanosis, float Winded,
        IReadOnlyList<RegionMeasurement> Regions);
    public sealed record Measurement(Body Body, Circulation Circulation, IReadOnlyList<Material> Materials);

    public static Measurement Read(Fighter fighter)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        var voxels = fighter.Voxels;
        var parts = fighter.AllParts.Select(id => new Part(id,
            voxels?.Parts.FirstOrDefault(p => p.Body.BodyId == id)?.Kind.ToString() ?? "unknown", fighter.PartMass(id))).ToArray();
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (voxels is not null)
        {
            foreach (var part in voxels.Parts)
            {
                var grid = part.Body.Grid;
                foreach (var material in grid.Materials.Span)
                {
                    if (material == 0) { continue; }
                    var name = grid.Palette[material].Name;
                    counts[name] = counts.GetValueOrDefault(name) + 1;
                }
            }
        }
        var regions = Enum.GetValues<MuscleRegion>().Select(region => new RegionMeasurement(region, fighter.OxygenOf(region),
            fighter.OxygenCapacityOf(region), fighter.DeliveryOf(region), fighter.VesselCapacityOf(region), fighter.LimitOf(region))).ToArray();
        return new Measurement(
            new Body(BodySizing.PhysicalHeightMeters(fighter.Tuning.Build), fighter.TotalMass, fighter.ArmReach, fighter.LegLength,
                fighter.Tuning.Build.SectionRatio, parts),
            new Circulation(fighter.HeartFunction, fighter.LungFunction, fighter.HeartCapacity, fighter.LungCapacity,
                fighter.BloodOxygen, fighter.BloodOxygenCapacity, fighter.HeartRate, fighter.Pallor, fighter.Cyanosis, fighter.Winded, regions),
            counts.Select(c => new Material(c.Key, c.Value)).ToArray());
    }
}
