using Aigis.Compute;
using Aigis.Physics.Voxels;
using MiniRing.Weapons;
using MiniRing.Bots;

namespace MiniRing.Tests;

/// <summary>
/// docs/plans/GPU_VOXEL_PLAN.md §7 段 B-2: the weapon pairs resolved on a CUDA device (<see cref="CudaPairs"/>: the list of pairs in one submission,
/// the very kernel the CPU runs) give the CPU's match, bit for bit. Inconclusive without a CUDA device. Its own class: ILGPU's compile takes seconds.
/// </summary>
[TestClass]
[TestCategory("L1")]
[TestCategory("slow")]
[TestCategory("gpu")]
public sealed class PairKernelGpuTests
{
    /// <summary>Katana against katana, and katana against longsword: the GPU path's match checksum is the CPU path's.</summary>
    [TestMethod]
    public void GpuContactGivesTheCpusMatch()
    {
        using var device = CudaPairs.TryCreate(out var reason);
        if (device is null)
        {
            Assert.Inconclusive(reason);
            return;
        }

        var katana = BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        };
        var mixed = katana with { CpuWeapon = WeaponKind.Longsword };
        foreach (var (corners, seed) in new[] { (katana, 1), (mixed, 2) })
        {
            var (cpu, touched) = Run(corners, seed, null);
            var (gpu, _) = Run(corners, seed, device);
            Assert.IsTrue(touched > 0, "the blades must meet bodies, or the comparison says nothing");
            Assert.AreEqual(cpu, gpu, $"seed {seed} on {device.Name}");
        }
    }

    private static (ulong Checksum, long Touched) Run(BoxingCorners corners, int seed, IContactDevice? device)
    {
        var before = VoxelContact.Device;
        VoxelContact.Device = device;
        try
        {
            using var game = new BoxingGame(seed: seed, corners: corners);
            var filledBefore = game.AllFighters.Sum(f => f.Voxels?.Layers.Sum(l => l.Body.Grid.FilledCount) ?? 0);
            for (var i = 0; i < 60 * 12 && !game.MatchOver; i++)
            {
                game.Step(default, 1f / 60f);
            }

            var filledAfter = game.AllFighters.Sum(f => f.Voxels?.Layers.Sum(l => l.Body.Grid.FilledCount) ?? 0);
            return (game.StateChecksum(), filledBefore - filledAfter);
        }
        finally
        {
            VoxelContact.Device = before;
        }
    }
}
