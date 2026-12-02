using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Physics;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Arena;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteSweepTests
{
    [TestMethod]
    public void FastSweep_CrossesAThinBoxBetweenSteps()
    {
        var sweep = new LiteSweep(Point(-0.12f, 0, -0.065f), Point(0.12f, 0, -0.065f),
            Point(-0.12f, 0, 0.060f), Point(0.12f, 0, 0.060f));
        var half = Point(0.015f, 0.015f, 0.015f);

        Assert.IsTrue(sweep.TryIntersect(half, out var contact));
        Assert.AreEqual(-half.Z, contact.Entry.Z);
        Assert.IsTrue(contact.Time > default(Fix) && contact.Time < Fix.FromInt32(1));
        Assert.IsLessThan(Fix.Scale / 2, contact.FirstAlong.Raw);
        Assert.IsGreaterThan(Fix.Scale / 2, contact.LastAlong.Raw);
        var impact = LiteImpact.FromContact(9, 4, 12, 0, 20, contact, Point(0, 0, 30), Fix.FromInt32(2));
        Assert.IsLessThan(10, impact.FirstSlice);
        Assert.IsGreaterThan(10, impact.LastSlice);
    }

    [TestMethod]
    public void BroadBoundsCanOverlapWhileThePatchMisses()
    {
        var start = Point(0.005f, 0.040f, 0);
        var end = Point(0.040f, 0.005f, 0);
        var half = Point(0.01f, 0.01f, 0.01f);
        Assert.IsFalse(new LiteSweep(start, end, start, end).TryIntersect(half, out _));
        Assert.IsFalse(new LiteSweep(start, end, Point(0.040f, 0.040f, 0), end).TryIntersect(half, out _));
        Assert.IsFalse(new LiteSweep(end, end, end, end).TryIntersect(half, out _));
    }

    [TestMethod]
    public void BoundaryAndDegenerateSweeps_AreIncluded()
    {
        var half = Point(0.01f, 0.01f, 0.01f);
        var touch = Point(0.01f, 0, 0);
        Assert.IsTrue(new LiteSweep(touch, touch, touch, touch).TryIntersect(half, out var contact));
        Assert.AreEqual(touch, contact.Entry);
        Assert.AreEqual(default(Fix), contact.Time);
        Assert.AreEqual(default(Fix), contact.FirstAlong);
        Assert.AreEqual(Fix.FromInt32(1), contact.LastAlong);

        var top = Point(0, 0.02f, 0);
        Assert.IsTrue(new LiteSweep(top, top, touch, touch).TryIntersect(half, out var motion));
        Assert.AreEqual(half.Y, motion.Entry.Y);
        Assert.IsTrue(motion.Time > default(Fix));
    }

    [TestMethod]
    public void ClippingAcrossTheFixedPointRangePreservesTheEntry()
    {
        var before = RawPoint(int.MinValue, -int.MaxValue, int.MaxValue);
        var after = RawPoint(int.MaxValue, -int.MaxValue, int.MaxValue);
        var half = RawPoint(64, int.MaxValue, int.MaxValue);
        Assert.IsTrue(new LiteSweep(before, before, after, after).TryIntersect(half, out var contact));
        Assert.AreEqual(RawPoint(-64, -int.MaxValue, int.MaxValue), contact.Entry);
        Assert.AreEqual(Fix.Scale / 2 - 1, contact.Time.Raw);
        Assert.AreEqual(0, contact.FirstAlong.Raw);
        Assert.AreEqual(Fix.Scale, contact.LastAlong.Raw);
    }

    [TestMethod]
    public void SharedDiagonal_UsesTheSameRoundingInBothTriangles()
    {
        var sweep = new LiteSweep(RawPoint(6, -4, -4), RawPoint(-7, -2, -8),
            RawPoint(-2, -6, -1), RawPoint(-1, 1, 7));

        Assert.IsTrue(sweep.TryIntersect(RawPoint(1, 1, 1), out _));
    }

    [TestMethod]
    public void ImpactVelocity_UsesTheLeverArmAtTheContactTime()
    {
        using var game = PerfCommand.Create("fist", seed: 1);
        var striker = new BodyState(game.Player.Parts.Chest, Vector3.Zero, Quaternion.Identity,
            Vector3.UnitX, 2 * Vector3.UnitZ, true);
        var target = new BodyState(game.Cpu.Parts.Chest, 2 * Vector3.UnitX, Quaternion.Identity,
            Vector3.Zero, Vector3.Zero, true);
        var contact = new LiteContact(default, Fix.FromSingle(0.5f), default, default);

        Assert.IsTrue(game.TryMakeLiteImpact(2, striker, striker with { Position = Vector3.UnitX }, target, target,
            Vector3.Zero, 0, 0, contact, out var impact));
        Assert.AreEqual(Point(1, 3, 0), impact.RelativeVelocity);
    }

    [TestMethod]
    public void Impacts_SortByStableIdsAndRoundTripAsLittleEndian()
    {
        var made = new[]
        {
            Impact(3, 8, 9), Impact(3, 2, 12), Impact(3, 2, 4), Impact(2, 8, 9),
        };
        var reversed = made.Reverse().ToArray();
        Array.Sort(made, LiteImpact.Order);
        Array.Sort(reversed, LiteImpact.Order);
        CollectionAssert.AreEqual(made, reversed);
        CollectionAssert.AreEqual(new[] { (8, 9), (2, 4), (2, 12), (8, 9) },
            made.Select(i => (i.StrikerId, i.PartId)).ToArray());

        var packet = new byte[LiteImpact.EncodedSize];
        var original = Impact(0x01020304, 5, 17);
        Assert.IsTrue(original.TryWrite(packet));
        CollectionAssert.AreEqual(new byte[] { 4, 3, 2, 1 }, packet[..4]);
        Assert.IsTrue(LiteImpact.TryRead(packet, out var decoded));
        Assert.AreEqual(original, decoded);
        Assert.IsFalse(original.TryWrite(packet.AsSpan(1)));
        Assert.IsFalse(LiteImpact.TryRead(packet.AsSpan(1), out _));
        Assert.IsFalse(LiteImpact.TryRead(new byte[LiteImpact.EncodedSize], out _));
        Assert.IsFalse((original with { LastSlice = 0 }).TryWrite(packet));
    }

    private static LiteImpact Impact(int step, int striker, int part) =>
        new(step, striker, part, 1, 4, Point(-0.01f, 0, 0.02f), Point(0, -30, 0), Fix.FromSingle(1.5f), Fix.FromSingle(0.25f));

    private static FixVec3 Point(float x, float y, float z) =>
        new(Fix.FromSingle(x), Fix.FromSingle(y), Fix.FromSingle(z));

    private static FixVec3 RawPoint(int x, int y, int z) => new(new Fix(x), new Fix(y), new Fix(z));
}
