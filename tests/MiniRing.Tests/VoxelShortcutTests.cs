using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;
using MiniRing.Bots;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>
/// 2026-11-29（docs/PERFORMANCE.md §9）: 接触の掃きの答えを変えない近道（距離場で塊を飛ばす・場の面に掛からない塊を飛ばす・番号の順を保つ空間の箱）と、
/// 関節のつなぎの近い順の探し方が、近道のない参照の道とビット単位で同じ答えを出すこと。距離場が本当の距離の下限であること。格子の変化の記録。
/// 金型は持たない（同じビルドの中の比べ）。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class VoxelShortcutTests
{
    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("flesh", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One),
    ]);

    private static VoxelGrid RandomGrid(int seed, (int X, int Y, int Z) size, double fill)
    {
        var rng = new Random(seed);
        var cells = new byte[size.X * size.Y * size.Z];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = rng.NextDouble() < fill ? (byte)1 : (byte)0;
        }

        var grid = new VoxelGrid(Palette, new Vector3(size.X, size.Y, size.Z) * 0.005f, size, (_, _) => 0);
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i] != 0)
            {
                grid.Restore(i, 1, false);
            }
        }

        return grid;
    }

    private static int TrueDistance(VoxelGrid grid, int index)
    {
        var (x, y, z) = grid.Coordinates(index);
        var best = 255;
        for (var j = 0; j < grid.CellCount; j++)
        {
            if (grid.MaterialAt(j) != 0)
            {
                var (a, b, c) = grid.Coordinates(j);
                best = Math.Min(best, Math.Max(Math.Abs(a - x), Math.Max(Math.Abs(b - y), Math.Abs(c - z))));
            }
        }

        return best;
    }

    [TestMethod]
    public void DistanceFieldIsTheChessboardDistanceAndStaysALowerBoundWhileCellsGo()
    {
        foreach (var (seed, fill) in new[] { (1, 0.02), (2, 0.1), (3, 0.4) })
        {
            var grid = RandomGrid(seed, (13, 9, 7), fill);
            var field = VoxelDistance.Of(grid);
            for (var i = 0; i < grid.CellCount; i++)
            {
                Assert.AreEqual(TrueDistance(grid, i), field[i], $"seed {seed}, cell {i}: the two-pass transform is the exact chessboard distance");
            }

            // Cells only go: the old field is kept (no growth) and stays at or below the true distance.
            var removed = new List<RemovedVoxel>();
            for (var i = 0; i < grid.CellCount; i += 3)
            {
                grid.Break(i, removed);
            }

            var kept = VoxelDistance.Of(grid);
            for (var i = 0; i < grid.CellCount; i++)
            {
                Assert.IsTrue(kept[i] <= TrueDistance(grid, i), $"seed {seed}, cell {i}: a lower bound after cells went");
            }

            // A cell comes back: the field is rebuilt and exact again.
            var back = Enumerable.Range(0, grid.CellCount).First(i => grid.MaterialAt(i) == 0);
            grid.Restore(back, 1, false);
            var rebuilt = VoxelDistance.Of(grid);
            Assert.AreEqual(0, rebuilt[back]);
            for (var i = 0; i < grid.CellCount; i++)
            {
                Assert.AreEqual(TrueDistance(grid, i), rebuilt[i]);
            }
        }
    }

    [TestMethod]
    public void ChangeLogNamesTheChangedCellsUntilItOverflows()
    {
        var grid = RandomGrid(4, (8, 8, 8), 0.5);
        var since = grid.ChangeCount;
        var removed = new List<RemovedVoxel>();
        var filled = Enumerable.Range(0, grid.CellCount).Where(i => grid.MaterialAt(i) != 0).Take(5).ToList();
        foreach (var i in filled)
        {
            grid.Break(i, removed);
        }

        var changed = new List<int>();
        Assert.IsTrue(grid.ChangedSince(since, changed));
        CollectionAssert.AreEquivalent(filled, changed);
        grid.Remap((_, m, _) => m);
        Assert.IsFalse(grid.ChangedSince(since, new List<int>()), "a change of many cells at once makes readers rebuild");
    }

    /// <summary>The joint bridge's nearest-filled-cell search (nearest offsets first) against the old full scan in (dx, dy, dz) order.</summary>
    [TestMethod]
    public void BridgeNearestSearchMatchesTheFullScan()
    {
        var palette = Palette;
        var rng = new Random(5);
        foreach (var cell in new[] { new Vector3(0.01f), new Vector3(0.004f, 0.006f, 0.005f) })
        {
            var size = (12, 10, 9);
            var grid = new VoxelGrid(palette, new Vector3(size.Item1 * cell.X, size.Item2 * cell.Y, size.Item3 * cell.Z) * 0.5f, size, (_, _) => 0);
            for (var i = 0; i < grid.CellCount; i++)
            {
                if (rng.NextDouble() < 0.15)
                {
                    grid.Restore(i, 1, false);
                }
            }

            foreach (var reach in new[] { 0.01f, 0.017f })
            {
                for (var n = 0; n < 3000; n++)
                {
                    var local = (new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()) - new Vector3(0.5f)) * grid.HalfExtents * 2.4f;
                    Assert.AreEqual(FullScan(grid, local, reach), JointBridge.NearestIn(grid, local, reach));
                }
            }
        }
    }

    private static (int Cell, float Distance) FullScan(VoxelGrid grid, Vector3 local, float reach)
    {
        var outside = Vector3.Max(Vector3.Abs(local) - grid.HalfExtents, Vector3.Zero);
        var reachSquared = reach * reach;
        if (outside.LengthSquared() > reachSquared)
        {
            return (-1, float.MaxValue);
        }

        var best = -1;
        var bestDistance = float.MaxValue;
        var n = (int)MathF.Ceiling(reach / MathF.Min(grid.CellSize.X, MathF.Min(grid.CellSize.Y, grid.CellSize.Z)));
        for (var dx = -n; dx <= n; dx++)
        {
            for (var dy = -n; dy <= n; dy++)
            {
                for (var dz = -n; dz <= n; dz++)
                {
                    var offset = new Vector3(dx * grid.CellSize.X, dy * grid.CellSize.Y, dz * grid.CellSize.Z);
                    var d = offset.LengthSquared();
                    if (d >= bestDistance || d > reachSquared)
                    {
                        continue;
                    }

                    var c = grid.FilledCellAt(local + offset);
                    if (c >= 0)
                    {
                        (best, bestDistance) = (c, d);
                    }
                }
            }
        }

        return (best, bestDistance);
    }

    /// <summary>A katana bout and a longsword-against-katana bout give the same state with the sweep's shortcuts as on the reference path.</summary>
    [TestMethod]
    [TestCategory("slow")]
    public void SweepShortcutsDoNotChangeTheMatch()
    {
        var katana = BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        };
        var mixed = katana with { CpuWeapon = WeaponKind.Longsword };
        foreach (var (corners, seed) in new[] { (katana, 1), (mixed, 2) })
        {
            var (fast, touched) = Run(corners, seed, reference: false);
            var (reference, _) = Run(corners, seed, reference: true);
            Assert.IsTrue(touched > 0, "the blades must meet bodies, or the comparison says nothing");
            Assert.AreEqual(reference, fast, $"seed {seed}");
        }
    }

    /// <summary>
    /// 刃が、刃の無い鉄（盾・塊）に当たって自分の側が欠けるとき（刃先の楔の割引を、刃の失うセルには掛けない所。材料の版 8）も、カーネルの道と参照の道が
    /// ビット単位で同じ答えを出す。刃どうしの試合では楔を使わないので、上の比べではこの枝を通らない。
    /// </summary>
    [TestMethod]
    public void AnEdgeChippedOnIron_GivesTheReferenceAnswer()
    {
        var chipped = 0;
        foreach (var speed in new[] { 12f, 16f, 24f, 32f })
        {
            var fast = Strike(speed, reference: false);
            var reference = Strike(speed, reference: true);
            Assert.AreEqual(reference.Trace, fast.Trace, $"{speed} m/s");
            chipped += fast.Chipped;
        }

        Assert.IsGreaterThan(0, chipped, "the blade must lose cells, or the comparison says nothing");
    }

    /// <summary>刀を、浮かべた鉄の塊へ刃から打ち下ろし、歩ごとの答え（力・仕事・両側の失ったセル・速度）をそのまま文字にする。</summary>
    private static (string Trace, int Chipped) Strike(float speed, bool reference)
    {
        var before = VoxelContact.ReferencePath;
        VoxelContact.ReferencePath = reference;
        try
        {
            var trace = new System.Text.StringBuilder();
            var results = WeaponFlexTests.StrikeIron(speed, observe: false, (blade, slab) => trace.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{Bits(blade)} {Bits(slab)}")).Results;
            foreach (var r in results)
            {
                trace.AppendLine(System.Globalization.CultureInfo.InvariantCulture, $"{BitConverter.SingleToUInt32Bits(r.Force):x} {BitConverter.SingleToUInt32Bits(r.EnergySpent):x} "
                    + $"{string.Join(",", r.RemovedA.Select(v => Bits(v.LocalCenter)))} | {string.Join(",", r.RemovedB.Select(v => Bits(v.LocalCenter)))}");
            }

            return (trace.ToString(), results.Sum(r => r.RemovedA.Count));
        }
        finally
        {
            VoxelContact.ReferencePath = before;
        }

        static string Bits(Vector3 v) => $"{BitConverter.SingleToUInt32Bits(v.X):x},{BitConverter.SingleToUInt32Bits(v.Y):x},{BitConverter.SingleToUInt32Bits(v.Z):x}";
    }

    /// <summary>
    /// 段 A-4: with a thinned scan (every 2nd / 3rd sample, then back to the first touching one) the kernel path still gives the reference path's
    /// match: the back search leaves another sample's hits in the kernel's arrays, and the kernel path finds the first one's again.
    /// </summary>
    [TestMethod]
    [TestCategory("slow")]
    public void ThinnedScanGivesTheReferenceMatch()
    {
        var katana = BoxingCorners.Default with
        {
            Player = SwordBot.Basic, Cpu = SwordBot.Basic,
            PlayerWeapon = WeaponKind.Katana, CpuWeapon = WeaponKind.Katana,
            PlayerTwoHanded = true, CpuTwoHanded = true,
        };
        var before = VoxelContact.ScanStride;
        try
        {
            foreach (var stride in new[] { 2, 3 })
            {
                VoxelContact.ScanStride = stride;
                var (fast, touched) = Run(katana, 1, reference: false);
                var (reference, _) = Run(katana, 1, reference: true);
                Assert.IsTrue(touched > 0, "the blades must meet bodies, or the comparison says nothing");
                Assert.AreEqual(reference, fast, $"stride {stride}");
            }
        }
        finally
        {
            VoxelContact.ScanStride = before;
        }
    }

    private static (ulong Checksum, long Touched) Run(BoxingCorners corners, int seed, bool reference)
    {
        var before = VoxelContact.ReferencePath;
        VoxelContact.ReferencePath = reference;
        try
        {
            using var game = new BoxingGame(seed: seed, corners: corners);
            var removedBefore = game.AllFighters.Sum(f => f.Voxels?.Layers.Sum(l => l.Body.Grid.FilledCount) ?? 0);
            for (var i = 0; i < 60 * 12 && !game.MatchOver; i++)
            {
                game.Step(default, 1f / 60f);
            }

            var removedAfter = game.AllFighters.Sum(f => f.Voxels?.Layers.Sum(l => l.Body.Grid.FilledCount) ?? 0);
            return (game.StateChecksum(), removedBefore - removedAfter);
        }
        finally
        {
            VoxelContact.ReferencePath = before;
        }
    }
}
