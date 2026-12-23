using MiniRing.Bots;
using MiniRing.Venues;

namespace MiniRing.Tests;

/// <summary>人 1 人を囲む球での振り分け（<c>BoxingGame.MayReach</c>）は、部位ごとの振り分けが拾う組を 1 つも落とさない: 入と切で試合がビット単位で同じ。</summary>
[TestClass]
[TestCategory("slow")]
public sealed class BroadphaseTests
{
    /// <summary>物と NPC が多い会場（レストラン）と、鉄球が人の間を速く通る会場（解体現場）。</summary>
    [TestMethod]
    [DataRow("restaurant", 6f)]
    [DataRow("demolition", 10f)]
    public void SkippingPeopleOutOfReach_DoesNotChangeTheMatch(string venue, float seconds)
    {
        BoxingGame Start(bool skips)
        {
            var corners = BotCatalog.Corners("swarmer") with { RedBotStyle = BotCatalog.Style("champion"), Venue = VenueCatalog.Get(venue) };
            return new BoxingGame(seed: 3, corners: corners) { SkipsPeopleOutOfReach = skips };
        }

        using var fast = Start(true);
        using var full = Start(false);
        for (var i = 0; i < seconds * 60f; i++)
        {
            fast.Step(default, 1f / 60f);
            full.Step(default, 1f / 60f);
            Assert.AreEqual(full.StateChecksum(), fast.StateChecksum(), $"{i / 60f:0.00} 秒で分かれた");
        }
    }
}
