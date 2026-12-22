using MiniRing.Arena;

namespace MiniRing.Tests;

/// <summary>速さの予算の番人（<see cref="PerfBudget"/>）: 超えた量だけを言い、場面・会場・種で引き、壊れた予算のファイルを読むときに断る。</summary>
[TestClass]
public sealed class PerfBudgetTests
{
    private static readonly PerfLimit Limit = new("fist", null, 1, 5, 10, 16);

    [TestMethod]
    public void OnlyTheExceededMeasures_AreReported()
    {
        Assert.AreEqual(0, PerfBudget.Violations(Limit, new PerfMeasure(5, 10, 16)).Count, "上限ちょうどは予算の内");
        var over = PerfBudget.Violations(Limit, new PerfMeasure(4, 12, 15));
        Assert.AreEqual(1, over.Count);
        StringAssert.Contains(over[0], "p99 12.00 > 10.00");
    }

    [TestMethod]
    public void TheMeasure_IsTakenFromTheFrameTimes()
    {
        var measured = PerfMeasure.Of(Enumerable.Range(1, 200).Select(i => (double)i).Reverse());
        Assert.AreEqual(new PerfMeasure(100.5, 199, 200), measured);
        Assert.ThrowsExactly<ArgumentException>(() => PerfMeasure.Of([]));
    }

    [TestMethod]
    public void ALimit_IsFoundBySceneVenueAndSeed()
    {
        var venue = Limit with { Venue = "restaurant" };
        var budget = new PerfBudget("pc", [Limit, venue]);
        Assert.AreSame(Limit, budget.For("fist", null, 1));
        Assert.AreSame(venue, budget.For("fist", "restaurant", 1));
        Assert.IsNull(budget.For("fist", null, 2));
        Assert.IsNull(budget.For("katana", null, 1));
    }

    [TestMethod]
    public void ABrokenBudgetFile_IsRefused()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{ "machine": "pc", "limits": [ { "scene": "fist", "seed": 1, "meanMs": 9, "p99Ms": 5, "maxMs": 16 } ] }""");
            Assert.ThrowsExactly<InvalidDataException>(() => PerfBudget.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
