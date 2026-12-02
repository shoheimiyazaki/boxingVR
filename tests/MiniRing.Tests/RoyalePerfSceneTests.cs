using MiniRing.Arena;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
[TestCategory("slow")]
public sealed class RoyalePerfSceneTests
{
    [TestMethod]
    [DataRow("royale4", 4)]
    [DataRow("royale", 6)]
    [DataRow("royale8", 8)]
    public void SmallerScenesKeepTheSameSeatOrder(string scene, int seats)
    {
        using var game = PerfCommand.Create(scene, seed: 1);
        using var baseline = PerfCommand.Create("royale16", seed: 1);

        Assert.IsTrue(game.IsRoyale);
        Assert.HasCount(seats, game.AllFighters);
        CollectionAssert.AreEqual(baseline.AllFighters.Take(seats).Select(f => f.Name).ToArray(),
            game.AllFighters.Select(f => f.Name).ToArray());
    }

    [TestMethod]
    public void Royale16_StartsSixteenFightersWithMixedEquipment()
    {
        using var game = PerfCommand.Create("royale16", seed: 1);

        Assert.IsTrue(game.IsRoyale);
        Assert.HasCount(16, game.AllFighters);
        Assert.IsTrue(game.AllFighters.All(game.InPlay));
        Assert.IsTrue(game.AllFighters.Any(fighter => game.WeaponOf(fighter)?.Kind == WeaponKind.Katana));
        Assert.IsTrue(game.AllFighters.Any(fighter => game.WeaponOf(fighter)?.Kind == WeaponKind.WoodenClub));
        Assert.IsTrue(game.AllFighters.Any(fighter => game.WeaponOf(fighter) is null
            && game.GloveOf(fighter, Hand.Left)?.Kind == WeaponKind.Fist));
    }
}
