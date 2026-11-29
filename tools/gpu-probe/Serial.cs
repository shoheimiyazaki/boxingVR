using System.Diagnostics;
using System.Numerics;
using ILGPU;
using ILGPU.Runtime;

namespace GpuProbe;

/// <summary>
/// 段 2 の形（1 歩の掃きを GPU の 1 回の送信で: (a) 標本ごとの重なり探しを並べて、(b) エネルギーの逐次の引き算を 1 スレッドで）の
/// 速さの見積もり。重い歩を模す: 刃のセル <c>cells</c> 個 × 標本 <c>samples</c> 個を、胴の格子（18 × 51 × 13、16.4 mm、7 割が埋まる）へ掃く。
/// 標本ごとに全セルを回して格子を引き（並べられる）、重なったセルを番号の順に、残りのエネルギーから材料の強さ × 体積を引いて壊す（逐次）。
/// 同じ C# のカーネルを (1) CPU で直接呼ぶ、(2) GPU の 1 スレッドで全部、(3) GPU の 1 群（256 スレッド）で (a) を並べ (b) を群の 0 番で、の 3 通りで回し、
/// 結果（残りのエネルギー・壊したセルの数・最後の格子の和）がビット単位で同じかと、1 歩の時間を比べる。
/// </summary>
internal static class Serial
{
    private const int Group = 256;

    /// <summary>格子の点（カーネルの中では System.Numerics の演算を使わない: .NET 10 の実装はハードウェアの組み込みで、ILGPU が読めない）。</summary>
    internal struct P3
    {
        public float X, Y, Z;
    }

    /// <summary>1 歩の形。</summary>
    internal struct Step
    {
        public int Samples, Cells, Dx, Dy, Dz;
        public float Hx, Hy, Hz, Cx, Cy, Cz, Energy, Cost;
        public float Qx0, Qy0, Qz0, Qw0, Tx0, Ty0, Tz0, Qx1, Qy1, Qz1, Qw1, Tx1, Ty1, Tz1;
    }

    /// <summary>1 スレッドで 1 歩の全部（CPU で直接呼ぶ道と、GPU の 1 スレッドの道が共有する）。</summary>
    internal static void Whole(Index1D unused, Step s, ArrayView<P3> cells, ArrayView<byte> grid, ArrayView<int> hits, ArrayView<float> result)
    {
        var left = s.Energy;
        var broken = 0;
        for (var k = 0; k < s.Samples && left > 0f; k++)
        {
            Pose(s, k, out var qx, out var qy, out var qz, out var qw, out var tx, out var ty, out var tz);
            for (var i = 0; i < s.Cells; i++)
            {
                hits[i] = Lookup(s, grid, cells[i], qx, qy, qz, qw, tx, ty, tz);
            }

            Subtract(s, grid, hits, ref left, ref broken);
        }

        result[0] = left;
        result[1] = broken;
    }

    /// <summary>1 群: (a) 全セルの回転と格子引きを 256 スレッドで、(b) 引き算を 0 番のスレッドで。標本の間は群の障壁。</summary>
    internal static void Grouped(ArrayView<P3> cells, ArrayView<byte> grid, ArrayView<int> hits, ArrayView<float> result, Step s)
    {
        var tid = ILGPU.Group.IdxX;
        var left = s.Energy;
        var broken = 0;
        for (var k = 0; k < s.Samples; k++)
        {
            Pose(s, k, out var qx, out var qy, out var qz, out var qw, out var tx, out var ty, out var tz);
            for (var i = tid; i < s.Cells; i += Group)
            {
                hits[i] = Lookup(s, grid, cells[i], qx, qy, qz, qw, tx, ty, tz);
            }

            ILGPU.Group.Barrier();
            if (tid == 0 && left > 0f)
            {
                Subtract(s, grid, hits, ref left, ref broken);
                result[0] = left;
                result[1] = broken;
            }

            ILGPU.Group.Barrier();
            left = result[0];
            if (!(left > 0f))
            {
                break;
            }
        }
    }

