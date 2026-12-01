using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteBluntTests
{
    [TestMethod]
    public void StrongStop_CrushesOrganCellsAndReplaysTheSameHealth()
    {
        var grid = OrganBlock();
        var replica = OrganBlock();
        var start = Point(0, 0, -0.05f);
        var band = new LiteCutBand(start, start + Point(0.035f, 0, 0), Fix.FromSingle(0.075f), default, default);
        var weakImpact = new LiteImpact(1, 1, 2, 0, 2, start, Point(0, 0, 1), Fix.FromInt32(1), default);
        var strongImpact = weakImpact with { RelativeVelocity = Point(0, 0, 10) };
        var profile = LiteProfile.Build(grid, Fix.FromSingle(0.014f), 1, boneOnly: true);

        var weakCut = LiteCut.Resolve(grid, weakImpact, band);
        var strongCut = LiteCut.Resolve(grid, strongImpact, band);
        var health = LiteHealth.Empty;
        var weak = LiteBlunt.Resolve(grid, health, weakImpact, band, weakCut, profile);
        var strong = LiteBlunt.Resolve(grid, health, strongImpact, band, strongCut, profile);

        Assert.IsTrue(weakCut.Stopped && strongCut.Stopped);
        Assert.IsFalse(weak.Events.Any(e => grid.MaterialAt(e.CellIndex) == BoxerAnatomy.Gut));
        Assert.IsTrue(strong.Events.Any(e => grid.MaterialAt(e.CellIndex) == BoxerAnatomy.Gut && e.HealthRaw == 0));
        Assert.IsLessThanOrEqualTo(strongCut.ResidualRaw, strong.SpentRaw);
        var solved = LiteDamage.Apply(grid, 2, strong.Events, [], health);
        var replayed = LiteDamage.Apply(replica, 2, strong.Events, [], health);
        CollectionAssert.AreEqual(grid.Materials.ToArray(), replica.Materials.ToArray());
        foreach (var damage in strong.Events)
        {
            Assert.AreEqual(solved.At(grid, damage.CellIndex), replayed.At(replica, damage.CellIndex));
        }
    }

    [TestMethod]
    public void BeamSupport_UsesTheSameMomentForEqualLeverArms()
    {
        var length = Fix.FromInt32(2);
        var mid = Fix.FromInt32(1);
        var force = 50L * Fix.Scale * Fix.Scale;
        var supported = new LiteSupports(default, length);
        Assert.AreEqual(force / 2, LiteBend.MomentAt(force, mid, mid, supported));

        var cantilever = new LiteSupports(default, null);
        Assert.AreEqual(force / 2, LiteBend.MomentAt(force, mid, Fix.FromSingle(0.5f), cantilever));
        Assert.AreEqual(0L, LiteBend.MomentAt(force, mid, length, cantilever));
    }

    [TestMethod]
    public void AZeroElasticStiffnessLimitsTheBeamToZeroForce()
    {
        var profile = LiteProfile.Build(Rod(BoxerAnatomy.Wood), Fix.FromSingle(0.02f), 0);
        var push = 1_000L * Fix.Scale * Fix.Scale;
        var energy = 100L * Fix.Scale * Fix.Scale;
        var anchor = new LiteSupports(Fix.FromSingle(-0.08f), null);

        Assert.IsNotNull(LiteBend.Find(profile, Fix.FromSingle(0.065f), push, energy, anchor, null));
        Assert.IsNull(LiteBend.Find(profile, Fix.FromSingle(0.065f), push, energy, anchor, default(Fix)));
    }

    [TestMethod]
    public void DamageBatchRejectsHealingAfterRemovalBeforeChangingAnyCells()
    {
        var grid = OrganBlock();
        var before = grid.MaterialAt(0);
        var health = LiteHealth.Empty;
        var damage = new LiteDamageEvent[] { new(0, 2, 0, 0), new(1, 2, 0, 20) };

        Assert.ThrowsExactly<ArgumentException>(() => LiteDamage.Apply(grid, 2, damage, [], health));
        Assert.AreEqual(before, grid.MaterialAt(0));
    }

    [TestMethod]
    public void Clash_SharedForceDamagesBothEqualFacesAndOnlyTheWeakerMixedFace()
    {
        var steel = Rod(BoxerAnatomy.Iron);
        var wood = Rod(BoxerAnatomy.Wood);
        var steelProfile = LiteProfile.Build(steel, Fix.FromSingle(0.02f));
        var woodProfile = LiteProfile.Build(wood, Fix.FromSingle(0.02f));
        var face = new LiteWeaponFace(3, steel, steelProfile, 8, 0, Fix.FromSingle(0.004f), null, default);
        var speed = Fix.FromInt32(35);
        var mass = Fix.FromInt32(2);
        var equal = LiteWeaponClash.Resolve(0, face, face with { BodyId = 4 }, speed, mass);
        var reversed = LiteWeaponClash.Resolve(0, face with { BodyId = 4 }, face, speed, mass);
        var mixed = LiteWeaponClash.Resolve(1, face, face with { BodyId = 4, Grid = wood, Profile = woodProfile }, speed, mass);

        Assert.IsTrue(equal.Events.Any(e => e.BodyId == 3));
        Assert.IsTrue(equal.Events.Any(e => e.BodyId == 4));
        CollectionAssert.AreEqual(equal.Events.ToArray(), reversed.Events.ToArray());
        Assert.IsFalse(mixed.Events.Any(e => e.BodyId == 3));
        Assert.IsTrue(mixed.Events.Any(e => e.BodyId == 4));
        Assert.IsLessThanOrEqualTo(equal.KineticRaw, equal.SpentRaw);
    }

    private static VoxelGrid OrganBlock() => new(BoxerAnatomy.Palette, new Vector3(0.04f, 0.04f, 0.05f), (8, 8, 10),
        static (p, _) => p.Z < -0.035f ? BoxerAnatomy.Bone
            : p.Z < 0 && MathF.Abs(p.X) < 0.019f && MathF.Abs(p.Y) < 0.011f ? BoxerAnatomy.Gut : (byte)0);

    private static VoxelGrid Rod(byte material) =>
        new(BoxerAnatomy.Palette, new Vector3(0.1f, 0.01f, 0.01f), (20, 2, 2), (_, _) => material);

    private static FixVec3 Point(float x, float y, float z) => new(Fix.FromSingle(x), Fix.FromSingle(y), Fix.FromSingle(z));
}
