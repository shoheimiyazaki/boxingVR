using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>
/// 短い棒も届く間合いで打つ（docs/BOJUTSU.md「長柄の振り」）: 間合いは柄から先まで 8 割の所が届く距離なので、腕が型に遅れる分を呑む余りは武器の長さに比例する。
/// 90 cm のステッキは余りが足りず、7 技のうち 4 技が立っている相手の胸の手前を通っていた。
/// </summary>
[TestClass]
[TestCategory("slow")]
public sealed class PolearmReachTests
{
    [TestMethod]
    public void MostCaneMoves_ReachAStandingTarget()
    {
        var jobs = WeaponMoveDrill.Jobs(["cane"], only: null);
        var trials = jobs.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(j => WeaponMoveDrill.One(j.Weapon, j.Move, seed: 1)).ToList();
        foreach (var t in trials)
        {
            Console.WriteLine($"{t.Move}: 当たり {t.Hits}・先と胸の隙間 {t.Gap:0.00} m");
        }

        Assert.IsTrue(trials.All(t => t.Started > 0), "出なかった技がある");
        var hit = trials.Count(t => t.Hits > 0);
        Assert.IsTrue(hit * 4 >= trials.Count * 3, $"届いた技が {hit}/{trials.Count}");
    }
}
