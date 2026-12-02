using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics;
using Aigis.Physics.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteWeaponDamageTests
{
    private static readonly Fix Slice = Fix.FromSingle(FighterTuning.Default.VoxelSize);
    private static readonly Fix ContactLength = Fix.FromSingle(0.014f);

    [TestMethod]
    public void EdgeContact_ChipsOnSteelAndFindsTheWiderShoulder()
    {
        var blade = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.12f, 0.012f, 0.01f), (48, 6, 5),
            static (p, _) => p.Y < -0.004f && MathF.Abs(p.Z) > 0.001f ? (byte)0 : BoxerAnatomy.Iron);
        var steel = Bar(BoxerAnatomy.Iron);
        var wood = Bar(BoxerAnatomy.Wood);
        var a = Face(1, blade, 8);
        var b = Face(2, steel, 0);
        var c = Face(3, wood, 0);
        var mass = Fix.FromInt32(2);
        var speed = Fix.FromInt32(25);
        var mixed = LiteWeaponClash.Resolve(1, a, c, speed, mass);
        var steelClash = LiteWeaponClash.Resolve(1, a, b, speed, mass);

        Assert.IsFalse(mixed.Events.Any(e => e.BodyId == a.BodyId));
        var removed = steelClash.Events.Where(e => e.BodyId == a.BodyId).ToArray();
        Assert.IsGreaterThan(0, removed.Length);
        LiteDamage.Apply(blade, a.BodyId, removed, []);
        Assert.IsGreaterThan(a.Profile.Slices[a.Slice].Fronts[a.Direction].Width.Raw,
            a.Profile.Refresh().Slices[a.Slice].Fronts[a.Direction].Width.Raw);
    }

    [TestMethod]
    public void RealKatana_ChipsAgainstSteelButNotWood()
    {
        var blade = Face(1, Weapon.Build(WeaponKind.Katana), 8);
        var steel = Face(2, Bar(BoxerAnatomy.Iron), 0);
        var wood = Face(3, Bar(BoxerAnatomy.Wood), 0);
        var mass = Fix.FromInt32(2);
        var speed = Fix.FromInt32(25);
        var chips = LiteWeaponClash.Resolve(0, blade, steel, speed, mass).Events.Where(e => e.BodyId == blade.BodyId).ToArray();
        Assert.IsGreaterThan(0, chips.Length);
        Assert.IsFalse(LiteWeaponClash.Resolve(0, blade, wood, speed, mass).Events.Any(e => e.BodyId == blade.BodyId));
        var width = blade.Profile.Slices[blade.Slice].Fronts[blade.Direction].Width;
        LiteDamage.Apply(blade.Grid, blade.BodyId, chips, []);
        Assert.IsGreaterThan(width, blade.Profile.Refresh().Slices[blade.Slice].Fronts[blade.Direction].Width);
    }

    [TestMethod]
    public void StaffAgainstSwordFlat_SplitsOnlyOnTheStrongerLoad()
    {
        using var world = new PhysicsWorld();
        var grid = Weapon.Build(WeaponKind.Staff);
        var id = world.AddDynamicBox(Vector3.Zero, Quaternion.Identity, grid.HalfExtents, 1f);
        var staffBody = new VoxelBody(world, id, grid);
        var sword = Face(id + 1, Weapon.Build(WeaponKind.IronSword), 4);
        var staff = Face(id, grid, 0);
        var stiffness = VoxelBending.BeamStiffness(grid, Vector3.UnitY, beamAxis: 0);
        staff = staff with
        {
            Supports = new LiteSupports(staff.Profile.Slices[staff.Profile.Slices.Count / 8].AxialCenter, null),
            StiffnessKiloNewtons = Fix.FromSingle((stiffness ?? throw new InvalidOperationException("Staff stiffness is missing.")) / 1_000f),
        };

        var mass = Fix.FromInt32(2);
        var weak = LiteWeaponClash.Resolve(1, staff, sword, Fix.FromInt32(1), mass);
        var strong = LiteWeaponClash.Resolve(1, staff, sword, Fix.FromInt32(25), mass);
        Assert.IsNull(weak.BendA);
        Assert.IsNotNull(strong.BendA);
        LiteDamage.Apply(grid, id, strong.Events.Where(e => e.BodyId == id).ToArray(), []);
        var bend = strong.BendA.Value;
        var fragment = staffBody.SplitAt(bend.Axis, bend.GridLayer, bend.TakeHigh);
        Assert.IsNotNull(fragment);
        Assert.IsGreaterThan(0, staffBody.Grid.CellCount);
        Assert.IsGreaterThan(0, fragment.Grid.CellCount);
    }

    [TestMethod]
    public void NarrowBeamHasDifferentEdgewiseAndFlatwiseLimits()
    {
        var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.08f, 0.02f, 0.004f), (16, 10, 2), (_, _) => BoxerAnatomy.Iron);
        var profile = LiteProfile.Build(grid, Slice, axis: 0);
        var limit = profile.Slices[2].BendV.MomentRaw;
        Assert.IsGreaterThan(2 * limit, profile.Slices[2].BendU.MomentRaw);
        var grip = new LiteSupports(Fix.FromSingle(-0.07f), null, KeepAnchor: true);
        var load = Fix.FromSingle(0.07f);
        var push = 2 * limit * Fix.Scale / (load - grip.Anchor).Raw;
        var energy = 10L * Fix.Scale * Fix.Scale;
        var unit = Fix.FromInt32(1);
        Assert.IsNotNull(LiteBend.Find(profile, load, push, energy, grip, null, pushDirection: new FixVec3(default, default, unit)));
        Assert.IsNull(LiteBend.Find(profile, load, push, energy, grip, null, pushDirection: new FixVec3(default, unit, default)));
        Assert.IsNull(LiteBend.Find(profile, load, push, energy, grip, null, pushDirection: new FixVec3(unit, default, default)));
    }

    [TestMethod]
    public void SteelCoreCarriesBendingLoadInAWoodenSection()
    {
        var wood = Grip((_, _) => BoxerAnatomy.Wood);
        var mixed = Grip((p, _) => MathF.Abs(p.Z) <= 0.004f ? BoxerAnatomy.Iron : BoxerAnatomy.Wood);
        var steel = Grip((_, _) => BoxerAnatomy.Iron);
        Assert.IsGreaterThan(wood, mixed);
        Assert.IsGreaterThan(mixed, steel);

        static long Grip(Func<Vector3, Vector3, byte> material)
        {
            var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.08f, 0.016f, 0.008f), (16, 8, 4), material);
            return LiteProfile.Build(grid, Slice, axis: 0).Slices[2].BendU.MomentRaw;
        }
    }

    [TestMethod]
    public void GuardWidthDoesNotMakeTheThinBladeReachEmptySpace()
    {
        var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.12f, 0.024f, 0.024f), (24, 12, 12),
            (p, _) => p.X < -0.08f || MathF.Abs(p.Z) < 0.0041f ? BoxerAnatomy.Iron : (byte)0);
        var profile = LiteProfile.Build(grid, Slice, axis: 0);
        var outside = Sweep(0.016f);
        Assert.IsTrue(outside.TryIntersect(Point(0.12f, 0.024f, 0.024f), out _));
        Assert.IsFalse(profile.TryIntersectOccupied(outside, out _, out _, out _));
        Assert.IsTrue(profile.TryIntersectOccupied(Sweep(0f), out var hit, out _, out _));
        Assert.IsGreaterThan(0, hit.Time.Raw);
        var inner = profile.Slices[10].Occupied!.Value;
        var tip = profile.Slices[^1].Occupied!.Value;
        Assert.IsTrue(profile.IsSlabJoin(10, inner.Center + new FixVec3(inner.Half.X, default, default)));
        Assert.IsFalse(profile.IsSlabJoin(profile.Slices.Count - 1, tip.Center + new FixVec3(tip.Half.X, default, default)));

        static LiteSweep Sweep(float z) => new(Point(0.02f, -0.04f, z), Point(0.05f, -0.04f, z),
            Point(0.02f, 0f, z), Point(0.05f, 0f, z));
        static FixVec3 Point(float x, float y, float z) => new(Fix.FromSingle(x), Fix.FromSingle(y), Fix.FromSingle(z));
    }

    [TestMethod]
    public void GripStiffnessUsesTheActualSupportPosition()
    {
        var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.5f, 0.02f, 0.02f), (16, 2, 2), (_, _) => BoxerAnatomy.Iron);
        var profile = LiteProfile.Build(grid, Slice, axis: 0);
        var left = Fix.FromSingle(-0.5f);
        var right = Fix.FromSingle(0.5f);
        var centered = Fix.FromInt32(16);
        Assert.AreEqual(centered, LiteBend.GripStiffness(centered, profile, default, new LiteSupports(left, right))!.Value);
        Assert.AreEqual(Fix.FromInt32(1), LiteBend.GripStiffness(centered, profile, right, new LiteSupports(left, null))!.Value);
        Assert.IsGreaterThan(Fix.Scale,
            LiteBend.GripStiffness(centered, profile, right, new LiteSupports(left, Fix.FromSingle(-0.25f)))!.Value.Raw);
    }

    private static VoxelGrid Bar(byte material) => new(BoxerAnatomy.Palette, new Vector3(0.12f, 0.015f, 0.015f), (24, 6, 6), (_, _) => material);

    private static LiteWeaponFace Face(int id, VoxelGrid grid, int direction)
    {
        var profile = LiteProfile.Build(grid, Slice, axis: 0);
        return new LiteWeaponFace(id, grid, profile, 3 * profile.Slices.Count / 4, direction, ContactLength, null, default);
    }
}
