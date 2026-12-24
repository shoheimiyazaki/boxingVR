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
        // 接触の組 1 つごとに聞かれるので、合っている間は lock を取らない（Field は作った後に変わらない。作り直すときだけ lock の中で確かめ直す）。
        if (Volatile.Read(ref box.Value) is { } ready && Fits(ready, grid))
        {
            return ready.Distance;
        }

        lock (box)
        {
            var filled = grid.FilledCount;
            if (box.Value is { } field && Fits(field, grid))
            {
                return field.Distance;
            }

            StepProfile.Count(StepProfile.Counter.DistanceRebuildCells, grid.CellCount);
            var cacheStart = StepProfile.Begin();
            var built = new Field(grid.GrowthVersion, filled, Build(grid));
            Volatile.Write(ref box.Value, built);
            StepProfile.End(StepProfile.Slot.CacheDistance, cacheStart);
            return built.Distance;
        }
    }

    /// <summary>Whether the field is still a safe and tight enough bound for the grid (nothing filled since, at most a tenth of the cells gone).</summary>
    private static bool Fits(Field field, VoxelGrid grid) => field.Growth == grid.GrowthVersion && grid.FilledCount * 10 >= field.Filled * 9;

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

    /// <summary>
    /// The exact chessboard distance transform (two raster passes over the 26 neighbours), capped at <see cref="Cap"/>. 2026-12-01（性能、結果を変えない）:
    /// 行ごとに、前の行・前の層の最小を SIMD でまとめて 1 行に畳み、行の中の左（右）隣だけを順に見る。値は <see cref="BuildReference"/> と同じ。
    /// </summary>
    internal static byte[] Build(VoxelGrid grid)
    {
        var (nx, ny, nz) = grid.Dimensions;
        var d = new byte[grid.CellCount];
        for (var i = 0; i < d.Length; i++)
        {
            d[i] = grid.MaterialAt(i) != 0 ? (byte)0 : (byte)Cap;
        }

        var near = new byte[nx];
        var spread = new byte[nx];
        Span<byte> Row(int y, int z) => d.AsSpan(nx * (y + (ny * z)), nx);

        // Forward: the neighbours that come earlier in index order (the rows of the layer before, and the row before), then the cell to the left.
        for (var z = 0; z < nz; z++)
        {
            for (var y = 0; y < ny; y++)
            {
                var any = false;
                near.AsSpan().Fill(Cap);
                if (z > 0)
                {
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        if ((uint)(y + dy) < (uint)ny)
                        {
                            MinInto(near, Row(y + dy, z - 1));
                            any = true;
                        }
                    }
                }

                if (y > 0)
                {
                    MinInto(near, Row(y - 1, z));
                    any = true;
                }

                var row = Row(y, z);
                if (any)
                {
                    Spread(near, spread);
                    MinInto(row, spread);
                }

                for (var x = 1; x < nx; x++)
                {
                    var left = Math.Min(row[x - 1] + 1, Cap);
                    if (left < row[x])
                    {
                        row[x] = (byte)left;
                    }
                }
            }
        }

        // Backward: the neighbours that come later in index order, and the cell to the right.
        for (var z = nz - 1; z >= 0; z--)
        {
            for (var y = ny - 1; y >= 0; y--)
            {
                var any = false;
                near.AsSpan().Fill(Cap);
                if (z < nz - 1)
                {
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        if ((uint)(y + dy) < (uint)ny)
                        {
                            MinInto(near, Row(y + dy, z + 1));
                            any = true;
                        }
                    }
                }

                if (y < ny - 1)
                {
                    MinInto(near, Row(y + 1, z));
                    any = true;
                }

                var row = Row(y, z);
                if (any)
                {
                    Spread(near, spread);
                    MinInto(row, spread);
                }

                for (var x = nx - 2; x >= 0; x--)
                {
                    var right = Math.Min(row[x + 1] + 1, Cap);
                    if (right < row[x])
                    {
                        row[x] = (byte)right;
                    }
                }
            }
        }

        return d;
    }

    /// <summary><c>a[i] = min(a[i], b[i])</c>.</summary>
    private static void MinInto(Span<byte> a, ReadOnlySpan<byte> b)
    {
        var i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; i <= a.Length - Vector<byte>.Count; i += Vector<byte>.Count)
            {
                Vector.Min(new Vector<byte>(a.Slice(i)), new Vector<byte>(b.Slice(i))).CopyTo(a.Slice(i));
            }
        }

        for (; i < a.Length; i++)
        {
            a[i] = Math.Min(a[i], b[i]);
        }
    }

    /// <summary><c>into[x] = min(near[x - 1], near[x], near[x + 1]) + 1</c> (capped; the ends have one neighbour fewer).</summary>
    private static void Spread(ReadOnlySpan<byte> near, Span<byte> into)
    {
        var n = near.Length;
        var cap = new Vector<byte>(Cap - 1);
        var x = 1;
        if (Vector.IsHardwareAccelerated)
        {
            for (; x + Vector<byte>.Count <= n - 1; x += Vector<byte>.Count)
            {
                var m = Vector.Min(Vector.Min(new Vector<byte>(near.Slice(x - 1)), new Vector<byte>(near.Slice(x))), new Vector<byte>(near.Slice(x + 1)));
                (Vector.Min(m, cap) + Vector<byte>.One).CopyTo(into.Slice(x));
            }
        }

        for (; x < n - 1; x++)
        {
            into[x] = (byte)(Math.Min(Math.Min(near[x - 1], near[x]), near[x + 1]) is var m2 && m2 < Cap ? m2 + 1 : Cap);
        }

        if (n == 1)
        {
            into[0] = (byte)(near[0] < Cap ? near[0] + 1 : Cap);
            return;
        }

        var first = Math.Min(near[0], near[1]);
        into[0] = (byte)(first < Cap ? first + 1 : Cap);
        var last = Math.Min(near[n - 1], near[n - 2]);
        into[n - 1] = (byte)(last < Cap ? last + 1 : Cap);
    }

    /// <summary>The first version of <see cref="Build"/> (a scalar loop over the 26 neighbours of every cell), kept to check <see cref="Build"/> against.</summary>
    public static byte[] BuildReference(VoxelGrid grid)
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
