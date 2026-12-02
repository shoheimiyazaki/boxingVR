using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>The new state of a target cell. A zero health value removes it.</summary>
public readonly record struct LiteDamageEvent(int Step, int BodyId, int CellIndex, int HealthRaw);

public static class LiteDamage
{
    /// <summary>Apply ordered cell removals using the same grid and debris path as other voxel contacts.</summary>
    public static void Apply(VoxelGrid grid, int bodyId, IReadOnlyList<LiteDamageEvent> events, ICollection<RemovedVoxel> removed)
    {
        Validate(grid, bodyId, events, removed, null);
        foreach (var damage in events)
        {
            grid.Break(damage.CellIndex, removed);
        }
    }

    /// <summary>Apply removals to the grid and return a new ledger for the partial health changes.</summary>
    public static LiteHealth Apply(VoxelGrid grid, int bodyId, IReadOnlyList<LiteDamageEvent> events, ICollection<RemovedVoxel> removed, LiteHealth health)
    {
        ArgumentNullException.ThrowIfNull(health);
        Validate(grid, bodyId, events, removed, health);
        foreach (var damage in events)
        {
            if (damage.HealthRaw == 0)
            {
                grid.Break(damage.CellIndex, removed);
            }

            health = health.Set(damage.CellIndex, damage.HealthRaw);
        }

        return health;
    }

    /// <summary>Apply health changes to a live grid so they follow cells through splits and shifts.</summary>
    public static void ApplyPersistent(VoxelGrid grid, int bodyId, IReadOnlyList<LiteDamageEvent> events, ICollection<RemovedVoxel> removed)
    {
        Validate(grid, bodyId, events, removed, LiteHealth.Empty);
        foreach (var damage in events)
        {
            if (damage.HealthRaw == 0)
            {
                grid.Break(damage.CellIndex, removed);
            }
            else
            {
                grid.SetFixedHealth(damage.CellIndex, damage.HealthRaw);
            }
        }
    }

    private static void Validate(VoxelGrid grid, int bodyId, IReadOnlyList<LiteDamageEvent> events,
        ICollection<RemovedVoxel> removed, LiteHealth? health)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(removed);
        var latest = health is null ? null : new Dictionary<int, int>();
        foreach (var damage in events)
        {
            if (damage.Step < 0 || damage.BodyId != bodyId || (uint)damage.CellIndex >= (uint)grid.CellCount || damage.HealthRaw < 0
                || (damage.HealthRaw > 0 && (health is null || damage.HealthRaw > Available(damage.CellIndex))))
            {
                throw new ArgumentException("Invalid Lite cell damage.", nameof(events));
            }

            if (latest is not null)
            {
                latest[damage.CellIndex] = damage.HealthRaw;
            }
        }

        int Available(int index) => latest!.TryGetValue(index, out var prior) ? prior : health!.At(grid, index);

    }
}
