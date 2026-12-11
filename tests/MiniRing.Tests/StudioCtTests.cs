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
}
