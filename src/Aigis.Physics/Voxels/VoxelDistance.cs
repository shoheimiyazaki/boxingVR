using System.Numerics;
using System.Runtime.CompilerServices;
using Aigis.Foundation.Voxels;

namespace Aigis.Physics.Voxels;

/// <summary>
/// 2026-11-29（性能、結果を変えない）: 格子の空のセルから、いちばん近い埋まったセルまでのチェビシェフ距離（セルの数、255 で頭打ち）。
/// 接触の掃きが「この塊はしばらく何にも触れない」と言える下限に使う（<see cref="LowerDistance"/>）。
/// 形が変わるたびに作り直さない: 埋まったセルが減るだけの間（<see cref="VoxelGrid.GrowthVersion"/> が同じ間）は、古い形の距離は本当の距離以下の
/// ままなので、そのまま安全な下限として使える。空のセルが埋まったとき（戻す・押し込む）だけ作り直し、減って緩くなった分は、埋まったセルが
/// 1 割減ったら締め直す（どちらも答えは変わらない: 掃きは下限で飛ばすだけ）。
/// </summary>
public static class VoxelDistance
{
    /// <summary>The distance cap [cells] (a byte).</summary>
    private const int Cap = 255;

    private sealed record Field(int Growth, int Filled, byte[] Distance);

    private static readonly ConditionalWeakTable<VoxelGrid, StrongBox<Field?>> Fields = new();

    /// <summary>The distance field of <paramref name="grid"/> (cells in the grid's index order): a lower bound on the Chebyshev
    /// distance [cells] from each cell to the nearest filled cell (0 for a filled cell).</summary>
    public static byte[] Of(VoxelGrid grid)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var box = Fields.GetValue(grid, static _ => new StrongBox<Field?>(null));
        lock (box)
        {
            var filled = grid.FilledCount;
            if (box.Value is { } field && field.Growth == grid.GrowthVersion && filled * 10 >= field.Filled * 9)
            {
                return field.Distance;
            }

            StepProfile.Count(StepProfile.Counter.DistanceRebuildCells, grid.CellCount);
            var built = new Field(grid.GrowthVersion, filled, Build(grid));
            box.Value = built;
            return built.Distance;
        }
    }

    /// <summary>
    /// A lower bound [m] on how far the point <paramref name="local"/> (grid-local) is from every filled cell's box, from the field
    /// <paramref name="distance"/> (<see cref="Of"/>): a cell <c>d</c> cells away (Chebyshev) is apart by at least <c>d − 1</c> cells
    /// along some axis. 0 outside the grid (the caller bounds that part by the filled cells' box).
    /// </summary>
    public static float LowerDistance(VoxelGrid grid, byte[] distance, Vector3 local, float minCell)
    {
        var cell = grid.CellAt(local);
        if (cell < 0)
        {
            return 0f;
        }

        var d = distance[cell];
        return d >= 2 ? (d - 1) * minCell : 0f;
    }

    /// <summary>The exact chessboard distance transform (two raster passes over the 26 neighbours), capped at <see cref="Cap"/>.</summary>
    private static byte[] Build(VoxelGrid grid)
    {
        var (nx, ny, nz) = grid.Dimensions;
        var d = new byte[grid.CellCount];
        for (var i = 0; i < d.Length; i++)
        {
            d[i] = grid.MaterialAt(i) != 0 ? (byte)0 : (byte)Cap;
        }

        // Forward: the 13 neighbours that come earlier in index order; backward: the 13 that come later.
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                for (var x = 0; x < nx; x++)
                {
                    var i = x + (nx * (y + (ny * z)));
                    int best = d[i];
                    if (best == 0)
                    {
                        continue;
                    }

                    for (var dz = -1; dz <= 0; dz++)
                    {
                        for (var dy = -1; dy <= 1; dy++)
                        {
                            for (var dx = -1; dx <= 1; dx++)
                            {
                                if (dz == 0 && (dy > 0 || (dy == 0 && dx >= 0)))
                                {
                                    continue;
                                }

                                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                                if ((uint)ax >= (uint)nx || (uint)ay >= (uint)ny || (uint)az >= (uint)nz)
                                {
                                    continue;
                                }

                                best = Math.Min(best, d[ax + (nx * (ay + (ny * az)))] + 1);
                            }
                        }
                    }

                    d[i] = (byte)Math.Min(best, Cap);
                }
            }
        }

        for (var z = nz - 1; z >= 0; z--)
        {
            for (var y = ny - 1; y >= 0; y--)
            {
                for (var x = nx - 1; x >= 0; x--)
                {
                    var i = x + (nx * (y + (ny * z)));
                    int best = d[i];
                    if (best == 0)
                    {
                        continue;
                    }

                    for (var dz = 0; dz <= 1; dz++)
                    {
                        for (var dy = -1; dy <= 1; dy++)
                        {
                            for (var dx = -1; dx <= 1; dx++)
                            {
                                if (dz == 0 && (dy < 0 || (dy == 0 && dx <= 0)))
                                {
                                    continue;
                                }

                                var (ax, ay, az) = (x + dx, y + dy, z + dz);
                                if ((uint)ax >= (uint)nx || (uint)ay >= (uint)ny || (uint)az >= (uint)nz)
                                {
                                    continue;
                                }

                                best = Math.Min(best, d[ax + (nx * (ay + (ny * az)))] + 1);
                            }
                        }
                    }

                    d[i] = (byte)Math.Min(best, Cap);
                }
            }
        }

        return d;
    }
}
