using Aigis.Foundation.Voxels;

namespace MiniRing.Tests;

/// <summary>
/// 部位の物質がすっかり無くなった（セルが 0 個で質量は下限）つま先は、足につないだままにしない。慣性がほぼ 0 の剛体へ蝶番とサーボの力が
/// 掛かって発散し、体の位置が NaN になって試合が止まった（VFC・袈裟の振りが自分の足先をそぎ切った試合、2026-12-13）。
/// </summary>
[TestClass]
public sealed class EmptiedToeTests
{
    private const float Dt = 1f / 60f;

    [TestMethod]
    public void AToeWithNoMaterialLeft_IsReleased_AndTheBodyStaysFinite()
    {
        using var game = new BoxingGame(seed: 2, corners: new BoxingCorners("stand", _ => new StandGuard(), _ => new StandGuard()));
        var cpu = game.Cpu;
        for (var i = 0; i < 100; i++)
        {
            game.Step(default, Dt);
        }

        var toe = cpu.ToeId(Footwork.Lead);
        Assert.IsTrue(cpu.ToeAttached(Footwork.Lead));
        var grid = cpu.Voxels!.PartOf(toe)!.Body.Grid;
        var removed = new List<RemovedVoxel>();
        for (var i = 0; i < grid.CellCount; i++)
        {
            if (grid.MaterialAt(i) != 0)
            {
                grid.Break(i, removed);
            }
        }

        Assert.AreEqual(0, grid.FilledCount, "no material left on the toe");
        for (var i = 0; i < 240; i++)
        {
            game.Step(default, Dt);
        }

        Assert.IsFalse(cpu.ToeAttached(Footwork.Lead), "an empty toe is no longer part of the body");
        Assert.IsTrue(cpu.ToeAttached(Footwork.Rear), "the other toe stays");
        foreach (var id in cpu.Parts.All)
        {
            var p = game.World.GetState(id).Position;
            Assert.IsTrue(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z), "the body stays finite");
        }
    }
}
