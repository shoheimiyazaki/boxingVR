using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>The new state of a target cell. A zero health value removes it.</summary>
public readonly record struct LiteDamageEvent(int Step, int BodyId, int CellIndex, int HealthRaw);

public static class LiteDamage
{
    /// <summary>Apply ordered cell removals using the same grid and debris path as other voxel contacts.</summary>
    public static void Apply(VoxelGrid grid, int bodyId, IReadOnlyList<LiteDamageEvent> events, ICollection<RemovedVoxel> removed)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(removed);
        foreach (var damage in events)
        {
            if (damage.BodyId != bodyId || (uint)damage.CellIndex >= (uint)grid.CellCount || damage.HealthRaw != 0)
            {
                throw new ArgumentException("Invalid Lite cell removal.", nameof(events));
            }
        }

        foreach (var damage in events)
        {
            grid.Break(damage.CellIndex, removed);
        }
    }
}
