using MiniRing.Characters;
using MiniRing.Desktop;

namespace MiniRing.Tests;

/// <summary>調べもの: 脛（Shin）の部位の、長さの方向のスライスごとの骨のセル数（折れる断面が足首側 0.42 に集中する理由を見る）。</summary>
[TestClass]
[TestCategory("Probe")]
public sealed class ShinSectionProbe
{
    [TestMethod]
    public void Probe_BoneCellsPerSliceOfTheShin()
    {
        var corners = new MatchSelection(MatchMode.Spectate, CharacterRoster.Get("taeyun"), CharacterRoster.Get("taeyun")).Corners;
        using var game = new BoxingGame(seed: 1, corners: corners);
        var vox = game.Player.Voxels!;
        foreach (var part in vox.Parts.Where(p => p.Kind is BodyPartKind.Shin or BodyPartKind.Thigh && p.FragmentOf is null))
        {
            var grid = part.Body.Grid;
            var axis = part.SeverAxis ?? 1;
            var dim = grid.Dimensions;
            var n = axis == 0 ? dim.X : axis == 1 ? dim.Y : dim.Z;
            var counts = new int[n];
            var total = dim.X * dim.Y * dim.Z;
            for (var i = 0; i < total; i++)
            {
                var m = grid.MaterialAt(i);
                if (m != MiniRing.Voxels.BoxerAnatomy.Bone)
                {
                    continue;
                }

                var (x, y, z) = grid.Coordinates(i);
                counts[axis == 0 ? x : axis == 1 ? y : z]++;
            }

            TestContext.WriteLine($"cell {grid.CellSize} dims {dim.X}x{dim.Y}x{dim.Z} total {counts.Sum()}");
            TestContext.WriteLine($"{part.Kind} axis {axis} distalHigh {part.DistalHigh} slices {n}: " + string.Join(" ", counts));
        }
    }

    public TestContext TestContext { get; set; } = null!;
}
