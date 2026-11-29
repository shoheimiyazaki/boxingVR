using System.Numerics;
using Aigis.Foundation.Voxels;
using ILGPU;
using ILGPU.Backends;
using ILGPU.Backends.EntryPoints;
using ILGPU.Backends.PTX;
using ILGPU.Runtime;

namespace GpuProbe;

/// <summary>回転 1 組の入力: 単位四元数・格子の点・平行移動。</summary>
internal struct Pair
{
    public float Qx, Qy, Qz, Qw, Vx, Vy, Vz, Tx, Ty, Tz;
}

/// <summary>格子の形（<see cref="VoxelGrid.HalfExtents"/>・<see cref="VoxelGrid.CellSize"/>・<see cref="VoxelGrid.Dimensions"/>）。</summary>
internal struct GridShape
{
    public float Hx, Hy, Hz, Cx, Cy, Cz;
    public int Dx, Dy, Dz;
}

/// <summary>1 組の出力: 回転した点と、3 つの引き方のセルの番号。</summary>
internal struct PairOut
{
    public float Px, Py, Pz;
    public int CellDivide, CellDouble, CellTable;
}

/// <summary>
/// ILGPU のカーネルで回転（.NET 10 の <see cref="Vector3.Transform(Vector3, Quaternion)"/> と同じ掛け算・足し算の順）と格子のセル引き
/// （<see cref="VoxelGrid.CellAt"/>）を行い、CPU とビット単位で比べる。セル引きは 3 通り:
/// (1) 割り算そのまま、(2) 倍精度で割って単精度に丸める（単精度の割り算と同じ値になる: 53 ≥ 2·24 + 2）、
/// (3) 割り算を使わない境目の表（CPU で「fl(s / c) ≥ k になる最小の s」を軸ごとに求め、比べるだけ。整数の比べなので装置に依らない）。
/// </summary>
internal static class Bits
{
    internal static void Kernel(Index1D i, ArrayView<Pair> pairs, ArrayView<PairOut> outs, GridShape g, ArrayView<float> bx, ArrayView<float> by, ArrayView<float> bz)
    {
        var p = pairs[i];
        float a = -p.Qx, b = -p.Qy, c = -p.Qz, d = p.Qw;
        var t0 = a + (d * p.Vx);
        var t1 = b - (c * p.Vx);
        var t2 = c + (b * p.Vx);
        var t3 = d - (a * p.Vx);
        t0 += c * p.Vy;
        t1 += d * p.Vy;
        t2 -= a * p.Vy;
        t3 -= b * p.Vy;
        t0 -= b * p.Vz;
        t1 += a * p.Vz;
        t2 += d * p.Vz;
        t3 -= c * p.Vz;
        var o0 = t0 * p.Qw;
        var o1 = t1 * p.Qw;
        var o2 = t2 * p.Qw;
        o0 += t3 * p.Qx;
        o1 -= t2 * p.Qx;
        o2 += t1 * p.Qx;
        o0 += t2 * p.Qy;
        o1 += t3 * p.Qy;
        o2 -= t0 * p.Qy;
        o0 -= t1 * p.Qz;
        o1 += t0 * p.Qz;
        o2 += t3 * p.Qz;
        o0 += p.Tx;
        o1 += p.Ty;
        o2 += p.Tz;

        var r = default(PairOut);
        r.Px = o0;
        r.Py = o1;
        r.Pz = o2;
        float sx = o0 + g.Hx, sy = o1 + g.Hy, sz = o2 + g.Hz;
        r.CellDivide = Cell(sx / g.Cx, sy / g.Cy, sz / g.Cz, g);
        r.CellDouble = Cell((float)(sx / (double)g.Cx), (float)(sy / (double)g.Cy), (float)(sz / (double)g.Cz), g);
        r.CellTable = sx >= 0f && sy >= 0f && sz >= 0f ? Index(Count(bx, sx), Count(by, sy), Count(bz, sz), g) : -1;
        outs[i] = r;
    }

    private static int Cell(float fx, float fy, float fz, GridShape g)
    {
        if (!(fx >= 0f && fy >= 0f && fz >= 0f))
        {
            return -1;
        }

        return Index((int)fx, (int)fy, (int)fz, g);
    }

    private static int Index(int x, int y, int z, GridShape g) =>
        x >= g.Dx || y >= g.Dy || z >= g.Dz ? -1 : x + (g.Dx * (y + (g.Dy * z)));

