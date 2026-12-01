using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 2026-12-01（性能、結果を変えない）: 接触の掃きが「ここはまだ何にも触れない」と言うための距離場（<see cref="VoxelDistance"/>）。
/// 速く作った距離場が、元の（1 セルずつ 26 近傍を見る）作り方と同じ値になること、埋まったセルが増えたときの作り直した値が、新しく作ったものと同じ値になること、
/// 押し込み（Shift）・削れが混ざっても本当の距離以下（掃きが飛ばして安全な下限）のままであること。金型は持たない。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class VoxelDistanceTests
{
    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("steel", VoxelTissue.Bone, 30f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(7800f, 1e9f, 0.001f, Tensile: 1.5e9f, Stiffness: 2e11f)),
    ]);

    private static VoxelGrid Random(int nx, int ny, int nz, double fill, int seed)
    {
        var rng = new System.Random(seed);
        var empty = new VoxelGrid(Palette, new Vector3(nx, ny, nz) * 0.005f, (nx, ny, nz), (_, _) => 0);
        for (var i = 0; i < empty.CellCount; i++)
        {
            if (rng.NextDouble() < fill)
            {
                empty.Restore(i, 1, false);
            }
        }

        return empty;
    }

    [TestMethod]
    [DataRow(1, 1, 1)]
    [DataRow(2, 3, 2)]
    [DataRow(7, 5, 3)]
    [DataRow(40, 9, 6)]
    [DataRow(97, 4, 5)]
    public void TheFastBuild_EqualsTheReferenceBuild(int nx, int ny, int nz)
    {
        foreach (var fill in new[] { 0.0, 0.002, 0.05, 0.6, 1.0 })
        {
            var grid = Random(nx, ny, nz, fill, 7);
            CollectionAssert.AreEqual(VoxelDistance.BuildReference(grid), VoxelDistance.Of(grid), $"{nx}x{ny}x{nz} fill {fill}");
        }
    }

    [TestMethod]
    public void AfterCellsAppear_TheFieldEqualsTheFullBuild()
    {
        var rng = new System.Random(11);
        var grid = Random(60, 12, 8, 0.03, 3);
        _ = VoxelDistance.Of(grid); // the field is made
        for (var round = 0; round < 8; round++)
        {
            for (var n = 0; n < 1 + rng.Next(4); n++)
            {
                var cell = rng.Next(grid.CellCount);
                grid.Restore(cell, 1, false); // an empty cell fills (a no-op if filled already)
            }

            // Only cells were added (nothing went away): the field made again is exactly the fresh one.
            CollectionAssert.AreEqual(VoxelDistance.BuildReference(grid), VoxelDistance.Of(grid), $"round {round}");
        }
    }

    [TestMethod]
    public void ShiftsAndRemovals_LeaveAValidLowerBound()
    {
        var rng = new System.Random(5);
        var grid = Random(48, 10, 8, 0.12, 9);
        _ = VoxelDistance.Of(grid);
        var removed = new List<RemovedVoxel>();
        for (var round = 0; round < 10; round++)
        {
            for (var n = 0; n < 6; n++)
            {
                var from = rng.Next(grid.CellCount);
                var (x, y, z) = grid.Coordinates(from);
                var (tx, ty, tz) = (Math.Clamp(x + rng.Next(-1, 2), 0, grid.Dimensions.X - 1), Math.Clamp(y + rng.Next(-1, 2), 0, grid.Dimensions.Y - 1), Math.Clamp(z + rng.Next(-1, 2), 0, grid.Dimensions.Z - 1));
                grid.Shift(from, grid.Index(tx, ty, tz));
            }

            grid.Break(rng.Next(grid.CellCount), removed);
            var field = VoxelDistance.Of(grid);
            var exact = VoxelDistance.BuildReference(grid);
            for (var i = 0; i < field.Length; i++)
            {
                Assert.IsLessThanOrEqualTo(exact[i], field[i], $"round {round} cell {i}: the field must never be above the true distance");
            }
        }
    }
}