    /// <summary>
    /// 1 群で、重なりを順を保って詰めてから（各スレッドが続きの塊を受け持ち、数を共有メモリで足し合わせる）、0 番が詰めた分だけを引く。
    /// 埋まったセルに当たった分だけが逐次の仕事になる。
    /// </summary>
    internal static void Compacted(ArrayView<P3> cells, ArrayView<byte> grid, ArrayView<int> hits, ArrayView<float> result, Step s)
    {
        var tid = ILGPU.Group.IdxX;
        var counts = SharedMemory.Allocate<int>(Group);
        var total = SharedMemory.Allocate<int>(1);
        var chunk = (s.Cells + Group - 1) / Group;
        var from = Math.Min(s.Cells, tid * chunk);
        var to = Math.Min(s.Cells, from + chunk);
        var left = s.Energy;
        var broken = 0;
        var scratch = hits.SubView(s.Cells, s.Cells);
        for (var k = 0; k < s.Samples; k++)
        {
            Pose(s, k, out var qx, out var qy, out var qz, out var qw, out var tx, out var ty, out var tz);
            var n = 0;
            for (var i = from; i < to; i++)
            {
                var c = Lookup(s, grid, cells[i], qx, qy, qz, qw, tx, ty, tz);
                scratch[i] = c;
                n += c >= 0 ? 1 : 0;
            }

            counts[tid] = n;
            ILGPU.Group.Barrier();
            if (tid == 0)
            {
                var sum = 0;
                for (var j = 0; j < Group; j++)
                {
                    var c = counts[j];
                    counts[j] = sum;
                    sum += c;
                }

                total[0] = sum;
            }

            ILGPU.Group.Barrier();
            var at = counts[tid];
            for (var i = from; i < to; i++)
            {
                if (scratch[i] >= 0)
                {
                    hits[at++] = scratch[i];
                }
            }

            ILGPU.Group.Barrier();
            if (tid == 0 && left > 0f)
            {
                for (var i = 0; i < total[0] && left > 0f; i++)
                {
                    var c = hits[i];
                    if (grid[c] != 0)
                    {
                        left -= s.Cost * grid[c];
                        grid[c] = 0;
                        broken++;
                    }
                }

                result[0] = left;
                result[1] = broken;
            }

            ILGPU.Group.Barrier();
            left = result[0];
            if (!(left > 0f))
            {
                break;
            }
        }
    }

    private static void Subtract(Step s, ArrayView<byte> grid, ArrayView<int> hits, ref float left, ref int broken)
    {
        for (var i = 0; i < s.Cells && left > 0f; i++)
        {
            var c = hits[i];
            if (c >= 0 && grid[c] != 0)
            {
                left -= s.Cost * grid[c];
                grid[c] = 0;
                broken++;
            }
        }
    }

    private static void Pose(Step s, int k, out float qx, out float qy, out float qz, out float qw, out float tx, out float ty, out float tz)
    {
        var f = (k + 1) / (float)s.Samples;
        var g = 1f - f;
        qx = (s.Qx0 * g) + (s.Qx1 * f);
        qy = (s.Qy0 * g) + (s.Qy1 * f);
        qz = (s.Qz0 * g) + (s.Qz1 * f);
        qw = (s.Qw0 * g) + (s.Qw1 * f);
        var inv = 1f / MathF.Sqrt((qx * qx) + (qy * qy) + (qz * qz) + (qw * qw));
        qx *= inv;
        qy *= inv;
        qz *= inv;
        qw *= inv;
        tx = (s.Tx0 * g) + (s.Tx1 * f);
        ty = (s.Ty0 * g) + (s.Ty1 * f);
        tz = (s.Tz0 * g) + (s.Tz1 * f);
    }