    /// <summary>境目のうち s 以下の数（= fl(s / c) の整数部。D 個を超えれば D）。二分探索。</summary>
    private static int Count(ArrayView<float> bounds, float s)
    {
        int lo = 0, hi = (int)bounds.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) >> 1;
            if (bounds[mid] <= s)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }

    /// <summary>軸の境目の表: k = 1..D について fl(s / c) ≥ k になる最小の単精度 s。</summary>
    public static float[] Bounds(float cell, int count)
    {
        var table = new float[count];
        for (var k = 1; k <= count; k++)
        {
            var s = k * cell;
            while (s / cell >= k)
            {
                s = MathF.BitDecrement(s);
            }

            while (!(s / cell >= k))
            {
                s = MathF.BitIncrement(s);
            }

            table[k - 1] = s;
        }

        return table;
    }

    public static void Run(int count, string? ptxPath)
    {
        var palette = new VoxelPalette([new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, default, default)]);
        var grids = new[]
        {
            ("torso 16.4 mm", new VoxelGrid(palette, new Vector3(0.1476f, 0.4182f, 0.1066f), (18, 51, 13), (_, _) => 0)),
            ("long blade 3.5 mm", new VoxelGrid(palette, new Vector3(0.532f, 0.098f, 0.01225f), (304, 56, 7), (_, _) => 0)),
        };

        Console.WriteLine($"# bit match, {count} pairs per set (rotation → cell), and {count} boundary points per grid (cell only)");
        Console.WriteLine("| accelerator | math mode | set | position mismatches | cell (divide) | cell (double) | cell (table) |");
        Console.WriteLine("|---|---|---|---|---|---|---|");
        foreach (var (mathMode, patch) in new[] { (MathMode.Default, false), (MathMode.Default, true), (MathMode.Fast, true) })
        {
            using var context = Context.Create(b => b.Default().Math(mathMode));
            foreach (var device in context.Devices.Where(d => d.AcceleratorType is AcceleratorType.Cuda or AcceleratorType.CPU))
            {
                using var accelerator = device.CreateAccelerator(context);
                if (patch && accelerator.AcceleratorType != AcceleratorType.Cuda)
                {
                    continue;
                }

                if (ptxPath is not null && accelerator.AcceleratorType == AcceleratorType.Cuda)
                {
                    var entry = EntryPointDescription.FromImplicitlyGroupedKernel(typeof(Bits).GetMethod(nameof(Kernel), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!);
                    var compiled = (PTXCompiledKernel)accelerator.GetBackend().Compile(entry, default);
                    File.WriteAllText($"{ptxPath}.{mathMode}.ptx", patch ? ExactPtx.Patch(compiled.PTXAssembly) : compiled.PTXAssembly);
                }

                var method = typeof(Bits).GetMethod(nameof(Kernel), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
                var launch = patch
                    ? ExactPtx.Load<Action<AcceleratorStream, Index1D, ArrayView<Pair>, ArrayView<PairOut>, GridShape, ArrayView<float>, ArrayView<float>, ArrayView<float>>>(accelerator, method)
                    : accelerator.LoadAutoGroupedKernel<Index1D, ArrayView<Pair>, ArrayView<PairOut>, GridShape, ArrayView<float>, ArrayView<float>, ArrayView<float>>(Kernel);
                void kernel(Index1D n, ArrayView<Pair> a, ArrayView<PairOut> o, GridShape g, ArrayView<float> x, ArrayView<float> y, ArrayView<float> z)
                {
                    launch(accelerator.DefaultStream, n, a, o, g, x, y, z);
                    accelerator.DefaultStream.Synchronize();
                }

                foreach (var (name, grid) in grids)
                {
                    foreach (var boundary in new[] { false, true })
                    {
                        var pairs = boundary ? BoundaryPoints(grid, count, 2) : RandomPairs(count, 1);
                        var shape = new GridShape
                        {
                            Hx = grid.HalfExtents.X, Hy = grid.HalfExtents.Y, Hz = grid.HalfExtents.Z,
                            Cx = grid.CellSize.X, Cy = grid.CellSize.Y, Cz = grid.CellSize.Z,
                            Dx = grid.Dimensions.X, Dy = grid.Dimensions.Y, Dz = grid.Dimensions.Z,
                        };
                        using var input = accelerator.Allocate1D(pairs);
                        using var output = accelerator.Allocate1D<PairOut>(pairs.Length);
                        using var bx = accelerator.Allocate1D(Bounds(shape.Cx, shape.Dx));
                        using var by = accelerator.Allocate1D(Bounds(shape.Cy, shape.Dy));
                        using var bz = accelerator.Allocate1D(Bounds(shape.Cz, shape.Dz));
                        kernel(pairs.Length, input.View, output.View, shape, bx.View, by.View, bz.View);
                        var got = output.GetAsArray1D();
                        int pos = 0, div = 0, dbl = 0, tab = 0, firstPos = -1;
                        for (var i = 0; i < pairs.Length; i++)
                        {
                            var p = pairs[i];
                            var expected = Vector3.Transform(new Vector3(p.Vx, p.Vy, p.Vz), new Quaternion(p.Qx, p.Qy, p.Qz, p.Qw)) + new Vector3(p.Tx, p.Ty, p.Tz);
                            var g = got[i];
                            if (BitConverter.SingleToInt32Bits(expected.X) != BitConverter.SingleToInt32Bits(g.Px)
                                || BitConverter.SingleToInt32Bits(expected.Y) != BitConverter.SingleToInt32Bits(g.Py)
                                || BitConverter.SingleToInt32Bits(expected.Z) != BitConverter.SingleToInt32Bits(g.Pz))
                            {
                                pos++;
                                firstPos = firstPos < 0 ? i : firstPos;
                            }

                            // セル引きは GPU が出した点で比べる（回転のずれと分けるため）。
                            var cell = grid.CellAt(new Vector3(g.Px, g.Py, g.Pz));
                            div += cell != g.CellDivide ? 1 : 0;
                            dbl += cell != g.CellDouble ? 1 : 0;
                            tab += cell != g.CellTable ? 1 : 0;
                        }

                        Console.WriteLine($"| {accelerator.AcceleratorType} ({accelerator.Name}) | {mathMode}{(patch ? ", PTX .rn" : "")} | {name}, {(boundary ? "boundary points" : "random rotations")} | {pos} | {div} | {dbl} | {tab} |");
                        if (firstPos >= 0 && patch)
                        {
                            var p = pairs[firstPos];
                            Console.WriteLine($"  first mismatch #{firstPos}: q=({p.Qx:R},{p.Qy:R},{p.Qz:R},{p.Qw:R}) v=({p.Vx:R},{p.Vy:R},{p.Vz:R})");
                        }
                    }
                }
            }
        }
    }

    private static Pair[] RandomPairs(int count, int seed)
    {
        var random = new Random(seed);
        float F(float range) => (float)((random.NextDouble() * 2.0) - 1.0) * range;
        var pairs = new Pair[count];
        for (var i = 0; i < count; i++)
        {
            var q = Quaternion.Normalize(new Quaternion(F(1f), F(1f), F(1f), F(1f)));
            pairs[i] = new Pair { Qx = q.X, Qy = q.Y, Qz = q.Z, Qw = q.W, Vx = F(0.5f), Vy = F(0.5f), Vz = F(0.5f), Tx = F(0.3f), Ty = F(0.3f), Tz = F(0.3f) };
        }

        return pairs;
    }

    /// <summary>セルの境目（s = v + H が k·c の前後 ±4 ULP）の点（四元数は単位、平行移動なしで点そのもの）。</summary>
    private static Pair[] BoundaryPoints(VoxelGrid grid, int count, int seed)
    {
        var random = new Random(seed);
        // セル引きが見るのは s = fl(v + H) なので、s を境目 k·c の前後 ±4 ULP（s の ULP）に置き、v = s − H が同じ s に戻る点だけを使う。
        float Near(float half, float cell, int dims)
        {
            while (true)
            {
                var s = random.Next(0, dims + 1) * cell;
                var steps = random.Next(-4, 5);
                for (var j = 0; j < Math.Abs(steps); j++)
                {
                    s = steps > 0 ? MathF.BitIncrement(s) : MathF.BitDecrement(s);
                }

                var v = s - half;
                if (v + half == s)
                {
                    return v;
                }
            }
        }

        var pairs = new Pair[count];
        for (var i = 0; i < count; i++)
        {
            pairs[i] = new Pair
            {
                Qw = 1f,
                Vx = Near(grid.HalfExtents.X, grid.CellSize.X, grid.Dimensions.X),
                Vy = Near(grid.HalfExtents.Y, grid.CellSize.Y, grid.Dimensions.Y),
                Vz = Near(grid.HalfExtents.Z, grid.CellSize.Z, grid.Dimensions.Z),
            };
        }

        return pairs;
    }
}
