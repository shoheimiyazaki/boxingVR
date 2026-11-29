// GPU との往復とビット一致を測る（docs/plans/GPU_VOXEL_PLAN.md §6 段 1）。
//   dotnet run --project tools/gpu-probe -c Release -- latency [--iters 1000] [--load vulkan|none]
//   dotnet run --project tools/gpu-probe -c Release -- bits [--count 2000000] [--ptx out.ptx]
//   dotnet run --project tools/gpu-probe -c Release -- serial [--iters 200] [--samples 45] [--cells 4000]
using GpuProbe;

var mode = args.Length > 0 ? args[0] : "latency";
string? Arg(string name, string? fallback = null)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
}

var iters = int.Parse(Arg("--iters", "1000")!, System.Globalization.CultureInfo.InvariantCulture);
switch (mode)
{
    case "latency":
        {
            var load = Arg("--load", "none")!;
            using var loader = load == "vulkan" ? new VulkanLoad(double.Parse(Arg("--busy-ms", "8")!, System.Globalization.CultureInfo.InvariantCulture)) : null;
            loader?.Start();
            Console.WriteLine($"# round trip, {iters} iterations, load = {load}{(loader is null ? "" : $" ({loader.Describe()})")}");
            Console.WriteLine("| path | median [µs] | p99 [µs] | max [µs] | mean [µs] |");
            Console.WriteLine("|---|---|---|---|---|");
            foreach (var row in IlgpuLatency.Run(iters))
            {
                Console.WriteLine(row);
            }

            Console.WriteLine(VulkanLatency.Run(iters));
            using (var spare = loader is null ? new VkGpu() : null)
            {
                Console.WriteLine(VulkanLatency.Run(iters, loader?.Gpu ?? spare, computeQueue: true, loader is null ? "a second device" : "the load's device"));
            }
            if (loader is not null)
            {
                Console.WriteLine($"# load: {loader.Describe()}");
            }

            break;
        }

    case "serial":
        Serial.Run(iters, int.Parse(Arg("--samples", "45")!, System.Globalization.CultureInfo.InvariantCulture), int.Parse(Arg("--cells", "4000")!, System.Globalization.CultureInfo.InvariantCulture));
        break;
    case "bits":
        Bits.Run(int.Parse(Arg("--count", "2000000")!, System.Globalization.CultureInfo.InvariantCulture), Arg("--ptx"));
        break;
    default:
        Console.Error.WriteLine($"unknown mode {mode}");
        return 2;
}

return 0;
