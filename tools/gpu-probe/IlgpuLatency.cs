using System.Diagnostics;
using ILGPU;
using ILGPU.Runtime;
using ILGPU.Runtime.Cuda;

namespace GpuProbe;

/// <summary>Timing summary of one path.</summary>
internal static class Stats
{
    public static string Row(string path, double[] micros)
    {
        var sorted = micros.Order().ToArray();
        double At(double q) => sorted[Math.Min(sorted.Length - 1, (int)(q * sorted.Length))];
        return string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"| {path} | {At(0.5):F1} | {At(0.99):F1} | {sorted[^1]:F1} | {sorted.Average():F1} |");
    }

    public static double Micros(long ticks) => ticks * 1e6 / Stopwatch.Frequency;
}

/// <summary>ILGPU の 1 往復: 小さいバッファへ書く → 空に近いカーネル → 読み戻す。</summary>
internal static class IlgpuLatency
{
    private static void Touch(Index1D i, ArrayView<int> data) => data[1] = data[0] + 1;

    public static IEnumerable<string> Run(int iters)
    {
        using var context = Context.Create(b => b.Default().Math(MathMode.Default));
        foreach (var device in context.Devices)
        {
            if (device.AcceleratorType is not (AcceleratorType.Cuda or AcceleratorType.CPU))
            {
                continue;
            }

            using var accelerator = device.CreateAccelerator(context);
            yield return Measure(accelerator, iters, pinned: false);
            if (accelerator is CudaAccelerator)
            {
                yield return Measure(accelerator, iters, pinned: true);
            }
        }
    }

    private static string Measure(Accelerator accelerator, int iters, bool pinned)
    {
        var kernel = accelerator.LoadAutoGroupedStreamKernel<Index1D, ArrayView<int>>(Touch);
        using var buffer = accelerator.Allocate1D<int>(2);
        using var host = pinned ? accelerator.AllocatePageLocked1D<int>(2) : null;
        var write = new int[2];
        var read = new int[2];
        var times = new double[iters];
        for (var i = -50; i < iters; i++)
        {
            var start = Stopwatch.GetTimestamp();
            if (pinned)
            {
                host![0] = i;
                buffer.View.CopyFromPageLockedAsync(accelerator.DefaultStream, host!);
                kernel(1, buffer.View);
                buffer.View.CopyToPageLockedAsync(accelerator.DefaultStream, host);
                accelerator.DefaultStream.Synchronize();
                read[1] = host[1];
            }
            else
            {
                write[0] = i;
                buffer.View.CopyFromCPU(write);
                kernel(1, buffer.View);
                buffer.View.CopyToCPU(read);
            }

            var end = Stopwatch.GetTimestamp();
            if (read[1] != i + 1)
            {
                throw new InvalidOperationException($"{accelerator.Name}: read {read[1]}, expected {i + 1}");
            }

            if (i >= 0)
            {
                times[i] = Stats.Micros(end - start);
            }
        }

        return Stats.Row($"ILGPU {accelerator.AcceleratorType} ({accelerator.Name}){(pinned ? ", page-locked" : "")}", times);
    }
}
