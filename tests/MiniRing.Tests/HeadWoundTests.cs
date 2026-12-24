using System.Numerics;
using Aigis.Foundation.Voxels;
using Aigis.Render.Voxels;
using MiniRing.Arena;
using MiniRing.Voxels;
using MiniRing.Weapons;

namespace MiniRing.Tests;

/// <summary>刃物が頭に当たったときの傷（docs/BLADE_CUT_STUDY.md §12）: 髪で止まらずに頭蓋骨へ届き、骨の途中までの切れ込みも見える。</summary>
[TestClass]
public sealed class HeadWoundTests
{
    [TestMethod]
    [TestCategory("slow")]
    public void ATrueStrikeOnTheCrown_ReachesTheSkull_AndAFasterOneGoesDeeper_AndTheFlatDoesNot()
    {
        // 押す手 50 N・後ろの質量なし。変更前（材料 8）は 8・10 m/s が髪と頭皮で止まり、頭蓋骨に届かなかった。
        BladeCutLab.Case At(float speed, float tilt) => new(WeaponKind.Katana, BladeCutLab.Target.Crown, speed, Drive: 50f, Tilt: tilt);
        BladeCutLab.Case[] cases = [At(8f, 0f), At(15f, 0f), At(8f, 90f)];
        var rows = new BladeCutLab.Row[cases.Length];
        Parallel.For(0, cases.Length, i => rows[i] = BladeCutLab.Run(cases[i]));
        Assert.IsGreaterThan(0, rows[0].Bone, "8 m/s with a true edge breaks the skull");
        Assert.IsGreaterThan(rows[0].Depth, rows[1].Depth, "faster goes deeper");
        Assert.AreEqual(0, rows[2].Bone, "the flat of the blade does not");
    }

    [TestMethod]
    public void ANotchedBone_IsDrawnWithTheCut_AndAStainedOneKeepsItsColour()
    {
        var grid = new VoxelGrid(BoxerAnatomy.Palette, new Vector3(0.02f), 0.01f, (_, _) => BoxerAnatomy.Bone);
        var volume = VoxelVolume.For(grid);
        var (shallow, deep, whole, stained) = (grid.Index(1, 1, 1), grid.Index(2, 1, 1), grid.Index(1, 2, 1), grid.Index(2, 2, 1));
        int Brightness(int cell) => volume.Rgba[(4 * cell)..((4 * cell) + 3)].Sum(b => (int)b);
        var before = Brightness(shallow);
        var untouched = Brightness(whole);
        var broken = new List<RemovedVoxel>();
        grid.Wear(shallow, 0.3f, broken);
        grid.Wear(deep, 0.8f, broken);
        Assert.IsEmpty(broken, "both cells are still there");
        grid.SetCellState(stained, grid.CellState(stained) with { Stain = 1f });
        volume.Sync(grid);
        Assert.AreEqual(untouched, Brightness(stained), "blood does not stain bone");
        Assert.IsLessThan(before, Brightness(shallow), "a notch in the bone shows");
        Assert.IsLessThan(Brightness(shallow), Brightness(deep), "the deeper the cut the darker");
        Assert.AreEqual(untouched, Brightness(whole), "the bone beside it keeps its colour");
    }
}