    private static int Lookup(Step s, ArrayView<byte> grid, P3 v, float qx, float qy, float qz, float qw, float tx, float ty, float tz)
    {
        float a = -qx, b = -qy, c = -qz, d = qw;
        var t0 = a + (d * v.X);
        var t1 = b - (c * v.X);
        var t2 = c + (b * v.X);
        var t3 = d - (a * v.X);
        t0 += c * v.Y;
        t1 += d * v.Y;
        t2 -= a * v.Y;
        t3 -= b * v.Y;
        t0 -= b * v.Z;
        t1 += a * v.Z;
        t2 += d * v.Z;
        t3 -= c * v.Z;
        var o0 = t0 * qw;
        var o1 = t1 * qw;
        var o2 = t2 * qw;
        o0 += t3 * qx;
        o1 -= t2 * qx;
        o2 += t1 * qx;
        o0 += t2 * qy;
        o1 += t3 * qy;
        o2 -= t0 * qy;
        o0 -= t1 * qz;
        o1 += t0 * qz;
        o2 += t3 * qz;
        var fx = (o0 + tx + s.Hx) / s.Cx;
        var fy = (o1 + ty + s.Hy) / s.Cy;
        var fz = (o2 + tz + s.Hz) / s.Cz;
        if (!(fx >= 0f && fy >= 0f && fz >= 0f))
        {
            return -1;
        }

        int x = (int)fx, y = (int)fy, z = (int)fz;
        if (x >= s.Dx || y >= s.Dy || z >= s.Dz)
        {
            return -1;
        }

        var i = x + (s.Dx * (y + (s.Dy * z)));
        return grid[i] != 0 ? i : -1;
    }

    public static void Run(int iters, int samples, int cellCount)
    {
        var random = new Random(3);
        var dims = (X: 18, Y: 51, Z: 13);
        var grid0 = new byte[dims.X * dims.Y * dims.Z];
        for (var i = 0; i < grid0.Length; i++)
        {
            grid0[i] = (byte)(random.NextDouble() < 0.7 ? 1 + random.Next(3) : 0);
        }

        // 刃: 304 × 56 × 7 のうち、胴に掛かる候補 cellCount 個（3.5 mm の格子の点）。
        var cells = new P3[cellCount];
        for (var i = 0; i < cellCount; i++)
        {
            cells[i] = new P3 { X = (random.Next(304) - 152) * 0.0035f, Y = (random.Next(56) - 28) * 0.0035f, Z = (random.Next(7) - 3) * 0.0035f };
        }

        var a = Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, 0.1f);
        var b = Quaternion.CreateFromYawPitchRoll(0.6f, -0.1f, 0.4f);
        var step = new Step
        {
            Samples = samples, Cells = cellCount, Dx = dims.X, Dy = dims.Y, Dz = dims.Z,
            Hx = 0.1476f, Hy = 0.4182f, Hz = 0.1066f, Cx = 0.0164f, Cy = 0.0164f, Cz = 0.0164f, Energy = 400f, Cost = 0.05f,
            Qx0 = a.X, Qy0 = a.Y, Qz0 = a.Z, Qw0 = a.W, Tx0 = -0.25f, Ty0 = 0.1f, Tz0 = 0.05f,
            Qx1 = b.X, Qy1 = b.Y, Qz1 = b.Z, Qw1 = b.W, Tx1 = 0.15f, Ty1 = -0.05f, Tz1 = 0.02f,
        };

