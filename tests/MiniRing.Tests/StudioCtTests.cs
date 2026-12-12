using MiniRing.Characters;
using MiniRing.Studio;

namespace MiniRing.Tests;

[TestClass]
public sealed class StudioCtTests
{
    [TestMethod]
    public void SlicesAccountForEveryCurrentMaterialInEveryDirection()
    {
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(CharacterRoster.All[0], CharacterRoster.All[1], 1));
        var ct = CtSection.Capture(game.Player);
        var body = game.Player.Voxels!;
        var parts = body.Face is { } face ? body.Parts.Append(face) : body.Parts;
        var expected = parts.SelectMany(p => p.Body.Grid.Materials.ToArray().Where(m => m != 0)
            .Select(m => p.Body.Grid.Palette[m].Name)).GroupBy(name => name)
            .ToDictionary(g => g.Key, g => g.Count());
        foreach (var axis in Enum.GetValues<CtAxis>())
        {
            var actual = Enumerable.Range(0, CtSection.SliceCount).SelectMany(i => ct.Slice(axis, i))
                .Where(c => c.Material != 0).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Count());
            CollectionAssert.AreEquivalent(expected.ToArray(), actual.ToArray());
        }
    }

    [TestMethod]
    public void DragClampsAtBothEnds()
    {
        Assert.AreEqual(0, CtSection.DragIndex(-100, 20, 100));
        Assert.AreEqual(CtSection.SliceCount - 1, CtSection.DragIndex(1000, 20, 100));
    }

    [TestMethod]
    public void RemovedCellsRemainVisibleAsDamage()
    {
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(CharacterRoster.All[0], CharacterRoster.All[1], 1));
        var ct = CtSection.Capture(game.Player);
        var cell = ct.Slice(CtAxis.Axial, CtSection.SliceCount / 2).First(c => c.Material != 0);
        cell.Grid.SetCellState(cell.Index, (0, 0f, false, 0f));
        Assert.IsTrue(cell.Damaged);
        Assert.AreEqual((byte)0, cell.Material);
    }

    [TestMethod]
    public void AxialSliceFillsThePanelWhateverTheLimbsDo()
    {
        using var game = new BoxingGame(seed: 1, corners: CharacterBout.For(CharacterRoster.All[0], CharacterRoster.All[1], 1));
        var ct = CtSection.Capture(game.Player);
        var screen = new System.Numerics.Vector2(1330f, 780f);
        var index = Enumerable.Range(0, CtSection.SliceCount).OrderByDescending(i => ct.Slice(CtAxis.Axial, i).Count(c => c.Material != 0)).First();
        var shapes = CtView.Shapes(ct, CtAxis.Axial, index, screen).Skip(1).ToList(); // 先頭は背景の板
        Assert.IsTrue(shapes.Count > 0);
        var width = CtView.PanelWidth(screen);
        var span = shapes.Max(s => s.CenterPixels.X + (s.SizePixels.X / 2f)) - shapes.Min(s => s.CenterPixels.X - (s.SizePixels.X / 2f));
        Assert.IsTrue(span >= width * 0.4f, $"the section fills at least 40% of the panel width, was {span / width:0.00}");
        Assert.IsTrue(shapes.All(s => s.CenterPixels.X >= CtView.Left(screen) && s.CenterPixels.X <= CtView.Left(screen) + width), "and stays inside the panel");
    }
}
