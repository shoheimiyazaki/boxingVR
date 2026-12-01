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

    private static VoxelGrid Bar(byte material) => new(BoxerAnatomy.Palette, new Vector3(0.12f, 0.015f, 0.015f), (24, 6, 6), (_, _) => material);

    private static LiteWeaponFace Face(int id, VoxelGrid grid, int direction)
    {
        var profile = LiteProfile.Build(grid, Slice, axis: 0);
        return new LiteWeaponFace(id, grid, profile, 3 * profile.Slices.Count / 4, direction, ContactLength, null, default);
    }
}