        Console.WriteLine($"# one step: {samples} samples × {cellCount} blade cells into an 18×51×13 grid, {iters} steps each");
        Console.WriteLine("| path | median [µs] | p99 [µs] | max [µs] | left energy | broken | bit match |");
        Console.WriteLine("|---|---|---|---|---|---|---|");
        using var context = Context.Create(c => c.Default().Math(MathMode.Default));
        using var cpu = context.Devices.First(d => d.AcceleratorType == AcceleratorType.CPU).CreateAccelerator(context);
        float[]? reference = null;
        {
            using var g = cpu.Allocate1D<byte>(grid0.Length);
            using var cv = cpu.Allocate1D(cells);
            using var hv = cpu.Allocate1D<int>(cellCount);
            using var rv = cpu.Allocate1D<float>(2);
            var times = new double[iters];
            for (var it = -5; it < iters; it++)
            {
                g.CopyFromCPU(grid0);
                var start = Stopwatch.GetTimestamp();
                Whole(0, step, cv.View, g.View, hv.View, rv.View);
                var end = Stopwatch.GetTimestamp();
                if (it >= 0)
                {
                    times[it] = Stats.Micros(end - start);
                }
            }

            reference = rv.GetAsArray1D();
            Console.WriteLine(Row("CPU, the kernel called directly (one thread)", times, reference, reference));
        }

        foreach (var device in context.Devices.Where(d => d.AcceleratorType == AcceleratorType.Cuda))
        {
            using var gpu = device.CreateAccelerator(context);
            var whole = ExactPtx.Load<Action<AcceleratorStream, Index1D, Step, ArrayView<P3>, ArrayView<byte>, ArrayView<int>, ArrayView<float>>>(gpu,
                typeof(Serial).GetMethod(nameof(Whole), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!);
            var grouped = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, ArrayView<P3>, ArrayView<byte>, ArrayView<int>, ArrayView<float>, Step>>(gpu,
                typeof(Serial).GetMethod(nameof(Grouped), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!);
            using var g = gpu.Allocate1D<byte>(grid0.Length);
            using var cv = gpu.Allocate1D(cells);
            using var hv = gpu.Allocate1D<int>(cellCount * 2);
            var compacted = ExactPtx.LoadGrouped<Action<AcceleratorStream, KernelConfig, ArrayView<P3>, ArrayView<byte>, ArrayView<int>, ArrayView<float>, Step>>(gpu,
                typeof(Serial).GetMethod(nameof(Compacted), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!);
            using var rv = gpu.Allocate1D<float>(2);
            foreach (var (name, launch) in new (string, Action)[]
            {
                ("CUDA, one thread does it all", () => whole(gpu.DefaultStream, 1, step, cv.View, g.View, hv.View, rv.View)),
                ($"CUDA, one group of {Group}: overlaps in parallel, subtraction on thread 0", () => grouped(gpu.DefaultStream, new KernelConfig(1, Group), cv.View, g.View, hv.View, rv.View, step)),
                ($"CUDA, one group of {Group}: overlaps in parallel and compacted in order, subtraction of the filled hits on thread 0", () => compacted(gpu.DefaultStream, new KernelConfig(1, Group), cv.View, g.View, hv.View, rv.View, step)),
            })
            {
                var times = new double[iters];
                var got = new float[2];
                for (var it = -5; it < iters; it++)
                {
                    var start = Stopwatch.GetTimestamp();
                    g.CopyFromCPU(grid0);
                    launch();
                    rv.CopyToCPU(got);
                    var end = Stopwatch.GetTimestamp();
                    if (it >= 0)
                    {
                        times[it] = Stats.Micros(end - start);
                    }
                }

                Console.WriteLine(Row($"{name} (incl. grid upload + read back)", times, got, reference));
            }
        }
    }

    private static string Row(string path, double[] times, float[] got, float[] reference)
    {
        var sorted = times.Order().ToArray();
        var match = BitConverter.SingleToInt32Bits(got[0]) == BitConverter.SingleToInt32Bits(reference[0]) && got[1] == reference[1];
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"| {path} | {sorted[sorted.Length / 2]:F0} | {sorted[Math.Min(sorted.Length - 1, (int)(0.99 * sorted.Length))]:F0} | {sorted[^1]:F0} | {got[0]:R} | {got[1]} | {(match ? "yes" : "NO")} |");
    }
}
