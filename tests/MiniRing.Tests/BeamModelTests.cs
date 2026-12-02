using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 2026-11-29（材料の版 2）: 曲げの 1 次元の梁（<see cref="VoxelBending"/>）。削れた断面だけを作り直した梁が、同じセルから全部を作った梁とビット単位で
/// 同じ答えを出す（作り直しの道で答えが変わらない）。細くした所で折れ、断面が細いほど弱い（物理の順序）。金型は持たない。
/// </summary>
[TestClass]
[TestCategory("L1")]
public sealed class BeamModelTests
{
    private static readonly VoxelPalette Palette = new(
    [
        new VoxelMaterial("empty", VoxelTissue.Empty, 1f, false, Vector4.Zero, Vector4.Zero),
        new VoxelMaterial("muscle", VoxelTissue.Flesh, 1f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1060f, 0.6e6f, 0.01f, PassiveTie: 2e5f, ActiveTie: 3e5f)),
        new VoxelMaterial("bone", VoxelTissue.Bone, 8f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(1900f, 1.3e8f, 0.002f, Tensile: 1.4e8f, Stiffness: 1.7e10f)),
        new VoxelMaterial("steel", VoxelTissue.Bone, 30f, false, Vector4.One, Vector4.One, Mechanics: new VoxelMechanics(7800f, 1e9f, 0.001f, Tensile: 1.5e9f, Stiffness: 2e11f)),
    ]);

    /// <summary>A limb: 24 × 8 × 8 cells, a 2 × 2 bone (3 × 3 at one end) inside muscle.</summary>
    private static VoxelGrid Limb() => new(Palette, new Vector3(0.12f, 0.04f, 0.04f), (24, 8, 8), (_, n) =>
    {
        var (y, z) = (MathF.Abs(n.Y), MathF.Abs(n.Z));
        var bone = n.X > 0.5f ? 0.3f : 0.2f;
        return y < bone && z < bone ? (byte)2 : (byte)1;
    });

    private static VoxelGrid Copy(VoxelGrid grid)
    {
        var copy = new VoxelGrid(grid.Palette, grid.HalfExtents, grid.Dimensions, (_, _) => 0);
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0)
            {
                copy.Restore(i, grid.MaterialAt(i), false);
            }
        }

        return copy;
    }

    [TestMethod]
    public void BeamMadeAgainWhereCellsWentEqualsTheWholeBeam()
    {
        var rng = new Random(3);
        var limb = Limb();
        var removed = new List<RemovedVoxel>();
        var pushes = Enumerable.Range(0, 12).Select(_ => (
            Point: new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * limb.HalfExtents * 2f,
            Force: new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 8000f)).ToList();
        for (var round = 0; round < 6; round++)
        {
            // Ask first (the beam is made), then take cells away, then ask again (only the changed sections are made again).
            _ = VoxelBending.WorstBend(limb, Vector3.Zero, Vector3.UnitZ, beamAxis: 0, loadBearingOnly: true);
            for (var n = 0; n < 15; n++)
            {
                limb.Break(rng.Next(limb.CellCount), removed);
            }

            var fresh = Copy(limb);
            foreach (var (point, force) in pushes)
            {
                Assert.AreEqual(
                    VoxelBending.WorstBend(fresh, point, force, beamAxis: 0, loadBearingOnly: true, tieActivation: 0.5f),
                    VoxelBending.WorstBend(limb, point, force, beamAxis: 0, loadBearingOnly: true, tieActivation: 0.5f), $"round {round}");
                Assert.AreEqual(
                    VoxelBending.BeamStiffness(fresh, Vector3.Normalize(force), beamAxis: 0, loadBearingOnly: true),
                    VoxelBending.BeamStiffness(limb, Vector3.Normalize(force), beamAxis: 0, loadBearingOnly: true));
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void StiffnessOnlyRefreshMatchesTheFullBeamAfterDamage(bool loadBearingOnly)
    {
        var grid = loadBearingOnly ? Limb() : new VoxelGrid(Palette, new Vector3(0.12f, 0.03f, 0.02f),
            (24, 6, 4), (_, _) => 3);
        var removed = new List<RemovedVoxel>();
        var push = Vector3.Normalize(new Vector3(0f, 1f, 2f));

        for (var layer = 0; layer < 4; layer++)
        {
            if (layer == 2)
            {
                // A bulk change makes the incremental log unavailable.
                var replacement = loadBearingOnly ? (byte)3 : (byte)2;
                grid.Remap((at, material, _) => at.X == layer && at.Y >= grid.Dimensions.Y / 2 ? replacement : material);
            }
            else
            {
                grid.Break(grid.Index(layer, grid.Dimensions.Y / 2, grid.Dimensions.Z / 2), removed);
            }

            var fresh = Copy(grid);
            var expected = VoxelBending.BeamStiffness(fresh, push, 0, loadBearingOnly);
            Assert.IsNotNull(expected);
            Assert.AreEqual(expected, VoxelBending.BeamStiffness(grid, push, 0, loadBearingOnly, includeFailureData: false));

            if (layer % 2 == 1)
            {
                var force = push * 2000f;
                var expectedBend = VoxelBending.WorstBend(fresh, Vector3.Zero, force, 0, loadBearingOnly);
                Assert.IsNotNull(expectedBend);
                Assert.AreEqual(expectedBend, VoxelBending.WorstBend(grid, Vector3.Zero, force, 0, loadBearingOnly));
            }
        }
    }

    [TestMethod]
    public void ANotchedBarSnapsAtTheNotchAndAThinnerBarIsWeaker()
    {
        VoxelGrid Bar(int notchAt, int notchDepth) => new(Palette, new Vector3(0.2f, 0.01f, 0.005f), (40, 4, 2), (p, n) =>
        {
            var x = (int)((n.X + 1f) * 20f);
            var y = (int)((n.Y + 1f) * 2f);
            return x == notchAt && y >= 4 - notchDepth ? (byte)0 : (byte)3;
        });

        // The force that just snaps a bar struck at its middle and pressed across its width.
        float Snapping(VoxelGrid bar)
        {
            var (lo, hi) = (1f, 1e7f);
            for (var i = 0; i < 60; i++)
            {
                var mid = MathF.Sqrt(lo * hi);
                (lo, hi) = VoxelBending.FindBreak(bar, Vector3.Zero, Vector3.UnitY * mid) is null ? (mid, hi) : (lo, mid);
            }

            return hi;
        }

        var notched = Bar(28, 2);
        var broke = VoxelBending.FindBreak(notched, Vector3.Zero, Vector3.UnitY * Snapping(notched) * 1.01f);
        Assert.IsNotNull(broke);
        Assert.AreEqual(28, broke.Value.Slice, "the notch carries the bending on half the section");
        Assert.IsTrue(Snapping(Bar(28, 1)) > Snapping(notched), "a shallower notch holds more");
        Assert.IsTrue(Snapping(Bar(-1, 0)) > Snapping(Bar(28, 1)), "a whole bar holds more than a notched one");
    }
}
