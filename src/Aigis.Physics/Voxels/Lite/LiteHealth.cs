using System.Collections.Immutable;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels.Lite;

/// <summary>Sparse immutable Q16.16 cell health. Filled cells with no entry retain their palette toughness.</summary>
public sealed class LiteHealth
{
    public static LiteHealth Empty { get; } = new(ImmutableDictionary<int, int>.Empty);

    private readonly ImmutableDictionary<int, int> _wounds;

    private LiteHealth(ImmutableDictionary<int, int> wounds) => _wounds = wounds;

    public int At(VoxelGrid grid, int index)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var material = grid.MaterialAt(index);
        return material == 0 ? 0 : _wounds.TryGetValue(index, out var health) ? health
            : int.Max(1, Fix.FromSingle(grid.Palette[material].Toughness).Raw);
    }

    internal LiteHealth Set(int index, int health) => new(health == 0 ? _wounds.Remove(index) : _wounds.SetItem(index, health));
}
