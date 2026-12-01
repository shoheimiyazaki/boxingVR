using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteCutTests
{
    [TestMethod]
    public void FasterImpact_CutsAtLeastAsManyCellsAndConservesEnergy()
    {
        var grid = Block();
        int[] speeds = [2, 4, 8, 14, 22];
        var cases = speeds.Select(speed => Cut(grid, speed, 0.00352f)).ToArray();
        Assert.IsTrue(cases.Zip(cases.Skip(1)).All(pair => pair.First.Events.Count <= pair.Second.Events.Count));
        Assert.IsGreaterThan(cases[0].Events.Count, cases[^1].Events.Count);
        Assert.IsTrue(cases.All(result => result.SpentRaw <= result.KineticRaw + result.DriveWorkRaw));
        Assert.IsTrue(cases.All(result => result.SpentRaw >= 0 && result.ResidualRaw >= 0));
    }

    [TestMethod]
    public void WideContact_StopsAndOnlyReturnsRestitutionSpeed()
    {
        var grid = Block();
        var thin = Cut(grid, 14, 0.00352f);
        var wide = Cut(grid, 14, 0.06f);
        Assert.IsGreaterThan(2 * wide.Events.Count, thin.Events.Count);
        Assert.IsTrue(wide.Stopped);
        Assert.IsLessThan(0, wide.ExitSpeed.Raw);
        Assert.IsLessThanOrEqualTo(Fix.FromSingle(1.4f).Raw, -wide.ExitSpeed.Raw);
        Assert.IsGreaterThan(0L, wide.ImpulseRaw);
        Assert.IsGreaterThan(0L, wide.ResidualRaw);
    }

    [TestMethod]
    public void ResolveIsPure_AndApplyingEventsRebuildsTheSameGrid()
    {
        var solverGrid = Block();
        var replica = Block();
        var first = Cut(solverGrid, 8, 0.00352f);
        var again = Cut(solverGrid, 8, 0.00352f);
        Assert.IsGreaterThan(0, first.Events.Count);
        Assert.AreEqual(solverGrid.CellCount, solverGrid.Remaining(BoxerAnatomy.Muscle));
        CollectionAssert.AreEqual(first.Events.ToArray(), again.Events.ToArray());
        Assert.AreEqual(first.SpentRaw, again.SpentRaw);
        Assert.AreEqual(first.ImpulseRaw, again.ImpulseRaw);

        var debris = new List<RemovedVoxel>();
        LiteDamage.Apply(solverGrid, 2, first.Events, debris);
        LiteDamage.Apply(replica, 2, again.Events, []);
        Assert.HasCount(first.Events.Count, debris);
        Assert.AreEqual(solverGrid.CellCount - first.Events.Count, solverGrid.Remaining(BoxerAnatomy.Muscle));
        CollectionAssert.AreEqual(solverGrid.Materials.ToArray(), replica.Materials.ToArray());
        var state = Enumerable.Range(0, solverGrid.CellCount);
        CollectionAssert.AreEqual(state.Select(solverGrid.CellState).ToArray(), state.Select(replica.CellState).ToArray());
        LiteDamage.Apply(replica, 2, again.Events, []);
        Assert.AreEqual(solverGrid.Remaining(BoxerAnatomy.Muscle), replica.Remaining(BoxerAnatomy.Muscle));
    }

    [TestMethod]
    public void DriveOnlyPaysForActualTravel_AndMissDoesNotReturnAnImpulse()
    {
        var grid = Block();
        var start = Point(-0.04f, 0, -0.04f);
        var impact = new LiteImpact(0, 1, 2, 0, 5, start, Point(0, 0, 4), Fix.FromSingle(0.2f), default);
        var band = new LiteCutBand(start, Point(0.04f, 0, -0.04f), Fix.FromSingle(0.00352f), Fix.FromInt32(80), default);
        var driven = LiteCut.Resolve(grid, impact, band);
        var undriven = LiteCut.Resolve(grid, impact, band with { Drive = default });
        var miss = LiteCut.Resolve(grid, impact, band with { Start = Point(0, 1, 0), End = Point(0, 1, 0) });

        Assert.IsGreaterThan(undriven.Events.Count, driven.Events.Count);
        Assert.IsGreaterThan(0L, driven.DriveWorkRaw);
        Assert.IsLessThanOrEqualTo(driven.SpentRaw, driven.DriveWorkRaw);
        Assert.AreEqual(0L, miss.ImpulseRaw);
        Assert.AreEqual(0L, miss.DriveWorkRaw);
        Assert.AreEqual(impact.RelativeVelocity.Length(), miss.ExitSpeed);
    }

    [TestMethod]
    public void DiagonalRayAndReverseRayVisitTheSameCells()
    {
        var grid = Block();
        var impact = new LiteImpact(0, 1, 2, 0, 0, Point(-0.04f, 0, -0.04f), Point(1, 0, 1), Fix.FromInt32(1000), default);
        var shape = new LiteCutBand(impact.Entry, impact.Entry, Fix.FromSingle(0.00352f), default, default);
        var forward = LiteCut.Resolve(grid, impact, shape);
        var reverse = LiteCut.Resolve(grid, impact with { Entry = Point(0.04f, 0, 0.04f), RelativeVelocity = Point(-1, 0, -1) },
            shape with { Start = Point(0.04f, 0, 0.04f), End = Point(0.04f, 0, 0.04f) });

        Assert.IsGreaterThan(0, forward.Events.Count);
        CollectionAssert.AreEqual(forward.Events.ToArray(), reverse.Events.ToArray());
    }

    [TestMethod]
    public void RayWithUnequalAxisSpeeds_CrossesCornerTiesSymmetrically()
    {
        var extents = new Vector3(100f / Fix.Scale, 100f / Fix.Scale, 200f / Fix.Scale);
        var grid = new VoxelGrid(BoxerAnatomy.Palette, extents, (4, 4, 8), static (_, _) => BoxerAnatomy.Muscle);
        var start = Point(-extents.X, 0, -extents.Z);
        var end = Point(extents.X, 0, extents.Z);
        var impact = new LiteImpact(0, 1, 2, 0, 0, start, Point(1, 0, 2), Fix.FromInt32(10), default);
        var band = new LiteCutBand(start, start, Fix.FromSingle(0.00352f), default, default);
        var forward = LiteCut.Resolve(grid, impact, band);
        var reverse = LiteCut.Resolve(grid, impact with { Entry = end, RelativeVelocity = Point(-1, 0, -2) },
            band with { Start = end, End = end });

        Assert.HasCount(8, forward.Events);
        CollectionAssert.AreEqual(forward.Events.ToArray(), reverse.Events.ToArray());
    }

    private static LiteCutResult Cut(VoxelGrid grid, int speed, float width)
    {
        var start = Point(-0.04f, 0, -0.04f);
        var impact = new LiteImpact(1, 1, 2, 0, 5, start, Point(0, 0, speed), Fix.FromSingle(0.2f), default);
        return LiteCut.Resolve(grid, impact,
            new LiteCutBand(start, Point(0.04f, 0, -0.04f), Fix.FromSingle(width), default, Fix.FromSingle(0.1f)));
    }

    private static VoxelGrid Block() =>
        new(BoxerAnatomy.Palette, new Vector3(0.04f), (8, 8, 8), static (_, _) => BoxerAnatomy.Muscle);

    private static FixVec3 Point(float x, float y, float z) =>
        new(Fix.FromSingle(x), Fix.FromSingle(y), Fix.FromSingle(z));
}
