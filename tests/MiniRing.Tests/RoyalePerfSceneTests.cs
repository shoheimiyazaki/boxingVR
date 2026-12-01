using MiniRing.Arena;
using MiniRing.Weapons;

namespace MiniRing.Tests;

[TestClass]
public sealed class RoyalePerfSceneTests
{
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
