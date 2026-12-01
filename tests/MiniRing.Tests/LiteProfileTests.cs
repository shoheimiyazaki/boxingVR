using System.Numerics;
using Aigis.Foundation.Fixed;
using Aigis.Foundation.Voxels;
using Aigis.Physics.Voxels.Lite;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
public sealed class LiteProfileTests
{
    private static readonly Fix BodySlice = Fix.FromSingle(FighterTuning.Default.VoxelSize);

    [TestMethod]
    public void ShippedBlades_HaveNarrowerEdgesThanFlatsAndClubs()
    {
        var thin = new[] { WeaponKind.Katana, WeaponKind.IronSword }.Select(kind =>
        {
            var slices = LiteProfile.Build(Weapon.Build(kind), BodySlice).Slices;
            var blade = slices[3 * slices.Count / 4];
            var edge = blade.Fronts[8].Width.Raw;
            Assert.IsGreaterThan(3 * edge, blade.Fronts[4].Width.Raw, kind.ToString());
            return edge;
        }).Max();

        foreach (var kind in new[] { WeaponKind.WoodenClub, WeaponKind.Staff })
        {
            var slices = LiteProfile.Build(Weapon.Build(kind), BodySlice).Slices;
            Assert.IsTrue(slices[3 * slices.Count / 4].Fronts.All(front => front.Width.Raw > thin), kind.ToString());
        }
    }

    [TestMethod]
    public void BeamStrength_IncreasesWithMaterialAndFilledSection()
    {
        var iron = Profile(BoxerAnatomy.Iron, 5, static (_, _) => true);
        var wood = Profile(BoxerAnatomy.Wood, 5, static (_, _) => true);
        var narrow = Profile(BoxerAnatomy.Iron, 3, static (_, _) => true);
        var hollow = Profile(BoxerAnatomy.Iron, 5, static (u, v) => Math.Abs(u) == 2 || Math.Abs(v) == 2);
        Assert.IsGreaterThan(wood.Slices[0].BendMomentRaw, iron.Slices[0].BendMomentRaw);
        Assert.IsGreaterThan(narrow.Slices[0].BendMomentRaw, iron.Slices[0].BendMomentRaw);
        Assert.IsGreaterThan(hollow.Slices[0].BendMomentRaw, iron.Slices[0].BendMomentRaw);
        Assert.IsGreaterThan(hollow.Slices[0].MassRaw, iron.Slices[0].MassRaw);
    }

    [TestMethod]
    public void Bones_UseTheSameSectionCalculationAndTrackOrganCells()
    {
        var forearm = BoxerAnatomy.Build(BodyPartKind.Forearm, new Vector3(0.147f, 0.035f, 0.035f), FighterTuning.Default.VoxelSize);
        var thigh = BoxerAnatomy.Build(BodyPartKind.Thigh, new Vector3(0.085f, 0.22f, 0.085f), FighterTuning.Default.VoxelSize);
        var forearmProfile = LiteProfile.Build(forearm, BodySlice, boneOnly: true);
        var thighProfile = LiteProfile.Build(thigh, BodySlice, boneOnly: true);
        Assert.IsGreaterThan(forearmProfile.Slices.Max(s => s.BendMomentRaw), thighProfile.Slices.Max(s => s.BendMomentRaw));
        Assert.IsGreaterThan(0L, forearmProfile.Slices.Max(s => s.BendMomentRaw));

        var bone = Grid(5, (_, u, v) => u == 0 && v == 0 ? BoxerAnatomy.Brain : BoxerAnatomy.Bone);
        var unrestricted = LiteProfile.Build(bone, BodySlice);
        var onlyBone = LiteProfile.Build(bone, BodySlice, boneOnly: true);
        Assert.AreEqual(unrestricted.Slices[0].BendMomentRaw, onlyBone.Slices[0].BendMomentRaw);
        Assert.AreEqual(bone.Dimensions.X, onlyBone.Slices.Sum(s => s.OrganCells.Count));
    }

    [TestMethod]
    public void EditedProfiles_RecordTheLeadingSideAndRefreshOnlyOneSlice()
    {
        var grid = Grid(5, (x, u, v) => (x < 10 && (u <= 0 || v == 0)) || (x >= 10 && u == 0 && v == 0)
            ? BoxerAnatomy.Iron : (byte)0);
        var before = LiteProfile.Build(grid, BodySlice);
        var flat = before.Slices[0];
        Assert.IsGreaterThan(2 * flat.Fronts[0].Width.Raw, flat.Fronts[8].Width.Raw);
        Assert.IsGreaterThan(before.Slices[^1].Fronts[8].Width.Raw, flat.Fronts[8].Width.Raw);
        Assert.AreEqual(BoxerAnatomy.Iron, flat.Fronts[0].Material);
        // Two leading rows are one cell wide. Removing both exposes the wider shoulder.
        foreach (var x in Enumerable.Range(0, 4))
        {
            grid.SetCellState(grid.Index(x, 4, 2), default);
            grid.SetCellState(grid.Index(x, 3, 2), default);
        }

        var after = before.Refresh();
        Assert.AreNotSame(before, after);
        Assert.IsGreaterThan(flat.Fronts[0].Width.Raw, after.Slices[0].Fronts[0].Width.Raw);
        Assert.AreSame(before.Slices[1], after.Slices[1]);
        Assert.AreSame(after, after.Refresh());
        var rebuilt = LiteProfile.Build(grid, BodySlice);
        CollectionAssert.AreEqual(rebuilt.Slices[0].Fronts.ToArray(), after.Slices[0].Fronts.ToArray());
        Assert.AreEqual(rebuilt.Slices[0].MassRaw, after.Slices[0].MassRaw);
        Assert.AreEqual(rebuilt.Slices[0].BendMomentRaw, after.Slices[0].BendMomentRaw);
    }

    private static LiteProfile Profile(byte material, int width, Func<int, int, bool> filled) =>
        LiteProfile.Build(Grid(width, (_, u, v) => filled(u, v) ? material : (byte)0), BodySlice);

    private static VoxelGrid Grid(int width, Func<int, int, int, byte> fill)
    {
        const int length = 20;
        const float cell = 0.00352f;
        return new VoxelGrid(BoxerAnatomy.Palette, new Vector3(length, width, width) * (cell / 2), (length, width, width),
            (p, _) => fill((int)MathF.Floor(p.X / cell + length / 2f),
                (int)MathF.Round(p.Y / cell), (int)MathF.Round(p.Z / cell)));
    }
}
