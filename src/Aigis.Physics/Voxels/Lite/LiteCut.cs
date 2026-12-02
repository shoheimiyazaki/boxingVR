using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>Fixed-point contact line in the target's frame, with profile width in metres and closing drive in newtons.</summary>
public readonly record struct LiteCutBand(FixVec3 Start, FixVec3 End, Fix ContactWidth, Fix Drive, Fix Restitution);

public readonly record struct LiteStop(int CellIndex, Fix LineLength, long PushRaw, long HoldRaw)
{
    /// <summary>Force the stopped row can return to the striker, limited by the yield of that row.</summary>
    public long ReturnForceRaw => (long)Int128.Min(PushRaw, (Int128)HoldRaw * LiteMechanical.FlowMargin.Raw / Fix.Scale);
}

/// <summary>Energy in Q32.32 J, impulse magnitude in Q32.32 N·s. A negative exit speed means rebound.</summary>
public sealed record LiteCutResult(IReadOnlyList<LiteDamageEvent> Events, bool Stopped, Fix ExitSpeed, long ImpulseRaw,
    long KineticRaw, long DriveWorkRaw, long SpentRaw, long ResidualRaw, LiteStop? Stop = null);

/// <summary>Resolve a line contact from the fixed-point input without editing the grid.</summary>
public static class LiteCut
{
    private const long ScaleSquared = LiteMechanical.ScaleSquared;

    public static LiteCutResult Resolve(VoxelGrid grid, LiteImpact impact, LiteCutBand band)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(impact.EffectiveMass.Raw, nameof(impact));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(band.ContactWidth.Raw, nameof(band));
        ArgumentOutOfRangeException.ThrowIfNegative(band.Drive.Raw, nameof(band));
        if (band.Restitution.Raw is < 0 or > Fix.Scale)
        {
            throw new ArgumentOutOfRangeException(nameof(band), "Restitution must be between zero and one.");
        }

        var speed = impact.RelativeVelocity.Length();
        if (speed.Raw == 0)
        {
            return new LiteCutResult([], false, default, 0, 0, 0, 0, 0);
        }

        var half = grid.HalfExtents;
        var lattice = new LiteGridRay(new FixVec3(Fix.FromSingle(half.X), Fix.FromSingle(half.Y), Fix.FromSingle(half.Z)), grid.Dimensions);
        if (lattice.SmallestCell <= 0)
        {
            throw new ArgumentException("Grid cells must be representable in Q16.16.", nameof(grid));
        }

        var span = band.End - band.Start;
        var length = span.Length().Raw;
        if (length == 0)
        {
            length = lattice.SmallestCell;
        }
        var cells = Gather(grid, lattice, band.Start, span, impact.RelativeVelocity, speed, length);
        var strengths = new (long Pressure, int Give)[grid.Palette.Count];
        var events = new List<LiteDamageEvent>();
        var kinetic = LiteMechanical.Kinetic(impact.EffectiveMass.Raw, speed.Raw);
        var left = kinetic;
        var usedDrive = 0L;
        var spent = 0L;
        LiteStop? stop = null;

        foreach (var cell in cells)
        {
            var id = grid.MaterialAt(cell.Index);
            var (pressure, give) = strengths[id];
            if (give == 0)
            {
                var material = grid.Palette[id];
                pressure = LiteMechanical.Strength(material);
                give = LiteMechanical.Give(material);
                strengths[id] = (pressure, give);
            }

            // Each cell receives only the portion of the blade line that crosses it.
            var hold = LiteMechanical.Hold(pressure, band.ContactWidth.Raw, cell.Length);
            var drive = (long)((Int128)band.Drive.Raw * Fix.Scale * cell.Length / length);
            var cost = checked((long)((Int128)hold * cell.Distance / ScaleSquared));
            var work = long.Min(cost, (long)((Int128)drive * cell.Distance / ScaleSquared));
            if ((Int128)left * Fix.Scale <= ((Int128)hold - drive) * give || cost - work > left)
            {
                var push = (long)Int128.Min((Int128)LiteMechanical.Push(left, give) + drive, long.MaxValue);
                stop = new LiteStop(cell.Index, new Fix(cell.Length), push, hold);
                break;
            }

            left -= cost - work;
            usedDrive = checked(usedDrive + work);
            spent = checked(spent + cost);
            events.Add(new LiteDamageEvent(impact.Step, impact.PartId, cell.Index, 0));
        }

        events.Sort(static (a, b) => a.CellIndex.CompareTo(b.CellIndex));
        var remainderSpeed = left == kinetic ? speed
            : new Fix((int)Fix.IntegerSqrt((ulong)((Int128)left * 2 * Fix.Scale / impact.EffectiveMass.Raw)));
        var stopped = stop.HasValue;
        var exitSpeed = stopped ? -(remainderSpeed * band.Restitution) : remainderSpeed;
        var residual = stopped ? left - LiteMechanical.Kinetic(impact.EffectiveMass.Raw, exitSpeed.Raw) : 0;
        var impulse = impact.EffectiveMass.Raw * ((long)speed.Raw - exitSpeed.Raw);
        return new LiteCutResult(events.AsReadOnly(), stopped, exitSpeed, impulse, kinetic, usedDrive, spent, residual, stop);
    }

    private static List<Cell> Gather(VoxelGrid grid, LiteGridRay lattice, FixVec3 start, FixVec3 span, FixVec3 velocity, Fix speed, int length)
    {
        var lanes = (int)((length + (long)lattice.SmallestCell - 1) / lattice.SmallestCell);
        var locations = new Dictionary<int, int>();
        var cells = new List<Cell>();
        for (var lane = 0; lane < lanes; lane++)
        {
            var fraction = new Fix((int)((2L * lane + 1) * Fix.Scale / (2L * lanes)));
            var share = (int)((lane + 1L) * length / lanes - (long)lane * length / lanes);
            lattice.Trace(start + span * fraction, velocity, (index, entry, exit) =>
            {
                if (grid.MaterialAt(index) == 0)
                {
                    return;
                }

                var weightedDistance = (Int128)(exit - entry) * speed.Raw * share / Fix.Scale;
                if (locations.TryGetValue(index, out var at))
                {
                    var previous = cells[at];
                    cells[at] = new Cell(index, long.Min(entry, previous.Entry), previous.Length + share,
                        previous.WeightedDistance + weightedDistance);
                }
                else
                {
                    locations.Add(index, cells.Count);
                    cells.Add(new Cell(index, entry, share, weightedDistance));
                }
            });
        }

        cells.Sort(static (a, b) => a.Entry != b.Entry ? a.Entry.CompareTo(b.Entry) : a.Index.CompareTo(b.Index));
        return cells;
    }

    private readonly record struct Cell(int Index, long Entry, int Length, Int128 WeightedDistance)
    {
        public long Distance => (long)(WeightedDistance / Length);
    }
}
