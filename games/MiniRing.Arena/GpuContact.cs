using Aigis.Compute;
using Aigis.Physics.Voxels;

namespace MiniRing.Arena;

/// <summary>
/// 2026-11-29（docs/plans/GPU_VOXEL_PLAN.md §7 段 B-2）: どのコマンドにも付けられる <c>--gpu-contact</c>。武器の組の列（VoxelContact.ResolveFirst）を
/// CUDA の装置（<see cref="CudaPairs"/>）で 1 回の送信で解く。GPU が無い・開けないときは CPU のまま、理由を標準エラーに出す。
/// </summary>
internal static class GpuContact
{
    /// <summary>The flag (it takes no value: it is taken out of the arguments before the command reads them).</summary>
    public const string Flag = "--gpu-contact";

    /// <summary>
    /// Takes <see cref="Flag"/> out of <paramref name="argv"/> and, if it was there, opens the GPU and sets it as the contact device of this flow and the
    /// threads and tasks it starts (<see cref="VoxelContact.Device"/>). Returns the device to dispose at the end, or null (no flag, or no GPU).
    /// </summary>
    public static CudaPairs? Take(ref string[] argv)
    {
        if (!argv.Contains(Flag))
        {
            return null;
        }

        argv = [.. argv.Where(a => a != Flag)];
        var device = CudaPairs.TryCreate(out var reason);
        if (device is null)
        {
            Console.Error.WriteLine($"{Flag}: GPU が使えないので、当たりは CPU で解く（{reason}）。");
            return null;
        }

        VoxelContact.Device = device;
        Console.Error.WriteLine($"{Flag}: 武器の組の列を GPU（{device.Name}）で解く。");
        return device;
    }
}
